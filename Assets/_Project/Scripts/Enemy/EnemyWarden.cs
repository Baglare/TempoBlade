using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Muhafiz - karar motorunda (F3, belge 10.2). Egitimli. Kimlik: bir yoldasi korur (oyuncu ile korudugu arasina girer),
/// kalkani onunde, yaklasana agir ceza vurusu (parry'lenmez, carpisilir).
///  - Kalkan = gard sayaci: on yaydan gelen darbe cana %10 gecer, gard sayaci yavas erir (hafif vurus yagmuruna direncli);
///    gard kirma (ezici carpisma, gard kiran Vurgu, parry'nin gard kiran tepkisi) kalkani acar. On darbe oyuncuyu iter.
///  - Yan bolge: azaltilmis hasar (eski tablo); arka: tam hasar ve +%50 denge hasari.
///  - Konum: koruma noktasina yurur, uzaksa hizli yeniden konumlanir (eski Reposition), menzile gireni cezalandirir.
///  - Gozu donmus (Berserk): korunacak kimse kalmayinca kovalar; hucum karar motoru hamlesidir (berserk_charge: uyari, hiz ve
///    yon taahhutte sabit, tek tehdit kimligi). Hucum disindaki govde temasi kendi temas kimligini tasir.
///  - Elit Yasayan Duvar: eski mekanik.
/// Ceza vurusunun uyarisi artik baskiyla kisalmaz.
/// </summary>
public class EnemyWarden : EnemyBrain, IParryReactive
{
    [System.Serializable]
    public class WardenTempoConfig
    {
        [Tooltip("Kullanilmiyor (F3): on darbe gard sayacina gider.")]
        public TempoTierFloatValue frontDamageMultiplier = new TempoTierFloatValue { t0 = 0f, t1 = 0.05f, t2 = 0.1f, t3 = 0.2f };
        public TempoTierFloatValue sideDamageMultiplier = new TempoTierFloatValue { t0 = 0.5f, t1 = 0.55f, t2 = 0.65f, t3 = 0.78f };
        public TempoTierFloatValue shieldTurnSpeedMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 0.88f, t2 = 0.72f, t3 = 0.58f };
        public TempoTierFloatValue repositionCooldownMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1f, t2 = 1.15f, t3 = 1.2f };
        public TempoTierFloatValue punishRecoveryMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1f, t2 = 1.15f, t3 = 1.22f };
        public TempoTierFloatValue heavyVulnerabilityMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1.05f, t2 = 1.15f, t3 = 1.45f };
    }

    private enum WardenState
    {
        SeekingProtectTarget,
        Guarding,
        RepositionDash,
        ClosePunish,
        Berserk,
        Dead
    }

    private const float ShieldPunishCooldown = 0.2f;
    private const float BerserkChargeDuration = 0.35f;
    private const float ProtectTargetRefreshInterval = 0.4f;

    [Header("Protection")]
    public float protectSearchRadius = 10f;
    public float interceptOffset = 1.2f;
    public float positionTolerance = 0.2f;
    public float repathInterval = 0.12f;
    public float guardMoveSpeed = 2f;

    [Header("Shield")]
    public float shieldFrontHalfAngle = 60f;
    public float shieldTurnSpeed = 14f;
    public float shieldHitPlayerStaggerDuration = 0.2f;
    public float shieldHitTempoSteal = 8f;
    public float shieldHitKnockback = 7f;

    [Header("Reposition Dash")]
    public float dashTriggerDistance = 1.15f;
    public float repositionDashSpeed = 12f;
    public float repositionDashDuration = 0.2f;
    public float repositionDashCooldown = 1.25f;

    [Header("Close Punish")]
    public float closePunishRange = 1.35f;
    public float closePunishWindup = 0.45f;
    public float closePunishDamage = 18f;
    public float closePunishStunDuration = 0.8f;
    public float closePunishCooldown = 2.4f;
    public float closePunishRecovery = 0.8f;
    public Transform attackPoint;
    public float closePunishRadius = 1f;

    [Header("Kilic supurmesi")]
    public float bladeSwingArc = 120f;
    public float bladeSwingSeconds = 0.16f;

    [Header("Berserk")]
    public float berserkMoveSpeed = 4.5f;
    public float berserkChargeSpeed = 13f;
    public float berserkChargeCooldown = 1.4f;
    public float berserkDuration = 5f;
    public float collisionDamage = 14f;
    public float collisionDamageInterval = 0.45f;

    [Header("Tempo")]
    public WardenTempoConfig tempoConfig = new WardenTempoConfig();

    [Header("Animation")]
    [SerializeField] private float deathAnimDuration = 0.7f;

    private Rigidbody2D rb;
    private WardenLivingWall livingWall;

    private EnemyBase protectTarget;
    private WardenState currentState = WardenState.SeekingProtectTarget;
    private float nextRepathTime;
    private Vector2 cachedGuardPoint;
    private float lastRepositionDashTime = -999f;
    private float repositionDashUntil = -1f;
    private float lastShieldPunishTime = -999f;
    private float lastCollisionDamageTime = -999f;
    private float lastProtectTargetRefreshTime = -999f;
    // Yer degistirme atilmasinin hizi baslangicta sabitlenir (perk yavaslatmasi baslamis hamleyi etkilemez). Gozu donmus
    // hucumu karar motoru hamlesidir (berserk_charge): hizi ve yonu taahhutte sabitlenir, tek tehdit kimligi uyaridan gelir.
    private float repositionDashSpeedFixed;
    private float berserkEndTime = -1f;
    private bool permanentBerserk;
    private float lastLivingWallTime = -999f;
    private bool livingWallWasActive;
    private Vector2 livingWallAnchorPosition;
    private float eliteSpawnGraceEndTime;
    private bool elitePermanentBerserk;

    public bool AllowParryExecute => true;

    protected override EnemyArchetype Archetype => EnemyArchetype.Warden;
    protected override float BaseMoveSpeed => guardMoveSpeed;
    protected override float IdleTurnDegreesPerSecond => 40f * shieldTurnSpeed * tempoConfig.shieldTurnSpeedMultiplier.Evaluate(CurrentTempoTier);
    protected override float DetectRange => IsBerserk ? 99f : protectSearchRadius;
    private bool IsBerserk => currentState == WardenState.Berserk;
    /// <summary>Gozu donmus hucumu hazirlikta ya da etkin evrede mi.</summary>
    private bool isBerserkCharging
    {
        get
        {
            AttackDefinition m = CurrentMove;
            return m != null && m.id == "berserk_charge" && (BrainState == EnemyBrainState.Prepare || BrainState == EnemyBrainState.Commit);
        }
    }

    public override EnemyGuardProfile DefaultGuardProfile => new EnemyGuardProfile
    {
        capacity = 90f,
        arcDegrees = shieldFrontHalfAngle * 2f,
        healthReduction = 0.9f,
        guardDamageMultiplier = 1f,
        regenDelay = 1f,
        regenPerSecond = 30f
    };

    /// <summary>Kalkan: gozu donmus degilken ve ceza vurusunu savurmuyorken kalkik.</summary>
    public override bool IsDefenseGuardActive =>
        !IsBerserk && !IsDying && BrainState != EnemyBrainState.Commit && BrainState != EnemyBrainState.Recover;

    protected override void Start()
    {
        base.Start();
        deathDelay = ResolveDeathAnimationDelay(deathAnimDuration);
        rb = GetComponent<Rigidbody2D>();
        livingWall = GetComponent<WardenLivingWall>();
        if (livingWall == null)
            livingWall = gameObject.AddComponent<WardenLivingWall>();
        eliteSpawnGraceEndTime = Time.time + 1.5f;
        currentState = TryAcquireProtectTarget() ? WardenState.Guarding : WardenState.SeekingProtectTarget;
    }

    protected override void OnMovesBuilt(List<AttackDefinition> moves)
    {
        float reach = (attackPoint != null ? Vector2.Distance(attackPoint.position, transform.position) : 0.4f) + closePunishRadius;
        foreach (AttackDefinition m in moves)
        {
            if (m.id == "punish")
            {
                m.windup = Mathf.Max(0.35f, closePunishWindup);
                m.active = Mathf.Max(0.08f, bladeSwingSeconds);
                m.recovery = closePunishRecovery;
                m.maxRange = closePunishRange;
                m.cooldown = closePunishCooldown;
                m.reach = reach;
                m.arcDegrees = bladeSwingArc;
                m.playerStagger = closePunishStunDuration;
            }
            else if (m.id == "shove")
            {
                m.maxRange = closePunishRange;
                m.reach = Mathf.Max(0.8f, reach * 0.85f);
            }
        }
        // Gozu donmus kipinin hamlesi: yalniz o kipte secilir (CanUseMove).
        moves.AddRange(EnemyMoveLibrary.WardenBerserk(berserkChargeSpeed, BerserkChargeDuration, berserkChargeCooldown));
    }

    protected override bool CanUseMove(AttackDefinition move, float now)
    {
        bool berserkMove = move.id == "berserk_charge";
        if (IsBerserk) return berserkMove;
        if (berserkMove) return false;
        return livingWall == null || !livingWall.IsActive;
    }

    protected override void OnMovePrepare(AttackDefinition move, float windup)
    {
        // Elit kalici gozu donmuslukta bekleme kisalir (eski x0.42); uyari degismez.
        if (move.id == "berserk_charge") move.cooldown = berserkChargeCooldown * (elitePermanentBerserk ? 0.42f : 1f);
    }

    // Hucum mesafesi taahhut aninda bir kez: eski hiz x sure (elit kalici x1.3); perk yavaslatmasi gormez.
    protected override float CommitLungeDistance(AttackDefinition move)
    {
        if (move.id != "berserk_charge") return move.lungeDistance;
        float speed = elitePermanentBerserk ? berserkChargeSpeed * 1.3f : berserkChargeSpeed;
        return GetCommittedAttackMoveSpeed(speed) * move.active;
    }

    protected override float MoveDamage(AttackDefinition move)
    {
        if (move.id == "berserk_charge") return GetEffectiveDamage(elitePermanentBerserk ? collisionDamage * 1.35f : collisionDamage);
        if (move.id == "punish") return GetEffectiveDamage(closePunishDamage);
        return GetEffectiveDamageFromData(10f) * Mathf.Max(0f, move.damageMultiplier);
    }

    protected override void OnMoveRecover(AttackDefinition move)
    {
        // Ceza vurusu toparlanmasi tempo kademesiyle uzar (eski tablo): gercek aciklik.
        if (move.id == "punish")
        {
            float extra = closePunishRecovery * (tempoConfig.punishRecoveryMultiplier.Evaluate(CurrentTempoTier) - 1f);
            if (extra > 0.01f) InterruptMove(extra);
        }
    }

    protected override void OnSwingResult(AttackDefinition move, EnemyPlayerHitResult result)
    {
        if (move.id == "shove" && result.damaged && result.playerController != null)
        {
            result.playerController.ApplyExternalStagger(move.playerStagger, Aim * shieldHitKnockback);
            return;
        }
        base.OnSwingResult(move, result);
    }

    protected override void ApplyFacing(float targetX) { UpdateScaleFacing(targetX); }

    // ───────────────────────── hasar sekli ─────────────────────────

    protected override void ShapeIncomingDamage(ref EnemyDamagePayload payload)
    {
        if (IsBerserk || Defense == null || Defense.IsGuardBroken) return;
        Vector2 toAttacker = -payload.hitDirection;
        if (toAttacker.sqrMagnitude < 0.0001f) return;
        float angle = Vector2.Angle(GetDefenseForward(), toAttacker.normalized);
        if (angle <= shieldFrontHalfAngle) return; // on: gard sayaci karsilar
        if (angle >= 180f - shieldFrontHalfAngle)
        {
            // Arka: kalkan yok, denge daha kolay bozulur.
            payload.stabilityDamage = (payload.hasExplicitStabilityDamage ? payload.stabilityDamage : payload.healthDamage * 0.65f) * 1.5f;
            payload.hasExplicitStabilityDamage = true;
            return;
        }
        payload.healthDamage *= tempoConfig.sideDamageMultiplier.Evaluate(CurrentTempoTier);
    }

    protected override void OnHitResolved(EnemyDamageResult result)
    {
        if (result.isSecondary || !result.guardApplied || result.guardBroke) return;
        ApplyShieldFrontPunish();
    }

    // ───────────────────────── dongu ─────────────────────────

    protected override bool OverrideBrain(float now)
    {
        bool wallActive = livingWall != null && livingWall.IsActive;
        if (livingWallWasActive && !wallActive)
            HandleLivingWallEnded();
        livingWallWasActive = wallActive;
        if (wallActive)
        {
            transform.position = livingWallAnchorPosition;
            if (rb != null) rb.linearVelocity = Vector2.zero;
        }

        if (IsBerserk)
        {
            // Gozu donmus kip de karar motorunda: hucum hamlesi (uyari, taahhut, toparlanma), konumlanma kovalama.
            UpdateBerserkTimer();
            return false;
        }

        if (protectTarget != null && !HasValidProtectTarget())
        {
            if (!TryAcquireProtectTarget(true))
            {
                if (HasEliteMechanic(EliteMechanicType.WardenLivingDefenceWall)) EnterElitePermanentBerserk();
                else EnterBerserk(CountOtherLivingEnemies() > 0);
                return true;
            }
        }
        else if (protectTarget == null && !TryAcquireProtectTarget())
        {
            if (Time.time >= eliteSpawnGraceEndTime)
            {
                EnterBerserk(CountOtherLivingEnemies() > 0);
                return true;
            }
        }

        if (wallActive && BrainState != EnemyBrainState.Prepare && BrainState != EnemyBrainState.Commit)
        {
            Motor.Halt();
            return false;
        }
        return false;
    }

    protected override void TickPositioning(float now, float dist, bool refused)
    {
        if (PlayerTransform == null) { Motor.Stop(); return; }
        if (IsBerserk)
        {
            // Kovalama: yurume hizi perk yavaslatmasini gorur; hucumun kendisi taahhutte sabit.
            Vector2 dir = ((Vector2)PlayerTransform.position - (Vector2)transform.position).normalized;
            Motor.MoveDirection(dir, GetEffectiveMoveSpeed(berserkMoveSpeed * (elitePermanentBerserk ? 1.35f : 1f)));
            return;
        }
        currentState = WardenState.Guarding;
        if (Time.time >= nextRepathTime)
        {
            cachedGuardPoint = GetGuardPoint();
            nextRepathTime = Time.time + repathInterval;
        }

        TryUpdateLivingWall();
        if (livingWall != null && livingWall.IsActive) { Motor.Halt(); return; }

        float toGuard = Vector2.Distance(transform.position, cachedGuardPoint);
        if (now < repositionDashUntil)
        {
            if (toGuard <= positionTolerance)
            {
                repositionDashUntil = -1f; // noktaya vardi: atilma biter (eski davranis)
                Motor.Halt();
                return;
            }
            currentState = WardenState.RepositionDash;
            Motor.Dash(cachedGuardPoint - (Vector2)transform.position, Mathf.Min(repositionDashSpeedFixed, toGuard / Mathf.Max(0.02f, Time.deltaTime)));
            return;
        }

        float dashCooldown = repositionDashCooldown * tempoConfig.repositionCooldownMultiplier.Evaluate(CurrentTempoTier);
        if (protectTarget != null && toGuard >= dashTriggerDistance && now >= lastRepositionDashTime + GetEffectiveCooldownDuration(dashCooldown))
        {
            lastRepositionDashTime = now;
            repositionDashUntil = now + repositionDashDuration;
            repositionDashSpeedFixed = GetCommittedAttackMoveSpeed(repositionDashSpeed);
            Motor.Dash(cachedGuardPoint - (Vector2)transform.position, repositionDashSpeedFixed);
            return;
        }

        bool holdGround = dist <= closePunishRange * 1.35f;
        if (!holdGround && toGuard > positionTolerance)
            Motor.MoveTo(cachedGuardPoint, GetEffectiveMoveSpeed(guardMoveSpeed), positionTolerance);
        else
            Motor.Stop();
    }

    // Gecici gozu donmusluk biter: korunacak yoldas varsa muhafizliga doner (suren hucum taahhut edilmisse once biter).
    private void UpdateBerserkTimer()
    {
        if (permanentBerserk || Time.time < berserkEndTime) return;
        if (BrainState == EnemyBrainState.Prepare || BrainState == EnemyBrainState.Commit) return;
        if (TryAcquireProtectTarget())
        {
            currentState = WardenState.Guarding;
            permanentBerserk = false;
            return;
        }
        permanentBerserk = true;
    }

    private void EnterBerserk(bool temporary)
    {
        protectTarget = null;
        currentState = WardenState.Berserk;
        livingWall?.Deactivate();
        permanentBerserk = !temporary;
        elitePermanentBerserk = false;
        berserkEndTime = temporary ? Time.time + berserkDuration : float.PositiveInfinity;
        if (BrainState == EnemyBrainState.Prepare || BrainState == EnemyBrainState.Commit || BrainState == EnemyBrainState.Recover)
            InterruptMove(0.05f);
    }

    private void EnterElitePermanentBerserk()
    {
        EnterBerserk(false);
        elitePermanentBerserk = true;
    }

    // ───────────────────────── kesinti ─────────────────────────

    public override void Stun(float duration)
    {
        if (IsDying) return;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        float finalDuration = duration;
        if (duration >= 0.45f)
            finalDuration *= tempoConfig.heavyVulnerabilityMultiplier.Evaluate(CurrentTempoTier);
        base.Stun(finalDuration);
    }

    public void OnParryReaction(ParryReactionContext context)
    {
        if (IsDying) return;
        // Parry'lenen gozu donmus hucum daha uzun sersemletir (eski davranis); tepki ParrySystem'den tehdit basina bir kez.
        float duration = Mathf.Max(0.05f, context.duration);
        if (isBerserkCharging)
        {
            duration = Mathf.Max(duration, elitePermanentBerserk ? 1f : 0.8f);
            if (rb != null) rb.linearVelocity = Vector2.zero;
        }
        if (context.breakGuard)
            Defense.ForceGuardBreak();
        // Stun agir kirilganlik carpanini kendisi uygular (>= 0.45 sn).
        Stun(duration);
    }

    protected override void OnDeathAnimationStart()
    {
        currentState = WardenState.Dead;
        base.OnDeathAnimationStart();
        if (rb != null) rb.linearVelocity = Vector2.zero;
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }

    // ───────────────────────── koruma ─────────────────────────

    private bool TryAcquireProtectTarget(bool forceRefresh = false)
    {
        if (!forceRefresh && Time.time < lastProtectTargetRefreshTime + ProtectTargetRefreshInterval && HasValidProtectTarget())
            return true;

        lastProtectTargetRefreshTime = Time.time;

        IReadOnlyList<EnemyBase> allEnemies = EnemyBase.ActiveEnemies;
        EnemyBase bestPriorityTarget = null;
        float bestPriorityDistance = float.MaxValue;
        EnemyBase bestFallbackTarget = null;
        float bestFallbackDistance = float.MaxValue;

        TemporaryEnemySummon temporarySummon = GetComponent<TemporaryEnemySummon>();
        for (int i = 0; i < allEnemies.Count; i++)
        {
            EnemyBase enemy = allEnemies[i];
            if (enemy == null || enemy == this || enemy.CurrentHealth <= 0f || !enemy.gameObject.activeInHierarchy)
                continue;
            if (temporarySummon != null && enemy == temporarySummon.Summoner)
                continue;

            float distance = Vector2.Distance(transform.position, enemy.transform.position);
            if (distance > protectSearchRadius)
                continue;

            bool isPriority = enemy.enemyData != null && enemy.enemyData.wardenProtectPriority == WardenProtectPriority.RangedSupport;
            if (isPriority)
            {
                if (distance < bestPriorityDistance) { bestPriorityDistance = distance; bestPriorityTarget = enemy; }
            }
            else if (distance < bestFallbackDistance)
            {
                bestFallbackDistance = distance;
                bestFallbackTarget = enemy;
            }
        }

        protectTarget = bestPriorityTarget != null ? bestPriorityTarget : bestFallbackTarget;
        if (protectTarget == null && temporarySummon != null && temporarySummon.Summoner != null &&
            temporarySummon.Summoner.CurrentHealth > 0f && temporarySummon.Summoner.gameObject.activeInHierarchy)
            protectTarget = temporarySummon.Summoner;

        if (protectTarget != null)
        {
            currentState = WardenState.Guarding;
            permanentBerserk = false;
        }
        return protectTarget != null;
    }

    private bool HasValidProtectTarget()
    {
        return protectTarget != null && protectTarget.CurrentHealth > 0f && protectTarget.gameObject.activeInHierarchy;
    }

    private int CountOtherLivingEnemies()
    {
        IReadOnlyList<EnemyBase> allEnemies = EnemyBase.ActiveEnemies;
        int count = 0;
        for (int i = 0; i < allEnemies.Count; i++)
        {
            EnemyBase enemy = allEnemies[i];
            if (enemy == null || enemy == this || enemy.CurrentHealth <= 0f || !enemy.gameObject.activeInHierarchy) continue;
            count++;
        }
        return count;
    }

    private Vector2 GetGuardPoint()
    {
        if (protectTarget == null || PlayerTransform == null)
            return transform.position;
        Vector2 targetPos = protectTarget.transform.position;
        Vector2 toPlayer = (Vector2)PlayerTransform.position - targetPos;
        if (toPlayer.sqrMagnitude <= 0.001f)
            return targetPos;
        return targetPos + toPlayer.normalized * interceptOffset;
    }

    private void ApplyShieldFrontPunish()
    {
        if (Time.time < lastShieldPunishTime + ShieldPunishCooldown)
            return;
        lastShieldPunishTime = Time.time;
        if (PlayerCtl != null && PlayerTransform != null)
        {
            Vector2 away = ((Vector2)PlayerTransform.position - (Vector2)transform.position).normalized;
            PlayerCtl.ApplyExternalStagger(shieldHitPlayerStaggerDuration, away * shieldHitKnockback);
        }
        if (TempoManager.Instance != null && shieldHitTempoSteal > 0f)
            TempoManager.Instance.AddTempo(-shieldHitTempoSteal);
    }

    private void TryUpdateLivingWall()
    {
        if (!HasEliteMechanic(EliteMechanicType.WardenLivingDefenceWall) || ActiveEliteProfile == null || protectTarget == null || livingWall == null || PlayerTransform == null)
            return;
        EliteWardenLivingWallSettings settings = ActiveEliteProfile.wardenLivingDefenceWall;
        if (livingWall.IsActive) return;
        if (Time.time < lastLivingWallTime + Mathf.Max(14f, settings.wallCooldown)) return;
        float playerToTargetDistance = Vector2.Distance(PlayerTransform.position, protectTarget.transform.position);
        if (playerToTargetDistance > protectSearchRadius * 0.9f) return;

        livingWallAnchorPosition = transform.position;
        livingWall.Activate(GetDefenseForward(), settings);
        livingWallWasActive = true;
        EmitCombatAction(EnemyCombatActionType.Skill, 1.2f);
    }

    private void HandleLivingWallEnded()
    {
        lastLivingWallTime = Time.time;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (PlayerTransform == null) return;
        bool targetInvalid = !HasValidProtectTarget();
        bool targetTooFar = protectTarget != null &&
                            (Vector2.Distance(transform.position, protectTarget.transform.position) > protectSearchRadius * 0.85f ||
                             Vector2.Distance(PlayerTransform.position, protectTarget.transform.position) > protectSearchRadius * 0.9f);
        if (!targetInvalid && !targetTooFar) return;
        if (!TryAcquireProtectTarget(true))
        {
            if (HasEliteMechanic(EliteMechanicType.WardenLivingDefenceWall)) EnterElitePermanentBerserk();
            else EnterBerserk(CountOtherLivingEnemies() > 0);
        }
    }

    // ───────────────────────── gozu donmus temas ─────────────────────────

    private void OnCollisionEnter2D(Collision2D collision) { TryApplyBerserkCollisionDamage(collision.collider); }
    private void OnCollisionStay2D(Collision2D collision) { TryApplyBerserkCollisionDamage(collision.collider); }
    private void OnTriggerEnter2D(Collider2D other) { TryApplyBerserkCollisionDamage(other); }
    private void OnTriggerStay2D(Collider2D other) { TryApplyBerserkCollisionDamage(other); }

    /// <summary>Gozu donmus temas: artik tehdit kimligiyle (kacinma/parry olgusu, tek tehdit tek hasar).</summary>
    private void TryApplyBerserkCollisionDamage(Collider2D other)
    {
        if (other == null || !other.CompareTag("Player"))
            return;
        // Govde temasi yalniz serbest hareket durumlarinda (inceleme 5, madde 3): hucum hazirlik/etkin evresinde (hucumun
        // tek darbesi savurustan, uyarinin kimligiyle), toparlanmada, sendelemede, kirilmada, parry tepkisinde ve olurken yok.
        if (!EnemyReactionRules.BodyContactAllowed(IsBerserk, IsDying, BrainState, isBerserkCharging, InParryReaction))
            return;
        if (Time.time < lastCollisionDamageTime + collisionDamageInterval)
            return;
        // Zamanlayici yalniz temas yolu gercekten calisinca ilerler.
        lastCollisionDamageTime = Time.time;
        float hitDamage = GetEffectiveDamage(elitePermanentBerserk ? collisionDamage * 1.35f : collisionDamage);

        // Surekli govde temasi: kendi temas kimligi (hucumun ya da son hamlenin sonucunu devralmaz).
        EnemyPlayerHitUtility.ApplyAreaHit(this, other, hitDamage, ContactThreat(true));
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, protectSearchRadius);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, closePunishRange);
        if (attackPoint != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(attackPoint.position, closePunishRadius);
        }
    }
}
