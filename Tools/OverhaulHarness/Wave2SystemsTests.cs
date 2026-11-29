using System;
using System.Collections.Generic;

// Ikinci dalga sistemleri: eksik XP kaynaklari (belge 4.2/4.3), Capraz Nabiz (5.3) ve Gizli Sinerjiler (5.1) saf kurallari.
// Unity tarafi (olgu ureticileri, kalp halkasi, perk servisleri, arayuz) burada calismaz.
public static partial class Program
{
    static void Wave2SystemsGroups()
    {
        Group("W1 Yeni XP kaynaklari: defter", W2LedgerSources);
        Group("W2 Karsi saldiri penceresi", W2CounterWindow);
        Group("W3 Dash sonrasi tuzak, ritim kacirma, zincir kopmasi", W2Penalties);
        Group("W4 Capraz Nabiz", W2CrossPulse);
        Group("W5 Gizli Sinerji kaydi", W2SynergyRegistry);
        Group("W6 Gizli Sinerji sinirlayicilari", W2SynergyLimiters);
    }

    private static CombatFact W2Fact(CombatFactKind kind, long root, ThreatQuality q = ThreatQuality.Normal, int enemy = 1)
    {
        return new CombatFact { kind = kind, rootId = root, enemyId = enemy, quality = q };
    }

