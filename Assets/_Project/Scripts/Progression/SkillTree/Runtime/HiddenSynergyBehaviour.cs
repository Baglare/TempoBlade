using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gizli Sinerjiler calisma katmani (belge 5.1). Kayit tablosu saf HiddenSynergyCatalog'dadir. PerkHooks, aktif perk'ler
/// arasinda en az bir sinerjinin IKI uzmanlasmasi da etkinse bu davranisi kurar (perk degil; kimlik "SYN"). Her sinerji
/// ancak iki uzmanlasmasi da etkinken calisir. Etkiler kucuk ve ikincildir: olgu, XP, Tempo kazanci ya da kalp adimi
/// uretmez (denge TakeSecondaryDamage ile, hasar azaltma sureli istatistikle, iade bekleme defteriyle).
/// Ilk gercek tetiklenme "kesif"tir: SaveData.synergies'e yazilir, Turkce bildirim verilir (Hub'da da bekleyen bildirim).
/// </summary>
public sealed class HiddenSynergyBehaviour : PerkBehaviour
{
    public const string BehaviourId = "SYN";

    // Kirik Yansima
    public const float BrokenReflectionWindow = 1.5f;
    public const float BrokenReflectionMult = 1.15f;
    public const float BrokenReflectionCooldown = 3f;
    public const float BrokenReflectionSeek = 7f;
    // Mekansal Carpisma
    public const float SpatialRadius = 1.8f;
    public const float SpatialBalance01 = 0.06f;
    public const float SpatialEliteBalance01 = 0.045f;
    public const float SpatialBossBalance01 = 0.03f;
    public const float SpatialCooldown = 5f;
    // Saf Yansima
    public const float PureTaintSeconds = 8f;
    public const float PurePerTarget = 6f;
    public const float PureBalance01 = 0.04f;
    // Yabanci Ritim
    public const float ForeignCooldown = 6f;
    public const float ForeignBlade01 = 0.05f;
    public const float ForeignArcane01 = 0.04f;
    public const float ForeignArcaneRadius = 3f;
    public const float ForeignWard = 0.08f;
    public const float ForeignWardSeconds = 2.5f;
    public const float ForeignDashRefund = 0.2f;
    // Sakli Irade
    public const float HiddenWillCooldown = 6f;

    private static readonly Color SynergyColor = TempoUITheme.Hex(0xC4B5FD);

    private readonly bool[] active = new bool[8];
    private readonly BrokenReflectionState broken = new BrokenReflectionState { window = BrokenReflectionWindow, damageMult = BrokenReflectionMult };
    private readonly SynergyGate brokenGate = new SynergyGate { cooldown = BrokenReflectionCooldown };
    private readonly SynergyGate spatialGate = new SynergyGate { cooldown = SpatialCooldown };
    private readonly SynergyOnce spatialRoots = new SynergyOnce();
    private readonly Dictionary<long, float> pureTaint = new Dictionary<long, float>();
    private readonly RepeatLimiter pureLimiter = new RepeatLimiter();
    private readonly SynergyGate foreignGate = new SynergyGate { cooldown = ForeignCooldown };
    private readonly SynergyGate willGate = new SynergyGate { cooldown = HiddenWillCooldown };
    private readonly SynergyOnce willThreats = new SynergyOnce();
    private int willPendingThreat;
    private float willPendingUntil;

    private static HiddenSynergyBehaviour current;
    public static HiddenSynergyBehaviour Current { get { return current; } }

    protected override void OnEnable()
    {
        current = this;
        IReadOnlyList<HiddenSynergyDef> all = HiddenSynergyCatalog.All;
        for (int i = 0; i < all.Count && i < active.Length; i++)
            active[i] = HiddenSynergyCatalog.BothActive(all[i], PerkHooks.ActivePerkIds);
    }

    protected override void OnDisable()
    {
        if (current == this) current = null;
        pureTaint.Clear();
    }

    public bool IsActive(string id)
    {
        IReadOnlyList<HiddenSynergyDef> all = HiddenSynergyCatalog.All;
        for (int i = 0; i < all.Count && i < active.Length; i++) if (all[i].id == id) return active[i];
        return false;
    }

