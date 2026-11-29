using System;
using System.Collections.Generic;

// F6 "Edge" ikinci dalga (Bestekar, Rezonans, Taskin, Tahakkum, Yutucu, Baskalasim: 30 perk) saf kural kontrolleri.
// Unity tarafi (davranislar, tus dagitimi, gorseller, dusman kancalari) burada calismaz.
public static partial class Program
{
    static void EdgePerk2Groups()
    {
        Group("E8 Edge ikinci dalga kaydi", Ed2Registry);
        Group("E9 Bestekar (C06-C10)", Ed2Composer);
        Group("E10 Rezonans (C14-C18)", Ed2Resonance);
        Group("E11 Taskin ve T4 (O06-O10)", Ed2Overflow);
        Group("E12 Tahakkum (O22-O26)", Ed2Dominion);
        Group("E13 Yutucu (I14-I18)", Ed2Devourer);
        Group("E14 Baskalasim (I22-I26)", Ed2Metamorph);
    }

    private static ComboNote[] N(string glyphs)
    {
        ComboNote[] n = new ComboNote[glyphs.Length];
        for (int i = 0; i < glyphs.Length; i++)
        {
            switch (glyphs[i])
            {
                case 'V': n[i] = ComboNote.Vurus; break;
                case 'A': n[i] = ComboNote.Atilma; break;
                case 'S': n[i] = ComboNote.Savusturma; break;
                case 'C': n[i] = ComboNote.Carpisma; break;
                default: n[i] = ComboNote.Es; break;
            }
        }
        return n;
    }

    // ───────────────────────── E8 ─────────────────────────
    private static void Ed2Registry()
    {
        Eq("ikinci dalga kimlik sayisi", 30, PerkRegistry.EdgeIds2.Length);
        HashSet<string> uniq = new HashSet<string>(PerkRegistry.EdgeIds2);
        Check("30 kimlik tekil", uniq.Count == 30);
        bool has = true, impl = true, acts = true, bigOrMastery = true;
        string miss = null;
        foreach (string id in PerkRegistry.EdgeIds2)
        {
            if (!PerkRegistry.Has(id)) { has = false; miss = id; continue; }
            PerkDef d = PerkCatalog.Get(id);
            if (d == null || !d.implemented) { impl = false; miss = id; }
            if (d != null && d.kind != PerkKind.Buyuk && d.kind != PerkKind.Ustalik) { bigOrMastery = false; miss = id; }
            PerkEntry e = PerkRegistry.Find(id);
            if (e.stats.Length == 0 && e.triggers.Length == 0 && string.IsNullOrEmpty(e.behaviour)) { acts = false; miss = id; }
        }
        Check("PerkRegistry.Has: 30 perk'in hepsi", has, miss);
        Check("katalogda implemented: 30 perk'in hepsi", impl, miss);
        Check("hepsi Buyuk ya da Ustalik", bigOrMastery, miss);
        Check("her kayit bir etki tasir", acts, miss);
        string[] specs = { SkillTreeIds.CadenceBestekar, SkillTreeIds.CadenceRezonans, SkillTreeIds.OverdriveTaskin,
                           SkillTreeIds.OverdriveTahakkum, SkillTreeIds.DemonYutucu, SkillTreeIds.DemonBaskalasim };
        foreach (string spec in specs)
        {
            int n = 0;
            foreach (PerkDef p in PerkCatalog.ForSpec(spec))
                if ((p.kind == PerkKind.Buyuk || p.kind == PerkKind.Ustalik) && uniq.Contains(p.id) && p.implemented) n++;
            Eq(spec + ": 5 Buyuk+Ustalik kayitli ve hazir", 5, n);
        }
        Check("C06 saf istatistik (AccentCarryNotesAdd)", PerkRegistry.Find("C06").stats.Length == 1 && PerkRegistry.Find("C06").stats[0].stat == PerkStat.AccentCarryNotesAdd);
        Check("O10 Taskin davranisinda", PerkRegistry.Find("O10").behaviour == PerkRegistry.BehaviourOverflow);
        Check("I26 Baskalasim davranisinda", PerkRegistry.Find("I26").behaviour == PerkRegistry.BehaviourMetamorph);
        NearEq("AccentCarryNotesAdd tavani 1", 1f, PerkStatTable.Clamp(PerkStat.AccentCarryNotesAdd, 5f));
    }

