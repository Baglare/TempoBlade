using UnityEngine;

/// <summary>
/// Başarılı parry sonucunda tetiklenen zengin olay verisi.
/// </summary>
[System.Serializable]
public struct ParryEventData
{
    public bool isRanged;
    public bool isPerfect;
    public GameObject source;
    public Vector2 parryDirection;
    public int blockedCount;
    /// <summary>Karsilanan tehdidin kimligi (CombatCore.Threats); bilinmiyorsa 0.</summary>
    public int threatId;
    /// <summary>V3: savunma kademesi (Normal / Perfect).</summary>
    public DefenseOutcomeClass outcome;
    /// <summary>V3: temasin oyuncuya gore geldigi yon (oyuncudan kaynaga; birim). Bilinmiyorsa sifir.</summary>
    public Vector2 contactDirection;
}
