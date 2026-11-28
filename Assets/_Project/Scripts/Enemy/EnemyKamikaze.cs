using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Intihar bombacisi dusman.
/// Oyuncuyu fark edince kosar; patlama menziline girince telegraph baslar.
/// Perfect parry patlamayi iptal eder. Dodge i-frame ile hasar atlatilabilir.
/// </summary>
public class EnemyKamikaze : EnemyBase
{
    [System.Serializable]
    public class KamikazeTempoConfig
    {
        public TempoTierFloatValue rushSpeedMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1.12f, t2 = 1.12f, t3 = 1.25f };
        public TempoTierFloatValue telegraphDurationMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1f, t2 = 0.85f, t3 = 0.75f };
        public float t2SqueezeOffsetDistance = 1.1f;
        public float t3IncomingDamageMultiplier = 1.25f;
        public float t3ChainReactionRadius = 3.25f;
    }

    [Header("Kamikaze Settings")]
    public float detectionRange = 10f;
    public float explosionRange = 1.4f;
    public float explosionRadius = 2.5f;
    public float explosionDamage = 30f;
    public float rushSpeed = 7.5f;
    [Tooltip("Telegraph suresi (saniye). Oyuncunun parry/dodge yapabilecegi pencere.")]
    public float telegraphDuration = 0.45f;

    [Header("Tempo")]
    public KamikazeTempoConfig tempoConfig = new KamikazeTempoConfig();

    [Header("Animasyon")]
    [SerializeField] private float deathAnimDuration = 0.5f;

    private enum State { Wandering, Chasing, Telegraphing }
    private State state = State.Wandering;

    private Transform playerTransform;
    private Vector3 originalScale;

    private Vector2 wanderTarget;
    private float wanderTimer;
    private bool isDead;
    private bool chainPrimed;
    private GameObject indicatorObj;
    private bool spawnedUnstableCore;
    private Collider2D[] explosionHitBuffer = new Collider2D[16];

    protected override void Start()
    {
        base.Start();
        deathDelay = ResolveDeathAnimationDelay(deathAnimDuration);

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
            playerTransform = player.transform;

        originalScale = transform.localScale;

        SetNewWanderTarget();
    }

    private void Update()
    {
        if (isDead || isStunned || playerTransform == null)
            return;

        float dist = Vector2.Distance(transform.position, playerTransform.position);
        switch (state)
        {
            case State.Wandering:
                DoWander();
                if (dist <= detectionRange)
                    state = State.Chasing;
                break;

            case State.Chasing:
                if (dist > detectionRange * 1.4f)
                {
                    state = State.Wandering;
                    break;
                }

                Vector2 chaseTarget = GetChaseTargetPosition();
                MoveTowards(chaseTarget, GetEffectiveMoveSpeed(rushSpeed * tempoConfig.rushSpeedMultiplier.Evaluate(CurrentTempoTier)));
                FaceTarget(chaseTarget);

                // F3: patlama alan tehdididir (maliyet 2); butce yoksa patlamadan cevresinde dolasir.
                if (dist <= explosionRange && ReserveBlast(false))
                {
                    EmitCombatAction(EnemyCombatActionType.Skill);
                    state = State.Telegraphing;
                    StartCoroutine(TelegraphAndExplode());
                }
                break;
        }
    }

    public override void TakeDamage(float amount)
    {
        if (isDead)
            return;

        if (CurrentTempoTier == TempoManager.TempoTier.T3)
            amount *= tempoConfig.t3IncomingDamageMultiplier;

        base.TakeDamage(amount);
    }

    protected override void OnDeathAnimationStart()
    {
        isDead = true;
        StopAllCoroutines();

        if (indicatorObj != null)
            Destroy(indicatorObj);

        transform.localScale = originalScale;

        TrySpawnUnstableCore();

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.enabled = false;
    }

    private void DoWander()
    {
        wanderTimer -= Time.deltaTime;
        if (wanderTimer <= 0f || Vector2.Distance(transform.position, wanderTarget) < 0.5f)
            SetNewWanderTarget();

        float speed = GetEffectiveMoveSpeedFromData(2f);
        MoveTowards(wanderTarget, speed);

    }

    private void SetNewWanderTarget()
    {
        wanderTarget = (Vector2)transform.position + Random.insideUnitCircle.normalized * 4f;
        wanderTimer = Random.Range(2f, 4f);
    }

    private void MoveTowards(Vector2 target, float speed)
    {
        transform.position = Vector2.MoveTowards(transform.position, target, speed * Time.deltaTime);
    }

    private void FaceTarget(Vector2 target)
    {
        UpdateFacing(target.x);
    }

    private Vector2 GetChaseTargetPosition()
    {
        Vector2 playerPosition = playerTransform.position;
        if (CurrentTempoTier < TempoManager.TempoTier.T2)
            return playerPosition;

        IReadOnlyList<EnemyBase> allEnemies = EnemyBase.ActiveEnemies;
        for (int i = 0; i < allEnemies.Count; i++)
        {
            EnemyBase enemy = allEnemies[i];
            if (enemy == null || enemy == this || enemy.CurrentHealth <= 0f || !enemy.gameObject.activeInHierarchy)
                continue;

            if (Vector2.Distance(transform.position, enemy.transform.position) > 2.5f)
                continue;

            Vector2 toPlayer = (playerPosition - (Vector2)transform.position).normalized;
            if (toPlayer.sqrMagnitude <= 0.001f)
                return playerPosition;

            Vector2 perpendicular = new Vector2(-toPlayer.y, toPlayer.x);
            float side = Mathf.Sign(Vector2.Dot(perpendicular, (Vector2)enemy.transform.position - playerPosition));
            if (Mathf.Approximately(side, 0f))
                side = Random.value < 0.5f ? -1f : 1f;

            return playerPosition + perpendicular * side * tempoConfig.t2SqueezeOffsetDistance;
        }

        return playerPosition;
    }

    private IEnumerator TelegraphAndExplode()
    {
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        if (indicatorObj != null)
            Destroy(indicatorObj);

        indicatorObj = new GameObject("Kamikaze_AoE_Indicator");
        indicatorObj.transform.position = transform.position;
        LineRenderer aoeIndicator = indicatorObj.AddComponent<LineRenderer>();
        aoeIndicator.startWidth = 0.08f;
        aoeIndicator.endWidth = 0.08f;
        aoeIndicator.positionCount = 41;
        aoeIndicator.useWorldSpace = false;
        aoeIndicator.material = new Material(Shader.Find("Sprites/Default"));
        aoeIndicator.startColor = new Color(1f, 0f, 0f, 0f);
        aoeIndicator.endColor = new Color(1f, 0f, 0f, 0f);

        float angle = 0f;
        for (int i = 0; i <= 40; i++)
        {
            float x = Mathf.Sin(Mathf.Deg2Rad * angle) * explosionRadius;
            float y = Mathf.Cos(Mathf.Deg2Rad * angle) * explosionRadius;
            aoeIndicator.SetPosition(i, new Vector3(x, y, 0f));
            angle += 360f / 40f;
        }

        // F3 adalet: fitil tempoyla KISALMAZ (eski tablo T3'te x0.75 idi); en az agir saldiri tabani.
        float actualTelegraphDuration = telegraphDuration * Mathf.Max(1f, tempoConfig.telegraphDurationMultiplier.Evaluate(CurrentTempoTier));
        actualTelegraphDuration = CombatRules.FairWindup(actualTelegraphDuration, true);
        // Tehdit kimligi: kacilir, parry'lenir (patlamayi parry'lemek onu oldurur), carpisilmaz.
        TelegraphMove(BlastDefinition(), actualTelegraphDuration, Vector2.zero, 0f, 0f);

        float timer = 0f;
        while (timer < actualTelegraphDuration)
        {
            float t = timer / actualTelegraphDuration;
            transform.localScale = Vector3.Lerp(originalScale, originalScale * 1.5f, t);

            if (aoeIndicator != null)
            {
                aoeIndicator.startColor = new Color(1f, 0.1f, 0.1f, Mathf.Lerp(0.1f, 0.6f, t));
                aoeIndicator.endColor = new Color(1f, 0.1f, 0.1f, Mathf.Lerp(0.1f, 0.6f, t));
            }

            timer += Time.deltaTime;
            yield return null;
        }

        if (indicatorObj != null)
            Destroy(indicatorObj);

        Explode();
    }

    private void Explode()
    {
        if (isDead)
            return;

        int threatId = CurrentThreatId;
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        ParrySystem parry = playerObj != null ? playerObj.GetComponent<ParrySystem>() : null;
        if (parry != null && parry.IsParryActive && parry.TryBlockMelee(transform.position, gameObject, threatId))
        {
            CombatDirector.ReleaseFor(this);
            TriggerNearbyUnstableCores();
            Die();
            return;
        }

        // F3: patlama ortak alan yolundan (dokunulmazlik = kacinma olgusu, tek tehdit tek hasar).
        int hitCount = CombatPhysicsQueryUtility.OverlapCircleAllLayers(transform.position, explosionRadius, ref explosionHitBuffer, 16);
        for (int i = 0; i < hitCount; i++)
        {
            Collider2D hit = explosionHitBuffer[i];
            if (hit == null || !hit.CompareTag("Player"))
                continue;
            EnemyPlayerHitUtility.ApplyAreaHit(this, hit, GetEffectiveDamage(explosionDamage), threatId);
            break;
        }

        CombatDirector.ReleaseFor(this);
        TriggerNearbyUnstableCores();
        Die();
    }

    private static AttackDefinition blastDefinition;

    /// <summary>Patlamanin savunma verisi: alan (maliyet 2), parry'lenir, carpisilmaz, kacilir.</summary>
    private static AttackDefinition BlastDefinition()
    {
        if (blastDefinition == null)
        {
            blastDefinition = new AttackDefinition
            {
                id = "blast", motionIndex = EnemyMoveLibrary.MotionSlam, weight = ThreatWeight.Area, parryable = true,
                clashable = false, dodgeable = true, clashPower = 0f, threatCost = 2, windup = 0.35f, active = 0.1f
            };
        }
        return blastDefinition;
    }

    /// <summary>Patlama icin direktor butcesi. Zincirle tetiklenen patlama durdurulamaz (muaf ama tuketir).</summary>
    private bool ReserveBlast(bool forced)
    {
        CombatDirector d = CombatDirector.EnsureInstance();
        if (d == null) return true;
        float fuse = CombatRules.FairWindup(telegraphDuration, true) + 0.3f;
        return d.Reserve(this, 2, fuse, forced);
    }

    private void TriggerNearbyUnstableCores()
    {
        if (CurrentTempoTier != TempoManager.TempoTier.T3)
            return;

        int hitCount = CombatPhysicsQueryUtility.OverlapCircleAllLayers(transform.position, tempoConfig.t3ChainReactionRadius, ref explosionHitBuffer, 16);
        for (int i = 0; i < hitCount; i++)
        {
            Collider2D hit = explosionHitBuffer[i];
            if (hit == null)
                continue;

            EnemyKamikaze other = hit.GetComponent<EnemyKamikaze>();
            if (other == null || other == this)
                continue;

            other.PrimeFromChain();
        }
    }

    private void PrimeFromChain()
    {
        if (isDead || state == State.Telegraphing || chainPrimed)
            return;

        chainPrimed = true;
        ReserveBlast(true);
        state = State.Telegraphing;
        StartCoroutine(TelegraphAndExplode());
    }

    private void TrySpawnUnstableCore()
    {
        if (spawnedUnstableCore || !HasEliteMechanic(EliteMechanicType.KamikazeUnstableCore) || ActiveEliteProfile == null)
            return;

        spawnedUnstableCore = true;
        GameObject coreObject = new GameObject("UnstableCore");
        coreObject.transform.position = transform.position;
        UnstableCoreObject core = coreObject.AddComponent<UnstableCoreObject>();
        core.Configure(ActiveEliteProfile.kamikazeUnstableCore, GetEffectiveDamage(explosionDamage));
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, explosionRange);
        Gizmos.color = new Color(1f, 0.4f, 0f, 0.25f);
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}