    // ───────────────────────── E9 ─────────────────────────
    private static void Ed2Composer()
    {
        // C07 alternatif kurallari
        ComboNote[] duraksama = N("VV-V");
        List<ComboNote[]> others = new List<ComboNote[]> { N("AV"), N("SV"), N("CV"), duraksama, N("SVV") };
        List<ComboNote[]> alts = ComposerRules.GenerateAlternates(duraksama, others);
        Check("C07: Duraksama icin alternatif uretilir", alts.Count > 0 && alts.Count <= ComposerRules.MaxAlternates, alts.Count.ToString());
        bool allOk = true;
        foreach (ComboNote[] a in alts)
        {
            if (a.Length != duraksama.Length || a[a.Length - 1] != ComboNote.Vurus || ComposerRules.SameNotes(a, duraksama)) allOk = false;
            if (ComposerRules.Weight(a) < ComposerRules.Weight(duraksama)) allOk = false;
            foreach (ComboNote[] o in others) if (ComposerRules.SameNotes(o, a)) allOk = false;
            if (a[0] == ComboNote.Es) allOk = false;
        }
        Check("C07: hepsi ayni uzunluk, V ile biter, farkli, kolay degil, kopya degil", allOk);
        Check("C07: daha kolay dizi reddedilir (VVVV < VV-V degil ama VVV < SVV)", !ComposerRules.IsValidAlternate(N("SVV"), N("VVV"), others));
        Check("C07: baska kalibin kopyasi reddedilir", !ComposerRules.IsValidAlternate(N("AV"), N("SV"), others));
        Check("C07: ayni dizi reddedilir", !ComposerRules.IsValidAlternate(duraksama, N("VV-V"), others));
        Check("C07: ardisik Es reddedilir", !ComposerRules.IsValidAlternate(N("VV-V"), N("V--V"), others));
        Check("C07: Es ile baslayan reddedilir", !ComposerRules.IsValidAlternate(N("VV-V"), N("-VSV"), others));
        Check("C07: 2 notali ortak kaliplarin hepsi mevcut -> Sokul icin alternatif yok", ComposerRules.GenerateAlternates(N("AV"), others).Count == 0);
        Check("C07: uretim deterministik", ComposerRules.Encode(ComposerRules.GenerateAlternates(duraksama, others)[0]) == ComposerRules.Encode(alts[0]));
        string enc = ComposerRules.Encode(alts[0]);
        Check("C07: kayitli secim gecerli", ComposerRules.IsStoredChoiceValid(duraksama, enc, others));
        Check("C07: listede olmayan kayit gecersiz", !ComposerRules.IsStoredChoiceValid(duraksama, "0000", others));
        Check("C07: bozuk kayit gecersiz", !ComposerRules.IsStoredChoiceValid(duraksama, "09x", others));
        string pid, notes;
        Check("C07: kayit satiri ayrisir", ComposerRules.TryParseChoiceLine(ComposerRules.ChoiceLine("duraksama", alts[0]), out pid, out notes) && pid == "duraksama" && notes == enc);

        // C06 tasinan nota: ayni kalip tum akisi kapsiyorsa engellenir
        Check("C06: ayni kalip tasinan notayla tekrar tamamlanamaz", ComposerRules.CarryBlocks(true, true, 2, 2));
        Check("C06: tasinan notayi kullanmayan esleme serbest", !ComposerRules.CarryBlocks(true, true, 2, 3));
        Check("C06: baska kalip serbest", !ComposerRules.CarryBlocks(true, false, 2, 2));

        // C08 tek yanlis nota
        List<ComboNote[]> pats = new List<ComboNote[]> { N("VVAV"), N("SVV"), N("AV") };
        int wrong;
        Eq("C08: VVSV -> Zirh Soken (A yerine S) affedilir", 0, ForgivingMatch.Find(N("VVSV"), pats, out wrong));
        Eq("C08: yanlis konum 2", 2, wrong);
        Eq("C08: tam eslesme affa gerek duymaz", -1, ForgivingMatch.Find(N("VVAV"), pats, out wrong));
        Eq("C08: iki yanlis nota affedilmez", -1, ForgivingMatch.Find(N("VCSV"), new List<ComboNote[]> { N("VVAV") }, out wrong));
        Eq("C08: ilk nota affedilmez (AVAV yerine)", -1, ForgivingMatch.Find(N("CVAV"), new List<ComboNote[]> { N("AVAV") }, out wrong));
        Eq("C08: Es (zamanlama) affedilmez", -1, ForgivingMatch.Find(N("VAV"), new List<ComboNote[]> { N("V-V") }, out wrong));
        Eq("C08: 2 notali kalip affedilmez", -1, ForgivingMatch.Find(N("SSV"), new List<ComboNote[]> { N("AV") }, out wrong));
        Check("C08: zayif Vurgu daha zayif ama normalden guclu", ForgivingMatch.Weaken(1.8f, 0.6f) < 1.8f && ForgivingMatch.Weaken(1.8f, 0.6f) > 1f);
        ImproviseCharge ch = new ImproviseCharge { cooldown = 4f };
        Check("C08: hak bekleme ile", ch.TryUse(0f) && !ch.TryUse(2f) && ch.TryUse(4.1f));

        // C09 uc farkli Vurgu
        MotifCounter m = new MotifCounter { required = 3, lifetime = 8f, rebuildLock = 3f };
        Check("C09: ayni Vurgu tekrar sayilmaz", !m.OnAccentLanded("a", false, 0f) && !m.OnAccentLanded("a", false, 1f) && m.Count == 1);
        Check("C09: affedilen sayilmaz", !m.OnAccentLanded("b", true, 2f) && m.Count == 1);
        m.OnAccentLanded("b", false, 3f);
        m.OnAccentLanded("c", false, 4f);
        Check("C09: uc farkli -> hazir", m.IsReady(4f));
        Check("C09: dorduncu Vurgu motifi tuketir", m.OnAccentLanded("a", false, 5f));
        Check("C09: tuketince sifir, kilitte sayim yok", !m.OnAccentLanded("d", false, 6f) && m.Count == 0);
        MotifCounter m2 = new MotifCounter();
        m2.OnAccentLanded("a", false, 0f); m2.OnAccentLanded("b", false, 1f); m2.OnAccentLanded("c", false, 2f);
        Check("C09: hazir motif suresi dolar", !m2.OnAccentLanded("d", false, 20f));
        // Recovery alt siniri: ShortenRecovery minRecovery01'in altina inemez (ActionTimeline).
        ActionRules ar = new ActionRules();
        ActionTimeline lane = new ActionTimeline();
        lane.Begin(ActionSpec.Make(ActionKind.Attack, 0.2f, 0.1f, 0.5f).WithFloors(ar), ActionContext.Neutral, 0f);
        lane.ShortenRecovery(0.9f, 0.25f, ar.minRecovery01);
        lane.ShortenRecovery(0.9f, 0.25f, ar.minRecovery01);
        Check("C09: toparlanma kesintisi alt sinirda durur", lane.Spec.recovery >= 0.5f * ar.minRecovery01 - 1e-4f, lane.Spec.recovery.ToString());

        // C10 sirali beste
        Check("C10: gecerli beste uc farkli mevcut kalip", SuiteTracker.IsValidSuite(new[] { "a", "b", "c" }, new List<string> { "a", "b", "c", "d" }));
        Check("C10: tekrar eden kalip gecersiz", !SuiteTracker.IsValidSuite(new[] { "a", "a", "c" }, null));
        Check("C10: olmayan kalip gecersiz", !SuiteTracker.IsValidSuite(new[] { "a", "b", "x" }, new List<string> { "a", "b", "c" }));
        SuiteTracker s = new SuiteTracker { window = 10f, cooldown = 14f };
        s.Configure(new[] { "a", "b", "c" });
        Check("C10: 1. adim", !s.OnAccentStarted("a", false, 1, 0f));
        s.OnAccentLanded(1, 0.2f);
        Check("C10: 2. adim iskalanir (inmeyen Vurgu ilerletmez)", !s.OnAccentStarted("b", false, 2, 1f) && s.Progress == 1);
        Check("C10: 2. adim tekrar, iner", !s.OnAccentStarted("b", false, 3, 2f) && !s.OnAccentLanded(3, 2.1f) && s.Progress == 2);
        Check("C10: 3. adim final olarak guclenir", s.OnAccentStarted("c", false, 4, 3f));
        Check("C10: final inince ozgun etki", s.OnAccentLanded(4, 3.1f) && s.Progress == 0);
        s.OnAccentStarted("a", false, 5, 4f); s.OnAccentLanded(5, 4f);
        s.OnAccentStarted("b", false, 6, 5f); s.OnAccentLanded(6, 5f);
        Check("C10: final beklemede (cooldown) guclenmez", !s.OnAccentStarted("c", false, 7, 6f));
        SuiteTracker s2 = new SuiteTracker { window = 10f };
        s2.Configure(new[] { "a", "b", "c" });
        s2.OnAccentStarted("a", false, 1, 0f); s2.OnAccentLanded(1, 0f);
        s2.OnAccentStarted("c", false, 2, 1f);
        Check("C10: yanlis sira bozar", s2.Progress == 0);
        s2.OnAccentStarted("a", false, 3, 2f); s2.OnAccentLanded(3, 2f);
        s2.OnAccentStarted("b", false, 4, 30f);
        Check("C10: pencere asilirsa sifirlanir", s2.Progress == 0);
        s2.OnAccentStarted("a", false, 5, 31f); s2.OnAccentLanded(5, 31f);
        s2.OnAccentStarted("b", true, 6, 32f);
        Check("C10: affedilen Vurgu besteyi bozar", s2.Progress == 0);
    }

