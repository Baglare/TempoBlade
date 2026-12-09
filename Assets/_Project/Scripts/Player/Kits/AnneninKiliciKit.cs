using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Annenin Kilici kiti ("annenin_kilici", K20, DANISMAN TASLAGI): koruma ve hassas karsilik. Alinan ve Verilen varyantlari
/// ayni kiti kullanir; davranis varyanta gore dallanmaz.
/// Akort Sakinan El (Nadir) / Ses Astral Karsilik (Destansi) / Yemin + Koruyan Yay (Efsanevi) / Surdurulen Yemin (Mitik).
/// Pencereyi yalniz BIRINCIL savunma olgulari acar (Parry, Perfect Parry, kazanilan Clash; Siper Yemininde gercek kacinma);
/// pencereyi yalniz gercek isabet harcar. Kit savunma odulu (Tempo, XP) uretmez; butun ek hasar ikincil ve oyuncuya aittir.
/// </summary>
public sealed class AnneninKiliciKit : WeaponKitBehaviour
{
    private readonly AnneninKarsilik karsilik = new AnneninKarsilik();
    private readonly List<EnemyBase> lineTargets = new List<EnemyBase>();
    private bool mythicActive;
    private int abilityPartsLeft;

    public override string KitId => WeaponKitCatalog.AnneninKilici;

    // ───────────── test ve arayuz (salt okunur) ─────────────
    public bool WindowOpen => karsilik.WindowOpen;
    public bool WindowPerfect => karsilik.WindowPerfect;
    public bool WindowFromDodge => karsilik.WindowFromDodge;
    /// <summary>Pencerenin kapanacagi an (Time.time).</summary>
    public float WindowUntil => karsilik.WindowUntil;
    /// <summary>Savunma-karsilik zinciri.</summary>
    public int Chain => karsilik.Chain;
    public bool MythicActive => mythicActive;
    public bool AbilityPending => abilityPartsLeft > 0;
    public int CounterCount { get; private set; }
    public float LastCounterBonus { get; private set; }
    public float LastCounterStability { get; private set; }
    public int LastAstralHits { get; private set; }
    public int AstralCount { get; private set; }
    public int LastThrustHits { get; private set; }
    public int LastArcHits { get; private set; }
    public bool Disposed { get; private set; }

    protected override void OnInitialized()
    {
        RefreshStatus();
    }

    protected override void OnLayersChanged(KitLayers old)
    {
        if (!layers.akort) karsilik.Reset();
        UpdateMythic();
        RefreshStatus();
    }

    // ───────────────────────── savunma: pencere ─────────────────────────
    public override void HandleFact(CombatFact fact)
    {
        if (!layers.akort) return;
        float now = Time.time;
        switch (fact.kind)
        {
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry:
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm:
                OpenWindow(fact, now, fact.kind == CombatFactKind.PerfectParry, false);
                return;
            case CombatFactKind.Dodge:
            case CombatFactKind.LastMomentDodge:
                if (OathIs(AnneninKiliciKitDef.OathDash)) OpenWindow(fact, now, false, true);
                return;
            case CombatFactKind.DamageTaken:
            case CombatFactKind.HeavyDamageTaken:
                BreakChain();
                return;
            default:
                if (CombatFact.IsDefenseFailure(fact.kind)) BreakChain();
                return;
        }
    }

    private void OpenWindow(CombatFact fact, float now, bool perfect, bool fromDodge)
    {
        if (!Once(fact.rootId, "pencere")) return;
        int enemyId = fact.enemyId;
        if (enemyId == 0 && fact.subject is EnemyBase e) enemyId = ThreatBridge.EntityId(e);
        float duration = P("akort_window");
        if (mythicActive) duration += P("mythic_window_bonus");
        if (perfect && OathIs(AnneninKiliciKitDef.OathParry)) duration += P("oath_parry_window_bonus");
        karsilik.Open(enemyId, now, duration, perfect, fromDodge);
        RefreshStatus();
    }

    private void BreakChain()
    {
        if (!karsilik.Break()) return;
        UpdateMythic();
        RefreshStatus();
    }

