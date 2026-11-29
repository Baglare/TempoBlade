using System;
using System.Collections.Generic;

// Skill tree calisma katmani (F5b) saf mantik kontrolleri: istatistik birlesimi ve sinirlari, tetikleyici siniri,
// Temel perk kurallari, yeni olgu ureticileri ve XP defteri ile birlesimleri. Unity tarafi (PerkHooks, davranislar,
// oyuncu kancalari) burada calismaz; oynanis Play Mode'da dogrulanir.
public static partial class Program
{
    static void PerkRuntimeGroups()
    {
        Group("18 Perk istatistik birlesimi ve sinirlar", PkStats);
        Group("19 Perk tetikleyici siniri", PkTriggers);
        Group("20 Perk kaydi ve etkinlestirme", PkRegistry);
        Group("21 Temel perk kurallari", PkTemelRules);
        Group("22 Yeni olgu ureticileri ve XP", PkFactProducers);
    }

    private static CombatFact PkFact(CombatFactKind kind, long root, ThreatQuality q = ThreatQuality.Normal, int enemy = 7, int depth = 0, float t = 0f)
    {
        return new CombatFact { kind = kind, rootId = root, quality = q, enemyId = enemy, depth = depth, time = t, magnitude = 10f };
    }

    // ───────────────────────── 18 ─────────────────────────
    private static void PkStats()
    {
        PerkStatSet s = new PerkStatSet();
        NearEq("bos: Mult tabani 1", 1f, s.Resolve(PerkStat.DashCooldownMult, null, 0f));
        NearEq("bos: Add tabani 0", 0f, s.Resolve(PerkStat.CrossKindWindowShiftAdd, null, 0f));

        s.Add(new PerkStatMod(PerkStat.DashCooldownMult, 0.8f), "D01");
        NearEq("D01: bekleme x0.8", 0.8f, s.Resolve(PerkStat.DashCooldownMult, null, 0f));
        s.Add(new PerkStatMod(PerkStat.DashCooldownMult, 0.8f), "x");
        NearEq("carpimsal birlesim 0.8 x 0.8", 0.64f, s.Resolve(PerkStat.DashCooldownMult, null, 0f));
        s.Add(new PerkStatMod(PerkStat.DashCooldownMult, 0.5f), "y");
        NearEq("bekleme alt siniri 0.5 (sifir bekleme yok)", 0.5f, s.Resolve(PerkStat.DashCooldownMult, null, 0f));

        s.Clear();
        s.Add(new PerkStatMod(PerkStat.CrossKindWindowShiftAdd, -0.1f), "C03");
        s.Add(new PerkStatMod(PerkStat.CrossKindWindowShiftAdd, -0.1f), "a");
        NearEq("toplamsal birlesim", -0.2f, s.Resolve(PerkStat.CrossKindWindowShiftAdd, null, 0f));
        s.Add(new PerkStatMod(PerkStat.CrossKindWindowShiftAdd, -0.1f), "b");
        NearEq("toplamsal alt sinir -0.2", -0.2f, s.Resolve(PerkStat.CrossKindWindowShiftAdd, null, 0f));

        s.Clear();
        s.Add(new PerkStatMod(PerkStat.HealReceivedMult, 1.3f, PerkCondition.LowHealth), "H04");
        NearEq("kosul yokken kosullu katki sayilmaz", 1f, s.Resolve(PerkStat.HealReceivedMult, null, 0f));
        NearEq("kosul false", 1f, s.Resolve(PerkStat.HealReceivedMult, c => false, 0f));
        NearEq("kosul true (dusuk can)", 1.3f, s.Resolve(PerkStat.HealReceivedMult, c => c == PerkCondition.LowHealth, 0f));

        // Sureli katki: ayni kaynak birikmez, yenilenir; suresi dolunca duser.
        s.Clear();
        int v0 = s.Version;
        s.AddTimed(PerkStat.StaggerDurationMult, 0.6f, 5f, "P02");
        s.AddTimed(PerkStat.StaggerDurationMult, 0.6f, 6f, "P02");
        Check("sureli katki Version degistirmez", s.Version == v0);
        NearEq("sureli katki ust uste binmez", 0.6f, s.Resolve(PerkStat.StaggerDurationMult, null, 4f));
        NearEq("yenilenen bitis (5.5 hala gecerli)", 0.6f, s.Resolve(PerkStat.StaggerDurationMult, null, 5.5f));
        NearEq("suresi dolan katki duser", 1f, s.Resolve(PerkStat.StaggerDurationMult, null, 6f));

        // P02 (sureli) x O03 (kosullu) x H03 (sabit) sendeleme: alt sinir 0.4.
        s.Clear();
        s.Add(new PerkStatMod(PerkStat.StaggerDurationMult, PerkRegistry.H03Stagger), "H03");
        s.Add(new PerkStatMod(PerkStat.StaggerDurationMult, PerkRegistry.O03Stagger, PerkCondition.HighTempo), "O03");
        s.AddTimed(PerkStat.StaggerDurationMult, PerkRegistry.P02Stagger, 10f, "P02");
        NearEq("H03 x O03 x P02 alt sinirda (0.294 -> 0.4)", 0.4f, s.Resolve(PerkStat.StaggerDurationMult, c => true, 1f));
        NearEq("dusuk Tempoda O03 yok: 0.7 x 0.6", 0.42f, s.Resolve(PerkStat.StaggerDurationMult, c => false, 1f));

        s.Clear();
        s.Add(new PerkStatMod(PerkStat.IncomingDamageMult, 0.1f), "z");
        NearEq("hasar azaltma tavani EffectMath (en cok %75)", 1f - EffectMath.MaxDamageReduction, s.Resolve(PerkStat.IncomingDamageMult, null, 0f));
        s.Add(new PerkStatMod(PerkStat.LifeStealMult, 5f), "w");
        NearEq("can calma ust siniri 2", 2f, s.Resolve(PerkStat.LifeStealMult, null, 0f));
        Check("Version sabit katkida artar", s.Version > v0);

        bool sane = true;
        string bad = null;
        foreach (PerkStat k in Enum.GetValues(typeof(PerkStat)))
        {
            PerkStatInfo i = PerkStatTable.Info(k);
            bool nameMult = k.ToString().EndsWith("Mult");
            if (i.min > i.baseValue || i.max < i.baseValue || i.multiplicative != nameMult) { sane = false; bad = k.ToString(); }
        }
        Check("her anahtar: min <= taban <= max, ad kurali (Mult/Add)", sane, bad);

        ActionRules a = new ActionRules();
        Check("Dash bekleme tabani >= ActionRules.minCooldown01", PerkStatTable.Info(PerkStat.DashCooldownMult).min >= a.minCooldown01);
        Check("savunma toparlanma tabani >= minRecovery01", PerkStatTable.Info(PerkStat.DefenseRecoveryMult).min >= a.minRecovery01);
        Check("Dash sonrasi hazirlik tabani >= minWindup01", PerkStatTable.Info(PerkStat.PostDashAttackWindupMult).min >= a.minWindup01);
        Check("saldiri toparlanma tabani >= minRecovery01", PerkStatTable.Info(PerkStat.AttackRecoveryMult).min >= a.minRecovery01);
    }

