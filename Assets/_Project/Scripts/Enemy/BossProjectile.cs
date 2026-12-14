using System.Collections.Generic;
using UnityEngine;

public class BossProjectile : MonoBehaviour, IDeflectable, IThreatCarrier
{
    /// <summary>Merminin tehdit kimligi (ateslenince verilir).</summary>
    public int ThreatId => threatId;
    private int threatId;
    // Yansima: olgu koku, bolunme parcasi mi, kac hedefe isabet etti (ilki birincil, gerisi ikincil).
    private long reflectRoot;
    private bool reflectFragment;
    private int reflectHits;
    // Mermi kapandi (yakalandi, engellendi, carpti): ayni karedeki diger temaslar islenmez; kapanis tek kez (inceleme 4, madde 12).
    private bool closed;

    private void Close()
    {
        if (closed) return;
        closed = true;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        Destroy(gameObject);
    }

    // Hamleye bagli mermi (boss yelpazesi/halkasi): hazirlikta acilan hamle kaydi (inceleme 5, madde 4). 0 = bagimsiz mermi.
    private int moveThreatId;

    private void EnsureThreat()
    {
        if (threatId != 0 || hasBeenDeflected) return;
        GameObject source = sourceOwner != null ? sourceOwner : owner;
        if (source != null && source.GetComponentInParent<PlayerCombat>() != null) return;
        float eta = ThreatBridge.EstimateEta(transform.position, speed);
        threatId = moveThreatId != 0
            ? ThreatBridge.IssueVolleyProjectile(gameObject, source, eta, moveThreatId)
            : ThreatBridge.IssueProjectile(gameObject, source, eta);
    }

    /// <summary>
    /// Bu mermi hala saptirilabilir mi: mermi kimligi (prefab) VE tehdit kaydi (hamle verisi; parryable = false olan hamlenin
    /// mermisi prefab ne derse desin saptirilamaz).
    /// </summary>
    private bool ParryAllowed =>
        isDeflectable && ParryIdentityUtility.AllowsParry(gameObject, ParryInteractionType.Projectile) && ThreatBridge.AllowsParry(threatId);

    /// <summary>Saptirilmamis mermi sahibiyle birlikte sonar (boss olumu ya da faz gecisi): odulsuz, hasarsiz kapanir.</summary>
    public void Dissipate()
    {
        if (closed || hasBeenDeflected) return;
        Close();
    }

    /// <summary>Hamleye bagli atis: tehdit kimligi hamle kaydindan turetilir (ortak kok, hamlenin savunma kurallari).</summary>
    public void FireForMove(Vector2 direction, GameObject creator, int moveThreat)
    {
        moveThreatId = moveThreat;
        Fire(direction, creator);
    }

    private void OnDestroy()
    {
        if (threatId != 0) CombatCore.Threats.Expire(threatId, CombatCore.Now);
    }

    [Header("Projectile Settings")]
    public float speed = 5f;
    public float damage = 15f;
    public float lifeTime = 5f;

    [Header("Deflect Settings")]
    public bool isDeflectable = true;
    public Color normalColor = Color.cyan;
    public Color deflectedColor = Color.yellow;

    [HideInInspector] public GameObject owner;
    private GameObject sourceOwner;

    public GameObject ObjectOwner => owner;
    public GameObject SourceOwner => sourceOwner;
    public bool IsDeflected => hasBeenDeflected;
    public bool CanBeDeflected => true;

    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private bool hasBeenDeflected;
    private float remainingLife;
    private int remainingPierceCount;
    private int splitCount;
    private float splitDamageMultiplier = 0.5f;
    private float splitAngleSpread = 20f;
    private float splitSpeedMultiplier = 1f;
    private bool hasSpawnedSplits;
    private ProjectileVisual3D visual3D;
    private readonly HashSet<int> hitTargets = new HashSet<int>();

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponentInChildren<SpriteRenderer>();
        remainingLife = lifeTime;

        if (sr != null)
        {
            WorldSortingUtility.ApplySorting(sr, WorldSortingLayers.Projectiles, sr.sortingOrder);
            sr.color = normalColor;
        }

