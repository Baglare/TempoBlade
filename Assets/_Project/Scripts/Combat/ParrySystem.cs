using UnityEngine;

public class ParrySystem : MonoBehaviour
{
    private static readonly Collider2D[] projectileScanBuffer = new Collider2D[32];

    // V3 (P2): pencere, Perfect penceresi, sektor acisi ve mermi kipi artik CombatCoreRules'tan (ActionRules.parry*V3,
    // parryHalfAngleHuman) okunur. Asagidaki eski serilestirilmis alanlar (Player.prefab: parryWindow 0.15, parryArcHalfAngle
    // 14, projectileParryMode EdgeLine) yalniz geriye donuk uyumluluk icin durur, V3 davranisini SURMEZ.
    [Header("Parry Timing (eski; V3 okumaz)")]
    [Tooltip("ESKI: V3 penceresi ActionRules.parryWindowSecondsV3. Bu alan okunmaz.")]
    public float parryWindow = 0.18f;
    [Tooltip("Parry kacarsa recovery suresi (saniye).")]
    public float parryRecovery = 0.08f;

    [Header("Multi-Block Window Extension")]
    [Tooltip("Her basarili blokta pencere kac saniye uzasin.")]
    public float windowExtensionPerBlock = 0.12f;
    [Tooltip("Uzama dahil maksimum parry penceresi.")]
    public float maxParryWindow = 0.60f;

    [Header("Directional Parry")]
    [Tooltip("ESKI: V3 sektoru ActionRules.parryHalfAngleHuman x silah x perk (CurrentHalfAngle). Bu alan okunmaz.")]
    public float parryArcHalfAngle = 90f;

    [Header("Counter Attack")]
    [Tooltip("Parry bittikten sonra karsi saldiri penceresi (s).")]
    public float counterWindowDuration = 0.5f;
    [Tooltip("Her melee blok icin eklenen karsi saldiri carpani.")]
    public float counterBonusPerMelee = 0.15f;
    [Tooltip("Her ranged deflect icin eklenen karsi saldiri carpani.")]
    public float counterBonusPerRanged = 0.10f;

    // Temel mekanikler (belge 2: perk yatirimi olmadan kullanilabilir): mermi saptirma, Perfect Parry ve karsi saldiri
    // penceresi artik varsayilan olarak aciktir; Awake prefab'da kayitli eski "kapali" degerlerin ustune yazar.
    // Alanlar baska sistemler (silah kiti, gecici kilitler) kapatabilsin diye korunur.
    [Header("Base Mechanics")]
    [HideInInspector] public bool allowProjectileDeflect = true;
    [HideInInspector] public bool enablePerfectParry = true;
    [HideInInspector] public bool enableCounterWindow = true;
    [Tooltip("Saptirilan merminin hiz carpani (eski Parry T1 'Yansitma' degeri; artik temel).")]
    public float baseDeflectSpeedMultiplier = 1.5f;
    [HideInInspector] public float normalWindowMultiplier = 1f;
    [HideInInspector] public float perfectWindowDuration = 0.06f;
    [HideInInspector] public float deflectEdgeThickness = 0.35f;
    [HideInInspector] public bool useDualArc = false;
    [HideInInspector] public float dualArcFrontHalfAngle = 55f;
    [HideInInspector] public float dualArcRearHalfAngle = 55f;
    [HideInInspector] public bool rotateArcWhileActive = false;
    [HideInInspector] public float rotatingArcDegreesPerSecond = 1080f;
    [HideInInspector] public float rotatingArcDuration = 0.18f;
    [HideInInspector] public float projectileWindowExtensionMultiplier = 1f;
    [HideInInspector] public float projectileMaxWindowBonus = 0f;
    [HideInInspector] public bool omniProjectileDeflectWhileActive = false;

    [Header("Projectile Parry Mode")]
    [Tooltip("ESKI: V3 her zaman koni + menzil kullanir (yaklasma yonu = merminin hizinin tersi). Bu alan okunmaz.")]
    public ProjectileParryMode projectileParryMode = ProjectileParryMode.Cone;

    [Header("Action Facing / Movement Lock")]
    public bool lockMovementDuringParry = true;
    public float parryMovementLockDuration = 0.12f;
    public bool actionFacingDuringParry = true;

    public bool IsParryActive { get; private set; }
    public bool IsCounterWindowActive { get; private set; }
    /// <summary>Parry su an baslatilamaz: bekleme suresi (CombatCore.Actions.Cooldowns) ya da Parry eylemi suruyor.</summary>
    public bool IsOnCooldown => !CombatCore.Actions.Cooldowns.IsReady(ParryKey, CombatCore.Now)
        || (!IsParryActive && CombatCore.Actions.PhaseOf(ActionKind.Parry, CombatCore.Now) == ActionPhase.Recovery);
    private static string ParryKey => CooldownLedger.KeyOf(ActionKind.Parry);

