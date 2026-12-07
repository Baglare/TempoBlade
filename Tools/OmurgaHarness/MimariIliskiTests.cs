using System;
using System.Collections.Generic;
using System.Linq;

// Mimari bulgu duzeltmeleri, iliski hatti (kaynak-kod-inceleme-4): K36 yarida kapatilan konusma, K37 secilemeyen
// romantik secenek, K39 Ozan'in koruma barismasi, K40 ortak oldurmede olay sirasi, K41 kapi anisinin budanmasi.
public static partial class Program
{
    /// <summary>Lilith: Guven'de, Yakinlik sahnesi hazir ve sirada (bag 60, gorev 2, agir an).</summary>
    private static NpcBondState LilithAtYakinlikGate(IliskiSaveState all)
    {
        NpcBondState v = all.Get(NpcIds.Lilith);
        v.unlocked = true;
        v.tier = (int)BondTier.Guven;
        v.bond = 60;
        v.questStep = 2;
        v.seen.Add("altin:tanidik");
        IliskiRules.Remember(v, MemoryKinds.AgirAn, 2);
        IliskiRules.Queue(v, "altin:yakinlik");
        return v;
    }

    private static void ToChoice(NpcConversation c)
    {
        for (int guard = 0; guard < 64 && c.Current != null && !c.Current.IsChoice; guard++) c.Advance();
    }

