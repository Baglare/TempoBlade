using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Asset Studio silah gorselleri katalogu (Resources/AssetStudio/WeaponVisualCatalog).
/// Koprü (Editor/AssetStudio/AssetStudioBridge) uretir ve gunceller; elle de duzenlenebilir.
///
/// Arama sirasi (Find): once WeaponSO.weaponName eslesmesi (girisin weaponName'i bossa eslesmez); sonra, YALNIZ
/// applyTypeDefaults aciksa, silah turunun varsayilani (typeDefault bayrakli giris); yoksa null = eski Hero_Sword
/// gorunur kalir. applyTypeDefaults varsayilan olarak KAPALIDIR: uretilmis gorseller yalniz adi birebir eslesen
/// silahlarda (Weapon_Gen_*) gorunur, oyundaki mevcut silahlarin gorunusu degismez. Acmak kullanicinin kararidir
/// (menu: TempoBlade/Asset Studio/Prototip Gorselleri: Mevcut Silahlara Uygula).
/// Kahraman soketleri (el kemigine gore yerel poz) da burada saklanir; koprü Hero.fbx'ten olcer (sozlesme bolum 3).
/// Yalniz gorunum verisidir: oynanis bu katalogu okumaz.
/// </summary>
[CreateAssetMenu(fileName = "WeaponVisualCatalog", menuName = "TempoBlade/Asset Studio/Silah Gorsel Katalogu")]
public class WeaponVisualCatalogSO : ScriptableObject
{
    public const string ResourcePath = "AssetStudio/WeaponVisualCatalog";

    [Serializable]
    public class Entry
    {
        [Tooltip("Asset Studio kimligi (sword_fay_hatti).")]
        public string weaponId;
        public string displayName;
        [Tooltip("WeaponSO.weaponName ile birebir eslesme. Bos ise ada gore eslesmez (yalniz tur varsayilani olabilir).")]
        public string weaponName;
        public WeaponType weaponType = WeaponType.Unknown;
        [Tooltip("Acik: bu tur icin ozel eslesmesi olmayan her silah bu gorseli kullanir.")]
        public bool typeDefault;
        [Tooltip("Sag el (main) prefab'i: kok Grip noktasinda, z bicak, x kenar.")]
        public GameObject mainPrefab;
        [Tooltip("Sol el (off) prefab'i; cift silahta.")]
        public GameObject offPrefab;
        [Tooltip("Bireysel silah klip anahtari (CombatAnimationSetSO attackId).")]
        public string animationKey;
        [Range(1, 2)] public int hands = 1;
        [Range(1, 5)] public int rarity = 1;
    }

    public List<Entry> entries = new List<Entry>();

    [Header("Tur varsayilanlari")]
    [Tooltip("KAPALI (varsayilan): typeDefault bayraklari yok sayilir; yalniz weaponName'i birebir eslesen silah yeni gorseli " +
             "alir, mevcut silahlar eski kilici gostermeye devam eder. ACIK: ozel eslesmesi olmayan her silah, turunun " +
             "typeDefault girisini takar (oyundaki mevcut silahlarin gorunusu degisir).")]
    public bool applyTypeDefaults;

    [Header("Asset Studio klipleri")]
    [Tooltip("Koprünun kaydettigi hamle klipleri (yaninda .move.json olanlar). Bu klipler soket tutusuna gore uretilir; " +
             "eski Hero_Sword elde baska durdugu icin, eski kilic gorunurken oynatilmazlar (HeroWeaponSocket.BlocksClip).")]
    public List<AnimationClip> studioClips = new List<AnimationClip>();

    [Header("Kahraman soketleri (el kemigine gore yerel poz)")]
    public Vector3 rightLocalPosition;
    public Quaternion rightLocalRotation = Quaternion.identity;
    public Vector3 leftLocalPosition;
    public Quaternion leftLocalRotation = Quaternion.identity;
    [Tooltip("Koprü Hero.fbx'ten olctu mu. Kapaliyken calisma ani Hero_Sword'dan yaklasik soket kurar.")]
    public bool socketsMeasured;
    [Tooltip("Olcum notu (kaynak, tarih).")]
    public string socketNote;

    /// <summary>Dilimin katalogu (SliceRoot verir). Yalniz AstralSlice.Active iken ortak katalogun yerine gecer.</summary>
    public static WeaponVisualCatalogSO SliceOverride { get; set; }

    private static WeaponVisualCatalogSO cached;
    private static bool searched;

    /// <summary>Resources'taki katalog; yoksa null (eski kilic gorunur).</summary>
    public static WeaponVisualCatalogSO Instance
    {
        get
        {
            if (AstralSlice.Active && SliceOverride != null) return SliceOverride;
            if (cached == null && !searched)
            {
                cached = Resources.Load<WeaponVisualCatalogSO>(ResourcePath);
                searched = true;
            }
            return cached;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cached = null;
        searched = false;
        SliceOverride = null;
    }

    /// <summary>Silahin gorsel girisi: once ad eslesmesi, sonra (applyTypeDefaults aciksa) tur varsayilani; yoksa null.</summary>
    public Entry Find(WeaponSO weapon)
    {
        return Find(weapon, out _);
    }

    /// <summary>Find ile ayni; byTypeDefault eslesmenin tur varsayilanindan geldigini soyler (denetim ve rapor icin).</summary>
    public Entry Find(WeaponSO weapon, out bool byTypeDefault)
    {
        byTypeDefault = false;
        if (weapon == null) return null;
        if (!string.IsNullOrEmpty(weapon.weaponName))
        {
            for (int i = 0; i < entries.Count; i++)
            {
                Entry e = entries[i];
                if (e != null && e.mainPrefab != null && !string.IsNullOrEmpty(e.weaponName)
                    && string.Equals(e.weaponName, weapon.weaponName, StringComparison.Ordinal))
                    return e;
            }
        }
        if (!applyTypeDefaults) return null;
        Entry byType = FindTypeDefault(weapon.weaponType);
        byTypeDefault = byType != null;
        return byType;
    }

    /// <summary>Turun typeDefault bayrakli girisi (applyTypeDefaults anahtarina BAKMAZ; anahtari Find uygular).</summary>
    public Entry FindTypeDefault(WeaponType type)
    {
        if (type == WeaponType.Unknown) return null;
        for (int i = 0; i < entries.Count; i++)
        {
            Entry e = entries[i];
            if (e != null && e.typeDefault && e.weaponType == type && e.mainPrefab != null) return e;
        }
        return null;
    }

    /// <summary>Klip Asset Studio hattindan mi geldi (koprü kaydetti).</summary>
    public bool IsStudioClip(AnimationClip clip)
    {
        if (clip == null || studioClips == null) return false;
        for (int i = 0; i < studioClips.Count; i++)
            if (studioClips[i] == clip) return true;
        return false;
    }

    public Entry FindById(string weaponId)
    {
        if (string.IsNullOrEmpty(weaponId)) return null;
        for (int i = 0; i < entries.Count; i++)
            if (entries[i] != null && string.Equals(entries[i].weaponId, weaponId, StringComparison.Ordinal))
                return entries[i];
        return null;
    }
}
