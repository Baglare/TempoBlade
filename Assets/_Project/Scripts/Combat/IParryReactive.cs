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
        if (reactive != null)
        {
            reactive.OnParryReaction(context);
            return true;
        }

        bool guardBroken = context.breakGuard && enemy.Defense != null && enemy.Defense.ForceGuardBreak();
        if (!guardBroken && !context.interruptOnly && context.duration > 0f)
            enemy.Stun(context.duration);
        return true;
    }
}
