using System.Collections.Generic;

/// <summary>
/// Esya katalogunun kod varsayilanlari: ItemDatabaseSO asseti yokken ya da asset bir esyayi icermiyorsa kullanilir.
/// Her ItemIds sabiti + Nabiz plaklari burada tanimlidir.
/// </summary>
public static class ItemCatalogDefaults
{
    private static Dictionary<string, ItemInfo> table;
    private static List<ItemInfo> ordered;

    public static IReadOnlyList<ItemInfo> All
    {
        get { EnsureBuilt(); return ordered; }
    }

    public static bool TryGet(string id, out ItemInfo info)
    {
        EnsureBuilt();
        if (string.IsNullOrEmpty(id)) { info = null; return false; }
        return table.TryGetValue(id, out info);
    }

    private static void EnsureBuilt()
    {
        if (table != null) return;
        table = new Dictionary<string, ItemInfo>();
        ordered = new List<ItemInfo>();

        Add(ItemIds.HamDemir, "Ham Demir", "Her silahın temel ham maddesi. Kılıçların çekirdeği buradan dökülür.",
            ItemCategory.GenelMalzeme, ItemRarity.Normal, false, true, 40, 15);

        AddType(ItemIds.KivilcimCeligi, "Kıvılcım Çeliği", "Kılıcın tür malzemesi. Çakılınca kıvılcım saçar.", WeaponType.Sword);
        AddType(ItemIds.GolgeLifi, "Gölge Lifi", "Çift Bıçak'ın tür malzemesi. Işığı yutan ince lifler.", WeaponType.DualBlades);
        AddType(ItemIds.YankiCami, "Yankı Camı", "Katana'nın tür malzemesi. Vurulunca uzun uzun çınlar.", WeaponType.Katana);
        AddType(ItemIds.KizilCevher, "Kızıl Cevher", "Büyük Kılıç'ın tür malzemesi. Ağır ve hâlâ sıcak.", WeaponType.Greatsword);
        AddType(ItemIds.RuhIpligi, "Ruh İpliği", "Tırpan'ın tür malzemesi. Kesilen şeyin ardında kalan iplik.", WeaponType.Scythe);
        AddType(ItemIds.DeliciKristal, "Delici Kristal", "Mızrak'ın tür malzemesi. Ucu kendiliğinden keskin kalır.", WeaponType.Spear);
        AddType(ItemIds.YogunDemir, "Yoğun Demir", "Savaş Çekici'nin tür malzemesi. Elde tutması bile zor.", WeaponType.WarHammer);
        AddType(ItemIds.IkizOz, "İkiz Öz", "İkiz Kılıç'ın tür malzemesi. Hep çift bulunur, hep birbirini arar.", WeaponType.DualSwords);

        Add(ItemIds.TavlamaTasi, "Tavlama Taşı", "Yükseltme şansını artırır. Demirci bunu zor bulur.",
            ItemCategory.OzelMalzeme, ItemRarity.Nadir, false, true, 150, 50);
        Add(ItemIds.UyanisOzu, "Uyanış Özü", "Silahın nadirliğini bir üst basamağa taşıyan öz.",
            ItemCategory.OzelMalzeme, ItemRarity.Efsanevi, false, true, 600, 200);

        // Anahtar esyalar: benzersiz, satilamaz.
        Add(ItemIds.OrsParcasi, "Ors Parçası", "Kırık bir ahdin parçası. Bazı kapılar bununla açılır.",
            ItemCategory.Benzersiz, ItemRarity.Destansi, true, false, 0, 0);
        Add(ItemIds.SeytanBoynuzu, "Büyük Şeytan Boynuzu", "Bir zamanlar dünyayı yöneten şeyin boynuzu. Hâlâ nabız gibi atıyor.",
            ItemCategory.Benzersiz, ItemRarity.Efsanevi, true, false, 0, 0);
        Add(ItemIds.EbeveynMuhru, "Ebeveynin Mührü", "Bir ebeveynin son armağanı. Ağırlığı taşındığından fazladır.",
            ItemCategory.Benzersiz, ItemRarity.Mitik, true, false, 0, 0);

        // Nabiz plaklari: acilan token adi (PulseTokenId enum adi) ile bagli.
        AddPlak("Kivilcim", "Kıvılcım", ItemRarity.Nadir, 200);
        AddPlak("Yarik", "Yarık", ItemRarity.Nadir, 200);
        AddPlak("Patlama", "Patlama", ItemRarity.Nadir, 220);
        AddPlak("Kanatma", "Kanatma", ItemRarity.Destansi, 400);
        AddPlak("Yanki", "Yankı", ItemRarity.Destansi, 420);
        AddPlak("Aclik", "Açlık", ItemRarity.Efsanevi, 700);
        AddPlak("Nefes", "Nefes", ItemRarity.Destansi, 380);
        AddPlak("Durus", "Duruş", ItemRarity.Destansi, 380);
        AddPlak("Okuma", "Okuma", ItemRarity.Efsanevi, 650);
        AddPlak("Sogukkanlilik", "Soğukkanlılık", ItemRarity.Efsanevi, 700);
    }

    private static void AddType(string id, string name, string desc, WeaponType type)
    {
        ItemInfo info = Add(id, name, desc, ItemCategory.TurMalzemesi, ItemRarity.Nadir, false, true, 120, 45);
        info.relatedWeaponType = type;
    }

    private static void AddPlak(string tokenEnumName, string tokenDisplay, ItemRarity rarity, int buyPrice)
    {
        ItemInfo info = Add(ItemIds.PlakFor(tokenEnumName), tokenDisplay + " Plağı",
            "Nabız halkasına " + tokenDisplay + " notasını ekler. Bir kez çalınınca kalıcı olarak açılır.",
            ItemCategory.Plak, rarity, false, true, buyPrice, buyPrice / 4);
        info.unlocksTokenId = tokenEnumName;
    }

    private static ItemInfo Add(string id, string name, string desc, ItemCategory category, ItemRarity rarity,
        bool unique, bool sellable, int buy, int sell)
    {
        ItemInfo info = new ItemInfo
        {
            itemId = id,
            displayName = name,
            description = desc,
            category = category,
            rarity = rarity,
            isUnique = unique,
            sellable = sellable,
            buyPrice = buy,
            sellPrice = sell,
            relatedWeaponType = WeaponType.Unknown,
            unlocksTokenId = string.Empty
        };
        table[id] = info;
        ordered.Add(info);
        return info;
    }
}
