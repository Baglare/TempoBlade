using System.Collections.Generic;
using UnityEngine;

// Iblis agaci: Yutucu uzmanlasmasi (I14-I18). Oz ve melez tablolari GECICI ICERIKTIR (EdgeRules.Demon2.cs; kullanici
// gozden gecirmeli). Ozler run durumunda (RunManager.runEdge) yasar: odalar arasinda tasinir, run bitince temizlenir.

/// <summary>
/// Yutucu ortak davranisi (ilk acik ornek surucu).
///  I14 Oz Yutumu: uygun dusmanin gardini (gardsizsa dengesini) kirip ardindan ayri bir karsi vurus indirmek o dusman
///      TURUNUN gecici ozunu verir (kirilma vurusu oldururse dogrudan). Dusman basina oda icinde bir; boss asama basina.
///  I15 Yabanci Guc: tasinan oz ture ozgu kucuk savas ozelligi verir (istatistik ya da kucuk tetik).
///  I16 Sindirim: Form Yetenegi tusuna dokunus en eski ozu tuketir, ture gore anlik fayda (ikincil; Tempo/XP/olgu yok).
///  I17 Mesru Olmayan Miras: iki farkli tur oz tasinir; ayni tur birikmez (suresi yenilenir).
///  I18 Tanrilarin Sofrasi: tusu basili tutmak iki farkli ozu aile tablosuna gore 10 sn melez guce donusturur; sonra
///      bekleme. Tekli boss: iki asama ozu ya da onceki odadan tasinan oz + boss ozu.
/// Hasar azaltmalari istatistikle (EffectMath tavani), bekleme iadeleri CooldownLedger ile, iyilesme oda butcesinden.
/// </summary>
public sealed class EdgeDevourerPerk : PerkBehaviour
{
    private static readonly List<EdgeDevourerPerk> live = new List<EdgeDevourerPerk>();
    private static readonly PerkResourceMeter slotA = new PerkResourceMeter { perkId = "I14", name = "Öz", color = new Color(0.75f, 0.2f, 0.35f) };
    private static readonly PerkResourceMeter slotB = new PerkResourceMeter { perkId = "I17", name = "Öz", color = new Color(0.55f, 0.2f, 0.6f) };
    private static readonly PerkResourceMeter feastMeter = new PerkResourceMeter { perkId = "I18", name = "Melez", color = new Color(0.95f, 0.35f, 0.5f) };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { live.Clear(); }

    private readonly ExtractionGate gate = new ExtractionGate
    {
        window = PerkRegistry.I14Window, icd = PerkRegistry.I14Icd, bossInterval = PerkRegistry.I14BossInterval, bossMax = PerkRegistry.I14BossMax
    };
    private readonly HealBudget healBudget = new HealBudget { capacity01 = PerkRegistry.DevourerHealBudget01 };
    // Kucuk tetik durumlari (ornek alani; dusman referanslari oda basinda ve kapanista birakilir).
    // Takip kesintisi kaydi: kaynak (oz turu / melez) ve son kullanma ani tasir (inceleme 4, madde 11).
    private readonly TrackingCutBook trackingCut = new TrackingCutBook();
    private System.Func<int, bool> trackingSourceAlive;
    private readonly List<EnemyBase> scratch = new List<EnemyBase>(16);
    private float counterUntil = float.NegativeInfinity;
    private float guardBreakReadyAt = float.NegativeInfinity;
    private float clashWaveReadyAt = float.NegativeInfinity;
    private float accentWaveReadyAt = float.NegativeInfinity;
    private float digestReadyAt = float.NegativeInfinity;
    private float nextHitBalance = 1f, nextHitUntil;
    private float nextReach, nextReachUntil;

    private bool Driver { get { return live.Count > 0 && live[0] == this; } }
    private static bool Has(string id) { return PerkHooks.IsActive(id); }
    private static EdgeDevourerPerk DriverInstance { get { return live.Count > 0 ? live[0] : null; } }

    private static EdgeRunState State
    {
        get { return EdgeRun.State; }
    }

    public static int EssenceCount { get { return State.pouch.Count; } }
    public static bool CanMerge { get { return State.pouch.CanMerge; } }
    public static bool FeastActive { get { return State.feast.Active(CombatCore.Now); } }

