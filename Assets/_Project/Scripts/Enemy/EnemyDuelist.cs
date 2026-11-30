using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Duellocu - karar motorunda (F3, belge 10.2). Veteran (elitte Usta). Repertuvar: yatay kesik, agir inis (parry'lenmez,
/// carpisilir), saplama (dar takip: yana kacis yener), gecikmeli kesik (AntiParry), sahte hamle (yalniz Usta) ve devami,
/// cift darbe, karsilik (oyuncunun GORUNUR saldirisina cevap; girdi okumaz), gard durusu.
/// Gard artik gard sayacidir (EnemyDefenseController): menzildeyken ve saldirmazken gard kalkik; on yaydan gelen darbe
/// cani az dusurur, gard sayacini eritir; sayac bitince gard bir sure acik. Eski "3 blok kirar" sayaci bunun yerine gecti.
/// Elit Gard Borcu (DuelistGuardDebt): bloklanan her darbe borc yazar; borc dolunca kalkan darbesi + agir yarma zinciri.
/// Eski tempo tablosundaki hazirlik kisaltmalari kaldirildi (baski/tempo uyariyi kisaltmaz); bekleme carpani duruyor.
/// </summary>
public class EnemyDuelist : EnemyBrain, IParryReactive
{
    [System.Serializable]
    public class DuelistTempoConfig
    {
        public TempoTierFloatValue moveSpeedMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1.06f, t2 = 1.08f, t3 = 1.12f };
        public TempoTierFloatValue attackCooldownMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 0.92f, t2 = 0.82f, t3 = 0.76f };
        [Tooltip("Kullanilmiyor (F3): tempo uyariyi kisaltmaz. Serilestirilmis veri icin duruyor.")]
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
    [Tooltip("Gard yayi (derece).")]
    public float blockAngle = 140f;
    [SerializeField] private bool isGuarding = false;
    [Tooltip("Gard sayaci kac ortalama vurusla erir (gard kapasitesi bundan hesaplanir).")]
    public int blocksToBreakGuard = 3;
    [Tooltip("Kullanilmiyor (F3): gard sayaci kendi yenilenme gecikmesini kullanir.")]
    public float blockCounterResetTime = 2.5f;
    [Tooltip("Kullanilmiyor (F3): gard kirilma suresi CombatRulesSO.guardBrokenSecondsByClass.")]
    public float guardBreakDuration = 1.3f;

    [Header("Combat")]
    public float damage = 15f;
    [Tooltip("Kullanilmiyor (F3): hazirlik hamle verisinden.")]
    public float attackWindup = 0.6f;
    public Transform attackPoint;
    public float attackRadius = 1f;

    [Header("Kilic supurmesi")]
    public float bladeSwingSeconds = 0.14f;
    [Tooltip("Agir yarma (Guard Debt) savurusunun yay acisi.")]
    public float cleaveSwingArc = 160f;

    [Header("Arc Visual")]
    public WeaponArcVisual weaponArcVisual;

    [Header("Tempo")]
    public DuelistTempoConfig tempoConfig = new DuelistTempoConfig();

    [Header("Animation")]
    [SerializeField] private float deathAnimDuration = 0.5f;

    [Header("Attack Alignment")]
    [SerializeField] private bool autoAlignAttackPoint = true;

    private float attackPointDistanceX;
    private int guardDebtCount;
    private float guardDebtExpireTime;
    private float nextGuardDebtTime;
    private EnemyOverheadMeter overheadMeter;

    public bool AllowParryExecute => true;

    protected override EnemyArchetype Archetype => EnemyArchetype.Duelist;
    protected override float BaseMoveSpeed => moveSpeed * tempoConfig.moveSpeedMultiplier.Evaluate(CurrentTempoTier);
    protected override float ExtraCooldownScale => tempoConfig.attackCooldownMultiplier.Evaluate(CurrentTempoTier);
    protected override float PreferredRange => attackRange * 0.92f;
    // V3 P4: donus hizi arketip profilinden (CombatCoreRules.enemy.duelist 280 / elit 300; toparlanmada yavas).

    /// <summary>Ortalama oyuncu vurusu (baslangic kilici ~15) x gard carpani; kapasite = blocksToBreakGuard vurus.</summary>
    public override EnemyGuardProfile DefaultGuardProfile => new EnemyGuardProfile
    {
        capacity = Mathf.Max(1, blocksToBreakGuard) * 17.5f,
        arcDegrees = blockAngle + tempoConfig.blockAngleBonus.Evaluate(CurrentTempoTier),
        healthReduction = 0.85f,
        guardDamageMultiplier = 1.25f,
        regenDelay = 1.2f,
        regenPerSecond = 22f
    };

    /// <summary>
    /// Pasif gard: menzildeyken ve hamle yapmazken (gozlem/konumlanma). V3 P4: yalniz baskiyi fark edince kalkar. V3 P10:
    /// okuma guardUpThreshold'u ya da yuk guardUpLoadThreshold'u gecince; duzensiz spam da gardi kaldirir, tekduze baski
    /// Parry/Perfect'e, yuksek yuk Parry'ye doner. Inceleme: kalkis gorunur ('GARD'), kaldiran saldiri gardlanmaz, savunma
    /// ya da kirilma gardi indirir (PassiveGuardUp, EnemyPassiveGuardTell).
    /// </summary>
    public override bool IsDefenseGuardActive
    {
        get
        {
            if (IsDying || PlayerTransform == null) return false;
            if (BrainState != EnemyBrainState.Observe && BrainState != EnemyBrainState.Position) return false;
            if (!PassiveGuardUp) return false;
            return Vector2.Distance(transform.position, PlayerTransform.position) <= attackRange + blockRangeBonus;
        }
    }

    protected override void Start()
    {
        base.Start();
        deathDelay = ResolveDeathAnimationDelay(deathAnimDuration);
        if (attackPoint != null)
            attackPointDistanceX = Mathf.Abs(attackPoint.position.x - transform.position.x);
        overheadMeter = GetComponent<EnemyOverheadMeter>();
        if (overheadMeter == null)
            overheadMeter = gameObject.AddComponent<EnemyOverheadMeter>();
        RefreshGuardDebtMeter();
        if (weaponArcVisual != null)
            weaponArcVisual.range = attackRadius;
        Defense.RefreshFromOwnerData(true); // gard profili alanlardan (blocksToBreakGuard) kurulsun
    }

    protected override void OnMovesBuilt(List<AttackDefinition> moves)
    {
        // Menzil: saldiri noktasi + yaricap (prefab olcusu). Kutuphane 2.0 birim varsayar.
        float baseReach = attackPoint != null
            ? Mathf.Abs(attackPoint.position.x - transform.position.x) + attackRadius
            : attackRange + 0.5f;
        float k = Mathf.Clamp(baseReach / 2f, 0.6f, 1.6f);
        foreach (AttackDefinition m in moves)
        {
            if (!m.IsAttack) continue;
            m.reach *= k;
            m.maxRange *= k;
            m.minRange *= k;
            if (m.cooldown > 0f) m.cooldown *= Mathf.Max(0.3f, attackCooldown / 3f);
        }

        if (HasEliteMechanic(EliteMechanicType.DuelistGuardDebt) && ActiveEliteProfile != null && ActiveEliteProfile.duelistGuardDebt != null)
        {
            EliteDuelistGuardDebtSettings s = ActiveEliteProfile.duelistGuardDebt;
            AttackDefinition bash = new AttackDefinition
            {
                id = "debt_bash", motionIndex = EnemyMoveLibrary.MotionBash, weight = ThreatWeight.Light, parryable = true,
                clashable = false, dodgeable = true, clashPower = 1f, windup = Mathf.Max(0.22f, s.bashWindup), active = 0.12f,
                recovery = Mathf.Max(0.1f, s.interPhaseDelay), commitAt01 = 0.4f, trackSeconds = 0.1f, trackDegreesPerSecond = 200f,
                minRange = 0f, maxRange = attackRange + guardDebtRangeBonus, cooldown = s.debtCooldown, damageMultiplier = s.bashDamageMultiplier,
                reach = Mathf.Max(0.8f, s.bashRange), arcDegrees = 80f, threatCost = 1, baseWeight = 3f, lungeDistance = 0.9f,
                followUpId = "debt_cleave", minIntelligence = EnemyIntelligence.Instinct
            };
            AttackDefinition cleave = new AttackDefinition
            {
                id = "debt_cleave", motionIndex = EnemyMoveLibrary.MotionOverhead, weight = ThreatWeight.Heavy, parryable = false,
                clashable = true, dodgeable = true, clashPower = 1.6f, windup = Mathf.Max(0.35f, s.cleaveWindup), active = bladeSwingSeconds * 1.3f,
                recovery = 0.75f, commitAt01 = 0.45f, trackSeconds = 0.1f, trackDegreesPerSecond = 150f, minRange = 0f,
                maxRange = s.cleaveRange + 1f, cooldown = s.debtCooldown, damageMultiplier = s.cleaveDamageMultiplier,
                reach = (attackPoint != null ? attackPointDistanceX : 0.5f) + s.cleaveRange, arcDegrees = cleaveSwingArc, threatCost = 2,
                baseWeight = 1f, tags = AttackTag.FollowUp, minIntelligence = EnemyIntelligence.Instinct
            };
            moves.Add(bash);
            moves.Add(cleave);
        }
    }

    protected override bool CanUseMove(AttackDefinition move, float now)
    {
        if (move.id == "debt_bash")
        {
            EliteDuelistGuardDebtSettings s = ActiveEliteProfile != null ? ActiveEliteProfile.duelistGuardDebt : null;
            return s != null && guardDebtCount >= Mathf.Max(1, s.requiredGuardHits) && now >= nextGuardDebtTime;
        }
        return true;
    }

    protected override float MoveDamage(AttackDefinition move) => GetEffectiveDamage(damage) * Mathf.Max(0f, move.damageMultiplier);

    protected override void ApplyFacing(float targetX)
    {
        UpdateScaleFacing(targetX);
        SyncAttackPointToFacing();
    }

    protected override void OnMovePrepare(AttackDefinition move, float windup)
    {
        if (move.id == "debt_bash")
        {
            guardDebtCount = 0;
            guardDebtExpireTime = 0f;
            RefreshGuardDebtMeter();
            EmitCombatAction(EnemyCombatActionType.Skill, 1.2f);
        }
        if (move.id == "feint_cut" && DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.6f, "ALDATMACA", new Color(0.85f, 0.7f, 1f), 4.5f);
    }

    protected override void OnSwingResult(AttackDefinition move, EnemyPlayerHitResult result)
    {
        if (move.id == "debt_bash")
        {
            EliteDuelistGuardDebtSettings s = ActiveEliteProfile != null ? ActiveEliteProfile.duelistGuardDebt : null;
            nextGuardDebtTime = CombatCore.Now + (s != null ? s.debtCooldown : 4f);
            if (s == null) return;
            if (result.parried)
            {
                Stun(s.bashParryStunDuration);
                return;
            }
            if (result.damaged && result.playerController != null)
            {
                result.playerController.ApplyMovementLock(s.bashMovementLockDuration, true);
            }
            return;
        }
        base.OnSwingResult(move, result);
    }

    protected override void OnHitResolved(EnemyDamageResult result)
    {
        if (result.isSecondary || !result.guardApplied || result.guardBroke) return;
        if (HasEliteMechanic(EliteMechanicType.DuelistGuardDebt) && ActiveEliteProfile != null && ActiveEliteProfile.duelistGuardDebt != null)
        {
            guardDebtCount++;
            guardDebtExpireTime = Time.time + Mathf.Max(10f, ActiveEliteProfile.duelistGuardDebt.debtDecayDelay);
            RefreshGuardDebtMeter();
        }
    }

    protected override void Update()
    {
        base.Update();
        isGuarding = Defense != null && Defense.IsGuarding;
        if (guardDebtCount > 0 && Time.time >= guardDebtExpireTime)
        {
            guardDebtCount = 0;
            RefreshGuardDebtMeter();
        }
        if (weaponArcVisual != null && PlayerTransform != null && !IsDying)
            weaponArcVisual.UpdateVisuals(transform.position, Aim, BrainState == EnemyBrainState.Commit || BrainState == EnemyBrainState.Prepare, false);
    }

    public override void Stun(float duration)
    {
        float finalDuration = duration;
        if (CurrentTempoTier == TempoManager.TempoTier.T3 && duration >= 0.45f)
            finalDuration *= tempoConfig.t3PerfectParryVulnerabilityMultiplier;
        base.Stun(finalDuration);
    }

    public void OnParryReaction(ParryReactionContext context)
    {
        if (IsDying) return;
        // V3 P4: hamleye ozgu tepki (gard baskisi, zincir, karar gecikmesi). Duelist kilicini hizli toparlar: profilin kisa
        // karar gecikmesi. Stun T3 carpanini kendisi uygular.
        ApplyParryReaction(context);
    }

    private void SyncAttackPointToFacing()
    {
        if (!autoAlignAttackPoint || attackPoint == null)
            return;
        float side = transform.localScale.x >= 0f ? 1f : -1f;
        Vector3 position = attackPoint.position;
        position.x = transform.position.x + side * attackPointDistanceX;
        attackPoint.position = position;
    }

    protected override void OnDeathAnimationStart()
    {
        base.OnDeathAnimationStart();
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.enabled = false;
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

        int required = Mathf.Max(1, ActiveEliteProfile.duelistGuardDebt.requiredGuardHits);
        overheadMeter.Configure(ActiveEliteProfile.duelistGuardDebt.debtColor, 0.9f, 0.08f);
        overheadMeter.SetVisible(true);
        overheadMeter.SetProgress(guardDebtCount / (float)required);
    }
}
