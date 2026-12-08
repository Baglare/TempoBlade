using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyuncu ayarlari (PlayerPrefs). Kayit dosyasina (save.json) dokunmaz. Docs/design/ayarlar.md
/// Goruntu: pencere modu, cozunurluk, dikey esitleme, FPS siniri, grafik kalitesi.
/// Ses: ana ses, efekt sesi, muzik sesi (muzik sistemi geldiginde), arka planda sessiz.
/// Oynanis: ekran sarsintisi, ekran parlamasi, vurus duraklamasi gucu, hasar sayilari, savas yazilari,
///          imleci pencerede tut, odak kaybinda duraklat.
/// Kontroller: TempoKeybinds.
/// Oyun acilirken bir kez uygulanir (ApplyAll); degerler degisince aninda uygulanir.
/// </summary>
public static class TempoSettings
{
    private const string KeyVolume = "TempoBlade.MasterVolume";
    private const string KeyFullscreen = "TempoBlade.Fullscreen"; // eski alan: WindowMode yoksa buradan turetilir
    private const string KeyWindowMode = "TempoBlade.WindowMode";
    private const string KeyResW = "TempoBlade.ResolutionWidth";
    private const string KeyResH = "TempoBlade.ResolutionHeight";
    private const string KeyVSync = "TempoBlade.VSync";
    private const string KeyFps = "TempoBlade.FpsLimit";
    private const string KeyQuality = "TempoBlade.QualityLevel";
    private const string KeySfx = "TempoBlade.SfxVolume";
    private const string KeyMusic = "TempoBlade.MusicVolume";
    private const string KeyMuteBg = "TempoBlade.MuteInBackground";
    private const string KeyShake = "TempoBlade.ScreenShake";
    private const string KeyFlash = "TempoBlade.ScreenFlash";
    private const string KeyNeon = "TempoBlade.NeonEffects";
    private const string KeyHitStop = "TempoBlade.HitStopStrength";
    private const string KeyCinematic = "TempoBlade.CinematicIntensity";
    private const string KeyDamageNumbers = "TempoBlade.DamageNumbers";
    private const string KeyAimAssist = "TempoBlade.AimAssist";
    private const string KeyCombatText = "TempoBlade.CombatText"; // eski acik/kapali alan: CalloutMode yoksa buradan turetilir
    private const string KeyCalloutMode = "TempoBlade.CalloutMode";
    private const string KeyConfine = "TempoBlade.ConfineCursor";
    private const string KeyPauseFocus = "TempoBlade.PauseOnFocusLoss";
    private const string KeyShowRanges = "TempoBlade.ShowAttackRanges";
    private const string KeyOnsezi = "TempoBlade.Onsezi";
    private const string KeyDonanSaniye = "TempoBlade.DonanSaniye";
    private const string KeyDonanSaniyeAuto = "TempoBlade.DonanSaniyeOtomatik";

    /// <summary>FPS siniri secenekleri (0 = sinirsiz).</summary>
    public static readonly int[] FpsOptions = { 30, 60, 75, 120, 144, 165, 240, 0 };

    public enum WindowModeOption { TamEkran = 0, CercevesizPencere = 1, Pencere = 2 }

    // ═══════════ Goruntu ═══════════

    public static WindowModeOption WindowMode
    {
        get
        {
            if (PlayerPrefs.HasKey(KeyWindowMode))
                return (WindowModeOption)Mathf.Clamp(PlayerPrefs.GetInt(KeyWindowMode), 0, 2);
            bool full = PlayerPrefs.GetInt(KeyFullscreen, Screen.fullScreen ? 1 : 0) == 1;
            return full ? WindowModeOption.CercevesizPencere : WindowModeOption.Pencere;
        }
        set
        {
            PlayerPrefs.SetInt(KeyWindowMode, (int)value);
            PlayerPrefs.SetInt(KeyFullscreen, value != WindowModeOption.Pencere ? 1 : 0);
            ApplyDisplay();
        }
    }

    public static string WindowModeLabel(WindowModeOption m) => m switch
    {
        WindowModeOption.TamEkran => "Tam ekran",
        WindowModeOption.CercevesizPencere => "Çerçevesiz pencere",
        _ => "Pencere"
    };

