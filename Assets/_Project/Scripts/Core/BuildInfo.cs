using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Build damgasi: hangi build'in oynandigi karismasin diye surum, tarih ve git kisa hash'i.
/// Build araci (TempoBlade/Build/Oyunu Derle) Resources/BuildInfo.txt dosyasini yazar; editorde "editor" gorunur.
/// Damga ana menude ve oyun duraklatildiginda ekranin sol alt kosesinde kucuk bir yazi olarak cizilir.
/// </summary>
public static class BuildInfo
{
    public const string ResourceName = "BuildInfo";

    private static string cached;

    /// <summary>Ornek: "v0.13 · 28.11.2026 · 4b994bc". Dosya yoksa "editor" ya da "surum bilinmiyor".</summary>
    public static string Label
    {
        get
        {
            if (cached != null) return cached;
            var asset = Resources.Load<TextAsset>(ResourceName);
            string text = asset != null ? asset.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(text))
                text = Application.isEditor ? "editor" : "surum bilinmiyor";
            else if (Application.isEditor)
                text = "editor (son build: " + text + ")";
            cached = text;
            return cached;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => cached = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Object.FindAnyObjectByType<BuildStampOverlay>() != null) return;
        var go = new GameObject("BuildStamp (runtime)");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<BuildStampOverlay>();
    }
}

/// <summary>Build damgasini ana menude ve duraklatmada gosteren kucuk katman.</summary>
public class BuildStampOverlay : MonoBehaviour
{
    private const string MainMenuScene = "MainMenu";

    private Canvas canvas;
    private float nextCheck;

    private void Awake()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250; // duraklatma panelinin (200) ustunde
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var textGo = new GameObject("Label", typeof(RectTransform));
        textGo.transform.SetParent(transform, false);
        var rect = (RectTransform)textGo.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = new Vector2(18f, 12f);
        rect.sizeDelta = new Vector2(900f, 28f);

        var label = textGo.AddComponent<TextMeshProUGUI>();
        TempoUITheme.StyleText(label, TempoUITheme.FontRole.Body, TempoUITheme.WithAlpha(TempoUITheme.TextDim, 0.75f));
        label.fontSize = 16f;
        label.alignment = TextAlignmentOptions.BottomLeft;
        label.raycastTarget = false;
        label.text = BuildInfo.Label;

        canvas.enabled = false;
    }

    private void Update()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.25f;

        bool inMenu = SceneManager.GetActiveScene().name == MainMenuScene;
        // UI-07: zamani durduran her pencerede degil, yalniz duraklatma menusunde (Perk Agaci ipucunun ustune biniyordu).
        bool paused = PauseManager.Instance != null && PauseManager.Instance.IsMenuOpen;
        bool show = inMenu || paused;
        if (canvas.enabled != show) canvas.enabled = show;
    }
}
