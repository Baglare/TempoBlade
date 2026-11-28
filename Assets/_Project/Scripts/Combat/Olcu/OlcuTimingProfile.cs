using System;
using UnityEngine;

/// <summary>
/// Silaha ozel Olcu nota zamanlamasi (WeaponSO.olcuTiming). overrideDefault kapaliyken ComboPatternMatcher'in
/// varsayilanlari (MaxGap 1.1, Es esigi) gecerlidir. Anlamlari ayri pakette tanimlanir.
/// </summary>
[Serializable]
public class OlcuTimingProfile
{
    public bool overrideDefault = false;
    [Tooltip("Iki nota arasi izin verilen en uzun bosluk (sn); asilirsa tampon sifirlanir.")]
    public float maxGap = 1.1f;
    [Tooltip("Bu kadar bosluktan sonra araya Es (duraklama) notasi girer (sn).")]
    public float restOpen = 0.15f;
    [Tooltip("Es notasinin acik kaldigi pencere uzunlugu (sn).")]
    public float restWindow = 0.6f;
}
