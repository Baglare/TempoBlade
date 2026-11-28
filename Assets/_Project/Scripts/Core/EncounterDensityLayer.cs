using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Calisma ani oda yogunlugu katmani (F3, belge 7.1). Asset'lere dokunmadan RoomManager'in dalga planini hedef yogunluga
/// indirir (CombatRulesSO.density acikken):
///  - Dalga ust siniri: ilk ve son dalga (ve boss dalgasi) kalir, aradakiler esit aralikla.
///  - Dalga ici secim: elit/boss/mini boss her zaman kalir; cesitlilik icin once her turden biri (EncounterDensity.Select).
///  - Nadir kalabalik: normal odalarin son dalgasi, oda + run sirasindan tohumlu kararla 6-8 dusman.
///  - Sinif carpanlari: tek dusman birkac anlamli alisveris sursun diye olculu can/hasar (CombatRulesSO.classTuning).
///  - Altin: oda toplam altini (asset'teki butun dalgalar) kalan dusmanlara dagitilir; oda geliri ayni kalir.
/// Ganimet tablosu ve XP olum basina oldugu icin azalir (rapora bakin).
/// </summary>
public static class EncounterDensityLayer
{
    /// <summary>Oda plani: calistirilacak dalga indeksleri ve dalga basina altin hedefi.</summary>
    public sealed class RoomPlan
    {
        public readonly List<int> waves = new List<int>();
        public readonly Dictionary<int, int> waveGoldTarget = new Dictionary<int, int>();
        public bool enabled;
        public int seed;
    }

    public static bool Enabled
    {
        get
        {
            EncounterDensityRules r = CombatRules.Asset.density;
            return r != null && r.enabled;
        }
    }

    private static bool IsBossType(EnemySO so)
    {
        if (so == null) return false;
        if (so.combatClass == EnemyCombatClass.Boss || so.combatClass == EnemyCombatClass.MiniBoss || so.bossProfile != null) return true;
        return so.prefab != null && so.prefab.GetComponent<EnemyBoss>() != null;
    }

    private static int WaveGold(RoomWave wave)
    {
        int g = 0;
        if (wave == null || wave.enemyGroups == null) return 0;
        foreach (EnemySpawn s in wave.enemyGroups)
            if (s != null && s.enemyType != null && s.count > 0)
                g += Mathf.Max(0, s.enemyType.goldDrop) * s.count;
        return g;
    }

    private static bool WaveHasBoss(RoomWave wave)
    {
        if (wave == null || wave.enemyGroups == null) return false;
        foreach (EnemySpawn s in wave.enemyGroups)
            if (s != null && s.count > 0 && IsBossType(s.enemyType))
                return true;
        return false;
    }

    public static RoomPlan BuildRoomPlan(RoomSO room)
    {
        RoomPlan plan = new RoomPlan();
        if (room == null || room.waves == null) return plan;
        int n = room.waves.Count;
        plan.enabled = Enabled;
        int cleared = RunManager.Instance != null ? RunManager.Instance.roomsCleared : 0;
        plan.seed = EncounterDensity.StableHash(room.name) ^ (cleared * 7919);

        if (!plan.enabled)
        {
            for (int i = 0; i < n; i++) plan.waves.Add(i);
            return plan;
        }

        EncounterDensityRules r = CombatRules.Asset.density;
        DensityEncounter e = (DensityEncounter)(int)room.encounterType;
        int cap = r.maxWaves != null && r.maxWaves.Length > 0 ? r.maxWaves[Mathf.Clamp((int)e, 0, r.maxWaves.Length - 1)] : 0;
        List<bool> mustKeep = new List<bool>(n);
        for (int i = 0; i < n; i++) mustKeep.Add(WaveHasBoss(room.waves[i]));
        plan.waves.AddRange(EncounterDensity.SelectWaves(n, cap, mustKeep));

        // Oda altinini koru: butun dalgalarin altini kalan dalgalara ozgun paylariyla dagitilir.
        if (CombatRules.Asset.preserveRoomGold)
        {
            int total = 0, kept = 0;
            for (int i = 0; i < n; i++) total += WaveGold(room.waves[i]);
            total += Mathf.Max(0, room.extraKillGold); // asset'e yazilmis yogunlugun tasidigi altin
            foreach (int w in plan.waves) kept += WaveGold(room.waves[w]);
            foreach (int w in plan.waves)
            {
                int wg = WaveGold(room.waves[w]);
                plan.waveGoldTarget[w] = kept > 0 ? Mathf.RoundToInt(wg * (total / (float)kept)) : wg;
            }
        }
        return plan;
    }

