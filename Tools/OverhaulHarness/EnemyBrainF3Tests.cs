using System;
using System.Collections.Generic;

// F3 (dusman tarafi) saf mantik kontrolleri: hamle kutuphanesi, butce sorgusu/zincir, gard kilidi, kirilma siniri,
// kacis yollari, oda yogunlugu. EnemyBrainGroups() icinden cagrilir.
public static partial class Program
{
    public static void EnemyBrainF3Groups()
    {
        Group("E6 Hamle kutuphanesi", BrainLibrary);
        Group("E7 Karsilik ve sahte hamle", BrainCounterFeint);
        Group("E8 Butce sorgusu ve zincir", BrainBudgetF3);
        Group("E9 Gard kilidi", BrainGuardLock);
        Group("E10 Kirilma siniri", BrainBreakLimiter);
        Group("E11 Kacis yollari", BrainEscapeLanes);
        Group("E12 Oda yogunlugu", BrainDensity);
    }

    private static readonly EnemyArchetype[] AllArchetypes =
    {
        EnemyArchetype.Melee, EnemyArchetype.Duelist, EnemyArchetype.Warden, EnemyArchetype.Assassin, EnemyArchetype.Caster,
        EnemyArchetype.Trapper, EnemyArchetype.Resonator, EnemyArchetype.Berserker, EnemyArchetype.Colossus
    };

