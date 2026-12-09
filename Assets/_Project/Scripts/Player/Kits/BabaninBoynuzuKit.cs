using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Babanin Boynuzu kiti (K20, DANISMAN TASLAGI): agir taahhut, baski ve yikici guc. Alinan ve Verilen ayni kit.
///  - Akort "Baski": gercek agir isabet ya da kazanilan Clash rakibe yuk ekler (ust sinirli, omurlu). Agir isabet hedefte
///    onceden biriken yuk basina ek ikincil hasar verir.
///  - Ses "Boynuz Darbesi": yuksek Tempoda yuku dolan rakip gecikmeli agir ikincil darbe yer, ardindaki az sayida rakibe
///    tasar; yuk sifirlanir (sonsuz zincir yok).
///  - Aktif "Kok Salis": oyuncunun cevresini bicer, her rakibe yuk ekler. Dash bozar, hasar bozmaz.
///  - Aclik "Ocak": yuksek Tempo ve surdurulen agir isabet serisi; acikken agir isabet daha cok yuk ve daha yuksek sinir.
/// Kirik savunma okumaz (Coken Yildiz'in kimligi). Butun hasar Hurt ile.
/// </summary>
public sealed class BabaninBoynuzuKit : WeaponKitBehaviour
{
    private readonly BoynuzPressure pressure = new BoynuzPressure();
    private readonly BoynuzHunger hunger = new BoynuzHunger();
    private readonly HashSet<EnemyBase> heavyThisAttack = new HashSet<EnemyBase>();
    private readonly List<EnemyBase> work = new List<EnemyBase>();

    private int heavyAttackId = -1;
    private bool mythicActive;
    private bool abilityPending;

    public override string KitId => WeaponKitCatalog.BabaninBoynuzu;

    // ───────────────────────── test erisimi (Play Mode denetimleri; Editor derlemesi internal goremez) ─────────────────────────
    public static BabaninBoynuzuKit TestActive { get; private set; }
    public int TestStacks(EnemyBase e) => e != null ? pressure.Get(ThreatBridge.EntityId(e), Time.time) : 0;
    public bool TestMythicActive => mythicActive;
    public int TestStreak => hunger.Streak;
    public bool TestAbilityPending => abilityPending;
    public int TestBursts { get; private set; }
    public int TestDealtCount { get; private set; }
    public float TestLastDealt { get; private set; }
    public float TestLastBonus { get; private set; }
    public void TestResetCounters() { TestBursts = 0; TestDealtCount = 0; TestLastDealt = 0f; TestLastBonus = 0f; }

    private int Cap => BoynuzRules.Cap(mythicActive, Mathf.RoundToInt(P("akort_cap")), Mathf.RoundToInt(P("mythic_cap_bonus")));

    protected override void OnInitialized()
    {
        TestActive = this;
        RefreshStatus();
    }

    protected override void OnLayersChanged(KitLayers old)
    {
        if (!layers.akort) { pressure.Clear(); hunger.Fail(); }
        if (!layers.ability && abilityPending) { CancelPending(); abilityPending = false; }
        UpdateMythic();
        RefreshStatus();
    }

    // ───────────────────────── olgular ─────────────────────────
    public override void HandleFact(CombatFact fact)
    {
        if (!layers.akort) return;
        switch (fact.kind)
        {
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm:
                if (fact.subject is EnemyBase clashed && !clashed.IsDying && Once(fact.rootId, "clash"))
                    AddPressure(clashed, Mathf.RoundToInt(P("akort_gain")), fact.rootId, Aim);
                break;
            case CombatFactKind.PerfectParry:
                if (OathIs(BabaninBoynuzuKitDef.OathParry) && fact.subject is EnemyBase parried && !parried.IsDying && Once(fact.rootId, "siper"))
                {
                    AddPressure(parried, Mathf.RoundToInt(P("oath_siper_stacks")), fact.rootId, Aim);
                    Say("SİPER", KitFx.Cyan, 1.6f);
                }
                break;
            case CombatFactKind.DamageTaken:
            case CombatFactKind.HeavyDamageTaken:
                if (hunger.Fail()) { UpdateMythic(); RefreshStatus(); }
                break;
        }
    }

