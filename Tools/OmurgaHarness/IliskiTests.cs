using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// 3C iliski sistemi, NPC'ler ve yoldaslar: kademeler, kapilar, kirginlik/barisma, romantizm, Ebe, Silahtar, Ayaz, Ozan,
// yoldas seviyesi/yara/cagri, diyalog verisi, olay yoneticisi, kayit uyumu.
public static partial class Program
{
    private static IliskiSaveState FreshIliski()
    {
        var s = new IliskiSaveState();
        s.Ensure();
        return s;
    }

    // ───────────────────────── 41 ─────────────────────────
    private static void IliskiKademeler()
    {
        var all = FreshIliski();
        Eq("alti NPC kurulur", 6, all.npcs.Count);
        NpcBondState ebe = all.Get(NpcIds.Ebe);
        Eq("baslangic Yabanci", 0, ebe.tier);
        Eq("esik Tanidik 10", 10, IliskiRules.Threshold(BondTier.Tanidik));
        Eq("esik Guven 30", 30, IliskiRules.Threshold(BondTier.Guven));
        Eq("esik Yakinlik 60", 60, IliskiRules.Threshold(BondTier.Yakinlik));
        Eq("esik Baglilik 100", 100, IliskiRules.Threshold(BondTier.Baglilik));

        // Puan kapiyi acmaz: bag esikte durur, tasmaz.
        Eq("Yabanci'da bag 10'da durur", 10, IliskiRules.AddBond(ebe, 25) + 0);
        Eq("bag 10", 10, ebe.bond);
        Check("bag esikte ama tanisma anisi yok: hazir degil", !IliskiRules.TierReady(ebe));
        IliskiRules.Remember(ebe, MemoryKinds.Tanisma, 0);
        Check("tanisma anisiyla hazir", IliskiRules.TierReady(ebe));
        Check("kademe sahnesi biter: Tanidik", IliskiRules.CompleteTierScene(ebe, 0) && ebe.Tier == BondTier.Tanidik);
        Check("kapi anisi kalici", ebe.memories.Any(m => m.kind == MemoryKinds.Tanisma && m.permanent));
        IliskiRules.AddBond(ebe, 100);
        Eq("Tanidik'ta bag 30'da durur", 30, ebe.bond);
        Check("Hub NPC'si: Guven kapisi gorev adimi ister", !IliskiRules.TierReady(ebe));
        ebe.questStep = 1;
        Check("gorev 1 ile Guven hazir", IliskiRules.TierReady(ebe));
        Eq("sahne kimligi", "altin:guven", IliskiRules.QueueTierSceneIfReady(ebe));
        Check("ayni sahne ikinci kez siraya girmez", IliskiRules.QueueTierSceneIfReady(ebe) == null);
        IliskiRules.CompleteTierScene(ebe, 1);
        IliskiRules.AddBond(ebe, -50);
        Eq("bag kademe esiginin altina dusmez", 30, ebe.bond);

        // Yoldas: Guven icin koruma ya da kurtardi anisi.
        NpcBondState elyra = all.Get(NpcIds.Elyra);
        elyra.tier = (int)BondTier.Tanidik; elyra.bond = 30; elyra.questStep = 3;
        Check("yoldas: gorev adimi Guven'i acmaz", !IliskiRules.TierReady(elyra));
        IliskiRules.Remember(elyra, MemoryKinds.Koruma, 2, "EnemyDuelist");
        Check("yoldas: koruma anisi Guven'i acar", IliskiRules.TierReady(elyra));
        IliskiRules.CompleteTierScene(elyra, 2);
        elyra.bond = 60; elyra.questStep = 1;
        Check("Yakinlik: gorev 2 olmadan kapali", !IliskiRules.TierReady(elyra));
        elyra.questStep = 2;
        Check("Yakinlik: agir an olmadan kapali", !IliskiRules.TierReady(elyra));
        IliskiRules.Remember(elyra, MemoryKinds.Fedakar, 3);
        Check("Yakinlik: fedakar olum agir an sayilir", IliskiRules.TierReady(elyra));
        IliskiRules.CompleteTierScene(elyra, 3);
        elyra.bond = 100;
        Check("Baglilik: son adim hazir degilse kapali", !IliskiRules.TierReady(elyra));
        elyra.finaleReady = true;
        Check("Baglilik: gorev 2 + son adim hazir", IliskiRules.TierReady(elyra));

        // Ani hafizasi: son 24 + kalicilar.
        var s = new NpcBondState { id = NpcIds.Ozan };
        s.Ensure();
        IliskiRules.Remember(s, MemoryKinds.Kademe, 0, permanent: true);
        for (int i = 0; i < 40; i++) IliskiRules.Remember(s, MemoryKinds.Koruma, i);
        Eq("24 gecici + 1 kalici", 25, s.memories.Count);
        Check("kalici ani silinmez", s.memories[0].kind == MemoryKinds.Kademe);
        Eq("en eski gecici atilir", 16, s.memories.Where(m => !m.permanent).Min(m => m.day));
    }

