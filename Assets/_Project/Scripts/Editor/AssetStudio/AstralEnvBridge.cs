using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Bridge V2, cevre: tb.env.manifest/1 + tb.layout/1 -> malzemeler, FBX ayarlari ve tek cevre prefab'i.
/// Malzeme ve doku kurallari VfxMaterialBinder'dadir. Tekrarlanabilir; GUID'ler korunur, sahneye dokunmaz.
/// AstralSliceBuilder.BuildBatch cagirir.
/// </summary>
public static class AstralEnvBridge
{
    private const string KitFolder = "Assets/_Project/Art/Generated/Environment/astral_gothic";
    private const string ManifestPath = KitFolder + "/astral_gothic.env.json";
    private const string MaterialFolder = "Assets/_Project/AstralSlice/Materials";
    public const string PrefabPath = "Assets/_Project/AstralSlice/Prefabs/AstralEnvironment.prefab";
    /// <summary>Kit malzemelerinin sahibi oda; zemin malzemesinin adsiz (M_EnvFloor) kopyasi onundur.</summary>
    private const string SliceScene = "astral_slice";
    private const float BoundsTolerance = 0.05f;

    public class Summary
    {
        public int modules, materials, instances, lights, fogCards, particles, movers, pulses;
        public readonly List<string> warnings = new List<string>();
        /// <summary>Kameraya baglanan kose parcalari (layout'ta yer almaz; AstralForeground kurar).</summary>
        public GameObject foregroundLeft, foregroundRight;
        /// <summary>Kakma aginda ucuncu UV katmani (Tempo kanallarinin mesafesi) var mi.</summary>
        public bool inlayHasChannelUv;
        /// <summary>UV3 gecerlilik isareti: "denetlendi" ya da neden denetlenmedigi (mod 2 degilse kapsam disi).</summary>
        public string inlayValidity = "denetlenmedi";
    }

    // Her kosede ayni anda tek parca. Secenekler manifestte durur (Fore_L_Chain, Fore_R_Bough).
    private const string ForegroundLeft = "Fore_L_Bough", ForegroundRight = "Fore_R_Crystal", ForegroundSlot = "EnvForeground";

    private static GameObject ImportForeground(string name, Dictionary<string, Dictionary<string, object>> modules,
        Dictionary<string, Material> materials, List<string> errors, Summary summary)
    {
        if (!modules.TryGetValue(name, out Dictionary<string, object> module))
        {
            errors.Add("on plan modulu manifestte yok: " + name);
            return null;
        }
        GameObject model = ImportModule(module, materials, errors, summary);
        if (model == null) return null;
        // FBX'te kullanilmayan malzeme adlari da durur; CIZILEN yuva tek ve solabilen malzeme olmali, yoksa parca kahramani orter.
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            foreach (Material m in r.sharedMaterials)
                if (m == null || m.name != "M_" + ForegroundSlot)
                    errors.Add(name + ": on planda solmayan malzeme " + (m != null ? m.name : "bos"));
        if (model.GetComponentsInChildren<Collider>(true).Length > 0) errors.Add(name + ": on planda collider var");
        return model;
    }

    /// <summary>Dilim odasinin ortami (AstralSliceBuilder).</summary>
    public static GameObject Build(string layoutPath, List<string> errors, Summary summary) =>
        Build(layoutPath, PrefabPath, errors, summary);

