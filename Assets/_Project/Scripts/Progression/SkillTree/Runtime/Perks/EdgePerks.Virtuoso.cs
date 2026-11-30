using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Virtuoz uzmanlasmasi (C22-C26) ortak davranisi. Her perk ayri ornek olusturur; Akis durumu tektir ve yalniz ilk acik
/// ornek (surucu) olgulari isler. Parcalar perk'e gore acilir:
///  C22 Legato: Akis yiginlari butun eylemlerin gecis esiklerini erkene ceker (RecoveryWindowShiftAdd, alt sinirlar korunur).
///  C23 Staccato: saldirinin gercek isabetinden sonra Dash/Parry gecisi erken acilir (etkin evre bitmeden asla).
///  C24 Crescendo: yeni ve farkli eylem Akis suresini uzatir; tekrar uzatmaz.
///  C25 Fermata: bilincli Es penceresinde Akis ve Tempo kaybi sinirli sure durur.
///  C26 Kesintisiz Icra: tam Akis'ta kisa ustalik hali (daha derin Staccato); yalniz yeni eylemlerle uzar.
/// Akis yalniz birincil, gercek tehdide bagli basarilardan dogar; perk ciktilari onu besleyemez.
/// </summary>
public sealed class EdgeVirtuosoPerk : PerkBehaviour
{
    private static readonly FlowMeter flow = new FlowMeter();
    private static readonly StaccatoRule staccato = new StaccatoRule();
    private static readonly FermataRule fermata = new FermataRule();
    private static readonly List<EdgeVirtuosoPerk> live = new List<EdgeVirtuosoPerk>();
    private static readonly PerkResourceMeter meter = new PerkResourceMeter { perkId = "C22", name = "Akış", color = TempoUITheme.Cyan };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        live.Clear();
        flow.Reset();
        staccato.Reset();
        fermata.Reset();
    }

    private bool Driver { get { return live.Count > 0 && live[0] == this; } }
    private static bool Has(string id) { return PerkHooks.IsActive(id); }

    private ComboPatternTracker tracker;

    protected override void OnEnable()
    {
        if (!live.Contains(this)) live.Add(this);
        Configure();
        if (Driver)
        {
            tracker = EdgeFx.Tracker(Ctx);
            if (!PerkHooks.ResourceMeters.Contains(meter)) PerkHooks.ResourceMeters.Add(meter);
        }
    }

    protected override void OnDisable()
    {
        live.Remove(this);
        tracker = null;
        if (live.Count == 0)
        {
            PerkHooks.ResourceMeters.Remove(meter);
            flow.Reset();
            fermata.Reset();
        }
    }

    private static void Configure()
    {
        flow.maxStacks = PerkRegistry.C22MaxFlow;
        flow.baseDuration = PerkRegistry.C22FlowSeconds;
        flow.perStackShift01 = PerkRegistry.C22ShiftPerStack;
        flow.extendOnNovel = Has("C24");
        flow.novelExtension = PerkRegistry.C24Extension;
        flow.maxRemaining = PerkRegistry.C24MaxRemaining;
        flow.masteryEnabled = Has("C26");
        flow.masteryDuration = PerkRegistry.C26Seconds;
        flow.masteryExtension = PerkRegistry.C26Extension;
        flow.masteryMaxTotal = PerkRegistry.C26MaxTotal;
        flow.masteryLockout = PerkRegistry.C26Lockout;
        staccato.shift01 = PerkRegistry.C23Shift;
        staccato.masteryShift01 = PerkRegistry.C26Shift;
        fermata.maxSeconds = PerkRegistry.C25MaxSeconds;
        fermata.cooldown = PerkRegistry.C25Cooldown;
    }

    public override void OnFact(CombatFact fact)
    {
        if (!Driver || !fact.IsPrimary || Ctx == null) return;
        float now = fact.time;
        switch (fact.kind)
        {
            case CombatFactKind.DamageTaken: flow.Hurt(false, now); return;
            case CombatFactKind.HeavyDamageTaken: flow.Hurt(true, now); return;
            case CombatFactKind.AttackWhiffed:
            case CombatFactKind.ParryFailed:
            case CombatFactKind.DodgeFailed:
            case CombatFactKind.ClashLost:
            case CombatFactKind.BloodAcceptFailed:
            // V3 hata olgulari ayni aileden: akisi bozar, odul vermez.
            case CombatFactKind.ParryWhiffed:
            case CombatFactKind.ParryWrongDirection:
            case CombatFactKind.ClashCrushed:
            case CombatFactKind.PlayerGuardBroken:
            case CombatFactKind.AttackBlocked:
            case CombatFactKind.AttackParriedByEnemy:
            case CombatFactKind.AttackPerfectParriedByEnemy:
                flow.Whiff(now);
                return;
            case CombatFactKind.Guarded:
                return; // Gard akis eylemi degil (odulsuz guvenlik)
            case CombatFactKind.AccentLanded:
                return; // vurgu, isabet olgusunda (IsAccentAttack) sayilir: bir savurus iki eylem yazamaz
        }

        if (fact.quality == ThreatQuality.None) return;
        FlowAction a = FlowMeter.ActionOf(fact.kind);
        if (a == FlowAction.None) return;

        if (fact.kind == CombatFactKind.HitLanded)
        {
            if (fact.magnitude <= 0f || Ctx.Combat == null || fact.rootId == 0 || fact.rootId != Ctx.Combat.CurrentAttackRoot) return;
            if (!CombatCore.Facts.TryConsume(fact.rootId, "edgeFlow")) return; // saldiri basina bir eylem
            if (Ctx.Combat.IsAccentAttack) a = FlowAction.Accent;

            // Staccato: hasar evresi tamamlaninca (etkin evrede gecis yoktur) Dash/Parry gecisi erken acilir.
            bool mastery = flow.MasteryActive;
            if (Has("C23") || mastery)
            {
                float shift = staccato.ShiftFor(fact.rootId, mastery);
                if (shift != 0f) CombatCore.Actions.ShiftWindows(ActionKind.Attack, 0f, shift);
            }
        }

        FlowPush r = flow.Push(a, now);
        if (r.masteryStarted && Ctx.Player != null && DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(Ctx.Player.transform.position + Vector3.up * 1.4f, "KESİNTİSİZ İCRA", TempoUITheme.Cyan, 5f);
    }

    public override void Tick(float now, float dt)
    {
        if (!Driver) return;
        if (Has("C25") && tracker != null)
        {
            if (fermata.Tick(tracker.IsRestWindowOpen, now, dt))
            {
                flow.Pause(dt, now);
                if (TempoManager.Instance != null) TempoManager.Instance.FreezeDecay(0.1f);
            }
        }
        flow.Tick(now);

        if (Has("C22") && flow.Stacks > 0)
        {
            float shift = flow.MasteryActive ? -PerkRegistry.C22ShiftPerStack * PerkRegistry.C22MaxFlow : flow.WindowShift01;
            PerkHooks.Stats.AddTimed(PerkStat.RecoveryWindowShiftAdd, shift, now + 0.25f, "C22");
        }

        meter.fill01 = flow.Fill01;
        meter.highlighted = flow.MasteryActive;
        meter.name = flow.MasteryActive ? "Akış · Kesintisiz İcra" : "Akış";
    }

    public override void OnRoomStarted()
    {
        if (!Driver) return;
        flow.Reset();
        staccato.Reset();
        fermata.Reset();
    }
}
