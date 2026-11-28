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
    private DashPerkController dashPerkController;
    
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
    private float dodgeCooldownTimer = 0f;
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
    private float dashCommitmentDodgeCooldownMultiplier = 1f;
    private float parryCommitmentDodgeCooldownMultiplier = 1f;
    private float externalStaggerTimer;
    private Vector2 externalStaggerVelocity;
    private float movementLockTimer;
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
    public bool IsMovementLocked => movementLockTimer > 0f;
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
        dashPerkController = GetComponent<DashPerkController>();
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

        if (dashPerkController != null && Keyboard.current != null)
        {
            if (TempoKeybinds.WasPressed(TempoKeybinds.ExtraKey.Snapback))
            {
                dashPerkController.TrySnapback();
            }
        }

        // Debug amaciyla inspector'dan tempoyu degistirmek icin
        if (applyTempoButton && TempoManager.Instance != null)
        {
            float diff = setTempoValue - TempoManager.Instance.tempo;
            
            // Kazancliysa decay i yeniler, eksi degere dusuruyorsa eventleri tetikler
            TempoManager.Instance.AddTempo(diff); 
            
            applyTempoButton = false; // "Buton" tiklamasi sonrasi tiki kaldir
        }
    }

    // Hub gibi alanlarda dukkan acikken hareketi kilitlemek icin
    [HideInInspector] public bool canMove = true;

    private void FixedUpdate()
    {
        if (dodgeCooldownTimer > 0f)
        {
            dodgeCooldownTimer -= Time.fixedDeltaTime;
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

        if (IsMovementLocked)
        {
            rb.linearVelocity = Vector2.zero;
            if (currentState == PlayerState.Moving || currentState == PlayerState.Dodging || currentState == PlayerState.DashStriking)
                currentState = PlayerState.Idle;
            return;
        }

        if (currentState == PlayerState.Dodging)
        {
            UpdateDodge();
            return;
        }

        if (currentState == PlayerState.DashStriking)
        {
            UpdateExternalDash();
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
        rb.linearVelocity = moveInput * (moveSpeed * tempoSpeedBonus * speedMultiplier);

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

    public void OnAttack(InputValue value)
    {
        if (!value.isPressed) return;
        if (!CanProcessCombatInput()) return;
        if (playerCombat == null) return;
        if (IsExternallyStaggered) return;
        if (currentState == PlayerState.Dodging || currentState == PlayerState.DashStriking) return;
        
        // Örn: GameManager durduysa falan buradan kesebiliriz (ileride)
        playerCombat.TryAttack();
    }

    public void OnDodge(InputValue value)
    {
        if (!value.isPressed) return;
        if (!CanProcessCombatInput()) return;
        if (IsExternallyStaggered) return;
        if (IsMovementLocked) return;
        if (currentState == PlayerState.Dodging) return;
        if (dodgeCooldownTimer > 0f) return;

        dodgeDir = HasMoveInput ? moveInput.normalized : lastNonZeroMove;
        StartDodge(dodgeDir);
    }

    public void OnParry(InputValue value)
    {
        if (!value.isPressed) return;
        if (!CanProcessCombatInput()) return;
        if (parrySystem == null) return;
        if (IsExternallyStaggered) return;

        // Parry yonunu fare pozisyonundan hesapla
        // Derinlik kamerasinda ekran noktasi zemin duzlemine indirilir (IsoView).
        Vector2 mouseWorld = IsoView.ScreenToGameplay(UnityEngine.InputSystem.Mouse.current.position.ReadValue());
        Vector2 aimDir = (mouseWorld - (Vector2)transform.position).normalized;
        if (aimDir.sqrMagnitude < 0.001f) aimDir = Vector2.right;

        // Form: Iblis'te parry tusu Kanli Kabul'dur.
        HeroFormController formController = GetComponent<HeroFormController>();
        if (formController != null && formController.TryHandleParryInput(aimDir))
            return;

        parrySystem.StartParry(aimDir);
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

        // NOT: IsInvulnerable artık burada açılmaz.
        // Perk sistemi (DashPerkController) dodge window'a göre açar/kapar.
        lastDodgeStartTime = Time.time;
        DodgeStartPos = rb.position;
        
        currentDodgeSpeed = dodgeSpeed * Mathf.Max(0.05f, formProfile.dodgeSpeedMultiplier);
        // NOT: Tempo T2/T3 hız bonusu kaldırıldı — skill tree bonusları ile değiştirilecek.
        
        rb.linearVelocity = Vector2.zero;
        AudioManager.Play(AudioEventId.PlayerDash, gameObject);
        
        OnDodgeStarted?.Invoke(dir);
    }

    private void UpdateDodge()
    {
        dodgeTimer -= Time.fixedDeltaTime;

        Vector2 desiredVelocity = dodgeDir * currentDodgeSpeed;
        PerformDashStep(desiredVelocity, Time.fixedDeltaTime, true);


        if (dodgeTimer <= 0f)
        {
            EndDodge();
        }
    }

    private void EndDodge()
    {
        IsInvulnerable = false;
        TempoManager.TempoTier formTier = TempoManager.Instance != null ? TempoManager.Instance.CurrentTier : TempoManager.TempoTier.T0;
        dodgeCooldownTimer = baseDodgeCooldown * dashCommitmentDodgeCooldownMultiplier * parryCommitmentDodgeCooldownMultiplier
            * HeroFormTuning.Active.GetDodgeCooldownMultiplier(formTier);

        rb.linearVelocity = Vector2.zero;

        currentState = HasMoveInput ? PlayerState.Moving : PlayerState.Idle;
        
        OnDodgeEnded?.Invoke();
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
        if (duration <= 0f && knockbackVelocity.sqrMagnitude <= 0.0001f)
            return;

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

        movementLockTimer = Mathf.Max(movementLockTimer, duration);
        if (!cancelDash)
            return;

        IsInvulnerable = false;
        externalDashTimer = 0f;
        dodgeTimer = 0f;
        rb.linearVelocity = Vector2.zero;
        currentState = PlayerState.Idle;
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
        dodgeCooldownTimer = 0f;
        externalStaggerTimer = 0f;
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
                    dodgeTimer = 0f;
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
        if (data.isPerfect && TempoManager.Instance != null)
        {
            float gain = TempoManager.Instance.gainOnPerfectParry;
            gain *= parrySystem != null ? parrySystem.externalTempoMultiplier : 1f;
            TempoManager.Instance.AddTempo(gain);
        }

        if (HitStopManager.Instance != null)
            HitStopManager.Instance.PlayHitStop();
            
        // --- T2/T3 Şok Dalgası (Shockwave) ---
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

        if (TempoManager.Instance != null)
            TempoManager.Instance.AddTempo(-6f);
    }


    public void OnSimulateHit(InputValue value)
    {
        if (!value.isPressed) return;


        if (parrySystem != null) parrySystem.TryParry();
    }

    /// <summary>Dash bekleme suresini sifirlar (Celik yolu: Kesintisiz Ritim).</summary>
    public void ResetDodgeCooldown()
    {
        dodgeCooldownTimer = 0f;
    }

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

    public void ReduceDodgeCooldown(float amount)
    {
        if (amount <= 0f) return;
        dodgeCooldownTimer = Mathf.Max(0f, dodgeCooldownTimer - amount);
    }

}
