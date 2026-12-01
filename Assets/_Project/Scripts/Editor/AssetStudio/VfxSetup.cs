using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Dilimin goruntu ve efekt varliklarini kurar (tekrarlanabilir; var olan varlik yerinde guncellenir, GUID korunur):
///   AstralSlice/Textures: firca, catlak, sis, cevre kupu
///   AstralSlice/Settings: iki renderer, pipeline, Volume profili, malzemeler, AstralRenderSettings, VFX profilleri ve
///   kutuphanesi, AstralRig.prefab (kapsam + tempo surucusu + efekt yonetmeni)
/// Renderer sirasi: [0] ortak Renderer2D (2D yakalama kamerasi; DEGISMEZ, yalniz basvurulur), [1] AstralStageRenderer
/// (IsoStage.FindUniversalRendererIndex ilk Universal'i secer), [2] AstralReflectionRenderer.
/// Ortak URP varliklari, ProjectSettings ve sahneler degismez.
/// </summary>
public static class VfxSetup
{
    public const string SettingsFolder = "Assets/_Project/AstralSlice/Settings";
    public const string PipelinePath = SettingsFolder + "/AstralPipeline.asset";
    public const string StageRendererPath = SettingsFolder + "/AstralStageRenderer.asset";
    public const string ReflectionRendererPath = SettingsFolder + "/AstralReflectionRenderer.asset";
    public const string VolumePath = SettingsFolder + "/AstralVolume.asset";
    public const string BrokenVolumePath = SettingsFolder + "/AstralVolumeT3.asset";
    public const string RenderSettingsPath = SettingsFolder + "/AstralRenderSettings.asset";
    public const string RigPath = SettingsFolder + "/AstralRig.prefab";

    private const string SourcePipelinePath = "Assets/Settings/UniversalRP_Yuksek.asset";
    private const string SharedRenderer2DPath = "Assets/Settings/Renderer2D.asset";
    private const string PostDataPath = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";

    [MenuItem("TempoBlade/Asset Studio/Astral Goruntu ve VFX Kur")]
    private static void MenuBuild()
    {
        if (!EditorUtility.DisplayDialog("Astral goruntu ve VFX",
                $"Su klasorlerdeki varliklar uretilir ya da guncellenir:\n- {VfxTextures.Folder}\n- {SettingsFolder}\n\n" +
                "Ortak URP varliklari, proje ayarlari ve sahneler degismez. Devam edilsin mi?", "Evet", "Vazgec")) return;
        var problems = new List<string>();
        BuildAll(problems);
        EditorUtility.DisplayDialog("Astral goruntu ve VFX",
            problems.Count == 0 ? "Tamam." : string.Join("\n", problems), "Tamam");
    }

    /// <summary>Batch girisi: isolated.py run --method VfxSetup.BuildAllBatch --expect-result</summary>
    public static void BuildAllBatch()
    {
        var problems = new List<string>();
        try
        {
            BuildAll(problems);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            problems.Add(e.GetType().Name + ": " + e.Message);
        }
        bool ok = problems.Count == 0;
        AssetStudioCapture.Result("{\"step\":\"VfxSetup\",\"ok\":" + (ok ? "true" : "false") +
                                  ",\"problems\":" + AssetStudioBridge.Json.Array(problems) + "}");
        if (!ok) EditorApplication.Exit(3);
    }

