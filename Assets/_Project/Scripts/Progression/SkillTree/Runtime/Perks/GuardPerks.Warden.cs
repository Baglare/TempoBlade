using System.Collections.Generic;
using UnityEngine;

// Insan / Muhafiz uzmanlasmasi (H06-H10): Siginak. Ortak servis GuardSanctuary; alan kurallari saf SanctuaryZone'da.
// Oyunda yoldas yok: "oyuncu ve muttefikler" yalniz oyuncudur; H07 belgenin tekli kuralini uygular.

/// <summary>
/// Muhafiz servisi. H06: gercek dusman saldirisini engellemek (Parry, kusursuz Parry, kazanilan/dengeli carpisma; tehdit
/// basina bir) oyuncunun konumunda Siginak kurar. Tek etkin alan: yenisi eskisini tasir ve yeniler (alanlar birikmez).
/// Icerideyken dusman saldirisi hasari azalir (EffectMath; tum perk azaltmalariyla %75 tavan). H07: icerideki ilk agir
/// darbeye ek koruma (alan basina bir). H08: icerideki ilk agir darbe oyuncuyu savuramaz (hasar yine gelir), alan zayiflar.
/// H09: alandan cikinca korumanin bir kismi kisa sure tasinir (aralikli). H10: alan icindeki olumcul darbede alan kendini
/// feda eder, oyuncu cok az canla kalir, kisa koruma ve kisa dokunulmazlik (kaynaklarin en buyugu; toplanmaz) alir.
/// RUN basina bir kez (RunManager.runLastBastionSpent).
/// </summary>
public static class GuardSanctuary
{
    public enum Role { Zone = 0, Aegis = 1, Fortify = 2, Ward = 3, Bastion = 4 }

    private static readonly GuardRoleSet roles = new GuardRoleSet(5);
    public static readonly SanctuaryZone Zone = new SanctuaryZone
    {
        radius = PerkRegistry.H06Radius, duration = PerkRegistry.H06Duration, reduction = PerkRegistry.H06Reduction,
        weakRadius = PerkRegistry.H08WeakRadius, weakReduction = PerkRegistry.H08WeakReduction, spawnCooldown = PerkRegistry.H06Cooldown,
        fortifyInterval = PerkRegistry.H08Interval, wardSeconds = PerkRegistry.H09Seconds, wardShare = PerkRegistry.H09Share,
        wardRefresh = PerkRegistry.H09Refresh, sacrificeLockout = PerkRegistry.H10Lockout,
    };
    private static readonly PerkResourceMeter meter = new PerkResourceMeter { perkId = "H06", name = "Sığınak", color = TempoUITheme.Hex(0xE8C26A) };
    private static GuardShape ring;
    private static float protectUntil = float.NegativeInfinity;
    private static bool inside;

