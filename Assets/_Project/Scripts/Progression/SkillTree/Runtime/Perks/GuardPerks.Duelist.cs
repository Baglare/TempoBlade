using System.Collections.Generic;
using UnityEngine;

// Parry / Duellocu uzmanlasmasi (P06-P10). Ortak servis GuardDuel. Insan'da kusursuz Parry, Iblis'te Kanli Kabul ve
// her iki formda kazanilan/ezici carpisma ayni perk kimliklerini tetikler (belge 3.2 Iblis uyarlamasi).

/// <summary>
/// Duellocu servisi. "Karsilik": birincil, gercek tehdide kusursuz Parry / Kanli Kabul / kazanilan carpisma (kok basina bir).
/// P06: karsilik saldiranda yonsel aciklik acar (dunyada sabit kanat; oyuncunun nisan yonune egilimi hangi kanat oldugunu
/// secer). Yay icinden ilk dogrudan isabet tuketir: ek can ve denge hasari, OpeningUsed olgusu (konumsal aciklik
/// defteriyle ayni etiket; D16/D18 ile dogal sinerji). P07: aciklik kullanilmadan beklenirse (yakinda kalarak) "okuma"ya
/// donusur: o dusmanin sonraki saldiri uyarisi belirgin sayacla gosterilir (yalniz sunum; zamanlama degismez). P08: aciklik
/// karsiligi o dusmanin AYNI saldiriyi kisa sure secmesini engeller (tek hamle; muhur bitince bagisiklik; tek saldirili
/// dusmana uygulanmaz). P09: ayni dusmanin uc farkli saldirisina karsilik -> zayiflik (boss: belirgin denge hasari). P10:
/// karsilasmada dusman turunun saldirilari ogrenilir: ogrenilen saldiriya kusursuz pencere sinirli genisler (otomatik
/// Parry yok) ve sonraki karsilik isabeti guclenir.
/// </summary>
public static class GuardDuel
{
    public enum Role { Opening = 0, Read = 1, Seal = 2, Verdict = 3, Mastery = 4 }

    private static readonly GuardRoleSet roles = new GuardRoleSet(5);
    public static readonly DirectionalOpeningBook Openings = new DirectionalOpeningBook
    {
        duration = PerkRegistry.P06Duration, bossDuration = PerkRegistry.P06BossDuration, halfArcDegrees = PerkRegistry.P06HalfArc,
    };
    public static readonly ReadBook Reads = new ReadBook
    {
        duration = PerkRegistry.P07ReadSeconds, cooldown = PerkRegistry.P07Cooldown, bossCooldown = PerkRegistry.P07BossCooldown,
    };
    public static readonly MoveSeal Seals = new MoveSeal
    {
        seconds = PerkRegistry.P08Seconds, bossSeconds = PerkRegistry.P08BossSeconds,
        immunity = PerkRegistry.P08Immunity, bossImmunity = PerkRegistry.P08BossImmunity,
    };
    public static readonly VerdictLedger Verdicts = new VerdictLedger { required = PerkRegistry.P09Required, cooldown = PerkRegistry.P09Cooldown };
    public static readonly Repertoire Learned = new Repertoire
    {
        maxStacks = PerkRegistry.P10MaxStacks, minGap = PerkRegistry.P10Gap, windowPerStack = PerkRegistry.P10WindowPerStack,
        windowCap = PerkRegistry.P10WindowCap, bossWindowCap = PerkRegistry.P10BossWindowCap,
    };

    private struct Weakness { public float until; public float health; public float balance; }
    private struct Counter { public float until; public int stacks; }
    private struct PendingOpening { public int enemyId; public string attackKey; public bool boss; }

    private static readonly Dictionary<int, Weakness> weak = new Dictionary<int, Weakness>();
    private static readonly Dictionary<int, Counter> counters = new Dictionary<int, Counter>();
    private static readonly Dictionary<long, PendingOpening> pending = new Dictionary<long, PendingOpening>();
    private static readonly Dictionary<int, GuardShape> flankShapes = new Dictionary<int, GuardShape>();
    private static readonly List<int> scratchIds = new List<int>();
    private static float nextPoll;

    private static readonly Color OpenColor = TempoUITheme.Violet;
    private static readonly Color ReadColor = TempoUITheme.Cyan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { roles.Clear(); Reset(); }

