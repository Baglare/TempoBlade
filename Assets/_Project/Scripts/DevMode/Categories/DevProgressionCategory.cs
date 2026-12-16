#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Developer Mode kategorisi: Ilerleme. Kaynaklar (kalici cuzdan, kosu bankasi), envanter, Skill XP, Demirci (normal zar /
/// sabit zar / yalniz onizleme), silahlarin ekonomi gorunumu ve yemin durumu (salt okunur; duzenleme Karakter'de),
/// Muhurdar armaganlari, olculen kosu ekonomisi. Degisiklikler DevProgress / DevSmith uzerinden ve yalniz test oturumunda.
/// </summary>
public sealed class DevProgressionCategory : DevCategory
{
    public override string Title => "İlerleme";

    private int tab;
    private int amount = 100;
    private string amountText = "100";
    private string itemFilter = "";
    private Vector2 itemScroll, weaponScroll, boonScroll;
    private int itemSel = -1, weaponSel = -1, boonSel = -1;
    private List<ItemInfo> items;
    private int stones;
    private int smithMode = (int)DevSmithMode.Onizleme;
    private float customRoll = 0.5f;
    private string weaponFilter = "", boonFilter = "";
    private int boonRarity;
    private string seedText = "12345";

    public override void AlwaysTick() => DevEconomyMeter.Tick();

    public override void Draw()
    {
        DevGui.Title("İlerleme");
        DevGui.Note(DevSession.IsTest ? "Test oturumu: değişiklikler yalıtılmış test profiline yazılır."
                                      : "İnceleme: yalnız okunur. Değişiklik için Genel > Test oturumuna geç.");
        tab = DevGui.Tabs(tab, "Kaynaklar", "Envanter", "Skill XP", "Demirci", "Silahlar / Yemin", "Mühürdar", "Ölçülen ekonomi");
        switch (tab)
        {
            case 0: DrawResources(); break;
            case 1: DrawInventory(); break;
            case 2: DrawSkillXp(); break;
            case 3: DrawSmith(); break;
            case 4: DrawWeapons(); break;
            case 5: DrawBoons(); break;
            case 6: DrawEconomy(); break;
        }
    }

    private static string I(int v) => v.ToString(CultureInfo.InvariantCulture);

    private void AmountField()
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label("Miktar:", DevGui.Small, GUILayout.Width(60));
        amountText = GUILayout.TextField(amountText, DevGui.Field, GUILayout.Width(80));
        if (int.TryParse(amountText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) amount = v;
        foreach (int q in new[] { 10, 100, 1000 })
            if (DevGui.Btn(I(q), 50)) { amount = q; amountText = I(q); }
        GUILayout.EndHorizontal();
    }

    // ───────────────────────── kaynaklar ─────────────────────────

    private void DrawResources()
    {
        AmountField();
        DevGui.Sec("Kalıcı cüzdan (SaveData.persistentResourceWallet)");
        bool save = SaveManager.Instance != null && SaveManager.Instance.data != null;
        if (!save) DevGui.Note("Kayıt yöneticisi yok.");
        foreach (ProgressionResourceType t in DevProgress.ResourceTypes)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(DevProgress.ResourceName(t), DevGui.Small, GUILayout.Width(170));
            GUILayout.Label(save ? I(ProgressionResourceWalletService.GetPersistentAmount(t)) : "—", DevGui.Body, GUILayout.Width(80));
            if (DevGui.MutBtn("+" + amount, 80)) DevGui.Result(DevProgress.AddPersistent(t, amount, out string a), a);
            if (DevGui.MutBtn("−" + amount, 80)) DevGui.Result(DevProgress.AddPersistent(t, -amount, out string b), b);
            GUILayout.EndHorizontal();
        }
        if (save) DevGui.Row("Eski altın aynası (totalGold)", I(SaveManager.Instance.data.totalGold));

