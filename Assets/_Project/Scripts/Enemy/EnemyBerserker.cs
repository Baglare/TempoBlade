using UnityEngine;

/// <summary>
/// Vahsi (Berserker) - yeni arketip (F3, belge 10.2). Egitimli (elitte Veteran). Uc darbelik guclu zincir: zincir boyunca
/// sarsilmaz (kisa sendeleme zinciri kesmez; yalniz gard/denge kirilmasi, parry'nin uzun sersemlemesi keser), son darbe
/// agir ve parry'lenmez (carpisilir), ardindan buyuk aciklik. Uzaklasana atilma. Gardi yoktur; dengesi yuksektir.
/// Model: Footman (Enemy_Melee prefab varyanti, "Yeni Arketipleri Kur" menusu). Ozel alan gerektirmez.
/// </summary>
public class EnemyBerserker : EnemyBrain
{
    [Header("Vahsi")]
    [Tooltip("Zincir sirasinda bu sureden kisa sersemlemeler zinciri kesmez.")]
    public float chainArmorThreshold = 0.9f;
    [Tooltip("Zincir sonu acikliginda alinan denge hasari carpani (buyuk aciklik).")]
    public float openingBalanceMultiplier = 1.6f;

    private float openingUntil = -1f;

    protected override EnemyArchetype Archetype => EnemyArchetype.Berserker;

    private bool InChain
    {
        get
        {
            AttackDefinition m = CurrentMove;
            if (m != null && (m.id == "chain1" || m.id == "chain2" || m.id == "chain3" || m.id == "charge")) return BrainState == EnemyBrainState.Prepare || BrainState == EnemyBrainState.Commit || (BrainState == EnemyBrainState.Recover && !string.IsNullOrEmpty(m.followUpId));
            return !string.IsNullOrEmpty(Machine.PendingFollowUpId);
        }
    }

    protected override void Start()
    {
        base.Start();
        deathDelay = ResolveDeathAnimationDelay(0.8f);
    }

    protected override float MoveDamage(AttackDefinition move)
    {
        float baseDamage = enemyData != null ? enemyData.damage : 16f;
        return GetEffectiveDamage(baseDamage) * Mathf.Max(0f, move.damageMultiplier);
    }

    protected override bool AcceptStun(float duration)
    {
        // Parry tepkisi zinciri her zaman keser (parry'lenen darbe surdurulemez).
        if (!IsBreakStunPending && !InParryReaction && InChain && duration < chainArmorThreshold)
            return false;
        return base.AcceptStun(duration);
    }

    protected override void OnMoveRecover(AttackDefinition move)
    {
        if (move.id == "chain3")
        {
            openingUntil = Time.time + move.recovery;
            if (DamagePopupManager.Instance != null)
                DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.6f, "SOLUKLANIYOR", new Color(1f, 0.85f, 0.4f), 5f);
        }
    }

    public override float BalanceDamageMultiplierFor(Vector2 hitDirection) =>
        Time.time < openingUntil ? openingBalanceMultiplier : 1f;

    protected override void OnDeathAnimationStart()
    {
        base.OnDeathAnimationStart();
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }
}
