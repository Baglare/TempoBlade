using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dikilitas kiti (K20): rakibin saldirisini yenen buyuk kilic.
///  - Akort "Hukum": kazanilan Clash (ya da Ezici zafer) bir hukum kurar; o anda suren saldiridan SONRA baslayan ilk
///    saldiri hukmu tasir. Tasiyan saldirinin gercek isabetleri (en cok N rakip) ek ikincil hasar alir; saldiri iskalarsa
///    hukum yanar.
///  - Ses "Sarsilmaz": yuksek Tempoda hukumlu isabet dengeye ikincil baski (kirmaz) ve agir vurusta daha guclu hukum.
///  - Aktif "Gok Yarigi": taahhutlu hazirliktan sonra genis yay; bekleyen hukmu yutar.
///  - Aclik "Boyun Egmez": ardisik kazanilan Clash zinciri; aciksa hukum guclu ve saldirilarin toparlanmasi kisalir
///    (S11; eski "bir iskayi affeder" yorumu kaldirildi). Zincir Clash kaybi, hasar ya da pencere asimiyla kopar.
/// Butun hasar Hurt ile (ikincil, oyuncuya ait). Kosullar yalniz birincil olgulardan ve gercek isabetten okunur.
/// </summary>
public sealed class DikilitasKit : WeaponKitBehaviour
{
    private readonly DikilitasVerdict verdict = new DikilitasVerdict();
    private readonly DikilitasClashChain chain = new DikilitasClashChain();
    private readonly HashSet<EnemyBase> verdictTargets = new HashSet<EnemyBase>();
    private readonly List<EnemyBase> work = new List<EnemyBase>();

    private int lastStartedAttackId = -1;
    private bool mythicActive;
    private bool hukumdarUsed;
    private bool abilityPending;
    private Vector2 abilityDir = Vector2.right;

    public override string KitId => WeaponKitCatalog.Dikilitas;

    // ───────────────────────── test erisimi (Play Mode denetimleri; Editor derlemesi internal goremez) ─────────────────────────
    /// <summary>Test: su an kurulu Dikilitas kiti (yoksa null).</summary>
    public static DikilitasKit TestActive { get; private set; }
    public bool TestVerdictArmed => verdict.Armed;
    public int TestVerdictBoundAttack => verdict.BoundAttackId;
    public float TestVerdictPower => verdict.Power;
    public int TestChain => chain.Count;
    public bool TestMythicActive => mythicActive;
    public bool TestAbilityPending => abilityPending;
    public int TestDealtCount { get; private set; }
    public float TestDealtTotal { get; private set; }
    public float TestLastDealt { get; private set; }
    public float TestLastStability { get; private set; }
    public void TestResetCounters() { TestDealtCount = 0; TestDealtTotal = 0f; TestLastDealt = 0f; TestLastStability = 0f; }

    private bool SesOn => layers.ses && TierIndex >= Mathf.RoundToInt(P("ses_min_tier"));

    protected override void OnInitialized()
    {
        TestActive = this;
        RefreshStatus();
    }

    protected override void OnLayersChanged(KitLayers old)
    {
        if (!layers.akort) { verdict.Clear(); chain.Break(); verdictTargets.Clear(); }
        if (!layers.ability && abilityPending) { CancelPending(); abilityPending = false; }
        UpdateMythic();
        RefreshStatus();
    }

    // ───────────────────────── olgular ─────────────────────────
    public override void HandleFact(CombatFact fact)
    {
        if (!layers.akort) return;
        float now = Time.time;
        switch (fact.kind)
        {
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm:
                if (!Once(fact.rootId, "clash")) return;
                chain.RegisterWin(now, P("mythic_chain_window"));
                UpdateMythic();
                Offer(fact.kind == CombatFactKind.ClashOverwhelm ? P("hukum_overwhelm_power") : 1f, now, "HÜKÜM");
                RefreshStatus();
                break;
            case CombatFactKind.PerfectParry:
                if (OathIs(DikilitasKitDef.OathParry) && Once(fact.rootId, "goguste"))
                    Offer(P("oath_parry_power"), now, "GÖĞÜS GEREN");
                break;
            case CombatFactKind.PatternCompleted:
                if (OathIs(DikilitasKitDef.OathCadence) && Once(fact.rootId, "ferman"))
                    Offer(P("oath_ferman_power"), now, "FERMAN");
                break;
            case CombatFactKind.ClashLost:
            case CombatFactKind.ClashCrushed:
            case CombatFactKind.DamageTaken:
            case CombatFactKind.HeavyDamageTaken:
                if (chain.Break()) { UpdateMythic(); RefreshStatus(); }
                break;
        }
    }

