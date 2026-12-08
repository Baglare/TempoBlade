using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// ═══════════════════════════ Yanki Korosu ═══════════════════════════

/// <summary>Gecikmis Ses: kombonun ilk vurusu 0,5 sn sonra yanki olarak tekrar eder.</summary>
public sealed class BoonGecikmisSes : SealBoonBehaviour
{
    private sealed class Echo { public EnemyBase e; public float at, dmg; }
    private readonly List<Echo> echoes = new List<Echo>();
    private long lastRoot;

    protected override void OnBoonFact(CombatFact f)
    {
        if (f.kind != CombatFactKind.HitLanded || !f.IsPrimary || !(f.subject is EnemyBase e) || f.rootId == lastRoot) return;
        if (ComboStep != 0 || Time.time - LastSwingAt > 1f) return;
        lastRoot = f.rootId;
        echoes.Add(new Echo { e = e, at = Time.time + 0.5f, dmg = Mathf.Max(f.magnitude, BaseHit) });
    }

    public override void Tick(float now, float dt)
    {
        for (int i = echoes.Count - 1; i >= 0; i--)
        {
            Echo x = echoes[i];
            if (Time.time < x.at) continue;
            echoes.RemoveAt(i);
            if (x.e == null || x.e.IsDying) continue;
            float d = x.dmg * (V(2) && Stunned(x.e) ? 1f : 0.4f);
            Vector2 at = x.e.transform.position;
            Hurt(x.e, d, EffectDamageId.GecikmisSes);
            if (V(1)) foreach (EnemyBase o in Near(at, 1.2f, x.e).ToArray()) Hurt(o, d, EffectDamageId.GecikmisSes);
            if (V(3)) Tempo(3f);
            SealFx.Ring(at, 1.2f, Tint, 0.25f);
            Mark();
        }
    }
}

/// <summary>
/// Ikinci Golge: Dash'in basladigi yerde bir golge kalir; sonraki saldiri golgeden de vurur. Golge vurusu saldiri
/// taahhut edilince cikar (OnSwing); hazirlikta Dash/Parry ile iptal edilen saldiri golgeden vurmaz (K04).
/// </summary>
public sealed class BoonIkinciGolge : SealBoonBehaviour
{
    private sealed class Shade { public Vector2 at; public float born; public GameObject mark; }
    private readonly List<Shade> shades = new List<Shade>();
    public static int LiveShades { get; private set; }

    public override void OnDashStarted(Vector2 direction)
    {
        if (!HasPlayer) return;
        int max = V(3) ? 2 : 1;
        while (shades.Count >= max) { Object.Destroy(shades[0].mark); shades.RemoveAt(0); }
        shades.Add(new Shade { at = PlayerPos, born = Time.time, mark = SealFx.Mark(PlayerPos, 0.45f, Tint) });
    }

    public override void Tick(float now, float dt)
    {
        for (int i = shades.Count - 1; i >= 0; i--)
            if (Time.time - shades[i].born > 3f) { Object.Destroy(shades[i].mark); shades.RemoveAt(i); }
        LiveShades = shades.Count;
    }

    protected override void OnSwing(PlayerAttackFeedbackData d)
    {
        if (shades.Count == 0) return;
        Vector2 aim = d.direction.sqrMagnitude > 0.0001f ? d.direction.normalized : Vector2.right;
        float reach = Mathf.Max(1.2f, d.range + 0.3f), half = Mathf.Max(40f, d.arcAngle * 0.5f);
        foreach (Shade s in shades)
        {
            foreach (EnemyBase e in Near(s.at, reach).ToArray())
            {
                Vector2 rel = (Vector2)e.transform.position - s.at;
                if (rel.sqrMagnitude > 0.0001f && Vector2.Angle(rel, aim) > half) continue;
                Hurt(e, BaseHit * 0.6f, EffectDamageId.IkinciGolge);
            }
            SealFx.Ring(s.at, reach, Tint, 0.2f);
        }
        Mark();
    }

