using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class KitParam
{
    public string key;
    public float value;
}

/// <summary>Yemin secenegi: silahin Efsanevi basamaginda secilen yon.</summary>
[Serializable]
public class OathOption
{
    public string id;
    public string displayName;
    [TextArea] public string description;
    [Tooltip("Yeminin baglandigi eksen kimligi (skill tree axisId); bos olabilir.")]
    public string axisId;
}

/// <summary>
/// Silah kiti: nadirlik katmanlarinin (Akort, Ses, Yetenek, Mitik) ad/aciklamalari, sayisal parametreleri ve yeminleri.
/// WeaponSO.kit ile baglanir; davranis WeaponKitController tarafinda kodlanir, burada yalniz veri durur.
/// </summary>
[CreateAssetMenu(fileName = "New Weapon Kit", menuName = "TempoBlade/Weapon Kit")]
public class WeaponKitSO : ScriptableObject
{
    public string kitId;

    [Header("Sayisal parametreler")]
    public List<KitParam> parameters = new List<KitParam>();

    [Header("Akort (Nadir)")]
    public string akortName;
    [TextArea] public string akortDescription;

    [Header("Ses (Destansi)")]
    public string sesName;
    [TextArea] public string sesDescription;

    [Header("Yetenek")]
    public string abilityName;
    [TextArea] public string abilityDescription;
    public float abilityCooldown = 12f;

    [Header("Mitik")]
    public string mythicName;
    [TextArea] public string mythicDescription;

    [Header("Yeminler (Efsanevi)")]
    public List<OathOption> oaths = new List<OathOption>();

    /// <summary>Anahtara gore parametre; yoksa fallback.</summary>
    public float Get(string key, float fallback)
    {
        if (parameters == null || string.IsNullOrEmpty(key)) return fallback;
        for (int i = 0; i < parameters.Count; i++)
        {
            KitParam p = parameters[i];
            if (p != null && p.key == key)
                return p.value;
        }
        return fallback;
    }
}
