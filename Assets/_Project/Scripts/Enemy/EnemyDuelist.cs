using System.Collections;
using UnityEngine;

public class EnemyDuelist : EnemyBase, IParryReactive
{
    [System.Serializable]
    public class DuelistTempoConfig
    {
        public TempoTierFloatValue moveSpeedMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1.06f, t2 = 1.08f, t3 = 1.12f };
        public TempoTierFloatValue attackCooldownMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 0.92f, t2 = 0.82f, t3 = 0.76f };
        public TempoTierFloatValue attackWindupMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 0.95f, t2 = 0.82f, t3 = 0.7f };
        public TempoTierFloatValue blockAngleBonus = new TempoTierFloatValue { t0 = 0f, t1 = 8f, t2 = 12f, t3 = 16f };
        public float t2ReadWindowDuration = 1f;
        public float t2ReadAttackWindow = 1.2f;
        public int t2ReadAttackCount = 3;
        public float t2ReadAttackCooldownMultiplier = 0.82f;
        public float t2ReadAttackWindupMultiplier = 0.75f;
        public float t3DuelStanceDuration = 2.6f;
        public float t3DuelStanceCooldown = 5.5f;
        public float t3DuelStanceMoveMultiplier = 1.12f;
        public float t3PerfectParryVulnerabilityMultiplier = 1.5f;
    }

    [Header("Duelist Settings")]
    public float moveSpeed = 2f;
    public float attackRange = 1.5f;
    public float blockRangeBonus = 1.15f;
    public float guardDebtRangeBonus = 0.85f;
    public float attackCooldown = 3f;

    [Header("Block Settings")]
    [Tooltip("Blocking angle (degrees). 180 means full frontal block.")]
    public float blockAngle = 140f;
    [SerializeField] private bool isGuarding = false;
    [Tooltip("Bu kadar vurus art arda bloklaninca gard kirilir (okunur acilik).")]
    public int blocksToBreakGuard = 3;
    [Tooltip("Bloklanan vurus sayaci bu sure vurus gelmezse sifirlanir (sn).")]
    public float blockCounterResetTime = 2.5f;
    [Tooltip("Gard kirilinca acik kalma suresi (sn).")]
    public float guardBreakDuration = 1.3f;
    private int blockedHits;
    private float lastBlockTime;

    [Header("Combat")]
    public float damage = 15f;
    public float attackWindup = 0.6f;
    public Transform attackPoint;
    public float attackRadius = 1f;

    [Header("Kilic supurmesi")]
    // Vuruslar savrulan bicakla (BladeSweep) gelir.
    [Tooltip("Savurusun suresi (sn).")]
    public float bladeSwingSeconds = 0.14f;
    [Tooltip("Agir yarma (Guard Debt) savurusunun yay acisi.")]
    public float cleaveSwingArc = 160f;

    [Header("Arc Visual")]
    [Tooltip("WeaponArcVisual component'i. Enemy altindaki child'a eklenir.")]
    public WeaponArcVisual weaponArcVisual;

    [Header("Tempo")]
    public DuelistTempoConfig tempoConfig = new DuelistTempoConfig();

    [Header("Animation")]
    [SerializeField] private float deathAnimDuration = 0.5f;

    [Header("Attack Alignment")]
    [SerializeField] private bool autoAlignAttackPoint = true;

    private Transform playerTransform;
    private EnemyBladeSwing bladeSwing;
    private float attackPointDistanceX;
    private float nextAttackTime;
    private bool isAttacking;
    private bool isDead;
    private bool guardBroken;
    private Coroutine guardBreakRoutine;
    private float baseBlockAngle;
    private float readWindowEndTime;
    private float duelStanceEndTime;
    private float nextDuelStanceTime;
    private float guardHoldUntilTime;
    private float guardPressureUntilTime;
    private int guardDebtCount;
    private float guardDebtExpireTime;
    private float nextGuardDebtTime;
    private EnemyOverheadMeter overheadMeter;

    public bool AllowParryExecute => true;

    protected override void Start()
    {
        base.Start();
        deathDelay = ResolveDeathAnimationDelay(deathAnimDuration);
        bladeSwing = EnemyBladeSwing.GetOrAdd(this);

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
            playerTransform = player.transform;

        if (attackPoint != null)
            attackPointDistanceX = Mathf.Abs(attackPoint.position.x - transform.position.x);
        isGuarding = true;
        guardBroken = false;
        overheadMeter = GetComponent<EnemyOverheadMeter>();
        if (overheadMeter == null)
            overheadMeter = gameObject.AddComponent<EnemyOverheadMeter>();
        RefreshGuardDebtMeter();

        if (weaponArcVisual != null)
            weaponArcVisual.range = attackRadius;

        ApplyTempoTuning(CurrentTempoTier);
    }

    protected override void OnTempoTierChanged(TempoManager.TempoTier tier)
    {
        base.OnTempoTierChanged(tier);
        ApplyTempoTuning(tier);
    }

    private void Update()
    {
        if (isDead)
            return;

        if (weaponArcVisual != null && playerTransform != null)
        {
            Vector2 dirToPlayer = ((Vector2)playerTransform.position - (Vector2)transform.position).normalized;
            weaponArcVisual.UpdateVisuals(transform.position, dirToPlayer, isAttacking, false);
        }

        bool isMoving = false;
        if (isStunned || playerTransform == null)
        {
            return;
        }

        FacePlayer();
        SyncAttackPointToFacing();
        UpdateReadAndStanceState();

        if (isAttacking)
            return;

        float dist = Vector2.Distance(transform.position, playerTransform.position);
        float guardRange = attackRange + blockRangeBonus;
        float guardDebtRange = attackRange + guardDebtRangeBonus;
        if (dist <= guardRange)
        {
            if (!guardBroken)
                isGuarding = true;

            if (dist <= guardDebtRange &&
                HasEliteMechanic(EliteMechanicType.DuelistGuardDebt) &&
                guardDebtCount >= GetGuardDebtRequiredHits() &&
                Time.time >= nextGuardDebtTime &&
                !guardBroken)
            {
                StartCoroutine(GuardDebtRoutine());
            }
            else if (dist <= attackRange && Time.time >= nextAttackTime && !guardBroken
                     && EnemyAttackCoordinator.TryAcquire(this, EnemyAttackSlot.Melee, 3f))
            {
                StartCoroutine(AttackRoutine());
            }
            else if (!guardBroken)
            {
                MaintainGuardSpacing();
                isMoving = true;
            }
        }
        else
        {
            isGuarding = false;
            MoveTowardsPlayer();
            isMoving = true;
        }
    }

    private void FacePlayer()
    {
        if (isAttacking || playerTransform == null)
            return;

        UpdateScaleFacing(playerTransform.position.x);
    }

    private void MoveTowardsPlayer()
    {
        float moveMultiplier = tempoConfig.moveSpeedMultiplier.Evaluate(CurrentTempoTier);
        if (IsDuelStanceActive)
            moveMultiplier *= tempoConfig.t3DuelStanceMoveMultiplier;

        transform.position = Vector2.MoveTowards(
            transform.position,
            playerTransform.position,
            GetEffectiveMoveSpeed(moveSpeed * moveMultiplier) * Time.deltaTime);
    }

    private void MaintainGuardSpacing()
    {
        if (playerTransform == null)
            return;

        Vector2 currentPosition = transform.position;
        Vector2 toPlayer = (Vector2)playerTransform.position - currentPosition;
        float distance = toPlayer.magnitude;
        if (distance <= 0.001f)
            return;

        Vector2 radialDirection = toPlayer.normalized;
        float desiredDistance = attackRange * 0.92f;
        float tooCloseDistance = attackRange * 0.55f;

        Vector2 moveDirection = Vector2.zero;
        if (distance > desiredDistance)
        {
            moveDirection = radialDirection;
        }
        else if (distance < tooCloseDistance)
        {
            moveDirection = -radialDirection;
        }

        if (moveDirection.sqrMagnitude <= 0.001f)
            return;

        float moveMultiplier = tempoConfig.moveSpeedMultiplier.Evaluate(CurrentTempoTier) * 0.92f;
        if (IsDuelStanceActive)
            moveMultiplier *= tempoConfig.t3DuelStanceMoveMultiplier;

        float step = GetEffectiveMoveSpeed(moveSpeed * moveMultiplier) * Time.deltaTime;
        Vector2 candidate = currentPosition + moveDirection.normalized * step;
        if (!EnemyLineOfSightUtility.IsPointNavigable(candidate, 0.22f, transform))
        {
            return;
        }

        transform.position = candidate;
    }

    private IEnumerator AttackRoutine()
    {
        isAttacking = true;
        EmitCombatAction(EnemyCombatActionType.Attack);
        float attackSpeedMultiplier = Mathf.Max(0.01f, GetSupportAttackSpeedMultiplier());
        float currentWindup = attackWindup *
                              tempoConfig.attackWindupMultiplier.Evaluate(CurrentTempoTier) /
                              attackSpeedMultiplier;
        if (IsReadWindowActive)
            currentWindup *= tempoConfig.t2ReadAttackWindupMultiplier;
        if (IsDuelStanceActive)
            currentWindup *= 0.9f;
        currentWindup = CombatRules.FairWindup(currentWindup);

        if (attackPoint != null)
        {
            Vector2 toPoint = (Vector2)attackPoint.position - (Vector2)transform.position;
            float arc = weaponArcVisual != null ? weaponArcVisual.arcAngle : 100f;
            TelegraphAttack(currentWindup, GetAimToPlayer(), toPoint.magnitude + attackRadius, arc);
        }
        else
            TelegraphAttack(currentWindup);

        yield return new WaitForSeconds(currentWindup);

        isGuarding = false;
        if (!isDead && !isStunned)
            ResolveAttackHit();

        float recoveryTime = 0.8f;
        if (IsReadWindowActive)
            recoveryTime = 0.5f;
        if (IsDuelStanceActive)
            recoveryTime = 0.45f;

        yield return new WaitForSeconds(recoveryTime);

        isGuarding = !guardBroken;
        isAttacking = false;
        EnemyAttackCoordinator.Release(this, EnemyAttackSlot.Melee);

        float currentCooldown = attackCooldown *
                                tempoConfig.attackCooldownMultiplier.Evaluate(CurrentTempoTier) /
                                attackSpeedMultiplier;
        if (IsReadWindowActive)
            currentCooldown *= tempoConfig.t2ReadAttackCooldownMultiplier;
        if (IsDuelStanceActive)
            currentCooldown *= 0.85f;

        nextAttackTime = Time.time + GetEffectiveCooldownDuration(currentCooldown);
    }

    public override void TakeDamage(float amount)
    {
        if (isDead)
            return;

        // Ikincil hasar (kit/yanki yan etkisi) gard tepkisini tetiklemez; dogrudan isler.
        if (!IsSecondaryDamageActive && isGuarding && !guardBroken && IsPlayerInsideGuardArc())
        {
            // Gard sayaci: art arda bloklar gardi kirar (oyuncu ne yapacagini gorsun: "BLOK 2/3").
            if (Time.time - lastBlockTime > blockCounterResetTime) blockedHits = 0;
            lastBlockTime = Time.time;
            blockedHits++;
            if (blockedHits >= Mathf.Max(1, blocksToBreakGuard))
            {
                blockedHits = 0;
                BreakGuard(guardBreakDuration, "GARD KIRILDI!");
                return;
            }

            if (DamagePopupManager.Instance != null)
                DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.5f,
                    $"BLOK {blockedHits}/{Mathf.Max(1, blocksToBreakGuard)}", Color.cyan, 5f);

            if (HasEliteMechanic(EliteMechanicType.DuelistGuardDebt))
            {
                guardDebtCount++;
                guardDebtExpireTime = Time.time + Mathf.Max(10f, ActiveEliteProfile.duelistGuardDebt.debtDecayDelay);
                RefreshGuardDebtMeter();
            }

            guardHoldUntilTime = Mathf.Max(guardHoldUntilTime, Time.time + 0.45f);
            guardPressureUntilTime = Mathf.Max(guardPressureUntilTime, Time.time + 0.65f);
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + 0.2f);
            if (CurrentTempoTier >= TempoManager.TempoTier.T1)
                readWindowEndTime = Mathf.Max(readWindowEndTime, Time.time + 0.5f);

            return;
        }

        base.TakeDamage(amount);
    }

    public override void Stun(float duration)
    {
        float finalDuration = duration;
        if (CurrentTempoTier == TempoManager.TempoTier.T3 && duration >= 0.45f)
            finalDuration *= tempoConfig.t3PerfectParryVulnerabilityMultiplier;

        base.Stun(finalDuration);
        bladeSwing?.Cancel();
        isAttacking = false;
        isGuarding = false;
        guardPressureUntilTime = Mathf.Max(guardPressureUntilTime, Time.time + 0.12f);
    }

    public void OnParryReaction(ParryReactionContext context)
    {
        if (isDead)
            return;

        StopAllCoroutines();
        bladeSwing?.Cancel();
        CancelTelegraph();
        isAttacking = false;
        isGuarding = false;
        guardPressureUntilTime = Mathf.Max(guardPressureUntilTime, Time.time + 0.12f);

        float reactionDuration = Mathf.Max(0.05f, context.duration);
        if (CurrentTempoTier == TempoManager.TempoTier.T3)
            reactionDuration *= tempoConfig.t3PerfectParryVulnerabilityMultiplier;

        if (context.breakGuard)
        {
            if (guardBreakRoutine != null)
                StopCoroutine(guardBreakRoutine);

            guardBreakRoutine = StartCoroutine(GuardBreakRoutine(reactionDuration));
            return;
        }

        base.Stun(reactionDuration);
        StartCoroutine(RestoreGuardAfterDelay(reactionDuration));
    }

    private void ResolveAttackHit()
    {
        if (attackPoint == null)
            return;

        if (bladeSwing != null)
        {
            float arc = weaponArcVisual != null ? weaponArcVisual.arcAngle : 100f;
            bladeSwing.SwingAtCircle(attackPoint.position, attackRadius, GetAimToPlayer(), arc, bladeSwingSeconds, GetEffectiveDamage(damage));
        }
    }

    private void UpdateReadAndStanceState()
    {
        if (HasEliteMechanic(EliteMechanicType.DuelistGuardDebt) &&
            guardDebtCount > 0 &&
            Time.time >= guardDebtExpireTime)
        {
            guardDebtCount = 0;
            guardDebtExpireTime = 0f;
            RefreshGuardDebtMeter();
        }

        if (CurrentTempoTier >= TempoManager.TempoTier.T2 &&
            EnemySupportUtility.IsPlayerRepeatingBasicAttacks(tempoConfig.t2ReadAttackWindow, tempoConfig.t2ReadAttackCount))
        {
            readWindowEndTime = Mathf.Max(readWindowEndTime, Time.time + tempoConfig.t2ReadWindowDuration);
        }

        if (CurrentTempoTier == TempoManager.TempoTier.T3 &&
            !IsDuelStanceActive &&
            Time.time >= nextDuelStanceTime &&
            playerTransform != null &&
            Vector2.Distance(transform.position, playerTransform.position) <= attackRange + 0.6f)
        {
            duelStanceEndTime = Time.time + tempoConfig.t3DuelStanceDuration;
            nextDuelStanceTime = Time.time + tempoConfig.t3DuelStanceCooldown;
        }
    }

    private void ApplyTempoTuning(TempoManager.TempoTier tier)
    {
        if (baseBlockAngle <= 0f)
            baseBlockAngle = blockAngle;

        blockAngle = baseBlockAngle + tempoConfig.blockAngleBonus.Evaluate(tier);
    }

    private bool IsReadWindowActive => Time.time < readWindowEndTime;
    private bool IsDuelStanceActive => Time.time < duelStanceEndTime;

    /// <summary>
    /// Saldiri noktasini dusmanin baktigi tarafta tutar. Mesafe, Start'ta saldiri noktasinin dusmana olan
    /// yatay uzakligindan alinir (sprite siniri kullanilmaz); yon, kok olcegin isaretinden gelir.
    /// </summary>
    private void SyncAttackPointToFacing()
    {
        if (!autoAlignAttackPoint || attackPoint == null)
            return;

        float side = transform.localScale.x >= 0f ? 1f : -1f;
        Vector3 position = attackPoint.position;
        position.x = transform.position.x + side * attackPointDistanceX;
        attackPoint.position = position;
    }

    private bool IsPlayerInsideGuardArc()
    {
        if (playerTransform == null)
            return false;

        Vector2 facing = transform.localScale.x >= 0f ? Vector2.right : Vector2.left;
        Vector2 toPlayer = (Vector2)playerTransform.position - (Vector2)transform.position;
        if (toPlayer.sqrMagnitude <= 0.04f)
            return true;

        // Gard yalnizca onundeki acida gecerli (eskiden en az 184 derece = neredeyse her yon bloklaniyordu).
        // Dusman yalnizca saga/sola donuyor; ustten/alttan (yanlardan) girmek artik gardi atlatir.
        float effectiveHalfAngle = blockAngle * 0.5f;
        return Vector2.Angle(facing, toPlayer.normalized) <= effectiveHalfAngle;
    }

    protected override void OnDeathAnimationStart()
    {
        isDead = true;
        StopAllCoroutines();
        bladeSwing?.Cancel();

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.enabled = false;
    }


    private void HandleBladeClash(GameObject player, EnemyBase target, Vector2 point)
    {
        // Kilic carpismasi gardi aninda kirar (parry'nin veremedigi odul).
        if (target == this && !isDead)
            BreakGuard(Mathf.Max(guardBreakDuration, 1.5f), null);
    }

    private void BreakGuard(float duration, string popup)
    {
        if (isDead) return;
        isGuarding = false;
        blockedHits = 0;
        if (guardBreakRoutine != null) StopCoroutine(guardBreakRoutine);
        guardBreakRoutine = StartCoroutine(GuardBreakRoutine(duration));
        if (!string.IsNullOrEmpty(popup) && DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.7f, popup, new Color(1f, 0.8f, 0.3f), 7f);
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        BladeClash.OnClash += HandleBladeClash;
    }
    protected override void OnDisable()
    {
        base.OnDisable();
        BladeClash.OnClash -= HandleBladeClash;
    }

    private IEnumerator GuardBreakRoutine(float duration)
    {
        guardBroken = true;
        base.Stun(duration);
        yield return new WaitForSeconds(duration);

        guardBroken = false;
        if (!isDead)
            isGuarding = true;

        guardBreakRoutine = null;
    }

    private IEnumerator RestoreGuardAfterDelay(float duration)
    {
        yield return new WaitForSeconds(duration);
        if (!isDead && !guardBroken)
        {
            isGuarding = true;
            guardHoldUntilTime = Mathf.Max(guardHoldUntilTime, Time.time + 0.2f);
            guardPressureUntilTime = Mathf.Max(guardPressureUntilTime, Time.time + 0.25f);
        }
    }

    private IEnumerator GuardDebtRoutine()
    {
        EliteDuelistGuardDebtSettings settings = ActiveEliteProfile != null ? ActiveEliteProfile.duelistGuardDebt : null;
        if (settings == null)
            yield break;

        isAttacking = true;
        guardDebtCount = 0;
        guardDebtExpireTime = 0f;
        RefreshGuardDebtMeter();
        EmitCombatAction(EnemyCombatActionType.Skill, 1.2f);

        yield return new WaitForSeconds(settings.bashWindup);

        if (playerTransform != null)
        {
            float bashEngageDistance = Mathf.Max(0.8f, settings.bashRange * 0.82f);
            float currentDistance = Vector2.Distance(transform.position, playerTransform.position);
            if (currentDistance > bashEngageDistance)
            {
                Vector2 engageTarget = Vector2.MoveTowards(transform.position, playerTransform.position, Mathf.Min(currentDistance - bashEngageDistance, 0.9f));
                transform.position = engageTarget;
            }
        }

        isGuarding = false;
        if (playerTransform != null && Vector2.Distance(transform.position, playerTransform.position) <= settings.bashRange)
        {
            PlayerController controller = playerTransform.GetComponent<PlayerController>();
            ParrySystem parry = playerTransform.GetComponent<ParrySystem>();
            bool bashParried = parry != null && parry.TryBlockMelee(transform.position, gameObject);
            if (bashParried)
            {
                nextGuardDebtTime = Time.time + settings.debtCooldown;
                isAttacking = false;
                isGuarding = false;
                Stun(settings.bashParryStunDuration);
                yield break;
            }

            // Kilic carpismasi: az once carpisildiysa ya da oyuncu ayni anda vuruyorsa hasar yerine carpisma.
            if (!bashParried && (BladeClash.IsProtectedFrom(this) || BladeClash.TryTradeClash(this, playerTransform.gameObject)))
            {
                nextGuardDebtTime = Time.time + settings.debtCooldown;
                isAttacking = false;
                isGuarding = false;
                yield break;
            }

            if (!bashParried)
            {
                ApplyClashAwareDamage(playerTransform.GetComponent<PlayerCombat>(), GetEffectiveDamage(damage) * settings.bashDamageMultiplier);
                controller?.ApplyMovementLock(settings.bashMovementLockDuration, true);
                playerTransform.GetComponent<ParryPerkController>()?.ForceBaseParryOnly(settings.bashBaseParryOnlyDuration);
            }
        }

        yield return new WaitForSeconds(settings.interPhaseDelay);
        if (attackPoint != null)
            TelegraphAttack(settings.cleaveWindup, GetAimToPlayer(),
                ((Vector2)attackPoint.position - (Vector2)transform.position).magnitude + settings.cleaveRange, cleaveSwingArc, true, AttackMotion.Overhead, "cleave");
        yield return new WaitForSeconds(settings.cleaveWindup);
        ResolveGuardDebtCleave(settings);

        nextGuardDebtTime = Time.time + settings.debtCooldown;
        float debtRecoveryLock = Mathf.Max(0.55f, settings.interPhaseDelay + settings.cleaveWindup + 0.2f);
        nextAttackTime = Mathf.Max(nextAttackTime, Time.time + debtRecoveryLock);
        isAttacking = false;
        isGuarding = true;
    }

    private void ResolveGuardDebtCleave(EliteDuelistGuardDebtSettings settings)
    {
        // Sersemlemis/kirilmis Duelist yarmayi tamamlayamaz (erken carpisma ya da parry sonrasi vurus inmesin).
        if (attackPoint == null || isDead || isStunned)
            return;

        if (bladeSwing != null)
        {
            bladeSwing.SwingAtCircle(attackPoint.position, settings.cleaveRange, GetAimToPlayer(), cleaveSwingArc,
                bladeSwingSeconds * 1.3f, GetEffectiveDamage(damage) * settings.cleaveDamageMultiplier, null, true);
        }
    }

    private Vector2 GetAimToPlayer()
    {
        if (playerTransform == null)
            return Vector2.right;
        Vector2 aim = (Vector2)playerTransform.position - (Vector2)transform.position;
        return aim.sqrMagnitude > 0.0001f ? aim : Vector2.right;
    }

    private int GetGuardDebtRequiredHits()
    {
        return HasEliteMechanic(EliteMechanicType.DuelistGuardDebt) && ActiveEliteProfile != null
            ? Mathf.Max(1, ActiveEliteProfile.duelistGuardDebt.requiredGuardHits)
            : 999;
    }

    private void RefreshGuardDebtMeter()
    {
        if (overheadMeter == null)
            return;

        if (!HasEliteMechanic(EliteMechanicType.DuelistGuardDebt) || ActiveEliteProfile == null)
        {
            overheadMeter.SetVisible(false);
            return;
        }

        overheadMeter.Configure(ActiveEliteProfile.duelistGuardDebt.debtColor, 0.9f, 0.08f);
        overheadMeter.SetVisible(true);
        overheadMeter.SetProgress(guardDebtCount / (float)GetGuardDebtRequiredHits());
    }
}
