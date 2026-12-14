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
    // V3 Dash evreleri (tasarim 5): baslangic (dokunulmazlik yok) -> sinirli dokunulmazlik -> cikis. Pencere Hareket seridinin
    // saatinden kurulur (AttackMotionMath.DashInvulnerability); form/perk uzatmalari en buyugu alir, cikis sinirini asmaz.
    private float dashInvulnFrom = float.NegativeInfinity;
    private float dashInvulnUntil = float.NegativeInfinity;
    private float dashMoveEnd = float.NegativeInfinity;
    private int dashSerial;
    private readonly DisplacementTrack dashTrack = new DisplacementTrack();

    // Kit yer degistirmesi (S13/S19 Ikiz Gecis): kisa, duvara kirpilmis yol; dokunulmazlik YALNIZ bu hareket suresince.
    private bool relocating;
    private Vector2 relocFrom, relocTo;
    private float relocStart, relocEnd;

    /// <summary>Perk/sistem bayragi, formun dokunulmazligi, Dash'in dokunulmazlik penceresi ya da kit yer degistirmesi suruyorken true.</summary>
    public bool IsInvulnerable
    {
        get => invulnerableFlag || Time.time < formInvulnerableUntil || IsDashInvulnerable || IsRelocating;
        set => invulnerableFlag = value;
    }

    /// <summary>
    /// Kit yer degistirmesi suruyor (S19: dokunulmazlik yalniz bu surede). Bilesen kapali kalsa da bitis aninda kendiliginden
    /// kapanir (bir fizik adimi pay).
    /// </summary>
    public bool IsRelocating => relocating && Time.time <= relocEnd + Time.fixedDeltaTime;

    /// <summary>
    /// Kit yer degistirmesi (S13 Ikiz Gecis): oyuncuyu duration sn icinde dogrusal olarak hedefe tasir; yol duvara
    /// CAGIRAN tarafinda kirpilir (KitFx.ClampToWalls). Dusman govdeleri yolu kesmez (hedefin arkasina gecis). Hareket
    /// suresince dokunulmazdir; hazirlik, saldiri ve toparlanmaya dokunulmazlik tasinmaz. duration &lt;= 0 aninda tasir.
    /// </summary>
    public void BeginRelocation(Vector2 to, float duration)
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        attackTrack.Stop();
        Vector2 from = rb != null ? rb.position : (Vector2)transform.position;
        if (duration <= 0f)
        {
            relocating = false;
            PlaceAt(to);
            return;
        }
        relocFrom = from;
        relocTo = to;
        relocStart = Time.time;
        relocEnd = Time.time + duration;
        relocating = true;
        if (rb != null) rb.linearVelocity = Vector2.zero;
    }

    private void UpdateRelocation()
    {
        float span = Mathf.Max(0.0001f, relocEnd - relocStart);
        float t = Mathf.Clamp01((Time.time - relocStart) / span);
        PlaceAt(Vector2.Lerp(relocFrom, relocTo, t));
        if (t >= 1f) relocating = false;
    }

    private void PlaceAt(Vector2 p)
    {
        if (rb != null)
        {
            rb.position = p;
            rb.linearVelocity = Vector2.zero;
        }
        transform.position = new Vector3(p.x, p.y, transform.position.z);
    }

    /// <summary>Su an son Dash'in sinirli dokunulmazlik penceresinde mi (Perfect Dash temasi buna bakar).</summary>
    public bool IsDashInvulnerable
    {
        get { float now = CombatCore.Now; return now >= dashInvulnFrom && now < dashInvulnUntil; }
    }

    /// <summary>Son Dash'in dokunulmazlik penceresi (mutlak an, CombatCore.Now); Dash yoksa eksi sonsuz.</summary>
    public float DashInvulnerableFrom => dashInvulnFrom;
    public float DashInvulnerableUntil => dashInvulnUntil;

    /// <summary>Formun verdigi dokunulmazlik; perk bayragindan bagimsiz sayar, onu kapatmaz.</summary>
    public void GrantFormInvulnerability(float duration)
    {
        formInvulnerableUntil = Mathf.Max(formInvulnerableUntil, Time.time + Mathf.Max(0f, duration));
    }

    /// <summary>
    /// Dash'e bagli form/perk dokunulmazligi (Insan formu, D12): Dash suruyorsa Dash'in kendi penceresini uzatir (baslangic
    /// evresi korunur, sureler toplanmaz, hareket sonu / cikis siniri asilmaz). Dash yoksa genel form dokunulmazligi.
    /// </summary>
    public void GrantDashInvulnerability(float duration)
    {
        float now = CombatCore.Now;
        if (currentState == PlayerState.Dodging && now < dashMoveEnd)
        {
            dashInvulnUntil = AttackMotionMath.ExtendDashInvulnerability(dashInvulnFrom, dashInvulnUntil, dashMoveEnd,
                CombatCore.Actions.Rules.dashExitMinSeconds, duration);
            return;
        }
        GrantFormInvulnerability(duration);
    }

    private void ClearDashInvulnerability()
    {
        dashInvulnFrom = float.NegativeInfinity;
        dashInvulnUntil = float.NegativeInfinity;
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
    /// <summary>Dodge başladığında yön bilgisiyle tetiklenir.</summary>
    public event Action<Vector2> OnDodgeStarted;
    /// <summary>Dodge bittiğinde tetiklenir.</summary>
    public event Action OnDodgeEnded;
    /// <summary>Dodge başlangıç pozisyonu (Geri Sıçrama perki için).</summary>
    public Vector2 DodgeStartPos { get; private set; }

    // --- SALDIRI YURUMESI (V3 tasarim 5): saldirinin kendi yer degistirmesi; El seridinin saatine bagli, dokunulmazlik
    // vermez, duvar ve govdede durur. Atilma vurusu (DashStrike) ve eski StartAttackStep/StartExternalDash da bu yoldan gecer.
    private Vector2 attackStepDir;
    private readonly DisplacementTrack attackTrack = new DisplacementTrack();

    /// <summary>V3 hareket durumu (serbest / kontrollu / taahhutlu); son fizik adiminda hesaplanan.</summary>
    public PlayerMoveState CurrentMoveState { get; private set; } = PlayerMoveState.Free;
    
    // Timed Dodge kontrolu icin kac saniye once dodge atildigini dondurur
    public float GetTimeSinceDodgeStart()
    {
        return Time.time - lastDodgeStartTime;
    }

    private static readonly RaycastHit2D[] dashBlockCastBuffer = new RaycastHit2D[16];
    private const float DashBlockSkin = 0.04f;

    private Rigidbody2D rb;
    private Collider2D dashProbeCollider;
    private Vector2 moveInput;
    // V3 sag tik tutma (tasarim 3.1): Parry eylemi basili durumu yoklanir (girdi asset'i degismez). Tutma yalniz bir basisla
    // silahlanir; tus birakilinca Gard / Kanli Durus biter.
    private InputAction cachedParryAction;
    private bool defenseHoldArmed;
    private PlayerActionDriver actionDriver;

    public PlayerState currentState { get; private set; } = PlayerState.Idle;
    public bool IsExternallyStaggered => externalStaggerTimer > 0f;
    public bool IsMovementLocked => movementLockTimer > 0f || actionLockTimer > 0f;
    /// <summary>Dis kaynakli hareket kilidi (Dash'i de engeller); eylemin kendi kilidi dahil degil.</summary>
    public bool IsExternallyMovementLocked => movementLockTimer > 0f;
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

        // V3: otomatik Parry sok dalgasi (T2/T3 Perfect) ve bosa Parry'nin dogrudan Tempo kaybi kaldirildi. Karsilik
        // manueldir (tasarim 4.4); bosa / yanlis yon cezasi ParryWhiffed / ParryWrongDirection olgu abonesindedir (TempoManager).
    }

    private void Update()
    {
        if (movementLockTimer > 0f)
            movementLockTimer = Mathf.Max(0f, movementLockTimer - Time.deltaTime);
        if (actionLockTimer > 0f)
            actionLockTimer = Mathf.Max(0f, actionLockTimer - Time.deltaTime);

        UpdateDefenseHold();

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
        // Kit yer degistirmesi her seyden once ve tek basina: kisa (~0,1 sn), kilit ya da sendeleme onu yarida birakmaz.
        if (relocating)
        {
            UpdateRelocation();
            return;
        }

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
            attackTrack.Stop();
            UpdateExternalStagger();
            return;
        }

        // Dash eylemin kendi hareket kilidinden once islenir: birlesik Dash+Parry Dash'i durdurmaz. (Eskiden Parry'nin kilidi
        // Dash'i EndDodge cagirmadan Idle'a cevirip beklemeyi ve OnDodgeEnded'i atliyordu.)
        if (currentState == PlayerState.Dodging)
        {
            CurrentMoveState = PlayerMoveState.Committed;
            if (IsExternallyMovementLocked)
            {
                EndDodge(true);
                rb.linearVelocity = Vector2.zero;
                return;
            }
            UpdateDodge();
            return;
        }

        if (IsExternallyMovementLocked)
        {
            attackTrack.Stop();
            rb.linearVelocity = Vector2.zero;
            if (currentState == PlayerState.Moving)
                currentState = PlayerState.Idle;
            return;
        }

        // V3 saldiri yurumesi (tasarim 5): saldirinin kendi yer degistirmesi, serbest hareketten ayri ve ondan once.
        UpdateAttackDisplacement();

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
        float externalSpeed = Time.time < slowSuppressedUntil ? 1f : externalSlows.Factor(Time.time);
        float now = CombatCore.Now;
        // V3 zorunlu hareket kilidi (cezalandirma profili, ornegin dusman Perfect Parry'si x0.3): yoksa 1.
        float punishMove = CombatCore.Actions.MoveScaleAt(now);
        // V3 uc hareket durumu (tasarim 5; plan P3): El seridinin alt evresinden. Saldiri hazirligi azalir (saldiri yonunun
        // tersine girdi daha da), taahhut/darbe 0 (yer degistirmeyi saldiri yurumesi yapar), takip dusuk, toparlanma rampa;
        // Gard kontrollu. Saldiri disinda serbest kosu 1: geri kosarak one vurma biter, serbest kosu yavaslamaz.
        Vector2 attackAim = playerCombat != null ? playerCombat.AttackAimDirection : Vector2.zero;
        CurrentMoveState = PlayerMotionRules.MoveState(CombatCore.Actions, now, moveInput.x, moveInput.y,
            attackAim.x, attackAim.y, out float actionScale);
        rb.linearVelocity = moveInput * (moveSpeed * tempoSpeedBonus * externalSpeed * PerkStats.Get(PerkStat.MoveSpeedMult)
            * punishMove * actionScale);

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
        // Basis hemen savunma baslatir (geciktirilmez); tus tutulmaya devam ederse pencere kapaninca Gard'a gecilir.
        defenseHoldArmed = true;
        // Form: Iblis'te parry tusu Kanli Kabul'dur.
        ActionKind kind = HeroFormTuning.Active.parryReplacedByBloodAccept && GetComponent<HeroFormController>() != null
            ? ActionKind.BloodAccept
            : ActionKind.Parry;
        PlayerActionDriver.EnsureFor(gameObject).Request(kind);
    }

    private PlayerActionDriver Driver
    {
        get
        {
            if (actionDriver == null) actionDriver = GetComponent<PlayerActionDriver>();
            return actionDriver;
        }
    }

    private bool IsParryHeld()
    {
        if (cachedParryAction == null)
        {
            var pi = GetComponent<PlayerInput>();
            cachedParryAction = pi != null && pi.actions != null ? pi.actions.FindAction("Parry") : null;
        }
        return cachedParryAction != null && cachedParryAction.IsPressed();
    }

    /// <summary>
    /// V3 sag tik tutma (tasarim 3.1): Parry / Kanli Kabul penceresi kapaninca tus hala basiliysa yonlu Gard (Insan) ya da
    /// Kanli Durus (Iblis) baslar; tus birakilinca biter, yeniden basis yasal zamanda yeniden Parry'dir. Ceza ve bosa
    /// savunma kilidi suresince Gard baslamaz (ActionResolver Guard kilidi; tamponlanmaz).
    /// </summary>
    private void UpdateDefenseHold()
    {
        PlayerActionDriver driver = Driver;
        if (driver == null) return;
        bool held = CanProcessCombatInput() && IsParryHeld();
        if (!held)
        {
            defenseHoldArmed = false;
            if (driver.IsGuardRunning) driver.ReleaseGuard();
            return;
        }
        if (!defenseHoldArmed || driver.IsGuardRunning) return;

        // Savunma penceresi hala aciksa (hazirlik ya da etkin) bekle: Gard pencere kapaninca baslar.
        float now = CombatCore.Now;
        ActionResolver actions = CombatCore.Actions;
        ActionPhase parryPhase = actions.PhaseOf(ActionKind.Parry, now);
        ActionPhase bloodPhase = actions.PhaseOf(ActionKind.BloodAccept, now);
        if (parryPhase == ActionPhase.Windup || parryPhase == ActionPhase.Active
            || bloodPhase == ActionPhase.Windup || bloodPhase == ActionPhase.Active)
            return;
        // Basilan savunma tamponda bekliyorsa once o baslar.
        if (actions.IsBuffered(ActionKind.Parry) || actions.IsBuffered(ActionKind.BloodAccept))
            return;
        driver.TryBeginGuard();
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
        // V3 (tasarim 3.1): WASD yonu; yon girdisi yoksa komut anindaki fare yonu (eskiden son hareket yonu).
        Vector2 commandAim = decision.hasAim ? new Vector2(decision.aimX, decision.aimY) : Vector2.zero;
        if (commandAim.sqrMagnitude < 0.0001f) commandAim = ReadAimDirection();
        dodgeDir = HasMoveInput ? moveInput.normalized : commandAim.normalized;
        // Eylemin kendi kilidi (saldiri toparlanmasi) Dash'i tutmaz; suren saldiri yurumesi Dash'e devreder.
        actionLockTimer = 0f;
        attackTrack.Stop();

        TempoManager.TempoTier formTier = TempoManager.Instance != null ? TempoManager.Instance.CurrentTier : TempoManager.TempoTier.T0;
        // Perk: D01 bekleme carpani baglam carpanindan ONCE uygulanir; birlesik eylem bedeli (x1.6) yine eklenir.
        float baseCooldown = baseDodgeCooldown * dashCommitmentDodgeCooldownMultiplier * parryCommitmentDodgeCooldownMultiplier
            * HeroFormTuning.Active.GetDodgeCooldownMultiplier(formTier) * PerkStats.Get(PerkStat.DashCooldownMult);
        ActionRules rules = CombatCore.Actions.Rules;

        // Perk kancasi: baglamsal yer degistirme (takas). Dash hareketi, dokunulmazligi ve Dash olaylari baslamaz; eylem
        // kisa bir Dash gibi zaman cizgisine yazilir, bekleme normal Dash beklemesidir.
        Vector2 relocateTo;
        bool relocated = PerkHooks.TryRelocateDash(rb.position, HasMoveInput ? moveInput : Vector2.zero, out relocateTo);
        if (relocated)
        {
            rb.position = relocateTo;
            transform.position = new Vector3(relocateTo.x, relocateTo.y, transform.position.z);
            rb.linearVelocity = Vector2.zero;
            ActionSpec relocateSpec = ActionSpec.Make(ActionKind.Dash, 0f, 0.05f, rules.dashRecovery);
            dashSerial = CombatCore.Actions.Begin(relocateSpec, decision, baseCooldown, CombatCore.Now);
            return true;
        }

        // V3 Dash evreleri (tasarim 5; plan bolum 3): Hareket seridinin hazirligi = baslangic (dokunulmazlik yok), etkin evre
        // hareketin kalani, toparlanma kisa cikis. Hareket ve dokunulmazlik seridin saatinden olculur (FPS/hitstop bagimsiz).
        float moveDuration = dodgeDuration * Mathf.Max(0.05f, HeroFormTuning.Active.dodgeDurationMultiplier);
        float startup = Mathf.Clamp(rules.dashStartupSeconds, 0f, moveDuration * 0.5f);
        ActionSpec spec = ActionSpec.Make(ActionKind.Dash, startup, Mathf.Max(0.02f, moveDuration - startup), rules.dashRecovery);
        spec.crossKindWindowShift01 = PerkStats.Get(PerkStat.CrossKindWindowShiftAdd);
        spec.recoveryWindowShift01 = PerkStats.Get(PerkStat.RecoveryWindowShiftAdd);
        dashSerial = CombatCore.Actions.Begin(spec, decision, baseCooldown, CombatCore.Now);
        StartDodge(dodgeDir, CombatCore.Actions.Move);
        return true;
    }

    /// <summary>Eylem cozucusunun evre olaylari: Dash bittiyse ya da kesildiyse hareket de biter (OnDodgeEnded bir kez).</summary>
    public void OnActionEvent(ActionEvent e)
    {
        if (e.kind != ActionKind.Dash || !e.finished) return;
        // Yalniz bu Dash'in seridi: onceki Dash'in gec dagitilan bitis olayi yeni Dash'i kesmesin.
        if (e.serial != dashSerial) return;
        if (currentState == PlayerState.Dodging)
            EndDodge(false);
    }

    /// <summary>
    /// Dash+saldiri (birlesik, tasarim 5 "silaha ozgu hucum"): saldiri taahhut edince Dash'in kalan hareketi silahin hucum
    /// adimina devreder. Dash hareketi biter (etkin evre kapanir, toparlanma ve birlesik bekleme cozucude); verilmis
    /// dokunulmazlik penceresi degismez (sinirli kalir). Dash surmuyorsa false.
    /// </summary>
    public bool ConvertDashToCharge()
    {
        if (currentState != PlayerState.Dodging) return false;
        dashTrack.Stop();
        EndDodge(true, true);
        return true;
    }

    private bool CanProcessMovement()
    {
        if (!canMove)
            return false;

        if (ModalUIManager.HasOpenModal || GameplayInputBlock.Blocked)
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
        if (ModalUIManager.HasOpenModal || GameplayInputBlock.Blocked)
            return false;

        if (GameManager.Instance == null)
            return true;

        return GameManager.Instance.CurrentState == GameManager.GameState.Gameplay;
    }

    // --- DODGE LOGIC ---
    /// <param name="lane">Baslamis Dash'in Hareket seridi: hareket ve dokunulmazlik penceresi onun saatinden kurulur.</param>
    // Onsezi (asama 6 prototipi): hayaletin vurus izinden atilan Dash dusmanin arkasina yonlenir; dusman govdelerinden
    // gecer ve hedefte durur. Yalniz baslamis bir Dash'i yonlendirir; sure, dokunulmazlik ve bekleme degismez.
    private bool dashPhase;
    private Vector2 dashGoal;
    public bool IsPhaseDash => dashPhase;

    public bool PhaseDashTo(Vector2 goal) => PhaseDashTo(goal, false);

    /// <param name="reachGoal">Onsezi atis yolu: Dash ayni surede hedefe kadar uzar (en cok PhaseStretchMax kat).</param>
    public bool PhaseDashTo(Vector2 goal, bool reachGoal)
    {
        if (currentState != PlayerState.Dodging || rb == null) return false;
        Vector2 d = goal - rb.position;
        if (d.sqrMagnitude < 0.01f) return false;
        dodgeDir = d.normalized;
        dashGoal = goal;
        dashPhase = true;
        phaseStretch = reachGoal && DashLength > 0.01f ? Mathf.Clamp(d.magnitude / DashLength, 1f, PhaseStretchMax) : 1f;
        return true;
    }

    /// <summary>Bu Dash'in olagan toplam mesafesi (hiz x hareket suresi).</summary>
    public float DashLength { get; private set; }
    public const float PhaseStretchMax = 3f;
    private float phaseStretch = 1f;

    private void StartDodge(Vector2 dir, ActionTimeline lane)
    {
        dashPhase = false;
        phaseStretch = 1f;
        HeroFormProfile formProfile = HeroFormTuning.Active;
        currentState = PlayerState.Dodging;
        dodgeDir = dir;

        lastDodgeStartTime = Time.time;
        DodgeStartPos = rb.position;

        // Perk: D02 mesafe hizla artar; sure, zaman cizgisi ve dokunulmazlik degismez.
        currentDodgeSpeed = dodgeSpeed * Mathf.Max(0.05f, formProfile.dodgeSpeedMultiplier) * PerkStats.Get(PerkStat.DashDistanceMult);

        // Hareket: seridin hazirlik + etkin evresi boyunca sabit hiz (toplam mesafe = hiz x sure, kare hizindan bagimsiz).
        float start = lane.StartTime;
        float moveDuration = Mathf.Max(0.02f, lane.Spec.windup + lane.Spec.active);
        dodgeTimer = moveDuration;
        dashMoveEnd = start + moveDuration;
        DashLength = currentDodgeSpeed * moveDuration;
        dashTrack.Begin(dashSerial, start, moveDuration, currentDodgeSpeed * moveDuration, true);

        rb.linearVelocity = Vector2.zero;
        AudioManager.Play(AudioEventId.PlayerDash, gameObject);

        // V3 Dash dokunulmazligi (tasarim 5): baslangic evresinden sonra baslar, sinirli surer, hareket bitmeden kapanir.
        // Form/perk pencereleri (GrantDashInvulnerability) ayni baslangictan en buyugu alir (toplanmaz).
        ActionRules rules = CombatCore.Actions.Rules;
        AttackMotionMath.DashInvulnerability(start, moveDuration, lane.Spec.windup, rules.dashInvulnerabilitySecondsV3,
            rules.dashExitMinSeconds, out dashInvulnFrom, out dashInvulnUntil);
        // Kacinma adaylari: darbesi yakinda inecek gercek tehditler (alandan cikmak normal kacinmadir).
        ThreatBridge.NotifyDashStarted(this);

        OnDodgeStarted?.Invoke(dir);
        PerkHooks.DashStarted(dir);
    }

    private void UpdateDodge()
    {
        // Eylem cozucusu bu Dash'i kestiyse (yeni karsilasma, sendeleme) hareket de biter.
        ActionTimeline lane = CombatCore.Actions.Move;
        if (lane.Kind != ActionKind.Dash || lane.Serial != dashSerial)
        {
            EndDodge(false);
            return;
        }

        // Perk: H02 Sarsilmaz Adim, Dash sirasinda yon hareket girdisine sinirli hizla doner.
        float steer = PerkStats.Get(PerkStat.DashSteerDegreesAdd);
        if (steer > 0f && HasMoveInput)
        {
            Vector2 target = moveInput.normalized;
            float x = dodgeDir.x, y = dodgeDir.y;
            PerkMath.SteerTowards(ref x, ref y, target.x, target.y, steer * Time.fixedDeltaTime);
            dodgeDir = new Vector2(x, y);
        }

        float now = CombatCore.Now;
        float distance = dashTrack.Advance(now);
        dodgeTimer = Mathf.Max(0f, dashMoveEnd - now);
        if (dashPhase)
        {
            float left = Vector2.Dot(dashGoal - rb.position, dodgeDir);
            distance = Mathf.Min(distance * phaseStretch, Mathf.Max(0f, left));
            if (left <= 0.02f)
            {
                dashTrack.Stop();
                EndDodge(true);
                return;
            }
        }
        rb.linearVelocity = Vector2.zero;
        if (distance > 0f && MoveStep(dodgeDir, distance, true, out bool hitEnemy))
        {
            // Perk kancasi: Dash engelle erken kesildi (gecen hareket orani ile).
            PerkHooks.DashBlocked(hitEnemy, dashTrack.Applied01);
            dashTrack.Stop();
            EndDodge(true);
            return;
        }

        if (!dashTrack.Active)
            EndDodge(true);
    }

    /// <param name="closeLane">Hareket kendiliginden bitti (sure, duvar): Dash eyleminin etkin evresi de kapanir,
    /// toparlanma ve bekleme eylem cozucusunde baslar. Eylem cozucusu kestiyse false.</param>
    /// <param name="keepInvulnerability">Yalniz Dash+saldiri devri (ConvertDashToCharge): verilmis sinirli pencere kalir.
    /// Diger her erken bitiste (engel, kesilme, dis kilit) dokunulmazlik hareketle biter.</param>
    private void EndDodge(bool closeLane, bool keepInvulnerability = false)
    {
        if (currentState != PlayerState.Dodging)
            return;
        dashPhase = false;
        IsInvulnerable = false;
        // V3 (tasarim 5): duvara/govdeye carpan ya da kesilen Dash'in dokunulmazligi hareketle biter; yoksa birkac santim
        // ilerleyen Dash 0.16 sn dokunulmaz kalip Perfect Dash odulu alabiliyordu (inceleme).
        if (!keepInvulnerability)
            dashInvulnUntil = AttackMotionMath.TruncateDashInvulnerability(dashInvulnFrom, dashInvulnUntil, CombatCore.Now);
        dashTrack.Stop();
        dodgeTimer = 0f;
        if (closeLane)
            CombatCore.Actions.CutActive(ActionKind.Dash, CombatCore.Now);

        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        currentState = HasMoveInput ? PlayerState.Moving : PlayerState.Idle;

        OnDodgeEnded?.Invoke();
        PerkHooks.DashEnded();
    }

    // --- EXTERNAL DASH (eski DashStrike girisi) ---

    /// <summary>
    /// V3 saldiri yurumesi (tasarim 5): startTime'dan itibaren duration boyunca dir yonunde distance (negatif = geri) kadar
    /// yer degistirme; ilerleme El seridinin saatinden (CombatCore.Now) olculur, toplam mesafe kare hizindan ve hitstop'tan
    /// bagimsizdir. serial != 0 ise yalniz o saldiri seridi surerken ilerler (kesilen/biten saldiri yurumeyi durdurur).
    /// Iskada da tamamlanir. Dash surerken baslamaz (birlesikte once ConvertDashToCharge).
    /// </summary>
    public void BeginAttackDisplacement(int serial, Vector2 dir, float distance, float startTime, float duration)
    {
        if (rb == null || dir.sqrMagnitude < 0.0001f || Mathf.Abs(distance) < 0.001f || duration <= 0f) return;
        if (currentState == PlayerState.Dodging) return;
        if (IsExternallyStaggered) return;
        attackStepDir = dir.normalized;
        attackTrack.Begin(serial, startTime, duration, distance, false);
    }

    /// <summary>Suren saldiri yurumesini durdurur (ornegin kesilen saldiri).</summary>
    public void StopAttackDisplacement() { attackTrack.Stop(); }

    private void UpdateAttackDisplacement()
    {
        if (!attackTrack.Active) return;
        if (attackTrack.Serial != 0)
        {
            ActionTimeline hand = CombatCore.Actions.Hand;
            if (hand.Kind != ActionKind.Attack || hand.Serial != attackTrack.Serial)
            {
                attackTrack.Stop();
                return;
            }
        }
        float d = attackTrack.Advance(CombatCore.Now);
        if (Mathf.Abs(d) <= 0f) return;
        rb.linearVelocity = Vector2.zero;
        // Duvar ya da govde: kalan yurume tuketilir (yakalama ya da isinlanma yok).
        if (MoveStep(d > 0f ? attackStepDir : -attackStepDir, Mathf.Abs(d), false, out _))
            attackTrack.Stop();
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

        // V3 Kanli Durus: hafif/normal isabetin sendelemesi yok sayilir (sinirli savrulma direnci, tasarim 7).
        if (Driver != null && Driver.ResistsStagger(CombatCore.Now))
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
        attackTrack.Stop();

        externalStaggerTimer = Mathf.Max(externalStaggerTimer, duration);
        externalStaggerVelocity = knockbackVelocity;
        IsInvulnerable = false;
        ClearDashInvulnerability();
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
        ClearDashInvulnerability();
        attackTrack.Stop();
        dashTrack.Stop();
        dodgeTimer = 0f;
        rb.linearVelocity = Vector2.zero;
        currentState = PlayerState.Idle;
    }

    // Dis yavaslatmalar (tuzak, bag) OYUNCUDA tutulur ve sureleri dolunca kalkar: kaynagi yok olsa da takili kalamaz.
    private readonly TimedSlows externalSlows = new TimedSlows();

    /// <summary>Sureli dis yavaslatma (0.7 = hizin %70'i). Ust uste binenler carpilir, her biri kendi suresinde kalkar.</summary>
    public void ApplyExternalSlow(float multiplier, float seconds) => externalSlows.Add(multiplier, seconds, Time.time);

    // Temizleme: dis yavaslatma bu ana kadar bastirilir.
    private float slowSuppressedUntil = -1f;

    /// <summary>
    /// "Temizlenebilir" olumsuz etkilerin TEK tanimi: dis hareket kilidi ve dis hiz yavaslatmasi (tuzak, Avci bagi).
    /// Sendeleme, hasar ve form etkileri temizlenemez. Kilit hemen kalkar; yavaslatma slowSuppressSeconds boyunca
    /// bastirilir (kendi suresi dolunca kendiliginden kalkar). Donen deger: temizlenen etki sayisi (0-2).
    /// </summary>
    public int CleanseExternalEffects(float slowSuppressSeconds)
    {
        int n = 0;
        if (movementLockTimer > 0f)
        {
            movementLockTimer = 0f;
            n++;
        }
        if (externalSlows.Factor(Time.time) < 0.999f && Time.time >= slowSuppressedUntil)
        {
            slowSuppressedUntil = Time.time + Mathf.Clamp(slowSuppressSeconds, 0f, 6f);
            n++;
        }
        return n;
    }

    /// <summary>Temizlenebilir olumsuz etki var mi (dis hareket kilidi ya da bastirilmamis dis yavaslatma).</summary>
    public bool HasCleansableEffect => movementLockTimer > 0f || (externalSlows.Factor(Time.time) < 0.999f && Time.time >= slowSuppressedUntil);

    /// <summary>Eylemin kendi hareket kilidi (saldiri/Parry sirasinda yurumeme). Dash'i engellemez, Dash baslayinca kalkar.</summary>
    public void ApplyActionMovementLock(float duration)
    {
        if (duration <= 0f)
            return;
        actionLockTimer = Mathf.Max(actionLockTimer, duration);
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
        attackTrack.Stop();
        dashTrack.Stop();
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

    /// <summary>
    /// Duvar ve govde guvenli yer degistirme (Dash ve saldiri yurumesi): carpisma kutusu yol boyunca taranir, engelde
    /// durur. dodge true ise Iblis'in Golge Atilmasi dusmanlarin icinden gecer. Donen deger: engele takildi mi.
    /// </summary>
    private bool MoveStep(Vector2 direction, float distance, bool dodge, out bool hitEnemy)
    {
        hitEnemy = false;
        if (rb == null || distance <= 0.0001f || direction.sqrMagnitude <= 0.000001f)
            return false;

        direction.Normalize();
        float allowedDistance = distance;
        bool blocked = false;

        if (dashProbeCollider != null)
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

                bool enemy = hitCollider.GetComponentInParent<EnemyBase>() != null;
                // Form: Iblis'in Golge Atilmasi dusmanlarin icinden gecer (normal dash'te).
                if (enemy && dodge && (HeroFormTuning.Active.dashPassesThroughEnemies || dashPhase))
                    continue;
                bool hitSolid = !hitCollider.isTrigger;
                if (!enemy && !hitSolid)
                    continue;
                // Zaten degilen (ortusen) govdeden UZAKLASAN hareket engellenmez: dusmana ya da kararsiz cekirdege
                // yaslanmisken ondan Dash ile kacilabilmeli. Govdeye DOGRU hareket eskisi gibi durur.
                if (dashBlockCastBuffer[i].distance <= DashBlockSkin && Vector2.Dot(dashBlockCastBuffer[i].normal, direction) > 0.1f)
                    continue;

                allowedDistance = Mathf.Max(0f, dashBlockCastBuffer[i].distance - DashBlockSkin);
                blocked = true;
                hitEnemy = enemy;
                break;
            }
        }

        if (allowedDistance > 0f)
            rb.position += direction * allowedDistance;
        return blocked;
    }

    // --- PARRY FEEDBACK ---
    // V3 (P2): otomatik T2/T3 Perfect sok dalgasi (5 hasar + 0.5 sn sersemleme, olgusuz) tasarim 4.4 geregi kaldirildi;
    // bosa Parry nin dogrudan AddTempo cezasi olgu abonesine (TempoManager: ParryWhiffed / ParryWrongDirection, P04) tasindi.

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

    public void SetDashCommitmentDodgeCooldownMultiplier(float multiplier)
    {
        dashCommitmentDodgeCooldownMultiplier = Mathf.Max(0.05f, multiplier);
    }

}