    /// <summary>Tasinan i. ozun ailesi (Yabanci Ritim gizli sinerjisi okur); yoksa None.</summary>
    public static EssenceFamily CarriedFamily(int i)
    {
        EssencePouch p = State.pouch;
        return i >= 0 && i < p.Count ? EssenceTable.FamilyOf(p[i].type) : EssenceFamily.None;
    }

    protected override void OnEnable()
    {
        if (!live.Contains(this)) live.Add(this);
        if (!Driver) return;
        if (!PerkHooks.ResourceMeters.Contains(slotA)) PerkHooks.ResourceMeters.Add(slotA);
        if (Has("I17") && !PerkHooks.ResourceMeters.Contains(slotB)) PerkHooks.ResourceMeters.Add(slotB);
        if (Has("I18") && !PerkHooks.ResourceMeters.Contains(feastMeter)) PerkHooks.ResourceMeters.Add(feastMeter);
    }

    protected override void OnDisable()
    {
        live.Remove(this);
        trackingCut.Clear();
        scratch.Clear();
        if (live.Count > 0) return;
        PerkHooks.ResourceMeters.Remove(slotA);
        PerkHooks.ResourceMeters.Remove(slotB);
        PerkHooks.ResourceMeters.Remove(feastMeter);
        ClearStats();
    }

    // ───────────────────────── tur esleme ─────────────────────────

    /// <summary>Dusman nesnesinden oz turu. Boss: can %50 ustu asama 1, alti asama 2.</summary>
    public static EssenceType TypeOf(EnemyBase e, out int phase)
    {
        phase = 0;
        if (e == null) return EssenceType.None;
        EnemyBoss boss = e as EnemyBoss;
        if (boss != null)
        {
            phase = e.HealthPercent > boss.phase2HealthThreshold ? 1 : 2;
            return phase == 1 ? EssenceType.BossPhase1 : EssenceType.BossPhase2;
        }
        if (e is EnemyWardenLinker) return EssenceType.WardenLinker;
        if (e is EnemyWarden) return EssenceType.Warden;
        if (e is EnemyDuelist) return EssenceType.Duelist;
        if (e is EnemyAssassin) return EssenceType.Assassin;
        if (e is EnemyDasher) return EssenceType.Dasher;
        if (e is EnemyDeadeye) return EssenceType.Deadeye;
        if (e is EnemyCaster) return EssenceType.Caster;
        if (e is EnemyKamikaze) return EssenceType.Kamikaze;
        if (e is EnemyTrapper) return EssenceType.Trapper;
        if (e is EnemyResonator) return EssenceType.Resonator;
        if (e is EnemyBerserker) return EssenceType.Berserker;
        if (e is EnemyColossus) return EssenceType.Colossus;
        if (e is EnemyMelee) return EssenceType.Melee;
        // Diger (mini boss/bilinmeyen): yakin dovus ozu.
        return EssenceType.Melee;
    }

    private void Acquire(EnemyBase e, EssenceType t)
    {
        if (t == EssenceType.None) return;
        EssencePouch pouch = State.pouch;
        pouch.lifetime = PerkRegistry.I14Lifetime;
        pouch.SetCapacity(Has("I17") ? 2 : 1);
        pouch.Add(t);
        if (Ctx != null) EdgeWave.Popup(Ctx.Player, "ÖZ · " + EssenceTable.NameOf(t).ToUpperInvariant(), new Color(0.9f, 0.3f, 0.45f), 5f);
        if (e != null) EdgeFx.Mark(e, new Color(0.9f, 0.2f, 0.4f), 0.35f);
        EdgeFx.Cue(Ctx != null ? Ctx.Player : null, 3, 0.18f, 3);
    }

    // ───────────────────────── tasinan ozellikler (I15) ve melez (I18) ─────────────────────────

    private bool HasSpecial(EssenceSpecial s, out float value)
    {
        int source;
        return HasSpecial(s, out value, out source);
    }

    /// <summary>source: ozelligi veren oz turu ((int)EssenceType) ya da melez (TrackingCutBook.FeastSource).</summary>
    private bool HasSpecial(EssenceSpecial s, out float value, out int source)
    {
        value = 0f;
        source = 0;
        float now = CombatCore.Now;
        EdgeRunState st = State;
        if (st.feast.Active(now) && st.feast.Current.special == s) { value = st.feast.Current.specialValue; source = TrackingCutBook.FeastSource; return true; }
        if (!Has("I15")) return false;
        for (int i = 0; i < st.pouch.Count; i++)
        {
            EssenceDef d = EssenceTable.Get(st.pouch[i].type);
            if (d != null && d.special == s) { value = d.specialValue; source = (int)st.pouch[i].type; return true; }
        }
        return false;
    }

