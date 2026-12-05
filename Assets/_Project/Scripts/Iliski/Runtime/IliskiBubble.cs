using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kisa konusma balonu (3C): Ebe'nin yeniden dogus satiri ve yoldaslarin savas satirlari. Ekran uzayi, konusanin uzerinde
/// izler; ayni konusanin yeni satiri eskisinin yerine gecer. Savas yazilari (CombatCallout) butcesine girmez.
/// </summary>
public class IliskiBubble : MonoBehaviour
{
    private class Bubble
    {
        public Transform target;
        public RectTransform rect;
        public TMP_Text text;
        public CanvasGroup group;
        public float until;
    }

    private static IliskiBubble instance;
    private readonly List<Bubble> bubbles = new List<Bubble>();
    private Canvas canvas;

    /// <summary>Son gosterilen satir (test icin).</summary>
    public static string LastText { get; private set; } = "";
    public static int ShownCount { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { LastText = ""; ShownCount = 0; }

    public static void Show(Transform target, string text, float seconds, Color color)
    {
        if (target == null || string.IsNullOrEmpty(text)) return;
        LastText = text;
        ShownCount++;
        if (instance == null)
        {
            var go = new GameObject("IliskiBubble");
            instance = go.AddComponent<IliskiBubble>();
        }
        instance.Add(target, text, seconds, color);
    }

    private void Awake()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
    }

    private void OnDestroy() { if (instance == this) instance = null; }

    private void Add(Transform target, string text, float seconds, Color color)
    {
        for (int i = bubbles.Count - 1; i >= 0; i--)
            if (bubbles[i].target == target) { Destroy(bubbles[i].rect.gameObject); bubbles.RemoveAt(i); }

        var rt = new GameObject("Balon", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(transform, false);
        rt.pivot = new Vector2(0.5f, 0f);
        var bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = TempoUITheme.RoundedBox;
        bg.type = Image.Type.Sliced;
        bg.color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.8f);
        bg.raycastTarget = false;
        var group = rt.gameObject.AddComponent<CanvasGroup>();

        var tr = new GameObject("Yazi", typeof(RectTransform)).GetComponent<RectTransform>();
        tr.SetParent(rt, false);
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(14f, 8f);
        tr.offsetMax = new Vector2(-14f, -8f);
        var t = tr.gameObject.AddComponent<TextMeshProUGUI>();
        TempoUITheme.StyleText(t, TempoUITheme.FontRole.Body, color);
        t.fontSize = 20f;
        t.richText = false;
        t.raycastTarget = false;
        t.alignment = TextAlignmentOptions.Center;
        t.text = text;
        t.textWrappingMode = TextWrappingModes.Normal;
        float w = Mathf.Clamp(t.GetPreferredValues(text, 420f, 0f).x + 34f, 80f, 460f);
        float h = t.GetPreferredValues(text, w - 28f, 0f).y + 18f;
        rt.sizeDelta = new Vector2(w, h);

        bubbles.Add(new Bubble { target = target, rect = rt, text = t, group = group, until = Time.unscaledTime + seconds });
        Position(bubbles[bubbles.Count - 1]);
    }

    private void LateUpdate()
    {
        for (int i = bubbles.Count - 1; i >= 0; i--)
        {
            Bubble b = bubbles[i];
            float left = b.until - Time.unscaledTime;
            if (b.target == null || left <= 0f)
            {
                if (b.rect != null) Destroy(b.rect.gameObject);
                bubbles.RemoveAt(i);
                continue;
            }
            b.group.alpha = Mathf.Clamp01(left / 0.4f);
            Position(b);
        }
    }

    private static void Position(Bubble b)
    {
        if (b.target == null) return;
        Vector3 p = IsoView.GameplayToScreen(b.target.position, 2.9f);
        p.z = 0f;
        b.rect.position = p;
    }
}
