using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Savas Direktoru (belge 10.3). Sahne basina tek kopya, ilk kullanimda kendiliginden kurulur (Gameplay her oda icin
/// yeniden yuklendiginden karsilasma durumu sahneyle birlikte sifirlanir; RoomManager oda basinda ResetEncounter da cagirir).
///  - ThreatBudget: ayni anda hazirlanan/etkin saldirilarin toplam maliyeti ve saldiran sayisi karsilasma turune gore
///    (CombatRulesSO.director). Boss muaf ama tuketir: boss saldirirken destekciler geri durur.
///  - EncounterObserver: oyuncunun GOZLENEBILIR davranisi olgu yolundan beslenir (savunma olgulari, saldiri baslangici,
///    belirli araliklarla mesafe ornegi). Girdi okumaz.
///  - Kacis yollari: bekleyen dusmanlarin oyuncu cevresindeki acilari.
/// Kalici hicbir sey tutmaz.
/// </summary>
public class CombatDirector : MonoBehaviour
{
    public static CombatDirector Instance { get; private set; }

    public readonly ThreatBudget Budget = new ThreatBudget();
    /// <summary>Yakin dovus darbelerinin savunulabilirlik cizelgesi (StrikeFairness.cs).</summary>
    public readonly StrikeSchedule Strikes = new StrikeSchedule();
    public readonly EncounterObserver Observer = new EncounterObserver();

    public DensityEncounter Encounter { get; private set; } = DensityEncounter.Normal;
    public int Difficulty { get; private set; } = 1;
    public bool CrowdWave { get; private set; }

    private DefenseProfile defense = DefenseProfile.Parry(null, 0.22f, 0.65f, 0.15f, 0.05f, 0.5f);
    private Transform player;
    private PlayerCombat playerCombat;
    private PlayerController playerController;
    private ParrySystem playerParry;
    private float nextSpacingSample;
    private float lastSpacing = -1f;
    private RoomSO configuredRoom;
    private int configuredFrame = -1;
    private readonly List<float> angleScratch = new List<float>();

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

    /// <summary>Yeni oda: butce, bekleme sirasi ve gozlem sifirlanir.</summary>
    public void ResetEncounter()
    {
        Budget.Clear();
        Strikes.Clear();
        Observer.Reset();
        lastSpacing = -1f;
        configuredRoom = null;
        CrowdWave = false;
        Configure();
    }

    /// <summary>RoomManager yogunluk katmani: bu dalga nadir kalabalik mi (butce 4/3).</summary>
    public void SetCrowdWave(bool crowd)
    {
        CrowdWave = crowd;
        Configure();
    }

    private void Configure()
    {
        RoomSO room = RoomManager.Instance != null ? RoomManager.Instance.currentRoomData : null;
        configuredRoom = room;
        Encounter = room != null ? (DensityEncounter)(int)room.encounterType : DensityEncounter.Normal;
        Difficulty = room != null ? (int)room.difficulty : 1;
        DirectorBudgetRules rules = CombatRules.Asset.director ?? new DirectorBudgetRules();
        int extra = CombatRules.ExtraMeleeSlots; // yuksek baskida +1 (uyari surelerine dokunmaz)
        Budget.Capacity = rules.Capacity(Encounter, Difficulty, CrowdWave) + extra;
        // Perk kancasi (O26 Hukumranlik): ayni anda saldiran sayisi en cok bir azalir, en az 1 kalir. Boss butceden muaftir
        // (repertuvari degismez); suren kiralar ve taahhut edilmis saldirilar etkilenmez, yalniz yeni rezervasyon.
        int maxAttackers = rules.MaxAttackers(Encounter, CrowdWave) + extra;
        int perkCut = PerkHooks.DirectorAttackerReduction();
        Budget.BaseMaxAttackers = maxAttackers;
        Budget.MaxAttackers = SovereignRamp.ApplyReduction(maxAttackers, perkCut);
        Budget.HeavyGapSeconds = Mathf.Max(0f, rules.heavyGapSeconds);
        RefreshDefenseProfile();
    }

    /// <summary>
    /// Savunma modeli: oyuncunun perk'siz taban sureleri + form + Tempo hizi (yalniz Parry penceresini daraltir). Perk
    /// indirimleri ve kademeyle kisalan Dash beklemesi bilerek yok: guclenmek dusmani hizlandirmaz.
    /// </summary>
    private void RefreshDefenseProfile()
    {
        ResolvePlayer();
        if (playerController == null || playerParry == null) return;
        ActionRules rules = CombatCore.Rules.action;
        HeroFormProfile form = HeroFormTuning.Active;
        float dash = playerController.dodgeDuration * Mathf.Max(0.05f, form.dodgeDurationMultiplier);
        float dashCooldown = playerController.BaseDodgeCooldown;
        if (form.parryReplacedByBloodAccept)
        {
            defense = DefenseProfile.BloodAccept(rules, dash, dashCooldown, Mathf.Max(0.05f, form.bloodAcceptWindow),
                Mathf.Max(0.05f, form.bloodAcceptCooldown / 0.55f));
            return;
        }
        float speed = Mathf.Max(1f, TempoManager.Instance != null ? TempoManager.Instance.GetSpeedMultiplier() : 1f);
        float window = Mathf.Max(0.05f, form.parryWindowMultiplier) / speed;
        defense = DefenseProfile.Parry(rules, dash, dashCooldown, playerParry.parryWindow * window,
            playerParry.windowExtensionPerBlock / speed, playerParry.maxParryWindow * window);
    }

    private void EnsureConfigured()
    {
        if (configuredFrame == Time.frameCount) return;
        configuredFrame = Time.frameCount;
        RoomSO room = RoomManager.Instance != null ? RoomManager.Instance.currentRoomData : null;
        // Baski her kare degisebilir (tempo kademesi); kapasite karede bir guncellenir.
        if (room != configuredRoom || Time.frameCount % 30 == 0) Configure();
    }

    // ───────────────────────── butce ─────────────────────────

    public static bool IsExempt(EnemyBase e) => e != null && (e.CombatClass == EnemyCombatClass.Boss || e is EnemyBoss);

    public bool Reserve(EnemyBase e, int cost, float duration, bool exempt = false)
    {
        if (e == null) return false;
        EnsureConfigured();
        return Budget.TryReserve(ThreatBridge.EntityId(e), cost, duration, CombatCore.Now, exempt || IsExempt(e));
    }

    public bool CanReserve(EnemyBase e, int cost, bool exempt = false)
    {
        if (e == null) return false;
        EnsureConfigured();
        return Budget.CanReserve(ThreatBridge.EntityId(e), cost, CombatCore.Now, exempt || IsExempt(e));
    }

    /// <summary>Zincir devami: kira suruyorsa sira beklemeden gunceller, yoksa normal rezervasyon.</summary>
    public bool ReserveContinuation(EnemyBase e, int cost, float duration, bool exempt = false)
    {
        if (e == null) return false;
        EnsureConfigured();
        int id = ThreatBridge.EntityId(e);
        float now = CombatCore.Now;
        if (Budget.TryExtend(id, cost, duration, now)) return true;
        return Budget.TryReserve(id, cost, duration, now, exempt || IsExempt(e));
    }

    // ───────────────────────── savunulabilirlik ─────────────────────────

    /// <summary>Bu dizi simdi baslarsa butun darbelere yasal bir savunma kaliyor mu?</summary>
    public bool StrikesAllow(EnemyBase e, IList<StrikeStep> steps, bool midChain)
    {
        EnsureConfigured();
        return e == null || Strikes.CanAdmit(ThreatBridge.EntityId(e), steps, CombatCore.Now, defense, midChain);
    }

    public void RegisterStrikes(EnemyBase e, IList<StrikeStep> steps)
    {
        if (e != null) Strikes.Admit(ThreatBridge.EntityId(e), steps, CombatCore.Now, defense);
    }

    public bool StrikeProjected(EnemyBase e) => e != null && Strikes.HasProjection(ThreatBridge.EntityId(e), CombatCore.Now);

    public void ConfirmStrike(EnemyBase e, float windup)
    {
        if (e != null) Strikes.Confirm(ThreatBridge.EntityId(e), CombatCore.Now + windup, CombatCore.Now);
    }

    /// <summary>Hamle kesildi / dusman kapandi: inmemis darbeler cizelgeden duser.</summary>
    public static void CancelStrikesFor(EnemyBase e)
    {
        if (Instance != null && e != null) Instance.Strikes.Cancel(ThreatBridge.EntityId(e), CombatCore.Now);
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
