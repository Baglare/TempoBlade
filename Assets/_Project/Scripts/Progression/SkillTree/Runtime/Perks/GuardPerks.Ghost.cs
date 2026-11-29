using System.Collections.Generic;
using UnityEngine;

// Dash / Hayalet uzmanlasmasi (D06-D10): suret. Ortak servis GuardGhost; her perk bir rol acar (GhostRolePerk).
// Olaylari yalniz "lider" rol (acik rollerin en kucugu) isler: ayni olgu iki kez islenmez.

/// <summary>Uzmanlasma servislerinin rol sayaci: acik roller ve olaylari isleyen tek lider.</summary>
public sealed class GuardRoleSet
{
    private readonly int[] counts;
    public GuardRoleSet(int n) { counts = new int[n]; }
    public bool Has(int r) { return counts[r] > 0; }
    public bool Any { get { for (int i = 0; i < counts.Length; i++) if (counts[i] > 0) return true; return false; } }
    public void Acquire(int r) { counts[r]++; }
    /// <summary>Rol kapanir; hic rol kalmadiysa true (servis sifirlanmali).</summary>
    public bool Release(int r) { counts[r] = Mathf.Max(0, counts[r] - 1); return !Any; }
    public bool IsLeader(int r)
    {
        for (int i = 0; i < counts.Length; i++) if (counts[i] > 0) return i == r;
        return false;
    }
    public void Clear() { for (int i = 0; i < counts.Length; i++) counts[i] = 0; }
}

/// <summary>
/// Hayalet servisi. D06: gercek saldiridan basarili kacinma (Dodge / son an kacinmasi, tehdit basina bir) Dash'in
/// baslangic noktasinda suret birakir; karar motorlu, boss olmayan dusmanlarin HENUZ TAAHHUT EDILMEMIS saldirisi sureti
/// hedefleyebilir (EnemyBrain alternatif hedef kancasi). Suret ilk vurulusta kirilir. D07: suret omru dolunca ya da takasla
/// birakilinca cevredeki dusmanlarin sonraki karari kisa ertelenir (dusman basina bekleme; boss etkilenmez). D08: baglamsal
/// yeniden Dash (girdi yok ya da surete dogru) oyuncuyu surete tasir; yeni dokunulmazlik yok, normal Dash beklemesi + takas
/// araligi. D09: vurulan suret cevreye ikincil denge hasari verir (gorsel sarsilma ayri; mekanik sendeleme yalniz gercek
/// denge kirilmasinda). D10: uc suret, takas en yeni uygun surete, her Dash bitisinde takas penceresi, pencere basina sinir.
/// </summary>
public static class GuardGhost
{
    public enum Role { Decoy = 0, Lure = 1, Swap = 2, Shatter = 3, Dance = 4 }

    private static readonly GuardRoleSet roles = new GuardRoleSet(5);
    public static readonly DecoyBook Book = new DecoyBook();
    public static readonly SwapGate Gate = new SwapGate();
    private static readonly Dictionary<int, GuardShape> shapes = new Dictionary<int, GuardShape>();
    private static readonly Dictionary<int, int> assigned = new Dictionary<int, int>();
    // Taahhutte sabitlenmis saldirilar (dusman -> suret): temas beklenir (inceleme 4, madde 7).
    private struct Strike { public int decoyId; public bool ranged; public float until; }
    private static readonly Dictionary<int, Strike> strikes = new Dictionary<int, Strike>();
    private static readonly List<int> strikeScratch = new List<int>(4);
    private static readonly RepeatLimiter limiter = new RepeatLimiter();
    private static readonly List<DecoyBook.Decoy> expired = new List<DecoyBook.Decoy>();
    private static readonly PerkResourceMeter meter = new PerkResourceMeter { perkId = "D06", name = "Suret", color = TempoUITheme.VioletSoft };
    private static Vector2 dashOrigin;
    private static bool hasOrigin;

