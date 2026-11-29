using System;
using System.Collections.Generic;

// Ucuncu dis inceleme (Codex, bc2a7eb..be77ef5) bulgularinin saf koddaki duzeltmeleri. Numaralar inceleme maddeleridir.
public static partial class Program
{
    private static void ReviewFix3Groups()
    {
        Group("R1 toparlanma alt siniri tabana gore (butun kisaltmalar ust uste)", R1RecoveryFloorStacked);
        Group("R1 hazirlik alt siniri tabana gore (baglam carpani dahil)", R1WindupFloor);
        Group("R1 tek ortak hesap: kisaltilmis zaman cizgisi bile tabanin altinda gecis acmaz", R1SharedComputation);
        Group("R2 infaz etkin hasar evresini kesemez", R2FinisherGate);
        Group("R5 ertelenmis darbe ilgisiz dokunulmazlikla dusmez", R5DeferredAcceptance);
        Group("R7 isabet Tempo'su: perk payi ayri ve ikincil", R7HitTempoSplit);
        Group("R8 Hazne run durumu tek yerde", R8HazneRunState);
        Group("R9 perk yavaslatmasi taahhut edilmis saldiri hareketine islemez", R9MoveSpeedRules);
        Group("R10 Kizil Ahit zaferi ve can tavani", R10PactAndHealth);
        Group("R11 tutulan zoom gevseyebilir", R11ZoomRelax);
        Group("RT zaman olcegi geri yukleme kurali", RtTimeScale);
    }

    // Butun kisaltma kaynaklari: C03 (farkli tur -0.1), C22 tam yigin (5 x 0.024), C23 (-0.2), C26 (-0.35), C28 (-0.3),
    // Tempo/Virtuoz genel kayma (abartili -0.6), stat anahtari / D03 (Scaled), C27 ve O13 tekrarli ShortenRecovery.
    private static float AllCrossKindShift()
    {
        return PerkRegistry.C03WindowShift - PerkRegistry.C22MaxFlow * PerkRegistry.C22ShiftPerStack
            + PerkRegistry.C23Shift + PerkRegistry.C26Shift + PerkRegistry.C28ParryShift;
    }

