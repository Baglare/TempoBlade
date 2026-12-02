using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Intihar bombacisi - karar motorunda. Icgudusel. Arketip listesinde Berserker ailesinin "tehlike" varyantidir: tek ve
/// kesilmesi zor bir alan darbesi, ardindan kendisi yok olur (EnemyMoveLibrary.Family).
///  - Yaklasma: oyuncuya kosar (T2+ yanindaki yoldasin obur yanindan sikistirir); butce yoksa patlamadan cevresinde dolasir.
///  - Fitil (fuse): alan tehdidi (maliyet 2), kirmizi cember ve buyume ile okunur. Hazirligin ilk yarisinda sersemletilirse
///    fitil soner (kesilen dusman vurmaz); sonrasi super zirhli (yalniz denge kirilmasi keser). Fitil tempoyla kisalmaz.
///  - Patlama: kusursuz parry patlamayi sondurur (dusman olur, hasar yok); dokunulmazlik kacinma olgusudur.
///  - Zincir (T3): patlama yakindaki Kamikaze'lerin zincir fitilini tutusturur (zorunlu hamle; muaf ama butceyi tuketir).
///  - Elit Kararsiz Cekirdek: olumde cekirdek birakir (eski mekanik).
/// </summary>
public class EnemyKamikaze : EnemyBrain
{
    [System.Serializable]
    public class KamikazeTempoConfig
    {
        public TempoTierFloatValue rushSpeedMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1.12f, t2 = 1.12f, t3 = 1.25f };
        [Tooltip("Fitil suresi carpani; yalniz 1'in ustu uygulanir (adalet kurali: kisalmaz).")]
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
    [Tooltip("Fitil suresi (saniye). Oyuncunun parry/dodge yapabilecegi pencere; en az agir saldiri tabani.")]
    public float telegraphDuration = 0.45f;

    [Header("Tempo")]
    public KamikazeTempoConfig tempoConfig = new KamikazeTempoConfig();

    [Header("Animasyon")]
    [SerializeField] private float deathAnimDuration = 0.5f;

    private Vector3 originalScale;
    private GameObject indicatorObj;
    private LineRenderer aoeIndicator;
    private bool spawnedUnstableCore;
    private bool chainPrimed;
    private bool chainPending;
    private Vector2 fuseCenter;
    private Collider2D[] explosionHitBuffer = new Collider2D[16];

    protected override EnemyArchetype Archetype => EnemyArchetype.Kamikaze;
    protected override float DetectRange => detectionRange;
    protected override float BaseMoveSpeed => rushSpeed * tempoConfig.rushSpeedMultiplier.Evaluate(CurrentTempoTier);
    protected override float PreferredRange => explosionRange * 0.8f;
    // Zincir fitili durdurulamaz: butceden muaf ama tuketir.
    protected override bool BudgetExemptFor(AttackDefinition move) => move.id == "chain_fuse";

    protected override bool SkipsStrikeGate(AttackDefinition move) => move.id == "chain_fuse";

    protected override void Start()
    {
        base.Start();
        deathDelay = ResolveDeathAnimationDelay(deathAnimDuration);
        originalScale = transform.localScale;
    }

    protected override void OnMovesBuilt(List<AttackDefinition> moves)
    {
        foreach (AttackDefinition m in moves)
        {
            m.windup = Mathf.Max(0.35f, telegraphDuration);
            m.reach = explosionRadius;
            if (m.id == "fuse") m.maxRange = explosionRange;
        }
    }

    protected override float WindupScale(AttackDefinition move) => tempoConfig.telegraphDurationMultiplier.Evaluate(CurrentTempoTier);

    protected override bool CanUseMove(AttackDefinition move, float now) => move.id != "chain_fuse" || chainPending;

    protected override AttackDefinition ForcedNextMove(float now) => chainPending ? FindMove("chain_fuse") : null;

    protected override float MoveDamage(AttackDefinition move) => GetEffectiveDamage(explosionDamage);

