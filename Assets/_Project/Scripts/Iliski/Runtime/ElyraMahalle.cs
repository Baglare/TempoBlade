using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// K35 calisma katmani: Elyra'nin mahallesi (kurallar ElyraMahalleRules'ta, saf). Dort temas noktasi:
///  - RoomManager kapilari dagittiktan sonra OfferDoor: gorev yuvasindaysa ve kosul tutuyorsa son kapi isaretlenir. Kapinin
///    teklifi, odulu ve Muhurdar zarlari degismez; karar zarsizdir.
///  - RewardDoor.UseDoor -> OnDoorChosen: isaretli kapidan gecildiyse RunManager o sirada planli oda yerine gorev odasini
///    oynatir ve Elyra siradaki odaya cagrilir (hak oda baslarken her cagri gibi harcanir).
///  - CompanionField oda baslarken IsHomeRoom'a sorar; evse dekoru kurar ve oda kapaninca IliskiDirector.OnRoomCleared'a
///    isNareHomeRoom = true verir. Bayrak orada, Elyra ayaktaysa ve gorev adimi uygunsa bir kez yazilir.
///  - Kapinin ustunde okunur isaret (ElyraMahalleIsareti, OnGUI).
/// Oda ve dekor verisi Resources/Iliski altindadir (Editor: TempoBlade/Iliski/Elyra'nin Mahallesi Odasini Kur).
/// </summary>
public static class ElyraMahalle
{
    /// <summary>Bu odada isaretlenen gorev kapisi (yoksa null).</summary>
    public static RewardDoor OfferedDoor { get; private set; }
    /// <summary>Son kapi kararinin engeli (None = kapi cikti); test ve rapor icin.</summary>
    public static ElyraMahalleRules.Block LastBlock { get; private set; } = ElyraMahalleRules.Block.NoQuest;
    public static int LastSlot { get; private set; } = -1;
    /// <summary>Son kapi kararindaki kapilar (test yeniden degerlendirmek icin).</summary>
    public static RewardDoor[] LastDoors { get; private set; }
    /// <summary>Bu odanin dekoru (yoksa null; sahneyle birlikte yok olur).</summary>
    public static GameObject Decor { get; private set; }
    /// <summary>Olay izi (test): "kapi:4", "engel:NoCall", "secildi:4", "ev:4", "dekor", "dekor:yok".</summary>
    public static readonly List<string> Events = new List<string>();

