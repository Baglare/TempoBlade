using System.Collections.Generic;
using UnityEngine;

// Overdrive agaci: Taskin / Hazne / Tahakkum Yan perk'leri ve Hazne uzmanlasmasi (O14-O18).

/// <summary>O11 Kizil Uyari: yuksek Tempo'da (T2+) agir saldirinin uyarisi baslarken saldiran kizil parlar ve kisa ipucu calar.</summary>
public sealed class EdgeCrimsonWarningPerk : PerkBehaviour
{
    public override void OnEnemyThreatIssued(EnemyBase enemy, int threatId, bool heavy)
    {
        if (!heavy || Ctx == null || Ctx.Tier < 2) return;
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        float lead = r != null ? r.hitAt - Ctx.Now : 0.5f;
        EdgeFx.Mark(enemy, TempoUITheme.Crimson, Mathf.Min(PerkRegistry.O11MaxMarkSeconds, Mathf.Max(0.2f, lead)));
        EdgeFx.Cue(Ctx.Player, -3, 0.18f, 3);
    }
}

/// <summary>O12 Son Koz: T2+ kademeden dusunce kisa sure ilk HAFIF darbenin Tempo cezasi azalir (dusus basina bir kez).</summary>
public sealed class EdgeLastEmberPerk : PerkBehaviour
{
    private readonly TierDropShield shield = new TierDropShield
    {
        window = PerkRegistry.O12Window, lossMult = PerkRegistry.O12LossMult, cooldown = PerkRegistry.O12Cooldown
    };
    private bool lastHeavy;
    private float lastHurt = float.NegativeInfinity;

    public override void OnTierChanged(int fromTier, int toTier, bool primary)
    {
        if (Ctx != null) shield.OnTierChanged(fromTier, toTier, Ctx.Now);
    }

    public override void OnFact(CombatFact fact)
    {
        if (!fact.IsPrimary) return;
        if (fact.kind == CombatFactKind.DamageTaken || fact.kind == CombatFactKind.HeavyDamageTaken)
        {
            lastHeavy = fact.kind == CombatFactKind.HeavyDamageTaken;
            lastHurt = fact.time;
        }
    }

    public override void ModifyTempoLoss(ref float amount, TempoChangeCause cause)
    {
        if (cause != TempoChangeCause.Damage || Ctx == null) return;
        // Hasar cezasi, darbenin olgusundan hemen sonra gelir; olgu yoksa agir sayilir (koruma uygulanmaz).
        bool heavy = Ctx.Now - lastHurt > 0.1f || lastHeavy;
        amount = shield.Apply(amount, heavy, Ctx.Now);
    }

    public override void OnRoomStarted() { shield.Reset(); }
}

/// <summary>O13 Sinir Refleksi: Tempo tavanina erismek suren eylemin kalan toparlanmasini kisaltir (alt sinir; bekleme ve yeniden kurulma).</summary>
public sealed class EdgeLimitReflexPerk : PerkBehaviour
{
    private readonly ThresholdReflex reflex = new ThresholdReflex { rearmBelow = PerkRegistry.O13Rearm, cooldown = PerkRegistry.O13Cooldown };

    public override void Tick(float now, float dt)
    {
        TempoManager tm = TempoManager.Instance;
        if (tm == null || Ctx == null || Ctx.Player == null) return;
        reflex.threshold = tm.maxTempo;
        if (!reflex.Observe(tm.tempo, now)) return;
        ActionResolver a = CombatCore.Actions;
        a.ShortenRecovery(ActionKind.Attack, PerkRegistry.O13RecoveryCut, now);
        a.ShortenRecovery(ActionKind.Parry, PerkRegistry.O13RecoveryCut, now);
        a.ShortenRecovery(ActionKind.BloodAccept, PerkRegistry.O13RecoveryCut, now);
        a.ShortenRecovery(ActionKind.Dash, PerkRegistry.O13RecoveryCut, now);
    }

    public override void OnRoomStarted() { reflex.Reset(); }
}

/// <summary>
/// O19 Savas Oncesi: sakin bir alandan (Hub ya da dalgasiz oda) sonraki ilk savas odasinda Tempo kucuk bir tabana
/// cekilir (dusurulmez). Gecis basina bir kez; kademe olgusu uretmez (geri verme nedeni, ikincil kapsam).
/// </summary>
public sealed class EdgeBeforeBattlePerk : PerkBehaviour
{
    // Onceki alan sakin miydi: run durumunda (RunManager.runEdge; run Hub'dan baslar, yeni run eski run'in son odasini
    // devralmaz; inceleme 4, madde 9).
    private static bool PreviousWasCalm { get { return EdgeRun.State.previousWasCalm; } set { EdgeRun.State.previousWasCalm = value; } }
    private bool currentIsCalm = true;
    private bool classified;
    private bool pending;
    private float roomStart;