    private void Offer(float power, float now, string label)
    {
        if (!verdict.Offer(lastStartedAttackId, power, now, P("hukum_window"))) return;
        Say(label, KitFx.Cyan, 1.6f);
        KitFx.PlayNote(5, 0.3f);
        RefreshStatus();
    }

    // ───────────────────────── saldiri ─────────────────────────
    public override void HandleAttackStarted(PlayerAttackFeedbackData d)
    {
        lastStartedAttackId = Mathf.Max(lastStartedAttackId, d.attackId);
        if (!layers.akort) return;
        if (verdict.OnAttackStarted(d.attackId, Time.time))
        {
            verdictTargets.Clear();
            hukumdarUsed = false;
            RefreshStatus();
        }
    }

    public override void HandleAttackHit(PlayerAttackHitFeedbackData d)
    {
        if (!layers.akort || d.enemy == null || d.enemy.IsDying || !verdict.AppliesTo(d.attackId)) return;
        if (verdictTargets.Contains(d.enemy)) return;
        if (verdictTargets.Count >= Mathf.RoundToInt(P("hukum_max_targets"))) return;
        long root = AttackRoot();
        if (!Once(root, "hukum:" + ThreatBridge.EntityId(d.enemy))) return;
        verdictTargets.Add(d.enemy);

        bool ses = SesOn;
        float mult = (mythicActive ? P("mythic_power") : 1f) * (ses && d.isHeavyHit ? P("ses_heavy_mult") : 1f);
        float bonus = DikilitasRules.VerdictBonus(BaseHit, P("hukum_damage"), verdict.Power, mult);
        float stability = ses ? Mathf.Max(0f, d.healthDamage) * P("ses_stability") : 0f;
        Vector2 target = d.enemy.transform.position;
        Vector2 dir = target - PlayerPos;
        if (dir.sqrMagnitude < 0.0001f) dir = Aim;
        dir.Normalize();
        Deal(d.enemy, bonus, stability);
        KitArcFlash.Spawn(fxRoot, target - dir * 0.4f, dir, 0.9f, 70f, KitFx.Cyan, 0.22f, 0.9f);

        // Hukumdar: en yuksek Tempoda hukum hedefin ardindaki cizgiye tasinir (saldiri basina bir kez).
        if (OathIs(DikilitasKitDef.OathOverdrive) && !hukumdarUsed && TierIndex >= Mathf.RoundToInt(P("oath_hukumdar_tier"))
            && Once(root, "hukumdar"))
        {
            hukumdarUsed = true;
            work.Clear();
            work.AddRange(InLine(target, dir, P("oath_hukumdar_length"), P("oath_hukumdar_width"), d.enemy));
            SortByDistance(work, target);
            int max = Mathf.RoundToInt(P("oath_hukumdar_max"));
            float share = bonus * P("oath_hukumdar_share");
            for (int i = 0; i < work.Count && i < max; i++) Deal(work[i], share, 0f);
            if (work.Count > 0) Say("HÜKÜMDAR", KitFx.Violet, 1.9f);
        }
    }

    public override void HandleSwingFinished(PlayerSwingResult r)
    {
        if (!layers.akort) return;
        DikilitasVerdictSwing s = verdict.OnSwingFinished(r.attackId, r.anyHit);
        if (s == DikilitasVerdictSwing.None) return;
        if (s == DikilitasVerdictSwing.Lost) Say("HÜKÜM YANDI", KitFx.Violet, 1.5f);
        verdictTargets.Clear();
        RefreshStatus();
    }

    /// <summary>S11 Boyun Egmez: zincir acikken her saldirinin toparlanmasi kisalir (agir ya da hafif).</summary>
    public override float AttackRecoveryMultiplier(float now, bool heavyStep)
    {
        if (chain.Expire(now, P("mythic_chain_window"))) { UpdateMythic(); RefreshStatus(); }
        return DikilitasRules.RecoveryMultiplier(mythicActive, P("mythic_recovery_mult"));
    }

