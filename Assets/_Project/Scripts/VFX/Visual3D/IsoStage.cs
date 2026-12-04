using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Derinlik kamerasi (sahne kipi). Uc ayri katmani (arena arka plani, 2D oyun dunyasi, 3D karakterler) tek bir
/// PERSPEKTIF 3D kamerada birlestirir:
///
///   - "Yakalama kamerasi" 2D oyun katmanini (uyarilar, yaylar, golgeler, izler, yazilar) seffaf bir dokuya cizer.
///   - Bu doku, egik zemin duzlemine serilmis bir dortgende gosterilir; dortgen 2D kameranin gordugu alani
///     (x, y) -> (x, y, DepthForY(y)) kuraliyla kaplar. Boylece 2D ogeler 3D karakterlerin durdugu noktalarla
///     her kamera acisinda ustu uste gelir.
///   - Sahne kamerasi Arena3D + zemin dokusu + Visual3D katmanlarini birlikte, perspektifle ekrana cizer.
///
/// Sonuc: yan duvarlar daralir, ondeki buyur, yay ve uyarilar zeminde perspektifle yatar, duvar karakteri orter,
/// post-islem (neon) tek kameraya uygulanir.
///
/// Oynanis degismez: fizik hala XY duzleminde. Fareyle nisan IsoView.ScreenToGameplay ile zemin duzlemine indirilir.
/// Ana kamera yerinde kalir (Cinemachine onu surmeye devam eder, Camera.main ayni); yalniz hicbir sey cizmez.
///
/// Kapatma: IsoStage.Enabled = false (editorde ve gelistirme build'inde F9, menu TempoBlade/2.5D/Derinlik Kamerasi).
/// Kapaliyken eski uc katmanli ortografik duzen (Iso3DCamera + Iso3DBackgroundCamera) calisir.
/// Play'de kendiliginden kurulur (Iso3DCamera.EnsureExists cagirir); sahneye bir sey eklemek gerekmez.
/// </summary>
[DefaultExecutionOrder(10000)]
public class IsoStage : MonoBehaviour
{
    private const string PrefsKey = "TempoBlade.DepthCamera";
    private const string GroundShaderFile = "TempoStageGround";

    [Header("Kadraj")]
    [Tooltip("Dikey gorus acisi. Kucuk = az perspektif (teleobjektif), buyuk = cok perspektif.")]
    [Range(10f, 50f)] public float fieldOfView = 24f;
    [Tooltip("Ana kameranin ortografik boyutuna gore yakinlik. 1 = ayni kadraj, kucuk = daha yakin.")]
    [Range(0.5f, 1.2f)] public float zoom = 0.85f;
    [Tooltip("Kameranin yere dogru ek egimi (derece). Arti deger kamerayi alcaltir: ufuk yukselir, duvarlar gorunur.")]
    [Range(-10f, 15f)] public float extraPitch = 5f;
    [Tooltip("2D katmanin, ana kameranin gordugu alanin kac kati kadar yakalanacagi (perspektifte uzak kenar daha genis gorur).")]
    [Range(1f, 2.5f)] public float coverage = 1.6f;
    [Tooltip("Tempo kademesine gore yakinlasma (T0..T3).")]
    public float[] tierZoom = { 1f, 1f, 0.97f, 0.93f };
    public Color voidColor = new Color(0.02f, 0.02f, 0.025f, 1f);

    [Header("Darbe tepmesi")]
    public float kickStiffness = 180f;
    public float kickDamping = 16f;
    public float maxKick = 0.5f;

    private static IsoStage instance;
    private static bool enabledLoaded;
    private static bool stageEnabled = true;

    private Camera source;
    private Camera stageCamera;
    private Camera captureCamera;
    private RenderTexture groundTexture;
    private MeshRenderer groundRenderer;
    private Mesh groundMesh;
    private Material groundMaterial;
    private readonly Vector3[] groundVertices = new Vector3[4];
    private readonly Vector2[] groundUvs = new Vector2[4];
    private bool groundClipped;

