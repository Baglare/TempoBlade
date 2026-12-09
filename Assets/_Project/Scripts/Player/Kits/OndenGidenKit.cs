using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Onden Giden kiti ("onden_giden", mizrak): mesafe ustaligi.
/// Uc Nokta (Nadir) / Ufuk (Destansi) / Yemin + Ufku Delen (Efsanevi) / Dokunulmaz Mesafe (Mitik).
/// Uc olcusu: saldirinin erisimi (OnAttackStarted.range = silah erisimi + attackOffset) ile oyuncudan temas noktasina
/// (PlayerAttackHitFeedbackData.hitPoint) uzaklik. Yakin isabet hicbir ceza almaz; yalniz bonusu almaz.
/// Butun ek hasar ikincildir (Hurt); kit Tempo, hitstop ya da bekleme yazmaz. Sayilar OndenGidenKitDef'te.
/// </summary>
public sealed class OndenGidenKit : WeaponKitBehaviour
{
    private readonly OndenGidenTipChain chain = new OndenGidenTipChain();
    private readonly HashSet<EnemyBase> paidThisAttack = new HashSet<EnemyBase>();
    private readonly List<EnemyBase> scratch = new List<EnemyBase>();

    private int reachAttackId = -1;
    private float reach;
    private int measuredAttackId = -1;
    private int ufukAttackId = -1;
    private int wideAttackId = -1;
    private float dashArmedUntil = float.NegativeInfinity;
    private float parryArmedUntil = float.NegativeInfinity;
    private bool mythicActive;

    public override string KitId => WeaponKitCatalog.OndenGiden;

    // ───────── test okumalari (Play Mode denetimi; oynanis bunlara bagli degil) ─────────
    public int TestTipChain => chain.Chain;
    public bool TestMythicActive => mythicActive;
    public bool TestDashArmed => Time.time < dashArmedUntil;
    public bool TestParryArmed => Time.time < parryArmedUntil;
    public int TestWideAttackId => wideAttackId;
    public bool TestLastAttackTip { get; private set; }
    public int TestUfukCount { get; private set; }
    public int TestLanceHits { get; private set; }
    public int TestLanceTipHits { get; private set; }
    public int TestLanceCancelled { get; private set; }
    public bool TestDisposed { get; private set; }

    protected override void OnInitialized()
    {
        RefreshStatus();
    }

    protected override void OnLayersChanged(KitLayers old)
    {
        if (!layers.akort) chain.Reset();
        if (!OathIs(OndenGidenKitDef.OathDash)) { dashArmedUntil = float.NegativeInfinity; wideAttackId = -1; }
        if (!OathIs(OndenGidenKitDef.OathParry)) parryArmedUntil = float.NegativeInfinity;
        UpdateMythic();
        RefreshStatus();
    }

    // ================================================================ saldiri
    public override void HandleAttackStarted(PlayerAttackFeedbackData d)
    {
        reachAttackId = d.attackId;
        reach = d.range;
        // Ileri Hat: kacinmadan sonraki ILK saldiri genis uc bolgesi alir (saldiri baslayinca hak tukenir).
        if (OathIs(OndenGidenKitDef.OathDash) && Time.time < dashArmedUntil)
        {
            wideAttackId = d.attackId;
            dashArmedUntil = float.NegativeInfinity;
            Say("İLERİ HAT", KitFx.Cyan, 1.4f, 5f);
        }
    }

    private float ReachFor(int attackId)
    {
        if (attackId == reachAttackId && reach > 0f) return reach;
        if (reach > 0f) return reach;
        return combat != null ? combat.GetEffectiveRange() : 0f;
    }

    private float TipZoneFor(int attackId)
    {
        float zone = P("tip_zone");
        if (attackId == wideAttackId && OathIs(OndenGidenKitDef.OathDash)) zone = Mathf.Max(zone, P("oath_dash_tip_zone"));
        return zone;
    }

