using System;
using System.Collections.Generic;
using System.Text;

// Combat Overhaul dalgasi saf-mantik kontrolleri. Gercek kaynaklar yoluyla derlenir (bkz. run.sh); Unity acilmaz.
public static partial class Program
{
    private static int pass, fail;

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) pass++; else fail++;
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (!ok && detail != null ? "  -> " + detail : ""));
    }

    private static void Eq<T>(string name, T expected, T actual)
    {
        bool ok = EqualityComparer<T>.Default.Equals(expected, actual);
        Check(name, ok, "beklenen=" + expected + " gelen=" + actual);
    }

    private static void NearEq(string name, float expected, float actual, float eps = 1e-3f)
    {
        Check(name, Math.Abs(expected - actual) <= eps, "beklenen=" + expected + " gelen=" + actual);
    }

    private static void Group(string title, Action body)
    {
        Console.WriteLine("--- " + title);
        try { body(); }
        catch (Exception e)
        {
            fail++;
            Console.WriteLine("FAIL " + title + " [istisna]  -> " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
        }
    }

    public static int Main()
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        Group("1 ActionTimeline", Timeline);
        Group("2 CooldownLedger", Cooldowns);
        Group("3 ActionResolver", Resolver);
        Group("4 ThreatLedger", Threats);
        Group("5 CombatFactBus", Facts);
        Group("6 DefenseBudget", Budget);
        Group("7 CounterPower", Counter);
        Group("8 ClashMath", Clash);
        Group("9 ImpactMath", Impact);
        Group("10 EffectMath", Effects);
        Group("F2 cekirdek eklemeleri", F2Core);
        RunExtraGroups();
        DefenseAnimGroups();
        Group("M-Nabiz K19 Bestekar: erken iptal C08 hakkini ve C10 ilerlemesini geri verir", MimariNabizBestekar);
        Group("M-Onsezi K01 on saptirma isareti atisin kimligine bagli", MimariOnseziShotMark);
        Group("M-Onsezi K02 okuma tehdit kimligiyle eslesir", MimariOnseziThreatMatch);
        Group("M-Onsezi K03 kapanan tehdidin okuma kaydi birikmez", MimariOnseziHistory);
        Group("M-Onsezi K04 savurus etkisi taahhutte, iptalde yok", MimariOnseziSwingGate);
        Group("K-Arayuz K24 cift tiklama karari", KararArayuzCiftTik);
        Group("K-Arayuz K24 cift tiklama mevcut satin alma kuralindan gecer", KararArayuzCiftTikSatinAlma);
        Group("K-Kosu K25: karsilasma plani kosu tohumundan", KararKosuKarsilasmaTohumu);
        Group("K-Hasar K08 ek hasar etki bazinda siniflanir", KararHasarPolicy);
        Group("K-Hasar K04 armagan savurus kaydi taahhutte islenir", KararHasarSwingCommit);
        Group("DevMode zaman tabani", DevZamanTabani);
        KararOldurmeGroups();
        KitGroups();
        MKYoldasGroups();
        MKSilahGroups();
        MKDusmanGroups();
        Console.WriteLine();
        Console.WriteLine("TOPLAM: PASS=" + pass + " FAIL=" + fail);
        return fail == 0 ? 0 : 1;
    }

    /// <summary>Sonraki fazlarin gruplari ayri dosyalarda bu kismi metotla eklenir.</summary>
    static partial void RunExtraGroups();

    // ───────────────────────── 1 ─────────────────────────
    private static void Timeline()
    {
        ActionRules r = new ActionRules();
        ActionTimeline t = new ActionTimeline();
        ActionSpec atk = ActionSpec.Make(ActionKind.Attack, 0.2f, 0.1f, 0.4f);
        t.Begin(atk, ActionContext.Neutral, 10f);

        Eq("hazirlik evresi", ActionPhase.Windup, t.PhaseAt(10.1f));
        Eq("etkin evre", ActionPhase.Active, t.PhaseAt(10.25f));
        Eq("toparlanma evresi", ActionPhase.Recovery, t.PhaseAt(10.5f));
        Eq("bitis", ActionPhase.None, t.PhaseAt(10.71f));
        NearEq("etkin baslangici", 10.2f, t.ActiveStart);

        Check("hazirligin basinda Dash ile vazgecilir", t.CanTransitionTo(ActionKind.Dash, 10.05f, r));
        Check("hazirligin sonunda vazgecilemez (taahhut)", !t.CanTransitionTo(ActionKind.Dash, 10.15f, r));
        Check("hazirlikta saldiriya gecis yok", !t.CanTransitionTo(ActionKind.Attack, 10.05f, r));
        Check("etkin evrede Dash yok", !t.CanTransitionTo(ActionKind.Dash, 10.25f, r));
        Check("etkin evrede Parry yok", !t.CanTransitionTo(ActionKind.Parry, 10.25f, r));
        Check("toparlanma basinda Dash yok", !t.CanTransitionTo(ActionKind.Dash, 10.32f, r));
        Check("toparlanma ortasinda Dash var", t.CanTransitionTo(ActionKind.Dash, 10.3f + 0.4f * 0.5f, r));
        Check("Dash acikken Parry henuz yok", !t.CanTransitionTo(ActionKind.Parry, 10.3f + 0.4f * 0.5f, r));
        Check("toparlanma sonuna dogru kombo var", t.CanTransitionTo(ActionKind.Attack, 10.3f + 0.4f * 0.65f, r));
        NearEq("en erken yasal Dash", 10.3f + 0.4f * r.recoveryToDashFrom01, t.EarliestLegal(ActionKind.Dash, 10.25f, r));

        // Evre olaylari: bir karede uc evre atlansa da hepsi sirayla bildirilir.
        List<ActionPhase> seen = new List<ActionPhase>();
        ActionPhase e; bool fin; bool finished = false;
        int guard = 0;
        while (guard++ < 10 && t.Advance(11f, out e, out fin)) { if (fin) finished = true; else seen.Add(e); }
        Eq("atlanan evreler bildirilir", "Windup,Active,Recovery", string.Join(",", seen));
        Check("bitis bildirilir", finished && !t.Running);

        // Taahhutlu adim: hazirlikta vazgecilemez.
        ActionSpec heavy = atk; heavy.committedFromStart = true;
        t.Begin(heavy, ActionContext.Neutral, 20f);
        Check("taahhutlu adimda vazgecme yok", !t.CanTransitionTo(ActionKind.Dash, 20.01f, r));

        // Alt sinirlar.
        ActionSpec fast = atk.Scaled(0.1f, 0.1f, r);
        NearEq("hazirlik alt siniri", 0.2f * r.minWindup01, fast.windup);
        NearEq("toparlanma alt siniri", 0.4f * r.minRecovery01, fast.recovery);
        ActionSpec twice = fast.Scaled(0.1f, 0.1f, r);
        NearEq("carpan ust uste binince alt sinir tabandan hesaplanir", 0.4f * r.minRecovery01, twice.recovery);

        // Pencere kaydirma (Virtuoz) alt sinirin altina inemez.
        ActionSpec shifted = atk; shifted.recoveryWindowShift01 = -0.9f;
        t.Begin(shifted, ActionContext.Neutral, 30f);
        Check("kaydirilmis pencere toparlanmanin basinda acilmaz", !t.CanTransitionTo(ActionKind.Dash, 30.3f + 0.4f * (r.minRecovery01 - 0.05f), r));
        Check("kaydirilmis pencere alt sinirda acilir", t.CanTransitionTo(ActionKind.Dash, 30.3f + 0.4f * (r.minRecovery01 + 0.02f), r));

        // Dash sonrasi Dash yalniz eylem bitince.
        t.Begin(ActionSpec.Make(ActionKind.Dash, 0f, 0.2f, 0.1f), ActionContext.Neutral, 40f);
        Check("Dash toparlanmasinda ikinci Dash yok", !t.CanTransitionTo(ActionKind.Dash, 40.28f, r));
    }

    // ───────────────────────── 2 ─────────────────────────
    private static void Cooldowns()
    {
        ActionRules r = new ActionRules();
        CooldownLedger c = new CooldownLedger(r);
        c.Start("Dash", 1f, 0f);
        Check("basladi", !c.IsReady("Dash", 0.5f));
        NearEq("kalan", 0.5f, c.Remaining("Dash", 0.5f));
        Check("bitti", c.IsReady("Dash", 1.01f));

        c.Start("Dash", 1f, 0f);
        NearEq("indirim uygulanir", 0.2f, c.Reduce("Dash", 0.2f, 0.1f));
        NearEq("yenileme alt sinira takilir", 0.8f - r.minCooldown01, c.Refresh("Dash", 0.1f), 1e-3f);
        NearEq("alt sinir: baslangicin %30'u", r.minCooldown01 - 0.1f, c.Remaining("Dash", 0.1f));
        NearEq("ucuncu iade reddedilir", 0f, c.Reduce("Dash", 0.05f, 0.15f));

        // Sinirsiz yenileme dongusu: 20 kez yenile, her seferinde en az alt sinir kadar beklenir.
        float now = 0f; int dashes = 0;
        for (int i = 0; i < 20; i++)
        {
            c.Start("Dash", 1f, now);
            c.Refresh("Dash", now);
            c.Refresh("Dash", now);
            now += c.Remaining("Dash", now);
            dashes++;
        }
        Check("yenileme spam'i alt siniri asamaz", now >= dashes * r.minCooldown01 - 1e-3f, "sure=" + now);

        c.Start("Parry", 0f, 5f);
        Check("sifir sure bekleme yazmaz", c.IsReady("Parry", 5f));
        NearEq("olmayan anahtarda indirim yok", 0f, c.Reduce("Yok", 1f, 0f));
    }

    // ───────────────────────── 3 ─────────────────────────
    private static ActionSpec ParrySpec(ActionRules r) { return ActionSpec.Make(ActionKind.Parry, r.parryStartup, 0.18f, 0.1f); }
    private static ActionSpec DashSpec() { return ActionSpec.Make(ActionKind.Dash, 0f, 0.2f, 0.05f); }
    private static ActionSpec AttackSpec() { return ActionSpec.Make(ActionKind.Attack, 0.2f, 0.1f, 0.4f); }

    private static void Resolver()
    {
        ActionRules r = new ActionRules();
        ActionResolver a = new ActionResolver(r);
        List<ActionEvent> ev = new List<ActionEvent>();

        // Odaklanmis Parry.
        ActionDecision d = a.Request(ActionKind.Parry, 10f);
        Check("bosta Parry kabul", d.Accepted);
        Eq("hazir bekleyisten Parry odaklanmis", ActionContext.Focused, d.context);
        NearEq("odaklanmis baslangic carpani", r.focusedStartMultiplier, d.startMultiplier);
        a.Begin(ParrySpec(r), d, r.parryCooldown, 10f);
        NearEq("odaklanmis Parry hazirligi kisalir", r.parryStartup * r.focusedStartMultiplier, a.Hand.Spec.windup);
        a.Tick(11f); a.Drain(ev);
        NearEq("odaklanmis bekleme carpani", r.parryCooldown * r.focusedCooldownMultiplier,
            a.Cooldowns.Remaining("Parry", a.Hand.EndTime), 1e-3f);

        // Saldiri sonrasi Parry: gecisli.
        a = new ActionResolver(r);
        d = a.Request(ActionKind.Attack, 0f);
        Eq("saldiri baglam bedeli odemez", 1f, d.startMultiplier);
        a.Begin(AttackSpec(), d, 0f, 0f);
        d = a.Request(ActionKind.Parry, 0.25f);
        Eq("etkin evrede Parry tampona", ActionVerdict.Buffered, d.verdict);
        a.Tick(0.3f + 0.4f * 0.56f);
        ActionDecision rel;
        Check("tampon suresi doldu, serbest birakilmaz", !a.TryReleaseBuffer(0.3f + 0.4f * 0.56f, out rel));
        d = a.Request(ActionKind.Parry, 0.3f + 0.4f * 0.56f);
        Check("toparlanma penceresinde Parry kabul", d.Accepted);
        Eq("saldiridan Parry gecisli", ActionContext.Transition, d.context);
        Eq("saldiri kesilir", ActionKind.Attack, d.cancels);
        NearEq("gecisli baslangic carpani", r.transitionStartMultiplier, d.startMultiplier);
        a.Begin(ParrySpec(r), d, r.parryCooldown, 0.3f + 0.4f * 0.56f);
        ev.Clear(); a.Drain(ev);
        Check("kesilen saldiri 'cancelled' olarak bildirilir", ev.Exists(x => x.kind == ActionKind.Attack && x.finished && x.cancelled));

        // Tampon: toparlanma penceresinden az once basilan Dash pencerede cikar.
        a = new ActionResolver(r);
        a.Begin(AttackSpec(), a.Request(ActionKind.Attack, 0f), 0f, 0f);
        float open = 0.3f + 0.4f * r.recoveryToDashFrom01;
        d = a.Request(ActionKind.Dash, open - 0.1f);
        Eq("pencereden once Dash tampona", ActionVerdict.Buffered, d.verdict);
        Check("pencere acilmadan cikmaz", !a.TryReleaseBuffer(open - 0.02f, out rel));
        Check("pencere acilinca cikar", a.TryReleaseBuffer(open + 0.01f, out rel) && rel.kind == ActionKind.Dash);
        Eq("tampon bosaldi", ActionKind.None, a.BufferedKind);

        // Tampon etkin evreyi bedelsiz iptal etmez.
        a = new ActionResolver(r);
        a.Begin(AttackSpec(), a.Request(ActionKind.Attack, 0f), 0f, 0f);
        a.Request(ActionKind.Dash, 0.21f);
        Check("etkin evrede tampon cikmaz", !a.TryReleaseBuffer(0.29f, out rel));

        // Birlesik: Dash + Parry.
        a = new ActionResolver(r);
        d = a.Request(ActionKind.Dash, 0f);
        a.Begin(DashSpec(), d, r.dashCooldown, 0f);
        d = a.Request(ActionKind.Parry, 0.05f);
        Check("Dash icinde Parry kabul", d.Accepted);
        Eq("birlesik baglam", ActionContext.Combined, d.context);
        Eq("birlesilen eylem", ActionKind.Dash, d.combinedWith);
        Eq("Dash kesilmez", ActionKind.None, d.cancels);
        a.Begin(ParrySpec(r), d, r.parryCooldown, 0.05f);
        Check("iki serit de calisiyor", a.Hand.Running && a.Move.Running);
        a.Tick(2f); ev.Clear(); a.Drain(ev);
        NearEq("birlesik: Dash beklemesi uzar", r.dashCooldown * r.combinedCooldownMultiplier, a.Cooldowns.Remaining("Dash", 0.25f), 1e-3f);
        float parryEnd = 0.05f + r.parryStartup * r.combinedStartMultiplier + 0.18f + 0.1f;
        NearEq("birlesik: Parry beklemesi uzar", r.parryCooldown * r.combinedCooldownMultiplier, a.Cooldowns.Remaining("Parry", parryEnd), 1e-3f);
        Check("birlesik olay etiketlenir", ev.Exists(x => x.kind == ActionKind.Parry && x.combinedWith == ActionKind.Dash));

        // Birlesik: Parry icinde Dash (ters sira) da birlesiktir.
        a = new ActionResolver(r);
        a.Begin(ParrySpec(r), a.Request(ActionKind.Parry, 5f), r.parryCooldown, 5f);
        d = a.Request(ActionKind.Dash, 5.1f);
        Check("Parry icinde Dash birlesik", d.Accepted && d.context == ActionContext.Combined && d.cancels == ActionKind.None);

        // Uyumsuz: saldirinin etkin evresinde Dash birlesik degildir.
        Check("saldiri + Dash birlesmez (Dash istenirse)", !ActionResolver.CanCombine(ActionKind.Dash, ActionKind.Attack));
        Check("Dash icinde saldiri birlesir", ActionResolver.CanCombine(ActionKind.Attack, ActionKind.Dash));
        Check("Parry + saldiri birlesmez", !ActionResolver.CanCombine(ActionKind.Parry, ActionKind.Attack));

        // Bekleme suresi: hazir degilken kabul edilmez.
        a = new ActionResolver(r);
        a.Begin(DashSpec(), a.Request(ActionKind.Dash, 0f), r.dashCooldown, 0f);
        a.Tick(0.3f); a.Drain(null);
        Eq("beklemede Dash tampona", ActionVerdict.Buffered, a.Request(ActionKind.Dash, 0.3f).verdict);
        Check("bekleme bitince kabul", a.Evaluate(ActionKind.Dash, 0.25f + r.dashCooldown + 0.01f).Accepted);

        // Odak: Dash'ten hemen sonra Parry gecisli sayilir, sure gecince odaklanmis.
        Eq("Dash sonrasi Parry gecisli", ActionContext.Transition, a.Evaluate(ActionKind.Parry, 0.3f).context);
        Eq("oturunca odaklanmis", ActionContext.Focused, a.Evaluate(ActionKind.Parry, 0.25f + r.focusSettleSeconds + 0.01f).context);

        // Sendeleme her seyi keser ve odagi bozar.
        a = new ActionResolver(r);
        a.Begin(AttackSpec(), a.Request(ActionKind.Attack, 0f), 0f, 0f);
        a.Request(ActionKind.Dash, 0.25f);
        a.Interrupt(0.26f);
        Check("sendeleme eylemi keser", !a.IsBusy(0.26f));
        Eq("sendeleme tamponu siler", ActionKind.None, a.BufferedKind);
        Eq("sendeleme sonrasi Parry gecisli", ActionContext.Transition, a.Evaluate(ActionKind.Parry, 0.3f).context);

        // Dis kilit.
        a = new ActionResolver(r);
        a.ExternalGate = k => k != ActionKind.Attack;
        Eq("dis kilit reddeder", ActionVerdict.Rejected, a.Request(ActionKind.Attack, 0f).verdict);
        Check("dis kilit digerlerine dokunmaz", a.Request(ActionKind.Dash, 0f).Accepted);

        // Parry spam'i: 10 sn'de kac Parry? Odaklanmis bile olsa bekleme alt siniri var.
        a = new ActionResolver(r);
        float now = 0f; int parries = 0;
        while (now < 10f)
        {
            ActionDecision pd = a.Request(ActionKind.Parry, now);
            if (pd.Accepted) { a.Begin(ParrySpec(r), pd, r.parryCooldown, now); parries++; }
            now += 0.02f;
            a.Tick(now); a.Drain(null);
        }
        Check("10 sn'de Parry sayisi sinirli", parries <= 10, "parry=" + parries);
    }

    // ───────────────────────── 4 ─────────────────────────
    private static void Threats()
    {
        ThreatLedger l = new ThreatLedger();
        ThreatInfo light = ThreatInfo.Melee(7, ThreatWeight.Light, ThreatQuality.Normal, "slash");
        ThreatInfo heavy = ThreatInfo.Melee(7, ThreatWeight.Heavy, ThreatQuality.Elite, "cleave");

        int a = l.Issue(light, 0f, 0.5f);
        ThreatResolution r1 = l.Defend(a, ThreatOutcome.Parried, 0.5f);
        Check("ilk savunma odullu", r1.first && r1.defended);
        ThreatResolution r2 = l.Defend(a, ThreatOutcome.Dodged, 0.5f);
        Check("Dash+Parry ayni tehdit: ikinci odul yok", !r2.first && r2.defended);
        Eq("sonuc ilk savunmada kalir", ThreatOutcome.Parried, r2.outcome);
        Check("savunulan tehdit hasar vermez", !l.RegisterHit(a, 0.51f));

        // Iki ayri gercek tehdit ayri ayri cozulur.
        int b = l.Issue(light, 0f, 0.5f);
        int c = l.Issue(light, 0f, 0.5f);
        Check("ayri tehdit 1 odullu", l.Defend(b, ThreatOutcome.Dodged, 0.5f).first);
        Check("ayri tehdit 2 odullu", l.Defend(c, ThreatOutcome.Parried, 0.5f).first);

        // Uyumluluk: agir saldiri Parry'lenmez ama kacilir ve carpisilir.
        int h = l.Issue(heavy, 0f, 0.5f);
        ThreatResolution rp = l.Defend(h, ThreatOutcome.PerfectParried, 0.5f);
        Check("agir saldiri Parry'lenmez", !rp.first && !rp.defended);
        Check("reddedilen savunma tehdidi kapatmaz", l.Get(h).IsOpen);
        Check("agir saldiridan kacilir", l.Defend(h, ThreatOutcome.Dodged, 0.5f).first);

        // Tek tehdit tek hasar.
        int d = l.Issue(light, 0f, 0.5f);
        Check("ilk temas hasar verir", l.RegisterHit(d, 0.5f));
        Check("ikinci temas hasar vermez", !l.RegisterHit(d, 0.52f));
        Check("hasardan sonra Parry odulu yok", !l.Defend(d, ThreatOutcome.Parried, 0.55f).first);

        // Takas carpismasi: vurus islendikten hemen sonra gelen carpisma hasari geri alir.
        int t = l.Issue(light, 0f, 0.5f);
        l.RegisterHit(t, 0.5f);
        ThreatResolution tr = l.Defend(t, ThreatOutcome.Clashed, 0.6f);
        Check("takas carpismasi kabul", tr.first && tr.defended);
        int t2 = l.Issue(light, 0f, 0.5f);
        l.RegisterHit(t2, 0.5f);
        Check("gec gelen carpisma kabul edilmez", !l.Defend(t2, ThreatOutcome.Clashed, 0.9f).first);

        // Kanli Kabul: savunulur ama hasar da alinir. V3: yalniz kabul edilebilir (bloodAcceptable) saldiriya.
        int k = l.Issue(heavy, 0f, 0.5f);
        Check("Kanli Kabul kabul edilebilir agir saldiriya uygulanir", heavy.bloodAcceptable && l.Defend(k, ThreatOutcome.BloodAccepted, 0.5f).first);
        ThreatInfo heavyNoBlood = heavy; heavyNoBlood.bloodAcceptable = false;
        int kn = l.Issue(heavyNoBlood, 0f, 0.5f);
        Check("V3: kabul edilemez saldiriya Kanli Kabul uygulanmaz", !l.Defend(kn, ThreatOutcome.BloodAccepted, 0.5f).first);
        Check("Kanli Kabul'de hasar yine islenir", l.RegisterHit(k, 0.5f));
        Check("Kanli Kabul kaydi hem savunulmus hem hasarli", l.Get(k).Defended && l.Get(k).damaged);
        Check("Kanli Kabul'de suren temas ikinci kez hasar vermez", !l.RegisterHit(k, 0.75f));

        // Mermi carpisilmaz.
        ThreatInfo proj = light; proj.isProjectile = true;
        int p = l.Issue(proj, 0f, 0.5f);
        Check("mermiyle carpisma yok", !l.Defend(p, ThreatOutcome.Clashed, 0.5f).first);

        // Son an: darbesi yakin acik tehdit.
        int n1 = l.Issue(light, 1f, 1.6f);
        int n2 = l.Issue(light, 1f, 1.2f);
        ThreatRecord im = l.FindImminent(1.05f, 0.25f);
        Check("en yakin tehdit bulunur", im != null && im.id == n2);
        Check("pencere disinda bulunmaz", l.FindImminent(1.05f, 0.1f) == null);
        Check("acik tehdit sorgusu", l.AnyOpen(1.05f, 1f));

        // Sahibi olen tehdit kapanir.
        l.ExpireOwner(7, 1.1f);
        Check("sahip olunce tehditler kapanir", !l.Get(n1).IsOpen && !l.Get(n2).IsOpen);
        Check("kapanan tehdit odul vermez", !l.Defend(n1, ThreatOutcome.Dodged, 1.2f).first);

        // Kimliksiz (eski) yol calismaya devam eder.
        Check("kimliksiz savunma kabul", l.Defend(0, ThreatOutcome.Parried, 0f).first);
        Check("kimliksiz hasar kabul", l.RegisterHit(0, 0f));

        // Temizlik.
        l.Sweep(100f);
        Check("eski kayitlar silinir", l.Get(a) == null && l.OpenCount == 0);
    }

    // ───────────────────────── 5 ─────────────────────────
    private static void Facts()
    {
        CombatFactBus bus = new CombatFactBus();
        long root = bus.NewRoot();
        List<string> order = new List<string>();
        int primaryRewards = 0;

        // Odul abonesi: yalniz birincil olgular.
        bus.OnFact += f => { if (f.IsPrimary && f.kind == CombatFactKind.HitLanded) primaryRewards++; };
        // Perk benzeri abone: her isabet ikincil bir isabet uretir (sonsuz dongu denemesi).
        bus.OnFact += f =>
        {
            order.Add(f.kind + ":" + f.depth);
            if (f.kind == CombatFactKind.HitLanded) bus.Publish(CombatFactBus.Child(f, CombatFactKind.HitLanded));
        };

        bus.Publish(bus.Primary(CombatFactKind.HitLanded, root, 0f));
        Eq("ikincil isabet yeni birincil odul uretmez", 1, primaryRewards);
        Eq("zincir derinlik sinirinda durur", CombatFactBus.MaxDepth + 1, order.Count);
        Eq("cozum sirasi deterministik", "HitLanded:0,HitLanded:1,HitLanded:2,HitLanded:3", string.Join(",", order));
        Eq("sinir disi olgu dusurulur", 1, bus.DroppedCount);

        Check("kok etiketi ilk kez tuketilir", bus.TryConsume(root, "kalp"));
        Check("ayni kokte ikinci kez tuketilmez", !bus.TryConsume(root, "kalp"));
        Check("baska kokte tuketilir", bus.TryConsume(bus.NewRoot(), "kalp"));
        Check("coklu hak", bus.TryConsume(root, "x", 2) && bus.TryConsume(root, "x", 2) && !bus.TryConsume(root, "x", 2));

        Check("savunma siniflandirmasi", CombatFact.IsDefenseSuccess(CombatFactKind.PerfectParry) && !CombatFact.IsDefenseSuccess(CombatFactKind.HitLanded));
        Check("hata siniflandirmasi", CombatFact.IsMistake(CombatFactKind.ParryFailed) && !CombatFact.IsMistake(CombatFactKind.Parry));
    }

    // ───────────────────────── 6 ─────────────────────────
    // V3 P9: uc katmanli Savunma Butcesi (eski 24 / +12 +8 +4 +0 kuresel basamak testleri V3 kuralina yeniden yazildi).
    private static CombatFact BudgetFact(CombatFactKind k, int threat, int enemy, float t)
    {
        return new CombatFact { kind = k, threatId = threat, enemyId = enemy, time = t, rootId = 1000 + threat };
    }

    private static void Budget()
    {
        TempoEconomyRules r = new TempoEconomyRules();
        r.alacakEnabled = false;
        DefenseBudget b = new DefenseBudget(r);

        // Katman 3: karsilasma havuzu 30 + 4 x canli dusman, boss +30; yeni dalga havuzu hemen buyutur.
        NearEq("havuz tabani 30 (dusmansiz)", 30f, b.Max);
        b.SetEncounter(5, false);
        NearEq("5 dusman: 50", 50f, b.Max);
        NearEq("buyuyen havuz kullanilabilir", 50f, b.Remaining);
        b.SetEncounter(1, true);
        NearEq("boss + 1 dusman: 64", 64f, b.Max);
        b.SetEncounter(0, false);
        NearEq("kuculen havuz kalani kisar", 30f, b.Remaining);

        // Katman 2: ayni rakibin ayni hamlesine ayni savunma ailesi 1 / 0.6 / 0.3 / 0.1.
        b = new DefenseBudget(r);
        b.SetEncounter(10, false);
        NearEq("1. Perfect Parry tam", 12f, b.GrantDefense(BudgetFact(CombatFactKind.PerfectParry, 1, 7, 0f), 12f, "cleave").tempo, 0.01f);
        NearEq("2. ayni hamle x0.6", 7.2f, b.GrantDefense(BudgetFact(CombatFactKind.PerfectParry, 2, 7, 0.5f), 12f, "cleave").tempo, 0.01f);
        NearEq("3. ayni hamle x0.3 (normal Parry ayni aile)", 3.6f, b.GrantDefense(BudgetFact(CombatFactKind.Parry, 3, 7, 1f), 12f, "cleave").tempo, 0.01f);
        NearEq("4. ayni hamle x0.1", 1.2f, b.GrantDefense(BudgetFact(CombatFactKind.PerfectParry, 4, 7, 1.5f), 12f, "cleave").tempo, 0.01f);
        NearEq("5. taban x0.1", 1.2f, b.GrantDefense(BudgetFact(CombatFactKind.PerfectParry, 5, 7, 2f), 12f, "cleave").tempo, 0.01f);
        Eq("son basamak 4", 4, b.Step);
        NearEq("farkli hamle taze", 12f, b.GrantDefense(BudgetFact(CombatFactKind.PerfectParry, 6, 7, 2f), 12f, "stab").tempo, 0.01f);
        NearEq("farkli rakip taze", 12f, b.GrantDefense(BudgetFact(CombatFactKind.PerfectParry, 7, 8, 2f), 12f, "cleave").tempo, 0.01f);
        NearEq("farkli savunma ailesi (kacinma) taze", 9f, b.GrantDefense(BudgetFact(CombatFactKind.LastMomentDodge, 8, 7, 2f), 9f, "cleave").tempo, 0.01f);

        // Katman 1: ayni tehdit ikinci odul almaz.
        DefenseGrant dup = b.GrantDefense(BudgetFact(CombatFactKind.Parry, 1, 7, 2.1f), 6f, "cleave");
        Check("ayni tehdit ikinci odul almaz", dup.duplicate && dup.tempo == 0f && dup.toAlacak == 0f);

        // 4 sn'de bir basamak geri.
        b = new DefenseBudget(r);
        b.GrantDefense(BudgetFact(CombatFactKind.Parry, 1, 3, 0f), 6f, "x");
        b.GrantDefense(BudgetFact(CombatFactKind.Parry, 2, 3, 0.1f), 6f, "x");
        NearEq("hemen: x0.3", 0.3f, b.PeekRepeatFactor(3, "x", CombatFactKind.PerfectParry, 0.2f));
        NearEq("4 sn sonra bir basamak geri: x0.6", 0.6f, b.PeekRepeatFactor(3, "x", CombatFactKind.Parry, 4.1f));
        NearEq("8 sn sonra taze", 1f, b.PeekRepeatFactor(3, "x", CombatFactKind.Parry, 8.2f));

        // Yalniz savunmayla T3 (90) uretilemez: 200 farkli rakibin kusursuz savunmasi bile havuzu asamaz.
        b = new DefenseBudget(r);
        float tempo = 0f;
        for (int i = 0; i < 200; i++) tempo += b.GrantDefense(BudgetFact(CombatFactKind.PerfectParry, 100 + i, 500 + i, i * 0.1f), 12f, "a").tempo;
        Check("yalniz savunma havuzu asamaz", tempo <= b.Max + 0.01f, "tempo=" + tempo);
        Check("yalniz savunma T1'e bile cikamaz (40)", tempo < 40f);

        // Ilerleme havuzu yeniler; tek hafif isabet tumunu yenilemez.
        ProgressGrant small = b.NotifyProgress(DefenseBudget.DamageProgress(10f, 100f));
        Check("hafif isabet az yeniler", small.refilled > 0f && small.refilled < b.Max * 0.25f, "yenilenen=" + small.refilled);
        ProgressGrant big = b.NotifyProgress(1f);
        NearEq("tek olay ust siniri", r.maxRefillPerEvent, big.refilled, 0.01f);

        // Gard kirma tekrarinda azalan getiri.
        float g1 = b.BreakProgress(5, true), g2 = b.BreakProgress(5, true), g3 = b.BreakProgress(5, true);
        Check("ayni dusmanda gard kirma azalir", g1 > g2 && g2 > g3);
        NearEq("baska dusmanda taze", g1, b.BreakProgress(6, true));

        // Parry baskisinin kirmasi: azaltilmis ve rakip basina sinirli.
        float p1 = b.PressureBreakProgress(40, true), p2 = b.PressureBreakProgress(40, true), p3 = b.PressureBreakProgress(40, true);
        NearEq("baski kirmasi normalin %40'i", r.progressGuardBreak * r.pressureBreakProgressMultV3, p1);
        Check("baski kirmasi tekrarda azalir", p2 > 0f && p2 < p1);
        NearEq("rakip basina en cok 2 kez", 0f, p3);
        NearEq("baska rakipte taze", p1, b.PressureBreakProgress(41, true));

        // Alacak: yalniz HAVUZ eksigi alacaga yazilir; tekrar carpaninin kestigi kisim yazilmaz.
        r = new TempoEconomyRules();
        b = new DefenseBudget(r);
        for (int i = 0; i < 4; i++) b.GrantDefense(BudgetFact(CombatFactKind.PerfectParry, 1 + i, 9, i * 0.2f), 12f, "z");
        NearEq("ayni hamle farm'i alacak biriktirmez", 0f, b.Alacak);
        b = new DefenseBudget(r);
        float direct = 0f;
        for (int i = 0; i < 50; i++) direct += b.GrantDefense(BudgetFact(CombatFactKind.PerfectParry, 1 + i, 1 + i, i * 0.1f), 12f, "z").tempo;
        NearEq("alacak aciksa da dogrudan Tempo havuzu asmaz", b.Max, direct, 0.01f);
        NearEq("alacak tavana takilir", r.alacakCap, b.Alacak, 0.01f);
        ProgressGrant pay = b.NotifyProgress(0.25f);
        Check("ilerleme alacagi tahsil eder", pay.alacakPaid > 0f && pay.alacakPaid <= r.alacakCap);
        NearEq("tahsil yenilenen kadar (kucuk isabet butun rezervi bosaltmaz)", Math.Min(r.alacakCap, 0.25f * r.refillPerProgress * r.alacakPayoutPerRefill), pay.alacakPaid, 0.01f);

        // Ayni rakibin ayni hamlesini farm'lamak + hafif isabet: 60 sn, her 1.5 sn'de bir.
        b = new DefenseBudget(r);
        float t = 0f, loopTempo = 0f;
        int id = 1;
        while (t < 60f)
        {
            loopTempo += b.GrantDefense(BudgetFact(CombatFactKind.PerfectParry, id++, 4, t), 12f, "cleave").tempo;
            loopTempo += b.NotifyProgress(DefenseBudget.DamageProgress(8f, 100f)).alacakPaid;
            t += 1.5f;
        }
        Console.WriteLine("     bilgi: 60 sn ayni hamle farm'i + hafif isabet: savunma kaynakli Tempo = " + loopTempo.ToString("0.0"));
        Check("ayni hamle farm'i saniyede 1.5 Tempo'yu asamaz", loopTempo / 60f <= 1.5f, "tempo/sn=" + (loopTempo / 60f));
        // Farkli rakiplerin farkli hamleleri ayni surede daha verimli (tasarim 8.1 "cesitlilik odullendirilir").
        DefenseBudget v = new DefenseBudget(r);
        v.SetEncounter(6, false);
        float varied = 0f;
        t = 0f; id = 1;
        string[] moves = { "cleave", "stab", "sweep" };
        while (t < 60f)
        {
            varied += v.GrantDefense(BudgetFact(CombatFactKind.PerfectParry, id, 1 + id % 6, t), 12f, moves[id % 3]).tempo;
            varied += v.NotifyProgress(DefenseBudget.DamageProgress(8f, 100f)).alacakPaid;
            id++;
            t += 1.5f;
        }
        Check("cesitli savunma ayni hamle farm'indan verimli", varied > loopTempo * 1.5f, "cesitli=" + varied + " farm=" + loopTempo);

        // Kimliksiz eski yol (I21): yalniz havuz.
        b = new DefenseBudget(r);
        float legacy = b.GrantDefense(12f).tempo + b.GrantDefense(12f).tempo + b.GrantDefense(12f).tempo;
        NearEq("kimliksiz yol yalniz havuzla sinirli", b.Max, legacy, 0.01f);

        // Ilerleme sifirsa hicbir sey olmaz (bosluga saldiri, bekleme).
        ProgressGrant none = b.NotifyProgress(0f);
        Check("ilerlemesiz yenileme yok", none.refilled == 0f && none.alacakPaid == 0f);
    }

    // ───────────────────────── 7 ─────────────────────────
    private static void Counter()
    {
        TempoEconomyRules r = new TempoEconomyRules();
        CounterPower c = new CounterPower(r);
        NearEq("baslangic 1.00", 1f, c.Multiplier);

        c.AddDefense(CombatFactKind.PerfectParry, 0f);
        NearEq("Perfect Parry 1.20", 1.2f, c.Multiplier);
        c.AddDefense(CombatFactKind.LastMomentDodge, 0.5f);
        NearEq("farkli savunma verimli birikir", 1.5f, c.Multiplier);
        c.AddDefense(CombatFactKind.ClashWon, 1f);
        NearEq("ust sinir 1.50", r.counterCap, c.Multiplier);

        NearEq("saldiri girisimi tamamini tuketir", 1.5f, c.Consume());
        NearEq("tuketimden sonra 1.00", 1f, c.Multiplier);

        // Ayni savunmanin tekrari azalan getiri.
        c.AddDefense(CombatFactKind.Parry, 2f);
        float one = c.Multiplier - 1f;
        c.AddDefense(CombatFactKind.Parry, 2.1f);
        float two = c.Multiplier - 1f - one;
        c.AddDefense(CombatFactKind.PerfectParry, 2.2f);
        Check("tekrar azalan getiri verir", two < one && two > 0f);
        NearEq("ikinci tekrar yari", one * r.counterRepeatFalloff, two);
        c.Consume();

        // Carpisma sirasi: saldiri baslarken tuketilir, ayni carpismanin kazanci sonraki saldiriya kalir.
        c.AddDefense(CombatFactKind.PerfectParry, 3f);
        float attackMult = c.Consume();
        c.AddDefense(CombatFactKind.ClashWon, 3.1f);
        NearEq("carpisan saldiri onceki gucu kullanir", 1.2f, attackMult);
        NearEq("carpismanin kazanci sonraki saldiriya kalir", 1f + r.counterClash, c.Multiplier);

        // Hasar dusurur, bekleyince azalir.
        c.OnDamageTaken(true);
        NearEq("agir hasar dusurur", 1f + r.counterClash - r.counterLossOnHeavyHit, c.Multiplier);
        c.Tick(3.1f + r.counterDecayDelay + 0.5f);
        Check("kullanilmazsa azalir", c.Multiplier < 1f + r.counterClash - r.counterLossOnHeavyHit);
        c.Tick(100f);
        NearEq("uzun beklemede sifirlanir", 1f, c.Multiplier);

        // Baglamsal dusus.
        Eq("basarili savasta", CombatActivity.ActiveSuccess, TempoActivity.Classify(r, 0.5f, false, false, true, false, 0.5f));
        Eq("tehdit okurken", CombatActivity.ReadingThreat, TempoActivity.Classify(r, 5f, true, false, true, false, 5f));
        Eq("toparlanmada", CombatActivity.RecoveryOrRest, TempoActivity.Classify(r, 5f, false, true, true, false, 5f));
        Eq("kacarken", CombatActivity.Fleeing, TempoActivity.Classify(r, 9f, false, false, true, true, 9f));
        Eq("pasif beklerken", CombatActivity.Passive, TempoActivity.Classify(r, 9f, false, false, true, false, 9f));
        Eq("uzun boss hazirligini beklemek cezalandirilmaz", CombatActivity.ReadingThreat, TempoActivity.Classify(r, 9f, true, false, true, true, 9f));
        Check("dusus sirasi", TempoActivity.DecayMultiplier(r, CombatActivity.ActiveSuccess) < TempoActivity.DecayMultiplier(r, CombatActivity.ReadingThreat)
            && TempoActivity.DecayMultiplier(r, CombatActivity.ReadingThreat) < TempoActivity.DecayMultiplier(r, CombatActivity.Passive)
            && TempoActivity.DecayMultiplier(r, CombatActivity.Passive) < TempoActivity.DecayMultiplier(r, CombatActivity.Fleeing));
    }

    // ───────────────────────── 8 ─────────────────────────
    private static void Clash()
    {
        ClashRules r = new ClashRules();
        Eq("ezici", ClashBand.Overwhelm, ClashMath.Resolve(r, 1.5f, 1f));
        Eq("kazanc", ClashBand.Won, ClashMath.Resolve(r, 1.2f, 1f));
        Eq("dengeli ust", ClashBand.Even, ClashMath.Resolve(r, 1.15f, 1f));
        Eq("dengeli alt", ClashBand.Even, ClashMath.Resolve(r, 0.85f, 1f));
        Eq("kayip", ClashBand.Lost, ClashMath.Resolve(r, 0.84f, 1f));
        // V3 P5 bes bant: yenilgi 0.58'e kadar, alti ezici yenilgi.
        Eq("kayip alt sinir", ClashBand.Lost, ClashMath.Resolve(r, 0.58f, 1f));
        Eq("ezici yenilgi", ClashBand.Crushed, ClashMath.Resolve(r, 0.57f, 1f));

        // Hafif silah kotu zamanlamayla agir saldiriya kaybeder, iyi zamanlama + Tempo ile karsi koyar.
        float daggerBad = ClashMath.PlayerPower(r, 0.8f, false, true, 0, false, 0f, 1f);
        float daggerGood = ClashMath.PlayerPower(r, 0.8f, false, false, 3, true, 1f, 1.2f);
        // V3 P5: oran ~0.36 (< 0.58) artik ezici yenilgidir (V2'de tek yenilgi bandi vardi).
        Eq("hancer kotu zamanlama agir saldiriya ezilir", ClashBand.Crushed, ClashMath.Resolve(r, daggerBad, 1.5f));
        Check("hancer iyi zamanlama + Tempo + Vurgu ile karsi koyar", ClashMath.Resolve(r, daggerGood, 1.5f) >= ClashBand.Even, "guc=" + daggerGood);
        // Agir silahin fiziksel ustunlugu korunur.
        float greatsword = ClashMath.PlayerPower(r, 1.35f, true, false, 0, false, 0.5f, 1f);
        Check("buyuk kilic ortalama zamanlamayla normal vurusu ezer", ClashMath.Resolve(r, greatsword, 1f) == ClashBand.Overwhelm, "guc=" + greatsword);
        Check("zamanlama gucu artirir", ClashMath.PlayerPower(r, 1f, false, false, 0, false, 1f, 1f) > ClashMath.PlayerPower(r, 1f, false, false, 0, false, 0f, 1f));
        Eq("olgu eslemesi", CombatFactKind.ClashLost, ClashMath.FactOf(ClashBand.Lost));
    }

    // ───────────────────────── 9 ─────────────────────────
    private static void Impact()
    {
        ImpactRules r = new ImpactRules();
        ImpactPlan whiff = ImpactMath.Plan(r, new ImpactInput { whiff = true, weaponWeight = 1.5f, accent = true });
        Check("iska efekt almaz", whiff.cls == ImpactClass.None && whiff.hitstopSeconds == 0f);

        ImpactPlan dagger = ImpactMath.Plan(r, new ImpactInput { weaponWeight = 0.8f, counterMultiplier = 1f });
        Eq("hafif hancer isabeti", ImpactClass.Light, dagger.cls);
        Check("hafif isabet 15-30 ms", dagger.hitstopSeconds >= 0.015f && dagger.hitstopSeconds <= 0.03f, "sn=" + dagger.hitstopSeconds);
        Check("hafif isabet sarsmaz", dagger.shake01 == 0f && !dagger.slowMotion);

        ImpactPlan sword = ImpactMath.Plan(r, new ImpactInput { weaponWeight = 1f, counterMultiplier = 1f, tempoTier = 1 });
        Eq("normal kilic isabeti", ImpactClass.Normal, sword.cls);
        Check("normal isabet 30-50 ms", sword.hitstopSeconds >= 0.03f && sword.hitstopSeconds <= 0.05f, "sn=" + sword.hitstopSeconds);

        ImpactPlan hammer = ImpactMath.Plan(r, new ImpactInput { weaponWeight = 1.5f, heavyAttack = true, counterMultiplier = 1f });
        Eq("agir silah darbesi", ImpactClass.Heavy, hammer.cls);

        ImpactPlan accent = ImpactMath.Plan(r, new ImpactInput { weaponWeight = 1f, accent = true, counterMultiplier = 1.5f, tempoTier = 3, guardBreak = true });
        Eq("guclu Vurgu ozel sinif", ImpactClass.Special, accent.cls);
        Check("ozel darbe yavas cekim ister", accent.slowMotion);
        Check("siradan isabet ile ozel darbe ayni yogunlukta degil", accent.hitstopSeconds > sword.hitstopSeconds * 1.5f);

        ImpactPlan exec = ImpactMath.Plan(r, new ImpactInput { weaponWeight = 1f, execution = true, counterMultiplier = 1f });
        Eq("infaz", ImpactClass.Execution, exec.cls);

        // Sinirlayici: cok isabetli saldiri sinirsiz duraklatma uretmez; yavas cekimler arasi bosluk.
        ImpactLimiter lim = new ImpactLimiter(r);
        int stops = 0;
        for (int i = 0; i < 6; i++) if (lim.Apply(sword, 42, 1f).hitstopSeconds > 0f) stops++;
        Eq("saldiri basina duraklama siniri", r.maxHitstopsPerAttack, stops);
        Check("yeni saldiri yeniden duraklar", lim.Apply(sword, 43, 1f).hitstopSeconds > 0f);
        Check("ilk yavas cekim gecer", lim.Apply(accent, 50, 5f).slowMotion);
        Check("hemen ardindan ikincisi gecmez", !lim.Apply(accent, 51, 5.3f).slowMotion);
        Check("bosluk gecince yine gecer", lim.Apply(accent, 52, 5f + r.slowMotionMinInterval + 0.01f).slowMotion);
        ImpactPlan capped = lim.Apply(accent, 60, 20f);
        Check("siradan guclu darbe gercek zaman siniri", capped.hitstopSeconds + r.slowMotionRealSeconds <= r.maxOrdinaryRealMs / 1000f + 1e-4f);
    }

    // ───────────────────────── 10 ─────────────────────────
    private static void Effects()
    {
        NearEq("azaltmalar carpimsal", 0.51f, EffectMath.CombineReductions(new[] { 0.3f, 0.3f }));
        NearEq("azaltma tavani", EffectMath.MaxDamageReduction, EffectMath.CombineReductions(new[] { 0.5f, 0.5f, 0.5f, 0.5f }));
        NearEq("bos liste", 0f, EffectMath.CombineReductions(null));
        NearEq("toplam tavani", 0.2f, EffectMath.SumCapped(new[] { 0.15f, 0.15f }, 0.2f));

        BudgetPool p = new BudgetPool(10f);
        NearEq("havuz ekler", 6f, p.Add(6f));
        NearEq("havuz tavanda keser", 4f, p.Add(6f));
        Check("havuz dolu", p.IsFull);
        Check("yetersizse harcamaz", !new BudgetPool(10f, 3f).TrySpend(4f));
        NearEq("kismi harcama", 10f, p.Take(25f));
        NearEq("bosaldi", 0f, p.Value);

        RepeatLimiter l = new RepeatLimiter();
        Check("ilk tetikleme", l.TryInterval(1, 2f, 0f));
        Check("aralik dolmadan yok", !l.TryInterval(1, 2f, 1f));
        Check("aralik dolunca var", l.TryInterval(1, 2f, 2.1f));
        Check("oda basina bir", l.TryCount(9, 1) && !l.TryCount(9, 1));
        l.Reset();
        Check("oda degisince yenilenir", l.TryCount(9, 1));
    }
}
