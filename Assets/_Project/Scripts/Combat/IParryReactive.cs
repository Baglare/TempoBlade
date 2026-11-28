using UnityEngine;

/// <summary>
/// Düşmanların parry'e özel reaksiyonlarını özelleştirmesine izin verir.
/// </summary>
public interface IParryReactive
{
    bool AllowParryExecute { get; }
    void OnParryReaction(ParryReactionContext context);
}

[System.Serializable]
public struct ParryReactionContext
{
    public bool isProjectile;
    public bool isPerfect;
    public bool breakGuard;
    public bool interruptOnly;
    public float duration;
    public GameObject instigator;
}

/// <summary>
/// Dusmana Parry tepkisinin tek giris noktasi (eski ParryPerkController'in dagitimi; o bilesen artik etkisizdir).
/// IParryReactive uygulayan dusman kendi tepkisini verir; uygulamayan dusmanda temel tepki: gard kiran tepki
/// Defense.ForceGuardBreak() cagirir (gardsiz hedefte sersemlemeye doner), digerleri sersemletir. Mermi kaynagi
/// mermiyi atan dusmana cozulur. Donus: bir dusman tepki aldi mi.
/// </summary>
public static class ParryReaction
{
    public static bool Apply(GameObject source, ParryReactionContext context)
    {
        if (source == null) return false;
        GameObject owner = source;
        if (source.TryGetComponent<IDeflectable>(out var deflectable) && deflectable.SourceOwner != null)
            owner = deflectable.SourceOwner;
        EnemyBase enemy = owner.GetComponentInParent<EnemyBase>();
        if (enemy == null || enemy.IsDying) return false;

        IParryReactive reactive = enemy.GetComponent<IParryReactive>();
        EnemyBrain brain = enemy as EnemyBrain;
        if (reactive != null)
        {
            // Karar motorundaki dusman: tepkinin sersemlemesi durum makinesinden gecer (zirh reddetmez).
            if (brain != null) brain.RunParryReaction(() => reactive.OnParryReaction(context));
            else reactive.OnParryReaction(context);
            return true;
        }

        if (brain != null) brain.RunParryReaction(() => ApplyDefault(enemy, context));
        else ApplyDefault(enemy, context);
        return true;
    }

    private static void ApplyDefault(EnemyBase enemy, ParryReactionContext context)
    {
        bool guardBroken = context.breakGuard && enemy.Defense != null && enemy.Defense.ForceGuardBreak();
        if (!guardBroken && !context.interruptOnly && context.duration > 0f)
            enemy.Stun(context.duration);
    }

    /// <summary>
    /// Yakin dovus Parry'si cozuldu (ParrySystem, tehdit basina ILK cozum): varsayilan tepki baglami. Sure
    /// CombatRules.ParriedStun; gard kirma yalniz kusursuz Parry'de ve gardi olan dusmanda.
    /// </summary>
    public static ParryReactionContext MeleeContext(EnemyBase enemy, bool isPerfect, GameObject instigator)
    {
        return new ParryReactionContext
        {
            isProjectile = false,
            isPerfect = isPerfect,
            breakGuard = ParryReactionRules.BreaksGuard(isPerfect, enemy != null && enemy.Defense != null && enemy.Defense.HasGuard),
            interruptOnly = false,
            duration = CombatRules.ParriedStun(enemy),
            instigator = instigator
        };
    }
}