    // ───────────────────────── 42 ─────────────────────────
    private static void IliskiKirginlikRomantizm()
    {
        var all = FreshIliski();
        NpcBondState lilith = all.Get(NpcIds.Lilith);
        lilith.tier = 2; lilith.bond = 40;
        Check("kirginlik baslar", IliskiRules.StartGrudge(lilith, "yalan", 5));
        Check("kirginken ikinci kirginlik baslamaz", !IliskiRules.StartGrudge(lilith, "sus", 5));
        Eq("kirginken bag artmaz", 0, IliskiRules.AddBond(lilith, 3));
        Check("kirginken gundelik bag vermez", !IliskiRules.TryDailyTalk(lilith, 5));
        Eq("kirginlik gumusu sirada", "gumus:kirgin:yalan", IliskiRules.NextPending(lilith));
        lilith.bond = 60; lilith.questStep = 2; IliskiRules.Remember(lilith, MemoryKinds.AgirAn, 5);
        Check("kirginken kademe sahnesi acilmaz", !IliskiRules.TierReady(lilith));
        Check("barisma", IliskiRules.Forgive(all, lilith, 6, out bool breakup1) && !breakup1 && !lilith.Grudging);
        Eq("barisma altini sirada", "altin:barisma", IliskiRules.NextPending(lilith));
        Check("kirginlik anisi kalir", IliskiRules.HasMemory(lilith, MemoryKinds.Kirginlik));
        Check("Ebe kirilmaz", !IliskiRules.StartGrudge(all.Get(NpcIds.Ebe), "x", 1));

        // Siralama: once altin, sonra gumus, en yeni once.
        var o = all.Get(NpcIds.Ozan);
        IliskiRules.Queue(o, "gumus:a");
        IliskiRules.Queue(o, "altin:borc");
        IliskiRules.Queue(o, "gumus:b");
        Eq("altin once", "altin:borc", IliskiRules.NextPending(o));
        IliskiRules.MarkSeen(o, "altin:borc");
        Eq("sonra en yeni gumus", "gumus:b", IliskiRules.NextPending(o));
        Check("gorulen sahne tekrar siraya girmez", !IliskiRules.Queue(o, "altin:borc"));

        // Romantizm: tek, obur adaya gumus, kirginliktan ikinci barisma ayrilik.
        NpcBondState elyra = all.Get(NpcIds.Elyra);
        elyra.tier = 2;
        lilith.tier = 2;
        Check("Elyra romantizm", IliskiRules.ChooseRomance(all, elyra) && all.romance == NpcIds.Elyra);
        Check("ayni anda ikinci romantizm yok", !IliskiRules.ChooseRomance(all, lilith));
        Check("Lilith'e gumus", lilith.pending.Contains("gumus:romantizm-elyra"));
        Check("Yabanci'da romantizm yok", !IliskiRules.ChooseRomance(all, new NpcBondState { id = NpcIds.Elyra }));
        Check("aday olmayana romantizm yok", !IliskiRules.ChooseRomance(all, all.Get(NpcIds.Ozan)));
        IliskiRules.StartGrudge(elyra, "hep-one-atiyorsun", 7);
        IliskiRules.Forgive(all, elyra, 7, out bool b1);
        Check("ilk barisma ayrilik degil", !b1 && elyra.path == (int)BondPath.Romantizm);
        IliskiRules.StartGrudge(elyra, "yirmi-yil-alay", 8);
        IliskiRules.Forgive(all, elyra, 8, out bool b2);
        Check("romantizmde ikinci barisma ayrilik", b2 && elyra.path == (int)BondPath.Dostluk && all.romance == "");
        Check("ayrilik altini sirada", elyra.pending.Contains("altin:ayrilik"));
        Check("biten romantizm geri gelmez", !IliskiRules.ChooseRomance(all, elyra));
        Check("bos romantizm sonrasi obur aday secilebilir", IliskiRules.ChooseRomance(all, lilith));

        // Secenek etkileri
        var all2 = FreshIliski();
        NpcBondState v2 = all2.Get(NpcIds.Lilith);
        v2.tier = 2; v2.bond = 30;
        var chained = DialogueEffects.Apply(all2, v2, new List<string> { "aday", "sonra:altin:romantizm-kal", "bag+3" }, 4);
        Check("aday + zincir", all2.HasFlag("romantizm-aday:lilith") && chained.SequenceEqual(new[] { "altin:romantizm-kal" }));
        Eq("aday romantizmi baslatmaz (ikinci soru)", "", all2.romance);
        DialogueEffects.Apply(all2, v2, new List<string> { "dostluk" }, 4);
        Check("geri cekil: dostluk", v2.path == (int)BondPath.Dostluk && !all2.HasFlag("romantizm-aday:lilith"));
        DialogueEffects.Apply(all2, v2, new List<string> { "gorev:1" }, 4);
        Check("gorev adimi +8 ve ani", v2.questStep == 1 && IliskiRules.HasMemory(v2, MemoryKinds.Gorev1));
        DialogueEffects.Apply(all2, v2, new List<string> { "kirgin:yalan" }, 4);
        Check("kirgin etkisi", v2.grudge == "yalan");
    }

