using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public enum GameState
    {
        Menu,
        Gameplay,
        Paused,
        GameOver
    }

    private GameState baseState = GameState.Gameplay;

    /// <summary>
    /// Oyunun durumu. Paused YAZILMAZ: bir ekran GamePause'u tuttugu surece okunur, birakinca asil durum (Menu, Gameplay)
    /// kendiliginden geri gelir. GameOver duraklatmayla ortulmez.
    /// </summary>
    public GameState CurrentState => baseState != GameState.GameOver && GamePause.IsPaused ? GameState.Paused : baseState;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this); // Sadece scripti sil, objeyi silme
            return;
        }
        Instance = this;
        if (transform.parent != null)
            transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
    }

    public void SetState(GameState newState)
    {
        if (newState == GameState.Paused)
        {
            Debug.LogError("GameManager: Paused dogrudan yazilamaz; GamePause.Hold kullan.");
            return;
        }
        baseState = newState;
        if (!GamePause.IsPaused) Time.timeScale = 1f;
    }
}
