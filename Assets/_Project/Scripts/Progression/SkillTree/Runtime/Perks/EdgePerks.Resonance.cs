using System.Collections.Generic;
using UnityEngine;

// Cadence agaci: Rezonans uzmanlasmasi (C14-C18). Nabiz halkasina PulseRingController kancalariyla baglanir
// (PerkHooks.HeartStepped / HeartSkipRest); jeton etkileri ikincildir, halkayi yeniden adimlatmaz, olgu yayimlamaz.

/// <summary>
/// Rezonans ortak davranisi (ilk acik ornek surucu). Iki kalbin her biri icin ayri izleyiciler tutar.
///  C14 Sakli Vurus: Es/dinlenen adim sarj biriktirir (en cok 2); sonraki ates eden jeton sarj basina %18 guclu.
///  C15 Ters Nabiz: gercek tehdide karsi kusursuz savunma (kusursuz Parry, son anda kacinma, ezici carpisma) etkin
///      halkalarin yonunu cevirir; tehdit basina bir kez, 2.5 sn bekleme; sonraki ilk ates eden jeton %10 guclu.
///  C16 Armoni: HarmonyTable'daki uyumlu art arda iki jeton ikincide birlesik etki (guc, denge darbesi, iyilesme,
///      Tempo tutma, kisa koruma); zincir yok, bekleme.
///  C17 Senkop: Es notasi iceren bir kalibin Vurgusu gercek hedefe inince halka siradaki Es yuvasini atlar (tur basina bir).
///  C18 Kalbin Senfonisi: tam turda GERCEKTEN ATES EDEN jetonlarin ailesine gore rezonans (saldiri dalgasi, savunma
///      dengesi, iyilesme, karma Tempo/toparlanma). Tempo ikincil kapsamda; iyilesme oda butcesinden.
/// </summary>
public sealed class EdgeResonancePerk : PerkBehaviour
{
    private static readonly List<EdgeResonancePerk> live = new List<EdgeResonancePerk>();
    private static readonly PerkResourceMeter carryMeter = new PerkResourceMeter { perkId = "C14", name = "Saklı Vuruş", color = TempoUITheme.Cyan };
    private static readonly PerkResourceMeter lapMeter = new PerkResourceMeter { perkId = "C18", name = "Kalbin Senfonisi", color = TempoUITheme.VioletSoft };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { live.Clear(); }

    private readonly RestCarry[] carry =
    {
        new RestCarry { maxCharges = PerkRegistry.C14MaxCharges, perCharge = PerkRegistry.C14PerCharge },
        new RestCarry { maxCharges = PerkRegistry.C14MaxCharges, perCharge = PerkRegistry.C14PerCharge },
    };
    private readonly RingReversal reversal = new RingReversal { cooldown = PerkRegistry.C15Cooldown, revisitBonus = PerkRegistry.C15RevisitBonus };
    private readonly HarmonyTracker[] harmony =
    {
        new HarmonyTracker { window = PerkRegistry.C16Window, cooldown = PerkRegistry.C16Cooldown },
        new HarmonyTracker { window = PerkRegistry.C16Window, cooldown = PerkRegistry.C16Cooldown },
    };
    private readonly SyncopationPrime prime = new SyncopationPrime { primeSeconds = PerkRegistry.C17PrimeSeconds };
    private readonly LapComposer[] laps =
    {
        new LapComposer { minFired = PerkRegistry.C18MinFired, cooldown = PerkRegistry.C18Cooldown },
        new LapComposer { minFired = PerkRegistry.C18MinFired, cooldown = PerkRegistry.C18Cooldown },
    };
    private readonly HealBudget healBudget = new HealBudget { capacity01 = PerkRegistry.CadenceHealBudget01 };

    private bool Driver { get { return live.Count > 0 && live[0] == this; } }
    private static bool Has(string id) { return PerkHooks.IsActive(id); }

    protected override void OnEnable()
    {
        if (!live.Contains(this)) live.Add(this);
        if (!Driver) return;
        if (Has("C14") && !PerkHooks.ResourceMeters.Contains(carryMeter)) PerkHooks.ResourceMeters.Add(carryMeter);
        if (Has("C18") && !PerkHooks.ResourceMeters.Contains(lapMeter)) PerkHooks.ResourceMeters.Add(lapMeter);
    }

