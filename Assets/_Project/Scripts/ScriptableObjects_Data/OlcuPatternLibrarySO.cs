using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Olcu kalip kutuphanesi (Resources/OlcuPatternLibrary.asset; yoksa kod varsayilanlari gecerli).
/// Butun silahlarin paylastigi kaliplar + silah turune ozgu kalip kumeleri (ve istege bagli tur zamanlamasi).
/// Silah basina kaliplar WeaponSO.patterns ile eklenir. Cozum sirasi: OlcuDefaults.GetPatterns.
/// </summary>
[CreateAssetMenu(menuName = "TempoBlade/Olcu Pattern Library", order = 122)]
public class OlcuPatternLibrarySO : ScriptableObject
{
    public const string ResourcePath = "OlcuPatternLibrary";

    [Serializable]
    public class TypeSet
    {
        public WeaponType weaponType = WeaponType.Sword;
        public ComboPattern[] patterns;
        [Tooltip("overrideDefault aciksa bu tur icin kod varsayilani yerine kullanilir (silahin kendi olcuTiming'i yine onceliklidir).")]
        public OlcuTimingProfile timing = new OlcuTimingProfile();
    }

    [Tooltip("Butun silah turlerinin paylastigi kaliplar.")]
    public ComboPattern[] sharedPatterns;
    [Tooltip("Silah turune ozgu kalip kumeleri.")]
    public TypeSet[] typeSets;

    private static OlcuPatternLibrarySO cached;
    private static bool loaded;

    /// <summary>Resources'tan bir kez yuklenen kutuphane; asset yoksa null.</summary>
    public static OlcuPatternLibrarySO Instance
    {
        get
        {
            if (!loaded || (cached == null && Application.isEditor))
            {
                cached = Resources.Load<OlcuPatternLibrarySO>(ResourcePath);
                loaded = cached != null || !Application.isEditor;
            }
            return cached;
        }
    }

    /// <summary>Onbellegi atar (editor kurulum araci varligi degistirdikten sonra).</summary>
    public static void Invalidate()
    {
        cached = null;
        loaded = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Invalidate();

    /// <summary>Ortak kaliplari, sonra bu silah turunun kumesini listeye ekler (kimligi tekrar edenler atlanir).</summary>
    public void AppendPatternsFor(WeaponType type, List<ComboPattern> list, HashSet<string> ids)
    {
        OlcuDefaults.AddUnique(list, ids, sharedPatterns);
        TypeSet set = FindSet(type);
        if (set != null) OlcuDefaults.AddUnique(list, ids, set.patterns);
    }

    public bool TryGetTiming(WeaponType type, out OlcuTimingProfile timing)
    {
        TypeSet set = FindSet(type);
        if (set != null && set.timing != null && set.timing.overrideDefault)
        {
            timing = set.timing;
            return true;
        }
        timing = null;
        return false;
    }

    private TypeSet FindSet(WeaponType type)
    {
        if (typeSets == null) return null;
        for (int i = 0; i < typeSets.Length; i++)
            if (typeSets[i] != null && typeSets[i].weaponType == type) return typeSets[i];
        return null;
    }
}
