using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Kilitli satirin gorsel dili (defter seceneklerinin farki burada).</summary>
public enum PediaTraceMode
{
    /// <summary>Nabiz: duz bir kalp cizgisi; her sayac adimi cizgiye bir vurus ekler. Esik dolunca cizgi yaziya doner.</summary>
    Pulse = 0,
    /// <summary>Kirik: sayfada kapali bir catlak; sayac ilerledikce catlak soldan saga acilir.</summary>
    Crack = 1,
    /// <summary>Murekkep: bos noktalar; her adim bir noktayi doldurur.</summary>
    Ink = 2,
}

/// <summary>
/// Defterde henuz yazilmamis satirin izi (UI, varliksiz). progress 0..1 ve steps (esik, en cok MaxSteps) cizilir.
/// Oyuncu ne kadar kaldigini sayi okumadan gorur; sayi yine yanindaki kucuk etikette yazar.
/// </summary>
public class TempoPediaTrace : MaskableGraphic
{
    public const int MaxSteps = 15;

    public PediaTraceMode mode = PediaTraceMode.Pulse;
    [Range(0f, 1f)] public float progress;
    public int steps = 5;
    public Color filled = new Color(0.545f, 0.361f, 0.965f, 1f);
    public Color empty = new Color(1f, 1f, 1f, 0.16f);
    public float thickness = 2f;
    public int seed = 1;

    private static readonly List<Vector2> pts = new List<Vector2>();
    private static readonly List<bool> lit = new List<bool>();

    public void Set(PediaTraceMode m, float p, int stepCount, Color full, Color dim, int lineSeed)
    {
        mode = m;
        progress = Mathf.Clamp01(p);
        steps = Mathf.Clamp(stepCount, 1, MaxSteps);
        filled = full;
        empty = dim;
        seed = lineSeed;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        if (r.width < 4f || r.height < 4f) return;
        switch (mode)
        {
            case PediaTraceMode.Pulse: Pulse(vh, r); break;
            case PediaTraceMode.Crack: Crack(vh, r); break;
            default: Ink(vh, r); break;
        }
    }

    // Nabiz: her adimin ortasinda (dolmussa) kucuk bir P-QRS sekli, yoksa duz cizgi. Dolu kisim parlak.
    private void Pulse(VertexHelper vh, Rect r)
    {
        int n = Mathf.Clamp(steps, 1, MaxSteps);
        int done = Mathf.FloorToInt(progress * n + 0.0001f);
        float mid = r.center.y, amp = r.height * 0.46f, w = r.width / n;
        pts.Clear();
        lit.Clear();
        for (int i = 0; i < n; i++)
        {
            float x0 = r.xMin + i * w;
            bool on = i < done;
            Add(new Vector2(x0, mid), on);
            if (on)
            {
                Add(new Vector2(x0 + w * 0.30f, mid), true);
                Add(new Vector2(x0 + w * 0.38f, mid + amp * 0.18f), true);
                Add(new Vector2(x0 + w * 0.44f, mid), true);
                Add(new Vector2(x0 + w * 0.50f, mid - amp * 0.30f), true);
                Add(new Vector2(x0 + w * 0.56f, mid + amp), true);
                Add(new Vector2(x0 + w * 0.62f, mid - amp * 0.55f), true);
                Add(new Vector2(x0 + w * 0.68f, mid), true);
            }
        }
        Add(new Vector2(r.xMax, mid), false);
        Strip(vh, thickness);
        // Simdiki adimin yerinde kucuk bir imlec: "kalp burada"
        if (done < n)
        {
            float cx = r.xMin + done * w + w * 0.5f;
            Quad(vh, new Vector2(cx - 1.5f, mid - amp * 0.35f), new Vector2(cx + 1.5f, mid + amp * 0.35f), WithA(filled, 0.55f));
        }
    }