    protected override void OnDisable()
    {
        live.Remove(this);
        if (live.Count > 0) return;
        PerkHooks.ResourceMeters.Remove(carryMeter);
        PerkHooks.ResourceMeters.Remove(lapMeter);
    }

    private static int H(PulseHeart heart) { return heart == PulseHeart.Human ? 1 : 0; }

    // ───────────────────────── halka kancalari ─────────────────────────

    public override bool HeartSkipRest(PulseHeart heart, int lapIndex)
    {
        if (!Driver || !Has("C17") || Ctx == null) return false;
        // Kalp basina ayri tur sayaci: anahtar kalbi de tasir.
        return prime.TrySkip(true, lapIndex * 2 + H(heart), Ctx.Now);
    }

    public override float HeartStepped(PulseHeart heart, PulseStep step, EnemyBase target)
    {
        if (!Driver || Ctx == null) return 1f;
        float now = Ctx.Now;
        int h = H(heart);
        float m = 1f;

        if (!step.fired)
        {
            // Es ya da dinlenen yuva: sakli sarj (atlanan Es zaten adimlanmadi; sarj vermez).
            if (Has("C14")) carry[h].OnQuietStep();
        }
        else
        {
            if (Has("C14")) m *= carry[h].ConsumeForFired();
            if (Has("C15")) m *= reversal.ConsumeBonus();
            if (Has("C16")) m *= ApplyHarmony(harmony[h].OnFired((int)step.token, now), heart, target);
        }

        if (Has("C18"))
        {
            // Senkop turu atlanan Es ile kapattiysa once eski tur kapanir; bu adimin jetonu yeni turun ilk jetonudur
            // (eski tura sayilmaz; inceleme 4, madde 8).
            if (step.lapClosedBeforeStep) ApplySymphony(laps[h].OnLapCompleted(now));
            laps[h].OnStep(step.fired, (int)step.token);
            if (step.turnCompleted && !step.lapClosedBeforeStep) ApplySymphony(laps[h].OnLapCompleted(now));
        }
        return m;
    }

    private float ApplyHarmony(HarmonyDef d, PulseHeart heart, EnemyBase target)
    {
        if (d.kind == HarmonyKind.None || Ctx == null || Ctx.Player == null) return 1f;
        Vector2 at = target != null && !target.IsDying ? (Vector2)target.transform.position : (Vector2)Ctx.Player.transform.position;
        float mult = 1f;
        switch (d.kind)
        {
            case HarmonyKind.Power:
                mult = d.value;
                break;
            case HarmonyKind.BalancePulse:
                EdgeWave.Pulse(at, PerkRegistry.C16PulseRadius, 0f, d.value, null, Ctx.Player, TempoUITheme.VioletSoft);
                break;
            case HarmonyKind.Heal:
                BudgetHeal(d.value);
                break;
            case HarmonyKind.TempoHold:
                if (TempoManager.Instance != null) TempoManager.Instance.FreezeDecay(d.value);
                break;
            case HarmonyKind.Ward:
                // Azaltma istatistikle (EffectMath tavani PerkStatTable'da: en cok %75).
                PerkHooks.Stats.AddTimed(PerkStat.IncomingDamageMult, 1f - d.value, Ctx.Now + PerkRegistry.C16WardSeconds, PerkId + ".ward");
                break;
        }
        EdgeWave.Popup(Ctx.Player, d.name.ToUpperInvariant(), heart == PulseHeart.Human ? TempoUITheme.Cyan : TempoUITheme.Violet, 4.5f);
        return mult;
    }

