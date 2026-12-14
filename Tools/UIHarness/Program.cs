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

        Console.WriteLine($"UIHarness: {pass} gecti, {fail} kaldi");
        return fail == 0 ? 0 : 1;
    }
}
