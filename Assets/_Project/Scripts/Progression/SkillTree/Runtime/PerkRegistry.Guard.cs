/// <summary>
/// F6 "Guard" grubu kayitlari: Dash (Hayalet Yan, Akinci, Yarik Yan), Parry (Duellocu Yan, Ayna Yan, Celik) ve Insan
/// (Muhafiz Yan, Arindirici Yan, Azim) perk'leri. Sayilar ilk oneridir (Docs/design/perk-sayi-taslagi-gemini.md taslagindan;
/// omurga kurallariyla duzeltildi). Kaydi olmayan perk (D28, P29, H11) bu dalgada etkin degildir.
/// Saf dosya: OverhaulHarness derler (davranis siniflari GuardPerks*.cs icinde).
/// </summary>
public static partial class PerkRegistry
{
    // ───────────────────────── davranis anahtarlari ─────────────────────────
    public const string BehaviourGuardD11 = "guard.D11";
    public const string BehaviourGuardD12 = "guard.D12";
    public const string BehaviourGuardD13 = "guard.D13";
    public const string BehaviourGuardD14 = "guard.D14";
    public const string BehaviourGuardD16 = "guard.D16";
    public const string BehaviourGuardD18 = "guard.D18";
    public const string BehaviourGuardD19 = "guard.D19";
    public const string BehaviourGuardD20 = "guard.D20";
    public const string BehaviourGuardD21 = "guard.D21";
    public const string BehaviourGuardD27 = "guard.D27";
    public const string BehaviourGuardD29 = "guard.D29";
    public const string BehaviourGuardP11 = "guard.P11";
    public const string BehaviourGuardP12 = "guard.P12";
    public const string BehaviourGuardP13 = "guard.P13";
    public const string BehaviourGuardP19 = "guard.P19";
    public const string BehaviourGuardP20 = "guard.P20";
    public const string BehaviourGuardP21 = "guard.P21";
    public const string BehaviourGuardP22 = "guard.P22";
    public const string BehaviourGuardP23 = "guard.P23";
    public const string BehaviourGuardP24 = "guard.P24";
    public const string BehaviourGuardP25 = "guard.P25";
    public const string BehaviourGuardP26 = "guard.P26";
    public const string BehaviourGuardP27 = "guard.P27";
    public const string BehaviourGuardH12 = "guard.H12";
    public const string BehaviourGuardH13 = "guard.H13";
    public const string BehaviourGuardH19 = "guard.H19";
    public const string BehaviourGuardH20 = "guard.H20";
    public const string BehaviourGuardH21 = "guard.H21";
    public const string BehaviourGuardH22 = "guard.H22";
    public const string BehaviourGuardH23 = "guard.H23";
    public const string BehaviourGuardH24 = "guard.H24";
    public const string BehaviourGuardH25 = "guard.H25";
    public const string BehaviourGuardH26 = "guard.H26";
    public const string BehaviourGuardH27 = "guard.H27";
    public const string BehaviourGuardH28 = "guard.H28";
    public const string BehaviourGuardH29 = "guard.H29";

    // Dalga 2: Hayalet, Yarik, Duellocu, Ayna, Muhafiz, Arindirici (Buyuk + Ustalik). Davranislar GuardPerks.<Dal>.cs.
    public const string BehaviourGuardD06 = "guard.D06";
    public const string BehaviourGuardD07 = "guard.D07";
    public const string BehaviourGuardD08 = "guard.D08";
    public const string BehaviourGuardD09 = "guard.D09";
    public const string BehaviourGuardD10 = "guard.D10";
    public const string BehaviourGuardD22 = "guard.D22";
    public const string BehaviourGuardD23 = "guard.D23";
    public const string BehaviourGuardD24 = "guard.D24";
    public const string BehaviourGuardD25 = "guard.D25";
    public const string BehaviourGuardD26 = "guard.D26";
    public const string BehaviourGuardP06 = "guard.P06";
    public const string BehaviourGuardP07 = "guard.P07";
    public const string BehaviourGuardP08 = "guard.P08";
    public const string BehaviourGuardP09 = "guard.P09";
    public const string BehaviourGuardP10 = "guard.P10";
    public const string BehaviourGuardP14 = "guard.P14";
    public const string BehaviourGuardP15 = "guard.P15";
    public const string BehaviourGuardP16 = "guard.P16";
    public const string BehaviourGuardP17 = "guard.P17";
    public const string BehaviourGuardP18 = "guard.P18";
    public const string BehaviourGuardH06 = "guard.H06";
    public const string BehaviourGuardH07 = "guard.H07";
    public const string BehaviourGuardH08 = "guard.H08";
    public const string BehaviourGuardH09 = "guard.H09";
    public const string BehaviourGuardH10 = "guard.H10";
    public const string BehaviourGuardH14 = "guard.H14";
    public const string BehaviourGuardH15 = "guard.H15";
    public const string BehaviourGuardH16 = "guard.H16";
    public const string BehaviourGuardH17 = "guard.H17";
    public const string BehaviourGuardH18 = "guard.H18";