    /// <summary>
    /// Dilim: 2D zemin katmani (uyari, yay, golge) bu oyun dikdortgeninin disinda cizilmez, yoksa ucurumun ustunde de
    /// gorunur. Yalniz AstralSlice.Active iken okunur; UV ayni oranda kirpildigi icin icerik kaymaz.
    /// </summary>
    public static Rect? SliceGroundClip { get; set; }

    /// <summary>
    /// Dilim: kadrajin oyun duzlemindeki kaymasi. Place() icinde hem sahne kamerasina hem 2D yakalamaya birlikte uygulanir;
    /// IsoView sahne kamerasindan hesapladigi icin nisan tutarli kalir. Yalniz AstralSlice.Active iken okunur.
    /// </summary>
    public static Vector2 SliceFocusShift { get; set; }
    /// <summary>Dilim kamera deneyi: zemin normali cevresinde donus (derece) ve kadraj carpani. Varsayilan 0 ve 1.</summary>
    public static float SliceYaw { get; set; }
    public static float SliceZoom { get; set; } = 1f;
    /// <summary>
    /// Hat 3F boss kadraji (oyun duzlemi): doluyken kadraj bu dikdortgene ortalanir ve onu ekrana alacak kadar acilir (yalniz
    /// acar, daraltmaz; 0,6 sn gecis). 2D yakalama ve sahne kamerasi birlikte kayar (nisan tutarli). Bos: eski davranis.
    /// </summary>
    public static Rect? BossFrame { get; set; }
    private float bossBlend;
    private Rect bossFrameLast;

    private bool active;
    private bool shaderMissing;
    private int sourceMask;
    private bool sourceMaskSaved;
    private float currentTierZoom = 1f;
    private Vector2 kickOffset;
    private Vector2 kickVelocity;
    private int lastPlacedFrame = -1;

    /// <summary>Derinlik kamerasi istenen kip mi (oyuncu/gelistirici ayari).</summary>
    public static bool Enabled
    {
        get
        {
            if (!enabledLoaded)
            {
                stageEnabled = SaveSandbox.Active || PlayerPrefs.GetInt(PrefsKey, 1) != 0;
                enabledLoaded = true;
            }
            return stageEnabled;
        }
        set
        {
            stageEnabled = value;
            enabledLoaded = true;
            if (!SaveSandbox.Active) PlayerPrefs.SetInt(PrefsKey, value ? 1 : 0);
        }
    }

    /// <summary>Sahne kipi su an calisiyor mu.</summary>
    public static bool Active => instance != null && instance.active;

    /// <summary>Sahne kipi calisiyorsa ekrana cizen perspektif kamera; degilse null.</summary>
    public static Camera ActiveCamera => Active ? instance.stageCamera : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        enabledLoaded = false;
        SliceGroundClip = null;
        SliceFocusShift = Vector2.zero;
        SliceYaw = 0f;
        SliceZoom = 1f;
        BossFrame = null;
    }

    /// <summary>Play'de sahne kipi nesnesi yoksa olusturur (sahneyle birlikte yok olur, sonraki sahnede yeniden kurulur).</summary>
    public static void EnsureExists()
    {
        if (!Application.isPlaying || instance != null) return;
        if (Iso3DLayer.Index < 0) return;
        instance = new GameObject("IsoStage (runtime)").AddComponent<IsoStage>();
    }

    /// <summary>Darbe yonunde kamera tepmesi (oyun birimi/sn hiz). Sahne kipi kapaliyken etkisizdir.</summary>
    public static void Kick(Vector2 direction, float impulse)
    {
        if (!Active || direction.sqrMagnitude < 0.0001f) return;
        instance.kickVelocity += direction.normalized * impulse * TempoSettings.ScreenShake;
    }

    private void Awake()
    {
        instance = this;
        RenderPipelineManager.beginContextRendering += OnBeginContextRendering;
    }

    private void OnDestroy()
    {
        RenderPipelineManager.beginContextRendering -= OnBeginContextRendering;
        Deactivate();
        if (captureCamera != null) captureCamera.targetTexture = null;
        if (groundTexture != null)
        {
            groundTexture.Release();
            Destroy(groundTexture);
        }

        if (groundMesh != null) Destroy(groundMesh);
        if (groundMaterial != null) Destroy(groundMaterial);
        if (instance == this) instance = null;
    }

    private void Update()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null && keyboard.f9Key.wasPressedThisFrame)
        {
            Enabled = !Enabled;
            Debug.Log("IsoStage: derinlik kamerasi " + (Enabled ? "ACIK" : "KAPALI") + " (F9).");
        }
