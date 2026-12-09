using System;
using System.Collections.Generic;
using System.Linq;

// Onaylanmis tasarim kararlari, iliski hatti (kaynak-kod-inceleme-acik-kararlar-2026-12-08): K42 romantik ayrilik sayaci
// ve eski kayit gocu, K43 Ozan'in son boss odasinda bulunmasi, K43.2 ilk gecerli gorev sonunun kaliciligi (dizeler once /
// sonra, eski kayit), K40 ortak oldurme deneyiminin tek kez verilmesi.
public static partial class Program
{
    /// <summary>Elyra: Guven'de, romantizm secilebilir.</summary>
    private static NpcBondState KararElyra(IliskiSaveState all)
    {
        NpcBondState e = all.Get(NpcIds.Elyra);
        e.unlocked = true;
        e.tier = (int)BondTier.Guven;
        e.bond = 40;
        return e;
    }

    /// <summary>Kirginlik baslatir ve hemen baristirir; ayrilik olduysa true.</summary>
    private static bool KararGrudgeCycle(IliskiSaveState all, NpcBondState s, string reason, int day)
    {
        if (!IliskiRules.StartGrudge(s, reason, day)) throw new InvalidOperationException("kirginlik baslamadi: " + reason);
        IliskiRules.Forgive(all, s, day, out bool breakup);
        return breakup;
    }

    /// <summary>
    /// Eski kayit (schema 1) kurar: romantizm ve kirginliklar eski kuraldaki gibi yazilir, yeni sayac alani yoktur (0).
    /// yakinlikDay: Yakinlik kademe sahnesinin gunu (-1 = kademe anisi yok). Ensure cagirmaz.
    /// </summary>
    private static NpcBondState KararOldRomance(IliskiSaveState all, string id, int yakinlikDay, int[] grudgeDays, bool lastActive)
    {
        NpcBondState s = all.Get(id);
        s.unlocked = true;
        s.tier = (int)BondTier.Yakinlik;
        s.bond = 70;
        s.path = (int)BondPath.Romantizm;
        all.romance = id;
        if (yakinlikDay >= 0) IliskiRules.Remember(s, MemoryKinds.Kademe, yakinlikDay, context: IliskiRules.TierKey(BondTier.Yakinlik), permanent: true);
        for (int i = 0; i < grudgeDays.Length; i++)
        {
            IliskiRules.Remember(s, MemoryKinds.Kirginlik, grudgeDays[i], context: "hep-one-atiyorsun", permanent: true);
            s.grudgeCount++;
            bool active = lastActive && i == grudgeDays.Length - 1;
            if (active) { s.grudge = "hep-one-atiyorsun"; s.grudgeDay = grudgeDays[i]; }
            else IliskiRules.Remember(s, MemoryKinds.Barisma, grudgeDays[i], context: "hep-one-atiyorsun", permanent: true);
        }
        s.romanceGrudgeCount = 0;
        all.schema = 1;
        return s;
    }

