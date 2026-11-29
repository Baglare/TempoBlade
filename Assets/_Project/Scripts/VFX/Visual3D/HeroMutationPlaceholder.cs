using UnityEngine;

/// <summary>
/// Baskalasim (I22-I26) icin GECICI YER TUTUCU beden degisimi. Yeni model yoktur: mevcut kahraman iskeletinin
/// kemiklerine calisma aninda basit ilkel parcalar (kup/kapsul) baglanir ve malzeme/isilti tonu verilir. Gercek kemik
/// zirh, uzuv ve golge bedeni sonraki sanat dalgasinin isidir (belge 11.6: ayni temel iskelet, ek parcalar).
///  Kemik Kabuk: gogus ve omuzlarda kemik plakalari. Yirtici Uzuvlar: sag elde uzayan pence (boyu gercek erisim ekiyle
///  olceklenir; hasar yetkisi PlayerCombat prosedurel yayindadir ve gorunen saldiri yayi ayni eki tasir).
///  Golge Damarlari: on kollar ve baldirlarda koyu mor damar parcalari.
/// Yalniz gorunum: oynanisa etkisi yoktur. Kahraman modeli yoksa sessizce bir sey yapmaz.
/// </summary>
[DisallowMultipleComponent]
public class HeroMutationPlaceholder : MonoBehaviour
{
    // Aile degerleri MutationFamily ile ayni: 1 Kemik Kabuk, 2 Yirtici, 3 Golge.
    private Transform[] carapace;
    private Transform claw;
    private Transform[] veins;
    private Material boneMat, clawMat, veinMat;
    private bool built;
    private int shownDominant = -1, shownStage = -1, shownSecondary = -1;
    private float shownReach = -1f;
    private bool shownPrime;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    public static HeroMutationPlaceholder EnsureFor(GameObject player)
    {
        if (player == null) return null;
        Iso3DVisual visual = player.GetComponentInChildren<Iso3DVisual>(true);
        if (visual == null) return null;
        HeroMutationPlaceholder p = visual.GetComponent<HeroMutationPlaceholder>();
        return p != null ? p : visual.gameObject.AddComponent<HeroMutationPlaceholder>();
    }

    /// <summary>dominant/secondary: MutationFamily tam sayisi (0 = yok). stage 0-3 (3 = doruk). reachAdd: gercek erisim eki.</summary>
    public void Show(int dominant, int stage, int secondary, float reachAdd, bool prime)
    {
        if (dominant == shownDominant && stage == shownStage && secondary == shownSecondary && prime == shownPrime
            && Mathf.Abs(reachAdd - shownReach) < 0.01f) return;
        shownDominant = dominant; shownStage = stage; shownSecondary = secondary; shownReach = reachAdd; shownPrime = prime;
        if (!built) Build();
        if (!built) return;

        float s = stage <= 0 ? 0f : (stage == 1 ? 0.75f : (stage == 2 ? 1f : 1.25f));
        float half = 0.6f; // dorukta ikinci ailenin sinirli izi
        SetGroup(carapace, dominant == 1 ? s : (prime && secondary == 1 ? half : 0f));
        SetClaw(dominant == 2 ? s : (prime && secondary == 2 ? half : 0f), reachAdd);
        SetGroup(veins, dominant == 3 ? s : (prime && secondary == 3 ? half : 0f));
        float glow = prime ? 2.2f : 1f;
        Tint(boneMat, new Color(0.92f, 0.88f, 0.78f), new Color(0.35f, 0.3f, 0.25f) * glow);
        Tint(clawMat, new Color(0.25f, 0.05f, 0.08f), new Color(0.94f, 0.27f, 0.27f) * 1.5f * glow);
        Tint(veinMat, new Color(0.08f, 0.02f, 0.14f), new Color(0.55f, 0.36f, 0.96f) * 1.8f * glow);
    }

    public void Hide() { Show(0, 0, 0, 0f, false); }

