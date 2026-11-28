using System.Collections.Generic;

/// <summary>Karar motoruna gecirilmis dusman aileleri (belge 10.2).</summary>
public enum EnemyArchetype
{
    Melee = 0,
    Duelist = 1,
    Warden = 2,
    Assassin = 3,
    Caster = 4,
    Trapper = 5,
    Resonator = 6,
    Berserker = 7,
    Colossus = 8,
}

/// <summary>
/// Kod varsayilani hamle listeleri (EnemySO.moveSet atanmamissa). Saf C#: konsol denemesi her listenin adalet kurallarina
/// uydugunu (taahhut noktasi, sahte hamle, adil uyari tabani, maliyet) kontrol eder.
/// motionIndex = AttackMotion tam sayi degeri (1 sag-sol, 2 sol-sag, 3 yukaridan, 4 asagidan, 5 saplama, 6 donme,
/// 7 ezme, 8 kalkan, 9 atilma, 10 buyu, 11 atis).
/// Sureler saniye; hasar dusmanin veri hasarinin carpanidir.
/// </summary>
public static class EnemyMoveLibrary
{
    public const int MotionSlashRL = 1, MotionSlashLR = 2, MotionOverhead = 3, MotionRising = 4, MotionThrust = 5,
        MotionSpin = 6, MotionSlam = 7, MotionBash = 8, MotionLunge = 9, MotionCast = 10, MotionShot = 11;

    public static bool IsRangedMotion(int motionIndex) { return motionIndex == MotionCast || motionIndex == MotionShot; }

    public static EnemyIntelligence DefaultIntelligence(EnemyArchetype a, bool elite)
    {
        switch (a)
        {
            case EnemyArchetype.Melee: return elite ? EnemyIntelligence.Trained : EnemyIntelligence.Instinct;
            case EnemyArchetype.Duelist: return elite ? EnemyIntelligence.Master : EnemyIntelligence.Veteran;
            case EnemyArchetype.Assassin: return EnemyIntelligence.Veteran;
            case EnemyArchetype.Berserker: return elite ? EnemyIntelligence.Veteran : EnemyIntelligence.Trained;
            default: return EnemyIntelligence.Trained;
        }
    }

    private static AttackDefinition A(string id, int motion, ThreatWeight w, float windup, float active, float recovery,
        float commit, float min, float max, float cooldown, float dmg, float reach, float arc)
    {
        bool light = w == ThreatWeight.Light;
        return new AttackDefinition
        {
            id = id, motionIndex = motion, weight = w, windup = windup, active = active, recovery = recovery,
            commitAt01 = commit, minRange = min, maxRange = max, cooldown = cooldown, damageMultiplier = dmg,
            reach = reach, arcDegrees = arc, parryable = light, clashable = !IsRangedMotion(motion), dodgeable = true,
            clashPower = light ? 1f : 1.5f, threatCost = AttackDefinition.DefaultCost(w),
            trackSeconds = windup * 0.5f, trackDegreesPerSecond = 220f, baseWeight = 1f
        };
    }

    private static AttackDefinition Stance(string id, float windup, float hold, float recovery, float min, float max, float cooldown)
    {
        return new AttackDefinition
        {
            id = id, motionIndex = 0, weight = ThreatWeight.Light, tags = AttackTag.NonAttack, windup = windup, active = hold,
            recovery = recovery, commitAt01 = 0.5f, minRange = min, maxRange = max, cooldown = cooldown, threatCost = 0,
            parryable = false, clashable = false, dodgeable = false, trackSeconds = windup + hold, trackDegreesPerSecond = 360f,
            baseWeight = 1f, damageMultiplier = 0f, reach = 0f, arcDegrees = 0f
        };
    }

    public static List<AttackDefinition> For(EnemyArchetype a)
    {
        switch (a)
        {
            case EnemyArchetype.Melee: return Melee();
            case EnemyArchetype.Duelist: return Duelist();
            case EnemyArchetype.Warden: return Warden();
            case EnemyArchetype.Assassin: return Assassin();
            case EnemyArchetype.Caster: return Caster();
            case EnemyArchetype.Trapper: return Trapper();
            case EnemyArchetype.Resonator: return Resonator();
            case EnemyArchetype.Berserker: return Berserker();
            case EnemyArchetype.Colossus: return Colossus();
            default: return new List<AttackDefinition>();
        }
    }

