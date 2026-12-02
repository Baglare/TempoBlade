using UnityEngine;

/// <summary>SealFx halkasinin buyuyup sonmesi.</summary>
public class SealFxFade : MonoBehaviour
{
    private LineRenderer lr;
    private Vector2 center;
    private float radius, seconds, start;
    private bool grow;
    private Color color;

    public void Begin(LineRenderer l, Vector2 c, float r, float s, bool g)
    {
        lr = l; center = c; radius = r; seconds = Mathf.Max(0.05f, s); grow = g; start = Time.time; color = l.startColor;
    }

    private void Update()
    {
        float k = (Time.time - start) / seconds;
        if (k >= 1f || lr == null) { Destroy(gameObject); return; }
        if (grow) SealFx.Place(lr, center, radius * Mathf.Lerp(0.4f, 1f, k));
        Color c = color;
        c.a *= 1f - k;
        lr.startColor = lr.endColor = c;
    }
}