    private static void R1RecoveryFloorStacked()
    {
        ActionRules rules = new ActionRules();
        const float baseWindup = 0.2f, active = 0.1f, baseRecovery = 0.5f;
        foreach (ActionKind into in new[] { ActionKind.Dash, ActionKind.Parry, ActionKind.BloodAccept, ActionKind.Attack })
        {
            ActionResolver a = new ActionResolver(rules);
            ActionDecision d = a.Request(ActionKind.Attack, 0f);
            Check("saldiri kabul (" + into + ")", d.Accepted);
            ActionSpec spec = ActionSpec.Make(ActionKind.Attack, baseWindup, active, baseRecovery)
                .Scaled(PerkRegistry.D03PostDashWindup * 0.3f, 0.05f, rules); // D03 + stat anahtarlari, abartili
            spec.crossKindWindowShift01 = AllCrossKindShift();
            spec.recoveryWindowShift01 = -0.6f;
            a.Begin(spec, d, 0f, 0f);

            float recStart = a.Hand.RecoveryStart;
            float floorAt = recStart + baseRecovery * rules.minRecovery01;
            // Etkin evrede ve toparlanmada tekrar tekrar kisalt / kaydir.
            float[] times = { recStart - 0.01f, recStart + 0.001f, recStart + 0.05f, recStart + 0.1f };
            foreach (float t in times)
            {
                a.ShortenRecovery(ActionKind.Attack, PerkRegistry.C27RecoveryCut, t);
                a.ShortenRecovery(ActionKind.Attack, PerkRegistry.O13RecoveryCut, t);
                a.ShiftWindows(ActionKind.Attack, -0.3f, PerkRegistry.C26Shift);
            }

            Check("hazirlik taban %60 altina inmez (" + into + ")", a.Hand.Spec.windup >= baseWindup * rules.minWindup01 - 1e-5f,
                "windup=" + a.Hand.Spec.windup);
            Check("eylem sonu taban alt sinirindan once degil (" + into + ")", a.Hand.EndTime >= floorAt - 1e-5f,
                "end=" + a.Hand.EndTime + " floor=" + floorAt);
            float earliest = a.EarliestLegal(into, recStart);
            Check("EarliestLegal taban alt sinirindan once degil (" + into + ")", earliest >= floorAt - 1e-5f,
                "earliest=" + earliest + " floor=" + floorAt);

            // Hazirlikta saldiridan vazgecme (windupCancelUntil01) ayri, bilincli bir kuraldir; olcum etkin evreden baslar.
            bool earlyLegal = false;
            for (float t = a.Hand.ActiveStart; t < floorAt - 1e-4f; t += 0.002f)
                if (a.Hand.CanTransitionTo(into, t, rules) && a.Hand.PhaseAt(t) != ActionPhase.None) earlyLegal = true;
            Check("alt sinirdan once hicbir anda gecis yok (" + into + ")", !earlyLegal);
            bool earlyAccepted = a.Evaluate(into, floorAt - 0.003f).Accepted;
            Check("cozucu alt sinirdan hemen once kabul etmez (" + into + ")", !earlyAccepted);
        }

        // Dash icin alt sinir tam esik: hemen sonrasinda yasal (asiri kisitlama da yok).
        ActionResolver b = new ActionResolver(rules);
        ActionDecision db = b.Request(ActionKind.Attack, 0f);
        ActionSpec sb = ActionSpec.Make(ActionKind.Attack, baseWindup, active, baseRecovery);
        sb.crossKindWindowShift01 = AllCrossKindShift();
        b.Begin(sb, db, 0f, 0f);
        float fb = b.Hand.RecoveryStart + baseRecovery * rules.minRecovery01;
        Check("tam kaymada Dash alt sinirdan hemen sonra yasal", b.Hand.CanTransitionTo(ActionKind.Dash, fb + 0.001f, rules));
        NearEq("EarliestLegal tam alt sinir", fb, b.EarliestLegal(ActionKind.Dash, b.Hand.RecoveryStart), 1e-4f);

        // Eski hata ornegi: C27 kapanisi (%65) + %35 oransal esik = tabanin %22.75'i. Simdi tabanin %35'i.
        ActionResolver c = new ActionResolver(rules);
        ActionDecision dc = c.Request(ActionKind.Attack, 0f);
        ActionSpec sc = ActionSpec.Make(ActionKind.Attack, baseWindup, active, baseRecovery);
        sc.crossKindWindowShift01 = PerkRegistry.C03WindowShift - PerkRegistry.C22MaxFlow * PerkRegistry.C22ShiftPerStack - 0.2f;
        c.Begin(sc, dc, 0f, 0f);
        c.ShortenRecovery(ActionKind.Attack, PerkRegistry.C27RecoveryCut, c.Hand.RecoveryStart);
        float bugAt = c.Hand.RecoveryStart + baseRecovery * 0.65f * rules.minRecovery01;
        Check("inceleme ornegi: %22.75'te Dash yok", !c.Hand.CanTransitionTo(ActionKind.Dash, bugAt + 0.001f, rules));
    }

    private static void R1WindupFloor()
    {
        ActionRules rules = new ActionRules { focusedStartMultiplier = 0.3f }; // asiri hizli odak baslangici
        ActionResolver a = new ActionResolver(rules);
        ActionDecision d = a.Request(ActionKind.Parry, 0f);
        Eq("odak baglami", ActionContext.Focused, d.context);
        a.Begin(ActionSpec.Make(ActionKind.Parry, 0.1f, 0.2f, 0.08f), d, 0f, 0f);
        Check("baglam carpani hazirligi taban %60 altina indiremez", a.Hand.Spec.windup >= 0.1f * rules.minWindup01 - 1e-5f,
            "windup=" + a.Hand.Spec.windup);

        ActionRules slow = new ActionRules { transitionStartMultiplier = 1.4f };
        ActionSpec s = ActionSpec.Make(ActionKind.Attack, 0.2f, 0.1f, 0.3f).Scaled(0.01f, 0.01f, slow);
        NearEq("Scaled hazirlik tabani", 0.2f * slow.minWindup01, s.windup, 1e-5f);
        NearEq("Scaled toparlanma tabani", 0.3f * slow.minRecovery01, s.recovery, 1e-5f);
        ActionSpec up = ActionSpec.Make(ActionKind.Attack, 0.2f, 0.1f, 0.3f).Scaled(1.5f, 1.5f, slow);
        NearEq("yavaslatma serbest (hazirlik)", 0.3f, up.windup, 1e-5f);
        NearEq("yavaslatma serbest (toparlanma)", 0.45f, up.recovery, 1e-5f);
    }

