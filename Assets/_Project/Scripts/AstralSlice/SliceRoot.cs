using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Astral Fracture diliminin sahne koku: kayit yalitimini acar, asamalari (egitim, karisik, kalabalik) gercek
/// RoomManager akisiyla sirayla baslatir, olum ve bitiste yalniz dilimi yeniden yukler. Savas mekanigine dokunmaz.
/// Yurutme sirasi bilerek en erken: yalitim SaveManager.Awake'ten once acilmali.
/// </summary>
[DefaultExecutionOrder(-32000)]
[DisallowMultipleComponent]
public class SliceRoot : MonoBehaviour
{
    public const string ScenePath = "Assets/_Project/AstralSlice/Scenes/AstralSlice.unity";

    [Tooltip("Sirayla oynanan odalar. RunManager.roomSequence'in sonunda fazladan bir nobetci oda durur: run hic tamamlanmaz.")]
    public RoomSO[] phases;
    public WeaponSO[] weapons;
    [Tooltip("Yeni cevre (AstralEnvironment prefab ornegi).")]
    public GameObject environment;
    [Tooltip("Eski arena: yalniz 'eski gorunum' acilinca etkinlesir ve o an kurulur.")]
    public GameObject legacyArena;
    [Tooltip("Yeni karakter gorselleri; bos ya da eksikse eski model gorunur.")]
    public CharacterVisualCatalogSO characters;
    [Tooltip("V2 silah gorselleri (ortak katalogun dilim kopyasi).")]
    public WeaponVisualCatalogSO weaponVisuals;
    [Tooltip("V2 klipleri: dilimin kendi animasyon kutuphanesi. Bos ise ortak kutuphane ve eski durumlar kullanilir.")]
    public CombatAnimationLibrarySO animations;
    [Tooltip("2D uyari katmaninin cizilecegi oyun alani (zeminin kenar payi dahil). Bos (0) ise kirpma yok.")]
    public Rect groundArea;
    [Tooltip("Yurunebilir alanin kosesi (x, z metre, disbukey, saat yonunun tersine); bosluk maskesi bunun disinda kurulur.")]
    public Vector2[] walkable;
    [Tooltip("Analitik dusman yayi cizicisi (yalniz yeni gorunumde acik).")]
    public SliceTelegraphs telegraphs;
    [Tooltip("Zemin efektlerinin korkulugun otesine tasmasini onleyen derinlik maskesi (yalniz yeni gorunumde acik).")]
    public SliceGroundMask groundMask;
    [Tooltip("Build'de shader_feature varyantlari ayiklanmasin diye sahnenin basvurdugu malzemeler (cizilmez).")]
    public Material[] variantKeeps;
    [Tooltip("Esli Clash kliplerinde yalniz gorsel mesafe (yalniz yeni gorunumde acik).")]
    public SliceClashSpacing clashSpacing;
    public float nextPhaseDelay = 2f;
    public float restartDelay = 2.5f;

    public static SliceRoot Instance { get; private set; }
    public int Phase { get; private set; }
    public PlayerCombat Player { get; private set; }
    /// <summary>Eski/yeni gorunum, post, form ya da T4 onizlemesi degisti (gorsel baglayicilar dinler).</summary>
    public event Action OnLookChanged;

    private float clearedAt = -1f;
    private float endedAt = -1f;
    private bool roomSeenActive;
    private bool restarting;
    private IsoStage stage;

    /// <summary>
    /// Dilimin kendi sahnesinden dogan RunManager (ornek kimligi). Dilim yeniden baslarken ayni nesne surdugu icin statiktir.
    /// Baska sahneden DontDestroyOnLoad ile gelen RunManager hicbir zaman buraya yazilmaz.
    /// </summary>
    private static RunManager ownedRun;
    private bool runWasThere;

    private const int CrowdSize = 6;
    private const float MaxFocusShift = 3.5f;
    private Vector2 focusVelocity;
    private AstralLook look; // yalniz gorunum; ana oyunla ortak

    private void Awake()
    {
        SaveSandbox.Enter();
        Instance = this;
        look = new AstralLook(characters, weaponVisuals, animations);
        Time.timeScale = 1f;

        if (SaveManager.Instance != null && !SaveManager.Instance.IsSandboxed)
        {
            // Gercek kayitla acilmis bir oturum: yazma kapandi ama deneme profili yerine oyuncunun verisi okunurdu.
            Debug.LogError("[AstralSlice] Dilim gercek kayitla acilmis bir oturumdan baslatilamaz. Play'i durdurup " +
                           "TempoBlade/Astral Slice menusunu kullan.");
            enabled = false;
            return;
        }
        IsoStage.SliceGroundClip = groundArea.width > 0f && groundArea.height > 0f ? groundArea : (Rect?)null;
        look.Open(gameObject);
        AstralSlice.SetActive(true); // yeni gorsellerin kapisi; yalitim dogrulandiktan sonra acilir
        runWasThere = RunManager.Instance != null; // bu kok en once uyanir: sahnenin kendi RunManager'i daha dogmadi
        if (runWasThere) RunManager.Instance.ResetRunData();
    }