    /// <summary>Eski API: tam ekran mi (cercevesiz ya da ozel tam ekran).</summary>
    public static bool Fullscreen
    {
        get => WindowMode != WindowModeOption.Pencere;
        set => WindowMode = value ? WindowModeOption.CercevesizPencere : WindowModeOption.Pencere;
    }

    /// <summary>Ekranin destekledigi benzersiz cozunurlukler (kucukten buyuge).</summary>
    public static List<Vector2Int> ResolutionOptions()
    {
        var list = new List<Vector2Int>();
        foreach (Resolution r in Screen.resolutions)
        {
            var v = new Vector2Int(r.width, r.height);
            if (!list.Contains(v)) list.Add(v);
        }
        if (list.Count == 0) list.Add(new Vector2Int(Screen.width, Screen.height));
        list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        return list;
    }

    public static Vector2Int Resolution
    {
        get
        {
            int w = PlayerPrefs.GetInt(KeyResW, 0), h = PlayerPrefs.GetInt(KeyResH, 0);
            if (w <= 0 || h <= 0)
            {
                Resolution cur = Screen.currentResolution;
                return new Vector2Int(cur.width, cur.height);
            }
            return new Vector2Int(w, h);
        }
        set
        {
            PlayerPrefs.SetInt(KeyResW, value.x);
            PlayerPrefs.SetInt(KeyResH, value.y);
            ApplyDisplay();
        }
    }

    public static bool VSync
    {
        get => PlayerPrefs.GetInt(KeyVSync, 1) == 1;
        set { PlayerPrefs.SetInt(KeyVSync, value ? 1 : 0); ApplyFrameRate(); }
    }

    /// <summary>FPS siniri (0 = sinirsiz). VSync acikken etkisizdir.</summary>
    public static int FpsLimit
    {
        get => PlayerPrefs.GetInt(KeyFps, 0);
        set { PlayerPrefs.SetInt(KeyFps, Mathf.Max(0, value)); ApplyFrameRate(); }
    }

    public static int QualityLevel
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(KeyQuality, QualitySettings.GetQualityLevel()), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
        set
        {
            int v = Mathf.Clamp(value, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            PlayerPrefs.SetInt(KeyQuality, v);
            QualitySettings.SetQualityLevel(v, true);
            ApplyFrameRate(); // kalite seviyesi vSync'i degistirebilir
        }
    }

    // ═══════════ Ses ═══════════

    public static float MasterVolume
    {
        get => PlayerPrefs.GetFloat(KeyVolume, 1f);
        set { PlayerPrefs.SetFloat(KeyVolume, Mathf.Clamp01(value)); AudioListener.volume = Mathf.Clamp01(value); }
    }

    /// <summary>Efekt sesleri carpani (AudioManager uygular; grup ayariyla carpilir).</summary>
    public static float SfxVolume
    {
        get => PlayerPrefs.GetFloat(KeySfx, 1f);
        set => PlayerPrefs.SetFloat(KeySfx, Mathf.Clamp01(value));
    }

    /// <summary>Muzik sesi carpani (MusicManager uygular).</summary>
    public static float MusicVolume
    {
        get => PlayerPrefs.GetFloat(KeyMusic, 0.8f);
        set => PlayerPrefs.SetFloat(KeyMusic, Mathf.Clamp01(value));
    }

    private const string KeyGroupPrefix = "TempoBlade.AudioGroup.";

    /// <summary>Ses grubu carpani (AudioManager uygular; Efekt sesleri ile carpilir). Muzik grubu MusicVolume'dur.</summary>
    public static float GroupVolume(AudioGroup group)
    {
        if (group == AudioGroup.Music) return MusicVolume;
        return PlayerPrefs.GetFloat(KeyGroupPrefix + group, 1f);
    }

    public static void SetGroupVolume(AudioGroup group, float value)
    {
        if (group == AudioGroup.Music) { MusicVolume = value; return; }
        PlayerPrefs.SetFloat(KeyGroupPrefix + group, Mathf.Clamp01(value));
    }

    public static bool MuteInBackground
    {
        get => PlayerPrefs.GetInt(KeyMuteBg, 1) == 1;
        set => PlayerPrefs.SetInt(KeyMuteBg, value ? 1 : 0);
    }