    // ───────────────────────── 43 ─────────────────────────
    private static void IliskiHubNpcleri()
    {
        // Ebe: gorunum esikleri (gun 1-10, 11-30, 31+), ad yazilinca durur.
        Eq("gun 1 -> 0", 0, IliskiRules.EbeLook(0, -1));
        Eq("gun 10 -> 0", 0, IliskiRules.EbeLook(9, -1));
        Eq("gun 11 -> 1", 1, IliskiRules.EbeLook(10, -1));
        Eq("gun 30 -> 1", 1, IliskiRules.EbeLook(29, -1));
        Eq("gun 31 -> 2", 2, IliskiRules.EbeLook(30, -1));
        Eq("ad gun 15'te yazildi: gun 50 yine 1", 1, IliskiRules.EbeLook(49, 14));
        // Yorgunluk: son 10 gunde 6'dan cok olum (K38: pencere 3 gunden 10'a cikti).
        var days = new List<int> { 3, 3, 4, 4, 5, 5 };
        Check("6 olum yorgun degil", !IliskiRules.EbeTired(days, 5));
        days.Add(5);
        Check("7 olum yorgun", IliskiRules.EbeTired(days, 5));
        Check("pencere icinde kalir: 3 gun sonra hala yorgun", IliskiRules.EbeTired(days, 8));
        Check("pencere kayar: 10 gun sonra yorgun degil", !IliskiRules.EbeTired(days, 15));
        // Gercek akis: kosu basina bir gun, gun basina en cok bir olum; olum bir onceki gune yazilir.
        var daily = new List<int> { 1, 2, 3, 4, 5, 6 };
        Check("ust uste 6 kosuda olum: yorgun degil", !IliskiRules.EbeTired(daily, 7));
        daily.Add(7);
        Check("ust uste 7 kosuda olum: yorgun (normal akista ulasilir)", IliskiRules.EbeTired(daily, 8));
        var mixed = new List<int> { 1, 2, 4, 5, 7, 8, 9 };
        Check("son 9 kosunun 7'sinde olum: yorgun", IliskiRules.EbeTired(mixed, 10));
        Check("en eski olum pencereden cikinca yorgun degil", !IliskiRules.EbeTired(mixed, 11));

        var all = FreshIliski();
        Eq("dogus sahnesi tutuldu", "tutuldu", IliskiRules.RebirthScene(all));
        Check("ad yokken yazilmaz", !IliskiRules.WriteName(all, 3));
        all.heroName = "Deneme";
        Check("ad yazilir", IliskiRules.WriteName(all, 3) && all.nameWrittenDay == 3);
        Eq("ilk kez kendin", "kendin", IliskiRules.RebirthScene(all));
        all.selfBirthSeen = true;
        Eq("sonra sahne yok", "yok", IliskiRules.RebirthScene(all));

        // Silahtar: Demirci bonusu yalniz eli cekince, yalniz silah gelistirmede.
        Eq("karar yok: bonus 0", 0f, IliskiRules.SmithSuccessBonus(all));
        Check("eli cek", IliskiRules.ChooseDoorframe(all, true));
        Check("+%5", Near(0.05f, IliskiRules.SmithSuccessBonus(all)));
        Check("karar bir kez", !IliskiRules.ChooseDoorframe(all, false));
        var all2 = FreshIliski();
        IliskiRules.ChooseDoorframe(all2, false);
        Check("birak: demir eldiven, bonus yok", all2.HasFlag("demir-eldiven") && IliskiRules.SmithSuccessBonus(all2) == 0f);
        Check("1. zorlama kirmaz", !IliskiRules.NoteForcedAwaken(all2, 2));
        Check("2. zorlama kirmaz", !IliskiRules.NoteForcedAwaken(all2, 2));
        Check("3. zorlama: Demiri dinlemiyorsun", IliskiRules.NoteForcedAwaken(all2, 2) && all2.Get(NpcIds.Silahtar).grudge == "demiri-dinlemiyorsun");
        var all3 = FreshIliski();
        IliskiRules.NoteForcedAwaken(all3, 2); IliskiRules.NoteForcedAwaken(all3, 2);
        Check("gun degisince sayac sifirlanir", !IliskiRules.NoteForcedAwaken(all3, 3));

        // Ayaz: formlar sira sira, vurulunca tekrar, sekiz temiz form barisma.
        var a = FreshIliski();
        var t = new TrainingSession(a.formsLearned, IliskiRules.FormCount);
        Check("ilk form ogrenilir", t.Defended(a, 1) && a.formsLearned == 1);
        Check("sira atlanmaz", !IliskiRules.LearnForm(a, 5));
        t.Hit();
        Eq("vurulunca seri biter", 0, t.cleanStreak);
        Eq("vurulunca form ayni", 1, t.formIndex);
        for (int i = 0; i < 7; i++) t.Defended(a, 1);
        Check("sekiz form", a.formsLearned == 8 && t.Finished);
        Eq("en iyi temiz seri 7", 7, a.bestCleanStreak);
        IliskiRules.StartGrudge(a.Get(NpcIds.Ayaz), "sozunu-kestin", 2);
        var t2 = new TrainingSession(0, IliskiRules.FormCount);
        for (int i = 0; i < 7; i++) t2.Defended(a, 2);
        Check("7 temiz form barismaz", a.Get(NpcIds.Ayaz).Grudging);
        t2.Defended(a, 2);
        Check("8 temiz form barisir", !a.Get(NpcIds.Ayaz).Grudging && a.Get(NpcIds.Ayaz).pending.Contains("altin:barisma"));
        Eq("form listesi 8 saldiri", 8, HeroineForms.AttackFormCount(HeroineForms.Current));
        Check("dokuzuncu aciklik", HeroineForms.Current.Get(8).IsOpening && HeroineForms.Current.Count == 9);
        // Entegrasyon: Egitim Alani 3F'nin zincirini okur (tek kaynak): cumleler, yanki ve dort atlayis ayni.
        var chain3F = HeroineFormChain.Default();
        bool same = true;
        for (int i = 0; i < chain3F.Count; i++) same &= HeroineForms.AttackForm(HeroineForms.Current, i).sentence == chain3F[i].line;
        Check("egitim formlari 3F cumleleriyle ayni", same);
        Check("7. form yanki, 8. form dort atlayis", HeroineForms.AttackForm(HeroineForms.Current, 6).kind == "yanki"
            && HeroineForms.AttackForm(HeroineForms.Current, 7).kind == "dortlu-atlayis");
        Check("aciklik cumlesi 3F'nin Pencere cumlesi", HeroineForms.Current.Get(8).sentence == HeroineFormChain.WindowLine);
        Check("formlar arasi bekleme 1,4 -> 0,6", Near(1.4f, HeroineForms.AttackForm(HeroineForms.Current, 0).gapSeconds)
            && Near(0.6f, HeroineForms.AttackForm(HeroineForms.Current, 7).gapSeconds));

        // Ozan: bes dize, son dize dort sona bagli.
        var oz = FreshIliski();
        Eq("dize 1", 1, IliskiRules.RecoverVerse(oz, "Boss_A"));
        Eq("ayni boss tekrar dize vermez", 0, IliskiRules.RecoverVerse(oz, "Boss_A"));
        foreach (string k in new[] { "B", "C", "D", "E", "F" }) IliskiRules.RecoverVerse(oz, k);
        Eq("en cok 5 dize", 5, oz.versesRecovered);
        Check("Ozan son boss'a gitmediyse son dize yok", !IliskiRules.SeeEnding(oz, IliskiRules.EndingKey("Human", "KillOther"), false) && oz.finalVerse == "");
        Check("Ozan son boss'ta: son dize yazilir", IliskiRules.SeeEnding(oz, IliskiRules.EndingKey("Demon", "SpareOther"), true));
        Eq("son dize anahtari", "Demon|SpareOther", oz.finalVerse);
        Eq("dort son", 4, IliskiRules.EndingKeys.Distinct().Count());
        Check("bilinmeyen son reddedilir", !IliskiRules.SeeEnding(oz, "x|y", true));
    }

