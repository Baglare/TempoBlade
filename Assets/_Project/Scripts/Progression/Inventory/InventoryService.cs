using System;

/// <summary>
/// Envanter erisimi. Kalici envanter SaveManager'da, run envanteri RunManager'da durur; run envanteri run sonunda
/// (EconomyManager.EndRun) kalici envantere aktarilir. Run bitmeden olunce de aktarilir (Olu bir run'in ganimeti kalir).
/// </summary>
public static class InventoryService
{
    /// <summary>Bir esya kazanildi: (kimlik, adet, run envanterine mi gitti).</summary>
    public static event Action<string, int, bool> OnItemGained;

    public static InventoryState Persistent
    {
        get
        {
            if (SaveManager.Instance == null || SaveManager.Instance.data == null)
                return null;
            return SaveManager.Instance.data.inventory;
        }
    }

    public static InventoryState Run
    {
        get { return RunManager.Instance != null ? RunManager.Instance.runInventory : null; }
    }

    /// <summary>Kalici envanterdeki adet.</summary>
    public static int GetCount(string id)
    {
        InventoryState inv = Persistent;
        return inv != null ? inv.GetCount(id) : 0;
    }

    /// <summary>Kalici + run envanterindeki toplam adet.</summary>
    public static int GetTotalCount(string id)
    {
        InventoryState run = Run;
        return GetCount(id) + (run != null ? run.GetCount(id) : 0);
    }

    /// <summary>Anahtar esya (benzersiz) sahipligi: kalici ya da run envanterinde en az bir tane.</summary>
    public static bool HasKey(string id)
    {
        return GetTotalCount(id) > 0;
    }

    public static void AddPersistent(string id, int n, bool save = true)
    {
        if (string.IsNullOrEmpty(id) || n <= 0) return;
        InventoryState inv = Persistent;
        if (inv == null) return;

        inv.Add(id, n);
        OnItemGained?.Invoke(id, n, false);
        if (save && SaveManager.Instance != null)
            SaveManager.Instance.Save();
    }

    /// <summary>Kalici envanterden harcar (run envanterine dokunmaz). Yetersizse false ve hicbir sey degismez.</summary>
    public static bool TrySpend(string id, int n, bool save = true)
    {
        if (n <= 0) return true;
        InventoryState inv = Persistent;
        if (inv == null || !inv.TryRemove(id, n)) return false;

        if (save && SaveManager.Instance != null)
            SaveManager.Instance.Save();
        return true;
    }

    /// <summary>Run envanterine ekler; RunManager yoksa (Hub, test) dogrudan kalici envantere gider.</summary>
    public static void AddToRun(string id, int n)
    {
        if (string.IsNullOrEmpty(id) || n <= 0) return;
        InventoryState run = Run;
        if (run == null)
        {
            AddPersistent(id, n, true);
            return;
        }

        run.Add(id, n);
        OnItemGained?.Invoke(id, n, true);
    }

    /// <summary>Run envanterini kalici envantere katar ve run envanterini bosaltir.</summary>
    public static void DepositRun(bool save)
    {
        InventoryState run = Run;
        InventoryState persistent = Persistent;
        if (run == null || persistent == null || run.IsEmpty)
            return;

        persistent.MergeFrom(run);
        run.Clear();
        if (save && SaveManager.Instance != null)
            SaveManager.Instance.Save();
    }
}
