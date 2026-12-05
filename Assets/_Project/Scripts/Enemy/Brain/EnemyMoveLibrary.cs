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

    /// <summary>
    /// V3 P4 hamleye ozgu Parry tepkisi (tasarim 4.1; baslangic verisi combat-v3-hamle-taslagi-gemini.md bolum 1): gard
    /// hasari normal / Perfect, tepki suresi normal / Perfect. Perfect normalden zayif olamaz (Validate).
    /// </summary>
    private static AttackDefinition ParryData(AttackDefinition m, float guardN, float guardP, float recN, float recP)
    {
        m.parryGuardDamage = guardN;
        m.perfectParryGuardDamage = Math.Max(guardN, guardP);
        m.parriedRecovery = recN;
        m.perfectParriedRecovery = Math.Max(recN, recP);
        return m;
    }

    /// <summary>V3 P4 cezalandirma hamlesi: yalniz oyuncu gorunur zorunlu kilitteyken (UtilityBrain.IsValid).</summary>
    private static AttackDefinition Punish(AttackDefinition m, float baseWeight)
    {
        m.tags |= AttackTag.Punish;
        m.baseWeight = baseWeight;
        return m;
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
    /// <summary>
    /// V3 P6 (tasarim 6.1): yatay kesik + geri kesik (ikili kombo), dikey kesik, saplama/kisa yaklasma, basit blok durusu,
    /// geri adim, yavas karsilik (yalniz gorunur kilitte). Kalabaligin temel askeri: kolay kesilir, savunmasi basit.
    /// </summary>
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
        ParryData(slash, 25f, 55f, 0.55f, 0.95f);
        ParryData(back, 25f, 55f, 0.6f, 1.0f);
        ParryData(lunge, 25f, 55f, 0.65f, 1.05f);
        // V3 P6 dikey kesik: bas hizasindan tek adimlik inis (normal guc, parry'lenir; kizil degil).
        AttackDefinition vertical = A("vertical_slash", MotionOverhead, ThreatWeight.Light, 0.46f, 0.16f, 0.65f, 0.45f, 0f, 2.1f, 2.6f, 1.15f, 2.1f, 50f);
        vertical.trackDegreesPerSecond = 180f;
        vertical.baseWeight = 0.9f;
        ParryData(vertical, 22f, 50f, 0.55f, 0.95f);
        // V3 P4 yavas karsilik (tasarim 4.2): bloktan sonra gorunur kilitteki oyuncuya.
        AttackDefinition slowPunish = Punish(A("slow_punish", MotionSlashLR, ThreatWeight.Light, 0.48f, 0.16f, 0.7f, 0.4f, 0f, 2.1f, 3f, 1.1f, 2.1f, 90f), 1.6f);
        slowPunish.lungeDistance = 0.5f;
        ParryData(slowPunish, 25f, 55f, 0.6f, 1.0f);
        // V3 P6 basit blok durusu (acikca isaretli gard: on yaydan gelen hafif/normal vurus bloklanir) ve geri adim.
        AttackDefinition guard = GuardStance("basic_guard", 0.12f, 1.1f, 0.25f, 2.6f, 4.5f, EnemyDefenseKind.Block, 0.45f);
        AttackDefinition step = Stance("backstep", 0.1f, 0.2f, 0.22f, 0f, 1.4f, 4f);
        step.tags |= AttackTag.AntiAggression;
        step.lungeDistance = 1.4f;
        step.lungeAngleDegrees = 180f;
        step.baseWeight = 0.4f;
        return new List<AttackDefinition> { slash, back, lunge, vertical, slowPunish, guard, step };
    }

    // ───────────────────────── Duelist ─────────────────────────
    /// <summary>
    /// V3 P6: kesik, saplama, uclu zincir (double -> double2 -> double3; ilk iki adim normal Parry'de surer, son adim keser),
    /// gecikmeli darbe, sahte hamle, karsilik, gard durusu; blok/Parry/Perfect Parry okumayla (profil).
    /// </summary>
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
        // V3 P6: sahte hamle devami adil tabanin ustune (0.28 -> 0.32; taslak bolum 1).
        AttackDefinition feintCut = A("feint_cut", MotionSlashRL, ThreatWeight.Light, 0.32f, 0.14f, 0.6f, 0.4f, 0f, 2.3f, 5f, 1f, 2.1f, 110f);
        feintCut.tags = AttackTag.FollowUp;
        feintCut.minIntelligence = EnemyIntelligence.Master;

        AttackDefinition dbl = A("double", MotionSlashRL, ThreatWeight.Light, 0.4f, 0.14f, 0.2f, 0.4f, 0f, 2.0f, 3.5f, 0.8f, 2.0f, 100f);
        dbl.followUpId = "double2";
        dbl.minIntelligence = EnemyIntelligence.Trained;
        dbl.lungeDistance = 0.3f;
        // V3 P6 uclu zincirin ikinci adimi: hazirlik 0.26 -> 0.32 (okunur), kisa toparlanma ve ucuncu adim.
        AttackDefinition dbl2 = A("double2", MotionSlashLR, ThreatWeight.Light, 0.32f, 0.14f, 0.22f, 0.4f, 0f, 2.2f, 3.5f, 0.9f, 2.0f, 100f);
        dbl2.tags = AttackTag.FollowUp;
        dbl2.followUpId = "double3";
        dbl2.minIntelligence = EnemyIntelligence.Trained;
        dbl2.lungeDistance = 0.3f;
        AttackDefinition dbl3 = A("double3", MotionSlashRL, ThreatWeight.Light, 0.42f, 0.14f, 0.75f, 0.4f, 0f, 2.4f, 3.5f, 1.05f, 2.1f, 100f);
        dbl3.tags = AttackTag.FollowUp;
        dbl3.minIntelligence = EnemyIntelligence.Trained;
        dbl3.lungeDistance = 0.5f;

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

        ParryData(slash, 20f, 45f, 0.45f, 0.85f);
        ParryData(thrust, 20f, 45f, 0.5f, 0.9f);
        ParryData(delayed, 22f, 50f, 0.5f, 0.9f);
        ParryData(feint, 20f, 45f, 0.45f, 0.85f);
        ParryData(feintCut, 22f, 50f, 0.5f, 0.9f);
        // Akiskan zincir: normal Parry yalniz o darbeyi engeller, sonraki adim gelir; Perfect keser. Son adim her Parry'de kesilir.
        ParryData(dbl, 18f, 45f, 0.35f, 0.85f).chainSurvivesParry = true;
        ParryData(dbl2, 18f, 45f, 0.35f, 0.85f).chainSurvivesParry = true;
        ParryData(dbl3, 25f, 55f, 0.6f, 1.0f);
        ParryData(counter, 20f, 45f, 0.45f, 0.85f);
        // V3 P4 teknik karsilik: Parry'lenen / bloklanan oyuncunun gorunur kilidine hizli saplama.
        AttackDefinition riposte = Punish(A("riposte", MotionThrust, ThreatWeight.Light, 0.3f, 0.12f, 0.55f, 0.35f, 0f, 2.3f, 2.2f, 1.15f, 2.2f, 40f), 2f);
        riposte.lungeDistance = 0.5f;
        riposte.minIntelligence = EnemyIntelligence.Trained;
        riposte.trackSeconds = 0.12f; riposte.trackDegreesPerSecond = 260f;
        ParryData(riposte, 18f, 45f, 0.35f, 0.85f);

        return new List<AttackDefinition> { slash, overhead, thrust, delayed, feint, feintCut, dbl, dbl2, dbl3, counter, guard, riposte };
    }

    // ───────────────────────── Warden ─────────────────────────
    /// <summary>
    /// V3 P6: kalkan itmesi, agir kesik, supurme, kalkan hucumu (parry'lenmez, gardlanmaz: kacinilir ya da carpisilir),
    /// kalkan duvari durusu; "punish" ezmesi ve kalkan darbesi yalniz oyuncu gorunur kilitteyken (onden spami cezalandirir).
    /// </summary>
    public static List<AttackDefinition> Warden()
    {
        AttackDefinition punish = Punish(A("punish", MotionSlam, ThreatWeight.Heavy, 0.6f, 0.16f, 0.9f, 0.5f, 0f, 1.6f, 2.4f, 1f, 1.6f, 120f), 2f);
        punish.parryable = false; punish.clashable = true; punish.clashPower = 1.8f;
        punish.playerStagger = 0.8f;
        punish.trackDegreesPerSecond = 120f;
        AttackDefinition shove = A("shove", MotionBash, ThreatWeight.Light, 0.35f, 0.12f, 0.5f, 0.4f, 0f, 1.4f, 3f, 0.5f, 1.3f, 70f);
        shove.clashable = false;
        shove.tags = AttackTag.AntiAggression;
        shove.playerStagger = 0.2f;
        shove.minIntelligence = EnemyIntelligence.Trained;
        shove.baseWeight = 0.8f;
        shove.guardDuringWindup = true; // kalkanla itis: kalkan hazirlikta kalkik (acikca isaretli)
        shove.lungeDistance = 0.3f;
        ParryData(shove, 15f, 35f, 0.45f, 0.85f);
        // V3 P4 kalkan darbesi (tasarim 4.2 Warden kalkan itmesi): blok geri tepmesindeki oyuncuya.
        AttackDefinition bash = Punish(A("shield_bash", MotionBash, ThreatWeight.Light, 0.38f, 0.12f, 0.5f, 0.4f, 0f, 1.5f, 1.8f, 0.5f, 1.3f, 80f), 2.2f);
        bash.clashable = false;
        bash.guardDuringWindup = true;
        bash.playerStagger = 0.25f;
        bash.lungeDistance = 0.4f;
        ParryData(bash, 15f, 40f, 0.45f, 0.9f);
        // V3 P6 agir kesik ve supurme (agir ama parry'lenir; belirgin hazirlik).
        AttackDefinition heavy = A("heavy_slash", MotionSlashRL, ThreatWeight.Heavy, 0.62f, 0.18f, 0.85f, 0.45f, 0f, 2.0f, 3.2f, 1.3f, 2.0f, 110f);
        heavy.parryable = true; heavy.clashPower = 1.5f;
        heavy.lungeDistance = 0.3f;
        heavy.trackDegreesPerSecond = 150f;
        heavy.baseWeight = 0.9f;
        ParryData(heavy, 20f, 50f, 0.6f, 1.05f);
        AttackDefinition sweep = A("sweep", MotionSlashLR, ThreatWeight.Heavy, 0.68f, 0.2f, 0.9f, 0.45f, 0f, 2.2f, 4f, 1.2f, 2.2f, 160f);
        sweep.parryable = true; sweep.clashPower = 1.5f;
        sweep.tags = AttackTag.AntiRepeat;
        sweep.trackDegreesPerSecond = 120f;
        sweep.baseWeight = 0.7f;
        ParryData(sweep, 22f, 55f, 0.65f, 1.1f);
        // V3 P6 kalkan hucumu: uzun erisim yalniz bu uyarili atilmada; govde carpmasi (gardlanmaz, Kanli Kabul edilmez).
        AttackDefinition charge = A("shield_charge", MotionBash, ThreatWeight.Heavy, 0.65f, 0.24f, 0.95f, 0.5f, 2f, 4.6f, 6f, 1.2f, 1.5f, 70f);
        charge.parryable = false; charge.clashable = true; charge.clashPower = 1.8f;
        charge.notGuardable = true; charge.notBloodAcceptable = true;
        charge.lungeDistance = 3f;
        charge.playerStagger = 0.4f;
        charge.tags = AttackTag.AntiRetreat | AttackTag.AntiDash;
        charge.trackDegreesPerSecond = 120f;
        charge.minIntelligence = EnemyIntelligence.Trained;
        charge.baseWeight = 0.6f;
        AttackDefinition wall = GuardStance("shield_wall", 0.15f, 1.8f, 0.3f, 3f, 6f, EnemyDefenseKind.Block, 0.5f);
        return new List<AttackDefinition> { punish, shove, bash, heavy, sweep, charge, wall };
    }

    // ───────────────────────── Assassin ─────────────────────────
    /// <summary>
    /// V3 P6: gizli atilma (once govde atilir, sonra bicak: atilma oncusu), yan/arka acidan saplama, ikili kesik, gorunur
    /// siyrilma (ritim okumasiyla), hizli cezalandirma (yalniz gorunur kilitte). Uzun atilmalar okunur hazirlik ister.
    /// </summary>
    public static List<AttackDefinition> Assassin()
    {
        AttackDefinition stab = A("stab", MotionThrust, ThreatWeight.Light, 0.32f, 0.1f, 0.35f, 0.5f, 0.6f, 3.5f, 2.5f, 1f, 1.4f, 140f);
        stab.lungeDistance = 2.2f; stab.lungeLeadSeconds = 0.12f; // eski sira: 0.12 sn atil, sonra vur
        stab.trackSeconds = 0.15f; stab.trackDegreesPerSecond = 300f;
        AttackDefinition flank = A("flank_stab", MotionThrust, ThreatWeight.Light, 0.38f, 0.1f, 0.4f, 0.5f, 1.5f, 3.8f, 3.5f, 1.1f, 1.4f, 120f);
        flank.tags = AttackTag.AntiRepeat | AttackTag.AntiDash;
        flank.lungeDistance = 2.6f; flank.lungeLeadSeconds = 0.13f;
        flank.trackSeconds = 0.12f; flank.trackDegreesPerSecond = 260f;
        flank.minIntelligence = EnemyIntelligence.Veteran;
        flank.baseWeight = 0.8f;
        ParryData(stab, 30f, 65f, 0.6f, 1.1f);
        ParryData(flank, 30f, 65f, 0.6f, 1.1f);
        // V3 P6 ikili kesik: yakin mesafede iki hancer; ilk adim normal Parry'de surer, Perfect keser.
        AttackDefinition twin = A("twin_slash_1", MotionSlashRL, ThreatWeight.Light, 0.32f, 0.1f, 0.18f, 0.45f, 0f, 1.6f, 3.2f, 0.8f, 1.5f, 120f);
        twin.followUpId = "twin_slash_2";
        twin.lungeDistance = 0.4f;
        twin.minIntelligence = EnemyIntelligence.Trained;
        twin.baseWeight = 0.9f;
        ParryData(twin, 22f, 55f, 0.45f, 0.95f).chainSurvivesParry = true;
        AttackDefinition twin2 = A("twin_slash_2", MotionSlashLR, ThreatWeight.Light, 0.3f, 0.1f, 0.55f, 0.45f, 0f, 2.2f, 3.2f, 0.9f, 1.5f, 120f);
        twin2.tags = AttackTag.FollowUp;
        twin2.lungeDistance = 0.5f;
        twin2.minIntelligence = EnemyIntelligence.Trained;
        ParryData(twin2, 28f, 65f, 0.55f, 1.0f);
        // V3 P4 hizli cezalandirma (tasarim 4.2): uzun kilidi avlar.
        AttackDefinition exec = Punish(A("execution_cut", MotionThrust, ThreatWeight.Light, 0.3f, 0.1f, 0.5f, 0.5f, 0f, 3.0f, 3f, 1.2f, 1.4f, 120f), 2.4f);
        exec.lungeDistance = 1.4f; exec.lungeLeadSeconds = 0.08f;
        exec.trackSeconds = 0.12f; exec.trackDegreesPerSecond = 300f;
        ParryData(exec, 25f, 60f, 0.55f, 1.0f);
        // V3 P4 gorunur siyrilma (ritim okumasiyla, zar yok): saldiri hattindan yana kayar.
        AttackDefinition slip = Stance("smoke_sidestep", 0.08f, 0.22f, 0.18f, 0f, 4f, 2f);
        slip.tags |= AttackTag.Reactive;
        slip.defenseKind = (int)EnemyDefenseKind.Slip;
        slip.lungeDistance = 2.4f;
        return new List<AttackDefinition> { stab, flank, twin, twin2, exec, slip };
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
    /// <summary>
    /// Hat 3D denge (vahsi-dev.md bolum 4): taban 16 -> 18 ve carpanlar sikistirildi; zincir yukselir (x1 / x1,1 / x1,3 =
    /// 18 / 19,8 / 23,4), hucum x1, supurme x1,2, sicrama ve cezalandirma x1,3, zirhli karsilik x1,1: hepsi agir bantta
    /// (18-25). Zincir toplami 57,6 -> 61,2. Ofke zinciri (elit) ayni oranla x1,05 / x1,15 / x1,4. Sureler degismedi.
    /// V3 P6: agir kesik zinciri (ilk iki adim normal Parry'de surer, son adim parry'lenmez), hucum, genis supurme, sicrayip
    /// ezme (alan: inis dairesi; yalniz kacinilir), zirhli karsilik (okumayla), agir cezalandirma. Butun hamleler zirhli.
    /// </summary>
    public static List<AttackDefinition> Berserker()
    {
        AttackDefinition c1 = A("chain1", MotionSlashRL, ThreatWeight.Heavy, 0.5f, 0.16f, 0.12f, 0.4f, 0f, 2.3f, 5f, 1f, 2.2f, 100f);
        c1.parryable = true; c1.clashPower = 1.5f;
        c1.followUpId = "chain2"; c1.superArmor = true; c1.lungeDistance = 0.5f;
        // V3 P6: agir zincirin ikinci ve son adimi okunur hazirlik (0.3 -> 0.5, 0.45 -> 0.58; taslak bolum 1).
        AttackDefinition c2 = A("chain2", MotionSlashLR, ThreatWeight.Heavy, 0.5f, 0.16f, 0.12f, 0.4f, 0f, 2.6f, 5f, 1.1f, 2.2f, 100f);
        c2.parryable = true; c2.clashPower = 1.5f;
        c2.tags = AttackTag.FollowUp; c2.followUpId = "chain3"; c2.superArmor = true; c2.lungeDistance = 0.6f;
        AttackDefinition c3 = A("chain3", MotionOverhead, ThreatWeight.Heavy, 0.58f, 0.18f, 1.4f, 0.45f, 0f, 2.8f, 5f, 1.3f, 2.3f, 80f);
        c3.tags = AttackTag.FollowUp; c3.superArmor = true; c3.lungeDistance = 0.8f;
        c3.parryable = false; c3.clashable = true; c3.clashPower = 1.7f;
        AttackDefinition charge = A("charge", MotionLunge, ThreatWeight.Heavy, 0.55f, 0.2f, 0.8f, 0.5f, 2.5f, 6f, 4f, 1f, 1.4f, 50f);
        charge.parryable = true; charge.clashPower = 1.6f;
        charge.tags = AttackTag.AntiRetreat | AttackTag.AntiDash;
        charge.lungeDistance = 3f; charge.superArmor = true;
        charge.trackDegreesPerSecond = 140f;
        charge.baseWeight = 0.7f;
        // V3 P4: zincir normal Parry'de kesilmez (gard baskisi + zayiflar), Perfect keser (tasarim 6.1).
        ParryData(c1, 15f, 45f, 0.25f, 0.9f).chainSurvivesParry = true;
        ParryData(c2, 18f, 50f, 0.25f, 0.95f).chainSurvivesParry = true;
        ParryData(charge, 25f, 55f, 0.65f, 1.1f);
        // V3 P6 genis supurme: govdeyi geri bukup 180 derece agir yatay supurme (parry'lenir).
        AttackDefinition sweep = A("wide_sweep", MotionSlashLR, ThreatWeight.Heavy, 0.62f, 0.2f, 0.85f, 0.45f, 0f, 2.5f, 4f, 1.2f, 2.5f, 180f);
        sweep.parryable = true; sweep.clashPower = 1.6f; sweep.superArmor = true;
        sweep.lungeDistance = 0.4f;
        sweep.tags = AttackTag.AntiRepeat;
        sweep.trackDegreesPerSecond = 130f;
        sweep.baseWeight = 0.8f;
        ParryData(sweep, 20f, 50f, 0.6f, 1.05f);
        // V3 P6 sicrayip ezme: inis noktasi uyari aninda kilitlenir (EnemyBerserker), govde havada tasinir (atilma oncusu),
        // inis dairesi alan darbesi: parry/carpisma/gard/Kanli Kabul yok, yalniz kacinilir.
        AttackDefinition leap = A("leap_slam", MotionSlam, ThreatWeight.Area, 0.75f, 0.16f, 1.05f, 0.45f, 2.5f, 4.5f, 7f, 1.3f, 1.6f, 360f);
        leap.parryable = false; leap.clashable = false; leap.dodgeable = true; leap.superArmor = true;
        leap.lungeDistance = 3.5f; leap.lungeLeadSeconds = 0.3f;
        leap.trackSeconds = 0f; leap.trackDegreesPerSecond = 0f;
        leap.tags = AttackTag.AntiRetreat;
        leap.minIntelligence = EnemyIntelligence.Trained;
        leap.baseWeight = 0.6f;
        // V3 P4 agir cezalandirma: gorunur kilitteki oyuncuya parry'lenmez agir darbe (carpisilir).
        AttackDefinition crush = Punish(A("crushing_punish", MotionOverhead, ThreatWeight.Heavy, 0.52f, 0.18f, 0.85f, 0.45f, 0f, 2.4f, 4f, 1.3f, 2.2f, 90f), 1.8f);
        crush.parryable = false; crush.clashable = true; crush.clashPower = 1.7f; crush.superArmor = true;
        crush.lungeDistance = 0.8f;
        // V3 P4 zirhli karsilik (ritim okumasiyla): hazirlik boyunca zirhli, darbeyi alip ters kesik indirir.
        AttackDefinition armored = A("armored_counter", MotionSlashLR, ThreatWeight.Heavy, 0.52f, 0.18f, 0.8f, 0.45f, 0f, 2.6f, 3.5f, 1.1f, 2.1f, 110f);
        armored.parryable = true; armored.clashable = true; armored.clashPower = 1.6f;
        armored.tags = AttackTag.Reactive | AttackTag.AntiAggression;
        armored.defenseKind = (int)EnemyDefenseKind.ArmoredCounter;
        armored.armorDuringWindup = true; armored.superArmor = true;
        armored.lungeDistance = 0.6f;
        ParryData(armored, 20f, 50f, 0.55f, 1.0f);
        // V3 P10 inceleme (#11): zirhli durus, zirhli karsiligin saldiri olmayan yedegi. Karsilik direktor/adalet kirasini
        // alamazsa (kalabalik oda) Berserker darbeyi zirhla karsilar (hasar azalir, kisa sendelemeye dayanir) ama vurmaz:
        // butce dolu diye duzensiz spam savunmasiz kalmaz, tehdit butcesi de tukenmez. Puanlamayla secilmez (Reactive).
        AttackDefinition brace = Stance("armored_brace", 0.10f, 0.55f, 0.25f, 0f, 3.5f, 2.5f);
        brace.tags |= AttackTag.Reactive;
        brace.defenseKind = (int)EnemyDefenseKind.ArmoredCounter;
        brace.armorDuringWindup = true; brace.superArmor = true;
        return new List<AttackDefinition> { c1, c2, c3, charge, sweep, leap, crush, armored, brace };
    }

    // ───────────────────────── V3 P6: elit repertuvari (tasarim 6.3) ─────────────────────────

    /// <summary>
    /// Elit kimligi hamle verisi olarak (yalniz can/hasar artisi degil): Melee disiplinli blok + bloktan karsilik + agir
    /// bitiris; Duelist Parry durusu + Parry zinciri (karsilik ikilisi); Warden kalkan darbesi + agir yarma; Assassin
    /// aldatmaca + atilma zinciri; Berserker momentum ofkesi zinciri. Profil mekanigi ne olursa olsun elit dogan her
    /// dusmana arketipine gore eklenir (profili olmayan dogusa arketip varsayilani). Liste yerinde degisir; elit olmayan
    /// liste etkilenmez (kopyalar uzerinde calisilir).
    /// </summary>
    public static void ApplyElite(EnemyArchetype a, List<AttackDefinition> moves)
    {
        if (moves == null) return;
        switch (a)
        {
            case EnemyArchetype.Melee:
            {
                // Disiplinli blok basit blok durusunun yerine gecer: daha uzun, daha erken, bloktan karsilik.
                moves.RemoveAll(m => m != null && m.id == "basic_guard");
                moves.Add(GuardStance("disciplined_guard", 0.1f, 1.5f, 0.2f, 2.8f, 4f, EnemyDefenseKind.Block, 0.8f));
                AttackDefinition counter = Punish(A("guard_counter", MotionThrust, ThreatWeight.Light, 0.38f, 0.14f, 0.6f, 0.4f, 0f, 2.1f, 2.5f, 1.1f, 2.1f, 50f), 2.4f);
                counter.lungeDistance = 0.6f;
                counter.followUpId = "disciplined_overhead";
                ParryData(counter, 20f, 45f, 0.55f, 0.9f);
                AttackDefinition finish = A("disciplined_overhead", MotionOverhead, ThreatWeight.Heavy, 0.56f, 0.18f, 0.85f, 0.45f, 0f, 2.4f, 3f, 1.5f, 2.2f, 70f);
                finish.tags = AttackTag.FollowUp;
                finish.parryable = true; finish.clashPower = 1.5f;
                finish.lungeDistance = 0.4f;
                finish.minIntelligence = EnemyIntelligence.Trained;
                ParryData(finish, 20f, 50f, 0.6f, 1.05f);
                AttackDefinition back = Find(moves, "slash_back");
                if (back != null) back.followUpId = "disciplined_overhead"; // elit ikili kombo agir bitirisle uclu olur
                moves.Add(counter);
                moves.Add(finish);
                break;
            }
            case EnemyArchetype.Duelist:
            {
                AttackDefinition stance = GuardStance("parry_stance", 0.08f, 0.85f, 0.22f, 2.8f, 4.5f, EnemyDefenseKind.Parry, 0.9f);
                stance.minIntelligence = EnemyIntelligence.Veteran;
                AttackDefinition r1 = Punish(A("parry_riposte_1", MotionSlashRL, ThreatWeight.Light, 0.3f, 0.12f, 0.18f, 0.4f, 0f, 2.3f, 3f, 1f, 2.1f, 100f), 2.8f);
                r1.lungeDistance = 0.6f;
                r1.followUpId = "parry_riposte_2";
                r1.minIntelligence = EnemyIntelligence.Trained;
                ParryData(r1, 18f, 45f, 0.35f, 0.85f).chainSurvivesParry = true;
                AttackDefinition r2 = A("parry_riposte_2", MotionThrust, ThreatWeight.Light, 0.34f, 0.14f, 0.65f, 0.4f, 0f, 2.6f, 3f, 1.15f, 2.3f, 40f);
                r2.tags = AttackTag.FollowUp;
                r2.lungeDistance = 0.8f;
                r2.minIntelligence = EnemyIntelligence.Trained;
                ParryData(r2, 24f, 55f, 0.55f, 0.95f);
                moves.Add(stance);
                moves.Add(r1);
                moves.Add(r2);
                break;
            }
            case EnemyArchetype.Warden:
            {
                AttackDefinition bash = Punish(A("bulwark_bash", MotionBash, ThreatWeight.Light, 0.42f, 0.14f, 0.22f, 0.4f, 0f, 1.6f, 3.5f, 0.8f, 1.5f, 80f), 2.6f);
                bash.clashable = false;
                bash.guardDuringWindup = true;
                bash.playerStagger = 0.25f;
                bash.lungeDistance = 0.5f;
                bash.followUpId = "bulwark_cleave";
                ParryData(bash, 18f, 45f, 0.45f, 0.9f).chainSurvivesParry = true;
                AttackDefinition cleave = A("bulwark_cleave", MotionSlashLR, ThreatWeight.Heavy, 0.58f, 0.18f, 0.95f, 0.45f, 0f, 2.4f, 3.5f, 1.5f, 2.2f, 160f);
                cleave.tags = AttackTag.FollowUp;
                cleave.parryable = false; cleave.clashable = true; cleave.clashPower = 1.7f;
                cleave.lungeDistance = 0.4f;
                moves.Add(bash);
                moves.Add(cleave);
                break;
            }
            case EnemyArchetype.Assassin:
            {
                // Aldatmaca: hazirligin %35'inde iptal edip atilma zincirine doner (taahhutten once; hasarsiz).
                AttackDefinition feint = A("phantom_feint", MotionThrust, ThreatWeight.Light, 0.45f, 0.1f, 0.2f, 0.5f, 0.6f, 3.2f, 4.5f, 1f, 1.4f, 120f);
                feint.tags = AttackTag.Feint | AttackTag.AntiParry;
                feint.feintAt01 = 0.35f;
                feint.followUpId = "dash_chain_1";
                feint.lungeDistance = 0.6f;
                feint.minIntelligence = EnemyIntelligence.Veteran;
                ParryData(feint, 25f, 60f, 0.5f, 1.0f);
                AttackDefinition d1 = A("dash_chain_1", MotionThrust, ThreatWeight.Light, 0.36f, 0.12f, 0.18f, 0.5f, 0f, 4.5f, 4.5f, 1f, 1.4f, 120f);
                d1.tags = AttackTag.FollowUp;
                d1.followUpId = "dash_chain_2";
                d1.lungeDistance = 2.5f; d1.lungeLeadSeconds = 0.12f;
                d1.trackSeconds = 0.15f; d1.trackDegreesPerSecond = 300f;
                d1.minIntelligence = EnemyIntelligence.Veteran;
                ParryData(d1, 25f, 60f, 0.45f, 1.0f).chainSurvivesParry = true;
                AttackDefinition d2 = A("dash_chain_2", MotionThrust, ThreatWeight.Light, 0.34f, 0.12f, 0.65f, 0.5f, 0f, 4.5f, 4.5f, 1.1f, 1.5f, 120f);
                d2.tags = AttackTag.FollowUp;
                d2.lungeDistance = 2.2f; d2.lungeLeadSeconds = 0.12f;
                d2.trackSeconds = 0.15f; d2.trackDegreesPerSecond = 300f;
                d2.minIntelligence = EnemyIntelligence.Veteran;
                ParryData(d2, 30f, 65f, 0.6f, 1.1f);
                moves.Add(feint);
                moves.Add(d1);
                moves.Add(d2);
                break;
            }
            case EnemyArchetype.Berserker:
            {
                // Momentum ofkesi: yalniz ofke etkinken (MomentumRage). Ilk yarma Perfect Parry'de bile gard hasarini alip
                // surer (gard/denge kirilirsa kesilir), ikincisi normal Parry'ye dayanir, doruk parry'lenmez.
                AttackDefinition r1 = A("rage_cleave_1", MotionSlashRL, ThreatWeight.Heavy, 0.54f, 0.18f, 0.15f, 0.45f, 0f, 2.5f, 6f, 1.05f, 2.3f, 110f);
                r1.parryable = true; r1.clashPower = 1.7f; r1.superArmor = true;
                r1.requiresRage = true;
                r1.followUpId = "rage_cleave_2";
                r1.lungeDistance = 0.7f;
                r1.minIntelligence = EnemyIntelligence.Trained;
                r1.baseWeight = 3f;
                ParryData(r1, 20f, 55f, 0.25f, 0.45f);
                r1.chainSurvivesParry = true; r1.chainSurvivesPerfect = true;
                AttackDefinition r2 = A("rage_cleave_2", MotionSlashLR, ThreatWeight.Heavy, 0.52f, 0.18f, 0.18f, 0.45f, 0f, 2.8f, 6f, 1.15f, 2.4f, 110f);
                r2.tags = AttackTag.FollowUp;
                r2.parryable = true; r2.clashPower = 1.7f; r2.superArmor = true;
                r2.followUpId = "rage_finisher";
                r2.lungeDistance = 0.8f;
                r2.minIntelligence = EnemyIntelligence.Trained;
                ParryData(r2, 22f, 60f, 0.3f, 1.0f).chainSurvivesParry = true;
                AttackDefinition fin = A("rage_finisher", MotionOverhead, ThreatWeight.Heavy, 0.64f, 0.2f, 1.25f, 0.45f, 0f, 3f, 6f, 1.4f, 2.6f, 140f);
                fin.tags = AttackTag.FollowUp;
                fin.parryable = false; fin.clashable = true; fin.clashPower = 1.9f; fin.superArmor = true;
                fin.lungeDistance = 1f;
                fin.minIntelligence = EnemyIntelligence.Trained;
                moves.Add(r1);
                moves.Add(r2);
                moves.Add(fin);
                break;
            }
        }
    }

    private static AttackDefinition Find(List<AttackDefinition> moves, string id)
    {
        for (int i = 0; i < moves.Count; i++) if (moves[i] != null && moves[i].id == id) return moves[i];
        return null;
    }

    /// <summary>
    /// V3 P6 acikca isaretli savunma durusu: saldiri degil (maliyet 0), hazirlikta gard kalkar, etkin evresinde (durus) on
    /// yaydan gelen hafif/normal vurus verilen savunmayla karsilanir. Puani baskiyla artar (AntiAggression).
    /// </summary>
    private static AttackDefinition GuardStance(string id, float windup, float hold, float recovery, float maxRange, float cooldown,
        EnemyDefenseKind defense, float baseWeight)
    {
        AttackDefinition s = Stance(id, windup, hold, recovery, 0f, maxRange, cooldown);
        s.tags |= AttackTag.AntiAggression;
        s.guardDuringWindup = true;
        s.stanceDefense = (int)defense;
        s.baseWeight = baseWeight;
        return s;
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
        /// <summary>V3 P8 dallanan zincir tablosu (kombo / zincir); null ya da bos = BossChainRules kod varsayilani.</summary>
        public BossChainBranch[] branches;
    }

    /// <summary>V3 P8: dallanan zincir ailesi (kombo / zincir); dallanmayan tur icin null.</summary>
    public static string BossChainFamily(BossMoveType t)
    {
        switch (t)
        {
            case BossMoveType.MeleeCombo: return "combo";
            case BossMoveType.ChainStrike: return "chain";
            default: return null;
        }
    }

    /// <summary>V3 P8: girdinin dal tablosu (profil verisi, yoksa kod varsayilani).</summary>
    public static BossChainBranch[] BossBranchTable(BossMoveSpec s)
    {
        return s.branches != null && s.branches.Length > 0 ? s.branches : BossChainRules.DefaultTable();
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
            case BossMoveType.AnvilVolley: return "anvil";
            default: return "boss";
        }
    }

    public const int BossMoveTypeCount = 14;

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
        // V3 P8 (tasarim 5/6.1, AttackDefinition.ValidateRepertoire): uzun atilma yalniz okunur hazirlikla; hizli boss adimi
        // uzun atilmaz (erisim kisalir, uyari kisalmaz).
        if (windup + 1e-4f < AttackDefinition.LongLungeMinWindup && lunge >= AttackDefinition.LongLungeDistance)
            lunge = AttackDefinition.LongLungeDistance - 0.1f;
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
        return BossMoves(specs, t, includeSidestep, false);
    }

    /// <summary>
    /// V3 P8: v3Core ile her bossa ortak V3 hamleleri eklenir: gorunur kilitteki oyuncuya karsilik (boss_riposte, yalniz
    /// Punish gecerliyken) ve konumlanma geri adimi (boss_backstep; baski ve geride kalan momentum puanini artirir).
    /// </summary>
    public static List<AttackDefinition> BossMoves(IList<BossMoveSpec> specs, BossTuning t, bool includeSidestep, bool v3Core)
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
            // V3 P8: Insan golgesinin Adim'i gorunur siyrilmadir (ritim okumasiyla, zar ve dokunulmazlik yok; tasarim 6.4
            // "rastgele dokunulmazlik yok"). Saldiri hattindan yana kayar; hasar kacinmasi yalniz konumla.
            AttackDefinition side = Stance("sidestep", 0.06f, 0.2f, 0.12f, 0f, 3f, 2.2f);
            side.tags |= AttackTag.Reactive;
            side.defenseKind = (int)EnemyDefenseKind.Slip;
            side.lungeDistance = t.moveSpeed * 4f * 0.2f;
            list.Add(side);
        }
        if (v3Core) AddBossCore(list, t);
        return list;
    }

    /// <summary>V3 P8 ortak boss hamleleri (karsilik ve konumlanma; tasarim 6.4 repertuvar ornegi).</summary>
    private static void AddBossCore(List<AttackDefinition> list, BossTuning t)
    {
        // Karsilik: yalniz oyuncu gorunur zorunlu kilitteyken (bossun blogu/Parry'si, kirik gard). Tam adil uyari; Perfect
        // Parry'nin uzun kilidinde savunulamayabilir: bu, gosterilen durusa vurmanin okunur bedelidir (tasarim 4.2).
        AttackDefinition riposte = Punish(BossAttack("boss_riposte", MotionThrust, ThreatWeight.Light, 0.32f, 0.16f, 0.45f, 1.2f, 110f,
            t.moveSpeed * 6f * 0.2f * 0.6f, 0.15f, 260f), 2.6f);
        riposte.minRange = 0f; riposte.maxRange = 2.6f; riposte.cooldown = 2.2f;
        riposte.damageMultiplier = 1.1f;
        ParryData(riposte, 20f, 50f, 0.45f, 0.8f);
        // Geri adim: saldiri degil (maliyet 0), nisana gore 180 derece atilma. Yuksek baski ve geride kalan momentum one cikarir.
        AttackDefinition back = Stance("boss_backstep", 0.12f, 0.24f, 0.2f, 0f, 2.4f, 5.5f);
        back.tags |= AttackTag.AntiAggression;
        back.lungeAngleDegrees = 180f;
        back.lungeDistance = 2.2f;
        back.baseWeight = 0.6f;
        list.Add(riposte); list.Add(back);
    }

    /// <summary>
    /// V3 P8 boss adiminin Parry verisi (tasarim 4.1): normal Parry gard baskisi, Perfect yuksek gard hasari. Akiskan boss
    /// zinciri normal Parry'ye dayanir (yalniz o darbe engellenir); ozel (agir isaretli) zincirin bas hamlesi Perfect'e de
    /// dayanir (gard/denge kirilmasi ve ezici Clash yine keser). Kesilebilir adimlar Perfect'le durur.
    /// </summary>
    private static AttackDefinition BossParry(AttackDefinition m, bool survivesParry, bool survivesPerfect = false)
    {
        ParryData(m, 20f, 50f, 0.45f, 0.75f);
        m.chainSurvivesParry = survivesParry || survivesPerfect;
        m.chainSurvivesPerfect = survivesPerfect;
        return m;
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
                lead = BossParry(BossAttack("combo" + sfx, MotionSlashRL, ThreatWeight.Light, t.meleeWindup, 0.2f, 0.3f, 1.2f, 50f, lungeShort, 0.2f, 180f), true);
                AttackDefinition c2 = BossParry(Step(BossAttack("combo_2" + sfx, MotionSlashLR, ThreatWeight.Light, t.meleeWindup, 0.2f, 0.3f, 1.2f, 50f, lungeShort, 0.2f, 180f)), true);
                AttackDefinition last = Step(BossAttack("combo_last" + sfx, MotionOverhead, ThreatWeight.Heavy, t.meleeWindup, 0.2f, 0.3f, 1.2f, 50f, lungeShort, 0.2f, 160f));
                last.parryable = false; last.clashable = true;
                list.Add(lead); list.Add(c2); list.Add(last);
                AddBranchSteps(list, "combo", t.meleeWindup, lungeShort, sfx);
                break;
            }
            case BossMoveType.SprintDash:
                lead = BossParry(BossAttack("dash" + sfx, MotionLunge, ThreatWeight.Light, 0.6f, 0.3f, 0.3f, 1.2f, 30f, t.dashSpeed * 0.3f, 0.2f, 120f), true);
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
                // V3 P8: acikca isaretli blok durusu (P6 durus kurali): durus GORUNDUKTEN sonra taahhut edilen hafif/normal vurus
                // bloklanir ve oyuncu geri teper; agir darbe deler.
                lead.stanceDefense = (int)EnemyDefenseKind.Block;
                AttackDefinition counter = BossParry(Step(BossAttack("guard_counter" + sfx, MotionThrust, ThreatWeight.Light, 0.25f, 0.2f, 0.4f, 1.2f, 45f, lungeShort, 0.12f, 240f)), false);
                counter.tags |= AttackTag.AntiAggression;
                list.Add(lead); list.Add(counter);
                break;
            }
            case BossMoveType.DelayedStrike:
            {
                // V3 P8: sahte ilk uyarinin erisimi gercek kilic erisimini asmaz (darbe gercek adimda).
                lead = BossAttack("delayed" + sfx, MotionOverhead, ThreatWeight.Light, Math.Max(0.22f, s.windup * 0.6f), 0.2f, 0.2f,
                    Math.Min(t.meleeRange + 1.2f, AttackDefinition.MaxStrikeReachWithoutLunge), 45f, 0f, 0.3f, 200f);
                lead.tags = AttackTag.Feint | AttackTag.AntiParry;
                lead.commitAt01 = 0.97f;
                lead.feintAt01 = 0.92f; // uyari sonuna kadar surer, vurmaz (erken parry/dash bosa gider)
                AttackDefinition strike = BossParry(Step(BossAttack("delayed_strike" + sfx, MotionOverhead, s.heavy ? ThreatWeight.Heavy : ThreatWeight.Light,
                    Math.Max(s.heavy ? 0.35f : 0.22f, s.windup * 0.4f), 0.2f, 0.4f, 1.2f, 45f, lungeShort, 0.1f, 200f)), false);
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
                // V3 P8: akiskan boss zinciri normal Parry'ye dayanir (Perfect keser). Agir isaretli (ozel) zincirin bas hamlesi
                // Perfect'e de dayanir; ara adimlari zincirin zayif halkasidir: her Parry keser (tasarim 4.1 "belirli kesilebilir
                // adimlar"; oyuncu bas hamleyi degil ikinci vurusu Parry'leyerek ozel zinciri durdurmayi ogrenir).
                lead = BossParry(BossAttack(root + sfx, MotionSlashRL, ThreatWeight.Light, w, 0.16f, 0.08f, 1.2f, 45f, lungeChain, 0.12f, 220f), true, s.heavy);
                lead.tags = s.type == BossMoveType.ChainStrike ? AttackTag.AntiRepeat : AttackTag.AntiRepeat | AttackTag.AntiParry;
                AttackDefinition next = BossParry(Step(BossAttack(root + "_next" + sfx, MotionSlashLR, ThreatWeight.Light, w, 0.16f, 0.08f, 1.2f, 45f, lungeChain, 0.12f, 220f)), !s.heavy);
                AttackDefinition last = BossParry(Step(BossAttack(root + "_last" + sfx, MotionSlashRL, ThreatWeight.Light, w, 0.16f, 0.3f, 1.2f, 45f, lungeChain, 0.12f, 220f)), false);
                AttackDefinition lastHeavy = Step(BossAttack(root + "_last_heavy" + sfx, MotionOverhead, ThreatWeight.Heavy, Math.Max(0.35f, w), 0.16f, 0.4f, 1.2f, 50f, lungeChain, 0.12f, 200f));
                lastHeavy.parryable = false; lastHeavy.clashable = true;
                list.Add(lead); list.Add(next); list.Add(last); list.Add(lastHeavy);
                if (s.type == BossMoveType.ChainStrike) AddBranchSteps(list, "chain", w, lungeChain, sfx);
                if (s.type == BossMoveType.EchoCombo)
                {
                    AttackDefinition dash = Stance("echo_dash" + sfx, 0.05f, 0.15f, 0.05f, 0f, 99f, 0f);
                    dash.tags |= AttackTag.FollowUp;
                    dash.lungeDistance = t.moveSpeed * 5f * 0.15f;
                    list.Add(dash);
                }
                break;
            }
            case BossMoveType.AnvilVolley:
            {
                // Ors Parcasi (yazi-masasi-2 3.1): bas hamle cekicin kalkisi (saldiri degil, kalp tum isiklariyla yanar); darbeler
                // kilic zinciri adimlaridir, sayilari ve araliklari oyuncunun isabetlerinden (EnemyBoss.Anvil, AnvilTally). Her
                // darbe Parry'lenebilir ve zinciri ne Parry ne Perfect keser (sendeleme zincir sonunda, AnvilTally.StaggersAfter).
                // Agir isabetin karsiligi yavas ve sert ama yine Parry'lenebilir (hafif agirlik; uyari tabani agir taban). Faz 2
                // fazlaligi kizildir: Parry'lenemez, carpisilmaz, kacilir. Adim kuyrugu (etkin + toparlanma) 0,24 sn =
                // AnvilTally.Timing.stepTail.
                lead = Stance("anvil" + sfx, Math.Max(0.22f, s.windup), 0.1f, 0.12f, 0f, 99f, 0f);
                lead.tags |= AttackTag.AntiAggression;
                AttackDefinition blow = BossParry(Step(BossAttack("anvil_next" + sfx, MotionOverhead, ThreatWeight.Light, 0.4f, 0.14f, 0.1f, 1.3f, 60f, lungeChain, 0.12f, 220f)), true, true);
                AttackDefinition slow = BossParry(Step(BossAttack("anvil_heavy" + sfx, MotionOverhead, ThreatWeight.Light, 0.75f, 0.14f, 0.1f, 1.4f, 70f, lungeChain, 0.15f, 200f)), true, true);
                slow.damageMultiplier = 1.5f;
                slow.clashPower = 1.6f;
                AttackDefinition crimson = Step(BossAttack("anvil_crimson" + sfx, MotionOverhead, ThreatWeight.Heavy, 0.6f, 0.14f, 0.1f, 1.4f, 70f, lungeChain, 0.15f, 200f));
                crimson.parryable = false; crimson.clashable = false; crimson.dodgeable = true;
                crimson.damageMultiplier = 1.3f;
                list.Add(lead); list.Add(blow); list.Add(slow); list.Add(crimson);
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
                lead = BossParry(BossAttack("shadow_dash" + sfx, MotionLunge, ThreatWeight.Light, s.windup, 0.28f, 0.4f, 0.9f, 20f, 6f, 0.15f, 200f), true);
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
    /// V3 P8 dal adimlari (BossChainRules jetonlari "lunge" / "delay"): mesafe kapatan atilma (uzun atilma okunur hazirlikla)
    /// ve ritmi kiran gecikmeli adim (uyari olagan adimdan uzun; ritmiyle Parry'leyeni bosa dusurur). Ikisi de zincir adimi
    /// (FollowUp), normal Parry'ye dayanir, kendi uyarisi ve tehdit kimligiyle.
    /// </summary>
    private static void AddBranchSteps(List<AttackDefinition> list, string family, float windup, float lunge, string sfx)
    {
        AttackDefinition chase = BossParry(Step(BossAttack(family + "_lunge" + sfx, MotionLunge, ThreatWeight.Light,
            Math.Max(0.36f, windup + 0.08f), 0.18f, 0.2f, 1.2f, 50f, Math.Max(2.4f, lunge * 1.6f), 0.2f, 220f)), true);
        chase.tags |= AttackTag.AntiDash | AttackTag.AntiRetreat;
        AttackDefinition delay = BossParry(Step(BossAttack(family + "_delay" + sfx, MotionOverhead, ThreatWeight.Light,
            windup + 0.3f, 0.16f, 0.15f, 1.2f, 50f, lunge, 0.12f, 200f)), true);
        delay.tags |= AttackTag.AntiParry;
        list.Add(chase); list.Add(delay);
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
    EchoCombo,      // Ayna: oyuncunun kaydedilmis en guclu kombosunu geri oynatir
    AnvilVolley     // Ors Parcasi: kendine inen ardisik isabetler kadar cekic darbesini oyuncunun ritmiyle geri verir
}
