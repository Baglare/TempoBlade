using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Run sonunun tek sahibi (olum ve zafer). Kisa bir bekleyisten sonra run'i bitirir, oyunu durdurur ve tek run sonu
/// ekranini (SavasinYankilariPanel) acar; ekranin dugmeleri RetryRun ve GoToMainMenu'yu cagirir. Kendi arayuzu yoktur.
/// Kalici yonetici nesnesindedir: sonraki odalarin kopyalari kendini siler, sahne degisirse bekleyen ekran iptal olur.
/// </summary>
public class GameOverManager : MonoBehaviour
{
    public static GameOverManager Instance { get; private set; }

    public string mainMenuSceneName = "MainMenu";
    public string hubSceneName = "Hub";
    [Tooltip("Olum ani ile run sonu ekrani arasindaki gercek sure (sn).")]
    public float gameOverScreenDelay = 2f;

    private bool handled;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this); // yalniz bilesen: nesnede baska yoneticiler de var
            return;
        }
        Instance = this;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (Instance == this) Instance = null;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        StopAllCoroutines();
        handled = false;
    }

    private void Update()
    {
        if (handled || GameManager.Instance == null || GameManager.Instance.CurrentState != GameManager.GameState.GameOver) return;
        handled = true;
        StartCoroutine(EndRunAfterDelay());
    }

    private IEnumerator EndRunAfterDelay()
    {
        if (gameOverScreenDelay > 0f)
            yield return new WaitForSecondsRealtime(gameOverScreenDelay);

        bool completed = RunManager.Instance != null && RunManager.Instance.IsRunComplete();
        if (EconomyManager.Instance != null)
            EconomyManager.Instance.EndRun(completed, false);

        GamePause.Hold(this);
        // Ekran hicbir bicimde kurulamazsa oyuncu donmus oyunda kalmasin.
        if (!SavasinYankilariPanel.ShowRunEnd(this, completed))
            RetryRun();
    }

    /// <summary>"Hub'a dön": run verilerini sifirlar ve Hub'a gider.</summary>
    public void RetryRun() => Leave(hubSceneName, GameManager.GameState.Gameplay);

    /// <summary>"Ana menü".</summary>
    public void GoToMainMenu() => Leave(mainMenuSceneName, GameManager.GameState.Menu);

    private void Leave(string sceneName, GameManager.GameState state)
    {
        StopAllCoroutines();
        GamePause.Release(this);
        if (RunManager.Instance != null)
            RunManager.Instance.ResetRunData();
        if (EconomyManager.Instance != null)
            EconomyManager.Instance.ResetRunGold();
        if (GameManager.Instance != null)
            GameManager.Instance.SetState(state);
        SceneManager.LoadScene(sceneName);
    }
}
