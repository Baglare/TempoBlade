using System.Collections.Generic;
using UnityEngine;

// Parry / Ayna uzmanlasmasi (P14-P18): saklanan mermiler. Ortak servis GuardMirror; havuz saf MirrorPool'da.

/// <summary>
/// Ayna servisi. P14: mermiye kusursuz Parry merminin yansimasi yerine onu yakalar (yansitma kancasi) ve oyuncunun cevresinde
/// dondurur; yakin dovus kusursuz Parry'si ya da Iblis'te Kanli Kabul aralikli sinirli enerji kirigi uretir (menzilli rakip
/// olmayan savasta da calisir). P15: oyuncunun sonraki saldiri girdisi en eski mermiyi nisan yonune salar (oyuncu mermisi,
/// yansima hasar yolu; saklanan gercek mermi ilk isabette yansimanin kokunde birincil olgu, kirik ikincil). P16: farkli
/// kaynakli iki mermi birlesik "Prizma" mermisi olur (kucuk tablo). P17: savunulmamis sektirilebilir mermi oyuncuya isabet
/// etmek uzereyken bir saklanan mermi harcanarak engellenir (aralikli, odulsuz). P18: kapasite bes; tam havuzda sonraki
/// kusursuz Parry saldirana salvo atar (salvo isabetleri ikincil: Tempo/Nabiz/XP uretmez; bekleme).
/// </summary>
public static class GuardMirror
{
    public enum Role { Store = 0, Release = 1, Prism = 2, Intercept = 3, Crown = 4 }

    private static readonly GuardRoleSet roles = new GuardRoleSet(5);
    public static readonly MirrorPool Pool = new MirrorPool
    {
        lifetime = PerkRegistry.P14Lifetime, damageCap = PerkRegistry.P14DamageCap, shardCooldown = PerkRegistry.P14ShardCooldown,
        interceptCooldown = PerkRegistry.P17Cooldown, salvoCooldown = PerkRegistry.P18Cooldown, fuseCooldown = PerkRegistry.P16FuseCooldown,
    };
    private static readonly PerkResourceMeter meter = new PerkResourceMeter { perkId = "P14", name = "Ayna", color = TempoUITheme.Cyan };
    private static readonly List<GuardShape> orbit = new List<GuardShape>();
    private static readonly List<MirrorCharge> salvoScratch = new List<MirrorCharge>();

    private struct QueuedBolt { public float at; public Vector2 dir; public float damage; public long root; }
    private static readonly List<QueuedBolt> queued = new List<QueuedBolt>();

    private static GameObject pendingCapture;
    private static float pendingUntil;
    private static float orbitAngle;

    private static readonly Color BoltColor = TempoUITheme.Cyan;
    private static readonly Color PrismColor = TempoUITheme.VioletSoft;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { roles.Clear(); Reset(); }

    public static bool Has(Role r) { return roles.Has((int)r); }
    public static bool IsLeader(Role r) { return roles.IsLeader((int)r); }

    public static void Acquire(Role r)
    {
        roles.Acquire((int)r);
        Pool.capacity = Has(Role.Crown) ? PerkRegistry.P18Capacity : PerkRegistry.P14Capacity;
        if (!PerkHooks.ResourceMeters.Contains(meter)) PerkHooks.ResourceMeters.Add(meter);
    }

    public static void Release(Role r)
    {
        if (!roles.Release((int)r))
        {
            Pool.capacity = Has(Role.Crown) ? PerkRegistry.P18Capacity : PerkRegistry.P14Capacity;
            return;
        }
        Reset();
        PerkHooks.ResourceMeters.Remove(meter);
    }

    public static void Reset()
    {
        Pool.Reset();
        for (int i = 0; i < orbit.Count; i++) GuardShape.Kill(orbit[i]);
        orbit.Clear();
        queued.Clear();
        pendingCapture = null;
        meter.fill01 = 0f;
        meter.highlighted = false;
    }

