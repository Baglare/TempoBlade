/// <summary>
/// Kayit yalitimi (Astral Fracture dilimi). Etkinken SaveManager diskten okumaz ve diske yazmaz; sabit bir deneme
/// profiliyle bellekte calisir. Varsayilan kapalidir: kapaliyken oyunun davranisi birebir aynidir.
///
/// Bilerek KALICIDIR: bir kez acilinca Play oturumu bitene kadar kapatilamaz. SaveManager sahneler arasinda yasar;
/// yalitim sahneden cikinca kapansaydi bellekteki deneme profili oyuncunun gercek kaydinin ustune yazilabilirdi.
///
/// Acanlar: dilimin koku (SliceRoot.Awake) ve derleme yoklamasi (PlayerBuildSmoke, "-tbSmoke": ilk sahneden once,
/// BeforeSceneLoad). Sifirlama SubsystemRegistration'dadir; ondan once acilan yalitim silinir.
/// </summary>
public static class SaveSandbox
{
    public const int TrialSeed = 20261130;

    public static bool Active { get; private set; }

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Active = false; }

    /// <summary>SaveManager.Awake'ten once cagrilmalidir.</summary>
    public static void Enter() { Active = true; }
}
