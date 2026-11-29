using UnityEngine;

public class ParrySystem : MonoBehaviour
{
    private static readonly Collider2D[] projectileScanBuffer = new Collider2D[32];

    [Header("Parry Timing")]
    [Tooltip("Parry penceresi (saniye). Ornek: 0.15 - 0.20")]
    public float parryWindow = 0.18f;
    [Tooltip("Parry kacarsa recovery suresi (saniye).")]
    public float parryRecovery = 0.08f;

    [Header("Multi-Block Window Extension")]
    [Tooltip("Her basarili blokta pencere kac saniye uzasin.")]
    public float windowExtensionPerBlock = 0.12f;
    [Tooltip("Uzama dahil maksimum parry penceresi.")]
    public float maxParryWindow = 0.60f;

    [Header("Directional Parry")]
    [Tooltip("Parry yari acisi (derece). 90 = +/-90 = 180 derece koni.")]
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
    [Tooltip("Cone: tum koni icindeki projectile'lar. EdgeLine: sadece en on cizgiye yakin projectile'lar.")]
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
    public bool IsPerfectWindowActive => enablePerfectParry && IsParryActive && parryElapsed <= currentPerfectWindow;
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
    /// <summary>Perk carpanlari x kahraman formunun parry penceresi carpani (form + T3 bonuslari).</summary>
    public float externalWindowMultiplier => dashWindowMultiplier * parryWindowMultiplier
        * Mathf.Max(0.05f, HeroFormTuning.Active.parryWindowMultiplier);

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
        PlayerActionDriver.EnsureFor(gameObject).Request(ActionKind.Parry);
    }

    /// <summary>
    /// Kabul edilmis Parry karari: hazirlik ActionRules.parryStartup (baglam carpani cozucuden), etkin evre bugunku pencere
    /// formulu, bekleme ActionRules.parryCooldown x perk carpanlari (baglam carpani cozucuden; birlesik x1.6).
    /// Pencere etkin evreye girince acilir.
    /// </summary>
    public bool BeginParryAction(ActionDecision decision, Vector2 aimDirection)
    {
        if (IsParryActive)
            return false;
        if (aimDirection.sqrMagnitude < 0.001f)
            aimDirection = pendingAim.sqrMagnitude > 0.001f ? pendingAim : Vector2.right;
        pendingAim = Vector2.zero;
        parryDirection = aimDirection.normalized;
        combinedWithDash = decision.combinedWith == ActionKind.Dash;

        float tempoSpeed = TempoManager.Instance != null ? TempoManager.Instance.GetSpeedMultiplier() : 1f;
        float window = Mathf.Max(0.01f, (parryWindow * externalWindowMultiplier * normalWindowMultiplier * PerkWindowMultiplier
            * Mathf.Max(0.05f, NextWindowMultiplier)) / Mathf.Max(0.01f, tempoSpeed));
        ActionRules rules = CombatCore.Actions.Rules;
        // Etkin evre pencereden biraz uzun baslar; pencere zamanlayicisi kapaninca (CloseParryWindow) kesilir, bloklar uzatir.
        // Perk: P03 savunma toparlanmasi (minRecovery01 alt siniri ActionSpec.Scaled'da), C03 farkli eyleme gecis.
        ActionSpec spec = ActionSpec.Make(ActionKind.Parry, rules.parryStartup, window + 0.05f, rules.parryRecovery)
            .Scaled(1f, PerkStats.Get(PerkStat.DefenseRecoveryMult), rules);
        spec.crossKindWindowShift01 = PerkStats.Get(PerkStat.CrossKindWindowShiftAdd);
        spec.recoveryWindowShift01 = PerkStats.Get(PerkStat.RecoveryWindowShiftAdd);
        float baseCooldown = rules.parryCooldown * externalCooldownMultiplier * PerkStats.Get(PerkStat.ParryCooldownMult);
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

        float tempoSpeed = TempoManager.Instance != null ? TempoManager.Instance.GetSpeedMultiplier() : 1f;
        float perkWindow = PerkWindowMultiplier;
        float scaledWindow = (parryWindow * externalWindowMultiplier * normalWindowMultiplier * perkWindow * onceMultiplier) / Mathf.Max(0.01f, tempoSpeed);

        timer = Mathf.Max(0.01f, scaledWindow);
        initialWindowDuration = timer;
        openedWindowDuration = timer;
        currentWindowExtension = windowExtensionPerBlock / Mathf.Max(0.01f, tempoSpeed);
        currentMaxParryWindow = (maxParryWindow * externalWindowMultiplier * normalWindowMultiplier * perkWindow * onceMultiplier) / Mathf.Max(0.01f, tempoSpeed);
        currentPerfectWindow = enablePerfectParry ? perfectWindowDuration / Mathf.Max(0.01f, tempoSpeed) : 0f;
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

        if (!CanDeflectProjectileAt(projectileWorldPos))
            return false;

        if (threatId == 0 && sourceObject != null && sourceObject.TryGetComponent<IThreatCarrier>(out var carrier))
            threatId = carrier.ThreatId;
        return RegisterBlock(true, sourceObject, threatId);
    }

    /// <param name="threatId">Saldirinin tehdit kimligi; 0 ise saldiranin guncel tehdidi (yoksa yeni) kullanilir.</param>
    public bool TryBlockMelee(Vector2 attackerWorldPos, GameObject sourceObject = null, int threatId = 0)
    {
        if (!ParryIdentityUtility.AllowsParry(sourceObject, ParryInteractionType.Melee))
            return false;

        if (!IsParryActive)
            return false;

        Vector2 toAttacker = attackerWorldPos - (Vector2)transform.position;
        Vector2 incomingDir = toAttacker.sqrMagnitude > 0.001f ? toAttacker.normalized : GetCurrentParryDirection();
        if (!IsDirectionParryable(incomingDir))
            return false;

        if (threatId == 0 && sourceObject != null)
            threatId = ThreatBridge.ResolveMeleeId(sourceObject.GetComponentInParent<EnemyBase>(), 0, false);
        return RegisterBlock(false, sourceObject, threatId);
    }

    public bool TryParry(GameObject sourceObject = null)
    {
        if (!IsParryActive)
            return false;

        if (sourceObject != null)
            return TryBlockMelee(sourceObject.transform.position, sourceObject);

        return RegisterBlock(false, sourceObject, 0);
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
        if (!CanDeflectProjectiles || !IsParryActive)
            return false;

        float maxRange = GetDeflectRange();
        Vector2 toProjectile = projectileWorldPos - (Vector2)transform.position;
        float distance = toProjectile.magnitude;
        if (distance > maxRange)
            return false;

        if (omniProjectileDeflectWhileActive)
            return true;

        if (projectileParryMode == ProjectileParryMode.EdgeLine)
        {
            float thickness = Mathf.Max(0.01f, deflectEdgeThickness);
            float minRange = Mathf.Max(0f, maxRange - thickness);
            if (distance < minRange)
                return false;
        }

        Vector2 incomingDir = toProjectile.sqrMagnitude > 0.001f ? toProjectile.normalized : GetCurrentParryDirection();
        return IsDirectionParryable(incomingDir);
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
        // Pencere kapandi: Parry eylemi toparlanmaya gecer; bekleme eylem bitince baslar (CombatCore.Actions).
        CombatCore.Actions.CutActive(ActionKind.Parry, CombatCore.Now);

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
        }
    }

    /// <summary>
    /// Tek savunma sonucu: tehdit defteri karar verir. Ilk cozum odul (olgu, olay, pencere uzamasi, ses) uretir; ayni
    /// tehdidin sonraki temaslari yalniz hasari engeller. Bir pencere farkli tehditleri ayri ayri bloklayabilir; vurus
    /// duraklamasi pencere basina bir kez. Donen deger: hasar engellendi mi.
    /// </summary>
    private bool RegisterBlock(bool isRanged, GameObject sourceObject, int threatId)
    {
        // Perk kancasi: ogrenilmis saldiriya karsi kusursuz pencere tehdit basina sinirli genisler (pencere yine acik olmali).
        bool isPerfect = enablePerfectParry && parryElapsed <= currentPerfectWindow + PerkHooks.PerfectParryWindowBonus(threatId);
        ThreatResolution res = CombatCore.Threats.Defend(threatId,
            isPerfect ? ThreatOutcome.PerfectParried : ThreatOutcome.Parried, CombatCore.Now);
        if (!res.defended)
            return false;  // tehdit parry'lenemez (agir) ya da zaten hasar verdi
        if (!res.first)
            return true;   // ayni tehdit: hasar yok, ikinci odul yok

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

        OnParrySuccess?.Invoke(isRanged);
        OnParryResolved?.Invoke(new ParryEventData
        {
            isRanged = isRanged,
            isPerfect = isPerfect,
            source = sourceObject,
            parryDirection = resolvedDirection,
            blockedCount = blockCount,
            threatId = threatId
        });
        PerkHooks.ParryResolved(new ParryEventData
        {
            isRanged = isRanged,
            isPerfect = isPerfect,
            source = sourceObject,
            parryDirection = resolvedDirection,
            blockedCount = blockCount,
            threatId = threatId
        });
        // Dusmanin tepkisi tehdit basina bir kez (ilk cozum, yakin dovus): IParryReactive kendi tepkisini verir, digerleri
        // varsayilan sersemleme / kusursuz Parry'de gard kirma. Karar motoru dusmani durum makinesiyle kesilir.
        if (ParryReactionRules.ShouldDispatch(res.first, isRanged, enemy != null))
            ParryReaction.Apply(enemy.gameObject, ParryReaction.MeleeContext(enemy, isPerfect, gameObject));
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

            if (!CanDeflectProjectileAt(hit.transform.position))
                continue;

            int threatId = hit.TryGetComponent<IThreatCarrier>(out var carrier) ? carrier.ThreatId : 0;
            if (!RegisterBlock(true, hit.gameObject, threatId))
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

    private bool IsDirectionParryable(Vector2 incomingDirection)
    {
        float frontHalfAngle = useDualArc ? dualArcFrontHalfAngle : parryArcHalfAngle;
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
