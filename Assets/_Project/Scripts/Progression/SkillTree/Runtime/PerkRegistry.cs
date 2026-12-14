using System;
using System.Collections.Generic;

/// <summary>Bir perk'in calisma tanimi: sabit istatistikler + veri tetikleyicileri + (gerekirse) ozel davranis anahtari.</summary>
public sealed class PerkEntry
{
    public string id;
    public PerkStatMod[] stats = new PerkStatMod[0];
    public PerkTriggerDef[] triggers = new PerkTriggerDef[0];
    /// <summary>Ozel davranis anahtari (PerkBehaviours.Create); yoksa null.</summary>
    public string behaviour;
}

/// <summary>
/// Perk kimligi -> calisma tanimi (saf veri). Sonraki fazlar yeni perk'i buraya bir giris (ve gerekirse PerkBehaviours'a
/// bir sinif) ekleyerek baglar; oyuncu koduna dokunmaz. Kaydi olmayan perk hicbir sey yapmaz.
/// Sayilar ilk oneridir (belge: dengeye acik).
/// </summary>
public static partial class PerkRegistry
{
    // Davranis anahtarlari
    public const string BehaviourHeat = "heat";          // O01
    public const string BehaviourClimb = "climb";        // O05
    public const string BehaviourRecovery = "recovery";  // C05
    /// <summary>Emekli (V3 P9): P05 artik yalniz istatistiktir.</summary>
    public const string BehaviourSteelVoice = "steelVoice";

    // Sayilar (testler ve davranislar buradan okur)
    public const float D01DashCooldown = 0.8f;
    public const float D02DashDistance = 1.2f;
    public const float D03PostDashWindup = 0.8f;
    public const float D04DodgeTempo = 3f;
    public const float D04LastMomentTempo = 5f;
    public const float D05RefundFraction = 0.3f;
    public const int D05EveryN = 2;
    public const float P01ParryWindow = 1.2f;
    public const float P02Stagger = 0.6f;
    public const float P02Seconds = 2f;
    /// <summary>V3 P9: basarili savunmadan sonra P02Seconds boyunca zorunlu ceza kilidine kontrol direnci (tavan maxPunishResist01).</summary>
    public const float P02PunishResist = 0.2f;
    public const float P03DefenseRecovery = 0.75f;
    public const float P04FailTempoLoss = 0.5f;
    public const float P05BalanceAdd = 0.3f;
    /// <summary>V3 P9: P05 Parry gard baskisi eki (Clash dengesi P05BalanceAdd ile ayri).</summary>
    public const float P05GuardPressureAdd = 0.3f;
    public const float P05MarkSeconds = 2.5f;
    public const float C01Decay = 0.8f;
    public const float C02NoteMemory = 1.25f;
    public const float C03WindowShift = -0.1f;
    public const float C04RestLoss = 0.5f;
    public const float C05Tempo = 4f;
    public const float O01PerStep = 0.6f;
    public const int O01MaxSteps = 4;
    public const float O02MoveSpeed = 1.15f;
    public const float O02Seconds = 2.5f;
    public const float O02Interval = 3f;
    public const float O03Stagger = 0.7f;
    public const float O04KillTempo = 4f;
    public const int O04MinTier = 2;
    public const float O05Tempo = 5f;
    public const float O05Window = 6f;
    public const float H01Debuff = 0.75f;
    public const float H02SteerDegrees = 360f;
    public const float H03Stagger = 0.7f;
    public const float H04Heal = 1.3f;
    public const float H05HeartPower = 1.25f;
    public const float I01LifeSteal = 1.3f;
    public const float I02ContactRadius = 1.25f;
    public const float I03BloodTempo = 3f;
    public const float I03Counter = 1.25f;
    public const float I04Carry = 0.3f;
    public const float I05HeartPower = 1.25f;

    private static readonly Dictionary<string, PerkEntry> entries = new Dictionary<string, PerkEntry>();

