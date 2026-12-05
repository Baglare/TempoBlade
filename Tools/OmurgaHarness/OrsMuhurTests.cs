using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// Hat 3A: Ors Parcasi sayaci (AnvilTally), yanki yardimcisi kurallari (StrikeEchoCadence) ve Mühürlü elit kurallari
// (EliteSealRules) saf; Ors profili ve muhur verisi YAML'dan.
public static partial class Program
{
    private static AnvilTally.Hit H(float t, bool heavy = false, int src = 1) => new AnvilTally.Hit { time = t, heavy = heavy, source = src };

    private static void OrsMuhur()
    {
        const float MinW = 0.3f, MinHeavy = 0.45f;
        var timing = new AnvilTally.Timing();

        // ── sayac ──
        var a = new AnvilTally();
        for (int i = 0; i < 6; i++) Check("isabet " + (i + 1) + " sayilir", a.Note(i * 0.4f, false, 7));
        Check("7. isabet sayilmaz (en cok 6)", !a.Note(2.4f, false, 7) && a.Count == 6 && a.Uncounted == 1);
        Check("1 sn dolmadan kapanmaz", !a.ShouldClose(2.4f + 0.9f));
        Check("1 sn vurus gelmezse kapanir", a.ShouldClose(2.4f + 1f));
        Eq("plan 6 darbe", 6, a.Close(false, MinW, MinHeavy));
        Check("isabetler temizlendi, plan hedefi son vuran", a.Count == 0 && a.PlanTarget == 7 && a.HasPlan);
        Check("plan varken yeni sayac kapanmaz", a.Note(5f, false, 7) && !a.ShouldClose(9f) && !a.ComboEnded(9f, false, MinW, MinHeavy));
        a.ClearPlan();
        Check("plan bitince bekleyen sayac kapanabilir", a.ShouldClose(9f));

        // ── ritim: araliklar korunur, adil taban asilmaz ──
        var plan = new List<AnvilTally.Blow>();
        AnvilTally.BuildPlan(new List<AnvilTally.Hit> { H(0), H(0.6f), H(1.2f) }, false, timing, MinW, MinHeavy, plan);
        Check("ilk darbe hafif ilk uyari", Near(plan[0].windup, timing.firstLight));
        Check("sonraki darbe = aralik - adim kuyrugu (0,6 - 0,24)", Near(plan[1].windup, 0.36f) && Near(plan[2].windup, 0.36f));
        Check("darbe araligi isabet araligina esit (uyari + kuyruk)", Near(plan[1].windup + timing.stepTail, 0.6f));
        AnvilTally.BuildPlan(new List<AnvilTally.Hit> { H(0), H(0.2f), H(0.4f) }, false, timing, MinW, MinHeavy, plan);
        Check("cok hizli ritim adil tabana yavaslar", plan.Skip(1).All(b => Near(b.windup, MinW)));
        var slow = new List<AnvilTally.Blow>();
        AnvilTally.BuildPlan(new List<AnvilTally.Hit> { H(0), H(1.0f), H(2.0f) }, false, timing, MinW, MinHeavy, slow);
        Check("yavas ritim yavas doner (hizlidan uzun)", slow.Sum(b => b.windup) > plan.Sum(b => b.windup) + 0.5f);
        Check("uyari ust siniri", slow.All(b => b.windup <= Math.Max(timing.maxWindup, timing.heavyMinWindup) + 1e-4f));
        AnvilTally.BuildPlan(new List<AnvilTally.Hit> { H(0, true) }, false, timing, MinW, MinHeavy, plan);
        Check("agir tek vurus: tek, yavas, sert darbe", plan.Count == 1 && plan[0].heavy && Near(plan[0].windup, timing.firstHeavy)
            && Near(plan[0].damageMultiplier, timing.heavyDamage) && !plan[0].crimson);
        AnvilTally.BuildPlan(new List<AnvilTally.Hit> { H(0), H(0.45f, true) }, false, timing, MinW, MinHeavy, plan);
        Check("ara agir isabet: agir tabana yavaslar", plan[1].heavy && Near(plan[1].windup, timing.heavyMinWindup));

        // ── faz 2: +1 kizil, en cok 7, hep sonda ──
        AnvilTally.BuildPlan(new List<AnvilTally.Hit> { H(0), H(0.5f), H(1f) }, true, timing, MinW, MinHeavy, plan);
        Check("faz 2: plana bir kizil darbe eklenir, sonda", plan.Count == 4 && plan[3].crimson && plan.Take(3).All(b => !b.crimson));
        Check("faz 2 kizil uyarisi okunur (agir taban ustu)", plan[3].windup >= Math.Max(timing.crimsonWindup, MinHeavy) - 1e-4f);
        var six = Enumerable.Range(0, 6).Select(i => H(i * 0.5f)).ToList();
        AnvilTally.BuildPlan(six, true, timing, MinW, MinHeavy, plan);
        Eq("faz 2 en cok 7 darbe", 7, plan.Count);
        AnvilTally.BuildPlan(six, false, timing, MinW, MinHeavy, plan);
        Check("faz 1'de kizil yok", plan.Count == 6 && plan.All(b => !b.crimson));

        // ── sendeleme ──
        Check("butun Parry'lenebilirler Perfect, kizil inmedi: sendeler", AnvilTally.StaggersAfter(3, 3, false));
        Check("bir darbe Perfect degil: sendelemez", !AnvilTally.StaggersAfter(3, 2, false));
        Check("kizil indi: sendelemez", !AnvilTally.StaggersAfter(3, 3, true));
        Check("Parry'lenebilir darbe yok: sendelemez", !AnvilTally.StaggersAfter(0, 0, false));
        var s = new AnvilTally();
        s.Stagger();
        Check("sendeleme sonrasi ilk iki isabet sayilmaz", !s.Note(0f, false, 1) && !s.Note(0.3f, false, 1) && s.Note(0.6f, false, 1) && s.Count == 1);
        Check("kombo sonu sayaci hemen kapatir", s.ComboEnded(0.7f, false, MinW, MinHeavy) && s.Plan.Count == 1);

        // ── yoldas (3C, veri hazir): hedef son vuranin kaynagi ──
        var c = new AnvilTally();
        c.Note(0f, false, 1); c.Note(0.4f, false, 42); c.Note(0.8f, false, 1); c.Note(1.2f, false, 42);
        c.Close(false, MinW, MinHeavy);
        Check("geri verilen zincirin hedefi son vuran (yoldas)", c.PlanTarget == 42 && c.Plan.Count == 4);

        // ── kalp ritmi (okunurluk) ──
        var beats = new List<float>();
        AnvilTally.BeatPattern(new List<AnvilTally.Hit> { H(1f), H(1.5f), H(1.6f) }, 0.12f, beats);
        Check("kalp isabet ritmini calar (en az 0,12 sn ayrik)", beats.Count == 3 && Near(beats[0], 0f) && Near(beats[1], 0.5f) && Near(beats[2], 0.62f));

        // ── yanki yardimcisi ──
        var cad = new StrikeEchoCadence(3);
        bool[] seq = Enumerable.Range(0, 6).Select(_ => cad.Next()).ToArray();
        Check("her ucuncu saldiri yankilanir", seq.SequenceEqual(new[] { false, false, true, false, false, true }));
        Check("0 = hic yankilanmaz", !new StrikeEchoCadence(0).Next());
        Check("yanki gecikmesi adil tabandan kisa olamaz", Near(StrikeEchoCadence.FairDelay(0.1f, 0.3f), 0.3f) && Near(StrikeEchoCadence.FairDelay(0.5f, 0.3f), 0.5f));
        Check("yanki dilimi: onunde ve erisimde", StrikeEchoCadence.InsideSector(0, 0, 1, 0, 2f, 90f, 1.5f, 0.3f, 0.2f));
        Check("yanki dilimi: arkasinda degil", !StrikeEchoCadence.InsideSector(0, 0, 1, 0, 2f, 90f, -1.5f, 0f, 0.2f));
        Check("yanki dilimi: erisim disinda degil", !StrikeEchoCadence.InsideSector(0, 0, 1, 0, 2f, 90f, 2.6f, 0f, 0.2f));

        // ── Mühürlü elit kurallari ──
        var r = new EliteSealRules();
        Eq("armagan yoksa muhursuz", EliteSealRules.None, r.Pick(EliteSealRules.None, RunRoomKind.Elite, 0, 0.0));
        Eq("elit odasinin ilk eliti hep muhurlu (son armaganin Muhurdar'i)", 2, r.Pick(2, RunRoomKind.Elite, 0, 0.99));
        Check("elit odasinda sonraki elitler %50", r.Pick(1, RunRoomKind.Elite, 1, 0.49) == 1 && r.Pick(1, RunRoomKind.Elite, 1, 0.5) == EliteSealRules.None);
        Check("savas odasinin elitleri %25", r.Pick(3, RunRoomKind.Combat, 0, 0.24) == 3 && r.Pick(3, RunRoomKind.Combat, 0, 0.25) == EliteSealRules.None);
        Check("mini boss ve boss odasinda muhur yok", r.Pick(0, RunRoomKind.MiniBoss, 0, 0.0) == EliteSealRules.None && r.Pick(0, RunRoomKind.Boss, 0, 0.0) == EliteSealRules.None);
        Check("Çatlak Saat: hazirlik 0,2 sn kisalir", Near(EliteSealRules.CutWindup(0.8f, MinW, r.windupCut), 0.6f));
        Check("Çatlak Saat: adil taban altina inmez", Near(EliteSealRules.CutWindup(0.4f, MinW, r.windupCut), MinW));
        Check("Çatlak Saat: tabandaki hazirlik degismez", Near(EliteSealRules.CutWindup(MinW, MinW, r.windupCut), MinW)
            && Near(EliteSealRules.CutWindup(0.25f, MinW, r.windupCut), 0.25f));
        Check("Kızıl Örs ve sarsinti x1,4", Near(r.guardCostScale, 1.4f) && Near(r.shakeScale, 1.4f));
        Check("Yankı Korosu: her 3. saldiri 0,5 sn sonra", r.echoEvery == 3 && Near(r.echoDelay, 0.5f));
        Check("Dipsiz Kuyu: menzilde ve serbestken hafif cekim", Near(r.PullStep(4f, true, 0.02f), r.pullSpeed * 0.02f));
        Check("Dipsiz Kuyu: Dash/sendeleme/kilitte cekmez", Near(r.PullStep(4f, false, 0.02f), 0f));
        Check("Dipsiz Kuyu: dibindeyken ve uzakta cekmez", Near(r.PullStep(1f, true, 0.02f), 0f) && Near(r.PullStep(9f, true, 0.02f), 0f));
        Check("Dipsiz Kuyu: en yakin mesafeyi asmaz", Near(r.PullStep(1.11f, true, 0.5f), 0.01f, 1e-3f));

        // ── TempoPedia ──
        Check("Ors Parcasi boss sayfasi", TempoPediaCatalog.ForEnemy("Enemy_OrsParcasi")?.category == PediaCategory.Bosslar);
        PediaPage sealed_ = TempoPediaCatalog.Get("dusman.muhurlu");
        var ps = new TempoPediaSaveState();
        Check("Muhurlu elit sayfasi ilk muhurlu elitten once kapali", sealed_ != null && !PediaRules.PageOpen(sealed_, ps));
        ps.SetFlag(PediaRules.SealedEliteFlag);
        ps.Add(PediaRules.SealedSeenKey(2));
        Check("muhurlu elit gorulunce sayfa acik", PediaRules.PageOpen(sealed_, ps));
        Check("dort Muhurdar satiri, yalniz gorulen muhur acik", sealed_.lines.Count(l => l.gate == PediaGate.Counter && l.counter.StartsWith("muhurlu:")) == 4
            && sealed_.lines.Where(l => l.gate == PediaGate.Counter && l.counter.StartsWith("muhurlu:")).Count(l => ps.Count(l.counter) >= l.threshold) == 1);

        // ── veri ──
        string p = Path.Combine(Kok(), "Assets", "_Project");
        string cfg = File.ReadAllText(Path.Combine(p, "Resources", "EliteSealConfig.asset"));
        float F(string t, string k) => float.Parse(Regex.Match(t, @"\n    " + k + @": ([0-9.]+)").Groups[1].Value, CultureInfo.InvariantCulture);
        Check("muhur verisi kod varsayilanlariyla ayni", Near(F(cfg, "windupCut"), r.windupCut) && Near(F(cfg, "guardCostScale"), r.guardCostScale)
            && Near(F(cfg, "shakeScale"), r.shakeScale) && Near(F(cfg, "echoDelay"), r.echoDelay) && Near(F(cfg, "eliteRoomChance"), r.eliteRoomChance)
            && Near(F(cfg, "combatRoomChance"), r.combatRoomChance) && (int)F(cfg, "echoEvery") == r.echoEvery);
        string ors = File.ReadAllText(Path.Combine(p, "ScriptableObjects", "Bosses", "Boss_OrsParcasi.asset")).Replace("\r\n", "\n");
        Check("Ors profili: iki fazda da geri verme (AnvilVolley = 13)", Regex.Matches(ors, @"\n  - type: 13\n").Count == 2);
        Check("Ors profili: faz 2 %50 canda, uzak durmaz", ors.Contains("phase2HealthThreshold: 0.5") && ors.Contains("phase2KeepsDistance: 0"));
        string so = File.ReadAllText(Path.Combine(p, "ScriptableObjects", "Enemies", "MiniBoss", "Enemy_OrsParcasi.asset"));
        Check("Ors verisi: mini boss sinifi, yer tutucu degil", so.Contains("combatClass: 2") && !so.Contains("yer tutucu"));
        string meta = File.ReadAllText(Path.Combine(p, "ScriptableObjects", "Enemies", "MiniBoss", "Enemy_OrsParcasi.asset.meta"));
        string room = File.ReadAllText(Path.Combine(p, "ScriptableObjects", "Rooms", "Room_MiniBoss.asset"));
        string g = Regex.Match(meta, "guid: ([0-9a-f]{32})").Groups[1].Value;
        Check("mini boss odasi Ors Parcasi'ni dogurur", g.Length == 32 && room.Contains(g));
        string cat = File.ReadAllText(Path.Combine(p, "AstralSlice", "Data", "CharacterVisualCatalog.asset"));
        Check("Ors kendi govdesinde (katalogda OrsParcasi, yer tutucu govde bagi bos)",
            Regex.IsMatch(cat, @"- id: enemy_anvil?
    hero: 0?
    enemyType: OrsParcasi") && so.Contains("bodyStandIn: {fileID: 0}"));
    }
}
