using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuManager : MonoBehaviour
{
    [Header("Menu Navigation Settings")]
    [Tooltip("Hub sahnesinin adi (oyuncu buraya yonlendirilir)")]
    public string hubSceneName = "Hub";

    [Header("UI Panels")]
    public GameObject howToPlayPanel;

    private void Start()
    {
        if (howToPlayPanel != null) howToPlayPanel.SetActive(false);

        // Eger GameManager varsa durumunu Menu olarak guncelle
        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Menu)
        {
            GameManager.Instance.SetState(GameManager.GameState.Menu);
        }
    }

    /// <summary>
    /// "Play" veya "Start" butonuna tıklandığında çalışır.
    /// </summary>
    public void StartGame()
    {
        if (RunManager.Instance != null)
        {
            RunManager.Instance.ResetRunData();
        }

        if (EconomyManager.Instance != null)
        {
            EconomyManager.Instance.ResetRunGold();
        }

        string targetScene = hubSceneName;

        if (SceneTransitionManager.Instance != null)
        {
            SceneTransitionManager.Instance.FadeOut(() =>
            {
                SceneManager.LoadScene(targetScene);
            });
        }
        else
        {
            SceneManager.LoadScene(targetScene);
        }
    }

    /// <summary>
    /// "Ayarlar" butonu: temali Ayarlar panelini acar/kapatir.
    /// </summary>
    public void ToggleSettings()
    {
        TempoSettingsPanel.Toggle(GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>());
    }

    /// <summary>
    /// "Nasıl Oynanır" butonuna tıklandığında çalışır.
    /// </summary>
    public void ToggleHowToPlay()
    {
        if (howToPlayPanel == null)
        {
            Debug.LogWarning("MainMenuManager: How To Play Panel is not assigned in the Inspector.");
            return;
        }
        
        if (howToPlayPanel.activeSelf)
        {
            CloseHowToPlay();
            return;
        }
        // Metin sahneye sabit yazilmaz: atanmis tuslardan kurulur (Ayarlar > Kontroller'de degisince dogru kalir).
        TMPro.TMP_Text text = howToPlayPanel.GetComponentsInChildren<TMPro.TMP_Text>(true).FirstOrDefault(x => x.name == "HowToPlayText");
        if (text != null) text.text = TempoKeybinds.ControlsSummary(true);
        howToPlayPanel.SetActive(true);
        EscapeRouter.Push(this, CloseHowToPlay);
    }
    
    /// <summary>
    /// Nasıl Oynanır panelini dogrudan kapatmak icin kullanilir ("X" veya "Kapat" butonu)
    /// </summary>
    public void CloseHowToPlay()
    {
        EscapeRouter.Pop(this);
        if (howToPlayPanel != null)
        {
            howToPlayPanel.SetActive(false);
        }
    }

    /// <summary>
    /// "Quit" butonuna tıklandığında çalışır.
    /// </summary>
    public void QuitGame()
    {
        
        #if UNITY_EDITOR
            // Editor'de test ederken calisir
            UnityEditor.EditorApplication.isPlaying = false;
        #else
            // Build alinmis gercek oyunda calisir
            Application.Quit();
        #endif
    }
}
