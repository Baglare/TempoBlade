using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dogum Pencesi kiti ("dogum_pencesi", Iblis Eli): yakin baski, denge hasari, forma gore bicim degistiren pence.
/// Kanin Cagrisi (Nadir) / Tasan Doga (Destansi) / Yemin + Koparis (Efsanevi) / Dogum Hakki (Mitik).
/// Form mevcut kaynaktan okunur (HeroFormState.Current); yeni form mekanigi yok. Form oncesi, Insan ve Iblis formunda
/// kit tam calisir; fark geometri (Tasan Doga yayi) ve Koparis bicimidir (Insan odak, Iblis ikincil alan).
/// Butun ek hasar ikincildir (Hurt); kit Tempo vermez. Iska yalniz AttackWhiffed olgusudur.
/// </summary>
public sealed class DogumPencesiKit : WeaponKitBehaviour
{
    private readonly DogumPencesiBloodChain chain = new DogumPencesiBloodChain();
    private readonly DogumPencesiTierHold hold = new DogumPencesiTierHold();
    private readonly HashSet<EnemyBase> paidThisAttack = new HashSet<EnemyBase>();
    private readonly List<EnemyBase> scratch = new List<EnemyBase>();

    private int measuredAttackId = -1;
    private int tasanAttackId = -1;
    private float dashArmedUntil = float.NegativeInfinity;
    private float demonArmedUntil = float.NegativeInfinity;
    private bool mythicActive;

    public override string KitId => WeaponKitCatalog.DogumPencesi;

    // ───────── test okumalari (Play Mode denetimi; oynanis bunlara bagli degil) ─────────
    public int TestChain => chain.Chain;
    public bool TestMythicActive => mythicActive;
    public bool TestDashArmed => Time.time < dashArmedUntil;
    public bool TestDemonArmed => Time.time < demonArmedUntil;
    public int TestSesCount { get; private set; }
    public float TestLastSesArc { get; private set; }
    public float TestLastKoparisMult { get; private set; }
    public int TestLastSplashHits { get; private set; }
    public int TestKoparisFired { get; private set; }
    public int TestKoparisMissed { get; private set; }
    public int TestKoparisCancelled { get; private set; }
    public int TestDemonReturns { get; private set; }
    public bool TestDisposed { get; private set; }

    /// <summary>Kahraman formunun kural karsiligi (mevcut tek kaynak: HeroFormState).</summary>
    public static DogumPencesiForm CurrentForm()
    {
        switch (HeroFormState.Current)
        {
            case TempoBladeForm.Human: return DogumPencesiForm.Insan;
            case TempoBladeForm.Demon: return DogumPencesiForm.Iblis;
            default: return DogumPencesiForm.Oncesi;
        }
    }

    private int ChainCap => Mathf.RoundToInt(mythicActive ? P("mythic_max_chain") : P("akort_max_chain"));

    protected override void OnInitialized()
    {
        RefreshStatus();
    }

    protected override void OnLayersChanged(KitLayers old)
    {
        if (!layers.akort) chain.Consume();
        if (!layers.mythic) hold.Reset();
        if (!OathIs(DogumPencesiKitDef.OathDash)) dashArmedUntil = float.NegativeInfinity;
        if (!OathIs(DogumPencesiKitDef.OathDemon)) demonArmedUntil = float.NegativeInfinity;
        UpdateMythic();
        RefreshStatus();
    }

