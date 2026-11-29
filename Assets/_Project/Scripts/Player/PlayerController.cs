using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    public enum PlayerState
    {
        Idle,
        Moving,
        Dodging,
        Parrying,
        DashStriking
    }

    private ParrySystem parrySystem;
    private PlayerCombat playerCombat;
    
    [Header("Movement")]
    public float moveSpeed = 6f;
    public float movementInputDeadzone = 0.01f;
    public bool legacyRootFlipByMovement = false;
    [HideInInspector] public float speedMultiplier = 1.0f; // Tuzak vb. dış etkenler için

    [Header("Dodge")]
    public float dodgeSpeed = 16f;
    public float dodgeDuration = 0.22f;
    public float dodgeCooldown = 0.45f;


    private Vector2 lastNonZeroMove = Vector2.right;
    // Dash beklemesi CombatCore.Actions.Cooldowns'tadir (anahtar: CooldownLedger.KeyOf(ActionKind.Dash)).
    private static string DashKey => CooldownLedger.KeyOf(ActionKind.Dash);
    private float dodgeTimer = 0f;
    private Vector2 dodgeDir;
    private bool invulnerableFlag;
    private float formInvulnerableUntil = -1f;
    /// <summary>Perk/sistem bayragi VEYA formun dash dokunulmazligi (HeroFormController) acikken true.</summary>
    public bool IsInvulnerable
    {
        get => invulnerableFlag || Time.time < formInvulnerableUntil;
        set => invulnerableFlag = value;
    }

    /// <summary>Formun verdigi dokunulmazlik; perk bayragindan bagimsiz sayar, onu kapatmaz.</summary>
    public void GrantFormInvulnerability(float duration)
    {
        formInvulnerableUntil = Mathf.Max(formInvulnerableUntil, Time.time + Mathf.Max(0f, duration));
    }
    private float lastDodgeStartTime = -999f;
    private float currentDodgeSpeed;
    private float baseDodgeCooldown;
    /// <summary>Perk, form ve baglam carpanlarindan onceki Dash beklemesi.</summary>
    public float BaseDodgeCooldown => baseDodgeCooldown;
    private float dashCommitmentDodgeCooldownMultiplier = 1f;
    private float parryCommitmentDodgeCooldownMultiplier = 1f;
    private float externalStaggerTimer;
    private Vector2 externalStaggerVelocity;
    // Dis hareket kilidi (dusman etkisi, panel): Dash'i de engeller.
    private float movementLockTimer;
    // Eylemin kendi hareket kilidi (saldiri/Parry sirasinda yurumeme): Dash'e yasal gecisi engellemez.
    private float actionLockTimer;
    private const float ExternalStaggerDecayPerSecond = 18f;

    // --- PERK SİSTEMİ EVENT'LERİ ---
    /// <summary>Dodge başladığında yön bilgisiyle tetiklenir. DashPerkController dinler.</summary>
    public event Action<Vector2> OnDodgeStarted;
    /// <summary>Dodge bittiğinde tetiklenir.</summary>
    public event Action OnDodgeEnded;
    /// <summary>Dodge başlangıç pozisyonu (Geri Sıçrama perki için).</summary>
    public Vector2 DodgeStartPos { get; private set; }

    // --- EXTERNAL DASH (DashStrike kombosu için PlayerCombat tarafından çağrılır) ---
    private Vector2 externalDashDir;
    private float   externalDashSpeed;
    private float   externalDashTimer;

    // --- SALDIRI ADIMI (erisimin hemen disindaki hedefe kisa adim; dokunulmazlik vermez) ---
    private Vector2 attackStepDir;
    private float   attackStepSpeed;
    private float   attackStepTimer;
    
    // Timed Dodge kontrolu icin kac saniye once dodge atildigini dondurur
    public float GetTimeSinceDodgeStart()
    {
        return Time.time - lastDodgeStartTime;
    }

    private static readonly RaycastHit2D[] dashBlockCastBuffer = new RaycastHit2D[16];
    private const float DashBlockSkin = 0.04f;

    private Rigidbody2D rb;
    private Collider2D dashProbeCollider;
    private Collider2D[] parryShockwaveHitBuffer = new Collider2D[32];
    private Vector2 moveInput;

    public PlayerState currentState { get; private set; } = PlayerState.Idle;
    public bool IsExternallyStaggered => externalStaggerTimer > 0f;
    public bool IsMovementLocked => movementLockTimer > 0f || actionLockTimer > 0f;
    /// <summary>Dis kaynakli hareket kilidi (Dash'i de engeller); eylemin kendi kilidi dahil degil.</summary>
    public bool IsExternallyMovementLocked => movementLockTimer > 0f;
    /// <summary>Son Dash'in basladigi an (Time.time).</summary>
    public float LastDodgeStartTime => lastDodgeStartTime;
    /// <summary>Dokunulmazlik gercek bir Dash'ten mi geliyor (Dash suruyor ya da az once bitti): son an kacinmasi icin.</summary>
    public bool IsDashDodgeRecent => currentState == PlayerState.Dodging || Time.time - lastDodgeStartTime <= dodgeDuration + 0.2f;
    public Vector2 CurrentMoveInput => moveInput;
    public Vector2 LastMovementFacing => lastNonZeroMove;
    public bool HasMoveInput => moveInput.sqrMagnitude > movementInputDeadzone * movementInputDeadzone;

    [Header("Tempo Debug (Sadece Test Icin)")]
    [Tooltip("Tempoyu istediginiz degere getirmek icin degeri ayarlayip alttaki butonu isaretleyin.")]
    [Range(0f, 100f)]
    public float setTempoValue = 100f;
    public bool applyTempoButton = false;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        Collider2D[] colliders = GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null && !colliders[i].isTrigger)
            {
                dashProbeCollider = colliders[i];
                break;
            }
        }
        parrySystem = GetComponent<ParrySystem>();
        playerCombat = GetComponent<PlayerCombat>();
        CombatTelemetryHub.EnsureFor(gameObject);
        CombatFeedbackDirector.EnsureFor(gameObject);
        baseDodgeCooldown = dodgeCooldown;

        // Otomatik Ayarlar
        if (rb != null)
        {
            rb.gravityScale = 0f; // Yercekimi yok
            rb.constraints = RigidbodyConstraints2D.FreezeRotation; // Donmeyi engelle
        }

        if (parrySystem != null)
        {
            parrySystem.OnParryResolved += HandleParryResolved;
            parrySystem.OnParryFail += HandleParryFail;
        }
    }

    private void OnDestroy()
    {

        if (parrySystem != null)
        {
            parrySystem.OnParryResolved -= HandleParryResolved;
            parrySystem.OnParryFail -= HandleParryFail;
        }
    }

    private void Update()
    {
        if (movementLockTimer > 0f)
            movementLockTimer = Mathf.Max(0f, movementLockTimer - Time.deltaTime);
        if (actionLockTimer > 0f)
            actionLockTimer = Mathf.Max(0f, actionLockTimer - Time.deltaTime);

        // Debug amaciyla inspector'dan tempoyu degistirmek icin
        if (applyTempoButton && TempoManager.Instance != null)
        {
            float diff = setTempoValue - TempoManager.Instance.tempo;
            
            // Kazancliysa decay i yeniler, eksi degere dusuruyorsa eventleri tetikler
            TempoManager.Instance.AddTempo(diff, TempoChangeCause.Debug); // gelistirici ayari: kademe olgusu/XP yok
            
            applyTempoButton = false; // "Buton" tiklamasi sonrasi tiki kaldir
        }
    }

    // Hub gibi alanlarda dukkan acikken hareketi kilitlemek icin
    [HideInInspector] public bool canMove = true;

    private void FixedUpdate()
    {
        // Hareket kilitliyse dur
        if (!CanProcessMovement())
        {
            rb.linearVelocity = Vector2.zero;
            movementWasBlocked = true;
            return;
        }

        // Kilit yeni kalktiysa basili tusu yeniden oku: kilitliyken gelen hareket olaylari moveInput'u sifirladi,
        // tus birakilip yeniden basilmadan yeni olay gelmez (panel kapaninca "yurumuyor" hatasi).
        if (movementWasBlocked)
        {
            movementWasBlocked = false;
            RefreshMoveInputFromDevice();
        }

        if (IsExternallyStaggered)
        {
            UpdateExternalStagger();
            return;
        }

        // Saldiri adimi hareket kilidinin icinde calisir (saldiri zaten kilit koyar).
        if (attackStepTimer > 0f && currentState != PlayerState.Dodging && currentState != PlayerState.DashStriking)
        {
            attackStepTimer -= Time.fixedDeltaTime;
            PerformDashStep(attackStepDir * attackStepSpeed, Time.fixedDeltaTime, false);
            return;
        }

        // Dash ve atilma vurusu eylemin kendi hareket kilidinden once islenir: birlesik Dash+Parry / Dash+saldiri Dash'i
        // durdurmaz. (Eskiden Parry'nin kilidi Dash'i EndDodge cagirmadan Idle'a cevirip beklemeyi ve OnDodgeEnded'i atliyordu.)
        if (currentState == PlayerState.Dodging)
        {
            if (IsExternallyMovementLocked)
            {
                EndDodge(true);
                rb.linearVelocity = Vector2.zero;
                return;
            }
            UpdateDodge();
            return;
        }

        if (currentState == PlayerState.DashStriking)
        {
            UpdateExternalDash();
            return;
        }

        if (IsMovementLocked)
        {
            rb.linearVelocity = Vector2.zero;
            if (currentState == PlayerState.Moving)
                currentState = PlayerState.Idle;
            return;
        }

        HandleMovement();
    }


    private void HandleMovement()
    {
        if (currentState == PlayerState.Dodging ||
            currentState == PlayerState.Parrying)
            return;

        if (HasMoveInput)
            lastNonZeroMove = moveInput.normalized;
        float tempoSpeedBonus = TempoManager.Instance != null ? TempoManager.Instance.GetSpeedMultiplier() : 1.0f;
        float externalSpeed = Time.time < slowSuppressedUntil ? Mathf.Max(1f, speedMultiplier) : speedMultiplier;
        rb.linearVelocity = moveInput * (moveSpeed * tempoSpeedBonus * externalSpeed * PerkStats.Get(PerkStat.MoveSpeedMult));

        if (HasMoveInput)
        {
            currentState = PlayerState.Moving;

            if (legacyRootFlipByMovement)
            {
                if (moveInput.x > 0)
                    transform.localScale = new Vector3(1, 1, 1);
                else if (moveInput.x < 0)
                    transform.localScale = new Vector3(-1, 1, 1);
            }
        }
        else
        {
            currentState = PlayerState.Idle;
        }

    }

    // INPUT CALLBACKS (Send Messages Uyumlu)

    private bool movementWasBlocked;
    private InputAction cachedMoveAction;

    private void RefreshMoveInputFromDevice()
    {
        if (cachedMoveAction == null)
        {
            var pi = GetComponent<PlayerInput>();
            cachedMoveAction = pi != null && pi.actions != null ? pi.actions.FindAction("Move") : null;
        }
        if (cachedMoveAction != null)
            moveInput = cachedMoveAction.ReadValue<Vector2>();
    }

    public void OnMove(InputValue value)
    {
        moveInput = CanProcessMovement() ? value.Get<Vector2>() : Vector2.zero;
    }

    // Girdi isleyicileri yalniz eylem istegi yapar; yasallik, tampon, baglam ve bekleme CombatCore.Actions'tadir.
    public void OnAttack(InputValue value)
    {
        if (!value.isPressed) return;
        if (!CanProcessCombatInput()) return;
        if (playerCombat == null) return;
        PlayerActionDriver.EnsureFor(gameObject).Request(ActionKind.Attack);
    }

    public void OnDodge(InputValue value)
    {
        if (!value.isPressed) return;
        if (!CanProcessCombatInput()) return;
        PlayerActionDriver.EnsureFor(gameObject).Request(ActionKind.Dash);
    }

    public void OnParry(InputValue value)
    {
        if (!value.isPressed) return;
        if (!CanProcessCombatInput()) return;
        if (parrySystem == null) return;
        // Form: Iblis'te parry tusu Kanli Kabul'dur.
        ActionKind kind = HeroFormTuning.Active.parryReplacedByBloodAccept && GetComponent<HeroFormController>() != null
            ? ActionKind.BloodAccept
            : ActionKind.Parry;
        PlayerActionDriver.EnsureFor(gameObject).Request(kind);
    }

    /// <summary>Fare yonu (Parry yonu): derinlik kamerasinda ekran noktasi zemin duzlemine indirilir (IsoView).</summary>
    public Vector2 ReadAimDirection()
    {
        if (Mouse.current == null) return lastNonZeroMove.sqrMagnitude > 0.001f ? lastNonZeroMove : Vector2.right;
        Vector2 mouseWorld = IsoView.ScreenToGameplay(Mouse.current.position.ReadValue());
        Vector2 aimDir = mouseWorld - (Vector2)transform.position;
        return aimDir.sqrMagnitude < 0.001f ? Vector2.right : aimDir.normalized;
    }

    /// <summary>
    /// Kabul edilmis Dash karari: Hareket seridinde etkin evre = Dash suresi, toparlanma kisa. Bekleme suresi eylem
    /// bitince eylem cozucusunde baglam carpaniyla (birlesik x1.6) baslar.
    /// </summary>
    public bool BeginDashAction(ActionDecision decision)
    {
        if (rb == null) return false;
        dodgeDir = HasMoveInput ? moveInput.normalized : lastNonZeroMove;
        // Eylemin kendi kilidi (saldiri toparlanmasi) Dash'i tutmaz.
        actionLockTimer = 0f;
        attackStepTimer = 0f;
        // Perk kancasi: baglamsal yer degistirme (takas). Dash hareketi, dokunulmazligi ve Dash olaylari baslamaz; eylem
        // kisa bir Dash gibi zaman cizgisine yazilir, bekleme normal Dash beklemesidir.
        Vector2 relocateTo;
        bool relocated = PerkHooks.TryRelocateDash(rb.position, HasMoveInput ? moveInput : Vector2.zero, out relocateTo);
        if (relocated)
        {
            rb.position = relocateTo;
            transform.position = new Vector3(relocateTo.x, relocateTo.y, transform.position.z);
            rb.linearVelocity = Vector2.zero;
            dodgeTimer = 0.05f;
        }
        else
            StartDodge(dodgeDir);

        TempoManager.TempoTier formTier = TempoManager.Instance != null ? TempoManager.Instance.CurrentTier : TempoManager.TempoTier.T0;
        // Perk: D01 bekleme carpani baglam carpanindan ONCE uygulanir; birlesik eylem bedeli (x1.6) yine eklenir.
        float baseCooldown = baseDodgeCooldown * dashCommitmentDodgeCooldownMultiplier * parryCommitmentDodgeCooldownMultiplier
            * HeroFormTuning.Active.GetDodgeCooldownMultiplier(formTier) * PerkStats.Get(PerkStat.DashCooldownMult);
        ActionRules rules = CombatCore.Actions.Rules;
        ActionSpec spec = ActionSpec.Make(ActionKind.Dash, 0f, Mathf.Max(0.02f, dodgeTimer), rules.dashRecovery);
        spec.crossKindWindowShift01 = PerkStats.Get(PerkStat.CrossKindWindowShiftAdd);
        spec.recoveryWindowShift01 = PerkStats.Get(PerkStat.RecoveryWindowShiftAdd);
        CombatCore.Actions.Begin(spec, decision, baseCooldown, CombatCore.Now);
        return true;
    }

    /// <summary>Eylem cozucusunun evre olaylari: Dash bittiyse ya da kesildiyse hareket de biter (OnDodgeEnded bir kez).</summary>
    public void OnActionEvent(ActionEvent e)
    {
        if (e.kind != ActionKind.Dash || !e.finished) return;
        if (currentState == PlayerState.Dodging)
            EndDodge(false);
    }

    private bool CanProcessMovement()
    {
        if (!canMove)
            return false;

        if (ModalUIManager.HasOpenModal)
            return false;

        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.CurrentState == GameManager.GameState.Paused ||
                GameManager.Instance.CurrentState == GameManager.GameState.GameOver)
                return false;
        }

        return true;
    }

    private bool CanProcessCombatInput()
    {
        if (ModalUIManager.HasOpenModal)
            return false;

        if (GameManager.Instance == null)
            return true;

        return GameManager.Instance.CurrentState == GameManager.GameState.Gameplay;
    }

    // --- DODGE LOGIC ---
    private void StartDodge(Vector2 dir)
    {
        HeroFormProfile formProfile = HeroFormTuning.Active;
        currentState = PlayerState.Dodging;
        dodgeTimer = dodgeDuration * Mathf.Max(0.05f, formProfile.dodgeDurationMultiplier);
        dodgeDir = dir;

        // Temel Dash dokunulmazligi asagida (GrantFormInvulnerability) verilir; perk yatirimi gerektirmez.
        lastDodgeStartTime = Time.time;
        DodgeStartPos = rb.position;

        // Perk: D02 mesafe hizla artar; sure, zaman cizgisi ve dokunulmazlik degismez.
        currentDodgeSpeed = dodgeSpeed * Mathf.Max(0.05f, formProfile.dodgeSpeedMultiplier) * PerkStats.Get(PerkStat.DashDistanceMult);

        rb.linearVelocity = Vector2.zero;
        AudioManager.Play(AudioEventId.PlayerDash, gameObject);

        // Temel Dash dokunulmazligi: form/perk pencereleri de Dash basinda baslar ve en buyugu gecerlidir (toplanmaz).
        GrantFormInvulnerability(CombatCore.Actions.Rules.dashInvulnerabilitySeconds);
        // Son an kacinmasi adaylari: darbesi yakinda inecek gercek tehditler.
        ThreatBridge.NotifyDashStarted(this);

        OnDodgeStarted?.Invoke(dir);
        PerkHooks.DashStarted(dir);
    }

    private void UpdateDodge()
    {
        dodgeTimer -= Time.fixedDeltaTime;

        // Perk: H02 Sarsilmaz Adim, Dash sirasinda yon hareket girdisine sinirli hizla doner.
        float steer = PerkStats.Get(PerkStat.DashSteerDegreesAdd);
        if (steer > 0f && HasMoveInput)
        {
            Vector2 target = moveInput.normalized;
            float x = dodgeDir.x, y = dodgeDir.y;
            PerkMath.SteerTowards(ref x, ref y, target.x, target.y, steer * Time.fixedDeltaTime);
            dodgeDir = new Vector2(x, y);
        }

        Vector2 desiredVelocity = dodgeDir * currentDodgeSpeed;
        PerformDashStep(desiredVelocity, Time.fixedDeltaTime, true);


        if (dodgeTimer <= 0f)
        {
            EndDodge(true);
        }
    }

    /// <param name="closeLane">Hareket kendiliginden bitti (sure, duvar): Dash eyleminin etkin evresi de kapanir,
    /// toparlanma ve bekleme eylem cozucusunde baslar. Eylem cozucusu kestiyse false.</param>
    private void EndDodge(bool closeLane)
    {
        if (currentState != PlayerState.Dodging)
            return;
        IsInvulnerable = false;
        if (closeLane)
            CombatCore.Actions.CutActive(ActionKind.Dash, CombatCore.Now);

        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        currentState = HasMoveInput ? PlayerState.Moving : PlayerState.Idle;

        OnDodgeEnded?.Invoke();
        PerkHooks.DashEnded();
    }

    // --- EXTERNAL DASH (DashStrike kombosu) ---
    /// <summary>
    /// PlayerCombat tarafından DashStrike adımında çağrılır.
    /// Dodge cooldown'u olmaksızın kısa süreliğine i-frame + hareketi uygular.
    /// </summary>
    public void StartExternalDash(Vector2 dir, float speed, float duration)
    {
        if (currentState == PlayerState.Dodging) return; // Aktif dodge'u ezme
        currentState      = PlayerState.DashStriking;
        externalDashDir   = dir;
        externalDashSpeed = speed;
        externalDashTimer = duration;
        IsInvulnerable    = true;
        rb.linearVelocity = Vector2.zero;
    }

    private void UpdateExternalDash()
    {
        externalDashTimer -= Time.fixedDeltaTime;
        Vector2 desiredVelocity = externalDashDir * externalDashSpeed;
        PerformDashStep(desiredVelocity, Time.fixedDeltaTime, false);


        if (externalDashTimer <= 0f)
        {
            IsInvulnerable    = false;
            rb.linearVelocity = Vector2.zero;
            currentState = HasMoveInput ? PlayerState.Moving : PlayerState.Idle;
        }
    }

    private void UpdateExternalStagger()
    {
        externalStaggerTimer -= Time.fixedDeltaTime;
        rb.linearVelocity = externalStaggerVelocity;
        externalStaggerVelocity = Vector2.MoveTowards(
            externalStaggerVelocity,
            Vector2.zero,
            ExternalStaggerDecayPerSecond * Time.fixedDeltaTime);

        if (externalStaggerTimer > 0f)
            return;

        externalStaggerTimer = 0f;
        externalStaggerVelocity = Vector2.zero;
        rb.linearVelocity = Vector2.zero;
        currentState = HasMoveInput ? PlayerState.Moving : PlayerState.Idle;
    }

    public void ApplyExternalStagger(float duration, Vector2 knockbackVelocity)
    {
        ApplyExternalStagger(duration, knockbackVelocity, true);
    }

    /// <param name="interruptActions">Sendeleme eylemleri keser (hazirliktaki saldiri darbe uretmez). Kazanilan carpismanin
    /// kucuk geri tepmesi gibi durumlarda false: suren saldiri ve Dash devam eder.</param>
    public void ApplyExternalStagger(float duration, Vector2 knockbackVelocity, bool interruptActions)
    {
        if (duration <= 0f && knockbackVelocity.sqrMagnitude <= 0.0001f)
            return;

        // Perk: sendeleme direnci (P02 savunma sonrasi, O03 yuksek Tempo, H03 hizli toparlanma); alt sinirlar PerkStatTable'da.
        duration *= PerkStats.Get(PerkStat.StaggerDurationMult);
        knockbackVelocity *= PerkStats.Get(PerkStat.StaggerKnockbackMult);
        // Perk kancasi: davranislar kontrol etkisini onleyebilir ya da kisaltabilir (can hasari ayri yoldan gelir).
        PerkControlInfo control = PerkHooks.ModifyControl(PerkControlKind.Stagger, duration, knockbackVelocity, interruptActions);
        if (control.prevented)
            return;
        duration = control.duration;
        knockbackVelocity = control.knockback;

        // Dash, sendeleme altinda dogru kapanir (OnDodgeEnded bir kez, bekleme yazilir); eskiden durum dogrudan Idle oluyordu.
        if (currentState == PlayerState.Dodging)
            EndDodge(!interruptActions);
        if (interruptActions)
            PlayerActionDriver.InterruptAll(gameObject);

        externalStaggerTimer = Mathf.Max(externalStaggerTimer, duration);
        externalStaggerVelocity = knockbackVelocity;
        IsInvulnerable = false;
        currentState = PlayerState.Idle;
        rb.linearVelocity = knockbackVelocity;
    }

    public void ApplyMovementLock(float duration, bool cancelDash = true)
    {
        if (duration <= 0f)
            return;

        // Dis hareket kilidi bir olumsuz etkidir: H01 Ozgur Irade suresini kisaltir.
        duration *= PerkStats.Get(PerkStat.DebuffDurationMult);
        PerkControlInfo control = PerkHooks.ModifyControl(PerkControlKind.MovementLock, duration, Vector2.zero, cancelDash);
        if (control.prevented)
            return;
        duration = control.duration;
        movementLockTimer = Mathf.Max(movementLockTimer, duration);
        if (!cancelDash)
            return;

        if (currentState == PlayerState.Dodging)
        {
            EndDodge(false);
            CombatCore.Actions.StopKind(ActionKind.Dash, CombatCore.Now, true);
            PlayerActionDriver.EnsureFor(gameObject).Flush();
        }
        IsInvulnerable = false;
        externalDashTimer = 0f;
        dodgeTimer = 0f;
        rb.linearVelocity = Vector2.zero;
        currentState = PlayerState.Idle;
    }

    // Temizleme: dis yavaslatma (tuzak, bag) bu ana kadar bastirilir.
    private float slowSuppressedUntil = -1f;

    /// <summary>
    /// "Temizlenebilir" olumsuz etkilerin TEK tanimi: dis hareket kilidi ve dis hiz yavaslatmasi (tuzak, Avci bagi).
    /// Sendeleme, hasar ve form etkileri temizlenemez. Kilit hemen kalkar; yavaslatma slowSuppressSeconds boyunca
    /// bastirilir (kaynagi kendi suresini bitirince kendiliginden kalkar). Donen deger: temizlenen etki sayisi (0-2).
    /// </summary>
    public int CleanseExternalEffects(float slowSuppressSeconds)
    {
        int n = 0;
        if (movementLockTimer > 0f)
        {
            movementLockTimer = 0f;
            n++;
        }
        if (speedMultiplier < 0.999f && Time.time >= slowSuppressedUntil)
        {
            slowSuppressedUntil = Time.time + Mathf.Clamp(slowSuppressSeconds, 0f, 6f);
            n++;
        }
        return n;
    }

    /// <summary>Temizlenebilir olumsuz etki var mi (dis hareket kilidi ya da bastirilmamis dis yavaslatma).</summary>
    public bool HasCleansableEffect => movementLockTimer > 0f || (speedMultiplier < 0.999f && Time.time >= slowSuppressedUntil);

    /// <summary>Eylemin kendi hareket kilidi (saldiri/Parry sirasinda yurumeme). Dash'i engellemez, Dash baslayinca kalkar.</summary>
    public void ApplyActionMovementLock(float duration)
    {
        if (duration <= 0f)
            return;
        actionLockTimer = Mathf.Max(actionLockTimer, duration);
    }

    /// <summary>
    /// Saldiri sirasinda hedefe dogru kisa adim. Kacis degildir: dokunulmazlik vermez, kacis olaylarini tetiklemez.
    /// Duvarda durur (PerformDashStep).
    /// </summary>
    public void StartAttackStep(Vector2 direction, float distance, float seconds)
    {
        if (distance <= 0.01f || seconds <= 0f || direction.sqrMagnitude < 0.0001f) return;
        if (currentState == PlayerState.Dodging || currentState == PlayerState.DashStriking) return;
        if (IsExternallyStaggered) return;
        attackStepDir = direction.normalized;
        attackStepSpeed = distance / seconds;
        attackStepTimer = seconds;
    }

    public void StopMovementVelocity()
    {
        if (rb != null)
            rb.linearVelocity = Vector2.zero;
    }

    public void EnterDeathState()
    {
        canMove = false;
        moveInput = Vector2.zero;
        IsInvulnerable = true;
        externalDashTimer = 0f;
        dodgeTimer = 0f;
        externalStaggerTimer = 0f;
        actionLockTimer = 0f;
        externalStaggerVelocity = Vector2.zero;
        movementLockTimer = float.MaxValue;
        currentState = PlayerState.Idle;


        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
        }

        Collider2D[] colliders = GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
                colliders[i].enabled = false;
        }
    }

    private void PerformDashStep(Vector2 desiredVelocity, float deltaTime, bool endNormalDodgeOnBlock)
    {
        if (rb == null)
            return;

        rb.linearVelocity = Vector2.zero;

        if (desiredVelocity.sqrMagnitude <= 0.001f || deltaTime <= 0f)
            return;

        Vector2 direction = desiredVelocity.normalized;
        float distance = desiredVelocity.magnitude * deltaTime;
        float allowedDistance = distance;

        if (dashProbeCollider != null && distance > 0.001f)
        {
            ContactFilter2D filter = new ContactFilter2D
            {
                useTriggers = false,
                useLayerMask = false
            };

            int hitCount = dashProbeCollider.Cast(direction, filter, dashBlockCastBuffer, distance + DashBlockSkin);
            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hitCollider = dashBlockCastBuffer[i].collider;
                if (hitCollider == null || hitCollider.transform.root == transform.root)
                    continue;

                bool hitEnemy = hitCollider.GetComponentInParent<EnemyBase>() != null;
                // Form: Iblis'in Golge Atilmasi dusmanlarin icinden gecer (normal dash'te).
                if (hitEnemy && endNormalDodgeOnBlock && HeroFormTuning.Active.dashPassesThroughEnemies)
                    continue;
                bool hitSolid = !hitCollider.isTrigger;
                if (!hitEnemy && !hitSolid)
                    continue;

                allowedDistance = Mathf.Max(0f, dashBlockCastBuffer[i].distance - DashBlockSkin);
                if (endNormalDodgeOnBlock)
                {
                    // Perk kancasi: Dash engelle erken kesildi (gecen sure orani ile).
                    float total = dodgeDuration * Mathf.Max(0.05f, HeroFormTuning.Active.dodgeDurationMultiplier);
                    PerkHooks.DashBlocked(hitEnemy, total > 0f ? 1f - Mathf.Max(0f, dodgeTimer) / total : 1f);
                    dodgeTimer = 0f;
                }
                else
                    externalDashTimer = 0f;
                break;
            }
        }

        if (allowedDistance <= 0f)
            return;

        rb.position += direction * allowedDistance;
    }

    // --- PARRY FEEDBACK ---
    private void HandleParryResolved(ParryEventData data)
    {
        // Tempo artik Savunma Butcesinden (Parry olgusu -> TempoManager); vurus duraklamasi ParrySystem'de pencere basina bir kez.

        // --- T2/T3 Şok Dalgası (Shockwave) --- ikincil hasar: olgu yayimlamaz.
        if (data.isPerfect && TempoManager.Instance != null)
        {
            var tier = TempoManager.Instance.CurrentTier;
            if (tier == TempoManager.TempoTier.T2 || tier == TempoManager.TempoTier.T3)
            {
                // Çevredeki düşmanları sersemlet ve küçük hasar ver
                int hitCount = CombatPhysicsQueryUtility.OverlapCircleAllLayers(transform.position, 3f, ref parryShockwaveHitBuffer, 32);
                for (int i = 0; i < hitCount; i++)
                {
                    Collider2D hit = parryShockwaveHitBuffer[i];
                    if (hit == null)
                        continue;

                    if (hit.CompareTag("Enemy"))
                    {
                        var enemy = hit.GetComponent<EnemyBase>();
                        if (enemy != null)
                        {
                            EnemyDamageUtility.ApplyDamage(
                                enemy,
                                5f,
                                EnemyDamageSource.DashAttack,
                                gameObject,
                                EnemyDamageUtility.DirectionFromInstigator(enemy, gameObject),
                                0.6f,
                                isDashAttack: true); // Ufak chip damage
                            enemy.Stun(0.5f);     // Sendeletici şok dalgası
                            
                            if (DamagePopupManager.Instance != null)
                                DamagePopupManager.Instance.CreateHitParticle(hit.transform.position);
                        }
                    }
                }
                
                // Oyuncu üstünde görsel
                if (DamagePopupManager.Instance != null)
                    DamagePopupManager.Instance.CreateHitParticle(transform.position);
            }
        }
    }

    private void HandleParryFail()
    {

        // Perk: P04 Sogukkanlilik bos Parry'nin Tempo kaybini azaltir.
        if (TempoManager.Instance != null)
            TempoManager.Instance.AddTempo(-6f * PerkStats.Get(PerkStat.ParryFailTempoLossMult));
    }


    public void OnSimulateHit(InputValue value)
    {
        if (!value.isPressed) return;


        if (parrySystem != null) parrySystem.TryParry();
    }

    /// <summary>
    /// Dash beklemesini yeniler (Celik yolu: Kesintisiz Ritim). Bekleme defteri alt sinira kadar kisaltir: tam sifirlama
    /// yoktur ve bir beklemeye en cok ActionRules.maxRefundsPerCooldown iade uygulanir.
    /// </summary>
    public void ResetDodgeCooldown()
    {
        CombatCore.Actions.Cooldowns.Refresh(DashKey, CombatCore.Now);
    }

    /// <summary>Kalan Dash beklemesi (sn); arayuz icin.</summary>
    public float DodgeCooldownRemaining => CombatCore.Actions.Cooldowns.Remaining(DashKey, CombatCore.Now);

    public void SetDashCommitmentDodgeCooldownMultiplier(float multiplier)
    {
        dashCommitmentDodgeCooldownMultiplier = Mathf.Max(0.05f, multiplier);
    }

    public void SetParryCommitmentDodgeCooldownMultiplier(float multiplier)
    {
        parryCommitmentDodgeCooldownMultiplier = Mathf.Max(0.05f, multiplier);
    }

    public void SetExternalDodgeCooldownMultiplier(float multiplier)
    {
        SetDashCommitmentDodgeCooldownMultiplier(multiplier);
    }

    /// <summary>Dash beklemesini kisaltir (alt sinir ve iade siniri bekleme defterinde).</summary>
    public void ReduceDodgeCooldown(float amount)
    {
        if (amount <= 0f) return;
        CombatCore.Actions.Cooldowns.Reduce(DashKey, amount, CombatCore.Now);
    }

}