    // ───────────────────────── E10 ─────────────────────────
    private static void Ed2Resonance()
    {
        RestCarry c = new RestCarry { maxCharges = 2, perCharge = 0.18f };
        c.OnQuietStep(); c.OnQuietStep(); c.OnQuietStep(); c.OnQuietStep();
        Eq("C14: birikim siniri 2", 2, c.Charges);
        NearEq("C14: 2 sarj = %36", 1.36f, c.ConsumeForFired());
        NearEq("C14: tuketince sifir", 1f, c.ConsumeForFired());

        RingReversal r = new RingReversal { cooldown = 2.5f };
        Check("C15: gercek tehdit tersine cevirir", r.TryReverse(10, 0f));
        Check("C15: ayni tehdit ikinci kez cevirmez", !r.TryReverse(10, 5f));
        Check("C15: bekleme icinde baska tehdit cevirmez", !r.TryReverse(11, 1f));
        Check("C15: bekleme sonrasi yeni tehdit", r.TryReverse(11, 3f));
        Check("C15: tehditsiz (0) cevirmez", !r.TryReverse(0, 10f));
        NearEq("C15: ilk ates bonusu bir kez", 1.1f, r.ConsumeBonus());
        NearEq("C15: bonus tekrar yok", 1f, r.ConsumeBonus());

        // PulseRing yonu ve tur sayimi Omurga harness'inda (Unity cekirdek modulu ister); burada saf C# karsiliklari.
        HarmonyTracker h = new HarmonyTracker { window = 6f, cooldown = 2f };
        Check("C16: ilk jeton tek basina etki vermez", h.OnFired(ResonanceTokens.Kivilcim, 0f).kind == HarmonyKind.None);
        HarmonyDef d = h.OnFired(ResonanceTokens.Patlama, 1f);
        Check("C16: Kivilcim->Patlama uyumlu (guc)", d.kind == HarmonyKind.Power && d.value > 1f);
        Check("C16: ikinci jeton yeni ciftin ilki olamaz", h.OnFired(ResonanceTokens.Yanki, 1.5f).kind == HarmonyKind.None);
        HarmonyTracker h2 = new HarmonyTracker { window = 6f, cooldown = 2f };
        h2.OnFired(ResonanceTokens.Patlama, 0f);
        Check("C16: pencere disi cift yok", h2.OnFired(ResonanceTokens.Yanki, 10f).kind == HarmonyKind.None);
        Check("C16: uyumsuz cift yok", HarmonyTable.For(ResonanceTokens.Aclik, ResonanceTokens.Yarik).kind == HarmonyKind.None);
        Check("C16: sira onemli", HarmonyTable.For(ResonanceTokens.Patlama, ResonanceTokens.Kivilcim).kind == HarmonyKind.None);
        bool wardCapped = true;
        foreach (HarmonyDef p in HarmonyTable.Pairs) if (p.kind == HarmonyKind.Ward && p.value > 0.75f) wardCapped = false;
        Check("C16: koruma etkileri %75 tavaninin altinda", wardCapped);

        SyncopationPrime sp = new SyncopationPrime { primeSeconds = 5f };
        Check("C17: Es iceren Vurgu nitelikli", SyncopationPrime.QualifyingAccent(N("V-V")) && !SyncopationPrime.QualifyingAccent(N("SVV")));
        sp.Prime(0f);
        Check("C17: jeton yuvasi atlanmaz", !sp.TrySkip(false, 0, 1f));
        Check("C17: Es atlanir", sp.TrySkip(true, 0, 1f));
        sp.Prime(2f);
        Check("C17: ayni turda ikinci atlama yok", !sp.TrySkip(true, 0, 2.5f));
        Check("C17: yeni turda atlanir", sp.TrySkip(true, 1, 3f));
        sp.Prime(4f);
        Check("C17: hazirlik suresi dolar", !sp.TrySkip(true, 2, 20f));

        LapComposer lap = new LapComposer { minFired = 3, cooldown = 8f };
        lap.OnStep(true, ResonanceTokens.Yarik); lap.OnStep(false, ResonanceTokens.Patlama); lap.OnStep(true, ResonanceTokens.Es);
        lap.OnStep(true, ResonanceTokens.Patlama);
        Check("C18: dinlenen/Es yuvasi sayilmaz -> yetersiz", lap.OnLapCompleted(0f) == SymphonyKind.None);
        lap.OnStep(true, ResonanceTokens.Yarik); lap.OnStep(true, ResonanceTokens.Patlama); lap.OnStep(true, ResonanceTokens.Kivilcim);
        Check("C18: saldiri baskin -> dalga", lap.OnLapCompleted(1f) == SymphonyKind.AttackWave);
        lap.OnStep(true, ResonanceTokens.Yarik); lap.OnStep(true, ResonanceTokens.Patlama); lap.OnStep(true, ResonanceTokens.Kanatma);
        Check("C18: bekleme icinde sonuc yok", lap.OnLapCompleted(3f) == SymphonyKind.None);
        lap.OnStep(true, ResonanceTokens.Nefes); lap.OnStep(true, ResonanceTokens.Durus); lap.OnStep(true, ResonanceTokens.Okuma);
        Check("C18: savunma baskin -> denge", lap.OnLapCompleted(20f) == SymphonyKind.DefenseBalance);
        lap.OnStep(true, ResonanceTokens.Nefes); lap.OnStep(true, ResonanceTokens.Aclik); lap.OnStep(true, ResonanceTokens.Durus);
        Check("C18: iyilesme baskin -> sifa", lap.OnLapCompleted(40f) == SymphonyKind.Healing);
        lap.OnStep(true, ResonanceTokens.Nefes); lap.OnStep(true, ResonanceTokens.Durus); lap.OnStep(true, ResonanceTokens.Kivilcim);
        Check("C18: esitlik -> karma", lap.OnLapCompleted(60f) == SymphonyKind.MixedFlow);
    }