    /// <summary>Dalga 2 Guard Buyuk/Ustalik perk'leri (30). Testler ve katalog denetimi buradan okur.</summary>
    public static readonly string[] GuardSpecIds =
    {
        "D06", "D07", "D08", "D09", "D10", "D22", "D23", "D24", "D25", "D26",
        "P06", "P07", "P08", "P09", "P10", "P14", "P15", "P16", "P17", "P18",
        "H06", "H07", "H08", "H09", "H10", "H14", "H15", "H16", "H17", "H18",
    };

    /// <summary>Bu dalgada bilincli olarak kaydedilmeyen Guard perk'leri (sistemleri yok). Arayuz "etkin degil" gosterir.</summary>
    public static readonly string[] GuardInactive = { "D28", "P29", "H11" };

    // ───────────────────────── ortak ─────────────────────────
    /// <summary>"Kritik can" esigi (P12, D12, H13, H28).</summary>
    public const float GuardCriticalHealth01 = 0.25f;
    /// <summary>Oda basina perk iyilestirme butcesi (azami canin orani; P12 + H13 + H28 toplami).</summary>
    public const float GuardHealBudget01 = 0.25f;

    // ── Dash: Hayalet Yan ──
    public const float D11Radius = 4.5f;
    public const float D11FrontDot = 0.5f;          // 120 derecelik on koni disi
    public const float D11Hesitate = 0.25f;
    public const float D11BossHesitate = 0.12f;
    public const float D11Cooldown = 4f;
    public const float D11BossCooldown = 8f;
    public const float D12ExtraInvulnerability = 0.10f;
    public const float D13Radius = 4f;
    public const float D13Hesitate = 0.3f;
    public const float D13BossHesitate = 0.15f;
    public const float D13Interval = 3.5f;
    public const float D13PerEnemy = 5f;
    public const float D13BossPerEnemy = 8f;
    public const float D13GhostSeconds = 0.45f;

    // ── Dash: Akinci ──
    public const float D14Duration = 2.5f;
    public const float D14PerEnemyCooldown = 4f;
    public const float D14Range = 3.5f;
    public const float D15BalanceAdd = 0.5f;
    public const float D16Refund = 0.7f;
    public const float D16KillWindow = 0.6f;
    public const int D16MaxPerWindow = 2;
    public const float D16Window = 4f;
    public const float D16BossInterval = 8f;
    public const float D17ExtraTargets = 2f;
    public const float D17BossExtraSeconds = 0.5f;
    public const int D18MaxPerChain = 3;
    public const float D18ChainWindow = 1.8f;
    public const float D18BossChainWindow = 4f;
    public const float D18Lockout = 8f;
    public const int D18BossMax = 2;
    public const float D18BossWindow = 12f;
    public const float D19Range = 2.5f;
    public const float D19HitWindow = 0.8f;
    public const float D19Tempo = 10f;
    public const float D20Window = 1.2f;
    public const float D20LowHealth01 = 0.35f;
    public const float D20ReachAdd = 0.6f;
    public const float D20Interval = 2.5f;
    public const float D21Window = 0.6f;
    public const float D21MinDegrees = 135f;
    public const float D21Windup = 0.8f;
    public const float D21Interval = 2f;