    private void Start()
    {
        if (SaveManager.Instance == null || !SaveManager.Instance.IsSandboxed)
        {
            Debug.LogError("[AstralSlice] Kayit yalitimi kurulamadi; dilim durduruldu.");
            Time.timeScale = 0f;
            AstralSlice.SetActive(false);
            enabled = false;
            return;
        }
        if (!runWasThere) ownedRun = RunManager.Instance;
        HeroFormState.SetForm(SliceState.form, false);
        ApplyLook();
    }

    /// <summary>
    /// Dilimden gercekten cikilirken (yeniden baslatma degil) dilimin oda sirasini tasiyan RunManager kalmasin. Hemen yok
    /// edilir: Destroy kare sonunu bekleseydi yeni sahnenin RunManager'i kendini kopya sanip silerdi.
    /// </summary>
    private void RemoveOwnedRun()
    {
        if (restarting || gameObject.scene.isLoaded) return; // yalniz sahne bosalirken
        if (ownedRun != null && RunManager.Instance == ownedRun) DestroyImmediate(ownedRun.gameObject);
        ownedRun = null;
    }

    /// <summary>
    /// Eski/yeni gorunum ve T4 onizlemesi. Eski gorunumde gorsel kapi kapanir: AstralRenderScope pipeline'i ve neon
    /// katmanini geri yukler. Kayit yalitimi bu kapidan bagimsizdir ve acik kalir.
    /// </summary>
    private void ApplyLook()
    {
        bool modern = !SliceState.legacyLook && environment != null;
        AstralSlice.SetActive(modern);
        AstralRenderScope.SetPost(SliceState.post);
        if (environment != null) environment.SetActive(modern);
        if (legacyArena != null) legacyArena.SetActive(!modern);
        if (telegraphs != null) telegraphs.enabled = modern;
        if (groundMask != null) groundMask.enabled = modern;
        if (clashSpacing != null) clashSpacing.enabled = modern && animations != null;
        look.HideTransitionVeil(modern);
        if (AstralTempoDriver.Instance != null) AstralTempoDriver.Instance.SetTaskinVisual(modern && SliceState.previewT4);
    }

    private void OnEnable() => EnemyBase.OnAnyEnemyKilled += AstralLook.HideDeadRing;

    private void OnDisable() => EnemyBase.OnAnyEnemyKilled -= AstralLook.HideDeadRing;

    private void OnDestroy()
    {
        look?.HideTransitionVeil(false);
        // Yeniden yuklemede yeni kok coktan acmissa kapiyi kapatma.
        if (Instance != this) return;
        Instance = null;
        look?.Close();
        IsoStage.SliceGroundClip = null;
        IsoStage.SliceFocusShift = Vector2.zero;
        IsoStage.SliceYaw = 0f;
        IsoStage.SliceZoom = 1f;
        AstralSlice.SetActive(false);
        RemoveOwnedRun();
    }

    private void Update()
    {
        if (restarting) return;
        ResolvePlayer();
        ApplyCamera();
        HoldTier();
        look.DressEnemies(false);
        look.SoftenSweeps();

        GameManager gm = GameManager.Instance;
        if (gm != null && gm.CurrentState == GameManager.GameState.GameOver)
        {
            if (endedAt < 0f) endedAt = Time.unscaledTime;
            else if (Time.unscaledTime - endedAt >= restartDelay) Restart();
            return;
        }
        UpdatePhases();
    }

    // Kamera sinirinda oyuncu kadrajin altina sikismasin: odak en cok oyuncunun biraz altinda durur (oyuncu ust yarida).
    private void LateUpdate()
    {
        Camera main = Camera.main;
        float wanted = 0f;
        if (Player != null && main != null && AstralSlice.Active)
        {
            float below = EnemyBase.ActiveEnemies.Count >= CrowdSize ? 0.9f : 0.25f;
            wanted = Mathf.Clamp(Player.transform.position.y - below - main.transform.position.y, -MaxFocusShift, 0f);
        }
        IsoStage.SliceFocusShift = Vector2.SmoothDamp(IsoStage.SliceFocusShift, new Vector2(0f, wanted),
            ref focusVelocity, 0.35f, Mathf.Infinity, Mathf.Max(0.0001f, Time.unscaledDeltaTime));
    }

    private void ResolvePlayer()
    {
        if (Player != null) return;
        GameObject go = GameObject.FindGameObjectWithTag("Player");
        Player = go != null ? go.GetComponent<PlayerCombat>() : null;
        if (Player == null) return;
        SetWeapon(SliceState.weapon);
        look.DressHero(Player);
    }

    private void UpdatePhases()
    {
        RoomManager rooms = RoomManager.Instance;
        if (rooms == null || phases == null || phases.Length == 0) return;
        if (rooms.isRoomActive)
        {
            roomSeenActive = true;
            clearedAt = -1f;
            return;
        }
        if (!roomSeenActive) return;
        if (clearedAt < 0f)
        {
            clearedAt = Time.time;
            return;
        }
        if (Time.time - clearedAt < nextPhaseDelay) return;

        if (Phase + 1 >= phases.Length) Restart();
        else StartPhase(Phase + 1);
    }

