using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Duraklatma: Esc (EscapeRouter yonlendirir) ya da atanmis ek tus oyunu durdurur ve temali duraklatma panelini (TempoPausePanel) acar.
/// Panel calisma aninda kurulur; sahnede panel nesnesi gerekmez.
/// </summary>
public class PauseManager : MonoBehaviour
{
    public static PauseManager Instance { get; private set; }

    /// <summary>Duraklatma menusu ya da ayarlari acik mi.</summary>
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

    private void OnEnable() => SceneManager.sceneLoaded += HandleSceneLoaded;

    private void OnDisable() => SceneManager.sceneLoaded -= HandleSceneLoaded;

    // Menu kalicidir: sahne degisince yeni sahnenin ustunde acik kalmasin.
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single && IsMenuOpen) ResumeGame();
    }

    private void Update()
    {
        if (TempoKeybinds.WasPressed(TempoKeybinds.ExtraKey.PauseAlt) && !EscapeRouter.HasOpenPanel)
            TogglePause();
    }

    public void TogglePause()
    {
        if (IsMenuOpen) ResumeGame();
        else if (CanPause()) PauseGame();
    }

    /// <summary>Ana menude, olumden sonra ya da baska bir ekran oyunu tutarken duraklatma menusu acilmaz.</summary>
    private static bool CanPause()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return false;
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.GameOver) return false;
        return !GamePause.IsPaused && !ModalUIManager.HasOpenModal && !SkillTreeManager.PanelOpen;
    }

    public void PauseGame()
    {
        GamePause.Hold(this);
        TempoPausePanel.EnsureInstance().Show();
    }

    public void ResumeGame()
    {
        if (TempoPausePanel.Instance != null)
            TempoPausePanel.Instance.Hide();
        GamePause.Release(this);
    }

    public void QuitToMainMenu()
    {
        ResumeGame();

        // Gameplay sahnesinde (run suruyorken) ana menuye donmek run'i terk etmektir: ganimet yatirilir ve kayit yazilir,
        // gun ilerlemez, run istatistigine sayilmaz. Olumden sonra duraklatma acilamadigi icin olum buraya hic gelmez.
        if (EconomyManager.Instance != null && RoomManager.Instance != null)
        {
            bool completed = RunManager.Instance != null && RunManager.Instance.IsRunComplete();
            EconomyManager.Instance.EndRun(completed, !completed);
        }

        if (RunManager.Instance != null)
            RunManager.Instance.ResetRunData();

        SceneManager.LoadScene("MainMenu");
    }
}
