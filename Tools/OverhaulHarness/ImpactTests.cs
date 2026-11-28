using System;

// F4 darbe hissi saf kontrolleri: olgudan girdi, durdurma hedefi, zaman merdiveni, zoom siniri, yay, tavan.
public static partial class Program
{
    static void ImpactGroups()
    {
        Group("F4 ImpactDirector saf mantigi", ImAll);
    }

    private static ImpactInput ImHit(float w = 1f) { return new ImpactInput { weaponWeight = w, counterMultiplier = 1f }; }

    private static ImpactInput ImClash(CombatFactKind k)
    {
        ImpactInput x = ImHit();
        ImpactFacts.Merge(ref x, k);
        return x;
    }

    private static void ImAll()
    {
        ImpactRules r = new ImpactRules();

        // Olgudan girdi
        ImpactInput i = ImHit();
        Check("Parry olgusu parry bayragini acar", ImpactFacts.Merge(ref i, CombatFactKind.Parry) && i.parry && !i.perfectParry);
        ImpactInput pp = ImHit(); ImpactFacts.Merge(ref pp, CombatFactKind.PerfectParry);
        Check("Mukemmel Parry siradan Parry den siddetli", ImpactMath.Intensity(pp) > ImpactMath.Intensity(i));
        Check("Siradan Parry Normal sinif", ImpactMath.Plan(r, i).cls == ImpactClass.Normal);
        Check("Mukemmel Parry Agir sinif", ImpactMath.Plan(r, pp).cls == ImpactClass.Heavy);
        float ppStop = ImpactMath.Plan(r, pp).hitstopSeconds;
        Check("Mukemmel Parry duraklamasi 40-70 ms icinde", ppStop >= 0.04f && ppStop <= 0.07f + 1e-4f, "sn=" + ppStop);
        ImpactInput c = ImClash(CombatFactKind.ClashOverwhelm);
        Check("Ezici Clash bandi isler", c.isClash && c.clash == ClashBand.Overwhelm);
        Check("Ezici Clash Even den siddetli", ImpactMath.Intensity(c) > ImpactMath.Intensity(ImClash(CombatFactKind.ClashEven)));
        Check("Ilgisiz olgu reddedilir", !ImpactFacts.Relevant(CombatFactKind.TierUp) && !ImpactFacts.Relevant(CombatFactKind.Dodge)
            && !ImpactFacts.Relevant(CombatFactKind.DamageTaken));
        ImpactInput k = ImHit(); ImpactFacts.Merge(ref k, CombatFactKind.Execution);
        Check("Infaz olgusu Infaz sinifi", ImpactMath.Plan(r, k).cls == ImpactClass.Execution);
        ImpactInput s = ImHit(); ImpactFacts.Merge(ref s, CombatFactKind.GuardBroken); ImpactFacts.Merge(ref s, CombatFactKind.Kill);
        Check("Gard kirma ve oldurme tek girdide birlesir", s.guardBreak && s.kill);
        ImpactInput wf = ImHit(); wf.whiff = true;
        Check("Iska hicbir plan uretmez", ImpactMath.Plan(r, wf).cls == ImpactClass.None);

        // Durdurma hedefi
        float now = 10f;
        Check("Hafif ve Normal yerel", ImpactCameraMath.TargetFor(ImpactClass.Light, now, -99f, 0.09f) == StopTarget.Local
            && ImpactCameraMath.TargetFor(ImpactClass.Normal, now, -99f, 0.09f) == StopTarget.Local);
        Check("Agir dunya", ImpactCameraMath.TargetFor(ImpactClass.Heavy, now, -99f, 0.09f) == StopTarget.World);
        Check("Arka arkaya dunya duraklamasi yerele duser", ImpactCameraMath.TargetFor(ImpactClass.Heavy, now, now - 0.03f, 0.09f) == StopTarget.Local);
        Check("Infaz aralikta da dunya", ImpactCameraMath.TargetFor(ImpactClass.Execution, now, now - 0.01f, 0.09f) == StopTarget.World);

        // Zaman merdiveni
        TimeStage[] st = new TimeStage[4];
        ImpactPlan sp = new ImpactPlan { cls = ImpactClass.Special, hitstopSeconds = 0.1f, slowMotion = true, intensity = 0.9f };
        int n = ImpactCameraMath.BuildTimeStages(r, sp, StopTarget.World, 1f, 1f, st);
        Eq("Ozel dunya: durak ve 2 yavas asama", 3, n);
        Check("Merdiven olcekleri yukselir ve 1 e varmaz", st[0].scale < st[1].scale && st[1].scale < st[2].scale && st[2].scale < 1f);
        Check("Merdiven sureleri artar", st[0].seconds < st[1].seconds && st[1].seconds < st[2].seconds);
        Check("Siradan toplam gercek sure tavani icinde", ImpactCameraMath.TotalSeconds(st, n) <= r.maxOrdinaryRealMs / 1000f + 1e-4f);
        Eq("Yerel hedefte dunya duraklamasi yok", 2, ImpactCameraMath.BuildTimeStages(r, sp, StopTarget.Local, 1f, 1f, st));
        Eq("Sinematik 0: yavas cekim yok, durak var", 1, ImpactCameraMath.BuildTimeStages(r, sp, StopTarget.World, 1f, 0f, st));
        Eq("Duraklama gucu 0: hicbir sey yok", 0, ImpactCameraMath.BuildTimeStages(r, sp, StopTarget.World, 0f, 1f, st));
        ImpactCameraMath.BuildTimeStages(r, sp, StopTarget.World, 1f, 0.5f, st);
        NearEq("Sinematik yariya inince yavas cekim daha sig", 1f - (1f - r.slowMotionScale) * 0.5f, st[1].scale);
        ImpactPlan ex = new ImpactPlan { cls = ImpactClass.Execution, hitstopSeconds = 0.15f, slowMotion = true };
        ImpactCameraMath.BuildTimeStages(r, ex, StopTarget.World, 1f, 1f, st);
        Check("Infaz yavas cekimi daha uzun", st[2].seconds > 0.15f + r.slowMotionRealSeconds);

        // Sarsinti ve zoom
        Check("Sarsinti guc ve sure siddetle artar", ImpactCameraMath.ShakeStrength(r, 0.8f) > ImpactCameraMath.ShakeStrength(r, 0.3f)
            && ImpactCameraMath.ShakeSeconds(r, 0.8f) > ImpactCameraMath.ShakeSeconds(r, 0.3f));
        NearEq("Zoom carpani siddet ve sinematige bagli", 1f - r.zoomMaxIn * 0.5f, ImpactCameraMath.ZoomFactor(r, 1f, 0.5f));
        NearEq("Sinematik 0: zoom yok", 1f, ImpactCameraMath.ZoomFactor(r, 1f, 0f));
        // yari boyut 10x5, marj 0.72: x siniri 7.2, y siniri 3.6
        float[] py = { 0f, 0f };
        float[] px = { 0f, 4f };
        NearEq("Tehdit kadrajda: zoom serbest", 0.92f, ImpactCameraMath.SafeZoomFactor(0.92f, 0f, 0f, 10f, 5f, 0.72f, px, py, 2));
        float[] qx = { 0f, 6.8f };
        NearEq("Tehdit uzakta: zoom kisitlanir", 6.8f / 7.2f, ImpactCameraMath.SafeZoomFactor(0.92f, 0f, 0f, 10f, 5f, 0.72f, qx, py, 2));
        float[] ox = { 0f, 8f };
        NearEq("Tehdit zaten sinirin disinda: zoom yok", 1f, ImpactCameraMath.SafeZoomFactor(0.92f, 0f, 0f, 10f, 5f, 0.72f, ox, py, 2));
        float[] vx = { 0f, 0f };
        float[] vy = { 0f, 3.0f };
        NearEq("Dikey eksen de kisitlar", 3.0f / 3.6f, ImpactCameraMath.SafeZoomFactor(0.8f, 0f, 0f, 10f, 5f, 0.72f, vx, vy, 2));
        NearEq("Zoom istenmediyse 1", 1f, ImpactCameraMath.SafeZoomFactor(1f, 0f, 0f, 10f, 5f, 0.72f, px, py, 2));
        float z = 1f;
        for (int t = 0; t < 30; t++) z = ImpactCameraMath.StepZoom(z, 0.92f, 1f / 60f, r.zoomInRate, r.zoomOutRate);
        Check("Zoom girisi yarim saniyede hedefe varir", Math.Abs(z - 0.92f) < 0.005f);
        float zo = 0.92f;
        for (int t = 0; t < 12; t++) zo = ImpactCameraMath.StepZoom(zo, 1f, 1f / 60f, r.zoomInRate, r.zoomOutRate);
        Check("Zoom cikisi girisinden yavas", zo < 0.99f && zo > 0.92f);

        // Yay
        float v0 = ImpactCameraMath.KickVelocityForPeak(0.3f, r.impulseStiffness, r.impulseDamping);
        ImpactSpring sp2 = new ImpactSpring();
        sp2.Kick(1f, 0f, v0);
        float peak = 0f;
        for (int t = 0; t < 120; t++) { sp2.Step(1f / 120f, r.impulseStiffness, r.impulseDamping, 10f); if (Math.Abs(sp2.x) > peak) peak = Math.Abs(sp2.x); }
        Check("Yay tepe kaymasi istenene yakin", Math.Abs(peak - 0.3f) < 0.03f, "tepe=" + peak);
        for (int t = 0; t < 240; t++) sp2.Step(1f / 120f, r.impulseStiffness, r.impulseDamping, 10f);
        Check("Yay uc saniyede durulur", Math.Abs(sp2.x) < 0.01f && Math.Abs(sp2.vx) < 0.05f);
        ImpactSpring big = new ImpactSpring();
        big.Kick(0f, 1f, 500f);
        big.Step(0.05f, r.impulseStiffness, r.impulseDamping, r.impulseMaxOffset);
        Check("Yay en buyuk kaymayi asmaz", Math.Abs(big.y) <= r.impulseMaxOffset + 1e-4f);

        // Sinirlayici: ayni saldiri icin ikiden fazla duraklama yok; yavas cekimler arasi aralik
        ImpactLimiter lim = new ImpactLimiter(r);
        ImpactInput heavy = ImHit(1.35f); heavy.heavyAttack = true; heavy.accent = true; heavy.tempoTier = 3;
        int stops = 0;
        for (int t = 0; t < 5; t++)
            if (lim.Apply(ImpactMath.Plan(r, heavy), 77, 5f + t * 0.01f).hitstopSeconds > 0f) stops++;
        Eq("Bir saldirida en cok iki duraklama", 2, stops);
        ImpactLimiter lim2 = new ImpactLimiter(r);
        ImpactInput big2 = ImHit(1.35f); big2.heavyAttack = true; big2.accent = true; big2.signature = true; big2.tempoTier = 4;
        ImpactPlan p1 = lim2.Apply(ImpactMath.Plan(r, big2), 1, 20f);
        ImpactPlan p2 = lim2.Apply(ImpactMath.Plan(r, big2), 2, 20.3f);
        Check("Ilk yavas cekim var, 0.3 sn sonrakine izin yok", p1.slowMotion && !p2.slowMotion);
    }
}
