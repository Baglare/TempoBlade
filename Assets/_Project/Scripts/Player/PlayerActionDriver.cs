using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyuncunun tek eylem kapisi (belge 7.2-7.4, 12.1 "Action Resolver"): girdi isleyicileri yalniz Request(kind) cagirir;
/// karar CombatCore.Actions'tadir. Kabul edilen eylemi ilgili yurutucuye baslatir (PlayerCombat, PlayerController,
/// ParrySystem, HeroFormController), her karede zaman cizgisini ilerletir, tampondaki girdiyi ilk yasal pencerede
/// birakir ve evre olaylarini yurutuculere dagitir. Dis kilit (olum, infaz, panel, dis sendeleme) ExternalGate'tir.
/// PlayerCombat calisma aninda ekler (prefab degisikligi gerekmez).
/// </summary>
[DefaultExecutionOrder(-40)]
[DisallowMultipleComponent]
public class PlayerActionDriver : MonoBehaviour
{
    private PlayerCombat combat;
    private PlayerController controller;
    private ParrySystem parry;
    private HeroFormController form;
    private readonly List<ActionEvent> events = new List<ActionEvent>(8);
    private System.Func<ActionKind, bool> gate;
    private int dispatchDepth;

    public static PlayerActionDriver EnsureFor(GameObject player)
    {
        if (player == null) return null;
        var d = player.GetComponent<PlayerActionDriver>();
        return d != null ? d : player.AddComponent<PlayerActionDriver>();
    }

    /// <summary>Sendeleme/olum: iki serit de kesilir ve olaylar hemen dagitilir (yarida kalan hazirlik darbe uretmez).</summary>
    public static void InterruptAll(GameObject player)
    {
        CombatCore.Actions.Interrupt(CombatCore.Now);
        PlayerActionDriver d = player != null ? player.GetComponent<PlayerActionDriver>() : null;
        if (d != null) d.Flush();
    }

    private void Awake()
    {
        CacheParts();
        gate = Gate;
    }

    private void CacheParts()
    {
        if (combat == null) combat = GetComponent<PlayerCombat>();
        if (controller == null) controller = GetComponent<PlayerController>();
        if (parry == null) parry = GetComponent<ParrySystem>();
        if (form == null) form = GetComponent<HeroFormController>();
        if (facing == null) facing = GetComponent<IsoFacingController>();
    }

    private PlayerGuard playerGuard;
    private int guardSerial;
    private IsoFacingController facing;
    // V3 yonlu Gard / Kanli Durus (tasarim 3.1, 3.4, 7): tutulan yon fareye sinirli hizla doner, darbe tepkisinde donmez.
    private Vector2 guardAim = Vector2.right;
    private float guardNoTurnUntil = float.NegativeInfinity;
    // Kanli Durus sendeleme direnci yalniz karsilanan tehdidin AYNI temastaki sendelemesi icindir (tehdit + kare).
    private int staggerResistThreat;
    private int staggerResistFrame = -1;

    /// <summary>Gard basladi (true) / bitti (false). Gorsel (HeroAnimatorDriver) dinler; oynanis buna bagli degil.</summary>
    public event System.Action<bool> OnGuardChanged;

    /// <summary>Tutulan Gard'in yonu (birim).</summary>
    public Vector2 GuardAim => guardAim;

    /// <summary>Gard eylemi El seridinde suruyor mu (etkin ya da birakma toparlanmasi).</summary>
    public bool IsGuardRunning => CombatCore.Actions.PhaseOf(ActionKind.Guard, CombatCore.Now) != ActionPhase.None;

    /// <summary>Iblis'te tutma Kanli Durus'tur (Kanli Kabul formu), digerlerinde Gard.</summary>
    public static bool IsBloodStanceForm => HeroFormTuning.Active.parryReplacedByBloodAccept;

    /// <summary>Gard sektor yari acisi: Insan parryHalfAngleHuman, Kanli Durus bloodAcceptHalfAngle; silah ve perk carpani.</summary>
    public float GuardHalfAngle => DefenseSector.HalfAngle(CombatCore.Actions.Rules, IsBloodStanceForm,
        WeaponArchetypeDefaults.GetParryArcMultiplier(combat != null ? combat.currentWeapon : null),
        PerkStats.Get(PerkStat.DefenseArcMult));