    // ───────────────────────── K36 ─────────────────────────
    private static void MimariIliskiYaridaKapatma()
    {
        DialogueBook elyraBook = IliskiBook(NpcIds.Elyra);
        DialogueBook lilithBook = IliskiBook(NpcIds.Lilith);

        // Secim yap -> kapat -> yeniden ac: etki ikinci kez uygulanmaz.
        var all = FreshIliski();
        NpcBondState e = all.Get(NpcIds.Elyra);
        e.unlocked = true;
        e.tier = (int)BondTier.Guven;
        e.bond = 35;
        e.questStep = 1;
        e.lastDailyDay = 4; // gundelik bag sayimi karismasin
        e.seen.Add("altin:tanidik");
        IliskiRules.Queue(e, "gumus:mahalle-temizlendi");
        NpcConversation c = NpcConversation.Begin(elyraBook, all, NpcIds.Elyra, 4, 1, false);
        Eq("K36 sahne acildi", "gumus:mahalle-temizlendi", c.SceneId);
        ToChoice(c);
        c.Choose(0); // gorev:2 ani:agir-an
        Check("K36 secimden sonra cevap satiri var (sahne bitmedi)", !c.Done && c.Current != null && !c.Current.IsChoice);
        int bondAfterChoice = e.bond;
        Eq("K36 secim etkisi bir kez: gorev 2", 2, e.questStep);
        Eq("K36 secim etkisi bir kez: agir an", 1, IliskiRules.CountMemories(e, MemoryKinds.AgirAn));
        c.Abandon(); // Esc
        Check("K36 kapatilan konusma bitti", c.Done && c.Current == null);
        Check("K36 secimi yapilmis sahne gorulmus sayilir", e.seen.Contains("gumus:mahalle-temizlendi") && !e.pending.Contains("gumus:mahalle-temizlendi"));
        Check("K36 oynanan sahne kaydi", c.Played.SequenceEqual(new[] { "gumus:mahalle-temizlendi" }), string.Join(",", c.Played));
        NpcConversation again = NpcConversation.Begin(elyraBook, all, NpcIds.Elyra, 4, 1, false);
        Check("K36 yeniden acinca sahne bastan oynamaz", again.SceneId != "gumus:mahalle-temizlendi", again.SceneId);
        PlayThrough(again);
        Eq("K36 bag ikinci kez artmadi", bondAfterChoice, e.bond);
        Eq("K36 ani ikinci kez yazilmadi", 1, IliskiRules.CountMemories(e, MemoryKinds.AgirAn));
        Eq("K36 gorev adimi ayni", 2, e.questStep);
        again.Abandon();
        Check("K36 bitmis konusmada Abandon bir sey yapmaz", again.Done && e.pending.Count == 0, string.Join(",", e.pending));

        // Secim yapilmadan kapatma: sahne eskisi gibi bekler, etki yok.
        var b = FreshIliski();
        NpcBondState eb = b.Get(NpcIds.Elyra);
        eb.unlocked = true;
        eb.tier = (int)BondTier.Guven;
        eb.bond = 35;
        eb.questStep = 1;
        eb.seen.Add("altin:tanidik");
        IliskiRules.Queue(eb, "gumus:mahalle-temizlendi");
        NpcConversation early = NpcConversation.Begin(elyraBook, b, NpcIds.Elyra, 4, 1, false);
        early.Advance();
        early.Abandon();
        Check("K36 secimsiz kapatma: sahne bekler", eb.pending.Contains("gumus:mahalle-temizlendi") && !eb.seen.Contains("gumus:mahalle-temizlendi"));
        Check("K36 secimsiz kapatma: etki yok", eb.questStep == 1 && eb.bond == 35 && early.Played.Count == 0);
        NpcConversation retry = NpcConversation.Begin(elyraBook, b, NpcIds.Elyra, 4, 1, false);
        Eq("K36 secimsiz kapatma: sahne yeniden oynar", "gumus:mahalle-temizlendi", retry.SceneId);

        // Kademe sahnesi + zincir: secimden sonra kapat -> kademe ilerler, zincir sahnesi kaybolmaz.
        var a = FreshIliski();
        NpcBondState v = LilithAtYakinlikGate(a);
        NpcConversation r = NpcConversation.Begin(lilithBook, a, NpcIds.Lilith, 5, 1, false);
        Eq("K36 Yakinlik sahnesi", "altin:yakinlik", r.SceneId);
        ToChoice(r);
        r.Choose(r.Current.choices.FindIndex(ch => ch.Romantic)); // aday sonra:altin:romantizm-kal
        Check("K36 zincir henuz oynamadi", !r.Done && r.SceneId == "altin:yakinlik");
        r.Abandon();
        Check("K36 kademe sahnesi kesinlesti", v.seen.Contains("altin:yakinlik") && v.tier == (int)BondTier.Yakinlik && r.TiersGained.Contains(BondTier.Yakinlik));
        Check("K36 zincir sahnesi bekleyenlere yazildi", v.pending.Contains("altin:romantizm-kal") && !v.seen.Contains("altin:romantizm-kal"),
            string.Join(",", v.pending));
        Check("K36 aday bayragi bir kez", a.flags.Count(f => f == "romantizm-aday:lilith") == 1);
        NpcConversation r2 = NpcConversation.Begin(lilithBook, a, NpcIds.Lilith, 5, 1, false);
        Eq("K36 yeniden acinca zincir sahnesi oynar", "altin:romantizm-kal", r2.SceneId);
        PlayThrough(r2, 0); // Kal
        Check("K36 zincir sahnesi tamamlandi: romantizm kuruldu", a.romance == NpcIds.Lilith && v.path == (int)BondPath.Romantizm && v.seen.Contains("altin:romantizm-kal"));

        // Zincirle acilan sahne secim yapilmadan kapatilirsa bekleyenlere geri konur.
        var a2 = FreshIliski();
        NpcBondState v2 = LilithAtYakinlikGate(a2);
        NpcConversation z = NpcConversation.Begin(lilithBook, a2, NpcIds.Lilith, 5, 1, false);
        ToChoice(z);
        z.Choose(z.Current.choices.FindIndex(ch => ch.Romantic));
        ToChoice(z); // cevabi gec: Yakinlik biter, romantizm-kal acilir
        Eq("K36 zincir sahnesi acildi", "altin:romantizm-kal", z.SceneId);
        Check("K36 zincir sahnesi acilinca bekleyenlerde degil", !v2.pending.Contains("altin:romantizm-kal"));
        z.Abandon();
        Check("K36 secimsiz kapatilan zincir sahnesi geri kondu", v2.pending.Contains("altin:romantizm-kal") && !v2.seen.Contains("altin:romantizm-kal"));
        Eq("K36 romantizm kurulmadi (secim yapilmadi)", "", a2.romance);
        NpcConversation z2 = NpcConversation.Begin(lilithBook, a2, NpcIds.Lilith, 5, 1, false);
        Eq("K36 zincir sahnesi yeniden oynar", "altin:romantizm-kal", z2.SceneId);

        // Birden cok zincir: oynama sirasi korunur.
        DialogueBook chainBook = DialogueBook.Parse(NpcIds.Ayaz,
            "[gumus bas]\nSatir.\n? Sec => bag+1 sonra:gumus:iki sonra:gumus:uc\n= Cevap.\n\n[gumus iki]\nIki.\n\n[gumus uc]\nUc.\n");
        Eq("K36 deneme kitabi hatasiz", 0, chainBook.errors.Count);
        var a3 = FreshIliski();
        NpcBondState ay = a3.Get(NpcIds.Ayaz);
        ay.tier = (int)BondTier.Tanidik;
        ay.bond = 12;
        ay.seen.Add("altin:tanidik");
        IliskiRules.Queue(ay, "gumus:bas");
        NpcConversation m = NpcConversation.Begin(chainBook, a3, NpcIds.Ayaz, 1, 1, false);
        ToChoice(m);
        m.Choose(0);
        m.Abandon();
        Eq("K36 bag bir kez", 13, ay.bond);
        NpcConversation m2 = NpcConversation.Begin(chainBook, a3, NpcIds.Ayaz, 1, 1, false);
        PlayThrough(m2);
        NpcConversation m3 = NpcConversation.Begin(chainBook, a3, NpcIds.Ayaz, 1, 1, false);
        PlayThrough(m3);
        Check("K36 zincir sirasi korunur (iki, sonra uc)", m2.Played.SequenceEqual(new[] { "gumus:iki" }) && m3.Played.SequenceEqual(new[] { "gumus:uc" }),
            string.Join(",", m2.Played) + " | " + string.Join(",", m3.Played));
        Eq("K36 bag sonra da ayni", 13, ay.bond);

        // Gundelik satirda kapatma: yan etki yok.
        var a4 = FreshIliski();
        NpcBondState ebe = a4.Get(NpcIds.Ebe);
        ebe.tier = (int)BondTier.Tanidik;
        ebe.bond = 12;
        ebe.seen.Add("altin:tanidik");
        NpcConversation g = NpcConversation.Begin(IliskiBook(NpcIds.Ebe), a4, NpcIds.Ebe, 2, 3, false);
        g.Abandon();
        Check("K36 gundelikte kapatma: bekleyen/gorulen degismez", g.Done && ebe.pending.Count == 0 && ebe.seen.Count == 1 && g.Played.Count == 0);
    }