    // ───────────────────────── E6 ─────────────────────────
    private static void BrainLibrary()
    {
        foreach (EnemyArchetype a in AllArchetypes)
        {
            List<AttackDefinition> moves = EnemyMoveLibrary.For(a);
            Check(a + " hamle listesi bos degil", moves.Count > 0);
            List<string> issues = new List<string>();
            HashSet<string> ids = new HashSet<string>();
            foreach (AttackDefinition m in moves)
            {
                issues.AddRange(AttackDefinition.Validate(m, 0.22f, 0.35f));
                Check(a + " kimlik tekil: " + m.id, ids.Add(m.id));
            }
            Check(a + " adalet kurallarina uyar", issues.Count == 0, string.Join("; ", issues));
            foreach (AttackDefinition m in moves)
                if (!string.IsNullOrEmpty(m.followUpId))
                    Check(a + " zincir devami var: " + m.followUpId, ids.Contains(m.followUpId));
            // Taahhut noktasi gecmeden izleme biter (taahhut sonrasi nisan kilitli: makine de kilitler).
            bool trackOk = true;
            foreach (AttackDefinition m in moves) if (m.IsAttack && m.trackSeconds > m.windup) trackOk = false;
            Check(a + " izleme hazirliktan uzun degil", trackOk);
        }

        List<AttackDefinition> duelist = EnemyMoveLibrary.Duelist();
        string[] required = { "h_slash", "overhead", "thrust", "delayed", "feint", "double", "counter", "guard" };
        foreach (string id in required) Check("Duelist repertuvari: " + id, duelist.Exists(m => m.id == id));
        AttackDefinition overhead = duelist.Find(m => m.id == "overhead");
        Check("agir inis parry'lenmez ama carpisilir", !overhead.parryable && overhead.clashable && overhead.threatCost == 2);
        Check("gecikmeli kesik AntiParry", duelist.Find(m => m.id == "delayed").Has(AttackTag.AntiParry));
        Check("sahte hamle Usta", duelist.Find(m => m.id == "feint").minIntelligence == EnemyIntelligence.Master);
        Check("karsilik gozlenen saldiriya bagli", duelist.Find(m => m.id == "counter").requiresPlayerAttack);
        Check("gard saldiri degil", !duelist.Find(m => m.id == "guard").IsAttack);

        List<AttackDefinition> berserker = EnemyMoveLibrary.Berserker();
        Check("Vahsi zinciri super zirhli", berserker.TrueForAll(m => m.superArmor));
        Check("Vahsi zincir sonu uzun aciklik", berserker.Find(m => m.id == "chain3").recovery >= 1.2f);
        List<AttackDefinition> colossus = EnemyMoveLibrary.Colossus();
        Check("Dev alan vurusu parry/carpisma kabul etmez", colossus.Exists(m => m.weight == ThreatWeight.Area && !m.parryable && !m.clashable && m.dodgeable));

        Eq("Duelist elit Usta", EnemyIntelligence.Master, EnemyMoveLibrary.DefaultIntelligence(EnemyArchetype.Duelist, true));
        Eq("Duelist Veteran", EnemyIntelligence.Veteran, EnemyMoveLibrary.DefaultIntelligence(EnemyArchetype.Duelist, false));
        Eq("Melee Icgudusel", EnemyIntelligence.Instinct, EnemyMoveLibrary.DefaultIntelligence(EnemyArchetype.Melee, false));
        Eq("Melee elit Egitimli", EnemyIntelligence.Trained, EnemyMoveLibrary.DefaultIntelligence(EnemyArchetype.Melee, true));
        Eq("Warden Egitimli", EnemyIntelligence.Trained, EnemyMoveLibrary.DefaultIntelligence(EnemyArchetype.Warden, false));

        // Boss uyumlulugu artik hamle verisinde (EnemyMoveLibrary.BossMoves; ayrinti EnemyBrain2Tests).
        List<EnemyMoveLibrary.BossMoveSpec> bossSpecs = new List<EnemyMoveLibrary.BossMoveSpec>
        {
            new EnemyMoveLibrary.BossMoveSpec { type = BossMoveType.GroundSlam, weight = 1f, maxRange = 99f, windup = 0.6f, radius = 2.5f, damageMultiplier = 1f },
            new EnemyMoveLibrary.BossMoveSpec { type = BossMoveType.SprintDash, weight = 1f, maxRange = 99f, windup = 0.6f, damageMultiplier = 1f },
            new EnemyMoveLibrary.BossMoveSpec { type = BossMoveType.ChainStrike, weight = 1f, maxRange = 99f, windup = 0.3f, count = 3, damageMultiplier = 1f },
        };
        List<AttackDefinition> bossMoves = EnemyMoveLibrary.BossMoves(bossSpecs, EnemyMoveLibrary.BossTuning.Default, false);
        AttackDefinition slam = bossMoves.Find(m => m.id == "ground_slam");
        Check("boss yer vurusu alan: parry/carpisma yok, kacilir", !slam.parryable && !slam.clashable && slam.dodgeable && slam.weight == ThreatWeight.Area);
        AttackDefinition bossDash = bossMoves.Find(m => m.id == "dash");
        Check("boss atilmasi carpisilir ve parry'lenir", bossDash.clashable && bossDash.parryable);
        Check("boss agir vurus parry'lenmez", !bossMoves.Find(m => m.id == "chain_last_heavy").parryable);

        // Kopya bagimsiz.
        AttackDefinition c = overhead.Clone();
        c.windup = 9f;
        Check("kopya asli degistirmez", overhead.windup < 1f);

        // Validate gercekten yakalar.
        AttackDefinition bad = Move("bad", 0f, 2f);
        bad.windup = 0.1f;
        Check("kisa hazirlik yakalanir", AttackDefinition.Validate(bad, 0.22f, 0.35f).Count > 0);
        AttackDefinition badFeint = Move("bf", 0f, 2f, AttackTag.Feint);
        badFeint.feintAt01 = 0.5f; badFeint.commitAt01 = 0.4f;
        Check("taahhutten sonraki sahte hamle yakalanir", AttackDefinition.Validate(badFeint, 0.22f, 0.35f).Count > 0);
    }

