using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kanon hayaleti (gorsel): kayit yerinde soluk mor bir iz bekler, tekrar anindan "parlar", sonra solarak kaybolur.
/// Yalniz gorsel; hasari KanonSession verir.
/// </summary>
public class KanonGhost : MonoBehaviour
{
    private SpriteRenderer glow;
    private SpriteRenderer[] chevron;
    private float flashAge = -1f;
    private float fadeAge = -1f;
    private float waitAge;

    public static KanonGhost Spawn(Transform parent, Vector2 pos, Vector2 dir)
    {
        var go = new GameObject("KanonGhost");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        var g = go.AddComponent<KanonGhost>();
        g.Build(dir);
        return g;
    }

    private void Build(Vector2 dir)
    {
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
        dir.Normalize();
        glow = KitFx.NewSprite(transform, "Glow", TempoUITheme.SoftGlow, KitFx.WithA(KitFx.Violet, 0.25f), 596);
        glow.transform.localScale = Vector3.one * 1.1f;

        // Yonu gosteren ">" isareti: iki kisa cizgi.
        chevron = new SpriteRenderer[2];
        Vector2 tip = dir * 0.45f;
        Vector2 side = new Vector2(-dir.y, dir.x) * 0.22f;
        for (int i = 0; i < 2; i++)
        {
            chevron[i] = KitFx.NewSprite(transform, "Chevron", KitFx.Pixel, KitFx.WithA(KitFx.Cyan, 0.35f), 597);
            Vector2 from = (Vector2)transform.position + tip - dir * 0.3f + side * (i == 0 ? 1f : -1f);
            KitFx.PlaceSegment(chevron[i], from, (Vector2)transform.position + tip, 0.05f);
        }
    }

    /// <summary>Tekrar ani: parlar.</summary>
    public void Flash()
    {
        flashAge = 0f;
    }

    /// <summary>Tekrardan sonra solarak kaybolur.</summary>
    public void FadeOut()
    {
        fadeAge = 0f;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        waitAge += dt;
        float a = 0.25f + 0.1f * Mathf.Sin(waitAge * 6f); // bekleyen iz hafifce nefes alir
        Color cyan = KitFx.Cyan;
        float scale = 1.1f;
        float ca = 0.35f;

        if (flashAge >= 0f)
        {
            flashAge += dt;
            float k = Mathf.Clamp01(flashAge / 0.25f);
            a = Mathf.Lerp(0.9f, 0.3f, k);
            ca = Mathf.Lerp(1f, 0.5f, k);
            scale = Mathf.Lerp(1.8f, 1.1f, k);
        }
        if (fadeAge >= 0f)
        {
            fadeAge += dt;
            float f = 1f - Mathf.Clamp01(fadeAge / 0.4f);
            a *= f;
            ca *= f;
            if (fadeAge >= 0.4f)
            {
                Destroy(gameObject);
                return;
            }
        }

        glow.color = KitFx.WithA(KitFx.Violet, a);
        glow.transform.localScale = Vector3.one * scale;
        for (int i = 0; i < chevron.Length; i++) chevron[i].color = KitFx.WithA(cyan, ca);
    }
}

/// <summary>
/// Kanon yetenegi (saf mantik + gorsel cagrilari): yetenek acilinca sonraki N saldiriyi (ya da pencere dolana dek) kaydeder;
/// her kayit, orijinalden `delay` sn sonra ayni yerden ayni yayda dusmanlara ikincil hasar olarak tekrarlanir.
/// Oyuncu pozisyonu, nisan yonu, erisim ve yay OnAttackStarted verisinden; hasar OnAttackHit'ten gelir.
/// </summary>
public sealed class KanonSession
{
    private sealed class Entry
    {
        public int attackId;
        public float replayAt;
        public Vector2 pos;
        public Vector2 dir;
        public float range;
        public float arc;
        public float totalDamage;   // kayit sirasinda verilen toplam can hasari
        public float maxHit;        // en buyuk tek vurus (tekrar hasari bunun payidir)
        public KanonGhost ghost;
    }