    private static readonly Color ZoneColor = TempoUITheme.Hex(0xE8C26A, 0.6f);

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
        Zone.Reset();
        GuardShape.Kill(ring);
        ring = null;
        protectUntil = float.NegativeInfinity;
        inside = false;
        meter.fill01 = 0f;
        meter.highlighted = false;
    }

    private static bool BastionSpent
    {
        get { return RunManager.Instance == null || RunManager.Instance.runLastBastionSpent; }
    }

    /// <summary>
    /// V3 P9 (Ek A H06 "gercek zamanlanmis/agir savunma; normal Gard spami degil"): Parry (zamanlanmis savunma) ve kazanilan
    /// ya da dengeli Clash. Gard (Guarded) bilerek yok: tutulan Gard odulsuz guvenliktir, Siginak dogurmaz.
    /// </summary>
    public static bool IsBlock(CombatFactKind k)
    {
        return k == CombatFactKind.Parry || k == CombatFactKind.PerfectParry || k == CombatFactKind.ClashWon
            || k == CombatFactKind.ClashOverwhelm || k == CombatFactKind.ClashEven;
    }

    public static void OnFact(PerkContext ctx, CombatFact f)
    {
        if (!Has(Role.Zone) || ctx == null || ctx.Player == null) return;
        if (!f.IsPrimary || f.threatId == 0 || f.quality == ThreatQuality.None || !IsBlock(f.kind)) return;
        if (!CombatCore.Facts.TryConsume(f.rootId, "sanctuary")) return;
        Vector2 p = ctx.Player.transform.position;
        bool replaced;
        if (!Zone.TrySpawn(p.x, p.y, f.time, out replaced)) return;
        GuardShape.Kill(ring);
        ring = GuardShape.Ring(p, Zone.Radius, ZoneColor, 0f, 0.07f);
        ring.SetPulse(0.25f);
        GuardUtil.Popup(p, replaced ? "SIĞINAK TAŞINDI" : "SIĞINAK", TempoUITheme.Hex(0xE8C26A), 5f);
    }

    public static void Tick(PerkContext ctx, float now)
    {
        bool active = Zone.Active(now);
        if (!active && ring != null) { GuardShape.Kill(ring); ring = null; }
        Vector2 p = ctx != null && ctx.Player != null ? (Vector2)ctx.Player.transform.position : Vector2.zero;
        inside = active && ctx != null && ctx.Player != null && Zone.Contains(p.x, p.y, now);
        if (Has(Role.Ward) && Zone.ObserveInside(inside, now) && ctx != null && ctx.Player != null)
            GuardMarker.Show(ctx.Player.transform, "ward", TempoUITheme.Hex(0xE8C26A, 0.8f), PerkRegistry.H09Seconds, 0.5f, 0.2f);
        if (ring != null && active) ring.SetPulse(Zone.Remaining(now) < 1.2f ? 1f : 0.25f);
        meter.fill01 = active ? Zone.Remaining(now) / Mathf.Max(0.01f, PerkRegistry.H06Duration) : 0f;
        meter.highlighted = inside;
    }

    /// <summary>
    /// Hasar azaltma: yalniz dusman saldirisi hasari (tehditli). Alan + H07 + H09 + H10 korumasi azaltma olarak eklenir;
    /// istatistik ve Durus jetonu ile birlikte PerkHooks.ModifyIncomingDamage'da tek kez birlesir (tavan %75; inceleme 4,
    /// madde 3). H10 olumcul darbe kurtarmasi ayri asamada (ModifyLethalDamage), birlesik sonuctan sonra.
    /// </summary>
    public static void ModifyIncomingDamage(PerkContext ctx, ref PerkIncomingDamage info)
    {
        if (ctx == null || ctx.Combat == null || info.amount <= 0f || info.threatId == 0) return;
        float now = ctx.Now;
        Vector2 p = ctx.Player != null ? (Vector2)ctx.Player.transform.position : Vector2.zero;
        bool inZone = ctx.Player != null && Zone.Contains(p.x, p.y, now);
        ThreatRecord r = CombatCore.Threats.Get(info.threatId);
        bool heavy = r != null && r.info.weight != ThreatWeight.Light;
        if (inZone) info.AddReduction(Zone.InsideReduction(now));
        if (inZone && heavy && Has(Role.Aegis) && Zone.TryAegis(now))
        {
            info.AddReduction(PerkRegistry.H07Reduction);
            GuardUtil.Popup(p, "FEDAKÂRLIK", TempoUITheme.Hex(0xE8C26A), 5f);
        }
        if (!inZone && Has(Role.Ward)) info.AddReduction(Zone.WardReduction(now));
        if (now < protectUntil) info.AddReduction(PerkRegistry.H10Reduction);
    }

    /// <summary>H10: alan icindeki olumcul darbe (run basina bir). Butun azaltmalar uygulandiktan sonra sorulur.</summary>
    public static void ModifyLethalDamage(PerkContext ctx, ref PerkIncomingDamage info)
    {
        if (ctx == null || ctx.Combat == null || info.amount <= 0f) return;
        float now = ctx.Now;
        Vector2 p = ctx.Player != null ? (Vector2)ctx.Player.transform.position : Vector2.zero;
        bool inZone = ctx.Player != null && Zone.Contains(p.x, p.y, now);
        if (Has(Role.Bastion) && inZone && !BastionSpent)
        {
            bool saved;
            float minHp = Mathf.Max(1f, ctx.Combat.MaxHealth * PerkRegistry.H10MinHealth01);
            info.amount = BastionRules.ClampLethal(info.amount, ctx.Combat.CurrentHealth, minHp, false, out saved);
            if (saved) LastBastion(ctx, p, now);
        }
    }

    private static void LastBastion(PerkContext ctx, Vector2 p, float now)
    {
        RunManager.Instance.runLastBastionSpent = true;
        Zone.TrySacrifice(now);
        GuardShape.Kill(ring);
        ring = null;
        protectUntil = now + PerkRegistry.H10Seconds;
        if (ctx.Controller != null) ctx.Controller.GrantFormInvulnerability(PerkRegistry.H10Invulnerability);
        List<EnemyBase> list = new List<EnemyBase>(GuardUtil.Gather(p, PerkRegistry.H10PulseRadius));
        for (int i = 0; i < list.Count; i++)
        {
            bool boss = GuardMath.IsBossClass(ThreatBridge.QualityOf(list[i]));
            GuardUtil.SecondaryBalance(list[i], boss ? PerkRegistry.H10BossPulseBalance01 : PerkRegistry.H10PulseBalance01, ctx.Player);
        }
        BladeClashSpark.SpawnEcho(p, PerkRegistry.H10PulseRadius);
        if (ctx.Player != null) GuardMarker.Show(ctx.Player.transform, "bastion", TempoUITheme.Hex(0xE8C26A), PerkRegistry.H10Seconds, 0.7f, 0.2f);
        GuardUtil.Popup(p, "İNSANLIĞIN SON KALESİ", TempoUITheme.Hex(0xE8C26A), 8f);
    }

    /// <summary>H08: icerideki ilk agir darbenin savrulmasi/sendelemesi onlenir (can hasari ayri yoldan gelir); alan zayiflar.</summary>
    public static void ModifyControl(PerkContext ctx, ref PerkControlInfo info)
    {
        if (!Has(Role.Fortify) || info.prevented || !info.heavy || info.kind != PerkControlKind.Stagger || ctx == null || ctx.Player == null) return;
        float now = ctx.Now;
        Vector2 p = ctx.Player.transform.position;
        if (!Zone.Contains(p.x, p.y, now) || !Zone.TryFortify(now)) return;
        info.prevented = true;
        if (ring != null) ring.SetRing(new Vector2(Zone.X, Zone.Y), Zone.Radius);
        GuardUtil.Popup(p, "SON KALE", TempoUITheme.Hex(0xE8C26A), 5.5f);
    }
}