    public override void OnRoomStarted()
    {
        if (classified) PreviousWasCalm = currentIsCalm;
        classified = false;
        currentIsCalm = true;
        pending = false;
        roomStart = CombatCore.Now;
    }

    public override void Tick(float now, float dt)
    {
        if (classified || now - roomStart < 0.5f) return;
        RoomManager rm = RoomManager.Instance;
        RoomSO room = rm != null ? rm.currentRoomData : null;
        currentIsCalm = room == null || room.waves == null || room.waves.Count == 0;
        classified = true;
        pending = PreviousWasCalm && !currentIsCalm;
        if (!pending) return;
        pending = false;
        TempoManager tm = TempoManager.Instance;
        if (tm == null || tm.tempo >= PerkRegistry.O19TempoFloor) return;
        PerkHooks.SecondaryScope++;
        try { tm.SetTempoImmediate(PerkRegistry.O19TempoFloor, true, TempoChangeCause.Restore); }
        finally { PerkHooks.SecondaryScope--; }
    }
}

/// <summary>O20 Kayip Kivilcim: ilk mesru fazla Tempo kilici yukler; sonraki dogrudan isabet ek denge hasari (sinirli, bekleme).</summary>
public sealed class EdgeLostSparkPerk : PerkBehaviour
{
    private bool charged;
    private float chargedUntil;
    private float readyAt;

    public override void OnTempoOverflow(float overflow)
    {
        if (Ctx == null || charged || Ctx.Now < readyAt) return;
        charged = true;
        chargedUntil = Ctx.Now + PerkRegistry.O20Seconds;
    }

    public override void ModifyHit(ref PerkHitInfo info)
    {
        if (!charged || Ctx == null) return;
        if (Ctx.Now > chargedUntil) { charged = false; return; }
        info.stabilityMult *= PerkRegistry.O20Balance;
        charged = false;
        readyAt = Ctx.Now + PerkRegistry.O20Cooldown;
    }

    public override void OnRoomStarted() { charged = false; readyAt = 0f; }
}

/// <summary>O21 Derin Nefes: savasta kisa bilincli bekleme (saldiri yok, darbe yok, yakin zamanda basari var) dususu durdurur.</summary>
public sealed class EdgeDeepBreathPerk : PerkBehaviour
{
    private readonly DeepBreath rule = new DeepBreath
    {
        holdSeconds = PerkRegistry.O21Hold, freezeSeconds = PerkRegistry.O21Freeze, cooldown = PerkRegistry.O21Cooldown
    };

    public override void OnFact(CombatFact fact)
    {
        if (!fact.IsPrimary) return;
        switch (fact.kind)
        {
            case CombatFactKind.AttackStarted:
            case CombatFactKind.DamageTaken:
            case CombatFactKind.HeavyDamageTaken:
                rule.Disturbed(fact.time);
                break;
            default:
                if (fact.quality != ThreatQuality.None && (fact.kind == CombatFactKind.HitLanded || CombatFact.IsDefenseSuccess(fact.kind)))
                    rule.Success(fact.time);
                break;
        }
    }

    public override void Tick(float now, float dt)
    {
        float freeze = rule.Tick(EdgeFx.LiveEnemies() > 0, now);
        if (freeze > 0f && TempoManager.Instance != null) TempoManager.Instance.FreezeDecay(freeze);
    }

    public override void OnRoomStarted() { rule.Reset(); }
}

/// <summary>O27 Heybet: odada ilk T3 erisiminde yakin kucuk dusmanlar bir sonraki saldiri kararindan once kisa tereddut eder.</summary>
public sealed class EdgeAwePerk : PerkBehaviour
{
    private bool used;

    public override void OnTierChanged(int fromTier, int toTier, bool primary)
    {
        if (used || toTier < 3 || fromTier >= 3 || Ctx == null || Ctx.Player == null) return;
        used = true;
        Vector2 p = Ctx.Player.transform.position;
        float r2 = PerkRegistry.O27Radius * PerkRegistry.O27Radius;
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; all != null && i < all.Count; i++)
        {
            EnemyBrain e = all[i] as EnemyBrain;
            if (e == null || e.IsDying || e.CombatClass != EnemyCombatClass.Normal || e.IsElite) continue;
            if (((Vector2)e.transform.position - p).sqrMagnitude > r2) continue;
            e.TryHesitate(PerkRegistry.O27Hesitate); // yalniz gozlem/konumlanmada: taahhut edilmis saldiri degismez
        }
    }

    public override void OnRoomStarted() { used = false; }
}