    /// <summary>Asamayi gercek oda akisiyla baslatir; oyuncu oldugu yerde kalir.</summary>
    public void StartPhase(int index)
    {
        RoomManager rooms = RoomManager.Instance;
        if (restarting || rooms == null || phases == null || index < 0 || index >= phases.Length) return;
        Phase = index;
        roomSeenActive = false;
        clearedAt = -1f;
        rooms.currentRoomData = phases[index];
        Vector3 keep = Player != null ? Player.transform.position : Vector3.zero;
        rooms.StartRoom(); // oda kurulumu ve oyuncunun tasinmasi ilk kareye kadar eszamanli calisir
        if (Player == null) return;
        Rigidbody2D body = Player.GetComponent<Rigidbody2D>();
        if (body != null) body.position = keep;
        Player.transform.position = keep;
    }

    public void Restart()
    {
        if (restarting) return;
        restarting = true;
        Time.timeScale = 1f;
        if (GameManager.Instance != null) GameManager.Instance.SetState(GameManager.GameState.Gameplay);
#if UNITY_EDITOR
        // Dilim build listesinde degildir; editorde yoluyla yuklenir.
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
            ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(gameObject.scene.path);
#endif
    }

    // ------------------------------------------------------------------ panel eylemleri

    public void SetWeapon(int index)
    {
        if (weapons == null || weapons.Length == 0) return;
        SliceState.weapon = ((index % weapons.Length) + weapons.Length) % weapons.Length;
        WeaponSO weapon = weapons[SliceState.weapon];
        if (Player != null && weapon != null) Player.EquipWeapon(weapon);
    }

    /// <summary>Gercek formu yalniz bellekteki deneme profilinde degistirir (Iblis'te Kanli Kabul calisir).</summary>
    public void SetForm(TempoBladeForm form)
    {
        SliceState.form = form;
        HeroFormState.SetForm(form, false);
        NotifyLook();
    }

    public void NotifyLook()
    {
        ApplyLook();
        OnLookChanged?.Invoke();
    }

    private void ApplyCamera()
    {
        if (stage == null) stage = FindAnyObjectByType<IsoStage>();
        float breath = BreathAngle();
        if (stage != null) stage.extraPitch = breath > 0f ? Iso3DSettings.ElevationDeg - breath : SliceState.ExtraPitch;
        IsoStage.SliceYaw = SliceState.diagonal ? SliceState.DiagonalYaw : 0f;
        IsoStage.SliceZoom = SliceState.diagonal ? SliceState.DiagonalZoom : 1f;
    }

    private const float BreathSeconds = 0.8f; // dalga gecikmesinden (1 sn) kisa: dusman dogmadan biter
    private float breathCalm;                 // 0 dovus acisi, 1 sakin aci
    /// <summary>Dusman geldiginde donus bitmemisse dovus acisina bir karede gecilir; kac kez oldugu (0 olmali).</summary>
    public int BreathSnaps { get; private set; }

    /// <summary>
    /// Otomatik kamera kapaliyken -1 (secilen sabit aci kullanilir). Oda temizlenince sakin aciya, yeni dalga baslayinca dovus acisina doner. Sahnede dusman varken
    /// aci hic degismez: nisan bozulmaz. Yalniz okur; dalga sureleri ve oda akisi degismez.
    /// </summary>
    private float BreathAngle()
    {
        if (!SliceState.breathCamera || SliceState.diagonal || !AstralSlice.Active)
        {
            breathCalm = 0f;
            return -1f;
        }
        bool fighting = false;
        System.Collections.Generic.IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        for (int i = 0; i < enemies.Count && !fighting; i++) fighting = enemies[i] != null && !enemies[i].IsDying;
        if (fighting)
        {
            if (breathCalm > 0f) BreathSnaps++;
            breathCalm = 0f;
        }
        else
        {
            RoomManager rooms = RoomManager.Instance;
            bool calm = rooms != null && roomSeenActive && !rooms.isRoomActive;
            breathCalm = Mathf.MoveTowards(breathCalm, calm ? 1f : 0f, Time.deltaTime / BreathSeconds);
        }
        return Mathf.Lerp(SliceState.FightAngle, SliceState.CalmAngle, Mathf.SmoothStep(0f, 1f, breathCalm));
    }

    private static void HoldTier()
    {
        TempoManager tm = TempoManager.Instance;
        if (SliceState.lockedTier < 0 || tm == null || (int)tm.CurrentTier == SliceState.lockedTier) return;
        tm.SetTempoImmediate(TierValue(tm, SliceState.lockedTier), true);
    }

    /// <summary>Kademenin ortasi; esikler yeniden tanimlanmaz, TempoManager'dan okunur.</summary>
    public static float TierValue(TempoManager tm, int tier)
    {
        switch (tier)
        {
            case 0: return tm.tier1Start * 0.25f;
            case 1: return (tm.tier1Start + tm.tier2Start) * 0.5f;
            case 2: return (tm.tier2Start + tm.tier3Start) * 0.5f;
            default: return (tm.tier3Start + tm.maxTempo) * 0.5f;
        }
    }
}
