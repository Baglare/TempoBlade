using System;
using System.Collections.Generic;
using UnityEngine;

public enum WeaponUpgradeFailureMode
{
    KeepLevel,
    DropOneLevel
}

[Serializable]
public class WeaponFailureOutcomePolicy
{
    public WeaponUpgradeFailureMode failureMode = WeaponUpgradeFailureMode.KeepLevel;
    public int downgradeStartLevel = 8;
    [Range(0f, 1f)] public float downgradeChance = 0f;
    [Range(0f, 1f)] public float resourceRefundRatio = 0f;
}

[Serializable]
public class WeaponMilestoneDefinition
{
    public int level = 0;
    public string label = string.Empty;
    [TextArea] public string description = string.Empty;
    public bool unlocksSpecialization = false;
    public bool riskTier = false;
}

[Serializable]
public class WeaponUpgradeProgressionData
{
    public bool useExtendedProgression = false;
    public ProgressionResourceCost[] additionalCosts = new ProgressionResourceCost[0];
    public bool allowSuccessBooster = false;
    public ProgressionResourceType successBoosterType = ProgressionResourceType.SuccessBooster;
    public int successBoosterAmount = 1;
    public float successBoosterFlatBonus = 0.1f;
    public WeaponFailureOutcomePolicy failurePolicy = new WeaponFailureOutcomePolicy();
    public WeaponMilestoneDefinition[] milestoneDefinitions = new WeaponMilestoneDefinition[0];
}

[Serializable]
public class WeaponProgressionEntry
{
    /// <summary>Silah anahtari. Alan adi eski kayit uyumu icin ayni; v4'ten beri degeri silah kimligidir (WeaponIds, K22).</summary>
    public string weaponName = string.Empty;
    public int highestUpgradeLevel = 0;
    public int highestMilestoneLevel = 0;
    public int failureCount = 0;

    // ── Omurga dalgasi: nadirlik ve yemin. Metin olarak saklanir (WeaponRarityRules.ToKey / yemin kimligi). ──
    /// <summary>Silah nadirligi (WeaponRarity adi). Bos = seviyeden turetilir (WeaponRarityRules.FromLegacyLevel).</summary>
    public string rarity = string.Empty;
    /// <summary>Efsanevi basamakta secilen yemin (WeaponKitSO.OathOption.id).</summary>
    public string oathId = string.Empty;
    /// <summary>Eski specialization secimi (migrasyonda weaponSpecializations'tan kopyalanir).</summary>
    public string legacyOathId = string.Empty;
}

[Serializable]
public class WeaponProgressionState
{
    public List<WeaponProgressionEntry> entries = new List<WeaponProgressionEntry>();

    public WeaponProgressionEntry GetOrCreateEntry(string weaponName)
    {
        EnsureEntries();
        if (string.IsNullOrWhiteSpace(weaponName))
            weaponName = "Unknown Weapon";

        // K22: kimlik ya da eski adla sorulsa da ayni silahin satiri bulunur; yeni satir kimlikle yazilir.
        WeaponProgressionEntry found = FindEntry(weaponName);
        if (found != null)
            return found;

        WeaponProgressionEntry created = new WeaponProgressionEntry
        {
            weaponName = WeaponKeyResolver.Resolve(weaponName)
        };
        entries.Add(created);
        return created;
    }

    /// <summary>Kayit olusturmadan arar; yoksa null.</summary>
    public WeaponProgressionEntry FindEntry(string weaponName)
    {
        if (entries == null || string.IsNullOrWhiteSpace(weaponName))
            return null;

        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i] != null && WeaponKeyResolver.SameWeapon(entries[i].weaponName, weaponName))
                return entries[i];
        }

        return null;
    }

    private void EnsureEntries()
    {
        if (entries == null)
            entries = new List<WeaponProgressionEntry>();
    }
}

