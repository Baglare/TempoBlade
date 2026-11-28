using UnityEngine;

/// <summary>
/// Dikis gorseli: dugumler arasinda ince parlayan cizgi (cyan cekirdek + mor hale) ve dugum isiltilari. 2D oyun duzleminde
/// SpriteRenderer ile cizilir (yeni shader/malzeme yok). Yalniz gorsel; DaggerSeamKit her kare Refresh cagirir.
/// </summary>
public class SeamVisual : MonoBehaviour
{
    private const int MaxNodes = 3;

    private SpriteRenderer[] core = new SpriteRenderer[MaxNodes - 1];
    private SpriteRenderer[] halo = new SpriteRenderer[MaxNodes - 1];
    private SpriteRenderer[] nodes = new SpriteRenderer[MaxNodes];

    public static SeamVisual Create(Transform parent)
    {
        var go = new GameObject("Seam");
        go.transform.SetParent(parent, false);
        var v = go.AddComponent<SeamVisual>();
        v.Build();
        return v;
    }

    private void Build()
    {
        for (int i = 0; i < core.Length; i++)
        {
            halo[i] = KitFx.NewSprite(transform, "Halo", KitFx.Pixel, KitFx.WithA(KitFx.Violet, 0.3f), 588);
            core[i] = KitFx.NewSprite(transform, "Core", KitFx.Pixel, KitFx.Cyan, 589);
        }
        for (int i = 0; i < nodes.Length; i++)
            nodes[i] = KitFx.NewSprite(transform, "Node", TempoUITheme.SoftGlow, KitFx.WithA(KitFx.Violet, 0.8f), 590);
    }

    /// <summary>points: dugum konumlari (sirali); life01: kalan omur orani (0..1), sonlara dogru titrer.</summary>
    public void Refresh(Vector2[] points, int count, float life01)
    {
        float pulse = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 9f);
        float fade = life01 < 0.25f ? (Mathf.Sin(Time.unscaledTime * 30f) > 0f ? 1f : 0.35f) : 1f;

        for (int i = 0; i < core.Length; i++)
        {
            bool on = i + 1 < count;
            core[i].enabled = on;
            halo[i].enabled = on;
            if (!on) continue;
            KitFx.PlaceSegment(core[i], points[i], points[i + 1], 0.05f);
            KitFx.PlaceSegment(halo[i], points[i], points[i + 1], 0.16f);
            core[i].color = KitFx.WithA(KitFx.Cyan, pulse * fade);
            halo[i].color = KitFx.WithA(KitFx.Violet, 0.35f * pulse * fade);
        }
        for (int i = 0; i < nodes.Length; i++)
        {
            bool on = i < count;
            nodes[i].enabled = on;
            if (!on) continue;
            nodes[i].transform.position = new Vector3(points[i].x, points[i].y, 0f);
            nodes[i].transform.localScale = Vector3.one * (0.7f + 0.15f * pulse);
            nodes[i].color = KitFx.WithA(KitFx.Violet, 0.85f * fade);
        }
    }
}