    private static readonly Color DecoyColor = TempoUITheme.WithAlpha(TempoUITheme.VioletSoft, 0.85f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { roles.Clear(); Reset(); }

    public static bool Has(Role r) { return roles.Has((int)r); }
    public static bool IsLeader(Role r) { return roles.IsLeader((int)r); }

    public static void Acquire(Role r)
    {
        roles.Acquire((int)r);
        Configure();
        if (!PerkHooks.ResourceMeters.Contains(meter)) PerkHooks.ResourceMeters.Add(meter);
    }

    public static void Release(Role r)
    {
        if (!roles.Release((int)r)) { Configure(); return; }
        Reset();
        PerkHooks.ResourceMeters.Remove(meter);
    }

    private static void Configure()
    {
        bool dance = Has(Role.Dance);
        Book.capacity = dance ? PerkRegistry.D10Capacity : 1;
        Book.lifetime = dance ? PerkRegistry.D10Lifetime : PerkRegistry.D06Lifetime;
        Book.spawnCooldown = PerkRegistry.D06SpawnCooldown;
        Gate.window = PerkRegistry.D08Window;
        Gate.minInterval = dance ? PerkRegistry.D10SwapInterval : PerkRegistry.D08MinInterval;
        Gate.maxPerWindow = dance ? PerkRegistry.D10SwapsPerWindow : 1;
        Gate.rollingWindow = dance ? PerkRegistry.D10SwapWindow : PerkRegistry.D08MinInterval;
    }

    public static void Reset()
    {
        Book.Reset();
        Gate.Reset();
        foreach (var kv in shapes) GuardShape.Kill(kv.Value);
        shapes.Clear();
        assigned.Clear();
        strikes.Clear();
        limiter.Reset();
        expired.Clear();
        hasOrigin = false;
        meter.fill01 = 0f;
        meter.highlighted = false;
    }

    // ───────────────────────── olaylar (lider) ─────────────────────────

    public static void OnDashStarted(PerkContext ctx)
    {
        if (ctx == null || ctx.Player == null) return;
        dashOrigin = ctx.Player.transform.position;
        hasOrigin = true;
    }

    public static void OnDashEnded(PerkContext ctx)
    {
        if (ctx == null) return;
        if (Has(Role.Dance) && Has(Role.Swap) && Book.Count > 0) Gate.Arm(ctx.Now);
    }

    public static void OnFact(PerkContext ctx, CombatFact f)
    {
        if (!Has(Role.Decoy) || ctx == null || ctx.Player == null) return;
        if (!f.IsPrimary || f.threatId == 0 || f.quality == ThreatQuality.None) return;
        if (f.kind != CombatFactKind.Dodge && f.kind != CombatFactKind.LastMomentDodge) return;
        float now = f.time;
        bool recentDash = ctx.Dashing || now - ctx.LastDashEnd <= 0.4f;
        Vector2 at = recentDash && hasOrigin ? dashOrigin : (Vector2)ctx.Player.transform.position;
        int id, evicted;
        if (!Book.TrySpawn(f.threatId, at.x, at.y, now, out id, out evicted)) return;
        if (evicted != 0) KillShape(evicted);
        shapes[id] = GuardShape.Ring(at, 0.42f, DecoyColor, 0f, 0.07f);
        shapes[id].SetPulse(0.6f);
        GuardMarker.Flash(at, DecoyColor, 0.35f, 0.7f);
        if (Has(Role.Swap)) Gate.Arm(now);
        GuardUtil.Popup(at, "SURET", TempoUITheme.VioletSoft, 4.5f);
    }

    public static void Tick(PerkContext ctx, float now)
    {
        if (strikes.Count > 0)
        {
            strikeScratch.Clear();
            foreach (var kv in strikes) if (now > kv.Value.until || !Book.TryGet(kv.Value.decoyId, out _)) strikeScratch.Add(kv.Key);
            for (int i = 0; i < strikeScratch.Count; i++) strikes.Remove(strikeScratch[i]);
        }
        expired.Clear();
        Book.Expire(now, expired);
        for (int i = 0; i < expired.Count; i++)
        {
            KillShape(expired[i].id);
            if (Has(Role.Lure)) Lure(ctx, new Vector2(expired[i].x, expired[i].y), now);
        }
        // Suret son saniyesinde soner gibi yanip soner.
        IReadOnlyList<DecoyBook.Decoy> all = Book.All;
        for (int i = 0; i < all.Count; i++)
        {
            GuardShape s;
            if (shapes.TryGetValue(all[i].id, out s) && s != null) s.SetPulse(all[i].until - now < 1f ? 1f : 0.4f);
        }
        meter.fill01 = Book.capacity > 0 ? Mathf.Clamp01(Book.Count / (float)Book.capacity) : 0f;
        meter.highlighted = Has(Role.Swap) && Gate.Armed(now) && Book.Count > 0;
    }

    private static void KillShape(int id)
    {
        GuardShape s;
        if (shapes.TryGetValue(id, out s)) { GuardShape.Kill(s); shapes.Remove(id); }
    }

    // ───────────────────────── dusman hedefi ─────────────────────────

    public static bool AlternativeTarget(PerkContext ctx, EnemyBase enemy, float reach, bool ranged, bool begin, out Vector2 point)
    {
        point = Vector2.zero;
        if (!Has(Role.Decoy) || enemy == null || ctx == null || ctx.Player == null) return false;
        int eid = ThreatBridge.EntityId(enemy);
        float now = ctx.Now;
        DecoyBook.Decoy d;
        if (!begin)
        {
            int did;
            if (!assigned.TryGetValue(eid, out did) || !Book.TryGet(did, out d) || now >= d.until) { assigned.Remove(eid); return false; }
            point = new Vector2(d.x, d.y);
            return true;
        }
        assigned.Remove(eid);
        if (Book.Count == 0) return false;
        Vector2 ep = enemy.transform.position;
        float r = ranged ? PerkRegistry.D06RangedReach : reach + PerkRegistry.D06MeleeReachPad;
        if (!Book.TryNearest(ep.x, ep.y, r, now, out d)) return false;
        float decoyDist = Vector2.Distance(ep, new Vector2(d.x, d.y));
        float playerDist = Vector2.Distance(ep, ctx.Player.transform.position);
        if (!DecoyRules.Eligible(ThreatBridge.QualityOf(enemy), Random.value, PerkRegistry.D06EliteChance, decoyDist, playerDist, r, PerkRegistry.D06DistanceSlack))
            return false;
        if (assigned.Count > 32) assigned.Clear();
        assigned[eid] = d.id;
        point = new Vector2(d.x, d.y);
        return true;
    }

    /// <summary>
    /// Surete nisanli saldiri taahhut edildi: hedef bu surete SABITLENIR, suret henuz vurulmadi (inceleme 4, madde 7).
    /// Yakin dovusun temasi EnemyBrain'den (etkin evrede erisim + yay), merminin temasi merminin kendi yolundan gelir.
    /// Temas olmadan biterse (donemedi, duvara carpti, kesildi) suret yerinde kalir.
    /// </summary>
    public static void CommittedAt(PerkContext ctx, EnemyBase enemy, Vector2 point, bool ranged)
    {
        if (enemy == null || ctx == null) return;
        int eid = ThreatBridge.EntityId(enemy);
        int did;
        if (!assigned.TryGetValue(eid, out did)) return;
        assigned.Remove(eid);
        if (!Book.TryGet(did, out _)) return;
        if (strikes.Count > 32) strikes.Clear();
        strikes[eid] = new Strike { decoyId = did, ranged = ranged, until = ctx.Now + (ranged ? DecoyStrikeRules.RangedWindow : 4f) };
    }

    /// <summary>Sabitlenmis saldiri surete ulasti: suret tuketilir ve kirilir (D09 alan baskisi).</summary>
    public static void StrikeReached(PerkContext ctx, EnemyBase enemy)
    {
        if (enemy == null) return;
        int eid = ThreatBridge.EntityId(enemy);
        Strike st;
        if (!strikes.TryGetValue(eid, out st)) return;
        strikes.Remove(eid);
        DecoyBook.Decoy d;
        if (ctx == null || ctx.Now > st.until || !Book.TryGet(st.decoyId, out d)) return;
        Book.Remove(st.decoyId);
        KillShape(st.decoyId);
        Vector2 at = new Vector2(d.x, d.y);
        GuardMarker.Flash(at, TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.9f), 0.4f, 0.9f);
        if (Has(Role.Shatter)) Shatter(ctx, at, enemy);
        else GuardUtil.Popup(at, "ALDATILDI", TempoUITheme.VioletSoft, 4.5f);
    }

