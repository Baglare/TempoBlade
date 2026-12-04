using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ors Parcasi (mini boss; Docs/design/yazi-masasi-2.md 3.1, kullanici onayli 2026-12-05) profilin AnvilVolley hamlesiyle
/// calisir. Kurallar saf AnvilTally'de; burada yalniz baglama:
///  - Sayac: oyuncunun (ve 3C'de yoldaslarin) Ors'e inen her saldirisi (MultiHit'in yalniz ilk vurusu) sayilir; kombo
///    bitince (kombo sayaci sifirlaninca) ya da 1 sn vurus gelmezse kapanir ve darbe plani olur.
///  - Geri verme: "anvil" bas hamlesi (cekic kalkar) ve plandaki her darbe bir zincir adimi; adimin uyarisi planin araligi
///    (ForcedNextMove), adil taban AttackDefinition/CombatRules'tan yine uygulanir.
///  - Sendeleme: zincirdeki butun Parry'lenebilir darbeler Perfect Parry'lendiyse ve kizil darbe inmediyse Ors sendeler
///    (AnvilStaggerSeconds); sonraki kombonun ilk iki isabeti sayilmaz.
///  - Ors aktif savunma yapmaz (vurulmayi sayar): ActiveDefenseLocked.
/// Yoldas (3C): AnvilNoteHit(kaynak, agir) ile isabet bildirilir; planin hedefi AnvilTarget (son vuranin varlik kimligi).
/// </summary>
public partial class EnemyBoss
{
    /// <summary>Sendeleme suresi (sn): tam Perfect zincirin odulu.</summary>
    public const float AnvilStaggerSeconds = 1.6f;

    /// <summary>Olcum ve test (olay aninda): sayac (boss, sayilan, sayildi mi, an).</summary>
    public static event Action<EnemyBoss, int, bool, float> OnAnvilHit;
    /// <summary>Plan kuruldu (boss, plan, hedef varlik kimligi).</summary>
    public static event Action<EnemyBoss, IReadOnlyList<AnvilTally.Blow>, int> OnAnvilPlanned;
    /// <summary>Bir darbe bitti (boss, sira, sonuc, kizil mi, uygulanan uyari).</summary>
    public static event Action<EnemyBoss, int, ThreatOutcome, bool, float> OnAnvilBlow;
    /// <summary>Zincir bitti (boss, sendeledi mi, parry'lenebilir darbe, perfect sayisi, kizil indi mi).</summary>
    public static event Action<EnemyBoss, bool, int, int, bool> OnAnvilVolleyEnd;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void AnvilResetStatics()
    {
        OnAnvilHit = null;
        OnAnvilPlanned = null;
        OnAnvilBlow = null;
        OnAnvilVolleyEnd = null;
    }

    private AnvilTally anvil;
    private PlayerCombat anvilCombat;
    private bool anvilVolley;
    private bool anvilStaggerPending;
    private int anvilParryable, anvilPerfect, anvilBlowIndex;
    private bool anvilCrimsonLanded;
    private float anvilBlowWindup;

    /// <summary>Ors sayaci (Ors profili degilse null).</summary>
    public AnvilTally Anvil => anvil;
    public bool AnvilVolleyActive => anvilVolley;
    public bool AnvilPhase2 => IsLaterPhase;
    /// <summary>Planin hedefi: son vuranin varlik kimligi (3C yoldas baglar; simdilik hep oyuncu).</summary>
    public int AnvilTarget => anvil != null ? anvil.PlanTarget : 0;

    private bool AnvilBody => anvil != null;

    private void AnvilStart()
    {
        if (anvil != null || !ProfileHas(BossMoveType.AnvilVolley)) return;
        anvil = new AnvilTally();
        if (GetComponent<AnvilHeart>() == null) gameObject.AddComponent<AnvilHeart>();
        AnvilBind();
    }

    private void AnvilBind()
    {
        if (anvil == null || PlayerCbt == anvilCombat) return;
        AnvilUnbind();
        anvilCombat = PlayerCbt;
        if (anvilCombat == null) return;
        anvilCombat.OnAttackHit += AnvilOnPlayerHit;
        anvilCombat.OnComboChanged += AnvilOnComboChanged;
    }

    private void AnvilUnbind()
    {
        if (anvilCombat == null) return;
        anvilCombat.OnAttackHit -= AnvilOnPlayerHit;
        anvilCombat.OnComboChanged -= AnvilOnComboChanged;
        anvilCombat = null;
    }

    private void AnvilOnPlayerHit(PlayerAttackHitFeedbackData d)
    {
        if (d.enemy != this || d.hitIndex != 0) return;
        AnvilNoteHit(d.attacker != null ? ThreatBridge.EntityId(d.attacker) : ThreatBridge.EntityId(anvilCombat), d.isHeavyHit);
    }

    private void AnvilOnComboChanged(int index, int length)
    {
        if (index != 0 || anvil == null || dead) return;
        if (anvil.ComboEnded(Time.time, IsLaterPhase, CombatRules.Asset.minWindup, CombatRules.Asset.minHeavyWindup))
            OnAnvilPlanned?.Invoke(this, anvil.Plan, anvil.PlanTarget);
    }

