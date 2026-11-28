using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

/// <summary>
/// Duraklatma: Esc (ya da atanmis ek tus) oyunu durdurur ve temali duraklatma panelini (TempoPausePanel) acar.
/// Panel calisma aninda kurulur; sahnede panel nesnesi gerekmez.
/// </summary>
public class PauseManager : MonoBehaviour
{
    public static PauseManager Instance { get; private set; }

    /// <summary>Duraklatma menusu ya da ayarlari acik mi (GameStateGuard okur).</summary>
    public bool IsMenuOpen => TempoPausePanel.Instance != null && TempoPausePanel.Instance.IsOpen;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this); // Sadece scripti sil, objeyi silme (baska scriptler de bu objede olabilir)
            return;
        }
        Instance = this;

        // Bagimsiz objeyse (Hub'daki gibi) sahneler arasi yasat.
        if (transform.parent != null)
            transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
    }

    private void Update()
    {
        if (Keyboard.current == null) return;
        if (Keyboard.current.escapeKey.wasPressedThisFrame || TempoKeybinds.WasPressed(TempoKeybinds.ExtraKey.PauseAlt))
            TogglePause();
    }

    private KalipDefteriPanel kalipPanel;
    private bool kalipWasOpenLastFrame;

    // KalipDefteriPanel'de statik "bu karede kapandi" bayragi yok; Update sirasi belirsiz oldugundan
    // panelin onceki karenin sonunda acik olup Esc'ye basildiysa o Esc'yi paneli kapatmis sayariz.
    private void LateUpdate()
    {
        if (kalipPanel == null) kalipPanel = FindAnyObjectByType<KalipDefteriPanel>();
        kalipWasOpenLastFrame = kalipPanel != null && kalipPanel.IsOpen;
    }

    private bool KalipClosedByEscapeThisFrame()
    {
        return kalipWasOpenLastFrame && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
    }

    public void TogglePause()
    {
        // Eger baska bir panel aciksa (Shop, Blacksmith, StatsPanel) pause'a girme
        if (IsAnyOverlayPanelOpen()) return;
        // Ayarlar paneli Esc'yi kendisi kapatir; ayni karede oyunu da surdurmesin.
        if (TempoSettingsPanel.ClosedThisFrame || (TempoPausePanel.Instance != null && TempoPausePanel.Instance.IsSettingsOpen)) return;
        // Nabiz Odasi ve Kalip Defteri Esc ile kapaninca ayni karede duraklatma acilmasin.
        if (NabizOdasiPanel.ClosedThisFrame || KalipClosedByEscapeThisFrame()) return;

        bool isPaused = GameManager.Instance != null
            ? GameManager.Instance.CurrentState == GameManager.GameState.Paused
            : Time.timeScale == 0f; // GameManager yoksa TimeScale ile kontrol

        if (isPaused) ResumeGame();
        else PauseGame();
    }

    /// <summary>
    /// Shop, Blacksmith veya StatsPanel gibi overlay panellerden biri acik mi?
    /// </summary>
    private bool IsAnyOverlayPanelOpen()
    {
        if (ModalUIManager.HasOpenModal)
            return true;

        StatsPanel sp = FindAnyObjectByType<StatsPanel>();
        if (sp != null && sp.statsPanel != null && sp.statsPanel.activeSelf)
            return true;

        SkillTreePanelUI skillTree = FindAnyObjectByType<SkillTreePanelUI>();
        if (skillTree != null && skillTree.IsOpen)
            return true;

        return false;
    }

    public void PauseGame()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.SetState(GameManager.GameState.Paused);
        else
            Time.timeScale = 0f;

        TempoPausePanel.EnsureInstance().Show();
    }

    public void ResumeGame()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.SetState(GameManager.GameState.Gameplay);
        else
            Time.timeScale = 1f;

        if (TempoPausePanel.Instance != null)
            TempoPausePanel.Instance.Hide();
    }

    public void QuitToMainMenu()
    {
        if (TempoPausePanel.Instance != null) TempoPausePanel.Instance.Hide();
        bool runAlreadyLost = GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.GameOver;
        if (GameManager.Instance != null) GameManager.Instance.SetState(GameManager.GameState.Gameplay);
        Time.timeScale = 1f; // Ana menuye donerken zamani duzelt

        // Gameplay sahnesinde (run suruyorken) ana menuye donmek run'i terk etmektir: ganimet yatirilir ve kayit yazilir,
        // gun ilerlemez, run istatistigine sayilmaz. Run zaten bittiyse (korumali) EndRun yeniden islem yapmaz.
        if (EconomyManager.Instance != null && RoomManager.Instance != null)
        {
            // Oyuncu olduyse (oyun sonu ekrani gelmeden cikildiysa) bu terk degil olumdur: gun ilerler.
            bool completed = RunManager.Instance != null && RunManager.Instance.IsRunComplete();
            EconomyManager.Instance.EndRun(completed, !runAlreadyLost && !completed);
        }

        if (RunManager.Instance != null)
            RunManager.Instance.ResetRunData();

        SceneManager.LoadScene("MainMenu");
    }
}
