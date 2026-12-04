using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hat 3F: "saniye ani" (yazi-masasi-2.md 4.4) ve Saniye Bekcisi'nin donan alani (4.1) icin ortak gorunum ve zaman.
/// - StopTime (ebeveyn): zaman durur (GamePause; kilit takili kalamaz), ekran donuk mora doner, ortadaki ibre durur, boss tek
///   cumle soyler; sure gercek zamanla sayilir, sonra ibre bir kez tik atar ve dovus surer.
/// - Field (Bekci): zaman durmaz; yalniz gorunum ve ses (mermileri dondurmak cagiranin isidir, oyuncu hareket eder).
/// Oynanis kodu gorunume bagli degildir: sonuc yalniz geri cagirimla bildirilir; gorunum calisma aninda kurulur.
/// </summary>
public class SecondMoment : MonoBehaviour
{
    public enum Mode { StopTime, Field }

    private static SecondMoment instance;

    /// <summary>Su an bir saniye ani suruyor mu.</summary>
    public static bool Active => instance != null && instance.running;
    /// <summary>Bu oturumda oynanan saniye ani sayisi ve son cumle (test okur).</summary>
    public static int PlayCount { get; private set; }
    public static string LastLine { get; private set; }
    public static Mode LastMode { get; private set; }

    private GameObject root;
    private Image tint, hand;
    private TextMeshProUGUI lineText;
    private bool running;
    private float startReal, endReal;
    private Mode mode;
    private Action done;
    private bool ticked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        PlayCount = 0;
        LastLine = null;
    }

    /// <summary>Saniye anini baslatir. Suren an varsa once o biter (geri cagirimi calisir).</summary>
    public static void Play(string line, float seconds, Mode mode, Action onDone = null)
    {
        SecondMoment m = Ensure();
        if (m.running) m.Finish();
        m.Begin(line, seconds, mode, onDone);
    }

    /// <summary>Suren ani hemen bitirir (boss olduyse, oda degistiyse).</summary>
    public static void Stop()
    {
        if (instance != null && instance.running) instance.Finish();
    }

    private static SecondMoment Ensure()
    {
        if (instance != null) return instance;
        var go = new GameObject("SecondMoment");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SecondMoment>();
        instance.Build();
        return instance;
    }

    private void Begin(string line, float seconds, Mode m, Action onDone)
    {
        mode = m;
        done = onDone;
        running = true;
        ticked = false;
        startReal = Time.unscaledTime;
        endReal = startReal + Mathf.Max(0.2f, seconds);
        PlayCount++;
        LastLine = line;
        LastMode = m;
        lineText.text = line ?? "";
        root.SetActive(true);
        if (mode == Mode.StopTime) GamePause.Hold(this);
        AudioManager.Play(AudioEventId.BossSecondFreeze, gameObject);
        Refresh(0f);
    }

    private void Update()
    {
        if (!running) return;
        float t = Time.unscaledTime;
        Refresh(Mathf.Clamp01((t - startReal) / Mathf.Max(0.01f, endReal - startReal)));
        // Son 0,25 sn: ibre bir kez tik atar (zaman geri akar).
        if (!ticked && t >= endReal - 0.25f)
        {
            ticked = true;
            AudioManager.Play(AudioEventId.BossClockTick, gameObject, null, 0.7f);
        }
        if (t >= endReal) Finish();
    }

    private void Refresh(float k)
    {
        float fadeIn = Mathf.Clamp01(k / 0.12f), fadeOut = Mathf.Clamp01((1f - k) / 0.1f);
        float a = Mathf.Min(fadeIn, fadeOut);
        tint.color = new Color(0.16f, 0.09f, 0.34f, (mode == Mode.StopTime ? 0.5f : 0.22f) * a);
        lineText.alpha = Mathf.Min(Mathf.Clamp01((k - 0.08f) / 0.15f), fadeOut);
        // Ibre: durmus (12'yi 1 saniye gecmis), sonda bir saniye ilerler.
        float angle = ticked ? -12f : -6f;
        hand.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        hand.color = new Color(0.93f, 0.88f, 0.8f, 0.85f * a);
    }

    private void Finish()
    {
        running = false;
        root.SetActive(false);
        GamePause.Release(this);
        Action cb = done;
        done = null;
        cb?.Invoke();
    }

    private void OnDestroy()
    {
        GamePause.Release(this);
        if (instance == this) instance = null;
    }

    private void Build()
    {
        var canvasGo = new GameObject("SecondMomentCanvas");
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 210; // hikaye panelinin (225) altinda, HUD'un ustunde
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        root = new GameObject("Root", typeof(RectTransform));
        root.transform.SetParent(canvasGo.transform, false);
        Stretch((RectTransform)root.transform);

        var tintGo = new GameObject("Tint", typeof(RectTransform));
        tintGo.transform.SetParent(root.transform, false);
        Stretch((RectTransform)tintGo.transform);
        tint = tintGo.AddComponent<Image>();
        tint.raycastTarget = false;

        var handGo = new GameObject("Hand", typeof(RectTransform));
        handGo.transform.SetParent(root.transform, false);
        var hr = (RectTransform)handGo.transform;
        hr.anchorMin = hr.anchorMax = new Vector2(0.5f, 0.62f);
        hr.pivot = new Vector2(0.5f, 0f);
        hr.sizeDelta = new Vector2(5f, 190f);
        hand = handGo.AddComponent<Image>();
        hand.raycastTarget = false;

        var textGo = new GameObject("Line", typeof(RectTransform));
        textGo.transform.SetParent(root.transform, false);
        var tr = (RectTransform)textGo.transform;
        tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.42f);
        tr.pivot = new Vector2(0.5f, 0.5f);
        tr.sizeDelta = new Vector2(1500f, 180f);
        lineText = textGo.AddComponent<TextMeshProUGUI>();
        lineText.fontSize = 42f;
        lineText.fontStyle = FontStyles.Italic;
        lineText.color = new Color(0.96f, 0.93f, 1f, 1f);
        lineText.alignment = TextAlignmentOptions.Center;
        lineText.textWrappingMode = TextWrappingModes.Normal;
        lineText.raycastTarget = false;
        root.SetActive(false);
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }
}