    public static void BuildAll(List<string> problems)
    {
        VfxTextures.EnsureFolder(SettingsFolder);
        VfxTextures.BuildAll();

        Material eclipse = CreateMaterial("M_AstralEclipse", "TempoBlade/AstralVoid", problems);
        UniversalRendererData stage = BuildStageRenderer(eclipse, problems);
        UniversalRendererData reflection = BuildReflectionRenderer(problems);
        UniversalRenderPipelineAsset pipeline = BuildPipeline(stage, reflection, problems);
        VolumeProfile volume = BuildVolume();

        AstralVfxLibrarySO library = VfxFactory.BuildAll(problems);
        library.fxMaterial = CreateMaterial("M_AstralFX", "TempoBlade/AstralFX", problems);
        library.trailMaterial = CreateMaterial("M_AstralTrail", "TempoBlade/AstralTrail", problems);
        library.ghostMaterial = CreateMaterial("M_AstralGhost", "TempoBlade/AstralGhost", problems);
        library.sealBreakMaterial = CreateMaterial("M_AstralSealBreak", "TempoBlade/AstralSealBreak", problems);
        if (library.trailMaterial != null)
        {
            library.trailMaterial.SetTexture("_BrushMap", AssetDatabase.LoadAssetAtPath<Texture2D>(VfxTextures.BrushPath));
            EditorUtility.SetDirty(library.trailMaterial);
        }
        EditorUtility.SetDirty(library);

        var settings = LoadOrCreate<AstralRenderSettingsSO>(RenderSettingsPath);
        settings.pipeline = pipeline;
        settings.reflectionRendererIndex = 2;
        settings.volumeProfile = volume;
        settings.brokenProfile = BuildBrokenVolume();
        // Kod varsayilanlari tek kaynaktir: var olan varlik da her kurulumda onlara doner.
        var defaults = ScriptableObject.CreateInstance<AstralRenderSettingsSO>();
        settings.ambientSky = defaults.ambientSky;
        settings.ambientEquator = defaults.ambientEquator;
        settings.ambientGround = defaults.ambientGround;
        settings.reflectionHaze = defaults.reflectionHaze;
        settings.reflectionFar = defaults.reflectionFar;
        settings.farFogGain = defaults.farFogGain;
        settings.farFogAdvance = defaults.farFogAdvance;
        settings.farFogRange = defaults.farFogRange;
        UnityEngine.Object.DestroyImmediate(defaults);
        settings.environment = AssetDatabase.LoadAssetAtPath<Cubemap>(VfxTextures.EnvPath);
        EditorUtility.SetDirty(settings);

        BuildRig(settings, library);
        CheckShaders(problems);
        AssetDatabase.SaveAssets();
    }

    private static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static Material CreateMaterial(string name, string shaderName, List<string> problems)
    {
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            problems.Add("shader yok: " + shaderName);
            return null;
        }
        string path = $"{SettingsFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else if (material.shader != shader)
        {
            material.shader = shader;
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    // ------------------------------------------------------------------ renderer'lar

    private static UniversalRendererData BuildStageRenderer(Material eclipse, List<string> problems)
    {
        var data = LoadOrCreate<UniversalRendererData>(StageRendererPath);
        data.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(PostDataPath);
        if (data.postProcessData == null) problems.Add("PostProcessData bulunamadi: " + PostDataPath);
        data.renderingMode = RenderingMode.ForwardPlus;
        // Sis kartlari saydam asamada derinlik okur: kopya opaklardan sonra alinmali.
        data.copyDepthMode = CopyDepthMode.AfterOpaques;

        var screen = Feature<AstralScreenFeature>(data, "Astral Screen");
        screen.screenShader = Shader.Find("Hidden/TempoBlade/AstralGlitch");
        screen.eclipseMaterial = eclipse;
        if (screen.screenShader == null) problems.Add("shader yok: Hidden/TempoBlade/AstralGlitch");
        EditorUtility.SetDirty(screen);

        var ssao = Feature<ScreenSpaceAmbientOcclusion>(data, "Astral SSAO");
        var so = new SerializedObject(ssao);
        Set(so, "m_Settings.Source", 1);            // DepthNormals
        Set(so, "m_Settings.Intensity", 1.7f);
        Set(so, "m_Settings.DirectLightingStrength", 0.22f);
        Set(so, "m_Settings.Radius", 0.42f);
        Set(so, "m_Settings.Falloff", 140f);
        Set(so, "m_Settings.Downsample", true);
        Set(so, "m_Settings.AfterOpaque", false);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ssao);

        SyncFeatureMap(data);
        return data;
    }

