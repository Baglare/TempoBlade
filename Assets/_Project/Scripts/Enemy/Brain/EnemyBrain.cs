using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ortak dusman karar katmani (F3, belge 10.1). Karar motoruna gecirilmis butun dusmanlar bundan turer; tek dongu:
/// gozlem -> konumlanma -> hazirlik -> taahhut -> toparlanma.
///  - Karar: UtilityBrain.Choose, yalniz gozlenebilir bilgiyle (mesafe, gorus, kendi can/gard, saldiran yoldaslar,
///    oyuncunun gorunur saldiri/toparlanma durumu, Savas Direktoru'nun karsilasma gozlemi). Girdi okumaz.
///  - Butce: hazirliktan once direktorden rezervasyon. Reddedilirse sira bekler ama bos durmaz: gard/destek gibi
///    saldiri olmayan hamle, ya da kacis yolunu tamamen kapatmayan bekleme halkasi.
///  - Hazirlik: tehdit hamle verisiyle acilir (TelegraphMove), uyari CombatRules.FairWindup tabanindan kisa olamaz;
///    baski uyariyi KISALTMAZ (yalniz bekleme surelerini olcekler).
///  - Izleme: yalniz CanTrack suresince ve trackDegreesPerSecond ile; taahhutten sonra nisan donar.
///  - Sahte hamle: yalniz Feint etiketli ve taahhut oncesi.
///  - Kesinti (sersemleme, gard/denge kirilmasi, olum) EnemyStateMachine'den gecer: uyari ve tehdit kapanir, butce birakilir.
///    Super zirhli (hamle ya da poise) taahhutlu hamle kisa sendelemeyle kesilmez.
/// Alt siniflar kimliklerini kancalarla korur (OnMovePrepare/Commit/Recover, TickPositioning, ExecuteCommit...).
/// </summary>
public abstract class EnemyBrain : EnemyBase
{
    [Header("Karar motoru (F3)")]
    [Tooltip("Karar ve gecisleri konsola yaz.")]
    [SerializeField] protected bool brainLog;

    protected readonly EnemyStateMachine Machine = new EnemyStateMachine();
    protected readonly List<AttackDefinition> Moves = new List<AttackDefinition>();
    private readonly Dictionary<string, AttackDefinition> movesById = new Dictionary<string, AttackDefinition>();

    protected EnemyLocomotion Motor { get; private set; }
    protected EnemyBladeSwing Blade { get; private set; }
    protected Transform PlayerTransform { get; private set; }
    protected PlayerController PlayerCtl { get; private set; }
    protected PlayerCombat PlayerCbt { get; private set; }
    protected EnemyIntelligence Intelligence { get; private set; }
    /// <summary>Izlenen nisan (birim vektor). Taahhutten sonra donar.</summary>
    protected Vector2 Aim { get; private set; } = Vector2.right;
    protected AttackDefinition CurrentMove => Machine.Move;
    public EnemyBrainState BrainState => Machine.State;

    /// <summary>
    /// Kisa tereddut (perk ikincil etkisi): yalniz gozlem/konumlanmadayken sonraki KARARI erteler. Hazirlik, taahhut ve
    /// toparlanmadaki hamleye dokunmaz (taahhut edilmis saldiri degismez). Uygulandiysa true.
    /// </summary>
    public bool TryHesitate(float seconds)
    {
        if (!brainReady || IsDying || seconds <= 0f) return false;
        EnemyBrainState s = Machine.State;
        if (s != EnemyBrainState.Observe && s != EnemyBrainState.Position) return false;
        nextDecisionTime = Mathf.Max(nextDecisionTime, Time.time + Mathf.Min(seconds, 1f));
        return true;
    }

    private System.Random rng;
    private bool brainReady;
    private bool builtForElite;
    private bool leaseHeld;
    private bool guardRaisedByMove;
    // Hamlenin uyarisiyla acilan tehdit kimligi (uyarisiz mermili hamlede 0): alan kacinmasi ve nisan guncellemesi bunu kullanir.
    private int moveThreatId;
    // Kare basina tek donus butcesi (AimTurnBudget): ayni karede bosta donus + hamlenin ilk izlemesi birlikte siniri asmaz.
    private int turnFrame = -1;
    private float turnedThisFrame;
    private float trackCutUntil = float.PositiveInfinity;
    private float nextDecisionTime;
    private float engagedUntil = -1f;
    private float lungeSpeed;
    private float lungeUntil;
    private Vector2 lungeDir;
    private bool pendingBrokenStun;
    // Parry tepkisi suruyor: sersemleme super zirhla reddedilmez, hamle durum makinesi uzerinden kesilir.
    private int parryReactionDepth;
    private Vector2 wanderTarget;
    private float nextWanderTime;
    private float lastArmorPopup = -9f;
    // Perk kancasi: taahhut oncesi alternatif nisan noktasi (suret gibi); taahhutte bildirilir ve temizlenir.
    private bool altTargetActive;
    private Vector2 altTarget;
    // Taahhutte sureye sabitlenmis yakin dovus saldirisi: etkin evrede temas bekleniyor.
    private bool altStrikePending;
    private Vector2 altStrikePoint;
    private bool altRanged;
    private float altReach;
    // Perk kancasi: konumlanma sirasinda kisa cekim (yalniz gozlem/konumlanma; hazirlik/taahhut hareketine dokunmaz).
    private Vector2 pullPoint;
    private float pullSpeed;
    private float pullUntil = -1f;
    private float pullBudget;
    // Takip hamlesi olmayan saldiri sayisi (perk hamle muhuru tek saldirili dusmana uygulanmaz).
    private int independentAttackCount;

    /// <summary>Son karar butce yuzunden reddedildi mi (bekleme halkasinda dolas).</summary>
    protected bool RefusedByBudget { get; private set; }

    // ───────────────────────── alt sinif sozlesmesi ─────────────────────────

    protected abstract EnemyArchetype Archetype { get; }