    public override void OnRoomStarted()
    {
        broken.Reset();
        spatialRoots.Reset();
        pureTaint.Clear();
        pureLimiter.Reset();
        willThreats.Reset();
        willPendingThreat = 0;
    }

    // ───────────────────────── Kirik Yansima (Hayalet + Ayna) ─────────────────────────

    internal void NoteSwap(Vector2 from, float now)
    {
        if (!IsActive(HiddenSynergyCatalog.BrokenReflection)) return;
        broken.NoteSwap(from.x, from.y, now);
    }

    /// <summary>
    /// Ayna salimi ONCESI (tuketmez; inceleme 5, madde 16): takastan hemen sonraysa cikis noktasi ve yon degisir, carpan doner
    /// (yoksa 1). Tuketim, bekleme ve kesif yalniz gecerli bir yuk gercekten alinip ateslenince: CommitBrokenReflection.
    /// </summary>
    internal float PeekBrokenReflection(ref Vector2 from, ref Vector2 aim, float now, out Vector2 origin)
    {
        origin = from;
        if (!IsActive(HiddenSynergyCatalog.BrokenReflection) || Ctx == null || Ctx.Player == null) return 1f;
        float fx, fy;
        if (!broken.Peek(now, out fx, out fy) || !brokenGate.Ready(now)) return 1f;
        origin = new Vector2(fx, fy);
        // Hedef: oyuncunun nisan yonune en uygun canli gercek dusman (oyuncunun cevresinde); yoksa nisan yonu.
        Vector2 p = Ctx.Player.transform.position;
        EnemyBase best = null;
        float bestScore = float.NegativeInfinity;
        List<EnemyBase> list = new List<EnemyBase>(GuardUtil.Gather(p, BrokenReflectionSeek));
        for (int i = 0; i < list.Count; i++)
        {
            Vector2 to = (Vector2)list[i].transform.position - p;
            float score = Vector2.Dot(to.normalized, aim) * 2f - to.magnitude * 0.1f;
            if (score > bestScore) { bestScore = score; best = list[i]; }
        }
        Vector2 dir = best != null ? (Vector2)best.transform.position - origin : aim;
        if (dir.sqrMagnitude < 0.0001f) dir = aim;
        aim = dir.normalized;
        from = origin + aim * 0.4f;
        return broken.damageMult;
    }

    /// <summary>Gecerli Ayna yuku alindi ve takas noktasindan ateslendi: takas tuketilir, bekleme baslar, kesif yazilir.</summary>
    internal void CommitBrokenReflection(Vector2 origin, float now)
    {
        if (!IsActive(HiddenSynergyCatalog.BrokenReflection) || Ctx == null) return;
        float fx, fy;
        if (!broken.TryTake(now, out fx, out fy) || !brokenGate.TryFire(now)) return;
        GuardMarker.Flash(origin, TempoUITheme.WithAlpha(SynergyColor, 0.9f), 0.4f, 0.6f);
        HiddenSynergyRuntime.Triggered(HiddenSynergyCatalog.BrokenReflection, Ctx, origin);
    }

    // ───────────────────────── olgular ─────────────────────────

    public override void OnFact(CombatFact f)
    {
        if (!f.IsPrimary || Ctx == null || Ctx.Player == null) return;
        if (GuardMath.IsClashKind(f.kind)) TrySpatialClash(f);
        else if (f.kind == CombatFactKind.ProjectileReflectHit) TryPureReflection(f);
    }

