using System;
using System.Collections.Generic;

// F6 "Edge" grubu (Cadence/Overdrive/Iblis agaclarinin 42 perk'i) saf kural kontrolleri: kayit, Akis (Virtuoz), Staccato ve
// toparlanma kisaltmasinin alt sinirlari, Fermata, Hazne rezervi (depolama, aktarim, Ikinci Zirve), Kan Ayini (muhur, borc,
// alan, ahit), kucuk sinirlayicilar. Unity tarafi (davranislar, ses/parlama, oyuncu kancalari) burada calismaz.
public static partial class Program
{
    static void EdgePerkGroups()
    {
        Group("E1 Edge perk kaydi", EdRegistry);
        Group("E2 Akis (C22/C24/C26)", EdFlow);
        Group("E3 Staccato ve toparlanma kisaltmasi alt sinirlari", EdStaccato);
        Group("E4 Fermata", EdFermata);
        Group("E5 Hazne rezervi (O14-O18)", EdReserve);
        Group("E6 Kan Ayini (I06-I10)", EdBlood);
        Group("E7 Kucuk sinirlayicilar (Yan perk'ler)", EdMisc);
    }

    private static CombatFact EdFact(CombatFactKind kind, long root, ThreatQuality q = ThreatQuality.Normal, int depth = 0, float t = 0f)
    {
        return new CombatFact { kind = kind, rootId = root, quality = q, enemyId = 7, depth = depth, time = t, magnitude = 5f };
    }

    // ───────────────────────── E1 ─────────────────────────
    private static void EdRegistry()
    {
        Eq("Edge kimlik sayisi", 42, PerkRegistry.EdgeIds.Length);
        bool all = true, impl = true, acts = true;
        string miss = null;
        HashSet<string> uniq = new HashSet<string>();
        foreach (string id in PerkRegistry.EdgeIds)
        {
            uniq.Add(id);
            if (!PerkRegistry.Has(id)) { all = false; miss = id; continue; }
            PerkDef d = PerkCatalog.Get(id);
            if (d == null || !d.implemented) { impl = false; miss = id; }
            PerkEntry e = PerkRegistry.Find(id);
            if (e.stats.Length == 0 && e.triggers.Length == 0 && string.IsNullOrEmpty(e.behaviour)) { acts = false; miss = id; }
        }
        Check("42 kimlik tekil", uniq.Count == 42);
        Check("PerkRegistry.Has: 42 Edge perk'in hepsi", all, miss);
        Check("hepsi katalogda implemented", impl, miss);
        Check("her kayit bir etki tasir", acts, miss);

        bool trees = true;
        foreach (string id in PerkRegistry.EdgeIds)
        {
            PerkDef d = PerkCatalog.Get(id);
            if (d == null) continue;
            char c = id[0];
            if (c != 'C' && c != 'O' && c != 'I') trees = false;
        }
        Check("yalniz Cadence/Overdrive/Iblis agaclari", trees);

        // C19 Kalp Hafizasi: oda basina bir kez, yalniz birincil ve gercek tehdit.
        PerkTriggerGate g = new PerkTriggerGate(PerkRegistry.Find("C19").triggers[0]);
        Check("C19: ikincil olgu kabul edilmez", !g.Accept(EdFact(CombatFactKind.HeartTriggered, 1, depth: 1), 0, 1f));
        Check("C19: tehditsiz jeton kabul edilmez", !g.Accept(EdFact(CombatFactKind.HeartTriggered, 2, ThreatQuality.None), 0, 1f));
        Check("C19: ilk gecerli jeton", g.Accept(EdFact(CombatFactKind.HeartTriggered, 3), 0, 2f));
        Check("C19: ayni odada ikinci jeton yok", !g.Accept(EdFact(CombatFactKind.HeartTriggered, 4), 0, 500f));
        g.Reset();
        Check("C19: yeni odada yeniden", g.Accept(EdFact(CombatFactKind.HeartTriggered, 5), 0, 501f));
        Check("C19 Tempo'su ikincil kapsamda (OffenseTempo)", PerkRegistry.Find("C19").triggers[0].effect == PerkTriggerEffect.OffenseTempo);
    }

