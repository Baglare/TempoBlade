using System;
using System.Collections.Generic;
using UnityEngine;

public abstract class EnemyBase : MonoBehaviour, IDamageable, ICombatTarget
{
    public static event Action<EnemyCombatActionEvent> OnEnemyCombatAction;
    /// <summary>Bir dusman oldu (yalniz gorsel/ses/analiz icin).</summary>
    public static event Action<EnemyBase> OnAnyEnemyKilled;
    /// <summary>
    /// Bir dusmana gelen HER hasar cozumlemesi (boss yolu ve gard/kacis yutmalari dahil; ignored = true ise hicbir sey dusmedi).
    /// Cozumleme bittikten sonra, olum islendikten sonra yayinlanir; sonucta killed ve healthDamageDealt doludur.
    /// Zaten oluyor olan dusmana gelen vuruslar yayinlanmaz. Dinleyici hatalari oynanisi bozmaz.
    /// </summary>
    public static event Action<EnemyBase, EnemyDamageResult> OnAnyDamageResolved;
    /// <summary>Odul veren (suppressDeathRewards kapali) bir dusman oldu; altin dusen kapiyla ayni kapida, olum basina bir kez.</summary>
    public static event Action<EnemyBase> OnEnemyRewardDeath;
    private static readonly List<EnemyBase> activeEnemies = new List<EnemyBase>();

    [Header("Base Settings")]
    public EnemySO enemyData;
    [Header("Facing")]
    [SerializeField] protected float facingTurnDelay = 0.18f;
    [SerializeField] protected float facingHorizontalDeadzone = 0.28f;

    protected float currentHealth;
    protected bool isStunned;
    protected EnemySupportBuffReceiver supportBuffReceiver;
    protected EnemyDefenseController defenseController;
    private Coroutine stunRoutine;
    private float stunEndTime;
    private EnemyStunTimer stunHost;
    private bool hasDied;

    /// <summary>Die() bir kez calisti mi (olum animasyonu suruyor olabilir).</summary>
    protected bool HasDied => hasDied;
    private bool hasPendingDamagePayload;
    private EnemyDamagePayload pendingDamagePayload;
    private EnemyDamageResult lastDamageResult;
    private bool suppressDeathRewards;
    private bool tempoSubscribed;
    private bool startInitialized;
    protected TempoManager.TempoTier currentTempoTier = TempoManager.TempoTier.T0;
    [NonSerialized] private bool isElite;
    [NonSerialized] private EliteProfileSO eliteProfile;
    private int currentFacingSign = 1;
    private int pendingFacingSign = 1;
    private float facingTurnCommitTime;
    private bool facingStateInitialized;
    private float encounterHealthMultiplier = 1f;
    private float encounterDamageMultiplier = 1f;
    private float encounterCooldownMultiplier = 1f;
    private float encounterMoveSpeedMultiplier = 1f;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => GetEffectiveMaxHealth(enemyData != null ? enemyData.maxHealth : 100f);
    public float HealthPercent => MaxHealth > 0f ? currentHealth / MaxHealth : 0f;
    public Transform TargetTransform => transform;
    public GameObject TargetObject => gameObject;
    public bool IsAlive => currentHealth > 0f;
    public TempoManager.TempoTier CurrentTempoTier => currentTempoTier;
    public bool IsElite => isElite && eliteProfile != null;
    /// <summary>Dusmanin veri varligi (EnemySO); yoksa null.</summary>
    public EnemySO EnemyData => enemyData;
    public EliteProfileSO ActiveEliteProfile => eliteProfile;
    public EnemyDefenseController Defense => EnsureDefenseController();
    public EnemyCombatClass CombatClass => ResolveCombatClass();
    public virtual bool IsDefenseGuardActive => false;
    /// <summary>Senaryolu ara (giris, faz gecisi): savas hedefi zamanlayicilari bu sirada islemez (perk: Kizil Ahit).</summary>
    public virtual bool IsInScriptedPause => false;
    /// <summary>Dusman turunun gard varsayilani (F3). capacity 0 = gard yok; asset'te guardMax doluysa o kullanilir.</summary>
    public virtual EnemyGuardProfile DefaultGuardProfile => default;
    /// <summary>Bolgesel zayif nokta: vurus yonune gore denge hasari carpani (Colossus arkadan/yandan). Varsayilan 1.</summary>
    public virtual float BalanceDamageMultiplierFor(Vector2 hitDirection) => 1f;
    public static IReadOnlyList<EnemyBase> ActiveEnemies => activeEnemies;

    // ── F3 yogunluk katmani (RoomManager): sinif carpanlari ve oda altinini koruyan altin ──
    private float densityHealthMultiplier = 1f;
    private float densityDamageMultiplier = 1f;
    private int goldOverride = -1;

    /// <summary>
    /// Yogunluk katmaninin can/hasar carpani ve bu dusmanin olumde verecegi altin (-1 = veri). Dogumdan hemen sonra cagrilir;
    /// Start'tan sonra cagrilirsa can orani korunur.
    /// </summary>
    public void ApplyDensityTuning(float healthMultiplier, float damageMultiplier, int gold)
    {
        ApplyDensityTuning(healthMultiplier, damageMultiplier, gold, DensityRewardScale);
    }

    /// <summary>
    /// V3 P7 yogunluk odulu: kucultulen dalgada dusman basi olum odulu (XP) carpani (oda toplami korunur; 1 = degismez).
    /// SkillXpLedger.KillXpScale olum olgusunda okur.
    /// </summary>
    public float DensityRewardScale { get; private set; } = 1f;

    public void ApplyDensityTuning(float healthMultiplier, float damageMultiplier, int gold, float rewardScale)
    {
        DensityRewardScale = Mathf.Max(1f, rewardScale);
        float oldMax = MaxHealth;
        densityHealthMultiplier = Mathf.Max(0.05f, healthMultiplier);
        densityDamageMultiplier = Mathf.Max(0.05f, damageMultiplier);
        goldOverride = gold;
        if (!startInitialized) return;
        float ratio = oldMax > 0f ? currentHealth / oldMax : 1f;
        currentHealth = Mathf.Clamp01(ratio) * MaxHealth;
        if (defenseController != null) defenseController.RefreshFromOwnerData(false);
    }

    /// <summary>Olumde verilecek altin (yogunluk katmani varsa onun dagittigi deger).</summary>
    public int GoldOnDeath => goldOverride >= 0 ? goldOverride : (enemyData != null ? enemyData.goldDrop : 0);

