using UnityEngine;

// Dalga 2 Guard uzmanlasmalarinin calisma aninda kurulan basit cizimleri (yeni asset yok): dunyada sabit halka, cizgi ve
// cokgen (LineRenderer + Sprites/Default; GuardMarker ile ayni yontem). Sahibi servis referansi tutar ve oda/sahne
// degisiminde ya da perk kapaninca Kill ile yok eder; sahne yeniden yuklenince Unity zaten yok eder (referans null olur).

public sealed class GuardShape : MonoBehaviour
{
    private LineRenderer line;
    private Material material;
    private Color color;
    private float until = -1f;
    private float born;
    private bool fade;
    private float pulse;

    private static GuardShape Build(string name, Color c, float seconds, float width, bool loop, bool fadeOut)
    {
        GameObject go = new GameObject("GuardShape_" + name);
        GuardShape s = go.AddComponent<GuardShape>();
        s.line = go.AddComponent<LineRenderer>();
        s.line.useWorldSpace = true;
        s.line.loop = loop;
        s.line.widthMultiplier = Mathf.Max(0.01f, width);
        s.line.numCapVertices = 2;
        s.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        s.line.receiveShadows = false;
        s.line.alignment = LineAlignment.TransformZ;
        s.line.sortingLayerName = WorldSortingUtility.ResolveLayerName(WorldSortingLayers.WorldUI);
        s.line.sortingOrder = 100;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            s.material = new Material(shader);
            s.line.material = s.material;
        }
        s.color = c;
        s.born = Time.time;
        s.until = seconds > 0f ? Time.time + seconds : -1f;
        s.fade = fadeOut;
        s.ApplyColor(1f);
        return s;
    }

    /// <summary>Dunyada sabit halka. seconds &lt;= 0: sahibi Kill edene kadar.</summary>
    public static GuardShape Ring(Vector2 center, float radius, Color c, float seconds, float width = 0.05f, bool fadeOut = false)
    {
        GuardShape s = Build("ring", c, seconds, width, true, fadeOut);
        s.SetRing(center, radius);
        return s;
    }

    /// <summary>Dunyada sabit dogru parcasi.</summary>
    public static GuardShape Line(Vector2 a, Vector2 b, Color c, float seconds, float width = 0.12f, bool fadeOut = false)
    {
        GuardShape s = Build("line", c, seconds, width, false, fadeOut);
        s.SetLine(a, b);
        return s;
    }

    /// <summary>Kapali cokgen (ucgen gibi).</summary>
    public static GuardShape Polygon(Vector2[] points, Color c, float seconds, float width = 0.06f, bool fadeOut = true)
    {
        GuardShape s = Build("poly", c, seconds, width, true, fadeOut);
        if (points != null)
        {
            s.line.positionCount = points.Length;
            for (int i = 0; i < points.Length; i++) s.line.SetPosition(i, new Vector3(points[i].x, points[i].y, 0f));
        }
        return s;
    }

    public void SetRing(Vector2 center, float radius)
    {
        if (line == null) return;
        const int n = 28;
        float r = Mathf.Max(0.05f, radius);
        line.positionCount = n;
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            line.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * r, center.y + Mathf.Sin(a) * r, 0f));
        }
    }

    public void SetLine(Vector2 a, Vector2 b)
    {
        if (line == null) return;
        line.positionCount = 2;
        line.SetPosition(0, new Vector3(a.x, a.y, 0f));
        line.SetPosition(1, new Vector3(b.x, b.y, 0f));
    }

    public void SetColor(Color c) { color = c; ApplyColor(1f); }

    /// <summary>Hafif nabiz (0 = yok).</summary>
    public void SetPulse(float amount) { pulse = Mathf.Clamp01(amount); }

    public static void Kill(GuardShape s)
    {
        if (s != null) Destroy(s.gameObject);
    }

    private void ApplyColor(float alpha)
    {
        if (line == null) return;
        Color c = new Color(color.r, color.g, color.b, color.a * alpha);
        line.startColor = c;
        line.endColor = c;
    }

    private void Update()
    {
        float now = Time.time;
        if (until > 0f && now >= until) { Destroy(gameObject); return; }
        if (fade && until > 0f) ApplyColor(Mathf.Clamp01((until - now) / Mathf.Max(0.01f, until - born)));
        else if (pulse > 0f) ApplyColor(1f - pulse * 0.5f * (1f + Mathf.Sin(now * 8f)));
    }

    private void OnDestroy()
    {
        if (material != null) Destroy(material);
    }
}

/// <summary>
/// Ayna mermisi (P15/P16/P18): calisma aninda kurulan, fizik katmanina bagli olmayan oyuncu mermisi. Her kare duz ilerler,
/// cevre katmanina carpinca durur (yansitilmis mermi engel kancasi), ilk gercek dusmana isabet eder: hasar yansima yolundan
/// (EnemyDamageSource.ProjectileDeflect) ve olgu ThreatBridge.PublishReflectHit ile (parca/salvo ikincil).
/// </summary>
public sealed class GuardMirrorBolt : MonoBehaviour
{
    private Vector2 dir;
    private float speed;
    private float range;
    private float travelled;
    private float damage;
    private long root;
    private bool fragment;
    private int hits;
    private GameObject owner;
    private PrismEffect prism;
    private float extraBalance01;
    private LineRenderer line;
    private Material material;
    private static int environmentMask = -1;