/// <summary>Demircideki siradaki islemin on izlemesi: bedel, sans, eksikler. Hicbir sey harcamaz.</summary>
public class WeaponUpgradeAttempt
{
    public WeaponSO weapon;
    public WeaponNextAction action = WeaponNextAction.Maxed;
    public WeaponRarity rarity;
    /// <summary>Uyandirmada hedef nadirlik; seviye yukseltmede mevcut nadirlik.</summary>
    public WeaponRarity targetRarity;
    public int currentLevel;
    public int targetLevel;
    /// <summary>Mevcut nadirligin seviye tavani.</summary>
    public int levelCap;

    /// <summary>Taban bedel (tas haric).</summary>
    public WeaponUpgradeCost cost = new WeaponUpgradeCost();
    /// <summary>Taban bedel + taahhut edilen tavlama taslari.</summary>
    public WeaponUpgradeCost totalCost = new WeaponUpgradeCost();
    public int goldCost;

    public float baseChance;
    /// <summary>Taban + tas katkisi (0..1).</summary>
    public float successRate;
    public int stonesCommitted;
    /// <summary>Basariyi %100'e cikarmak icin gereken tas.</summary>
    public int stonesNeeded;
    public int stonesOwned;

    public bool hasAnvilKey;
    public WeaponFailureConsequence failure;

    /// <summary>Bos degilse islem yapilamaz (neden Turkce metin).</summary>
    public string blockedReason = string.Empty;
    public bool canAfford;
    public readonly List<ItemCostLine> missingItems = new List<ItemCostLine>();
    public int missingGold;

    public bool CanAttempt { get { return string.IsNullOrEmpty(blockedReason) && canAfford; } }
}

public class WeaponUpgradeResult
{
    /// <summary>Islem gercekten denendi mi (malzeme harcandi). Reddedilmis istekte false.</summary>
    public bool executed;
    public bool succeeded;
    public WeaponNextAction action;
    public string message = string.Empty;
    public int previousLevel;
    public int resultingLevel;
    public WeaponRarity previousRarity;
    public WeaponRarity resultingRarity;
    public float rolledValue;
    public float finalSuccessRate;
    public int stonesUsed;
    public bool levelDowngraded;
}

public static class WeaponProgressionService
{
    private static readonly List<OathOption> NoOaths = new List<OathOption>();

    // ===================== NADIRLIK VE YEMIN =====================

    // K22: string alan yontemler kimlik ya da eski ic adla cagrilabilir (WeaponKeyResolver cozer); WeaponSO alan asiri
    // yuklemeler silahin kalici kimligini (weaponId) kullanir ve tercih edilir.

    public static WeaponRarity GetWeaponRarity(WeaponSO weapon)
    {
        return GetWeaponRarity(WeaponKeyResolver.KeyOf(weapon));
    }

    public static int GetWeaponLevelCap(WeaponSO weapon)
    {
        return GetWeaponLevelCap(WeaponKeyResolver.KeyOf(weapon));
    }

    public static string GetOathId(WeaponSO weapon)
    {
        return GetOathId(WeaponKeyResolver.KeyOf(weapon));
    }

    public static string GetLegacyOathId(WeaponSO weapon)
    {
        return GetLegacyOathId(WeaponKeyResolver.KeyOf(weapon));
    }

    /// <summary>Silahin nadirligi: kayitli deger, yoksa (eski kayit) seviyeden turetilir.</summary>
    public static WeaponRarity GetWeaponRarity(string weaponName)
    {
        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        if (data == null || string.IsNullOrWhiteSpace(weaponName))
            return WeaponRarity.Normal;

        data.EnsureProgressionState();
        WeaponProgressionEntry entry = data.weaponProgressionState.FindEntry(weaponName);
        if (entry != null && !string.IsNullOrEmpty(entry.rarity))
            return WeaponRarityRules.Parse(entry.rarity);

        return WeaponRarityRules.FromLegacyLevel(data.GetWeaponLevel(weaponName));
    }

    public static void SetWeaponRarity(string weaponName, WeaponRarity rarity, bool save = true)
    {
        WeaponProgressionEntry entry = GetEntryForWrite(weaponName);
        if (entry == null)
            return;

        entry.rarity = WeaponRarityRules.ToKey(rarity);
        if (save)
            SaveManager.Instance.Save();
    }

