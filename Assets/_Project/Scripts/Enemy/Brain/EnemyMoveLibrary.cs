using System;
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
    // Donusturulen turler: tasarimin sekiz ailesinden birine baglanir (Family).
    /// <summary>Kacan atici; Assassin ailesi.</summary>
    Dasher = 9,
    /// <summary>Keskin nisanci; Caster ailesi.</summary>
    Deadeye = 10,
    /// <summary>Intihar bombacisi; Berserker ailesinin tehlike varyanti (kesilmesi zor tek alan darbesi, sonra yok olur).</summary>
    Kamikaze = 11,
    /// <summary>Bag kuran destek; Resonator ailesi.</summary>
    WardenLinker = 12,
    /// <summary>Profil tabanli boss (hamle listesi BossProfileSO'dan).</summary>
    Boss = 13,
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
            case EnemyArchetype.Dasher: return elite ? EnemyIntelligence.Veteran : EnemyIntelligence.Trained;
            case EnemyArchetype.Kamikaze: return EnemyIntelligence.Instinct;
            case EnemyArchetype.Boss: return EnemyIntelligence.Master;
            default: return EnemyIntelligence.Trained; // Deadeye, WardenLinker ve digerleri
        }
    }

    /// <summary>Turun tasarimdaki sekiz aileden hangisine ait oldugu (belge 10.2).</summary>
    public static EnemyArchetype Family(EnemyArchetype a)
    {
        switch (a)
        {
            case EnemyArchetype.Dasher: return EnemyArchetype.Assassin;
            case EnemyArchetype.Deadeye: return EnemyArchetype.Caster;
            case EnemyArchetype.Kamikaze: return EnemyArchetype.Berserker;
            case EnemyArchetype.WardenLinker: return EnemyArchetype.Resonator;
            default: return a;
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
            case EnemyArchetype.Dasher: return Dasher();
            case EnemyArchetype.Deadeye: return Deadeye();
            case EnemyArchetype.Kamikaze: return Kamikaze();
            case EnemyArchetype.WardenLinker: return WardenLinker();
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

    // ───────────────────────── Dasher (Assassin ailesi, menzilli avci) ─────────────────────────
    /// <summary>
    /// Kacan atici: telegrafli atis, saldiri olmayan yan atilma (yeniden konumlanma), gozlenebilir kacinma (oyuncunun saldirisi
    /// HAZIRLIKTAYKEN secilir; eski "%45 hasari yut" zari yok). Elit Sahte Cikis: cikis atilmasi -> telegrafli hamle -> kacis.
    /// </summary>
    public static List<AttackDefinition> Dasher()
    {
        AttackDefinition shot = A("shot", MotionShot, ThreatWeight.Light, 0.3f, 0.05f, 0.25f, 0.6f, 2f, 9.8f, 1.2f, 1f, 0f, 0f);
        shot.clashable = false;
        shot.trackSeconds = 0.18f; shot.trackDegreesPerSecond = 220f;

        AttackDefinition side = Stance("side_dash", 0.08f, 0.28f, 0.15f, 2.8f, 9.1f, 2.6f);
        side.lungeDistance = 5.04f; // 18 b/sn x 0.28 sn (eski atilma)
        side.tags |= AttackTag.AntiRepeat;
        side.baseWeight = 0.9f;
        AttackDefinition side2 = Stance("side_dash2", 0.05f, 0.28f, 0.15f, 0f, 99f, 0f);
        side2.tags |= AttackTag.FollowUp;
        side2.lungeDistance = 5.04f;

        AttackDefinition evade = Stance("evade", 0.06f, 0.28f, 0.2f, 0f, 4f, 2.4f);
        evade.tags |= AttackTag.AntiAggression;
        evade.requiresPlayerAttack = true;
        evade.minIntelligence = EnemyIntelligence.Trained;
        evade.lungeDistance = 5.04f;
        evade.baseWeight = 2.8f;

        return new List<AttackDefinition> { shot, side, side2, evade };
    }

    /// <summary>Elit Sahte Cikis zinciri (veri; Dasher elitse eklenir).</summary>
    public static List<AttackDefinition> DasherFalseExit(float snapActive, float firstDashActive, float escapeActive)
    {
        AttackDefinition exit = Stance("false_exit", 0.1f, Math.Max(0.1f, firstDashActive), 0.08f, 0f, 7.7f, 3.5f);
        exit.tags |= AttackTag.AntiRetreat;
        exit.minIntelligence = EnemyIntelligence.Veteran;
        exit.baseWeight = 1.2f;
        AttackDefinition snap = A("snap", MotionLunge, ThreatWeight.Light, 0.4f, Math.Max(0.1f, snapActive), 0.3f, 0.5f, 0f, 99f, 0f, 1f, 1.25f, 60f);
        snap.tags = AttackTag.FollowUp | AttackTag.AntiDash;
        snap.trackSeconds = 0.2f; snap.trackDegreesPerSecond = 260f;
        snap.lungeDistance = 4f; // calisma aninda taahhutte oyuncuya mesafeden (ust sinir hizla)
        snap.minIntelligence = EnemyIntelligence.Veteran;
        // Kacis yalniz harekettir (saldiri degil, atis yok); bitiris atisi ayri, gercek menzilli saldiri adimi: kendi uyarisi
        // (adil taban), taahhut penceresi, butce ve mermi tehdidi (inceleme 5, madde 8).
        AttackDefinition escape = Stance("false_exit_escape", 0.05f, Math.Max(0.1f, escapeActive), 0.1f, 0f, 99f, 0f);
        escape.tags |= AttackTag.FollowUp;
        escape.minIntelligence = EnemyIntelligence.Veteran;
        AttackDefinition shot = A("false_exit_shot", MotionShot, ThreatWeight.Light, 0.3f, 0.05f, 0.25f, 0.6f, 0f, 99f, 0f, 1f, 0f, 0f);
        shot.clashable = false;
        shot.tags = AttackTag.FollowUp;
        shot.trackSeconds = 0.15f; shot.trackDegreesPerSecond = 240f;
        shot.minIntelligence = EnemyIntelligence.Veteran;
        return new List<AttackDefinition> { exit, snap, escape, shot };
    }

    // ───────────────────────── Deadeye (Caster ailesi, keskin nisanci) ─────────────────────────
    /// <summary>
    /// Nisan kilitli atis: hazirligin %70'inde taahhut, izleme hazirligin %70'i boyunca sinirli donusle (nisan cizgisi bunu
    /// gosterir), sonra donuk. Yakindaki oyuncudan saldiri olmayan atilmayla uzaklasir, ardindan telegrafli kontrol atisi.
    /// </summary>
    public static List<AttackDefinition> Deadeye()
    {
        AttackDefinition shot = A("aim_shot", MotionShot, ThreatWeight.Light, 0.95f, 0.05f, 0.2f, 0.7f, 5.5f, 14f, 3.1f, 1f, 0f, 0f);
        shot.clashable = false;
        shot.trackSeconds = 0.95f * 0.7f; shot.trackDegreesPerSecond = 220f;
        shot.tags = AttackTag.AntiRetreat;
        AttackDefinition repo = Stance("reposition", 0.05f, 0.24f, 0.05f, 0f, 3.2f, 3.75f);
        repo.lungeDistance = 2.64f; // 11 b/sn x 0.24 sn
        repo.tags |= AttackTag.AntiAggression;
        repo.baseWeight = 3f;
        AttackDefinition control = A("control_shot", MotionShot, ThreatWeight.Light, 0.3f, 0.05f, 0.25f, 0.6f, 0f, 99f, 0f, 0.8f, 0f, 0f);
        control.clashable = false;
        control.tags = AttackTag.FollowUp;
        control.trackSeconds = 0.15f; control.trackDegreesPerSecond = 240f;
        AttackDefinition echo = A("echo_refire", MotionShot, ThreatWeight.Light, 0.6f, 0.05f, 0.2f, 0.7f, 0f, 99f, 0f, 1f, 0f, 0f);
        echo.clashable = false;
        echo.tags = AttackTag.FollowUp;
        echo.trackSeconds = 0.6f * 0.7f; echo.trackDegreesPerSecond = 220f;
        return new List<AttackDefinition> { shot, repo, control, echo };
    }

    // ───────────────────────── Kamikaze (Berserker ailesi, tehlike varyanti) ─────────────────────────
    /// <summary>
    /// Fitil: alan tehdidi (maliyet 2), parry patlamayi sondurur (dusman olur), carpisilmaz, kacilir. Hazirligin yarisindan once
    /// sersemletilirse fitil soner; sonra super zirhli (fitil yandi). Zincir fitili yalniz zincirle (muaf ama tuketir).
    /// </summary>
    public static List<AttackDefinition> Kamikaze()
    {
        AttackDefinition fuse = A("fuse", MotionSlam, ThreatWeight.Area, 0.45f, 0.1f, 0.1f, 0.5f, 0f, 1.4f, 0.5f, 1f, 2.5f, 360f);
        fuse.parryable = true; fuse.clashable = false; fuse.dodgeable = true; fuse.clashPower = 0f;
        fuse.threatCost = 2;
        fuse.superArmor = true;
        fuse.trackSeconds = 0f; fuse.trackDegreesPerSecond = 0f;
        AttackDefinition chain = fuse.Clone();
        chain.id = "chain_fuse";
        chain.tags = AttackTag.FollowUp;
        chain.minRange = 0f; chain.maxRange = 99f;
        return new List<AttackDefinition> { fuse, chain };
    }

    // ───────────────────────── WardenLinker (Resonator ailesi, destek) ─────────────────────────
    /// <summary>Muhafiz bagi ve muhafiz cagrisi: ikisi de saldiri degil (maliyet 0); hazirlik taahhutten once kesilirse bozulur.</summary>
    public static List<AttackDefinition> WardenLinker()
    {
        AttackDefinition link = Stance("guardian_link", 0.45f, 0.1f, 0.3f, 0f, 99f, 6f);
        link.tags |= AttackTag.AntiAggression;
        link.baseWeight = 1.2f;
        AttackDefinition call = Stance("warden_call", 0.55f, 0.1f, 0.3f, 0f, 99f, 12f);
        call.tags |= AttackTag.AntiRetreat;
        return new List<AttackDefinition> { link, call };
    }

    /// <summary>Muhafiz Gozu Donmus kipinin hamleleri (yalniz o kipte secilir). Hucum hizi taahhutte sabit, govde temasi ayri kimlik.</summary>
    public static List<AttackDefinition> WardenBerserk(float chargeSpeed, float chargeSeconds, float cooldown)
    {
        AttackDefinition charge = A("berserk_charge", MotionLunge, ThreatWeight.Light, 0.4f, Math.Max(0.1f, chargeSeconds), 0.35f, 0.45f,
            0f, 6f, cooldown, 1f, 1.1f, 120f);
        charge.lungeDistance = Math.Max(0f, chargeSpeed) * Math.Max(0.1f, chargeSeconds);
        charge.trackSeconds = 0.25f; charge.trackDegreesPerSecond = 160f;
        charge.tags = AttackTag.AntiRetreat | AttackTag.AntiDash;
        charge.clashPower = 1.2f;
        return new List<AttackDefinition> { charge };
    }

    // ───────────────────────── Boss (profil -> hamle verisi) ─────────────────────────

    /// <summary>Boss profilinin hamle verisi (BossMoveEntry'nin saf kopyasi; harness ve donusum icin).</summary>
    public struct BossMoveSpec
    {
        public BossMoveType type;
        public float weight, minRange, maxRange, recovery, moveCooldown, windup, radius, damageMultiplier, duration;
        public int count;
        public bool heavy;
    }

    /// <summary>Boss prefab'indaki eski ayarlar (profilsiz boss ve kombo/atilma sayilari).</summary>
    public struct BossTuning
    {
        public float meleeWindup, meleeRange, moveSpeed, dashSpeed;
        public int comboCount;
        public static BossTuning Default => new BossTuning { meleeWindup = 0.8f, meleeRange = 2f, moveSpeed = 3f, dashSpeed = 15f, comboCount = 3 };
    }

    /// <summary>Hamle turunun bas hamle kimligi (tehdit anahtari; eski BossTelegraph kimlikleriyle ayni).</summary>
    public static string BossKey(BossMoveType t)
    {
        switch (t)
        {
            case BossMoveType.MeleeCombo: return "combo";
            case BossMoveType.SprintDash: return "dash";
            case BossMoveType.BulletRing: return "bullets";
            case BossMoveType.ProjectileFan: return "fan";
            case BossMoveType.GroundSlam: return "ground_slam";
            case BossMoveType.LeapSlam: return "leap";
            case BossMoveType.Summon: return "summon";
            case BossMoveType.GuardStance: return "guard";
            case BossMoveType.DelayedStrike: return "delayed";
            case BossMoveType.ChainStrike: return "chain";
            case BossMoveType.BloodStance: return "blood_stance";
            case BossMoveType.ShadowDash: return "shadow_dash";
            case BossMoveType.EchoCombo: return "echo";
            default: return "boss";
        }
    }

    public const int BossMoveTypeCount = 13;

    /// <summary>Profilsiz boss (eski davranis): 1. faz yakinda kombo, uzakta atilma; 2. faz mermi halkasi.</summary>
    public static List<BossMoveSpec> LegacyBossSpecs(int phase, BossTuning t, float meleeCooldown, float burstGap)
    {
        List<BossMoveSpec> l = new List<BossMoveSpec>();
        if (phase <= 1)
        {
            l.Add(new BossMoveSpec { type = BossMoveType.MeleeCombo, weight = 1f, minRange = 0f, maxRange = t.meleeRange, recovery = meleeCooldown, windup = t.meleeWindup, count = t.comboCount, damageMultiplier = 1f, radius = 2.5f, duration = 1.2f });
            l.Add(new BossMoveSpec { type = BossMoveType.SprintDash, weight = 1f, minRange = t.meleeRange, maxRange = 99f, recovery = meleeCooldown, windup = 0.6f, count = 1, damageMultiplier = 1f, radius = 2.5f, duration = 1.2f });
        }
        else
            l.Add(new BossMoveSpec { type = BossMoveType.BulletRing, weight = 1f, minRange = 0f, maxRange = 99f, recovery = burstGap, windup = 0.5f, count = 8, damageMultiplier = 1f, radius = 2.5f, duration = 1.2f });
        return l;
    }

    private static AttackDefinition BossAttack(string id, int motion, ThreatWeight w, float windup, float active, float recovery,
        float reach, float arc, float lunge, float trackSec, float trackDeg)
    {
        // Profil degeri adil tabanin altindaysa veri tabana cekilir (calisma ani zaten tabanla uygular).
        windup = Math.Max(windup, w == ThreatWeight.Light ? 0.22f : 0.35f);
        AttackDefinition d = A(id, motion, w, windup, active, recovery, 0.4f, 0f, 99f, 0f, 1f, reach, arc);
        d.lungeDistance = lunge;
        d.trackSeconds = Math.Min(trackSec, windup * 0.9f);
        d.trackDegreesPerSecond = trackDeg;
        d.superArmor = true; // taahhutlu boss hamlesi kisa sendelemeyle kesilmez
        d.clashPower = w == ThreatWeight.Light ? 1.2f : 1.6f;
        return d;
    }

    private static AttackDefinition Step(AttackDefinition d)
    {
        d.tags |= AttackTag.FollowUp;
        d.minRange = 0f; d.maxRange = 99f; d.cooldown = 0f; d.baseWeight = 1f;
        return d;
    }

    /// <summary>
    /// Profil hamlelerinden boss hamle listesi (faz basina). Her girdi bir BAS hamle (agirlik = profil agirligi, menzil ve
    /// bekleme profilden) ve dizi ADIMLARI (FollowUp; boss zorunlu sirayla oynatir, her adim kendi uyarisi ve taahhudu).
    /// Uyumluluk hamle basina: yer vurusu ve sicrama alan (yalniz kacilir), atilmalar carpisilir, kombo sonu agir,
    /// gard durusu gard sayacini kullanir. Ayni turden ikinci girdi "#2" ekiyle ayrilir.
    /// </summary>
    public static List<AttackDefinition> BossMoves(IList<BossMoveSpec> specs, BossTuning t, bool includeSidestep)
    {
        List<AttackDefinition> list = new List<AttackDefinition>();
        Dictionary<BossMoveType, int> seen = new Dictionary<BossMoveType, int>();
        if (specs != null)
            for (int i = 0; i < specs.Count; i++)
            {
                BossMoveSpec s = specs[i];
                if (s.weight <= 0f) continue;
                int n;
                seen.TryGetValue(s.type, out n);
                seen[s.type] = n + 1;
                string sfx = n == 0 ? "" : "#" + (n + 1);
                AddBossType(list, s, t, sfx);
            }
        if (includeSidestep)
        {
            AttackDefinition side = Stance("sidestep", 0.02f, 0.2f, 0.1f, 0f, 3f, 0f);
            side.tags |= AttackTag.FollowUp;
            side.lungeDistance = t.moveSpeed * 4f * 0.2f;
            list.Add(side);
        }
        return list;
    }

    private static void AddBossType(List<AttackDefinition> list, BossMoveSpec s, BossTuning t, string sfx)
    {
        float lungeShort = t.moveSpeed * 6f * 0.2f; // eski TelegraphedLunge (hiz x6, 0.2 sn)
        float lungeChain = t.moveSpeed * 5f * 0.16f;
        AttackDefinition lead;
        switch (s.type)
        {
            case BossMoveType.MeleeCombo:
            {
                lead = BossAttack("combo" + sfx, MotionSlashRL, ThreatWeight.Light, t.meleeWindup, 0.2f, 0.3f, 1.2f, 50f, lungeShort, 0.2f, 180f);
                AttackDefinition c2 = Step(BossAttack("combo_2" + sfx, MotionSlashLR, ThreatWeight.Light, t.meleeWindup, 0.2f, 0.3f, 1.2f, 50f, lungeShort, 0.2f, 180f));
                AttackDefinition last = Step(BossAttack("combo_last" + sfx, MotionOverhead, ThreatWeight.Heavy, t.meleeWindup, 0.2f, 0.3f, 1.2f, 50f, lungeShort, 0.2f, 160f));
                last.parryable = false; last.clashable = true;
                list.Add(lead); list.Add(c2); list.Add(last);
                break;
            }
            case BossMoveType.SprintDash:
                lead = BossAttack("dash" + sfx, MotionLunge, ThreatWeight.Light, 0.6f, 0.3f, 0.3f, 1.2f, 30f, t.dashSpeed * 0.3f, 0.2f, 120f);
                lead.clashPower = 1.4f;
                lead.tags = AttackTag.AntiRetreat;
                list.Add(lead);
                break;
            case BossMoveType.BulletRing:
                // Mermiler tek tek saptirilabilir (temel mekanik; inceleme 5, madde 4): hamle verisi parry'ye izin verir, mermi
                // prefab'i da izin vermelidir. parryable = false yazilirsa hicbir mermisi saptirilamaz.
                lead = BossAttack("bullets" + sfx, MotionCast, ThreatWeight.Light, 0.5f, 0.05f, 0.2f, 0f, 0f, 0f, 0.25f, 360f);
                lead.parryable = true; lead.clashable = false;
                lead.tags = AttackTag.AntiRetreat;
                list.Add(lead);
                break;
            case BossMoveType.ProjectileFan:
                lead = BossAttack("fan" + sfx, MotionCast, ThreatWeight.Light, s.windup, 0.05f, 0.2f, 8f, 50f, 0f, 0.15f, 240f);
                lead.parryable = true; lead.clashable = false;
                lead.tags = AttackTag.AntiRetreat;
                list.Add(lead);
                break;
            case BossMoveType.GroundSlam:
                lead = BossAttack("ground_slam" + sfx, MotionSlam, ThreatWeight.Area, s.windup, 0.15f, 0.35f, s.radius, 360f, 0f, 0f, 0f);
                lead.parryable = false; lead.clashable = false; lead.dodgeable = true; lead.threatCost = 3;
                lead.damageMultiplier = s.damageMultiplier;
                lead.tags = AttackTag.AntiRepeat;
                list.Add(lead);
                break;
            case BossMoveType.LeapSlam:
                lead = BossAttack("leap" + sfx, MotionSlam, ThreatWeight.Area, s.windup, 0.1f, 0.4f, s.radius, 360f, 0f, s.windup * 0.4f, 360f);
                lead.commitAt01 = 0.45f;
                lead.parryable = false; lead.clashable = false; lead.dodgeable = true; lead.threatCost = 3;
                lead.damageMultiplier = s.damageMultiplier;
                lead.tags = AttackTag.AntiDash | AttackTag.AntiRetreat;
                list.Add(lead);
                break;
            case BossMoveType.Summon:
                lead = Stance("summon" + sfx, Math.Max(0.22f, s.windup), 0.1f, 0.3f, 0f, 99f, 0f);
                list.Add(lead);
                break;
            case BossMoveType.GuardStance:
            {
                lead = Stance("guard" + sfx, 0.1f, Math.Max(0.3f, s.duration), 0.2f, 0f, 99f, 0f);
                lead.guardDuringWindup = true;
                lead.tags |= AttackTag.AntiAggression;
                AttackDefinition counter = Step(BossAttack("guard_counter" + sfx, MotionThrust, ThreatWeight.Light, 0.25f, 0.2f, 0.4f, 1.2f, 45f, lungeShort, 0.12f, 240f));
                counter.tags |= AttackTag.AntiAggression;
                list.Add(lead); list.Add(counter);
                break;
            }
            case BossMoveType.DelayedStrike:
            {
                lead = BossAttack("delayed" + sfx, MotionOverhead, ThreatWeight.Light, Math.Max(0.22f, s.windup * 0.6f), 0.2f, 0.2f, t.meleeRange + 1.2f, 45f, 0f, 0.3f, 200f);
                lead.tags = AttackTag.Feint | AttackTag.AntiParry;
                lead.commitAt01 = 0.97f;
                lead.feintAt01 = 0.92f; // uyari sonuna kadar surer, vurmaz (erken parry/dash bosa gider)
                AttackDefinition strike = Step(BossAttack("delayed_strike" + sfx, MotionOverhead, s.heavy ? ThreatWeight.Heavy : ThreatWeight.Light,
                    Math.Max(s.heavy ? 0.35f : 0.22f, s.windup * 0.4f), 0.2f, 0.4f, 1.2f, 45f, lungeShort, 0.1f, 200f));
                if (s.heavy) { strike.parryable = false; strike.clashable = true; }
                strike.tags |= AttackTag.AntiParry;
                list.Add(lead); list.Add(strike);
                break;
            }
            case BossMoveType.ChainStrike:
            case BossMoveType.EchoCombo:
            {
                string root = s.type == BossMoveType.ChainStrike ? "chain" : "echo";
                float w = s.type == BossMoveType.EchoCombo ? Math.Max(0.25f, s.windup) : s.windup;
                lead = BossAttack(root + sfx, MotionSlashRL, ThreatWeight.Light, w, 0.16f, 0.08f, 1.2f, 45f, lungeChain, 0.12f, 220f);
                lead.tags = s.type == BossMoveType.ChainStrike ? AttackTag.AntiRepeat : AttackTag.AntiRepeat | AttackTag.AntiParry;
                AttackDefinition next = Step(BossAttack(root + "_next" + sfx, MotionSlashLR, ThreatWeight.Light, w, 0.16f, 0.08f, 1.2f, 45f, lungeChain, 0.12f, 220f));
                AttackDefinition last = Step(BossAttack(root + "_last" + sfx, MotionSlashRL, ThreatWeight.Light, w, 0.16f, 0.3f, 1.2f, 45f, lungeChain, 0.12f, 220f));
                AttackDefinition lastHeavy = Step(BossAttack(root + "_last_heavy" + sfx, MotionOverhead, ThreatWeight.Heavy, Math.Max(0.35f, w), 0.16f, 0.4f, 1.2f, 50f, lungeChain, 0.12f, 200f));
                lastHeavy.parryable = false; lastHeavy.clashable = true;
                list.Add(lead); list.Add(next); list.Add(last); list.Add(lastHeavy);
                if (s.type == BossMoveType.EchoCombo)
                {
                    AttackDefinition dash = Stance("echo_dash" + sfx, 0.05f, 0.15f, 0.05f, 0f, 99f, 0f);
                    dash.tags |= AttackTag.FollowUp;
                    dash.lungeDistance = t.moveSpeed * 5f * 0.15f;
                    list.Add(dash);
                }
                break;
            }
            case BossMoveType.BloodStance:
            {
                lead = Stance("blood_stance" + sfx, 0.1f, Math.Max(0.3f, s.duration), 0.1f, 0f, 99f, 0f);
                lead.tags |= AttackTag.AntiAggression;
                AttackDefinition lunge = Step(BossAttack("blood_lunge" + sfx, MotionLunge, ThreatWeight.Heavy, 0.35f, 0.22f, 0.5f, 1.2f, 60f, t.moveSpeed * 7f * 0.22f, 0.15f, 220f));
                lunge.parryable = false; lunge.clashable = true; lunge.clashPower = 1.9f;
                list.Add(lead); list.Add(lunge);
                break;
            }
            case BossMoveType.ShadowDash:
                lead = BossAttack("shadow_dash" + sfx, MotionLunge, ThreatWeight.Light, s.windup, 0.28f, 0.4f, 0.9f, 20f, 6f, 0.15f, 200f);
                lead.damageMultiplier = s.damageMultiplier;
                lead.clashPower = 1.4f;
                lead.tags = AttackTag.AntiDash;
                list.Add(lead);
                break;
            default:
                return;
        }
        lead.baseWeight = Math.Max(0.01f, s.weight);
        lead.minRange = s.minRange;
        lead.maxRange = Math.Max(s.minRange, s.maxRange);
        lead.cooldown = Math.Max(0f, s.moveCooldown);
        lead.minIntelligence = EnemyIntelligence.Instinct;
    }

    /// <summary>
    /// Bas hamleden sonra zorunlu sirayla oynanan adimlar (sabit kisim). Kombo: n-2 ara + agir son; zincir: n-2 ara + son
    /// (agir isaretliyse kizil). Kosullu adimlar (gard karsiligi, Kanli Kabul atilmasi, gecikmeli vurus, yanki adimlari)
    /// calisma aninda eklenir.
    /// </summary>
    public static List<string> BossSequence(BossMoveType type, int count, bool heavyLast, int comboCount, string sfx)
    {
        List<string> q = new List<string>();
        sfx = sfx ?? "";
        switch (type)
        {
            case BossMoveType.MeleeCombo:
            {
                int n = Math.Max(1, comboCount);
                for (int i = 0; i < n - 2; i++) q.Add("combo_2" + sfx);
                if (n >= 2) q.Add("combo_last" + sfx);
                break;
            }
            case BossMoveType.ChainStrike:
            case BossMoveType.EchoCombo:
            {
                string root = type == BossMoveType.ChainStrike ? "chain" : "echo";
                int n = Math.Max(2, count);
                for (int i = 0; i < n - 2; i++) q.Add(root + "_next" + sfx);
                q.Add(root + (heavyLast ? "_last_heavy" : "_last") + sfx);
                break;
            }
        }
        return q;
    }

    /// <summary>Hamle kimliginden (ek "#n" dahil) tur kokunu ayirir: "chain_next#2" -> "chain_next".</summary>
    public static string StripSuffix(string id)
    {
        if (string.IsNullOrEmpty(id)) return id;
        int k = id.IndexOf('#');
        return k < 0 ? id : id.Substring(0, k);
    }

    public static string SuffixOf(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        int k = id.IndexOf('#');
        return k < 0 ? "" : id.Substring(k);
    }
}

/// <summary>Boss hamle kutuphanesi turleri (BossProfileSO girdileri; saf kalmasi icin burada). Sira asset'lerde kayitlidir: degistirme.</summary>
public enum BossMoveType
{
    MeleeCombo,     // eski 3'lu kombo (son vurus kizil)
    SprintDash,     // eski uzun atilma
    BulletRing,     // eski 360 derece mermi halkasi
    ProjectileFan,  // oyuncuya dogru mermi yelpazesi
    GroundSlam,     // kendi cevresine kizil alan vurusu
    LeapSlam,       // oyuncunun (ya da kacis yonunun) uzerine sicrayip alan vurusu
    Summon,         // yardimci dusman cagirma
    GuardStance,    // gard: on taraftan gelen vuruslari bloklar, vurulursa karsilik verir
    DelayedStrike,  // gecikmeli vurus: uyari biter, duraksar, yeniden uyarip vurur (erken parry'ye karsi)
    ChainStrike,    // hizli kilic zinciri (son vurus kizil)
    BloodStance,    // Iblis golgesi: Kanli Kabul durusu (yari hasar alir, sonraki vurus guclenir)
    ShadowDash,     // Iblis golgesi: oyuncunun icinden gecen, temasla vuran atilma
    EchoCombo       // Ayna: oyuncunun kaydedilmis en guclu kombosunu geri oynatir
}
