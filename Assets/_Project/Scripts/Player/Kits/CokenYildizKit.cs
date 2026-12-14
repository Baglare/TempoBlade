using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Coken Yildiz kiti (K20): rakibin savunmasini yenen savas cekici.
///  - Akort "Catlak": savunmasi KIRIK rakibe (denge kirik, gard kirik ya da cifte kirilma acikligi; dusmandan okunur)
///    gercek isabet ek ikincil hasar verir. Savunmayi kiran saldiri (ayni kok) Catlak almaz.
///  - Ses "Sarsinti": yuksek Tempoda agir vurus cevredeki rakiplerin dengesine sinirli ikincil baski yapar (kirmaz).
///    S14: garda inen agir vurus da tetikler (kalkik gardin yuttugu isabet ve aktif blok); taban, savunmadan onceki hasar.
///  - Aktif "Yildiz Dususu": taahhutlu hazirliktan sonra onde alan darbesi; kirik rakibe daha sert.
///  - Aclik "Enkaz": oyuncunun kirdigi savunma acligi acar; acikken her yeni kirilma sinirli sok dalgasi dogurur.
/// Kit kirik savunma URETMEZ; kirilma anlari birincil GuardBroken / BalanceBroken olgularindan okunur.
/// </summary>
public sealed class CokenYildizKit : WeaponKitBehaviour
{
    private readonly CokenYildizHunger hunger = new CokenYildizHunger();
    private readonly Dictionary<EnemyBase, long> breakRoots = new Dictionary<EnemyBase, long>();
    private readonly HashSet<EnemyBase> pressureBroken = new HashSet<EnemyBase>();
    private readonly HashSet<EnemyBase> catlakThisAttack = new HashSet<EnemyBase>();
    private readonly List<EnemyBase> work = new List<EnemyBase>();
    private readonly List<EnemyBase> prune = new List<EnemyBase>();

    private int catlakAttackId = -1;
    private int sarsintiAttackId = -1;
    private bool abilityPending;
    private Vector2 abilityPoint;
    private float nextPrune;

    public override string KitId => WeaponKitCatalog.CokenYildiz;

    // ───────────────────────── test erisimi (Play Mode denetimleri; Editor derlemesi internal goremez) ─────────────────────────
    public static CokenYildizKit TestActive { get; private set; }
    public bool TestHungerActive => hunger.Active;
    public bool TestAbilityPending => abilityPending;
    public int TestCatlakCount { get; private set; }
    public int TestSarsintiCount { get; private set; }
    /// <summary>S14 test: garda inen (yutulan ya da bloklanan) agir vurusun Sarsinti sayisi ve son Sarsinti tabani.</summary>
    public int TestSarsintiGuardCount { get; private set; }
    public float TestLastSarsintiBasis { get; private set; }
    public int TestEnkazWaves { get; private set; }
    public int TestDealtCount { get; private set; }
    public float TestLastDealt { get; private set; }
    public float TestLastCatlak { get; private set; }
    public void TestResetCounters()
    {
        TestCatlakCount = 0; TestSarsintiCount = 0; TestSarsintiGuardCount = 0; TestLastSarsintiBasis = 0f; TestEnkazWaves = 0; TestDealtCount = 0; TestLastDealt = 0f; TestLastCatlak = 0f;
    }
    /// <summary>Test: hedefin savunmasi kitin gozunde kirik mi.</summary>
    public static bool TestIsOpen(EnemyBase e) => IsOpen(e);

    protected override void OnInitialized()
    {
        TestActive = this;
        RefreshStatus();
    }

    protected override void OnLayersChanged(KitLayers old)
    {
        if (!layers.mythic) hunger.Reset();
        if (!layers.akort) { breakRoots.Clear(); pressureBroken.Clear(); }
        if (!layers.ability && abilityPending) { CancelPending(); abilityPending = false; }
        RefreshStatus();
    }

    private static bool IsOpen(EnemyBase e)
    {
        if (e == null || e.IsDying) return false;
        EnemyDefenseController def = e.Defense;
        return def != null && CokenYildizRules.IsOpen(def.IsBroken, def.IsGuardBroken, def.InDoubleBreakOpening);
    }

