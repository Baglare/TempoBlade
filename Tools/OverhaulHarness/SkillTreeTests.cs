using System;
using System.Collections.Generic;

// Skill tree saf mantik kontrolleri (katalog, egri, kurallar, XP defteri). Kaydin v2 gecisi Omurga harness'indedir
// (SaveData Unity'ye bagli oldugu icin): Tools/OmurgaHarness/SkillTreeMigrationTests.cs.
public static partial class Program
{
    static partial void RunExtraGroups()
    {
        EnemyBrainGroups();
        EnemyBrain2Groups();
        Group("11 SkillTree katalog", SkCatalog);
        Group("12 SkillTree XP egrisi ve AddXp", SkCurveAndXp);
        Group("13 SkillTree satin alma kurallari", SkUnlockRules);
        Group("14 SkillTree maksimum build ve 486 kombinasyon", SkMaxBuilds);
        Group("15 SkillTree respec, form, duzenleme", SkRespecAndForms);
        Group("16 SkillTree planlama", SkSimulate);
        Group("17 SkillXpLedger", SkLedger);
        PerkRuntimeGroups();
        RunReportGroups();
        SealUiGroups();
        ReviewFixGroups();
        ReviewFix2Groups();
        ReviewFix3Groups();
        ReviewFix4Groups();
        ReviewFix5Groups();
        PrePlayAuditGroups();
        ImpactGroups();
        HudGroups();
        GuardPerkGroups();
        GuardPerk2Groups();
        EdgePerkGroups();
        EdgePerk2Groups();
        Wave2SystemsGroups();
        CombatV3CoreGroups();
        CombatV3DefenseGroups();
        CombatV3MotionGroups();
        CombatV3EnemyDefenseGroups();
        CombatV3ClashGroups();
        CombatV3ArchetypeGroups();
        HazardGroups();
        CombatV3ReviewP456Groups();
        CombatV3DirectorGroups();
        CombatV3BossGroups();
        CombatV3EconomyGroups();
        CombatV3ReviewP789Groups();
        CombatV3PressureLoadGroups();
        WeaponIdentityGroups();
    }

    // ───────────────────────── yardimcilar ─────────────────────────

    private static SkillTreeSaveState SkState(int level = 25)
    {
        SkillTreeSaveState s = new SkillTreeSaveState();
        s.Ensure();
        for (int i = 0; i < s.trees.Count; i++) { s.trees[i].level = level; s.trees[i].xp = SkillXpCurve.XpForLevel(level); }
        s.formPool.level = level; s.formPool.xp = SkillXpCurve.XpForLevel(level);
        return s;
    }

    private static string SkId(string prefix, int n) { return prefix + n.ToString("00"); }

    /// <summary>Agacin tum Temel + tum Yan + secili uzmanlasmanin 4 Buyuk + Ustalik perk'i.</summary>
    private static List<string> SkFullBuild(string tree, string spec)
    {
        List<string> ids = new List<string>();
        foreach (PerkDef p in PerkCatalog.ForTree(tree))
        {
            if (p.kind == PerkKind.Temel || p.kind == PerkKind.Yan) ids.Add(p.id);
            else if (p.spec == spec) ids.Add(p.id);
        }
        return ids;
    }

    private static SkillFormKind SkFormOf(string tree) { return SkillTreeIds.FormOfTree(tree); }

    // ───────────────────────── 1 katalog ─────────────────────────
    private static void SkCatalog()
    {
        Eq("toplam 174 perk", 174, PerkCatalog.Count);
        Eq("6 agac", 6, SkillTreeIds.AllTrees.Length);
        HashSet<string> ids = new HashSet<string>();
        foreach (PerkDef p in PerkCatalog.All) ids.Add(p.id);
        Eq("kimlikler benzersiz", 174, ids.Count);

        int implementedTotal = 0, bigImpl = 0;
        foreach (string tree in SkillTreeIds.AllTrees)
        {
            Eq(tree + ": 29 perk", 29, PerkCatalog.ForTree(tree).Count);
            Eq(tree + ": 5 Temel", 5, PerkCatalog.Select(tree, PerkKind.Temel).Count);
            Eq(tree + ": 9 Yan", 9, PerkCatalog.Select(tree, PerkKind.Yan).Count);
            Eq(tree + ": 12 Buyuk", 12, PerkCatalog.Select(tree, PerkKind.Buyuk).Count);
            Eq(tree + ": 3 Ustalik", 3, PerkCatalog.Select(tree, PerkKind.Ustalik).Count);
            Eq(tree + ": 3 uzmanlasma", 3, SkillTreeIds.SpecsOf(tree).Length);
            foreach (string spec in SkillTreeIds.SpecsOf(tree))
            {
                Eq(spec + ": 4 Buyuk", 4, PerkCatalog.Select(tree, PerkKind.Buyuk, spec).Count);
                Eq(spec + ": 1 Ustalik", 1, PerkCatalog.Select(tree, PerkKind.Ustalik, spec).Count);
                Eq(spec + ": 3 Yan", 3, PerkCatalog.Select(tree, PerkKind.Yan, spec).Count);
                Eq(spec + ": uzmanlasmanin agaci", tree, SkillTreeIds.TreeOfSpec(spec));
                Check(spec + ": gorunen ad dolu", SkillTreeIds.SpecDisplayName(spec).Length > 0);
            }
        }
        foreach (PerkDef p in PerkCatalog.All)
        {
            if (p.implemented) implementedTotal++;
            if (p.implemented && (p.kind == PerkKind.Buyuk || p.kind == PerkKind.Ustalik)) bigImpl++;
        }
        // Dalga 2: uzmanlasmalar dalga dalga hazirlanir; her uzmanlasmanin Buyuk+Ustalik'i ya hep ya hic hazir.
        int specsReady = 0;
        foreach (string tree in SkillTreeIds.AllTrees)
            foreach (string spec in SkillTreeIds.SpecsOf(tree))
            {
                int n = 0;
                foreach (PerkDef p in PerkCatalog.ForSpec(spec)) if (p.implemented && (p.kind == PerkKind.Buyuk || p.kind == PerkKind.Ustalik)) n++;
                Check(spec + ": Buyuk+Ustalik ya hep ya hic hazir", n == 0 || n == 5);
                if (n == 5) specsReady++;
            }
        Check("en az 12 uzmanlasma hazir (dalga 1 + Guard dalga 2)", specsReady >= 12, specsReady.ToString());
        Eq("hazir perk = 84 Temel/Yan + 5 x hazir uzmanlasma", 84 + 5 * specsReady, implementedTotal);
        Eq("hazir Buyuk+Ustalik = hazir uzmanlasma x 5", 5 * specsReady, bigImpl);
        Eq("PerkCatalog.CountImplemented", implementedTotal, PerkCatalog.CountImplemented());

        bool temelYanAlways = true;
        foreach (PerkDef p in PerkCatalog.All)
            if ((p.kind == PerkKind.Temel || p.kind == PerkKind.Yan) && !p.implemented) temelYanAlways = false;
        Check("tum Temel ve Yan perk'ler hazir", temelYanAlways);

        string[] implSpecs = { SkillTreeIds.DashAkinci, SkillTreeIds.ParryCelik, SkillTreeIds.CadenceVirtuoz, SkillTreeIds.OverdriveHazne, SkillTreeIds.HumanAzim, SkillTreeIds.DemonKanAyini,
            SkillTreeIds.DashHayalet, SkillTreeIds.DashYarik, SkillTreeIds.ParryDuellocu, SkillTreeIds.ParryAyna, SkillTreeIds.HumanMuhafiz, SkillTreeIds.HumanArindirici };
        foreach (string spec in implSpecs)
        {
            bool all = true;
            foreach (PerkDef p in PerkCatalog.ForSpec(spec)) if ((p.kind == PerkKind.Buyuk || p.kind == PerkKind.Ustalik) && !p.implemented) all = false;
            Check(spec + ": Buyuk+Ustalik hazir", all);
        }
        PerkDef d06 = PerkCatalog.Get("D06"), d14 = PerkCatalog.Get("D14");
        Check("Hayalet Buyuk hazir (Guard dalga 2), Akinci Buyuk hazir", d06.implemented && d14.implemented);
        Check("Hayalet Yan perk hazir", PerkCatalog.Get("D11").implemented);

        // kimlik -> tur/uzmanlasma/sira
        PerkDef d10 = PerkCatalog.Get("D10"), i26 = PerkCatalog.Get("I26"), h29 = PerkCatalog.Get("H29"), o01 = PerkCatalog.Get("O01");
        Check("D10 Hayalet Ustalik", d10.kind == PerkKind.Ustalik && d10.spec == SkillTreeIds.DashHayalet);
        Check("I26 Baskalasim Ustalik", i26.kind == PerkKind.Ustalik && i26.spec == SkillTreeIds.DemonBaskalasim);
        Check("H29 Azim Yan sira 2", h29.kind == PerkKind.Yan && h29.spec == SkillTreeIds.HumanAzim && h29.order == 2);
        Check("O01 Temel", o01.kind == PerkKind.Temel && o01.spec == null && o01.order == 0);
        Eq("D17 Buyuk sirasi 3", 3, PerkCatalog.Get("D17").order);
        Eq("D17 Akinci", SkillTreeIds.DashAkinci, PerkCatalog.Get("D17").spec);

        // metin: bolum 3 etkisi + bolum 11 revizyonu ikinci cumle
        Eq("K perk (D02) aciklamasi sadece bolum 3", "Dash mesafesini artırır.", PerkCatalog.Get("D02").description);
        Check("R perk (D01) revizyonu eklenir", PerkCatalog.Get("D01").description == "Dash cooldown'unu azaltır. Cooldown indirimi birleşik eylem bedelini tamamen silemez.", PerkCatalog.Get("D01").description);
        Check("revizyon alani D01", PerkCatalog.Get("D01").revision == "Cooldown indirimi birleşik eylem bedelini tamamen silemez.");
        int revised = 0, empty = 0;
        foreach (PerkDef p in PerkCatalog.All)
        {
            if (!string.IsNullOrEmpty(p.revision)) { revised++; if (!p.description.EndsWith(p.revision)) empty++; }
            if (string.IsNullOrEmpty(p.name) || string.IsNullOrEmpty(p.description)) empty++;
        }
        // V3 P9: 7 perk'e (P02, P04, P05, H23, I15, I16, I23) V3 uyarlama cumlesi eklendi.
        Eq("95 revizyon (88 + 7 V3 uyarlamasi)", 95, revised);
        Eq("bos ad/aciklama yok, revizyonlar sonda", 0, empty);
        Eq("tum kimlikler dogru onekli", 174, CountPrefixMatches());
        Check("bilinmeyen kimlik null", PerkCatalog.Get("X99") == null && PerkCatalog.Get(null) == null);

        // yardimcilar
        Check("form agaci: human/demon", SkillTreeIds.IsFormTree("human") && SkillTreeIds.IsFormTree("demon") && !SkillTreeIds.IsFormTree("dash"));
        Eq("agac gorunen adi", "İnsan", SkillTreeIds.TreeDisplayName("human"));
        Eq("uzmanlasma gorunen adi", "Başkalaşım", SkillTreeIds.SpecDisplayName(SkillTreeIds.DemonBaskalasim));
        Eq("uzmanlasma sirasi", 2, SkillTreeIds.SpecIndex(SkillTreeIds.ParryCelik));
    }