    // Bos kapanan pencere (hata olgusu icin): pencere basina bir ParryFailed.
    private float lastEmptyWindowEnd = -99f;
    private bool lastEmptyWindowHadThreat;
    private int emptyWindowSerial;
    private int emptyWindowConsumed;
    private int actionSerial;
    private bool combinedWithDash;
    private Vector2 pendingAim = Vector2.right;
    // V3 pencere durumu ve sonuc sinifi (bosa / yanlis yon / normal / Perfect; tasarim 4.1).
    private readonly DefenseWindow defenseWindow = new DefenseWindow();
    private DefenseOutcomeClass lastOutcome = DefenseOutcomeClass.Whiff;
    public bool IsPerfectWindowActive => enablePerfectParry && IsParryActive && defenseWindow.InPerfect(CombatCore.Now);
    /// <summary>Son kapanan Parry penceresinin sonuc sinifi.</summary>
    public DefenseOutcomeClass LastOutcome => lastOutcome;
    /// <summary>Acik pencerenin su ana kadarki sonuc sinifi (kapaliysa son kapanan).</summary>
    public DefenseOutcomeClass CurrentOutcome => IsParryActive ? defenseWindow.Outcome : lastOutcome;
    /// <summary>
    /// V3 sektor yari acisi (derece): ActionRules.parryHalfAngleHuman x silah (WeaponArchetypeDefaults.GetParryArcMultiplier)
    /// x perk (PerkStat.DefenseArcMult). ParryBladeGuard ve gorunen yay ayni degeri cizer.
    /// </summary>
    public float CurrentHalfAngle => DefenseSector.HalfAngle(CombatCore.Actions.Rules, false,
        WeaponArchetypeDefaults.GetParryArcMultiplier(playerCombat != null ? playerCombat.currentWeapon : null),
        PerkStats.Get(PerkStat.DefenseArcMult));
    /// <summary>V3 taban pencere (sn; perk/form/Tempo carpanlarindan once). Adalet modeli (CombatDirector) bunu okur.</summary>
    public static float BaseWindowSeconds => CombatCore.Actions.Rules.parryWindowSecondsV3;
    public float CurrentDeflectRange => GetDeflectRange();
    /// <summary>Mermi saptirma acik mi: Parry perk'i (allowProjectileDeflect) veya kahraman formu (Insan).</summary>
    public bool CanDeflectProjectiles => allowProjectileDeflect || HeroFormTuning.Active.parryDeflectsProjectiles;
    public bool IsOmniProjectileDeflectActive => CanDeflectProjectiles && IsParryActive && omniProjectileDeflectWhileActive;

    private float timer;
    private float initialWindowDuration;
    // Pencerenin acilistaki suresi (uzamalardan bagimsiz): toplam acik kalma tavaninin tabani.
    private float openedWindowDuration;
    private float currentWindowExtension;
    private float currentMaxParryWindow;
    private float currentPerfectWindow;
    private float currentProjectileWindowExtensionMultiplier;
    private float currentProjectileMaxWindowBonus;
    private float parryElapsed;
    private Vector2 parryDirection = Vector2.right;
    private int blockCount;
    private float counterTimer;
    private float pendingRecoveryReduction;
    private PlayerCombat playerCombat;
    private PlayerController playerController;
    private IsoFacingController facingController;

    // Dash/Parry commitment carpanlari
    private float dashTempoMultiplier = 1f;
    private float dashCooldownMultiplier = 1f;
    private float dashWindowMultiplier = 1f;
    private float parryTempoMultiplier = 1f;
    private float parryCooldownMultiplier = 1f;
    private float parryWindowMultiplier = 1f;

    public float externalTempoMultiplier => dashTempoMultiplier * parryTempoMultiplier;
    public float externalCooldownMultiplier => dashCooldownMultiplier * parryCooldownMultiplier;
    /// <summary>
    /// Perk carpanlari x kahraman formunun V3 parry penceresi carpani. V3 P9 sayi uzlasmasi: eski serilestirilmis
    /// parryWindowMultiplier (Insan 1.2) plan bolum 3'un 0.18 sn penceresini degistirmesin diye yeni alan okunur.
    /// </summary>
    public float externalWindowMultiplier => dashWindowMultiplier * parryWindowMultiplier
        * Mathf.Max(0.05f, HeroFormTuning.Active.parryWindowMultiplierV3);

    /// <summary>Bir sonraki acilan parry penceresinin suresini carpar; pencere acilirken 1'e sifirlanir (tek kullanimlik).</summary>
    public float NextWindowMultiplier = 1f;

    // Events
    public System.Action<Vector2> OnParryStarted;
    public System.Action<bool> OnParrySuccess;
    public System.Action<ParryEventData> OnParryResolved;
    public System.Action OnParryFail;
    public System.Action<float> OnWindowNormalized;
    public System.Action<float> OnCounterNormalized;
    public System.Action OnCounterWindowStarted;
    public System.Action OnCounterWindowEnded;

    public Vector2 CurrentParryDirection => GetCurrentParryDirection();

    private void Awake()
    {
        playerCombat = GetComponent<PlayerCombat>();
        playerController = GetComponent<PlayerController>();
        facingController = GetComponent<IsoFacingController>();

        // Temel mekanikler acik (eski Parry perk'lerinin actigi yetenekler; prefab'da kayitli eski degerler ezilir).
        allowProjectileDeflect = true;
        enablePerfectParry = true;
        enableCounterWindow = true;
        if (perfectWindowDuration <= 0f) perfectWindowDuration = 0.06f;
        if (counterWindowDuration <= 0f) counterWindowDuration = 0.5f;
        if (deflectEdgeThickness <= 0f) deflectEdgeThickness = 0.35f;
    }

    /// <summary>Saptirma baglami (mermi yeni sahibi, hiz). Saptirma yapan butun yollar (tarama, kilic koruma, mermi) bunu kullanir.</summary>
    public DeflectContext BuildDeflectContext()
    {
        DeflectContext context = DeflectContext.Default(gameObject);
        context.speedMultiplier = Mathf.Max(0.1f, baseDeflectSpeedMultiplier);
        return context;
    }

    /// <summary>Normal pencere carpani: perk (P01) x form; kusursuz pencere bundan etkilenmez.</summary>
    private float PerkWindowMultiplier => PerkStats.Get(PerkStat.ParryWindowMult);

    public void SetDashCommitmentParryMultipliers(float tempoMultiplier, float cooldownMultiplier, float windowMultiplier)
    {
        dashTempoMultiplier = Mathf.Max(0f, tempoMultiplier);
        dashCooldownMultiplier = Mathf.Max(0.05f, cooldownMultiplier);
        dashWindowMultiplier = Mathf.Max(0.05f, windowMultiplier);
    }

    public void SetParryCommitmentMultipliers(float tempoMultiplier, float cooldownMultiplier, float windowMultiplier)
    {
        parryTempoMultiplier = Mathf.Max(0f, tempoMultiplier);
        parryCooldownMultiplier = Mathf.Max(0.05f, cooldownMultiplier);
        parryWindowMultiplier = Mathf.Max(0.05f, windowMultiplier);
    }

