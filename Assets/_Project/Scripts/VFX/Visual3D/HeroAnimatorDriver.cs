using UnityEngine;

/// <summary>
/// Kahramanin 3D Animator'unu 2D oynanis durumlarindan surer (oynanis kodu animasyona bagli degil).
///
/// Saldirilar: kahramanin silah turune gore CombatAnimationLibrarySO'dan set secilir; saldirinin hareket sekline
/// (PlayerAttackFeedbackData.motion) ve kombo adimina uyan klip CombatAnimationPlayer ile Controller'in ustunde oynar.
/// Kutuphane ya da klip yoksa Controller'daki Attack1-3 durumlarina duser (1 sagdan sola, 2 soldan saga, 3 yukaridan).
///
/// Carpisma: ClashChoreography iki tarafin hareketine bakip tepkiyi secer; varsa tepki klibi, yoksa prosedurel poz oynar.
///
/// Controller parametreleri (HeroAnimatorSetup menusu ayni adlarla kurar):
///   float Speed, int AttackIndex, float AttackSpeed, trigger Attack/Parry/Dodge/Hit/IdleVariant, int IdleVariantIndex, bool Dead.
/// </summary>
public class HeroAnimatorDriver : MonoBehaviour
{
    /// <summary>
    /// Durus katmani anahtari (varsayilan KAPALI; dilim acar). Tek basina yetmez: etkin kapi <see cref="StanceLayerActive"/>.
    /// </summary>
    public static bool StanceLayerEnabled = false;

    /// <summary>
    /// Etkin kapi: anahtar acik VE dilim etkin. Kapaliyken durus klipleri, hiz koruyan harman ve genis darbe siniri hic
    /// calismaz; davranis eskisiyle aynidir (dilimde eski gorunume gecildiginde de kapanir).
    /// </summary>
    public static bool StanceLayerActive => StanceLayerEnabled && AstralSlice.Active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStanceGate() => StanceLayerEnabled = false;

    public Animator animator;
    public PlayerController controller;
    public PlayerCombat combat;
    public ParrySystem parry;
    public Rigidbody2D body;
    public CombatAnimationPlayer clipPlayer;

    [Tooltip("Bu hizda (oyun birimi/sn) kosu animasyonu tam oynar.")]
    public float runSpeedReference = 6f;
    [Tooltip("Controller'daki saldiri klibinin varsayilan suresi (sn); oyundaki saldiri suresine gore hizlandirilir.")]
    public float attackClipSeconds = 0.9f;
    [Tooltip("Setten gelen saldiri klibinde darbe, saldiri basladiktan en gec bu kadar sonra gelir (sn).")]
    public float maxImpactDelay = 0.16f;
    [Tooltip("Bekleme varyasyonu araligi (sn).")]
    public Vector2 idleVariantInterval = new Vector2(6f, 11f);

    [Header("Atilma izi")]
    [Tooltip("Bu hizin ustunde (kacis, atilma) modelin arkasinda isik izi cikar.")]
    public float dashTrailSpeed = 9f;
    public Color dashTrailColor = new Color(0.13f, 0.83f, 0.93f, 0.75f);

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int AttackId = Animator.StringToHash("Attack");
    private static readonly int AttackIndexId = Animator.StringToHash("AttackIndex");
    private static readonly int AttackSpeedId = Animator.StringToHash("AttackSpeed");
    private static readonly int ParryId = Animator.StringToHash("Parry");
    private static readonly int DodgeId = Animator.StringToHash("Dodge");
    private static readonly int HitId = Animator.StringToHash("Hit");
    private static readonly int DeadId = Animator.StringToHash("Dead");
    private static readonly int IdleVariantId = Animator.StringToHash("IdleVariant");
    private static readonly int IdleVariantIndexId = Animator.StringToHash("IdleVariantIndex");

    private int attackCount;
    private float lastHealth = -1f;
    private float nextIdleVariant;
    private TrailRenderer dashTrail;
    private static Material dashTrailMaterial;
    private HeroWeaponSocket weaponSocket;

