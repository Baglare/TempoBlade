using System.Collections.Generic;
using UnityEngine;

// F6 Parry agaci davranislari: Duellocu Yan (P11-P13), Ayna Yan (P19-P21), Celik Yan (P27; P28 istatistik).
// Celik Buyuk/Ustalik (P22-P26) GuardPerks.cs icindeki GuardSteel kaynagi + SteelRolePerk ile calisir.

/// <summary>
/// P11 Ilk Izlenim: odada her yeni dusman turunun ilk saldiri uyarisi (tehdit acildigi an) dusmanin uzerinde belirgin bir
/// halka ve "!" ile vurgulanir. Yalniz bilgi: saldirinin zamanlamasi ve hasari degismez. Boss: her farkli saldiri adinin
/// ilk uyarisi (tur basina degil).
/// </summary>
public sealed class FirstImpressionPerk : PerkBehaviour
{
    private readonly HashSet<int> seenThreats = new HashSet<int>();
    private readonly HashSet<string> seenTypes = new HashSet<string>();
    private readonly List<ThreatRecord> scratch = new List<ThreatRecord>();
    private float nextPoll;

    public override void Tick(float now, float dt)
    {
        if (now < nextPoll) return;
        nextPoll = now + 0.1f;
        scratch.Clear();
        CombatCore.Threats.CollectImminent(now, PerkRegistry.P11Horizon, scratch);
        for (int i = 0; i < scratch.Count; i++)
        {
            ThreatRecord r = scratch[i];
            if (r.info.isProjectile || r.info.quality == ThreatQuality.None || !seenThreats.Add(r.id)) continue;
            EnemyBase e = GuardUtil.FindEnemy(r.info.ownerId);
            if (e == null || e.IsDying) continue;
            string type = e.EnemyData != null ? e.EnemyData.name : e.GetType().Name;
            if (GuardMath.IsBossClass(r.info.quality)) type += "|" + (r.info.attackKey ?? "");
            if (!seenTypes.Add(type)) continue;
            bool heavy = r.info.weight != ThreatWeight.Light;
            Color c = heavy ? TempoUITheme.Crimson : new Color(1f, 0.85f, 0.3f);
            GuardMarker.Show(e, "firstImpression", c, Mathf.Max(0.3f, r.hitAt - now + 0.15f), 0.42f);
            GuardUtil.Popup(e.transform.position, "!", c, 8f);
        }
        scratch.Clear();
        if (seenThreats.Count > 256) seenThreats.Clear();
    }

    public override void OnRoomStarted() { seenThreats.Clear(); seenTypes.Clear(); }
    protected override void OnDisable() { seenThreats.Clear(); seenTypes.Clear(); }
}

/// <summary>
/// P12 Son Savunma: kritik canda odanin ilk basarili Parry'si (Iblis: zamanlanmis Kanli Kabul) gercek bir tehditten kucuk
/// iyilesme verir. Oda basina bir kez, ortak iyilesme butcesinden, saldiri basina tek iyilesme.
/// </summary>
public sealed class LastDefensePerk : PerkBehaviour
{
    private bool used;

    public override void OnFact(CombatFact fact)
    {
        if (used || Ctx == null || !fact.IsPrimary || fact.threatId == 0 || fact.quality == ThreatQuality.None) return;
        if (fact.kind != CombatFactKind.Parry && fact.kind != CombatFactKind.PerfectParry && fact.kind != CombatFactKind.BloodAccept) return;
        if (Ctx.Health01 > PerkRegistry.GuardCriticalHealth01) return;
        if (GuardHeal.TryHeal(Ctx, fact.rootId, PerkRegistry.P12Heal01, "SON SAVUNMA")) used = true;
    }

    public override void OnRoomStarted() { used = false; GuardHeal.ResetRoom(); }
}