    /// <summary>
    /// Eski giris noktasi: Parry istegi tek eylem kapisindan (PlayerActionDriver -> CombatCore.Actions) gecer.
    /// Verilen yon, istek hemen kabul edilirse kullanilir.
    /// </summary>
    public void StartParry(Vector2 aimDirection)
    {
        pendingAim = aimDirection;
        PlayerActionDriver.EnsureFor(gameObject).Request(ActionKind.Parry, aimDirection);
    }

    /// <summary>
    /// Kabul edilmis Parry karari: hazirlik ActionRules.parryStartup (baglam carpani cozucuden), etkin evre bugunku pencere
    /// formulu, bekleme ActionRules.parryCooldown x perk carpanlari (baglam carpani cozucuden; birlesik x1.6).
    /// Pencere etkin evreye girince acilir.
    /// </summary>
    public bool BeginParryAction(ActionDecision decision, Vector2 aimDirection)
    {
        if (IsParryActive)
        {
            // Perfect sonrasi yeni yonle hemen yeniden Parry (tasarim 4.1; ActionResolver.AllowRepeat): eski pencere basariyla
            // kapanir (sonuc beklemesi yazilir), yeni pencere yeni nisanla acilir. Diger durumlarda acik pencere korunur.
            if (!DefenseOutcomeRules.AllowsRepeat(defenseWindow.Outcome))
                return false;
            CloseParryWindow();
        }
        if (aimDirection.sqrMagnitude < 0.001f)
            aimDirection = pendingAim.sqrMagnitude > 0.001f ? pendingAim : Vector2.right;
        pendingAim = Vector2.zero;
        parryDirection = aimDirection.normalized;
        combinedWithDash = decision.combinedWith == ActionKind.Dash;

        float window = ScaledWindow(Mathf.Max(0.05f, NextWindowMultiplier));
        ActionRules rules = CombatCore.Actions.Rules;
        // V3 hazirlik ActionRules.parryPrepSecondsV3 (baglam carpani cozucuden). Etkin evre pencereden biraz uzun baslar;
        // pencere zamanlayicisi kapaninca (CloseParryWindow) kesilir, bloklar uzatir.
        // Perk: P03/P13 savunma toparlanmasi V3'te basariya baglidir (Ek A): kisaltan carpan pencere basariyla kapaninca
        // uygulanir (CloseParryWindow), uzatan carpan hemen. C03 farkli eyleme gecis.
        ActionSpec spec = ActionSpec.Make(ActionKind.Parry, rules.parryPrepSecondsV3, window + 0.05f, rules.parryRecovery)
            .Scaled(1f, DefenseOutcomeRules.BeginRecoveryMultiplier(PerkStats.Get(PerkStat.DefenseRecoveryMult)), rules);
        spec.crossKindWindowShift01 = PerkStats.Get(PerkStat.CrossKindWindowShiftAdd);
        spec.recoveryWindowShift01 = PerkStats.Get(PerkStat.RecoveryWindowShiftAdd);
        // Bekleme sonuca baglidir ve pencere kapanirken yazilir (ApplyOutcome -> SetOutcomeCooldown). Buradaki taban yalniz
        // pencere kapanmadan kesilen (sendeleme/olum) eylem icindir: normal basari beklemesi.
        float baseCooldown = DefenseOutcomeRules.Cooldown(rules, DefenseOutcomeClass.Normal, false, combinedWithDash) * OutcomeCooldownMultiplier;
        actionSerial = CombatCore.Actions.Begin(spec, decision, baseCooldown, CombatCore.Now);

        if (actionFacingDuringParry)
            facingController?.SetActionFacingOverride(parryDirection, Mathf.Max(spec.windup + window, parryMovementLockDuration));

        // Birlesik Dash+Parry: hareket durmaz (Dash surer); tek basina Parry kisa yurume kilidi koyar.
        if (lockMovementDuringParry && !combinedWithDash)
        {
            playerController?.ApplyActionMovementLock(parryMovementLockDuration);
            playerController?.StopMovementVelocity();
        }
        return true;
    }

    /// <summary>
    /// V3 pencere (sn): ActionRules.parryWindowSecondsV3 (hareketli Parry'de x movingParryWindowMultiplier) x form/perk
    /// carpanlari x tek kullanimlik carpan / Tempo hizi.
    /// </summary>
    private float ScaledWindow(float onceMultiplier)
    {
        // V3 P9 sayi uzlasmasi: pencere Tempo hiziyla daralmaz (plan bolum 3: 0.18 / Perfect 0.08 sn; tasarim 8.1 "Tempo'nun
        // avantaji sirf hizlanma degil"). Eski V2 "/ Tempo hizi" boleni kalkti.
        float baseWindow = DefenseOutcomeRules.WindowSeconds(CombatCore.Actions.Rules, false, combinedWithDash);
        return Mathf.Max(0.01f, baseWindow * externalWindowMultiplier * normalWindowMultiplier * PerkWindowMultiplier
            * Mathf.Max(0.05f, onceMultiplier));
    }

    /// <summary>
    /// Hareketli Parry mi (tasarim 5; plan bolum 3 "pencere x0.85, basari beklemesi x1.5"): Parry Dash icinde basladi ya da
    /// pencere acikken Dash katildi (ActionResolver.CombinedWith). Bedel girdi sirasina bagli degildir: sonradan katilan
    /// Dash'te acik pencere de hareketli olcuye kisalir. Pencereyi burada kapatmaz (Update zamanlayiciyla kapatir).
    /// </summary>
    private bool RefreshMovingParry()
    {
        if (combinedWithDash) return true;
        if (CombatCore.Actions.CombinedWith(ActionKind.Parry) != ActionKind.Dash) return false;
        combinedWithDash = true;
        if (IsParryActive)
        {
            float delta = DefenseOutcomeRules.LateMovingWindowDelta(CombatCore.Actions.Rules, openedWindowDuration);
            timer += delta;
            openedWindowDuration = Mathf.Max(0.01f, openedWindowDuration + delta);
            initialWindowDuration = Mathf.Max(0.01f, initialWindowDuration + delta);
        }
        return true;
    }