/// <summary>O28 Kirilgan Cesaret: yakin elit/boss gardi dusukken firsat parlar; ona sonraki dogrudan isabet ek denge hasari.</summary>
public sealed class EdgeBrittleCouragePerk : PerkBehaviour
{
    private readonly RepeatLimiter limiter = new RepeatLimiter();
    private EnemyBase armed;
    private float armedUntil;
    private float nextScan;

    public override void Tick(float now, float dt)
    {
        if (now < nextScan || Ctx == null || Ctx.Player == null) return;
        nextScan = now + 0.2f;
        Vector2 p = Ctx.Player.transform.position;
        float r2 = PerkRegistry.O28Radius * PerkRegistry.O28Radius;
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; all != null && i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (e == null || e.IsDying || (e.CombatClass == EnemyCombatClass.Normal && !e.IsElite)) continue;
            EnemyDefenseController d = e.Defense;
            if (d == null || !d.HasGuard || d.IsGuardBroken) continue;
            bool boss = EdgeFx.IsBossLike(e);
            if (d.GuardFill01 > (boss ? PerkRegistry.O28BossGuard01 : PerkRegistry.O28Guard01)) continue;
            if (((Vector2)e.transform.position - p).sqrMagnitude > r2) continue;
            if (!limiter.TryInterval(ThreatBridge.EntityId(e), boss ? PerkRegistry.O28BossCooldown : PerkRegistry.O28Cooldown, now)) continue;
            armed = e;
            armedUntil = now + 3f;
            EdgeFx.Mark(e, new Color(1f, 0.6f, 0.15f), 0.35f);
        }
    }

    public override void ModifyHit(ref PerkHitInfo info)
    {
        if (armed == null || info.enemy != armed || Ctx == null) return;
        if (Ctx.Now <= armedUntil) info.stabilityMult *= PerkRegistry.O28Balance;
        armed = null;
    }

    public override void OnRoomStarted() { limiter.Reset(); armed = null; }
    protected override void OnDisable() { armed = null; }
}

/// <summary>O29 Son Direnis: odada tek canli dusman kaldiginda yuksek Tempo'da (T2+) onun denge yenilenmesi yavaslar (boss daha az).</summary>
public sealed class EdgeLastStandPerk : PerkBehaviour
{
    private EnemyBase sole;

    public override void Tick(float now, float dt)
    {
        sole = null;
        if (Ctx == null || Ctx.Tier < 2) return;
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; all != null && i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (e == null || e.IsDying) continue;
            if (sole != null) { sole = null; return; }
            sole = e;
        }
    }

    public override float EnemyBalanceRegenMult(EnemyBase enemy)
    {
        if (sole == null || enemy != sole) return 1f;
        return EdgeFx.IsBossLike(enemy) ? PerkRegistry.O29BossRegen : PerkRegistry.O29Regen;
    }

    protected override void OnDisable() { sole = null; }
}

// ═══════════════════════════════ Hazne (O14-O18) ═══════════════════════════════

/// <summary>
/// Hazne uzmanlasmasi ortak davranisi (ilk acik ornek surucu). Rezerv ve bekleme anlari run durumunda
/// (RunManager.runReserve, HazneRunState) tek yerde tutulur: odalar arasinda tasinir, run bitince ve sifirlaninca temizlenir.
///  O14 Gizli Hazne: mesru fazla Tempo (birincil kazancin tavani asan kismi) rezerve; O15 yoksa rezerv yavasca sizar.
///  O15 Sakli Guc: kapasite ve donusum artar, rezerv sizmaz.
///  O16 Geri Besleme: kritik Tempo'da otomatik ya da TryManualRelease ile elle aktarim; ortak kurallar ve bekleme.
///  O17 Bedelin Karsiligi: agir darbenin Tempo kaybinin bir kismi rezervden.
///  O18 Ikinci Zirve: tam rezervle (savasta ilk kayipta otomatik ya da TryManualSecondPeak) normal Tempo kaybi rezervden
///      odenir; surerken depolama kapali.
/// Aktarilan Tempo ikincil kapsamda ve "geri verme" nedeniyle verilir: kademe olgusu/XP uretmez, yeniden depolanamaz.
/// </summary>
public sealed class EdgeReservePerk : PerkBehaviour
{
    private static readonly TempoReserve reserve = new TempoReserve();
    private static readonly SecondPeak peak = new SecondPeak(reserve);
    private static readonly List<EdgeReservePerk> live = new List<EdgeReservePerk>();
    private static readonly PerkResourceMeter meter = new PerkResourceMeter { perkId = "O14", name = "Hazne", color = TempoUITheme.Violet };
    private static readonly HazneRunState fallbackState = new HazneRunState(); // RunManager yokken (dogrudan Gameplay testi)