    // ================================================================ Kanin Cagrisi
    public override void HandleAttackHit(PlayerAttackHitFeedbackData d)
    {
        if (!layers.akort || d.enemy == null || d.healthDamage <= 0f) return;
        float now = Time.time;
        float dist = ((Vector2)d.hitPoint - PlayerPos).magnitude;
        bool close = dist <= P("akort_close_range");
        long root = combat != null ? combat.CurrentAttackRoot : 0;

        if (d.attackId != measuredAttackId)
        {
            // Saldirinin ilk gercek isabeti zinciri buyutur (MultiHit tikleri ve ikinci hedef sayilmaz).
            measuredAttackId = d.attackId;
            paidThisAttack.Clear();
            if (close)
            {
                int bonus = 0;
                if (OathIs(DogumPencesiKitDef.OathDash) && now < dashArmedUntil)
                {
                    bonus = Mathf.RoundToInt(P("oath_dash_steps"));
                    dashArmedUntil = float.NegativeInfinity;
                    Say("SIÇRAYIŞ", KitFx.Cyan, 1.8f, 5.5f);
                }
                int c = chain.RegisterHit(now, P("akort_window"), ChainCap, bonus);
                KitFx.PlayNote(9 + c * 2, 0.24f);
                if (c >= 2) Say("KAN ×" + c, KitFx.Violet, 1.4f, 5f);
            }
            // Kanla Karsilik: Iblis formunda Kanli Kabul'den sonraki ilk isabet.
            if (OathIs(DogumPencesiKitDef.OathDemon) && now < demonArmedUntil && CurrentForm() == DogumPencesiForm.Iblis
                && Once(root, "kanla_karsilik"))
            {
                demonArmedUntil = float.NegativeInfinity;
                if (Hurt(d.enemy, BaseHit * P("oath_demon_return"))) TestDemonReturns++;
                Say("KANLA KARŞILIK", KitFx.Violet, 1.9f, 6f);
            }
            RefreshStatus();
        }

        if (paidThisAttack.Add(d.enemy))
        {
            if (close && chain.Chain > 0)
                Hurt(d.enemy, 0f, d.healthDamage * P("akort_stability_per_step") * chain.Chain, false);
            if (mythicActive)
                Hurt(d.enemy, d.healthDamage * P("mythic_bonus"));
        }

        TryTasan(d, root);
    }

    /// <summary>Tasan Doga: astral pence uzantisi (saldiri basina bir); yayi forma gore.</summary>
    private void TryTasan(PlayerAttackHitFeedbackData d, long root)
    {
        if (!layers.ses || d.attackId == tasanAttackId) return;
        if (TierIndex < Mathf.RoundToInt(P("ses_min_tier")) || chain.Chain < Mathf.RoundToInt(P("ses_min_chain"))) return;
        if (!Once(root, "tasan")) return;
        tasanAttackId = d.attackId;

        float arc = DogumPencesiKitRules.SesArc(CurrentForm(), OathIs(DogumPencesiKitDef.OathDemon),
            P("ses_arc_human"), P("ses_arc_partial"), P("ses_arc_demon"));
        Vector2 origin = PlayerPos;
        Vector2 dir = d.direction.sqrMagnitude > 0.0001f ? d.direction.normalized : Aim;
        float reach = P("ses_reach");
        float damage = d.healthDamage * P("ses_damage");
        scratch.Clear();
        scratch.AddRange(InCone(origin, dir, reach, arc, d.enemy));
        for (int i = 0; i < scratch.Count; i++) Hurt(scratch[i], damage);
        TestSesCount++;
        TestLastSesArc = arc;
        KitArcFlash.Spawn(fxRoot, origin, dir, reach, arc, KitFx.Violet, 0.24f, 0.8f);
    }

    public override void HandleFact(CombatFact fact)
    {
        float now = Time.time;
        switch (fact.kind)
        {
            case CombatFactKind.AttackWhiffed:
                if (!layers.akort || chain.Chain == 0) break;
                bool soften = OathIs(DogumPencesiKitDef.OathOverdrive) && TierIndex >= Mathf.RoundToInt(P("oath_overdrive_tier"));
                chain.RegisterWhiff(soften, Mathf.RoundToInt(P("oath_overdrive_loss")));
                RefreshStatus();
                break;
            case CombatFactKind.Dodge:
            case CombatFactKind.LastMomentDodge:
                // Yalniz gercek tehditten kacinma (bos Dash olgu uretmez).
                if (OathIs(DogumPencesiKitDef.OathDash)) { dashArmedUntil = now + P("oath_dash_window"); RefreshStatus(); }
                break;
            case CombatFactKind.BloodAccept:
                if (OathIs(DogumPencesiKitDef.OathDemon) && CurrentForm() == DogumPencesiForm.Iblis)
                {
                    demonArmedUntil = now + P("oath_demon_window");
                    RefreshStatus();
                }
                break;
        }
    }

    // ================================================================ Dogum Hakki
    private void UpdateMythic()
    {
        bool want = layers.mythic && hold.Active;
        if (want == mythicActive) return;
        mythicActive = want;
        if (!want) chain.ClampTo(Mathf.RoundToInt(P("akort_max_chain")));
        if (PlayerObject != null)
            Say(want ? "DOĞUM HAKKI" : "HAK SÖNDÜ", want ? KitFx.Violet : KitFx.Cyan, 1.9f, 6f);
    }

