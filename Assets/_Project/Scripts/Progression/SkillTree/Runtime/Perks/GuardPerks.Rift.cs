using System.Collections.Generic;
using UnityEngine;

// Dash / Yarik uzmanlasmasi (D22-D26): mekansal iz. Ortak servis GuardRift; geometri saf TrailField / TrailGeometry'de.

/// <summary>
/// Yarik servisi. D22: her Dash baslangictan bitise gecici iz parcasi birakir (en cok dort, sure dolunca kaybolur; hasar ve
/// Tempo yok). D23: izin uzerindeki dusman yalniz konumlanma yurusunde yavaslar (saldiri hareketi taahhutte sabit; boss
/// zayif ve kisa; ust uste binmez). D24: yeni iz eski izi kesince kesisimde cekim noktasi; hafif/orta dusmanlar konumlanma
/// sirasinda sinirli mesafe cekilir, agir ve boss cekilmez, yerine aralikli denge baskisi alir. D25: agir saldiri yakindaki
/// cekim noktasini (yoksa iz parcasini) tuketip ikincil denge patlamasi yapar. D26: uc iz ucgen kapatirsa bolge kisa
/// gecikmeyle coker: icindekiler merkeze cekilir (elit az, boss hic; boss'a denge baskisi + yavas denge yenilenmesi).
/// </summary>
public static class GuardRift
{
    public enum Role { Trail = 0, Slow = 1, Node = 2, Break = 3, Collapse = 4 }

    private static readonly GuardRoleSet roles = new GuardRoleSet(5);
    public static readonly TrailField Field = new TrailField
    {
        capacity = PerkRegistry.D22Capacity, duration = PerkRegistry.D22Duration,
        nodeCapacity = PerkRegistry.D24Capacity, nodeDuration = PerkRegistry.D24Duration,
    };
    private static readonly Dictionary<int, GuardShape> segShapes = new Dictionary<int, GuardShape>();
    private static readonly Dictionary<int, GuardShape> nodeShapes = new Dictionary<int, GuardShape>();
    private static readonly Dictionary<long, float> nodeBudget = new Dictionary<long, float>();
    private static readonly Dictionary<int, float> regenSlowUntil = new Dictionary<int, float>();
    private static readonly RepeatLimiter limiter = new RepeatLimiter();
    private static readonly List<float> crossings = new List<float>();
    private static readonly List<int> expiredSegs = new List<int>();
    private static readonly List<int> expiredNodes = new List<int>();
    private static readonly int[] triIds = new int[3];
    private static readonly float[] triCorners = new float[6];
    private static readonly PerkResourceMeter meter = new PerkResourceMeter { perkId = "D22", name = "Yarık izi", color = TempoUITheme.Cyan };

    private sealed class CollapsePull { public EnemyBase enemy; public Vector2 center; public float budget; public float until; public PullClass cls; }
    private static readonly List<CollapsePull> collapsePulls = new List<CollapsePull>();

    private static Vector2 dashOrigin;
    private static bool hasOrigin;
    private static long pendingBreakRoot;
    private static bool collapsePending;
    private static float collapseAt;
    private static float collapseReadyAt = float.NegativeInfinity;
    private static readonly Vector2[] pendingTri = new Vector2[3];
    private static readonly int[] pendingIds = new int[3];
    private static float nextSlowPoll;

    private static readonly Color TrailColor = TempoUITheme.WithAlpha(TempoUITheme.Cyan, 0.55f);
    private static readonly Color NodeColor = TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.9f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { roles.Clear(); Reset(); }

    public static bool Has(Role r) { return roles.Has((int)r); }
    public static bool IsLeader(Role r) { return roles.IsLeader((int)r); }

    public static void Acquire(Role r)
    {
        roles.Acquire((int)r);
        if (!PerkHooks.ResourceMeters.Contains(meter)) PerkHooks.ResourceMeters.Add(meter);
    }

    public static void Release(Role r)
    {
        if (!roles.Release((int)r)) return;
        Reset();
        PerkHooks.ResourceMeters.Remove(meter);
    }

