using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Egik zeminin duzlemsel yansimasi. Sahne kamerasini zemin duzlemine gore aynalayan ikinci bir base kamera, yari
/// cozunurlukte, golgesiz ve post-islemsiz cizer; AstralFloor bu dokuyu mip bulanikligi ve dikey uzamayla okur.
///
/// Yansima matrisi yerine DONUS kullanilir: kamera konumu ve bakisi aynalanir ama sag ekseni ters kalir (det +1).
/// Boylece GL.invertCulling gerekmez (Render Graph'ta guvenilir degil); goruntu yalniz yatayda ters cikar ve shader
/// u yerine 1 - u okur. Zeminin kendisi ve 2D uyari katmani egik yakin kirpma duzlemiyle disarida kalir.
///
/// Konum beginCameraRendering'de yazilir: IsoStage kamerasini beginContextRendering'de yerlestirdigi icin ayna o kareyle
/// aynidir (bir kare gecikme olmaz).
/// </summary>
[DisallowMultipleComponent]
public class AstralPlanarReflection : MonoBehaviour
{
    private static readonly int TexId = Shader.PropertyToID("_AstralReflectionTex");
    private static readonly int ParamsId = Shader.PropertyToID("_AstralReflectionParams");

    private AstralRenderSettingsSO settings;
    private Camera mirror;
    private RenderTexture texture;
    private bool subscribed;

    /// <summary>Kaynak kamera. Bossa IsoStage.ActiveCamera (onizleme kendi kamerasini verir).</summary>
    public Camera sourceOverride;

    public Vector3 planeNormal = Vector3.up;
    public Vector3 planePoint = Vector3.zero;

    public RenderTexture Texture => texture;
    public Camera MirrorCamera => mirror;

    public void Configure(AstralRenderSettingsSO s)
    {
        settings = s;
        planeNormal = Iso3DSettings.Tilt * Vector3.up;
        planePoint = Vector3.zero;
        if (!subscribed)
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            subscribed = true;
        }
    }

    private void OnDestroy() => Release();

    public void Release()
    {
        if (subscribed) RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        subscribed = false;
        Shader.SetGlobalVector(ParamsId, Vector4.zero);
        if (mirror != null)
        {
            mirror.targetTexture = null;
            Kill(mirror.gameObject);
        }
        mirror = null;
        if (texture != null)
        {
            texture.Release();
            Kill(texture);
        }
        texture = null;
        settings = null;
    }

    private static void Kill(Object o)
    {
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }

    private Camera Source => sourceOverride != null ? sourceOverride : IsoStage.ActiveCamera;

    private void LateUpdate()
    {
        if (settings == null) return;
        Camera src = Source;
        if (src == null)
        {
            if (mirror != null) mirror.enabled = false;
            Shader.SetGlobalVector(ParamsId, Vector4.zero);
            return;
        }
        Prepare(src, Screen.width, Screen.height);
        mirror.enabled = true;
    }

    /// <summary>Kamera ve dokuyu hazirlar, konumu yazar. Edit Mode onizlemesi dogrudan cagirip MirrorCamera'yi cizer.</summary>
    public void Prepare(Camera src, int width, int height)
    {
        EnsureCamera(src);
        EnsureTexture(width, height);
        Place(src);
        Shader.SetGlobalTexture(TexId, texture);
        Shader.SetGlobalVector(ParamsId, new Vector4(1f, Mathf.Min(6f, texture.mipmapCount - 1), settings.reflectionStrength, 0f));
    }

    private void EnsureCamera(Camera src)
    {
        if (mirror == null)
        {
            var go = new GameObject("AstralMirror (runtime)") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            mirror = go.AddComponent<Camera>();
            mirror.enabled = false;
        }
        mirror.clearFlags = CameraClearFlags.SolidColor;
        // Arenanin disi bosluk sisidir: birikintiler onu yansitir, sutun ve karakter silueti ustunde koyu okunur.
        float drain = AstralGlitch.Eclipse;
        Color haze = AstralRenderScope.Atmosphere.fogColor * settings.reflectionHaze;
        float grey = haze.grayscale * 0.5f;
        mirror.backgroundColor = Color.Lerp(haze, new Color(grey, grey, grey, 1f), drain);
        mirror.cullingMask = src.cullingMask;
        mirror.allowHDR = true;
        mirror.allowMSAA = false;
        mirror.depth = src.depth - 2f; // 2D yakalamadan sonra, sahne kamerasindan once
        UniversalAdditionalCameraData data = mirror.GetUniversalAdditionalCameraData();
        data.renderType = CameraRenderType.Base;
        data.SetRenderer(settings.reflectionRendererIndex);
        data.renderPostProcessing = false;
        data.renderShadows = false;
        data.antialiasing = AntialiasingMode.None;
        data.requiresColorOption = CameraOverrideOption.Off;
        data.requiresDepthOption = CameraOverrideOption.On; // sis kartlarinin yumusak derinligi
    }

    private void EnsureTexture(int width, int height)
    {
        int w = Mathf.Clamp(Mathf.RoundToInt(width * settings.reflectionScale), 64, 2048);
        int h = Mathf.Clamp(Mathf.RoundToInt(height * settings.reflectionScale), 64, 2048);
        if (texture != null && texture.width == w && texture.height == h) return;
        if (texture != null)
        {
            mirror.targetTexture = null;
            texture.Release();
            Kill(texture);
        }
        texture = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR)
        {
            name = "AstralReflection",
            hideFlags = HideFlags.DontSave,
            antiAliasing = 1,
            useMipMap = true,
            autoGenerateMips = true,
            filterMode = FilterMode.Trilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.Create();
        mirror.targetTexture = texture;
    }

    private void OnBeginCamera(ScriptableRenderContext context, Camera cam)
    {
        if (mirror == null || cam != mirror) return;
        Camera src = Source;
        if (src != null) Place(src);
    }

    private void Place(Camera src)
    {
        Vector3 n = planeNormal.normalized;
        Transform st = src.transform;
        Vector3 p = st.position;
        Vector3 pos = p - 2f * Vector3.Dot(p - planePoint, n) * n;
        Quaternion rot = Quaternion.LookRotation(Vector3.Reflect(st.forward, n), Vector3.Reflect(st.up, n));
        mirror.transform.SetPositionAndRotation(pos, rot);

        mirror.orthographic = src.orthographic;
        mirror.orthographicSize = src.orthographicSize;
        mirror.fieldOfView = src.fieldOfView;
        mirror.aspect = src.aspect;
        mirror.nearClipPlane = src.nearClipPlane;
        mirror.farClipPlane = Mathf.Min(src.farClipPlane, settings.reflectionFar);
        mirror.ResetProjectionMatrix();

        Matrix4x4 view = mirror.worldToCameraMatrix;
        Vector3 clipPoint = view.MultiplyPoint(planePoint + n * settings.reflectionClip);
        Vector3 clipNormal = view.MultiplyVector(n).normalized;
        mirror.projectionMatrix = mirror.CalculateObliqueMatrix(
            new Vector4(clipNormal.x, clipNormal.y, clipNormal.z, -Vector3.Dot(clipPoint, clipNormal)));
    }
}