    // ───────────────────────── 19 ─────────────────────────
    private static void PkTriggers()
    {
        PerkTriggerGate g = new PerkTriggerGate(new PerkTriggerDef(PerkTriggerEffect.DefenseTempoBonus, 3f, CombatFactKind.Dodge));
        Check("ikincil olgu tetiklemez (kendi ciktisiyla dongu yok)", !g.Accept(PkFact(CombatFactKind.Dodge, 1, depth: 1), 0, 0f));
        CombatFact parent = PkFact(CombatFactKind.Dodge, 2);
        Check("birincil olgu tetikler", g.Accept(parent, 0, 0f));
        Check("ayni kok ikinci kez sayilmaz", !g.Accept(parent, 0, 0.1f));
        Check("Child(...) ikincil: tetiklemez", !g.Accept(CombatFactBus.Child(parent, CombatFactKind.Dodge), 0, 0.2f));
        Check("gercek tehdit yoksa tetiklemez", !g.Accept(PkFact(CombatFactKind.Dodge, 3, ThreatQuality.None), 0, 0f));
        Check("baska tur tetiklemez", !g.Accept(PkFact(CombatFactKind.Parry, 4), 0, 0f));

        PerkTriggerGate n2 = new PerkTriggerGate(new PerkTriggerDef(PerkTriggerEffect.CooldownRefundFraction, 0.3f, CombatFactKind.Dodge) { everyN = 2 });
        bool[] seq = { n2.Accept(PkFact(CombatFactKind.Dodge, 10), 0, 0f), n2.Accept(PkFact(CombatFactKind.Dodge, 11), 0, 1f),
            n2.Accept(PkFact(CombatFactKind.Dodge, 12), 0, 2f), n2.Accept(PkFact(CombatFactKind.Dodge, 13), 0, 3f) };
        Check("N'de bir: 2. ve 4. olgu", !seq[0] && seq[1] && !seq[2] && seq[3]);
        n2.Accept(PkFact(CombatFactKind.Dodge, 14), 0, 4f);
        n2.Reset();
        Check("Reset sayaci sifirlar", !n2.Accept(PkFact(CombatFactKind.Dodge, 15), 0, 5f) && n2.Counter == 1);

        PerkTriggerGate iv = new PerkTriggerGate(new PerkTriggerDef(PerkTriggerEffect.TimedStat, 1.15f, CombatFactKind.TierUp) { requireThreat = false, minInterval = 3f });
        bool i0 = iv.Accept(PkFact(CombatFactKind.TierUp, 20, ThreatQuality.None), 0, 0f);
        bool i1 = iv.Accept(PkFact(CombatFactKind.TierUp, 21, ThreatQuality.None), 0, 1f);
        bool i2 = iv.Accept(PkFact(CombatFactKind.TierUp, 22, ThreatQuality.None), 0, 3.5f);
        Check("en kisa aralik: 0 evet, 1 hayir, 3.5 evet", i0 && !i1 && i2);
        Check("ikincil kademe olgusu (perk Tempo'su) O02'yi tetiklemez",
            !iv.Accept(PkFact(CombatFactKind.TierUp, 23, ThreatQuality.None, depth: 1), 0, 10f));

        PerkTriggerGate kill = new PerkTriggerGate(PerkRegistry.Find("O04").triggers[0]);
        Check("O04: T1'de oldurme bonusu yok", !kill.Accept(PkFact(CombatFactKind.Kill, 30), 1, 0f));
        Check("O04: T2'de oldurme bonusu", kill.Accept(PkFact(CombatFactKind.Kill, 31), 2, 0f));
        Check("O04: ikincil oldurme (jeton) bonus vermez", !kill.Accept(PkFact(CombatFactKind.Kill, 32, depth: 1), 3, 0f));
    }

