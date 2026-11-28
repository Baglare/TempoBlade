using System;
using UnityEngine;

/// <summary>
/// Silaha ozel Olcu zamanlamasi (WeaponSO.olcuTiming). overrideDefault kapaliyken silah turunun kod varsayilani
/// (OlcuDefaults.GetDefaultTiming) gecerlidir.
/// Olcu referans noktasi (anchor): saldiri notasinda max(son savurusun bitisi, PlayerCombat.NextAttackReadyTime),
/// diger notalarda notanin kendi zamani. Sonraki nota anchor'dan t kadar sonra gelirse:
///   t &lt; restOpen                      -> Es yok (ardisik nota)
///   restOpen &lt;= t &lt;= restOpen+restWindow -> araya tek bir Es girer
///   restOpen+restWindow &lt; t &lt;= maxGap   -> Es girmez, tampon korunur (tolerans)
///   t &gt; max(maxGap, restOpen+restWindow) -> tampon sifirlanir
/// </summary>
[Serializable]
public class OlcuTimingProfile
{
    public bool overrideDefault = false;
    [Tooltip("Referans noktasindan (anchor) sonra tamponun sifirlandigi sure (sn); restOpen+restWindow'dan kucukse o kullanilir.")]
    public float maxGap = 1.1f;
    [Tooltip("Anchor'dan bu kadar sonra Es (duraklama) penceresi acilir (sn). Daha erken gelen nota ardisik sayilir.")]
    public float restOpen = 0.15f;
    [Tooltip("Es penceresinin acik kaldigi sure (sn). Bu pencerede gelen nota, oncesine tek Es ekler.")]
    public float restWindow = 0.6f;

    public static OlcuTimingProfile Create(float maxGap, float restOpen, float restWindow, bool overrideDefault = false)
    {
        return new OlcuTimingProfile
        {
            overrideDefault = overrideDefault,
            maxGap = maxGap,
            restOpen = restOpen,
            restWindow = restWindow
        };
    }

    public OlcuTimingProfile Clone() => (OlcuTimingProfile)MemberwiseClone();
}