    // ── Dash: Yarik Yan ──
    public const float D27MaxProgress01 = 0.5f;
    public const float D27EnemyRadius = 4.5f;
    public const float D27Refund = 0.4f;
    public const float D27Interval = 5f;
    public const float D29Radius = 1.4f;
    public const float D29Slow = 0.75f;
    public const float D29Seconds = 1.2f;
    public const float D29BossSlow = 0.88f;
    public const float D29BossSeconds = 0.8f;
    public const float D29PerEnemy = 4f;
    public const float D29BossPerEnemy = 8f;

    // ── Parry: Duellocu Yan ──
    public const float P11Horizon = 3f;
    public const float P12Heal01 = 0.12f;
    public const float P13IdleSeconds = 1.5f;
    public const float P13Recovery = 0.75f;
    public const float P13Cooldown = 4f;

    // ── Parry: Ayna Yan ──
    public const float P19MarkSeconds = 5f;
    public const float P19BossMarkSeconds = 3.5f;
    public const float P19BossInterval = 8f;
    public const float P19Damage = 1.1f;
    public const float P20Radius = 2.5f;
    public const float P20Balance01 = 0.15f;
    public const float P20Interval = 2f;
    public const float P21Radius = 7f;
    public const float P21Slow = 0.65f;
    public const float P21Seconds = 2f;
    public const float P21Interval = 5f;

    // ── Parry: Celik ──
    public const float P23Radius = 4f;
    public const float P23Balance01 = 0.2f;
    public const float P23Hesitate = 0.35f;
    public const float P26Radius = 5.5f;
    public const float P26BalanceBase01 = 0.2f;
    public const float P26BalancePerPower01 = 0.15f;
    public const float P26BalanceCap01 = 0.6f;
    public const float P26DamageBase = 8f;
    public const float P26DamageCap = 40f;
    public const float P26Hesitate = 0.6f;
    public const float P27Radius = 3f;
    public const float P27Hesitate = 0.35f;
    public const float P27PerEnemy = 4f;
    public const float P27HeavyBalance01 = 0.08f;
    public const float P27HeavyPerEnemy = 6f;
    public const float P28Pushback = 0.5f;

    // ── Insan: Muhafiz / Arindirici Yan ──
    public const float H12Reduction = 0.4f;
    public const float H12WindowSeconds = 3f;
    public const float H13Heal01 = 0.08f;
    public const int H13BossMax = 2;
    public const float H13BossInterval = 15f;
    public const float H19DebuffMult = 0.5f;
    public const float H19Seconds = 3f;
    public const float H20Balance = 1.15f;
    public const float H21Window = 8f;
    public const float H21Second = 0.65f;
    public const float H21Third = 0.5f;

    // ── Insan: Azim ──
    public const float H24LowHealth01 = 0.35f;
    public const float H25CounterWindow = 1.5f;
    public const float H25ResistSeconds = 5f;
    public const float H25ResistCooldown = 10f;
    public const float H25ResistFactor = 0.5f;
    public const float H26ControlFactor = 0.25f;
    /// <summary>
    /// V3 P9 cezalandirma kilidi direnci (tavan ActionRules.maxPunishResist01; kilit silinmez): H23 Irade harcayarak agir
    /// cezaya (Perfect Parry'lenme, ezici Clash, kirilan gard), H26 kararlilik halinde her cezaya, P24 Celik enerjisi harcayarak
    /// kaybedilen Clash'e. Asistan varsayimi.
    /// </summary>
    public const float H23PunishResist = 0.4f;
    public const float H26PunishResist = 0.3f;
    public const float P24PunishResist = 0.3f;
    public const float H26CounterWindow = 1.5f;
    public const float H26CounterBalance = 1.6f;
    public const float H27Recovery = 0.6f;
    public const float H27WakeInvulnerability = 0.2f;
    public const float H28EliteHeal01 = 0.15f;
    public const float H28BossHeal01 = 0.10f;
    public const float H29Window = 2.5f;
    public const float H29Balance = 1.5f;
    public const float H29Interval = 5f;
    public const float H29MinControl = 0.2f;