    // ───────────────────────── E11 ─────────────────────────
    private static void Ed2Overflow()
    {
        OverflowMeter m = new OverflowMeter { capacity = 50f, perGainCap = 12f, decayDelay = 2.5f, decayPerSecond = 5f, belowPeakDecayPerSecond = 20f };
        NearEq("O06: kazanc basina tavan", 12f, m.Store(30f, 0f));
        NearEq("O06: sifir/negatif tasma dolmaz", 0f, m.Store(-5f, 0f) + m.Store(0f, 0f));
        for (int i = 0; i < 10; i++) m.Store(12f, 0.1f * i);
        NearEq("O06: kapasite 50", 50f, m.Value);
        m.Tick(1f, 1f, true, false);
        NearEq("O06: gecikme icinde sizmaz", 50f, m.Value);
        m.Tick(1f, 4f, true, false);
        NearEq("O06: gecikmeden sonra yavas sizar", 45f, m.Value);
        m.Tick(1f, 5f, false, false);
        NearEq("O06: T3 altinda hizli sizar (anlik silinmez)", 25f, m.Value);
        m.Tick(1f, 9f, true, true);
        NearEq("O06: T4 yakarken sizma yok", 25f, m.Value);

        NearEq("O07: 10 altinda etki yok", 1f, OverflowCurve.PowerMult(9f));
        NearEq("O07: 50 taskin %30 guc", 1.3f, OverflowCurve.PowerMult(50f));
        NearEq("O07: 50 taskin %35 kirilganlik", 1.35f, OverflowCurve.FragilityMult(50f));
        Check("O07: guc ve kirilganlik birlikte artar", OverflowCurve.PowerMult(30f) > 1f && OverflowCurve.FragilityMult(30f) > 1f);
        NearEq("O08: 25 altinda iyilesme tam", 1f, OverflowCurve.HealMult(24f));
        NearEq("O08: 25+ iyilesme yarim", 0.5f, OverflowCurve.HealMult(25f));
        NearEq("O08: 45+ denge x1.5", 1.5f, OverflowCurve.BalanceMult(45f));

        OverflowVent v = new OverflowVent { minOverflow = 15f, cooldown = 6f };
        OverflowMeter m2 = new OverflowMeter { capacity = 50f, perGainCap = 50f };
        m2.Store(10f, 0f);
        NearEq("O09: 15 altinda tahliye yok", 0f, v.TryVent(m2, 1f));
        m2.Store(20f, 1f);
        NearEq("O09: tahliye hepsini bosaltir", 30f, v.TryVent(m2, 2f));
        NearEq("O09: sayac sifir", 0f, m2.Value);
        m2.Store(40f, 3f);
        NearEq("O09: bekleme", 0f, v.TryVent(m2, 4f));

        FourthThreshold t4 = new FourthThreshold { duration = 7f, lockout = 25f, tempoAfterMistake = 55f };
        Check("O10: tam taskin olmadan giris yok", !t4.TryEnter(false, true, 0f));
        Check("O10: T3 olmadan giris yok", !t4.TryEnter(true, false, 0f));
        Check("O10: tam taskin + T3 giris", t4.TryEnter(true, true, 0f) && t4.Active);
        NearEq("O10: 7 sn'de 50 yakar", 50f / 7f, t4.BurnPerSecond(50f));
        Check("O10: suruyor", !t4.Tick(3f, 20f, true));
        Check("O10: sure dolunca biter", t4.Tick(7.1f, 10f, true) && !t4.Active);
        Check("O10: kilit", !t4.TryEnter(true, true, 20f) && t4.Locked(20f));
        Check("O10: kilit sonrasi giris", t4.TryEnter(true, true, 33f));
        Check("O10: gercek isabet bitirir", t4.OnRealHit(34f) && !t4.Active && t4.EndedByMistake);
        NearEq("O10: hata cezasi Tempo'yu 55'e indirir", 55f, t4.TempoAfterMistake(97f));
        NearEq("O10: ceza Tempo'yu yukseltmez", 40f, t4.TempoAfterMistake(40f));
        Check("O10: hatadan sonra da kilit", t4.Locked(40f));
        FourthThreshold t4b = new FourthThreshold();
        t4b.TryEnter(true, true, 0f);
        Check("O10: T3 kaybedilince biter", t4b.Tick(1f, 40f, false));
        FourthThreshold t4c = new FourthThreshold();
        t4c.TryEnter(true, true, 0f);
        Check("O10: taskin bitince biter", t4c.Tick(1f, 0f, true));

        // T4 hazirligi alt siniri asamaz: istatistik tavani + ActionSpec.Scaled.
        ActionRules ar = new ActionRules();
        PerkStatSet set = new PerkStatSet();
        set.Add(new PerkStatMod(PerkStat.AttackWindupMult, 0.7f), "x");
        set.Add(new PerkStatMod(PerkStat.AttackWindupMult, 0.8f), "y");
        set.AddTimed(PerkStat.AttackWindupMult, FourthThreshold.WindupMult, 10f, "O10.windup");
        float wm = set.Resolve(PerkStat.AttackWindupMult, null, 0f);
        Check("O10: hazirlik carpani tavanli (minWindup01)", wm >= ar.minWindup01 - 1e-4f, wm.ToString());
        ActionSpec spec = ActionSpec.Make(ActionKind.Attack, 0.4f, 0.1f, 0.5f).Scaled(wm * 0.5f, 0.1f, ar);
        Check("O10: hazirlik tabanin %60'inin altina inmez", spec.windup >= 0.4f * ar.minWindup01 - 1e-4f, spec.windup.ToString());
        Check("O10: toparlanma tabanin minRecovery01'inin altina inmez", spec.recovery >= 0.5f * ar.minRecovery01 - 1e-4f);
        NearEq("O10: etkin evre degismez", 0.1f, spec.active);
        Check("O10: T4 hiz kazanci sinirli (hazirlik en cok %8)", FourthThreshold.WindupMult >= 0.9f);
        set.AddTimed(PerkStat.IncomingDamageMult, 0.1f, 10f, "dr");
        Check("hasar azaltma %75 tavani (EffectMath)", set.Resolve(PerkStat.IncomingDamageMult, null, 0f) >= 0.25f - 1e-4f);
    }