    /// <summary>
    /// Kanli Durus bu isabetin sendelemesini yok sayar (hafif/normal, kismi hasarli isabet): yalniz karsilanan tehdidin ayni
    /// karedeki sendeleme cagrisi (dusmanin OnSwingResult'u). Baska tehdidin (arkadan gelen korunmasiz darbe) ya da sonraki
    /// karenin sendelemesi yutulmaz (inceleme: eskiden 0.1 sn genel sendeleme bagisikligiydi).
    /// </summary>
    public bool ResistsStagger(float now)
    {
        return staggerResistThreat != 0 && staggerResistFrame == Time.frameCount
            && ThreatBridge.LastAppliedThreatId == staggerResistThreat;
    }

    /// <summary>Oyuncunun V3 gard kapasitesi (tasarim 3.4). Gard eylemi ve isabet emme bu surucudedir.</summary>
    public PlayerGuard Guard
    {
        get
        {
            if (playerGuard == null) playerGuard = new PlayerGuard(CombatCore.Actions.Rules);
            return playerGuard;
        }
    }

    /// <summary>
    /// Su an yurutulen (ya da son yurutulen) komutun komut anindaki nisan yonu (tasarim 3.2): tampondan cikan eylemde
    /// basildigi andaki fare yonu. Yurutuculer (saldiri, Kanli Kabul) kendi okumasi yerine bunu kullanabilir.
    /// </summary>
    public Vector2 CommandAim { get; private set; } = Vector2.right;
    public bool HasCommandAim { get; private set; }

    /// <summary>Girdi geldi: yasalsa hemen baslar, degilse cozucu tampona alir (ilk yasal pencerede Update birakir).</summary>
    public ActionDecision Request(ActionKind kind)
    {
        CacheParts();
        // Nisan komut aninda okunur ve kararla (tamponla) birlikte tasinir: geciken Parry eski fare yonune acilir.
        Vector2 aim = controller != null ? controller.ReadAimDirection() : Vector2.right;
        return Request(kind, aim);
    }

    /// <summary>Verilen komut anindaki nisanla istek (eski StartParry yolu yonunu tasir).</summary>
    public ActionDecision Request(ActionKind kind, Vector2 aim)
    {
        CacheParts();
        ActionResolver actions = CombatCore.Actions;
        actions.ExternalGate = gate;
        float now = CombatCore.Now;
        actions.Tick(now);
        Flush();
        ActionDecision d = aim.sqrMagnitude > 0.0001f ? actions.Request(kind, now, aim.x, aim.y) : actions.Request(kind, now);
        if (d.Accepted)
            Execute(d);
        return d;
    }

    /// <summary>Gard tusu birakildi (tasarim 3.1): tutma biter; yeniden basis yasal zamanda Parry'dir.</summary>
    public void ReleaseGuard()
    {
        float now = CombatCore.Now;
        CombatCore.Actions.ReleaseHold(ActionKind.Guard, now);
        CombatCore.Actions.ClearBuffered(ActionKind.Guard);
        Guard.EndHold(now);
        Flush();
    }

    /// <summary>
    /// Sag tik basili tutuluyor (PlayerController yoklar): Gard / Kanli Durus su an yasal ise baslar. Tampona ALINMAZ
    /// (tutma surekli bir niyettir; yasal olunca bir sonraki karede baslar). Ceza ve bosa savunma kilidi (Guard kilidi)
    /// suresince baslamaz: basarisiz savunmadan sonra Gard'a gecmek ceza kilidini asamaz. Gard kapasitesi
    /// PlayerGuardRules.CanStart altindaysa (kirilmadan sonra gercek dolum olmadan) baslamaz. Tutma ayni basisin devamidir:
    /// basistan sonra tampona alinmis saldiri/Dash silinmez (ActionResolver.RequestHoldChain).
    /// </summary>
    public bool TryBeginGuard()
    {
        CacheParts();
        ActionResolver actions = CombatCore.Actions;
        actions.ExternalGate = gate;
        float now = CombatCore.Now;
        actions.Tick(now);
        Flush();
        if (!PlayerGuardRules.CanStart(actions.Rules, Guard.Value(now))) return false;
        Vector2 aim = controller != null ? controller.ReadAimDirection() : Vector2.right;
        ActionDecision d = actions.RequestHoldChain(ActionKind.Guard, now, aim.x, aim.y);
        if (!d.Accepted) return false;
        Execute(d);
        return true;
    }

