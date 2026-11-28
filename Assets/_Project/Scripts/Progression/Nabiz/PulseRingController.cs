using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Nabiz halkasi: isabet eden her saldiri halkayi bir adim ilerletir ve o adimdaki tokeni vurusa uygular.
/// Ikincil hasar PlayerCombat'in saldiri yolundan degil dogrudan EnemyBase.TakeDamage ile gider (halkayi tekrar tetiklemez).
/// </summary>
public class PulseRingController : MonoBehaviour
{
    public const float ConflictMultiplier = 1.5f;

    private const float KivilcimTempo = 4f;
    private const float YarikStabilityRatio = 2.5f;
    private const float PatlamaRatio = 0.5f;
    private const float PatlamaRadius = 1.6f;
    private const float KanatmaRatio = 0.3f;
    private const int KanatmaTicks = 3;
    private const float KanatmaDuration = 1.5f;
    private const float YankiRatio = 0.4f;
    private const float YankiDelay = 0.25f;
    private const float AclikHeal = 2f;

    /// <summary>(yeni head index, ates eden token)</summary>
    public event Action<int, PulseTokenId> OnStep;

    private readonly PulseRing ring = new PulseRing();
    private PlayerCombat combat;
    private bool armed;

    public IReadOnlyList<PulseTokenId> Steps => ring.Steps;
    public int Head => ring.Head;

    public static PulseRingController EnsureFor(GameObject player)
    {
        if (player == null) return null;
        var c = player.GetComponent<PulseRingController>();
        if (c == null) c = player.AddComponent<PulseRingController>();
        return c;
    }

    private void Awake()
    {
        combat = GetComponent<PlayerCombat>();
        LoadFromSave();
    }

    private void OnEnable()
    {
        if (combat == null) combat = GetComponent<PlayerCombat>();
        if (combat == null) return;
        combat.OnAttackStarted += HandleAttackStarted;
        combat.OnAttackHit += HandleAttackHit;
    }

    private void OnDisable()
    {
        if (combat == null) return;
        combat.OnAttackStarted -= HandleAttackStarted;
        combat.OnAttackHit -= HandleAttackHit;
    }

    private void LoadFromSave()
    {
        var steps = new List<PulseTokenId>();
        PulseRingState state = SaveManager.Instance != null && SaveManager.Instance.data != null ? SaveManager.Instance.data.pulseRing : null;
        if (state != null && state.steps != null && state.steps.Count > 0)
        {
            foreach (string s in state.steps)
            {
                PulseTokenId id = PulseTokens.Parse(s);
                if (!IsUnlocked(state, id)) id = PulseTokenId.Es;
                steps.Add(id);
            }
            ring.SetSteps(steps);
        }
        else
        {
            ring.SetSteps(new[] { PulseTokenId.Kivilcim, PulseTokenId.Es, PulseTokenId.Yarik, PulseTokenId.Patlama });
        }
        ring.Reset();
    }

    private static bool IsUnlocked(PulseRingState state, PulseTokenId id)
    {
        if (state == null || state.unlockedTokens == null || state.unlockedTokens.Count == 0) return true; // prototip: hepsi acik
        if (id == PulseTokenId.Es) return true;
        foreach (string s in state.unlockedTokens)
            if (PulseTokens.Parse(s) == id) return true;
        return false;
    }

    /// <summary>Halkayi gunceller, kayda yazar ve kaydeder.</summary>
    public void ApplyStepsAndSave(IList<PulseTokenId> steps)
    {
        ring.SetSteps(steps);
        if (SaveManager.Instance == null) return;
        PulseRingState state = SaveManager.Instance.data.pulseRing;
        if (state == null) state = SaveManager.Instance.data.pulseRing = new PulseRingState();
        if (state.steps == null) state.steps = new List<string>();
        state.steps.Clear();
        for (int i = 0; i < ring.Steps.Count; i++)
            state.steps.Add(ring.Steps[i].ToString());
        SaveManager.Instance.Save();
    }

    private void HandleAttackStarted(PlayerAttackFeedbackData data) => armed = true;

    private void HandleAttackHit(PlayerAttackHitFeedbackData data)
    {
        if (!armed || data.enemy == null || data.healthDamage <= 0f) return;
        armed = false;

        PulseTokenId token = ring.Advance();
        bool conflict = combat != null && combat.IsAccentAttack && token != PulseTokenId.Es;
        float power = conflict ? ConflictMultiplier : 1f;
        ApplyToken(token, data, power);

        if (conflict && DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 2f, "ÇAKIŞMA!", TempoUITheme.Violet, 6f);

        OnStep?.Invoke(ring.Head, token);
    }

    private void ApplyToken(PulseTokenId token, PlayerAttackHitFeedbackData data, float power)
    {
        EnemyBase target = data.enemy;
        float damage = data.healthDamage;
        switch (token)
        {
            case PulseTokenId.Kivilcim:
                if (TempoManager.Instance != null) TempoManager.Instance.AddTempo(KivilcimTempo * power);
                break;

            case PulseTokenId.Yarik:
                target.TakeDamage(new EnemyDamagePayload
                {
                    healthDamage = 0f,
                    stabilityDamage = damage * YarikStabilityRatio * power,
                    hasExplicitStabilityDamage = true,
                    damageSource = EnemyDamageSource.PlayerAttack,
                    hitDirection = data.direction,
                    instigator = gameObject
                });
                break;

            case PulseTokenId.Patlama:
                Explode(target, damage * PatlamaRatio * power, data.direction);
                break;

            case PulseTokenId.Kanatma:
                StartCoroutine(BleedRoutine(target, damage * KanatmaRatio * power));
                break;

            case PulseTokenId.Yanki:
                StartCoroutine(EchoRoutine(target, damage * YankiRatio * power, data.direction));
                break;

            case PulseTokenId.Aclik:
                if (combat != null) combat.Heal(AclikHeal * power);
                break;
        }
    }

    private static void Explode(EnemyBase target, float damage, Vector2 direction)
    {
        Vector2 center = target.transform.position;
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        // Hasar sirasinda liste degisebilir: geriye dogru dolas.
        for (int i = all.Count - 1; i >= 0; i--)
        {
            if (i >= all.Count) continue;
            EnemyBase e = all[i];
            if (e == null || e == target || e.IsDying) continue;
            if (((Vector2)e.transform.position - center).sqrMagnitude > PatlamaRadius * PatlamaRadius) continue;
            e.TakeDamage(damage);
            HitSpray.EmitOnEnemy(e, direction, true, false);
        }
    }

    private static IEnumerator BleedRoutine(EnemyBase enemy, float total)
    {
        float tickDamage = total / KanatmaTicks;
        float interval = KanatmaDuration / KanatmaTicks;
        for (int i = 0; i < KanatmaTicks; i++)
        {
            yield return new WaitForSeconds(interval);
            if (enemy == null || enemy.IsDying) yield break;
            enemy.TakeDamage(tickDamage);
        }
    }

    private static IEnumerator EchoRoutine(EnemyBase enemy, float damage, Vector2 direction)
    {
        yield return new WaitForSeconds(YankiDelay);
        if (enemy == null || enemy.IsDying) yield break;
        enemy.TakeDamage(damage);
        HitSpray.EmitOnEnemy(enemy, direction, false, false);
    }
}