    // ───────────────────────── E12 ─────────────────────────
    private static void Ed2Dominion()
    {
        NearEq("O22: T0 alan yok", 0f, PressureRules.Radius(0, false));
        NearEq("O22: T1 3.5", 3.5f, PressureRules.Radius(1, false));
        NearEq("O22: T2 5", 5f, PressureRules.Radius(2, false));
        NearEq("O22: T3 6.5", 6.5f, PressureRules.Radius(3, false));
        NearEq("O26: Hukumranlik 8", 8f, PressureRules.Radius(3, true));
        Check("O22: yaricap kademeyle artar", PressureRules.Radius(1, false) < PressureRules.Radius(2, false) && PressureRules.Radius(2, false) < PressureRules.Radius(3, false));
        Check("O22: icerde/disarda", PressureRules.Inside(3f, 0f, 3.5f) && !PressureRules.Inside(3f, 2f, 3.5f));

        NearEq("O23: T3 normal %30 yenilenme", 0.3f, PressureRules.BalanceRegen(3, false, false));
        Check("O23: boss daha az etkilenir", PressureRules.BalanceRegen(3, false, true) > PressureRules.BalanceRegen(3, true, false)
              && PressureRules.BalanceRegen(3, true, false) > PressureRules.BalanceRegen(3, false, false));
        NearEq("O23: alan yoksa etki yok", 1f, PressureRules.BalanceRegen(0, false, false));
        NearEq("O26: Hukumranlik yoksa gard yenilenmesi tam", 1f, PressureRules.GuardRegen(false, false, false));
        Check("O26: boss gard yenilenmesi en az etkilenir", PressureRules.GuardRegen(true, false, true) > PressureRules.GuardRegen(true, true, false));

        NearEq("O24: T1'de tereddut yok", 0f, PressureRules.Hesitation(1));
        Check("O24: T3 tereddudu 1 sn altinda (EnemyBrain de 1 sn'de keser)", PressureRules.Hesitation(3) > 0f && PressureRules.Hesitation(3) < 1f);
        HesitationGate g = new HesitationGate { cooldown = 7f };
        Check("O24: hazir", g.Ready(5, 0f));
        g.Used(5, 0f);
        Check("O24: hedef basina bekleme", !g.Ready(5, 3f) && g.Ready(6, 3f) && g.Ready(5, 7.1f));
        Check("O24: kimliksiz hedef yok", !g.Ready(0, 0f));

        SpreadGate s = new SpreadGate { cooldown = 3.5f };
        Check("O25: birincil kirilma yayar", s.TrySpread(100, true, 0f));
        Check("O25: ayni kok ikinci kez yaymaz", !s.TrySpread(100, true, 10f));
        Check("O25: ikincil (yayilimdan gelen) kirilma yaymaz", !s.TrySpread(101, false, 10f));
        Check("O25: bekleme", !s.TrySpread(102, true, 1f));
        Check("O25: bekleme sonrasi yeni kok", s.TrySpread(103, true, 4f));
        PressureMarks pm = new PressureMarks { seconds = 4f, regenMult = 0.5f };
        pm.Mark(9, 0f);
        Check("O25: iz suresi", pm.RegenMult(9, 1f) < 1f && Math.Abs(pm.RegenMult(9, 5f) - 1f) < 1e-4f);

        SovereignRamp r = new SovereignRamp { ramp = 3f };
        r.Tick(true, 0f); r.Tick(true, 2f);
        Check("O26: 3 sn dolmadan etkin degil", !r.Active && r.AttackerReduction == 0);
        r.Tick(true, 3.1f);
        Check("O26: kesintisiz T3 -> etkin, saldirgan -1", r.Active && r.AttackerReduction == 1);
        r.Tick(false, 3.2f);
        Check("O26: T3 kaybedilince hemen biter", !r.Active);
        r.Tick(true, 3.3f);
        Check("O26: rampa yeniden baslar", !r.Active);
        Eq("O26: en az 1 saldirgan", 1, SovereignRamp.ApplyReduction(1, 1));
        Eq("O26: 2 -> 1", 1, SovereignRamp.ApplyReduction(2, 1));
    }