    private static void W2LedgerSources()
    {
        SkillTreeRules r = new SkillTreeRules();
        string D = SkillTreeIds.Dash, P = SkillTreeIds.Parry;

        // Alan kacinmasi: Dodge (10) ile ayni kok -> toplam 15, iki kez verilmez.
        SkillTreeSaveState s = new SkillTreeSaveState();
        SkillXpLedger L = new SkillXpLedger(s);
        L.Handle(W2Fact(CombatFactKind.Dodge, 9001), SkillFormKind.None, 0);
        L.Handle(W2Fact(CombatFactKind.AreaDodge, 9001), SkillFormKind.None, 0);
        Eq("alan kacinmasi: Dodge + AreaDodge ayni kok = 15", 15, r.GetXp(s, D));
        L.Handle(W2Fact(CombatFactKind.AreaDodge, 9001), SkillFormKind.None, 0);
        Eq("alan kacinmasi: tekrar olgu fark yok", 15, r.GetXp(s, D));
        // Son an (18) alan kacinmasini kapsar: AreaDodge ek vermez.
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        L.Handle(W2Fact(CombatFactKind.LastMomentDodge, 9002), SkillFormKind.None, 0);
        L.Handle(W2Fact(CombatFactKind.AreaDodge, 9002), SkillFormKind.None, 0);
        Eq("son an + alan: en yuksek (18) gecer", 18, r.GetXp(s, D));
        // Bosluga / egitim kuklasi: kalite None -> XP yok.
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        L.Handle(W2Fact(CombatFactKind.AreaDodge, 9003, ThreatQuality.None), SkillFormKind.None, 0);
        L.Handle(W2Fact(CombatFactKind.DodgeCounterHit, 9004, ThreatQuality.None), SkillFormKind.None, 0);
        Eq("kalite None: XP yok", 0, r.GetXp(s, D));

        // Kacis sonrasi karsi saldiri 6; ayni isabetin OpeningUsed (8) varsa o kapsar.
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        L.Handle(W2Fact(CombatFactKind.DodgeCounterHit, 9010), SkillFormKind.None, 0);
        Eq("kacis sonrasi karsi saldiri +6", 6, r.GetXp(s, D));
        L.Handle(W2Fact(CombatFactKind.OpeningUsed, 9010), SkillFormKind.None, 0);
        Eq("ayni isabette aciklik (8): fark +2, toplam 8", 8, r.GetXp(s, D));
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        L.Handle(W2Fact(CombatFactKind.OpeningUsed, 9011), SkillFormKind.None, 0);
        L.Handle(W2Fact(CombatFactKind.DodgeCounterHit, 9011), SkillFormKind.None, 0);
        Eq("aciklik once: karsi saldiri ek vermez", 8, r.GetXp(s, D));

        // Kanli Kabul sonrasi karsilik: Parry agaci 14 (form fark etmez; temel agac), elit x1.5.
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        L.Handle(W2Fact(CombatFactKind.BloodCounterHit, 9020), SkillFormKind.Demon, 0);
        Eq("Kanli Kabul sonrasi karsilik +14 (Parry)", 14, r.GetXp(s, P));
        L.Handle(W2Fact(CombatFactKind.BloodCounterHit, 9021, ThreatQuality.Elite, 2), SkillFormKind.Demon, 0);
        Eq("elit carpani: +21", 35, r.GetXp(s, P));

        // Cezalar: ritim kacirma -2 (yalniz Insan formunda), Dash sonrasi tuzak -3, zincir kopmasi -3 (yalniz Iblis).
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        r.AddXp(s, SkillTreeIds.Human, 50);
        L.Handle(W2Fact(CombatFactKind.RhythmMissed, 9030), SkillFormKind.Demon, 0);
        Eq("ritim kacirma Iblis formunda islenmez", 50, s.formPool.xp);
        L.Handle(W2Fact(CombatFactKind.RhythmMissed, 9031), SkillFormKind.Human, 0);
        Eq("ritim kacirma Insan -2", 48, s.formPool.xp);
        r.AddXp(s, D, 50);
        L.Handle(W2Fact(CombatFactKind.TrapCaught, 9032, ThreatQuality.None, 0), SkillFormKind.Human, 0);
        Eq("Dash sonrasi tuzak -3 (tehditsiz de dogrulanabilir)", 47, r.GetXp(s, D));
        L.Handle(W2Fact(CombatFactKind.TrapCaught, 9032, ThreatQuality.None, 0), SkillFormKind.Human, 0);
        Eq("ayni kok iki kez cezalanmaz", 47, r.GetXp(s, D));

        // Notr: iskayla dagilan kombo hicbir agacta XP degistirmez.
        s = new SkillTreeSaveState(); L = new SkillXpLedger(s);
        r.AddXp(s, SkillTreeIds.Demon, 40);
        int touched = L.Handle(W2Fact(CombatFactKind.ComboDropped, 9040), SkillFormKind.Demon, 0);
        Check("ComboDropped notr (satir yok, XP ayni)", touched == 0 && s.formPool.xp == 40);
        touched = L.Handle(W2Fact(CombatFactKind.ChainLost, 9041), SkillFormKind.Demon, 0);
        Check("ChainLost Iblis -3", touched == 1 && s.formPool.xp == 37);

        // Bant siniflamasi: AreaDodge savunma bandinda degil (ikinci savunma odulu/Tempo/kalp adimi yok), yeni hatalar hata bandinda.
        Check("AreaDodge savunma basarisi sayilmaz", !CombatFact.IsDefenseSuccess(CombatFactKind.AreaDodge));
        Check("karsi saldirilar savunma ya da hata degil",
            !CombatFact.IsDefenseSuccess(CombatFactKind.DodgeCounterHit) && !CombatFact.IsMistake(CombatFactKind.BloodCounterHit));
        Check("RhythmMissed ve TrapCaught hata bandinda", CombatFact.IsMistake(CombatFactKind.RhythmMissed) && CombatFact.IsMistake(CombatFactKind.TrapCaught));
        Check("ComboDropped hata degil", !CombatFact.IsMistake(CombatFactKind.ComboDropped));
        Check("yeni turler butce ilerlemesi degil",
            !CombatFact.CountsAsBudgetProgress(W2Fact(CombatFactKind.DodgeCounterHit, 1)) && !CombatFact.CountsAsBudgetProgress(W2Fact(CombatFactKind.AreaDodge, 1)));

        // Rapor: her yeni tur Turkce etiketli; yeni hatalarin onerisi var, notr kombo hata listesinde degil.
        CombatFactKind[] fresh = { CombatFactKind.DodgeCounterHit, CombatFactKind.BloodCounterHit, CombatFactKind.AreaDodge,
            CombatFactKind.RhythmMissed, CombatFactKind.TrapCaught, CombatFactKind.ComboDropped };
        bool labeled = true;
        foreach (CombatFactKind k in fresh) if (string.IsNullOrEmpty(RunReportBuilder.LabelFor(k))) labeled = false;
        Check("yeni olgu turlerinin hepsi etiketli", labeled);
        Check("yeni hatalar listede ve onerili",
            RunReportBuilder.IsListedMistake(CombatFactKind.RhythmMissed) && RunReportBuilder.AdviceFor(CombatFactKind.RhythmMissed).Length > 0
            && RunReportBuilder.IsListedMistake(CombatFactKind.TrapCaught) && RunReportBuilder.AdviceFor(CombatFactKind.TrapCaught).Length > 0);
        Check("ComboDropped hata listesinde degil", !RunReportBuilder.IsListedMistake(CombatFactKind.ComboDropped));
        Eq("alan etiketi", "Tehlikeli alan saldırısından kaçınma", RunReportBuilder.LabelFor(CombatFactKind.AreaDodge));
    }

