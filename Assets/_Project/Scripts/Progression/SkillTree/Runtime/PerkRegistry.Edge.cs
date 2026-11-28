// F6 "Edge" dalgasi kayitlari: Cadence, Overdrive ve Iblis agaclarinin Yan perk'leri ile Virtuoz, Hazne ve Kan Ayini
// uzmanlasmalari. Sayilar ilk oneridir (Docs/design/perk-sayi-taslagi-gemini.md taslagindan; sapmalar rapordadir).
// Davranis siniflari: Perks/EdgePerks*.cs, saf kurallar: Perks/EdgeRules.cs.
public static partial class PerkRegistry
{
    // ── davranis anahtarlari ──
    public const string BehaviourEdgePrefix = "edge.";
    public const string BehaviourC11 = "edge.C11";
    public const string BehaviourC12 = "edge.C12";
    public const string BehaviourC13 = "edge.C13";
    public const string BehaviourC20 = "edge.C20";
    public const string BehaviourC21 = "edge.C21";
    public const string BehaviourC27 = "edge.C27";
    public const string BehaviourC28 = "edge.C28";
    public const string BehaviourC29 = "edge.C29";
    public const string BehaviourVirtuoso = "edge.virtuoso"; // C22-C26 (ortak Akis)
    public const string BehaviourO11 = "edge.O11";
    public const string BehaviourO12 = "edge.O12";
    public const string BehaviourO13 = "edge.O13";
    public const string BehaviourO19 = "edge.O19";
    public const string BehaviourO20 = "edge.O20";
    public const string BehaviourO21 = "edge.O21";
    public const string BehaviourO27 = "edge.O27";
    public const string BehaviourO28 = "edge.O28";
    public const string BehaviourO29 = "edge.O29";
    public const string BehaviourReserve = "edge.reserve";   // O14-O18 (ortak rezerv)
    public const string BehaviourBloodRite = "edge.bloodRite"; // I06-I10 (ortak Kan Muhru)
    public const string BehaviourI11 = "edge.I11";
    public const string BehaviourI12 = "edge.I12";
    public const string BehaviourI13 = "edge.I13";
    public const string BehaviourI19 = "edge.I19";
    public const string BehaviourI20 = "edge.I20";
    public const string BehaviourI21 = "edge.I21";
    public const string BehaviourI27 = "edge.I27";
    public const string BehaviourI28 = "edge.I28";
    public const string BehaviourI29 = "edge.I29";

    // ── Cadence: Yan ──
    public const float C11NoteMemory = 1.5f;
    public const float C11Seconds = 5f;
    public const float C11Interval = 3f;
    public const float C11BossInterval = 8f;
    public const float C13RestWindow = 1.35f;
    public const float C13Seconds = 5f;
    public const float C13Cooldown = 5f;
    public const int C13MinNotes = 2;
    public const float C19Tempo = 6f;
    public const float C20Radius = 8f;
    public const float C20Seconds = 1f;
    public const float C20Cooldown = 2.5f;
    public const float C21Window = 0.6f;
    public const float C21HealBonus = 0.5f;
    public const float C21HealCap = 10f;
    public const float C27RecoveryCut = 0.35f;
    public const float C27BossCooldown = 6f;
    public const float C28ParryShift = -0.3f;
    public const float C28ThreatClear = 0.25f;
    public const float C29Windup = 0.8f;
    public const float C29QuietSeconds = 2.5f;

    // ── Virtuoz ──
    public const int C22MaxFlow = 5;
    public const float C22FlowSeconds = 3.5f;
    public const float C22ShiftPerStack = 0.024f;
    public const float C23Shift = -0.2f;
    public const float C26Shift = -0.35f;
    public const float C24Extension = 1.2f;
    public const float C24MaxRemaining = 7f;
    public const float C25MaxSeconds = 1.8f;
    public const float C25Cooldown = 6f;
    public const float C26Seconds = 4f;
    public const float C26Extension = 0.6f;
    public const float C26MaxTotal = 7f;
    public const float C26Lockout = 10f;