    // ───────────────────────── 20 ─────────────────────────
    private static void PkRegistry()
    {
        List<string> temel = new List<string>();
        foreach (PerkDef p in PerkCatalog.All) if (p.kind == PerkKind.Temel) temel.Add(p.id);
        Eq("katalogda 30 Temel perk", 30, temel.Count);
        bool allTemelRegistered = true;
        string missing = null;
        foreach (string id in temel) if (!PerkRegistry.Has(id)) { allTemelRegistered = false; missing = id; }
        Check("30 Temel perk'in hepsi kayitli", allTemelRegistered, missing);

        // F6: Yan ve uzmanlasma perk'leri de kaydolur (PerkRegistry.Guard.cs / .Edge.cs); Temel sayisi sabit kalir.
        bool allImplemented = true;
        int temelRegistered = 0;
        foreach (string id in PerkRegistry.Ids)
        {
            PerkDef d = PerkCatalog.Get(id);
            if (d == null || !d.implemented) { allImplemented = false; missing = id; }
            else if (d.kind == PerkKind.Temel) temelRegistered++;
        }
        Check("kayitli her perk katalogda ve implemented", allImplemented, missing);
        Eq("kayitli Temel sayisi", 30, temelRegistered);

        bool everyEntryDoesSomething = true;
        foreach (string id in PerkRegistry.Ids)
        {
            PerkEntry e = PerkRegistry.Find(id);
            if (e.stats.Length == 0 && e.triggers.Length == 0 && string.IsNullOrEmpty(e.behaviour)) { everyEntryDoesSomething = false; missing = id; }
        }
        Check("her kayit en az bir etki tasir", everyEntryDoesSomething, missing);

        List<string> unlocked = new List<string> { "D01", "H01", "I01", "D01", "X99", "D28", "C05" };
        List<string> demon = PerkRegistry.FilterActivatable(unlocked, SkillFormKind.Demon);
        Check("Iblis formunda Insan perk'i aktiflesmez", !demon.Contains("H01") && demon.Contains("I01"));
        Check("yinelenen ve bilinmeyen kimlik ayiklanir", demon.FindAll(x => x == "D01").Count == 1 && !demon.Contains("X99"));
        Check("kayitsiz perk aktiflesmez (D28)", !demon.Contains("D28"));
        WithUnimplemented(new[] { "D06" }, () =>
            Check("implemented olmayan perk aktiflesmez (D06 gecici kapali)", !PerkRegistry.FilterActivatable(new List<string> { "D06" }, SkillFormKind.None).Contains("D06")));
        List<string> none = PerkRegistry.FilterActivatable(unlocked, SkillFormKind.None);
        Check("form secilmeden form perk'i yok", !none.Contains("H01") && !none.Contains("I01") && none.Contains("C05"));

        // Aktif perk listesi kurallardan: pasif formun perk'leri listede yok.
        SkillTreeSaveState s = SkState();
        s.human.unlockedPerkIds.Add("H01");
        s.demon.unlockedPerkIds.Add("I01");
        s.BaseEntry(SkillTreeIds.Dash).unlockedPerkIds.Add("D02");
        List<string> act = PerkRegistry.FilterActivatable(new SkillTreeRules().ActivePerks(s, SkillFormKind.Human), SkillFormKind.Human);
        Check("aktif: temel agac + aktif form", act.Contains("D02") && act.Contains("H01") && !act.Contains("I01"));
    }

