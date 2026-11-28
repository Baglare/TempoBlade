using UnityEngine;

/// <summary>Saldiri sirasi turu: yakin dovus (govdeye gelen) ve uzak (mermi/buyu) ayri sayilir.</summary>
public enum EnemyAttackSlot
{
    Melee,
    Ranged
}

/// <summary>
/// Eski saldiri sirasinin ince kabugu (F3): artik Savas Direktoru'nun tehdit butcesine (CombatDirector.Budget) baglanir.
/// Karar motoruna gecmemis cagiranlar (Dasher, Deadeye...) derlenmeye ve calismaya devam eder:
///  - Yakin dovus: maliyet 1, sure kira suresi; direktorun sira kurali gecerli.
///  - Uzak: kullanici karari (2026-11-27) geregi uzak saldirganlar reddedilmez (RangedSlotsEnabled kapali); ama butceyi
///    TUKETIR: mermi havadayken yakin dovusculer geri durur. Acilirsa normal sira kurali uygulanir.
///  - Boss muaf ama tuketir.
/// Enabled kapaliysa herkes serbest (eski gelistirici anahtari). Kademe tablolari gelistirici ayarlari icin korunur;
/// sinirlar artik CombatRulesSO.director'dan gelir.
/// </summary>
public static class EnemyAttackCoordinator
{
    /// <summary>Eski kademe tablosu (gelistirici ayarlari okur/yazar); F3'te sinir CombatRulesSO.director.</summary>
    public static int[] MeleeLimitByTier = { 2, 2, 3, 3 };
    public static int[] RangedLimitByTier = { 2, 2, 2, 3 };
    /// <summary>Sistem kapaliysa herkes serbestce saldirir (eski davranis).</summary>
    public static bool Enabled = true;
    /// <summary>Uzak saldirganlar sira bekler mi (kapali: beklemez ama butceyi tuketir).</summary>
    public static bool RangedSlotsEnabled = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Enabled = true;
        RangedSlotsEnabled = false;
    }

    private static bool Exempt(EnemyBase enemy, EnemyAttackSlot slot)
    {
        return CombatDirector.IsExempt(enemy) || (slot == EnemyAttackSlot.Ranged && !RangedSlotsEnabled);
    }

    /// <summary>Saldirmak icin yer ister. True donerse saldiri baslayabilir (yer leaseSeconds boyunca tutulur).</summary>
    public static bool TryAcquire(EnemyBase enemy, EnemyAttackSlot slot, float leaseSeconds = 2f)
    {
        if (!Enabled || enemy == null)
            return true;
        CombatDirector d = CombatDirector.EnsureInstance();
        if (d == null) return true;
        return d.Reserve(enemy, 1, Mathf.Max(0.2f, leaseSeconds), Exempt(enemy, slot));
    }

    /// <summary>Yer kapmadan sorar: bu dusman simdi saldirabilir mi?</summary>
    public static bool CanAcquire(EnemyBase enemy, EnemyAttackSlot slot)
    {
        if (!Enabled || enemy == null)
            return true;
        CombatDirector d = CombatDirector.EnsureInstance();
        if (d == null) return true;
        return d.Holds(enemy) || d.CanReserve(enemy, 1, Exempt(enemy, slot));
    }

    /// <summary>Saldiri bitti: yeri birak.</summary>
    public static void Release(EnemyBase enemy, EnemyAttackSlot slot)
    {
        CombatDirector.ReleaseFor(enemy);
    }

    public static int ActiveCount(EnemyAttackSlot slot)
    {
        CombatDirector d = CombatDirector.Instance;
        return d != null ? d.Budget.Attackers(CombatCore.Now) : 0;
    }

    public static int GetLimit(EnemyAttackSlot slot)
    {
        CombatDirector d = CombatDirector.Instance;
        return d != null ? d.Budget.MaxAttackers : 2;
    }

    /// <summary>
    /// Sira bekleyen dusman icin pozisyon: oyuncunun cevresinde, saldiri menzilinin biraz disinda yan yan dolasir.
    /// Kacis yolu kurali: butun kacis yollarini kapatacak bir aciya girmez (gerekirse halkanin disinda bekler).
    /// </summary>
    public static Vector2 GetWaitingPosition(EnemyBase enemy, Vector2 playerPosition, float attackRange, float strafeDegreesPerSecond = 40f)
    {
        Vector2 self = enemy.transform.position;
        Vector2 fromPlayer = self - playerPosition;
        if (fromPlayer.sqrMagnitude < 0.0001f)
            fromPlayer = Vector2.right;

        float desired = Mathf.Max(attackRange * 1.6f, attackRange + 1.2f);
        float selfAngle = Mathf.Atan2(fromPlayer.y, fromPlayer.x) * Mathf.Rad2Deg;
        CombatDirector d = CombatDirector.EnsureInstance();
        float angle;
        bool sealing = false;
        if (d != null)
        {
            angle = EscapeLanes.ChooseHoldAngle(selfAngle, d.AnglesAroundPlayer(enemy, playerPosition), d.MinEscapeGap,
                strafeDegreesPerSecond * Time.deltaTime, out sealing);
        }
        else
        {
            float sign = (enemy.GetHashCode() & 1) == 0 ? 1f : -1f;
            angle = selfAngle + sign * strafeDegreesPerSecond * Time.deltaTime;
        }
        if (sealing) desired += 1.6f; // yolu kapatmamak icin halkanin disinda bekle
        float rad = angle * Mathf.Deg2Rad;
        return playerPosition + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * desired;
    }
}
