using System.Collections.Generic;

/// <summary>
/// Savas yazilarinin katalogu (saf). Her an bir kimlikle gelir; metin, renk, oncelik (0-100), tur, kimin icin oldugu ve
/// "kucuk isaret" glifi buradadir. Kimligi "." ile biten girdi onektir: dinamik metinli cagri (perk, silah kiti, Nabiz...)
/// Dynamic(onek, metin) ile kendi anahtarini uretir, tanimi onekten alir; rengi cagiran verir.
/// Envanter ve siniflandirma: Docs/design/geri-bildirim-dili.md. TempoPedia/egitim (2B) Register ile kendi anlarini ekler.
/// Glifler WGL4 kumesindendir (oyun fontunda yoksa TMP varsayilan fontuna duser).
/// </summary>
public static class CalloutCatalog
{
    // Renkler (0xRRGGBB). Palet: Art Bible; parlak kirmizi yalniz kritik tehdit.
    public const int White = 0xF5F5F5, Muted = 0xC4C4C4, Dim = 0xA3A3A3, Cyan = 0x22D3EE, Violet = 0x8B5CF6,
        VioletSoft = 0xA78BFA, Crimson = 0xEF4444, Amber = 0xF2B84B, Steel = 0x9FB8D0;

    // ---------------------------------------------------------------- oyuncunun kendi eylemi
    public const string PerfectParry = "parry.perfect";
    public const string Parry = "parry.normal";
    public const string Deflect = "parry.deflect";
    public const string ParryWhiff = "parry.whiff";
    public const string CounterParry = "counter.parry";
    public const string CounterDash = "counter.dash";
    public const string AttackEarly = "attack.early";
    public const string AttackRhythm = "attack.rhythm";
    public const string DeflectHit = "deflect.hit";
    public const string FinisherWhiff = "finisher.whiff";
    public const string ClashLost = "clash.lost";
    public const string ClashCrushed = "clash.crushed";
    public const string PlayerDamage = "player.damage";
    public const string PlayerHeal = "player.heal";
    public const string TempoDown = "feel.tempodown";

    // ---------------------------------------------------------------- dusmanin hali ve niyeti
    public const string EnemyGuard = "enemy.guard";
    public const string EnemyRead = "enemy.read";
    public const string EnemyArmorCounter = "enemy.armorcounter";
    public const string EnemyArmored = "enemy.armored";
    public const string EnemyPerfectParry = "enemy.parry.perfect";
    public const string EnemyParry = "enemy.parry";
    public const string EnemyChain = "enemy.chain";
    public const string EnemyUnshakable = "enemy.unshakable";
    public const string AssassinRevealed = "enemy.assassin.revealed";
    public const string BerserkRage = "enemy.berserk.rage";
    public const string BerserkWinded = "enemy.berserk.winded";
    public const string BossOpening = "boss.opening";
    public const string ColossusWeak = "enemy.colossus.weak";
    public const string ColossusSide = "enemy.colossus.side";
    public const string DasherSlip = "enemy.dasher.slip";
    public const string DoubleBreak = "enemy.doublebreak";
    public const string GuardPercent = "enemy.guard.pct";
    public const string GuardBreak = "enemy.guardbreak";
    public const string Broken = "enemy.broken";
    public const string ArmorHit = "enemy.armor.hit";
    public const string DuelistFeint = "enemy.duelist.feint";
    public const string ResonatorBurst = "enemy.res.burst";
    public const string ResonatorRally = "enemy.res.rally";
    public const string ResonatorStatic = "enemy.res.static";
    public const string ResonatorPeakAlly = "enemy.res.peakally";
    public const string ResonatorShock = "enemy.res.shock";
    public const string ResonatorPeak = "enemy.res.peak";
    public const string WardenLink = "enemy.warden.link";
    public const string WardenSummon = "enemy.warden.summon";

    // ---------------------------------------------------------------- dunya
    public const string BossPhase = "boss.phase";
    public const string BossDefeated = "boss.defeated";
    public const string BossLine = "boss.line";
    public const string RoomDuel = "room.duel";

    // ---------------------------------------------------------------- onekler (dinamik metin)
    public const string ComboPrefix = "combo.";
    public const string FinisherPrefix = "finisher.";
    public const string ClashPrefix = "clash.";
    public const string ThreatPrefix = "threat.";
    public const string FormPrefix = "form.";
    public const string KitPrefix = "kit.";
    public const string HintPrefix = "hint.";
    public const string PulsePrefix = "nabiz.";
    public const string SealPrefix = "seal.";
    public const string PerkPrefix = "perk.";
    public const string PerkMarkPrefix = "perkmark.";
    public const string StreakPrefix = "feel.streak.";
    public const string OnseziPrefix = "onsezi.";
    public const string LootPrefix = "loot.";
    public const string BossTellPrefix = "boss.tell.";

