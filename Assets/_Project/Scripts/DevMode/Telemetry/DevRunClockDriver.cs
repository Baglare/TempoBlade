#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// DevRunClock'u (saf) oyunda surer. Olay kancasi eklenmez: durum her karede okunur (yalniz okuma).
/// Tespit sinirlari (panelde de yazar):
/// - Kosu basi: Gameplay sahnesi etkin, RunManager var ve saat kapaliyken ilk oda goruldu (roomsCleared 0 ise bastan,
///   degilse "koşu ortasında başladı" notuyla). Ilk odanin yuklemesi (Hub -> Gameplay gecis karesi) yukleme sayilir.
/// - Oda basi: RoomManager ornegi ya da currentRoomData degisti (Gameplay her oda icin yeniden yuklenir).
/// - Oda temizlendi: RoomManager.isRoomActive true -> false ve oyun GameOver degil.
/// - Kosu sonu: GameManager GameOver'a gecti ya da saat acikken Hub / ana menu yuklendi.
/// - Duraklatma: GamePause.IsPaused ya da DevTime.Paused. Menu: ModalUIManager.HasOpenModal ya da oyuncu olu.
/// - Yukleme: tek sahne yuklemesinden sonraki ilk kare (yuklemenin gercek suresi o karenin unscaledDeltaTime'indadir)
///   ve sahne henuz yuklenmemisken gecen kareler.
/// </summary>
public static class DevRunClockDriver
{
    public static readonly DevRunClock Clock = new DevRunClock();
    public static bool StartedMidRun { get; private set; }
    public static string LastEvent { get; private set; } = "";
    public static DevRunClock.Phase CurrentPhase { get; private set; }

    private static bool hooked, loadingFrame, wasRoomActive, ended;
    private static RoomManager lastRoomManager;
    private static RoomSO lastRoomData;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        if (hooked) SceneManager.sceneLoaded -= OnSceneLoaded;
        hooked = false;
        Clock.Reset();
        StartedMidRun = false;
        LastEvent = "";
        loadingFrame = wasRoomActive = ended = false;
        lastRoomManager = null;
        lastRoomData = null;
    }

    public static void EnsureHooked()
    {
        if (hooked) return;
        hooked = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        loadingFrame = true;
        if (Clock.Running && (s.name == "Hub" || s.name == "MainMenu"))
        {
            Clock.EndRun();
            Note("Koşu sonu: " + s.name + " yüklendi");
        }
    }

    private static void Note(string e)
    {
        LastEvent = e;
        DevEventLog.Add(DevEventLog.Cat.Telemetri, "Koşu saati: " + e);
    }

    /// <summary>Her karede (DevTelemetryCategory.AlwaysTick).</summary>
    public static void Tick()
    {
        EnsureHooked();
        Scene active = SceneManager.GetActiveScene();
        RunManager run = RunManager.Instance;
        RoomManager rm = RoomManager.Instance;
        bool inGameplay = active.name == "Gameplay" && active.isLoaded;

        if (inGameplay && run != null && rm != null && rm.currentRoomData != null)
        {
            if (!Clock.Running)
            {
                Clock.StartRun();
                ended = false;
                StartedMidRun = run.roomsCleared > 0;
                Note(StartedMidRun ? "ölçüm koşu ortasında başladı (oda " + (run.roomsCleared + 1) + ")" : "koşu başladı");
                lastRoomManager = null;
                lastRoomData = null;
            }
            if (rm != lastRoomManager || rm.currentRoomData != lastRoomData)
            {
                lastRoomManager = rm;
                lastRoomData = rm.currentRoomData;
                wasRoomActive = false;
                Clock.StartRoom(lastRoomData.name, lastRoomData.isBossRoom);
                Note("oda başladı: " + lastRoomData.name + (lastRoomData.isBossRoom ? " (boss)" : ""));
            }
            bool gameOver = GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.GameOver;
            if (wasRoomActive && !rm.isRoomActive && !gameOver && Clock.CurrentRoom != null)
            {
                Clock.EndRoom(true);
                Note("oda temizlendi: " + lastRoomData.name);
            }
            wasRoomActive = rm.isRoomActive;
            if (gameOver && !ended)
            {
                ended = true;
                Clock.EndRun();
                Note("koşu sonu (GameOver)");
            }
        }

        DevRunClock.Phase phase;
        if (loadingFrame || !active.isLoaded) phase = DevRunClock.Phase.Yukleniyor;
        else if (GamePause.IsPaused || DevTime.Paused) phase = DevRunClock.Phase.Duraklatildi;
        else if (ModalUIManager.HasOpenModal || PlayerDead()) phase = DevRunClock.Phase.Menu;
        else phase = DevRunClock.Phase.Aktif;
        CurrentPhase = phase;
        Clock.Tick(Time.unscaledDeltaTime, phase);
        loadingFrame = false;
    }

    private static PlayerCombat cachedPlayer;

    private static bool PlayerDead()
    {
        if (cachedPlayer == null) cachedPlayer = Object.FindAnyObjectByType<PlayerCombat>();
        return cachedPlayer != null && cachedPlayer.IsDead;
    }

    public static void ResetClock()
    {
        Clock.Reset();
        StartedMidRun = false;
        lastRoomManager = null;
        lastRoomData = null;
        Note("sıfırlandı");
    }

    public const string Boundaries =
        "Toplam: koşu başladığı andan (ilk oda görüldü) bitene kadar geçen GERÇEK zaman; duraklatma, yükleme, menü, ödül ve diyalog pencereleri dahil.\n"
        + "Aktif: yalnız oyun akarken (duraklatılmamış, modal yok, sahne yüklenmiyor, oyuncu canlı) geçen gerçek zaman. Hitstop / yavaş çekim gerçek zamanla sayılır.\n"
        + "Oda: oda başladığı andan temizlendiği (ya da terk edildiği) ana kadar; aktif ve toplam ayrı. Boss odaları ayrı toplanır.\n"
        + "Tespit: durum her kare okunur. Yükleme = tek sahne yüklemesinden sonraki ilk kare (yüklemenin süresi o karededir); Hub→Gameplay geçişinin "
        + "yüklemeden önceki kareleri Hub'da sayıldığı için toplamda yoktur. Sahne geçiş solması oyun akarken aktif sayılır. Koşu sonu: GameOver ya da Hub / ana menü yüklenmesi.";
}
#endif
