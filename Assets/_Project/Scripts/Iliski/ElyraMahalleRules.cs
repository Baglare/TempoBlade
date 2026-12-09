using System.Collections.Generic;

/// <summary>
/// K35 (kullanici karari A, 2026-12-09): Elyra'nin mahallesi. Harita parcasi diyalogunda gorev adim 1 olduktan sonra kosunun
/// ortak bolumundeki tek bir normal savas odasi yuvasinda, o yuvanin kapilarindan biri "Elyra'nin mahallesi" diye isaretlenir.
/// Bu kapidan gecilirse planli oda yerine Elyra'nin gorev odasi oynar (toplam oda sayisi, boss/elit/form/hikaye sirasi
/// degismez); Elyra o odaya kapinin yoldas cagrisiyla gelir (cagri hakki harcanir, yarali Elyra icin kapi cikmaz).
/// Oda Elyra ayaktayken temizlenirse IliskiDirector.OnRoomCleared mahalle bayragini bir kez verir. Saf C#: calisma katmani
/// (ElyraMahalle), harness ve Play Mode senaryosu ayni kurali okur.
/// </summary>
public static class ElyraMahalleRules
{
    /// <summary>Gorev odasinin kararli kimligi: RoomSO varlik adi (Resources/Iliski altinda; kurulum araci yazar).</summary>
    public const string RoomAsset = "Room_ElyraMahalle";
    public const string ResourcePath = "Iliski/" + RoomAsset;
    /// <summary>Ortam dekoru (terk edilmis evler, firin izi, eski tabelalar, Astral catlak); kurulum araci yazar.</summary>
    public const string DecorResourcePath = "Iliski/ElyraMahalleDekor";
    /// <summary>Mevcut bayrak (IliskiDirector yazar). Adi degismez: eski kayitlarla uyumlu.</summary>
    public const string DoneFlag = "mahalle-temizlendi";

    /// <summary>
    /// Tercih edilen yuva: ortak bolumun 5. odasi (indeks 4, Ortak B'nin ilk savas odasi, mini bosstan hemen sonra). Gerekce
    /// raporda: kapisi olan ilk yuvalardan, form secimi bossundan (ortak bolumun son odasi) once, elit/boss komsusu degil;
    /// gorev odasi bu yuvadaki planli odanin (Room_02) geometrisini ve kapi yonlerini kullanir.
    /// </summary>
    public const int PreferredSlot = 4;
    /// <summary>Gorev kapisi ancak en az bir normal kapi yaninda kalirsa cikar.</summary>
    public const int MinDoors = 2;

    public enum Block
    {
        None = 0,
        NoQuest,          // gorev adimi 1 degil
        Done,             // bayrak zaten verilmis
        WrongSlot,        // siradaki oda gorev yuvasi degil
        NotCombat,        // yuvadaki planli oda normal savas odasi degil
        FewDoors,         // normal kapi yaninda kalmaz
        NoCall,           // kosunun cagri hakki bitti
        ElyraUnavailable, // Elyra acik degil ya da yarali
        NoRoomData,       // gorev odasinin verisi yok (calisma katmani)
    }

    public static bool QuestOpen(IliskiSaveState all)
    {
        if (all == null) return false;
        return all.Get(NpcIds.Elyra).questStep >= 1 && !all.HasFlag(DoneFlag);
    }

    /// <summary>
    /// Ortak bolumde gorev yuvasi. Form secimi bossu ortak bolumun son boss odasidir; yuva ondan once, ilk odadan (kapisiz)
    /// sonra bir normal savas odasi olmali. Tercih edilen yuva uygunsa o, degilse araliktaki ilk savas odasi; yoksa -1.
    /// </summary>
    public static int PickSlot(IList<RunRoomKind> common)
    {
        if (common == null) return -1;
        int formBoss = -1;
        for (int i = common.Count - 1; i >= 0; i--)
            if (common[i] == RunRoomKind.Boss) { formBoss = i; break; }
        if (formBoss < 0) return -1;
        if (PreferredSlot >= 1 && PreferredSlot < formBoss && common[PreferredSlot] == RunRoomKind.Combat) return PreferredSlot;
        for (int i = 1; i < formBoss; i++)
            if (common[i] == RunRoomKind.Combat) return i;
        return -1;
    }

    /// <summary>
    /// Oda bitti, kapilar dagitildi: gorev kapisi cikar mi. nextIndex: siradaki odanin kosu sirasi (roomsCleared);
    /// plannedKind: o yuvadaki planli odanin turu; doorCount: odanin kapi sayisi. Ilk engel doner (None = cikar).
    /// </summary>
    public static Block DoorBlock(IliskiSaveState all, int dayIndex, CompanionRunState run, int nextIndex, int slot,
        RunRoomKind plannedKind, int doorCount)
    {
        if (all == null) return Block.NoQuest;
        NpcBondState elyra = all.Get(NpcIds.Elyra);
        if (all.HasFlag(DoneFlag)) return Block.Done;
        if (elyra.questStep < 1) return Block.NoQuest;
        if (slot < 1 || nextIndex != slot) return Block.WrongSlot;
        if (plannedKind != RunRoomKind.Combat) return Block.NotCombat;
        if (doorCount < MinDoors) return Block.FewDoors;
        if (run == null || !run.CanCall) return Block.NoCall;
        if (!CompanionRules.Available(elyra, dayIndex)) return Block.ElyraUnavailable;
        return Block.None;
    }

    /// <summary>Isaretlenen kapi: odanin son kapisi (zar yok; K25/K28 zar sirasi degismez). Yetersizse -1.</summary>
    public static int QuestDoorIndex(int doorCount) => doorCount >= MinDoors ? doorCount - 1 : -1;

    /// <summary>
    /// Gorev kapisi secildi: Elyra siradaki odaya cagrilir. Hak oda baslarken her cagri gibi CompanionRunState.ConsumeCall
    /// ile harcanir. Kapidaki kartta baska yoldas secilmisse kapinin yazdigi gibi Elyra'ya doner (tek oda, tek yoldas).
    /// </summary>
    public static void CommitDoor(CompanionRunState run)
    {
        if (run != null) run.pendingCall = NpcIds.Elyra;
    }

    /// <summary>
    /// Baslayan oda Elyra'nin evi mi: kararli kimlik (varlik adi), kosunun bu odayi gorev kapisindan sectigi (isDetourRoom)
    /// ve odanin sirasi gorev yuvasi. Ucu birlikte olmadan oda, ayni varlik baska yoldan kurulsa bile ev sayilmaz.
    /// </summary>
    public static bool IsHomeRoom(string roomAsset, bool isDetourRoom, int roomIndex, int detourIndex)
    {
        return roomAsset == RoomAsset && isDetourRoom && detourIndex >= 1 && roomIndex == detourIndex;
    }
}