    /// <summary>Sabitlenmis yakin dovus saldirisi surete ulasmadan bitti: kayit duser, suret kalir.</summary>
    public static void StrikeEnded(EnemyBase enemy)
    {
        if (enemy == null || strikes.Count == 0) return;
        int eid = ThreatBridge.EntityId(enemy);
        Strike st;
        if (strikes.TryGetValue(eid, out st) && !st.ranged) strikes.Remove(eid);
    }

    /// <summary>Surete nisanli mermili saldirinin mermisi bu kare suretin yaricapindan gecti mi.</summary>
    public static void ProjectileMoved(PerkContext ctx, EnemyBase source, Vector2 from, Vector2 to)
    {
        if (strikes.Count == 0 || source == null || ctx == null) return;
        int eid = ThreatBridge.EntityId(source);
        Strike st;
        if (!strikes.TryGetValue(eid, out st) || !st.ranged) return;
        DecoyBook.Decoy d;
        if (ctx.Now > st.until || !Book.TryGet(st.decoyId, out d)) { strikes.Remove(eid); return; }
        if (DecoyStrikeRules.ProjectileReaches(from.x, from.y, to.x, to.y, d.x, d.y)) StrikeReached(ctx, source);
    }

    // ───────────────────────── takas ─────────────────────────