    // ── Dash: Hayalet (D06-D10) ──
    public const float D06Lifetime = 3.5f;
    public const float D06SpawnCooldown = 1.5f;
    public const float D06EliteChance = 0.5f;
    public const float D06DistanceSlack = 1.5f;
    public const float D06RangedReach = 12f;
    public const float D06MeleeReachPad = 0.6f;
    public const float D07Radius = 5f;
    public const float D07Hesitate = 0.35f;
    public const float D07EliteHesitate = 0.2f;
    public const float D07PerEnemy = 5f;
    public const float D08Window = 1.2f;
    public const float D08MaxRange = 10f;
    public const float D08MinInterval = 2f;
    public const float D09Radius = 3.2f;
    public const float D09Balance01 = 0.15f;
    public const float D09BossBalance01 = 0.06f;
    public const float D09Health = 4f;
    public const float D09PerEnemy = 2.5f;
    public const int D10Capacity = 3;
    public const float D10Lifetime = 4.5f;
    public const float D10SwapInterval = 1f;
    public const int D10SwapsPerWindow = 2;
    public const float D10SwapWindow = 6f;

    // ── Dash: Yarik (D22-D26) ──
    public const float D22HalfWidth = 0.55f;
    public const float D22Duration = 4.5f;
    public const int D22Capacity = 4;
    public const float D23Slow = 0.65f;
    public const float D23EliteSlow = 0.8f;
    public const float D23BossSlow = 0.88f;
    public const float D23Seconds = 0.9f;
    public const float D23BossSeconds = 0.6f;
    public const float D23PerEnemy = 1.5f;
    public const float D23BossPerEnemy = 4f;
    public const float D24Radius = 3f;
    public const float D24Duration = 2.2f;
    public const int D24Capacity = 2;
    public const float D24PullSpeed = 2.8f;
    public const float D24PullBudget = 2f;
    public const float D24HeavyBalance01 = 0.08f;
    public const float D24HeavyInterval = 3f;
    public const float D25AnchorRadius = 2f;
    public const float D25Radius = 3.6f;
    public const float D25NodeBalance01 = 0.25f;
    public const float D25NodeHealth = 12f;
    public const float D25SegmentBalance01 = 0.14f;
    public const float D25SegmentHealth = 6f;
    public const float D25BossNodeBalance01 = 0.16f;
    public const float D25BossSegmentBalance01 = 0.1f;
    public const float D25PerEnemy = 2.5f;
    public const float D26MinArea = 1f;
    public const float D26MaxRadius = 6f;
    public const float D26Delay = 0.35f;
    public const float D26Cooldown = 7f;
    public const float D26PullSpeed = 6f;
    public const float D26PullBudget = 3.5f;
    public const float D26ReducedFactor = 0.3f;
    public const float D26Balance01 = 0.3f;
    public const float D26Health = 14f;
    public const float D26BossBalance01 = 0.22f;
    public const float D26BossRegenMult = 0.6f;
    public const float D26BossRegenSeconds = 3.5f;

    // ── Parry: Duellocu (P06-P10) ──
    public const float P06Duration = 2.2f;
    public const float P06BossDuration = 1.8f;
    public const float P06HalfArc = 60f;
    public const float P06Health = 1.25f;
    public const float P06Balance = 1.4f;
    public const float P06BossBalance = 1.25f;
    public const float P07Hold = 1f;
    public const float P07MaxDistance = 4.5f;
    public const float P07ReadSeconds = 4f;
    public const float P07Cooldown = 5f;
    public const float P07BossCooldown = 6f;
    public const float P08Seconds = 5f;
    public const float P08BossSeconds = 3f;
    public const float P08Immunity = 3f;
    public const float P08BossImmunity = 6f;
    public const int P09Required = 3;
    public const float P09Cooldown = 8f;
    public const float P09WeakSeconds = 4.5f;
    public const float P09Health = 1.2f;
    public const float P09Balance = 1.3f;
    public const float P09BossBalance01 = 0.2f;
    public const float P09BossSeconds = 3.5f;
    public const float P09BossHealth = 1.15f;
    public const int P10MaxStacks = 2;
    public const float P10Gap = 4f;
    public const float P10WindowPerStack = 0.015f;
    public const float P10WindowCap = 0.03f;
    public const float P10BossWindowCap = 0.025f;
    public const float P10CounterWindow = 1.5f;
    public const float P10HealthPerStack = 0.12f;
    public const float P10BalancePerStack = 0.1f;