    private static int CountPrefixMatches()
    {
        string prefixes = "DPCOHI";
        int n = 0;
        for (int t = 0; t < 6; t++)
            foreach (PerkDef p in PerkCatalog.ForTree(SkillTreeIds.AllTrees[t]))
                if (p.id[0] == prefixes[t]) n++;
        return n;
    }

    // ───────────────────────── 2 egri + AddXp ─────────────────────────
    private static void SkCurveAndXp()
    {
        Eq("esik 0 = 0", 0, SkillXpCurve.XpForLevel(0));
        bool mono = true, strictlyHarder = true;
        int prevCost = 0;
        for (int lv = 1; lv <= 25; lv++)
        {
            int cost = SkillXpCurve.XpForLevel(lv) - SkillXpCurve.XpForLevel(lv - 1);
            if (cost <= 0) mono = false;
            if (cost <= prevCost) strictlyHarder = false;
            prevCost = cost;
        }
        Check("25 seviye, esikler artan", mono);
        Check("her seviye oncekinden pahali", strictlyHarder);
        Eq("seviye 1 maliyeti 95", 95, SkillXpCurve.XpForLevel(1));
        Eq("seviye 25 toplami 38875", 38875, SkillXpCurve.XpForLevel(25));
        Eq("MaxXp", 38875, SkillXpCurve.MaxXp);
        Eq("seviye 26 kisitlanir", 38875, SkillXpCurve.XpForLevel(26));
        Eq("LevelForXp(0)", 0, SkillXpCurve.LevelForXp(0));
        Eq("LevelForXp(94)", 0, SkillXpCurve.LevelForXp(94));
        Eq("LevelForXp(95)", 1, SkillXpCurve.LevelForXp(95));
        Eq("LevelForXp(asiri)", 25, SkillXpCurve.LevelForXp(10000000));
        bool roundTrip = true;
        for (int lv = 0; lv <= 25; lv++) roundTrip &= SkillXpCurve.LevelForXp(SkillXpCurve.XpForLevel(lv)) == lv;
        Check("esik -> seviye gidis donus", roundTrip);
        Eq("erken seviyeler hizli: lv5 < 1100", true, SkillXpCurve.XpForLevel(5) < 1100);

        SkillTreeRules r = new SkillTreeRules();
        SkillTreeSaveState s = new SkillTreeSaveState();
        XpApplied a = r.AddXp(s, SkillTreeIds.Dash, 94);
        Check("94 XP seviye atlatmaz", a.applied == 94 && !a.LeveledUp && a.newLevel == 0);
        a = r.AddXp(s, SkillTreeIds.Dash, 1);
        Check("95. XP seviye 1", a.LeveledUp && a.levelsGained == 1 && a.newLevel == 1);
        a = r.AddXp(s, SkillTreeIds.Dash, 1000);
        Check("tek seferde cok seviye", a.levelsGained > 1 && r.GetLevel(s, SkillTreeIds.Dash) == SkillXpCurve.LevelForXp(95 + 1000));

        // negatif XP tabani
        SkillTreeSaveState n = new SkillTreeSaveState();
        r.AddXp(n, SkillTreeIds.Parry, 100);                           // seviye 1 (taban 95), xp 100
        a = r.AddXp(n, SkillTreeIds.Parry, -30);
        Check("negatif XP seviye tabaninda durur", a.applied == -5 && r.GetXp(n, SkillTreeIds.Parry) == 95 && r.GetLevel(n, SkillTreeIds.Parry) == 1, "applied=" + a.applied);
        a = r.AddXp(n, SkillTreeIds.Parry, -50);
        Check("tabandaki XP'den daha fazla dusmez", a.applied == 0 && r.GetXp(n, SkillTreeIds.Parry) == 95);
        SkillTreeSaveState z = new SkillTreeSaveState();
        a = r.AddXp(z, SkillTreeIds.Cadence, -10);
        Check("seviye 0'da borc yok", a.applied == 0 && r.GetXp(z, SkillTreeIds.Cadence) == 0 && a.requested == -10);
        Check("negatif XP seviye dusurmez", r.GetLevel(n, SkillTreeIds.Parry) == 1);

        // azami seviye
        SkillTreeSaveState m = new SkillTreeSaveState();
        a = r.AddXp(m, SkillTreeIds.Overdrive, 1000000);
        Check("azami seviyede kisitlanir", r.GetLevel(m, SkillTreeIds.Overdrive) == 25 && r.GetXp(m, SkillTreeIds.Overdrive) == 38875 && a.applied == 38875);
        a = r.AddXp(m, SkillTreeIds.Overdrive, 500);
        Check("azami seviyede XP durur", a.applied == 0 && !a.LeveledUp && r.GetXp(m, SkillTreeIds.Overdrive) == 38875);
        a = r.AddXp(m, SkillTreeIds.Overdrive, -500);
        Check("azami seviyede kalici kayip yok", a.applied == 0 && r.GetLevel(m, SkillTreeIds.Overdrive) == 25);

        // form havuzu ortak
        SkillTreeSaveState f = new SkillTreeSaveState();
        r.AddXp(f, SkillTreeIds.Human, 60);
        r.AddXp(f, SkillTreeIds.Demon, 60);
        Eq("form XP tek havuzda", 120, f.formPool.xp);
        Eq("form seviyesi ortak (human)", 1, r.GetLevel(f, SkillTreeIds.Human));
        Eq("form seviyesi ortak (demon)", 1, r.GetLevel(f, SkillTreeIds.Demon));
        Eq("temel agaclar etkilenmez", 0, r.GetXp(f, SkillTreeIds.Dash));
        a = r.AddXp(f, "bilinmeyen", 50);
        Check("bilinmeyen agac etkisiz", a.applied == 0);

        // egri degistirilebilir
        int[] custom = new int[25];
        for (int i = 0; i < 25; i++) custom[i] = 10;
        SkillXpCurve.SetLevelCosts(custom);
        Eq("ozel egri: seviye 3 = 30", 30, SkillXpCurve.XpForLevel(3));
        SkillXpCurve.SetLevelCosts(SkillXpCurve.DefaultLevelCosts());
        Eq("varsayilan geri yuklendi", 38875, SkillXpCurve.MaxXp);
        bool threw = false;
        try { SkillXpCurve.SetLevelCosts(new int[3]); } catch (ArgumentException) { threw = true; }
        Check("gecersiz egri reddedilir", threw && SkillXpCurve.MaxXp == 38875);
    }