    private static int TypeKeyOf(GameObject source)
    {
        EnemyBase e = source != null ? source.GetComponentInParent<EnemyBase>() : null;
        string t = e != null ? GuardDuel.TypeKeyOf(e) : (source != null ? source.name : "?");
        unchecked { int h = 17; for (int i = 0; i < t.Length; i++) h = h * 31 + t[i]; return h; }
    }

    // ───────────────────────── doldurma ─────────────────────────

    public static void OnParryResolved(PerkContext ctx, ParryEventData data)
    {
        if (!data.isPerfect || ctx == null || ctx.Player == null) return;
        float now = ctx.Now;
        // P18: tam havuzda kusursuz Parry salvoyu atar; bu Parry'nin mermisi normal yansir.
        if (Has(Role.Crown) && Pool.SalvoReady(now))
        {
            Salvo(ctx, data, now);
            return;
        }
        if (!Has(Role.Store)) return;
        if (data.isRanged)
        {
            pendingCapture = data.source;
            pendingUntil = now + 0.1f;
            return;
        }
        long root = ThreatBridge.RootOf(data.threatId);
        if (Pool.TryStoreShard(PerkRegistry.P14ShardDamage, TypeKeyOf(data.source), root, now))
            GuardUtil.Popup(ctx.Player.transform.position, "AYNA KIRIĞI", BoltColor, 4.5f);
    }

    /// <summary>
    /// Iblis uyarlamasi: Kanli Kabul (birincil, gercek tehdit) enerji kirigi uretir (ayni aralik). V3 P9 (Ek A P14 "uygun
    /// Perfect Kabul"): yalniz Perfect kademeli Kanli Kabul; normal kabul kirik uretmez (Parry yolu zaten Perfect ister).
    /// </summary>
    public static void OnFact(PerkContext ctx, CombatFact f)
    {
        if (ctx == null || ctx.Player == null) return;
        if (f.kind == CombatFactKind.AttackStarted && f.IsPrimary) { OnAttack(ctx, f.time); return; }
        if (!Has(Role.Store) || f.kind != CombatFactKind.BloodAccept || !f.IsPrimary || f.quality == ThreatQuality.None) return;
        ThreatRecord accepted = f.threatId != 0 ? CombatCore.Threats.Get(f.threatId) : null;
        if (accepted == null || accepted.defenseClass != DefenseOutcomeClass.Perfect) return;
        if (!CombatCore.Facts.TryConsume(f.rootId, "mirrorBlood")) return;
        EnemyBase e = GuardUtil.EnemyOf(f);
        if (Has(Role.Crown) && Pool.SalvoReady(f.time))
        {
            Salvo(ctx, new ParryEventData { isPerfect = true, source = e != null ? e.gameObject : null, threatId = f.threatId }, f.time);
            return;
        }
        if (Pool.TryStoreShard(PerkRegistry.P14ShardDamage, TypeKeyOf(e != null ? e.gameObject : null), f.rootId, f.time))
            GuardUtil.Popup(ctx.Player.transform.position, "AYNA KIRIĞI", BoltColor, 4.5f);
    }

    public static bool TryCapture(PerkContext ctx, GameObject projectile, float damage, long root, GameObject source)
    {
        if (!Has(Role.Store) || ctx == null || projectile == null || projectile != pendingCapture) return false;
        float now = ctx.Now;
        pendingCapture = null;
        if (now > pendingUntil || Pool.IsFull) return false;
        EnemyBase owner = source != null ? source.GetComponentInParent<EnemyBase>() : null;
        bool heavy = owner != null && GuardMath.IsHeavyTarget(ThreatBridge.QualityOf(owner));
        MirrorCharge c = new MirrorCharge
        {
            damage = damage, source = heavy ? MirrorSource.Heavy : MirrorSource.Ranged, typeKey = TypeKeyOf(source), root = root, fragment = false,
        };
        if (!Pool.TryStore(c, now)) return false;
        if (ctx.Player != null) GuardUtil.Popup(ctx.Player.transform.position, "DONMUŞ MERMİ", BoltColor, 5f);
        return true;
    }

    // ───────────────────────── salma ─────────────────────────

