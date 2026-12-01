#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Entegrasyon asama 2 (YALNIZ editor): yeni gorunum seciliyken kurulan HER oda dilim odasidir. RoomManager.RoomBuilder
/// baglantisiyla calisir; oda verisi, dalgalar, oduller, kapi mantigi ve kayit degismez. Secim yalniz oda KURULURKEN okunur:
/// dovus ortasinda F8 yalniz gorunumu degistirir.
///
/// Kapilar oyunun kendi Door.prefab'idir (RewardDoor); yeni gorunumde yerlerine AstralSeal cizilir. Yonler odanin kendi
/// kapilarindan AYNEN alinir: sonraki odanin dogus noktasini belirler, eski odaya donuste davranis degismemelidir.
/// Boss odalarinin eski prefab'inda kapi yoktur; burada onlar da uc kapi alir. Kapilari yine yalniz RoomManager acar
/// (kosu bittiyse hic acilmaz).
/// </summary>
[DefaultExecutionOrder(-3000)] // AstralGameplayLook'tan (-3100) sonra: kapi ayni karede okunur
[DisallowMultipleComponent]
public class AstralRoom : MonoBehaviour
{
    private const string Root = "Assets/_Project/AstralSlice/";
    private const string Kit = "Assets/_Project/Art/Generated/Environment/astral_gothic/Models/";
    private const string RoomPath = Root + "Prefabs/SliceRoom.prefab";
    private const string EnvironmentPath = Root + "Prefabs/AstralEnvironment.prefab";
    private const string MaskPath = Root + "Shaders/SliceGroundMask.shader";
    private const string DoorPath = "Assets/_Project/Prefabs/Rooms/Door.prefab";
    private const string ArenaKitPath = "Assets/_Project/Art/Models/Arena/ArenaKit.fbx";

    /// <summary>Oyuncunun dogdugu yere bundan yakin dusman dogus noktasi kullanilmaz.</summary>
    public const float SpawnClearance = 5.5f;
    /// <summary>Kapiya bundan yakin dusman dogus noktasi kullanilmaz.</summary>
    public const float DoorClearance = 3f;
    /// <summary>Tek dogus noktali odalar (boss): eski odadakiyle ayni baslangic mesafesi (~8,5), ortada, engellerden uzak.</summary>
    public static readonly Vector2 BossSpawn = new Vector2(0f, 1f);
    private static readonly Vector2 DoorBox = new Vector2(1.9f, 1.3f);

    /// <summary>Yurunebilir alan (x, z metre), zemin alani ve kemer gozleri: astral_slice.layout.json ile ayni (test karsilastirir).</summary>
    public static readonly Vector2[] Outline =
    {
        new Vector2(-16f, -15.691f), new Vector2(10f, -15.691f), new Vector2(16f, -9.691f),
        new Vector2(16f, 15.691f), new Vector2(-5f, 15.691f), new Vector2(-16f, 4.691f)
    };
    private static readonly Rect GroundArea = new Rect(-17.75f, -10.003747f, 35.5f, 20.007494f);
    /// <summary>Muhurlerin durdugu uc kemer gozunun merkezi (x, z). Sol arka capraz revak; yonu odaya (1, -1).</summary>
    public static readonly Vector2[] Bays = { new Vector2(-12.8f, 9.7f), new Vector2(-10f, 12.5f), new Vector2(-7.1f, 15.4f) };
    private static readonly Vector3 Inward = new Vector3(1f, 0f, -1f).normalized;

    /// <summary>Su anki oda Astral oda mi (degilse null).</summary>
    public static AstralRoom Current { get; private set; }

    public RewardDoor[] Doors { get; private set; }
    public IReadOnlyList<AstralSeal> Seals => seals;
    /// <summary>Son olen dusmanin oyun konumu: zemindeki catlaklar buradan baslar.</summary>
    public Vector2 LastKill { get; private set; }

    private readonly List<AstralSeal> seals = new List<AstralSeal>();
    private readonly List<Renderer> doorRenderers = new List<Renderer>();
    private readonly List<Light> doorLights = new List<Light>();
    private GameObject environment, extras, legacy, kit;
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
    public static Vector3 ToScene(Vector2 p) => new Vector3(p.x, 0f, p.y / Mathf.Sin(Iso3DSettings.ElevationDeg * Mathf.Deg2Rad));

    private static Vector2 ToGameplay(Vector3 s) => new Vector2(s.x, s.z * Mathf.Sin(Iso3DSettings.ElevationDeg * Mathf.Deg2Rad));

