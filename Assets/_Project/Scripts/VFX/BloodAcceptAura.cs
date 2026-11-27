using UnityEngine;

/// <summary>
/// Kanli Kabul gorseli (Iblis): pencere boyunca oyuncuyu izleyen, nabiz atan kizil halka ve parilti.
/// Darbe emildiginde halka buyuyup parlar (Absorb). BladeClashSpark gibi "CharacterVFX" katmaninda 2D sprite cizer.
/// HeroFormController olusturur; oynanis mantigi icermez.
/// </summary>
public class BloodAcceptAura : MonoBehaviour
{
    private static readonly Color Crimson = new Color32(0xEF, 0x44, 0x44, 0xFF);
    private static Sprite ringSprite;

    private Transform target;
    private SpriteRenderer ring;
    private SpriteRenderer glow;
    private float endTime;
    private float startTime;
    private float absorbPulse;

    public static BloodAcceptAura Show(Transform follow, float duration)
    {
        var go = new GameObject("BloodAcceptAura");
        var aura = go.AddComponent<BloodAcceptAura>();
        aura.target = follow;
        aura.startTime = Time.time;
        aura.endTime = Time.time + Mathf.Max(0.05f, duration);
        aura.Build();
        aura.LateUpdate();
        return aura;
    }

    /// <summary>Darbe emildi: kisa parlama.</summary>
    public void Absorb()
    {
        absorbPulse = 1f;
    }

    private void Build()
    {
        EnsureRingSprite();
        glow = NewRenderer("Glow", TempoUITheme.SoftGlow, new Color(Crimson.r, Crimson.g, Crimson.b, 0.35f), 600);
        glow.transform.localScale = Vector3.one * 2.4f;
        ring = NewRenderer("Ring", ringSprite, Crimson, 606);
        ring.transform.localScale = Vector3.one * 1.6f;
    }

    private SpriteRenderer NewRenderer(string name, Sprite sprite, Color color, int order)
    {
        var go = new GameObject(name, typeof(SpriteRenderer));
        go.transform.SetParent(transform, false);
        var sr = go.GetComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        int layer = SortingLayer.NameToID("CharacterVFX");
        if (SortingLayer.IsValid(layer)) sr.sortingLayerID = layer;
        sr.sortingOrder = order;
        return sr;
    }

    private void LateUpdate()
    {
        if (target == null || Time.time >= endTime)
        {
            Destroy(gameObject);
            return;
        }

        transform.position = new Vector3(target.position.x, target.position.y, 0f);

        float duration = Mathf.Max(0.01f, endTime - startTime);
        float remaining01 = Mathf.Clamp01((endTime - Time.time) / duration);
        float pulse = 0.5f + 0.5f * Mathf.Sin((Time.time - startTime) * 28f);
        absorbPulse = Mathf.MoveTowards(absorbPulse, 0f, Time.unscaledDeltaTime * 5f);

        float scale = 1.45f + 0.15f * pulse + 0.7f * absorbPulse;
        ring.transform.localScale = Vector3.one * scale;
        Color c = Crimson;
        c.a = Mathf.Lerp(0.25f, 1f, remaining01) * (0.7f + 0.3f * pulse) + 0.3f * absorbPulse;
        ring.color = c;

        Color g = Crimson;
        g.a = 0.25f + 0.35f * absorbPulse;
        glow.color = g;
        glow.transform.localScale = Vector3.one * (2.2f + 0.8f * absorbPulse);
    }

    private static void EnsureRingSprite()
    {
        if (ringSprite != null)
            return;

        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        float center = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center)) / center;
            // ~0.82-0.98 arasi ince halka, yumusak kenarli
            float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) / 0.08f);
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