    private void Awake()
    {
        Transform root = transform.root;
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (controller == null) controller = root.GetComponentInChildren<PlayerController>(true);
        if (combat == null) combat = root.GetComponentInChildren<PlayerCombat>(true);
        if (parry == null) parry = root.GetComponentInChildren<ParrySystem>(true);
        if (body == null) body = root.GetComponentInChildren<Rigidbody2D>(true);
        if (clipPlayer == null) clipPlayer = GetComponent<CombatAnimationPlayer>();
        if (clipPlayer == null) clipPlayer = gameObject.AddComponent<CombatAnimationPlayer>();
        if (clipPlayer.animator == null) clipPlayer.animator = animator;
        // Gorunurluk (kenar isigi + zemin halkasi): prefab'da yoksa varsayilan ayarlarla eklenir.
        if (GetComponent<HeroPresence>() == null) gameObject.AddComponent<HeroPresence>();
        // Asset Studio: el soketleri + takili silah gorseli (katalog yoksa eski Hero_Sword kalir).
        weaponSocket = HeroWeaponSocket.EnsureFor(this);
        ScheduleIdleVariant();
    }

    private void OnEnable()
    {
        if (combat != null)
        {
            combat.OnAttackStarted += HandleAttack;
            combat.OnHealthChanged += HandleHealth;
        }
        if (parry != null) parry.OnParryStarted += HandleParry;
        if (parry != null) parry.OnParryFail += HandleParryWhiff;
        if (controller != null) controller.OnDodgeStarted += HandleDodge;
        BladeClash.OnClashResolved += HandleClash;
        // Surucu calisma aninda eklenir (PlayerCombat da ayni EnsureFor'u kullanir): yoksa simdi eklenir.
        if (actionDriver == null && controller != null) actionDriver = PlayerActionDriver.EnsureFor(controller.gameObject);
        if (actionDriver != null) actionDriver.OnGuardChanged += HandleGuardChanged;
        CombatCore.AddFactListener(HandleDefenseFact);
    }

    private void OnDisable()
    {
        if (combat != null)
        {
            combat.OnAttackStarted -= HandleAttack;
            combat.OnHealthChanged -= HandleHealth;
        }
        if (parry != null) parry.OnParryStarted -= HandleParry;
        if (parry != null) parry.OnParryFail -= HandleParryWhiff;
        if (controller != null) controller.OnDodgeStarted -= HandleDodge;
        BladeClash.OnClashResolved -= HandleClash;
        if (actionDriver != null) actionDriver.OnGuardChanged -= HandleGuardChanged;
        CombatCore.RemoveFactListener(HandleDefenseFact);
    }

    // ═══════════ V3 savunma geri bildirimi (P2; ayri klip yok, mevcut Parry durumu + prosedurel pozlar) ═══════════

    private PlayerActionDriver actionDriver;

    /// <summary>Gard / Kanli Durus basladi: Controller'in bloklama (Parry) pozu. Tutma klibi yok; poz Parry durumundan gelir.</summary>
    private void HandleGuardChanged(bool started)
    {
        if (!started || animator == null) return;
        if (PlayStanceAction(StanceKind.Guard, 0.06f, 0.2f)) return;
        YieldToController(0.8f);
        if (clipPlayer != null) clipPlayer.StopClip();
        animator.SetTrigger(ParryId);
    }

    /// <summary>Bos kapanan Parry penceresi: bicak asagi duser (bosa savunma okunur).</summary>
    private void HandleParryWhiff()
    {
        if (clipPlayer != null) clipPlayer.PlayReaction(ClashReaction.BladeDown, 0.45f);
    }

