using System.Collections.Generic;
using UnityEngine;

// Overdrive agaci: Taskin uzmanlasmasi (O06-O10) ve gecici T4 durumu.

/// <summary>
/// Taskin ortak davranisi (ilk acik ornek surucu).
///  O06 Kirilan Sinir: mesru fazla Tempo (PerkHooks.TempoOverflow; ikincil kapsam elenir) ayri bir taskin sayacina dolar
///      (Hazne rezervi degil). TempoManager.Overflow01 ile Tempo sayacinin ucunun otesinde cizilir.
///  O07 Asiri Isinma: taskin arttikca dogrudan hasar VE alinan hasar artar (istatistik; alinan hasar carpani tavanli).
///  O08 Catlayan Beden: yuksek taskinda alinan iyilesme/yenilenme yarilanir, dogrudan isabetin denge hasari artar.
///  O09 Kontrollu Tahliye: Tempo Yetenegi tusuna dokunus (en az 15 taskin): taskin sifirlanir, kisa koruma ve cevreye
///      ikincil denge darbesi (gard/denge kiramaz, olgu/Tempo yok).
///  O10 Dorduncu Esik: tam taskin + T3'te tusu basili tutmak T4'u acar: 7 sn guclu, hizla yanan durum; gercek bir isabet
///      T4'u bitirir ve Tempo'yu 55'e indirir (olgusuz harcama, XP cezasi yok; darbenin kendi cezasi ayrica); sonra 25 sn kilit.
///      T4'ta hazirlik en cok %8 kisalir (alt sinir korunur), toparlanma %20 (minRecovery01 korunur); etkin evre degismez.
/// T4 TempoManager'da yeni bir kademe esigi degildir: SetOverflowState ile etkin kademe 4 olarak okunur.
/// </summary>
public sealed class EdgeOverflowPerk : PerkBehaviour
{
    private static readonly List<EdgeOverflowPerk> live = new List<EdgeOverflowPerk>();
    private static readonly OverflowMeter meter = new OverflowMeter();
    private static readonly PerkResourceMeter ui = new PerkResourceMeter { perkId = "O06", name = "Taşkın", color = new Color(1f, 0.45f, 0.2f) };

    // T4 durumu/kilidi ve tahliye beklemesi run'a aittir (RunManager.runEdge; inceleme 4, madde 9): oda gecisiyle kilit
    // atlanamaz, ama yeni run eski run'in kilidini devralmaz (run sonu ve ResetRunData temizler).
    private static FourthThreshold T4
    {
        get
        {
            FourthThreshold t = EdgeRun.State.t4;
            t.duration = PerkRegistry.O10Seconds;
            t.lockout = PerkRegistry.O10Lockout;
            t.tempoAfterMistake = PerkRegistry.O10TempoAfterMistake;
            return t;
        }
    }