    /// <summary>Mekansal Carpisma (Yarik + Celik): cekim noktasi icindeki gercek, kaybedilmemis carpisma.</summary>
    private void TrySpatialClash(CombatFact f)
    {
        if (!IsActive(HiddenSynergyCatalog.SpatialClash) || f.quality == ThreatQuality.None) return;
        if (ClashMath.IsLoss(GuardMath.BandOf(f.kind))) return;
        if (!spatialGate.Ready(f.time)) return;
        EnemyBase e = GuardUtil.EnemyOf(f);
        Vector2 p = Ctx.Player.transform.position;
        Vector2 q = e != null ? (Vector2)e.transform.position : p;
        Vector2 center;
        if (!GuardRift.TryConsumeNodeNear(p, q, PerkRegistry.D24Radius, out center)) return;
        if (!spatialRoots.TryConsume(f.rootId) || !spatialGate.TryFire(f.time)) return;
        List<EnemyBase> list = new List<EnemyBase>(GuardUtil.Gather(center, SpatialRadius));
        for (int i = 0; i < list.Count; i++)
        {
            ThreatQuality tq = ThreatBridge.QualityOf(list[i]);
            float bal = GuardMath.IsBossClass(tq) ? SpatialBossBalance01 : (GuardMath.IsHeavyTarget(tq) ? SpatialEliteBalance01 : SpatialBalance01);
            GuardUtil.SecondaryBalance(list[i], bal, Ctx.Player);
        }
        BladeClashSpark.SpawnEcho(center, SpatialRadius);
        GuardMarker.Flash(center, TempoUITheme.WithAlpha(SynergyColor, 0.9f), 0.5f, SpatialRadius);
        HiddenSynergyRuntime.Triggered(HiddenSynergyCatalog.SpatialClash, Ctx, center);
    }

    /// <summary>Saf Yansima (Ayna + Arindirici): guclendirilmis kaynaktan yansitilan merminin ilk isabeti.</summary>
    public override void OnParryResolved(ParryEventData data)
    {
        if (!IsActive(HiddenSynergyCatalog.PureReflection) || !data.isRanged || data.threatId == 0 || Ctx == null) return;
        // Menzilli Parry'de kaynak mermi nesnesidir: atan dusman tehdidin sahibidir.
        EnemyBase src = GuardUtil.OwnerOf(data.threatId);
        if (src == null && data.source != null) src = data.source.GetComponentInParent<EnemyBase>();
        if (src == null) return;
        EnemySupportBuffReceiver b = src.GetSupportBuffReceiver();
        if (b == null || !(b.IsRallyActive || b.IsGuardianLinked)) return;
        if (pureTaint.Count > 32) pureTaint.Clear();
        pureTaint[ThreatBridge.RootOf(data.threatId)] = Ctx.Now + PureTaintSeconds;
    }

    private void TryPureReflection(CombatFact f)
    {
        float until;
        if (!pureTaint.TryGetValue(f.rootId, out until)) return;
        pureTaint.Remove(f.rootId); // kok basina bir (delip gecen/parca isabetleri ikincil olgudur, buraya gelmez)
        if (!IsActive(HiddenSynergyCatalog.PureReflection) || f.time > until) return;
        EnemyBase e = GuardUtil.EnemyOf(f);
        if (!GuardUtil.IsReal(e)) return;
        if (!pureLimiter.TryInterval(ThreatBridge.EntityId(e), PurePerTarget, f.time)) return;
        EnemySupportBuffReceiver b = e.GetSupportBuffReceiver();
        int cut = b != null ? b.CutExternalBuffs() : 0;
        if (cut <= 0) return;
        GuardUtil.SecondaryBalance(e, PureBalance01, Ctx.Player);
        GuardMarker.Show(e, "pureCut", TempoUITheme.WithAlpha(SynergyColor, 0.85f), 1f, 0.4f);
        HiddenSynergyRuntime.Triggered(HiddenSynergyCatalog.PureReflection, Ctx, e.transform.position);
    }

    // ───────────────────────── Yabanci Ritim (Yutucu + Rezonans) ─────────────────────────

    public override float HeartStepped(PulseHeart heart, PulseStep step, EnemyBase target)
    {
        if (heart != PulseHeart.Demon || !step.fired || Ctx == null || Ctx.Player == null) return 1f;
        if (!IsActive(HiddenSynergyCatalog.ForeignRhythm) || EdgeDevourerPerk.EssenceCount == 0) return 1f;
        float now = Ctx.Now;
        if (!foreignGate.Ready(now)) return 1f;
        PulseFamily tf = CrossPulseRules.FamilyOfToken((int)step.token);
        ForeignRhythmEffect fx = ForeignRhythmEffect.None;
        for (int i = 0; i < EdgeDevourerPerk.EssenceCount && fx == ForeignRhythmEffect.None; i++)
            fx = ForeignRhythmTable.Resolve(EdgeDevourerPerk.CarriedFamily(i), tf);
        if (fx == ForeignRhythmEffect.None) return 1f;
        if (!ApplyForeign(fx, target, now)) return 1f;
        foreignGate.TryFire(now);
        HiddenSynergyRuntime.Triggered(HiddenSynergyCatalog.ForeignRhythm, Ctx, Ctx.Player.transform.position);
        return 1f;
    }