    private readonly RepeatLimiter heavyLimiter = new RepeatLimiter();
    private bool lastHeavy;
    private float lastHurt = float.NegativeInfinity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        live.Clear();
        peak.Reset();
        fallbackState.Clear();
        reserve.Bind(fallbackState);
        boundEpoch = -1;
    }

    private bool Driver { get { return live.Count > 0 && live[0] == this; } }
    private static bool Has(string id) { return PerkHooks.IsActive(id); }
    private static EdgeReservePerk DriverInstance { get { return live.Count > 0 ? live[0] : null; } }

    public static float Reserve01 { get { return reserve.Fill01; } }
    public static bool SecondPeakActive { get { return peak.Active; } }

    protected override void OnEnable()
    {
        if (!live.Contains(this)) live.Add(this);
        Configure();
        LoadFromRun();
        if (Driver && !PerkHooks.ResourceMeters.Contains(meter)) PerkHooks.ResourceMeters.Add(meter);
    }

    protected override void OnDisable()
    {
        // Geri yazma yok: rezerv dogrudan run durumunda yasar (ResetRunData sonrasi eski deger geri donemez).
        live.Remove(this);
        if (live.Count == 0)
        {
            peak.Reset();
            PerkHooks.ResourceMeters.Remove(meter);
        }
    }

    private static void Configure()
    {
        bool big = Has("O15");
        reserve.SetCapacity(big ? PerkRegistry.O15Capacity : PerkRegistry.O14Capacity);
        reserve.conversion = big ? PerkRegistry.O15Conversion : PerkRegistry.O14Conversion;
        reserve.perActionCap = PerkRegistry.O14PerAction;
        reserve.leakPerSecond = big ? 0f : PerkRegistry.O14Leak;
        reserve.minRelease = PerkRegistry.O16MinRelease;
        reserve.maxRelease = PerkRegistry.O16MaxRelease;
        reserve.releaseCooldown = PerkRegistry.O16Cooldown;
        reserve.autoBelow = PerkRegistry.O16AutoBelow;
        reserve.heavyShare = PerkRegistry.O17Share;
        reserve.heavyCap = PerkRegistry.O17Cap;
        peak.duration = PerkRegistry.O18Seconds;
        peak.minDrainPerSecond = PerkRegistry.O18MinDrain;
        peak.cooldown = PerkRegistry.O18Cooldown;
    }

    // Run durumunu baglar: rezerv ve bekleme anlari RunManager.runReserve'de tek yerde yasar (inceleme 3, madde 8).
    // RunManager degisirse (yeniden kurulum) yeni durum baglanir; suren zirve eski run'a aitti ve kapanir.
    private static void LoadFromRun()
    {
        RunManager rm = RunManager.Instance;
        HazneRunState s = rm != null ? rm.runReserve : fallbackState;
        if (!ReferenceEquals(reserve.State, s) || s.Epoch != boundEpoch)
        {
            peak.Reset();
            reserve.Bind(s);
            boundEpoch = s.Epoch;
        }
    }

    private static int boundEpoch = -1;

    // Eski kopya/geri yazma yolu emekli: durum dogrudan baglidir (cagri yerleri degismesin diye bos).
    private static void SaveToRun() { }

    private static bool Storing { get { return Has("O14") || Has("O15"); } }
    private static bool InCombat { get { return EdgeFx.LiveEnemies() > 0; } }

    public override void OnTempoOverflow(float overflow)
    {
        if (!Driver || !Storing) return;
        LoadFromRun();
        if (reserve.Store(overflow) > 0f) SaveToRun();
    }

    public override void OnFact(CombatFact fact)
    {
        if (!Driver || !fact.IsPrimary) return;
        if (fact.kind == CombatFactKind.DamageTaken || fact.kind == CombatFactKind.HeavyDamageTaken)
        {
            lastHeavy = fact.kind == CombatFactKind.HeavyDamageTaken;
            lastHurt = fact.time;
        }
    }

    public override void ModifyTempoLoss(ref float amount, TempoChangeCause cause)
    {
        if (!Driver || amount <= 0f || Ctx == null) return;
        LoadFromRun();
        float now = Ctx.Now;

        // O18: tam rezervle savasta ilk kayipta (dusus ya da hasar) kendiliginden baslar.
        if (Has("O18") && !peak.Active && InCombat && (cause == TempoChangeCause.Decay || cause == TempoChangeCause.Damage) && peak.TryStart(now))
            Popup("İKİNCİ ZİRVE");
        if (peak.Active)
        {
            amount -= peak.PayLoss(amount);
            SaveToRun();
            return;
        }

        // O17: agir darbenin kaybi; dusman saldirisi basina bir kez, bekleme.
        if (Has("O17") && cause == TempoChangeCause.Damage && lastHeavy && now - lastHurt <= 0.1f && now >= reserve.State.heavyReadyAt)
        {
            int threat = Ctx.LastHitThreatId;
            if (threat == 0 || heavyLimiter.TryInterval(threat, 999f, now))
            {
                float absorbed = reserve.AbsorbHeavyLoss(amount);
                if (absorbed > 0f)
                {
                    amount -= absorbed;
                    reserve.State.heavyReadyAt = now + PerkRegistry.O17Cooldown;
                    SaveToRun();
                }
            }
        }
    }

    public override void Tick(float now, float dt)
    {
        if (!Driver) return;
        LoadFromRun();
        peak.Tick(now, dt);
        if (!Has("O15") && !peak.Active) reserve.Leak(dt);

        if (Has("O16") && !peak.Active) Release(false, now);

        SaveToRun();
        meter.fill01 = reserve.Fill01;
        meter.highlighted = peak.Active || reserve.IsFull;
        meter.name = peak.Active ? "Hazne · İkinci Zirve" : "Hazne";
    }

    private bool Release(bool manual, float now)
    {
        TempoManager tm = TempoManager.Instance;
        if (tm == null) return false;
        float amount = reserve.Release(tm.tempo, tm.maxTempo, now, manual, InCombat, peak.Active);
        if (amount <= 0f) return false;
        PerkHooks.SecondaryScope++;
        try { tm.SetTempoImmediate(tm.tempo + amount, true, TempoChangeCause.Restore); }
        finally { PerkHooks.SecondaryScope--; }
        SaveToRun();
        Popup("GERİ BESLEME +" + Mathf.RoundToInt(amount));
        return true;
    }

    private void Popup(string text)
    {
        if (Ctx == null || Ctx.Player == null || DamagePopupManager.Instance == null) return;
        DamagePopupManager.Instance.CreateText(Ctx.Player.transform.position + Vector3.up * 1.4f, text, TempoUITheme.Violet, 4.5f);
    }

    public override void OnRoomStarted() { heavyLimiter.Reset(); if (Driver) { LoadFromRun(); peak.Stop(CombatCore.Now); } }

    /// <summary>O16 elle aktarim (Yetenek kisayolu icin). Otomatikle ayni kurallar ve ortak bekleme. Basariliysa true.</summary>
    public static bool TryManualRelease()
    {
        EdgeReservePerk d = DriverInstance;
        if (d == null || !Has("O16")) return false;
        LoadFromRun();
        return d.Release(true, CombatCore.Now);
    }

    /// <summary>
    /// Gizli sinerji (Hazne + Azim, Sakli Irade): rezervden "amount" harcar. Depolama perk'i (O14/O15) yoksa, Ikinci Zirve
    /// surerken ya da rezerv yetmezse false (hicbir sey harcanmaz). Harcanan rezerv Tempo'ya donmez.
    /// </summary>
    public static bool TrySpendForSynergy(float amount)
    {
        if (DriverInstance == null || !Storing || peak.Active || amount <= 0f) return false;
        LoadFromRun();
        if (reserve.Value < amount) return false;
        reserve.SetValue(reserve.Value - amount);
        return true;
    }

    /// <summary>O18 elle baslatma (rezerv tam doluyken). Basariliysa true.</summary>
    public static bool TryManualSecondPeak()
    {
        EdgeReservePerk d = DriverInstance;
        if (d == null || !Has("O18")) return false;
        LoadFromRun();
        if (!peak.TryStart(CombatCore.Now)) return false;
        d.Popup("İKİNCİ ZİRVE");
        return true;
    }
}