    private static OverflowVent Vent
    {
        get
        {
            OverflowVent v = EdgeRun.State.vent;
            v.minOverflow = PerkRegistry.O09Min;
            v.cooldown = PerkRegistry.O09Cooldown;
            return v;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        live.Clear();
        meter.Clear();
    }

    private bool Driver { get { return live.Count > 0 && live[0] == this; } }
    private static bool Has(string id) { return PerkHooks.IsActive(id); }
    private static EdgeOverflowPerk DriverInstance { get { return live.Count > 0 ? live[0] : null; } }

    public static float Overflow01 { get { return meter.Fill01; } }
    public static bool Tier4Active { get { return T4.Active; } }
    public static bool Tier4Locked { get { return T4.Locked(CombatCore.Now); } }

    protected override void OnEnable()
    {
        if (!live.Contains(this)) live.Add(this);
        Configure();
        if (Driver && !PerkHooks.ResourceMeters.Contains(ui)) PerkHooks.ResourceMeters.Add(ui);
    }

    protected override void OnDisable()
    {
        live.Remove(this);
        if (live.Count > 0) return;
        // Respec, form degisimi, olum, sahne (oyuncu her odada yeniden baglanir): suren T4 biter ve kilit islemeye devam
        // eder (oda gecisiyle kilit atlanamaz); taskin silinir, istatistikler duser.
        if (T4.Active) T4.End(CombatCore.Now, false);
        meter.Clear();
        ClearStats();
        PerkHooks.ResourceMeters.Remove(ui);
        if (TempoManager.Instance != null) TempoManager.Instance.SetOverflowState(0f, false);
    }

    private static void Configure()
    {
        meter.capacity = PerkRegistry.O06Capacity;
        meter.perGainCap = PerkRegistry.O06PerGain;
        meter.decayDelay = PerkRegistry.O06DecayDelay;
        meter.decayPerSecond = PerkRegistry.O06Decay;
        meter.belowPeakDecayPerSecond = PerkRegistry.O06BelowPeakDecay;
        // T4 ve tahliye sayilari run durumuna her erisimde yazilir (T4 / Vent ozellikleri).
    }

    private static bool AtPeak { get { return TempoManager.Instance != null && TempoManager.Instance.CurrentTier == TempoManager.TempoTier.T3; } }

    public override void OnTempoOverflow(float overflow)
    {
        // T4 surerken depolama kapali: T4 kendini uzatamaz (oldurme, savunma, Ilkel Iblis dahil).
        if (!Driver || !Has("O06") || T4.Active || Ctx == null) return;
        meter.Store(overflow, Ctx.Now);
    }

    public override void OnFact(CombatFact fact)
    {
        if (!Driver || !fact.IsPrimary || Ctx == null) return;
        if (fact.kind != CombatFactKind.DamageTaken && fact.kind != CombatFactKind.HeavyDamageTaken) return;
        if (fact.quality == ThreatQuality.None || !T4.OnRealHit(fact.time)) return; // yalniz gercek dusman isabeti
        TempoManager tm = TempoManager.Instance;
        if (tm != null)
        {
            // Hata bedeli: harcama nedeniyle (olgu/XP cezasi yok); darbenin kendi Tempo cezasi TempoManager'da ayrica.
            float target = T4.TempoAfterMistake(tm.tempo);
            if (target < tm.tempo) tm.SetTempoImmediate(target, true, TempoChangeCause.Spend);
        }
        meter.Clear();
        EdgeWave.Popup(Ctx.Player, "T4 KIRILDI", TempoUITheme.Crimson, 6f);
    }

    public override void Tick(float now, float dt)
    {
        if (!Driver) return;
        bool peak = AtPeak;
        if (T4.Active)
        {
            meter.Drain(T4.BurnPerSecond(meter.capacity) * dt);
            if (T4.Tick(now, meter.Value, peak) && Ctx != null) EdgeWave.Popup(Ctx.Player, "T4 SÖNDÜ", TempoUITheme.TextDim, 4.5f);
        }
        meter.Tick(dt, now, peak, T4.Active);
        ApplyStats();

        if (TempoManager.Instance != null) TempoManager.Instance.SetOverflowState(Has("O06") ? meter.Fill01 : 0f, T4.Active);
        ui.fill01 = meter.Fill01;
        ui.highlighted = T4.Active || meter.IsFull;
        ui.name = T4.Active ? "Taşkın · DÖRDÜNCÜ EŞİK" : (T4.Locked(now) && Has("O10") ? "Taşkın (T4 kilitli)" : "Taşkın");
    }

    // Dinamik istatistikler: her kare kisa sureli katki (kaynak basina tek kopya).
    private void ApplyStats()
    {
        float v = meter.Value;
        EdgeStats.Set(PerkStat.DirectDamageMult, Has("O07") ? OverflowCurve.PowerMult(v) : 1f, "O07.power");
        EdgeStats.Set(PerkStat.IncomingDamageMult, Has("O07") ? OverflowCurve.FragilityMult(v) : 1f, "O07.fragile");
        EdgeStats.Set(PerkStat.HealReceivedMult, Has("O08") ? OverflowCurve.HealMult(v) : 1f, "O08.heal");
        EdgeStats.Set(PerkStat.BalanceDamageMult, Has("O08") ? OverflowCurve.BalanceMult(v) : 1f, "O08.balance");

        bool on = T4.Active;
        EdgeStats.Set(PerkStat.DirectDamageMult, on ? FourthThreshold.DamageMult : 1f, "O10.damage");
        EdgeStats.Set(PerkStat.BalanceDamageMult, on ? FourthThreshold.BalanceMult : 1f, "O10.balance");
        EdgeStats.Set(PerkStat.IncomingDamageMult, on ? FourthThreshold.IncomingMult : 1f, "O10.fragile");
        EdgeStats.Set(PerkStat.AttackRecoveryMult, on ? FourthThreshold.RecoveryMult : 1f, "O10.recovery");
        EdgeStats.Set(PerkStat.AttackWindupMult, on ? FourthThreshold.WindupMult : 1f, "O10.windup");
        EdgeStats.Set(PerkStat.MoveSpeedMult, on ? FourthThreshold.MoveMult : 1f, "O10.move");
    }

    private static void ClearStats()
    {
        string[] src = { "O07.power", "O10.damage" };
        for (int i = 0; i < src.Length; i++) EdgeStats.Clear(PerkStat.DirectDamageMult, src[i]);
        EdgeStats.Clear(PerkStat.IncomingDamageMult, "O07.fragile");
        EdgeStats.Clear(PerkStat.IncomingDamageMult, "O10.fragile");
        EdgeStats.Clear(PerkStat.HealReceivedMult, "O08.heal");
        EdgeStats.Clear(PerkStat.BalanceDamageMult, "O08.balance");
        EdgeStats.Clear(PerkStat.BalanceDamageMult, "O10.balance");
        EdgeStats.Clear(PerkStat.AttackRecoveryMult, "O10.recovery");
        EdgeStats.Clear(PerkStat.AttackWindupMult, "O10.windup");
        EdgeStats.Clear(PerkStat.MoveSpeedMult, "O10.move");
    }

    public override void OnRoomStarted()
    {
        if (!Driver) return;
        // Taskin odaya aittir; suren T4 oda gecisiyle biter (kilit islemeye devam eder).
        if (T4.Active) T4.End(CombatCore.Now, false);
        meter.Clear();
    }

    // ───────────────────────── elle yetenekler (Tempo Yetenegi tusu) ─────────────────────────

    /// <summary>O09 Kontrollu Tahliye. Basariliysa true.</summary>
    public static bool TryVent()
    {
        EdgeOverflowPerk d = DriverInstance;
        if (d == null || !Has("O09") || d.Ctx == null || d.Ctx.Player == null || T4.Active) return false;
        float now = CombatCore.Now;
        float drained = Vent.TryVent(meter, now);
        if (drained <= 0f) return false;
        // Kisa koruma: istatistikle (EffectMath tavani PerkStatTable'da).
        PerkHooks.Stats.AddTimed(PerkStat.IncomingDamageMult, 1f - PerkRegistry.O09Ward, now + PerkRegistry.O09WardSeconds, "O09.ward");
        Vector2 p = d.Ctx.Player.transform.position;
        EdgeWave.Pulse(p, PerkRegistry.O09Radius, 0f, PerkRegistry.O09Balance, null, d.Ctx.Player, new Color(1f, 0.55f, 0.25f));
        EdgeWave.Popup(d.Ctx.Player, "TAHLİYE", new Color(1f, 0.6f, 0.3f), 5f);
        EdgeFx.Cue(d.Ctx.Player, -5, 0.2f, 2);
        return true;
    }

    /// <summary>O10 Dorduncu Esik'e giris (tam taskin + T3 + kilit bitmis). Basariliysa true.</summary>
    public static bool TryEnterTier4()
    {
        EdgeOverflowPerk d = DriverInstance;
        if (d == null || !Has("O10") || d.Ctx == null) return false;
        if (!T4.TryEnter(meter.IsFull, AtPeak, CombatCore.Now)) return false;
        EdgeWave.Popup(d.Ctx.Player, "DÖRDÜNCÜ EŞİK", new Color(1f, 0.55f, 0.3f), 7f);
        EdgeFx.Cue(d.Ctx.Player, -12, 0.32f, 3); // mevcut muzik yapisinin ustunde kisa vurgu (yeni parca yok)
        return true;
    }

    /// <summary>Tus ipucu icin: tahliye icin yeterli taskin var mi.</summary>
    public static bool CanVentNow { get { return Has("O09") && !T4.Active && Vent.CanVent(meter.Value, CombatCore.Now); } }
    public static bool CanEnterTier4Now { get { return Has("O10") && T4.CanEnter(meter.IsFull, AtPeak, CombatCore.Now); } }
}