    private static readonly Dictionary<string, CalloutSpec> specs = new Dictionary<string, CalloutSpec>();
    private static readonly List<CalloutSpec> prefixes = new List<CalloutSpec>();

    static CalloutCatalog()
    {
        const CalloutKind L = CalloutKind.Lesson, R = CalloutKind.Readout, A = CalloutKind.Announcement;
        const CalloutAudience S = CalloutAudience.Self, E = CalloutAudience.Enemy, W = CalloutAudience.World, P = CalloutAudience.Progress;

        // Oyuncu: Parry ailesi yazidan sese ve sekle gecer; yazi yalniz ogrenme icin.
        Add(PerfectParry, "KUSURSUZ", White, 80, L, S, "♦");
        Add(Parry, "PARRY", Muted, 60, L, S, "◊");
        Add(Deflect, "SAPTIRMA", Cyan, 60, L, S, "»");
        Add(ParryWhiff, "BOŞA", Dim, 40, L, S, "×");
        Add(CounterParry, "PARRY KARŞILIĞI", VioletSoft, 55, R, S, "↑");
        Add(CounterDash, "DASH KARŞILIĞI", Cyan, 55, R, S, "↑");
        Add(AttackEarly, "ERKEN", Dim, 30, L, S, "·");
        Add(AttackRhythm, "RİTİM", Cyan, 45, L, S, "♪");
        Add(DeflectHit, "SAPTIRMA İSABETİ", Cyan, 55, L, S, "»");
        Add(FinisherWhiff, "BOŞA", Dim, 40, L, S, "×");
        Add(ClashLost, "GERİ TEPİLDİ", Amber, 75, L, S, "▼");
        Add(ClashCrushed, "EZİLDİN", Crimson, 80, L, S, "▼");
        Add(PlayerDamage, "", 0xFF4545, 0, CalloutKind.Number, S, "");
        Add(PlayerHeal, "", 0x4ADE80, 0, CalloutKind.Number, S, "");
        Add(TempoDown, "TEMPO ↓", Dim, 35, L, S, "↓");

        // Dusman: oyuncuya tehdit olanlar yuksek oncelikte; durum okumalari dusuk.
        Add(EnemyGuard, "GARD", Steel, 50, L, E, "■");
        Add(EnemyRead, "OKUDU", Amber, 70, L, E, "!");
        Add(EnemyArmorCounter, "ZIRHLI KARŞILIK", Amber, 65, L, E, "!");
        Add(EnemyArmored, "ZIRHLANDI", Steel, 55, L, E, "■");
        Add(EnemyPerfectParry, "KUSURSUZ SAVUŞTURMA", Amber, 78, L, E, "!!");
        Add(EnemyParry, "SAVUŞTURDU", Amber, 68, L, E, "!");
        Add(EnemyChain, "ZİNCİR SÜRÜYOR", Amber, 45, L, E, "∞");
        Add(EnemyUnshakable, "SARSILMAZ", Steel, 50, L, E, "■");
        Add(AssassinRevealed, "GİZLİLİK BOZULDU", VioletSoft, 55, L, E, "◊");
        Add(BerserkRage, "ÖFKE", Amber, 60, L, E, "!");
        Add(BerserkWinded, "SOLUKLANIYOR", 0xFFD966, 55, L, E, "○");
        Add(BossOpening, "AÇIK", 0xFFD966, 60, L, E, "○");
        Add(ColossusWeak, "ZAYIF NOKTA", Amber, 60, L, E, "○");
        Add(ColossusSide, "YAN", Steel, 40, L, E, "·");
        Add(DasherSlip, "SIYRILDI", Cyan, 50, L, E, "~");
        Add(DoubleBreak, "ÇİFTE KIRILMA", White, 75, L, E, "▼");
        Add(GuardPercent, "GARD", Steel, 20, R, E, "▪");
        Add(GuardBreak, "GARD KIRILDI", White, 72, L, E, "▼");
        Add(Broken, "KIRILDI", White, 70, L, E, "▼");
        Add(ArmorHit, "ZIRH", Steel, 25, R, E, "■");
        Add(DuelistFeint, "ALDATMACA", VioletSoft, 65, L, E, "?");
        Add(ResonatorBurst, "PATLAMA", Amber, 60, L, E, "!");
        Add(ResonatorRally, "TOPLANIN", Amber, 55, L, E, "!");
        Add(ResonatorStatic, "STATİK", VioletSoft, 55, L, E, "≈");
        Add(ResonatorPeakAlly, "DORUK+", Violet, 50, L, E, "▲");
        Add(ResonatorShock, "RİTİM ŞOKU", Amber, 70, L, E, "!");
        Add(ResonatorPeak, "DORUK", Violet, 55, L, E, "▲");
        Add(WardenLink, "BAĞLANDI", Steel, 50, L, E, "∞");
        Add(WardenSummon, "MUHAFIZ", Amber, 60, L, E, "!");

        // Dunya: duyurular ogrenilmez.
        Add(BossPhase, "AŞAMA", VioletSoft, 90, A, W, "");
        Add(BossDefeated, "BOSS YENİLDİ", 0xFFD966, 95, A, W, "");
        Add(BossLine, "", White, 100, CalloutKind.Dialogue, W, "");
        Add(RoomDuel, "DÜELLO", 0xFFD966, 85, A, W, "");

        // Onekler: renk cagirandan gelir.
        AddPrefix(ComboPrefix, Cyan, 50, L, S, "♪");
        AddPrefix(FinisherPrefix, White, 70, L, S, "‡");
        AddPrefix(ClashPrefix, Muted, 65, L, S, "▲");
        AddPrefix(ThreatPrefix, Muted, 55, L, S, "·");
        AddPrefix(FormPrefix, Crimson, 60, L, S, "♦");
        AddPrefix(KitPrefix, Cyan, 45, L, S, "·");
        AddPrefix(HintPrefix, Muted, 25, L, S, "");
        AddPrefix(PulsePrefix, Violet, 45, L, P, "•");
        AddPrefix(SealPrefix, Muted, 45, L, P, "•");
        AddPrefix(PerkPrefix, Muted, 45, L, P, "•");
        AddPrefix(PerkMarkPrefix, Crimson, 0, CalloutKind.Marker, P, "");
        AddPrefix(StreakPrefix, Cyan, 50, L, S, "•");
        AddPrefix(OnseziPrefix, VioletSoft, 50, L, S, "◊");
        AddPrefix(LootPrefix, Muted, 10, CalloutKind.Loot, P, "");
        AddPrefix(BossTellPrefix, Amber, 60, L, E, "!");
    }