    public event Action<float> OnDamageTaken;
    public event Action<float> OnStunned;
    /// <summary>Saldiri hazirligi basladi; parametre vurusa kalan sure (sn). 3D animasyon bu ana gore hizalanir.</summary>
    public event Action<float> OnAttackTelegraphed;
    /// <summary>Uyarinin ayrintisi: hareket sekli, kimlik, agirlik (animasyon ve carpisma eslesmesi icin).</summary>
    public event Action<EnemyAttackInfo> OnAttackTelegraphedDetailed;
    /// <summary>Son uyarilan saldirinin hareket sekli (carpisma eslesmesi okur).</summary>
    public AttackMotion CurrentAttackMotion { get; private set; } = AttackMotion.SlashRightToLeft;
    /// <summary>Son uyarilan saldirinin kisa kimligi; bos olabilir.</summary>
    public string CurrentAttackId { get; private set; } = string.Empty;
    /// <summary>Son uyarilan (ya da vurus aninda acilan) saldirinin tehdit kimligi (CombatCore.Threats); yoksa 0.</summary>
    public int CurrentThreatId { get; private set; }
    // Guncel tehdit bir savurusa baglandi mi: ayni uyarisiz ikinci savurus yeni tehdit acar.
    private bool threatClaimedBySwing;

    /// <summary>
    /// Bir savurus baslarken cagrilir: acik ve henuz bir savurusa baglanmamis uyari tehdidi varsa onu, yoksa (uyarisiz
    /// saldiran dusmanlar) yeni bir tehdit verir. Bilinen hasar tehdide yazilir (kaybedilen carpisma bunu uygular).
    /// </summary>
    public int AcquireThreatForSwing(bool unparryable, float damage)
    {
        ThreatRecord r = CombatCore.Threats.Get(CurrentThreatId);
        if (r == null || !r.IsOpen || threatClaimedBySwing)
            CurrentThreatId = ThreatBridge.IssueMelee(this, 0f, unparryable, CurrentAttackMotion, CurrentAttackId);
        threatClaimedBySwing = true;
        if (unparryable) ThreatBridge.MarkUnparryable(CurrentThreatId);
        r = CombatCore.Threats.Get(CurrentThreatId);
        if (r != null && damage > 0f) r.damage = damage;
        ThreatBridge.MarkActive(CurrentThreatId); // savurus basladi: saldiri etkin evrede
        return CurrentThreatId;
    }

    // Saldiri kimligi dolunca (sersemleme/iptal ama hamle suruyor) verilen tek yedek: ayni dolmus kimlik hep ayni yedege gider.
    private int replacedThreatId;
    private int replacementThreatId;

    /// <summary>
    /// Saldirinin butun temaslarinda kullanilacak kimlik. attackThreatId saldiri baslarken (uyari) bir kez verilmis kimliktir;
    /// canliysa aynen doner. Dolduysa (kisa sersemleme, iptal; hamle yine de temas ediyor) o kimlik icin yalniz BIR yedek
    /// kimlik verilir ve sonraki temaslar ayni yedegi kullanir: tek saldiri tek savunma sonucu, zaman sezgisi yok.
    /// </summary>
    public int ThreatForAttack(int attackThreatId, bool unparryable)
    {
        if (attackThreatId <= 0) return AcquireThreatForDirectHit(unparryable);
        if (CombatCore.Threats.IsLive(attackThreatId)) return attackThreatId;
        if (attackThreatId == replacedThreatId && CombatCore.Threats.IsLive(replacementThreatId)) return replacementThreatId;
        replacedThreatId = attackThreatId;
        replacementThreatId = ThreatBridge.IssueMelee(this, 0f, unparryable, CurrentAttackMotion, CurrentAttackId);
        ThreatBridge.MarkActive(replacementThreatId);
        return replacementThreatId;
    }

    /// <summary>
    /// Uyarisiz bir saldiri (gozu donmus hucum gibi) BASLARKEN kimlik verir; saldirinin butun temaslari bunu tasir.
    /// </summary>
    protected int IssueAttackThreat(bool unparryable, string attackKey)
    {
        CurrentThreatId = ThreatBridge.IssueMelee(this, 0f, unparryable, CurrentAttackMotion, attackKey ?? CurrentAttackId);
        threatClaimedBySwing = true;
        ThreatBridge.MarkActive(CurrentThreatId);
        return CurrentThreatId;
    }

    // Surekli govde temasi (belge 12.1): saldiri kimliginden ayri, kendi temas kimligi. Cagiranin hasar araligiyla gelen her
    // temas darbesi tek bir tehdittir: acik kaldigi surece ayni kimlik, cozulunce (hasar, kacinma) sonraki darbe yeni kimlik.
    // Boylece temas, hamlenin cozulmus sonucunu devralmaz ve bir kacinma sonraki darbeleri sonsuza dek bastirmaz.
    private int contactThreatId;

    /// <summary>Govde temasi kimligi (cagiran temas darbelerini kendi araligiyla sinirlar: odul hizi o araliga bagli).</summary>
    protected int ContactThreat(bool unparryable)
    {
        ThreatRecord r = CombatCore.Threats.Get(contactThreatId);
        if (r != null && r.IsOpen) return contactThreatId;
        contactThreatId = ThreatBridge.IssueMelee(this, 0f, unparryable, CurrentAttackMotion, "contact");
        ThreatBridge.MarkActive(contactThreatId);
        return contactThreatId;
    }

    /// <summary>
    /// YEDEK (kimligi olmayan eski cagiranlar): acik tehdit varsa o, az once (DirectHitReuseSeconds) cozulmus ayni saldiri
    /// varsa o, yoksa yeni tehdit. Saldiri kimligi bilinen yollar ThreatForAttack, govde temasi ContactThreat kullanir.
    /// </summary>
    public int AcquireThreatForDirectHit(bool unparryable)
    {
        ThreatRecord r = CombatCore.Threats.Get(CurrentThreatId);
        if (r != null)
        {
            if (r.IsOpen) return CurrentThreatId;
            if (r.outcome != ThreatOutcome.Expired && CombatCore.Now - r.resolvedAt <= ThreatBridge.DirectHitReuseSeconds)
                return CurrentThreatId;
        }
        CurrentThreatId = ThreatBridge.IssueMelee(this, 0f, unparryable, CurrentAttackMotion, CurrentAttackId);
        threatClaimedBySwing = true;
        return CurrentThreatId;
    }

    /// <summary>Dusmanin acik butun tehditlerini kapatir (iptal, sersemleme, olum).</summary>
    protected void ExpireOwnThreats()
    {
        CombatCore.Threats.ExpireOwner(ThreatBridge.EntityId(this), CombatCore.Now);
    }
    private bool attackMotionAlternate;
    /// <summary>Dusmanin gorunurlugu degisti (0 = gorunmez, 1 = tam). 3D model buna gore gizlenir.</summary>
    public event Action<float> OnVisualAlphaChanged;
    protected void NotifyVisualAlpha(float alpha) => OnVisualAlphaChanged?.Invoke(alpha);
    /// <summary>V3 P4: aktif savunma / Parry tepkisi pozu (yalniz gorunum: poz turu ve siddet).</summary>
    public event Action<EnemyDefensePose, float> OnDefensePose;
    protected void NotifyDefensePose(EnemyDefensePose pose, float intensity) => OnDefensePose?.Invoke(pose, intensity);