/// <summary>
/// P13 Sabirli Celik: belirli sure saldiri baslatmadan hazir beklemek sonraki Parry'nin toparlanmasini kisaltir (kisa
/// sureli tek katki; birikmez; DefenseRecoveryMult alt siniri gecerli). Basarili Parry sonrasi bekleme.
/// </summary>
public sealed class PatientSteelPerk : PerkBehaviour
{
    private readonly PatienceGate gate = new PatienceGate { idleSeconds = PerkRegistry.P13IdleSeconds, cooldown = PerkRegistry.P13Cooldown };

    public override void OnFact(CombatFact fact)
    {
        if (fact.IsPrimary && fact.kind == CombatFactKind.AttackStarted) gate.OnAttack(fact.time);
    }

    public override void Tick(float now, float dt)
    {
        gate.Seed(now);
        // V3 P9: kisaltma pencere BASARIYLA kapaninca uygulanir (ParrySystem.CloseParryWindow); katki pencere boyunca
        // (en uzun ~0.4 sn) yasamali. Bosa / yanlis yon Parry'de etkisi yoktur.
        if (gate.Ready(now))
            PerkHooks.Stats.AddTimed(PerkStat.DefenseRecoveryMult, PerkRegistry.P13Recovery, now + 0.4f, PerkId);
    }

    public override void OnParryResolved(ParryEventData data)
    {
        if (Ctx != null) gate.OnUsed(Ctx.Now);
    }

    public override void OnRoomStarted() { gate.Reset(); }
}

/// <summary>
/// P19 Iz Surucu: Parry ile yansitilan merminin kaynak dusmani belirginlesir (halka) ve ona dogrudan isabetler biraz daha
/// fazla hasar verir. Tek isaret; yenilenir, birikmez. Boss: kisa isaret, aralikli.
/// </summary>
public sealed class TrackerPerk : PerkBehaviour
{
    private EnemyBase marked;
    private float until;
    private readonly RepeatLimiter bossLimiter = new RepeatLimiter();

    public override void OnParryResolved(ParryEventData data)
    {
        if (!data.isRanged || Ctx == null) return;
        EnemyBase e = GuardUtil.OwnerOf(data.threatId);
        if (!GuardUtil.IsReal(e)) return;
        float now = Ctx.Now;
        bool boss = GuardMath.IsBossClass(ThreatBridge.QualityOf(e));
        if (boss && !bossLimiter.TryInterval(ThreatBridge.EntityId(e), PerkRegistry.P19BossInterval, now)) return;
        if (marked != null && marked != e) GuardMarker.Hide(marked, "tracker");
        marked = e;
        float seconds = boss ? PerkRegistry.P19BossMarkSeconds : PerkRegistry.P19MarkSeconds;
        until = now + seconds;
        GuardMarker.Show(e, "tracker", TempoUITheme.Cyan, seconds, 0.36f);
    }

    public override void ModifyHit(ref PerkHitInfo info)
    {
        if (marked == null || info.enemy != marked || Ctx == null || Ctx.Now > until) return;
        info.healthDamageMult *= PerkRegistry.P19Damage;
    }

    public override void OnRoomStarted() { marked = null; bossLimiter.Reset(); }
    protected override void OnDisable() { if (marked != null) GuardMarker.Hide(marked, "tracker"); marked = null; }
}

/// <summary>
/// P20 Cam Kirigi: yansitilan mermi duvara carptiginda kucuk alanda denge baskisi (ikincil; can hasari, Tempo, olgu yok).
/// Mermi basina bir, aralikli; boss'ta da yalniz denge.
/// </summary>
public sealed class GlassShardPerk : PerkBehaviour
{
    private float readyAt = float.NegativeInfinity;

