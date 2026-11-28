using System;
using System.Collections.Generic;

public enum ShopLayer { Base, Daily, Special }
public enum ShopOfferKind { Item, Weapon }

/// <summary>Cozulmus bir stok satiri.</summary>
public class ShopOffer
{
    /// <summary>"b0" temel, "d0".."dN" gunluk, "s0".. ozel (ozel: stock.specials indeksi). Satin alinan yuva anahtarinda kullanilir.</summary>
    public string slotId;
    public ShopLayer layer;
    public ShopOfferKind kind;
    public string itemId;
    public string weaponName;
    public int unitPrice;
    /// <summary>Bu stokta toplam adet; sinirsizde -1.</summary>
    public int totalQuantity;
    /// <summary>Kalan adet; sinirsizde -1.</summary>
    public int remainingQuantity;
    public bool isSpecial;

    public bool Unlimited { get { return remainingQuantity < 0; } }
    public bool SoldOut { get { return remainingQuantity == 0; } }
}

/// <summary>Cozucunun disaridan ihtiyac duydugu fiyat/silah aramalari (hepsi istege bagli).</summary>
public class ShopLookups
{
    public Func<string, int> ItemBuyPrice;
    public Func<string, int> ItemSellPrice;
    public Func<string, int> WeaponPrice;
    /// <summary>WeaponType adi -> silah kayit adi (bulunamazsa null).</summary>
    public Func<string, string> WeaponNameByType;
}

/// <summary>
/// Dukkan stokunu (seed, stok gunu) ciftinden belirlenimci olarak uretir. Saf C#: System.Random + acik tohum.
/// Satin alimlar yalniz kalan adedi dusurur; rastgele cekim sirasi satin alimdan etkilenmez.
/// </summary>
public static class ShopStockResolver
{
    public static List<ShopOffer> Resolve(ShopStockData stock, int seed, int stockDay,
        IList<string> purchasedSlots, ICollection<string> ownedWeaponNames, ShopLookups lookups = null)
    {
        List<ShopOffer> offers = new List<ShopOffer>();
        if (stock == null) return offers;
        if (lookups == null) lookups = new ShopLookups();

        Dictionary<string, int> bought = ParsePurchased(purchasedSlots);

        // Temel
        if (stock.baseEntries != null)
        {
            for (int i = 0; i < stock.baseEntries.Count; i++)
            {
                ShopBaseEntry e = stock.baseEntries[i];
                if (e == null || string.IsNullOrEmpty(e.itemId)) continue;
                int price = ItemPrice(lookups, e.itemId, e.priceOverride);
                if (price <= 0) continue;
                offers.Add(new ShopOffer
                {
                    slotId = "b" + i, layer = ShopLayer.Base, kind = ShopOfferKind.Item, itemId = e.itemId,
                    unitPrice = price, totalQuantity = -1, remainingQuantity = -1, isSpecial = false
                });
            }
        }

        // Gunluk: agirlikli, tekrarsiz cekim
        if (stock.dailyPool != null && stock.dailySlotCount > 0)
        {
            Random rng = new Random(MixSeed(seed, stockDay));
            List<ShopDailyEntry> pool = new List<ShopDailyEntry>();
            for (int i = 0; i < stock.dailyPool.Count; i++)
            {
                ShopDailyEntry e = stock.dailyPool[i];
                if (e != null && !string.IsNullOrEmpty(e.itemId) && e.weight > 0f)
                    pool.Add(e);
            }

            int slots = Math.Min(stock.dailySlotCount, pool.Count);
            for (int s = 0; s < slots; s++)
            {
                double total = 0.0;
                for (int i = 0; i < pool.Count; i++) total += pool[i].weight;

                double roll = rng.NextDouble() * total;
                int pick = pool.Count - 1;
                double acc = 0.0;
                for (int i = 0; i < pool.Count; i++)
                {
                    acc += pool[i].weight;
                    if (roll < acc) { pick = i; break; }
                }

                ShopDailyEntry chosen = pool[pick];
                pool.RemoveAt(pick);

                int min = Math.Max(1, chosen.minQuantity);
                int max = Math.Max(min, chosen.maxQuantity);
                int qty = min + rng.Next(max - min + 1);

                string slotId = "d" + s;
                int price = ItemPrice(lookups, chosen.itemId, chosen.priceOverride);
                if (price <= 0) continue;

                bought.TryGetValue(slotId, out int boughtCount);
                offers.Add(new ShopOffer
                {
                    slotId = slotId, layer = ShopLayer.Daily, kind = ShopOfferKind.Item, itemId = chosen.itemId,
                    unitPrice = price, totalQuantity = qty, remainingQuantity = Math.Max(0, qty - boughtCount), isSpecial = false
                });
            }
        }

        // Ozel
        if (stock.specials != null)
        {
            for (int i = 0; i < stock.specials.Count; i++)
            {
                ShopSpecialEntry e = stock.specials[i];
                if (e == null || !SpecialDayMatches(e, stockDay)) continue;

                string slotId = "s" + i;
                int qty = Math.Max(1, e.quantity);
                bought.TryGetValue(slotId, out int boughtCount);

                bool wantsWeapon = !string.IsNullOrEmpty(e.weaponName) || !string.IsNullOrEmpty(e.weaponTypeName);
                if (wantsWeapon)
                {
                    string weaponName = e.weaponName;
                    if (string.IsNullOrEmpty(weaponName) && lookups.WeaponNameByType != null)
                        weaponName = lookups.WeaponNameByType(e.weaponTypeName);
                    if (string.IsNullOrEmpty(weaponName)) continue; // silah veritabaninda yok

                    bool owned = ownedWeaponNames != null && ownedWeaponNames.Contains(weaponName);
                    if (owned && e.onlyIfNotOwned) continue;

                    int basePrice = e.priceOverride > 0 ? e.priceOverride : (lookups.WeaponPrice != null ? lookups.WeaponPrice(weaponName) : 0);
                    int price = ShopPricing.GetBuyPrice(basePrice);
                    if (price <= 0) continue;

                    offers.Add(new ShopOffer
                    {
                        slotId = slotId, layer = ShopLayer.Special, kind = ShopOfferKind.Weapon, weaponName = weaponName,
                        unitPrice = price, totalQuantity = 1,
                        remainingQuantity = owned ? 0 : Math.Max(0, 1 - boughtCount), isSpecial = true
                    });
                }
                else if (!string.IsNullOrEmpty(e.itemId))
                {
                    int price = ItemPrice(lookups, e.itemId, e.priceOverride);
                    if (price <= 0) continue;
                    offers.Add(new ShopOffer
                    {
                        slotId = slotId, layer = ShopLayer.Special, kind = ShopOfferKind.Item, itemId = e.itemId,
                        unitPrice = price, totalQuantity = qty, remainingQuantity = Math.Max(0, qty - boughtCount), isSpecial = true
                    });
                }
            }
        }

        return offers;
    }