    // ───────────────────────── K37 ─────────────────────────
    private static void MimariIliskiRomantikSecenek()
    {
        DialogueBook lilithBook = IliskiBook(NpcIds.Lilith);

        // Kural: CanChooseRomance, ChooseRomance ile ayni karari verir ve durumu degistirmez.
        var all = FreshIliski();
        NpcBondState elyra = all.Get(NpcIds.Elyra);
        NpcBondState lilith = LilithAtYakinlikGate(all);
        elyra.tier = (int)BondTier.Guven;
        Check("K37 romantizm yokken iki aday da secilebilir", IliskiRules.CanChooseRomance(all, elyra) && IliskiRules.CanChooseRomance(all, lilith));
        Check("K37 sorgu durumu degistirmez", all.romance == "" && elyra.path == (int)BondPath.Belirsiz && !lilith.pending.Contains("gumus:romantizm-elyra"));
        Check("K37 aday olmayan / Yabanci secilemez", !IliskiRules.CanChooseRomance(all, all.Get(NpcIds.Ozan))
            && !IliskiRules.CanChooseRomance(all, new NpcBondState { id = NpcIds.Elyra }));
        Check("K37 Elyra romantizmi kurulur", IliskiRules.ChooseRomance(all, elyra));
        Check("K37 tek iliski kurali: ikinci aday secilemez", !IliskiRules.CanChooseRomance(all, lilith) && !IliskiRules.ChooseRomance(all, lilith));
        Check("K37 suren romantizmin sahibi secilebilir kalir", IliskiRules.CanChooseRomance(all, elyra));

        // Elyra ile romantizm surerken Lilith'in Yakinlik sahnesi: romantik secenek gorunmez, dostluk yolu acik.
        NpcConversation c = NpcConversation.Begin(lilithBook, all, NpcIds.Lilith, 5, 1, false);
        Eq("K37 Lilith Yakinlik sahnesi", "altin:yakinlik", c.SceneId);
        ToChoice(c);
        Check("K37 romantik secenek gizli", c.Current != null && c.Current.IsChoice && c.Current.choices.Count == 1 && !c.Current.choices[0].Romantic,
            c.Current != null && c.Current.IsChoice ? string.Join(" | ", c.Current.choices.Select(x => x.text)) : "secenek yok");
        Check("K37 kitap verisi degismedi (sahnede iki secenek)", lilithBook.Scene("altin:yakinlik").steps.First(s => s.IsChoice).choices.Count == 2);
        PlayThrough(c, 0);
        Check("K37 dostluk yolu, kademe ilerler", lilith.path == (int)BondPath.Dostluk && lilith.tier == (int)BondTier.Yakinlik);
        Check("K37 romantizm sahnesi oynamadi, tek iliski suruyor", !c.Played.Contains("altin:romantizm-kal") && all.romance == NpcIds.Elyra,
            string.Join(",", c.Played));

        // "Kal" sahnesi sirada beklerken obur adayla romantizm kurulduysa: "Kal" gizli, basari cevabi gosterilmez.
        var b = FreshIliski();
        NpcBondState l2 = b.Get(NpcIds.Lilith);
        NpcBondState e2 = b.Get(NpcIds.Elyra);
        l2.unlocked = true;
        l2.tier = (int)BondTier.Yakinlik;
        l2.bond = 60;
        l2.seen.Add("altin:tanidik");
        e2.tier = (int)BondTier.Guven;
        IliskiRules.ChooseRomance(b, e2);
        IliskiRules.Queue(l2, "altin:romantizm-kal");
        NpcConversation k = NpcConversation.Begin(lilithBook, b, NpcIds.Lilith, 5, 1, false);
        Eq("K37 Kal sahnesi", "altin:romantizm-kal", k.SceneId);
        ToChoice(k);
        Check("K37 'Kal' gizli, 'Elini birak' acik", k.Current.choices.Count == 1 && k.Current.choices[0].effects.Contains("dostluk"));
        List<string> shown = PlayThrough(k, 0);
        Check("K37 basari cevabi gosterilmedi", shown.Contains("Bıraktım.") && !shown.Contains("..."), string.Join(" / ", shown));
        Check("K37 Lilith dostluk, romantizm Elyra'da", l2.path == (int)BondPath.Dostluk && b.romance == NpcIds.Elyra);

        // Bitmis romantizm: ayni NPC'nin romantik secenegi de gorunmez.
        var d = FreshIliski();
        NpcBondState l3 = d.Get(NpcIds.Lilith);
        l3.unlocked = true;
        l3.tier = (int)BondTier.Yakinlik;
        l3.bond = 60;
        l3.seen.Add("altin:tanidik");
        IliskiRules.ChooseRomance(d, l3);
        IliskiRules.EndRomance(d, l3);
        IliskiRules.Queue(l3, "altin:romantizm-kal");
        NpcConversation k2 = NpcConversation.Begin(lilithBook, d, NpcIds.Lilith, 5, 1, false);
        ToChoice(k2);
        Check("K37 bitmis romantizm: 'Kal' gizli", k2.Current.choices.All(ch => !ch.Romantic) && k2.Current.choices.Count == 1);

        // Romantizm secilebilirken secenekler aynen durur (gizleme yalniz kurala bagli).
        var f = FreshIliski();
        LilithAtYakinlikGate(f);
        NpcConversation open = NpcConversation.Begin(lilithBook, f, NpcIds.Lilith, 5, 1, false);
        ToChoice(open);
        Check("K37 secilebilirken romantik secenek acik", open.Current.choices.Count == 2 && open.Current.choices.Any(ch => ch.Romantic));

        // Butun secenekleri romantik olan grup secilemiyorsa adim atlanir, sahne tikanmaz.
        DialogueBook only = DialogueBook.Parse(NpcIds.Lilith, "[gumus tek]\nSatir.\n? Kal => romantizm\n= Basari.\n");
        var h = FreshIliski();
        NpcBondState l4 = h.Get(NpcIds.Lilith);
        l4.tier = (int)BondTier.Tanidik; // Guven alti: romantizm secilemez
        l4.seen.Add("altin:tanidik");
        IliskiRules.Queue(l4, "gumus:tek");
        NpcConversation t = NpcConversation.Begin(only, h, NpcIds.Lilith, 1, 1, false);
        List<string> ts = PlayThrough(t);
        Check("K37 secenegi kalmayan grup atlanir", t.Done && ts.SequenceEqual(new[] { "Satir." }) && h.romance == "", string.Join(" / ", ts));
    }

