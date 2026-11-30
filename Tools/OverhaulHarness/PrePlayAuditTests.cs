using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

// Oynanis testinden onceki denetim (2026-11-29): savunulabilirlik cizelgesi, direktor sinirlari, uzmanlasma dislamasi,
// XP egrisi ve kayit uzlastirmasi. Unity tarafi (EnemyBrain baglantisi, PerkHooks yeniden kurulumu) burada calismaz.
public static partial class Program
{
    private static void PrePlayAuditGroups()
    {
        Group("OD-1 savunma cozucusu gercek ActionResolver'da yasal", PaSolverSound);
        Group("OD-2 kuralsiz durumda savunulamayan diziler gercek", PaProblemIsReal);
        Group("OD-3 benzetim: geri donemeyen hatasiz oyuncu hic sikismaz, kimse ac kalmaz", PaScheduleSimulation);
        Group("OD-4 cizelge kurallari", PaScheduleRules);
        Group("OD-5 Tahakkum ve muaf saldirganlar", PaDirector);
        Group("OD-6 Hayalet ve Yarik birbirini dislar", PaExclusiveSpecs);
        Group("OD-7 XP esikleri formulle ayni, kayit uzlastirilir", PaXp);
        Group("OD-8 ondeki yoldas yakin dovusu kesmez, duvar ve mermi kurali ayni", PaAllySight);
        Group("OD-9 boss cagirmasi oda icinde dogar, yer yoksa kapasite harcanmaz", PaSummonPlacement);
        Group("OD-10 uGUI shader'lari _MainTex bildirir", PaUiShaders);
    }

    /// <summary>
    /// Kaynak denetimi (shader burada calismaz). Grafige atanan material'in shader'i _MainTex dokusu bildirmezse sprite'siz
    /// Image her yenilemede hata verir. Yeni bir arayuz shader'i eklenince listeye yaz.
    /// </summary>
    private static void PaUiShaders()
    {
        DirectoryInfo dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets", "_Project"))) dir = dir.Parent;
        Check("proje koku bulundu", dir != null);
        if (dir == null) return;
        string folder = Path.Combine(dir.FullName, "Assets", "_Project", "Resources", "Shaders");
        foreach (string name in new[] { "TempoNeonScreen", "TempoNeonComposite" })
        {
            string src = Regex.Replace(File.ReadAllText(Path.Combine(folder, name + ".shader")), @"//[^\r\n]*", "");
            int sub = src.IndexOf("SubShader", StringComparison.Ordinal);
            string props = sub > 0 ? src.Substring(0, sub) : "";
            Check(name + ": Properties icinde 2D _MainTex", Regex.IsMatch(props, @"\b_MainTex\s*\(\s*""[^""]*""\s*,\s*2D\s*\)"));
            if (name != "TempoNeonScreen") continue;
            Check(name + ": efekt dokuyu kullanmaz (gorunum ayni)", sub > 0 && !src.Substring(sub).Contains("_MainTex"));
            Check(name + ": _Strength varsayilani ayni", Regex.IsMatch(props, @"_Strength\s*\(""Strength"",\s*Float\)\s*=\s*1\.0"));
        }
    }

    private static void PaSummonPlacement()
    {
        Random rng = new Random(7);
        Func<float> roll = () => (float)rng.NextDouble();
        const float body = 0.71f; // 1x1 kutunun yari kosegeni
        // Boss odasi: ic sinir x +-25, y +-12.5 (Room_Boss). Boss odanin cesitli noktalarinda, duvar dibi ve koseler dahil.
        float[] xs = { -24.4f, -22f, 0f, 22f, 24.4f };
        float[] ys = { -11.9f, -10f, 0f, 10f, 11.9f };
        bool inside = true, ring = true, full = true, spaced = true, any = true;
        int oldOutside = 0;
        foreach (float bx in xs)
            foreach (float by in ys)
            {
                Func<SummonPlacement.Spot, bool> open = s => Math.Abs(bx + s.x) + body <= 25f && Math.Abs(by + s.y) + body <= 12.5f;
                any &= SummonPlacement.AnyOpen(open);
                for (int t = 0; t < 200; t++)
                {
                    double a = roll() * Math.PI * 2.0, d = 2.0 + 1.2 * roll(); // duzeltmeden onceki denetimsiz secim
                    if (!open(new SummonPlacement.Spot { x = (float)(Math.Cos(a) * d), y = (float)(Math.Sin(a) * d) })) oldOutside++;
                    List<SummonPlacement.Spot> spots = SummonPlacement.Plan(3, body, roll, open);
                    full &= spots.Count == 3;
                    for (int i = 0; i < spots.Count; i++)
                    {
                        double len = Math.Sqrt(spots[i].x * spots[i].x + spots[i].y * spots[i].y);
                        inside &= open(spots[i]);
                        ring &= len >= SummonPlacement.MinRadius - 0.001 && len <= SummonPlacement.MaxRadius + 0.001;
                        for (int j = 0; j < i; j++)
                        {
                            double dx = spots[i].x - spots[j].x, dy = spots[i].y - spots[j].y;
                            spaced &= Math.Sqrt(dx * dx + dy * dy) >= body - 0.001;
                        }
                    }
                }
            }
        Check("eski secim duvara ya da disari dusuyordu", oldOutside > 0, "n=" + oldOutside);
        Check("her nokta oda icinde ve govde sigiyor", inside);
        Check("halka mesafesi ayni (2-3.2)", ring);
        Check("duvar dibinde ve kosede de istenen sayi dogar", full && any);
        Check("ayni cagridaki noktalar ust uste binmez", spaced);

        // Yer yok: hamle secilmez, dogan yok (kapasite yalniz doganlari sayar).
        Check("yer yoksa hamle uygun degil", !SummonPlacement.AnyOpen(s => false));
        Check("yer yoksa hic nokta uretilmez", SummonPlacement.Plan(3, body, roll, s => false).Count == 0);

        // Tek dar acikliga yalniz sigan kadar dogar; on kontrol gectiyse ilk cagri her atista yer bulur.
        Func<SummonPlacement.Spot, bool> pocket = s => s.x > 1.9f && s.x < 2.1f && Math.Abs(s.y) < 0.1f;
        bool one = SummonPlacement.AnyOpen(pocket);
        for (int t = 0; t < 500; t++) one &= SummonPlacement.Plan(3, body, roll, pocket).Count == 1;
        Check("dar yerde yalniz sigan dogar, on kontrolle tutarli", one);

        // Acik alanda ilk rastgele nokta aynen kullanilir (eski dagilim korunur).
        float[] fixedRolls = { 0.25f, 0.5f };
        int k = 0;
        List<SummonPlacement.Spot> free = SummonPlacement.Plan(1, body, () => fixedRolls[k++], s => true);
        Check("acik alanda eski formul ayni", free.Count == 1 && Math.Abs(free[0].x) < 0.001f && Math.Abs(free[0].y - 2.6f) < 0.001f);
        Check("atis 1 olsa da sinir asilmaz", SummonPlacement.Plan(1, body, () => 1f, pocket).Count == 1);
    }

