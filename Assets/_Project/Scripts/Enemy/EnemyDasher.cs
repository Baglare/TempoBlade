using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kacan atici - karar motorunda (Assassin ailesi, belge 10.2). Egitimli, elitte Veteran.
///  - Konum: tercih mesafesinde yan yan dolasir; yaklasana geri cekilir, uzaklasana yarim hizla yaklasir.
///  - Atis (shot): kisa telegrafli mermi; nisan yalniz hazirligin basinda sinirli donusle izler, sonra donuk. Uzak atis
///    sira beklemez ama butceyi tuketir.
///  - Yan atilma (side_dash): saldiri olmayan yeniden konumlanma (maliyet 0). T0'da yalniz elit. T2+ hafif sahte yon, T3'te
///    ikinci atilma ve uzaga atildiysa ceza penceresi (yavas, kacinmasiz): okunabilir aciklik.
///  - Kacinma (evade): eski "%45 olasilikla hasari yut" zari kaldirildi. Oyuncunun saldirisi GORUNUR BICIMDE HAZIRLIKTA
///    iken (henuz inmemis) secilen, bekleme sureli, gercek bir atilma; kendi saldirisinin ortasinda asla. Hasari yutmaz:
///    atilma vurusun yayindan cikamazsa vurus isabet eder.
///  - Elit Sahte Cikis: cikis atilmasi -> telegrafli hamle (snap, kendi uyari/taahhut penceresi) -> parry'lenmediyse kacis
///    atilmasi ve kontrol atisi. Parry'lenen hamle Dasher'i sersemletir ve kacinmasini kapatir.
/// </summary>
public class EnemyDasher : EnemyBrain
{
    [System.Serializable]
    public class DasherTempoConfig
    {
        [Tooltip("Kacinma hamlesinin secilme agirligi carpani (yuksek tempoda daha az kacar).")]
        public TempoTierFloatValue reactiveDodgeChanceMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 0.9f, t2 = 0.7f, t3 = 0.5f };
        public TempoTierFloatValue proactiveDashCooldownMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 0.85f, t2 = 0.72f, t3 = 0.6f };
        public TempoTierFloatValue aggressionRangeMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1f, t2 = 0.88f, t3 = 0.82f };
        public float t2FeintChance = 0.4f;
        public float t3DoubleDashChance = 0.35f;
        public float t3PunishWindowDuration = 0.9f;
        public float proactiveDashBaseCooldown = 2.6f;
        public float feintTowardBias = 0.35f;
    }

    [Header("Dasher Settings")]
    public GameObject projectilePrefab;
    public Transform firePoint;
    public float preferredRange = 7f;
    public float minRange = 4f;
    public float fireRate = 1.2f;

    [Header("Kacinma (gozlenebilir atilma)")]
    [Tooltip("Kacinma hamlesinin secilme agirligi (eskiden hasari yutma olasiligi). Zar yok: oyuncunun saldirisi hazirliktayken secilir.")]
    [Range(0f, 1f)] public float dodgeChance = 0.45f;
    public float dodgeSpeed = 18f;
    public float dodgeDuration = 0.28f;
    [Tooltip("Kacinma hamlesinin bekleme suresi (sn). Elitte x0.6.")]
    public float evadeCooldown = 2.4f;

    [Header("Tempo")]
    public DasherTempoConfig tempoConfig = new DasherTempoConfig();

    [Header("Animation")]
    [SerializeField] private float deathAnimDuration = 0.8f;

    private float punishWindowEndTime;
    private float evadeSuppressedUntil;
    private string queuedMove;
    private float queuedUntil;
    private Vector2 dashDir = Vector2.right;
    private float dashDistance;
    private float dashStartDistance;
    private Vector2 escapePoint;
    private int strafeSign = 1;

    protected override EnemyArchetype Archetype => EnemyArchetype.Dasher;
    protected override bool BudgetExemptFor(AttackDefinition move) => EnemyMoveLibrary.IsRangedMotion(move.motionIndex);
    protected override float ProjectileSpeedFor(AttackDefinition move) => PrefabProjectileSpeed(projectilePrefab);
    protected override float DetectRange => Mathf.Max(preferredRange * 1.5f, enemyData != null ? enemyData.detectionRange : 8f);
    protected override float PreferredRange => preferredRange;
    protected override float BaseMoveSpeed => (enemyData != null ? enemyData.moveSpeed : 7f) * (IsPunishWindowActive ? 0.55f : 1f);

    private bool HasFalseExit => HasEliteMechanic(EliteMechanicType.DasherFalseExit) && ActiveEliteProfile != null && ActiveEliteProfile.dasherFalseExit != null;
    private bool IsPunishWindowActive => Time.time < punishWindowEndTime;

    protected override void Start()
    {
        base.Start();
        deathDelay = ResolveDeathAnimationDelay(deathAnimDuration);
        strafeSign = (ThreatBridge.EntityId(this) & 1) == 0 ? 1 : -1;
    }

    protected override void OnMovesBuilt(List<AttackDefinition> moves)
    {
        float dashLen = dodgeSpeed * dodgeDuration;
        bool elite = HasFalseExit;
        foreach (AttackDefinition m in moves)
        {
            switch (m.id)
            {
                case "shot":
                    m.minRange = minRange * 0.5f;
                    m.maxRange = preferredRange * 1.4f;
                    m.cooldown = fireRate;
                    break;
                case "side_dash":
                    m.minRange = minRange * 0.7f;
                    m.maxRange = preferredRange * (elite ? 1.3f : 1.15f);
                    m.cooldown = tempoConfig.proactiveDashBaseCooldown * (elite ? 0.6f : 1f);
                    m.active = dodgeDuration; m.lungeDistance = dashLen;
                    break;
                case "side_dash2":
                    m.active = dodgeDuration; m.lungeDistance = dashLen;
                    break;
                case "evade":
                    m.cooldown = evadeCooldown * (elite ? 0.6f : 1f);
                    m.active = dodgeDuration; m.lungeDistance = dashLen;
                    break;
            }
        }
        if (elite)
        {
            EliteDasherFalseExitSettings s = ActiveEliteProfile.dasherFalseExit;
            List<AttackDefinition> fe = EnemyMoveLibrary.DasherFalseExit(s.snapDashDuration + 0.08f, s.firstDashDuration + 0.12f, s.thirdDashDuration + 0.18f);
            foreach (AttackDefinition m in fe)
            {
                if (m.id == "false_exit") m.maxRange = preferredRange * 1.1f;
                if (m.id == "snap") { m.damageMultiplier = s.snapHitDamageMultiplier; m.playerStagger = s.snapHitStagger; }
            }
            moves.AddRange(fe);
        }
        RefreshEvadeWeight(moves.Find(x => x.id == "evade"));
    }

    protected override void OnTempoTierChanged(TempoManager.TempoTier tier)
    {
        base.OnTempoTierChanged(tier);
        RefreshEvadeWeight(FindMove("evade"));
    }

    // Kacinma agirligi: eski olasilik tablosunun karsiligi (zar yerine puan; elit en az eski %52 tabani).
    private void RefreshEvadeWeight(AttackDefinition m)
    {
        if (m == null) return;
        float chance = HasFalseExit ? Mathf.Max(dodgeChance, 0.52f) : dodgeChance;
        m.baseWeight = (1f + chance * 4f) * tempoConfig.reactiveDodgeChanceMultiplier.Evaluate(CurrentTempoTier);
    }

    protected override bool CanUseMove(AttackDefinition move, float now)
    {
        float dist = PlayerTransform != null ? Vector2.Distance(transform.position, PlayerTransform.position) : 99f;
        switch (move.id)
        {
            case "side_dash":
                return !IsPunishWindowActive && (CurrentTempoTier != TempoManager.TempoTier.T0 || HasFalseExit);
            case "evade":
                return now >= evadeSuppressedUntil && EnemyReactionRules.EvadeAllowed(true, PlayerAttackInWindup(), dist, move.maxRange, IsPunishWindowActive);
            case "false_exit":
                return HasFalseExit && !IsPunishWindowActive;
            default:
                return true;
        }
    }

    /// <summary>Oyuncunun saldirisi hazirlikta mi (gozlenebilir: vurus henuz inmedi). Girdi okumaz.</summary>
    private static bool PlayerAttackInWindup()
    {
        return CombatCore.Actions != null && CombatCore.Actions.PhaseOf(ActionKind.Attack, CombatCore.Now) == ActionPhase.Windup;
    }

    protected override AttackDefinition ForcedNextMove(float now)
    {
        if (string.IsNullOrEmpty(queuedMove)) return null;
        if (now > queuedUntil) { queuedMove = null; return null; }
        return FindMove(queuedMove);
    }

    private void Queue(string id)
    {
        queuedMove = id;
        queuedUntil = Time.time + 1f;
    }

    protected override float MoveDamage(AttackDefinition move)
    {
        return GetEffectiveDamageFromData(10f) * Mathf.Max(0f, move.damageMultiplier);
    }

    // ───────────────────────── hamleler ─────────────────────────

    protected override void OnMovePrepare(AttackDefinition move, float windup)
    {
        if (move.id == queuedMove) queuedMove = null;
        Vector2 self = transform.position;
        Vector2 pp = PlayerTransform != null ? (Vector2)PlayerTransform.position : self + Vector2.right;
        Vector2 toPlayer = (pp - self).sqrMagnitude > 0.0001f ? (pp - self).normalized : Vector2.right;
        Vector2 lateral = new Vector2(-toPlayer.y, toPlayer.x) * (Roll01() < 0.5f ? -1f : 1f);
        dashStartDistance = Vector2.Distance(self, pp);
        dashDistance = move.lungeDistance;

        switch (move.id)
        {
            case "side_dash":
                // Bekleme tempo tablosuyla kisalir (uyari degil). Yon hazirlikta secilir ve sonra degismez.
                move.cooldown = tempoConfig.proactiveDashBaseCooldown * tempoConfig.proactiveDashCooldownMultiplier.Evaluate(CurrentTempoTier) * (HasFalseExit ? 0.6f : 1f);
                dashDir = lateral;
                if (CurrentTempoTier >= TempoManager.TempoTier.T2)
                {
                    bool feint = Roll01() < tempoConfig.t2FeintChance;
                    dashDir = (lateral + toPlayer * (feint ? tempoConfig.feintTowardBias : 0.18f)).normalized;
                }
                EmitCombatAction(EnemyCombatActionType.Dash);
                break;
            case "side_dash2":
                dashDir = (new Vector2(-dashDir.y, dashDir.x) + toPlayer * 0.22f).normalized;
                EmitCombatAction(EnemyCombatActionType.Dash);
                break;
            case "evade":
                dashDir = (-toPlayer + lateral * 0.6f).normalized;
                EmitCombatAction(EnemyCombatActionType.Dash);
                if (DamagePopupManager.Instance != null)
                    DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.2f, "SIYRILDI!", new Color(0.4f, 0.9f, 1f), 5f);
                break;
            case "false_exit":
            {
                EliteDasherFalseExitSettings s = ActiveEliteProfile.dasherFalseExit;
                Vector2 fromPlayer = -toPlayer;
                float exitOffset = Roll01() < 0.5f ? -s.falseExitArcDegrees * 0.5f : s.falseExitArcDegrees * 0.5f;
                Vector2 exitDir = Quaternion.Euler(0f, 0f, exitOffset) * fromPlayer;
                float orbitRadius = Mathf.Max(s.firstDashDistance + 6.8f, dashStartDistance + 6f);
                Vector2 exitPoint = pp + exitDir * orbitRadius;
                dashDir = (exitPoint - self).normalized;
                dashDistance = Mathf.Min(Vector2.Distance(self, exitPoint), dodgeSpeed * 1.25f * move.active);
                EmitCombatAction(EnemyCombatActionType.Dash);
                break;
            }
            case "false_exit_escape":
            {
                EliteDasherFalseExitSettings s = ActiveEliteProfile.dasherFalseExit;
                float retreat = Mathf.Max(s.thirdDashDistance + 7.2f, preferredRange * 2f);
                if (!RangedTacticalMovementUtility.TryFindEscapePoint(transform, pp, retreat, s.thirdDashSectorDegrees, 12, transform, out escapePoint))
                    escapePoint = self - toPlayer * retreat;
                dashDir = (escapePoint - self).normalized;
                dashDistance = Mathf.Min(Vector2.Distance(self, escapePoint), dodgeSpeed * 1.3f * move.active);
                break;
            }
        }
    }

    protected override Vector2 CommitLungeDirection(AttackDefinition move) => move.IsAttack ? Aim : dashDir;

    protected override float CommitLungeDistance(AttackDefinition move)
    {
        if (move.id == "snap" && HasFalseExit && PlayerTransform != null)
        {
            // Taahhut ani: oyuncunun 1.2 birim otesine, en cok eski hamle hiziyla (sonra degismez).
            EliteDasherFalseExitSettings s = ActiveEliteProfile.dasherFalseExit;
            float d = Vector2.Distance(transform.position, PlayerTransform.position) + 1.2f;
            return Mathf.Min(d, s.snapDashSpeed * 1.35f * move.active);
        }
        return move.IsAttack ? move.lungeDistance : dashDistance;
    }

    protected override void ExecuteCommit(AttackDefinition move)
    {
        if (move.id == "shot")
        {
            FireProjectile(Aim);
            return;
        }
        if (move.id == "false_exit_shot")
        {
            FireProjectile(Aim); // kendi hazirliginda izlenip taahhutte donan nisan
            return;
        }
        if (move.id == "false_exit_escape") return; // yalniz kacis hareketi (atis ayri adim)
        base.ExecuteCommit(move); // snap: savurus atilmayla birlikte
    }

    protected override void OnSwingResult(AttackDefinition move, EnemyPlayerHitResult result)
    {
        if (move.id == "snap" && HasFalseExit)
        {
            EliteDasherFalseExitSettings s = ActiveEliteProfile.dasherFalseExit;
            if (result.parried && !BladeClash.IsProtectedFrom(this))
            {
                evadeSuppressedUntil = Time.time + s.exposedDuration;
                Stun(s.snapParryStun);
                return;
            }
            if (result.damaged && result.playerController != null && PlayerTransform != null)
                result.playerController.ApplyExternalStagger(s.snapHitStagger, ((Vector2)PlayerTransform.position - (Vector2)transform.position).normalized * 5f);
            return;
        }
        base.OnSwingResult(move, result);
    }

    protected override void OnMoveFinished(AttackDefinition move)
    {
        bool t3 = CurrentTempoTier == TempoManager.TempoTier.T3;
        switch (move.id)
        {
            case "side_dash":
                if (t3 && Roll01() < tempoConfig.t3DoubleDashChance) { Queue("side_dash2"); break; }
                if (t3 && dashStartDistance > preferredRange * 1.15f) EnterPunishWindow();
                break;
            case "side_dash2":
                if (t3) EnterPunishWindow();
                break;
            case "false_exit":
                Queue("snap");
                break;
            case "snap":
                Queue("false_exit_escape");
                break;
            case "false_exit_escape":
                if (PlayerTransform != null && HasFalseExit && Vector2.Distance(transform.position, PlayerTransform.position) > preferredRange * 0.85f)
                {
                    EliteDasherFalseExitSettings s = ActiveEliteProfile.dasherFalseExit;
                    evadeSuppressedUntil = Time.time + s.exposedDuration;
                    if (PlayerCbt != null) PlayerCbt.GrantExternalCounterBonus(s.externalCounterBonus, CounterFeedbackSource.Dash);
                }
                Queue("false_exit_shot"); // bitiris atisi: zorunlu adim ama uyari, butce ve taahhut kurallariyla
                break;
        }
    }

    protected override void OnMoveInterrupted(AttackDefinition move, bool feint)
    {
        queuedMove = null; // kesilen zincir devam etmez
    }

    // ───────────────────────── konumlanma ─────────────────────────

    protected override void TickPositioning(float now, float dist, bool refused)
    {
        if (PlayerTransform == null) { Motor.Stop(); return; }
        float speed = GetEffectiveMoveSpeed(BaseMoveSpeed);
        float aggressiveMin = minRange * tempoConfig.aggressionRangeMultiplier.Evaluate(CurrentTempoTier);
        Vector2 away = ((Vector2)transform.position - (Vector2)PlayerTransform.position).normalized;
        if (dist < aggressiveMin) Motor.MoveDirection(away, speed);
        else if (dist > preferredRange * 1.3f) Motor.MoveDirection(-away, speed * 0.5f);
        else Motor.MoveDirection(new Vector2(-away.y, away.x) * strafeSign, speed * 0.75f);
    }

    private void EnterPunishWindow()
    {
        punishWindowEndTime = Time.time + tempoConfig.t3PunishWindowDuration;
        evadeSuppressedUntil = Mathf.Max(evadeSuppressedUntil, punishWindowEndTime);
    }

    private void FireProjectile(Vector2 direction)
    {
        if (projectilePrefab == null || firePoint == null || direction.sqrMagnitude < 0.0001f) return;
        GameObject projObj = Instantiate(projectilePrefab, firePoint.position, Quaternion.identity);
        Projectile proj = projObj.GetComponent<Projectile>();
        if (proj == null) return;
        proj.owner = gameObject;
        proj.damage = GetEffectiveDamageFromData(proj.damage);
        proj.Launch(direction.normalized);
    }

    protected override void OnDeathAnimationStart()
    {
        base.OnDeathAnimationStart();
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, preferredRange);
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(transform.position, minRange);
    }
}
