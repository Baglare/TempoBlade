#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Entegrasyon asama 2 (YALNIZ editor): yeni gorunum seciliyken kurulan HER oda Astral odadir. RoomManager.RoomBuilder
/// baglantisiyla calisir; oda verisi, dalgalar, oduller, kapi mantigi ve kayit degismez. Secim yalniz oda KURULURKEN okunur:
/// dovus ortasinda F8 yalniz gorunumu degistirir.
///
/// Paket 5: oda verisinin adi AstralArenaCatalog'da bir arenaya eslenmisse oda o arenanin verisinden (AstralArenaData)
/// kurulur: carpisma, kapilar, dogus noktalari ve etkilesimli nesneler arenaya ozgudur. Eslesmesi olmayan oda dilimin
/// 32x18 arenasini (SliceRoom + AstralEnvironment, sol arka capraz revakta uc kapi) kullanir.
///
/// Kapilar oyunun kendi Door.prefab'idir (RewardDoor); yeni gorunumde yerlerine AstralSeal cizilir. Yonler odanin kendi
/// kapilarindan AYNEN alinir: sonraki odanin dogus noktasini belirler. Boss odalarinin eski prefab'inda kapi yoktur; burada
/// onlar da arenanin kapilarini alir. Kapilari yine yalniz RoomManager acar (kosu bittiyse hic acilmaz).
/// </summary>
[DefaultExecutionOrder(-3000)] // AstralGameplayLook'tan (-3100) sonra: kapi ayni karede okunur
[DisallowMultipleComponent]
public partial class AstralRoom : MonoBehaviour
{
    private const string Root = "Assets/_Project/AstralSlice/";
    private const string Kit = "Assets/_Project/Art/Generated/Environment/astral_gothic/Models/";
    private const string RoomPath = Root + "Prefabs/SliceRoom.prefab";
    private const string EnvironmentPath = Root + "Prefabs/AstralEnvironment.prefab";
    private const string MaskPath = Root + "Shaders/SliceGroundMask.shader";
    private const string DoorPath = "Assets/_Project/Prefabs/Rooms/Door.prefab";
    private const string ArenaKitPath = "Assets/_Project/Art/Models/Arena/ArenaKit.fbx";
    private const float WallThickness = 3f;

    /// <summary>Oyuncunun dogdugu yere bundan yakin dusman dogus noktasi kullanilmaz.</summary>
    public const float SpawnClearance = 5.5f;
    /// <summary>Kapiya bundan yakin dusman dogus noktasi kullanilmaz.</summary>
    public const float DoorClearance = 3f;
    /// <summary>Dilim arenasi, tek dogus noktali odalar (boss): eski odadakiyle ayni baslangic mesafesi (~8,5), ortada.</summary>
    public static readonly Vector2 BossSpawn = new Vector2(0f, 1f);
    private static readonly Vector2 DoorBox = new Vector2(1.9f, 1.3f);

    /// <summary>Dilim arenasinin yurunebilir alani (x, z metre), zemin alani ve kemer gozleri: astral_slice.layout.json ile ayni.</summary>
    public static readonly Vector2[] SliceOutline =
    {
        new Vector2(-16f, -15.691f), new Vector2(10f, -15.691f), new Vector2(16f, -9.691f),
        new Vector2(16f, 15.691f), new Vector2(-5f, 15.691f), new Vector2(-16f, 4.691f)
    };
    private static readonly Rect SliceGroundArea = new Rect(-17.75f, -10.003747f, 35.5f, 20.007494f);
    /// <summary>Dilim arenasinda muhurlerin durdugu uc kemer gozunun merkezi (x, z). Sol arka capraz revak; yonu (1, -1).</summary>
    private static readonly Vector2[] SliceBays = { new Vector2(-12.8f, 9.7f), new Vector2(-10f, 12.5f), new Vector2(-7.1f, 15.4f) };
    private static readonly Vector3 SliceInward = new Vector3(1f, 0f, -1f).normalized;