    private bool ApplyForeign(ForeignRhythmEffect fx, EnemyBase target, float now)
    {
        switch (fx)
        {
            case ForeignRhythmEffect.BladeEcho:
                if (!GuardUtil.IsReal(target)) return false;
                GuardUtil.SecondaryBalance(target, GuardMath.IsBossClass(ThreatBridge.QualityOf(target)) ? ForeignBlade01 * 0.5f : ForeignBlade01, Ctx.Player);
                return true;
            case ForeignRhythmEffect.ArcaneJump:
            {
                if (target == null) return false;
                List<EnemyBase> list = new List<EnemyBase>(GuardUtil.Gather(target.transform.position, ForeignArcaneRadius));
                EnemyBase other = null;
                float bestD = float.MaxValue;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] == target) continue;
                    float d = Vector2.Distance(list[i].transform.position, target.transform.position);
                    if (d < bestD) { bestD = d; other = list[i]; }
                }
                if (other == null) return false;
                GuardUtil.SecondaryBalance(other, GuardMath.IsBossClass(ThreatBridge.QualityOf(other)) ? ForeignArcane01 * 0.5f : ForeignArcane01, Ctx.Player);
                GuardMarker.Flash(other.transform.position, TempoUITheme.WithAlpha(SynergyColor, 0.8f), 0.35f, 0.6f);
                return true;
            }
            case ForeignRhythmEffect.BulwarkWard:
                PerkHooks.Stats.AddTimed(PerkStat.IncomingDamageMult, 1f - ForeignWard, now + ForeignWardSeconds, "SYN.foreignWard");
                return true;
            case ForeignRhythmEffect.SwiftStep:
                PerkHooks.RequestCooldownRefund(ActionKind.Dash, ForeignDashRefund);
                return true;
            default:
                return false;
        }
    }

    // ───────────────────────── Sakli Irade (Hazne + Azim) ─────────────────────────

    internal void OnWillSpent(int threatId, float now)
    {
        if (!IsActive(HiddenSynergyCatalog.HiddenWill) || threatId == 0 || Ctx == null) return;
        if (!willGate.Ready(now) || !willThreats.TryConsume(threatId)) return;
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        TempoManager tm = TempoManager.Instance;
        if (r != null && r.tempoLost > 0f && tm != null)
        {
            // Darbe kaybi zaten islendi: kaybin yarisi (tavanli) geri verilir. Yalniz kaybin geri alinmasi, kazanc degil.
            float back = HiddenWillRule.Soften(r.tempoLost);
            if (back <= 0f || !EdgeReservePerk.TrySpendForSynergy(HiddenWillRule.ReserveCost)) return;
            willGate.TryFire(now);
            r.tempoLost -= back;
            PerkHooks.SecondaryScope++;
            try { tm.SetTempoImmediate(tm.tempo + back, false, TempoChangeCause.Restore); }
            finally { PerkHooks.SecondaryScope--; }
            HiddenSynergyRuntime.Triggered(HiddenSynergyCatalog.HiddenWill, Ctx, Ctx.Player != null ? (Vector2)Ctx.Player.transform.position : Vector2.zero);
            return;
        }
        // Kayip henuz gelmedi: kisa sure bu tehdidin hasar kaybini bekle.
        willPendingThreat = threatId;
        willPendingUntil = now + HiddenWillRule.PendingSeconds;
    }

    public override void ModifyTempoLoss(ref float amount, TempoChangeCause cause)
    {
        if (willPendingThreat == 0 || amount <= 0f || cause != TempoChangeCause.Damage || Ctx == null) return;
        float now = Ctx.Now;
        if (now > willPendingUntil) { willPendingThreat = 0; return; }
        if (Ctx.LastHitThreatId != willPendingThreat) return;
        willPendingThreat = 0;
        float cut = HiddenWillRule.Soften(amount);
        if (cut <= 0f || !willGate.Ready(now) || !EdgeReservePerk.TrySpendForSynergy(HiddenWillRule.ReserveCost)) return;
        willGate.TryFire(now);
        amount -= cut;
        HiddenSynergyRuntime.Triggered(HiddenSynergyCatalog.HiddenWill, Ctx, Ctx.Player != null ? (Vector2)Ctx.Player.transform.position : Vector2.zero);
    }
}

