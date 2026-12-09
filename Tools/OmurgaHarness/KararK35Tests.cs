using System;
using System.Collections.Generic;
using System.Linq;

// K35 (kullanici karari A, 2026-12-09): Elyra'nin mahallesi. Gorev kapisinin cikma kosulu, ortak bolumdeki yuva, bayragin
// uc kosulu (gorev adimi, Elyra'nin fiilen eslik etmesi, odanin temizlenmesi) ve her eksik kombinasyonu, tek seferlik basari,
// basarisizlik / terk / tekrar, iki formdan bagimsizlik, cagri butcesi ve normal kosuda bayragin hic verilmemesi.
public static partial class Program
{
    /// <summary>Gorev adimi 1'de, Tanidik, acik Elyra; harita parcasi gorulmus (o dal tetiklenmesin).</summary>
    private static IliskiSaveState K35Quest(int questStep = 1)
    {
        var all = new IliskiSaveState();
        all.Ensure();
        NpcBondState e = all.Get(NpcIds.Elyra);
        e.unlocked = true;
        e.tier = (int)BondTier.Tanidik;
        e.bond = 20;
        e.questStep = questStep;
        all.SetFlag("harita-parcasi");
        return all;
    }

    private static int K35FlagCount(IliskiSaveState all) => all.flags.Count(f => f == ElyraMahalleRules.DoneFlag);

    private static void KararK35Yuva()
    {
        int slot = ElyraMahalleRules.PickSlot(RunLayout.Common);
        Eq("K35 yuva: ortak bolumun 5. odasi (indeks 4)", 4, slot);
        Eq("K35 yuva: planli oda normal savas odasi", RunRoomKind.Combat, RunLayout.Common[slot]);
        int formBoss = Array.LastIndexOf(RunLayout.Common, RunRoomKind.Boss);
        Check("K35 yuva: form secimi bossundan once, ilk odadan sonra", slot >= 1 && slot < formBoss, "yuva " + slot + ", form bossu " + formBoss);
        Check("K35 yuva: komsulari boss/elit degil, mini bosstan sonra", RunLayout.Common[slot - 1] == RunRoomKind.MiniBoss
            && RunLayout.Common[slot + 1] == RunRoomKind.Combat);
        // Veri degisirse: tercih edilen yuva savas odasi degilse araliktaki ilk savas odasi; aralik yoksa -1.
        var changed = new List<RunRoomKind>(RunLayout.Common);
        changed[4] = RunRoomKind.Elite;
        Eq("K35 yuva: tercih uygun degilse ilk savas odasi", 1, ElyraMahalleRules.PickSlot(changed));
        Eq("K35 yuva: form bossu yoksa yok", -1, ElyraMahalleRules.PickSlot(new[] { RunRoomKind.Combat, RunRoomKind.Combat, RunRoomKind.Combat }));
        Eq("K35 yuva: aralikta savas odasi yoksa yok", -1, ElyraMahalleRules.PickSlot(new[] { RunRoomKind.Combat, RunRoomKind.Elite, RunRoomKind.Boss }));
        Eq("K35 yuva: bos liste", -1, ElyraMahalleRules.PickSlot(null));
        // Yerine gecen oda ayni turde (savas) oldugu icin tam kosunun oda sayisi ve sirasi degismez.
        foreach (bool kill in new[] { false, true })
        {
            List<RunRoomKind> full = RunLayout.FullRun(kill);
            var detour = new List<RunRoomKind>(full);
            detour[slot] = RunRoomKind.Combat;
            Check("K35 oda sayisi ve sira degismez (" + (kill ? "oldur" : "birak") + ")", detour.SequenceEqual(full) && detour.Count == full.Count);
        }
    }