    // ═══════════ Oynanis ═══════════

    /// <summary>Ekran sarsintisi carpani (0 = kapali, 1 = tam).</summary>
    public static float ScreenShake
    {
        get => PlayerPrefs.GetFloat(KeyShake, 1f);
        set => PlayerPrefs.SetFloat(KeyShake, Mathf.Clamp01(value));
    }

    /// <summary>Ekran parlamasi/kenar efektleri carpani (0 = kapali, 1 = tam). Isiga duyarli oyuncular icin.</summary>
    public static float ScreenFlash
    {
        get => PlayerPrefs.GetFloat(KeyFlash, 1f);
        set => PlayerPrefs.SetFloat(KeyFlash, Mathf.Clamp01(value));
    }

    /// <summary>Neon ve glitch efektlerinin yogunlugu (0 = kapali, 1 = tam). Isiga duyarli oyuncular icin.</summary>
    public static float NeonEffects
    {
        get => PlayerPrefs.GetFloat(KeyNeon, 1f);
        set => PlayerPrefs.SetFloat(KeyNeon, Mathf.Clamp01(value));
    }

    /// <summary>Vurus duraklamasi ve yavas cekim gucu (0 = kapali, 1 = tam). GameFeel.HitStopMultiplier ile carpilir.</summary>
    public static float HitStopStrength
    {
        get => PlayerPrefs.GetFloat(KeyHitStop, 1f);
        set => PlayerPrefs.SetFloat(KeyHitStop, Mathf.Clamp01(value));
    }

    /// <summary>Sinematik yogunluk (0 = kapali, 1 = tam): kamera zoom'u ve yavas cekim derinligi. Simulasyon davranisini degistirmez (ImpactDirector).</summary>
    public static float CinematicIntensity
    {
        get => PlayerPrefs.GetFloat(KeyCinematic, 1f);
        set => PlayerPrefs.SetFloat(KeyCinematic, Mathf.Clamp01(value));
    }

    /// <summary>Hasar sayilari (dusmanin ustunde cikan rakamlar).</summary>
    /// <summary>Nisan yardimi: saldiri yonu yakindaki dusmana hafifce cevrilir ve gerekirse kisa adim atilir.</summary>
    public static bool AimAssist
    {
        get => PlayerPrefs.GetInt(KeyAimAssist, 1) == 1;
        set => PlayerPrefs.SetInt(KeyAimAssist, value ? 1 : 0);
    }

    /// <summary>
    /// Dusman saldirilarinin yer menzili ve dolumu (kullanici karari 2026-12-02: varsayilan KAPALI). Bas ustu uyari, boss
    /// alan sekilleri, tehlike nesneleri ve nisan cizgisi bundan etkilenmez. Bkz. AttackRangeDisplay.
    /// </summary>
    public static bool ShowAttackRanges
    {
        get => PlayerPrefs.GetInt(KeyShowRanges, 0) == 1;
        set => PlayerPrefs.SetInt(KeyShowRanges, value ? 1 : 0);
    }

    /// <summary>
    /// Onsezi goruntusu (asama 6): Tempo T1+ hayaletlerinin ve mor vurus izinin cizimi. Varsayilan acik. Yalniz goruntu
    /// tercihidir (K05): okuma kurallari (arkaya gecen Dash dahil), pasif can yenilemesi ve Muhurdar teklif havuzu bu
    /// ayara bakmaz (OnseziSystem.RulesActive); kapaliyken hayaletler cizilmez ama okumalar aynen odullenir.
    /// </summary>
    public static bool Onsezi
    {
        get => PlayerPrefs.GetInt(KeyOnsezi, 1) == 1;
        set => PlayerPrefs.SetInt(KeyOnsezi, value ? 1 : 0);
    }

    /// <summary>3B donan saniye: yeni tehdit ilk kez uyarinca dunya kisa bir an durur (ilk kosularda). Varsayilan acik.</summary>
    public static bool DonanSaniye
    {
        get => PlayerPrefs.GetInt(KeyDonanSaniye, 1) == 1;
        set => PlayerPrefs.SetInt(KeyDonanSaniye, value ? 1 : 0);
    }

