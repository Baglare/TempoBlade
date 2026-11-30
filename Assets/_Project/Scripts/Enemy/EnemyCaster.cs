using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Buyucu - karar motorunda (F3, belge 10.2). Egitimli. Menzilli buyu (bolt) ve daha agir, yavas hazirlanan asiri yuklu
/// buyu (overcharge; uzaklasan oyuncuya egilimli). Hazirlik buyu cemberiyle okunur; hazirlik artik baskiyla KISALMAZ
/// (eskiden GetEffectiveCooldownDuration ile kisaliyordu). Nisan yalniz hazirligin ilk kisminda izler; T2+'da oyuncunun
/// gorunen hareketine gore biraz onden nisan alir, taahhutten sonra nisan kilitlidir. Mermi kendi tehdidini tasir.
/// Butce: uzak saldirgan (kullanici karari) reddedilmez ama butceyi tuketir. Gardi yoktur. Elit Patlayan Kure eski mekanik.
/// </summary>
public class EnemyCaster : EnemyBrain, IParryReactive
{
    [System.Serializable]
    public class CasterTempoConfig
    {
        [Tooltip("Kullanilmiyor (F3): buyu hazirligi tempoyla kisalmaz.")]
        public TempoTierFloatValue castWindupMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 0.88f, t2 = 0.88f, t3 = 0.88f };
        public TempoTierFloatValue fireCooldownMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 0.95f, t2 = 0.95f, t3 = 0.95f };
        public float predictiveLeadTime = 0.25f;
        [Tooltip("Kullanilmiyor (F3): asiri yukleme artik karar motorunun hamlesi.")]
        public float overchargeChance = 0.35f;
        public float overchargeProjectileScale = 1.35f;
        public float overchargeDamageMultiplier = 1.35f;
        public float overchargeInterruptStunMultiplier = 1.5f;
        public float overchargeInterruptLockDuration = 1.2f;
    }

    [Header("Caster Settings")]
    public GameObject projectilePrefab;
    public Transform firePoint;
    public float attackRange = 8f;
    public float retreatRange = 5f;
    public float firePermissionRange = 9.5f;
    public float fireRate = 2f;
    public float castWindup = 0.35f;
    public float tacticalSearchRadius = 3f;
    public int tacticalSampleCount = 10;

    [Header("Tempo")]
    public CasterTempoConfig tempoConfig = new CasterTempoConfig();

    [Header("Animation")]
    [SerializeField] private float deathAnimDuration = 0.8f;

    private Rigidbody2D playerRb;
    private EnemyCastCircleTelegraph castCircleTelegraph;
    private bool canFireFromCurrent;
    private float nextTacticalEval;
    private Vector2 tacticalTarget;
    private bool hasTacticalTarget;

    public bool AllowParryExecute => true;

    protected override EnemyArchetype Archetype => EnemyArchetype.Caster;
    // V3 P7: menzilli saldirgan butce icindedir (oncelikli kira: sira beklemez ama kapasiteye sigmali).
    protected override bool BudgetExempt => true;
    protected override float ProjectileSpeedFor(AttackDefinition move) => PrefabProjectileSpeed(projectilePrefab);
    protected override float DetectRange => Mathf.Max(firePermissionRange, enemyData != null ? enemyData.detectionRange : 8f);
    protected override float BaseMoveSpeed => enemyData != null ? enemyData.moveSpeed : 3f;
    protected override float ExtraCooldownScale => tempoConfig.fireCooldownMultiplier.Evaluate(CurrentTempoTier) * Mathf.Max(0.3f, fireRate / 2f);
    protected override float PreferredRange => Mathf.Max(retreatRange + 0.75f, (retreatRange + attackRange) * 0.5f);

    protected override void Start()
    {
        base.Start();
        if (PlayerTransform != null) playerRb = PlayerTransform.GetComponent<Rigidbody2D>();
        castCircleTelegraph = GetComponent<EnemyCastCircleTelegraph>();
        if (castCircleTelegraph == null)
            castCircleTelegraph = gameObject.AddComponent<EnemyCastCircleTelegraph>();
        castCircleTelegraph.Configure(new Color(0.95f, 0.2f, 1f, 0.9f), 0.42f, 0.05f, 1.4f, 42);
        deathDelay = ResolveDeathAnimationDelay(deathAnimDuration);
    }

    protected override void OnMovesBuilt(List<AttackDefinition> moves)
    {
        foreach (AttackDefinition m in moves)
        {
            if (!m.IsAttack) continue;
            m.maxRange = firePermissionRange;
            m.minRange = Mathf.Min(m.minRange, retreatRange * 0.5f);
            if (m.id == "bolt") m.windup = Mathf.Max(m.windup, castWindup);
        }
    }

    protected override bool CanUseMove(AttackDefinition move, float now) => !move.IsAttack || canFireFromCurrent;

    protected override Vector2 TrackTarget(AttackDefinition move)
    {
        if (PlayerTransform == null) return transform.position;
        Vector2 target = PlayerTransform.position;
        if (CurrentTempoTier >= TempoManager.TempoTier.T2 && playerRb != null)
            target += playerRb.linearVelocity * tempoConfig.predictiveLeadTime;
        return target;
    }

    protected override void TickPositioning(float now, float dist, bool refused)
    {
        if (PlayerTransform == null) { Motor.Stop(); return; }
        Vector2 origin = firePoint != null ? (Vector2)firePoint.position : (Vector2)transform.position;
        if (now >= nextTacticalEval)
        {
            nextTacticalEval = now + 0.2f;
            RangedTacticalDecision decision = RangedTacticalMovementUtility.EvaluatePosition(
                transform, PlayerTransform, origin, PreferredRange, firePermissionRange, tacticalSearchRadius, tacticalSampleCount, transform);
            canFireFromCurrent = decision.canFireFromCurrent;
            hasTacticalTarget = decision.foundBetterPosition;
            tacticalTarget = decision.moveTarget;
            if (dist < retreatRange && !decision.foundBetterPosition)
            {
                Vector2 away = ((Vector2)transform.position - (Vector2)PlayerTransform.position).normalized;
                tacticalTarget = (Vector2)transform.position + away * tacticalSearchRadius;
                hasTacticalTarget = true;
            }
        }

        float speed = GetEffectiveMoveSpeed(BaseMoveSpeed);
        if (hasTacticalTarget && ((Vector2)transform.position - tacticalTarget).sqrMagnitude > 0.04f)
            Motor.MoveTo(tacticalTarget, speed, 0.2f);
        else
            Motor.Stop();
    }

    protected override void OnMovePrepare(AttackDefinition move, float windup)
    {
        castCircleTelegraph?.SetProgress(0f);
    }

    protected override void OnPrepareTick(AttackDefinition move, float now)
    {
        castCircleTelegraph?.SetProgress(Machine.Progress01(now));
    }

    protected override void ExecuteCommit(AttackDefinition move)
    {
        castCircleTelegraph?.FlashComplete();
        if (projectilePrefab == null || firePoint == null) return;
        bool overcharge = move.id == "overcharge";
        GameObject projObj = Instantiate(projectilePrefab, firePoint.position, Quaternion.identity);
        Projectile proj = projObj.GetComponent<Projectile>();
        if (proj == null) return;
        proj.owner = gameObject;
        proj.damage = GetEffectiveDamageFromData(proj.damage) * Mathf.Max(0.1f, move.damageMultiplier);
        if (overcharge)
        {
            proj.damage *= tempoConfig.overchargeDamageMultiplier / Mathf.Max(0.1f, move.damageMultiplier);
            projObj.transform.localScale *= tempoConfig.overchargeProjectileScale;
        }
        TryApplyEliteBurstOrb(projObj, ShouldUseEliteBurstOrb());
        proj.Launch(Aim);
    }

    protected override void OnMoveRecover(AttackDefinition move) { castCircleTelegraph?.Hide(); }

    protected override void OnMoveInterrupted(AttackDefinition move, bool feint) { castCircleTelegraph?.Hide(); }

    public override void Stun(float duration)
    {
        if (IsDying) return;
        AttackDefinition m = CurrentMove;
        if (m != null && m.id == "overcharge" && BrainState == EnemyBrainState.Prepare)
            duration *= tempoConfig.overchargeInterruptStunMultiplier;
        base.Stun(duration);
    }

    public void OnParryReaction(ParryReactionContext context)
    {
        if (IsDying) return;
        // V3 P4: karar motorunun hamleye ozgu tepkisi (sersemleme Stun ezmesinden gecer).
        ApplyParryReaction(context);
    }

    protected override void OnDeathAnimationStart()
    {
        base.OnDeathAnimationStart();
        castCircleTelegraph?.Hide();
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }

    private bool ShouldUseEliteBurstOrb()
    {
        if (ActiveEliteProfile == null) return false;
        CasterBurstOrbSettings burstSettings = ActiveEliteProfile.casterBurstOrb;
        bool mechanicEnabled = HasEliteMechanic(EliteMechanicType.CasterBurstOrb) || (burstSettings != null && burstSettings.burstOrbChance > 0f);
        if (!mechanicEnabled) return false;
        return burstSettings != null && Roll01() <= burstSettings.burstOrbChance;
    }

    private void TryApplyEliteBurstOrb(GameObject projectileObject, bool useBurstOrb)
    {
        if (projectileObject == null || !useBurstOrb || ActiveEliteProfile == null) return;
        CasterBurstOrbSettings burstSettings = ActiveEliteProfile.casterBurstOrb;
        if (burstSettings == null) return;
        ProjectileBurstOnImpact burst = projectileObject.GetComponent<ProjectileBurstOnImpact>();
        if (burst == null) burst = projectileObject.AddComponent<ProjectileBurstOnImpact>();
        burst.ConfigurePrimary(burstSettings, ActiveEliteProfile.eliteAudioEvent, ActiveEliteProfile.eliteCueColor);
        PlayEliteCue(projectileObject.transform.position, true, false);
    }
}