/// <summary>Bir Muhafiz rolunu acan ince davranis (H06 siginak, H07 fedakarlik, H08 son kale, H09 muhur, H10 son kale).</summary>
public sealed class SanctuaryRolePerk : PerkBehaviour
{
    private readonly GuardSanctuary.Role role;
    public SanctuaryRolePerk(GuardSanctuary.Role role) { this.role = role; }
    private bool Leader { get { return GuardSanctuary.IsLeader(role); } }

    protected override void OnEnable() { GuardSanctuary.Acquire(role); }
    protected override void OnDisable() { GuardSanctuary.Release(role); }
    public override void OnRoomStarted() { if (Leader) GuardSanctuary.Reset(); }
    public override void Tick(float now, float dt) { if (Leader) GuardSanctuary.Tick(Ctx, now); }
    public override void OnFact(CombatFact fact) { if (Leader) GuardSanctuary.OnFact(Ctx, fact); }
    public override void ModifyIncomingDamage(ref PerkIncomingDamage info) { if (Leader) GuardSanctuary.ModifyIncomingDamage(Ctx, ref info); }
    public override void ModifyLethalDamage(ref PerkIncomingDamage info) { if (Leader) GuardSanctuary.ModifyLethalDamage(Ctx, ref info); }
    public override void ModifyControl(ref PerkControlInfo info) { if (Leader) GuardSanctuary.ModifyControl(Ctx, ref info); }
}