    static PerkRegistry()
    {
        CombatFactKind[] defenses = { CombatFactKind.Parry, CombatFactKind.PerfectParry, CombatFactKind.ClashWon, CombatFactKind.ClashOverwhelm, CombatFactKind.ClashEven };

        // ── Dash ──
        Stat("D01", new PerkStatMod(PerkStat.DashCooldownMult, D01DashCooldown));
        Stat("D02", new PerkStatMod(PerkStat.DashDistanceMult, D02DashDistance));
        Stat("D03", new PerkStatMod(PerkStat.PostDashAttackWindupMult, D03PostDashWindup, PerkCondition.AfterDash));
        Trig("D04",
            new PerkTriggerDef(PerkTriggerEffect.DefenseTempoBonus, D04DodgeTempo, CombatFactKind.Dodge),
            new PerkTriggerDef(PerkTriggerEffect.DefenseTempoBonus, D04LastMomentTempo, CombatFactKind.LastMomentDodge));
        Trig("D05", new PerkTriggerDef(PerkTriggerEffect.CooldownRefundFraction, D05RefundFraction, CombatFactKind.Dodge, CombatFactKind.LastMomentDodge)
        { cooldown = ActionKind.Dash, everyN = D05EveryN });

        // ── Parry ──
        Stat("P01", new PerkStatMod(PerkStat.ParryWindowMult, P01ParryWindow));
        Trig("P02",
            new PerkTriggerDef(PerkTriggerEffect.TimedStat, P02Stagger, defenses) { stat = PerkStat.StaggerDurationMult, duration = P02Seconds },
            new PerkTriggerDef(PerkTriggerEffect.TimedStat, P02Stagger, defenses) { stat = PerkStat.StaggerKnockbackMult, duration = P02Seconds },
            // V3 P9 (Ek A "basarili savunma sonrasi sinirli kontrol direnci"): ceza kilidine de sinirli direnc.
            new PerkTriggerDef(PerkTriggerEffect.TimedStat, P02PunishResist, defenses) { stat = PerkStat.PunishResistAdd, duration = P02Seconds });
        Stat("P03", new PerkStatMod(PerkStat.DefenseRecoveryMult, P03DefenseRecovery));
        Stat("P04", new PerkStatMod(PerkStat.ParryFailTempoLossMult, P04FailTempoLoss));
        // V3 P9 (Ek A): Parry ilave GARD baskisi (ParryReaction baglami), Clash ilave DENGE (BladeClash). Eski "Parry'den
        // sonraki ilk isabete denge" isareti (SteelVoicePerk) kalkti.
        Get("P05").stats = new[]
        {
            new PerkStatMod(PerkStat.DefenseBalanceDamageAdd, P05BalanceAdd),
            new PerkStatMod(PerkStat.ParryGuardPressureAdd, P05GuardPressureAdd),
        };

        // ── Cadence ──
        Stat("C01", new PerkStatMod(PerkStat.TempoDecayMult, C01Decay));
        Stat("C02", new PerkStatMod(PerkStat.NoteMemoryMult, C02NoteMemory));
        Stat("C03", new PerkStatMod(PerkStat.CrossKindWindowShiftAdd, C03WindowShift));
        Stat("C04", new PerkStatMod(PerkStat.RestTempoLossMult, C04RestLoss));
        Get("C05").behaviour = BehaviourRecovery;

        // ── Overdrive ──
        Get("O01").behaviour = BehaviourHeat;
        Trig("O02", new PerkTriggerDef(PerkTriggerEffect.TimedStat, O02MoveSpeed, CombatFactKind.TierUp)
        { stat = PerkStat.MoveSpeedMult, duration = O02Seconds, requireThreat = false, minInterval = O02Interval });
        Stat("O03",
            new PerkStatMod(PerkStat.StaggerDurationMult, O03Stagger, PerkCondition.HighTempo),
            new PerkStatMod(PerkStat.StaggerKnockbackMult, O03Stagger, PerkCondition.HighTempo));
        // O04 oldurme Tempo'su bir oldurme odulu (M/K S08/S09): oyuncuya yazilan IndirectKill de verir (sahibi
        // KillCreditRules.GrantsKillTempo), ayni kok bir kez (PerkTriggerGate kok hafizasi).
        Trig("O04", new PerkTriggerDef(PerkTriggerEffect.OffenseTempo, O04KillTempo, CombatFactKind.Kill, CombatFactKind.IndirectKill) { minTier = O04MinTier });
        Get("O05").behaviour = BehaviourClimb;

        // ── Insan ──
        Stat("H01", new PerkStatMod(PerkStat.DebuffDurationMult, H01Debuff));
        Stat("H02", new PerkStatMod(PerkStat.DashSteerDegreesAdd, H02SteerDegrees));
        Stat("H03", new PerkStatMod(PerkStat.StaggerDurationMult, H03Stagger));
        Stat("H04", new PerkStatMod(PerkStat.HealReceivedMult, H04Heal, PerkCondition.LowHealth));
        Stat("H05", new PerkStatMod(PerkStat.HumanHeartPowerMult, H05HeartPower));

        // ── Iblis ──
        Stat("I01", new PerkStatMod(PerkStat.LifeStealMult, I01LifeSteal));
        Stat("I02", new PerkStatMod(PerkStat.ShadowContactRadiusMult, I02ContactRadius));
        Trig("I03",
            new PerkTriggerDef(PerkTriggerEffect.DefenseTempoBonus, I03BloodTempo, CombatFactKind.BloodAccept),
            new PerkTriggerDef(PerkTriggerEffect.CounterGainMult, I03Counter, CombatFactKind.BloodAccept));
        Stat("I04", new PerkStatMod(PerkStat.ChainCarryAdd, I04Carry));
        Stat("I05", new PerkStatMod(PerkStat.DemonHeartPowerMult, I05HeartPower));

        // F6: Yan perk'ler ve uzmanlasmalar ayri dosyalarda kaydolur (PerkRegistry.Guard.cs / PerkRegistry.Edge.cs).
        RegisterGuardTrees();
        RegisterEdgeTrees();
    }