    // ───────────────────────── Melee (Footman) ─────────────────────────
    public static List<AttackDefinition> Melee()
    {
        AttackDefinition slash = A("slash", MotionSlashRL, ThreatWeight.Light, 0.42f, 0.16f, 0.55f, 0.4f, 0f, 2.2f, 1.6f, 1f, 2.2f, 80f);
        slash.followUpId = "slash_back";
        AttackDefinition back = A("slash_back", MotionSlashLR, ThreatWeight.Light, 0.3f, 0.14f, 0.65f, 0.4f, 0f, 2.3f, 2.4f, 0.9f, 2.2f, 80f);
        back.tags = AttackTag.FollowUp;
        back.minIntelligence = EnemyIntelligence.Trained;
        AttackDefinition lunge = A("lunge", MotionThrust, ThreatWeight.Light, 0.55f, 0.16f, 0.7f, 0.45f, 2.2f, 4.2f, 3.2f, 1.1f, 1.6f, 40f);
        lunge.tags = AttackTag.AntiRetreat | AttackTag.AntiDash;
        lunge.lungeDistance = 1.6f;
        lunge.trackDegreesPerSecond = 160f;
        lunge.baseWeight = 0.8f;
        return new List<AttackDefinition> { slash, back, lunge };
    }

    // ───────────────────────── Duelist ─────────────────────────
    public static List<AttackDefinition> Duelist()
    {
        AttackDefinition slash = A("h_slash", MotionSlashRL, ThreatWeight.Light, 0.45f, 0.14f, 0.5f, 0.4f, 0f, 2.0f, 1.8f, 1f, 2.0f, 110f);
        slash.trackDegreesPerSecond = 240f;

        AttackDefinition overhead = A("overhead", MotionOverhead, ThreatWeight.Heavy, 0.7f, 0.16f, 0.9f, 0.5f, 0f, 2.2f, 4f, 1.6f, 2.1f, 70f);
        overhead.parryable = false; overhead.clashable = true; overhead.clashPower = 1.6f;
        overhead.trackDegreesPerSecond = 150f;
        overhead.baseWeight = 0.8f;

        AttackDefinition thrust = A("thrust", MotionThrust, ThreatWeight.Light, 0.5f, 0.14f, 0.6f, 0.45f, 1.2f, 3.2f, 2.6f, 1.1f, 2.4f, 30f);
        thrust.tags = AttackTag.AntiRetreat;
        thrust.lungeDistance = 1.2f;
        thrust.trackSeconds = 0.2f; thrust.trackDegreesPerSecond = 120f; // dar takip: yana kacis yener

        AttackDefinition delayed = A("delayed", MotionSlashLR, ThreatWeight.Light, 0.9f, 0.14f, 0.55f, 0.65f, 0f, 2.0f, 4f, 1.1f, 2.0f, 100f);
        delayed.tags = AttackTag.AntiParry;
        delayed.minIntelligence = EnemyIntelligence.Veteran;
        delayed.baseWeight = 0.7f;

        AttackDefinition feint = A("feint", MotionOverhead, ThreatWeight.Light, 0.6f, 0.14f, 0.3f, 0.55f, 0f, 2.1f, 5f, 1f, 2.0f, 90f);
        feint.tags = AttackTag.Feint | AttackTag.AntiParry;
        feint.feintAt01 = 0.3f;
        feint.followUpId = "feint_cut";
        feint.minIntelligence = EnemyIntelligence.Master;
        feint.baseWeight = 0.6f;
        AttackDefinition feintCut = A("feint_cut", MotionSlashRL, ThreatWeight.Light, 0.28f, 0.14f, 0.6f, 0.4f, 0f, 2.3f, 5f, 1f, 2.1f, 110f);
        feintCut.tags = AttackTag.FollowUp;
        feintCut.minIntelligence = EnemyIntelligence.Master;

        AttackDefinition dbl = A("double", MotionSlashRL, ThreatWeight.Light, 0.4f, 0.14f, 0.2f, 0.4f, 0f, 2.0f, 3.5f, 0.8f, 2.0f, 100f);
        dbl.followUpId = "double2";
        dbl.minIntelligence = EnemyIntelligence.Trained;
        AttackDefinition dbl2 = A("double2", MotionSlashLR, ThreatWeight.Light, 0.26f, 0.14f, 0.7f, 0.4f, 0f, 2.2f, 3.5f, 0.9f, 2.0f, 100f);
        dbl2.tags = AttackTag.FollowUp;
        dbl2.minIntelligence = EnemyIntelligence.Trained;

        AttackDefinition counter = A("counter", MotionThrust, ThreatWeight.Light, 0.3f, 0.12f, 0.6f, 0.3f, 0f, 2.3f, 3.5f, 1.2f, 2.2f, 40f);
        counter.tags = AttackTag.AntiAggression;
        counter.requiresPlayerAttack = true;
        counter.guardDuringWindup = true;
        counter.minIntelligence = EnemyIntelligence.Trained;
        counter.baseWeight = 1.4f;

        AttackDefinition guard = Stance("guard", 0.1f, 1.4f, 0.2f, 0f, 3.5f, 3f);
        guard.tags |= AttackTag.AntiAggression;
        guard.guardDuringWindup = true;
        guard.minIntelligence = EnemyIntelligence.Trained;
        guard.baseWeight = 0.7f;

        return new List<AttackDefinition> { slash, overhead, thrust, delayed, feint, feintCut, dbl, dbl2, counter, guard };
    }

