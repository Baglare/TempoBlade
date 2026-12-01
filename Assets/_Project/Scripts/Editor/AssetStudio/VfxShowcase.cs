using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Astral shader, post ve efektlerinin gercek Unity render denetimi. Gecici bos sahnede calisir, sahne kaydetmez; dilim
/// pipeline'ina gecici gecer ve her durumda geri yukler. Zemin ve kamera oyundakiyle ayni matematigi kullanir
/// (Iso3DSettings.Tilt, IsoStage: FOV 24, zoom 0.85; extraPitch 5/0/-5/-10 = gercek 30/35/40/45 derece).
/// Ortam: varsa uretilmis cevre kiti (yerlesim JSON'u), yoksa yer tutucu zemin, sutun ve kristal.
/// Batch: isolated.py run --method VfxShowcase.RenderAllBatch --expect-result -- [-tbOnly tiers,pitch,events,trails,glitch,cost]
/// Cikti: -tbVfxOut klasoru (varsayilan D:/TempoBladeStudio/work/render-vfx/render).
/// </summary>
public static class VfxShowcase
{
    private const string KitRoot = "Assets/_Project/Art/Generated/Environment/astral_gothic";
    private const string AnimRoot = "Assets/_Project/Art/Animations/Hero";
    private const string EnemyRoot = "Assets/_Project/Art/Models/Enemies";
    private const int W = 1920, H = 1080;
    private const float Dt = 1f / 60f;
    // Isik dengesi (yerlesim JSON'u degismez; rapora oneri olarak yazilir).
    private const float MoonScale = 1f, LocalScale = 1f;

    private static readonly List<string> problems = new List<string>();
    private static readonly List<string> written = new List<string>();
    private static readonly Dictionary<string, string> metrics = new Dictionary<string, string>();

    private static string outDir;
    private static Transform stage;
    private static Camera cam;
    private static AstralRenderSettingsSO settings;
    private static AstralVfxLibrarySO library;
    private static AstralTempoDriver tempo;
    private static AstralVfxDirector director;
    private static AstralPlanarReflection mirror;
    private static GameObject hero;
    private static Animator heroAnimator;
    private static HeroWeaponSocket socket;
    private static float clock;
    private static Volume brokenVolume;

    private static Vector3 Up => Iso3DSettings.Tilt * Vector3.up;

    public static void RenderAllBatch()
    {
        int code = 0;
        RenderPipelineAsset previous = QualitySettings.renderPipeline;
        try
        {
            Run();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            problems.Add(e.GetType().Name + ": " + e.Message);
        }
        finally
        {
            AstralGlitch.Reset();
            AstralRenderScope.ClearGlobals();
            QualitySettings.renderPipeline = previous;
        }
        if (problems.Count > 0) code = 3;
        var sb = new StringBuilder("{\"step\":\"VfxShowcase\",\"ok\":" + (code == 0 ? "true" : "false"));
        sb.Append(",\"out\":").Append(AssetStudioBridge.Json.Quote(outDir));
        sb.Append(",\"files\":").Append(written.Count);
        foreach (KeyValuePair<string, string> m in metrics)
            sb.Append(',').Append(AssetStudioBridge.Json.Quote(m.Key)).Append(':').Append(AssetStudioBridge.Json.Quote(m.Value));
        sb.Append(",\"problems\":").Append(AssetStudioBridge.Json.Array(problems)).Append('}');
        AssetStudioCapture.Result(sb.ToString());
        EditorApplication.Exit(code);
    }

    private static bool Wants(string name)
    {
        string only = Arg("-tbOnly");
        return string.IsNullOrEmpty(only) || only.Split(',').Contains(name);
    }

