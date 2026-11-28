using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerCombat : MonoBehaviour, IDamageable, ICombatTarget
{
    [Header("Stats")]
    public float maxHealth = 100f;
    public float currentHealth;

    [Header("Weapon")]
    public WeaponSO currentWeapon;
    public Transform attackPoint;
    public LayerMask enemyLayers;

    [Header("Weapon Database")]
    [Tooltip("Merkezi silah veritabani SO. Tek bir yerden tum silahlar cekilir.")]
    public WeaponDatabase weaponDatabase;

    [Header("Arc Visual")]
    [Tooltip("WeaponArcVisual component'i. Player'in altindaki child'a eklenir.")]
    public WeaponArcVisual weaponArcVisual;

    [Header("Kilic Supurmesi")]
    [Tooltip("Vuruslar kilicin savurus boyunca taradigi alandan tespit edilir. Bos ise calisma aninda eklenir.")]
    public BladeSweep bladeSweep;
    [Tooltip("Saldiri bicagi dusman bicagina degerse kilic carpismasi (iki saldiri da seker, dusman sendeler, tempo kazanilir).")]
    public bool enableBladeClash = true;
    [Tooltip("Bir savurusun suresi (sn). Animasyon gelince animasyon olaylari yonetecek.")]
    public float sweepDuration = 0.14f;
    [Tooltip("Bicagin oyuncuya en yakin noktasi (oyun birimi).")]
    public float sweepInnerRadius = 0.25f;
    [Tooltip("0 ise silah yayi (WeaponArcVisual.arcAngle) kullanilir.")]
    public float sweepArcOverride = 0f;
    [Tooltip("Acik ve BladeSweep'te bicak noktalari (bladeBase/bladeTip) atanmissa animasyondaki gercek kilic izlenir; degilse prosedurel yay.")]
    public bool useTrackedBlade = true;
    [Tooltip("Gercek kilic izlenirken vurus penceresinin suresi (sn), saldiri basindan itibaren.")]
    public float trackedWindowSeconds = 0.22f;
    [Tooltip("Kapali (onerilen): hasar silahin menzil ve yayindan gelir, animasyondaki kilic yalniz gorseldir. Acik: eski davranis, hasar animasyondaki 3D kilicin izdusumunden gelir (silah menzili yok sayilir, yavas silahta vurus kacar).")]
    public bool trackedBladeIsAuthority = false;
    private bool sweepClockwise;

    [Header("Vurus Guvenilirligi")]
    [Tooltip("Bekleme suresindeyken basilan saldiri bu kadar sure hatirlanir ve ilk firsatta cikar (sn). 0 = kapali.")]
    public float attackInputBuffer = 0.18f;
    [Tooltip("Nisan miknatisi: saldiri yonu en yakin dusmana en cok bu kadar derece cevrilir. 0 = kapali.")]
    public float aimAssistDegrees = 20f;
    [Tooltip("Miknatisin dusman aradigi koni, silah yayinin iki yanina eklenen derece.")]
    public float aimAssistExtraCone = 20f;
    [Tooltip("Hedef erisimin en cok bu kadar disindaysa saldiri kisa bir adimla baslar (oyun birimi). 0 = kapali.")]
    public float attackStepMaxDistance = 0.9f;
    public float attackStepSeconds = 0.06f;
    [Tooltip("Ilk iska komboyu sifirlamaz; art arda ikinci iska sifirlar.")]
    public bool forgiveFirstWhiff = true;
    [Tooltip("T0 kademesinde iska cezasinin carpani (dusuk tempoda iska oyuncuyu ezmesin).")]
    public float whiffPenaltyScaleAtT0 = 0.4f;

    private float bufferedAttackUntil;
    private Vector2 lockedAttackAim = Vector2.right;
    private float lockedAttackAimUntil;
    private float currentImpactTime;
    // Takas carpismasi: bekleyen vurusun bicagi ne zaman cikacak, ve carpisilan hedefin bu vurusta hasar almamasi.
    private float pendingStrikeAt = -99f;
    private EnemyBase strikeIgnoreTarget;
    private float strikeIgnoreUntil = -99f;
    private int consecutiveWhiffs;
    private static readonly Collider2D[] aimAssistBuffer = new Collider2D[24];

    [Header("Run Modifiers")]
    public float damageMultiplier = 1.0f;

    [Header("Action Facing / Movement Lock")]
    public bool lockMovementDuringAttack = true;
    public float attackActionLockDuration = 0.18f;
    public bool actionFacingDuringAttack = true;

    [Header("Upgrade Config")]
    [Tooltip("Hub yukseltme config'i - bonus can/hasar hesaplamak icin gerekli")]
    public UpgradeConfigSO upgradeConfig;

    [Header("Death")]
    public float deathTargetLossDelay = 0.7f;

    private float nextAttackTime;
    private float nextDamageTime;
    private bool isSwinging;
    private float swingEndTime;
    private float attackActionEndTime;
    private bool wasAttackActionActive;
    private bool finisherDamageImmune;
    private bool finisherActive;
    private Coroutine deathRoutine;

    private DashPerkController _dashPerks;
    private OverdrivePerkController _overdrivePerks;
    private CadencePerkController _cadencePerks;
    private CombatTelemetryHub _telemetry;
    private float externalCounterBonus;
    private bool clashedThisSwing; // kilic carpismasi bu savurusu bitirdi: bos savurma (whiff) sayilmaz
    private CounterFeedbackSource externalCounterSource = CounterFeedbackSource.Dash;

    private PlayerWeaponRuntime weaponRuntime;
    private PlayerFinisherController finisherController;
    private PlayerController playerController;
    private ParrySystem parrySystem;
    private IsoFacingController facingController;

    private Vector2 currentAimDir = Vector2.right;
    private int comboIndex;
    private float comboWindowTimer;
    private float lastComboWindowDuration;
    private int formComboLoops;
    private HeroFormController formController;
    private bool isExecutingComboStep;

    public event System.Action<int, int> OnComboChanged;
    public event System.Action<float, float> OnHealthChanged;
    public event System.Action<CounterFeedbackData> OnCounterFeedback;
    public event System.Action<PlayerAttackFeedbackData> OnAttackStarted;
    public event System.Action<PlayerAttackHitFeedbackData> OnAttackHit;
    public event System.Action<PlayerAttackFeedbackData> OnAttackEnded;
    /// <summary>
    /// Bir saldirinin savurusu tamamen bitti (MultiHit icin son vurustan sonra; iptal ya da olumde de) - saldiri basina TAM BIR KEZ.
    /// Dinleyiciler bekleyen bir saldiri sonucunu sonsuza dek beklemez.
    /// </summary>
    public event System.Action<PlayerSwingResult> OnSwingFinished;

    public Transform AttackPoint => attackPoint;
    public Transform TargetTransform => transform;
    public GameObject TargetObject => gameObject;
    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public bool IsAlive => !IsDead && currentHealth > 0f;
    public LayerMask EnemyLayers => enemyLayers;
    public Vector2 CurrentAimDirection => currentAimDir;
    public bool IsSwinging => isSwinging;
    /// <summary>Son baslatilan saldirinin hareket sekli (animasyon ve carpisma eslesmesi okur).</summary>
    public AttackMotion CurrentAttackMotion { get; private set; } = AttackMotion.SlashRightToLeft;
    private bool attackMotionAlternate;
    private ComboAccent activeAccent;
    private bool accentTempoPending;
    private ComboPatternTracker olcuTracker;
    /// <summary>Bu saldiri bir Olcu kalibinin vurgusu mu (PulseRingController Cakisma icin okur).</summary>
    public bool IsAccentAttack => activeAccent != null;
    private ComboPattern activeAccentPattern;

    // Saldiri kaydi: saldiri kimligi, vurus sayaclari ve savurusun bitisi (OnSwingFinished) icin.
    private sealed class SwingRecord
    {
        public int attackId;
        public ComboStepType stepType;
        public WeaponType weaponType;
        public bool isAccent;
        public ComboPattern accentPattern;
        public int hitCount;       // OnAttackHit sayisi (her MultiHit vurusu dahil)
        public bool anyHit;
        public int openSwings;     // henuz bitmemis savurus sayisi
        public bool sequenceDone;  // saldirinin tum vuruslari baslatildi
        public bool raised;        // OnSwingFinished yayinlandi
    }

    private int attackIdCounter;
    private SwingRecord currentSwing; // en son baslayan saldiri
    private readonly List<SwingRecord> liveSwings = new List<SwingRecord>();
    private readonly List<System.Func<float, float>> incomingDamageModifiers = new List<System.Func<float, float>>();

    /// <summary>Bir sonraki saldirinin izin verildigi an (Time.time cinsinden).</summary>
    public float NextAttackReadyTime => nextAttackTime;
    /// <summary>Kusanilan silah (yoksa null).</summary>
    public WeaponSO EquippedWeapon => currentWeapon;
    /// <summary>Kusanilan silahin nadirligi (kayitli deger, yoksa seviyeden turetilir).</summary>
    public WeaponRarity CurrentWeaponRarity => currentWeapon != null ? WeaponProgressionService.GetWeaponRarity(currentWeapon.weaponName) : WeaponRarity.Normal;
    /// <summary>Su an suren saldiri bir kalip vurgusuysa kalibi; degilse (ya da savurus bittiyse) null.</summary>
    public ComboPattern ActiveAccentPattern => currentSwing != null && currentSwing.isAccent && !currentSwing.raised ? currentSwing.accentPattern : null;
    private int feedbackComboStep = -1;
    private int feedbackComboLength;
    public bool IsAttackActionActive => isSwinging || Time.time < attackActionEndTime;
    public bool IsFinisherActive => finisherActive;
    public bool IsDead { get; private set; }

    public int CurrentWeaponLevel
    {
        get
        {
            if (weaponRuntime != null)
                return weaponRuntime.CurrentWeaponLevel;

            if (SaveManager.Instance == null || currentWeapon == null)
                return 0;

            return SaveManager.Instance.data.GetWeaponLevel(currentWeapon.weaponName);
        }
    }

    public float GetEffectiveDamage()
    {
        return currentWeapon == null ? 10f : GetResolvedWeaponStats().damage;
    }

    public float GetEffectiveAttackRate()
    {
        return currentWeapon == null ? 0.5f : GetResolvedWeaponStats().attackRate;
    }

    public float GetEffectiveRange()
    {
        return currentWeapon == null ? 1.5f : GetResolvedWeaponStats().range;
    }

    private void Awake()
    {
        weaponRuntime = new PlayerWeaponRuntime(this);
        finisherController = new PlayerFinisherController(this, weaponRuntime);
        playerController = GetComponent<PlayerController>();
        parrySystem = GetComponent<ParrySystem>();
        facingController = GetComponent<IsoFacingController>();
    }

    private void Start()
    {
        EnsureBladeSweep();

        LoadEquippedWeapon();
        ApplySavedUpgrades();

        currentHealth = maxHealth;

        if (RunManager.Instance != null && RunManager.Instance.roomsCleared > 0)
            RunManager.Instance.LoadPlayerState(this, TempoManager.Instance);

        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        _dashPerks = GetComponent<DashPerkController>();
        _overdrivePerks = GetComponent<OverdrivePerkController>();
        _cadencePerks = GetComponent<CadencePerkController>();
        _telemetry = CombatTelemetryHub.EnsureFor(gameObject);
        formController = HeroFormController.EnsureFor(gameObject);
        olcuTracker = ComboPatternTracker.EnsureFor(gameObject);
        PulseRingController.EnsureFor(gameObject);
        WeaponKitController.EnsureFor(gameObject);
    }

    /// <summary>Forma ozel ek vuruslarin (riposte, dash temasi, infaz patlamasi) temel hasari: silah x kalici yukseltme x tempo.</summary>
    public float GetFormBaseHitDamage()
    {
        float tempo = TempoManager.Instance != null ? TempoManager.Instance.GetDamageMultiplier() : 1f;
        return GetEffectiveDamage() * damageMultiplier * tempo;
    }

    private void ApplySavedUpgrades()
    {
        if (SaveManager.Instance == null || upgradeConfig == null)
            return;

        SaveData data = SaveManager.Instance.data;
        maxHealth = upgradeConfig.GetMaxHealth(data.bonusMaxHealth);
        damageMultiplier = upgradeConfig.GetDamageMultiplier(data.bonusDamageMultiplier);
    }

    public void RefreshFromSave()
    {
        ApplySavedUpgrades();
        currentHealth = Mathf.Min(currentHealth, maxHealth);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void LoadEquippedWeapon()
    {
        weaponRuntime?.LoadEquippedWeapon();
    }

    public void EquipWeapon(WeaponSO weapon)
    {
        weaponRuntime?.EquipWeapon(weapon);
    }

    private void Update()
    {
        Vector2 aimDir = ReadMouseAimDirection(currentAimDir.sqrMagnitude > 0.001f ? currentAimDir : Vector2.right);
        // Saldiri suresince yon kilitli kalir (miknatisla duzeltilmis yon fare oynasa da bozulmasin).
        if (Time.time < lockedAttackAimUntil)
            aimDir = lockedAttackAim;

        if (attackPoint != null && Camera.main != null && UnityEngine.InputSystem.Mouse.current != null)
        {
            UpdateAttackPointTransform(aimDir);
        }

        currentAimDir = aimDir;

        // Tamponlanan saldiri: bekleme biter bitmez cikar.
        if (bufferedAttackUntil > 0f)
        {
            if (Time.time > bufferedAttackUntil)
                bufferedAttackUntil = 0f;
            else if (Time.time >= nextAttackTime && !isExecutingComboStep)
            {
                bufferedAttackUntil = 0f;
                TryAttack();
            }
        }

        if (isSwinging && Time.time >= swingEndTime)
            isSwinging = false;

        parrySystem ??= GetComponent<ParrySystem>();
        bool isParrying = parrySystem != null && parrySystem.IsParryActive;
        if (isParrying)
            aimDir = parrySystem.CurrentParryDirection;

        bool isAttackActive = IsAttackActionActive;

        if (weaponArcVisual != null)
        {
            float attackOffset = currentWeapon != null ? GetResolvedWeaponStats().attackOffset : 1.0f;
            weaponArcVisual.range = GetEffectiveRange() + attackOffset;
            // Gorunen yay, vurus tespitinin kullandigi yayla ayni olsun.
            weaponArcVisual.arcAngle = GetAttackArcDegrees();

            float overrideAngle = -1f;
            if (isParrying)
                overrideAngle = parrySystem.IsOmniProjectileDeflectActive ? 360f : parrySystem.parryArcHalfAngle * 2f;
            bool isPerfectWindow = isParrying && parrySystem.IsPerfectWindowActive;
            weaponArcVisual.UpdateVisuals(
                transform.position,
                aimDir,
                isAttackActive,
                isParrying,
                overrideAngle,
                -1f,
                false,
                isPerfectWindow);
        }

        if (wasAttackActionActive && !isAttackActive)
            OnAttackEnded?.Invoke(BuildAttackFeedbackData(0f, ComboStepType.Normal));

        wasAttackActionActive = isAttackActive;
        comboWindowTimer -= Time.deltaTime;
    }

    public void TryAttack()
    {
        if (!CanAcceptCombatInput())
            return;

        if (isExecutingComboStep)
        {
            BufferAttack();
            return;
        }

        bool usedDashRecoveryBypass = false;
        if (Time.time < nextAttackTime)
        {
            bool canBypassRecovery = _dashPerks != null && _dashPerks.IsPostDashAttackSpeedActive;
            if (!canBypassRecovery)
            {
                BufferAttack();
                return;
            }

            float bypassWindow = GetEffectiveAttackRate() * _dashPerks.GetRecoveryResetRatio();
            if ((nextAttackTime - Time.time) > bypassWindow)
            {
                BufferAttack();
                return;
            }

            _dashPerks.ConsumeAttackSpeed();
            nextAttackTime = Time.time;
            usedDashRecoveryBypass = true;
        }

        parrySystem ??= GetComponent<ParrySystem>();
        if (parrySystem != null && parrySystem.IsParryActive)
            return;

        bufferedAttackUntil = 0f;
        AudioManager.Play(AudioEventId.PlayerAttack, gameObject);
        BeginOlcuAccent();
        if (_cadencePerks != null)
            _cadencePerks.NotifyAttackAction();
        _telemetry?.RecordAction(CombatActionType.Attack, gameObject);

        ComboStepData[] steps = currentWeapon?.comboSteps;
        if (steps == null || steps.Length == 0)
        {
            Attack();
            return;
        }

        bool continuingCombo = comboWindowTimer > 0f;
        if (comboWindowTimer <= 0f && comboIndex > 0)
        {
            comboIndex = 0;
            OnComboChanged?.Invoke(0, steps.Length);
        }

        // Form: Insan ritim vurusu (kombo penceresinin son kismi), Iblis sonsuz kombo turu.
        HeroFormProfile formProfile = HeroFormTuning.Active;
        if (!continuingCombo)
            formComboLoops = 0;
        float formStepBonus = 0f;
        if (formProfile.rhythmEarlyFraction > 0f && continuingCombo && lastComboWindowDuration > 0f
            && comboWindowTimer >= lastComboWindowDuration * (1f - formProfile.rhythmEarlyFraction))
        {
            // Insan: acele edilen vurus ritmi bozar.
            formStepBonus = -Mathf.Clamp01(formProfile.rhythmEarlyPenalty);
            if (DamagePopupManager.Instance != null)
                DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.2f, "ERKEN", TempoUITheme.TextDim, 4.5f);
        }
        else if (formProfile.rhythmWindowFraction > 0f && continuingCombo && lastComboWindowDuration > 0f
            && comboWindowTimer <= lastComboWindowDuration * formProfile.rhythmWindowFraction)
        {
            formStepBonus = formProfile.rhythmDamageBonus;
            if (DamagePopupManager.Instance != null)
                DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.2f, "RİTİM", TempoUITheme.Cyan, 5f);
        }

        WeaponResolvedStats stats = GetResolvedWeaponStats();
        ComboStepData step = steps[comboIndex];
        int firedIndex = comboIndex;
        feedbackComboStep = firedIndex;
        feedbackComboLength = steps.Length;
        BeginActionFacing(CalculateComboStepActionDuration(step, stats), step.type != ComboStepType.DashStrike, step.type, AccentMotionOr(step.motion));
        SwingRecord swing = currentSwing;

        comboIndex++;
        bool isLastStep = comboIndex >= steps.Length;
        if (isLastStep)
            comboIndex = 0;

        OnComboChanged?.Invoke(firedIndex + 1, steps.Length);

        float effectiveCooldown = Mathf.Max(step.cooldownAfter, stats.attackRate) * stats.recoveryMultiplier;
        if (_overdrivePerks != null)
            effectiveCooldown *= _overdrivePerks.GetAttackCooldownMultiplier();
        if (_cadencePerks != null)
            effectiveCooldown *= _cadencePerks.GetAttackCooldownMultiplier();

        if (!usedDashRecoveryBypass && _dashPerks != null && _dashPerks.IsPostDashAttackSpeedActive)
            _dashPerks.ConsumeAttackSpeed();

        if (formProfile.endlessCombo && formComboLoops > 0)
            effectiveCooldown /= 1f + Mathf.Min(formComboLoops * formProfile.comboLoopSpeedBonus, formProfile.comboLoopMaxSpeedBonus);

        nextAttackTime = Time.time + effectiveCooldown;
        StartCoroutine(ExecuteComboStep(step, isLastStep, stats, formStepBonus, swing));
    }

    private IEnumerator ExecuteComboStep(ComboStepData step, bool isLastStep, WeaponResolvedStats stats, float formStepBonus, SwingRecord swing)
    {
        if (step.isUninterruptible)
            isExecutingComboStep = true;

        float effectiveWindup = step.windupTime * stats.windupMultiplier;
        // Darbe gecikmesi: animasyon darbe karesini bu ana denk getirir (atilma vurusunda atilmanin kendisi gecikmedir).
        if (step.type != ComboStepType.DashStrike)
            effectiveWindup += stats.impactLead;
        pendingStrikeAt = Time.time + Mathf.Max(0f, effectiveWindup)
            + (step.type == ComboStepType.DashStrike ? Mathf.Max(0f, step.dashDuration) : 0f);
        if (effectiveWindup > 0f)
            yield return new WaitForSeconds(effectiveWindup);
        if (IsDead)
        {
            isExecutingComboStep = false;
            EndSwingSequence(swing); // olum: dinleyiciler savurusu sonsuza dek beklemesin
            yield break;
        }

        switch (step.type)
        {
            case ComboStepType.Normal:
                PerformHit(step.damageMultiplier, step.rangeBonus, step.type, step.stabilityDamageMultiplier, formStepBonus, swing);
                break;

            case ComboStepType.MultiHit:
                float damagePerHit = step.damageMultiplier / Mathf.Max(1, step.hitCount);
                for (int i = 0; i < step.hitCount; i++)
                {
                    if (IsDead)
                        break; // olumden sonra kalan darbeler baslatilmaz
                    PerformHit(damagePerHit, step.rangeBonus, step.type, step.stabilityDamageMultiplier, formStepBonus, swing);
                    if (i < step.hitCount - 1)
                        yield return new WaitForSeconds(step.timeBetweenHits);
                }
                break;

            case ComboStepType.DashStrike:
                PlayerController playerController = GetComponent<PlayerController>();
                if (_cadencePerks != null)
                    _cadencePerks.NotifyDashAction();
                if (playerController != null)
                    playerController.StartExternalDash(currentAimDir, step.dashSpeed, step.dashDuration);
                yield return new WaitForSeconds(step.dashDuration);
                if (!IsDead)
                    PerformHit(step.damageMultiplier, step.rangeBonus, step.type, step.stabilityDamageMultiplier, formStepBonus, swing);
                break;
        }

        EndSwingSequence(swing); // butun vuruslar baslatildi; son savurus bitince OnSwingFinished

        if (!isLastStep)
        {
            comboWindowTimer = step.comboWindow * stats.comboWindowMultiplier;
            lastComboWindowDuration = comboWindowTimer;
        }
        else if (HeroFormTuning.Active.endlessCombo)
        {
            // Iblis: kombo bitmez, basa doner ve her turda hizlanir.
            comboWindowTimer = Mathf.Max(step.comboWindow, 0.45f) * stats.comboWindowMultiplier;
            lastComboWindowDuration = comboWindowTimer;
            formComboLoops++;
        }
        else
        {
            comboWindowTimer = 0f;
            OnComboChanged?.Invoke(0, currentWeapon?.comboSteps?.Length ?? 0);
        }

        isExecutingComboStep = false;
    }

    private void PerformHit(float multiplier, float rangeBonus, ComboStepType stepType = ComboStepType.Normal, float stabilityStepMultiplier = 1f, float formStepBonus = 0f, SwingRecord swing = null)
    {
        WeaponResolvedStats stats = GetResolvedWeaponStats();
        swing ??= currentSwing ?? BeginSwingRecord(stepType);
        swing.openSwings++;

        isSwinging = true;
        swingEndTime = Time.time + 0.15f;

        if (activeAccent != null)
        {
            multiplier *= activeAccent.damageMultiplier;
            rangeBonus += activeAccent.rangeBonus;
            stabilityStepMultiplier *= activeAccent.stabilityMultiplier;
        }

        parrySystem ??= GetComponent<ParrySystem>();
        float counterBonus = parrySystem != null ? parrySystem.GetCounterMultiplier() : 0f;
        float dashCounterBonus = _dashPerks != null ? _dashPerks.GetCounterMultiplier() : 0f;

        float totalCounter = counterBonus + dashCounterBonus;
        float blindSpotBonus = _dashPerks != null ? _dashPerks.GetBlindSpotCounterBonus() : 0f;
        totalCounter += blindSpotBonus;
        totalCounter += externalCounterBonus;
        totalCounter *= stats.counterBonusMultiplier;

        float flowMarkBonus = _dashPerks != null ? _dashPerks.GetFlowMarkDamageBonus() : 0f;
        float huntBonus = _dashPerks != null ? _dashPerks.HuntKillBonus : 0f;
        float overdriveGlobalBonus = _overdrivePerks != null ? _overdrivePerks.GetGlobalDamageBonus(multiplier, totalCounter) : 0f;
        float cadenceGlobalBonus = _cadencePerks != null ? _cadencePerks.GetGlobalDamageBonus(multiplier, totalCounter) : 0f;

        float baseDamage = stats.damage;
        float tempoDamageMultiplier = TempoManager.Instance != null ? TempoManager.Instance.GetDamageMultiplier() : 1f;
        float totalDamage = baseDamage * damageMultiplier * tempoDamageMultiplier * multiplier
            * (1f + totalCounter)
            * (1f + flowMarkBonus)
            * (1f + huntBonus)
            * (1f + overdriveGlobalBonus + cadenceGlobalBonus)
            * (1f + formStepBonus);

        bool hitAny = false;
        // Takas carpismasi bu vurus cikmadan once olduysa savurus "carpisti" sayilir (iska cezasi yok).
        clashedThisSwing = strikeIgnoreTarget != null && Time.time < strikeIgnoreUntil;
        bool flowMarkAppliedThisAttack = false;
        bool perkTempoBonusApplied = false;

        void HandleHit(Collider2D hit)
        {
            if (hit == null)
                return;

                IDamageable damageable = hit.GetComponent<IDamageable>();
                if (damageable != null)
                {
                    EnemyBase enemy = hit.GetComponent<EnemyBase>();

                    // Takas carpismasiyla karsilanan dusman bu vurusta hasar almaz (bicaklar zaten carpisti).
                    if (enemy != null && enemy == strikeIgnoreTarget && Time.time < strikeIgnoreUntil)
                        return;

                    // Erken carpisma: dusman vurmak uzereyken (uyarinin son ani, tempoya gore daralir) govdesine vurulursa
                    // hasar yerine kilic carpismasi olur.
                    if (enemy != null && enableBladeClash && bladeSweep != null && bladeSweep.IsActive &&
                        BladeClash.TryEarlyClash(bladeSweep, enemy, ResolveHitFeedbackPoint(hit, currentAimDir)))
                        return;
                    float targetDamage = totalDamage;
                    if (enemy != null)
                    {
                        float overdriveTargetBonus = _overdrivePerks != null ? _overdrivePerks.GetTargetDamageBonus(enemy, multiplier, totalCounter) : 0f;
                        float cadenceTargetBonus = _cadencePerks != null ? _cadencePerks.GetTargetDamageBonus(enemy, multiplier, totalCounter) : 0f;
                        targetDamage *= 1f + overdriveTargetBonus + cadenceTargetBonus;
                    }

                    float beforeHealth = enemy != null ? enemy.CurrentHealth : 0f;
                    float appliedHealthDamage = targetDamage;
                    if (enemy != null)
                    {
                        EnemyDamagePayload payload = BuildEnemyDamagePayload(
                            enemy,
                            targetDamage,
                            stats,
                            multiplier,
                            counterBonus,
                            dashCounterBonus,
                            stepType,
                            stabilityStepMultiplier,
                            swing.isAccent);
                        if (BladeClash.IsStormActive)
                        {
                            // Celik Firtinasi: kisa sure her vurus gard kirar.
                            payload.stabilityDamage += BladeClash.StabilityDamage;
                            payload.hasExplicitStabilityDamage = true;
                        }
                        if (activeAccent != null && activeAccent.breaksGuard)
                        {
                            payload.stabilityDamage += BladeClash.StabilityDamage;
                            payload.hasExplicitStabilityDamage = true;
                        }
                        EnemyDamageResult damageResult = enemy.TakeDamage(payload);
                        appliedHealthDamage = damageResult.ignored ? 0f : damageResult.appliedHealthDamage;
                    }
                    else
                    {
                        damageable.TakeDamage(targetDamage);
                    }

                    if (TempoManager.Instance != null)
                    {
                        float tempoGain = stats.tempoGainOnHit;
                        if (!perkTempoBonusApplied)
                        {
                            if (_overdrivePerks != null)
                                tempoGain += _overdrivePerks.GetTempoGainOnHit();
                            if (_cadencePerks != null)
                                tempoGain += _cadencePerks.GetTempoGainOnHit();
                            perkTempoBonusApplied = true;
                        }

                        TempoManager.Instance.AddTempo(tempoGain);
                    }

                    bool killed = enemy != null && beforeHealth > 0f && enemy.CurrentHealth <= 0f;
                    _telemetry?.RecordHit(enemy, killed, multiplier, totalCounter, appliedHealthDamage);
                    int hitIndex = swing.hitCount++;
                    OnAttackHit?.Invoke(new PlayerAttackHitFeedbackData
                    {
                        attacker = gameObject,
                        enemy = enemy,
                        hitCollider = hit,
                        hitPoint = ResolveHitFeedbackPoint(hit, currentAimDir),
                        direction = ResolveFeedbackDirection(enemy, currentAimDir),
                        healthDamage = appliedHealthDamage,
                        attackMultiplier = multiplier,
                        totalCounterMultiplier = totalCounter,
                        killed = killed,
                        isHeavyHit = multiplier >= stats.heavyHitThreshold,
                        isParryCounter = counterBonus > 0f,
                        isDashAttack = stepType == ComboStepType.DashStrike || dashCounterBonus > 0f,
                        targetClass = enemy != null ? enemy.CombatClass : EnemyCombatClass.Normal,
                        attackId = swing.attackId,
                        hitIndex = hitIndex,
                        isAccent = swing.isAccent,
                        stepType = stepType,
                        weaponType = swing.weaponType,
                        damageMultiplier = stats.damage > 0.0001f ? targetDamage / stats.damage : multiplier
                    });

                    if (_overdrivePerks != null)
                        _overdrivePerks.NotifyEnemyHit(enemy, killed, multiplier, totalCounter);
                    if (_cadencePerks != null)
                        _cadencePerks.NotifyEnemyHit(enemy, killed, multiplier, totalCounter);
                    if (_cadencePerks != null)
                        _cadencePerks.TryWaveBounce(enemy, appliedHealthDamage);

                    if (enemy != null)
                    {
                        float staggerDuration = stats.extraStaggerOnHit;
                        if (multiplier >= stats.heavyHitThreshold)
                            staggerDuration += stats.extraStaggerOnHeavyHit;

                        if (staggerDuration > 0f)
                            enemy.Stun(staggerDuration);
                    }

                    hitAny = true;
                    if (accentTempoPending)
                    {
                        accentTempoPending = false;
                        if (activeAccent != null && activeAccent.tempoGain != 0f && TempoManager.Instance != null)
                            TempoManager.Instance.AddTempo(activeAccent.tempoGain);
                    }

                    if (enemy != null && _dashPerks != null)
                    {
                        if (_dashPerks.TryApplyFlowMark(enemy))
                            flowMarkAppliedThisAttack = true;

                        _dashPerks.TryChainBounce(enemy, totalDamage);
                        _dashPerks.TryBurst(enemy, baseDamage);
                    }
                }

                IDeflectable projectile = hit.GetComponent<IDeflectable>();
                if (projectile != null && projectile.CanBeDeflected)
                {
                    projectile.Deflect(DeflectContext.Default(gameObject));
                    if (TempoManager.Instance != null)
                        TempoManager.Instance.AddTempo(stats.tempoGainOnProjectileDeflect);
                }
        }

        void FinishAttack()
        {
            if (flowMarkAppliedThisAttack && _dashPerks != null)
                _dashPerks.ConsumeFlowMarkWindow();

            if (hitAny)
            {
                if (counterBonus > 0f && parrySystem != null)
                {
                    parrySystem.ConsumeCounter();
                    AudioManager.Play(AudioEventId.PlayerCounter, gameObject);
                    OnCounterFeedback?.Invoke(new CounterFeedbackData
                    {
                        source = CounterFeedbackSource.Parry,
                        multiplier = 1f + counterBonus,
                        worldPosition = transform.position
                    });
                }

                if (dashCounterBonus > 0f && _dashPerks != null)
                {
                    _dashPerks.ConsumeCounter();
                    AudioManager.Play(AudioEventId.PlayerCounter, gameObject);
                    OnCounterFeedback?.Invoke(new CounterFeedbackData
                    {
                        source = CounterFeedbackSource.Dash,
                        multiplier = 1f + dashCounterBonus,
                        worldPosition = transform.position
                    });
                }

                if (blindSpotBonus > 0f && _dashPerks != null)
                    _dashPerks.ConsumeBlindSpotBonus();

                if (externalCounterBonus > 0f)
                {
                    OnCounterFeedback?.Invoke(new CounterFeedbackData
                    {
                        source = externalCounterSource,
                        multiplier = 1f + externalCounterBonus,
                        worldPosition = transform.position
                    });
                    externalCounterBonus = 0f;
                }
            }

            if (hitAny || clashedThisSwing)
                consecutiveWhiffs = 0;

            if (!hitAny && !clashedThisSwing)
            {
                AudioManager.Play(AudioEventId.PlayerWhiff, gameObject);
                _telemetry?.RecordAction(CombatActionType.Whiff, gameObject);
                consecutiveWhiffs++;
                // Ilk iska komboyu bozmaz; art arda ikincisi bozar.
                if (!forgiveFirstWhiff || consecutiveWhiffs >= 2)
                    ResetComboState();

                if (TempoManager.Instance != null)
                {
                    float whiffPenalty = stats.whiffPenalty;
                    if (TempoManager.Instance.CurrentTier == TempoManager.TempoTier.T0)
                        whiffPenalty *= Mathf.Clamp01(whiffPenaltyScaleAtT0);
                    if (_overdrivePerks != null)
                        whiffPenalty = _overdrivePerks.ModifyWhiffTempoPenalty(whiffPenalty);
                    if (_cadencePerks != null)
                        whiffPenalty = _cadencePerks.ModifyWhiffTempoPenalty(whiffPenalty);

                    TempoManager.Instance.AddTempo(whiffPenalty);
                }
            }

            swing.anyHit |= hitAny;
            swing.openSwings--;
            TryRaiseSwingFinished(swing, false);
        }

        if (EnsureBladeSweep())
        {
            float arc = GetAttackArcDegrees();
            float weaponOffset = currentWeapon != null ? stats.attackOffset : 1f;
            float outer = weaponOffset + stats.range + rangeBonus;
            float sweepTime = Mathf.Max(0.02f, sweepDuration);
            swingEndTime = Mathf.Max(swingEndTime, Time.time + sweepTime);
            // Yay yonu hareket sekliyle ayni; coklu vurusta (MultiHit) her vurus yon degistirir.
            sweepClockwise = stepType == ComboStepType.MultiHit
                ? !sweepClockwise
                : AttackMotionUtility.ClockwiseFor(CurrentAttackMotion, !sweepClockwise);
            if (trackedBladeIsAuthority && useTrackedBlade && bladeSweep.bladeBase != null && bladeSweep.bladeTip != null)
            {
                // Eski/deneysel yol: animasyondaki gercek kilic, bicak noktalari pencere boyunca izlenir.
                float window = Mathf.Max(0.05f, trackedWindowSeconds);
                swingEndTime = Mathf.Max(swingEndTime, Time.time + window);
                bladeSweep.BeginTracked(window, (col, point) => HandleHit(col), FinishAttack);
            }
            else
            {
                bladeSweep.BeginArc(currentAimDir, sweepInnerRadius, outer, arc, sweepTime, sweepClockwise,
                    (col, point) => HandleHit(col), FinishAttack);
            }
            return;
        }

        FinishAttack();
    }

    private EnemyDamagePayload BuildEnemyDamagePayload(
        EnemyBase enemy,
        float healthDamage,
        WeaponResolvedStats stats,
        float attackMultiplier,
        float parryCounterBonus,
        float dashCounterBonus,
        ComboStepType stepType,
        float stabilityStepMultiplier,
        bool isAccent)
    {
        bool isDashAttack = stepType == ComboStepType.DashStrike || dashCounterBonus > 0f;
        bool isParryCounter = parryCounterBonus > 0f;
        float stabilityMultiplier = stats.stabilityDamageMultiplier * Mathf.Max(0f, stabilityStepMultiplier);

        if (isDashAttack)
            stabilityMultiplier *= Mathf.Max(0f, stats.dashAttackStabilityMultiplier);
        if (isParryCounter)
            stabilityMultiplier *= Mathf.Max(0f, stats.counterStabilityMultiplier);

        Vector2 hitDirection = Vector2.zero;
        if (enemy != null)
        {
            hitDirection = (Vector2)enemy.transform.position - (Vector2)transform.position;
            if (hitDirection.sqrMagnitude > 0.001f)
                hitDirection.Normalize();
        }

        return new EnemyDamagePayload
        {
            healthDamage = healthDamage,
            stabilityDamage = healthDamage * stabilityMultiplier,
            hasExplicitStabilityDamage = true,
            damageSource = isParryCounter ? EnemyDamageSource.ParryCounter : (isDashAttack ? EnemyDamageSource.DashAttack : EnemyDamageSource.PlayerAttack),
            hitDirection = hitDirection,
            instigator = gameObject,
            isFinisher = false,
            isParryCounter = isParryCounter,
            isDashAttack = isDashAttack,
            isCritical = attackMultiplier >= stats.heavyHitThreshold,
            isPerfectTiming = isParryCounter,
            isAccent = isAccent
        };
    }

    private bool EnsureBladeSweep()
    {
        if (bladeSweep == null)
        {
            bladeSweep = GetComponent<BladeSweep>();
            if (bladeSweep == null)
            {
                bladeSweep = gameObject.AddComponent<BladeSweep>();
                bladeSweep.layers = enemyLayers;
            }
        }

        // Kilic carpismasi: saldiri bicagi dusman bicagina degerse ikisi de seker (BladeClash).
        if (bladeSweep != null && enableBladeClash && bladeSweep.bladeContactHandler == null)
        {
            BladeSweep sweep = bladeSweep;
            sweep.owner = gameObject;
            sweep.bladeContactHandler = (other, point) => BladeClash.Resolve(sweep, other, point);
        }

        if (GetComponent<ParryBladeGuard>() == null && GetComponent<ParrySystem>() != null)
        {
            gameObject.AddComponent<ParryBladeGuard>();
            Debug.Log("PlayerCombat: Kilic supurmesi AKTIF (saldiri izi mor-cyan, parry izi beyaz-cyan).", this);
        }

        return bladeSweep != null;
    }

    private void Attack()
    {
        WeaponResolvedStats stats = GetResolvedWeaponStats();
        float effectiveCooldown = stats.attackRate * stats.recoveryMultiplier;
        if (_overdrivePerks != null)
            effectiveCooldown *= _overdrivePerks.GetAttackCooldownMultiplier();
        if (_cadencePerks != null)
            effectiveCooldown *= _cadencePerks.GetAttackCooldownMultiplier();

        nextAttackTime = Time.time + effectiveCooldown;
        feedbackComboStep = -1;
        feedbackComboLength = 0;
        BeginActionFacing(attackActionLockDuration, true, ComboStepType.Normal, AccentMotionOr(AttackMotion.Auto));
        SwingRecord swing = currentSwing;
        pendingStrikeAt = Time.time + Mathf.Max(0f, stats.impactLead);
        if (stats.impactLead > 0.001f)
        {
            StartCoroutine(DelayedSingleHit(stats.impactLead, swing));
        }
        else
        {
            PerformHit(1f, 0f, ComboStepType.Normal, 1f, 0f, swing);
            EndSwingSequence(swing);
        }
    }

    private IEnumerator DelayedSingleHit(float lead, SwingRecord swing)
    {
        yield return new WaitForSeconds(lead);
        if (!IsDead)
            PerformHit(1f, 0f, ComboStepType.Normal, 1f, 0f, swing);
        EndSwingSequence(swing); // olduyse de dinleyiciler beklemesin
    }

    private void BeginOlcuAccent()
    {
        activeAccent = null;
        activeAccentPattern = null;
        accentTempoPending = false;
        olcuTracker ??= ComboPatternTracker.EnsureFor(gameObject);
        if (olcuTracker == null) return;
        activeAccent = olcuTracker.ConsumeAccentForAttack(out ComboPattern pattern);
        if (activeAccent == null) return;
        activeAccentPattern = pattern;
        accentTempoPending = activeAccent.tempoGain != 0f;
        if (DamagePopupManager.Instance != null && pattern != null)
            DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.6f, pattern.displayName.ToUpper(new System.Globalization.CultureInfo("tr-TR")) + "!", TempoUITheme.Cyan, 6f);
    }

    // ===================== SALDIRI KAYDI / OnSwingFinished =====================

    private SwingRecord BeginSwingRecord(ComboStepType stepType)
    {
        SwingRecord record = new SwingRecord
        {
            attackId = ++attackIdCounter,
            stepType = stepType,
            weaponType = WeaponArchetypeDefaults.ResolveWeaponType(currentWeapon),
            isAccent = activeAccent != null,
            accentPattern = activeAccent != null ? activeAccentPattern : null
        };
        currentSwing = record;
        liveSwings.Add(record);
        return record;
    }

    /// <summary>Saldirinin butun vuruslari baslatildi (ya da saldiri iptal oldu); acik savurus kalmadiysa sonucu yayinlar.</summary>
    private void EndSwingSequence(SwingRecord record)
    {
        if (record == null)
            return;
        record.sequenceDone = true;
        TryRaiseSwingFinished(record, false);
    }

    private void TryRaiseSwingFinished(SwingRecord record, bool force)
    {
        if (record == null || record.raised)
            return;
        if (!force && !(record.sequenceDone && record.openSwings <= 0))
            return;

        record.raised = true;
        liveSwings.Remove(record);
        try
        {
            OnSwingFinished?.Invoke(new PlayerSwingResult
            {
                attackId = record.attackId,
                time = Time.time,
                anyHit = record.anyHit,
                hitCount = record.hitCount,
                isAccent = record.isAccent,
                weaponType = record.weaponType,
                stepType = record.stepType
            });
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
        }
    }

    /// <summary>Bekleyen butun saldirilarin sonucunu hemen yayinlar (olum, devre disi kalma).</summary>
    private void FlushLiveSwings()
    {
        for (int i = liveSwings.Count - 1; i >= 0; i--)
            TryRaiseSwingFinished(liveSwings[i], true);
    }

    private void OnDisable()
    {
        FlushLiveSwings();
    }

    /// <summary>Gelen hasara (perk carpanlari ve form emilimi sonrasi, saglik dusmeden once) uygulanan degistirici ekler.</summary>
    public void AddIncomingDamageModifier(System.Func<float, float> modifier)
    {
        if (modifier != null && !incomingDamageModifiers.Contains(modifier))
            incomingDamageModifiers.Add(modifier);
    }

    public void RemoveIncomingDamageModifier(System.Func<float, float> modifier)
    {
        if (modifier != null)
            incomingDamageModifiers.Remove(modifier);
    }

    private AttackMotion AccentMotionOr(AttackMotion fallback)
    {
        return activeAccent != null && activeAccent.motion != AttackMotion.Auto ? activeAccent.motion : fallback;
    }

    private void BufferAttack()
    {
        if (attackInputBuffer > 0f)
            bufferedAttackUntil = Time.time + attackInputBuffer;
    }

    /// <summary>Savurus yayinin acisi (derece): elle verilen deger, yoksa silahin kendi yayi.</summary>
    public float GetAttackArcDegrees()
    {
        if (sweepArcOverride > 0f)
            return sweepArcOverride;
        return currentWeapon != null ? Mathf.Max(10f, GetResolvedWeaponStats().arcDegrees) : 90f;
    }

    /// <summary>Tusa basistan darbenin ortasina kadar gecen sure (sn); animasyon surucusu darbe karesini buna hizalar.</summary>
    public float CurrentImpactTime => currentImpactTime;

    /// <summary>
    /// Nisan miknatisi ve adim. Farenin gosterdigi yonun yakininda (silah yayi + ek koni) canli dusman varsa
    /// yonu ona dogru en cok aimAssistDegrees kadar cevirir; hedef erisimin hemen disindaysa kisa bir adim atar.
    /// Fareyle bambaska bir yere nisan alindiysa dokunmaz.
    /// </summary>
    private Vector2 ApplyAimAssist(Vector2 aim, float reach, float arcDegrees, bool allowStep)
    {
        if (aim.sqrMagnitude < 0.0001f) return aim;
        aim.Normalize();
        // Oyuncu ayari (Ayarlar > Nisan yardimi) kapaliysa miknatis da adim da yok.
        if (!TempoSettings.AimAssist) return aim;
        if (aimAssistDegrees <= 0f && attackStepMaxDistance <= 0f) return aim;

        float searchRadius = reach + Mathf.Max(0f, attackStepMaxDistance) + 0.5f;
        var filter = new ContactFilter2D { useLayerMask = true, layerMask = enemyLayers, useTriggers = true };
        int count = Physics2D.OverlapCircle(transform.position, searchRadius, filter, aimAssistBuffer);

        float cone = arcDegrees * 0.5f + Mathf.Max(0f, aimAssistExtraCone);
        Transform best = null;
        float bestScore = float.MaxValue;
        Vector2 bestDelta = Vector2.zero;
        for (int i = 0; i < count; i++)
        {
            Collider2D col = aimAssistBuffer[i];
            if (col == null) continue;
            EnemyBase enemy = col.GetComponentInParent<EnemyBase>();
            if (enemy == null || enemy.IsDying) continue;

            Vector2 delta = (Vector2)enemy.transform.position - (Vector2)transform.position;
            float dist = delta.magnitude;
            if (dist < 0.05f) continue;
            float angle = Vector2.Angle(aim, delta);
            if (angle > cone) continue;

            // Once aciya, sonra mesafeye gore: farenin gosterdigi dusman kazanir.
            float score = angle + dist * 6f;
            if (score < bestScore)
            {
                bestScore = score;
                best = enemy.transform;
                bestDelta = delta;
            }
        }

        if (best == null) return aim;

        Vector2 toTarget = bestDelta.normalized;
        if (aimAssistDegrees > 0f)
        {
            float signed = Vector2.SignedAngle(aim, toTarget);
            float turn = Mathf.Clamp(signed, -aimAssistDegrees, aimAssistDegrees);
            aim = (Vector2)(Quaternion.Euler(0f, 0f, turn) * aim);
        }

        if (allowStep && attackStepMaxDistance > 0f)
        {
            float gap = bestDelta.magnitude - reach + 0.2f; // 0.2: kenarda degil, yayin icinde bitsin
            if (gap > 0.05f && gap <= attackStepMaxDistance + 0.2f)
            {
                playerController ??= GetComponent<PlayerController>();
                playerController?.StartAttackStep(toTarget, Mathf.Min(gap, attackStepMaxDistance), Mathf.Max(0.02f, attackStepSeconds));
            }
        }

        return aim.normalized;
    }

    private Vector2 ReadMouseAimDirection(Vector2 fallback)
    {
        if (Camera.main == null || UnityEngine.InputSystem.Mouse.current == null)
            return fallback.sqrMagnitude > 0.001f ? fallback.normalized : Vector2.right;

        // Derinlik kamerasinda ekran noktasi zemin duzlemine indirilir (IsoView).
        Vector2 mousePos = IsoView.ScreenToGameplay(UnityEngine.InputSystem.Mouse.current.position.ReadValue());
        Vector3 dir = (Vector3)mousePos - transform.position;
        dir.z = 0f;

        Vector2 aimDir = new Vector2(dir.x, dir.y);
        if (aimDir.sqrMagnitude <= 0.0001f)
            return fallback.sqrMagnitude > 0.001f ? fallback.normalized : Vector2.right;

        return aimDir.normalized;
    }

    private void BeginActionFacing(float duration, bool allowMovementLock, ComboStepType stepType = ComboStepType.Normal, AttackMotion motion = AttackMotion.Auto)
    {
        float lockDuration = Mathf.Max(0.01f, duration);
        BeginSwingRecord(stepType); // saldiri kimligi: bu cagri saldiri basina bir kez gelir
        // Hareket sekli: adimda belirtilmediyse atilma vurusu saplama, digerleri sirayla sag-sol.
        if (motion == AttackMotion.Auto && stepType == ComboStepType.DashStrike) motion = AttackMotion.Thrust;
        CurrentAttackMotion = AttackMotionUtility.Resolve(motion, false, ref attackMotionAlternate);
        lockedAttackAimUntil = 0f;
        currentAimDir = ReadMouseAimDirection(currentAimDir);
        {
            WeaponResolvedStats aimStats = GetResolvedWeaponStats();
            float reach = currentWeapon != null ? aimStats.attackOffset + aimStats.range : 1.5f;
            float lead = stepType == ComboStepType.DashStrike ? 0f : aimStats.impactLead;
            currentImpactTime = lead + Mathf.Max(0.02f, sweepDuration) * 0.5f;
            // Atilma vurusu kendi hareketini yapar; adim yalniz normal ve coklu vurusta.
            currentAimDir = ApplyAimAssist(currentAimDir, reach, GetAttackArcDegrees(), stepType != ComboStepType.DashStrike);
            lockedAttackAim = currentAimDir;
            lockedAttackAimUntil = Time.time + Mathf.Max(lockDuration, lead + sweepDuration);
        }
        UpdateAttackPointTransform(currentAimDir);
        attackActionEndTime = Mathf.Max(attackActionEndTime, Time.time + lockDuration);
        OnAttackStarted?.Invoke(BuildAttackFeedbackData(lockDuration, stepType));

        if (actionFacingDuringAttack)
        {
            facingController ??= GetComponent<IsoFacingController>();
            facingController?.SetActionFacingOverride(currentAimDir, lockDuration);
        }

        if (allowMovementLock && lockMovementDuringAttack)
        {
            playerController ??= GetComponent<PlayerController>();
            playerController?.ApplyMovementLock(lockDuration, false);
            playerController?.StopMovementVelocity();
        }
    }

    private PlayerAttackFeedbackData BuildAttackFeedbackData(float duration, ComboStepType stepType)
    {
        WeaponResolvedStats stats = GetResolvedWeaponStats();
        float attackOffset = currentWeapon != null ? stats.attackOffset : 1f;
        Vector2 direction = currentAimDir.sqrMagnitude > 0.001f ? currentAimDir.normalized : Vector2.right;

        return new PlayerAttackFeedbackData
        {
            attacker = gameObject,
            attackPoint = attackPoint,
            origin = transform.position,
            direction = direction,
            range = stats.range + attackOffset,
            arcAngle = GetAttackArcDegrees(),
            duration = duration,
            impactTime = currentImpactTime,
            isDashAttack = stepType == ComboStepType.DashStrike,
            motion = CurrentAttackMotion,
            comboStep = feedbackComboStep,
            comboLength = feedbackComboLength,
            weaponType = currentWeapon != null ? currentWeapon.weaponType : WeaponType.Unknown,
            attackId = currentSwing != null ? currentSwing.attackId : 0,
            stepType = stepType,
            isAccent = currentSwing != null && currentSwing.isAccent
        };
    }

    private Vector3 ResolveHitFeedbackPoint(Collider2D hit, Vector2 direction)
    {
        if (hit == null)
            return transform.position + (Vector3)(direction.normalized * Mathf.Max(0.35f, GetEffectiveRange() * 0.5f));

        Vector2 referencePoint = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position;
        Vector2 point = hit.ClosestPoint(referencePoint);
        if (((Vector2)hit.transform.position - point).sqrMagnitude < 0.0001f && direction.sqrMagnitude > 0.001f)
            point = (Vector2)hit.transform.position - direction.normalized * 0.2f;

        return new Vector3(point.x, point.y, hit.transform.position.z);
    }

    private Vector2 ResolveFeedbackDirection(EnemyBase enemy, Vector2 fallback)
    {
        if (enemy != null)
        {
            Vector2 direction = (Vector2)enemy.transform.position - (Vector2)transform.position;
            if (direction.sqrMagnitude > 0.001f)
                return direction.normalized;
        }

        return fallback.sqrMagnitude > 0.001f ? fallback.normalized : Vector2.right;
    }

    private float CalculateComboStepActionDuration(ComboStepData step, WeaponResolvedStats stats)
    {
        if (step == null)
            return attackActionLockDuration;

        float duration = Mathf.Max(0f, step.windupTime * stats.windupMultiplier);
        switch (step.type)
        {
            case ComboStepType.MultiHit:
                duration += Mathf.Max(attackActionLockDuration, Mathf.Max(1, step.hitCount) * Mathf.Max(0.01f, step.timeBetweenHits));
                break;
            case ComboStepType.DashStrike:
                duration += Mathf.Max(attackActionLockDuration, step.dashDuration);
                break;
            default:
                duration += attackActionLockDuration;
                break;
        }

        return Mathf.Max(attackActionLockDuration, duration);
    }

    private void UpdateAttackPointTransform(Vector2 aimDir)
    {
        if (attackPoint == null)
            return;

        float angle = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg;
        attackPoint.rotation = Quaternion.Euler(0f, 0f, angle);

        float offset = currentWeapon != null ? GetResolvedWeaponStats().attackOffset : 1.0f;
        attackPoint.position = transform.position + (Vector3)(aimDir * offset);
    }

    public void TakeDamage(float amount)
    {
        if (finisherDamageImmune)
            return;

        // Kilic carpismasinin hemen ardi: kimse hasar almaz (dogrudan hasar veren yollar dahil).
        if (BladeClash.IsPlayerImmune)
            return;

        if (IsDead)
            return;

        if (Time.time < nextDamageTime)
            return;

        PlayerController playerController = GetComponent<PlayerController>();
        if (playerController != null && playerController.IsInvulnerable)
            return;

        if (_overdrivePerks != null)
            amount *= _overdrivePerks.GetIncomingDamageMultiplier();
        if (_cadencePerks != null)
            amount *= _cadencePerks.GetIncomingDamageMultiplier();

        // Form: Iblis Kanli Kabul hasarin bir kismini emer ve tempo cezasini kaldirir.
        bool skipTempoPenalty = false;
        if (formController != null)
            amount = formController.ModifyIncomingDamage(amount, out skipTempoPenalty);

        // Disaridan kaydedilen hasar degistiriciler (silah kiti, yemin): kayit sirasiyla, saglik dusmeden once.
        for (int i = 0; i < incomingDamageModifiers.Count; i++)
        {
            System.Func<float, float> modifier = incomingDamageModifiers[i];
            if (modifier != null)
                amount = Mathf.Max(0f, modifier(amount));
        }

        nextDamageTime = Time.time + 0.2f;

        currentHealth -= amount;
        _telemetry?.RecordDamageTaken(amount);
        AudioManager.Play(AudioEventId.PlayerDamageTaken, gameObject);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (DamagePopupManager.Instance != null && amount > 0f)
        {
            // Oyuncunun aldigi hasar: buyuk kirmizi sayi (dusmana verilen sarilardan ayrilsin).
            if (TempoSettings.DamageNumbers)
                DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.2f, $"-{Mathf.CeilToInt(amount)}", new Color(1f, 0.27f, 0.27f), 7.5f);
            DamagePopupManager.Instance.CreateHitParticle(transform.position);
            // Kizil kivilcim ve beyaz siluet: hasar aninin govdede okunmasi (yon bilinmedigi icin nisanin tersine).
            HitSpray.EmitOnPlayer(transform.position, -currentAimDir, maxHealth > 0f ? amount / maxHealth * 4f : 0.5f);
            ModelHitFlash.Flash(gameObject, new Color(1f, 0.35f, 0.35f), 0.06f, -currentAimDir);
        }

        if (CameraShakeManager.Instance != null && amount > 0f)
            {
            // Hissiyat: sarsinti darbenin can yuzdesine gore (eskiden her darbe 6 guc).
            GameFeelSO feel = GameFeel.Asset;
            float fraction = maxHealth > 0f ? amount / maxHealth : 0.1f;
            CameraShakeManager.Instance.ShakeCamera(feel.hurtShakeBase + feel.hurtShakePerHealthFraction * fraction, feel.hurtShakeSeconds);
        }

        if (TempoManager.Instance != null && amount > 0f && !skipTempoPenalty)
            TempoManager.Instance.ApplyDamagePenalty();

        if (currentHealth <= 0f)
            Die();
    }

    public void UpdateHealthUI()
    {
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void Heal(float amount)
    {
        if (currentHealth >= maxHealth || amount <= 0f)
            return;

        currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
        UpdateHealthUI();
        AudioManager.Play(AudioEventId.PlayerHeal, gameObject);

        if (DamagePopupManager.Instance != null && amount >= 1f)
            DamagePopupManager.Instance.CreateText(transform.position + Vector3.up, $"+{amount}", Color.green, 5f);
    }

    public void Stun(float duration)
    {
    }

    public void OnFinisher(UnityEngine.InputSystem.InputValue value)
    {
        if (!value.isPressed)
            return;
        if (!CanAcceptCombatInput())
            return;

        finisherController?.TryExecute();
    }

    private bool CanAcceptCombatInput()
    {
        if (IsDead)
            return false;

        if (ModalUIManager.HasOpenModal)
            return false;

        if (finisherController != null && finisherController.IsExecuting)
            return false;

        if (GameManager.Instance == null)
            return true;

        return GameManager.Instance.CurrentState == GameManager.GameState.Gameplay;
    }

    private void Die()
    {
        if (IsDead)
            return;

        IsDead = true;
        currentHealth = 0f;
        nextDamageTime = float.PositiveInfinity;
        finisherDamageImmune = true;
        isSwinging = false;
        swingEndTime = 0f;
        attackActionEndTime = 0f;
        ResetComboState();
        FlushLiveSwings(); // yarida kalan savurus sonuclari yayinlansin

        AudioManager.Play(AudioEventId.PlayerDeath, gameObject);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        playerController ??= GetComponent<PlayerController>();
        playerController?.EnterDeathState();


        if (GameManager.Instance != null)
            GameManager.Instance.SetState(GameManager.GameState.GameOver);

        if (deathRoutine != null)
            StopCoroutine(deathRoutine);
        deathRoutine = StartCoroutine(DeathCleanupRoutine());
    }

    private IEnumerator DeathCleanupRoutine()
    {
        float delay = Mathf.Max(0.05f, deathTargetLossDelay);
        yield return new WaitForSecondsRealtime(delay);

        if (this != null && gameObject != null)
            Destroy(gameObject);
    }

    /// <summary>
    /// Takas carpismasi icin: oyuncunun islenmis bir vurusu bu hedefe yoneliyor mu, ve bicagin cikmasina ne kadar var.
    /// Savurus suruyorsa 0; darbe gecikmesindeyse kalan sure. Hedef silahin erisimi ve yay acisi icinde olmali.
    /// </summary>
    public bool TryGetCommittedStrike(Vector2 target, out float timeToImpact)
    {
        timeToImpact = 0f;
        if (IsDead || !enableBladeClash)
            return false;

        bool swinging = bladeSweep != null && bladeSweep.IsActive;
        bool pending = Time.time <= pendingStrikeAt;
        if (!swinging && !pending)
            return false;

        Vector2 toTarget = target - (Vector2)transform.position;
        WeaponResolvedStats stats = GetResolvedWeaponStats();
        float reach = (currentWeapon != null ? stats.attackOffset + stats.range : 1.5f) + 0.5f;
        if (toTarget.sqrMagnitude > reach * reach)
            return false;

        Vector2 aim = Time.time < lockedAttackAimUntil ? lockedAttackAim : currentAimDir;
        if (aim.sqrMagnitude > 0.0001f && toTarget.sqrMagnitude > 0.04f &&
            Vector2.Angle(aim, toTarget) > GetAttackArcDegrees() * 0.5f + 15f)
            return false;

        timeToImpact = swinging ? 0f : Mathf.Max(0f, pendingStrikeAt - Time.time);
        return true;
    }

    /// <summary>Takas carpismasi: carpisilan dusman bu vurusun (ve bekleyen savurusun) geri kalaninda hasar almaz.</summary>
    public void IgnoreTargetForCurrentStrike(EnemyBase target)
    {
        if (target == null)
            return;
        if (bladeSweep != null && bladeSweep.IsActive)
            bladeSweep.IgnoreOwner(target.gameObject);
        strikeIgnoreTarget = target;
        strikeIgnoreUntil = Mathf.Max(Time.time, pendingStrikeAt) + Mathf.Max(0.02f, sweepDuration) + 0.1f;
    }

    /// <summary>Carpismayla karsilanan bir vurusun can kaybini geri verir (hasar ayni karede carpismadan once islendiyse).</summary>
    public void RefundClashedDamage(float amount)
    {
        if (IsDead || amount <= 0f)
            return;
        currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
        UpdateHealthUI();
    }

    /// <summary>Kilic carpismasi bu savurusu bitirdi: kombo ve tempo bos savurma cezasi almaz.</summary>
    public void NotifyBladeClash()
    {
        clashedThisSwing = true;
    }

    public void GrantExternalCounterBonus(float bonus, CounterFeedbackSource source)
    {
        if (bonus <= 0f)
            return;

        externalCounterBonus = Mathf.Max(externalCounterBonus, bonus);
        externalCounterSource = source;
    }

    public void ResetComboState()
    {
        comboIndex = 0;
        comboWindowTimer = 0f;
        isExecutingComboStep = false;
        OnComboChanged?.Invoke(0, currentWeapon?.comboSteps?.Length ?? 0);
    }

    public void SetFinisherActive(bool active)
    {
        finisherActive = active;
        if (active)
            nextAttackTime = Time.time + 0.15f;
    }

    public void SetFinisherDamageImmune(bool active)
    {
        finisherDamageImmune = active;
    }

    public void NotifyFinisherSkillTriggered()
    {
        if (_cadencePerks != null)
            _cadencePerks.NotifySkillAction();

        _telemetry?.RecordAction(CombatActionType.Skill, gameObject);
    }

    public void RecordFinisherHit(EnemyBase enemy, bool killed, float damage)
    {
        _telemetry?.RecordHit(enemy, killed, 1f, 0f, damage);

        if (_overdrivePerks != null)
            _overdrivePerks.NotifyEnemyHit(enemy, killed, 1f, 0f);
        if (_cadencePerks != null)
            _cadencePerks.NotifyEnemyHit(enemy, killed, 1f, 0f);
    }

    public string GetWeaponDebugSummary()
    {
        return weaponRuntime != null ? weaponRuntime.BuildDebugSummary(finisherController) : string.Empty;
    }

    private WeaponResolvedStats GetResolvedWeaponStats()
    {
        if (weaponRuntime != null)
            return weaponRuntime.GetResolvedStats();

        return WeaponUpgradeResolver.Resolve(currentWeapon, CurrentWeaponLevel, string.Empty);
    }

    private void OnDrawGizmosSelected()
    {
        if (attackPoint == null)
            return;

        Gizmos.DrawWireSphere(attackPoint.position, currentWeapon != null ? GetEffectiveRange() : 0.5f);
    }
}