    // ───────────────────────── 3 satin alma ─────────────────────────
    private static void SkUnlockRules()
    {
        SkillTreeRules r = new SkillTreeRules();
        Eq("maliyet Temel", 1, SkillTreeRules.Cost(PerkKind.Temel));
        Eq("maliyet Yan", 1, SkillTreeRules.Cost(PerkKind.Yan));
        Eq("maliyet Buyuk", 2, SkillTreeRules.Cost(PerkKind.Buyuk));
        Eq("maliyet Ustalik", 3, SkillTreeRules.Cost(PerkKind.Ustalik));

        // puan
        SkillTreeSaveState s = SkState(1);
        Eq("seviye 1: 1 puan", 1, r.AvailablePoints(s, SkillTreeIds.Dash));
        Eq("Temel alinir", UnlockReason.Ok, r.Unlock(s, "D01", SkillFormKind.None, true));
        Eq("kalan puan 0", 0, r.AvailablePoints(s, SkillTreeIds.Dash));
        Eq("harcanan 1", 1, r.SpentPoints(s, SkillTreeIds.Dash));
        Eq("puan yetmez", UnlockReason.NotEnoughPoints, r.CanUnlock(s, "D02", SkillFormKind.None, true));
        Eq("ayni perk tekrar alinmaz", UnlockReason.AlreadyUnlocked, r.Unlock(s, "D01", SkillFormKind.None, true));
        Eq("bilinmeyen perk", UnlockReason.UnknownPerk, r.Unlock(s, "Z01", SkillFormKind.None, true));
        Eq("seviye 0'da puan yok", UnlockReason.NotEnoughPoints, r.CanUnlock(SkState(0), "D01", SkillFormKind.None, true));
        r.AddXp(s, SkillTreeIds.Dash, SkillXpCurve.XpForLevel(2));
        Eq("seviye atlayinca puan geri gelir", 1, r.AvailablePoints(s, SkillTreeIds.Dash));
        Eq("agaclar bagimsiz puan (Parry kendi seviyesi kadar)", 1, r.AvailablePoints(s, SkillTreeIds.Parry));

        // hazir olmayan perk
        // (Hayalet dalga 2'de hazir; kural denemesi icin katalog bayragi gecici kapatilir.)
        SkillTreeSaveState t = SkState();
        SkillTreeRules loose = new SkillTreeRules { ignoreImplementedFlag = true };
        WithUnimplemented(new[] { "D06", "D10" }, () =>
        {
            Eq("hazir olmayan Buyuk reddedilir", UnlockReason.NotImplemented, r.CanUnlock(t, "D06", SkillFormKind.None, true));
            Eq("hazir olmayan Ustalik reddedilir", UnlockReason.NotImplemented, r.CanUnlock(t, "D10", SkillFormKind.None, true));
            Eq("bayrak yok sayilinca on kosul sorulur", UnlockReason.MissingPrerequisite, loose.CanUnlock(t, "D06", SkillFormKind.None, true));
        });
        Eq("Hayalet Yan alinabilir", UnlockReason.Ok, r.CanUnlock(t, "D11", SkillFormKind.None, true));
        Eq("Hayalet Buyuk hazir: on kosul sorulur", UnlockReason.MissingPrerequisite, r.CanUnlock(t, "D07", SkillFormKind.None, true));

        // Buyuk on kosullari (Akinci: D14..D17, Ustalik D18)
        Eq("0 Temel ile Buyuk: on kosul eksik", UnlockReason.MissingPrerequisite, r.CanUnlock(t, "D14", SkillFormKind.None, true));
        r.Unlock(t, "D01", SkillFormKind.None, true); r.Unlock(t, "D02", SkillFormKind.None, true);
        Eq("2 Temel ile Buyuk: on kosul eksik", UnlockReason.MissingPrerequisite, r.CanUnlock(t, "D14", SkillFormKind.None, true));
        r.Unlock(t, "D03", SkillFormKind.None, true);
        Eq("3 Temel ile ilk Buyuk", UnlockReason.Ok, r.CanUnlock(t, "D14", SkillFormKind.None, true));
        Eq("zincir: ikinci Buyuk oncekinden once alinamaz", UnlockReason.MissingPrerequisite, r.CanUnlock(t, "D16", SkillFormKind.None, true));
        Eq("zincir: D15 once D14 ister", UnlockReason.MissingPrerequisite, r.CanUnlock(t, "D15", SkillFormKind.None, true));
        Check("uzmanlasma henuz secili degil", t.Book(SkillTreeIds.Dash).activeSpecId == "");
        Eq("D14 alinir", UnlockReason.Ok, r.Unlock(t, "D14", SkillFormKind.None, true));
        Eq("ilk Buyuk uzmanlasmayi secer", SkillTreeIds.DashAkinci, t.Book(SkillTreeIds.Dash).activeSpecId);
        Eq("D15 alinir", UnlockReason.Ok, r.Unlock(t, "D15", SkillFormKind.None, true));
        Eq("D17 D16'dan once alinamaz", UnlockReason.MissingPrerequisite, r.CanUnlock(t, "D17", SkillFormKind.None, true));
        Eq("Ustalik 4 Buyuk ister (2/4)", UnlockReason.MissingPrerequisite, r.CanUnlock(t, "D18", SkillFormKind.None, true));
        r.Unlock(t, "D16", SkillFormKind.None, true); r.Unlock(t, "D17", SkillFormKind.None, true);
        Eq("Ustalik 4 Buyuk ile alinir", UnlockReason.Ok, r.Unlock(t, "D18", SkillFormKind.None, true));

        // uzmanlasma kilidi
        Eq("diger dalin Buyuk'u kilitli", UnlockReason.SpecLocked, loose.CanUnlock(t, "D06", SkillFormKind.None, true));
        Eq("diger dalin Ustalik'i kilitli", UnlockReason.SpecLocked, loose.CanUnlock(t, "D26", SkillFormKind.None, true));
        Eq("diger dalin Yan perk'i acik", UnlockReason.Ok, r.CanUnlock(t, "D11", SkillFormKind.None, true));
        Eq("kendi dalinin Yan perk'i", UnlockReason.Ok, r.CanUnlock(t, "D19", SkillFormKind.None, true));

        // Yan ve Temel on kosulsuz
        SkillTreeSaveState u = SkState(1);
        Eq("Yan on kosulsuz", UnlockReason.Ok, r.CanUnlock(u, "P27", SkillFormKind.None, true));
        // acikca uzmanlasma secimi
        SkillTreeSaveState v = SkState();
        Check("acik uzmanlasma secimi", r.SetActiveSpec(v, SkillTreeIds.Parry, SkillTreeIds.ParryCelik, SkillFormKind.None, true) && v.Book(SkillTreeIds.Parry).activeSpecId == SkillTreeIds.ParryCelik);
        Check("baska agacin uzmanlasmasi secilemez", !r.SetActiveSpec(v, SkillTreeIds.Parry, SkillTreeIds.DashAkinci, SkillFormKind.None, true));
        Check("Buyuk yokken degistirilebilir", r.SetActiveSpec(v, SkillTreeIds.Parry, SkillTreeIds.ParryAyna, SkillFormKind.None, true) && v.Book(SkillTreeIds.Parry).activeSpecId == SkillTreeIds.ParryAyna);
        Eq("secili uzmanlasma Celik Buyuk'unu kilitler", UnlockReason.SpecLocked, r.CanUnlock(v, "P22", SkillFormKind.None, true));
        v.Book(SkillTreeIds.Parry).activeSpecId = "";
        r.Unlock(v, "P01", SkillFormKind.None, true); r.Unlock(v, "P02", SkillFormKind.None, true); r.Unlock(v, "P03", SkillFormKind.None, true);
        r.Unlock(v, "P22", SkillFormKind.None, true);
        Check("Buyuk aciksa uzmanlasma degistirilemez", !r.SetActiveSpec(v, SkillTreeIds.Parry, SkillTreeIds.ParryAyna, SkillFormKind.None, true));
    }