    private static void R1SharedComputation()
    {
        ActionRules rules = new ActionRules();
        ActionTimeline t = new ActionTimeline();
        ActionSpec s = ActionSpec.Make(ActionKind.Attack, 0.1f, 0.1f, 0.5f);
        s.recovery = 0.02f;                 // tabani 0.5 olan ama elle kisaltilmis bir spec (dis cagiran)
        s.crossKindWindowShift01 = -1f;
        t.Begin(s, ActionContext.Neutral, 0f, rules);
        float floorAt = t.RecoveryStart + 0.5f * rules.minRecovery01;
        Check("rules ile baslangic tabani geri yukler (eylem sonu)", t.EndTime >= floorAt - 1e-5f, "end=" + t.EndTime);
        Check("RecoveryLegalAt tabandan once degil", t.RecoveryLegalAt(ActionKind.Dash, rules) >= floorAt - 1e-5f);
        Check("CanTransitionTo ayni hesap", !t.CanTransitionTo(ActionKind.Dash, floorAt - 0.002f, rules));
        NearEq("EarliestLegal ayni hesap", t.RecoveryLegalAt(ActionKind.Dash, rules), t.EarliestLegal(ActionKind.Dash, t.ActiveStart + 0.01f, rules), 1e-5f);

        // rules verilmeden baslatilsa bile gecis ani tabanin altina inmez.
        ActionTimeline u = new ActionTimeline();
        u.Begin(s, ActionContext.Neutral, 0f);
        Check("ham baslangicta da gecis tabandan once yok", u.RecoveryLegalAt(ActionKind.Dash, rules) >= floorAt - 1e-5f);
    }

    private static void R2FinisherGate()
    {
        ActionRules rules = new ActionRules();
        ActionResolver a = new ActionResolver(rules);
        Check("bosken devralma yasal", a.CanScriptedTakeover(0f));
        ActionDecision d = a.Request(ActionKind.Attack, 0f);
        a.Begin(ActionSpec.Make(ActionKind.Attack, 0.2f, 0.3f, 0.4f), d, 0f, 0f);
        Check("hazirlikta devralma yasal (kesilir)", a.CanScriptedTakeover(0.1f));
        Check("etkin evrede devralma yok", !a.CanScriptedTakeover(0.3f));
        // Inceleme 4, madde 4: ilk yasal an toparlanma basi degil, mutlak toparlanma tabani (ReviewFix4Tests ayrintili).
        NearEq("etkin evrede ilk yasal an toparlanma tabani", a.Hand.RecoveryFloorAt(rules), a.ScriptedTakeoverLegalAt(0.3f), 1e-5f);
        Check("toparlanma tabanindan sonra devralma yasal", a.CanScriptedTakeover(a.Hand.RecoveryFloorAt(rules) + 0.01f));

        // Etkin Dash (hareket seridi) saldiri degildir: infaz bugunku gibi keser.
        ActionResolver b = new ActionResolver(rules);
        ActionDecision dd = b.Request(ActionKind.Dash, 0f);
        b.Begin(ActionSpec.Make(ActionKind.Dash, 0f, 0.2f, 0.06f), dd, 0f, 0f);
        Check("etkin Dash devralmayi engellemez", b.CanScriptedTakeover(0.05f));
    }

