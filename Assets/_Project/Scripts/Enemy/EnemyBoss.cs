using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Boss - karar motorunda (Usta). Hamle listesi BossProfileSO'dan kurulur (EnemyMoveLibrary.BossMoves): her profil girdisi bir
/// bas hamle (profil agirligi, menzili, bekleme suresi) ve gerekiyorsa dizi adimlari. Secim UtilityBrain ile ve profil
/// agirliklariyla (cesitlilik bandi 0: butun gecerli hamleler agirligiyla); ayna boss Savas Okuyucu karsi taktiklerini
/// agirliga ekler. Her adim kendi uyarisi, taahhudu ve tehdit kimligiyle oynanir (yeni hedef secen alt darbe kendi uyarisini
/// alir). Profilsiz boss eski repertuvari kullanir: yakinda kombo, uzakta atilma, 2. fazda mermi halkasi.
/// V3 P8 (tasarim 6.4):
///  - Durumlar (BossStateRules): acik (saldiri sonrasi aciklik, kirik gard, toparlanma: savunmaz, hasar ve baski alir),
///    savunmaya hazir (ritim okumasiyla blok / Parry / Perfect Parry / siyrilma, gosterilmeden kullanilmaz; ardindan gorunur
///    kilitteki oyuncuya karsilik), taahhutlu (kendi saldirisi; keyfi savunma yok, fiziksel direnc: super zirh ve hamleye
///    ozgu Parry verisi). Rastgele dokunulmazlik yok (Insan golgesinin Adim'i gorunur siyrilmadir); her saldiriya otomatik
///    Parry yok.
///  - Parry tepkisi hamle verisinden (EnemyBrain.ApplyParryReaction): akiskan boss zinciri normal Parry'ye dayanir, Perfect
///    keser; ozel zincirin bas hamlesi Perfect'e de dayanir. Ard arda kontrol kisalir (ControlFatigue).
///  - Dallanan zincirler (EnemyBoss.Moves.cs, BossChainRules), cifte kirilma acikligi (EnemyBrain.HandleDoubleBreak),
///    istege bagli faz listesi (can esigi tek tetik degil), kapasiteye uygun cagirma.
///  - Senaryolu ara (giris 1.5 sn, faz gecisi 2 sn): hasar ve sersemleme yok, karar yok (IsInScriptedPause).
/// Hamle yurutmesi EnemyBoss.Moves.cs icinde.
/// </summary>
public partial class EnemyBoss : EnemyBrain, IParryReactive
{
    [Header("Boss Settings")]
    public float phase2HealthThreshold = 0.5f; // %50 Can
    public float moveSpeed = 3f;
    public float dashSpeed = 15f;

    [Header("Phase 1: Melee")]
    public float meleeAttackRange = 2f;
    public float meleeAttackCooldown = 0.5f;
    public float meleeWindup = 0.8f;
    public int comboCount = 3;

    [Header("Arc Visual")]
    [Tooltip("WeaponArcVisual component'i. Boss altındaki child'a eklenir. Sadece yakin dovus fazinda kullanilir.")]
    public WeaponArcVisual weaponArcVisual;

    [Header("Phase 2: Bullet Hell")]
    public GameObject projectilePrefab;
    public Transform firePoint;
    public int bulletBurstCount = 8;
    public float timeBetweenBursts = 0.2f;

    private const float IntroSeconds = 1.5f;
    private const float PhaseTransitionSeconds = 2f;

    private Rigidbody2D rb;
    private float maxHealth;
    private bool dead;
    private float scriptedUntil;
    private bool introLinePending;
    // Uzun dis sersemlemeler arasi en az sure (perk sersemletmesiyle devamli kilit yok).
    private readonly BreakLimiter longStunGap = new BreakLimiter(EnemyReactionRules.BossLongStunGap);

    // ── V3 P8 ──
    // Fazlar (BossPhaseRules): 0 = ilk faz. Sayaclar faz basindan.
    private readonly List<BossPhaseSpec> phases = new List<BossPhaseSpec>();
    private int phaseIndex;
    private float phaseStartedAt;
    private int phaseGuardBreaks;
    private int phaseDoubleBreaks;
    private int phaseSummonsDefeated;
    // Saldiri sonrasi acik pencere (aktif savunma yok).
    private float openUntil = float.NegativeInfinity;
    private readonly ControlFatigue fatigue = new ControlFatigue();
    private BossIdentity identity = BossIdentity.Auto;

