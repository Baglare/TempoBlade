using UnityEngine;

/// <summary>
/// Ortak dusman yuruyusu (F3): sinif basina transform.MoveTowards yerine hiz tabanli hareket. Rigidbody2D varsa hiz
/// yazilir (EnemyBase.Start'in koydugu surtunme telafi edilir; carpisma ve itme fizik motorunda kalir), yoksa transform.
/// Ivme yumusatilir; engel varsa (EnemyLineOfSightUtility.IsPointNavigable) yan kaydirma denenir, olmazsa durur.
/// Dusman basina tek kopya; karar motoru her kare bir kez Drive cagirir.
/// </summary>
public sealed class EnemyLocomotion
{
    private readonly EnemyBase owner;
    private readonly Rigidbody2D body;
    private Vector2 velocity;
    private Vector2 desired;
    private bool driven;

    /// <summary>Hizlanma (birim/sn^2). Yuksek = keskin.</summary>
    public float Acceleration = 40f;
    /// <summary>Engel yoklama yaricapi.</summary>
    public float ProbeRadius = 0.24f;
    /// <summary>Hat 3D yarik zekasi: bosluklarin (EnemyFieldPoints) etrafindan dolas.</summary>
    public bool AvoidHazards = true;
    /// <summary>Hat 3D: kenar tedirginligi (bant icinde bosluga dogru yurumez, yavaslar). Dusulebilen dusman icin.</summary>
    public bool HeedEdges = true;

    public Vector2 Velocity => velocity;

    /// <summary>Olcum (Developer Mode): son MoveTo hedefi ve cagrildigi kare. Yalniz kayit; hareketi etkilemez.</summary>
    public Vector2 LastGoal { get; private set; }
    public int LastGoalFrame { get; private set; } = -1;

    private static Collider2D[] probeBuffer = new Collider2D[24];

    /// <summary>Yalniz sabit engeller (duvar, dekor) yolu keser; oyuncu ve dusman govdeleri fizikle itisir.</summary>
    /// <summary>
    /// S33: DashFixed bu yonde en cok ne kadar ilerler (ileri yoklamasi engelin onunde durdurur; engeli asmaz).
    /// Sicrayip ezmenin inis noktasi uyari aninda buna gore kisaltilir (LeapReachRules).
    /// </summary>
    public float DashReach(Vector2 from, Vector2 direction, float length)
    {
        if (direction.sqrMagnitude < 0.0001f || length <= 0f) return 0f;
        Vector2 dir = direction.normalized;
        return LeapReachRules.Reach(length, 0.3f, 0.1f, s => IsOpen(from + dir * s));
    }

    private bool IsOpen(Vector2 point)
    {
        int n = CombatPhysicsQueryUtility.OverlapCircleAllLayers(point, ProbeRadius, ref probeBuffer, 24);
        for (int i = 0; i < n; i++)
        {
            Collider2D c = probeBuffer[i];
            if (c == null || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy) continue;
            if (c.transform.root == owner.transform.root) continue;
            if (c.CompareTag("Player") || c.GetComponentInParent<EnemyBase>() != null) continue;
            if (c.attachedRigidbody != null && c.attachedRigidbody.bodyType == RigidbodyType2D.Dynamic) continue;
            return false;
        }
        return true;
    }

    public EnemyLocomotion(EnemyBase owner)
    {
        this.owner = owner;
        body = owner != null ? owner.GetComponent<Rigidbody2D>() : null;
    }

    /// <summary>Bu kare hedefe dogru (speed birim/sn) yuru. stopDistance icindeyse durur.</summary>
    public void MoveTo(Vector2 target, float speed, float stopDistance = 0.1f)
    {
        LastGoal = target;
        LastGoalFrame = Time.frameCount;
        Vector2 pos = owner.transform.position;
        Vector2 to = target - pos;
        float d = to.magnitude;
        if (d <= stopDistance) { Stop(); return; }
        Steered(to / d, Mathf.Min(speed, d / Mathf.Max(0.02f, Time.deltaTime)), target);
    }

    /// <summary>Bu kare verilen yonde yuru.</summary>
    public void MoveDirection(Vector2 direction, float speed) => Steered(direction, speed, null);

