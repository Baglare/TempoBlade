using UnityEngine;

public struct EnemyPlayerHitResult
{
    public bool isPlayer;
    public bool parried;
    public bool dodged;
    public bool damaged;
    public PlayerController playerController;
}

public static class EnemyPlayerHitUtility
{
    /// <param name="unparryable">Agir (kizil uyarili) saldiri: parry'lenemez; yalnizca kacilir ya da carpisilir.</param>
    public static EnemyPlayerHitResult ApplyMeleeHit(EnemyBase attacker, Collider2D hit, Vector2 strikeOrigin, float damage, bool unparryable = false)
    {
        EnemyPlayerHitResult result = new EnemyPlayerHitResult();
        if (hit == null || !hit.CompareTag("Player"))
            return result;
        // Olum animasyonundaki dusman vuramaz (geride kalan savurus/temas yuzunden "yok yere" hasar olmasin).
        if (attacker != null && attacker.IsDying)
            return result;
        result.isPlayer = true;

        // Az once kilic carpismasi yasanan dusmanin vurusu hasar vermez (carpisma = kimse hasar almaz).
        if (BladeClash.IsProtectedFrom(attacker))
            return result;

        // Carpisma durusu (zincir) acikken gelen vurus da carpisilir; pencere biraz uzar.
        if (BladeClash.TryChainClash(attacker, hit.gameObject))
        {
            result.parried = true; // cagiranlar icin "saldiri durduruldu" (savurus biter, tepki akislari calisir)
            return result;
        }
        GameObject attackerObject = attacker != null ? attacker.gameObject : null;

        ParrySystem parry = hit.GetComponent<ParrySystem>();
        if (!unparryable && parry != null && parry.TryBlockMelee(strikeOrigin, attackerObject))
        {
            result.parried = true;
            return result;
        }

        PlayerController playerController = hit.GetComponent<PlayerController>();
        result.playerController = playerController;
        if (playerController != null && playerController.IsInvulnerable)
        {
            result.dodged = true;
            hit.GetComponent<DashPerkController>()?.NotifyMeleeDodged(attacker);
            return result;
        }

        IDamageable damageable = hit.GetComponent<IDamageable>();
        if (damageable != null)
        {
            damageable.TakeDamage(damage);
            result.damaged = true;
        }

        return result;
    }
}