    // ───────────────────────── K42 ─────────────────────────
    private static void KararIliskiAyrilikSayaci()
    {
        // Karar senaryosu: romantizm oncesi iki kirginlik + romantizm + bir kirginlik -> ayrilik YOK.
        var all = FreshIliski();
        NpcBondState elyra = KararElyra(all);
        Check("K42 romantizm oncesi 1. kirginlik ayirmaz", !KararGrudgeCycle(all, elyra, "hep-one-atiyorsun", 3));
        Check("K42 romantizm oncesi 2. kirginlik ayirmaz", !KararGrudgeCycle(all, elyra, "yirmi-yil-alay", 5));
        Eq("K42 romantizm oncesi: omur boyu sayac 2", 2, elyra.grudgeCount);
        Eq("K42 romantizm oncesi: romantik sayac 0", 0, elyra.romanceGrudgeCount);
        Check("K42 romantizm kurulur", IliskiRules.ChooseRomance(all, elyra) && all.romance == NpcIds.Elyra);
        Eq("K42 romantizm kurulunca sayac 0 kalir", 0, elyra.romanceGrudgeCount);
        bool b1 = KararGrudgeCycle(all, elyra, "hep-one-atiyorsun", 8);
        Check("K42 romantizmde ilk kirginlik (omur boyu ucuncu): ayrilik YOK", !b1 && elyra.path == (int)BondPath.Romantizm && all.romance == NpcIds.Elyra);
        Check("K42 ayrilik yerine barisma altini", elyra.pending.Contains(IliskiRules.ReconcileGold) && !elyra.pending.Contains("altin:ayrilik"),
            string.Join(",", elyra.pending));
        Eq("K42 romantik sayac 1", 1, elyra.romanceGrudgeCount);
        Eq("K42 omur boyu sayac 3", 3, elyra.grudgeCount);
        Eq("K42 kirginliklar ani olarak korunur (3)", 3, IliskiRules.CountMemories(elyra, MemoryKinds.Kirginlik));
        Check("K42 kirginlik anilari kalici", elyra.memories.Where(m => m.kind == MemoryKinds.Kirginlik).All(m => m.permanent));

        // Kalici ayrilik kurali korunur: romantizm sirasinda ikinci kirginlik -> ayrilik.
        Check("K42 romantizmde ikinci kirginlik baslar", IliskiRules.StartGrudge(elyra, "yirmi-yil-alay", 9));
        Eq("K42 romantik sayac 2", 2, elyra.romanceGrudgeCount);
        Check("K42 kirginken romantizm surer (ayrilik barismada)", elyra.path == (int)BondPath.Romantizm && all.romance == NpcIds.Elyra);
        Check("K42 ikinci barisma: ayrilik", IliskiRules.Forgive(all, elyra, 10, out bool b2) && b2);
        Check("K42 ayrilik kalici: dostluk, bayrak, altin sahne", elyra.path == (int)BondPath.Dostluk && all.romance == ""
            && all.HasFlag(IliskiRules.RomanceEndedFlag + NpcIds.Elyra) && elyra.pending.Contains("altin:ayrilik"));
        Check("K42 biten romantizm geri gelmez", !IliskiRules.CanChooseRomance(all, elyra) && !IliskiRules.ChooseRomance(all, elyra));
        Check("K42 ayriliktan sonra kirginlik ayrilik uretmez", !KararGrudgeCycle(all, elyra, "hep-one-atiyorsun", 12));
        Eq("K42 ayriliktan sonra romantik sayac artmaz", 2, elyra.romanceGrudgeCount);
        Eq("K42 anilar yine korunur (5)", 5, IliskiRules.CountMemories(elyra, MemoryKinds.Kirginlik));

        // Romantizm, onceki kirginlik surerken kurulursa o kirginlik romantizm oncesine aittir.
        var a = FreshIliski();
        NpcBondState lilith = a.Get(NpcIds.Lilith);
        lilith.unlocked = true;
        lilith.tier = (int)BondTier.Guven;
        IliskiRules.StartGrudge(lilith, "yalan", 2);
        Check("K42 kirginken romantizm kurulabilir (kural degismedi)", IliskiRules.ChooseRomance(a, lilith));
        Check("K42 onceden baslayan kirginligin barismasi sayilmaz", IliskiRules.Forgive(a, lilith, 3, out bool c0) && !c0 && lilith.romanceGrudgeCount == 0);
        Check("K42 sonra romantizmde 1. kirginlik ayirmaz", !KararGrudgeCycle(a, lilith, "sus", 4) && lilith.path == (int)BondPath.Romantizm);
        Check("K42 sonra romantizmde 2. kirginlik ayirir", KararGrudgeCycle(a, lilith, "yalan", 5) && lilith.path == (int)BondPath.Dostluk);

        // Gercek kaynaklar: secenek etkisi ("kirgin:") ve tekrarlayan dusus ayni sayaci besler.
        var d = FreshIliski();
        NpcBondState e2 = KararElyra(d);
        IliskiRules.ChooseRomance(d, e2);
        DialogueEffects.Apply(d, e2, new List<string> { "kirgin:yalan" }, 6);
        Eq("K42 secenek etkisi romantik sayaci artirir", 1, e2.romanceGrudgeCount);
        // CompanionField.OnGuardMoment'in kosulu:
        bool guardBreak = false;
        bool forgiven = e2.Grudging && CompanionRules.GuardForgives(e2.grudge) && IliskiRules.Forgive(d, e2, 7, out guardBreak);
        Check("K42 koruma ani: ilk romantik kirginlik barisir", forgiven && !guardBreak);
        CompanionRules.Fall(e2, 8); CompanionRules.Fall(e2, 9);
        Check("K42 ucuncu dusus: romantizmde ikinci kirginlik", CompanionRules.Fall(e2, 10) && e2.romanceGrudgeCount == 2);
        Check("K42 koruma ani: ikinci barisma ayrilik", CompanionRules.GuardForgives(e2.grudge) && IliskiRules.Forgive(d, e2, 11, out guardBreak) && guardBreak);

        // Romantizm yolu olmayan NPC: kac kirginlik olursa olsun ayrilik yok, romantik sayac 0.
        var o = FreshIliski();
        NpcBondState ozan = o.Get(NpcIds.Ozan);
        ozan.tier = (int)BondTier.Guven;
        bool any = false;
        for (int i = 0; i < 4; i++) any |= KararGrudgeCycle(o, ozan, "sarkimi-dinlemedin", 3 + i);
        Check("K42 dostlukta ayrilik yok", !any && ozan.grudgeCount == 4 && ozan.romanceGrudgeCount == 0);

        // Guncel surumlu kayitta Ensure sayaci anilardan yeniden turetmez: Yakinlik sahnesinden sonra ama romantizmden
        // ONCE yasanan kirginlik (romantizm sahnesi sonraya kaldiysa) sayaca girmez.
        var g = FreshIliski();
        NpcBondState e3 = KararElyra(g);
        e3.tier = (int)BondTier.Yakinlik;
        IliskiRules.Remember(e3, MemoryKinds.Kademe, 10, context: IliskiRules.TierKey(BondTier.Yakinlik), permanent: true);
        KararGrudgeCycle(g, e3, "hep-one-atiyorsun", 11);
        IliskiRules.ChooseRomance(g, e3);
        g.Ensure(); g.Ensure();
        Eq("K42 guncel kayit: Ensure sayaci degistirmez", 0, e3.romanceGrudgeCount);
        Eq("K42 guncel kayit surumu", IliskiSaveState.CurrentSchema, g.schema);
        Check("K42 guncel kayit: romantizmde ilk kirginlik ayirmaz", !KararGrudgeCycle(g, e3, "yirmi-yil-alay", 12));
    }

