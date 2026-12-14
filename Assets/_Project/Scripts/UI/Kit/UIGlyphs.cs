using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sinif A mikro ikonlar (UI-01 §4.1): tek renkli, koddan cizilen kilit, tik, carpi, uyari, ok, elmas, halka. Beyaz cizilir,
/// rengi Image.color verir. P13 vektor ikonlari gelince ayni adla Resources/UI/Kit/ui_p13_&lt;ad&gt;.png yuvasindan okunur.
/// </summary>
public static class UIGlyphs
{
    public enum Kind { Lock, Check, Cross, Warning, ArrowLeft, ArrowRight, Diamond, Ring, Info, Disc,
        // UI-03 savas eylemleri (P8 gelene kadar kalici yer tutucu; Es muzikal sus isaretidir)
        Strike, Dash, Parry, Clash, Rest, Hourglass }

    private static readonly Dictionary<Kind, Sprite> cache = new Dictionary<Kind, Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => cache.Clear();

    public static Sprite Get(Kind k)
    {
        if (cache.TryGetValue(k, out var s) && s != null) return s;
        var tex = Resources.Load<Texture2D>(UIArtSlots.Folder + "ui_p13_" + k.ToString().ToLowerInvariant());
        s = tex != null
            ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f)
            : Draw(k);
        cache[k] = s;
        return s;
    }

    private static Sprite Draw(Kind k)
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            name = "Glyph " + k, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
        };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f; // -1..1, y yukari
            float a = Mathf.Clamp01(Coverage(k, u, v) * n * 0.5f);
            px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        s.hideFlags = HideFlags.DontSave;
        return s;
    }

    // Isaretli uzaklik benzeri kapsama: pozitif = iceride (birim -1..1 olcegi).
    private static float Coverage(Kind k, float u, float v)
    {
        const float w = 0.11f; // cizgi kalinligi
        switch (k)
        {
            case Kind.Lock:
            {
                float body = Mathf.Min(0.55f - Mathf.Abs(u), 0.42f - Mathf.Abs(v + 0.28f));
                float r = Mathf.Sqrt(u * u + (v - 0.18f) * (v - 0.18f));
                float shackle = v > 0.14f ? w - Mathf.Abs(r - 0.32f) : Mathf.Min(w - Mathf.Abs(Mathf.Abs(u) - 0.32f), v - 0.0f);
                return Mathf.Max(body, shackle);
            }
            case Kind.Check:
                return Mathf.Max(Seg(u, v, -0.6f, 0f, -0.15f, -0.45f, w), Seg(u, v, -0.15f, -0.45f, 0.65f, 0.5f, w));
            case Kind.Cross:
                return Mathf.Max(Seg(u, v, -0.55f, -0.55f, 0.55f, 0.55f, w), Seg(u, v, -0.55f, 0.55f, 0.55f, -0.55f, w));
            case Kind.Warning:
            {
                float tri = Mathf.Max(Mathf.Max(Seg(u, v, -0.75f, -0.6f, 0.75f, -0.6f, w * 0.8f), Seg(u, v, -0.75f, -0.6f, 0f, 0.72f, w * 0.8f)),
                    Seg(u, v, 0.75f, -0.6f, 0f, 0.72f, w * 0.8f));
                float bar = Seg(u, v, 0f, 0.3f, 0f, -0.15f, w * 0.8f);
                float dot = 0.09f - Mathf.Sqrt(u * u + (v + 0.38f) * (v + 0.38f));
                return Mathf.Max(tri, Mathf.Max(bar, dot));
            }
            case Kind.ArrowLeft: return Mathf.Max(Seg(u, v, 0.25f, 0.55f, -0.3f, 0f, w), Seg(u, v, -0.3f, 0f, 0.25f, -0.55f, w));
            case Kind.ArrowRight: return Mathf.Max(Seg(u, v, -0.25f, 0.55f, 0.3f, 0f, w), Seg(u, v, 0.3f, 0f, -0.25f, -0.55f, w));
            case Kind.Diamond: return 0.62f - (Mathf.Abs(u) + Mathf.Abs(v));
            case Kind.Strike:
                return Mathf.Max(Mathf.Max(Seg(u, v, -0.45f, -0.45f, 0.62f, 0.62f, w * 1.1f), Seg(u, v, -0.62f, -0.12f, -0.12f, -0.62f, w)),
                    Seg(u, v, -0.42f, -0.42f, -0.68f, -0.68f, w * 1.2f));
            case Kind.Dash:
                return Mathf.Max(Mathf.Max(Mathf.Max(Seg(u, v, -0.72f, 0.32f, -0.12f, 0.32f, w * 0.8f), Seg(u, v, -0.85f, 0f, -0.02f, 0f, w * 0.8f)),
                    Seg(u, v, -0.72f, -0.32f, -0.12f, -0.32f, w * 0.8f)), Mathf.Max(Seg(u, v, 0.12f, 0.52f, 0.62f, 0f, w), Seg(u, v, 0.62f, 0f, 0.12f, -0.52f, w)));
            case Kind.Parry:
                return Mathf.Max(Mathf.Max(Mathf.Max(Seg(u, v, -0.55f, 0.58f, 0.55f, 0.58f, w), Seg(u, v, -0.55f, 0.58f, -0.5f, -0.05f, w)),
                    Mathf.Max(Seg(u, v, 0.55f, 0.58f, 0.5f, -0.05f, w), Seg(u, v, -0.5f, -0.05f, 0f, -0.72f, w))), Seg(u, v, 0.5f, -0.05f, 0f, -0.72f, w));
            case Kind.Clash:
                return Mathf.Max(Mathf.Max(Seg(u, v, -0.75f, 0f, 0.75f, 0f, w * 0.7f), Seg(u, v, 0f, -0.75f, 0f, 0.75f, w * 0.7f)),
                    Mathf.Max(Seg(u, v, -0.45f, -0.45f, 0.45f, 0.45f, w * 0.7f), Seg(u, v, -0.45f, 0.45f, 0.45f, -0.45f, w * 0.7f)));
            case Kind.Rest: // ceyrek sus (muzik): zikzak govde + alt kivrim
                return Mathf.Max(Mathf.Max(Mathf.Max(Seg(u, v, -0.12f, 0.82f, 0.24f, 0.4f, w), Seg(u, v, 0.24f, 0.4f, -0.16f, 0.04f, w * 1.45f)),
                    Mathf.Max(Seg(u, v, -0.16f, 0.04f, 0.22f, -0.32f, w), Seg(u, v, 0.22f, -0.32f, -0.2f, -0.4f, w))), Seg(u, v, -0.2f, -0.4f, 0.02f, -0.78f, w));
            case Kind.Hourglass:
                return Mathf.Max(Mathf.Max(Mathf.Max(Seg(u, v, -0.45f, 0.65f, 0.45f, 0.65f, w), Seg(u, v, -0.45f, -0.65f, 0.45f, -0.65f, w)),
                    Mathf.Max(Seg(u, v, -0.38f, 0.62f, 0.38f, -0.62f, w * 0.8f), Seg(u, v, 0.38f, 0.62f, -0.38f, -0.62f, w * 0.8f))), 0f - 1f);
            case Kind.Ring: return w - Mathf.Abs(Mathf.Sqrt(u * u + v * v) - 0.7f);
            case Kind.Disc: return 0.94f - Mathf.Sqrt(u * u + v * v);
            case Kind.Info:
            {
                float ring = w * 0.8f - Mathf.Abs(Mathf.Sqrt(u * u + v * v) - 0.78f);
                float bar = Seg(u, v, 0f, 0.15f, 0f, -0.45f, w);
                float dot = 0.1f - Mathf.Sqrt(u * u + (v - 0.4f) * (v - 0.4f));
                return Mathf.Max(ring, Mathf.Max(bar, dot));
            }
        }
        return -1f;
    }

    private static float Seg(float px, float py, float ax, float ay, float bx, float by, float w)
    {
        float vx = bx - ax, vy = by - ay, wx = px - ax, wy = py - ay;
        float t = Mathf.Clamp01((wx * vx + wy * vy) / (vx * vx + vy * vy));
        float dx = wx - vx * t, dy = wy - vy * t;
        return w - Mathf.Sqrt(dx * dx + dy * dy);
    }
}