    private static void KararK35Kapi()
    {
        var run = new CompanionRunState { callsAllowed = 1 };
        int slot = ElyraMahalleRules.PickSlot(RunLayout.Common);
        const int day = 5;
        Eq("K35 kapi: kosullar tamam", ElyraMahalleRules.Block.None,
            ElyraMahalleRules.DoorBlock(K35Quest(), day, run, slot, slot, RunRoomKind.Combat, 3));
        Eq("K35 kapi: gorev adimi yok (harita parcasi tek basina acmaz)", ElyraMahalleRules.Block.NoQuest,
            ElyraMahalleRules.DoorBlock(K35Quest(0), day, run, slot, slot, RunRoomKind.Combat, 3));
        IliskiSaveState done = K35Quest();
        done.SetFlag(ElyraMahalleRules.DoneFlag);
        Eq("K35 kapi: gorev bitti", ElyraMahalleRules.Block.Done, ElyraMahalleRules.DoorBlock(done, day, run, slot, slot, RunRoomKind.Combat, 3));
        Eq("K35 kapi: onceki yuva", ElyraMahalleRules.Block.WrongSlot, ElyraMahalleRules.DoorBlock(K35Quest(), day, run, slot - 1, slot, RunRoomKind.Combat, 3));
        Eq("K35 kapi: sonraki yuva", ElyraMahalleRules.Block.WrongSlot, ElyraMahalleRules.DoorBlock(K35Quest(), day, run, slot + 1, slot, RunRoomKind.Combat, 3));
        Eq("K35 kapi: yuva yok", ElyraMahalleRules.Block.WrongSlot, ElyraMahalleRules.DoorBlock(K35Quest(), day, run, -1, -1, RunRoomKind.Combat, 3));
        foreach (RunRoomKind k in new[] { RunRoomKind.Elite, RunRoomKind.MiniBoss, RunRoomKind.Boss })
            Eq("K35 kapi: planli oda " + k + " degil", ElyraMahalleRules.Block.NotCombat, ElyraMahalleRules.DoorBlock(K35Quest(), day, run, slot, slot, k, 3));
        Eq("K35 kapi: tek kapi (normal secenek kalmaz)", ElyraMahalleRules.Block.FewDoors, ElyraMahalleRules.DoorBlock(K35Quest(), day, run, slot, slot, RunRoomKind.Combat, 1));
        IliskiSaveState locked = K35Quest();
        locked.Get(NpcIds.Elyra).unlocked = false;
        Eq("K35 kapi: Elyra acik degil", ElyraMahalleRules.Block.ElyraUnavailable, ElyraMahalleRules.DoorBlock(locked, day, run, slot, slot, RunRoomKind.Combat, 3));
        IliskiSaveState hurt = K35Quest();
        hurt.Get(NpcIds.Elyra).injuredThroughDay = day;
        Eq("K35 kapi: Elyra yarali (kapi cikmaz, gorev kilitlenmez)", ElyraMahalleRules.Block.ElyraUnavailable, ElyraMahalleRules.DoorBlock(hurt, day, run, slot, slot, RunRoomKind.Combat, 3));
        Check("K35 kapi: yarali Elyra'da gorev acik kalir", ElyraMahalleRules.QuestOpen(hurt));
        Eq("K35 kapi: yara gecince yeniden", ElyraMahalleRules.Block.None, ElyraMahalleRules.DoorBlock(hurt, day + 1, run, slot, slot, RunRoomKind.Combat, 3));
        IliskiSaveState grudge = K35Quest();
        IliskiRules.StartGrudge(grudge.Get(NpcIds.Elyra), "hep-one-atiyorsun", day);
        Eq("K35 kapi: kirginlik cagriyi engellemez (ilke 2)", ElyraMahalleRules.Block.None, ElyraMahalleRules.DoorBlock(grudge, day, run, slot, slot, RunRoomKind.Combat, 3));
        Eq("K35 kapi: kayit yok", ElyraMahalleRules.Block.NoQuest, ElyraMahalleRules.DoorBlock(null, day, run, slot, slot, RunRoomKind.Combat, 3));
        Eq("K35 isaretli kapi: uc kapida sonuncusu", 2, ElyraMahalleRules.QuestDoorIndex(3));
        Eq("K35 isaretli kapi: iki kapida sonuncusu", 1, ElyraMahalleRules.QuestDoorIndex(2));
        Eq("K35 isaretli kapi: tek kapi yok", -1, ElyraMahalleRules.QuestDoorIndex(1));
        Eq("K35 isaretli kapi: kapisiz yok", -1, ElyraMahalleRules.QuestDoorIndex(0));
        // Diyalog adimi gercek etki yolundan: harita parcasi secenegi "gorev:1 soz:mahalle".
        IliskiSaveState d = K35Quest(0);
        DialogueEffects.Apply(d, d.Get(NpcIds.Elyra), new[] { "gorev:1", "soz:mahalle" }, day);
        Check("K35 diyalog: gorev adimi 1, kapi acilir", d.Get(NpcIds.Elyra).questStep == 1 && ElyraMahalleRules.QuestOpen(d)
            && ElyraMahalleRules.DoorBlock(d, day, run, slot, slot, RunRoomKind.Combat, 3) == ElyraMahalleRules.Block.None);
    }

