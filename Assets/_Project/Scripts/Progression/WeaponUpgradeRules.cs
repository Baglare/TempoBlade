using System;
using System.Collections.Generic;

/// <summary>Demircide siradaki islem: seviye yukseltme, uyandirma ya da silah tamamen gelismis.</summary>
public enum WeaponNextAction
{
    LevelUp,
    Awaken,
    Maxed
}

/// <summary>Basarisizlik sonucu: yalniz malzeme, malzeme + seviye kaybi ya da (uyandirma) nadirlik dusmeden malzeme kaybi.</summary>
public enum WeaponFailureConsequence
{
    MaterialsOnly,
    MaterialsAndLevel,
    MaterialsKeepRarity
}

public enum WeaponAttemptOutcome
{
    /// <summary>Islem yapilamaz (tavan, eksik sart); hicbir sey degismez.</summary>
    Invalid,
    Success,
    /// <summary>Basarisiz: malzeme gitti, seviye/nadirlik ayni.</summary>
    FailedMaterialsLost,
    /// <summary>Basarisiz: malzeme gitti ve silah bir seviye dustu.</summary>
    FailedLevelDropped
}

/// <summary>Bir malzeme satiri: esya kimligi + adet.</summary>
public struct ItemCostLine
{
    public string itemId;
    public int count;

    public ItemCostLine(string itemId, int count)
    {
        this.itemId = itemId;
        this.count = count;
    }
}

/// <summary>Bir islemin toplam bedeli: altin + malzeme satirlari (ayni kimlik tek satirda birlesir).</summary>
public sealed class WeaponUpgradeCost
{
    public int gold;
    public readonly List<ItemCostLine> items = new List<ItemCostLine>();

    public void AddItem(string itemId, int count)
    {
        if (string.IsNullOrEmpty(itemId) || count <= 0)
            return;

        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].itemId == itemId)
            {
                items[i] = new ItemCostLine(itemId, items[i].count + count);
                return;
            }
        }

        items.Add(new ItemCostLine(itemId, count));
    }
}

public struct LevelAttemptResult
{
    public int newLevel;
    public WeaponAttemptOutcome outcome;
    /// <summary>Seviye kaybi olacakti ama nadirlik tabani engelledi (malzeme yine gitti).</summary>
    public bool heldByFloor;
}

public struct AwakenAttemptResult
{
    public WeaponRarity newRarity;
    public WeaponAttemptOutcome outcome;
}

/// <summary>
/// Silah yukseltme ve uyandirma kurallari. SAF C# (UnityEngine ve Random yok): zar degeri disaridan [0,1) verilir,
/// konsol testinde calisir. WeaponSO'ya bagimli degildir; sayilar ve enum alir.
/// </summary>
public static class WeaponUpgradeRules
{
    // ===================== AYARLANABILIR SAYILAR (calisma degerleri; denge testinde buradan degistir) =====================

    /// <summary>Her Tavlama Tasi'nin basari yuzdesine kattigi puan.</summary>
    public const int StoneBonusPercent = 10;

    /// <summary>Bu hedef seviyeden itibaren (dahil) basarisizlik seviye de dusurur.</summary>
    public const int LevelLossFromTarget = 9;

    /// <summary>Bu hedef seviyeden itibaren (dahil) tur malzemesi de gerekir.</summary>
    public const int TypeMaterialFromTarget = 4;

    /// <summary>Yemin degistirme bedeli (altin). Ilk secim ucretsizdir.</summary>
    public const int OathChangeGold = 400;

    // Uyandirma tablolari: indeks = HEDEF nadirlik (1 Nadir, 2 Destansi, 3 Efsanevi, 4 Mitik); 0 kullanilmaz.
    private static readonly int[] AwakenTypeMaterial = { 0, 3, 6, 10, 15 };
    private static readonly int[] AwakenEssence = { 0, 0, 1, 2, 4 };
    private static readonly int[] AwakenGold = { 0, 150, 400, 900, 2000 };
    private static readonly float[] AwakenBaseChance = { 0f, 0.9f, 0.75f, 0.6f, 0.45f };

    // ===================== DURUM SORGULARI =====================

    /// <summary>Seviye yukseltilebilir mi: mevcut nadirligin tavaninin ve +15'in altinda.</summary>
    public static bool CanLevelUp(int level, WeaponRarity rarity)
    {
        return level < WeaponRarityRules.GetLevelCap(rarity) && level < WeaponRarityRules.MaxLevel;
    }

    /// <summary>Silah uyandirma noktasinda mi (seviye = nadirlik tavani, nadirlik Mitik degil); anahtar sorulmaz.</summary>
    public static bool IsAtAwakenPoint(int level, WeaponRarity rarity)
    {
        return rarity < WeaponRarity.Mitik && level >= WeaponRarityRules.GetLevelCap(rarity);
    }

    /// <summary>Uyandirilabilir mi: uyandirma noktasinda ve benzersiz Ors Parcasi var.</summary>
    public static bool CanAwaken(int level, WeaponRarity rarity, bool hasAnvilKey)
    {
        return hasAnvilKey && IsAtAwakenPoint(level, rarity);
    }

    public static WeaponNextAction GetNextAction(int level, WeaponRarity rarity)
    {
        if (CanLevelUp(level, rarity))
            return WeaponNextAction.LevelUp;
        return IsAtAwakenPoint(level, rarity) ? WeaponNextAction.Awaken : WeaponNextAction.Maxed;
    }