    /// <summary>Silahin su anki nadirligine gore seviye tavani.</summary>
    public static int GetWeaponLevelCap(string weaponName)
    {
        return WeaponRarityRules.GetLevelCap(GetWeaponRarity(weaponName));
    }

    /// <summary>Secilen yemin kimligi; yoksa bos metin.</summary>
    public static string GetOathId(string weaponName)
    {
        WeaponProgressionEntry entry = FindEntryForRead(weaponName);
        return entry != null && entry.oathId != null ? entry.oathId : string.Empty;
    }

    public static void SetOathId(string weaponName, string oathId, bool save = true)
    {
        WeaponProgressionEntry entry = GetEntryForWrite(weaponName);
        if (entry == null)
            return;

        entry.oathId = oathId ?? string.Empty;
        if (save)
            SaveManager.Instance.Save();
    }

    /// <summary>Eski specialization secimi (migrasyonda doldurulur); yoksa bos metin.</summary>
    public static string GetLegacyOathId(string weaponName)
    {
        WeaponProgressionEntry entry = FindEntryForRead(weaponName);
        if (entry != null && !string.IsNullOrEmpty(entry.legacyOathId))
            return entry.legacyOathId;

        // Goc adimindan gecmemis kayitlar: eski uzmanlasma secimi dogrudan listeden okunur.
        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        if (data != null && data.weaponSpecializations != null && !string.IsNullOrEmpty(weaponName))
        {
            for (int i = 0; i < data.weaponSpecializations.Count; i++)
            {
                WeaponSpecializationEntry spec = data.weaponSpecializations[i];
                if (spec != null && WeaponKeyResolver.SameWeapon(spec.weaponName, weaponName) && !string.IsNullOrEmpty(spec.specializationChoiceId))
                    return spec.specializationChoiceId;
            }
        }
        return string.Empty;
    }

    /// <summary>Silahin kitindeki yemin secenekleri; kit yoksa bos liste (null donmez).</summary>
    public static List<OathOption> GetOathOptions(WeaponSO weapon)
    {
        // K20: Yeminler silahin kendi kitinden gelir (kalici kimlik -> kit); silaha bagli veri yalniz ayni kitinse ezer.
        return weapon == null ? NoOaths : WeaponKitDefaults.GetOaths(weapon);
    }

    /// <summary>
    /// Silahin GECERLI yemini: kayitli yemin bu silahin kitindeki seceneklerden biriyse o, degilse bos. Kit degisen
    /// silahlarda (K20) eski yemin kimligi kayitta aynen durur ama uygulanmaz ve yerine sessizce yenisi atanmaz; oyuncu
    /// yeniden secer (gecerli yemin olmadigi icin ilk secim gibi ucretsiz).
    /// </summary>
    public static string GetActiveOathId(WeaponSO weapon)
    {
        string stored = GetOathId(weapon);
        if (string.IsNullOrEmpty(stored)) return string.Empty;
        List<OathOption> options = GetOathOptions(weapon);
        for (int i = 0; i < options.Count; i++)
            if (options[i] != null && options[i].id == stored) return stored;
        return string.Empty;
    }

    /// <summary>Kayitta, bu silahin kitinde artik bulunmayan bir yemin kimligi duruyor mu (korunur, uygulanmaz).</summary>
    public static bool HasRetiredOath(WeaponSO weapon)
    {
        return !string.IsNullOrEmpty(GetOathId(weapon)) && string.IsNullOrEmpty(GetActiveOathId(weapon));
    }

    /// <summary>Yemin secimi acik mi: silah Efsanevi ya da ustu ve kitte en az bir yemin var.</summary>
    public static bool IsOathSelectionAvailable(WeaponSO weapon)
    {
        if (weapon == null)
            return false;
        return GetWeaponRarity(weapon) >= WeaponRarity.Efsanevi && HasValidOath(GetOathOptions(weapon));
    }

