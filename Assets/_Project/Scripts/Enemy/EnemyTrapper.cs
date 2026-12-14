using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tuzakci - karar motorunda (F3, belge 10.2). Egitimli. Haritada stratejik noktalara gider ve tuzak birakir (sabit durmayi
/// cezalandiran alan kontrolu); uzaklasan oyuncuya karsi tuzak hamlesi agirlik kazanir (AntiRetreat). Tuzak kurmak
/// saldiri degildir (butce tuketmez); tuzagin kendisi kendi uyari suresiyle tetiklenir.
/// Elit Bag Tuzagi (TrapperTetherTrap): iki tuzagi isinla baglar (eski mekanik, artik karar motorunun hamlesi).
/// </summary>
public class EnemyTrapper : EnemyBrain
{
    [System.Serializable]
    public class TrapperTempoConfig
    {
        public TempoTierFloatValue trapSpawnIntervalMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 0.9f, t2 = 0.9f, t3 = 0.8f };
        public float t3SelfRootDuration = 0.3f;
        public TrapRuntimeSettings t3TrapOverrides = new TrapRuntimeSettings
        {
            activationDelayMultiplier = 0.7f,
            speedMultiplierScale = 0.85f,
            slowDurationMultiplier = 1.15f,
            poisonDamageMultiplier = 1.2f,
            indicatorWidthMultiplier = 1.45f,
            indicatorColor = new Color(1f, 0.45f, 0.1f, 0.85f)
        };
    }

    [Header("Trapper - Random Roam")]
    public float moveSpeedModifier = 5f;
    public float roamRadius = 10f;
    private Vector2 targetRoamPos;

    [Header("Trap Spawn")]
    public GameObject trapPrefab;
    public float trapSpawnInterval = 8f;
    public int maxTraps = 5;
    [Tooltip("Mayin cakisma engeli: Yakin mayina bu mesafeden daha yakina kuramazsin")]
    public float minTrapDistance = 2f;

    [Header("Tempo")]
    public TrapperTempoConfig tempoConfig = new TrapperTempoConfig();

    private readonly List<TrapArea> activeTraps = new List<TrapArea>();
    private readonly List<TrapperTetherLink> activeTethers = new List<TrapperTetherLink>();
    private float nextEliteRoamRefreshTime;
    private TrapArea tetherTrapA;
    private TrapArea tetherTrapB;
    private float firstTrapAt;

    protected override EnemyArchetype Archetype => EnemyArchetype.Trapper;
    protected override float DetectRange => 999f; // tuzakci hep alan kurar
    protected override float BaseMoveSpeed => moveSpeedModifier;

    protected override void Start()
    {
        base.Start();
        PickNewRoamPosition();
        firstTrapAt = Time.time + 2f;
        deathDelay = ResolveDeathAnimationDelay(1.0f);
    }

    protected override void OnMovesBuilt(List<AttackDefinition> moves)
    {
        foreach (AttackDefinition m in moves)
        {
            if (m.id != "trap") continue;
            m.cooldown = trapSpawnInterval;
            m.windup = CurrentTempoTier == TempoManager.TempoTier.T3 ? Mathf.Max(m.windup, tempoConfig.t3SelfRootDuration) : 0.15f;
        }

        if (HasEliteMechanic(EliteMechanicType.TrapperTetherTrap) && ActiveEliteProfile != null && ActiveEliteProfile.trapperTetherTrap != null)
        {
            EliteTrapperTetherSettings s = ActiveEliteProfile.trapperTetherTrap;
            moves.Add(new AttackDefinition
            {
                id = "tether", motionIndex = EnemyMoveLibrary.MotionCast, tags = AttackTag.NonAttack | AttackTag.AntiRetreat,
                windup = Mathf.Max(0.1f, s.linkWindup), active = 0.1f, recovery = 0.2f, commitAt01 = 0.5f, minRange = 0f, maxRange = 999f,
                cooldown = Mathf.Max(1.25f, s.tetherCooldown), threatCost = 0, baseWeight = 2f, parryable = false, clashable = false,
                dodgeable = false, trackSeconds = 0f
            });
        }
    }

    protected override float ExtraCooldownScale => tempoConfig.trapSpawnIntervalMultiplier.Evaluate(CurrentTempoTier);

    protected override bool CanUseMove(AttackDefinition move, float now)
    {
        if (move.id == "trap")
            return trapPrefab != null && now >= firstTrapAt && activeTraps.Count < maxTraps && !IsTrapTooCloseToExisting(transform.position);
        if (move.id == "tether")
        {
            EliteTrapperTetherSettings s = ActiveEliteProfile != null ? ActiveEliteProfile.trapperTetherTrap : null;
            if (s == null || activeTraps.Count < 2) return false;
            if (!TryFindBestTetherPair(GetEffectiveTetherSearchRange(s), out tetherTrapA, out tetherTrapB)) return false;
            return Vector2.Distance(transform.position, GetPreferredTetherCastPoint(tetherTrapA, tetherTrapB)) <= 0.8f;
        }
        return true;
    }

    protected override void Update()
    {
        activeTraps.RemoveAll(t => t == null);
        activeTethers.RemoveAll(t => t == null);
        base.Update();
    }

    protected override void OnMovePrepare(AttackDefinition move, float windup)
    {
        progress.Reset(); // hamle suresi ilerleme penceresine sayilmasin
        if (move.id == "tether") EmitCombatAction(EnemyCombatActionType.Skill);
    }

    protected override void ExecuteCommit(AttackDefinition move)
    {
        if (move.id == "trap")
        {
            GameObject spawned = Instantiate(trapPrefab, transform.position, Quaternion.identity);
            TrapArea trap = spawned.GetComponent<TrapArea>();
            if (trap != null)
            {
                if (CurrentTempoTier == TempoManager.TempoTier.T3)
                    trap.ApplyRuntimeSettings(tempoConfig.t3TrapOverrides);
                activeTraps.Add(trap);
            }
            return;
        }
        if (move.id == "tether")
        {
            EliteTrapperTetherSettings s = ActiveEliteProfile != null ? ActiveEliteProfile.trapperTetherTrap : null;
            if (s == null || tetherTrapA == null || tetherTrapB == null) return;
            GameObject tetherObject = new GameObject("TrapperTetherLink");
            TrapperTetherLink tether = tetherObject.AddComponent<TrapperTetherLink>();
            tether.Configure(tetherTrapA, tetherTrapB, s, this);
            activeTethers.Add(tether);
        }
    }

    // ───────────────────────── stratejik dolasma (eski) ─────────────────────────

    protected override void TickPositioning(float now, float dist, bool refused)
    {
        targetRoamPos = GetStrategicMoveTarget();
        Vector2 currentPosition = transform.position;
        // M/K (M03): hedefe yol sabit engel (duvar, dekor, yarik) ile kesiliyorsa yeni hedef. Eski denetim (HasLineOfSight)
        // yarigi gormuyordu (ProjectilePassThrough) ve govdeleri engel sayip her kare yeni hedef sectiriyordu.
        if (!EnemyLineOfSightUtility.HasSolidLineOfSight(currentPosition, targetRoamPos, null, transform))
            targetRoamPos = GetStrategicMoveTarget(true);

        float speed = GetEffectiveMoveSpeed(moveSpeedModifier);
        if (Vector2.Distance(transform.position, targetRoamPos) < 0.5f)
        {
            if (!HasEliteMechanic(EliteMechanicType.TrapperTetherTrap))
                PickNewRoamPosition();
            Motor.Stop();
            progress.Reset();
        }
        else
        {
            Motor.MoveTo(targetRoamPos, speed, 0.4f);
            UpdateFacing(targetRoamPos.x);
        }

        // M/K (M03): takilma bekcisi hedefe ILERLEMEYI olcer. Eski olcu (kare basina 0,02 birimden az kipirdama) govde engel
        // ya da yarik kenarinda saga sola salinirken hic tetiklenmiyordu: Tuzakci erisilmez hedefin onunde, kendi kurdugu
        // tuzagin ustunde dolasip kaliyordu.
        Vector2 at = transform.position;
        if (progress.Tick(targetRoamPos.x, targetRoamPos.y, Vector2.Distance(at, targetRoamPos), now))
        {
            Stuck++;
            targetRoamPos = GetStrategicMoveTarget(true);
        }
    }

    private Vector2 GetStrategicMoveTarget(bool forceRefresh = false)
    {
        if (!HasEliteMechanic(EliteMechanicType.TrapperTetherTrap) || ActiveEliteProfile == null)
        {
            if (forceRefresh) PickNewRoamPosition();
            return targetRoamPos;
        }

        EliteTrapperTetherSettings settings = ActiveEliteProfile.trapperTetherTrap;
        float tetherRange = GetEffectiveTetherSearchRange(settings);
        bool hasTetherOpportunity = activeTraps.Count >= 2 && TryFindBestTetherPair(tetherRange, out tetherTrapA, out tetherTrapB);
        if (hasTetherOpportunity && Machine.OffCooldown("tether", Time.time))
            return GetPreferredTetherCastPoint(tetherTrapA, tetherTrapB);

        if (forceRefresh || Time.time >= nextEliteRoamRefreshTime || Vector2.Distance(transform.position, targetRoamPos) < 0.45f)
        {
            PickEliteRoamPosition(hasTetherOpportunity);
            nextEliteRoamRefreshTime = Time.time + 0.85f + Roll01() * 0.5f;
        }
        return targetRoamPos;
    }

    private bool TryFindBestTetherPair(float searchRadius, out TrapArea trapA, out TrapArea trapB)
    {
        trapA = null;
        trapB = null;
        float bestScore = float.MinValue;
        for (int i = 0; i < activeTraps.Count; i++)
        {
            TrapArea first = activeTraps[i];
            if (first == null) continue;
            for (int j = i + 1; j < activeTraps.Count; j++)
            {
                TrapArea second = activeTraps[j];
                if (second == null || HasExistingTether(first, second)) continue;
                float distance = Vector2.Distance(first.transform.position, second.transform.position);
                if (distance > searchRadius) continue;
                Vector2 midpoint = ((Vector2)first.transform.position + (Vector2)second.transform.position) * 0.5f;
                float score = -Mathf.Abs(distance - searchRadius * 0.75f) - Vector2.Distance(transform.position, midpoint) * 0.2f;
                if (PlayerTransform != null) score -= Vector2.Distance(PlayerTransform.position, midpoint) * 0.08f;
                if (score <= bestScore) continue;
                bestScore = score;
                trapA = first;
                trapB = second;
            }
        }
        return trapA != null && trapB != null;
    }

    private void PickNewRoamPosition()
    {
        // M/K (M03): aday, govdenin gercekten yuruyebilecegi bir nokta olmali. Eski denetim tek Physics2D.Raycast'in ILK
        // carpisini okuyordu: Tuzakci kendi tuzaginin tetik dairesinin (yaricap 1,5) icindeyken ilk carpan tuzakti (tetik)
        // ve aday duvar/yarik arkasinda bile kabul ediliyordu. Simdi: sabit engelsiz govde yolu, durulabilir nokta ve yarik
        // kenar bandinin disi.
        if (Time.time < nextRoamPickAt) return; // sikismis: her kare 23 aday yoklamasin
        Vector2 from = transform.position;
        for (int i = 0; i < 15; i++)
        {
            float a = Roll01() * Mathf.PI * 2f;
            Vector2 randomDir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float randomDist = 2f + Roll01() * Mathf.Max(0f, roamRadius - 2f);
            Vector2 candidate = from + randomDir * randomDist;
            if (!IsRoamable(from, candidate)) continue;
            targetRoamPos = candidate;
            progress.Reset();
            return;
        }
        // Uygun aday yok: kisa, yine denetimli bir adim; o da yoksa yerinde (bekci sonra yeniden dener).
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 0.25f + Roll01() * 0.4f;
            Vector2 candidate = from + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.5f;
            if (!IsRoamable(from, candidate)) continue;
            targetRoamPos = candidate;
            progress.Reset();
            return;
        }
        targetRoamPos = from;
        progress.Reset();
        nextRoamPickAt = Time.time + 0.5f;
    }

    private float nextRoamPickAt;

    /// <summary>Dolasma hedefi: yol ve nokta sabit engelsiz (govde yaricapi), yarik kenarindan cekinen icin kenar bandinin disi.</summary>
    private bool IsRoamable(Vector2 from, Vector2 candidate)
    {
        if (HeedsRiftEdge && EnemyFieldPoints.HazardEdge(candidate, out _) < RiftAwareness.CautionBand) return false;
        if (!EnemyLineOfSightUtility.IsClearOfFixedObstacles(candidate, RoamClearance, transform)) return false;
        return EnemyLineOfSightUtility.HasClearBodyPath(from, candidate, RoamBodyRadius, transform);
    }

    private const float RoamClearance = 0.6f;
    private const float RoamBodyRadius = 0.3f;
    private readonly GoalProgressWatch progress = new GoalProgressWatch { Window = 1.2f, MinProgress = 0.35f };
    /// <summary>Olcum (MKDusman): bekcinin "hedefe ilerlemiyor" deyip yeni hedef sectirdigi sayi.</summary>
    public int Stuck { get; private set; }
    /// <summary>Olcum: su anki dolasma hedefi.</summary>
    public Vector2 RoamTarget => targetRoamPos;

    private void PickEliteRoamPosition(bool tetherOpportunityAvailable)
    {
        Vector2 anchor = tetherOpportunityAvailable ? GetTrapAnchorPoint() : (Vector2)transform.position;
        Vector2 best = anchor;
        float bestScore = float.MinValue;
        for (int i = 0; i < 16; i++)
        {
            Vector2 dir = Quaternion.Euler(0f, 0f, i * 45f + (Roll01() * 28f - 14f)) * Vector2.right;
            float distance = tetherOpportunityAvailable ? 1.8f + Roll01() * 2.4f : 2.6f + Roll01() * 3.2f;
            Vector2 candidate = anchor + dir.normalized * distance;
            if (!EnemyLineOfSightUtility.IsPointNavigable(candidate, 0.3f, transform)) continue;
            if (!IsRoamable(transform.position, candidate)) continue; // M/K (M03): yarik ve govde yolu

            float score = Roll01() * 0.7f - 0.35f;
            score -= EnemyLineOfSightUtility.GetObstacleDensity(candidate, 0.7f, transform) * 3.2f;
            if (PlayerTransform != null)
            {
                float playerDistance = Vector2.Distance(candidate, PlayerTransform.position);
                if (playerDistance < 3.6f) score -= (3.6f - playerDistance) * 2.4f;
                if (playerDistance > 8.5f) score -= (playerDistance - 8.5f) * 0.35f;
                Vector2 toPlayer = ((Vector2)PlayerTransform.position - (Vector2)transform.position).normalized;
                if (toPlayer.sqrMagnitude > 0.001f)
                {
                    Vector2 moveDir = (candidate - (Vector2)transform.position).normalized;
                    score -= Mathf.Max(0f, Vector2.Dot(moveDir, toPlayer)) * 1.2f;
                }
            }
            if (tetherOpportunityAvailable) score -= Vector2.Distance(candidate, anchor) * 0.08f;
            if (score > bestScore) { bestScore = score; best = candidate; }
        }
        targetRoamPos = best;
    }

    private float GetEffectiveTetherSearchRange(EliteTrapperTetherSettings settings)
    {
        float configuredRange = settings != null ? settings.tetherSearchRadius : 6f;
        return Mathf.Max(configuredRange, Mathf.Min(roamRadius + 1.5f, 12f), 9f);
    }

    private Vector2 GetPreferredTetherCastPoint(TrapArea trapA, TrapArea trapB)
    {
        Vector2 firstPosition = trapA.transform.position;
        Vector2 secondPosition = trapB.transform.position;
        Vector2 primary = Vector2.Distance(transform.position, firstPosition) <= Vector2.Distance(transform.position, secondPosition) ? firstPosition : secondPosition;
        Vector2 secondary = primary == firstPosition ? secondPosition : firstPosition;
        if (EnemyLineOfSightUtility.IsPointNavigable(primary, 0.3f, transform)) return primary;
        if (EnemyLineOfSightUtility.IsPointNavigable(secondary, 0.3f, transform)) return secondary;
        return primary;
    }

    private bool HasExistingTether(TrapArea first, TrapArea second)
    {
        for (int i = 0; i < activeTethers.Count; i++)
            if (activeTethers[i] != null && activeTethers[i].Connects(first, second))
                return true;
        return false;
    }

    private Vector2 GetTrapAnchorPoint()
    {
        Vector2 sum = Vector2.zero;
        int count = 0;
        for (int i = 0; i < activeTraps.Count; i++)
        {
            if (activeTraps[i] == null) continue;
            sum += (Vector2)activeTraps[i].transform.position;
            count++;
        }
        return count > 0 ? sum / count : (Vector2)transform.position;
    }

    private bool IsTrapTooCloseToExisting(Vector2 spawnPosition)
    {
        foreach (TrapArea trap in activeTraps)
            if (trap != null && Vector2.Distance(spawnPosition, trap.transform.position) < minTrapDistance)
                return true;
        return false;
    }

    protected override void OnDeathAnimationStart()
    {
        base.OnDeathAnimationStart();
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }
}