    /// <summary>
    /// Gard / Kanli Durus isabeti karsilar mi (ThreatBridge.ApplyHit, hasardan once). Kosullar: Gard etkin, tehdit acik ve
    /// gardlanabilir, temas tutulan yonun sektorunde (arkadan gelen korunmaz). Karsilanirsa tehdit Guarded olur (odul bandi
    /// disinda: Tempo, Karsilik Gucu, nota, XP yok), kapasite tuketilir (kirilirsa kilit ve PlayerGuardBroken), agir isabet
    /// geri iter, darbe tepkisinde donus durur. Insan Gard'i hasari tamamen, Kanli Durus kismen engeller (partialDamage).
    /// approach sifirsa (yon bilinmiyor) sektor icinde sayilir. Donen deger: tehdit Gard ile savunuldu mu.
    /// </summary>
    public bool TryGuardThreat(int threatId, Vector2 approach, float damage, EnemyBase attacker)
    {
        if (!IsGuarding) return false;
        ThreatRecord rec = CombatCore.Threats.Get(threatId);
        if (rec == null || !rec.IsOpen || !rec.info.guardable) return false;
        if (approach.sqrMagnitude > 0.0001f
            && !DefenseSector.Contains(guardAim.x, guardAim.y, approach.x, approach.y, GuardHalfAngle))
            return false;

        ActionRules rules = CombatCore.Actions.Rules;
        float now = CombatCore.Now;
        bool stance = IsBloodStanceForm;
        GuardHitPlan plan = PlayerGuardRules.Plan(rules, stance, rec.info.force, damage);
        ThreatResolution res = CombatCore.Threats.Defend(threatId, ThreatOutcome.Guarded, now);
        if (!res.defended) return false;
        if (!res.first) return true;

        GuardHitResult hit = AbsorbGuardHit(rec.info.force, plan.costMultiplier * EliteSeal.GuardCostScale(attacker), threatId); // Kızıl Örs muhru
        // Kiran isabet (tasarim 3.4: gard bedava degil): kapasitenin karsilamadigi kisim korunmadan gecer, sendeleme direnci yok.
        if (hit.broken)
            plan = PlayerGuardRules.ApplyBreak(rules, plan, stance, hit.before, hit.cost, damage);
        rec.partialDamage = plan.partial;
        rec.guardBroke = plan.breaks;
        rec.guardBreakDamage01 = plan.damageTaken01;
        // Notr savunma olgusu: darbe hissi (ImpactDirector) ve gorsel tepki dinler; odul aboneleri saymaz.
        ThreatBridge.Publish(CombatFactKind.Guarded, threatId, hit.cost, attacker);
        guardNoTurnUntil = now + Mathf.Max(0f, rules.guardHitNoTurnSeconds);

        if (plan.knockback && controller != null)
        {
            Vector2 away = approach.sqrMagnitude > 0.0001f ? -approach.normalized : -guardAim;
            controller.ApplyExternalStagger(rules.guardKnockbackSeconds, away * rules.guardKnockbackSpeed, false);
        }
        else if (plan.staggerResisted && plan.partial && !hit.broken)
        {
            // Ayni temasin cagiran tarafindaki sendeleme (kismi hasarli Kanli Durus) yok sayilir: yalniz bu tehdit, bu kare.
            // Tam bloklanan Insan Gard'inda hasar yolu calismaz (cagiran sendelemez), direnc gerekmez.
            staggerResistThreat = threatId;
            staggerResistFrame = Time.frameCount;
        }
        return true;
    }

    /// <summary>Gard su an tutuluyor mu (El seridinde Gard etkin evrede).</summary>
    public bool IsGuarding
    {
        get { return CombatCore.Actions.PhaseOf(ActionKind.Guard, CombatCore.Now) == ActionPhase.Active; }
    }

