using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 2.5D arena: oyun alaninin (2D, XY) etrafina modüler 3D kitten (Art/Models/Arena/ArenaKit.fbx) bir oda kurar.
/// Oynanis degismez: duvar collider'lari yine SimpleArena / HubRuntimeWallBuilder'dandir; bu bilesen yalnizca gorunumdur.
///
/// Geometri: arena koku Iso3DSettings.Tilt ile egilir (karakter modelleriyle ayni). Kok uzayinda X = oyun X'i,
/// Y = yukari, Z = derinlik; oyun Y'si d = y / sin(35) derinligine denk gelir. Boylece 2D zemindeki her nokta
/// 3D zeminde ayni ekran noktasina duser. Arka duvar uzun, yan duvarlar uzun, kameraya bakan on kenar alcak korkuluktur
/// (ortam 2D dunyanin arkasinda cizildigi icin on duvar karakterleri ortemez; alcak tutulur).
///
/// Kip: Combat = SimpleArena boyutu + merkezde run halkasi, kirik zeminler, kristaller/mangallar.
///      Hub   = HubRuntimeWallBuilder'in kurdugu duvarlarin ic alani + arkada dev kilicli sunak.
/// Malzemeler calisma aninda URP Lit olarak uretilir (FBX malzemeleri kullanilmaz); isiklar Arena3D layer'ina sinirlidir.
/// </summary>
[DisallowMultipleComponent]
public class Iso3DArena : MonoBehaviour
{
    public enum Style { Combat, Hub }

    public Style style = Style.Combat;
    [Tooltip("ArenaKit.fbx (kurulum menusu atar).")]
    public GameObject kit;
    [Tooltip("Oyun alani boyutu (birim). 0 ise SimpleArena'dan (Combat) ya da hub duvarlarindan (Hub) alinir.")]
    public Vector2 size = Vector2.zero;
    public int seed = 7;
    [Range(0f, 0.5f)] public float crackedTileChance = 0.1f;
    [Tooltip("Arena kuruldugunda bu odadaki 2D duvar/zemin sprite'larini gizle.")]
    public bool hide2DEnvironment = true;

    private const float TileSize = 2f;
    private static float SinElev => Mathf.Sin(Iso3DSettings.ElevationDeg * Mathf.Deg2Rad);

    private Transform root;
    private readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
    private readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
    private float frontYaw; // kit parcalarinin on yuzunu -Z'ye (kameraya) ceviren aci

    private IEnumerator Start()
    {
        if (!Application.isPlaying) yield break;
        if (Iso3DBackgroundCamera.LayerIndex < 0)
        {
            Debug.LogWarning("Iso3DArena: 'Arena3D' layer'i yok; arena kurulmadi. TempoBlade/2.5D/1 menusunu yeniden calistir.");
            yield break;
        }
        if (kit == null)
        {
            Debug.LogWarning("Iso3DArena: kit atanmamis (TempoBlade/2.5D/6 menusu).", this);
            yield break;
        }

        // Hub duvarlari HubManager.Start'ta kuruluyor; bir kare bekle.
        yield return null;

        if (!TryResolveBounds(out Vector2 center, out Vector2 area))
        {
            Debug.LogWarning("Iso3DArena: oyun alani boyutu bulunamadi.", this);
            yield break;
        }

        Iso3DBackgroundCamera.EnsureExists();
        CacheKit();
        Build(center, area);
        if (hide2DEnvironment) Hide2D();
    }

    // ------------------------------------------------------------ sinirlar

    private bool TryResolveBounds(out Vector2 center, out Vector2 area)
    {
        center = transform.position;
        area = size;
        if (area.x > 0f && area.y > 0f) return true;

        if (style == Style.Combat)
        {
            var simple = GetComponentInParent<SimpleArena>() ?? GetComponentInChildren<SimpleArena>();
            if (simple != null)
            {
                center = simple.transform.position;
                area = new Vector2(simple.width, simple.height);
                return true;
            }
        }

        // Hub: HubRuntimeWalls altindaki dort duvarin ic kenarlari.
        var walls = GameObject.Find("HubRuntimeWalls");
        if (walls != null)
        {
            var cols = walls.GetComponentsInChildren<BoxCollider2D>();
            if (cols.Length >= 4)
            {
                Bounds b = cols[0].bounds;
                foreach (var c in cols) b.Encapsulate(c.bounds);
                float t = cols[0].size.x < cols[0].size.y ? cols[0].size.x : cols[0].size.y; // duvar kalinligi
                center = b.center;
                area = new Vector2(b.size.x - 2f * t, b.size.y - 2f * t);
                return area.x > 1f && area.y > 1f;
            }
        }
        return false;
    }

    // ------------------------------------------------------------ kit

    private void CacheKit()
    {
        foreach (var mf in kit.GetComponentsInChildren<MeshFilter>(true))
            meshes[mf.gameObject.name] = mf.sharedMesh;

        // Duvarin govdesi arkaya itilmis; on yuzunu (detayli taraf) kameraya cevirecek aciyi meshten bul.
        if (meshes.TryGetValue("Wall_Segment", out var wall) && wall != null)
            frontYaw = wall.bounds.center.z > 0f ? 0f : 180f;
    }

