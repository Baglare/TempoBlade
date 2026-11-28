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
    }
}