    // ───────────────────────── olgular: kirilma anlari ─────────────────────────
    public override void HandleFact(CombatFact fact)
    {
        // S14: aktif blok isabet olayi (OnAttackHit) uretmez; agir vurus bloga inse de Sarsinti dogar.
        if (fact.kind == CombatFactKind.AttackBlocked)
        {
            if (layers.akort && fact.subject is EnemyBase blocker && !blocker.IsDying && combat != null
                && combat.TryGetLiveStrike(out bool heavy, out float preDefense))
                TrySarsinti(blocker, heavy, false, CokenYildizRules.SarsintiBasis(0f, true, preDefense), fact.rootId, true);
            return;
        }
        if (fact.kind != CombatFactKind.GuardBroken && fact.kind != CombatFactKind.BalanceBroken) return;
        var enemy = fact.subject as EnemyBase;
        if (enemy == null) return;
        // Yalniz oyuncunun kirdigi savunma: oyuncunun dogrudan darbesi / Clash'i (son vuran oyuncu) ya da savunma urunu.
        bool byPlayer = fact.defenseOutcome || (PlayerObject != null && enemy.LastHitInstigator == PlayerObject);
        if (!byPlayer) return;

        if (layers.akort)
        {
            breakRoots[enemy] = fact.rootId;
            if (fact.pressureBreak) pressureBroken.Add(enemy);
            else pressureBroken.Remove(enemy);
        }

        if (layers.mythic && Once(fact.rootId, "enkaz"))
        {
            bool wave = hunger.RegisterBreak(Time.time, P("enkaz_window"));
            if (wave)
            {
                Vector2 at = enemy.transform.position;
                EnemyBase source = enemy;
                Schedule(P("enkaz_delay"), () => Wreckage(at, source));
            }
            else Say("ENKAZ", KitFx.Violet, 1.9f);
            RefreshStatus();
        }
    }

    private void Wreckage(Vector2 at, EnemyBase source)
    {
        if (!layers.mythic) return;
        work.Clear();
        work.AddRange(InCircle(at, P("enkaz_radius"), source));
        SortByDistance(work, at);
        int max = Mathf.RoundToInt(P("enkaz_max_targets"));
        float damage = BaseHit * P("enkaz_damage");
        float stability = BaseHit * P("enkaz_stability");
        for (int i = 0; i < work.Count && i < max; i++) Deal(work[i], damage, stability);
        TestEnkazWaves++;
        KitArcFlash.Spawn(fxRoot, at, Vector2.right, P("enkaz_radius"), 360f, KitFx.Violet, 0.3f, 0.8f);
        KitFx.PlayNote(3, 0.35f);
    }

    // ───────────────────────── isabet ─────────────────────────
    public override void HandleAttackHit(PlayerAttackHitFeedbackData d)
    {
        if (!layers.akort || d.enemy == null || d.enemy.IsDying) return;
        long root = AttackRoot();
        int id = ThreatBridge.EntityId(d.enemy);

        // Catlak: acikligi degerlendiren isabet (hedef ve saldiri basina bir).
        if (d.attackId != catlakAttackId) { catlakAttackId = d.attackId; catlakThisAttack.Clear(); }
        long breakRoot;
        if (!breakRoots.TryGetValue(d.enemy, out breakRoot)) breakRoot = 0;
        bool open = IsOpen(d.enemy);
        if (!open) { breakRoots.Remove(d.enemy); pressureBroken.Remove(d.enemy); }
        if (CokenYildizRules.CatlakApplies(open, root, breakRoot) && !catlakThisAttack.Contains(d.enemy)
            && Once(root, "catlak:" + id))
        {
            catlakThisAttack.Add(d.enemy);
            float mult = 1f;
            if (OathIs(CokenYildizKitDef.OathOverdrive) && TierIndex >= Mathf.RoundToInt(P("oath_cokus_tier"))) mult *= P("oath_cokus_mult");
            if (OathIs(CokenYildizKitDef.OathParry) && pressureBroken.Contains(d.enemy)) mult *= P("oath_kalkan_mult");
            float bonus = CokenYildizRules.CatlakBonus(d.healthDamage, P("catlak_damage"), mult);
            if (Deal(d.enemy, bonus, 0f))
            {
                TestCatlakCount++;
                TestLastCatlak = bonus;
                Vector2 p = d.enemy.transform.position;
                KitArcFlash.Spawn(fxRoot, p, d.direction, 0.7f, 360f, KitFx.Cyan, 0.18f, 0.9f);
            }
        }

        // Sarsinti: agir vurusun cevresel denge baskisi (saldiri basina bir). S14: gardin yuttugu isabette taban, savunmadan
        // onceki hasardir (eskiden can hasari 0 oldugu icin tetiklenip etkisiz kaliyordu).
        if (d.attackId != sarsintiAttackId)
        {
            float pre = combat != null ? Mathf.Max(0f, d.damageMultiplier) * combat.GetEffectiveDamage() : 0f;
            if (TrySarsinti(d.enemy, d.isHeavyHit, d.isAccent, CokenYildizRules.SarsintiBasis(d.healthDamage, d.guardAbsorbed, pre), root, d.guardAbsorbed))
                sarsintiAttackId = d.attackId;
        }
    }

