using UnityEngine;

/// <summary>
/// Egitim gostergesinin ve balonun sahneye gore yeri. Kamera oyuncuyu olu bolgeyle izler, karakterler ekranin
/// en ustune cikabilir; bu yuzden yer sabit degil, Ayaz, Yanki ve oyuncunun ekrandaki kutularina gore secilir. Yalniz arayuz tasinir.
/// Birim: tuval birimi, baslangic sol alt (tuvalin cizim kipinden bagimsiz).
/// </summary>
public static class EgitimYerlesim
{
    private const float ActorHeight = 2.3f, ActorAspect = 0.6f;

    /// <summary>Karakterin ekrandaki kutusu (ayaktan basa).</summary>
    public static Rect Actor(Transform t, Canvas canvas)
    {
        if (t == null || canvas == null) return default;
        Vector3 feet = IsoView.GameplayToScreen(t.position), head = IsoView.GameplayToScreen(t.position, ActorHeight);
        if (feet.z < 0f) return default;
        float k = canvas.scaleFactor, h = Mathf.Abs(head.y - feet.y) / k, w = h * ActorAspect;
        return new Rect(head.x / k - w * 0.5f, Mathf.Min(feet.y, head.y) / k, w, h);
    }

    /// <summary>1920x1080 sahne kutusunun (sol ust baslangicli) tuvaldeki yeri; sahne ortalanir ve sigdirilir.</summary>
    public static Rect FromStage(RectTransform stage, float x, float y, float w, float h)
    {
        Vector2 view = ((RectTransform)stage.parent).rect.size;
        float s = stage.localScale.x;
        return new Rect(view.x * 0.5f + (x - UITokens.RefWidth * 0.5f) * s, view.y * 0.5f + (UITokens.RefHeight * 0.5f - y - h) * s, w * s, h * s);
    }

    public static float Overlap(Rect a, Rect b) =>
        Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) * Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));
}
