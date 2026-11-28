/// <summary>Resources/"ShopStock" asseti yokken kullanilan kod varsayilan stogu.</summary>
public static class ShopStockDefaults
{
    public static ShopStockData Create()
    {
        ShopStockData d = new ShopStockData { dailySlotCount = 3 };

        d.baseEntries.Add(new ShopBaseEntry { itemId = ItemIds.HamDemir });

        string[] typeMaterials =
        {
            ItemIds.KivilcimCeligi, ItemIds.GolgeLifi, ItemIds.YankiCami, ItemIds.KizilCevher,
            ItemIds.RuhIpligi, ItemIds.DeliciKristal, ItemIds.YogunDemir, ItemIds.IkizOz
        };
        for (int i = 0; i < typeMaterials.Length; i++)
            d.dailyPool.Add(new ShopDailyEntry { itemId = typeMaterials[i], weight = 10f, minQuantity = 1, maxQuantity = 3 });

        d.dailyPool.Add(new ShopDailyEntry { itemId = ItemIds.TavlamaTasi, weight = 6f, minQuantity = 1, maxQuantity = 2 });
        d.dailyPool.Add(new ShopDailyEntry { itemId = ItemIds.UyanisOzu, weight = 1f, minQuantity = 1, maxQuantity = 1 });

        string[] rarePlaks = { "Kanatma", "Yanki", "Aclik", "Nefes", "Durus", "Okuma", "Sogukkanlilik" };
        for (int i = 0; i < rarePlaks.Length; i++)
            d.dailyPool.Add(new ShopDailyEntry { itemId = ItemIds.PlakFor(rarePlaks[i]), weight = 1.5f, minQuantity = 1, maxQuantity = 1 });

        // Stok gunu 3, 7, 11... (oyuncuya "Gun 4, 8, 12"): test Buyuk Kilic, sahip degilse.
        d.specials.Add(new ShopSpecialEntry
        {
            weaponTypeName = "Greatsword", everyNDays = 4, dayOffset = 3, onlyIfNotOwned = true, quantity = 1
        });
        // Stok gunu 2, 5, 8... (oyuncuya "Gun 3, 6, 9"): Uyanis Ozu x2.
        d.specials.Add(new ShopSpecialEntry
        {
            itemId = ItemIds.UyanisOzu, everyNDays = 3, dayOffset = 2, onlyIfNotOwned = false, quantity = 2
        });

        return d;
    }
}
