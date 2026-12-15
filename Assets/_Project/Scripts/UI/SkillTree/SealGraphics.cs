using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Muhur parcasi: halka diliminden (annulus) olusan, kenarlari kirik (catlak) cizilen uGUI grafigi.
/// Insan muhrunde catlaklarin ustunde duzenli onarim dikisleri, Iblis muhrunde alinan perk sayisiyla genisleyen isik sizintisi vardir.
/// Koordinatlar grafigin yerel merkezine gore pikseldir; RectTransform boyutu cizimi etkilemez (raycast kapali).
/// Mesh yalniz Configure/SetLeak cagrilinca yeniden kurulur.
/// CanvasRenderer zorunlulugu burada yazilmali: uGUI'de taban Graphic yalniz RectTransform ister (Image, RawImage ve TMP
/// kendileri bildirir). Bildirilmezse editorde Graphic.canvasRenderer sahte null tutar ve bileseni hic eklemez.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class SealArcGraphic : MaskableGraphic
{
    public float innerR = 100f, outerR = 200f, startDeg = 0f, endDeg = 90f;
    public float jagAmpDeg = 2f;
    public int jagSeed = 1;
    public Color fillColor = new Color(0.1f, 0.1f, 0.1f, 1f);
    public Color edgeColor = Color.white;
    public float edgeWidth = 2f;
    public Color rimColor = new Color(1f, 1f, 1f, 0.3f);
    public float rimWidth = 2f;
    public Color stitchColor = new Color(0f, 0f, 0f, 0f);
    public float stitchLen = 10f;
    public Color leakColor = new Color(0f, 0f, 0f, 0f);
    public float leakWidth;

    private const int Rings = 7;

    public void Configure(float inner, float outer, float start, float end, int seed, float jagDeg)
    {
        innerR = inner; outerR = outer; startDeg = start; endDeg = end; jagSeed = seed; jagAmpDeg = jagDeg;
        raycastTarget = false;
        SetVerticesDirty();
    }

    public void SetLeak(Color c, float width)
    {
        if (leakColor == c && Mathf.Approximately(leakWidth, width)) return;
        leakColor = c; leakWidth = width;
        SetVerticesDirty();
    }

    private bool FullCircle { get { return endDeg - startDeg >= 359.9f; } }

    private float Jag(int ring, int side)
    {
        if (FullCircle) return 0f;
        uint h = (uint)(jagSeed * 73856093) ^ (uint)(ring * 19349663) ^ (uint)(side * 83492791);
        h ^= h << 13; h ^= h >> 17; h ^= h << 5;
        float n = (h % 1000u) / 500f - 1f;
        float taper = (ring == 0 || ring == Rings) ? 0.35f : 1f;
        return n * jagAmpDeg * taper;
    }

    private Vector2 P(float r, float deg)
    {
        float a = deg * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
    }

    private float EdgeAngle(int ring, int side) { return side == 0 ? startDeg + Jag(ring, 0) : endDeg - Jag(ring, 1); }

    private float RingR(int i) { return Mathf.Lerp(innerR, outerR, i / (float)Rings); }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Color tint = color;
        float span = endDeg - startDeg;
        int cols = Mathf.Max(2, Mathf.CeilToInt(span / 3f));

        // dolgu
        Color32 fill = Mul(fillColor, tint);
        for (int i = 0; i <= Rings; i++)
        {
            float r = RingR(i);
            float a0 = EdgeAngle(i, 0), a1 = EdgeAngle(i, 1);
            for (int j = 0; j <= cols; j++)
                vh.AddVert(P(r, Mathf.Lerp(a0, a1, j / (float)cols)), fill, Vector4.zero);
        }
        int w = cols + 1;
        for (int i = 0; i < Rings; i++)
            for (int j = 0; j < cols; j++)
            {
                int a = i * w + j, b = a + 1, c = a + w, d = c + 1;
                vh.AddTriangle(a, c, b);
                vh.AddTriangle(b, c, d);
            }

        // dis kenar (jant) ve ic kenar
        Color32 rim = Mul(rimColor, tint);
        Arc(vh, outerR - rimWidth * 0.5f, EdgeAngle(Rings, 0), EdgeAngle(Rings, 1), rimWidth, rim, cols);
        Arc(vh, innerR + rimWidth * 0.25f, EdgeAngle(0, 0), EdgeAngle(0, 1), rimWidth * 0.5f, rim, cols);

        if (FullCircle) return;

        // catlak kenarlari, sizinti ve dikisler
        Color32 edge = Mul(edgeColor, tint);
        Color32 leak = Mul(leakColor, tint);
        Color32 clear = leak; clear.a = 0;
        Color32 stitch = Mul(stitchColor, tint);
        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i < Rings; i++)
            {
                Vector2 p0 = P(RingR(i), EdgeAngle(i, side));
                Vector2 p1 = P(RingR(i + 1), EdgeAngle(i + 1, side));
                if (leak.a > 0 && leakWidth > 0.1f) Glow(vh, p0, p1, leakWidth, leak, clear);
                Quad(vh, p0, p1, edgeWidth, edge, edge);

                if (stitch.a > 0)
                {
                    Vector2 m = (p0 + p1) * 0.5f;
                    float ma = Mathf.Atan2(m.y, m.x);
                    Vector2 outward = side == 0 ? new Vector2(Mathf.Sin(ma), -Mathf.Cos(ma)) : new Vector2(-Mathf.Sin(ma), Mathf.Cos(ma));
                    Quad(vh, m - outward * stitchLen * 0.45f, m + outward * stitchLen, 2.2f, stitch, stitch);
                }
            }
        }
    }

    private void Arc(VertexHelper vh, float r, float a0, float a1, float width, Color32 c, int cols)
    {
        for (int j = 0; j < cols; j++)
        {
            Vector2 p0 = P(r, Mathf.Lerp(a0, a1, j / (float)cols));
            Vector2 p1 = P(r, Mathf.Lerp(a0, a1, (j + 1) / (float)cols));
            Quad(vh, p0, p1, width, c, c);
        }
    }

    internal static void Quad(VertexHelper vh, Vector2 a, Vector2 b, float width, Color32 ca, Color32 cb)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 0.001f) return;
        Vector2 n = new Vector2(-d.y, d.x) / len * (width * 0.5f);
        int i = vh.currentVertCount;
        vh.AddVert(a - n, ca, Vector4.zero);
        vh.AddVert(a + n, ca, Vector4.zero);
        vh.AddVert(b + n, cb, Vector4.zero);
        vh.AddVert(b - n, cb, Vector4.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }

    /// <summary>Ortasi dolu, iki yana sonen genis serit (isik sizintisi / damar halesi).</summary>
    internal static void Glow(VertexHelper vh, Vector2 a, Vector2 b, float width, Color32 core, Color32 clear)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 0.001f) return;
        Vector2 n = new Vector2(-d.y, d.x) / len * (width * 0.5f);
        int i = vh.currentVertCount;
        vh.AddVert(a - n, clear, Vector4.zero);
        vh.AddVert(a, core, Vector4.zero);
        vh.AddVert(a + n, clear, Vector4.zero);
        vh.AddVert(b - n, clear, Vector4.zero);
        vh.AddVert(b, core, Vector4.zero);
        vh.AddVert(b + n, clear, Vector4.zero);
        vh.AddTriangle(i, i + 1, i + 4); vh.AddTriangle(i, i + 4, i + 3);
        vh.AddTriangle(i + 1, i + 2, i + 5); vh.AddTriangle(i + 1, i + 5, i + 4);
    }

    internal static Color32 Mul(Color a, Color b) { return new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a * b.a); }
}