    private Material GetMaterial(string kitMaterialName)
    {
        string key = kitMaterialName;
        int dot = key.IndexOf('.');
        if (dot > 0) key = key.Substring(0, dot);
        if (materials.TryGetValue(key, out var m)) return m;

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        m = new Material(shader) { name = key + " (runtime)" };
        Color baseColor, emission = Color.black;
        float smooth = 0.15f, metal = 0f;
        switch (key)
        {
            case "Arena_StoneDark": baseColor = TempoUITheme.Hex(0x18181B); break;
            case "Arena_Metal": baseColor = TempoUITheme.Hex(0x3A3A40); smooth = 0.55f; metal = 0.8f; break;
            case "Arena_NeonViolet": baseColor = TempoUITheme.Violet; emission = TempoUITheme.Violet * 2.2f; break;
            case "Arena_NeonCyan": baseColor = TempoUITheme.Cyan; emission = TempoUITheme.Cyan * 2.2f; break;
            case "Arena_NeonCrimson": baseColor = TempoUITheme.Crimson; emission = TempoUITheme.Crimson * 2f; break;
            default: baseColor = TempoUITheme.Hex(0x34343A); break;
        }
        m.SetColor("_BaseColor", baseColor);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        if (emission != Color.black)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        materials[key] = m;
        return m;
    }

