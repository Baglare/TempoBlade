using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Alti eksenli Silah Kimligi cizelgesi (tek Graphic, kendi agini cizer). Ag: uc altigen halka ve alti kol. Her seri bir
/// cokgendir: istege bagli saydam dolgu, kenar (duz ya da kesik) ve kose noktalari. Ilk serinin zaaf ekseninde cokgenin
/// kosesinden disari kizil bir catlak cizilir: silahin kirildigi yer. Degerler degisince cokgen eski seklinden yenisine
/// kisa bir sure akar (olcekten bagimsiz zamanla; duraklatilmis pencerelerde de calisir).
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class WeaponIdentityChart : MaskableGraphic
{
    public struct Series
    {
        public float[] axes;
        public Color fill;      // a = 0: dolgu yok
        public Color edge;
        public bool dashed;
        public float edgeWidth;
    }

    private const int N = WeaponIdentityMath.AxisCount;
    private const float MinRadius01 = 0.06f;   // sifir eksen merkeze cokmesin
    private const float MorphSeconds = 0.28f;

    public Color gridColor = new Color(1f, 1f, 1f, 0.12f);
    public Color crackColor = TempoUITheme.Crimson;
    public float labelGap = 16f;
    public float labelSize = 13f;

    private readonly List<Series> series = new List<Series>();
    private readonly List<float[]> shown = new List<float[]>();
    private readonly List<float[]> from = new List<float[]>();
    private float morph = 1f;
    private int crackAxis = -1, strongAxis = -1, crackSeries;
    // UI-03C: eksen adinin altinda sayi (0-100); karsilastirmada hedef serinin degeri ve tabana gore farki (+yesil / -kizil).
    private int valueSeries, baseSeries = -1;
    private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[N];

    public int CrackAxis => crackAxis;
    public int SeriesCount => series.Count;
    public float[] SeriesAxes(int i) => i >= 0 && i < series.Count ? series[i].axes : null;

    public static WeaponIdentityChart Create(RectTransform parent, float height)
    {
        GameObject go = new GameObject("IdentityChart", typeof(RectTransform), typeof(CanvasRenderer), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        WeaponIdentityChart chart = go.AddComponent<WeaponIdentityChart>();
        chart.raycastTarget = false;
        LayoutElement le = go.GetComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = height;
        chart.BuildLabels();
        return chart;
    }

    /// <summary>
    /// Serileri koyar (ilki once cizilir, sonrakiler ustune). crack/strong: anlatilan silahin zaaf ve guclu ekseni;
    /// crackOn: catlagin cizilecegi seri (anlatilan silahin cokgeni).
    /// </summary>
    public void SetSeries(IList<Series> list, int crack, int strong, int crackOn = 0, int valueOn = 0, int deltaBase = -1)
    {
        valueSeries = Mathf.Clamp(valueOn, 0, Mathf.Max(0, list.Count - 1));
        baseSeries = deltaBase >= 0 && deltaBase < list.Count && deltaBase != valueSeries ? deltaBase : -1;
        from.Clear();
        for (int i = 0; i < list.Count; i++)
        {
            float[] prev = i < shown.Count ? shown[i] : null;
            from.Add(prev != null ? (float[])prev.Clone() : Filled(MinRadius01));
        }
        series.Clear();
        shown.Clear();
        for (int i = 0; i < list.Count; i++)
        {
            series.Add(list[i]);
            shown.Add((float[])from[i].Clone());
        }
        crackAxis = crack;
        strongAxis = strong;
        crackSeries = Mathf.Clamp(crackOn, 0, Mathf.Max(0, list.Count - 1));
        morph = 0f;
        RefreshLabels();
        SetVerticesDirty();
    }

    private static float[] Filled(float v)
    {
        float[] a = new float[N];
        for (int i = 0; i < N; i++) a[i] = v;
        return a;
    }

    private void Update()
    {
        if (morph >= 1f) return;
        morph = Mathf.Min(1f, morph + Time.unscaledDeltaTime / MorphSeconds);
        float t = 1f - (1f - morph) * (1f - morph) * (1f - morph);
        for (int s = 0; s < series.Count; s++)
            for (int i = 0; i < N; i++)
                shown[s][i] = Mathf.Lerp(from[s][i], Axis(series[s].axes, i), t);
        SetVerticesDirty();
    }

    private static float Axis(float[] a, int i) => a != null && i < a.Length ? Mathf.Max(MinRadius01, Mathf.Clamp01(a[i])) : MinRadius01;

    // ---------------------------------------------------------------- geometri

    private Vector2 Center => rectTransform.rect.center;
    // Etiketler iki satir (ad + sayi): dikeyde iki satirlik pay birakilir.
    private float Radius => Mathf.Max(8f, Mathf.Min(rectTransform.rect.width * 0.5f - 58f, rectTransform.rect.height * 0.5f - labelGap - labelSize * 2.4f));

    /// <summary>Eksen degeri 0-100 (test ve etiket).</summary>
    public static int Score(float v01) => Mathf.RoundToInt(Mathf.Clamp01(v01) * 100f);

    /// <summary>Eksen etiketinin metni (ad + sayi + fark): test icin.</summary>
    public string AxisLabel(int i) => i >= 0 && i < N && labels[i] != null ? labels[i].text : string.Empty;

    /// <summary>Eksen yonu: tepeden baslar, saat yonunde.</summary>
    private static Vector2 Dir(int i)
    {
        float a = Mathf.PI * 0.5f - i * Mathf.PI * 2f / N;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    }

    private Vector2 Point(int axis, float v01) => Center + Dir(axis) * Radius * v01;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (rectTransform.rect.width < 4f) return;

        // Ag: halkalar ve kollar
        for (int ring = 1; ring <= 3; ring++)
        {
            float r = ring / 3f;
            Color c = ring == 3 ? gridColor * new Color(1f, 1f, 1f, 1.6f) : gridColor;
            for (int i = 0; i < N; i++)
                Segment(vh, Point(i, r), Point((i + 1) % N, r), 1f, c);
        }
        for (int i = 0; i < N; i++)
            Segment(vh, Center, Point(i, 1f), 1f, gridColor);

        for (int s = 0; s < series.Count; s++)
        {
            Series ser = series[s];
            float[] v = shown[s];
            if (ser.fill.a > 0.001f)
            {
                int c0 = vh.currentVertCount;
                vh.AddVert(Center, ser.fill, Vector2.zero);
                for (int i = 0; i < N; i++)
                    vh.AddVert(Point(i, v[i]), ser.fill, Vector2.zero);
                for (int i = 0; i < N; i++)
                    vh.AddTriangle(c0, c0 + 1 + i, c0 + 1 + (i + 1) % N);
            }
            float w = ser.edgeWidth > 0f ? ser.edgeWidth : 2f;
            for (int i = 0; i < N; i++)
            {
                Vector2 a = Point(i, v[i]), b = Point((i + 1) % N, v[(i + 1) % N]);
                if (ser.dashed) Dashes(vh, a, b, w, ser.edge, 6f, 4f);
                else Segment(vh, a, b, w, ser.edge);
            }
            for (int i = 0; i < N; i++)
                Diamond(vh, Point(i, v[i]), ser.dashed ? 2.2f : 3f, ser.edge);
        }

        if (series.Count > 0 && crackAxis >= 0 && crackAxis < N)
            Crack(vh, crackAxis, shown[crackSeries][crackAxis]);
    }

    /// <summary>Zaaf catlagi: kosede bir kirik ve disari dogru kirik cizgi (yon degistiren uc parca, incelerek).</summary>
    private void Crack(VertexHelper vh, int axis, float v01)
    {
        Vector2 d = Dir(axis), n = new Vector2(-d.y, d.x);
        Vector2 p0 = Point(axis, v01);
        float u = Radius * 0.16f;
        Vector2 p1 = p0 + d * u + n * u * 0.55f;
        Vector2 p2 = p1 + d * u * 0.8f - n * u * 0.75f;
        Vector2 p3 = p2 + d * u * 0.7f + n * u * 0.35f;
        Segment(vh, p0, p1, 2.2f, crackColor);
        Segment(vh, p1, p2, 1.7f, crackColor);
        Segment(vh, p2, p3, 1.1f, crackColor);
        Segment(vh, p1, p1 - n * u * 0.45f + d * u * 0.2f, 1f, crackColor); // yan kilcal
        Diamond(vh, p0, 3.6f, crackColor);
    }

    private static void Segment(VertexHelper vh, Vector2 a, Vector2 b, float width, Color c)
    {
        Vector2 d = b - a;
        if (d.sqrMagnitude < 0.0001f) return;
        Vector2 n = new Vector2(-d.y, d.x).normalized * (width * 0.5f);
        int i = vh.currentVertCount;
        vh.AddVert(a - n, c, Vector2.zero);
        vh.AddVert(a + n, c, Vector2.zero);
        vh.AddVert(b + n, c, Vector2.zero);
        vh.AddVert(b - n, c, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }

    private static void Dashes(VertexHelper vh, Vector2 a, Vector2 b, float width, Color c, float dash, float gap)
    {
        float len = Vector2.Distance(a, b);
        Vector2 dir = (b - a) / Mathf.Max(0.001f, len);
        for (float t = 0f; t < len; t += dash + gap)
            Segment(vh, a + dir * t, a + dir * Mathf.Min(len, t + dash), width, c);
    }

    private static void Diamond(VertexHelper vh, Vector2 p, float r, Color c)
    {
        int i = vh.currentVertCount;
        vh.AddVert(p + new Vector2(0f, r), c, Vector2.zero);
        vh.AddVert(p + new Vector2(r, 0f), c, Vector2.zero);
        vh.AddVert(p + new Vector2(0f, -r), c, Vector2.zero);
        vh.AddVert(p + new Vector2(-r, 0f), c, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }

    // ---------------------------------------------------------------- eksen adlari

    private void BuildLabels()
    {
        for (int i = 0; i < N; i++)
        {
            GameObject go = new GameObject("Axis_" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(transform, false);
            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset font = TempoUITheme.GetFont(TempoUITheme.FontRole.Body);
            if (font != null) t.font = font;
            t.text = WeaponIdentityMath.AxisNames[i];
            t.fontSize = labelSize;
            t.richText = true;
            t.lineSpacing = -8f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            RectTransform rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(120f, labelSize * 2.8f);
            labels[i] = t;
        }
        RefreshLabels();
    }

    private void RefreshLabels()
    {
        for (int i = 0; i < N; i++)
        {
            TextMeshProUGUI t = labels[i];
            if (t == null) continue;
            bool weak = i == crackAxis, strong = i == strongAxis;
            t.color = weak ? crackColor : strong ? AtelierKit.Fore : AtelierKit.Dim;
            t.fontStyle = FontStyles.Normal;
            string name = weak || strong ? "<b>" + WeaponIdentityMath.AxisNames[i] + "</b>" : WeaponIdentityMath.AxisNames[i];
            t.text = series.Count == 0 ? name : name + "\n" + ValueText(i);
        }
        PlaceLabels();
    }

    private string ValueText(int i)
    {
        int v = Score(Axis(series[valueSeries].axes, i));
        string text = "<size=125%><b><color=" + AtelierKit.Hex(AtelierKit.Fore) + ">" + v + "</color></b></size>";
        if (baseSeries < 0) return text;
        int d = v - Score(Axis(series[baseSeries].axes, i));
        if (d == 0) return text + " <color=" + AtelierKit.Hex(AtelierKit.Dim) + ">=</color>";
        return text + " <color=" + AtelierKit.Hex(d > 0 ? AtelierKit.Good : AtelierKit.Crimson) + ">" + (d > 0 ? "+" : "-") + Mathf.Abs(d) + "</color>";
    }

    protected override void OnRectTransformDimensionsChange()
    {
        base.OnRectTransformDimensionsChange();
        PlaceLabels();
    }

    private void PlaceLabels()
    {
        if (labels[0] == null) return;
        for (int i = 0; i < N; i++)
        {
            Vector2 d = Dir(i);
            RectTransform rt = labels[i].rectTransform;
            bool side = Mathf.Abs(d.x) > 0.3f;
            labels[i].alignment = !side ? TextAlignmentOptions.Midline
                : d.x > 0f ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight;
            // Ust/alt etiket iki satirlik: cokgenin disina tassin diye pivot uzak kenarda degil yakin kenarda.
            rt.pivot = new Vector2(!side ? 0.5f : d.x > 0f ? 0f : 1f, !side ? (d.y > 0f ? 0f : 1f) : 0.5f);
            // cizelge merkezi = ebeveyn ortasi (orta capa); ag ise pivota gore cizilir (Center)
            rt.anchoredPosition = d * (Radius + (side ? 6f : 4f));
        }
    }
}