    /// <summary>
    /// Bir yerlesimin ortam prefab'i. Kit malzemeleri ortaktir; zemin malzemesi odaya ozgu dokular (makro harita, Tempo
    /// kanallari) tasidigi icin dilim disindaki odalar kendi kopyasini (M_EnvFloor_sahne) kullanir: dilimin zemini degismez.
    /// </summary>
    public static GameObject Build(string layoutPath, string prefabPath, List<string> errors, Summary summary)
    {
        Dictionary<string, object> manifest = Read(ManifestPath, errors);
        Dictionary<string, object> layout = Read(layoutPath, errors);
        if (manifest == null || layout == null) return null;

        Dictionary<string, Material> materials = BuildMaterials(manifest, layout, summary);
        if (summary.warnings.Count > 0)
        {
            foreach (string warning in summary.warnings) errors.Add("malzeme: " + warning);
            return null;
        }
        var modules = new Dictionary<string, Dictionary<string, object>>();
        foreach (object item in AssetStudioBridge.Json.List(manifest, "modules"))
            if (item is Dictionary<string, object> module) modules[AssetStudioBridge.Json.Str(module, "name")] = module;

        // Odada kullanilan modulleri ice aktar; kullanilmayan kit parcasi dilimi yavaslatmasin.
        var prefabs = new Dictionary<string, GameObject>();
        foreach (object item in AssetStudioBridge.Json.List(layout, "instances"))
        {
            string name = AssetStudioBridge.Json.Str(item as Dictionary<string, object>, "module");
            if (name == null || prefabs.ContainsKey(name)) continue;
            if (!modules.TryGetValue(name, out Dictionary<string, object> module))
            {
                errors.Add("layout modulu manifestte yok: " + name);
                prefabs[name] = null;
                continue;
            }
            prefabs[name] = ImportModule(module, materials, errors, summary);
        }
        summary.foregroundLeft = ImportForeground(ForegroundLeft, modules, materials, errors, summary);
        summary.foregroundRight = ImportForeground(ForegroundRight, modules, materials, errors, summary);
        // Tempo kanallari: manifest UV2 (ucuncu katman) ister; Unity'de TexCoord2'ye gelmeli.
        foreach (KeyValuePair<string, GameObject> pair in prefabs)
        {
            if (pair.Value == null || !pair.Key.StartsWith("Inlay_", StringComparison.Ordinal)) continue;
            foreach (MeshFilter filter in pair.Value.GetComponentsInChildren<MeshFilter>(true))
                summary.inlayHasChannelUv |= filter.sharedMesh != null
                    && filter.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2);
        }
        CheckInlayValidity(manifest, prefabs, errors, summary);
        if (Map(Map(layout, "floor"), "channels") != null && !summary.inlayHasChannelUv)
            errors.Add("kakma aginda TexCoord2 yok: Tempo kanallari mesafeyi okuyamaz");
        if (errors.Count > 0) return null;