    // ───────────────────────── E7 ─────────────────────────
    private static void BrainCounterFeint()
    {
        List<AttackDefinition> moves = EnemyMoveLibrary.Duelist();
        BrainContext idle = Ctx(1.5f, EnemyIntelligence.Master, 4);
        Check("oyuncu saldirmiyorsa karsilik yok", Count(Histogram(moves, idle), "counter") == 0);
        BrainContext attacking = idle; attacking.playerAttacking = true;
        Check("oyuncu saldirirken karsilik secilebilir", Count(Histogram(moves, attacking), "counter") > 0);
        BrainContext trained = attacking; trained.intelligence = EnemyIntelligence.Veteran;
        Check("Veteran sahte hamle yapmaz", Count(Histogram(moves, trained), "feint") == 0);

        // Sahte hamle: taahhutten once iptal olur, devami secilebilir; taahhutten sonra iptal yok.
        AttackDefinition feint = moves.Find(m => m.id == "feint");
        EnemyStateMachine sm = new EnemyStateMachine();
        BrainTransition tr;
        sm.Begin(feint, feint.windup, 0f);
        Check("sahte hamle aninda iptal", sm.TryCancelBeforeCommit(feint.windup * feint.feintAt01 + 0.001f, out tr));
        Eq("devam hamlesi bekliyor", "feint_cut", sm.PendingFollowUpId);
        BrainContext follow = Ctx(1.5f, EnemyIntelligence.Master, 4);
        follow.pendingFollowUpId = sm.PendingFollowUpId;
        Check("devam hamlesi secilebilir", Count(Histogram(moves, follow), "feint_cut") > 0);
        sm = new EnemyStateMachine();
        sm.Begin(feint, feint.windup, 0f);
        Check("taahhutten sonra sahte hamle iptal edilemez", !sm.TryCancelBeforeCommit(feint.windup * feint.commitAt01 + 0.01f, out tr));

        // Baski bekleme suresini olcekler, uyari (hazirlik) suresine dokunmaz.
        AttackDefinition slash = moves.Find(m => m.id == "h_slash");
        EnemyStateMachine fast = new EnemyStateMachine { CooldownScale = 0.5f };
        fast.Begin(slash, slash.windup, 0f);
        NearEq("olcek hazirligi kisaltmaz", slash.windup, fast.HitTime);
        int guard = 0;
        while (guard++ < 10 && fast.Tick(10f, out tr)) { }
        float end = slash.windup + slash.active + slash.recovery;
        Check("olcekli bekleme yarida biter", !fast.OffCooldown("h_slash", end + slash.cooldown * 0.5f - 0.01f) && fast.OffCooldown("h_slash", end + slash.cooldown * 0.5f + 0.01f));
    }

    // ───────────────────────── E8 ─────────────────────────
    private static void BrainBudgetF3()
    {
        ThreatBudget b = new ThreatBudget { Capacity = 3, MaxAttackers = 2, HeavyGapSeconds = 0.6f };
        Check("bos butcede sorgu evet", b.CanReserve(1, 1, 0f));
        Eq("sorgu siraya yazmaz", 0, b.WaitingCount(0f));
        b.TryReserve(1, 1, 2f, 0f);
        b.TryReserve(2, 1, 2f, 0f);
        Check("saldirgan siniri sorguda gorunur", !b.CanReserve(3, 1, 0.1f));
        Check("kira tutan kendi yerini gorur", b.CanReserve(1, 1, 0.1f));
        Check("reddedilen siraya girer", !b.TryReserve(3, 1, 1f, 0.1f) && b.WaitingCount(0.1f) == 1);
        Check("sonradan gelen, bekleyenin onune gecemez (sorgu)", !b.CanReserve(4, 1, 0.2f) || b.CanReserve(3, 1, 0.2f));
        b.Release(2);
        Check("yer acilinca once bekleyen", b.CanReserve(3, 1, 0.3f) && !b.CanReserve(4, 1, 0.3f));

        // Zincir: kira tutan siradakileri beklemeden devam eder; kapasite yine sinirlar.
        b.Clear(); b.Capacity = 3; b.MaxAttackers = 2;
        b.TryReserve(1, 1, 0.5f, 0f);
        b.TryReserve(2, 1, 2f, 0f);
        b.TryReserve(3, 1, 1f, 0.1f); // bekler
        Check("zincir devami kirayi gunceller", b.TryExtend(1, 1, 0.5f, 0.4f) && b.Holds(1));
        Check("zincir devami agir maliyete cikar (kapasite yeter)", b.TryExtend(1, 2, 0.5f, 0.8f));
        Eq("zincirde kapasite asilmaz", 3, b.Used(0.8f));
        Check("kapasiteyi asan devam reddedilir", !b.TryExtend(1, 3, 0.5f, 0.9f));
        Check("kirasi olmayan devam edemez", !b.TryExtend(7, 1, 0.5f, 0.9f));
    }