    private static void W2CounterWindow()
    {
        CounterWindowTracker t = new CounterWindowTracker { window = 1.2f };
        t.Open(5, 100, 700, 10f);
        Eq("ayni kokten isabet karsi saldiri degil", 0, t.TryUse(5, 700, 10.1f));
        Eq("baska dusman sayilmaz", 0, t.TryUse(6, 701, 10.2f));
        Eq("pencere icinde gercek isabet: tehdit kimligi", 100, t.TryUse(5, 701, 10.5f));
        Eq("ikinci isabet: pencere tuketildi", 0, t.TryUse(5, 702, 10.6f));
        t.Open(5, 100, 700, 11f);
        Eq("ayni tehdit yeniden pencere acamaz", 0, t.TryUse(5, 703, 11.2f));
        t.Open(5, 101, 710, 12f);
        Eq("pencere disi (1.3 sn) sayilmaz", 0, t.TryUse(5, 711, 13.3f));
        t.Open(5, 102, 720, 14f);
        Eq("yeni tehdit yeni pencere", 102, t.TryUse(5, 721, 15.1f));
        t.Open(0, 103, 730, 16f);
        Eq("dusmansiz savunma pencere acmaz", 0, t.TryUse(0, 731, 16.1f));
        t.Open(7, 0, 740, 17f);
        Eq("tehditsiz savunma pencere acmaz", 0, t.TryUse(7, 741, 17.1f));

        Check("alan agirligi alan kacinmasidir", Wave2XpRules.IsAreaDodge(ThreatWeight.Area, false));
        Check("agir/hafif alan kacinmasi degil", !Wave2XpRules.IsAreaDodge(ThreatWeight.Heavy, false) && !Wave2XpRules.IsAreaDodge(ThreatWeight.Light, false));
        Check("mermi alan kacinmasi degil", !Wave2XpRules.IsAreaDodge(ThreatWeight.Area, true));
    }