    /// <summary>Kapi tetiginin merkezi: kemer gozunun onundeki yurunebilir kenar, biraz iceride.</summary>
    public static Vector2 DoorPoint(int bay)
    {
        var at = new Vector3(Bays[bay].x, 0f, Bays[bay].y);
        Vector2 a = Outline[4], b = Outline[5]; // capraz kenar
        Vector2 edge = (b - a).normalized;
        Vector2 foot = a + edge * Vector2.Dot(new Vector2(at.x, at.z) - a, edge);
        return ToGameplay(new Vector3(foot.x, 0f, foot.y) + Inward * 0.25f);
    }

    private static GameObject Build(RoomSO data)
    {
        if (!AstralGameplayLook.Wanted || SliceRoot.Instance != null || RoomManager.Instance == null
            || RoomManager.Instance.gameObject.scene.name != "Gameplay") return null;
        var roomPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoomPath);
        var environmentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnvironmentPath);
        var doorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DoorPath);
        var mask = AssetDatabase.LoadAssetAtPath<Shader>(MaskPath);
        var left = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "Fore_L_Bough.fbx");
        var right = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "Fore_R_Crystal.fbx");
        var arenaKit = AssetDatabase.LoadAssetAtPath<GameObject>(ArenaKitPath);
        if (roomPrefab == null || roomPrefab.GetComponent<RoomLayout>() == null || environmentPrefab == null || doorPrefab == null
            || doorPrefab.GetComponent<RewardDoor>() == null || mask == null || left == null || right == null || arenaKit == null)
        {
            Debug.LogWarning("[Astral] Astral oda kurulamadi (eksik varlik), odanin kendi prefab'i kullaniliyor.");
            return null;
        }

        GameObject go = Instantiate(roomPrefab, Vector3.zero, Quaternion.identity);
        go.name = "AstralRoom (" + data.name + ")";
        AstralRoom room = go.AddComponent<AstralRoom>();
        room.kit = arenaKit;
        room.Arrange(go.GetComponent<RoomLayout>(), data.roomPrefab.GetComponent<RoomLayout>(), doorPrefab);
        room.Dress(environmentPrefab, mask, left, right);
        Current = room;
        return go;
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
            point.localPosition = BossSpawn;
            spawns.Add(point);
        }
        else
        {
            foreach (Transform t in layout.enemySpawnPoints)
                if (t != null && Vector2.Distance(t.position, start) >= SpawnClearance && ClearOfDoors(t.position)) spawns.Add(t);
        }
        layout.enemySpawnPoints = spawns.ToArray();

        RewardDoor[] old = original != null && original.rewardDoors != null ? original.rewardDoors : new RewardDoor[0];
        Doors = new RewardDoor[Bays.Length];
        for (int i = 0; i < Doors.Length; i++)
        {
            GameObject go = Instantiate(doorPrefab, transform);
            go.name = "AstralDoor_" + (i + 1);
            Vector2 at = DoorPoint(i);
            go.transform.localPosition = at;
            RewardDoor door = go.GetComponent<RewardDoor>();
            if (old.Length > 0 && old[i % old.Length] != null) door.direction = old[i % old.Length].direction;
            // Yon eslesirse oyuncu tetigin icinde degil, odanin icinde dogsun.
            var entry = new GameObject("Entry").transform;
            entry.SetParent(transform, false);
            entry.localPosition = at + ToGameplay(Inward * 3f);
            door.entryPoint = entry;
            BoxCollider2D box = go.GetComponent<BoxCollider2D>();
            if (box != null)
            {
                Vector3 s = go.transform.lossyScale;
                box.offset = Vector2.zero;
                box.size = new Vector2(DoorBox.x / Mathf.Max(0.01f, Mathf.Abs(s.x)), DoorBox.y / Mathf.Max(0.01f, Mathf.Abs(s.y)));
            }
            doorRenderers.AddRange(go.GetComponentsInChildren<Renderer>(true));
            doorLights.AddRange(go.GetComponentsInChildren<Light>(true));
            Doors[i] = door;
        }
        layout.rewardDoors = Doors;
    }

    private static bool ClearOfDoors(Vector2 p)
    {
        for (int i = 0; i < Bays.Length; i++)
            if (Vector2.Distance(p, DoorPoint(i)) < DoorClearance) return false;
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
        ground.outline = Outline;
        AstralForeground foreground = extras.AddComponent<AstralForeground>(); // degerler AstralSliceBuilder ile ayni
        foreground.leftPrefab = left;
        foreground.rightPrefab = right;
        foreground.distance = 6f;
        foreground.fadeOut = 7f;
        foreground.fadeIn = 1.8f;
        foreground.margin = 0.025f;

        for (int i = 0; i < Doors.Length; i++)
        {
            var at = new Vector3(Bays[i].x, 0f, Bays[i].y);
            seals.Add(AstralSeal.Create(environment.transform, at + Inward * 0.95f, Inward, this, Doors[i], i));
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
        IsoStage.SliceGroundClip = on ? GroundArea : (Rect?)null;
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
            arena.size = new Vector2(32f, 18f);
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