    /// <summary>Faz gecisi basladi (yeni faz sirasi, senaryolu aranin suresi sn). Gorunum (faz gecisi klibi) buna baglanir.</summary>
    public event System.Action<int, float> OnPhaseBegan;

    /// <summary>Giris ve faz gecisi senaryolu aradir (perk savas hedefi zamanlayicilari durur).</summary>
    public override bool IsInScriptedPause => !dead && Time.time < scriptedUntil;
    public bool AllowParryExecute => false;

    protected override EnemyArchetype Archetype => EnemyArchetype.Boss;
    protected override bool BudgetExempt => true;
    protected override float VarietyBand => 0f;
    protected override float BaseMoveSpeed => moveSpeed;
    protected override float DetectRange => 99f;
    protected override float IdleTurnDegreesPerSecond => 360f;
    protected override float DecisionInterval => 0.1f;
    protected override void ApplyFacing(float targetX) { UpdateScaleFacing(targetX); }

    private static BossRules BossR => CombatCore.Rules.boss ?? new BossRules();

    private bool IsLaterPhase => phaseIndex > 0;
    private BossPhaseSpec CurrentPhase => phaseIndex >= 0 && phaseIndex < phases.Count ? phases[phaseIndex] : default;
    private bool HasNextPhase => phaseIndex + 1 < phases.Count;
    private BossPhaseSpec NextPhase => HasNextPhase ? phases[phaseIndex + 1] : default;

    /// <summary>Bossun gozlenebilir savunma durumu (acik / savunmaya hazir / taahhutlu / kirik).</summary>
    public BossDefenseState DefenseState
    {
        get
        {
            AttackDefinition m = CurrentMove;
            // Zincir adimlari arasinda da taahhutlu: siradaki adim belli, keyfi savunmaya gecmez (tasarim 6.4).
            return BossStateRules.Derive(BrainState, m == null || m.IsAttack, m != null && m.guardDuringWindup,
                Defense != null && Defense.IsGuardBroken, Defense != null && Defense.IsBroken, Time.time, openUntil,
                sequence.Count > 0);
        }
    }

    /// <summary>V3 P8: kimligin okuma profili (ayni ritim okumasi ve gosterilmeden kullanilmaz kurali).</summary>
    protected override EnemyDefenseProfile DefenseProfile
    {
        get
        {
            EnsureProfile();
            // V3 alan (asset tuzagi): eski mirrorSidestepChance okunmaz.
            float slip = profile != null ? profile.v3SlipThreshold : -1f;
            return BossIdentityRules.Profile(identity, BossR, IsHumanMirror, slip);
        }
    }

    /// <summary>
    /// Yalniz savunmaya hazir boss aktif savunur: acik (saldiri sonrasi aciklik, kirik gard), kirik ve taahhutlu (zincir
    /// adimlari arasi dahil) boss savunmaz.
    /// </summary>
    protected override bool ActiveDefenseLocked(float now) => AnvilBody || !BossStateRules.CanDefend(DefenseState); // Ors savunmaz, sayar

    /// <summary>Tekrar kontrol siniri: ard arda Parry/Clash kesmesi kisalir (can hasari degismez).</summary>
    protected override float ScaleControlSeconds(float seconds) => fatigue.Apply(seconds, Time.time, BossR);

    protected override void Start()
    {
        EnsureProfile();
        base.Start();
        // Elit/karsilasma/yogunluk carpanlari dahil.
        maxHealth = enemyData == null ? 1000f : MaxHealth;
        currentHealth = maxHealth;
        rb = GetComponent<Rigidbody2D>();
        if (weaponArcVisual != null) weaponArcVisual.range = meleeAttackRange;
        ProfileStart();
        scriptedUntil = Time.time + IntroSeconds;
        phaseStartedAt = scriptedUntil;
        introLinePending = true;
        AttachScript(); // Hat 3F: profilin senaryosu (yoksa eski davranis)
        if (script != null) script.OnBossStarted();
    }

    protected override List<AttackDefinition> BuildDefaultMoves()
    {
        EnsureProfile();
        return BuildBossMoves();
    }

