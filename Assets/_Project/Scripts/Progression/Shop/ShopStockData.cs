using System;
using System.Collections.Generic;

// Dukkan stok verisi (saf C#, UnityEngine yok). ShopStockSO bunlari serilestirir; ShopStockDefaults kod varsayilanini uretir.

/// <summary>Temel stok: her gun, sinirsiz. priceOverride 0 = katalog fiyati.</summary>
[Serializable]
public class ShopBaseEntry
{
    public string itemId;
    public int priceOverride;
}

/// <summary>Gunluk havuz girdisi: seed + gunden agirlikli secilir, sinirli adetli. priceOverride 0 = katalog fiyati.</summary>
[Serializable]
public class ShopDailyEntry
{
    public string itemId;
    public float weight = 1f;
    public int minQuantity = 1;
    public int maxQuantity = 1;
    public int priceOverride;
}

/// <summary>
/// Ozel stok: yalniz belirli stok gunlerinde gorunur. Kural: (stokGunu - dayOffset) % everyNDays == 0.
/// Kacirilan ozel, kural yeniden eslestiginde geri gelir.
/// Silah icin weaponName (kayit anahtari) ya da weaponTypeName (WeaponType adi, ornegin "Greatsword") verilir;
/// ikisi de bossa itemId esyasi satilir. priceOverride 0 = katalog / silah fiyati.
/// </summary>
[Serializable]
public class ShopSpecialEntry
{
    public string itemId;
    public string weaponName;
    public string weaponTypeName;
    public int everyNDays = 1;
    public int dayOffset;
    public bool onlyIfNotOwned = true;
    public int quantity = 1;
    public int priceOverride;
}

[Serializable]
public class ShopStockData
{
    public List<ShopBaseEntry> baseEntries = new List<ShopBaseEntry>();
    public List<ShopDailyEntry> dailyPool = new List<ShopDailyEntry>();
    public int dailySlotCount = 3;
    public List<ShopSpecialEntry> specials = new List<ShopSpecialEntry>();
}