    // Kirik: sabit tohumlu zikzak; ilerleme kadar kisim parlak ve kalin, kalan kisim soluk ve ince. Dolu ucta kucuk bir dal.
    private void Crack(VertexHelper vh, Rect r)
    {
        var rng = new System.Random(seed);
        int segs = 18;
        float mid = r.center.y, amp = r.height * 0.42f;
        pts.Clear();
        lit.Clear();
        int cut = Mathf.RoundToInt(progress * segs);
        for (int i = 0; i <= segs; i++)
        {
            float x = Mathf.Lerp(r.xMin, r.xMax, i / (float)segs);
            float y = mid + (float)(rng.NextDouble() * 2.0 - 1.0) * amp * (i == 0 || i == segs ? 0.2f : 1f);
            Add(new Vector2(x, y), i <= cut && cut > 0);
        }
        Strip(vh, thickness);
        if (cut > 0 && cut < segs)
        {
            Vector2 tip = pts[cut];
            Vector2 a = tip + new Vector2(-6f, amp * 0.9f), b = tip + new Vector2(-5f, -amp * 0.8f);
            Segment(vh, tip, a, thickness * 0.6f, WithA(filled, 0.8f));
            Segment(vh, tip, b, thickness * 0.6f, WithA(filled, 0.6f));
        }
    }

    // Murekkep: n nokta; dolu olanlar tam, bos olanlar halka gibi soluk.
    private void Ink(VertexHelper vh, Rect r)
    {
        int n = Mathf.Clamp(steps, 1, MaxSteps);
        int done = Mathf.FloorToInt(progress * n + 0.0001f);
        float gap = Mathf.Min(r.width / n, 22f), size = Mathf.Min(r.height * 0.55f, gap * 0.55f);
        float y = r.center.y;
        for (int i = 0; i < n; i++)
        {
            float cx = r.xMin + gap * (i + 0.5f);
            Color c = i < done ? filled : empty;
            float s = i < done ? size : size * 0.7f;
            Diamond(vh, new Vector2(cx, y), s * 0.5f, c);
        }
    }

    private static void Add(Vector2 p, bool on)
    {
        pts.Add(p);
        lit.Add(on);
    }

    private void Strip(VertexHelper vh, float t)
    {
        for (int i = 0; i + 1 < pts.Count; i++)
        {
            bool on = lit[i] && lit[i + 1];
            Segment(vh, pts[i], pts[i + 1], on ? t * 1.35f : t * 0.8f, on ? filled : empty);
        }
    }

    private static Color WithA(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);

    private static void Segment(VertexHelper vh, Vector2 a, Vector2 b, float t, Color c)
    {
        Vector2 d = b - a;
        if (d.sqrMagnitude < 0.0001f) return;
        Vector2 n = new Vector2(-d.y, d.x).normalized * (t * 0.5f);
        int i = vh.currentVertCount;
        UIVertex v = UIVertex.simpleVert;
        v.color = c;
        v.position = a - n; vh.AddVert(v);
        v.position = a + n; vh.AddVert(v);
        v.position = b + n; vh.AddVert(v);
        v.position = b - n; vh.AddVert(v);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }

    private static void Quad(VertexHelper vh, Vector2 min, Vector2 max, Color c)
    {
        int i = vh.currentVertCount;
        UIVertex v = UIVertex.simpleVert;
        v.color = c;
        v.position = new Vector2(min.x, min.y); vh.AddVert(v);
        v.position = new Vector2(min.x, max.y); vh.AddVert(v);
        v.position = new Vector2(max.x, max.y); vh.AddVert(v);
        v.position = new Vector2(max.x, min.y); vh.AddVert(v);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }

    private static void Diamond(VertexHelper vh, Vector2 c, float s, Color col)
    {
        int i = vh.currentVertCount;
        UIVertex v = UIVertex.simpleVert;
        v.color = col;
        v.position = c + new Vector2(0f, s); vh.AddVert(v);
        v.position = c + new Vector2(s, 0f); vh.AddVert(v);
        v.position = c + new Vector2(0f, -s); vh.AddVert(v);
        v.position = c + new Vector2(-s, 0f); vh.AddVert(v);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }
}