    private static void R5DeferredAcceptance()
    {
        ThreatLedger l = new ThreatLedger();
        ThreatInfo blade = ThreatInfo.Melee(3, ThreatWeight.Light, ThreatQuality.Boss, "lunge");
        int id = l.Issue(blade, 0f, 0.3f);
        l.RegisterHit(id, 0.3f);
        l.Get(id).deferredDamage = 10f;
        float after = 0.3f + l.tradeGraceSeconds + 0.01f;
        Eq("pencere kapandi, iki taraf canli: uygula", ThreatLedger.DeferredVerdict.Apply, l.CheckDeferred(id, after, true, true));
        // Baska bir tehdidin carpismasi bu tehdidi degistirmez: hasar yine uygulanir (dokunulmazlik karar degildir).
        int other = l.Issue(blade, 0f, 0.3f);
        l.Defend(other, ThreatOutcome.Clashed, 0.35f);
        Eq("baska tehdidin carpismasi kabulu bozmaz", ThreatLedger.DeferredVerdict.Apply, l.CheckDeferred(id, after, true, true));
        Eq("pencere suruyor: bekle", ThreatLedger.DeferredVerdict.Wait, l.CheckDeferred(id, 0.32f, true, true));
        Eq("oyuncu oldu: birak", ThreatLedger.DeferredVerdict.Drop, l.CheckDeferred(id, after, false, true));
        Eq("saldirgan oldu/yok oldu: birak", ThreatLedger.DeferredVerdict.Drop, l.CheckDeferred(id, after, true, false));
        l.Defend(id, ThreatOutcome.Clashed, 0.31f);
        Eq("ayni tehdidin takas sonucu: birak", ThreatLedger.DeferredVerdict.Drop, l.CheckDeferred(id, after, true, true));
    }

    private static void R7HitTempoSplit()
    {
        float p, s;
        HitTempoSplit.Split(5f, 1f, 3f, out p, out s);
        NearEq("taban birincil", 5f, p); NearEq("Hararet ikincil", 3f, s);
        HitTempoSplit.Split(5f, 1.4f, 0f, out p, out s);
        NearEq("carpan ustu birincil degil", 5f, p); NearEq("carpan ustu ikincil", 2f, s);
        HitTempoSplit.Split(5f, 0.5f, 2f, out p, out s);
        NearEq("eksi carpan tabani dusurur", 2.5f, p); NearEq("eksi carpanda perk payi yalniz ek", 2f, s);
        HitTempoSplit.Split(0f, 2f, 0f, out p, out s);
        Check("kazanc yoksa hic Tempo yok", p == 0f && s == 0f);

        // Ikincil kademe olgusu XP uretmez (kademe olgusunun derinligi kapsamla belirlenir; defter yalniz birincil sayar).
        CombatFact f = new CombatFact { kind = CombatFactKind.TierUp, depth = 1 };
        Check("ikincil kademe olgusu birincil degil", !f.IsPrimary);
    }

    private static void R8HazneRunState()
    {
        HazneRunState run = new HazneRunState();
        TempoReserve r = new TempoReserve { capacity = 30f, minRelease = 10f, releaseCooldown = 8f };
        r.Bind(run);
        r.Store(100f);
        Check("rezerv run durumuna yazilir", run.value > 0f && Math.Abs(run.value - r.Value) < 1e-5f);
        float got = r.Release(10f, 100f, 50f, true, true, false);
        Check("aktarim oldu", got > 0f);
        NearEq("bekleme run durumunda", 58f, run.releaseReadyAt);

        SecondPeak peak = new SecondPeak(r) { cooldown = 12f };
        run.value = r.capacity;
        Check("zirve baslar", peak.TryStart(60f));
        peak.Stop(61f);
        NearEq("zirve beklemesi run durumunda", 73f, run.peakReadyAt);
        run.heavyReadyAt = 70f;

        int epoch = run.Epoch;
        run.Clear();
        Check("run sonu: rezerv bos", r.Value == 0f && run.value == 0f);
        Check("run sonu: butun bekleme anlari temiz",
            float.IsNegativeInfinity(run.releaseReadyAt) && float.IsNegativeInfinity(run.peakReadyAt) && float.IsNegativeInfinity(run.heavyReadyAt));
        Check("Clear yeni donem acar", run.Epoch == epoch + 1);
        run.value = r.capacity;
        Check("yeni run eski zirve beklemesini devralmaz", peak.CanStart(62f));
        peak.Reset();
        Check("Reset bekleme yazmaz (eski run'a ait zirve iz birakmaz)", float.IsNegativeInfinity(run.peakReadyAt));

        // Oda gecisi: ayni durum nesnesi baglaninca deger korunur.
        run.value = 12f;
        TempoReserve next = new TempoReserve { capacity = 30f };
        next.Bind(run);
        NearEq("odalar arasi tasinir", 12f, next.Value);
        // Kapasite kuculurse baglama tavana kisar.
        TempoReserve small = new TempoReserve { capacity = 5f };
        small.Bind(run);
        NearEq("baglamada kapasiteye kisilir", 5f, run.value);
    }

