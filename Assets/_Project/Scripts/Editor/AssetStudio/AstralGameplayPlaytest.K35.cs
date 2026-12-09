using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// K35 Elyra'nin mahallesi (-tbIliski senaryosunun sonunda, IliskiScenario'dan tek satirla). Gercek kosu akisiyla:
///  A) gorev yokken normal kosu: yuvada gorev kapisi yok; Elyra kartla cagrilip yuvadaki odaya normal kapidan gelir, oda
///     temizlenir -> bayrak yok.
///  Diyalog: harita parcasi gumusu director yolundan siraya girer, konusma oynanir, secenek "gorev:1 soz:mahalle".
///  B) Elyra yarali -> kapi yok; cagri hakki bitmis -> kapi yok; hak varken son kapi isaretlenir, diger kapilar ve teklifler
///     degismez; gorev kapisindan gecilir: oda Elyra'nin evi, Elyra yaninda, hak harcandi, dekor kuruldu, oda sayisi ayni.
///     Elyra odada duser, oda temizlenir -> bayrak yok (basarisizlik). Kosu terk edilir.
///  C) Elyra iyilesmis sayilir (test kisayolu: yara gunu silinir); gorev odasinda oyuncu olur -> bayrak yok.
///  D) Gorev odasi Elyra ayaktayken temizlenir -> bayrak, finaleReady, mevcut diyalog bir kez; ikinci kez verilmez, kapi
///     artik cikmaz; "mahalle-temizlendi" konusmasi gorev adim 2'yi verir.
/// Kosu kisayolu: ilk oda temizlenmeden roomsCleared = yuva - 1 yazilir (aradaki odalar oynanmaz); kapi karari, oda kurulumu
/// ve yoldas akisi gercek yoldan gecer. Kayit yalitilmis test kaydidir (IliskiScenario basinda denetlenir).
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static IEnumerator K35Checks()
    {
        Debug.Log("[Iliski] K35) Elyra'nin mahallesi"); report["adim"] = "K35) Elyra'nin mahallesi";
        bool data = ElyraMahalle.Room != null && Resources.Load<GameObject>(ElyraMahalleRules.DecorResourcePath) != null;
        Check("k35:veri", data, "ElyraMahalleKurulum.BuildBatch calistirilmis olmali");
        IliskiSaveState all = IliskiService.Data;
        if (!data || all == null) yield break;
        NpcBondState elyra = all.Get(NpcIds.Elyra);
        all.flags.RemoveAll(f => f == ElyraMahalleRules.DoneFlag || f == "harita-parcasi");
        elyra.questStep = 0;
        elyra.finaleReady = false;
        elyra.pending.Clear();
        elyra.seen.Remove("gumus:harita-parcasi");
        elyra.seen.Remove("gumus:mahalle-temizlendi");
        elyra.promises.Remove("mahalle");
        elyra.unlocked = true;
        if (elyra.tier < (int)BondTier.Tanidik) elyra.tier = (int)BondTier.Tanidik;
        elyra.injuredThroughDay = -1;
        IliskiService.Save();
        ElyraMahalle.Events.Clear();

        // A) Gorev yokken normal kosu: Elyra yuvadaki odada ayakta, ev degil -> bayrak yok.
        yield return K35RunToSlot("normal");
        if (RunManager.Instance == null) yield break;
        int slot = ElyraMahalle.Slot(RunManager.Instance);
        // Senaryo kayit yalitiminda kisa test akisiyla kosar (RouteFlow ortak bolumu uygulamaz): burada yuva o akisin ilk
        // uygun odasidir. Gercek rotanin yuvasi ayrica RouteChapter verisinden okunur (ortak bolum indeks 4).
        Check("k35:yuva", slot >= 1 && slot < RunManager.Instance.TotalRoomCount, slot);
        RouteChapterSO chapter = Resources.Load<RouteChapterSO>("RouteChapter");
        int realSlot = -1;
        string realInfo = "RouteChapter yok";
        if (chapter != null && chapter.commonRooms != null)
        {
            var kinds = new System.Collections.Generic.List<RunRoomKind>();
            foreach (RoomSO r in chapter.commonRooms)
            {
                RunRoomKind k = r == null ? RunRoomKind.Boss : RunLayout.KindOf((int)r.encounterType, r.isBossRoom);
                if (k == RunRoomKind.Combat && (r.waves == null || r.waves.Count == 0)) k = RunRoomKind.Boss;
                kinds.Add(k);
            }
            realSlot = ElyraMahalleRules.PickSlot(kinds);
            realInfo = "yuva " + realSlot + " / " + kinds.Count + " oda: " + string.Join(",", kinds)
                + (realSlot >= 0 && realSlot < chapter.commonRooms.Count && chapter.commonRooms[realSlot] != null ? " (" + chapter.commonRooms[realSlot].name + ")" : "");
        }
        Check("k35:gercekRotaYuvasi", realSlot == ElyraMahalleRules.PreferredSlot, realInfo);
        Check("k35:gorevYokkenKapiYok", ElyraMahalle.OfferedDoor == null && ElyraMahalle.LastBlock == ElyraMahalleRules.Block.NoQuest, ElyraMahalle.LastBlock);
        yield return Until(() => CompanionField.DoorCardVisible, 8);
        for (int i = 0; i < 5 && IliskiService.Run.pendingCall != NpcIds.Elyra; i++) CompanionField.CycleCall();
        Check("k35:normal:elyraKartla", IliskiService.Run.pendingCall == NpcIds.Elyra, IliskiService.Run.pendingCall);
        RoomSO planned = RunManager.Instance.roomSequence[slot];
        yield return K35Through(K35NormalDoor(), true);
        Check("k35:normal:planliOda", RoomManager.Instance.currentRoomData == planned && CompanionField.Current != null && !CompanionField.Current.HomeRoom,
            RoomManager.Instance.currentRoomData != null ? RoomManager.Instance.currentRoomData.name : "yok");
        Check("k35:normal:elyraYaninda", CompanionField.Current != null && CompanionField.Current.Agent != null && CompanionField.Current.Agent.id == NpcIds.Elyra);
        yield return ClearRoom("k35:normal");
        yield return Until(() => IliskiService.Run.activeCompanion == "", 3);
        Check("k35:normalKosudaBayrakYok", !all.HasFlag(ElyraMahalleRules.DoneFlag) && !elyra.finaleReady && !ElyraMahalle.Events.Any(e => e.StartsWith("ev:")),
            string.Join(",", ElyraMahalle.Events));
        EconomyManager.Instance.EndRun(false, true);

        // Diyalog adimi: harita parcasi (director yolu), konusma, secenek -> gorev adimi 1.
        IliskiService.RoomCleared(3, NpcIds.Elyra, true, false, true);
        Check("k35:haritaParcasiSirada", all.HasFlag("harita-parcasi") && elyra.pending.Contains("gumus:harita-parcasi"), string.Join(",", elyra.pending));
        elyra.pending.RemoveAll(p => p != "gumus:harita-parcasi"); // konusma once bu sahneyi acsin (kademe sahnesi beklemesin)
        NpcConversation talk = NpcConversation.Begin(IliskiService.Book(NpcIds.Elyra), all, NpcIds.Elyra, IliskiService.DayIndex, 0, false);
        for (int i = 0; talk != null && !talk.Done && i < 32; i++)
        {
            if (talk.Current != null && talk.Current.IsChoice) talk.Choose(0);
            else talk.Advance();
        }
        Check("k35:diyalogGorev1", talk != null && talk.Played.Contains("gumus:harita-parcasi") && elyra.questStep == 1 && elyra.promises.Contains("mahalle"),
            talk != null ? string.Join(",", talk.Played) + " adim " + elyra.questStep : "konusma yok");
        IliskiService.Save();

        // B) Yarali Elyra: kapi yok, gorev kilitlenmez.
        elyra.injuredThroughDay = IliskiService.DayIndex + 1;
        yield return K35RunToSlot("yarali");
        Check("k35:yaraliKapiYok", ElyraMahalle.OfferedDoor == null && ElyraMahalle.LastBlock == ElyraMahalleRules.Block.ElyraUnavailable, ElyraMahalle.LastBlock);
        elyra.injuredThroughDay = -1;
        // Cagri hakki bitmis: kapi yok (ayni kapilarla karar yeniden).
        CompanionRunState run = IliskiService.Run;
        int used0 = run.callsUsed;
        run.callsUsed = run.callsAllowed;
        ElyraMahalle.OfferDoor(ElyraMahalle.LastDoors);
        Check("k35:hakYokKapiYok", ElyraMahalle.OfferedDoor == null && ElyraMahalle.LastBlock == ElyraMahalleRules.Block.NoCall, ElyraMahalle.LastBlock);
        run.callsUsed = used0;
        var offers = SealBoonRun.Doors.ToDictionary(p => p.Key, p => SealBoonView.FarText(p.Value));
        ElyraMahalle.OfferDoor(ElyraMahalle.LastDoors);
        RewardDoor quest = ElyraMahalle.OfferedDoor;
        List<RewardDoor> open = ElyraMahalle.LastDoors.Where(d => d != null && d.State == RewardDoor.DoorState.Unlocked).ToList();
        Check("k35:kapiCikti", quest != null && ElyraMahalle.LastBlock == ElyraMahalleRules.Block.None && open.Count >= 2 && quest == open[open.Count - 1],
            ElyraMahalle.LastBlock + ", acik " + open.Count);
        Check("k35:tekliflerAyni", offers.Count == SealBoonRun.Doors.Count && offers.All(p => SealBoonRun.Doors.TryGetValue(p.Key, out SealBoonRun.DoorInfo d)
            && SealBoonView.FarText(d) == p.Value) && open.Count(d => d != quest) >= 1, string.Join(" | ", offers.Values));
        if (quest == null) yield break;
        PlacePlayer((Vector2)quest.transform.position + (Vector2)(quest.entryPoint != null ? (quest.entryPoint.position - quest.transform.position).normalized * 2.2f : Vector3.down * 2.2f));
        yield return Seconds(0.6);
        ElyraMahalleIsareti mark = quest.GetComponent<ElyraMahalleIsareti>();
        string label = mark != null ? mark.Label(Player().transform.position) : "";
        Check("k35:isaretOkunur", mark != null && mark.Visible && label.Contains(ElyraMahalleIsareti.FarText) && label.Contains(ElyraMahalleIsareti.NearText)
            && open.Where(d => d != quest).All(d => d.GetComponent<ElyraMahalleIsareti>() == null), label + " / cizilen: " + ElyraMahalleIsareti.LastDrawn);
        Shot("k35_1_gorev_kapisi");
        int total = RunManager.Instance.TotalRoomCount;
        yield return K35Through(quest, true);
        CompanionAgent agent = CompanionField.Current != null ? CompanionField.Current.Agent : null;
        Check("k35:evOdasi", RoomManager.Instance.currentRoomData != null && RoomManager.Instance.currentRoomData.name == ElyraMahalleRules.RoomAsset
            && CompanionField.Current.HomeRoom && RunManager.Instance.roomsCleared == slot && RunManager.Instance.DetourIndex == slot,
            RoomManager.Instance.currentRoomData != null ? RoomManager.Instance.currentRoomData.name : "yok");
        Check("k35:odaSayisiAyni", RunManager.Instance.TotalRoomCount == total, total + " -> " + RunManager.Instance.TotalRoomCount);
        Check("k35:elyraEslik", agent != null && agent.id == NpcIds.Elyra && IliskiService.Run.roomCompanion == NpcIds.Elyra && IliskiService.Run.callsUsed == used0 + 1,
            "hak " + IliskiService.Run.callsUsed);
        Check("k35:dekor", ElyraMahalle.Decor != null && ElyraMahalle.Decor.GetComponentsInChildren<Renderer>(true).Length > 0
            && ElyraMahalle.Events.Contains("secildi:" + slot) && ElyraMahalle.Events.Contains("ev:" + slot), string.Join(",", ElyraMahalle.Events));
        Shot("k35_2_mahalle");
        if (agent == null) yield break;
        // Basarisizlik: Elyra odada duser (senin icin dustu yolu), oda temizlenir -> bayrak yok.
        foreach (EnemyBase e in Living()) e.Stun(30f);
        EnemyBase striker = Living().FirstOrDefault();
        PlacePlayer(agent.Position + new Vector2(0.4f, 0f));
        yield return AreaThreat(striker, agent.Position + new Vector2(0.2f, 0f), 2.0f, 999f, ThreatOutcome.Dodged);
        Check("k35:elyraDustu", CompanionField.Events.Contains("dustu:elyra"));
        yield return GameSeconds(2.2f);
        yield return ClearRoom("k35:dusus");
        yield return Until(() => IliskiService.Run.activeCompanion == "", 3);
        Check("k35:dususteBayrakYok", !all.HasFlag(ElyraMahalleRules.DoneFlag) && !elyra.finaleReady && ElyraMahalleRules.QuestOpen(all));
        Check("k35:sonrakiYuvadaKapiYok", ElyraMahalle.OfferedDoor == null && ElyraMahalle.LastBlock == ElyraMahalleRules.Block.WrongSlot, ElyraMahalle.LastBlock);
        EconomyManager.Instance.EndRun(false, true); // terk

        // C) Yara test kisayoluyla silinir; gorev odasinda oyuncu olur -> bayrak yok.
        Check("k35:dusenYarali", CompanionRules.IsInjured(elyra, IliskiService.DayIndex), elyra.injuredThroughDay);
        elyra.injuredThroughDay = -1;
        yield return K35RunToSlot("olum");
        Check("k35:terkSonrasiKapi", ElyraMahalle.OfferedDoor != null, ElyraMahalle.LastBlock);
        if (ElyraMahalle.OfferedDoor == null) yield break;
        yield return K35Through(ElyraMahalle.OfferedDoor, true);
        Check("k35:olum:evOdasi", CompanionField.Current != null && CompanionField.Current.HomeRoom);
        EconomyManager.Instance.EndRun(false, false);
        Check("k35:olumdeBayrakYok", !all.HasFlag(ElyraMahalleRules.DoneFlag) && !elyra.finaleReady && ElyraMahalleRules.QuestOpen(all));

        // D) Basari.
        elyra.injuredThroughDay = -1;
        yield return K35RunToSlot("basari");
        Check("k35:basari:kapi", ElyraMahalle.OfferedDoor != null, ElyraMahalle.LastBlock);
        if (ElyraMahalle.OfferedDoor == null) yield break;
        int log0 = IliskiService.Log.Count(l => l == "elyra:gumus:mahalle-temizlendi");
        yield return K35Through(ElyraMahalle.OfferedDoor, true);
        Check("k35:basari:elyraEslik", CompanionField.Current != null && CompanionField.Current.HomeRoom && CompanionField.Current.Agent != null
            && CompanionField.Current.Agent.id == NpcIds.Elyra);
        yield return ClearRoom("k35:basari");
        yield return Until(() => IliskiService.Run.activeCompanion == "", 3);
        int log1 = IliskiService.Log.Count(l => l == "elyra:gumus:mahalle-temizlendi");
        Check("k35:bayrak", all.HasFlag(ElyraMahalleRules.DoneFlag) && all.flags.Count(f => f == ElyraMahalleRules.DoneFlag) == 1, string.Join(",", all.flags));
        Check("k35:finaleReady", elyra.finaleReady);
        Check("k35:mevcutDiyalogBirKez", log1 == log0 + 1 && elyra.pending.Contains("gumus:mahalle-temizlendi"), log0 + " -> " + log1);
        IliskiService.RoomCleared(slot + 1, NpcIds.Elyra, true, true, true);
        Check("k35:ikinciKezVerilmez", IliskiService.Log.Count(l => l == "elyra:gumus:mahalle-temizlendi") == log1
            && all.flags.Count(f => f == ElyraMahalleRules.DoneFlag) == 1);
        ElyraMahalle.OfferDoor(ElyraMahalle.LastDoors);
        Check("k35:bittiKapiYok", ElyraMahalle.OfferedDoor == null && ElyraMahalle.LastBlock == ElyraMahalleRules.Block.Done, ElyraMahalle.LastBlock);
        elyra.pending.RemoveAll(p => p != "gumus:mahalle-temizlendi");
        NpcConversation after =NpcConversation.Begin(IliskiService.Book(NpcIds.Elyra), all, NpcIds.Elyra, IliskiService.DayIndex, 0, false);
        for (int i = 0; after != null && !after.Done && i < 32; i++)
        {
            if (after.Current != null && after.Current.IsChoice) after.Choose(0);
            else after.Advance();
        }
        Check("k35:mahalleKonusmasiAdim2", after != null && after.Played.Contains("gumus:mahalle-temizlendi") && elyra.questStep == 2,
            after != null ? string.Join(",", after.Played) + " adim " + elyra.questStep : "konusma yok");
        report["k35Olaylar"] = string.Join(" | ", ElyraMahalle.Events);
        EconomyManager.Instance.EndRun(false, true);
        IliskiService.Save();
    }

    /// <summary>Hub'dan kosu baslatir; ilk oda gorev yuvasindan onceki oda sayilir ve temizlenir; kapilar dagitilana dek bekler.</summary>
    private static IEnumerator K35RunToSlot(string tag)
    {
        SceneManager.LoadScene("Hub");
        yield return Until(() => Find<HubManager>() != null && Player() != null, 15);
        yield return Seconds(1.0);
        HubManager hub = Find<HubManager>();
        Check("k35:hub:" + tag, hub != null);
        if (hub == null) yield break;
        hub.StartRun();
        yield return Until(() => Look() != null && Look().Open && Player() != null && AstralRoom.Current != null && CompanionField.Current != null
            && RoomManager.Instance != null && RoomManager.Instance.isRoomActive, 20);
        yield return Until(() => Living().Count > 0, 6);
        yield return Seconds(1.0);
        RunManager runManager = RunManager.Instance;
        int slot = ElyraMahalle.Slot(runManager);
        Check("k35:kosu:" + tag, runManager != null && slot >= 1 && runManager.roomsCleared == 0, slot);
        if (runManager == null || slot < 1) yield break;
        runManager.roomsCleared = slot - 1; // test kisayolu: aradaki odalar oynanmaz, kapi karari gercek yoldan
        yield return ClearRoom("k35:" + tag);
        yield return Until(() => SealBoonRun.Doors.Count > 0, 5);
        yield return Seconds(0.5);
        Player().currentHealth = Player().maxHealth;
    }

    private static RewardDoor K35NormalDoor() =>
        SealBoonRun.Doors.Keys.FirstOrDefault(d => d != null && d != ElyraMahalle.OfferedDoor && d.State == RewardDoor.DoorState.Unlocked);

    /// <summary>Kapidan gecer; yeni oda basladiginda (ve istenirse yoldas dogdugunda) doner.</summary>
    private static IEnumerator K35Through(RewardDoor door, bool expectAgent)
    {
        Check("k35:kapiVar", door != null);
        if (door == null) yield break;
        AstralGameplayLook old = Look();
        door.InteractDoor(Player().gameObject);
        yield return Until(() => old == null && Look() != null && Look().Open && CompanionField.Current != null
            && RoomManager.Instance != null && RoomManager.Instance.isRoomActive, 15);
        if (expectAgent) yield return Until(() => CompanionField.Current != null && CompanionField.Current.Agent != null, 10);
        yield return Seconds(1.0);
        if (Player() != null) Player().currentHealth = Player().maxHealth;
    }
}
