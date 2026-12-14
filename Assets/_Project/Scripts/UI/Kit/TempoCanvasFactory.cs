using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Ortak tuval fabrikasi (UI-01 §3.9): 1920x1080 tabanli CanvasScaler (match 0.5), katman tablosundan sortingOrder
/// (<see cref="UILayers"/>), tek EventSystem. Kopya CanvasScaler bloklari yeni kodda yazilmaz; eski paneller UI-03..05'te
/// yeniden giydirilirken buraya baglanir. Ayrica kitin kucuk dikdortgen ve metin yardimcilari burada.
/// </summary>
public static class TempoCanvasFactory
{
    /// <summary>Ekran alani tuvali kurar. <paramref name="camera"/> verilirse (yakalama) ScreenSpaceCamera kullanir.</summary>
    public static Canvas Create(string name, int sortingOrder, Transform parent = null, Camera camera = null)
    {
        var go = new GameObject(name, typeof(RectTransform));
        if (parent != null) go.transform.SetParent(parent, false);
        var canvas = go.AddComponent<Canvas>();
        if (camera != null)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
        }
        else
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }
        canvas.sortingOrder = sortingOrder;
        canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
        ConfigureScaler(go.AddComponent<CanvasScaler>());
        go.AddComponent<GraphicRaycaster>();
        go.AddComponent<TempoThemeIgnore>(); // kit kendi stilini tasir; eski menu tarayicisi dokunmaz
        return canvas;
    }

    public static void ConfigureScaler(CanvasScaler scaler)
    {
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(UITokens.RefWidth, UITokens.RefHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = UITokens.MatchWidthOrHeight;
    }

    /// <summary>Tek EventSystem (Input System UI modulu). Varsa dokunmaz. Gamepad: uGUI Submit/Cancel/Navigate'e hazir.</summary>
    public static EventSystem EnsureEventSystem()
    {
        var es = Object.FindAnyObjectByType<EventSystem>();
        if (es != null) return es;
        var go = new GameObject("EventSystem");
        es = go.AddComponent<EventSystem>();
        go.AddComponent<InputSystemUIInputModule>();
        return es;
    }

    // ---------------------------------------------------------------- dikdortgen yardimcilari

    public static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent != null ? parent.gameObject.layer : 5;
        var rt = (RectTransform)go.transform;
        if (parent != null) rt.SetParent(parent, false);
        return rt;
    }

    public static RectTransform Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
        return rt;
    }

    /// <summary>Sol ust capali yerlesim (tasarim pikseli; y asagi pozitif).</summary>
    public static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    /// <summary>Capa noktasina gore ortalanmis yerlesim.</summary>
    public static RectTransform Anchor(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static TextMeshProUGUI Text(Transform parent, string text, TempoUITheme.FontRole role, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Center, string name = "Text")
    {
        var rt = Rect(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        TempoUITheme.StyleText(t, role, color);
        t.fontSize = size;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        t.text = role == TempoUITheme.FontRole.Title ? TurkishCase.Upper(text) : text;
        return t;
    }

    private static Sprite white;

    /// <summary>Duz beyaz sprite. Image.Type.Filled sprite olmadan fillAmount'u yok sayar; dolum seritleri bunu kullanir.</summary>
    public static Sprite WhiteSprite
    {
        get
        {
            if (white != null) return white;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "TempoWhite", hideFlags = HideFlags.DontSave };
            var px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply();
            white = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
            white.name = "TempoWhite";
            white.hideFlags = HideFlags.DontSave;
            return white;
        }
    }

    public static Image Image(Transform parent, string name, Sprite sprite, Color color)
    {
        var rt = Rect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }
}
