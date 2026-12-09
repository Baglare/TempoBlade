using System;
using System.Collections.Generic;

/// <summary>
/// Kayit surum gecisleri (saf C#; bir SaveData uzerinde calisir, dosya/Unity cagrisi yapmaz). v2'den eski kayit tasinmaz.
/// Apply tekrar calistirilsa ikinci seferde hicbir seyi degistirmez (adimlarin hepsi kendi basina idempotenttir).
/// Donen metinler oyuncuya gosterilecek bildirimlerdir; cagiran bunlari SaveData.pendingNotices'a ekler.
/// </summary>
public static class SaveMigrations
{
    /// <summary>v4 (K22): silah kayit anahtarlari ic addan kalici silah kimligine (WeaponIds) tasindi.</summary>
    public const int CurrentVersion = 4;

    /// <summary>v3: kaldirilan deneme silahi ve yerine gelen buyuk kilic (kayit anahtarlari; WeaponSO.weaponName).</summary>
    public const string RetiredGreatsword = "Test Weapon";
    public const string ReplacementGreatsword = "Dikilita\u015F";

    /// <summary>Tasinabilen en eski surum. Daha eskisi acilmaz: dosya yerinde birakilir, yeni kayit baslar (SaveManager).</summary>
    public const int OldestSupportedVersion = 2;

    /// <summary>v2'den eski kayit (eski beceri agaci ve stat yukseltmeleri donemi): artik tasinmaz.</summary>
    public static bool IsTooOld(SaveData d)
    {
        return d != null && d.saveVersion < OldestSupportedVersion;
    }

    /// <summary>
    /// Bu build'in bildiginden yeni surumle yazilmis kayit. Okunabilen alanlarla bellekte acilir ama ustune yazilmaz:
    /// bu build bilmedigi alanlari dusururdu (SaveManager.Load yazmayi kapatir, dosya yerinde kalir).
    /// </summary>
    public static bool IsFromFuture(SaveData d)
    {
        return d != null && d.saveVersion > CurrentVersion;
    }

    public static bool NeedsMigration(SaveData d)
    {
        return d != null && d.saveVersion >= OldestSupportedVersion && d.saveVersion < CurrentVersion;
    }

    /// <summary>Yepyeni kayit: guncel surum, sifir olmayan tohum, baslangic tokenlari.</summary>
    public static void InitializeNewSave(SaveData d)
    {
        if (d == null) return;
        d.EnsureProgressionState();
        d.saveVersion = CurrentVersion;
        if (d.saveSeed == 0)
            d.saveSeed = CreateRandomSeed();

        if (d.pulseRing.unlockedTokens.Count == 0)
        {
            d.pulseRing.unlockedTokens.Add("Kivilcim");
            d.pulseRing.unlockedTokens.Add("Yarik");
            d.pulseRing.unlockedTokens.Add("Patlama");
        }
    }

    /// <summary>Yeni kayit icin rastgele (ama sifir olmayan) tohum.</summary>
    public static int CreateRandomSeed()
    {
        int seed = Guid.NewGuid().GetHashCode();
        return seed != 0 ? seed : 1357911;
    }

    /// <summary>Adim adim surum gecisi (v2 -> v3 -> v4). Surum guncelse ya da cok eskiyse bos liste doner ve kayda dokunmaz.</summary>
    public static List<string> Apply(SaveData d)
    {
        return ApplyUpTo(d, CurrentVersion);
    }

    /// <summary>
    /// Gecisi en cok targetVersion'a kadar yapar (adimlar tek tek sinanabilsin diye; oyun hep Apply ile tum yolu yurur).
    /// Hedef CurrentVersion'dan buyukse CurrentVersion'da durur.
    /// </summary>
    public static List<string> ApplyUpTo(SaveData d, int targetVersion)
    {
        List<string> notices = new List<string>();
        if (!NeedsMigration(d))
            return notices;
        int target = Math.Min(targetVersion, CurrentVersion);

        if (d.saveVersion < 3 && target >= 3)
        {
            d.EnsureProgressionState();
            if (RenameWeapon(d, RetiredGreatsword, ReplacementGreatsword))
                notices.Add("Test Weapon artık Dikilitaş: seviyesi, nadirliği ve seçimlerin korundu.");
            ShiftSpecialSlots(d);
            d.saveVersion = 3;
        }

        if (d.saveVersion < 4 && target >= 4)
        {
            notices.AddRange(WeaponKeyMigration.Migrate(d));
            d.saveVersion = 4;
        }

        return notices;
    }

