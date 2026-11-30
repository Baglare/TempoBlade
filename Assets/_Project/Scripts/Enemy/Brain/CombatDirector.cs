using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Savas Direktoru (belge 10.3; V3 P7 tasarim 6.2). Sahne basina tek kopya, ilk kullanimda kendiliginden kurulur (Gameplay
/// her oda icin yeniden yuklendiginden karsilasma durumu sahneyle birlikte sifirlanir; RoomManager oda basinda
/// ResetEncounter da cagirir).
///  - ThreatBudget: ayni anda hazirlanan/etkin saldirilarin toplam KARMASIKLIGI (ThreatComplexity: basit, zincir, agir,
///    alan, ozel; farkli yonden agir ve ozel ortusme pahali) karsilasma ve yogunluk turune gore. Saldirgan sayisi yalniz
///    yumusak tavandir. Boss ve menzilliler butce icindedir (oncelikli kira; kapasiteye sigmali).
///  - StrikeSchedule: V3 savunma modeliyle (yonlu Parry, Gard, hareketli Parry, Dash 0.02 + 0.16, mermiler, oyuncunun
///    gorunur zorunlu kilidi) savunulabilirlik.
///  - Roller (RoleAssigner): baskici, kusatici, cezalandirici, alan, destekci; gozlem araliginda yeniden dagitilir.
///  - EncounterObserver: oyuncunun GOZLENEBILIR davranisi olgu yolundan beslenir (savunma olgulari, saldiri baslangici,
///    belirli araliklarla mesafe ornegi). Girdi okumaz.
///  - Kacis yollari: bekleyen dusmanlarin oyuncu cevresindeki acilari.
/// Kalici hicbir sey tutmaz.
/// </summary>
public class CombatDirector : MonoBehaviour
{
    public static CombatDirector Instance { get; private set; }

    public readonly ThreatBudget Budget = new ThreatBudget();
    /// <summary>Dusman darbelerinin savunulabilirlik cizelgesi (StrikeFairness.cs).</summary>
    public readonly StrikeSchedule Strikes = new StrikeSchedule();
    public readonly EncounterObserver Observer = new EncounterObserver();

    public DensityEncounter Encounter { get; private set; } = DensityEncounter.Normal;
    public int Difficulty { get; private set; } = 1;
    /// <summary>V3 P7: dalganin yogunluk turu (RoomManager yogunluk katmani bildirir).</summary>
    public DensityKind Density { get; private set; } = DensityKind.Mixed;
    public bool CrowdWave => Density == DensityKind.Crowd;

    private DefenseProfile defense = DefenseProfile.Parry(null, 0.22f, 0.65f, 0.18f, 0.05f, 0.5f);
    private Transform player;
    private PlayerCombat playerCombat;
    private PlayerController playerController;
    private ParrySystem playerParry;
    private float nextSpacingSample;
    private float lastSpacing = -1f;
    private RoomSO configuredRoom;
    private int configuredFrame = -1;
    // Savunma modelinin kuruldugu kahraman formu (-1 = henuz yok): form degisince profil hemen yenilenir.
    private int profiledForm = -1;
    private readonly List<float> angleScratch = new List<float>();
    private readonly List<ThreatLeaseView> leaseScratch = new List<ThreatLeaseView>(8);

    // V3 P7 roller
    private readonly Dictionary<int, EncounterRole> roles = new Dictionary<int, EncounterRole>();
    private readonly Dictionary<int, EncounterRole> roleScratch = new Dictionary<int, EncounterRole>();
    private readonly List<RoleCandidate> roleCandidates = new List<RoleCandidate>(16);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    public static CombatDirector EnsureInstance()
    {
        if (Instance != null) return Instance;
        if (!Application.isPlaying) return null;
        Instance = FindAnyObjectByType<CombatDirector>();
        if (Instance == null)
        {
            GameObject go = new GameObject("CombatDirector");
            Instance = go.AddComponent<CombatDirector>();
        }
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
    }

    private void OnEnable()
    {
        CombatCore.AddFactListener(HandleFact);
    }

    private void OnDisable()
    {
        CombatCore.RemoveFactListener(HandleFact);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Yeni oda: butce, bekleme sirasi, roller ve gozlem sifirlanir.</summary>
    public void ResetEncounter()
    {
        Budget.Clear();
        Strikes.Clear();
        Observer.Reset();
        EnemyBrain.ResetAllPressure(); // V3 P10: okuma ve yuk karsilasmayla sifirlanir
        roles.Clear();
        lastSpacing = -1f;
        configuredRoom = null;
        Density = DensityKind.Mixed;
        Configure();
    }

    /// <summary>Eski giris: kalabalik dalga mi (V3: SetDensity).</summary>
    public void SetCrowdWave(bool crowd)
    {
        SetDensity(crowd ? DensityKind.Crowd : DensityKind.Mixed);
    }

    /// <summary>V3 P7: dalganin yogunluk turu (Kalabalik kendi kapasitesini ve iki baskiciyi alir).</summary>
    public void SetDensity(DensityKind kind)
    {
        Density = kind;
        Configure();
    }

    private DirectorBudgetRules Rules => CombatRules.Asset.director ?? new DirectorBudgetRules();

    private void Configure()
    {
        RoomSO room = RoomManager.Instance != null ? RoomManager.Instance.currentRoomData : null;
        configuredRoom = room;
        Encounter = room != null ? (DensityEncounter)(int)room.encounterType : DensityEncounter.Normal;
        Difficulty = room != null ? (int)room.difficulty : 1;
        DirectorBudgetRules rules = Rules;
        int extra = CombatRules.ExtraMeleeSlots; // yuksek baskida +1 (uyari surelerine dokunmaz)
        Budget.Capacity = rules.Capacity(Encounter, Difficulty, Density) + extra;
        // Perk kancasi (O26 Hukumranlik): ayni anda saldiran sayisi en cok bir azalir, en az 1 kalir. Oncelikli (boss,
        // menzilli) kiralar saldirgan yerine tabi degildir; suren kiralar ve taahhut edilmis saldirilar etkilenmez.
        int maxAttackers = rules.MaxAttackers(Encounter, Density) + extra;
        int perkCut = PerkHooks.DirectorAttackerReduction();
        Budget.BaseMaxAttackers = maxAttackers;
        Budget.MaxAttackers = SovereignRamp.ApplyReduction(maxAttackers, perkCut);
        Budget.HeavyGapSeconds = Mathf.Max(0f, rules.heavyGapSeconds);
        RefreshDefenseProfile();
    }

    /// <summary>
    /// V3 savunma modeli (StrikeFairness): oyuncunun perk'siz V3 taban sureleri (ActionRules: Parry 0.03 / 0.18, normal
    /// basari beklemesi 0.18, hareketli x0.85 / x1.5, Dash 0.02 + 0.16, Gard kapasitesi) + formun V3 pencere carpani. V3 P9:
    /// pencere Tempo hiziyla daralmaz (ParrySystem ile ayni). Perk indirimleri ve kademeyle kisalan Dash beklemesi bilerek yok:
    /// guclenmek dusmani hizlandirmaz.
    /// </summary>
    private void RefreshDefenseProfile()
    {
        profiledForm = (int)HeroFormState.Current;
        ResolvePlayer();
        if (playerController == null || playerParry == null) return;
        ActionRules rules = CombatCore.Rules.action;
        StrikeFairnessRules fairness = CombatCore.Rules.fairness;
        HeroFormProfile form = HeroFormTuning.Active;
        float dash = playerController.dodgeDuration * Mathf.Max(0.05f, form.dodgeDurationMultiplier);
        float dashCooldown = playerController.BaseDodgeCooldown;
        if (form.parryReplacedByBloodAccept)
        {
            defense = DefenseProfile.BloodAccept(rules, dash, dashCooldown, DefenseOutcomeRules.WindowSeconds(rules, true, false),
                Mathf.Max(0.05f, form.bloodAcceptCooldown / 0.55f), fairness);
            return;
        }
        float window = Mathf.Max(0.05f, form.parryWindowMultiplierV3);
        defense = DefenseProfile.Parry(rules, dash, dashCooldown, DefenseOutcomeRules.WindowSeconds(rules, false, false) * window,
            playerParry.windowExtensionPerBlock, playerParry.maxParryWindow * window, fairness);
    }

    /// <summary>Simdiki savunma modeli (salt okunur; deneme ve gorsellestirme icin).</summary>
    public DefenseProfile Defense => defense;

    private void EnsureConfigured()
    {
        if (configuredFrame == Time.frameCount) return;
        configuredFrame = Time.frameCount;
        RoomSO room = RoomManager.Instance != null ? RoomManager.Instance.currentRoomData : null;
        // Baski her kare degisebilir (tempo kademesi); kapasite karede bir guncellenir.
        if (room != configuredRoom || Time.frameCount % 30 == 0) Configure();
        // V3 inceleme (P7-9 #4): form degisimi (Catlak Ayna, kayit yukleme) Parry / Kanli Kabul modelini ayni karede degistirir;
        // 30 karelik yenileme beklenmez.
        else if ((int)HeroFormState.Current != profiledForm) RefreshDefenseProfile();
    }

    // ───────────────────────── oyuncuya gore yon ─────────────────────────

    /// <summary>Saldiranin oyuncuya gore yonu (derece, oyuncudan dusmana); oyuncu yoksa NaN.</summary>
    public float AngleOf(EnemyBase e)
    {
        ResolvePlayer();
        if (e == null || player == null) return float.NaN;
        Vector2 d = (Vector2)e.transform.position - (Vector2)player.position;
        if (d.sqrMagnitude < 0.0001f) return float.NaN;
        return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
    }

    // ───────────────────────── butce ─────────────────────────

    public static bool IsExempt(EnemyBase e) => e != null && (e.CombatClass == EnemyCombatClass.Boss || e is EnemyBoss);

    /// <summary>
    /// V3 P7 kira istegi: maliyet karmasikliktan (sinif + farkli yonden agir ortusme + ozel ortusme; suren kiralarla). mode:
    /// Queued normal, Priority boss / menzilli (butce icinde, sira beklemez), Mandatory baslamis durdurulamaz olay.
    /// </summary>
    public ThreatRequest RequestFor(EnemyBase e, AttackDefinition lead, int strikeCount, float duration, ThreatLeaseMode mode)
    {
        ThreatRequest q = new ThreatRequest { duration = duration, mode = mode };
        if (lead == null || !lead.IsAttack) return q;
        bool ranged = EnemyMoveLibrary.IsRangedMotion(lead.motionIndex);
        q.shape = ThreatComplexity.Classify(lead, strikeCount, ranged);
        q.heavy = ThreatComplexity.IsHeavyClass(q.shape);
        float angle = AngleOf(e);
        q.hasAngle = !float.IsNaN(angle);
        q.angle = q.hasAngle ? angle : 0f;
        Budget.ActiveLeases(CombatCore.Now, leaseScratch);
        q.cost = ThreatComplexity.Cost(Rules.complexity, q.shape, q.hasAngle, q.angle, e != null ? ThreatBridge.EntityId(e) : 0, leaseScratch);
        return q;
    }

    /// <summary>Hamlenin kira modu: zorunlu (fitil), boss ve menzilli oncelikli, gerisi sira.</summary>
    public static ThreatLeaseMode ModeFor(EnemyBase e, bool mandatory, bool priority)
    {
        if (mandatory) return ThreatLeaseMode.Mandatory;
        return priority || IsExempt(e) ? ThreatLeaseMode.Priority : ThreatLeaseMode.Queued;
    }

    public bool Reserve(EnemyBase e, ThreatRequest q)
    {
        if (e == null) return false;
        EnsureConfigured();
        return Budget.TryReserve(ThreatBridge.EntityId(e), q, CombatCore.Now);
    }

    /// <summary>Zincir devami: kira suruyorsa sira beklemeden gunceller, yoksa normal rezervasyon.</summary>
    public bool ReserveContinuation(EnemyBase e, ThreatRequest q)
    {
        if (e == null) return false;
        EnsureConfigured();
        int id = ThreatBridge.EntityId(e);
        float now = CombatCore.Now;
        if (Budget.TryExtend(id, q, now)) return true;
        return Budget.TryReserve(id, q, now);
    }

    /// <summary>Eski giris (V2 maliyeti): exempt boss ve menzilli oncelikli kiradir (V3: butce icinde).</summary>
    public bool Reserve(EnemyBase e, int cost, float duration, bool exempt = false)
    {
        if (e == null) return false;
        EnsureConfigured();
        ThreatRequest q = ThreatRequest.Legacy(cost, duration, false);
        q.mode = ModeFor(e, false, exempt);
        return Budget.TryReserve(ThreatBridge.EntityId(e), q, CombatCore.Now);
    }

    public bool CanReserve(EnemyBase e, int cost, bool exempt = false)
    {
        if (e == null) return false;
        EnsureConfigured();
        ThreatRequest q = ThreatRequest.Legacy(cost, 1f, false);
        q.mode = ModeFor(e, false, exempt);
        return Budget.CanReserve(ThreatBridge.EntityId(e), q, CombatCore.Now);
    }

    /// <summary>V3 yan etkisiz soru: bu kira istegi simdi verilir mi (sira yazmaz; TryReserve ile ayni kural).</summary>
    public bool CanReserve(EnemyBase e, ThreatRequest q)
    {
        if (e == null) return false;
        EnsureConfigured();
        return Budget.CanReserve(ThreatBridge.EntityId(e), q, CombatCore.Now);
    }

    public bool ReserveContinuation(EnemyBase e, int cost, float duration, bool exempt = false)
    {
        ThreatRequest q = ThreatRequest.Legacy(cost, duration, false);
        q.mode = ModeFor(e, false, exempt);
        return ReserveContinuation(e, q);
    }

    // ───────────────────────── savunulabilirlik ─────────────────────────

    /// <summary>
    /// Oyuncunun GORUNUR zorunlu kilitleri (dusman blogu/Parry'si, Clash yenilgisi, kirilan gard: geri tepme/sarsilma pozu).
    /// Oyuncunun kendi bosa savunmasinin kilidi ve normal bekleme okunmaz (bosa Parry dusmani bekletmez).
    /// </summary>
    public static DefenseStart VisibleLocks(float now)
    {
        DefenseStart s = DefenseStart.None;
        ActionResolver a = CombatCore.Actions;
        if (a == null) return s;
        s.handLockedUntil = Mathf.Max(VisibleUntil(a, ActionKind.Parry, now), VisibleUntil(a, ActionKind.BloodAccept, now));
        s.dashLockedUntil = VisibleUntil(a, ActionKind.Dash, now);
        s.guardLockedUntil = VisibleUntil(a, ActionKind.Guard, now);
        float move = a.MoveLockedUntil(now);
        s.moveLockedUntil = move > now ? move : float.NegativeInfinity;
        return s;
    }

    private static float VisibleUntil(ActionResolver a, ActionKind kind, float now)
    {
        ForcedLock l = a.LockOf(kind, now);
        bool visible = l.lockClass == ActionLockClass.Punish || l.lockClass == ActionLockClass.GuardBreak || l.lockClass == ActionLockClass.Scripted;
        return visible && l.IsActive(now) ? l.until : float.NegativeInfinity;
    }

    /// <summary>Bu dizi simdi baslarsa butun darbelere yasal bir savunma kaliyor mu?</summary>
    public bool StrikesAllow(EnemyBase e, IList<StrikeStep> steps, bool midChain)
    {
        EnsureConfigured();
        if (e == null) return true;
        Strikes.PlayerLocks = VisibleLocks(CombatCore.Now);
        return Strikes.CanAdmit(ThreatBridge.EntityId(e), steps, CombatCore.Now, defense, midChain, AngleOf(e));
    }

    public void RegisterStrikes(EnemyBase e, IList<StrikeStep> steps)
    {
        if (e == null) return;
        Strikes.PlayerLocks = VisibleLocks(CombatCore.Now);
        Strikes.Admit(ThreatBridge.EntityId(e), steps, CombatCore.Now, defense, AngleOf(e));
    }

    public bool StrikeProjected(EnemyBase e) => e != null && Strikes.HasProjection(ThreatBridge.EntityId(e), CombatCore.Now);

    /// <summary>Suren zincirin inmemis planli darbe sayisi (devam adiminin karmasikligi; ThreatComplexity).</summary>
    public int ProjectedStrikeCount(EnemyBase e) => e != null ? Strikes.ProjectedCount(ThreatBridge.EntityId(e), CombatCore.Now) : 0;

    /// <summary>
    /// Planli zincir adimi simdi (darbesi windup sonra) baslarsa kaymis plan savunulabilir mi. Degilse kaymis plan duser
    /// (cutByDefense false) ve false doner: adim kalan dizisiyle yeniden sorulur (StrikesAllow).
    /// </summary>
    public bool ConfirmStillFair(EnemyBase e, float windup)
    {
        if (e == null) return true;
        EnsureConfigured();
        int id = ThreatBridge.EntityId(e);
        float now = CombatCore.Now;
        Strikes.PlayerLocks = VisibleLocks(now);
        if (Strikes.CanConfirm(id, now + windup, now, defense)) return true;
        Strikes.Cancel(id, now, false);
        return false;
    }

    public void ConfirmStrike(EnemyBase e, float windup)
    {
        if (e != null) Strikes.Confirm(ThreatBridge.EntityId(e), CombatCore.Now + windup, CombatCore.Now);
    }

    /// <summary>Hamle kesildi / dusman kapandi: inmemis darbeler cizelgeden duser (ateslenmis mermi kalir).</summary>
    /// <param name="cutByDefense">false: zinciri oyuncunun savunmasi kesmedi (boss dali bitti / yeniden soruluyor); inmis
    /// son darbe Parry'lenmis sayilmaz.</param>
    public static void CancelStrikesFor(EnemyBase e, bool cutByDefense = true)
    {
        if (Instance != null && e != null) Instance.Strikes.Cancel(ThreatBridge.EntityId(e), CombatCore.Now, cutByDefense);
    }

    public void Release(EnemyBase e)
    {
        if (e != null) Budget.Release(ThreatBridge.EntityId(e));
    }

    public bool Holds(EnemyBase e) => e != null && Budget.Holds(ThreatBridge.EntityId(e));

    /// <summary>Olum/kapanis: direktor yoksa sessizce gecer.</summary>
    public static void ReleaseFor(EnemyBase e)
    {
        if (Instance != null) Instance.Release(e);
    }

    /// <summary>Bu dusman disinda su an saldiran (kira tutan) sayisi.</summary>
    public int AlliesAttacking(EnemyBase self)
    {
        float now = CombatCore.Now;
        int n = Budget.Attackers(now);
        if (self != null && Budget.Holds(ThreatBridge.EntityId(self))) n--;
        return Mathf.Max(0, n);
    }

    public int Available => Budget.Available(CombatCore.Now);

    // ───────────────────────── roller ─────────────────────────

    public EncounterRoleRules RoleRules => Rules.roles ?? RoleAssigner.Defaults;

    /// <summary>Bu dusmanin simdiki kalabalik rolu (dagitilmadiysa None).</summary>
    public EncounterRole RoleOf(EnemyBase e)
    {
        EncounterRole r;
        return e != null && roles.TryGetValue(ThreatBridge.EntityId(e), out r) ? r : EncounterRole.None;
    }

    /// <summary>Kusaticinin capasi: kendisi disindaki en yakin baskicinin oyuncuya gore yonu.</summary>
    public bool TryPressureAnchor(EnemyBase self, out float angle)
    {
        angle = 0f;
        ResolvePlayer();
        if (player == null) return false;
        float best = float.MaxValue;
        bool found = false;
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (e == null || e == self || e.IsDying || RoleOf(e) != EncounterRole.Pressure) continue;
            Vector2 d = (Vector2)e.transform.position - (Vector2)player.position;
            if (d.sqrMagnitude >= best || d.sqrMagnitude < 0.0001f) continue;
            best = d.sqrMagnitude;
            angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            found = true;
        }
        return found;
    }

    /// <summary>Muhafizin korudugu yoldas: en yakin Alan / Destekci rolundeki dusmanin konumu.</summary>
    public bool TryProtectAnchor(EnemyBase self, out Vector2 allyPosition)
    {
        allyPosition = Vector2.zero;
        if (self == null) return false;
        float best = float.MaxValue;
        bool found = false;
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (e == null || e == self || e.IsDying) continue;
            EncounterRole r = RoleOf(e);
            if (r != EncounterRole.Zone && !(r == EncounterRole.Support && !(e is EnemyWarden))) continue;
            float d = ((Vector2)e.transform.position - (Vector2)self.transform.position).sqrMagnitude;
            if (d >= best) continue;
            best = d;
            allyPosition = e.transform.position;
            found = true;
        }
        return found;
    }

    private void RefreshRoles()
    {
        roleCandidates.Clear();
        if (player == null) { roles.Clear(); return; }
        Vector2 pp = player.position;
        float now = CombatCore.Now;
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyBrain b = all[i] as EnemyBrain;
            if (b == null || b.IsDying) continue;
            Vector2 d = (Vector2)b.transform.position - pp;
            int id = ThreatBridge.EntityId(b);
            EncounterRole prev;
            roles.TryGetValue(id, out prev);
            roleCandidates.Add(new RoleCandidate
            {
                id = id, affinity = RoleAssigner.AffinityOf(b.ArchetypeId), distance = d.magnitude,
                angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, attacking = Budget.Holds(id), previous = prev
            });
        }
        Budget.Attackers(now); // eski kiralar dussun
        RoleAssigner.Assign(roleCandidates, RoleRules, CrowdWave, roleScratch);
        roles.Clear();
        foreach (var kv in roleScratch) roles[kv.Key] = kv.Value;
    }

    // ───────────────────────── oyuncu durumu (gozlenebilir) ─────────────────────────

    private void ResolvePlayer()
    {
        if (player != null) return;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) return;
        player = p.transform;
        playerCombat = p.GetComponent<PlayerCombat>();
        playerController = p.GetComponent<PlayerController>();
        playerParry = p.GetComponent<ParrySystem>();
    }

    /// <summary>Oyuncu gorunur bicimde saldiriyor mu (hazirlik ya da etkin evre).</summary>
    public bool PlayerAttacking
    {
        get
        {
            ActionPhase ph = CombatCore.Actions != null ? CombatCore.Actions.PhaseOf(ActionKind.Attack, CombatCore.Now) : ActionPhase.None;
            if (ph == ActionPhase.Windup || ph == ActionPhase.Active) return true;
            ResolvePlayer();
            return playerCombat != null && playerCombat.IsSwinging;
        }
    }

    /// <summary>Oyuncu bir saldirinin toparlanmasinda mi (gozle gorulur aciklik).</summary>
    public bool PlayerRecovering
    {
        get
        {
            return CombatCore.Actions != null && CombatCore.Actions.PhaseOf(ActionKind.Attack, CombatCore.Now) == ActionPhase.Recovery;
        }
    }

    // ───────────────────────── kacis yollari ─────────────────────────

    /// <summary>Oyuncunun cevresindeki (yaricap icindeki) diger canli dusmanlarin acilari (derece).</summary>
    public List<float> AnglesAroundPlayer(EnemyBase except, Vector2 playerPos)
    {
        angleScratch.Clear();
        float radius = CombatRules.Asset.director != null ? CombatRules.Asset.director.escapeRadius : 4.5f;
        float r2 = radius * radius;
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (e == null || e == except || e.IsDying) continue;
            Vector2 d = (Vector2)e.transform.position - playerPos;
            if (d.sqrMagnitude > r2 || d.sqrMagnitude < 0.0001f) continue;
            angleScratch.Add(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
        return angleScratch;
    }

    public float MinEscapeGap => CombatRules.Asset.director != null ? CombatRules.Asset.director.minEscapeGapDegrees : 70f;

    // ───────────────────────── gozlem ─────────────────────────

    private void Update()
    {
        EnsureConfigured();
        float now = CombatCore.Now;
        if (now < nextSpacingSample) return;
        nextSpacingSample = now + 0.5f;

        ResolvePlayer();
        if (player == null) return;
        RefreshRoles();
        Vector2 p = player.position;
        float sum = 0f;
        int n = 0;
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (e == null || e.IsDying) continue;
            float d = Vector2.Distance(p, e.transform.position);
            if (d > 12f) continue;
            sum += d;
            n++;
        }
        if (n == 0) { lastSpacing = -1f; return; }
        float avg = sum / n;
        if (lastSpacing >= 0f) Observer.OnSpacingSample(avg > lastSpacing + 0.35f);
        lastSpacing = avg;
    }

    private void HandleFact(CombatFact f)
    {
        // V3 P4 ritim okuma: araya giren basarili oyuncu savunmasi butun okumalari sifirlar; Gard (dusuk odul) yalniz gardlanan
        // saldirinin sahibininkini. V3 P10 yuk: basarili savunma yalniz tehdidin sahibinin yukunu yariya indirir (Gard indirmez).
        // Isabet, isabet alan dusmanin serisidir.
        PlayerDefenseReach reach = PlayerDefenseReading.Reach(f.kind, f.IsPrimary);
        if (reach != PlayerDefenseReach.None)
            EnemyBrain.NotifyPlayerDefended(reach, f.enemyId, PlayerDefenseReading.RelievesOwnerLoad(f.kind, f.IsPrimary));
        if (f.IsPrimary && f.kind == CombatFactKind.HitLanded && f.subject is EnemyBrain hitBrain)
            hitBrain.NotePlayerHitLanded(f.rootId);

        switch (f.kind)
        {
            case CombatFactKind.Parry: Observer.OnThreatResponse(ThreatOutcome.Parried); break;
            case CombatFactKind.PerfectParry: Observer.OnThreatResponse(ThreatOutcome.PerfectParried); break;
            case CombatFactKind.Dodge: Observer.OnThreatResponse(ThreatOutcome.Dodged); break;
            case CombatFactKind.LastMomentDodge: Observer.OnThreatResponse(ThreatOutcome.LastMomentDodged); break;
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm:
            case CombatFactKind.ClashEven: Observer.OnThreatResponse(ThreatOutcome.Clashed); break;
            case CombatFactKind.BloodAccept: Observer.OnThreatResponse(ThreatOutcome.BloodAccepted); break;
            // V3 Gard: gozlenebilir cevap (AI gardlayan oyuncuya gard kirici/gardlanamaz hamle secebilir); odul degil.
            case CombatFactKind.Guarded:
                if (f.IsPrimary) Observer.OnThreatResponse(ThreatOutcome.Guarded);
                break;
            case CombatFactKind.DamageTaken:
            case CombatFactKind.HeavyDamageTaken:
                if (f.IsPrimary) Observer.OnThreatResponse(ThreatOutcome.Hit);
                break;
            case CombatFactKind.AttackStarted:
                if (!f.IsPrimary) break;
                ResolvePlayer();
                string key = playerCombat != null ? playerCombat.CurrentAttackMotion.ToString() : "attack";
                Observer.OnPlayerAttack(key, Budget.Attackers(CombatCore.Now) == 0);
                break;
        }
    }
}
