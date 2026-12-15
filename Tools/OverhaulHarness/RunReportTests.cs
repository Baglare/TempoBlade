using System;
using System.Collections.Generic;

// Savasin Yankilari (F7) saf metin kontrolleri: RunReportBuilder. Unity tarafi (panel) burada calismaz.
public static partial class Program
{
    static void RunReportGroups()
    {
        Group("F7 Savasin Yankilari metni", RrAll);
        Group("S27 Ikiz Gecis kacinmasi ayri sayilir", RrRelocationDodge);
    }

    // S27: Ikiz Gecis'in yer degistirmesiyle gelen Dodge ayni olgu ve ayni XP'dir; yalniz telemetri ayri sayar.
    private static void RrRelocationDodge()
    {
        SkillTreeSaveState s = new SkillTreeSaveState();
        SkillXpLedger ledger = new SkillXpLedger(s);
        ledger.ResetRun();
        ledger.Handle(new CombatFact { kind = CombatFactKind.Dodge, rootId = 901, enemyId = 3, quality = ThreatQuality.Normal }, SkillFormKind.None, 0);
        int dashXp = new SkillTreeRules().GetXp(s, SkillTreeIds.Dash);
        ledger.Handle(new CombatFact { kind = CombatFactKind.Dodge, rootId = 902, enemyId = 4, quality = ThreatQuality.Normal, relocationDodge = true }, SkillFormKind.None, 0);
        int bothXp = new SkillTreeRules().GetXp(s, SkillTreeIds.Dash);
        ledger.Handle(new CombatFact { kind = CombatFactKind.Dodge, rootId = 902, depth = 1, relocationDodge = true }, SkillFormKind.None, 0);
        SkillRunReport rep = ledger.BuildReport();
        int dodges = 0;
        foreach (FactKindCount c in rep.kindCounts) if (c.kind == CombatFactKind.Dodge) dodges = c.count;
        Eq("Dodge toplami degismez (2 birincil)", 2, dodges);
        Eq("yer degistirme kacinmasi ayri sayilir (ikincil sayilmaz)", 1, rep.relocationDodges);
        Eq("Ikiz Gecis kacinmasi Dash ile ayni XP'yi verir (cift odul yok)", dashXp * 2, bothXp);
        RunReportDoc doc = RunReportBuilder.Build(RrInput(rep));
        string dash = null, twin = null;
        foreach (RunReportSection sec in doc.sections)
            foreach (RunReportRow row in sec.rows)
            {
                if (row.label == "Kaçınma") dash = row.value;
                if (row.label == "İkiz Geçiş ile kaçınma") twin = row.value;
            }
        Eq("raporda Dash kacinmasi", "1", dash);
        Eq("raporda Ikiz Gecis kacinmasi ayri satir", "1", twin);
    }

    private static SkillRunReport RrReport()
    {
        SkillRunReport r = new SkillRunReport();
        for (int i = 0; i < SkillTreeIds.AllTrees.Length; i++) r.trees.Add(new TreeRunStats { treeId = SkillTreeIds.AllTrees[i] });
        return r;
    }

    private static TreeRunStats RrTree(SkillRunReport r, string id)
    {
        for (int i = 0; i < r.trees.Count; i++) if (r.trees[i].treeId == id) return r.trees[i];
        return null;
    }

    private static void RrCount(SkillRunReport r, CombatFactKind k, int n) { r.kindCounts.Add(new FactKindCount { kind = k, count = n }); }

    private static RunReportInput RrInput(SkillRunReport r, string form = null)
    {
        RunReportInput i = new RunReportInput { report = r, outcome = RunOutcome.Death, roomsCleared = 3, gold = 40, lootLines = new List<string> { "Gölge Lifi ×2" }, formTreeId = form };
        i.progress = new Dictionary<string, TreeProgressInput>();
        foreach (string t in SkillTreeIds.AllTrees) i.progress[t] = new TreeProgressInput { level = 4, xp = SkillXpCurve.XpForLevel(4) + 10 };
        return i;
    }

    private static string RrRowValue(RunReportTreeCard c, string label)
    {
        foreach (RunReportRow row in c.rows) if (row.label == label) return row.value;
        return null;
    }

    private static RunReportRow RrRow(RunReportTreeCard c, string label)
    {
        foreach (RunReportRow row in c.rows) if (row.label == label) return row;
        return null;
    }