    /// <summary>Sonuca bagli beklemenin carpani: perk (ParryCooldownMult) x dis carpanlar (silah kiti, yemin).</summary>
    private float OutcomeCooldownMultiplier => externalCooldownMultiplier * PerkStats.Get(PerkStat.ParryCooldownMult);

    /// <summary>
    /// Pencere kapanirken sonuca gore bekleme (bosa 0.75 / yanlis yon 0.60 / normal 0.18 / Perfect 0.04; hareketli basari
    /// x1.5) yazilir. Basarisizlik Gard'i da ayni sure kilitler (Gard'a gecmek ceza kilidini asamaz, tasarim 3.1). Perfect
    /// yeni yonle hemen yeniden Parry'yi yasal kilar.
    /// </summary>
    private void ApplyOutcome(DefenseOutcomeClass outcome)
    {
        ActionResolver actions = CombatCore.Actions;
        ActionRules rules = actions.Rules;
        float now = CombatCore.Now;
        // Hareketli Parry bedeli girdi sirasindan bagimsiz: Parry'den sonra katilan Dash da sayilir.
        bool moving = RefreshMovingParry();
        float seconds = DefenseOutcomeRules.Cooldown(rules, outcome, false, moving);
        // V3 P9: perk/dis indirim yalniz basarinin beklemesine; bosa / yanlis yon cezasi kisalmaz ve iade almaz (I16 vb.).
        float mult = DefenseOutcomeRules.OutcomeCooldownMultiplier(outcome, OutcomeCooldownMultiplier);
        bool refundable = DefenseOutcomeRules.RefundableCooldown(outcome);
        // Baglam bedeli (Odaklanmis/Gecis/Birlesik) cozucude korunur; hareketli basarida tablo degeri (x1.5) Birlesik'in yerine.
        if (!actions.SetOutcomeCooldown(ActionKind.Parry, seconds, mult, moving && DefenseOutcomeRules.IsSuccess(outcome), refundable))
            actions.Cooldowns.Start(ParryKey, seconds * mult, now, refundable);
        float guardLock = DefenseOutcomeRules.GuardLockAfter(rules, outcome, false, rules.parryRecovery);
        if (guardLock > 0f)
            actions.Lock(ActionKind.Guard, guardLock, now, ActionLockClass.DefenseMiss);
        if (DefenseOutcomeRules.AllowsRepeat(outcome))
            actions.AllowRepeat(ActionKind.Parry);
    }

    /// <summary>Eylem cozucusunun evre olaylari (PlayerActionDriver dagitir).</summary>
    public void OnActionEvent(ActionEvent e)
    {
        if (e.kind != ActionKind.Parry || e.serial != actionSerial)
            return;

        if (e.entered == ActionPhase.Active && !e.finished)
        {
            OpenWindow();
            return;
        }

        if (e.finished)
        {
            // Sendeleme/olum: pencere sessizce kapanir (bos pencere cezasi yok).
            if (IsParryActive)
                CloseParryWindow(e.cancelled);
            // Pencere sirasinda biriken iadeler, bekleme basladiktan sonra uygulanir (alt sinir ve iade siniri gecerli).
            if (pendingRecoveryReduction > 0f)
            {
                CombatCore.Actions.Cooldowns.Reduce(ParryKey, pendingRecoveryReduction, CombatCore.Now);
                pendingRecoveryReduction = 0f;
            }
        }
    }

    private void OpenWindow()
    {
        if (IsParryActive)
            return;

        // Hazirlikta katilan Dash: pencere hareketli olcuyle acilir (ScaledWindow combinedWithDash okur).
        RefreshMovingParry();
        IsParryActive = true;
        blockCount = 0;
        pendingRecoveryReduction = 0f;
        parryElapsed = 0f;

        if (IsCounterWindowActive)
        {
            IsCounterWindowActive = false;
            counterTimer = 0f;
            OnCounterWindowEnded?.Invoke();
        }

        // Tek kullanimlik pencere carpani (silah yetenekleri, yemin): bu pencere acilirken tuketilir.
        float onceMultiplier = Mathf.Max(0.05f, NextWindowMultiplier);
        NextWindowMultiplier = 1f;

        // V3 P9: pencere olculeri Tempo hizindan bagimsiz (ScaledWindow ile ayni).
        const float tempoSpeed = 1f;
        float perkWindow = PerkWindowMultiplier;
        float scaledWindow = ScaledWindow(onceMultiplier);

        timer = Mathf.Max(0.01f, scaledWindow);
        initialWindowDuration = timer;
        openedWindowDuration = timer;
        currentWindowExtension = windowExtensionPerBlock / Mathf.Max(0.01f, tempoSpeed);
        currentMaxParryWindow = (maxParryWindow * externalWindowMultiplier * normalWindowMultiplier * perkWindow * onceMultiplier) / Mathf.Max(0.01f, tempoSpeed);
        currentPerfectWindow = enablePerfectParry
            ? DefenseOutcomeRules.PerfectSeconds(CombatCore.Actions.Rules, false) / Mathf.Max(0.01f, tempoSpeed)
            : 0f;
        defenseWindow.Open(CombatCore.Now, currentPerfectWindow);
        currentProjectileWindowExtensionMultiplier = Mathf.Max(1f, projectileWindowExtensionMultiplier);
        currentProjectileMaxWindowBonus = (projectileMaxWindowBonus * externalWindowMultiplier * normalWindowMultiplier) / Mathf.Max(0.01f, tempoSpeed);

        AudioManager.Play(AudioEventId.PlayerParryStart, gameObject);
        OnParryStarted?.Invoke(parryDirection);
        OnWindowNormalized?.Invoke(1f);
    }