    private static void KararIliskiAyrilikGocu()
    {
        Eq("K42 goc: yeni kayit guncel surumle kurulur", IliskiSaveState.CurrentSchema, new IliskiSaveState().schema);
        Eq("K42 goc: yeni SaveData guncel surum", IliskiSaveState.CurrentSchema, new SaveData().iliski.schema);

        // a) Yalniz romantizm oncesi kirginliklar: sayac 0; eski kuralin ayiracagi ilk romantik barisma artik ayirmaz.
        var a = FreshIliski();
        NpcBondState ea = KararOldRomance(a, NpcIds.Elyra, 10, new[] { 3, 6 }, false);
        a.Ensure();
        Eq("K42 goc a: romantizm oncesi kirginliklar sayilmaz", 0, ea.romanceGrudgeCount);
        Eq("K42 goc a: surum ilerledi", IliskiSaveState.CurrentSchema, a.schema);
        Check("K42 goc a: romantizm suruyor, anilar duruyor", ea.path == (int)BondPath.Romantizm && a.romance == NpcIds.Elyra
            && ea.grudgeCount == 2 && IliskiRules.CountMemories(ea, MemoryKinds.Kirginlik) == 2);
        Check("K42 goc a: romantizmde ilk kirginlik ayirmaz", !KararGrudgeCycle(a, ea, "yirmi-yil-alay", 14) && ea.path == (int)BondPath.Romantizm);
        Check("K42 goc a: romantizmde ikinci kirginlik ayirir", KararGrudgeCycle(a, ea, "hep-one-atiyorsun", 16));

        // b) Romantizm sirasinda bir kirginlik (kanitli: Yakinlik gununden sonra) barismis: sayac 1, sonraki ayirir.
        var b = FreshIliski();
        NpcBondState eb = KararOldRomance(b, NpcIds.Elyra, 10, new[] { 12 }, false);
        b.Ensure();
        Eq("K42 goc b: kanitli romantik kirginlik 1", 1, eb.romanceGrudgeCount);
        Check("K42 goc b: sonraki kirginlik ayirir (kural korunur)", KararGrudgeCycle(b, eb, "yirmi-yil-alay", 15));

        // c) Biri barismis, biri suren iki romantik kirginlik: sayac 2, suren kirginligin barismasi ayrilik.
        var c = FreshIliski();
        NpcBondState ec = KararOldRomance(c, NpcIds.Lilith, 10, new[] { 12, 14 }, true);
        c.Ensure();
        Eq("K42 goc c: kanitli romantik kirginlik 2", 2, ec.romanceGrudgeCount);
        Check("K42 goc c: suren kirginlik korunur", ec.Grudging && ec.path == (int)BondPath.Romantizm);
        Check("K42 goc c: barisma ayrilik (eski kuralla ayni sonuc)", IliskiRules.Forgive(c, ec, 15, out bool bc) && bc);

        // d) Yakinlik sahnesiyle AYNI gunun kirginligi: sahneden once de olmus olabilir, kanit sayilmaz (guvenli taraf).
        var d = FreshIliski();
        NpcBondState ed = KararOldRomance(d, NpcIds.Elyra, 10, new[] { 4, 10 }, false);
        d.Ensure();
        Eq("K42 goc d: ayni gunun kirginligi sayilmaz", 0, ed.romanceGrudgeCount);

        // e) Kademe anisi yok: romantizmin baslangici bilinmiyor, gecmis uydurulmaz.
        var e = FreshIliski();
        NpcBondState ee = KararOldRomance(e, NpcIds.Elyra, -1, new[] { 12, 14 }, false);
        e.Ensure();
        Eq("K42 goc e: baslangic bilinmiyorsa 0", 0, ee.romanceGrudgeCount);

        // f) Bitmis romantizm geri acilmaz; yol, bayrak ve sayac oldugu gibi kalir.
        var f = FreshIliski();
        NpcBondState ef = KararOldRomance(f, NpcIds.Lilith, 10, new[] { 12, 14 }, false);
        IliskiRules.EndRomance(f, ef);
        f.schema = 1;
        f.Ensure();
        Check("K42 goc f: bitmis romantizm bitmis kalir", ef.path == (int)BondPath.Dostluk && f.romance == ""
            && f.HasFlag(IliskiRules.RomanceEndedFlag + NpcIds.Lilith) && !IliskiRules.CanChooseRomance(f, ef));
        Eq("K42 goc f: bitmis romantizmde sayac turetilmez", 0, ef.romanceGrudgeCount);
        Check("K42 goc f: obur aday secilebilir kalir", IliskiRules.CanChooseRomance(f, KararElyra(f)));

        // g) Anilar omur boyu sayactan fazlaysa (tutarsiz kayit) sayac omur boyu sayaci asmaz.
        var g = FreshIliski();
        NpcBondState eg = KararOldRomance(g, NpcIds.Elyra, 10, new[] { 12, 13, 14 }, false);
        eg.grudgeCount = 1;
        g.Ensure();
        Eq("K42 goc g: omur boyu sayaci asmaz", 1, eg.romanceGrudgeCount);

        // h) Goc bir kez: ikinci Ensure degistirmez; sonraki kirginliklar canli sayilir.
        var h = FreshIliski();
        NpcBondState eh = KararOldRomance(h, NpcIds.Elyra, 10, new[] { 12 }, false);
        h.Ensure();
        IliskiRules.Remember(eh, MemoryKinds.Kirginlik, 20, permanent: true); // sayaca girmeyen yabanci ani: yeniden turetilmemeli
        h.Ensure(); h.Ensure();
        Eq("K42 goc h: Ensure idempotent", 1, eh.romanceGrudgeCount);

        // i) Romantizmi olmayan NPC'ler ve eski kimlik gocu.
        var i = FreshIliski();
        NpcBondState oz = i.Get(NpcIds.Ozan);
        IliskiRules.Remember(oz, MemoryKinds.Kademe, 5, context: IliskiRules.TierKey(BondTier.Yakinlik), permanent: true);
        IliskiRules.Remember(oz, MemoryKinds.Kirginlik, 9, permanent: true);
        oz.grudgeCount = 1;
        i.schema = 1;
        i.Ensure();
        Eq("K42 goc i: romantizm yolu olmayan NPC 0", 0, oz.romanceGrudgeCount);
        var renamed = new IliskiSaveState
        {
            schema = 1,
            romance = "nare",
            npcs = new List<NpcBondState>
            {
                new NpcBondState
                {
                    id = "nare", tier = 3, bond = 70, path = (int)BondPath.Romantizm, grudgeCount = 2,
                    memories = new List<NpcMemory>
                    {
                        new NpcMemory { kind = MemoryKinds.Kirginlik, day = 4, permanent = true },
                        new NpcMemory { kind = MemoryKinds.Kademe, day = 10, context = "yakinlik", permanent = true },
                        new NpcMemory { kind = MemoryKinds.Kirginlik, day = 13, permanent = true },
                    },
                },
            },
        };
        renamed.Ensure();
        Check("K42 goc i: eski kimlikli kayit (nare) ayni kuralla", renamed.romance == NpcIds.Elyra && renamed.Get(NpcIds.Elyra).romanceGrudgeCount == 1);

        // Saf sayim: durumu degistirmez.
        var p = FreshIliski();
        NpcBondState ep = KararOldRomance(p, NpcIds.Elyra, 10, new[] { 3, 12, 14 }, false);
        int before = ep.memories.Count;
        Eq("K42 kanit sayimi", 2, IliskiRules.ProvenRomanceGrudges(ep));
        Check("K42 kanit sayimi durumu degistirmez", ep.memories.Count == before && ep.romanceGrudgeCount == 0 && p.schema == 1);
        Eq("K42 kanit sayimi: null guvenli", 0, IliskiRules.ProvenRomanceGrudges(null));
    }