    /// <summary>Takip kesintisinin kaynagi hala etkin mi (oz kesede ve I15 acik; ya da ayni ozellikli melez suruyor).</summary>
    private static bool TrackingSourceAlive(int source)
    {
        EdgeRunState st = State;
        float now = CombatCore.Now;
        if (source == TrackingCutBook.FeastSource)
            return st.feast.Active(now) && st.feast.Current.special == EssenceSpecial.TrackingCutOnLastMoment;
        return Has("I15") && st.pouch.Has((EssenceType)source);
    }

    private void ApplyStats(float now)
    {
        float dmg = 1f, bal = 1f, inc = 1f, move = 1f, ls = 1f, parry = 1f, heart = 1f, knock = 1f;
        EdgeRunState st = State;
        if (Has("I15"))
        {
            for (int i = 0; i < st.pouch.Count; i++)
            {
                EssenceDef d = EssenceTable.Get(st.pouch[i].type);
                if (d == null) continue;
                dmg *= d.damageMult; bal *= d.balanceMult; inc *= d.incomingMult; move *= d.moveMult;
                ls *= d.lifeStealMult; parry *= d.parryWindowMult; heart *= d.heartPowerMult; knock *= d.knockbackMult;
            }
        }
        if (st.feast.Active(now))
        {
            HybridDef h = st.feast.Current;
            dmg *= h.damageMult; bal *= h.balanceMult; inc *= h.incomingMult; move *= h.moveMult; ls *= h.lifeStealMult;
        }
        EdgeStats.Set(PerkStat.DirectDamageMult, dmg, "I15.damage");
        EdgeStats.Set(PerkStat.BalanceDamageMult, bal, "I15.balance");
        EdgeStats.Set(PerkStat.IncomingDamageMult, inc, "I15.incoming");
        EdgeStats.Set(PerkStat.MoveSpeedMult, move, "I15.move");
        EdgeStats.Set(PerkStat.LifeStealMult, ls, "I15.lifesteal");
        EdgeStats.Set(PerkStat.ParryWindowMult, parry, "I15.parry");
        EdgeStats.Set(PerkStat.DemonHeartPowerMult, heart, "I15.heart");
        EdgeStats.Set(PerkStat.HumanHeartPowerMult, heart, "I15.heart");
        EdgeStats.Set(PerkStat.StaggerKnockbackMult, knock, "I15.knock");
    }

    private static void ClearStats()
    {
        EdgeStats.Clear(PerkStat.DirectDamageMult, "I15.damage");
        EdgeStats.Clear(PerkStat.BalanceDamageMult, "I15.balance");
        EdgeStats.Clear(PerkStat.IncomingDamageMult, "I15.incoming");
        EdgeStats.Clear(PerkStat.MoveSpeedMult, "I15.move");
        EdgeStats.Clear(PerkStat.LifeStealMult, "I15.lifesteal");
        EdgeStats.Clear(PerkStat.ParryWindowMult, "I15.parry");
        EdgeStats.Clear(PerkStat.DemonHeartPowerMult, "I15.heart");
        EdgeStats.Clear(PerkStat.HumanHeartPowerMult, "I15.heart");
        EdgeStats.Clear(PerkStat.StaggerKnockbackMult, "I15.knock");
    }

    // ───────────────────────── olgular ─────────────────────────

