#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Paket 4 (YALNIZ editor): yeni gorunum seciliyken (F8) Hub "Duran Saniye" ortamiyla cizilir. Hub kirilmanin donmus
/// anidir: istasyonlar donmus parcalarin uzerinde, baslatma noktasi patlamanin merkezidir.
///
/// Sahne dosyasi degismez. Acikken: eski 2.5D arena ve istasyonlarin eski modelleri cizilmez, etkilesimler (HubInteractable)
/// ve dogus noktasi yeni istasyonlara tasinir, eski duvarlar yerine ortamin yurunebilir alani ve engelleri carpisir.
/// Kapaninca hepsi ilk haline doner. Etkilesimlerin kendisi, kayit ve dukkan/demirci akisi degismez; kayit yalniz OKUNUR:
/// - dayIndex: donmus an her gunle biraz ilerler (parcalar merkezden uzaklasir, en cok DriftDays gunde DriftMeters);
/// - humanHeartAwakened: insan yarisi uyanir (canin altin yarisina sicak isik, insan heykelinin isigi guclenir);
/// - Baslat: HubManager.RunStartHook ile sahne gecisinden once ~1 sn an cozulur (parcalar savrulur, yarik parlar).
/// Eski Hub tek ekrana sigar, kamerasi sabittir (govdesiz CinemachineCamera); yeni ortam 28 m genisliktir: acikken kameraya
/// savas sahnesindeki takip (PositionComposer, ayni degerler) eklenir, kapaninca kaldirilir ve kamera eski yerine doner.
/// </summary>
[DefaultExecutionOrder(-3050)] // AstralGameplayLook'tan (-3100) sonra: kapi ayni karede okunur
[DisallowMultipleComponent]
public class AstralHub : MonoBehaviour
{
    private const string SceneName = "Hub";
    private const string Root = "Assets/_Project/AstralSlice/";
    private const string EnvironmentPath = Root + "Prefabs/AstralHubEnvironment.prefab";
    private const string MaskPath = Root + "Shaders/SliceGroundMask.shader";
    private const string Kit = "Assets/_Project/Art/Generated/Environment/astral_gothic/Models/";
    private const float WallThickness = 3f;

    public const float UnfreezeSeconds = 1f;
    public const int DriftDays = 30;
    public const float DriftMeters = 1.2f;
    private static readonly Color WakeColor = new Color(1f, 0.79f, 0.54f);

    /// <summary>Hub sahnesindeki ornek (gorunum kapaliyken de vardir).</summary>
    public static AstralHub Current { get; private set; }

    /// <summary>Yeni ortam su an cizili mi.</summary>
    public bool Modern => modern == true;
    public bool Unfreezing { get; private set; }
    public AstralHubData Data { get; private set; }
    public Transform Environment => environment != null ? environment.transform : null;
    /// <summary>Uygulanan donmus an ilerlemesi (0..1) ve gun.</summary>
    public float Drift { get; private set; }
    public int DriftDay { get; private set; }
    public bool HumanAwake { get; private set; }
    /// <summary>Kaydin dogus degil, oyuncunun yeni ortama tasindigi son nokta (test okur).</summary>
    public Vector2 LastPlacement { get; private set; }