    private Transform Place(string piece, Vector2 floorXZ, float yawDeg, Color? tint = null)
    {
        if (!meshes.TryGetValue(piece, out var mesh) || mesh == null) return null;
        var src = FindKitChild(piece);

        var go = new GameObject(piece);
        go.layer = Iso3DBackgroundCamera.LayerIndex;
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(floorXZ.x, 0f, floorXZ.y);
        go.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f) * (src != null ? src.localRotation : Quaternion.identity);
        go.transform.localScale = src != null ? src.localScale : Vector3.one;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        var srcMats = src != null ? src.GetComponent<MeshRenderer>().sharedMaterials : new Material[0];
        var mats = new Material[Mathf.Max(1, srcMats.Length)];
        for (int i = 0; i < mats.Length; i++)
            mats[i] = GetMaterial(i < srcMats.Length && srcMats[i] != null ? srcMats[i].name : "Arena_Stone");
        mr.sharedMaterials = mats;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        if (tint.HasValue)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", tint.Value);
            mr.SetPropertyBlock(block, 0);
        }
        return go.transform;
    }

    private Transform FindKitChild(string name)
    {
        foreach (var t in kit.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    // ------------------------------------------------------------ kurulum

    private void Build(Vector2 center, Vector2 area)
    {
        var rng = new System.Random(seed);
        var go = new GameObject("Arena3D");
        go.layer = Iso3DBackgroundCamera.LayerIndex;
        root = go.transform;
        root.SetParent(transform, true);
        root.position = new Vector3(center.x, center.y, Iso3DSettings.DepthForY(center.y));
        root.rotation = Iso3DSettings.Tilt;
        root.localScale = Vector3.one;
        // Ebeveyn olcegi/aynasi ortami bozmasin.
        Vector3 ls = root.lossyScale;
        root.localScale = new Vector3(1f / Safe(ls.x), 1f / Safe(ls.y), 1f / Safe(ls.z));

        float halfW = area.x * 0.5f;
        float halfD = area.y * 0.5f / SinElev; // derinlik ekseninde yari boy

        // Zemin: oyun alanini ve bir karo pay ile kenarlari kapla.
        int nx = Mathf.CeilToInt((halfW + TileSize) / TileSize);
        int nz = Mathf.CeilToInt((halfD + TileSize) / TileSize);
        for (int ix = -nx; ix < nx; ix++)
        for (int iz = -nz; iz < nz; iz++)
        {
            float x = (ix + 0.5f) * TileSize, z = (iz + 0.5f) * TileSize;
            bool edge = Mathf.Abs(x) > halfW - 0.5f || Mathf.Abs(z) > halfD - 0.5f;
            string piece = edge ? "Floor_Tile_Dark" : (rng.NextDouble() < crackedTileChance ? "Floor_Tile_Cracked" : "Floor_Tile");
            float shade = 0.9f + (float)rng.NextDouble() * 0.2f;
            Color? tint = piece == "Floor_Tile" ? TempoUITheme.Hex(0x34343A) * shade : (Color?)null;
            if (tint.HasValue) { var t = tint.Value; t.a = 1f; tint = t; }
            Place(piece, new Vector2(x, z), 90f * rng.Next(4), tint);
        }

        // Duvarlar: arka (uzak) kenar ve iki yan; on kenar alcak korkuluk. Parca 4 birim genis.
        const float seg = 4f;
        float wallInset = 0.45f;
        for (float x = -halfW + seg * 0.5f; x < halfW + 0.01f; x += seg)
        {
            Place("Wall_Segment", new Vector2(x, halfD + wallInset), frontYaw);
            Place("Rail_Front", new Vector2(x, -halfD - wallInset), frontYaw); // neon serit kameraya baksin
        }
        for (float z = -halfD + seg * 0.5f; z < halfD + 0.01f; z += seg)
        {
            // Euler(0,+90,0) -Z'yi -X'e cevirir: sol duvar +X'e (ice) bakmali -> -90, sag duvar -> +90.
            Place("Wall_Segment", new Vector2(-halfW - wallInset, z), frontYaw - 90f);
            Place("Wall_Segment", new Vector2(halfW + wallInset, z), frontYaw + 90f);
        }

        // Kose sutunlari ve arka duvar boyunca aralikli sutunlar.
        foreach (var c in new[] { new Vector2(-halfW, halfD), new Vector2(halfW, halfD), new Vector2(-halfW, -halfD), new Vector2(halfW, -halfD) })
            Place("Pillar", c + new Vector2(Mathf.Sign(c.x) * wallInset, Mathf.Sign(c.y) * wallInset), 0f);
        for (float x = -halfW + 12f; x < halfW - 6f; x += 12f)
            Place("Pillar", new Vector2(x, halfD + wallInset - 0.2f), 0f);

        // Dekor ve isiklar.
        var lights = new List<(Vector3 pos, Color color, float range)>();
        if (style == Style.Hub)
        {
            Place("Hub_Altar", new Vector2(0f, halfD - 4.5f), 0f);
            lights.Add((new Vector3(0f, 3.5f, halfD - 4.5f), TempoUITheme.Cyan, 12f));
            Place("Rune_Circle", new Vector2(0f, halfD - 4.5f), 0f);
        }
        else
        {
            Place("Rune_Circle", Vector2.zero, 0f);
            lights.Add((new Vector3(0f, 1.5f, 0f), TempoUITheme.Violet, 8f));
        }

        // Kenarlara yakin (oyun alaninin icine tasmadan) kristaller, mangallar, moloz.
        var spots = new[]
        {
            new Vector2(-halfW + 1.6f, halfD - 1.6f), new Vector2(halfW - 1.6f, halfD - 1.6f),
            new Vector2(-halfW + 1.6f, -halfD + 1.8f), new Vector2(halfW - 1.6f, -halfD + 1.8f),
            new Vector2(-halfW * 0.45f, halfD - 1.2f), new Vector2(halfW * 0.45f, halfD - 1.2f),
        };
        for (int i = 0; i < spots.Length; i++)
        {
            string prop = (i % 3) switch { 0 => "Brazier", 1 => "Crystal_Cluster", _ => "Rubble" };
            if (i < 2) prop = "Brazier";
            if (i >= 4) prop = "Crystal_Cluster";
            Place(prop, spots[i], (float)rng.NextDouble() * 360f);
            if (prop == "Brazier") lights.Add((new Vector3(spots[i].x, 1.5f, spots[i].y), TempoUITheme.Cyan, 7f));
            if (prop == "Crystal_Cluster") lights.Add((new Vector3(spots[i].x, 1.2f, spots[i].y), TempoUITheme.Violet, 6f));
        }

        AddLights(lights);
    }

    private void AddLights(List<(Vector3 pos, Color color, float range)> points)
    {
        int mask = 1 << Iso3DBackgroundCamera.LayerIndex;

        var sunGo = new GameObject("ArenaMoon");
        sunGo.transform.SetParent(root, false);
        sunGo.transform.localRotation = Quaternion.Euler(55f, -30f, 0f);
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(0.72f, 0.72f, 0.88f);
        sun.intensity = 0.9f;
        sun.shadows = LightShadows.Soft;
        sun.cullingMask = mask;

        foreach (var p in points)
        {
            var lg = new GameObject("ArenaGlow");
            lg.transform.SetParent(root, false);
            lg.transform.localPosition = p.pos;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = p.color;
            l.range = p.range;
            l.intensity = 2.2f;
            l.shadows = LightShadows.None;
            l.cullingMask = mask;
        }
    }

    private void Hide2D()
    {
        // Odanin kendi 2D duvar/zemin gorselleri (SimpleArena sprite'lari, Floor/PropsBack sprite'lari).
        Transform scope = style == Style.Combat ? transform.root : null;
        var renderers = scope != null
            ? scope.GetComponentsInChildren<SpriteRenderer>(true)
            : FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None);
        int floor = SortingLayer.NameToID("Floor"), back = SortingLayer.NameToID("PropsBack");
        foreach (var sr in renderers)
        {
            if (sr == null || sr.GetComponentInParent<Iso3DVisual>() != null) continue;
            bool envLayer = sr.sortingLayerID == floor || sr.sortingLayerID == back;
            bool wallSprite = sr.GetComponent<BoxCollider2D>() != null && sr.GetComponentInParent<SimpleArena>() != null;
            if (envLayer || wallSprite) sr.enabled = false;
        }
    }

    private static float Safe(float v) => Mathf.Abs(v) < 0.0001f ? 1f : v;

    private void OnDestroy()
    {
        foreach (var m in materials.Values)
            if (m != null) Destroy(m);
    }
}
