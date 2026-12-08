using UnityEngine;

/// <summary>
/// Insan Kalbi run sayaclarini (RunManager.runHumanHeartEvents / runHumanHeartAwakened) run sonunda kalici kayda aktarir
/// ve oda gecislerinde halka konumunu (Head, dinlenmeler, ziyaret maskesi, tur, yon) tasir. Hafiza kosuya aittir: kosu
/// bitince (OnRunEnded) ve yeni kosu baslarken (RunManager.ResetRunData) silinir; yeni kosunun halkalari ileri yonde bastan
/// baslar (K18). EconomyManager.OnRunEnded kaydi son Save'den once degistirebilir.
/// </summary>
public static class PulseHeartCommit
{
    /// <summary>Oda gecisi icin halka konumu; imza (adimlar) degisirse (duzenleme) gecersizdir.</summary>
    public sealed class RingMemory
    {
        public string signature;
        public int head;
        public int[] rest;
        /// <summary>Son tam turdan beri gercekten ziyaret edilen yuvalar (ters yonde ilerlemis halka icin dogru tur sayimi).</summary>
        public int visited;
        public int laps;
        /// <summary>Adim yonu (+1 ileri, -1 geri; C15 Ters Nabiz). Kalp basina ayri; oda gecisinde korunur (K18).</summary>
        public int direction = 1;
    }

    private static readonly RingMemory[] memory = { new RingMemory(), new RingMemory() };

    public static RingMemory GetMemory(PulseHeart heart) => memory[(int)heart];

    public static void ClearMemory()
    {
        for (int i = 0; i < memory.Length; i++)
        {
            memory[i].signature = null;
            memory[i].head = 0;
            memory[i].rest = null;
            memory[i].visited = 0;
            memory[i].laps = 0;
            memory[i].direction = 1;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        ClearMemory();
        EconomyManager.OnRunEnded -= HandleRunEnded;
        EconomyManager.OnRunEnded += HandleRunEnded;
    }

    private static void HandleRunEnded(RunEndInfo info)
    {
        ClearMemory(); // yeni run halkayi bastan baslatir
        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        if (data == null) return;

        RunManager rm = RunManager.Instance;
        if (rm != null)
        {
            if (rm.runHumanHeartEvents > 0)
            {
                data.humanHeartEvents += rm.runHumanHeartEvents;
                rm.runHumanHeartEvents = 0;
            }
            if (rm.runHumanHeartAwakened)
            {
                data.humanHeartAwakened = true;
                rm.runHumanHeartAwakened = false;
            }
        }

        if (!data.humanHeartAwakened && data.humanHeartEvents >= PulseRingRules.HumanAwakenThreshold)
            data.humanHeartAwakened = true;
        PulseRingRules.EnsureHumanStarters(data);
    }
}