    // ───────────────────────── E9 ─────────────────────────
    private static void BrainGuardLock()
    {
        GuardMeter g = new GuardMeter(100f) { BrokenSeconds = 1f, RebreakLockSeconds = 4f };
        g.Tick(0f);
        Check("ilk kirilma", g.Absorb(150f, 0f) && g.Broken);
        g.Tick(1.1f);
        Check("toparlandi", !g.Broken && g.IsRebreakLocked(1.2f));
        Check("kilitte zorla kirma yok", !g.Break(1.5f));
        Check("kilitte asiri darbe de kirmaz", !g.Absorb(500f, 2f) && !g.Broken && g.Value > 0f);
        Check("kilit bitince kirilabilir", g.Break(5.3f));
        // Uzun bir dovus: her darbe gardi kirmaya yeter; gard zamanin cogunda ACIK kalmaz (kilit yok).
        GuardMeter boss = new GuardMeter(100f) { BrokenSeconds = 1f, RebreakLockSeconds = 5f, RegenDelay = 0.5f, RegenPerSecond = 40f };
        float brokenTime = 0f;
        for (int i = 0; i < 400; i++)
        {
            float t = i * 0.1f;
            boss.Tick(t);
            boss.Break(t);
            if (boss.Broken) brokenTime += 0.1f;
        }
        Check("gard kilidi olusmaz", brokenTime <= 40f * 0.25f, "kirik=" + brokenTime);

        GuardMeter r = new GuardMeter(100f);
        r.Absorb(50f, 0f);
        r.Resize(200f);
        NearEq("buyutmede doluluk korunur", 100f, r.Value);
        GuardMeter z = new GuardMeter(0f);
        z.Resize(80f);
        NearEq("gardsizdan gardliya: dolu baslar", 80f, z.Value);
    }

    // ───────────────────────── E10 ─────────────────────────
    private static void BrainBreakLimiter()
    {
        BreakLimiter l = new BreakLimiter(6f);
        Check("ilk kirilma serbest", l.CanBreak(0f));
        l.NoteBreakStarted();
        Check("kirilma surerken ikinci yok", !l.CanBreak(0.1f));
        l.NoteBreakEnded(0.5f);
        Check("aralik dolmadan yok", !l.CanBreak(3f));
        Check("aralik dolunca var", l.CanBreak(6.6f));
        BreakLimiter normal = new BreakLimiter(0f);
        normal.NoteBreakStarted(); normal.NoteBreakEnded(1f);
        Check("normal dusmanda sinir yok", normal.CanBreak(1f));
    }