    private static UniversalRendererData BuildReflectionRenderer(List<string> problems)
    {
        var data = LoadOrCreate<UniversalRendererData>(ReflectionRendererPath);
        data.postProcessData = null; // ayna kamerasinda post-islem yoktur
        data.renderingMode = RenderingMode.ForwardPlus;
        data.copyDepthMode = CopyDepthMode.AfterOpaques;
        EditorUtility.SetDirty(data);
        return data;
    }

    private static T Feature<T>(UniversalRendererData data, string name) where T : ScriptableRendererFeature
    {
        T feature = data.rendererFeatures.OfType<T>().FirstOrDefault();
        if (feature == null)
        {
            feature = ScriptableObject.CreateInstance<T>();
            feature.name = name;
            feature.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(feature, data);
            data.rendererFeatures.Add(feature);
        }
        feature.SetActive(true);
        return feature;
    }

    // Renderer'in kimlik listesi (m_RendererFeatureMap) alt varliklarin yerel kimligini tasir; eksikse URP ozelligi atar.
    private static void SyncFeatureMap(UniversalRendererData data)
    {
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssetIfDirty(data);
        var so = new SerializedObject(data);
        SerializedProperty list = so.FindProperty("m_RendererFeatures");
        SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
        map.arraySize = list.arraySize;
        for (int i = 0; i < list.arraySize; i++)
        {
            UnityEngine.Object o = list.GetArrayElementAtIndex(i).objectReferenceValue;
            if (o != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out _, out long id))
                map.GetArrayElementAtIndex(i).longValue = id;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        data.SetDirty();
        EditorUtility.SetDirty(data);
    }

    // ------------------------------------------------------------------ pipeline

    private static UniversalRenderPipelineAsset BuildPipeline(UniversalRendererData stage, UniversalRendererData reflection, List<string> problems)
    {
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        if (pipeline == null)
        {
            // Kopya kaynak varligi degistirmez; yeni varlik kendi GUID'ini alir.
            if (!AssetDatabase.CopyAsset(SourcePipelinePath, PipelinePath))
            {
                problems.Add("pipeline kopyalanamadi: " + SourcePipelinePath);
                return null;
            }
            pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        }
        var renderer2D = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(SharedRenderer2DPath);
        if (renderer2D == null) problems.Add("Renderer2D yok: " + SharedRenderer2DPath);

        var so = new SerializedObject(pipeline);
        SerializedProperty list = so.FindProperty("m_RendererDataList");
        list.arraySize = 3;
        list.GetArrayElementAtIndex(0).objectReferenceValue = renderer2D;
        list.GetArrayElementAtIndex(1).objectReferenceValue = stage;
        list.GetArrayElementAtIndex(2).objectReferenceValue = reflection;
        Set(so, "m_DefaultRendererIndex", 0);
        Set(so, "m_RequireDepthTexture", true);
        Set(so, "m_RequireOpaqueTexture", false);
        Set(so, "m_SupportsHDR", true);
        Set(so, "m_HDRColorBufferPrecision", 1);      // 64 bit: koyu gradyanlarda bant olmasin
        Set(so, "m_MSAA", 4);
        Set(so, "m_RenderScale", 1f);
        Set(so, "m_MainLightRenderingMode", 1);
        Set(so, "m_MainLightShadowsSupported", true);
        Set(so, "m_MainLightShadowmapResolution", 4096);
        Set(so, "m_AdditionalLightsRenderingMode", 1);
        Set(so, "m_AdditionalLightsPerObjectLimit", 8);
        Set(so, "m_AdditionalLightShadowsSupported", false);
        Set(so, "m_ShadowDistance", 75f);             // kamera yaklasik 32 m uzakta
        Set(so, "m_ShadowCascadeCount", 2);
        Set(so, "m_Cascade2Split", 0.55f);
        Set(so, "m_SoftShadowsSupported", true);
        Set(so, "m_SoftShadowQuality", 3);
        Set(so, "m_UseSRPBatcher", true);
        Set(so, "m_ColorGradingMode", 1);             // HDR derece
        Set(so, "m_ColorGradingLutSize", 32);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(pipeline);
        return pipeline;
    }