    // ───────────────────────── E2 ─────────────────────────
    private static void EdFlow()
    {
        FlowMeter f = new FlowMeter();
        Check("bos Akis", f.Stacks == 0);
        f.Push(FlowAction.Attack, 0f);
        Eq("farkli eylem +1", 1, f.Stacks);
        FlowPush rep = f.Push(FlowAction.Attack, 0.5f);
        Check("ayni eylemin tekrari yigin vermez", !rep.gained && f.Stacks == 1);
        f.Push(FlowAction.Attack, 3f);
        f.Push(FlowAction.Attack, 3.4f);
        f.Tick(3.6f);
        Eq("tekrar sureyi yenilemez: taban sure dolunca Akis biter", 0, f.Stacks);

        f.Reset();
        float t = 0f;
        FlowAction[] seq = { FlowAction.Attack, FlowAction.Parry, FlowAction.Dodge, FlowAction.Attack, FlowAction.Clash, FlowAction.Accent, FlowAction.Parry };
        foreach (FlowAction a in seq) { f.Push(a, t); t += 0.5f; }
        Eq("en cok 5 yigin", 5, f.Stacks);
        NearEq("gecis kaymasi 5 x 0.024", -0.12f, f.WindowShift01);
        Check("tavanli kayma istatistik sinirinda (-0.2)", f.WindowShift01 >= PerkStatTable.Info(PerkStat.RecoveryWindowShiftAdd).min);
        f.Hurt(false, t);
        Eq("hafif darbe 2 yigin dusurur", 3, f.Stacks);
        f.Hurt(true, t);
        Eq("agir darbe Akis'i sifirlar", 0, f.Stacks);
        Check("ikincil olgu turu Akis eylemi degil", FlowMeter.ActionOf(CombatFactKind.PulseOverlap) == FlowAction.None);

        // C24 Crescendo: yalniz yeni (son iki eylemde olmayan) eylem uzatir; kalan sure tavanli.
        FlowMeter c = new FlowMeter { extendOnNovel = true };
        c.Push(FlowAction.Attack, 0f);   // A
        c.Push(FlowAction.Parry, 0f);    // P (yeni) -> uzar
        float e1 = c.ExpiresAt;
        c.Push(FlowAction.Attack, 0f);   // A son ikide -> farkli ama yeni degil: uzamaz
        NearEq("son iki eylemden biri uzatmaz", e1, c.ExpiresAt);
        for (int i = 0; i < 20; i++) c.Push(i % 2 == 0 ? FlowAction.Dodge : FlowAction.Clash, 0f);
        Check("kalan sure tavani 7 sn", c.ExpiresAt <= 7f + 1e-4f);
        Check("yeni eylem gercekten uzatti", c.ExpiresAt > 3.5f);

        // C26 Kesintisiz Icra
        FlowMeter m = new FlowMeter { masteryEnabled = true };
        FlowAction[] five = { FlowAction.Attack, FlowAction.Parry, FlowAction.Dodge, FlowAction.Clash, FlowAction.Accent };
        FlowPush last = new FlowPush();
        for (int i = 0; i < five.Length; i++) last = m.Push(five[i], 0.1f * i);
        Check("tam Akis'ta ustalik baslar", last.masteryStarted && m.MasteryActive);
        float u0 = m.MasteryUntil;
        m.Push(FlowAction.Accent, 0.6f);
        NearEq("tekrar ustaligi uzatmaz", u0, m.MasteryUntil);
        m.Push(FlowAction.Attack, 0.7f);
        NearEq("yeni eylem +0.6 sn", u0 + 0.6f, m.MasteryUntil);
        for (int i = 0; i < 30; i++) m.Push(i % 3 == 0 ? FlowAction.Parry : (i % 3 == 1 ? FlowAction.Dodge : FlowAction.Clash), 0.8f);
        Check("ustalik toplam tavani 7 sn", m.MasteryUntil <= 0.4f + 7f + 1e-4f);
        m.Tick(50f);
        Check("ustalik bitince Akis sifir", !m.MasteryActive && m.Stacks == 0);
        for (int i = 0; i < five.Length; i++) m.Push(five[i], 51f + 0.1f * i);
        Check("bitis sonrasi bekleme: hemen yeniden baslamaz", !m.MasteryActive);
        m.Reset();
        for (int i = 0; i < five.Length; i++) m.Push(five[i], 100f + 0.1f * i);
        Check("bekleme dolunca yeniden", m.MasteryActive);
        m.Hurt(true, 101f);
        Check("agir darbe ustaligi bitirir", !m.MasteryActive);
    }