#endif

        // Darbe tepmesi: yay-sonum, olceksiz zaman (vurus duraklamasinda da calisir).
        float remaining = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        while (remaining > 0f)
        {
            float dt = Mathf.Min(remaining, 0.008f);
            remaining -= dt;
            kickVelocity += (-kickStiffness * kickOffset - kickDamping * kickVelocity) * dt;
            kickOffset += kickVelocity * dt;
        }

        if (kickOffset.sqrMagnitude > maxKick * maxKick) kickOffset = kickOffset.normalized * maxKick;

        float wanted = 1f;
        if (TempoManager.Instance != null && tierZoom != null && tierZoom.Length > 0)
        {
            int tier = Mathf.Clamp((int)TempoManager.Instance.CurrentTier, 0, tierZoom.Length - 1);
            wanted = Mathf.Max(0.5f, tierZoom[tier]);
        }

        currentTierZoom = Mathf.Lerp(currentTierZoom, wanted, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
    }

    private void LateUpdate()
    {
        bool want = Enabled && !shaderMissing && ResolveSource();
        if (want && !active) Activate();
        else if (!want && active) Deactivate();

        if (active) Place();
    }

    // Cinemachine ana kamerayi LateUpdate'te tasir; cizimden hemen once yeniden yerlestir ki 2D doku ile zemin kaymasin.
    private void OnBeginContextRendering(ScriptableRenderContext context, System.Collections.Generic.List<Camera> cameras)
    {
        if (active && source != null) Place();
    }

    private bool ResolveSource()
    {
        if (source != null) return true;
        Camera main = Camera.main;
        if (main == null || main == stageCamera || main == captureCamera) return false;
        source = main;
        return true;
    }

    // ------------------------------------------------------------------ ac / kapat

    private void Activate()
    {
        if (!Build())
        {
            shaderMissing = true;
            return;
        }

        int hidden = LayerBit(Iso3DLayer.Index) | LayerBit(Iso3DBackgroundCamera.LayerIndex);
        if (!sourceMaskSaved)
        {
            sourceMask = source.cullingMask;
            sourceMaskSaved = true;
        }

        captureCamera.cullingMask = sourceMask & ~hidden;
        // Ana kamera yerinde ve etiketli kalir (Cinemachine, Camera.main) ama hicbir sey cizmez.
        source.cullingMask = 0;

        stageCamera.enabled = true;
        captureCamera.enabled = true;
        groundRenderer.enabled = true;
        active = true;
        lastPlacedFrame = -1;
    }

    private void Deactivate()
    {
        if (!active && !sourceMaskSaved) return;
        active = false;
        if (stageCamera != null) stageCamera.enabled = false;
        if (captureCamera != null) captureCamera.enabled = false;
        if (groundRenderer != null) groundRenderer.enabled = false;
        if (source != null && sourceMaskSaved)
        {
            int hidden = LayerBit(Iso3DLayer.Index) | LayerBit(Iso3DBackgroundCamera.LayerIndex);
            source.cullingMask = sourceMask & ~hidden;
        }

        sourceMaskSaved = false;
    }

    private static int LayerBit(int layer) => layer >= 0 ? 1 << layer : 0;

    // ------------------------------------------------------------------ kurulum

    private bool Build()
    {
        if (stageCamera != null) return true;

        Shader groundShader = TempoNeon.LoadShader(GroundShaderFile);
        if (groundShader == null)
        {
            Debug.LogWarning("IsoStage: Resources/Shaders/TempoStageGround bulunamadi; eski ortografik duzen kullaniliyor.");
            return false;
        }

        int universal = FindUniversalRendererIndex();
        if (universal < 0)
        {
            Debug.LogWarning("IsoStage: URP renderer listesinde 3D (Universal) renderer yok; eski duzen kullaniliyor.");
            return false;
        }

        // 1) 2D katmani dokuya cizen kamera (ana kameranin ayarlariyla, varsayilan 2D renderer).
        var captureGo = new GameObject("IsoStage GroundCapture");
        captureGo.transform.SetParent(transform, false);
        captureCamera = captureGo.AddComponent<Camera>();
        captureCamera.CopyFrom(source);
        captureCamera.orthographic = true;
        captureCamera.clearFlags = CameraClearFlags.SolidColor;
        captureCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        captureCamera.allowHDR = false;
        captureCamera.allowMSAA = false;
        captureCamera.depth = source.depth - 5f;
        var captureData = captureCamera.GetUniversalAdditionalCameraData();
        captureData.renderType = CameraRenderType.Base;
        captureData.renderPostProcessing = false; // post-islem alfa kanalini bozar
        captureData.renderShadows = false;

        // 2) Ekrana cizen perspektif kamera.
        var stageGo = new GameObject("IsoStage Camera");
        stageGo.transform.SetParent(transform, false);
        stageCamera = stageGo.AddComponent<Camera>();
        stageCamera.orthographic = false;
        stageCamera.nearClipPlane = 0.3f;
        stageCamera.farClipPlane = 600f;
        stageCamera.clearFlags = CameraClearFlags.SolidColor;
        stageCamera.backgroundColor = voidColor;
        stageCamera.depth = source.depth + 10f;
        stageCamera.cullingMask = LayerBit(Iso3DLayer.Index) | LayerBit(Iso3DBackgroundCamera.LayerIndex);
        var stageData = stageCamera.GetUniversalAdditionalCameraData();
        stageData.renderType = CameraRenderType.Base;
        stageData.SetRenderer(universal);
        stageData.renderShadows = true;
        stageData.renderPostProcessing = false; // TempoNeonDirector oynanista acar

        // 3) Zemin dortgeni.
        var groundGo = new GameObject("IsoStage Ground");
        groundGo.transform.SetParent(transform, false);
        if (Iso3DLayer.Index >= 0) groundGo.layer = Iso3DLayer.Index;
        groundMesh = new Mesh { name = "IsoStageGround" };
        groundMesh.MarkDynamic();
        groundMesh.vertices = groundVertices;
        groundMesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        groundMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        groundGo.AddComponent<MeshFilter>().sharedMesh = groundMesh;
        groundRenderer = groundGo.AddComponent<MeshRenderer>();
        groundMaterial = new Material(groundShader) { name = "IsoStageGround (runtime)", hideFlags = HideFlags.DontSave };
        groundRenderer.sharedMaterial = groundMaterial;
        groundRenderer.shadowCastingMode = ShadowCastingMode.Off;
        groundRenderer.receiveShadows = false;

        stageCamera.enabled = false;
        captureCamera.enabled = false;
        groundRenderer.enabled = false;
        return true;
    }

    private static int FindUniversalRendererIndex()
    {
        if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset urp) return -1;
        var list = urp.rendererDataList;
        for (int i = 0; i < list.Length; i++)
            if (list[i] is UniversalRendererData) return i;
        return -1;
    }

    private void EnsureTexture(float scale)
    {
        int w = Mathf.Clamp(Mathf.RoundToInt(Screen.width * scale), 16, 4096);
        int h = Mathf.Clamp(Mathf.RoundToInt(Screen.height * scale), 16, 4096);
        if (groundTexture != null && groundTexture.width == w && groundTexture.height == h) return;

        if (groundTexture != null)
        {
            captureCamera.targetTexture = null;
            groundTexture.Release();
            Destroy(groundTexture);
        }

        groundTexture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32)
        {
            name = "IsoStage_Ground2D",
            antiAliasing = 1,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        groundTexture.Create();
        captureCamera.targetTexture = groundTexture;
        groundMaterial.mainTexture = groundTexture;
    }

    // ------------------------------------------------------------------ yerlestirme

    private void Place()
    {
        if (source == null || stageCamera == null) return;
        // Ayni karede iki kez (LateUpdate + cizim oncesi) cagrilir; ikincisi Cinemachine'in son konumunu yakalar.
        lastPlacedFrame = Time.frameCount;

        Vector3 mainPosition = source.transform.position;
        if (AstralSlice.Active) mainPosition += (Vector3)SliceFocusShift;
        float mainSize = Mathf.Max(0.5f, source.orthographicSize);
        float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : source.aspect;
        ApplyBossFrame(ref mainPosition, ref mainSize, aspect);

        // 2D yakalama: ana kamerayla ayni merkez, daha genis alan.
        float cover = Mathf.Max(1f, coverage);
        EnsureTexture(Mathf.Min(cover, 1.5f));
        captureCamera.transform.SetPositionAndRotation(mainPosition, Quaternion.identity);
        captureCamera.orthographicSize = mainSize * cover;
        captureCamera.aspect = aspect;

        float halfHeight = mainSize * cover;
        float halfWidth = halfHeight * aspect;
        float left = mainPosition.x - halfWidth, right = mainPosition.x + halfWidth;
        float bottom = mainPosition.y - halfHeight, top = mainPosition.y + halfHeight;
        bool clip = AstralSlice.Active && SliceGroundClip.HasValue;
        if (clip || groundClipped)
        {
            float l = left, r = right, b = bottom, t = top;
            if (clip)
            {
                Rect area = SliceGroundClip.Value;
                l = Mathf.Clamp(area.xMin, left, right);
                r = Mathf.Clamp(area.xMax, l, right);
                b = Mathf.Clamp(area.yMin, bottom, top);
                t = Mathf.Clamp(area.yMax, b, top);
            }
            float u0 = Mathf.InverseLerp(left, right, l), u1 = Mathf.InverseLerp(left, right, r);
            float v0 = Mathf.InverseLerp(bottom, top, b), v1 = Mathf.InverseLerp(bottom, top, t);
            groundUvs[0] = new Vector2(u0, v0);
            groundUvs[1] = new Vector2(u1, v0);
            groundUvs[2] = new Vector2(u1, v1);
            groundUvs[3] = new Vector2(u0, v1);
            groundMesh.uv = groundUvs; // kapi kapaninca bir kez tam (0-1) UV'ye doner
            groundClipped = clip;
            left = l;
            right = r;
            bottom = b;
            top = t;
        }
        groundVertices[0] = OnGround(left, bottom);
        groundVertices[1] = OnGround(right, bottom);
        groundVertices[2] = OnGround(right, top);
        groundVertices[3] = OnGround(left, top);
        groundMesh.vertices = groundVertices;
        groundMesh.RecalculateBounds();

        // Sahne kamerasi: ekran merkezi, ana kameranin baktigi zemin noktasi (+ darbe tepmesi).
        Vector3 focus = OnGround(mainPosition.x + kickOffset.x, mainPosition.y + kickOffset.y);
        Quaternion rotation = Quaternion.Euler(-extraPitch, 0f, 0f);
        float fov = Mathf.Clamp(fieldOfView, 5f, 80f);
        float size = mainSize * Mathf.Max(0.2f, zoom) * currentTierZoom;
        if (AstralSlice.Active && (SliceYaw != 0f || SliceZoom != 1f))
        {
            rotation = Quaternion.AngleAxis(SliceYaw, Iso3DSettings.Tilt * Vector3.up) * rotation;
            size *= SliceZoom;
        }
        float distance = size / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        stageCamera.fieldOfView = fov;
        stageCamera.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
    }

    private static Vector3 OnGround(float x, float y) => new Vector3(x, y, Iso3DSettings.DepthForY(y));

    // Hat 3F: kadraj dikdortgeninin dort kosesi ekrana sigacak sahne boyu (kapali form: kamera uzayinda kose >= gorus konisi).
    private void ApplyBossFrame(ref Vector3 mainPosition, ref float mainSize, float aspect)
    {
        if (BossFrame.HasValue) bossFrameLast = BossFrame.Value;
        bossBlend = Mathf.MoveTowards(bossBlend, BossFrame.HasValue ? 1f : 0f, Time.unscaledDeltaTime / 0.6f);
        if (bossBlend <= 0f) return;
        Rect f = bossFrameLast;
        Quaternion rotation = Quaternion.Euler(-extraPitch, 0f, 0f);
        float scale = Mathf.Max(0.2f, zoom) * currentTierZoom;
        if (AstralSlice.Active && (SliceYaw != 0f || SliceZoom != 1f))
        {
            rotation = Quaternion.AngleAxis(SliceYaw, Iso3DSettings.Tilt * Vector3.up) * rotation;
            scale *= SliceZoom;
        }
        float tanH = Mathf.Tan(Mathf.Clamp(fieldOfView, 5f, 80f) * 0.5f * Mathf.Deg2Rad);
        Vector3 center = OnGround(f.center.x, f.center.y);
        Quaternion inv = Quaternion.Inverse(rotation);
        const float fill = 0.9f;
        float need = 0f;
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = inv * (OnGround(i % 2 == 0 ? f.xMin : f.xMax, i < 2 ? f.yMin : f.yMax) - center);
            need = Mathf.Max(need, Mathf.Abs(a.x) / (tanH * Mathf.Max(0.1f, aspect) * fill) - a.z, Mathf.Abs(a.y) / (tanH * fill) - a.z);
        }
        float wantMain = Mathf.Max(mainSize, need * tanH / Mathf.Max(0.01f, scale));
        float k = Mathf.SmoothStep(0f, 1f, bossBlend);
        mainPosition = Vector3.Lerp(mainPosition, new Vector3(f.center.x, f.center.y, mainPosition.z), k);
        mainSize = Mathf.Lerp(mainSize, wantMain, k);
    }
}

