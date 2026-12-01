using UnityEngine;

/// <summary>
/// Dilimin tek tek kapatilabilen gorsel parcalari (olcum ve A-B-A icin). Varsayilan hepsi aciktir; diske yazilmaz.
/// Kapali parca cizilmez. Ag ve malzemeler bellekte kalir, render hedefi ayrilmaz (bu parcalarin hicbirinde yoktur).
/// </summary>
public static class AstralFeatures
{
    /// <summary>Bicak izleri: kapaliyken serit renderer'i cizilmez, ornekleme surer.</summary>
    public static bool Trails = true;

    /// <summary>Tempo Kanallari (kakma isigi ve zemindeki hale): kapaliyken _AstralChannel.y = 0 olur, shader dallari atlanir.</summary>
    public static bool Channels = true;

    /// <summary>Kadrajin alt koselerindeki on plan siluetleri: kapaliyken renderer'lar cizilmez.</summary>
    public static bool Foreground = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Trails = true;
        Channels = true;
        Foreground = true;
    }
}