    /// <summary>
    /// Gard isabeti tok bir geri sekme (agir isabette sarsilma), yanlis yon savunma sarsilma pozu. Yalniz oyuncunun birincil
    /// olgulari; oynanis buna bagli degil.
    /// </summary>
    private void HandleDefenseFact(CombatFact f)
    {
        if (clipPlayer == null || !f.IsPrimary) return;
        switch (f.kind)
        {
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry:
            case CombatFactKind.BloodAccept:
                PlayContextualDefense(f);
                break;
            case CombatFactKind.Guarded:
            {
                ThreatRecord r = CombatCore.Threats.Get(f.threatId);
                bool heavy = r != null && r.info.force == ThreatForce.Heavy;
                clipPlayer.PlayReaction(heavy ? ClashReaction.Stagger : ClashReaction.RecoilBack, heavy ? 0.9f : 0.5f);
                break;
            }
            case CombatFactKind.ParryWrongDirection:
            case CombatFactKind.BloodAcceptFailed:
                clipPlayer.PlayReaction(ClashReaction.Stagger, 0.55f);
                break;
            case CombatFactKind.PlayerGuardBroken:
                clipPlayer.PlayReaction(ClashReaction.Stagger, 1.1f);
                break;
            // V3 P4: dusmanin aktif savunmasi: blokta kilic geri seker, Parry'de bicak yukari firlar, Perfect'te sarsilma.
            case CombatFactKind.AttackBlocked:
                clipPlayer.PlayReaction(ClashReaction.RecoilBack, 0.75f);
                break;
            case CombatFactKind.AttackParriedByEnemy:
                clipPlayer.StopClip();
                clipPlayer.PlayReaction(ClashReaction.BladeUp, 0.9f);
                break;
            case CombatFactKind.AttackPerfectParriedByEnemy:
                clipPlayer.StopClip();
                clipPlayer.PlayReaction(ClashReaction.Stagger, 1.2f);
                break;
        }
    }

    // ═══════════ baglamsal savunma (yol haritasi 2D; Docs/design/parry-animasyonlari.md) ═══════════

    /// <summary>Son baglamsal savunmanin secimi (test ve hata ayiklama icin; oynanis okumaz).</summary>
    public string LastDefenseMove { get; private set; } = string.Empty;
    public float LastDefenseSpeed { get; private set; }
    public float LastDefenseLimit { get; private set; }
    public float LastDefenseStart { get; private set; }

    /// <summary>
    /// Savunma TUTTUGU an: basista oynayan genel Parry klibinin yerine dusmana, saldirinin yonune ve agirligina gore
    /// secilen karsilama hareketi. Yalniz gorunus: kural okunur, hicbiri degismez. Karsilama bolumu bir sonraki
    /// savunmanin yasal oldugu ana kadar biter; hareket baslayinca klip birakilir, her yeni eylem klibi zaten keser.
    /// Eslesme ya da klip yoksa hicbir sey yapilmaz (bugunku genel Parry klibi surer).
    /// </summary>
    private void PlayContextualDefense(CombatFact f)
    {
        LastDefenseMove = string.Empty;
        if (clipPlayer == null || combat == null || !StanceLayerActive) return;
        var library = CombatAnimationLibrarySO.Instance;
        if (library == null) return;
        DefenseAnimContext ctx = DefenseContext(f);
        DefenseAnimationRule rule = DefenseAnimationMatch.Resolve(library.DefenseRules, ctx);
        if (rule == null) return;
        var set = CurrentSet(combat.currentWeapon != null ? combat.currentWeapon.weaponType : WeaponType.Unknown);
        string key = weaponSocket != null ? weaponSocket.CurrentAnimationKey : null;
        DefenseAnimationEntry entry = set != null ? set.FindDefense(rule.move, key) : null;
        if (entry == null || entry.clip == null) return;
        ActionRules rules = CombatCore.Actions != null ? CombatCore.Actions.Rules : null;
        float limit = DefenseAnimationMatch.LimitSeconds(rules, ctx.kind);
        // Yalniz gorsel: klip kok hareketi tasimaz (Animator applyRootMotion kapali, model 2D govdenin ustunde gorunus),
        // kolider, hurtbox, yon ve ActionResolver'a hicbir sey yazmaz; her yeni eylem klibi zaten keser.
        // Kusursuz Parry'de sure uzatilmaz: sigmazsa klip temas pozundan baslar (DefenseAnimationMatch.KeyPoseStart).
        float speed, start = 0f;
        if (ctx.kind == DefenseAnimKind.PerfectParry)
            start = DefenseAnimationMatch.KeyPoseStart(entry.clip.length, entry.activeEnd01, entry.keyPose01, entry.speed, limit, out speed);
        else
            speed = DefenseAnimationMatch.PlaybackSpeed(entry.clip.length, entry.activeEnd01, entry.speed, limit);
        if (!clipPlayer.PlayInertial(entry.clip, speed, 0.06f, 0.16f, 0.9f, start)) return;
        // Karsilama bittikten sonra hareket baslarsa klip birakilir (UpdateStance).
        attackReleaseAt = Time.time + entry.clip.length * (entry.activeEnd01 - start) / speed;
        LastDefenseStart = start;
        LastDefenseMove = rule.move;
        LastDefenseSpeed = speed;
        LastDefenseLimit = limit;
    }