        DevGui.Sec("Koşu bankası (RunManager; koşu sonunda kalıcıya yatar)");
        RunManager run = RunManager.Instance;
        if (run == null) { DevGui.Note("RunManager yok: koşu bankası koşu başlayınca (Gameplay) oluşur."); return; }
        RunResourceBankState bank = run.GetRunResourceBank();
        DevGui.Row("Yatırıldı mı", bank.wasDepositedThisRun ? "evet (koşu bitti)" : "hayır");
        DevGui.Row("EconomyManager.runGold", EconomyManager.Instance != null ? I(EconomyManager.Instance.runGold) : "—");
        foreach (ProgressionResourceType t in DevProgress.ResourceTypes)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(DevProgress.ResourceName(t), DevGui.Small, GUILayout.Width(170));
            GUILayout.Label(I(bank.GetAmount(t)), DevGui.Body, GUILayout.Width(80));
            if (DevGui.MutBtn("+" + amount, 80)) DevGui.Result(DevProgress.AddRunBank(t, amount, out string a), a);
            GUILayout.EndHorizontal();
        }
        DevGui.Note("Bankadan harcama yolu oyunda yoktur; bu yüzden yalnız ekleme var.");
    }

    // ───────────────────────── envanter ─────────────────────────

    private void DrawInventory()
    {
        if (items == null) items = new List<ItemInfo>(ItemDatabaseSO.AllKnown());
        AmountField();
        DevGui.Sec("Eşya kataloğu (ItemDatabaseSO + kod varsayılanları)");
        itemSel = DevGui.Picker(items, x => x.displayName + "  [" + x.itemId + "]  kalıcı " + InventoryService.GetCount(x.itemId)
                                         + (InventoryService.Run != null ? " / koşu " + InventoryService.Run.GetCount(x.itemId) : ""),
            ref itemFilter, ref itemScroll, itemSel, 170f);
        if (itemSel >= 0 && itemSel < items.Count)
        {
            ItemInfo it = items[itemSel];
            DevGui.BeginBox();
            DevGui.Row("Eşya", it.displayName + " (" + it.itemId + ")");
            DevGui.Row("Tür / nadirlik", it.category + " / " + it.rarity + (it.isUnique ? " · benzersiz (anahtar)" : ""));
            DevGui.Row("Fiyat (al/sat)", I(ShopPricing.GetBuyPrice(it.buyPrice)) + " / " + (it.sellable ? I(ShopPricing.GetSellPrice(it.sellPrice)) : "satılmaz"));
            DevGui.Row("Kalıcı / koşu", I(InventoryService.GetCount(it.itemId)) + " / " + (InventoryService.Run != null ? I(InventoryService.Run.GetCount(it.itemId)) : "koşu yok"));
            GUILayout.BeginHorizontal();
            int n = Mathf.Max(1, Mathf.Abs(amount));
            if (DevGui.MutBtn("Kalıcıya +" + n)) DevGui.Result(DevProgress.AddItemPersistent(it.itemId, n, out string a), a);
            if (DevGui.MutBtn("Kalıcıdan −" + n)) DevGui.Result(DevProgress.AddItemPersistent(it.itemId, -n, out string b), b);
            if (DevGui.MutBtn("Koşuya +" + n)) DevGui.Result(DevProgress.AddItemRun(it.itemId, n, out string c), c);
            GUILayout.EndHorizontal();
            DevGui.EndBox();
        }
        DevGui.Sec("Kalıcı envanter");
        DrawInv(InventoryService.Persistent);
        DevGui.Sec("Koşu envanteri (koşu sonunda kalıcıya aktarılır)");
        DrawInv(InventoryService.Run);
        if (EconomyManager.Instance != null && !EconomyManager.Instance.RunLootSnapshot.IsEmpty)
        {
            DevGui.Sec("Son biten koşunun ganimeti (rapor görüntüsü)");
            DrawInv(EconomyManager.Instance.RunLootSnapshot);
        }
    }

    private static void DrawInv(InventoryState inv)
    {
        if (inv == null) { DevGui.Note("Yok."); return; }
        if (inv.IsEmpty) { DevGui.Note("Boş."); return; }
        foreach (InventoryEntry e in inv.entries)
            if (e != null && e.count > 0) DevGui.Row(ItemDatabaseSO.GetInfo(e.itemId).displayName, I(e.count) + "  [" + e.itemId + "]");
    }

    // ───────────────────────── skill XP ─────────────────────────

    private void DrawSkillXp()
    {
        SkillTreeManager m = SkillTreeManager.Instance;
        if (m == null) { DevGui.Note("SkillTreeManager yok."); return; }
        AmountField();
        DevGui.Sec("Ağaçlar (kalıcı; form ağaçları ortak havuzdur)");
        foreach (string tree in SkillTreeIds.AllTrees)
        {
            int lv = m.GetLevel(tree), xp = m.GetXp(tree);
            GUILayout.BeginHorizontal();
            GUILayout.Label(SkillTreeIds.TreeDisplayName(tree), DevGui.Small, GUILayout.Width(120));
            GUILayout.Label("sv " + lv + " · " + xp + " / " + SkillXpCurve.NextLevelXp(lv) + " XP · puan " + m.GetAvailablePoints(tree) + "/" + m.GetTotalPoints(tree),
                DevGui.Body, GUILayout.Width(260));
            if (DevGui.MutBtn("+" + amount, 70)) DevGui.Result(DevProgress.AddSkillXp(tree, amount, out string a), a);
            if (DevGui.MutBtn("−" + amount, 70)) DevGui.Result(DevProgress.AddSkillXp(tree, -amount, out string b), b);
            if (DevGui.MutBtn("Sonraki sv", 80)) DevGui.Result(DevProgress.AddSkillXp(tree, Mathf.Max(1, SkillXpCurve.NextLevelXp(lv) - xp), out string c), c);
            GUILayout.EndHorizontal();
        }
        DevGui.Note("Ekleme SkillTreeRules.AddXp'ten geçer: eksi XP seviye tabanının altına inmez, azami seviyede durur. Perk düzenleme Karakter kategorisinde.");

        DevGui.Sec("Bu koşunun XP defteri (SkillXpLedger, salt okunur)");
        SkillRunReport rep = m.BuildRunReport();
        foreach (TreeRunStats s in rep.trees)
            DevGui.Row(SkillTreeIds.TreeDisplayName(s.treeId), "brüt +" + s.grossPositive + " · ceza " + s.nominalPenalty + " (gerçek kayıp " + s.actuallyLost
                       + ") · net " + s.net + " · +" + s.levelsGained + " sv · başarı " + s.successCount + "/" + (s.successCount + s.failureCount));
        DevGui.Row("İkincil olgu", I(rep.secondaryFacts));
        if (rep.kindXp.Count > 0)
        {
            var sb = new System.Text.StringBuilder();
            foreach (FactKindXp k in rep.kindXp) sb.Append(k.kind).Append(" +").Append(k.gained).Append(k.penalty > 0 ? " −" + k.penalty : "").Append("   ");
            GUILayout.Label(sb.ToString(), DevGui.Small);
        }
    }

    // ───────────────────────── demirci ─────────────────────────

    private WeaponSO PickWeapon(List<WeaponSO> weapons, float height)
    {
        weaponSel = DevGui.Picker(weapons, w => w.name + "  · +" + (SaveManager.Instance != null ? SaveManager.Instance.data.GetWeaponLevel(WeaponKeyResolver.KeyOf(w)) : 0)
                                             + " " + WeaponRarityRules.GetDisplayName(WeaponProgressionService.GetWeaponRarity(w))
                                             + (SaveManager.Instance != null && SaveManager.Instance.IsWeaponUnlocked(w) ? "" : " (sahip değil)"),
            ref weaponFilter, ref weaponScroll, weaponSel, height);
        return weaponSel >= 0 && weaponSel < weapons.Count ? weapons[weaponSel] : null;
    }

    private void DrawSmith()
    {
        List<WeaponSO> weapons = DevSmith.Weapons();
        if (weapons.Count == 0) { DevGui.Note("Silah veritabanı bulunamadı (sahnede PlayerCombat/BlacksmithUI yok ve bellekte WeaponDatabase yüklü değil)."); return; }
        if (SaveManager.Instance == null) { DevGui.Note("Kayıt yöneticisi yok."); return; }
        WeaponSO w = PickWeapon(weapons, 130f);
        if (w == null) { DevGui.Note("Bir silah seç."); return; }

        GUILayout.BeginHorizontal();
        GUILayout.Label("Tavlama Taşı:", DevGui.Small, GUILayout.Width(90));
        if (DevGui.Btn("−", 26)) stones = Mathf.Max(0, stones - 1);
        GUILayout.Label(I(stones), DevGui.Body, GUILayout.Width(26));
        if (DevGui.Btn("+", 26)) stones++;
        GUILayout.EndHorizontal();

        GUILayout.Label("Deneme yöntemi   /   Önizleme kaynak harcamaz", DevGui.Small);
        smithMode = DevGui.Tabs(smithMode, "Normal zar (gerçek)", "Sabit zar (gerçek, test)", "Yalnız önizleme");
        if (smithMode == (int)DevSmithMode.SabitZar)
            customRoll = DevGui.MutSlider("Zar [0, 1)", customRoll, 0f, DevSmithDice.MaxRoll);
        else if (smithMode == (int)DevSmithMode.Onizleme)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Örnek zar", DevGui.Small, GUILayout.Width(170));
            customRoll = GUILayout.HorizontalSlider(customRoll, 0f, DevSmithDice.MaxRoll, GUILayout.MinWidth(120));
            GUILayout.Label(customRoll.ToString("0.000", CultureInfo.InvariantCulture), DevGui.Body, GUILayout.Width(60));
            GUILayout.EndHorizontal();
        }

        // Onizleme her kipte gosterilir (yalniz okur).
        DevSmith.Preview p = DevSmith.BuildPreview(w, stones, smithMode == (int)DevSmithMode.Normal ? (float?)null : customRoll);
        WeaponUpgradeAttempt a = p.attempt;
        DevGui.BeginBox();
        DevGui.Row("Sıradaki işlem", a.action == WeaponNextAction.LevelUp ? "Seviye +" + a.currentLevel + " → +" + a.targetLevel
                                  : a.action == WeaponNextAction.Awaken ? "Uyandırma " + WeaponRarityRules.GetDisplayName(a.rarity) + " → " + WeaponRarityRules.GetDisplayName(a.targetRarity)
                                  : "Yok (en yüksek)");
        if (a.action != WeaponNextAction.Maxed)
        {
            DevGui.Row("Bedel", a.totalCost.gold + " altın" + CostItems(a.totalCost));
            DevGui.Row("Şans", "taban %" + (a.baseChance * 100f).ToString("0.#") + " → etkin %" + (a.successRate * 100f).ToString("0.#")
                              + " (taş " + a.stonesCommitted + "/" + a.stonesNeeded + " gerekli, eldeki " + a.stonesOwned + "; Demirci bonusu %"
                              + (IliskiRules.SmithSuccessBonus(SaveManager.Instance.data.iliski) * 100f).ToString("0") + ")");
            DevGui.Row("Başarısızlıkta", FailureText(a.failure));
            DevGui.Row("Ödenebilir", a.canAfford ? "evet" : "hayır · eksik altın " + a.missingGold + Missing(a));
            foreach (DevSmithOutcome o in p.outcomes)
                DevGui.Row("  %" + (o.chance * 100f).ToString("0.#"), DevSmith.OutcomeLabel(o) + " → +" + o.level + " " + WeaponRarityRules.GetDisplayName(o.rarity));
            if (p.atRoll.HasValue)
            {
                DevGui.Sec("Sonuç önizlemesi   /   İşlem yapılmadı");
                DevGui.Row("Zar " + customRoll.ToString("0.000", CultureInfo.InvariantCulture) + " ile", DevSmith.OutcomeLabel(p.atRoll.Value)
                           + " → +" + p.atRoll.Value.level + " " + WeaponRarityRules.GetDisplayName(p.atRoll.Value.rarity));
            }
        }
        if (p.note.Length > 0) DevGui.Note(p.note);
        DevGui.EndBox();

        if (smithMode == (int)DevSmithMode.Onizleme)
            DevGui.Note("Yalnız önizleme: saf kurallarla (WeaponUpgradeRules) hesaplandı; altın, malzeme, seviye ve kayıt değişmedi.");
        else if (smithMode == (int)DevSmithMode.Normal)
        {
            if (DevGui.MutBtn("Gerçek işlemi yap (oyunun zarı)")) { DevSmith.Execute(w, stones, null, out string r); DevGui.Result(r.Length == 0, r); }
        }
        else
        {
            GUILayout.BeginHorizontal();
            if (DevGui.MutBtn("Bu zarla gerçek işlem")) { DevSmith.Execute(w, stones, customRoll, out string r); DevGui.Result(r.Length == 0, r); }
            if (DevGui.MutBtn("Başarıyı zorla")) { DevSmith.ExecuteForcing(w, stones, true, out string r); DevGui.Result(r.Length == 0, r); }
            if (DevGui.MutBtn("Başarısızlığı zorla")) { DevSmith.ExecuteForcing(w, stones, false, out string r); DevGui.Result(r.Length == 0, r); }
            GUILayout.EndHorizontal();
            DevGui.Note("Sabit zar: oyunun gerçek işlemi çağrılır, yalnız zar önceden verilir (WeaponProgressionService.DevNextRoll, tek kullanımlık). Malzeme gerçekten harcanır.");
        }
        if (DevSmith.LastResult.Length > 0) GUILayout.Label("Son: " + DevSmith.LastResult, DevGui.Small);
    }

    private static string FailureText(WeaponFailureConsequence f)
    {
        switch (f)
        {
            case WeaponFailureConsequence.MaterialsAndLevel: return "malzeme gider + 1 seviye düşer (nadirlik tabanının altına inmez)";
            case WeaponFailureConsequence.MaterialsKeepRarity: return "malzeme gider, nadirlik düşmez";
            default: return "yalnız malzeme gider";
        }
    }

    private static string ActionText(WeaponNextAction a) =>
        a == WeaponNextAction.LevelUp ? "seviye yükseltme" : a == WeaponNextAction.Awaken ? "uyandırma (Örs Parçası gerekir)" : "en yüksek gelişim";

    private static string OfferText(SealBoonRun.Offer o)
    {
        switch (o)
        {
            case SealBoonRun.Offer.Seal: return "Mühür";
            case SealBoonRun.Offer.Deepen: return "Derinleştirme";
            case SealBoonRun.Offer.Gold: return "Altın";
            case SealBoonRun.Offer.Breath: return "Nefes";
            default: return "Ön-Tempo";
        }
    }

    private static string CostItems(WeaponUpgradeCost c)
    {
        var sb = new System.Text.StringBuilder();
        foreach (ItemCostLine l in c.items) sb.Append(" + ").Append(l.count).Append(' ').Append(ItemDatabaseSO.GetInfo(l.itemId).displayName);
        return sb.ToString();
    }

    private static string Missing(WeaponUpgradeAttempt a)
    {
        var sb = new System.Text.StringBuilder();
        foreach (ItemCostLine l in a.missingItems) sb.Append(", ").Append(l.count).Append(' ').Append(ItemDatabaseSO.GetInfo(l.itemId).displayName);
        return sb.ToString();
    }

    // ───────────────────────── silahlar / yemin ─────────────────────────

    private void DrawWeapons()
    {
        List<WeaponSO> weapons = DevSmith.Weapons();
        if (weapons.Count == 0 || SaveManager.Instance == null) { DevGui.Note("Silah veritabanı ya da kayıt yok."); return; }
        DevGui.Note("Salt okunur ekonomi görünümü. Seviye, nadirlik ve yemin düzenleme Karakter kategorisindedir.");
        SaveData d = SaveManager.Instance.data;
        foreach (WeaponSO w in weapons)
        {
            string key = WeaponKeyResolver.KeyOf(w);
            WeaponRarity r = WeaponProgressionService.GetWeaponRarity(w);
            int lv = d.GetWeaponLevel(key);
            WeaponProgressionEntry e = d.weaponProgressionState != null ? d.weaponProgressionState.FindEntry(key) : null;
            DevGui.BeginBox();
            GUILayout.Label(w.name + "  [" + key + "]" + (SaveManager.Instance.IsWeaponUnlocked(w) ? "" : "  · sahip değil"), DevGui.Section);
            DevGui.Row("Seviye / nadirlik", "+" + lv + " " + WeaponRarityRules.GetDisplayName(r) + " (tavan +" + WeaponRarityRules.GetLevelCap(r) + ", taban +" + WeaponRarityRules.GetLevelFloor(r) + ")");
            DevGui.Row("Sıradaki", ActionText(WeaponUpgradeRules.GetNextAction(lv, r)) + (e != null ? " · en yüksek +" + e.highestUpgradeLevel + " · başarısız " + e.failureCount : ""));
            string oath = WeaponProgressionService.GetActiveOathId(w);
            DevGui.Row("Yemin", (WeaponProgressionService.IsOathSelectionAvailable(w) ? "açık" : "kilitli (Efsanevi gerekir)")
                               + " · seçili: " + (oath.Length > 0 ? oath : "yok")
                               + (WeaponProgressionService.HasRetiredOath(w) ? " · kayıtta eski kit yemini (uygulanmaz): " + WeaponProgressionService.GetOathId(w) : "")
                               + " · değiştirme " + WeaponUpgradeRules.OathChangeGold + " altın");
            DevGui.EndBox();
        }
    }

    // ───────────────────────── muhurdar ─────────────────────────

    private void DrawBoons()
    {
        DevGui.Sec("Olgunluk (koşu içi; Mühürdar başına 0–" + SealBoonRun.MaxMaturity + ")");
        for (int k = 0; k < SealBoonCatalog.KeeperNames.Length; k++)
            DevGui.Row(SealBoonCatalog.KeeperNames[k], I(SealBoonRun.Maturity((Sealkeeper)k)));
        DevGui.Note("Olgunluk salt okunur: oyunda yazan tek yol kapı seçimidir (SealBoonRun.OnDoorChosen; armağan alınca sıfırlanır). Ayrı bir yazma API'si yok.");

        DevGui.Sec("Sahip olunan armağanlar");
        if (SealBoonRun.Owned.Count == 0) DevGui.Note("Yok.");
        foreach (KeyValuePair<BoonId, BoonRarity> kv in SealBoonRun.Owned)
        {
            BoonDef d = SealBoonCatalog.Get(kv.Key);
            GUILayout.BeginHorizontal();
            GUILayout.Label((d != null ? d.name + " · " + SealBoonCatalog.KeeperNames[(int)d.keeper] : kv.Key.ToString()) + " · " + SealBoonCatalog.RarityLabel(d, kv.Value), DevGui.Body);
            if (d != null && SealOfferRules.CanDeepen(d, kv.Value) && DevGui.MutBtn("Derinleştir", 90)) DevGui.Result(DevProgress.DeepenBoon(kv.Key, out string r), r);
            GUILayout.EndHorizontal();
        }

        DevGui.Sec("Kapı teklifleri (bu odanın kapıları)");
        if (SealBoonRun.Doors.Count == 0) DevGui.Note("Dağıtılmış kapı yok (oda temizlenince dağıtılır).");
        foreach (KeyValuePair<RewardDoor, SealBoonRun.DoorInfo> kv in SealBoonRun.Doors)
        {
            SealBoonRun.DoorInfo i = kv.Value;
            BoonDef d = i.offer == SealBoonRun.Offer.Seal || i.offer == SealBoonRun.Offer.Deepen ? SealBoonCatalog.Get(i.boon) : null;
            DevGui.Row(kv.Key != null ? kv.Key.name : "?", OfferText(i.offer) + (d != null ? " · " + d.name + " · " + SealBoonCatalog.RarityLabel(d, i.rarity) : "")
                       + " · görüş T" + i.vision + (i.nextElite ? " · sonraki odada elit" : ""));
        }
        DevGui.Row("Görüş kademesi", "T" + SealBoonRun.VisionTier);

        DevGui.Sec("Armağan ver (test oturumu)");
        var defs = new List<BoonDef>(SealBoonCatalog.All);
        boonSel = DevGui.Picker(defs, d => d.name + " · " + SealBoonCatalog.KeeperNames[(int)d.keeper] + (d.IsTwin ? " · ikiz" : "") + (SealBoonRun.Has(d.id) ? " (var)" : ""),
            ref boonFilter, ref boonScroll, boonSel, 120f);
        boonRarity = DevGui.Tabs(boonRarity, SealBoonCatalog.RarityNames);
        GUILayout.BeginHorizontal();
        if (boonSel >= 0 && boonSel < defs.Count && DevGui.MutBtn("Ver (SealBoonRun.Grant)"))
            DevGui.Result(DevProgress.GrantBoon(defs[boonSel].id, (BoonRarity)boonRarity, out string r), r);
        if (DevGui.MutBtn("Koşunun Mühürdar durumunu sıfırla")) DevGui.Result(DevProgress.ResetBoons(out string r2), r2);
        GUILayout.EndHorizontal();
        if (boonSel >= 0 && boonSel < defs.Count) DevGui.Note(SealBoonCatalog.Describe(defs[boonSel], (BoonRarity)boonRarity));

        GUILayout.BeginHorizontal();
        GUILayout.Label("Kapı zarı tohumu:", DevGui.Small, GUILayout.Width(110));
        seedText = GUILayout.TextField(seedText, DevGui.Field, GUILayout.Width(90));
        if (int.TryParse(seedText, out int seed) && DevGui.MutBtn("Tohumla (SeedForTest)", 160)) DevGui.Result(DevProgress.SeedBoonDoors(seed, out string r3), r3);
        GUILayout.EndHorizontal();
        DevGui.Note("Tohum yalnız sonraki kapı tekliflerini (Mühürdar ve nadirlik zarı) tekrarlanabilir yapar; yeni koşu (ResetRun) normal zara döner.");
    }

    // ───────────────────────── olculen ekonomi ─────────────────────────

    private void DrawEconomy()
    {
        DevGui.Note("S05: ekonomi değerleri değişmez, yalnız ölçülür. Oda başına koşu bankası artışı ve koşu envanterine giren eşya; bir oda, başlangıcından sonraki odanın başlangıcına kadar sayılır (kapıdan seçilen altın, sonraki oda temizlenince o odaya yazılır). Normal oyunda da ölçer.");
        DevEconomyLedger L = DevEconomyMeter.Ledger;
        int gold = System.Array.IndexOf(DevProgress.ResourceTypes, ProgressionResourceType.Gold);
        if (L.Rooms.Count == 0) DevGui.Note("Bu koşuda henüz ölçülen oda yok (koşu başlayınca dolar).");
        else
        {
            DevGui.Sec("Bu koşu");
            DevGui.Row("Koşu toplamı", "altın " + L.Total(gold) + " · oda " + L.Rooms.Count);
            DevGui.Row("Oda başına altın", "ortalama " + DevGui.F(L.Average(gold, true), "0.#") + " · boss hariç " + DevGui.F(L.Average(gold, false), "0.#"));
            DrawRooms(L.Rooms, L.Current);
        }
        if (L.PreviousRooms.Count > 0)
        {
            DevGui.Sec("Önceki koşu");
            int t = 0;
            foreach (DevEconomyLedger.Room r in L.PreviousRooms) t += r.gained[gold];
            DevGui.Row("Toplam altın", t + " · oda " + L.PreviousRooms.Count + " · ortalama " + (t / (float)L.PreviousRooms.Count).ToString("0.#"));
            DrawRooms(L.PreviousRooms, null);
        }
    }

    private static void DrawRooms(List<DevEconomyLedger.Room> rooms, DevEconomyLedger.Room current)
    {
        foreach (DevEconomyLedger.Room r in rooms)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < DevProgress.ResourceTypes.Length; i++)
                if (r.gained[i] != 0) sb.Append(DevProgress.ResourceName(DevProgress.ResourceTypes[i])).Append(' ').Append(r.gained[i] > 0 ? "+" : "").Append(r.gained[i]).Append("  ");
            if (r.items != 0) sb.Append("eşya +").Append(r.items);
            GUILayout.Label((r.index + 1) + ". " + r.room + (r.boss ? " [boss]" : "") + (r == current ? " (sürüyor)" : "") + " — " + (sb.Length > 0 ? sb.ToString() : "kazanç yok"), DevGui.Mono);
        }
    }
}
#endif