    private static void KararK35Bayrak()
    {
        // Uc kosulun her eksik kombinasyonu: gorev adimi (0/1) x yoldas (yok / Lilith / Elyra dustu / Elyra ayakta) x ev (h/e).
        // OnRoomCleared cagrisi odanin temizlenmesidir (cagrilmayan oda bayrak veremez).
        var companions = new (string id, bool standing, string label)[]
        {
            ("", false, "yoldas yok"), (NpcIds.Lilith, true, "Lilith ayakta"), (NpcIds.Elyra, false, "Elyra dustu"), (NpcIds.Elyra, true, "Elyra ayakta"),
        };
        int granted = 0;
        foreach (int step in new[] { 0, 1 })
            foreach (var c in companions)
                foreach (bool home in new[] { false, true })
                {
                    IliskiSaveState all = K35Quest(step);
                    List<string> q = IliskiDirector.OnRoomCleared(all, 5, c.id, c.standing, home, true);
                    bool expect = step == 1 && c.id == NpcIds.Elyra && c.standing && home;
                    bool got = all.HasFlag(ElyraMahalleRules.DoneFlag);
                    if (got) granted++;
                    Check("K35 bayrak: adim " + step + ", " + c.label + ", ev " + home + (expect ? " -> verilir" : " -> verilmez"),
                        got == expect && all.Get(NpcIds.Elyra).finaleReady == expect && q.Contains("elyra:gumus:mahalle-temizlendi") == expect,
                        "bayrak " + got + ", hazir " + all.Get(NpcIds.Elyra).finaleReady + ", kuyruk " + string.Join(",", q));
                }
        Eq("K35 bayrak: 16 kombinasyonda tek basari", 1, granted);
        // Gorev adimi 2/3 olmus eski kayit (bayrak yok): adim >= 1 kurali korunur.
        IliskiSaveState later = K35Quest(2);
        IliskiDirector.OnRoomCleared(later, 5, NpcIds.Elyra, true, true, true);
        Check("K35 bayrak: ileri adimli bayraksiz kayit", later.HasFlag(ElyraMahalleRules.DoneFlag));

        // Evin kimligi: varlik adi, gorev kapisindan secilmis olmasi ve sirasi birlikte.
        Check("K35 ev: uc kosul tamam", ElyraMahalleRules.IsHomeRoom(ElyraMahalleRules.RoomAsset, true, 4, 4));
        Check("K35 ev: baska oda", !ElyraMahalleRules.IsHomeRoom("Room_02", true, 4, 4));
        Check("K35 ev: kapidan secilmemis (ayni varlik baska yoldan)", !ElyraMahalleRules.IsHomeRoom(ElyraMahalleRules.RoomAsset, false, 4, 4));
        Check("K35 ev: sira tutmuyor", !ElyraMahalleRules.IsHomeRoom(ElyraMahalleRules.RoomAsset, true, 5, 4));
        Check("K35 ev: sapma yok", !ElyraMahalleRules.IsHomeRoom(ElyraMahalleRules.RoomAsset, true, -1, -1));
        Check("K35 ev: bos ad", !ElyraMahalleRules.IsHomeRoom(null, true, 4, 4));
    }

