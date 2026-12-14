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
    /// <summary>Son taahhut edilen atilmanin mesafesi (Hat 3D: yarik kenarinda kisalmayi test okur).</summary>
    public float LastLungeDistance { get; private set; }
    protected EnemyBladeSwing Blade { get; private set; }
    protected Transform PlayerTransform { get; private set; }
    protected PlayerController PlayerCtl { get; private set; }
    protected PlayerCombat PlayerCbt { get; private set; }
    protected EnemyIntelligence Intelligence { get; private set; }
    /// <summary>Izlenen nisan (birim vektor). Taahhutten sonra donar.</summary>
    protected Vector2 Aim { get; private set; } = Vector2.right;
    protected AttackDefinition CurrentMove => Machine.Move;
    public EnemyBrainState BrainState => Machine.State;
    /// <summary>Suren hamle ve nisan (Mühürlü elit yankisi/cekimi okur; yalniz okuma).</summary>
    public AttackDefinition ActiveMove => Machine.Move;
    public Vector2 AimDirection => Aim;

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

    // Onsezi Kehanet (asama 6 prototipi): muhurlenen hamle hedefini izlemez (nisan donar) ve sahte hamleyle iptal edilmez.
    private AttackDefinition sealedMove;
    public bool IsSealed => sealedMove != null && Machine.Move == sealedMove;
    /// <summary>Suren hamlenin zincirdeki devami (yoksa bos): Kehanet hayaleti icin.</summary>
    public string NextMoveId => Machine.Move != null ? Machine.Move.followUpId : null;
    /// <summary>Suren hamlenin kimligi (yoksa null); test ve olcum.</summary>
    public string CurrentMoveId => Machine.Move != null ? Machine.Move.id : null;

    public bool SealCurrentMove()
    {
        AttackDefinition m = Machine.Move;
        if (!brainReady || IsDying || m == null || !m.IsAttack || Machine.State != EnemyBrainState.Prepare || IsSealed) return false;
        sealedMove = m;
        trackCutUntil = float.NegativeInfinity;
        Machine.DropFeint();
        return true;
    }

    /// <summary>
    /// Onsezi menzilli hayaleti: tek mermili hazirlik suruyorsa atisin cikis yeri, yonu (o anki nisan), mermi hizi ve
    /// atisa kalan sure. Yelpaze/halka (TelegraphsRangedMove) ve yakin dovus hamlesi false.
    /// </summary>
    public bool TryForeseeShot(out Vector2 origin, out Vector2 direction, out float speed, out float secondsUntilShot)
    {
        AttackDefinition m = Machine.Move;
        origin = ShotOrigin; direction = Aim; speed = 0f; secondsUntilShot = -1f;
        if (!brainReady || IsDying || m == null || !m.IsAttack || Machine.State != EnemyBrainState.Prepare) return false;
        if (!EnemyMoveLibrary.IsRangedMotion(m.motionIndex) || TelegraphsRangedMove(m)) return false;
        speed = Mathf.Max(0.5f, ProjectileSpeedFor(m));
        secondsUntilShot = Machine.StateEnd - Time.time;
        return true;
    }

    /// <summary>Merminin ciktigi nokta (Onsezi menzilli hayaleti); atici siniflar namluyu verir.</summary>
    protected virtual Vector2 ShotOrigin => transform.position;
    private float nextDecisionTime;
    private float cornerHoldStart = -100f; // Hat 3D sikistirma: son "once yer degistir" penceresinin basi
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

    // ── V3 P4: ritim okuma ve aktif savunma; V3 P10: Saldiri Baskisi iki kanal (yuk + okuma) ──
    private AttackPressure pressure;
    // Baski esigi gecildi: gorunur savunma durusu (saf EnemyReadyStance). Durusu ilk kez gosteren saldiri karsilanmaz:
    // savunma gorunur durusla ONCEDEN belli olur; vurustaki secim gosterilen durustan guclu olamaz.
    private readonly EnemyReadyStance ready = new EnemyReadyStance();
    // V3 P10 inceleme (#2/#7): baskiyla kalkan pasif gardin gorunur kalkisi; son temas eden oyuncu saldirisinin koku.
    private readonly EnemyPassiveGuardTell guardTell = new EnemyPassiveGuardTell();
    private long lastStrikeRoot;
    private long lastDefendedRoot;
    private float lastFlinchAt = float.NegativeInfinity;
    private float behindSince = -1f;
    private float parryRetreatUntil = -1f;
    // Normal Parry'ye dayanan zincirin sonraki adimlarinin hasar carpani (zincir bitince 1).
    private float chainDamageScale = 1f;
    // Tepkisel savunma hamlesinin (siyrilma) taahhutte okunacak atilma yonu.
    private bool reactiveLungeActive;
    private Vector2 reactiveLungeDir;

    // ── V3 P6: atilma oncusu (once govde, sonra bicak) ──
    private AttackDefinition leadStrikeMove;
    private float leadStrikeAt;

    /// <summary>Son karar butce yuzunden reddedildi mi (bekleme halkasinda dolas).</summary>
    protected bool RefusedByBudget { get; private set; }

    // ───────────────────────── alt sinif sozlesmesi ─────────────────────────

    protected abstract EnemyArchetype Archetype { get; }
    /// <summary>Arketip (salt okunur; elit varsayilan profili gibi dis sorgular icin).</summary>
    public EnemyArchetype ArchetypeId => Archetype;

    /// <summary>Kod varsayilani hamleler (EnemySO.moveSet yoksa). Alt sinif elit hamle ekleyebilir (OnMovesBuilt).</summary>
    protected virtual List<AttackDefinition> BuildDefaultMoves() => EnemyMoveLibrary.For(Archetype);
    protected virtual void OnMovesBuilt(List<AttackDefinition> moves) { }
    protected virtual float DecisionInterval => 0.12f;
    /// <summary>
    /// Oncelikli kira (uzak saldirganlar, boss): sira beklemez (kullanici karari 2026-11-27) ama V3 P7 (tasarim 6.2) butce
    /// icindedir: kapasiteye sigmali, koordinasyon disinda sinirsiz tehdit uretmez. SkipsStrikeGate ile birlikte zorunlu kira.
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
    /// <summary>
    /// Taahhut aninda bir kez okunan atilma mesafesi (hiz = mesafe / atilma suresi; sonra degismez). V3 P6: atilma oncusu
    /// olan saldiri govdeyi hedefe erisiminin bir kismi kalana dek tasir (LeadLungeRules; yon donmus nisan, takip yok).
    /// </summary>
    protected virtual float CommitLungeDistance(AttackDefinition move)
    {
        if (move == null) return 0f;
        if (move.LeadSeconds > 0f && move.weight != ThreatWeight.Area && PlayerTransform != null)
            return LeadLungeRules.Distance(move.lungeDistance, Vector2.Distance(transform.position, PlayerTransform.position),
                move.reach, CombatCore.Rules.enemy.leadLungeStopOfReach);
        return move.lungeDistance;
    }
    /// <summary>
    /// Taahhut aninda bir kez okunan atilma yonu (varsayilan donmus nisan; tepkisel siyrilma kendi yanal yonu; V3 P6 saldiri
    /// olmayan acili atilma: geri adim / yan adim nisana gore lungeAngleDegrees).
    /// </summary>
    protected virtual Vector2 CommitLungeDirection(AttackDefinition move)
    {
        if (reactiveLungeActive && move != null && move.Has(AttackTag.Reactive) && !move.IsAttack) return reactiveLungeDir;
        if (move != null && !move.IsAttack && move.lungeAngleDegrees != 0f)
            return (Vector2)(Quaternion.Euler(0f, 0f, move.lungeAngleDegrees) * (Vector3)Aim);
        return Aim;
    }
    /// <summary>
    /// Hat 3D yarik zekasi (vahsi-dev.md bolum 5): bu dusman yarik kenarindan cekinir mi (bantta bosluga yurumez, yavaslar,
    /// saldiri atilmasi kenarda kisalir). Varsayilan: yariga dusebilen siniflar (Normal, Elit). Boss ve mini boss dusmez,
    /// cekinmez (yalniz dolasir). Vahsi (Zemberek) kenari umursamaz.
    /// </summary>
    protected virtual bool HeedsRiftEdge => CombatClass == EnemyCombatClass.Normal || CombatClass == EnemyCombatClass.Elite;
    /// <summary>Hat 3D: oyuncu yarik kenarindaysa bekleyen/yaklasan bu dusman oyuncunun acik tarafina dizilir (sikistirma).</summary>
    protected virtual bool CornersAtRift => true;
    /// <summary>Hazirlikta izlenen nokta (gorunur hareket; varsayilan oyuncunun konumu).</summary>
    protected virtual Vector2 TrackTarget(AttackDefinition move) => PlayerTransform != null ? (Vector2)PlayerTransform.position : (Vector2)transform.position;
    /// <summary>Turun ek bekleme carpani (tempo tablosu gibi). Yalniz bekleme; uyariya dokunmaz.</summary>
    protected virtual float ExtraCooldownScale => 1f;
    protected virtual float BaseMoveSpeed => enemyData != null ? enemyData.moveSpeed : 3.5f;
    protected virtual float DetectRange => enemyData != null ? enemyData.detectionRange : 8f;
    /// <summary>
    /// Taahhut disinda nisanin donus hizi (derece/sn). V3 P4: arketip profili (CombatCoreRules.enemy) varsa o, yoksa eski 540.
    /// </summary>
    protected virtual float IdleTurnDegreesPerSecond
    {
        get
        {
            float t = DefenseProfile.turnDegreesPerSecond;
            return t > 0f ? t : 540f;
        }
    }
    /// <summary>Toparlanmada yavas donus (profil; yoksa bosta donusun %35'i).</summary>
    protected virtual float RecoverTurnDegreesPerSecond
    {
        get
        {
            float t = DefenseProfile.recoverTurnDegreesPerSecond;
            return t > 0f ? t : IdleTurnDegreesPerSecond * 0.35f;
        }
    }

    /// <summary>
    /// V3 P4 arketip savunma profili (ritim okuma esikleri, karar gecikmesi, donus). V3 P8: boss profil verisinden kendi
    /// kimliginin profilini verir (ayni okuma, ayni gosterilmeden kullanilmaz kurali).
    /// </summary>
    protected virtual EnemyDefenseProfile DefenseProfile => EnemyDefenseProfiles.For(CombatCore.Rules.enemy, Archetype, IsElite);

    /// <summary>
    /// V3 P8: aktif savunma (okumayla blok/Parry/siyrilma, durus savunmasi) su an kilitli mi. Varsayilan hayir; boss acik
    /// durumunda (saldiri sonrasi aciklik, kirik gard) savunmaz.
    /// </summary>
    protected virtual bool ActiveDefenseLocked(float now) => false;

    /// <summary>
    /// V3 P8 tekrar kontrol siniri: oyuncunun verdigi kontrol suresi (Parry/Clash kesmesi sersemlemesi). Varsayilan aynen;
    /// boss ard arda kontrolde kisaltir (ControlFatigue). Cifte kirilma acikligi buna girmez.
    /// </summary>
    protected virtual float ScaleControlSeconds(float seconds) => seconds;

    // V3 P8: cifte kirilma acikligi (can hasari carpani; ozel bitiris potansiyeli).
    private float doubleOpenUntil = float.NegativeInfinity;
    /// <summary>Cifte kirilma acikligi suruyor mu.</summary>
    protected bool InDoubleBreakOpening => Time.time < doubleOpenUntil;

    /// <summary>Bu dusmanin oyuncuya dair su anki ritim okumasi (0..1; gorunur bar degil, karar girdisi; savunmanin kalitesi).</summary>
    public float AttackReadability => pressure != null ? pressure.Readability(Time.time) : 0f;

    /// <summary>
    /// Profilin pasif gardi su an kalkik mi (kalkan her zaman). V3 P10 inceleme (#2/#7): baskiyla kalkan gard (Duelist) okuma
    /// ya da yukun kendi esigiyle kosullanir ve yalniz gorunur kalkistan sonra, kaldiran saldiri disindaki vurusa, tepki
    /// payindan sonra gecerlidir; dusman savununca/kirilinca iner (nefes).
    /// </summary>
    protected bool PassiveGuardUp
    {
        get
        {
            EnemyDefenseProfile p = DefenseProfile;
            float now = Time.time;
            bool up = pressure != null
                ? EnemyDefenseChoice.GuardUp(p, pressure.Readability(now), pressure.Load(now))
                : EnemyDefenseChoice.GuardUp(p, 0f, 0f);
            if (!EnemyDefenseChoice.GuardNeedsTell(p)) return up;
            return guardTell.Active(up, lastStrikeRoot, now, CombatCore.Rules.enemy.minReactionSeconds);
        }
    }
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
        // V3 P4: normal Parry'ye dayanan zincirin adimlari zayiflamis gucle iner (ChainDamageScale).
        Blade.Swing(Aim, Mathf.Max(0.4f, move.reach), Mathf.Max(10f, move.arcDegrees), Mathf.Max(0.05f, move.active),
            MoveDamage(move) * ChainDamageScale, r => OnSwingResult(move, r), !move.parryable);
    }

    /// <summary>Parry'ye dayanan zincirin hasar carpani (zincir disinda 1).</summary>
    protected float ChainDamageScale => chainDamageScale;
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
        pressure = new AttackPressure(CombatCore.Rules.enemy);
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
        bool fromAsset = set != null && set.moves != null && set.moves.Count > 0;
        List<AttackDefinition> src = fromAsset ? set.CloneMoves() : BuildDefaultMoves();
        if (src != null) Moves.AddRange(src);
        // V3 P6 (tasarim 6.3): elit kimligi hamle verisidir; profil mekanigi ne olursa olsun arketip varsayilani eklenir
        // (asset hamle seti kendi elitini tanimlar). Alt sinifin profil mekanigi (OnMovesBuilt) bunun ustune gelir.
        if (IsElite && !fromAsset) EnemyMoveLibrary.ApplyElite(Archetype, Moves);
        OnMovesBuilt(Moves);
        // V3 P4 (tasarim 5): yakin dovus hamlesi gercek erisiminde baslar; uzun erisim yalniz uyarili atilmada. Kopyalar
        // uzerinde (asset verisi degismez). V3 P8: boss bas hamleleri de (profilin 99 ust menzili atilmanin gercek
        // erisimine iner; zincir adimlari, alan ve mermi degismez).
        for (int i = 0; i < Moves.Count; i++) EnemyReachRules.ClampToReach(Moves[i], CombatCore.Rules.enemy);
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

        // Hat 3D yarik zekasi: kim kenardan cekinir (sinif elitlesebilir; her kare okunur, ucuz).
        Motor.HeedEdges = HeedsRiftEdge;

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
                TurnAim(now, RecoverTurnDegreesPerSecond);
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
            if (FollowRally(now)) return; // Hat 3F: emir, oyuncu gorus disindayken de gecerli (gezinme yerine)
            TickWander(now);
            return;
        }

        TurnAim(now, IdleTurnDegreesPerSecond);
        ApplyFacing(pp.x);

        if (now >= nextDecisionTime)
        {
            nextDecisionTime = now + DecisionInterval;
            if (!HoldForCorner(now, pp) && TryDecide(now, dist)) return;
        }

        Machine.SetPositioning(true, now);
        if (FollowRally(now)) return; // Hat 3F: emir noktasi her turun kendi konumlanmasindan once gelir
        TickPositioning(now, dist, RefusedByBudget);
    }

    /// <summary>
    /// Hat 3D toplanma (Rally) noktasi (Kralin Komutani'nin emirleri): kayitli emir noktasi varken saldiri karari gelene
    /// kadar oraya yonelir. Konumlanmayi ezen alt siniflar (suikastci, buyucu...) da uyar; Parry sonrasi geri cekilme once gelir.
    /// </summary>
    private bool FollowRally(float now)
    {
        if (now < parryRetreatUntil) return false;
        if (!EnemyFieldPoints.TryNearestRally(transform.position, now, out Vector2 rally, out float rallyRadius)) return false;
        Motor.MoveTo(rally, GetEffectiveMoveSpeed(BaseMoveSpeed), Mathf.Max(0.2f, rallyRadius));
        return true;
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
        c.budgetAvailable = 99;
        c.budgetAllows = director != null ? BudgetProbeFor(director) : null;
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

    // V3 inceleme (P7-9 #9): yedek hamle suzgeci gercek kirayla ayni V3 istegi sorar (karmasiklik maliyeti, hamleye ozgu
    // oncelik BudgetExemptFor, agir aralik yalniz agir sinifta); eski threatCost / ThreatRequest.Legacy yoklamasi kalkti.
    private readonly List<StrikeStep> probeSteps = new List<StrikeStep>(8);
    private System.Func<AttackDefinition, bool> budgetProbe;
    private CombatDirector probeDirector;

    private System.Func<AttackDefinition, bool> BudgetProbeFor(CombatDirector director)
    {
        probeDirector = director;
        if (budgetProbe == null) budgetProbe = mv => BudgetAllowsNow(mv, probeDirector);
        return budgetProbe;
    }

    /// <summary>Yan etkisiz: bu saldiri icin TryReserveFor'un isteyecegi kira simdi verilir mi (cizelge ayrica sorulur).</summary>
    private bool BudgetAllowsNow(AttackDefinition m, CombatDirector director)
    {
        if (director == null || m == null || !m.IsAttack) return true;
        if (m.Has(AttackTag.FollowUp) && leaseHeld) return true; // zincir devami kirayi uzatir; karar TryReserveFor'da
        int count;
        if (m.Has(AttackTag.FollowUp) && director.StrikeProjected(this)) count = Mathf.Max(1, director.ProjectedStrikeCount(this));
        else
        {
            probeSteps.Clear();
            CollectStrikeSteps(m, probeSteps);
            count = Mathf.Max(1, probeSteps.Count);
        }
        bool priority = BudgetExemptFor(m);
        ThreatLeaseMode mode = CombatDirector.ModeFor(this, priority && SkipsStrikeGate(m), priority);
        ThreatRequest q = director.RequestFor(this, m, count, FairWindupFor(m) + m.CommitSeconds + 0.35f, mode);
        return director.CanReserve(this, q);
    }

    private bool TryReserveFor(AttackDefinition m, CombatDirector director)
    {
        if (director == null) { leaseHeld = false; return true; }
        float windup = FairWindupFor(m);
        // Savunulabilirlik (StrikeFairness V3): yakin dovus ve mermiler (tahmini ucus suresiyle). Plani yazilmis zincir
        // adimi, kaymasi plani bozmuyorsa yeniden sorulmaz.
        bool planned = m.Has(AttackTag.FollowUp) && director.StrikeProjected(this);
        // V3 inceleme (P7-9 #8): plandan kayan adim (kare kaymasi, butce reddi, karar gecikmesi) kaymis plani bozuyorsa plan
        // duser ve adim kalan dizisiyle yeniden sorulur; Confirm kaydirmayi sorgusuz yapmaz.
        if (planned && !director.ConfirmStillFair(this, windup + m.LeadSeconds)) planned = false;
        // V3 inceleme (P7-9 #2/#7): devam adimi suren zincirin kalan planli darbeleriyle siniflanir (zincir orta kalir).
        int projected = planned ? director.ProjectedStrikeCount(this) : 0;
        strikeSteps.Clear();
        if (!planned)
        {
            CollectStrikeSteps(m, strikeSteps);
            AddProjectileTravel(strikeSteps);
            if (!SkipsStrikeGate(m) && !director.StrikesAllow(this, strikeSteps, m.Has(AttackTag.FollowUp))) return false;
        }
        float duration = windup + m.CommitSeconds + 0.35f;
        // V3 P7: maliyet tehdit karmasikligindan; boss ve menzilliler butce icinde (oncelikli), durdurulamaz fitil zorunlu.
        int strikeCount = planned ? Mathf.Max(1, projected) : Mathf.Max(1, strikeSteps.Count);
        bool priority = BudgetExemptFor(m);
        ThreatLeaseMode mode = CombatDirector.ModeFor(this, priority && SkipsStrikeGate(m), priority);
        ThreatRequest q = director.RequestFor(this, m, strikeCount, duration, mode);
        bool ok = m.Has(AttackTag.FollowUp) && leaseHeld ? director.ReserveContinuation(this, q) : director.Reserve(this, q);
        if (!ok) return false;
        leaseHeld = true;
        if (planned) director.ConfirmStrike(this, windup + m.LeadSeconds); // V3 P6: darbe atilma oncusundan sonra
        else director.RegisterStrikes(this, strikeSteps);
        return true;
    }

    /// <summary>
    /// V3 P7: mermi adimlarina tahmini ucus suresi (mesafe / mermi hizi). Ucus uzunsa konumla kacinilabilir sayilir
    /// (StrikeFairnessRules.projectileSidestepSeconds). Hamle verisi degismez.
    /// </summary>
    private void AddProjectileTravel(List<StrikeStep> steps)
    {
        if (PlayerTransform == null) return;
        float dist = Vector2.Distance(transform.position, PlayerTransform.position);
        StrikeFairnessRules f = CombatCore.Rules.fairness;
        for (int i = 0; i < steps.Count; i++)
        {
            StrikeStep s = steps[i];
            if (s.move == null || !s.move.IsAttack || !EnemyMoveLibrary.IsRangedMotion(s.move.motionIndex) || s.travel > 0f) continue;
            float speed = Mathf.Max(0.5f, ProjectileSpeedFor(s.move));
            s.travel = Mathf.Max(0.05f, dist / speed);
            s.sidestep = s.travel >= f.projectileSidestepSeconds;
            steps[i] = s;
        }
    }

    /// <summary>Mermi hizi tahmini (birim/sn); menzilli alt sinif mermi prefab'inin hizini verir.</summary>
    protected virtual float ProjectileSpeedFor(AttackDefinition move) => CombatCore.Rules.fairness.defaultProjectileSpeed;

    /// <summary>Mermi prefab'inin hizi (Projectile / BossProjectile); yoksa varsayilan.</summary>
    protected static float PrefabProjectileSpeed(GameObject prefab)
    {
        if (prefab != null)
        {
            Projectile p = prefab.GetComponent<Projectile>();
            if (p != null && p.speed > 0f) return p.speed;
            BossProjectile b = prefab.GetComponent<BossProjectile>();
            if (b != null && b.speed > 0f) return b.speed;
        }
        return CombatCore.Rules.fairness.defaultProjectileSpeed;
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
            observer = director != null ? director.Observer : null,
            // V3 P10: baski = max(okuma, yuk) (duzensiz spam da gard/karsilik hamlelerini one cikarir).
            attackPressure = pressure != null ? pressure.Pressure(now) : 0f,
            playerPunishLocked = PlayerVisiblyPunished(now),
            // V3 P5: defter oyuncu lehine pozitif tutar; baglam dusman bakisindan.
            clashMomentum = CombatCore.Momentum != null ? -CombatCore.Momentum.Value(ThreatBridge.EntityId(this), now) : 0f,
            // V3 P7 kalabalik rolu (direktor dagitir; puan tercihi).
            role = director != null ? director.RoleOf(this) : EncounterRole.None,
            roleRules = director != null ? director.RoleRules : null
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
        float w = AttackDefinition.FairWindupSeconds(m, CombatRules.Asset.minWindup, CombatRules.Asset.minHeavyWindup) * scale;
        return EliteSeal.WindupFor(this, m, w); // Mühürlü elit (Çatlak Saat): adil taban altina inmez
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
        else if (!m.Has(AttackTag.Reactive)) ClearReady(); // kendi saldirisina gecen dusman savunma durusunu birakir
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
                // V3 P6: atilma oncusu olan hamlenin darbesi hazirlik + atilma aninda iner; uyari o ana gore.
                TelegraphAttackMove(m, windup + m.LeadSeconds);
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
        // V3 P6: atilma oncusu bitti, govde vardi: bicak simdi savrulur (gercek temas; Parry ve Clash bu savurusla).
        if (leadStrikeMove != null && leadStrikeMove == m && now >= leadStrikeAt)
        {
            leadStrikeMove = null;
            Motor.Stop();
            StrikeNow(m);
        }
        CheckAltStrike(m);
        OnCommitTick(m, now);
    }

    /// <summary>Darbe ani: alan saldirisinin kacinma cozumu, yurutme (savurus) ve suret temasi.</summary>
    private void StrikeNow(AttackDefinition m)
    {
        if (m == null) return;
        // Alan saldirisi iniyor: Dash basladiginda alanin icinde olup darbe aninda disarida olan oyuncu bu tehdidi
        // kacinmis sayilir (defterden, bir kez; AreaDodge buradan). Icerideyse darbe yolu (ExecuteCommit) cozer.
        if (m.IsAttack && m.weight == ThreatWeight.Area && moveThreatId != 0 && PlayerTransform != null)
            ThreatBridge.ResolveAreaStrike(moveThreatId, this, PlayerTransform.position);
        ExecuteCommit(m);
        CheckAltStrike(m); // etkin evrenin ilk ani (cok kisa etkin evre ayni karede biterse de)
    }

    /// <summary>V3 P6: atilma oncusu basladi (govde tasiniyor, bicak henuz savrulmadi). Sicrama/atilma gorunumu icin.</summary>
    protected virtual void OnLeadLungeStarted(AttackDefinition move) { }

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
                // V3 P6: atilma oncusu varsa atilma yalniz onculuk suresince (bicak sonra savrulur).
                float lead = m != null ? m.LeadSeconds : 0f;
                float lungeTime = m != null ? (lead > 0f ? lead : m.active) : 0f;
                if (m != null && lungeDist > 0f && lungeTime > 0f)
                {
                    lungeDir = CommitLungeDirection(m);
                    if (lungeDir.sqrMagnitude < 0.0001f) lungeDir = Aim;
                    // Hat 3D: kenardan cekinen dusmanin atilmasi yarik kenarinda kisalir (bitis kenara 1,1 m'den yakin olmaz).
                    if (HeedsRiftEdge) lungeDist = RiftAwareness.ClampLunge(transform.position, lungeDir, lungeDist);
                    LastLungeDistance = lungeDist;
                    lungeSpeed = lungeDist / lungeTime;
                    lungeUntil = now + lungeTime;
                }
                else lungeSpeed = 0f;
                // V3 P4/P6: tepkisel siyrilma ve acili adim (geri adim) gorunur atilmadir (atilma animasyonu + iz). Kendi
                // atilmasini bildiren siniflar (Dasher, Deadeye) burada tekrar bildirilmez (Resonator olcegi cift saymasin).
                if (m != null && !m.IsAttack && (m.Has(AttackTag.Reactive) || m.lungeAngleDegrees != 0f) && lungeSpeed > 0f)
                    EmitCombatAction(EnemyCombatActionType.Dash);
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
                if (m != null && lead > 0f && m.IsAttack)
                {
                    // Bicak govde vardiginda (atilma oncusu bitince) savrulur: TickCommit baslatir.
                    leadStrikeMove = m;
                    leadStrikeAt = now + lead;
                    OnLeadLungeStarted(m);
                    break;
                }
                StrikeNow(m);
                break;
            case EnemyBrainState.Recover:
                lungeSpeed = 0f;
                reactiveLungeActive = false;
                // V3 P6: atilma oncusunun bicagi henuz savrulmadiysa (kare takilmasi Commit'i tek Update'te atladi) taahhut
                // edilmis darbe kaybolmaz: once savrulur (gercek temas, Parry/Clash ve isabet yine bu savurusla).
                if (LeadLungeRules.StrikeBeforeRecover(leadStrikeMove != null && leadStrikeMove == m, tr.interrupted))
                {
                    leadStrikeMove = null;
                    Motor.Stop();
                    StrikeNow(m);
                }
                leadStrikeMove = null;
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
                    if (m == null || string.IsNullOrEmpty(m.followUpId)) chainDamageScale = 1f; // zincir bitti
                }
                break;
        }
    }

    // ───────────────────────── konumlanma ─────────────────────────

    /// <summary>
    /// Saldiri yokken konumlan: menzile gel; butce reddettiyse bekleme halkasinda dolas (kacis yolunu kapatmadan).
    /// V3 P7: kalabalik rolu konumu secer -- kusatici baskicinin yanindan yaklasir, cezalandirici orta mesafede bekler,
    /// destekci (muhafiz) korudugu yoldasin onune gecer. Alt siniflar kendi kimliklerine gore ezer (destekci, menzilli,
    /// suikastci yan aci).
    /// </summary>
    protected virtual void TickPositioning(float now, float dist, bool refused)
    {
        if (PlayerTransform == null) { Motor.Stop(); return; }
        Vector2 pp = PlayerTransform.position;
        float pref = PreferredRange;
        float speed = GetEffectiveMoveSpeed(BaseMoveSpeed);
        // V3 P4: Parry'lenip kesilen dusman (profil: Melee) kisa sure geri cekilir.
        if (now < parryRetreatUntil)
        {
            Motor.MoveDirection((Vector2)transform.position - pp, speed * 0.7f);
            return;
        }
        CombatDirector director = CombatDirector.EnsureInstance();
        EncounterRole role = director != null ? director.RoleOf(this) : EncounterRole.None;
        if (refused && dist <= pref * 2.6f)
        {
            Vector2 hold = WaitingPosition(pp, pref, 40f);
            Motor.MoveTo(hold, speed * 0.65f, 0.15f);
            return;
        }
        // Rolu olan bekleyen (cezalandirici, destekci) saldiri kararina kadar kendi konumunu tutar.
        if (!refused && (role == EncounterRole.Punisher || role == EncounterRole.Support) && dist <= pref * 3f
            && TryRoleHold(director, role, pp, pref, out Vector2 roleHold))
        {
            Motor.MoveTo(roleHold, speed * 0.75f, 0.2f);
            return;
        }
        if (dist > pref)
        {
            // Kusatici yaklasirken aci degistirir: baskicinin yanindaki noktaya (kacis yolunu kapatmayan aciysa).
            Vector2 approach = pp;
            // Hat 3D sikistirma: oyuncu yarik kenarindaysa acik taraftan yaklas (bosluk oyuncunun arkasinda kalsin).
            if (CornersAtRift && dist > pref * 1.2f && RiftAwareness.TryCornerAngle(pp, out float corner))
            {
                float target = corner + CornerSpread(corner);
                if (director == null || !EscapeLanes.WouldSeal(director.AnglesAroundPlayer(this, pp), target, director.MinEscapeGap))
                {
                    float rad = target * Mathf.Deg2Rad;
                    approach = pp + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * pref * 0.9f;
                    if (HeedsRiftEdge) approach = RiftAwareness.KeepOffEdge(approach);
                }
            }
            if (role == EncounterRole.Flank && director != null && director.TryPressureAnchor(this, out float anchor) && dist > pref * 1.3f)
            {
                Vector2 from = (Vector2)transform.position - pp;
                float self = Mathf.Atan2(from.y, from.x) * Mathf.Rad2Deg;
                float target = RoleAssigner.FlankAngle(anchor, self, director.RoleRules);
                if (!EscapeLanes.WouldSeal(director.AnglesAroundPlayer(this, pp), target, director.MinEscapeGap))
                {
                    float rad = target * Mathf.Deg2Rad;
                    approach = pp + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * pref * 0.9f;
                }
            }
            Motor.MoveTo(approach, speed, approach == pp ? pref * 0.9f : 0.2f);
        }
        // Sikistirma yan adimi geri cekilmeden once gelir: kenardaki oyuncunun bosluk tarafindaki dusman icin "oyuncudan uzaklas"
        // bosluga yurumek demekti, kenar dikkati onu durduruyordu ve dusman orada takiliyordu.
        else if (CornersAtRift && TryCornerSidestep(director, pp, dist, pref, out Vector2 side)) Motor.MoveTo(side, speed * 0.6f, 0.1f);
        else if (dist < pref * 0.45f) Motor.MoveDirection((Vector2)transform.position - pp, speed * 0.6f);
        else Motor.Stop();
    }

    /// <summary>
    /// Hat 3D sikistirma, saldiri karari: oyuncu yarik kenarindayken dusman kendi sikistirma acisindan 35 dereceden uzaksa
    /// vurmadan once en cok CornerHold saniye yer degistirir, sonra CornerFree saniye serbestce saldirir. Saldiri dongusu
    /// konumlanmaya cok az zaman biraktigi icin yalniz konumlanmada yon degistirmek olculebilir etki yapmadi (vahsi-dev.md
    /// bolum 8). Bedeli: oyuncu kenardayken saldiri temposu biraz duser (tehlikeli konum kisa bir nefes verir).
    /// </summary>
    private bool HoldForCorner(float now, Vector2 pp)
    {
        if (!CornersAtRift || !UsesBasePositioning() || !RiftAwareness.TryCornerAngle(pp, out float corner)) return false;
        Vector2 from = (Vector2)transform.position - pp;
        float off = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(from.y, from.x) * Mathf.Rad2Deg, corner + CornerSpread(corner)));
        return RiftAwareness.HoldBeforeStrike(off, now, ref cornerHoldStart);
    }

    private static readonly Dictionary<System.Type, bool> basePositioning = new Dictionary<System.Type, bool>();

    /// <summary>
    /// Konumlanmasini kendisi yazan alt sinif (boss, suikastci, menzilliler...) sikistirma acisina yurumez; ona "vurmadan once
    /// bekle" demek yalniz saldiri suresini yerdi. Bekleme yalniz taban konumlanmayi (yan adim, yaklasma) kullananlara.
    /// </summary>
    private bool UsesBasePositioning()
    {
        System.Type type = GetType();
        if (!basePositioning.TryGetValue(type, out bool uses))
        {
            System.Reflection.MethodInfo m = type.GetMethod(nameof(TickPositioning),
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            basePositioning[type] = uses = m != null && m.DeclaringType == typeof(EnemyBrain);
        }
        return uses;
    }

    /// <summary>
    /// Hat 3D sikistirma, menzil icinde: karar sirasini bekleyen dusman (butce reddetmedi, yani bekleme halkasina gitmez)
    /// oyuncu yarik kenarindaysa durmaz, ayni uzaklikta kendi sikistirma acisina yan adim atar (yuruyus hizinin %60i). Kucuk
    /// kalabalikta dusmanlarin cogu zamani burada gecer; yalniz yaklasirken ve beklerken yon degistirmek olculebilir etki
    /// yapmadi (vahsi-dev.md bolum 8). Kacis yolu kurali once gelir.
    /// </summary>
    private bool TryCornerSidestep(CombatDirector director, Vector2 pp, float dist, float pref, out Vector2 side)
    {
        side = default;
        if (!RiftAwareness.TryCornerAngle(pp, out float corner)) return false;
        Vector2 from = (Vector2)transform.position - pp;
        float self = Mathf.Atan2(from.y, from.x) * Mathf.Rad2Deg;
        float spread = CornerSpread(corner);
        if (Mathf.Abs(Mathf.DeltaAngle(self, corner + spread)) < 12f) return false;
        float radius = Mathf.Clamp(dist, pref * 0.6f, pref);
        float step = RiftAwareness.StepAroundOpenSide(self, corner, spread, Mathf.Max(60f * Time.deltaTime * 4f, RiftAwareness.MinStepDegrees(radius)));
        if (director != null && EscapeLanes.WouldSeal(director.AnglesAroundPlayer(this, pp), step, director.MinEscapeGap)) return false;
        float rad = step * Mathf.Deg2Rad;
        side = pp + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius;
        if (HeedsRiftEdge) side = RiftAwareness.KeepOffEdge(side);
        return true;
    }

    /// <summary>Cezalandirici / destekci rol konumu (kacis yolu kurali gecerli); yoksa false.</summary>
    private bool TryRoleHold(CombatDirector director, EncounterRole role, Vector2 playerPosition, float attackRange, out Vector2 hold)
    {
        hold = transform.position;
        if (director == null) return false;
        if (role == EncounterRole.Support)
        {
            if (!director.TryProtectAnchor(this, out Vector2 ally)) return false;
            Vector2 toAlly = ally - playerPosition;
            float allyDist = toAlly.magnitude;
            if (allyDist < 0.01f) return false;
            float ring = Mathf.Max(attackRange * 1.1f, allyDist - director.RoleRules.guardAheadOfAlly);
            hold = playerPosition + toAlly / allyDist * ring;
            return true;
        }
        hold = WaitingPosition(playerPosition, attackRange, 30f);
        return true;
    }

    /// <summary>
    /// Sira bekleyen dusmanin konumu: oyuncunun cevresinde, saldiri menzilinin biraz disinda yan yan dolasir. Kacis yolu
    /// kurali: butun kacis yollarini kapatacak bir aciya girmez (gerekirse halkanin disinda bekler). V3 P7: kusatici
    /// baskicinin yanina dogru aci degistirir, cezalandirici daha genis halkada bekler.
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
        {
            List<float> others = d.AnglesAroundPlayer(this, playerPosition);
            angle = EscapeLanes.ChooseHoldAngle(selfAngle, others, d.MinEscapeGap, strafeDegreesPerSecond * Time.deltaTime, out sealing);
            EncounterRole role = d.RoleOf(this);
            float ringScale = RoleAssigner.RingScale(role, d.RoleRules);
            if (ringScale > 0f) desired = Mathf.Max(attackRange * ringScale, attackRange + 0.8f);
            if (role == EncounterRole.Flank && d.TryPressureAnchor(this, out float anchor))
            {
                float target = RoleAssigner.FlankAngle(anchor, selfAngle, d.RoleRules);
                float step = RoleAssigner.StepToward(selfAngle, target, strafeDegreesPerSecond * 1.5f * Time.deltaTime);
                if (!EscapeLanes.WouldSeal(others, step, d.MinEscapeGap)) { angle = step; sealing = false; }
            }
        }
        else
            angle = selfAngle + ((GetHashCode() & 1) == 0 ? 1f : -1f) * strafeDegreesPerSecond * Time.deltaTime;
        // Hat 3D sikistirma: oyuncu yarik kenarindaysa bekleyen dusman oyuncunun acik tarafina kayar (bosluk oyuncunun
        // arkasinda kalir). Kacis yolu kurali once gelir: kapatacaksa bu adim atilmaz.
        if (CornersAtRift && !sealing && RiftAwareness.TryCornerAngle(playerPosition, out float corner))
        {
            float spread = CornerSpread(corner);
            // Hedef en az 0,35 m ileride: kare basina birkac santimlik adim hareketin durma payinin icinde kalip dusmani yerinde tutuyordu.
            float stepDeg = Mathf.Max(strafeDegreesPerSecond * 1.5f * Time.deltaTime, RiftAwareness.MinStepDegrees(desired));
            float step = RiftAwareness.StepAroundOpenSide(angle, corner, spread, stepDeg);
            if (d == null || !EscapeLanes.WouldSeal(d.AnglesAroundPlayer(this, playerPosition), step, d.MinEscapeGap)) angle = step;
        }
        if (sealing) desired += 1.6f; // yolu kapatmamak icin halkanin disinda bekle
        float rad = angle * Mathf.Deg2Rad;
        Vector2 hold = playerPosition + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * desired;
        return HeedsRiftEdge ? RiftAwareness.KeepOffEdge(hold) : hold;
    }

    /// <summary>
    /// Hat 3D sikistirma: dusmanlar acik tarafin ortasina yigilmasin diye her biri kendi sabit yanina (-55..55 derece) yayilir;
    /// boylece oyuncunun onunde bir yay olusur, kacis yolu yaylarin arasinda kalir.
    /// </summary>
    private float CornerSpread(float corner)
    {
        int h = ThreatBridge.EntityId(this);
        return ((h & 7) - 3.5f) / 3.5f * 55f;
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
        // V3 P4: arkaya gecen oyuncuya aninda donus yok (BehindTurnDelay: profil; alt sinif kipine gore degistirir, ornegin
        // kalkansiz gozu donmus Warden gecikmesiz doner).
        if (!EnemyTurnRules.CanTurn(Vector2.Angle(Aim, to), CombatCore.Rules.enemy.backAngleDegrees, BehindTurnDelay, now, ref behindSince))
            return;
        TurnAimBudgeted(to.normalized, degreesPerSecond);
    }

    /// <summary>
    /// M/K (K13): karar dongusunu tutan senaryo karesinde (boss yurutulurken) nisan bostaki gibi oyuncuyu izler; yalniz
    /// gozlem/konumlanmada (hazirlik ve taahhut nisani kendi kurallarinda kalir).
    /// </summary>
    protected void TrackPlayerWhileIdle(float now)
    {
        EnemyBrainState s = Machine.State;
        if (s != EnemyBrainState.Observe && s != EnemyBrainState.Position) return;
        TurnAim(now, IdleTurnDegreesPerSecond);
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

    /// <summary>Arkaya gecen hedefe donmeden once bekleme (sn; profil). Alt sinif kipine gore degistirebilir.</summary>
    protected virtual float BehindTurnDelay => DefenseProfile.behindTurnDelay;

    // ───────────────────────── V3 P4: ritim okuma ve aktif savunma ─────────────────────────

    /// <summary>
    /// Oyuncu gorunur bir zorunlu kilitte mi (dusman blogu/Parry'si ya da kirilan gard: geri tepme/sarsilma pozuyla
    /// gorunur). Cezalandirma hamleleri yalniz bu durumda secilir; normal toparlanma ve gizli bekleme okunmaz.
    /// </summary>
    protected static bool PlayerVisiblyPunished(float now)
    {
        ActionResolver a = CombatCore.Actions;
        if (a == null) return false;
        return IsPunishClass(a.LockOf(ActionKind.Attack, now).lockClass) || IsPunishClass(a.LockOf(ActionKind.Parry, now).lockClass);
    }

    private static bool IsPunishClass(ActionLockClass c) => c == ActionLockClass.Punish || c == ActionLockClass.GuardBreak;

    /// <summary>
    /// Oyuncu bir saldiriyi TAAHHUT etti (PlayerCombat.CommitAttack): saldirinin yoneldigi (erisim + nisan yayi icindeki)
    /// dusmanlar onu gozler. Girdi, tampon ve bekleme okunmaz; yalniz gorunur, baslamis saldiri.
    /// </summary>
    public static void ObservePlayerAttack(PlayerAttackObservation o)
    {
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        EnemyDefenseRules r = CombatCore.Rules.enemy;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyBrain b = all[i] as EnemyBrain;
            if (b == null || b.IsDying || !b.brainReady) continue;
            Vector2 e = b.transform.position;
            if (!StrikeObservation.Aimed(o.origin.x, o.origin.y, o.aim.x, o.aim.y, o.reach, o.arcDegrees, e.x, e.y,
                    r.observeArcSlackDegrees, r.observeReachSlack))
                continue;
            b.OnPlayerAttackObserved(o);
        }
    }

    /// <summary>Oyuncu araya savunma koydu (Parry, Dash, Clash, Gard, Kanli Kabul): butun dusmanlarin okumasi sifirlanir.</summary>
    public static void NotifyPlayerDefended()
    {
        NotifyPlayerDefended(PlayerDefenseReach.All, 0, false);
    }

    /// <summary>Yalniz bu dusmanin (ThreatBridge.EntityId) okumasi sifirlanir (Gard: dusuk odullu savunma). 0 = kimse.</summary>
    public static void NotifyPlayerDefended(int enemyId)
    {
        NotifyPlayerDefended(PlayerDefenseReach.Owner, enemyId, false);
    }

    /// <summary>
    /// V3 P10: oyuncu savunmasi. reach okumanin kimde sifirlanacagi (PlayerDefenseReading.Reach); relieveOwnerLoad ise
    /// tehdidin sahibi olan dusmanin (ownerId) yuku yariya iner (PlayerDefenseReading.RelievesOwnerLoad). Oteki dusmanlarin
    /// yuku degismez: bir dusmanin saldirisini savunmak otekinin dovulmesini bitirmez.
    /// </summary>
    public static void NotifyPlayerDefended(PlayerDefenseReach reach, int ownerId, bool relieveOwnerLoad)
    {
        if (reach == PlayerDefenseReach.None) return;
        if (reach == PlayerDefenseReach.Owner && ownerId == 0) return;
        float now = Time.time;
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyBrain b = all[i] as EnemyBrain;
            if (b == null || b.pressure == null) continue;
            bool owner = ownerId != 0 && ThreatBridge.EntityId(b) == ownerId;
            if (reach == PlayerDefenseReach.Owner && !owner) continue;
            b.pressure.NotePlayerDefense(now, relieveOwnerLoad && owner);
            b.ClearReady();
            if (reach == PlayerDefenseReach.Owner) return;
        }
    }

    /// <summary>V3 P10 karsilasma sifirlamasi (CombatDirector.ResetEncounter): butun dusmanlarin okumasi ve yuku sifirlanir.</summary>
    public static void ResetAllPressure()
    {
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyBrain b = all[i] as EnemyBrain;
            if (b == null || b.pressure == null) continue;
            b.pressure.Reset();
            b.ClearReady();
        }
    }

    /// <summary>
    /// V3 P10: gard ya da denge kirildi, dusman gercekten sendeledi (oyuncunun Parry/Clash kesmesi, cifte kirilma): yuk 0'a
    /// iner, hazir durus duser (aciklik gercektir). Vurus irkilmesi (hafif ya da agir isabet tepkisi) buraya gelmez: spam ve
    /// kombonun agir son adimi kendi irkilmesiyle yuku silemez; agir darbe gardi KIRARSA (HandleGuardBroken) yuk sifirlanir.
    /// </summary>
    protected void NotePressureOpened()
    {
        pressure?.ClearLoad();
        ClearReady();
    }

    /// <summary>Gozlenen saldiri bu dusmana gercekten indi (isabet serisi; HitLanded olgusundan).</summary>
    public void NotePlayerHitLanded(long rootId)
    {
        pressure?.NoteHit(rootId);
    }

    private void OnPlayerAttackObserved(PlayerAttackObservation o)
    {
        if (pressure == null) return;
        float now = Time.time;
        Vector2 toPlayer = o.origin - (Vector2)transform.position;
        // V3 P10: on yayin disindan (yan/arka) gelen saldiri ne yuk ne okuma yazar: arkadan vurmak hala cevaptir.
        Vector2 fwd = GetDefenseForward();
        Vector2 self = transform.position;
        if (!EnemyDefenseChoice.ObservedFromFront(fwd.x, fwd.y, self.x, self.y, o.origin.x, o.origin.y,
                CombatCore.Rules.enemy.defenseArcHalfDegrees))
            return;
        EnemyDefenseProfile prof = DefenseProfile;
        // V3 P10 inceleme (#1): savunamayan dusmana (kirik, sendeleme, kendi hamlesi/toparlanmasi, boss senaryolu arasi)
        // gelen saldiri yuke yazmaz: acikligi cezalandiran kombo dusmani tam savunmayla geri getirmez.
        bool canDefend = CanActivelyDefend(now) && !IsInScriptedPause;
        bool tellGuard = EnemyDefenseChoice.GuardNeedsTell(prof);
        bool guardBefore = tellGuard && EnemyDefenseChoice.GuardUp(prof, pressure.Readability(now), pressure.Load(now));
        RhythmBreak br = pressure.Observe(new PlayerAttackSample
        {
            rootId = o.rootId, time = now, moveKey = o.moveKey,
            dirDeg = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg,
            heavy = o.heavy, accent = o.accent, dashAttack = o.dashAttack,
            enemyOpen = !canDefend
        });

        float read = pressure.Readability(now);
        float load = pressure.Load(now);
        // Pasif gard (Duelist): yalniz serbestken ve gorunur kalkar; kaldiran saldiri gardlanmaz.
        bool guardRaised = false;
        if (tellGuard)
        {
            if (!canDefend) guardTell.Clear();
            else guardRaised = guardTell.Observe(guardBefore, EnemyDefenseChoice.GuardUp(prof, read, load), o.rootId, now);
        }
        // Nefes: savunmadan sonraki ilk saldiriya tepkisel hamle (siyrilma / zirhli karsilik) baslamaz.
        bool canReact = Machine.CanDecide && !pressure.FirstAttackAfterDefense;
        EnemyDefenseKind k = EnemyDefenseChoice.Choose(prof, read, load, canDefend, CanBlockNow, CanParryNow, canReact);
        if (brainLog && k != EnemyDefenseKind.None) Debug.Log($"[Brain] {name} okuma {read:0.00} yuk {load:0.00} -> {k}", this);
        if (k == EnemyDefenseKind.Slip || k == EnemyDefenseKind.ArmoredCounter)
        {
            if (br != RhythmBreak.None) ClearReady();
            TryBeginReactiveDefense(k, o, now);
            return;
        }
        // Gosterilen durus: taze durus ya da guclenen secim (Parry -> Perfect) yeniden gosterilir; vurus bundan guclu olamaz.
        // V3 P10: ritim bozumu durusu yalniz secim savunma vermiyorsa kapatir (yuk suruyorsa durus ve onun koku korunur).
        EnemyDefenseKind show = ready.Observe(k, br != RhythmBreak.None, o.rootId, now, CombatCore.Rules.enemy.readyHoldSeconds);
        if (show != EnemyDefenseKind.None) ShowDefenseReady(show);
        else if (guardRaised) ShowPassiveGuardRaised();
    }

    /// <summary>V3 P10 inceleme (#2): baskiyla kalkan pasif gardin gorunur uyarisi (halka, poz, kisa metin).</summary>
    private void ShowPassiveGuardRaised()
    {
        float hold = Mathf.Max(0.1f, CombatCore.Rules.enemy.readyHoldSeconds);
        EnemyStateFeedback.EnsureFor(gameObject)?.ShowState(EnemyStateFeedbackType.Guard, hold);
        NotifyDefensePose(EnemyDefensePose.Ready, 0.5f);
        CombatCallout.Show(CalloutCatalog.EnemyGuard, transform.position + Vector3.up * 1.7f);
    }

    /// <summary>Su an aktif savunma yapabilir mi (serbest durum ya da acikca isaretli gard hamlesi; tasarim 3.3).</summary>
    protected bool CanActivelyDefend(float now)
    {
        if (IsDying || ActiveDefenseLocked(now)) return false;
        AttackDefinition m = Machine.Move;
        return EnemyDefenseChoice.CanAct(Machine.State, m != null && m.guardDuringWindup, m == null || m.IsAttack, Machine.IsCommitted(now));
    }

    private bool CanBlockNow => Defense != null && Defense.HasGuard && !Defense.IsGuardBroken && !Defense.IsBroken;
    // Parry gardla yapilir: kirik gard aktif savunmayi acar (tasarim 3.4).
    private bool CanParryNow => Defense == null || (!Defense.IsGuardBroken && !Defense.IsBroken);

    private void ClearReady()
    {
        ready.Clear();
        guardTell.Clear(); // V3 P10 inceleme: savunma/kirilma/kendi saldirisi pasif gardi da indirir (nefes)
    }

    /// <summary>Gorunur savunma durusu: halka, kisa metin ve prosedurel poz (yeni klip yok).</summary>
    private void ShowDefenseReady(EnemyDefenseKind k)
    {
        float hold = Mathf.Max(0.1f, CombatCore.Rules.enemy.readyHoldSeconds);
        EnemyStateFeedback.EnsureFor(gameObject)?.ShowState(EnemyStateFeedbackType.Guard, hold);
        NotifyDefensePose(EnemyDefensePose.Ready, k == EnemyDefenseKind.PerfectParry ? 1f : 0.7f);
        Color c = k == EnemyDefenseKind.Block ? new Color(0.45f, 0.85f, 1f)
            : (k == EnemyDefenseKind.PerfectParry ? new Color(1f, 0.35f, 0.3f) : new Color(0.72f, 0.5f, 1f));
        CombatCallout.Show(CalloutCatalog.EnemyRead, transform.position + Vector3.up * 1.7f, null, c);
    }

    /// <summary>
    /// Okuma esiginde tepkisel savunma hamlesi (siyrilma / zirhli karsilik): kendi hazirligi, butcesi, uyarisi. V3 P10
    /// inceleme (#11): saldiri olan tepkisel hamle direktor/adalet kirasini alamazsa (kalabalik oda) ayni turun saldiri
    /// olmayan yedegi denenir (Berserker zirhli durusu): butce dolu diye duzensiz spam savunmasiz kalmaz.
    /// </summary>
    private void TryBeginReactiveDefense(EnemyDefenseKind k, PlayerAttackObservation o, float now)
    {
        if (!Machine.CanDecide) return;
        AttackDefinition m = null;
        for (int i = 0; i < Moves.Count; i++)
        {
            AttackDefinition c = Moves[i];
            if (c == null || !c.Has(AttackTag.Reactive) || c.defenseKind != (int)k) continue;
            if ((int)Intelligence < (int)c.minIntelligence || !Machine.OffCooldown(c.id, now) || !UsableNow(c.id, now)) continue;
            if (c.IsAttack && !TryReserveFor(c, CombatDirector.EnsureInstance())) continue;
            m = c;
            break;
        }
        if (m == null) return;
        if (k == EnemyDefenseKind.Slip)
        {
            // Yanal siyrilma: oyuncunun saldiri hattina dik, iki yandan biri (deterministik atis).
            Vector2 away = (Vector2)transform.position - o.origin;
            if (away.sqrMagnitude < 0.0001f) away = -Aim;
            away.Normalize();
            Vector2 side = new Vector2(-away.y, away.x) * (Roll01() < 0.5f ? 1f : -1f);
            reactiveLungeDir = (side * 0.85f + away * 0.35f).normalized;
            reactiveLungeActive = true;
        }
        if (!BeginMove(m, now))
        {
            reactiveLungeActive = false;
            return;
        }
        pressure.NoteDefended(now);
        ClearReady();
        NotifyDefensePose(k == EnemyDefenseKind.Slip ? EnemyDefensePose.Slip : EnemyDefensePose.Armored, 1f);
        if (k == EnemyDefenseKind.ArmoredCounter)
        {
            float shown = m.IsAttack ? FairWindupFor(m) : m.windup + m.active;
            EnemyStateFeedback.EnsureFor(gameObject)?.ShowState(EnemyStateFeedbackType.Armor, Mathf.Max(0.2f, shown));
            CombatCallout.Show(m.IsAttack ? CalloutCatalog.EnemyArmorCounter : CalloutCatalog.EnemyArmored, transform.position + Vector3.up * 1.7f);
        }
    }

    /// <summary>
    /// Oyuncu kilicinin bu dusmana temasi (PlayerCombat, hasardan ONCE): gorunur savunma durusu suruyorsa ve dusman serbest
    /// ise, on yaydan gelen saldiriyi baskinin o anki seviyesine gore bloklar / Parry'ler (okuma ya da yuk) / Perfect
    /// Parry'ler (yalniz okuma). Agir darbe, infaz ve ikincil hasar karsilanmaz (agir darbe gard kirmanin yoludur; yuke yine
    /// yazar). Bir saldiri bir kez karsilanir. Donus None ise normal hasar yolu.
    /// </summary>
    public EnemyDefenseKind ResolvePlayerStrike(PlayerStrikeInfo s)
    {
        lastStrikeRoot = s.rootId; // pasif gard: gardi kaldiran saldiri bu temasta gardlanmaz (PassiveGuardUp)
        if (!brainReady || IsDying || pressure == null) return EnemyDefenseKind.None;
        float now = Time.time;
        if (s.rootId != 0 && s.rootId == lastDefendedRoot) return EnemyDefenseKind.None;
        // V3 P6 acikca isaretli savunma durusu (basit/disiplinli blok, kalkan duvari, Parry durusu): durus etkin evresinde
        // on yaydan gelen hafif/normal vurus karsilanir. Durusun hazirligi gorunur uyaridir (otomatik Parry degil).
        EnemyDefenseKind stance = StanceDefenseFor(s, now);
        if (stance != EnemyDefenseKind.None)
        {
            lastDefendedRoot = s.rootId;
            pressure.NoteDefended(now);
            ClearReady();
            return stance;
        }
        EnemyDefenseRules r = CombatCore.Rules.enemy;
        // Durusu ilk gosteren saldiri karsilanmaz; durus suresi ve tepki payi (EnemyReadyStance).
        if (!ready.CanMeet(s.rootId, now, r.minReactionSeconds)) return EnemyDefenseKind.None;
        if (s.heavy || s.finisher || s.secondary || !CanActivelyDefend(now)) return EnemyDefenseKind.None;
        Vector2 fwd = GetDefenseForward();
        if (!EnemyDefenseChoice.FromFront(fwd.x, fwd.y, s.hitDirection.x, s.hitDirection.y, r.defenseArcHalfDegrees))
            return EnemyDefenseKind.None;
        EnemyDefenseKind k = EnemyDefenseChoice.Choose(DefenseProfile, pressure.Readability(now), pressure.Load(now), true,
            CanBlockNow, CanParryNow, false);
        // Plan karari 1: kullanilan savunma gosterilen durustan guclu olamaz (mor Parry durusu kirmizi Perfect'e donusmez).
        k = ready.Cap(k, now, r.minReactionSeconds);
        if (k == EnemyDefenseKind.None) return k;
        lastDefendedRoot = s.rootId;
        pressure.NoteDefended(now);
        ClearReady();
        return k;
    }

    /// <summary>Suren durus hamlesinin bu vurusa savunmasi (EnemyStanceRules; None = durus yok ya da karsilamaz).</summary>
    private EnemyDefenseKind StanceDefenseFor(PlayerStrikeInfo s, float now)
    {
        AttackDefinition m = Machine.Move;
        if (m == null || m.stanceDefense == 0 || ActiveDefenseLocked(now)) return EnemyDefenseKind.None;
        Vector2 fwd = GetDefenseForward();
        bool front = EnemyDefenseChoice.FromFront(fwd.x, fwd.y, s.hitDirection.x, s.hitDirection.y, CombatCore.Rules.enemy.defenseArcHalfDegrees);
        // Durus gorunmeden once (ya da tepki payi icinde) taahhut edilen, oyuncunun artik iptal edemedigi saldiri karsilanmaz.
        // V3 P10: durus acikca isaretli hamledir (yukten bagimsiz karsilar); Perfect'e yukselme yalniz OKUMAYLA.
        return EnemyStanceRules.Resolve(m, Machine.State, front, s.heavy, s.finisher, s.secondary, CanBlockNow, CanParryNow,
            pressure.Readability(now), DefenseProfile, Machine.MoveStart, s.committedAt, CombatCore.Rules.enemy.stanceTellLeadSeconds);
    }

    /// <summary>
    /// Savunmanin sonucu oyuncu tarafinda uygulandi (PlayerCombat): poz ve geri bildirim; Parry'den sonra gorunur kilitteki
    /// oyuncuya karsilik karari hemen verilir (hamle yine butce, adalet ve uyaridan gecer).
    /// </summary>
    public void NotifyStrikeDefended(EnemyDefenseKind k)
    {
        if (IsDying) return;
        switch (k)
        {
            case EnemyDefenseKind.Block:
                NotifyDefensePose(EnemyDefensePose.Blocked, 0.8f);
                break;
            case EnemyDefenseKind.Parry:
            case EnemyDefenseKind.PerfectParry:
            {
                bool perfect = k == EnemyDefenseKind.PerfectParry;
                NotifyDefensePose(perfect ? EnemyDefensePose.PerfectParriedPlayer : EnemyDefensePose.ParriedPlayer, perfect ? 1.2f : 0.9f);
                AudioManager.Play(perfect ? AudioEventId.EnemyPerfectParry : AudioEventId.EnemyParry, gameObject, transform.position);
                CombatCallout.Show(perfect ? CalloutCatalog.EnemyPerfectParry : CalloutCatalog.EnemyParry, transform.position + Vector3.up * 1.7f);
                // V3 P6 Parry durusu (Duelist elit Parry zinciri): Parry'den sonra durus biter, kisa toparlanmadan sonra
                // gorunur kilitteki oyuncuya karsilik ikilisi gelir (hamle yine butce, adalet ve uyaridan gecer).
                AttackDefinition cur = Machine.Move;
                if (cur != null && cur.stanceDefense != 0 && !cur.IsAttack) FinishActiveEarly();
                if (Machine.CanDecide) RequestImmediateDecision();
                break;
            }
        }
    }

    /// <summary>
    /// Oyuncunun Parry'sine hamleye ozgu tepki (tasarim 4.1; P2 ParryReactionContext). Normal Parry gard baskisi uygular ve
    /// akiskan/agir zincirde yalniz bu darbeyi engeller; zincir kesilirse hamleye ozgu toparlanma ve karar gecikmesi.
    /// Perfect hicbir zaman normalden zayif degildir. Gard ya da denge kirilirsa zincir her zaman kesilir.
    /// </summary>
    public void ApplyParryReaction(ParryReactionContext ctx)
    {
        if (IsDying) return;
        if (!brainReady || pressure == null)
        {
            if (!ctx.interruptOnly && ctx.duration > 0f) Stun(ctx.duration);
            return;
        }
        float now = Time.time;
        DefenseOutcomeClass outcome = ctx.outcome;
        if (outcome != DefenseOutcomeClass.Normal && outcome != DefenseOutcomeClass.Perfect)
            outcome = ctx.isPerfect ? DefenseOutcomeClass.Perfect : DefenseOutcomeClass.Normal; // eski baglam
        bool perfect = outcome == DefenseOutcomeClass.Perfect;
        AttackDefinition move = ParriedMove(ctx.threatId);
        EnemyDefenseProfile prof = DefenseProfile;
        float baseStun = CombatRules.ParriedStun(this);
        EnemyParryReactionPlan plan = EnemyParryReactionRules.Plan(move, outcome, CombatCore.Actions.Rules, baseStun, prof);
        ModifyParryReaction(ref plan, ctx, move);
        // V3 P9: oyuncu tarafinin gard baskisi (P05 Celigin Sesi) hamle planinin gard hasarini buyutur.
        plan.guardDamage *= ctx.GuardPressureMultiplier;

        bool guardBroke = false, balanceBroke = false;
        EnemyDefenseController def = Defense;
        if (def != null && plan.guardDamage > 0f)
            guardBroke = def.ApplyParryPressure(plan.guardDamage, CombatCore.Rules.enemy.parryGuardlessBalanceFactor, out balanceBroke);
        if (!guardBroke && ctx.breakGuard && def != null)
            guardBroke = def.ForceGuardBreak(true);
        if (guardBroke || balanceBroke)
            plan = EnemyParryReactionRules.OnBreak(plan, baseStun, prof.parryDecisionDelay);

        if (plan.interrupt)
        {
            chainDamageScale = 1f;
            // V3 P10 inceleme (#5): yalniz gercek sendeleme (gard/denge kirildi ya da Perfect kesmesi) yuku 0'a indirir;
            // normal Parry geri tepmesinde yuk olgu yoluyla yariya iner (oyuncunun basarili savunmasi). Durus her durumda duser.
            if (EnemyParryReactionRules.ClearsLoad(plan, perfect, guardBroke || balanceBroke)) NotePressureOpened();
            else ClearReady();
            // V3 P8 tekrar kontrol siniri (boss): ard arda kontrol kisalir; kirilma/hasar degismez.
            if (plan.stunSeconds > 0f) plan.stunSeconds = Mathf.Max(0.05f, ScaleControlSeconds(plan.stunSeconds));
            if (plan.stunSeconds > 0f && !ctx.interruptOnly) Stun(plan.stunSeconds);
            else if (ctx.interruptOnly) InterruptMove(0.05f);
            float held = (Machine.State == EnemyBrainState.Staggered || Machine.State == EnemyBrainState.Broken)
                ? Mathf.Max(0f, Machine.StateEnd - now) : plan.stunSeconds;
            DelayNextDecision(held + plan.decisionDelay);
            if (prof.parryRetreatSeconds > 0f) parryRetreatUntil = now + held + prof.parryRetreatSeconds;
            NotifyDefensePose(EnemyDefensePose.ParryStagger, perfect ? 1.2f : 0.9f);
        }
        else
        {
            if (plan.weakenChain) chainDamageScale = Mathf.Min(chainDamageScale, Mathf.Clamp01(CombatCore.Rules.enemy.weakenedChainDamage));
            NotifyDefensePose(EnemyDefensePose.ParryRecoil, perfect ? 1f : 0.7f);
            CombatCallout.Show(CalloutCatalog.EnemyChain, transform.position + Vector3.up * 1.5f);
        }
        if (brainLog) Debug.Log($"[Brain] {name} parry tepkisi {outcome} kes={plan.interrupt} sure={plan.stunSeconds:0.00} gard={plan.guardDamage:0}", this);
        OnParryReactionResolved(perfect, plan, guardBroke || balanceBroke);
    }

    /// <summary>Arketip kimligi (Warden durus kaybi, hucum sersemlemesi vb.). Varsayilan: veri plani aynen.</summary>
    protected virtual void ModifyParryReaction(ref EnemyParryReactionPlan plan, ParryReactionContext ctx, AttackDefinition move) { }

    /// <summary>
    /// V3 P6: Parry tepkisi uygulandi (Assassin gizliligi bozulur, Berserker ofkesi zincir surdukce birikir / Perfect ve
    /// kirilmada soner). plan.interrupt false ise zincir surdu.
    /// </summary>
    protected virtual void OnParryReactionResolved(bool perfect, EnemyParryReactionPlan plan, bool broke) { }

    /// <summary>V3 P6: ezici Clash zaferiyle hamle/zincir fiziksel olarak kesildi (Assassin ifsa, Berserker ofke soner).</summary>
    protected virtual void OnClashChainCut() { }

    /// <summary>Parry'lenen hamle: tehdidin hamle anahtari (yoksa suren hamle).</summary>
    private AttackDefinition ParriedMove(int threatId)
    {
        AttackDefinition cur = Machine.Move;
        ThreatRecord rec = threatId != 0 ? CombatCore.Threats.Get(threatId) : null;
        string key = rec != null ? rec.info.attackKey : null;
        if (cur != null && (string.IsNullOrEmpty(key) || key == cur.id)) return cur;
        AttackDefinition byKey = FindMove(key);
        return byKey ?? cur;
    }

    /// <summary>
    /// Vurusla kesilme hamle ve evreye bagli (EnemyFlinchRules): taahhutten sonra hafif vurus irkiltmez, hafif irkilme
    /// sonrasi kisa bagisiklik (surekli sersemletme yok), zirhli hazirlik kisa sendelemeye dayanir.
    /// </summary>
    public bool AllowsHitFlinch(bool heavyHit)
    {
        if (!brainReady || IsDying) return true;
        float now = Time.time;
        AttackDefinition m = Machine.Move;
        return EnemyFlinchRules.Allows(Machine.State, Machine.IsCommitted(now), (m != null && m.superArmor) || PoiseSuperArmor,
            m != null && m.armorDuringWindup, heavyHit, now, lastFlinchAt, CombatCore.Rules.enemy.flinchImmunitySeconds);
    }

    /// <summary>Silahin isabet sendelemesi (PlayerCombat): kesilme kuraliyla; kabul edildiyse bagisiklik baslar.</summary>
    public bool AcceptHitStagger(bool heavyHit)
    {
        if (!AllowsHitFlinch(heavyHit)) return false;
        lastFlinchAt = Time.time;
        return true;
    }

    protected override void ApplyResolvedDamage(EnemyDamageResult result, bool applyDefaultHitStun)
    {
        bool flinch = applyDefaultHitStun && !result.ignored && result.shouldInterrupt && !result.didBreak && result.interruptDuration > 0f;
        if (flinch)
        {
            bool heavy = result.payload.isCritical || result.payload.isFinisher || result.payload.isParryCounter;
            if (AllowsHitFlinch(heavy)) lastFlinchAt = Time.time;
            else applyDefaultHitStun = false;
        }
        base.ApplyResolvedDamage(result, applyDefaultHitStun);
    }

    /// <summary>Zirhli karsilik hazirliginda gelen darbe zirhla karsilanir (can hasari azalir, denge korunur).</summary>
    protected override void ShapeIncomingDamage(ref EnemyDamagePayload payload)
    {
        // V3 P8 cifte kirilma acikligi: ozel bitiris potansiyeli (yalniz birincil vurus; bagisiklik degil, ek firsat).
        if (!payload.isSecondary && InDoubleBreakOpening)
        {
            DoubleBreakTuning t = CombatCore.Rules.enemy.doubleBreak;
            if (t != null) payload.healthDamage *= Mathf.Max(1f, t.openingDamageTakenMultiplier);
        }
        AttackDefinition m = Machine.Move;
        if (payload.isSecondary || m == null || !m.armorDuringWindup) return;
        if (Machine.State != EnemyBrainState.Prepare && Machine.State != EnemyBrainState.Commit) return;
        EnemyDefenseRules r = CombatCore.Rules.enemy;
        float st = payload.hasExplicitStabilityDamage ? payload.stabilityDamage : payload.healthDamage * 0.65f;
        payload.healthDamage *= 1f - Mathf.Clamp01(r.armoredDamageReduction);
        payload.stabilityDamage = st * Mathf.Max(0f, r.armoredStabilityMultiplier);
        payload.hasExplicitStabilityDamage = true;
    }

    // ───────────────────────── kesinti ─────────────────────────

    protected override bool AcceptStun(float duration)
    {
        if (pendingBrokenStun || parryReactionDepth > 0) return true;
        AttackDefinition m = Machine.Move;
        bool armored = (m != null && m.superArmor) || PoiseSuperArmor;
        // V3 P4 zirhli karsilik: hazirlik boyunca da kisa sendelemeye dayanir (darbeyi zirhla alip karsi vurur).
        bool armoredWindup = m != null && m.armorDuringWindup && Machine.State == EnemyBrainState.Prepare;
        if ((armored && Machine.IsActing && Machine.IsCommitted(Time.time) || armoredWindup) && duration < 0.9f)
        {
            if (Time.time - lastArmorPopup > 0.4f)
            {
                lastArmorPopup = Time.time;
                CombatCallout.Show(CalloutCatalog.EnemyUnshakable, transform.position + Vector3.up * 1.4f);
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
    /// (Machine.Interrupt -> CleanupMove: uyari, tehdit, kira). Zirh bu sersemlemeyi reddedemez; V3 P4'te zincirin normal
    /// Parry'ye dayanip dayanmadigi hamle verisidir (ApplyParryReaction), zirh degil.
    /// </summary>
    /// <summary>
    /// V3 P5 ezici Clash zaferi (tasarim 4.3 "rakibin uygun saldirisi/zinciri fiziksel olarak kesilir"): sersemleme zirhla
    /// reddedilemez (Parry tepkisiyle ayni yol), suren hamle ve zincirin kalan adimlari kesilir, karar sersemleme + kisa
    /// gecikme kadar bekler. Yalniz carpisilabilir (Clash'e giren) saldiri buraya gelir.
    /// </summary>
    public void ApplyClashChainCut(float stunSeconds, float decisionDelay)
    {
        if (IsDying) return;
        float now = Time.time;
        stunSeconds = Mathf.Max(0.05f, ScaleControlSeconds(Mathf.Max(0.05f, stunSeconds)));
        RunParryReaction(() => Stun(stunSeconds));
        chainDamageScale = 1f;
        NotePressureOpened(); // V3 P10: Clash kesmesi gercek sendeleme: yuk 0
        float held = (Machine.State == EnemyBrainState.Staggered || Machine.State == EnemyBrainState.Broken)
            ? Mathf.Max(0f, Machine.StateEnd - now) : stunSeconds;
        DelayNextDecision(held + Mathf.Max(0f, decisionDelay));
        CombatDirector.CancelStrikesFor(this);
        OnClashChainCut();
    }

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
        NotePressureOpened(); // V3 P10: denge kirildi, aciklik gercek: yuk 0
        try { base.HandleDefenseBrokenStarted(result); }
        finally { pendingBrokenStun = false; }
    }

    /// <summary>Gard kirildi: gard durusu ya da gardli hazirlik acilir (kisa sarsinti); taahhutlu saldiri surer.</summary>
    public override void HandleGuardBroken(EnemyDamageResult result)
    {
        AttackDefinition m = Machine.Move;
        LowerMoveGuard();
        NotePressureOpened(); // V3 P10: gard kirildi: yuk 0 (agir darbe / Vurgu ile gardi kirmak savunmayi acar)
        if (m != null && (!m.IsAttack || (m.guardDuringWindup && !Machine.IsCommitted(Time.time))))
        {
            BrainTransition tr;
            if (Machine.Interrupt(false, CombatClass == EnemyCombatClass.Boss ? 0.2f : 0.45f, Time.time, false, out tr) && tr.interrupted)
                CleanupMove(tr.move, false);
        }
        OnGuardBrokenReaction(result);
    }

    protected virtual void OnGuardBrokenReaction(EnemyDamageResult result) { }

    /// <summary>
    /// V3 P8 cifte kirilma: buyuk aciklik. Kirik durum aciklik suresine uzar (kisaltilamaz), suren hamle ve zincirin kalan
    /// adimlari duser; aciklik boyunca alinan can hasari artar (DoubleBreakTuning). Tekrar siniri savunma denetcisinde.
    /// </summary>
    public override void HandleDoubleBreak(float openingSeconds)
    {
        if (IsDying || openingSeconds <= 0f) return;
        doubleOpenUntil = Time.time + openingSeconds;
        NotePressureOpened();
        InterruptMove(openingSeconds, true);
        CombatDirector.CancelStrikesFor(this);
        DelayNextDecision(openingSeconds);
        NotifyDefensePose(EnemyDefensePose.ParryStagger, 1.4f);
        OnDoubleBreak(openingSeconds);
    }

    /// <summary>Alt sinif kancasi (boss faz tetigi, replik).</summary>
    protected virtual void OnDoubleBreak(float openingSeconds) { }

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
        reactiveLungeActive = false;
        leadStrikeMove = null; // kesilen atilmanin bicagi savrulmaz
        if (!feint) chainDamageScale = 1f; // kesilen zincir biter (sahte hamlenin devami planda kalir)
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
        pressure?.Reset(); // V3 P10: olumde okuma ve yuk sifirlanir
        ClearReady();
        brainReady = false;
    }

    protected override void OnDisable()
    {
        ReleaseLease();
        CombatDirector.CancelStrikesFor(this);
        base.OnDisable();
    }
}

/// <summary>V3 P4: oyuncunun taahhut ettigi saldiri (gozlenebilir veri; PlayerCombat.CommitAttack yayar).</summary>
public struct PlayerAttackObservation
{
    public long rootId;
    public Vector2 origin;
    /// <summary>Kilitlenmis saldiri yonu (birim).</summary>
    public Vector2 aim;
    public float reach;
    public float arcDegrees;
    /// <summary>Hareket sekli anahtari (AttackMotion + adim turu).</summary>
    public int moveKey;
    public bool heavy;
    public bool accent;
    public bool dashAttack;
}

/// <summary>V3 P4: oyuncu kilicinin bir dusmana temasi (hasardan once savunma karari icin).</summary>
public struct PlayerStrikeInfo
{
    public long rootId;
    /// <summary>Oyuncu saldirisinin taahhut ani (Time.time): durus savunmasi yalniz durus bundan once gorunduyse.</summary>
    public float committedAt;
    /// <summary>Oyuncudan dusmana vurus yonu (birim).</summary>
    public Vector2 hitDirection;
    public bool heavy;
    public bool finisher;
    public bool secondary;
}