    private static DefenseAnimContext DefenseContext(CombatFact f)
    {
        ThreatRecord r = f.threatId != 0 ? CombatCore.Threats.Get(f.threatId) : null;
        var enemy = f.subject as EnemyBase;
        var ctx = new DefenseAnimContext
        {
            kind = f.kind == CombatFactKind.PerfectParry ? DefenseAnimKind.PerfectParry
                 : f.kind == CombatFactKind.BloodAccept ? DefenseAnimKind.BloodAccept : DefenseAnimKind.Parry,
            weight = r == null ? DefenseWeightClass.Any
                   : r.info.weight == ThreatWeight.Light ? DefenseWeightClass.Light : DefenseWeightClass.Heavy,
            attackId = r != null && !string.IsNullOrEmpty(r.info.attackKey) ? r.info.attackKey : enemy != null ? enemy.CurrentAttackId : string.Empty,
            motion = DefenseMotionClass.Other,
        };
        if (r != null && r.info.isProjectile && ctx.kind != DefenseAnimKind.BloodAccept) ctx.kind = DefenseAnimKind.Deflect;
        if (enemy != null)
        {
            string type = ClashChoreography.EnemyKey(enemy);
            ctx.enemyType = type.StartsWith("Enemy_", System.StringComparison.OrdinalIgnoreCase) ? type.Substring(6) : type;
            ctx.motion = MotionClass(enemy.CurrentAttackMotion);
        }
        return ctx;
    }

    public static DefenseMotionClass MotionClass(AttackMotion m)
    {
        switch (m)
        {
            case AttackMotion.SlashRightToLeft: return DefenseMotionClass.RightToLeft;
            case AttackMotion.SlashLeftToRight: return DefenseMotionClass.LeftToRight;
            case AttackMotion.Overhead: return DefenseMotionClass.Overhead;
            case AttackMotion.Thrust: return DefenseMotionClass.Thrust;
            case AttackMotion.Slam: return DefenseMotionClass.Slam;
            default: return DefenseMotionClass.Other;
        }
    }

    private CombatAnimationSetSO CurrentSet(WeaponType weaponType)
    {
        var library = CombatAnimationLibrarySO.Instance;
        return library != null ? library.HeroSet(weaponType) : null;
    }

    /// <summary>
    /// Kilic carpismasi: saldiri yarida kesilir; iki tarafin hareketine gore secilen tepki oynar
    /// (soldan gelen bicaga saga sekme, yukaridan inen vurusta bastirma, kilitlenme...).
    /// </summary>
    private void HandleClash(GameObject player, EnemyBase enemy, Vector2 point, ClashBand band)
    {
        if (animator == null || player == null || combat == null || player != combat.gameObject) return;
        animator.ResetTrigger(AttackId);

        // V3 P5: bes bant ayri okunur (yenilgiler dahil); kazanan darbeyi surdurur, kaybeden savrulur.
        ClashOutcome outcome = ClashChoreography.Resolve(player, enemy, band);
        var set = CurrentSet(combat.currentWeapon != null ? combat.currentWeapon.weaponType : WeaponType.Unknown);
        AnimationClip clip = outcome.playerClip;
        float clipSpeed = 1f, procedural = 1f;
        if (clip == null && set != null)
        {
            var entry = set.FindReaction(outcome.playerReaction);
            if (entry != null) { clip = entry.clip; clipSpeed = Mathf.Max(0.1f, entry.speed); procedural = entry.proceduralBlend; }
        }
        else if (clip != null) procedural = 0.35f;

        if (clip != null)
        {
            clipPlayer.Play(clip, clipSpeed, 0.04f, 0.16f, 0.85f);
        }
        else if (outcome.playerReaction != ClashReaction.FollowThrough)
        {
            // Ozel klip yok: saldiri klibini kes, Controller'in bloklama pozu + prosedurel tepki.
            if (!PlayStanceAction(StanceKind.Parry, 0.04f, 0.18f))
            {
                clipPlayer.StopClip();
                YieldToController(0.6f);
                animator.SetTrigger(ParryId);
            }
        }
        // FollowThrough'da saldiri klibi surer (kahraman ustun geldi), yalnizca kisa one hamle eklenir.

        if (procedural > 0f)
            clipPlayer.PlayReaction(outcome.playerReaction, outcome.intensity * procedural);
    }