    private static void PaAllySight()
    {
        Func<string, bool> all = id => true;
        List<AttackDefinition> melee = EnemyMoveLibrary.Melee();
        BrainContext c = R4Ctx(1.5f);
        c.lineOfSight = false;
        // V3 P6: saldiri olmayan durus (blok, geri adim) gorus istemez; duvar arkasinda saldiri secilmez.
        AttackDefinition wallPick = UtilityBrain.Choose(melee, c, all, 0.5f);
        Check("duvar: yakin dovus yok", wallPick == null || !wallPick.IsAttack);
        c.sightBlockedOnlyByBodies = true;
        AttackDefinition pick = UtilityBrain.Choose(melee, c, all, 0.5f);
        Check("yalniz yoldas govdesi: yakin dovus var", pick != null && pick.IsAttack);
        c.distance = 50f;
        Check("menzil kurali degismez", UtilityBrain.Choose(melee, c, all, 0.5f) == null);
        c.distance = 1.5f;
        c.budgetAvailable = 0;
        AttackDefinition noBudget = UtilityBrain.Choose(melee, c, all, 0.5f);
        Check("butce kurali degismez", noBudget == null || !noBudget.IsAttack);

        // Butun arsetiplerin butun saldirilari: duvar hepsini, yoldas govdesi yalniz mermiyi keser.
        int near = 0, ranged = 0;
        foreach (EnemyArchetype a in (EnemyArchetype[])Enum.GetValues(typeof(EnemyArchetype)))
        {
            List<AttackDefinition> moves = EnemyMoveLibrary.For(a);
            if (moves == null) continue;
            foreach (AttackDefinition m in moves)
            {
                if (!m.IsAttack) continue;
                BrainContext x = new BrainContext();
                bool shot = EnemyMoveLibrary.IsRangedMotion(m.motionIndex);
                if (shot) ranged++; else near++;
                Check(a + "/" + m.id + ": duvar keser", !UtilityBrain.SightAllows(m, x));
                x.sightBlockedOnlyByBodies = true;
                Check(a + "/" + m.id + ": yoldas yalniz mermiyi keser", UtilityBrain.SightAllows(m, x) == !shot);
                x = new BrainContext { lineOfSight = true };
                Check(a + "/" + m.id + ": acik gorus izin verir", UtilityBrain.SightAllows(m, x));
            }
        }
        Check("iki tur de denendi", near > 5 && ranged >= 3, near + "/" + ranged);
    }

    // Player.prefab (dodgeDuration 0.22, dodgeCooldown 0.65, uzama 0.05, tavan 0.5) ve HeroFormTuning. V3 P7: taban pencere
    // ActionRules.parryWindowSecondsV3 / bloodAcceptWindowSecondsV3 (0.18; eski prefab 0.15 ve form 0.35 okunmaz).
    private static DefenseProfile PaParry() { return DefenseProfile.Parry(new ActionRules(), 0.22f, 0.65f, 0.18f, 0.05f, 0.5f); }
    private static DefenseProfile PaHuman() { return DefenseProfile.Parry(new ActionRules(), 0.22f * 0.8f, 0.65f, 0.18f * 1.2f, 0.05f, 0.5f * 1.2f); }
    private static DefenseProfile PaDemon() { return DefenseProfile.BloodAccept(new ActionRules(), 0.22f, 0.65f, 0.18f, 1f); }
    private static DefenseProfile[] PaProfiles() { return new[] { PaParry(), PaHuman(), PaDemon() }; }

    private static Strike PaS(float t, int owner, int chain, bool parryable = true)
    {
        return new Strike { time = t, ownerId = owner, chainId = chain, parryable = parryable };
    }