    public static bool Has(Role r) { return roles.Has((int)r); }
    public static bool IsLeader(Role r) { return roles.IsLeader((int)r); }
    public static void Acquire(Role r) { roles.Acquire((int)r); }

    public static void Release(Role r)
    {
        if (roles.Release((int)r)) Reset();
    }

    public static void Reset()
    {
        Openings.Reset();
        Reads.Reset();
        Seals.Reset();
        Verdicts.Reset();
        Learned.Reset();
        weak.Clear();
        counters.Clear();
        pending.Clear();
        foreach (var kv in flankShapes) GuardShape.Kill(kv.Value);
        flankShapes.Clear();
    }

    /// <summary>Duellocu "karsiligi" sayilan savunma sonucu (Insan kusursuz Parry, Iblis Kanli Kabul, ustun carpisma).</summary>
    public static bool IsAnswer(CombatFactKind k)
    {
        return k == CombatFactKind.PerfectParry || k == CombatFactKind.BloodAccept
            || k == CombatFactKind.ClashWon || k == CombatFactKind.ClashOverwhelm;
    }

    public static string TypeKeyOf(EnemyBase e)
    {
        if (e == null) return "?";
        return e.EnemyData != null ? e.EnemyData.name : e.GetType().Name;
    }

    // ───────────────────────── olaylar ─────────────────────────

    public static void OnFact(PerkContext ctx, CombatFact f)
    {
        if (ctx == null) return;
        if (f.kind == CombatFactKind.HitLanded) { PublishOpeningUse(f); return; }
        if (!f.IsPrimary || f.threatId == 0 || f.quality == ThreatQuality.None || !IsAnswer(f.kind)) return;
        if (!CombatCore.Facts.TryConsume(f.rootId, "duelAnswer")) return;
        ThreatRecord r = CombatCore.Threats.Get(f.threatId);
        EnemyBase e = GuardUtil.EnemyOf(f);
        if (e == null && r != null) e = GuardUtil.FindEnemy(r.info.ownerId);
        if (!GuardUtil.IsReal(e)) return;
        int eid = ThreatBridge.EntityId(e);
        string attackKey = r != null ? r.info.attackKey : "attack";
        bool boss = GuardMath.IsBossClass(ThreatBridge.QualityOf(e));
        float now = f.time;

        if (Has(Role.Opening) && ctx.Player != null)
        {
            Vector2 to = (Vector2)ctx.Player.transform.position - (Vector2)e.transform.position;
            Vector2 lean = GuardUtil.AimOf(ctx);
            float fx, fy;
            DuelGeometry.FlankDirection(to.x, to.y, lean.x, lean.y, out fx, out fy);
            if (Openings.TryOpen(eid, f.threatId, fx, fy, boss, attackKey, now))
            {
                ShowFlank(e, eid, new Vector2(fx, fy), boss ? PerkRegistry.P06BossDuration : PerkRegistry.P06Duration);
                GuardUtil.Popup(e.transform.position, "AÇIK KANAT", OpenColor, 5f);
            }
        }

        if (Has(Role.Verdict) && Verdicts.Answer(eid, attackKey, now))
        {
            if (boss)
            {
                GuardUtil.SecondaryBalance(e, PerkRegistry.P09BossBalance01, ctx.Player);
                SetWeak(eid, now + PerkRegistry.P09BossSeconds, PerkRegistry.P09BossHealth, 1f);
            }
            else SetWeak(eid, now + PerkRegistry.P09WeakSeconds, PerkRegistry.P09Health, PerkRegistry.P09Balance);
            GuardMarker.Show(e, "verdict", TempoUITheme.Crimson, boss ? PerkRegistry.P09BossSeconds : PerkRegistry.P09WeakSeconds, 0.46f);
            GuardUtil.Popup(e.transform.position, "HÜKÜM", TempoUITheme.Crimson, 6.5f);
        }

        if (Has(Role.Mastery))
        {
            int stacks = Learned.Learn(Repertoire.KeyOf(TypeKeyOf(e), attackKey), now);
            if (stacks > 0)
            {
                if (counters.Count > 32) counters.Clear();
                counters[eid] = new Counter { until = now + PerkRegistry.P10CounterWindow, stacks = stacks };
                if (stacks >= PerkRegistry.P10MaxStacks) GuardUtil.Popup(e.transform.position, "ÖĞRENİLDİ", ReadColor, 4.5f);
            }
        }
    }

