using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Birbirini Arayan kiti ("birbirini_arayan", cift kilic): iki kilic birbirini arar.
/// Uyum (Nadir) / Duet (Destansi) / Yemin + Karsilikli Dans (Efsanevi) / Sonsuz Duet (Mitik).
/// Uyum yalniz gercek basarilardan (gercek isabet; birincil Parry, Dash kacinmasi, kazanilan Clash olgulari) beslenir;
/// iska, savunma hatasi ve hasar sifirlar. Ikinci kilicin (Duet) hasari ikincildir ve Uyum'u beslemez.
/// Kurallar: BirbiriniArayanKitRules.
/// </summary>
public sealed class BirbiriniArayanKit : WeaponKitBehaviour
{
    private readonly BirbiriniArayanKitRules rules = new BirbiriniArayanKitRules();
    private readonly List<EnemyBase> cutBuffer = new List<EnemyBase>();
    private int lastHitAttackId = int.MinValue;
    private bool shownMythic;

    public override string KitId => WeaponKitCatalog.BirbiriniArayan;

    // ───────────── test okumalari (Play Mode denetimi; oynanis bunlari okumaz) ─────────────
    public BirbiriniArayanKitRules RulesState => rules;
    public int TransitionCount { get; private set; }
    public float LastTransitionDamage { get; private set; }
    public int DuetCount { get; private set; }
    public float LastDuetDamage { get; private set; }
    public EnemyBase LastDuetTarget { get; private set; }
    public int ParryDuetCount { get; private set; }
    public int DanceCuts { get; private set; }
    public int DanceHits { get; private set; }

    /// <summary>Test: gercek isabet yolunu verilen kok ve bitiris bilgisiyle calistirir (HandleAttackHit ile ayni kod).</summary>
    public void TestHit(PlayerAttackHitFeedbackData d, long rootId, bool finisher) { ProcessHit(d, rootId, finisher); }

    protected override void OnInitialized()
    {
        Configure();
        RefreshStatus();
    }

    protected override void OnLayersChanged(KitLayers old)
    {
        if (!layers.akort) rules.Reset();
        Configure();
        RefreshStatus();
    }

    private void Configure()
    {
        rules.gap = P("akort_gap");
        rules.maxSteps = Mathf.Max(1, Mathf.RoundToInt(P("akort_max_steps")));
        rules.mythicSteps = Mathf.Max(1, Mathf.RoundToInt(P("mythic_steps")));
        rules.mythicLayer = layers.mythic;
    }

    private DuetFamily FamilyOf(CombatFactKind k)
    {
        switch (k)
        {
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry: return DuetFamily.Parry;
            case CombatFactKind.Dodge:
            case CombatFactKind.LastMomentDodge: return DuetFamily.Dash;
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm: return DuetFamily.Clash;
            case CombatFactKind.PatternCompleted:
                return OathIs(BirbiriniArayanKitDef.OathCadence) ? DuetFamily.Pattern : DuetFamily.None;
            default: return DuetFamily.None;
        }
    }

    // ================================================================ olgular: basari turleri, kirilma
    public override void HandleFact(CombatFact fact)
    {
        if (!layers.akort) return;
        CombatFactKind k = fact.kind;
        if (k == CombatFactKind.DamageTaken || k == CombatFactKind.HeavyDamageTaken || VariedChainTracker.Breaks(k))
        {
            if (rules.LastFamily != DuetFamily.None) { rules.Break(); RefreshStatus(); }
            return;
        }

        DuetFamily family = FamilyOf(k);
        if (family == DuetFamily.None) return;
        if (!Once(fact.rootId, "fam" + (int)family)) return;
        int gain = family == DuetFamily.Dash && OathIs(BirbiriniArayanKitDef.OathDash)
            ? Mathf.Max(1, Mathf.RoundToInt(P("oath_dash_step"))) : 1;
        rules.Push(family, Time.time, gain);

        // Yemin: Karsi Ezgi: Parry savusturulan dusmana ikinci kilici gonderir (tehdit kokune bir kez).
        if (family == DuetFamily.Parry && OathIs(BirbiriniArayanKitDef.OathParry)
            && fact.subject is EnemyBase parried && !parried.IsDying && Once(fact.rootId, "oathParry"))
        {
            float damage = BaseHit * P("oath_parry_duet");
            if (Hurt(parried, damage))
            {
                ParryDuetCount++;
                SecondBlade(PlayerPos, parried.transform.position);
            }
        }
        RefreshStatus();
    }

    // ================================================================ isabet: gecis ve Duet
    public override void HandleAttackHit(PlayerAttackHitFeedbackData d)
    {
        ProcessHit(d, combat != null ? combat.CurrentAttackRoot : 0, combat != null && combat.CurrentAttackIsChainFinisher);
    }