    /// <summary>Yemini bu kimlige cevirmenin altin bedeli: ilk secim ya da ayni yemin 0, degistirme WeaponUpgradeRules.OathChangeGold.</summary>
    public static int GetOathSwitchCost(WeaponSO weapon, string newOathId)
    {
        if (weapon == null)
            return 0;

        string current = GetActiveOathId(weapon);
        if (string.IsNullOrEmpty(current) || current == newOathId)
            return 0;
        return WeaponUpgradeRules.OathChangeGold;
    }

    /// <summary>Yemin sec ya da degistir (ilk secim ucretsiz, sonrasi altin). Etkisini baska paket uygular; burada yalniz saklanir.</summary>
    public static bool TrySelectOath(WeaponSO weapon, string oathId, out string message)
    {
        message = string.Empty;
        if (weapon == null || SaveManager.Instance == null || string.IsNullOrWhiteSpace(oathId))
        {
            message = "Yemin seçilemedi.";
            return false;
        }

        if (!IsOathSelectionAvailable(weapon))
        {
            message = "Yemin için silahın Efsanevi olması gerekir.";
            return false;
        }

        List<OathOption> options = GetOathOptions(weapon);
        OathOption chosen = null;
        for (int i = 0; i < options.Count; i++)
        {
            if (options[i] != null && options[i].id == oathId)
            {
                chosen = options[i];
                break;
            }
        }

        if (chosen == null)
        {
            message = "Bu yemin bu silaha ait değil.";
            return false;
        }

        if (GetActiveOathId(weapon) == oathId)
        {
            message = "Bu yemin zaten seçili.";
            return false;
        }

        int gold = GetOathSwitchCost(weapon, oathId);
        if (gold > 0 && !ProgressionResourceWalletService.HasPersistentAmount(ProgressionResourceType.Gold, gold))
        {
            message = "Yemini değiştirmek için " + gold + " altın gerekli.";
            return false;
        }

        if (gold > 0)
            ProgressionResourceWalletService.SpendPersistentResource(ProgressionResourceType.Gold, gold, false);

        SetOathId(WeaponKeyResolver.KeyOf(weapon), oathId, false);
        SaveManager.Instance.Save();
        message = "Yemin seçildi: " + (string.IsNullOrEmpty(chosen.displayName) ? chosen.id : chosen.displayName);
        return true;
    }

    private static bool HasValidOath(List<OathOption> options)
    {
        for (int i = 0; i < options.Count; i++)
        {
            if (options[i] != null && !string.IsNullOrWhiteSpace(options[i].id))
                return true;
        }
        return false;
    }

    private static WeaponProgressionEntry FindEntryForRead(string weaponName)
    {
        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        if (data == null || string.IsNullOrWhiteSpace(weaponName))
            return null;

        data.EnsureProgressionState();
        return data.weaponProgressionState.FindEntry(weaponName);
    }

    private static WeaponProgressionEntry GetEntryForWrite(string weaponName)
    {
        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        if (data == null || string.IsNullOrWhiteSpace(weaponName))
            return null;

        data.EnsureProgressionState();
        return data.weaponProgressionState.GetOrCreateEntry(weaponName);
    }

    public static void SyncLegacyWeaponState(SaveData data, bool logFallback)
    {
        if (data == null)
            return;

        data.EnsureProgressionState();
        bool hadLegacyEntries = data.weaponUpgrades != null && data.weaponUpgrades.Count > 0;

        if (data.weaponUpgrades != null)
        {
            for (int i = 0; i < data.weaponUpgrades.Count; i++)
            {
                WeaponUpgradeEntry legacyEntry = data.weaponUpgrades[i];
                if (legacyEntry == null || string.IsNullOrWhiteSpace(legacyEntry.weaponName))
                    continue;

                WeaponProgressionEntry runtimeEntry = data.weaponProgressionState.GetOrCreateEntry(legacyEntry.weaponName);
                runtimeEntry.highestUpgradeLevel = Mathf.Max(runtimeEntry.highestUpgradeLevel, legacyEntry.upgradeLevel);
            }
        }

        if (logFallback && hadLegacyEntries)
            Debug.LogWarning("[WeaponProgression] Legacy weapon upgrade levels synchronized into extended weapon progression state.");
    }

