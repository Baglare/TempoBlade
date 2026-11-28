using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rezonator - karar motorunda (F3, belge 10.2). Egitimli destekci. Yoldaslarin arasindaki en iyi noktada durur,
/// yaklasandan geri cekilir. Hamleler: Toplanma Darbesi (yakindaki yoldaslara hiz; yoldaslar saldirirken one cikar),
/// Tempo Statik alani (uzaklasan oyuncuya egilimli), Ses Patlamasi (yakin, parry'lenmez/carpisilmaz, kacilir; artik
/// tehdit kimligi tasir ve adil uyari gosterir - eskiden 0.12 sn'de iniyordu). Gardi yoktur.
/// Elit Doruk (ResonatorCrescendo): yakindaki eylemler sayaci doldurur, dolunca kanalli guclendirme + ritim soku.
/// Destek hamleleri tehdit butcesi tuketmez.
/// </summary>
public class EnemyResonator : EnemyBrain
{
    private const float CrescendoCastDistanceTolerance = 0.45f;

    [System.Serializable]
    public class ResonatorTempoConfig
    {
        public TempoTierFloatValue rallyCooldownMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 0.9f, t2 = 0.9f, t3 = 0.8f };
        public TempoTierFloatValue anchorRefreshMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1f, t2 = 0.82f, t3 = 0.72f };
        public float t2TempoStaticLeadTime = 0.4f;
        public float t2RallyRadiusMultiplier = 1.1f;
        public float t2RallyDurationMultiplier = 1.1f;
        public float t3RallyMoveMultiplier = 1.12f;
        public float t3RallyAttackMultiplier = 1.08f;
        public float t3TempoStaticRadiusMultiplier = 1.12f;
        public float t3TempoStaticGainMultiplier = 0.88f;
        public float t3TempoStaticDecayMultiplier = 1.12f;
        public float t3IncomingStunMultiplier = 1.35f;
        public float t3InterruptCooldownPenalty = 0.8f;
    }

    [Header("Positioning")]
    public float supportSearchRadius = 10f;
    public float desiredSupportDistance = 2.5f;
    public float retreatDistance = 3f;
    public float repositionMoveSpeed = 2.8f;
    public float anchorRefreshInterval = 0.35f;

    [Header("Rally Pulse")]
    public float rallyPulseRadius = 4.5f;
    public float rallyPulseCooldown = 6f;
    public float rallyPulseWindup = 0.45f;
    public float rallyBuffDuration = 4f;
    public float rallyMoveSpeedMultiplier = 1.22f;
    public float rallyAttackSpeedMultiplier = 1.18f;
    public bool rallyIgnoreNextLightStagger = true;
    public Color rallyPulseColor = new Color(0.2f, 1f, 1f, 0.95f);

    [Header("Tempo Static")]
    public float tempoStaticCooldown = 7.5f;
    public float tempoStaticWindup = 0.35f;
    public float tempoStaticDuration = 4f;
    public float tempoStaticRadius = 2.6f;
    public float tempoStaticGainMultiplier = 0.72f;
    public float tempoStaticDecayMultiplier = 1.35f;
    public Color tempoStaticColor = new Color(0.3f, 0.95f, 1f, 0.85f);

    [Header("Sound Burst")]
    public float soundBurstRange = 1.8f;
    public float soundBurstCooldown = 3f;
    public float soundBurstDamage = 6f;
    public float soundBurstKnockback = 9f;
    public float soundBurstStagger = 0.22f;
    public Color soundBurstColor = new Color(1f, 0.55f, 0.2f, 0.9f);

    [Header("Tempo")]
    public ResonatorTempoConfig tempoConfig = new ResonatorTempoConfig();

    [Header("Animation")]
    [SerializeField] private float deathAnimDuration = 0.6f;

    private readonly List<EnemyBase> nearbyAllies = new List<EnemyBase>();
    private Rigidbody2D playerRb;
    private EnemyOverheadMeter overheadMeter;
    private float crescendoMeter;
    private bool crescendoPresentationActive;
    private bool crescendoReadyAnnounced;
    private float nextAnchorRefreshTime;
    private Vector2 currentAnchor;

    protected override EnemyArchetype Archetype => EnemyArchetype.Resonator;
    protected override float DetectRange => Mathf.Max(supportSearchRadius, 8f);
    protected override float BaseMoveSpeed => repositionMoveSpeed;

    private EliteResonatorCrescendoSettings Crescendo =>
        HasEliteMechanic(EliteMechanicType.ResonatorCrescendo) && ActiveEliteProfile != null ? ActiveEliteProfile.resonatorCrescendo : null;

    protected override void Start()
    {
        base.Start();
        deathDelay = ResolveDeathAnimationDelay(deathAnimDuration);
        if (PlayerTransform != null) playerRb = PlayerTransform.GetComponent<Rigidbody2D>();
        overheadMeter = GetComponent<EnemyOverheadMeter>();
        if (overheadMeter == null)
            overheadMeter = gameObject.AddComponent<EnemyOverheadMeter>();
        RefreshEliteMeterVisibility();
        currentAnchor = transform.position;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        EnemyBase.OnEnemyCombatAction += HandleEnemyCombatAction;
    }

    protected override void OnDisable()
    {
        EnemyBase.OnEnemyCombatAction -= HandleEnemyCombatAction;
        base.OnDisable();
    }

    protected override void OnMovesBuilt(List<AttackDefinition> moves)
    {
        foreach (AttackDefinition m in moves)
        {
            switch (m.id)
            {
                case "sound_burst":
                    m.maxRange = soundBurstRange;
                    m.reach = soundBurstRange;
                    m.cooldown = soundBurstCooldown;
                    m.playerStagger = soundBurstStagger;
                    break;
                case "rally":
                    m.windup = Mathf.Max(0.1f, rallyPulseWindup);
                    m.cooldown = rallyPulseCooldown;
                    break;
                case "tempo_static":
                    m.windup = Mathf.Max(0.1f, tempoStaticWindup);
                    m.cooldown = tempoStaticCooldown;
                    break;
            }
        }

        EliteResonatorCrescendoSettings c = Crescendo;
        if (c != null)
        {
            moves.Add(new AttackDefinition
            {
                id = "crescendo", motionIndex = EnemyMoveLibrary.MotionCast, tags = AttackTag.NonAttack, windup = Mathf.Max(0.2f, c.channelDuration),
                active = 0.1f, recovery = 0.3f, commitAt01 = 0.95f, minRange = 0f, maxRange = 999f, cooldown = 1f, threatCost = 0,
                baseWeight = 5f, parryable = false, clashable = false, dodgeable = false, trackSeconds = 0f
            });
        }
    }

    /// <summary>Destek hamlelerinin bekleme tablosu (rally) tempo kademesiyle; ses patlamasi da ayni olcegi kullanir.</summary>
    protected override float ExtraCooldownScale => tempoConfig.rallyCooldownMultiplier.Evaluate(CurrentTempoTier);

    protected override bool CanUseMove(AttackDefinition move, float now)
    {
        switch (move.id)
        {
            case "crescendo":
            {
                EliteResonatorCrescendoSettings c = Crescendo;
                if (c == null || crescendoMeter < 1f || PlayerTransform == null) return false;
                float desired = Mathf.Clamp(c.pulseRadius * 0.72f, 2.2f, 4.25f);
                return Vector2.Distance(transform.position, PlayerTransform.position) <= desired + CrescendoCastDistanceTolerance;
            }
            case "rally":
                EnemySupportUtility.GatherNearbyAllies(transform, GetCurrentRallyRadius(), nearbyAllies, this);
                return nearbyAllies.Count > 0;
        }
        return true;
    }

    protected override void OnMovePrepare(AttackDefinition move, float windup)
    {
        if (move.id == "rally" || move.id == "crescendo") EmitCombatAction(EnemyCombatActionType.Skill, move.id == "crescendo" ? 1.5f : 1f);
        else if (move.id == "tempo_static") EmitCombatAction(EnemyCombatActionType.Cast);
    }

    protected override void OnPrepareTick(AttackDefinition move, float now)
    {
        if (move.id == "crescendo") overheadMeter?.SetProgress(Machine.Progress01(now));
    }

    protected override void ExecuteCommit(AttackDefinition move)
    {
        switch (move.id)
        {
            case "sound_burst": DoSoundBurst(move); break;
            case "rally": DoRally(); break;
            case "tempo_static": DoTempoStatic(); break;
            case "crescendo": DoCrescendo(); break;
        }
    }

    protected override void OnMoveInterrupted(AttackDefinition move, bool feint)
    {
        if (move.id == "crescendo")
        {
            EliteResonatorCrescendoSettings c = Crescendo;
            if (c != null) crescendoMeter = Mathf.Clamp01(crescendoMeter - c.interruptLoss);
            UpdateOverheadMeter();
        }
    }

    private void DoSoundBurst(AttackDefinition move)
    {
        if (PlayerTransform != null)
        {
            Vector2 toPlayer = PlayerTransform.position - transform.position;
            Collider2D col = PlayerTransform.GetComponent<Collider2D>();
            if (toPlayer.magnitude <= soundBurstRange && col != null)
            {
                EnemyPlayerHitResult r = EnemyPlayerHitUtility.ApplyAreaHit(this, col, GetEffectiveDamage(soundBurstDamage), CurrentThreatId);
                if (r.damaged && PlayerCtl != null)
                    PlayerCtl.ApplyExternalStagger(soundBurstStagger, toPlayer.normalized * soundBurstKnockback);
            }
        }
        SupportPulseVisualUtility.SpawnPulse(transform.position, 0.2f, soundBurstRange, 0.18f, soundBurstColor);
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.4f, "PATLAMA!", soundBurstColor, 5.5f);
    }

    private void DoRally()
    {
        float currentRadius = GetCurrentRallyRadius();
        float currentDuration = CurrentTempoTier < TempoManager.TempoTier.T2 ? rallyBuffDuration : rallyBuffDuration * tempoConfig.t2RallyDurationMultiplier;
        float moveBuff = rallyMoveSpeedMultiplier;
        float attackBuff = rallyAttackSpeedMultiplier;
        if (CurrentTempoTier == TempoManager.TempoTier.T3)
        {
            moveBuff *= tempoConfig.t3RallyMoveMultiplier;
            attackBuff *= tempoConfig.t3RallyAttackMultiplier;
        }
        EnemySupportUtility.GatherNearbyAllies(transform, currentRadius, nearbyAllies, this);
        for (int i = 0; i < nearbyAllies.Count; i++)
            nearbyAllies[i]?.GetSupportBuffReceiver()?.ApplyRallyBuff(currentDuration, moveBuff, attackBuff, rallyIgnoreNextLightStagger);
        SupportPulseVisualUtility.SpawnPulse(transform.position, 0.25f, currentRadius, 0.32f, rallyPulseColor);
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.8f, "TOPLANIN!", rallyPulseColor, 6f);
    }

    private void DoTempoStatic()
    {
        if (PlayerTransform == null) return;
        Vector3 zonePosition = PlayerTransform.position;
        if (CurrentTempoTier >= TempoManager.TempoTier.T2 && playerRb != null)
            zonePosition += (Vector3)(playerRb.linearVelocity * tempoConfig.t2TempoStaticLeadTime);
        bool t3 = CurrentTempoTier == TempoManager.TempoTier.T3;
        float radius = t3 ? tempoStaticRadius * tempoConfig.t3TempoStaticRadiusMultiplier : tempoStaticRadius;
        float gain = t3 ? tempoStaticGainMultiplier * tempoConfig.t3TempoStaticGainMultiplier : tempoStaticGainMultiplier;
        float decay = t3 ? tempoStaticDecayMultiplier * tempoConfig.t3TempoStaticDecayMultiplier : tempoStaticDecayMultiplier;

        GameObject zoneObject = new GameObject("TempoStaticZone");
        zoneObject.transform.position = zonePosition;
        TempoStaticZone zone = zoneObject.AddComponent<TempoStaticZone>();
        zone.Configure(tempoStaticDuration, radius, gain, decay);
        SupportPulseVisualUtility.SpawnPulse(zonePosition, 0.25f, radius, 0.25f, tempoStaticColor);
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(zonePosition + Vector3.up, "STATİK", tempoStaticColor, 5.5f);
    }

    private void DoCrescendo()
    {
        EliteResonatorCrescendoSettings settings = Crescendo;
        if (settings == null) return;
        EnemySupportUtility.GatherNearbyAllies(transform, settings.pulseRadius, nearbyAllies, this);
        for (int i = 0; i < nearbyAllies.Count; i++)
        {
            EnemyBase ally = nearbyAllies[i];
            ally?.GetSupportBuffReceiver()?.ApplyRallyBuff(settings.pulseDuration, settings.pulseMoveMultiplier, settings.pulseAttackMultiplier, true);
            if (ally != null && DamagePopupManager.Instance != null)
                DamagePopupManager.Instance.CreateText(ally.transform.position + Vector3.up * 1.6f, "DORUK+", settings.meterColor, 5.4f);
        }
        if (PlayerTransform != null && Vector2.Distance(transform.position, PlayerTransform.position) <= settings.pulseRadius)
        {
            if (TempoManager.Instance != null)
                TempoManager.Instance.AddTempo(-settings.playerRhythmShock);
            if (DamagePopupManager.Instance != null)
                DamagePopupManager.Instance.CreateText(PlayerTransform.position + Vector3.up * 1.8f, "RİTİM ŞOKU", settings.meterColor, 6f);
        }
        SupportPulseVisualUtility.SpawnPulse(transform.position, 0.3f, settings.pulseRadius, 0.35f, settings.meterColor);
        crescendoMeter = 0f;
        crescendoReadyAnnounced = false;
        UpdateOverheadMeter();
    }

    // ───────────────────────── konumlanma (eski) ─────────────────────────

    protected override void TickPositioning(float now, float dist, bool refused)
    {
        if (PlayerTransform == null) { Motor.Stop(); return; }
        RefreshCrescendoPresentationIfNeeded();

        float anchorRefresh = anchorRefreshInterval * tempoConfig.anchorRefreshMultiplier.Evaluate(CurrentTempoTier);
        if (now >= nextAnchorRefreshTime)
        {
            currentAnchor = EnemySupportUtility.FindBestRallyAnchor(transform, supportSearchRadius, GetCurrentRallyRadius(), this, out _);
            nextAnchorRefreshTime = now + Mathf.Max(0.08f, anchorRefresh);
        }

        Vector2 targetPosition = currentAnchor;
        float currentDesiredSupportDistance = desiredSupportDistance;
        float currentRetreatDistance = retreatDistance;
        EliteResonatorCrescendoSettings c = Crescendo;
        bool crescendoReady = c != null && crescendoMeter >= 1f;
        if (crescendoReady)
        {
            Vector2 awayFromPlayer = ((Vector2)transform.position - (Vector2)PlayerTransform.position).normalized;
            if (awayFromPlayer.sqrMagnitude <= 0.001f) awayFromPlayer = Vector2.right;
            float desiredCastDistance = Mathf.Clamp(c.pulseRadius * 0.72f, 2.2f, 4.25f);
            if (dist <= desiredCastDistance + CrescendoCastDistanceTolerance)
            {
                targetPosition = transform.position;
                currentDesiredSupportDistance = desiredCastDistance;
                currentRetreatDistance = 0f;
            }
            else
            {
                targetPosition = (Vector2)PlayerTransform.position + awayFromPlayer * desiredCastDistance;
                currentDesiredSupportDistance = desiredCastDistance;
                currentRetreatDistance = desiredCastDistance * 0.45f;
            }
        }
        else if (c != null)
        {
            currentDesiredSupportDistance += 1.45f;
            currentRetreatDistance += 0.95f;
        }

        if (dist <= currentRetreatDistance)
        {
            Vector2 away = ((Vector2)transform.position - (Vector2)PlayerTransform.position).normalized;
            targetPosition = (Vector2)transform.position + away * currentDesiredSupportDistance;
        }

        if (!EnemyLineOfSightUtility.IsPointNavigable(targetPosition, 0.3f, transform))
        {
            RangedTacticalDecision decision = RangedTacticalMovementUtility.EvaluatePosition(
                transform, PlayerTransform, transform.position, currentDesiredSupportDistance + 1.2f, supportSearchRadius, 2.5f, 8, transform);
            if (decision.foundBetterPosition) targetPosition = decision.moveTarget;
        }

        Motor.MoveTo(targetPosition, GetEffectiveMoveSpeed(repositionMoveSpeed), 0.2f);
        UpdateFacing(PlayerTransform.position.x);
    }

    public override void Stun(float duration)
    {
        if (IsDying) return;
        float finalDuration = duration;
        if (CurrentTempoTier == TempoManager.TempoTier.T3)
            finalDuration *= tempoConfig.t3IncomingStunMultiplier;
        base.Stun(finalDuration);
    }

    protected override void OnDeathAnimationStart()
    {
        base.OnDeathAnimationStart();
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }

    private float GetCurrentRallyRadius()
    {
        return CurrentTempoTier < TempoManager.TempoTier.T2 ? rallyPulseRadius : rallyPulseRadius * tempoConfig.t2RallyRadiusMultiplier;
    }

    private void HandleEnemyCombatAction(EnemyCombatActionEvent combatEvent)
    {
        EliteResonatorCrescendoSettings settings = Crescendo;
        if (settings == null || combatEvent.source == null || combatEvent.source == this) return;
        if (Vector2.Distance(transform.position, combatEvent.worldPosition) > settings.actionRadius) return;

        float meterGain = 0f;
        switch (combatEvent.actionType)
        {
            case EnemyCombatActionType.Attack: meterGain = settings.meterPerAttack; break;
            case EnemyCombatActionType.Dash: meterGain = settings.meterPerDash; break;
            case EnemyCombatActionType.Cast: meterGain = settings.meterPerCast; break;
            case EnemyCombatActionType.Skill: meterGain = settings.meterPerSkill; break;
            case EnemyCombatActionType.Summon: meterGain = settings.meterPerSummon; break;
        }
        if (meterGain <= 0f) return;

        float previousMeter = crescendoMeter;
        crescendoMeter = Mathf.Clamp01(crescendoMeter + meterGain * Mathf.Max(0.2f, combatEvent.weight));
        UpdateOverheadMeter();
        if (!crescendoReadyAnnounced && previousMeter < 1f && crescendoMeter >= 1f)
        {
            crescendoReadyAnnounced = true;
            SupportPulseVisualUtility.SpawnPulse(transform.position, 0.18f, 1.2f, 0.2f, settings.meterColor);
            if (DamagePopupManager.Instance != null)
                DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.9f, "DORUK", settings.meterColor, 5.8f);
        }
    }

    private void RefreshEliteMeterVisibility()
    {
        if (overheadMeter == null) return;
        EliteResonatorCrescendoSettings c = Crescendo;
        if (c != null)
        {
            overheadMeter.Configure(c.meterColor, 0.95f, 0.08f);
            overheadMeter.SetVisible(true);
            UpdateOverheadMeter();
            return;
        }
        overheadMeter.SetVisible(false);
    }

    private void UpdateOverheadMeter()
    {
        if (overheadMeter == null || Crescendo == null) return;
        overheadMeter.SetVisible(true);
        overheadMeter.SetProgress(crescendoMeter);
    }

    private void RefreshCrescendoPresentationIfNeeded()
    {
        bool shouldShow = Crescendo != null;
        if (shouldShow == crescendoPresentationActive) return;
        crescendoPresentationActive = shouldShow;
        RefreshEliteMeterVisibility();
        if (!shouldShow) crescendoReadyAnnounced = false;
    }
}