    // ───────────────────────── E11 ─────────────────────────
    private static void BrainEscapeLanes()
    {
        float start;
        NearEq("bos cevre 360", 360f, EscapeLanes.LargestGap(new List<float>(), out start));
        NearEq("iki dusman karsilikli", 180f, EscapeLanes.LargestGap(new List<float> { 0f, 180f }, out start));
        NearEq("sarmalama dahil", 300f, EscapeLanes.LargestGap(new List<float> { 350f, 50f }, out start));
        List<float> three = new List<float> { 0f, 120f, 240f };
        Check("dorduncu dusman 70 derecelik yolu kapatmaz", !EscapeLanes.WouldSeal(three, 60f, 70f));
        Check("tek genis yolu bolen dusman kapatir", EscapeLanes.WouldSeal(new List<float> { 0f, 60f, 120f, 180f, 240f }, 300f, 70f));

        bool sealing;
        float a = EscapeLanes.ChooseHoldAngle(10f, new List<float> { 0f, 90f }, 70f, 400f, out sealing);
        Check("genis boslugun ortasina gider", Math.Abs(EscapeLanes.Normalize(a) - 225f) < 1f, "aci=" + a);
        Check("iki yari da acik kalir", !sealing);
        float step = EscapeLanes.ChooseHoldAngle(10f, new List<float> { 0f, 90f }, 70f, 30f, out sealing);
        Check("adim siniri", Math.Abs(EscapeLanes.Normalize(step - 10f + 180f) - 180f) <= 30.01f, "aci=" + step);
        // Sikisik cevre: yerinde durmak bile yolu kapatiyorsa geri cekilme isareti.
        EscapeLanes.ChooseHoldAngle(300f, new List<float> { 0f, 60f, 120f, 180f, 240f }, 70f, 10f, out sealing);
        Check("sikisik cevrede kapatma uyarisi", sealing);

        // Benzetim: 6 bekleyen dusman sirayla yer secer; hicbir anda butun yollar kapanmaz.
        List<float> ring = new List<float>();
        float[] desires = { 0f, 30f, 60f, 200f, 210f, 300f };
        bool everSealed = false;
        for (int i = 0; i < desires.Length; i++)
        {
            float chosen = EscapeLanes.ChooseHoldAngle(desires[i], ring, 70f, 360f, out sealing);
            if (sealing) continue; // geri cekilir: halkaya girmez
            ring.Add(chosen);
            if (ring.Count >= 2 && EscapeLanes.LargestGap(ring, out start) < 70f) everSealed = true;
        }
        Check("bekleme halkasi kacis yolunu kapatmaz", !everSealed);
    }

    // ───────────────────────── E12 ─────────────────────────
    private static DensityEntry E(string type, bool keep = false, int gold = 5, bool boss = false, bool elite = false)
    {
        return new DensityEntry { typeKey = type, mustKeep = keep, goldDrop = gold, isBoss = boss, isElite = elite };
    }

