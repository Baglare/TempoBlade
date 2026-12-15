using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI-03C-R2 yumusak isik dokulari (yordamsal, beyaz + alfa; renk Image'dan gelir): duz siyah bantlarin ve kutu zeminlerinin
/// yerine sahneyi karartan/aydinlatan gecisler. Sanat degildir; Astra katmanlarini ayni isikta birlestiren atmosfer malzemesidir.
/// </summary>
public static class UIGradients
{
    private static Sprite horizontal, vertical, vignette, beam, radial;

    /// <summary>Solda dolu, saga dogru soner (secili satir).</summary>
    public static Sprite Horizontal => horizontal != null ? horizontal : (horizontal = Make("TempoFadeH", 128, 4, (u, v) => Smooth(1f - u)));

    /// <summary>Altta dolu, yukari dogru soner (ust kenar icin y olcegi -1).</summary>
    public static Sprite Vertical => vertical != null ? vertical : (vertical = Make("TempoFadeV", 4, 256, (u, v) => Smooth(1f - v)));

    /// <summary>Merkezi acik, kenarlari dolu.</summary>
    public static Sprite Vignette => vignette != null ? vignette : (vignette = Make("TempoVignette", 256, 256, (u, v) =>
    {
        float x = u * 2f - 1f, y = v * 2f - 1f;
        return Smooth(Mathf.InverseLerp(0.45f, 1.30f, Mathf.Sqrt(x * x + y * y)));
    }));

    /// <summary>Merkezi dolu, kenara yumusak soner (kalbin ve secili yuvanin isigi).</summary>
    public static Sprite Radial => radial != null ? radial : (radial = Make("TempoRadial", 128, 128, (u, v) =>
        Smooth(1f - Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f)));

    /// <summary>Dikey isik huzmesi: ortada sicak cekirdek, yanlara ve uclara soner.</summary>
    public static Sprite Beam => beam != null ? beam : (beam = Make("TempoBeam", 128, 256, (u, v) =>
    {
        float x = (u * 2f - 1f) / Mathf.Lerp(0.30f, 0.46f, 1f - v);
        float body = Mathf.Exp(-x * x * 2.2f);
        float side = 1f - Mathf.Abs(u * 2f - 1f);
        return body * Smooth(Mathf.Clamp01(side * 4f)) * Smooth(Mathf.Clamp01(v / 0.22f)) * Smooth(Mathf.Clamp01((1f - v) / 0.35f));
    }));

    private static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    private static Sprite Make(string name, int w, int h, System.Func<float, float, float> alpha)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha((x + 0.5f) / w, (y + 0.5f) / h)) * 255f));
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        s.name = name;
        s.hideFlags = HideFlags.DontSave;
        return s;
    }

    /// <summary>Verilen capa araligini kaplayan gecis katmani (isaretci almaz, yerlesim gruplarina girmez).</summary>
    public static Image Layer(Transform parent, string name, Sprite sprite, Vector2 min, Vector2 max, Color color, bool flipY = false)
    {
        Image img = TempoCanvasFactory.Image(parent, name, sprite, color);
        img.raycastTarget = false;
        img.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = min; rt.anchorMax = max;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        if (flipY) rt.localScale = new Vector3(1f, -1f, 1f);
        return img;
    }
}
