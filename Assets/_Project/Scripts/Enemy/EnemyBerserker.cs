using UnityEngine;

/// <summary>
/// Vahsi (Berserker) - yeni arketip (F3, belge 10.2). Egitimli (elitte Veteran). Uc darbelik guclu zincir: zincir boyunca
/// sarsilmaz (kisa sendeleme zinciri kesmez; yalniz gard/denge kirilmasi, parry'nin uzun sersemlemesi keser), son darbe
/// agir ve parry'lenmez (carpisilir), ardindan buyuk aciklik. Uzaklasana atilma. Gardi yoktur; dengesi yuksektir.
/// Gorunus (Hat 3D, Docs/design/vahsi-dev.md): "Zemberek" -- gogsunde acik zemberek, sirtinda donen kurma anahtari, uzun sapli satir,
/// kadran yuzlu migfer (enemy_mainspring). Prefab hala Footman varyantidir; yeni gorunumde govde CharacterVisualCatalog'dan gelir.
/// Hat 3D yarik zekasi: kenardan cekinmez (HeedsRiftEdge = false). Zemberegi bosalana kadar durmaz; zincirin sonunda
/// kenarda soluklanan Vahsi, agir darbeyle yariga gonderilebilir.
/// V3 P6 (tasarim 6.1, 6.3): genis supurme ve sicrayip ezme (inis dairesi uyari aninda kilitlenir; govde havada tasinir,
/// inis alan darbesi). Elit momentum ofkesi (MomentumRage): oyuncuya inen darbeler, normal Parry'ye dayanan zincir ve
/// zirhla alinan darbeler ofke biriktirir; kazanilan Clash momentumu da acar; ofke etkinken ofke zinciri secilir.
/// </summary>
public class EnemyBerserker : EnemyBrain, IVisualSpinRate
{
    [Header("Vahsi")]
    [Tooltip("Zincir sirasinda bu sureden kisa sersemlemeler zinciri kesmez.")]
    public float chainArmorThreshold = 0.9f;
    [Tooltip("Zincir sonu acikliginda alinan denge hasari carpani (buyuk aciklik).")]
    public float openingBalanceMultiplier = 1.6f;

    private float openingUntil = -1f;
    // V3 P6 sicrayip ezme: inis noktasi uyari aninda sabitlenir (sonra yeniden nisan yok).
    private Vector2 leapTarget;
    // V3 P6 elit momentum ofkesi.
    private readonly MomentumRage rage = new MomentumRage();
    private bool rageShown;

    protected override EnemyArchetype Archetype => EnemyArchetype.Berserker;
    /// <summary>Hat 3D: Zemberek kenari umursamaz (yariga kendiliginden dusmez; collider kati engeldir).</summary>
    protected override bool HeedsRiftEdge => false;

    private static RageRules Rage => CombatCore.Rules.enemy.rage;

    private bool InChain
    {
        get
        {
            AttackDefinition m = CurrentMove;
            if (m != null && (m.id == "chain1" || m.id == "chain2" || m.id == "chain3" || m.id == "charge"
                    || m.id.StartsWith("rage_", System.StringComparison.Ordinal)))
                return BrainState == EnemyBrainState.Prepare || BrainState == EnemyBrainState.Commit || (BrainState == EnemyBrainState.Recover && !string.IsNullOrEmpty(m.followUpId));
            return !string.IsNullOrEmpty(Machine.PendingFollowUpId);
        }
    }

    private float EnemySideMomentum =>
        CombatCore.Momentum != null ? -CombatCore.Momentum.Value(ThreatBridge.EntityId(this), Time.time) : 0f;

    /// <summary>Ofke etkin mi (yalniz elit; gozlenebilir sonuclardan).</summary>
    public bool RageActive => IsElite && rage.Active(Time.time, EnemySideMomentum, Rage);

    protected override void Start()
    {
        base.Start();
        deathDelay = ResolveDeathAnimationDelay(0.8f);
    }

    protected override void Update()
    {
        base.Update();
        if (IsDying) return;
        bool on = RageActive;
        if (on && !rageShown)
        {
            // Gorunur ofke: zirh parlamasi + kisa metin (elit kimligi gorulur; zar degil).
            EnemyStateFeedback.EnsureFor(gameObject)?.ShowState(EnemyStateFeedbackType.Armor, 1.2f);
            CombatCallout.Show(CalloutCatalog.BerserkRage, transform.position + Vector3.up * 1.8f);
        }
        rageShown = on;
    }

    protected override void ModifyContext(ref BrainContext context)
    {
        context.rageActive = RageActive;
    }

    protected override void OnMovePrepare(AttackDefinition move, float windup)
    {
        if (move != null && move.requiresRage) rage.Spend(); // ofke zinciri basladi: birikim harcanir
    }

    protected override float MoveDamage(AttackDefinition move)
    {
        float baseDamage = enemyData != null ? enemyData.damage : 16f;
        return GetEffectiveDamage(baseDamage) * Mathf.Max(0f, move.damageMultiplier);
    }

    // ───────────────────────── sicrayip ezme ─────────────────────────