    private static void RrAll()
    {
        // sonuc basliklari
        Eq("baslik dusus", "Düştün", RunReportBuilder.OutcomeTitle(RunOutcome.Death));
        Eq("baslik zafer", "Zafer", RunReportBuilder.OutcomeTitle(RunOutcome.Victory));
        Eq("baslik terk", "Yarıda bırakıldı", RunReportBuilder.OutcomeTitle(RunOutcome.Abandoned));

        // her odullenen/cezalanan olgu turunun Turkce etiketi var
        SkillXpRules rules = SkillXpRules.CreateDefault();
        HashSet<CombatFactKind> used = new HashSet<CombatFactKind>();
        foreach (SkillXpSource s in rules.sources) used.Add(s.kind);
        foreach (SkillXpPenalty p in rules.penalties) used.Add(p.kind);
        bool allLabeled = true; string missing = "";
        foreach (CombatFactKind k in used)
            if (string.IsNullOrEmpty(RunReportBuilder.LabelFor(k))) { allLabeled = false; missing += k + " "; }
        Check("her XP/ceza turunun etiketi var (" + used.Count + " tur)", allLabeled, missing);
        Eq("TierCrash etiketi", "T3'ten T0'a düşüş", RunReportBuilder.LabelFor(CombatFactKind.TierCrash));
        Eq("PerfectParry etiketi", "Kusursuz Parry", RunReportBuilder.LabelFor(CombatFactKind.PerfectParry));
        bool allEnum = true;
        foreach (CombatFactKind k in Enum.GetValues(typeof(CombatFactKind)))
            if (k != CombatFactKind.None && string.IsNullOrEmpty(RunReportBuilder.LabelFor(k))) allEnum = false;
        Check("enum'daki tum turlerin etiketi var", allEnum);

        // nominal / gercek kayip metni
        SkillRunReport r = RrReport();
        TreeRunStats d = RrTree(r, SkillTreeIds.Dash);
        d.grossPositive = 100; d.nominalPenalty = 12; d.actuallyLost = 5; d.net = 95; d.levelsGained = 1; d.successCount = 9; d.failureCount = 3;
        RunReportDoc doc = RunReportBuilder.Build(RrInput(r));
        RunReportTreeCard dash = doc.trees[0];
        Eq("dash karti ilk", SkillTreeIds.Dash, dash.treeId);
        Eq("brut XP metni", "+100", RrRowValue(dash, "Kazanılan XP"));
        Eq("gercek kayip isaretli", "−5", RrRowValue(dash, "Kaybedilen XP"));
        Check("nominal farkli: koruma notu var", RrRow(dash, "Kaybedilen XP").note != null && RrRow(dash, "Kaybedilen XP").note.Contains("seviye koruması") && RrRow(dash, "Kaybedilen XP").note.Contains("12"));
        Check("kayip kirmizi ton", RrRow(dash, "Kaybedilen XP").tone == RunReportTone.Loss);
        Eq("net XP", "+95", RrRowValue(dash, "Net XP"));
        Eq("seviye oncesi sonrasi", "Seviye 3 → 4", RrRowValue(dash, "Seviye"));
        Eq("yeni puan", "+1", RrRowValue(dash, "Yeni puan"));
        Eq("basari/hata", "9 / 3", RrRowValue(dash, "Başarı / hata"));
        Eq("basari orani", "%75", RrRowValue(dash, "Başarı oranı"));
        Check("XP cubugu seviye ici", dash.barFraction > 0f && dash.barFraction < 1f && !dash.maxLevel);

        d.nominalPenalty = 8; d.actuallyLost = 8;
        dash = RunReportBuilder.Build(RrInput(r)).trees[0];
        Check("nominal = gercek: aciklama notu yok", RrRow(dash, "Kaybedilen XP").note == null);

        d.nominalPenalty = 8; d.actuallyLost = 0;
        dash = RunReportBuilder.Build(RrInput(r)).trees[0];
        Eq("tam korumada kayip 0", "0", RrRowValue(dash, "Kaybedilen XP"));
        Check("tam korumada not nominal cezayi soyler", RrRow(dash, "Kaybedilen XP").note != null && RrRow(dash, "Kaybedilen XP").note.Contains("8"));

        // azami seviye
        RunReportInput mi = RrInput(r);
        mi.progress[SkillTreeIds.Dash] = new TreeProgressInput { level = 25, xp = SkillXpCurve.MaxXp };
        RunReportTreeCard max = RunReportBuilder.Build(mi).trees[0];
        Check("azami seviye isareti", max.maxLevel && max.barFraction >= 1f);
        Check("azami seviye notu", max.notes.Contains("Seviye 25: kalıcı kayıp yok, hatalar yine kaydedilir."));
        Check("diger seviyede azami notu yok", !RunReportBuilder.Build(RrInput(r)).trees[0].maxLevel);

        // form karti yalniz form secilince
        Eq("form yok: 4 kart", 4, RunReportBuilder.Build(RrInput(r)).trees.Count);
        RunReportDoc withForm = RunReportBuilder.Build(RrInput(r, SkillTreeIds.Demon));
        Eq("form var: 5 kart", 5, withForm.trees.Count);
        Eq("form karti iblis", SkillTreeIds.Demon, withForm.trees[4].treeId);

        // hata listesi
        SkillRunReport m = RrReport();
        RrCount(m, CombatFactKind.ParryFailed, 4);
        RrCount(m, CombatFactKind.DodgeFailed, 2);
        RrCount(m, CombatFactKind.ClashLost, 7);
        RrCount(m, CombatFactKind.Dodge, 30);          // notr: basarili eylemler
        RrCount(m, CombatFactKind.AttackWhiffed, 50);  // notr: bosa saldiri
        RrCount(m, CombatFactKind.DamageTaken, 9);     // listelenen hata degil
        RrCount(m, CombatFactKind.TierCrash, 1);
        RunReportSection mis = RunReportBuilder.Build(RrInput(m)).Section("mistakes");
        Eq("hata satirlari 4", 4, mis.rows.Count);
        Eq("en sik hata ilk", "Kaybedilen çarpışma", mis.rows[0].label);
        bool neutral = true;
        foreach (RunReportRow row in mis.rows)
            if (row.label == "Kaçınma" || row.label == "Boşa saldırı" || row.label == "Alınan hasar") neutral = false;
        Check("notr turler hata listesinde yok", neutral);
        Check("her hata satirinda somut oneri", mis.rows.TrueForAll(x => !string.IsNullOrEmpty(x.note)));
        Check("hata tonu kayip", mis.rows.TrueForAll(x => x.tone == RunReportTone.Loss));
        Check("IsListedMistake: Dodge/AttackWhiffed/DamageTaken degil",
            !RunReportBuilder.IsListedMistake(CombatFactKind.Dodge) && !RunReportBuilder.IsListedMistake(CombatFactKind.AttackWhiffed) && !RunReportBuilder.IsListedMistake(CombatFactKind.DamageTaken));
        bool allAdvice = true;
        foreach (CombatFactKind k in new[] { CombatFactKind.ParryFailed, CombatFactKind.DodgeFailed, CombatFactKind.ClashLost, CombatFactKind.BloodAcceptFailed, CombatFactKind.PatternBroken, CombatFactKind.TierDown, CombatFactKind.TierCrash, CombatFactKind.ChainLost })
            if (!RunReportBuilder.IsListedMistake(k) || string.IsNullOrEmpty(RunReportBuilder.AdviceFor(k))) allAdvice = false;
        Check("sekiz hata turunun onerisi var", allAdvice);
        Check("notr turun onerisi yok", RunReportBuilder.AdviceFor(CombatFactKind.Dodge) == string.Empty);

        SkillRunReport clean = RrReport();
        RrCount(clean, CombatFactKind.Dodge, 5);
        RunReportSection cleanMis = RunReportBuilder.Build(RrInput(clean)).Section("mistakes");
        Check("hata yoksa satir yok, olumlu satir var", cleanMis.rows.Count == 0 && cleanMis.lines.Count == 1);

        // kaynaklar
        SkillRunReport src = RrReport();
        src.kindXp.Add(new FactKindXp { kind = CombatFactKind.PerfectParry, gained = 90 });
        src.kindXp.Add(new FactKindXp { kind = CombatFactKind.Dodge, gained = 30 });
        src.kindXp.Add(new FactKindXp { kind = CombatFactKind.ParryFailed, penalty = 20 });
        RrCount(src, CombatFactKind.PerfectParry, 5);
        RunReportSection ss = RunReportBuilder.Build(RrInput(src)).Section("sources");
        Eq("kaynak: yalniz pozitif XP satirlari", 2, ss.rows.Count);
        Eq("kaynak: en yuksek ilk", "Kusursuz Parry", ss.rows[0].label);
        Eq("kaynak: deger", "+90 XP", ss.rows[0].value);

        // ledger entegrasyonu: kindXp gercek defterden dolar
        SkillTreeSaveState ls = SkState(0);
        SkillXpLedger led = new SkillXpLedger(ls);
        led.Handle(new CombatFact { kind = CombatFactKind.PerfectParry, rootId = 1, quality = ThreatQuality.Normal, enemyId = 3 }, SkillFormKind.None, 0);
        led.Handle(new CombatFact { kind = CombatFactKind.ParryFailed, rootId = 2, quality = ThreatQuality.Normal, enemyId = 3 }, SkillFormKind.None, 0);
        SkillRunReport lr = led.BuildReport();
        int pg = 0, fp = 0;
        foreach (FactKindXp x in lr.kindXp) { if (x.kind == CombatFactKind.PerfectParry) pg = x.gained; if (x.kind == CombatFactKind.ParryFailed) fp = x.penalty; }
        Eq("defter: PerfectParry kazanci 18", 18, pg);
        Eq("defter: ParryFailed nominal ceza 5", 5, fp);

        // temel istatistikler
        SkillRunReport st = RrReport();
        RrCount(st, CombatFactKind.ClashWon, 2); RrCount(st, CombatFactKind.ClashOverwhelm, 1);
        RrCount(st, CombatFactKind.ClashEven, 4); RrCount(st, CombatFactKind.ClashLost, 3);
        RrCount(st, CombatFactKind.PatternCompleted, 2); RrCount(st, CombatFactKind.HardPatternCompleted, 1);
        RunReportSection stats = RunReportBuilder.Build(RrInput(st)).Section("stats");
        string clash = null, vurgu = null;
        foreach (RunReportRow row in stats.rows) { if (row.label.StartsWith("Çarpışma")) clash = row.value; if (row.label.StartsWith("Vurgu")) vurgu = row.value; }
        Eq("carpisma kazanilan/berabere/kaybedilen", "3 / 4 / 3", clash);
        Eq("vurgu toplam", "3", vurgu);

        // savas tarzi
        Check("az ornek: tarz bolumu yok", RunReportBuilder.BuildStyle(new StyleInput { samples = 3, parrier = 0.9f }) == null);
        RunReportSection style = RunReportBuilder.BuildStyle(new StyleInput { samples = 20, parrier = 0.8f, dancer = 0.5f });
        Check("yeterli ornek: tarz var", style != null && style.lines.Count >= 2 && style.lines[0].Contains("Savunmacı") && style.lines[1].Contains("Dansçı"));
        Check("belirsiz tarz tek cumle", RunReportBuilder.BuildStyle(new StyleInput { samples = 20 }).lines.Count == 1);
        Check("analizci yoksa bolum yok", RunReportBuilder.Build(RrInput(r)).Section("style") == null);
        RunReportInput withStyle = RrInput(r); withStyle.hasStyle = true; withStyle.style = new StyleInput { samples = 2, parrier = 1f };
        Check("ornek yetersizse bolum eklenmez", RunReportBuilder.Build(withStyle).Section("style") == null);

        // UI-04: ham alanlar satirlarla ayni kaynaktan; nominal = engellenen + gerceklesen
        TreeRunStats cut = new TreeRunStats { treeId = SkillTreeIds.Parry, grossPositive = 30, nominalPenalty = 25, actuallyLost = 10 };
        RunReportTreeCard raw = RunReportBuilder.BuildTreeCard(cut, true, new TreeProgressInput { level = 3, xp = SkillXpCurve.XpForLevel(3) });
        Check("ham ceza ayrimi", raw.nominalPenalty == 25 && raw.actualLoss == 10 && raw.PreventedLoss == 15 && raw.gained == 30 && raw.net == cut.net);
        RunReportDoc full = RunReportBuilder.Build(RrInput(r));
        int nets = 0;
        foreach (RunReportTreeCard tc in full.trees) nets += tc.net;
        Check("net XP toplam", full.netXp == nets);
        Check("hata listesi satirlarla ayni", full.mistakes.Count == full.Section("mistakes").rows.Count && full.mistakes.Count <= RunReportBuilder.TopMistakes);
        string k1, k2;
        RunReportBuilder.StyleKeys(new StyleInput { samples = 20, parrier = 0.8f, dancer = 0.35f }, out k1, out k2);
        Check("ikincil tarz baskinin yarisindan azsa yok", k1 == "parrier" && k2 == null);
        SkillRunReport rel = RrReport(); RrCount(rel, CombatFactKind.Dodge, 5); rel.relocationDodges = 2;
        string dodge = null, twin = null;
        foreach (RunReportRow row in RunReportBuilder.Build(RrInput(rel)).Section("stats").rows) { if (row.label == "Kaçınma") dodge = row.value; if (row.label.StartsWith("İkiz Geçiş")) twin = row.value; }
        Check("relocation kacinmasi ayri satir", dodge == "3" && twin == "2");

        // bos run
        RunReportDoc empty = RunReportBuilder.Build(RrInput(RrReport()));
        Check("bos run: XP yok satiri", !empty.hasAnyXp && empty.noXpLine.Contains("XP") && empty.noXpLine.Contains("eğitim kukla"));
        Check("bos run: hata ve kaynak satiri bos", empty.Section("mistakes").rows.Count == 0 && empty.Section("sources").rows.Count == 0);
        Check("XP olan run: XP yok satiri bos", RunReportBuilder.Build(RrInput(r)).noXpLine == string.Empty);
        Eq("ust bilgi: oda", "3", empty.headerRows[0].value);
        Eq("ust bilgi: altin", "+40", empty.headerRows[1].value);
        Eq("ganimet satiri", 1, empty.lootLines.Count);
        RunReportDoc nul = RunReportBuilder.Build(null);
        Check("null girdi cokmez", nul != null && nul.trees.Count == 4);
    }
}