    // ───────────────────────── 21 ─────────────────────────
    private static void PkTemelRules()
    {
        // D01/D02/P01/P03/P04/C01/C02/C04/H01/H02/H04/H05/I01/I02/I04/I05: kayitli istatistik
        PkStatIs("D01", PerkStat.DashCooldownMult, 0.8f);
        PkStatIs("D02", PerkStat.DashDistanceMult, 1.2f);
        PkStatIs("D03", PerkStat.PostDashAttackWindupMult, 0.8f);
        Check("D03 yalniz Dash sonrasi", PerkRegistry.Find("D03").stats[0].condition == PerkCondition.AfterDash);
        PkStatIs("P01", PerkStat.ParryWindowMult, 1.2f);
        PkStatIs("P03", PerkStat.DefenseRecoveryMult, 0.75f);
        PkStatIs("P04", PerkStat.ParryFailTempoLossMult, 0.5f);
        PkStatIs("P05", PerkStat.DefenseBalanceDamageAdd, 0.3f);
        PkStatIs("C01", PerkStat.TempoDecayMult, 0.8f);
        PkStatIs("C02", PerkStat.NoteMemoryMult, 1.25f);
        PkStatIs("C03", PerkStat.CrossKindWindowShiftAdd, -0.1f);
        PkStatIs("C04", PerkStat.RestTempoLossMult, 0.5f);
        PkStatIs("H01", PerkStat.DebuffDurationMult, 0.75f);
        PkStatIs("H02", PerkStat.DashSteerDegreesAdd, 360f);
        PkStatIs("H03", PerkStat.StaggerDurationMult, 0.7f);
        PkStatIs("H04", PerkStat.HealReceivedMult, 1.3f);
        Check("H04 yalniz dusuk canda", PerkRegistry.Find("H04").stats[0].condition == PerkCondition.LowHealth);
        PkStatIs("H05", PerkStat.HumanHeartPowerMult, 1.25f);
        PkStatIs("I01", PerkStat.LifeStealMult, 1.3f);
        PkStatIs("I02", PerkStat.ShadowContactRadiusMult, 1.25f);
        PkStatIs("I04", PerkStat.ChainCarryAdd, 0.3f);
        PkStatIs("I05", PerkStat.DemonHeartPowerMult, 1.25f);
        Check("O03 yuksek Tempoda iki anahtar", PerkRegistry.Find("O03").stats.Length == 2
            && PerkRegistry.Find("O03").stats[0].condition == PerkCondition.HighTempo);

        // D04 / I03: perk Tempo'su Savunma Butcesinden gecer (butceyi asamaz).
        DefenseBudget b = new DefenseBudget(new TempoEconomyRules());
        float total = 0f;
        for (int i = 0; i < 8; i++) total += b.GrantDefense(b.BaseGain(CombatFactKind.Dodge) + PerkRegistry.D04DodgeTempo).tempo;
        Check("D04: 8 kacinma toplami butceyi asamaz", total <= b.Max + 1e-3f, "toplam=" + total);
        DefenseBudget b2 = new DefenseBudget(new TempoEconomyRules());
        float first = b2.GrantDefense(b2.BaseGain(CombatFactKind.Dodge) + PerkRegistry.D04DodgeTempo).tempo;
        NearEq("D04: ilk kacinma 5 + 3", 8f, first);
        DefenseBudget b3 = new DefenseBudget(new TempoEconomyRules());
        float blood = b3.GrantDefense(b3.BaseGain(CombatFactKind.BloodAccept) + PerkRegistry.I03BloodTempo).tempo;
        NearEq("I03: Kanli Kabul 8 + 3 (butceden)", 11f, blood);
        CounterPower cp = new CounterPower(new TempoEconomyRules());
        float plain = new CounterPower(new TempoEconomyRules()).AddDefense(CombatFactKind.BloodAccept, 0f);
        float boosted = cp.AddDefense(CombatFactKind.BloodAccept, 0f, PerkRegistry.I03Counter);
        NearEq("I03: Karsilik Gucu x1.25", plain * 1.25f, boosted);
        CounterPower cap = new CounterPower(new TempoEconomyRules());
        for (int i = 0; i < 10; i++) cap.AddDefense(i % 2 == 0 ? CombatFactKind.BloodAccept : CombatFactKind.ClashWon, i, 2f);
        Check("Karsilik Gucu tavani korunur", cap.Multiplier <= new TempoEconomyRules().counterCap + 1e-4f);

        // D05: iade bekleme defterinin siniriyla.
        ActionRules ar = new ActionRules();
        CooldownLedger cd = new CooldownLedger(ar);
        string dash = CooldownLedger.KeyOf(ActionKind.Dash);
        cd.Start(dash, 1f, 0f);
        float r1 = cd.ReduceFraction(dash, PerkRegistry.D05RefundFraction, 0f);
        NearEq("D05: %30 iade", 0.3f, r1);
        cd.ReduceFraction(dash, PerkRegistry.D05RefundFraction, 0f);
        float r3 = cd.ReduceFraction(dash, PerkRegistry.D05RefundFraction, 0f);
        Check("D05: bekleme basina iade siniri (2)", r3 == 0f);
        Check("D05: alt sinir minCooldown01", cd.Remaining(dash, 0f) >= 1f * ar.minCooldown01 - 1e-4f, "kalan=" + cd.Remaining(dash, 0f));

        // P03 / H03: minimum toparlanma korunur.
        ActionSpec parry = ActionSpec.Make(ActionKind.Parry, 0.1f, 0.2f, 0.2f);
        NearEq("P03: toparlanma x0.75", 0.15f, parry.Scaled(1f, PerkRegistry.P03DefenseRecovery, ar).recovery);
        float extreme = PerkStatTable.Clamp(PerkStat.DefenseRecoveryMult, 0.05f);
        Check("P03: asiri indirim tabanda", parry.Scaled(1f, extreme, ar).recovery >= 0.2f * ar.minRecovery01 - 1e-5f);
        Check("H03: sendeleme tabani 0.4", PerkStatTable.Clamp(PerkStat.StaggerDurationMult, 0.1f) >= 0.4f);

        // C03: yalniz farkli ture gecis erkenlesir; ayni tur ve etkin evre degismez.
        ActionTimeline t = new ActionTimeline();
        ActionSpec atk = ActionSpec.Make(ActionKind.Attack, 0.1f, 0.1f, 1f);
        atk.crossKindWindowShift01 = PerkRegistry.C03WindowShift;
        t.Begin(atk, ActionContext.Neutral, 0f);
        Check("C03: etkin evrede gecis yok", !t.CanTransitionTo(ActionKind.Parry, 0.15f, ar));
        Check("C03: Parry esigi 0.55 -> 0.45", t.CanTransitionTo(ActionKind.Parry, 0.2f + 0.46f, ar) && !t.CanTransitionTo(ActionKind.Parry, 0.2f + 0.44f, ar));
        Check("C03: kombo (ayni tur) esigi degismez 0.6", !t.CanTransitionTo(ActionKind.Attack, 0.2f + 0.58f, ar) && t.CanTransitionTo(ActionKind.Attack, 0.2f + 0.61f, ar));
        ActionTimeline t2 = new ActionTimeline();
        ActionSpec atk2 = ActionSpec.Make(ActionKind.Attack, 0.1f, 0.1f, 1f);
        atk2.crossKindWindowShift01 = -0.9f;
        t2.Begin(atk2, ActionContext.Neutral, 0f);
        Check("C03: kayma minRecovery01 altina inemez", !t2.CanTransitionTo(ActionKind.Dash, 0.2f + 0.3f, ar) && t2.CanTransitionTo(ActionKind.Dash, 0.2f + 0.36f, ar));

        // C05 Toparlanma
        PatternRecovery pr = new PatternRecovery { bonus = PerkRegistry.C05Tempo };
        pr.OnBreak(100);
        Check("C05: isabetsiz zincir kesilmesi silahlanmaz (bos kombo)", !pr.Armed);
        pr.OnRealHit(101, out float rw0);
        pr.OnBreak(102);
        Check("C05: gercek isabetli zincir kesilince silahlanir", pr.Armed && rw0 == 0f);
        pr.OnRealHit(102, out float rwSame);
        Check("C05: kesen kok olay odul almaz", rwSame == 0f && pr.Armed);
        pr.OnRealHit(103, out float rw1);
        pr.OnRealHit(104, out float rw2);
        Check("C05: sonraki ilk gercek isabet bir kez 4 Tempo", rw1 == PerkRegistry.C05Tempo && rw2 == 0f);

        // O01 Hararet
        HeatChain h = new HeatChain { perStep = PerkRegistry.O01PerStep, maxSteps = PerkRegistry.O01MaxSteps };
        float[] got = new float[7];
        for (int i = 0; i < 7; i++)
        {
            h.BeginAttack(200 + i, i * 0.5f);
            h.Landed(200 + i, i * 0.5f + 0.1f);
            got[i] = h.ConsumeBonus(200 + i);
        }
        Check("O01: 0, 0.6, 1.2, 1.8, 2.4, sonra tavan 2.4", Approx(got[0], 0f) && Approx(got[1], 0.6f) && Approx(got[2], 1.2f)
            && Approx(got[4], 2.4f) && Approx(got[6], 2.4f));
        Check("O01: saldiri basina bir kez", h.ConsumeBonus(206) == 0f);
        h.BeginAttack(300, 4f);
        Check("O01: isabetsiz saldiri bonus almaz", h.ConsumeBonus(300) == 0f);
        h.Break();
        h.BeginAttack(301, 4.2f); h.Landed(301, 4.3f);
        Check("O01: iska/hasar zinciri bozar", h.ConsumeBonus(301) == 0f && h.Chain == 1);
        h.BeginAttack(302, 9f); h.Landed(302, 9.1f);
        Check("O01: uzun ara zinciri bozar", h.ConsumeBonus(302) == 0f);

        // O05 Yukselis: ayni esigi tekrar gecerek farm yok.
        TierClimb c = new TierClimb { bonus = PerkRegistry.O05Tempo, window = PerkRegistry.O05Window };
        c.Observe(0, 0f);
        float u1 = c.OnTierUp(1, 2, 4f);
        float u2 = c.OnTierUp(2, 3, 5f);
        c.Observe(0, 6f);
        float u3 = c.OnTierUp(1, 2, 8f);
        Check("O05: T0'dan 6 sn icinde T2 ve T3 birer kez", u1 == PerkRegistry.O05Tempo && u2 == PerkRegistry.O05Tempo);
        Check("O05: dusup ayni esigi tekrar gecmek odul vermez", u3 == 0f);
        c.ResetEncounter();
        c.Observe(0, 20f);
        Check("O05: yeni odada yeniden", c.OnTierUp(1, 2, 21f) == PerkRegistry.O05Tempo);
        TierClimb slow = new TierClimb { window = 6f };
        slow.Observe(0, 0f);
        Check("O05: yavas yukselis odul vermez", slow.OnTierUp(1, 2, 10f) == 0f);
        Check("O05: T1 hedefi odul vermez", new TierClimb().OnTierUp(0, 1, 0f) == 0f);

        // I04, H02, H05/I05, respec
        Eq("I04: 5 tur x 0.3 -> 1", 1, PerkMath.CarryLoops(5, PerkRegistry.I04Carry));
        Eq("I04: 10 tur x 0.3 -> 3", 3, PerkMath.CarryLoops(10, PerkRegistry.I04Carry));
        Eq("I04: oran tavani 0.5", 5, PerkMath.CarryLoops(10, 0.9f));
        Eq("I04: perk yokken sifirlanir", 0, PerkMath.CarryLoops(7, 0f));
        float x = 1f, y = 0f;
        PerkMath.SteerTowards(ref x, ref y, 0f, 1f, 30f);
        NearEq("H02: adimda en cok 30 derece", 30f, (float)(Math.Atan2(y, x) * 180.0 / Math.PI), 0.05f);
        NearEq("H05/I05: jeton x1.25", 12.5f, PerkMath.HeartScaled(10f, PerkRegistry.H05HeartPower));
        NearEq("H05: Durus azaltmasi tavanda (0.7 x 1.25 -> 0.75)", 0.75f, PerkMath.HeartScaled(0.7f, 1.25f, EffectMath.MaxDamageReduction));
        NearEq("H05: Okuma penceresi yalniz bonus kismi (1.5 -> 1.625)", 1.625f, PerkMath.HeartScaledMultiplier(1.5f, 1.25f));
        Eq("respec bedeli 7 puan x 50", 350, PerkMath.RespecCost(7, 50));
        Eq("respec: puan yoksa bedel yok", 0, PerkMath.RespecCost(0, 50));
    }