/// <summary>Damar durumu: karanlik kil catlak, alinabilir hafif isik, alinmis nabiz, on kosul yolu aydinlatmasi.</summary>
public enum VeinMode : byte { Locked, Purchasable, Owned, Highlight, Hidden }

/// <summary>
/// Yasayan damarlar: cekirdekten dugumlere giden cizgiler. Alinmis damarda disa akan nabiz dalgasi (olceksiz zaman),
/// alinabilir damarda yavas soluk alip verme, kilitli damarda ince karanlik catlak. Her parca kisa alt parcalara bolunur;
/// parlaklik cekirdekten uzakliga gore hesaplanir. Kare basina bellek ayirmaz: parca listesi bir kez kurulur,
/// Tick yalniz faz degerini ilerletip mesh'i kirli isaretler.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class SealVeinGraphic : MaskableGraphic
{
    private struct Seg
    {
        public Vector2 a, b;
        public float d0;
        public VeinMode mode;
    }

    private readonly List<Seg> segs = new List<Seg>(16);
    public Color ownedColor = Color.white;
    public Color purchColor = new Color(1f, 1f, 1f, 0.5f);
    public Color lockedColor = new Color(1f, 1f, 1f, 0.12f);
    public Color highlightColor = Color.white;
    /// <summary>Seviye asamasina gore nabiz kazanci (0 karanlik .. 1 tamam).</summary>
    public float stageGain = 0.5f;
    private float phase;
    private bool animated;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    public int Add(Vector2 a, Vector2 b, float distanceAtA)
    {
        segs.Add(new Seg { a = a, b = b, d0 = distanceAtA, mode = VeinMode.Locked });
        SetVerticesDirty();
        return segs.Count - 1;
    }

    public void SetMode(int index, VeinMode mode)
    {
        if (index < 0 || index >= segs.Count || segs[index].mode == mode) return;
        Seg s = segs[index];
        s.mode = mode;
        segs[index] = s;
        SetVerticesDirty();
    }

    /// <summary>Animasyonu ilerletir (olceksiz zaman). Hareketli parca yoksa mesh'e dokunmaz.</summary>
    public void Tick(float unscaledTime, float speed)
    {
        bool any = false;
        for (int i = 0; i < segs.Count; i++)
            if (segs[i].mode == VeinMode.Owned || segs[i].mode == VeinMode.Purchasable || segs[i].mode == VeinMode.Highlight) { any = true; break; }
        animated = any;
        if (!any) return;
        phase = unscaledTime * speed;
        SetVerticesDirty();
    }

    private float Pulse(float d)
    {
        float s = Mathf.Sin((d / 150f - phase) * 6.2831853f);
        s = s > 0f ? s * s * s : 0f;
        return s;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Color tint = color;
        float breath = 0.5f + 0.5f * Mathf.Sin(phase * 2.2f);
        for (int i = 0; i < segs.Count; i++)
        {
            Seg s = segs[i];
            if (s.mode == VeinMode.Hidden) continue;
            Vector2 d = s.b - s.a;
            float len = d.magnitude;
            if (len < 0.5f) continue;
            int pieces = s.mode == VeinMode.Locked ? 1 : Mathf.Max(1, Mathf.CeilToInt(len / 14f));
            float width = s.mode == VeinMode.Owned ? 5.5f : s.mode == VeinMode.Highlight ? 6.5f : s.mode == VeinMode.Purchasable ? 3.6f : 2.4f;
            // UI-03C-R2: her damar tasa oyulmus koyu bir yuvada akar; kilitli yol da tas dokusunda kaybolmaz.
            Color32 groove = SealArcGraphic.Mul(new Color(0.02f, 0.01f, 0.03f, 0.78f), tint);
            SealArcGraphic.Quad(vh, s.a, s.b, width + 5f, groove, groove);
            for (int p = 0; p < pieces; p++)
            {
                float t0 = p / (float)pieces, t1 = (p + 1) / (float)pieces;
                Vector2 a = s.a + d * t0, b = s.a + d * t1;
                Color ca = ColorAt(s.mode, s.d0 + len * t0, breath);
                Color cb = ColorAt(s.mode, s.d0 + len * t1, breath);
                Color32 a32 = SealArcGraphic.Mul(ca, tint), b32 = SealArcGraphic.Mul(cb, tint);
                if (s.mode != VeinMode.Locked)
                {
                    Color32 ga = a32; ga.a = (byte)(ga.a * 0.42f);
                    Color32 gb = b32; gb.a = (byte)(gb.a * 0.42f);
                    Color32 clear = ga; clear.a = 0;
                    SealArcGraphic.Glow(vh, a, b, width * 4f, ga, clear);
                }
                SealArcGraphic.Quad(vh, a, b, width, a32, b32);
            }
        }
    }

    private Color ColorAt(VeinMode m, float dist, float breath)
    {
        switch (m)
        {
            case VeinMode.Owned:
            {
                float k = 0.45f + 0.55f * Pulse(dist) * (0.4f + 0.6f * stageGain);
                Color c = ownedColor; return new Color(c.r * (0.6f + 0.4f * k), c.g * (0.6f + 0.4f * k), c.b * (0.6f + 0.4f * k), c.a * Mathf.Clamp01(0.55f + 0.45f * k));
            }
            case VeinMode.Highlight:
            {
                float k = 0.75f + 0.25f * Pulse(dist);
                Color c = highlightColor; return new Color(c.r, c.g, c.b, c.a * k);
            }
            case VeinMode.Purchasable:
            {
                Color c = purchColor; return new Color(c.r, c.g, c.b, c.a * (0.55f + 0.45f * breath));
            }
            default:
                return lockedColor;
        }
    }

    public bool IsAnimated { get { return animated; } }
}
