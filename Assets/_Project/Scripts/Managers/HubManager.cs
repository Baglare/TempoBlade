using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Hub (Guvenli Alan) sahnesinin yonetici scripti.
/// Oyuncu buradan fiziksel objelere yaklasip (HubInteractable) etkilesime girer.
/// Dukkan ve demirci acikken oyun durur, oyuncunun hareketi kilitlenir.
/// </summary>
public class HubManager : MonoBehaviour
{
    public static HubManager Instance { get; private set; }

    [Header("Scene Settings")]
    [Tooltip("Oyuncuyu gonderecegin ilk gameplay sahnesi")]
    public string gameplaySceneName = "Gameplay";

    [Header("UI References")]
    [Tooltip("Dukkan / Yukseltme panelini buraya surekle (ShopUI Canvas)")]
    public GameObject shopPanel;

    [Tooltip("Demirci panelini buraya surekle (BlacksmithUI Canvas)")]
    public GameObject blacksmithPanel;

    private int lastUiToggleFrame = -1;

    /// <summary>
    /// Baslatmadan once kisa bir gecis (yalniz editor gorunumu AstralHub: donmus an cozulur). true donerse devam cagrisini
    /// kendisi yapar; false ya da bos ise baslatma hemen olur. Build'de hic atanmaz.
    /// </summary>
    public static System.Func<System.Action, bool> RunStartHook;
    private bool runPending;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        HubRuntimeWallBuilder.EnsureWalls(transform);

        // Hub'a girince oyun durumunu guncelle
        if (GameManager.Instance != null)
            GameManager.Instance.SetState(GameManager.GameState.Menu);

        // Dukkan panelini baslangicta kapat
        if (shopPanel != null)
            shopPanel.SetActive(false);

        if (blacksmithPanel != null)
            blacksmithPanel.SetActive(false);
    }

    // ===================== SAHNE GECISLERI =====================

    /// <summary>
    /// Zindana gonder (HubInteractable -> StartRun tetikler).
    /// </summary>
    public void StartRun()
    {
        if (runPending) return; // gecis suruyor: ikinci basis ayni baslatmayi bekler
        if (RunStartHook != null)
        {
            runPending = true;
            CloseShop();
            if (RunStartHook(() => { runPending = false; BeginRun(); })) return;
            runPending = false;
        }
        BeginRun();
    }

    private void BeginRun()
    {
        // Once dukkan aciksa kapat
        CloseShop();

        if (RunManager.Instance != null)
            RunManager.Instance.ResetRunData();

        if (EconomyManager.Instance != null)
            EconomyManager.Instance.ResetRunGold();

        if (GameManager.Instance != null)
            GameManager.Instance.SetState(GameManager.GameState.Gameplay);

        if (SceneTransitionManager.Instance != null)
        {
            SceneTransitionManager.Instance.FadeOut(() =>
            {
                SceneManager.LoadScene(gameplaySceneName);
            });
        }
        else
        {
            SceneManager.LoadScene(gameplaySceneName);
        }
    }

    /// <summary>
    /// Ana menuye don.
    /// </summary>
    public void GoToMainMenu()
    {
        CloseShop();
        SceneManager.LoadScene("MainMenu");
    }

    // ===================== DÜKKAN =====================

    private ShopUI Shop => shopPanel != null ? shopPanel.GetComponentInChildren<ShopUI>(true) : null;

    public void OpenShop()
    {
        ShopUI shop = Shop;
        if (shop == null || lastUiToggleFrame == Time.frameCount) return;
        lastUiToggleFrame = Time.frameCount;
        shopPanel.SetActive(true);
        shop.OpenPanel();
        if (!shop.IsOpen) shopPanel.SetActive(false); // baska pencere acik: kilitsiz gorunur kalmasin
    }

    public void CloseShop()
    {
        ShopUI shop = Shop;
        if (shop == null || !shop.IsOpen || lastUiToggleFrame == Time.frameCount) return;
        lastUiToggleFrame = Time.frameCount;
        shop.CloseShop();
    }

    public void ToggleShop()
    {
        if (Shop != null && Shop.IsOpen) CloseShop();
        else OpenShop();
    }

    // ===================== DEMİRCİ =====================

    // Alan tuvali gosterir; asil panel (BlacksmithUI) onun altindadir.
    private BlacksmithUI Blacksmith => blacksmithPanel != null ? blacksmithPanel.GetComponentInChildren<BlacksmithUI>(true) : null;

    public void OpenBlacksmith()
    {
        BlacksmithUI blacksmith = Blacksmith;
        if (blacksmith == null || lastUiToggleFrame == Time.frameCount) return;
        lastUiToggleFrame = Time.frameCount;
        blacksmithPanel.SetActive(true);
        blacksmith.OpenPanel();
        if (!blacksmith.IsOpen) blacksmithPanel.SetActive(false);
    }

    public void CloseBlacksmith()
    {
        BlacksmithUI blacksmith = Blacksmith;
        if (blacksmith == null || !blacksmith.IsOpen || lastUiToggleFrame == Time.frameCount) return;
        lastUiToggleFrame = Time.frameCount;
        blacksmith.CloseBlacksmith();
    }

    public void ToggleBlacksmith()
    {
        if (Blacksmith != null && Blacksmith.IsOpen) CloseBlacksmith();
        else OpenBlacksmith();
    }
}
