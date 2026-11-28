using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Mermi gorunum tipi. Auto: nesne adindan cozulur.</summary>
public enum ProjectileLook
{
    Auto,
    CurseRune,        // Warlock: mor kristal (iblis, enerji)
    Shard,            // Skirmisher: obsidyen bicak, camgobegi kenar (iblis, enerji)
    Bolt,             // Marksman: celik arbalet oku (insan, fiziksel)
    CrimsonCrescent,  // Boss: kirmizi hilal bicak (iblis, enerji)
    Orb               // Yedek: kucuk parlak kure
}

/// <summary>
/// 2.5D: mermiyi 2D sprite yerine prosedurel 3D modelle gosterir. Projectile / BossProjectile kendi uzerine ekler.
/// 2D mermi (Rigidbody2D, carpisma, hasar) aynen kalir; bu bilesen yalniz gorseldir:
/// - Mermi SpriteRenderer'larini gizler (yok etmez).
/// - Mermiden bagimsiz bir "Visual3D" koku kurar; konum (x, y, DepthForY(y)), donus Tilt * yaw(hiz yonu).
/// - Gorsel hoverHeight kadar yukarida ucar; gercek carpisma noktasinda soluk toplamali bir zemin isigi kalir.
/// Dunyanin kurali: insan mermisi fiziksel (celik, kivilcim, neon yok); iblis mermisi enerji (neon, glitch).
/// </summary>
[DisallowMultipleComponent]
public class ProjectileVisual3D : MonoBehaviour
{
    public ProjectileLook look = ProjectileLook.Auto;

    [Tooltip("Model olcegi (1 = hedef boyut).")]
    public float scale = 1f;

    [Tooltip("Gorselin zeminden yuksekligi (oyun birimi, modelin yukari ekseni boyunca).")]
    public float hoverHeight = 0.45f;

    // ---- calisma durumu
    private Rigidbody2D rb;
    private Transform root;
    private Transform hover;
    private Transform bodyPivot;
    private Transform accentPivot;
    private Renderer bodyRenderer;
    private Renderer accentRenderer;
    private Renderer glowRenderer;
    private TrailRenderer trail;
    private Light pointLight;
    private bool ownsLight;
    private bool built;
    private bool deflected;
    private bool overcharged;
    private ProjectileLook resolvedLook;
    private Style style;
    private float baseScaleX = 1f;
    private float yaw;
    private float bodyAngle;
    private float accentAngle;
    private float nextGlitchTime;
    private float baseTrailWidth;
    private float baseLightIntensity;
    private float scaleFactor = 1f;

    private static int activeLights;
    private const int MaxLights = 6;

    private static readonly MaterialPropertyBlock Mpb = new MaterialPropertyBlock();
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

    private static readonly Color Violet = new Color32(0x8B, 0x5C, 0xF6, 255);
    private static readonly Color Cyan = new Color32(0x22, 0xD3, 0xEE, 255);
    private static readonly Color Crimson = new Color32(0xEF, 0x44, 0x44, 255);