    private void Update()
    {
        if (animator == null) return;

        float speed = body != null ? body.linearVelocity.magnitude : 0f;
        animator.SetFloat(SpeedId, Mathf.Clamp01(speed / Mathf.Max(0.01f, runSpeedReference)), 0.08f, Time.deltaTime);
        bool dead = combat != null && combat.IsDead;
        animator.SetBool(DeadId, dead);
        if (dead && clipPlayer != null && clipPlayer.IsPlayingClip) clipPlayer.StopClip();
        UpdateDashTrail(speed, dead);
        UpdateStance(speed, dead);

        if (speed < 0.05f && Time.time >= nextIdleVariant)
        {
            animator.SetInteger(IdleVariantIndexId, Random.Range(0, 2));
            animator.SetTrigger(IdleVariantId);
            ScheduleIdleVariant();
        }
        else if (speed >= 0.05f)
        {
            ScheduleIdleVariant();
        }
    }

    // ═══════════ durus katmani (yalniz StanceLayerActive) ═══════════

    /// <summary>
    /// Durus klibi; yalniz kapi acikken ve Asset Studio silah gorseli takiliyken (klipler soket tutusuna gore cozulmustur).
    /// </summary>
    private StanceAnimationEntry FindStance(StanceKind kind)
    {
        if (!StanceLayerActive || weaponSocket == null || weaponSocket.ActiveEntry == null) return null;
        var set = CurrentSet(combat != null && combat.currentWeapon != null ? combat.currentWeapon.weaponType : WeaponType.Unknown);
        return set != null ? set.FindStance(kind, weaponSocket.CurrentAnimationKey) : null;
    }

    /// <summary>Oyun duzlemindeki hizin 3B zemindeki buyuklugu: y, kamera yukselisi yuzunden 1/sin kadar uzar.</summary>
    public static float GroundSpeed(Vector2 gameplayVelocity)
    {
        float y = gameplayVelocity.y / Mathf.Sin(Iso3DSettings.ElevationDeg * Mathf.Deg2Rad);
        return Mathf.Sqrt(gameplayVelocity.x * gameplayVelocity.x + y * y);
    }

    private float attackReleaseAt = -1f;

    private void UpdateStance(float speed, bool dead)
    {
        if (clipPlayer == null) return;
        // Klibin toparlanmasi mekanik saldiridan uzun olabilir: saldiri bittikten sonra hareket baslarsa klip birakilir.
        if (attackReleaseAt > 0f && Time.time >= attackReleaseAt)
        {
            if (!clipPlayer.IsPlayingClip || !StanceLayerActive) attackReleaseAt = -1f;
            else if (speed > 1f)
            {
                clipPlayer.StopClip();
                attackReleaseAt = -1f;
            }
        }
        if (!StanceLayerActive && !clipPlayer.StanceActive) return;
        var idle = dead ? null : FindStance(StanceKind.Idle);
        var run = dead ? null : FindStance(StanceKind.Run);
        clipPlayer.SetStance(idle?.clip, run?.clip, run != null ? run.strideSpeed * Mathf.Max(0.1f, run.speed) : 4f);
        var walk = dead ? null : FindStance(StanceKind.Walk);
        var sprint = dead ? null : FindStance(StanceKind.Sprint);
        var fast = dead ? null : FindStance(StanceKind.SprintFast);
        var walkFast = dead ? null : FindStance(StanceKind.WalkFast);
        clipPlayer.SetGaits(run, walk, walkFast, sprint, fast);
        // Ayaklar 3B zemine basar: kapi acikken oyun duzlemi degil gorunen zemin hizi kullanilir (mekanik hiz degismez).
        clipPlayer.DriveStance(StanceLayerActive && body != null ? GroundSpeed(body.linearVelocity) : speed);
    }