    private static void W2Penalties()
    {
        HazardDashTracker h = new HazardDashTracker { window = 1.0f };
        Check("hic Dash yokken tuzak cezasiz", !h.OnHazardDamage(5f, 5f, 0, false, float.NegativeInfinity));
        Check("Dash bittikten 0.6 sn sonra tuzak: ceza", h.OnHazardDamage(10.6f, 5f, 1, false, 10f));
        Check("ayni Dash'in ikinci zehir vurusu cezasiz", !h.OnHazardDamage(10.9f, 5f, 1, false, 10f));
        Check("Dash surerken tuzak: ceza (yeni Dash)", h.OnHazardDamage(12f, 5f, 2, true, 10f));
        Check("Dash'ten 1.5 sn sonra tuzak cezasiz", !h.OnHazardDamage(15.5f, 5f, 3, false, 14f));
        Check("hasarsiz vurus cezasiz", !h.OnHazardDamage(16.2f, 0f, 4, false, 16f));
        h.Reset(5);
        Check("oda gecisi: onceki odanin Dash'i sayilmaz", !h.OnHazardDamage(20.1f, 5f, 5, false, 20f));
        Check("oda gecisinden sonraki yeni Dash sayilir", h.OnHazardDamage(21.1f, 5f, 6, false, 21f));

        Check("ritim kacirma: erken + gercek hedef + ilk isabet", Wave2XpRules.RhythmMissCounts(true, true, true));
        Check("ritim kacirma: bosluga savurus notr", !Wave2XpRules.RhythmMissCounts(true, false, true));
        Check("ritim kacirma: erken degilse yok", !Wave2XpRules.RhythmMissCounts(false, true, true));

        Check("zincir: sonsuz kombo, tur birikmis, gercek darbe -> kopar",
            Wave2XpRules.ChainBreaksOnHit(true, 1, 0, true, true, false, 5f));
        Check("zincir: adim ilerlemis ve pencere acik -> kopar",
            Wave2XpRules.ChainBreaksOnHit(true, 0, 2, true, true, false, 5f));
        Check("zincir: Insan (sonsuz kombo yok) kopmaz", !Wave2XpRules.ChainBreaksOnHit(false, 3, 2, true, true, false, 5f));
        Check("zincir: Kanli Kabul karsiladi kopmaz", !Wave2XpRules.ChainBreaksOnHit(true, 3, 2, true, true, true, 5f));
        Check("zincir: tehditsiz hasar (tuzak/bedel) kopmaz", !Wave2XpRules.ChainBreaksOnHit(true, 3, 2, true, false, false, 5f));
        Check("zincir: pencere kapali ve saldiri yok -> zaten kopuk", !Wave2XpRules.ChainBreaksOnHit(true, 3, 2, false, true, false, 5f));
        Check("zincir: hic baslamamis zincir kopmaz", !Wave2XpRules.ChainBreaksOnHit(true, 0, 0, true, true, false, 5f));
        Check("zincir: hasarsiz darbe kopmaz", !Wave2XpRules.ChainBreaksOnHit(true, 2, 1, true, true, false, 0f));
    }