    public override void Tick(float now)
    {
        bool changed = false;
        if (verdict.Expire(now, P("hukum_bound_max"))) changed = true;
        if (chain.Expire(now, P("mythic_chain_window"))) { UpdateMythic(); changed = true; }
        if (changed) RefreshStatus();
    }

    // ───────────────────────── aktif: Gok Yarigi ─────────────────────────
    public override bool TryActivateAbility(float now)
    {
        if (!layers.ability || abilityPending || !PlayerAlive) return false;
        Vector2 dir = Aim;
        if (InCone(PlayerPos, dir, P("gok_range"), P("gok_arc")).Count == 0) return false;
        abilityPending = true;
        abilityDir = dir;
        float windup = P("gok_windup");
        KitArcFlash.Spawn(fxRoot, PlayerPos, dir, P("gok_range"), P("gok_arc"), KitFx.Violet, windup, 0.35f);
        Say("GÖK YARIĞI", KitFx.Violet, 1.7f);
        Schedule(windup, ReleaseRift, cancelOnDodge: true, cancelOnHurt: true);
        RefreshStatus();
        return true;
    }

    private void ReleaseRift()
    {
        abilityPending = false;
        float power = verdict.Armed ? verdict.Take() : 0f;
        float mult = power > 0f ? P("gok_verdict_mult") * power : 1f;
        Vector2 origin = PlayerPos;
        work.Clear();
        work.AddRange(InCone(origin, abilityDir, P("gok_range"), P("gok_arc")));
        SortByDistance(work, origin);
        int max = Mathf.RoundToInt(P("gok_max_targets"));
        float damage = BaseHit * P("gok_damage") * mult;
        for (int i = 0; i < work.Count && i < max; i++) Deal(work[i], damage, 0f);
        KitArcFlash.Spawn(fxRoot, origin, abilityDir, P("gok_range"), P("gok_arc"), KitFx.Cyan, 0.3f, 1f);
        KitFx.PlayNote(0, 0.4f);
        if (power > 0f) Say("HÜKÜM İNDİ", KitFx.Cyan, 1.9f);
        RefreshStatus();
    }

    protected override void OnPendingCancelled()
    {
        if (!abilityPending) return;
        abilityPending = false;
        Say("YARIK DÜŞTÜ", KitFx.Violet, 1.5f);
        RefreshStatus();
    }

    // ───────────────────────── yardimcilar ─────────────────────────
    private long AttackRoot()
    {
        if (combat == null) return 0;
        long r = combat.CurrentAttackRoot;
        return r != 0 ? r : combat.LiveAttackRoot;
    }

    private void Deal(EnemyBase e, float health, float stability)
    {
        if (!Hurt(e, health, stability)) return;
        TestDealtCount++;
        TestDealtTotal += health;
        TestLastDealt = health;
        TestLastStability = stability;
    }

    private static void SortByDistance(List<EnemyBase> list, Vector2 from)
    {
        list.Sort((a, b) => ((Vector2)a.transform.position - from).sqrMagnitude.CompareTo(((Vector2)b.transform.position - from).sqrMagnitude));
    }

    private void UpdateMythic()
    {
        bool want = DikilitasRules.MythicOn(layers.mythic, chain.Count, Mathf.RoundToInt(P("mythic_chain")));
        if (want == mythicActive) return;
        mythicActive = want;
        if (PlayerObject != null) Say(want ? "BOYUN EĞMEZ" : "ZİNCİR KOPTU", want ? KitFx.Violet : KitFx.Cyan, 1.9f);
    }

    private void RefreshStatus()
    {
        string s = string.Empty;
        if (layers.akort)
        {
            if (verdict.Bound) s = "Hüküm taşınıyor";
            else if (verdict.Armed) s = "Hüküm hazır";
            else s = "Hüküm";
        }
        if (mythicActive) s += " · Boyun Eğmez ×" + chain.Count;
        if (abilityPending) s += " · Gök Yarığı";
        SetStatus(s);
    }

    public override void Dispose()
    {
        verdict.Clear();
        chain.Break();
        verdictTargets.Clear();
        work.Clear();
        mythicActive = false;
        abilityPending = false;
        if (TestActive == this) TestActive = null;
    }
}