    // ───────────────────────── isabet ─────────────────────────
    public override void HandleAttackHit(PlayerAttackHitFeedbackData d)
    {
        if (!layers.akort || d.enemy == null || d.enemy.IsDying) return;
        bool heavy = d.isHeavyHit || (OathIs(BabaninBoynuzuKitDef.OathCadence) && d.isAccent);
        if (!heavy) return;
        if (d.attackId != heavyAttackId)
        {
            heavyAttackId = d.attackId;
            heavyThisAttack.Clear();
            // Saldiri basina bir seri adimi: gercek agir isabet Ocak serisini besler.
            hunger.HeavyLanded();
            UpdateMythic();
        }
        if (heavyThisAttack.Contains(d.enemy)) return;
        long root = AttackRoot();
        int id = ThreatBridge.EntityId(d.enemy);
        if (!Once(root, "baski:" + id)) return;
        heavyThisAttack.Add(d.enemy);

        float now = Time.time;
        int before = pressure.Get(id, now);
        if (before > 0)
        {
            float mult = OathIs(BabaninBoynuzuKitDef.OathOverdrive) && TierIndex >= Mathf.RoundToInt(P("oath_kor_tier")) ? P("oath_kor_mult") : 1f;
            float bonus = BoynuzRules.PressureBonus(BaseHit, before, P("akort_per_stack"), mult);
            if (Deal(d.enemy, bonus)) TestLastBonus = bonus;
        }
        int gain = BoynuzRules.Gain(mythicActive, Mathf.RoundToInt(P("akort_gain")), Mathf.RoundToInt(P("mythic_gain")));
        Vector2 dir = (Vector2)d.enemy.transform.position - PlayerPos;
        AddPressure(d.enemy, gain, root, dir);
        RefreshStatus();
    }

    public override void HandleSwingFinished(PlayerSwingResult r)
    {
        if (!layers.akort || r.anyHit) return;
        // Iskalanan savurus agir taahhut serisini bozar (bos savurus yuk vermez, Ocak'i sondurur).
        if (hunger.Fail()) { UpdateMythic(); RefreshStatus(); }
    }

    /// <summary>Yuk ekler; Ses acik ve Tempo yuksekse dolan yuk gecikmeli Boynuz Darbesi'ne doner (kok basina bir).</summary>
    private void AddPressure(EnemyBase enemy, int amount, long root, Vector2 dir)
    {
        if (enemy == null || enemy.IsDying || amount <= 0) return; // olen rakip baski biriktirmez, kok basina Boynuz hakkini da harcamaz
        float now = Time.time;
        int id = ThreatBridge.EntityId(enemy);
        int cap = Cap;
        int stacks = pressure.Add(id, amount, cap, now, P("akort_life"));
        if (stacks < cap || !layers.ses || TierIndex < Mathf.RoundToInt(P("ses_min_tier"))) return;
        if (!Once(root, "boynuz")) return;
        pressure.Consume(id, now);
        if (dir.sqrMagnitude < 0.0001f) dir = Aim;
        dir.Normalize();
        Say("BOYNUZ", KitFx.Violet, 1.8f);
        Schedule(P("ses_delay"), () => HornBlow(enemy, dir));
    }

    private void HornBlow(EnemyBase target, Vector2 dir)
    {
        if (target == null || target.IsDying) return;
        Vector2 at = target.transform.position;
        Deal(target, BaseHit * P("ses_burst"));
        work.Clear();
        work.AddRange(InCone(at, dir, P("ses_splash_range"), P("ses_splash_arc"), target));
        SortByDistance(work, at);
        int max = Mathf.RoundToInt(P("ses_splash_max"));
        float splash = BaseHit * P("ses_splash");
        for (int i = 0; i < work.Count && i < max; i++) Deal(work[i], splash);
        TestBursts++;
        KitArcFlash.Spawn(fxRoot, at, dir, P("ses_splash_range"), P("ses_splash_arc"), KitFx.Violet, 0.26f, 0.9f);
        KitFx.PlayNote(2, 0.4f);
    }