    private static void KararK35TekSefer()
    {
        IliskiSaveState all = K35Quest();
        NpcBondState e = all.Get(NpcIds.Elyra);
        List<string> first = IliskiDirector.OnRoomCleared(all, 5, NpcIds.Elyra, true, true, true);
        Check("K35 basari: bayrak, son hazir, mevcut diyalog", all.HasFlag(ElyraMahalleRules.DoneFlag) && e.finaleReady
            && first.SequenceEqual(new[] { "elyra:gumus:mahalle-temizlendi" }) && e.pending.Contains("gumus:mahalle-temizlendi"), string.Join(",", first));
        List<string> again = IliskiDirector.OnRoomCleared(all, 5, NpcIds.Elyra, true, true, true);
        Check("K35 basari: ikinci kez verilmez", again.Count == 0 && K35FlagCount(all) == 1, string.Join(",", again));
        IliskiRules.MarkSeen(e, "gumus:mahalle-temizlendi");
        DialogueEffects.Apply(all, e, new[] { "gorev:2", "ani:agir-an" }, 6);
        List<string> third = IliskiDirector.OnRoomCleared(all, 5, NpcIds.Elyra, true, true, true);
        Check("K35 basari: diyalog gorulup adim 2 olunca da tekrar yok", third.Count == 0 && K35FlagCount(all) == 1 && e.questStep == 2
            && !e.pending.Contains("gumus:mahalle-temizlendi"));
        Eq("K35 basari: kapi artik cikmaz", ElyraMahalleRules.Block.Done,
            ElyraMahalleRules.DoorBlock(all, 6, new CompanionRunState(), 4, 4, RunRoomKind.Combat, 3));
        Check("K35 basari: gorev kapali", !ElyraMahalleRules.QuestOpen(all));
    }