    public override void OnFact(CombatFact fact)
    {
        if (!Driver || !EdgeFx.Real(fact) || Ctx == null) return;
        float now = fact.time;
        EnemyBase enemy = fact.subject as EnemyBase;
        int phase;
        switch (fact.kind)
        {
            case CombatFactKind.GuardBroken:
                if (Has("I14") && enemy != null) gate.OnBreak(fact.enemyId, fact.rootId, now);
                break;
            case CombatFactKind.BalanceBroken:
                // Gardi olmayan dusmanin esdeger acikligi: denge kirilmasi.
                if (Has("I14") && enemy != null && (enemy.Defense == null || !enemy.Defense.HasGuard)) gate.OnBreak(fact.enemyId, fact.rootId, now);
                break;
            case CombatFactKind.HitLanded:
                if (Has("I14") && enemy != null && Ctx.Combat != null && fact.rootId == Ctx.Combat.CurrentAttackRoot && fact.magnitude > 0f)
                {
                    EssenceType t = TypeOf(enemy, out phase);
                    if (gate.OnCounterHit(fact.enemyId, fact.rootId, EdgeFx.IsBossLike(enemy), phase, now)) Acquire(enemy, t);
                }
                break;
            case CombatFactKind.Kill:
                if (Has("I14") && enemy != null)
                {
                    EssenceType t = TypeOf(enemy, out phase);
                    if (gate.OnLethalBreak(fact.enemyId, fact.rootId, EdgeFx.IsBossLike(enemy), phase, now)) Acquire(enemy, t);
                }
                break;
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry:
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm:
            case CombatFactKind.ClashEven:
                counterUntil = now + PerkRegistry.EssenceCounterWindow;
                if (fact.kind != CombatFactKind.Parry && fact.kind != CombatFactKind.PerfectParry) TryClashWave(enemy, now);
                break;
            case CombatFactKind.LastMomentDodge:
                OnLastMoment(enemy, now);
                break;
            case CombatFactKind.AccentLanded:
                OnAccentLanded(enemy, now);
                break;
        }
    }

    private void TryClashWave(EnemyBase enemy, float now)
    {
        float v;
        if (!HasSpecial(EssenceSpecial.WaveOnClash, out v) || now < clashWaveReadyAt || Ctx.Player == null) return;
        clashWaveReadyAt = now + 4f;
        Vector2 o = Ctx.Player.transform.position;
        Vector2 dir = Ctx.Combat != null ? Ctx.Combat.CurrentAimDirection : Vector2.right;
        EdgeWave.Cone(o, dir, PerkRegistry.EssenceWaveRange, PerkRegistry.EssenceWaveArc, v, v * 1.2f, null, Ctx.Player, new Color(0.55f, 0.4f, 1f));
    }

    private void OnLastMoment(EnemyBase attacker, float now)
    {
        float v;
        int source;
        if (attacker != null && HasSpecial(EssenceSpecial.TrackingCutOnLastMoment, out v, out source))
            // Yalniz SONRAKI hamle (EnemyBrain hamle basinda sorar); suren saldiri degismez. Kaynak ve son kullanma tasinir.
            trackingCut.Mark(ThreatBridge.EntityId(attacker), v, source, now);
        if (HasSpecial(EssenceSpecial.DodgeWard, out v))
            PerkHooks.Stats.AddTimed(PerkStat.IncomingDamageMult, 1f - v, now + PerkRegistry.EssenceDodgeWardSeconds, "I18.dodgeWard");
    }

    private void OnAccentLanded(EnemyBase target, float now)
    {
        float v;
        if (target != null && HasSpecial(EssenceSpecial.SlowOnAccent, out v))
        {
            Vector2 at = target.transform.position;
            float r2 = PerkRegistry.EssenceSlowRadius * PerkRegistry.EssenceSlowRadius;
            IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
            for (int i = 0; all != null && i < all.Count; i++)
            {
                EnemyBase e = all[i];
                if (e == null || e.IsDying || ((Vector2)e.transform.position - at).sqrMagnitude > r2) continue;
                e.TryApplyMoveSlow(v, PerkRegistry.EssenceSlowSeconds); // yalniz yurume; saldiri zamanlamasi degismez
            }
            EdgeRingVisual.Burst(at, PerkRegistry.EssenceSlowRadius, new Color(0.4f, 0.9f, 0.6f));
        }
        if (HasSpecial(EssenceSpecial.WaveOnAccent, out v) && now >= accentWaveReadyAt && Ctx.Player != null)
        {
            accentWaveReadyAt = now + PerkRegistry.EssenceWaveIcd;
            Vector2 o = Ctx.Player.transform.position;
            Vector2 dir = Ctx.Combat != null ? Ctx.Combat.CurrentAimDirection : Vector2.right;
            EdgeWave.Cone(o, dir, PerkRegistry.EssenceWaveRange, PerkRegistry.EssenceWaveArc, v, v * 1.25f, target, Ctx.Player, new Color(0.95f, 0.35f, 0.5f));
        }
    }

