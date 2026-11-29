using System.Collections.Generic;
using UnityEngine;

// Insan / Arindirici uzmanlasmasi (H14-H18). Ortak servis GuardPurifier; enerji saf WhiteFlame / CleanseCadence'ta.
// "Temizlenebilir olumsuz etki" tek yerde tanimlidir: PlayerController.CleanseExternalEffects (dis hareket kilidi ve dis
// hiz yavaslatmasi). "Temizlenebilir dusman enerji alani": henuz patlamamis TrapArea ve Avci bagi (TrapperTetherLink);
// boss alanlari ve Rezonator bolgeleri bu tanima girmez.

/// <summary>
/// Arindirici servisi. H14: her iki gecerli Insan Kalbi tetiklemesinde (aralikli) oyuncunun temizlenebilir olumsuz
/// etkileri kalkar ve kisa sure yeni hareket kilidine bagisiklik. H15: gard kirma, dusmanin dis kaynakli gecici
/// guclendirmelerini (rally, koruyucu bag) keser; kesildiyse kucuk ikincil hasar. H16: bagi koparilan dusman kisa sure
/// yeniden guclendirilemez. H17: arinma cevredeki temizlenebilir dusman alanlarini gecici etkisizlestirir. H18: koparilan
/// bag, temizlenen etki ve alan Beyaz Alev doldurur; arindirilacak bir sey birakmayan bosslarda gercek gard/denge kirilmasi
/// sinirli alternatif enerji verir. Doluyken sonraki gard kirma zincirleme arindirma dalgasi (ikincil hasar; boss'a yalniz
/// denge; boss temel mekanigi silinmez).
/// </summary>
public static class GuardPurifier
{
    public enum Role { Cleanse = 0, Cut = 1, Pure = 2, Ground = 3, Flame = 4 }

    private static readonly GuardRoleSet roles = new GuardRoleSet(5);
    public static readonly CleanseCadence Cadence = new CleanseCadence { everyN = PerkRegistry.H14EveryN, cooldown = PerkRegistry.H14Cooldown };
    public static readonly WhiteFlame Flame = new WhiteFlame();
    private static readonly RepeatLimiter limiter = new RepeatLimiter();
    private static readonly PerkResourceMeter meter = new PerkResourceMeter { perkId = "H18", name = "Beyaz Alev", color = TempoUITheme.TextBright };
    private static float immunityUntil = float.NegativeInfinity;

