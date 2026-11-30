using System;
using UnityEngine;

public enum EnemyCombatActionType
{
    Attack = 0,
    Dash = 1,
    Cast = 2,
    Skill = 3,
    Summon = 4
}

/// <summary>
/// V3 P4: dusman aktif savunmasinin gorunur pozlari (EnemyAnimatorDriver mevcut klip/prosedurel tepki pozlarina cevirir).
/// Oynanis bu olaya bagli degildir.
/// </summary>
public enum EnemyDefensePose
{
    /// <summary>Ritim okundu: savunmaya hazir durus (blok/Parry gelebilir).</summary>
    Ready = 0,
    /// <summary>Oyuncunun saldirisini bloku (kilic geri teper).</summary>
    Blocked = 1,
    /// <summary>Oyuncunun saldirisini Parry'ledi.</summary>
    ParriedPlayer = 2,
    /// <summary>Oyuncunun saldirisini Perfect Parry'ledi.</summary>
    PerfectParriedPlayer = 3,
    /// <summary>Oyuncu bu dusmani Parry'ledi ama zincir surdu (geri sekme).</summary>
    ParryRecoil = 4,
    /// <summary>Oyuncu bu dusmani Parry'ledi: hamle kesildi (sarsilma).</summary>
    ParryStagger = 5,
    /// <summary>Gorunur siyrilma.</summary>
    Slip = 6,
    /// <summary>Zirhli karsilik durusu.</summary>
    Armored = 7,
}

[Serializable]
public struct EnemyCombatActionEvent
{
    public EnemyBase source;
    public EnemyCombatActionType actionType;
    public float weight;
    public float time;
    public Vector3 worldPosition;
}