    // ───────────────────────── K43 ─────────────────────────

    /// <summary>CompanionField.BeginRoom'un sayac kismi: oda baslar, kapida secilen cagri harcanir, dogan yoldas odaya yazilir.</summary>
    private static string KararEnterRoom(CompanionRunState run, string call)
    {
        run.pendingCall = call ?? "";
        run.BeginRoom();
        string id = run.ConsumeCall();
        if (!string.IsNullOrEmpty(id)) run.roomCompanion = id;
        return id;
    }

    /// <summary>CompanionField.EndRoom'un sayac kismi: yoldas odadan ayrilir.</summary>
    private static void KararLeaveRoom(CompanionRunState run) { run.activeCompanion = ""; }

    private static IliskiSaveState KararVerses(int count)
    {
        var all = FreshIliski();
        all.Get(NpcIds.Ozan).unlocked = true;
        for (int i = 0; i < count; i++) IliskiRules.RecoverVerse(all, "Boss_" + i);
        return all;
    }

    private static void KararIliskiOzanSonBoss()
    {
        string ending = IliskiRules.EndingKey("Demon", "SpareOther");

        // Ozan kosunun baska bir odasinda cagrildi, son boss odasinda yok: gorev sonu sayilmaz.
        var run = new CompanionRunState { callsAllowed = 1 };
        KararEnterRoom(run, "");
        Eq("K43 Ozan ikinci odaya cagrildi", NpcIds.Ozan, KararEnterRoom(run, NpcIds.Ozan));
        Check("K43 cagrildigi odada: odada", run.roomCompanion == NpcIds.Ozan && run.activeCompanion == NpcIds.Ozan);
        KararLeaveRoom(run);
        KararEnterRoom(run, "");
        KararEnterRoom(run, ""); // son boss odasi: cagri hakki bitti, yoldas yok
        KararLeaveRoom(run);
        Check("K43 baska odada cagrilan Ozan son boss odasinda sayilmaz", !CompanionRules.InFinalBossRoom(run, NpcIds.Ozan, true));
        var all = KararVerses(IliskiRules.VerseCount);
        NpcBondState ozan = all.Get(NpcIds.Ozan);
        IliskiDirector.OnStoryEvent(all, HikayeOlaylari.SonGoruldu, ending, 9, CompanionRules.InFinalBossRoom(run, NpcIds.Ozan, true));
        Check("K43 son boss odasinda yoksa gorev sonu yok", !all.ozanReachedFinal && all.finalVerse == "" && ozan.questStep == 1 && !ozan.finaleReady,
            "adim " + ozan.questStep + ", dize '" + all.finalVerse + "'");
        Check("K43 son yine gorulmus sayilir", all.endingsSeen.SequenceEqual(new[] { ending }));

        // Ozan son boss odasina cagrildi ve kosu gecerli sonla bitti: sayilir. Bir odalik cagri yeter (butun kosu degil).
        var run2 = new CompanionRunState { callsAllowed = 1 };
        KararEnterRoom(run2, "");
        KararEnterRoom(run2, "");
        Eq("K43 Ozan son boss odasina cagrildi", NpcIds.Ozan, KararEnterRoom(run2, NpcIds.Ozan));
        Check("K43 tek cagri hakki harcandi", !run2.CanCall && run2.callsUsed == 1);
        KararLeaveRoom(run2); // oda temizlendi, yoldas ayrildi; son paneli sonra kapanir
        Check("K43 oda bitince de 'son boss odasindaydi' bilgisi durur", CompanionRules.InFinalBossRoom(run2, NpcIds.Ozan, true) && run2.activeCompanion == "");
        IliskiDirector.OnStoryEvent(all, HikayeOlaylari.SonGoruldu, ending, 10, CompanionRules.InFinalBossRoom(run2, NpcIds.Ozan, true));
        Check("K43 son boss odasinda ve gecerli son: gorev sonu sayilir", all.ozanReachedFinal && all.finalVerse == ending && ozan.questStep == 3 && ozan.finaleReady);

        // Sinir durumlari.
        Check("K43 kosuyu bitiren oda boss odasi degilse sayilmaz", !CompanionRules.InFinalBossRoom(run2, NpcIds.Ozan, false));
        Check("K43 son boss odasindaki baska yoldas Ozan sayilmaz", !CompanionRules.InFinalBossRoom(run2, NpcIds.Elyra, true)
            && CompanionRules.InFinalBossRoom(new CompanionRunState { roomCompanion = NpcIds.Elyra }, NpcIds.Elyra, true)
            && !CompanionRules.InFinalBossRoom(new CompanionRunState { roomCompanion = NpcIds.Elyra }, NpcIds.Ozan, true));
        Check("K43 bos/null guvenli", !CompanionRules.InFinalBossRoom(null, NpcIds.Ozan, true) && !CompanionRules.InFinalBossRoom(new CompanionRunState(), "", true)
            && !CompanionRules.InFinalBossRoom(new CompanionRunState(), null, true));
        run2.companionDownThisRoom = true;
        Check("K43 Ozan'in o odada dusmesi sarti bozmaz (sag kalma sarti yok)", CompanionRules.InFinalBossRoom(run2, NpcIds.Ozan, true));
        var run3 = new CompanionRunState { callsAllowed = 1 };
        KararEnterRoom(run3, NpcIds.Elyra);
        KararLeaveRoom(run3);
        Eq("K43 hak bittiyse son boss odasina cagri baslamaz", "", KararEnterRoom(run3, NpcIds.Ozan));
        Check("K43 baslamayan cagri odada saymaz", !CompanionRules.InFinalBossRoom(run3, NpcIds.Ozan, true) && run3.roomCompanion == "");
        var run4 = new CompanionRunState { callsAllowed = 2 };
        KararEnterRoom(run4, NpcIds.Ozan);
        KararLeaveRoom(run4);
        KararEnterRoom(run4, NpcIds.Lilith);
        Check("K43 sonraki oda baslayinca onceki odanin yoldasi silinir", run4.roomCompanion == NpcIds.Lilith && !CompanionRules.InFinalBossRoom(run4, NpcIds.Ozan, true));

        // Olay yolundan gelen "son goruldu" kosu sonunun olgusunu tasimaz: son kaydedilir, gorev ilerlemez.
        var ev = KararVerses(IliskiRules.VerseCount);
        IliskiDirector.OnStoryEvent(ev, HikayeOlaylari.SonGoruldu, ending, 4);
        Check("K43 olay yolu: son kaydi var, gorev sonu yok", ev.endingsSeen.Count == 1 && !ev.ozanReachedFinal && ev.finalVerse == "" && !ev.Get(NpcIds.Ozan).finaleReady);
        Check("K43 bilinmeyen son reddedilir, bir sey yazmaz", !IliskiRules.SeeEnding(ev, "x|y", true) && ev.endingsSeen.Count == 1 && ev.finalVerse == "" && !ev.ozanReachedFinal);
    }

