using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Silah kitlerinin ortak gorsel/ses yardimcilari. Gorseller 2D oyun duzleminde (XY) SpriteRenderer ile cizilir
/// (BladeClashSpark ile ayni yol: yeni shader yok, derinlik kamerasinda 2D yakalama katmaniyla gorunur).
/// Oynanis bunlara bagli degildir.
/// </summary>
public static class KitFx
{
    public static readonly Color Cyan = new Color(0.133f, 0.827f, 0.933f, 1f);   // #22D3EE
    public static readonly Color Violet = new Color(0.545f, 0.361f, 0.965f, 1f); // #8B5CF6

    private static Sprite pixel;

    public static Color WithA(Color c, float a) => new Color(c.r, c.g, c.b, a);

    public static Sprite Pixel
    {
        get
        {
            if (pixel == null)
            {
                var tex = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
                pixel.hideFlags = HideFlags.DontSave;
            }
            return pixel;
        }
    }

    public static SpriteRenderer NewSprite(Transform parent, string name, Sprite sprite, Color color, int order)
    {
        var go = new GameObject(name, typeof(SpriteRenderer));
        go.transform.SetParent(parent, false);
        var sr = go.GetComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        int layer = SortingLayer.NameToID("CharacterVFX");
        if (SortingLayer.IsValid(layer)) sr.sortingLayerID = layer;
        sr.sortingOrder = order;
        return sr;
    }

    /// <summary>1x1 sprite'i a-b arasinda ince bir cizgi olarak yerlestirir (dunya koordinati).</summary>
    public static void PlaceSegment(SpriteRenderer sr, Vector2 a, Vector2 b, float thickness)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        Transform t = sr.transform;
        t.position = new Vector3((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, 0f);
        t.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        t.localScale = new Vector3(Mathf.Max(0.001f, len), thickness, 1f);
    }

    public static void Text(Vector3 position, string text, Color color, float size = 6f)
    {
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(position, text, color, size);
    }

    /// <summary>Hit melodisi ile ayni nota kaynagi (ProceduralSfx.GetNote); ses ayari saygi gorur.</summary>
    public static void PlayNote(AudioSource source, int semitone, float volume)
    {
        if (source == null) return;
        float v = volume * TempoSettings.SfxVolume;
        if (v <= 0.0001f) return;
        int tier = TempoManager.Instance != null ? (int)TempoManager.Instance.CurrentTier : 0;
        AudioClip clip = ProceduralSfx.GetNote(Mathf.Max(0, semitone), tier);
        if (clip != null) source.PlayOneShot(clip, v);
    }

    /// <summary>Canli dusmanlarin anlik listesi (hasar sirasinda ActiveEnemies degisebilir).</summary>
    public static List<EnemyBase> SnapshotEnemies(List<EnemyBase> buffer)
    {
        buffer.Clear();
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (e != null && !e.IsDying && e.IsAlive) buffer.Add(e);
        }
        return buffer;
    }

    private static readonly RaycastHit2D[] wallHits = new RaycastHit2D[8];

    /// <summary>
    /// from -> from + offset kaydirmasini duvara (tetik olmayan, dusman/oyuncu olmayan collider) carparsa kisaltir.
    /// Projede ortak duvar katmani/yardimcisi yok; bu yuzden tum katmanlarda isin atilir.
    /// </summary>
    public static Vector2 ClampToWalls(Vector2 from, Vector2 offset)
    {
        float dist = offset.magnitude;
        if (dist < 0.001f) return Vector2.zero;
        Vector2 dir = offset / dist;
        int n = Physics2D.RaycastNonAlloc(from, dir, wallHits, dist + 0.3f, Physics2D.DefaultRaycastLayers);
        float best = dist;
        for (int i = 0; i < n; i++)
        {
            Collider2D c = wallHits[i].collider;
            if (c == null || c.isTrigger) continue;
            if (c.GetComponentInParent<EnemyBase>() != null || c.GetComponentInParent<PlayerCombat>() != null) continue;
            best = Mathf.Min(best, Mathf.Max(0f, wallHits[i].distance - 0.3f));
        }
        return dir * best;
    }
}

/// <summary>Kisa omurlu yay parlamasi (koni dalgasi, Kanon vurusu): yay + iki kenar, solarak kaybolur.</summary>
public class KitArcFlash : MonoBehaviour
{
    private SpriteRenderer[] parts;
    private Color color;
    private float life;
    private float age;
    private float baseAlpha;

    public static KitArcFlash Spawn(Transform parent, Vector2 origin, Vector2 dir, float range, float arcDeg, Color color, float life = 0.28f, float alpha = 0.9f)
    {
        var go = new GameObject("KitArcFlash");
        if (parent != null) go.transform.SetParent(parent, false);
        var fx = go.AddComponent<KitArcFlash>();
        fx.Build(origin, dir, range, arcDeg, color, life, alpha);
        return fx;
    }

    private void Build(Vector2 origin, Vector2 dir, float range, float arcDeg, Color c, float lifeSeconds, float alpha)
    {
        color = c;
        life = Mathf.Max(0.05f, lifeSeconds);
        baseAlpha = alpha;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
        float center = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        const int steps = 10;
        parts = new SpriteRenderer[steps + 2];
        Vector2 prev = Vector2.zero;
        Vector2 first = Vector2.zero, last = Vector2.zero;
        for (int i = 0; i <= steps; i++)
        {
            float ang = (center - arcDeg * 0.5f + arcDeg * i / steps) * Mathf.Deg2Rad;
            Vector2 p = origin + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * range;
            if (i == 0) first = p;
            if (i == steps) last = p;
            if (i > 0)
            {
                parts[i - 1] = KitFx.NewSprite(transform, "Arc", KitFx.Pixel, c, 612);
                KitFx.PlaceSegment(parts[i - 1], prev, p, 0.08f);
            }
            prev = p;
        }
        parts[steps] = KitFx.NewSprite(transform, "EdgeA", KitFx.Pixel, c, 611);
        KitFx.PlaceSegment(parts[steps], origin, first, 0.04f);
        parts[steps + 1] = KitFx.NewSprite(transform, "EdgeB", KitFx.Pixel, c, 611);
        KitFx.PlaceSegment(parts[steps + 1], origin, last, 0.04f);
    }

    private void Update()
    {
        age += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(age / life);
        Color c = color;
        c.a = baseAlpha * (1f - k);
        for (int i = 0; i < parts.Length; i++)
            if (parts[i] != null) parts[i].color = c;
        if (age >= life) Destroy(gameObject);
    }
}