    private static void W2CrossPulse()
    {
        // Jeton aileleri (PulseTokenId sayilari; gercek enum Omurga harness'inde denetlenir).
        Eq("Kivilcim tempo", PulseFamily.Tempo, CrossPulseRules.FamilyOfToken(1));
        Eq("Patlama saldiri", PulseFamily.Attack, CrossPulseRules.FamilyOfToken(3));
        Eq("Aclik iyilesme", PulseFamily.Healing, CrossPulseRules.FamilyOfToken(6));
        Eq("Durus savunma", PulseFamily.Defence, CrossPulseRules.FamilyOfToken(8));
        Eq("Es ailesiz", PulseFamily.None, CrossPulseRules.FamilyOfToken(0));

        Eq("savunma x saldiri = Sarsinti", CrossPulseEffect.Sarsinti, CrossPulseRules.Resolve(PulseFamily.Defence, PulseFamily.Attack));
        Eq("iyilesme x saldiri = Kan Bagi", CrossPulseEffect.KanBagi, CrossPulseRules.Resolve(PulseFamily.Healing, PulseFamily.Attack));
        Eq("tempo x saldiri = Sukunet", CrossPulseEffect.Sukunet, CrossPulseRules.Resolve(PulseFamily.Tempo, PulseFamily.Attack));
        Eq("savunma x tempo = Kabuk", CrossPulseEffect.Kabuk, CrossPulseRules.Resolve(PulseFamily.Defence, PulseFamily.Tempo));
        Eq("iyilesme x iyilesme bos", CrossPulseEffect.None, CrossPulseRules.Resolve(PulseFamily.Healing, PulseFamily.Healing));
        Eq("tempo x tempo bos", CrossPulseEffect.None, CrossPulseRules.Resolve(PulseFamily.Tempo, PulseFamily.Tempo));
        Eq("iyilesme x tempo bos", CrossPulseEffect.None, CrossPulseRules.Resolve(PulseFamily.Healing, PulseFamily.Tempo));
        bool named = true;
        foreach (CrossPulseEffect e in Enum.GetValues(typeof(CrossPulseEffect)))
            if (e != CrossPulseEffect.None && (CrossPulseRules.NameOf(e).Length == 0 || CrossPulseRules.DescriptionOf(e).Length == 0)) named = false;
        Check("her etkinin Turkce adi ve aciklamasi var", named);

        CrossPulseTracker t = new CrossPulseTracker { window = 1.2f, cooldown = 6f };
        float pw;
        // Gercek Parry -> Insan Durus; takip eden isabet -> Iblis Patlama: Sarsinti.
        Eq("tek kalp: etki yok", CrossPulseEffect.None, t.OnFire(true, 8, 500, 10f, true, false, out pw));
        Eq("pencere icinde uyumlu cift: Sarsinti", CrossPulseEffect.Sarsinti, t.OnFire(false, 3, 501, 10.6f, true, false, out pw));
        NearEq("Rezonans yokken guc 1", 1f, pw);
        // Bekleme: hemen yeni cift etki vermez.
        t.OnFire(true, 8, 502, 11f, true, false, out pw);
        Eq("bekleme icinde etki yok", CrossPulseEffect.None, t.OnFire(false, 3, 503, 11.3f, true, false, out pw));
        // Bekleme bitince yeni bir cift calisir; kullanilmis kok (500) yeniden eslesemez.
        t.OnFire(true, 8, 505, 17.0f, true, false, out pw);
        Eq("bekleme bitince yeni cift calisir", CrossPulseEffect.Sarsinti, t.OnFire(false, 2, 506, 17.2f, true, false, out pw));
        t.OnFire(true, 8, 500, 24f, true, false, out pw);
        Eq("kullanilmis kok yeniden eslesemez", CrossPulseEffect.None, t.OnFire(false, 2, 507, 24.2f, true, false, out pw));

        // Kok basina bir: ayni kok iki kalpte (ayni tehdit) eslesemez.
        CrossPulseTracker u = new CrossPulseTracker();
        u.OnFire(true, 8, 600, 1f, true, false, out pw);
        Eq("ayni kok iki tarafta: etki yok", CrossPulseEffect.None, u.OnFire(false, 3, 600, 1.2f, true, false, out pw));
        // Pencere disi.
        CrossPulseTracker w = new CrossPulseTracker { window = 1.2f };
        w.OnFire(true, 8, 700, 1f, true, false, out pw);
        Eq("pencere disi (1.5 sn): etki yok", CrossPulseEffect.None, w.OnFire(false, 3, 701, 2.5f, true, false, out pw));
        // Rezonans pencereyi +0.4 uzatir ve gucu 1.25 yapar.
        CrossPulseTracker rz = new CrossPulseTracker { window = 1.2f };
        rz.OnFire(true, 8, 800, 1f, true, true, out pw);
        Eq("Rezonans: 1.5 sn hala pencere icinde", CrossPulseEffect.Sarsinti, rz.OnFire(false, 3, 801, 2.5f, true, true, out pw));
        NearEq("Rezonans gucu 1.25", 1.25f, pw);
        // Iki kalp gerekli: muhurlu ikinci kalple kayit bile tutulmaz.
        CrossPulseTracker sealedT = new CrossPulseTracker();
        sealedT.OnFire(true, 8, 900, 1f, false, false, out pw);
        Eq("muhurlu kalp: etki yok", CrossPulseEffect.None, sealedT.OnFire(false, 3, 901, 1.2f, false, false, out pw));
        sealedT.OnFire(true, 8, 902, 2f, false, false, out pw);
        Eq("muhur acilinca onceki muhurlu tetikleme sayilmaz", CrossPulseEffect.None, sealedT.OnFire(false, 3, 903, 2.2f, true, false, out pw));
        // Uyumsuz cift etki uretmez ama iki tarafi tuketmez; sonraki uyumlu tetikleme eslesir.
        CrossPulseTracker inc = new CrossPulseTracker();
        inc.OnFire(true, 7, 1000, 1f, true, false, out pw);   // Nefes (iyilesme)
        Eq("iyilesme x iyilesme (Aclik): etki yok", CrossPulseEffect.None, inc.OnFire(false, 6, 1001, 1.1f, true, false, out pw));
        Eq("ardindan saldiri jetonu: Kan Bagi", CrossPulseEffect.KanBagi, inc.OnFire(false, 4, 1002, 1.3f, true, false, out pw));
        // Etkiden sonra iki taraf silinir: ucuncu tetikleme eski Insan adimiyla zincir kuramaz (bekleme de var).
        Eq("etki sonrasi zincir yok", CrossPulseEffect.None, inc.OnFire(false, 3, 1003, 8f, true, false, out pw));
    }

