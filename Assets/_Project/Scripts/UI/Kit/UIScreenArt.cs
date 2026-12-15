using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI-03C ekran sanati (Astra P20–P25, Resources/UI/ScreenArt). Sozlesme: Docs/UIReferences/Production/UI03C_ScreenArt/Teslim.md
/// ve Entegrasyon.json (kaynak pikseli, sol ust kokenli dikdortgenler; maskeler beyaz + alfa, renk calisma aninda verilir).
/// Gorseller Texture2D olarak yuklenip tek parca sprite yapilir (projede PNG'ler Multiple dilimlenebilir; Resources.Load&lt;Sprite&gt;
/// ilk dilimi dondurur). Butun katmanlar dekordur: isaretci almaz. Dosya yoksa null dondurur; cagiran eski cizime duser.
/// </summary>
public static class UIScreenArt
{
    public const string Folder = "UI/ScreenArt/";
    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache() => cache.Clear();

    /// <summary>Kimlikten (or. "p22_anvil") sprite; aile klasoru onekten gelir (p22 → P22).</summary>
    public static Sprite Get(string key)
    {
        if (string.IsNullOrEmpty(key) || key.Length < 3) return null;
        if (cache.TryGetValue(key, out Sprite s) && s != null) return s;
        Texture2D tex = Resources.Load<Texture2D>(Folder + "P" + key.Substring(1, 2) + "/" + key);
        s = tex != null ? Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect) : null;
        if (s != null) s.name = key;
        cache[key] = s;
        return s;
    }

    public static bool Has(string key) => Get(key) != null;

    /// <summary>Kaynak piksel boyutu (yoksa sifir).</summary>
    public static Vector2 SourceSize(string key)
    {
        Sprite s = Get(key);
        return s != null ? s.rect.size : Vector2.zero;
    }

    /// <summary>Dekor katmani: merkez capali, verilen boyutta, isaretci almaz. Dosya yoksa null.</summary>
    public static Image Layer(Transform parent, string key, Vector2 size, Color color, string name = null)
    {
        Sprite s = Get(key);
        if (s == null) return null;
        var go = new GameObject(name ?? key, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().ignoreLayout = true;
        var img = go.GetComponent<Image>();
        img.sprite = s;
        img.color = color;
        img.raycastTarget = false;
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        return img;
    }

    /// <summary>Kaynak oraninda, verilen genislige olceklenmis katman.</summary>
    public static Image LayerByWidth(Transform parent, string key, float width, Color color, string name = null)
    {
        Vector2 src = SourceSize(key);
        if (src.x <= 0f) return null;
        return Layer(parent, key, new Vector2(width, width * src.y / src.x), color, name);
    }

    /// <summary>
    /// P25 ekran atmosferi: uzak plan (kaplar, koyulastirilmis), altta boyanabilir sis, kenarlarda ortak dekor. Ebeveynin
    /// ilk cocugu olur ve onu kaplar. screen: seals | tree | forge | shop | inventory. Metin kontrasti icin koyu paneller
    /// ayrica korunur; burada yalniz arka plan.
    /// </summary>
    public static RectTransform Backdrop(Transform parent, string screen, Color mistTint)
    {
        Sprite back = Get("p25_" + screen + "_back");
        if (back == null) return null;
        var root = new GameObject("Atmosphere_" + screen, typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
        root.SetParent(parent, false);
        root.SetAsFirstSibling();
        root.GetComponent<LayoutElement>().ignoreLayout = true;
        root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        var mask = root.gameObject.AddComponent<RectMask2D>(); // kaplayan uzak plan cerceve disina tasmasin
        mask.enabled = true;

        // UI-03C-R: agac ekraninda uzak plan daha koyu; muhur ve dugumlerle yarismasin.
        float lum = screen == "tree" ? 0.46f : 0.62f;
        Image b = Layer(root, "p25_" + screen + "_back", back.rect.size, new Color(lum, lum * 0.97f, lum * 1.06f, 1f), "Back");
        var fit = b.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; // sozlesme: fit = cover
        fit.aspectRatio = back.rect.width / back.rect.height;

        // Ust ve alt karartma: basliklar ve alt serit metni uzak planin ayrintisiyla yarismasin.
        Shade(root, "ShadeTop", new Vector2(0f, 0.78f), Vector2.one, 0.55f);
        Shade(root, "ShadeBottom", Vector2.zero, new Vector2(1f, 0.22f), 0.45f);

        Image mist = Layer(root, "p25_" + screen + "_mist", Vector2.zero, mistTint, "Mist");
        if (mist != null)
        {
            var mr = mist.rectTransform;
            mr.anchorMin = new Vector2(0f, 0f); mr.anchorMax = new Vector2(1f, 0.42f);
            mr.offsetMin = mr.offsetMax = Vector2.zero;
        }
        switch (screen)
        {
            // UI-03C-R: mor sarmasik baskinligi dusuruldu (dar ve soluk); agacta harabe de geri planda.
            case "seals": Decor(root, "p25_ivy", new Vector2(0.5f, 1f), 0.46f, 0.42f); break;
            case "tree": Decor(root, "p25_ivy", new Vector2(0.5f, 1f), 0.40f, 0.30f); Decor(root, "p25_ruin", new Vector2(0.5f, 0f), 0.56f, 0.32f); break;
            case "forge": Decor(root, "p25_chain", new Vector2(0.5f, 1f), 0.56f, 0.7f); break;
            case "shop": Decor(root, "p25_chain", new Vector2(0.5f, 1f), 0.5f, 0.55f); Decor(root, "p25_ruin", new Vector2(0.5f, 0f), 0.6f, 0.5f); break;
            case "inventory": Decor(root, "p25_ruin", new Vector2(0.5f, 0f), 0.62f, 0.5f); break;
        }
        return root;
    }

    private static void Shade(RectTransform root, string name, Vector2 min, Vector2 max, float alpha)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(root, false);
        img.color = new Color(0f, 0f, 0f, alpha);
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = min; rt.anchorMax = max;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    /// <summary>Kenar dekoru: ebeveyn genisliginin widthFrac'i kadar, kenara yapisik (anchor.y 1 = ust, 0 = alt).</summary>
    private static void Decor(RectTransform root, string key, Vector2 anchor, float widthFrac, float alpha)
    {
        Vector2 src = SourceSize(key);
        if (src.x <= 0f) return;
        Image img = Layer(root, key, Vector2.zero, new Color(1f, 1f, 1f, alpha), key);
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, anchor.y);
        // genislik calisma aninda ebeveynden; oran AspectRatioFitter ile korunur
        rt.anchorMin = new Vector2(0.5f - widthFrac * 0.5f, anchor.y);
        rt.anchorMax = new Vector2(0.5f + widthFrac * 0.5f, anchor.y);
        rt.sizeDelta = new Vector2(0f, 0f);
        var fit = img.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
        fit.aspectRatio = src.x / src.y;
    }
}