    private static bool Approx(float a, float b) { return Math.Abs(a - b) < 1e-3f; }

    private static void PkStatIs(string id, PerkStat stat, float value)
    {
        PerkEntry e = PerkRegistry.Find(id);
        bool ok = e != null && e.stats.Length > 0 && e.stats[0].stat == stat && Math.Abs(e.stats[0].value - value) < 1e-4f;
        Check(id + ": " + stat + " = " + value, ok);
    }

    // ───────────────────────── 22 ─────────────────────────
    private static void PkFactProducers()
    {
        Check("zorlu kalip: 3 nota degil", !PerkMath.IsHardPattern(3, false));
        Check("zorlu kalip: 4 nota", PerkMath.IsHardPattern(4, false));
        Check("zorlu kalip: Es iceren", PerkMath.IsHardPattern(2, true));

        PeakHoldTracker p = new PeakHoldTracker { interval = 8f };
        bool a0 = p.Update(true, true, 0f), a1 = p.Update(true, true, 7.9f), a2 = p.Update(true, true, 8f), a3 = p.Update(true, true, 10f);
        bool a4 = p.Update(true, true, 16f);
        Check("PeakHeld: 8 sn'de bir", !a0 && !a1 && a2 && !a3 && a4);
        p.Update(true, false, 17f);
        Check("PeakHeld: savas disi sifirlar", !p.Update(true, true, 18f) && !p.Update(true, true, 25f) && p.Update(true, true, 26f));

        VariedChainTracker v = new VariedChainTracker();
        bool v1 = v.Push(ActionFamily.Attack, 0f), v2 = v.Push(ActionFamily.Attack, 0.5f), v3 = v.Push(ActionFamily.Parry, 1f);
        bool v4 = v.Push(ActionFamily.Dodge, 1.5f);
        Check("Varied: 3 farkli aile (tekrar saymaz)", !v1 && !v2 && !v3 && v4);
        v.Push(ActionFamily.Attack, 2f); v.Push(ActionFamily.Parry, 2.5f);
        Check("Varied: bekleme icinde ikinci olgu yok", !v.Push(ActionFamily.Clash, 3f));
        v.Push(ActionFamily.Attack, 10f); v.Push(ActionFamily.Parry, 10.5f); v.Break();
        Check("Varied: hata zinciri bozar", !v.Push(ActionFamily.Dodge, 11f));
        v.Reset();
        v.Push(ActionFamily.Attack, 20f); v.Push(ActionFamily.Parry, 21f);
        Check("Varied: uzun ara zinciri bozar", !v.Push(ActionFamily.Dodge, 25f));
        Check("Varied: hasar almak bozar, iska bozar", VariedChainTracker.Breaks(CombatFactKind.DamageTaken) && VariedChainTracker.Breaks(CombatFactKind.AttackWhiffed));
        Check("Varied: aile eslemesi", VariedChainTracker.FamilyOf(CombatFactKind.PerfectParry) == ActionFamily.Parry
            && VariedChainTracker.FamilyOf(CombatFactKind.ClashEven) == ActionFamily.Clash && VariedChainTracker.FamilyOf(CombatFactKind.Kill) == ActionFamily.None);

        OpeningTracker o = new OpeningTracker();
        o.Open(5, 10, 0f);
        Check("Opening: Parry'nin kendi koku kullanamaz", !o.TryUse(5, 10, 0.2f));
        Check("Opening: yeni saldiri acikligi kullanir", o.TryUse(5, 11, 1f));
        Check("Opening: aciklik basina bir kez", !o.TryUse(5, 12, 1.1f));
        o.Open(5, 20, 2f);
        Check("Opening: pencere disi", !o.TryUse(5, 21, 3.6f));
        Check("Opening: baska dusman", !o.TryUse(6, 21, 2.1f));
        Check("Opening: acan olgular", OpeningTracker.Opens(CombatFactKind.Parry) && OpeningTracker.Opens(CombatFactKind.ClashOverwhelm) && !OpeningTracker.Opens(CombatFactKind.ClashEven));

        // Defterle: yeni olgular tabloda XP verir; ikincil kademe olgusu XP vermez.
        SkillTreeSaveState s = SkState(0);
        SkillXpLedger L = new SkillXpLedger(s);
        SkillTreeRules R = new SkillTreeRules();
        L.Handle(PkFact(CombatFactKind.PeakHeld, 1, ThreatQuality.Normal, 0), SkillFormKind.None, 2);
        Eq("PeakHeld T2'de XP yok", 0, R.GetXp(s, SkillTreeIds.Overdrive));
        L.Handle(PkFact(CombatFactKind.PeakHeld, 2, ThreatQuality.Normal, 0), SkillFormKind.None, 3);
        Eq("PeakHeld T3'te Overdrive 15", 15, R.GetXp(s, SkillTreeIds.Overdrive));
        L.Handle(PkFact(CombatFactKind.TierUp, 3, ThreatQuality.Normal, 0, depth: 1), SkillFormKind.None, 3);
        Eq("ikincil kademe artisi (perk Tempo'su) XP vermez", 15, R.GetXp(s, SkillTreeIds.Overdrive));
        L.Handle(PkFact(CombatFactKind.VariedActionChain, 4, ThreatQuality.Normal, 0), SkillFormKind.None, 0);
        Eq("VariedActionChain Cadence 8", 8, R.GetXp(s, SkillTreeIds.Cadence));
        L.Handle(PkFact(CombatFactKind.PatternCompleted, 5, ThreatQuality.Normal, 0), SkillFormKind.None, 0);
        L.Handle(PkFact(CombatFactKind.HardPatternCompleted, 5, ThreatQuality.Normal, 0), SkillFormKind.None, 0);
        Eq("kalip + zorlu kalip ayni kok: 8 + 22 (cift odul yok)", 30, R.GetXp(s, SkillTreeIds.Cadence));
        L.Handle(PkFact(CombatFactKind.PatternCompleted, 6, ThreatQuality.None, 0), SkillFormKind.None, 0);
        Eq("bosluga kalip (tehdit yok) XP vermez", 30, R.GetXp(s, SkillTreeIds.Cadence));
        L.Handle(PkFact(CombatFactKind.OpeningUsed, 7, ThreatQuality.Normal, 0), SkillFormKind.None, 0);
        Eq("OpeningUsed Dash 8", 8, R.GetXp(s, SkillTreeIds.Dash));
        L.Handle(PkFact(CombatFactKind.ChainSustained, 8, ThreatQuality.Normal, 0), SkillFormKind.Demon, 0);
        Eq("ChainSustained Iblis havuzu 10", 10, R.GetXp(s, SkillTreeIds.Demon));
        L.Handle(PkFact(CombatFactKind.ChainSustained, 9, ThreatQuality.Normal, 0), SkillFormKind.Human, 0);
        Eq("Insan formunda Iblis zinciri XP vermez", 10, R.GetXp(s, SkillTreeIds.Demon));
    }
}