    private static void KararK35BasarisizlikTekrar()
    {
        IliskiSaveState all = K35Quest();
        NpcBondState e = all.Get(NpcIds.Elyra);
        int day = 10;
        int slot = ElyraMahalleRules.PickSlot(RunLayout.Common);

        // Kosu 1: kapi secilir, Elyra gelir, odada duser; oda temizlenir -> bayrak yok.
        var run1 = new CompanionRunState { callsAllowed = 1 };
        Eq("K35 kosu1: kapi cikar", ElyraMahalleRules.Block.None, ElyraMahalleRules.DoorBlock(all, day, run1, slot, slot, RunRoomKind.Combat, 3));
        ElyraMahalleRules.CommitDoor(run1);
        Check("K35 kosu1: Elyra cagrildi, hak odada harcanir", run1.ConsumeCall() == NpcIds.Elyra && run1.callsUsed == 1 && run1.activeCompanion == NpcIds.Elyra);
        CompanionRules.Fall(e, day);
        IliskiDirector.OnRoomCleared(all, slot + 1, NpcIds.Elyra, false, true, true);
        Check("K35 kosu1: Elyra dustu, bayrak yok", !all.HasFlag(ElyraMahalleRules.DoneFlag) && !e.finaleReady && ElyraMahalleRules.QuestOpen(all));

        // Kosu 2 (olum gunu ertesi): Elyra yarali -> kapi cikmaz, gorev acik kalir.
        var run2 = new CompanionRunState { callsAllowed = 1 };
        Eq("K35 kosu2: yarali Elyra, kapi yok", ElyraMahalleRules.Block.ElyraUnavailable,
            ElyraMahalleRules.DoorBlock(all, day + 1, run2, slot, slot, RunRoomKind.Combat, 3));

        // Kosu 3 (yara gecti): kapi yine cikar; oyuncu odada olur (oda temizlenmez, OnRoomCleared yok) -> bayrak yok.
        int healed = e.injuredThroughDay + 1;
        var run3 = new CompanionRunState { callsAllowed = 1 };
        Eq("K35 kosu3: yara gecti, kapi yeniden", ElyraMahalleRules.Block.None, ElyraMahalleRules.DoorBlock(all, healed, run3, slot, slot, RunRoomKind.Combat, 3));
        ElyraMahalleRules.CommitDoor(run3);
        run3.ConsumeCall();
        Check("K35 kosu3: olumde bayrak yok", !all.HasFlag(ElyraMahalleRules.DoneFlag));

        // Kosu 4: terk (yeni kosu durumu); kapi secilmeden gecilir -> normal oda, bayrak yok.
        var run4 = new CompanionRunState { callsAllowed = 1 };
        Eq("K35 kosu4: terk sonrasi kapi yine", ElyraMahalleRules.Block.None, ElyraMahalleRules.DoorBlock(all, healed, run4, slot, slot, RunRoomKind.Combat, 3));
        IliskiDirector.OnRoomCleared(all, slot + 1, "", false, false, true);
        Check("K35 kosu4: normal kapi, bayrak yok", !all.HasFlag(ElyraMahalleRules.DoneFlag));

        // Kosu 5: kapi, Elyra ayakta, temizlendi -> bayrak bir kez.
        var run5 = new CompanionRunState { callsAllowed = 1 };
        ElyraMahalleRules.CommitDoor(run5);
        string id = run5.ConsumeCall();
        IliskiDirector.OnRoomCleared(all, slot + 1, id, true, true, true);
        Check("K35 kosu5: tekrar denemede basari", all.HasFlag(ElyraMahalleRules.DoneFlag) && e.finaleReady && K35FlagCount(all) == 1);
    }

    private static void KararK35Formlar()
    {
        // Kurallar formu okumaz; yuva form secimi bossundan once, ortak bolumde (iki form icin ayni).
        int slot = ElyraMahalleRules.PickSlot(RunLayout.Common);
        Check("K35 formlar: yuva ortak bolumde", slot >= 0 && slot < RunLayout.Common.Length);
        foreach (bool kill in new[] { false, true })
            Check("K35 formlar: tam kosuda (" + (kill ? "oldur" : "birak") + ") ayni yuva savas odasi", RunLayout.FullRun(kill)[slot] == RunRoomKind.Combat);
        // Form secilmis kayit (Lilith acilir, Kirik Boynuz sogukluk) gorev kapisini degistirmez.
        foreach (bool brokenHorn in new[] { true, false })
        {
            IliskiSaveState all = K35Quest();
            IliskiDirector.OnFormChosen(all, brokenHorn);
            Eq("K35 formlar: " + (brokenHorn ? "Insan" : "Iblis") + " formunda kapi", ElyraMahalleRules.Block.None,
                ElyraMahalleRules.DoorBlock(all, 3, new CompanionRunState(), slot, slot, RunRoomKind.Combat, 3));
            IliskiDirector.OnRoomCleared(all, slot + 1, NpcIds.Elyra, true, true, true);
            Check("K35 formlar: " + (brokenHorn ? "Insan" : "Iblis") + " formunda bayrak", all.HasFlag(ElyraMahalleRules.DoneFlag));
        }
    }