    /// <summary>
    /// Gard ile karsilanan isabet: kapasite tuketilir. Kirilirsa tutma kesilir, ActionRules.punishGuardBreak zorunlu kilidi
    /// yazilir ve PlayerGuardBroken olgusu (hata bandi, odulsuz) tehdidin kokunde yayimlanir. Isabetin kendi olgusu
    /// (Guarded) ve hasar karari cagiranin (ThreatBridge) isidir.
    /// </summary>
    public GuardHitResult AbsorbGuardHit(ThreatForce force, float costMultiplier, int threatId)
    {
        float now = CombatCore.Now;
        GuardHitResult r = Guard.Absorb(force, now, costMultiplier);
        if (r.broken)
        {
            ActionResolver actions = CombatCore.Actions;
            actions.StopKind(ActionKind.Guard, now, true);
            long root = ThreatBridge.RootOf(threatId);
            // V3 P9: kirilan gard agir cezadir; yalniz acik kontrol direnci (Azim, Kemik Kabuk) sinirli kisaltir.
            actions.ApplyPunish(actions.Rules.punishGuardBreak, now, PerkHooks.PunishResist01(PunishSource.GuardBreak, root), root,
                ActionLockClass.GuardBreak);
            ThreatBridge.Publish(CombatFactKind.PlayerGuardBroken, threatId);
            Flush();
        }
        return r;
    }

    /// <summary>
    /// Rakibin zorladigi cezalandirma kilidi (tasarim 4.2): komut basina ayri acilma zamani. resist01 yalniz acik kontrol
    /// direnci istisnasidir (ActionRules.maxPunishResist01 ile sinirli). interrupt true ise iki serit de kesilir.
    /// </summary>
    public PunishProfile ApplyPunish(PunishProfile profile, float resist01, long source, bool interrupt)
    {
        return ApplyPunishResisted(profile, resist01, source, interrupt);
    }

    /// <summary>
    /// V3 P9: cezanin kaynagina gore perk kontrol direnci (PerkHooks.PunishResist01: Azim, Celik, Kemik Kabuk, P02...) ile
    /// zorunlu kilit. Direnc tavanli (maxPunishResist01); kilit silinmez.
    /// </summary>
    public PunishProfile ApplyPunish(PunishProfile profile, PunishSource kind, long source, bool interrupt)
    {
        return ApplyPunishResisted(profile, PerkHooks.PunishResist01(kind, source), source, interrupt);
    }

    private PunishProfile ApplyPunishResisted(PunishProfile profile, float resist01, long source, bool interrupt)
    {
        float now = CombatCore.Now;
        ActionResolver actions = CombatCore.Actions;
        PunishProfile applied = interrupt
            ? actions.Interrupt(now, profile, resist01, source)
            : actions.ApplyPunish(profile, now, resist01, source);
        Flush();
        return applied;
    }

    private void BeginGuardAction(ActionDecision d)
    {
        ActionResolver actions = CombatCore.Actions;
        float now = CombatCore.Now;
        ActionSpec spec = ActionSpec.Hold(ActionKind.Guard, 0f, actions.Rules.guardReleaseRecovery);
        guardSerial = actions.Begin(spec, d, 0f, now);
        Guard.BeginHold(now);
        // Gard yonu komut anindaki nisandir; sonra fareye sinirli hizla doner (Update).
        guardAim = CommandAim.sqrMagnitude > 0.0001f ? CommandAim : Vector2.right;
        guardNoTurnUntil = float.NegativeInfinity;
        facing?.SetActionFacingOverride(guardAim, 0.15f);
        OnGuardChanged?.Invoke(true);
    }

    /// <summary>Gard tutulurken yon fareye guardTurnDegreesPerSecond ile doner; isabet tepkisinde donmez (tasarim 3.4).</summary>
    private void UpdateGuardFacing(float now, float dt)
    {
        if (!IsGuarding || controller == null) return;
        if (now >= guardNoTurnUntil)
        {
            Vector2 target = controller.ReadAimDirection();
            float max = CombatCore.Actions.Rules.guardTurnDegreesPerSecond * Mathf.Max(0f, dt);
            DefenseSector.Steer(guardAim.x, guardAim.y, target.x, target.y, max, out float x, out float y);
            if (x * x + y * y > 0.0001f) guardAim = new Vector2(x, y);
        }
        facing?.SetActionFacingOverride(guardAim, 0.1f);
    }