    /// <summary>
    /// Plani gercek cozucude oynatir (V3: Dash baslangici, hareketli pencere ve basari beklemesi, Parry -> Gard tutma
    /// zinciri, gercek PlayerGuard kapasitesi). Her darbe kendi yonundeki acik pencere, dokunulmazlik, tutulan Gard ya da
    /// kesilen zincirle karsilanmali.
    /// </summary>
    private static string PaReplay(IList<Strike> strikes, IList<DefenseStep> planIn, DefenseProfile p)
    {
        ActionRules r = new ActionRules();
        ActionResolver ar = new ActionResolver(r);
        ActionKind hand = p.handStopsChain ? ActionKind.Parry : ActionKind.BloodAccept;
        List<DefenseStep> plan = new List<DefenseStep>(planIn);
        plan.Sort((a, b) => a.begin.CompareTo(b.begin));
        List<float> dashes = new List<float>();
        List<DefenseStep> windows = new List<DefenseStep>();
        List<float> windowEnds = new List<float>();
        // Gard araliklari: [from, until), yon ve sahip penceresinden.
        List<DefenseStep> guards = new List<DefenseStep>();
        List<float> guardUntil = new List<float>();
        DefenseStep pendingGuard = default(DefenseStep);
        bool hasPending = false;
        for (int i = 0; i < plan.Count; i++)
        {
            DefenseStep d = plan[i];
            if (hasPending)
            {
                hasPending = false;
                if (pendingGuard.guardFrom <= d.begin + 1e-4f)
                {
                    ar.Tick(pendingGuard.guardFrom);
                    ActionDecision g = ar.RequestHoldChain(ActionKind.Guard, pendingGuard.guardFrom, 1f, 0f);
                    if (!g.Accepted) return "Gard reddedildi @" + pendingGuard.guardFrom;
                    ar.Begin(ActionSpec.Hold(ActionKind.Guard, 0f, r.guardReleaseRecovery), g, 0f, pendingGuard.guardFrom);
                    guards.Add(pendingGuard);
                    guardUntil.Add(d.begin);
                }
            }
            ar.Tick(d.begin);
            ActionKind kind = d.dash ? ActionKind.Dash : hand;
            ActionDecision dec = ar.Request(kind, d.begin);
            if (!dec.Accepted) return kind + " reddedildi @" + d.begin;
            if (d.dash)
            {
                ar.Begin(ActionSpec.Make(kind, p.dashStartup, Math.Max(0.02f, p.dashActive - p.dashStartup), r.dashRecovery), dec, p.dashCooldown, d.begin);
                dashes.Add(d.begin);
            }
            else
            {
                bool moving = dec.combinedWith == ActionKind.Dash;
                float win = moving ? p.handWindow * p.MovingWindow : p.handWindow;
                float len = p.handExtension > 0f ? Math.Max(win, Math.Min(win + p.handExtension, Math.Max(win, p.handMaxWindow * (moving ? p.MovingWindow : 1f)))) : win;
                ar.Begin(ActionSpec.Make(kind, p.handStartup, len, p.handRecovery), dec, p.handCooldown, d.begin);
                // Gercek ParrySystem gibi: hareketli basarida tablo beklemesi (x1.5) baglam carpaninin yerine.
                if (moving && p.movingSuccessCooldownMultiplier > 0f)
                    ar.SetOutcomeCooldown(kind, p.handCooldown * p.movingSuccessCooldownMultiplier, 1f, true);
                if (Math.Abs(ar.Hand.ActiveStart - d.open) > 0.002f) return "pencere " + ar.Hand.ActiveStart + " beklenen " + d.open;
                windows.Add(d);
                windowEnds.Add(ar.Hand.ActiveStart + win);
                if (d.guard)
                {
                    if (Math.Abs(d.guardFrom - (ar.Hand.ActiveStart + len)) > 0.002f) return "gard ani " + d.guardFrom;
                    pendingGuard = d;
                    hasPending = true;
                }
            }
        }
        if (hasPending)
        {
            ar.Tick(pendingGuard.guardFrom);
            ActionDecision g = ar.RequestHoldChain(ActionKind.Guard, pendingGuard.guardFrom, 1f, 0f);
            if (!g.Accepted) return "Gard reddedildi @" + pendingGuard.guardFrom;
            guards.Add(pendingGuard);
            guardUntil.Add(float.PositiveInfinity);
        }

        PlayerGuard meter = new PlayerGuard(r);
        int nextGuardEvent = 0; // cift: baslangic, tek: bitis
        HashSet<int> cut = new HashSet<int>();
        foreach (Strike k in strikes)
        {
            // Bu darbeye kadarki Gard tutma olaylari sirayla (gercek dolum / tuketim).
            while (nextGuardEvent < guards.Count * 2)
            {
                int gi = nextGuardEvent / 2;
                float at = nextGuardEvent % 2 == 0 ? guards[gi].guardFrom : guardUntil[gi];
                if (at > k.time + 1e-4f) break;
                if (nextGuardEvent % 2 == 0) meter.BeginHold(at); else meter.EndHold(at);
                nextGuardEvent++;
            }
            if (cut.Contains(k.chainId)) continue;
            bool handFits = p.handAnswersUnparryable ? !k.notBloodAcceptable : k.parryable;
            bool ok = false;
            if (handFits)
                for (int w = 0; w < windows.Count && !ok; w++)
                    if (k.time >= windows[w].open - 1e-4f && k.time <= windowEnds[w] + 1e-4f && PaSameSide(k, windows[w].owner, windows[w].hasAim, windows[w].aim, p))
                    {
                        ok = true;
                        if (p.handStopsChain && !k.survivesParry) cut.Add(k.chainId);
                    }
            if (!ok && !k.notDodgeable) foreach (float s in dashes) ok |= k.time >= s + p.dashStartup - 1e-4f && k.time <= s + p.dashStartup + p.dashCover + 1e-4f;
            if (!ok && k.sidestep) ok = true;
            if (!ok && !k.notGuardable)
                for (int g = 0; g < guards.Count && !ok; g++)
                    if (k.time >= guards[g].guardFrom - 1e-4f && k.time < guardUntil[g] && PaSameSide(k, guards[g].owner, guards[g].hasAim, guards[g].aim, p))
                    {
                        GuardHitResult hit = meter.Absorb(k.heavy ? ThreatForce.Heavy : ThreatForce.Normal, k.time, p.guardCostMultiplier);
                        if (hit.broken) return "gard kirildi @" + k.time;
                        ok = true;
                    }
            if (!ok) return "darbe karsilanmadi @" + k.time;
        }
        return null;
    }

    private static bool PaSameSide(Strike k, int owner, bool hasAim, float aim, DefenseProfile p)
    {
        if (k.hasAngle && hasAim && p.handHalfAngle > 0f)
        {
            float d = Math.Abs(((k.angle - aim) % 360f + 540f) % 360f - 180f);
            return d <= p.handHalfAngle + 1e-3f;
        }
        return k.ownerId == owner;
    }