    protected override void TelegraphAttackMove(AttackDefinition move, float windup)
    {
        if (move.id != "leap_slam") { base.TelegraphAttackMove(move, windup); return; }
        Vector2 self = transform.position;
        Vector2 target = PlayerTransform != null ? (Vector2)PlayerTransform.position : self + Aim * move.lungeDistance;
        Vector2 to = target - self;
        // Sicrama en cok atilma mesafesi kadar: inis dairesi gercek inis noktasinda (isaretle ayni merkez).
        if (to.magnitude > move.lungeDistance) to = to.normalized * move.lungeDistance;
        // S33: atilma (DashFixed) engelin onunde durur; inis noktasi ve isaret de orada (engel asilmaz, isaret yalan soylemez).
        if (to.sqrMagnitude > 0.0001f) to = to.normalized * Motor.DashReach(self, to, to.magnitude);
        leapTarget = self + to;
        Vector2 aim = to.sqrMagnitude > 0.0001f ? to.normalized : Aim;
        TelegraphMove(move, windup, aim, to.magnitude + move.reach, 30f);
        ThreatBridge.SetAreaCircle(CurrentThreatId, leapTarget, move.reach);
    }

    protected override float CommitLungeDistance(AttackDefinition move)
    {
        if (move.id == "leap_slam") return Vector2.Distance(transform.position, leapTarget);
        return base.CommitLungeDistance(move);
    }

    protected override Vector2 CommitLungeDirection(AttackDefinition move)
    {
        if (move.id == "leap_slam")
        {
            Vector2 to = leapTarget - (Vector2)transform.position;
            return to.sqrMagnitude > 0.0001f ? to.normalized : Aim;
        }
        return base.CommitLungeDirection(move);
    }

    protected override void OnLeadLungeStarted(AttackDefinition move)
    {
        if (move.id == "leap_slam") EmitCombatAction(EnemyCombatActionType.Dash, 1.4f); // sicrama (atilma klibi + iz)
    }

    // ───────────────────────── ofke ─────────────────────────

    protected override void OnSwingResult(AttackDefinition move, EnemyPlayerHitResult result)
    {
        if (result.damaged && IsElite) rage.Gain(Rage.gainHit, Time.time, Rage);
        base.OnSwingResult(move, result);
    }

    protected override void OnParryReactionResolved(bool perfect, EnemyParryReactionPlan plan, bool broke)
    {
        if (!IsElite) return;
        // Perfect Parry (zincir chainSurvivesPerfect ile sursa bile) ve kirilma ofkeyi sondurur; yalniz normal Parry'ye dayanan
        // zincir ofke biriktirir (MomentumRage.OnParried).
        rage.OnParried(perfect, plan.interrupt, broke, Time.time, Rage);
    }

    protected override void OnClashChainCut() { rage.Clear(); }

    protected override void OnHitResolved(EnemyDamageResult result)
    {
        if (!IsElite || result.isSecondary || result.ignored) return;
        if (result.didBreak || result.guardBroke) { rage.Clear(); return; }
        // Zirhla alinan darbe (taahhutlu zincir, zirhli karsilik) ofke biriktirir.
        AttackDefinition m = CurrentMove;
        if (m != null && (m.superArmor || m.armorDuringWindup) && IsCommitted) rage.Gain(Rage.gainArmoredHit, Time.time, Rage);
    }

    protected override bool AcceptStun(float duration)
    {
        // Parry tepkisinin sersemlemesi kabul edilir. V3 P4: normal Parry zinciri kesmez (hamle verisi chainSurvivesParry:
        // gard baskisi + zayiflama, sersemleme yok); Perfect Parry ve kirilmalar keser.
        if (!IsBreakStunPending && !InParryReaction && InChain && duration < chainArmorThreshold)
            return false;
        return base.AcceptStun(duration);
    }

    protected override void OnMoveRecover(AttackDefinition move)
    {
        if (move.id == "chain3" || move.id == "rage_finisher" || move.id == "leap_slam")
        {
            openingUntil = Time.time + move.recovery;
            CombatCallout.Show(CalloutCatalog.BerserkWinded, transform.position + Vector3.up * 1.6f);
        }
    }

    [Header("Kurma anahtari (gorunum)")]
    [Tooltip("Ofkede (elit) sirttaki kurma anahtarinin hiz carpani.")]
    public float keySpinRage = 2.6f;
    [Tooltip("Zincir ve hucum sirasinda kurma anahtarinin hiz carpani.")]
    public float keySpinChain = 1.6f;

    /// <summary>
    /// Kurma anahtari durumu okutur: zincirde hizlanir, ofkede daha da hizlanir, zincir sonu acikliginda durur ("bosaldi,
    /// simdi senin"). Kullanici karari 2026-12-05 (vahsi-dev.md acik karar 5). Yalniz gorunum.
    /// </summary>
    public float VisualSpinRate =>
        IsDying || Time.time < openingUntil ? 0f : RageActive ? keySpinRage : InChain ? keySpinChain : 1f;

    public override float BalanceDamageMultiplierFor(Vector2 hitDirection) =>
        Time.time < openingUntil ? openingBalanceMultiplier : 1f;

    protected override void OnDeathAnimationStart()
    {
        base.OnDeathAnimationStart();
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }
}