    private static void R9MoveSpeedRules()
    {
        NearEq("konumlanma yavaslar", 2f, EnemyMoveSpeedRules.Positioning(4f, 1f, true, 0.5f));
        NearEq("yavaslatma bitince tam hiz", 4f, EnemyMoveSpeedRules.Positioning(4f, 1f, false, 0.5f));
        NearEq("saldiri taahhut hizi yavaslatmayi gormez", 12f, EnemyMoveSpeedRules.AttackCommit(12f, 1f));
        NearEq("diger carpanlar (elit, baski) taahhut hizinda", 18f, EnemyMoveSpeedRules.AttackCommit(12f, 1.5f));
        Check("yavaslatma carpani hizi artiramaz", EnemyMoveSpeedRules.Positioning(4f, 1f, true, 3f) <= 4f);
    }

    private static void R10PactAndHealth()
    {
        CrimsonPact p = new CrimsonPact();
        p.Start(7, 100f, false, 50f);
        p.OnTargetLost();
        Eq("hedef olgusuz/ikincil hasarla oldu: zafer yok", PactState.Failed, p.State);
        NearEq("basarisizlikta iyilesme yok", 0f, p.Settle());

        CrimsonPact q = new CrimsonPact();
        q.Start(7, 100f, false, 50f);
        q.OnTargetKilled(7);
        q.OnTargetLost(); // ayni karede olum isareti: zafer korunur
        Eq("dogrudan oldurme olgusu once: zafer", PactState.Won, q.State);
        Check("zaferde iyilesme", q.Settle() > 0f);

        CrimsonPact b = new CrimsonPact();
        b.Start(9, 100f, true, 1000f);
        b.OnBalanceBroken(9);
        Eq("boss hedefi: birincil denge kirilmasi zafer", PactState.Won, b.State);

        // Can kurallari.
        NearEq("bedel olduremez", 0f, PlayerHealthRules.CostPayable(10f, 10f, 1f));
        NearEq("bedel en az kalan cani korur", 0f, PlayerHealthRules.CostPayable(10f, 9.5f, 1f));
        NearEq("odenebilir bedel", 4f, PlayerHealthRules.CostPayable(10f, 4f, 1f));
        NearEq("eksi bedel yok", 0f, PlayerHealthRules.CostPayable(10f, -4f, 1f));
        NearEq("NaN bedel yok", 0f, PlayerHealthRules.CostPayable(10f, float.NaN, 1f));
        NearEq("tavana kirpma indirir", 75f, PlayerHealthRules.ClampTo(90f, 75f));
        NearEq("tavana kirpma artirmaz", 60f, PlayerHealthRules.ClampTo(60f, 75f));
        NearEq("1'in altindaki tavan oldurmez", 60f, PlayerHealthRules.ClampTo(60f, 0f));
        NearEq("iade muhurlu tavani asmaz", 75f, PlayerHealthRules.Refund(70f, 20f, 75f));
        NearEq("iade tavana kadar", 70f, PlayerHealthRules.Refund(50f, 20f, 75f));
        NearEq("tavanin ustundeki can iadede dusmez", 80f, PlayerHealthRules.Refund(80f, 10f, 75f));
    }