    private void Steered(Vector2 direction, float speed, Vector2? goal)
    {
        if (direction.sqrMagnitude < 0.0001f || speed <= 0f) { Stop(); return; }
        Vector2 dir = direction.normalized;
        Vector2 pos = owner.transform.position;
        float look = Mathf.Max(0.35f, speed * 0.15f);
        if (AvoidHazards)
        {
            // Hat 3D: bosluk once (dolasma + kenar tedirginligi), sonra kati engel yoklamasi.
            dir = RiftAwareness.Steer(pos, dir, look + 0.2f, HeedEdges, goal, out float scale);
            speed *= scale;
        }
        if (!IsOpen(pos + dir * look))
        {
            // Yan kaydirma: once sag, sonra sol.
            Vector2 side = new Vector2(-dir.y, dir.x);
            Vector2 a = (dir + side).normalized;
            Vector2 b = (dir - side).normalized;
            if (IsOpen(pos + a * look)) dir = a;
            else if (IsOpen(pos + b * look)) dir = b;
            else { Stop(); return; }
        }
        desired = dir * speed;
        driven = true;
    }

    /// <summary>Atilma: ivmesiz, aninda bu hiz (saplama, yeniden konumlanma atilmasi). Sabit engelde durur.</summary>
    public void Dash(Vector2 direction, float speed)
    {
        MoveDirection(direction, speed);
        velocity = desired;
    }

    /// <summary>
    /// Taahhut edilmis saldiri atilmasi: yon SABIT. Engel varsa yan kaydirma denenmez (yeni yon secilmez), atilma engelde
    /// aninda durur (inceleme 5, madde 5).
    /// </summary>
    public void DashFixed(Vector2 direction, float speed)
    {
        if (direction.sqrMagnitude < 0.0001f || speed <= 0f) { Halt(); driven = true; return; }
        Vector2 dir = direction.normalized;
        Vector2 pos = owner.transform.position;
        // Bir sonraki adim kadar ileri bakar: atilma engelin onunde durur (erken kesilmez, icinden gecmez).
        float look = Mathf.Max(0.3f, speed * Mathf.Max(0.02f, Time.deltaTime) * 1.5f);
        if (!IsOpen(pos + dir * look)) { Halt(); driven = true; return; }
        desired = dir * speed;
        velocity = desired;
        driven = true;
    }

    public void Stop()
    {
        desired = Vector2.zero;
        driven = true;
    }

    private bool yielded;

    /// <summary>
    /// Bu kare motor govdeye hiz YAZMAZ: senaryolu hareket (boss sicramasi MovePosition) kendi yolundan tasir. Kare sonunda
    /// ic hiz sifirlanir (sicrama bitince eski hizla kaymasin).
    /// </summary>
    public void Yield() { yielded = true; }

    /// <summary>Kare sonunda uygula (karar motorunun Update'inin sonu).</summary>
    public void Apply()
    {
        if (yielded)
        {
            yielded = false;
            driven = false;
            velocity = Vector2.zero;
            desired = Vector2.zero;
            return;
        }
        if (!driven) desired = Vector2.zero;
        driven = false;
        float dt = Time.deltaTime;
        velocity = Vector2.MoveTowards(velocity, desired, Acceleration * dt);
        if (body != null && body.simulated && body.bodyType == RigidbodyType2D.Dynamic)
        {
            // Unity surtunmesi her fizik adiminda v *= 1/(1 + dt*surtunme): telafi edilir ki hiz veri hizi olsun.
            float comp = 1f + Time.fixedDeltaTime * Mathf.Max(0f, body.linearDamping);
            body.linearVelocity = velocity * comp;
        }
        else if (velocity.sqrMagnitude > 0f)
        {
            owner.transform.position += (Vector3)(velocity * dt);
        }
    }

    /// <summary>Aninda dur (sendeleme, olum).</summary>
    public void Halt()
    {
        velocity = Vector2.zero;
        desired = Vector2.zero;
        if (body != null && body.simulated) body.linearVelocity = Vector2.zero;
    }
}
