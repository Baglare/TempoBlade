#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Hat 3F (yazi-masasi-2.md 4.4): boss savasi surerken oda yeniden kurulur (taht salonu -> saray yolu -> dogum odasi).
/// Ayni oda nesnesi ve ayni RoomLayout bileseni kalir: RoomManager'in oda kaydi, dalga durumu ve kapi okuma yolu degismez.
/// Eski carpisma, noktalar, kapilar ve giydirme (ortam, zemin maskesi, nesneler, yarik) ayni karede kapatilir ve silinir;
/// yeni arena verisinden (AstralArenaData, Paket 5) aynen ilk kurulustaki adimlarla kurulur. Boss ve oyuncu yeni arenanin
/// boss ve baslangic noktasina konur. Yalniz editor (AstralRoom gibi); eski gorunumde arena degismez, dovus ayni odada surer.
/// </summary>
public partial class AstralRoom
{
    public const string ArenaPrefabFolder = "Assets/_Project/AstralSlice/Prefabs/Arenas/";

    /// <summary>Gecerli arenanin sahne adi (dilim arenasiysa null).</summary>
    public string ArenaScene => Arena != null ? Arena.scene : null;
    /// <summary>Bu odada yapilan arena degisimi sayisi (test okur).</summary>
    public int ShiftCount { get; private set; }
    /// <summary>Arena degisti (yeni arena kuruldu, aktorler yerlesti).</summary>
    public static event System.Action<AstralRoom> OnArenaShifted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetShiftStatics() => OnArenaShifted = null;

    /// <summary>Arena prefab'i var mi (sahne adiyla).</summary>
    public static bool ArenaExists(string scene) =>
        !string.IsNullOrEmpty(scene) && AssetDatabase.LoadAssetAtPath<GameObject>(ArenaPrefabFolder + scene + ".prefab") != null;

    /// <summary>
    /// Odayi verilen arenaya cevirir. boss/player verilirse yeni arenanin boss ve baslangic noktasina konur.
    /// Arena bulunamazsa ya da oda dilim arenasiysa hicbir sey degismez (false).
    /// </summary>
    public bool ShiftTo(string scene, Transform boss = null, Transform player = null)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArenaPrefabFolder + scene + ".prefab");
        AstralArenaData data = prefab != null ? prefab.GetComponent<AstralArenaData>() : null;
        RoomLayout layout = GetComponent<RoomLayout>();
        var doorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DoorPath);
        var mask = AssetDatabase.LoadAssetAtPath<Shader>(MaskPath);
        var left = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "Fore_L_Bough.fbx");
        var right = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "Fore_R_Crystal.fbx");
        if (data == null || layout == null || doorPrefab == null || mask == null || left == null || right == null)
        {
            Debug.LogWarning("[Astral] Arena degisimi yapilamadi: " + scene);
            return false;
        }

        // Eski parcalar: ayni karede kapanir (carpisma hemen kalkar), kare sonunda silinir.
        var old = new List<GameObject>();
        foreach (Transform child in transform) old.Add(child.gameObject);
        foreach (GameObject g in old)
        {
            g.SetActive(false);
            Destroy(g);
        }
        extras = null;
        legacy = null;
        environment = null;
        Props = null;
        seals.Clear();
        doorRenderers.Clear();
        doorLights.Clear();
        doorPoints.Clear();
        doorBays.Clear();

        Arena = data;
        PopulateArena(gameObject, layout, data);
        PlanArena(data);
        RoomSO roomData = RoomManager.Instance != null ? RoomManager.Instance.currentRoomData : null;
        RoomLayout original = roomData != null && roomData.roomPrefab != null ? roomData.roomPrefab.GetComponent<RoomLayout>() : null;
        Arrange(layout, original, doorPrefab);
        Dress(prefab, mask, left, right);
        modern = null;
        Apply(AstralSlice.Active);
        ShiftCount++;

        if (boss != null) Put(boss, Arena.bossSpawn);
        if (player != null && layout.playerStartPoint != null) Put(player, layout.playerStartPoint.position);
        OnArenaShifted?.Invoke(this);
        return true;
    }

    /// <summary>Arenanin yurunebilir sinir kutusu (oyun duzlemi).</summary>
    public Rect WalkableBounds => Arena != null && Arena.walkable != null && Arena.walkable.Length > 0 ? Bounds(Arena.walkable) : new Rect(-16f, -9f, 32f, 18f);

    private static void Put(Transform t, Vector2 at)
    {
        Rigidbody2D body = t.GetComponent<Rigidbody2D>();
        if (body != null)
        {
            body.position = at;
            body.linearVelocity = Vector2.zero;
        }
        t.position = at;
    }
}
#endif