    // ───────────────────────── Warden ─────────────────────────
    public static List<AttackDefinition> Warden()
    {
        AttackDefinition punish = A("punish", MotionSlam, ThreatWeight.Heavy, 0.6f, 0.16f, 0.9f, 0.5f, 0f, 1.6f, 2.4f, 1f, 1.6f, 120f);
        punish.parryable = false; punish.clashable = true; punish.clashPower = 1.8f;
        punish.playerStagger = 0.8f;
        punish.trackDegreesPerSecond = 120f;
        AttackDefinition shove = A("shove", MotionBash, ThreatWeight.Light, 0.35f, 0.12f, 0.5f, 0.4f, 0f, 1.4f, 3f, 0.6f, 1.3f, 70f);
        shove.clashable = false;
        shove.tags = AttackTag.AntiAggression;
        shove.playerStagger = 0.2f;
        shove.minIntelligence = EnemyIntelligence.Trained;
        shove.baseWeight = 0.8f;
        return new List<AttackDefinition> { punish, shove };
    }

    // ───────────────────────── Assassin ─────────────────────────
    public static List<AttackDefinition> Assassin()
    {
        AttackDefinition stab = A("stab", MotionThrust, ThreatWeight.Light, 0.32f, 0.1f, 0.35f, 0.5f, 0.6f, 3.5f, 2.5f, 1f, 1.4f, 140f);
        stab.lungeDistance = 2.2f;
        stab.trackSeconds = 0.15f; stab.trackDegreesPerSecond = 300f;
        AttackDefinition flank = A("flank_stab", MotionThrust, ThreatWeight.Light, 0.38f, 0.1f, 0.4f, 0.5f, 1.5f, 3.8f, 3.5f, 1.1f, 1.4f, 120f);
        flank.tags = AttackTag.AntiRepeat | AttackTag.AntiDash;
        flank.lungeDistance = 2.6f;
        flank.trackSeconds = 0.12f; flank.trackDegreesPerSecond = 260f;
        flank.minIntelligence = EnemyIntelligence.Veteran;
        flank.baseWeight = 0.8f;
        return new List<AttackDefinition> { stab, flank };
    }

    // ───────────────────────── Caster ─────────────────────────
    public static List<AttackDefinition> Caster()
    {
        AttackDefinition bolt = A("bolt", MotionCast, ThreatWeight.Light, 0.5f, 0.05f, 0.3f, 0.6f, 2.5f, 9.5f, 2f, 1f, 0f, 0f);
        bolt.trackSeconds = 0.3f; bolt.trackDegreesPerSecond = 180f;
        AttackDefinition over = A("overcharge", MotionCast, ThreatWeight.Heavy, 0.8f, 0.05f, 0.45f, 0.6f, 2.5f, 9.5f, 6f, 1.35f, 0f, 0f);
        over.tags = AttackTag.AntiRetreat;
        over.minIntelligence = EnemyIntelligence.Trained;
        over.trackSeconds = 0.4f; over.trackDegreesPerSecond = 150f;
        over.baseWeight = 0.6f;
        return new List<AttackDefinition> { bolt, over };
    }

    // ───────────────────────── Trapper ─────────────────────────
    public static List<AttackDefinition> Trapper()
    {
        AttackDefinition trap = Stance("trap", 0.3f, 0.1f, 0.2f, 0f, 99f, 8f);
        trap.tags |= AttackTag.AntiRetreat;
        return new List<AttackDefinition> { trap };
    }

    // ───────────────────────── Resonator ─────────────────────────
    public static List<AttackDefinition> Resonator()
    {
        AttackDefinition burst = A("sound_burst", MotionSpin, ThreatWeight.Light, 0.38f, 0.08f, 0.4f, 0.5f, 0f, 1.8f, 3f, 1f, 1.8f, 360f);
        burst.parryable = false; burst.clashable = false;
        burst.playerStagger = 0.22f;
        AttackDefinition rally = Stance("rally", 0.45f, 0.1f, 0.3f, 0f, 99f, 6f);
        rally.tags |= AttackTag.AntiAggression;
        AttackDefinition stat = Stance("tempo_static", 0.35f, 0.1f, 0.3f, 0f, 99f, 7.5f);
        stat.tags |= AttackTag.AntiRetreat;
        return new List<AttackDefinition> { burst, rally, stat };
    }

