// K30/K33 ekonomi olcumu (Docs/design/kaynak-kod-inceleme-kalan-k-plani-2026-12-09.md). Unity'siz SIMULASYON:
// oyunun gercek saf kurallari (EncounterDensity, LootRoller, LootDefaults, SkillXpLedger, SkillTreeRules, SkillXpCurve,
// DefenseBudget, WeaponUpgradeRules, WeaponRarityRules, ShopStockResolver, ShopPricing, RunLayout) dogrudan cagrilir.
// Unity'ye bagli YAPISTIRICI akis (EncounterDensityLayer.BuildRoomPlan/ApplyToWave/TryDuel, EliteSpawnLayer.ApplyConversion,
// RouteEnemySubstitution.Apply, SealBoonRun.RollOffer, GoldRewardSO.GrantReward, WeaponSO.GetUpgradeCost/GetSuccessRate,
// RouteFlow oda sirasi) asagida dosya:satir atfiyla AYNA olarak yazildi; kural sayilari ve kararlar gercek fonksiyonlardan gelir.
// Oyuncu davranisi (savunma sonuclari, Tempo kademesi, kapi secimi, olum) VARSAYIMDIR: Profile sinifinda acikca yazili.
// Bu bir insan oynanis olcumu DEGILDIR.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

public static class Program
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static VData D;
    static readonly Dictionary<string, EnemySO> EnemyStub = new Dictionary<string, EnemySO>();
    static readonly Dictionary<string, RoomSO> RoomStub = new Dictionary<string, RoomSO>();

    // ───────────────────────── senaryo boyutlari ─────────────────────────

    /// <summary>Yogunluk seviyeleri (kodda olanlar): katman kapali (asset dalgalari aynen), Otomatik (RoomSO.densityKind
    /// verisi; hepsi Auto), ya da RoomDensityKind Teknik/Karma/Kalabalik butun odalara zorlanmis.</summary>
    public enum Density { Kapali, Otomatik, Teknik, Karma, Kalabalik }

    public enum DoorPolicy { NefesSonraMuhur, HepMuhur, AltinVarsaAltin }

    /// <summary>Oyuncu davranis profili: HEPSI VARSAYIM (oyunda dayanagi yok; raporda tablo olarak yazilir).</summary>
    public sealed class Profile
    {
        public string id;
        // Tehdit basina sonuc olasiliklari: PerfectParry, Parry, LastMomentDodge, Dodge, Clash(Won), Hata, Bos (savunma gerekmedi)
        public double[] outcome;
        // Hata dagilimi: ParryFailed, DodgeFailed, ClashLost
        public double[] failMix;
        // Olumdeki Tempo kademesi T0..T3 olasiligi
        public double[] tier;
        public double pattern, hardPattern, execution, dashAttack, accent, tierUpsPerRoom, peakHeldPerRoom, guardBreakPerStrong;
        public DoorPolicy door;
        public SkillFormKind form;
        public bool killOtherParent;
        public float healthRatio;   // elit uyarlamali baski girdisi (EliteSpawnLayer.CalculateAdaptiveModifier)
        public double deathFactor;  // yalniz olumlu senaryoda
    }

    static readonly Profile[] Profiles =
    {
        new Profile { id = "savunma", outcome = new[] { .20, .25, .10, .15, .05, .10, .15 }, failMix = new[] { .6, .4, 0 },
            tier = new[] { .35, .35, .20, .10 }, pattern = .10, hardPattern = .02, execution = .05, dashAttack = .20, accent = .10,
            tierUpsPerRoom = 1, peakHeldPerRoom = .10, guardBreakPerStrong = .3, door = DoorPolicy.NefesSonraMuhur,
            form = SkillFormKind.Human, killOtherParent = false, healthRatio = .9f, deathFactor = .8 },
        new Profile { id = "saldiri", outcome = new[] { .05, .10, .05, .20, .15, .30, .15 }, failMix = new[] { .2, .5, .3 },
            tier = new[] { .10, .30, .35, .25 }, pattern = .25, hardPattern = .08, execution = .15, dashAttack = .50, accent = .30,
            tierUpsPerRoom = 2, peakHeldPerRoom = .50, guardBreakPerStrong = 1, door = DoorPolicy.HepMuhur,
            form = SkillFormKind.Demon, killOtherParent = true, healthRatio = .55f, deathFactor = 1.3 },
        new Profile { id = "karma", outcome = new[] { .12, .18, .08, .20, .10, .17, .15 }, failMix = new[] { .2, .5, .3 },
            tier = new[] { .20, .35, .30, .15 }, pattern = .35, hardPattern = .10, execution = .10, dashAttack = .35, accent = .40,
            tierUpsPerRoom = 2, peakHeldPerRoom = .30, guardBreakPerStrong = .6, door = DoorPolicy.AltinVarsaAltin,
            form = SkillFormKind.Human, killOtherParent = false, healthRatio = .75f, deathFactor = 1.0 },
    };

    // Dusman basina tehdit (saldiri) ve oldurmek icin isabet sayisi: VARSAYIM. Boss isabet sayisi RunLayout.cs:79 yorumundan
    // ("boss 40-60 kilic vurusu"); digerleri asistan tahmini.
    static int Threats(ThreatQuality q, bool crowd) => q == ThreatQuality.Boss ? 30 : q == ThreatQuality.MiniBoss ? 20 : q == ThreatQuality.Elite ? 6 : (crowd ? 2 : 3);
    static int HitsToKill(ThreatQuality q) => q == ThreatQuality.Boss ? 45 : q == ThreatQuality.MiniBoss ? 30 : q == ThreatQuality.Elite ? 8 : 4;
    // Olumlu senaryo (S1) oda turu basina olum olasiligi (RunRoomKind sirasi): VARSAYIM. Ogrenme: kosu basina %6 azalir, taban %35.
    static readonly double[] DeathHazard = { .02, .05, .06, .10 };

    public sealed class Config
    {
        public string id;
        public Density density;
        public Profile profile;
        public VWeapon weapon;
        public bool deaths;
    }

    // ───────────────────────── sonuc kayitlari ─────────────────────────

    static readonly string[] RoomMetrics =
    {
        "altin_dusman", "altin_kapi", "altin_toplam", "ham_demir", "tur_malzemesi_kendi", "tur_malzemesi_diger", "tavlama_tasi",
        "uyanis_ozu", "ors_parcasi", "plak", "seytan_boynuzu", "ebeveyn_muhru", "xp_dash", "xp_parry", "xp_cadence", "xp_overdrive",
        "xp_form_havuzu", "savunma_tempo_istenen", "savunma_tempo_verilen", "savunma_alacak_tahsil", "tehdit", "dusman", "duello",
        "kalabalik_dalga", "elit", "dakika_usta", "dakika_yeni",
    };

    static readonly string[] RunMetrics =
    {
        "kazanilan_altin", "kalici_altin_hub_sonrasi", "silah_seviyesi", "silah_nadirligi", "temizlenen_oda", "oldu",
        "xp_toplam_temel", "agac_seviye_toplami", "ham_demir_stok", "tur_malzemesi_stok", "tavlama_tasi_stok", "uyanis_ozu_stok",
        "dukkan_harcamasi", "yukseltme_denemesi", "yukseltme_basarisiz", "dakika_usta_kumulatif",
    };

    static readonly string[] Milestones = { "ilk_perk", "ors_parcasi", "silah_+1", "silah_+2", "nadir", "destansi", "efsanevi_yemin", "mitik" };

    sealed class Mile { public int run = -1, globalRoom = -1; public double minutes = -1; }

    sealed class Campaign
    {
        public double[][] room1;          // [oda][metrik] kosu 1 kumulatif
        public double[][] runs;           // [kosu][metrik]
        public Mile[] miles = Milestones.Select(_ => new Mile()).ToArray();
        public Dictionary<string, long> itemCounts = new Dictionary<string, long>();
        public Dictionary<string, long> factCounts = new Dictionary<string, long>();
        public Dictionary<string, long> stops = new Dictionary<string, long>();
        public long goldEnemy, goldDoor, goldDoorZeroDescribed, doorsOffered, goldDoorsOffered, roomsPlayed, negativeSeen, overflowSeen;
        public List<string> room1Names = new List<string>();
        public string signature;
    }

    // ───────────────────────── giris ─────────────────────────

    public static int Main(string[] args)
    {
        string veri = null, cikti = null;
        int seeds = 200, runs = 30;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--veri") veri = args[++i];
            else if (args[i] == "--cikti") cikti = args[++i];
            else if (args[i] == "--tohum") seeds = int.Parse(args[++i], Inv);
            else if (args[i] == "--kosu") runs = int.Parse(args[++i], Inv);
        }
        if (veri == null || cikti == null) { Console.Error.WriteLine("kullanim: --veri ekonomi-veri.json --cikti klasor"); return 2; }
        D = VData.Load(veri);
        BuildStubs();
        // Statik katalog tembel kurulur: paralel kosudan once isit.
        PerkCatalog.Get("x"); SkillXpCurve.XpForLevel(1);

        VWeapon starter = D.weapons.First(w => w.name == "Weapon_Starter");
        var configs = new List<Config>();
        foreach (Density d in Enum.GetValues(typeof(Density)))
            foreach (Profile p in Profiles)
                configs.Add(new Config { id = "S0_" + d + "_" + p.id + "_" + starter.name, density = d, profile = p, weapon = starter });
        foreach (Profile p in Profiles)
            configs.Add(new Config { id = "S1_Otomatik_" + p.id + "_" + starter.name, density = Density.Otomatik, profile = p, weapon = starter, deaths = true });
        Profile karma = Profiles.First(p => p.id == "karma");
        foreach (string wn in new[] { "Weapon_Gen_demonhand_dogum_pencesi", "Weapon_Gen_spear_onden_giden", "Weapon_Gen_greatsword_dikilitas" })
        {
            VWeapon w = D.weapons.First(x => x.name == wn);
            configs.Add(new Config { id = "S0_Otomatik_karma_" + w.name, density = Density.Otomatik, profile = karma, weapon = w });
        }

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var resultsA = RunAll(configs, 1, seeds, runs);
        double tA = sw.Elapsed.TotalSeconds;
        var resultsB = RunAll(configs, 1, seeds, runs); // tekrar: ayni tohum -> ayni sonuc olmali
        double tB = sw.Elapsed.TotalSeconds - tA;
        // Duyarlilik: baska tohum kumesi farkli sonuc vermeli (tohum gercekten girdi mi).
        var otherSeeds = RunAll(new List<Config> { configs.First(c => c.id.StartsWith("S0_Otomatik_karma")) }, 100001, seeds, runs);

        var repro = new List<string>();
        bool allSame = true;
        for (int c = 0; c < configs.Count; c++)
        {
            string a = Digest(resultsA[c]), b = Digest(resultsB[c]);
            bool same = a == b;
            allSame &= same;
            repro.Add(configs[c].id + ";" + a.Substring(0, 16) + ";" + b.Substring(0, 16) + ";" + (same ? "AYNI" : "FARKLI"));
        }
        int ki = configs.FindIndex(c => c.id.StartsWith("S0_Otomatik_karma"));
        string other = Digest(otherSeeds[0]);
        bool sensitive = other != Digest(resultsA[ki]);

        Directory.CreateDirectory(cikti);
        WriteRoomCurve(Path.Combine(cikti, "oda-egrisi-kosu1.csv"), configs, resultsA);
        WriteRunCurve(Path.Combine(cikti, "kosu-egrisi.csv"), configs, resultsA, runs);
        WriteMilestones(Path.Combine(cikti, "erisim-egrisi.csv"), configs, resultsA, seeds);
        WriteCounts(Path.Combine(cikti, "kaynak-sayimlari.csv"), configs, resultsA);
        WriteRoomPlanTable(Path.Combine(cikti, "oda-plani.csv"));
        File.WriteAllLines(Path.Combine(cikti, "tekrarlanabilirlik.csv"),
            new[] { "config;gecis1_ozet;gecis2_ozet;sonuc" }.Concat(repro)
            .Concat(new[] { "farkli_tohum_kumesi(100001..);" + other.Substring(0, 16) + ";" + Digest(resultsA[ki]).Substring(0, 16) + ";" + (sensitive ? "FARKLI(beklenen)" : "AYNI(HATA)") }));
        var summary = new StringBuilder();
        summary.AppendLine("{");
        summary.AppendLine("  \"tohum_sayisi\": " + seeds + ", \"kosu_sayisi\": " + runs + ", \"senaryo_sayisi\": " + configs.Count + ",");
        summary.AppendLine("  \"tekrarlanabilir\": " + (allSame ? "true" : "false") + ", \"tohum_duyarli\": " + (sensitive ? "true" : "false") + ",");
        summary.AppendLine("  \"sure_sn_gecis1\": " + tA.ToString("F1", Inv) + ", \"sure_sn_gecis2\": " + tB.ToString("F1", Inv) + ",");
        summary.AppendLine("  \"veri_anomalileri\": " + D.anomalies.Count);
        summary.AppendLine("}");
        File.WriteAllText(Path.Combine(cikti, "sonuc-ozet.json"), summary.ToString());

        Console.WriteLine("EkonomiOlcum: " + configs.Count + " senaryo x " + seeds + " tohum x " + runs + " kosu");
        Console.WriteLine("tekrarlanabilirlik (ayni tohum iki gecis): " + (allSame ? "AYNI" : "FARKLI") + "; farkli tohum kumesi: " + (sensitive ? "farkli sonuc" : "AYNI SONUC (hata)"));
        Console.WriteLine("sure: gecis1 " + tA.ToString("F1", Inv) + " sn, gecis2 " + tB.ToString("F1", Inv) + " sn");
        Console.WriteLine("cikti: " + cikti);
        return allSame && sensitive ? 0 : 1;
    }

    static List<Campaign[]> RunAll(List<Config> configs, int seedBase, int seeds, int runs)
    {
        var all = new List<Campaign[]>();
        foreach (Config c in configs)
        {
            var arr = new Campaign[seeds];
            Parallel.For(0, seeds, s => arr[s] = RunCampaign(c, seedBase + s, runs));
            all.Add(arr);
        }
        return all;
    }

    static string Digest(Campaign[] cs)
    {
        using (var sha = SHA256.Create())
        {
            var sb = new StringBuilder();
            foreach (Campaign c in cs) sb.Append(c.signature).Append('|');
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()))).Replace("-", "");
        }
    }

    // ───────────────────────── vekiller ─────────────────────────

    static void BuildStubs()
    {
        foreach (var kv in D.enemies)
            EnemyStub[kv.Key] = new EnemySO
            {
                name = kv.Key, enemyName = kv.Value.enemyName, combatClass = (EnemyCombatClass)kv.Value.combatClass,
                faction = (EnemyFaction)kv.Value.faction, bossProfile = kv.Value.hasBossProfile ? new BossProfileSO { isMirror = kv.Value.bossIsMirror } : null,
            };
        foreach (var kv in D.rooms)
        {
            var r = new RoomSO { name = kv.Key };
            foreach (VWave w in kv.Value.waves)
            {
                var rw = new RoomWave();
                foreach (VGroup g in w.groups) rw.enemyGroups.Add(new EnemySpawn { enemyType = g.enemy != null && EnemyStub.ContainsKey(g.enemy) ? EnemyStub[g.enemy] : null });
                r.waves.Add(rw);
            }
            RoomStub[kv.Key] = r;
        }
        RoomSO R(string n) => n != null && RoomStub.ContainsKey(n) ? RoomStub[n] : null;
        RouteFlow.Chapter = new RouteChapterSO
        {
            formChoiceBossRoom = R(D.chapter.formChoiceBossRoom), echoBossRoom = R(D.chapter.echoBossRoom),
            human = new RouteDefinition { parentBossRoom = R(D.chapter.human.parentBossRoom), otherParentBossRoom = R(D.chapter.human.otherParentBossRoom) },
            demon = new RouteDefinition { parentBossRoom = R(D.chapter.demon.parentBossRoom), otherParentBossRoom = R(D.chapter.demon.otherParentBossRoom) },
        };
    }

    // ───────────────────────── tohum yardimcilari ─────────────────────────

    static int Mix(int a, int b)
    {
        unchecked
        {
            ulong z = (ulong)(uint)a * 0x9E3779B97F4A7C15UL + (ulong)(uint)b + 0x632BE59BD9B4E019UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (int)(z & 0x7FFFFFFF);
        }
    }

    static int Pick(Random r, double[] p)
    {
        double u = r.NextDouble(), acc = 0;
        for (int i = 0; i < p.Length; i++) { acc += p[i]; if (u < acc) return i; }
        return p.Length - 1;
    }

    // ───────────────────────── oda kurulumu (aynalar) ─────────────────────────

    sealed class Entry
    {
        public string enemy;          // EnemySO adi
        public VGroup source;
        public string eliteProfile;   // ApplyElite ile verilen profil adi (null = normal)
        public bool isElite;
        public void ApplyElite(string profile) { eliteProfile = profile; isElite = profile != null; } // EliteSpawnLayer.cs:166-170
    }

    sealed class Plan
    {
        public bool enabled, preserveGold = true;
        public int seed, carryGold, duelWave = -1;
        public Entry duelEntry;
        public List<int> waves = new List<int>();
        public Dictionary<int, int> waveGoldTarget = new Dictionary<int, int>(), waveRewardShare = new Dictionary<int, int>();
        public DensityKind waveKind = DensityKind.Mixed;
        public float waveRewardScale = 1f;
    }

    static VEnemy E(string n) => n != null && D.enemies.TryGetValue(n, out VEnemy e) ? e : null;

    // EncounterDensityLayer.IsBossType (Core/EncounterDensityLayer.cs:54-59)
    static bool IsBossType(string n)
    {
        VEnemy e = E(n);
        if (e == null) return false;
        return e.combatClass == 3 || e.combatClass == 2 || e.hasBossProfile || (e.hasPrefab && e.prefabHasEnemyBoss);
    }

    static bool Spawnable(VGroup g) => g != null && g.count > 0 && E(g.enemy) != null && E(g.enemy).hasPrefab;

    // Core/EncounterDensityLayer.cs:110-171
    static Plan BuildRoomPlan(string roomName, VRoom room, int cleared, int runSeed, Density density)
    {
        var plan = new Plan();
        int n = room.waves.Count;
        plan.enabled = density != Density.Kapali;
        plan.seed = EncounterDensity.RoomSeed(roomName, cleared, runSeed);
        if (!plan.enabled) { for (int i = 0; i < n; i++) plan.waves.Add(i); return plan; }
        var r = new EncounterDensityRules(); // CombatRules.asset bu alanlari serilestirmez: kod varsayilani gecerli
        var e = (DensityEncounter)room.encounterType;
        int cap = EncounterDensity.WaveCap(r, e);
        var mustKeep = new List<bool>();
        for (int i = 0; i < n; i++)
            mustKeep.Add(room.waves[i].groups.Any(g => g.count > 0 && IsBossType(g.enemy)) || room.waves[i].groups.Any(g => g.count > 0 && E(g.enemy) != null && g.eliteSpawnMode == 2));
        plan.waves.AddRange(EncounterDensity.SelectWaves(n, cap, mustKeep));
        int totalPlanned = 0;
        var planned = new List<int>(); var canSpawn = new List<bool>();
        for (int i = 0; i < n; i++)
        {
            int c = room.waves[i].groups.Where(Spawnable).Sum(g => g.count);
            planned.Add(c); canSpawn.Add(room.waves[i].groups.Any(Spawnable)); totalPlanned += c;
        }
        int[] shares = EncounterDensity.WaveGoldTargets(plan.waves, planned, canSpawn, totalPlanned);
        for (int k = 0; k < plan.waves.Count; k++) plan.waveRewardShare[plan.waves[k]] = shares[k];
        // preserveRoomGold = true (CombatRulesSO.cs:67 varsayilani; asset alani yazmiyor)
        int total = 0; var waveGold = new List<int>(); var spawn = new List<bool>();
        for (int i = 0; i < n; i++)
        {
            int g = room.waves[i].groups.Where(x => x.count > 0 && E(x.enemy) != null).Sum(x => Math.Max(0, E(x.enemy).goldDrop) * x.count);
            waveGold.Add(g); spawn.Add(room.waves[i].groups.Any(Spawnable)); total += g;
        }
        total += Math.Max(0, room.extraKillGold);
        int[] targets = EncounterDensity.WaveGoldTargets(plan.waves, waveGold, spawn, total);
        for (int k = 0; k < plan.waves.Count; k++) plan.waveGoldTarget[plan.waves[k]] = targets[k];
        return plan;
    }

    static RoomDensityKind RoomKindFor(VRoom room, Density d)
    {
        switch (d)
        {
            case Density.Teknik: return RoomDensityKind.Technical;
            case Density.Karma: return RoomDensityKind.Mixed;
            case Density.Kalabalik: return RoomDensityKind.Crowd;
            default: return (RoomDensityKind)room.densityKind;
        }
    }

    // EliteDefaultProfiles.For (Core/EliteSpawnLayer.cs:180-195): EnemyBase prefab'i olan, boss olmayan tur icin profil var.
    static string DefaultProfile(string enemy)
    {
        VEnemy e = E(enemy);
        if (e == null || !e.hasPrefab || !e.prefabHasEnemyBase || e.combatClass == 3 || e.prefabHasEnemyBoss) return null;
        return "Elite_ArchetypeDefault_" + enemy;
    }

    static bool EliteEligible(Entry p) => p.source != null && E(p.enemy) != null && E(p.enemy).eliteEligible && p.source.eliteSpawnMode != 1; // :304-309

    // Core/EncounterDensityLayer.cs:187-253 (+ TryDuel :296-342). Donus: tutulan girdiler ve dusman basi altin.
    static List<Entry> ApplyToWave(List<Entry> spawnPlan, string roomName, VRoom room, Plan plan, int planIndex, int waveIndex, int cleared,
        Density density, out int[] gold, out bool crowd)
    {
        crowd = false;
        gold = null;
        if (!plan.enabled) return spawnPlan;
        var r = new EncounterDensityRules();
        var valid = new List<int>(); var entries = new List<DensityEntry>();
        for (int i = 0; i < spawnPlan.Count; i++)
        {
            Entry p = spawnPlan[i];
            VEnemy e = E(p.enemy);
            if (e == null || !e.hasPrefab) continue;
            bool boss = IsBossType(p.enemy);
            valid.Add(i);
            entries.Add(new DensityEntry { typeKey = p.enemy, mustKeep = boss || p.isElite, isBoss = boss, isElite = p.isElite, goldDrop = Math.Max(0, e.goldDrop) });
        }
        var enc = (DensityEncounter)room.encounterType;
        RoomDensityKind rk = RoomKindFor(room, density);
        bool isLast = planIndex == plan.waves.Count - 1;
        crowd = EncounterDensity.IsCrowd(r, enc, plan.seed, isLast, entries.Count);
        List<int> keep = TryDuel(spawnPlan, valid, entries, roomName, room, plan, planIndex, crowd, cleared);
        plan.waveKind = keep != null ? DensityKind.Duel : EncounterDensity.KindOf(enc, crowd, rk);
        if (plan.waveKind == DensityKind.Crowd) crowd = true;
        if (keep == null)
        {
            int target = EncounterDensity.TargetCount(r, enc, room.difficulty, planIndex, entries, crowd, rk);
            keep = EncounterDensity.Select(entries, target);
        }
        plan.waveRewardScale = plan.waveRewardShare.TryGetValue(waveIndex, out int share) ? EncounterDensity.KillRewardScale(share, keep.Count, r.maxKillRewardScaleV3) : 1f;
        var reduced = new List<Entry>(); var weights = new List<int>();
        foreach (int k in keep) { reduced.Add(spawnPlan[valid[k]]); weights.Add(entries[k].goldDrop); }
        int targetGold;
        if (plan.preserveGold && plan.waveGoldTarget.TryGetValue(waveIndex, out targetGold))
        {
            plan.waveGoldTarget[waveIndex] = 0;
            targetGold = EncounterDensity.ResolveWaveGold(targetGold, ref plan.carryGold, reduced.Count);
        }
        else targetGold = weights.Sum();
        gold = EncounterDensity.DistributeGold(weights, targetGold);
        return reduced;
    }

    static List<int> TryDuel(List<Entry> spawnPlan, List<int> valid, List<DensityEntry> entries, string roomName, VRoom room, Plan plan,
        int planIndex, bool crowd, int cleared)
    {
        var d = new DuelEncounterRules(); // CombatRules.asset alani yok: kod varsayilani; duelFallbackEliteProfile = null
        if (!d.enabled) return null;
        var capable = new List<bool>(); var canElite = new List<bool>(); var isElite = new List<bool>(); var mustKeep = new List<bool>();
        bool otherMustKeep = false, any = false;
        for (int k = 0; k < entries.Count; k++)
        {
            Entry p = spawnPlan[valid[k]];
            bool cap = !entries[k].isBoss && E(p.enemy).duelCapable;
            bool elite = p.isElite && p.eliteProfile != null;
            bool wantsElite = p.source != null && (p.source.eliteSpawnMode == 2 || p.source.eliteSpawnMode == 3);
            string def = (p.source != null && p.source.eliteProfile == null && wantsElite) ? DefaultProfile(p.enemy) : null; // DuelDefaultProfile :348-354
            bool canBe = elite || (EliteEligible(p) && ((p.source != null && p.source.eliteProfile != null) || def != null));
            capable.Add(cap); canElite.Add(canBe); isElite.Add(elite); mustKeep.Add(entries[k].mustKeep);
            if (entries[k].mustKeep && !cap) otherMustKeep = true;
            if (cap && canBe) any = true;
        }
        var e = (DensityEncounter)room.encounterType;
        bool optIn = d.OptedIn(roomName, room.roomName);
        if (!EncounterDensity.IsDuel(d, e, plan.seed, planIndex, optIn, cleared, any, otherMustKeep, crowd)) return null;
        int pick = EncounterDensity.PickDuelist(capable, canElite, isElite, plan.seed);
        if (pick < 0) return null;
        if (EncounterDensity.DuelDropsMustKeep(mustKeep, pick)) return null;
        Entry chosen = spawnPlan[valid[pick]];
        if (!isElite[pick])
            chosen.ApplyElite(chosen.source != null && chosen.source.eliteProfile != null ? chosen.source.eliteProfile : DefaultProfile(chosen.enemy));
        if (!chosen.isElite) return null;
        plan.duelEntry = chosen;
        plan.duelWave = planIndex;
        return new List<int> { pick };
    }

    // ── EliteSpawnLayer.ApplyConversion ayna (Core/EliteSpawnLayer.cs:210-302). Oyun UnityEngine.Random kullanir (kosu tohumuna
    //    bagli degil); olcumde tohumlu ayri bir akistan beslenir. ──
    static float Cfg(VRoom room, string key, float def)
    {
        if (room.eliteSpawnConfig != null && room.eliteSpawnConfig.TryGetValue(key, out var v))
            return v.ValueKind == System.Text.Json.JsonValueKind.Number ? (float)v.GetDouble() : (v.ValueKind == System.Text.Json.JsonValueKind.True ? 1f : 0f);
        return def;
    }

    sealed class EliteHistory
    {
        public readonly List<string> keys = new List<string>();
        public float Weight(string key, VRoom room)
        {
            if (string.IsNullOrEmpty(key) || keys.Count == 0) return 1f;
            float penalty = 0f; int depth = Math.Max(1, (int)Cfg(room, "repeatHistoryDepth", 8));
            for (int i = 0; i < keys.Count; i++)
            {
                int rev = keys.Count - 1 - i;
                if (keys[rev] != key) continue;
                float w = 1f + (0.35f - 1f) * Math.Min(1f, i / Math.Max(1f, depth - 1f));
                penalty += Cfg(room, "repeatDampingPerOccurrence", .12f) * w;
            }
            return Math.Min(1f, Math.Max(Cfg(room, "minimumRepeatWeight", .55f), 1f - penalty));
        }
        public void Record(string key, VRoom room)
        {
            if (string.IsNullOrEmpty(key)) return;
            keys.Add(key);
            int depth = Math.Max(1, (int)Cfg(room, "repeatHistoryDepth", 8));
            while (keys.Count > depth) keys.RemoveAt(0);
        }
    }

    static float EliteCost(VEnemy e) // :424-435
    {
        float hw = Math.Clamp(e.maxHealth / 110f, 0.3f, 2f), dw = Math.Clamp(e.damage / 16f, 0.2f, 1.6f);
        float rw = e.attackRange >= 2.5f ? 0.2f : 0f, mw = e.moveSpeed >= 4.2f ? 0.15f : 0f;
        return Math.Max(0.2f, (0.45f + hw * 0.45f + dw * 0.3f + rw + mw) * Math.Max(0.1f, e.eliteCostMultiplier));
    }

    static void EliteConversion(VRoom room, int waveIndex, List<Entry> plan, int cleared, int totalRooms, float healthRatio, EliteHistory hist, Random rng)
    {
        if (plan.Count == 0 || room.encounterType == 2) return;
        if (Cfg(room, "enableEliteConversion", 1f) < 0.5f) return;
        float pressure = Cfg(room, "basePressure", .18f) + Math.Max(0, waveIndex) * Cfg(room, "waveIndexPressureStep", .12f);
        if (totalRooms > 1) pressure += Math.Clamp((float)cleared / (totalRooms - 1), 0f, 1f) * Cfg(room, "runProgressPressureStep", .24f);
        pressure += room.difficulty == 0 ? Cfg(room, "easyDifficultyModifier", -.08f) : room.difficulty == 2 ? Cfg(room, "hardDifficultyModifier", .14f) : Cfg(room, "normalDifficultyModifier", 0f);
        int enc = room.encounterType;
        if (room.isBossRoom && enc == 0) enc = 3;
        pressure += enc == 1 ? Cfg(room, "eliteEncounterModifier", .1f) : enc == 2 ? Cfg(room, "miniBossEncounterModifier", .16f) : enc == 3 ? Cfg(room, "bossEncounterModifier", .2f) : 0f;
        pressure = Math.Max(0f, pressure);
        float adaptive = 0f;
        if (Cfg(room, "enableAdaptiveModifier", 1f) > 0.5f)
        {
            float t = Math.Clamp((healthRatio - 0.2f) / 0.7f, 0f, 1f);
            adaptive = (t * 2f - 1f) * Cfg(room, "adaptivePressureMagnitude", .18f);
        }
        float eff = Math.Max(0f, pressure + adaptive);
        float budget = Math.Max(0f, Cfg(room, "baseEliteBudget", .85f) + eff * Cfg(room, "budgetPerPressure", 1.75f));
        var cands = new List<(Entry e, string prof, float cost, float bias)>();
        foreach (Entry p in plan)
        {
            if (!EliteEligible(p)) continue;
            string prof = p.source.eliteProfile;
            bool wants = p.source.eliteSpawnMode == 2 || p.source.eliteSpawnMode == 3;
            if (prof == null && wants) prof = DefaultProfile(p.enemy); // ArchetypeIdentity.cs:189 WantsDefault
            if (prof == null) continue;
            float cost = EliteCost(E(p.enemy));
            if (p.source.eliteSpawnMode == 2) { p.ApplyElite(prof); hist.Record(prof, room); budget = Math.Max(0f, budget - cost); continue; }
            cands.Add((p, prof, cost, p.source.eliteSpawnMode == 3 ? Math.Clamp(p.source.eliteChance, 0f, 1f) : 0f));
        }
        if (cands.Count == 0 || budget <= 0f) return;
        for (int i = 0; i < cands.Count - 1; i++) { int j = i + rng.Next(cands.Count - i); var t = cands[i]; cands[i] = cands[j]; cands[j] = t; }
        float scan = Math.Clamp(Cfg(room, "candidateScanBase", .45f) + eff * Cfg(room, "candidateScanPressureScale", .28f), 0f, 1f);
        int evalTarget = Math.Clamp((int)Math.Ceiling(cands.Count * scan), 1, cands.Count);
        int evaluated = 0;
        for (int i = 0; i < cands.Count && evaluated < evalTarget; i++)
        {
            var c = cands[i];
            evaluated++;
            if (budget + 0.001f < c.cost) continue;
            float chance = Math.Clamp(Cfg(room, "conversionChanceBase", .12f) + eff * Cfg(room, "conversionChancePerPressure", .26f), 0f, 1f);
            if (c.bias > 0f) chance = Math.Max(chance, c.bias);
            chance = Math.Min(Cfg(room, "maxConversionChance", .9f), chance * hist.Weight(c.prof, room));
            if (rng.NextDouble() > chance) continue;
            c.e.ApplyElite(c.prof); hist.Record(c.prof, room);
            budget = Math.Max(0f, budget - c.cost);
            if (budget <= 0f) break;
        }
    }

    // RouteEnemySubstitution.Apply ayna (Core/RouteEnemySubstitution.cs): form secildiyse kendi taraf %75 karsi tarafa doner.
    static void Substitute(List<Entry> plan, VRoom room, SkillFormKind form, Random rng)
    {
        if (room.isBossRoom || form == SkillFormKind.None) return;
        int own = form == SkillFormKind.Human ? 1 : 2;
        foreach (Entry p in plan)
        {
            VEnemy e = E(p.enemy);
            if (e == null || e.faction != own || e.routeCounterpart == null || E(e.routeCounterpart) == null || !E(e.routeCounterpart).hasPrefab) continue;
            if (rng.NextDouble() > D.routeEnemySwapChance) continue;
            p.enemy = e.routeCounterpart;
            if (p.isElite) p.ApplyElite(null);
        }
    }

    // EnemyBase.ResolveCombatClass (Enemy/EnemyBase.cs:930-942) -> ThreatBridge.QualityOf (Combat/ThreatBridge.cs:86-102)
    static ThreatQuality Quality(Entry p)
    {
        VEnemy e = E(p.enemy);
        if (e.prefabHasEnemyBoss || e.combatClass == 3) return ThreatQuality.Boss;
        if (e.combatClass == 2) return ThreatQuality.MiniBoss;
        if (p.isElite) return ThreatQuality.Elite;
        return e.combatClass == 1 ? ThreatQuality.Elite : ThreatQuality.Normal;
    }

    // WeaponSO.GetUpgradeCost / GetSuccessRate ayna (ScriptableObjects_Data/WeaponSO.cs:132-174)
    static int GoldCost(VWeapon w, int level)
    {
        if (level >= 15) return -1;
        level = Math.Max(0, level);
        if (w.overrideUseArrays && w.overrideUpgradeCosts != null && w.overrideUpgradeCosts.Count > 0)
        {
            var a = w.overrideUpgradeCosts;
            return level < a.Count ? a[level] : a[a.Count - 1] + 500 * (level - a.Count + 1);
        }
        if (w.upgradeCosts != null && level < w.upgradeCosts.Count) return w.upgradeCosts[level];
        int len = w.upgradeCosts != null ? w.upgradeCosts.Count : 0;
        int fb = len > 0 ? w.upgradeCosts[len - 1] : 1000;
        return fb + 500 * (level - len + 1);
    }

    static float SuccessRate(VWeapon w, int level)
    {
        if (level >= 15) return 0f;
        level = Math.Max(0, level);
        if (w.overrideUseArrays && w.overrideSuccessRates != null && w.overrideSuccessRates.Count > 0)
        {
            var a = w.overrideSuccessRates;
            return level < a.Count ? a[level] : Math.Max(0.01f, a[a.Count - 1] - 0.02f);
        }
        if (w.successRates != null && level < w.successRates.Count) return w.successRates[level];
        float fb = w.successRates != null && w.successRates.Count > 0 ? w.successRates[w.successRates.Count - 1] : 0.05f;
        return Math.Max(0.01f, fb - 0.02f);
    }

    // ───────────────────────── kampanya ─────────────────────────

    sealed class Envanter
    {
        public readonly Dictionary<string, int> c = new Dictionary<string, int>();
        public int Get(string id) => c.TryGetValue(id, out int v) ? v : 0;
        public void Add(string id, int n) { c[id] = Get(id) + n; }
        public bool Has(string id) => Get(id) > 0;
    }

    sealed class RunAcc
    {
        public double goldEnemy, goldDoor, defWanted, defGiven, alacakPaid, threats, enemies, duels, crowdWaves, elites;
        public readonly Envanter items = new Envanter();
    }

    static Campaign RunCampaign(Config cfg, int seed, int runCount)
    {
        Profile pf = cfg.profile;
        var camp = new Campaign { runs = new double[runCount][] };
        var rngElite = new Random(Mix(seed, 11)); var rngSwap = new Random(Mix(seed, 12)); var rngBeh = new Random(Mix(seed, 13));
        var rngLoot = new Random(Mix(seed, 14)); var rngDoor = new Random(Mix(seed, 15)); var rngUp = new Random(Mix(seed, 16));
        var rngDeath = new Random(Mix(seed, 17));
        var skill = new SkillTreeSaveState(); skill.Ensure();
        var rules = new SkillTreeRules();
        var xpRules = SkillXpRules.CreateDefault();
        var ledger = new SkillXpLedger(skill, rules, xpRules);
        var econ = new TempoEconomyRules();
        var budget = new DefenseBudget(econ);
        var persist = new Envanter();
        int pGold = 0, weaponLevel = 0, dayIndex = 0, shopStockDay = 0, globalRoom = 0;
        WeaponRarity rarity = WeaponRarity.Normal;
        var purchased = new List<string>();
        SkillFormKind form = SkillFormKind.None;
        int saveSeed = Mix(seed, 99) | 1;
        string ownType = ItemIds.TypeMaterialFor((WeaponType)cfg.weapon.weaponType);
        double minutesTotal = 0;
        long rootSeq = 1; int threatSeq = 1, enemySeq = 1; float clock = 0f;
        var attackKeyByThreat = new Dictionary<int, string>();
        ledger.AttackKeyOf = f => attackKeyByThreat.TryGetValue(f.threatId, out string k) ? k : null;
        var scaleByEnemy = new Dictionary<int, float>();
        ledger.KillXpScale = f => scaleByEnemy.TryGetValue(f.enemyId, out float s) ? s : 1f;
        var hist = new EliteHistory();
        var sig = new StringBuilder();

        void Milestone(int idx, int run, int gRoom, double minutes)
        {
            if (camp.miles[idx].run >= 0) return;
            camp.miles[idx].run = run; camp.miles[idx].globalRoom = gRoom; camp.miles[idx].minutes = minutes;
        }

        bool PerkAvailable()
        {
            foreach (PerkDef p in PerkCatalog.All)
                if (rules.CanUnlock(skill, p.id, form, true) == UnlockReason.Ok) return true;
            return false;
        }

        for (int run = 1; run <= runCount; run++)
        {
            // ── kosu basi (RunManager.ResetRunData) ──
            ledger.ResetRun();
            hist.keys.Clear(); // RoomManager.cs:126-127 (ilk odada elit gecmisi temizlenir)
            int encounterSeed = EncounterDensity.NewRunSeed(false, Mix(seed, 1000 + run));
            var acc = new RunAcc();
            var runInv = new Envanter();
            var sequence = new List<string>(D.chapter.commonRooms);
            bool routeStarted = false, died = false;
            string pendingReward = null;
            int cleared = 0;
            var kinds = new List<RunRoomKind>();
            RunLayout.Estimate(new List<RunRoomKind>(), false, out float hubMin, out float hubMax);
            minutesTotal += (hubMin + hubMax) / 2.0;
            double runMinutesStart = minutesTotal;

            while (cleared < sequence.Count)
            {
                string planned = sequence[cleared];
                // RouteFlow.ResolveRoom (Core/RouteFlow.cs:173-180)
                string roomName = planned == D.chapter.formChoiceBossRoom && form != SkillFormKind.None && D.chapter.echoBossRoom != null ? D.chapter.echoBossRoom : planned;
                VRoom room = D.rooms[roomName];
                RunRoomKind kind = RunLayout.KindOf(room.encounterType, room.isBossRoom);
                // Oda payi = Estimate(bu odayla) - Estimate(bu odasiz): oda suresi + gecis (orta nokta).
                RunLayout.Estimate(kinds, false, out float pvMin, out float pvMax);
                RunLayout.Estimate(kinds, true, out float pnMin, out float pnMax);
                kinds.Add(kind);
                RunLayout.Estimate(kinds, false, out float vMin, out float vMax);
                RunLayout.Estimate(kinds, true, out float nMin, out float nMax);
                double roomMinutesVet = (vMin + vMax - pvMin - pvMax) / 2.0;
                double roomMinutesNew = (nMin + nMax - pnMin - pnMax) / 2.0;

                // olum (yalniz S1): oda icinde, oldurulen dusman payi rastgele
                double deathAt = 2.0;
                if (cfg.deaths)
                {
                    double hz = DeathHazard[(int)kind] * pf.deathFactor * Math.Max(.35, 1 - .06 * (run - 1));
                    if (rngDeath.NextDouble() < hz) deathAt = rngDeath.NextDouble();
                }

                // ── oda kurulumu ──
                ledger.ResetEncounter();
                budget.ResetEncounter();
                Plan plan = BuildRoomPlan(roomName, room, cleared, encounterSeed, cfg.density);
                var roomEnemies = new List<(Entry e, int gold, float scale, bool crowd)>();
                for (int pi = 0; pi < plan.waves.Count; pi++)
                {
                    int wi = plan.waves[pi];
                    VWave wave = room.waves[wi];
                    if (wave.groups == null || wave.groups.Count == 0)
                    {
                        if (plan.enabled && plan.waveGoldTarget.TryGetValue(wi, out int tg)) { EncounterDensity.ResolveWaveGold(tg, ref plan.carryGold, 0); plan.waveGoldTarget[wi] = 0; }
                        continue;
                    }
                    var sp = new List<Entry>();
                    foreach (VGroup g in wave.groups)
                        if (g != null && g.enemy != null && E(g.enemy) != null && g.count > 0)
                            for (int k = 0; k < g.count; k++) sp.Add(new Entry { enemy = g.enemy, source = g });
                    EliteConversion(room, wi, sp, cleared, sequence.Count, pf.healthRatio, hist, rngElite);
                    Substitute(sp, room, form, rngSwap);
                    List<Entry> kept = ApplyToWave(sp, roomName, room, plan, pi, wi, cleared, cfg.density, out int[] gold, out bool crowd);
                    if (crowd) acc.crowdWaves++;
                    for (int k = 0; k < kept.Count; k++)
                    {
                        Entry en = kept[k];
                        if (!E(en.enemy).hasPrefab) continue;
                        int g = gold != null && k < gold.Length ? gold[k] : Math.Max(0, E(en.enemy).goldDrop); // EnemyBase.GoldOnDeath :107
                        roomEnemies.Add((en, g, plan.enabled ? plan.waveRewardScale : 1f, crowd));
                        if (plan.duelEntry == en) acc.duels++;
                    }
                }

                // ── dovus ──
                int killLimit = deathAt >= 1.0 ? roomEnemies.Count : (int)Math.Floor(deathAt * roomEnemies.Count);
                bool bossPresent = roomEnemies.Any(x => Quality(x.e) == ThreatQuality.Boss);
                for (int idx = 0; idx < killLimit; idx++)
                {
                    var (en, g, scale, crowd) = roomEnemies[idx];
                    budget.SetEncounter(Math.Min(roomEnemies.Count - idx, 6), bossPresent);
                    ThreatQuality q = Quality(en);
                    VEnemy ve = E(en.enemy);
                    int eid = enemySeq++;
                    scaleByEnemy[eid] = scale;
                    int tier = Pick(rngBeh, pf.tier);
                    if (en.isElite) acc.elites++;
                    acc.enemies++;
                    bool parried = false, clashed = false, dodged = false;
                    int nThreats = Threats(q, crowd);
                    int moves = q == ThreatQuality.Boss ? 4 : 2;
                    for (int t = 0; t < nThreats; t++)
                    {
                        acc.threats++;
                        int tid = threatSeq++;
                        string atk = "hamle" + (t % moves);
                        attackKeyByThreat[tid] = atk;
                        clock += 1.2f;
                        int o = Pick(rngBeh, pf.outcome);
                        CombatFactKind kindF;
                        switch (o)
                        {
                            case 0: kindF = CombatFactKind.PerfectParry; parried = true; break;
                            case 1: kindF = CombatFactKind.Parry; parried = true; break;
                            case 2: kindF = CombatFactKind.LastMomentDodge; dodged = true; break;
                            case 3: kindF = CombatFactKind.Dodge; dodged = true; break;
                            case 4: kindF = CombatFactKind.ClashWon; clashed = true; break;
                            case 5:
                                int fm = Pick(rngBeh, pf.failMix);
                                kindF = fm == 0 ? CombatFactKind.ParryFailed : fm == 1 ? CombatFactKind.DodgeFailed : CombatFactKind.ClashLost;
                                break;
                            default: kindF = CombatFactKind.None; break;
                        }
                        if (kindF == CombatFactKind.None) continue;
                        var fact = new CombatFact { kind = kindF, rootId = rootSeq++, threatId = tid, enemyId = eid, quality = q, time = clock };
                        Count(camp.factCounts, kindF.ToString());
                        ledger.Handle(fact, form, tier);
                        float bg = budget.BaseGain(fact);
                        if (bg > 0f)
                        {
                            acc.defWanted += bg * 1.0;
                            DefenseGrant dg = budget.GrantDefense(fact, bg, atk);
                            acc.defGiven += dg.tempo;
                        }
                    }
                    // oyuncu isabetleri: hasar ilerlemesi butceyi yeniler ve alacagi tahsil eder
                    int hits = HitsToKill(q);
                    for (int h = 0; h < hits; h++)
                    {
                        ProgressGrant pg = budget.NotifyProgress(DefenseBudget.DamageProgress(1f, hits), rootSeq++);
                        acc.alacakPaid += pg.alacakPaid;
                    }
                    if ((q != ThreatQuality.Normal) && rngBeh.NextDouble() < pf.guardBreakPerStrong)
                    {
                        var gb = new CombatFact { kind = CombatFactKind.GuardBroken, rootId = rootSeq++, enemyId = eid, quality = q, time = clock };
                        ledger.Handle(gb, form, tier); Count(camp.factCounts, "GuardBroken");
                        acc.alacakPaid += budget.NotifyProgress(budget.BreakProgress(eid, true), gb.rootId).alacakPaid;
                    }
                    if (rngBeh.NextDouble() < pf.pattern)
                    {
                        bool hard = rngBeh.NextDouble() < pf.hardPattern / Math.Max(1e-9, pf.pattern);
                        var pc = new CombatFact { kind = hard ? CombatFactKind.HardPatternCompleted : CombatFactKind.PatternCompleted, rootId = rootSeq++, enemyId = eid, quality = q, time = clock };
                        ledger.Handle(pc, form, tier); Count(camp.factCounts, pc.kind.ToString());
                    }
                    bool execution = rngBeh.NextDouble() < pf.execution;
                    long killRoot = rootSeq++;
                    if (execution)
                    {
                        ledger.Handle(new CombatFact { kind = CombatFactKind.Execution, rootId = killRoot, enemyId = eid, quality = q, time = clock }, form, tier);
                        Count(camp.factCounts, "Execution");
                    }
                    ledger.Handle(new CombatFact { kind = CombatFactKind.Kill, rootId = killRoot, enemyId = eid, quality = q, time = clock }, form, tier);
                    Count(camp.factCounts, "Kill");
                    acc.alacakPaid += budget.NotifyProgress(budget.KillProgress, killRoot).alacakPaid;

                    // altin (EnemyBase.Die :585-589)
                    if (g > 0) { acc.goldEnemy += g; camp.goldEnemy += g; }
                    if (g < 0) camp.negativeSeen++;
                    // ganimet (LootBehaviourTracker.Resolve :368-400)
                    if (ve.countsForProgression)
                    {
                        LootRollTable table = ve.lootTable != null && D.lootTables.ContainsKey(ve.lootTable) ? VData.ToRollTable(D.lootTables[ve.lootTable]) : null;
                        if (table == null) table = LootDefaults.BuildFor(EnemyStub[en.enemy], en.isElite);
                        var ctx = new LootRollContext
                        {
                            weaponType = (WeaponType)cfg.weapon.weaponType,
                            dashHit = dodged && rngBeh.NextDouble() < pf.dashAttack,
                            parried = parried, clashed = clashed,
                            accentHit = rngBeh.NextDouble() < pf.accent,
                            highTempo = tier >= 2, finisher = execution,
                        };
                        List<LootDrop> drops = LootRoller.Roll(table, ctx, () => rngLoot.NextDouble(), id => persist.Has(id) || runInv.Has(id));
                        foreach (LootDrop d in drops)
                        {
                            if (d.count <= 0) camp.negativeSeen++;
                            runInv.Add(d.itemId, d.count); acc.items.Add(d.itemId, d.count);
                            lock (camp.itemCounts) { camp.itemCounts.TryGetValue(d.itemId, out long c0); camp.itemCounts[d.itemId] = c0 + d.count; }
                            if (d.itemId == ItemIds.OrsParcasi) Milestone(1, run, globalRoom + 1, minutesTotal + roomMinutesVet);
                        }
                    }
                }
                // oda basina Tempo olgulari (Overdrive)
                for (int t = 0; t < (int)pf.tierUpsPerRoom; t++)
                { ledger.Handle(new CombatFact { kind = CombatFactKind.TierUp, rootId = rootSeq++, quality = ThreatQuality.Normal, time = clock }, form, 1); Count(camp.factCounts, "TierUp"); }
                if (rngBeh.NextDouble() < pf.peakHeldPerRoom)
                { ledger.Handle(new CombatFact { kind = CombatFactKind.PeakHeld, rootId = rootSeq++, quality = ThreatQuality.Normal, time = clock }, form, 3); Count(camp.factCounts, "PeakHeld"); }

                globalRoom++;
                camp.roomsPlayed++;
                minutesTotal += roomMinutesVet;
                if (PerkAvailable()) Milestone(0, run, globalRoom, minutesTotal);

                if (deathAt < 1.0) { died = true; RecordRoom(camp, run, roomName, acc, rules, skill, ownType, minutesTotal - runMinutesStart, roomMinutesNew); break; }

                // ── oda temizlendi (RoomManager.FinishRoomCleared :385-418) ──
                // Form secimi ve rota (RouteFlow.HandleRoomCleared :186-257)
                if (roomName == D.chapter.formChoiceBossRoom && form == SkillFormKind.None) form = pf.form;
                if ((roomName == D.chapter.formChoiceBossRoom || roomName == D.chapter.echoBossRoom) && !routeStarted && form != SkillFormKind.None)
                {
                    routeStarted = true;
                    VRoute rt = form == SkillFormKind.Human ? D.chapter.human : D.chapter.demon;
                    sequence.AddRange(rt.rooms);
                    sequence.Add(rt.parentBossRoom);
                }
                VRoute cur = form == SkillFormKind.Human ? D.chapter.human : form == SkillFormKind.Demon ? D.chapter.demon : null;
                if (cur != null && roomName == cur.parentBossRoom && routeStarted && sequence.Count == D.chapter.commonRooms.Count + cur.rooms.Count + 1)
                {
                    if (pf.killOtherParent && cur.otherParentBossRoom != null) sequence.Add(cur.otherParentBossRoom);
                    sequence.Add(cur.finalBossRoom);
                }
                // 1. bekleyen kapi odulu (RunManager.GrantPendingReward): Altin -> GoldRewardSO.GrantReward (:10-25)
                if (pendingReward == "Gold")
                {
                    int amount = room.goldReward > 0 ? room.goldReward : D.goldRewardDefaultAmount;
                    acc.goldDoor += amount; camp.goldDoor += amount;
                }
                pendingReward = null;
                cleared++;
                RecordRoom(camp, run, roomName, acc, rules, skill, ownType, minutesTotal - runMinutesStart, roomMinutesNew);
                if (cleared >= sequence.Count) break; // run tamamlandi: kapi yok
                // 2. kapilar (SealBoonRun.AssignDoors :200-237, RollOffer :239-248)
                int doors = room.doorCount ?? 0;
                if (doors > 0)
                {
                    var offers = new List<string> { "Seal" };
                    var used = new HashSet<string> { "Seal" };
                    for (int i = 1; i < doors; i++)
                    {
                        string o = "Seal";
                        for (int tries = 0; tries < 8; tries++)
                        {
                            double r = rngDoor.NextDouble();
                            string c = r < 0.5 ? "Seal" : r < 0.62 ? "Deepen" : r < 0.76 ? "Gold" : r < 0.9 ? "Breath" : "PreTempo";
                            if (c == "Seal" || !used.Contains(c)) { o = c; break; }
                        }
                        used.Add(o); offers.Add(o);
                    }
                    camp.doorsOffered++;
                    if (offers.Contains("Gold")) { camp.goldDoorsOffered++; if (D.goldRewardDefaultAmount == 0) camp.goldDoorZeroDescribed++; }
                    switch (pf.door)
                    {
                        case DoorPolicy.AltinVarsaAltin: pendingReward = offers.Contains("Gold") ? "Gold" : "Seal"; break;
                        case DoorPolicy.NefesSonraMuhur: pendingReward = offers.Contains("Breath") ? "Breath" : "Seal"; break;
                        default: pendingReward = "Seal"; break;
                    }
                }
            }

            // ── kosu sonu (EconomyManager.EndRun): altin ve run envanteri kaliciya; gun ilerler, stok yenilenir ──
            int runGold = (int)(acc.goldEnemy + acc.goldDoor);
            if ((long)pGold + runGold > int.MaxValue) camp.overflowSeen++;
            pGold += runGold;
            foreach (var kv in runInv.c) persist.Add(kv.Key, kv.Value);
            dayIndex++;
            if (cleared >= 1) { shopStockDay = dayIndex; purchased.Clear(); } // RunEndRules.Apply :19-32

            // ── Hub: ilk perk (yalniz Hub'da alinir) ──
            if (PerkAvailable())
            {
                foreach (PerkDef p in PerkCatalog.All)
                    if (rules.CanUnlock(skill, p.id, form, true) == UnlockReason.Ok) { rules.Unlock(skill, p.id, form, true); break; }
            }
            // ── Hub: dukkan + demirci (oyuncu politikasi VARSAYIM: once eksik malzemeyi dukkandan al, sonra dene; tas gerektigi kadar) ──
            var lookups = new ShopLookups
            {
                ItemBuyPrice = id => D.items.TryGetValue(id, out VItem it) ? it.buyPrice : 0,
                ItemSellPrice = id => D.items.TryGetValue(id, out VItem it) ? it.sellPrice : 0,
            };
            var stock = new ShopStockData { baseEntries = D.shop.baseEntries, dailyPool = D.shop.dailyPool, dailySlotCount = D.shop.dailySlotCount, specials = D.shop.specials };
            int shopSpent = 0, attempts = 0, fails = 0;
            for (int guard = 0; guard < 500; guard++)
            {
                WeaponNextAction act = WeaponUpgradeRules.GetNextAction(weaponLevel, rarity);
                if (act == WeaponNextAction.Maxed) { Count(camp.stops, "azami"); break; }
                WeaponUpgradeCost cost; float baseChance;
                if (act == WeaponNextAction.LevelUp)
                {
                    cost = WeaponUpgradeRules.GetLevelUpCost(weaponLevel + 1, GoldCost(cfg.weapon, weaponLevel), ownType);
                    baseChance = SuccessRate(cfg.weapon, weaponLevel);
                }
                else
                {
                    if (!persist.Has(ItemIds.OrsParcasi)) { Count(camp.stops, "ors_parcasi_yok"); break; }
                    cost = WeaponUpgradeRules.GetAwakenCost(rarity, ownType);
                    baseChance = WeaponUpgradeRules.GetAwakenBaseChance(rarity);
                }
                int stonesNeeded = WeaponUpgradeRules.StonesNeededFor100(baseChance);
                int stones = Math.Min(stonesNeeded, persist.Get(ItemIds.TavlamaTasi));
                var need = new Dictionary<string, int>();
                foreach (ItemCostLine l in cost.items) need[l.itemId] = (need.TryGetValue(l.itemId, out int nn) ? nn : 0) + l.count;
                if (stones > 0) need[ItemIds.TavlamaTasi] = (need.TryGetValue(ItemIds.TavlamaTasi, out int ns) ? ns : 0) + stones;
                // eksikleri dukkandan karsila
                var offers = ShopStockResolver.Resolve(stock, saveSeed, shopStockDay, purchased, null, lookups);
                var buys = new List<(ShopOffer o, int n)>();
                int buyGold = 0; bool ok = true;
                foreach (var kv in need)
                {
                    int missing = kv.Value - persist.Get(kv.Key);
                    if (missing <= 0) continue;
                    foreach (ShopOffer o in offers.Where(o => o.kind == ShopOfferKind.Item && o.itemId == kv.Key && !o.SoldOut).OrderBy(o => o.unitPrice))
                    {
                        int take = o.Unlimited ? missing : Math.Min(missing, o.remainingQuantity);
                        if (take <= 0) continue;
                        buys.Add((o, take)); buyGold += take * o.unitPrice; missing -= take;
                        if (missing <= 0) break;
                    }
                    if (missing > 0) { ok = false; Count(camp.stops, (act == WeaponNextAction.LevelUp ? "seviye:" : "uyanis:") + "eksik_malzeme_dukkanda_yok:" + kv.Key); break; }
                }
                if (!ok) break;
                if (pGold < cost.gold + buyGold) { Count(camp.stops, (act == WeaponNextAction.LevelUp ? "seviye:" : "uyanis:") + (buyGold > 0 ? "altin_yetmez(dukkan_dahil)" : "altin_yetmez")); break; }
                foreach (var (o, n) in buys)
                {
                    persist.Add(o.itemId, n); pGold -= n * o.unitPrice; shopSpent += n * o.unitPrice;
                    if (!o.Unlimited) ShopStockResolver.RecordPurchase(purchased, o.slotId, n);
                }
                pGold -= cost.gold;
                foreach (var kv in need) persist.Add(kv.Key, -kv.Value);
                if (pGold < 0 || persist.c.Values.Any(v => v < 0)) camp.negativeSeen++;
                float chance = WeaponUpgradeRules.GetSuccessChance(baseChance, stones);
                float roll = (float)Math.Min(rngUp.NextDouble(), 0.9999999);
                attempts++;
                if (act == WeaponNextAction.LevelUp)
                {
                    LevelAttemptResult res = WeaponUpgradeRules.ResolveLevelAttempt(weaponLevel, rarity, roll, chance);
                    if (res.outcome != WeaponAttemptOutcome.Success) fails++;
                    weaponLevel = res.newLevel;
                }
                else
                {
                    AwakenAttemptResult res = WeaponUpgradeRules.ResolveAwakenAttempt(rarity, roll, chance);
                    if (res.outcome != WeaponAttemptOutcome.Success) fails++;
                    rarity = res.newRarity;
                }
                if (weaponLevel >= 1) Milestone(2, run, globalRoom, minutesTotal);
                if (weaponLevel >= 2) Milestone(3, run, globalRoom, minutesTotal);
                if (rarity >= WeaponRarity.Nadir) Milestone(4, run, globalRoom, minutesTotal);
                if (rarity >= WeaponRarity.Destansi) Milestone(5, run, globalRoom, minutesTotal);
                // Yemin: Efsanevi + kitte yemin (WeaponProgressionService.IsOathSelectionAvailable :292-297); ilk secim ucretsiz (:300-308)
                if (rarity >= WeaponRarity.Efsanevi && cfg.weapon.hasKit) Milestone(6, run, globalRoom, minutesTotal);
                if (rarity >= WeaponRarity.Mitik) Milestone(7, run, globalRoom, minutesTotal);
            }

            int sumLevels = SkillTreeIds.BaseTrees.Sum(t => rules.GetLevel(skill, t)) + rules.GetLevel(skill, SkillTreeIds.Human);
            int sumXp = SkillTreeIds.BaseTrees.Sum(t => rules.GetXp(skill, t));
            camp.runs[run - 1] = new double[]
            {
                runGold, pGold, weaponLevel, (int)rarity, cleared, died ? 1 : 0, sumXp, sumLevels, persist.Get(ItemIds.HamDemir), persist.Get(ownType),
                persist.Get(ItemIds.TavlamaTasi), persist.Get(ItemIds.UyanisOzu), shopSpent, attempts, fails, minutesTotal,
            };
            sig.Append(run).Append(':').Append(runGold).Append(',').Append(pGold).Append(',').Append(weaponLevel).Append(',').Append((int)rarity)
               .Append(',').Append(cleared).Append(',').Append(sumXp).Append(',').Append(acc.defGiven.ToString("F3", Inv)).Append(';');
        }
        foreach (var kv in camp.itemCounts.OrderBy(k => k.Key, StringComparer.Ordinal)) sig.Append(kv.Key).Append('=').Append(kv.Value).Append(';');
        foreach (Mile m in camp.miles) sig.Append(m.run).Append('/').Append(m.globalRoom).Append(';');
        camp.signature = sig.ToString();
        return camp;
    }

    static readonly Envanter EmptyInv = new Envanter();

    static void Count(Dictionary<string, long> map, string key)
    {
        map.TryGetValue(key, out long c); map[key] = c + 1;
    }

    static void RecordRoom(Campaign camp, int run, string roomName, RunAcc acc, SkillTreeRules rules, SkillTreeSaveState skill, string ownType, double minutesVet, double roomMinutesNew)
    {
        if (run != 1) return;
        Envanter it = acc.items;
        int otherType = 0;
        foreach (WeaponType wt in new[] { WeaponType.Sword, WeaponType.DualBlades, WeaponType.Katana, WeaponType.Greatsword, WeaponType.Scythe, WeaponType.Spear, WeaponType.WarHammer, WeaponType.DualSwords })
        {
            string id = ItemIds.TypeMaterialFor(wt);
            if (id != ownType) otherType += it.Get(id);
        }
        int plak = it.c.Where(kv => kv.Key.StartsWith(ItemIds.PlakPrefix, StringComparison.Ordinal)).Sum(kv => kv.Value);
        double prevNew = camp.room1 == null || camp.room1Names.Count == 0 ? 0 : camp.room1[camp.room1Names.Count - 1][26];
        var row = new double[]
        {
            acc.goldEnemy, acc.goldDoor, acc.goldEnemy + acc.goldDoor, it.Get(ItemIds.HamDemir), ownType == ItemIds.HamDemir ? it.Get(ItemIds.HamDemir) : it.Get(ownType), otherType,
            it.Get(ItemIds.TavlamaTasi), it.Get(ItemIds.UyanisOzu), it.Get(ItemIds.OrsParcasi), plak, it.Get(ItemIds.SeytanBoynuzu), it.Get(ItemIds.EbeveynMuhru),
            rules.GetXp(skill, SkillTreeIds.Dash), rules.GetXp(skill, SkillTreeIds.Parry), rules.GetXp(skill, SkillTreeIds.Cadence), rules.GetXp(skill, SkillTreeIds.Overdrive),
            rules.GetXp(skill, SkillTreeIds.Human), acc.defWanted, acc.defGiven, acc.alacakPaid, acc.threats, acc.enemies, acc.duels, acc.crowdWaves, acc.elites,
            minutesVet, prevNew + roomMinutesNew,
        };
        var list = camp.room1 == null ? new List<double[]>() : camp.room1.ToList();
        list.Add(row);
        camp.room1 = list.ToArray();
        camp.room1Names.Add(roomName);
    }

    // ───────────────────────── cikti ─────────────────────────

    static double Q(List<double> v, double q)
    {
        if (v.Count == 0) return double.NaN;
        var s = v.OrderBy(x => x).ToList();
        double pos = q * (s.Count - 1);
        int lo = (int)Math.Floor(pos), hi = (int)Math.Ceiling(pos);
        return s[lo] + (s[hi] - s[lo]) * (pos - lo);
    }

    static string F(double v) => double.IsNaN(v) ? "" : v.ToString("0.##", Inv);

    static void WriteRoomCurve(string path, List<Config> configs, List<Campaign[]> res)
    {
        var lines = new List<string> { "config;oda_sira;oda;metrik;n;p10;p50;p90;ortalama" };
        for (int c = 0; c < configs.Count; c++)
        {
            Campaign[] cs = res[c];
            int maxRooms = cs.Max(x => x.room1Names.Count);
            for (int r = 0; r < maxRooms; r++)
            {
                var have = cs.Where(x => x.room1Names.Count > r).ToList();
                string name = string.Join("/", have.Select(x => x.room1Names[r]).Distinct());
                for (int m = 0; m < RoomMetrics.Length; m++)
                {
                    var v = have.Select(x => x.room1[r][m]).ToList();
                    lines.Add(configs[c].id + ";" + (r + 1) + ";" + name + ";" + RoomMetrics[m] + ";" + v.Count + ";" + F(Q(v, .1)) + ";" + F(Q(v, .5)) + ";" + F(Q(v, .9)) + ";" + F(v.Average()));
                }
            }
        }
        File.WriteAllLines(path, lines);
    }

    static void WriteRunCurve(string path, List<Config> configs, List<Campaign[]> res, int runs)
    {
        var lines = new List<string> { "config;kosu;metrik;n;p10;p50;p90;ortalama" };
        for (int c = 0; c < configs.Count; c++)
            for (int r = 0; r < runs; r++)
                for (int m = 0; m < RunMetrics.Length; m++)
                {
                    var v = res[c].Select(x => x.runs[r][m]).ToList();
                    lines.Add(configs[c].id + ";" + (r + 1) + ";" + RunMetrics[m] + ";" + v.Count + ";" + F(Q(v, .1)) + ";" + F(Q(v, .5)) + ";" + F(Q(v, .9)) + ";" + F(v.Average()));
                }
        File.WriteAllLines(path, lines);
    }

    static void WriteMilestones(string path, List<Config> configs, List<Campaign[]> res, int seeds)
    {
        var lines = new List<string> { "config;esik;ulasan;toplam;kosu_p10;kosu_p50;kosu_p90;oda_p10;oda_p50;oda_p90;dakika_usta_p10;dakika_usta_p50;dakika_usta_p90" };
        for (int c = 0; c < configs.Count; c++)
            for (int m = 0; m < Milestones.Length; m++)
            {
                var got = res[c].Where(x => x.miles[m].run >= 0).Select(x => x.miles[m]).ToList();
                var rv = got.Select(x => (double)x.run).ToList(); var gv = got.Select(x => (double)x.globalRoom).ToList(); var mv = got.Select(x => x.minutes).ToList();
                lines.Add(configs[c].id + ";" + Milestones[m] + ";" + got.Count + ";" + seeds + ";" + F(Q(rv, .1)) + ";" + F(Q(rv, .5)) + ";" + F(Q(rv, .9)) + ";"
                    + F(Q(gv, .1)) + ";" + F(Q(gv, .5)) + ";" + F(Q(gv, .9)) + ";" + F(Q(mv, .1)) + ";" + F(Q(mv, .5)) + ";" + F(Q(mv, .9)));
            }
        File.WriteAllLines(path, lines);
    }

    static void WriteCounts(string path, List<Config> configs, List<Campaign[]> res)
    {
        var lines = new List<string> { "config;tur;anahtar;toplam" };
        var allItems = new SortedSet<string>(StringComparer.Ordinal);
        foreach (VLoot t in D.lootTables.Values) foreach (VLootEntry e in t.entries) allItems.Add(e.itemId);
        foreach (VLoot t in D.lootTables.Values) foreach (VGuaranteed g in t.guaranteed) allItems.Add(g.itemId);
        foreach (WeaponType wt in Enum.GetValues(typeof(WeaponType)))
        {
            LootRollTable tb = LootDefaults.Build(LootEnemyRole.BigBoss, EnemyFaction.Unassigned);
            foreach (LootRollEntry e in tb.entries) allItems.Add(e.itemId);
        }
        allItems.Add(ItemIds.OrsParcasi); allItems.Add(ItemIds.EbeveynMuhru);
        for (int c = 0; c < configs.Count; c++)
        {
            Campaign[] cs = res[c];
            foreach (string id in allItems)
                lines.Add(configs[c].id + ";esya;" + id + ";" + cs.Sum(x => x.itemCounts.TryGetValue(id, out long v) ? v : 0));
            foreach (string k in cs.SelectMany(x => x.factCounts.Keys).Distinct().OrderBy(x => x, StringComparer.Ordinal))
                lines.Add(configs[c].id + ";olgu;" + k + ";" + cs.Sum(x => x.factCounts.TryGetValue(k, out long v) ? v : 0));
            foreach (string k in cs.SelectMany(x => x.stops.Keys).Distinct().OrderBy(x => x, StringComparer.Ordinal))
                lines.Add(configs[c].id + ";demirci_durus;" + k + ";" + cs.Sum(x => x.stops.TryGetValue(k, out long v) ? v : 0));
            lines.Add(configs[c].id + ";altin;dusman;" + cs.Sum(x => x.goldEnemy));
            lines.Add(configs[c].id + ";altin;kapi;" + cs.Sum(x => x.goldDoor));
            lines.Add(configs[c].id + ";kapi;kapili_oda_sayisi;" + cs.Sum(x => x.doorsOffered));
            lines.Add(configs[c].id + ";kapi;altin_teklifli_oda;" + cs.Sum(x => x.goldDoorsOffered));
            lines.Add(configs[c].id + ";kapi;aciklamasi_+0_altin_olan_altin_teklifi;" + cs.Sum(x => x.goldDoorZeroDescribed));
            lines.Add(configs[c].id + ";oda;oynanan;" + cs.Sum(x => x.roomsPlayed));
            lines.Add(configs[c].id + ";denetim;negatif_deger;" + cs.Sum(x => x.negativeSeen));
            lines.Add(configs[c].id + ";denetim;tasma;" + cs.Sum(x => x.overflowSeen));
        }
        File.WriteAllLines(path, lines);
    }

    /// <summary>Statik oda tablosu: asset'teki planli dusman/altin, kapi sayisi, kapi altini (tohumsuz bilgi).</summary>
    static void WriteRoomPlanTable(string path)
    {
        var lines = new List<string> { "oda;dosya;tur;zorluk;dalga;planli_dusman;planli_oldurme_altini;extraKillGold;kapi_altini(goldReward);kapi_sayisi" };
        foreach (var kv in D.rooms.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            VRoom r = kv.Value;
            int enemies = r.waves.Sum(w => w.groups.Where(g => g.count > 0).Sum(g => g.count));
            int gold = r.waves.Sum(w => w.groups.Where(g => g.count > 0 && E(g.enemy) != null).Sum(g => g.count * Math.Max(0, E(g.enemy).goldDrop)));
            lines.Add(kv.Key + ";" + r.file + ";" + RunLayout.KindOf(r.encounterType, r.isBossRoom) + ";" + r.difficulty + ";" + r.waves.Count + ";" + enemies + ";" + gold + ";"
                + r.extraKillGold + ";" + r.goldReward + ";" + (r.doorCount.HasValue ? r.doorCount.Value.ToString(Inv) : "yok"));
        }
        File.WriteAllLines(path, lines);
    }
}