    /// <summary>
    /// Donan saniye ilerlemesi (K59, kullanici karari 2026-12-08). Varsayilan ELLE (false): an kendiliginden kapanmaz, oyuncu
    /// devam girdisiyle gecer. true: okuma suresi dolunca kendiliginden kapanir (eski davranis, istege bagli).
    /// Ayari hic yazilmamis eski oyuncu da yeni varsayilani (elle) alir.
    /// </summary>
    public static bool DonanSaniyeOtomatik
    {
        get => PlayerPrefs.GetInt(KeyDonanSaniyeAuto, 0) == 1;
        set => PlayerPrefs.SetInt(KeyDonanSaniyeAuto, value ? 1 : 0);
    }

    public static bool DamageNumbers
    {
        get => PlayerPrefs.GetInt(KeyDamageNumbers, 1) == 1;
        set => PlayerPrefs.SetInt(KeyDamageNumbers, value ? 1 : 0);
    }

    /// <summary>
    /// Savas yazilari (CombatCallout): Tam / Ogrenince sustur / Kapali. Eski "Savas yazilari" acik/kapali ayari tasinir:
    /// kapaliysa Kapali, aciksa (ya da hic yoksa) varsayilan Ogrenince sustur.
    /// </summary>
    public static global::CalloutMode CalloutMode
    {
        get
        {
            if (PlayerPrefs.HasKey(KeyCalloutMode))
                return (global::CalloutMode)Mathf.Clamp(PlayerPrefs.GetInt(KeyCalloutMode), 0, 2);
            return PlayerPrefs.GetInt(KeyCombatText, 1) == 1 ? global::CalloutMode.Learn : global::CalloutMode.Off;
        }
        set => PlayerPrefs.SetInt(KeyCalloutMode, (int)value);
    }

    public static string CalloutModeLabel(global::CalloutMode m) => m switch
    {
        global::CalloutMode.Full => "Tam",
        global::CalloutMode.Off => "Kapalı",
        _ => "Öğrenince sustur"
    };

    /// <summary>Imleci oyun penceresinin icinde tut.</summary>
    public static bool ConfineCursor
    {
        get => PlayerPrefs.GetInt(KeyConfine, 0) == 1;
        set { PlayerPrefs.SetInt(KeyConfine, value ? 1 : 0); ApplyCursor(); }
    }

    /// <summary>Pencere odak kaybedince oyunu duraklat.</summary>
    public static bool PauseOnFocusLoss
    {
        get => PlayerPrefs.GetInt(KeyPauseFocus, 1) == 1;
        set => PlayerPrefs.SetInt(KeyPauseFocus, value ? 1 : 0);
    }

    // ═══════════ Uygulama ═══════════

    public static void Save() => PlayerPrefs.Save();

    // ═══════════ Varsayilanlar ve sifirlama ═══════════

    /// <summary>Fabrika pencere kipi: ProjectSettings fullscreenMode 1 (FullScreenWindow) = cercevesiz pencere.</summary>
    public const WindowModeOption DefaultWindowMode = WindowModeOption.CercevesizPencere;

    /// <summary>Fabrika grafik kalitesi: QualitySettings Standalone varsayilani 2 = "Yüksek" (Docs/design/ayarlar.md 3).</summary>
    public const int DefaultQualityLevel = 2;

    /// <summary>
    /// Fabrika cozunurlugu: ProjectSettings defaultIsNativeResolution acik oldugu icin ekranin yerel cozunurlugu.
    /// Okunamazsa ProjectSettings defaultScreenWidth/Height (1920 x 1080).
    /// </summary>
    public static Vector2Int DefaultResolution
    {
        get
        {
            Display d = Display.main;
            int w = d != null ? d.systemWidth : 0, h = d != null ? d.systemHeight : 0;
            return w > 0 && h > 0 ? new Vector2Int(w, h) : new Vector2Int(1920, 1080);
        }
    }

    private static void DeleteKeys(params string[] keys)
    {
        foreach (string k in keys) PlayerPrefs.DeleteKey(k);
    }