    // ── Overdrive: Yan ──
    public const float O11MaxMarkSeconds = 1.2f;
    public const float O12Window = 5f;
    public const float O12LossMult = 0.5f;
    public const float O12Cooldown = 8f;
    public const float O13RecoveryCut = 0.3f;
    public const float O13Rearm = 85f;
    public const float O13Cooldown = 8f;
    public const float O19TempoFloor = 20f;
    public const float O20Balance = 1.4f;
    public const float O20Seconds = 4f;
    public const float O20Cooldown = 4f;
    public const float O21Hold = 1.6f;
    public const float O21Freeze = 2.5f;
    public const float O21Cooldown = 8f;
    public const float O27Radius = 6.5f;
    public const float O27Hesitate = 0.45f;
    public const float O28Radius = 6f;
    public const float O28Guard01 = 0.3f;
    public const float O28BossGuard01 = 0.25f;
    public const float O28Balance = 1.25f;
    public const float O28Cooldown = 8f;
    public const float O28BossCooldown = 12f;
    public const float O29Regen = 0.6f;
    public const float O29BossRegen = 0.75f;

    // ── Hazne ──
    public const float O14Capacity = 30f;
    public const float O14Conversion = 0.6f;
    public const float O14PerAction = 12f;
    public const float O14Leak = 0.5f;
    public const float O15Capacity = 50f;
    public const float O15Conversion = 0.75f;
    public const float O16MinRelease = 10f;
    public const float O16MaxRelease = 30f;
    public const float O16Cooldown = 8f;
    public const float O16AutoBelow = 25f;
    public const float O17Share = 0.6f;
    public const float O17Cap = 20f;
    public const float O17Cooldown = 2.5f;
    public const float O18Seconds = 8f;
    public const float O18MinDrain = 5f;
    public const float O18Cooldown = 12f;

    // ── Kan Ayini ──
    public const int I06MaxSeals = 3;
    public const float I06CostFraction = 0.1f;
    public const float I06MinCost = 5f;
    public const float I06MinRemaining01 = 0.2f;
    public const float I06Cooldown = 1.5f;
    public const float I06SealSeconds = 20f;
    public const float I07Reduction = 0.35f;
    public const float I07Cooldown = 3f;
    public const float I08Seconds = 8f;
    public const float I08RepayFraction = 0.3f;
    public const float I08MinRepay = 2f;
    public const float I09Radius = 3.5f;
    public const float I09Seconds = 5f;
    public const float I09HealPerHit = 4f;
    public const float I09Budget = 16f;
    public const float I09Cooldown = 6f;
    public const float I10Range = 7f;
    public const float I10Sealed = 0.25f;
    public const float I10Seconds = 12f;
    public const float I10Restore = 0.6f;
    public const float I10BossDamage01 = 0.12f;
    public const float I10BossCooldown = 25f;
    public const float I10DamageBonus = 1.15f;

    // ── Iblis: Yan ──
    public const float I11LifeSteal = 1.4f;
    public const float I11Seconds = 3f;
    public const float I11Cooldown = 4f;
    public const float I12Share = 0.5f;
    public const float I12Cap = 12f;
    public const float I12Seconds = 8f;
    public const float I13Health01 = 0.25f;
    public const float I13Radius = 14f;
    public const float I13PulseSeconds = 1f;
    public const float I13Interval = 4f;
    public const float I19Heal = 10f;
    public const float I19BossHeal = 8f;
    public const int I19BossMax = 2;
    public const float I19Seconds = 6f;
    public const float I19Pickup = 1.5f;
    public const float I21Tempo = 4f;
    public const int I21PerRoom = 2;
    public const float I21MinLock = 0.3f;
    public const float I27Cooldown = 1.5f;
    public const float I28Mult = 0.5f;
    public const float I28Seconds = 6f;
    public const float I28Cooldown = 10f;
    public const float I28MinControl = 0.35f;
    public const float I29Cut = 0.14f;
    public const float I29BossCut = 0.08f;
    public const float I29Cooldown = 4f;
    public const float I29BossCooldown = 6f;