    private void Build()
    {
        Animator anim = GetComponentInChildren<Animator>(true);
        Transform root = transform;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit"); // TempoBuild koruma listesinde (Keep_Lit_Emission)
        if (lit == null) return;
        boneMat = NewMat(lit, "MutationBone");
        clawMat = NewMat(lit, "MutationClaw");
        veinMat = NewMat(lit, "MutationVein");

        Transform Bone(HumanBodyBones b)
        {
            if (anim == null || !anim.isHuman) return null;
            return anim.GetBoneTransform(b);
        }

        Transform chest = Bone(HumanBodyBones.Chest) ?? Bone(HumanBodyBones.Spine) ?? root;
        carapace = new[]
        {
            Part(PrimitiveType.Cube, chest, new Vector3(0f, 0.05f, -0.12f), new Vector3(0.32f, 0.26f, 0.06f), boneMat),
            Part(PrimitiveType.Cube, Bone(HumanBodyBones.LeftUpperArm) ?? chest, new Vector3(0f, 0.04f, 0f), new Vector3(0.14f, 0.1f, 0.14f), boneMat),
            Part(PrimitiveType.Cube, Bone(HumanBodyBones.RightUpperArm) ?? chest, new Vector3(0f, 0.04f, 0f), new Vector3(0.14f, 0.1f, 0.14f), boneMat),
        };
        Transform hand = Bone(HumanBodyBones.RightHand) ?? root;
        claw = Part(PrimitiveType.Cube, hand, new Vector3(0f, 0.12f, 0f), new Vector3(0.04f, 0.24f, 0.08f), clawMat);
        veins = new[]
        {
            Part(PrimitiveType.Capsule, Bone(HumanBodyBones.LeftLowerArm) ?? root, new Vector3(0f, 0.12f, 0f), new Vector3(0.05f, 0.12f, 0.05f), veinMat),
            Part(PrimitiveType.Capsule, Bone(HumanBodyBones.RightLowerArm) ?? root, new Vector3(0f, 0.12f, 0f), new Vector3(0.05f, 0.12f, 0.05f), veinMat),
            Part(PrimitiveType.Capsule, Bone(HumanBodyBones.LeftLowerLeg) ?? root, new Vector3(0f, 0.2f, 0f), new Vector3(0.06f, 0.18f, 0.06f), veinMat),
            Part(PrimitiveType.Capsule, Bone(HumanBodyBones.RightLowerLeg) ?? root, new Vector3(0f, 0.2f, 0f), new Vector3(0.06f, 0.18f, 0.06f), veinMat),
        };
        built = true;
    }

    private static Material NewMat(Shader lit, string name)
    {
        Material m = new Material(lit) { name = name };
        m.EnableKeyword("_EMISSION");
        return m;
    }

    private Transform Part(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = "Mutation_" + type;
        Collider c = go.GetComponent<Collider>();
        if (c != null) Destroy(c); // gorunum; fizik/vurus yok
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = scale;
        Renderer r = go.GetComponent<Renderer>();
        if (r != null)
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        int layer = Iso3DLayer.Index;
        if (layer >= 0) go.layer = layer;
        go.SetActive(false);
        // Kemik olcegine bagimli olmamak icin tasarlanan boyut dunya biriminde korunur.
        go.transform.localScale = Vector3.Scale(scale, Inverse(parent != null ? parent.lossyScale : Vector3.one));
        go.AddComponent<MutationPartScale>().baseScale = go.transform.localScale;
        return go.transform;
    }

    private static Vector3 Inverse(Vector3 s)
    {
        return new Vector3(Mathf.Abs(s.x) < 0.0001f ? 1f : 1f / s.x, Mathf.Abs(s.y) < 0.0001f ? 1f : 1f / s.y, Mathf.Abs(s.z) < 0.0001f ? 1f : 1f / s.z);
    }

    private static void SetGroup(Transform[] parts, float scale01)
    {
        if (parts == null) return;
        for (int i = 0; i < parts.Length; i++) SetPart(parts[i], scale01, 1f);
    }

    private void SetClaw(float scale01, float reachAdd)
    {
        // Pence boyu gercek erisim ekini izler (0.3 -> ~%60 uzun); gorunen saldiri yayi da ayni eki tasir.
        SetPart(claw, scale01, 1f + Mathf.Max(0f, reachAdd) * 2f);
    }

    private static void SetPart(Transform t, float scale01, float lengthMult)
    {
        if (t == null) return;
        bool on = scale01 > 0.01f;
        if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
        if (!on) return;
        MutationPartScale ps = t.GetComponent<MutationPartScale>();
        Vector3 b = ps != null ? ps.baseScale : t.localScale;
        t.localScale = new Vector3(b.x * scale01, b.y * scale01 * lengthMult, b.z * scale01);
    }

    private static void Tint(Material m, Color baseColor, Color emission)
    {
        if (m == null) return;
        m.SetColor(BaseColorId, baseColor);
        m.SetColor(EmissionId, emission);
    }

    private void OnDestroy()
    {
        if (boneMat != null) Destroy(boneMat);
        if (clawMat != null) Destroy(clawMat);
        if (veinMat != null) Destroy(veinMat);
    }
}

/// <summary>Yer tutucu parcanin taban olcegi (HeroMutationPlaceholder).</summary>
public class MutationPartScale : MonoBehaviour
{
    public Vector3 baseScale = Vector3.one;
}