    public override void Tick(float now)
    {
        bool changed = false;
        if (layers.akort && chain.Expire(now, P("akort_window"))) changed = true;
        if (layers.mythic)
        {
            bool tierOk = TierIndex >= Mathf.RoundToInt(P("mythic_min_tier"));
            if (hold.Update(now, tierOk, P("mythic_hold"))) { UpdateMythic(); changed = true; }
        }
        if (dashArmedUntil > float.NegativeInfinity && now >= dashArmedUntil) { dashArmedUntil = float.NegativeInfinity; changed = true; }
        if (demonArmedUntil > float.NegativeInfinity && now >= demonArmedUntil) { demonArmedUntil = float.NegativeInfinity; changed = true; }
        if (changed) RefreshStatus();
    }

    // ================================================================ Koparis
    public override bool TryActivateAbility(float now)
    {
        if (!PlayerAlive) return false;
        Vector2 origin = PlayerPos;
        EnemyBase target = null;
        float best = float.MaxValue;
        List<EnemyBase> cone = InCone(origin, Aim, P("ability_range"), P("ability_arc"));
        for (int i = 0; i < cone.Count; i++)
        {
            float d2 = ((Vector2)cone[i].transform.position - origin).sqrMagnitude;
            if (d2 < best) { best = d2; target = cone[i]; }
        }
        if (target == null)
        {
            Say("Önünde düşman yok", KitFx.Cyan, 1.4f, 5f);
            return false; // bekleme baslamaz
        }
        Schedule(P("ability_windup"), () => FireKoparis(target), false, true);
        Say("KOPARIŞ", KitFx.Violet, 1.6f, 7f);
        return true;
    }

    private void FireKoparis(EnemyBase target)
    {
        if (!PlayerAlive) return;
        if (target == null || target.IsDying
            || ((Vector2)target.transform.position - PlayerPos).magnitude > P("ability_range") * P("ability_reach_slack"))
        {
            TestKoparisMissed++;
            Say("PENÇE BOŞA", KitFx.Cyan, 1.4f, 5f);
            return;
        }

        DogumPencesiKoparisShape shape = DogumPencesiKitRules.Koparis(CurrentForm(), P("ability_human_focus"), P("ability_partial_share"));
        int steps = chain.Consume();
        float mult = P("ability_damage") + P("ability_per_chain") * steps + shape.focusBonus;
        TestLastKoparisMult = mult;
        Vector2 at = target.transform.position;
        Hurt(target, BaseHit * mult, BaseHit * P("ability_stability"));

        int splash = 0;
        if (shape.splashShare > 0f)
        {
            scratch.Clear();
            scratch.AddRange(InCircle(at, P("ability_splash_radius"), target));
            scratch.Sort((a, b) => ((Vector2)a.transform.position - at).sqrMagnitude.CompareTo(((Vector2)b.transform.position - at).sqrMagnitude));
            int max = Mathf.Max(0, Mathf.RoundToInt(P("ability_splash_max")));
            float dmg = BaseHit * P("ability_splash_damage") * shape.splashShare;
            for (int i = 0; i < scratch.Count && splash < max; i++)
                if (Hurt(scratch[i], dmg)) splash++;
            KitArcFlash.Spawn(fxRoot, at, Aim, P("ability_splash_radius"), 359f, KitFx.Violet, 0.25f, 0.7f);
        }
        TestLastSplashHits = splash;
        TestKoparisFired++;
        KitArcFlash.Spawn(fxRoot, PlayerPos, at - PlayerPos, ((Vector2)at - PlayerPos).magnitude + 0.3f, 30f, KitFx.Cyan, 0.2f, 0.9f);
        KitFx.PlayNote(5, 0.4f);
        RefreshStatus();
    }

    protected override void OnPendingCancelled()
    {
        TestKoparisCancelled++;
        Say("PENÇE BOŞA", KitFx.Cyan, 1.4f, 5f);
    }

    // ================================================================ durum
    private void RefreshStatus()
    {
        if (!layers.akort) { SetStatus(string.Empty); return; }
        string s = chain.Chain > 0 ? "Kan ×" + chain.Chain : "Kanın Çağrısı";
        if (mythicActive) s += " · Doğum Hakkı";
        if (OathIs(DogumPencesiKitDef.OathDash) && Time.time < dashArmedUntil) s += " · Sıçrayış";
        if (OathIs(DogumPencesiKitDef.OathDemon) && Time.time < demonArmedUntil) s += " · Kanla Karşılık";
        SetStatus(s);
    }

    public override void Dispose()
    {
        chain.Consume();
        hold.Reset();
        paidThisAttack.Clear();
        scratch.Clear();
        mythicActive = false;
        dashArmedUntil = float.NegativeInfinity;
        demonArmedUntil = float.NegativeInfinity;
        TestDisposed = true;
    }
}