    // ───────────────────────── K39 ─────────────────────────
    private static void MimariIliskiOzanBarisma()
    {
        foreach (string reason in new[] { "hep-one-atiyorsun", "yalan", "yirmi-yil-alay", "lilith-sirri" })
            Check("K39 koruma barismasi korunur: " + reason, CompanionRules.GuardForgives(reason));
        Check("K39 Ozan: sarkimi-dinlemedin koruma aniyla biter", CompanionRules.GuardForgives("sarkimi-dinlemedin"));
        foreach (string reason in new[] { "sus", "demonking-oldu", "sozunu-kestin", "heroine-oldu", "demiri-dinlemiyorsun", "", null })
            Check("K39 koruma bitirmez: " + (reason ?? "null"), !CompanionRules.GuardForgives(reason));

        // Uctan uca: uc gun dinlenmeyen Ozan kirilir; gumusu korunmayi ister; koruma ani sozlesmesi barisma altinini acar.
        DialogueBook ozanBook = IliskiBook(NpcIds.Ozan);
        var all = FreshIliski();
        NpcBondState ozan = all.Get(NpcIds.Ozan);
        ozan.unlocked = true;
        ozan.tier = (int)BondTier.Tanidik;
        ozan.bond = 12;
        ozan.seen.Add("altin:tanidik");
        bool grudged = false;
        for (int day = 5; day <= 7; day++) grudged = IliskiDirector.OnRunStart(all, day);
        Check("K39 ucuncu gunde kirginlik", grudged && ozan.grudge == "sarkimi-dinlemedin");
        NpcConversation c = NpcConversation.Begin(ozanBook, all, NpcIds.Ozan, 7, 1, false);
        Eq("K39 kirginlik gumusu", "gumus:kirgin:sarkimi-dinlemedin", c.SceneId);
        Check("K39 gumus korunmayi istiyor", PlayThrough(c).Any(l => l.Contains("beni koru")));
        // CompanionField.OnGuardMoment'in kosulu:
        bool breakup = false;
        bool forgiven = ozan.Grudging && CompanionRules.GuardForgives(ozan.grudge) && IliskiRules.Forgive(all, ozan, 8, out breakup);
        Check("K39 koruma ani barisir", forgiven && !breakup && !ozan.Grudging);
        Check("K39 barisma altini sirada ve verisi var", IliskiRules.NextPending(ozan) == IliskiRules.ReconcileGold && ozanBook.Scene(IliskiRules.ReconcileGold) != null);
        Check("K39 barisma anisi", IliskiRules.HasMemory(ozan, MemoryKinds.Barisma));
    }