    public static GuardMirrorBolt Fire(GameObject owner, Vector2 from, Vector2 direction, float damage, long root, bool fragment, PrismEffect prism, Color color)
    {
        GameObject go = new GameObject("GuardMirrorBolt");
        go.transform.position = new Vector3(from.x, from.y, 0f);
        GuardMirrorBolt b = go.AddComponent<GuardMirrorBolt>();
        b.owner = owner;
        b.dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        b.speed = PerkRegistry.P15Speed;
        b.range = PerkRegistry.P15Range;
        b.damage = Mathf.Max(0f, damage);
        b.root = root;
        b.fragment = fragment;
        b.prism = prism;
        b.extraBalance01 = prism == PrismEffect.Shatter ? PerkRegistry.P16ShatterBalance01 : 0f;
        b.line = go.AddComponent<LineRenderer>();
        b.line.useWorldSpace = true;
        b.line.positionCount = 2;
        b.line.widthMultiplier = prism != PrismEffect.None ? 0.16f : 0.1f;
        b.line.numCapVertices = 2;
        b.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        b.line.receiveShadows = false;
        b.line.sortingLayerName = WorldSortingUtility.ResolveLayerName(WorldSortingLayers.WorldUI);
        b.line.sortingOrder = 102;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            b.material = new Material(shader);
            b.line.material = b.material;
        }
        b.line.startColor = color;
        b.line.endColor = new Color(color.r, color.g, color.b, 0f);
        b.Draw();
        return b;
    }

    private void Draw()
    {
        if (line == null) return;
        Vector2 p = transform.position;
        line.SetPosition(0, new Vector3(p.x, p.y, 0f));
        line.SetPosition(1, new Vector3(p.x - dir.x * 0.6f, p.y - dir.y * 0.6f, 0f));
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector2 p = transform.position;
        float step = speed * dt;
        if (environmentMask == -1) environmentMask = LayerMask.GetMask("Environment");
        if (environmentMask != 0)
        {
            RaycastHit2D wall = Physics2D.Raycast(p, dir, step, environmentMask);
            if (wall.collider != null)
            {
                PerkHooks.ReflectedProjectileBlocked(wall.point, root);
                Destroy(gameObject);
                return;
            }
        }
        Vector2 next = p + dir * step;
        EnemyBase target = FindTarget(p, next);
        if (target != null)
        {
            Hit(target);
            Destroy(gameObject);
            return;
        }
        transform.position = new Vector3(next.x, next.y, 0f);
        travelled += step;
        Draw();
        if (travelled >= range) Destroy(gameObject);
    }

    private EnemyBase FindTarget(Vector2 a, Vector2 b)
    {
        var list = EnemyBase.ActiveEnemies;
        if (list == null) return null;
        EnemyBase best = null;
        float bestT = float.MaxValue;
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            if (!GuardUtil.IsReal(e)) continue;
            Vector2 c = e.transform.position;
            float d = TrailGeometry.DistanceToSegment(c.x, c.y, a.x, a.y, b.x, b.y);
            if (d > PerkRegistry.P15HitRadius + 0.3f) continue;
            float t = Vector2.Dot(c - a, dir);
            if (t < bestT) { bestT = t; best = e; }
        }
        return best;
    }

    private void Hit(EnemyBase e)
    {
        float before = e.CurrentHealth;
        // Yalniz yakalanmis GERCEK merminin ilk isabeti birincildir (mermi basina bir). Kirik, salvo ve iki kirik birlesimi
        // ikincil hasar yolundan gider: birincil gard/denge kirilmasi, XP, butce ilerlemesi, Alacak ya da Kizil Ahit zaferi
        // uretemez (inceleme 4, madde 1). Ikincil denge kirma esigine inemez (SecondaryBalanceFloor).
        bool primary = MirrorBoltRules.IsPrimaryHit(fragment, hits);
        if (primary)
            EnemyDamageUtility.ApplyDamage(e, damage, EnemyDamageSource.ProjectileDeflect, owner, dir, 0.8f,
                isParryCounter: true, isPerfectTiming: true);
        else
            e.TakeSecondaryDamage(damage, damage * 0.8f, owner);
        ThreatBridge.PublishReflectHit(ref root, !primary, ref hits, 0, e, before, defenseProduct: fragment);
        if (extraBalance01 > 0f) GuardUtil.SecondaryBalance(e, extraBalance01, owner);
        if (prism == PrismEffect.Weight) e.TryApplyMoveSlow(PerkRegistry.P16WeightSlow, PerkRegistry.P16WeightSeconds);
        if (prism == PrismEffect.Scatter)
        {
            Vector2 at = e.transform.position;
            var near = new System.Collections.Generic.List<EnemyBase>(GuardUtil.Gather(at, PerkRegistry.P16ScatterRadius));
            for (int i = 0; i < near.Count; i++)
                if (near[i] != e) near[i].TakeSecondaryDamage(PerkRegistry.P16ScatterDamage, 0f, owner);
            GuardMarker.Flash(at, TempoUITheme.WithAlpha(TempoUITheme.Cyan, 0.8f), 0.35f, PerkRegistry.P16ScatterRadius);
        }
        HitRecoil.Kick(e.gameObject, dir, 4f);
    }

    private void OnDestroy()
    {
        if (material != null) Destroy(material);
    }
}