    protected override bool OverrideBrain(float now)
    {
        if (script != null && !dead && script.TickBrain(now)) return true; // Hat 3F senaryosu bu kareyi tutuyor
        if (IsInScriptedPause)
        {
            Motor.Halt();
            return true;
        }
        if (introLinePending)
        {
            introLinePending = false;
            ShowIntroLine();
        }
        // V3 P8: can disi faz tetikleri yalniz boss serbestken (suren hamle ya da aciklik bozulmaz).
        if (!dead && HasNextPhase && (BrainState == EnemyBrainState.Observe || BrainState == EnemyBrainState.Position)
            && BossPhaseRules.ShouldEnter(NextPhase, PhaseSignals(now)))
        {
            BeginPhaseTransition();
            return true;
        }
        return false;
    }

    private BossPhaseSignals PhaseSignals(float now)
    {
        CountLiveSummons(); // yenilen destekciler sayilir
        return new BossPhaseSignals
        {
            health01 = maxHealth > 0f ? currentHealth / maxHealth : 1f,
            guardBreaks = phaseGuardBreaks,
            doubleBreaks = phaseDoubleBreaks,
            summonsDefeated = phaseSummonsDefeated,
            phaseElapsed = Mathf.Max(0f, now - phaseStartedAt),
            readability = AttackReadability
        };
    }

    protected override void Update()
    {
        base.Update();
        AnvilTick(); // Ors Parcasi (EnemyBoss.Anvil)
        if (dead || weaponArcVisual == null) return;
        if (!CurrentKeepsDistance)
            weaponArcVisual.UpdateVisuals(transform.position, Aim, BrainState == EnemyBrainState.Commit, false);
    }

    // ───────────────────────── konumlanma ─────────────────────────

    protected override void TickPositioning(float now, float dist, bool refused)
    {
        if (PlayerTransform == null) { Motor.Stop(); return; }
        Vector2 pp = PlayerTransform.position;
        float speed = GetEffectiveMoveSpeed(moveSpeed);
        if (script != null && script.HoldsPosition) { Motor.Stop(); return; } // M/K (K13): senaryo yerinde tutuyor
        if (CurrentKeepsDistance)
        {
            if (dist < 4f) Motor.MoveDirection((Vector2)transform.position - pp, speed * 1.5f);
            else Motor.Stop();
            return;
        }
        if (dist > meleeAttackRange)
        {
            float stop = meleeAttackRange * 0.9f;
            Vector2 goal = ApproachGoal(pp, stop, now);
            Motor.MoveTo(goal, speed, goal == pp ? stop : 0.3f);
        }
        else Motor.Stop();
    }

    // ── M/K (K13): sabit engelin arkasindaki oyuncuya dolasarak yaklasma ──
    // Saray avlusunda (Room_Boss_Heroine / Room_Boss_Sovalye) donmus cesme boss dogus noktasi (0.5, 2) ile oyuncu girisi
    // (0, -6.7) arasindadir. Yerel yan kaydirma (EnemyLocomotion: +-45 derece, yoksa dur) 4,2 birim genis disbukey engelin
    // onunde (~0.7, 1.0) duruyordu: oyuncuya 7,5-8,3 birim, gorus yok, menzilde hamle yok (Heroine 30 sn / 0 eylem).
    // Govde genisliginde yol kapaliysa halka uzerinde hedefi goren ara nokta secilir (DetourRules); acilinca dogrudan.
    private static readonly float[] DetourRadii = { 2f, 3.5f, 5f };
    private const float DetourBodyRadius = 0.5f;
    private const float DetourStandClearance = 1f; // motorun ileri yoklamasi (0,75 + 0,24) ara noktada engele degmesin
    private bool detourActive, directPathClear = true;
    private Vector2 detourPoint;
    private float detourUntil, nextDetourCheck;

    /// <summary>Olcum (Developer Mode / MKDusman): son karede dolasma ara noktasina mi yuruyordu.</summary>
    public bool DetouringNow => detourActive && !directPathClear;