    /// <summary>(stokGunu - dayOffset) % everyNDays == 0 (negatif kalan guvenli).</summary>
    public static bool SpecialDayMatches(ShopSpecialEntry e, int stockDay)
    {
        int n = Math.Max(1, e.everyNDays);
        int r = (stockDay - e.dayOffset) % n;
        if (r < 0) r += n;
        return r == 0;
    }

    /// <summary>
    /// Alis fiyati: katalog alis fiyati (ya da override) ShopPricing'ten gecer ve ayni esyanin satis fiyatinin
    /// kesinlikle ustunde tutulur (geri satis kari engellenir).
    /// </summary>
    private static int ItemPrice(ShopLookups lk, string itemId, int priceOverride)
    {
        int basePrice = priceOverride > 0 ? priceOverride : (lk.ItemBuyPrice != null ? lk.ItemBuyPrice(itemId) : 0);
        if (basePrice <= 0) return 0;

        int buy = ShopPricing.GetBuyPrice(basePrice);
        int sell = lk.ItemSellPrice != null ? ShopPricing.GetSellPrice(lk.ItemSellPrice(itemId)) : 0;
        if (sell > 0 && buy <= sell)
            buy = sell + 1;
        return buy;
    }

    // ----- Satin alinan yuva kayitlari: "yuvaKimligi:adet" (ornek "d1:2") -----

    public static string BuildKey(string slotId, int count)
    {
        return slotId + ":" + count;
    }

    public static Dictionary<string, int> ParsePurchased(IList<string> keys)
    {
        Dictionary<string, int> map = new Dictionary<string, int>();
        if (keys == null) return map;
        for (int i = 0; i < keys.Count; i++)
        {
            string k = keys[i];
            if (string.IsNullOrEmpty(k)) continue;
            int cut = k.LastIndexOf(':');
            if (cut <= 0 || cut >= k.Length - 1) continue;
            if (!int.TryParse(k.Substring(cut + 1), out int n) || n <= 0) continue;
            string id = k.Substring(0, cut);
            map.TryGetValue(id, out int cur);
            map[id] = cur + n;
        }
        return map;
    }

    /// <summary>Yuvanin satin alinan adedini arttirir (eski kaydi tek satirda birlestirir).</summary>
    public static void RecordPurchase(IList<string> keys, string slotId, int addCount)
    {
        if (keys == null || string.IsNullOrEmpty(slotId) || addCount <= 0) return;
        Dictionary<string, int> map = ParsePurchased(keys);
        map.TryGetValue(slotId, out int cur);

        string prefix = slotId + ":";
        for (int i = keys.Count - 1; i >= 0; i--)
        {
            if (keys[i] != null && keys[i].StartsWith(prefix, StringComparison.Ordinal))
                keys.RemoveAt(i);
        }
        keys.Add(BuildKey(slotId, cur + addCount));
    }

    /// <summary>Sistem hash'inden bagimsiz, her platformda ayni sonuc (FNV tabanli).</summary>
    public static int MixSeed(int seed, int day)
    {
        unchecked
        {
            uint h = 2166136261u;
            h = (h ^ (uint)seed) * 16777619u;
            h = (h ^ (uint)day) * 16777619u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            return (int)(h & 0x7FFFFFFFu);
        }
    }
}
