using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Keskin nisanci - karar motorunda (Caster ailesi, belge 10.2). Egitimli.
///  - Nisan kilitli atis (aim_shot): nisan cizgisi hazirligi gosterir; nisan yalniz hazirligin ilk %70'inde ve sinirli donus
///    hiziyla (aimTrackDegreesPerSecond, ilk kare dahil) izler, taahhutten sonra cizgi ve nisan donuktur. Hazirlik tempo ya da
///    baskiyla kisalmaz. Uzak saldirgan: sira beklemez ama butceyi tuketir. Mermi kendi tehdidini tasir.
///  - Yakina gelen oyuncudan saldiri olmayan atilmayla (reposition) uzaklasir, ardindan telegrafli kontrol atisi (control_shot).
///  - Elit Yanki Cizgisi: cizgiye basilinca zorunlu ikinci kilitli atis (echo_refire), yine tam hazirlikla.
/// </summary>
public class EnemyDeadeye : EnemyBrain
{
    [System.Serializable]
    public class DeadeyeTempoConfig
    {
        [Tooltip("Nisan suresi carpani; yalniz 1'in ustu uygulanir (adalet kurali: kisalmaz).")]
        public TempoTierFloatValue lockAimDurationMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 0.88f, t2 = 0.88f, t3 = 0.72f };
        public TempoTierFloatValue movementRefreshMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 0.82f, t2 = 0.72f, t3 = 0.68f };
        public TempoTierFloatValue repositionSampleMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1f, t2 = 1.5f, t3 = 1.8f };
        public float t3ShotDamageMultiplier = 1.25f;
        public float t3ProjectileSpeedMultiplier = 1.2f;
        public float t3RecoveryDuration = 0.55f;
        public Color t3TelegraphColor = new Color(0.95f, 0.88f, 1f, 1f);
        public float t3TelegraphWidthMultiplier = 1.4f;
    }

    [Header("Shot")]
    public GameObject projectilePrefab;
    public Transform firePoint;
    public float preferredRange = 10f;
    public float minimumRange = 5.5f;
    public float maximumRange = 14f;
    public float firePermissionRange = 12.5f;
    public float shotCooldown = 3.1f;
    public float lockAimDuration = 0.95f;
    [Tooltip("Kilit oncesi nisanin en yuksek donus hizi (derece/sn); karar motorundaki takip siniri.")]
    public float aimTrackDegreesPerSecond = 220f;
    public Color lockAimColor = new Color(0.78f, 0.68f, 1f, 0.95f); // temaya uygun (kullanici karari 2026-12-02)
    public float telegraphStartWidth = 0.04f;
    public float telegraphEndWidth = 0.12f;

    [Header("Reposition Dash")]
    public float repositionTriggerRange = 3.2f;
    public float repositionDuration = 0.24f;
    public float repositionSpeed = 11f;
    public float repositionCooldown = 3.75f;
    public GameObject controlShotPrefab;
    public float controlShotLifeTimeOverride = 0.9f;

    [Header("Movement")]
    public float movementRefreshInterval = 0.3f;
    public float movementTolerance = 0.2f;
    public int repositionSampleCount = 10;
    public float tacticalSearchRadius = 4f;
    public LayerMask lineOfSightMask = Physics2D.DefaultRaycastLayers;

    [Header("Tempo")]
    public DeadeyeTempoConfig tempoConfig = new DeadeyeTempoConfig();

    [Header("Animation")]
    [SerializeField] private float deathAnimDuration = 0.7f;

    private EnemyAimTelegraph aimTelegraph;
    private DeadeyeEchoLine activeEchoLine;
    private float nextMoveRefreshTime;
    private Vector2 desiredMoveTarget;
    private bool suppressEchoLineForNextShot;
    private string queuedMove;
    private float queuedUntil;
    private Vector2 repositionDir = Vector2.right;

    protected override EnemyArchetype Archetype => EnemyArchetype.Deadeye;
    // V3 P7: menzilli saldirgan butce icindedir (oncelikli kira: sira beklemez ama kapasiteye sigmali).
    protected override bool BudgetExempt => true;
    protected override float ProjectileSpeedFor(AttackDefinition move) => PrefabProjectileSpeed(projectilePrefab);
    protected override Vector2 ShotOrigin => Origin;
    protected override float DetectRange => Mathf.Max(maximumRange, enemyData != null ? enemyData.detectionRange : 8f);
    protected override float PreferredRange => preferredRange;
    protected override float BaseMoveSpeed
    {
        get
        {
            float s = enemyData != null ? enemyData.moveSpeed : 3f;
            if (HasEliteMechanic(EliteMechanicType.DeadeyeEchoLine) && activeEchoLine != null && activeEchoLine.IsActive && ActiveEliteProfile != null)
                s *= ActiveEliteProfile.deadeyeEchoLine.mobilityMultiplierWhileActive;
            return s;
        }
    }

    private Vector2 Origin => firePoint != null ? (Vector2)firePoint.position : (Vector2)transform.position;

    protected override void Start()
    {
        base.Start();
        deathDelay = ResolveDeathAnimationDelay(deathAnimDuration);
        aimTelegraph = GetComponent<EnemyAimTelegraph>();
        if (aimTelegraph == null) aimTelegraph = gameObject.AddComponent<EnemyAimTelegraph>();
        desiredMoveTarget = transform.position;
        RefreshTelegraphStyle();
    }

    protected override void OnMovesBuilt(List<AttackDefinition> moves)
    {
        foreach (AttackDefinition m in moves)
        {
            switch (m.id)
            {
                case "aim_shot":
                    ConfigureLockShot(m, lockAimDuration);
                    m.minRange = minimumRange;
                    m.maxRange = maximumRange;
                    m.cooldown = shotCooldown;
                    break;
                case "echo_refire":
                    if (ActiveEliteProfile != null && ActiveEliteProfile.deadeyeEchoLine != null)
                        ConfigureLockShot(m, ActiveEliteProfile.deadeyeEchoLine.refireLockAimDuration);
                    break;
                case "reposition":
                    m.maxRange = repositionTriggerRange;
                    m.active = Mathf.Max(0.05f, repositionDuration);
                    m.lungeDistance = repositionSpeed * repositionDuration;
                    m.cooldown = repositionCooldown;
                    break;
            }
        }
    }

    // Kilitli atis: son %30'unda (en az 0.15 sn) nisan donuk; izleme o ana kadar sinirli donusle.
    private void ConfigureLockShot(AttackDefinition m, float duration)
    {
        float w = Mathf.Max(0.35f, duration);
        m.windup = w;
        float lockFor = Mathf.Max(0.15f, w * 0.3f);
        m.commitAt01 = Mathf.Clamp01((w - lockFor) / w);
        m.trackSeconds = w - lockFor;
        m.trackDegreesPerSecond = aimTrackDegreesPerSecond;
    }

    protected override float WindupScale(AttackDefinition move) =>
        move.id == "aim_shot" ? tempoConfig.lockAimDurationMultiplier.Evaluate(CurrentTempoTier) : 1f;

    protected override void OnTempoTierChanged(TempoManager.TempoTier tier)
    {
        base.OnTempoTierChanged(tier);
        RefreshTelegraphStyle();
    }

    protected override AttackDefinition ForcedNextMove(float now)
    {
        if (string.IsNullOrEmpty(queuedMove)) return null;
        if (now > queuedUntil) { queuedMove = null; return null; }
        return FindMove(queuedMove);
    }

    private void Queue(string id, float seconds)
    {
        queuedMove = id;
        queuedUntil = Time.time + seconds;
    }

    // ───────────────────────── hamleler ─────────────────────────

    protected override void OnMovePrepare(AttackDefinition move, float windup)
    {
        if (move.id == queuedMove) queuedMove = null;
        if (move.id == "aim_shot" || move.id == "echo_refire")
        {
            move.recovery = CurrentTempoTier == TempoManager.TempoTier.T3 ? tempoConfig.t3RecoveryDuration : 0.2f;
            if (move.id == "echo_refire") suppressEchoLineForNextShot = true;
            ShowAimLine();
            return;
        }
        if (move.id == "control_shot")
        {
            ShowAimLine();
            return;
        }
        if (move.id == "reposition" && PlayerTransform != null)
        {
            aimTelegraph?.Hide();
            EmitCombatAction(EnemyCombatActionType.Dash);
            Vector2 escape;
            if (!RangedTacticalMovementUtility.TryFindEscapePoint(transform, PlayerTransform.position, repositionTriggerRange + 1.8f, 140f, 8, transform, out escape))
                escape = (Vector2)transform.position + ((Vector2)transform.position - (Vector2)PlayerTransform.position).normalized * (repositionTriggerRange + 1.5f);
            Vector2 d = escape - (Vector2)transform.position;
            repositionDir = d.sqrMagnitude > 0.001f ? d.normalized : Vector2.right;
        }
    }

    // Nisan cizgisi karar motorunun nisanidir: izleme siniri ve taahhut kilidi cizgide gorunur.
    protected override void OnPrepareTick(AttackDefinition move, float now)
    {
        if (EnemyMoveLibrary.IsRangedMotion(move.motionIndex)) ShowAimLine();
    }

    private void ShowAimLine()
    {
        if (aimTelegraph == null) return;
        Vector2 o = Origin;
        aimTelegraph.Show(o, o + Aim * maximumRange);
    }

    protected override Vector2 CommitLungeDirection(AttackDefinition move) => move.id == "reposition" ? repositionDir : Aim;

    protected override void ExecuteCommit(AttackDefinition move)
    {
        aimTelegraph?.Hide();
        switch (move.id)
        {
            case "aim_shot":
            case "echo_refire":
                FireProjectile(projectilePrefab, Aim, false);
                break;
            case "control_shot":
                FireProjectile(controlShotPrefab != null ? controlShotPrefab : projectilePrefab, Aim, true);
                break;
        }
    }

    protected override void OnMoveFinished(AttackDefinition move)
    {
        if (move.id == "reposition") Queue("control_shot", 0.8f);
    }

    protected override void OnMoveRecover(AttackDefinition move) { aimTelegraph?.Hide(); }

    protected override void OnMoveInterrupted(AttackDefinition move, bool feint)
    {
        aimTelegraph?.Hide();
        queuedMove = null;
        suppressEchoLineForNextShot = false;
    }

    // ───────────────────────── konumlanma ─────────────────────────

    protected override void TickPositioning(float now, float dist, bool refused)
    {
        if (PlayerTransform == null) { Motor.Stop(); return; }
        if (now >= nextMoveRefreshTime)
        {
            int samples = Mathf.RoundToInt(repositionSampleCount * tempoConfig.repositionSampleMultiplier.Evaluate(CurrentTempoTier));
            RangedTacticalDecision decision = RangedTacticalMovementUtility.EvaluatePosition(
                transform, PlayerTransform, Origin, preferredRange, firePermissionRange, tacticalSearchRadius, samples, transform);
            bool los = EnemyLineOfSightUtility.HasLineOfSight(Origin, PlayerTransform, lineOfSightMask, transform);
            desiredMoveTarget = decision.foundBetterPosition ? decision.moveTarget : ChooseMovementTarget(los, dist);
            nextMoveRefreshTime = now + Mathf.Max(0.08f, movementRefreshInterval * tempoConfig.movementRefreshMultiplier.Evaluate(CurrentTempoTier));
        }
        if (((Vector2)transform.position - desiredMoveTarget).magnitude > movementTolerance)
            Motor.MoveTo(desiredMoveTarget, GetEffectiveMoveSpeed(BaseMoveSpeed), movementTolerance);
        else
            Motor.Stop();
    }

    private Vector2 ChooseMovementTarget(bool hasLineOfSight, float distanceToPlayer)
    {
        Vector2 self = transform.position;
        Vector2 player = PlayerTransform.position;
        if (distanceToPlayer < minimumRange)
        {
            Vector2 away = (self - player).normalized;
            if (away.sqrMagnitude <= 0.001f) away = Vector2.right;
            return self + away * (preferredRange - distanceToPlayer + 1.5f);
        }
        if (distanceToPlayer > maximumRange)
            return player - (player - self).normalized * preferredRange;
        if (hasLineOfSight)
            return self;

        Vector2 best = self;
        float bestScore = float.MinValue;
        int samples = Mathf.Max(4, Mathf.RoundToInt(repositionSampleCount * tempoConfig.repositionSampleMultiplier.Evaluate(CurrentTempoTier)));
        for (int i = 0; i < samples; i++)
        {
            Vector2 dir = Quaternion.Euler(0f, 0f, (360f / samples) * i) * Vector2.right;
            Vector2 candidate = player + dir * preferredRange;
            float score = EnemyLineOfSightUtility.HasLineOfSight(candidate, PlayerTransform, lineOfSightMask, transform) ? 100f : 0f;
            score -= Vector2.Distance(self, candidate) * 0.35f;
            score -= Mathf.Abs(Vector2.Distance(candidate, player) - preferredRange) * 2f;
            if (CurrentTempoTier >= TempoManager.TempoTier.T2)
                score += Mathf.Max(0f, Vector2.Dot((candidate - player).normalized, (self - player).normalized)) * 4f;
            if (score > bestScore) { bestScore = score; best = candidate; }
        }
        return best;
    }

    // ───────────────────────── mermi ve yanki cizgisi ─────────────────────────

    private void FireProjectile(GameObject prefab, Vector2 direction, bool isControlShot)
    {
        if (prefab == null || firePoint == null) return;
        GameObject projObj = Instantiate(prefab, firePoint.position, Quaternion.identity);
        Projectile projectile = projObj.GetComponent<Projectile>();
        if (projectile == null) return;
        projectile.owner = gameObject;
        projectile.damage = GetEffectiveDamageFromData(projectile.damage);
        if (isControlShot)
            projectile.lifeTime = Mathf.Min(projectile.lifeTime, controlShotLifeTimeOverride);
        else if (CurrentTempoTier == TempoManager.TempoTier.T3)
        {
            projectile.damage *= tempoConfig.t3ShotDamageMultiplier;
            projectile.speed *= tempoConfig.t3ProjectileSpeedMultiplier;
            projObj.transform.localScale *= 1.1f;
        }
        projectile.Launch(direction);

        if (!isControlShot && HasEliteMechanic(EliteMechanicType.DeadeyeEchoLine) && ActiveEliteProfile != null && !suppressEchoLineForNextShot)
            SpawnEchoLine(direction);
        if (!isControlShot) suppressEchoLineForNextShot = false;
    }

    private void RefreshTelegraphStyle()
    {
        if (aimTelegraph == null) return;
        if (CurrentTempoTier == TempoManager.TempoTier.T3)
        {
            aimTelegraph.Configure(tempoConfig.t3TelegraphColor, telegraphStartWidth * tempoConfig.t3TelegraphWidthMultiplier,
                telegraphEndWidth * tempoConfig.t3TelegraphWidthMultiplier, 120);
            return;
        }
        aimTelegraph.Configure(lockAimColor, telegraphStartWidth, telegraphEndWidth, 120);
    }

    private void SpawnEchoLine(Vector2 direction)
    {
        EliteDeadeyeEchoLineSettings settings = ActiveEliteProfile != null ? ActiveEliteProfile.deadeyeEchoLine : null;
        if (settings == null || (activeEchoLine != null && activeEchoLine.IsActive) || firePoint == null) return;
        GameObject lineObject = new GameObject("DeadeyeEchoLine");
        activeEchoLine = lineObject.AddComponent<DeadeyeEchoLine>();
        Vector2 start = firePoint.position;
        activeEchoLine.Configure(start, start + direction.normalized * maximumRange, settings.lineDuration, settings.lineThickness,
            settings.echoLineColor, OnEchoLineTriggered);
    }

    /// <summary>
    /// Yanki cizgisine basildi: zorunlu ikinci kilitli atis (tam hazirlik; uyarisiz atis yok). Istek yalniz kabul edilirse
    /// cizgi tuketilir (EchoLineRules): kendi hamlesinin ortasinda, sersemken ya da baska zorunlu hamle beklerken reddedilir.
    /// </summary>
    private bool OnEchoLineTriggered()
    {
        bool otherQueued = !string.IsNullOrEmpty(queuedMove) && Time.time <= queuedUntil && queuedMove != "echo_refire";
        bool mechanic = HasEliteMechanic(EliteMechanicType.DeadeyeEchoLine) && ActiveEliteProfile != null;
        if (PlayerTransform == null || !EchoLineRules.AcceptRefire(IsDying, mechanic, BrainState, otherQueued)) return false;
        Queue("echo_refire", 1.5f);
        return true;
    }

    protected override void OnDeathAnimationStart()
    {
        base.OnDeathAnimationStart();
        aimTelegraph?.Hide();
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }
}
