using UnityEngine;

public static class HubRuntimeWallBuilder
{
    private const string RootName = "HubRuntimeWalls";

    public static void EnsureWalls(Transform parent, float margin = 1.25f, float thickness = 1.2f)
    {
        if (parent == null)
            return;

        Bounds bounds;
        if (!TryCollectSceneBounds(out bounds))
            return;

        Transform existingRoot = parent.Find(RootName);
        if (existingRoot != null)
            Object.Destroy(existingRoot.gameObject);

        GameObject root = new GameObject(RootName);
        root.transform.SetParent(parent, false);
        root.transform.position = Vector3.zero;

        Vector2 expandedSize = new Vector2(bounds.size.x + margin * 2f, bounds.size.y + margin * 2f);
        Vector2 center = bounds.center;

        CreateWall(root.transform, "TopWall", new Vector2(center.x, center.y + expandedSize.y * 0.5f + thickness * 0.5f), new Vector2(expandedSize.x + thickness * 2f, thickness));
        CreateWall(root.transform, "BottomWall", new Vector2(center.x, center.y - expandedSize.y * 0.5f - thickness * 0.5f), new Vector2(expandedSize.x + thickness * 2f, thickness));
        CreateWall(root.transform, "LeftWall", new Vector2(center.x - expandedSize.x * 0.5f - thickness * 0.5f, center.y), new Vector2(thickness, expandedSize.y));
        CreateWall(root.transform, "RightWall", new Vector2(center.x + expandedSize.x * 0.5f + thickness * 0.5f, center.y), new Vector2(thickness, expandedSize.y));
    }

    /// <summary>
    /// Hub oyun alani. Once sahnedeki HubPlayArea (acik veri); yoksa sahnedeki 2D renderer'larin siniri
    /// (HubPlayArea eklenmemis sahneler icin; editordeki temizlik menusu bu siniri HubPlayArea'ya yazar).
    /// </summary>
    public static bool TryCollectSceneBounds(out Bounds bounds)
    {
        HubPlayArea area = Object.FindAnyObjectByType<HubPlayArea>();
        if (area != null && area.size.x > 0.01f && area.size.y > 0.01f)
        {
            bounds = area.Bounds;
            return true;
        }
        return TryCollectRendererBounds(out bounds);
    }

    /// <summary>Sahnedeki 2D renderer'larin toplam siniri (HubPlayArea yokken).</summary>
    public static bool TryCollectRendererBounds(out Bounds bounds)
    {
        Renderer[] renderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        bool hasBounds = false;
        bounds = default;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
                continue;
            // 3D modeli olan nesnelerin 2D sprite'i Iso3DVisual tarafindan gizlenir; sinir hesabinda yine sayilir
            // (yoksa hub'in tek sprite'lari olan portal/demirci/dukkan gizlenince duvar ve 3D zemin kurulmuyordu).
            if (!renderer.enabled && !IsHiddenBy3DVisual(renderer))
                continue;

            if (!ShouldUseRenderer(renderer))
                continue;

            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return hasBounds;
    }

    private static bool IsHiddenBy3DVisual(Renderer renderer)
    {
        if (!(renderer is SpriteRenderer)) return false;
        for (Transform t = renderer.transform; t != null; t = t.parent)
        {
            Transform visual = t.Find("Visual3D");
            if (visual != null && visual.GetComponent<Iso3DVisual>() != null && !renderer.transform.IsChildOf(visual))
                return true;
        }
        return false;
    }

    private static bool ShouldUseRenderer(Renderer renderer)
    {
        if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer)
            return false;

        // Calisma aninda uretilen gecici nesneler (kilic izi vb.) ve 2.5D 3D katmani sinira katilmaz;
        // yoksa uzaktaki bir efekt duvarlari disari iter.
        if (renderer.gameObject.hideFlags != HideFlags.None)
            return false;

        int visual3DLayer = LayerMask.NameToLayer("Visual3D");
        if (visual3DLayer >= 0 && renderer.gameObject.layer == visual3DLayer)
            return false;
        int arena3DLayer = LayerMask.NameToLayer("Arena3D");
        if (arena3DLayer >= 0 && renderer.gameObject.layer == arena3DLayer)
            return false;

        Transform target = renderer.transform;
        if (target.CompareTag("Player") || target.root.CompareTag("Player"))
            return false;

        if (target.GetComponentInParent<Canvas>() != null)
            return false;

        return true;
    }

    private static void CreateWall(Transform parent, string wallName, Vector2 position, Vector2 size)
    {
        GameObject wall = new GameObject(wallName);
        wall.transform.SetParent(parent, false);
        wall.transform.position = position;

        // Oda duvarlari (SimpleArena) ile ayni layer: mermiler ve cevre kontrolleri iki tarafi ayni gorur.
        int envLayer = LayerMask.NameToLayer("Environment");
        if (envLayer >= 0)
            wall.layer = envLayer;

        BoxCollider2D collider = wall.AddComponent<BoxCollider2D>();
        collider.size = size;
    }
}