    private static void SetWeak(int eid, float until, float health, float balance)
    {
        if (weak.Count > 32) weak.Clear();
        weak[eid] = new Weakness { until = until, health = health, balance = balance };
    }

    private static void ShowFlank(EnemyBase e, int eid, Vector2 flank, float seconds)
    {
        GuardShape old;
        if (flankShapes.TryGetValue(eid, out old)) GuardShape.Kill(old);
        Vector2 c = (Vector2)e.transform.position + flank * 0.9f;
        GuardShape s = GuardShape.Ring(c, 0.3f, TempoUITheme.WithAlpha(OpenColor, 0.95f), seconds, 0.07f, true);
        s.SetPulse(0.5f);
        flankShapes[eid] = s;
    }

    private static void HideFlank(int eid)
    {
        GuardShape s;
        if (flankShapes.TryGetValue(eid, out s)) { GuardShape.Kill(s); flankShapes.Remove(eid); }
    }

    public static void ModifyHit(PerkContext ctx, ref PerkHitInfo info)
    {
        if (ctx == null || info.enemy == null || ctx.Player == null) return;
        float now = ctx.Now;
        int eid = ThreatBridge.EntityId(info.enemy);

        Weakness w;
        if (weak.TryGetValue(eid, out w))
        {
            if (now <= w.until) { info.healthDamageMult *= w.health; info.stabilityMult *= w.balance; }
            else weak.Remove(eid);
        }

        if (!info.firstHitOnTarget) return;

        Counter c;
        if (counters.TryGetValue(eid, out c))
        {
            counters.Remove(eid);
            if (now <= c.until)
            {
                info.healthDamageMult *= 1f + PerkRegistry.P10HealthPerStack * c.stacks;
                info.stabilityMult *= 1f + PerkRegistry.P10BalancePerStack * c.stacks;
            }
        }

        if (!Has(Role.Opening)) return;
        Vector2 to = (Vector2)ctx.Player.transform.position - (Vector2)info.enemy.transform.position;
        DirectionalOpeningBook.Entry entry;
        if (!Openings.TryConsume(eid, to.x, to.y, now, out entry)) return;
        info.healthDamageMult *= PerkRegistry.P06Health;
        info.stabilityMult *= entry.boss ? PerkRegistry.P06BossBalance : PerkRegistry.P06Balance;
        HideFlank(eid);
        if (pending.Count > 32) pending.Clear();
        pending[info.rootId] = new PendingOpening { enemyId = eid, attackKey = entry.attackKey, boss = entry.boss };
        GuardUtil.Popup(info.enemy.transform.position, "ÇÖZÜLEN GARD", OpenColor, 5.5f);
    }

    /// <summary>Aciklik isabeti gercekten indiyse (birincil, hasarli): OpeningUsed (tek etiket) ve P08 muhru.</summary>
    private static void PublishOpeningUse(CombatFact f)
    {
        if (!f.IsPrimary || f.quality == ThreatQuality.None || f.magnitude <= 0f) return;
        PendingOpening p;
        if (!pending.TryGetValue(f.rootId, out p) || p.enemyId != f.enemyId) return;
        pending.Remove(f.rootId);
        GuardOpenings.NoteSource(f.rootId, OpeningSource.ParryOrClash);
        if (CombatCore.Facts.TryConsume(f.rootId, "opening"))
            CombatCore.Publish(CombatFactKind.OpeningUsed, f.rootId, f.magnitude, 0, f.enemyId, f.quality, f.subject);
        // P08: muhur yalniz dusmanin SU AN gercek kosullardan (menzil, bekleme, zincir devami, zeka) gecen baska bir
        // saldirisi varsa uygulanir; yoksa muhur yok (dusman yapacak saldirisiz kalmaz; inceleme 4, madde 6).
        EnemyBrain sealBrain = Has(Role.Seal) ? GuardUtil.EnemyOf(f) as EnemyBrain : null;
        if (sealBrain != null && sealBrain.HasOtherUsableAttack(p.attackKey) && Seals.TryLock(p.enemyId, p.attackKey, p.boss, f.time))
            GuardUtil.Popup(sealBrain.transform.position, "KILIÇ BAĞI", OpenColor, 4.5f);
    }