    /// <summary>Kod varsayilani hamleler (EnemySO.moveSet yoksa). Alt sinif elit hamle ekleyebilir (OnMovesBuilt).</summary>
    protected virtual List<AttackDefinition> BuildDefaultMoves() => EnemyMoveLibrary.For(Archetype);
    protected virtual void OnMovesBuilt(List<AttackDefinition> moves) { }
    protected virtual float DecisionInterval => 0.12f;
    /// <summary>
    /// Butceden muaf ama tuketir (uzak saldirganlar: kullanici karari 2026-11-27, uzaktan saldiranlar sira beklemez).
    /// </summary>
    protected virtual bool BudgetExempt => false;
    /// <summary>Hamle basina butce muafiyeti (karma dusman: uzak atis muaf, yakin atilma sira bekler).</summary>
    protected virtual bool BudgetExemptFor(AttackDefinition move) => BudgetExempt;
    /// <summary>Savunulabilirlik cizelgesini bekleyemeyen hamle (durdurulamaz zincir fitili). Darbesi yine yazilir.</summary>
    protected virtual bool SkipsStrikeGate(AttackDefinition move) => false;
    /// <summary>
    /// Bas hamleyle birlikte cizelgeye yazilacak adimlar (hamlenin kendisi dahil). Varsayilan: followUpId zinciri (zekasi
    /// yetmeyen devam girmez). Kendi dizisini kuran alt sinif (boss) ezer. Yalniz okur, durum degistirmez.
    /// </summary>
    protected virtual void CollectStrikeSteps(AttackDefinition lead, List<StrikeStep> into)
    {
        AttackDefinition m = lead;
        for (int i = 0; m != null && i < 8; i++)
        {
            into.Add(new StrikeStep { move = m, windup = FairWindupFor(m) });
            m = string.IsNullOrEmpty(m.followUpId) ? null : FindMove(m.followUpId);
            if (m != null && Intelligence < m.minIntelligence) m = null;
        }
    }
    private readonly List<StrikeStep> strikeSteps = new List<StrikeStep>(8);

    /// <summary>
    /// Zorunlu sonraki hamle (alt sinifin hamle dizisi: boss zinciri, sahte hamle devami, tepkisel adim). Karar aninda
    /// puanlamadan once sorulur; null = normal karar. Donen hamle yine butceden, adil uyaridan ve kendi hazirlik/taahhut
    /// penceresinden gecer (yeni hedef secen alt darbe kendi uyarisini alir).
    /// </summary>
    protected virtual AttackDefinition ForcedNextMove(float now) => null;
    /// <summary>Puanlamadaki cesitlilik bandi (boss profil agirliklariyla secer: 0 = butun gecerli hamleler agirligiyla).</summary>
    protected virtual float VarietyBand => UtilityBrain.VarietyBand;
    /// <summary>Hazirlik uzatma carpani (tempo tablosu, coklu bag). Yalniz UZATIR: 1'in alti yok sayilir (adalet kurali).</summary>
    protected virtual float WindupScale(AttackDefinition move) => 1f;
    /// <summary>Taahhut aninda bir kez okunan atilma mesafesi (hiz = mesafe / etkin evre; sonra degismez).</summary>
    protected virtual float CommitLungeDistance(AttackDefinition move) => move.lungeDistance;
    /// <summary>Taahhut aninda bir kez okunan atilma yonu (varsayilan donmus nisan).</summary>
    protected virtual Vector2 CommitLungeDirection(AttackDefinition move) => Aim;
    /// <summary>Hazirlikta izlenen nokta (gorunur hareket; varsayilan oyuncunun konumu).</summary>
    protected virtual Vector2 TrackTarget(AttackDefinition move) => PlayerTransform != null ? (Vector2)PlayerTransform.position : (Vector2)transform.position;
    /// <summary>Turun ek bekleme carpani (tempo tablosu gibi). Yalniz bekleme; uyariya dokunmaz.</summary>
    protected virtual float ExtraCooldownScale => 1f;
    protected virtual float BaseMoveSpeed => enemyData != null ? enemyData.moveSpeed : 3.5f;
    protected virtual float DetectRange => enemyData != null ? enemyData.detectionRange : 8f;
    /// <summary>Taahhut disinda nisanin donus hizi (derece/sn).</summary>
    protected virtual float IdleTurnDegreesPerSecond => 540f;
    /// <summary>Poise SuperArmor: taahhutlu her hamle kisa sendelemeye dayanir.</summary>
    protected bool PoiseSuperArmor => enemyData != null && enemyData.defense != null && enemyData.defense.poiseLevel == EnemyPoiseLevel.SuperArmor;

    /// <summary>Tercih edilen mesafe: saldiri hamlelerinin en kisa ust menzilinin %85'i.</summary>
    protected virtual float PreferredRange
    {
        get
        {
            float best = float.MaxValue;
            for (int i = 0; i < Moves.Count; i++)
                if (Moves[i].IsAttack && !Moves[i].Has(AttackTag.FollowUp) && Moves[i].minRange <= 0.5f)
                    best = Mathf.Min(best, Moves[i].maxRange);
            if (best == float.MaxValue) best = enemyData != null ? enemyData.attackRange : 1.8f;
            return Mathf.Max(0.6f, best * 0.85f);
        }
    }

    /// <summary>Hamle simdi kullanilabilir mi (elit mekanigi, tuzak siniri gibi alt sinif kosullari).</summary>
    protected virtual bool CanUseMove(AttackDefinition move, float now) => true;
    /// <summary>Karari alt sinif etkileyebilir (ornek: gozlenebilir ek durum).</summary>
    protected virtual void ModifyContext(ref BrainContext context) { }
    /// <summary>true donerse bu kare karar dongusu calismaz (Warden gozu donmus, ozel kanal).</summary>
    protected virtual bool OverrideBrain(float now) => false;

    /// <summary>
    /// Yakin dovus hamlesinin uyarisi (tehdit kimligi burada bir kez verilir). Varsayilan: nisan yonunde erisim + atilma.
    /// Uyari alani baska noktada olan hamle (sicrayip ezme) ya da taahhutte uzunlugu belli olan atilma alt sinifta ezer;
    /// sure her zaman verilen adil suredir.
    /// </summary>
    protected virtual void TelegraphAttackMove(AttackDefinition move, float windup)
    {
        TelegraphMove(move, windup, Aim, Mathf.Max(0.4f, move.reach + move.lungeDistance), move.arcDegrees);
    }