/// <summary>Gizli sinerjilerin dis kancalari (perk servisleri cagirir) ve kesif kaydi.</summary>
public static class HiddenSynergyRuntime
{
    /// <summary>Bir sinerji ilk kez kesfedildi (arayuz yenilemesi icin).</summary>
    public static event Action<HiddenSynergyDef> OnDiscovered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { OnDiscovered = null; }

    public static void NoteGhostSwap(Vector2 from, float now)
    {
        HiddenSynergyBehaviour b = HiddenSynergyBehaviour.Current;
        if (b != null) b.NoteSwap(from, now);
    }

    /// <summary>Kirik Yansima onizlemesi (tuketmez): yon/cikis ve carpan. origin: takas noktasi (Commit'e verilir).</summary>
    public static float PeekBrokenReflection(PerkContext ctx, ref Vector2 from, ref Vector2 aim, float now, out Vector2 origin)
    {
        HiddenSynergyBehaviour b = HiddenSynergyBehaviour.Current;
        origin = from;
        return b != null ? b.PeekBrokenReflection(ref from, ref aim, now, out origin) : 1f;
    }

    /// <summary>Kirik Yansima gercekten ateslendi (gecerli yuk alindi): tuketim, bekleme, kesif.</summary>
    public static void CommitBrokenReflection(Vector2 origin, float now)
    {
        HiddenSynergyBehaviour b = HiddenSynergyBehaviour.Current;
        if (b != null) b.CommitBrokenReflection(origin, now);
    }

    public static void NotifyWillSpent(PerkContext ctx, int threatId)
    {
        HiddenSynergyBehaviour b = HiddenSynergyBehaviour.Current;
        if (b != null) b.OnWillSpent(threatId, CombatCore.Now);
    }

    /// <summary>Kayitli kesif durumu (kayit yoksa bos blok).</summary>
    public static HiddenSynergySaveState Save
    {
        get
        {
            SaveManager sm = SaveManager.Instance;
            if (sm == null || sm.data == null) return null;
            if (sm.data.synergies == null) sm.data.synergies = new HiddenSynergySaveState();
            return sm.data.synergies;
        }
    }

    public static bool IsDiscovered(string id)
    {
        HiddenSynergySaveState s = Save;
        return s != null && s.IsDiscovered(id);
    }

    /// <summary>Sinerji gercekten tetiklendi: kucuk isaret, ilk seferse kesif (kayit + bildirim).</summary>
    internal static void Triggered(string id, PerkContext ctx, Vector2 at)
    {
        HiddenSynergyDef d = HiddenSynergyCatalog.Get(id);
        if (d == null) return;
        GuardUtil.Popup(at, SkillTreeUiText.TrUpper(d.name), TempoUITheme.Hex(0xC4B5FD), 4.5f);
        HiddenSynergySaveState s = Save;
        if (s == null || !s.MarkDiscovered(id)) return;
        if (ctx != null && ctx.Player != null)
            GuardUtil.Popup((Vector2)ctx.Player.transform.position + Vector2.up * 0.6f, "GİZLİ SİNERJİ KEŞFEDİLDİ: " + SkillTreeUiText.TrUpper(d.name), TempoUITheme.Hex(0xE9D5FF), 6.5f);
        SaveManager sm = SaveManager.Instance;
        if (sm != null && sm.data != null)
        {
            if (sm.data.pendingNotices == null) sm.data.pendingNotices = new List<string>();
            sm.data.pendingNotices.Add("Gizli sinerji keşfedildi: " + d.name + " (" + SkillTreeIds.SpecDisplayName(d.specA) + " + "
                + SkillTreeIds.SpecDisplayName(d.specB) + "). " + d.description + " Mühür Sunağı'ndaki sinerji listesine yazıldı.");
        }
        if (SkillTreeManager.Instance != null) SkillTreeManager.Instance.MarkDirty();
        OnDiscovered?.Invoke(d);
    }
}