    private static RoomSO room;
    private static bool roomLoaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        OfferedDoor = null;
        LastBlock = ElyraMahalleRules.Block.NoQuest;
        LastSlot = -1;
        LastDoors = null;
        Decor = null;
        Events.Clear();
        room = null;
        roomLoaded = false;
    }

    /// <summary>Gorev odasinin verisi (Resources/Iliski/Room_ElyraMahalle).</summary>
    public static RoomSO Room
    {
        get
        {
            if (!roomLoaded)
            {
                room = Resources.Load<RoomSO>(ElyraMahalleRules.ResourcePath);
                roomLoaded = true;
                if (room == null) Debug.LogWarning("[Iliski] K35 gorev odasi yok: Resources/" + ElyraMahalleRules.ResourcePath
                    + " (TempoBlade/Iliski/Elyra'nin Mahallesi Odasini Kur).");
            }
            return room;
        }
    }

    /// <summary>Bu kosunun gorev yuvasi: ortak bolumun (roomSequence) oda turlerinden.</summary>
    public static int Slot(RunManager run)
    {
        if (run == null || run.roomSequence == null) return -1;
        var kinds = new List<RunRoomKind>(run.roomSequence.Count);
        foreach (RoomSO r in run.roomSequence) kinds.Add(KindOf(r));
        return ElyraMahalleRules.PickSlot(kinds);
    }

    /// <summary>Dalgasi olmayan oda savas odasi sayilmaz (yoldas karti da savas odasi bekler).</summary>
    private static RunRoomKind KindOf(RoomSO r)
    {
        if (r == null) return RunRoomKind.Boss;
        RunRoomKind k = RunLayout.KindOf((int)r.encounterType, r.isBossRoom);
        if (k == RunRoomKind.Combat && (r.waves == null || r.waves.Count == 0)) return RunRoomKind.Boss;
        return k;
    }

    private static ElyraMahalleRules.Block Evaluate(int doorCount, out int slot)
    {
        RunManager run = RunManager.Instance;
        slot = Slot(run);
        int next = run != null ? run.roomsCleared : -1;
        RoomSO planned = run != null && run.roomSequence != null && next >= 0 && next < run.roomSequence.Count ? run.roomSequence[next] : null;
        ElyraMahalleRules.Block b = ElyraMahalleRules.DoorBlock(IliskiService.Data, IliskiService.DayIndex, IliskiService.Run,
            next, slot, KindOf(planned), doorCount);
        if (b == ElyraMahalleRules.Block.None && Room == null) b = ElyraMahalleRules.Block.NoRoomData;
        return b;
    }

    /// <summary>Kapilar dagitildi (RoomManager): gorev kapisi cikar mi. Test ayni kapilarla yeniden cagirabilir.</summary>
    public static void OfferDoor(RewardDoor[] doors)
    {
        OfferedDoor = null;
        LastDoors = doors;
        var open = new List<RewardDoor>();
        if (doors != null)
            foreach (RewardDoor d in doors)
                if (d != null && d.State == RewardDoor.DoorState.Unlocked) open.Add(d);
        ElyraMahalleRules.Block b = Evaluate(open.Count, out int slot);
        LastBlock = b;
        LastSlot = slot;
        if (b != ElyraMahalleRules.Block.None)
        {
            if (b != ElyraMahalleRules.Block.NoQuest && b != ElyraMahalleRules.Block.Done && b != ElyraMahalleRules.Block.WrongSlot)
                Events.Add("engel:" + b);
            return;
        }
        RewardDoor door = open[ElyraMahalleRules.QuestDoorIndex(open.Count)];
        OfferedDoor = door;
        if (door.GetComponent<ElyraMahalleIsareti>() == null) door.gameObject.AddComponent<ElyraMahalleIsareti>();
        Events.Add("kapi:" + slot);
    }

    /// <summary>Kapi secildi (RewardDoor.UseDoor). Gorev kapisiysa sapma yazilir ve Elyra cagrilir; true doner.</summary>
    public static bool OnDoorChosen(RewardDoor door)
    {
        if (door == null || door != OfferedDoor) return false;
        OfferedDoor = null;
        RunManager run = RunManager.Instance;
        // Kapi acildiktan sonra kosul bozulduysa (ornegin hak baska yoldan harcandi) normal kapi gibi davranir.
        ElyraMahalleRules.Block b = Evaluate(ElyraMahalleRules.MinDoors, out int slot);
        if (b != ElyraMahalleRules.Block.None || run == null)
        {
            Events.Add("secim:gecersiz:" + b);
            return false;
        }
        run.SetDetour(slot, Room);
        if (run.DetourRoom != Room) { Events.Add("secim:sapmaYazilamadi"); return false; }
        ElyraMahalleRules.CommitDoor(IliskiService.Run);
        Events.Add("secildi:" + slot);
        return true;
    }

    /// <summary>Baslayan oda Elyra'nin evi mi (CompanionField oda basinda sorar; roomsCleared henuz artmamistir).</summary>
    public static bool IsHomeRoom(RoomSO current)
    {
        RunManager run = RunManager.Instance;
        if (run == null || current == null) return false;
        return ElyraMahalleRules.IsHomeRoom(current.name, current == run.DetourRoom, run.roomsCleared, run.DetourIndex);
    }

    /// <summary>Evin dekoru (yalniz gorunum: carpismasiz). Oda sahnesine kurulur, sahneyle birlikte yok olur.</summary>
    public static GameObject Dress(Scene scene)
    {
        if (Decor != null) return Decor;
        GameObject prefab = Resources.Load<GameObject>(ElyraMahalleRules.DecorResourcePath);
        if (prefab == null)
        {
            Debug.LogWarning("[Iliski] K35 dekor yok: Resources/" + ElyraMahalleRules.DecorResourcePath);
            Events.Add("dekor:yok");
            return null;
        }
        GameObject go = Object.Instantiate(prefab);
        go.name = "ElyraMahalleDekor";
        if (scene.IsValid() && go.scene != scene) SceneManager.MoveGameObjectToScene(go, scene);
        AstralEnvironment.ApplyPose(go.transform); // ortam kokuyle ayni egim (Astral ve eski gorunumde ayni)
        int layer = Iso3DBackgroundCamera.LayerIndex;
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            if (layer >= 0) t.gameObject.layer = layer;
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (Collider2D c in go.GetComponentsInChildren<Collider2D>(true)) c.enabled = false;
        Decor = go;
        Events.Add("dekor");
        return go;
    }
}