    private void Update()
    {
        if (IsParryActive)
        {
            // Pencere acikken katilan Dash kalan pencereyi hareketli olcuye kisaltir (girdi sirasi bedeli silmez).
            RefreshMovingParry();
            parryElapsed += Time.deltaTime;
            timer -= Time.deltaTime;

            if (CanDeflectProjectiles)
                PerformActiveProjectileScan();

            float norm = Mathf.Clamp01(timer / Mathf.Max(0.001f, initialWindowDuration));
            OnWindowNormalized?.Invoke(norm);

            if (timer <= 0f)
                CloseParryWindow();
        }

        if (IsCounterWindowActive)
        {
            if (!IsParryActive)
                counterTimer -= Time.deltaTime;

            OnCounterNormalized?.Invoke(Mathf.Clamp01(counterTimer / Mathf.Max(0.001f, counterWindowDuration)));

            if (!IsParryActive && counterTimer <= 0f)
            {
                IsCounterWindowActive = false;
                counterTimer = 0f;
                OnCounterWindowEnded?.Invoke();
            }
        }
    }

    public bool TryDeflect(Vector2 projectileWorldPos, GameObject sourceObject = null)
    {
        return TryDeflect(projectileWorldPos, sourceObject, 0);
    }

    /// <param name="threatId">Merminin tehdit kimligi; 0 ise mermiden (IThreatCarrier) okunur.</param>
    public bool TryDeflect(Vector2 projectileWorldPos, GameObject sourceObject, int threatId)
    {
        if (!ParryIdentityUtility.AllowsParry(sourceObject, ParryInteractionType.Projectile))
            return false;

        if (!CanDeflectProjectiles || !IsParryActive)
            return false;

        if (threatId == 0 && sourceObject != null && sourceObject.TryGetComponent<IThreatCarrier>(out var carrier))
            threatId = carrier.ThreatId;

        // V3 yon: merminin gercek yaklasmasi (hizin tersi); saldiranin anlik konumu kullanilmaz (tasarim 3.2).
        Vector2 approach = ProjectileApproach(projectileWorldPos, VelocityOf(sourceObject));
        Vector2 toProjectile = projectileWorldPos - (Vector2)transform.position;
        if (toProjectile.magnitude > GetDeflectRange())
            return false;
        if (!omniProjectileDeflectWhileActive && !IsDirectionParryable(approach))
        {
            NoteWrongDirection(threatId, sourceObject);
            return false;
        }
        return RegisterBlock(true, sourceObject, threatId, approach);
    }

    /// <param name="threatId">Saldirinin tehdit kimligi; 0 ise saldiranin guncel tehdidi (yoksa yeni) kullanilir.</param>
    /// <remarks>Eski sozlesme: yon verilen konumdan (temas noktasi olarak) hesaplanir.</remarks>
    public bool TryBlockMelee(Vector2 attackerWorldPos, GameObject sourceObject = null, int threatId = 0)
    {
        return TryBlockMelee(attackerWorldPos, Vector2.zero, sourceObject, threatId);
    }

    /// <summary>
    /// V3 yakin dovus Parry'si (tasarim 3.2): karar temasin geldigi yone gore verilir. approachDirection (oyuncudan temasin
    /// geldigi yone) verilmisse o, yoksa temas noktasinin oyuncuya gore yonu. Sektor disindaki temas YANLIS YON'dur:
    /// korumaz, pencere basina bir ParryWrongDirection olgusu yayimlanir.
    /// </summary>
    public bool TryBlockMelee(Vector2 contactPoint, Vector2 approachDirection, GameObject sourceObject, int threatId)
    {
        if (!ParryIdentityUtility.AllowsParry(sourceObject, ParryInteractionType.Melee))
            return false;

        if (!IsParryActive)
            return false;

        if (threatId == 0 && sourceObject != null)
            threatId = ThreatBridge.ResolveMeleeId(sourceObject.GetComponentInParent<EnemyBase>(), 0, false);

        Vector2 approach = approachDirection.sqrMagnitude > 0.0001f
            ? approachDirection
            : contactPoint - (Vector2)transform.position;
        if (approach.sqrMagnitude <= 0.0001f) approach = GetCurrentParryDirection();
        approach.Normalize();
        if (!IsDirectionParryable(approach))
        {
            NoteWrongDirection(threatId, sourceObject);
            return false;
        }

        return RegisterBlock(false, sourceObject, threatId, approach);
    }

    public bool TryParry(GameObject sourceObject = null)
    {
        if (!IsParryActive)
            return false;

        if (sourceObject != null)
            return TryBlockMelee(sourceObject.transform.position, sourceObject);

        return RegisterBlock(false, sourceObject, 0, Vector2.zero);
    }

    /// <summary>
    /// Pencere acikken parry'lenebilir gercek bir tehdit sektor disindan geldi: pencere yanlis yon olarak isaretlenir
    /// (bekleme sinifi) ve pencere basina bir kez ParryWrongDirection olgusu (hata bandi; Tempo cezasi olgu abonesinde).
    /// </summary>
    private void NoteWrongDirection(int threatId, GameObject sourceObject)
    {
        if (!IsParryActive) return;
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        if (r == null || !r.IsOpen || !r.info.parryable) return;
        defenseWindow.Classify(false, CombatCore.Now);
        if (!defenseWindow.ConsumeWrongDirectionReport()) return;
        EnemyBase enemy = sourceObject != null ? sourceObject.GetComponentInParent<EnemyBase>() : null;
        if (enemy == null && sourceObject != null && sourceObject.TryGetComponent<IDeflectable>(out var d) && d.SourceOwner != null)
            enemy = d.SourceOwner.GetComponentInParent<EnemyBase>();
        AudioManager.Play(AudioEventId.PlayerParryFail, gameObject);
        ThreatBridge.Publish(CombatFactKind.ParryWrongDirection, threatId, 0f, enemy);
    }

    private static Vector2 VelocityOf(GameObject o)
    {
        if (o == null) return Vector2.zero;
        Rigidbody2D rb = o.GetComponent<Rigidbody2D>();
        return rb != null ? rb.linearVelocity : Vector2.zero;
    }

    private Vector2 ProjectileApproach(Vector2 projectileWorldPos, Vector2 velocity)
    {
        Vector2 p = transform.position;
        return DefenseSector.ProjectileApproach(velocity.x, velocity.y, p.x, p.y, projectileWorldPos.x, projectileWorldPos.y,
            out float ax, out float ay) ? new Vector2(ax, ay) : GetCurrentParryDirection();
    }