    public override void Tick(float now)
    {
        if (pressure.Expire(now) > 0) RefreshStatus();
        // Tempo dususu Ocak'i kapatabilir (kosul bozulunca yalniz Mitik guc kapanir).
        UpdateMythic();
    }

    // ───────────────────────── aktif: Kok Salis ─────────────────────────
    public override bool TryActivateAbility(float now)
    {
        if (!layers.ability || abilityPending || !PlayerAlive) return false;
        if (InCircle(PlayerPos, P("ability_radius")).Count == 0) return false;
        abilityPending = true;
        float windup = P("ability_windup");
        KitArcFlash.Spawn(fxRoot, PlayerPos, Vector2.right, P("ability_radius"), 360f, KitFx.Violet, windup, 0.35f);
        Say("KÖK SALIŞ", KitFx.Violet, 1.7f);
        // Agir taahhut: hasar almak bozmaz, yalniz Dash bozar.
        Schedule(windup, Sweep, cancelOnDodge: true, cancelOnHurt: false);
        RefreshStatus();
        return true;
    }

    private void Sweep()
    {
        abilityPending = false;
        Vector2 at = PlayerPos;
        work.Clear();
        work.AddRange(InCircle(at, P("ability_radius")));
        SortByDistance(work, at);
        int max = Mathf.RoundToInt(P("ability_max_targets"));
        float damage = BaseHit * P("ability_damage");
        int stacks = Mathf.RoundToInt(P("ability_stacks"));
        var hit = new List<EnemyBase>();
        for (int i = 0; i < work.Count && i < max; i++) hit.Add(work[i]);
        for (int i = 0; i < hit.Count; i++)
        {
            Deal(hit[i], damage);
            if (hit[i] != null && !hit[i].IsDying)
            {
                // Yetenek yuku dogrudan Boynuz Darbesi dogurmaz (zincir yok); sonraki gercek agir isabet tetikler.
                int id = ThreatBridge.EntityId(hit[i]);
                pressure.Add(id, stacks, Cap, Time.time, P("akort_life"));
            }
        }
        KitArcFlash.Spawn(fxRoot, at, Vector2.right, P("ability_radius"), 360f, KitFx.Cyan, 0.3f, 1f);
        KitFx.PlayNote(0, 0.4f);
        RefreshStatus();
    }

    protected override void OnPendingCancelled()
    {
        if (!abilityPending) return;
        abilityPending = false;
        Say("KÖK KOPTU", KitFx.Violet, 1.5f);
        RefreshStatus();
    }

    // ───────────────────────── yardimcilar ─────────────────────────
    private long AttackRoot()
    {
        if (combat == null) return 0;
        long r = combat.CurrentAttackRoot;
        return r != 0 ? r : combat.LiveAttackRoot;
    }

    private bool Deal(EnemyBase e, float health)
    {
        if (!Hurt(e, health)) return false;
        TestDealtCount++;
        TestLastDealt = health;
        return true;
    }

    private static void SortByDistance(List<EnemyBase> list, Vector2 from)
    {
        list.Sort((a, b) => ((Vector2)a.transform.position - from).sqrMagnitude.CompareTo(((Vector2)b.transform.position - from).sqrMagnitude));
    }

    private void UpdateMythic()
    {
        bool want = hunger.Active(layers.mythic, TierIndex, Mathf.RoundToInt(P("mythic_min_tier")), Mathf.RoundToInt(P("mythic_min_streak")));
        if (want == mythicActive) return;
        mythicActive = want;
        if (PlayerObject != null) Say(want ? "OCAK" : "OCAK SÖNDÜ", want ? KitFx.Violet : KitFx.Cyan, 1.9f);
        RefreshStatus();
    }

    private void RefreshStatus()
    {
        string s = layers.akort ? (pressure.TrackedCount > 0 ? "Baskı · " + pressure.TrackedCount + " rakip" : "Baskı") : string.Empty;
        if (mythicActive) s += " · Ocak";
        if (abilityPending) s += " · Kök Salış";
        SetStatus(s);
    }

    public override void Dispose()
    {
        pressure.Clear();
        hunger.Fail();
        heavyThisAttack.Clear();
        work.Clear();
        mythicActive = false;
        abilityPending = false;
        if (TestActive == this) TestActive = null;
    }
}
