using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Boss - karar motorunda (Usta). Hamle listesi BossProfileSO'dan kurulur (EnemyMoveLibrary.BossMoves): her profil girdisi bir
/// bas hamle (profil agirligi, menzili, bekleme suresi) ve gerekiyorsa dizi adimlari. Secim UtilityBrain ile ve profil
/// agirliklariyla (cesitlilik bandi 0: butun gecerli hamleler agirligiyla); ayna boss Savas Okuyucu karsi taktiklerini
/// agirliga ekler. Her adim kendi uyarisi, taahhudu ve tehdit kimligiyle oynanir (yeni hedef secen alt darbe kendi uyarisini
/// alir). Profilsiz boss eski repertuvari kullanir: yakinda kombo, uzakta atilma, 2. fazda mermi halkasi.
///  - Sersemleme: isabet sendelemesi yok; parry tepkisi ve denge kirilmasi hamleyi keser (BreakLimiter boss araligi);
///    uzun dis sersemleme en cok 3 sn'de bir (devamli kilit yok). Taahhutlu hamle super zirhli.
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
    private bool isPhase2;
    private bool dead;
    private float scriptedUntil;
    private bool introLinePending;
    // Uzun dis sersemlemeler arasi en az sure (perk sersemletmesiyle devamli kilit yok).
    private readonly BreakLimiter longStunGap = new BreakLimiter(EnemyReactionRules.BossLongStunGap);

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
        introLinePending = true;
    }

    protected override List<AttackDefinition> BuildDefaultMoves()
    {
        EnsureProfile();
        return BuildBossMoves();
    }

    protected override bool OverrideBrain(float now)
    {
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
        return false;
    }

    protected override void Update()
    {
        base.Update();
        if (dead || weaponArcVisual == null) return;
        if (!isPhase2 || !KeepDistanceInPhase2)
            weaponArcVisual.UpdateVisuals(transform.position, Aim, BrainState == EnemyBrainState.Commit, false);
    }

    // ───────────────────────── konumlanma ─────────────────────────

    protected override void TickPositioning(float now, float dist, bool refused)
    {
        if (PlayerTransform == null) { Motor.Stop(); return; }
        Vector2 pp = PlayerTransform.position;
        float speed = GetEffectiveMoveSpeed(moveSpeed);
        if (isPhase2 && KeepDistanceInPhase2)
        {
            if (dist < 4f) Motor.MoveDirection((Vector2)transform.position - pp, speed * 1.5f);
            else Motor.Stop();
            return;
        }
        if (dist > meleeAttackRange) Motor.MoveTo(pp, speed, meleeAttackRange * 0.9f);
        else Motor.Stop();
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
            // Profil durumlari: Adim dokunulmazligi, Kanli Kabul (EnemyBoss.Moves.cs). Ikincil hasar yalniz Adim'a saygi duyar.
            bool intercepted = secondary ? Time.time < sidestepUntil : TryProfileIntercept(ref damageAmount);
            if (intercepted)
            {
                published = EnemyDamageResult.Ignored(CurrentDamagePayload(damageAmount), CombatClass);
                hasPublished = true;
                return;
            }

            EnemyDamageResult defenseResult = ResolveIncomingDamage(damageAmount);
            published = defenseResult;
            hasPublished = true;
            if (defenseResult.ignored) return;
            OnHitResolved(defenseResult); // gard durusu tepkisi (gard sayaci)

            damageAmount = defenseResult.appliedHealthDamage;
            if (damageAmount <= 0f) return;

            currentHealth -= damageAmount;
            if (DamagePopupManager.Instance != null)
            {
                Vector3 rndOff = new Vector3(Random.Range(-0.3f, 0.3f), 0.5f, 0);
                DamagePopupManager.Instance.Create(transform.position + rndOff, (int)damageAmount, false);
                DamagePopupManager.Instance.CreateHitParticle(transform.position);
            }
            ModelHitFlash.Flash(gameObject);

            // Faz degisimi: can tam esige sabitlenir (guclu kombo 2. fazi atlatmasin).
            if (!isPhase2 && currentHealth <= maxHealth * phase2HealthThreshold)
            {
                currentHealth = maxHealth * phase2HealthThreshold;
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
        AudioManager.Play(AudioEventId.EnemyBossPhaseTransition, gameObject);
        InterruptMove(0.05f);           // suren hamle tek temizlik yolundan kapanir (uyari, tehdit, kira, savurus, ertelenmis darbe)
        ResetProfileMoveState();
        DissipateBolts();               // 1. fazin ucan mermileri soner (senaryolu ara temiz baslar)
        isPhase2 = true;
        RebuildMoves();                 // 2. faz listesi
        scriptedUntil = Time.time + PhaseTransitionSeconds;
        Motor.Halt();
        if (weaponArcVisual != null && KeepDistanceInPhase2) weaponArcVisual.SetVisible(false);
        if (profile != null) Say(profile.phase2Line, 7f);
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 2f, "2. AŞAMA!", Color.magenta, 10f);
        ImpactDirector.Moment(0.8f, transform.position, Vector2.zero, ImpactChannels.HitStop | ImpactChannels.Shake);
        DelayNextDecision(PhaseTransitionSeconds + 1f); // hemen vurmasin
    }

    /// <summary>
    /// Boss sersemleme kurali (EnemyReactionRules.BossAcceptsStun): senaryolu arada hic; denge kirilmasi ve parry tepkisi
    /// her zaman (hamleyi keser); isabet sendelemesi hic; uzun dis sersemleme yalniz aralikla.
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

    public void OnParryReaction(ParryReactionContext context)
    {
        if (dead || IsInScriptedPause) return;
        // Parry hamleyi durum makinesi uzerinden keser (uyari, tehdit, kira, dizi temizlenir).
        Stun(Mathf.Max(0.05f, context.duration));
    }

    protected override void OnGuardBrokenReaction(EnemyDamageResult result)
    {
        // Gard kirildi: kisa ama gercek aciklik (eski 0.8 sn). Yeniden kirma kilidi gard sayacinda (boss 6 sn).
        if (!dead) InterruptMove(0.8f);
    }

    protected override void Die()
    {
        if (dead) return;
        dead = true;
        RestoreShadowCollisions();
        KillSummons();
        DissipateBolts(); // olen bossun ucan mermileri vurmaz
        if (profile != null && !string.IsNullOrEmpty(profile.deathLine))
            Say(profile.deathLine, 7f);
        else if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 2f, "BOSS YENİLDİ!", Color.yellow, 15f);
        base.Die();
    }

    protected override void OnDeathAnimationStart()
    {
        base.OnDeathAnimationStart();
        ClearSequence();
        DestroyLeapAnchor();
    }
}