    // ───────────────────────── degistiriciler ─────────────────────────

    public override void ModifyHit(ref PerkHitInfo info)
    {
        if (!Driver || Ctx == null) return;
        float now = Ctx.Now;
        float v;
        if (now <= counterUntil && now >= guardBreakReadyAt && HasSpecial(EssenceSpecial.GuardBreakOnCounter, out v)
            && info.enemy != null && info.enemy.Defense != null && info.enemy.Defense.HasGuard && !info.enemy.Defense.IsGuardBroken)
        {
            info.breaksGuard = true;
            guardBreakReadyAt = now + Mathf.Max(1f, v);
            counterUntil = float.NegativeInfinity;
        }
        if (nextHitBalance > 1f)
        {
            if (now <= nextHitUntil) info.stabilityMult *= nextHitBalance;
            nextHitBalance = 1f;
        }
    }

    public override void ModifyAttack(ref PerkAttackInfo info)
    {
        if (!Driver || Ctx == null || nextReach <= 0f) return;
        if (Ctx.Now <= nextReachUntil && !info.dashStrike) info.reachAdd += nextReach;
        nextReach = 0f;
    }

    public override void ModifyControl(ref PerkControlInfo info)
    {
        float v;
        if (!Driver || info.prevented || !info.heavy || !HasSpecial(EssenceSpecial.HeavyControlResist, out v)) return;
        info.duration *= v;
        info.knockback *= v; // alt sinir PerkHooks.ControlFloor01
    }

    /// <summary>V3 P9 I15 Siper ozu (HeavyControlResist): agir cezalandirma kilidine ayni olcude sinirli direnc.</summary>
    public override float PunishResist01(PunishSource source, long rootId)
    {
        float v;
        if (!Driver || !PunishResistMath.IsHeavy(source) || !HasSpecial(EssenceSpecial.HeavyControlResist, out v)) return 0f;
        return Mathf.Clamp01(1f - v);
    }

    public override float EnemyTrackingCut(EnemyBase enemy)
    {
        if (!Driver || enemy == null || Ctx == null) return 0f;
        if (trackingSourceAlive == null) trackingSourceAlive = TrackingSourceAlive;
        return trackingCut.Take(ThreatBridge.EntityId(enemy), Ctx.Now, trackingSourceAlive);
    }

    // ───────────────────────── zaman ─────────────────────────

    public override void Tick(float now, float dt)
    {
        if (!Driver) return;
        EdgeRunState st = State;
        st.pouch.lifetime = PerkRegistry.I14Lifetime;
        st.pouch.SetCapacity(Has("I17") ? 2 : 1);
        st.pouch.Tick(dt, EdgeFx.LiveEnemies() > 0);
        st.feast.duration = PerkRegistry.I18Seconds;
        st.feast.cooldown = PerkRegistry.I18Cooldown;
        if (st.feast.Tick(now) && Ctx != null) EdgeWave.Popup(Ctx.Player, "MELEZ SÖNDÜ", TempoUITheme.TextDim, 4f);
        // Oz sindirildi / suresi doldu / melez bitti: kaynagi giden takip kesintisi kaydi silinir.
        if (trackingCut.Count > 0)
        {
            if (trackingSourceAlive == null) trackingSourceAlive = TrackingSourceAlive;
            trackingCut.Purge(now, trackingSourceAlive);
        }
        ApplyStats(now);

        WriteSlot(slotA, st.pouch, 0);
        WriteSlot(slotB, st.pouch, 1);
        bool feast = st.feast.Active(now);
        feastMeter.fill01 = feast ? st.feast.Left01(now) : (st.pouch.CanMerge ? 1f : 0f);
        feastMeter.name = feast ? "Melez · " + st.feast.Current.name : (st.pouch.CanMerge ? "Melez hazır (basılı tut)" : "Melez");
        feastMeter.highlighted = feast || st.pouch.CanMerge;
    }

    private static void WriteSlot(PerkResourceMeter m, EssencePouch p, int i)
    {
        if (i < p.Count)
        {
            EssencePouch.Slot s = p[i];
            m.name = EssenceTable.NameOf(s.type);
            m.fill01 = p.lifetime > 0f ? Mathf.Clamp01(s.left / p.lifetime) : 0f;
            m.highlighted = true;
        }
        else
        {
            m.name = "Öz (boş)";
            m.fill01 = 0f;
            m.highlighted = false;
        }
    }

