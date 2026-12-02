using System;
using System.Collections.Generic;
using UnityEngine;

public enum CombatActionType
{
    None,
    Attack,
    Heavy,
    Dash,
    Parry,
    PerfectParry,
    Counter,
    Skill,
    TargetSwitch,
    Hit,
    DamageTaken,
    Kill,
    Stun,
    GuardBreak,
    ThresholdCross,
    Whiff,
    Deflect,
    DodgeThreat,
    ParryFail,
    Accent,
    Clash
}

public enum EncounterType
{
    Normal,
    Elite,
    MiniBoss,
    Boss
}

public enum DifficultyTier
{
    Easy,
    Normal,
    Hard
}

public struct CombatTelemetryEvent
{
    public CombatActionType actionType;
    public float time;
    public GameObject source;
    public EnemyBase target;
    public bool isRanged;
    public bool isPerfect;
    public bool killed;
    public float value;
    public float attackMultiplier;
    public float counterMultiplier;
    public Vector2 direction;
}

