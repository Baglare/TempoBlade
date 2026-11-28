using System.Collections.Generic;
using System.Globalization;
using System.Text;

/// <summary>
/// Olcu kalip ve zamanlama varsayilanlari (kod) ile cozum sirasi.
/// Silah icin kalip cozumu: WeaponSO.patterns (doluysa) + OlcuPatternLibrarySO (ortak + tur kumesi);
/// ikisi de bos kalirsa kod varsayilani (GetDefaultPatterns). Kalip kimlikleri (id) kararli anahtardir.
/// </summary>
public static class OlcuDefaults
{
    private static readonly CultureInfo Tr = new CultureInfo("tr-TR");

    /// <summary>
    /// Gelistirici gecersiz kilmasi: acikken butun kalip kilitleri (nadirlik ve silah seviyesi) yok sayilir.
    /// Varsayilan KAPALI; yalniz editor penceresi (PulseRingWindow) ya da test kodu acar.
    /// </summary>
    public static bool UnlockAllForPrototype { get; set; } = false;

    // ================================================================ kilit
    /// <summary>Kalip bu nadirlik ve silah seviyesiyle kullanilabilir mi?</summary>
    public static bool IsUnlocked(ComboPattern pattern, WeaponRarity rarity, int weaponLevel)
    {
        if (pattern == null) return false;
        if (UnlockAllForPrototype) return true;
        if (rarity < pattern.requiredRarity) return false;
        if (pattern.requiredWeaponLevel > 0 && weaponLevel < pattern.requiredWeaponLevel) return false;
        return true;
    }

    // ================================================================ zamanlama
    /// <summary>
    /// Silah turunun kod varsayilani zamanlamasi (her cagrida yeni nesne; overrideDefault = false, degerler dolu).
    /// Editor kurulum araci bunu varliga kopyalayabilir.
    /// </summary>
    public static OlcuTimingProfile GetDefaultTiming(WeaponType type)
    {
        switch (type)
        {
            case WeaponType.DualBlades:
            case WeaponType.DualSwords:
                return OlcuTimingProfile.Create(0.9f, 0.12f, 0.45f);
            case WeaponType.Katana:
                return OlcuTimingProfile.Create(0.95f, 0.13f, 0.5f);
            case WeaponType.Spear:
                return OlcuTimingProfile.Create(1.2f, 0.16f, 0.65f);
            case WeaponType.Scythe:
                return OlcuTimingProfile.Create(1.4f, 0.18f, 0.75f);
            case WeaponType.DemonHand:
                return OlcuTimingProfile.Create(1.5f, 0.18f, 0.8f);
            case WeaponType.Greatsword:
            case WeaponType.WarHammer:
                return OlcuTimingProfile.Create(1.8f, 0.2f, 0.9f);
            default: // Sword, Unknown
                return OlcuTimingProfile.Create(1.1f, 0.15f, 0.6f);
        }
    }

    /// <summary>Silahin etkin zamanlamasi: WeaponSO.olcuTiming (overrideDefault) > kutuphane tur kumesi (overrideDefault) > kod varsayilani.</summary>
    public static OlcuTimingProfile ResolveTiming(WeaponSO weapon)
    {
        if (weapon != null && weapon.olcuTiming != null && weapon.olcuTiming.overrideDefault)
            return weapon.olcuTiming;

        WeaponType type = WeaponArchetypeDefaults.ResolveWeaponType(weapon);
        OlcuPatternLibrarySO library = OlcuPatternLibrarySO.Instance;
        if (library != null && library.TryGetTiming(type, out OlcuTimingProfile fromLibrary))
            return fromLibrary;
        return GetDefaultTiming(type);
    }

    // ================================================================ kalip cozumu
    private static readonly Dictionary<WeaponType, IReadOnlyList<ComboPattern>> cache = new Dictionary<WeaponType, IReadOnlyList<ComboPattern>>();