    private static void W2SynergyRegistry()
    {
        IReadOnlyList<HiddenSynergyDef> all = HiddenSynergyCatalog.All;
        Eq("bes gizli sinerji", 5, all.Count);
        bool valid = true, named = true;
        HashSet<string> ids = new HashSet<string>();
        foreach (HiddenSynergyDef d in all)
        {
            if (!HiddenSynergyCatalog.IsValidPair(d)) valid = false;
            if (string.IsNullOrEmpty(d.name) || string.IsNullOrEmpty(d.description)) named = false;
            ids.Add(d.id);
        }
        Check("hepsi farkli agac, form-form degil", valid);
        Check("hepsinin Turkce adi ve aciklamasi var", named);
        Eq("kimlikler essiz", 5, ids.Count);
        Check("ayni agacin iki dali gecersiz", !HiddenSynergyCatalog.IsValidPair(new HiddenSynergyDef { specA = SkillTreeIds.CadenceBestekar, specB = SkillTreeIds.CadenceRezonans }));
        Check("Insan + Iblis dali gecersiz", !HiddenSynergyCatalog.IsValidPair(new HiddenSynergyDef { specA = SkillTreeIds.HumanAzim, specB = SkillTreeIds.DemonYutucu }));

        // Iki uzmanlasma da etkin olmali (Buyuk/Ustalik perk'i aktif listede).
        HiddenSynergyDef br = HiddenSynergyCatalog.Get(HiddenSynergyCatalog.BrokenReflection);
        List<PerkDef> ghost = PerkCatalog.Select(SkillTreeIds.Dash, PerkKind.Buyuk, SkillTreeIds.DashHayalet);
        List<PerkDef> mirror = PerkCatalog.Select(SkillTreeIds.Parry, PerkKind.Buyuk, SkillTreeIds.ParryAyna);
        List<PerkDef> mirrorYan = PerkCatalog.Select(SkillTreeIds.Parry, PerkKind.Yan, SkillTreeIds.ParryAyna);
        Check("katalogda Hayalet ve Ayna Buyuk perk'leri var", ghost.Count > 0 && mirror.Count > 0);
        List<string> act = new List<string> { ghost[0].id };
        Check("yalniz Hayalet: sinerji kapali", !HiddenSynergyCatalog.BothActive(br, act));
        if (mirrorYan.Count > 0)
        {
            act.Add(mirrorYan[0].id);
            Check("Ayna'nin yalniz Yan perk'i uzmanlasmayi etkin saymaz", !HiddenSynergyCatalog.BothActive(br, act));
        }
        act.Add(mirror[0].id);
        Check("Hayalet + Ayna Buyuk: sinerji acik", HiddenSynergyCatalog.BothActive(br, act));
        Check("AnyActive bunu gorur", HiddenSynergyCatalog.AnyActive(act));
        Check("bos liste: hic sinerji yok", !HiddenSynergyCatalog.AnyActive(new List<string>()));
        Check("baska sinerji (Sakli Irade) kapali", !HiddenSynergyCatalog.BothActive(HiddenSynergyCatalog.Get(HiddenSynergyCatalog.HiddenWill), act));

        // Gorunurluk: kesfedilen tam, iki dal secili ama kesfedilmemis ipucu, digerleri gizli.
        Eq("kesfedildi", SynergyVisibility.Discovered, HiddenSynergyCatalog.Visibility(br, true, false, false));
        Eq("iki dal secili: ipucu", SynergyVisibility.Hinted, HiddenSynergyCatalog.Visibility(br, false, true, true));
        Eq("tek dal: gizli", SynergyVisibility.Hidden, HiddenSynergyCatalog.Visibility(br, false, true, false));
        HashSet<string> disc = new HashSet<string> { HiddenSynergyCatalog.SpatialClash };
        Check("muhur gostergesi: Celik kesfedilmis sinerjide", HiddenSynergyCatalog.SpecInDiscovered(SkillTreeIds.ParryCelik, disc.Contains));
        Check("muhur gostergesi: Hayalet degil", !HiddenSynergyCatalog.SpecInDiscovered(SkillTreeIds.DashHayalet, disc.Contains));
    }