    /// <summary>Bu dalganin kaydettigi 42 perk kimligi (testler okur).</summary>
    public static readonly string[] EdgeIds =
    {
        "C11", "C12", "C13", "C19", "C20", "C21", "C27", "C28", "C29", "C22", "C23", "C24", "C25", "C26",
        "O11", "O12", "O13", "O19", "O20", "O21", "O27", "O28", "O29", "O14", "O15", "O16", "O17", "O18",
        "I11", "I12", "I13", "I19", "I20", "I21", "I27", "I28", "I29", "I06", "I07", "I08", "I09", "I10",
    };

    static partial void RegisterEdgeTrees()
    {
        // ── Cadence: Bestekar / Rezonans / Virtuoz Yan ──
        EdgeBeh("C11", BehaviourC11);
        EdgeBeh("C12", BehaviourC12);
        EdgeBeh("C13", BehaviourC13);
        // C19 Kalp Hafizasi: odadaki ilk gecerli (gercek tehdide bagli) jeton tetiklemesi; oda basina bir kez (tetik
        // kapisi oda basinda sifirlanir, aralik odadan uzun). Tempo ikincil kapsamda: XP / perk zinciri kurmaz.
        Add(new PerkEntry
        {
            id = "C19",
            triggers = new[] { new PerkTriggerDef(PerkTriggerEffect.OffenseTempo, C19Tempo, CombatFactKind.HeartTriggered) { minInterval = 100000f } },
        });
        EdgeBeh("C20", BehaviourC20);
        EdgeBeh("C21", BehaviourC21);
        EdgeBeh("C27", BehaviourC27);
        EdgeBeh("C28", BehaviourC28);
        EdgeBeh("C29", BehaviourC29);

        // ── Virtuoz: ortak Akis davranisi; her perk kendi parcasini acar (EdgeVirtuosoPerk) ──
        EdgeBeh("C22", BehaviourVirtuoso);
        EdgeBeh("C23", BehaviourVirtuoso);
        EdgeBeh("C24", BehaviourVirtuoso);
        EdgeBeh("C25", BehaviourVirtuoso);
        EdgeBeh("C26", BehaviourVirtuoso);

        // ── Overdrive Yan ──
        EdgeBeh("O11", BehaviourO11);
        EdgeBeh("O12", BehaviourO12);
        EdgeBeh("O13", BehaviourO13);
        EdgeBeh("O19", BehaviourO19);
        EdgeBeh("O20", BehaviourO20);
        EdgeBeh("O21", BehaviourO21);
        EdgeBeh("O27", BehaviourO27);
        EdgeBeh("O28", BehaviourO28);
        EdgeBeh("O29", BehaviourO29);

        // ── Hazne ──
        EdgeBeh("O14", BehaviourReserve);
        EdgeBeh("O15", BehaviourReserve);
        EdgeBeh("O16", BehaviourReserve);
        EdgeBeh("O17", BehaviourReserve);
        EdgeBeh("O18", BehaviourReserve);

        // ── Kan Ayini ──
        EdgeBeh("I06", BehaviourBloodRite);
        EdgeBeh("I07", BehaviourBloodRite);
        EdgeBeh("I08", BehaviourBloodRite);
        EdgeBeh("I09", BehaviourBloodRite);
        EdgeBeh("I10", BehaviourBloodRite);

        // ── Iblis Yan ──
        EdgeBeh("I11", BehaviourI11);
        EdgeBeh("I12", BehaviourI12);
        EdgeBeh("I13", BehaviourI13);
        EdgeBeh("I19", BehaviourI19);
        EdgeBeh("I20", BehaviourI20);
        EdgeBeh("I21", BehaviourI21);
        EdgeBeh("I27", BehaviourI27);
        EdgeBeh("I28", BehaviourI28);
        EdgeBeh("I29", BehaviourI29);
    }

    private static void EdgeBeh(string id, string behaviour) { Add(new PerkEntry { id = id, behaviour = behaviour }); }
}
