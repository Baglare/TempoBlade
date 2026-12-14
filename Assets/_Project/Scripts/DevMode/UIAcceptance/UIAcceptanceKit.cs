#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// UI-03B gorsel kabul ortami: zengin bir test profili kurar ve ana oyun ekranlarini gercek runtime bilesenleriyle acar.
/// Kopya ekran yoktur; Dukkan, Demirci, Envanter, Alti Muhur, Ayarlar ve duraklatma kendi Open yollariyla acilir.
/// Kayit guvenligi: profil degistiren her adim DevSession.Mutable kapisindan gecer (yalnız yalitilmis test oturumu);
/// gercek kayda yazan bir yol yoktur. Developer Mode "UI Kabul" kategorisi ve izole yakalama ayni yolu kullanir.
/// </summary>
public static class UIAcceptanceKit
{
    public const int SeedGold = 24000;
    public const int SeedItemCount = 9;

    /// <summary>Profil tohumu: altin, her esyadan birkac adet, tum silahlar, bir silah seviye sinirinda, Skill XP.</summary>
    public static bool Seed(out string report)
    {
        if (!DevSession.Mutable(out report)) return false;
        SaveManager save = SaveManager.Instance;
        if (save == null || save.data == null) { report = "Kayıt yöneticisi yok."; return false; }
        var notes = new List<string>();

        DevProgress.AddPersistent(ProgressionResourceType.Gold, SeedGold, out _);
        int items = 0;
        ItemDatabaseSO db = ItemDatabaseSO.Instance;
        if (db != null)
            foreach (ItemSO it in db.items)
                if (it != null && !string.IsNullOrEmpty(it.itemId) && DevProgress.AddItemPersistent(it.itemId, SeedItemCount, out _)) items++;
        notes.Add(items + " eşya ×" + SeedItemCount);

        WeaponDatabase weapons = Weapons();
        // Bugunku silah rafindakiler sahiplenilmez: Dukkan'in silah sekmesi satin alinabilir aday gostersin.
        var rack = new HashSet<string>();
        foreach (ShopOffer o in ShopDayService.GetOffers())
            if (o.kind == ShopOfferKind.Weapon && !string.IsNullOrEmpty(o.weaponName)) rack.Add(o.weaponName);
        int owned = 0;
        WeaponSO capped = null;
        if (weapons != null)
            foreach (WeaponSO w in weapons.weapons)
            {
                if (w == null) continue;
                string key = WeaponKeyResolver.KeyOf(w);
                if (!save.data.OwnsWeapon(key) && (rack.Contains(w.weaponName) || rack.Contains(key))) continue;
                if (!save.data.OwnsWeapon(key)) save.data.unlockedWeapons.Add(key);
                owned++;
                // Ikinci silah seviye sinirinda: Demirci'nin Uyandir sekmesi gercek durumdan acilsin.
                if (owned == 2) { capped = w; save.data.SetWeaponLevel(key, WeaponProgressionService.GetWeaponLevelCap(w)); }
                else if (save.data.GetWeaponLevel(key) == 0) save.data.SetWeaponLevel(key, Mathf.Min(2, WeaponProgressionService.GetWeaponLevelCap(w) - 1));
            }
        notes.Add(owned + " silah (rafta " + rack.Count + " satılık)" + (capped != null ? ", " + capped.DisplayName + " sınırda" : string.Empty));

        int[] xp = { 2600, 4200, 6100, 3300, 0, 0 };
        for (int i = 0; i < SkillTreeIds.AllTrees.Length; i++)
            if (xp[i] > 0) DevProgress.AddSkillXp(SkillTreeIds.AllTrees[i], xp[i], out _);
        notes.Add("Skill XP 4 ağaç");
        save.Save();
        report = "Kabul profili: " + string.Join(" · ", notes) + ".";
        return true;
    }

    public static WeaponDatabase Weapons()
    {
        var smith = Object.FindAnyObjectByType<BlacksmithUI>(FindObjectsInactive.Include);
        if (smith != null && smith.weaponDatabase != null) return smith.weaponDatabase;
        var stats = Object.FindAnyObjectByType<StatsPanel>(FindObjectsInactive.Include);
        return stats != null ? stats.weaponDatabase : null;
    }