    /// <summary>Su anki oda Astral oda mi (degilse null).</summary>
    public static AstralRoom Current { get; private set; }

    public RewardDoor[] Doors { get; private set; }
    public IReadOnlyList<AstralSeal> Seals => seals;
    /// <summary>Son olen dusmanin oyun konumu: zemindeki catlaklar buradan baslar.</summary>
    public Vector2 LastKill { get; private set; }
    /// <summary>Bu odanin arenasi (dilim arenasiysa null).</summary>
    public AstralArenaData Arena { get; private set; }
    /// <summary>Yurunebilir alan, sahne uzayi (x, z metre).</summary>
    public Vector2[] SceneOutline { get; private set; }
    /// <summary>Etkilesimli nesneler ve yarik (yalniz arenada).</summary>
    public AstralArenaProps Props { get; private set; }

    private readonly List<AstralSeal> seals = new List<AstralSeal>();
    private readonly List<Renderer> doorRenderers = new List<Renderer>();
    private readonly List<Light> doorLights = new List<Light>();
    private readonly List<Vector2> doorPoints = new List<Vector2>();
    private readonly List<(Vector3 bay, Vector3 inward)> doorBays = new List<(Vector3, Vector3)>();
    private GameObject environment, extras, legacy, kit;
    private Rect groundArea;
    private Vector2 legacySize = new Vector2(32f, 18f);
    private bool? modern;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Current = null;
        RoomManager.RoomBuilder = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap() => RoomManager.RoomBuilder = Build;

    /// <summary>Oyun duzlemi (x, y) -> sahne uzayi (x, 0, z).</summary>
    public static Vector3 ToScene(Vector2 p) => AstralArenaData.ToScene(p);

    private static Vector2 ToGameplay(Vector3 s) => AstralArenaData.ToGameplay(s.x, s.z);

    /// <summary>Kapi tetiginin merkezi (oyun duzlemi).</summary>
    public Vector2 DoorPoint(int door) => doorPoints[door];

    /// <summary>Kapinin odaya bakan yonu, oyun duzlemi (birim).</summary>
    public Vector2 DoorInward(int door) => ToGameplay(doorBays[door].inward).normalized;

    /// <summary>Dilim arenasinda kapi tetigi: kemer gozunun onundeki yurunebilir kenar, biraz iceride.</summary>
    private static Vector2 SliceDoorPoint(int bay)
    {
        var at = new Vector3(SliceBays[bay].x, 0f, SliceBays[bay].y);
        Vector2 a = SliceOutline[4], b = SliceOutline[5]; // capraz kenar
        Vector2 edge = (b - a).normalized;
        Vector2 foot = a + edge * Vector2.Dot(new Vector2(at.x, at.z) - a, edge);
        return ToGameplay(new Vector3(foot.x, 0f, foot.y) + SliceInward * 0.25f);
    }