    /// <summary>Tek seferlik durus klibi (Parry, atilma, darbe). Klip yoksa false: Controller durumu kullanilir.</summary>
    private bool PlayStanceAction(StanceKind kind, float fadeIn, float fadeOut, float exit = 0.9f)
    {
        var entry = FindStance(kind);
        if (entry != null) attackReleaseAt = -1f;
        return entry != null && clipPlayer != null &&
               clipPlayer.PlayInertial(entry.clip, Mathf.Max(0.1f, entry.speed), Mathf.Max(0.08f, fadeIn * 2.5f), fadeOut, exit);
    }

    /// <summary>Controller tetigi gorunsun diye durus katmanini kisa sure indirir (katman kurulmadiysa etkisiz).</summary>
    private void YieldToController(float seconds)
    {
        if (clipPlayer != null) clipPlayer.SuspendStance(seconds);
    }

    /// <summary>Kacis/atilma hizinda modelin arkasinda kisa bir isik izi (eski 2D hayalet kopyalarinin yerine).</summary>
    private void UpdateDashTrail(float speed, bool dead)
    {
        bool want = !dead && speed >= dashTrailSpeed;
        if (!want && dashTrail == null) return;
        if (dashTrail == null)
        {
            var go = new GameObject("DashTrail");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 1f, 0f);
            go.layer = gameObject.layer;
            dashTrail = go.AddComponent<TrailRenderer>();
            dashTrail.time = 0.22f;
            dashTrail.minVertexDistance = 0.05f;
            dashTrail.widthCurve = new AnimationCurve(new Keyframe(0f, 1.1f), new Keyframe(1f, 0f));
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(dashTrailColor, 0f), new GradientColorKey(new Color(0.55f, 0.36f, 0.96f), 1f) },
                new[] { new GradientAlphaKey(dashTrailColor.a, 0f), new GradientAlphaKey(0f, 1f) });
            dashTrail.colorGradient = grad;
            if (dashTrailMaterial == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
                dashTrailMaterial = new Material(shader) { name = "HeroDashTrail", hideFlags = HideFlags.DontSave };
                dashTrailMaterial.SetFloat("_Surface", 1f);
                dashTrailMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                dashTrailMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                dashTrailMaterial.SetFloat("_ZWrite", 0f);
                dashTrailMaterial.SetOverrideTag("RenderType", "Transparent");
                dashTrailMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                dashTrailMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            dashTrail.sharedMaterial = dashTrailMaterial;
            dashTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dashTrail.receiveShadows = false;
            dashTrail.emitting = false;
        }
        if (want && !dashTrail.emitting) dashTrail.Clear();
        dashTrail.emitting = want;
    }

    private void ScheduleIdleVariant()
    {
        nextIdleVariant = Time.time + Random.Range(idleVariantInterval.x, idleVariantInterval.y);
    }

    private void HandleAttack(PlayerAttackFeedbackData data)
    {
        if (animator == null) return;
        attackCount++;
        ScheduleIdleVariant();
        float wanted = Mathf.Max(0.12f, data.duration);

        var set = CurrentSet(data.weaponType);
        string weaponKey = weaponSocket != null ? weaponSocket.CurrentAnimationKey : null;
        var entry = set != null ? set.FindAttack(data.motion, weaponKey, data.comboStep, attackCount) : null;
        // Asset Studio klibi yalniz Asset Studio gorseli takiliyken oynar (eski kilicta tutus farkli): varsayilan sete don.
        if (entry != null && weaponSocket != null && weaponSocket.BlocksClip(entry.clip))
        {
            var library = CombatAnimationLibrarySO.Instance;
            var fallbackSet = library != null ? library.defaultHeroSet : null;
            entry = fallbackSet != null && fallbackSet != set ? fallbackSet.FindAttack(data.motion, null, data.comboStep, attackCount) : null;
            if (entry != null && weaponSocket.BlocksClip(entry.clip)) entry = null;
        }
        if (entry != null)
        {
            // Darbe ani saldiri penceresinin icine dussun: klibin darbe noktasina kadar olan kismi hizlandirilir.
            float impactAtNormalSpeed = entry.clip.length * entry.impactNormalized;
            // Oynanis darbe anini bildiriyorsa (silah turune gore) ona hizalan; yoksa eski tahmin.
            float targetImpact = data.impactTime > 0.01f
                ? Mathf.Clamp(data.impactTime, 0.04f, StanceLayerActive ? 0.7f : 0.4f)
                : Mathf.Clamp(wanted * 0.4f, 0.07f, Mathf.Max(0.07f, maxImpactDelay));
            float speed = Mathf.Clamp(impactAtNormalSpeed / targetImpact * Mathf.Max(0.1f, entry.speed), 0.75f, 8f);
            // Durus katmani acikken klip durus pozunda biter: daha gec ve daha yumusak birakilir.
            // Giris, hizi koruyan harmanla yapilir ve vurustan once (darbenin ilk yuzde 60'inda) biter.
            bool played = StanceLayerActive
                ? clipPlayer.PlayInertial(entry.clip, speed, Mathf.Min(0.16f, targetImpact * 0.6f), 0.22f, 0.86f)
                : clipPlayer.Play(entry.clip, speed, 0.04f, 0.14f, 0.82f);
            if (played)
            {
                attackReleaseAt = StanceLayerActive ? Time.time + Mathf.Max(wanted, targetImpact + 0.2f) : -1f;
                return;
            }
        }

        // Kutuphane/klip yok: Controller'daki genel saldiri durumlari (1 sagdan sola, 2 soldan saga, 3 yukaridan).
        // Controller klibinde darbe yaklasik yuzde 45 noktasinda; onu oynanisin darbe anina denk getir.
        float fallbackSpeed = data.impactTime > 0.01f
            ? attackClipSeconds * 0.45f / data.impactTime
            : attackClipSeconds / wanted;
        YieldToController(wanted);
        animator.SetFloat(AttackSpeedId, Mathf.Clamp(fallbackSpeed, 0.75f, 4f));
        animator.SetInteger(AttackIndexId, ControllerAttackIndex(data.motion));
        animator.SetTrigger(AttackId);
    }

    private static int ControllerAttackIndex(AttackMotion motion)
    {
        switch (motion)
        {
            case AttackMotion.SlashLeftToRight:
            case AttackMotion.Rising:
            case AttackMotion.Spin:
                return 1;
            case AttackMotion.Overhead:
            case AttackMotion.Slam:
                return 2;
            default:
                return 0;
        }
    }

    private void HandleParry(Vector2 direction)
    {
        if (animator == null) return;
        if (PlayStanceAction(StanceKind.Parry, 0.03f, 0.18f)) return;
        if (clipPlayer != null) clipPlayer.StopClip();
        YieldToController(0.6f);
        animator.SetTrigger(ParryId);
    }

    private void HandleDodge(Vector2 direction)
    {
        if (animator == null) return;
        if (PlayStanceAction(StanceKind.Dash, 0.03f, 0.16f)) return;
        if (clipPlayer != null) clipPlayer.StopClip();
        YieldToController(0.7f);
        animator.SetTrigger(DodgeId);
    }

    private void HandleHealth(float current, float max)
    {
        if (animator != null && lastHealth >= 0f && current < lastHealth && current > 0f)
        {
            if (!PlayStanceAction(StanceKind.Hit, 0.03f, 0.2f))
            {
                if (clipPlayer != null) clipPlayer.StopClip();
                YieldToController(0.5f);
                animator.SetTrigger(HitId);
            }
        }
        lastHealth = current;
    }
}