    /// <summary>
    /// Goruntu sekmesini fabrika degerine dondurur. Kayit silmek yetmez: kayit yokken pencere kipi o anki Screen.fullScreen'e,
    /// cozunurluk o anki ekran cozunurlugune, kalite o anki seviyeye duser (ilk acilis davranisi; ApplyAll bunu korur).
    /// Bu yuzden pencere kipi ve cozunurluk acik fabrika degeriyle yazilir, kalite dogrudan uygulanir.
    /// </summary>
    public static void ResetDisplayToDefaults()
    {
        DeleteKeys(KeyVSync, KeyFps, KeyQuality);
        Vector2Int res = DefaultResolution;
        PlayerPrefs.SetInt(KeyWindowMode, (int)DefaultWindowMode);
        PlayerPrefs.SetInt(KeyFullscreen, DefaultWindowMode != WindowModeOption.Pencere ? 1 : 0);
        PlayerPrefs.SetInt(KeyResW, res.x);
        PlayerPrefs.SetInt(KeyResH, res.y);
        QualitySettings.SetQualityLevel(Mathf.Clamp(DefaultQualityLevel, 0, Mathf.Max(0, QualitySettings.names.Length - 1)), true);
        ApplyFrameRate(); // kalite seviyesi vSync'i degistirebilir
        ApplyDisplay();
    }

    /// <summary>Ses sekmesini varsayilana dondurur.</summary>
    public static void ResetAudioToDefaults()
    {
        DeleteKeys(KeyVolume, KeySfx, KeyMusic, KeyMuteBg);
        foreach (AudioGroup g in System.Enum.GetValues(typeof(AudioGroup)))
            PlayerPrefs.DeleteKey(KeyGroupPrefix + g);
        AudioListener.volume = MasterVolume;
    }

    /// <summary>Oynanis sekmesini varsayilana dondurur (TempoSettings'te saklanan satirlar).</summary>
    public static void ResetGameplayToDefaults()
    {
        DeleteKeys(KeyShake, KeyFlash, KeyNeon, KeyHitStop, KeyCinematic, KeyDamageNumbers, KeyAimAssist, KeyCombatText,
            KeyCalloutMode, KeyConfine, KeyPauseFocus, KeyShowRanges, KeyOnsezi, KeyDonanSaniye);
        ApplyCursor();
        DeleteKeys(KeyDonanSaniyeAuto);
    }

    public static void ApplyAll()
    {
        AudioListener.volume = MasterVolume;
        if (PlayerPrefs.HasKey(KeyQuality))
            QualitySettings.SetQualityLevel(QualityLevel, true);
        ApplyFrameRate();
        ApplyDisplay();
        ApplyCursor();
    }

    private static void ApplyFrameRate()
    {
        QualitySettings.vSyncCount = VSync ? 1 : 0;
        int fps = FpsLimit;
        Application.targetFrameRate = VSync || fps <= 0 ? -1 : fps;
    }

    private static void ApplyDisplay()
    {
#if !UNITY_EDITOR
        FullScreenMode mode = WindowMode switch
        {
            WindowModeOption.TamEkran => FullScreenMode.ExclusiveFullScreen,
            WindowModeOption.CercevesizPencere => FullScreenMode.FullScreenWindow,
            _ => FullScreenMode.Windowed
        };
        Vector2Int res = Resolution;
        Screen.SetResolution(res.x, res.y, mode);
#endif
    }

    private static void ApplyCursor()
    {
        Cursor.lockState = ConfineCursor ? CursorLockMode.Confined : CursorLockMode.None;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ApplyOnStartup()
    {
        ApplyAll();
        var go = new GameObject("TempoSettingsRuntime");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<TempoSettingsRuntime>();
    }
}

/// <summary>Odak olaylari: arka planda sessiz, odak kaybinda duraklat.</summary>
public class TempoSettingsRuntime : MonoBehaviour
{
    private void OnApplicationFocus(bool hasFocus)
    {
        if (TempoSettings.MuteInBackground)
            AudioListener.pause = !hasFocus;

        if (!hasFocus && TempoSettings.PauseOnFocusLoss)
        {
            var pause = FindAnyObjectByType<PauseManager>();
            if (pause != null && GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.Gameplay
                && !ModalUIManager.HasOpenModal)
                pause.PauseGame();
        }
    }
}
