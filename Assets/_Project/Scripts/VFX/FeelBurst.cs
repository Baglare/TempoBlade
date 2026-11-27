using UnityEngine;

/// <summary>
/// Hissiyat parcacik patlamalari (Docs/design/hissiyat.md): olum patlamasi, iyilesme parilti, hasar patlamasi
/// ve oyuncuya ucan enerji parcaciklari. BladeClashSpark gibi "CharacterVFX" katmaninda 2D sprite cizer,
/// ParticleSystem/asset gerektirmez. Gercek zamanla (unscaled) yasar; duraklama sirasinda da akar.
/// </summary>
public class FeelBurst : MonoBehaviour
{
    private static Sprite pixel;
    private static Sprite ring;

    private struct Shard
    {
        public SpriteRenderer sr;
        public Vector2 velocity;
        public float spin;
        public float size;
        public Color color;
    }

    private Shard[] shards;
    private SpriteRenderer flash, ringSr;
    private float age, life, ringRadius;
    private float gravity;
    private bool rising;

    // Oyuncuya ucan enerji
    private Transform homingTarget;
    private Vector3[] wispStart;
    private SpriteRenderer[] wisps;
    private float wispDelay;

    /// <summary>Dusman olum patlamasi: kiymik, halka ve parlama. scale: elit 1.4, boss 2.2.</summary>
    public static void Death(Vector2 at, Color primary, Color secondary, float scale, Transform energyTarget)
    {
        var fx = Create("DeathBurst", at);
        fx.life = 0.55f;
        fx.ringRadius = 1.6f * scale;
        fx.BuildFlash(Color.Lerp(primary, Color.white, 0.4f), 2.2f * scale);
        fx.BuildRing(primary);
        fx.BuildShards(Mathf.RoundToInt(16 * Mathf.Sqrt(scale)), primary, secondary, 7f * Mathf.Sqrt(scale), 0.12f * scale, false);
        if (energyTarget != null)
            fx.BuildWisps(energyTarget, Mathf.Clamp(Mathf.RoundToInt(3 * scale), 3, 8), primary);
    }

    /// <summary>Iyilesme: oyuncunun cevresinden yukselen yesil-cyan parilti. amount01: iyilesen can orani.</summary>
    public static void Heal(Transform follow, Color color, float amount01)
    {
        var fx = Create("HealBurst", follow.position);
        fx.life = 0.8f;
        fx.rising = true;
        fx.homingTarget = follow; // patlama oyuncuyu izler
        fx.ringRadius = 1.1f;
        fx.BuildFlash(color, 1.2f + amount01 * 1.5f);
        fx.BuildRing(color);
        fx.BuildShards(Mathf.RoundToInt(Mathf.Lerp(8, 20, amount01)), color, Color.white, 1.6f, 0.07f, true);
    }

    /// <summary>Hasar alma: oyuncunun ustunde kizil kiymik patlamasi.</summary>
    public static void Hurt(Vector2 at, Color color, float amount01)
    {
        var fx = Create("HurtBurst", at);
        fx.life = 0.4f;
        fx.ringRadius = 0.8f + amount01 * 1.4f;
        fx.BuildFlash(color, 1.2f + amount01 * 1.8f);
        fx.BuildRing(color);
        fx.BuildShards(Mathf.RoundToInt(Mathf.Lerp(8, 18, amount01)), color, new Color(0.2f, 0.05f, 0.08f), 6f, 0.09f, false);
    }

    private static FeelBurst Create(string name, Vector2 at)
    {
        EnsureSprites();
        var go = new GameObject(name);
        go.transform.position = new Vector3(at.x, at.y, 0f);
        return go.AddComponent<FeelBurst>();
    }

    private SpriteRenderer NewRenderer(string name, Sprite sprite, Color color, int order, Transform parent = null)
    {
        var go = new GameObject(name, typeof(SpriteRenderer));
        go.transform.SetParent(parent != null ? parent : transform, false);
        var sr = go.GetComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        int layer = SortingLayer.NameToID("CharacterVFX");
        if (SortingLayer.IsValid(layer)) sr.sortingLayerID = layer;
        sr.sortingOrder = order;
        return sr;
    }

    private void BuildFlash(Color c, float size)
    {
        c.a = 0.9f;
        flash = NewRenderer("Flash", TempoUITheme.SoftGlow, c, 600);
        flash.transform.localScale = Vector3.one * size;
    }

    private void BuildRing(Color c)
    {
        ringSr = NewRenderer("Ring", ring, c, 602);
        ringSr.transform.localScale = Vector3.one * 0.2f;
    }