    protected override void ShapeIncomingDamage(ref EnemyDamagePayload payload)
    {
        if (CurrentTempoTier == TempoManager.TempoTier.T3)
            payload.healthDamage *= tempoConfig.t3IncomingDamageMultiplier;
    }

    // ───────────────────────── yaklasma ─────────────────────────

    protected override void TickPositioning(float now, float dist, bool refused)
    {
        if (PlayerTransform == null) { Motor.Stop(); return; }
        if (refused) { base.TickPositioning(now, dist, true); return; }
        Vector2 target = GetChaseTargetPosition();
        Motor.MoveTo(target, GetEffectiveMoveSpeed(BaseMoveSpeed), explosionRange * 0.6f);
        ApplyFacing(target.x);
    }

    private Vector2 GetChaseTargetPosition()
    {
        Vector2 playerPosition = PlayerTransform.position;
        if (CurrentTempoTier < TempoManager.TempoTier.T2) return playerPosition;
        IReadOnlyList<EnemyBase> allEnemies = EnemyBase.ActiveEnemies;
        for (int i = 0; i < allEnemies.Count; i++)
        {
            EnemyBase enemy = allEnemies[i];
            if (enemy == null || enemy == this || enemy.CurrentHealth <= 0f || !enemy.gameObject.activeInHierarchy) continue;
            if (Vector2.Distance(transform.position, enemy.transform.position) > 2.5f) continue;
            Vector2 toPlayer = (playerPosition - (Vector2)transform.position).normalized;
            if (toPlayer.sqrMagnitude <= 0.001f) return playerPosition;
            Vector2 perpendicular = new Vector2(-toPlayer.y, toPlayer.x);
            float side = Mathf.Sign(Vector2.Dot(perpendicular, (Vector2)enemy.transform.position - playerPosition));
            if (Mathf.Approximately(side, 0f)) side = 1f;
            return playerPosition + perpendicular * side * tempoConfig.t2SqueezeOffsetDistance;
        }
        return playerPosition;
    }

    // ───────────────────────── fitil ─────────────────────────

    protected override void OnMovePrepare(AttackDefinition move, float windup)
    {
        chainPending = false;
        // Fitil basinda aninda durur ve patlama merkezi BIR KEZ sabitlenir (inceleme 5, madde 10): cizilen cember, alan
        // tehdidinin dairesi ve patlamanin hasar sorgusu ayni merkezi kullanir (kosudan kalan kayma cemberi kaydirmaz).
        Motor.Halt();
        fuseCenter = transform.position;
        ThreatBridge.SetAreaCircle(CurrentThreatId, fuseCenter, explosionRadius);
        EmitCombatAction(EnemyCombatActionType.Skill);
        ShowIndicator();
    }

    protected override void OnPrepareTick(AttackDefinition move, float now)
    {
        float t = Machine.Progress01(now);
        transform.localScale = Vector3.Lerp(originalScale, originalScale * 1.5f, t);
        if (aoeIndicator != null)
        {
            Color c = new Color(1f, 0.1f, 0.1f, Mathf.Lerp(0.1f, 0.6f, t));
            aoeIndicator.startColor = c;
            aoeIndicator.endColor = c;
        }
    }

    protected override void ExecuteCommit(AttackDefinition move)
    {
        HideIndicator();
        Explode();
    }

    protected override void OnMoveInterrupted(AttackDefinition move, bool feint)
    {
        // Fitil sondu: buyume ve isaret geri alinir.
        HideIndicator();
        transform.localScale = originalScale;
    }

