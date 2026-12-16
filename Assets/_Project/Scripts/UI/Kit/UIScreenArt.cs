using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI-03C ve UI-03E ekran sanati (Astra P20–P25, P28–P31; Resources/UI/ScreenArt). Sozlesme: Docs/UIReferences/Production/
/// UI03C_ScreenArt ve UI03D_FinalArt altindaki Teslim.md ve Entegrasyon.json (kaynak pikseli, sol ust kokenli dikdortgenler; maskeler beyaz + alfa, renk calisma aninda verilir).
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
        // P29 dosyalari onek tasimaz (dash_hayalet.png): anahtar "p29/dash_hayalet" biciminde verilir.
        string file = key.Length > 3 && key[3] == '/' ? key.Substring(4) : key;
        Texture2D tex = Resources.Load<Texture2D>(Folder + "P" + key.Substring(1, 2) + "/" + file);
        s = tex != null ? Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, BorderOf(key)) : null;
        if (s != null) s.name = key;
        cache[key] = s;
        return s;
    }

    /// <summary>9 dilim kenari (kaynak pikseli; sol, alt, sag, ust). Yalniz sozlesmede dilimli verilen gorseller.</summary>
    private static Vector4 BorderOf(string key) => key == "p35_page" ? new Vector4(92f, 118f, 118f, 92f) : Vector4.zero;

    public static bool Has(string key) => Get(key) != null;

    /// <summary>
    /// Verilen aileleri ("p44_") onbellekten ve bellekten birakir. UI-05 levhalari tek ekrana aittir ve sikistirilmamistir
    /// (kare basina ~8 MB); ekran kapaninca tutulmaz. Cagiran, gorseli kullanan nesneyi once kapatir.
    /// </summary>
    public static void Release(params string[] prefixes)
    {
        var gone = new List<string>();
        foreach (var kv in cache)
            foreach (string p in prefixes)
                if (kv.Key.StartsWith(p, System.StringComparison.Ordinal)) { gone.Add(kv.Key); break; }
        foreach (string key in gone)
        {
            Sprite s = cache[key];
            cache.Remove(key);
            if (s == null) continue;
            Texture2D tex = s.texture;
            Object.Destroy(s);
            Resources.UnloadAsset(tex);
        }
    }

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
    /// Ekran atmosferi: uzak plan (kaplar), orta plan dekoru ve boyanabilir sis ayni "cover" karesinde. Ebeveynin ilk cocugu
    /// olur ve onu kaplar. screen: seals | tree | forge | shop (P28) ya da inventory (P25, kabul edilen eski atmosfer).
    /// Metin kontrasti icin koyu paneller ayrica korunur; burada yalniz arka plan.
    /// </summary>
    public static RectTransform Backdrop(Transform parent, string screen, Color mistTint)
    {
        bool layered = screen != "inventory";
        string set = (layered ? "p28_" : "p25_") + screen;
        Sprite back = Get(set + "_back");
        if (back == null) return null;
        var root = new GameObject("Atmosphere_" + screen, typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
        root.SetParent(parent, false);
        root.SetAsFirstSibling();
        root.GetComponent<LayoutElement>().ignoreLayout = true;
        Fill(root);
        root.gameObject.AddComponent<RectMask2D>(); // kaplayan uzak plan cerceve disina tasmasin

        // UI-03C-R2: uzak plan ekranin gercek zemini; metin kontrasti yumusak gecislerden ve plakalardan gelir.
        // Alti Muhur kartlari kendi zeminini tasidigi icin koyu kalir.
        float lum = screen == "seals" ? 0.62f : screen == "tree" ? 0.80f : 0.92f;
        Color night = TempoUITheme.Hex(0x060409);
        RectTransform cover = Layer(root, set + "_back", back.rect.size, new Color(lum, lum * 0.97f, lum * 1.06f, 1f), "Back").rectTransform;
        var fit = cover.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; // sozlesme: fit = cover
        fit.aspectRatio = back.rect.width / back.rect.height;
        if (layered)
        {
            // P28: uc katman ayni karede. Agacta sis ve isik huzmesi dugumlerin altinda sakin kalir.
            RectTransform mid = Fill(Layer(cover, set + "_mid", Vector2.zero, new Color(0.90f, 0.88f, 0.95f, 1f), "Mid").rectTransform);
            float strength = screen == "tree" ? 0.55f : screen == "seals" ? 0.8f : 1f;
            mistTint.a *= strength;
            RectTransform mist = Fill(Layer(cover, set + "_mist", Vector2.zero, mistTint, "Mist").rectTransform);
            if (screen == "tree")
                UIGradients.Layer(root, "Calm", TempoUITheme.SoftGlow, new Vector2(0.12f, -0.25f), new Vector2(0.86f, 1.25f), TempoUITheme.WithAlpha(night, 0.38f));
            root.gameObject.AddComponent<UIAtmosphereDrift>().Bind(mid, mist);
        }
        else
        {
            RectTransform mist = Fill(Layer(root, set + "_mist", Vector2.zero, mistTint, "Mist").rectTransform);
            mist.anchorMax = new Vector2(1f, 0.42f);
        }
        UIGradients.Layer(root, "Vignette", UIGradients.Vignette, Vector2.zero, Vector2.one, TempoUITheme.WithAlpha(night, 0.88f));
        UIGradients.Layer(root, "ShadeTop", UIGradients.Vertical, new Vector2(0f, 0.72f), Vector2.one, TempoUITheme.WithAlpha(night, 0.90f), true);
        UIGradients.Layer(root, "ShadeBottom", UIGradients.Vertical, Vector2.zero, new Vector2(1f, 0.30f), TempoUITheme.WithAlpha(night, layered ? 0.62f : 0.80f));
        if (!layered) Decor(root, "p25_ruin", new Vector2(0.5f, 0f), 0.62f, 0.5f);
        return root;
    }

    /// <summary>Ebeveyni tam kaplar.</summary>
    private static RectTransform Fill(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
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
