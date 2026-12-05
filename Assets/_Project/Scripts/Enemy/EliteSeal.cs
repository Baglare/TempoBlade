using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mühürlü elit (Docs/design/yazi-masasi-2.md 3.2 A; kurallar EliteSealRules, sayilar Resources/EliteSealConfig): elit
/// profilinin USTUNE eklenen katman. Elit, oyuncunun en son aldigi Muhurdar armaganinin muhrunu tasir:
///  - Çatlak Saat: hazirliklar 0,2 sn kisa (adil taban altina inmez; EnemyBrain.FairWindupFor kancasi).
///  - Kızıl Örs: oyuncu gardina baski x1,4 (PlayerActionDriver.TryGuardThreat kancasi) ve sarsinti x1,4 (olgu dinleyici).
///  - Yankı Korosu: her ucuncu saldiri 0,5 sn sonra ayni yerde yankiyla tekrar eder (StrikeEcho).
///  - Dipsiz Kuyu: saldiriya hazirlanirken oyuncuyu hafifce kendine ceker (Dash, sendeleme ve kilitte cekmez).
/// Muhur elitin ustunde Muhurdar'in sekliyle (kum saati, ors, uc halka, ic ice daire) ve rengiyle gorunur.
/// Oda kurulurken RoomManager.ApplySpawnPlanElite TryAttachForRoom cagirir; armagan yoksa muhursuz elit gelir.
/// </summary>
[DisallowMultipleComponent]
public sealed class EliteSeal : MonoBehaviour
{
    private static readonly List<EliteSeal> live = new List<EliteSeal>();
    public static IReadOnlyList<EliteSeal> Live => live;

    /// <summary>Olcum ve test: bir elit muhurlendi (olay aninda).</summary>
    public static event Action<EnemyBase, Sealkeeper> OnSealed;
    /// <summary>Kizil Ors muhru oyuncuya ek sarsinti verdi (olay aninda): sahip, guc.</summary>
    public static event Action<EnemyBase, float> OnHeavierJolt;
    /// <summary>Kuyu cekimi uygulandi (kare basina): sahip, metre.</summary>
    public static event Action<EnemyBase, float> OnPulled;