    // ───────────────────────── Berserker ─────────────────────────
    public static List<AttackDefinition> Berserker()
    {
        AttackDefinition c1 = A("chain1", MotionSlashRL, ThreatWeight.Light, 0.5f, 0.16f, 0.12f, 0.4f, 0f, 2.3f, 5f, 1f, 2.2f, 100f);
        c1.followUpId = "chain2"; c1.superArmor = true; c1.lungeDistance = 0.5f;
        AttackDefinition c2 = A("chain2", MotionSlashLR, ThreatWeight.Light, 0.3f, 0.16f, 0.12f, 0.4f, 0f, 2.6f, 5f, 1f, 2.2f, 100f);
        c2.tags = AttackTag.FollowUp; c2.followUpId = "chain3"; c2.superArmor = true; c2.lungeDistance = 0.6f;
        AttackDefinition c3 = A("chain3", MotionOverhead, ThreatWeight.Heavy, 0.45f, 0.18f, 1.4f, 0.45f, 0f, 2.8f, 5f, 1.6f, 2.3f, 80f);
        c3.tags = AttackTag.FollowUp; c3.superArmor = true; c3.lungeDistance = 0.8f;
        c3.parryable = false; c3.clashable = true; c3.clashPower = 1.7f;
        AttackDefinition charge = A("charge", MotionLunge, ThreatWeight.Light, 0.55f, 0.2f, 0.8f, 0.5f, 2.5f, 6f, 4f, 0.9f, 1.4f, 50f);
        charge.tags = AttackTag.AntiRetreat | AttackTag.AntiDash;
        charge.lungeDistance = 3f; charge.superArmor = true;
        charge.trackDegreesPerSecond = 140f;
        charge.baseWeight = 0.7f;
        return new List<AttackDefinition> { c1, c2, c3, charge };
    }

    // ───────────────────────── Colossus ─────────────────────────
    public static List<AttackDefinition> Colossus()
    {
        AttackDefinition slam = A("ground_slam", MotionSlam, ThreatWeight.Area, 0.95f, 0.14f, 1.3f, 0.55f, 0f, 2.6f, 4.5f, 1.7f, 2.8f, 140f);
        slam.parryable = false; slam.clashable = false;
        slam.playerStagger = 0.5f; slam.superArmor = true;
        slam.trackSeconds = 0.35f; slam.trackDegreesPerSecond = 90f;
        AttackDefinition sweep = A("sweep", MotionSlashRL, ThreatWeight.Heavy, 0.75f, 0.22f, 1.0f, 0.5f, 0f, 3.0f, 3.2f, 1.3f, 3.0f, 200f);
        sweep.parryable = false; sweep.clashable = true; sweep.clashPower = 2f;
        sweep.superArmor = true;
        sweep.trackSeconds = 0.3f; sweep.trackDegreesPerSecond = 80f;
        return new List<AttackDefinition> { slam, sweep };
    }

    // ───────────────────────── Boss hamle uyumlulugu ─────────────────────────
    /// <summary>
    /// Boss saldiri kimligine gore savunma uyumlulugu (eski "boss haric" yerine hamle basina): alan vuruslari
    /// parry/carpisma kabul etmez ama kacilir; atilma ve kombo vuruslari carpisilir; agir olanlar parry'lenmez.
    /// Bilinmeyen kimlik: normal bicakli vurus.
    /// </summary>
    public static AttackDefinition BossThreat(string attackId, bool heavy)
    {
        AttackDefinition d = A(string.IsNullOrEmpty(attackId) ? "boss" : attackId, MotionSlashRL,
            heavy ? ThreatWeight.Heavy : ThreatWeight.Light, 0.5f, 0.2f, 0.4f, 0.5f, 0f, 99f, 0f, 1f, 2f, 60f);
        d.parryable = !heavy;
        d.clashable = true;
        d.clashPower = heavy ? 1.6f : 1.2f;
        switch (attackId)
        {
            case "ground_slam":
            case "leap":
                d.weight = ThreatWeight.Area; d.threatCost = 3;
                d.parryable = false; d.clashable = false; d.motionIndex = MotionSlam;
                break;
            case "fan":
            case "bullets":
                d.parryable = false; d.clashable = false; d.motionIndex = MotionCast; // mermiler kendi tehdidini tasir
                break;
            case "dash":
            case "shadow_dash":
                d.motionIndex = MotionLunge; d.clashPower = heavy ? 1.8f : 1.4f;
                break;
            case "delayed":
                d.motionIndex = MotionOverhead;
                break;
            case "blood_lunge":
                d.weight = ThreatWeight.Heavy; d.threatCost = 2; d.parryable = false; d.clashPower = 1.9f; d.motionIndex = MotionLunge;
                break;
        }
        return d;
    }
}
