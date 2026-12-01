using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ayni anda tek buyuk pencere (modal). Yalniz hangi pencerenin acik oldugunu bilir; oyunu GamePause uzerinden durdurur,
/// eski durumu ya da hizi saklamaz. Sahne degisir ya da pencere yok olursa kilit kendiliginden birakilir.
/// </summary>
public class ModalUIManager : MonoBehaviour
{
    public static ModalUIManager Instance
    {
        get
        {
            if (_instance == null)
                EnsureInstance();

            return _instance;
        }
    }

    public static bool HasOpenModal => _instance != null && _instance.IsHeld();
    public static string CurrentModalId => HasOpenModal ? _instance.currentModalId : string.Empty;

    /// <summary>Pencere bu kimlikle aciksa kapatir. Ornek yoksa kurmaz (OnDisable ve cikista guvenli).</summary>
    public static void Release(string modalId)
    {
        if (_instance != null) _instance.CloseModal(modalId);
    }

    private static ModalUIManager _instance;

    private bool hasOpenModal;
    private string currentModalId = string.Empty;
    private GameObject currentPanelRoot;

    private static void EnsureInstance()
    {
        if (_instance != null)
            return;

        _instance = FindFirstObjectByType<ModalUIManager>();
        if (_instance != null)
            return;

        GameObject go = new GameObject("ModalUIManager");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<ModalUIManager>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (_instance == this) _instance = null;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) Clear();
    }

    // Pencerenin nesnesi yok olduysa kilit tasinmaz.
    private bool IsHeld()
    {
        if (hasOpenModal && currentPanelRoot == null) Clear();
        return hasOpenModal;
    }

    private void Clear()
    {
        hasOpenModal = false;
        currentModalId = string.Empty;
        currentPanelRoot = null;
        GamePause.Release(this);
    }

    public bool TryOpenModal(string modalId, GameObject panelRoot)
    {
        if (string.IsNullOrWhiteSpace(modalId) || panelRoot == null)
            return false;

        // Olum ekraninda arkada pencere acilmaz.
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.GameOver)
            return false;

        if (IsHeld())
        {
            return currentModalId == modalId && currentPanelRoot == panelRoot;
        }

        hasOpenModal = true;
        currentModalId = modalId;
        currentPanelRoot = panelRoot;
        GamePause.Hold(this);
        return true;
    }

    public void CloseModal(string modalId)
    {
        if (hasOpenModal && currentModalId == modalId)
            Clear();
    }
}