    private static void W2SynergyLimiters()
    {
        // Kirik Yansima: takas basina bir salim, pencere 1.5 sn.
        BrokenReflectionState b = new BrokenReflectionState { window = 1.5f };
        float x, y;
        Check("takas yokken etkisiz", !b.TryTake(1f, out x, out y));
        b.NoteSwap(3f, 4f, 10f);
        Check("pencere icinde ilk salim terk edilen noktadan", b.TryTake(11f, out x, out y) && x == 3f && y == 4f);
        Check("ikinci salim normal", !b.TryTake(11.2f, out x, out y));
        b.NoteSwap(1f, 1f, 20f);
        Check("pencere disi salim normal ve hak yanar", !b.TryTake(22f, out x, out y) && !b.TryTake(22.1f, out x, out y));

        SynergyGate g = new SynergyGate { cooldown = 5f };
        Check("kapi ilk tetik", g.TryFire(1f));
        Check("kapi bekleme icinde kapali", !g.TryFire(3f));
        Check("kapi bekleme sonrasi acik", g.TryFire(6f));
        SynergyOnce once = new SynergyOnce();
        Check("kok basina bir: ilk", once.TryConsume(42));
        Check("kok basina bir: tekrar yok", !once.TryConsume(42));
        Check("kok 0 hic sayilmaz", !once.TryConsume(0));

        // Yabanci Ritim tablosu: boss ozu hic, uyumsuz aile hic.
        Eq("kilic + saldiri", ForeignRhythmEffect.BladeEcho, ForeignRhythmTable.Resolve(EssenceFamily.Blade, PulseFamily.Attack));
        Eq("gizem + saldiri", ForeignRhythmEffect.ArcaneJump, ForeignRhythmTable.Resolve(EssenceFamily.Arcane, PulseFamily.Attack));
        Eq("siper + iyilesme", ForeignRhythmEffect.BulwarkWard, ForeignRhythmTable.Resolve(EssenceFamily.Bulwark, PulseFamily.Healing));
        Eq("cevik + tempo", ForeignRhythmEffect.SwiftStep, ForeignRhythmTable.Resolve(EssenceFamily.Swift, PulseFamily.Tempo));
        Eq("kilic + tempo: yok", ForeignRhythmEffect.None, ForeignRhythmTable.Resolve(EssenceFamily.Blade, PulseFamily.Tempo));
        Eq("hukumdar (boss) ozu: yok", ForeignRhythmEffect.None, ForeignRhythmTable.Resolve(EssenceFamily.Sovereign, PulseFamily.Attack));

        // Sakli Irade: kaybin yarisi, tavan 6, kayibi asamaz.
        NearEq("kayip 8 -> 4", 4f, HiddenWillRule.Soften(8f));
        NearEq("kayip 20 -> tavan 6", 6f, HiddenWillRule.Soften(20f));
        NearEq("kayip 0 -> 0", 0f, HiddenWillRule.Soften(0f));
        NearEq("pay 2 bile kayibi asamaz", 3f, HiddenWillRule.Soften(3f, 2f, 99f));
    }
}