    // ───────────────────────── E13 ─────────────────────────
    private static void Ed2Devourer()
    {
        EssenceType[] types =
        {
            EssenceType.Melee, EssenceType.Duelist, EssenceType.Warden, EssenceType.Assassin, EssenceType.Dasher, EssenceType.Deadeye,
            EssenceType.Caster, EssenceType.Kamikaze, EssenceType.Trapper, EssenceType.Resonator, EssenceType.WardenLinker,
            EssenceType.Berserker, EssenceType.Colossus, EssenceType.BossPhase1, EssenceType.BossPhase2,
        };
        bool all = true, sane = true;
        foreach (EssenceType t in types)
        {
            EssenceDef d = EssenceTable.Get(t);
            if (d == null || string.IsNullOrEmpty(d.name) || d.family == EssenceFamily.None || d.burst == EssenceBurst.None) { all = false; continue; }
            if (d.incomingMult < 0.85f || d.damageMult > 1.2f || d.moveMult > 1.15f) sane = false; // kucuk ozellik, kopya guc degil
        }
        Check("I15/I16: 13 tur + 2 boss asamasi tabloda", all);
        Check("I15: tasinan ozellikler kucuk", sane);

        ExtractionGate g = new ExtractionGate { window = 2.5f, icd = 3f, bossInterval = 12f, bossMax = 3 };
        Check("I14: kirilma olmadan oz yok", !g.OnCounterHit(1, 50, false, 0, 0f));
        g.OnBreak(1, 40, 0f);
        Check("I14: kirilma vurusunun kendisi (ayni kok) karsi vurus sayilmaz", !g.OnCounterHit(1, 40, false, 0, 0.1f));
        Check("I14: ayri karsi vurus oz verir", g.OnCounterHit(1, 41, false, 0, 0.5f));
        g.OnBreak(1, 60, 5f);
        Check("I14: ayni dusmandan oda icinde ikinci oz yok", !g.OnCounterHit(1, 61, false, 0, 5.5f));
        g.OnBreak(2, 70, 5f);
        Check("I14: pencere disinda yok", !g.OnCounterHit(2, 71, false, 0, 9f));
        g.OnBreak(3, 80, 10f);
        Check("I14: olduren kirilma vurusu dogrudan oz", g.OnLethalBreak(3, 80, false, 0, 10f));
        g.OnBreak(4, 90, 11f);
        Check("I14: genel bekleme", !g.OnCounterHit(4, 91, false, 0, 11.5f));
        // Boss: asama basina bir, aralik, en cok 3.
        ExtractionGate b = new ExtractionGate { window = 2.5f, icd = 0f, bossInterval = 12f, bossMax = 3 };
        b.OnBreak(9, 1, 0f);
        Check("I14 boss: asama 1 oz", b.OnCounterHit(9, 2, true, 1, 0.5f));
        b.OnBreak(9, 3, 20f);
        Check("I14 boss: ayni asamadan ikinci yok", !b.OnCounterHit(9, 4, true, 1, 20.5f));
        b.OnBreak(9, 5, 21f);
        Check("I14 boss: asama 2 oz", b.OnCounterHit(9, 6, true, 2, 21.5f));
        b.OnBreak(9, 7, 25f);
        Check("I14 boss: aralik (12 sn)", !b.OnCounterHit(9, 8, true, 3, 25.5f));
        b.OnBreak(9, 9, 40f);
        Check("I14 boss: asama 3 oz", b.OnCounterHit(9, 10, true, 3, 40.5f));
        b.OnBreak(9, 11, 60f);
        Check("I14 boss: savas basina en cok 3", !b.OnCounterHit(9, 12, true, 4, 60.5f));

        EssencePouch p = new EssencePouch { capacity = 1, lifetime = 20f };
        p.Add(EssenceType.Warden);
        p.Add(EssenceType.Duelist);
        Check("I14: tek yuva: yeni tur eskinin yerini alir", p.Count == 1 && p[0].type == EssenceType.Duelist);
        p.SetCapacity(2);
        p.Add(EssenceType.Duelist);
        Check("I17: ayni tur birikmez (yenilenir)", p.Count == 1);
        p.Add(EssenceType.Warden);
        Check("I17: iki farkli tur tasinir", p.Count == 2 && p.CanMerge);
        p.Add(EssenceType.Caster);
        Check("I17: dolu kesede en eski cikar", p.Count == 2 && !p.Has(EssenceType.Duelist) && p.Has(EssenceType.Caster));
        p.Tick(30f, false);
        Check("I14: savas disinda sure islemez (oz odalar arasi tasinir)", p.Count == 2);
        p.Tick(25f, true);
        Check("I14: savasta sure dolar", p.Count == 0);
        Check("I16: bos keseden tuketim yok", p.TakeOldest() == EssenceType.None);
        p.Add(EssenceType.Melee); p.Add(EssenceType.Assassin);
        Check("I16: en eski tuketilir", p.TakeOldest() == EssenceType.Melee && p.Count == 1);

        // I18 melez: aile tablosu ve boss
        Check("I18: her aile cifti icin melez var", Hy(EssenceFamily.Bulwark, EssenceFamily.Blade) && Hy(EssenceFamily.Bulwark, EssenceFamily.Swift)
              && Hy(EssenceFamily.Bulwark, EssenceFamily.Arcane) && Hy(EssenceFamily.Blade, EssenceFamily.Swift)
              && Hy(EssenceFamily.Blade, EssenceFamily.Arcane) && Hy(EssenceFamily.Swift, EssenceFamily.Arcane));
        Check("I18: sirasiz", HybridTable.For(EssenceFamily.Blade, EssenceFamily.Bulwark).name == HybridTable.For(EssenceFamily.Bulwark, EssenceFamily.Blade).name);
        Check("I18: ayni aile iki tur -> Yogun Oz", HybridTable.For(EssenceFamily.Blade, EssenceFamily.Blade).name == "Yoğun Öz");
        HybridFeast f = new HybridFeast { duration = 10f, cooldown = 14f };
        Check("I18: ayni tur birlesmez", !f.TryStart(EssenceType.Warden, EssenceType.Warden, 0f));
        Check("I18: tekli boss: iki asama ozu birlesir", f.TryStart(EssenceType.BossPhase1, EssenceType.BossPhase2, 0f) && f.Current.name == "Taç");
        Check("I18: surerken ikinci melez yok", !f.CanStart(5f));
        Check("I18: sure biter", f.Tick(10.1f) && !f.Active(10.1f));
        Check("I18: bitince bekleme", !f.TryStart(EssenceType.Melee, EssenceType.Caster, 12f));
        Check("I18: bekleme sonrasi onceki oda ozu + boss ozu", f.TryStart(EssenceType.Caster, EssenceType.BossPhase1, 30f));
        Check("I18: Tac diger ailenin imzasini tasir", f.Current.special == EssenceSpecial.WaveOnAccent);
        EssencePouch p2 = new EssencePouch { capacity = 2 };
        p2.Add(EssenceType.Melee); p2.Add(EssenceType.Caster);
        EssenceType a, bb;
        Check("I18: birlestirme iki ozu tuketir", p2.TakePair(out a, out bb) && p2.Count == 0 && a == EssenceType.Melee && bb == EssenceType.Caster);
        EdgeRunState rs = new EdgeRunState();
        rs.pouch.Add(EssenceType.Melee);
        int ep = rs.Epoch;
        rs.Clear();
        Check("run sonu: ozler temizlenir", rs.pouch.Count == 0 && rs.Epoch == ep + 1);
    }