    private static void KararK35CagriButcesi()
    {
        int slot = ElyraMahalleRules.PickSlot(RunLayout.Common);
        IliskiSaveState all = K35Quest();
        // Hak bitmis: kapi cikmaz (gizli cagri yok).
        var spent = new CompanionRunState { callsAllowed = 1, callsUsed = 1 };
        Eq("K35 butce: hak yoksa kapi yok", ElyraMahalleRules.Block.NoCall, ElyraMahalleRules.DoorBlock(all, 3, spent, slot, slot, RunRoomKind.Combat, 3));
        // Kapi acildiktan sonra hak bitse bile cagri hakki asilmaz: ConsumeCall Elyra'yi dogurmaz, ev bayrak vermez.
        ElyraMahalleRules.CommitDoor(spent);
        Check("K35 butce: hak yoksa Elyra gelmez", spent.ConsumeCall() == "" && spent.callsUsed == 1 && spent.activeCompanion == "");
        IliskiDirector.OnRoomCleared(all, slot + 1, spent.activeCompanion, false, true, true);
        Check("K35 butce: yoldassiz evde bayrak yok", !all.HasFlag(ElyraMahalleRules.DoneFlag));
        // Iki hak (yoldas seviyesi 3): biri harcanmissa kapi cikar, ikinci hak harcanir.
        var two = new CompanionRunState { callsAllowed = 2, callsUsed = 1 };
        Eq("K35 butce: ikinci hak varsa kapi", ElyraMahalleRules.Block.None, ElyraMahalleRules.DoorBlock(all, 3, two, slot, slot, RunRoomKind.Combat, 3));
        // Kartta baska yoldas secilmisse gorev kapisi Elyra'ya cevirir (tek oda, tek yoldas; tek hak).
        two.pendingCall = NpcIds.Lilith;
        ElyraMahalleRules.CommitDoor(two);
        Check("K35 butce: kartta Lilith secili, gorev kapisi Elyra'yi getirir", two.ConsumeCall() == NpcIds.Elyra && two.callsUsed == 2 && !two.CanCall);
        Eq("K35 butce: hak bitince sonraki kapida yok", ElyraMahalleRules.Block.NoCall,
            ElyraMahalleRules.DoorBlock(K35Quest(), 3, two, slot, slot, RunRoomKind.Combat, 3));
        // Kapi gorev odasini ve cagriyi birlikte yazar; normal kapidan gecen oyuncu kartta Elyra'yi secse bile ev degildir.
        Check("K35 butce: normal kapi + Elyra cagrisi ev degil", !ElyraMahalleRules.IsHomeRoom("Room_02", false, slot, -1));
    }

    private static void KararK35NormalKosu()
    {
        // Gorev acik, Elyra her odada ayakta; ev odasi yok: tam kosunun (iki dal) hicbir odasinda bayrak verilmez.
        foreach (bool kill in new[] { false, true })
        {
            IliskiSaveState all = K35Quest();
            List<RunRoomKind> full = RunLayout.FullRun(kill);
            for (int i = 0; i < full.Count; i++)
                IliskiDirector.OnRoomCleared(all, i + 1, NpcIds.Elyra, true, false, i < RunLayout.Common.Length);
            Check("K35 normal kosu (" + (kill ? "oldur" : "birak") + "): bayrak yok", !all.HasFlag(ElyraMahalleRules.DoneFlag)
                && !all.Get(NpcIds.Elyra).finaleReady && ElyraMahalleRules.QuestOpen(all));
        }
        // Gorev adimi yokken evde bile verilmez; gorev oncesi kesif ve harita parcasi dallari bozulmaz.
        IliskiSaveState fresh = new IliskiSaveState();
        fresh.Ensure();
        IliskiDirector.OnRoomCleared(fresh, 2, "", false, true, true);
        Check("K35 normal: kesif dalı ayni, bayrak yok", fresh.Get(NpcIds.Elyra).unlocked && !fresh.HasFlag(ElyraMahalleRules.DoneFlag));
        fresh.Get(NpcIds.Elyra).tier = (int)BondTier.Tanidik;
        List<string> q = IliskiDirector.OnRoomCleared(fresh, 3, NpcIds.Elyra, true, true, true);
        Check("K35 normal: harita parcasi once gelir, ayni odada mahalle yok", q.Contains("elyra:gumus:harita-parcasi")
            && !fresh.HasFlag(ElyraMahalleRules.DoneFlag), string.Join(",", q));
    }
}