    // ───────── ekranlar (gercek bilesenler) ─────────

    public static void CloseAll()
    {
        Object.FindAnyObjectByType<ShopUI>(FindObjectsInactive.Include)?.CloseShop();
        Object.FindAnyObjectByType<BlacksmithUI>(FindObjectsInactive.Include)?.CloseBlacksmith();
        var stats = Object.FindAnyObjectByType<StatsPanel>(FindObjectsInactive.Include);
        if (stats != null && stats.IsOpen) stats.ClosePanel();
        if (PauseManager.Instance != null && GamePause.IsPaused) PauseManager.Instance.ResumeGame();
    }

    /// <summary>Dukkan; tab 0 Malzemeler, 1 Silahlar. Silah sekmesinde ilk sahip olunmayan raf silahi secilir.</summary>
    public static ShopUI OpenShop(int tab)
    {
        CloseAll();
        HubManager hub = Object.FindAnyObjectByType<HubManager>();
        if (hub == null) return null;
        hub.OpenShop();
        var shop = Object.FindAnyObjectByType<ShopUI>(FindObjectsInactive.Include);
        if (shop == null) return null;
        ShopOffer pick = null;
        foreach (ShopOffer o in ShopDayService.GetOffers())
            if ((o.kind == ShopOfferKind.Weapon) == (tab == 1) && !o.SoldOut) { pick = o; break; }
        if (pick == null)
            foreach (ShopOffer o in ShopDayService.GetOffers())
                if ((o.kind == ShopOfferKind.Weapon) == (tab == 1)) { pick = o; break; }
        if (pick != null) shop.PickOffer(pick.slotId);
        return shop;
    }

    /// <summary>Demirci; tab 0 Dov, 1 Uyandir (sinirdaki silah), 2 Yemin.</summary>
    public static BlacksmithUI OpenSmith(int tab)
    {
        CloseAll();
        HubManager hub = Object.FindAnyObjectByType<HubManager>();
        if (hub == null) return null;
        hub.OpenBlacksmith();
        var smith = Object.FindAnyObjectByType<BlacksmithUI>(FindObjectsInactive.Include);
        if (smith == null) return null;
        WeaponDatabase db = Weapons();
        if (db != null)
            foreach (WeaponSO w in db.weapons)
            {
                if (w == null || !SaveManager.Instance.IsWeaponUnlocked(w)) continue;
                bool atCap = SaveManager.Instance.data.GetWeaponLevel(WeaponKeyResolver.KeyOf(w)) >= WeaponProgressionService.GetWeaponLevelCap(w);
                if ((tab == 1) == atCap) { smith.SelectWeapon(w); break; }
            }
        smith.SelectTab(tab);
        return smith;
    }

    /// <summary>Envanter; tab 0 Silahlar (bir aday secili), 1 Heybe, 2 Istatistikler.</summary>
    public static StatsPanel OpenInventory(int tab)
    {
        CloseAll();
        var stats = Object.FindAnyObjectByType<StatsPanel>(FindObjectsInactive.Include);
        if (stats == null) return null;
        typeof(StatsPanel).GetMethod("OpenPanel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(stats, null);
        stats.SelectTab(tab);
        if (tab == 0)
        {
            PlayerCombat combat = Object.FindAnyObjectByType<PlayerCombat>();
            WeaponDatabase db = Weapons();
            if (db != null)
                foreach (WeaponSO w in db.weapons)
                    if (w != null && combat != null && w != combat.currentWeapon && SaveManager.Instance.IsWeaponUnlocked(w)) { stats.ShowGhost(w); break; }
        }
        return stats;
    }

    /// <summary>Alti Muhur secici; seal &gt;= 0 ise o muhurun Perk Agaci sayfasi.</summary>
    public static void OpenSeals(int seal)
    {
        CloseAll();
        SkillTreePanel.OpenPanel(true);
        if (seal >= 0) SkillTreePanel.ShowSeal(seal);
    }

    /// <summary>P19 metal centik: eski ve yeni gorsel arasinda gecis (kayda yazilmaz).</summary>
    public static bool ToggleP19Notch()
    {
        TempoMeterV2Layer.SetP19Notch(!TempoMeterV2Layer.P19Notch);
        return TempoMeterV2Layer.P19Notch;
    }
}
#endif