    // ===================== BEDELLER =====================

    /// <summary>Hedef seviyeye yukseltme bedeli. goldCost: WeaponSO.GetUpgradeCost(mevcut seviye); typeMaterialId: ItemIds.TypeMaterialFor(tur).</summary>
    public static WeaponUpgradeCost GetLevelUpCost(int targetLevel, int goldCost, string typeMaterialId)
    {
        WeaponUpgradeCost cost = new WeaponUpgradeCost { gold = Math.Max(0, goldCost) };
        cost.AddItem(ItemIds.HamDemir, 1 + targetLevel / 3);
        if (targetLevel >= TypeMaterialFromTarget)
            cost.AddItem(typeMaterialId, Math.Max(1, targetLevel / 4));
        return cost;
    }

    /// <summary>Mevcut nadirlikten bir ustune uyandirma bedeli (ornek: Normal -> Nadir 3 tur malzemesi + 150 altin).</summary>
    public static WeaponUpgradeCost GetAwakenCost(WeaponRarity current, string typeMaterialId)
    {
        int t = TargetIndex(current);
        WeaponUpgradeCost cost = new WeaponUpgradeCost { gold = AwakenGold[t] };
        cost.AddItem(typeMaterialId, AwakenTypeMaterial[t]);
        cost.AddItem(ItemIds.UyanisOzu, AwakenEssence[t]);
        return cost;
    }

    /// <summary>Uyandirmanin taban basari sansi (mevcut nadirlikten ustune).</summary>
    public static float GetAwakenBaseChance(WeaponRarity current)
    {
        return AwakenBaseChance[TargetIndex(current)];
    }

    private static int TargetIndex(WeaponRarity current)
    {
        int t = (int)WeaponRarityRules.Next(current);
        if (t < 1) t = 1;
        if (t > 4) t = 4;
        return t;
    }

    // ===================== BASARI SANSI =====================

    /// <summary>Taban sans + tas katkisi, 0..1 araliginda.</summary>
    public static float GetSuccessChance(float baseChance, int stonesCommitted)
    {
        float value = baseChance + Math.Max(0, stonesCommitted) * (StoneBonusPercent / 100f);
        if (value < 0f) return 0f;
        if (value > 0.9999f) return 1f; // kayan nokta artigi "garanti"yi bozmasin
        return value;
    }

    /// <summary>Basariyi %100'e cikarmak icin gereken tas sayisi.</summary>
    public static int StonesNeededFor100(float baseChance)
    {
        // Yuvarlanmis yuzde uzerinden degil gercek oran uzerinden: %89,6 icin bir tas yetmez, iki gerekir.
        int stones = 0;
        while (stones < 100 && GetSuccessChance(baseChance, stones) < 1f)
            stones++;
        return stones;
    }

    // ===================== BASARISIZLIK =====================

    /// <summary>Hedef seviye icin basarisizlik sonucu (arayuz metni icin).</summary>
    public static WeaponFailureConsequence GetLevelFailureConsequence(int targetLevel)
    {
        return targetLevel >= LevelLossFromTarget ? WeaponFailureConsequence.MaterialsAndLevel : WeaponFailureConsequence.MaterialsOnly;
    }

    // ===================== COZUMLEME =====================

    /// <summary>
    /// Seviye denemesi. roll [0,1); roll &lt; chance ise basari. Basarisizlikta hedef seviye 9+ ise bir seviye duser
    /// ama mevcut nadirligin tabaninin altina inmez. Silah yok olmaz.
    /// </summary>
    public static LevelAttemptResult ResolveLevelAttempt(int level, WeaponRarity rarity, float roll, float chance)
    {
        LevelAttemptResult result = new LevelAttemptResult { newLevel = level, outcome = WeaponAttemptOutcome.Invalid };
        if (!CanLevelUp(level, rarity))
            return result;

        int target = level + 1;
        if (roll < chance)
        {
            result.newLevel = target;
            result.outcome = WeaponAttemptOutcome.Success;
            return result;
        }

        if (GetLevelFailureConsequence(target) == WeaponFailureConsequence.MaterialsAndLevel)
        {
            int floor = WeaponRarityRules.GetLevelFloor(rarity);
            if (level - 1 >= floor)
            {
                result.newLevel = level - 1;
                result.outcome = WeaponAttemptOutcome.FailedLevelDropped;
                return result;
            }

            result.heldByFloor = true;
        }

        result.outcome = WeaponAttemptOutcome.FailedMaterialsLost;
        return result;
    }

    /// <summary>Uyandirma denemesi. Basarisizlikta yalniz malzeme gider; nadirlik asla dusmez.</summary>
    public static AwakenAttemptResult ResolveAwakenAttempt(WeaponRarity rarity, float roll, float chance)
    {
        AwakenAttemptResult result = new AwakenAttemptResult { newRarity = rarity, outcome = WeaponAttemptOutcome.Invalid };
        if (rarity >= WeaponRarity.Mitik)
            return result;

        if (roll < chance)
        {
            result.newRarity = WeaponRarityRules.Next(rarity);
            result.outcome = WeaponAttemptOutcome.Success;
        }
        else
        {
            result.outcome = WeaponAttemptOutcome.FailedMaterialsLost;
        }

        return result;
    }
}
