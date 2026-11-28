using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Hub'a girince SaveData.pendingNotices (ornegin kayit gocu bildirimleri) ekran ustunde sirayla birer toast olarak gosterir;
/// hepsi gosterilince listeyi temizleyip bir kez kaydeder. Kendiliginden kurulur (sahne duzenlemesi gerekmez).
/// </summary>
public class HubNoticeUI : MonoBehaviour
{
    private const float ShowSeconds = 4.5f;
    private const float FadeSeconds = 0.35f;
    private const float WaitForSaveSeconds = 5f;

    private static bool subscribed;

    private CanvasGroup toastGroup;
    private TextMeshProUGUI toastText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        subscribed = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!subscribed)
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            subscribed = true;
        }

        TryCreate(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryCreate(scene);
    }

    private static void TryCreate(Scene scene)
    {
        if (!scene.IsValid() || !scene.name.Contains("Hub"))
            return;
        if (FindAnyObjectByType<HubNoticeUI>() != null)
            return;

        new GameObject("HubNoticeUI").AddComponent<HubNoticeUI>();
    }

    private IEnumerator Start()
    {
        // SaveManager sahneler arasi tasinir ama ilk karede henuz hazir olmayabilir.
        float waited = 0f;
        while ((SaveManager.Instance == null || SaveManager.Instance.data == null) && waited < WaitForSaveSeconds)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        if (data == null || data.pendingNotices == null || data.pendingNotices.Count == 0)
        {
            Destroy(gameObject);
            yield break;
        }

        List<string> toShow = new List<string>(data.pendingNotices);
        BuildToast();

        for (int i = 0; i < toShow.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(toShow[i]))
                continue;
            yield return ShowToast(toShow[i]);
        }

        // Yalniz gosterilenleri sil (arada eklenen yeni bildirim kalsin), tek kayit.
        if (SaveManager.Instance != null && SaveManager.Instance.data != null && SaveManager.Instance.data.pendingNotices != null)
        {
            List<string> pending = SaveManager.Instance.data.pendingNotices;
            for (int i = 0; i < toShow.Count && pending.Count > 0; i++)
                pending.RemoveAt(0);
            SaveManager.Instance.Save();
        }

        Destroy(gameObject);
    }

    private IEnumerator ShowToast(string message)
    {
        toastText.text = message;
        toastGroup.alpha = 0f;
        LayoutRebuilder.ForceRebuildLayoutImmediate(toastGroup.GetComponent<RectTransform>());

        yield return Fade(0f, 1f);

        float t = 0f;
        while (t < ShowSeconds)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }

        yield return Fade(1f, 0f);
    }

    private IEnumerator Fade(float from, float to)
    {
        float t = 0f;
        while (t < FadeSeconds)
        {
            t += Time.unscaledDeltaTime;
            toastGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / FadeSeconds));
            yield return null;
        }
        toastGroup.alpha = to;
    }

    private void BuildToast()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        GameObject toast = new GameObject("Toast", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(CanvasGroup), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        toast.transform.SetParent(transform, false);

        RectTransform rect = toast.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(760f, 0f);
        rect.anchoredPosition = new Vector2(0f, -48f);

        Image bg = toast.GetComponent<Image>();
        bg.sprite = TempoUITheme.RoundedBox;
        bg.type = Image.Type.Sliced;
        bg.color = TempoUITheme.WithAlpha(TempoUITheme.PanelHigh, 0.96f);
        bg.raycastTarget = false;

        VerticalLayoutGroup layout = toast.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(28, 28, 18, 18);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = toast.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        toastGroup = toast.GetComponent<CanvasGroup>();
        toastGroup.interactable = false;
        toastGroup.blocksRaycasts = false;
        toastGroup.alpha = 0f;

        // Violet cerceve (modal panellerle ayni dil)
        GameObject frameGo = new GameObject("Frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
        frameGo.transform.SetParent(toast.transform, false);
        frameGo.GetComponent<LayoutElement>().ignoreLayout = true;
        Image frame = frameGo.GetComponent<Image>();
        frame.sprite = TempoUITheme.RoundedFrame;
        frame.type = Image.Type.Sliced;
        frame.color = TempoUITheme.Violet;
        frame.raycastTarget = false;
        RectTransform frameRect = frameGo.GetComponent<RectTransform>();
        frameRect.anchorMin = Vector2.zero;
        frameRect.anchorMax = Vector2.one;
        frameRect.offsetMin = Vector2.zero;
        frameRect.offsetMax = Vector2.zero;

        GameObject textGo = new GameObject("Message", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(toast.transform, false);
        toastText = textGo.GetComponent<TextMeshProUGUI>();
        toastText.fontSize = 24f;
        toastText.alignment = TextAlignmentOptions.Center;
        toastText.textWrappingMode = TextWrappingModes.Normal;
        toastText.raycastTarget = false;
        TempoUITheme.StyleText(toastText, TempoUITheme.FontRole.Body, TempoUITheme.TextBright);
    }
}
