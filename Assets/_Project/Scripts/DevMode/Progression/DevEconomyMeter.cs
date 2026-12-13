#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using UnityEngine;

/// <summary>
/// Olculen kosu ekonomisi (S05): her karede kosu bankasini ve run envanterini okur, oda degisince DevEconomyLedger'a
/// yeni oda acar. Yalniz okur; normal oyunda da (inceleme) calisir. Degerleri degistirmez.
/// Oda kimligi: RoomManager ornegi + odanin verisi + roomsCleared (Gameplay her oda icin yeniden yuklenir).
/// </summary>
public static class DevEconomyMeter
{
    public static readonly DevEconomyLedger Ledger = new DevEconomyLedger(DevProgress.ResourceTypes.Length);
    private static string lastKey = "";
    private static int[] buf;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Ledger.Reset(); lastKey = ""; buf = null; }

    public static void Tick()
    {
        RunManager run = RunManager.Instance;
        if (run == null) return;
        int[] bank = Snapshot(run, out int items);
        RoomManager rm = RoomManager.Instance;
        if (rm == null || rm.currentRoomData == null || !rm.isRoomActive && Ledger.Current == null)
        {
            Ledger.Sample(bank, items);
            return;
        }
        string key = rm.GetEntityId() + "|" + rm.currentRoomData.name + "|" + run.roomsCleared;
        // Oda temizlenince roomsCleared artar: ayni oda ornegi ve verisi icin yeni oda sayilmaz.
        string roomKey = rm.GetEntityId() + "|" + rm.currentRoomData.name;
        if (!lastKey.StartsWith(roomKey + "|", System.StringComparison.Ordinal))
        {
            Ledger.BeginRoom(run.roomsCleared, rm.currentRoomData.name, rm.currentRoomData.isBossRoom, bank, items);
            lastKey = key;
        }
        else Ledger.Sample(bank, items);
    }

    private static int[] Snapshot(RunManager run, out int items)
    {
        int n = DevProgress.ResourceTypes.Length;
        if (buf == null || buf.Length != n) buf = new int[n];
        RunResourceBankState bank = run.GetRunResourceBank();
        for (int i = 0; i < n; i++) buf[i] = bank.GetAmount(DevProgress.ResourceTypes[i]);
        items = 0;
        InventoryState inv = run.runInventory;
        if (inv != null && inv.entries != null)
            foreach (InventoryEntry e in inv.entries) if (e != null) items += e.count;
        return buf;
    }
}
#endif