    private readonly PlayerCombat combat;
    private readonly Transform fxRoot;
    private readonly AudioSource audio;
    private readonly float delay;
    private readonly float damageShare;
    private readonly int maxAttacks;
    private readonly float window;

    private readonly List<Entry> entries = new List<Entry>();
    private readonly List<EnemyBase> enemyBuffer = new List<EnemyBase>();
    private bool armed;
    private float armedUntil;
    private int recorded;

    public bool IsArmed => armed;
    public int PendingCount => entries.Count;

    public KanonSession(PlayerCombat combat, Transform fxRoot, AudioSource audio, float delay, float damageShare, int maxAttacks, float window)
    {
        this.combat = combat;
        this.fxRoot = fxRoot;
        this.audio = audio;
        this.delay = delay;
        this.damageShare = damageShare;
        this.maxAttacks = Mathf.Max(1, maxAttacks);
        this.window = window;
    }

    public void Arm(float now)
    {
        armed = true;
        armedUntil = now + window;
        recorded = 0;
    }

    public void RecordAttackStarted(PlayerAttackFeedbackData d, float now)
    {
        if (!armed) return;
        if (now > armedUntil || recorded >= maxAttacks)
        {
            armed = false;
            return;
        }

        float range = d.range > 0.1f ? d.range : (combat != null ? combat.GetEffectiveRange() + 1f : 1.5f);
        float arc = d.arcAngle > 1f ? d.arcAngle : (combat != null ? combat.GetAttackArcDegrees() : 90f);
        Vector2 dir = d.direction.sqrMagnitude > 0.0001f ? d.direction.normalized : Vector2.right;
        Vector2 pos = new Vector2(d.origin.x, d.origin.y);

        var e = new Entry
        {
            attackId = d.attackId, replayAt = now + delay, pos = pos, dir = dir, range = range, arc = arc,
            ghost = KanonGhost.Spawn(fxRoot, pos, dir)
        };
        entries.Add(e);
        recorded++;
        if (recorded >= maxAttacks) armed = false;
    }

    public void RecordHit(PlayerAttackHitFeedbackData d)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].attackId != d.attackId) continue;
            entries[i].totalDamage += d.healthDamage;
            if (d.healthDamage > entries[i].maxHit) entries[i].maxHit = d.healthDamage;
            return;
        }
    }

    public void Tick(float now)
    {
        if (armed && now > armedUntil) armed = false;
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            if (now < entries[i].replayAt) continue;
            Replay(entries[i]);
            entries.RemoveAt(i);
        }
    }

    private void Replay(Entry e)
    {
        if (combat == null || !combat.IsAlive)
        {
            if (e.ghost != null) e.ghost.FadeOut();
            return;
        }

        float baseDamage = e.maxHit > 0.01f ? e.maxHit : combat.GetFormBaseHitDamage();
        float damage = baseDamage * damageShare;
        var origin = new Vec2f(e.pos.x, e.pos.y);
        var dir = new Vec2f(e.dir.x, e.dir.y);

        KitFx.SnapshotEnemies(enemyBuffer);
        int hits = 0;
        for (int i = 0; i < enemyBuffer.Count; i++)
        {
            EnemyBase en = enemyBuffer[i];
            if (en == null || en.IsDying) continue;
            Vector3 p = en.transform.position;
            // Erisime biraz pay: dusmanin govdesi nokta degil.
            if (!SeamGeometry.InCone(origin, dir, new Vec2f(p.x, p.y), e.range + 0.35f, e.arc)) continue;
            en.TakeSecondaryDamage(damage, 0f, combat.gameObject);
            hits++;
        }

        if (e.ghost != null)
        {
            e.ghost.Flash();
            e.ghost.FadeOut();
        }
        KitArcFlash.Spawn(fxRoot, e.pos, e.dir, e.range, e.arc, KitFx.Cyan, 0.3f, 0.85f);
        if (hits > 0) KitFx.PlayNote(audio, 12, 0.25f);
    }

    public void Dispose()
    {
        for (int i = 0; i < entries.Count; i++)
            if (entries[i].ghost != null) Object.Destroy(entries[i].ghost.gameObject);
        entries.Clear();
        armed = false;
    }
}