    public override bool EnemyAlternativeTarget(EnemyBase enemy, float reach, bool ranged, bool begin, out Vector2 point)
    {
        point = Vector2.zero;
        if (!V(1) || enemy == null) return false;
        foreach (Shade s in shades)
            if (Time.time - s.born <= 1.5f && Vector2.Distance(enemy.transform.position, s.at) <= 4f) { point = s.at; return true; }
        return false;
    }

    protected override void OnBoonFact(CombatFact f)
    {
        if (!V(2) || !f.IsPrimary || f.kind != CombatFactKind.Parry && f.kind != CombatFactKind.PerfectParry) return;
        foreach (Shade s in shades) foreach (EnemyBase e in Near(s.at, 1.5f).ToArray()) Stun(e, 0.5f);
    }

    protected override void Disabled()
    {
        foreach (Shade s in shades) if (s.mark != null) Object.Destroy(s.mark);
        shades.Clear();
        LiveShades = 0;
    }
}

/// <summary>Koro Kalkani: Parry yanki halkasi birakir; halka bir sonraki darbeyi yariya indirir.</summary>
public sealed class BoonKoroKalkani : SealBoonBehaviour
{
    public static int Rings { get; private set; }
    private GameObject halo;

    protected override void OnBoonFact(CombatFact f)
    {
        if (!f.IsPrimary || f.kind != CombatFactKind.Parry && f.kind != CombatFactKind.PerfectParry) return;
        Rings = Mathf.Min(V(1) ? 3 : 1, Rings + 1);
    }

    public override void ModifyIncomingDamage(ref PerkIncomingDamage info)
    {
        if (Rings <= 0 || info.amount <= 0f) return;
        info.AddReduction(0.5f);
        Rings--;
        if (V(2)) foreach (EnemyBase e in Near(PlayerPos, 2f).ToArray()) Hurt(e, BaseHit * 0.6f, EffectDamageId.KoroKalkani);
        SealFx.Ring(PlayerPos, 2f, Tint, 0.3f);
        Mark();
    }

    public override void ModifyTempoLoss(ref float amount, TempoChangeCause cause)
    {
        if (V(3) && Rings > 0 && cause == TempoChangeCause.Decay) amount = 0f;
    }

    public override void Tick(float now, float dt)
    {
        if (Rings > 0 && HasPlayer)
        {
            if (halo == null) halo = SealFx.Mark(PlayerPos, 0.7f, Tint);
            SealFx.Move(halo, PlayerPos, 0.55f + 0.12f * Rings);
        }
        else if (halo != null) { Object.Destroy(halo); halo = null; }
    }

    public override void OnRunStarted() => Rings = 0;

    protected override void Disabled()
    {
        if (halo != null) Object.Destroy(halo);
        halo = null;
    }

    internal static void ResetRun() => Rings = 0;
}

/// <summary>Son Soz: oldurulen dusman patlar.</summary>
public sealed class BoonSonSoz : SealBoonBehaviour
{
    private sealed class Blast { public Vector2 at; public float when; public int depth; }
    private readonly List<Blast> blasts = new List<Blast>();

    protected override void OnBoonFact(CombatFact f)
    {
        if (f.kind != CombatFactKind.Kill || !(f.subject is EnemyBase e)) return;
        Vector2 at = e.transform.position;
        int count = V(1) && e.IsElite ? 2 : 1;
        for (int i = 0; i < count; i++) blasts.Add(new Blast { at = at, when = Time.time + 0.3f + 0.35f * i, depth = 0 });
    }

    public override void Tick(float now, float dt)
    {
        for (int i = blasts.Count - 1; i >= 0; i--)
        {
            Blast b = blasts[i];
            if (Time.time < b.when) continue;
            blasts.RemoveAt(i);
            foreach (EnemyBase e in Near(b.at, 2f).ToArray())
            {
                Hurt(e, BaseHit * 0.6f, EffectDamageId.SonSoz);
                if (V(3) && e.IsDying && b.depth < 3) blasts.Add(new Blast { at = e.transform.position, when = Time.time + 0.3f, depth = b.depth + 1 });
            }
            if (V(2)) Tempo(4f);
            SealFx.Ring(b.at, 2f, Tint, 0.3f);
            Mark();
        }
    }
}

