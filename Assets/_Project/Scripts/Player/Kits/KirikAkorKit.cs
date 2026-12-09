using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kirik Akor kiti ("kirik_akor", K20): ayni kalibi tekrar etmemeyi odullendiren kilic.
/// Akort Ayrik Ses (Nadir) / Ses Kirik Gecis (Destansi) / Yemin + Kirik Beste (Efsanevi) / Tekrarsiz Beste (Mitik).
/// Tetik yalniz BIRINCIL PatternCompleted olgusudur (vurgu gercek bir rakibe indi); kalip kimligi ayni kokteki
/// ComboPatternTracker vurgusundan okunur. Dash Yemini yalniz gercek tehditten kacinma olgusuyla (Dodge /
/// LastMomentDodge) calisir; bos Dash bir sey vermez. Butun ek hasar ikincil ve oyuncuya aittir (Hurt).
/// </summary>
public sealed class KirikAkorKit : WeaponKitBehaviour
{
    private readonly KirikAkorBeste beste = new KirikAkorBeste();
    private readonly List<EnemyBase> cutTargets = new List<EnemyBase>();
    private float nextCutTime;
    private bool mythicActive;
    private int besteCutsLeft;

    public override string KitId => WeaponKitCatalog.KirikAkor;

    // ───────────── test ve arayuz (salt okunur) ─────────────
    /// <summary>Bestedeki farkli kalip sayisi.</summary>
    public int Distinct => beste.Distinct;
    public string LastPatternId => beste.LastPattern;
    public bool MythicActive => mythicActive;
    /// <summary>Kayan Akor affi bekliyor.</summary>
    public bool ForgivePending => beste.ForgivePending;
    /// <summary>Su anki farkli kalip siniri (Uzun Beste Yemini dahil).</summary>
    public int MaxDistinctNow => Mathf.Max(1, Mathf.RoundToInt(P("akort_max_distinct"))
        + (OathIs(KirikAkorKitDef.OathCadence) ? Mathf.RoundToInt(P("oath_cadence_extra_distinct")) : 0));
    public float LastAkortBonus { get; private set; }
    public int AkortCount { get; private set; }
    /// <summary>Kirik Gecis kesigi sayisi (toplam) ve son kesigin vurdugu rakip / kisi basi hasar (test).</summary>
    public int CutCount { get; private set; }
    public int LastCutHits { get; private set; }
    public float LastCutDamage { get; private set; }
    /// <summary>Kirik Beste: planlanan, atilan kesik ve toplam isabet (test).</summary>
    public int LastBestePlanned { get; private set; }
    public int BesteCutsFired { get; private set; }
    public int BesteHits { get; private set; }
    public bool AbilityPending => besteCutsLeft > 0;
    public bool Disposed { get; private set; }

    private float Window => P("akort_window");

    protected override void OnInitialized()
    {
        RefreshStatus();
    }

    protected override void OnLayersChanged(KitLayers old)
    {
        if (!layers.akort) beste.Reset();
        UpdateMythic();
        RefreshStatus();
    }

