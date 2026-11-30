using System;
using System.Collections.Generic;

// Ozel mantikli perk'lerin ve yeni olgu ureticilerinin saf kurallari. Unity tarafi (PerkBehaviours, SkillFactProducers)
// bunlari olaylarla besler; burada zaman disaridan verilir, test konsolunda dogrudan calisir.

/// <summary>
/// O01 Hararet: art arda isabet eden saldirilar zinciri. Zincirin n. saldirisi (n >= 2) ilk gercek isabetinde
/// perStep * min(n - 1, maxSteps) ek Tempo verir; saldiri basina bir kez. Iska, hasar alma ya da uzun ara zinciri bozar.
/// </summary>
public sealed class HeatChain
{
    public float perStep = 0.6f;
    public int maxSteps = 4;
    public float maxGap = 2.5f;

    private int chain;
    private long currentRoot;
    private bool currentLanded;
    private bool currentPaid;
    private float lastLandTime = float.NegativeInfinity;

    public int Chain { get { return chain; } }

    public void BeginAttack(long rootId, float now)
    {
        if (now - lastLandTime > maxGap) chain = 0;
        currentRoot = rootId;
        currentLanded = false;
        currentPaid = false;
    }

    /// <summary>Saldirinin gercek isabeti (birincil HitLanded). Saldiri basina zinciri bir kez ilerletir.</summary>
    public void Landed(long rootId, float now)
    {
        if (rootId == 0 || rootId != currentRoot || currentLanded) return;
        currentLanded = true;
        chain++;
        lastLandTime = now;
    }

    /// <summary>Bu saldirinin ek Tempo'su; yalniz isabet ettiyse ve bir kez.</summary>
    public float ConsumeBonus(long rootId)
    {
        if (rootId == 0 || rootId != currentRoot || !currentLanded || currentPaid) return 0f;
        currentPaid = true;
        int steps = Math.Min(Math.Max(0, chain - 1), maxSteps);
        return perStep * steps;
    }

    public void Break()
    {
        chain = 0;
        lastLandTime = float.NegativeInfinity;
    }
}

/// <summary>
/// O05 Yukselis: dusuk kademeden (T0) window sn icinde T2 ya da T3'e cikmak ek Tempo verir. Ayni hedef kademe
/// karsilasma (oda) basina bir kez odullenir: esigi asagi yukari gecerek farm yok. Yalniz birincil kademe artislari.
/// </summary>
public sealed class TierClimb
{
    public float window = 6f;
    public float bonus = 5f;
    public int lowMaxTier = 0;
    public int minTargetTier = 2;

    private float lowSince = float.NegativeInfinity;
    private readonly bool[] rewarded = new bool[8];

    /// <summary>Her karede ya da kademe degisiminde: dusuk kademede gecen son an.</summary>
    public void Observe(int tier, float now)
    {
        if (tier <= lowMaxTier) lowSince = now;
    }

    /// <summary>Birincil kademe artisi. Donen deger verilecek ek Tempo (0 = yok).</summary>
    public float OnTierUp(int fromTier, int toTier, float now)
    {
        if (fromTier <= lowMaxTier) lowSince = now;
        if (toTier < minTargetTier || toTier >= rewarded.Length) return 0f;
        if (now - lowSince > window) return 0f;
        if (rewarded[toTier]) return 0f;
        rewarded[toTier] = true;
        return bonus;
    }

    public void ResetEncounter()
    {
        for (int i = 0; i < rewarded.Length; i++) rewarded[i] = false;
        lowSince = float.NegativeInfinity;
    }
}

/// <summary>
/// C05 Toparlanma: gercek isabet iceren bir zincir kesilince (kombo kaybi, hasar alma) silahlanir; sonraki ilk GERCEK
/// isabet (baska kok olay) bir kez kucuk Tempo verir. Iska, bos savurus ve gercek tehdit olmayan hedef odul vermez;
/// isabetsiz zincirin kesilmesi silahlanmaz (bosluga sahte kombo Tempo uretmez).
/// </summary>
public sealed class PatternRecovery
{
    public float bonus = 4f;

    private bool chainHadRealHit;
    private bool armed;
    private long breakRoot;

    public bool Armed { get { return armed; } }

    public void OnRealHit(long rootId, out float reward)
    {
        reward = 0f;
        if (armed && rootId != 0 && rootId != breakRoot)
        {
            armed = false;
            reward = bonus;
        }
        chainHadRealHit = true;
    }