    /// <summary>Karsilik Gucu artik CombatCore.Counter'dadir; karsi saldiri penceresi aciksa birikimi (carpan - 1) dondurur.</summary>
    public float GetCounterMultiplier()
    {
        return IsCounterWindowActive ? Mathf.Max(0f, CombatCore.Counter.Multiplier - 1f) : 0f;
    }

    /// <summary>Karsi saldiri penceresini (arayuz) kapatir; birikim saldiri basinda CombatCore.Counter.Consume ile tuketilir.</summary>
    public void ConsumeCounter()
    {
        if (!IsCounterWindowActive)
            return;

        IsCounterWindowActive = false;
        counterTimer = 0f;
        OnCounterWindowEnded?.Invoke();
    }

    /// <summary>Parry beklemesini kisaltir (bekleme defteri: alt sinir ve iade siniri). Pencere suruyorsa beklemeye saklanir.</summary>
    public void ReduceRecoveryCooldown(float amount)
    {
        if (amount <= 0f)
            return;

        if (!CombatCore.Actions.Cooldowns.IsReady(ParryKey, CombatCore.Now))
        {
            CombatCore.Actions.Cooldowns.Reduce(ParryKey, amount, CombatCore.Now);
            return;
        }

        pendingRecoveryReduction += amount;
    }

    /// <summary>
    /// Hata olgusu (ThreatBridge): son bos kapanan pencere "window" sn icindeyse ve kapanirken gercek bir tehdit aciksa
    /// pencere basina bir kez true.
    /// </summary>
    public bool ConsumeEmptyWindowMistake(float now, float window)
    {
        if (emptyWindowSerial == 0 || emptyWindowConsumed == emptyWindowSerial) return false;
        if (!lastEmptyWindowHadThreat || now - lastEmptyWindowEnd > window) return false;
        emptyWindowConsumed = emptyWindowSerial;
        return true;
    }

    public void RefreshOrExtendCounterWindow(float duration)
    {
        if (!enableCounterWindow || duration <= 0f)
            return;

        if (IsParryActive && !IsCounterWindowActive)
        {
            counterTimer = Mathf.Max(counterTimer, duration);
            return;
        }

        if (!IsCounterWindowActive)
        {
            IsCounterWindowActive = true;
            counterTimer = duration;
            OnCounterWindowStarted?.Invoke();
            return;
        }

        counterTimer = Mathf.Max(counterTimer, duration);
    }

    public bool CanDeflectProjectileAt(Vector2 projectileWorldPos)
    {
        return CanDeflectProjectileAt(projectileWorldPos, Vector2.zero);
    }

    /// <summary>
    /// V3: menzil icinde ve gercek yaklasma yonu (hizin tersi; hiz yoksa oyuncudan mermiye) sektorde. Eski EdgeLine kipi
    /// (prefab projectileParryMode) artik okunmaz: koni + menzil.
    /// </summary>
    public bool CanDeflectProjectileAt(Vector2 projectileWorldPos, Vector2 projectileVelocity)
    {
        if (!CanDeflectProjectiles || !IsParryActive)
            return false;

        float maxRange = GetDeflectRange();
        Vector2 toProjectile = projectileWorldPos - (Vector2)transform.position;
        if (toProjectile.magnitude > maxRange)
            return false;

        if (omniProjectileDeflectWhileActive)
            return true;

        return IsDirectionParryable(ProjectileApproach(projectileWorldPos, projectileVelocity));
    }

    public void SetProjectileParryMode(ProjectileParryMode mode)
    {
        projectileParryMode = mode;
    }

    /// <summary>
    /// Basarili Parry'den sonra pencereyi simdi kapatir (perk: erken Dash gecisi). Yalniz en az bir blok yapilmissa;
    /// karsilik penceresi ve bekleme normal isler (bekleme eylem bitince baslar). Kapandiysa true.
    /// </summary>
    public bool TryCloseWindowAfterSuccess()
    {
        if (!IsParryActive || blockCount <= 0)
            return false;
        CloseParryWindow();
        return true;
    }

    public void ForceResetForBaseParryOnly()
    {
        bool wasOpen = IsParryActive;
        IsParryActive = false;
        if (wasOpen) lastOutcome = defenseWindow.Close();
        timer = 0f;
        parryElapsed = 0f;
        blockCount = 0;
        initialWindowDuration = 0f;
        currentWindowExtension = 0f;
        currentMaxParryWindow = 0f;
        currentPerfectWindow = 0f;
        OnWindowNormalized?.Invoke(0f);
        if (wasOpen)
            CombatCore.Actions.CutActive(ActionKind.Parry, CombatCore.Now);

        if (IsCounterWindowActive)
        {
            IsCounterWindowActive = false;
            counterTimer = 0f;
            OnCounterWindowEnded?.Invoke();
        }
    }

