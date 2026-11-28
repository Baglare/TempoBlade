using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dukkan stok verisi. Resources/"ShopStock" altindan yuklenir; asset yoksa ShopStockDefaults kod varsayilani kullanilir.
/// Cozum mantigi saf C#'tadir (ShopStockResolver); bu asset yalniz veriyi tasir.
/// </summary>
[CreateAssetMenu(fileName = "ShopStock", menuName = "TempoBlade/Shop Stock")]
public class ShopStockSO : ScriptableObject
{
    public const string ResourcePath = "ShopStock";

    [Header("Temel stok (her gun, sinirsiz)")]
    public List<ShopBaseEntry> baseEntries = new List<ShopBaseEntry>();

    [Header("Gunluk stok (seed + gunden belirlenimci cekim)")]
    public List<ShopDailyEntry> dailyPool = new List<ShopDailyEntry>();
    [Min(0)] public int dailySlotCount = 3;

    [Header("Ozel stok (belirli gunlerde)")]
    public List<ShopSpecialAuthoring> specials = new List<ShopSpecialAuthoring>();

    /// <summary>Resources'tan yuklenen asset; yoksa null.</summary>
    public static ShopStockSO Load()
    {
        return Resources.Load<ShopStockSO>(ResourcePath);
    }

    /// <summary>Saf C# stok verisine cevirir (silah referanslari ada indirgenir).</summary>
    public ShopStockData ToData()
    {
        ShopStockData d = new ShopStockData
        {
            baseEntries = baseEntries != null ? new List<ShopBaseEntry>(baseEntries) : new List<ShopBaseEntry>(),
            dailyPool = dailyPool != null ? new List<ShopDailyEntry>(dailyPool) : new List<ShopDailyEntry>(),
            dailySlotCount = dailySlotCount,
            specials = new List<ShopSpecialEntry>()
        };

        if (specials != null)
        {
            for (int i = 0; i < specials.Count; i++)
            {
                ShopSpecialAuthoring s = specials[i];
                if (s == null) { d.specials.Add(null); continue; } // indeks (yuva kimligi) kaymasin
                d.specials.Add(s.ToEntry());
            }
        }
        return d;
    }

    /// <summary>Asset'in referans verdigi silahlar (fiyat/ad aramasi icin).</summary>
    public void CollectWeapons(List<WeaponSO> into)
    {
        if (into == null || specials == null) return;
        for (int i = 0; i < specials.Count; i++)
        {
            if (specials[i] != null && specials[i].weapon != null && !into.Contains(specials[i].weapon))
                into.Add(specials[i].weapon);
        }
    }
}

/// <summary>Ozel stok girdisi (inspector): silah referansi ya da silah turu ya da esya.</summary>
[Serializable]
public class ShopSpecialAuthoring
{
    [Tooltip("Silah satilacaksa: dogrudan silah. Bos ise Weapon Type'a bakilir.")]
    public WeaponSO weapon;
    [Tooltip("Silah referansi bossa: bu turdeki ilk silah (silah veritabanindan) secilir.")]
    public WeaponType weaponType = WeaponType.Unknown;
    [Tooltip("Silah degil esya satilacaksa esya kimligi (ItemIds).")]
    public string itemId;
    [Min(1)] public int everyNDays = 4;
    [Tooltip("Kural: (stokGunu - dayOffset) % everyNDays == 0. stokGunu oyuncuya gorunen gunden 1 eksiktir.")]
    public int dayOffset;
    [Tooltip("Silah icin: oyuncu zaten sahipse gosterme.")]
    public bool onlyIfNotOwned = true;
    [Min(1)] public int quantity = 1;
    [Tooltip("0 = katalog / silah fiyati")]
    public int priceOverride;

    public ShopSpecialEntry ToEntry()
    {
        return new ShopSpecialEntry
        {
            itemId = itemId,
            weaponName = weapon != null ? weapon.weaponName : null,
            weaponTypeName = weapon == null && weaponType != WeaponType.Unknown ? weaponType.ToString() : null,
            everyNDays = everyNDays,
            dayOffset = dayOffset,
            onlyIfNotOwned = onlyIfNotOwned,
            quantity = quantity,
            priceOverride = priceOverride
        };
    }
}