// ═══════════════════════════ Dipsiz Kuyu ═══════════════════════════

/// <summary>Agirlasma: sersemlemis dusmanlar yakindakileri ceker.</summary>
public sealed class BoonAgirlasma : SealBoonBehaviour
{
    private readonly List<EnemyBase> centers = new List<EnemyBase>();
    private float lastMark = -10f;

    public override void Tick(float now, float dt)
    {
        centers.Clear();
        foreach (EnemyBase e in EnemyBase.ActiveEnemies) if (Stunned(e)) centers.Add(e);
        foreach (EnemyBase c in centers)
        {
            Vector2 at = c.transform.position;
            bool pulled = false;
            foreach (EnemyBase o in Near(at, 3f, c).ToArray())
            {
                Pull(o, at, 1.2f, dt);
                pulled = true;
                if (V(1) && ((Vector2)o.transform.position - at).sqrMagnitude <= 0.8f * 0.8f)
                {
                    // Her kare isleyen hasar ikincildir (K08): birincil yolda isabet sendelemesi ve denge kirilmasi uretiyor,
                    // sendeleyen dusman yeni cekim merkezi oluyor, merkezin sersemligi de kendi kendini uzatabiliyordu.
                    Hurt(o, BaseHit * 0.3f * dt, EffectDamageId.AgirlasmaEzilme, false);
                    Hurt(c, BaseHit * 0.3f * dt, EffectDamageId.AgirlasmaEzilme, false);
                }
            }
            if (V(2))
                foreach (Projectile s in HostileShots(at, 3f))
                {
                    Vector2 v = s.CurrentVelocity;
                    Vector2 to = (at - (Vector2)s.transform.position).normalized;
                    s.Bend(Vector3.RotateTowards(v.normalized, to, Mathf.PI * 0.5f * dt, 0f));
                }
            if (pulled && Time.time - lastMark > 0.5f) { lastMark = Time.time; Mark(); SealFx.Ring(at, 3f, Tint, 0.4f); }
        }
    }

    public override void ModifyHit(ref PerkHitInfo info)
    {
        if (!V(3) || info.enemy == null || !Stunned(info.enemy)) return;
        foreach (EnemyBase o in Near(info.enemy.transform.position, 3f, info.enemy).ToArray()) Hurt(o, BaseHit * 0.4f, EffectDamageId.AgirlasmaYayilim);
    }
}

/// <summary>Kuyu Agzi: Kanli Kabul ayagin dibinde kuyu acar.</summary>
public sealed class BoonKuyuAgzi : SealBoonBehaviour
{
    private sealed class Well { public Vector2 at; public float until; public GameObject mark; }
    private readonly List<Well> wells = new List<Well>();
    public static int LiveWells { get; private set; }

    protected override void OnBoonFact(CombatFact f)
    {
        if (f.kind != CombatFactKind.BloodAccept || !f.IsPrimary || !HasPlayer) return;
        wells.Add(new Well { at = PlayerPos, until = Time.time + 2.5f, mark = SealFx.Mark(PlayerPos, 3f, Tint) });
        Mark();
    }

    public override void Tick(float now, float dt)
    {
        for (int i = wells.Count - 1; i >= 0; i--)
        {
            Well w = wells[i];
            if (Time.time >= w.until)
            {
                if (V(1)) foreach (EnemyBase e in Near(w.at, 3f).ToArray()) Hurt(e, BaseHit * 0.8f, EffectDamageId.KuyuAgzi);
                SealFx.Ring(w.at, 3f, Tint, 0.35f);
                Object.Destroy(w.mark);
                wells.RemoveAt(i);
                continue;
            }
            foreach (EnemyBase e in Near(w.at, 3f).ToArray()) Pull(e, w.at, 1.5f, dt, 0.5f);
        }
        LiveWells = wells.Count;
    }

    private bool InWell(Vector2 p)
    {
        foreach (Well w in wells) if ((p - w.at).sqrMagnitude <= 9f) return true;
        return false;
    }

