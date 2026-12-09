using System.Collections.Generic;

/// <summary>Satilabilir envanter satiri (Sat sekmesi).</summary>
public class SellableEntry
{
    public ItemInfo info;
    public int count;
    public int unitPrice;
}

/// <summary>
/// Gun tabanli dukkan: stok cozumu, satin alma ve satis. Yalnizca SaveManager.Instance.data ve cuzdan servisi okunur/yazilir
/// (Hub'da EconomyManager/RunManager yoktur). Her islem hep-ya-da-hic; basarida tek Save.
/// </summary>
public static class ShopDayService
{
    private static SaveData Data
    {
        get { return SaveManager.Instance != null ? SaveManager.Instance.data : null; }
    }

    /// <summary>Oyuncuya gorunen gun: dayIndex + 1.</summary>
    public static int CurrentDayNumber
    {
        get
        {
            SaveData d = Data;
            return d == null ? 1 : System.Math.Max(0, d.dayIndex) + 1;
        }
    }

    /// <summary>Tuccar bugun mal getirdi mi (son run hicbir oda temizlemediyse getirmez).</summary>
    public static bool MerchantRestocked
    {
        get
        {
            SaveData d = Data;
            return d == null || d.shopStockDay >= d.dayIndex;
        }
    }

    public static ShopStockData GetStockData(out ShopStockSO asset)
    {
        asset = ShopStockSO.Load();
        return asset != null ? asset.ToData() : ShopStockDefaults.Create();
    }

    /// <summary>Bugunun stogu: esyalar ve satilan silahlar (ShopLayer.Weapon).</summary>
    public static List<ShopOffer> GetOffers()
    {
        SaveData d = Data;
        if (d == null) return new List<ShopOffer>();

        ShopStockData stock = GetStockData(out ShopStockSO asset);
        return ShopStockResolver.Resolve(stock, d.saveSeed, d.shopStockDay, d.shopPurchasedSlots, OwnedOfferNames(d, asset), BuildLookups(asset));
    }

    /// <summary>
    /// K22: teklifler silahi ic adla (stok verisi) anar, sahiplik kayitta kimlikle tutulur. Cozucuye rafta sahip olunan
    /// silahlarin teklif adlari verilir; stok assetindeki silahlar disindaki sahiplik teklifleri etkilemez.
    /// </summary>
    private static List<string> OwnedOfferNames(SaveData d, ShopStockSO asset)
    {
        var owned = new List<string>();
        if (asset == null || asset.weapons == null) return owned;
        foreach (WeaponSO w in asset.weapons)
            if (w != null && d.OwnsWeapon(WeaponKeyResolver.KeyOf(w))) owned.Add(w.weaponName);
        return owned;
    }

    /// <summary>Dukkanda satilan silah; listede yoksa null.</summary>
    public static WeaponSO FindWeapon(string weaponName)
    {
        ShopStockSO asset = ShopStockSO.Load();
        return asset != null ? asset.FindWeapon(weaponName) : null;
    }

    private static ShopLookups BuildLookups(ShopStockSO asset)
    {
        return new ShopLookups
        {
            ItemBuyPrice = id => ItemDatabaseSO.GetInfo(id).buyPrice,
            ItemSellPrice = id =>
            {
                ItemInfo info = ItemDatabaseSO.GetInfo(id);
                return info.sellable && !info.isUnique ? info.sellPrice : 0;
            },
            WeaponPrice = name =>
            {
                WeaponSO weapon = asset != null ? asset.FindWeapon(name) : null;
                return weapon != null ? weapon.price : 0;
            }
        };
    }