    // ───────────────────────── 4 maksimum build ve 486 ─────────────────────────
    private static void SkMaxBuilds()
    {
        SkillTreeRules loose = new SkillTreeRules { ignoreImplementedFlag = true };
        int builds = 0;
        foreach (string tree in SkillTreeIds.AllTrees)
        {
            foreach (string spec in SkillTreeIds.SpecsOf(tree))
            {
                SkillTreeSaveState s = SkState();
                SkillFormKind form = SkFormOf(tree);
                List<string> build = SkFullBuild(tree, spec);
                Eq(spec + ": 19 perk", 19, build.Count);
                PlanResult plan = loose.Simulate(s, build, form, true);
                bool ok = plan.ok && plan.totalCost == 25 && plan.order.Count == 19;
                // gercek satin alma
                int refused = 0;
                foreach (string id in plan.order) if (loose.Unlock(s, id, form, true) != UnlockReason.Ok) refused++;
                ok &= refused == 0 && loose.SpentPoints(s, tree) == 25 && loose.AvailablePoints(s, tree) == 0;
                Check(spec + ": 19 perk = tam 25 puan", ok, "totalCost=" + plan.totalCost + " harcanan=" + loose.SpentPoints(s, tree));
                builds++;
                if (!plan.ok) continue;

                // ikinci uzmanlasmanin Buyuk'u daima reddedilir (puan olsa bile)
                string[] specs = SkillTreeIds.SpecsOf(tree);
                bool locked = true;
                foreach (string other in specs)
                {
                    if (other == spec) continue;
                    foreach (PerkDef p in PerkCatalog.ForSpec(other))
                        if (p.kind == PerkKind.Buyuk || p.kind == PerkKind.Ustalik)
                            locked &= loose.CanUnlock(s, p.id, form, true) == UnlockReason.SpecLocked;
                }
                Check(spec + ": diger iki dalin Buyuk/Ustalik'i kilitli", locked);
                // 26. puan yok: seviye 25 ustu mumkun degil
                Eq(spec + ": seviye 25'te kalan puan 0", 0, loose.AvailablePoints(s, tree));
            }
        }
        Eq("18 uzmanlasma build'i denendi", 18, builds);

        // gercek (hazir bayrakli) kurallarla, hazir 6 uzmanlasma da 25 puan
        SkillTreeRules real = new SkillTreeRules();
        string[] implSpecs = { SkillTreeIds.DashAkinci, SkillTreeIds.ParryCelik, SkillTreeIds.CadenceVirtuoz, SkillTreeIds.OverdriveHazne, SkillTreeIds.HumanAzim, SkillTreeIds.DemonKanAyini,
            SkillTreeIds.DashHayalet, SkillTreeIds.DashYarik, SkillTreeIds.ParryDuellocu, SkillTreeIds.ParryAyna, SkillTreeIds.HumanMuhafiz, SkillTreeIds.HumanArindirici };
        foreach (string spec in implSpecs)
        {
            string tree = SkillTreeIds.TreeOfSpec(spec);
            PlanResult plan = real.Simulate(SkState(), SkFullBuild(tree, spec), SkFormOf(tree), true);
            Check(spec + ": gercek kurallarla da alinabilir", plan.ok && plan.totalCost == 25, plan.blocked.Count > 0 ? plan.blocked[0].perkId + ":" + plan.blocked[0].reason : "");
        }
        // hazir olmayan dal gercek kurallarla alinamaz (Hayalet dalga 2'de hazir: bayrak gecici kapatilir)
        WithUnimplemented(new[] { "D06", "D07", "D08", "D09", "D10" }, () =>
        {
            PlanResult nope = real.Simulate(SkState(), SkFullBuild(SkillTreeIds.Dash, SkillTreeIds.DashHayalet), SkillFormKind.None, true);
            Check("hazir olmayan dal gercek kurallarla reddedilir (NotImplemented)", !nope.ok && nope.blocked.Count == 5 && nope.blocked[0].reason == UnlockReason.NotImplemented);
        });

        // 3^4 x 2 form x 3 form dali = 486
        string[] baseTrees = SkillTreeIds.BaseTrees;
        string[] formTrees = SkillTreeIds.FormTrees;
        int combos = 0, comboOk = 0, comboLockOk = 0;
        for (int mask = 0; mask < 81; mask++)
        {
            for (int fi = 0; fi < 2; fi++)
            {
                for (int fs = 0; fs < 3; fs++)
                {
                    combos++;
                    string[] chosen = new string[5];
                    string[] trees = new string[5];
                    int m = mask;
                    for (int i = 0; i < 4; i++) { trees[i] = baseTrees[i]; chosen[i] = SkillTreeIds.SpecsOf(baseTrees[i])[m % 3]; m /= 3; }
                    trees[4] = formTrees[fi]; chosen[4] = SkillTreeIds.SpecsOf(formTrees[fi])[fs];
                    SkillFormKind form = SkFormOf(trees[4]);

                    SkillTreeSaveState s = SkState();
                    bool good = true, lockGood = true;
                    for (int i = 0; i < 5; i++)
                    {
                        List<string> build = SkFullBuild(trees[i], chosen[i]);
                        PlanResult plan = loose.Simulate(s, build, form, true);
                        good &= plan.ok && plan.totalCost == 25;
                        if (!plan.ok) break;
                        foreach (string id in plan.order) good &= loose.Unlock(s, id, form, true) == UnlockReason.Ok;
                        good &= loose.AvailablePoints(s, trees[i]) == 0;

                        // ikinci uzmanlasmanin ilk Buyuk'u
                        foreach (string other in SkillTreeIds.SpecsOf(trees[i]))
                        {
                            if (other == chosen[i]) continue;
                            string firstBig = PerkCatalog.Select(trees[i], PerkKind.Buyuk, other)[0].id;
                            lockGood &= loose.CanUnlock(s, firstBig, form, true) == UnlockReason.SpecLocked;
                        }
                    }
                    if (good) comboOk++;
                    if (lockGood) comboLockOk++;
                }
            }
        }
        Eq("486 kombinasyon uretildi", 486, combos);
        Eq("486 kombinasyonun hepsi max seviyede alinabilir", 486, comboOk);
        Eq("486 kombinasyonda ikinci uzmanlasma reddedilir", 486, comboLockOk);
    }