    /// <summary>Die() calisti (olum animasyonu suruyor olabilir).</summary>
    public bool IsDying => hasDied;
    public event Action<EnemyBase, float> OnDamageTakenDetailed;
    public event Action<EnemyBase, float> OnStunnedDetailed;
    public event Action<EnemyDamageResult> OnDamageResolved;

    protected virtual void Awake()
    {
        ClearEliteProfile();
    }

    protected virtual void OnEnable()
    {
        RegisterActiveEnemy(this);
        SubscribeTempo();
    }

    protected virtual void OnDisable()
    {
        UnsubscribeTempo();
        UnregisterActiveEnemy(this);
    }

    protected virtual void Start()
    {
        currentHealth = MaxHealth;

        // Fiziksel kaymayi onlemek icin Drag ekle
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.gravityScale = 0f;
            rb.linearDamping = 10f; // Surtunme (Eski surumlerde .drag, yenilerde .linearDrag)
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        }

        // Tempo görsel efektini otomatik ekle (yoksa)
        if (GetComponent<TempoEnemyEffect>() == null)
            gameObject.AddComponent<TempoEnemyEffect>();

        if (GetComponent<EnemyStateFeedback>() == null)
            gameObject.AddComponent<EnemyStateFeedback>();

        EnsureDefenseController();

        if (GetComponent<EnemySupportBuffReceiver>() == null)
            gameObject.AddComponent<EnemySupportBuffReceiver>();

        supportBuffReceiver = GetComponent<EnemySupportBuffReceiver>();

        startInitialized = true;
        RefreshElitePresentation();

