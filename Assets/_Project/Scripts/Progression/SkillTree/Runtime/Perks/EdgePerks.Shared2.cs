using System.Collections.Generic;
using UnityEngine;

// Edge ikinci dalga davranislarinin ortak Unity yardimcilari: sureli istatistik yazimi, ikincil darbe dalgalari,
// gecici/kalici halka gorselleri, kisa yazi. Hicbiri olgu yayimlamaz; ikincil hasar EnemyBase.TakeSecondaryDamage ile
// gider (gard/denge KIRAMAZ, dusman tepkisi ve odul zinciri uretmez).

/// <summary>
/// Edge davranislarinin run durumu (tek erisim): RunManager.runEdge; RunManager yokken (dogrudan Gameplay testi) yedek.
/// Run'a ait zaman damgalari statik alanda degil burada tutulur (inceleme 4, madde 9).
/// </summary>
internal static class EdgeRun
{
    private static readonly EdgeRunState fallback = new EdgeRunState();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { fallback.Clear(); }

    public static EdgeRunState State
    {
        get { RunManager rm = RunManager.Instance; return rm != null ? rm.runEdge : fallback; }
    }
}

/// <summary>Dinamik perk istatistikleri: her kare kisa sureli katki olarak yazilir (kaynak+anahtar basina tek kopya).</summary>
internal static class EdgeStats
{
    private const float Hold = 0.35f;
    // Yazilmis (notr olmayan) katkilar: notr degere donunce yalniz bunlar dusurulur (her kare bos kayit eklenmez).
    private static readonly HashSet<string> written = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { written.Clear(); }

    private static string Key(PerkStat stat, string source) { return (int)stat + "|" + source; }

    /// <summary>Katkiyi kisa sureligine yazar/yeniler. Notr deger (carpimsal 1, toplamsal 0) katkiyi hemen dusurur.</summary>
    public static void Set(PerkStat stat, float value, string source)
    {
        PerkStatInfo info = PerkStatTable.Info(stat);
        if (Mathf.Approximately(value, info.baseValue)) { Clear(stat, source); return; }
        PerkHooks.Stats.AddTimed(stat, value, CombatCore.Now + Hold, source);
        written.Add(Key(stat, source));
    }

    public static void Clear(PerkStat stat, string source)
    {
        if (!written.Remove(Key(stat, source))) return;
        PerkHooks.Stats.AddTimed(stat, PerkStatTable.Info(stat).baseValue, CombatCore.Now, source);
    }
}

/// <summary>Ikincil darbe dalgalari (alan / koni). Donus: etkilenen dusman sayisi.</summary>
internal static class EdgeWave
{
    public static int Pulse(Vector2 center, float radius, float health, float stability, EnemyBase except, GameObject source, Color color)
    {
        EdgeRingVisual.Burst(center, radius, color);
        return Apply(center, Vector2.zero, radius, 360f, health, stability, except, source);
    }

    public static int Cone(Vector2 origin, Vector2 dir, float range, float arcDegrees, float health, float stability, EnemyBase except, GameObject source, Color color)
    {
        EdgeRingVisual.Burst(origin + dir.normalized * range * 0.5f, range * 0.5f, color);
        return Apply(origin, dir, range, arcDegrees, health, stability, except, source);
    }

    private static readonly List<EnemyBase> scratch = new List<EnemyBase>(16);

    private static int Apply(Vector2 o, Vector2 dir, float range, float arc, float health, float stability, EnemyBase except, GameObject source)
    {
        if (range <= 0f || (health <= 0f && stability <= 0f)) return 0;
        scratch.Clear();
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        float r2 = range * range;
        bool cone = arc < 359f && dir.sqrMagnitude > 0.0001f;
        Vector2 nd = cone ? dir.normalized : Vector2.zero;
        float cosHalf = Mathf.Cos(arc * 0.5f * Mathf.Deg2Rad);
        for (int i = 0; all != null && i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (e == null || e.IsDying || e == except) continue;
            Vector2 d = (Vector2)e.transform.position - o;
            if (d.sqrMagnitude > r2) continue;
            if (cone && d.sqrMagnitude > 0.0001f && Vector2.Dot(d.normalized, nd) < cosHalf) continue;
            scratch.Add(e);
        }
        // Hasar sirasinda liste degisebilir: once topla, sonra uygula.
        for (int i = 0; i < scratch.Count; i++)
            if (scratch[i] != null && !scratch[i].IsDying) scratch[i].TakeSecondaryDamage(health, stability, source);
        int n = scratch.Count;
        scratch.Clear(); // statik liste sahne nesnesi tutmaz
        return n;
    }