    public override void ModifyTempoLoss(ref float amount, TempoChangeCause cause)
    {
        if (V(2) && cause == TempoChangeCause.Decay && HasPlayer && InWell(PlayerPos)) amount = 0f;
    }

    public override void ModifyHit(ref PerkHitInfo info)
    {
        if (V(3) && info.enemy != null && InWell(info.enemy.transform.position)) info.healthDamageMult *= 1.3f;
    }

    protected override void Disabled()
    {
        foreach (Well w in wells) if (w.mark != null) Object.Destroy(w.mark);
        wells.Clear();
        LiveWells = 0;
    }
}

/// <summary>Kutle: canin yarinin ustundeyken dusman mermileri senden uzaga kivrilir.</summary>
public sealed class BoonKutle : SealBoonBehaviour
{
    private float lastReturn = -10f;
    private readonly HashSet<Projectile> bent = new HashSet<Projectile>();

    public override void Tick(float now, float dt)
    {
        if (!HasPlayer || Ctx.Health01 <= 0.5f) return;
        Vector2 p = PlayerPos;
        float r = V(2) ? 2.2f : 1.4f;
        foreach (Projectile s in HostileShots(p, r))
        {
            Vector2 v = s.CurrentVelocity;
            Vector2 away = ((Vector2)s.transform.position - p);
            if (v.sqrMagnitude < 0.01f || away.sqrMagnitude < 0.0001f || Vector2.Dot(v, -away) <= 0f) continue;
            if (V(1) && Time.time - lastReturn >= 3f)
            {
                lastReturn = Time.time;
                s.Deflect(DeflectContext.Default(Ctx.Player));
                Mark();
                continue;
            }
            s.Bend(Vector3.RotateTowards(v.normalized, away.normalized, Mathf.PI * 1.5f * dt, 0f));
            if (bent.Add(s)) Mark();
        }
        bent.RemoveWhere(x => x == null);
        // Her kare isleyen alan hasari ikincildir (K08): birincil yolda alandaki dusmanlari sendeletiyor, dengelerini
        // kiriyor ve her kirilmada birincil olgu (XP, Savunma Butcesi ilerlemesi) uretiyordu.
        if (V(3) && Ctx.Health01 >= 0.999f)
            foreach (EnemyBase e in Near(p, r).ToArray()) Hurt(e, BaseHit * 0.25f * dt, EffectDamageId.KutleAlan, false);
    }
}

/// <summary>Ufuk: bitiriciyle olen dusmanin yerinde cekim noktasi kalir.</summary>
public sealed class BoonUfuk : SealBoonBehaviour
{
    private sealed class Point { public Vector2 at; public float until; public int depth; public GameObject mark; public HashSet<EnemyBase> stunned = new HashSet<EnemyBase>(); }
    private readonly List<Point> points = new List<Point>();
    private readonly Dictionary<long, float> executions = new Dictionary<long, float>();

    protected override void OnBoonFact(CombatFact f)
    {
        if (f.kind == CombatFactKind.Execution) { executions[f.rootId] = Time.time; return; }
        if (f.kind != CombatFactKind.Kill || !(f.subject is EnemyBase e)) return;
        if (!executions.TryGetValue(f.rootId, out float at) || Time.time - at > 0.5f) return;
        Open(e.transform.position, 0);
    }

    private void Open(Vector2 at, int depth)
    {
        points.Add(new Point { at = at, until = Time.time + 2f, depth = depth, mark = SealFx.Mark(at, 3f, Tint) });
        Mark();
    }

    public override void Tick(float now, float dt)
    {
        for (int i = points.Count - 1; i >= 0; i--)
        {
            Point p = points[i];
            if (Time.time >= p.until)
            {
                if (V(1))
                    foreach (EnemyBase e in Near(p.at, 3f).ToArray())
                    {
                        Hurt(e, BaseHit * 0.8f, EffectDamageId.Ufuk);
                        if (V(2) && e.IsDying && p.depth < 3) Open(e.transform.position, p.depth + 1);
                    }
                SealFx.Ring(p.at, 3f, Tint, 0.35f);
                Object.Destroy(p.mark);
                points.RemoveAt(i);
                continue;
            }
            foreach (EnemyBase e in Near(p.at, 3f).ToArray())
            {
                Pull(e, p.at, 1.5f, dt, 0.4f);
                if (V(3) && p.stunned.Add(e)) Stun(e, 0.6f);
            }
        }
    }