    // ───────────────────────── Akort / Ses / Aclik / Yeminler ─────────────────────────
    public override void HandleFact(CombatFact fact)
    {
        if (!layers.akort) return;
        float now = Time.time;
        switch (fact.kind)
        {
            case CombatFactKind.PatternCompleted:
                OnPatternCompleted(fact, now);
                break;
            case CombatFactKind.Dodge:
            case CombatFactKind.LastMomentDodge:
                if (!OathIs(KirikAkorKitDef.OathDash) || !Once(fact.rootId, "kayanAkor")) return;
                if (beste.DodgeGrace(now, Window, P("oath_dash_extend")))
                {
                    if (PlayerObject != null) KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.4f, "KAYAN AKOR", KitFx.Cyan, 5.5f);
                    RefreshStatus();
                }
                break;
        }
    }

    private void OnPatternCompleted(CombatFact fact, float now)
    {
        if (!Once(fact.rootId, "beste")) return;
        string id = ResolvePatternId(fact.rootId);
        if (string.IsNullOrEmpty(id)) return;

        KirikAkorBeste.Step step = beste.Register(id, now, Window, MaxDistinctNow);
        UpdateMythic();

        var enemy = fact.subject as EnemyBase;
        float basis = fact.magnitude > 0f ? fact.magnitude : BaseHit;
        float share = KirikAkorBeste.BonusShare(step.distinct, P("akort_per_distinct"));
        if (enemy != null && share > 0f)
        {
            LastAkortBonus = basis * share;
            AkortCount++;
            Hurt(enemy, LastAkortBonus);
        }
        KitFx.PlayNote(12 + 2 * Mathf.Min(step.distinct, 5) + (step.repeated && !step.forgiven ? -5 : 0), 0.28f);
        if (step.repeated && !step.forgiven && PlayerObject != null)
            KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.4f, "AKOR KIRILDI", KitFx.Cyan, 5.5f);

        if (step.changed && CanCut(now)) Cut(basis, now);
        RefreshStatus();
    }

    /// <summary>Bu kokun vurgu kalibi: tracker'in son vurgusu ayni koka aitse (kok bilinmiyorsa son vurgu).</summary>
    private string ResolvePatternId(long rootId)
    {
        if (tracker == null || tracker.LastAccentPattern == null) return null;
        if (tracker.LastAccentRoot != 0 && rootId != 0 && tracker.LastAccentRoot != rootId) return null;
        ComboPattern p = tracker.LastAccentPattern;
        return !string.IsNullOrEmpty(p.id) ? p.id : p.displayName;
    }

    private bool CanCut(float now)
    {
        if (mythicActive) return true; // Tekrarsiz Beste: kademe sarti ve ara beklemesi yok
        return layers.ses && TierIndex >= Mathf.RoundToInt(P("ses_min_tier")) && now >= nextCutTime;
    }

    /// <summary>Kirik Gecis: onune sinirli tek kesik (vurgu isabetinin payi).</summary>
    private void Cut(float basis, float now)
    {
        bool overdrive = OathIs(KirikAkorKitDef.OathOverdrive);
        float mult = (overdrive ? P("oath_overdrive_cut_mult") : 1f) * (mythicActive ? P("mythic_cut_mult") : 1f);
        int max = Mathf.Max(1, Mathf.RoundToInt(P("ses_cut_max_targets")) + (overdrive ? Mathf.RoundToInt(P("oath_overdrive_extra_targets")) : 0));
        float range = P("ses_cut_range");
        float arc = P("ses_cut_arc");
        Vector2 origin = PlayerPos;
        Vector2 aim = Aim;

        cutTargets.Clear();
        cutTargets.AddRange(InCone(origin, aim, range, arc));
        SortByDistance(cutTargets, origin);
        if (cutTargets.Count > max) cutTargets.RemoveRange(max, cutTargets.Count - max);

        float damage = basis * P("ses_cut_damage") * mult;
        int hits = 0;
        for (int i = 0; i < cutTargets.Count; i++) if (Hurt(cutTargets[i], damage)) hits++;
        cutTargets.Clear();

        nextCutTime = now + P("ses_cut_cooldown");
        CutCount++;
        LastCutHits = hits;
        LastCutDamage = damage;
        KitArcFlash.Spawn(fxRoot, origin, aim, range, arc, mythicActive ? KitFx.Violet : KitFx.Cyan, 0.22f, 0.85f);
    }

    public override void Tick(float now)
    {
        if (!layers.akort) return;
        if (beste.Expire(now, Window))
        {
            UpdateMythic();
            RefreshStatus();
        }
    }

    // ───────────────────────── Kirik Beste ─────────────────────────
    public override bool TryActivateAbility(float now)
    {
        if (!layers.ability || besteCutsLeft > 0 || PlayerObject == null) return false;
        if (InCircle(PlayerPos, P("ability_range")).Count == 0)
        {
            KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.4f, "Dinleyen yok", KitFx.Cyan, 5f);
            return false; // bekleme baslamaz
        }

        int cuts = KirikAkorBeste.AbilityCuts(beste.Distinct, Mathf.RoundToInt(P("ability_base_cuts")), Mathf.RoundToInt(P("ability_max_cuts")));
        Vector2 aim = Aim;
        float t = P("ability_delay_1");
        LastBestePlanned = cuts;
        BesteCutsFired = 0;
        BesteHits = 0;
        besteCutsLeft = cuts;
        for (int i = 0; i < cuts; i++)
        {
            int index = i;
            // Dizi suresince hasar alinirsa kalan kesikler duser (Dash serbest: kilicla kacarak calinir).
            Schedule(t, () => FireBesteCut(index, aim), cancelOnDodge: false, cancelOnHurt: true);
            t += Gap(i + 1);
        }
        KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.6f, "KIRIK BESTE", KitFx.Violet, 7f);
        RefreshStatus();
        return true;
    }

    /// <summary>Kesikler arasi duzensiz araliklar (tanimda); dizinin disinda son aralik tekrarlanir.</summary>
    private float Gap(int n)
    {
        int k = Mathf.Clamp(n, 1, 4);
        return P("ability_gap_" + k);
    }

    private void FireBesteCut(int index, Vector2 aim)
    {
        if (besteCutsLeft > 0) besteCutsLeft--;
        if (!PlayerAlive) { RefreshStatus(); return; }
        float swing = index == 0 ? 0f : (index % 2 == 1 ? 1f : -1f) * P("ability_cut_swing");
        Vector2 dir = Rotate(aim, swing);
        Vector2 origin = PlayerPos;
        float range = P("ability_cut_range");
        float arc = P("ability_cut_arc");
        float damage = BaseHit * P("ability_cut_damage");

        cutTargets.Clear();
        cutTargets.AddRange(InCone(origin, dir, range, arc));
        for (int i = 0; i < cutTargets.Count; i++) if (Hurt(cutTargets[i], damage)) BesteHits++;
        cutTargets.Clear();
        BesteCutsFired++;

        KitArcFlash.Spawn(fxRoot, origin, dir, range, arc, index % 2 == 0 ? KitFx.Violet : KitFx.Cyan, 0.2f, 0.85f);
        KitFx.PlayNote(14 + (index * 5) % 12, 0.3f);
        RefreshStatus();
    }

    protected override void OnPendingCancelled()
    {
        if (besteCutsLeft <= 0) return;
        besteCutsLeft--;
        if (besteCutsLeft == 0 && PlayerObject != null)
            KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.4f, "Beste kesildi", KitFx.Cyan, 5f);
        RefreshStatus();
    }

    // ───────────────────────── yardimcilar ─────────────────────────
    private static Vector2 Rotate(Vector2 v, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad;
        float c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    private static void SortByDistance(List<EnemyBase> list, Vector2 origin)
    {
        list.Sort((a, b) => ((Vector2)a.transform.position - origin).sqrMagnitude.CompareTo(((Vector2)b.transform.position - origin).sqrMagnitude));
    }

    /// <summary>Tekrarsiz Beste: beste esikte ya da ustundeyken acik. Yalniz bu guc kapanir/acilir.</summary>
    private void UpdateMythic()
    {
        bool want = layers.mythic && beste.Distinct >= Mathf.RoundToInt(P("mythic_min_distinct"));
        if (want == mythicActive) return;
        mythicActive = want;
        if (PlayerObject != null)
            KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.9f, want ? "TEKRARSIZ BESTE" : "BESTE KAPANDI", want ? KitFx.Violet : KitFx.Cyan, 6f);
    }

    private void RefreshStatus()
    {
        string s = string.Empty;
        if (layers.akort) s = beste.Distinct > 0 ? "Beste ×" + beste.Distinct : "Beste";
        if (beste.ForgivePending) s += " · Kayan";
        if (mythicActive) s += " · Tekrarsız";
        if (besteCutsLeft > 0) s += " · Kırık Beste";
        SetStatus(s);
    }

    public override void Dispose()
    {
        beste.Reset();
        cutTargets.Clear();
        mythicActive = false;
        besteCutsLeft = 0;
        nextCutTime = 0f;
        Disposed = true;
    }
}