    public static bool TryRelocate(PerkContext ctx, Vector2 from, Vector2 moveInput, out Vector2 to)
    {
        to = from;
        if (!Has(Role.Swap) || ctx == null) return false;
        float now = ctx.Now;
        if (!Gate.CanSwap(now)) return false;
        DecoyBook.Decoy d;
        if (!Book.TryNewest(from.x, from.y, PerkRegistry.D08MaxRange, now, out d)) return false;
        Vector2 target = new Vector2(d.x, d.y);
        Vector2 toDecoy = target - from;
        if (!DecoyRules.InputAllowsSwap(moveInput.x, moveInput.y, toDecoy.x, toDecoy.y)) return false;
        Book.Remove(d.id);
        KillShape(d.id);
        Gate.OnSwap(now);
        to = target;
        GuardMarker.Flash(from, TempoUITheme.WithAlpha(TempoUITheme.VioletSoft, 0.8f), 0.45f, 0.6f);
        GuardMarker.Flash(target, TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.9f), 0.35f, 0.8f);
        GuardUtil.Popup(target, "TAKAS", TempoUITheme.Violet, 5f);
        // Birakilan konumda dikkat dagilir (D07): oyuncunun az onceki yeri bos kalir.
        if (Has(Role.Lure)) Lure(ctx, from, now);
        // Gizli sinerji (Hayalet + Ayna, Kirik Yansima): terk edilen nokta kisa sure saklanir.
        HiddenSynergyRuntime.NoteGhostSwap(from, now);
        return true;
    }

    // ───────────────────────── ikincil etkiler ─────────────────────────

    private static void Lure(PerkContext ctx, Vector2 at, float now)
    {
        List<EnemyBase> list = new List<EnemyBase>(GuardUtil.Gather(at, PerkRegistry.D07Radius));
        bool any = false;
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            ThreatQuality q = ThreatBridge.QualityOf(e);
            if (GuardMath.IsBossClass(q)) continue; // boss dikkatini kaybetmez
            if (!limiter.TryInterval(ThreatBridge.EntityId(e), PerkRegistry.D07PerEnemy, now)) continue;
            if (GuardUtil.Hesitate(e, GuardMath.IsHeavyTarget(q) ? PerkRegistry.D07EliteHesitate : PerkRegistry.D07Hesitate))
            {
                any = true;
                GuardMarker.Show(e, "lure", TempoUITheme.WithAlpha(TempoUITheme.VioletSoft, 0.7f), 0.5f, 0.3f);
            }
        }
        if (any) GuardMarker.Flash(at, TempoUITheme.WithAlpha(TempoUITheme.VioletSoft, 0.5f), 0.5f, PerkRegistry.D07Radius);
    }

    private static void Shatter(PerkContext ctx, Vector2 at, EnemyBase attacker)
    {
        GameObject player = ctx != null ? ctx.Player : null;
        float now = ctx != null ? ctx.Now : CombatCore.Now;
        List<EnemyBase> list = new List<EnemyBase>(GuardUtil.Gather(at, PerkRegistry.D09Radius));
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            if (!limiter.TryInterval(((long)ThreatBridge.EntityId(e) << 8) | 9L, PerkRegistry.D09PerEnemy, now)) continue;
            bool boss = GuardMath.IsBossClass(ThreatBridge.QualityOf(e));
            GuardUtil.SecondaryBalance(e, boss ? PerkRegistry.D09BossBalance01 : PerkRegistry.D09Balance01, player, boss ? 0f : PerkRegistry.D09Health);
            // Yalniz gorsel sarsilma: mekanik sendeleme gercek denge kirilmasina kalir (ikincil hasar kirmaz).
            if (!boss) HitRecoil.Kick(e.gameObject, (Vector2)e.transform.position - at, 5f);
        }
        BladeClashSpark.SpawnEcho(at, PerkRegistry.D09Radius);
        GuardUtil.Popup(at, "KIRIK SURET", TempoUITheme.Violet, 5.5f);
    }
}