    public static void Popup(GameObject host, string text, Color color, float size = 4.5f)
    {
        if (host == null || DamagePopupManager.Instance == null) return;
        DamagePopupManager.Instance.CreateText(host.transform.position + Vector3.up * 1.4f, text, color, size);
    }
}

/// <summary>
/// 2D oyun katmaninda (zemin dokusuna yakalanir) cizilen halka: gecici patlama (Burst) ya da oyuncuya bagli kalici alan
/// (Attach). Yer tutucu gorsel; yeni asset yok (Sprites/Default, TempoBuild koruma listesinde).
/// </summary>
public sealed class EdgeRingVisual : MonoBehaviour
{
    private const int Segments = 48;
    private LineRenderer line;
    private float radius = 1f;
    private Color color = Color.white;
    private float life = -1f, age;
    private float startRadius, endRadius;

    private static Material sharedMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { sharedMat = null; }

    private static Material Mat()
    {
        if (sharedMat != null) return sharedMat;
        Shader s = Shader.Find("Sprites/Default");
        if (s != null) sharedMat = new Material(s) { name = "EdgeRing" };
        return sharedMat;
    }

    private void Build(float width)
    {
        line = gameObject.AddComponent<LineRenderer>();
        line.loop = true;
        line.useWorldSpace = false;
        line.positionCount = Segments;
        line.widthMultiplier = width;
        line.numCapVertices = 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.alignment = LineAlignment.TransformZ; // TempoStaticZone ile ayni: zemin katmaninda duz halka
        line.sortingOrder = 90;
        Material m = Mat();
        if (m != null) line.sharedMaterial = m;
        SetRadius(radius);
    }

    public void SetRadius(float r)
    {
        radius = Mathf.Max(0.01f, r);
        if (line == null) return;
        for (int i = 0; i < Segments; i++)
        {
            float a = i * Mathf.PI * 2f / Segments;
            line.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
        }
    }

    public void SetColor(Color c)
    {
        color = c;
        if (line != null) { line.startColor = c; line.endColor = c; }
    }

    public void SetVisible(bool v) { if (line != null && line.enabled != v) line.enabled = v; }

    /// <summary>Oyuncuya (ya da baska bir nesneye) bagli kalici halka; sahibi yok edince birlikte gider.</summary>
    public static EdgeRingVisual Attach(Transform parent, string name, float width)
    {
        if (parent == null) return null;
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        EdgeRingVisual r = go.AddComponent<EdgeRingVisual>();
        r.Build(width);
        r.SetVisible(false);
        return r;
    }

    /// <summary>Genisleyip sonen gecici halka.</summary>
    public static void Burst(Vector2 center, float radius, Color c)
    {
        if (!Application.isPlaying) return;
        GameObject go = new GameObject("EdgeRingBurst");
        go.transform.position = new Vector3(center.x, center.y, 0f);
        EdgeRingVisual r = go.AddComponent<EdgeRingVisual>();
        r.startRadius = radius * 0.35f;
        r.endRadius = radius;
        r.radius = r.startRadius;
        r.life = 0.35f;
        r.Build(0.09f);
        r.SetColor(c);
    }

    private void Update()
    {
        if (life <= 0f) return;
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / life);
        SetRadius(Mathf.Lerp(startRadius, endRadius, 1f - (1f - t) * (1f - t)));
        if (line != null)
        {
            Color c = new Color(color.r, color.g, color.b, color.a * (1f - t) * 0.85f);
            line.startColor = c;
            line.endColor = c;
        }
        if (t >= 1f) Destroy(gameObject);
    }
}
