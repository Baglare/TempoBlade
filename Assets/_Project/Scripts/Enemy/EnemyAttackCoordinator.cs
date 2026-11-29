using UnityEngine;

/// <summary>Saldiri sirasi turu: yakin dovus (govdeye gelen) ve uzak (mermi/buyu) ayri sayilir.</summary>
public enum EnemyAttackSlot
{
    Melee,
    Ranged
}

/// <summary>
/// Eski saldiri sirasinin kalan kabugu. Butun dusmanlar karar motorunda (EnemyBrain) oldugundan saldiri sirasi yalniz
/// Savas Direktoru'nun tehdit butcesidir (CombatDirector.Budget); kira alma/birakma ve bekleme konumu artik oradadir.
/// Burada yalniz gelistirici ayarlarinin (DevCodeParams) ve Savas Okuyucu penceresinin okudugu sayilar kalir.
/// Enabled / RangedSlotsEnabled / kademe tablolari artik oynanisi etkilemez (sinirlar CombatRulesSO.director).
/// </summary>
public static class EnemyAttackCoordinator
{
    /// <summary>Eski kademe tablosu (gelistirici ayarlari okur/yazar); oynanisa etkisi yok.</summary>
    public static int[] MeleeLimitByTier = { 2, 2, 3, 3 };
    public static int[] RangedLimitByTier = { 2, 2, 2, 3 };
    /// <summary>Eski gelistirici anahtari; oynanisa etkisi yok (butce her zaman acik).</summary>
    public static bool Enabled = true;
    /// <summary>Eski gelistirici anahtari; uzak saldirganlar butcede muaf ama tuketir.</summary>
    public static bool RangedSlotsEnabled = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Enabled = true;
        RangedSlotsEnabled = false;
    }

    /// <summary>Su an saldiran (direktor kirasi tutan) dusman sayisi.</summary>
    public static int ActiveCount(EnemyAttackSlot slot)
    {
        CombatDirector d = CombatDirector.Instance;
        return d != null ? d.Budget.Attackers(CombatCore.Now) : 0;
    }

    /// <summary>Ayni anda saldiran sayisi siniri (direktor).</summary>
    public static int GetLimit(EnemyAttackSlot slot)
    {
        CombatDirector d = CombatDirector.Instance;
        return d != null ? d.Budget.MaxAttackers : 2;
    }
}