    private static readonly Color PureColor = TempoUITheme.Hex(0xF5F5F5, 0.85f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { roles.Clear(); Reset(); }

    public static bool Has(Role r) { return roles.Has((int)r); }
    public static bool IsLeader(Role r) { return roles.IsLeader((int)r); }

    public static void Acquire(Role r)
    {
        roles.Acquire((int)r);
        if (Has(Role.Flame) && !PerkHooks.ResourceMeters.Contains(meter)) PerkHooks.ResourceMeters.Add(meter);
    }

    public static void Release(Role r)
    {
        bool none = roles.Release((int)r);
        if (!Has(Role.Flame)) { PerkHooks.ResourceMeters.Remove(meter); Flame.Reset(); }
        if (none) Reset();
    }

    public static void Reset()
    {
        Cadence.Reset();
        Flame.Reset();
        limiter.Reset();
        immunityUntil = float.NegativeInfinity;
        meter.fill01 = 0f;
        meter.highlighted = false;
    }

    public static void OnFact(PerkContext ctx, CombatFact f)
    {
        if (ctx == null) return;
        float now = f.time;
        switch (f.kind)
        {
            case CombatFactKind.HeartTriggered:
                if (Has(Role.Cleanse) && Cadence.OnHeart(now)) Purify(ctx, now);
                break;
            case CombatFactKind.GuardBroken:
                if (f.IsPrimary && f.quality != ThreatQuality.None) OnGuardBreak(ctx, f, now);
                break;
            case CombatFactKind.BalanceBroken:
                if (f.IsPrimary && Has(Role.Flame) && GuardMath.IsBossClass(f.quality)) AddFlame(ctx, FlameSource.BossBreak, now);
                break;
        }
    }

    private static void AddFlame(PerkContext ctx, FlameSource s, float now)
    {
        if (!Has(Role.Flame)) return;
        bool was = Flame.Ready(now);
        Flame.Add(s, now);
        if (!was && Flame.Ready(now) && ctx.Player != null)
            GuardUtil.Popup(ctx.Player.transform.position, "BEYAZ ALEV HAZIR", TempoUITheme.TextBright, 5f);
    }

    /// <summary>H14 arinma (+ H17 alan temizligi).</summary>
    private static void Purify(PerkContext ctx, float now)
    {
        if (ctx.Controller == null || ctx.Player == null) return;
        int cleansed = ctx.Controller.CleanseExternalEffects(3f);
        immunityUntil = now + PerkRegistry.H14Immunity;
        Vector2 p = ctx.Player.transform.position;
        for (int i = 0; i < cleansed; i++) AddFlame(ctx, FlameSource.Cleanse, now);
        int zones = Has(Role.Ground) ? CleanseGround(p) : 0;
        for (int i = 0; i < Mathf.Min(zones, 2); i++) AddFlame(ctx, FlameSource.Zone, now);
        GuardMarker.Flash(p, PureColor, 0.45f, Has(Role.Ground) ? PerkRegistry.H17Radius : 1.2f);
        if (cleansed > 0 || zones > 0) GuardUtil.Popup(p, "ARINMA", TempoUITheme.TextBright, 5f);
    }

    /// <summary>H17: yakindaki temizlenebilir dusman alanlari: patlamamis tuzak gecici etkisiz, Avci bagi kopar.</summary>
    private static int CleanseGround(Vector2 p)
    {
        int n = 0;
        float r = PerkRegistry.H17Radius;
        TrapArea[] traps = Object.FindObjectsByType<TrapArea>(FindObjectsSortMode.None);
        for (int i = 0; i < traps.Length; i++)
        {
            TrapArea t = traps[i];
            if (t == null || !t.IsArmed || Vector2.Distance(p, t.transform.position) > r) continue;
            if (!t.Suppress(PerkRegistry.H17Seconds)) continue;
            n++;
            GuardMarker.Flash(t.transform.position, PureColor, 0.4f, 0.8f);
        }
        TrapperTetherLink[] tethers = Object.FindObjectsByType<TrapperTetherLink>(FindObjectsSortMode.None);
        for (int i = 0; i < tethers.Length; i++)
        {
            TrapperTetherLink l = tethers[i];
            if (l == null) continue;
            LineRenderer lr = l.GetComponent<LineRenderer>();
            float d = lr != null && lr.positionCount >= 2
                ? TrailGeometry.DistanceToSegment(p.x, p.y, lr.GetPosition(0).x, lr.GetPosition(0).y, lr.GetPosition(1).x, lr.GetPosition(1).y)
                : Vector2.Distance(p, l.transform.position);
            if (d > r) continue;
            Object.Destroy(l.gameObject);
            n++;
        }
        return n;
    }

    private static void OnGuardBreak(PerkContext ctx, CombatFact f, float now)
    {
        EnemyBase e = GuardUtil.EnemyOf(f);
        if (!GuardUtil.IsReal(e)) return;
        bool boss = GuardMath.IsBossClass(ThreatBridge.QualityOf(e));
        // H18: dolu alevle gard kirma dalgayi bosaltir.
        if (Has(Role.Flame) && Flame.TryRelease(now))
        {
            Wave(ctx, e.transform.position, PerkRegistry.H18WaveRadius, 1f, now, e);
            return;
        }
        int cut = Has(Role.Cut) ? Cut(ctx, e, now, true) : 0;
        if (cut > 0) { for (int i = 0; i < cut; i++) AddFlame(ctx, FlameSource.CutBuff, now); }
        else if (boss) AddFlame(ctx, FlameSource.BossBreak, now); // arindirilacak bir sey yok: sinirli alternatif enerji
    }

    /// <summary>H15/H16: dis guclendirmeleri keser (dusman basina aralikli); kesildiyse ikincil hasar ve yeniden kazanma engeli.</summary>
    private static int Cut(PerkContext ctx, EnemyBase e, float now, bool limited)
    {
        EnemySupportBuffReceiver b = e.GetSupportBuffReceiver();
        if (b == null) return 0;
        if (limited && !limiter.TryInterval(ThreatBridge.EntityId(e), PerkRegistry.H15PerEnemy, now)) return 0;
        int n = b.CutExternalBuffs();
        if (n <= 0) return 0;
        bool boss = GuardMath.IsBossClass(ThreatBridge.QualityOf(e));
        GuardUtil.SecondaryBalance(e, PerkRegistry.H15Balance01, ctx.Player, boss ? 0f : PerkRegistry.H15Health);
        if (Has(Role.Pure)) b.BlockExternalBuffs(boss ? PerkRegistry.H16BossSeconds : PerkRegistry.H16Seconds);
        GuardMarker.Show(e, "pureCut", PureColor, Has(Role.Pure) ? PerkRegistry.H16Seconds : 1f, 0.4f);
        GuardUtil.Popup(e.transform.position, "BAĞ KOPTU", TempoUITheme.TextBright, 5f);
        return n;
    }

    private static void Wave(PerkContext ctx, Vector2 center, float radius, float share, float now, EnemyBase origin)
    {
        List<EnemyBase> list = new List<EnemyBase>(GuardUtil.Gather(center, radius));
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            bool boss = GuardMath.IsBossClass(ThreatBridge.QualityOf(e));
            if (Has(Role.Cut)) Cut(ctx, e, now, false);
            GuardUtil.SecondaryBalance(e, (boss ? PerkRegistry.H18BossBalance01 : PerkRegistry.H18Balance01) * share, ctx.Player,
                boss ? 0f : PerkRegistry.H18Health * share);
        }
        BladeClashSpark.SpawnEcho(center, radius);
        GuardMarker.Flash(center, PureColor, 0.6f, radius);
        if (share < 1f) return;
        GuardUtil.Popup(center, "BEYAZ ALEV", TempoUITheme.TextBright, 7f);
        // Tek zincir sicramasi: dalganin disindaki en yakin gercek dusman (yari guc, kucuk yaricap).
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        if (all == null) return;
        EnemyBase best = null;
        float bestD = radius * 2f;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (!GuardUtil.IsReal(e) || e == origin) continue;
            float d = Vector2.Distance(center, e.transform.position);
            if (d <= radius || d > bestD) continue;
            bestD = d;
            best = e;
        }
        if (best != null) Wave(ctx, best.transform.position, radius * 0.6f, PerkRegistry.H18ChainShare, now, best);
    }

    public static void Tick(float now)
    {
        meter.fill01 = Flame.Pool.Fill01;
        meter.highlighted = Flame.Ready(now);
    }

    /// <summary>H14: arinmadan sonra kisa sure yeni dis hareket kilidi uygulanmaz.</summary>
    public static void ModifyControl(PerkContext ctx, ref PerkControlInfo info)
    {
        if (!Has(Role.Cleanse) || info.prevented || info.kind != PerkControlKind.MovementLock || ctx == null) return;
        if (ctx.Now < immunityUntil) info.prevented = true;
    }
}

/// <summary>Bir Arindirici rolunu acan ince davranis (H14 arinma, H15 bag koparma, H16 saf celik, H17 toprak, H18 beyaz alev).</summary>
public sealed class PurifierRolePerk : PerkBehaviour
{
    private readonly GuardPurifier.Role role;
    public PurifierRolePerk(GuardPurifier.Role role) { this.role = role; }
    private bool Leader { get { return GuardPurifier.IsLeader(role); } }

    protected override void OnEnable() { GuardPurifier.Acquire(role); }
    protected override void OnDisable() { GuardPurifier.Release(role); }
    public override void OnRoomStarted() { if (Leader) GuardPurifier.Reset(); }
    public override void Tick(float now, float dt) { if (Leader) GuardPurifier.Tick(now); }
    public override void OnFact(CombatFact fact) { if (Leader) GuardPurifier.OnFact(Ctx, fact); }
    public override void ModifyControl(ref PerkControlInfo info) { if (Leader) GuardPurifier.ModifyControl(Ctx, ref info); }
}