    private void BuildShards(int count, Color a, Color b, float speed, float size, bool up)
    {
        shards = new Shard[count];
        gravity = up ? -1.5f : 6f;
        for (int i = 0; i < count; i++)
        {
            float ang = up ? Random.Range(60f, 120f) : Random.Range(0f, 360f);
            Vector2 dir = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
            Color col = Color.Lerp(a, b, Random.value * 0.6f);
            var sr = NewRenderer("Shard", pixel, col, 604);
            Vector2 offset = up ? new Vector2(Random.Range(-0.5f, 0.5f), Random.Range(-0.3f, 0.2f)) : Vector2.zero;
            sr.transform.localPosition = offset;
            float s = size * Random.Range(0.6f, 1.4f);
            sr.transform.localScale = up ? new Vector3(s, s, 1f) : new Vector3(s * 2.5f, s, 1f);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, ang);
            shards[i] = new Shard
            {
                sr = sr,
                velocity = dir * speed * Random.Range(0.5f, 1.2f),
                spin = Random.Range(-540f, 540f),
                size = s,
                color = col
            };
        }
    }

    private void BuildWisps(Transform target, int count, Color c)
    {
        homingTarget = target;
        wispDelay = 0.18f;
        wisps = new SpriteRenderer[count];
        wispStart = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            Color wc = Color.Lerp(c, Color.white, 0.35f);
            wisps[i] = NewRenderer("Wisp", TempoUITheme.SoftGlow, wc, 606, null);
            wisps[i].transform.SetParent(null, true);
            Vector2 jitter = Random.insideUnitCircle * 0.6f;
            wispStart[i] = transform.position + (Vector3)jitter;
            wisps[i].transform.position = wispStart[i];
            wisps[i].transform.localScale = Vector3.one * 0.35f;
        }
        life = Mathf.Max(life, wispDelay + 0.6f);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        age += dt;
        float t = Mathf.Clamp01(age / Mathf.Max(0.01f, life));

        if (rising && homingTarget != null && wisps == null)
            transform.position = homingTarget.position;

        if (flash != null)
        {
            Color c = flash.color;
            c.a = Mathf.Lerp(0.9f, 0f, Mathf.Clamp01(age / 0.18f));
            flash.color = c;
        }

        if (ringSr != null)
        {
            float rt = Mathf.Clamp01(age / 0.35f);
            ringSr.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, ringRadius, 1f - (1f - rt) * (1f - rt));
            Color c = ringSr.color;
            c.a = 1f - rt;
            ringSr.color = c;
        }

        if (shards != null)
        {
            for (int i = 0; i < shards.Length; i++)
            {
                ref Shard s = ref shards[i];
                if (s.sr == null) continue;
                s.velocity.y -= gravity * dt;
                s.velocity *= 1f - 2.2f * dt;
                s.sr.transform.localPosition += (Vector3)(s.velocity * dt);
                s.sr.transform.Rotate(0f, 0f, s.spin * dt);
                Color c = s.color;
                c.a = 1f - t;
                s.sr.color = c;
            }
        }

        if (wisps != null)
            UpdateWisps();

        if (age >= life)
        {
            if (wisps != null)
                foreach (var w in wisps) if (w != null) Destroy(w.gameObject);
            Destroy(gameObject);
        }
    }

    private void UpdateWisps()
    {
        float k = Mathf.Clamp01((age - wispDelay) / 0.5f);
        for (int i = 0; i < wisps.Length; i++)
        {
            if (wisps[i] == null) continue;
            if (homingTarget == null) { Destroy(wisps[i].gameObject); continue; }
            Vector3 target = homingTarget.position + Vector3.up * 0.6f;
            // Kavisli ucus: once yukari, sonra hedefe.
            Vector3 mid = Vector3.Lerp(wispStart[i], target, 0.5f) + Vector3.up * (1.2f + i * 0.15f);
            float e = k * k * (3f - 2f * k);
            Vector3 p = Vector3.Lerp(Vector3.Lerp(wispStart[i], mid, e), Vector3.Lerp(mid, target, e), e);
            wisps[i].transform.position = p;
            Color c = wisps[i].color;
            c.a = k >= 1f ? 0f : 0.9f;
            wisps[i].color = c;
            wisps[i].transform.localScale = Vector3.one * Mathf.Lerp(0.35f, 0.18f, k);
        }
    }

    private static void EnsureSprites()
    {
        if (pixel == null)
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var cols = new Color[16];
            for (int i = 0; i < 16; i++) cols[i] = Color.white;
            tex.SetPixels(cols);
            tex.Apply();
            pixel = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
        }
        if (ring == null)
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - Mathf.Abs(d - 0.88f) / 0.1f)));
            }
            tex.Apply();
            ring = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size * 0.5f);
        }
    }
}
