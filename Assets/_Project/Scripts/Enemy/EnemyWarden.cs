using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyWarden : EnemyBase, IParryReactive
{
    [System.Serializable]
    public class WardenTempoConfig
    {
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

    private enum HitAngleZone
    {
        Front,
        Side,
        Back
    }

    private static readonly int AnimIsMoving = Animator.StringToHash("IsMoving");
    private static readonly int AnimIsGuarding = Animator.StringToHash("IsGuarding");
    private static readonly int AnimRepositionDash = Animator.StringToHash("RepositionDash");
    private static readonly int AnimClosePunish = Animator.StringToHash("ClosePunish");
    private static readonly int AnimBerserk = Animator.StringToHash("Berserk");
    private static readonly int AnimHurt = Animator.StringToHash("Hurt");
    private static readonly int AnimDie = Animator.StringToHash("Die");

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
    [Tooltip("Acikken yakin cezalandirma vurusu anlik mesafe kontrolu yerine savrulan silahla (BladeSweep) gelir.")]
    public bool useBladeSweep = true;
    public float bladeSwingArc = 120f;
    public float bladeSwingSeconds = 0.16f;
    private EnemyBladeSwing bladeSwing;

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

    private Transform playerTransform;
    private PlayerController playerController;
    private PlayerCombat playerCombat;
    private Animator animator;
    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private WardenLivingWall livingWall;

    private EnemyBase protectTarget;
    private WardenState currentState = WardenState.SeekingProtectTarget;
    private Coroutine activeActionRoutine;
    private float nextRepathTime;
    private Vector2 cachedGuardPoint;
    private float lastRepositionDashTime = -999f;
    private float lastClosePunishTime = -999f;
    private float lastShieldPunishTime = -999f;
    private float lastCollisionDamageTime = -999f;
    private float lastProtectTargetRefreshTime = -999f;
    private float lastBerserkChargeTime = -999f;
    private float berserkEndTime = -1f;
    private bool permanentBerserk;
    private bool isDead;
    private bool isExecutingAction;
    private bool isBerserkCharging;
    private float lastLivingWallTime = -999f;
    private bool livingWallWasActive;
    private Vector2 livingWallAnchorPosition;
    private float guardBrokenUntilTime;
    private Vector2 currentShieldForward = Vector2.right;
    private float eliteSpawnGraceEndTime;
    private bool elitePermanentBerserk;

    public bool AllowParryExecute => true;

    protected override void Start()
    {
        base.Start();
        deathDelay = ResolveDeathAnimationDelay(deathAnimDuration);
        if (useBladeSweep)
            bladeSwing = EnemyBladeSwing.GetOrAdd(this);

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            playerTransform = player.transform;
            playerController = player.GetComponent<PlayerController>();
            playerCombat = player.GetComponent<PlayerCombat>();
        }

        animator = GetComponentInChildren<Animator>();
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        livingWall = GetComponent<WardenLivingWall>();
        if (livingWall == null)
            livingWall = gameObject.AddComponent<WardenLivingWall>();
        currentShieldForward = GetDesiredShieldForward();
        eliteSpawnGraceEndTime = Time.time + 1.5f;

        TryAcquireProtectTarget();
        if (protectTarget != null)
            currentState = WardenState.Guarding;
        else
            currentState = WardenState.SeekingProtectTarget;
    }

    private void Update()
    {
        if (isDead || currentState == WardenState.Dead || playerTransform == null)
            return;

        bool wallActive = livingWall != null && livingWall.IsActive;
        if (livingWallWasActive && !wallActive)
            HandleLivingWallEnded();
        livingWallWasActive = wallActive;

        if (wallActive)
        {
            transform.position = livingWallAnchorPosition;
            if (rb != null)
                rb.linearVelocity = Vector2.zero;
        }

        if (isStunned)
        {
            if (rb != null)
                rb.linearVelocity = Vector2.zero;

            UpdateAnimator(false);
            return;
        }

        if (currentState != WardenState.Berserk)
            UpdateShieldFacing();

        if (currentState == WardenState.Berserk)
        {
            UpdateBerserk();
            return;
        }

        if (protectTarget != null && !HasValidProtectTarget())
        {
            if (!TryAcquireProtectTarget(true))
            {
                if (HasEliteMechanic(EliteMechanicType.WardenLivingDefenceWall))
                    EnterElitePermanentBerserk();
                else
                    EnterBerserk(CountOtherLivingEnemies() > 0);
            }
            return;
        }

        if (protectTarget == null && !TryAcquireProtectTarget())
        {
            if (Time.time >= eliteSpawnGraceEndTime)
                EnterBerserk(CountOtherLivingEnemies() > 0);
            else
                UpdateAnimator(false);
            return;
        }

        UpdateGuarding();
    }

    public override void TakeDamage(float amount)
    {
        if (isDead)
            return;

        if (CanUseShieldDefense())
        {
            HitAngleZone hitZone = EvaluateIncomingHitZone();
            if (hitZone == HitAngleZone.Front)
            {
                ApplyShieldFrontPunish();
                amount *= tempoConfig.frontDamageMultiplier.Evaluate(CurrentTempoTier);
                if (amount <= 0.001f)
                    return;
            }
            else if (hitZone == HitAngleZone.Side)
            {
                amount *= tempoConfig.sideDamageMultiplier.Evaluate(CurrentTempoTier);
            }
        }

        if (animator != null)
            animator.SetTrigger(AnimHurt);

        base.TakeDamage(amount);
    }

    public override void Stun(float duration)
    {
        if (isDead)
            return;

        CancelActiveAction();
        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        float finalDuration = duration;
        if (duration >= 0.45f)
            finalDuration *= tempoConfig.heavyVulnerabilityMultiplier.Evaluate(CurrentTempoTier);

        base.Stun(finalDuration);
    }

    public void OnParryReaction(ParryReactionContext context)
    {
        if (isDead)
            return;

        CancelActiveAction();

        float reactionDuration = Mathf.Max(0.05f, context.duration) * tempoConfig.heavyVulnerabilityMultiplier.Evaluate(CurrentTempoTier);
        if (context.breakGuard)
            guardBrokenUntilTime = Time.time + reactionDuration;

        if (animator != null)
            animator.SetTrigger(AnimHurt);

        base.Stun(reactionDuration);
    }

    protected override void OnDeathAnimationStart()
    {
        isDead = true;
        currentState = WardenState.Dead;
        CancelActiveAction();

        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        if (animator != null)
            animator.SetTrigger(AnimDie);

        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.enabled = false;
    }

    private void UpdateGuarding()
    {
        currentState = WardenState.Guarding;
        FaceTowardsPlayer();
        if (Time.time >= nextRepathTime)
        {
            cachedGuardPoint = GetGuardPoint();
            nextRepathTime = Time.time + repathInterval;
        }

        if (!isExecutingAction && CanStartClosePunish())
        {
            StartAction(ClosePunishRoutine());
            return;
        }

        TryUpdateLivingWall();

        if (!isExecutingAction && CanStartRepositionDash())
        {
            StartAction(RepositionDashRoutine());
            return;
        }

        float distance = Vector2.Distance(transform.position, cachedGuardPoint);
        bool wallLocked = livingWall != null && livingWall.IsActive;
        bool holdGround = !wallLocked &&
                          playerTransform != null &&
                          Vector2.Distance(transform.position, playerTransform.position) <= closePunishRange * 1.35f;
        bool isMoving = !wallLocked && !holdGround && distance > positionTolerance;

        if (rb != null)
        {
            if (isMoving)
            {
                Vector2 dir = (cachedGuardPoint - (Vector2)transform.position).normalized;
                rb.linearVelocity = dir * GetEffectiveMoveSpeed(guardMoveSpeed);
            }
            else
            {
                rb.linearVelocity = Vector2.zero;
            }
        }

        UpdateAnimator(isMoving);
    }

    private void UpdateBerserk()
    {
        FaceTowardsPlayer();
        if (!permanentBerserk && Time.time >= berserkEndTime)
        {
            if (TryAcquireProtectTarget())
            {
                currentState = WardenState.Guarding;
                permanentBerserk = false;
                if (rb != null)
                    rb.linearVelocity = Vector2.zero;
                return;
            }

            permanentBerserk = true;
        }

        float chargeCooldown = berserkChargeCooldown;
        if (elitePermanentBerserk)
            chargeCooldown *= 0.42f;

        if (!isExecutingAction && Time.time >= lastBerserkChargeTime + (GetEffectiveCooldownDuration(chargeCooldown) / Mathf.Max(0.01f, GetSupportAttackSpeedMultiplier())))
        {
            StartAction(BerserkChargeRoutine());
            return;
        }

        if (rb != null)
        {
            Vector2 dir = ((Vector2)playerTransform.position - (Vector2)transform.position).normalized;
            float berserkMove = berserkMoveSpeed;
            if (elitePermanentBerserk)
                berserkMove *= 1.35f;
            rb.linearVelocity = dir * GetEffectiveMoveSpeed(berserkMove);
        }

        UpdateAnimator(true);
    }

    private IEnumerator RepositionDashRoutine()
    {
        isExecutingAction = true;
        currentState = WardenState.RepositionDash;
        lastRepositionDashTime = Time.time;
        if (animator != null)
            animator.SetTrigger(AnimRepositionDash);

        float elapsed = 0f;
        while (elapsed < repositionDashDuration)
        {
            if (protectTarget == null)
                break;

            Vector2 desired = GetGuardPoint();
            Vector2 toPoint = desired - (Vector2)transform.position;
            if (toPoint.magnitude <= positionTolerance)
                break;

            if (rb != null)
                rb.linearVelocity = toPoint.normalized * GetEffectiveMoveSpeed(repositionDashSpeed);

            elapsed += Time.deltaTime;
            yield return null;
        }

        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        isExecutingAction = false;
        currentState = WardenState.Guarding;
    }

    private IEnumerator ClosePunishRoutine()
    {
        isExecutingAction = true;
        currentState = WardenState.ClosePunish;
        lastClosePunishTime = Time.time;
        float attackSpeedMultiplier = Mathf.Max(0.01f, GetSupportAttackSpeedMultiplier());

        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        if (animator != null)
            animator.SetTrigger(AnimClosePunish);

        float punishWindup = GetEffectiveCooldownDuration(closePunishWindup) / attackSpeedMultiplier;
        if (playerTransform != null)
        {
            Vector2 origin = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position;
            TelegraphAttack(punishWindup, (Vector2)playerTransform.position - (Vector2)transform.position,
                Vector2.Distance(origin, transform.position) + closePunishRadius, bladeSwingArc, true);
        }
        yield return new WaitForSeconds(punishWindup);

        if (useBladeSweep && bladeSwing != null && !isDead && !isStunned && playerTransform != null)
        {
            Vector2 strikeOrigin = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position;
            Vector2 aim = (Vector2)playerTransform.position - (Vector2)transform.position;
            bool punishParried = false;
            bladeSwing.SwingAtCircle(strikeOrigin, Mathf.Max(0.05f, closePunishRadius), aim, bladeSwingArc, bladeSwingSeconds,
                GetEffectiveDamage(closePunishDamage), result =>
                {
                    if (result.parried)
                        punishParried = true;
                    else if (result.damaged)
                        result.playerController?.ApplyExternalStagger(closePunishStunDuration, Vector2.zero);
                }, true);
            yield return bladeSwing.WaitUntilDone();

            if (punishParried)
            {
                yield return new WaitForSeconds(GetEffectiveCooldownDuration(closePunishRecovery * tempoConfig.punishRecoveryMultiplier.Evaluate(CurrentTempoTier)) / attackSpeedMultiplier);
                isExecutingAction = false;
                currentState = WardenState.Guarding;
                yield break;
            }
        }
        else if (!isDead && !isStunned && playerTransform != null)
        {
            Vector2 strikeOrigin = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position;
            float strikeRadius = Mathf.Max(0.05f, closePunishRadius);
            bool playerInRange = Vector2.Distance(strikeOrigin, playerTransform.position) <= strikeRadius;

            if (playerInRange)
            {
                ParrySystem parry = playerTransform.GetComponent<ParrySystem>();
                if (parry != null && parry.TryBlockMelee(strikeOrigin, gameObject))
                {
                    yield return new WaitForSeconds(GetEffectiveCooldownDuration(closePunishRecovery * tempoConfig.punishRecoveryMultiplier.Evaluate(CurrentTempoTier)) / attackSpeedMultiplier);
                    isExecutingAction = false;
                    currentState = WardenState.Guarding;
                    yield break;
                }

                if (playerController != null && playerController.IsInvulnerable)
                {
                    playerTransform.GetComponent<DashPerkController>()?.NotifyMeleeDodged(this);
                }
                else
                {
                    if (playerCombat != null)
                        playerCombat.TakeDamage(GetEffectiveDamage(closePunishDamage));

                    playerController?.ApplyExternalStagger(closePunishStunDuration, Vector2.zero);
                }
            }
        }

        yield return new WaitForSeconds(GetEffectiveCooldownDuration(closePunishRecovery * tempoConfig.punishRecoveryMultiplier.Evaluate(CurrentTempoTier)) / attackSpeedMultiplier);
        isExecutingAction = false;
        currentState = WardenState.Guarding;
    }

    private IEnumerator BerserkChargeRoutine()
    {
        isExecutingAction = true;
        isBerserkCharging = true;
        currentState = WardenState.Berserk;
        lastBerserkChargeTime = Time.time;

        float elapsed = 0f;
        while (elapsed < BerserkChargeDuration)
        {
            if (playerTransform == null)
                break;

            Vector2 dir = ((Vector2)playerTransform.position - (Vector2)transform.position).normalized;
            if (rb != null)
            {
                float chargeSpeed = elitePermanentBerserk ? berserkChargeSpeed * 1.3f : berserkChargeSpeed;
                rb.linearVelocity = dir * GetEffectiveMoveSpeed(chargeSpeed);
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        isBerserkCharging = false;
        isExecutingAction = false;
    }

    private void StartAction(IEnumerator routine)
    {
        CancelActiveAction();
        activeActionRoutine = StartCoroutine(routine);
    }

    private void CancelActiveAction()
    {
        if (activeActionRoutine != null)
            StopCoroutine(activeActionRoutine);

        activeActionRoutine = null;
        isExecutingAction = false;
        isBerserkCharging = false;
        bladeSwing?.Cancel();
        CancelTelegraph();
    }

    private void EnterBerserk(bool temporary)
    {
        protectTarget = null;
        currentState = WardenState.Berserk;
        livingWall?.Deactivate();
        permanentBerserk = !temporary;
        elitePermanentBerserk = false;
        berserkEndTime = temporary ? Time.time + berserkDuration : float.PositiveInfinity;
        guardBrokenUntilTime = 0f;
        CancelActiveAction();

        if (animator != null)
            animator.SetBool(AnimBerserk, true);
    }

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
                if (distance < bestPriorityDistance)
                {
                    bestPriorityDistance = distance;
                    bestPriorityTarget = enemy;
                }
            }
            else if (distance < bestFallbackDistance)
            {
                bestFallbackDistance = distance;
                bestFallbackTarget = enemy;
            }
        }

        protectTarget = bestPriorityTarget != null ? bestPriorityTarget : bestFallbackTarget;
        if (protectTarget == null)
        {
            if (temporarySummon != null && temporarySummon.Summoner != null && temporarySummon.Summoner.CurrentHealth > 0f && temporarySummon.Summoner.gameObject.activeInHierarchy)
                protectTarget = temporarySummon.Summoner;
        }

        if (protectTarget != null)
        {
            currentState = WardenState.Guarding;
            permanentBerserk = false;
            if (animator != null)
                animator.SetBool(AnimBerserk, false);
        }

        return protectTarget != null;
    }

    private bool HasValidProtectTarget()
    {
        return protectTarget != null &&
               protectTarget.CurrentHealth > 0f &&
               protectTarget.gameObject.activeInHierarchy;
    }

    private int CountOtherLivingEnemies()
    {
        IReadOnlyList<EnemyBase> allEnemies = EnemyBase.ActiveEnemies;
        int count = 0;
        for (int i = 0; i < allEnemies.Count; i++)
        {
            EnemyBase enemy = allEnemies[i];
            if (enemy == null || enemy == this || enemy.CurrentHealth <= 0f || !enemy.gameObject.activeInHierarchy)
                continue;

            count++;
        }

        return count;
    }

    private Vector2 GetGuardPoint()
    {
        if (protectTarget == null || playerTransform == null)
            return transform.position;

        Vector2 targetPos = protectTarget.transform.position;
        Vector2 toPlayer = (Vector2)playerTransform.position - targetPos;
        if (toPlayer.sqrMagnitude <= 0.001f)
            return targetPos;

        return targetPos + toPlayer.normalized * interceptOffset;
    }

    private bool CanStartRepositionDash()
    {
        if (protectTarget == null)
            return false;
        if (livingWall != null && livingWall.IsActive)
            return false;

        float cooldown = GetEffectiveCooldownDuration(repositionDashCooldown * tempoConfig.repositionCooldownMultiplier.Evaluate(CurrentTempoTier));
        if (Time.time < lastRepositionDashTime + cooldown)
            return false;

        return Vector2.Distance(transform.position, cachedGuardPoint) >= dashTriggerDistance;
    }

    private bool CanStartClosePunish()
    {
        if (livingWall != null && livingWall.IsActive)
            return false;
        if (Time.time < lastClosePunishTime + (GetEffectiveCooldownDuration(closePunishCooldown) / Mathf.Max(0.01f, GetSupportAttackSpeedMultiplier())))
            return false;

        return Vector2.Distance(transform.position, playerTransform.position) <= closePunishRange;
    }

    private bool CanUseShieldDefense()
    {
        return currentState != WardenState.Berserk &&
               Time.time >= guardBrokenUntilTime;
    }

    private HitAngleZone EvaluateIncomingHitZone()
    {
        if (playerTransform == null)
            return HitAngleZone.Front;

        Vector2 toPlayer = ((Vector2)playerTransform.position - (Vector2)transform.position).normalized;
        float angle = Vector2.Angle(currentShieldForward, toPlayer);
        if (angle <= shieldFrontHalfAngle)
            return HitAngleZone.Front;

        if (angle >= 180f - shieldFrontHalfAngle)
            return HitAngleZone.Back;

        return HitAngleZone.Side;
    }

    private Vector2 GetDesiredShieldForward()
    {
        if (playerTransform == null)
            return transform.localScale.x >= 0f ? Vector2.right : Vector2.left;

        Vector2 toPlayer = (Vector2)playerTransform.position - (Vector2)transform.position;
        if (toPlayer.sqrMagnitude <= 0.001f)
            return currentShieldForward.sqrMagnitude > 0.001f ? currentShieldForward : Vector2.right;

        return toPlayer.normalized;
    }

    private void UpdateShieldFacing()
    {
        Vector2 desiredForward = GetDesiredShieldForward();
        float turnMultiplier = tempoConfig.shieldTurnSpeedMultiplier.Evaluate(CurrentTempoTier);
        float lerpFactor = Mathf.Clamp01(shieldTurnSpeed * turnMultiplier * Time.deltaTime);
        currentShieldForward = Vector2.Lerp(currentShieldForward, desiredForward, lerpFactor).normalized;
        if (currentShieldForward.sqrMagnitude <= 0.001f)
            currentShieldForward = desiredForward;
    }

    private void ApplyShieldFrontPunish()
    {
        if (Time.time < lastShieldPunishTime + ShieldPunishCooldown)
            return;

        lastShieldPunishTime = Time.time;

        if (playerController != null)
        {
            Vector2 away = ((Vector2)playerTransform.position - (Vector2)transform.position).normalized;
            playerController.ApplyExternalStagger(
                shieldHitPlayerStaggerDuration,
                away * shieldHitKnockback);
        }

        if (TempoManager.Instance != null && shieldHitTempoSteal > 0f)
            TempoManager.Instance.AddTempo(-shieldHitTempoSteal);
    }

    private void FaceTowardsPlayer()
    {
        if (playerTransform == null)
            return;

        UpdateScaleFacing(playerTransform.position.x);
    }

    private void UpdateAnimator(bool isMoving)
    {
        if (animator == null)
            return;

        animator.SetBool(AnimIsMoving, isMoving);
        animator.SetBool(AnimIsGuarding, CanUseShieldDefense() && currentState != WardenState.Berserk && !isExecutingAction);
        animator.SetBool(AnimBerserk, currentState == WardenState.Berserk);
    }

    private void TryUpdateLivingWall()
    {
        if (!HasEliteMechanic(EliteMechanicType.WardenLivingDefenceWall) || ActiveEliteProfile == null || protectTarget == null || livingWall == null)
            return;

        EliteWardenLivingWallSettings settings = ActiveEliteProfile.wardenLivingDefenceWall;
        if (livingWall.IsActive)
            return;

        if (Time.time < lastLivingWallTime + Mathf.Max(14f, settings.wallCooldown))
            return;

        float playerToTargetDistance = Vector2.Distance(playerTransform.position, protectTarget.transform.position);
        if (playerToTargetDistance > protectSearchRadius * 0.9f)
            return;

        livingWallAnchorPosition = transform.position;
        livingWall.Activate(currentShieldForward, settings);
        livingWallWasActive = true;
        EmitCombatAction(EnemyCombatActionType.Skill, 1.2f);
    }

    private void HandleLivingWallEnded()
    {
        lastLivingWallTime = Time.time;
        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        bool targetInvalid = !HasValidProtectTarget();
        bool targetTooFar = protectTarget != null &&
                            (Vector2.Distance(transform.position, protectTarget.transform.position) > protectSearchRadius * 0.85f ||
                             Vector2.Distance(playerTransform.position, protectTarget.transform.position) > protectSearchRadius * 0.9f);

        if (!targetInvalid && !targetTooFar)
            return;

        if (!TryAcquireProtectTarget(true))
        {
            if (HasEliteMechanic(EliteMechanicType.WardenLivingDefenceWall))
                EnterElitePermanentBerserk();
            else
                EnterBerserk(CountOtherLivingEnemies() > 0);
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryApplyBerserkCollisionDamage(collision.collider);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        TryApplyBerserkCollisionDamage(collision.collider);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryApplyBerserkCollisionDamage(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryApplyBerserkCollisionDamage(other);
    }

    private void TryApplyBerserkCollisionDamage(Collider2D other)
    {
        if (currentState != WardenState.Berserk || other == null || !other.CompareTag("Player") || IsDying)
            return;

        if (isBerserkCharging)
        {
            ParrySystem parry = other.GetComponent<ParrySystem>();
            if (parry != null && parry.TryBlockMelee(transform.position, gameObject))
            {
                lastCollisionDamageTime = Time.time;
                OnParryReaction(new ParryReactionContext
                {
                    isProjectile = false,
                    isPerfect = true,
                    breakGuard = false,
                    interruptOnly = false,
                    duration = elitePermanentBerserk ? 1f : 0.8f,
                    instigator = other.gameObject
                });

                if (rb != null)
                    rb.linearVelocity = Vector2.zero;

                return;
            }
        }

        if (Time.time < lastCollisionDamageTime + collisionDamageInterval)
            return;

        if (playerController != null && playerController.IsInvulnerable)
            return;

        lastCollisionDamageTime = Time.time;
        if (playerCombat != null)
        {
            float hitDamage = elitePermanentBerserk ? collisionDamage * 1.35f : collisionDamage;
            playerCombat.TakeDamage(GetEffectiveDamage(hitDamage));
        }
    }

    private void EnterElitePermanentBerserk()
    {
        EnterBerserk(false);
        elitePermanentBerserk = true;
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