    // ───────────────────────── 44 ─────────────────────────
    private static void IliskiYoldaslar()
    {
        Eq("seviye 1 (0)", 1, CompanionRules.Level(0f));
        Eq("seviye 2 (4)", 2, CompanionRules.Level(4f));
        Eq("seviye 2 (9.9)", 2, CompanionRules.Level(9.9f));
        Eq("seviye 3 (10)", 3, CompanionRules.Level(10f));
        Eq("seviye 4 (18)", 4, CompanionRules.Level(18f));
        Eq("seviye 5 (30)", 5, CompanionRules.Level(30f));
        Eq("yara 2 gun", 2, CompanionRules.InjuryDays(3));
        Eq("seviye 4'te 1 gun", 1, CompanionRules.InjuryDays(4));

        var all = FreshIliski();
        Eq("cagri hakki 1", 1, CompanionRules.CallsPerRun(all));
        NpcBondState ozan = all.Get(NpcIds.Ozan);
        ozan.companionXp = 10f;
        Eq("bir yoldas seviye 3: cagri hakki 2", 2, CompanionRules.CallsPerRun(all));

        NpcBondState elyra = all.Get(NpcIds.Elyra);
        Check("acilmamis cagrilamaz", !CompanionRules.Available(elyra, 0));
        elyra.unlocked = true;
        Check("acik ve saglam cagrilir", CompanionRules.Available(elyra, 0));
        Check("ilk dusus kirgin yapmaz", !CompanionRules.Fall(elyra, 5));
        Check("dusus gunu yarali", CompanionRules.IsInjured(elyra, 5));
        Check("gun 6 yarali", CompanionRules.IsInjured(elyra, 6));
        Check("gun 7 yarali", CompanionRules.IsInjured(elyra, 7));
        Check("gun 8 hazir (2 gun)", CompanionRules.Available(elyra, 8));
        Eq("gun 6'da kalan 2", 2, CompanionRules.InjuredDaysLeft(elyra, 6));
        Check("yarali cagrilamaz", !CompanionRules.Available(elyra, 7));
        NpcBondState lilith = all.Get(NpcIds.Lilith);
        lilith.unlocked = true; lilith.companionXp = 18f;
        CompanionRules.Fall(lilith, 5);
        Check("seviye 4: gun 6 yarali, 7 hazir", CompanionRules.IsInjured(lilith, 6) && CompanionRules.Available(lilith, 7));
        Check("ikinci dusus", !CompanionRules.Fall(elyra, 8));
        Check("son 5 gunde ucuncu: kirginlik", CompanionRules.Fall(elyra, 9) && elyra.grudge == "hep-one-atiyorsun");
        NpcBondState o2 = new NpcBondState { id = NpcIds.Ozan, unlocked = true };
        o2.Ensure();
        CompanionRules.Fall(o2, 0); CompanionRules.Fall(o2, 3);
        Check("pencere disindaki dusus sayilmaz", !CompanionRules.Fall(o2, 6) && !o2.Grudging);
        Check("kirginlik cagriyi engellemez (ilke 2)", CompanionRules.Available(new NpcBondState { id = NpcIds.Elyra, unlocked = true, grudge = "x" }, 0));
        Check("imza seviye 5'te", !CompanionRules.SignatureUnlocked(lilith) && CompanionRules.SignatureUnlocked(new NpcBondState { companionXp = 30f }));
        Check("ikinci hamle seviye 2'de", CompanionRules.SecondMoveUnlocked(new NpcBondState { companionXp = 4f }));

        var run = new CompanionRunState { callsAllowed = 1 };
        run.pendingCall = NpcIds.Elyra;
        Eq("cagri odaya baslar", NpcIds.Elyra, run.ConsumeCall());
        run.pendingCall = NpcIds.Ozan;
        Eq("hak bitince cagri yok", "", run.ConsumeCall());
        run.BeginRoom();
        int guards = 0;
        for (int i = 0; i < 5; i++) if (run.TryCountGuard()) guards++;
        Eq("oda basina 3 koruma", 3, guards);
        run.BeginRoom();
        for (int i = 0; i < 5; i++) if (run.TryCountGuard()) guards++;
        Eq("kosu basina 6 koruma", 6, guards);
        run.BeginRoom();
        Check("kurtarma oda basina 1", run.TryCountSave() && !run.TryCountSave());
        int rooms = 0;
        for (int i = 0; i < 5; i++) if (run.TryCountRoomTogether()) rooms++;
        Eq("birlikte oda kosu basina 3", 3, rooms);
        int kills = 0;
        for (int i = 0; i < 8; i++) if (run.TryCountKillTogether()) kills++;
        Eq("birlikte oldurme oda basina 5", 5, kills);

        Check("araya girip oldurulen fedakar", CompanionRules.IsSacrificialDeath(10f, -9999f, false, true));
        Check("4 sn icinde koruma + kritik yoldas fedakar", CompanionRules.IsSacrificialDeath(10f, 6.5f, true, false));
        Check("kritik degilse degil", !CompanionRules.IsSacrificialDeath(10f, 6.5f, false, false));
        Check("4 sn'den eski koruma degil", !CompanionRules.IsSacrificialDeath(10f, 5.5f, true, false));
    }

