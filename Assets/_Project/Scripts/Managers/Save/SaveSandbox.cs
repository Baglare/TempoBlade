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
    private static void ResetStatics() { Active = false; DevSession = false; }

    /// <summary>Developer Mode test oturumu yalitimi actiysa true (dilim ve derleme yoklamasindan ayirmak icin).</summary>
    public static bool DevSession { get; private set; }

    /// <summary>
    /// Developer Mode: SaveManager uyandiktan SONRA, guvenli noktada yalitimi acar. Ayni kalicilik sozlesmesi gecerlidir:
    /// surec bitene kadar kapanmaz. Cagiran, ardindan SaveManager.EnterDevProfile ile bellekteki profili degistirir.
    /// Normal oyuna donus bayragi kapatarak degil, sureci (editorde Play oturumunu) yeniden baslatarak yapilir.
    /// </summary>
    public static void EnterDevSession() { Active = true; DevSession = true; }

    /// <summary>SaveManager.Awake'ten once cagrilmalidir.</summary>
    public static void Enter() { Active = true; }
}
