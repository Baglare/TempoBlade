using System;
using System.Collections.Generic;

/// <summary>
/// Kayit surum gecisleri (saf C#; bir SaveData uzerinde calisir, dosya/Unity cagrisi yapmaz).
/// Apply tekrar calistirilsa ikinci seferde hicbir seyi degistirmez (adimlarin hepsi kendi basina idempotenttir).
/// Donen metinler oyuncuya gosterilecek bildirimlerdir; cagiran bunlari SaveData.pendingNotices'a ekler.
/// </summary>
public static class SaveMigrations
{
    public const int CurrentVersion = 3;

    /// <summary>v3: kaldirilan deneme silahi ve yerine gelen buyuk kilic (kayit anahtarlari; WeaponSO.weaponName).</summary>
    public const string RetiredGreatsword = "Test Weapon";
    public const string ReplacementGreatsword = "Dikilita\u015F";

    // Eski stat yukseltmelerinin maliyeti: (taban, seviye basina artis, azami seviye). UpgradeConfigSO varsayilanlariyla ayni.
    private const int HealthBase = 50, HealthPerLevel = 25, HealthMaxLevel = 50;
    private const int DamageBase = 75, DamagePerLevel = 35, DamageMaxLevel = 10;
    private const int TempoBase = 100, TempoPerLevel = 50, TempoMaxLevel = 15;