    // ───────────────────────── K43.2 ─────────────────────────
    private static void KararIliskiIlkGorevSonu()
    {
        string first = IliskiRules.EndingKey("Demon", "SpareOther");
        string second = IliskiRules.EndingKey("Human", "KillOther");
        string third = IliskiRules.EndingKey("Human", "SpareOther");

        // Sira A: dizeler ONCE toplandi, sonra gorev sonu.
        var a = KararVerses(IliskiRules.VerseCount);
        NpcBondState oa = a.Get(NpcIds.Ozan);
        Check("K43.2 A: Ozan'siz son dizeyi yazmaz", !IliskiRules.SeeEnding(a, third, false) && a.finalVerse == "" && oa.questStep == 1);
        Check("K43.2 A: ilk gecerli gorev sonu yazar", IliskiRules.SeeEnding(a, first, true) && a.finalVerse == first && oa.questStep == 3);
        Check("K43.2 A: sonraki son (Ozan yine son boss'ta) degistirmez", IliskiRules.SeeEnding(a, second, true) && a.finalVerse == first);
        Check("K43.2 A: sonraki son (Ozan'siz) degistirmez", IliskiRules.SeeEnding(a, third, false) && a.finalVerse == first);
        Check("K43.2 A: ayni son tekrar gorulur, degismez", IliskiRules.SeeEnding(a, first, false) && a.finalVerse == first && oa.questStep == 3);
        Check("K43.2 A: diger sonlarin gorulme kaydi surer", a.endingsSeen.Count == 3 && a.endingsSeen.Contains(first) && a.endingsSeen.Contains(second) && a.endingsSeen.Contains(third),
            string.Join(",", a.endingsSeen));

        // Sira B: gorev sonu ONCE (dort dize), besinci dize SONRA.
        var b = KararVerses(IliskiRules.VerseCount - 1);
        NpcBondState ob = b.Get(NpcIds.Ozan);
        var q = IliskiDirector.OnStoryEvent(b, HikayeOlaylari.SonGoruldu, second, 5, true);
        Check("K43.2 B: gorev sonu anahtari hemen ve kalici yazilir", b.ozanReachedFinal && b.finalVerse == second);
        Check("K43.2 B: dizeler eksikken son dize hazir degil", ob.questStep == 2 && !ob.finaleReady && !IliskiRules.FinalVerseReady(b) && q.Count == 0);
        IliskiDirector.OnStoryEvent(b, HikayeOlaylari.SonGoruldu, first, 6, true);
        IliskiDirector.OnStoryEvent(b, HikayeOlaylari.SonGoruldu, third, 7, false);
        Check("K43.2 B: aradaki sonlar anahtari degistirmez", b.finalVerse == second && ob.questStep == 2 && !ob.finaleReady && b.endingsSeen.Count == 3);
        q = IliskiDirector.OnBossDefeated(b, "Boss_son");
        Check("K43.2 B: besinci dize gelince son dize hazir", b.versesRecovered == IliskiRules.VerseCount && ob.questStep == 3 && ob.finaleReady
            && IliskiRules.FinalVerseReady(b) && q.Contains("ozan:gumus:dize-5-son"), string.Join(",", q));
        Check("K43.2 B: anahtar ilk gorev sonunun anahtari", b.finalVerse == second);
        IliskiDirector.OnStoryEvent(b, HikayeOlaylari.SonGoruldu, first, 8, true);
        Check("K43.2 B: hazir olduktan sonra da degismez", b.finalVerse == second);

        // Iki sirada da Baglilik sahnesi ilk gorev sonunun dizesini oynatir.
        DialogueBook ozanBook = IliskiBook(NpcIds.Ozan);
        foreach (var kv in new[] { new KeyValuePair<IliskiSaveState, string>(a, "altin:son-dize-iblis-birak"), new KeyValuePair<IliskiSaveState, string>(b, "altin:son-dize-insan-oldur") })
        {
            NpcBondState o = kv.Key.Get(NpcIds.Ozan);
            o.tier = (int)BondTier.Yakinlik;
            o.bond = IliskiRules.Threshold(BondTier.Baglilik);
            o.finaleReady = true;
            o.seen.Add("altin:tanidik");
            o.pending.Clear();
            Check("K43.2 Baglilik kapisi acik: " + kv.Value, IliskiRules.QueueTierSceneIfReady(o) == "altin:baglilik");
            NpcConversation c = NpcConversation.Begin(ozanBook, kv.Key, NpcIds.Ozan, 30, 1, false);
            PlayThrough(c);
            Check("K43.2 son dize ilk gorev sonuna gore: " + kv.Value, c.Played.Contains(kv.Value) && o.tier == (int)BondTier.Baglilik, string.Join(",", c.Played));
        }

        // Besinci dize gorev sonundan once geldiyse (ayni kosuda son boss'un dizesi) dize tek basina hazir etmez.
        var s = KararVerses(IliskiRules.VerseCount - 1);
        IliskiDirector.OnBossDefeated(s, "Boss_final");
        Check("K43.2 dizeler tam, gorev sonu yok: hazir degil", s.versesRecovered == IliskiRules.VerseCount && s.finalVerse == "" && !s.Get(NpcIds.Ozan).finaleReady
            && s.Get(NpcIds.Ozan).questStep == 1);
        Check("K43.2 ayni kosuda ardindan gorev sonu: hazir", IliskiRules.SeeEnding(s, first, true) && s.finalVerse == first);

        // Eski kayit 1: gorev eski kuralla bitmis (anahtar yazili). Durum bozulmaz, sonraki sonlar degistirmez.
        var l1 = KararVerses(IliskiRules.VerseCount);
        NpcBondState o1 = l1.Get(NpcIds.Ozan);
        l1.ozanReachedFinal = true;
        l1.finalVerse = second;
        l1.endingsSeen.Add(second);
        o1.questStep = 3;
        o1.finaleReady = true;
        l1.schema = 1;
        l1.Ensure();
        Check("K43.2 eski kayit (bitmis): Ensure dokunmaz", l1.ozanReachedFinal && l1.finalVerse == second && o1.questStep == 3 && o1.finaleReady);
        Check("K43.2 eski kayit (bitmis): sonraki son degistirmez", IliskiRules.SeeEnding(l1, first, true) && l1.finalVerse == second && l1.endingsSeen.Count == 2);

        // Eski kayit 2: ozanReachedFinal eski kuralla true (kosuda cagrilmis), dizeler eksik, anahtar yok. Hak korunur:
        // eski kuraldaki gibi dizeler tamamlaninca gorulen ilk son yazar; bir kez.
        var l2 = KararVerses(3);
        NpcBondState o2 = l2.Get(NpcIds.Ozan);
        l2.ozanReachedFinal = true;
        o2.questStep = 2;
        l2.endingsSeen.Add(third);
        l2.schema = 1;
        l2.Ensure();
        Check("K43.2 eski kayit (adim 2): Ensure dokunmaz", l2.ozanReachedFinal && l2.finalVerse == "" && o2.questStep == 2 && l2.versesRecovered == 3);
        Check("K43.2 eski kayit (adim 2): dizeler eksikken Ozan'siz son yazmaz", !IliskiRules.SeeEnding(l2, second, false) && l2.finalVerse == "" && o2.questStep == 2);
        IliskiDirector.OnBossDefeated(l2, "Boss_x");
        IliskiDirector.OnBossDefeated(l2, "Boss_y");
        Check("K43.2 eski kayit (adim 2): dizeler tamamlaninca kendiliginden yazilmaz", l2.versesRecovered == IliskiRules.VerseCount && l2.finalVerse == "" && !o2.finaleReady);
        var lq = IliskiDirector.OnStoryEvent(l2, HikayeOlaylari.SonGoruldu, first, 12, false);
        Check("K43.2 eski kayit (adim 2): eski hak korunur, gorulen ilk son yazar", l2.finalVerse == first && o2.questStep == 3 && o2.finaleReady && lq.Count == 0);
        IliskiDirector.OnStoryEvent(l2, HikayeOlaylari.SonGoruldu, second, 13, true);
        Check("K43.2 eski kayit (adim 2): yazildiktan sonra kalici", l2.finalVerse == first);

        // Eski kayit 3: ozanReachedFinal true, anahtar yok; dizeler tamamlanmadan Ozan gercekten son boss odasinda: yeni kural.
        var l3 = KararVerses(4);
        l3.ozanReachedFinal = true;
        l3.Get(NpcIds.Ozan).questStep = 2;
        Check("K43.2 eski kayit + gercek gorev sonu: anahtar yazilir", !IliskiRules.SeeEnding(l3, second, true) && l3.finalVerse == second);
        IliskiRules.SeeEnding(l3, first, false);
        IliskiDirector.OnBossDefeated(l3, "Boss_z");
        Check("K43.2 eski kayit + gercek gorev sonu: dize gelince ayni anahtarla hazir", l3.finalVerse == second && l3.Get(NpcIds.Ozan).finaleReady);

        // Yeni kayitta Ozan hic son boss odasinda bulunmadiysa hicbir son yazmaz (eski hak yalniz eski bayraga baglidir).
        var n = KararVerses(IliskiRules.VerseCount);
        foreach (string k in IliskiRules.EndingKeys) IliskiRules.SeeEnding(n, k, false);
        Check("K43.2 Ozan'siz dort son: dize yazilmaz, sonlar kayitli", n.finalVerse == "" && !n.ozanReachedFinal && n.endingsSeen.Count == 4 && n.Get(NpcIds.Ozan).questStep == 1);
    }