    protected override void Disabled()
    {
        foreach (Point p in points) if (p.mark != null) Object.Destroy(p.mark);
        points.Clear();
    }
}

// ═══════════════════════════ Ikiz muhurler ═══════════════════════════

/// <summary>Dun (Saat + Koro): kombonun ilk vurusu 1 sn onceki konumundan da yanki olarak vurur.</summary>
public sealed class BoonDun : SealBoonBehaviour
{
    private readonly Queue<(float t, Vector2 p)> trail = new Queue<(float t, Vector2 p)>();
    private long lastRoot;

    public override void Tick(float now, float dt)
    {
        if (!HasPlayer) return;
        trail.Enqueue((Time.time, PlayerPos));
        while (trail.Count > 0 && Time.time - trail.Peek().t > 1.2f) trail.Dequeue();
    }

    private Vector2 Past()
    {
        foreach ((float t, Vector2 p) in trail) if (Time.time - t <= 1f) return p;
        return PlayerPos;
    }

    protected override void OnBoonFact(CombatFact f)
    {
        if (f.kind != CombatFactKind.HitLanded || !f.IsPrimary || f.rootId == lastRoot || ComboStep != 0 || Time.time - LastSwingAt > 1f) return;
        lastRoot = f.rootId;
        Vector2 from = Past();
        Vector2 aim = LastSwing.direction.sqrMagnitude > 0.0001f ? LastSwing.direction.normalized : Vector2.right;
        foreach (EnemyBase e in Near(from, 1.8f).ToArray())
        {
            Vector2 rel = (Vector2)e.transform.position - from;
            if (rel.sqrMagnitude > 0.0001f && Vector2.Angle(rel, aim) > 70f) continue;
            Hurt(e, BaseHit * 0.5f, EffectDamageId.Dun);
        }
        SealFx.Ring(from, 1.8f, Tint, 0.3f);
        Mark();
    }
}

/// <summary>Agir Kuyu (Ors + Kuyu): gardi kirilan dusman 2 sn cekim merkezi olur.</summary>
public sealed class BoonAgirKuyu : SealBoonBehaviour
{
    private readonly Dictionary<EnemyBase, (float until, GameObject mark)> centers = new Dictionary<EnemyBase, (float, GameObject)>();
    private readonly List<EnemyBase> drop = new List<EnemyBase>();

    protected override void OnBoonFact(CombatFact f)
    {
        if (f.kind != CombatFactKind.GuardBroken || !(f.subject is EnemyBase e) || e.IsDying) return;
        if (centers.TryGetValue(e, out var old) && old.mark != null) Object.Destroy(old.mark);
        centers[e] = (Time.time + 2f, SealFx.Mark(e.transform.position, 3f, Tint));
        Mark();
    }

    public override void Tick(float now, float dt)
    {
        drop.Clear();
        foreach (var pair in centers)
        {
            if (pair.Key == null || pair.Key.IsDying || Time.time >= pair.Value.until) { drop.Add(pair.Key); continue; }
            Vector2 at = pair.Key.transform.position;
            SealFx.Move(pair.Value.mark, at, 3f);
            foreach (EnemyBase o in Near(at, 3f, pair.Key).ToArray()) Pull(o, at, 1.2f, dt);
        }
        foreach (EnemyBase e in drop)
        {
            if (centers.TryGetValue(e, out var v) && v.mark != null) Object.Destroy(v.mark);
            centers.Remove(e);
        }
    }

    protected override void Disabled()
    {
        foreach (var v in centers.Values) if (v.mark != null) Object.Destroy(v.mark);
        centers.Clear();
    }
}