    // ───────────────────────── karsilik isabeti ─────────────────────────
    private long lastCounterRoot;

    public override void HandleAttackHit(PlayerAttackHitFeedbackData d)
    {
        // Gardin yuttugu darbe (can hasari yok) gercek karsilik isabeti degildir: pencereyi harcamaz, zinciri ilerletmez.
        if (!layers.akort || d.enemy == null || d.healthDamage <= 0f) return;
        float now = Time.time;
        long root = combat != null ? combat.CurrentAttackRoot : 0;
        // Ayni saldiri koku ikinci bir pencereyi tuketemez (kok basina tek karsilik): once kok, sonra pencere.
        if (root != 0 && root == lastCounterRoot) return;
        bool perfect, fromDodge;
        if (!karsilik.TryConsume(ThreatBridge.EntityId(d.enemy), now, out perfect, out fromDodge)) return;
        lastCounterRoot = root;
        UpdateMythic();
        if (!Once(root, "karsilik")) { RefreshStatus(); return; }

        bool accentOath = OathIs(AnneninKiliciKitDef.OathCadence) && d.isAccent;
        float share = AnneninKarsilik.CounterShare(perfect, fromDodge, P("akort_counter_bonus"), P("akort_perfect_bonus"),
            P("oath_dash_bonus"), mythicActive, P("mythic_bonus_mult"), accentOath, P("oath_cadence_mult"));
        float stab = perfect && OathIs(AnneninKiliciKitDef.OathParry) ? P("oath_parry_stability") : 0f;
        CounterCount++;
        LastCounterBonus = d.healthDamage * share;
        LastCounterStability = d.healthDamage * stab;
        Hurt(d.enemy, LastCounterBonus, LastCounterStability);
        KitFx.Text(d.enemy.transform.position + Vector3.up * 1.2f, perfect ? "SAKINAN EL!" : "SAKINAN EL", perfect ? KitFx.Violet : KitFx.Cyan, 5.5f);
        KitFx.PlayNote(14 + Mathf.Min(karsilik.Chain, 5) * 2, 0.28f);

        LastAstralHits = 0;
        if (layers.ses && TierIndex >= Mathf.RoundToInt(P("ses_min_tier")) && Once(root, "astral"))
            AstralCounter(d.enemy, d.healthDamage);
        RefreshStatus();
    }

    /// <summary>Ses: karsilik verilen rakibin ardina dar, sinirli astral hamle (rakibin kendisi haric).</summary>
    private void AstralCounter(EnemyBase target, float hitDamage)
    {
        Vector2 from = target.transform.position;
        Vector2 dir = from - PlayerPos;
        if (dir.sqrMagnitude < 0.0001f) dir = Aim;
        dir.Normalize();
        float length = P("ses_line_length");
        lineTargets.Clear();
        lineTargets.AddRange(InLine(from, dir, length, P("ses_line_half_width"), target));
        SortByDistance(lineTargets, from);
        int max = Mathf.Max(0, Mathf.RoundToInt(P("ses_max_targets")));
        if (lineTargets.Count > max) lineTargets.RemoveRange(max, lineTargets.Count - max);
        float damage = hitDamage * P("ses_damage");
        int hits = 0;
        for (int i = 0; i < lineTargets.Count; i++) if (Hurt(lineTargets[i], damage)) hits++;
        lineTargets.Clear();
        LastAstralHits = hits;
        AstralCount++;
        KitArcFlash.Spawn(fxRoot, from, dir, length, 8f, KitFx.Cyan, 0.25f, 0.8f);
    }

    public override void Tick(float now)
    {
        if (!layers.akort) return;
        if (karsilik.Tick(now, P("mythic_chain_timeout")))
        {
            UpdateMythic();
            RefreshStatus();
        }
    }