    // ───────────────────────── 5 respec ve formlar ─────────────────────────
    private static void SkRespecAndForms()
    {
        SkillTreeRules r = new SkillTreeRules();

        // respec
        SkillTreeSaveState s = SkState();
        foreach (string id in new[] { "D01", "D02", "D03", "D14", "D15", "D11" }) r.Unlock(s, id, SkillFormKind.None, true);
        Eq("harcanan 1+1+1+2+2+1", 8, r.SpentPoints(s, SkillTreeIds.Dash));
        int xpBefore = r.GetXp(s, SkillTreeIds.Dash), lvBefore = r.GetLevel(s, SkillTreeIds.Dash);
        Eq("respec reddedilir (Hub disi)", -1, r.Respec(s, SkillTreeIds.Dash, SkillFormKind.None, false));
        Eq("reddedilince perk'ler duruyor", 6, s.Book(SkillTreeIds.Dash).unlockedPerkIds.Count);
        Eq("respec puan iadesi", 8, r.Respec(s, SkillTreeIds.Dash, SkillFormKind.None, true));
        Eq("respec sonrasi perk yok", 0, s.Book(SkillTreeIds.Dash).unlockedPerkIds.Count);
        Eq("respec uzmanlasmayi temizler", "", s.Book(SkillTreeIds.Dash).activeSpecId);
        Eq("respec puanlari geri verir", 25, r.AvailablePoints(s, SkillTreeIds.Dash));
        Check("respec XP ve seviyeye dokunmaz", r.GetXp(s, SkillTreeIds.Dash) == xpBefore && r.GetLevel(s, SkillTreeIds.Dash) == lvBefore);
        Eq("respec sonrasi baska uzmanlasma alinabilir", UnlockReason.Ok, r.CanUnlock(s, "P01", SkillFormKind.None, true));
        r.Unlock(s, "P01", SkillFormKind.None, true);
        r.Respec(s, SkillTreeIds.Dash, SkillFormKind.None, true);
        Eq("baska agacin perk'i respec'ten etkilenmez", 1, s.Book(SkillTreeIds.Parry).unlockedPerkIds.Count);

        // form: yalniz aktif form agaci duzenlenir
        SkillTreeSaveState f = SkState(3);
        Eq("aktif olmayan form agaci: WrongForm", UnlockReason.WrongForm, r.Unlock(f, "I01", SkillFormKind.Human, true));
        Eq("form yok: WrongForm", UnlockReason.WrongForm, r.Unlock(f, "H01", SkillFormKind.None, true));
        Eq("aktif form agaci alinir", UnlockReason.Ok, r.Unlock(f, "H01", SkillFormKind.Human, true));
        r.Unlock(f, "H02", SkillFormKind.Human, true); r.Unlock(f, "H03", SkillFormKind.Human, true);
        Eq("form puani 3 harcandi, 0 kaldi", 0, r.AvailablePoints(f, SkillTreeIds.Human));
        Eq("ortak havuz: diger form da puansiz", 0, r.AvailablePoints(f, SkillTreeIds.Demon));
        Eq("demon forma gecince ortak havuz yetmez", UnlockReason.NotEnoughPoints, r.CanUnlock(f, "I01", SkillFormKind.Demon, true));
        Eq("Respec aktif olmayan formda reddedilir", -1, r.Respec(f, SkillTreeIds.Human, SkillFormKind.Demon, true));

        // aktif perk kumesi
        List<string> activeHuman = r.ActivePerks(f, SkillFormKind.Human);
        List<string> activeDemon = r.ActivePerks(f, SkillFormKind.Demon);
        List<string> activeNone = r.ActivePerks(f, SkillFormKind.None);
        Check("insan aktifken insan perk'leri gecerli", activeHuman.Contains("H01") && activeHuman.Count == 3);
        Check("iblis aktifken insan perk'leri pasif", !activeDemon.Contains("H01") && activeDemon.Count == 0);
        Check("form yokken form perk'leri pasif", activeNone.Count == 0);
        r.AddXp(f, SkillTreeIds.Dash, 500);
        r.Unlock(f, "D01", SkillFormKind.Demon, true);
        Check("temel agac perk'i her formda gecerli", r.ActivePerks(f, SkillFormKind.Demon).Contains("D01") && r.ActivePerks(f, SkillFormKind.Human).Contains("D01"));

        // form degistirme esyasi
        int lvl = r.GetLevel(f, SkillTreeIds.Human), xp = r.GetXp(f, SkillTreeIds.Human);
        Eq("esya Hub disinda reddedilir", -1, r.ReleaseFormPerks(f, SkillFormKind.Human, false));
        Eq("form None reddedilir", -1, r.ReleaseFormPerks(f, SkillFormKind.None, true));
        Eq("form puani iade 3", 3, r.ReleaseFormPerks(f, SkillFormKind.Human, true));
        Check("ortak seviye ve XP korunur", r.GetLevel(f, SkillTreeIds.Human) == lvl && r.GetXp(f, SkillTreeIds.Human) == xp && lvl == 3);
        Eq("iade sonrasi form puani 3", 3, r.AvailablePoints(f, SkillTreeIds.Demon));
        Eq("diger form artik alinabilir", UnlockReason.Ok, r.Unlock(f, "I01", SkillFormKind.Demon, true));
        Check("eski form perk'i silindi", f.human.unlockedPerkIds.Count == 0 && f.human.activeSpecId == "");
        Check("temel agac perk'ine dokunulmadi", f.Book(SkillTreeIds.Dash).Has("D01"));

        // duzenleme yalniz Hub'da; inceleme her yerde
        SkillTreeSaveState e = SkState(5);
        string before = string.Join(",", e.Book(SkillTreeIds.Dash).unlockedPerkIds);
        Eq("Hub disinda satin alma reddedilir", UnlockReason.NotEditableHere, r.Unlock(e, "D01", SkillFormKind.None, false));
        Check("reddedilince durum degismez", string.Join(",", e.Book(SkillTreeIds.Dash).unlockedPerkIds) == before);
        Check("Hub disinda uzmanlasma secilemez", !r.SetActiveSpec(e, SkillTreeIds.Dash, SkillTreeIds.DashAkinci, SkillFormKind.None, false));
        Eq("inceleme: seviye okunur", 5, r.GetLevel(e, SkillTreeIds.Dash));
        Eq("inceleme: puan okunur", 5, r.AvailablePoints(e, SkillTreeIds.Dash));
        Eq("zaten acik perk icin Hub disi AlreadyUnlocked", UnlockReason.AlreadyUnlocked, UnlockedThenCheck(r));
        Check("Hub disinda XP kazanilir (savasta)", r.AddXp(e, SkillTreeIds.Dash, 10).applied == 10);
    }