    // ───────────────────────── K40 ─────────────────────────
    private static void MimariIliskiOrtakOldurme()
    {
        // Eski sira: olum olayi oldurucu oyuncu darbesinin olayindan ONCE gelir (Elyra yaraladi, ilk oyuncu darbesi oldurdu).
        var old = new KillTogetherLedger<string>();
        old.NoteCompanionHit("d", 10f);
        old.NoteKilled("d", 11f);
        Eq("K40 olum karar bekler", 1, old.PendingCount);
        old.NotePlayerHit("d", 11f); // oldurucu darbenin olayi
        Check("K40 eski sira: ortak oldurme sayilir", old.TryResolve("d", out bool t1, out bool s1) && t1);
        Check("K40 eski sira: 'bu benimdi' (Elyra 1 sn once vurmustu)", s1);
        Check("K40 cozum bir kez", old.PendingCount == 0 && !old.TryResolve("d", out _, out _));

        // Yeni sira: darbe olayi olum olayindan once gelir; kare sonunda cozulur.
        var neu = new KillTogetherLedger<string>();
        neu.NoteCompanionHit("d", 10f);
        neu.NotePlayerHit("d", 11f);
        Check("K40 yeni sira: olumden once cozum istenirse kayit silinmez", !neu.TryResolve("d", out _, out _));
        neu.NoteKilled("d", 11f);
        Check("K40 yeni sira: ayni sonuc", neu.TryResolve("d", out bool t2, out bool s2) && t2 && s2);

        // Pencereler ve tek tarafli olumler.
        var w = new KillTogetherLedger<string>();
        w.NoteCompanionHit("uzak", 1f);
        w.NotePlayerHit("uzak", 5f);
        w.NoteKilled("uzak", 5f);
        Check("K40 3 sn'den eski yoldas vurusu sayilmaz", w.TryResolve("uzak", out bool t3, out bool s3) && !t3 && !s3);
        w.NoteCompanionHit("sinir", 2f);
        w.NotePlayerHit("sinir", 5f);
        w.NoteKilled("sinir", 5f);
        Check("K40 pencere siniri (3 sn) sayilir, 'bu benimdi' degil", w.TryResolve("sinir", out bool t4, out bool s4) && t4 && !s4);
        w.NotePlayerHit("yalniz", 5f);
        w.NoteKilled("yalniz", 5f);
        Check("K40 yalniz oyuncu: ortak degil", w.TryResolve("yalniz", out bool t5, out _) && !t5);
        w.NotePlayerHit("yoldas-bitirdi", 4f);
        w.NoteCompanionHit("yoldas-bitirdi", 5f);
        w.NoteKilled("yoldas-bitirdi", 5f);
        Check("K40 son darbe yoldasin: ortak, 'bu benimdi' degil", w.TryResolve("yoldas-bitirdi", out bool t6, out bool s6) && t6 && !s6);

        // Kare sonu: darbe olayi gelmeyen olumler toplanip cozulur; ilk olum ani gecerlidir.
        var fl = new KillTogetherLedger<string>();
        fl.NoteCompanionHit("a", 1f);
        fl.NotePlayerHit("a", 1.5f);
        fl.NoteKilled("a", 2f);
        fl.NoteKilled("a", 9f);
        fl.NoteKilled("b", 2f);
        var pendingList = new List<string>();
        fl.CollectPending(pendingList);
        Check("K40 bekleyenler toplanir", pendingList.Count == 2 && pendingList.Contains("a") && pendingList.Contains("b"));
        Check("K40 ilk olum ani gecerli", fl.TryResolve("a", out bool t7, out _) && t7);
        Check("K40 temassiz olum: ortak degil", fl.TryResolve("b", out bool t8, out _) && !t8 && fl.PendingCount == 0);
    }

