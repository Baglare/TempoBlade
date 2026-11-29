using UnityEngine;

/// <summary>
/// Run icinde kazanilan gecici altini yonetir.
/// Oyuncu oldugunde (Game Over) bu "run altını" SaveManager aracılığıyla kalıcı altına cevirilir.
/// DontDestroyOnLoad Singleton.
/// </summary>
public class EconomyManager : MonoBehaviour
{
    public static EconomyManager Instance { get; private set; }

    [Header("Run Economy")]
    [Tooltip("Bu run boyunca kazanilan gecici altin miktari.")]
    public int runGold = 0;
    private bool runDepositCommitted = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
    }

    /// <summary>
    /// Dusman oldurmekten, oda temizlemekten veya odul kapidan gelen altin.
    /// </summary>
    public void AddRunGold(int amount)
    {
        RunResourceBankService.AddResource(ProgressionResourceType.Gold, amount);
        runGold = RunResourceBankService.GetAmount(ProgressionResourceType.Gold);

        // TODO: UI guncelleme (HUD'a altin sayaci eklendikten sonra)
    }

    /// <summary>
    /// Run sona erdi (olum, tamamlama ya da terk). Dinleyiciler kayiti hala degistirebilir; ardindan son bir Save yapilir.
    /// </summary>
    public static event System.Action<RunEndInfo> OnRunEnded;

    /// <summary>Bu run icin bitis islemi yapildi mi (yeni run baslayinca sifirlanir).</summary>
    public bool RunEndCommitted => runDepositCommitted;

    /// <summary>
    /// Run bitisinin TEK giris noktasi; run basina tam bir kez calisir (tekrar cagrilar yalniz geride kalan
    /// run ganimetini yatirir). Sira: altin/kaynak yatirma, run envanterini yatirma, istatistik (terk edilmediyse),
    /// RunEndRules.Apply, OnRunEnded, tek son Save.
    /// </summary>
    public void EndRun(bool completed, bool abandoned)
    {
        if (SaveManager.Instance == null)
        {
            Debug.LogWarning("[EconomyManager] SaveManager not found! Cannot end run.");
            return;
        }

        // Bitisten sonra gelen (ornegin gec dusen) altin/esya yine yatirilir ama bitis islemleri tekrarlanmaz.
        if (runDepositCommitted)
        {
            // Banka yeniden yatirilmaz: bitisten sonra eklenen kaynak bankanin "yatirildi" bayragini sifirlar ve
            // butun girdiler ikinci kez yatirilirdi. Gec dusen esya ise guvenle tasinir (envanter tasininca bosalir).
            InventoryService.DepositRun(true);
            return;
        }

        RunResourceBankService.DepositAllToPersistent();
        runGold = RunResourceBankService.GetAmount(ProgressionResourceType.Gold);

        // Hazne run'a aittir: rezerv ve beklemeleri bitiste temizlenir (sonraki run devralmaz).
        if (RunManager.Instance != null)
        {
            RunManager.Instance.runReserve.Clear();
            RunManager.Instance.runEdge.Clear(); // Yutucu ozleri de run'a aittir
        }

        runDepositCommitted = true;

        SaveData data = SaveManager.Instance.data;
        int roomsCleared = RunManager.Instance != null ? RunManager.Instance.roomsCleared : 0;

        InventoryService.DepositRun(false);

        // Run istatistikleri: terk edilen run oynanmis sayilmaz.
        if (!abandoned)
        {
            data.totalRunsPlayed++;
            int currentRoom = roomsCleared + 1; // +1: mevcut oda dahil
            if (currentRoom > data.bestRoomReached)
                data.bestRoomReached = currentRoom;
        }

        RunEndInfo info = new RunEndInfo
        {
            roomsCleared = roomsCleared,
            completed = completed,
            abandoned = abandoned
        };

        RunEndRules.Apply(data, info);

        try
        {
            OnRunEnded?.Invoke(info);
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
        }

        SaveManager.Instance.Save();
    }

    /// <summary>
    /// Oyuncu oldu veya boss'u yendi. Gecici run altinini kalici altina cevir.
    /// Eski giris noktasi: artik EndRun'a gider (run tamamlandiysa completed = true).
    /// </summary>
    public void DepositRunGold()
    {
        bool completed = RunManager.Instance != null && RunManager.Instance.IsRunComplete();
        EndRun(completed, false);
    }

    /// <summary>Yeni run baslarken bitis korumasini sifirlar (ResetRunGold ve RunManager.ResetRunData cagirir).</summary>
    public void ResetRunEndGuard()
    {
        runDepositCommitted = false;
    }

    /// <summary>
    /// Yeni run baslarken gecici altini sifirla.
    /// RetryRun veya yeni bir run baslayinca cagirilir.
    /// </summary>
    public void ResetRunGold()
    {
        RunResourceBankService.ResetBank();
        runGold = 0;
        runDepositCommitted = false;
    }
}