    public void OnBreak(long rootId)
    {
        if (!chainHadRealHit) return;
        chainHadRealHit = false;
        armed = true;
        breakRoot = rootId;
    }

    public void Reset()
    {
        chainHadRealHit = false;
        armed = false;
        breakRoot = 0;
    }
}

/// <summary>PeakHeld olgusu: T3 aktif savasta kesintisiz interval sn korunursa bir olgu, sonra sayac yeniden baslar.</summary>
public sealed class PeakHoldTracker
{
    public float interval = 8f;
    private float since = float.NaN;

    public bool Update(bool atPeak, bool activeCombat, float now)
    {
        if (!atPeak || !activeCombat) { since = float.NaN; return false; }
        if (float.IsNaN(since)) { since = now; return false; }
        if (now - since < interval) return false;
        since = now;
        return true;
    }

    public void Reset() { since = float.NaN; }
}

/// <summary>Basarili eylem ailesi (VariedActionChain icin).</summary>
public enum ActionFamily
{
    None = 0,
    Attack = 1,
    Parry = 2,
    Dodge = 3,
    Clash = 4,
    BloodAccept = 5,
    ShadowLunge = 6,
}

/// <summary>
/// VariedActionChain olgusu: arka arkaya (iki basari arasi en cok maxGap sn, arada hata yok) en az required farkli
/// basarili eylem ailesi. Ayni ailenin tekrari zinciri bozmaz ama saymaz. Olgu verildikten sonra zincir sifirlanir;
/// iki olgu arasi en az cooldown sn.
/// </summary>
public sealed class VariedChainTracker
{
    public int required = 3;
    public float maxGap = 3f;
    public float cooldown = 4f;

    private readonly HashSet<ActionFamily> seen = new HashSet<ActionFamily>();
    private float lastTime = float.NegativeInfinity;
    private float lastAward = float.NegativeInfinity;

    public int Distinct { get { return seen.Count; } }

    public static ActionFamily FamilyOf(CombatFactKind k)
    {
        switch (k)
        {
            case CombatFactKind.HitLanded: return ActionFamily.Attack;
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry: return ActionFamily.Parry;
            case CombatFactKind.Dodge:
            case CombatFactKind.LastMomentDodge: return ActionFamily.Dodge;
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm:
            case CombatFactKind.ClashEven: return ActionFamily.Clash;
            case CombatFactKind.BloodAccept: return ActionFamily.BloodAccept;
            case CombatFactKind.ShadowLungeHit: return ActionFamily.ShadowLunge;
            default: return ActionFamily.None;
        }
    }

    public static bool Breaks(CombatFactKind k)
    {
        switch (k)
        {
            case CombatFactKind.DamageTaken:
            case CombatFactKind.HeavyDamageTaken:
            case CombatFactKind.ParryFailed:
            case CombatFactKind.DodgeFailed:
            case CombatFactKind.ClashLost:
            case CombatFactKind.BloodAcceptFailed:
            case CombatFactKind.AttackWhiffed:
                return true;
            default:
                // V3 savunma hatalari (bosa/yanlis yon Parry, ezici Clash yenilgisi, kirilan gard) ve rakibin karsiladigi
                // saldiri zinciri bozar; Gard (Guarded) ne ilerletir ne bozar.
                return CombatFact.IsDefenseFailure(k) || CombatFact.IsAttackPunished(k);
        }
    }

    /// <summary>Basari ekler; zincir tamamlandiysa true (olgu yayimlanir).</summary>
    public bool Push(ActionFamily f, float now)
    {
        if (f == ActionFamily.None) return false;
        if (now - lastTime > maxGap) seen.Clear();
        lastTime = now;
        seen.Add(f);
        if (seen.Count < required) return false;
        seen.Clear();
        if (now - lastAward < cooldown) return false;
        lastAward = now;
        return true;
    }

    public void Break() { seen.Clear(); }

    public void Reset()
    {
        seen.Clear();
        lastTime = float.NegativeInfinity;
        lastAward = float.NegativeInfinity;
    }
}

/// <summary>
/// OpeningUsed olgusu (Parry/Clash gard acikligi): basarili Parry ya da kazanilan carpisma o dusmanda window sn'lik
/// aciklik birakir; o dusmana BASKA bir kok olaydan (yeni saldiri) gelen ilk isabet aciklik kullanimidir. Aciklik basina bir kez.
/// </summary>
public sealed class OpeningTracker
{
    public float window = 1.5f;