    private static void BrainDensity()
    {
        EncounterDensityRules r = new EncounterDensityRules();
        List<DensityEntry> wave = new List<DensityEntry>();
        for (int i = 0; i < 8; i++) wave.Add(E("Melee", false, 3));
        for (int i = 0; i < 5; i++) wave.Add(E("Caster", false, 7));
        for (int i = 0; i < 2; i++) wave.Add(E("Duelist", false, 15));
        wave.Add(E("Duelist", true, 15, false, true)); // elit
        for (int i = 0; i < 3; i++) wave.Add(E("Assassin", false, 17));

        int target = EncounterDensity.TargetCount(r, DensityEncounter.Normal, 1, 0, wave, false);
        Eq("normal oda ilk dalga hedefi", 3, target);
        List<int> keep = EncounterDensity.Select(wave, target);
        Eq("hedef kadar secilir", target, keep.Count);
        Check("elit her zaman kalir", keep.Contains(15));
        HashSet<string> types = new HashSet<string>();
        foreach (int i in keep) types.Add(wave[i].typeKey);
        Check("cesitlilik: tur tekrari yok", types.Count == keep.Count, "turler=" + types.Count);
        List<int> again = EncounterDensity.Select(wave, target);
        Check("deterministik", string.Join(",", keep) == string.Join(",", again));
        Check("ozgun sira korunur", IsSorted(keep));

        int later = EncounterDensity.TargetCount(r, DensityEncounter.Normal, 2, 1, wave, false);
        Eq("zor oda sonraki dalga 5", 5, later);
        Check("hedef normal 2-5 bandinda", target >= 2 && later <= 5);
        Eq("kalabalik 6-10", 7, EncounterDensity.TargetCount(r, DensityEncounter.Normal, 1, 2, wave, true));

        List<DensityEntry> bossWave = new List<DensityEntry> { E("Melee"), E("Boss", true, 75, true), E("Melee"), E("Caster") };
        Eq("boss + 1 destekci", 2, EncounterDensity.TargetCount(r, DensityEncounter.Boss, 1, 1, bossWave, false));
        Check("boss dalgasinda boss kalir", EncounterDensity.Select(bossWave, 2).Contains(1));
        List<DensityEntry> eliteWave = new List<DensityEntry> { E("Melee"), E("Melee"), E("Warden", true, 5, false, true), E("Caster") };
        Eq("elit oda: elit + 1", 2, EncounterDensity.TargetCount(r, DensityEncounter.Elite, 1, 0, eliteWave, false));
        Eq("elit oda kolay: elit tek", 1, EncounterDensity.TargetCount(r, DensityEncounter.Elite, 0, 0, eliteWave, false));
        List<DensityEntry> manyElites = new List<DensityEntry> { E("A", true, 1, false, true), E("B", true, 1, false, true), E("C", true, 1, false, true) };
        Check("korunanlar hedefi asarsa hepsi kalir", EncounterDensity.TargetCount(r, DensityEncounter.Normal, 1, 0, manyElites, false) == 3);
        Eq("az planli dalga dokunulmaz", 2, EncounterDensity.Select(new List<DensityEntry> { E("A"), E("B") }, 5).Count);

        Eq("dalga siniri 3: 0,2,4 (5 dalga)", "0,2,4", string.Join(",", EncounterDensity.SelectWaves(5, 3)));
        Eq("dalga siniri 2", "0,3", string.Join(",", EncounterDensity.SelectWaves(4, 2)));
        Eq("sinir yok", "0,1,2", string.Join(",", EncounterDensity.SelectWaves(3, 0)));
        Eq("boss dalgasi korunur", "0,2,3", string.Join(",", EncounterDensity.SelectWaves(4, 2, new List<bool> { false, false, true, false })));

        int[] gold = EncounterDensity.DistributeGold(new List<int> { 3, 7, 15 }, 98);
        int sum = 0; foreach (int g in gold) sum += g;
        Eq("altin toplami korunur", 98, sum);
        Check("agirliga gore dagilir", gold[2] > gold[1] && gold[1] > gold[0]);
        int[] even = EncounterDensity.DistributeGold(new List<int> { 0, 0, 0 }, 10);
        Eq("agirliksiz esit", 10, even[0] + even[1] + even[2]);

        bool c1 = EncounterDensity.IsCrowd(r, DensityEncounter.Normal, 1234, true, 20);
        bool c2 = EncounterDensity.IsCrowd(r, DensityEncounter.Normal, 1234, true, 20);
        Check("kalabalik karari tohumla kararli", c1 == c2);
        Check("kalabalik yalniz son dalgada", !EncounterDensity.IsCrowd(new EncounterDensityRules { crowdChance = 1f }, DensityEncounter.Normal, 1, false, 20));
        int crowds = 0;
        for (int s = 0; s < 1000; s++) if (EncounterDensity.IsCrowd(r, DensityEncounter.Normal, s * 7919, true, 20)) crowds++;
        Check("kalabalik nadir (~%15)", crowds > 80 && crowds < 230, "sayi=" + crowds);

        DirectorBudgetRules d = new DirectorBudgetRules();
        Eq("normal butce 3", 3, d.Capacity(DensityEncounter.Normal, 1, false));
        Eq("zor butce 4", 4, d.Capacity(DensityEncounter.Normal, 2, false));
        Eq("normal 2 saldirgan", 2, d.MaxAttackers(DensityEncounter.Normal, false));
        Eq("elit 3 saldirgan", 3, d.MaxAttackers(DensityEncounter.Elite, false));
        Eq("kalabalik 4/3", 4, d.Capacity(DensityEncounter.Normal, 1, true));

        EnemyClassTuning tune = new EnemyClassTuning();
        Check("normal can carpani olculu", tune.Health(0) > 1f && tune.Health(0) <= 1.5f);
        NearEq("boss can carpani 1", 1f, tune.Health(3));
    }

    private static bool IsSorted(List<int> l)
    {
        for (int i = 1; i < l.Count; i++) if (l[i] < l[i - 1]) return false;
        return true;
    }
}
