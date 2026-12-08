using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Calisma ani oda yogunlugu katmani (F3, belge 7.1; V3 P7 tasarim 6.3). Asset'lere dokunmadan RoomManager'in dalga
/// planini yogunluk turunun hedefine getirir (CombatRulesSO.density acikken):
///  - Yogunluk turu: normal oda Karma (6-10), elit / mini boss / boss oncesi Teknik (3-5), nadir kalabalik Kalabalik
///    (10-18, zayif); RoomSO.densityKind Auto disindaysa onu kullanir. V2'nin butun odalari 3-4 dusmana kucultmesi kalkti.
///  - Dalga ust siniri: ilk ve son dalga (ve boss dalgasi) kalir, aradakiler esit aralikla (maxWavesV3).
///  - Dalga ici secim: elit/boss/mini boss her zaman kalir; cesitlilik icin once her turden biri (EncounterDensity.Select).
///  - Duello: normal odanin ilk dalgasi, katilan oda ya da tohumlu kucuk olasilikla tek Elit duellocu (CombatRulesSO.duel).
///  - Tohum: kalabalik ve duello zarlari oda adi + kosu sirasi + kosu tohumundan (RunManager.EncounterSeed) gelir. Ayni
///    kosu tohumu ayni plani verir, baska kosu baska kurabilir; oda sirasi, boss ve rota etkilenmez (K25).
///  - Sinif carpanlari: normal dusman taban (kucultme telafisi yok), kalabaliktaki normal dusman zayif (CombatRulesSO.classTuning).
///  - Altin: oda toplam altini (asset'teki butun dalgalar) kalan dusmanlara dagitilir; oda geliri ayni kalir.
///  - Olum odulu (XP): asset'teki planli dusman sayisi kalan dalgalara paylastirilir; kucultulen dalgada dusman basi olum
///    odulu carpani (EnemyBase.DensityRewardScale, SkillXpLedger.KillXpScale) oda toplamini korur. Ganimet tablosu olum basidir.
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
        /// <summary>Kimseyi dogurmayan dalgalarin devreden altini (sonraki doguran dalgaya eklenir).</summary>
        public int carryGold;
        /// <summary>Altin korunuyor mu (waveGoldTarget tam toplamli dagitim).</summary>
        public bool preserveGold;
        /// <summary>Duello dalgasinin tek girdisi (yoksa null) ve dalga sirasi.</summary>
        public EliteSpawnPlanEntry duelEntry;
        public int duelWave = -1;
        /// <summary>
        /// V3 P7: kalan dalgalarin oda olum odulu payi (dusman esdegeri; asset'teki butun dalgalarin planli dusman sayisi
        /// kalan dalgalara dagitilir). Dalga kuculdukce dusman basi XP carpani buyur, oda toplami korunur.
        /// </summary>
        public readonly Dictionary<int, int> waveRewardShare = new Dictionary<int, int>();
        /// <summary>Son uygulanan dalganin yogunluk turu ve dusman basi olum odulu carpani.</summary>
        public DensityKind waveKind = DensityKind.Mixed;
        public float waveRewardScale = 1f;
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

    private static int WaveEnemyCount(RoomWave wave)
    {
        int c = 0;
        if (wave == null || wave.enemyGroups == null) return 0;
        foreach (EnemySpawn s in wave.enemyGroups)
            if (s != null && s.enemyType != null && s.enemyType.prefab != null && s.count > 0)
                c += s.count;
        return c;
    }

    private static bool WaveHasBoss(RoomWave wave)
    {
        if (wave == null || wave.enemyGroups == null) return false;
        foreach (EnemySpawn s in wave.enemyGroups)
            if (s != null && s.count > 0 && IsBossType(s.enemyType))
                return true;
        return false;
    }

    // Zorunlu elit (EliteSpawnMode.ForceElite) dalga seciminden ONCE isaretlenir: elitin dalgasi asla elenmez.
    private static bool WaveHasForcedElite(RoomWave wave)
    {
        if (wave == null || wave.enemyGroups == null) return false;
        foreach (EnemySpawn s in wave.enemyGroups)
            if (s != null && s.count > 0 && s.enemyType != null && s.eliteSpawnMode == EliteSpawnMode.ForceElite)
                return true;
        return false;
    }

    // Dalga gercekten dusman dogurabilir mi (gecerli tur ve prefab): dogurmayan dalga altin payi almaz.
    private static bool WaveCanSpawn(RoomWave wave)
    {
        if (wave == null || wave.enemyGroups == null) return false;
        foreach (EnemySpawn s in wave.enemyGroups)
            if (s != null && s.count > 0 && s.enemyType != null && s.enemyType.prefab != null)
                return true;
        return false;
    }

    public static RoomPlan BuildRoomPlan(RoomSO room)
    {
        RoomPlan plan = new RoomPlan();
        if (room == null || room.waves == null) return plan;
        int n = room.waves.Count;
        plan.enabled = Enabled;
        RunManager run = RunManager.Instance;
        int cleared = run != null ? run.roomsCleared : 0;
        // K25: kalabalik / duello zarlari kosu tohumundan beslenir (ayni tohum + ayni oda + ayni sira = ayni plan).
        plan.seed = EncounterDensity.RoomSeed(room.name, cleared, run != null ? run.EncounterSeed : EncounterDensity.FixedRunSeed);

        if (!plan.enabled)
        {
            for (int i = 0; i < n; i++) plan.waves.Add(i);
            return plan;
        }

        EncounterDensityRules r = CombatRules.Asset.density;
        DensityEncounter e = (DensityEncounter)(int)room.encounterType;
        // V3 P7: dalga ust siniri yogunluk turuyle buyuyen dalgalara gore (maxWavesV3; eski maxWaves okunmaz).
        int cap = EncounterDensity.WaveCap(r, e);
        List<bool> mustKeep = new List<bool>(n);
        for (int i = 0; i < n; i++) mustKeep.Add(WaveHasBoss(room.waves[i]) || WaveHasForcedElite(room.waves[i]));
        plan.waves.AddRange(EncounterDensity.SelectWaves(n, cap, mustKeep));

        // V3 P7 olum odulu payi: butun dalgalarin planli dusman sayisi kalan (dogurabilen) dalgalara dagitilir.
        {
            int totalPlanned = 0;
            List<int> planned = new List<int>(n);
            List<bool> canSpawn = new List<bool>(n);
            for (int i = 0; i < n; i++)
            {
                int c = WaveEnemyCount(room.waves[i]);
                planned.Add(c);
                canSpawn.Add(WaveCanSpawn(room.waves[i]));
                totalPlanned += c;
            }
            int[] shares = EncounterDensity.WaveGoldTargets(plan.waves, planned, canSpawn, totalPlanned);
            for (int k = 0; k < plan.waves.Count; k++) plan.waveRewardShare[plan.waves[k]] = shares[k];
        }

        // Oda altinini koru: butun dalgalarin altini, gercekten dogurabilen kalan dalgalara TEK SEFERDE ve toplam tam
        // tutularak dagitilir (dalga basina ayri yuvarlama toplami bozuyordu).
        if (CombatRules.Asset.preserveRoomGold)
        {
            plan.preserveGold = true;
            int total = 0;
            List<int> waveGold = new List<int>(n);
            List<bool> spawnable = new List<bool>(n);
            for (int i = 0; i < n; i++)
            {
                int g = WaveGold(room.waves[i]);
                waveGold.Add(g);
                spawnable.Add(WaveCanSpawn(room.waves[i]));
                total += g;
            }
            total += Mathf.Max(0, room.extraKillGold); // asset'e yazilmis yogunlugun tasidigi altin
            int[] targets = EncounterDensity.WaveGoldTargets(plan.waves, waveGold, spawnable, total);
            for (int k = 0; k < plan.waves.Count; k++) plan.waveGoldTarget[plan.waves[k]] = targets[k];
        }
        return plan;
    }

    /// <summary>Dalga hic dogurmadan gecildi (bos dalga): altin payi sonraki doguran dalgaya devreder.</summary>
    public static void NoteWaveSkipped(RoomPlan roomPlan, int waveIndex)
    {
        if (roomPlan == null || !roomPlan.enabled || !roomPlan.preserveGold) return;
        int target;
        if (!roomPlan.waveGoldTarget.TryGetValue(waveIndex, out target)) return;
        EncounterDensity.ResolveWaveGold(target, ref roomPlan.carryGold, 0);
        roomPlan.waveGoldTarget[waveIndex] = 0; // ayni pay iki kez devretmesin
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
        List<int> keep = TryDuel(spawnPlan, valid, entries, room, roomPlan, planIndex, crowd);
        roomPlan.waveKind = keep != null ? DensityKind.Duel : EncounterDensity.KindOf(e, crowd, room.densityKind);
        // RoomSO'nun Kalabalik tercihi direktore de kalabalik dalga olarak bildirilir (butce, sinif carpani).
        if (roomPlan.waveKind == DensityKind.Crowd) crowd = true;
        if (keep == null)
        {
            int target = EncounterDensity.TargetCount(r, e, difficulty, planIndex, entries, crowd, room.densityKind);
            keep = EncounterDensity.Select(entries, target);
        }
        // V3 P7: dalganin oda olum odulu payi kalan dusmanlara bolunur (kucuk dalgada dusman basi XP artar, toplam korunur).
        int share;
        roomPlan.waveRewardScale = roomPlan.waveRewardShare.TryGetValue(waveIndex, out share)
            ? EncounterDensity.KillRewardScale(share, keep.Count, r.maxKillRewardScaleV3) : 1f;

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
        if (roomPlan.preserveGold && roomPlan.waveGoldTarget.TryGetValue(waveIndex, out targetGold))
        {
            roomPlan.waveGoldTarget[waveIndex] = 0; // pay bir kez kullanilir
            // Kimseyi dogurmayan dalga payini kaybetmez: devreye eklenir; doguran dalga devri de alir.
            targetGold = EncounterDensity.ResolveWaveGold(targetGold, ref roomPlan.carryGold, reduced.Count);
        }
        else
        {
            targetGold = 0;
            foreach (int w in weights) targetGold += w;
        }
        return EncounterDensity.DistributeGold(weights, targetGold);
    }

    /// <summary>Sinif carpanlarini ve dagitilan altini dogan dusmana uygular (Start'tan once).</summary>
    public static void ApplyTuning(EnemyBase enemy, EliteSpawnPlanEntry entry, int gold, RoomPlan roomPlan = null)
    {
        if (enemy == null || !Enabled) return;
        EnemyCombatClass c = entry != null && entry.isElite ? EnemyCombatClass.Elite
            : (entry != null && IsBossType(entry.enemyType) ? EnemyCombatClass.Boss
            : (entry != null && entry.enemyType != null ? entry.enemyType.combatClass : EnemyCombatClass.Normal));
        EnemyClassTuning t = CombatRules.Asset.classTuning ?? new EnemyClassTuning();
        // V3 P7: kalabalik dalganin normal dusmani zayif; V2'nin kucultme telafisi (normal x1.3 can) kalkti.
        DensityKind kind = roomPlan != null ? roomPlan.waveKind : DensityKind.Mixed;
        float hp = t.Health((int)c, kind), dmg = t.Damage((int)c, kind);
        if (IsDuelEntry(roomPlan, entry))
        {
            DuelEncounterRules d = CombatRules.Asset.duel ?? new DuelEncounterRules();
            hp *= Mathf.Max(0.1f, d.healthMultiplier);
            dmg *= Mathf.Max(0.1f, d.damageMultiplier);
        }
        enemy.ApplyDensityTuning(hp, dmg, gold, roomPlan != null ? roomPlan.waveRewardScale : 1f);
    }

    // ───────────────────────── duello ─────────────────────────

    /// <summary>Duelloya yatkin aileler (belge 10.2): Duelist, Warden, Berserker, Assassin.</summary>
    public static bool IsDuelCapable(EnemySO so)
    {
        if (so == null || so.prefab == null) return false;
        GameObject p = so.prefab;
        return p.GetComponent<EnemyDuelist>() != null || p.GetComponent<EnemyWarden>() != null
            || p.GetComponent<EnemyBerserker>() != null || p.GetComponent<EnemyAssassin>() != null;
    }

    public static bool IsDuelEntry(RoomPlan roomPlan, EliteSpawnPlanEntry entry)
    {
        return roomPlan != null && entry != null && roomPlan.duelEntry == entry;
    }

    /// <summary>
    /// Duello kurali (EncounterDensity.IsDuel): uyarsa dalga tek girdiye iner, girdi elit yapilir (kendi profili, yoksa
    /// CombatRulesSO.duelFallbackEliteProfile) ve tutulacak indeks listesi doner; uymazsa null. Altin ApplyToWave'de ayni
    /// yoldan dagitilir (dalganin butun payi duellocuya).
    /// </summary>
    private static List<int> TryDuel(List<EliteSpawnPlanEntry> spawnPlan, List<int> valid, List<DensityEntry> entries, RoomSO room,
        RoomPlan roomPlan, int planIndex, bool crowd)
    {
        DuelEncounterRules d = CombatRules.Asset.duel;
        if (d == null || !d.enabled) return null;
        EliteProfileSO fallback = CombatRules.Asset.duelFallbackEliteProfile;
        List<bool> capable = new List<bool>(entries.Count);
        List<bool> canElite = new List<bool>(entries.Count);
        List<bool> isElite = new List<bool>(entries.Count);
        List<bool> mustKeep = new List<bool>(entries.Count);
        bool otherMustKeep = false;
        bool anyCandidate = false;
        for (int k = 0; k < entries.Count; k++)
        {
            EliteSpawnPlanEntry p = spawnPlan[valid[k]];
            bool cap = !entries[k].isBoss && IsDuelCapable(p.enemyType);
            bool elite = p.isElite && p.eliteProfile != null;
            // Elit olmayan aday normal elit seciminin uygunluk kosulundan gecmeli (tur elit olabilir, eski prefab degil).
            // V3 P6: profil ve kural yedegi yoksa arketip varsayilani (EliteDefaultProfiles) -- yalniz elit olmasi istenen
            // (ForceElite / ChanceBased) girdide; NormalOnly girdisi profilsiz kalir (TryBuildCandidate ile ayni kural).
            bool canBe = elite || (EliteSpawnLayer.IsEliteEligible(p)
                && ((p.sourceSpawn != null && p.sourceSpawn.eliteProfile != null) || fallback != null || DuelDefaultProfile(p) != null));
            capable.Add(cap);
            canElite.Add(canBe);
            isElite.Add(elite);
            mustKeep.Add(entries[k].mustKeep);
            if (entries[k].mustKeep && !cap) otherMustKeep = true;
            if (cap && canBe) anyCandidate = true;
        }
        DensityEncounter e = (DensityEncounter)(int)room.encounterType;
        bool optIn = d.OptedIn(room.name, room.roomName);
        int cleared = RunManager.Instance != null ? RunManager.Instance.roomsCleared : 0;
        if (!EncounterDensity.IsDuel(d, e, roomPlan.seed, planIndex, optIn, cleared, anyCandidate, otherMustKeep, crowd)) return null;
        int pick = EncounterDensity.PickDuelist(capable, canElite, isElite, roomPlan.seed);
        if (pick < 0) return null;
        // Duello tek girdi birakir: baska bir zorunlu girdiyi (elit/boss) dusurecekse duello yapilmaz (inceleme 5, madde 12).
        if (EncounterDensity.DuelDropsMustKeep(mustKeep, pick)) return null;

        EliteSpawnPlanEntry chosen = spawnPlan[valid[pick]];
        if (!isElite[pick])
            chosen.ApplyElite(chosen.sourceSpawn != null && chosen.sourceSpawn.eliteProfile != null ? chosen.sourceSpawn.eliteProfile
                : (fallback != null ? fallback : DuelDefaultProfile(chosen)));
        if (!chosen.isElite) return null;
        roomPlan.duelEntry = chosen;
        roomPlan.duelWave = planIndex;
        return new List<int> { pick };
    }

    /// <summary>
    /// Duello terfisinin arketip varsayilani: yalniz elit olmasi istenen (ForceElite / ChanceBased), profilsiz girdiye
    /// (EliteArchetypeDefaults.WantsDefault; EliteSpawnLayer.TryBuildCandidate ile ayni kural). NormalOnly icin null.
    /// </summary>
    private static EliteProfileSO DuelDefaultProfile(EliteSpawnPlanEntry p)
    {
        if (p == null || p.sourceSpawn == null || p.enemyType == null) return null;
        EliteSpawnMode mode = p.sourceSpawn.eliteSpawnMode;
        bool wantsElite = mode == EliteSpawnMode.ForceElite || mode == EliteSpawnMode.ChanceBased;
        return EliteArchetypeDefaults.WantsDefault(p.sourceSpawn.eliteProfile != null, wantsElite) ? EliteDefaultProfiles.For(p.enemyType) : null;
    }
}
