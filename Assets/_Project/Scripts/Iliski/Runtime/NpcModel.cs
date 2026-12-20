using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Alti NPC'nin 3D govdesi (Hat 3G): karakter fabrikasindan cikan model, kendi klipleri (Animator), kumas zinciri ve renk
/// tonlamasi. Prefab Editor/AssetStudio/AstralNpcBridge ile Resources/Iliski/Npc/&lt;id&gt;.prefab olarak uretilir; NpcBody.Build
/// yukler. Model +Z'ye bakar (kopru olcup duzeltir). Animator durumlari (olmayan durum sessizce Idle'a duser):
///   Idle, Talk, IdleFree (Silahtar: eli pervazdan cekilmis), CombatIdle, Run, Act (Throw / Finish / Strum), Pause, Down.
/// Klipler Generic'tir ve kemik yoluyla baglanir: butun NPC'ler ayni iskeleti (Human.rig, mixamorig52) paylasir.
/// Yalniz gorunum: oyun kurali okumaz, yazmaz.
/// </summary>
[DefaultExecutionOrder(100)] // Iso3DVisual konumu/yonu yazdiktan sonra (kumas o kareyi gorur)
public class NpcModel : MonoBehaviour
{
    public const string ResourceFolder = "Iliski/Npc/";

    public string npcId = "";
    public Animator animator;
    [Tooltip("Tonlanan butun aglar (yarali/flas).")]
    public Renderer[] renderers = new Renderer[0];
    [Tooltip("Sac agi (Ebe'nin sac rengi gune gore).")]
    public Renderer hair;
    [Tooltip("Silahtar: donmus elin tuttugu pervaz.")]
    public GameObject pervaz;
    public Transform spine, leftShoulder, rightShoulder;
    [Tooltip("Yalniz kumas ve carpisma kapsulleri dolu (manifestten).")]
    public CharacterVisualCatalogSO.Entry cloth = new CharacterVisualCatalogSO.Entry();
    [Tooltip("Animator'da bulunan durumlar (kopru yazar).")]
    public string[] states = new string[0];
    [Tooltip("Tek seferlik durumlarin suresi (saniye), states ile ayni sira; dongu ise 0.")]
    public float[] lengths = new float[0];
    [Tooltip("Act klibinin olay ani (saniye, klibin basindan): bicak birakma, bitirme vurusu, sarki atimi.")]
    public float actEvent;

    [Tooltip("Govdenin one egilmesi (derece): Ebe 31. gunden sonra.")]
    public float stoopDeg;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private MaterialPropertyBlock block;
    private Color[][] baseColors;
    private Color tint = Color.white, hairTint = Color.white;
    private AstralClothChains chains;
    private LilithAppearance appearance;
    private string baseState = "Idle", playing = "";
    private float oneShotUntil = -1f;
    private float yaw, wantYaw;
    private bool yawSet;
    private Iso3DVisual visual;

    public string BaseState => baseState;
    public string Playing => playing;
    public Color Tint => tint;
    public Color HairTint => hairTint;
    public bool HasCloth => chains != null && chains.BoneCount > 0;