    private static UnlockReason UnlockedThenCheck(SkillTreeRules r)
    {
        SkillTreeSaveState s = SkState(2);
        r.Unlock(s, "D01", SkillFormKind.None, true);
        return r.CanUnlock(s, "D01", SkillFormKind.None, false);
    }

    // ───────────────────────── 6 planlama ─────────────────────────
    private static void SkSimulate()
    {
        SkillTreeRules r = new SkillTreeRules();
        SkillTreeSaveState s = SkState(4);
        string snap = string.Join(",", s.Book(SkillTreeIds.Dash).unlockedPerkIds) + "|" + s.trees[0].level;

        // sira onemsiz: Buyuk once, Temeller sonra
        List<string> list = new List<string> { "D15", "D14", "D01", "D02", "D03" };
        PlanResult p = r.Simulate(s, list, SkillFormKind.None, false);
        Check("seviye 4: 3 Temel + 2 Buyuk = 7 puan, alinamaz", !p.ok && p.totalCost == 7 && p.pointsBefore == 4 && p.pointsLeft == -3, "ok=" + p.ok + " cost=" + p.totalCost);
        bool short1 = false;
        foreach (PlanIssue pi in p.blocked) if (pi.reason == UnlockReason.NotEnoughPoints) short1 = true;
        Check("alinamayanlar arasinda NotEnoughPoints var", short1);
        Check("durum degismedi", string.Join(",", s.Book(SkillTreeIds.Dash).unlockedPerkIds) + "|" + s.trees[0].level == snap);

        p = r.Simulate(s, list, SkillFormKind.None, true);
        Check("max seviyede ayni liste alinabilir", p.ok && p.order.Count == 5 && p.pointsLeft == 25 - 7);
        int idx14 = p.order.IndexOf("D14"), idx15 = p.order.IndexOf("D15"), idx03 = p.order.IndexOf("D03");
        Check("donen sira on kosullara uygun", idx03 < idx14 && idx14 < idx15);

        // tek dal kurali
        p = r.Simulate(SkState(), new List<string> { "D01", "D02", "D03", "D14", "D22" }, SkillFormKind.None, false);
        Check("iki dalin Buyuk'u birlikte planlanamaz", !p.ok && p.blocked.Count == 1);
        p = r.Simulate(SkState(), new List<string> { "Z99" }, SkillFormKind.None, false);
        Check("bilinmeyen perk bildirilir", !p.ok && p.blocked[0].reason == UnlockReason.UnknownPerk);
        p = r.Simulate(SkState(), new List<string>(), SkillFormKind.None, false);
        Check("bos plan ok", p.ok && p.order.Count == 0 && p.totalCost == 0);

        // mevcut acik perk'ler atlanir
        SkillTreeSaveState t = SkState();
        r.Unlock(t, "D01", SkillFormKind.None, true);
        p = r.Simulate(t, new List<string> { "D01", "D02" }, SkillFormKind.None, false);
        Check("acik perk atlanir ve maliyete girmez", p.ok && p.totalCost == 1 && p.order.Count == 1 && p.pointsBefore == 24);
        p = r.Simulate(t, new List<string> { "H01" }, SkillFormKind.Demon, false);
        Check("yanlis form planda WrongForm", !p.ok && p.blocked[0].reason == UnlockReason.WrongForm);
        WithUnimplemented(new[] { "D06" }, () =>
        {
            PlanResult q = r.Simulate(t, new List<string> { "D06" }, SkillFormKind.None, false);
            Check("hazir olmayan perk planda NotImplemented", !q.ok && q.blocked[0].reason == UnlockReason.NotImplemented);
        });
    }

    // ───────────────────────── 7 XP defteri ─────────────────────────
    private static long skRoot;

    private static CombatFact SkFact(CombatFactKind kind, ThreatQuality q = ThreatQuality.Normal, int enemy = 1, long root = 0, int depth = 0)
    {
        return new CombatFact { kind = kind, rootId = root != 0 ? root : ++skRoot, depth = depth, enemyId = enemy, quality = q };
    }

    private static TreeRunStats SkStat(SkillRunReport rep, string tree)
    {
        foreach (TreeRunStats t in rep.trees) if (t.treeId == tree) return t;
        return null;
    }