        var root = new GameObject("AstralEnvironment");
        try
        {
            var environment = root.AddComponent<AstralEnvironment>();
            Dictionary<string, Dictionary<string, object>> reactions = Reactions(layout, environment);
            PlaceInstances(root.transform, layout, prefabs, reactions, environment, summary);
            ReadAtmosphere(layout, environment, summary);
            PlaceLights(root.transform, layout, environment, summary);
            PlaceFog(root.transform, layout, materials, summary);
            PlaceSky(root.transform, layout, materials, summary);
            PlaceParticles(root.transform, layout, summary);
            SetLayer(root);
            AssetDatabase.SaveAssets();
            return PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    /// <summary>
    /// Mod 2 (EnvInlay tempoChannel = 2): shader UV3.y &lt; 0,5 olan yuzde kanali kapatir. Bu yuzden Inlay_* agindaki EnvInlay
    /// koselerinin HEPSI isaretli olmali. StepRing bilerek kapsam disidir: orada veri yoktur ve kanal kapali kalir.
    /// </summary>
    private static void CheckInlayValidity(Dictionary<string, object> manifest, Dictionary<string, GameObject> prefabs,
        List<string> errors, Summary summary)
    {
        float mode = 0f;
        foreach (object item in AssetStudioBridge.Json.List(manifest, "materials"))
            if (item is Dictionary<string, object> record && AssetStudioBridge.Json.Str(record, "slot") == "EnvInlay")
                mode = AssetStudioBridge.Json.Float(Map(record, "params"), "tempoChannel", 0f);
        if (Mathf.RoundToInt(mode) != 2)
        {
            summary.inlayValidity = "KAPSAM DISI: tempoChannel " + mode + " (StepRing riski acik)";
            return;
        }
        int inlays = 0, vertices = 0, invalid = 0;
        foreach (KeyValuePair<string, GameObject> pair in prefabs)
        {
            if (pair.Value == null || !pair.Key.StartsWith("Inlay_", StringComparison.Ordinal)) continue;
            foreach (MeshFilter filter in pair.Value.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                if (mesh == null || renderer == null) continue;
                inlays++;
                if (!mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord3))
                {
                    errors.Add(pair.Key + ": mod 2 icin TexCoord3 (UV3) yok");
                    continue;
                }
                var uv = new List<Vector2>();
                mesh.GetUVs(3, uv);
                Material[] slots = renderer.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount && s < slots.Length; s++)
                {
                    if (slots[s] == null || slots[s].name != "M_EnvInlay") continue;
                    foreach (int index in new HashSet<int>(mesh.GetIndices(s)))
                    {
                        vertices++;
                        if (index >= uv.Count || uv[index].y < 0.5f) invalid++;
                    }
                }
            }
        }
        summary.inlayValidity = "denetlendi: " + vertices + " kose, gecersiz " + invalid;
        if (inlays == 0 || vertices == 0) errors.Add("mod 2: denetlenecek EnvInlay kosesi bulunamadi");
        if (invalid > 0) errors.Add("mod 2: kanal verisi gecersiz isaretli EnvInlay kosesi " + invalid + "/" + vertices);
    }

    // ------------------------------------------------------------------ malzemeler ve FBX

    private static Dictionary<string, Material> BuildMaterials(Dictionary<string, object> manifest,
        Dictionary<string, object> layout, Summary summary)
    {
        var result = new Dictionary<string, Material>();
        string macro = AssetStudioBridge.Json.Str(Map(layout, "floor"), "macro");
        string scene = AssetStudioBridge.Json.Str(layout, "scene") ?? SliceScene;
        string channels = AssetStudioBridge.Json.Str(Map(Map(layout, "floor"), "channels"), "texture");
        foreach (object item in AssetStudioBridge.Json.List(manifest, "materials"))
        {
            if (!(item is Dictionary<string, object> record)) continue;
            string slot = AssetStudioBridge.Json.Str(record, "slot");
            if (string.IsNullOrEmpty(slot)) continue;
            // Makro harita odaya ozgudur; kitin zemin kaydina layout'tan eklenir.
            if (!string.IsNullOrEmpty(macro) && AssetStudioBridge.Json.Str(record, "shader") == "floor")
            {
                Dictionary<string, object> textures = Map(record, "textures");
                if (textures != null) textures["macro"] = macro;
            }
            // T3 catlaginin tek kaynagi kitin Cracks_* agidir (_TierEmission). Baglayici alan yoksa 0,55 yazip butun zemine
            // ikinci bir prosedurel ag cizer; bu yuzden acikca 0 verilir.
            if (AssetStudioBridge.Json.Str(record, "shader") == "floor")
            {
                Dictionary<string, object> parameters = Map(record, "params");
                if (parameters != null && !parameters.ContainsKey("proceduralCracks")) parameters["proceduralCracks"] = 0.0;
            }
            string materialPath = MaterialFolder + "/M_" + slot + ".mat";
            if (AssetStudioBridge.Json.Str(record, "shader") == "floor" && scene != SliceScene)
            {
                materialPath = MaterialFolder + "/M_" + slot + "_" + scene + ".mat";
                Dictionary<string, object> textures = Map(record, "textures");
                if (textures != null && !string.IsNullOrEmpty(channels)) textures["channels"] = channels;
            }
            Material material = VfxMaterialBinder.Build(record, KitFolder, materialPath, summary.warnings);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            result[slot] = material;
            summary.materials++;
        }
        AssetDatabase.SaveAssets();
        return result;
    }

    private static GameObject ImportModule(Dictionary<string, object> module, Dictionary<string, Material> materials,
        List<string> errors, Summary summary)
    {
        string path = KitFolder + "/" + AssetStudioBridge.Json.Str(module, "fbx");
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
        {
            errors.Add("FBX yok: " + path);
            return null;
        }
        importer.useFileScale = true;
        importer.globalScale = 1f;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importVisibility = false;
        importer.importBlendShapes = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.importAnimation = false;
        importer.meshCompression = ModelImporterMeshCompression.Off;
        importer.generateSecondaryUV = false; // UV1 odanin makro haritasidir, lightmap UV'si onu ezmemeli
        importer.importNormals = ModelImporterNormals.Import;
        importer.importTangents = ModelImporterTangents.CalculateMikk;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        Dictionary<AssetImporter.SourceAssetIdentifier, UnityEngine.Object> map = importer.GetExternalObjectMap();
        foreach (object value in AssetStudioBridge.Json.List(module, "materials"))
        {
            var slot = value as string;
            if (slot == null || !materials.TryGetValue(slot, out Material material))
            {
                errors.Add(path + ": manifestte olmayan malzeme " + slot);
                continue;
            }
            var key = new AssetImporter.SourceAssetIdentifier(typeof(Material), slot);
            if (map.TryGetValue(key, out UnityEngine.Object mapped) && mapped == material) continue;
            if (map.ContainsKey(key)) importer.RemoveRemap(key);
            importer.AddRemap(key, material);
        }
        if (EditorUtility.IsDirty(importer)) importer.SaveAndReimport();

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        CheckModule(module, path, prefab, errors);
        summary.modules++;
        return prefab;
    }

    /// <summary>Eksen donusumu ve olcek denetimi: sinir kutusu manifestteki sahne eksenleriyle ayni olmali.</summary>
    private static void CheckModule(Dictionary<string, object> module, string path, GameObject prefab, List<string> errors)
    {
        if (prefab == null)
        {
            errors.Add("model yuklenemedi: " + path);
            return;
        }
        bool any = false;
        var bounds = new Bounds();
        foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null) continue;
            Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            foreach (Vector3 vertex in filter.sharedMesh.vertices)
            {
                Vector3 p = toRoot.MultiplyPoint3x4(vertex);
                if (!any) bounds = new Bounds(p, Vector3.zero);
                else bounds.Encapsulate(p);
                any = true;
            }
            foreach (Material m in filter.GetComponent<MeshRenderer>().sharedMaterials)
                if (m == null || !AssetDatabase.GetAssetPath(m).StartsWith(MaterialFolder, StringComparison.Ordinal))
                    errors.Add(path + ": malzeme yuvasi eslenmedi (" + (m != null ? m.name : "bos") + ")");
        }
        if (!any)
        {
            errors.Add("modelde ag yok: " + path);
            return;
        }
        if (!AssetStudioBridge.Json.TryVec3(Value(module, "boundsMin"), out Vector3 min) ||
            !AssetStudioBridge.Json.TryVec3(Value(module, "boundsMax"), out Vector3 max)) return;
        if ((bounds.min - min).magnitude > BoundsTolerance || (bounds.max - max).magnitude > BoundsTolerance)
            errors.Add($"{path}: sinirlar manifestle uyusmuyor; Unity {bounds.min:F2}..{bounds.max:F2}, manifest {min:F2}..{max:F2}");
    }

    // ------------------------------------------------------------------ yerlesim

    private static Dictionary<string, Dictionary<string, object>> Reactions(Dictionary<string, object> layout, AstralEnvironment environment)
    {
        var result = new Dictionary<string, Dictionary<string, object>>();
        foreach (object item in AssetStudioBridge.Json.List(layout, "tierReactions"))
        {
            if (!(item is Dictionary<string, object> r)) continue;
            string tag = AssetStudioBridge.Json.Str(r, "tag");
            result[tag] = r;
            int tier = AssetStudioBridge.Json.Int(r, "tier", 0);
            switch (AssetStudioBridge.Json.Str(r, "effect"))
            {
                case "displace": environment.shiftTier = tier; break;
                case "rise": environment.riseTier = tier; break;
            }
        }
        Dictionary<string, object> arena = Map(layout, "arena");
        environment.halfExtent = Mathf.Max(AssetStudioBridge.Json.Float(arena, "width", 32f),
            AssetStudioBridge.Json.Float(arena, "depth", 32f)) * 0.5f;
        return result;
    }

    private static void PlaceInstances(Transform root, Dictionary<string, object> layout, Dictionary<string, GameObject> prefabs,
        Dictionary<string, Dictionary<string, object>> reactions, AstralEnvironment environment, Summary summary)
    {
        var groups = new Dictionary<string, Transform>();
        int index = 0;
        foreach (object item in AssetStudioBridge.Json.List(layout, "instances"))
        {
            if (!(item is Dictionary<string, object> record)) continue;
            string groupName = AssetStudioBridge.Json.Str(record, "group") ?? "other";
            if (!groups.TryGetValue(groupName, out Transform group))
            {
                group = Child(root, "Group_" + groupName);
                groups[groupName] = group;
            }
            GameObject prefab = prefabs[AssetStudioBridge.Json.Str(record, "module")];
            // Kap ile model ayri: FBX kokunun kendi donusu ve olcegi bozulmadan sahne donusumu uygulanir.
            Transform holder = Child(group, prefab.name + "_" + index);
            ApplyTransform(holder, record);
            PrefabUtility.InstantiatePrefab(prefab, holder);

            var random = new System.Random(unchecked(index * 7919 + 17));
            var mover = new AstralEnvironment.Mover { target = holder };
            bool moves = false;
            foreach (object tagValue in AssetStudioBridge.Json.List(record, "tags"))
            {
                var tag = tagValue as string;
                if (tag == null || !reactions.TryGetValue(tag, out Dictionary<string, object> r)) continue;
                switch (AssetStudioBridge.Json.Str(r, "effect"))
                {
                    case "displace":
                        AssetStudioBridge.Json.TryVec3(Value(r, "offsetMin"), out Vector3 min);
                        AssetStudioBridge.Json.TryVec3(Value(r, "offsetMax"), out Vector3 max);
                        mover.shiftOffset = new Vector3(Range(random, min.x, max.x), Range(random, min.y, max.y), Range(random, min.z, max.z));
                        mover.shiftEuler = Euler(random, AssetStudioBridge.Json.Float(r, "rotMax", 0f));
                        mover.shiftFade = AssetStudioBridge.Json.Float(r, "fade", 1f);
                        moves = true;
                        break;
                    case "rise":
                        List<object> height = AssetStudioBridge.Json.List(r, "height");
                        if (height.Count >= 2)
                            mover.riseHeight = Range(random, Convert.ToSingle(height[0]), Convert.ToSingle(height[1]));
                        mover.riseEuler = Euler(random, AssetStudioBridge.Json.Float(r, "rotMax", 0f));
                        mover.riseFade = AssetStudioBridge.Json.Float(r, "fade", 1f);
                        moves = true;
                        break;
                    case "bob":
                        mover.bobHeight = AssetStudioBridge.Json.Float(r, "height", 0f);
                        mover.bobPeriod = AssetStudioBridge.Json.Float(r, "period", 6f);
                        mover.bobPhase = (float)random.NextDouble();
                        moves = true;
                        break;
                    case "spin":
                        AssetStudioBridge.Json.TryVec3(Value(r, "axis"), out mover.spinAxis);
                        mover.spinSpeed = AssetStudioBridge.Json.Float(r, "degPerSec", 0f);
                        List<object> scale = AssetStudioBridge.Json.List(r, "tierScale");
                        for (int k = 0; k < 4 && k < scale.Count; k++) mover.spinTierScale[k] = Convert.ToSingle(scale[k]);
                        moves = true;
                        break;
                    case "emissionPulse":
                        summary.pulses++; // yalniz sayilir: AstralCrystal kendi nefesini yapar
                        break;
                    case "emission":
                        break; // malzemenin _TierEmission alani surer
                    default:
                        summary.warnings.Add("bilinmeyen tierReaction etkisi: " + tag);
                        break;
                }
            }
            if (moves)
            {
                environment.movers.Add(mover);
                summary.movers++;
            }
            else
            {
                foreach (Transform t in holder.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            }
            summary.instances++;
            index++;
        }
    }

    /// <summary>
    /// layout.atmosphere -> AstralAtmosphere (VfxShowcase.ApplyAir ile ayni cevrim). JSON'daki sis uzakligi kameradan,
    /// shader'inki arena merkezinden olculur. Ortam isigi ambientIntensity ile carpilir.
    /// </summary>
    private static void ReadAtmosphere(Dictionary<string, object> layout, AstralEnvironment environment, Summary summary)
    {
        Dictionary<string, object> air = Map(layout, "atmosphere");
        var settings = AssetDatabase.LoadAssetAtPath<AstralRenderSettingsSO>(VfxSetup.RenderSettingsPath);
        if (air == null || settings == null)
        {
            summary.warnings.Add(air == null ? "layout'ta atmosphere yok" : "AstralRenderSettings yok; yerlesim atmosferi yazilmadi");
            return;
        }
        AstralAtmosphere a = settings.DefaultAtmosphere;
        Dictionary<string, object> fog = Map(air, "fog");
        if (fog != null)
        {
            a.fogColor = Color(fog, "color", a.fogColor);
            a.fogMax = AssetStudioBridge.Json.Float(fog, "max", a.fogMax);
            a.fogStart = AstralAtmosphere.FromCameraDistance(AssetStudioBridge.Json.Float(fog, "start", 51f));
            a.fogEnd = AstralAtmosphere.FromCameraDistance(AssetStudioBridge.Json.Float(fog, "end", 127f));
        }
        Dictionary<string, object> height = Map(air, "heightFog");
        if (height != null)
        {
            a.underColor = Color(height, "color", a.underColor);
            a.underMax = AssetStudioBridge.Json.Float(height, "max", a.underMax);
            a.underStart = -AssetStudioBridge.Json.Float(height, "top", -2f);
            a.underEnd = -AssetStudioBridge.Json.Float(height, "bottom", -22f);
        }
        float ambient = AssetStudioBridge.Json.Float(air, "ambientIntensity", 1f);
        a.ambientSky = Color(air, "ambientSky", a.ambientSky) * ambient;
        a.ambientEquator = Color(air, "ambientEquator", a.ambientEquator) * ambient;
        a.ambientGround = Color(air, "ambientGround", a.ambientGround) * ambient;
        a.environmentIntensity = AssetStudioBridge.Json.Float(Map(air, "reflection"), "intensity", a.environmentIntensity);
        environment.atmosphere = a;
        environment.hasAtmosphere = true;
    }

    private static void PlaceLights(Transform root, Dictionary<string, object> layout, AstralEnvironment environment, Summary summary)
    {
        Transform parent = Child(root, "Lights");
        foreach (object item in AssetStudioBridge.Json.List(layout, "lights"))
        {
            if (!(item is Dictionary<string, object> record)) continue;
            Transform t = Child(parent, "Light_" + AssetStudioBridge.Json.Str(record, "tag"));
            ApplyTransform(t, record);
            Light light = t.gameObject.AddComponent<Light>();
            string type = AssetStudioBridge.Json.Str(record, "type");
            light.type = type == "directional" ? LightType.Directional : type == "spot" ? LightType.Spot : LightType.Point;
            light.color = Color(record, "color", UnityEngine.Color.white);
            light.intensity = AssetStudioBridge.Json.Float(record, "intensity", 1f);
            if (light.type != LightType.Directional) light.range = AssetStudioBridge.Json.Float(record, "range", 10f);
            if (light.type == LightType.Spot) light.spotAngle = AssetStudioBridge.Json.Float(record, "angle", 60f);
            bool shadows = record.TryGetValue("shadows", out object value) && value is bool on && on;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            if (light.type == LightType.Directional && shadows) environment.moon = light;
            summary.lights++;
        }
    }

    // ------------------------------------------------------------------ sis, gok, parcacik

    private static void PlaceFog(Transform root, Dictionary<string, object> layout, Dictionary<string, Material> materials, Summary summary)
    {
        Transform parent = Child(root, "FogCards");
        var variants = new Dictionary<string, Material>();
        var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx"); // XY duzlemi, -z'ye bakar
        foreach (object item in AssetStudioBridge.Json.List(layout, "fogCards"))
        {
            if (!(item is Dictionary<string, object> record)) continue;
            string kind = AssetStudioBridge.Json.Str(record, "kind");
            if (!materials.TryGetValue(kind == "shaft" ? "EnvShaft" : "EnvMist", out Material source)) continue;
            Color color = Color(record, "color", UnityEngine.Color.white);
            // 0,05'e yuvarlanir: kart basina malzeme yerine az sayida paylasilan varyant (SRP Batcher).
            color.a = Mathf.Round(AssetStudioBridge.Json.Float(record, "alpha", 1f) * 20f) / 20f;
            string key = kind + "_" + ColorUtility.ToHtmlStringRGBA(color);
            if (!variants.TryGetValue(key, out Material material))
            {
                material = Variant(source, MaterialFolder + "/Fog/M_" + key + ".mat", color);
                variants[key] = material;
            }
            Transform t = Child(parent, "Fog_" + kind);
            ApplyTransform(t, record);
            t.localScale = Size2(record);
            AddMesh(t.gameObject, quad, material);
            summary.fogCards++;
        }
    }

    private static Material Variant(Material source, string path, Color color)
    {
        VfxTextures.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(source);
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            string keep = material.name;
            EditorUtility.CopySerialized(source, material);
            material.name = keep;
        }
        material.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void PlaceSky(Transform root, Dictionary<string, object> layout, Dictionary<string, Material> materials, Summary summary)
    {
        Dictionary<string, object> sky = Map(Map(layout, "atmosphere"), "sky");
        if (sky == null || !materials.TryGetValue("EnvSky", out Material material))
        {
            summary.warnings.Add("gok duzlemi kurulmadi");
            return;
        }
        float size = AssetStudioBridge.Json.Float(sky, "size", 200f);
        Transform t = Child(root, "SkyPlane");
        t.localPosition = new Vector3(0f, AssetStudioBridge.Json.Float(sky, "y", -24f), 0f);
        t.localRotation = Quaternion.Euler(90f, 0f, 0f);
        t.localScale = new Vector3(size, size, 1f);
        float repeat = size / Mathf.Max(1f, AssetStudioBridge.Json.Float(sky, "tileMeters", size));
        material.SetTextureScale("_BaseMap", new Vector2(repeat, repeat));
        material.SetColor("_BaseColor", Color(sky, "color", UnityEngine.Color.white));
        if (material.HasProperty("_RiftAmount")) material.SetFloat("_RiftAmount", 0f);
        EditorUtility.SetDirty(material);
        AddMesh(t.gameObject, Resources.GetBuiltinResource<Mesh>("Quad.fbx"), material);
    }

    private static void PlaceParticles(Transform root, Dictionary<string, object> layout, Summary summary)
    {
        Transform parent = Child(root, "Particles");
        Material soft = ParticleMaterial("M_ParticleSoft", null);
        Material flame = ParticleMaterial("M_ParticleFlame", KitFolder + "/Textures/T_EnvFlame_BaseColor.png");
        foreach (object item in AssetStudioBridge.Json.List(layout, "particles"))
        {
            if (!(item is Dictionary<string, object> record)) continue;
            string kind = AssetStudioBridge.Json.Str(record, "kind");
            Transform t = Child(parent, "Particles_" + kind);
            ApplyTransform(t, record);
            AssetStudioBridge.Json.TryVec3(Value(record, "size"), out Vector3 size);
            var system = t.gameObject.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            Color color = Color(record, "color", UnityEngine.Color.white);

            float life, startSize, rise, drift, alpha;
            switch (kind)
            {
                case "flame": life = 0.7f; startSize = 0.55f; rise = 1.2f; drift = 0.1f; alpha = 0.8f; break;
                case "ember": life = 2.2f; startSize = 0.05f; rise = 0.9f; drift = 0.35f; alpha = 1f; break;
                case "leaf": life = 7f; startSize = 0.10f; rise = -0.25f; drift = 0.6f; alpha = 0.9f; break;
                default: life = 9f; startSize = 0.035f; rise = 0.05f; drift = 0.12f; alpha = 0.35f; break;
            }

            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = Mathf.Max(1f, life);
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.6f, startSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, kind == "flame" ? 0f : Mathf.PI * 2f);
            main.startColor = new Color(color.r, color.g, color.b, alpha);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 400;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = AssetStudioBridge.Json.Float(record, "rate", 5f);
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;

            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-drift, drift);
            velocity.y = new ParticleSystem.MinMaxCurve(rise * 0.6f, rise);
            velocity.z = new ParticleSystem.MinMaxCurve(-drift, drift);

            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(UnityEngine.Color.white, 0f), new GradientColorKey(UnityEngine.Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = t.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = kind == "flame" ? flame : soft;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            summary.particles++;
        }
    }

    private static Material ParticleMaterial(string materialName, string texturePath)
    {
        string path = MaterialFolder + "/" + materialName + ".mat";
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        Texture texture = texturePath != null
            ? AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath)
            : AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
        material.SetTexture("_BaseMap", texture);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 2f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.One);
        material.SetFloat("_ZWrite", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
        return material;
    }

    // ------------------------------------------------------------------ yardimcilar

    private static Dictionary<string, object> Read(string path, List<string> errors)
    {
        var result = File.Exists(path) ? AssetStudioBridge.Json.Parse(File.ReadAllText(path)) as Dictionary<string, object> : null;
        if (result == null) errors.Add("okunamadi: " + path);
        return result;
    }

    private static object Value(Dictionary<string, object> map, string key) =>
        map != null && map.TryGetValue(key, out object value) ? value : null;

    private static Dictionary<string, object> Map(Dictionary<string, object> map, string key) =>
        Value(map, key) as Dictionary<string, object>;

    private static Transform Child(Transform parent, string childName)
    {
        var go = new GameObject(childName);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void ApplyTransform(Transform t, Dictionary<string, object> record)
    {
        if (AssetStudioBridge.Json.TryVec3(Value(record, "pos"), out Vector3 position)) t.localPosition = position;
        if (AssetStudioBridge.Json.TryVec3(Value(record, "rot"), out Vector3 euler)) t.localRotation = Quaternion.Euler(euler);
        if (AssetStudioBridge.Json.TryVec3(Value(record, "scale"), out Vector3 scale)) t.localScale = scale;
    }

    private static Vector3 Size2(Dictionary<string, object> record)
    {
        List<object> size = AssetStudioBridge.Json.List(record, "size");
        return size.Count >= 2 ? new Vector3(Convert.ToSingle(size[0]), Convert.ToSingle(size[1]), 1f) : Vector3.one;
    }

    private static Color Color(Dictionary<string, object> record, string key, Color fallback) =>
        ColorUtility.TryParseHtmlString(AssetStudioBridge.Json.Str(record, key), out Color c) ? c : fallback;

    private static void AddMesh(GameObject go, Mesh mesh, Material material)
    {
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private static void SetLayer(GameObject root)
    {
        int layer = Iso3DBackgroundCamera.LayerIndex;
        if (layer < 0) return;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
    }

    private static float Range(System.Random random, float min, float max) => min + (max - min) * (float)random.NextDouble();

    private static Vector3 Euler(System.Random random, float max) =>
        new Vector3(Range(random, -max, max), Range(random, -max, max), Range(random, -max, max));
}