    public override void HandleAttackHit(PlayerAttackHitFeedbackData d)
    {
        // Gercek isabet: canli dusman ve gercek can hasari (gardin emdigi darbe uc odulu almaz).
        if (!layers.akort || d.enemy == null || d.healthDamage <= 0f) return;
        float now = Time.time;
        float dist = ((Vector2)d.hitPoint - PlayerPos).magnitude;
        bool tip = OndenGidenKitRules.IsTip(dist, ReachFor(d.attackId), TipZoneFor(d.attackId));

        if (d.attackId != measuredAttackId)
        {
            // Saldirinin ilk gercek isabeti zinciri olcer (MultiHit tikleri ve ayni saldirinin ikinci hedefi sayilmaz).
            measuredAttackId = d.attackId;
            paidThisAttack.Clear();
            TestLastAttackTip = tip;
            chain.Cap = Mathf.Max(1, Mathf.RoundToInt(P("mythic_chain_cap")));
            if (chain.RegisterAttack(tip, now))
            {
                KitFx.PlayNote(12 + Mathf.Min(chain.Chain, 7) * 2, 0.22f);
                Say(chain.Chain >= 2 ? "UÇ ×" + chain.Chain : "UÇ", KitFx.Cyan, 1.4f, 5f);
            }
            UpdateMythic();
            RefreshStatus();
        }

        if (!tip || !paidThisAttack.Add(d.enemy)) return;

        long root = combat != null ? combat.CurrentAttackRoot : 0;
        float bonus = mythicActive ? P("mythic_tip_bonus") : P("tip_bonus");
        Hurt(d.enemy, d.healthDamage * bonus);

        if (OathIs(OndenGidenKitDef.OathParry) && now < parryArmedUntil && Once(root, "sinir"))
        {
            parryArmedUntil = float.NegativeInfinity;
            Hurt(d.enemy, 0f, d.healthDamage * P("oath_parry_stability"), false);
            Say("SINIR", KitFx.Violet, 1.8f, 5.5f);
        }

        TryUfuk(d, root);
    }

    /// <summary>Ufuk: uc isabetinden vurulan dusmanin ardina dar bir saplama (saldiri basina bir).</summary>
    private void TryUfuk(PlayerAttackHitFeedbackData d, long root)
    {
        if (!layers.ses || d.attackId == ufukAttackId) return;
        bool cadence = OathIs(OndenGidenKitDef.OathCadence) && d.isAccent;
        bool tierOk = TierIndex >= Mathf.RoundToInt(P("ses_min_tier")) || mythicActive || cadence;
        if (!tierOk || !Once(root, "ufuk")) return;
        ufukAttackId = d.attackId;

        Vector2 origin = d.enemy.transform.position;
        Vector2 dir = d.direction.sqrMagnitude > 0.0001f ? d.direction.normalized : (origin - PlayerPos);
        if (dir.sqrMagnitude < 0.0001f) dir = Aim;
        dir.Normalize();
        float length = P("ses_line_length") * (cadence ? P("oath_cadence_length_mult") : 1f);
        float damage = d.healthDamage * P("ses_line_damage");

        scratch.Clear();
        scratch.AddRange(InLine(origin, dir, length, P("ses_line_half_width"), d.enemy));
        for (int i = 0; i < scratch.Count; i++) Hurt(scratch[i], damage);
        TestUfukCount++;
        KitArcFlash.Spawn(fxRoot, origin, dir, length, 4f, KitFx.Violet, 0.22f, 0.75f);
        KitFx.PlayNote(19, 0.22f);
    }

    public override void HandleFact(CombatFact fact)
    {
        float now = Time.time;
        switch (fact.kind)
        {
            case CombatFactKind.Dodge:
            case CombatFactKind.LastMomentDodge:
                // Yalniz gercek tehditten kacinma (bos Dash olgu uretmez).
                if (OathIs(OndenGidenKitDef.OathDash)) { dashArmedUntil = now + P("oath_dash_window"); RefreshStatus(); }
                break;
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry:
                if (OathIs(OndenGidenKitDef.OathParry)) { parryArmedUntil = now + P("oath_parry_window"); RefreshStatus(); }
                break;
            case CombatFactKind.DamageTaken:
            case CombatFactKind.HeavyDamageTaken:
                // Dokunulmaz Mesafe: dokunulan oyuncu mesafeyi kaybetti.
                if (chain.RegisterHurt()) { UpdateMythic(); RefreshStatus(); }
                break;
            case CombatFactKind.AttackWhiffed:
                if (layers.akort && chain.RegisterWhiff()) { UpdateMythic(); RefreshStatus(); }
                break;
        }
    }