    private static GameObject Build(RoomSO data)
    {
        if (!AstralGameplayLook.Wanted || SliceRoot.Instance != null || RoomManager.Instance == null
            || RoomManager.Instance.gameObject.scene.name != "Gameplay") return null;
        var catalog = AssetDatabase.LoadAssetAtPath<AstralArenaCatalog>(AstralArenaCatalog.AssetPath);
        GameObject arenaPrefab = catalog != null ? catalog.Find(data.name) : null;
        AstralArenaData arena = arenaPrefab != null ? arenaPrefab.GetComponent<AstralArenaData>() : null;
        if (arenaPrefab != null && arena == null) Debug.LogWarning("[Astral] " + data.name + " arenasinda veri yok, dilim arenasi kullaniliyor.");

        var roomPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoomPath);
        var environmentPrefab = arena != null ? arenaPrefab : AssetDatabase.LoadAssetAtPath<GameObject>(EnvironmentPath);
        var doorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DoorPath);
        var mask = AssetDatabase.LoadAssetAtPath<Shader>(MaskPath);
        var left = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "Fore_L_Bough.fbx");
        var right = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "Fore_R_Crystal.fbx");
        var arenaKit = AssetDatabase.LoadAssetAtPath<GameObject>(ArenaKitPath);
        if ((arena == null && (roomPrefab == null || roomPrefab.GetComponent<RoomLayout>() == null)) || environmentPrefab == null
            || doorPrefab == null || doorPrefab.GetComponent<RewardDoor>() == null || mask == null || left == null || right == null
            || arenaKit == null)
        {
            Debug.LogWarning("[Astral] Astral oda kurulamadi (eksik varlik), odanin kendi prefab'i kullaniliyor.");
            return null;
        }

        GameObject go = arena != null ? BuildArenaRoom(arena) : Instantiate(roomPrefab, Vector3.zero, Quaternion.identity);
        go.name = "AstralRoom (" + data.name + ")";
        AstralRoom room = go.AddComponent<AstralRoom>();
        room.kit = arenaKit;
        room.Arena = arena;
        RoomLayout original = data.roomPrefab != null ? data.roomPrefab.GetComponent<RoomLayout>() : null;
        if (arena != null) room.PlanArena(arena);
        else room.PlanSlice();
        room.Arrange(go.GetComponent<RoomLayout>(), original, doorPrefab);
        room.Dress(environmentPrefab, mask, left, right);
        Current = room;
        return go;
    }

    // ------------------------------------------------------------------ yerlesim

    private void PlanSlice()
    {
        SceneOutline = SliceOutline;
        groundArea = SliceGroundArea;
        legacySize = new Vector2(32f, 18f);
        for (int i = 0; i < SliceBays.Length; i++)
        {
            doorPoints.Add(SliceDoorPoint(i));
            doorBays.Add((new Vector3(SliceBays[i].x, 0f, SliceBays[i].y), SliceInward));
        }
    }

    private void PlanArena(AstralArenaData arena)
    {
        SceneOutline = arena.walkableScene;
        groundArea = arena.groundArea;
        legacySize = Bounds(arena.walkable).size;
        foreach (AstralArenaData.Door door in arena.doors)
        {
            doorPoints.Add(door.point);
            doorBays.Add((door.bay, door.inward));
        }
    }

    /// <summary>Arenanin carpisma kutusu: yurunebilir alanin cevresinde dort duvar, yerlesimdeki engeller (kose kesikleri dahil).</summary>
    private static GameObject BuildArenaRoom(AstralArenaData arena)
    {
        var go = new GameObject("AstralArenaRoom");
        RoomLayout layout = go.AddComponent<RoomLayout>();
        PopulateArena(go, layout, arena);
        return go;
    }

    /// <summary>Arena verisinden carpisma ve noktalar (Hat 3F: dovus ortasindaki arena degisimi ayni nesneye yeniden kurar).</summary>
    private static void PopulateArena(GameObject go, RoomLayout layout, AstralArenaData arena)
    {
        int layer = Mathf.Max(0, LayerMask.NameToLayer("Environment"));
        Rect box = Bounds(arena.walkable);
        Vector2 c = box.center, size = box.size;
        float t = WallThickness;
        Wall(go.transform, "TopWall", new Vector2(c.x, box.yMax + t * 0.5f), new Vector2(size.x + 2f * t, t), layer);
        Wall(go.transform, "BottomWall", new Vector2(c.x, box.yMin - t * 0.5f), new Vector2(size.x + 2f * t, t), layer);
        Wall(go.transform, "LeftWall", new Vector2(box.xMin - t * 0.5f, c.y), new Vector2(t, size.y), layer);
        Wall(go.transform, "RightWall", new Vector2(box.xMax + t * 0.5f, c.y), new Vector2(t, size.y), layer);
        for (int i = 0; i < arena.blockers.Length; i++)
        {
            AstralArenaData.Polygon polygon = arena.blockers[i];
            if (polygon == null || polygon.points == null || polygon.points.Length < 3) continue;
            var blocker = new GameObject("Blocker_" + i + "_" + polygon.reason) { layer = layer };
            blocker.transform.SetParent(go.transform, false);
            blocker.AddComponent<PolygonCollider2D>().SetPath(0, polygon.points);
            // Yarik bir bosluktur: oyuncu, Dash ve dusman gecemez (kati engel), mermi ve nisan uzerinden gecer.
            if (polygon.reason == "rift") blocker.AddComponent<ProjectilePassThrough>();
        }
        layout.playerStartPoint = Point(go.transform, "PlayerStart", arena.start);
        var spawns = new List<Transform>();
        foreach (Vector2 p in arena.spawns) spawns.Add(Point(go.transform, "EnemySpawn_" + (spawns.Count + 1), p));
        layout.enemySpawnPoints = spawns.ToArray();
        layout.rewardDoors = new RewardDoor[0];
    }

    private static void Wall(Transform parent, string name, Vector2 at, Vector2 size, int layer)
    {
        var go = new GameObject(name) { layer = layer };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.AddComponent<BoxCollider2D>().size = size;
    }

    private static Transform Point(Transform parent, string name, Vector2 at)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = at;
        return t;
    }

    private static Rect Bounds(Vector2[] points)
    {
        Vector2 min = points[0], max = points[0];
        foreach (Vector2 p in points)
        {
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private void Arrange(RoomLayout layout, RoomLayout original, GameObject doorPrefab)
    {
        Vector2 start = layout.playerStartPoint.position;
        bool single = original != null && original.enemySpawnPoints != null && original.enemySpawnPoints.Length == 1;
        var spawns = new List<Transform>();
        if (single)
        {
            var point = new GameObject("BossSpawn").transform;
            point.SetParent(transform, false);
            point.localPosition = Arena != null ? Arena.bossSpawn : BossSpawn;
            spawns.Add(point);
        }
        else
        {
            foreach (Transform t in layout.enemySpawnPoints)
                if (t != null && Vector2.Distance(t.position, start) >= SpawnClearance && ClearOfDoors(t.position)) spawns.Add(t);
        }
        layout.enemySpawnPoints = spawns.ToArray();

        RewardDoor[] old = original != null && original.rewardDoors != null ? original.rewardDoors : new RewardDoor[0];
        Doors = new RewardDoor[doorPoints.Count];
        for (int i = 0; i < Doors.Length; i++)
        {
            GameObject go = Instantiate(doorPrefab, transform);
            go.name = "AstralDoor_" + (i + 1);
            Vector2 at = doorPoints[i];
            Vector3 inward = doorBays[i].inward;
            go.transform.localPosition = at;
            RewardDoor door = go.GetComponent<RewardDoor>();
            if (old.Length > 0 && old[i % old.Length] != null) door.direction = old[i % old.Length].direction;
            // Yon eslesirse oyuncu tetigin icinde degil, odanin icinde dogsun.
            var entry = new GameObject("Entry").transform;
            entry.SetParent(transform, false);
            entry.localPosition = at + ToGameplay(inward * 3f);
            door.entryPoint = entry;
            BoxCollider2D box = go.GetComponent<BoxCollider2D>();
            if (box != null)
            {
                // Tetik kenar boyunca genis, iceri dogru dar: dogu/bati kenarindaki kapida eksenler yer degistirir.
                Vector2 want = Mathf.Abs(inward.x) > 0.8f ? new Vector2(DoorBox.y, DoorBox.x) : DoorBox;
                Vector3 s = go.transform.lossyScale;
                box.offset = Vector2.zero;
                box.size = new Vector2(want.x / Mathf.Max(0.01f, Mathf.Abs(s.x)), want.y / Mathf.Max(0.01f, Mathf.Abs(s.y)));
            }
            doorRenderers.AddRange(go.GetComponentsInChildren<Renderer>(true));
            doorLights.AddRange(go.GetComponentsInChildren<Light>(true));
            Doors[i] = door;
        }
        layout.rewardDoors = Doors;
    }

    private bool ClearOfDoors(Vector2 p)
    {
        foreach (Vector2 door in doorPoints)
            if (Vector2.Distance(p, door) < DoorClearance) return false;
        return true;
    }

    private void Dress(GameObject environmentPrefab, Shader mask, GameObject left, GameObject right)
    {
        // Kapaliyken kurulur: OnEnable'lar ilk Update'te, gorunum kapisi belli olduktan sonra calisir.
        extras = new GameObject("AstralRoomExtras");
        extras.SetActive(false);
        extras.transform.SetParent(transform, false);
        environment = Instantiate(environmentPrefab, extras.transform); // durusunu AstralEnvironment.Awake verir
        environment.name = "AstralEnvironment";
        AstralEnvironment.ApplyPose(environment.transform);

        SliceGroundMask ground = extras.AddComponent<SliceGroundMask>();
        ground.shader = mask;
        ground.outline = SceneOutline;
        AstralForeground foreground = extras.AddComponent<AstralForeground>(); // degerler AstralSliceBuilder ile ayni
        foreground.leftPrefab = left;
        foreground.rightPrefab = right;
        foreground.distance = 6f;
        foreground.fadeOut = 7f;
        foreground.fadeIn = 1.8f;
        foreground.margin = 0.025f;

        for (int i = 0; i < Doors.Length; i++)
        {
            (Vector3 bay, Vector3 inward) = doorBays[i];
            seals.Add(AstralSeal.Create(environment.transform, bay + inward * 0.95f, inward, this, Doors[i], i));
        }

        if (Arena != null && ((Arena.interactables != null && Arena.interactables.Length > 0) || (Arena.rifts != null && Arena.rifts.Length > 0)))
        {
            // Etkilesim yeni gorunumle birlikte acilir (extras); dusen levhanin siperi oda kokune eklenir (carpisma gorunumle degismez).
            Props = extras.AddComponent<AstralArenaProps>();
            var catalog = AssetDatabase.LoadAssetAtPath<AstralArenaCatalog>(AstralArenaCatalog.AssetPath);
            Props.Setup(Arena, environment.GetComponent<AstralEnvironment>(), transform, catalog != null ? catalog.rift : null);
        }
    }

    private void OnEnable() => EnemyBase.OnAnyEnemyKilled += NoteKill;

    private void OnDisable() => EnemyBase.OnAnyEnemyKilled -= NoteKill;

    private void NoteKill(EnemyBase dead)
    {
        if (dead != null) LastKill = dead.transform.position;
    }

    private void Update()
    {
        if (modern != AstralSlice.Active) Apply(AstralSlice.Active);
    }

    /// <summary>Yeni gorunum kapanirsa ayni oda eski arena parcalari ve eski kapilarla cizilir (carpisma degismez).</summary>
    private void Apply(bool on)
    {
        modern = on;
        extras.SetActive(on);
        IsoStage.SliceGroundClip = on ? groundArea : (Rect?)null;
        foreach (Renderer r in doorRenderers)
            if (r != null) r.forceRenderingOff = on;
        foreach (Light l in doorLights)
            if (l != null) l.enabled = !on;
        if (!on && legacy == null)
        {
            legacy = new GameObject("LegacyArena");
            legacy.SetActive(false);
            legacy.transform.SetParent(transform, false);
            Iso3DArena arena = legacy.AddComponent<Iso3DArena>();
            arena.kit = kit;
            arena.size = legacySize;
            arena.style = Iso3DArena.Style.Combat;
        }
        if (legacy != null) legacy.SetActive(!on);
    }

    private void OnDestroy()
    {
        if (Current != this) return; // ayni sahnede yeni Astral oda coktan kurulduysa onun ayarina dokunma
        Current = null;
        if (SliceRoot.Instance == null) IsoStage.SliceGroundClip = null;
    }
}
#endif