    private static void OnAttack(PerkContext ctx, float now)
    {
        if (!Has(Role.Release) || Pool.Count == 0) return;
        Vector2 aim = GuardUtil.AimOf(ctx);
        Vector2 from = (Vector2)ctx.Player.transform.position + aim * 0.6f;
        // Gizli sinerji (Hayalet + Ayna, Kirik Yansima): takastan hemen sonra salim terk edilen noktadan, kucuk carpanla.
        // Once yalniz onizleme; tuketim, bekleme ve kesif ancak gecerli bir yuk gercekten alinip ateslenince (inceleme 5, madde 16).
        Vector2 synOrigin;
        float synergyMult = HiddenSynergyRuntime.PeekBrokenReflection(ctx, ref from, ref aim, now, out synOrigin);
        MirrorCharge a, b;
        if (Has(Role.Prism) && Pool.TryTakeFusion(now, out a, out b))
        {
            PrismEffect fx = PrismTable.Resolve(a.source, b.source);
            float dmg = PrismTable.FusedDamage(a.damage, b.damage, PerkRegistry.P16SecondShare, PerkRegistry.P16DamageCap) * PerkRegistry.P15Damage * synergyMult;
            // Birlesik mermi: gercek saklanan merminin koku varsa onun ilk isabeti birincil; iki kirik birlesimi ikincil.
            bool frag = a.fragment && b.fragment;
            long root = !a.fragment ? a.root : b.root;
            GuardMirrorBolt.Fire(ctx.Player, from, aim, Mathf.Min(dmg, PerkRegistry.P16DamageCap), root, frag, fx, PrismColor);
            if (synergyMult > 1f) HiddenSynergyRuntime.CommitBrokenReflection(synOrigin, now);
            GuardUtil.Popup(ctx.Player.transform.position, "PRİZMA", PrismColor, 5f);
            return;
        }
        MirrorCharge c;
        if (!Pool.TryTakeOldest(now, out c)) return; // suresi dolmus yuk: atis yok, sinerji de tuketilmez
        GuardMirrorBolt.Fire(ctx.Player, from, aim, c.damage * PerkRegistry.P15Damage * synergyMult, c.root, c.fragment, PrismEffect.None, BoltColor);
        if (synergyMult > 1f) HiddenSynergyRuntime.CommitBrokenReflection(synOrigin, now);
    }

    private static void Salvo(PerkContext ctx, ParryEventData data, float now)
    {
        salvoScratch.Clear();
        if (Pool.TakeSalvo(now, salvoScratch) == 0) return;
        EnemyBase target = data.source != null ? data.source.GetComponentInParent<EnemyBase>() : null;
        if (target == null) target = GuardUtil.OwnerOf(data.threatId);
        Vector2 p = ctx.Player.transform.position;
        Vector2 baseDir = target != null ? ((Vector2)target.transform.position - p) : GuardUtil.AimOf(ctx);
        if (baseDir.sqrMagnitude < 0.0001f) baseDir = GuardUtil.AimOf(ctx);
        bool boss = target != null && GuardMath.IsBossClass(ThreatBridge.QualityOf(target));
        int n = salvoScratch.Count;
        for (int i = 0; i < n; i++)
        {
            float t = n == 1 ? 0.5f : i / (float)(n - 1);
            float angle = Mathf.Lerp(-PerkRegistry.P18Cone * 0.5f, PerkRegistry.P18Cone * 0.5f, t);
            Vector2 d = (Vector2)(Quaternion.Euler(0f, 0f, angle) * baseDir.normalized);
            float dmg = PrismTable.SalvoBoltDamage(salvoScratch[i].damage, i, boss, PerkRegistry.P18BoltCap, PerkRegistry.P18BossFollowShare);
            queued.Add(new QueuedBolt { at = now + i * PerkRegistry.P18Stagger, dir = d, damage = dmg, root = salvoScratch[i].root });
        }
        GuardUtil.Popup(p, "AYNA TACI!", TempoUITheme.Violet, 7.5f);
    }

    // ───────────────────────── engelleme ─────────────────────────