    private static void Set(SerializedObject so, string path, float value)
    {
        SerializedProperty p = so.FindProperty(path);
        if (p == null) Debug.LogWarning("VfxSetup: alan yok " + path);
        else if (p.propertyType == SerializedPropertyType.Float) p.floatValue = value;
        else p.intValue = Mathf.RoundToInt(value);
    }

    private static void Set(SerializedObject so, string path, int value)
    {
        SerializedProperty p = so.FindProperty(path);
        if (p == null) Debug.LogWarning("VfxSetup: alan yok " + path);
        else if (p.propertyType == SerializedPropertyType.Float) p.floatValue = value;
        else p.intValue = value;
    }

    private static void Set(SerializedObject so, string path, bool value)
    {
        SerializedProperty p = so.FindProperty(path);
        if (p == null) Debug.LogWarning("VfxSetup: alan yok " + path);
        else if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = value;
        else p.intValue = value ? 1 : 0;
    }

    // ------------------------------------------------------------------ Volume

    // Dilimin Volume'u (oncelik 100) TempoNeonDirector'unkini (50) tamamen ezer: ayni bilesenlerin hepsi burada vardir.
    private static VolumeProfile BuildVolume()
    {
        var profile = LoadOrCreate<VolumeProfile>(VolumePath);

        Bloom bloom = Component<Bloom>(profile);
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(0.9f);
        bloom.scatter.Override(0.62f);
        bloom.clamp.Override(24f);
        bloom.tint.Override(new Color(0.93f, 0.90f, 1f));
        bloom.highQualityFiltering.Override(true);

        Tonemapping tone = Component<Tonemapping>(profile);
        tone.mode.Override(TonemappingMode.Neutral); // ACES moru maviye ve camgobegini beyaza kaydirir

        ColorAdjustments color = Component<ColorAdjustments>(profile);
        color.postExposure.Override(-0.02f);
        color.contrast.Override(27f);
        color.saturation.Override(9f);
        color.colorFilter.Override(Color.white);
        color.hueShift.Override(0f);

        // Soguk golge, hafif sicak vurgu: altin ve lamba mor ortamdan ayrilir (05).
        SplitToning tone2 = Component<SplitToning>(profile);
        tone2.shadows.Override(new Color(0.47f, 0.46f, 0.56f));
        tone2.highlights.Override(new Color(0.53f, 0.51f, 0.48f));
        tone2.balance.Override(10f);

        Vignette vignette = Component<Vignette>(profile);
        vignette.color.Override(new Color(0.06f, 0.045f, 0.10f));
        vignette.intensity.Override(0.15f);
        vignette.smoothness.Override(0.45f);

        ChromaticAberration chroma = Component<ChromaticAberration>(profile);
        chroma.intensity.Override(0f); // ayrisma yalniz glitch olayinda
        LensDistortion lens = Component<LensDistortion>(profile);
        lens.intensity.Override(0f);
        FilmGrain grain = Component<FilmGrain>(profile);
        grain.intensity.Override(0.08f);

        EditorUtility.SetDirty(profile);
        return profile;
    }

