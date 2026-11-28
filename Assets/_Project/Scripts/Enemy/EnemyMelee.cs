using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Footman (Melee) - karar motorunda (F3). Icgudusel (elitte Egitimli): yatay kesik, Egitimli icin geri kesik devami,
/// uzaklasana atilan saplama. Elit mekanigi Yarma Kombosu (MeleeRendCombo) uc hamlelik bir zincirdir; ucuncusu
/// parry'lenmez (kizil), her darbe kendi adil uyarisini gosterir.
/// Eski serilestirilmis alanlar (tempoConfig, attackTiming) prefab verisi icin korunur; uyari sureleri artik hamle verisinden.
/// </summary>
public class EnemyMelee : EnemyBrain
{
    [System.Serializable]
    public class MeleeTempoConfig
    {
        public TempoTierFloatValue moveSpeedMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1.08f, t2 = 1.08f, t3 = 1.12f };
        public TempoTierFloatValue attackCooldownMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 0.92f, t2 = 0.92f, t3 = 0.98f };
        public TempoTierFloatValue recoveryMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1f, t2 = 1f, t3 = 1.35f };
        public TempoTierFloatValue stunDurationMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1f, t2 = 1f, t3 = 1.35f };
        public TempoTierFloatValue swingArcMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1f, t2 = 1f, t3 = 1.28f };
        public int t2ComboHits = 2;
        public int t3MinComboHits = 2;
        public int t3MaxComboHits = 3;
        public float windupTime = 0.35f;
        public float activeFrames = 0.18f;
        public float comboStepGap = 0.12f;
    }

    [System.Serializable]
    public class MeleeAttackTimingProfile
    {
        [Range(0.05f, 0.95f)] public float hitOpenNormalizedTime = 0.42f;
        [Range(0.1f, 1f)] public float hitCloseNormalizedTime = 0.66f;
        public float minimumHitOpenDelay = 0.04f;
        public float minimumActiveDuration = 0.05f;
        // Kullanilmiyor: eski yonlu sprite animasyonunun durum suresi payiydi (serilestirilmis veri icin duruyor).
        public float attackStatePadding = 0.02f;
    }

    [Header("Kilic supurmesi")]
    [Tooltip("Bicak menzili = attackRange + bu deger.")]
    public float bladeReachBonus = 0.1f;

    [Header("Arc Visual")]
    [Tooltip("WeaponArcVisual component'i. Enemy altindaki child'a eklenir.")]
    public WeaponArcVisual weaponArcVisual;

    [Header("Tempo")]
    public MeleeTempoConfig tempoConfig = new MeleeTempoConfig();

    [Header("Attack Timing")]
    public MeleeAttackTimingProfile attackTiming = new MeleeAttackTimingProfile();

    protected override EnemyArchetype Archetype => EnemyArchetype.Melee;

    protected override float BaseMoveSpeed =>
        (enemyData != null ? enemyData.moveSpeed : 3.5f) * tempoConfig.moveSpeedMultiplier.Evaluate(CurrentTempoTier);

    protected override void Start()
    {
        base.Start();
        deathDelay = ResolveDeathAnimationDelay(0.8f);
        if (weaponArcVisual != null && enemyData != null)
            weaponArcVisual.range = enemyData.attackRange;
    }

    protected override void OnMovesBuilt(List<AttackDefinition> moves)
    {
        float range = enemyData != null ? enemyData.attackRange : 2.1f;
        float arc = weaponArcVisual != null ? weaponArcVisual.arcAngle : 80f;
        foreach (AttackDefinition m in moves)
        {
            if (m.id == "slash" || m.id == "slash_back")
            {
                m.reach = range + bladeReachBonus;
                m.maxRange = range + 0.1f;
                m.arcDegrees = arc;
            }
        }

        // Elit: Yarma Kombosu (uc darbelik zincir, son darbe kizil).
        if (HasEliteMechanic(EliteMechanicType.MeleeRendCombo) && ActiveEliteProfile != null && ActiveEliteProfile.meleeRendCombo != null)
        {
            EliteMeleeRendComboSettings s = ActiveEliteProfile.meleeRendCombo;
            float reach = Mathf.Max(0.6f, range * 0.55f) + Mathf.Max(0.6f, range * 0.65f);
            float baseArc = arc > 0f ? arc : 100f;
            float gap2 = (s.secondGapRange.x + s.secondGapRange.y) * 0.5f + s.reactionGap;
            float gap3 = (s.thirdGapRange.x + s.thirdGapRange.y) * 0.5f + s.reactionGap;

            AttackDefinition r1 = Rend("rend", (s.firstWindupRange.x + s.firstWindupRange.y) * 0.5f, s.activeFrames, gap2,
                s.firstHitDamageMultiplier, reach, baseArc, s.hitStaggerDuration, false);
            r1.followUpId = "rend2";
            r1.cooldown = 2.4f;
            r1.baseWeight = 1.3f;
            AttackDefinition r2 = Rend("rend2", 0.22f, s.activeFrames, gap3, s.secondHitDamageMultiplier, reach, baseArc, s.hitStaggerDuration, false);
            r2.tags = AttackTag.FollowUp;
            r2.followUpId = "rend_heavy";
            AttackDefinition r3 = Rend("rend_heavy", 0.35f, s.activeFrames, Mathf.Max(0.4f, s.recoveryDuration), s.thirdHitDamageMultiplier,
                reach, baseArc * s.heavyCleaveArcMultiplier, s.hitStaggerDuration * 1.15f, true);
            r3.tags = AttackTag.FollowUp;
            moves.Add(r1);
            moves.Add(r2);
            moves.Add(r3);
        }
    }

    private static AttackDefinition Rend(string id, float windup, float active, float recovery, float dmg, float reach, float arc, float stagger, bool heavy)
    {
        return new AttackDefinition
        {
            id = id, motionIndex = heavy ? EnemyMoveLibrary.MotionOverhead : 0, weight = heavy ? ThreatWeight.Heavy : ThreatWeight.Light,
            parryable = !heavy, clashable = true, dodgeable = true, clashPower = heavy ? 1.5f : 1f,
            windup = Mathf.Max(heavy ? 0.35f : 0.22f, windup), active = Mathf.Max(0.08f, active), recovery = Mathf.Max(0.05f, recovery),
            commitAt01 = 0.4f, trackSeconds = 0.08f, trackDegreesPerSecond = 120f, minRange = 0f, maxRange = reach + 0.2f,
            cooldown = 2.4f, damageMultiplier = dmg, reach = reach, arcDegrees = arc, threatCost = heavy ? 2 : 1,
            baseWeight = 1f, playerStagger = stagger, minIntelligence = EnemyIntelligence.Instinct
        };
    }

    protected override float MoveDamage(AttackDefinition move)
    {
        float baseDamage = enemyData != null ? enemyData.damage : 10f;
        return GetEffectiveDamage(baseDamage) * Mathf.Max(0f, move.damageMultiplier);
    }

    protected override void OnSwingResult(AttackDefinition move, EnemyPlayerHitResult result)
    {
        if (move.id.StartsWith("rend", System.StringComparison.Ordinal) && result.damaged && result.playerController != null)
        {
            float knock = ActiveEliteProfile != null && ActiveEliteProfile.meleeRendCombo != null ? ActiveEliteProfile.meleeRendCombo.hitKnockback : 6f;
            result.playerController.ApplyExternalStagger(move.playerStagger, Aim * knock * (move.IsHeavy ? 1.2f : 1f));
            return;
        }
        base.OnSwingResult(move, result);
    }

    protected override void Update()
    {
        base.Update();
        if (weaponArcVisual != null && PlayerTransform != null && !IsDying)
            weaponArcVisual.UpdateVisuals(transform.position, Aim, Machine.IsActing, false);
    }

    public override void Stun(float duration)
    {
        base.Stun(duration * tempoConfig.stunDurationMultiplier.Evaluate(CurrentTempoTier));
    }

    protected override void OnDeathAnimationStart()
    {
        base.OnDeathAnimationStart();
        Collider2D rootCollider = GetComponent<Collider2D>();
        if (rootCollider != null)
            rootCollider.enabled = false;
    }
}