    // ───────────────────────── v2 -> v3: Test Weapon -> Dikilitas ─────────────────────────

    /// <summary>
    /// Silahin kayit adini butun alanlarda degistirir: sahiplik, kusanma, seviye, uzmanlasma, ilerleme (nadirlik, yemin).
    /// Yeni ad zaten kayitliysa satirlar birlesir ve ilerlemenin yuksek olani kalir. Oyuncu silaha sahip idiyse true.
    /// </summary>
    private static bool RenameWeapon(SaveData d, string from, string to)
    {
        int at = d.unlockedWeapons.IndexOf(from);
        bool owned = at >= 0;
        if (owned)
        {
            if (d.unlockedWeapons.Contains(to)) d.unlockedWeapons.RemoveAt(at);
            else d.unlockedWeapons[at] = to;
            d.unlockedWeapons.RemoveAll(w => w == from);
        }
        if (d.equippedWeaponName == from) d.equippedWeaponName = to;

        WeaponUpgradeEntry level = d.weaponUpgrades.Find(e => e != null && e.weaponName == from);
        if (level != null)
        {
            WeaponUpgradeEntry target = d.weaponUpgrades.Find(e => e != null && e.weaponName == to);
            if (target == null) level.weaponName = to;
            else target.upgradeLevel = Math.Max(target.upgradeLevel, level.upgradeLevel);
            d.weaponUpgrades.RemoveAll(e => e != null && e.weaponName == from);
        }

        WeaponSpecializationEntry spec = d.weaponSpecializations.Find(e => e != null && e.weaponName == from);
        if (spec != null)
        {
            WeaponSpecializationEntry target = d.weaponSpecializations.Find(e => e != null && e.weaponName == to);
            if (target == null) spec.weaponName = to;
            else if (string.IsNullOrEmpty(target.specializationChoiceId)) target.specializationChoiceId = spec.specializationChoiceId;
            d.weaponSpecializations.RemoveAll(e => e != null && e.weaponName == from);
        }

        // Birebir ad eslesmesi: FindEntry K22'den beri iki adi da ayni kimlige cozer, burada eski ve yeni satir ayrilmali.
        WeaponProgressionEntry old = d.weaponProgressionState.entries.Find(e => e != null && e.weaponName == from);
        if (old != null)
        {
            WeaponProgressionEntry target = d.weaponProgressionState.entries.Find(e => e != null && e.weaponName == to);
            if (target == null) old.weaponName = to;
            else
            {
                target.highestUpgradeLevel = Math.Max(target.highestUpgradeLevel, old.highestUpgradeLevel);
                target.highestMilestoneLevel = Math.Max(target.highestMilestoneLevel, old.highestMilestoneLevel);
                target.failureCount = Math.Max(target.failureCount, old.failureCount);
                if (string.IsNullOrEmpty(target.rarity) || WeaponRarityRules.Parse(old.rarity) > WeaponRarityRules.Parse(target.rarity))
                    target.rarity = old.rarity;
                if (string.IsNullOrEmpty(target.oathId)) target.oathId = old.oathId;
                if (string.IsNullOrEmpty(target.legacyOathId)) target.legacyOathId = old.legacyOathId;
            }
            d.weaponProgressionState.entries.RemoveAll(e => e != null && e.weaponName == from);
        }
        return owned;
    }

    // Silah ozel stoktan cikti: eski "s0" (silah) dustu, "s1" (Uyanis Ozu) "s0" oldu. Bugun alinan adet yanlis yuvaya sayilmasin.
    private static void ShiftSpecialSlots(SaveData d)
    {
        for (int i = d.shopPurchasedSlots.Count - 1; i >= 0; i--)
        {
            string key = d.shopPurchasedSlots[i];
            if (key == null) continue;
            if (key.StartsWith("s0:", StringComparison.Ordinal)) d.shopPurchasedSlots.RemoveAt(i);
            else if (key.StartsWith("s1:", StringComparison.Ordinal)) d.shopPurchasedSlots[i] = "s0:" + key.Substring(3);
        }
    }
}
