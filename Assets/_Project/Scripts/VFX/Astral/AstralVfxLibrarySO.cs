using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Efekt profilleri ve ortak malzemeler (VfxFactory uretir: AstralSlice/Settings/AstralVfxLibrary.asset).
/// Cozum sirasi: silah kimligi, silah turu, varsayilan.
/// </summary>
[CreateAssetMenu(fileName = "AstralVfxLibrary", menuName = "TempoBlade/Astral/VFX Kutuphanesi")]
public class AstralVfxLibrarySO : ScriptableObject
{
    public Material fxMaterial;
    public Material trailMaterial;
    public Material ghostMaterial;
    [Tooltip("DeathSlice govdesi (TempoBlade/AstralSealBreak). AstralSealBreak.Material bunu verir.")]
    public Material sealBreakMaterial;
    public AstralVfxProfileSO defaultProfile;
    public List<AstralVfxProfileSO> profiles = new List<AstralVfxProfileSO>();

    public AstralVfxProfileSO Resolve(string weaponId, WeaponType type)
    {
        if (!string.IsNullOrEmpty(weaponId))
            for (int i = 0; i < profiles.Count; i++)
                if (profiles[i] != null && string.Equals(profiles[i].weaponId, weaponId, StringComparison.Ordinal))
                    return profiles[i];
        if (type != WeaponType.Unknown)
            for (int i = 0; i < profiles.Count; i++)
                if (profiles[i] != null && string.IsNullOrEmpty(profiles[i].weaponId) && profiles[i].weaponType == type)
                    return profiles[i];
        return defaultProfile;
    }

    public AstralVfxProfileSO FindById(string profileId)
    {
        for (int i = 0; i < profiles.Count; i++)
            if (profiles[i] != null && string.Equals(profiles[i].profileId, profileId, StringComparison.Ordinal))
                return profiles[i];
        return null;
    }
}
