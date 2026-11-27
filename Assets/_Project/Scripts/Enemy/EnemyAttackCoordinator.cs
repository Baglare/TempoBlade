using System.Collections.Generic;
using UnityEngine;

/// <summary>Saldiri sirasi turu: yakin dovus (govdeye gelen) ve uzak (mermi/buyu) ayri sayilir.</summary>
public enum EnemyAttackSlot
{
    Melee,
    Ranged
}

/// <summary>
/// Dusman saldiri sirasi (Docs/design/yol-haritasi.md, 3a): ayni anda en cok N dusman saldirir, digerleri pozisyon alir.
/// Yer sureli kiralanir (lease): saldiri bitince birakilir; birakilmasa bile (sersemleme, olum) sure dolunca bosalir.
/// Bosslar siraya girmez. Elitler sinirin bir fazlasina kadar girebilir.
/// Sinirlar tempo kademesine gore artar (T0..T3). Destek dusmanlari (Resonator, Linker, Trapper) ve Kamikaze siraya baglanmaz.
/// </summary>
public static class EnemyAttackCoordinator
{
    /// <summary>Kademe basina ayni anda yakin dovus saldirgani (T0, T1, T2, T3).</summary>
    public static int[] MeleeLimitByTier = { 2, 2, 3, 3 };
    /// <summary>Kademe basina ayni anda uzak saldirgan (T0, T1, T2, T3).</summary>
    public static int[] RangedLimitByTier = { 2, 2, 2, 3 };
    /// <summary>Sistem kapaliysa herkes serbestce saldirir (eski davranis).</summary>
    public static bool Enabled = true;
    /// <summary>
    /// Uzak saldirganlar siraya girsin mi? Kullanici karari (2026-11-27): simdilik hayir, uzaktan saldiranlar hep saldirabilir.
    /// Baglanti kodu yerinde duruyor; acmak icin true yapmak yeterli.
    /// </summary>
    public static bool RangedSlotsEnabled = false;

    private struct Lease
    {
        public EnemyBase enemy;
        public float until;
    }

    private static readonly List<Lease> melee = new List<Lease>();
    private static readonly List<Lease> ranged = new List<Lease>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        melee.Clear();
        ranged.Clear();
        Enabled = true;
        RangedSlotsEnabled = false;
    }

    /// <summary>
    /// Saldirmak icin yer ister. True donerse saldiri baslayabilir (yer <paramref name="leaseSeconds"/> boyunca tutulur).
    /// Ayni dusman zaten yer tutuyorsa sure yenilenir.
    /// </summary>
    public static bool TryAcquire(EnemyBase enemy, EnemyAttackSlot slot, float leaseSeconds = 2f)
    {
        if (!Enabled || enemy == null)
            return true;
        if (enemy is EnemyBoss)
            return true;
        if (slot == EnemyAttackSlot.Ranged && !RangedSlotsEnabled)
            return true;

        List<Lease> list = slot == EnemyAttackSlot.Melee ? melee : ranged;
        Prune(list);

        float until = Time.time + Mathf.Max(0.2f, leaseSeconds);
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].enemy == enemy)
            {
                list[i] = new Lease { enemy = enemy, until = until };
                return true;
            }
        }

        int limit = GetLimit(slot);
        if (enemy.IsElite)
            limit += 1;
        if (list.Count >= limit)
            return false;

        list.Add(new Lease { enemy = enemy, until = until });
        return true;
    }

    /// <summary>Yer kapmadan sorar: bu dusman simdi saldirabilir mi (zaten yer tutuyor ya da bos yer var)?</summary>
    public static bool CanAcquire(EnemyBase enemy, EnemyAttackSlot slot)
    {
        if (!Enabled || enemy == null || enemy is EnemyBoss)
            return true;
        if (slot == EnemyAttackSlot.Ranged && !RangedSlotsEnabled)
            return true;

        List<Lease> list = slot == EnemyAttackSlot.Melee ? melee : ranged;
        Prune(list);
        for (int i = 0; i < list.Count; i++)
            if (list[i].enemy == enemy)
                return true;

        int limit = GetLimit(slot) + (enemy.IsElite ? 1 : 0);
        return list.Count < limit;
    }

    /// <summary>Saldiri bitti: yeri birak.</summary>
    public static void Release(EnemyBase enemy, EnemyAttackSlot slot)
    {
        if (enemy == null)
            return;
        List<Lease> list = slot == EnemyAttackSlot.Melee ? melee : ranged;
        list.RemoveAll(l => l.enemy == enemy);
    }

    public static int ActiveCount(EnemyAttackSlot slot)
    {
        List<Lease> list = slot == EnemyAttackSlot.Melee ? melee : ranged;
        Prune(list);
        return list.Count;
    }

    public static int GetLimit(EnemyAttackSlot slot)
    {
        int[] table = slot == EnemyAttackSlot.Melee ? MeleeLimitByTier : RangedLimitByTier;
        int tier = TempoManager.Instance != null ? (int)TempoManager.Instance.CurrentTier : 0;
        if (table == null || table.Length == 0)
            return int.MaxValue;
        int extra = slot == EnemyAttackSlot.Melee ? CombatRules.ExtraMeleeSlots : 0; // yuksek baskida +1
        return Mathf.Max(1, table[Mathf.Clamp(tier, 0, table.Length - 1)] + extra);
    }

    /// <summary>
    /// Sira bekleyen dusman icin pozisyon: oyuncunun cevresinde, saldiri menzilinin biraz disinda yan yan dolasir.
    /// Her dusman kendi yonunde doner (kimlik hash'inden). Hedef konumu dondurur.
    /// </summary>
    public static Vector2 GetWaitingPosition(EnemyBase enemy, Vector2 playerPosition, float attackRange, float strafeDegreesPerSecond = 40f)
    {
        Vector2 self = enemy.transform.position;
        Vector2 fromPlayer = self - playerPosition;
        if (fromPlayer.sqrMagnitude < 0.0001f)
            fromPlayer = Vector2.right;

        float sign = (enemy.GetHashCode() & 1) == 0 ? 1f : -1f;
        float desired = Mathf.Max(attackRange * 1.6f, attackRange + 1.2f);
        float angle = sign * strafeDegreesPerSecond * Time.deltaTime;
        Vector2 rotated = Quaternion.Euler(0f, 0f, angle) * fromPlayer.normalized;
        return playerPosition + rotated * desired;
    }

    private static void Prune(List<Lease> list)
    {
        float now = Time.time;
        list.RemoveAll(l => l.enemy == null || l.enemy.IsDying || !l.enemy.isActiveAndEnabled || now >= l.until);
    }
}
