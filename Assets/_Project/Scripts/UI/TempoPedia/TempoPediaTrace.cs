using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Defterde henuz yazilmamis satirin izi (UI, varliksiz): bos murekkep noktalari, her sayac adimi bir noktayi doldurur.
/// progress 0..1 ve steps (esik, en cok MaxSteps) cizilir. Gorsel dil kullanici karari (2026-12-04, Murekkep).
/// Oyuncu ne kadar kaldigini sayi okumadan gorur; sayi yine yanindaki kucuk etikette yazar.
/// </summary>
public class TempoPediaTrace : MaskableGraphic
{
    public const int MaxSteps = 15;

    [Range(0f, 1f)] public float progress;
    public int steps = 5;
    public Color filled = new Color(0.545f, 0.361f, 0.965f, 1f);
    public Color empty = new Color(1f, 1f, 1f, 0.16f);

    public void Set(float p, int stepCount, Color full, Color dim)
    {
        progress = Mathf.Clamp01(p);
        steps = Mathf.Clamp(stepCount, 1, MaxSteps);
        filled = full;
        empty = dim;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        if (r.width < 4f || r.height < 4f) return;
        Ink(vh, r);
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
