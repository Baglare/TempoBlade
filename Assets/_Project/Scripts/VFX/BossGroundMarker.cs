using UnityEngine;

/// <summary>
/// Boss alan saldirisi isareti: yerde dolan bir daire (uyari suresi boyunca halka kapanir), sonunda parlar ve kaybolur.
/// Kizil = parry'lenemez agir saldiri, mor = normal. Yalniz gorseldir; hasari boss verir.
/// </summary>
public class BossGroundMarker : MonoBehaviour
{
    private static readonly Color Crimson = new Color32(0xEF, 0x44, 0x44, 0xFF);
    private static readonly Color Violet = new Color32(0x8B, 0x5C, 0xF6, 0xFF);

    private LineRenderer outer;
    private LineRenderer fill;
    private float start, end, radius;
    private Color color;
    private Transform follow;

    public static BossGroundMarker Show(Vector2 center, float radius, float seconds, bool heavy, Transform follow = null)
    {
        var go = new GameObject("BossGroundMarker");
        go.transform.position = new Vector3(center.x, center.y, 0f);
        var m = go.AddComponent<BossGroundMarker>();
        m.radius = Mathf.Max(0.2f, radius);
        m.start = Time.time;
        m.end = Time.time + Mathf.Max(0.05f, seconds);
        m.color = heavy ? Crimson : Violet;
        m.follow = follow;
        m.Build();
        return m;
    }

    private LineRenderer NewLine(string name, float width, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = true;
        lr.positionCount = 48;
        lr.startWidth = lr.endWidth = width;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null) lr.material = new Material(shader);
        lr.sortingOrder = order;
        return lr;
    }

    private void Build()
    {
        outer = NewLine("Outer", 0.08f, 139);
        fill = NewLine("Fill", 0.05f, 140);
        Draw(outer, radius);
    }

    private void Draw(LineRenderer lr, float r)
    {
        Vector3 c = transform.position;
        for (int i = 0; i < lr.positionCount; i++)
        {
            float a = i / (float)lr.positionCount * Mathf.PI * 2f;
            lr.SetPosition(i, c + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
        }
    }

    private void Update()
    {
        if (follow != null)
            transform.position = new Vector3(follow.position.x, follow.position.y, 0f);

        float t = Mathf.InverseLerp(start, end, Time.time);
        Color c = color;
        c.a = Mathf.Lerp(0.45f, 0.95f, t);
        outer.startColor = outer.endColor = c;
        Draw(outer, radius);

        Color f = color;
        f.a = 0.8f;
        fill.startColor = fill.endColor = f;
        Draw(fill, radius * Mathf.Max(0.05f, t));

        if (Time.time >= end + 0.12f)
            Destroy(gameObject);
        else if (Time.time >= end)
        {
            Color flash = Color.white;
            outer.startColor = outer.endColor = flash;
        }
    }
}