/// <summary>
/// Ekran ile oynanis duzlemi arasindaki donusum. Derinlik kamerasi (IsoStage) aciksa ekran isini egik zemin
/// duzlemiyle kesistirilir; kapaliysa ana ortografik kameranin dogrudan donusumu kullanilir.
/// Fare nisani ve dunya konumuna baglanan arayuz bunu kullanmali; Camera.main.ScreenToWorldPoint kullanma.
/// </summary>
public static class IsoView
{
    /// <summary>Ekran pikselinden oynanis (x, y) noktasi.</summary>
    public static Vector2 ScreenToGameplay(Vector2 screenPosition)
    {
        Camera stage = IsoStage.ActiveCamera;
        if (stage != null)
        {
            Ray ray = stage.ScreenPointToRay(screenPosition);
            Vector3 normal = Iso3DSettings.Tilt * Vector3.up; // zemin duzlemi orijinden gecer
            float denominator = Vector3.Dot(ray.direction, normal);
            if (Mathf.Abs(denominator) > 0.00001f)
            {
                float t = -Vector3.Dot(ray.origin, normal) / denominator;
                if (t > 0f)
                {
                    Vector3 hit = ray.origin + ray.direction * t;
                    return new Vector2(hit.x, hit.y);
                }
            }
        }

        Camera main = Camera.main;
        if (main == null) return Vector2.zero;
        Vector3 world = main.ScreenToWorldPoint(screenPosition);
        return new Vector2(world.x, world.y);
    }

    /// <summary>Oynanis noktasinin (istege bagli yerden yukseklikle) ekran pikseli. z &lt; 0 ise kameranin arkasinda.</summary>
    public static Vector3 GameplayToScreen(Vector2 gameplayPosition, float height = 0f)
    {
        Camera stage = IsoStage.ActiveCamera;
        if (stage != null)
        {
            Vector3 world = new Vector3(gameplayPosition.x, gameplayPosition.y, Iso3DSettings.DepthForY(gameplayPosition.y))
                            + Iso3DSettings.Tilt * Vector3.up * height;
            return stage.WorldToScreenPoint(world);
        }

        Camera main = Camera.main;
        if (main == null) return Vector3.zero;
        return main.WorldToScreenPoint(new Vector3(gameplayPosition.x, gameplayPosition.y + height, 0f));
    }
}