    // ===================== ON IZLEME =====================

    /// <summary>
    /// Son etkin basari sansi (saf): taban + tas katkisi (WeaponUpgradeRules.GetSuccessChance), ustune iliski bonusu
    /// (Demirci +%5). Bonus yalniz tasli sans sifirdan buyukken eklenir. Tavan 1; kayan nokta artigi garantiyi bozmaz.
    /// </summary>
    public static float GetEffectiveSuccessChance(float baseChance, int stones, float relationBonus)
    {
        float rate = WeaponUpgradeRules.GetSuccessChance(baseChance, stones);
        if (rate <= 0f || relationBonus <= 0f)
            return rate;
        return WeaponUpgradeRules.GetSuccessChance(rate + relationBonus, 0);
    }

    /// <summary>Son etkin sansi (bonus dahil) %100'e cikaran en az tas sayisi (saf). Bonus 0 ise WeaponUpgradeRules ile ayni.</summary>
    public static int StonesNeededFor100(float baseChance, float relationBonus)
    {
        int stones = 0;
        while (stones < 100 && GetEffectiveSuccessChance(baseChance, stones, relationBonus) < 1f)
            stones++;
        return stones;
    }

    /// <summary>Siradaki islemin (seviye yukselt / uyandir) on izlemesi. stones: taahhut edilen tavlama tasi (0..gereken kadar kirpilir).</summary>
    public static WeaponUpgradeAttempt BuildAttempt(WeaponSO weapon, int stones = 0)
    {
        WeaponUpgradeAttempt attempt = new WeaponUpgradeAttempt { weapon = weapon };
        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        if (weapon == null || data == null)
        {
            attempt.blockedReason = "Silah veya kayıt verisi bulunamadı.";
            return attempt;
        }

        string key = WeaponKeyResolver.KeyOf(weapon);
        int level = data.GetWeaponLevel(key);
        WeaponRarity rarity = GetWeaponRarity(key);
        attempt.currentLevel = level;
        attempt.targetLevel = level;
        attempt.rarity = rarity;
        attempt.targetRarity = rarity;
        attempt.levelCap = WeaponRarityRules.GetLevelCap(rarity);
        attempt.action = WeaponUpgradeRules.GetNextAction(level, rarity);
        attempt.hasAnvilKey = InventoryService.HasKey(ItemIds.OrsParcasi);

        string typeMaterial = ItemIds.TypeMaterialFor(WeaponArchetypeDefaults.ResolveWeaponType(weapon));

        switch (attempt.action)
        {
            case WeaponNextAction.LevelUp:
                attempt.targetLevel = level + 1;
                attempt.cost = WeaponUpgradeRules.GetLevelUpCost(attempt.targetLevel, weapon.GetUpgradeCost(level), typeMaterial);
                attempt.baseChance = weapon.GetSuccessRate(level);
                attempt.failure = WeaponUpgradeRules.GetLevelFailureConsequence(attempt.targetLevel);
                break;

            case WeaponNextAction.Awaken:
                attempt.targetRarity = WeaponRarityRules.Next(rarity);
                attempt.cost = WeaponUpgradeRules.GetAwakenCost(rarity, typeMaterial);
                attempt.baseChance = WeaponUpgradeRules.GetAwakenBaseChance(rarity);
                attempt.failure = WeaponFailureConsequence.MaterialsKeepRarity;
                if (!attempt.hasAnvilKey)
                    attempt.blockedReason = "Uyandırma için Örs Parçası gerekli";
                break;

            default:
                attempt.blockedReason = "Silah en yüksek gelişimde.";
                return attempt;
        }

        // Demirci bonusu (3C, yazi-masasi-2 §1.2): Pervaz'da eli cekme karariyla yalniz silah gelistirmeye +%5.
        // Gereken tas ve taahhut siniri bonus DAHIL son etkin sansa gore hesaplanir (inceleme K29): %75 taban +%5 ile iki
        // tasta kapanir; ucuncu tas istenmez ve harcanmaz.
        float smithBonus = IliskiRules.SmithSuccessBonus(data.iliski);
        attempt.stonesNeeded = StonesNeededFor100(attempt.baseChance, smithBonus);
        attempt.stonesOwned = InventoryService.GetCount(ItemIds.TavlamaTasi);
        attempt.stonesCommitted = Mathf.Clamp(stones, 0, attempt.stonesNeeded);
        attempt.successRate = GetEffectiveSuccessChance(attempt.baseChance, attempt.stonesCommitted, smithBonus);
        attempt.goldCost = attempt.cost.gold;

        attempt.totalCost = new WeaponUpgradeCost { gold = attempt.cost.gold };
        for (int i = 0; i < attempt.cost.items.Count; i++)
            attempt.totalCost.AddItem(attempt.cost.items[i].itemId, attempt.cost.items[i].count);
        attempt.totalCost.AddItem(ItemIds.TavlamaTasi, attempt.stonesCommitted);

        int ownedGold = ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold);
        attempt.missingGold = Mathf.Max(0, attempt.totalCost.gold - ownedGold);
        for (int i = 0; i < attempt.totalCost.items.Count; i++)
        {
            ItemCostLine line = attempt.totalCost.items[i];
            int missing = line.count - InventoryService.GetCount(line.itemId);
            if (missing > 0)
                attempt.missingItems.Add(new ItemCostLine(line.itemId, missing));
        }