    // ───────────────────────── K41 ─────────────────────────
    private static void MimariIliskiKapiAnisi()
    {
        // Agir an (gorev secimi, bir kez verilir) sonradan gelen 24+ gecici aniyla budanmaz: Yakinlik kapisi acik kalir.
        var all = FreshIliski();
        NpcBondState elyra = all.Get(NpcIds.Elyra);
        elyra.tier = (int)BondTier.Guven;
        elyra.questStep = 2;
        IliskiRules.Remember(elyra, MemoryKinds.Tanisma, 0);
        IliskiRules.Remember(elyra, MemoryKinds.AgirAn, 1);
        for (int i = 0; i < 40; i++) IliskiRules.Remember(elyra, MemoryKinds.Dustu, 2 + i);
        Check("K41 agir an budanmadi", IliskiRules.HasMemory(elyra, MemoryKinds.AgirAn));
        Check("K41 tanisma anisi budanmadi", IliskiRules.HasMemory(elyra, MemoryKinds.Tanisma));
        Eq("K41 kapi disi anilar yine son 24'e budanir", 24, IliskiRules.CountMemories(elyra, MemoryKinds.Dustu));
        elyra.bond = 60;
        Check("K41 Yakinlik kapisi acik", IliskiRules.GateMet(elyra, out string gate) && gate == MemoryKinds.AgirAn && IliskiRules.TierReady(elyra));
        Check("K41 kademe sahnesi: kapi anisi kalici olur", IliskiRules.CompleteTierScene(elyra, 50)
            && elyra.memories.Any(m => m.kind == MemoryKinds.AgirAn && m.permanent));

        // Her kapi turunden yalniz en yenisi korunur; ayni turun eskileri budanir.
        var b = FreshIliski();
        NpcBondState lilith = b.Get(NpcIds.Lilith);
        IliskiRules.Remember(lilith, MemoryKinds.Kurtardi, 0, enemy: "ilk");
        for (int i = 0; i < 40; i++) IliskiRules.Remember(lilith, MemoryKinds.Koruma, 1 + i);
        Check("K41 tek 'kurtardi' anisi korunur", IliskiRules.HasMemory(lilith, MemoryKinds.Kurtardi));
        Eq("K41 koruma anilari: son 24", 24, IliskiRules.CountMemories(lilith, MemoryKinds.Koruma));
        Eq("K41 en eski koruma atilir", 17, lilith.memories.Where(m => m.kind == MemoryKinds.Koruma).Min(m => m.day));
        Eq("K41 toplam: 24 gecici + korunan kapi anisi", 25, lilith.memories.Count);

        // Senin icin dustu (kademe basina bir bag) ve gorev anilari da korunur.
        var c = FreshIliski();
        NpcBondState ozan = c.Get(NpcIds.Ozan);
        IliskiRules.Remember(ozan, MemoryKinds.SeninIcinDustu, 0, context: "guven");
        IliskiRules.Remember(ozan, MemoryKinds.Gorev1, 0);
        IliskiRules.Remember(ozan, MemoryKinds.Gorev2, 0);
        for (int i = 0; i < 30; i++) IliskiRules.Remember(ozan, MemoryKinds.Borc, 1 + i);
        Check("K41 senin-icin-dustu, gorev1, gorev2 korunur", IliskiRules.HasMemory(ozan, MemoryKinds.SeninIcinDustu)
            && IliskiRules.HasMemory(ozan, MemoryKinds.Gorev1) && IliskiRules.HasMemory(ozan, MemoryKinds.Gorev2));
        Eq("K41 korunanlar disinda son 24", 24, IliskiRules.CountMemories(ozan, MemoryKinds.Borc));

        // Kalici anilar ve eski davranis: kapi turu olmayan 40 ani -> 24.
        var d = FreshIliski();
        NpcBondState s = d.Get(NpcIds.Silahtar);
        IliskiRules.Remember(s, MemoryKinds.Kademe, 0, permanent: true);
        for (int i = 0; i < 40; i++) IliskiRules.Remember(s, MemoryKinds.Borc, i);
        Eq("K41 kapi anisi yokken: 24 gecici + 1 kalici", 25, s.memories.Count);
    }
}