    /// <param name="silent">Sendeleme/olum ile kesildi: bos pencere cezasi ve hata kaydi yok.</param>
    private void CloseParryWindow(bool silent = false)
    {
        IsParryActive = false;
        timer = 0f;
        OnWindowNormalized?.Invoke(0f);
        DefenseOutcomeClass outcome = defenseWindow.Close();
        lastOutcome = outcome;
        // V3 sonuca bagli bekleme ve kilit (serit bitmeden yazilir). Sendeleme/olum: yalniz kapanir (taban bekleme).
        if (!silent)
            ApplyOutcome(outcome);
        // Pencere kapandi: Parry eylemi toparlanmaya gecer; bekleme eylem bitince baslar (CombatCore.Actions).
        CombatCore.Actions.CutActive(ActionKind.Parry, CombatCore.Now);
        // Perfect toparlanmayi keser (alt sinir minRecovery01): yeni yonle savunma ya da karsilik hemen acilir.
        if (!silent && DefenseOutcomeRules.AllowsRepeat(outcome))
            CombatCore.Actions.ShortenRecovery(ActionKind.Parry, 1f, CombatCore.Now);
        else if (!silent)
        {
            // V3 P9 P03/P13: basarili savunmanin normal toparlanmasi kisalir (basarisizlikta 0).
            float cut = DefenseOutcomeRules.SuccessRecoveryCut(outcome, PerkStats.Get(PerkStat.DefenseRecoveryMult));
            if (cut > 0f) CombatCore.Actions.ShortenRecovery(ActionKind.Parry, cut, CombatCore.Now);
        }

        if (blockCount > 0 && enableCounterWindow)
        {
            bool wasActive = IsCounterWindowActive;
            IsCounterWindowActive = true;
            counterTimer = Mathf.Max(counterWindowDuration, counterTimer);
            if (!wasActive)
                OnCounterWindowStarted?.Invoke();
        }
        else if (blockCount == 0 && !silent)
        {
            // Hata olgusu icin: pencere kapanirken gercek bir tehdit hazirlaniyorsa ve hemen ardindan iserse ParryFailed.
            lastEmptyWindowEnd = CombatCore.Now;
            lastEmptyWindowHadThreat = CombatCore.Threats.AnyOpen(CombatCore.Now, ThreatBridge.MistakeWindow);
            emptyWindowSerial++;
            AudioManager.Play(AudioEventId.PlayerParryFail, gameObject);
            OnParryFail?.Invoke();
            // V3 bosa Parry olgusu (hata bandi; Tempo cezasi olgu abonesinde): yalniz gercek bir tehdit karsisinda. Bosluga
            // Parry notrdur (tasarim B.4.3): yalniz uzun bekleme. Yanlis yonun olgusu temas aninda yayimlandi.
            if (outcome == DefenseOutcomeClass.Whiff && lastEmptyWindowHadThreat)
                CombatCore.Publish(CombatFactKind.ParryWhiffed, CombatCore.Facts.NewRoot());
        }
    }

    /// <summary>
    /// Tek savunma sonucu: tehdit defteri karar verir. Ilk cozum odul (olgu, olay, pencere uzamasi, ses) uretir; ayni
    /// tehdidin sonraki temaslari yalniz hasari engeller. Bir pencere farkli tehditleri ayri ayri bloklayabilir; vurus
    /// duraklamasi pencere basina bir kez. Donen deger: hasar engellendi mi.
    /// </summary>
    private bool RegisterBlock(bool isRanged, GameObject sourceObject, int threatId, Vector2 contactDirection)
    {
        // Perk kancasi: ogrenilmis saldiriya karsi kusursuz pencere tehdit basina sinirli genisler (pencere yine acik olmali).
        DefenseOutcomeClass tier = defenseWindow.Classify(true, CombatCore.Now, PerkHooks.PerfectParryWindowBonus(threatId));
        bool isPerfect = enablePerfectParry && tier == DefenseOutcomeClass.Perfect;
        if (!isPerfect) tier = DefenseOutcomeClass.Normal;
        ThreatResolution res = CombatCore.Threats.Defend(threatId,
            isPerfect ? ThreatOutcome.PerfectParried : ThreatOutcome.Parried, CombatCore.Now);
        if (!res.defended)
            return false;  // tehdit parry'lenemez (agir) ya da zaten hasar verdi
        if (!res.first)
            return true;   // ayni tehdit: hasar yok, ikinci odul yok

        defenseWindow.Commit(tier);
        ThreatRecord record = CombatCore.Threats.Get(threatId);
        if (record != null) record.defenseClass = tier;
        // Perfect: ayni pencerede yeni yonle yeniden Parry yasal (eski pencere yeni basista basariyla kapanir).
        if (isPerfect) CombatCore.Actions.AllowRepeat(ActionKind.Parry);

        blockCount++;

        if (enableCounterWindow)
        {
            bool wasActive = IsCounterWindowActive;
            IsCounterWindowActive = true;
            counterTimer = Mathf.Max(counterWindowDuration, counterTimer);
            if (!wasActive)
                OnCounterWindowStarted?.Invoke();
        }

        float extension = currentWindowExtension;
        float effectiveMaxWindow = currentMaxParryWindow;
        if (isRanged)
        {
            extension *= currentProjectileWindowExtensionMultiplier;
            effectiveMaxWindow += currentProjectileMaxWindowBonus;
        }

        // Toplam acik kalma suresi tavanli (acilis + tavan); zaman cizgisi yalniz gercek bitis farki kadar uzar. Duzenli gelen
        // bloklar tek pencereyi sonsuza dek acik tutamaz, bekleme zamaninda baslar.
        float before = timer;
        timer = ParryWindowMath.ExtendedRemaining(parryElapsed, timer, extension, openedWindowDuration, effectiveMaxWindow);
        initialWindowDuration = Mathf.Max(initialWindowDuration, timer);
        if (timer > before)
            CombatCore.Actions.ExtendActive(ActionKind.Parry, timer - before, CombatCore.Now);

        // Duraklama ve kamera tepkisi ImpactDirector'da: Parry/PerfectParry olgusundan (ThreatBridge.Publish asagida).
        Vector2 resolvedDirection = GetCurrentParryDirection();

        if (isRanged)
            AudioManager.Play(AudioEventId.PlayerDeflect, gameObject, transform.position);
        else if (isPerfect)
            AudioManager.Play(AudioEventId.PlayerPerfectParry, gameObject, transform.position);
        else
            AudioManager.Play(AudioEventId.PlayerParry, gameObject, transform.position);

        EnemyBase enemy = sourceObject != null ? sourceObject.GetComponentInParent<EnemyBase>() : null;
        ThreatBridge.Publish(isPerfect ? CombatFactKind.PerfectParry : CombatFactKind.Parry, threatId, 0f, enemy);

        ParryEventData data = new ParryEventData
        {
            isRanged = isRanged,
            isPerfect = isPerfect,
            source = sourceObject,
            parryDirection = resolvedDirection,
            blockedCount = blockCount,
            threatId = threatId,
            outcome = tier,
            contactDirection = contactDirection
        };
        OnParrySuccess?.Invoke(isRanged);
        OnParryResolved?.Invoke(data);
        PerkHooks.ParryResolved(data);
        // Dusmanin tepkisi tehdit basina bir kez (ilk cozum, yakin dovus): IParryReactive kendi tepkisini verir, digerleri
        // varsayilan tepki. V3 baglami kademe, gard hasari, tepki sinifi ve temas yonunu tasir (hamleye ozgu uygulama P4).
        // Riposte otomatik degildir (tasarim 4.4): karsilik oyuncunun kendi saldirisidir (SkillFactProducers).
        // contactDirection oyuncudan kaynaga (temas/yaklasma vektoru) = ParryReactionContext sozlesmesi "oyuncudan dusmana
        // dogru savrulma yonu": isaret cevrilmez (eskiden ters isaretle dusmani oyuncuya dogru iterdi).
        if (ParryReactionRules.ShouldDispatch(res.first, isRanged, enemy != null))
            ParryReaction.Apply(enemy.gameObject, ParryReaction.MeleeContext(enemy, tier, contactDirection, threatId, gameObject));
        return true;
    }

