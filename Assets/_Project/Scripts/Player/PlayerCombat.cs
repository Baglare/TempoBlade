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
    // Girdi tamponu artik eylem cozucusundedir (CombatCore.Actions, ActionRules.inputBufferSeconds).
    [Tooltip("Nisan miknatisi: saldiri yonu en yakin dusmana en cok bu kadar derece cevrilir. 0 = kapali.")]
    public float aimAssistDegrees = 20f;
    [Tooltip("Miknatisin dusman aradigi koni, silah yayinin iki yanina eklenen derece.")]
    public float aimAssistExtraCone = 20f;
    [Tooltip("Hedef erisimin en cok bu kadar disindaysa saldiri kisa bir adimla baslar (oyun birimi). 0 = kapali.")]
    public float attackStepMaxDistance = 0.9f;
    [Tooltip("Ilk iska komboyu sifirlamaz; art arda ikinci iska sifirlar.")]
    public bool forgiveFirstWhiff = true;
    [Tooltip("T0 kademesinde iska cezasinin carpani (dusuk tempoda iska oyuncuyu ezmesin).")]
    public float whiffPenaltyScaleAtT0 = 0.4f;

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
    public float attackActionLockDuration = 0.18f;
    public bool actionFacingDuringAttack = true;

    [Header("Upgrade Config")]
    [Tooltip("Hub yukseltme config'i - bonus can/hasar hesaplamak icin gerekli")]

    [Header("Death")]
    public float deathTargetLossDelay = 0.7f;

    private float attackLockedUntil;
    private float nextDamageTime;
    private bool isSwinging;
    private float swingEndTime;
    private float attackActionEndTime;
    private bool wasAttackActionActive;
    private bool finisherDamageImmune;
    private bool finisherActive;
    private Coroutine deathRoutine;

    // Perk etkileri PerkStats / PerkHooks uzerinden gelir (Progression/SkillTree/Runtime); eski perk denetcileri emekli.
    private CombatTelemetryHub _telemetry;
    private bool clashedThisSwing; // kilic carpismasi bu savurusu bitirdi: bos savurma (whiff) sayilmaz
    // Karsilik Gucu'nu en son besleyen savunma (UI geri bildirimi icin).
    private CounterFeedbackSource counterSource = CounterFeedbackSource.Parry;

    // Gelen tehdit hasari (ThreatBridge.ApplyHit -> TakeThreatDamage): Kanli Kabul ve hasar olgusu okur.
    private int incomingThreatId;
    private bool incomingBloodFirst;
    private long finisherRoot;

    /// <summary>
    /// Bir saldirinin calisma kaydi: eylem cozucusundeki sira numarasi, adim, evre ilerlemesi, tuketilen Karsilik Gucu ve
    /// olgu koku. Hazirlik/etkin/toparlanma zamanlamasi CombatCore.Actions.Hand zaman cizgisindedir.
    /// </summary>
    private sealed class AttackRun
    {
        public int serial;
        public ComboStepData step;
        public WeaponResolvedStats stats;
        public float formStepBonus;
        public SwingRecord swing;
        public bool isLastStep;
        public int hitsDone;
        public int hitsPlanned;
        public float counterMult = 1f;
        /// <summary>V3 P5: tuketilen Karsilik Gucu'nun kaynak bilesimi ve isabete etkisi (taahhutte yazilir).</summary>
        public CounterSpend counterSpend = CounterSpend.None;
        public CounterEffect counterEffect = new CounterEffect { stabilityMult = 1f, guardPressureMult = 1f };
        /// <summary>V3 P5: Dash payinin acikligi bu saldirida kullanildi (ilk isabet alan rakipte bir kez).</summary>
        public bool openingUsed;
        /// <summary>
        /// V3 taahhut (tasarim 5): Hazirlik bitti, yon ve yurume kilitlendi. AttackStarted olgusu ve Karsilik Gucu tuketimi bu
        /// anda; taahhutten once biten saldiri AttackCancelled yayimlar (ödül, Es ya da tuketim yok).
        /// </summary>
        public bool committed;
        /// <summary>V3 P6: taahhut ani (Time.time; dusmanin savunma durusu bu andan once gorunur olmalidir).</summary>
        public float committedAt = float.NegativeInfinity;
        /// <summary>Saldiri yurumesi (taahhutte uygulanir): adim / hucum adimi / atilma vurusu profili.</summary>
        public AttackStepProfile stepProfile;
        /// <summary>Miknatis yurume mesafesini sinir icinde duzeltebilir (atilma vurusunda kapali).</summary>
        public bool assistStep;
        /// <summary>Dash+saldiri: taahhutte Dash'in kalan hareketi hucum adimina devreder.</summary>
        public bool dashAttack;
        /// <summary>Hazirlikta en buyuk donus hizi (derece/sn).</summary>
        public float prepTurnDegreesPerSecond;
        public bool counterFeedbackShown;
        public long rootId;
        public bool heavy;
        public bool light;
        public bool sequenceClosed;
        /// <summary>Saldiri sendeleme/olum/infazla kesildi: acik savurus kapatildi, temaslar hasar ve olgu uretmez.</summary>
        public bool cancelled;
        /// <summary>Saldiri ritim araliginda baslatildi; RhythmHit olgusu ilk gercek isabette (hedef koken) yayimlanir.</summary>
        public bool rhythmHit;
        /// <summary>Insan: saldiri ritim icin erken basildi ("ERKEN"); RhythmMissed yalniz ilk gercek isabette yayimlanir.</summary>
        public bool rhythmEarly;
        /// <summary>Bu saldiri surerken Iblis zinciri dusman darbesiyle koptu: kapanista kombo penceresi acilmaz.</summary>
        public bool chainBroken;
        /// <summary>Perk'lerin saldiri basinda verdigi hasar carpani (PerkHooks.ModifyAttack).</summary>
        public float perkDamageMult = 1f;
        /// <summary>Perk'lerin saldiri basinda verdigi erisim eki (PerkHooks.ModifyAttack reachAdd).</summary>
        public float perkReachAdd;
        /// <summary>Iblis zincir turu: bu saldiri turun son adimi ve gercek bir dusmana isabet etti.</summary>
        public EnemyBase lastRealTarget;
        public readonly HashSet<int> damagedEnemies = new HashSet<int>();
        /// <summary>Vurgunun Tempo kazanci ve kaynagi (saldiri basina bir kez, ilk gercek isabette).</summary>
        public float accentTempo;
        public bool accentTempoPending;
        /// <summary>Vurgu perk urunu (C07 alternatif dizisi / C08 affi): Tempo payi ikincil (inceleme 4, madde 5).</summary>
        public bool accentTempoSecondary;
    }

    private AttackRun currentRun;
    private WeaponKitController kitController;
    // Acik BladeSweep'i baslatan saldiri: kesilme o saldirinin savurusunu kapatir, temaslar bu saldiriyla dogrulanir.
    private AttackRun sweepRun;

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
    private bool activeAccentPerkSourced;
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
        public bool clashed;       // savurus bir kilic carpismasina girdi (iska sayilmaz)
        public bool defendedByEnemy; // V3 P4: dusman blokladi / Parry'ledi (iska sayilmaz; AttackWhiffed yok)
        public bool swung;         // en az bir savurus gercekten cikti (hazirlikta kesilen saldiri iska degildir)
        public long rootId;        // saldirinin olgu koku
    }

    private int attackIdCounter;
    private SwingRecord currentSwing; // en son baslayan saldiri
    private readonly List<SwingRecord> liveSwings = new List<SwingRecord>();
    private readonly List<System.Func<float, float>> incomingDamageModifiers = new List<System.Func<float, float>>();
    private readonly List<System.Func<float>> incomingDamageReductions = new List<System.Func<float>>();
    private readonly List<float> incomingReductionScratch = new List<float>(4);

    /// <summary>
    /// Bir sonraki saldirinin yasal olacagi en erken an (Time.time cinsinden): eylem cozucusunun toparlanma penceresi.
    /// Olcu "Es" olcumu buradan baslar (zorunlu toparlanma Es sayilmaz).
    /// </summary>
    public float NextAttackReadyTime => CombatCore.Actions.EarliestLegal(ActionKind.Attack, CombatCore.Now);
    /// <summary>Infaz baslarken konulan kisa saldiri kilidi (eylem kapisi okur).</summary>
    public float AttackLockedUntil => attackLockedUntil;
    /// <summary>Infaz calisiyor (eylem kapisi butun eylemleri kilitler).</summary>
    public bool IsFinisherExecuting => finisherController != null && finisherController.IsExecuting;
    /// <summary>Su anki saldirinin olgu koku (yoksa 0).</summary>
    public long CurrentAttackRoot => currentRun != null ? currentRun.rootId : 0;
    /// <summary>Su anki saldiri normal zincirin son adimi mi (kapanis vurusu).</summary>
    public bool CurrentAttackIsChainFinisher => currentRun != null && currentRun.isLastStep;
    /// <summary>Gelen hasarin tehdit kimligi (TakeThreatDamage sirasinda; yoksa 0).</summary>
    public int IncomingThreatId => incomingThreatId;
    /// <summary>Kusanilan silah (yoksa null).</summary>
    public WeaponSO EquippedWeapon => currentWeapon;
    /// <summary>Kusanilan silahin nadirligi (kayitli deger, yoksa seviyeden turetilir).</summary>
    public WeaponRarity CurrentWeaponRarity => currentWeapon != null ? WeaponProgressionService.GetWeaponRarity(currentWeapon.weaponName) : WeaponRarity.Normal;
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

        currentHealth = maxHealth;

        if (RunManager.Instance != null && RunManager.Instance.roomsCleared > 0)
            RunManager.Instance.LoadPlayerState(this, TempoManager.Instance);

        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        _telemetry = CombatTelemetryHub.EnsureFor(gameObject);
        formController = HeroFormController.EnsureFor(gameObject);
        olcuTracker = ComboPatternTracker.EnsureFor(gameObject);
        PulseRingController.EnsureFor(gameObject);
        WeaponKitController.EnsureFor(gameObject);
        PlayerActionDriver.EnsureFor(gameObject);
        PerkAbilityKeys.EnsureFor(gameObject);
        // Skill tree: aktif perk davranislari bu oyuncuya baglanir (yonetici yoksa kurulur; sahne kurulumu yok).
        SkillTreeManager.EnsureInstance();
        PerkHooks.BindPlayer(gameObject);
    }

    private void OnDestroy()
    {
        // Infaz surerken oyuncu yok edilirse (sahne gecisi) Tempo baskilamasi sizmasin: ayni kapanis yolu.
        finisherController?.Cancel();
        PerkHooks.UnbindPlayer(gameObject);
    }

    private void OnEnable()
    {
        CombatCore.AddFactListener(HandleFact);
    }

    /// <summary>Karsilik Gucu: gercek, birincil savunma olgulari birikimi besler (her tehdit bir kez).</summary>
    private void HandleFact(CombatFact fact)
    {
        if (!fact.IsPrimary || !CombatFact.IsDefenseSuccess(fact.kind)) return;
        // V3 Kanli Kabul: kazanc donusen hasardan (CounterPower.GainOf(fact)); digerleri turun duz kazanci.
        if (CombatCore.Counter.AddDefense(fact, PerkHooks.CounterGainMult(fact)) <= 0f) return;
        switch (fact.kind)
        {
            case CombatFactKind.Dodge:
            case CombatFactKind.LastMomentDodge: counterSource = CounterFeedbackSource.Dash; break;
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm:
            case CombatFactKind.ClashEven: counterSource = CounterFeedbackSource.Clash; break;
            default: counterSource = CounterFeedbackSource.Parry; break;
        }
    }

    /// <summary>Forma ozel ek vuruslarin (riposte, dash temasi, infaz patlamasi) temel hasari: silah x kalici yukseltme x tempo.</summary>
    public float GetFormBaseHitDamage()
    {
        float tempo = TempoManager.Instance != null ? TempoManager.Instance.GetDamageMultiplier() : 1f;
        return GetEffectiveDamage() * damageMultiplier * tempo;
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
        // Saldiri suresince yon saldirinindir: Hazirlikta fareye sinirli hizla doner, taahhutten sonra kilitli kalir
        // (miknatisla duzeltilmis yon fare oynasa da bozulmasin).
        if (Time.time < lockedAttackAimUntil)
        {
            SteerPrepAim(aimDir, Time.deltaTime);
            aimDir = lockedAttackAim;
        }

        if (attackPoint != null && Camera.main != null && UnityEngine.InputSystem.Mouse.current != null)
        {
            UpdateAttackPointTransform(aimDir);
        }

        currentAimDir = aimDir;

        // Saldiri evreleri: coklu vurusun sonraki darbeleri ve atilma vurusunun atilmasi zaman cizgisinden.
        UpdateAttackRun();

        // Etkin evrede tampona alinan infaz istegi: ilk yasal anda (kilitler hala aciksa) calisir.
        if (finisherController != null && finisherController.HasPendingRequest)
        {
            if (CanAcceptCombatInput()) finisherController.TickPending();
            else finisherController.ClearPending();
        }

        if (isSwinging && Time.time >= swingEndTime)
            isSwinging = false;

        parrySystem ??= GetComponent<ParrySystem>();
        bool isParrying = parrySystem != null && parrySystem.IsParryActive;
        if (isParrying)
            aimDir = parrySystem.CurrentParryDirection;
        // V3 yonlu Gard / Kanli Durus: gorunen savunma yayi tutulan yonu ve gercek sektoru gosterir.
        PlayerActionDriver guardDriver = PlayerActionDriver.EnsureFor(gameObject);
        bool isGuarding = !isParrying && guardDriver != null && guardDriver.IsGuarding;
        if (isGuarding)
            aimDir = guardDriver.GuardAim;

        bool isAttackActive = IsAttackActionActive;

        if (weaponArcVisual != null)
        {
            float attackOffset = currentWeapon != null ? GetResolvedWeaponStats().attackOffset : 1.0f;
            // Perk erisim eki (Yirtici Uzuvlar vb.) suren saldirinin hasar yayina eklenir; gorunen yay da ayni eki tasir.
            float perkReach = currentRun != null && !currentRun.cancelled ? currentRun.perkReachAdd : 0f;
            weaponArcVisual.range = GetEffectiveRange() + attackOffset + perkReach;
            // Gorunen yay, vurus tespitinin kullandigi yayla ayni olsun.
            weaponArcVisual.arcAngle = GetAttackArcDegrees();

            float overrideAngle = -1f;
            if (isParrying)
                overrideAngle = parrySystem.IsOmniProjectileDeflectActive ? 360f : parrySystem.CurrentHalfAngle * 2f;
            else if (isGuarding)
                overrideAngle = guardDriver.GuardHalfAngle * 2f;
            bool isPerfectWindow = isParrying && parrySystem.IsPerfectWindowActive;
            weaponArcVisual.UpdateVisuals(
                transform.position,
                aimDir,
                isAttackActive,
                isParrying || isGuarding,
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

    /// <summary>Silahin kombo adimlari: varliktakiler, bos ise silah turunun kod varsayilani (tek vurus yolu yoktur).</summary>
    public ComboStepData[] GetComboSteps()
    {
        ComboStepData[] steps = currentWeapon != null ? currentWeapon.comboSteps : null;
        if (steps != null && steps.Length > 0)
            return steps;
        return WeaponComboDefaults.For(WeaponArchetypeDefaults.ResolveWeaponType(currentWeapon));
    }

    private int ComboLength => GetComboSteps().Length;

    /// <summary>
    /// Kabul edilmis saldiri karari: adimdan evre surelerini kurar ve zaman cizgisini baslatir.
    /// Hazirlik = adim hazirligi x silah carpani + darbe gecikmesi (atilma vurusunda + atilma suresi), etkin = savurus,
    /// toparlanma = eski bekleme formulunden (sonraki saldirinin yasal ani eski ritme denk gelir), perk carpanlari
    /// ActionSpec.Scaled ile alt sinirlara uyarak uygulanir. Darbe etkin evreye girince (OnActionEvent) gelir.
    /// </summary>
    public bool BeginAttackAction(ActionDecision decision)
    {
        if (!CanAcceptCombatInput())
            return false;

        float now = CombatCore.Now;
        ActionRules rules = CombatCore.Actions.Rules;
        ComboStepData[] steps = GetComboSteps();
        if (steps == null || steps.Length == 0)
            return false;

        bool continuingCombo = comboWindowTimer > 0f;
        if (!continuingCombo && comboIndex > 0)
        {
            comboIndex = 0;
            OnComboChanged?.Invoke(0, steps.Length);
        }
        if (comboIndex >= steps.Length)
            comboIndex = 0;

        // Form: Insan ritim vurusu (kombo penceresinin son kismi), Iblis sonsuz kombo turu.
        HeroFormProfile formProfile = HeroFormTuning.Active;
        // Zincir kesildi: tur birikimi sifirlanir; Kizil Damar (I04) kucuk bir kismini korur (hiz tavani ayni kalir).
        if (!continuingCombo)
            formComboLoops = PerkMath.CarryLoops(formComboLoops, PerkStats.Get(PerkStat.ChainCarryAdd));
        float formStepBonus = 0f;
        bool rhythmHit = false;
        bool rhythmEarly = false;
        if (formProfile.rhythmEarlyFraction > 0f && continuingCombo && lastComboWindowDuration > 0f
            && comboWindowTimer >= lastComboWindowDuration * (1f - formProfile.rhythmEarlyFraction))
        {
            // Insan: acele edilen vurus ritmi bozar.
            formStepBonus = -Mathf.Clamp01(formProfile.rhythmEarlyPenalty);
            rhythmEarly = true;
            CombatCallout.Show(CalloutCatalog.AttackEarly, transform.position + Vector3.up * 1.2f);
        }
        else if (formProfile.rhythmWindowFraction > 0f && continuingCombo && lastComboWindowDuration > 0f
            && comboWindowTimer <= lastComboWindowDuration * formProfile.rhythmWindowFraction)
        {
            formStepBonus = formProfile.rhythmDamageBonus;
            rhythmHit = true;
            CombatCallout.Show(CalloutCatalog.AttackRhythm, transform.position + Vector3.up * 1.2f);
        }

        WeaponResolvedStats stats = GetResolvedWeaponStats();
        ComboStepData step = steps[comboIndex];
        int firedIndex = comboIndex;
        bool dashStrike = step.type == ComboStepType.DashStrike;
        bool combined = decision.combinedWith == ActionKind.Dash;

        // ---- Evre sureleri
        float windupPart = Mathf.Max(0f, step.windupTime * stats.windupMultiplier) + (dashStrike ? 0f : stats.impactLead);
        float dashPart = dashStrike ? Mathf.Max(0f, step.dashDuration) : 0f;
        float windup = windupPart + dashPart;
        float sweep = Mathf.Max(0.02f, sweepDuration);
        int hitsPlanned = step.type == ComboStepType.MultiHit ? Mathf.Max(1, step.hitCount) : 1;
        float active = step.activeTime > 0f
            ? step.activeTime
            : (hitsPlanned - 1) * Mathf.Max(0.01f, step.timeBetweenHits) + sweep;
        float cadence = Mathf.Max(step.cooldownAfter, stats.attackRate) * stats.recoveryMultiplier;
        float recovery = step.recoveryTime > 0f
            ? step.recoveryTime
            : ActionSpec.RecoveryForCadence(cadence, windup, active, rules.recoveryToAttackFrom01, rules.minAttackRecovery);
        if (combined)
            recovery *= Mathf.Max(1f, rules.combinedAttackRecoveryMultiplier);

        float recoveryMultiplier = 1f;
        if (formProfile.endlessCombo && formComboLoops > 0)
            recoveryMultiplier /= 1f + Mathf.Min(formComboLoops * formProfile.comboLoopSpeedBonus, formProfile.comboLoopMaxSpeedBonus);

        // Perk kancasi (saldiri oncesi): istatistikler (D03 Dash sonrasi hazirlik vb.) + davranis degistiricileri.
        // Carpanlar ActionSpec.Scaled ile uygulanir: minimum hazirlik ve toparlanma alt sinirlari korunur.
        long rootId = CombatCore.Facts.NewRoot();
        bool heavyStep = step.damageMultiplier >= stats.heavyHitThreshold || step.isUninterruptible || step.committed;
        PerkAttackInfo perkAttack = PerkHooks.ModifyAttack(rootId, combined, dashStrike, heavyStep);
        recoveryMultiplier *= perkAttack.recoveryMult;
        // Kit kancasi (S11 Dikilitas Boyun Egmez): toparlanma avantaji. ActionSpec.Scaled taban siniri burada da gecerli.
        if (kitController == null) kitController = GetComponent<WeaponKitController>();
        if (kitController != null)
            recoveryMultiplier *= kitController.AttackRecoveryMultiplier(heavyStep);

        ActionSpec spec = ActionSpec.Make(ActionKind.Attack, windup, active, recovery).Scaled(perkAttack.windupMult, recoveryMultiplier, rules);
        spec.committedFromStart = step.isUninterruptible || step.committed;
        spec.crossKindWindowShift01 = PerkStats.Get(PerkStat.CrossKindWindowShiftAdd);
        spec.recoveryWindowShift01 = PerkStats.Get(PerkStat.RecoveryWindowShiftAdd);

        // Gecisle kesilen onceki saldiri burada kapanir (sonucu yayinlanir); kesilme olayi sonra gelse de yok sayilir.
        if (currentRun != null)
        {
            if (currentRun.hitsDone == 0)
                pendingStrikeAt = -99f;
            CloseRun(currentRun);
            currentRun = null;
        }

        int serial = CombatCore.Actions.Begin(spec, decision, 0f, now);
        ActionTimeline lane = CombatCore.Actions.Hand;

        AudioManager.Play(AudioEventId.PlayerAttack, gameObject);
        BeginOlcuAccent(rootId);
        _telemetry?.RecordAction(CombatActionType.Attack, gameObject);

        // V3 (tasarim 8.4): Karsilik Gucu saldiri girisiminde degil TAAHHUTTE tuketilir (CommitAttack; iska da tuketir, erken
        // iptal edilen hazirlik tuketmez). AttackStarted olgusu da taahhutte kesinlesir.

        // V3 saldiri yurumesi (tasarim 5, 9): atilma vurusu kendi atilmasini, Dash+saldiri silahin hucum adimini, diger adimlar
        // silah turunun (ya da bireysel silahin / adimin) profilini kullanir. Taahhutte uygulanir, iskada da tamamlanir.
        AttackStepProfile stepProfile;
        if (dashStrike)
            stepProfile = AttackStepProfile.Of(Mathf.Max(0f, step.dashSpeed) * dashPart, dashPart,
                windup > 0f ? windupPart / windup : 0f);
        else
            stepProfile = WeaponArchetypeDefaults.GetAttackStep(currentWeapon, step, firedIndex, combined);

        comboIndex++;
        bool isLastStep = comboIndex >= steps.Length;
        if (isLastStep)
            comboIndex = 0;

        // Kayit, saldiri olaylari (OnAttackStarted) yayinlanmadan once guncel olsun: dinleyiciler bu saldirinin kokunu gorur.
        AttackRun run = new AttackRun
        {
            serial = serial,
            step = step,
            stats = stats,
            formStepBonus = formStepBonus,
            isLastStep = isLastStep,
            hitsPlanned = hitsPlanned,
            counterMult = 1f,
            stepProfile = stepProfile,
            assistStep = !dashStrike,
            dashAttack = combined,
            prepTurnDegreesPerSecond = WeaponArchetypeDefaults.GetPrepTurnDegreesPerSecond(currentWeapon, step, rules),
            rootId = rootId,
            heavy = heavyStep,
            light = step.type == ComboStepType.MultiHit || step.damageMultiplier < 0.95f,
            perkDamageMult = Mathf.Max(0f, perkAttack.damageMult),
            perkReachAdd = Mathf.Clamp(perkAttack.reachAdd, 0f, 1f),
            accentTempo = activeAccent != null ? activeAccent.tempoGain : 0f,
            accentTempoPending = accentTempoPending,
            accentTempoSecondary = activeAccentPerkSourced
        };
        currentRun = run;
        accentTempoPending = false; // saldirinin kaydina tasindi
        pendingStrikeAt = lane.ActiveStart;

        feedbackComboStep = firedIndex;
        feedbackComboLength = steps.Length;
        float impactLead = Mathf.Max(0f, lane.ActiveStart - now);
        // Komut anindaki nisan (tampondan cikan saldiri basildigi andaki yone baslar); Hazirlikta fareye sinirli hizla doner.
        Vector2 commandAim = decision.hasAim ? new Vector2(decision.aimX, decision.aimY) : Vector2.zero;
        BeginActionFacing(CalculateComboStepActionDuration(step, stats), step.type, AccentMotionOr(step.motion), impactLead, commandAim);
        SwingRecord swing = currentSwing;
        run.swing = swing;
        if (swing != null)
            swing.rootId = run.rootId;

        OnComboChanged?.Invoke(firedIndex + 1, steps.Length);

        // Taahhutlu adim (agir / kesintisiz) bastan taahhuttedir: AttackStarted ve yurume hemen.
        if (lane.SubPhaseAt(now, rules) != ActionSubPhase.Prep)
            CommitAttack(run);
        // Kalip tamamlama (PatternCompleted / HardPatternCompleted) vurgu gercek bir hedefe indiginde yayimlanir
        // (PublishHitFacts): bosluga vurgu XP vermez, olgu gercek tehdidin kalitesini tasir.
        // Ritim sonucu saldirida saklanir; RhythmHit yalniz bu saldirinin ILK gercek isabetinde, kokeni isabet alan
        // dusman olarak yayimlanir (PublishHitFacts). Iska ritim XP'si vermez (inceleme 3, madde 4).
        run.rhythmHit = rhythmHit;
        // Erken basma cezasi (Insan -2) de yalniz bu saldirinin ilk gercek isabetinde: bosluga savurus notr kalir.
        run.rhythmEarly = rhythmEarly;
        return true;
    }

    /// <summary>Eylem cozucusunun evre olaylari (PlayerActionDriver dagitir).</summary>
    public void OnActionEvent(ActionEvent e)
    {
        if (e.kind != ActionKind.Attack)
            return;
        AttackRun run = currentRun;
        if (run == null || e.serial != run.serial)
            return;

        if (e.entered == ActionPhase.Active && !e.finished)
        {
            // Olu oyuncu ya da baslamis infaz: bekleyen darbe cikmaz (infaz normal saldiriyi her zaman keser).
            if (IsDead || IsFinisherExecuting || run.cancelled)
            {
                InterruptRun(run);
                CloseRun(run);
                return;
            }
            // Darbe taahhutten once gelemez: kare atlandiysa taahhut burada kesinlesir (olgu sirasi korunur).
            CommitAttack(run);
            PerformRunHit(run);
            if (run.hitsDone >= run.hitsPlanned)
                CloseRun(run);
            return;
        }

        if (e.finished)
        {
            // V3 (tasarim 5): taahhutten once biten saldiri (Hazirlikta Dash/Parry ile vazgecme, sendeleme, infaz) gercek
            // basari, Es ya da odul uretmez; AttackStarted hic yayimlanmadi, Karsilik Gucu tuketilmedi. AttackCancelled notr
            // olgudur: ayni kokte gecici kayitlari (Olcu V) geri almak icindir.
            if (!run.committed)
            {
                run.committed = true; // ikinci kez yayimlanmasin
                CombatCore.Publish(CombatFactKind.AttackCancelled, run.rootId, e.interrupted ? 0f : 1f);
                playerController ??= GetComponent<PlayerController>();
                playerController?.StopAttackDisplacement();
                lockedAttackAimUntil = 0f;
            }
            // Hazirlikta yasal vazgecme (Dash/Parry) ya da sendeleme: darbe hic olmaz; savurus sonucu yine yayinlanir.
            if (e.cancelled && run.hitsDone == 0)
                pendingStrikeAt = -99f;
            // Sendeleme/olum (Interrupt): acik savurus da kapanir; yasal gecis savurusu kesmez.
            if (e.interrupted || IsDead)
                InterruptRun(run);
            CloseRun(run);
            currentRun = null;
        }
    }

    /// <summary>
    /// Saldiri kesildi (sendeleme, olum, infaz): kalan darbeler iptal, bu saldirinin acik BladeSweep'i kapanir ve sonraki
    /// temas callback'leri hasar/olgu uretmez (HandleHit saldiriyi dogrular).
    /// </summary>
    private void InterruptRun(AttackRun run)
    {
        if (run == null || run.cancelled)
            return;
        run.cancelled = true;
        run.hitsPlanned = run.hitsDone;
        pendingStrikeAt = -99f;
        if (bladeSweep != null && bladeSweep.IsActive && sweepRun == run)
            bladeSweep.End();
    }

    /// <summary>Taahhut ani ve coklu vurusun sonraki darbeleri (zaman cizgisine gore).</summary>
    private void UpdateAttackRun()
    {
        AttackRun run = currentRun;
        if (run == null)
            return;
        ActionTimeline lane = CombatCore.Actions.Hand;
        if (!lane.Running || lane.Serial != run.serial || lane.Kind != ActionKind.Attack)
            return;
        float now = CombatCore.Now;

        // V3 taahhut: Hazirlik alt evresi bitti (yon, yurume ve Karsilik Gucu kilitlenir; AttackStarted kesinlesir).
        if (!run.committed && !run.cancelled && !IsDead && lane.SubPhaseAt(now, CombatCore.Actions.Rules) != ActionSubPhase.Prep)
            CommitAttack(run);

        if (run.hitsDone > 0 && run.hitsDone < run.hitsPlanned && !IsDead)
        {
            float interval = Mathf.Max(0.01f, run.step.timeBetweenHits);
            while (run.hitsDone < run.hitsPlanned && now >= lane.ActiveStart + run.hitsDone * interval)
                PerformRunHit(run);
            if (run.hitsDone >= run.hitsPlanned)
                CloseRun(run);
        }
    }

    /// <summary>
    /// V3 taahhut ani (tasarim 5; plan P3): saldiri yonu kilitlenir (takip sonuna kadar), Karsilik Gucu'nun tamami tuketilir
    /// ve butun saldirinin carpani olur (iska da tuketir), AttackStarted olgusu yayimlanir ve saldiri yurumesi baslar (duvar
    /// / govde guvenli, iskada da tamamlanir, El seridinin saatine bagli). Nisan miknatisi yurume mesafesini yalniz sinir
    /// icinde duzeltir. Dash+saldiri'de Dash'in kalan hareketi hucum adimina devreder. Bir saldiri icin bir kez.
    /// </summary>
    private void CommitAttack(AttackRun run)
    {
        if (run == null || run.committed || run.cancelled)
            return;
        ActionTimeline lane = CombatCore.Actions.Hand;
        if (!lane.Running || lane.Serial != run.serial || lane.Kind != ActionKind.Attack)
            return;
        run.committed = true;
        float now = CombatCore.Now;
        run.committedAt = now;
        ActionRules rules = CombatCore.Actions.Rules;

        // Yon kilidi: taahhutten takibin sonuna kadar (darbe, coklu vurus ve kilic temasi bu yonu kullanir).
        Vector2 aim = lockedAttackAim.sqrMagnitude > 0.0001f ? lockedAttackAim.normalized
            : (currentAimDir.sqrMagnitude > 0.0001f ? currentAimDir.normalized : Vector2.right);
        lockedAttackAim = aim;
        currentAimDir = aim;
        float lockUntil = Mathf.Max(lane.FollowThroughEndTime(rules), lane.RecoveryStart);
        lockedAttackAimUntil = Mathf.Max(lockedAttackAimUntil, lockUntil);
        UpdateAttackPointTransform(aim);
        if (actionFacingDuringAttack)
        {
            facingController ??= GetComponent<IsoFacingController>();
            facingController?.SetActionFacingOverride(aim, Mathf.Max(0.05f, lockUntil - now));
        }

        // Karsilik Gucu ve saldiri olgusu taahhutte (erken iptal edilen hazirlik tuketmez, olgu uretmez).
        run.counterSpend = CombatCore.Counter.ConsumeSpend();
        run.counterMult = run.counterSpend.multiplier;
        run.counterEffect = CounterComposition.Of(CombatCore.Rules.tempo, run.counterSpend);
        CombatCore.Publish(CombatFactKind.AttackStarted, run.rootId, run.counterMult);
        ObserveCommittedAttack(run, aim);

        playerController ??= GetComponent<PlayerController>();
        if (playerController == null)
            return;
        AttackStepProfile prof = run.stepProfile;
        if (!prof.HasMotion || IsDead)
            return;
        prof.Direction(aim.x, aim.y, out float dx, out float dy);
        float distance = prof.distance;
        if (run.assistStep && distance > 0f)
        {
            WeaponResolvedStats st = GetResolvedWeaponStats();
            float reach = currentWeapon != null ? st.attackOffset + st.range : 1.5f;
            bool hasTarget = TryFindAssistTarget(aim, reach, GetAttackArcDegrees(), distance + rules.attackStepAssistExtend, out Vector2 delta);
            float gap = hasTarget ? delta.magnitude - reach + rules.attackStepAssistInset : 0f;
            distance = AttackMotionMath.AssistedDistance(distance, hasTarget, gap, rules);
        }
        float start = Mathf.Max(now, lane.StartTime + lane.Spec.windup * Mathf.Clamp01(prof.startAt01));
        if (run.dashAttack)
            playerController.ConvertDashToCharge();
        playerController.BeginAttackDisplacement(run.serial, new Vector2(dx, dy), distance, start, prof.duration);
    }

    /// <summary>
    /// V3 P4 ritim okuma: taahhut edilen (gorunur) saldiri, yoneldigi dusmanlara gozlem olarak verilir. Girdi, tampon ve
    /// bekleme verilmez; yalniz baslamis saldirinin yonu, erisimi, hareket sekli ve agirligi.
    /// </summary>
    private void ObserveCommittedAttack(AttackRun run, Vector2 aim)
    {
        if (run == null || run.step == null) return;
        WeaponResolvedStats st = run.stats;
        float reach = (currentWeapon != null ? st.attackOffset + st.range : 1.5f) + run.step.rangeBonus + run.perkReachAdd;
        bool accent = run.swing != null && run.swing.isAccent;
        EnemyBrain.ObservePlayerAttack(new PlayerAttackObservation
        {
            rootId = run.rootId,
            origin = transform.position,
            aim = aim,
            reach = reach,
            arcDegrees = GetAttackArcDegrees(),
            moveKey = (int)AccentMotionOr(run.step.motion) * 16 + (int)run.step.type,
            heavy = run.heavy,
            accent = accent,
            dashAttack = run.dashAttack || run.step.type == ComboStepType.DashStrike
        });
    }

    /// <summary>
    /// V3 P4: dusman oyuncunun saldirisini blokladi / Parry'ledi / Perfect Parry'ledi. Olgu (hata bandi, odulsuz) ve
    /// ActionRules ceza profili (komut basina zorunlu kilit; Parry ve Perfect iki seridi keser) uygulanir; blokta kilic geri
    /// teper ve saldirinin kalan darbeleri iner (savurus biter). Saldiri basina bir kez.
    /// </summary>
    private void ApplyEnemyDefensePunish(EnemyDefenseKind kind, long rootId, EnemyBase enemy, EnemyDamageResult result)
    {
        if (enemy == null || kind == EnemyDefenseKind.None) return;
        if (rootId != 0 && !CombatCore.Facts.TryConsume(rootId, "enemyDefense")) return;
        ActionRules ar = CombatCore.Actions.Rules;
        EnemyDefenseRules er = CombatCore.Rules.enemy;
        PunishProfile profile;
        CombatFactKind fact;
        PunishSource punishSource;
        float rebound;
        bool interrupt;
        switch (kind)
        {
            case EnemyDefenseKind.PerfectParry:
                profile = ar.punishEnemyPerfectParry; fact = CombatFactKind.AttackPerfectParriedByEnemy; rebound = er.reboundSpeedPerfect; interrupt = true;
                punishSource = PunishSource.EnemyPerfectParry;
                break;
            case EnemyDefenseKind.Parry:
                profile = ar.punishEnemyParry; fact = CombatFactKind.AttackParriedByEnemy; rebound = er.reboundSpeedParry; interrupt = true;
                punishSource = PunishSource.EnemyParry;
                break;
            default:
                profile = ar.punishEnemyBlock; fact = CombatFactKind.AttackBlocked; rebound = er.reboundSpeedBlock; interrupt = false;
                punishSource = PunishSource.EnemyBlock;
                break;
        }
        int enemyId = ThreatBridge.EntityId(enemy);
        CombatCore.Publish(fact, rootId, result.appliedGuardDamage, 0, enemyId, ThreatBridge.QualityOf(enemy), enemy);
        // Blok: kilic geri teper, saldirinin kalan darbeleri cikmaz (eylem seridi toparlanmasini surdurur, kilit ayri).
        if (!interrupt)
            AbortStrikeFromClash();
        // Zorunlu kilit: perk/Tempo/iade kisaltamaz; yalniz acik kontrol direnci (Azim, Celik, P02...; PerkHooks.PunishResist01,
        // tavan maxPunishResist01) sinirli kisaltir.
        PlayerActionDriver.EnsureFor(gameObject).ApplyPunish(profile, punishSource, rootId, interrupt);
        // Dusmanin Parry'si zinciri keser (tasarim 3.3): kombo bastan; blokta kombo penceresi kendi suresiyle kalir.
        if (interrupt)
            ResetComboState();
        playerController ??= GetComponent<PlayerController>();
        Vector2 away = (Vector2)transform.position - (Vector2)enemy.transform.position;
        if (playerController != null && away.sqrMagnitude > 0.0001f && rebound > 0f)
            playerController.ApplyExternalStagger(0f, away.normalized * rebound, false);
        if (enemy is EnemyBrain brain)
            brain.NotifyStrikeDefended(kind);
    }

    private void PerformRunHit(AttackRun run)
    {
        ComboStepData step = run.step;
        float multiplier = step.type == ComboStepType.MultiHit
            ? step.damageMultiplier / Mathf.Max(1, run.hitsPlanned)
            : step.damageMultiplier;
        run.hitsDone++;
        PerformHit(multiplier, step.rangeBonus + run.perkReachAdd, step.type, step.stabilityDamageMultiplier, run.formStepBonus, run.swing, run);
    }

    /// <summary>Saldirinin butun vuruslari baslatildi ya da saldiri kesildi: savurus sonucu ve kombo penceresi.</summary>
    private void CloseRun(AttackRun run)
    {
        if (run == null || run.sequenceClosed)
            return;
        run.sequenceClosed = true;
        EndSwingSequence(run.swing); // son savurus bitince OnSwingFinished

        if (run.hitsDone == 0)
            return; // hic darbe cikmadi: kombo penceresi acilmaz

        if (run.chainBroken)
        {
            // Iblis zinciri bu saldiri surerken dusman darbesiyle koptu: pencere acilmaz, tur birikimi sonraki saldirida sifirlanir.
            comboWindowTimer = 0f;
            comboIndex = 0;
            OnComboChanged?.Invoke(0, ComboLength);
            return;
        }

        ComboStepData step = run.step;
        if (!run.isLastStep)
        {
            // M18/K49: pencere darbede acilir; agir silahta sonraki saldirinin yasal ani adimin penceresinden sonra
            // geliyordu (kombo hic ilerlemiyordu). Pencere yasal andan sonra en az girdi tamponu kadar acik kalir.
            comboWindowTimer = WeaponContactTiming.ComboWindow(step.comboWindow * run.stats.comboWindowMultiplier,
                UntilNextAttackLegal(run), CombatCore.Actions.Rules.inputBufferSeconds);
            lastComboWindowDuration = comboWindowTimer;
        }
        else if (HeroFormTuning.Active.endlessCombo)
        {
            // Iblis: kombo bitmez, basa doner ve her turda hizlanir.
            comboWindowTimer = Mathf.Max(step.comboWindow, 0.45f) * run.stats.comboWindowMultiplier;
            lastComboWindowDuration = comboWindowTimer;
            formComboLoops++;
        }
        else
        {
            comboWindowTimer = 0f;
            OnComboChanged?.Invoke(0, ComboLength);
        }
    }

    /// <summary>Bu saldirinin seridinde sonraki saldirinin yasal anina kalan sure (sn); serit bittiyse 0.</summary>
    private float UntilNextAttackLegal(AttackRun run)
    {
        ActionTimeline lane = CombatCore.Actions.Hand;
        if (run == null || !lane.Running || lane.Kind != ActionKind.Attack || lane.Serial != run.serial)
            return 0f;
        return Mathf.Max(0f, lane.RecoveryLegalAt(ActionKind.Attack, CombatCore.Actions.Rules) - CombatCore.Now);
    }

    /// <summary>
    /// S14: canli saldirinin su anki vurusu agir mi ve savunmadan onceki taban hasari (silah x kalici yukseltme x Tempo x
    /// adim). Aktif blokta OnAttackHit gelmez; kit kurallari AttackBlocked olgusunda bunu okur. Canli saldiri yoksa false.
    /// </summary>
    public bool TryGetLiveStrike(out bool heavy, out float preDefenseDamage)
    {
        heavy = false;
        preDefenseDamage = 0f;
        AttackRun run = LiveRun();
        if (run == null || run.step == null) return false;
        float mult = run.step.type == ComboStepType.MultiHit
            ? run.step.damageMultiplier / Mathf.Max(1, run.hitsPlanned)
            : run.step.damageMultiplier;
        heavy = mult >= run.stats.heavyHitThreshold;
        preDefenseDamage = GetFormBaseHitDamage() * mult;
        return true;
    }

    /// <summary>Test/olcum: kombo penceresinden kalan sure (sn) ve suradaki adim (0 tabanli).</summary>
    public float ComboWindowRemaining => Mathf.Max(0f, comboWindowTimer);
    public int NextComboIndex => comboIndex;

    /// <summary>Oyuncunun carpisma gucu (BladeClash): silah agirligi, adim, Tempo, Vurgu, tuketilen Karsilik Gucu, form, zamanlama.</summary>
    public float ComputeClashPower(float timing01)
    {
        // Yalniz CANLI saldiri gucunu tasir. Canli saldiri yoksa (zincirin otomatik carpismasi, saldiri bitmis) notr adim ve
        // 1x Karsilik Gucu: onceki saldirinin tuketilmis carpani ve Vurgusu ikinci bir carpismayi buyutemez.
        AttackRun run = LiveRun();
        float weight = ClashChoreography.WeaponWeight(WeaponArchetypeDefaults.ResolveWeaponType(currentWeapon));
        // Etkin kademe 0-4: T4 (Taskin ustaligi) carpisma gucu tablosunun besinci basamagini kullanir.
        int tier = TempoManager.Instance != null ? TempoManager.Instance.EffectiveTierIndex : 0;
        bool accent = run != null && run.swing != null && run.swing.isAccent;
        float form = Mathf.Sqrt(Mathf.Max(0.01f, HeroFormTuning.Active.clashStabilityMultiplier));
        float extra = (run != null ? run.counterMult : 1f) * form;
        return ClashMath.PlayerPower(CombatCore.Rules.clash, weight, run != null && run.heavy, run != null && run.light,
            tier, accent, timing01, extra);
    }

    /// <summary>
    /// Canli saldiri: zaman cizgisinde suren (ayni sira numarasi) ve kesilmemis saldiri, ya da acik savurusu suren saldiri.
    /// </summary>
    private AttackRun LiveRun()
    {
        AttackRun run = currentRun;
        if (run != null && !run.cancelled)
        {
            ActionTimeline lane = CombatCore.Actions.Hand;
            if (lane.Running && lane.Kind == ActionKind.Attack && lane.Serial == run.serial)
                return run;
        }
        if (sweepRun != null && !sweepRun.cancelled && bladeSweep != null && bladeSweep.IsActive)
            return sweepRun;
        return null;
    }

    /// <summary>
    /// Islenmis ama bicagi henuz cikmamis darbe: canli saldirinin hazirligi ya da etkin evresi (darbe bekleniyor).
    /// Zaman cizgisinden okunur, savurus acilmasini (PlayerActionDriver.Update) beklemez: fizik temasi etkin evreye girilen
    /// karede, savurus acilmadan once gelse de takas dogru cozulur.
    /// </summary>
    private bool TryLiveStrikeTime(float now, out float timeToImpact)
    {
        timeToImpact = 0f;
        AttackRun run = currentRun;
        if (run == null || run.cancelled || run.hitsDone >= run.hitsPlanned)
            return false;
        ActionTimeline lane = CombatCore.Actions.Hand;
        if (!lane.Running || lane.Kind != ActionKind.Attack || lane.Serial != run.serial)
            return false;
        ActionPhase phase = lane.PhaseAt(now);
        if (phase == ActionPhase.Windup)
        {
            timeToImpact = Mathf.Max(0f, lane.ActiveStart - now);
            return true;
        }
        if (phase == ActionPhase.Active)
        {
            float interval = Mathf.Max(0.01f, run.step.timeBetweenHits);
            float next = run.hitsDone == 0 ? lane.ActiveStart : lane.ActiveStart + run.hitsDone * interval;
            timeToImpact = Mathf.Max(0f, next - now);
            return true;
        }
        return false;
    }

    /// <summary>Hasar su an islenebilir mi (TakeDamage kapilari; ertelenmis takas darbesi icin ThreatBridge okur).</summary>
    public bool CanTakeHitNow
    {
        get
        {
            if (finisherDamageImmune || IsDead || Time.time < nextDamageTime)
                return false;
            playerController ??= GetComponent<PlayerController>();
            return playerController == null || !playerController.IsInvulnerable;
        }
    }

    /// <summary>
    /// V3 P5: bu bicak gercek, canli ve taahhut edilmis bir saldirinin darbe savurusu mu (Clash yalniz iki gercek etkin
    /// savurusun temasidir). Kesilmis, yerine baska savurus acilmis ya da olu oyuncunun savurusu carpismaz.
    /// </summary>
    public bool HasLiveStrike(BladeSweep sweep)
    {
        if (IsDead || !enableBladeClash || sweep == null || sweep != bladeSweep || !sweep.IsActive) return false;
        AttackRun run = sweepRun;
        // Kayitsiz eski savurus (perk/kit yolu) yine gercek bir savurustur.
        if (run == null) return true;
        return !run.cancelled && run.committed;
    }

    /// <summary>V3 P5: canli saldirinin olgu koku (Clash zinciri yalniz yeni saldiriyla ilerler); yoksa 0.</summary>
    public long LiveAttackRoot
    {
        get
        {
            AttackRun run = LiveRun();
            return run != null ? run.rootId : 0;
        }
    }

    /// <summary>
    /// V3 P5 dengeli Clash (tasarim 4.3 "iki tarafin silahi geri savrulur, yasal yeni hamle firsati"): savurus ve kalan darbeler
    /// kesilir, bu saldirinin seridi biter (toparlanma beklenmez), kilic ActionRules.punishClashEvenV3 kadar saldiramaz;
    /// Parry, Gard ve Dash hemen yasaldir. Kombo kaybi yok.
    /// </summary>
    public void RecoilFromEvenClash(long source)
    {
        AttackRun run = LiveRun();
        AbortStrikeFromClash();
        float now = CombatCore.Now;
        ActionResolver actions = CombatCore.Actions;
        ActionTimeline lane = actions.Hand;
        if (run != null && lane.Running && lane.Kind == ActionKind.Attack && lane.Serial == run.serial)
            actions.StopKind(ActionKind.Attack, now, true);
        PlayerActionDriver.EnsureFor(gameObject).ApplyPunish(actions.Rules.punishClashEvenV3, 0f, source, false);
    }

    /// <summary>
    /// V3 P5 Clash yenilgisi / ezici yenilgisi: savurus geri teper, iki serit kesilir ve profilin komut basina zorunlu
    /// kilidi yazilir (perk/Tempo/iade kisaltamaz; acik kontrol direnci P9), kombo bastan (inisiyatif kaybi), geri tepme.
    /// </summary>
    public void ApplyClashLossPunish(PunishProfile profile, long source, Vector2 rebound)
    {
        ApplyClashLossPunish(profile, source, rebound, false);
    }

    /// <summary>V3 P9: crushed ezici yenilgi (agir ceza); acik kontrol direnci (Celik P24, Azim...) PerkHooks.PunishResist01'den.</summary>
    public void ApplyClashLossPunish(PunishProfile profile, long source, Vector2 rebound, bool crushed)
    {
        NotifyBladeClash(); // vurus sekti: bos savurma cezasi ayrica verilmez
        AbortStrikeFromClash();
        PlayerActionDriver.EnsureFor(gameObject).ApplyPunish(profile, crushed ? PunishSource.ClashCrushed : PunishSource.ClashLost,
            source, true);
        ResetComboState();
        playerController ??= GetComponent<PlayerController>();
        if (playerController != null && rebound.sqrMagnitude > 0.0001f)
            playerController.ApplyExternalStagger(0f, rebound, false);
    }

    /// <summary>Dengeli/kaybedilen carpisma: oyuncunun suren savurusu ve kalan darbeleri kesilir.</summary>
    public void AbortStrikeFromClash()
    {
        if (currentRun != null)
            currentRun.hitsPlanned = Mathf.Max(currentRun.hitsDone, 0);
        pendingStrikeAt = -99f;
        if (bladeSweep != null && bladeSweep.IsActive)
            bladeSweep.End();
    }

    private void PerformHit(float multiplier, float rangeBonus, ComboStepType stepType = ComboStepType.Normal, float stabilityStepMultiplier = 1f, float formStepBonus = 0f, SwingRecord swing = null, AttackRun run = null)
    {
        WeaponResolvedStats stats = GetResolvedWeaponStats();
        swing ??= currentSwing ?? BeginSwingRecord(stepType);
        long rootId = run != null ? run.rootId : (swing.rootId != 0 ? swing.rootId : CombatCore.Facts.NewRoot());
        if (swing.rootId == 0) swing.rootId = rootId;
        swing.openSwings++;
        swing.swung = true;

        isSwinging = true;
        swingEndTime = Time.time + 0.15f;

        if (activeAccent != null)
        {
            multiplier *= activeAccent.damageMultiplier;
            rangeBonus += activeAccent.rangeBonus;
            stabilityStepMultiplier *= activeAccent.stabilityMultiplier;
        }

        parrySystem ??= GetComponent<ParrySystem>();
        // Karsilik Gucu: saldiri basinda tuketilen carpan butun saldiriya uygulanir (CombatCore.Counter).
        float counterBonus = run != null ? Mathf.Max(0f, run.counterMult - 1f) : 0f;
        const float dashCounterBonus = 0f; // eski Dash perk karsiligi emekli: Dash karsiligi Karsilik Gucu'ndedir
        // V3 P5 kaynak bilesimi (tasarim 8.4): can hasari payi bilesime gore (Kanli Kabul fiziksel hasar), Clash denge, Parry gard
        // baskisi, Dash aciklik. Parry karsiligi bayragi yalniz Parry payi baskinsa.
        CounterEffect counterEffect = run != null ? run.counterEffect : new CounterEffect { stabilityMult = 1f, guardPressureMult = 1f };
        float parryCounterBonus = counterEffect.parryCounter ? counterBonus : 0f;

        float totalCounter = (run != null ? counterEffect.healthBonus : counterBonus) * stats.counterBonusMultiplier;

        float baseDamage = stats.damage;
        float tempoDamageMultiplier = TempoManager.Instance != null ? TempoManager.Instance.GetDamageMultiplier() : 1f;
        float perkDamage = run != null ? run.perkDamageMult : 1f;
        float totalDamage = baseDamage * damageMultiplier * tempoDamageMultiplier * multiplier
            * (1f + totalCounter)
            * perkDamage
            * (1f + formStepBonus);

        bool hitAny = false;
        // Takas carpismasi bu vurus cikmadan once olduysa savurus "carpisti" sayilir (iska cezasi yok).
        clashedThisSwing = strikeIgnoreTarget != null && Time.time < strikeIgnoreUntil;
        bool perkTempoBonusApplied = false;

        void HandleHit(Collider2D hit)
        {
            if (hit == null)
                return;
            // Temas bu saldiriya ait olmali ve saldiri canli olmali: olu oyuncu, kesilmis (sendeleme/infaz) ya da yerine
            // baska bir savurus acilmis saldiri hasar vermez, olgu yayimlamaz.
            if (IsDead || (run != null && (run.cancelled || sweepRun != run)))
                return;

                IDamageable damageable = hit.GetComponent<IDamageable>();
                if (damageable != null)
                {
                    EnemyBase enemy = hit.GetComponent<EnemyBase>();

                    // Takas carpismasiyla karsilanan dusman bu vurusta hasar almaz (bicaklar zaten carpisti).
                    if (enemy != null && enemy == strikeIgnoreTarget && Time.time < strikeIgnoreUntil)
                        return;

                    // V3 P5: govdeye vurus her zaman govdeye vurustur (eski "erken carpisma" kalkti): Clash yalniz iki gercek
                    // bicagin temasidir (BladeClash.Resolve).
                    float targetDamage = totalDamage;
                    // Perk kancasi (isabet oncesi): hedef basina hasar/denge carpanlari (P05 vb.).
                    PerkHitInfo perkHit = default;
                    if (enemy != null)
                    {
                        bool firstOnTarget = run == null || !run.damagedEnemies.Contains(ThreatBridge.EntityId(enemy));
                        perkHit = PerkHooks.ModifyHit(enemy, rootId, firstOnTarget);
                        targetDamage *= Mathf.Max(0f, perkHit.healthDamageMult);
                    }

                    float beforeHealth = enemy != null ? enemy.CurrentHealth : 0f;
                    float appliedHealthDamage = targetDamage;
                    // V3 P4: dusmanin aktif savunma karari (ritim okumasi + gorunur durus; zar yok), hasardan once.
                    EnemyDefenseKind enemyDefense = EnemyDefenseKind.None;
                    EnemyDamageResult damageResult = default;
                    // V3 P5 Dash payi (aciklik): Karsilik Gucu cogunlukla Dash'ten geldiyse saldirinin ilk isabet alan rakibi bu
                    // darbeyi aktif savunmayla karsilayamaz (rakip konumunu kaybetmistir). Saldiri basina bir rakip; yalniz Dash
                    // payini ureten (Dash'le kacinilan) rakibe karsi: baska rakibin konumu kaybolmadi (rakip basina model).
                    bool openingStrike = run != null && !run.openingUsed && enemy != null
                        && CounterComposition.OpeningAgainst(counterEffect, run.counterSpend, ThreatBridge.EntityId(enemy));
                    if (openingStrike) run.openingUsed = true;
                    if (enemy is EnemyBrain defender && !openingStrike)
                    {
                        Vector2 toEnemy = (Vector2)enemy.transform.position - (Vector2)transform.position;
                        enemyDefense = defender.ResolvePlayerStrike(new PlayerStrikeInfo
                        {
                            rootId = rootId,
                            // Taahhut ani: durus savunmasi yalniz durus GORUNDUKTEN sonra taahhut edilen saldiriyi karsilar.
                            committedAt = run != null && run.committedAt > float.NegativeInfinity ? run.committedAt : Time.time,
                            hitDirection = toEnemy.sqrMagnitude > 0.0001f ? toEnemy.normalized : currentAimDir,
                            heavy = (run != null && run.heavy) || multiplier >= stats.heavyHitThreshold,
                            finisher = false,
                            secondary = false
                        });
                    }
                    if (enemy != null)
                    {
                        EnemyDamagePayload payload = BuildEnemyDamagePayload(
                            enemy,
                            targetDamage,
                            stats,
                            multiplier,
                            parryCounterBonus,
                            dashCounterBonus,
                            stepType,
                            stabilityStepMultiplier,
                            swing.isAccent);
                        payload.stabilityDamage *= Mathf.Max(0f, perkHit.stabilityMult);
                        // V3 P5 Clash payi: denge (fiziksel) hasari.
                        payload.stabilityDamage *= Mathf.Max(1f, counterEffect.stabilityMult);
                        // Gard kiran Vurgu: acik bayrak (eski 1000 denge hasari isareti emekli).
                        if (activeAccent != null && activeAccent.breaksGuard)
                            payload.breaksGuard = true;
                        // Perk kancasi: bu isabet gardi kirar (acik bayrak; yeniden kirma kilidi savunma tarafinda).
                        if (perkHit.breaksGuard)
                            payload.breaksGuard = true;
                        payload.enemyDefense = enemyDefense;
                        // V3 P5 Parry payi: gard baskisi (hafif/agir saldiri carpaniyla birlikte).
                        payload.guardPressureMultiplier = CombatCore.Rules.enemy.BlockGuardMultiplier(run != null && run.light, run != null && run.heavy)
                            * Mathf.Max(1f, counterEffect.guardPressureMult);
                        damageResult = enemy.TakeDamage(payload);
                        // Dusmanin Parry / Perfect Parry'si: hasar yok, isabet yok; oyuncuya ceza ve olgu (saldiri burada biter).
                        if (damageResult.parriedByEnemy || damageResult.perfectParriedByEnemy)
                        {
                            // Iska degil: ceza kesintisi saldiriyi iptal eder (run.cancelled), iska cezasi/kombo kaybi yok.
                            // Kayitsiz (eski) savurusta iptal bayragi yok: isabet sayilir ki iska cezasi yazilmasin.
                            if (run == null) hitAny = true;
                            // Dusmanin karsiladigi saldiri iska olgusu (AttackWhiffed) yayimlamaz: savunma geri bildirimi
                            // (ImpactDirector) iptal edilmez, "Bosa saldiri" yazilmaz (StrikeRewardRules.IsWhiff).
                            if (swing != null) swing.defendedByEnemy = true;
                            ApplyEnemyDefensePunish(damageResult.perfectParriedByEnemy ? EnemyDefenseKind.PerfectParry : EnemyDefenseKind.Parry,
                                rootId, enemy, damageResult);
                            return;
                        }
                        appliedHealthDamage = damageResult.ignored ? 0f : damageResult.appliedHealthDamage;
                        PublishHitFacts(run, swing, rootId, enemy, damageResult, appliedHealthDamage, beforeHealth);
                    }
                    else
                    {
                        damageable.TakeDamage(targetDamage);
                    }

                    // V3 P4: gardin emdigi (kirilmayan) darbe isabet Tempo'su vermez: gard spami beslemez (sol tik spami).
                    if (TempoManager.Instance != null && !damageResult.AbsorbedByGuard)
                    {
                        // Taban isabet Tempo'su birincil; perk payi (carpanin 1 ustu + O01 Hararet vb.) AYRI ve ikincil
                        // kapsamda verilir: TierUp XP'si uretemez, Hazne'ye (O14) tasma yazamaz (inceleme 3, madde 7).
                        float perkBonus = 0f;
                        // Perk kancasi: saldiri basina bir kez, yalniz gercek hasarli isabetten sonra (O01 Hararet).
                        if (!perkTempoBonusApplied && enemy != null && appliedHealthDamage > 0f)
                        {
                            perkBonus = PerkHooks.HitTempoBonus(rootId);
                            perkTempoBonusApplied = true;
                        }
                        HitTempoSplit.Split(stats.tempoGainOnHit, PerkStats.Get(PerkStat.HitTempoGainMult), perkBonus,
                            out float primaryGain, out float perkGain);

                        // Kokeni isabet alan dusman: bu kazanc kademe atlatirsa TierUp onun kalitesini tasir.
                        TempoManager.Instance.AddTempoFrom(primaryGain, enemy);
                        PerkHooks.AddSecondaryTempo(perkGain, enemy);
                    }
                    // V3 P4: gardin emdigi darbe (aktif blok / kalkik gard) odul degildir: isabet olgulari, zincir surdurme,
                    // Vurgu ve Vurgu darbe hissi yok (StrikeRewardRules.PaysHitReward); kirilma ve oldurme olgulari yine yayimlanir.
                    bool guardAbsorbed = damageResult.AbsorbedByGuard;
                    if (run != null && enemy != null && StrikeRewardRules.PaysHitReward(appliedHealthDamage, guardAbsorbed))
                    {
                        run.lastRealTarget = enemy;
                        // Zincir komboyu surdurme (belge 4.2 Iblis): sonsuz kombonun tur son adimi gercek bir dusmana
                        // indi; tur basina bir olgu.
                        if (run.isLastStep && HeroFormTuning.Active.endlessCombo && CombatCore.Facts.TryConsume(rootId, "chainLoop"))
                            CombatCore.Publish(CombatFactKind.ChainSustained, rootId, formComboLoops + 1, 0,
                                ThreatBridge.EntityId(enemy), ThreatBridge.QualityOf(enemy), enemy);
                    }

                    bool killed = enemy != null && beforeHealth > 0f && enemy.CurrentHealth <= 0f;
                    _telemetry?.RecordHit(enemy, killed, multiplier, totalCounter, appliedHealthDamage);
                    // Aktif blok isabet olayi degildir (can calma, kit, kalp, isabet darbe hissi yok): geri bildirimi
                    // AttackBlocked olgusu ve savunma plani (DefenseFeedbackPlan) verir.
                    // Bloktan sizan hasar oldurduyse oldurme geri bildirimi yine gider.
                    bool feedbackHit = !(damageResult.blockedByEnemy && enemy != null) || killed;
                    int hitIndex = feedbackHit ? swing.hitCount++ : swing.hitCount;
                    if (feedbackHit)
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
                        isParryCounter = parryCounterBonus > 0f,
                        isDashAttack = stepType == ComboStepType.DashStrike || dashCounterBonus > 0f,
                        targetClass = enemy != null ? enemy.CombatClass : EnemyCombatClass.Normal,
                        attackId = swing.attackId,
                        hitIndex = hitIndex,
                        isAccent = swing.isAccent && !guardAbsorbed,
                        stepType = stepType,
                        weaponType = swing.weaponType,
                        damageMultiplier = stats.damage > 0.0001f ? targetDamage / stats.damage : multiplier,
                        guardAbsorbed = guardAbsorbed
                    });

                    if (enemy != null && !damageResult.blockedByEnemy)
                    {
                        float staggerDuration = stats.extraStaggerOnHit;
                        bool heavyHit = multiplier >= stats.heavyHitThreshold;
                        if (heavyHit)
                            staggerDuration += stats.extraStaggerOnHeavyHit;

                        // V3 P4: silahin isabet sendelemesi de kesilme kuralina tabidir (taahhutten sonra hafif vurus irkiltmez).
                        EnemyBrain flinchTarget = enemy as EnemyBrain;
                        if (staggerDuration > 0f && (flinchTarget == null || flinchTarget.AcceptHitStagger(heavyHit)))
                            enemy.Stun(staggerDuration);
                    }

                    hitAny = true;
                    // V3 P4: aktif blok: kilic geri teper, olgu ve ceza kilidi (kalan darbeler iner; Vurgu Tempo'su verilmez).
                    if (damageResult.blockedByEnemy && enemy != null)
                    {
                        if (run != null) run.accentTempoPending = false;
                        accentTempoPending = false;
                        swing.defendedByEnemy = true;
                        ApplyEnemyDefensePunish(EnemyDefenseKind.Block, rootId, enemy, damageResult);
                        return;
                    }
                    // Vurgu Tempo'su saldiri kaydindan (kaynak saldiriyla tasinir): perk urunu Vurgu (C07/C08) ikincil
                    // kapsamda verilir: kademe XP'si ve Hazne/Taskin dolumu yok (inceleme 4, madde 5). Kalkik gardin emdigi
                    // darbe Vurgu'yu tuketmez: Tempo saldirinin ilk gercek isabetinde (AccentLanded ile ayni an).
                    bool accentPending = !guardAbsorbed && (run != null ? run.accentTempoPending : accentTempoPending);
                    if (accentPending)
                    {
                        float accentGain = run != null ? run.accentTempo : (activeAccent != null ? activeAccent.tempoGain : 0f);
                        bool accentSecondary = run != null ? run.accentTempoSecondary : activeAccentPerkSourced;
                        if (run != null) run.accentTempoPending = false;
                        accentTempoPending = false;
                        if (accentGain != 0f && TempoManager.Instance != null)
                        {
                            if (accentSecondary) PerkHooks.AddSecondaryTempo(accentGain, enemy);
                            else TempoManager.Instance.AddTempoFrom(accentGain, enemy);
                        }
                    }
                }

                IDeflectable projectile = hit.GetComponent<IDeflectable>();
                if (projectile != null && projectile.CanBeDeflected && !projectile.IsDeflected && projectile.ObjectOwner != gameObject)
                {
                    // Savurusla mermi saptirma da bir savunmadir: tehdit bir kez cozulur, odul (Tempo butcesi) olgudan gelir.
                    // V3 (P2): yalniz savunma KABUL EDILINCE sektirilir (parry'lenemez mermi savurusla geri gonderilmez) ve
                    // yon gercek temastan (oyuncudan mermiye normal) hesaplanir; atanin anlik konumuna nisan alinmaz.
                    int projectileThreat = hit.TryGetComponent<IThreatCarrier>(out var carrier) ? carrier.ThreatId : 0;
                    ThreatResolution res = CombatCore.Threats.Defend(projectileThreat, ThreatOutcome.Parried, CombatCore.Now);
                    if (res.defended || projectileThreat == 0)
                    {
                        DeflectContext context = parrySystem != null ? parrySystem.BuildDeflectContext() : DeflectContext.Default(gameObject);
                        Vector2 normal = (Vector2)hit.transform.position - (Vector2)transform.position;
                        if (normal.sqrMagnitude > 0.0001f)
                        {
                            context.useSurfaceNormal = true;
                            context.deflectSurfaceNormal = normal.normalized;
                        }
                        projectile.Deflect(context);
                    }
                    if (res.first && res.defended)
                        ThreatBridge.Publish(CombatFactKind.Parry, projectileThreat, 0f, null);
                }
        }

        void FinishAttack()
        {
            if (hitAny)
            {
                // Karsilik Gucu geri bildirimi: saldiri basina bir kez (coklu vurusta ilk isabetli savurus).
                if (counterBonus > 0f && run != null && !run.counterFeedbackShown)
                {
                    run.counterFeedbackShown = true;
                    parrySystem?.ConsumeCounter();
                    AudioManager.Play(AudioEventId.PlayerCounter, gameObject);
                    OnCounterFeedback?.Invoke(new CounterFeedbackData
                    {
                        source = counterSource,
                        multiplier = 1f + counterBonus,
                        worldPosition = transform.position
                    });
                }
            }

            if (hitAny || clashedThisSwing)
                consecutiveWhiffs = 0;

            // Kesilen (sendeleme/olum/infaz) saldiri iska degildir: ceza, kombo kaybi ve ChainLost yok.
            bool interruptedSwing = IsDead || (run != null && run.cancelled);
            if (!hitAny && !clashedThisSwing && !interruptedSwing)
            {
                AudioManager.Play(AudioEventId.PlayerWhiff, gameObject);
                _telemetry?.RecordAction(CombatActionType.Whiff, gameObject);
                consecutiveWhiffs++;
                // Ilk iska komboyu bozmaz; art arda ikincisi bozar.
                if (!forgiveFirstWhiff || consecutiveWhiffs >= 2)
                {
                    // Iskayla dagilan kombo notrdur (ComboDropped); Iblis cezasi ChainLost yalniz dusman darbesiyle kopmada.
                    if (comboIndex > 0 || comboWindowTimer > 0f)
                        CombatCore.Publish(CombatFactKind.ComboDropped, rootId);
                    ResetComboState();
                }

                if (TempoManager.Instance != null)
                {
                    float whiffPenalty = stats.whiffPenalty;
                    if (TempoManager.Instance.CurrentTier == TempoManager.TempoTier.T0)
                        whiffPenalty *= Mathf.Clamp01(whiffPenaltyScaleAtT0);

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
            // Savurus bu saldiriya baglanir (Begin icinde onceki savurus kapanir; temaslar BeginArc icinde de gelebilir).
            sweepRun = run;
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
            isAccent = isAccent,
            // Kirilma olgularini PublishHitFacts yayimlar (saldiri koku ve kalite ile); savunma denetleyicisi yayimlamaz.
            breakFactsByCaller = true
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

    /// <summary>
    /// Isabet olgulari: hedef basina saldiri basina ilk hasarli isabet HitLanded (buyukluk = can hasari), ilk isabette
    /// Vurgu, kirilma, oldurme. Ikincil hasar (jeton, kit, sok dalgasi) olgu yayimlamaz.
    /// </summary>
    private void PublishHitFacts(AttackRun run, SwingRecord swing, long rootId, EnemyBase enemy, EnemyDamageResult result,
        float appliedHealthDamage, float beforeHealth)
    {
        if (enemy == null)
            return;
        int enemyId = ThreatBridge.EntityId(enemy);
        ThreatQuality quality = ThreatBridge.QualityOf(enemy);
        HashSet<int> damaged = run != null ? run.damagedEnemies : null;

        // V3 P4: gardin emdigi darbe (aktif blok / kalkik gard) odul bandi disindadir: HitLanded ve ona bagli ritim/Vurgu/kalip
        // olgulari yok (Savunma Butcesi ilerlemesi, kalp adimi, Riposte/aciklik XP'si, dusmanin isabet serisi beslenmez). Hedef
        // isabet kumesine de yazilmaz: ayni saldirinin sonraki gercek isabeti ilk isabet sayilir.
        if (StrikeRewardRules.PaysHitReward(appliedHealthDamage, result.AbsorbedByGuard) && (damaged == null || damaged.Add(enemyId)))
        {
            CombatCore.Publish(CombatFactKind.HitLanded, rootId, appliedHealthDamage, 0, enemyId, quality, enemy);
            if (run != null && run.rhythmHit && CombatCore.Facts.TryConsume(rootId, "rhythm"))
                CombatCore.Publish(CombatFactKind.RhythmHit, rootId, run.formStepBonus, 0, enemyId, quality, enemy);
            if (run != null && Wave2XpRules.RhythmMissCounts(run.rhythmEarly, quality != ThreatQuality.None, true)
                && CombatCore.Facts.TryConsume(rootId, "rhythmMiss"))
                CombatCore.Publish(CombatFactKind.RhythmMissed, rootId, run.formStepBonus, 0, enemyId, quality, enemy);
            if (swing != null && swing.isAccent && CombatCore.Facts.TryConsume(rootId, "accent"))
            {
                CombatCore.Publish(CombatFactKind.AccentLanded, rootId, appliedHealthDamage, 0, enemyId, quality, enemy);
                // Kalip tamamlama: vurgu gercek bir hedefe indi. Zorlu kalip (en az 4 nota ya da Es) ayrica; defter ayni
                // kok ve agac icin en yuksek odulu verir (12 + fark 10), iki kez vermez.
                CombatCore.Publish(CombatFactKind.PatternCompleted, rootId, appliedHealthDamage, 0, enemyId, quality, enemy);
                ComboNote[] notes = swing.accentPattern != null ? swing.accentPattern.notes : null;
                if (notes != null && PerkMath.IsHardPattern(notes.Length, System.Array.IndexOf(notes, ComboNote.Es) >= 0))
                    CombatCore.Publish(CombatFactKind.HardPatternCompleted, rootId, appliedHealthDamage, 0, enemyId, quality, enemy);
            }
        }

        // Kirilmalar: tek yayimci burasidir (payload.breakFactsByCaller); her kirilma sonuc bayragindan tam bir olgu.
        if (result.guardBroke)
            CombatCore.Publish(CombatFactKind.GuardBroken, rootId, result.appliedGuardDamage, 0, enemyId, quality, enemy);
        if (result.balanceBroke)
            CombatCore.Publish(CombatFactKind.BalanceBroken, rootId, result.appliedStabilityDamage, 0, enemyId, quality, enemy);

        if (beforeHealth > 0f && enemy.CurrentHealth <= 0f && CombatCore.Facts.TryConsume(rootId, "kill:" + enemyId))
            CombatCore.Publish(CombatFactKind.Kill, rootId, beforeHealth, 0, enemyId, quality, enemy);
    }

    private void BeginOlcuAccent(long rootId = 0)
    {
        activeAccent = null;
        activeAccentPattern = null;
        activeAccentPerkSourced = false;
        accentTempoPending = false;
        olcuTracker ??= ComboPatternTracker.EnsureFor(gameObject);
        if (olcuTracker == null) return;
        activeAccent = olcuTracker.ConsumeAccentForAttack(out ComboPattern pattern, rootId);
        if (activeAccent == null) return;
        activeAccentPattern = pattern;
        activeAccentPerkSourced = olcuTracker.LastAccentPerkSourced;
        accentTempoPending = activeAccent.tempoGain != 0f;
        if (pattern != null)
            CombatCallout.ShowDynamic(CalloutCatalog.ComboPrefix, transform.position + Vector3.up * 1.6f,
                pattern.displayName.ToUpper(new System.Globalization.CultureInfo("tr-TR")), TempoUITheme.Cyan);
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
        // Iska olgusu saldiri basina bir kez (coklu vurusun tek tek savuruslari degil).
        if (StrikeRewardRules.IsWhiff(record.swung, record.anyHit, record.clashed, record.defendedByEnemy) && record.rootId != 0)
            CombatCore.Publish(CombatFactKind.AttackWhiffed, record.rootId);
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
        CombatCore.RemoveFactListener(HandleFact);
        FlushLiveSwings();
    }

    /// <summary>
    /// Gelen hasara (form emiliminden sonra, azaltma birlesiminden ONCE) uygulanan degistirici ekler. Hasar AZALTMASI icin
    /// kullanilmaz: azaltma AddIncomingDamageReduction ile tek birlesime girer (%75 tavan).
    /// </summary>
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

    /// <summary>
    /// Gelen hasar azaltma kaynagi (0..1) ekler: her hasarli darbede bir kez sorulur, deger istatistik ve perk azaltmalariyla
    /// PerkHooks.ModifyIncomingDamage'da tek kez birlesir (EffectMath tavani). Tek kullanimlik kaynak sorulunca kendini tuketir.
    /// </summary>
    public void AddIncomingDamageReduction(System.Func<float> source)
    {
        if (source != null && !incomingDamageReductions.Contains(source))
            incomingDamageReductions.Add(source);
    }

    public void RemoveIncomingDamageReduction(System.Func<float> source)
    {
        if (source != null)
            incomingDamageReductions.Remove(source);
    }

    private AttackMotion AccentMotionOr(AttackMotion fallback)
    {
        return activeAccent != null && activeAccent.motion != AttackMotion.Auto ? activeAccent.motion : fallback;
    }

    /// <summary>Savurus yayinin acisi (derece): elle verilen deger, yoksa silahin kendi yayi.</summary>
    public float GetAttackArcDegrees()
    {
        if (sweepArcOverride > 0f)
            return sweepArcOverride;
        return currentWeapon != null ? Mathf.Max(10f, GetResolvedWeaponStats().arcDegrees) : 90f;
    }

    /// <summary>
    /// Nisan miknatisi (yalniz yon). Farenin gosterdigi yonun yakininda (silah yayi + ek koni) canli dusman varsa yonu ona
    /// dogru en cok aimAssistDegrees kadar cevirir. Fareyle bambaska bir yere nisan alindiysa dokunmaz. V3: adim artik
    /// buradan atilmaz; saldiri yurumesi taahhutte uygulanir ve miknatis onun mesafesini yalniz sinir icinde duzeltir.
    /// </summary>
    private Vector2 ApplyAimAssist(Vector2 aim, float reach, float arcDegrees)
    {
        if (aim.sqrMagnitude < 0.0001f) return aim;
        aim.Normalize();
        if (aimAssistDegrees <= 0f) return aim;
        if (!TryFindAssistTarget(aim, reach, arcDegrees, Mathf.Max(0f, attackStepMaxDistance), out Vector2 delta))
            return aim;

        Vector2 toTarget = delta.normalized;
        float signed = Vector2.SignedAngle(aim, toTarget);
        float turn = Mathf.Clamp(signed, -aimAssistDegrees, aimAssistDegrees);
        aim = (Vector2)(Quaternion.Euler(0f, 0f, turn) * aim);
        return aim.normalized;
    }

    /// <summary>
    /// Miknatisin hedefi: yonun yakininda (silah yayi + ek koni), erisim + extraRadius + 0.5 icinde, once aciya sonra
    /// mesafeye gore en iyi canli dusman. Oyuncu ayari (Ayarlar > Nisan yardimi) kapaliysa hedef yok.
    /// </summary>
    private bool TryFindAssistTarget(Vector2 aim, float reach, float arcDegrees, float extraRadius, out Vector2 bestDelta)
    {
        bestDelta = Vector2.zero;
        if (aim.sqrMagnitude < 0.0001f || !TempoSettings.AimAssist) return false;
        aim.Normalize();

        float searchRadius = reach + Mathf.Max(0f, extraRadius) + 0.5f;
        var filter = new ContactFilter2D { useLayerMask = true, layerMask = enemyLayers, useTriggers = true };
        int count = Physics2D.OverlapCircle(transform.position, searchRadius, filter, aimAssistBuffer);

        float cone = arcDegrees * 0.5f + Mathf.Max(0f, aimAssistExtraCone);
        bool found = false;
        float bestScore = float.MaxValue;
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
                bestDelta = delta;
                found = true;
            }
        }
        return found;
    }

    /// <summary>
    /// V3 Hazirlikta yon duzeltme (tasarim 5; plan bolum 3: en cok 540 derece/sn, silah carpaniyla): saldiri yonu fareye
    /// (miknatisli) sinirli hizla doner. Taahhutten sonra kilitlidir (CommitAttack). Yalniz suren, taahhut edilmemis saldiri.
    /// </summary>
    private void SteerPrepAim(Vector2 mouseAim, float dt)
    {
        AttackRun run = currentRun;
        if (run == null || run.committed || run.cancelled || IsDead)
            return;
        ActionTimeline lane = CombatCore.Actions.Hand;
        if (!lane.Running || lane.Serial != run.serial || !PlayerMotionRules.CanSteerAttack(CombatCore.Actions, CombatCore.Now))
            return;
        WeaponResolvedStats st = GetResolvedWeaponStats();
        float reach = currentWeapon != null ? st.attackOffset + st.range : 1.5f;
        Vector2 target = ApplyAimAssist(mouseAim, reach, GetAttackArcDegrees());
        float maxDegrees = Mathf.Max(0f, run.prepTurnDegreesPerSecond) * Mathf.Max(0f, dt);
        DefenseSector.Steer(lockedAttackAim.x, lockedAttackAim.y, target.x, target.y, maxDegrees, out float x, out float y);
        if (x * x + y * y > 0.0001f)
            lockedAttackAim = new Vector2(x, y).normalized;
        if (actionFacingDuringAttack)
        {
            facingController ??= GetComponent<IsoFacingController>();
            facingController?.SetActionFacingOverride(lockedAttackAim, 0.1f);
        }
    }

    /// <summary>
    /// Suren saldirinin yonu (hareket durumunun "saldiri yonunun tersine" olcusu ve gorseller icin): Hazirlikta donen,
    /// taahhutten sonra kilitli yon; saldiri yoksa nisan yonu.
    /// </summary>
    public Vector2 AttackAimDirection => Time.time < lockedAttackAimUntil ? lockedAttackAim : currentAimDir;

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

    /// <param name="impactLead">Basistan etkin evrenin (darbenin) baslangicina kadar sure; animasyon darbe karesini buna hizalar.</param>
    /// <param name="commandAim">Komut anindaki nisan (tampondan cikan saldiri); sifirsa simdiki fare yonu.</param>
    private void BeginActionFacing(float duration, ComboStepType stepType, AttackMotion motion, float impactLead, Vector2 commandAim)
    {
        float lockDuration = Mathf.Max(0.01f, duration);
        BeginSwingRecord(stepType); // saldiri kimligi: bu cagri saldiri basina bir kez gelir
        // Hareket sekli: adimda belirtilmediyse atilma vurusu saplama, digerleri sirayla sag-sol.
        if (motion == AttackMotion.Auto && stepType == ComboStepType.DashStrike) motion = AttackMotion.Thrust;
        CurrentAttackMotion = AttackMotionUtility.Resolve(motion, false, ref attackMotionAlternate);
        lockedAttackAimUntil = 0f;
        currentAimDir = commandAim.sqrMagnitude > 0.0001f ? commandAim.normalized : ReadMouseAimDirection(currentAimDir);
        {
            WeaponResolvedStats aimStats = GetResolvedWeaponStats();
            float reach = currentWeapon != null ? aimStats.attackOffset + aimStats.range : 1.5f;
            float lead = Mathf.Max(0f, impactLead);
            // K49: animasyonun hizalandigi an beklenen ILK temastir (eskiden savurusun yarisi: dar yayda ve atilma
            // vurusunda gorsel darbe gercek temastan ~0,07 sn sonra geliyordu). Mekanik saat degismez.
            currentImpactTime = WeaponContactTiming.ExpectedContact(lead, sweepDuration, GetAttackArcDegrees(),
                stepType == ComboStepType.DashStrike);
            currentAimDir = ApplyAimAssist(currentAimDir, reach, GetAttackArcDegrees());
            lockedAttackAim = currentAimDir;
            // Hazirlikta yon fareye sinirli hizla doner (SteerPrepAim); taahhut kilidi takip sonuna uzatir (CommitAttack).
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

        // V3 (tasarim 5): ikili "N sn yurume kilidi" kalkti (lockMovementDuringAttack / attackActionLockDuration artik
        // hareketi kilitlemez). Saldirida serbest hareket El seridinin alt evresinden olceklenir (PlayerMotionRules), yer
        // degistirmeyi saldirinin kendi yurumesi yapar (CommitAttack).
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
        if (IsDead)
            return;

        // Ertelenmis takas darbesi temas aninda BUTUN bu kapilardan gecmisti (CanTakeHitNow): sonradan kazanilan ilgisiz
        // dokunulmazlik (infaz, baska dusmanla carpisma korumasi, baska darbenin hasar korumasi, Dash) onu yutamaz.
        // Yalniz ayni tehdidin takas sonucu ya da olum/yok olma iptal eder (ThreatLedger.CheckDeferred; inceleme 3, madde 5).
        if (!applyingDeferredHit)
        {
            if (finisherDamageImmune)
                return;

            // V3 P5: Clash genel dokunulmazlik vermez (diger dusmanlar sirf Clash yasaniyor diye durmaz); carpisilan rakibin
            // kendi vurusu BladeClash.IsProtectedFrom ile ayrica korunur.

            if (Time.time < nextDamageTime)
                return;

            PlayerController playerController = GetComponent<PlayerController>();
            if (playerController != null && playerController.IsInvulnerable)
                return;
        }

        // Form: Iblis Kanli Kabul hasarin bir kismini emer ve tempo cezasini kaldirir.
        bool skipTempoPenalty = false;
        if (formController != null)
            amount = formController.ModifyIncomingDamage(amount, out skipTempoPenalty);

        // Disaridan kaydedilen hasar degistiriciler (silah kiti, yemin): kayit sirasiyla, azaltma birlesiminden ONCE.
        // Azaltma kaynagi buraya degil AddIncomingDamageReduction'a yazilir (tek birlesim, %75 tavan).
        for (int i = 0; i < incomingDamageModifiers.Count; i++)
        {
            System.Func<float, float> modifier = incomingDamageModifiers[i];
            if (modifier != null)
                amount = Mathf.Max(0f, modifier(amount));
        }

        // Gelen hasarin tek birlesimi (inceleme 4, madde 3): istatistik, perk davranislari ve dis azaltmalar (Nabiz Durus
        // jetonu) EffectMath ile bir kez birlesir (%75 tavan); olumcul darbe kurtarmasi (H10) birlesik sonuctan sonra.
        incomingReductionScratch.Clear();
        if (amount > 0f)
            for (int i = 0; i < incomingDamageReductions.Count; i++)
            {
                System.Func<float> source = incomingDamageReductions[i];
                float r = source != null ? source() : 0f;
                if (r > 0f) incomingReductionScratch.Add(r);
            }
        // V3 Kanli Durus (tasarim 7): yonlu kismi hasar azaltma ayni birlesime girer (EffectMath tavani; cift azaltma yok).
        // Gardi kiran isabet (PlayerGuardRules.ApplyBreak): kapasitenin karsilamadigi kisim korunmadan gecer; oran ham
        // hasara dogrudan uygulanir (azaltma degil, gardin ortmedigi pay), kalan azaltmalar ustune birlesir.
        if (amount > 0f && incomingThreatId != 0)
        {
            ThreatRecord guardRecord = CombatCore.Threats.Get(incomingThreatId);
            if (guardRecord != null && guardRecord.outcome == ThreatOutcome.Guarded && guardRecord.partialDamage)
            {
                if (guardRecord.guardBroke)
                    amount *= Mathf.Clamp01(guardRecord.guardBreakDamage01);
                else
                    incomingReductionScratch.Add(Mathf.Clamp01(CombatCore.Actions.Rules.bloodStanceDamageReduction));
            }
        }
        amount = PerkHooks.ModifyIncomingDamage(amount, incomingThreatId, incomingReductionScratch);

        nextDamageTime = Time.time + 0.2f;

        currentHealth -= amount;
        _telemetry?.RecordDamageTaken(amount);
        PublishDamageTaken(amount);
        AudioManager.Play(AudioEventId.PlayerDamageTaken, gameObject);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (DamagePopupManager.Instance != null && amount > 0f)
        {
            // Oyuncunun aldigi hasar: kirmizi sayi (dusmana verilen sarilardan ayrilsin). Number turu "Hasar sayilari" ayarina uyar.
            CombatCallout.Show(CalloutCatalog.PlayerDamage, transform.position + Vector3.up * 1.2f, $"-{Mathf.CeilToInt(amount)}");
            DamagePopupManager.Instance.CreateHitParticle(transform.position);
            // Kizil kivilcim ve beyaz siluet: hasar aninin govdede okunmasi (yon bilinmedigi icin nisanin tersine).
            HitSpray.EmitOnPlayer(transform.position, -currentAimDir, maxHealth > 0f ? amount / maxHealth * 4f : 0.5f);
            ModelHitFlash.Flash(gameObject, new Color(1f, 0.35f, 0.35f), 0.06f, -currentAimDir);
        }

        if (amount > 0f)
        {
            // Hissiyat: sarsinti ve agir darbede kisa duraklama ImpactDirector'da (darbenin can yuzdesine gore).
            float fraction = maxHealth > 0f ? amount / maxHealth : 0.1f;
            ImpactDirector.PlayerHurt(fraction, currentHealth > 0f, transform.position);
        }

        if (TempoManager.Instance != null && amount > 0f && !skipTempoPenalty)
            TempoManager.Instance.ApplyDamagePenalty();

        if (currentHealth <= 0f)
            Die();
    }

    /// <summary>
    /// Tehdit kimligi bilinen hasar (ThreatBridge.ApplyHit): Kanli Kabul ve hasar olgusu tehdidi okur.
    /// bloodFirst: Kanli Kabul bu tehdidi ilk kez karsiladi (odul bir kez).
    /// </summary>
    /// <param name="deferredHit">Takas penceresi icin ertelenmis darbe (ThreatBridge): temas aninda kapilardan gecmistir.</param>
    public void TakeThreatDamage(float amount, int threatId, bool bloodFirst, EnemyBase attacker, bool deferredHit = false)
    {
        int previousThreat = incomingThreatId;
        bool previousBlood = incomingBloodFirst;
        bool previousDeferred = applyingDeferredHit;
        incomingThreatId = threatId;
        incomingBloodFirst = bloodFirst;
        applyingDeferredHit = deferredHit;
        try { TakeDamage(amount); }
        finally
        {
            incomingThreatId = previousThreat;
            incomingBloodFirst = previousBlood;
            applyingDeferredHit = previousDeferred;
        }
    }

    private bool applyingDeferredHit;

    private void PublishDamageTaken(float amount)
    {
        if (amount <= 0f)
            return;
        ThreatRecord record = CombatCore.Threats.Get(incomingThreatId);
        bool heavy = (maxHealth > 0f && amount >= maxHealth * 0.15f) || (record != null && record.info.weight != ThreatWeight.Light);
        CombatCore.Counter.OnDamageTaken(heavy);
        CombatCore.Actions.BreakFocus(CombatCore.Now);
        if (record != null)
            ThreatBridge.Publish(heavy ? CombatFactKind.HeavyDamageTaken : CombatFactKind.DamageTaken, incomingThreatId, amount, null);
        else
            CombatCore.Publish(heavy ? CombatFactKind.HeavyDamageTaken : CombatFactKind.DamageTaken, CombatCore.Facts.NewRoot(), amount);

        // Dash sonrasi tuzak cezasi (Dash -3) artik yakalanma aninda TrapArea'da karar verilir (zehir vuruslari ceza uretmez).

        BreakDemonChainOnHit(record, amount);
    }

    /// <summary>
    /// Iblis sonsuz zinciri gercek bir dusman darbesiyle kopar (belge 4.3 "dusman mudahalesiyle zincir kombo kaybi", Iblis -3).
    /// Kanli Kabul'un karsiladigi darbe koparmaz. Tehdit basina bir ChainLost; kombo penceresi kapanir, suren saldiri
    /// kapanista pencere acmaz (tur birikimi sonraki saldirida I04 tasimasiyla sifirlanir).
    /// </summary>
    private void BreakDemonChainOnHit(ThreatRecord record, float amount)
    {
        HeroFormProfile profile = HeroFormTuning.Active;
        bool realThreat = record != null && record.info.quality != ThreatQuality.None;
        bool live = comboWindowTimer > 0f || (currentRun != null && !currentRun.sequenceClosed);
        // V3: yonlu Kanli Kabul. Yalniz bu tehdit gercekten kabul edildiyse (yanlis yon zinciri koparir); kimliksiz darbe
        // kabul edilemez (HeroFormController.ModifyIncomingDamage).
        bool blood = record != null && record.outcome == ThreatOutcome.BloodAccepted;
        if (!Wave2XpRules.ChainBreaksOnHit(profile.endlessCombo, formComboLoops, comboIndex, live, realThreat, blood, amount))
            return;
        if (currentRun != null) currentRun.chainBroken = true;
        ResetComboState();
        if (CombatCore.Facts.TryConsume(ThreatBridge.RootOf(incomingThreatId), "chainLost"))
            ThreatBridge.Publish(CombatFactKind.ChainLost, incomingThreatId, formComboLoops, null);
    }

    public void UpdateHealthUI()
    {
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void Heal(float amount)
    {
        if (amount <= 0f)
            return;

        // Perk kancasi: muhurlu can kapasitesi (doldurulamaz) ve fazla iyilesmenin islenmesi; tavan doluysa iyilesme yok.
        float ceiling = PerkHooks.HealCeiling(maxHealth);
        if (currentHealth >= maxHealth)
        {
            PerkHooks.ModifyHeal(amount * PerkStats.Get(PerkStat.HealReceivedMult), 0f);
            return;
        }

        // Alinan iyilestirme carpani (H04 Insanligin Atesi: dusuk canda).
        amount *= PerkStats.Get(PerkStat.HealReceivedMult);
        amount = PerkHooks.ModifyHeal(amount, Mathf.Max(0f, ceiling - currentHealth));
        if (amount <= 0f || currentHealth >= ceiling)
            return;

        currentHealth = Mathf.Min(currentHealth + amount, ceiling);
        UpdateHealthUI();
        AudioManager.Play(AudioEventId.PlayerHeal, gameObject);

        if (amount >= 1f)
            CombatCallout.Show(CalloutCatalog.PlayerHeal, transform.position + Vector3.up, $"+{amount}");
    }

    /// <summary>
    /// Bilincli can bedeli (perk feda etkileri): hasar DEGILDIR. Olgu, Tempo cezasi, Karsilik kaybi, XP ya da "hasar alma"
    /// odulu uretmez; can en az minRemaining kalir. Donen deger gercekten odenen candir (yetmiyorsa 0, hicbir sey odenmez).
    /// </summary>
    public float PayHealthCost(float amount, float minRemaining = 1f)
    {
        if (IsDead || PlayerHealthRules.CostPayable(currentHealth, amount, minRemaining) <= 0f)
            return 0f;
        currentHealth -= amount;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        return amount;
    }

    /// <summary>Muhurlu kapasite icin: can, verilen tavanin ustundeyse tavana indirilir (hasar degil; olgu/ceza yok).</summary>
    public float ClampHealthTo(float ceiling)
    {
        if (IsDead)
            return 0f;
        float clamped = PlayerHealthRules.ClampTo(currentHealth, ceiling);
        if (clamped >= currentHealth)
            return 0f;
        float removed = currentHealth - clamped;
        currentHealth = clamped;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        return removed;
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

        if (ModalUIManager.HasOpenModal || GameplayInputBlock.Blocked)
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
        // Suren infaz (ertelenmis olumcul darbe dokunulmazligi gecebilir) burada iptal edilir: hareket, hasar adimlari ve
        // odul olgulari durur; hareket kilidi ve Tempo baskilamasi tek kapanis yolundan birakilir (inceleme 4, madde 2).
        finisherController?.Cancel();
        finisherDamageImmune = true;
        isSwinging = false;
        swingEndTime = 0f;
        attackActionEndTime = 0f;
        // Olum: acik savurus hemen kapanir (sonraki karede isabet yok), iki eylem seridi de kesilir (yarida kalan hazirlik
        // darbe uretmez). Olay dagitimi ic ice bir cagrida ertelense de savurus burada kapanmis olur.
        InterruptRun(currentRun);
        if (sweepRun != null && sweepRun != currentRun) InterruptRun(sweepRun);
        PlayerActionDriver.InterruptAll(gameObject);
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

        // Acik savurus (kesilmemis saldiriya ait) ya da zaman cizgisinde islenmis ama bicagi henuz cikmamis darbe.
        bool swinging = bladeSweep != null && bladeSweep.IsActive && (sweepRun == null || !sweepRun.cancelled);
        bool pending = TryLiveStrikeTime(CombatCore.Now, out float liveImpact);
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

        timeToImpact = swinging ? 0f : liveImpact;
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
        // Muhurlu tavan (Kizil Ahit) iadede de gecerli: Heal ile ayni tavan.
        currentHealth = PlayerHealthRules.Refund(currentHealth, amount, PerkHooks.HealCeiling(maxHealth));
        UpdateHealthUI();
    }

    /// <summary>Kilic carpismasi bu savurusu bitirdi: kombo ve tempo bos savurma cezasi almaz.</summary>
    public void NotifyBladeClash()
    {
        clashedThisSwing = true;
        if (currentSwing != null && !currentSwing.raised)
            currentSwing.clashed = true;
    }

    /// <summary>
    /// Eski cagiranlar icin dis karsi saldiri bonusu: Karsilik Gucu'ne toplanmadan (en buyugu) yazilir. Saldiri basinda
    /// tuketildigi icin ayni saldiri sirasinda verilen bonus o saldiriyi buyutemez, sonrakine kalir (kendini besleme yok).
    /// </summary>
    public void GrantExternalCounterBonus(float bonus, CounterFeedbackSource source)
    {
        if (bonus <= 0f)
            return;

        if (CombatCore.Counter.AddExternal(bonus, CombatCore.Now) > 0f)
            counterSource = source;
    }

    public void ResetComboState()
    {
        comboIndex = 0;
        comboWindowTimer = 0f;
        OnComboChanged?.Invoke(0, ComboLength);
    }

    public void SetFinisherActive(bool active)
    {
        finisherActive = active;
        if (active)
            attackLockedUntil = Time.time + 0.15f;
    }

    public void SetFinisherDamageImmune(bool active)
    {
        finisherDamageImmune = active;
    }

    public void NotifyFinisherSkillTriggered()
    {
        _telemetry?.RecordAction(CombatActionType.Skill, gameObject);
        finisherRoot = CombatCore.Facts.NewRoot();
    }

    public void RecordFinisherHit(EnemyBase enemy, bool killed, float damage)
    {
        if (IsDead) return; // olu oyuncunun infazi odul olgusu uretmez
        _telemetry?.RecordHit(enemy, killed, 1f, 0f, damage);
        // Infaz birincil olgulari: infaz basina bir Execution; gercek hasar ilerleme sayilir.
        if (finisherRoot == 0)
            finisherRoot = CombatCore.Facts.NewRoot();
        if (enemy != null)
        {
            int enemyId = ThreatBridge.EntityId(enemy);
            ThreatQuality quality = ThreatBridge.QualityOf(enemy);
            if (CombatCore.Facts.TryConsume(finisherRoot, "execution"))
                CombatCore.Publish(CombatFactKind.Execution, finisherRoot, damage, 0, enemyId, quality, enemy);
            if (damage > 0f && CombatCore.Facts.TryConsume(finisherRoot, "hit:" + enemyId))
                CombatCore.Publish(CombatFactKind.HitLanded, finisherRoot, damage, 0, enemyId, quality, enemy);
            if (killed && CombatCore.Facts.TryConsume(finisherRoot, "kill:" + enemyId))
                CombatCore.Publish(CombatFactKind.Kill, finisherRoot, damage, 0, enemyId, quality, enemy);
        }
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
    /// <summary>Dusmanin gardi darbeyi emdi ve kirilmadi (can hasari 0 ya da sizinti). Isabet odulu yok; kit kurallari okur (S14).</summary>
    public bool guardAbsorbed;
}