    // T3 "Kirilma": isik beyaza yakin mora, golgeler mora, vurgular camgobegine kayar; kontrast ve parlama artar.
    private static VolumeProfile BuildBrokenVolume()
    {
        var profile = LoadOrCreate<VolumeProfile>(BrokenVolumePath);
        Bloom bloom = Component<Bloom>(profile);
        bloom.SetAllOverridesTo(false);
        bloom.intensity.Override(1.35f);
        bloom.scatter.Override(0.74f);
        ColorAdjustments color = Component<ColorAdjustments>(profile);
        color.SetAllOverridesTo(false);
        color.contrast.Override(30f);
        color.saturation.Override(14f);
        color.postExposure.Override(-0.16f);
        SplitToning split = Component<SplitToning>(profile);
        split.shadows.Override(new Color(0.49f, 0.46f, 0.56f));
        split.highlights.Override(new Color(0.50f, 0.54f, 0.58f));
        split.balance.Override(0f);
        Vignette vignette = Component<Vignette>(profile);
        vignette.SetAllOverridesTo(false);
        vignette.intensity.Override(0.18f);
        ChromaticAberration chroma = Component<ChromaticAberration>(profile);
        chroma.intensity.Override(0f); // surekli ayrisma yok: yalniz glitch olayi
        EditorUtility.SetDirty(profile);
        return profile;
    }

    private static T Component<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (!profile.TryGet(out T component))
        {
            component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
        }
        component.active = true;
        EditorUtility.SetDirty(component);
        return component;
    }

    // ------------------------------------------------------------------ prefab ve denetim

    private static void BuildRig(AstralRenderSettingsSO settings, AstralVfxLibrarySO library)
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(RigPath);
        GameObject root = existing != null ? PrefabUtility.LoadPrefabContents(RigPath) : new GameObject("AstralRig");
        try
        {
            Ensure<AstralRenderScope>(root).settings = settings;
            // Serilestirilmis eski deger kod varsayilanini ezer (T3 enerjisi bu yuzden 2.1 kalmisti): kaynaktan yazilir.
            AstralTempoDriver driver = Ensure<AstralTempoDriver>(root);
            var source = new GameObject("AstralTempoDriver kaynak") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                AstralTempoDriver d = source.AddComponent<AstralTempoDriver>();
                driver.calm = d.calm;
                driver.awake = d.awake;
                driver.cracked = d.cracked;
                driver.broken = d.broken;
                driver.cyan = d.cyan;
                driver.energyByTier = d.energyByTier;
                driver.heroLight = d.heroLight;
                driver.channelReach = ChannelReach(d.channelReach);
                driver.channelStrength = d.channelStrength;
                driver.channelRise = d.channelRise;
                driver.channelFall = d.channelFall;
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }
            Ensure<AstralVfxDirector>(root).library = library;
            PrefabUtility.SaveAsPrefabAsset(root, RigPath);
        }
        finally
        {
            if (existing != null) PrefabUtility.UnloadPrefabContents(root);
            else UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private const string LayoutPath = "Assets/_Project/Art/Generated/Environment/astral_gothic/astral_slice.layout.json";

    // Kanal sinirlari yerlesimdedir (floor.channels.spireRingEnd ve armsEnd); yoksa kod varsayilani kullanilir.
    private static Vector3 ChannelReach(Vector3 fallback)
    {
        if (!File.Exists(LayoutPath)) return fallback;
        if (AssetStudioBridge.Json.Parse(File.ReadAllText(LayoutPath)) is not Dictionary<string, object> layout) return fallback;
        if (!layout.TryGetValue("floor", out object f) || f is not Dictionary<string, object> floor) return fallback;
        if (!floor.TryGetValue("channels", out object c) || c is not Dictionary<string, object> channels) return fallback;
        float ring = AssetStudioBridge.Json.Float(channels, "spireRingEnd", fallback.x);
        float arms = AssetStudioBridge.Json.Float(channels, "armsEnd", fallback.y);
        return new Vector3(ring + 0.01f, Mathf.Max(ring, arms) + 0.01f, fallback.z);
    }

    private static T Ensure<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    private static void CheckShaders(List<string> problems)
    {
        foreach (string name in VfxMaterialBinder.AllShaders)
        {
            Shader shader = Shader.Find(name);
            if (shader == null)
            {
                problems.Add("shader yok: " + name);
                continue;
            }
            foreach (ShaderMessage message in ShaderUtil.GetShaderMessages(shader))
                if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                    problems.Add($"{name}: {message.message} ({message.file}:{message.line})");
        }
    }
}