    private struct Opening { public float until; public long root; }
    private readonly Dictionary<int, Opening> open = new Dictionary<int, Opening>();

    public static bool Opens(CombatFactKind k)
    {
        return k == CombatFactKind.Parry || k == CombatFactKind.PerfectParry
            || k == CombatFactKind.ClashWon || k == CombatFactKind.ClashOverwhelm;
    }

    public void Open(int enemyId, long rootId, float now)
    {
        if (enemyId == 0) return;
        if (open.Count > 64) open.Clear();
        open[enemyId] = new Opening { until = now + window, root = rootId };
    }

    public bool TryUse(int enemyId, long hitRoot, float now)
    {
        Opening o;
        if (enemyId == 0 || !open.TryGetValue(enemyId, out o)) return false;
        if (now > o.until) { open.Remove(enemyId); return false; }
        if (hitRoot == o.root) return false;
        open.Remove(enemyId);
        return true;
    }

    public void Reset() { open.Clear(); }
}

/// <summary>Kucuk saf kurallar.</summary>
public static class PerkMath
{
    /// <summary>Zorlu Olcu kalibi: en az 4 nota ya da icinde Es var.</summary>
    public static bool IsHardPattern(int noteCount, bool hasRest)
    {
        return noteCount >= 4 || hasRest;
    }

    /// <summary>I04 Kizil Damar: zincir kesilince korunan tur sayisi (asagi yuvarlanir; oran en cok 0.5).</summary>
    public static int CarryLoops(int loops, float fraction)
    {
        if (loops <= 0 || fraction <= 0f) return 0;
        float f = fraction > 0.5f ? 0.5f : fraction;
        return (int)Math.Floor(loops * f);
    }

    /// <summary>Respec bedeli (altin): iade edilen puan x puan basi bedel.</summary>
    public static int RespecCost(int pointsRefunded, int goldPerPoint)
    {
        if (pointsRefunded <= 0 || goldPerPoint <= 0) return 0;
        return pointsRefunded * goldPerPoint;
    }

    /// <summary>Kalp jetonu gucu: deger x carpan; tavanli degerler (azaltma orani) cap ile kisitlanir.</summary>
    public static float HeartScaled(float value, float powerMult, float cap = float.MaxValue)
    {
        float v = value * (powerMult < 0f ? 0f : powerMult);
        return v > cap ? cap : v;
    }

    /// <summary>Carpan bicimindeki jeton (ornegin pencere x1.5): yalniz bonus kismi olceklenir.</summary>
    public static float HeartScaledMultiplier(float multiplier, float powerMult)
    {
        if (multiplier <= 1f) return multiplier;
        return 1f + (multiplier - 1f) * (powerMult < 0f ? 0f : powerMult);
    }

    /// <summary>Dash yonunu hareket girdisine en cok maxDegrees kadar cevirir (H02 Sarsilmaz Adim). Vektorler birim kabul edilir.</summary>
    public static void SteerTowards(ref float dirX, ref float dirY, float targetX, float targetY, float maxDegrees)
    {
        if (maxDegrees <= 0f) return;
        double cur = Math.Atan2(dirY, dirX);
        double tgt = Math.Atan2(targetY, targetX);
        double delta = tgt - cur;
        while (delta > Math.PI) delta -= 2 * Math.PI;
        while (delta < -Math.PI) delta += 2 * Math.PI;
        double max = maxDegrees * Math.PI / 180.0;
        if (delta > max) delta = max;
        if (delta < -max) delta = -max;
        double a = cur + delta;
        dirX = (float)Math.Cos(a);
        dirY = (float)Math.Sin(a);
    }
}

/// <summary>
/// Run degisimi bekcisi (perk davranislarinin run basi sifirlamasi): run durumu nesnesi (EdgeRunState) ya da onun Epoch
/// sayaci degisince yeni run sayilir. Ilk gozlem de yeni run'dir (ornekler o anda zaten tazedir).
/// </summary>
public sealed class RunEpochWatcher
{
    private object state;
    private int epoch;
    private bool seen;

    /// <summary>Yeni run mi (degistiyse kaydeder ve true doner).</summary>
    public bool Changed(object runState, int runEpoch)
    {
        if (seen && ReferenceEquals(state, runState) && epoch == runEpoch) return false;
        seen = true;
        state = runState;
        epoch = runEpoch;
        return true;
    }

    public void Reset() { seen = false; state = null; epoch = 0; }
}
