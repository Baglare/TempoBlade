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
    }

    /// <summary>Girdi geldi: yasalsa hemen baslar, degilse cozucu tampona alir (ilk yasal pencerede Update birakir).</summary>
    public ActionDecision Request(ActionKind kind)
    {
        CacheParts();
        ActionResolver actions = CombatCore.Actions;
        actions.ExternalGate = gate;
        float now = CombatCore.Now;
        actions.Tick(now);
        Flush();
        ActionDecision d = actions.Request(kind, now);
        if (d.Accepted)
            Execute(d);
        return d;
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

        CombatCore.Counter.Tick(now);
        ThreatBridge.Tick(now);
        CombatCore.Threats.Sweep(now);
    }

    /// <summary>Kabul edilmis karari yurutucuye verir; yurutucu baslatamazsa (bilesen yok vb.) eylem hic baslamaz.</summary>
    private void Execute(ActionDecision d)
    {
        switch (d.kind)
        {
            case ActionKind.Attack:
                combat?.BeginAttackAction(d);
                break;
            case ActionKind.Dash:
                controller?.BeginDashAction(d);
                break;
            case ActionKind.Parry:
                parry?.BeginParryAction(d, controller != null ? controller.ReadAimDirection() : Vector2.right);
                break;
            case ActionKind.BloodAccept:
                form?.BeginBloodAcceptAction(d);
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
        if (ModalUIManager.HasOpenModal)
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
            default:
                return true;
        }
    }
}
