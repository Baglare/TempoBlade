using UnityEngine;

public static class EnemyDamageUtility
{
    public static EnemyDamageResult ApplyDamage(
        EnemyBase enemy,
        float healthDamage,
        EnemyDamageSource source,
        GameObject instigator = null,
        Vector2 hitDirection = default,
        float stabilityMultiplier = 0.65f,
        bool isFinisher = false,
        bool isParryCounter = false,
        bool isDashAttack = false,
        bool isCritical = false,
        bool isPerfectTiming = false,
        bool breakIsDefenseOutcome = false)
    {
        if (enemy == null)
            return EnemyDamageResult.Ignored(EnemyDamagePayload.FromHealthDamage(healthDamage, instigator), EnemyCombatClass.Normal);

        EnemyDamagePayload payload = new EnemyDamagePayload
        {
            healthDamage = healthDamage,
            stabilityDamage = Mathf.Max(0f, healthDamage) * Mathf.Max(0f, stabilityMultiplier),
            hasExplicitStabilityDamage = true,
            damageSource = source,
            hitDirection = hitDirection,
            instigator = instigator,
            isFinisher = isFinisher,
            isParryCounter = isParryCounter,
            isDashAttack = isDashAttack,
            isCritical = isCritical,
            isPerfectTiming = isPerfectTiming,
            // Yayimci acik: bu yol kirilma olgusunu savunma denetleyicisine birakir (breakFactsByCaller yok); savunma
            // sonucu (Riposte, Golge Atilmasi) ise olgu butce ilerlemesi sayilmaz.
            breakIsDefenseOutcome = breakIsDefenseOutcome
        };

        return enemy.TakeDamage(payload);
    }

}
