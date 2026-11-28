using UnityEngine;
using System.Collections;

public partial class EnemyBoss : EnemyBase, IParryReactive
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
    [Tooltip("WeaponArcVisual component'i. Boss altındaki child'a eklenir. Sadece Phase 1 melee için kullanılır.")]
    public WeaponArcVisual weaponArcVisual;
    
    [Header("Phase 2: Bullet Hell")]
    public GameObject projectilePrefab;
    public Transform firePoint;
    public int bulletBurstCount = 8;
    public float timeBetweenBursts = 0.2f;
    
    // Components
    private Transform player;
    private Rigidbody2D rb;
    private float maxHealth;
    
    // State
    private enum BossState { Intro, Idle, Chase, MeleeCombo, SprintDash, PhaseTransition, BulletHell, Stunned, Dead, ProfileMove }
    private BossState currentState = BossState.Intro;
    /// <summary>Giris ve faz gecisi senaryolu aradir (perk savas hedefi zamanlayicilari durur).</summary>
    public override bool IsInScriptedPause => currentState == BossState.Intro || currentState == BossState.PhaseTransition;
    private bool isPhase2 = false;
    private float nextAttackTime;
    
    private bool meleeAttackingFlag;
    /// <summary>Govde hamlesi aktif (fizik temasi hasar verir). Acilinca saldirinin tehdidi etkin evreye girmis sayilir.</summary>
    private bool isMeleeAttacking
    {
        get { return meleeAttackingFlag; }
        set
        {
            meleeAttackingFlag = value;
            if (value) ThreatBridge.MarkActive(bossAttackThreatId);
        }
    }
    // Saldiri kimligi (belge 12.1): BossTelegraph aninda bir kez verilir, saldirinin BUTUN temaslari (fizik temasi her
    // karede, alan vurusu, golge atilmasi) bunu tasir. Zaman sezgisiyle "az once cozulmus" tehdit devralinmaz.
    private int bossAttackThreatId;
    private Coroutine parryInterruptRoutine;

    public bool AllowParryExecute => false;

    protected override void Start()
    {
        base.Start();
        
        // Eger Inspector'dan dusman degeri verilmemisse, boss iicn yuksek bir deger ata
        // F3: elit/karsilasma/yogunluk carpanlari dahil (eskiden ham enemyData.maxHealth eziyordu).
        if (enemyData == null) maxHealth = 1000f;
        else maxHealth = MaxHealth;
        
        currentHealth = maxHealth;
        
        GameObject pObj = GameObject.FindGameObjectWithTag("Player");
        if (pObj != null) player = pObj.transform;
        
        rb = GetComponent<Rigidbody2D>();

        if (weaponArcVisual != null)
            weaponArcVisual.range = meleeAttackRange;

        ProfileStart(); // EnemySO.bossProfile varsa hamle sistemi (EnemyBoss.Moves.cs)
        StartCoroutine(IntroRoutine());
    }

    private void Update()
    {
        // Temel durumlarda veya saldiri halindeyken Update'i kes (Crash/Sonsuz Dongu onlemi)
        if (currentState == BossState.Dead || currentState == BossState.Intro || 
            currentState == BossState.PhaseTransition || currentState == BossState.Stunned ||
            currentState == BossState.MeleeCombo || currentState == BossState.SprintDash ||
            currentState == BossState.BulletHell || currentState == BossState.ProfileMove) return;

        // AI Logic
        if (player == null) return;

        // Kılıç/yay görselini Phase 1 melee için güncelle
        if (weaponArcVisual != null && !isPhase2)
        {
            Vector2 dirToPlayer = ((Vector2)player.position - (Vector2)transform.position).normalized;
            weaponArcVisual.UpdateVisuals(transform.position, dirToPlayer, isMeleeAttacking, false);
        }

        FacePlayer();
        
        float dist = Vector2.Distance(transform.position, player.position);
        
        if (Time.time >= nextAttackTime)
        {
            ChooseAttack(dist);
        }
        else if (currentState == BossState.Chase || currentState == BossState.Idle)
        {
            // Hareket Mantigi
            if (dist > meleeAttackRange && (!isPhase2 || !KeepDistanceInPhase2))
            {
                currentState = BossState.Chase;
                Vector2 dir = (player.position - transform.position).normalized;
                rb.linearVelocity = dir * moveSpeed;
            }
            else if (isPhase2 && KeepDistanceInPhase2)
            {
                // Faz 2'de mesafeyi korumaya calis
                if (dist < 4f)
                {
                    Vector2 dir = (transform.position - player.position).normalized;
                    rb.linearVelocity = dir * (moveSpeed * 1.5f); // Kacinma
                }
                else
                {
                    rb.linearVelocity = Vector2.zero;
                    currentState = BossState.Idle; // Kacinma bittiginde dur
                }
            }
            else
            {
                rb.linearVelocity = Vector2.zero;
                currentState = BossState.Idle;
            }
        }
    }
    
    private void FacePlayer()
    {
        if (player == null) return;
        UpdateScaleFacing(player.position.x);
    }

    private void ChooseAttack(float distToPlayer)
    {
        rb.linearVelocity = Vector2.zero; // Dur

        if (HasProfile)
        {
            ChooseProfileMove(distToPlayer);
            return;
        }

        if (!isPhase2)
        {
            // Phase 1 Attacks
            if (distToPlayer <= meleeAttackRange)
            {
                StartCoroutine(MeleeComboRoutine());
            }
            else
            {
                StartCoroutine(SprintDashRoutine());
            }
        }
        else
        {
            // Phase 2 Attacks
            StartCoroutine(BulletBurstRoutine());
        }
    }

    // --- PHASE 1 ATTACKS ---
    private IEnumerator MeleeComboRoutine()
    {
        currentState = BossState.MeleeCombo;
        FacePlayer();
        
        // Tempo bazli hizlanma
        float windup = meleeWindup;
        float cooldown = meleeAttackCooldown;
        if (TempoManager.Instance != null && TempoManager.Instance.CurrentTier >= TempoManager.TempoTier.T2)
        {
            // F3 adalet: tempo uyariyi kisaltmaz (eskiden x0.7); yalniz bekleme kisalir.
            cooldown *= 0.8f;
        }

        for (int i = 0; i < comboCount; i++)
        {
            if (currentHealth <= 0 || isPhase2) yield break; // Boss olurse veya faz gecerse iptal
            
            // Windup: Parry isareti (telegraph)
            // Kombonun son vurusu agir: parry'lenemez (kizil uyari), kacilmali.
            meleeHitUnparryable = i == comboCount - 1;
            windup = CombatRules.FairWindup(windup, meleeHitUnparryable);
            if (player != null)
                BossTelegraph(windup, (Vector2)player.position - (Vector2)transform.position, moveSpeed * 6f * 0.2f + 1.2f, 50f, meleeHitUnparryable);
            else
                BossTelegraph(windup, default, 0f, 0f, meleeHitUnparryable);
            // Taahhut: atilma yonu uyari aninda saklanir (bekleme sonunda yeniden nisan yok).
            Vector2 committedDir = player != null ? ((Vector2)player.position - (Vector2)transform.position).normalized : Vector2.zero;
            yield return new WaitForSeconds(windup);

            // Attack Strike

            // Kucuk ileri atilma (Lunge)
            if (player != null)
            {
                 Vector2 dir = committedDir;
                 
                 float oldDamping = rb.linearDamping;
                 rb.linearDamping = 0f; // Surtunmeyi gecici olarak kaldir
                 rb.linearVelocity = dir * (moveSpeed * 6f);
                 
                 // Hasari fizik motoruyla (OnCollisionStay2D / OnTriggerStay2D) ver
                 isMeleeAttacking = true;
                 
                 yield return new WaitForSeconds(0.2f);
                 
                 isMeleeAttacking = false;
                 rb.linearDamping = oldDamping; // Surtunmeyi geri ver
            }
            else
            {
                 isMeleeAttacking = true;
                 yield return new WaitForSeconds(0.2f);
                 isMeleeAttacking = false;
            }
            
            // Revert
            rb.linearVelocity = Vector2.zero;
            
            yield return new WaitForSeconds(0.3f); // Vuruslar arasi bosluk
        }
        
        meleeHitUnparryable = false;
        ReleaseAttackLease();
        nextAttackTime = Time.time + cooldown;
        currentState = BossState.Idle;
    }
    
    private IEnumerator SprintDashRoutine()
    {
        currentState = BossState.SprintDash;
        meleeHitUnparryable = false;
        FacePlayer();
        
        // Windup. Taahhut: atilma yonu uyari aninda saklanir.
        Vector2 committedDir = player != null ? ((Vector2)player.position - (Vector2)transform.position).normalized : Vector2.zero;
        if (player != null)
            BossTelegraph(0.6f, (Vector2)player.position - (Vector2)transform.position, Mathf.Min(10f, dashSpeed * 0.3f), 18f, false, AttackMotion.Lunge, "dash");
        else
            BossTelegraph(0.6f, default, 0f, 0f, false, AttackMotion.Lunge, "dash");
        yield return new WaitForSeconds(0.6f);
        
        // Dash!
        if (player != null)
        {
            Vector2 dir = committedDir;

            float oldDamping = rb.linearDamping;
            rb.linearDamping = 0f; // Surtunmeyi tamamen sifirla ki uzağa uçabilsin
            
            rb.linearVelocity = dir * dashSpeed;
            
            
            isMeleeAttacking = true;
            yield return new WaitForSeconds(0.3f); // Dash suresi icinde physics motoru (OnCollisionStay2D) hasari verecek
            isMeleeAttacking = false;
            
            rb.linearDamping = oldDamping; // Surtunmeyi geri ver
            
            rb.linearVelocity = Vector2.zero;
        }
        
        ReleaseAttackLease();
        nextAttackTime = Time.time + meleeAttackCooldown;
        currentState = BossState.Idle;
    }

    private void OnCollisionEnter2D(Collision2D col) { HandleMeleeHit(col.collider); }
    private void OnCollisionStay2D(Collision2D col) { HandleMeleeHit(col.collider); }
    private void OnTriggerEnter2D(Collider2D col) { HandleMeleeHit(col); }
    private void OnTriggerStay2D(Collider2D col) { HandleMeleeHit(col); }

    // Unity fizik sistemi (Radar yerine) eger Boss oyuncuya degerse ve 'isMeleeAttacking' aciksa hasar verir
    private bool meleeHitUnparryable;

    private void HandleMeleeHit(Collider2D other)
    {
        if (!isMeleeAttacking || IsDying) return;
        if (!other.CompareTag("Player")) return;

        // Ortak yakin dovus yolu (parry, dash dokunulmazligi, hasar); hasar diger dusmanlar gibi
        // elite/karsilasma carpanlariyla olceklenir. Oyuncu i-frame aldigi icin Stay tekrarlari ust uste hasar vermez.
        EnemyPlayerHitResult hit = EnemyPlayerHitUtility.ApplyMeleeHit(this, other, transform.position, GetEffectiveContactDamage(10f) * contactDamageMultiplier, meleeHitUnparryable, bossAttackThreatId);
        if (hit.parried)
            isMeleeAttacking = false; // Parry yenmisse bu saldiriyi hemen kes
    }

    // --- PHASE TRANSITION ---
    private IEnumerator PhaseTransitionRoutine()
    {
        currentState = BossState.PhaseTransition;
        isPhase2 = true;

        // Phase 2'de melee kılıcı/yayı gizle (profilli bossta 2. faz yakin dovusse kalir)
        if (weaponArcVisual != null && KeepDistanceInPhase2)
            weaponArcVisual.SetVisible(false);
        ResetProfileMoveState();
        if (profile != null) Say(profile.phase2Line, 7f);
        rb.linearVelocity = Vector2.zero;
        
        // Yenilmezlik ver
        
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 2f, "2. AŞAMA!", Color.magenta, 10f);
            
        ImpactDirector.Moment(0.8f, transform.position, Vector2.zero, ImpactChannels.HitStop | ImpactChannels.Shake); // Ekran sert donsun
            
        // Gorsel bi patlama 
        
        // Dalgayi geri it (T3 Final parry gibi yapilabilir)
        
        yield return new WaitForSeconds(2.0f); // Dönüşüm Raconu
        
        currentState = BossState.Idle;
        nextAttackTime = Time.time + 1f; // Hemen vurmasin
    }

    // --- PHASE 2 ATTACKS ---
    private IEnumerator BulletBurstRoutine()
    {
        currentState = BossState.BulletHell;
        FacePlayer();
        AudioManager.Play(AudioEventId.EnemyBossBulletBurst, gameObject);
        
        // F3: mermi halkasi uyarili (adil taban) ve butceye yazilir; mermiler kendi tehditlerini tasir.
        float burstWindup = CombatRules.FairWindup(0.5f);
        BossTelegraph(burstWindup, ToPlayer(), 0f, 0f, false, AttackMotion.Cast, "bullets");
        yield return new WaitForSeconds(burstWindup);
        
        if (projectilePrefab != null && firePoint != null)
        {
            float angleStep = 360f / bulletBurstCount;
            float currentAngle = 0f;
            
            for (int i = 0; i < bulletBurstCount; i++)
            {
                // Mermileri etrafa sac
                float dirX = Mathf.Cos(currentAngle * Mathf.Deg2Rad);
                float dirY = Mathf.Sin(currentAngle * Mathf.Deg2Rad);
                Vector2 bulletDir = new Vector2(dirX, dirY);
                
                // Rotasyon hizalama
                Quaternion bulletRot = Quaternion.Euler(0, 0, currentAngle);
                
                GameObject proj = Instantiate(projectilePrefab, firePoint.position, bulletRot);
                BossProjectile bp = proj.GetComponent<BossProjectile>();
                if (bp != null)
                {
                    bp.Fire(bulletDir, gameObject);
                }
                
                currentAngle += angleStep;
            }
        }
        else
        {
            Debug.LogWarning("Boss Projectile Prefab eksik!");
        }
        
        
        float cd = timeBetweenBursts;
        if (TempoManager.Instance != null && TempoManager.Instance.CurrentTier >= TempoManager.TempoTier.T2)
        {
            cd *= 0.6f; // Hizli tempo oyuncusuna mermi yagmuru
        }
        
        ReleaseAttackLease();
        nextAttackTime = Time.time + cd;
        currentState = BossState.Idle;
    }

    // --- CORE & DAMAGE ---
    private IEnumerator IntroRoutine()
    {
        // Kisa bi baslangic beklemesi
        yield return new WaitForSeconds(1.5f);
        currentState = BossState.Idle;
        nextAttackTime = Time.time + 1.0f;
        ShowIntroLine();
    }

    public override void TakeDamage(float damageAmount)
    {
        if (currentState == BossState.PhaseTransition || currentState == BossState.Intro || currentState == BossState.Dead) return;

        // OnAnyDamageResolved: bu yol normal cozumleyiciyi (kismen) atladigi icin sonuc burada yayinlanir.
        bool diedBefore = HasDied;
        EnemyDamageResult published = default;
        bool hasPublished = false;
        bool secondary = IsSecondaryDamageActive;
        try
        {
            // Profil durumlari: gard, Adim, Kanli Kabul (EnemyBoss.Moves.cs).
            // Ikincil hasar gard/kanli kabul tepkisini tetiklemez; yalniz Adim'in dokunulmazligina saygi duyar.
            bool intercepted = secondary
                ? (profile != null && Time.time < sidestepUntil)
                : TryProfileIntercept(ref damageAmount);
            if (intercepted)
            {
                published = EnemyDamageResult.Ignored(CurrentDamagePayload(damageAmount), CombatClass);
                hasPublished = true;
                return;
            }

            EnemyDamageResult defenseResult = ResolveIncomingDamage(damageAmount);
            published = defenseResult;
            hasPublished = true;
            if (defenseResult.ignored)
                return;
            OnHitResolved(defenseResult); // F3: gard durusu tepkisi (gard sayaci)

            damageAmount = defenseResult.appliedHealthDamage;
            if (damageAmount <= 0f)
                return;

            // Hasari Uygula 
            currentHealth -= damageAmount;
            
            // Damage Popup Visuals
            if (DamagePopupManager.Instance != null)
            {
                 Vector3 rndOff = new Vector3(Random.Range(-0.3f, 0.3f), 0.5f, 0);
                 DamagePopupManager.Instance.Create(transform.position + rndOff, (int)damageAmount, false);
                 DamagePopupManager.Instance.CreateHitParticle(transform.position);
            }
            ModelHitFlash.Flash(gameObject);
            
            // Kontrol 1: Faz degisimi
            if (!isPhase2 && currentHealth <= maxHealth * phase2HealthThreshold)
            {
                // Faz 2'ye gectiginde kaza kursununa gitmemesi icin canini tam %50'ye sabitliyoruz.
                // Yoksa oyuncunun asiri guclu bir kombosu Boss'u 1 HP'ye dusurur ve 2. faz baslar baslamaz olur.
                currentHealth = maxHealth * phase2HealthThreshold; 
                AudioManager.Play(AudioEventId.EnemyBossPhaseTransition, gameObject);
                
                StopAllCoroutines();
                CancelStunTimer(); // eski stun sayaci faz gecisini bittiginde Idle'a cevirmesin
                CancelTelegraph();
                ReleaseAttackLease(); // yarida kalan hamlenin kirasi birakilir
                rb.linearVelocity = Vector2.zero;
                StartCoroutine(PhaseTransitionRoutine());
                return;
            }
            
            // Kontrol 2: Olum
            if (currentHealth <= 0)
            {
                Die();
                return;
            }
            
            // Eger yasiyorsa ve fazi degismemisse ufak sarsinti (ikincil hasar sersemletmez)
            if (!secondary)
                Stun(0.1f);
        }
        finally
        {
            if (hasPublished)
                PublishDamageResolved(published, diedBefore);
        }
    }

    public override void HandleDefenseBrokenStarted(EnemyDamageResult result)
    {
        if (currentState == BossState.Dead || currentState == BossState.Intro || currentState == BossState.PhaseTransition)
            return;

        if (parryInterruptRoutine != null)
            StopCoroutine(parryInterruptRoutine);

        CancelCurrentAttack();
        parryInterruptRoutine = StartCoroutine(ParryInterruptRoutine(Mathf.Max(0.05f, result.interruptDuration)));
    }

    protected override System.Collections.IEnumerator StunRoutine(float duration)
    {
        // Phase 2, Olum, Intro, Gecis VE Saldiri Anlarinda (Super Armor) Boss stun yemez!
        if (currentState == BossState.PhaseTransition || currentState == BossState.Intro || 
            currentState == BossState.Dead || isPhase2 ||
            currentState == BossState.MeleeCombo || currentState == BossState.SprintDash ||
            currentState == BossState.BulletHell || currentState == BossState.ProfileMove)
            yield break;
        
        BossState prevState = currentState;
        currentState = BossState.Stunned;
        
        // Stun Rengi
        rb.linearVelocity = Vector2.zero;
        
        yield return new WaitForSeconds(duration * 0.5f); // Boss'lar stun'dan daha hizli cikar
        
        currentState = BossState.Idle;
        nextAttackTime = Time.time + 0.5f; // Kendine gelis
    }

    protected override void Die()
    {
        if (currentState == BossState.Dead) return;
        currentState = BossState.Dead;

        StopAllCoroutines();
        CancelStunTimer();
        isMeleeAttacking = false; // olurken govde temasi hasar vermesin
        rb.linearVelocity = Vector2.zero;
        
        KillSummons();
        if (profile != null && !string.IsNullOrEmpty(profile.deathLine))
            Say(profile.deathLine, 7f);
        else if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 2f, "BOSS YENİLDİ!", Color.yellow, 15f);
            
        base.Die();
    }

    public void OnParryReaction(ParryReactionContext context)
    {
        if (currentState == BossState.Dead || currentState == BossState.Intro || currentState == BossState.PhaseTransition)
            return;

        if (parryInterruptRoutine != null)
            StopCoroutine(parryInterruptRoutine);

        CancelCurrentAttack();
        parryInterruptRoutine = StartCoroutine(ParryInterruptRoutine(Mathf.Max(0.05f, context.duration)));
    }

    /// <summary>
    /// Hamleyi yarida keser (parry, denge kirilmasi): coroutine, uyari, tehdit ve butce kirasi tek yoldan kapanir.
    /// Tamamlanan hamleler de kirayi ayni ReleaseAttackLease ile birakir.
    /// </summary>
    private void CancelCurrentAttack()
    {
        StopAllCoroutines();
        CancelStunTimer();
        CancelTelegraph();
        ResetProfileMoveState();
        isMeleeAttacking = false;
        ReleaseAttackLease();
    }

    /// <summary>Boss saldirisinin direktor kirasini birakir (tamamlanma ve iptal ortak yolu).</summary>
    private void ReleaseAttackLease()
    {
        CombatDirector.ReleaseFor(this);
    }

    private IEnumerator ParryInterruptRoutine(float duration)
    {
        currentState = BossState.Stunned;
        isMeleeAttacking = false;

        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        yield return new WaitForSeconds(duration);

        if (currentState != BossState.Dead)
        {
            currentState = BossState.Idle;
            nextAttackTime = Time.time + 0.5f;
        }

        parryInterruptRoutine = null;
    }
}
