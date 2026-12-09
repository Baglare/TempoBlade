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

    [Header("Silahlar (her gun; satilan silahlarin tek listesi)")]
    public List<WeaponSO> weapons = new List<WeaponSO>();

    [Header("Ozel stok (belirli gunlerde, yalniz esya)")]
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

        if (weapons != null)
            foreach (WeaponSO w in weapons)
                if (w != null) d.weaponNames.Add(w.weaponName);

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

    /// <summary>
    /// Satilik silah: teklif adi (ic ad; ShopOffer.weaponName) ile, bulunamazsa kayit anahtari (kimlik, K22) ile. Yoksa null.
    /// </summary>
    public WeaponSO FindWeapon(string weaponName)
    {
        if (weapons == null || string.IsNullOrEmpty(weaponName)) return null;
        WeaponSO byName = weapons.Find(w => w != null && w.weaponName == weaponName);
        if (byName != null) return byName;
        string id = WeaponKeyResolver.Resolve(weaponName);
        return weapons.Find(w => w != null && WeaponKeyResolver.KeyOf(w) == id);
    }
}

/// <summary>Ozel stok girdisi (inspector): belirli gunlerde satilan esya.</summary>
[Serializable]
public class ShopSpecialAuthoring
{
    [Tooltip("Esya kimligi (ItemIds).")]
    public string itemId;
    [Min(1)] public int everyNDays = 4;
    [Tooltip("Kural: (stokGunu - dayOffset) % everyNDays == 0. stokGunu oyuncuya gorunen gunden 1 eksiktir.")]
    public int dayOffset;
    [Min(1)] public int quantity = 1;
    [Tooltip("0 = katalog fiyati")]
    public int priceOverride;

    public ShopSpecialEntry ToEntry()
    {
        return new ShopSpecialEntry
        {
            itemId = itemId,
            everyNDays = everyNDays,
            dayOffset = dayOffset,
            quantity = quantity,
            priceOverride = priceOverride
        };
    }
}
