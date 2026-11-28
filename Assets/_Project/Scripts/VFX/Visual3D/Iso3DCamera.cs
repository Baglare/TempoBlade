using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 3D gorunum katmanini cizen ikinci kamera. Ana (2D) kamerayi takip eder: ayni XY konumu ve ortografik boyut.
///
/// Ana kamera 2D dunyayi URP 2D Renderer ile ekrana cizer. Bu kamera "Visual3D" layer'ini 3D (Universal) renderer ile
/// seffaf bir RenderTexture'a cizer; doku tam ekran bir RawImage ile 2D dunyanin ustune, HUD'un altina konur.
/// (Iki farkli renderer'li base kamerayi dogrudan ust uste cizmek URP'de baslatilmamis tampon - sari ekran - uretiyor.)
///
/// Edit Mode'da kamera kapali tutulur; Play'de acilir.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Camera))]
[DisallowMultipleComponent]
public class Iso3DCamera : MonoBehaviour
{
    [Tooltip("Takip edilecek ana 2D kamera. Bos ise Camera.main.")]
    public Camera source;

    [Tooltip("3D katmanin derinlik araligi icin kameranin geride durdugu mesafe.")]
    public float depthBack = 1000f;

    [Tooltip("3D katman tuvalinin siralamasi. HUD tuvallerinden kucuk olmali.")]
    public int overlaySortingOrder = -100;

    private Camera cam;
    private RenderTexture rt;
    private RawImage overlay;
    private Canvas overlayCanvas;
    private Material neonMaterial;
    private float nextNeonMaterialTry;

    private static Iso3DCamera instance;

    /// <summary>
    /// Play'de 3D katman kamerasi ve isigi yoksa olusturur. Iso3DVisual'lar cagirir; sahneye bir sey eklemek gerekmez.
    /// </summary>
    public static void EnsureExists()
    {
        if (!Application.isPlaying) return;
        IsoStage.EnsureExists(); // derinlik kamerasi (aciksa bu kameranin yerine cizer)
        if (instance != null) return;
        instance = FindAnyObjectByType<Iso3DCamera>();
        if (instance != null) return;

        int rendererIndex = FindUniversalRendererIndex();
        if (rendererIndex < 0)
        {
            Debug.LogWarning("Iso3DCamera: URP renderer listesinde 3D (Universal) renderer yok. " +
                             "TempoBlade/2.5D/1 - Proje Ayarlarini Hazirla menusunu calistir.");
            return;
        }

        var go = new GameObject("Iso3DCamera (runtime)", typeof(Camera));
        var cam = go.GetComponent<Camera>();
        var extra = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
        extra.renderType = UnityEngine.Rendering.Universal.CameraRenderType.Base;
        extra.SetRenderer(rendererIndex);
        extra.renderPostProcessing = false;
        cam.depth = (Camera.main != null ? Camera.main.depth : 0f) - 1f;
        go.AddComponent<Iso3DCamera>();

        if (GameObject.Find("Iso3DLight") == null)
        {
            var lightGo = new GameObject("Iso3DLight (runtime)", typeof(Light));
            var light = lightGo.GetComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.82f, 0.80f, 0.95f);
            light.intensity = 1.1f;
            light.shadows = LightShadows.None;
            int layer = Iso3DLayer.Index;
            if (layer >= 0) light.cullingMask = 1 << layer;
            lightGo.transform.rotation = Quaternion.Euler(-40f, -30f, 0f) * Iso3DSettings.Tilt;
        }
    }

    private static int FindUniversalRendererIndex()
    {
        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is not
            UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp) return -1;

        var list = urp.rendererDataList;
        for (int i = 0; i < list.Length; i++)
            if (list[i] is UnityEngine.Rendering.Universal.UniversalRendererData) return i;
        return -1;
    }

    private void Awake()
    {
        cam = GetComponent<Camera>();
        if (!Application.isPlaying)
        {
            // Edit Mode'da Game gorunumunu kaplamasin.
            cam.enabled = false;
            return;
        }

        instance = this;
        if (source == null) source = Camera.main;
        int visualLayer = Iso3DLayer.Index;
        if (source != null && visualLayer >= 0)
            source.cullingMask &= ~(1 << visualLayer);
        cam.enabled = true;
        cam.orthographic = true;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = depthBack * 3f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.allowHDR = false;
        cam.allowMSAA = false;
        int layer = Iso3DLayer.Index;
        if (layer >= 0) cam.cullingMask = 1 << layer;

        CreateOverlay();
        EnsureTarget();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (cam != null) cam.targetTexture = null;
        if (rt != null)
        {
            rt.Release();
            Destroy(rt);
        }

        if (overlayCanvas != null) Destroy(overlayCanvas.gameObject);
        if (neonMaterial != null) Destroy(neonMaterial);
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying) return;

        // Derinlik kamerasi calisiyorsa bu katman cizilmez (tek perspektif kamera hepsini cizer).
        bool stage = IsoStage.Active;
        if (cam.enabled == stage) cam.enabled = !stage;
        if (overlayCanvas != null && overlayCanvas.enabled == stage) overlayCanvas.enabled = !stage;
        if (stage) return;

        TryAssignNeonMaterial();

        if (source == null || source == cam)
        {
            source = Camera.main != cam ? Camera.main : null;
            if (source == null) return;
        }

        EnsureTarget();

        Vector3 p = source.transform.position;
        transform.SetPositionAndRotation(new Vector3(p.x, p.y, Iso3DSettings.DepthForY(p.y) - depthBack), Quaternion.identity);
        cam.orthographicSize = source.orthographicSize;
        cam.aspect = source.aspect;
    }

    private void EnsureTarget()
    {
        int w = Mathf.Max(1, Screen.width);
        int h = Mathf.Max(1, Screen.height);
        if (rt != null && rt.width == w && rt.height == h) return;

        if (rt != null)
        {
            cam.targetTexture = null;
            rt.Release();
            Destroy(rt);
        }

        rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32)
        {
            name = "Iso3D_RT",
            antiAliasing = 1
        };
        rt.Create();
        cam.targetTexture = rt;
        if (overlay != null) overlay.texture = rt;
    }

    private void CreateOverlay()
    {
        var go = new GameObject("Iso3DOverlay", typeof(RectTransform), typeof(Canvas), typeof(RawImage));
        go.hideFlags = HideFlags.DontSave;
        overlayCanvas = go.GetComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = overlaySortingOrder;

        overlay = go.GetComponent<RawImage>();
        overlay.raycastTarget = false;
        var rect = overlay.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        TryAssignNeonMaterial();
    }

    // Neon birlestirme shader'i varsa overlay'e atanir; yoksa saniyede bir tekrar denenir.
    private void TryAssignNeonMaterial()
    {
        if (neonMaterial != null || overlay == null) return;
        if (Time.unscaledTime < nextNeonMaterialTry) return;
        nextNeonMaterialTry = Time.unscaledTime + 1f;
        Shader sh = TempoNeon.LoadShader("TempoNeonComposite");
        if (sh == null) return;
        neonMaterial = new Material(sh) { hideFlags = HideFlags.DontSave };
        overlay.material = neonMaterial;
    }
}