    private Vector2 ApproachGoal(Vector2 target, float stop, float now)
    {
        Vector2 pos = transform.position;
        if (now >= nextDetourCheck)
        {
            nextDetourCheck = now + 0.15f;
            Vector2 to = target - pos;
            float d = to.magnitude;
            // Hedefin durma payinin onune kadar: oyuncunun yanindaki duvar yolu kapali gostermesin.
            directPathClear = d <= stop + 0.05f
                || EnemyLineOfSightUtility.HasClearBodyPath(pos, pos + to / d * (d - stop), DetourBodyRadius, transform);
        }
        if (directPathClear) { detourActive = false; return target; }
        if (!detourActive || now > detourUntil || Vector2.Distance(pos, detourPoint) < 0.4f)
        {
            Transform self = transform;
            detourActive = DetourRules.Choose(pos.x, pos.y, target.x, target.y, DetourRadii, 16,
                (x, y) => EnemyLineOfSightUtility.IsClearOfFixedObstacles(new Vector2(x, y), DetourStandClearance, self),
                (ax, ay, bx, by) => EnemyLineOfSightUtility.HasClearBodyPath(new Vector2(ax, ay), new Vector2(bx, by), DetourBodyRadius, self),
                out float wx, out float wy);
            detourPoint = new Vector2(wx, wy);
            detourUntil = now + 2f;
        }
        return detourActive ? detourPoint : target;
    }

    // ───────────────────────── hasar, faz, kesinti ─────────────────────────

    public override void TakeDamage(float damageAmount)
    {
        if (dead || IsInScriptedPause) return;

        bool diedBefore = HasDied;
        EnemyDamageResult published = default;
        bool hasPublished = false;
        bool secondary = IsSecondaryDamageActive;
        try
        {
            // Profil durumu: Kanli Kabul durusu yarisini emer (gorunur durus; dokunulmazlik degil). V3 P8: Adim
            // dokunulmazligi kaldirildi (rastgele dokunulmazlik yok).
            if (!secondary) TryProfileIntercept(ref damageAmount);

            EnemyDamageResult defenseResult = ResolveIncomingDamage(damageAmount);
            published = defenseResult;
            hasPublished = true;
            if (defenseResult.ignored) return;
            OnHitResolved(defenseResult); // gard durusu tepkisi (gard sayaci)

            damageAmount = defenseResult.appliedHealthDamage;
            if (script != null && damageAmount > 0f) damageAmount = script.GateHealthDamage(damageAmount, defenseResult); // Hat 3F can kilidi
            if (damageAmount <= 0f) return;

            currentHealth -= damageAmount;
            if (DamagePopupManager.Instance != null)
            {
                Vector3 rndOff = new Vector3(Random.Range(-0.3f, 0.3f), 0.5f, 0);
                DamagePopupManager.Instance.Create(transform.position + rndOff, (int)damageAmount, false);
                DamagePopupManager.Instance.CreateHitParticle(transform.position);
            }
            ModelHitFlash.Flash(gameObject);

            // Faz degisimi (can esigi): can tam esige sabitlenir (guclu kombo fazi atlatmasin). Diger tetikler OverrideBrain'de.
            if (HasNextPhase && NextPhase.healthBelow > 0f && currentHealth <= maxHealth * NextPhase.healthBelow)
            {
                currentHealth = maxHealth * NextPhase.healthBelow;
                BeginPhaseTransition();
                return;
            }
            if (currentHealth <= 0f) Die();
            // Isabet sendelemesi yok: boss vurusla kilitlenmez (parry ve denge kirilmasi keser).
        }
        finally
        {
            if (hasPublished) PublishDamageResolved(published, diedBefore);
        }
    }

    private void BeginPhaseTransition()
    {
        if (!HasNextPhase) return;
        AudioManager.Play(AudioEventId.EnemyBossPhaseTransition, gameObject);
        InterruptMove(0.05f);           // suren hamle tek temizlik yolundan kapanir (uyari, tehdit, kira, savurus, ertelenmis darbe)
        ResetProfileMoveState();
        DissipateBolts();               // onceki fazin ucan mermileri soner (senaryolu ara temiz baslar)
        phaseIndex++;
        phaseGuardBreaks = 0;
        phaseDoubleBreaks = 0;
        phaseSummonsDefeated = 0;
        openUntil = float.NegativeInfinity;
        fatigue.Clear();
        RebuildMoves();                 // yeni fazin listesi
        float scriptExtra = script != null ? Mathf.Max(0f, script.OnPhaseEntered(phaseIndex)) : 0f; // Hat 3F: arena, saniye ani
        scriptedUntil = Time.time + PhaseTransitionSeconds + scriptExtra;
        phaseStartedAt = scriptedUntil;
        Motor.Halt();
        OnPhaseBegan?.Invoke(phaseIndex, PhaseTransitionSeconds + scriptExtra);
        if (weaponArcVisual != null && CurrentKeepsDistance) weaponArcVisual.SetVisible(false);
        if (script == null || script.ShowsPhaseLine(phaseIndex)) Say(PhaseLine(phaseIndex));
        CombatCallout.Show(CalloutCatalog.BossPhase, transform.position + Vector3.up * 2f, (phaseIndex + 1) + ". AŞAMA");
        ImpactDirector.Moment(0.8f, transform.position, Vector2.zero, ImpactChannels.HitStop | ImpactChannels.Shake);
        DelayNextDecision(PhaseTransitionSeconds + scriptExtra + 1f); // hemen vurmasin
    }

