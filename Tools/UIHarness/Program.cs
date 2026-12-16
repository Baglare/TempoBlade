using System;
using System.Collections.Generic;

// UI-02 saf kurallari: tween nesli, iki asamali karar, kirilma butcesi, tooltip kapisi, terim baglantisi, bildirim kuyrugu,
// Turkce harf donusumu, kalp Can, olcek alternatifleri ve boss bari. Gercek kaynaklar yoluyla derlenir (bkz. run.sh).
public static class Program
{
    private static int pass, fail;

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) pass++; else fail++;
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (!ok && detail != null ? "  -> " + detail : ""));
    }

    private static void Eq<T>(string name, T expected, T actual) =>
        Check(name, EqualityComparer<T>.Default.Equals(expected, actual), "beklenen=" + expected + " gelen=" + actual);

    private static bool Near(float a, float b, float eps = 1e-4f) => Math.Abs(a - b) <= eps;

    public static int Main()
    {
        // Turkce buyuk/kucuk harf
        Eq("upper i/ı", "İKİ YARI", TurkishCase.Upper("iki yarı"));
        Eq("lower I/İ", "ışık işte", TurkishCase.Lower("IŞIK İŞTE"));
        foreach (char c in "İıŞşĞğÇçÖöÜü") Check("glyph " + c, TurkishCase.GlyphSet.IndexOf(c) >= 0);

        // Tween nesli: eski callback dusmeli
        var gen = new TweenGeneration();
        int a = gen.Begin(), b = gen.Begin();
        Check("tween eski jeton gecersiz", !gen.IsCurrent(a) && gen.IsCurrent(b));
        gen.Invalidate();
        Check("tween invalidate", !gen.IsCurrent(b));
        Check("tween 0 jetonu gecersiz", !gen.IsCurrent(0));

        // Iki asamali karar: tek commit, cift tik atlanamaz, aday degisirse onay sifirlanir
        var g = new CommitGuard(0.25f);
        Check("commit adaysiz onay yok", !g.Confirm("human", 0f));
        g.Choose("human", 1f);
        Check("commit cift tik atlanamaz", !g.Confirm("human", 1.05f));
        g.Choose("demon", 1.3f);
        Check("commit baska kimlik onaylanmaz", !g.Confirm("human", 2f));
        Check("commit aday degisince sure yeniden", !g.Confirm("demon", 1.4f));
        Check("commit onay", g.Confirm("demon", 1.6f));
        Check("commit tek sefer", !g.Confirm("demon", 3f) && !g.Choose("human", 3f));
        g.Cancel();
        Eq("commit karar sonrasi vazgec etkisiz", CommitStage.Committed, g.Stage);

        // Kirilma butcesi
        Check("savasta tavan II", Near(FractureBudget.Strength(FractureLevel.Cinematic, 1f, true, false), 0.4f));
        Check("ayar carpani", Near(FractureBudget.Strength(FractureLevel.Event, 0.5f, false, false), 0.35f));
        Check("azaltilmis hareket <= .25", FractureBudget.Strength(FractureLevel.Cinematic, 1f, false, true) <= 0.25f);
        Check("ayar 0 kipirdamaz", !FractureBudget.Animates(0f, false) && !FractureBudget.Animates(1f, true));
        var bud = new FractureBudget(3);
        int got = 0;
        for (int i = 0; i < 5; i++) if (bud.TryAcquire(FractureLevel.Event)) got++;
        Eq("eszamanli en fazla 3", 3, got);
        Check("ortam butceye girmez", bud.TryAcquire(FractureLevel.Ambient));
        bud.Release(FractureLevel.Event);
        Check("serbest birakinca yer acilir", bud.TryAcquire(FractureLevel.Event));
        FracturePhase ph;
        FractureBudget.Envelope(0.5f, out ph); Eq("egri zirve", FracturePhase.Peak, ph);
        Check("egri bitince 0", FractureBudget.Envelope(1f, out ph) == 0f && ph == FracturePhase.Done);

        // Tooltip kapisi
        var tg = new TooltipGate();
        tg.Enter("a", 0f, false);
        Check("tooltip gecikme dolmadan yok", tg.Step(0.2f, false, false) == null);
        Eq("tooltip 300 ms sonra", "a", tg.Step(0.31f, false, false));
        tg.Enter("b", 0.4f, true);
        Eq("tooltip icinde zincir yok", "a", tg.Step(1f, false, false));
        tg.Enter("b", 1f, false);
        Eq("tek etkin tooltip", "b", tg.Step(1.4f, false, false));
        Check("savasta panel disi kapanir", tg.Step(1.5f, true, false) == null);

        // Terim baglantisi (TempoPedia Mekanikler)
        string pid;
        Check("link ayristirma", TermLinkRules.TryParse("term:mekanik.parry", out pid) && pid == "mekanik.parry");
        Check("baska link terim degil", !TermLinkRules.TryParse("url:x", out pid));
        TermInfo ti;
        Check("acik terim cozulur", TermLinkRules.Resolve("mekanik.parry", TempoPediaCatalog.Get, p => true, out ti) && !ti.locked && ti.title == "Parry");
        Check("kapali terim spoiler vermez", TermLinkRules.Resolve("mekanik.kusursuz", TempoPediaCatalog.Get, p => false, out ti)
            && ti.locked && ti.title == TermLinkRules.LockedTitle);
        Check("bilinmeyen terim yok", !TermLinkRules.Resolve("yok.boyle", TempoPediaCatalog.Get, p => true, out ti));

        // Bildirim kuyrugu
        var q = new ToastQueue(2);
        q.Push("k1", "a"); q.Push("k2", "b"); q.Push("k3", "c"); q.Push("k1", "a2");
        q.Step(0f);
        Eq("toast en fazla 2 gorunur", 2, q.Visible.Count);
        Eq("toast ayni anahtar birlesir", 2, q.Visible[0].count);
        q.Step(4.1f);
        Check("toast sure dolunca sira ilerler", q.Visible.Count == 1 && q.Visible[0].key == "k3");

        // Kalp Can
        Eq("form Karma", HeartVariant.KarmaDual, HeartHealthRules.VariantFor(0));
        Eq("form Insan", HeartVariant.HumanBlack, HeartHealthRules.VariantFor(1));
        Eq("form Iblis", HeartVariant.DemonCrimson, HeartHealthRules.VariantFor(2));
        Eq("can 0.4 sifir gostermez", 1, HeartHealthRules.DisplayValue(0.4f, 100f));
        Eq("can etiketi", "Can 78 / 100", HeartHealthRules.Label(77.2f, 100f));
        Check("doluluk sinirli", HeartHealthRules.Fill01(150f, 100f) == 1f && HeartHealthRules.Fill01(5f, 0f) == 0f);
        Check("nabiz dusuk canda hizli", HeartHealthRules.BeatRate(0.1f) > HeartHealthRules.BeatRate(1f));
        Check("hasar/iyilesme", HeartHealthRules.IsDamage(10f, 8f) == true && HeartHealthRules.IsDamage(8f, 10f) == false && HeartHealthRules.IsDamage(5f, 5f) == null);

        // Can-Tempo olcekleri
        Check("A kalp madalyonun ~%86si (UI-03 buyutme)", Math.Abs(HudScalePreset.Balanced.HeartToMedalRatio - 0.86f) < 0.05f);
        Check("B kalp >= madalyon", HudScalePreset.HealthForward.HeartToMedalRatio >= 1f);
        Eq("bilinmeyen olcek A", "A", HudScalePreset.ById("Z").id);

        // Boss bari
        Check("normal savasta bar yok", !BossBarRules.Visible(false, false, false));
        Check("giris senaryosunda bar yok", !BossBarRules.Visible(true, false, true));
        Check("olu boss bar yok", !BossBarRules.Visible(true, true, false));
        Check("boss savasinda bar var", BossBarRules.Visible(true, false, false));
        Eq("tek faz elmas yok", 0, BossBarRules.DiamondCount(1));
        Eq("faz etiketi", "Faz II / III", BossBarRules.PhaseLabel(1, 3));
        Eq("faz elmasi gecildi", PhaseDiamond.Cleared, BossBarRules.Diamond(0, 1));
        Eq("faz gecis duyurusu", "Faz II — Yeni Biçim", BossBarRules.TransitionLabel(1));
        float hold;
        Check("hasar izi bekler", BossBarRules.Trail(0.8f, 0.5f, 0.1f, 0.3f, out hold) == 0.8f && hold < 0.3f);
        Check("iyilesmede iz hemen", BossBarRules.Trail(0.5f, 0.7f, 0.1f, 0.3f, out hold) == 0.7f);

        // UI-02B · Can dolgusu ton haritasi (Astra P4)
        HealthFillRamp.Evaluate(0, out float r0, out float g0, out float b0);
        Check("ton 0 → #1F060F", Near(r0, 0x1F / 255f) && Near(g0, 0x06 / 255f) && Near(b0, 0x0F / 255f));
        HealthFillRamp.Evaluate(190, out float r1, out _, out _);
        Check("ton 190 → #AF111F", Near(r1, 0xAF / 255f));
        HealthFillRamp.Evaluate(255, out float r2, out float g2, out _);
        Check("ton 255 → #E66559", Near(r2, 0xE6 / 255f) && Near(g2, 0x65 / 255f));
        HealthFillRamp.Evaluate(125, out float rm, out _, out _);
        Check("ton arasi dogrusal", rm > 0x48 / 255f && rm < 0x87 / 255f);

        // UI-02B · P19 forma bagli Tempo HUD
        Check("form yonu A/B/C", TempoMeterV2Rules.Direction(0) == 'a' && TempoMeterV2Rules.Direction(1) == 'b' && TempoMeterV2Rules.Direction(2) == 'c');
        Check("Insan T3 gumus kanat", TempoMeterV2Rules.Shows(1, 3, TempoV2Part.Wing) && !TempoMeterV2Rules.Shows(1, 2, TempoV2Part.Wing));
        Check("Insan T0-T1 kirik boynuz, T2 tepe", TempoMeterV2Rules.Shows(1, 1, TempoV2Part.Stump) && !TempoMeterV2Rules.Shows(1, 2, TempoV2Part.Stump)
            && TempoMeterV2Rules.Shows(1, 2, TempoV2Part.Crest) && !TempoMeterV2Rules.Shows(1, 1, TempoV2Part.Crest));
        Check("Insan fazladan tas cizmez", !TempoMeterV2Rules.Shows(1, 2, TempoV2Part.Point) && TempoMeterV2Rules.Shows(0, 2, TempoV2Part.Point));
        Check("Karma T2 boynuz, T3 kanat+kakma", TempoMeterV2Rules.Shows(0, 2, TempoV2Part.Crest) && !TempoMeterV2Rules.Shows(0, 1, TempoV2Part.Crest)
            && TempoMeterV2Rules.Shows(0, 3, TempoV2Part.Wing) && TempoMeterV2Rules.Shows(0, 3, TempoV2Part.Inlay) && !TempoMeterV2Rules.Shows(0, 2, TempoV2Part.Inlay));
        Check("Iblis tepe hep, kanat T1, damar T2", TempoMeterV2Rules.Shows(2, 0, TempoV2Part.Crest) && TempoMeterV2Rules.Shows(2, 1, TempoV2Part.Wing)
            && !TempoMeterV2Rules.Shows(2, 0, TempoV2Part.Wing) && TempoMeterV2Rules.Shows(2, 2, TempoV2Part.Inlay) && !TempoMeterV2Rules.Shows(2, 1, TempoV2Part.Inlay));
        Check("T4 tutulma: hale var, corona yok", TempoMeterV2Rules.Shows(0, 4, TempoV2Part.Eclipse) && !TempoMeterV2Rules.Shows(0, 4, TempoV2Part.Corona)
            && !TempoMeterV2Rules.Shows(0, 3, TempoV2Part.Eclipse));
        Check("taskin bosken sahte dolum yok", !TempoMeterV2Rules.ShowOverflow(0f, 3) && TempoMeterV2Rules.ShowOverflow(0.01f, 2) && TempoMeterV2Rules.ShowOverflow(0f, 4));
        Eq("T4 rakam 3", 3, TempoMeterV2Rules.Digit(3));
        Check("tas x gercek esikte", Near(TempoMeterV2Rules.StoneX(0.4f), 376f) && Near(TempoMeterV2Rules.StoneX(0.9f), 581f));
        Check("tas yanma", TempoMeterV2Rules.StoneLit(0, 1) && !TempoMeterV2Rules.StoneLit(1, 1));
        Check("centik adimi", Near(TempoMeterV2Rules.NotchXAt(11), 592f));
        float[] src = TempoMeterV2Rules.HumanFrameAnchors(0.4f, 0.7f, 0.9f, out float[] dst);
        Check("B cerceve: madalyon ve uc yerinde", Near(TempoMeterV2Rules.MapX(300f, src, dst), 300f) && Near(TempoMeterV2Rules.MapX(1300f, src, dst), 1300f));
        Check("B cerceve: ornek tas gercek esige", Near(TempoMeterV2Rules.MapX(703f, src, dst), 424f + 820f * 0.4f));
        TempoMeterV2Rules.HumanFrameAnchors(0.7f, 0.4f, 0.9f, out float[] bad);
        Check("B cerceve: bozuk esikte ornek konum", Near(bad[2], 703f, 0.5f) && Near(bad[4], 1162f, 0.5f));
        Check("dolum T3 en parlak", TempoMeterV2Rules.FillBrightness(3) > TempoMeterV2Rules.FillBrightness(2) && TempoMeterV2Rules.FillBrightness(4) < TempoMeterV2Rules.FillBrightness(3));
        float fade = 0f;
        for (int i = 0; i < 3; i++) fade = TempoMeterV2Rules.StepAlpha(fade, true, 0.05f, 0.2f, false);
        Check("gecis sabit hizla", Near(fade, 0.75f) && TempoMeterV2Rules.StepAlpha(0.3f, false, 0.01f, 0.2f, true) == 0f);
        Check("kanat acilimi", Near(TempoMeterV2Rules.WingUnfold(0f), 0.55f) && Near(TempoMeterV2Rules.WingUnfold(1f), 1f));

        Ui03();

        Console.WriteLine($"UIHarness: {pass} gecti, {fail} kaldi");
        return fail == 0 ? 0 : 1;
    }
    // ================================================================ UI-03
    private static void Ui03()
    {
        // HUD mesaj onceligi: Uyari > Odul > Ogretici; kesilen mesaj kaybolmaz; esit sinif kesmez; ayni kimlik yigilmaz.
        var q = new HudMessageQueue();
        q.Post("tut", HudMessageKind.Tutorial, "ogretici", 5f, 0f);
        q.Tick(0f);
        Check("mesaj: ogretici gorunur", q.HasCurrent && q.Current.id == "tut");
        q.Post("rew", HudMessageKind.Reward, "odul", 2f, 1f);
        q.Tick(1f);
        Check("mesaj: odul ogreticiyi keser", q.Current.id == "rew" && q.PendingCount == 1);
        q.Post("rew2", HudMessageKind.Reward, "odul2", 2f, 1.5f);
        q.Tick(1.5f);
        Check("mesaj: esit sinif kesmez", q.Current.id == "rew");
        q.Post("rew2", HudMessageKind.Reward, "odul2b", 2f, 1.6f);
        Check("mesaj: ayni kimlik yigilmaz", q.PendingCount == 2);
        q.Tick(3.1f);
        Check("mesaj: sirada odul2", q.Current.id == "rew2" && q.Current.text == "odul2b");
        q.Tick(5.2f);
        Check("mesaj: kesilen ogretici geri doner", q.HasCurrent && q.Current.id == "tut" && q.Current.remaining > 3.5f);
        q.Post("warn", HudMessageKind.Warning, "uyari", 1f, 5.3f);
        q.Tick(5.3f);
        Check("mesaj: uyari her seyi keser", q.Current.kind == HudMessageKind.Warning);

        // S10 toplu alim: ya hepsi ya hicbiri
        var rules = new SkillTreeRules();
        var s = new SkillTreeSaveState();
        s.Ensure();
        foreach (var e in s.trees) if (e.treeId == SkillTreeIds.Dash) e.level = 25;
        var free = new List<string>();
        foreach (PerkDef d in PerkCatalog.ForTree(SkillTreeIds.Dash))
            if (free.Count < 2 && rules.CanUnlock(s, d.id, SkillFormKind.None, true) == UnlockReason.Ok) free.Add(d.id);
        Check("S10: test icin iki perk bulundu", free.Count == 2);
        string fp = s.Fingerprint();
        var o = rules.UnlockBatch(s, free, SkillFormKind.None, false, fp, out var bought, out _);
        Check("S10: Hub disi harcamaz", o == SkillTreeRules.BatchOutcome.NotEditable && s.Fingerprint() == fp);
        rules.Unlock(s, free[0], SkillFormKind.None, true); // durum onay penceresinden sonra degisti
        string changedFp = s.Fingerprint();
        o = rules.UnlockBatch(s, free, SkillFormKind.None, true, fp, out bought, out _);
        Check("S10: durum degisti -> Changed, harcama yok", o == SkillTreeRules.BatchOutcome.Changed && bought.Count == 0 && s.Fingerprint() == changedFp);
        o = rules.UnlockBatch(s, free, SkillFormKind.None, true, changedFp, out bought, out _);
        Check("S10: gecerli plan -> Ok", o == SkillTreeRules.BatchOutcome.Ok && bought.Count == 1 && s.Book(SkillTreeIds.Dash).Has(free[1]));

        var poor = new SkillTreeSaveState();
        poor.Ensure();
        foreach (var e in poor.trees) if (e.treeId == SkillTreeIds.Parry) e.level = 1;
        var many = new List<string>();
        foreach (PerkDef d in PerkCatalog.ForTree(SkillTreeIds.Parry)) many.Add(d.id);
        string poorFp = poor.Fingerprint();
        o = rules.UnlockBatch(poor, many, SkillFormKind.None, true, poorFp, out bought, out _);
        Check("S10: yetersiz puan -> Invalid, kismi alim yok", o == SkillTreeRules.BatchOutcome.Invalid && bought.Count == 0 && poor.Fingerprint() == poorFp);

        var draft = new SkillPlanDraft();
        draft.Record("dash", new[] { "a" });
        draft.Record("dash", new[] { "a", "b" });
        Check("S10 taslak: geri al son durumu verir", draft.TryUndo(out string tr, out string[] pl) && tr == "dash" && pl.Length == 2 && draft.Count == 1);

        // Heybe arama ve siralama
        var bag = new[]
        {
            new InventoryListRules.Entry { id = "a", name = "Kıvılcım Tozu", count = 3, rarity = 1, category = 2 },
            new InventoryListRules.Entry { id = "b", name = "Örs Parçası", count = 9, rarity = 0, category = 0 },
            new InventoryListRules.Entry { id = "c", name = "Işık Teli", count = 0, rarity = 3, category = 0 },
        };
        Check("heybe: Turkce katlama", InventoryListRules.Fold(" IŞIK ") == "isik");
        Check("heybe: arama", InventoryListRules.Apply(bag, "KIV", InventoryListRules.Sort.Name).Count == 1);
        var byCount = InventoryListRules.Apply(bag, "", InventoryListRules.Sort.Count);
        Check("heybe: sifir adet yok, adede gore", byCount.Count == 2 && byCount[0].id == "b");

        // Kontroller: baglama ayrisimi
        SettingsControlRules.ParseBinding("<Keyboard>/e", out string kc, out string mb);
        Check("kontrol: klavye", kc == "e" && mb == null);
        SettingsControlRules.ParseBinding("<Mouse>/rightButton", out kc, out mb);
        Check("kontrol: fare", kc == null && mb == "rightButton");
        SettingsControlRules.ParseBinding("<Gamepad>/buttonSouth", out kc, out mb);
        Check("kontrol: gamepad gosterilmez", kc == null && mb == null);

        // Kalici ikon kimlikleri
        Check("ikon: P7 Es", UIIconIds.Action(ComboNote.Es) == "p7_action_es" && UIIconIds.Action(ComboNote.Atilma) == "p7_action_atilma");
        Check("ikon: P12 muhur", UIIconIds.Seal(SkillTreeIds.Overdrive) == "p12_seal_overdrive");
        Check("ikon: kimlik temizligi", UIIconIds.Item("ors parcasi-2") == "p5_item_ors_parcasi_2");

        // UI-04: TempoPedia arama spoiler vermez; yazilmamis satir aramada eslesmez
        var book = new TempoPediaSaveState();
        book.Ensure();
        PediaPage shut = null, er = TempoPediaCatalog.Get("dusman.Enemy_Melee");
        foreach (PediaPage p in TempoPediaCatalog.Pages) if (shut == null && p != er && !PediaRules.PageOpen(p, book)) shut = p;
        PediaTuning tune = PediaTuning.Default;
        Check("pedia: sorgusuz listede iz kalir", PediaListRules.Listed(shut, "", false, book, tune));
        Check("pedia: yasanmamis sayfa aramayla bulunmaz", !PediaListRules.Listed(shut, shut.title, false, book, tune) && !PediaListRules.Listed(shut, "", true, book, tune));
        book.SetFlag(PediaRules.SeenFlag("Enemy_Melee"));
        Check("pedia: yasanan sayfa adiyla bulunur", PediaListRules.Listed(er, " " + er.title.ToUpperInvariant() + " ", false, book, tune));
        PediaLine closed = null;
        foreach (PediaLine l in er.lines) if (closed == null && !PediaRules.LineOpen(er, l, book, tune)) closed = l;
        Check("pedia: yazilmamis satir aranmaz", closed != null && !PediaListRules.Listed(er, closed.text, false, book, tune));

        // UI-04: Nabiz taslagi ve plak onayi
        PulseTokenId[] ra = { PulseTokenId.Es, PulseTokenId.Kivilcim }, rb = { PulseTokenId.Kivilcim, PulseTokenId.Es };
        Check("nabiz: taslak esitligi siraya bakar", NabizDraftRules.Same(ra, new[] { PulseTokenId.Es, PulseTokenId.Kivilcim }) && !NabizDraftRules.Same(ra, rb));
        Check("nabiz: plak ilk istekte harcanmaz, onay devredilmez", !NabizDraftRules.PlakConfirmed(null, PulseTokenId.Kivilcim)
            && NabizDraftRules.PlakConfirmed(PulseTokenId.Kivilcim, PulseTokenId.Kivilcim) && !NabizDraftRules.PlakConfirmed(PulseTokenId.Es, PulseTokenId.Kivilcim));
        NabizDraftRules.SlotAt(0, 4, 100f, out float s0x, out float s0y);
        NabizDraftRules.SlotAt(1, 4, 100f, out float s1x, out float s1y);
        Check("nabiz: ilk yuva tepede, saat yonu", Math.Abs(s0x) < 0.01f && s0y > 99f && s1x > 99f && Math.Abs(s1y) < 0.01f);

        // UI-04: rapor gorselleri, kapi akisi, K60 esikleri, K63
        Check("yanki: gorsel forma ve sonuca gore", YankiArtRules.Hero(true, "human") == "p38_victory_human" && YankiArtRules.Hero(false, null) == "p38_death_karma" && YankiArtRules.Style(null) == null);
        Check("yanki: hata cubugu en siga gore", Near(YankiArtRules.MistakeBar(2, 4), 0.5f) && YankiArtRules.MistakeBar(1, 0) == 0f);
        bool flow = true;
        for (int k = -1; k < 4; k++) for (int i = 0; i < 400; i++) { float f = SealFlowRules.Sample(k, i % 20 / 10f - 1f, i / 400f, i * 0.07f); flow &= f >= 0f && f <= 1f; }
        Check("kapi: akis 0..1", flow);
        Check("K60: esikler", DonanSaniyeRules.LearnThreshold(DonanSaniyeRules.Get(DonanSaniyeRules.Er)) == 3 && DonanSaniyeRules.LearnThreshold(DonanSaniyeRules.Get(DonanSaniyeRules.Kizil)) == 2);
        Check("K63: yalniz kendi yankisi", PediaRules.TrialFactCounts(new[] { 5 }, new[] { 9 }, 5, 0) && !PediaRules.TrialFactCounts(new[] { 5 }, new[] { 9 }, 9, 0));

        // UI-04R: yan duvar kemeri, kapi karti yerlesimi
        bool front = SealFacingRules.Turn(0f, -1f, out float fx, out float fz, out float sh);
        bool diag = SealFacingRules.Turn(0.7071068f, -0.7071068f, out float dx, out float dz, out _);
        Check("kemer: arka ve capraz duvar ayni kalir", !front && fx == 0f && fz == -1f && sh == 0f && !diag && dx == 0.7071068f && dz == -0.7071068f);
        bool east = SealFacingRules.Turn(-1f, 0f, out float ex, out float ez, out float es);
        bool west = SealFacingRules.Turn(1f, 0f, out float wx, out float wz, out float ws);
        Check("kemer: yan duvar 45 dereceye doner, iki yan simetrik", east && west && Near(ex, -0.7071f) && Near(ez, -0.7071f) && Near(wx, 0.7071f) && Near(wz, ez) && Near(es, ws));
        Check("kemer: duvara gomulmez, az kayar", es > 0.5f && es < 0.9f, es.ToString());
        var none = new System.Collections.Generic.List<UiBox>();
        var noW = new System.Collections.Generic.List<float>();
        bool clear = true, inside = true;
        for (int ax = 0; ax <= 1640; ax += 82)
            for (int ay = 300; ay <= 700; ay += 100)
            {
                var arch = new UiBox(ax, ay, 280f, 1080f - ay);
                var hero = new UiBox(ax + 90f, ay - 170f, 100f, 200f);
                DoorCardRules.Place(560f, 250f, 1920f, 1080f, arch, hero, none, noW, -1, out float cx, out float cy);
                var card = new UiBox(cx, cy, 560f, 250f);
                clear &= card.Overlap(arch) == 0f && card.Overlap(hero) == 0f;
                inside &= cx >= 24f && cy >= 24f && card.Right <= 1896f && card.Top <= 1056f;
            }
        Check("kapi karti: kemeri ve oyuncuyu ortmez", clear);
        Check("kapi karti: ekranin icinde", inside);
        var mid = new UiBox(820f, 500f, 280f, 580f);
        var man = new UiBox(910f, 330f, 100f, 200f);
        int spot = DoorCardRules.Place(560f, 250f, 1920f, 1080f, mid, man, none, noW, -1, out _, out _);
        bool steady = true;
        for (int i = -6; i <= 6; i++) steady &= DoorCardRules.Place(560f, 250f, 1920f, 1080f, new UiBox(820f + i * 5f, 500f, 280f, 580f), man, none, noW, spot, out _, out _) == spot;
        Check("kapi karti: kucuk kamera hareketinde yan degistirmez", steady);

        // UI-07: uzak kapi yazisi HUD'a, yoldas kartina ve obur yazilara degmez (dort oranin tuval boyu)
        bool labelOk = true, labelShown = true;
        foreach (var full in new[] { (1920f, 1080f), (2217f, 935f), (1821f, 1138f), (1610f, 1288f) })
            for (int lx = 24; lx <= (int)full.Item1 - 324; lx += 60)
                for (int ly = 24; ly <= (int)full.Item2 - 96; ly += 48)
                {
                    var hud = new System.Collections.Generic.List<UiBox> { new UiBox(0f, full.Item2 - 230f, 440f, 230f),
                        new UiBox(440f * full.Item1 / 1920f, 0f, 1310f * full.Item1 / 1920f, 190f), new UiBox(24f, full.Item2 * 0.5f + 4f, 560f, 112f) };
                    for (int n = 0; n < 3; n++)
                    {
                        var want = new UiBox(lx + n * 20f > full.Item1 - 324f ? full.Item1 - 324f : lx + n * 20f, ly, 300f, 72f);
                        bool put = DoorLabelRules.Place(want, full.Item1, full.Item2, hud, 0f, 0f, out float mx, out float my);
                        labelShown &= put;
                        var at = new UiBox(want.x + mx, want.y + my, 300f, 72f);
                        foreach (UiBox h in hud) labelOk &= at.Overlap(h) == 0f;
                        labelOk &= at.x >= 0f && at.y >= 0f && at.Right <= full.Item1 && at.Top <= full.Item2;
                        hud.Add(at);
                    }
                }
        Check("kapi yazisi: dort oranda HUD'a ve birbirine degmez", labelOk);
        Check("kapi yazisi: yer varken gizlenmez", labelShown);
        Check("kapi yazisi: engel yoksa yerinde kalir", DoorLabelRules.Place(new UiBox(900f, 600f, 200f, 72f), 1920f, 1080f, none, 0f, 0f, out float zx, out float zy) && zx == 0f && zy == 0f);

        // UI-05: aile, sonlar, tek seferlik karar, egitim elmasi, Olcu karti
        Check("hikaye: romantik secim once gelir", HikayeRules.Aile(true, true, true) == DiyalogAilesi.Romantik && HikayeRules.Aile(true, false, false) == DiyalogAilesi.Gundelik
            && HikayeRules.Aile(false, true, false) == DiyalogAilesi.Altin && HikayeRules.Aile(false, false, false) == DiyalogAilesi.Gumus);
        Check("hikaye: dort son dort ayri levha", HikayeRules.SonLevhasi(false, true) == "p46_kimsenin_cocugu" && HikayeRules.SonLevhasi(false, false) == "p46_secilmis_yol"
            && HikayeRules.SonLevhasi(true, true) == "p46_kimsenin_silahi" && HikayeRules.SonLevhasi(true, false) == "p46_varis");
        var kr = new HikayeKarari();
        Check("karar: adaysiz onay ve vazgec bos", kr.Onayla(0f) == -1 && !kr.Vazgec() && kr.Aday == -1);
        Check("karar: aday karar degildir, vazgec dusurur", kr.Sec(0, 1f) && kr.Aday == 0 && !kr.Verildi && kr.Vazgec() && kr.Onayla(2f) == -1);
        Check("karar: aday degisir, bir kez uygulanir", kr.Sec(0, 3f) && kr.Sec(1, 3f) && kr.Onayla(3f) == 1 && kr.Onayla(3f) == -1 && !kr.Sec(0, 4f) && !kr.Vazgec() && kr.Verildi);
        Check("ayaz: ogrenme ile simdiki form ayri", HikayeRules.Elmas(0, 2, 3) == FormElmasi.Ogrenildi && HikayeRules.Elmas(2, 2, 3) == FormElmasi.SimdikiOgrenilmis
            && HikayeRules.Elmas(3, 3, 3) == FormElmasi.Simdiki && HikayeRules.Elmas(5, 3, 3) == FormElmasi.Bos && HikayeRules.Roman(7) == "VIII");
        Check("olcu: gercek katkilar, bos olan yazilmaz", HikayeRules.VurguDegerleri(1.6f, 2f, 0f, 0f, false) == "Hasar ×1,6 · Denge ×2" && HikayeRules.VurguDegerleri(1f, 1f, 0f, 0f, true) == "Gard kırar");
        Check("olcu: siradaki eylem ve tamam", HikayeRules.KalipIlerlemesi(1, new[] { "Savuştur", "Saldırı" }) == "1 / 2 · Sıradaki eylem Saldırı"
            && HikayeRules.KalipIlerlemesi(2, new[] { "Savuştur", "Saldırı" }) == "2 / 2 · Tamamlandı" && HikayeRules.KalipCumlesi(new[] { "Savuştur", "Saldırı" }) == "Önce Savuştur, sonra Saldırı.");

        // 5:4 boss bari Can/Tempo HUD'una degmez
        float sc = BossBarRules.FitScale(1610f, 432f, 920f);
        Check("boss bar 5:4 kuculur ve degmez", sc < 1f && 1610f * 0.5f - 920f * sc * 0.5f >= 432f + 15.9f);
        Check("boss bar 16:9 tam boy", Near(BossBarRules.FitScale(1920f, 432f, 920f), 1f));
    }
}

public enum PulseHeart { Demon = 0, Human = 1 }
public enum PulseTokenId { Es = 0, Kivilcim = 1 } // harness: UIIconIds.Pulse ve NabizDraftRules icin (PulseToken.cs Unity'ye bagli)
