using UnityEngine;

public sealed class PlayerFinisherController
{
    private readonly PlayerCombat owner;
    private readonly PlayerWeaponRuntime weaponRuntime;
    private readonly FinisherTargetResolver targetResolver;
    private readonly FinisherExecutor executor;

    public bool IsExecuting { get; private set; }
    public string LastFailureReason { get; private set; } = string.Empty;

    public PlayerFinisherController(PlayerCombat owner, PlayerWeaponRuntime weaponRuntime)
    {
        this.owner = owner;
        this.weaponRuntime = weaponRuntime;
        targetResolver = new FinisherTargetResolver(owner);
        executor = new FinisherExecutor(owner, weaponRuntime);
    }

    public bool IsFinisherAvailable(out string reason)
    {
        reason = string.Empty;

        if (IsExecuting)
        {
            reason = "Finisher zaten calisiyor";
            return false;
        }

        if (owner.currentWeapon == null)
        {
            reason = "Silah yok";
            return false;
        }

        if (TempoManager.Instance == null)
        {
            reason = "TempoManager yok";
            return false;
        }

        FinisherSO finisher = weaponRuntime.GetActiveFinisher();
        if (finisher == null)
        {
            reason = "Finisher data eksik";
            return false;
        }

        if (TempoManager.Instance.CurrentTier < finisher.requiredTempoTier)
        {
            reason = $"Tempo {finisher.requiredTempoTier} gerekli";
            return false;
        }

        return true;
    }

    /// <summary>Etkin hasar evresinde gelen infaz istegi: bu ana kadar tamponda bekler (CombatCore.Now).</summary>
    private float pendingUntil = float.NegativeInfinity;
    public bool HasPendingRequest { get { return pendingUntil > float.NegativeInfinity; } }

    /// <summary>Her karede (PlayerCombat.Update): tampondaki infaz istegi ilk yasal anda calisir, sure dolunca duser.</summary>
    public void TickPending()
    {
        if (!HasPendingRequest) return;
        float now = CombatCore.Now;
        if (now > pendingUntil || IsExecuting) { pendingUntil = float.NegativeInfinity; return; }
        if (!CombatCore.Actions.CanScriptedTakeover(now)) return;
        pendingUntil = float.NegativeInfinity;
        TryExecute();
    }

    public void ClearPending() { pendingUntil = float.NegativeInfinity; }

    public bool TryExecute()
    {
        // Eylem cozucusunun gecis kapisi (inceleme 3, madde 2): saldirinin etkin hasar evresi infazla kesilmez. Istek
        // reddedilir ve toparlanmanin basina kadar tampona alinir; hazirlik/toparlanmada infaz bugunku gibi keser.
        float now = CombatCore.Now;
        if (!CombatCore.Actions.CanScriptedTakeover(now))
        {
            LastFailureReason = "Saldiri etkin evrede";
            if (IsFinisherAvailable(out _))
                pendingUntil = CombatCore.Actions.ScriptedTakeoverLegalAt(now) + CombatCore.Actions.Rules.inputBufferSeconds;
            return false;
        }
        pendingUntil = float.NegativeInfinity;

        if (!IsFinisherAvailable(out string reason))
        {
            LastFailureReason = reason;
            Debug.LogWarning($"[Finisher] Calismadi: {reason}");
            return false;
        }

        FinisherSO finisher = weaponRuntime.GetActiveFinisher();
        if (finisher == null)
        {
            LastFailureReason = "Finisher data eksik";
            Debug.LogError("[Finisher] Aktif silah icin finisher data bulunamadi.");
            return false;
        }

        LastFailureReason = string.Empty;
        // Infaz suren her eylemi keser (belge 7.2 tek eylem kapisi): kabul edilmis normal saldirinin hazirligi infaz
        // sirasinda etkin evreye girip PerformRunHit cagiramaz; acik savurus da kapanir.
        PlayerActionDriver.InterruptAll(owner.gameObject);
        IsExecuting = true;

        AudioManager.Play(AudioEventId.PlayerFinisher, owner.gameObject);
        owner.NotifyFinisherSkillTriggered();

        FinisherResolutionResult resolution = targetResolver.Resolve(finisher);
        routine = owner.StartCoroutine(executor.Execute(finisher, resolution, HandleExecutionFinished));
        return true;
    }

    private Coroutine routine;

    /// <summary>
    /// Oyuncu oldu (ertelenmis olumcul darbe infaz sirasinda gecebilir): infaz dizisi durur (hareket, hasar adimlari,
    /// odul olgulari), hareket kilidi ve Tempo baskilamasi executor kapanis yolundan birakilir (inceleme 4, madde 2).
    /// </summary>
    public void Cancel()
    {
        ClearPending();
        if (routine != null && owner != null) owner.StopCoroutine(routine);
        routine = null;
        executor.Cancel(); // kapanis bitis bildirimini de verir (IsExecuting = false)
        IsExecuting = false;
    }

    private void HandleExecutionFinished()
    {
        IsExecuting = false;
        routine = null;
    }
}