    /// <summary>Dash, Parry ve Insan agaclarinin F6 kayitlari (PerkRegistry.Guard.cs).</summary>
    static partial void RegisterGuardTrees();
    /// <summary>Cadence, Overdrive ve Iblis agaclarinin F6 kayitlari (PerkRegistry.Edge.cs).</summary>
    static partial void RegisterEdgeTrees();

    /// <summary>Parca dosyalarin kayit eklemesi icin.</summary>
    private static void Add(PerkEntry e) { if (e != null && !string.IsNullOrEmpty(e.id)) entries[e.id] = e; }

    private static PerkEntry Get(string id)
    {
        PerkEntry e;
        if (!entries.TryGetValue(id, out e)) { e = new PerkEntry { id = id }; entries[id] = e; }
        return e;
    }

    private static void Stat(string id, params PerkStatMod[] mods) { Get(id).stats = mods; }
    private static void Trig(string id, params PerkTriggerDef[] defs) { Get(id).triggers = defs; }

    /// <summary>Perk'in calisma tanimi; kayitli degilse null.</summary>
    public static PerkEntry Find(string perkId)
    {
        PerkEntry e;
        return perkId != null && entries.TryGetValue(perkId, out e) ? e : null;
    }

    public static bool Has(string perkId) { return Find(perkId) != null; }

    public static IEnumerable<string> Ids { get { return entries.Keys; } }

    public static int Count { get { return entries.Count; } }

    /// <summary>
    /// Aktiflesebilir perk'ler: katalogda var, implemented, kayitli ve (form agaciysa) aktif formun agacinda.
    /// SkillTreeRules.ActivePerks zaten pasif formu dislar; burada ikinci savunma hatti olarak tekrar suzulur.
    /// </summary>
    public static List<string> FilterActivatable(IList<string> unlocked, SkillFormKind activeForm)
    {
        List<string> res = new List<string>();
        if (unlocked == null) return res;
        for (int i = 0; i < unlocked.Count; i++)
        {
            PerkDef d = PerkCatalog.Get(unlocked[i]);
            if (d == null || !d.implemented || !Has(d.id) || res.Contains(d.id)) continue;
            if (SkillTreeIds.IsFormTree(d.tree) && SkillTreeIds.FormOfTree(d.tree) != activeForm) continue;
            res.Add(d.id);
        }
        return res;
    }
}