    private static void Add(string id, string text, int color, int priority, CalloutKind kind, CalloutAudience audience, string mark)
    {
        specs[id] = CalloutSpec.Of(id, text, color, priority, kind, audience, mark);
    }

    private static void AddPrefix(string prefix, int color, int priority, CalloutKind kind, CalloutAudience audience, string mark)
    {
        Register(CalloutSpec.Of(prefix, "", color, priority, kind, audience, mark));
    }

    /// <summary>Yeni an ya da onek ekler (2B TempoPedia/egitim). Ayni kimlik varsa yerine gecer.</summary>
    public static void Register(CalloutSpec spec)
    {
        if (!spec.IsValid) return;
        if (spec.id.EndsWith(".", System.StringComparison.Ordinal))
        {
            prefixes.RemoveAll(p => p.id == spec.id);
            prefixes.Add(spec);
            prefixes.Sort((a, b) => b.id.Length.CompareTo(a.id.Length)); // en uzun onek once
            return;
        }
        specs[spec.id] = spec;
    }

    /// <summary>Dinamik metinden kimlik: onek + rakamsiz buyuk harf anahtar ("KAN MÜHRÜ 3" -> "perk.KAN MÜHRÜ #").</summary>
    public static string Dynamic(string prefix, string text)
    {
        return CalloutRules.KeyOf(prefix, text);
    }

    /// <summary>Kimligin tanimi: tam eslesme, yoksa en uzun onek; hicbiri yoksa dusuk oncelikli ogrenilen an.</summary>
    public static CalloutSpec Get(string id)
    {
        if (string.IsNullOrEmpty(id)) return Fallback(string.Empty);
        if (specs.TryGetValue(id, out CalloutSpec s)) return s;
        foreach (CalloutSpec p in prefixes)
        {
            if (!id.StartsWith(p.id, System.StringComparison.Ordinal)) continue;
            CalloutSpec d = p;
            d.id = id;
            return d;
        }
        return Fallback(id);
    }

    public static bool Has(string id) => !string.IsNullOrEmpty(id) && specs.ContainsKey(id);

    /// <summary>Kayitli butun sabit anlar (envanter belgesi ve testler icin).</summary>
    public static IEnumerable<CalloutSpec> All => specs.Values;

    private static CalloutSpec Fallback(string id)
    {
        return CalloutSpec.Of(id, "", Muted, 30, CalloutKind.Lesson, CalloutAudience.Self, "•");
    }
}