        // 2.5D: sprite yerine prosedurel 3D gorsel (yalniz gorunum)
        visual3D = GetComponent<ProjectileVisual3D>();
        if (visual3D == null)
            visual3D = gameObject.AddComponent<ProjectileVisual3D>();
    }

    private void Update()
    {
        if (closed) return;
        remainingLife -= Time.deltaTime;
        if (remainingLife <= 0f)
            Close();
        else if (!hasBeenDeflected)
            TrackDecoyPath();
    }

    // Kirik Suret (D09): mermi suretin konumundan gercekten gectiyse (duvara carpmadan) surete nisanli saldiri temas eder.
    private Vector2 lastPathPoint;
    private bool hasPathPoint;
    private GameObject cachedSourceObject;
    private EnemyBase cachedSourceEnemy;

    private void TrackDecoyPath()
    {
        Vector2 p = transform.position;
        if (hasPathPoint)
        {
            GameObject src = sourceOwner != null ? sourceOwner : owner;
            if (src != cachedSourceObject)
            {
                cachedSourceObject = src;
                cachedSourceEnemy = src != null ? src.GetComponentInParent<EnemyBase>() : null;
            }
            if (cachedSourceEnemy != null) PerkHooks.EnemyProjectileMoved(cachedSourceEnemy, lastPathPoint, p);
        }
        lastPathPoint = p;
        hasPathPoint = true;
    }

    public void Fire(Vector2 direction, GameObject creator = null)
    {
        owner = creator;
        if (sourceOwner == null)
            sourceOwner = creator;

        ApplyVelocity(direction.normalized * speed);
        EnsureThreat();
    }

    public void Deflect(DeflectContext context)
    {
        if (closed || !isDeflectable || hasBeenDeflected)
            return;

        hasBeenDeflected = true;
        sourceOwner = owner != null ? owner : sourceOwner;
        owner = context.newOwner;
        if (reflectRoot == 0) reflectRoot = ThreatBridge.RootOf(threatId);

        remainingPierceCount = Mathf.Max(0, context.pierceCount);
        splitCount = Mathf.Max(0, context.splitCount);
        splitDamageMultiplier = Mathf.Max(0f, context.splitDamageMultiplier);
        splitAngleSpread = Mathf.Max(0f, context.splitAngleSpread);
        splitSpeedMultiplier = Mathf.Max(0.05f, context.splitSpeedMultiplier);

        damage *= Mathf.Max(0f, context.damageMultiplier);

        // Perk kancasi (Projectile ile ayni kapi): yansitilan mermi saklanabilir; yakalanan mermi bir kez kapanir.
        if (PerkHooks.TryCaptureDeflectedProjectile(gameObject, damage, reflectRoot, sourceOwner))
        {
            Close();
            return;
        }

        speed *= Mathf.Max(0.05f, context.speedMultiplier);
        remainingLife = Mathf.Max(remainingLife, lifeTime + 2f);
        hitTargets.Clear();

        Vector2 direction = ResolveDeflectDirection(context);
        ApplyVelocity(direction * speed);

        if (sr != null)
            sr.color = deflectedColor;
        visual3D?.SetDeflected();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (closed)
            return;
        if (owner != null && other.gameObject == owner)
            return;

        if (IsSolidEnvironmentHit(other))
        {
            // Perk kancasi: yansitilmis mermi engele carpti (ikincil etki; birincil odul uretmez).
            if (hasBeenDeflected)
                PerkHooks.ReflectedProjectileBlocked(transform.position, reflectRoot);
            Close();
            return;
        }

        IDamageable damageable = other.GetComponent<IDamageable>();
        if (damageable == null)
            return;

        bool isHittingEnemy = other.CompareTag("Enemy");
        if (isHittingEnemy && !hasBeenDeflected)
            return;

        bool playerThreatHit = false;
        if (other.CompareTag("Player") && !hasBeenDeflected)
        {
            // Tek savunma sonucu: saptirma, kacinma ve hasar ayni tehdit kimligini cozer.
            EnsureThreat();
            ParrySystem parry = other.GetComponent<ParrySystem>();
            if (ParryAllowed &&
                parry != null &&
                parry.TryDeflect(transform.position, gameObject, threatId))
            {
                Deflect(BuildDeflectContext(other.gameObject, other.transform.position));
                return;
            }

            if (ThreatBridge.TryDodge(other.GetComponent<PlayerController>(), threatId, true, this))
            {
                Close();
                return;
            }
            // Perk kancasi (Projectile ile ayni kapi): savunulmamis, sektirilebilir mermi sinirli bir kaynakla engellenebilir.
            if (ParryAllowed && PerkHooks.TryInterceptProjectile(gameObject, threatId, damage))
            {
                Close();
                return;
            }
            playerThreatHit = true;
        }

        int targetId = other.GetEntityId().GetHashCode();
        if (!hitTargets.Add(targetId))
            return;

        EnemyBase enemyTarget = other.GetComponent<EnemyBase>();
        if (hasBeenDeflected && isHittingEnemy && enemyTarget != null)
        {
            float healthBefore = enemyTarget.CurrentHealth;
            EnemyDamageUtility.ApplyDamage(
                enemyTarget,
                damage,
                EnemyDamageSource.ProjectileDeflect,
                owner,
                rb != null && rb.linearVelocity.sqrMagnitude > 0.001f ? rb.linearVelocity.normalized : Vector2.zero,
                0.8f,
                isParryCounter: true,
                isPerfectTiming: true);
            // Yalniz gercekten dusen can ilerlemedir (faz gecisindeki boss hasari yok sayar: olgu yok).
            ThreatBridge.PublishReflectHit(ref reflectRoot, reflectFragment, ref reflectHits, threatId, enemyTarget, healthBefore);
        }
        else if (playerThreatHit)
        {
            EnemyBase sourceEnemy = sourceOwner != null ? sourceOwner.GetComponentInParent<EnemyBase>() : null;
            // V3: Gard / Kanli Kabul yonu merminin gercek yaklasmasindan (hizin tersi), atanin anlik konumundan degil.
            Vector2 approach = rb != null ? -rb.linearVelocity : Vector2.zero;
            if (!ThreatBridge.ApplyHit(other.gameObject, threatId, damage, sourceEnemy, approach, null, out _))
            {
                Close(); // tehdit zaten savunuldu: hasar yok
                return;
            }
        }
        else
        {
            damageable.TakeDamage(damage);
        }

        if (hasBeenDeflected && isHittingEnemy)
        {
            CombatCallout.Show(CalloutCatalog.DeflectHit, transform.position + Vector3.up);

            TrySpawnSplitProjectiles();

            if (remainingPierceCount > 0)
            {
                remainingPierceCount--;
                return;
            }
        }

        Close();
    }

    /// <summary>
    /// Kati engel mi (Projectile ile ayni kural). Projede "Environment" katmani yok; arena ve siperler Default katmandadir.
    /// Eskiden yalniz o katmana bakildigi icin boss mermisi duvar ve siperlerden geciyordu (Docs/design/kosu-yapisi.md).
    /// Yarik (ProjectilePassThrough) gecirir; tetikler, oyuncu, dusmanlar, hasar alanlar ve diger mermiler engel degildir.
    /// Warden'in yasayan duvari yalniz sektirilmis mermiyi keser (Projectile ile ayni).
    /// </summary>
    private bool IsSolidEnvironmentHit(Collider2D other) => IsSolidFor(other, hasBeenDeflected);

    /// <summary>
    /// M/K (K13): sahibinden yeni cikan (sektirilmemis) mermiyi bu carpistirici durdurur mu. Atis hatti denetimi (EnemyBoss
    /// VolleyClear) merminin kendi kuraliyla ayni karari okur.
    /// </summary>
    public static bool BlocksVolley(Collider2D other) => IsSolidFor(other, false);

    private static bool IsSolidFor(Collider2D other, bool deflected)
    {
        if (other == null || ProjectilePassThrough.Lets(other))
            return false;
        if (other.GetComponent<WardenLivingWallSegment>() != null)
            return deflected;
        if (other.gameObject.layer == LayerMask.NameToLayer("Environment"))
            return true;
        if (other.isTrigger || other.CompareTag("Player") || other.CompareTag("Enemy"))
            return false;
        if (other.GetComponent<IDamageable>() != null)
            return false;
        if (other.GetComponent<Projectile>() != null || other.GetComponent<BossProjectile>() != null)
            return false;
        // Saldiran ve hedefin govde parcalari (ayri carpistirici cocuk) engel sayilmaz.
        if (other.GetComponentInParent<EnemyBase>() != null || other.GetComponentInParent<PlayerCombat>() != null)
            return false;
        return true;
    }

    private DeflectContext BuildDeflectContext(GameObject newOwner, Vector3 deflectOrigin)
    {
        ParrySystem parry = newOwner != null ? newOwner.GetComponent<ParrySystem>() : null;
        DeflectContext context = parry != null ? parry.BuildDeflectContext() : DeflectContext.Default(newOwner);
        Vector2 normal = ((Vector2)transform.position - (Vector2)deflectOrigin).normalized;
        if (normal.sqrMagnitude > 0.001f)
        {
            context.useSurfaceNormal = true;
            context.deflectSurfaceNormal = normal;
        }

        return context;
    }

    private Vector2 ResolveDeflectDirection(DeflectContext context)
    {
        if (context.useSurfaceNormal)
        {
            Vector2 incoming = rb != null && rb.linearVelocity.sqrMagnitude > 0.001f
                ? rb.linearVelocity.normalized
                : Vector2.zero;
            Vector2 surfaceNormal = context.deflectSurfaceNormal.normalized;
            if (incoming.sqrMagnitude > 0.001f && surfaceNormal.sqrMagnitude > 0.001f)
            {
                Vector2 reflected = Vector2.Reflect(incoming, surfaceNormal).normalized;
                if (reflected.sqrMagnitude > 0.001f)
                    return reflected;
            }
        }

        // V3 (tasarim 3.2): yon gercek yaklasmadan (hizin tersi) gelir; saldiranin ANLIK konumuna nisan alan eski yedek
        // yol kaldirildi.
        if (rb != null && rb.linearVelocity.sqrMagnitude > 0.001f)
            return -rb.linearVelocity.normalized;

        return Vector2.left;
    }

    private void ApplyVelocity(Vector2 velocity)
    {
        if (rb != null)
            rb.linearVelocity = velocity;

        if (velocity.sqrMagnitude > 0.001f)
        {
            float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    private void TrySpawnSplitProjectiles()
    {
        if (!hasBeenDeflected || hasSpawnedSplits || splitCount <= 0)
            return;

        hasSpawnedSplits = true;
        Vector2 baseVelocity = rb != null && rb.linearVelocity.sqrMagnitude > 0.001f
            ? rb.linearVelocity
            : Vector2.left * speed;

        for (int i = 0; i < splitCount; i++)
        {
            float t = splitCount == 1 ? 0.5f : i / (float)(splitCount - 1);
            float angleOffset = Mathf.Lerp(-splitAngleSpread * 0.5f, splitAngleSpread * 0.5f, t);
            Vector2 splitVelocity = Quaternion.Euler(0f, 0f, angleOffset) * baseVelocity.normalized * (speed * splitSpeedMultiplier);

            GameObject cloneObj = Instantiate(gameObject, transform.position, Quaternion.identity);
            BossProjectile clone = cloneObj.GetComponent<BossProjectile>();
            if (clone == null)
                continue;

            if (reflectRoot == 0) reflectRoot = ThreatBridge.RootOf(threatId);
            clone.ConfigureSplitClone(owner, sourceOwner, damage * splitDamageMultiplier, splitVelocity, reflectRoot);
        }
    }

    private void ConfigureSplitClone(GameObject currentOwner, GameObject originalSourceOwner, float newDamage, Vector2 velocity, long parentRoot)
    {
        // Parca ana yansimanin kokunu paylasir ve ikincildir.
        threatId = 0;
        reflectRoot = parentRoot;
        reflectFragment = true;
        owner = currentOwner;
        sourceOwner = originalSourceOwner;
        damage = newDamage;
        speed = velocity.magnitude;
        remainingLife = Mathf.Max(1f, lifeTime * 0.5f);
        hasBeenDeflected = true;
        remainingPierceCount = 0;
        splitCount = 0;
        hasSpawnedSplits = true;
        hitTargets.Clear();

        if (sr != null)
            sr.color = deflectedColor;
        visual3D?.SetDeflected();

        ApplyVelocity(velocity);
    }
}