    // ───────────────────────── E3 ─────────────────────────
    private static void EdStaccato()
    {
        ActionRules rules = new ActionRules();
        ActionTimeline tl = new ActionTimeline();
        tl.Begin(ActionSpec.Make(ActionKind.Attack, 0.2f, 0.1f, 0.5f), ActionContext.Neutral, 0f);
        tl.ShiftWindows(0f, -0.2f);
        Check("hazirlik sonu (etkin evre) Dash yok", !tl.CanTransitionTo(ActionKind.Dash, 0.25f, rules));
        Check("etkin evrenin son ani Dash yok", !tl.CanTransitionTo(ActionKind.Dash, 0.2999f, rules));
        // Dash esigi 0.45 - 0.2 = 0.25 -> alt sinir 0.35: 0.3 + 0.5*0.35 = 0.475
        Check("alt sinirdan once Dash yok", !tl.CanTransitionTo(ActionKind.Dash, 0.47f, rules));
        Check("alt sinirda Dash acik", tl.CanTransitionTo(ActionKind.Dash, 0.4751f, rules));
        Check("ayni tur (kombo) farkli tur kaymasindan etkilenmez", !tl.CanTransitionTo(ActionKind.Attack, 0.55f, rules));

        ActionTimeline deep = new ActionTimeline();
        deep.Begin(ActionSpec.Make(ActionKind.Attack, 0.2f, 0.1f, 0.5f), ActionContext.Neutral, 0f);
        deep.ShiftWindows(-1f, -1f);
        NearEq("asiri kayma alt sinira takilir", 0.3f + 0.5f * rules.minRecovery01, deep.EarliestLegal(ActionKind.Dash, 0.3f, rules));

        StaccatoRule s = new StaccatoRule();
        NearEq("Staccato kaymasi", -0.2f, s.ShiftFor(10, false));
        NearEq("saldiri basina bir kez", 0f, s.ShiftFor(10, false));
        NearEq("ustalikta daha derin", -0.35f, s.ShiftFor(11, true));
        NearEq("kok yoksa yok", 0f, s.ShiftFor(0, false));

        // ShortenRecovery: hazirlikta yok, alt sinir korunur, etkin evre kisalmaz.
        ActionTimeline k = new ActionTimeline();
        k.Begin(ActionSpec.Make(ActionKind.Attack, 0.2f, 0.1f, 0.6f), ActionContext.Neutral, 0f);
        NearEq("hazirlikta kisaltma yok", 0f, k.ShortenRecovery(0.5f, 0.1f, rules.minRecovery01));
        float activeEnd = k.RecoveryStart;
        float cut = k.ShortenRecovery(0.35f, 0.25f, rules.minRecovery01);
        NearEq("etkin evrede: kalan toparlanmanin %35'i", 0.21f, cut);
        NearEq("etkin evre bitisi degismez", activeEnd, k.RecoveryStart);
        k.ShortenRecovery(1f, 0.3f, rules.minRecovery01);
        NearEq("toparlanma tabanin %35'inin altina inmez", 0.6f * rules.minRecovery01, k.Spec.recovery);
        ActionResolver ar = new ActionResolver(rules);
        NearEq("eylem yoksa resolver kisaltmasi 0", 0f, ar.ShortenRecovery(ActionKind.Attack, 0.5f, 0f));
        Check("eylem yoksa kaydirma yok", !ar.ShiftWindows(ActionKind.Parry, 0f, -0.3f));

        PerkStatSet st = new PerkStatSet();
        st.AddTimed(PerkStat.RecoveryWindowShiftAdd, -0.5f, 10f, "C22");
        NearEq("RecoveryWindowShiftAdd alt siniri -0.2", -0.2f, st.Resolve(PerkStat.RecoveryWindowShiftAdd, null, 1f));
    }