    public override void OnReflectedProjectileBlocked(Vector2 point, long reflectRoot)
    {
        if (Ctx == null) return;
        float now = Ctx.Now;
        if (now < readyAt) return;
        readyAt = now + PerkRegistry.P20Interval;
        List<EnemyBase> list = new List<EnemyBase>(GuardUtil.Gather(point, PerkRegistry.P20Radius));
        for (int i = 0; i < list.Count; i++) GuardUtil.SecondaryBalance(list[i], PerkRegistry.P20Balance01, Ctx.Player);
        BladeClashSpark.SpawnEcho(point, PerkRegistry.P20Radius);
    }

    public override void OnRoomStarted() { readyAt = float.NegativeInfinity; }
}

/// <summary>
/// P21 Son Isik: yansitilmis mermiyle oldurme yakindaki ucan dusman mermilerini kisa sure yavaslatir. Ust uste binmez
/// (mermi basina tek yavaslatma), aralikli; yavaslayan merminin tehdit ani ileri alinir (zararsizlasmaz).
/// </summary>
public sealed class LastLightPerk : PerkBehaviour
{
    private float readyAt = float.NegativeInfinity;

    public override void OnFact(CombatFact fact)
    {
        if (fact.kind != CombatFactKind.ProjectileReflectHit || Ctx == null || Ctx.Player == null) return;
        EnemyBase e = fact.subject as EnemyBase;
        if (e == null || (!e.IsDying && e.CurrentHealth > 0f)) return;
        float now = fact.time;
        if (now < readyAt) return;
        readyAt = now + PerkRegistry.P21Interval;
        Vector2 p = Ctx.Player.transform.position;
        float r2 = PerkRegistry.P21Radius * PerkRegistry.P21Radius;
        Projectile[] all = Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            Projectile pr = all[i];
            if (pr == null || pr.IsDeflected) continue;
            if (((Vector2)pr.transform.position - p).sqrMagnitude > r2) continue;
            pr.TryApplyTimedSlow(PerkRegistry.P21Slow, PerkRegistry.P21Seconds);
        }
        GuardMarker.Flash(p, TempoUITheme.WithAlpha(TempoUITheme.Cyan, 0.7f), 0.5f, PerkRegistry.P21Radius);
    }

    public override void OnRoomStarted() { readyAt = float.NegativeInfinity; }
}

/// <summary>
/// P27 Kivilcim Izi: dengeli/ustun carpisma yakindaki kucuk dusmanlarin sonraki kararini kisa erteler (taahhutlu saldiri
/// kesilmez; ikincil, olgu yok). Elit/boss tereddut etmez, kucuk denge baskisi alir. Dusman basina bekleme.
/// </summary>
public sealed class SparkTrailPerk : PerkBehaviour
{
    private readonly RepeatLimiter perEnemy = new RepeatLimiter();

    public override void OnFact(CombatFact fact)
    {
        if (!fact.IsPrimary || fact.quality == ThreatQuality.None || Ctx == null || Ctx.Player == null) return;
        if (fact.kind != CombatFactKind.ClashWon && fact.kind != CombatFactKind.ClashOverwhelm && fact.kind != CombatFactKind.ClashEven) return;
        float now = fact.time;
        List<EnemyBase> list = new List<EnemyBase>(GuardUtil.Gather(Ctx.Player.transform.position, PerkRegistry.P27Radius));
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            int id = ThreatBridge.EntityId(e);
            if (GuardMath.IsHeavyTarget(ThreatBridge.QualityOf(e)))
            {
                if (perEnemy.TryInterval(id, PerkRegistry.P27HeavyPerEnemy, now))
                    GuardUtil.SecondaryBalance(e, PerkRegistry.P27HeavyBalance01, Ctx.Player);
            }
            else if (id != fact.enemyId && perEnemy.TryInterval(id, PerkRegistry.P27PerEnemy, now))
            {
                GuardUtil.Hesitate(e, PerkRegistry.P27Hesitate);
            }
        }
    }

    public override void OnRoomStarted() { perEnemy.Reset(); }
    protected override void OnDisable() { perEnemy.Reset(); }
}
