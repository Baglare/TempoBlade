using UnityEngine;

/// <summary>Davranis anahtari -> ornek. Sonraki fazlar buraya bir satir ve bir sinif ekler.</summary>
public static partial class PerkBehaviours
{
    public static PerkBehaviour Create(string key)
    {
        switch (key)
        {
            case PerkRegistry.BehaviourHeat: return new HeatPerk();
            case PerkRegistry.BehaviourClimb: return new ClimbPerk();
            case PerkRegistry.BehaviourRecovery: return new RecoveryPerk();
            case PerkRegistry.BehaviourSteelVoice: return new SteelVoicePerk();
            default:
            {
                PerkBehaviour b = null;
                CreateGuard(key, ref b);
                if (b == null) CreateEdge(key, ref b);
                return b;
            }
        }
    }

    /// <summary>Dash, Parry ve Insan agaclarinin F6 davranislari (Perks/GuardPerks.cs).</summary>
    static partial void CreateGuard(string key, ref PerkBehaviour result);
    /// <summary>Cadence, Overdrive ve Iblis agaclarinin F6 davranislari (Perks/EdgePerks.cs).</summary>
    static partial void CreateEdge(string key, ref PerkBehaviour result);
}

/// <summary>O01 Hararet: art arda isabet eden saldirilarin isabet Tempo'su artar (HeatChain).</summary>
public sealed class HeatPerk : PerkBehaviour
{
    private readonly HeatChain chain = new HeatChain { perStep = PerkRegistry.O01PerStep, maxSteps = PerkRegistry.O01MaxSteps };

    public override void OnFact(CombatFact fact)
    {
        if (!fact.IsPrimary) return;
        switch (fact.kind)
        {
            case CombatFactKind.AttackStarted:
                chain.BeginAttack(fact.rootId, fact.time);
                break;
            case CombatFactKind.HitLanded:
                // Anlamli dogrudan saldiri: gercek tehdit, gercek hasar.
                if (fact.quality != ThreatQuality.None && fact.magnitude > 0f) chain.Landed(fact.rootId, fact.time);
                break;
            case CombatFactKind.AttackWhiffed:
            case CombatFactKind.DamageTaken:
            case CombatFactKind.HeavyDamageTaken:
                chain.Break();
                break;
        }
    }

    public override float HitTempoBonus(long rootId) { return chain.ConsumeBonus(rootId); }

    public override void OnRoomStarted() { chain.Break(); }
}

/// <summary>O05 Yukselis: dusuk kademeden hizla yukselmek ek Tempo; ayni hedef kademe oda basina bir kez (TierClimb).</summary>
public sealed class ClimbPerk : PerkBehaviour
{
    private readonly TierClimb climb = new TierClimb { bonus = PerkRegistry.O05Tempo, window = PerkRegistry.O05Window };

    public override void Tick(float now, float dt) { climb.Observe(Ctx != null ? Ctx.Tier : 0, now); }

    public override void OnTierChanged(int fromTier, int toTier, bool primary)
    {
        if (Ctx == null) return;
        if (!primary || toTier <= fromTier) { climb.Observe(toTier, Ctx.Now); return; }
        float bonus = climb.OnTierUp(fromTier, toTier, Ctx.Now);
        if (bonus > 0f) Ctx.AddOffenseTempo(bonus);
    }

    public override void OnRoomStarted() { climb.ResetEncounter(); }
}

/// <summary>C05 Toparlanma: kesilmis zincirden sonraki ilk gercek isabet kucuk Tempo (PatternRecovery).</summary>
public sealed class RecoveryPerk : PerkBehaviour
{
    private readonly PatternRecovery rule = new PatternRecovery { bonus = PerkRegistry.C05Tempo };

    public override void OnFact(CombatFact fact)
    {
        if (!fact.IsPrimary || Ctx == null) return;
        switch (fact.kind)
        {
            case CombatFactKind.HitLanded:
                if (fact.quality == ThreatQuality.None || fact.magnitude <= 0f) return;
                if (Ctx.Combat == null || fact.rootId != Ctx.Combat.CurrentAttackRoot) return; // yalniz oyuncunun saldirisi
                rule.OnRealHit(fact.rootId, out float reward);
                if (reward > 0f) Ctx.AddOffenseTempo(reward);
                break;
            case CombatFactKind.ChainLost:
            case CombatFactKind.ComboDropped:
            case CombatFactKind.PatternBroken:
            case CombatFactKind.DamageTaken:
            case CombatFactKind.HeavyDamageTaken:
                rule.OnBreak(fact.rootId);
                break;
        }
    }

    public override void OnRoomStarted() { rule.Reset(); }
}

/// <summary>
/// P05 Celigin Sesi: Clash'in denge hasari dogrudan istatistikle artar (BladeClash okur); basarili yakin dovus Parry'si
/// saldirani isaretler ve ona ilk dogrudan isabetin denge hasari ayni oranla artar (isaret basina bir kez).
/// </summary>
public sealed class SteelVoicePerk : PerkBehaviour
{
    private EnemyBase marked;
    private float markedUntil;

    public override void OnParryResolved(ParryEventData data)
    {
        if (data.isRanged || data.source == null || Ctx == null) return;
        EnemyBase e = data.source.GetComponentInParent<EnemyBase>();
        if (e == null || e.IsDying) return;
        marked = e;
        markedUntil = Ctx.Now + PerkRegistry.P05MarkSeconds;
    }

    public override void ModifyHit(ref PerkHitInfo info)
    {
        if (marked == null || info.enemy != marked || Ctx == null || Ctx.Now > markedUntil) return;
        info.stabilityMult *= 1f + PerkStats.Get(PerkStat.DefenseBalanceDamageAdd);
        marked = null;
    }

    public override void OnRoomStarted() { marked = null; }
    protected override void OnDisable() { marked = null; }
}