    // ── Parry: Ayna (P14-P18) ──
    public const int P14Capacity = 2;
    public const float P14Lifetime = 10f;
    public const float P14DamageCap = 28f;
    public const float P14ShardDamage = 12f;
    public const float P14ShardCooldown = 2.5f;
    public const float P14OrbitRadius = 1.1f;
    public const float P15Speed = 22f;
    public const float P15Range = 14f;
    public const float P15Damage = 1.2f;
    public const float P15HitRadius = 0.45f;
    public const float P16SecondShare = 0.6f;
    public const float P16DamageCap = 40f;
    public const float P16FuseCooldown = 2f;
    public const float P16ShatterBalance01 = 0.12f;
    public const float P16ScatterRadius = 2.2f;
    public const float P16ScatterDamage = 8f;
    public const float P16WeightSlow = 0.75f;
    public const float P16WeightSeconds = 1.8f;
    public const float P17Cooldown = 1.5f;
    public const int P18Capacity = 5;
    public const float P18Cone = 28f;
    public const float P18BoltCap = 22f;
    public const float P18BossFollowShare = 0.7f;
    public const float P18Cooldown = 6f;
    public const float P18Stagger = 0.05f;

    // ── Insan: Muhafiz (H06-H10) ──
    public const float H06Radius = 3.4f;
    public const float H06Duration = 5.5f;
    public const float H06Reduction = 0.25f;
    public const float H06Cooldown = 2.5f;
    public const float H07Reduction = 0.2f;
    public const float H08WeakRadius = 2.4f;
    public const float H08WeakReduction = 0.12f;
    public const float H08Interval = 6f;
    public const float H09Share = 0.6f;
    public const float H09Seconds = 2.2f;
    public const float H09Refresh = 3f;
    public const float H10MinHealth01 = 0.05f;
    public const float H10Reduction = 0.65f;
    public const float H10Seconds = 2.5f;
    public const float H10Invulnerability = 0.6f;
    public const float H10PulseRadius = 4f;
    public const float H10PulseBalance01 = 0.15f;
    public const float H10BossPulseBalance01 = 0.08f;
    public const float H10Lockout = 8f;

    // ── Insan: Arindirici (H14-H18) ──
    public const int H14EveryN = 2;
    public const float H14Cooldown = 4f;
    public const float H14Immunity = 1.5f;
    public const float H15Health = 10f;
    public const float H15Balance01 = 0.1f;
    public const float H15PerEnemy = 5f;
    public const float H16Seconds = 6f;
    public const float H16BossSeconds = 4f;
    public const float H17Radius = 4.8f;
    public const float H17Seconds = 4f;
    public const float H18WaveRadius = 5.5f;
    public const float H18Health = 18f;
    public const float H18Balance01 = 0.2f;
    public const float H18BossBalance01 = 0.16f;
    public const float H18ChainShare = 0.5f;