    public static void Reset()
    {
        Field.Reset();
        foreach (var kv in segShapes) GuardShape.Kill(kv.Value);
        foreach (var kv in nodeShapes) GuardShape.Kill(kv.Value);
        segShapes.Clear();
        nodeShapes.Clear();
        nodeBudget.Clear();
        regenSlowUntil.Clear();
        limiter.Reset();
        collapsePulls.Clear();
        hasOrigin = false;
        pendingBreakRoot = 0;
        collapsePending = false;
        collapseReadyAt = float.NegativeInfinity;
        meter.fill01 = 0f;
        meter.highlighted = false;
    }

    // ───────────────────────── iz ─────────────────────────

    public static void OnDashStarted(PerkContext ctx)
    {
        if (ctx == null || ctx.Player == null) return;
        dashOrigin = ctx.Player.transform.position;
        hasOrigin = true;
    }

    public static void OnDashEnded(PerkContext ctx)
    {
        if (!hasOrigin || ctx == null || ctx.Player == null || !Has(Role.Trail)) return;
        hasOrigin = false;
        Vector2 end = ctx.Player.transform.position;
        float now = ctx.Now;
        int id, evicted;
        if (!Field.AddSegment(dashOrigin.x, dashOrigin.y, end.x, end.y, now, crossings, out id, out evicted)) return;
        if (evicted != 0) KillSeg(evicted);
        segShapes[id] = GuardShape.Line(dashOrigin, end, TrailColor, 0f, PerkRegistry.D22HalfWidth * 0.5f);
        if (!Has(Role.Node)) return;
        for (int i = 0; i + 1 < crossings.Count; i += 2)
        {
            int nid;
            Vector2 at = new Vector2(crossings[i], crossings[i + 1]);
            if (!Field.TryAddNode(at.x, at.y, now, out nid)) continue;
            nodeShapes[nid] = GuardShape.Ring(at, PerkRegistry.D24Radius, TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.45f), 0f, 0.05f);
            GuardMarker.Flash(at, NodeColor, 0.3f, 0.6f);
            NodePressureOnHeavy(ctx, at, now);
        }
    }

    /// <summary>D24 boss/agir alternatifi: cekilmezler, cekim noktasi dogarken aralikli denge baskisi alirlar.</summary>
    private static void NodePressureOnHeavy(PerkContext ctx, Vector2 at, float now)
    {
        List<EnemyBase> list = new List<EnemyBase>(GuardUtil.Gather(at, PerkRegistry.D24Radius));
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            if (TrailGeometry.ClassOf(ThreatBridge.QualityOf(e)) == PullClass.Full) continue;
            if (!limiter.TryInterval(((long)ThreatBridge.EntityId(e) << 8) | 24L, PerkRegistry.D24HeavyInterval, now)) continue;
            GuardUtil.SecondaryBalance(e, PerkRegistry.D24HeavyBalance01, ctx.Player);
        }
    }

    public static void Tick(PerkContext ctx, float now, float dt)
    {
        expiredSegs.Clear();
        expiredNodes.Clear();
        Field.Expire(now, expiredSegs, expiredNodes);
        for (int i = 0; i < expiredSegs.Count; i++) KillSeg(expiredSegs[i]);
        for (int i = 0; i < expiredNodes.Count; i++) KillNode(expiredNodes[i]);
        if (expiredNodes.Count > 0 && nodeBudget.Count > 64) nodeBudget.Clear();

        if (Has(Role.Slow) && now >= nextSlowPoll) { nextSlowPoll = now + 0.1f; ApplySlows(now); }
        if (Has(Role.Node)) ApplyNodePulls(dt);
        TickCollapse(ctx, now, dt);

        meter.fill01 = Field.capacity > 0 ? Mathf.Clamp01(Field.Segments.Count / (float)Field.capacity) : 0f;
        meter.highlighted = collapsePending || Field.Nodes.Count > 0;
    }

    private static void ApplySlows(float now)
    {
        IReadOnlyList<EnemyBase> list = EnemyBase.ActiveEnemies;
        if (list == null || Field.Segments.Count == 0) return;
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            if (!GuardUtil.IsReal(e)) continue;
            Vector2 p = e.transform.position;
            if (!Field.OnAnySegment(p.x, p.y, PerkRegistry.D22HalfWidth)) continue;
            ThreatQuality q = ThreatBridge.QualityOf(e);
            bool boss = GuardMath.IsBossClass(q);
            if (!limiter.TryInterval(((long)ThreatBridge.EntityId(e) << 8) | 23L, boss ? PerkRegistry.D23BossPerEnemy : PerkRegistry.D23PerEnemy, now)) continue;
            float slow = boss ? PerkRegistry.D23BossSlow : (q == ThreatQuality.Elite ? PerkRegistry.D23EliteSlow : PerkRegistry.D23Slow);
            float seconds = boss ? PerkRegistry.D23BossSeconds : PerkRegistry.D23Seconds;
            if (e.TryApplyMoveSlow(slow, seconds))
                GuardMarker.Show(e, "rift", TempoUITheme.WithAlpha(TempoUITheme.Cyan, 0.7f), seconds, 0.22f, 0.2f);
        }
    }

    private static void ApplyNodePulls(float dt)
    {
        IReadOnlyList<TrailField.Node> nodes = Field.Nodes;
        if (nodes.Count == 0 || dt <= 0f) return;
        IReadOnlyList<EnemyBase> list = EnemyBase.ActiveEnemies;
        if (list == null) return;
        for (int n = 0; n < nodes.Count; n++)
        {
            Vector2 c = new Vector2(nodes[n].x, nodes[n].y);
            for (int i = 0; i < list.Count; i++)
            {
                EnemyBrain b = list[i] as EnemyBrain;
                if (b == null || !GuardUtil.IsReal(b)) continue;
                PullClass cls = TrailGeometry.ClassOf(ThreatBridge.QualityOf(b));
                if (cls != PullClass.Full) continue; // D24: agir/boss dogrudan cekilmez
                float d = Vector2.Distance(b.transform.position, c);
                long key = ((long)nodes[n].id << 32) | (uint)ThreatBridge.EntityId(b);
                float budget;
                if (!nodeBudget.TryGetValue(key, out budget)) budget = PerkRegistry.D24PullBudget;
                float step = TrailGeometry.PullStep(d, PerkRegistry.D24Radius, PerkRegistry.D24PullSpeed, dt, budget, 0.35f, cls, 1f);
                if (step <= 0f) continue;
                if (b.TryApplyPositionalPull(c, step / dt, dt * 1.5f, step)) nodeBudget[key] = budget - step;
            }
        }
    }

    // ───────────────────────── D25 kirilma ─────────────────────────

    public static void ModifyAttack(ref PerkAttackInfo info)
    {
        if (Has(Role.Break) && info.heavy) pendingBreakRoot = info.rootId;
    }

    public static void OnFact(PerkContext ctx, CombatFact f)
    {
        if (pendingBreakRoot == 0 || f.rootId != pendingBreakRoot || !f.IsPrimary) return;
        if (f.kind != CombatFactKind.HitLanded && f.kind != CombatFactKind.AttackWhiffed) return;
        pendingBreakRoot = 0;
        if (ctx == null || ctx.Player == null) return;
        Vector2 p = (Vector2)ctx.Player.transform.position + GuardUtil.AimOf(ctx) * 1f;
        int kind, id;
        float ax, ay;
        if (!Field.TryNearestAnchor(p.x, p.y, PerkRegistry.D25AnchorRadius, out kind, out id, out ax, out ay)) return;
        bool node = kind == 1;
        if (node) { Field.RemoveNode(id); KillNode(id); }
        else { Field.RemoveSegment(id); KillSeg(id); }
        Vector2 at = new Vector2(ax, ay);
        float now = f.time;
        List<EnemyBase> list = new List<EnemyBase>(GuardUtil.Gather(at, PerkRegistry.D25Radius));
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            if (!limiter.TryInterval(((long)ThreatBridge.EntityId(e) << 8) | 25L, PerkRegistry.D25PerEnemy, now)) continue;
            bool boss = GuardMath.IsBossClass(ThreatBridge.QualityOf(e));
            float bal = boss ? (node ? PerkRegistry.D25BossNodeBalance01 : PerkRegistry.D25BossSegmentBalance01)
                             : (node ? PerkRegistry.D25NodeBalance01 : PerkRegistry.D25SegmentBalance01);
            float hp = boss ? 0f : (node ? PerkRegistry.D25NodeHealth : PerkRegistry.D25SegmentHealth);
            GuardUtil.SecondaryBalance(e, bal, ctx.Player, hp);
            if (!boss) HitRecoil.Kick(e.gameObject, (Vector2)e.transform.position - at, 6f);
        }
        BladeClashSpark.SpawnEcho(at, PerkRegistry.D25Radius);
        GuardUtil.Popup(at, "KIRILMA", TempoUITheme.Cyan, 6f);
    }

    // ───────────────────────── D26 cokus ─────────────────────────

    private static void TickCollapse(PerkContext ctx, float now, float dt)
    {
        if (Has(Role.Collapse))
        {
            if (!collapsePending && now >= collapseReadyAt
                && Field.TryFindTriangle(PerkRegistry.D26MinArea, PerkRegistry.D26MaxRadius, triIds, triCorners))
            {
                collapsePending = true;
                collapseAt = now + PerkRegistry.D26Delay;
                for (int i = 0; i < 3; i++)
                {
                    pendingIds[i] = triIds[i];
                    pendingTri[i] = new Vector2(triCorners[i * 2], triCorners[i * 2 + 1]);
                }
                GuardShape.Polygon(pendingTri, TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.95f), PerkRegistry.D26Delay + 0.3f, 0.09f, true);
            }
            if (collapsePending && now >= collapseAt) Collapse(ctx, now);
        }

        // Duraklatilmis kare (dt = 0): suren cekimler oldugu gibi bekler; adim sifir diye listeden dusmez (inceleme 4, madde 13).
        if (!TrailGeometry.PullFrameAdvances(dt)) return;
        for (int i = collapsePulls.Count - 1; i >= 0; i--)
        {
            CollapsePull cp = collapsePulls[i];
            EnemyBrain b = cp.enemy as EnemyBrain;
            if (b == null || !GuardUtil.IsReal(b) || now > cp.until || cp.budget <= 0f) { collapsePulls.RemoveAt(i); continue; }
            float d = Vector2.Distance(b.transform.position, cp.center);
            float step = TrailGeometry.PullStep(d, PerkRegistry.D26MaxRadius * 2f, PerkRegistry.D26PullSpeed, dt, cp.budget, 0.4f, cp.cls, PerkRegistry.D26ReducedFactor);
            if (step <= 0f) { collapsePulls.RemoveAt(i); continue; }
            if (b.TryApplyPositionalPull(cp.center, step / Mathf.Max(0.0001f, dt), dt * 1.5f, step)) cp.budget -= step;
        }
    }

    private static void Collapse(PerkContext ctx, float now)
    {
        collapsePending = false;
        collapseReadyAt = now + PerkRegistry.D26Cooldown;
        for (int i = 0; i < 3; i++) { Field.RemoveSegment(pendingIds[i]); KillSeg(pendingIds[i]); }
        Vector2 a = pendingTri[0], b = pendingTri[1], c = pendingTri[2];
        Vector2 center = (a + b + c) / 3f;
        GameObject player = ctx != null ? ctx.Player : null;
        float reach = TrailGeometry.MaxVertexDistance(a.x, a.y, b.x, b.y, c.x, c.y) + 1f;
        List<EnemyBase> list = new List<EnemyBase>(GuardUtil.Gather(center, reach));
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            Vector2 p = e.transform.position;
            bool inside = TrailGeometry.PointInTriangle(p.x, p.y, a.x, a.y, b.x, b.y, c.x, c.y) || Vector2.Distance(p, center) <= 1f;
            if (!inside) continue;
            ThreatQuality q = ThreatBridge.QualityOf(e);
            PullClass cls = TrailGeometry.ClassOf(q);
            if (cls == PullClass.None)
            {
                // Boss yerinden suruklenmez: denge baskisi + kisa sure yavas denge yenilenmesi.
                GuardUtil.SecondaryBalance(e, PerkRegistry.D26BossBalance01, player);
                if (regenSlowUntil.Count > 32) regenSlowUntil.Clear();
                regenSlowUntil[ThreatBridge.EntityId(e)] = now + PerkRegistry.D26BossRegenSeconds;
                continue;
            }
            GuardUtil.SecondaryBalance(e, PerkRegistry.D26Balance01, player, PerkRegistry.D26Health);
            if (e is EnemyBrain && collapsePulls.Count < 16)
                collapsePulls.Add(new CollapsePull
                {
                    enemy = e, center = center, cls = cls, until = now + 1f,
                    budget = cls == PullClass.Reduced ? PerkRegistry.D26PullBudget * PerkRegistry.D26ReducedFactor : PerkRegistry.D26PullBudget,
                });
        }
        BladeClashSpark.SpawnEcho(center, reach);
        GuardMarker.Flash(center, TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.9f), 0.6f, reach);
        GuardUtil.Popup(center, "UZAYIN ÇÖKÜŞÜ", TempoUITheme.Violet, 7f);
    }

    /// <summary>
    /// Gizli sinerji (Yarik + Celik, Mekansal Carpisma): verilen noktalardan birine en yakin cekim noktasi "radius"
    /// icindeyse tuketilir (nokta yok olur) ve merkezi doner. Cekim noktasi yoksa ya da D24 rolu yoksa false.
    /// </summary>
    public static bool TryConsumeNodeNear(Vector2 a, Vector2 b, float radius, out Vector2 center)
    {
        center = Vector2.zero;
        if (!Has(Role.Node)) return false;
        IReadOnlyList<TrailField.Node> nodes = Field.Nodes;
        int best = -1;
        float bestD = radius;
        for (int i = 0; i < nodes.Count; i++)
        {
            Vector2 c = new Vector2(nodes[i].x, nodes[i].y);
            float d = Mathf.Min(Vector2.Distance(a, c), Vector2.Distance(b, c));
            if (d > bestD) continue;
            bestD = d;
            best = i;
        }
        if (best < 0) return false;
        int id = nodes[best].id;
        center = new Vector2(nodes[best].x, nodes[best].y);
        Field.RemoveNode(id);
        KillNode(id);
        return true;
    }

    public static float BalanceRegenMult(EnemyBase enemy)
    {
        if (!Has(Role.Collapse) || enemy == null) return 1f;
        float u;
        return regenSlowUntil.TryGetValue(ThreatBridge.EntityId(enemy), out u) && CombatCore.Now < u ? PerkRegistry.D26BossRegenMult : 1f;
    }

    private static void KillSeg(int id)
    {
        GuardShape s;
        if (segShapes.TryGetValue(id, out s)) { GuardShape.Kill(s); segShapes.Remove(id); }
    }

    private static void KillNode(int id)
    {
        GuardShape s;
        if (nodeShapes.TryGetValue(id, out s)) { GuardShape.Kill(s); nodeShapes.Remove(id); }
    }
}