    // ───────────────────────── E4 ─────────────────────────
    private static void EdFermata()
    {
        FermataRule r = new FermataRule();
        float t = 0f;
        float paused = 0f;
        for (int i = 0; i < 40; i++) { if (r.Tick(true, t, 0.1f)) paused += 0.1f; t += 0.1f; }
        NearEq("Es penceresi basina en cok 1.8 sn", 1.8f, paused, 0.11f);
        Check("pencere kapaliyken durdurma yok", !r.Tick(false, t, 0.1f));
        t += 0.1f;
        Check("kapanistan sonra bekleme (6 sn)", !r.Tick(true, t + 1f, 0.1f));
        r.Tick(false, t + 1.1f, 0.1f);
        Check("bekleme dolunca yeniden", r.Tick(true, t + 7.5f, 0.1f));

        FlowMeter f = new FlowMeter();
        f.Push(FlowAction.Attack, 0f);
        f.Pause(2f, 0f);
        f.Tick(5f);
        Check("Pause Akis sayacini durdurur", f.Stacks == 1);
        f.Pause(100f, 5f);
        Check("Pause kalan sure tavanini asamaz", f.ExpiresAt <= 5f + f.maxRemaining + 1e-4f);
    }

    // ───────────────────────── E5 ─────────────────────────
    private static void EdReserve()
    {
        TempoReserve r = new TempoReserve();
        NearEq("fazla Tempo %60 depolanir", 6f, r.Store(10f));
        NearEq("eylem basina tavan 12", 12f, r.Store(100f));
        r.Store(100f);
        NearEq("kapasite 30", 30f, r.Value);
        NearEq("dolu rezerv depolamaz", 0f, r.Store(10f));
        NearEq("bos ya da negatif fazla depolanmaz", 0f, r.Store(0f));
        r.SetCapacity(50f);
        r.conversion = 0.75f;
        NearEq("O15: %75 donusum", 7.5f, r.Store(10f));
        r.Leak(2f);
        NearEq("O15 yokken sizinti 0.5/sn", 36.5f, r.Value);

        // Aktarim (O16): elle ve otomatik ayni kurallar ve ortak bekleme.
        TempoReserve q = new TempoReserve { capacity = 50f };
        q.SetValue(40f);
        NearEq("otomatik: kritik Tempo degilse yok", 0f, q.PlanRelease(30f, 100f, 0f, false, true, false));
        NearEq("otomatik: savas disinda yok", 0f, q.PlanRelease(10f, 100f, 0f, false, false, false));
        NearEq("elle: Tempo tavana yakinsa yok", 0f, q.PlanRelease(97f, 100f, 0f, true, true, false));
        NearEq("Ikinci Zirve surerken aktarim yok", 0f, q.PlanRelease(10f, 100f, 0f, true, true, true));
        NearEq("elle aktarim en cok 30", 30f, q.Release(50f, 100f, 0f, true, true, false));
        NearEq("ortak bekleme: otomatik da bekler", 0f, q.PlanRelease(5f, 100f, 1f, false, true, false));
        q.SetValue(9f);
        NearEq("en az 10 rezerv gerekir", 0f, q.PlanRelease(5f, 100f, 100f, false, true, false));
        q.SetValue(20f);
        NearEq("aktarim Tempo tavaniyla sinirli", 8f, q.Release(92f, 100f, 100f, true, true, false));

        // O17
        TempoReserve h = new TempoReserve();
        h.SetValue(30f);
        NearEq("agir darbe kaybinin %60'i", 6f, h.AbsorbHeavyLoss(10f));
        NearEq("darbe basina tavan 20", 20f, h.AbsorbHeavyLoss(100f));
        NearEq("rezerv kadar", 4f, h.AbsorbHeavyLoss(100f));

        // O18 Ikinci Zirve: tam rezerv, kendini beslemez, bekleme.
        TempoReserve z = new TempoReserve();
        SecondPeak p = new SecondPeak(z);
        z.SetValue(20f);
        Check("rezerv dolu degilken baslamaz", !p.TryStart(0f));
        z.SetValue(30f);
        Check("tam rezervle baslar", p.TryStart(0f));
        NearEq("surerken depolama kapali (kendini beslemez)", 0f, z.Store(50f));
        NearEq("kayip rezervden odenir", 3f, p.PayLoss(3f));
        p.Tick(1f, 1f);
        NearEq("en az 5/sn erime", 22f, z.Value);
        p.Tick(2f, 100f);
        Check("rezerv bitince biter", !p.Active && z.Value <= 0f);
        Check("bitince depolama yeniden acik", !z.StoringBlocked);
        z.SetValue(30f);
        Check("bitis sonrasi bekleme", !p.TryStart(5f));
        Check("bekleme dolunca", p.TryStart(14.1f));
        p.Tick(30f, 0.01f);
        Check("sure dolunca biter", !p.Active);
    }