    public static bool TryIntercept(PerkContext ctx, GameObject projectile, int threatId)
    {
        if (!Has(Role.Intercept) || ctx == null || ctx.Player == null) return false;
        if (!Pool.TrySpendIntercept(ctx.Now)) return false;
        Vector2 at = projectile != null ? (Vector2)projectile.transform.position : (Vector2)ctx.Player.transform.position;
        GuardMarker.Flash(at, TempoUITheme.WithAlpha(BoltColor, 0.9f), 0.3f, 0.6f);
        GuardUtil.Popup(ctx.Player.transform.position, "TERS YÖRÜNGE", BoltColor, 5f);
        return true;
    }

    // ───────────────────────── kare ─────────────────────────

    public static void Tick(PerkContext ctx, float now, float dt)
    {
        Pool.Expire(now);
        if (ctx != null && ctx.Player != null)
        {
            for (int i = queued.Count - 1; i >= 0; i--)
            {
                if (now < queued[i].at) continue;
                QueuedBolt q = queued[i];
                queued.RemoveAt(i);
                Vector2 from = (Vector2)ctx.Player.transform.position + q.dir * 0.6f;
                // Salvo mermileri ikincil (parca): birincil odul, Tempo ya da Nabiz adimi uretmez.
                GuardMirrorBolt.Fire(ctx.Player, from, q.dir, q.damage, q.root, true, PrismEffect.None, TempoUITheme.Violet);
            }
            DrawOrbit(ctx, now, dt);
        }
        meter.fill01 = Pool.Fill01;
        meter.highlighted = Has(Role.Crown) && Pool.SalvoReady(now);
    }

    private static void DrawOrbit(PerkContext ctx, float now, float dt)
    {
        int n = Pool.Count;
        while (orbit.Count > n) { GuardShape.Kill(orbit[orbit.Count - 1]); orbit.RemoveAt(orbit.Count - 1); }
        for (int i = orbit.Count - 1; i >= 0; i--) if (orbit[i] == null) orbit.RemoveAt(i);
        orbitAngle += dt * 2.2f;
        Vector2 c = ctx.Player.transform.position;
        IReadOnlyList<MirrorCharge> all = Pool.All;
        for (int i = 0; i < n; i++)
        {
            float a = orbitAngle + i * Mathf.PI * 2f / Mathf.Max(1, n);
            Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * PerkRegistry.P14OrbitRadius;
            Color col = all[i].source == MirrorSource.Shard ? BoltColor : (all[i].source == MirrorSource.Heavy ? TempoUITheme.Crimson : TempoUITheme.VioletSoft);
            if (i >= orbit.Count) orbit.Add(GuardShape.Ring(p, 0.13f, col, 0f, 0.06f));
            orbit[i].SetRing(p, 0.13f);
            orbit[i].SetColor(col);
        }
    }
}

/// <summary>Bir Ayna rolunu acan ince davranis (P14 saklama, P15 salma, P16 prizma, P17 ters yorunge, P18 tac).</summary>
public sealed class MirrorRolePerk : PerkBehaviour
{
    private readonly GuardMirror.Role role;
    public MirrorRolePerk(GuardMirror.Role role) { this.role = role; }
    private bool Leader { get { return GuardMirror.IsLeader(role); } }

    protected override void OnEnable() { GuardMirror.Acquire(role); }
    protected override void OnDisable() { GuardMirror.Release(role); }
    public override void OnRoomStarted() { if (Leader) GuardMirror.Reset(); }
    public override void Tick(float now, float dt) { if (Leader) GuardMirror.Tick(Ctx, now, dt); }
    public override void OnFact(CombatFact fact) { if (Leader) GuardMirror.OnFact(Ctx, fact); }
    public override void OnParryResolved(ParryEventData data) { if (Leader) GuardMirror.OnParryResolved(Ctx, data); }

    public override bool TryCaptureDeflectedProjectile(GameObject projectile, float damage, long reflectRoot, GameObject source)
    {
        return Leader && GuardMirror.TryCapture(Ctx, projectile, damage, reflectRoot, source);
    }

    public override bool TryInterceptProjectile(GameObject projectile, int threatId, float damage)
    {
        return Leader && GuardMirror.TryIntercept(Ctx, projectile, threatId);
    }
}