    /// <summary>
    /// Dalga plani yerinde azaltilir. Donus: her kalan girdinin olumde verecegi altin (yogunluk kapaliysa null).
    /// crowd: bu dalga nadir kalabalik mi (direktor butcesi 4/3).
    /// </summary>
    public static int[] ApplyToWave(List<EliteSpawnPlanEntry> spawnPlan, RoomSO room, RoomPlan roomPlan, int planIndex, int waveIndex, out bool crowd)
    {
        crowd = false;
        if (spawnPlan == null || room == null || roomPlan == null || !roomPlan.enabled) return null;
        EncounterDensityRules r = CombatRules.Asset.density;

        List<int> valid = new List<int>();
        List<DensityEntry> entries = new List<DensityEntry>();
        for (int i = 0; i < spawnPlan.Count; i++)
        {
            EliteSpawnPlanEntry p = spawnPlan[i];
            if (p == null || p.enemyType == null || p.enemyType.prefab == null) continue;
            bool boss = IsBossType(p.enemyType);
            valid.Add(i);
            entries.Add(new DensityEntry
            {
                typeKey = p.enemyType.name,
                mustKeep = boss || p.isElite,
                isBoss = boss,
                isElite = p.isElite,
                goldDrop = Mathf.Max(0, p.enemyType.goldDrop)
            });
        }

        DensityEncounter e = (DensityEncounter)(int)room.encounterType;
        int difficulty = (int)room.difficulty;
        bool isLast = planIndex == roomPlan.waves.Count - 1;
        crowd = EncounterDensity.IsCrowd(r, e, roomPlan.seed, isLast, entries.Count);
        int target = EncounterDensity.TargetCount(r, e, difficulty, planIndex, entries, crowd);
        List<int> keep = EncounterDensity.Select(entries, target);

        List<EliteSpawnPlanEntry> reduced = new List<EliteSpawnPlanEntry>(keep.Count);
        List<int> weights = new List<int>(keep.Count);
        foreach (int k in keep)
        {
            reduced.Add(spawnPlan[valid[k]]);
            weights.Add(entries[k].goldDrop);
        }

        spawnPlan.Clear();
        spawnPlan.AddRange(reduced);

        int targetGold;
        if (!roomPlan.waveGoldTarget.TryGetValue(waveIndex, out targetGold))
        {
            targetGold = 0;
            foreach (int w in weights) targetGold += w;
        }
        return EncounterDensity.DistributeGold(weights, targetGold);
    }

    /// <summary>Sinif carpanlarini ve dagitilan altini dogan dusmana uygular (Start'tan once).</summary>
    public static void ApplyTuning(EnemyBase enemy, EliteSpawnPlanEntry entry, int gold)
    {
        if (enemy == null || !Enabled) return;
        EnemyCombatClass c = entry != null && entry.isElite ? EnemyCombatClass.Elite
            : (entry != null && IsBossType(entry.enemyType) ? EnemyCombatClass.Boss
            : (entry != null && entry.enemyType != null ? entry.enemyType.combatClass : EnemyCombatClass.Normal));
        EnemyClassTuning t = CombatRules.Asset.classTuning ?? new EnemyClassTuning();
        enemy.ApplyDensityTuning(t.Health((int)c), t.Damage((int)c), gold);
    }
}
