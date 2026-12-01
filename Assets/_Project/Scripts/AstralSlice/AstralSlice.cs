using UnityEngine;

/// <summary>
/// Astral Fracture dikey diliminin kapisi (V2_SOZLESMESI.md bolum 5). Yalniz dilim sahnesinde true olur; butun yeni
/// gorseller kendini bu bayrakla etkinlestirir. Kapaliyken oyunun geri kalani birebir eskisidir.
/// Bayragi dilim sahnesinin kurucusu acar ve sahneden cikarken kapatir.
/// </summary>
public static class AstralSlice
{
    public static bool Active { get; private set; }

    public static void SetActive(bool active) => Active = active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Active = false;
}
