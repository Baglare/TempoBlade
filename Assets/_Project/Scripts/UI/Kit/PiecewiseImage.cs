using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Dokuyu yatayda parcali dogrusal esleyerek cizer: kaynak x ankrajlari (piksel) hedef ankrajlara tasinir, dikey eksen
/// aynen kalir. P19 Insan (B) cercevesinin gomulu kademe tas yuvalarini gercek esiklere hizalamak icin (madalyon ve uc
/// yerinde kalir). Ankraj verilmezse duz Image gibi cizer. RectTransform tasarim tuvalinin tamamini kaplar.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class PiecewiseImage : MaskableGraphic
{
    private Texture2D texture;
    private float[] source, target;

    public override Texture mainTexture => texture != null ? texture : s_WhiteTexture;

    public static PiecewiseImage Create(Transform parent, string name, Texture2D tex)
    {
        var rt = TempoCanvasFactory.Rect(name, parent);
        TempoCanvasFactory.Stretch(rt);
        var img = rt.gameObject.AddComponent<PiecewiseImage>();
        img.texture = tex;
        img.raycastTarget = false;
        img.enabled = tex != null;
        return img;
    }

    public void SetAnchors(float[] sourcePx, float[] targetPx)
    {
        source = sourcePx;
        target = targetPx;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (texture == null) return;
        Rect r = rectTransform.rect;
        float tw = texture.width;
        Color32 c = color;
        if (source == null || target == null || source.Length != target.Length || source.Length < 2)
        {
            Quad(vh, r, 0f, tw, 0f, tw, tw, c);
            return;
        }
        for (int i = 0; i < source.Length - 1; i++)
            Quad(vh, r, source[i], source[i + 1], target[i], target[i + 1], tw, c);
    }

    private static void Quad(VertexHelper vh, Rect r, float s0, float s1, float t0, float t1, float tw, Color32 c)
    {
        if (s1 <= s0 || t1 <= t0) return;
        float x0 = r.xMin + r.width * (t0 / tw), x1 = r.xMin + r.width * (t1 / tw);
        float u0 = s0 / tw, u1 = s1 / tw;
        int start = vh.currentVertCount;
        vh.AddVert(new Vector3(x0, r.yMin), c, new Vector2(u0, 0f));
        vh.AddVert(new Vector3(x0, r.yMax), c, new Vector2(u0, 1f));
        vh.AddVert(new Vector3(x1, r.yMax), c, new Vector2(u1, 1f));
        vh.AddVert(new Vector3(x1, r.yMin), c, new Vector2(u1, 0f));
        vh.AddTriangle(start, start + 1, start + 2);
        vh.AddTriangle(start + 2, start + 3, start);
    }
}
