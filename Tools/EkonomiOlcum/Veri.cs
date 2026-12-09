// K30/K33 olcumu: veri_cevir.py'nin urettigi ekonomi-veri.json modeli (alan adlari varlik alanlariyla ayni).
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

public sealed class VEnemy
{
    public string file, enemyName, routeCounterpart, lootTable;
    public bool hasPrefab, prefabHasEnemyBase, prefabHasEnemyBoss, duelCapable, countsForProgression, eliteEligible, hasBossProfile, bossIsMirror;
    public float maxHealth, damage, moveSpeed, attackRange, eliteCostMultiplier;
    public int goldDrop, combatClass, faction;
}

public sealed class VBias { public int key, weaponType; public float multiplier; }
public sealed class VLootEntry { public string itemId; public float weight; public int minCount, maxCount; public List<VBias> biases; }
public sealed class VGuaranteed { public string itemId; public int count; public bool onlyIfNotOwned; }
public sealed class VLoot
{
    public float dropChance, maxBiasMultiplier;
    public int rolls;
    public List<VLootEntry> entries;
    public List<VGuaranteed> guaranteed;
}

public sealed class VGroup { public string enemy, eliteProfile; public int eliteSpawnMode, count; public float eliteChance, spawnDelay; public bool isElite; }
public sealed class VWave { public float waveDelay; public List<VGroup> groups; }
public sealed class VRoom
{
    public string file, roomName, prefab;
    public List<VWave> waves;
    public bool isBossRoom;
    public int encounterType, difficulty, densityKind, goldReward, extraKillGold;
    public int? doorCount;
    public Dictionary<string, JsonElement> eliteSpawnConfig;
}

public sealed class VRoute { public List<string> rooms; public string parentBossRoom, otherParentBossRoom, finalBossRoom; }
public sealed class VChapter { public List<string> commonRooms; public string formChoiceBossRoom, echoBossRoom; public VRoute human, demon; }

public sealed class VWeapon
{
    public string file, name, weaponName, weaponId;
    public int weaponType, price;
    public List<int> upgradeCosts, overrideUpgradeCosts;
    public List<float> successRates, overrideSuccessRates;
    public bool overrideUseArrays, hasKit;
}

public sealed class VItem { public int buyPrice, sellPrice; public bool isUnique; }

public sealed class VShop
{
    public List<ShopBaseEntry> baseEntries;
    public List<ShopDailyEntry> dailyPool;
    public int dailySlotCount;
    public List<ShopSpecialEntry> specials;
}

public sealed class VData
{
    public Dictionary<string, VEnemy> enemies;
    public Dictionary<string, VLoot> lootTables;
    public Dictionary<string, VRoom> rooms;
    public VChapter chapter;
    public List<VWeapon> weapons;
    public Dictionary<string, VItem> items;
    public VShop shop;
    public int goldRewardDefaultAmount;
    public List<string> possibleRewards;
    public float routeEnemySwapChance;
    public List<string> anomalies;

    public static VData Load(string path)
    {
        var opt = new JsonSerializerOptions { IncludeFields = true, PropertyNameCaseInsensitive = false };
        return JsonSerializer.Deserialize<VData>(File.ReadAllText(path), opt);
    }

    /// <summary>LootTableAdapter.FromSO ile ayni alan eslemesi (asset tablosu -> saf LootRollTable).</summary>
    public static LootRollTable ToRollTable(VLoot so)
    {
        if (so == null) return null;
        var t = new LootRollTable { dropChance = so.dropChance, rolls = so.rolls, maxBiasMultiplier = so.maxBiasMultiplier };
        if (so.entries != null)
            foreach (VLootEntry e in so.entries)
            {
                var r = new LootRollEntry(e.itemId, e.weight, e.minCount, e.maxCount);
                if (e.biases != null)
                    foreach (VBias b in e.biases)
                        r.biases.Add(new LootRollBias { key = (LootBiasKey)b.key, weaponType = (WeaponType)b.weaponType, multiplier = b.multiplier });
                t.entries.Add(r);
            }
        if (so.guaranteed != null)
            foreach (VGuaranteed g in so.guaranteed)
                t.guaranteed.Add(new LootRollGuaranteed { itemId = g.itemId, count = g.count, onlyIfNotOwned = g.onlyIfNotOwned });
        return t;
    }
}
