using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Dilimin goruntu kapsami. AstralSlice.Active iken dilimin URP pipeline'ina gecer, Volume'u, cevre kupunu, sisi ve
/// ortam isigini uygular; kapanirken HEPSINI geri yukler. Eski neon katmanina (TempoNeon*) dokunmaz: onun dilim
/// kapisi kendi dosyalarindadir (sozlesme bolum 1, slice). Bu Volume'un onceligi (100) onunkini (50) her durumda ezer.
///
/// Pipeline gecisi QualitySettings.renderPipeline ile yapilir (kalite seviyesinin alani GraphicsSettings'i ezer). Bu deger
/// editorde Play'den sonra da bellekte kalabildigi icin iki guvence vardir: OnDisable her durumda geri yukler ve
/// Editor/AssetStudio/VfxPipelineGuard Edit Mode'a donuste dilim pipeline'i kalmissa temizler. Diske hic yazilmaz.
/// Kalite seviyesi Play'de degisirse eski seviye geri yuklenir, yenisine dilim pipeline'i uygulanir.
/// </summary>
[DefaultExecutionOrder(-5000)]
[DisallowMultipleComponent]
public class AstralRenderScope : MonoBehaviour
{
    public AstralRenderSettingsSO settings;

    /// <summary>Etkin kapsam (yoksa null).</summary>
    public static AstralRenderScope Current { get; private set; }

    /// <summary>Kalite seviyesi basina degistirilmeden onceki pipeline. Editor bekcisi de bunu okur.</summary>
    public static readonly Dictionary<int, RenderPipelineAsset> Saved = new Dictionary<int, RenderPipelineAsset>();

    public bool Applied { get; private set; }

    /// <summary>Post-islem acik mi (SetPost). Kapsam kapansa da secim korunur.</summary>
    public static bool PostEnabled { get; private set; } = true;

    /// <summary>Etkin atmosfer (yerlesimden ya da varsayilandan).</summary>
    public static AstralAtmosphere Atmosphere { get; private set; }

    private static AstralAtmosphere? customAtmosphere;

    /// <summary>Dilim post-islemini acar ya da kapatir (Bloom, derece, SMAA). Kamerayi disaridan degistirme.</summary>
    public static void SetPost(bool on)
    {
        PostEnabled = on;
        if (Current != null && Current.Applied) Current.ApplyPost();
    }

    /// <summary>
    /// Sahnenin atmosferini verir (yerlesim JSON'u yetkilidir). Kapsam kapaliyken cagrilirsa acilinca uygulanir. null
    /// varsayilana doner. Varlik degismez.
    /// </summary>
    public static void SetAtmosphere(AstralAtmosphere? atmosphere)
    {
        customAtmosphere = atmosphere;
        if (Current == null || !Current.Applied) return;
        ApplyAtmosphere(Current.settings, atmosphere ?? Current.settings.DefaultAtmosphere);
    }

    private static readonly int EnvCubeId = Shader.PropertyToID("_AstralEnvCube");
    private static readonly int EnvParamsId = Shader.PropertyToID("_AstralEnvParams");
    private static readonly int FogColorId = Shader.PropertyToID("_AstralFogColor");
    private static readonly int UnderColorId = Shader.PropertyToID("_AstralUnderColor");
    private static readonly int FogParamsId = Shader.PropertyToID("_AstralFogParams");
    private static readonly int PlaneId = Shader.PropertyToID("_AstralPlane");
    private static readonly int CenterId = Shader.PropertyToID("_AstralCenter");

    private Volume volume;
    private Volume broken;
    private AstralPlanarReflection reflection;
    private bool switching;
    private Camera postCamera;
    private bool postOriginal;
    private AntialiasingMode aaOriginal;