        attempt.canAfford = attempt.missingGold <= 0 && attempt.missingItems.Count == 0;
        return attempt;
    }

    // ===================== ISLEMLER =====================

    /// <summary>Seviye yukseltmeyi dener (nadirlik tavanina kadar). stones: taahhut edilen tavlama tasi.</summary>
    public static WeaponUpgradeResult TryUpgrade(WeaponSO weapon, int stones = 0)
    {
        return Execute(weapon, stones, WeaponNextAction.LevelUp);
    }

    /// <summary>Uyandirmayi dener (seviye nadirlik tavaninda ve Ors Parcasi sahipken). Anahtar harcanmaz.</summary>
    public static WeaponUpgradeResult TryAwaken(WeaponSO weapon, int stones = 0)
    {
        return Execute(weapon, stones, WeaponNextAction.Awaken);
    }

    private static WeaponUpgradeResult Execute(WeaponSO weapon, int stones, WeaponNextAction expected)
    {
        WeaponUpgradeAttempt attempt = BuildAttempt(weapon, stones);
        WeaponUpgradeResult result = new WeaponUpgradeResult
        {
            action = expected,
            previousLevel = attempt.currentLevel,
            resultingLevel = attempt.currentLevel,
            previousRarity = attempt.rarity,
            resultingRarity = attempt.rarity,
            finalSuccessRate = attempt.successRate
        };

        if (weapon == null || SaveManager.Instance == null)
        {
            result.message = "Silah veya kayıt verisi bulunamadı.";
            return result;
        }

        if (attempt.action != expected)
        {
            result.message = attempt.action == WeaponNextAction.Maxed
                ? "Silah en yüksek gelişimde."
                : (expected == WeaponNextAction.LevelUp ? "Önce silahı uyandırmak gerekir." : "Silah henüz uyandırma noktasında değil.");
            return result;
        }

        if (!string.IsNullOrEmpty(attempt.blockedReason))
        {
            result.message = attempt.blockedReason;
            return result;
        }

        if (!attempt.canAfford || !TrySpendAll(attempt.totalCost))
        {
            result.message = "Yeterli malzeme veya altın yok.";
            return result;
        }

        float roll = Mathf.Min(NextRoll(), 0.9999999f);
        result.executed = true;
        result.rolledValue = roll;
        result.stonesUsed = attempt.stonesCommitted;

        SaveData data = SaveManager.Instance.data;
        data.EnsureProgressionState();
        string weaponKey = WeaponKeyResolver.KeyOf(weapon);
        WeaponProgressionEntry entry = data.weaponProgressionState.GetOrCreateEntry(weaponKey);

        if (expected == WeaponNextAction.LevelUp)
        {
            LevelAttemptResult res = WeaponUpgradeRules.ResolveLevelAttempt(attempt.currentLevel, attempt.rarity, roll, attempt.successRate);
            result.succeeded = res.outcome == WeaponAttemptOutcome.Success;
            result.resultingLevel = res.newLevel;
            result.levelDowngraded = res.outcome == WeaponAttemptOutcome.FailedLevelDropped;

            if (res.newLevel != attempt.currentLevel)
                data.SetWeaponLevel(weaponKey, res.newLevel);

            if (result.succeeded)
                result.message = "Yükseltme başarılı! +" + res.newLevel;
            else if (result.levelDowngraded)
                result.message = "Yükseltme başarısız! Malzemeler gitti, silah +" + res.newLevel + " seviyesine düştü.";
            else
                result.message = res.heldByFloor
                    ? "Yükseltme başarısız! Malzemeler gitti; silah nadirlik tabanında kaldı."
                    : "Yükseltme başarısız! Malzemeler gitti.";

            entry.highestUpgradeLevel = Mathf.Max(entry.highestUpgradeLevel, res.newLevel);
        }
        else
        {
            AwakenAttemptResult res = WeaponUpgradeRules.ResolveAwakenAttempt(attempt.rarity, roll, attempt.successRate);
            result.succeeded = res.outcome == WeaponAttemptOutcome.Success;
            result.resultingRarity = res.newRarity;
            IliskiRules.NoteAwakenAttempt(data.iliski, data.dayIndex, attempt.successRate, result.succeeded); // Silahtar (3C)
            result.message = result.succeeded
                ? "Uyandırma başarılı! Silah artık " + WeaponRarityRules.GetDisplayName(res.newRarity) + "."
                : "Uyandırma başarısız! Malzemeler gitti; nadirlik düşmedi.";
        }

        // Nadirligi her zaman acik yaz (bos kayit seviyeden turetilirdi; seviye dusunce nadirlik kaymasin).
        entry.rarity = WeaponRarityRules.ToKey(result.resultingRarity);

        if (!result.succeeded)
            entry.failureCount++;

        SaveManager.Instance.Save();
        return result;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
    /// <summary>
    /// Developer Mode sabit zar (yalniz editor/development/test build; yayin build'inde yok). Doluysa siradaki Demirci
    /// zari bu degerdir ve tek kullanimda bosalir. Bos (normal oyun) iken zar UnityEngine.Random'dan gelir, davranis ayni.
    /// Yalniz DevSmith yazar (test oturumunda, cagridan hemen once; finally ile bosaltir).
    /// </summary>
    public static float? DevNextRoll;
#endif

    private static float NextRoll()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
        if (DevNextRoll.HasValue)
        {
            float v = DevNextRoll.Value;
            DevNextRoll = null;
            return v;
        }
#endif
        return UnityEngine.Random.value;
    }

    /// <summary>Hepsi ya da hicbiri: once yeterlilik, sonra harcama; kayit cagirana birakilir.</summary>
    private static bool TrySpendAll(WeaponUpgradeCost cost)
    {
        if (cost == null)
            return false;

        if (!ProgressionResourceWalletService.HasPersistentAmount(ProgressionResourceType.Gold, cost.gold))
            return false;

        for (int i = 0; i < cost.items.Count; i++)
        {
            if (InventoryService.GetCount(cost.items[i].itemId) < cost.items[i].count)
                return false;
        }

        ProgressionResourceWalletService.SpendPersistentResource(ProgressionResourceType.Gold, cost.gold, false);
        for (int i = 0; i < cost.items.Count; i++)
            InventoryService.TrySpend(cost.items[i].itemId, cost.items[i].count, false);
        return true;
    }
}
