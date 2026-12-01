using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Oyunu durduran ekranlarin TEK kaydi. Her ekran acilirken Hold, kapanirken Release cagirir; oyun, son ekran da birakinca
/// surer. Kimse eski durumu ya da hizi saklayip geri yuklemez: GameManager'in asil durumu (Menu, Gameplay, GameOver)
/// duraklatmayla degismez. Savas yavaslatmasi ayridir (HitStopManager; hiz 0 iken karismaz).
/// Yok olan sahibin kaydi kendiliginden duser, sahne degisince kayitlar temizlenir ve hiz 1'e doner: kilit takili kalamaz.
/// </summary>
public static class GamePause
{
    private static readonly List<Object> holders = new List<Object>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        holders.Clear();
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        holders.Clear();
        Time.timeScale = 1f;
    }

    /// <summary>Oyunu durduran en az bir ekran acik mi.</summary>
    public static bool IsPaused
    {
        get
        {
            if (holders.Count > 0 && holders.RemoveAll(h => h == null) > 0 && holders.Count == 0) Time.timeScale = 1f;
            return holders.Count > 0;
        }
    }

    public static void Hold(Object owner)
    {
        if (owner == null) return;
        if (!holders.Contains(owner)) holders.Add(owner);
        Time.timeScale = 0f;
    }

    public static void Release(Object owner)
    {
        if (holders.Remove(owner) && !IsPaused) Time.timeScale = 1f;
    }
}