/// <summary>Bir Yarik rolunu acan ince davranis (D22 iz, D23 yavaslatma, D24 cekim noktasi, D25 kirilma, D26 cokus).</summary>
public sealed class RiftRolePerk : PerkBehaviour
{
    private readonly GuardRift.Role role;
    public RiftRolePerk(GuardRift.Role role) { this.role = role; }
    private bool Leader { get { return GuardRift.IsLeader(role); } }

    protected override void OnEnable() { GuardRift.Acquire(role); }
    protected override void OnDisable() { GuardRift.Release(role); }
    public override void OnRoomStarted() { if (Leader) GuardRift.Reset(); }
    public override void Tick(float now, float dt) { if (Leader) GuardRift.Tick(Ctx, now, dt); }
    public override void OnFact(CombatFact fact) { if (Leader) GuardRift.OnFact(Ctx, fact); }
    public override void OnDashStarted(Vector2 direction) { if (Leader) GuardRift.OnDashStarted(Ctx); }
    public override void OnDashEnded() { if (Leader) GuardRift.OnDashEnded(Ctx); }
    public override void ModifyAttack(ref PerkAttackInfo info) { if (Leader) GuardRift.ModifyAttack(ref info); }
    public override float EnemyBalanceRegenMult(EnemyBase enemy) { return Leader ? GuardRift.BalanceRegenMult(enemy) : 1f; }
}