    private static bool Hy(EssenceFamily x, EssenceFamily y) { HybridDef h = HybridTable.For(x, y); return h != null && !string.IsNullOrEmpty(h.name); }

    // ───────────────────────── E14 ─────────────────────────
    private static void Ed2Metamorph()
    {
        MutationBody b = new MutationBody();
        b.Gain(MutationFamily.Predator, 30f, 0f, false);
        Check("I22: esik (40) altinda baskin yok", b.Dominant == MutationFamily.None && b.Stage == 0);
        b.Gain(MutationFamily.Predator, 15f, 0.5f, false);
        Check("I22: esikte en agir aile baskin", b.Dominant == MutationFamily.Predator && b.Stage == 1);
        b.Gain(MutationFamily.Shadow, 20f, 1f, false);
        Check("I22: fark (15) yoksa degismez", b.Dominant == MutationFamily.Predator);
        b.Gain(MutationFamily.Shadow, 30f, 2f, false);
        Check("I22: fark var ama 4 sn dolmadi -> degismez (titreme yok)", b.Dominant == MutationFamily.Predator);
        b.Gain(MutationFamily.Shadow, 15f, 5f, false); // Golge 65, Yirtici 45: fark 20
        Check("I22: fark + 4 sn -> degisir", b.Dominant == MutationFamily.Shadow);
        NearEq("I22: enerji tavani 100", 99f, b.Energy, 1.01f);
        Check("I22: 75+ ileri asama", b.Stage == 2);
        b.Tick(1f, 6f, false);
        Check("I22: bosta gecikme icinde sizmaz", b.Energy > 98f);
        float e0 = b.Energy;
        b.Tick(1f, 10f, false);
        Check("I22: bosta sizar", b.Energy < e0);
        MutationBody c = new MutationBody();
        c.Gain(MutationFamily.Carapace, 100f, 0f, true);
        NearEq("I26 sonrasi kilitte enerji tavani 50", 50f, c.Energy);
        Check("I22: ikinci aile", MakeSecondary() == MutationFamily.Carapace);

        // Erisim degisimi gercek ve sinirli
        Check("I24: asama arttikca erisim artar", MutationEffects.ReachAdd(1) > 0f && MutationEffects.ReachAdd(2) > MutationEffects.ReachAdd(1) && MutationEffects.ReachAdd(3) > MutationEffects.ReachAdd(2));
        Check("I24: erisim eki PlayerCombat tavaninda (<= 1)", MutationEffects.ReachAdd(3) <= 1f);
        NearEq("I24: baskin degilken erisim yok", 0f, MutationEffects.ReachAdd(0));
        Check("I23: kontrol direnci asamayla artar, tam bagisiklik yok", MutationEffects.ControlMult(1) < 1f && MutationEffects.ControlMult(3) > 0f);
        Check("I25: gecis kaymasi istatistik tavaninda (-0.2)", MutationEffects.CrossShift(3) >= -0.2f);
        NearEq("I25: Dash sonrasi hazirlik alt siniri 0.7", 0.7f, PerkStatTable.Clamp(PerkStat.PostDashAttackWindupMult, MutationEffects.PostDashWindup(3) * 0.8f));
        Check("I25: hareket hizi tavanli (1.35)", PerkStatTable.Clamp(PerkStat.MoveSpeedMult, MutationEffects.MoveMult(3) * 1.2f) <= 1.35f);
        NearEq("I26: ikinci ailenin payi ilk asamanin yarisi", 1.05f, MutationEffects.Half(1.1f));

        PrimeDemon pd = new PrimeDemon { duration = 9f, lockout = 18f };
        Check("I26: tam enerji olmadan yok", !pd.TryStart(false, true, 0f));
        Check("I26: baskin aile olmadan yok", !pd.TryStart(true, false, 0f));
        Check("I26: tam enerji + baskin -> doruk", pd.TryStart(true, true, 0f));
        Check("I26: enerji bitince biter", pd.Tick(3f, 0f) && !pd.Active);
        Check("I26: kilit", !pd.TryStart(true, true, 10f) && pd.Locked(10f));
        Check("I26: kilit sonrasi yeniden", pd.TryStart(true, true, 21.1f));
        Check("I26: sure dolunca biter", pd.Tick(30.2f, 50f));
    }

    private static MutationFamily MakeSecondary()
    {
        MutationBody b = new MutationBody();
        b.Gain(MutationFamily.Predator, 50f, 0f, false);
        b.Gain(MutationFamily.Carapace, 20f, 0f, false);
        b.Gain(MutationFamily.Shadow, 5f, 0f, false);
        return b.Secondary;
    }
}