    // ───────────────────────── 45 ─────────────────────────
    private static void IliskiDiyalogVerisi()
    {
        string dir = Path.Combine(Kok(), "Assets", "_Project", "Resources", "Iliski");
        var books = new Dictionary<string, DialogueBook>();
        foreach (string id in NpcIds.All)
        {
            string path = Path.Combine(dir, id + ".txt");
            Check("dosya var: " + id, File.Exists(path));
            if (!File.Exists(path)) continue;
            DialogueBook b = DialogueBook.Parse(id, File.ReadAllText(path));
            books[id] = b;
            Check("ayristirma hatasiz: " + id, b.errors.Count == 0, string.Join(" | ", b.errors));
            int distinct = b.casual.Where(l => l.state == "").Select(l => l.text).Distinct().Count();
            Check("gundelik 20-30 satir: " + id + " (" + distinct + ")", distinct >= 18 && distinct <= 32);
            foreach (BondTier t in new[] { BondTier.Tanidik, BondTier.Guven, BondTier.Yakinlik, BondTier.Baglilik })
                Check("kademe sahnesi: " + id + " " + t, b.Scene(IliskiRules.TierSceneId(t)) != null);
            var bad = b.scenes.Values.SelectMany(s => s.steps).Where(st => st.IsChoice).SelectMany(st => st.choices)
                .SelectMany(c => c.effects).Where(e => !DialogueEffects.Known(e)).ToList();
            Check("etkiler bilinir: " + id, bad.Count == 0, string.Join(",", bad));
            var chains = b.scenes.Values.SelectMany(s => s.steps).Where(st => st.IsChoice).SelectMany(st => st.choices)
                .SelectMany(c => c.effects).Where(e => e.StartsWith("sonra:") && e != "sonra:altin:son-dize")
                .Select(e => e.Substring(6)).Where(x => b.Scene(x) == null).ToList();
            Check("zincir sahneleri var: " + id, chains.Count == 0, string.Join(",", chains));
            if (id != NpcIds.Ebe) Check("kirgin havuzu: " + id, b.CasualCount("kirgin") >= 2);
            Check("tanisma sahnesi bag ve ani verir: " + id, b.Scene("altin:tanidik").steps.Where(s => s.IsChoice)
                .All(s => s.choices.All(c => c.effects.Contains("ani:tanisma") && c.effects.Contains("bag+10"))));
            if (NpcIds.IsCompanion(id))
            {
                foreach (string ev in new[] { "cagri", "dustu", "bekler", "koruma" })
                    Check("savas satiri " + id + ":" + ev, b.battle.Any(l => l.battleEvent == ev));
                Check("yarali havuzu: " + id, b.CasualCount("yarali") >= 2);
                foreach (string sc in new[] { "altin:fedakar", "altin:borc", "altin:barisma" })
                    Check("yoldas sahnesi " + id + " " + sc, b.Scene(sc) != null);
                Check("kirgin:hep-one-atiyorsun gumusu " + id, b.Scene("gumus:kirgin:hep-one-atiyorsun") != null);
            }
            if (NpcIds.IsRomanceCandidate(id))
            {
                Check("romantizm ikinci soru: " + id, b.Scene("altin:romantizm-kal") != null);
                Check("romantik secenek isaretli: " + id, b.Scene("altin:yakinlik").steps.Any(s => s.IsChoice && s.choices.Any(c => c.Romantic)));
                Check("romantik havuz: " + id, b.CasualCount("romantik") >= 2);
                Check("ayrilik sahnesi: " + id, b.Scene("altin:ayrilik") != null);
            }
            if (id != NpcIds.Ozan) Check("Ozan dizesi gumusu: " + id, b.Scene("gumus:ozan-dizesi") != null);
        }
        if (books.Count < 6) return;
        Check("Lilith savasta yalniz bitirince konusur", books[NpcIds.Lilith].battle.Where(l => l.battleEvent == "bitti").All(l => l.text == "Bitti."));
        Check("Ebe yorgun havuzu", books[NpcIds.Ebe].CasualCount("yorgun") >= 3);
        foreach (string v in new[] { "insan-oldur", "insan-birak", "iblis-oldur", "iblis-birak" })
            Check("Ozan son dize " + v, books[NpcIds.Ozan].Scene("altin:son-dize-" + v) != null);
        for (int i = 1; i <= 5; i++) Check("Ozan dize " + i, books[NpcIds.Ozan].Scene("gumus:dize-" + i) != null);
        Check("Silahtar Pervaz iki secenek", books[NpcIds.Silahtar].Scene("altin:baglilik").steps.Any(s => s.IsChoice
            && s.choices.Any(c => c.effects.Contains("pervaz:cek")) && s.choices.Any(c => c.effects.Contains("pervaz:birak"))));
        Check("Ebe Baglilik adi yazar", books[NpcIds.Ebe].Scene("altin:baglilik").steps.Any(s => s.IsChoice && s.choices.All(c => c.effects.Contains("ad-yaz"))));
        Check("iki NPC'nin altini", books[NpcIds.Silahtar].Scene("altin:kapinin-iki-yani") != null);

        // Yoneticinin siraya koydugu her gumus/altin sahibinin dosyasinda var.
        var expected = new Dictionary<string, string[]>
        {
            [NpcIds.Ebe] = new[] { "gumus:ilk-olum", "gumus:olum-10", "gumus:ayni-boss-3", "gumus:ilk-dene", "gumus:form-secimi", "gumus:ilk-beyaz-sac", "gumus:yorgun", "gumus:bos-sayfa", "gumus:ad-soylendi", "gumus:arasi-silahtar" },
            [NpcIds.Silahtar] = new[] { "gumus:pervaz-1", "gumus:sovalye-yenildi", "gumus:kirgin:demiri-dinlemiyorsun", "gumus:kirgin:heroine-oldu", "gumus:arasi-ebe", "gumus:ilk-uyandirma", "gumus:form-secimi" },
            [NpcIds.Ayaz] = new[] { "gumus:ilk-form", "gumus:dort-form", "gumus:sekiz-form", "gumus:heroine-faz3", "gumus:kirgin:sozunu-kestin", "gumus:form-secimi" },
            [NpcIds.Elyra] = new[] { "gumus:ilk-dusus", "gumus:harita-parcasi", "gumus:mahalle-temizlendi", "gumus:kurtardi", "gumus:romantizm-lilith", "gumus:arasi-lilith", "gumus:form-secimi" },
            [NpcIds.Lilith] = new[] { "gumus:emir-kagidi", "gumus:emir-okundu", "gumus:kirgin:yalan", "gumus:kirgin:sus", "gumus:kirgin:demonking-oldu", "gumus:romantizm-elyra", "gumus:arasi-elyra", "altin:soguk-kirik-boynuz", "gumus:form-secimi" },
            [NpcIds.Ozan] = new[] { "gumus:sarkim-seni-gordu", "gumus:kirgin:sarkimi-dinlemedin", "gumus:form-secimi" },
        };
        foreach (var kv in expected)
            foreach (string sc in kv.Value)
                Check("sahne var " + kv.Key + " " + sc, books[kv.Key].Scene(sc) != null);

        // Secici: son soylenen hemen tekrar etmez; degisken dolamazsa satir atlanir.
        var all = FreshIliski();
        NpcBondState ebe = all.Get(NpcIds.Ebe);
        ebe.tier = 1;
        string prev = null;
        bool repeated = false;
        for (int i = 0; i < 60; i++)
        {
            string line = DialoguePicker.PickCasual(books[NpcIds.Ebe], ebe, all, "", i * 7919, 3);
            if (line == prev) repeated = true;
            prev = line;
        }
        Check("gundelik son soylenen hemen tekrar etmez", !repeated);
        Check("ad bilinmezken {ad} satiri cikmaz", Enumerable.Range(0, 200).Select(i => DialoguePicker.PickCasual(books[NpcIds.Ebe], ebe, all, "", i, 3)).All(l => l != null && !l.Contains("{")));
        Eq("{gun} doldurulur", "Gun 4.", DialoguePicker.Fill("Gun {gun}.", ebe, all, 3));
        Check("{ad} yokken null", DialoguePicker.Fill("{ad}.", ebe, all, 3) == null);
        IliskiRules.Remember(ebe, MemoryKinds.Koruma, 1, "Muhafız");
        Eq("{ani:koruma} dusman adi", "dunku Muhafız", DialoguePicker.Fill("dunku {ani:koruma}", ebe, all, 3));
        Eq("kirgin durumu", "kirgin", DialoguePicker.CasualState(new NpcBondState { id = NpcIds.Elyra, grudge = "x" }, true, false, 0));
        Eq("yarali durumu", "yarali", DialoguePicker.CasualState(new NpcBondState { id = NpcIds.Elyra }, true, false, 0));
        Eq("Ebe yorgun", "yorgun", DialoguePicker.CasualState(ebe, false, true, 0));
        var lilith = all.Get(NpcIds.Lilith);
        lilith.grudge = "yalan";
        string cold = DialoguePicker.PickCasual(books[NpcIds.Lilith], lilith, all, "kirgin", 3, 3);
        Check("kirginken soguk havuz", books[NpcIds.Lilith].casual.Any(l => l.state == "kirgin" && l.text == cold));
        string bark = DialoguePicker.PickBattle(books[NpcIds.Elyra], all.Get(NpcIds.Elyra), all, "gordum", 1, null);
        Check("savas satiri secilir", bark != null && books[NpcIds.Elyra].battle.Any(l => l.text == bark));
        Check("Yabanci'da Guven satiri cikmaz", Enumerable.Range(0, 100).All(i =>
            !books[NpcIds.Ayaz].casual.Any(l => l.minTier >= 2 && l.text == DialoguePicker.PickCasual(books[NpcIds.Ayaz], new NpcBondState { id = NpcIds.Ayaz }, all, "", i, 0))));
    }