    public static bool NeedsMigration(SaveData d)
    {
        return d != null && d.saveVersion < CurrentVersion;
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

    /// <summary>Adim adim surum gecisi (v0 -> v1 -> v2 -> v3). Surum zaten guncelse bos liste doner ve kayda dokunmaz.</summary>
    public static List<string> Apply(SaveData d)
    {
        List<string> notices = new List<string>();
        if (!NeedsMigration(d))
            return notices;

        if (d.saveVersion < 1)
        {
            // a) Once mevcut butunluk/esitleme kodu: SyncLegacyGoldState, cuzdan bos degilse totalGold'u atar;
            //    altin degisikliginden ONCE calismali.
            d.EnsureProgressionState();
            ProgressionResourceWalletService.SyncLegacyGoldState(d, false);
            CoreProgressionService.SyncLegacyCoreState(d, false);
            WeaponProgressionService.SyncLegacyWeaponState(d, false);

            // b) Silah nadirligi (weaponUpgrades yetkilidir) ve eski specialization -> legacyOathId.
            MigrateWeaponRarity(d);

            // c) Stat yukseltmelerinin altin iadesi.
            int refund = RefundLegacyStats(d);
            if (refund > 0)
                notices.Add("Tüccar eski yükseltmelerini geri aldı: +" + refund + " altın.");

            // d) Cuzdan malzemeleri -> envanter esyalari.
            if (ConvertWalletResources(d))
                notices.Add("Eski malzemelerin envantere taşındı.");

            // e) Nabiz halkasi: bos liste eskiden "hepsi acik" demekti; simdi acik olanlar acikca yazilir.
            if (d.pulseRing.unlockedTokens.Count == 0)
            {
                d.pulseRing.unlockedTokens.Add("Kivilcim");
                d.pulseRing.unlockedTokens.Add("Yarik");
                d.pulseRing.unlockedTokens.Add("Patlama");
                d.pulseRing.unlockedTokens.Add("Kanatma");
                d.pulseRing.unlockedTokens.Add("Yanki");
                d.pulseRing.unlockedTokens.Add("Aclik");
            }

            // f) Eski ilerlemeye gore anahtar esyalar.
            if (GrantKeyItems(d))
                notices.Add("Geçmiş ilerlemen karşılığında anahtar eşyalar envanterine eklendi.");

            // g) Tohum ve surum.
            if (d.saveSeed == 0)
                d.saveSeed = DeriveSeed(d);
            d.saveVersion = 1;
        }

        if (d.saveVersion < 2)
        {
            MigrateSkillTreesToV2(d, notices);
            d.saveVersion = 2;
        }

        if (d.saveVersion < 3)
        {
            d.EnsureProgressionState();
            if (RenameWeapon(d, RetiredGreatsword, ReplacementGreatsword))
                notices.Add("Test Weapon artık Dikilitaş: seviyesi, nadirliği ve seçimlerin korundu.");
            ShiftSpecialSlots(d);
            d.saveVersion = 3;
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

        WeaponProgressionEntry old = d.weaponProgressionState.FindEntry(from);
        if (old != null)
        {
            WeaponProgressionEntry target = d.weaponProgressionState.FindEntry(to);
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

    // ───────────────────────── v1 -> v2: skill tree yeniden kurulumu ─────────────────────────

    // Eski eksen kimlikleri treeProgressions.axisId'de "axis_dash/parry/cadence/overdrive" (ProgressionAxisSO.axisId); kisa adlar da kabul edilir.
    // Eski TreeProgressionConfigSO varsayilan esikleri (en yuksek rank 11). Rank alani 0 ise XP'den bulunur.
    private static readonly int[] OldRankXp = { 100, 220, 360, 520, 700, 900, 1150, 1450, 1800, 2200, 2650 };
    private const int OldMaxRank = 11;

    /// <summary>Eski rank (0-11) -> yeni seviye (0-25): floor(rank * 25 / 11).</summary>
    public static int OldRankToLevel(int oldRank)
    {
        if (oldRank < 0) oldRank = 0;
        if (oldRank > OldMaxRank) oldRank = OldMaxRank;
        return oldRank * SkillXpCurve.MaxLevel / OldMaxRank;
    }

    private static int FindOldRank(SaveData d, string newTreeId, out bool hadProgress)
    {
        hadProgress = false;
        int best = 0;
        string longId = "axis_" + newTreeId;
        for (int i = 0; i < d.treeProgressions.Count; i++)
        {
            TreeProgressionEntry e = d.treeProgressions[i];
            if (e == null || (e.axisId != longId && e.axisId != newTreeId))
                continue;
            int fromXp = 0;
            while (fromXp < OldRankXp.Length && e.xp >= OldRankXp[fromXp]) fromXp++;
            int rank = Math.Max(e.rank, fromXp);
            if (rank > best) best = rank;
            if (rank > 0 || e.xp > 0) hadProgress = true;
        }
        return best;
    }

    /// <summary>
    /// Skill tree v2: dort eski eksenin rank'i yeni seviyeye cevrilir, XP seviyenin esigine ayarlanir; hicbir perk acik gelmez
    /// (puanlarin tamami geri doner). Eski yapi bos gorunsun diye eski listeler temizlenir. Form havuzu 0'dan baslar.
    /// Bildirim yalniz eskiden gercek bir ilerleme/secim varsa eklenir.
    /// </summary>
    private static void MigrateSkillTreesToV2(SaveData d, List<string> notices)
    {
        d.EnsureProgressionState();
        SkillTreeSaveState st = d.skillTrees;

        bool hadAnything = false;
        for (int i = 0; i < SkillTreeIds.BaseTrees.Length; i++)
        {
            string tree = SkillTreeIds.BaseTrees[i];
            bool had;
            int level = OldRankToLevel(FindOldRank(d, tree, out had));
            hadAnything |= had;
            SkillTreeEntry e = st.BaseEntry(tree);
            if (e.level < level)
            {
                e.level = level;
                e.xp = SkillXpCurve.XpForLevel(level);
            }
            e.unlockedPerkIds.Clear();
            e.activeSpecId = "";
        }
        st.human.unlockedPerkIds.Clear(); st.human.activeSpecId = "";
        st.demon.unlockedPerkIds.Clear(); st.demon.activeSpecId = "";
        st.formPool.xp = 0;
        st.formPool.level = 0;

        hadAnything |= d.unlockedSkillNodeIds.Count > 0 || d.axisCommitments.Count > 0 || d.formAffinities.Count > 0;
        for (int i = 0; i < d.treeProgressions.Count; i++)
        {
            TreeProgressionEntry e = d.treeProgressions[i];
            if (e == null) continue;
            hadAnything |= e.spentPerkPoints > 0 || !string.IsNullOrEmpty(e.chosenTier2Route);
            e.spentPerkPoints = 0;
            e.chosenTier2Route = "";
        }
        d.unlockedSkillNodeIds.Clear();
        d.axisCommitments.Clear();
        d.formAffinities.Clear();

        if (hadAnything)
            notices.Add("Yetenek ağacı yeniden kuruldu: seviyelerin yeni ağaca taşındı ve harcadığın tüm puanlar geri verildi.");
    }

    // ───────────────────────── adimlar ─────────────────────────

    private static void MigrateWeaponRarity(SaveData d)
    {
        for (int i = 0; i < d.weaponUpgrades.Count; i++)
        {
            WeaponUpgradeEntry upgrade = d.weaponUpgrades[i];
            if (upgrade == null || string.IsNullOrWhiteSpace(upgrade.weaponName))
                continue;

            WeaponProgressionEntry entry = d.weaponProgressionState.GetOrCreateEntry(upgrade.weaponName);
            if (string.IsNullOrEmpty(entry.rarity))
                entry.rarity = WeaponRarityRules.ToKey(WeaponRarityRules.FromLegacyLevel(upgrade.upgradeLevel));
        }

        for (int i = 0; i < d.weaponSpecializations.Count; i++)
        {
            WeaponSpecializationEntry spec = d.weaponSpecializations[i];
            if (spec == null || string.IsNullOrWhiteSpace(spec.weaponName) || string.IsNullOrEmpty(spec.specializationChoiceId))
                continue;

            WeaponProgressionEntry entry = d.weaponProgressionState.GetOrCreateEntry(spec.weaponName);
            if (string.IsNullOrEmpty(entry.legacyOathId))
                entry.legacyOathId = spec.specializationChoiceId;
        }
    }

    private static int RefundLegacyStats(SaveData d)
    {
        long total = 0;
        total += LegacyStatRefund.Compute(d.bonusMaxHealth, HealthBase, HealthPerLevel, HealthMaxLevel);
        total += LegacyStatRefund.Compute(d.bonusDamageMultiplier, DamageBase, DamagePerLevel, DamageMaxLevel);
        total += LegacyStatRefund.Compute(d.bonusTempoGain, TempoBase, TempoPerLevel, TempoMaxLevel);
        int refund = total > int.MaxValue ? int.MaxValue : (int)total;

        if (refund > 0)
            d.persistentResourceWallet.AddAmount(ProgressionResourceType.Gold, refund);
        d.totalGold = d.persistentResourceWallet.GetAmount(ProgressionResourceType.Gold);

        d.bonusMaxHealth = 0;
        d.bonusDamageMultiplier = 0;
        d.bonusTempoGain = 0;
        d.coreProgressionState.SetLevel(CoreProgressionService.VitalityLegacyUpgradeId, 0);
        d.coreProgressionState.SetLevel(CoreProgressionService.DamageLegacyUpgradeId, 0);
        d.coreProgressionState.SetLevel(CoreProgressionService.TempoLegacyUpgradeId, 0);
        return refund;
    }

    private static bool ConvertWalletResources(SaveData d)
    {
        bool moved = false;
        moved |= MoveResource(d, ProgressionResourceType.WeaponMaterial, ItemIds.HamDemir);
        moved |= MoveResource(d, ProgressionResourceType.SuccessBooster, ItemIds.TavlamaTasi);
        moved |= MoveResource(d, ProgressionResourceType.CoreMaterial, ItemIds.UyanisOzu);
        moved |= MoveResource(d, ProgressionResourceType.SpecialTrophy, ItemIds.UyanisOzu);
        return moved;
    }

    private static bool MoveResource(SaveData d, ProgressionResourceType type, string itemId)
    {
        int amount = d.persistentResourceWallet.GetAmount(type);
        if (amount <= 0)
            return false;

        d.inventory.Add(itemId, amount);
        d.persistentResourceWallet.SetAmount(type, 0);
        return true;
    }

    private static bool GrantKeyItems(SaveData d)
    {
        bool granted = false;

        int maxLevel = 0;
        for (int i = 0; i < d.weaponUpgrades.Count; i++)
        {
            if (d.weaponUpgrades[i] != null && d.weaponUpgrades[i].upgradeLevel > maxLevel)
                maxLevel = d.weaponUpgrades[i].upgradeLevel;
        }

        if (maxLevel >= 3 && !d.inventory.Has(ItemIds.OrsParcasi))
        {
            d.inventory.Add(ItemIds.OrsParcasi, 1);
            granted = true;
        }

        bool formChosen = string.Equals(d.heroForm, "Human", StringComparison.OrdinalIgnoreCase)
                          || string.Equals(d.heroForm, "Demon", StringComparison.OrdinalIgnoreCase);
        if (formChosen && !d.inventory.Has(ItemIds.SeytanBoynuzu))
        {
            d.inventory.Add(ItemIds.SeytanBoynuzu, 1);
            granted = true;
        }

        return granted;
    }

    /// <summary>Mevcut kayit icerigindan belirlenimci, sifir olmayan tohum (FNV-1a).</summary>
    private static int DeriveSeed(SaveData d)
    {
        unchecked
        {
            uint h = 2166136261u;
            h = Mix(h, d.totalGold);
            h = Mix(h, d.totalRunsPlayed);
            h = Mix(h, d.bestRoomReached);
            for (int i = 0; i < d.unlockedWeapons.Count; i++)
                h = Mix(h, d.unlockedWeapons[i]);
            for (int i = 0; i < d.weaponUpgrades.Count; i++)
            {
                if (d.weaponUpgrades[i] == null) continue;
                h = Mix(h, d.weaponUpgrades[i].weaponName);
                h = Mix(h, d.weaponUpgrades[i].upgradeLevel);
            }

            int seed = (int)h;
            return seed != 0 ? seed : 1357911;
        }
    }

    private static uint Mix(uint h, int value)
    {
        unchecked
        {
            for (int i = 0; i < 4; i++)
            {
                h ^= (uint)((value >> (i * 8)) & 0xFF);
                h *= 16777619u;
            }
            return h;
        }
    }

    private static uint Mix(uint h, string value)
    {
        unchecked
        {
            if (value == null)
                return Mix(h, -1);
            for (int i = 0; i < value.Length; i++)
            {
                h ^= value[i];
                h *= 16777619u;
            }
            return Mix(h, value.Length);
        }
    }
}