    private void PerformActiveProjectileScan()
    {
        float maxRange = GetDeflectRange();

        int hitCount = Physics2D.OverlapCircleNonAlloc(transform.position, maxRange, projectileScanBuffer);
        for (int i = 0; i < hitCount; i++)
        {
            Collider2D hit = projectileScanBuffer[i];
            if (hit == null)
                continue;

            if (!hit.TryGetComponent<IDeflectable>(out var projectile))
                continue;

            if (projectile.ObjectOwner == gameObject || projectile.IsDeflected || !projectile.CanBeDeflected)
                continue;

            if (!ParryIdentityUtility.AllowsParry(hit.gameObject, ParryInteractionType.Projectile))
                continue;

            Vector2 velocity = VelocityOf(hit.gameObject);
            if (!CanDeflectProjectileAt(hit.transform.position, velocity))
                continue;

            int threatId = hit.TryGetComponent<IThreatCarrier>(out var carrier) ? carrier.ThreatId : 0;
            if (!RegisterBlock(true, hit.gameObject, threatId, ProjectileApproach(hit.transform.position, velocity)))
                continue;

            DeflectContext context = BuildDeflectContext();
            Vector2 surfaceNormal = ((Vector2)hit.transform.position - (Vector2)transform.position).normalized;
            if (surfaceNormal.sqrMagnitude > 0.001f)
            {
                context.useSurfaceNormal = true;
                context.deflectSurfaceNormal = surfaceNormal;
            }
            projectile.Deflect(context);
        }
    }

    /// <summary>Gelen yon (oyuncudan temasin geldigi yone) V3 sektorunde mi. Perk'lerin cift/donen yay kipleri korunur.</summary>
    private bool IsDirectionParryable(Vector2 incomingDirection)
    {
        float frontHalfAngle = useDualArc ? dualArcFrontHalfAngle : CurrentHalfAngle;
        if (rotateArcWhileActive && IsParryActive)
        {
            if (IsDirectionWithinRotatingSweep(incomingDirection, frontHalfAngle))
                return true;
        }
        else
        {
            Vector2 currentDir = GetCurrentParryDirection();
            if (Vector2.Angle(incomingDirection, currentDir) <= frontHalfAngle)
                return true;
        }

        if (!useDualArc || dualArcRearHalfAngle <= 0f)
            return false;

        if (rotateArcWhileActive && IsParryActive)
            return IsDirectionWithinRotatingSweep(incomingDirection, dualArcRearHalfAngle, true);

        return Vector2.Angle(incomingDirection, -GetCurrentParryDirection()) <= dualArcRearHalfAngle;
    }

    private bool IsDirectionWithinRotatingSweep(Vector2 incomingDirection, float halfAngle, bool useRearArc = false)
    {
        Vector2 baseDir = useRearArc ? -parryDirection : parryDirection;
        Vector2 currentDir = useRearArc ? -GetCurrentParryDirection() : GetCurrentParryDirection();

        float startAngle = Mathf.Atan2(baseDir.y, baseDir.x) * Mathf.Rad2Deg;
        float currentAngle = Mathf.Atan2(currentDir.y, currentDir.x) * Mathf.Rad2Deg;
        float targetAngle = Mathf.Atan2(incomingDirection.y, incomingDirection.x) * Mathf.Rad2Deg;

        float sweepDelta = Mathf.DeltaAngle(startAngle, currentAngle);
        float targetDelta = Mathf.DeltaAngle(startAngle, targetAngle);

        float minSweep = Mathf.Min(0f, sweepDelta) - halfAngle;
        float maxSweep = Mathf.Max(0f, sweepDelta) + halfAngle;

        if (targetDelta >= minSweep && targetDelta <= maxSweep)
            return true;

        return Mathf.Abs(Mathf.DeltaAngle(currentAngle, targetAngle)) <= halfAngle;
    }

    private Vector2 GetCurrentParryDirection()
    {
        if (!IsParryActive || !rotateArcWhileActive)
            return parryDirection;

        float activeWindowDuration = Mathf.Max(0.01f, initialWindowDuration);
        float configuredSweepDuration = rotatingArcDuration > 0.001f
            ? rotatingArcDuration
            : activeWindowDuration;
        float sweepDuration = Mathf.Max(0.01f, Mathf.Min(configuredSweepDuration, activeWindowDuration));
        float normalized = Mathf.Clamp01(parryElapsed / sweepDuration);
        float targetSweepDegrees = Mathf.Max(360f, rotatingArcDegreesPerSecond * sweepDuration);
        float degrees = Mathf.Lerp(0f, targetSweepDegrees, normalized);
        return Quaternion.Euler(0f, 0f, degrees) * parryDirection;
    }

    private float GetDeflectRange()
    {
        float attackOffset = (playerCombat != null && playerCombat.currentWeapon != null) ? playerCombat.currentWeapon.attackOffset : 1f;
        return playerCombat != null ? playerCombat.GetEffectiveRange() + attackOffset : 2.5f;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0f, 1f, 1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, 2.5f);
    }
}

public enum ProjectileParryMode
{
    Cone,
    EdgeLine
}