        currentTempoTier = TempoManager.Instance != null ? TempoManager.Instance.CurrentTier : TempoManager.TempoTier.T0;
        OnTempoTierChanged(currentTempoTier);
        SubscribeTempo();
    }

    /// <summary>Son alinan vurusun yonu (vurandan dusmana, oyun duzlemi). Olum efekti ve itme okur.</summary>
    public Vector2 LastHitDirection { get; private set; } = Vector2.right;
    /// <summary>Son vurusu yapan nesne (oyuncu); bilinmiyorsa null.</summary>
    public GameObject LastHitInstigator { get; private set; }

    public EnemyDamageResult TakeDamage(EnemyDamagePayload payload)
    {
        if (payload.hitDirection.sqrMagnitude > 0.0001f)
            LastHitDirection = payload.hitDirection.normalized;
        if (payload.instigator != null)
            LastHitInstigator = payload.instigator;
        hasPendingDamagePayload = true;
        pendingDamagePayload = payload;
        lastDamageResult = EnemyDamageResult.Ignored(payload, CombatClass);

        try
        {
            TakeDamage(payload.healthDamage);
            return lastDamageResult;
        }
        finally
        {
            hasPendingDamagePayload = false;
            pendingDamagePayload = default;
        }
    }

    /// <summary>Su an islenen hasar ikincil mi (TakeSecondaryDamage). Alt siniflar tepki mantigini (blok, kacis, kesinti) bununla atlar.</summary>
    protected bool IsSecondaryDamageActive => hasPendingDamagePayload && pendingDamagePayload.isSecondary;

    /// <summary>Islenen hasarin yuku (yoksa duz saglik hasari yuku). Boss gibi kendi yolunu izleyen siniflar kullanir.</summary>
    protected EnemyDamagePayload CurrentDamagePayload(float damageAmount)
    {
        EnemyDamagePayload payload = hasPendingDamagePayload
            ? pendingDamagePayload
            : EnemyDamagePayload.FromHealthDamage(damageAmount);
        payload.healthDamage = damageAmount;
        return payload;
    }

    public virtual void TakeDamage(float damageAmount)
    {
        bool diedBefore = hasDied;
        EnemyDamageResult result = ResolveIncomingDamage(damageAmount);
        ApplyResolvedDamage(result, !IsSecondaryDamageActive);
        if (!diedBefore && !result.ignored)
            OnHitResolved(result);
        PublishDamageResolved(result, diedBefore);
    }

    /// <summary>
    /// Cozulmus darbeye tepki (F3): yuk (yon, kaynak, gard/denge sonucu) burada okunur. Hasar ve kirilmalar zaten
    /// uygulanmistir; alt siniflar hasari yutmak icin TakeDamage(float)'u ezmek yerine bunu kullanir.
    /// Ikincil hasarda da cagrilir (result.isSecondary bakilmali); olen dusmanda cagrilmaz.
    /// </summary>
    protected virtual void OnHitResolved(EnemyDamageResult result) { }

    /// <summary>
    /// Savunma cozumunden ONCE yukun sekillendirilmesi (yan/arka bolge, zirhli yuzey). Gard ve denge kurallari sonra
    /// EnemyDefenseController'da tek yerden uygulanir.
    /// </summary>
    protected virtual void ShapeIncomingDamage(ref EnemyDamagePayload payload) { }

    /// <summary>
    /// Ikincil hasar: silah kiti, yanki gibi yan etkiler. Saglik/dengesizlik dusurur, hasar sayisi gosterir, oldurebilir ve
    /// OnAnyDamageResolved yayinlar (isSecondary = true); ama dusman tepkisi tetiklemez (Duelist blogu, Dasher kacisi,
    /// Warden on cezasi, Boss gardi/adimi), mevcut saldiri/sersemlemeyi kesmez ve PlayerCombat.OnAttackHit yayinlamaz.
    /// </summary>
    public void TakeSecondaryDamage(float healthDamage, float stabilityDamage = 0f, GameObject source = null)
    {
        if (hasDied)
            return;
        healthDamage = Mathf.Max(0f, healthDamage);
        stabilityDamage = Mathf.Max(0f, stabilityDamage);
        if (healthDamage <= 0f && stabilityDamage <= 0f)
            return;

        EnemyDamagePayload payload = new EnemyDamagePayload
        {
            healthDamage = healthDamage,
            stabilityDamage = stabilityDamage,
            hasExplicitStabilityDamage = true,
            damageSource = EnemyDamageSource.Skill,
            hitDirection = Vector2.zero,
            instigator = source,
            isSecondary = true
        };

        if (source != null)
            LastHitInstigator = source;

        // Ic ice cagrilara karsi onceki durum geri konur.
        bool previousPending = hasPendingDamagePayload;
        EnemyDamagePayload previousPayload = pendingDamagePayload;
        EnemyDamageResult previousResult = lastDamageResult;
        hasPendingDamagePayload = true;
        pendingDamagePayload = payload;
        lastDamageResult = EnemyDamageResult.Ignored(payload, CombatClass);
        try
        {
            TakeDamage(healthDamage);
        }
        finally
        {
            hasPendingDamagePayload = previousPending;
            pendingDamagePayload = previousPayload;
            // Bir vurusun dinleyicisi ayni dusmana ikincil hasar verirse ilk vurusun sonucu ezilmesin.
            if (previousPending)
                lastDamageResult = previousResult;
        }
    }

    /// <summary>Sonucun yuk bayraklarini, dusen cani ve olumu doldurup OnAnyDamageResolved yayinlar.</summary>
    protected void PublishDamageResolved(EnemyDamageResult result, bool diedBefore)
    {
        if (diedBefore)
            return;

        result.isSecondary = result.payload.isSecondary;
        result.isAccent = result.payload.isAccent;
        result.isDashAttack = result.payload.isDashAttack;
        result.isParryCounter = result.payload.isParryCounter;
        result.isFinisher = result.payload.isFinisher;
        result.healthDamageDealt = result.ignored ? 0f : Mathf.Max(0f, result.appliedHealthDamage);
        result.killed = hasDied;

        try
        {
            OnAnyDamageResolved?.Invoke(this, result);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
    }

    protected EnemyDamageResult ResolveIncomingDamage(float damageAmount)
    {
        EnemyDamagePayload payload = hasPendingDamagePayload
            ? pendingDamagePayload
            : EnemyDamagePayload.FromHealthDamage(damageAmount);

        payload.healthDamage = damageAmount;
        if (supportBuffReceiver != null)
            payload.healthDamage = supportBuffReceiver.ModifyIncomingDamage(payload.healthDamage);
        ShapeIncomingDamage(ref payload);

        bool hasAnyDamage = payload.healthDamage > 0f ||
                            (payload.hasExplicitStabilityDamage && payload.stabilityDamage > 0f) ||
                            payload.breaksGuard || payload.stabilityFractionOfMax > 0f;
        if (!hasAnyDamage)
        {
            lastDamageResult = EnemyDamageResult.Ignored(payload, CombatClass);
            return lastDamageResult;
        }

        lastDamageResult = EnsureDefenseController().ResolveDamage(payload);
        OnDamageResolved?.Invoke(lastDamageResult);
        return lastDamageResult;
    }

    protected virtual void ApplyResolvedDamage(EnemyDamageResult result, bool applyDefaultHitStun)
    {
        if (result.ignored)
            return;

        float damageAmount = result.appliedHealthDamage;
        if (damageAmount > 0f)
        {
            currentHealth -= damageAmount;
            OnDamageTaken?.Invoke(damageAmount);
            OnDamageTakenDetailed?.Invoke(this, damageAmount);
            AudioManager.Play(AudioEventId.EnemyHurt, gameObject);
        }

        if (DamagePopupManager.Instance != null && damageAmount > 0f)
        {
             // Hafif varyasyonlu pozisyon (ustuste binmesin diye)
             Vector3 randomOffset = new Vector3(UnityEngine.Random.Range(-0.3f, 0.3f), 0.5f, 0);
             DamagePopupManager.Instance.Create(transform.position + randomOffset, (int)damageAmount, false);
             
             // Vurus Efekti (Hit Particle)
             DamagePopupManager.Instance.CreateHitParticle(transform.position);
        }
        
        // Vurus parlamasi (3D model)
        ModelHitFlash.Flash(gameObject, null, -1f, LastHitDirection);

        if (applyDefaultHitStun && result.shouldInterrupt && !result.didBreak && result.interruptDuration > 0f)
            Stun(result.interruptDuration);

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    public virtual void Stun(float duration)
    {
        if (duration <= 0f) return;

        if (supportBuffReceiver != null)
        {
            if (supportBuffReceiver.TryNegateIncomingStun(duration))
                return;

            duration = supportBuffReceiver.ModifyIncomingStunDuration(duration);
            if (duration <= 0f)
                return;
        }

        // Karar motoru: taahhut edilmis super zirhli hamle kisa sendelemeyi reddedebilir.
        if (!AcceptStun(duration))
            return;

        // Gercek sersemleme saldiriyi bozar: acik tehditler kapanir. Kisa vurus sendelemesi (isabet basina) kimligi korur;
        // saldirisi sersemlemeyle durmayan dusmanlarin gec gelen darbesi temas aninda yeni kimlik alir.
        if (duration >= 0.25f) ExpireOwnThreats();
        AudioManager.Play(AudioEventId.EnemyStun, gameObject);
        OnStunned?.Invoke(duration);
        OnStunnedDetailed?.Invoke(this, duration);

        OnStunApplied(duration);

        float requestedEnd = Time.time + duration;
        if (isStunned && requestedEnd <= stunEndTime)
            return;

        EnemyStunTimer host = EnsureStunHost();
        if (stunRoutine != null)
            host.StopCoroutine(stunRoutine);

        // Uyari burada SILINMEZ: bazi dusmanlarin saldirisi kisa sendelemeyle durmaz (Duelist, Boss, Dasher...);
        // uyari silinip vurus gelirse oyuncu gormeden hasar alir. Saldirisini gercekten kesen siniflar CancelTelegraph cagirir.
        stunEndTime = requestedEnd;
        // Sayac ayri bilesende calisir: alt siniflarin StopAllCoroutines cagrilari onu oldurmez.
        stunRoutine = host.StartCoroutine(StunRoutine(duration));
    }

    /// <summary>Sersemleme kabul edilsin mi (F3 karar motoru: super zirh). Varsayilan evet.</summary>
    protected virtual bool AcceptStun(float duration) => true;

    /// <summary>Sersemleme kabul edildi (destek tamponlarindan sonra, son sure). Karar motoru hamleyi burada keser.</summary>
    protected virtual void OnStunApplied(float duration) { }

    /// <summary>Gard sayaci kirildi (F3). Varsayilan: hicbir sey (gard kirilmasi sendeleme sart kilmaz).</summary>
    public virtual void HandleGuardBroken(EnemyDamageResult result) { }

    /// <summary>Gard sayaci toparlandi.</summary>
    public virtual void HandleGuardRecovered() { }

    /// <summary>
    /// V3 P8 cifte kirilma: gard ve denge birlikte kirildi (EnemyDefenseController). Denge kirikligi zaten openingSeconds'a
    /// uzatildi; karar motoru buyuk acikligi kendi durumuna isler. Varsayilan: hicbir sey.
    /// </summary>
    public virtual void HandleDoubleBreak(float openingSeconds) { }

    /// <summary>
    /// Calisan sersemleme sayacini iptal eder ve dusmani serbest birakir. Kendi durum makinesini
    /// (ornegin parry kesintisi, faz gecisi) baslatan siniflar, eski sayacin daha sonra durumu ezmemesi icin cagirir.
    /// </summary>
    protected void CancelStunTimer()
    {
        if (stunRoutine != null && stunHost != null)
            stunHost.StopCoroutine(stunRoutine);

        stunRoutine = null;
        stunEndTime = 0f;
        isStunned = false;
    }

    private EnemyStunTimer EnsureStunHost()
    {
        if (stunHost == null)
        {
            stunHost = GetComponent<EnemyStunTimer>();
            if (stunHost == null)
                stunHost = gameObject.AddComponent<EnemyStunTimer>();
        }

        return stunHost;
    }

    protected virtual System.Collections.IEnumerator StunRoutine(float duration)
    {
        isStunned = true;

        yield return new WaitForSeconds(duration);

        isStunned = false;
        stunRoutine = null;
    }

    [Header("Effects")]
    [SerializeField] private GameObject deathVFX;
    private LineRenderer perkMarkerLine;
    private static Material perkMarkerMaterial;

    /// <summary>
    /// Ölüm animasyonu için Destroy gecikmesi (saniye).
    /// Animasyonlu düşmanlar Start()'ta bu değeri kendi clip sürelerine göre ayarlar.
    /// 0 = anında yok ol (varsayılan, animasyonsuz düşmanlar için).
    /// </summary>
    protected float deathDelay = 0f;

    /// <summary>
    /// Die() içinde Destroy çağrılmadan hemen önce tetiklenir.
    /// Override'da: death anim trigger, collider disable, velocity sıfırlama vb. yap.
    /// </summary>
    protected virtual void OnDeathAnimationStart() { }

    protected virtual void Die()
    {
        // Olum animasyonu sirasinda gelen ikinci vurus Die'i tekrar calistirmasin:
        // aksi halde RoomManager'a iki olum bildirilir (dalga atlama) ve altin iki kez duser.
        if (hasDied)
            return;
        hasDied = true;
        CancelTelegraph();
        // V3 P5: olen rakibe karsi Clash momentumu silinir (oldurme olgusu olmayan olumler dahil; baska rakibe tasinmaz).
        CombatCore.Momentum?.Forget(ThreatBridge.EntityId(this));
        OnAnyEnemyKilled?.Invoke(this); // hissiyat (GameFeelDirector); oynanis buna bagli degil

        AudioManager.Play(AudioEventId.EnemyDeath, gameObject);
        if (!suppressDeathRewards && RoomManager.Instance != null)
            RoomManager.Instance.OnEnemyDied(gameObject);

        // --- ALTIN DÜŞÜR ---
        // Yogunluk katmani dusman sayisini azalttiysa oda altini kalanlara dagitilmistir (GoldOnDeath).
        int gold = GoldOnDeath;
        if (!suppressDeathRewards && gold > 0 && EconomyManager.Instance != null)
        {
            EconomyManager.Instance.AddRunGold(gold);
        }

        if (!suppressDeathRewards)
        {
            try
            {
                OnEnemyRewardDeath?.Invoke(this);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        // Death VFX
        if (deathVFX != null && !SliceDeathVfx.Replaces(this))
        {
            GameObject vfx = Instantiate(deathVFX, transform.position, Quaternion.identity);
            Destroy(vfx, 3f);
        }

        // Animasyon hook'u tetikle, ardından gecikmeli yok et (deathDelay=0 ise anında)
        OnDeathAnimationStart();
        ShutDownForDeath();
        Destroy(gameObject, deathDelay);
    }

    /// <summary>
    /// Olen dusmani oynanistan tek yerden cikarir: alt sinifin Update'i durur, govde carpismaz, hareket etmez,
    /// saldiri sirasi yeri bosalir ve butun uyari/yay/bag gorselleri kapanir. Alt siniflarin kendi olum
    /// temizligi (OnDeathAnimationStart) bundan once calisir; burasi unutulanlari yakalar.
    /// Nesne deathDelay sonunda yok edilir; o sureye kadar yalnizca 3D model ve olum efekti gorunur.
    /// </summary>
    private void ShutDownForDeath()
    {
        CancelTelegraph();
        CancelStunTimer();
        CombatDirector.ReleaseFor(this);

        foreach (Collider2D col in GetComponentsInChildren<Collider2D>(true))
            col.enabled = false;

        Rigidbody2D body = GetComponent<Rigidbody2D>();
        if (body != null)
        {
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.simulated = false;
        }

        foreach (EnemyBladeSwing swing in GetComponentsInChildren<EnemyBladeSwing>(true))
            swing.Cancel();
        foreach (WeaponArcVisual arc in GetComponentsInChildren<WeaponArcVisual>(true))
        {
            arc.SetVisible(false);
            arc.enabled = false;
        }
        foreach (EnemyAimTelegraph aim in GetComponentsInChildren<EnemyAimTelegraph>(true))
            aim.Hide();
        foreach (EnemyCastCircleTelegraph circle in GetComponentsInChildren<EnemyCastCircleTelegraph>(true))
            circle.Hide();
        foreach (EnemyOverheadMeter meter in GetComponentsInChildren<EnemyOverheadMeter>(true))
            meter.SetVisible(false);
        // Bag, nisan ve isaret cizgileri (SupportLinkVisual, TrapperTetherLink, perk isareti...): hepsi LineRenderer.
        foreach (LineRenderer line in GetComponentsInChildren<LineRenderer>(true))
            line.enabled = false;

        // Alt sinifin Update/FixedUpdate/LateUpdate'i artik calismaz (olu dusman yurumez, saldiri baslatmaz).
        enabled = false;
    }
    public void SetPerkMarker(bool active, Color color)
    {
        if (!active)
        {
            if (perkMarkerLine != null)
                perkMarkerLine.enabled = false;
            return;
        }

        EnsurePerkMarker();
        perkMarkerLine.enabled = true;
        perkMarkerLine.startColor = color;
        perkMarkerLine.endColor = color;
    }

    private void EnsurePerkMarker()
    {
        if (perkMarkerLine != null) return;

        GameObject markerObj = new GameObject("PerkMarker");
        markerObj.transform.SetParent(transform, false);
        markerObj.transform.localPosition = new Vector3(0f, 1.1f, 0f);

        perkMarkerLine = markerObj.AddComponent<LineRenderer>();
        perkMarkerLine.useWorldSpace = false;
        perkMarkerLine.loop = true;
        perkMarkerLine.positionCount = 20;
        perkMarkerLine.widthMultiplier = 0.04f;
        perkMarkerLine.numCapVertices = 4;
        perkMarkerLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        perkMarkerLine.receiveShadows = false;
        perkMarkerLine.textureMode = LineTextureMode.Stretch;
        perkMarkerLine.alignment = LineAlignment.TransformZ;
        perkMarkerLine.sortingOrder = 100;

        if (perkMarkerMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
                perkMarkerMaterial = new Material(shader);
        }

        if (perkMarkerMaterial != null)
            perkMarkerLine.material = perkMarkerMaterial;

        float radius = 0.12f;
        for (int i = 0; i < perkMarkerLine.positionCount; i++)
        {
            float t = (i / (float)perkMarkerLine.positionCount) * Mathf.PI * 2f;
            perkMarkerLine.SetPosition(i, new Vector3(Mathf.Cos(t) * radius, Mathf.Sin(t) * radius, 0f));
        }
    }

    public void SetSuppressDeathRewards(bool suppress)
    {
        suppressDeathRewards = suppress;
    }

    public void SetDefenseGuarding(bool active)
    {
        EnsureDefenseController().SetGuarding(active);
    }

    public void SetDefenseArmorActive(bool active)
    {
        EnsureDefenseController().SetArmorActive(active);
    }

    public virtual Vector2 GetDefenseForward()
    {
        return transform.localScale.x >= 0f ? Vector2.right : Vector2.left;
    }

    public virtual void HandleDefenseBrokenStarted(EnemyDamageResult result)
    {
        if (result.interruptDuration > 0f)
            Stun(result.interruptDuration);
    }

    public virtual void HandleDefenseBrokenEnded(EnemyDamageResult result)
    {
    }

    protected virtual void OnTempoTierChanged(TempoManager.TempoTier tier) { }

    private void SubscribeTempo()
    {
        if (tempoSubscribed || TempoManager.Instance == null)
            return;

        TempoManager.Instance.OnTierChanged += HandleTempoTierChanged;
        tempoSubscribed = true;
    }

    private void UnsubscribeTempo()
    {
        if (!tempoSubscribed || TempoManager.Instance == null)
            return;

        TempoManager.Instance.OnTierChanged -= HandleTempoTierChanged;
        tempoSubscribed = false;
    }

    private void HandleTempoTierChanged(TempoManager.TempoTier tier)
    {
        currentTempoTier = tier;
        OnTempoTierChanged(tier);
    }

    public float GetSupportMoveSpeedMultiplier()
    {
        return supportBuffReceiver != null ? supportBuffReceiver.MoveSpeedMultiplier : 1f;
    }

    public float GetSupportAttackSpeedMultiplier()
    {
        return supportBuffReceiver != null ? supportBuffReceiver.AttackSpeedMultiplier : 1f;
    }

    public EnemySupportBuffReceiver GetSupportBuffReceiver()
    {
        return supportBuffReceiver;
    }

    public void ApplyEliteProfile(EliteProfileSO profile)
    {
        float oldMaxHealth = MaxHealth;
        eliteProfile = profile;
        isElite = eliteProfile != null;

        if (startInitialized)
        {
            float healthRatio = oldMaxHealth > 0f ? currentHealth / oldMaxHealth : 1f;
            currentHealth = Mathf.Clamp01(healthRatio) * MaxHealth;
            RefreshElitePresentation();
            if (defenseController != null)
                defenseController.RefreshFromOwnerData(false);
        }
    }

    public void ClearEliteProfile()
    {
        ApplyEliteProfile(null);
    }

    protected bool HasEliteMechanic(EliteMechanicType mechanicType)
    {
        return IsElite && eliteProfile != null && eliteProfile.HasMechanic(mechanicType);
    }

    protected float GetEffectiveMaxHealth(float baseHealth)
    {
        return baseHealth * GetEliteHealthMultiplier() * encounterHealthMultiplier * densityHealthMultiplier;
    }

    protected float GetEffectiveDamage(float baseDamage)
    {
        return baseDamage * GetEliteDamageMultiplier() * encounterDamageMultiplier * densityDamageMultiplier;
    }

    public float GetEffectiveContactDamage(float fallbackDamage)
    {
        return GetEffectiveDamageFromData(fallbackDamage);
    }

    protected float GetEffectiveDamageFromData(float fallbackDamage)
    {
        float baseDamage = enemyData != null ? enemyData.damage : fallbackDamage;
        return GetEffectiveDamage(baseDamage);
    }

    /// <summary>Konumlanma (yurume, kosma, yer degistirme) hizi: perk yavaslatmasi dahil.</summary>
    protected float GetEffectiveMoveSpeed(float baseMoveSpeed)
    {
        return EnemyMoveSpeedRules.Positioning(baseMoveSpeed, MoveSpeedMultiplierWithoutSlow(),
            Time.time < externalSlowUntil, externalSlowMultiplier);
    }

    /// <summary>
    /// Saldiri hareketi (hucum, hamle, atilma) hizi: TAAHHUT aninda bir kez okunup saklanir; perk yavaslatmasi uygulanmaz
    /// (inceleme 3, madde 9).
    /// </summary>
    protected float GetCommittedAttackMoveSpeed(float baseMoveSpeed)
    {
        return EnemyMoveSpeedRules.AttackCommit(baseMoveSpeed, MoveSpeedMultiplierWithoutSlow());
    }

    private float MoveSpeedMultiplierWithoutSlow()
    {
        return GetEliteMoveSpeedMultiplier() * encounterMoveSpeedMultiplier * GetSupportMoveSpeedMultiplier()
            * CombatRules.MoveSpeedMultiplier(this); // genel savas kurallari: baski
    }

    private float externalSlowMultiplier = 1f;
    private float externalSlowUntil = -1f;

    /// <summary>
    /// Kisa dis hareket yavaslatmasi (perk ikincil etkisi). Yalniz yurume/kosma hizini olcekler; saldiri hazirligi,
    /// vurus zamanlamasi ve taahhut edilmis saldiri hareketi (GetCommittedAttackMoveSpeed) degismez. Ust uste binmez: suren yavaslatma bitmeden yenisi kabul edilmez. Uygulandiysa true.
    /// </summary>
    public bool TryApplyMoveSlow(float multiplier, float seconds)
    {
        if (hasDied || seconds <= 0f || Time.time < externalSlowUntil) return false;
        externalSlowMultiplier = Mathf.Clamp(multiplier, 0.4f, 1f);
        externalSlowUntil = Time.time + Mathf.Min(seconds, 3f);
        return true;
    }

    protected float GetEffectiveMoveSpeedFromData(float fallbackMoveSpeed)
    {
        float baseMoveSpeed = enemyData != null ? enemyData.moveSpeed : fallbackMoveSpeed;
        return GetEffectiveMoveSpeed(baseMoveSpeed);
    }

    protected float GetEffectiveCooldownDuration(float baseDuration)
    {
        return baseDuration * GetEliteCooldownMultiplier() * encounterCooldownMultiplier
            * CombatRules.CooldownMultiplier(this); // genel savas kurallari: baski (uyari surelerine dokunmaz)
    }

    public void SetEncounterCombatModifiers(MiniBossCombatModifierData modifiers)
    {
        float oldMaxHealth = MaxHealth;
        encounterHealthMultiplier = Mathf.Max(0.01f, modifiers != null ? modifiers.healthMultiplier : 1f);
        encounterDamageMultiplier = Mathf.Max(0.01f, modifiers != null ? modifiers.damageMultiplier : 1f);
        encounterCooldownMultiplier = Mathf.Max(0.01f, modifiers != null ? modifiers.cooldownMultiplier : 1f);
        encounterMoveSpeedMultiplier = Mathf.Max(0.01f, modifiers != null ? modifiers.moveSpeedMultiplier : 1f);

        if (!startInitialized)
            return;

        float healthRatio = oldMaxHealth > 0f ? currentHealth / oldMaxHealth : 1f;
        currentHealth = Mathf.Clamp01(healthRatio) * MaxHealth;
        if (defenseController != null)
            defenseController.RefreshFromOwnerData(false);
    }

    protected void PlayEliteCue(Vector3 worldPosition, bool spawnVfx = true, bool playAudio = true)
    {
        if (!IsElite || eliteProfile == null)
            return;

        if (spawnVfx && eliteProfile.eliteVfxPrefab != null)
        {
            GameObject vfx = Instantiate(eliteProfile.eliteVfxPrefab, worldPosition, Quaternion.identity);
            Destroy(vfx, 3f);
        }

        if (playAudio && eliteProfile.eliteAudioEvent != AudioEventId.None)
            AudioManager.Play(eliteProfile.eliteAudioEvent, gameObject, worldPosition);
    }

    private float GetEliteHealthMultiplier()
    {
        return IsElite ? Mathf.Max(0.01f, eliteProfile.healthMultiplier) : 1f;
    }

    private float GetEliteDamageMultiplier()
    {
        return IsElite ? Mathf.Max(0.01f, eliteProfile.damageMultiplier) : 1f;
    }

    private float GetEliteCooldownMultiplier()
    {
        return IsElite ? Mathf.Max(0.01f, eliteProfile.cooldownMultiplier) : 1f;
    }

    private float GetEliteMoveSpeedMultiplier()
    {
        return IsElite ? Mathf.Max(0.01f, eliteProfile.moveSpeedMultiplier) : 1f;
    }

    private void RefreshElitePresentation()
    {
        if (IsElite && eliteProfile != null)
        {
            SetPerkMarker(true, eliteProfile.eliteCueColor);
            return;
        }

        SetPerkMarker(false, Color.clear);
    }

    protected EnemyDefenseController EnsureDefenseController()
    {
        if (defenseController != null)
            return defenseController;

        defenseController = GetComponent<EnemyDefenseController>();
        if (defenseController == null)
            defenseController = gameObject.AddComponent<EnemyDefenseController>();

        defenseController.Initialize(this);
        return defenseController;
    }

    private EnemyCombatClass ResolveCombatClass()
    {
        if (this is EnemyBoss || (enemyData != null && enemyData.combatClass == EnemyCombatClass.Boss))
            return EnemyCombatClass.Boss;

        if (enemyData != null && enemyData.combatClass == EnemyCombatClass.MiniBoss)
            return EnemyCombatClass.MiniBoss;

        if (IsElite)
            return EnemyCombatClass.Elite;

        return enemyData != null ? enemyData.combatClass : EnemyCombatClass.Normal;
    }

    private EnemyAttackTelegraph attackTelegraph;

    /// <summary>Saldiri uyarisi bileseni (ilk kullanimda eklenir).</summary>
    protected EnemyAttackTelegraph Telegraph
    {
        get
        {
            if (attackTelegraph == null)
            {
                attackTelegraph = GetComponent<EnemyAttackTelegraph>();
                if (attackTelegraph == null)
                    attackTelegraph = gameObject.AddComponent<EnemyAttackTelegraph>();
            }
            return attackTelegraph;
        }
    }

    /// <summary>
    /// Oyuncuya saldirinin ne zaman (ve yakin dovuste nereye) gelecegini gosterir.
    /// reach/arc verilirse yerde dolan bir yay cizilir.
    /// </summary>
    /// <param name="motion">Saldirinin hareket sekli. Auto: agirsa yukaridan, degilse sirayla sag-sol.</param>
    /// <param name="attackId">Saldirinin kisa kimligi (animasyon/carpisma tablosunda ozel eslesme icin).</param>
    protected void TelegraphAttack(float secondsUntilHit, Vector2 aim = default, float reach = 0f, float arcDegrees = 0f, bool heavy = false,
        AttackMotion motion = AttackMotion.Auto, string attackId = null)
    {
        TelegraphCore(secondsUntilHit, aim, reach, arcDegrees, heavy, motion, attackId, null);
    }

    /// <summary>
    /// Hamle verisiyle uyari (F3 karar motoru): tehdit hamlenin savunma uyumlulugunu (parry/carpisma/kacinma, carpisma gucu,
    /// agirlik) tasir; uyari ve animasyon esitlemesi TelegraphAttack ile aynidir. Sure cagiranda adil tabanla verilmistir.
    /// </summary>
    protected void TelegraphMove(AttackDefinition move, float secondsUntilHit, Vector2 aim, float reach, float arcDegrees)
    {
        if (move == null) return;
        // V3 P6 uyari dili (tasarim 6.3): kizil isaret savusturulamaz/alan saldirisinindir; agir ama parry'lenen hamle
        // (Berserker zinciri, Warden agir kesik) belirgin hazirlikla okunur, kizil isaretle karismaz.
        bool redMark = !move.parryable || move.weight == ThreatWeight.Area;
        TelegraphCore(secondsUntilHit, aim, reach, arcDegrees, redMark, (AttackMotion)move.motionIndex, move.id, move);
    }

    /// <summary>
    /// Mermili hamlenin uyarisi (boss mermi halkasi, yelpaze; inceleme 5, madde 4): uyari ve animasyon esitlemesi TelegraphMove
    /// ile aynidir ve hazirlikta TEK hamle kaydi acilir (hamle kimligi, kok ve hamle verisinin savunma kurallari). Ateslenen
    /// her mermi kendi kimligini bu kayittan turetir (ThreatBridge.IssueVolleyProjectile): ayni kok, parry ancak hamle izin
    /// veriyorsa. Hamle kaydi atesleme aninda kapanir (temasi mermiler tasir); kesilen hamlede hic mermi cikmaz.
    /// </summary>
    protected void TelegraphProjectileMove(AttackDefinition move, float secondsUntilHit, Vector2 aim, float reach, float arcDegrees)
    {
        if (move == null) return;
        TelegraphCore(secondsUntilHit, aim, reach, arcDegrees, move.IsHeavy, (AttackMotion)move.motionIndex, move.id, move, true);
    }

    /// <summary>
    /// Kesilen saldirinin takas icin ertelenmis darbeleri birakilir (inceleme 5, madde 2): saldirinin kimligi ve o kimligin tek
    /// yedegi. Darbe hic uygulanmaz; "vurusum indi" tepkisi de gelmez.
    /// </summary>
    protected void DropDeferredHitsOfCurrentAttack()
    {
        if (CurrentThreatId > 0) ThreatBridge.DropDeferred(this, CurrentThreatId);
        if (replacedThreatId > 0 && replacedThreatId == CurrentThreatId && replacementThreatId > 0)
            ThreatBridge.DropDeferred(this, replacementThreatId);
    }

    private void TelegraphCore(float secondsUntilHit, Vector2 aim, float reach, float arcDegrees, bool heavy,
        AttackMotion motion, string attackId, AttackDefinition move, bool issueThreat = true)
    {
        if (hasDied) return;
        CurrentAttackMotion = AttackMotionUtility.Resolve(motion, heavy, ref attackMotionAlternate);
        CurrentAttackId = attackId ?? string.Empty;
        // Tehdit kimligi: uyari ani verilir, savurus ve temas bunu tasir. Agir (kizil) uyari parry'lenemez.
        if (issueThreat)
        {
            CurrentThreatId = move != null
                ? ThreatBridge.IssueMove(this, move, secondsUntilHit, CurrentAttackMotion)
                : ThreatBridge.IssueMelee(this, secondsUntilHit, heavy, CurrentAttackMotion, CurrentAttackId);
            // Uyarinin alani tehdide yazilir: son an kacinmasinin uzamsal iska yolu oyuncunun gercekten alanda olup olmadigina bakar.
            ThreatBridge.SetArea(CurrentThreatId, aim, reach, arcDegrees);
        }
        else
        {
            CurrentThreatId = 0; // mermiler kendi tehditlerini tasir
        }
        threatClaimedBySwing = false;
        Telegraph.Warn(secondsUntilHit, aim, reach, arcDegrees, 0.25f, heavy);
        OnAttackTelegraphed?.Invoke(secondsUntilHit);
        OnAttackTelegraphedDetailed?.Invoke(new EnemyAttackInfo
        {
            source = this,
            secondsUntilHit = secondsUntilHit,
            aim = aim,
            reach = reach,
            arcDegrees = arcDegrees,
            heavy = heavy,
            motion = CurrentAttackMotion,
            attackId = CurrentAttackId
        });
    }

    /// <summary>Guncel tehdidin savunma uyumlulugunu hamle verisiyle gunceller (uyumsuz eski yollar: boss hamleleri).</summary>
    protected void ApplyMoveCompatibility(AttackDefinition move)
    {
        ThreatBridge.ApplyDefinition(CurrentThreatId, move);
    }

    protected void CancelTelegraph()
    {
        ExpireOwnThreats();
        if (attackTelegraph != null) attackTelegraph.Cancel();
    }

    protected void EmitCombatAction(EnemyCombatActionType actionType, float weight = 1f)
    {
        // Suresi ayrica bildirilmeyen saldirilar icin kisa bas ustu uyari.
        if (actionType != EnemyCombatActionType.Summon && !hasDied)
            Telegraph.WarnFallback();

        OnEnemyCombatAction?.Invoke(new EnemyCombatActionEvent
        {
            source = this,
            actionType = actionType,
            weight = Mathf.Max(0f, weight),
            time = Time.time,
            worldPosition = transform.position
        });
    }

    private static void RegisterActiveEnemy(EnemyBase enemy)
    {
        if (enemy == null || activeEnemies.Contains(enemy))
            return;

        activeEnemies.Add(enemy);
    }

    private static void UnregisterActiveEnemy(EnemyBase enemy)
    {
        if (enemy == null)
            return;

        activeEnemies.Remove(enemy);
    }

    protected float ResolveAnimatorClipLength(string[] clipNameTokens, float fallback)
    {
        Animator targetAnimator = GetComponentInChildren<Animator>(true);
        RuntimeAnimatorController controller = targetAnimator != null ? targetAnimator.runtimeAnimatorController : null;
        if (controller == null || clipNameTokens == null || clipNameTokens.Length == 0)
            return fallback;

        float bestLength = 0f;
        AnimationClip[] clips = controller.animationClips;
        for (int i = 0; i < clips.Length; i++)
        {
            AnimationClip clip = clips[i];
            if (clip == null || string.IsNullOrEmpty(clip.name))
                continue;

            for (int j = 0; j < clipNameTokens.Length; j++)
            {
                string token = clipNameTokens[j];
                if (string.IsNullOrEmpty(token))
                    continue;

                if (clip.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    bestLength = Mathf.Max(bestLength, clip.length);
                    break;
                }
            }
        }

        return bestLength > 0.01f ? bestLength : fallback;
    }

    /// <summary>Olum animasyonu bitene kadar bekleme: 3D modelin Animator'undaki olum klibinin suresi, yoksa fallback.</summary>
    protected float ResolveDeathAnimationDelay(float fallback)
    {
        return ResolveAnimatorClipLength(new[] { "Death", "Die" }, fallback);
    }

    private int facingSign = 1;

    /// <summary>
    /// Dusmanin yatay bakis yonu (sag ya da sol). Arkadan/yandan vurus gibi oynanis kurallari bunu okur.
    /// Eskiden govde sprite'inin flipX degerinden okunuyordu; artik dogrudan durum olarak tutulur.
    /// </summary>
    public Vector2 FacingDirection
    {
        get
        {
            int sign = facingSign;
            if (transform.lossyScale.x < 0f) sign = -sign;
            return sign < 0 ? Vector2.left : Vector2.right;
        }
    }

    /// <summary>Bakis yonunu hedefin X konumuna gore gunceller (kucuk farklarda ve hizli donuslerde titremez).</summary>
    protected void UpdateFacing(float targetX)
    {
        facingSign = ResolveFacingSign(targetX, facingSign);
    }

    protected void UpdateScaleFacing(float targetX)
    {
        int currentVisualSign = transform.localScale.x >= 0f ? 1 : -1;
        int resolvedSign = ResolveFacingSign(targetX, currentVisualSign);

        Vector3 scale = transform.localScale;
        scale.x = Mathf.Abs(scale.x) * resolvedSign;
        transform.localScale = scale;
    }

    private int ResolveFacingSign(float targetX, int currentVisualSign)
    {
        EnsureFacingStateInitialized(currentVisualSign);

        float deltaX = targetX - transform.position.x;
        if (Mathf.Abs(deltaX) <= Mathf.Max(0f, facingHorizontalDeadzone))
            return currentFacingSign;

        int targetSign = deltaX < 0f ? -1 : 1;
        if (targetSign != pendingFacingSign)
        {
            pendingFacingSign = targetSign;
            facingTurnCommitTime = Time.time + Mathf.Max(0f, facingTurnDelay);
        }

        if (Time.time >= facingTurnCommitTime)
            currentFacingSign = pendingFacingSign;

        return currentFacingSign;
    }

    private void EnsureFacingStateInitialized(int currentVisualSign)
    {
        if (facingStateInitialized)
            return;

        currentFacingSign = currentVisualSign >= 0 ? 1 : -1;
        pendingFacingSign = currentFacingSign;
        facingTurnCommitTime = Time.time;
        facingStateInitialized = true;
    }
}
