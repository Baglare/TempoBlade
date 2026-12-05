using UnityEngine;

/// <summary>
/// Alti NPC'nin YER TUTUCU 3D govdesi (3C): ilkel parcalar, NPC basina renk ve bir isaret (Silahtar'in pervaza gergin kolu,
/// Ozan'in sazi, Elyra'nın bicagi, Lilith'in kinsiz hanceri). MPFB modelleri gelince bu sinifin yerini model yukleyici alir;
/// Hub ve savas ayni govdeyi kullanir. Iso3DVisual ile 2D oyun noktasini izler.
/// </summary>
public static class NpcBody
{
    public class Parts
    {
        public Transform visual, model, marker, pervaz;
        public Renderer body, hair, markerRenderer;
    }

    public static Color BodyColor(string id)
    {
        switch (id)
        {
            case NpcIds.Ebe: return new Color(0.36f, 0.24f, 0.55f);
            case NpcIds.Silahtar: return new Color(0.38f, 0.32f, 0.28f);
            case NpcIds.Ayaz: return new Color(0.55f, 0.68f, 0.82f);
            case NpcIds.Elyra: return new Color(0.86f, 0.55f, 0.24f);
            case NpcIds.Lilith: return new Color(0.16f, 0.10f, 0.14f);
            case NpcIds.Ozan: return new Color(0.34f, 0.60f, 0.36f);
        }
        return Color.gray;
    }

    public static Color HairColor(string id)
    {
        switch (id)
        {
            case NpcIds.Ayaz: return new Color(0.75f, 0.75f, 0.78f);
            case NpcIds.Lilith: return new Color(0.05f, 0.04f, 0.05f);
            case NpcIds.Elyra: return new Color(0.45f, 0.18f, 0.08f);
            case NpcIds.Ozan: return new Color(0.62f, 0.46f, 0.22f);
        }
        return new Color(0.20f, 0.13f, 0.10f);
    }

    /// <summary>Ebe'nin saci gorunum kademesine gore: koyu, kir, beyaz.</summary>
    public static Color EbeHair(int look)
    {
        if (look >= 2) return new Color(0.93f, 0.93f, 0.96f);
        if (look == 1) return new Color(0.56f, 0.55f, 0.55f);
        return new Color(0.20f, 0.13f, 0.10f);
    }

    public static Parts Build(Transform owner, string id, float scale = 1f)
    {
        var p = new Parts();
        var visualGo = new GameObject("Visual3D");
        visualGo.transform.SetParent(owner, false);
        p.visual = visualGo.transform;
        var root = new GameObject("Model").transform;
        root.SetParent(visualGo.transform, false);
        root.localRotation = Quaternion.Euler(0f, 180f, 0f);
        root.localScale = Vector3.one * scale;
        p.model = root;

        p.body = Part(PrimitiveType.Capsule, root, new Vector3(0f, 0.8f, 0f), new Vector3(0.55f, 0.8f, 0.55f), BodyColor(id));
        Part(PrimitiveType.Sphere, root, new Vector3(0f, 1.8f, 0f), Vector3.one * 0.42f, new Color(0.86f, 0.74f, 0.64f));
        p.hair = Part(PrimitiveType.Sphere, root, new Vector3(0f, 1.9f, 0.04f), new Vector3(0.45f, 0.3f, 0.45f), HairColor(id));
        switch (id)
        {
            case NpcIds.Silahtar:
                Transform arm = Part(PrimitiveType.Capsule, root, new Vector3(0.38f, 1.25f, -0.45f), new Vector3(0.16f, 0.45f, 0.16f), BodyColor(id)).transform;
                arm.localRotation = Quaternion.Euler(-60f, 0f, 0f);
                p.pervaz = Part(PrimitiveType.Cube, root, new Vector3(0.38f, 1.1f, -0.95f), new Vector3(0.12f, 2.2f, 0.12f), new Color(0.42f, 0.30f, 0.20f)).transform;
                break;
            case NpcIds.Ozan:
                Part(PrimitiveType.Cube, root, new Vector3(-0.3f, 1.0f, 0.32f), new Vector3(0.32f, 0.5f, 0.1f), new Color(0.55f, 0.38f, 0.2f));
                break;
            case NpcIds.Elyra:
                Part(PrimitiveType.Cube, root, new Vector3(0.32f, 0.95f, 0.2f), new Vector3(0.06f, 0.3f, 0.02f), new Color(0.8f, 0.82f, 0.85f));
                break;
            case NpcIds.Lilith:
                Part(PrimitiveType.Cube, root, new Vector3(0.34f, 0.9f, 0.18f), new Vector3(0.05f, 0.42f, 0.03f), new Color(0.6f, 0.12f, 0.14f));
                break;
        }

        p.markerRenderer = Part(PrimitiveType.Cube, visualGo.transform, new Vector3(0f, 2.55f, 0f), Vector3.one * 0.22f, Color.white);
        p.marker = p.markerRenderer.transform;
        p.marker.localRotation = Quaternion.Euler(45f, 0f, 45f);
        p.marker.gameObject.SetActive(false);

        var visual = visualGo.AddComponent<Iso3DVisual>();
        visual.gameplayTarget = owner;
        visual.modelRoot = root;
        visual.turnSpeed = 0f;
        visual.hide2DSprites = false;
        return p;
    }

    public static Renderer Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color color)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        Renderer r = go.GetComponent<Renderer>();
        if (lit == null) lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit != null) r.material = new Material(lit);
        Tint(r, color);
        if (go.layer != Iso3DLayer.Index && Iso3DLayer.Index >= 0) go.layer = Iso3DLayer.Index;
        return r;
    }

    private static Shader lit;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColor = Shader.PropertyToID("_Color");

    public static Color TintOf(Renderer r)
    {
        if (r == null) return Color.clear;
        Material m = r.sharedMaterial;
        return m.HasProperty(BaseColor) ? m.GetColor(BaseColor) : m.HasProperty(LegacyColor) ? m.color : Color.clear;
    }

    /// <summary>Rengi URP (_BaseColor) ve eski (_Color) ozelligine birlikte yazar; varsayilan ilkel malzeme URP'de rengi okumaz.</summary>
    public static void Tint(Renderer r, Color color)
    {
        if (r == null) return;
        Material m = r.material;
        if (m.HasProperty(BaseColor)) m.SetColor(BaseColor, color);
        if (m.HasProperty(LegacyColor)) m.color = color;
    }
}