public struct PlayerAttackFeedbackData
{
    public GameObject attacker;
    public Transform attackPoint;
    public Vector3 origin;
    public Vector2 direction;
    public float range;
    public float arcAngle;
    public float duration;
    /// <summary>Tusa basistan darbenin ortasina kadar sure (sn). 0 = bilinmiyor.</summary>
    public float impactTime;
    public bool isDashAttack;
    /// <summary>Saldirinin hareket sekli (Auto cozulmus).</summary>
    public AttackMotion motion;
    /// <summary>Kombo adimi (0 tabanli); kombo disi vurusta -1.</summary>
    public int comboStep;
    public int comboLength;
    public WeaponType weaponType;
    /// <summary>Saldiri kimligi: her saldiri/kombo adiminda bir artar (1'den baslar).</summary>
    public int attackId;
    public ComboStepType stepType;
    /// <summary>Saldiri bir Olcu kalibi vurgusu.</summary>
    public bool isAccent;
}

/// <summary>Bir saldirinin savurusu bitti (PlayerCombat.OnSwingFinished). Saldiri basina tam bir kez.</summary>
public struct PlayerSwingResult
{
    public int attackId;
    public float time;
    public bool anyHit;
    public int hitCount;
    public bool isAccent;
    public WeaponType weaponType;
    public ComboStepType stepType;
}

public struct PlayerAttackHitFeedbackData
{
    public GameObject attacker;
    public EnemyBase enemy;
    public Collider2D hitCollider;
    public Vector3 hitPoint;
    public Vector2 direction;
    public float healthDamage;
    public float attackMultiplier;
    public float totalCounterMultiplier;
    public bool killed;
    public bool isHeavyHit;
    public bool isParryCounter;
    public bool isDashAttack;
    public EnemyCombatClass targetClass;
    /// <summary>Saldiri kimligi (PlayerAttackFeedbackData.attackId ile ayni).</summary>
    public int attackId;
    /// <summary>Bu saldiri icindeki vurus sirasi (0 tabanli; her MultiHit vurusu ayri sayilir).</summary>
    public int hitIndex;
    public bool isAccent;
    public ComboStepType stepType;
    public WeaponType weaponType;
    /// <summary>Bu vurusun dusman savunmasindan ONCE toplam hasari / silahin taban hasari.</summary>
    public float damageMultiplier;
}
