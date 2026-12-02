using UnityEngine;

public interface IDamageable
{
    void TakeDamage(float damageAmount);
    void Stun(float duration);
}

public interface ICombatTarget
{
    Transform TargetTransform { get; }
    GameObject TargetObject { get; }
    float CurrentHealth { get; }
    float MaxHealth { get; }
    bool IsAlive { get; }
    void TakeDamage(float amount);
}

public interface IRuntimePoolable
{
    void OnSpawnedFromPool();
    void OnReturnedToPool();
}