    private void Awake()
    {
        if (npcId == NpcIds.Lilith && (GetComponentInParent<HubNpc>() || GetComponentInParent<CompanionAgent>()))
            appearance = LilithAppearance.Attach(this, out chains);
        block = new MaterialPropertyBlock();
        baseColors = new Color[renderers.Length][];
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            Material[] mats = r != null ? r.sharedMaterials : new Material[0];
            baseColors[i] = new Color[mats.Length];
            for (int m = 0; m < mats.Length; m++)
                baseColors[i][m] = mats[m] != null && mats[m].HasProperty(BaseColorId) ? mats[m].GetColor(BaseColorId) : Color.white;
        }
        if (chains == null && cloth != null && cloth.cloth.Count > 0)
        {
            var find = new Dictionary<string, Transform>();
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (!find.ContainsKey(t.name)) find[t.name] = t;
            chains = new AstralClothChains(cloth, find, transform);
        }
        if (animator != null) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        Play("Idle", 0f);
    }

    public bool Has(string state) => System.Array.IndexOf(states, state) >= 0;

    private float LengthOf(string state)
    {
        int i = System.Array.IndexOf(states, state);
        return i >= 0 && i < lengths.Length ? lengths[i] : 0f;
    }

    /// <summary>Surekli durum (Idle, Talk, IdleFree, CombatIdle, Run, Down). instant: gecissiz, Down'da son kareye atlar.</summary>
    public void SetBase(string state, bool instant = false)
    {
        if (!Has(state)) state = "Idle";
        baseState = state;
        if (Time.time < oneShotUntil) return;
        if (instant && state == "Down") { PlayAt(state, 1f); return; }
        if (playing != state) Play(state, instant ? 0f : 0.2f);
    }

    /// <summary>
    /// Tek seferlik durum (Act, Pause); bitince surekli duruma doner. Yoksa false. startSeconds: klibin bu anindan baslar
    /// (olay ani oyun kuralina gore simdi olmaliysa hazirlik kisalir).
    /// </summary>
    public bool PlayOnce(string state, float startSeconds = 0f)
    {
        if (!Has(state)) return false;
        float len = LengthOf(state);
        if (len <= 0f) len = 2f; // dongulu tek seferlik (Pause): sahibi EndOnce ile bitirir
        startSeconds = Mathf.Clamp(startSeconds, 0f, len * 0.9f);
        oneShotUntil = Time.time + Mathf.Max(0.1f, len - startSeconds);
        Play(state, 0.06f, true, startSeconds);
        return true;
    }

    /// <summary>Tek seferliği kes (or. Duraksama erken bitti) ve surekli duruma don.</summary>
    public void EndOnce()
    {
        oneShotUntil = -1f;
        Play(baseState, 0.12f);
    }

    private void Play(string state, float fade, bool restart = false, float startSeconds = 0f)
    {
        playing = state;
        if (animator == null || animator.runtimeAnimatorController == null) return;
        int hash = Animator.StringToHash(state);
        if (!animator.HasState(0, hash)) return;
        if (fade <= 0f || !animator.gameObject.activeInHierarchy) animator.Play(hash, 0, 0f);
        else if (restart) animator.CrossFadeInFixedTime(hash, fade, 0, startSeconds);
        else animator.CrossFadeInFixedTime(hash, fade);
    }

    private void PlayAt(string state, float normalized)
    {
        playing = state;
        if (animator == null || animator.runtimeAnimatorController == null) return;
        int hash = Animator.StringToHash(state);
        if (animator.HasState(0, hash)) animator.Play(hash, 0, normalized);
    }

    /// <summary>Butun aglarin rengi bu renkle carpilir (beyaz = kendi rengi).</summary>
    public void SetTint(Color c)
    {
        tint = c;
        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != hair) Apply(i, c);
        ApplyHair();
    }

    /// <summary>Sac agi: kendi (beyaz) rengi bu renkle carpilir.</summary>
    public void SetHairTint(Color c)
    {
        hairTint = c;
        ApplyHair();
    }

    private void ApplyHair()
    {
        int i = System.Array.IndexOf(renderers, hair);
        if (i >= 0) Apply(i, tint * hairTint);
    }

    private void Apply(int i, Color c)
    {
        Renderer r = renderers[i];
        if (r == null || baseColors == null) return;
        Color[] cols = baseColors[i];
        for (int m = 0; m < cols.Length; m++)
        {
            r.GetPropertyBlock(block, m);
            Color b = cols[m];
            block.SetColor(BaseColorId, new Color(b.r * c.r, b.g * c.g, b.b * c.b, b.a));
            r.SetPropertyBlock(block, m);
        }
    }

    public void SetPervaz(bool visible)
    {
        if (pervaz != null && pervaz.activeSelf != visible) pervaz.SetActive(visible);
    }

    /// <summary>Oyun duzlemindeki yon (x sag, y yukari); model yumusakca doner. Iso3DVisual'in yonu kilitli olmalidir.</summary>
    public void Face(Vector2 dir, bool instant = false)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        wantYaw = Iso3DVisual.YawFor(dir);
        if (instant || !yawSet) yaw = wantYaw;
        yawSet = true;
    }

    private void Update()
    {
        if (oneShotUntil > 0f && Time.time >= oneShotUntil)
        {
            oneShotUntil = -1f;
            Play(baseState, 0.15f);
        }
        if (yawSet)
        {
            if (visual == null) visual = GetComponentInParent<Iso3DVisual>();
            yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, 540f * Time.deltaTime);
            if (visual != null) visual.yawOffset = yaw;
        }
    }

    private void LateUpdate()
    {
        if (stoopDeg > 0.01f && spine != null && leftShoulder != null && rightShoulder != null)
        {
            Vector3 right = (rightShoulder.position - leftShoulder.position).normalized;
            spine.rotation = Quaternion.AngleAxis(stoopDeg, right) * spine.rotation;
        }
        appearance?.Tick(Time.deltaTime);
        if (chains != null) chains.Tick(Time.deltaTime);
    }

    private void OnEnable() { if (chains != null) chains.Reset(); }
    private void OnDestroy() => appearance?.Dispose();

    // ---------------------------------------------------------------- firlatilan bicak (Elyra)

    private static Mesh bladeMesh;
    private static Material bladeMaterial;

    /// <summary>Elyra'nin attigi bicak: ince, iki yuzu bileylenmis yaprak bicak (uc +Z), malzemesi celik.</summary>
    public static GameObject MakeThrownBlade()
    {
        if (bladeMesh == null) bladeMesh = BuildBlade();
        if (bladeMaterial == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            bladeMaterial = s != null ? new Material(s) : new Material(Shader.Find("Standard"));
            if (bladeMaterial.HasProperty(BaseColorId)) bladeMaterial.SetColor(BaseColorId, new Color(0.82f, 0.86f, 0.9f));
            if (bladeMaterial.HasProperty("_Metallic")) bladeMaterial.SetFloat("_Metallic", 0.85f);
            if (bladeMaterial.HasProperty("_Smoothness")) bladeMaterial.SetFloat("_Smoothness", 0.8f);
            if (bladeMaterial.HasProperty("_Cull")) bladeMaterial.SetFloat("_Cull", 0f); // iki yuz: sarim yonune bagli kalmasin
        }
        var go = new GameObject("FirlatilanBicak", typeof(MeshFilter), typeof(MeshRenderer));
        go.GetComponent<MeshFilter>().sharedMesh = bladeMesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = bladeMaterial;
        if (Iso3DLayer.Index >= 0) go.layer = Iso3DLayer.Index;
        return go;
    }

    private static Mesh BuildBlade()
    {
        // Kabza (koyu degil, ayni malzeme; kucuk) + yaprak bicak: 4 kenarli kesit, uc ve dip sivri.
        var v = new List<Vector3>();
        var t = new List<int>();
        void Spindle(float z0, float zMid, float z1, float w, float h)
        {
            int b = v.Count;
            v.Add(new Vector3(0, 0, z0));
            v.Add(new Vector3(w, 0, zMid)); v.Add(new Vector3(0, h, zMid)); v.Add(new Vector3(-w, 0, zMid)); v.Add(new Vector3(0, -h, zMid));
            v.Add(new Vector3(0, 0, z1));
            for (int i = 0; i < 4; i++)
            {
                int a = b + 1 + i, c = b + 1 + (i + 1) % 4;
                t.AddRange(new[] { b, c, a, b + 5, a, c });
            }
        }
        Spindle(-0.16f, -0.12f, -0.06f, 0.018f, 0.018f);   // kabza
        Spindle(-0.07f, 0.02f, 0.2f, 0.035f, 0.007f);      // bicak
        var mesh = new Mesh { name = "FirlatilanBicak" };
        mesh.SetVertices(v);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
