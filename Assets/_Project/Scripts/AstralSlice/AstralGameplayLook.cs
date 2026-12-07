using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Entegrasyonun ilk asamasi: Astral gorunumu (kahraman, dort dusman turu, silahlar, efektler, kamera) ana oyunun Gameplay
/// sahnesinde acip kapatir. Her Play'de KAPALI baslar; dilim disinda her sahnede F8 degistirir (AstralLookKey). Secim
/// yalniz o Play boyunca surer. Asama 2: secim acikken kurulan odalar dilim odasidir (AstralRoom); kurulmus oda degismez.
///
/// YALNIZ Unity editorunde vardir. Normal oyuncu build'i Astral pipeline'a gore hazirlanmadigi icin (shader varyantlari
/// ayiklanir) build'e girmez; varliklar da bu yuzden Resources'ta degil, editorde yoluyla yuklenir.
///
/// Yalniz gorunumdur: kayit, oda akisi, form, sahne dosyasi ve savas mekanigi OKUNUR ya da hic kullanilmaz, yazilmaz.
/// Dilimin koku (SliceRoot) burada kullanilmaz: o, kaydi kapatir ve dalgalari kendi yonetir. Eski bir oda surerken acilirsa
/// sis ve zemin yansimasi kapali, kontrast dusuktur; Astral odada dilimin ayarlari aynen kullanilir.
/// </summary>
[DefaultExecutionOrder(-3100)]
[DisallowMultipleComponent]
public class AstralGameplayLook : MonoBehaviour
{
    private const string SceneName = "Gameplay";
    /// <summary>Paket 4: Hub'da da acilir; ortami AstralHub kurar (Duran Saniye).</summary>
    private const string HubScene = "Hub";
    internal const string Root = "Assets/_Project/AstralSlice/";
    internal const string RigPath = Root + "Settings/AstralRig.prefab";
    internal const string CharactersPath = Root + "Data/CharacterVisualCatalog.asset";
    internal const string WeaponsPath = Root + "Data/SliceWeaponCatalog.asset";
    internal const string AnimationsPath = Root + "Animations/AstralCombatAnimationLibrary.asset";
    internal const string TelegraphPath = Root + "Shaders/SliceTelegraph.shader";
    private const float CalmSeconds = 0.8f;
    /// <summary>Eski arenalarda kontrast (dilimde 27).</summary>
    public const float OldArenaContrast = 6f;

    private static AstralGameplayLook instance;

    /// <summary>Gorunum secili mi (F8). Editorde her Play'de kapali, oyun derlemesinde acik baslar.</summary>
    public static bool Wanted { get; private set; }
    /// <summary>Oyun gorunumu sahnede acik mi (derleme yoklamasi).</summary>
    public static bool IsOpen => instance != null && instance.Open;
    /// <summary>Gorunum su an acik mi.</summary>
    public bool Open { get; private set; }

