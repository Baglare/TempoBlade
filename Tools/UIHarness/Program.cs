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
        Check("A kalp madalyonun ~%78i", Math.Abs(HudScalePreset.Balanced.HeartToMedalRatio - 0.78f) < 0.1f);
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

        Console.WriteLine($"UIHarness: {pass} gecti, {fail} kaldi");
        return fail == 0 ? 0 : 1;
    }
}