    private void Explode()
    {
        if (IsDying) return;
        int threatId = CurrentThreatId; // fitilin tek tehdit kimligi (TelegraphMove)
        ThreatBridge.MarkActive(threatId);

        // Once gercek alan temasi (inceleme 5, madde 9): oyuncu patlama dairesinin icinde mi (fitil basindaki sabit merkez).
        Collider2D playerHit = null;
        int hitCount = CombatPhysicsQueryUtility.OverlapCircleAllLayers(fuseCenter, explosionRadius, ref explosionHitBuffer, 16);
        for (int i = 0; i < hitCount; i++)
        {
            Collider2D hit = explosionHitBuffer[i];
            if (hit != null && hit.CompareTag("Player")) { playerHit = hit; break; }
        }

        // Parry ve hasar yalniz bu temas uzerinden: alan disindan parry odulu ya da sondurme yok.
        if (playerHit != null)
        {
            ParrySystem parry = playerHit.GetComponent<ParrySystem>();
            if (parry != null && parry.IsParryActive && parry.TryBlockMelee(fuseCenter, gameObject, threatId))
            {
                TriggerNearbyChain();
                Die();
                return;
            }
            EnemyPlayerHitUtility.ApplyAreaHit(this, playerHit, GetEffectiveDamage(explosionDamage), threatId);
        }
        TriggerNearbyChain();
        Die();
    }

    private void TriggerNearbyChain()
    {
        if (CurrentTempoTier != TempoManager.TempoTier.T3) return;
        int hitCount = CombatPhysicsQueryUtility.OverlapCircleAllLayers(transform.position, tempoConfig.t3ChainReactionRadius, ref explosionHitBuffer, 16);
        for (int i = 0; i < hitCount; i++)
        {
            Collider2D hit = explosionHitBuffer[i];
            if (hit == null) continue;
            EnemyKamikaze other = hit.GetComponent<EnemyKamikaze>();
            if (other == null || other == this) continue;
            other.PrimeFromChain();
        }
    }

    /// <summary>Zincir: bir sonraki karar aninda tam fitille (adil uyari) patlar; suren fitili hizlandirmaz.</summary>
    private void PrimeFromChain()
    {
        if (IsDying || chainPrimed) return;
        AttackDefinition m = CurrentMove;
        if (m != null && (BrainState == EnemyBrainState.Prepare || BrainState == EnemyBrainState.Commit)) return;
        chainPrimed = true;
        chainPending = true;
    }

    private void ShowIndicator()
    {
        HideIndicator();
        indicatorObj = new GameObject("Kamikaze_AoE_Indicator");
        indicatorObj.transform.SetParent(transform, false);
        indicatorObj.transform.localPosition = Vector3.zero;
        aoeIndicator = indicatorObj.AddComponent<LineRenderer>();
        aoeIndicator.startWidth = 0.08f;
        aoeIndicator.endWidth = 0.08f;
        aoeIndicator.positionCount = 41;
        aoeIndicator.useWorldSpace = true;
        aoeIndicator.material = new Material(Shader.Find("Sprites/Default"));
        aoeIndicator.startColor = new Color(1f, 0f, 0f, 0f);
        aoeIndicator.endColor = new Color(1f, 0f, 0f, 0f);
        Vector3 c = new Vector3(fuseCenter.x, fuseCenter.y, transform.position.z);
        for (int i = 0; i <= 40; i++)
        {
            float a = Mathf.Deg2Rad * (360f / 40f) * i;
            aoeIndicator.SetPosition(i, c + new Vector3(Mathf.Sin(a) * explosionRadius, Mathf.Cos(a) * explosionRadius, 0f));
        }
    }

    private void HideIndicator()
    {
        if (indicatorObj != null) Destroy(indicatorObj);
        indicatorObj = null;
        aoeIndicator = null;
    }

    protected override void OnDeathAnimationStart()
    {
        base.OnDeathAnimationStart();
        HideIndicator();
        transform.localScale = originalScale;
        TrySpawnUnstableCore();
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }

    private void TrySpawnUnstableCore()
    {
        if (spawnedUnstableCore || !HasEliteMechanic(EliteMechanicType.KamikazeUnstableCore) || ActiveEliteProfile == null) return;
        spawnedUnstableCore = true;
        GameObject coreObject = new GameObject("UnstableCore");
        coreObject.transform.position = transform.position;
        UnstableCoreObject core = coreObject.AddComponent<UnstableCoreObject>();
        core.Configure(ActiveEliteProfile.kamikazeUnstableCore, GetEffectiveDamage(explosionDamage), this);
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