    private bool TrySarsinti(EnemyBase center, bool heavy, bool accent, float basis, long root, bool onGuard)
    {
        bool dovum = OathIs(CokenYildizKitDef.OathCadence);
        if (!CokenYildizRules.SarsintiTriggers(layers.ses, TierIndex, Mathf.RoundToInt(P("ses_min_tier")), heavy, accent, dovum))
            return false;
        if (basis <= 0f || !Once(root, "sarsinti")) return false;
        Vector2 at = center.transform.position;
        work.Clear();
        work.AddRange(InCircle(at, P("ses_radius"), center));
        SortByDistance(work, at);
        int max = Mathf.RoundToInt(P("ses_max_targets"));
        float hp = basis * P("ses_health");
        float stab = basis * P("ses_stability");
        for (int i = 0; i < work.Count && i < max; i++) Deal(work[i], hp, stab);
        TestSarsintiCount++;
        if (onGuard) TestSarsintiGuardCount++;
        TestLastSarsintiBasis = basis;
        KitArcFlash.Spawn(fxRoot, at, Vector2.right, P("ses_radius"), 360f, KitFx.Cyan, 0.22f, 0.55f);
        return true;
    }

    public override void Tick(float now)
    {
        if (layers.mythic && hunger.Expire(now, P("enkaz_window")))
        {
            Say("ENKAZ SÖNDÜ", KitFx.Cyan, 1.9f);
            RefreshStatus();
        }
        if (now >= nextPrune)
        {
            nextPrune = now + 1f;
            prune.Clear();
            foreach (KeyValuePair<EnemyBase, long> kv in breakRoots) if (!IsOpen(kv.Key)) prune.Add(kv.Key);
            for (int i = 0; i < prune.Count; i++) { breakRoots.Remove(prune[i]); pressureBroken.Remove(prune[i]); }
            pressureBroken.RemoveWhere(e => e == null || !breakRoots.ContainsKey(e));
        }
    }

    // ───────────────────────── aktif: Yildiz Dususu ─────────────────────────
    public override bool TryActivateAbility(float now)
    {
        if (!layers.ability || abilityPending || !PlayerAlive) return false;
        Vector2 from = PlayerPos;
        Vector2 point = from + KitFx.ClampToWalls(from, Aim * P("ability_offset"));
        if (InCircle(point, P("ability_radius") + P("ability_reach_margin")).Count == 0) return false;
        abilityPending = true;
        abilityPoint = point;
        float windup = P("ability_windup");
        KitArcFlash.Spawn(fxRoot, point, Vector2.right, P("ability_radius"), 360f, KitFx.Violet, windup, 0.35f);
        Say("YILDIZ DÜŞÜŞÜ", KitFx.Violet, 1.7f);
        Schedule(windup, StarFall, cancelOnDodge: true, cancelOnHurt: true);
        RefreshStatus();
        return true;
    }

    private void StarFall()
    {
        abilityPending = false;
        work.Clear();
        work.AddRange(InCircle(abilityPoint, P("ability_radius")));
        SortByDistance(work, abilityPoint);
        int max = Mathf.RoundToInt(P("ability_max_targets"));
        float baseDamage = BaseHit * P("ability_damage");
        for (int i = 0; i < work.Count && i < max; i++)
        {
            EnemyBase e = work[i];
            Deal(e, baseDamage * (IsOpen(e) ? P("ability_broken_mult") : 1f), 0f);
        }
        KitArcFlash.Spawn(fxRoot, abilityPoint, Vector2.right, P("ability_radius"), 360f, KitFx.Cyan, 0.3f, 1f);
        KitFx.PlayNote(0, 0.45f);
        RefreshStatus();
    }

    protected override void OnPendingCancelled()
    {
        if (!abilityPending) return;
        abilityPending = false;
        Say("DÜŞÜŞ BOZULDU", KitFx.Violet, 1.5f);
        RefreshStatus();
    }

    // ───────────────────────── yardimcilar ─────────────────────────
    private long AttackRoot()
    {
        if (combat == null) return 0;
        long r = combat.CurrentAttackRoot;
        return r != 0 ? r : combat.LiveAttackRoot;
    }

    private bool Deal(EnemyBase e, float health, float stability)
    {
        if (!Hurt(e, health, stability)) return false;
        TestDealtCount++;
        TestLastDealt = health;
        return true;
    }

    private static void SortByDistance(List<EnemyBase> list, Vector2 from)
    {
        list.Sort((a, b) => ((Vector2)a.transform.position - from).sqrMagnitude.CompareTo(((Vector2)b.transform.position - from).sqrMagnitude));
    }

    private void RefreshStatus()
    {
        string s = layers.akort ? "Çatlak" : string.Empty;
        if (layers.mythic && hunger.Active) s += " · Enkaz";
        if (abilityPending) s += " · Yıldız Düşüşü";
        SetStatus(s);
    }

    public override void Dispose()
    {
        hunger.Reset();
        breakRoots.Clear();
        pressureBroken.Clear();
        catlakThisAttack.Clear();
        work.Clear();
        abilityPending = false;
        if (TestActive == this) TestActive = null;
    }
}