    // ───────────────────────── K40 ─────────────────────────

    /// <summary>CompanionField.ResolveKill'in deneyim kismi (ayni sira): cozulen olum ortaksa ve oda siniri dolmadiysa XP.</summary>
    private static float KararResolveKill(KillTogetherLedger<string> ledger, CompanionRunState run, NpcBondState s, string enemy)
    {
        if (!ledger.TryResolve(enemy, out bool together, out _)) return 0f;
        if (!together || !run.TryCountKillTogether()) return 0f;
        float before = s.companionXp;
        CompanionRules.AddXp(s, CompanionRules.XpKillTogether);
        return s.companionXp - before;
    }

    private static void KararIliskiOrtakOldurmeKaydi()
    {
        var all = FreshIliski();
        NpcBondState elyra = all.Get(NpcIds.Elyra);
        var ledger = new KillTogetherLedger<string>();
        var run = new CompanionRunState();
        run.BeginRoom();

        // Son odanin son olumu: olum olayi (kosu bitisi dahil) oldurucu darbenin olayindan once gelir. Deneyim darbenin
        // olayinda bir kez verilir; ayni karenin sonundaki ve oda kapanisindaki cozum ikinci kez vermez.
        ledger.NoteCompanionHit("son", 10f);
        ledger.NoteKilled("son", 11f);
        ledger.NotePlayerHit("son", 11f);
        Check("K40 oldurucu darbenin olayinda deneyim", Near(CompanionRules.XpKillTogether, KararResolveKill(ledger, run, elyra, "son")));
        var pending = new List<string>();
        ledger.CollectPending(pending);
        float again = 0f;
        foreach (string e in pending) again += KararResolveKill(ledger, run, elyra, e);
        again += KararResolveKill(ledger, run, elyra, "son");
        Check("K40 kare sonu / oda kapanisi ikinci kez vermez", pending.Count == 0 && again == 0f && Near(CompanionRules.XpKillTogether, elyra.companionXp),
            "xp " + elyra.companionXp);
        Eq("K40 oda sayaci bir", 1, run.killsTogetherThisRoom);

        // Darbe olayi gelmeyen olum (kare sonunda cozulur) da bir kez.
        ledger.NoteCompanionHit("kare", 20f);
        ledger.NotePlayerHit("kare", 20.5f);
        ledger.NoteKilled("kare", 21f);
        pending.Clear();
        ledger.CollectPending(pending);
        float flushed = 0f;
        foreach (string e in pending) flushed += KararResolveKill(ledger, run, elyra, e);
        Check("K40 kare sonu cozumu bir kez", Near(CompanionRules.XpKillTogether, flushed) && KararResolveKill(ledger, run, elyra, "kare") == 0f);

        // Oda siniri: en cok 5 ortak oldurme deneyim verir; sinir asilinca olum yine cozulur (bekleyen kalmaz).
        for (int i = 0; i < 6; i++)
        {
            string id = "d" + i;
            ledger.NoteCompanionHit(id, 30f + i);
            ledger.NotePlayerHit(id, 30f + i);
            ledger.NoteKilled(id, 30f + i);
            KararResolveKill(ledger, run, elyra, id);
        }
        Check("K40 oda basina en cok 5 ortak oldurme deneyimi", Near(CompanionRules.KillsTogetherPerRoom * CompanionRules.XpKillTogether, elyra.companionXp)
            && ledger.PendingCount == 0, "xp " + elyra.companionXp);
        run.BeginRoom();
        ledger.NoteCompanionHit("yeni", 50f);
        ledger.NotePlayerHit("yeni", 50f);
        ledger.NoteKilled("yeni", 50f);
        Check("K40 yeni odada sayac yenilenir", Near(CompanionRules.XpKillTogether, KararResolveKill(ledger, run, elyra, "yeni")));

        // Kosu sonu olaylarina etkisi yok: ortak oldurme deneyimi son kaydini, gorev sonunu ve fedakar olum kosulunu degistirmez.
        var end = KararVerses(IliskiRules.VerseCount);
        NpcBondState oz = end.Get(NpcIds.Ozan);
        var endRun = new CompanionRunState { callsAllowed = 1 };
        KararEnterRoom(endRun, NpcIds.Ozan);
        var endLedger = new KillTogetherLedger<string>();
        endLedger.NoteCompanionHit("boss", 60f);
        endLedger.NoteKilled("boss", 61f);
        // EnemyBase.Die: olum olayi -> (kosu bitisi) -> oldurucu darbenin olayi.
        IliskiDirector.OnStoryEvent(end, HikayeOlaylari.SonGoruldu, IliskiRules.EndingKey("Human", "KillOther"), 3, CompanionRules.InFinalBossRoom(endRun, NpcIds.Ozan, true));
        string verseBefore = end.finalVerse;
        int stepBefore = oz.questStep;
        endLedger.NotePlayerHit("boss", 61f);
        float late = KararResolveKill(endLedger, endRun, oz, "boss");
        Check("K40 kosu bitisinden sonra verilen deneyim sayilir", Near(CompanionRules.XpKillTogether, late) && Near(CompanionRules.XpKillTogether, oz.companionXp));
        Check("K40 gec deneyim kosu sonunun kaydini degistirmez", end.finalVerse == verseBefore && verseBefore != "" && oz.questStep == stepBefore
            && end.endingsSeen.Count == 1 && CompanionRules.InFinalBossRoom(endRun, NpcIds.Ozan, true));
        Check("K40 fedakar olum kosulu sayaclardan bagimsiz", CompanionRules.IsSacrificialDeath(100f, 97f, true, false)
            && !CompanionRules.IsSacrificialDeath(100f, 95f, true, false) && endRun.killsTogetherThisRoom == 1);
    }
}
