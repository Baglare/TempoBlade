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

    // Bu run'da kalici envantere tasinan esyalarin goruntusu (run sonu raporu okur). Run-yerel: kayda yazilmaz,
    // yeni run baslarken (ResetRunEndGuard / ResetRunGold) sifirlanir.
    private readonly InventoryState runLootSnapshot = new InventoryState();

    /// <summary>
    /// Biten run'in ganimeti: run envanteri bosalmadan hemen once alinan kesin goruntu (bitisten sonra gec dusen esya
    /// ikinci EndRun cagrisinda eklenir). Yalniz okunur; degistirme.
    /// </summary>
    public InventoryState RunLootSnapshot => runLootSnapshot;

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
    /// RunEndRules.Apply, OnRunEnded, tek son Save. Arada diske yazilmaz: bitis ya butunuyle kaydedilir ya hic
    /// (yarida kesilirse altin yatmis ama gun/istatistik islenmemis bir kayit kalmaz).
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
            DepositRunInventory(true);
            return;
        }

        RunResourceBankService.DepositAllToPersistent(false); // kayit asagida, bitisin butunuyle birlikte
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

        DepositRunInventory(false);

        // Run istatistikleri: terk edilen run oynanmis sayilmaz.
        if (!abandoned)
        {
            data.totalRunsPlayed++;
            // Olumde icinde olunan oda dahildir (+1); tamamlanan run'da son oda zaten temizlenenlerin icindedir.
            int reachedRoom = RunEndRules.RoomReached(roomsCleared, completed);
            if (reachedRoom > data.bestRoomReached)
                data.bestRoomReached = reachedRoom;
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

    // Run envanterini kalici envantere tasir; bosalmadan once tasinacaklari rapor goruntusune isler.
    private void DepositRunInventory(bool save)
    {
        // Tasima yapilamayacaksa (kalici envanter yok) run envanteri bosalmaz; goruntu de alinmaz ki sonraki cagri iki kez saymasin.
        if (InventoryService.Persistent != null)
            RunEndRules.CaptureRunLoot(runLootSnapshot, InventoryService.Run);
        InventoryService.DepositRun(save);
    }

    /// <summary>Yeni run baslarken bitis korumasini sifirlar (ResetRunGold ve RunManager.ResetRunData cagirir).</summary>
    public void ResetRunEndGuard()
    {
        runDepositCommitted = false;
        runLootSnapshot.Clear(); // onceki run'in rapor goruntusu yeni run'a tasinmaz
    }

    /// <summary>
    /// Yeni run baslarken gecici altini sifirla.
    /// RetryRun veya yeni bir run baslayinca cagirilir.
    /// </summary>
    public void ResetRunGold()
    {
        RunResourceBankService.ResetBank();
        runGold = 0;
        ResetRunEndGuard();
    }
}