    public override void OnRoomStarted()
    {
        if (!Driver) return;
        gate.ResetRoom();
        healBudget.Reset();
        trackingCut.Clear();
        counterUntil = float.NegativeInfinity;
        nextHitBalance = 1f;
        nextReach = 0f;
    }

    // ───────────────────────── elle yetenekler (Form Yetenegi tusu) ─────────────────────────

    /// <summary>I16 Sindirim: en eski ozu tuketir. Basariliysa true.</summary>
    public static bool TryDigest()
    {
        EdgeDevourerPerk d = DriverInstance;
        if (d == null || !Has("I16") || d.Ctx == null || d.Ctx.Player == null) return false;
        float now = CombatCore.Now;
        if (now < d.digestReadyAt) return false;
        EssenceType t = State.pouch.TakeOldest();
        if (t == EssenceType.None) return false;
        d.digestReadyAt = now + PerkRegistry.I16Cooldown;
        d.ApplyBurst(EssenceTable.Get(t), now);
        EdgeWave.Popup(d.Ctx.Player, "SİNDİRİM · " + EssenceTable.NameOf(t).ToUpperInvariant(), new Color(0.95f, 0.4f, 0.5f), 5f);
        return true;
    }

    /// <summary>I18 Tanrilarin Sofrasi: iki farkli ozu melez guce cevirir. Basariliysa true.</summary>
    public static bool TryFeast()
    {
        EdgeDevourerPerk d = DriverInstance;
        if (d == null || !Has("I18") || d.Ctx == null) return false;
        EdgeRunState st = State;
        float now = CombatCore.Now;
        if (!st.pouch.CanMerge || !st.feast.CanStart(now)) return false;
        EssenceType a = st.pouch[0].type, b = st.pouch[1].type;
        if (HybridTable.For(EssenceTable.FamilyOf(a), EssenceTable.FamilyOf(b)) == null) return false;
        st.pouch.TakePair(out a, out b);
        if (!st.feast.TryStart(a, b, now)) return false;
        EdgeWave.Popup(d.Ctx.Player, "MELEZ · " + st.feast.Current.name.ToUpperInvariant(), new Color(1f, 0.4f, 0.55f), 6.5f);
        EdgeFx.Cue(d.Ctx.Player, -7, 0.28f, 3);
        return true;
    }

    private void ApplyBurst(EssenceDef def, float now)
    {
        if (def == null || Ctx == null) return;
        switch (def.burst)
        {
            case EssenceBurst.Ward:
                PerkHooks.Stats.AddTimed(PerkStat.IncomingDamageMult, 1f - def.burstA, now + def.burstB, "I16.ward");
                break;
            case EssenceBurst.Heal:
                if (Ctx.Combat != null && Ctx.Combat.MaxHealth > 0f)
                {
                    float g = healBudget.Grant(def.burstA / Ctx.Combat.MaxHealth);
                    if (g > 0f) Ctx.Combat.Heal(g * Ctx.Combat.MaxHealth);
                }
                if (def.burstB > 1f) { nextHitBalance = def.burstB; nextHitUntil = now + 4f; }
                break;
            case EssenceBurst.RefundDash:
                PerkHooks.RequestCooldownRefund(ActionKind.Dash, def.burstA);
                break;
            case EssenceBurst.RefundParry:
                PerkHooks.RequestCooldownRefund(ActionKind.Parry, def.burstA);
                break;
            case EssenceBurst.Pulse:
                if (Ctx.Player != null)
                    EdgeWave.Pulse(Ctx.Player.transform.position, def.burstC, def.burstA, def.burstB, null, Ctx.Player, new Color(0.95f, 0.35f, 0.5f));
                break;
            case EssenceBurst.TempoHold:
                if (TempoManager.Instance != null) TempoManager.Instance.FreezeDecay(def.burstA);
                break;
            case EssenceBurst.NextHitBalance:
                nextHitBalance = def.burstA;
                nextHitUntil = now + 4f;
                break;
            case EssenceBurst.Haste:
                PerkHooks.Stats.AddTimed(PerkStat.MoveSpeedMult, def.burstA, now + def.burstB, "I16.haste");
                break;
            case EssenceBurst.Reach:
                nextReach = def.burstA;
                nextReachUntil = now + 4f;
                break;
        }
    }
}
