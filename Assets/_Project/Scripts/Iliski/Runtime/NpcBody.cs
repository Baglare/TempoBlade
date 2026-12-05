using UnityEngine;

/// <summary>
/// Alti NPC'nin 3D govdesini kurar (Hat 3G): Resources/Iliski/Npc/&lt;id&gt;.prefab (NpcModel, AstralNpcBridge uretir) +
/// ustundeki gorev isareti + Iso3DVisual (2D oyun noktasini izler). Hub ve savas ayni govdeyi kullanir; Hub'da kameraya
/// bakar, savasta NpcModel.Face ile doner. Renkler arayuz vurgusudur (kart, konusma balonu); model kendi rengini tasir.
/// </summary>
public static class NpcBody
{
    public class Parts
    {
        public Transform visual, marker;
        public Renderer markerRenderer;
        public NpcModel model;
    }

    /// <summary>NPC'nin arayuz vurgu rengi: modelin baskin rengi (kart yuzu, balon).</summary>
    public static Color BodyColor(string id)
    {
        switch (id)
        {
            case NpcIds.Ebe: return new Color(0.36f, 0.24f, 0.55f);
            case NpcIds.Silahtar: return new Color(0.38f, 0.32f, 0.28f);
            case NpcIds.Ayaz: return new Color(0.55f, 0.68f, 0.82f);
            case NpcIds.Elyra: return new Color(0.44f, 0.47f, 0.24f);
            case NpcIds.Lilith: return new Color(0.42f, 0.13f, 0.26f);
            case NpcIds.Ozan: return new Color(0.34f, 0.60f, 0.36f);
        }
        return Color.gray;
    }

    /// <summary>Ebe'nin saci gorunum kademesine gore: koyu, kir, beyaz (modelin beyaz sacina carpilir).</summary>
    public static Color EbeHair(int look)
    {
        if (look >= 2) return new Color(0.93f, 0.93f, 0.96f);
        if (look == 1) return new Color(0.56f, 0.55f, 0.55f);
        return new Color(0.20f, 0.13f, 0.10f);
    }

    /// <param name="faceCamera">Hub: kameraya bakar. Savas: yonu sahibi NpcModel.Face ile verir.</param>
    public static Parts Build(Transform owner, string id, bool faceCamera)
    {
        var p = new Parts();
        var visualGo = new GameObject("Visual3D");
        visualGo.transform.SetParent(owner, false);
        p.visual = visualGo.transform;

        GameObject prefab = Resources.Load<GameObject>(NpcModel.ResourceFolder + id);
        GameObject modelGo;
        if (prefab != null) modelGo = Object.Instantiate(prefab, visualGo.transform, false);
        else
        {
            // Model uretilmemisse oyun durmaz: bos govde, isaret ve konusma yine calisir.
            Debug.LogError("[NpcBody] NPC modeli yok: Resources/" + NpcModel.ResourceFolder + id + " (AstralNpcBridge calistirilmali)");
            modelGo = new GameObject(id);
            modelGo.transform.SetParent(visualGo.transform, false);
        }
        modelGo.name = "Model";
        p.model = modelGo.GetComponent<NpcModel>();
        if (p.model == null) p.model = modelGo.AddComponent<NpcModel>();
        p.model.npcId = id;

        // Gorev isareti: basin ustunde donen elmas (altin/gumus).
        GameObject gem = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.Destroy(gem.GetComponent<Collider>());
        gem.name = "Isaret";
        gem.transform.SetParent(visualGo.transform, false);
        gem.transform.localPosition = new Vector3(0f, 2.35f, 0f);
        gem.transform.localScale = Vector3.one * 0.2f;
        gem.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
        p.markerRenderer = gem.GetComponent<Renderer>();
        if (lit == null) lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit != null) p.markerRenderer.material = new Material(lit);
        p.marker = gem.transform;
        gem.SetActive(false);

        var visual = visualGo.AddComponent<Iso3DVisual>();
        visual.gameplayTarget = owner;
        visual.modelRoot = modelGo.transform;
        visual.turnSpeed = 0f;
        visual.hide2DSprites = false;
        visual.lockYaw = true;
        visual.yawOffset = faceCamera ? 180f : 0f;
        Iso3DLayer.ApplyRecursively(visualGo);
        return p;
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

    /// <summary>Rengi URP (_BaseColor) ve eski (_Color) ozelligine birlikte yazar (gorev isareti).</summary>
    public static void Tint(Renderer r, Color color)
    {
        if (r == null) return;
        Material m = r.material;
        if (m.HasProperty(BaseColor)) m.SetColor(BaseColor, color);
        if (m.HasProperty(LegacyColor)) m.color = color;
    }
}