    private AstralLook look;
    private GameObject parts;
    private AstralRenderSettingsSO settings;
    private VolumeProfile profile;
    private PlayerCombat player;
    private IsoStage stage;
    private float stagePitch;
    private bool roomSeen;
    private bool astralRoom; // acilisin ayarlari Astral odaya gore mi
    private float calm; // 0 dovus acisi, 1 sakin aci

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        // Oyuncu (editor Play ya da derleme) yeni gorunumle baslar; F8 eskisine gecirir. Otomatik testler (batchmode)
        // eski gorunumle baslar ve gerekirse F8'e basar: senaryolari bu varsayima gore yazildi.
        Wanted = !Application.isBatchMode;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if ((scene.name != SceneName && scene.name != HubScene) || instance != null) return;
        var go = new GameObject("AstralGameplayLook");
        SceneManager.MoveGameObjectToScene(go, scene); // sahneyle birlikte yok olur
        go.AddComponent<AstralGameplayLook>();
    }

    private void Awake() => instance = this;

    private void Update()
    {
        if (Open && astralRoom != AstralEnvironmentPresent) Leave(); // ayarlar oda turune gore: hemen asagida yeniden acilir
        if (Wanted != Open && SliceRoot.Instance == null)
        {
            if (Wanted) Enter();
            else Leave();
        }
        if (!Open) return;
        if (player == null)
        {
            GameObject go = GameObject.FindGameObjectWithTag("Player");
            player = go != null ? go.GetComponent<PlayerCombat>() : null;
            look.DressHero(player);
        }
        look.DressEnemies(true);
        look.SoftenSweeps();
        look.HideTransitionVeil(true); // nesne sonradan kurulabilir; bulununca bir kez gizlenir
    }

    // Oda bu karenin Update'inde baslamis olabilir: aci, IsoStage kamerayi yerlestirmeden (LateUpdate, sira 10000) yazilir.
    private void LateUpdate()
    {
        if (!Open) return;
        ApplyCamera();
        if (astralRoom) look.ShiftFocus(player);
    }

    /// <summary>F8 ile ayni; test ve menu de kullanabilir.</summary>
    public static void SetWanted(bool on)
    {
        if (Wanted == on) return;
        Wanted = on;
        Debug.Log("[Astral] Ana oyunda yeni gorunum " + (on ? "ACIK" : "KAPALI") + " (F8).");
        AstralLookKey.Show(on);
    }

    private void Enter()
    {
        var rig = AstralAssets.Load<GameObject>(RigPath);
        var characters = AstralAssets.Load<CharacterVisualCatalogSO>(CharactersPath);
        var weapons = AstralAssets.Load<WeaponVisualCatalogSO>(WeaponsPath);
        var animations = AstralAssets.Load<CombatAnimationLibrarySO>(AnimationsPath);
        var telegraph = AstralAssets.Load<Shader>(TelegraphPath);
        AstralRenderScope source = rig != null ? rig.GetComponentInChildren<AstralRenderScope>(true) : null;
        if (source == null || source.settings == null || characters == null || weapons == null || animations == null || telegraph == null)
        {
            Debug.LogWarning("[Astral] Yeni gorunum acilmadi, eski gorunum suruyor. Eksik varlik: rig " + (source != null && source.settings != null)
                             + ", karakter " + (characters != null) + ", silah " + (weapons != null) + ", animasyon " + (animations != null)
                             + ", uyari shader'i " + (telegraph != null), this);
            Wanted = false;
            return;
        }

        astralRoom = AstralEnvironmentPresent;
        // Ayarlarin bellekteki kopyasi: varlik degismez. Astral odada kopya yoktur, dilimin kendi ayarlari kullanilir. Astral zemin yokken yansima kamerasi bosa calisir; sis de dilimden
        // buyuk odalarda kenardaki karakterleri orterdi.
        if (!astralRoom)
        {
            settings = Instantiate(source.settings);
            settings.name = source.settings.name + " (Gameplay)";
            settings.hideFlags = HideFlags.DontSave;
            settings.planarReflection = false;
            settings.fogMax = 0f;
        }
        // Dilimin +27 kontrasti kendi aydinlik zeminine gore ayarli; eski odalarin koyu zemini (39) ve eski modelli
        // dusmanlar yari yariya karariyordu (18). Astral cevre gelene kadar yalniz kontrast dusuk.
        if (!astralRoom)
        {
            profile = CopyProfile(source.settings.volumeProfile);
            settings.volumeProfile = profile;
        }

        look = new AstralLook(characters, weapons, animations);
        look.Open(gameObject);
        AstralSlice.SetActive(true);

        // Parcalar kapaliyken kurulur: OnEnable calistiginda kapi, ayarlar ve shader hazirdir.
        parts = new GameObject("AstralGameplayParts");
        parts.SetActive(false);
        parts.transform.SetParent(transform, false);
        GameObject copy = Instantiate(rig, parts.transform);
        if (!astralRoom) copy.GetComponentInChildren<AstralRenderScope>(true).settings = settings;
        parts.AddComponent<SliceTelegraphs>().shader = telegraph;
        parts.AddComponent<SliceClashSpacing>();
        parts.SetActive(true);

        EnemyBase.OnAnyEnemyKilled += AstralLook.HideDeadRing;
        Open = true;
        calm = 0f;
        roomSeen = false;
    }

    /// <summary>Astral ortam (dilim odasi ya da Hub) var mi: varsa dilimin isik ve sis ayarlari aynen kullanilir.</summary>
    private static bool AstralEnvironmentPresent => AstralRoom.Current != null || AstralHub.Current != null;

    private void Leave()
    {
        if (!Open) return;
        Open = false;
        EnemyBase.OnAnyEnemyKilled -= AstralLook.HideDeadRing;
        look.HideTransitionVeil(false);
        if (stage != null) stage.extraPitch = stagePitch;
        stage = null;
        if (astralRoom && SliceRoot.Instance == null) IsoStage.SliceFocusShift = Vector2.zero;
        player = null;
        if (parts != null)
        {
            parts.SetActive(false); // pipeline, Volume ve ortam hemen geri yuklenir
            Destroy(parts);
        }
        parts = null;
        // Yeni bir Gameplay ya da dilim coktan actiysa onun kapisina ve kataloglarina dokunma.
        if (instance == this && SliceRoot.Instance == null)
        {
            look.Close();
            AstralSlice.SetActive(false);
        }
        look = null;
        if (settings != null) Destroy(settings);
        settings = null;
        if (profile != null)
        {
            foreach (VolumeComponent c in profile.components) Destroy(c);
            Destroy(profile);
        }
        profile = null;
    }

    // Instantiate(profil) bilesenleri PAYLASIR ve degisiklik varliga yazilirdi: her bilesen ayri kopyalanir.
    private static VolumeProfile CopyProfile(VolumeProfile source)
    {
        if (source == null) return null;
        var copy = ScriptableObject.CreateInstance<VolumeProfile>();
        copy.name = source.name + " (Gameplay)";
        copy.hideFlags = HideFlags.DontSave;
        foreach (VolumeComponent c in source.components)
        {
            if (c == null) continue;
            VolumeComponent own = Instantiate(c);
            own.hideFlags = HideFlags.DontSave;
            if (own is ColorAdjustments color) color.contrast.Override(OldArenaContrast);
            copy.components.Add(own);
        }
        return copy;
    }

    private void OnDestroy()
    {
        Leave();
        if (instance == this) instance = null;
    }

    /// <summary>
    /// Oda temizken 30, oda etkinken ya da sahnede dusman varken 40 derece. Bazi odalarda dusman 0,2 sn'de dogar; dilimdeki
    /// 0,8 sn'lik donus yetismez. Yeni oda baslarken oyuncu zaten baska yere tasindigi icin aci AYNI karede 40'a gecer.
    /// Yalniz okur: oda akisi ve dalga sureleri degismez.
    /// </summary>
    private void ApplyCamera()
    {
        if (stage == null)
        {
            stage = FindAnyObjectByType<IsoStage>();
            if (stage == null) return;
            stagePitch = stage.extraPitch;
        }
        bool fighting = false;
        System.Collections.Generic.IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        for (int i = 0; i < enemies.Count && !fighting; i++) fighting = enemies[i] != null && !enemies[i].IsDying;
        RoomManager rooms = RoomManager.Instance;
        bool active = rooms != null && rooms.isRoomActive;
        roomSeen |= active;
        calm = fighting || active || !roomSeen ? 0f : Mathf.MoveTowards(calm, 1f, Time.deltaTime / CalmSeconds);
        if (AstralHub.Current != null) calm = 1f; // Hub'da dovus yok: sakin aci
        float angle = Mathf.Lerp(SliceState.FightAngle, SliceState.CalmAngle, Mathf.SmoothStep(0f, 1f, calm));
        stage.extraPitch = Iso3DSettings.ElevationDeg - angle;
    }
}