    public static void Tick(PerkContext ctx, float now)
    {
        if (!Has(Role.Read) || now < nextPoll || ctx == null || ctx.Player == null) return;
        nextPoll = now + 0.1f;
        scratchIds.Clear();
        Openings.CollectOpen(now, scratchIds);
        Vector2 p = ctx.Player.transform.position;
        for (int i = 0; i < scratchIds.Count; i++)
        {
            int eid = scratchIds[i];
            EnemyBase e = GuardUtil.FindEnemy(eid);
            if (!GuardUtil.IsReal(e)) continue;
            float d = Vector2.Distance(p, e.transform.position);
            if (!Openings.TryConvertToRead(eid, PerkRegistry.P07Hold, d, PerkRegistry.P07MaxDistance, now)) continue;
            HideFlank(eid);
            bool boss = GuardMath.IsBossClass(ThreatBridge.QualityOf(e));
            if (Reads.TryGrant(eid, boss, now))
            {
                GuardMarker.Show(e, "duelRead", TempoUITheme.WithAlpha(ReadColor, 0.8f), PerkRegistry.P07ReadSeconds, 0.36f);
                GuardUtil.Popup(e.transform.position, "İKİNCİ NİYET", ReadColor, 4.5f);
            }
        }
    }

    /// <summary>P07: okunan dusmanin sonraki saldirisi belirgin sayacla gosterilir (zamanlama ve hasar degismez).</summary>
    public static void OnThreatIssued(EnemyBase enemy, int threatId, bool heavy)
    {
        if (!Has(Role.Read) || enemy == null) return;
        int eid = ThreatBridge.EntityId(enemy);
        float now = CombatCore.Now;
        if (!Reads.TryConsume(eid, now)) return;
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        float lead = r != null ? Mathf.Max(0.2f, r.hitAt - now) : 0.6f;
        Color c = heavy ? TempoUITheme.Crimson : new Color(1f, 0.85f, 0.3f);
        GuardMarker.Hide(enemy, "duelRead");
        GuardMarker.Show(enemy, "duelCue", c, lead + 0.1f, 0.5f);
        GuardShape.Ring(enemy.transform.position, 1.1f, TempoUITheme.WithAlpha(c, 0.9f), lead, 0.08f, true);
        GuardUtil.Popup(enemy.transform.position, heavy ? "AĞIR GELİYOR" : "HIZLI GELİYOR", c, 6f);
    }

    public static bool MoveSuppressed(EnemyBase enemy, string moveId)
    {
        return Has(Role.Seal) && enemy != null && Seals.IsLocked(ThreatBridge.EntityId(enemy), moveId, CombatCore.Now);
    }

    public static float WindowBonus(int threatId)
    {
        if (!Has(Role.Mastery)) return 0f;
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        if (r == null) return 0f;
        EnemyBase e = GuardUtil.FindEnemy(r.info.ownerId);
        if (e == null) return 0f;
        return Learned.WindowBonus(Repertoire.KeyOf(TypeKeyOf(e), r.info.attackKey), GuardMath.IsBossClass(r.info.quality));
    }
}

/// <summary>Bir Duellocu rolunu acan ince davranis (P06 aciklik, P07 okuma, P08 bag, P09 hukum, P10 ustalik).</summary>
public sealed class DuelRolePerk : PerkBehaviour
{
    private readonly GuardDuel.Role role;
    public DuelRolePerk(GuardDuel.Role role) { this.role = role; }
    private bool Leader { get { return GuardDuel.IsLeader(role); } }

    protected override void OnEnable() { GuardDuel.Acquire(role); }
    protected override void OnDisable() { GuardDuel.Release(role); }
    public override void OnRoomStarted() { if (Leader) GuardDuel.Reset(); }
    public override void Tick(float now, float dt) { if (Leader) GuardDuel.Tick(Ctx, now); }
    public override void OnFact(CombatFact fact) { if (Leader) GuardDuel.OnFact(Ctx, fact); }
    public override void ModifyHit(ref PerkHitInfo info) { if (Leader) GuardDuel.ModifyHit(Ctx, ref info); }
    public override void OnEnemyThreatIssued(EnemyBase enemy, int threatId, bool heavy) { if (Leader) GuardDuel.OnThreatIssued(enemy, threatId, heavy); }
    public override bool EnemyMoveSuppressed(EnemyBase enemy, string moveId) { return Leader && GuardDuel.MoveSuppressed(enemy, moveId); }
    public override float PerfectParryWindowBonus(int threatId) { return Leader ? GuardDuel.WindowBonus(threatId) : 0f; }
}
