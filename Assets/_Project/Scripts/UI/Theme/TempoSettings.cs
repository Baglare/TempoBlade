using UnityEngine;

/// <summary>
/// Oyuncu ayarlari (PlayerPrefs): ana ses, tam ekran, dikey esitleme, ekran sarsintisi.
/// Oyun acilirken bir kez uygulanir. Kayit dosyasina (save.json) dokunmaz.
/// </summary>
public static class TempoSettings
{
    private const string KeyVolume = "TempoBlade.MasterVolume";
    private const string KeyFullscreen = "TempoBlade.Fullscreen";
    private const string KeyVSync = "TempoBlade.VSync";
    private const string KeyShake = "TempoBlade.ScreenShake";

    public static float MasterVolume
    {
        get => PlayerPrefs.GetFloat(KeyVolume, 1f);
        set { PlayerPrefs.SetFloat(KeyVolume, Mathf.Clamp01(value)); AudioListener.volume = Mathf.Clamp01(value); }
    }

    public static bool Fullscreen
    {
        get => PlayerPrefs.GetInt(KeyFullscreen, Screen.fullScreen ? 1 : 0) == 1;
        set { PlayerPrefs.SetInt(KeyFullscreen, value ? 1 : 0); Screen.fullScreen = value; }
    }

    public static bool VSync
    {
        get => PlayerPrefs.GetInt(KeyVSync, 1) == 1;
        set { PlayerPrefs.SetInt(KeyVSync, value ? 1 : 0); QualitySettings.vSyncCount = value ? 1 : 0; }
    }

    /// <summary>Ekran sarsintisi carpani (0 = kapali, 1 = tam).</summary>
    public static float ScreenShake
    {
        get => PlayerPrefs.GetFloat(KeyShake, 1f);
        set => PlayerPrefs.SetFloat(KeyShake, Mathf.Clamp01(value));
    }

    public static void Save() => PlayerPrefs.Save();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ApplyOnStartup()
    {
        AudioListener.volume = MasterVolume;
        QualitySettings.vSyncCount = VSync ? 1 : 0;
#if !UNITY_EDITOR
        Screen.fullScreen = Fullscreen;
#endif
    }
}