    private void ProcessHit(PlayerAttackHitFeedbackData d, long rootId, bool finisher)
    {
        if (!layers.akort || d.enemy == null || d.healthDamage <= 0f) return;
        if (d.attackId == lastHitAttackId) return; // saldirinin yalniz ilk gercek isabeti sayilir
        if (!Once(rootId, "hit")) return;
        lastHitAttackId = d.attackId;

        bool switched = rules.Push(DuetFamily.Hit, Time.time, 1);
        if (switched)
        {
            float bonus = d.healthDamage * rules.TransitionShare(P("akort_per_step"));
            if (Hurt(d.enemy, bonus))
            {
                TransitionCount++;
                LastTransitionDamage = bonus;
                KitFx.PlayNote(12 + rules.Steps * 2, 0.28f);
            }
        }

        // Ses: Duet (T2+ kombo bitirisi) / Aclik: her gecis isabeti (kademe ve bitiris sarti yok).
        bool duet = layers.ses && ((finisher && TierIndex >= P("ses_min_tier")) || (switched && rules.MythicActive));
        if (duet) Duet(d);
        RefreshStatus();
    }

    private void Duet(PlayerAttackHitFeedbackData d)
    {
        EnemyBase first = d.enemy;
        Vector2 at = first.transform.position;
        // Ikinci kilic yakindaki BASKA bir dusmani arar; yoksa ayni hedefe iner.
        EnemyBase target = Nearest(InCircle(at, P("ses_seek_radius"), first), at) ?? first;
        float damage = d.healthDamage * P("ses_duet");
        if (!Hurt(target, damage)) return;
        DuetCount++;
        LastDuetDamage = damage;
        LastDuetTarget = target;
        SecondBlade(at, target.transform.position);
        KitFx.PlayNote(19, 0.3f);
    }

    // ================================================================ aktif: Karsilikli Dans
    public override bool TryActivateAbility(float now)
    {
        if (!PlayerAlive) return false;
        Vector2 aim = Aim;
        if (InCone(PlayerPos, aim, P("ability_range"), P("ability_front_arc")).Count == 0)
        {
            Say("Önünde düşman yok", KitFx.Cyan);
            return false; // bekleme baslamaz
        }
        int cuts = Mathf.Max(1, Mathf.RoundToInt(P("ability_cuts")));
        float interval = Mathf.Max(0f, P("ability_interval"));
        for (int i = 0; i < cuts; i++)
        {
            int k = i;
            Schedule(interval * i, () => Cut(aim, k), false, true);
        }
        Say("KARŞILIKLI DANS", KitFx.Violet);
        return true;
    }

    private void Cut(Vector2 aim, int index)
    {
        float side = P("ability_side_angle") * (index % 2 == 0 ? 1f : -1f);
        Vector2 dir = Quaternion.Euler(0f, 0f, side) * (Vector3)aim;
        float range = P("ability_range");
        float arc = P("ability_arc");
        Vector2 origin = PlayerPos;
        cutBuffer.Clear();
        cutBuffer.AddRange(InCone(origin, dir, range, arc));
        float damage = BaseHit * P("ability_damage");
        for (int i = 0; i < cutBuffer.Count; i++) if (Hurt(cutBuffer[i], damage)) DanceHits++;
        DanceCuts++;
        KitArcFlash.Spawn(fxRoot, origin, dir, range, arc, index % 2 == 0 ? KitFx.Cyan : KitFx.Violet, 0.2f, 0.85f);
        KitFx.PlayNote(12 + index * 3, 0.25f);
    }

    protected override void OnPendingCancelled()
    {
        Say("Dans kesildi", KitFx.Cyan);
    }

    // ================================================================ yasam dongusu
    public override void Tick(float now)
    {
        if (rules.Tick(now)) RefreshStatus();
    }

    private void RefreshStatus()
    {
        string s = string.Empty;
        if (layers.akort)
        {
            s = rules.Steps > 0 ? "Uyum ×" + rules.Steps : "Uyum";
            if (rules.MythicActive) s += " · Sonsuz Düet";
        }
        SetStatus(s);

        bool mythic = rules.MythicActive;
        if (mythic == shownMythic) return;
        shownMythic = mythic;
        if (PlayerObject != null) Say(mythic ? "SONSUZ DÜET" : "DÜET SUSTU", mythic ? KitFx.Violet : KitFx.Cyan, 1.9f);
    }

    private void SecondBlade(Vector2 from, Vector2 to)
    {
        Vector2 d = to - from;
        float len = d.magnitude;
        if (len < 0.05f) { KitArcFlash.Spawn(fxRoot, to, Vector2.up, 0.5f, 359f, KitFx.Violet, 0.22f, 0.85f); return; }
        KitArcFlash.Spawn(fxRoot, from, d / len, len, 2f, KitFx.Violet, 0.22f, 0.85f);
    }

    private static EnemyBase Nearest(List<EnemyBase> list, Vector2 from)
    {
        EnemyBase best = null;
        float bestD = float.PositiveInfinity;
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            if (e == null || e.IsDying) continue;
            float dd = ((Vector2)e.transform.position - from).sqrMagnitude;
            if (dd < bestD) { bestD = dd; best = e; }
        }
        return best;
    }

    public override void Dispose()
    {
        rules.Reset();
        cutBuffer.Clear();
        lastHitAttackId = int.MinValue;
        shownMythic = false;
    }
}