    /// <summary>
    /// Mermili hamle de TelegraphAttackMove yolundan uyari verir mi (varsayilan hayir: atici kendi buyu/nisan gostergesini
    /// kullanir). Evet diyen sinif uyariyi TelegraphProjectileMove ile verir: animasyon olayi uyari suresine esitlenir,
    /// tehdit kimligini her mermi kendisi tasir.
    /// </summary>
    protected virtual bool TelegraphsRangedMove(AttackDefinition move) => false;

    protected virtual void OnMovePrepare(AttackDefinition move, float windup) { }
    protected virtual void OnPrepareTick(AttackDefinition move, float now) { }
    /// <summary>Taahhut: saldiriyi yurut. Varsayilan yakin dovus: EnemyBladeSwing yayi, hamlenin tehdit kimligiyle.</summary>
    protected virtual void ExecuteCommit(AttackDefinition move)
    {
        if (!move.IsAttack || Blade == null) return;
        Blade.Swing(Aim, Mathf.Max(0.4f, move.reach), Mathf.Max(10f, move.arcDegrees), Mathf.Max(0.05f, move.active),
            MoveDamage(move), r => OnSwingResult(move, r), !move.parryable);
    }
    protected virtual void OnCommitTick(AttackDefinition move, float now) { }
    protected virtual void OnMoveRecover(AttackDefinition move) { }
    protected virtual void OnMoveFinished(AttackDefinition move) { }
    /// <summary>Hamle kesildi (sersemleme, kirilma, sahte hamle, olum).</summary>
    protected virtual void OnMoveInterrupted(AttackDefinition move, bool feint) { }

    protected virtual float MoveDamage(AttackDefinition move)
    {
        return GetEffectiveDamageFromData(10f) * Mathf.Max(0f, move.damageMultiplier);
    }

    /// <summary>Savurusun oyuncu sonucu. Varsayilan: isabette hamlenin sendelemesi; parry tepkisi ParrySystem'den gelir.</summary>
    protected virtual void OnSwingResult(AttackDefinition move, EnemyPlayerHitResult result)
    {
        if (result.damaged && move.playerStagger > 0f && result.playerController != null)
            result.playerController.ApplyExternalStagger(move.playerStagger, Aim * 2.5f);
    }

    /// <summary>Gorsel bakis (yatay). Kok olcek ceviren siniflar UpdateScaleFacing kullanir.</summary>
    protected virtual void ApplyFacing(float targetX) { UpdateFacing(targetX); }

    // ───────────────────────── kurulum ─────────────────────────

    protected override void Start()
    {
        base.Start();
        Motor = new EnemyLocomotion(this);
        Blade = EnemyBladeSwing.GetOrAdd(this);
        ResolvePlayer();
        int seed = ThreatBridge.EntityId(this) ^ EncounterDensity.StableHash(name);
        rng = new System.Random(seed);
        RebuildMoves();
        CombatDirector.EnsureInstance();
        Aim = FacingDirection;
        brainReady = true;
    }

    /// <summary>Parry tepkisi isleniyor mu (zirh bu sersemlemeyi reddetmez).</summary>
    protected bool InParryReaction => parryReactionDepth > 0;

    /// <summary>Sonraki karari en az bu kadar sn ertele (hamle dizisi sonu dinlenmesi; suren hamleye dokunmaz).</summary>
    protected void DelayNextDecision(float seconds)
    {
        if (seconds > 0f) nextDecisionTime = Mathf.Max(nextDecisionTime, Time.time + seconds);
    }

    /// <summary>Bir sonraki karar bu kare verilsin (tepkisel adim istegi; hamle yine kurallardan gecer).</summary>
    protected void RequestImmediateDecision()
    {
        nextDecisionTime = Time.time;
    }

    /// <summary>Durus hamlesini (gard, Kanli Kabul) etkin evresinde erken bitir: toparlanmaya gecer.</summary>
    protected bool FinishActiveEarly()
    {
        BrainTransition tr;
        if (!Machine.FinishActiveEarly(Time.time, out tr)) return false;
        HandleTransition(tr, Time.time);
        return true;
    }