    private void ApplySymphony(SymphonyKind k)
    {
        if (k == SymphonyKind.None || Ctx == null || Ctx.Player == null) return;
        Vector2 p = Ctx.Player.transform.position;
        float now = Ctx.Now;
        switch (k)
        {
            case SymphonyKind.AttackWave:
                EdgeWave.Pulse(p, PerkRegistry.C18WaveRadius, PerkRegistry.C18WaveDamage, PerkRegistry.C18WaveBalance, null, Ctx.Player, TempoUITheme.Crimson);
                EdgeWave.Popup(Ctx.Player, "SENFONİ · DALGA", TempoUITheme.Crimson, 5.5f);
                break;
            case SymphonyKind.DefenseBalance:
                PerkHooks.Stats.AddTimed(PerkStat.IncomingDamageMult, 1f - PerkRegistry.C18Ward, now + PerkRegistry.C18WardSeconds, PerkId + ".sym");
                EdgeWave.Pulse(p, PerkRegistry.C18WaveRadius, 0f, PerkRegistry.C18BalancePulse, null, Ctx.Player, TempoUITheme.Cyan);
                EdgeWave.Popup(Ctx.Player, "SENFONİ · DENGE", TempoUITheme.Cyan, 5.5f);
                break;
            case SymphonyKind.Healing:
                BudgetHeal(PerkRegistry.C18Heal);
                EdgeWave.Popup(Ctx.Player, "SENFONİ · ŞİFA", TempoUITheme.VioletSoft, 5.5f);
                break;
            case SymphonyKind.MixedFlow:
                PerkHooks.AddSecondaryTempo(PerkRegistry.C18Tempo, SkillFactProducers.StrongestLiveEnemy());
                ActionResolver a = CombatCore.Actions;
                a.ShortenRecovery(ActionKind.Attack, PerkRegistry.C18RecoveryCut, now);
                a.ShortenRecovery(ActionKind.Parry, PerkRegistry.C18RecoveryCut, now);
                a.ShortenRecovery(ActionKind.Dash, PerkRegistry.C18RecoveryCut, now);
                a.ShortenRecovery(ActionKind.BloodAccept, PerkRegistry.C18RecoveryCut, now);
                EdgeWave.Popup(Ctx.Player, "SENFONİ · AKIŞ", TempoUITheme.Violet, 5.5f);
                break;
        }
        EdgeFx.Cue(Ctx.Player, 16, 0.2f, 2);
    }

    private void BudgetHeal(float hp)
    {
        if (Ctx == null || Ctx.Combat == null || Ctx.Combat.MaxHealth <= 0f || hp <= 0f) return;
        float g = healBudget.Grant(hp / Ctx.Combat.MaxHealth);
        if (g > 0f) Ctx.Combat.Heal(g * Ctx.Combat.MaxHealth);
    }

    // ───────────────────────── olgular ─────────────────────────

    public override void OnFact(CombatFact fact)
    {
        if (!Driver || !EdgeFx.Real(fact) || Ctx == null) return;
        switch (fact.kind)
        {
            case CombatFactKind.PerfectParry:
            case CombatFactKind.LastMomentDodge:
            case CombatFactKind.ClashOverwhelm:
                if (!Has("C15") || !reversal.TryReverse(fact.threatId, fact.time)) return;
                PulseRingController ring = Ctx.Player != null ? Ctx.Player.GetComponent<PulseRingController>() : null;
                if (ring == null) return;
                bool any = ring.ReverseDirection(PulseHeart.Demon);
                any |= ring.ReverseDirection(PulseHeart.Human);
                if (any) EdgeWave.Popup(Ctx.Player, "TERS NABIZ", TempoUITheme.Cyan, 4.5f);
                break;
            case CombatFactKind.AccentLanded:
                if (!Has("C17")) return;
                ComboPatternTracker t = EdgeFx.Tracker(Ctx);
                if (t == null || t.LastAccentRoot != fact.rootId || t.LastAccentForgiven || t.LastAccentPattern == null) return;
                if (SyncopationPrime.QualifyingAccent(t.LastAccentPattern.notes)) prime.Prime(fact.time);
                break;
        }
    }

    public override void Tick(float now, float dt)
    {
        if (!Driver) return;
        int charges = Mathf.Max(carry[0].Charges, carry[1].Charges);
        carryMeter.fill01 = charges / (float)Mathf.Max(1, PerkRegistry.C14MaxCharges);
        carryMeter.name = "Saklı Vuruş " + charges;
        carryMeter.highlighted = charges >= PerkRegistry.C14MaxCharges;
        int fired = Mathf.Max(laps[0].Fired, laps[1].Fired);
        lapMeter.fill01 = Mathf.Clamp01(fired / (float)Mathf.Max(1, PerkRegistry.C18MinFired));
        lapMeter.highlighted = fired >= PerkRegistry.C18MinFired;
    }

    public override void OnRoomStarted()
    {
        if (!Driver) return;
        healBudget.Reset();
        reversal.Reset();
        prime.Reset();
        for (int i = 0; i < 2; i++) { carry[i].Reset(); harmony[i].Reset(); laps[i].Reset(); }
    }
}