    private AmbientMode savedAmbientMode;
    private Color savedSky, savedEquator, savedGround;
    private bool savedFog;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Current = null;
        Saved.Clear();
        PostEnabled = true;
        customAtmosphere = null;
    }

    private void OnEnable() => TryApply();

    private void Update()
    {
        if (!Applied) TryApply();
        else if (!AstralSlice.Active) Restore();
    }

    private void LateUpdate()
    {
        if (!Applied) return;
        if (broken != null) broken.weight = BrokenWeight(AstralTempoDriver.Instance);
        BindCamera();
    }

    /// <summary>T3 profilinin agirligi: T2'de 0.25, T3'te 1; tutulmada (T4) 0.</summary>
    public static float BrokenWeight(AstralTempoDriver driver)
    {
        if (driver == null) return 0f;
        float t = driver.SmoothTier;
        float w = 0.25f * Mathf.SmoothStep(0f, 1f, t - 1f) + 0.75f * Mathf.SmoothStep(0f, 1f, t - 2f);
        return w * (1f - driver.Eclipse);
    }

    private void OnDisable() => Restore();

    private void OnApplicationQuit() => Restore();

    private static void PublishWarnings(ScriptableRenderContext context, List<Camera> cameras) => AstralScreenGuard.PublishWarnings();

    private void TryApply()
    {
        if (Applied || settings == null || !AstralSlice.Active || !Application.isPlaying) return;
        if (Current != null && Current != this) return;
        Current = this;
        try
        {
            ApplyPipeline();
            QualitySettings.activeQualityLevelChanged += HandleQualityChanged;
            SaveEnvironment();
            ApplyGlobals(settings, Iso3DSettings.Tilt * Vector3.up, Vector3.zero, 16f);
            ApplyAtmosphere(settings, customAtmosphere ?? settings.DefaultAtmosphere);
            CreateVolume();
            if (settings.planarReflection)
            {
                reflection = gameObject.GetComponent<AstralPlanarReflection>();
                if (reflection == null) reflection = gameObject.AddComponent<AstralPlanarReflection>();
                reflection.Configure(settings);
            }
            RenderPipelineManager.beginContextRendering += PublishWarnings;
            Applied = true;
        }
        catch (Exception e)
        {
            Debug.LogException(e, this);
            Applied = true; // Restore calissin
            Restore();
            enabled = false;
        }
    }

    // ------------------------------------------------------------------ pipeline

    private void ApplyPipeline()
    {
        if (settings.pipeline == null) return;
        int level = QualitySettings.GetQualityLevel();
        if (QualitySettings.renderPipeline == settings.pipeline) return;
        if (!Saved.ContainsKey(level)) Saved[level] = QualitySettings.renderPipeline;
        QualitySettings.renderPipeline = settings.pipeline;
    }

    private void HandleQualityChanged(int previous, int current)
    {
        if (!Applied || switching || previous == current) return;
        switching = true;
        try
        {
            RestoreLevel(previous);
            QualitySettings.SetQualityLevel(current, false);
            ApplyPipeline();
        }
        finally { switching = false; }
    }

    private static void RestoreLevel(int level)
    {
        if (!Saved.TryGetValue(level, out RenderPipelineAsset original)) return;
        int active = QualitySettings.GetQualityLevel();
        if (active != level) QualitySettings.SetQualityLevel(level, false);
        QualitySettings.renderPipeline = original;
        if (active != level) QualitySettings.SetQualityLevel(active, false);
        Saved.Remove(level);
    }

    /// <summary>Degistirilmis butun kalite seviyelerini eski pipeline'ina dondurur (editor bekcisi de cagirir).</summary>
    public static void RestoreAllLevels()
    {
        var levels = new List<int>(Saved.Keys);
        for (int i = 0; i < levels.Count; i++) RestoreLevel(levels[i]);
    }

    private void Restore()
    {
        if (!Applied) return;
        Applied = false;
        QualitySettings.activeQualityLevelChanged -= HandleQualityChanged;
        RenderPipelineManager.beginContextRendering -= PublishWarnings;
        AstralScreenGuard.ClearWarnings();
        switching = true;
        RestoreAllLevels();
        switching = false;

        UnbindCamera();
        if (reflection != null) reflection.Release();
        if (volume != null) Destroy(volume.gameObject);
        if (broken != null) Destroy(broken.gameObject);
        volume = null;
        broken = null;
        RestoreEnvironment();
        ClearGlobals();
        if (Current == this) Current = null;
    }

    // ------------------------------------------------------------------ kamera ve Volume

    private void CreateVolume()
    {
        volume = NewVolume("AstralVolume (runtime)", settings.volumeProfile, settings.volumePriority, 1f);
        broken = NewVolume("AstralVolume T3 (runtime)", settings.brokenProfile, settings.volumePriority + 1f, 0f);
    }

    private Volume NewVolume(string volumeName, VolumeProfile profile, float priority, float weight)
    {
        if (profile == null) return null;
        var go = new GameObject(volumeName) { hideFlags = HideFlags.DontSave };
        go.SetActive(false); // VolumeManager onceligi etkinlesme aninda siralar; once ayarla, sonra ac
        go.transform.SetParent(transform, false);
        Volume v = go.AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = priority;
        v.weight = weight;
        v.sharedProfile = profile;
        go.SetActive(true);
        return v;
    }

    // Post-islem yalniz ekrana cizen kamerada: IsoStage aciksa sahne kamerasi. 2D yakalama kamerasina dokunulmaz.
    private void BindCamera()
    {
        Camera cam = IsoStage.ActiveCamera;
        if (cam == postCamera)
        {
            ApplyPost();
            return;
        }
        UnbindCamera();
        if (cam == null) return;
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        postCamera = cam;
        postOriginal = data.renderPostProcessing;
        aaOriginal = data.antialiasing;
        ApplyPost();
    }

    private void ApplyPost()
    {
        if (postCamera == null) return;
        UniversalAdditionalCameraData data = postCamera.GetUniversalAdditionalCameraData();
        AntialiasingMode aa = PostEnabled ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
        if (data.renderPostProcessing != PostEnabled) data.renderPostProcessing = PostEnabled;
        if (data.antialiasing != aa) data.antialiasing = aa;
    }

    private void UnbindCamera()
    {
        if (postCamera != null)
        {
            UniversalAdditionalCameraData data = postCamera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = postOriginal;
            data.antialiasing = aaOriginal;
        }
        postCamera = null;
    }

    // ------------------------------------------------------------------ ortam

    private void SaveEnvironment()
    {
        savedAmbientMode = RenderSettings.ambientMode;
        savedSky = RenderSettings.ambientSkyColor;
        savedEquator = RenderSettings.ambientEquatorColor;
        savedGround = RenderSettings.ambientGroundColor;
        savedFog = RenderSettings.fog;
    }

    private void RestoreEnvironment()
    {
        RenderSettings.ambientMode = savedAmbientMode;
        RenderSettings.ambientSkyColor = savedSky;
        RenderSettings.ambientEquatorColor = savedEquator;
        RenderSettings.ambientGroundColor = savedGround;
        RenderSettings.fog = savedFog;
    }

    /// <summary>Arenanin merkezini ve yarim genisligini (m) bildirir: sis ve catlak yayilimi bunu olcer.</summary>
    public static void SetArena(Vector3 centerWorld, float halfExtent)
    {
        Shader.SetGlobalVector(CenterId, new Vector4(centerWorld.x, centerWorld.y, centerWorld.z, Mathf.Max(1f, halfExtent)));
    }

    /// <summary>Sis, cevre kupu ve zemin duzlemi globalleri. Edit Mode onizlemesi de bunu kullanir.</summary>
    public static void ApplyGlobals(AstralRenderSettingsSO s, Vector3 planeNormal, Vector3 planePoint, float halfExtent)
    {
        if (s == null) return;
        Vector3 n = planeNormal.sqrMagnitude > 1e-6f ? planeNormal.normalized : Vector3.up;
        Shader.SetGlobalVector(PlaneId, new Vector4(n.x, n.y, n.z, Vector3.Dot(n, planePoint)));
        SetArena(planePoint, halfExtent);
        ApplyAtmosphere(s, s.DefaultAtmosphere);
    }

    /// <summary>Sis, ortam isigi ve cevre kupu siddeti. Edit Mode onizlemesi de kullanir.</summary>
    public static void ApplyAtmosphere(AstralRenderSettingsSO s, AstralAtmosphere a)
    {
        Atmosphere = a;
        Color fog = a.fogColor.linear * s.farFogGain;
        float start = Mathf.Max(0f, a.fogStart - s.farFogAdvance);
        Color under = a.underColor.linear;
        Shader.SetGlobalVector(FogColorId, new Vector4(fog.r, fog.g, fog.b, a.fogMax));
        Shader.SetGlobalVector(UnderColorId, new Vector4(under.r, under.g, under.b, a.underMax));
        Shader.SetGlobalVector(FogParamsId, new Vector4(
            start, 1f / Mathf.Max(0.01f, (a.fogEnd - a.fogStart) * s.farFogRange),
            a.underStart, 1f / Mathf.Max(0.01f, a.underEnd - a.underStart)));
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = a.ambientSky;
        RenderSettings.ambientEquatorColor = a.ambientEquator;
        RenderSettings.ambientGroundColor = a.ambientGround;
        RenderSettings.fog = false;
        bool hasCube = s.environment != null;
        if (hasCube) Shader.SetGlobalTexture(EnvCubeId, s.environment);
        Shader.SetGlobalVector(EnvParamsId, new Vector4(
            hasCube ? a.environmentIntensity : 0f, hasCube ? s.environment.mipmapCount - 1 : 0f, s.rimScale, 0f));
    }

    public static void ClearGlobals()
    {
        Shader.SetGlobalVector(PlaneId, Vector4.zero);
        Shader.SetGlobalVector(CenterId, Vector4.zero);
        Shader.SetGlobalVector(FogColorId, Vector4.zero);
        Shader.SetGlobalVector(FogParamsId, Vector4.zero);
        Shader.SetGlobalVector(UnderColorId, Vector4.zero);
        Shader.SetGlobalVector(EnvParamsId, Vector4.zero);
    }
}
