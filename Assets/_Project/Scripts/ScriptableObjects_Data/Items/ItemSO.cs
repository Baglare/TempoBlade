using UnityEngine;

public enum ItemCategory
{
    GenelMalzeme = 0,
    TurMalzemesi = 1,
    OzelMalzeme = 2,
    Benzersiz = 3,
    Plak = 4,
    Tuketilebilir = 5,
    Gorev = 6
}

public enum ItemRarity
{
    Normal = 0,
    Nadir = 1,
    Destansi = 2,
    Efsanevi = 3,
    Mitik = 4
}

/// <summary>Esya tanimi (veri). ItemDatabaseSO icinde toplanir; asset yoksa ItemCatalogDefaults kod varsayilani kullanilir.</summary>
[CreateAssetMenu(fileName = "New Item", menuName = "TempoBlade/Item")]
public class ItemSO : ScriptableObject
{
    [Header("Kimlik")]
    [Tooltip("Kayitta saklanan kimlik (ItemIds). Degistirme.")]
    public string itemId;
    public string displayName;
    [TextArea] public string description;
    public Sprite icon;

    [Header("Siniflandirma")]
    public ItemCategory category = ItemCategory.GenelMalzeme;
    public ItemRarity rarity = ItemRarity.Normal;
    [Tooltip("Benzersiz esyadan en fazla bir tane bulunur (anahtar esyalar).")]
    public bool isUnique;

    [Header("Ekonomi")]
    public bool sellable = true;
    public int buyPrice;
    public int sellPrice;

    [Header("Baglantilar")]
    [Tooltip("Tur malzemesi ise ilgili silah turu.")]
    public WeaponType relatedWeaponType = WeaponType.Unknown;
    [Tooltip("Plak ise actigi Nabiz tokeninin (PulseTokenId) enum adi.")]
    public string unlocksTokenId;
}

/// <summary>ItemSO ile ayni veri, ikonsuz (kod varsayilanlari ve UI okuma icin).</summary>
public class ItemInfo
{
    public string itemId;
    public string displayName;
    public string description;
    public ItemCategory category;
    public ItemRarity rarity;
    public bool isUnique;
    public bool sellable;
    public int buyPrice;
    public int sellPrice;
    public WeaponType relatedWeaponType;
    public string unlocksTokenId;
}