    /// <summary>Silahin butun kaliplari (kilitli olanlar dahil). Her cagrida yeni liste; cagiran onbellekler.</summary>
    public static IReadOnlyList<ComboPattern> GetPatterns(WeaponSO weapon)
    {
        var list = new List<ComboPattern>();
        var ids = new HashSet<string>();

        if (weapon != null && weapon.patterns != null)
            AddUnique(list, ids, weapon.patterns);

        WeaponType type = WeaponArchetypeDefaults.ResolveWeaponType(weapon);
        OlcuPatternLibrarySO library = OlcuPatternLibrarySO.Instance;
        if (library != null)
            library.AppendPatternsFor(type, list, ids);

        if (list.Count > 0) return list;

        if (!cache.TryGetValue(type, out IReadOnlyList<ComboPattern> defaults))
        {
            defaults = GetDefaultPatterns(type);
            cache[type] = defaults;
        }
        return defaults;
    }

    /// <summary>Kimligi (id) tekrar eden kaliplar elenir; kimliksiz olanlar oldugu gibi eklenir.</summary>
    public static void AddUnique(List<ComboPattern> list, HashSet<string> ids, IEnumerable<ComboPattern> source)
    {
        if (source == null) return;
        foreach (ComboPattern p in source)
        {
            if (p == null || p.notes == null) continue;
            if (!string.IsNullOrEmpty(p.id) && !ids.Add(p.id)) continue;
            list.Add(p);
        }
    }

    /// <summary>Silah turunun kod varsayilani kalip kumesi: ortak + tura ozgu (her cagrida yeni kopyalar).</summary>
    public static ComboPattern[] GetDefaultPatterns(WeaponType type)
    {
        var list = new List<ComboPattern>();
        list.AddRange(GetSharedDefaultPatterns());
        list.AddRange(GetTypeDefaultPatterns(type));
        return list.ToArray();
    }

    /// <summary>Butun silahlarin paylastigi kod varsayilani kaliplar (Sokul, Karsilik, Celik Cevap).</summary>
    public static ComboPattern[] GetSharedDefaultPatterns()
    {
        return new[]
        {
            new ComboPattern
            {
                id = "sokul", displayName = "Sokul",
                notes = new[] { ComboNote.Atilma, ComboNote.Vurus },
                requiredRarity = WeaponRarity.Normal,
                accent = new ComboAccent { damageMultiplier = 1.4f, rangeBonus = 0.4f, motion = AttackMotion.Thrust }
            },
            new ComboPattern
            {
                id = "karsilik", displayName = "Karşılık",
                notes = new[] { ComboNote.Savusturma, ComboNote.Vurus },
                requiredRarity = WeaponRarity.Normal,
                accent = new ComboAccent { damageMultiplier = 1.6f, stabilityMultiplier = 2f }
            },
            new ComboPattern
            {
                id = "celik_cevap", displayName = "Çelik Cevap",
                notes = new[] { ComboNote.Carpisma, ComboNote.Vurus },
                requiredRarity = WeaponRarity.Normal,
                accent = new ComboAccent { damageMultiplier = 1.5f, stabilityMultiplier = 1.5f, rangeBonus = 0.6f, motion = AttackMotion.Spin, tempoGain = 3f }
            }
        };
    }