    private GameObject extras, environment, walls;
    private bool? modern;
    private bool broken; // varlik eksik: eski Hub surer
    private readonly List<(HubInteractable item, Vector3 position)> moved = new List<(HubInteractable, Vector3)>();
    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    private readonly List<Light> hiddenLights = new List<Light>();
    private readonly List<Collider2D> legacyWalls = new List<Collider2D>();
    private CinemachineCamera vcam;
    private CinemachinePositionComposer follow;
    private Vector3 cameraWas;
    private Transform spawnPoint;
    private Vector3 spawnWas;
    private PlayerController placed;
    private readonly List<(Transform holder, AstralEnvironment.Mover mover, Vector3 rest, Vector3 away)> frozen =
        new List<(Transform, AstralEnvironment.Mover, Vector3, Vector3)>();
    private readonly List<(Light light, float intensity)> riftLights = new List<(Light, float)>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Current = null;
        HubManager.RunStartHook = null;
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
        if (scene.name != SceneName || Current != null) return;
        var go = new GameObject("AstralHub (editor)");
        SceneManager.MoveGameObjectToScene(go, scene); // sahneyle birlikte yok olur
        go.AddComponent<AstralHub>();
    }

    private void Awake()
    {
        Current = this;
        HubManager.RunStartHook = Defer;
    }

    private void OnDestroy()
    {
        if (HubManager.RunStartHook == (Func<Action, bool>)Defer) HubManager.RunStartHook = null;
        if (Current != this) return;
        Current = null;
        if (modern == true && SliceRoot.Instance == null) IsoStage.SliceGroundClip = null;
    }

    private void Update()
    {
        bool want = AstralSlice.Active && SliceRoot.Instance == null && !broken;
        if (modern != want && !Unfreezing) Apply(want);
        if (modern != true) return;
        HideLegacy(); // eski arena ve istasyon modelleri bir kare sonra kurulabilir
        PlacePlayer();
    }

    // ------------------------------------------------------------------ ac / kapa

    private void Apply(bool on)
    {
        if (on && extras == null && !Build())
        {
            broken = true;
            modern = false;
            Debug.LogWarning("[Astral] Hub ortami kurulamadi (eksik varlik): eski Hub suruyor. Menu: TempoBlade/Astral/Hub Ortamini Kur.");
            return;
        }
        modern = on;
        if (extras != null)
        {
            bool first = !extras.activeSelf && frozen.Count == 0;
            extras.SetActive(on); // AstralEnvironment.Awake hareketlilerin dinlenme yerini burada okur
            if (on && first) Prepare();
        }
        if (walls != null) walls.SetActive(on);
        IsoStage.SliceGroundClip = on ? Data.groundArea : (Rect?)null;

        if (on) MoveStations();
        else RestoreStations();
        FollowCamera(on);
        placed = null; // acilista oyuncu yeni dogus noktasina, kapanista eskisine tasinir
        if (!on) ReturnPlayer();
    }

    private bool Build()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnvironmentPath);
        var mask = AssetDatabase.LoadAssetAtPath<Shader>(MaskPath);
        var left = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "Fore_L_Bough.fbx");
        var right = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "Fore_R_Crystal.fbx");
        AstralHubData data = prefab != null ? prefab.GetComponent<AstralHubData>() : null;
        if (data == null || mask == null || left == null || right == null || data.walkable == null || data.walkable.Length < 3
            || data.stations == null) return false;

        // Kapaliyken kurulur: OnEnable'lar gorunum kapisi belli olduktan sonra calisir.
        extras = new GameObject("AstralHubExtras");
        extras.SetActive(false);
        extras.transform.SetParent(transform, false);
        environment = Instantiate(prefab, extras.transform); // durusunu AstralEnvironment.Awake verir
        environment.name = "AstralHubEnvironment";
        AstralEnvironment.ApplyPose(environment.transform);
        Data = environment.GetComponent<AstralHubData>();

        SliceGroundMask ground = extras.AddComponent<SliceGroundMask>();
        ground.shader = mask;
        ground.outline = Data.walkableScene;
        AstralForeground foreground = extras.AddComponent<AstralForeground>(); // degerler AstralRoom ile ayni
        foreground.leftPrefab = left;
        foreground.rightPrefab = right;
        foreground.distance = 6f;
        foreground.fadeOut = 7f;
        foreground.fadeIn = 1.8f;
        foreground.margin = 0.025f;

        walls = BuildWalls(Data);
        walls.transform.SetParent(transform, false);
        walls.SetActive(false);
        return true;
    }

    /// <summary>Dilim odasiyla ayni kurgu: yurunebilir alanin kutusu kalin duvarlarla, kose kesikleri ve istasyonlar engelle.</summary>
    private static GameObject BuildWalls(AstralHubData data)
    {
        var root = new GameObject("AstralHubWalls");
        int layer = Mathf.Max(0, LayerMask.NameToLayer("Environment"));
        Vector2 min = data.walkable[0], max = data.walkable[0];
        foreach (Vector2 p in data.walkable)
        {
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }
        Vector2 c = (min + max) * 0.5f, size = max - min;
        float t = WallThickness;
        Wall(root.transform, "TopWall", new Vector2(c.x, max.y + t * 0.5f), new Vector2(size.x + 2f * t, t), layer);
        Wall(root.transform, "BottomWall", new Vector2(c.x, min.y - t * 0.5f), new Vector2(size.x + 2f * t, t), layer);
        Wall(root.transform, "LeftWall", new Vector2(min.x - t * 0.5f, c.y), new Vector2(t, size.y), layer);
        Wall(root.transform, "RightWall", new Vector2(max.x + t * 0.5f, c.y), new Vector2(t, size.y), layer);
        if (data.blockers != null)
            for (int i = 0; i < data.blockers.Length; i++)
            {
                if (data.blockers[i]?.points == null || data.blockers[i].points.Length < 3) continue;
                var go = new GameObject("Blocker_" + (i + 1)) { layer = layer };
                go.transform.SetParent(root.transform, false);
                go.AddComponent<PolygonCollider2D>().SetPath(0, data.blockers[i].points);
            }
        return root;
    }

    private static void Wall(Transform parent, string name, Vector2 at, Vector2 size, int layer)
    {
        var go = new GameObject(name) { layer = layer };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.AddComponent<BoxCollider2D>().size = size;
    }

    // ------------------------------------------------------------------ eski Hub

    private void HideLegacy()
    {
        HubManager manager = HubManager.Instance;
        if (manager == null) return;
        Transform arena = manager.transform.Find("Arena3D"); // Iso3DArena bir kare sonra kurar
        if (arena != null && arena.gameObject.activeSelf)
        {
            arena.gameObject.SetActive(false);
            legacyArena = arena.gameObject;
        }
        Transform old = manager.transform.Find("HubRuntimeWalls");
        if (old != null)
            foreach (Collider2D col in old.GetComponentsInChildren<Collider2D>(true))
                if (col.enabled)
                {
                    col.enabled = false;
                    legacyWalls.Add(col);
                }
        foreach (var pair in moved) HideModel(pair.item);
    }

    private GameObject legacyArena;

    private void HideModel(HubInteractable item)
    {
        if (item == null) return;
        foreach (Renderer r in item.GetComponentsInChildren<Renderer>(true))
            if (!r.forceRenderingOff)
            {
                r.forceRenderingOff = true;
                hiddenRenderers.Add(r);
            }
        foreach (Light l in item.GetComponentsInChildren<Light>(true))
            if (l.enabled)
            {
                l.enabled = false;
                hiddenLights.Add(l);
            }
    }

    private void MoveStations()
    {
        moved.Clear();
        foreach (HubInteractable item in FindObjectsByType<HubInteractable>(FindObjectsSortMode.None))
        {
            if (item.gameObject.scene != gameObject.scene || !TryStation(item.interactionType, out Vector2 at)) continue;
            moved.Add((item, item.transform.position));
            item.transform.position = new Vector3(at.x, at.y, item.transform.position.z);
            HideModel(item);
        }
        PlayerSpawnPoint spawn = FindAnyObjectByType<PlayerSpawnPoint>();
        if (spawn != null && spawn.gameObject.scene == gameObject.scene)
        {
            spawnPoint = spawn.transform;
            spawnWas = spawnPoint.position;
            spawnPoint.position = new Vector3(Data.spawn.x, Data.spawn.y, spawnWas.z);
        }
    }

    private void RestoreStations()
    {
        foreach (var pair in moved)
            if (pair.item != null) pair.item.transform.position = pair.position;
        moved.Clear();
        foreach (Renderer r in hiddenRenderers)
            if (r != null) r.forceRenderingOff = false;
        hiddenRenderers.Clear();
        foreach (Light l in hiddenLights)
            if (l != null) l.enabled = true;
        hiddenLights.Clear();
        foreach (Collider2D col in legacyWalls)
            if (col != null) col.enabled = true;
        legacyWalls.Clear();
        if (legacyArena != null) legacyArena.SetActive(true);
        legacyArena = null;
        if (spawnPoint != null) spawnPoint.position = spawnWas;
    }

    /// <summary>Savas sahnesinin (Gameplay) kamera takibiyle ayni: olu bolge 0,2, sonumleme 1, kamera derinligi korunur.</summary>
    private void FollowCamera(bool on)
    {
        if (on)
        {
            if (vcam == null) vcam = FindAnyObjectByType<CinemachineCamera>();
            if (vcam == null || vcam.gameObject.scene != gameObject.scene || vcam.GetComponent<CinemachinePositionComposer>() != null) return;
            cameraWas = vcam.transform.position;
            follow = vcam.gameObject.AddComponent<CinemachinePositionComposer>();
            Transform target = vcam.Follow;
            follow.CameraDistance = target != null ? Mathf.Max(1f, target.position.z - cameraWas.z) : 10f;
            follow.Composition.DeadZone.Enabled = true;
            follow.Composition.DeadZone.Size = new Vector2(0.2f, 0.2f);
            follow.Damping = Vector3.one;
            follow.CenterOnActivate = true;
            vcam.PreviousStateIsValid = false;
            return;
        }
        if (follow != null)
        {
            Destroy(follow);
            follow = null;
            if (vcam != null)
            {
                vcam.transform.position = cameraWas;
                vcam.PreviousStateIsValid = false;
            }
        }
    }

    public bool TryStation(HubInteractable.InteractionType type, out Vector2 point)
    {
        point = default;
        if (Data == null || Data.stations == null) return false;
        foreach (AstralHubData.Station s in Data.stations)
            if (s.type == type)
            {
                point = s.point;
                return true;
            }
        return false;
    }

    // Oyuncu eski Hub'in dogus noktasinda dogar (sahne degismez): yeni ortamda yildiza alinir. Kapanista eski noktaya doner.
    private void PlacePlayer()
    {
        PlayerController player = FindAnyObjectByType<PlayerController>();
        if (player == null || player == placed) return;
        placed = player;
        Teleport(player, Data.spawn);
        LastPlacement = Data.spawn;
    }

    private void ReturnPlayer()
    {
        PlayerController player = FindAnyObjectByType<PlayerController>();
        if (player == null || spawnPoint == null) return;
        Teleport(player, spawnWas);
        LastPlacement = spawnWas;
    }

    private static void Teleport(PlayerController player, Vector2 at)
    {
        Rigidbody2D body = player.GetComponent<Rigidbody2D>();
        if (body != null)
        {
            body.position = at;
            body.linearVelocity = Vector2.zero;
        }
        player.transform.position = new Vector3(at.x, at.y, player.transform.position.z);
        CinemachineCamera cam = FindAnyObjectByType<CinemachineCamera>();
        if (cam != null) cam.PreviousStateIsValid = false; // isinlanma: kamera kaymadan yeni yere oturur
    }

    // ------------------------------------------------------------------ donmus an: gun, insan kalbi, cozulme

    private void Prepare()
    {
        var movers = new Dictionary<Transform, AstralEnvironment.Mover>();
        AstralEnvironment env = environment.GetComponent<AstralEnvironment>();
        if (env != null)
            foreach (AstralEnvironment.Mover m in env.movers)
                if (m.target != null) movers[m.target] = m;
        Transform group = environment.transform.Find("Group_frozen");
        if (group != null)
            foreach (Transform holder in group)
            {
                Vector3 away = holder.localPosition - Data.epicenter;
                away.y = 0f;
                away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.forward;
                movers.TryGetValue(holder, out AstralEnvironment.Mover mover);
                frozen.Add((holder, mover, mover != null ? mover.restPosition : holder.localPosition, away));
            }
        Transform lights = environment.transform.Find("Lights");
        foreach (string name in new[] { "Light_epicenter", "Light_epicenterHigh" })
        {
            Light l = lights != null ? lights.Find(name)?.GetComponent<Light>() : null;
            if (l != null) riftLights.Add((l, l.intensity));
        }

        SaveData save = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        DriftDay = save != null ? Mathf.Max(0, save.dayIndex) : 0;
        Drift = Mathf.Clamp01(DriftDay / (float)DriftDays);
        foreach (var f in frozen) SetFrozen(f, f.rest + f.away * (DriftMeters * Drift) + Vector3.up * (0.25f * Drift), Quaternion.identity);

        HumanAwake = save != null && save.humanHeartAwakened;
        if (HumanAwake) Wake(lights);
    }

    private static void SetFrozen((Transform holder, AstralEnvironment.Mover mover, Vector3 rest, Vector3 away) f, Vector3 at, Quaternion turn)
    {
        if (f.holder == null) return;
        if (f.mover != null)
        {
            f.mover.restPosition = at; // AstralEnvironment her kare dinlenme yerinden yazar
            if (turn != Quaternion.identity) f.mover.restRotation = f.mover.restRotation * turn;
            return;
        }
        f.holder.localPosition = at;
        if (turn != Quaternion.identity) f.holder.localRotation = f.holder.localRotation * turn;
    }

    private void Wake(Transform lights)
    {
        // Canin altin (insan) yarisi sagdadir: o yana, cani one dogru aydinlatan sicak isik.
        var go = new GameObject("Light_humanWake");
        go.transform.SetParent(lights != null ? lights : environment.transform, false);
        go.transform.localPosition = Data.bell + new Vector3(1.3f, 2.6f, -1.2f);
        Light wake = go.AddComponent<Light>();
        wake.type = LightType.Point;
        wake.color = WakeColor;
        wake.intensity = 9f;
        wake.range = 7.5f;
        wake.shadows = LightShadows.None;
        Light statue = lights != null ? lights.Find("Light_statue")?.GetComponent<Light>() : null;
        if (statue != null) statue.intensity *= 1.4f;
    }

    /// <summary>HubManager.StartRun: yeni ortam aciksa an once cozulur, sahne gecisi sonra baslar.</summary>
    private bool Defer(Action begin)
    {
        if (modern != true || Unfreezing || !isActiveAndEnabled) return false;
        StartCoroutine(Unfreeze(begin));
        return true;
    }

    private IEnumerator Unfreeze(Action begin)
    {
        Unfreezing = true;
        var spins = new List<Quaternion>();
        var random = new System.Random(DriftDay * 7919 + 13);
        foreach (var unused in frozen)
            spins.Add(Quaternion.AngleAxis((float)(random.NextDouble() * 50.0 + 25.0),
                new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble(), (float)random.NextDouble() - 0.5f).normalized));
        var start = new List<(Vector3 position, Quaternion rotation)>();
        foreach (var f in frozen)
            start.Add(f.mover != null ? (f.mover.restPosition, f.mover.restRotation)
                : (f.holder != null ? f.holder.localPosition : Vector3.zero, f.holder != null ? f.holder.localRotation : Quaternion.identity));

        for (float t = 0f; t < UnfreezeSeconds; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / UnfreezeSeconds);
            float push = k * k * 3.5f, lift = k * 1.2f;
            for (int i = 0; i < frozen.Count; i++)
            {
                var f = frozen[i];
                if (f.holder == null) continue;
                Vector3 at = start[i].position + f.away * push + Vector3.up * lift;
                Quaternion rot = start[i].rotation * Quaternion.Slerp(Quaternion.identity, spins[i], k);
                if (f.mover != null)
                {
                    f.mover.restPosition = at;
                    f.mover.restRotation = rot;
                }
                else
                {
                    f.holder.localPosition = at;
                    f.holder.localRotation = rot;
                }
            }
            foreach (var (light, intensity) in riftLights)
                if (light != null) light.intensity = intensity * (1f + 3f * k);
            yield return null;
        }
        begin?.Invoke(); // sahne gecisi: bu nesne sahneyle birlikte yok olur
    }
}
#endif
