using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menuler icin hareketli arka plan (stil panosu ana menu): siyah zemin, sagda morumsu karanlik,
/// capraz parlayan bicak cizgisi, yavas kayan mor/cyan glitch seritleri, yukselen kivilcimlar, tarama cizgileri ve vinyet.
/// Hepsi calisma aninda prosedurel uretilir; disaridan doku gerekmez. Zaman olceginden bagimsizdir.
/// Kurulum: Create(parentCanvasRect) — en arkaya, tam ekran yerlesir.
/// </summary>
[DisallowMultipleComponent]
public class TempoMenuBackdrop : MonoBehaviour
{
    [Range(0, 16)] public int glitchBars = 7;
    [Range(0, 60)] public int embers = 26;
    [Tooltip("Capraz bicak cizgisini goster.")]
    public bool showBlade = true;

    private struct Bar { public RectTransform rect; public Image img; public float speed; public float phase; public float baseAlpha; }
    private struct Ember { public RectTransform rect; public Image img; public float speed; public float drift; public float life; public float age; }

    private readonly List<Bar> bars = new List<Bar>();
    private readonly List<Ember> emberList = new List<Ember>();
    private RectTransform root;
    private Image bladeGlow;
    private Image blade;
    private RawImage scanlines;

    public static TempoMenuBackdrop Create(RectTransform parent)
    {
        var existing = parent.GetComponentInChildren<TempoMenuBackdrop>(true);
        if (existing != null) return existing;

        var go = new GameObject("TempoMenuBackdrop", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.transform.SetAsFirstSibling();
        Stretch((RectTransform)go.transform);
        go.AddComponent<LayoutElement>().ignoreLayout = true;
        return go.AddComponent<TempoMenuBackdrop>();
    }

    private void Start()
    {
        root = (RectTransform)transform;

        var baseImg = AddRaw("Base", BuildBaseTexture());
        Stretch(baseImg.rectTransform);

        if (showBlade)
        {
            bladeGlow = AddImage("BladeGlow", TempoUITheme.SoftGlow, TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.35f));
            PlaceBlade(bladeGlow.rectTransform, 46f);
            blade = AddImage("Blade", null, TempoUITheme.Cyan);
            PlaceBlade(blade.rectTransform, 5f);
        }

        for (int i = 0; i < glitchBars; i++)
        {
            var img = AddImage($"GlitchBar{i}", null, Color.clear);
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(Random.Range(0.45f, 0.95f), Random.Range(0.1f, 0.9f));
            r.sizeDelta = new Vector2(Random.Range(120f, 380f), Random.Range(2f, 5f));
            bars.Add(new Bar
            {
                rect = r, img = img,
                speed = Random.Range(-18f, 18f),
                phase = Random.Range(0f, 10f),
                baseAlpha = Random.Range(0.25f, 0.6f)
            });
            img.color = i % 2 == 0 ? TempoUITheme.Cyan : TempoUITheme.Violet;
        }

        for (int i = 0; i < embers; i++)
        {
            var img = AddImage($"Ember{i}", null, Color.clear);
            var e = new Ember { rect = img.rectTransform, img = img };
            ResetEmber(ref e, true);
            emberList.Add(e);
        }

        scanlines = AddRaw("Scanlines", BuildScanlineTexture());
        Stretch(scanlines.rectTransform);
        scanlines.color = new Color(1f, 1f, 1f, 0.08f);

        var vignette = AddRaw("Vignette", BuildVignetteTexture());
        Stretch(vignette.rectTransform);
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;
        Vector2 size = root.rect.size;
        // Tarama cizgileri ekran yuksekligine gore dosenir (4 px'te bir), kucuk bir kayma ile canli durur.
        if (scanlines != null)
            scanlines.uvRect = new Rect(0f, (t * 0.02f) % 1f, 1f, Mathf.Max(1f, size.y / 512f));

        for (int i = 0; i < bars.Count; i++)
        {
            var b = bars[i];
            var p = b.rect.anchoredPosition;
            p.x += b.speed * dt;
            if (Mathf.Abs(p.x) > size.x * 0.25f) b.speed = -b.speed;
            b.rect.anchoredPosition = p;
            // Titreme: cogu zaman sabit, ara ara sonup yanar.
            float flicker = Mathf.PerlinNoise(t * 1.3f, b.phase) > 0.32f ? 1f : 0.15f;
            var c = b.img.color;
            c.a = b.baseAlpha * flicker;
            b.img.color = c;
            bars[i] = b;
        }

        for (int i = 0; i < emberList.Count; i++)
        {
            var e = emberList[i];
            e.age += dt;
            if (e.age >= e.life) ResetEmber(ref e, false);
            var p = e.rect.anchoredPosition;
            p.y += e.speed * dt;
            p.x += Mathf.Sin(e.age * 1.7f + i) * e.drift * dt;
            e.rect.anchoredPosition = p;
            float k = e.age / e.life;
            var c = e.img.color;
            c.a = Mathf.Sin(k * Mathf.PI) * 0.8f;
            e.img.color = c;
            emberList[i] = e;
        }

        if (blade != null)
        {
            float pulse = 0.75f + Mathf.Sin(t * 2.1f) * 0.25f;
            blade.color = TempoUITheme.WithAlpha(TempoUITheme.Cyan, 0.65f + 0.35f * pulse);
            bladeGlow.color = TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.22f + 0.18f * pulse);
        }
    }

    private void ResetEmber(ref Ember e, bool randomAge)
    {
        e.rect.anchorMin = e.rect.anchorMax = new Vector2(Random.Range(0.4f, 1f), 0f);
        e.rect.anchoredPosition = new Vector2(0f, Random.Range(-20f, 200f));
        float s = Random.Range(2f, 4.5f);
        e.rect.sizeDelta = new Vector2(s, s);
        e.rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
        e.speed = Random.Range(18f, 55f);
        e.drift = Random.Range(6f, 22f);
        e.life = Random.Range(5f, 11f);
        e.age = randomAge ? Random.Range(0f, e.life) : 0f;
        e.img.color = TempoUITheme.WithAlpha(Random.value < 0.7f ? TempoUITheme.Violet : TempoUITheme.Cyan, 0f);
    }

    private void PlaceBlade(RectTransform r, float thickness)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.84f, 0.55f);
        r.sizeDelta = new Vector2(thickness, 560f);
        r.localRotation = Quaternion.Euler(0f, 0f, -20f);
    }

    private Image AddImage(string name, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(transform, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private RawImage AddRaw(string name, Texture2D tex)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(transform, false);
        var raw = go.GetComponent<RawImage>();
        raw.texture = tex;
        raw.raycastTarget = false;
        return raw;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    // ------------------------------------------------------------ prosedurel dokular

    private static Texture2D NewTex(string name, int w, int h, TextureWrapMode wrap)
    {
        return new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = name, wrapMode = wrap, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
        };
    }

    private static Texture2D BuildBaseTexture()
    {
        // Solda saf siyah, saga dogru morumsu karanlik (#0D0A16) ve sag ustte hafif mor hale.
        const int w = 128, h = 72;
        var tex = NewTex("TempoBackdropBase", w, h, TextureWrapMode.Clamp);
        Color left = TempoUITheme.Black;
        Color right = TempoUITheme.Hex(0x0D0A16);
        Color haze = TempoUITheme.Hex(0x1B1230);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float u = x / (float)(w - 1), v = y / (float)(h - 1);
            Color c = Color.Lerp(left, right, Mathf.SmoothStep(0.35f, 0.75f, u));
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.82f, 0.62f));
            c = Color.Lerp(c, haze, Mathf.Clamp01(1f - d / 0.45f) * 0.8f);
            px[y * w + x] = c;
        }
        tex.SetPixels(px);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D BuildScanlineTexture()
    {
        // 4 px'te bir koyu cizgi; ekranda doku bir kez yayilir, bu yuzden yuksek tutulur.
        const int w = 4, h = 512;
        var tex = NewTex("TempoScanlines", w, h, TextureWrapMode.Repeat);
        tex.filterMode = FilterMode.Point;
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            Color c = y % 4 == 0 ? new Color(0f, 0f, 0f, 1f) : new Color(1f, 1f, 1f, 0.05f);
            for (int x = 0; x < w; x++) px[y * w + x] = c;
        }
        tex.SetPixels(px);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D BuildVignetteTexture()
    {
        const int s = 64;
        var tex = NewTex("TempoVignette", s, s, TextureWrapMode.Clamp);
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
            float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy);
            float a = Mathf.SmoothStep(0.55f, 1.25f, d) * 0.85f;
            px[y * s + x] = new Color(0f, 0f, 0f, a);
        }
        tex.SetPixels(px);
        tex.Apply(false, true);
        return tex;
    }
}