    // ---- statik onbellek (gorunum basina tek Mesh, ortak Material)
    private static readonly Mesh[] BodyMeshes = new Mesh[6];
    private static readonly Mesh[] AccentMeshes = new Mesh[6];
    private static Mesh glowMesh;
    private static Material litMaterial;
    private static Material glowMaterial;
    private static Material trailMaterial;
    private static AnimationCurve trailWidthCurve;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        for (int i = 0; i < BodyMeshes.Length; i++)
        {
            BodyMeshes[i] = null;
            AccentMeshes[i] = null;
        }
        glowMesh = null;
        litMaterial = null;
        glowMaterial = null;
        trailMaterial = null;
        trailWidthCurve = null;
        activeLights = 0;
    }

    private struct Style
    {
        public Color body, bodyEmission, accent, accentEmission, trail, light, glow;
        public float metallic, smoothness, accentMetallic, accentSmoothness;
        public float lightIntensity, lightRange;
        public float bodySpin, accentSpin;
        public float trailTime, trailWidth, glowRadius;
        public bool glitch;
    }

    // ------------------------------------------------------------------ yasam dongusu

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        baseScaleX = Mathf.Max(0.0001f, Mathf.Abs(transform.localScale.x));
    }

    private void Start()
    {
        Build();
    }

    private void OnEnable()
    {
        if (root != null) root.gameObject.SetActive(true);
    }

    private void OnDisable()
    {
        if (root != null) root.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (ownsLight)
        {
            ownsLight = false;
            activeLights = Mathf.Max(0, activeLights - 1);
        }
        if (root != null)
            Destroy(root.gameObject);
    }

    /// <summary>Oyuncu mermiyi saptirdi: emisyon, iz ve isik oyuncunun camgobegine doner.</summary>
    public void SetDeflected()
    {
        if (deflected) return;
        deflected = true;
        if (built) ApplyColors();
    }

    // ------------------------------------------------------------------ kurulum

    private void Build()
    {
        if (built) return;

        Iso3DCamera.EnsureExists();

        resolvedLook = look == ProjectileLook.Auto ? ResolveLookFromName(name) : look;
        // Overcharge: EnemyCaster Instantiate sonrasi, Launch'tan once localScale'i buyutur (isaret bayragi yok).
        float ratio = Mathf.Abs(transform.localScale.x) / baseScaleX;
        overcharged = resolvedLook == ProjectileLook.CurseRune && ratio >= 1.2f;
        scaleFactor = Mathf.Max(0.05f, scale) * (overcharged ? 1.4f : 1f);
        style = GetStyle(resolvedLook, overcharged);

        HideSprites();
        EnsureSharedResources();

        var rootGo = new GameObject("ProjectileVisual3D");
        root = rootGo.transform;
        root.localScale = Vector3.one * scaleFactor;
        PlaceRoot();

        var hoverGo = new GameObject("Hover");
        hover = hoverGo.transform;
        hover.SetParent(root, false);
        hover.localPosition = new Vector3(0f, hoverHeight / scaleFactor, 0f);

        // Govde
        var bodyGo = new GameObject("Body");
        bodyPivot = bodyGo.transform;
        bodyPivot.SetParent(hover, false);
        bodyRenderer = AddMeshRenderer(bodyGo, GetBodyMesh(resolvedLook), litMaterial);

        // Aksan (yorungedeki parcalar, kanatcik, kenar)
        Mesh accentMesh = GetAccentMesh(resolvedLook);
        if (accentMesh != null)
        {
            var accentGo = new GameObject("Accent");
            accentPivot = accentGo.transform;
            accentPivot.SetParent(hover, false);
            accentRenderer = AddMeshRenderer(accentGo, accentMesh, litMaterial);
        }

        // Zemin isigi: gercek oyun noktasinda (hover 0)
        var glowGo = new GameObject("GroundGlow");
        glowGo.transform.SetParent(root, false);
        glowGo.transform.localPosition = new Vector3(0f, 0.02f / scaleFactor, 0f);
        float glowScale = style.glowRadius * (overcharged ? 1.4f : 1f) / scaleFactor;
        glowGo.transform.localScale = new Vector3(glowScale, 1f, glowScale);
        glowRenderer = AddMeshRenderer(glowGo, glowMesh, glowMaterial);

        // Iz
        var trailGo = new GameObject("Trail");
        trailGo.transform.SetParent(hover, false);
        trail = trailGo.AddComponent<TrailRenderer>();
        trail.time = style.trailTime;
        trail.minVertexDistance = 0.04f;
        baseTrailWidth = style.trailWidth * scaleFactor;
        trail.widthMultiplier = baseTrailWidth;
        trail.widthCurve = trailWidthCurve;
        trail.sharedMaterial = trailMaterial;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.numCapVertices = 2;
        trail.alignment = LineAlignment.View;

        // Isik: yalniz boss disi, en fazla MaxLights adet
        if (resolvedLook != ProjectileLook.CrimsonCrescent && activeLights < MaxLights)
        {
            int mask = 0;
            int l3d = Iso3DLayer.Index;
            int lArena = LayerMask.NameToLayer("Arena3D");
            if (l3d >= 0) mask |= 1 << l3d;
            if (lArena >= 0) mask |= 1 << lArena;
            if (mask != 0)
            {
                var lightGo = new GameObject("Light");
                lightGo.transform.SetParent(hover, false);
                pointLight = lightGo.AddComponent<Light>();
                pointLight.type = LightType.Point;
                pointLight.shadows = LightShadows.None;
                pointLight.cullingMask = mask;
                pointLight.range = style.lightRange * scaleFactor;
                baseLightIntensity = style.lightIntensity;
                pointLight.intensity = baseLightIntensity;
                ownsLight = true;
                activeLights++;
            }
        }

        Iso3DLayer.ApplyRecursively(rootGo);

        ApplyColors();
        trail.Clear();
        built = true;
        if (!isActiveAndEnabled) root.gameObject.SetActive(false);
    }

    private static Renderer AddMeshRenderer(GameObject go, Mesh mesh, Material mat)
    {
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return r;
    }

    private void HideSprites()
    {
        var sprites = GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < sprites.Length; i++)
            if (sprites[i] != null) sprites[i].enabled = false;
    }

    private static ProjectileLook ResolveLookFromName(string n)
    {
        if (string.IsNullOrEmpty(n)) return ProjectileLook.Orb;
        if (n.Contains("Caster")) return ProjectileLook.CurseRune;
        if (n.Contains("Dasher")) return ProjectileLook.Shard;
        if (n.Contains("Deadeye")) return ProjectileLook.Bolt;
        if (n.Contains("Boss")) return ProjectileLook.CrimsonCrescent;
        return ProjectileLook.Orb;
    }

    private static Style GetStyle(ProjectileLook l, bool overcharge)
    {
        var s = new Style
        {
            metallic = 0.2f, smoothness = 0.5f, accentMetallic = 0.2f, accentSmoothness = 0.5f,
            lightIntensity = 1.6f, lightRange = 2.6f,
            trailTime = 0.16f, trailWidth = 0.14f, glowRadius = 0.32f, glitch = true,
            trail = Violet, light = Violet, glow = new Color(Violet.r, Violet.g, Violet.b, 0.45f)
        };

        switch (l)
        {
            case ProjectileLook.CurseRune:
            {
                Color c = overcharge ? Crimson : Violet;
                s.body = c * 0.35f; s.body.a = 1f;
                s.bodyEmission = c * 2.2f;
                s.accent = c * 0.6f; s.accent.a = 1f;
                s.accentEmission = c * 3f;
                s.trail = c; s.light = c;
                s.glow = new Color(c.r, c.g, c.b, 0.5f);
                s.bodySpin = 220f; s.accentSpin = -420f;
                s.trailTime = 0.18f; s.trailWidth = 0.16f;
                break;
            }
            case ProjectileLook.Shard:
                s.body = new Color32(0x1C, 0x1C, 0x1F, 255);
                s.bodyEmission = Color.black;
                s.metallic = 0.7f; s.smoothness = 0.75f;
                s.accent = Cyan * 0.5f; s.accent.a = 1f;
                s.accentEmission = Cyan * 3.2f;
                s.trail = Cyan; s.light = Cyan;
                s.glow = new Color(Cyan.r, Cyan.g, Cyan.b, 0.4f);
                s.bodySpin = 540f; s.accentSpin = 540f;
                s.trailTime = 0.14f; s.trailWidth = 0.11f; s.glowRadius = 0.28f;
                break;
            case ProjectileLook.Bolt:
                // Insan: celik govde, emisyon yok; temiz, soluk-sicak iz.
                s.body = new Color(0.62f, 0.64f, 0.68f, 1f);
                s.bodyEmission = Color.black;
                s.metallic = 0.9f; s.smoothness = 0.65f;
                s.accent = new Color(0.45f, 0.26f, 0.16f, 1f);
                s.accentEmission = Color.black;
                s.accentMetallic = 0f; s.accentSmoothness = 0.2f;
                s.trail = new Color(1f, 0.93f, 0.78f, 1f);
                s.light = new Color(1f, 0.88f, 0.65f, 1f);
                s.lightIntensity = 0.6f; s.lightRange = 1.6f;
                s.glow = new Color(1f, 0.9f, 0.7f, 0.14f);
                s.bodySpin = 160f; s.accentSpin = 160f;
                s.trailTime = 0.15f; s.trailWidth = 0.05f; s.glowRadius = 0.26f;
                s.glitch = false;
                break;
            case ProjectileLook.CrimsonCrescent:
                s.body = new Color(0.28f, 0.03f, 0.05f, 1f);
                s.bodyEmission = Crimson * 2.6f;
                s.metallic = 0.3f; s.smoothness = 0.6f;
                s.trail = Crimson; s.light = Crimson;
                s.glow = new Color(Crimson.r, Crimson.g, Crimson.b, 0.5f);
                s.bodySpin = 100f; s.accentSpin = 0f;
                s.trailTime = 0.2f; s.trailWidth = 0.22f; s.glowRadius = 0.5f;
                break;
            default:
                s.body = Violet * 0.4f; s.body.a = 1f;
                s.bodyEmission = Violet * 2.5f;
                s.bodySpin = 180f;
                s.trailWidth = 0.1f; s.glowRadius = 0.26f;
                break;
        }
        return s;
    }

    // ------------------------------------------------------------------ renkler

    private void ApplyColors()
    {
        Color bodyEmission = style.bodyEmission;
        Color accentEmission = style.accentEmission;
        Color trailColor = style.trail;
        Color lightColor = style.light;
        Color glowColor = style.glow;

        if (deflected)
        {
            // Saptirilan mermi oyuncunun rengine doner (camgobegi).
            bodyEmission = Cyan * 2.2f;
            accentEmission = Cyan * 3f;
            trailColor = Cyan;
            lightColor = Cyan;
            glowColor = new Color(Cyan.r, Cyan.g, Cyan.b, Mathf.Max(0.35f, style.glow.a));
        }

        SetBlock(bodyRenderer, style.body, bodyEmission, style.metallic, style.smoothness);
        if (accentRenderer != null)
            SetBlock(accentRenderer, style.accent, accentEmission, style.accentMetallic, style.accentSmoothness);

        if (glowRenderer != null)
        {
            Mpb.Clear();
            Mpb.SetColor(BaseColorId, glowColor);
            glowRenderer.SetPropertyBlock(Mpb);
        }

        if (trail != null)
        {
            Color a = trailColor; a.a = 0.85f;
            Color b = trailColor; b.a = 0f;
            trail.startColor = a;
            trail.endColor = b;
        }

        if (pointLight != null)
            pointLight.color = lightColor;
    }

    private static void SetBlock(Renderer r, Color baseColor, Color emission, float metallic, float smoothness)
    {
        Mpb.Clear();
        Mpb.SetColor(BaseColorId, baseColor);
        Mpb.SetColor(EmissionColorId, emission);
        Mpb.SetFloat(MetallicId, metallic);
        Mpb.SetFloat(SmoothnessId, smoothness);
        r.SetPropertyBlock(Mpb);
    }

    // ------------------------------------------------------------------ her kare

    private void LateUpdate()
    {
        if (!built || root == null) return;

        Vector2 v = rb != null ? rb.linearVelocity : Vector2.zero;
        if (v.sqrMagnitude > 0.0001f)
            yaw = Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg;
        else
        {
            // Hiz yoksa (Launch oncesi) 2D donusten yon al: +X ekseni ilerleme yonudur.
            Vector3 r = transform.right;
            if (r.x * r.x + r.y * r.y > 0.0001f)
                yaw = Mathf.Atan2(r.x, r.y) * Mathf.Rad2Deg;
        }
        PlaceRoot();

        float dt = Time.deltaTime;
        bodyAngle += style.bodySpin * dt;
        bodyPivot.localRotation = Quaternion.Euler(0f, 0f, bodyAngle);
        if (accentPivot != null)
        {
            accentAngle += style.accentSpin * dt;
            accentPivot.localRotation = Quaternion.Euler(0f, 0f, accentAngle);
        }

        // Iblis mermisi: iz genisliginde ve isikta ara sira glitch titresimi
        if (style.glitch && Time.time >= nextGlitchTime)
        {
            nextGlitchTime = Time.time + Random.Range(0.04f, 0.12f);
            bool spike = Random.value < 0.25f;
            if (trail != null)
                trail.widthMultiplier = baseTrailWidth * (spike ? Random.Range(0.3f, 1.7f) : 1f);
            if (pointLight != null)
                pointLight.intensity = baseLightIntensity * (spike ? Random.Range(0.5f, 1.3f) : 1f);
        }
    }

    private void PlaceRoot()
    {
        Vector3 p = transform.position;
        root.position = new Vector3(p.x, p.y, Iso3DSettings.DepthForY(p.y));
        root.rotation = Iso3DSettings.Tilt * Quaternion.Euler(0f, yaw, 0f);
    }

    // ------------------------------------------------------------------ ortak kaynaklar

    private static void EnsureSharedResources()
    {
        if (litMaterial == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            litMaterial = new Material(shader) { name = "ProjectileLit (runtime)", hideFlags = HideFlags.HideAndDontSave };
            litMaterial.EnableKeyword("_EMISSION");
            litMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        if (trailMaterial == null)
            trailMaterial = CreateParticleMaterial("ProjectileTrail (runtime)", BlendMode.OneMinusSrcAlpha);
        if (glowMaterial == null)
            glowMaterial = CreateParticleMaterial("ProjectileGlow (runtime)", BlendMode.One);
        if (trailWidthCurve == null)
            trailWidthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        if (glowMesh == null)
            glowMesh = BuildGlowDisc();
    }

    /// <summary>Seffaf (Alpha) veya toplamali (One) parcacik malzemesi; tepe rengi x _BaseColor.</summary>
    private static Material CreateParticleMaterial(string matName, BlendMode dst)
    {
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
        var m = new Material(shader) { name = matName, hideFlags = HideFlags.HideAndDontSave };
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", dst == BlendMode.One ? 2f : 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)dst);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetColor("_BaseColor", Color.white);
        return m;
    }

    private static Mesh GetBodyMesh(ProjectileLook l)
    {
        int i = (int)l;
        if (BodyMeshes[i] == null) BuildMeshes(l);
        return BodyMeshes[i];
    }

    private static Mesh GetAccentMesh(ProjectileLook l)
    {
        int i = (int)l;
        if (BodyMeshes[i] == null) BuildMeshes(l);
        return AccentMeshes[i];
    }

    // ------------------------------------------------------------------ mesh uretimi
    // Tum modeller: +Z ileri, +Y yukari, birim = oyun birimi. Duz golgelemeli (her ucgenin kendi tepeleri).

    private static void BuildMeshes(ProjectileLook l)
    {
        var body = new MeshBuilder();
        MeshBuilder accent = null;

        switch (l)
        {
            case ProjectileLook.CurseRune:
                BuildCurseRune(body, out accent);
                break;
            case ProjectileLook.Shard:
                BuildShard(body, out accent);
                break;
            case ProjectileLook.Bolt:
                BuildBolt(body, out accent);
                break;
            case ProjectileLook.CrimsonCrescent:
                BuildCrescent(body);
                break;
            default:
                BuildOrb(body, 0.12f);
                break;
        }

        BodyMeshes[(int)l] = body.ToMesh("ProjectileBody_" + l);
        AccentMeshes[(int)l] = accent != null ? accent.ToMesh("ProjectileAccent_" + l) : null;
    }

    // Uzun altigen kristal (~0.55) + 3 yorunge parcasi
    private static void BuildCurseRune(MeshBuilder b, out MeshBuilder accent)
    {
        const float r = 0.085f, half = 0.275f, mid = 0.08f;
        Vector3[] rBack = MeshBuilder.Ring(6, r, r, -mid, 0f);
        Vector3[] rFront = MeshBuilder.Ring(6, r, r, mid, 0f);
        Vector3 c = Vector3.zero;
        b.Prism(rBack, rFront, c);
        b.Cone(new Vector3(0f, 0f, half), rFront, new Vector3(0f, 0f, mid));
        b.Cone(new Vector3(0f, 0f, -half), rBack, new Vector3(0f, 0f, -mid));

        accent = new MeshBuilder();
        for (int i = 0; i < 3; i++)
        {
            float ang = i * 120f * Mathf.Deg2Rad;
            Vector3 center = new Vector3(Mathf.Cos(ang) * 0.19f, Mathf.Sin(ang) * 0.19f, (i - 1) * 0.11f);
            accent.Octahedron(center, 0.035f, 0.035f, 0.075f);
        }
    }

    // Ince uzun cift uclu bicak (~0.7) + parlak sirt
    private static void BuildShard(MeshBuilder b, out MeshBuilder accent)
    {
        const float tip = 0.35f, z = 0.09f;
        Vector3[] rBack = MeshBuilder.Ring(4, 0.07f, 0.02f, -z, 0f);
        Vector3[] rFront = MeshBuilder.Ring(4, 0.07f, 0.02f, z, 0f);
        Vector3 c = Vector3.zero;
        b.Prism(rBack, rFront, c);
        b.Cone(new Vector3(0f, 0f, tip), rFront, new Vector3(0f, 0f, z));
        b.Cone(new Vector3(0f, 0f, -tip), rBack, new Vector3(0f, 0f, -z));

        accent = new MeshBuilder();
        const float ridgeTip = 0.30f, rz = 0.1f;
        Vector3[] aBack = MeshBuilder.Ring(4, 0.012f, 0.034f, -rz, 0f);
        Vector3[] aFront = MeshBuilder.Ring(4, 0.012f, 0.034f, rz, 0f);
        accent.Prism(aBack, aFront, c);
        accent.Cone(new Vector3(0f, 0f, ridgeTip), aFront, new Vector3(0f, 0f, rz));
        accent.Cone(new Vector3(0f, 0f, -ridgeTip), aBack, new Vector3(0f, 0f, -rz));
    }

    // Celik arbalet oku (~0.8): mil, piramit uc, 3 kanatcik
    private static void BuildBolt(MeshBuilder b, out MeshBuilder accent)
    {
        const float zBack = -0.4f, zHeadBase = 0.24f, zTip = 0.4f;
        Vector3[] sBack = MeshBuilder.Ring(6, 0.016f, 0.016f, zBack, 0f);
        Vector3[] sFront = MeshBuilder.Ring(6, 0.016f, 0.016f, zHeadBase, 0f);
        Vector3 shaftCenter = new Vector3(0f, 0f, (zBack + zHeadBase) * 0.5f);
        b.Prism(sBack, sFront, shaftCenter);
        b.Cap(sBack, new Vector3(0f, 0f, zBack), shaftCenter);

        Vector3[] head = MeshBuilder.Ring(4, 0.045f, 0.045f, zHeadBase, 45f);
        Vector3 headCenter = new Vector3(0f, 0f, (zHeadBase + zTip) * 0.5f);
        b.Cone(new Vector3(0f, 0f, zTip), head, new Vector3(0f, 0f, zHeadBase));
        b.Cap(head, new Vector3(0f, 0f, zHeadBase), headCenter);

        accent = new MeshBuilder();
        for (int i = 0; i < 3; i++)
        {
            Quaternion rot = Quaternion.Euler(0f, 0f, i * 120f);
            accent.Box(new Vector3(0f, 0.04f, -0.33f), new Vector3(0.005f, 0.03f, 0.07f), rot);
        }
    }

    // Hilal bicak (~0.9 genis): disbukey on (+Z), uclar geride
    private static void BuildCrescent(MeshBuilder b)
    {
        const int n = 12;
        const float halfW = 0.45f, zShift = -0.05f;
        var slices = new Vector3[n + 1][];
        for (int k = 0; k <= n; k++)
        {
            float u = -1f + 2f * k / n;
            float x = halfW * u;
            float u2 = u * u;
            float zo = 0.30f - 0.50f * u2 + zShift;
            float zi = 0.12f - 0.32f * u2 + zShift;
            float zm = (zo + zi) * 0.5f;
            float h = 0.012f + 0.035f * (1f - u2);
            slices[k] = new[]
            {
                new Vector3(x, 0f, zo),
                new Vector3(x, h, zm),
                new Vector3(x, 0f, zi),
                new Vector3(x, -h, zm)
            };
        }

        for (int k = 0; k < n; k++)
        {
            Vector3[] a = slices[k], c = slices[k + 1];
            Vector3 inside = Vector3.zero;
            for (int j = 0; j < 4; j++) inside += a[j] + c[j];
            inside /= 8f;
            for (int j = 0; j < 4; j++)
            {
                int j2 = (j + 1) & 3;
                b.Quad(a[j], a[j2], c[j2], c[j], inside);
            }
        }
    }

    private static void BuildOrb(MeshBuilder b, float radius)
    {
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
        var v = new[]
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
        };
        for (int i = 0; i < v.Length; i++) v[i] = v[i].normalized * radius;
        int[] f =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
            1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
            4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };
        for (int i = 0; i < f.Length; i += 3)
            b.Tri(v[f[i]], v[f[i + 1]], v[f[i + 2]], Vector3.zero);
    }

    // Yaricapi 1 olan yumusak zemin diski (+Y'ye bakar); tepe alfa merkezden kenara 1 -> 0
    private static Mesh BuildGlowDisc()
    {
        var b = new MeshBuilder();
        const int seg = 20;
        var rim = MeshBuilder.RingXZ(seg, 1f);
        Vector3 inside = new Vector3(0f, -1f, 0f);
        for (int i = 0; i < seg; i++)
            b.Tri(Vector3.zero, rim[i], rim[(i + 1) % seg], inside);
        Mesh m = b.ToMesh("ProjectileGlowDisc");
        var verts = m.vertices;
        var cols = new Color[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            float a = Mathf.Clamp01(1f - new Vector2(verts[i].x, verts[i].z).magnitude);
            cols[i] = new Color(1f, 1f, 1f, a * a);
        }
        m.colors = cols;
        return m;
    }

    /// <summary>
    /// Duz golgelemeli mesh yardimcisi. Her ucgen kendi tepelerini alir; sarim yonu, verilen "ic nokta"ya
    /// gore otomatik duzeltilir (Unity: on yuz saat yonu, normal = Cross(b-a, c-a)). Parcalar icin ic nokta
    /// parcanin icinde (konveks ise merkezi) olmalidir.
    /// </summary>
    private sealed class MeshBuilder
    {
        private readonly List<Vector3> verts = new List<Vector3>();
        private readonly List<Vector3> norms = new List<Vector3>();
        private readonly List<int> tris = new List<int>();

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-9f) return; // dejenere ucgen
            Vector3 centroid = (a + b + c) / 3f;
            if (Vector3.Dot(n, centroid - inside) < 0f)
            {
                Vector3 t = b; b = c; c = t;
                n = -n;
            }
            n.Normalize();
            int s = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(n); norms.Add(n); norms.Add(n);
            tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            Tri(a, b, c, inside);
            Tri(a, c, d, inside);
        }

        /// <summary>Iki halka arasi yan yuzeyler (halkalar ayni sayida tepe).</summary>
        public void Prism(Vector3[] a, Vector3[] b, Vector3 inside)
        {
            int n = a.Length;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Quad(a[i], a[j], b[j], b[i], inside);
            }
        }

        /// <summary>Halkadan tepeye koni/piramit yuzeyi.</summary>
        public void Cone(Vector3 apex, Vector3[] ring, Vector3 inside)
        {
            int n = ring.Length;
            for (int i = 0; i < n; i++)
                Tri(apex, ring[i], ring[(i + 1) % n], inside);
        }

        /// <summary>Halkayi merkezle kapatan kapak.</summary>
        public void Cap(Vector3[] ring, Vector3 center, Vector3 inside)
        {
            int n = ring.Length;
            for (int i = 0; i < n; i++)
                Tri(center, ring[i], ring[(i + 1) % n], inside);
        }

        public void Octahedron(Vector3 c, float rx, float ry, float rz)
        {
            Vector3 px = c + new Vector3(rx, 0, 0), nx = c - new Vector3(rx, 0, 0);
            Vector3 py = c + new Vector3(0, ry, 0), ny = c - new Vector3(0, ry, 0);
            Vector3 pz = c + new Vector3(0, 0, rz), nz = c - new Vector3(0, 0, rz);
            Tri(py, px, pz, c); Tri(py, pz, nx, c); Tri(py, nx, nz, c); Tri(py, nz, px, c);
            Tri(ny, pz, px, c); Tri(ny, nx, pz, c); Tri(ny, nz, nx, c); Tri(ny, px, nz, c);
        }

        public void Box(Vector3 center, Vector3 half, Quaternion rot)
        {
            var p = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    (i & 1) == 0 ? -half.x : half.x,
                    (i & 2) == 0 ? -half.y : half.y,
                    (i & 4) == 0 ? -half.z : half.z);
                p[i] = rot * (center + corner);
            }
            Vector3 inside = rot * center;
            // Yuzler: -x, +x, -y, +y, -z, +z (koseler bit maskesiyle)
            Quad(p[0], p[2], p[6], p[4], inside);
            Quad(p[1], p[3], p[7], p[5], inside);
            Quad(p[0], p[1], p[5], p[4], inside);
            Quad(p[2], p[3], p[7], p[6], inside);
            Quad(p[0], p[1], p[3], p[2], inside);
            Quad(p[4], p[5], p[7], p[6], inside);
        }

        public Mesh ToMesh(string meshName)
        {
            var m = new Mesh { name = meshName, hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>XY duzleminde (z sabit) elips halka; startDeg tepelerin baslangic acisi.</summary>
        public static Vector3[] Ring(int n, float rx, float ry, float z, float startDeg)
        {
            var r = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = (startDeg + 360f * i / n) * Mathf.Deg2Rad;
                r[i] = new Vector3(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry, z);
            }
            return r;
        }

        /// <summary>XZ duzleminde (y = 0) daire halkasi.</summary>
        public static Vector3[] RingXZ(int n, float radius)
        {
            var r = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = 2f * Mathf.PI * i / n;
                r[i] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            }
            return r;
        }
    }
}