    /// <summary>
    /// Boss sersemleme kurali (EnemyReactionRules.BossAcceptsStun): senaryolu arada hic; denge kirilmasi ve parry tepkisinin
    /// kestigi hamle her zaman; isabet sendelemesi hic; uzun dis sersemleme yalniz aralikla.
    /// </summary>
    protected override bool AcceptStun(float duration)
    {
        bool longStun = !IsBreakStunPending && !InParryReaction;
        bool ok = EnemyReactionRules.BossAcceptsStun(IsInScriptedPause, IsBreakStunPending, InParryReaction, duration, longStunGap.CanBreak(Time.time));
        if (ok && longStun)
        {
            longStunGap.NoteBreakStarted();
            longStunGap.NoteBreakEnded(Time.time + duration);
        }
        return ok;
    }

    /// <summary>
    /// V3 P8: Parry tepkisi hamle verisinden (EnemyBrain.ApplyParryReaction; P4 kurallari): taahhutlu akiskan zincir normal
    /// Parry'de surer (gard baskisi + zayiflamis zincir), Perfect keser (ozel zincirin bas hamlesi Perfect'e de dayanir),
    /// gard/denge kirilirsa her zaman keser. Eski "her Parry hamleyi keser" kurali kalkti.
    /// </summary>
    public void OnParryReaction(ParryReactionContext context)
    {
        if (dead || IsInScriptedPause) return;
        if (context.isProjectile)
        {
            // Saptirilan mermi: eski kisa kesinti (halkanin her mermisi gard baskisi yazmaz), tekrar kontrol siniriyla.
            if (context.interruptOnly) InterruptMove(0.05f);
            else Stun(Mathf.Max(0.05f, ScaleControlSeconds(Mathf.Max(0.05f, context.duration))));
            return;
        }
        ApplyParryReaction(context);
    }

    /// <summary>
    /// V3 P8 (tasarim 3.4 "gard kirilmasi aktif savunmayi bozar, rakip otomatik olarak hareketsiz kalmaz"): gard durusu
    /// biter (taban sinif), boss gard kirik kaldikca acik durumdadir; taahhutlu saldirisi surer. Buyuk aciklik cifte kirilmadir.
    /// </summary>
    protected override void OnGuardBrokenReaction(EnemyDamageResult result)
    {
        if (dead) return;
        phaseGuardBreaks++;
        guardActive = false;
        if (script != null) script.OnGuardBroken(); // Hat 3F
    }

    protected override void OnDoubleBreak(float openingSeconds)
    {
        if (dead) return;
        phaseDoubleBreaks++;
        ClearSequence();
        ResetProfileMoveState();
    }

    protected override void Die()
    {
        if (dead) return;
        dead = true;
        RestoreShadowCollisions();
        KillSummons();
        DissipateBolts(); // olen bossun ucan mermileri vurmaz
        if (script != null && script.OnBossDying()) { } // Hat 3F: olum cumlesini senaryo soyler (Pencere)
        else if (profile != null && !string.IsNullOrEmpty(profile.deathLine))
            Say(profile.deathLine);
        else
            CombatCallout.Show(CalloutCatalog.BossDefeated, transform.position + Vector3.up * 2f);
        base.Die();
    }

    protected override void OnDeathAnimationStart()
    {
        base.OnDeathAnimationStart();
        ClearSequence();
        DestroyLeapAnchor();
    }
}