    // Oda basina muhur sayaci (odanin ilk eliti her zaman muhurlu kurali).
    private static int roomKey = int.MinValue;
    private static int sealedInRoom;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        live.Clear();
        OnSealed = null;
        OnHeavierJolt = null;
        OnPulled = null;
        roomKey = int.MinValue;
        sealedInRoom = 0;
        factsHooked = false;
    }

    public Sealkeeper Keeper { get; private set; }
    public EnemyBase Owner { get; private set; }
    public int Attacks { get; private set; }
    public int Echoes { get; private set; }
    public float PulledMeters { get; private set; }

    private static EliteSealRules Rules => EliteSealConfigSO.Rules;

    // ───────────────────────── kurulum ─────────────────────────

    /// <summary>Oda kurulumu: elitse ve kurallar izin veriyorsa muhurler; elit degilse var olan muhru kaldirir.</summary>
    public static EliteSeal TryAttachForRoom(EnemyBase enemy, RoomSO room)
    {
        if (enemy == null) return null;
        if (!enemy.IsElite)
        {
            Remove(enemy);
            return null;
        }
        RunRoomKind kind = room != null ? RunLayout.KindOf((int)room.encounterType, room.isBossRoom) : RunRoomKind.Combat;
        int key = (room != null ? ThreatBridge.EntityId(room) : 0) * 31 + (RunManager.Instance != null ? RunManager.Instance.roomsCleared : 0);
        if (key != roomKey)
        {
            roomKey = key;
            sealedInRoom = 0;
        }
        int pick = Rules.Pick(SealBoonRun.LastKeeper, kind, sealedInRoom, UnityEngine.Random.value);
        if (pick == EliteSealRules.None)
        {
            Remove(enemy);
            return null;
        }
        sealedInRoom++;
        return Attach(enemy, (Sealkeeper)pick);
    }

    /// <summary>Muhru dogrudan takar (test ve senaryo). Var olan muhur degisir.</summary>
    public static EliteSeal Attach(EnemyBase enemy, Sealkeeper keeper)
    {
        if (enemy == null) return null;
        EliteSeal s = enemy.GetComponent<EliteSeal>();
        if (s == null) s = enemy.gameObject.AddComponent<EliteSeal>();
        s.Owner = enemy;
        s.Keeper = keeper;
        s.cadence = new StrikeEchoCadence(Rules.echoEvery);
        s.BuildSigil();
        HookFacts();
        OnSealed?.Invoke(enemy, keeper);
        return s;
    }

    public static void Remove(EnemyBase enemy)
    {
        if (enemy == null) return;
        EliteSeal s = enemy.GetComponent<EliteSeal>();
        if (s != null) Destroy(s);
    }

    public static EliteSeal Of(EnemyBase enemy)
    {
        if (enemy == null) return null;
        for (int i = 0; i < live.Count; i++)
            if (live[i] != null && live[i].Owner == enemy) return live[i];
        return null;
    }

    public static bool Has(EnemyBase enemy, Sealkeeper keeper)
    {
        EliteSeal s = Of(enemy);
        return s != null && s.Keeper == keeper;
    }

    private void OnEnable()
    {
        if (!live.Contains(this)) live.Add(this);
    }

    private void OnDisable()
    {
        live.Remove(this);
    }

    private void OnDestroy()
    {
        live.Remove(this);
        if (sigil != null) Destroy(sigil.gameObject);
    }

    // ───────────────────────── Çatlak Saat ─────────────────────────

    /// <summary>EnemyBrain.FairWindupFor kancasi: Saat muhurlu elitin saldiri hazirligi kisalir (adil taban altina inmez).</summary>
    public static float WindupFor(EnemyBase enemy, AttackDefinition m, float windup)
    {
        if (live.Count == 0 || m == null || !m.IsAttack) return windup;
        if (!Has(enemy, Sealkeeper.Saat)) return windup;
        CombatRulesSO r = CombatRules.Asset;
        float floor = m.IsHeavy ? Mathf.Max(r.minWindup, r.minHeavyWindup) : r.minWindup;
        return EliteSealRules.CutWindup(windup, floor, Rules.windupCut);
    }

    // ───────────────────────── Kızıl Örs ─────────────────────────

    /// <summary>PlayerActionDriver.TryGuardThreat kancasi: Ors muhurlu elitin gard baskisi carpani (yoksa 1).</summary>
    public static float GuardCostScale(EnemyBase attacker)
    {
        if (live.Count == 0 || !Has(attacker, Sealkeeper.Ors)) return 1f;
        return Mathf.Max(1f, Rules.guardCostScale);
    }

    private static bool factsHooked;

    private static void HookFacts()
    {
        if (factsHooked || CombatCore.Facts == null) return;
        CombatCore.Facts.OnFact += OnFact;
        factsHooked = true;
    }

    /// <summary>
    /// Sarsinti x1,4: Ors muhurlu elitin oyuncuya inen, gardda karsilanan ya da gardi kiran darbesinin sarsintisi.
    /// Kamera sarsintisi en gucluyu tutar; ayni anda 1,4 kati istenir (taban: oyuncu vurulma sarsintisi).
    /// </summary>
    private static void OnFact(CombatFact f)
    {
        if (live.Count == 0 || f.enemyId == 0) return;
        bool heavyKind = f.kind == CombatFactKind.DamageTaken || f.kind == CombatFactKind.HeavyDamageTaken
            || f.kind == CombatFactKind.Guarded || f.kind == CombatFactKind.PlayerGuardBroken;
        if (!heavyKind) return;
        for (int i = 0; i < live.Count; i++)
        {
            EliteSeal s = live[i];
            if (s == null || s.Keeper != Sealkeeper.Ors || s.Owner == null) continue;
            if (ThreatBridge.EntityId(s.Owner) != f.enemyId) continue;
            GameFeelSO feel = GameFeel.Asset;
            float baseShake = f.kind == CombatFactKind.Guarded ? feel.hurtShakeBase * 0.6f : feel.hurtShakeBase + feel.hurtShakePerHealthFraction * 0.1f;
            float strength = baseShake * Mathf.Max(1f, Rules.shakeScale);
            ImpactDirector.Jolt(strength, feel.hurtShakeSeconds);
            OnHeavierJolt?.Invoke(s.Owner, strength);
            return;
        }
    }

    // ───────────────────────── Yankı Korosu ─────────────────────────

    private StrikeEchoCadence cadence;
    private AttackDefinition commitMove;
    private Vector2 commitOrigin, commitAim, commitTarget;
    private bool inCommit;

    private void LateUpdate()
    {
        if (Owner == null || Owner.IsDying) return;
        UpdateSigil();
        if (Keeper != Sealkeeper.Koro) return;
        var brain = Owner as EnemyBrain;
        if (brain == null) return;
        EnemyBrainState s = brain.BrainState;
        AttackDefinition m = brain.ActiveMove;
        if (s == EnemyBrainState.Commit && m != null && m.IsAttack)
        {
            if (!inCommit || m != commitMove)
            {
                if (inCommit) StrikeDone();
                inCommit = true;
                commitMove = m;
                PlayerController pc = PlayerRef();
                commitTarget = pc != null ? (Vector2)pc.transform.position : (Vector2)Owner.transform.position;
            }
            commitOrigin = Owner.transform.position;
            commitAim = brain.AimDirection;
        }
        else if (inCommit)
        {
            StrikeDone();
        }
    }

    private void StrikeDone()
    {
        inCommit = false;
        AttackDefinition m = commitMove;
        commitMove = null;
        if (m == null) return;
        Attacks++;
        if (cadence == null || !cadence.Next()) return;
        bool ranged = EnemyMoveLibrary.IsRangedMotion(m.motionIndex);
        var e = new StrikeEcho.EchoStrike
        {
            shape = ranged ? StrikeEcho.Shape.Circle : StrikeEcho.Shape.Sector,
            origin = ranged ? commitTarget : commitOrigin,
            aim = commitAim,
            reach = ranged ? 1.2f : Mathf.Max(0.8f, m.reach),
            arcDegrees = ranged ? 360f : Mathf.Clamp(m.arcDegrees, 30f, 360f),
            damage = Owner.GetEffectiveContactDamage(10f) * Mathf.Max(0.1f, m.damageMultiplier) * Rules.echoDamage,
            parryable = m.parryable,
            motion = (AttackMotion)m.motionIndex,
            color = SealBoonCatalog.KeeperColors[(int)Sealkeeper.Koro],
        };
        if (StrikeEcho.Schedule(Owner, e, Rules.echoDelay) != 0) Echoes++;
    }

    // ───────────────────────── Dipsiz Kuyu ─────────────────────────

    private static PlayerController player;
    private static readonly RaycastHit2D[] castHits = new RaycastHit2D[6];

    private static PlayerController PlayerRef()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        return player;
    }

    private void FixedUpdate()
    {
        if (Keeper != Sealkeeper.Kuyu || Owner == null || Owner.IsDying) return;
        var brain = Owner as EnemyBrain;
        if (brain == null || brain.BrainState != EnemyBrainState.Prepare) return;
        AttackDefinition m = brain.ActiveMove;
        if (m == null || !m.IsAttack) return;
        PlayerController pc = PlayerRef();
        if (pc == null) return;
        var rb = pc.GetComponent<Rigidbody2D>();
        var col = pc.GetComponent<Collider2D>();
        if (rb == null) return;
        Vector2 to = (Vector2)Owner.transform.position - rb.position;
        float d = to.magnitude;
        bool free = !pc.IsExternallyStaggered && !pc.IsMovementLocked && !pc.IsDashInvulnerable && !pc.IsPhaseDash;
        float step = Rules.PullStep(d, free, Time.fixedDeltaTime);
        if (step <= 0f) return;
        Vector2 dir = to / d;
        if (col != null)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(Physics2D.GetLayerCollisionMask(pc.gameObject.layer));
            int n = col.Cast(dir, filter, castHits, step + 0.02f);
            for (int i = 0; i < n; i++)
            {
                if (castHits[i].collider == null || castHits[i].collider.attachedRigidbody == rb) continue;
                if (castHits[i].collider.GetComponentInParent<EnemyBase>() != null) continue;
                step = Mathf.Min(step, Mathf.Max(0f, castHits[i].distance - 0.02f));
            }
        }
        if (step <= 1e-4f) return;
        rb.position += dir * step;
        PulledMeters += step;
        OnPulled?.Invoke(Owner, step);
    }

    // ───────────────────────── isaret ─────────────────────────

    private SpriteRenderer sigil;
    private const float SigilHeight = 2.35f;

    private void BuildSigil()
    {
        if (sigil == null)
        {
            var go = new GameObject("MuhurIsareti");
            go.transform.SetParent(transform, false);
            sigil = go.AddComponent<SpriteRenderer>();
            sigil.sortingOrder = 143;
        }
        sigil.sprite = SealSigils.Keeper(Keeper);
        sigil.color = SealBoonCatalog.KeeperColors[(int)Keeper];
        UpdateSigil();
    }

    private void UpdateSigil()
    {
        if (sigil == null) return;
        Transform t = sigil.transform;
        t.position = transform.position + new Vector3(0f, SigilHeight, 0f);
        // Ebeveyn yon cevirmesi (olcek -x) isareti aynalamasin; hafif nabiz okunurluk icin.
        Vector3 ls = transform.lossyScale;
        float pulse = 0.62f + 0.06f * Mathf.Sin(Time.time * 4f);
        t.localScale = new Vector3(pulse / Mathf.Max(0.01f, Mathf.Abs(ls.x)) * Mathf.Sign(ls.x == 0f ? 1f : ls.x),
            pulse / Mathf.Max(0.01f, Mathf.Abs(ls.y)), 1f);
    }

    /// <summary>Isaretin sprite'i (test: elitin ustunde dogru Muhurdar sekli).</summary>
    public Sprite SigilSprite => sigil != null ? sigil.sprite : null;
}