/// <summary>Bir Hayalet rolunu acan ince davranis (D06 suret, D07 dikkat, D08 takas, D09 kirik suret, D10 dans).</summary>
public sealed class GhostRolePerk : PerkBehaviour
{
    private readonly GuardGhost.Role role;
    public GhostRolePerk(GuardGhost.Role role) { this.role = role; }
    private bool Leader { get { return GuardGhost.IsLeader(role); } }

    protected override void OnEnable() { GuardGhost.Acquire(role); }
    protected override void OnDisable() { GuardGhost.Release(role); }
    public override void OnRoomStarted() { if (Leader) GuardGhost.Reset(); }
    public override void Tick(float now, float dt) { if (Leader) GuardGhost.Tick(Ctx, now); }
    public override void OnFact(CombatFact fact) { if (Leader) GuardGhost.OnFact(Ctx, fact); }
    public override void OnDashStarted(Vector2 direction) { if (Leader) GuardGhost.OnDashStarted(Ctx); }
    public override void OnDashEnded() { if (Leader) GuardGhost.OnDashEnded(Ctx); }

    public override bool EnemyAlternativeTarget(EnemyBase enemy, float reach, bool ranged, bool begin, out Vector2 point)
    {
        point = Vector2.zero;
        return Leader && GuardGhost.AlternativeTarget(Ctx, enemy, reach, ranged, begin, out point);
    }

    public override void OnEnemyCommittedAtAlternativeTarget(EnemyBase enemy, Vector2 point, bool ranged)
    {
        if (Leader) GuardGhost.CommittedAt(Ctx, enemy, point, ranged);
    }

    public override void OnEnemyStrikeReachedAlternativeTarget(EnemyBase enemy) { if (Leader) GuardGhost.StrikeReached(Ctx, enemy); }
    public override void OnEnemyAlternativeStrikeEnded(EnemyBase enemy) { if (Leader) GuardGhost.StrikeEnded(enemy); }
    public override void OnEnemyProjectileMoved(EnemyBase source, Vector2 from, Vector2 to) { if (Leader) GuardGhost.ProjectileMoved(Ctx, source, from, to); }

    public override bool TryRelocateDash(Vector2 from, Vector2 moveInput, out Vector2 to)
    {
        to = from;
        return Leader && GuardGhost.TryRelocate(Ctx, from, moveInput, out to);
    }
}