    // ───────────────────────── E6 ─────────────────────────
    private static void EdBlood()
    {
        CombatFactBus bus = new CombatFactBus();
        BloodSeals s = new BloodSeals();
        NearEq("bedel mevcut canin %10'u (en az 5)", 8f, s.PlanCost(80f, 100f, 0f));
        NearEq("dusuk canda en az 5", 5f, s.PlanCost(30f, 100f, 0f));
        NearEq("cani %20 altina indiremez", 0f, s.PlanCost(24f, 100f, 0f));
        Check("muhur olusur", s.AddSeal(8f, 0f));
        NearEq("feda beklemesi", 0f, s.PlanCost(80f, 100f, 1f));
        s.AddSeal(7f, 2f); s.AddSeal(6f, 4f);
        NearEq("en cok 3 muhur", 0f, s.PlanCost(80f, 100f, 10f));
        Check("dorduncu muhur yok", !s.AddSeal(5f, 10f) && s.Count == 3);
        float paid;
        Check("en eski muhur harcanir", s.TryTake(5f, out paid) && Math.Abs(paid - 8f) < 1e-4f);
        s.Expire(30f);
        Check("muhurlerin omru", s.Count == 0);
        Eq("feda olgu yayimlamaz (XP/Tempo/hasar alma yok)", 0, bus.PublishedCount);

        BloodDebt d = new BloodDebt();
        d.Mark(7, 10f, 100, 0f);
        NearEq("isaretleyen isabet geri vermez", 0f, d.OnHit(7, 100, 0.1f));
        NearEq("baska dusman geri vermez", 0f, d.OnHit(8, 101, 0.2f));
        NearEq("karsi saldiri %30", 3f, d.OnHit(7, 101, 0.3f));
        NearEq("ayni kok iki kez yok", 0f, d.OnHit(7, 101, 0.35f));
        float total = 3f;
        for (int i = 0; i < 10; i++) total += d.OnHit(7, 200 + i, 0.4f + i * 0.1f);
        NearEq("toplam geri kazanim odenen bedelle sinirli", 10f, total);
        Check("borc tamamlandi", d.Completed && !d.Active);
        BloodDebt late = new BloodDebt();
        late.Mark(7, 10f, 1, 0f);
        NearEq("isaret suresi dolunca yok", 0f, late.OnHit(7, 2, 9f));

        BloodField f = new BloodField();
        Check("alan acilir", f.TryOpen(0f, 0f, 0f));
        NearEq("alanin disindan iyilesme yok", 0f, f.OnHit(1, 5f, 0f, 0.1f));
        float healed = 0f;
        for (int i = 0; i < 10; i++) healed += f.OnHit(2 + i, 1f, 1f, 0.2f + 0.1f * i);
        NearEq("alanin toplam butcesi 16", 16f, healed);
        Check("butce bitince alan kapanir", !f.Active);
        Check("alan beklemesi", !f.TryOpen(0f, 0f, 3f));
        Check("bekleme sonrasi", f.TryOpen(0f, 0f, 6.1f));
        f.Tick(20f);
        Check("sure dolunca alan kapanir", !f.Active);

        // I10 Kizil Ahit
        CrimsonPact pact = new CrimsonPact();
        pact.Start(7, 100f, false, 80f);
        NearEq("azami canin %25'i muhurlu", 25f, pact.CurrentSeal);
        pact.Tick(5f, false);
        pact.OnBalanceBroken(7);
        Check("normal hedefte denge kirmak zafer degil", pact.Active);
        pact.OnTargetKilled(7);
        Check("sure icinde oldurme zafer", pact.State == PactState.Won);
        NearEq("zafer: muhurlu kapasitenin %60'i iyilesir", 15f, pact.Settle());
        NearEq("ahit kapaninca muhur yok", 0f, pact.CurrentSeal);

        pact.Start(7, 100f, false, 80f);
        pact.Tick(12.5f, false);
        Check("sure dolunca basarisiz", pact.State == PactState.Failed);
        NearEq("basarisizlikta iyilesme yok", 0f, pact.Settle());

        pact.Start(9, 100f, true, 1000f);
        pact.Tick(30f, true);
        Check("boss senaryolu aradayken zamanlayici islemez", pact.Active && pact.Elapsed == 0f);
        pact.OnDirectDamage(9, 100f);
        Check("boss: hedefin %12'si dolmadan zafer yok", pact.Active);
        pact.OnDirectDamage(9, 25f);
        Check("boss: %12 dogrudan hasar zafer", pact.State == PactState.Won);
        pact.Settle();
        pact.Start(9, 100f, true, 1000f);
        pact.OnBalanceBroken(9);
        Check("boss: bir kez denge kirmak zafer", pact.State == PactState.Won);
        pact.Settle();
        pact.Start(9, 100f, true, 1000f);
        pact.Fail();
        NearEq("oyuncu oldu/oda degisti: iyilesme yok", 0f, pact.Settle());

        PactLimiter lim = new PactLimiter();
        Check("normal odada ilk ahit", lim.CanStart(false, 0f));
        lim.NoteStarted(false, 0f);
        Check("normal odada oda basina bir kez", !lim.CanStart(false, 100f));
        lim.ResetRoom();
        Check("yeni odada yeniden", lim.CanStart(false, 101f));
        lim.NoteStarted(true, 0f);
        Check("boss beklemesi 25 sn", !lim.CanStart(true, 10f) && lim.CanStart(true, 25f));
    }