    private static string Arg(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == name) return args[i + 1];
        return null;
    }

    private static void Run()
    {
        problems.Clear();
        written.Clear();
        metrics.Clear();
        clock = 0f;
        outDir = Arg("-tbVfxOut") ?? "D:/TempoBladeStudio/work/render-vfx/render";
        Directory.CreateDirectory(outDir);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        settings = AssetDatabase.LoadAssetAtPath<AstralRenderSettingsSO>(VfxSetup.RenderSettingsPath);
        library = AssetDatabase.LoadAssetAtPath<AstralVfxLibrarySO>(VfxFactory.LibraryPath);
        if (settings == null || library == null) throw new Exception("once VfxSetup.BuildAllBatch calistir");
        QualitySettings.renderPipeline = settings.pipeline;
        metrics["pipeline"] = GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "yok";
        metrics["graphics"] = SystemInfo.graphicsDeviceName + " " + SystemInfo.graphicsDeviceType;

        BuildStage();
        BuildEnvironment();
        BuildHero("sword_fay_hatti");
        BuildEnemies();
        Warm();

        if (Wants("mirror")) SaveMirror();
        if (Wants("tiers")) RenderTiers();
        if (Wants("pitch")) RenderPitches();
        if (Wants("events")) RenderEvents();
        if (Wants("trails")) RenderTrails();
        if (Wants("glitch")) RenderGlitch();
        if (Wants("weaponv2")) CompareWeaponShaders();
        if (Wants("cost")) MeasureCost();
    }

    // ------------------------------------------------------------------ sahne

    private static void BuildStage()
    {
        stage = new GameObject("Sahne").transform;
        stage.rotation = Iso3DSettings.Tilt;
        AstralRenderScope.ApplyGlobals(settings, Up, Vector3.zero, 16f);

        NewVolume("Volume", settings.volumeProfile, 100f, 1f);
        brokenVolume = NewVolume("Volume T3", settings.brokenProfile, 101f, 0f);

        cam = new GameObject("Kamera").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.02f, 0.02f, 0.025f);
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 600f;
        cam.allowHDR = true;
        AssetStudioCapture.UseUniversalRenderer(cam);
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.renderShadows = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

        var rig = new GameObject("Rig");
        tempo = rig.AddComponent<AstralTempoDriver>();
        director = rig.AddComponent<AstralVfxDirector>();
        director.library = library;
        // Edit Mode'da OnEnable cagrilmaz: tekil erisim elle kurulur, havuzlar dogrudan acilir.
        SetInstance(typeof(AstralTempoDriver), tempo);
        director.Initialize();
        mirror = rig.AddComponent<AstralPlanarReflection>();
        mirror.Configure(settings);
        mirror.sourceOverride = cam;
        AstralGlitch.Reset();
        AstralGlitch.PreviewCamera = cam;
        Aim(Vector2.zero, 5f);
    }

    private static Volume NewVolume(string name, VolumeProfile profile, float priority, float weight)
    {
        var go = new GameObject(name);
        go.SetActive(false);
        Volume v = go.AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = priority;
        v.weight = weight;
        v.sharedProfile = profile;
        go.SetActive(true);
        return v;
    }

    private static void SetInstance(Type type, object value)
        => type.GetProperty("Instance").GetSetMethod(true).Invoke(null, new[] { value });

    /// <summary>IsoStage.Place ile ayni yerlestirme (ana kamera boyutu 8).</summary>
    private static void Aim(Vector2 gameplay, float extraPitch, float zoom = 0.85f)
    {
        var focus = new Vector3(gameplay.x, gameplay.y, Iso3DSettings.DepthForY(gameplay.y));
        Quaternion rotation = Quaternion.Euler(-extraPitch, 0f, 0f);
        cam.fieldOfView = 24f;
        cam.aspect = W / (float)H;
        float distance = 8f * zoom / Mathf.Tan(12f * Mathf.Deg2Rad);
        cam.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
    }

    private static Vector3 OnStage(float x, float y, float z) => stage.TransformPoint(new Vector3(x, y, z));

    // ------------------------------------------------------------------ cevre

    private static void BuildEnvironment()
    {
        string root = Path.GetDirectoryName(Application.dataPath);
        string layoutPath = Path.Combine(root, KitRoot, "astral_slice.layout.json");
        string kitPath = Path.Combine(root, KitRoot, "astral_gothic.env.json");
        bool kit = File.Exists(layoutPath) && File.Exists(kitPath) && Arg("-tbNoKit") == null;
        metrics["environment"] = kit ? "cevre kiti (astral_gothic)" : "yer tutucu";
        if (kit) BuildKit(Parse(layoutPath), Parse(kitPath));
        else BuildPlaceholder();

        if (!AnyDirectional())
        {
            AddLight(LightType.Directional, Vector3.zero, new Color(0.73f, 0.71f, 0.91f), 0.9f, 0f, new Vector3(52f, 128f, 0f), true);
            AddLight(LightType.Directional, Vector3.zero, new Color(0.55f, 0.42f, 1f), 0.6f, 0f, new Vector3(28f, 196f, 0f), false);
        }
    }

    private static bool AnyDirectional()
        => UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude).Any(l => l.type == LightType.Directional);

    private static Dictionary<string, object> Parse(string path)
        => (Dictionary<string, object>)AssetStudioBridge.Json.Parse(File.ReadAllText(path));

    private static void BuildKit(Dictionary<string, object> layout, Dictionary<string, object> manifest)
    {
        string macro = layout.TryGetValue("floor", out object floor) && floor is Dictionary<string, object> floorMap
            ? AssetStudioBridge.Json.Str(floorMap, "macro") : null;
        var warnings = new List<string>();
        var materials = new Dictionary<string, Material>();
        foreach (object o in AssetStudioBridge.Json.List(manifest, "materials"))
        {
            if (o is not Dictionary<string, object> record) continue;
            string slot = AssetStudioBridge.Json.Str(record, "slot");
            string key = AssetStudioBridge.Json.Str(record, "shader");
            if (key == "floor" && record["params"] is Dictionary<string, object> floorParams && Arg("-tbNoCracks") != null)
                floorParams["proceduralCracks"] = 0.0;
            if (key == "floor" && macro != null && record["textures"] is Dictionary<string, object> textures) textures["macro"] = macro;
            Shader shader = Shader.Find(VfxMaterialBinder.ShaderName(key) ?? "TempoBlade/AstralSurface");
            var material = new Material(shader) { name = slot };
            VfxMaterialBinder.Apply(material, key, record, KitRoot, warnings);
            materials[slot] = material;
        }
        foreach (string w in warnings.Distinct()) problems.Add("malzeme: " + w);

        var modules = new Dictionary<string, GameObject>();
        foreach (object o in AssetStudioBridge.Json.List(manifest, "modules"))
        {
            if (o is not Dictionary<string, object> module) continue;
            string path = KitRoot + "/" + AssetStudioBridge.Json.Str(module, "fbx");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model != null) modules[AssetStudioBridge.Json.Str(module, "name")] = model;
            else problems.Add("modul yuklenemedi: " + path);
        }

        var missing = new HashSet<string>();
        foreach (object o in AssetStudioBridge.Json.List(layout, "instances"))
        {
            if (o is not Dictionary<string, object> instance) continue;
            string name = AssetStudioBridge.Json.Str(instance, "module");
            if (!modules.TryGetValue(name, out GameObject model))
            {
                missing.Add(name);
                continue;
            }
            var holder = new GameObject(name).transform;
            holder.SetParent(stage, false);
            holder.localPosition = Vec(instance, "pos", Vector3.zero);
            holder.localEulerAngles = Vec(instance, "rot", Vector3.zero);
            holder.localScale = Vec(instance, "scale", Vector3.one);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, holder);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i] != null && materials.TryGetValue(slots[i].name, out Material m)) slots[i] = m;
                    else missing.Add("malzeme " + (slots[i] != null ? slots[i].name : "bos"));
                r.sharedMaterials = slots;
                r.gameObject.isStatic = false;
            }
        }
        if (missing.Count > 0) problems.Add("yerlesimde eksik: " + string.Join(", ", missing.Take(12)));

        int points = 0;
        foreach (object o in AssetStudioBridge.Json.List(layout, "lights"))
        {
            if (o is not Dictionary<string, object> l) continue;
            string type = AssetStudioBridge.Json.Str(l, "type");
            ColorUtility.TryParseHtmlString(AssetStudioBridge.Json.Str(l, "color") ?? "#FFFFFF", out Color color);
            bool shadows = l.TryGetValue("shadows", out object s) && s is bool b && b;
            Light light = AddLight(type == "directional" ? LightType.Directional : type == "spot" ? LightType.Spot : LightType.Point,
                Vec(l, "pos", Vector3.zero), color,
                AssetStudioBridge.Json.Float(l, "intensity", 1f) * (type == "directional" ? (shadows ? MoonScale : 1f) : LocalScale),
                AssetStudioBridge.Json.Float(l, "range", 10f), Vec(l, "rot", Vector3.zero), shadows);
            if (type == "spot") light.spotAngle = AssetStudioBridge.Json.Float(l, "angle", 60f);
            if (type != "directional") points++;
        }
        metrics["localLights"] = points.ToString(CultureInfo.InvariantCulture);

        foreach (object o in AssetStudioBridge.Json.List(layout, "fogCards"))
        {
            if (o is not Dictionary<string, object> card) continue;
            string slot = AssetStudioBridge.Json.Str(card, "kind") == "shaft" ? "EnvShaft" : "EnvMist";
            if (!materials.TryGetValue(slot, out Material source)) continue;
            GameObject quad = Quad(slot, Vec(card, "pos", Vector3.zero), Vec(card, "rot", Vector3.zero), Vector3.one);
            List<object> size = AssetStudioBridge.Json.List(card, "size");
            if (size.Count >= 2 && size[0] is double w && size[1] is double h) quad.transform.localScale = new Vector3((float)w, (float)h, 1f);
            ColorUtility.TryParseHtmlString(AssetStudioBridge.Json.Str(card, "color") ?? "#8F82BC", out Color color);
            color.a = AssetStudioBridge.Json.Float(card, "alpha", 0.4f);
            var material = new Material(source);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Density", 1f);
            quad.GetComponent<Renderer>().sharedMaterial = material;
        }

        if (layout.TryGetValue("atmosphere", out object atm) && atm is Dictionary<string, object> air) ApplyAir(air);
        if (layout.TryGetValue("atmosphere", out object a) && a is Dictionary<string, object> atmosphere
            && atmosphere.TryGetValue("sky", out object sk) && sk is Dictionary<string, object> sky
            && materials.TryGetValue("EnvSky", out Material skyMaterial))
        {
            float size = AssetStudioBridge.Json.Float(sky, "size", 260f);
            GameObject sea = Quad("BulutDenizi", new Vector3(0f, AssetStudioBridge.Json.Float(sky, "y", -24f), 40f), new Vector3(90f, 0f, 0f), new Vector3(size, size, 1f));
            float repeat = size / Mathf.Max(1f, AssetStudioBridge.Json.Float(sky, "tileMeters", 60f));
            ColorUtility.TryParseHtmlString(AssetStudioBridge.Json.Str(sky, "color") ?? "#A79ACF", out Color tint);
            var material = new Material(skyMaterial) { mainTextureScale = new Vector2(repeat, repeat) };
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_RiftAmount", 0f);
            sea.GetComponent<Renderer>().sharedMaterial = material;
        }
        // T3 yirtigi: arka kiyida dik kart (30 derecede ufuk gorunmez).
        GameObject rift = Quad("Yirtik", new Vector3(-2.6f, 3.2f, 18.6f), new Vector3(24f, 0f, 0f), new Vector3(11f, 11f, 1f));
        rift.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("TempoBlade/AstralRift"));
    }

    /// <summary>Yerlesimin atmosferi (dilim sahnesinin yapacagi cevrimin aynisi).</summary>
    private static void ApplyAir(Dictionary<string, object> air)
    {
        AstralAtmosphere a = settings.DefaultAtmosphere;
        if (air.TryGetValue("fog", out object f) && f is Dictionary<string, object> fog)
        {
            a.fogColor = Hex(fog, "color", a.fogColor);
            a.fogMax = AssetStudioBridge.Json.Float(fog, "max", a.fogMax);
            a.fogStart = AstralAtmosphere.FromCameraDistance(AssetStudioBridge.Json.Float(fog, "start", 51f));
            a.fogEnd = AstralAtmosphere.FromCameraDistance(AssetStudioBridge.Json.Float(fog, "end", 127f));
        }
        if (air.TryGetValue("heightFog", out object h) && h is Dictionary<string, object> height)
        {
            a.underColor = Hex(height, "color", a.underColor);
            a.underMax = AssetStudioBridge.Json.Float(height, "max", a.underMax);
            a.underStart = -AssetStudioBridge.Json.Float(height, "top", -2f);
            a.underEnd = -AssetStudioBridge.Json.Float(height, "bottom", -22f);
        }
        a.ambientSky = Hex(air, "ambientSky", a.ambientSky);
        a.ambientEquator = Hex(air, "ambientEquator", a.ambientEquator);
        a.ambientGround = Hex(air, "ambientGround", a.ambientGround);
        if (air.TryGetValue("reflection", out object r) && r is Dictionary<string, object> reflection)
            a.environmentIntensity = AssetStudioBridge.Json.Float(reflection, "intensity", a.environmentIntensity);
        AstralRenderScope.ApplyAtmosphere(settings, a);
    }

    private static Color Hex(Dictionary<string, object> d, string key, Color fallback)
        => ColorUtility.TryParseHtmlString(AssetStudioBridge.Json.Str(d, key) ?? "", out Color c) ? c : fallback;

    private static GameObject Quad(string name, Vector3 pos, Vector3 rot, Vector3 scale)
    {
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
        q.name = name;
        q.transform.SetParent(stage, false);
        q.transform.localPosition = pos;
        q.transform.localEulerAngles = rot;
        q.transform.localScale = scale;
        Renderer r = q.GetComponent<Renderer>();
        r.shadowCastingMode = ShadowCastingMode.Off;
        return q;
    }

    private static Vector3 Vec(Dictionary<string, object> d, string key, Vector3 fallback)
        => d.TryGetValue(key, out object o) && AssetStudioBridge.Json.TryVec3(o, out Vector3 v) ? v : fallback;

    private static Light AddLight(LightType type, Vector3 pos, Color color, float intensity, float range, Vector3 rot, bool shadows)
    {
        Light l = new GameObject("Isik " + type).AddComponent<Light>();
        l.transform.SetParent(stage, false);
        l.transform.localPosition = pos;
        l.transform.localEulerAngles = rot;
        l.type = type;
        l.color = color;
        l.intensity = intensity;
        if (range > 0f) l.range = range;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        if (type == LightType.Directional && shadows) RenderSettings.sun = l;
        return l;
    }

    private static void BuildPlaceholder()
    {
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.transform.SetParent(stage, false);
        floor.transform.localScale = new Vector3(3.6f, 1f, 3.5f);
        var floorMaterial = new Material(Shader.Find("TempoBlade/AstralFloor"));
        floorMaterial.SetColor("_BaseColor", new Color(0.16f, 0.15f, 0.19f));
        floorMaterial.SetTexture("_CrackMap", AssetDatabase.LoadAssetAtPath<Texture2D>(VfxTextures.CracksPath));
        floorMaterial.SetFloat("_CrackStrength", 1f);
        floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;

        var stone = new Material(Shader.Find("TempoBlade/AstralSurface"));
        stone.SetColor("_BaseColor", new Color(0.07f, 0.065f, 0.085f));
        var crystal = new Material(Shader.Find("TempoBlade/AstralCrystal"));
        crystal.SetFloat("_UseUV", 0f);
        for (int i = 0; i < 6; i++)
        {
            float x = -15f + i * 6f;
            GameObject column = GameObject.CreatePrimitive(PrimitiveType.Cube);
            column.transform.SetParent(stage, false);
            column.transform.localPosition = new Vector3(x, 3f, 14.5f);
            column.transform.localScale = new Vector3(1.4f, 6f, 1.4f);
            column.GetComponent<Renderer>().sharedMaterial = stone;
            GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shard.transform.SetParent(stage, false);
            shard.transform.localPosition = new Vector3(x + 3f, 0f, 13f);
            shard.transform.localEulerAngles = new Vector3(8f, 45f, 12f);
            shard.transform.localScale = new Vector3(0.5f, 3f, 0.5f);
            shard.GetComponent<Renderer>().sharedMaterial = crystal;
            AddLight(LightType.Point, new Vector3(x + 3f, 1.2f, 12f), new Color(0.6f, 0.42f, 1f), 14f, 9f, Vector3.zero, false);
        }
    }

    // ------------------------------------------------------------------ karakterler

    private static void BuildHero(string weaponId)
    {
        if (hero != null) UnityEngine.Object.DestroyImmediate(hero);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(AssetStudioBridge.HeroFbxPath);
        hero = (GameObject)PrefabUtility.InstantiatePrefab(model);
        hero.name = "Kahraman";
        heroAnimator = Prepare(hero);
        Place(hero, new Vector2(0f, -1.6f), 90f);

        var catalog = AssetDatabase.LoadAssetAtPath<WeaponVisualCatalogSO>(AssetStudioBridge.CatalogPath);
        WeaponVisualCatalogSO.Entry entry = catalog != null ? catalog.FindById(weaponId) : null;
        socket = HeroWeaponSocket.EnsureFor(heroAnimator);
        if (entry != null)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponSO>(
                $"Assets/_Project/ScriptableObjects/Weapons/Generated/Weapon_Gen_{weaponId}.asset");
            if (weapon == null)
            {
                weapon = ScriptableObject.CreateInstance<WeaponSO>();
                weapon.weaponName = string.IsNullOrEmpty(entry.weaponName) ? entry.displayName : entry.weaponName;
                weapon.weaponType = entry.weaponType;
            }
            socket.Refresh(weapon);
        }
        if (socket.ActiveVisuals.Count == 0) problems.Add("silah takilamadi: " + weaponId);
        director.SetProfile(library.Resolve(weaponId, entry != null ? entry.weaponType : WeaponType.Sword));
        tempo.SetHero(hero.transform);

        AddHeroLight(new Vector3(0.5f, 2.3f, 1.5f), new Color(0.62f, 0.72f, 1f), 3.2f, 4.5f);
        AddHeroLight(new Vector3(-0.6f, 1.2f, -2.2f), new Color(1f, 0.9f, 0.85f), 1.1f, 3.5f);
    }

    private static void AddHeroLight(Vector3 offset, Color color, float intensity, float range)
    {
        Light l = new GameObject("KahramanIsik").AddComponent<Light>();
        l.transform.SetParent(hero.transform, false);
        l.transform.position = hero.transform.position + Iso3DSettings.Tilt * offset;
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
    }

    private static Animator Prepare(GameObject go)
    {
        Animator animator = go.GetComponent<Animator>();
        if (animator == null) animator = go.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            smr.updateWhenOffscreen = true;
            smr.localBounds = new Bounds(Vector3.zero, Vector3.one * 8f);
            smr.forceMatrixRecalculationPerRender = true;
        }
        return animator;
    }

    private static void Place(GameObject go, Vector2 gameplay, float yaw)
    {
        go.transform.SetPositionAndRotation(
            new Vector3(gameplay.x, gameplay.y, Iso3DSettings.DepthForY(gameplay.y)),
            Iso3DSettings.Tilt * Quaternion.Euler(0f, yaw, 0f));
    }

    private static void BuildEnemies()
    {
        string[] names = { "Footman", "Duelist", "Paladin", "Shade", "Inquisitor" };
        Vector2[] at = { new Vector2(3.2f, -1.5f), new Vector2(-6.2f, 0.8f), new Vector2(5.8f, 2.6f), new Vector2(-4.2f, -4.2f), new Vector2(8f, -2.4f) };
        AnimationClip idle = Clip("Hero_Idle2");
        for (int i = 0; i < names.Length; i++)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnemyRoot}/{names[i]}.fbx");
            if (model == null) continue;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            Animator animator = Prepare(go);
            Vector2 toHero = new Vector2(0f, -1.6f) - at[i];
            Place(go, at[i], Mathf.Atan2(toHero.x, toHero.y) * Mathf.Rad2Deg);
            if (idle == null) continue;
            using (var pose = new Pose(animator, idle)) pose.Sample(0.2f + i * 0.31f);
        }
    }

    private static AnimationClip Clip(string name)
    {
        foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath($"{AnimRoot}/{name}.fbx"))
            if (o is AnimationClip clip && !clip.name.StartsWith("__preview__")) return clip;
        problems.Add("klip yok: " + name);
        return null;
    }

    /// <summary>Klibi oyundaki gibi Playables ile pozlar (ayak IK kapali).</summary>
    private sealed class Pose : IDisposable
    {
        private PlayableGraph graph;
        private AnimationClipPlayable playable;
        public readonly AnimationClip clip;

        public Pose(Animator animator, AnimationClip c)
        {
            clip = c;
            graph = PlayableGraph.Create("VfxShowcase");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            playable = AnimationClipPlayable.Create(graph, c);
            playable.SetApplyFootIK(false);
            AnimationPlayableOutput.Create(graph, "Poz", animator).SetSourcePlayable(playable);
        }

        public void Sample(float time)
        {
            time = Mathf.Clamp(time, 0f, clip.length);
            playable.SetTime(time);
            playable.SetTime(time);
            graph.Evaluate(0f);
        }

        public void Dispose()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }

    // ------------------------------------------------------------------ cizim

    private static void Advance(float dt)
    {
        clock += dt;
        AstralGlitch.SetPreviewClock(clock);
        tempo.Tick(dt);
        brokenVolume.weight = AstralRenderScope.BrokenWeight(tempo);
        director.Step(dt, cam);
    }

    private static void SettleTier(int tier, bool t4 = false, float remaining = 1f)
    {
        tempo.SetPreviewTier(tier);
        tempo.SetTaskinVisual(t4);
        tempo.SetTaskinPreviewRemaining(remaining);
        for (int i = 0; i < 240; i++) Advance(Dt);
        foreach (WeaponVisual v in socket.ActiveVisuals)
            v.SetParams(new[] { 0f, 0.10f, 0.28f, 0.55f }[Mathf.Clamp(tier, 0, 3)], 0f);
    }

    private static Texture2D Shot(int w = W, int h = H)
    {
        VolumeManager.instance.Update(cam.transform, cam.GetUniversalAdditionalCameraData().volumeLayerMask);
        mirror.Prepare(cam, W, H);
        Submit(mirror.MirrorCamera, mirror.Texture);
        return AssetStudioCapture.CaptureTexture(cam, w, h, 0);
    }

    private static void Submit(Camera camera, RenderTexture target)
    {
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
        if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
        else problems.Add("ayna kamerasi render istegini desteklemiyor");
        if (target.useMipMap && !target.autoGenerateMips) target.GenerateMips();
    }

    private static void Warm()
    {
        using (var pose = new Pose(heroAnimator, Clip("Hero_Idle1"))) pose.Sample(0.4f);
        tempo.SetPreviewTier(0);
        Advance(Dt);
        for (int i = 0; i < 3; i++) UnityEngine.Object.DestroyImmediate(Shot(640, 360));
    }

    private static void Save(Texture2D tex, string name)
    {
        string path = Path.Combine(outDir, name).Replace('\\', '/');
        File.WriteAllBytes(path, tex.EncodeToPNG());
        written.Add(path);
        UnityEngine.Object.DestroyImmediate(tex);
    }

    /// <summary>Kahramanin cevresini kirpip kareleri soldan saga, yukaridan asagi dizer.</summary>
    private static void SaveGrid(List<Texture2D> frames, int columns, string name)
    {
        if (frames.Count == 0) return;
        int w = frames[0].width, h = frames[0].height;
        int rows = (frames.Count + columns - 1) / columns;
        var grid = new Texture2D(w * columns, h * rows, TextureFormat.RGBA32, false);
        for (int i = 0; i < frames.Count; i++)
        {
            grid.SetPixels32((i % columns) * w, (rows - 1 - i / columns) * h, w, h, frames[i].GetPixels32());
            UnityEngine.Object.DestroyImmediate(frames[i]);
        }
        grid.Apply(false);
        Save(grid, name);
    }

    private static Texture2D Crop(Texture2D source, Vector3 worldCentre, int w, int h)
    {
        Vector3 vp = cam.WorldToViewportPoint(worldCentre);
        int x = Mathf.Clamp(Mathf.RoundToInt(vp.x * source.width) - w / 2, 0, source.width - w);
        int y = Mathf.Clamp(Mathf.RoundToInt(vp.y * source.height) - h / 2, 0, source.height - h);
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.SetPixels(source.GetPixels(x, y, w, h));
        t.Apply(false);
        UnityEngine.Object.DestroyImmediate(source);
        return t;
    }

    // ------------------------------------------------------------------ setler

    private static void SaveMirror()
    {
        UnityEngine.Object.DestroyImmediate(Shot(640, 360));
        RenderTexture previous = RenderTexture.active;
        var temp = RenderTexture.GetTemporary(mirror.Texture.width, mirror.Texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(mirror.Texture, temp);
        RenderTexture.active = temp;
        var t = new Texture2D(temp.width, temp.height, TextureFormat.RGBA32, false);
        t.ReadPixels(new Rect(0, 0, temp.width, temp.height), 0, 0, false);
        t.Apply(false);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(temp);
        Save(t, "ayna.png");
    }

    private static void RenderTiers()
    {
        Aim(new Vector2(0f, 0f), 5f);
        for (int tier = 0; tier <= 3; tier++)
        {
            director.ClearAll();
            SettleTier(tier);
            SwingTo("Hero_Sword_RTL_fayhatti", 0.40f, AttackMotion.SlashRightToLeft);
            Save(Shot(), $"tier_T{tier}.png");
            VolumeManager.instance.Update(cam.transform, cam.GetUniversalAdditionalCameraData().volumeLayerMask);
            metrics["postT" + tier] = string.Format(CultureInfo.InvariantCulture, "agirlik {0:0.00}, kontrast {1:0.#}, bloom {2:0.00}",
                brokenVolume.weight, VolumeManager.instance.stack.GetComponent<ColorAdjustments>().contrast.value,
                VolumeManager.instance.stack.GetComponent<Bloom>().intensity.value);
        }
        foreach (float remaining in new[] { 0.95f, 0.35f })
        {
            director.ClearAll();
            SettleTier(3, true, remaining);
            SwingTo("Hero_Sword_RTL_fayhatti", 0.40f, AttackMotion.SlashRightToLeft);
            Save(Shot(), remaining > 0.5f ? "tier_T4_basi.png" : "tier_T4_sonu.png");
        }
        SettleTier(1);
    }

    private static void RenderPitches()
    {
        float[] pitches = { 5f, 0f, -5f, -10f };
        int[] degrees = { 30, 35, 40, 45 };
        for (int i = 0; i < pitches.Length; i++)
        {
            director.ClearAll();
            SettleTier(2);
            Aim(new Vector2(0f, 0f), pitches[i]);
            SwingTo("Hero_Sword_RTL_fayhatti", 0.40f, AttackMotion.SlashRightToLeft);
            Save(Shot(), $"aci_{degrees[i]}.png");
        }
        Aim(Vector2.zero, 5f);
    }

    /// <summary>Savurusu gercek zamanli 60 fps ile klibin verilen oranina kadar oynatir (iz ve yay birikir).</summary>
    private static void SwingTo(string clipName, float until, AttackMotion motion)
    {
        AnimationClip clip = Clip(clipName);
        if (clip == null) return;
        director.BeginSwing(false, false);
        director.EmitArc(null, new Vector2(0f, -1.6f), Vector2.right, 2.6f, 110f, motion, 0.12f, false);
        using (var pose = new Pose(heroAnimator, clip))
        {
            for (float t = 0f; t <= clip.length * until; t += Dt)
            {
                pose.Sample(t);
                StepTrails(Dt);
                Advance(Dt);
            }
        }
    }

    private static void StepTrails(float dt)
    {
        for (int i = 0; i < 2; i++) director.Trail(i).SetPivot(hero.transform.position + Up * 1.2f);
        for (int i = 0; i < socket.ActiveVisuals.Count && i < 2; i++)
            director.StepTrail(i, socket.ActiveVisuals[i].bladeBase, socket.ActiveVisuals[i].bladeTip, true, dt);
    }

    private static void RenderEvents()
    {
        director.ClearAll();
        Aim(new Vector2(0f, 0f), 5f);
        var events = new[]
        {
            AstralVfxEvent.Hit, AstralVfxEvent.Accent, AstralVfxEvent.Parry, AstralVfxEvent.PerfectParry, AstralVfxEvent.Clash,
            AstralVfxEvent.Dash, AstralVfxEvent.BloodAccept, AstralVfxEvent.TierUp, AstralVfxEvent.TierDown, AstralVfxEvent.Kill
        };
        director.SetProfile(library.defaultProfile);
        foreach (AstralVfxEvent e in events)
        {
            director.ClearAll();
            SettleTier(1);
            string clipName = e == AstralVfxEvent.Parry || e == AstralVfxEvent.PerfectParry ? "Hero_Parry"
                : e == AstralVfxEvent.Dash ? "Hero_Dodge" : "Hero_Sword_RTL_fayhatti";
            AnimationClip clip = Clip(clipName);
            using (var pose = new Pose(heroAnimator, clip)) pose.Sample(clip.length * 0.33f);

            Vector3 heroPos = hero.transform.position;
            Vector3 point = heroPos + Up * 1.15f + Vector3.right * 1.5f;
            Vector3 direction = Vector3.right;
            switch (e)
            {
                case AstralVfxEvent.Parry:
                case AstralVfxEvent.PerfectParry: point = heroPos + Up * 1.15f + Vector3.right * 0.75f; break;
                case AstralVfxEvent.TierUp:
                case AstralVfxEvent.TierDown: point = heroPos + Up * 0.08f; direction = Up; break;
                case AstralVfxEvent.BloodAccept: point = heroPos + Up * 1.1f; direction = Up; break;
                case AstralVfxEvent.Dash: direction = Vector3.left; break;
                case AstralVfxEvent.Kill: point = heroPos + Up + Vector3.right * 3.2f; break;
            }

            var frames = new List<Texture2D>();
            int[] at = { 1, 3, 5, 8, 12, 17, 23, 30 };
            int step = 0;
            if (e == AstralVfxEvent.BloodAccept) director.EmitImplosion(point);
            else director.Emit(e, point, direction);
            for (int f = 1; f <= 30; f++)
            {
                if (e == AstralVfxEvent.BloodAccept && f == 14) director.Emit(e, point, direction);
                if (e == AstralVfxEvent.Dash && f <= 9 && f % 3 == 1)
                {
                    director.CaptureGhost(hero.transform);
                    hero.transform.position += Vector3.right * 0.9f;
                }
                Advance(Dt);
                if (step < at.Length && f == at[step])
                {
                    frames.Add(Crop(Shot(), heroPos + Up + Vector3.right * 1.2f, 640, 460));
                    step++;
                }
            }
            hero.transform.position = heroPos;
            SaveGrid(frames, 4, $"olay_{e}.png");
        }
        director.SetProfile(library.Resolve("sword_fay_hatti", WeaponType.Sword));
    }

    private static void RenderTrails()
    {
        var sets = new[]
        {
            ("default:sword_fay_hatti", "Hero_Sword_LTR", AttackMotion.SlashLeftToRight),
            ("sword_fay_hatti", "Hero_Sword_RTL_fayhatti", AttackMotion.SlashRightToLeft),
            ("sword_kirik_akor", "Hero_Sword_RTL_kirikakor", AttackMotion.SlashRightToLeft),
            ("greatsword_dikilitas", "Hero_Greatsword_Overhead_dikilitas", AttackMotion.Overhead),
            ("dualblades_ikiz_kiymik", "Hero_DualBlades_RTL_ikizkiymik", AttackMotion.SlashRightToLeft)
        };
        foreach ((string key, string clipName, AttackMotion motion) in sets)
        {
            bool generic = key.StartsWith("default:");
            string weapon = generic ? key.Substring(8) : key;
            director.ClearAll();
            BuildHero(weapon);
            if (generic) director.SetProfile(library.defaultProfile);
            SettleTier(2);
            AnimationClip clip = Clip(clipName);
            if (clip == null) continue;
            float impact = Impact(clipName);
            director.BeginSwing(false, false);
            for (int i = 0; i < 2; i++)
            {
                director.Trail(i).BeginMeasure(new Vector2(0f, -1.6f), Vector2.right);
                director.Trail(i).SetSector(new Vector2(0f, -1.6f), Vector2.right, 110f);
            }

            var frames = new List<Texture2D>();
            float peak = 0f;
            // Oyun hizi: darbe, klibin darbe oranina gore 0.14 sn'de (hizli vurus) olacak bicimde oynatilir.
            float speed = Mathf.Clamp(clip.length * impact / 0.14f, 0.75f, 8f);
            director.EmitArc(null, new Vector2(0f, -1.6f), Vector2.right, 2.6f, 110f, motion, 0.14f - 0.07f, false);
            using (var pose = new Pose(heroAnimator, clip))
            {
                int frame = 0;
                for (float t = 0f; t <= clip.length && frame <= 30; t += Dt * speed, frame++)
                {
                    pose.Sample(t);
                    StepTrails(Dt);
                    Advance(Dt);
                    peak = Mathf.Max(peak, director.Trail(0).TipSpeed);
                    if (frame >= 5 && frame <= 19 && frame % 2 == 1) frames.Add(Crop(Shot(), hero.transform.position + Up, 640, 460));
                }
            }
            AstralBladeTrail.SweepMeasure m0 = director.Trail(0).EndMeasure();
            AstralBladeTrail.SweepMeasure m1 = director.Trail(1).EndMeasure();
            metrics["sweep_" + (generic ? "default" : weapon)] = string.Format(CultureInfo.InvariantCulture,
                "ana {0:0}..{1:0} derece (toplam {2:0}), erisim {3:0.00}; ikinci {4:0}; en yuksek uc hizi {5:0} m/sn",
                m0.minAngle, m0.maxAngle, m0.Span, m0.reach, m1.valid ? m1.Span : 0f, peak);
            SaveGrid(frames, 4, $"iz_{(generic ? "default" : weapon)}.png");
        }
        BuildHero("sword_fay_hatti");
    }

    private static float Impact(string clipName)
    {
        string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), AnimRoot, clipName + ".move.json");
        return File.Exists(path) ? AssetStudioBridge.Json.Float(Parse(path), "impactNormalized", 0.33f) : 0.33f;
    }

    private static void RenderGlitch()
    {
        foreach (AstralGlitchScale scale in new[] { AstralGlitchScale.Micro, AstralGlitchScale.Medium, AstralGlitchScale.Large })
        {
            director.ClearAll();
            SettleTier(2);
            SwingTo("Hero_Sword_RTL_fayhatti", 0.40f, AttackMotion.SlashRightToLeft);
            AstralGlitch.Trigger(scale, hero.transform.position + Up * 1.1f + Vector3.right * 1.4f, 0.85f);
            Advance(Dt);
            Save(Shot(), $"glitch_{scale}.png");
            for (int i = 0; i < 20; i++) Advance(Dt);
            if (AstralGlitch.Strength > 0f) problems.Add($"glitch {scale} 20 kareden sonra hala acik");
        }
    }

    // ------------------------------------------------------------------ silah shader'i V1 / V2

    /// <summary>
    /// Ayni silah V1 ve V2 shader'iyla (ayni malzeme degerleri, dokular kapali) cizilir; WeaponVisual ayni MPB'yi yazar.
    /// Malzemeler BELLEKTE kopyalanir, V1 varligi degismez. Dilim globalleri sifirlanir (oyunun geri kalani gibi).
    /// </summary>
    private static void CompareWeaponShaders()
    {
        Shader v2 = Shader.Find("TempoBlade/AstralWeaponV2");
        if (v2 == null) { problems.Add("AstralWeaponV2 bulunamadi"); return; }
        director.ClearAll();
        tempo.ClearGlobals();
        using (var pose = new Pose(heroAnimator, Clip("Hero_Idle1"))) pose.Sample(0.4f);
        WeaponVisual visual = socket.ActiveVisuals[0];
        var originals = new List<Material[]>();
        foreach (Renderer r in visual.renderers) originals.Add(r.sharedMaterials);
        var strip = new List<Texture2D>();
        float[] fractures = { 0f, 0.3f, 1f, 1f };
        var images = new Texture2D[2, 4];
        Vector3 centre = (visual.bladeBase.position + visual.bladeTip.position) * 0.5f;
        Vector3 camPos = cam.transform.position;
        Quaternion camRot = cam.transform.rotation;
        float fov = cam.fieldOfView;
        cam.transform.position = centre - cam.transform.forward * 7f;
        // Film greni her karede degisir: esitlik post-islem kapaliyken olculur.
        UniversalAdditionalCameraData post = cam.GetUniversalAdditionalCameraData();
        post.renderPostProcessing = false;
        post.antialiasing = AntialiasingMode.None;
        ScreenSpaceAmbientOcclusion ssao = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(VfxSetup.StageRendererPath)
            .rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().FirstOrDefault();
        visual.SetParams(0f, 0f);
        for (int pass = 0; pass < 2 && ssao != null; pass++)
        {
            bool on = pass == 0;
            ssao.SetActive(on); // yalniz bellekte; asagida geri acilir, varlik kaydedilmez
            UnityEngine.Object.DestroyImmediate(Shot(960, 540));
            Texture2D a = Shot(960, 540);
            Texture2D b = Shot(960, 540);
            float control = MaxDiff(a, b);
            for (int i = 0; i < visual.renderers.Length; i++)
            {
                var swap = new Material[originals[i].Length];
                for (int m = 0; m < swap.Length; m++) swap[m] = new Material(originals[i][m]) { shader = v2 };
                visual.renderers[i].sharedMaterials = swap;
            }
            UnityEngine.Object.DestroyImmediate(Shot(960, 540));
            Texture2D c = Shot(960, 540);
            float versus = MaxDiff(a, c);
            metrics[on ? "esitlik_ssao_acik" : "esitlik_ssao_kapali"] = string.Format(CultureInfo.InvariantCulture,
                "kontrol V1-V1 {0:0}, V1-V2 {1:0} (/255), farkli piksel {2}", control, versus, CountDiff(a, c, 3));
            // Oyunun geri kalaninda SSAO yoktur: V2'nin V1'e esitligi SSAO kapaliyken aranir.
            if (!on && versus > control + 3f) problems.Add($"V2, V1 ile ayni degil (SSAO kapali): {versus}, kontrol {control}");
            for (int i = 0; i < visual.renderers.Length; i++) visual.renderers[i].sharedMaterials = originals[i];
            UnityEngine.Object.DestroyImmediate(a);
            UnityEngine.Object.DestroyImmediate(b);
            UnityEngine.Object.DestroyImmediate(c);
        }
        if (ssao != null) ssao.SetActive(true);
        for (int version = 0; version < 2; version++)
        {
            for (int i = 0; i < visual.renderers.Length; i++)
            {
                Material[] mats = originals[i];
                if (version == 1)
                {
                    mats = new Material[mats.Length];
                    for (int m = 0; m < mats.Length; m++) mats[m] = new Material(originals[i][m]) { shader = v2 };
                }
                visual.renderers[i].sharedMaterials = mats;
            }
            for (int f = 0; f < fractures.Length; f++)
            {
                visual.SetParams(fractures[f], f == 3 ? 0.8f : 0f);
                UnityEngine.Object.DestroyImmediate(Shot(960, 540));
                images[version, f] = Shot(960, 540);
            }
        }
        float moved = MaxDiff(images[1, 0], images[1, 2]);
        float glitched = MaxDiff(images[1, 2], images[1, 3]);
        metrics["v2_fracture_etkisi"] = moved.ToString("0") + "/255, glitch " + glitched.ToString("0") + "/255";
        if (moved < 20f) problems.Add("_Fracture V2'de etkisiz");
        if (glitched < 10f) problems.Add("_GlitchAmount V2'de etkisiz");
        for (int version = 0; version < 2; version++)
            for (int f = 0; f < 4; f++) strip.Add(images[version, f]);
        SaveGrid(strip, 4, "silah_v1_v2.png");
        for (int i = 0; i < visual.renderers.Length; i++) visual.renderers[i].sharedMaterials = originals[i];
        visual.SetParams(0f, 0f);
        cam.transform.SetPositionAndRotation(camPos, camRot);
        cam.fieldOfView = fov;
        post.renderPostProcessing = true;
        post.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
    }

    private static int CountDiff(Texture2D a, Texture2D b, int threshold)
    {
        Color32[] x = a.GetPixels32();
        Color32[] y = b.GetPixels32();
        int n = 0;
        for (int i = 0; i < x.Length; i++)
            if (Mathf.Abs(x[i].r - y[i].r) > threshold || Mathf.Abs(x[i].g - y[i].g) > threshold || Mathf.Abs(x[i].b - y[i].b) > threshold) n++;
        return n;
    }

    private static float MaxDiff(Texture2D a, Texture2D b)
    {
        Color32[] x = a.GetPixels32();
        Color32[] y = b.GetPixels32();
        int max = 0;
        for (int i = 0; i < x.Length; i++)
            max = Mathf.Max(max, Mathf.Max(Mathf.Abs(x[i].r - y[i].r), Mathf.Max(Mathf.Abs(x[i].g - y[i].g), Mathf.Abs(x[i].b - y[i].b))));
        return max;
    }

    // ------------------------------------------------------------------ maliyet

    /// <summary>
    /// 1080p kare maliyeti: N render + son karede GPU senkron okuma; duvar saati / N. CPU kayit suresini de icerir, saf GPU
    /// suresi degildir (batch'te FrameTimingManager kare uretmez). Degerler birbirine gore karsilastirma icindir.
    /// </summary>
    private static void MeasureCost()
    {
        director.ClearAll();
        SettleTier(3);
        SwingTo("Hero_Sword_RTL_fayhatti", 0.40f, AttackMotion.SlashRightToLeft);
        director.Emit(AstralVfxEvent.Kill, hero.transform.position + Up + Vector3.right * 2f, Vector3.right);
        Advance(Dt);
        long tris = 0;
        int renderers = 0;
        foreach (MeshFilter f in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude))
        {
            if (f.sharedMesh == null) continue;
            renderers++;
            for (int s = 0; s < f.sharedMesh.subMeshCount; s++) tris += f.sharedMesh.GetIndexCount(s) / 3;
        }
        metrics["sceneMeshes"] = renderers + " statik ag, " + tris + " ucgen (deri aglari haric)";
        // Taban: hicbir sey cizmeyen kamera (istek ve okuma ek yuku). Diger degerlerden cikarilarak okunur.
        int mask = cam.cullingMask;
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        cam.cullingMask = 0;
        data.renderPostProcessing = false;
        Cost("taban_bos", false, false);
        cam.cullingMask = mask;
        data.renderPostProcessing = true;
        Cost("tam", true, false);
        Cost("yansimasiz", false, false);
        data.renderShadows = false;
        Cost("golgesiz", true, false);
        data.renderShadows = true;
        Cost("tam_tekrar", true, false);
        SkinnedMeshRenderer[] skins = UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude);
        metrics["skinnedRenderers"] = skins.Length.ToString(CultureInfo.InvariantCulture) +
            " (vitrinde her cizimde yeniden hesaplanir: forceMatrixRecalculationPerRender)";
        foreach (SkinnedMeshRenderer r in skins) r.enabled = false;
        Cost("derisiz", true, false);
        Cost("derisiz_yansimasiz", false, false);
        foreach (SkinnedMeshRenderer r in skins) r.enabled = true;
        Cost("tam_ucuncu", true, false);
        data.renderPostProcessing = false;
        Cost("postsuz_yansimali", true, false);
        data.renderPostProcessing = true;
        AstralGlitch.Trigger(AstralGlitchScale.Large, hero.transform.position, 1f);
        Cost("buyuk_glitch", true, false);
        for (int i = 0; i < 30; i++) Advance(Dt);
        SettleTier(3, true, 0.6f);
        Cost("T4_tutulma", true, false);
        SettleTier(1);
    }

    private static void Cost(string name, bool reflection, bool unused)
    {
        const int n = 90;
        var desc = new RenderTextureDescriptor(W, H, RenderTextureFormat.ARGB32, 24) { msaaSamples = 1, sRGB = true };
        var rt = new RenderTexture(desc);
        rt.Create();
        var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        mirror.Prepare(cam, W, H);
        if (!reflection) Shader.SetGlobalVector("_AstralReflectionParams", Vector4.zero);

        System.Diagnostics.Stopwatch watch = null;
        for (int i = 0; i < n + 10; i++)
        {
            if (i == 10)
            {
                Flush(rt, pixel);
                watch = System.Diagnostics.Stopwatch.StartNew();
            }
            if (reflection) Submit(mirror.MirrorCamera, mirror.Texture);
            Submit(cam, rt);
        }
        Flush(rt, pixel);
        watch.Stop();
        metrics["cost_" + name + "_ms"] = (watch.Elapsed.TotalMilliseconds / n).ToString("0.00", CultureInfo.InvariantCulture);
        UnityEngine.Object.DestroyImmediate(pixel);
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
    }

    private static void Flush(RenderTexture rt, Texture2D pixel)
    {
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
        pixel.Apply(false);
        RenderTexture.active = previous;
    }
}