    private static void R11ZoomRelax()
    {
        float[] px = { 0f, 3f };
        float[] py = { 0f, 0f };
        // Ilk darbe: noktalar ortada, derin zoom.
        float first = ImpactCameraMath.SafeZoomFactor(0.85f, 0f, 0f, 10f, 6f, 0.9f, px, py, 2);
        NearEq("ilk darbe istenen zoom", 0.85f, first);
        float wanted = ImpactCameraMath.MergeWantedZoom(1f, false, 0.85f);
        // Tutma surerken tehdit kadraj kenarina geldi: ayni istekle yeniden olcum daha genis carpan verir.
        px[1] = 8.7f;
        float relaxed = ImpactCameraMath.SafeZoomFactor(wanted, 0f, 0f, 10f, 6f, 0.9f, px, py, 2);
        Check("guvenli carpan yukselince hedef gevser", relaxed > first, "relaxed=" + relaxed);
        px[1] = 9.5f;
        NearEq("tehdit kenarin disinda: zoom yok", 1f, ImpactCameraMath.SafeZoomFactor(wanted, 0f, 0f, 10f, 6f, 0.9f, px, py, 2));
        NearEq("tutma surerken daha derin istek alinir", 0.8f, ImpactCameraMath.MergeWantedZoom(0.85f, true, 0.8f));
        NearEq("tutma surerken sig istek derini bozmaz", 0.85f, ImpactCameraMath.MergeWantedZoom(0.85f, true, 0.95f));
        NearEq("tutma bittiyse yeni istek", 0.95f, ImpactCameraMath.MergeWantedZoom(0.85f, false, 0.95f));
    }

    private static void RtTimeScale()
    {
        TimeScaleRules.Decision d = TimeScaleRules.Decide(1f, false, 1f, true, 0.12f);
        Check("istek: en yavas uygulanir", d.write && Math.Abs(d.scale - 0.12f) < 1e-5f && d.owning);
        // Modal/duraklatma: 0 iken dokunulmaz, sahiplik korunur.
        TimeScaleRules.Decision p = TimeScaleRules.Decide(0f, true, 0.12f, false, 1f);
        Check("duraklatmada yazma yok", !p.write);
        Check("duraklatmada sahiplik korunur", p.owning && Math.Abs(p.lastWritten - 0.12f) < 1e-5f);
        // Modal eski degeri (0.12) geri yukledi, istek kalmadi: 1'e doner (eskiden takili kalirdi).
        TimeScaleRules.Decision back = TimeScaleRules.Decide(0.12f, p.owning, p.lastWritten, false, 1f);
        Check("geri yuklenen yavaslatma 1'e doner", back.write && back.scale == 1f && !back.owning);
        // Duraklatmadan GameManager ile 1'e donuldu ve istek suruyor: yavaslatma yeniden uygulanir.
        TimeScaleRules.Decision again = TimeScaleRules.Decide(1f, true, 0.12f, true, 0.12f);
        Check("devam: suren istek yeniden uygulanir", again.write && Math.Abs(again.scale - 0.12f) < 1e-5f);
        // Baskasinin degeri (ornegin 0.5) korunur.
        TimeScaleRules.Decision foreign = TimeScaleRules.Decide(0.5f, true, 0.12f, false, 1f);
        Check("baskasinin degerine dokunulmaz", !foreign.write && !foreign.owning);
        // Yok olma.
        NearEq("yok olurken kendi yavaslatmasi 1'e", 1f, TimeScaleRules.OnShutdown(0.12f, true, 0.12f));
        NearEq("yok olurken duraklatma korunur", 0f, TimeScaleRules.OnShutdown(0f, true, 0.12f));
        NearEq("yok olurken baskasinin degeri korunur", 0.5f, TimeScaleRules.OnShutdown(0.5f, true, 0.12f));
    }
}
