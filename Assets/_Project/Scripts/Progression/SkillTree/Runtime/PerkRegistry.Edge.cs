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

        RegisterEdgeWave2();
    }

    private static void EdgeBeh(string id, string behaviour) { Add(new PerkEntry { id = id, behaviour = behaviour }); }

    // ═══════════════════════════════ ikinci dalga: Bestekar, Rezonans, Taskin, Tahakkum, Yutucu, Baskalasim ═══════════════════════════════
    // Sayilar Docs/design/perk-sayi-taslagi-gemini-2.md taslagindan; sapmalar rapordadir. Davranislar: Perks/EdgePerks.<uzmanlasma>.cs,
    // saf kurallar: Perks/EdgeRules.Cadence2.cs, EdgeRules.Overdrive2.cs, EdgeRules.Demon2.cs. Her uzmanlasmanin perk'leri
    // tek ortak davranisi paylasir (ilk acik ornek surucu; Hazne kalibi), her perk kendi parcasini acar.
    public const string BehaviourComposer = "edge.composer";   // C07-C10
    public const string BehaviourResonance = "edge.resonance"; // C14-C18
    public const string BehaviourOverflow = "edge.overflow";   // O06-O10
    public const string BehaviourDominion = "edge.dominion";   // O22-O26
    public const string BehaviourDevourer = "edge.devourer";   // I14-I18
    public const string BehaviourMetamorph = "edge.metamorph"; // I22-I26

    // ── Bestekar ──
    public const float C08Keep = 0.6f;          // zayif Vurgu: bonus payinin %60'i kalir
    public const float C08Cooldown = 4f;
    public const float C09RecoveryCut = 0.28f;  // kalan toparlanmanin orani (minRecovery01 alt siniri)
    public const float C09Lifetime = 8f;
    public const float C09RebuildLock = 3f;
    public const float C10Window = 10f;
    public const float C10Cooldown = 14f;
    public const float C10DamageBoost = 1.35f;  // final Vurgusunun bonus carpani
    public const float C10BalanceBoost = 1.5f;
    public const float C10WaveRadius = 4f;
    public const float C10WaveDamage = 16f;
    public const float C10WaveBalance = 24f;

    // ── Rezonans ──
    public const int C14MaxCharges = 2;
    public const float C14PerCharge = 0.18f;
    public const float C15Cooldown = 2.5f;
    public const float C15RevisitBonus = 0.1f;
    public const float C16Window = 6f;
    public const float C16Cooldown = 2f;
    public const float C16PulseRadius = 2.6f;
    public const float C16WardSeconds = 2f;
    public const float C17PrimeSeconds = 5f;
    public const int C18MinFired = 3;
    public const float C18Cooldown = 8f;
    public const float C18WaveRadius = 4f;
    public const float C18WaveDamage = 14f;
    public const float C18WaveBalance = 20f;
    public const float C18Ward = 0.2f;
    public const float C18WardSeconds = 3f;
    public const float C18BalancePulse = 16f;
    public const float C18Heal = 8f;
    public const float C18Tempo = 6f;
    public const float C18RecoveryCut = 0.25f;
    public const float CadenceHealBudget01 = 0.15f; // C16 + C18 iyilesmesi: oda basina azami canin %15'i

    // ── Taskin ──
    public const float O06Capacity = 50f;
    public const float O06PerGain = 12f;
    public const float O06DecayDelay = 2.5f;
    public const float O06Decay = 5f;
    public const float O06BelowPeakDecay = 20f;
    public const float O09Min = 15f;
    public const float O09Cooldown = 6f;
    public const float O09Ward = 0.25f;
    public const float O09WardSeconds = 2.5f;
    public const float O09Radius = 2.8f;
    public const float O09Balance = 15f;
    public const float O10Seconds = 7f;
    public const float O10Lockout = 25f;
    public const float O10TempoAfterMistake = 55f;

    // ── Tahakkum ──
    public const float O24Cooldown = 7f;
    public const float O25Radius = 4.5f;
    public const float O25Balance = 18f;
    public const float O25Cooldown = 3.5f;
    public const float O25MarkSeconds = 4f;
    public const float O25MarkRegen = 0.5f;
    public const float O26Ramp = 3f;

    // ── Yutucu ──
    public const float I14Window = 2.5f;
    public const float I14Icd = 3f;
    public const float I14Lifetime = 20f;       // yalniz savasta isler
    public const float I14BossInterval = 12f;
    public const int I14BossMax = 3;
    public const float I16Cooldown = 4f;
    public const float I18Seconds = 10f;
    public const float I18Cooldown = 14f;
    public const float EssenceWaveRange = 7f;
    public const float EssenceWaveArc = 70f;
    public const float EssenceWaveIcd = 1.5f;
    public const float EssenceSlowSeconds = 2.5f;
    public const float EssenceSlowRadius = 2.4f;
    public const float EssenceCounterWindow = 1.2f;
    public const float EssenceDodgeWardSeconds = 2f;
    public const float DevourerHealBudget01 = 0.2f;

    // ── Baskalasim ──
    public const float I22Accent = 8f;
    public const float I22Hit = 4f;
    public const float I22HitIcd = 0.4f;
    public const float I22Defense = 10f;  // Kanli Kabul, kazanilan/ezici Clash
    public const float I22Even = 5f;      // dengeli Clash
    public const float I22Shadow = 8f;    // Golge Atilmasi isabeti, son anda kacinma
    public const float I22Dodge = 4f;
    public const float I26Seconds = 9f;
    public const float I26Lockout = 18f;

    /// <summary>Ikinci dalganin kaydettigi 30 perk kimligi (testler okur).</summary>
    public static readonly string[] EdgeIds2 =
    {
        "C06", "C07", "C08", "C09", "C10", "C14", "C15", "C16", "C17", "C18",
        "O06", "O07", "O08", "O09", "O10", "O22", "O23", "O24", "O25", "O26",
        "I14", "I15", "I16", "I17", "I18", "I22", "I23", "I24", "I25", "I26",
    };

    private static void RegisterEdgeWave2()
    {
        // C06 Bagli Nota: Vurgu'nun son notasi (V) yeni kalibin ilk notasi olarak tamponda kalir (ComboPatternTracker okur;
        // ayni kalip tasinan notayla hemen tekrar tamamlanamaz).
        Add(new PerkEntry { id = "C06", stats = new[] { new PerkStatMod(PerkStat.AccentCarryNotesAdd, 1f) } });
        EdgeBeh("C07", BehaviourComposer);
        EdgeBeh("C08", BehaviourComposer);
        EdgeBeh("C09", BehaviourComposer);
        EdgeBeh("C10", BehaviourComposer);

        EdgeBeh("C14", BehaviourResonance);
        EdgeBeh("C15", BehaviourResonance);
        EdgeBeh("C16", BehaviourResonance);
        EdgeBeh("C17", BehaviourResonance);
        EdgeBeh("C18", BehaviourResonance);

        EdgeBeh("O06", BehaviourOverflow);
        EdgeBeh("O07", BehaviourOverflow);
        EdgeBeh("O08", BehaviourOverflow);
        EdgeBeh("O09", BehaviourOverflow);
        EdgeBeh("O10", BehaviourOverflow);

        EdgeBeh("O22", BehaviourDominion);
        EdgeBeh("O23", BehaviourDominion);
        EdgeBeh("O24", BehaviourDominion);
        EdgeBeh("O25", BehaviourDominion);
        EdgeBeh("O26", BehaviourDominion);

        EdgeBeh("I14", BehaviourDevourer);
        EdgeBeh("I15", BehaviourDevourer);
        EdgeBeh("I16", BehaviourDevourer);
        EdgeBeh("I17", BehaviourDevourer);
        EdgeBeh("I18", BehaviourDevourer);

        EdgeBeh("I22", BehaviourMetamorph);
        EdgeBeh("I23", BehaviourMetamorph);
        EdgeBeh("I24", BehaviourMetamorph);
        EdgeBeh("I25", BehaviourMetamorph);
        EdgeBeh("I26", BehaviourMetamorph);
    }
}