    private void ResolvePlayer()
    {
        if (PlayerTransform != null) return;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) return;
        PlayerTransform = p.transform;
        PlayerCtl = p.GetComponent<PlayerController>();
        PlayerCbt = p.GetComponent<PlayerCombat>();
    }

    /// <summary>Hamle listesini (asset ya da kod varsayilani) ve zeka seviyesini yeniden kurar.</summary>
    protected void RebuildMoves()
    {
        builtForElite = IsElite;
        Moves.Clear();
        movesById.Clear();
        EnemyMoveSetSO set = enemyData != null ? enemyData.moveSet : null;
        List<AttackDefinition> src = set != null && set.moves != null && set.moves.Count > 0 ? set.CloneMoves() : BuildDefaultMoves();
        if (src != null) Moves.AddRange(src);
        OnMovesBuilt(Moves);
        for (int i = 0; i < Moves.Count; i++)
            if (Moves[i] != null && !string.IsNullOrEmpty(Moves[i].id)) movesById[Moves[i].id] = Moves[i];
        independentAttackCount = 0;
        for (int i = 0; i < Moves.Count; i++)
            if (Moves[i] != null && Moves[i].IsAttack && !Moves[i].Has(AttackTag.FollowUp)) independentAttackCount++;

        Intelligence = set != null && set.overrideIntelligence
            ? (IsElite ? set.eliteIntelligence : set.intelligence)
            : EnemyMoveLibrary.DefaultIntelligence(Archetype, IsElite);
    }

    protected AttackDefinition FindMove(string id)
    {
        AttackDefinition m;
        return id != null && movesById.TryGetValue(id, out m) ? m : null;
    }

    protected float Roll01() => rng != null ? (float)rng.NextDouble() : Random.value;

    // ───────────────────────── dongu ─────────────────────────

    protected virtual void Update()
    {
        if (!brainReady || IsDying) return;
        float now = Time.time;
        if (builtForElite != IsElite) RebuildMoves();
        ResolvePlayer();
        Machine.CooldownScale = GetEffectiveCooldownDuration(1f) * ExtraCooldownScale / Mathf.Max(0.05f, GetSupportAttackSpeedMultiplier());

        BrainTransition tr;
        int guard = 0;
        while (guard++ < 6 && Machine.Tick(now, out tr))
            HandleTransition(tr, now);
        // Gecis sirasinda olduyse (patlama, olumcul karsilik) bu kare baska bir sey yapilmaz.
        if (!brainReady || IsDying) return;

        if (OverrideBrain(now))
            return;

        switch (Machine.State)
        {
            case EnemyBrainState.Staggered:
            case EnemyBrainState.Broken:
                Motor.Stop();
                break;
            case EnemyBrainState.Prepare:
                TickPrepare(now);
                break;
            case EnemyBrainState.Commit:
                TickCommit(now);
                break;
            case EnemyBrainState.Recover:
                Motor.Stop();
                TurnAim(now, IdleTurnDegreesPerSecond * 0.35f);
                break;
            default:
                TickIdle(now);
                ApplyPositionalPull();
                break;
        }

        Motor.Apply();
    }

    private void TickIdle(float now)
    {
        if (PlayerTransform == null) { Motor.Stop(); return; }
        Vector2 pos = transform.position;
        Vector2 pp = PlayerTransform.position;
        float dist = Vector2.Distance(pos, pp);
        if (dist <= DetectRange) engagedUntil = now + 2.5f;
        if (now > engagedUntil)
        {
            Machine.SetPositioning(false, now);
            TickWander(now);
            return;
        }

        TurnAim(now, IdleTurnDegreesPerSecond);
        ApplyFacing(pp.x);

        if (now >= nextDecisionTime)
        {
            nextDecisionTime = now + DecisionInterval;
            if (TryDecide(now, dist)) return;
        }

        Machine.SetPositioning(true, now);
        TickPositioning(now, dist, RefusedByBudget);
    }

    /// <summary>Karar; hamle basladiysa true.</summary>
    private bool TryDecide(float now, float dist)
    {
        CombatDirector director = CombatDirector.EnsureInstance();
        BrainContext c = BuildContext(now, dist, director);
        c.budgetAvailable = 99; // once ideal hamle: butce sonra sorulur (reddedilen siraya girer)
        System.Func<string, bool> baseReady = id => Machine.OffCooldown(id, now) && UsableNow(id, now);
        System.Func<string, bool> ready = id => baseReady(id) && !SuppressedByPerk(id, c, baseReady);

        // Zorunlu dizi adimi: puanlama yok, ama butce ve adil hazirlik ayni.
        AttackDefinition forced = ForcedNextMove(now);
        if (forced != null)
        {
            if (!forced.IsAttack) { ReleaseLease(); RefusedByBudget = false; return BeginMove(forced, now); }
            if (TryReserveFor(forced, director)) { RefusedByBudget = false; return BeginMove(forced, now); }
            RefusedByBudget = true;
            return false;
        }

        AttackDefinition ideal = UtilityBrain.Choose(Moves, c, ready, Roll01(), VarietyBand);
        // Zincir devami secilmediyse tutulan kira birakilir (bos kira kimseyi bekletmesin).
        if (leaseHeld && (ideal == null || ideal.id != Machine.PendingFollowUpId)) ReleaseLease();
        if (ideal == null) { RefusedByBudget = false; return false; }

        if (!ideal.IsAttack)
        {
            RefusedByBudget = false;
            return BeginMove(ideal, now);
        }

        if (TryReserveFor(ideal, director))
        {
            RefusedByBudget = false;
            return BeginMove(ideal, now);
        }

        // Reddedildi: butcenin izin verdigi daha ucuz saldiri, yoksa saldiri olmayan hamle (gard, destek), yoksa bekle.
        RefusedByBudget = true;
        c.budgetAvailable = GrantableBudget(director);
        AttackDefinition fallback = UtilityBrain.Choose(Moves, c, ready, Roll01(), VarietyBand);
        if (fallback != null && fallback != ideal && (!fallback.IsAttack ? true : TryReserveFor(fallback, director)))
        {
            if (fallback.IsAttack) RefusedByBudget = false;
            return BeginMove(fallback, now);
        }
        return false;
    }

    private bool UsableNow(string id, float now)
    {
        AttackDefinition m = FindMove(id);
        return m != null && CanUseMove(m, now);
    }

    /// <summary>
    /// Perk hamle muhuru (gelecek karar): yalniz bagimsiz saldiri hamlesine ve en az iki bagimsiz saldirisi olan dusmana
    /// uygulanir; zincir devami ve saldiri olmayan hamleler muhurlenmez. Taahhut edilmis hamleye dokunmaz. Muhur, dusmanin
    /// su an gercek kosullardan gecen baska bir saldirisi yoksa yok sayilir: dusman yapacak saldirisiz kalmaz (inceleme 4,
    /// madde 6).
    /// </summary>
    private bool SuppressedByPerk(string id, BrainContext c, System.Func<string, bool> baseReady)
    {
        if (independentAttackCount < 2) return false;
        AttackDefinition m = FindMove(id);
        if (m == null || !m.IsAttack || m.Has(AttackTag.FollowUp)) return false;
        if (!PerkHooks.EnemyMoveSuppressed(this, id)) return false;
        return UtilityBrain.HasAlternativeAttack(Moves, id, c, baseReady);
    }

    /// <summary>
    /// Kilic Bagi (P08) muhurlemeden once sorar: bu hamle disinda, SU AN gercek gecerlilik kosullarindan (menzil, bekleme,
    /// zincir devami, zeka, gorus, alt sinif kosulu) gecen baska bir saldiri var mi. Yoksa muhur uygulanmaz.
    /// </summary>
    public bool HasOtherUsableAttack(string excludeId)
    {
        if (!brainReady || IsDying || independentAttackCount < 2) return false;
        float now = Time.time;
        ResolvePlayer();
        float dist = PlayerTransform != null ? Vector2.Distance(transform.position, PlayerTransform.position) : float.MaxValue;
        BrainContext c = BuildContext(now, dist, CombatDirector.EnsureInstance());
        c.budgetAvailable = 99; // muhur butceyi degil hamle cesitliligini sinar
        System.Func<string, bool> baseReady = id => Machine.OffCooldown(id, now) && UsableNow(id, now);
        return UtilityBrain.HasAlternativeAttack(Moves, excludeId, c, baseReady);
    }

    /// <summary>
    /// Kisa konumsal cekim (perk ikincil etkisi): yalniz gozlem/konumlanma durumunda, verilen sure ve en cok maxDistance
    /// kadar "point"e dogru yurur (engeller gecerli). Hazirlik, taahhut ve toparlanmadaki hareket degismez. Uygulandiysa true.
    /// </summary>
    public bool TryApplyPositionalPull(Vector2 point, float speed, float seconds, float maxDistance)
    {
        if (!brainReady || IsDying || speed <= 0f || seconds <= 0f || maxDistance <= 0f) return false;
        EnemyBrainState s = Machine.State;
        if (s != EnemyBrainState.Observe && s != EnemyBrainState.Position) return false;
        pullPoint = point;
        pullSpeed = speed;
        pullUntil = Time.time + Mathf.Min(seconds, 1.5f);
        pullBudget = maxDistance;
        return true;
    }

    private void ApplyPositionalPull()
    {
        if (pullUntil < 0f) return;
        EnemyBrainState s = Machine.State;
        if (Time.time > pullUntil || pullBudget <= 0f || (s != EnemyBrainState.Observe && s != EnemyBrainState.Position))
        {
            pullUntil = -1f;
            return;
        }
        Vector2 to = pullPoint - (Vector2)transform.position;
        float d = to.magnitude;
        if (d < 0.25f) { pullUntil = -1f; return; }
        float step = Mathf.Min(pullSpeed * Time.deltaTime, pullBudget);
        pullBudget -= step;
        Motor.MoveDirection(to / d, step / Mathf.Max(0.0001f, Time.deltaTime));
    }

    private int GrantableBudget(CombatDirector director)
    {
        if (director == null) return 99;
        for (int k = 3; k >= 1; k--) if (director.CanReserve(this, k)) return k;
        return 0;
    }

    private bool TryReserveFor(AttackDefinition m, CombatDirector director)
    {
        if (director == null) { leaseHeld = false; return true; }
        float windup = FairWindupFor(m);
        // Savunulabilirlik (StrikeFairness): yalniz yakin dovus. Plani yazilmis zincir adimi yeniden sorulmaz.
        bool melee = !EnemyMoveLibrary.IsRangedMotion(m.motionIndex);
        bool planned = melee && m.Has(AttackTag.FollowUp) && director.StrikeProjected(this);
        strikeSteps.Clear();
        if (melee && !planned)
        {
            CollectStrikeSteps(m, strikeSteps);
            if (!SkipsStrikeGate(m) && !director.StrikesAllow(this, strikeSteps, m.Has(AttackTag.FollowUp))) return false;
        }
        float duration = windup + m.active + 0.35f;
        bool exempt = BudgetExemptFor(m);
        bool ok = m.Has(AttackTag.FollowUp) && leaseHeld
            ? director.ReserveContinuation(this, m.threatCost, duration, exempt)
            : director.Reserve(this, m.threatCost, duration, exempt);
        if (!ok) return false;
        leaseHeld = true;
        if (planned) director.ConfirmStrike(this, windup);
        else if (melee) director.RegisterStrikes(this, strikeSteps);
        return true;
    }

    protected BrainContext BuildContext(float now, float dist, CombatDirector director)
    {
        Vector2 pos = transform.position;
        bool sight = PlayerTransform != null && EnemyLineOfSightUtility.HasLineOfSight(pos, (Vector2)PlayerTransform.position, PlayerTransform, transform);
        BrainContext c = new BrainContext
        {
            distance = dist,
            lineOfSight = sight,
            sightBlockedOnlyByBodies = !sight && PlayerTransform != null
                && EnemyLineOfSightUtility.HasSolidLineOfSight(pos, (Vector2)PlayerTransform.position, PlayerTransform, transform),
            selfHealth01 = HealthPercent,
            selfGuard01 = Defense != null && Defense.HasGuard ? Defense.GuardFill01 : 1f,
            alliesAttacking = director != null ? director.AlliesAttacking(this) : 0,
            playerRecovering = director != null && director.PlayerRecovering,
            // "Gorunur saldiri": oyuncu saldiriyor VE bu dusmana yakin (karsilik icin saldiriyi gozleyebilecek mesafe).
            playerAttacking = director != null && director.PlayerAttacking && dist <= 3.5f,
            intelligence = Intelligence,
            budgetAvailable = 99,
            lastMoveId = Machine.LastMoveId,
            sameMoveStreak = Machine.SameMoveStreak,
            pendingFollowUpId = Machine.PendingFollowUpId,
            observer = director != null ? director.Observer : null
        };
        ModifyContext(ref c);
        return c;
    }

    /// <summary>
    /// Hamlenin uyari suresi: yalniz hamle verisi + adil taban. Baski, tempo ve destek tamponlari (Rally saldiri hizi)
    /// KISALTMAZ; hiz tamponlari yalniz bekleme (CooldownScale) ve harekette etkilidir.
    /// </summary>
    protected float FairWindupFor(AttackDefinition m)
    {
        float scale = m != null ? Mathf.Max(1f, WindupScale(m)) : 1f;
        return AttackDefinition.FairWindupSeconds(m, CombatRules.Asset.minWindup, CombatRules.Asset.minHeavyWindup) * scale;
    }

    /// <summary>Hamleyi baslatir (alt siniflar ozel durumlarda dogrudan cagirabilir; karar kurallari yine gecerli).</summary>
    protected bool BeginMove(AttackDefinition m, float now)
    {
        if (m == null) return false;
        float windup = FairWindupFor(m);
        if (!Machine.Begin(m, windup, now))
        {
            if (m.IsAttack) { ReleaseLease(); CombatDirector.CancelStrikesFor(this); }
            return false;
        }
        if (!m.IsAttack) ReleaseLease();
        Motor.Stop();
        // Perk kancasi: YENI hamlenin hedef izlemesi erken biter (henuz taahhut edilmemis saldiri; uyari suresi degismez).
        trackCutUntil = m.IsAttack ? now + Mathf.Max(0f, m.trackSeconds - PerkHooks.EnemyTrackingCut(this)) : float.PositiveInfinity;
        pullUntil = -1f;

        // Perk kancasi: henuz taahhut edilmemis saldiri oyuncu yerine alternatif bir noktayi (suret) hedefleyebilir.
        altTargetActive = false;
        if (m.IsAttack)
        {
            altRanged = EnemyMoveLibrary.IsRangedMotion(m.motionIndex);
            altReach = altRanged ? 0f : Mathf.Max(0.4f, m.reach + m.lungeDistance);
            altTargetActive = PerkHooks.EnemyAlternativeTarget(this, altReach, altRanged, true, out altTarget);
        }

        if (PlayerTransform != null)
        {
            Vector2 to = (altTargetActive ? altTarget : (Vector2)PlayerTransform.position) - (Vector2)transform.position;
            // Ilk kare de ayni donus siniri altinda (derece/sn x deltaTime) ve bu karenin bosta donusuyle AYNI butceden
            // (inceleme 5, madde 5): karar karesinde iki donus ust uste binmez.
            if (to.sqrMagnitude > 0.0001f && Machine.CanTrack(now)) TurnAimBudgeted(to.normalized, m.trackDegreesPerSecond);
        }

        // Sahte hamlenin iptal ani durum makinesinde (Machine.Begin -> FeintTime); burada kare zamanlayicisi yok.
        if (m.guardDuringWindup) { SetDefenseGuarding(true); guardRaisedByMove = true; }

        moveThreatId = 0;
        if (m.IsAttack)
        {
            bool ranged = EnemyMoveLibrary.IsRangedMotion(m.motionIndex);
            EmitCombatAction(ranged ? EnemyCombatActionType.Cast : EnemyCombatActionType.Attack, m.IsHeavy ? 1.2f : 1f);
            if (!ranged || TelegraphsRangedMove(m))
            {
                TelegraphAttackMove(m, windup);
                moveThreatId = CurrentThreatId;
            }
        }
        if (brainLog) Debug.Log($"[Brain] {name} {m.id} hazirlik {windup:0.00}s int={Intelligence}", this);
        OnMovePrepare(m, windup);
        return true;
    }

    private void TickPrepare(float now)
    {
        AttackDefinition m = Machine.Move;
        if (m == null) return;
        Motor.Stop();

        if (Machine.CanTrack(now) && now <= trackCutUntil && PlayerTransform != null)
        {
            if (altTargetActive) altTargetActive = PerkHooks.EnemyAlternativeTarget(this, altReach, altRanged, false, out altTarget);
            Vector2 to = (altTargetActive ? altTarget : TrackTarget(m)) - (Vector2)transform.position;
            if (to.sqrMagnitude > 0.0001f)
            {
                TurnAimBudgeted(to.normalized, m.trackDegreesPerSecond);
                Telegraph.SetAim(Aim);
                // Uyarinin alani nisanla birlikte izlenir (son an / alan kacinmasi taahhutte donan nisanin alanina bakar).
                ThreatBridge.UpdateAreaAim(moveThreatId, Aim);
            }
        }
        ApplyFacing(transform.position.x + Aim.x);
        OnPrepareTick(m, now);
    }

    private void TickCommit(float now)
    {
        AttackDefinition m = Machine.Move;
        if (m == null) return;
        // Saldiri atilmasinin yonu taahhutte sabittir: engelden yan kaydirmayla yeni yon SECILMEZ, engelde durur
        // (inceleme 5, madde 5). Saldiri olmayan konum atilmalari (yan atilma, kacinma) engelden kayabilir.
        if (now < lungeUntil && lungeSpeed > 0f)
        {
            if (m.IsAttack) Motor.DashFixed(lungeDir, lungeSpeed);
            else Motor.Dash(lungeDir, lungeSpeed);
        }
        else Motor.Stop();
        CheckAltStrike(m);
        OnCommitTick(m, now);
    }

    /// <summary>Etkin evre: surete sabitlenmis yakin dovus saldirisi suretin konumuna ulasti mi (erisim + yay, donuk nisan).</summary>
    private void CheckAltStrike(AttackDefinition m)
    {
        if (!altStrikePending || m == null) return;
        Vector2 o = transform.position;
        if (!DecoyStrikeRules.MeleeReaches(o.x, o.y, Aim.x, Aim.y, Mathf.Max(0.4f, m.reach), m.arcDegrees, altStrikePoint.x, altStrikePoint.y))
            return;
        altStrikePending = false;
        PerkHooks.EnemyStrikeReachedAlternativeTarget(this);
    }

    /// <summary>Surete nisanli yakin dovus saldirisi temas etmeden bitti / kesildi: suret yerinde kalir.</summary>
    private void EndAltStrike()
    {
        if (!altStrikePending) return;
        altStrikePending = false;
        PerkHooks.EnemyAlternativeStrikeEnded(this);
    }

    private void HandleTransition(BrainTransition tr, float now)
    {
        AttackDefinition m = tr.move;
        switch (tr.to)
        {
            case EnemyBrainState.Commit:
                if (m != null && m.guardDuringWindup && m.IsAttack) LowerMoveGuard();
                // Atilma hizi ve yonu taahhut aninda bir kez sabitlenir (perk yavaslatmasi baslamis hamleyi etkilemez).
                float lungeDist = m != null && m.active > 0f ? CommitLungeDistance(m) : 0f;
                if (m != null && lungeDist > 0f)
                {
                    lungeDir = CommitLungeDirection(m);
                    if (lungeDir.sqrMagnitude < 0.0001f) lungeDir = Aim;
                    lungeSpeed = lungeDist / m.active;
                    lungeUntil = now + m.active;
                }
                else lungeSpeed = 0f;
                // Perk kancasi: alternatif noktaya nisanli saldiri taahhut edildi: hedef bu noktaya sabitlenir (nisan donuk).
                // Suret yalniz saldiri gercekten oraya ulasirsa tuketilir (yakin dovus: etkin evrede erisim + yay; mermi:
                // merminin kendi yolu). Inceleme 4, madde 7.
                if (altTargetActive)
                {
                    altTargetActive = false;
                    PerkHooks.EnemyCommittedAtAlternativeTarget(this, altTarget, altRanged);
                    altStrikePending = !altRanged;
                    altStrikePoint = altTarget;
                }
                // Alan saldirisi iniyor: Dash basladiginda alanin icinde olup darbe aninda disarida olan oyuncu bu tehdidi
                // kacinmis sayilir (defterden, bir kez; AreaDodge buradan). Icerideyse darbe yolu (ExecuteCommit) cozer.
                if (m != null && m.IsAttack && m.weight == ThreatWeight.Area && moveThreatId != 0 && PlayerTransform != null)
                    ThreatBridge.ResolveAreaStrike(moveThreatId, this, PlayerTransform.position);
                if (m != null) ExecuteCommit(m);
                CheckAltStrike(m); // etkin evrenin ilk ani (cok kisa etkin evre ayni karede biterse de)
                break;
            case EnemyBrainState.Recover:
                lungeSpeed = 0f;
                EndAltStrike();
                // Zincir devami: kira kisa sure korunur (sira beklemeden devam), yoksa birakilir.
                if (m == null || string.IsNullOrEmpty(m.followUpId)) ReleaseLease();
                if (m != null && !m.IsAttack) LowerMoveGuard();
                if (m != null) OnMoveRecover(m);
                break;
            case EnemyBrainState.Observe:
                if (tr.feint)
                {
                    // Sahte hamle (durum makinesinin zamanli iptali): hasarsiz biter, uyari ve tehdit kapanir.
                    CleanupMove(m, true);
                    break;
                }
                if (tr.from == EnemyBrainState.Recover)
                {
                    LowerMoveGuard();
                    if (m != null) OnMoveFinished(m);
                    if (m != null && !string.IsNullOrEmpty(m.followUpId)) nextDecisionTime = now; // zincir hemen karar verir
                    else if (leaseHeld) ReleaseLease();
                }
                break;
        }
    }

    // ───────────────────────── konumlanma ─────────────────────────

    /// <summary>
    /// Saldiri yokken konumlan: menzile gel; butce reddettiyse bekleme halkasinda dolas (kacis yolunu kapatmadan).
    /// Alt siniflar kendi kimliklerine gore ezer (destekci, menzilli, suikastci yan aci).
    /// </summary>
    protected virtual void TickPositioning(float now, float dist, bool refused)
    {
        if (PlayerTransform == null) { Motor.Stop(); return; }
        Vector2 pp = PlayerTransform.position;
        float pref = PreferredRange;
        float speed = GetEffectiveMoveSpeed(BaseMoveSpeed);
        if (refused && dist <= pref * 2.6f)
        {
            Vector2 hold = WaitingPosition(pp, pref, 40f);
            Motor.MoveTo(hold, speed * 0.65f, 0.15f);
            return;
        }
        if (dist > pref) Motor.MoveTo(pp, speed, pref * 0.9f);
        else if (dist < pref * 0.45f) Motor.MoveDirection((Vector2)transform.position - pp, speed * 0.6f);
        else Motor.Stop();
    }

    /// <summary>
    /// Sira bekleyen dusmanin konumu: oyuncunun cevresinde, saldiri menzilinin biraz disinda yan yan dolasir. Kacis yolu
    /// kurali: butun kacis yollarini kapatacak bir aciya girmez (gerekirse halkanin disinda bekler).
    /// </summary>
    protected Vector2 WaitingPosition(Vector2 playerPosition, float attackRange, float strafeDegreesPerSecond)
    {
        Vector2 fromPlayer = (Vector2)transform.position - playerPosition;
        if (fromPlayer.sqrMagnitude < 0.0001f) fromPlayer = Vector2.right;
        float desired = Mathf.Max(attackRange * 1.6f, attackRange + 1.2f);
        float selfAngle = Mathf.Atan2(fromPlayer.y, fromPlayer.x) * Mathf.Rad2Deg;
        CombatDirector d = CombatDirector.EnsureInstance();
        float angle;
        bool sealing = false;
        if (d != null)
            angle = EscapeLanes.ChooseHoldAngle(selfAngle, d.AnglesAroundPlayer(this, playerPosition), d.MinEscapeGap,
                strafeDegreesPerSecond * Time.deltaTime, out sealing);
        else
            angle = selfAngle + ((GetHashCode() & 1) == 0 ? 1f : -1f) * strafeDegreesPerSecond * Time.deltaTime;
        if (sealing) desired += 1.6f; // yolu kapatmamak icin halkanin disinda bekle
        float rad = angle * Mathf.Deg2Rad;
        return playerPosition + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * desired;
    }

    private void TickWander(float now)
    {
        if (now >= nextWanderTime || Vector2.Distance(transform.position, wanderTarget) < 0.35f)
        {
            float a = Roll01() * Mathf.PI * 2f;
            float r = 1.5f + Roll01() * 2f;
            wanderTarget = (Vector2)transform.position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            nextWanderTime = now + 1.25f + Roll01() * 1.2f;
        }
        Motor.MoveTo(wanderTarget, GetEffectiveMoveSpeed(BaseMoveSpeed * 0.5f), 0.3f);
        ApplyFacing(wanderTarget.x);
    }

    // ───────────────────────── nisan ─────────────────────────

    private void TurnAim(float now, float degreesPerSecond)
    {
        if (PlayerTransform == null) return;
        Vector2 to = (Vector2)PlayerTransform.position - (Vector2)transform.position;
        if (to.sqrMagnitude < 0.0001f) return;
        TurnAimBudgeted(to.normalized, degreesPerSecond);
    }

    /// <summary>Nisani bu karenin ortak donus butcesinden dondurur (AimTurnBudget).</summary>
    private void TurnAimBudgeted(Vector2 toDir, float degreesPerSecond)
    {
        if (Time.frameCount != turnFrame) { turnFrame = Time.frameCount; turnedThisFrame = 0f; }
        float allowed = AimTurnBudget.Allowed(degreesPerSecond, Time.deltaTime, turnedThisFrame);
        if (allowed <= 0f) return;
        Vector2 before = Aim;
        Aim = RotateToward(Aim, toDir, allowed);
        turnedThisFrame += Mathf.Abs(Vector2.SignedAngle(before, Aim));
    }

    protected static Vector2 RotateToward(Vector2 from, Vector2 to, float maxDegrees)
    {
        if (from.sqrMagnitude < 0.0001f) return to;
        float angle = Vector2.SignedAngle(from, to);
        float step = Mathf.Clamp(angle, -maxDegrees, maxDegrees);
        return (Vector2)(Quaternion.Euler(0f, 0f, step) * from).normalized;
    }

    /// <summary>Gard yayi nisanla ayni yone bakar (yon sinirli izleme gardi da sinirlar).</summary>
    public override Vector2 GetDefenseForward() => Aim.sqrMagnitude > 0.0001f ? Aim : FacingDirection;

    // ───────────────────────── kesinti ─────────────────────────

    protected override bool AcceptStun(float duration)
    {
        if (pendingBrokenStun || parryReactionDepth > 0) return true;
        AttackDefinition m = Machine.Move;
        bool armored = (m != null && m.superArmor) || PoiseSuperArmor;
        if (armored && Machine.IsActing && Machine.IsCommitted(Time.time) && duration < 0.9f)
        {
            if (Time.time - lastArmorPopup > 0.4f && DamagePopupManager.Instance != null)
            {
                lastArmorPopup = Time.time;
                DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.4f, "SARSILMAZ", new Color(0.85f, 0.75f, 0.6f), 4.5f);
            }
            return false;
        }
        return true;
    }

    protected override void OnStunApplied(float duration)
    {
        BrainTransition tr;
        if (Machine.Interrupt(pendingBrokenStun, duration, Time.time, false, out tr) && tr.interrupted)
            CleanupMove(tr.move, false);
        else if (tr.from != EnemyBrainState.Dead)
        {
            ReleaseLeaseIfIdle();
            if (!Machine.IsActing) CombatDirector.CancelStrikesFor(this); // adimlar arasinda kesilen zincir
        }
    }

    /// <summary>
    /// Parry tepkisi (ParryReaction.Apply): icindeki sersemleme kabul edilir ve hamleyi durum makinesi uzerinden keser
    /// (Machine.Interrupt -> CleanupMove: uyari, tehdit, kira). Zirh parry'lenmis saldiriyi surduremez.
    /// </summary>
    public void RunParryReaction(System.Action reaction)
    {
        if (reaction == null) return;
        parryReactionDepth++;
        try { reaction(); }
        finally { parryReactionDepth--; }
    }

    public override void HandleDefenseBrokenStarted(EnemyDamageResult result)
    {
        pendingBrokenStun = true;
        try { base.HandleDefenseBrokenStarted(result); }
        finally { pendingBrokenStun = false; }
    }

    /// <summary>Gard kirildi: gard durusu ya da gardli hazirlik acilir (kisa sarsinti); taahhutlu saldiri surer.</summary>
    public override void HandleGuardBroken(EnemyDamageResult result)
    {
        AttackDefinition m = Machine.Move;
        LowerMoveGuard();
        if (m != null && (!m.IsAttack || (m.guardDuringWindup && !Machine.IsCommitted(Time.time))))
        {
            BrainTransition tr;
            if (Machine.Interrupt(false, CombatClass == EnemyCombatClass.Boss ? 0.2f : 0.45f, Time.time, false, out tr) && tr.interrupted)
                CleanupMove(tr.move, false);
        }
        OnGuardBrokenReaction(result);
    }

    protected virtual void OnGuardBrokenReaction(EnemyDamageResult result) { }

    private void CleanupMove(AttackDefinition m, bool feint)
    {
        // Kesilen hamlenin takas icin ertelenmis darbesi de duser (inceleme 5, madde 2): kesilen dusman vurmaz. Yalniz kesilen
        // hamle bir saldiriysa (guncel kimlik onun); saldiri olmayan durusun kesilmesi onceki, bitmis saldirinin darbesine dokunmaz.
        if (m != null && m.IsAttack) DropDeferredHitsOfCurrentAttack();
        CancelTelegraph();
        Blade?.Cancel();
        ReleaseLease();
        if (!feint) CombatDirector.CancelStrikesFor(this); // sahte hamlenin devami planda kalir
        LowerMoveGuard();
        moveThreatId = 0;
        lungeSpeed = 0f;
        altTargetActive = false;
        EndAltStrike();
        Motor?.Halt();
        if (m != null) OnMoveInterrupted(m, feint);
        if (brainLog && m != null) Debug.Log($"[Brain] {name} {m.id} {(feint ? "sahte hamle" : "kesildi")}", this);
    }

    private void LowerMoveGuard()
    {
        if (!guardRaisedByMove) return;
        guardRaisedByMove = false;
        SetDefenseGuarding(false);
    }

    protected void ReleaseLease()
    {
        if (!leaseHeld) return;
        leaseHeld = false;
        CombatDirector.ReleaseFor(this);
    }

    private void ReleaseLeaseIfIdle()
    {
        if (!Machine.IsActing) ReleaseLease();
    }

    /// <summary>Alt siniflar icin: calisan hamleyi kes (ozel durum gecisi; kurallar makinede).</summary>
    protected void InterruptMove(float seconds, bool broken = false)
    {
        BrainTransition tr;
        if (Machine.Interrupt(broken, seconds, Time.time, false, out tr) && tr.interrupted)
            CleanupMove(tr.move, false);
    }

    /// <summary>Su an islenen sersemleme bir denge kirilmasindan mi (zirh bunu durduramaz).</summary>
    protected bool IsBreakStunPending => pendingBrokenStun;

    /// <summary>Taahhut edilmis mi (alt siniflarin ozel tepkileri icin).</summary>
    protected bool IsCommitted => Machine.IsCommitted(Time.time);

    protected override void OnDeathAnimationStart()
    {
        AttackDefinition m = Machine.Move;
        Machine.Kill(Time.time);
        CleanupMove(m, false);
        brainReady = false;
    }

    protected override void OnDisable()
    {
        ReleaseLease();
        CombatDirector.CancelStrikesFor(this);
        base.OnDisable();
    }
}