    public override void Tick(float now)
    {
        bool changed = false;
        if (layers.akort && chain.Expire(now, P("mythic_window")))
        {
            UpdateMythic();
            changed = true;
        }
        // Kullanilmayan Yemin hakki pencere dolunca duser (durum satiri da guncellenir).
        if (dashArmedUntil > float.NegativeInfinity && now >= dashArmedUntil) { dashArmedUntil = float.NegativeInfinity; changed = true; }
        if (parryArmedUntil > float.NegativeInfinity && now >= parryArmedUntil) { parryArmedUntil = float.NegativeInfinity; changed = true; }
        if (changed) RefreshStatus();
    }

    /// <summary>Dokunulmaz Mesafe: zincir esikteyken acik; kosul bozulunca YALNIZ bu guc kapanir.</summary>
    private void UpdateMythic()
    {
        bool want = layers.mythic && chain.Active(Mathf.RoundToInt(P("mythic_chain")));
        if (want == mythicActive) return;
        mythicActive = want;
        if (PlayerObject != null)
            Say(want ? "DOKUNULMAZ MESAFE" : "MESAFE KAPANDI", want ? KitFx.Violet : KitFx.Cyan, 1.9f, 6f);
    }

    // ================================================================ Ufku Delen
    public override bool TryActivateAbility(float now)
    {
        if (!PlayerAlive) return false;
        Vector2 dir = Aim;
        float length = P("ability_length");
        float half = P("ability_half_width");
        if (InLine(PlayerPos, dir, length, half).Count == 0)
        {
            Say("Hatta düşman yok", KitFx.Cyan, 1.4f, 5f);
            return false; // bekleme baslamaz
        }
        KitArcFlash.Spawn(fxRoot, PlayerPos, dir, length, 3f, KitFx.Cyan, P("ability_windup"), 0.35f);
        Schedule(P("ability_windup"), () => FireLance(dir), true, true);
        Say("UFKU DELEN", KitFx.Cyan, 1.6f, 7f);
        return true;
    }

    private void FireLance(Vector2 dir)
    {
        if (!PlayerAlive) return;
        Vector2 origin = PlayerPos;
        float length = P("ability_length");
        scratch.Clear();
        scratch.AddRange(InLine(origin, dir, length, P("ability_half_width")));
        scratch.Sort((a, b) => Vector2.Dot((Vector2)a.transform.position - origin, dir)
            .CompareTo(Vector2.Dot((Vector2)b.transform.position - origin, dir)));
        int max = Mathf.Max(1, Mathf.RoundToInt(P("ability_max_targets")));
        float baseDamage = BaseHit * P("ability_damage");
        int hits = 0, tips = 0;
        for (int i = 0; i < scratch.Count && hits < max; i++)
        {
            EnemyBase e = scratch[i];
            float along = Vector2.Dot((Vector2)e.transform.position - origin, dir);
            float mult = OndenGidenKitRules.LineTipMultiplier(along, length, P("ability_tip_zone"), P("ability_tip_mult"));
            if (!Hurt(e, baseDamage * mult)) continue;
            hits++;
            if (mult > 1f) tips++;
        }
        TestLanceHits = hits;
        TestLanceTipHits = tips;
        KitArcFlash.Spawn(fxRoot, origin, dir, length, 3f, KitFx.Violet, 0.3f, 0.95f);
        KitFx.PlayNote(24, 0.35f);
    }

    protected override void OnPendingCancelled()
    {
        TestLanceCancelled++;
        Say("SAPLAMA DÜŞTÜ", KitFx.Cyan, 1.4f, 5f);
    }

    // ================================================================ durum
    private void RefreshStatus()
    {
        if (!layers.akort) { SetStatus(string.Empty); return; }
        string s = chain.Chain > 0 ? "Uç ×" + chain.Chain : "Uç Nokta";
        if (mythicActive) s += " · Dokunulmaz";
        if (OathIs(OndenGidenKitDef.OathDash) && Time.time < dashArmedUntil) s += " · İleri Hat";
        if (OathIs(OndenGidenKitDef.OathParry) && Time.time < parryArmedUntil) s += " · Sınır";
        SetStatus(s);
    }

    public override void Dispose()
    {
        chain.Reset();
        paidThisAttack.Clear();
        scratch.Clear();
        mythicActive = false;
        dashArmedUntil = float.NegativeInfinity;
        parryArmedUntil = float.NegativeInfinity;
        TestDisposed = true;
    }
}
