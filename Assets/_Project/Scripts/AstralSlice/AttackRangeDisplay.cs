/// <summary>
/// Dusman saldiri menzillerinin (yer dilimi ve dolumu) gorunup gorunmeyecegi. Kullanici karari (2026-12-02): varsayilan
/// KAPALI; Ayarlar > Oynanis > "Saldiri menzillerini goster" acar. Ileride Onsezi (Tempo) ya da bir perk de acabilir: o
/// zaman kaynak buraya eklenir. Yalniz gorunus: saldirinin zamani, alani ve hasari degismez, durumu okuyan kurallar aynen calisir.
/// </summary>
public static class AttackRangeDisplay
{
    /// <summary>
    /// Yalniz test: kalici ayara (PlayerPrefs, editorde kullanicinin kendi kaydi) dokunmadan gorunurlugu zorlar. null = ayar.
    /// </summary>
    public static bool? Override;

    public static bool Visible => Override ?? TempoSettings.ShowAttackRanges;

    /// <summary>Bu uyarinin menzili gorunur mu: ayar acik ya da Onsezi (Tempo) bu saldiriyi onceden gosteriyor.</summary>
    public static bool VisibleFor(EnemyAttackTelegraph telegraph) => Visible || OnseziSystem.Reveals(telegraph);

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Override = null;
}