    // ───────────────────────── E7 ─────────────────────────
    private static void EdMisc()
    {
        OverhealReservoir o = new OverhealReservoir();
        NearEq("fazla iyilesme iyilestirmeyi degistirmez", 10f, o.Apply(10f, 2f, 0f));
        NearEq("fazlanin %50'si saklanir", 4f, o.Stored);
        NearEq("sonraki eksik cana bonus", 9f, o.Apply(5f, 20f, 1f));
        NearEq("bonus yalniz eksik cani doldurur (yeni fazla uretmez)", 0f, o.Stored);
        o.Apply(100f, 0f, 2f);
        NearEq("hazne tavani 12", 12f, o.Stored);
        NearEq("bonus eksik canla sinirli", 6f, o.Apply(5f, 6f, 3f));
        o.Apply(0.5f, 100f, 20f);
        NearEq("hazne suresi dolar", 0f, o.Stored);

        ThresholdReflex tr = new ThresholdReflex();
        Check("O13: tavanda tetik", tr.Observe(100f, 0f));
        Check("O13: tavanda kalmak yeniden tetiklemez", !tr.Observe(100f, 20f));
        Check("O13: 85 ustunde inip cikmak yetmez", !tr.Observe(90f, 21f) && !tr.Observe(100f, 22f));
        tr.Observe(80f, 23f);
        Check("O13: 85 altina inince yeniden", tr.Observe(100f, 24f));
        tr.Observe(80f, 25f);
        Check("O13: bekleme 8 sn", !tr.Observe(100f, 26f));

        QuietStart qs = new QuietStart();
        Check("C29: oda girisinde ilk saldiri", qs.TryConsume(0f));
        Check("C29: savas icinde yok", !qs.TryConsume(1f));
        Check("C29: 2.5 sn sessizlikten sonra", qs.TryConsume(3.6f));

        TierDropShield sh = new TierDropShield();
        NearEq("O12: dusus yokken koruma yok", 10f, sh.Apply(10f, false, 0f));
        sh.OnTierChanged(2, 1, 1f);
        NearEq("O12: agir darbe korunmaz", 10f, sh.Apply(10f, true, 1.5f));
        NearEq("O12: ilk hafif darbe yarim", 5f, sh.Apply(10f, false, 2f));
        NearEq("O12: dusus basina bir kez", 10f, sh.Apply(10f, false, 2.5f));
        sh.OnTierChanged(3, 1, 3f);
        NearEq("O12: bekleme icinde yeni dusus korumaz", 10f, sh.Apply(10f, false, 3.5f));

        DeepBreath db = new DeepBreath();
        db.Success(0f);
        db.Disturbed(0f);
        NearEq("O21: bekleme kisa", 0f, db.Tick(true, 1f));
        NearEq("O21: 1.6 sn sakin bekleme", 2.5f, db.Tick(true, 1.7f));
        NearEq("O21: bekleme suresi", 0f, db.Tick(true, 4f));
        DeepBreath idle = new DeepBreath();
        idle.Disturbed(0f);
        NearEq("O21: basari olmadan pasif bekleme odul vermez", 0f, idle.Tick(true, 5f));
        NearEq("O21: savas disinda yok", 0f, db.Tick(false, 100f));

        ClosingBeat cb = new ClosingBeat();
        cb.OnHealToken(6f, 1f);
        NearEq("C21: jetondan sonra son oldurme", 6f, cb.OnFinalKill(1.4f));
        NearEq("C21: oda basina bir kez", 0f, cb.OnHealToken(6f, 1.5f));
        cb.ResetRoom();
        cb.OnFinalKill(5f);
        NearEq("C21: pencere disi", 0f, cb.OnHealToken(6f, 6f));

        PatternBreakWatch pw = new PatternBreakWatch();
        pw.Observe(1, 0f);
        Check("C13: tek nota bozulma sayilmaz", !pw.Observe(0, 0.1f));
        pw.Observe(2, 0.2f);
        Check("C13: iki notalik kalip bozuldu", pw.Observe(0, 0.3f));
        pw.Observe(2, 0.4f);
        Check("C13: bekleme", !pw.Observe(0, 0.5f));
        pw.Observe(3, 6f);
        pw.OnAccent();
        Check("C13: vurgu bozulma degildir", !pw.Observe(0, 6.1f));

        RisingEdge re = new RisingEdge();
        Check("C12: ilk 'bir nota kala'", re.Observe(true));
        Check("C12: ayni durum tekrar ipucu vermez", !re.Observe(true));
        re.Observe(false);
        Check("C12: yeni zincir yeniden", re.Observe(true));

        KeyedLimiter kl = new KeyedLimiter { cooldown = 999f, perRoomMax = 2 };
        Check("I21: ilk", kl.TryUse(1, 0f));
        Check("I21: ayni tehdit iki kez yok", !kl.TryUse(1, 1f));
        Check("I21: ikinci", kl.TryUse(2, 2f));
        Check("I21: oda basina en cok 2", !kl.TryUse(3, 3f));
        kl.ResetRoom();
        Check("I21: yeni oda", kl.TryUse(3, 4f));
    }
}