    private static void SkLedger()
    {
        SkillTreeRules r = new SkillTreeRules();
        SkillTreeSaveState s;
        SkillXpLedger L;

        // kalite carpanlari
        ThreatQuality[] qs = { ThreatQuality.None, ThreatQuality.Normal, ThreatQuality.Strong, ThreatQuality.Elite, ThreatQuality.MiniBoss, ThreatQuality.Boss };
        int[] expect = { 0, 10, 12, 15, 18, 20 };
        for (int i = 0; i < qs.Length; i++)
        {
            s = SkState(0); s.trees[0].xp = 0;
            L = new SkillXpLedger(s);
            int touched = L.Handle(SkFact(CombatFactKind.Dodge, qs[i]), SkillFormKind.None, 0);
            Eq("Dodge x" + qs[i], expect[i], r.GetXp(s, SkillTreeIds.Dash) - (SkState(0).trees[0].xp));
            if (qs[i] == ThreatQuality.None) Eq("tehdit yokken satir dokunulmaz", 0, touched);
        }

        // ikincil olgu XP vermez ama sayilir
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        L.Handle(SkFact(CombatFactKind.Dodge, depth: 1), SkillFormKind.None, 0);
        L.Handle(SkFact(CombatFactKind.PerfectParry, depth: 2), SkillFormKind.None, 0);
        SkillRunReport rep = L.BuildReport();
        Check("ikincil olgular XP vermez", r.GetXp(s, SkillTreeIds.Dash) == 0 && r.GetXp(s, SkillTreeIds.Parry) == 0);
        Eq("ikincil sayac", 2, rep.secondaryFacts);
        Eq("birincil sayaci bos", 0, rep.kindCounts.Count);

        // ayni kok, ayni agac: en yuksek odul
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        L.Handle(SkFact(CombatFactKind.PerfectParry, root: 77), SkillFormKind.None, 0);
        L.Handle(SkFact(CombatFactKind.Parry, root: 77), SkillFormKind.None, 0);
        Eq("Perfect + Parry ayni kok = 18", 18, r.GetXp(s, SkillTreeIds.Parry));
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        L.Handle(SkFact(CombatFactKind.Parry, root: 78), SkillFormKind.None, 0);
        L.Handle(SkFact(CombatFactKind.PerfectParry, root: 78), SkillFormKind.None, 0);
        Eq("Parry sonra Perfect ayni kok = 18 (fark eklenir)", 18, r.GetXp(s, SkillTreeIds.Parry));
        L.Handle(SkFact(CombatFactKind.Parry, root: 79), SkillFormKind.None, 0);
        Eq("baska kok yeniden odul alir", 28, r.GetXp(s, SkillTreeIds.Parry));
        rep = L.BuildReport();
        Eq("ayni koke iki odul tek basari sayilir", 2, SkStat(rep, SkillTreeIds.Parry).successCount);
        Eq("brut = 18 + 10", 28, SkStat(rep, SkillTreeIds.Parry).grossPositive);

        // ayni olgu birden cok agaca verir
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        L.Handle(SkFact(CombatFactKind.LastMomentDodge), SkillFormKind.Human, 0);
        Check("son anda kacinma: Dash 18 + Insan 12", r.GetXp(s, SkillTreeIds.Dash) == 18 && s.formPool.xp == 12);
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        L.Handle(SkFact(CombatFactKind.LastMomentDodge), SkillFormKind.Demon, 0);
        Check("Iblis formunda son anda kacinma yalniz Dash", r.GetXp(s, SkillTreeIds.Dash) == 18 && s.formPool.xp == 0);
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        L.Handle(SkFact(CombatFactKind.LastMomentDodge), SkillFormKind.None, 0);
        Check("form yokken form XP yok", r.GetXp(s, SkillTreeIds.Dash) == 18 && s.formPool.xp == 0);
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        L.Handle(SkFact(CombatFactKind.HeartTriggered), SkillFormKind.Demon, 0);
        Eq("kalp tetiklenmesi aktif forma", 5, s.formPool.xp);
        L.Handle(SkFact(CombatFactKind.Execution), SkillFormKind.Demon, 0);
        Check("Infaz: Overdrive 18 + Iblis 18", r.GetXp(s, SkillTreeIds.Overdrive) == 18 && s.formPool.xp == 23);

        // Tempo kademesi sartlari
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        L.Handle(SkFact(CombatFactKind.Kill), SkillFormKind.None, 1);
        Eq("T1'de oldurme Overdrive vermez", 0, r.GetXp(s, SkillTreeIds.Overdrive));
        L.Handle(SkFact(CombatFactKind.Kill), SkillFormKind.None, 2);
        Eq("T2'de oldurme 10", 10, r.GetXp(s, SkillTreeIds.Overdrive));
        L.Handle(SkFact(CombatFactKind.GuardBroken), SkillFormKind.None, 2);
        Eq("T2'de gard kirma 8", 18, r.GetXp(s, SkillTreeIds.Overdrive));
        L.Handle(SkFact(CombatFactKind.PeakHeld), SkillFormKind.None, 2);
        Eq("T2'de zirve koruma yok", 18, r.GetXp(s, SkillTreeIds.Overdrive));
        L.Handle(SkFact(CombatFactKind.PeakHeld), SkillFormKind.None, 3);
        Eq("T3'te zirve koruma 15", 33, r.GetXp(s, SkillTreeIds.Overdrive));
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        long rk = ++skRoot;
        L.Handle(SkFact(CombatFactKind.Kill, root: rk), SkillFormKind.None, 3);
        L.Handle(SkFact(CombatFactKind.Execution, root: rk), SkillFormKind.None, 3);
        Eq("Oldurme + Infaz ayni kok = 18", 18, r.GetXp(s, SkillTreeIds.Overdrive));

        // cezalar
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        L.Handle(SkFact(CombatFactKind.DodgeFailed), SkillFormKind.None, 0);
        rep = L.BuildReport();
        Check("seviye 0'da ceza XP'yi sifirin altina indirmez", r.GetXp(s, SkillTreeIds.Dash) == 0 && r.GetLevel(s, SkillTreeIds.Dash) == 0);
        Check("nominal ceza 4, gercek kayip 0", SkStat(rep, SkillTreeIds.Dash).nominalPenalty == 4 && SkStat(rep, SkillTreeIds.Dash).actuallyLost == 0 && SkStat(rep, SkillTreeIds.Dash).net == 0);
        Eq("basarisizlik sayilir", 1, SkStat(rep, SkillTreeIds.Dash).failureCount);
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        r.AddXp(s, SkillTreeIds.Parry, 3);
        L.Handle(SkFact(CombatFactKind.ParryFailed), SkillFormKind.None, 0);
        rep = L.BuildReport();
        Check("XP 3 iken -5 ceza: 3 kayip, 5 nominal", r.GetXp(s, SkillTreeIds.Parry) == 0 && SkStat(rep, SkillTreeIds.Parry).actuallyLost == 3 && SkStat(rep, SkillTreeIds.Parry).nominalPenalty == 5 && SkStat(rep, SkillTreeIds.Parry).net == -3);
        Check("ceza yalniz ilgili agaca", r.GetXp(s, SkillTreeIds.Dash) == 0 && SkStat(rep, SkillTreeIds.Dash).failureCount == 0);
        // seviye tabani
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        r.AddXp(s, SkillTreeIds.Cadence, 100);
        L.Handle(SkFact(CombatFactKind.PatternBroken), SkillFormKind.None, 0);
        L.Handle(SkFact(CombatFactKind.PatternBroken), SkillFormKind.None, 0);
        L.Handle(SkFact(CombatFactKind.PatternBroken), SkillFormKind.None, 0);
        Check("ceza seviye tabaninda durur (95)", r.GetXp(s, SkillTreeIds.Cadence) == 95 && r.GetLevel(s, SkillTreeIds.Cadence) == 1);
        rep = L.BuildReport();
        Check("nominal 6, gercek 5", SkStat(rep, SkillTreeIds.Cadence).nominalPenalty == 6 && SkStat(rep, SkillTreeIds.Cadence).actuallyLost == 5);
        // TierDown + TierCrash ayni olay
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        r.AddXp(s, SkillTreeIds.Overdrive, 50);
        long tr = ++skRoot;
        L.Handle(SkFact(CombatFactKind.TierDown, root: tr), SkillFormKind.None, 0);
        L.Handle(SkFact(CombatFactKind.TierCrash, root: tr), SkillFormKind.None, 0);
        Eq("TierDown + TierCrash ayni olay: toplam -8", 42, r.GetXp(s, SkillTreeIds.Overdrive));
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        r.AddXp(s, SkillTreeIds.Overdrive, 50);
        tr = ++skRoot;
        L.Handle(SkFact(CombatFactKind.TierCrash, root: tr), SkillFormKind.None, 0);
        L.Handle(SkFact(CombatFactKind.TierDown, root: tr), SkillFormKind.None, 0);
        Eq("TierCrash sonra TierDown: yine -8", 42, r.GetXp(s, SkillTreeIds.Overdrive));
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        r.AddXp(s, SkillTreeIds.Demon, 50);
        L.Handle(SkFact(CombatFactKind.ChainLost), SkillFormKind.Human, 0);
        Eq("Iblis cezasi Insan formunda uygulanmaz", 50, s.formPool.xp);
        L.Handle(SkFact(CombatFactKind.ChainLost), SkillFormKind.Demon, 0);
        Eq("Iblis cezasi Iblis formunda -3", 47, s.formPool.xp);
        // ceza tehdit kalitesinden bagimsiz
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        r.AddXp(s, SkillTreeIds.Parry, 50);
        L.Handle(SkFact(CombatFactKind.ClashLost, ThreatQuality.None), SkillFormKind.None, 0);
        Eq("ClashLost -4", 46, r.GetXp(s, SkillTreeIds.Parry));

        // dusman basina azalan getiri
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        List<int> gains = new List<int>();
        for (int i = 0; i < 20; i++)
        {
            int before = r.GetXp(s, SkillTreeIds.Dash);
            L.Handle(SkFact(CombatFactKind.Dodge, enemy: 5), SkillFormKind.None, 0);
            gains.Add(r.GetXp(s, SkillTreeIds.Dash) - before);
        }
        bool nonInc = true;
        for (int i = 1; i < gains.Count; i++) if (gains[i] > gains[i - 1]) nonInc = false;
        Check("ilk 5 olay tam deger", gains[0] == 10 && gains[4] == 10);
        Check("sonraki olaylar azalir", gains[6] < gains[5] && gains[10] < gains[6] && nonInc, string.Join(",", gains));
        Check("taban 3 (x0.3) altina inmez", gains[19] == 3, "son=" + gains[19]);
        // baska dusman sifirdan baslar
        int b4 = r.GetXp(s, SkillTreeIds.Dash);
        L.Handle(SkFact(CombatFactKind.Dodge, enemy: 6), SkillFormKind.None, 0);
        Eq("yeni dusman tam deger", 10, r.GetXp(s, SkillTreeIds.Dash) - b4);
        L.ResetEncounter();
        b4 = r.GetXp(s, SkillTreeIds.Dash);
        L.Handle(SkFact(CombatFactKind.Dodge, enemy: 5), SkillFormKind.None, 0);
        Eq("karsilasma sifirlaninca tam deger", 10, r.GetXp(s, SkillTreeIds.Dash) - b4);
        // boss muaf
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        bool bossFull = true;
        for (int i = 0; i < 30; i++)
        {
            int before = r.GetXp(s, SkillTreeIds.Dash);
            L.Handle(SkFact(CombatFactKind.Dodge, ThreatQuality.Boss, enemy: 9), SkillFormKind.None, 0);
            if (r.GetXp(s, SkillTreeIds.Dash) - before != 20) bossFull = false;
        }
        Check("boss'ta azalan getiri yok", bossFull);
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        bool miniFull = true;
        for (int i = 0; i < 20; i++)
        {
            int before = r.GetXp(s, SkillTreeIds.Parry);
            L.Handle(SkFact(CombatFactKind.Parry, ThreatQuality.MiniBoss, enemy: 3), SkillFormKind.None, 0);
            if (r.GetXp(s, SkillTreeIds.Parry) - before != 18) miniFull = false;
        }
        Check("mini boss'ta azalan getiri yok", miniFull);
        // ayni kok olay iki kez saydirilmaz
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        for (int i = 0; i < 5; i++) L.Handle(SkFact(CombatFactKind.Dodge, enemy: 8), SkillFormKind.None, 0);
        long shared = ++skRoot;
        L.Handle(SkFact(CombatFactKind.PerfectParry, enemy: 8, root: shared), SkillFormKind.None, 0);   // 6. olay (ordinal 5): tam
        int bb = r.GetXp(s, SkillTreeIds.Parry);
        L.Handle(SkFact(CombatFactKind.Parry, enemy: 8, root: shared), SkillFormKind.None, 0);
        Eq("ayni kok ikinci olgu sayaci arttirmaz, XP eklemez", bb, r.GetXp(s, SkillTreeIds.Parry));

        // rapor
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        L.Handle(SkFact(CombatFactKind.Dodge), SkillFormKind.None, 0);
        L.Handle(SkFact(CombatFactKind.Dodge), SkillFormKind.None, 0);
        L.Handle(SkFact(CombatFactKind.DodgeFailed), SkillFormKind.None, 0);
        L.Handle(SkFact(CombatFactKind.HitLanded), SkillFormKind.None, 0);
        rep = L.BuildReport();
        TreeRunStats ds = SkStat(rep, SkillTreeIds.Dash);
        Check("rapor: brut 20, nominal 4, kayip 4, net 16", ds.grossPositive == 20 && ds.nominalPenalty == 4 && ds.actuallyLost == 4 && ds.net == 16, ds.grossPositive + "/" + ds.nominalPenalty + "/" + ds.actuallyLost + "/" + ds.net);
        Check("rapor: 2 basari, 1 basarisizlik, oran 2/3", ds.successCount == 2 && ds.failureCount == 1 && Math.Abs(ds.SuccessRate - 2f / 3f) < 1e-4f);
        int dodgeCount = 0, hitCount = 0;
        foreach (FactKindCount k in rep.kindCounts) { if (k.kind == CombatFactKind.Dodge) dodgeCount = k.count; if (k.kind == CombatFactKind.HitLanded) hitCount = k.count; }
        Check("ham sayaclar olgu turune gore", dodgeCount == 2 && hitCount == 1 && rep.kindCounts.Count == 3);
        Eq("rapor 6 agac satiri", 6, rep.trees.Count);
        // seviye atlama raporu
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        r.AddXp(s, SkillTreeIds.Cadence, 90);
        L.Handle(SkFact(CombatFactKind.PatternCompleted), SkillFormKind.None, 0);
        rep = L.BuildReport();
        Check("seviye atlama raporlanir", SkStat(rep, SkillTreeIds.Cadence).levelsGained == 1 && rep.totalLevelsGained == 1 && r.GetLevel(s, SkillTreeIds.Cadence) == 1);
        // olay bildirimi
        int events = 0; bool lvEvent = false;
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        L.OnXp += delegate (SkillXpEvent ev) { events++; if (ev.leveledUp) lvEvent = true; };
        r.AddXp(s, SkillTreeIds.Dash, 90);
        L.Handle(SkFact(CombatFactKind.Dodge), SkillFormKind.None, 0);
        Check("OnXp olayi ve seviye bayragi", events == 1 && lvEvent);
        // ResetRun
        L.ResetRun();
        rep = L.BuildReport();
        Check("ResetRun sayaçlari sifirlar, kalici XP'ye dokunmaz", rep.kindCounts.Count == 0 && SkStat(rep, SkillTreeIds.Dash).grossPositive == 0 && r.GetXp(s, SkillTreeIds.Dash) == 100);
        // azami seviyede XP verilemez ama brut yazilir
        s = SkState(25); L = new SkillXpLedger(s);
        L.Handle(SkFact(CombatFactKind.Dodge), SkillFormKind.None, 0);
        rep = L.BuildReport();
        Check("azami seviyede net 0, brut 10", SkStat(rep, SkillTreeIds.Dash).net == 0 && SkStat(rep, SkillTreeIds.Dash).grossPositive == 10);
    }
}
