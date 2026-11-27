/// <summary>IsoFacingController: nisan mi hareket mi oncelikli.</summary>
public enum DirectionalFacingPriority
{
    PreferAimDirection = 0,
    PreferMovementDirection = 1
}

/// <summary>IsoFacingController'in o an bakis yonunu nereden aldigi (hata ayiklama).</summary>
public enum IsoFacingSource
{
    LastMovement = 0,
    Movement = 1,
    AimAction = 2,
    AimFallback = 3,
    VelocityFallback = 4,
    LastAction = 5
}