    // ───────────────────────── 46 ─────────────────────────
    private static void IliskiYonetici()
    {
        var all = FreshIliski();
        IliskiDirector.OnHubEnter(all, 0);
        Check("gun 1: Ozan gelmedi", !all.Get(NpcIds.Ozan).unlocked);
        IliskiDirector.OnHubEnter(all, IliskiDirector.OzanArrivalDayIndex);
        Check("gun 5: Ozan geldi", all.Get(NpcIds.Ozan).unlocked);

        var q = IliskiDirector.OnHubEnter(all, 10);
        Check("Ebe'nin ilk beyaz saci (gun 11)", q.Contains("ebe:gumus:ilk-beyaz-sac"));
        Check("ikinci giriste tekrar yok", !IliskiDirector.OnHubEnter(all, 11).Contains("ebe:gumus:ilk-beyaz-sac"));

        q = IliskiDirector.OnDeath(all, 3, "Boss_X");
        Check("ilk olum gumusu", q.Contains("ebe:gumus:ilk-olum"));
        IliskiDirector.OnDeath(all, 3, "Boss_X");
        q = IliskiDirector.OnDeath(all, 3, "Boss_X");
        Check("ayni boss'a ucuncu yenilgi", q.Contains("ebe:gumus:ayni-boss-3"));
        for (int i = 0; i < 4; i++) IliskiDirector.OnDeath(all, 4, null);
        q = IliskiDirector.OnHubEnter(all, 4);
        Check("7 olum / 3 gun: Ebe yorgun gumusu", q.Contains("ebe:gumus:yorgun"));

        q = IliskiDirector.OnBossDefeated(all, "Boss_A");
        Check("dize 1 -> Ozan ve Ebe", q.Contains("ozan:gumus:dize-1") && q.Contains("ebe:gumus:ozan-dizesi"));
        q = IliskiDirector.OnBossDefeated(all, "Boss_B");
        Check("dize 2 -> Silahtar", q.Contains("silahtar:gumus:ozan-dizesi"));

        q = IliskiDirector.OnStoryEvent(all, HikayeOlaylari.AdSoylendi, "Yıldız", 6);
        Check("ad soylendi: Ebe gumusu, son adim hazir", all.heroName == "Yıldız" && q.Contains("ebe:gumus:ad-soylendi") && all.Get(NpcIds.Ebe).finaleReady);
        IliskiDirector.OnStoryEvent(all, HikayeOlaylari.AdSoylendi, "Baska", 6);
        Eq("ad bir kez", "Yıldız", all.heroName);
        q = IliskiDirector.OnStoryEvent(all, HikayeOlaylari.SovalyeYenildi, "", 6);
        Check("sovalye: Silahtar gumusu", q.Contains("silahtar:gumus:sovalye-yenildi") && all.Get(NpcIds.Silahtar).finaleReady);
        q = IliskiDirector.OnStoryEvent(all, HikayeOlaylari.HeroinePenceredeOldu, "", 6);
        Check("Pencere'de oldurme: Ayaz kirgin", all.Get(NpcIds.Ayaz).grudge == "sozunu-kestin");
        IliskiDirector.OnStoryEvent(all, HikayeOlaylari.HeroineOldu, "", 6);
        Check("Heroine olduruldu: Silahtar agir kirgin", all.Get(NpcIds.Silahtar).grudge == "heroine-oldu");
        IliskiDirector.OnStoryEvent(all, HikayeOlaylari.AnneninKilici, "", 7);
        Check("Annenin Kilici: Silahtar barisir", !all.Get(NpcIds.Silahtar).Grudging);
        IliskiDirector.OnStoryEvent(all, HikayeOlaylari.DemonKingOldu, "", 7);
        Check("Demon King olduruldu: Lilith kirgin", all.Get(NpcIds.Lilith).grudge == "demonking-oldu");
        q = IliskiDirector.OnStoryEvent(all, HikayeOlaylari.EmirKagidi, "", 7);
        Check("emir kagidi: Lilith gumusu", q.Contains("lilith:gumus:emir-kagidi"));

        var f = FreshIliski();
        f.Get(NpcIds.Ebe).tier = 1;
        q = IliskiDirector.OnFormChosen(f, true);
        Check("form secimi: Lilith acilir, Kirik Boynuz sogukluk", f.Get(NpcIds.Lilith).unlocked && f.HasFlag("lilith-soguk"));
        Check("form gumusu tanidik NPC'ye", q.Contains("ebe:gumus:form-secimi") && !q.Contains("ayaz:gumus:form-secimi"));
        NpcBondState v = f.Get(NpcIds.Lilith);
        v.tier = 1; v.bond = 30; IliskiRules.Remember(v, MemoryKinds.Koruma, 1);
        q = IliskiDirector.OnHubEnter(f, 2);
        Check("Lilith sogukken once Kirik Boynuz sahnesi", q.Contains("lilith:altin:soguk-kirik-boynuz") && !q.Contains("lilith:altin:guven"));
        IliskiRules.MarkSeen(v, "altin:soguk-kirik-boynuz");
        q = IliskiDirector.OnHubEnter(f, 2);
        Check("sonra Guven sahnesi", q.Contains("lilith:altin:guven"));

        // Elyra: kesif, harita parcasi, mahalle.
        var n = FreshIliski();
        IliskiDirector.OnRoomCleared(n, 1, "", false, false, true);
        Check("bir oda: Elyra yok", !n.Get(NpcIds.Elyra).unlocked);
        IliskiDirector.OnRoomCleared(n, 2, "", false, false, true);
        Check("ikinci oda: Elyra kesfedildi", n.Get(NpcIds.Elyra).unlocked);
        n.Get(NpcIds.Elyra).tier = 1;
        q = IliskiDirector.OnRoomCleared(n, 3, NpcIds.Elyra, false, false, true);
        Check("Elyra dustuyse parca yok", q.Count == 0);
        q = IliskiDirector.OnRoomCleared(n, 3, NpcIds.Elyra, true, false, true);
        Check("Elyra ayaktaysa harita parcasi", q.Contains("elyra:gumus:harita-parcasi"));
        n.Get(NpcIds.Elyra).questStep = 1;
        q = IliskiDirector.OnRoomCleared(n, 9, NpcIds.Elyra, true, true, false);
        Check("mahalle temizlendi", q.Contains("elyra:gumus:mahalle-temizlendi") && n.Get(NpcIds.Elyra).finaleReady);

        // Ozan: uc gun konusmadan cikis.
        var o = FreshIliski();
        NpcBondState oz = o.Get(NpcIds.Ozan);
        oz.unlocked = true; oz.tier = 1;
        Check("1. gun", !IliskiDirector.OnRunStart(o, 5));
        Check("ayni gun ikinci kosu sayilmaz", !IliskiDirector.OnRunStart(o, 5));
        Check("2. gun", !IliskiDirector.OnRunStart(o, 6));
        Check("3. gun: Sarkimi dinlemedin", IliskiDirector.OnRunStart(o, 7) && oz.grudge == "sarkimi-dinlemedin");
        var o2 = FreshIliski();
        NpcBondState oz2 = o2.Get(NpcIds.Ozan);
        oz2.unlocked = true; oz2.tier = 1;
        IliskiDirector.OnRunStart(o2, 5); IliskiDirector.OnRunStart(o2, 6);
        IliskiRules.TryDailyTalk(oz2, 7);
        Check("konusunca seri sifirlanir", !IliskiDirector.OnRunStart(o2, 7) && oz2.ignoredStreak == 0);

        // Egitim gumusleri
        var a = FreshIliski();
        IliskiRules.LearnForm(a, 0);
        Check("ilk form gumusu", IliskiDirector.OnFormLearned(a).Contains("ayaz:gumus:ilk-form"));
        Check("10 sayfa: bos sayfa gumusu", IliskiDirector.OnPediaPagesOpened(a, 10).Contains("ebe:gumus:bos-sayfa"));
        Check("9 sayfa: yok", IliskiDirector.OnPediaPagesOpened(FreshIliski(), 9).Count == 0);
    }

