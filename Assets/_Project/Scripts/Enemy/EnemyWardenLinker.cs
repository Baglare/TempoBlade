using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bag kuran destek - karar motorunda (Resonator ailesi, belge 10.2). Egitimli.
///  - Muhafiz bagi (guardian_link) ve muhafiz cagrisi (warden_call): ikisi de saldiri degil, tehdit butcesi tuketmez (maliyet 0).
///    Hazirlik taahhut noktasindan (%50) once kesilirse bag/cagri olmaz; hazirlik tempo tablosuyla yalniz uzar.
///  - Konum: bagli (ya da korunacak) yoldasin oyuncuya gore arka-yanina siper adimi.
///  - T3 yanki: bagli yoldas agir darbe alinca bag kurana ikincil hasar ve kisa sendeleme (bagi kirma firsati).
///  - Elit Coklu Bag: birden cok yoldas; birine gelen birincil hasarin bir payi digerlerine IKINCIL hasar olarak gecer
///    (ikincil hasar yeniden zincir, gard ya da kacis tepkisi tetiklemez).
/// </summary>
public class EnemyWardenLinker : EnemyBrain
{
    [System.Serializable]
    public class LinkerTempoConfig
    {
        [Tooltip("Bag hazirligi carpani; yalniz 1'in ustu uygulanir (adalet kurali: kisalmaz).")]
        public TempoTierFloatValue guardianLinkWindupMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 0.88f, t2 = 0.88f, t3 = 0.8f };
        public TempoTierFloatValue summonCooldownMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1f, t2 = 0.9f, t3 = 0.85f };
        public TempoTierFloatValue shieldStepMoveMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1f, t2 = 1.12f, t3 = 1.18f };
        public float t2GuardianDamageMultiplier = 0.92f;
        public float t2GuardianStaggerMultiplier = 0.9f;
        public float t3GuardianDamageMultiplier = 0.82f;
        public float t3GuardianStaggerMultiplier = 0.82f;
        public float t3HeavyHitHealthFraction = 0.15f;
        public float t3EchoDamageFraction = 0.35f;
        public float t3HeavyStunThreshold = 0.65f;
        public float t3EchoStaggerDuration = 0.32f;
    }

    [Header("Guardian Link")]
    public float guardianSearchRadius = 12f;
    public float guardianLinkCooldown = 6f;
    public float guardianLinkWindup = 0.45f;
    public float guardianLinkDuration = 4.5f;
    public float guardianDamageReductionMultiplier = 0.72f;
    public float guardianStaggerDurationMultiplier = 0.6f;
    public bool guardianIgnoreNextHeavyStagger = true;
    public Color guardianLinkColor = new Color(0.25f, 1f, 0.55f, 0.95f);

    [Header("Warden Call")]
    public GameObject summonedWardenPrefab;
    public EliteProfileSO summonedEliteWardenProfile;
    public float wardenCallCooldown = 12f;
    public float wardenCallWindup = 0.55f;
    public float summonedWardenDuration = 7.5f;
    public float summonedWardenAlpha = 0.72f;
    public float summonOffset = 1.2f;
    public Color summonCueColor = new Color(0.45f, 1f, 1f, 0.95f);
    [Tooltip("Bu bagcinin ayni anda canli en cok kac cagrilmis muhafizi olabilir.")]
    public int maxLiveSummonsPerLinker = 1;
    [Tooltip("Odada butun bagcilarin ayni anda canli en cok kac cagrilmis muhafizi olabilir.")]
    public int maxLiveSummonsPerRoom = 2;

    [Header("Shield Step")]
    public float interceptOffset = 0.45f;
    public float shieldStepMoveSpeed = 4.1f;
    public float shieldStepRefreshInterval = 0.15f;
    public float shieldStepTolerance = 0.22f;
    public float retreatDistance = 2.5f;
    public float maxDistanceFromGuardTarget = 1.75f;

    [Header("Tempo")]
    public LinkerTempoConfig tempoConfig = new LinkerTempoConfig();

    [Header("Animation")]
    [SerializeField] private float deathAnimDuration = 0.6f;

    private SupportLinkVisual linkVisual;
    private readonly List<EnemyBase> activeLinks = new List<EnemyBase>();
    private readonly List<SupportLinkVisual> extraLinkVisuals = new List<SupportLinkVisual>();
    private readonly Dictionary<EnemyBase, System.Action<EnemyBase, float>> stunHandlers = new Dictionary<EnemyBase, System.Action<EnemyBase, float>>();
    private EnemyBase linkedTarget;
    private EnemyBase positioningTarget;
    private float linkEndTime;
    private float nextShieldStepRefreshTime;
    private Vector2 currentInterceptPoint;
    private bool suppressEchoCallbacks;
    // Hazirlikta secilen bag hedefleri (taahhutte uygulanir; hedef sonradan degismez).
    private List<EnemyBase> pendingLinkTargets;

    protected override EnemyArchetype Archetype => EnemyArchetype.WardenLinker;
    protected override float DetectRange => guardianSearchRadius;
    protected override float BaseMoveSpeed => shieldStepMoveSpeed * tempoConfig.shieldStepMoveMultiplier.Evaluate(CurrentTempoTier) * (linkedTarget == null ? 0.92f : 1f);

    private bool HasMultiLink => HasEliteMechanic(EliteMechanicType.WardenLinkerMultipleLink) && ActiveEliteProfile != null && ActiveEliteProfile.wardenLinkerMultipleLink != null;

    protected override void Start()
    {
        base.Start();
        deathDelay = ResolveDeathAnimationDelay(deathAnimDuration);
        linkVisual = GetComponent<SupportLinkVisual>();
        if (linkVisual == null) linkVisual = gameObject.AddComponent<SupportLinkVisual>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        EnemyBase.OnAnyDamageResolved += HandleAnyDamageResolved;
    }

    protected override void OnDisable()
    {
        EnemyBase.OnAnyDamageResolved -= HandleAnyDamageResolved;
        ClearLink();
        base.OnDisable();
    }

    protected override void OnMovesBuilt(List<AttackDefinition> moves)
    {
        foreach (AttackDefinition m in moves)
        {
            if (m.id == "guardian_link") { m.windup = Mathf.Max(0.05f, guardianLinkWindup); m.cooldown = guardianLinkCooldown; }
            else if (m.id == "warden_call") { m.windup = Mathf.Max(0.22f, wardenCallWindup); m.cooldown = wardenCallCooldown; }
        }
    }

    protected override bool CanUseMove(AttackDefinition move, float now)
    {
        if (move.id == "guardian_link") return EnemySupportUtility.SelectGuardianLinkTarget(transform, guardianSearchRadius, this) != null;
        if (move.id == "warden_call") return summonedWardenPrefab != null && SummonCapAllows();
        return true;
    }

    /// <summary>Canli cagrilmis muhafiz siniri: bagci basina ve oda basina (SummonCapRules).</summary>
    private bool SummonCapAllows()
    {
        int mine = 0, room = 0;
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (e == null || e.IsDying || !e.gameObject.activeInHierarchy) continue;
            TemporaryEnemySummon t = e.GetComponent<TemporaryEnemySummon>();
            if (t == null || !(t.Summoner is EnemyWardenLinker)) continue;
            room++;
            if (t.Summoner == this) mine++;
        }
        return SummonCapRules.Allows(mine, room, maxLiveSummonsPerLinker, maxLiveSummonsPerRoom);
    }

    protected override float WindupScale(AttackDefinition move)
    {
        if (move.id != "guardian_link") return 1f;
        float scale = tempoConfig.guardianLinkWindupMultiplier.Evaluate(CurrentTempoTier);
        if (HasMultiLink && pendingLinkTargets != null)
            scale = Mathf.Max(1f, scale) * (1f + Mathf.Max(0, pendingLinkTargets.Count - 1) * ActiveEliteProfile.wardenLinkerMultipleLink.extraLinkWindupMultiplierPerLink);
        return scale;
    }

    protected override void Update()
    {
        if (!IsDying) RefreshLinkValidity();
        base.Update();
    }

    private void RefreshLinkValidity()
    {
        if (linkedTarget != null && (!linkedTarget.gameObject.activeInHierarchy || linkedTarget.CurrentHealth <= 0f))
        {
            ApplyDeathStaggerToLinkedTargets();
            ClearLink();
        }
        if (linkedTarget != null && Time.time >= linkEndTime) ClearLink();
        for (int i = 0; i < activeLinks.Count; i++)
        {
            EnemyBase l = activeLinks[i];
            if (l == null || !l.gameObject.activeInHierarchy || l.CurrentHealth <= 0f)
            {
                ApplyDeathStaggerToLinkedTargets();
                ClearLink();
                break;
            }
        }
        if (positioningTarget != null && (!positioningTarget.gameObject.activeInHierarchy || positioningTarget.CurrentHealth <= 0f))
            positioningTarget = null;
    }

    // ───────────────────────── hamleler ─────────────────────────

    // Bag hedefleri karar aninda (BeginMove'dan hemen once) secilir ki hazirlik suresi bag sayisini bilsin.
    protected override void ModifyContext(ref BrainContext context)
    {
        EnemyBase target = EnemySupportUtility.SelectGuardianLinkTarget(transform, guardianSearchRadius, this);
        pendingLinkTargets = target != null ? BuildDesiredLinkSet(target) : null;
    }

    protected override void OnMovePrepare(AttackDefinition move, float windup)
    {
        if (move.id == "guardian_link")
        {
            EmitCombatAction(EnemyCombatActionType.Skill);
            float cdMul = 1f;
            int count = pendingLinkTargets != null ? pendingLinkTargets.Count : 1;
            if (HasMultiLink) cdMul += Mathf.Max(0, count - 1) * ActiveEliteProfile.wardenLinkerMultipleLink.extraLinkCooldownMultiplierPerLink;
            move.cooldown = guardianLinkCooldown * cdMul;
        }
        else if (move.id == "warden_call")
        {
            EmitCombatAction(EnemyCombatActionType.Summon);
            float cd = wardenCallCooldown * tempoConfig.summonCooldownMultiplier.Evaluate(CurrentTempoTier);
            if (HasMultiLink) cd *= ActiveEliteProfile.wardenLinkerMultipleLink.summonCooldownMultiplier;
            move.cooldown = Mathf.Max(1f, cd);
        }
    }

    protected override void ExecuteCommit(AttackDefinition move)
    {
        if (move.id == "guardian_link") ApplyGuardianLinks(pendingLinkTargets);
        else if (move.id == "warden_call") SummonWarden();
    }

    private void ApplyGuardianLinks(List<EnemyBase> targets)
    {
        if (targets == null || targets.Count == 0) return;
        ClearLink();
        linkEndTime = Time.time + guardianLinkDuration;

        float damageMultiplier = guardianDamageReductionMultiplier;
        float staggerMultiplier = guardianStaggerDurationMultiplier;
        if (CurrentTempoTier >= TempoManager.TempoTier.T2)
        {
            damageMultiplier *= tempoConfig.t2GuardianDamageMultiplier;
            staggerMultiplier *= tempoConfig.t2GuardianStaggerMultiplier;
        }
        if (CurrentTempoTier == TempoManager.TempoTier.T3)
        {
            damageMultiplier *= tempoConfig.t3GuardianDamageMultiplier;
            staggerMultiplier *= tempoConfig.t3GuardianStaggerMultiplier;
        }

        for (int i = 0; i < targets.Count; i++)
        {
            EnemyBase t = targets[i];
            if (t == null || t.IsDying || !t.gameObject.activeInHierarchy) continue;
            float durationMultiplier = HasMultiLink
                ? Mathf.Max(0.35f, 1f - (i * ActiveEliteProfile.wardenLinkerMultipleLink.extraLinkDurationPenaltyPerLink))
                : 1f;
            t.GetSupportBuffReceiver()?.ApplyGuardianLink(guardianLinkDuration * durationMultiplier, damageMultiplier, staggerMultiplier, guardianIgnoreNextHeavyStagger);
            activeLinks.Add(t);
            SubscribeStun(t);
            if (linkedTarget == null)
            {
                linkedTarget = t;
                linkVisual?.SetTarget(t.transform);
            }
            else
            {
                GetOrCreateExtraLinkVisual(activeLinks.Count - 2).SetTarget(t.transform);
            }
            if (DamagePopupManager.Instance != null)
                DamagePopupManager.Instance.CreateText(t.transform.position + Vector3.up * 1.6f, "BAĞLANDI", guardianLinkColor, 5.5f);
        }
        SupportPulseVisualUtility.SpawnPulse(transform.position, 0.2f, 1.5f, 0.22f, guardianLinkColor);
    }

    private void SummonWarden()
    {
        // Hazirlik sirasinda baska bir bagci cagirdiysa sinir taahhutte yeniden sorulur (saldiri degil; yalniz cagri olmaz).
        if (summonedWardenPrefab == null || !SummonCapAllows()) return;
        Vector3 summonPosition = transform.position;
        float minRadius = Mathf.Max(0.8f, summonOffset * 1.15f);
        float maxRadius = Mathf.Max(minRadius + 0.25f, summonOffset * 2.25f);
        bool found = false;
        for (int attempt = 0; attempt < 10; attempt++)
        {
            float a = Roll01() * Mathf.PI * 2f;
            Vector2 candidate = (Vector2)transform.position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Mathf.Lerp(minRadius, maxRadius, Roll01());
            if (!EnemyLineOfSightUtility.IsPointNavigable(candidate, 0.35f, transform)) continue;
            summonPosition = candidate;
            found = true;
            break;
        }
        if (!found) summonPosition = transform.position + Vector3.right * minRadius;

        EliteProfileSO summonProfile = HasEliteMechanic(EliteMechanicType.WardenLinkerMultipleLink) ? summonedEliteWardenProfile : null;
        EnemySummonHelper.SummonTemporaryEnemy(summonedWardenPrefab, summonPosition, summonedWardenDuration, summonedWardenAlpha, summonProfile, this);
        SupportPulseVisualUtility.SpawnPulse(summonPosition, 0.2f, 1.1f, 0.25f, summonCueColor);
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(summonPosition + Vector3.up, "MUHAFIZ!", summonCueColor, 6f);
    }

    // ───────────────────────── konumlanma ─────────────────────────

    protected override void TickPositioning(float now, float dist, bool refused)
    {
        if (PlayerTransform == null) { Motor.Stop(); return; }
        if (now >= nextShieldStepRefreshTime)
        {
            currentInterceptPoint = ComputeInterceptPoint();
            nextShieldStepRefreshTime = now + shieldStepRefreshInterval;
        }
        if ((currentInterceptPoint - (Vector2)transform.position).magnitude > shieldStepTolerance)
            Motor.MoveTo(currentInterceptPoint, GetEffectiveMoveSpeed(BaseMoveSpeed), shieldStepTolerance);
        else
            Motor.Stop();
    }

    private Vector2 ComputeInterceptPoint()
    {
        if (linkedTarget != null && linkedTarget.CurrentHealth > 0f) positioningTarget = linkedTarget;
        else if (positioningTarget == null || positioningTarget.CurrentHealth <= 0f)
            positioningTarget = EnemySupportUtility.SelectGuardianLinkTarget(transform, guardianSearchRadius, this);

        EnemyBase target = positioningTarget;
        if (target == null || target.CurrentHealth <= 0f) return transform.position;

        Vector2 targetPos = target.transform.position;
        Vector2 toPlayer = (Vector2)PlayerTransform.position - targetPos;
        if (toPlayer.sqrMagnitude <= 0.001f) return targetPos;

        Vector2 awayFromPlayer = (-toPlayer).normalized;
        bool targetIsWarden = target is EnemyWarden;
        float sideSign = ((ThreatBridge.EntityId(this) & 1) == 0) ? 1f : -1f;
        float supportAngle = targetIsWarden ? 72f : 58f;
        Vector2 supportDirection = (Quaternion.Euler(0f, 0f, supportAngle * sideSign) * awayFromPlayer).normalized;
        float orbitRadius = targetIsWarden
            ? Mathf.Max(interceptOffset * 2.35f, maxDistanceFromGuardTarget * 0.96f)
            : Mathf.Max(interceptOffset * 1.75f, maxDistanceFromGuardTarget * 0.82f);
        Vector2 interceptPoint = targetPos + supportDirection * orbitRadius;

        if (!EnemyLineOfSightUtility.IsPointNavigable(interceptPoint, 0.28f, transform))
        {
            RangedTacticalDecision decision = RangedTacticalMovementUtility.EvaluatePosition(
                transform, PlayerTransform, transform.position, maxDistanceFromGuardTarget + 0.8f, guardianSearchRadius, 2f, 8, transform);
            if (decision.foundBetterPosition) interceptPoint = decision.moveTarget;
        }
        if (Vector2.Distance(interceptPoint, PlayerTransform.position) < retreatDistance * 1.1f)
            interceptPoint = targetPos + awayFromPlayer * Mathf.Max(interceptOffset * 1.8f, maxDistanceFromGuardTarget * 0.88f);
        return interceptPoint;
    }

    // ───────────────────────── bag tepkileri ─────────────────────────

    /// <summary>Bag kuranin kendisi BIRINCIL hasar aldi: elit coklu bagda pay diger baglilara ikincil hasar olarak gecer.</summary>
    protected override void OnHitResolved(EnemyDamageResult result)
    {
        if (result.isSecondary || suppressEchoCallbacks || !HasMultiLink) return;
        ChainDamageToOtherLinks(null, Mathf.Max(0f, result.appliedHealthDamage) * ActiveEliteProfile.wardenLinkerMultipleLink.chainDamageFraction);
    }

    /// <summary>Bagli bir yoldas BIRINCIL hasar aldi (ikincil hasar zincir baslatmaz: dongu yok).</summary>
    private void HandleAnyDamageResolved(EnemyBase source, EnemyDamageResult result)
    {
        if (source == null || source == this || IsDying || suppressEchoCallbacks || result.isSecondary || result.ignored) return;
        if (!activeLinks.Contains(source)) return;
        float amount = Mathf.Max(0f, result.healthDamageDealt);
        if (amount <= 0f) return;

        if (CurrentTempoTier == TempoManager.TempoTier.T3 && amount >= source.MaxHealth * tempoConfig.t3HeavyHitHealthFraction)
            ApplyEcho(amount * tempoConfig.t3EchoDamageFraction, true);

        if (HasMultiLink)
            ChainDamageToOtherLinks(source, amount * ActiveEliteProfile.wardenLinkerMultipleLink.chainDamageFraction);
    }

    private void HandleLinkedTargetStunned(EnemyBase source, float duration)
    {
        if (CurrentTempoTier != TempoManager.TempoTier.T3 || suppressEchoCallbacks || duration < tempoConfig.t3HeavyStunThreshold) return;
        ApplyEcho(0f, true);
    }

    // Yanki: bag kurana ikincil hasar (tepki tetiklemez) ve kisa sendeleme (hazirligi taahhutten once keser).
    private void ApplyEcho(float damageAmount, bool applyStagger)
    {
        suppressEchoCallbacks = true;
        try
        {
            if (damageAmount > 0f) TakeSecondaryDamage(damageAmount, 0f, null);
            if (applyStagger && !IsDying) Stun(tempoConfig.t3EchoStaggerDuration);
        }
        finally { suppressEchoCallbacks = false; }
    }

    private void ChainDamageToOtherLinks(EnemyBase source, float damageAmount)
    {
        if (damageAmount <= 0f) return;
        suppressEchoCallbacks = true;
        try
        {
            for (int i = 0; i < activeLinks.Count; i++)
            {
                EnemyBase target = activeLinks[i];
                if (target == null || target == source) continue;
                target.TakeSecondaryDamage(damageAmount, 0f, gameObject);
            }
        }
        finally { suppressEchoCallbacks = false; }
    }

    private void SubscribeStun(EnemyBase target)
    {
        if (target == null || stunHandlers.ContainsKey(target)) return;
        System.Action<EnemyBase, float> h = (s, d) => HandleLinkedTargetStunned(s, d);
        stunHandlers[target] = h;
        target.OnStunnedDetailed += h;
    }

    private void ClearLink()
    {
        foreach (var pair in stunHandlers)
            if (pair.Key != null) pair.Key.OnStunnedDetailed -= pair.Value;
        stunHandlers.Clear();
        linkedTarget = null;
        linkEndTime = 0f;
        activeLinks.Clear();
        if (linkVisual != null) linkVisual.SetTarget(null);
        for (int i = 0; i < extraLinkVisuals.Count; i++) extraLinkVisuals[i]?.SetTarget(null);
    }

    private List<EnemyBase> BuildDesiredLinkSet(EnemyBase primaryTarget)
    {
        List<EnemyBase> result = new List<EnemyBase>();
        if (primaryTarget == null) return result;
        result.Add(primaryTarget);
        if (!HasMultiLink) return result;

        EliteWardenLinkerMultipleLinkSettings settings = ActiveEliteProfile.wardenLinkerMultipleLink;
        List<EnemyBase> candidates = new List<EnemyBase>();
        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyBase enemy = enemies[i];
            if (enemy == null || enemy == this || enemy == primaryTarget || enemy.CurrentHealth <= 0f || !enemy.gameObject.activeInHierarchy) continue;
            if (enemy.GetComponent<TemporaryEnemySummon>() != null) continue;
            if (Vector2.Distance(primaryTarget.transform.position, enemy.transform.position) > settings.clusterRadius) continue;
            candidates.Add(enemy);
        }
        candidates.Sort((a, b) =>
        {
            float aScore = EnemySupportUtility.GetGuardianPriorityScore(a) - Vector2.Distance(transform.position, a.transform.position) * 0.08f;
            float bScore = EnemySupportUtility.GetGuardianPriorityScore(b) - Vector2.Distance(transform.position, b.transform.position) * 0.08f;
            return bScore.CompareTo(aScore);
        });
        // Eski davranis: adaylar yettikce eklenir.
        for (int i = 0; i < candidates.Count; i++) if (candidates[i] != null) result.Add(candidates[i]);
        return result;
    }

    private SupportLinkVisual GetOrCreateExtraLinkVisual(int index)
    {
        index = Mathf.Max(0, index);
        while (extraLinkVisuals.Count <= index)
        {
            GameObject child = new GameObject($"ExtraLink_{extraLinkVisuals.Count}");
            child.transform.SetParent(transform, false);
            extraLinkVisuals.Add(child.AddComponent<SupportLinkVisual>());
        }
        return extraLinkVisuals[index];
    }

    private void ApplyDeathStaggerToLinkedTargets()
    {
        if (!HasMultiLink) return;
        float staggerDuration = ActiveEliteProfile.wardenLinkerMultipleLink.deathStaggerDuration;
        for (int i = 0; i < activeLinks.Count; i++)
        {
            EnemyBase target = activeLinks[i];
            if (target == null || target == linkedTarget || target.IsDying) continue;
            target.Stun(staggerDuration);
        }
    }

    protected override void OnDeathAnimationStart()
    {
        base.OnDeathAnimationStart();
        ClearLink();
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }
}