    static partial void RegisterGuardTrees()
    {
        // ── Dash ──
        Add(new PerkEntry { id = "D11", behaviour = BehaviourGuardD11 });
        Add(new PerkEntry { id = "D12", behaviour = BehaviourGuardD12 });
        Add(new PerkEntry { id = "D13", behaviour = BehaviourGuardD13 });
        Add(new PerkEntry { id = "D14", behaviour = BehaviourGuardD14 });
        Add(new PerkEntry { id = "D15", stats = new[] { new PerkStatMod(PerkStat.OpeningBalanceDamageAdd, D15BalanceAdd) } });
        Add(new PerkEntry { id = "D16", behaviour = BehaviourGuardD16 });
        Add(new PerkEntry { id = "D17", stats = new[] { new PerkStatMod(PerkStat.OpeningTargetsAdd, D17ExtraTargets) } });
        Add(new PerkEntry { id = "D18", behaviour = BehaviourGuardD18 });
        Add(new PerkEntry { id = "D19", behaviour = BehaviourGuardD19 });
        Add(new PerkEntry { id = "D20", behaviour = BehaviourGuardD20 });
        Add(new PerkEntry { id = "D21", behaviour = BehaviourGuardD21 });
        Add(new PerkEntry { id = "D27", behaviour = BehaviourGuardD27 });
        Add(new PerkEntry { id = "D29", behaviour = BehaviourGuardD29 });

        // ── Parry ──
        Add(new PerkEntry { id = "P11", behaviour = BehaviourGuardP11 });
        Add(new PerkEntry { id = "P12", behaviour = BehaviourGuardP12 });
        Add(new PerkEntry { id = "P13", behaviour = BehaviourGuardP13 });
        Add(new PerkEntry { id = "P19", behaviour = BehaviourGuardP19 });
        Add(new PerkEntry { id = "P20", behaviour = BehaviourGuardP20 });
        Add(new PerkEntry { id = "P21", behaviour = BehaviourGuardP21 });
        Add(new PerkEntry { id = "P22", behaviour = BehaviourGuardP22 });
        Add(new PerkEntry { id = "P23", behaviour = BehaviourGuardP23 });
        Add(new PerkEntry { id = "P24", behaviour = BehaviourGuardP24 });
        Add(new PerkEntry { id = "P25", behaviour = BehaviourGuardP25 });
        Add(new PerkEntry { id = "P26", behaviour = BehaviourGuardP26 });
        Add(new PerkEntry { id = "P27", behaviour = BehaviourGuardP27 });
        Add(new PerkEntry { id = "P28", stats = new[] { new PerkStatMod(PerkStat.ClashPushbackMult, P28Pushback) } });

        // ── Insan ──
        Add(new PerkEntry { id = "H12", behaviour = BehaviourGuardH12 });
        Add(new PerkEntry { id = "H13", behaviour = BehaviourGuardH13 });
        Add(new PerkEntry { id = "H19", behaviour = BehaviourGuardH19 });
        Add(new PerkEntry { id = "H20", behaviour = BehaviourGuardH20 });
        Add(new PerkEntry { id = "H21", behaviour = BehaviourGuardH21 });
        Add(new PerkEntry { id = "H22", behaviour = BehaviourGuardH22 });
        Add(new PerkEntry { id = "H23", behaviour = BehaviourGuardH23 });
        Add(new PerkEntry { id = "H24", behaviour = BehaviourGuardH24 });
        Add(new PerkEntry { id = "H25", behaviour = BehaviourGuardH25 });
        Add(new PerkEntry { id = "H26", behaviour = BehaviourGuardH26 });
        Add(new PerkEntry { id = "H27", behaviour = BehaviourGuardH27 });
        Add(new PerkEntry { id = "H28", behaviour = BehaviourGuardH28 });
        Add(new PerkEntry { id = "H29", behaviour = BehaviourGuardH29 });

        // ── Dalga 2: uzmanlasma Buyuk/Ustalik perk'leri (hepsi davranisli; ortak kaynaklar GuardPerks.<Dal>.cs) ──
        string[] keys =
        {
            BehaviourGuardD06, BehaviourGuardD07, BehaviourGuardD08, BehaviourGuardD09, BehaviourGuardD10,
            BehaviourGuardD22, BehaviourGuardD23, BehaviourGuardD24, BehaviourGuardD25, BehaviourGuardD26,
            BehaviourGuardP06, BehaviourGuardP07, BehaviourGuardP08, BehaviourGuardP09, BehaviourGuardP10,
            BehaviourGuardP14, BehaviourGuardP15, BehaviourGuardP16, BehaviourGuardP17, BehaviourGuardP18,
            BehaviourGuardH06, BehaviourGuardH07, BehaviourGuardH08, BehaviourGuardH09, BehaviourGuardH10,
            BehaviourGuardH14, BehaviourGuardH15, BehaviourGuardH16, BehaviourGuardH17, BehaviourGuardH18,
        };
        for (int i = 0; i < GuardSpecIds.Length; i++) Add(new PerkEntry { id = GuardSpecIds[i], behaviour = keys[i] });
    }
}