    /// <summary>Yalniz bu silah turune ozgu kod varsayilani kaliplar (ortaklar haric; yeni kopyalar).</summary>
    public static ComboPattern[] GetTypeDefaultPatterns(WeaponType type)
    {
        switch (type)
        {
            case WeaponType.Sword:
                return new[]
                {
                    new ComboPattern
                    {
                        id = "duraksama", displayName = "Duraksama",
                        notes = new[] { ComboNote.Vurus, ComboNote.Vurus, ComboNote.Es, ComboNote.Vurus },
                        requiredRarity = WeaponRarity.Nadir,
                        accent = new ComboAccent { damageMultiplier = 2.2f, stabilityMultiplier = 2.5f, motion = AttackMotion.Overhead }
                    },
                    new ComboPattern
                    {
                        id = "soz_hakki", displayName = "Söz Hakkı",
                        notes = new[] { ComboNote.Savusturma, ComboNote.Vurus, ComboNote.Vurus },
                        requiredRarity = WeaponRarity.Destansi,
                        accent = new ComboAccent { damageMultiplier = 1.9f, stabilityMultiplier = 3f, breaksGuard = true, motion = AttackMotion.Rising }
                    }
                };

            case WeaponType.DualBlades:
            case WeaponType.DualSwords:
                return new[]
                {
                    new ComboPattern
                    {
                        id = "sabirli_igne", displayName = "Sabırlı İğne",
                        notes = new[] { ComboNote.Vurus, ComboNote.Es, ComboNote.Vurus },
                        requiredRarity = WeaponRarity.Normal,
                        accent = new ComboAccent { damageMultiplier = 1.7f, motion = AttackMotion.Overhead }
                    },
                    new ComboPattern
                    {
                        id = "zirh_soken", displayName = "Zırh Söken",
                        notes = new[] { ComboNote.Vurus, ComboNote.Vurus, ComboNote.Atilma, ComboNote.Vurus },
                        requiredRarity = WeaponRarity.Nadir,
                        accent = new ComboAccent { damageMultiplier = 1.8f, stabilityMultiplier = 4f, motion = AttackMotion.Thrust, breaksGuard = true, tempoGain = 6f }
                    },
                    new ComboPattern
                    {
                        id = "mekik_dokuma", displayName = "Mekik Dokuma",
                        notes = new[] { ComboNote.Atilma, ComboNote.Vurus, ComboNote.Atilma, ComboNote.Vurus },
                        requiredRarity = WeaponRarity.Destansi,
                        accent = new ComboAccent { damageMultiplier = 2f, stabilityMultiplier = 3f, rangeBonus = 0.3f, motion = AttackMotion.Lunge, tempoGain = 8f }
                    }
                };

            case WeaponType.Greatsword:
            case WeaponType.WarHammer:
                return new[]
                {
                    new ComboPattern
                    {
                        id = "agir_nefes", displayName = "Ağır Nefes",
                        notes = new[] { ComboNote.Vurus, ComboNote.Es, ComboNote.Vurus },
                        requiredRarity = WeaponRarity.Normal,
                        accent = new ComboAccent { damageMultiplier = 1.6f, stabilityMultiplier = 5f, motion = AttackMotion.Overhead }
                    }
                };

            default:
                return new ComboPattern[0];
        }
    }

    // ================================================================ gosterim yardimcilari
    public static string NoteGlyph(ComboNote note)
    {
        switch (note)
        {
            case ComboNote.Vurus: return "V";
            case ComboNote.Atilma: return "A";
            case ComboNote.Savusturma: return "S";
            case ComboNote.Carpisma: return "Ç";
            default: return "–";
        }
    }

    /// <summary>Kalip notalari bosluklu glif dizisi: "V V – V".</summary>
    public static string GlyphSequence(ComboPattern pattern)
    {
        if (pattern == null || pattern.notes == null) return string.Empty;
        var sb = new StringBuilder(pattern.notes.Length * 2);
        for (int i = 0; i < pattern.notes.Length; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(NoteGlyph(pattern.notes[i]));
        }
        return sb.ToString();
    }

    public static string MotionName(AttackMotion motion)
    {
        switch (motion)
        {
            case AttackMotion.SlashRightToLeft: return "yatay savuruş";
            case AttackMotion.SlashLeftToRight: return "ters savuruş";
            case AttackMotion.Overhead: return "yukarıdan iniş";
            case AttackMotion.Rising: return "yukarı sıyırma";
            case AttackMotion.Thrust: return "saplama";
            case AttackMotion.Spin: return "dönerek savuruş";
            case AttackMotion.Slam: return "ezme";
            case AttackMotion.Bash: return "darbe";
            case AttackMotion.Lunge: return "atılarak vuruş";
            default: return string.Empty;
        }
    }

    /// <summary>Vurgu verisinden kisa oyuncu metni: "Hasar x1,6 · Denge x2 · Gard kırar".</summary>
    public static string DescribeAccent(ComboAccent accent)
    {
        if (accent == null) return string.Empty;
        var parts = new List<string>(6);
        parts.Add("Hasar x" + accent.damageMultiplier.ToString("0.##", Tr));
        if (accent.stabilityMultiplier > 1.01f) parts.Add("Denge x" + accent.stabilityMultiplier.ToString("0.##", Tr));
        if (accent.rangeBonus > 0.01f) parts.Add("Menzil +" + accent.rangeBonus.ToString("0.##", Tr));
        if (accent.breaksGuard) parts.Add("Gard kırar");
        if (accent.tempoGain > 0.01f) parts.Add("Tempo +" + accent.tempoGain.ToString("0.#", Tr));
        string motion = MotionName(accent.motion);
        if (motion.Length > 0) parts.Add(motion);
        return string.Join(" · ", parts);
    }
}