    /// <summary>Ors'e inen isabet (oyuncu ya da yoldas; 3C). Sayildiysa true.</summary>
    public bool AnvilNoteHit(int source, bool heavy)
    {
        if (anvil == null || dead || IsInScriptedPause) return false;
        bool counted = anvil.Note(Time.time, heavy, source);
        OnAnvilHit?.Invoke(this, anvil.Count, counted, Time.time);
        return counted;
    }

    /// <summary>Kare basi (EnemyBoss.Update): bosta kapanis, bekleyen sendeleme, kopmus zincir temizligi.</summary>
    private void AnvilTick()
    {
        if (anvil == null || dead) return;
        AnvilBind();
        float now = Time.time;
        if (anvil.ShouldClose(now))
        {
            anvil.Close(IsLaterPhase, CombatRules.Asset.minWindup, CombatRules.Asset.minHeavyWindup);
            OnAnvilPlanned?.Invoke(this, anvil.Plan, anvil.PlanTarget);
        }
        EnemyBrainState s = BrainState;
        bool free = s == EnemyBrainState.Observe || s == EnemyBrainState.Position;
        if (anvilStaggerPending && free && !IsInScriptedPause)
        {
            anvilStaggerPending = false;
            Stun(AnvilStaggerSeconds);
        }
        // Dizi disaridan temizlendiyse (cifte kirilma, faz gecisi) zincir sonucsuz biter.
        if (anvilVolley && sequence.Count == 0 && (CurrentMove == null || !EnemyMoveLibrary.StripSuffix(CurrentMove.id).StartsWith("anvil")))
            AnvilVolleyEnd(false);
    }

    private void AnvilStop()
    {
        AnvilUnbind();
    }

    private static string AnvilBlowId(AnvilTally.Blow b, string sfx)
    {
        return (b.crimson ? "anvil_crimson" : b.heavy ? "anvil_heavy" : "anvil_next") + sfx;
    }

    /// <summary>CanUseMove: geri verme yalniz kapanmis plan varken ve zincir surmuyorken.</summary>
    private bool AnvilReady() => anvil != null && anvil.HasPlan && !anvilVolley;

    /// <summary>BuildSequenceFor("anvil"): plandaki darbeler oyuncunun araliklariyla siraya girer.</summary>
    private void AnvilBuildSequence(string sfx)
    {
        if (anvil == null || !anvil.HasPlan) return;
        anvilVolley = true;
        anvilParryable = 0;
        anvilPerfect = 0;
        anvilBlowIndex = 0;
        anvilCrimsonLanded = false;
        IReadOnlyList<AnvilTally.Blow> plan = anvil.Plan;
        for (int i = 0; i < plan.Count; i++) Enqueue(AnvilBlowId(plan[i], sfx), plan[i].windup);
    }

    private void AnvilCollectSteps(List<StrikeStep> into, string sfx)
    {
        if (anvil == null) return;
        IReadOnlyList<AnvilTally.Blow> plan = anvil.Plan;
        for (int i = 0; i < plan.Count; i++) AddStrikeStep(into, AnvilBlowId(plan[i], sfx), plan[i].windup, 0f);
    }

    /// <summary>OnMovePrepare: darbenin uygulanan uyarisi (olcum).</summary>
    private void AnvilBlowPrepared(AttackDefinition move, float windup)
    {
        if (anvilVolley && move != null && EnemyMoveLibrary.StripSuffix(move.id).StartsWith("anvil_")) anvilBlowWindup = windup;
    }

    /// <summary>OnMoveFinished: darbenin sonucu tehdit defterinden; son darbede zincir sonucu.</summary>
    private void AnvilBlowFinished(AttackDefinition move)
    {
        if (!anvilVolley || move == null) return;
        string key = EnemyMoveLibrary.StripSuffix(move.id);
        bool crimson = key == "anvil_crimson";
        if (!crimson && key != "anvil_next" && key != "anvil_heavy") return;
        ThreatRecord rec = stepThreat != 0 ? CombatCore.Threats.Get(stepThreat) : null;
        ThreatOutcome outcome = rec != null ? rec.outcome : ThreatOutcome.Pending;
        if (crimson) anvilCrimsonLanded = outcome == ThreatOutcome.Hit;
        else
        {
            anvilParryable++;
            if (outcome == ThreatOutcome.PerfectParried) anvilPerfect++;
        }
        OnAnvilBlow?.Invoke(this, anvilBlowIndex, outcome, crimson, anvilBlowWindup);
        anvilBlowIndex++;
        if (sequence.Count == 0) AnvilVolleyEnd(true);
    }

    private void AnvilVolleyEnd(bool completed)
    {
        if (!anvilVolley) return;
        anvilVolley = false;
        anvil.ClearPlan();
        bool staggers = completed && AnvilTally.StaggersAfter(anvilParryable, anvilPerfect, anvilCrimsonLanded);
        if (staggers)
        {
            anvil.Stagger();
            anvilStaggerPending = true;
            Tell("ÖRS SARSILDI");
        }
        OnAnvilVolleyEnd?.Invoke(this, staggers, anvilParryable, anvilPerfect, anvilCrimsonLanded);
    }

    /// <summary>OnMoveInterrupted: kesilen zincir sendeletmez; plan duser (sayac yeniden toplanir).</summary>
    private void AnvilInterrupted()
    {
        if (anvilVolley) AnvilVolleyEnd(false);
    }
}