    // ───────────────────────── 47 ─────────────────────────
    private static void IliskiKayit()
    {
        var fresh = new SaveData();
        Check("yeni kayitta iliski blogu", fresh.iliski != null);
        var old = new SaveData { iliski = null };
        old.EnsureProgressionState();
        Check("eski kayit: Ensure alti NPC'yi Yabanci kurar", old.iliski != null && old.iliski.npcs.Count == 6 && old.iliski.npcs.All(x => x.tier == 0 && x.bond == 0));
        var dirty = new IliskiSaveState
        {
            npcs = new List<NpcBondState> { null, new NpcBondState { id = "bilinmeyen" }, new NpcBondState { id = NpcIds.Elyra, bond = 500, tier = 9, memories = null },
                new NpcBondState { id = NpcIds.Elyra, bond = 5 } },
            flags = null, deathDays = null, formsLearned = 40, versesRecovered = -3, romance = NpcIds.Ozan,
        };
        dirty.Ensure();
        Eq("tekrar/bilinmeyen NPC atilir, eksikler eklenir", 6, dirty.npcs.Count);
        NpcBondState elyra = dirty.Get(NpcIds.Elyra);
        Check("sinirlar: kademe 4, bag 100", elyra.tier == 4 && elyra.bond == 100 && elyra.memories != null);
        Check("form ve dize sinirlari", dirty.formsLearned == 8 && dirty.versesRecovered == 0);
        Eq("aday olmayan romantizm temizlenir", "", dirty.romance);
        string sig = string.Join("|", dirty.npcs.Select(x => x.id + x.bond + x.tier));
        dirty.Ensure();
        Eq("Ensure idempotent", sig, string.Join("|", dirty.npcs.Select(x => x.id + x.bond + x.tier)));
        // 2026-12-05 ad karari: eski kayittaki "nare"/"vesa" kimlikleri Elyra/Lilith'e tasinir, bag ve romantizm kaybolmaz.
        var renamed = new IliskiSaveState
        {
            npcs = new List<NpcBondState> { new NpcBondState { id = "nare", bond = 42, tier = 2 }, new NpcBondState { id = "vesa", bond = 17, tier = 1 } },
            romance = "vesa",
        };
        renamed.Ensure();
        Check("eski ad: nare -> Elyra bagi korunur", renamed.Get(NpcIds.Elyra).bond == 42 && renamed.Get(NpcIds.Elyra).tier == 2);
        Check("eski ad: vesa -> Lilith bagi korunur", renamed.Get(NpcIds.Lilith).bond == 17 && renamed.npcs.Count == 6);
        Eq("eski ad: romantizm vesa -> lilith", NpcIds.Lilith, renamed.romance);
    }
}
