using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 2.5D arenanin (3D ortam) kamerasi: "Arena3D" layer'ini Universal renderer ile opak bir RenderTexture'a cizer;
/// doku ana 2D kameraya bagli bir Screen Space - Camera tuvalinde, en alttaki "Floor" sorting layer'inin
/// en dibinde gosterilir. Boylece 2D dunya (dusman sprite'lari, mermiler, efektler) ortamin ONUNDE,
/// 3D karakter katmani (Iso3DCamera) ise her seyin ustunde kalir.
///
/// Kamera ana kamerayi Iso3DCamera ile ayni kuralla izler: ayni XY ve ortografik boyut, derinlik z = y*cot35.
/// Play'de Iso3DArena tarafindan kendiliginden kurulur.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class Iso3DBackgroundCamera : MonoBehaviour
{
    public const string LayerName = "Arena3D";
    public static int LayerIndex => LayerMask.NameToLayer(LayerName);

    [Tooltip("Ortamin gorunmeyen bolgelerinde kalan renk.")]
    public Color voidColor = new Color(0.02f, 0.02f, 0.025f, 1f);
    public float depthBack = 1000f;

    private static Iso3DBackgroundCamera instance;
    private Camera cam;
    private Camera source;
    private RenderTexture rt;
    private RawImage display;
    private Canvas displayCanvas;

    public static void EnsureExists()
    {
        if (!Application.isPlaying || instance != null) return;
        instance = FindAnyObjectByType<Iso3DBackgroundCamera>();
        if (instance != null) return;

        if (LayerIndex < 0)
        {
            Debug.LogWarning("Iso3DBackgroundCamera: 'Arena3D' layer'i yok. TempoBlade/2.5D/1 - Proje Ayarlarini Hazirla menusunu yeniden calistir.");
            return;
        }

        int rendererIndex = FindUniversalRendererIndex();
        if (rendererIndex < 0)
        {
            Debug.LogWarning("Iso3DBackgroundCamera: URP renderer listesinde 3D (Universal) renderer yok.");
            return;
        }

        var go = new GameObject("Iso3DBackgroundCamera (runtime)", typeof(Camera));
        var c = go.GetComponent<Camera>();
        var extra = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(c);
        extra.renderType = UnityEngine.Rendering.Universal.CameraRenderType.Base;
        extra.SetRenderer(rendererIndex);
        extra.renderPostProcessing = false;
        extra.renderShadows = true;
        c.depth = (Camera.main != null ? Camera.main.depth : 0f) - 2f;
        go.AddComponent<Iso3DBackgroundCamera>();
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
        instance = this;
        cam = GetComponent<Camera>();
        cam.orthographic = true;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = depthBack * 3f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = voidColor;
        cam.allowMSAA = false;
        int layer = LayerIndex;
        cam.cullingMask = layer >= 0 ? 1 << layer : 0;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (cam != null) cam.targetTexture = null;
        if (rt != null) { rt.Release(); Destroy(rt); }
        if (displayCanvas != null) Destroy(displayCanvas.gameObject);
    }

    private void LateUpdate()
    {
        // Derinlik kamerasi calisiyorsa arena onun tarafindan cizilir.
        bool stage = IsoStage.Active;
        if (cam.enabled == stage) cam.enabled = !stage;
        if (displayCanvas != null && displayCanvas.enabled == stage) displayCanvas.enabled = !stage;
        if (stage) return;

        if (source == null || source == cam)
        {
            source = Camera.main != cam ? Camera.main : null;
            if (source == null) return;
            int layer = LayerIndex;
            if (layer >= 0) source.cullingMask &= ~(1 << layer); // 2D kamera ortami ikinci kez cizmesin
            CreateDisplay();
        }

        EnsureTarget();
        Vector3 p = source.transform.position;
        transform.SetPositionAndRotation(new Vector3(p.x, p.y, Iso3DSettings.DepthForY(p.y) - depthBack), Quaternion.identity);
        cam.orthographicSize = source.orthographicSize;
        cam.aspect = source.aspect;
    }

    private void EnsureTarget()
    {
        int w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
        if (rt != null && rt.width == w && rt.height == h) return;
        if (rt != null) { cam.targetTexture = null; rt.Release(); Destroy(rt); }
        rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "Arena3D_RT" };
        rt.Create();
        cam.targetTexture = rt;
        if (display != null) display.texture = rt;
    }

    private void CreateDisplay()
    {
        if (displayCanvas != null) Destroy(displayCanvas.gameObject);

        var go = new GameObject("Arena3DBackground", typeof(RectTransform), typeof(Canvas), typeof(RawImage));
        go.hideFlags = HideFlags.DontSave;
        displayCanvas = go.GetComponent<Canvas>();
        displayCanvas.renderMode = RenderMode.ScreenSpaceCamera;
        displayCanvas.worldCamera = source;
        displayCanvas.planeDistance = Mathf.Clamp(source.farClipPlane * 0.9f, source.nearClipPlane + 1f, 900f);
        int floor = SortingLayer.NameToID("Floor");
        if (SortingLayer.IsValid(floor)) displayCanvas.sortingLayerID = floor;
        displayCanvas.sortingOrder = -32000;

        display = go.GetComponent<RawImage>();
        display.raycastTarget = false;
        display.texture = rt;
        var r = display.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }
}