    /// <summary>Esya ve silahin TEK satin alma yolu: bir yuvadan 1 adet alir. Altin, stok, sahiplik hep-ya-da-hic denetlenir.</summary>
    public static bool TryBuy(string slotId, out string message)
    {
        SaveData d = Data;
        if (d == null) { message = "Kayıt yüklenmedi."; return false; }

        ShopOffer offer = null;
        List<ShopOffer> offers = GetOffers();
        for (int i = 0; i < offers.Count; i++)
        {
            if (offers[i].slotId == slotId) { offer = offers[i]; break; }
        }

        if (offer == null) { message = "Bu ürün şu an satışta değil."; return false; }
        if (offer.kind == ShopOfferKind.Weapon && offer.SoldOut) { message = "Bu silaha zaten sahipsin."; return false; }
        if (offer.SoldOut) { message = "Stok tükendi."; return false; }

        if (offer.kind == ShopOfferKind.Item && InventoryService.Persistent == null)
        {
            message = "Envanter hazır değil.";
            return false;
        }

        if (!ProgressionResourceWalletService.SpendPersistentResource(ProgressionResourceType.Gold, offer.unitPrice, false))
        {
            message = "Yeterli altın yok.";
            return false;
        }

        string label;
        if (offer.kind == ShopOfferKind.Weapon)
        {
            WeaponSO bought = FindWeapon(offer.weaponName); // teklif ancak silah bulunursa vardir
            d.unlockedWeapons.Add(WeaponKeyResolver.KeyOf(bought)); // K22: sahiplik kimlikle
            label = bought.DisplayName;
        }
        else
        {
            InventoryService.AddPersistent(offer.itemId, 1, false);
            label = ItemDatabaseSO.GetInfo(offer.itemId).displayName;
        }

        if (offer.kind == ShopOfferKind.Item && !offer.Unlimited)
            ShopStockResolver.RecordPurchase(d.shopPurchasedSlots, offer.slotId, 1);

        SaveManager.Instance.Save();
        message = label + " satın alındı. (-" + offer.unitPrice + " altın)";
        return true;
    }

    /// <summary>Satilabilir esyalar: satilabilir, benzersiz olmayan, gorev/anahtar olmayan, satis fiyati olan.</summary>
    public static List<SellableEntry> GetSellableItems()
    {
        List<SellableEntry> result = new List<SellableEntry>();
        InventoryState inv = InventoryService.Persistent;
        if (inv == null || inv.entries == null) return result;

        for (int i = 0; i < inv.entries.Count; i++)
        {
            InventoryEntry e = inv.entries[i];
            if (e == null || e.count <= 0 || string.IsNullOrEmpty(e.itemId)) continue;

            ItemInfo info = ItemDatabaseSO.GetInfo(e.itemId);
            if (!IsSellable(info)) continue;

            result.Add(new SellableEntry { info = info, count = e.count, unitPrice = ShopPricing.GetSellPrice(info.sellPrice) });
        }
        return result;
    }

    private static bool IsSellable(ItemInfo info)
    {
        return info != null && info.sellable && !info.isUnique && info.sellPrice > 0
            && info.category != ItemCategory.Benzersiz && info.category != ItemCategory.Gorev;
    }

    /// <summary>Kalici envanterden count adet satar. Yetersiz adet ya da satilamaz esyada hicbir sey degismez.</summary>
    public static bool TrySell(string itemId, int count, out string message)
    {
        SaveData d = Data;
        if (d == null) { message = "Kayıt yüklenmedi."; return false; }
        if (count <= 0) { message = "Geçersiz adet."; return false; }

        ItemInfo info = ItemDatabaseSO.GetInfo(itemId);
        if (!IsSellable(info)) { message = "Bu eşya satılamaz."; return false; }

        if (InventoryService.GetCount(itemId) < count) { message = "Yeterli eşyan yok."; return false; }

        int unit = ShopPricing.GetSellPrice(info.sellPrice);
        long total = (long)unit * count;
        if (total <= 0 || total > int.MaxValue / 2) { message = "Geçersiz fiyat."; return false; }

        if (!InventoryService.TrySpend(itemId, count, false)) { message = "Yeterli eşyan yok."; return false; }

        ProgressionResourceWalletService.AddPersistentResource(ProgressionResourceType.Gold, (int)total, false);
        SaveManager.Instance.Save();
        message = count + "x " + info.displayName + " satıldı. (+" + total + " altın)";
        return true;
    }
}