    private void Update()
    {
        CacheParts();
        ActionResolver actions = CombatCore.Actions;
        actions.ExternalGate = gate; // oda yuklenince cozucu yeniden kurulur: kilit her karede baglanir
        float now = CombatCore.Now;

        actions.Tick(now);
        Flush();
        if (actions.TryReleaseBuffer(now, out ActionDecision buffered))
            Execute(buffered);
        UpdateGuardFacing(now, Time.deltaTime);

        CombatCore.Counter.Tick(now);
        ThreatBridge.Tick(now);
        CombatCore.Threats.Sweep(now);
    }

    /// <summary>Kabul edilmis karari yurutucuye verir; yurutucu baslatamazsa (bilesen yok vb.) eylem hic baslamaz.</summary>
    private void Execute(ActionDecision d)
    {
        HasCommandAim = d.hasAim;
        Vector2 aim = d.hasAim ? new Vector2(d.aimX, d.aimY) : Vector2.zero;
        if (aim.sqrMagnitude < 0.0001f)
        {
            aim = controller != null ? controller.ReadAimDirection() : Vector2.right;
            HasCommandAim = false;
        }
        CommandAim = aim.normalized;

        switch (d.kind)
        {
            case ActionKind.Attack:
                combat?.BeginAttackAction(d);
                break;
            case ActionKind.Dash:
                controller?.BeginDashAction(d);
                break;
            case ActionKind.Parry:
                // Komut anindaki yon (tampondan cikan Parry basildigi andaki fare yonune acilir).
                parry?.BeginParryAction(d, CommandAim);
                break;
            case ActionKind.BloodAccept:
                // Komut anindaki yon (V3 yonlu Kanli Kabul).
                form?.BeginBloodAcceptAction(d, CommandAim);
                break;
            case ActionKind.Guard:
                BeginGuardAction(d);
                break;
        }
        Flush();
    }

    /// <summary>Biriken evre olaylarini yurutuculere dagitir (yeni olay uretilirse ayni cagrida o da dagitilir).</summary>
    public void Flush()
    {
        if (dispatchDepth > 0) return; // yurutucu icinden gelen ic ice cagrilar dis dongude toplanir
        dispatchDepth++;
        try
        {
            int guard = 0;
            while (guard++ < 8)
            {
                events.Clear();
                CombatCore.Actions.Drain(events);
                if (events.Count == 0) break;
                for (int i = 0; i < events.Count; i++)
                {
                    ActionEvent e = events[i];
                    // Gard seridi hangi yoldan biterse bitsin (birakma, gecis, sendeleme) tutma biter, dolum gecikmesi baslar.
                    if (e.kind == ActionKind.Guard && e.finished && e.serial == guardSerial)
                    {
                        if (playerGuard != null) playerGuard.EndHold(CombatCore.Now);
                        OnGuardChanged?.Invoke(false);
                    }
                    combat?.OnActionEvent(e);
                    controller?.OnActionEvent(e);
                    parry?.OnActionEvent(e);
                    form?.OnActionEvent(e);
                }
            }
        }
        finally { dispatchDepth--; }
    }

    /// <summary>Dis kilit: false donerse eylem reddedilir (tampona da alinmaz).</summary>
    private bool Gate(ActionKind kind)
    {
        if (combat != null && (combat.IsDead || combat.IsFinisherExecuting))
            return false;
        if (ModalUIManager.HasOpenModal || GameplayInputBlock.Blocked)
            return false;
        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Gameplay)
            return false;
        if (controller != null && controller.IsExternallyStaggered)
            return false;

        switch (kind)
        {
            case ActionKind.Attack:
                return combat != null && Time.time >= combat.AttackLockedUntil;
            case ActionKind.Dash:
                return controller != null && !controller.IsExternallyMovementLocked;
            case ActionKind.Parry:
                return parry != null;
            case ActionKind.BloodAccept:
                return form != null;
            case ActionKind.Guard:
                // Gard (Insan) ya da Kanli Durus (Iblis): savunma bileseni gerekir. Kirilma kilidi cozucudedir (Buffered).
                return parry != null || form != null;
            default:
                return true;
        }
    }
}