    private static void PaSolverSound()
    {
        DefenseSolver solver = new DefenseSolver();
        DefenseProfile[] profiles = PaProfiles();
        System.Random rng = new System.Random(20261129);
        int solved = 0, unsolved = 0;
        string bad = null;
        for (int n = 0; n < 6000 && bad == null; n++)
        {
            List<Strike> l = new List<Strike>();
            int count = 1 + rng.Next(6);
            float t = 1f;
            for (int i = 0; i < count; i++)
            {
                t += 0.02f + (float)rng.NextDouble() * 1.1f;
                int owner = 1 + rng.Next(3);
                Strike s = PaS(t, owner, owner * 10 + rng.Next(2), rng.NextDouble() < 0.7);
                // V3: yarisi yonlu (sahip basina yaklasik bir yon), agir darbe gardi cok tuketir, kimi zincir Parry'ye dayanir.
                if (rng.NextDouble() < 0.5) { s.hasAngle = true; s.angle = owner * 100f + (float)rng.NextDouble() * 40f; }
                s.heavy = !s.parryable || rng.NextDouble() < 0.2;
                s.survivesParry = rng.NextDouble() < 0.25;
                l.Add(s);
            }
            DefenseProfile p = profiles[n % 3];
            if (!solver.Solve(l, p)) { unsolved++; continue; }
            solved++;
            string e = PaReplay(l, solver.Plan, p);
            if (e != null) bad = "ornek " + n + ": " + e;
        }
        Check("bulunan her plan gercek cozucude yasal (" + solved + " cozulen, " + unsolved + " cozumsuz)",
            bad == null && solved > 1000 && unsolved > 1000, bad);

        // Kullanici sorusu: Parry hangi baglamlarda baslar? Normal baglam hic olusmaz; sureler belgedeki carpanlardir.
        ActionRules r = new ActionRules();
        ActionResolver fresh = new ActionResolver(r);
        Eq("hazir bekleyiste Parry Odaklanmis", ActionContext.Focused, fresh.Evaluate(ActionKind.Parry, 10f).context);
        fresh.BreakFocus(10f);
        Eq("odak bozulunca Parry Gecisli (Normal degil)", ActionContext.Transition, fresh.Evaluate(ActionKind.Parry, 10.1f).context);
        // V3 (P2, tasarim 4.1): Parry beklemesi baglama degil SONUCA baglidir; 0.96/1.44/1.92 kalkti. Hareketli (Dash icinde)
        // Parry'nin bedeli basari beklemesinin x1.5'i ve x0.85 penceredir.
        NearEq("V3 bosa Parry beklemesi", 0.75f, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Whiff, false, false));
        NearEq("V3 yanlis yon Parry beklemesi", 0.60f, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.WrongDirection, false, false));
        NearEq("V3 normal Parry beklemesi", 0.18f, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Normal, false, false));
        NearEq("V3 Perfect Parry beklemesi", 0.04f, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Perfect, false, false));
        NearEq("V3 hareketli normal Parry beklemesi", 0.27f, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Normal, false, true));
        NearEq("V3 hareketli bosa Parry carpansiz", 0.75f, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Whiff, false, true));
    }

    private static List<StrikeStep> PaSteps(List<AttackDefinition> moves, params string[] ids)
    {
        List<StrikeStep> l = new List<StrikeStep>();
        foreach (string id in ids)
        {
            AttackDefinition m = moves.Find(x => x.id == id);
            l.Add(new StrikeStep { move = m, windup = AttackDefinition.FairWindupSeconds(m, 0.22f, 0.35f) });
        }
        return l;
    }

    private static List<Strike> PaProject(List<StrikeStep> steps, float now, int owner, int chain)
    {
        List<Strike> l = new List<Strike>();
        StrikeSchedule.Project(steps, now, owner, chain, l);
        return l;
    }

    private static List<StrikeStep> PaBossChain(float windup, int count)
    {
        EnemyMoveLibrary.BossTuning tune = new EnemyMoveLibrary.BossTuning { meleeWindup = 0.8f, meleeRange = 2f, moveSpeed = 5f, dashSpeed = 20f, comboCount = 3 };
        List<AttackDefinition> moves = EnemyMoveLibrary.BossMoves(new[] { new EnemyMoveLibrary.BossMoveSpec
            { type = BossMoveType.ChainStrike, weight = 1f, maxRange = 4f, windup = windup, count = count, heavy = true, damageMultiplier = 1f } }, tune, false);
        List<string> ids = new List<string> { "chain" };
        ids.AddRange(EnemyMoveLibrary.BossSequence(BossMoveType.ChainStrike, count, true, 3, ""));
        return PaSteps(moves, ids.ToArray());
    }

    private static void PaProblemIsReal()
    {
        DefenseSolver solver = new DefenseSolver();
        List<AttackDefinition> duelist = EnemyMoveLibrary.Duelist();

        // 0.6 sn kurali BASLANGICLARI ayirir: darbeler 0.5 sn arayla iner, Dash dongusu 0.93 sn.
        List<Strike> heavy = new List<Strike> { PaS(0.75f, 1, 1, false), PaS(0.6f + 0.65f, 2, 2, false) };
        Check("iki agir darbe (0.6 sn arayla baslayan) Parry'li formda savunulamiyor", !solver.Solve(heavy, PaParry()) && !solver.Solve(heavy, PaHuman()));
        Check("Kanli Kabul agir darbeye de cevap", solver.Solve(heavy, PaDemon()));

        int bad = 0;
        System.Random rng = new System.Random(7);
        for (int n = 0; n < 1000; n++)
        {
            List<Strike> l = new List<Strike>();
            for (int o = 1; o <= 2; o++)
                l.AddRange(PaProject(PaSteps(duelist, "double", "double2"), 1f + (float)rng.NextDouble(), o, o));
            l.Sort((x, y) => x.time.CompareTo(y.time));
            if (!solver.Solve(l, PaParry())) bad++;
        }
        Check("butceye uyan iki cift darbe bazen savunulamiyor (" + bad + "/1000)", bad > 0);

        Check("Heroine zinciri (0.24 sn, 6 vurus) Parry ile tek basina savunulur", solver.Solve(PaProject(PaBossChain(0.24f, 6), 1f, 1, 1), PaParry()));
        // V3 P7: Kanli Kabul'un kisa basari beklemesi ve Kanli Durus ile Iblis de ayni zinciri savunur (V2'de savunamiyordu).
        Check("V3: ayni zincir Iblis'te de (Kanli Kabul + Kanli Durus) savunulur", solver.Solve(PaProject(PaBossChain(0.24f, 6), 1f, 1, 1), PaDemon()));
        // V3 yonlu savunma: ayni anda karsi yonlerden gelen iki zincir tek pencereyle karsilanamaz; ayni yonden gelince karsilanir.
        List<Strike> twoSides = new List<Strike>();
        List<Strike> tmp = new List<Strike>();
        StrikeSchedule.Project(PaSteps(duelist, "double", "double2"), 1f, 1, 1, tmp, 0f); twoSides.AddRange(tmp);
        StrikeSchedule.Project(PaSteps(duelist, "double", "double2"), 1.03f, 2, 2, tmp, 180f); twoSides.AddRange(tmp);
        twoSides.Sort((x, y) => x.time.CompareTo(y.time));
        Check("V3: karsi yonlerden 0.03 sn arayla iki cift darbe Insan Parry'siyle savunulamaz", !solver.Solve(twoSides, PaParry()));
        List<Strike> oneSide = new List<Strike>();
        StrikeSchedule.Project(PaSteps(duelist, "double", "double2"), 1f, 1, 1, tmp, 0f); oneSide.AddRange(tmp);
        StrikeSchedule.Project(PaSteps(duelist, "double", "double2"), 1.03f, 2, 2, tmp, 20f); oneSide.AddRange(tmp);
        oneSide.Sort((x, y) => x.time.CompareTo(y.time));
        Check("V3: ayni yonden (20 derece) gelen ayni iki cift darbe tek pencere + Gard ile savunulur", solver.Solve(oneSide, PaParry()));
    }

    // ───────────────────────── benzetim ─────────────────────────

    private sealed class PaEnemy
    {
        public int id, cost, step, chain, attacks;
        public List<StrikeStep> steps;
        public float next, rest, wantSince, longestWait, longestPause;
        public bool boss;
    }

    private sealed class PaPending { public Strike k; public bool decided, hand; public PaEnemy e; }

    private sealed class PaRun { public int stuck, rebuild, strikes, attacks, minAttacks; public float wait, pause; }

    /// <summary>
    /// Kare kare benzetim: dusmanlar butce (ve istenirse cizelge) ile saldirir; oyuncu hata yapmaz ama GERI DONEMEZ. Her
    /// darbenin cevabini AnswerLead kala, yalniz o an bilinen darbelerle savunulabilir kalan secenekler arasindan rastgele
    /// secer. Parry zinciri keser (boss 0.5 sn, digerleri 0.45 sn kendine gelir). stuck: savunulabilir secenegi kalmayan
    /// darbe sayisi.
    /// </summary>
    private static PaRun PaPlay(List<PaEnemy> es, DefenseProfile p, bool gate, float seconds, int seed)
    {
        System.Random rng = new System.Random(seed);
        ThreatBudget budget = new ThreatBudget { Capacity = 4, MaxAttackers = 3 };
        StrikeSchedule sched = new StrikeSchedule();
        DefenseSolver solver = new DefenseSolver();
        List<PaPending> known = new List<PaPending>();
        List<StrikeStep> ask = new List<StrikeStep>();
        PaRun run = new PaRun();
        int chain = 1;
        foreach (PaEnemy e in es) { e.next = (float)rng.NextDouble(); e.wantSince = e.next; }

        for (float now = 0f; now < seconds; now += 1f / 60f)
        {
            // 1) inen darbeler: Parry zinciri keser
            for (int i = 0; i < known.Count; i++)
            {
                PaPending d = known[i];
                if (d.k.time > now || d.e == null) continue;
                PaEnemy e = d.e;
                d.e = null;
                run.strikes++;
                // V3: Parry yalniz zincir Parry'ye dayanmiyorsa keser (chainSurvivesParry); Gard zinciri hic kesmez.
                if (!d.hand || !p.handStopsChain || d.k.survivesParry) continue;
                if (gate) sched.Cancel(e.id, now);
                budget.Release(e.id);
                known.RemoveAll(x => x.k.ownerId == e.id && x.k.time > now);
                e.step = 0;
                e.next = now + (e.boss ? 0.5f : 0.45f);
                e.wantSince = e.next;
            }
            known.RemoveAll(x => x.k.time < now - PaMemory(p));

            // 2) dusman kararlari
            foreach (PaEnemy e in es)
            {
                if (now < e.next) continue;
                float wanted = e.next;
                e.next = now + 0.12f;
                bool follow = e.step > 0;
                // V3 (inceleme P7-9 #8): plandan kayan adim kaymis plani bozuyorsa yeniden sorulur (EnemyBrain.TryReserveFor gibi).
                bool planned = gate && follow && sched.HasProjection(e.id, now);
                if (planned && !sched.CanConfirm(e.id, now + e.steps[e.step].windup + e.steps[e.step].move.LeadSeconds, now, p))
                {
                    sched.Cancel(e.id, now, false); // kaymis plan duser; kalan adimlar yeniden sorulur
                    planned = false;
                }
                ask.Clear();
                if (follow) for (int s2 = e.step; s2 < e.steps.Count; s2++) ask.Add(e.steps[s2]); else ask.AddRange(e.steps);
                StrikeStep st = e.steps[e.step];
                if (gate && !planned && !sched.CanAdmit(e.id, ask, now, p, follow)) continue;
                if (!budget.TryReserve(e.id, e.cost, st.windup + st.move.active + 0.35f, now, e.boss)) continue;
                if (gate) { if (planned) sched.Confirm(e.id, now + st.windup, now); else sched.Admit(e.id, ask, now, p); }
                if (!follow) { e.longestWait = Math.Max(e.longestWait, now - e.wantSince); e.attacks++; e.chain = chain++; }
                else e.longestPause = Math.Max(e.longestPause, now - e.wantSince);
                Strike k = PaS(now + st.windup, e.id, e.chain, st.move.parryable);
                // V3: darbe hamlenin savunma bayraklarini tasir (StrikeSchedule.Project ile ayni).
                k.survivesParry = st.move.chainSurvivesParry; k.heavy = st.move.IsHeavy;
                k.notGuardable = !st.move.Guardable(false); k.notBloodAcceptable = !st.move.BloodAcceptable(false); k.notDodgeable = !st.move.dodgeable;
                known.Add(new PaPending { k = k, e = e });
                e.next = now + st.windup + st.move.active + st.move.recovery;
                e.step++;
                if (e.step >= e.steps.Count) { e.step = 0; e.next += e.rest * (0.8f + 0.4f * (float)rng.NextDouble()); }
                e.wantSince = e.next;
            }

            // 3) oyuncu: cevabi simdi vermesi gereken darbeler
            known.Sort((x, y) => x.k.time.CompareTo(y.k.time));
            for (int i = 0; i < known.Count; i++)
            {
                PaPending d = known[i];
                if (d.decided || d.k.time > now + p.AnswerLead) continue;
                d.decided = true;
                bool handFits = p.handAnswersUnparryable ? !d.k.notBloodAcceptable : d.k.parryable;
                bool handOk = handFits && PaStillSafe(known, i, 0, solver, sched, gate, now, p);
                bool dashOk = !d.k.notDodgeable && PaStillSafe(known, i, 1, solver, sched, gate, now, p);
                // V3: basarili pencereden sonra tutulan Gard da secilebilir cevaptir.
                bool guardOk = p.guardCapacity > 0f && !d.k.notGuardable && PaStillSafe(known, i, 2, solver, sched, gate, now, p);
                if (!handOk && !dashOk && !guardOk)
                {
                    // Savunulamadi: sayilir, darbe gecmisten cikar (oyuncu vuruldu) ve oyun surer.
                    run.stuck++;
                    bool histBad = false;
                    // Deneme oyuncusunun bayrakli gecmisi (bu darbe haric) kendi basina yeniden kurulamiyorsa sikisma denemenin
                    // gosterim sinirindandir (Gard / hareketli Parry dizisi bayraklarla birebir tasinamaz); ayrica sayilir.
                    // Cizelgenin kendi bakisi da (butun olasi cevaplarla) savunulabilir olmali: cizelge Fail/Dead diyorsa sikisma
                    // cizelge kaynaklidir ve deneme siniri sayilmaz (inceleme P7-9 #8).
                    {
                        List<Strike> hist = new List<Strike>();
                        for (int h = 0; h < known.Count; h++) if (h != i && known[h].decided && known[h].k.time >= now - PaMemory(p)) hist.Add(known[h].k);
                        hist.Sort((x, y) => x.time.CompareTo(y.time));
                        bool schedOk = !gate || solver.Evaluate(new List<Strike>(sched.Strikes), p, now, 0f, sched.PlayerLocks) == DefenseSolver.Result.Ok;
                        if (schedOk && !solver.Solve(hist, p)) { run.rebuild++; histBad = true; }
                    }
                    if (gate && paDump > 0 && !histBad)
                    {
                        paDump--;
                        Console.WriteLine("  SIKISTI seed=" + seed + " now=" + now.ToString("0.000") + " darbe=" + d.k.time.ToString("0.000") + " sahip=" + d.k.ownerId + " el=" + d.k.parryable);
                        foreach (PaPending q in known) Console.WriteLine("    bilinen t=" + q.k.time.ToString("0.000") + " s=" + q.k.ownerId + " z=" + q.k.chainId + " el=" + q.k.parryable + " karar=" + q.decided + "/" + q.hand + " dash=" + q.k.dashOnly + " gard=" + q.k.guardOnly + " sv=" + q.k.survivesParry + " h=" + q.k.heavy);
                        foreach (Strike q in sched.Strikes) Console.WriteLine("    cizelge t=" + q.time.ToString("0.000") + " s=" + q.ownerId + " z=" + q.chainId + " el=" + q.parryable + " elsart=" + q.handOnly);
                    }
                    d.k.time = now - PaMemory(p) - 1f;
                    d.e = null;
                    continue;
                }
                List<int> opts = new List<int>(3);
                if (handOk) opts.Add(0);
                if (dashOk) opts.Add(1);
                if (guardOk) opts.Add(2);
                int pick = opts[rng.Next(opts.Count)];
                d.hand = pick == 0;
                if (pick == 0) d.k.handOnly = true; else if (pick == 1) d.k.dashOnly = true; else d.k.guardOnly = true;
            }
        }
        run.minAttacks = int.MaxValue;
        foreach (PaEnemy e in es)
        {
            run.attacks += e.attacks;
            run.minAttacks = Math.Min(run.minAttacks, e.attacks);
            run.wait = Math.Max(run.wait, e.longestWait);
            run.pause = Math.Max(run.pause, e.longestPause);
        }
        return run;
    }

    /// <summary>Bu cevap secilirse bilinen butun darbeler (cizelgede planli zincir adimlari dahil) savunulabilir mi?</summary>
    /// <summary>V3: deneme oyuncusunun karar gecmisi (Horizon).</summary>
    private static float PaMemory(DefenseProfile p) { return p.Horizon; }

    private static bool PaStillSafe(List<PaPending> known, int index, int answer, DefenseSolver solver, StrikeSchedule sched, bool gate, float now, DefenseProfile p)
    {
        List<Strike> l = new List<Strike>();
        for (int i = 0; i < known.Count; i++)
        {
            if (known[i].k.time < now - PaMemory(p)) continue;
            Strike k = known[i].k;
            // Gard karari verilen darbe: gard gercekten tutuluyor olmali (yeni karar gecmisten varsayilmaz).
            if (i == index) { k.handOnly = answer == 0; k.dashOnly = answer == 1; k.guardOnly = answer == 2; if (answer == 2) k.fresh = true; }
            l.Add(k);
        }
        if (gate)
        {
            // Planli ama henuz baslamamis adimlar: oyuncu zinciri taniyor. Baslamis olanlar zaten listede.
            foreach (Strike f in sched.Strikes)
            {
                if (f.time <= now) continue;
                PaPending lead = known.Find(x => x.k.ownerId == f.ownerId && Math.Abs(x.k.time - f.time) < 0.02f);
                if (lead != null) continue;
                PaPending same = null;
                foreach (PaPending x in known) if (x.k.ownerId == f.ownerId && (same == null || x.k.time > same.k.time)) same = x;
                Strike k = f;
                if (same != null) k.chainId = same.k.chainId; else k.chainId = -f.ownerId;
                l.Add(k);
            }
        }
        l.Sort((x, y) => x.time.CompareTo(y.time));
        return solver.Solve(l, p);
    }

    private static List<PaEnemy> PaRoom(int kind)
    {
        List<PaEnemy> l = new List<PaEnemy>();
        if (kind == 2)
        {
            l.Add(new PaEnemy { id = 4, cost = 1, rest = 0.9f, boss = true, steps = PaBossChain(0.24f, 6) });
            return l;
        }
        l.Add(new PaEnemy { id = 1, cost = 1, rest = 1.6f, steps = PaSteps(EnemyMoveLibrary.Melee(), "slash", "slash_back") });
        l.Add(new PaEnemy { id = 2, cost = 1, rest = 1.8f, steps = PaSteps(EnemyMoveLibrary.Duelist(), "double", "double2") });
        l.Add(new PaEnemy { id = 3, cost = 2, rest = 2.4f, steps = PaSteps(EnemyMoveLibrary.Warden(), "punish") });
        if (kind == 1) l.Add(new PaEnemy { id = 4, cost = 1, rest = 0.9f, boss = true, steps = PaBossChain(0.24f, 6) });
        else l.Add(new PaEnemy { id = 4, cost = 2, rest = 3.2f, steps = PaSteps(EnemyMoveLibrary.Colossus(), "sweep") });
        return l;
    }

    private const int PaSeeds = 40;
    private static int paDump = 2;

    private static void PaScheduleSimulation()
    {
        string[] names = { "formsuz", "Insan", "Iblis" };
        string[] rooms = { "karisik oda", "boss + destek", "tek boss" };
        DefenseProfile[] ps = PaProfiles();
        for (int f = 0; f < ps.Length; f++)
            for (int kind = 0; kind < 3; kind++)
            {
                int before = 0, after = 0, rebuilt = 0, aFree = 0, aGate = 0, min = int.MaxValue, landed = 0;
                float wait = 0f, pause = 0f;
                for (int seed = 1; seed <= PaSeeds; seed++)
                {
                    PaRun free = PaPlay(PaRoom(kind), ps[f], false, 40f, seed);
                    PaRun gated = PaPlay(PaRoom(kind), ps[f], true, 40f, seed);
                    before += free.stuck; after += gated.stuck; rebuilt += gated.rebuild;
                    aFree += free.attacks; aGate += gated.attacks; landed += gated.strikes;
                    min = Math.Min(min, gated.minAttacks);
                    wait = Math.Max(wait, gated.wait); pause = Math.Max(pause, gated.pause);
                }
                string label = names[f] + ", " + rooms[kind];
                // Cekirdek adalet degismezi (CLAUDE.md, tasarim 6.3): kural acikken hatasiz, perk'siz oyuncu HIC cevapsiz kalmaz.
                // real: cizelge kaynakli sikisma (cizelgenin kendi bakisi da cozumsuz ya da oyuncu gecmisi kurulabiliyor).
                // V3 P7-9 incelemesi: kaymis zincir adimi yeniden sorulur (StrikeSchedule.CanConfirm), sinir sifira dondu.
                int real = after - rebuilt;
                Check(label + ": cizelge kaynakli savunulamayan darbe yok (" + before + " -> " + real + "; saldiri " + aFree + " -> " + aGate
                    + ", inen darbe " + landed + ")", real == 0 && (before == 0 || after * 20 <= before), "kuralla=" + after + " cizelge=" + real);
                // Bilinen deneme siniri (ayri ve acikca kabul edilen; urun kurali degil): geri donemeyen deneme oyuncusunun her
                // karari o anki bir plana uyar ama ardisik kararlarin planlari ayrik arama zamanlarinda birbirini tutmayabilir;
                // cizelge o an savunulabilir derken oyuncunun bayrakli gecmisi cozucude yeniden kurulamiyorsa sayilir.
                Check(label + ": [bilinen deneme siniri] yeniden kurulamayan oyuncu gecmisi " + rebuilt + " (inen darbenin binde 2'si alti)",
                    rebuilt <= Math.Max(1, (int)(landed * 0.002f)), "gecmis=" + rebuilt);
                Check(label + ": her dusman saldirmaya devam eder (en az " + min + ", en uzun bekleme " + wait.ToString("0.0")
                    + " sn, zincir ici duraksama " + pause.ToString("0.0") + " sn)", min >= 2);
                Check(label + ": boss dizisi 3 sn'lik saate takilmaz", pause < 3f, pause.ToString("0.00"));
                if (kind == 1) Check(label + ": kuralsiz sorun gercek", before > 0);
            }
    }

    private static void PaScheduleRules()
    {
        DefenseProfile p = PaParry();
        List<StrikeStep> sweep = PaSteps(EnemyMoveLibrary.Colossus(), "sweep");
        List<StrikeStep> punish = PaSteps(EnemyMoveLibrary.Warden(), "punish");

        StrikeSchedule s = new StrikeSchedule();
        Check("tek dusman bos cizelgede hemen baslar", s.CanAdmit(1, sweep, 0f, p));
        s.Admit(1, sweep, 0f, p);
        Check("ikinci agir, darbesi savunulamayacak anda baslayamaz", !s.CanAdmit(2, punish, 0.6f, p));
        float at = 0.6f;
        while (at < 5f && !s.CanAdmit(2, punish, at, p)) at += 0.02f;
        Check("ertelenen saldiri sonunda baslar (" + at.ToString("0.00") + " sn)", at > 0.6f && at < 2f);

        s.Cancel(1, 0.5f);
        Check("kesilen dusmanin inmemis darbesi duser, oteki baslar", s.Count == 0 && s.CanAdmit(2, punish, 0.6f, p));

        // Gecmis secim: inmis hafif darbeye Dash da Parry de yapilmis olabilir; yalniz Dash ile karsilanan agir beklemeli.
        DefenseSolver solver = new DefenseSolver();
        List<Strike> past = new List<Strike> { PaS(1f, 1, 1), PaS(1.5f, 2, 2, false) };
        Check("bir plan var (Parry, sonra Dash)", solver.Solve(past, p));
        Eq("ama ilk darbeye Dash secmis oyuncu kilitlenir", DefenseSolver.Result.Fail, solver.Evaluate(past, p, 1.1f));

        // Parry ile kesilen zincir ve yeni zincir.
        List<StrikeStep> chain = PaBossChain(0.24f, 6);
        s = new StrikeSchedule();
        s.Admit(9, chain, 0f, p);
        Check("butun zincir bas hamlede planlanir", s.Count == 6, "adet=" + s.Count);
        s.Cancel(9, 0.25f);
        Check("kesilen zincirin inmis darbesi Parry ile karsilandi sayilir", s.Count == 1 && s.Strikes[0].handOnly);
        // V3 P7 (tasarim 6.2 "basarili savunma sonrasi hizli yeniden kullanim"): normal Parry beklemesi 0.18, yeni zincir
        // V2 gibi uzun ertelenmez.
        Check("V3: Parry sonrasi kisa basari beklemesi: yeni zincir hemen savunulabilir", s.CanAdmit(9, chain, 0.75f, p));
        at = 0.75f;
        while (at < 5f && !s.CanAdmit(9, chain, at, p)) at += 0.02f;
        Check("erteleme kisa (" + (at - 0.75f).ToString("0.00") + " sn)", at - 0.75f < 1.3f);

        // Zincir kaymasi.
        s = new StrikeSchedule();
        List<StrikeStep> dbl = PaSteps(EnemyMoveLibrary.Duelist(), "double", "double2");
        s.Admit(3, dbl, 0f, p);
        float second = s.Strikes[1].time;
        s.Confirm(3, second + 0.1f, 0.75f);
        NearEq("zincir adimi gercek darbe anina kayar", second + 0.1f, s.Strikes[1].time);
        NearEq("inmis darbe degismez", 0.4f, s.Strikes[0].time);

        // Sahte hamle darbe yazmaz; mermi yazmaz.
        List<StrikeStep> feint = PaSteps(EnemyMoveLibrary.Duelist(), "feint", "feint_cut");
        List<Strike> fs = PaProject(feint, 0f, 1, 1);
        Check("sahte hamle darbe uretmez, devami uretir", fs.Count == 1);
        // V3 P6: sahte hamle devaminin hazirligi 0.32 (adil, okunur; taslak bolum 1).
        NearEq("devamin darbesi iptal anindan olculur", 0.6f * 0.3f + 0.32f, fs[0].time);
        Eq("mermi cizelgeye girmez", 0, PaProject(PaSteps(EnemyMoveLibrary.Caster(), "bolt"), 0f, 1, 1).Count);

        // Tek basina savunulamayan dizinin yalniz basi yazilir; kalan adimlar sonra sorulur. V3: Iblis artik boss zincirini
        // savunur (tum adimlar yazilir); savusturulamaz, kabul edilemez alan dizisi Insan'da yalniz Dash ister: bas yazilir.
        s = new StrikeSchedule();
        s.Admit(9, chain, 0f, PaDemon());
        Check("V3: Iblis boss zincirini butunuyle planlar (" + s.Count + "/6)", s.Count == 6);
        List<StrikeStep> slams = new List<StrikeStep>();
        for (int q = 0; q < 3; q++)
        {
            AttackDefinition a = new AttackDefinition { id = "slam" + q, weight = ThreatWeight.Area, parryable = false, windup = 0.3f, active = 0.1f, recovery = 0.05f };
            slams.Add(new StrikeStep { move = a, windup = 0.3f });
        }
        s = new StrikeSchedule();
        s.Admit(8, slams, 0f, p);
        Eq("V3: yalniz Dash'le savunulan alan dizisinin savunulabilen basi planlanir", 1, s.Count);
    }

    private static void PaDirector()
    {
        DirectorBudgetRules r = new DirectorBudgetRules();
        foreach (DensityEncounter e in (DensityEncounter[])Enum.GetValues(typeof(DensityEncounter)))
            for (int crowd = 0; crowd < 2; crowd++)
                for (int cut = 0; cut <= 3; cut++)
                {
                    int max = SovereignRamp.ApplyReduction(r.MaxAttackers(e, crowd == 1), cut);
                    ThreatBudget solo = new ThreatBudget { Capacity = r.Capacity(e, 1, crowd == 1), MaxAttackers = max, BaseMaxAttackers = r.MaxAttackers(e, crowd == 1) };
                    if (max < 1 || !solo.TryReserve(1, 3, 1f, 0f)) { Check("tek dusman saldirabilir", false, e + " cut=" + cut); return; }
                }
        Check("her karsilasma ve azaltmada tek dusman (alan saldirisi dahil) saldirabilir", true);

        // Uc uzak saldirgan sirayla hep bir kira tutar; Tahakkum siniri 1'e indirmisken yakin dovuscu sonsuza dek beklerdi.
        int withPerk = PaMeleeGrants(1, 2, true), oldRule = PaMeleeGrants(1, 0, true);
        Check("muaf saldirganlar yakin dovuscuyu kalici susturamaz (eski kural " + oldRule + ", yeni " + withPerk + ")", oldRule == 0 && withPerk > 0);
        Check("azaltma etkisini korur: perk'siz sinirdan az", withPerk < PaMeleeGrants(2, 2, true));

        // Butcedeki baska saldirgan varken azaltma aynen surer.
        ThreatBudget b = new ThreatBudget { Capacity = 4, MaxAttackers = 1, BaseMaxAttackers = 2 };
        bool second = false;
        b.TryReserve(1, 1, 99f, 0f);
        for (float t = 0f; t < 6f; t += 0.1f) { second |= b.TryReserve(2, 1, 1f, t); if (second) break; }
        Check("baska bir butceli saldirgan varken azaltma surer", !second);

        // Zincir devami (Deadeye yanki atisi): muaf dusman kira tutarken butceye takilmaz.
        b = new ThreatBudget { Capacity = 3, MaxAttackers = 2 };
        b.TryReserve(1, 1, 5f, 0f, true);
        b.TryReserve(2, 2, 5f, 0f, true);
        b.TryReserve(3, 1, 5f, 0f, true);
        Check("kapasite doluyken uzatma reddedilir", !b.TryExtend(1, 1, 1f, 1f));
        Check("muafiyet tasinmazsa devam reddedilir (eski hata)", !b.TryReserve(1, 1, 1f, 1f, false));
        Check("muafiyetle devam kabul edilir", b.TryReserve(1, 1, 1f, 1f, true));
        Check("boss muaf ama tuketir: saldirirken destekci beklemede", !new Func<bool>(() =>
        {
            ThreatBudget x = new ThreatBudget { Capacity = 4, MaxAttackers = 3 };
            x.TryReserve(1, 3, 2f, 0f, true);
            return x.TryReserve(2, 2, 1f, 1f);
        })());
    }

    private static int PaMeleeGrants(int max, int baseMax, bool ranged)
    {
        ThreatBudget b = new ThreatBudget { Capacity = 4, MaxAttackers = max, BaseMaxAttackers = baseMax };
        int grants = 0;
        float busy = 0f;
        for (float t = 0f; t < 20f; t += 0.05f)
        {
            if (ranged)
                for (int k = 0; k < 3; k++)
                    if ((int)((t + k * 0.6f) / 1.8f) != (int)((t - 0.05f + k * 0.6f) / 1.8f) || t == 0f && k == 0)
                        b.TryReserve(100 + k, 1, 0.75f, t, true);
            if (t < busy) continue;
            if (b.TryReserve(1, 1, 0.9f, t)) { grants++; busy = t + 2.2f; }
        }
        return grants;
    }

    private static void PaExclusiveSpecs()
    {
        Eq("iki uzmanlasma ayni agacta", SkillTreeIds.TreeOfSpec(SkillTreeIds.DashHayalet), SkillTreeIds.TreeOfSpec(SkillTreeIds.DashYarik));
        Eq("D13 Hafif Suret Yan perk (uzmanlasmaya bagli degil)", PerkKind.Yan, PerkCatalog.Get("D13").kind);

        SkillTreeRules r = new SkillTreeRules { behaviourCheck = PerkRegistry.Has };
        SkillTreeSaveState s = SkState();
        foreach (string id in new[] { "D01", "D02", "D03", "D06", "D07", "D08", "D09", "D10" })
            Eq("Hayalet: " + id, UnlockReason.Ok, r.Unlock(s, id, SkillFormKind.None, true));
        bool locked = true;
        foreach (string id in new[] { "D22", "D23", "D24", "D25", "D26" })
            locked &= r.CanUnlock(s, id, SkillFormKind.None, true) == UnlockReason.SpecLocked;
        Check("Hayalet aktifken Yarik'in bes perk'i de kilitli", locked);
        Check("uzmanlasma perk'i varken gecis reddedilir", !r.SetActiveSpec(s, SkillTreeIds.Dash, SkillTreeIds.DashYarik, SkillFormKind.None, true));

        r.Respec(s, SkillTreeIds.Dash, SkillFormKind.None, true);
        Eq("respec sonrasi etkin perk yok", 0, PerkRegistry.FilterActivatable(r.ActivePerks(s, SkillFormKind.None), SkillFormKind.None).Count);
        foreach (string id in new[] { "D01", "D02", "D03", "D22", "D23", "D24", "D25", "D26" }) r.Unlock(s, id, SkillFormKind.None, true);
        List<string> active = PerkRegistry.FilterActivatable(r.ActivePerks(s, SkillFormKind.None), SkillFormKind.None);
        Check("respec + Yarik: yalniz Yarik etkin", HiddenSynergyCatalog.SpecActive(SkillTreeIds.DashYarik, active)
            && !HiddenSynergyCatalog.SpecActive(SkillTreeIds.DashHayalet, active));

        // Elle bozulmus kayit: iki uzmanlasmanin perk'leri birlikte.
        SkillTreeSaveState broken = SkState();
        SkillPerkBook book = broken.Book(SkillTreeIds.Dash);
        book.unlockedPerkIds.AddRange(new[] { "D01", "D02", "D03", "D06", "D07", "D22", "D23", "D24" });
        book.activeSpecId = SkillTreeIds.DashYarik;
        broken.Ensure();
        active = PerkRegistry.FilterActivatable(r.ActivePerks(broken, SkillFormKind.None), SkillFormKind.None);
        Check("yukleme Suret perk'lerini dusurur, Yarik kalir", !active.Contains("D06") && !active.Contains("D07") && active.Contains("D24"));
        foreach (HiddenSynergyDef d in HiddenSynergyCatalog.All)
            if (!HiddenSynergyCatalog.IsValidPair(d)) Check("sinerji farkli agaclardan", false, d.id);
    }

    private static void PaXp()
    {
        int sum = 0;
        bool same = true;
        for (int n = 1; n <= 25; n++)
        {
            sum += 60 + 30 * n + 5 * n * n;
            same &= SkillXpCurve.XpForLevel(n) == sum;
        }
        Check("25 esigin hepsi 60 + 30n + 5n^2 toplami", same);
        int[] levels = { 5, 10, 15, 20, 25 };
        int[] totals = { 1025, 4175, 10700, 21850, 38875 }; // Docs/design/combat-overhaul-dalgasi.md ve SkillXpCurve yorumu
        for (int i = 0; i < levels.Length; i++) Eq("belgedeki toplam, seviye " + levels[i], totals[i], SkillXpCurve.XpForLevel(levels[i]));

        SkillTreeSaveState s = new SkillTreeSaveState();
        s.Ensure();
        s.trees[0].xp = 4175; s.trees[0].level = 3;        // XP seviyenin onunde
        s.trees[1].xp = 10; s.trees[1].level = 15;         // seviye XP'nin onunde (egri degisti)
        s.trees[2].xp = 999999; s.trees[2].level = 99;     // sinir disi
        s.trees[3].xp = -5; s.trees[3].level = -2;
        s.formPool.xp = 1030; s.formPool.level = 5;        // zaten tutarli
        s.Ensure();
        Check("XP ondeyse seviye yukselir", s.trees[0].level == 10 && s.trees[0].xp == 4175);
        Check("seviye ondeyse korunur, XP tabana gelir", s.trees[1].level == 15 && s.trees[1].xp == 10700);
        Check("azami seviye ve XP sinirlanir", s.trees[2].level == 25 && s.trees[2].xp == SkillXpCurve.MaxXp);
        Check("negatif deger sifirlanir", s.trees[3].level == 0 && s.trees[3].xp == 0);
        Check("tutarli kayit degismez", s.formPool.level == 5 && s.formPool.xp == 1030);
        bool stable = true;
        for (int i = 0; i < 4; i++) stable &= s.trees[i].level == SkillXpCurve.LevelForXp(s.trees[i].xp);
        int x1 = s.trees[1].xp;
        s.Ensure();
        Check("uzlastirma kararli (ikinci Ensure degistirmez)", stable && s.trees[1].xp == x1);
    }
}