    // ───────────────────────── Koruyan Yay ─────────────────────────
    public override bool TryActivateAbility(float now)
    {
        if (!layers.ability || abilityPartsLeft > 0 || PlayerObject == null) return false;
        if (InCircle(PlayerPos, P("ability_range")).Count == 0)
        {
            KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.4f, "Korunacak yön yok", KitFx.Cyan, 5f);
            return false; // bekleme baslamaz
        }
        Vector2 aim = Aim;
        float windup = P("ability_windup");
        abilityPartsLeft = 2;
        LastThrustHits = 0;
        LastArcHits = 0;
        Schedule(windup, () => Thrust(aim), cancelOnDodge: false, cancelOnHurt: true);
        Schedule(windup + P("ability_arc_delay"), () => Arc(aim), cancelOnDodge: false, cancelOnHurt: true);
        KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.6f, "KORUYAN YAY", KitFx.Violet, 7f);
        RefreshStatus();
        return true;
    }

    private void Thrust(Vector2 aim)
    {
        PartDone();
        if (!PlayerAlive) return;
        Vector2 origin = PlayerPos;
        float length = P("ability_thrust_length");
        float damage = BaseHit * P("ability_thrust_damage");
        lineTargets.Clear();
        lineTargets.AddRange(InLine(origin, aim, length, P("ability_thrust_half_width")));
        int hits = 0;
        for (int i = 0; i < lineTargets.Count; i++) if (Hurt(lineTargets[i], damage)) hits++;
        lineTargets.Clear();
        LastThrustHits = hits;
        KitArcFlash.Spawn(fxRoot, origin, aim, length, 10f, KitFx.Cyan, 0.2f, 0.85f);
        KitFx.PlayNote(12, 0.3f);
    }

    private void Arc(Vector2 aim)
    {
        PartDone();
        if (!PlayerAlive) return;
        Vector2 origin = PlayerPos;
        float range = P("ability_arc_range");
        float deg = P("ability_arc_deg");
        float damage = BaseHit * P("ability_arc_damage");
        lineTargets.Clear();
        lineTargets.AddRange(InCone(origin, aim, range, deg));
        int hits = 0;
        for (int i = 0; i < lineTargets.Count; i++) if (Hurt(lineTargets[i], damage)) hits++;
        lineTargets.Clear();
        LastArcHits = hits;
        KitArcFlash.Spawn(fxRoot, origin, aim, range, deg, KitFx.Violet, 0.28f, 0.9f);
        KitFx.PlayNote(19, 0.3f);
    }

    private void PartDone()
    {
        if (abilityPartsLeft > 0) abilityPartsLeft--;
        RefreshStatus();
    }

    protected override void OnPendingCancelled()
    {
        if (abilityPartsLeft <= 0) return;
        abilityPartsLeft--;
        if (abilityPartsLeft == 0 && PlayerObject != null)
            KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.4f, "Yay bozuldu", KitFx.Cyan, 5f);
        RefreshStatus();
    }

    // ───────────────────────── yardimcilar ─────────────────────────
    private static void SortByDistance(List<EnemyBase> list, Vector2 origin)
    {
        list.Sort((a, b) => ((Vector2)a.transform.position - origin).sqrMagnitude.CompareTo(((Vector2)b.transform.position - origin).sqrMagnitude));
    }

    /// <summary>Surdurulen Yemin: zincir esikte ya da ustundeyken acik. Yalniz bu guc kapanir/acilir.</summary>
    private void UpdateMythic()
    {
        bool want = layers.mythic && karsilik.Chain >= Mathf.RoundToInt(P("mythic_min_chain"));
        if (want == mythicActive) return;
        mythicActive = want;
        if (PlayerObject != null)
            KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.9f, want ? "SÜRDÜRÜLEN YEMİN" : "YEMİN ARA VERDİ", want ? KitFx.Violet : KitFx.Cyan, 6f);
    }

    private void RefreshStatus()
    {
        string s = string.Empty;
        if (layers.akort)
        {
            s = karsilik.WindowOpen ? "Karşılık hazır" : "Sakınan El";
            if (karsilik.Chain > 0) s += " ×" + karsilik.Chain;
        }
        if (mythicActive) s += " · Sürdürülen Yemin";
        if (abilityPartsLeft > 0) s += " · Koruyan Yay";
        SetStatus(s);
    }

    public override void Dispose()
    {
        karsilik.Reset();
        lineTargets.Clear();
        mythicActive = false;
        abilityPartsLeft = 0;
        Disposed = true;
    }
}
