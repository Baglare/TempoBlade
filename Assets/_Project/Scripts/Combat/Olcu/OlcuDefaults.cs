using System.Collections.Generic;

/// <summary>Silah turune gore kod varsayilani Olcu kaliplari. WeaponSO.patterns doluysa o kullanilir.</summary>
public static class OlcuDefaults
{
    /// <summary>Prototip: silah seviyesi gereksinimi yok sayilir (test icin).</summary>
    public static bool UnlockAllForPrototype
    {
        get => ComboPatternMatcher.IgnoreLevelRequirement;
        set => ComboPatternMatcher.IgnoreLevelRequirement = value;
    }

    private static readonly Dictionary<WeaponType, IReadOnlyList<ComboPattern>> cache = new Dictionary<WeaponType, IReadOnlyList<ComboPattern>>();

    public static IReadOnlyList<ComboPattern> GetPatterns(WeaponSO weapon)
    {
        if (weapon != null && weapon.patterns != null && weapon.patterns.Length > 0)
            return weapon.patterns;

        WeaponType type = WeaponArchetypeDefaults.ResolveWeaponType(weapon);
        if (!cache.TryGetValue(type, out var list))
        {
            list = Build(type);
            cache[type] = list;
        }
        return list;
    }

    private static IReadOnlyList<ComboPattern> Build(WeaponType type)
    {
        var list = new List<ComboPattern>
        {
            new ComboPattern
            {
                id = "sokul", displayName = "Sokul",
                notes = new[] { ComboNote.Atilma, ComboNote.Vurus },
                accent = new ComboAccent { damageMultiplier = 1.4f, rangeBonus = 0.4f, motion = AttackMotion.Thrust }
            },
            new ComboPattern
            {
                id = "karsilik", displayName = "Karşılık",
                notes = new[] { ComboNote.Savusturma, ComboNote.Vurus },
                accent = new ComboAccent { damageMultiplier = 1.6f, stabilityMultiplier = 2f }
            }
        };

        if (type == WeaponType.DualBlades || type == WeaponType.DualSwords)
        {
            list.Add(new ComboPattern
            {
                id = "sabirli_igne", displayName = "Sabırlı İğne",
                notes = new[] { ComboNote.Vurus, ComboNote.Es, ComboNote.Vurus },
                accent = new ComboAccent { damageMultiplier = 1.7f, motion = AttackMotion.Overhead }
            });
            list.Add(new ComboPattern
            {
                id = "zirh_soken", displayName = "Zırh Söken",
                notes = new[] { ComboNote.Vurus, ComboNote.Vurus, ComboNote.Atilma, ComboNote.Vurus },
                requiredWeaponLevel = 5,
                accent = new ComboAccent { damageMultiplier = 1.8f, stabilityMultiplier = 4f, motion = AttackMotion.Thrust, breaksGuard = true, tempoGain = 6f }
            });
        }
        return list;
    }
}
