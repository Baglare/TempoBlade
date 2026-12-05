using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Bridge V2, karakter: Art/Generated/Characters/*/*.char.json (tb.char.manifest/1) -> malzemeler, FBX ayarlari ve
/// CharacterVisualCatalog. Yeni aglar oyunda canli iskelete baglandigi icin (AstralCharacterVisual) modelin kendi avatari
/// kullanilmaz: Generic, avatarsiz ve butun kemikler acik aktarilir. Uyum, iki modelin BINDPOSE'larindan olculur.
/// </summary>
public static class AstralCharBridge
{
    private const string Root = "Assets/_Project/Art/Generated/Characters";
    private const string MaterialRoot = "Assets/_Project/AstralSlice/Materials/Characters";
    public const string CatalogPath = "Assets/_Project/AstralSlice/Data/CharacterVisualCatalog.asset";
    private const string HeroModel = "Assets/_Project/Art/Models/Hero/Hero.fbx";
    private const float MaxBoneOffset = 0.001f;
    private const float MaxBoneAngle = 0.5f;

    /// <summary>Katalog bos kalabilir (hic manifest yoksa): dilim eski modellerle calisir.</summary>
    public static CharacterVisualCatalogSO Build(List<string> errors, List<object> report)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<CharacterVisualCatalogSO>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<CharacterVisualCatalogSO>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }
        catalog.entries.Clear();
        if (Directory.Exists(Root))
        {
            foreach (string file in Directory.GetFiles(Root, "*.char.json", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
            {
                if (IsNpc(file)) continue; // NPC'ler katalogda degil: AstralNpcBridge kendi prefab'ini kurar
                var problems = new List<string>();
                var row = new Dictionary<string, object> { ["manifest"] = file.Replace('\\', '/') };
                report.Add(row);
                CharacterVisualCatalogSO.Entry entry = null;
                try
                {
                    entry = Import(file.Replace('\\', '/'), problems, row);
                }
                catch (Exception e)
                {
                    problems.Add(e.GetType().Name + ": " + e.Message);
                }
                row["ok"] = problems.Count == 0 && entry != null;
                row["problems"] = problems.ConvertAll(p => (object)p);
                if (problems.Count == 0 && entry != null) catalog.entries.Add(entry);
                else errors.AddRange(problems.Select(p => Path.GetFileName(file) + ": " + p));
            }
        }
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        return catalog;
    }

    /// <summary>Manifest bir NPC'nin mi (kind "npc")?</summary>
    public static bool IsNpc(string manifestPath) =>
        AssetStudioBridge.Json.Str(AssetStudioBridge.Json.Parse(File.ReadAllText(manifestPath)) as Dictionary<string, object>, "kind") == "npc";

    /// <summary>
    /// NPC manifesti: malzemeler, FBX ayari (Generic, avatarsiz, hiyerarsi korunur: NPC klipleri kemik yoluyla baglanir),
    /// kumas ve kahraman iskeletiyle dinlenme uyumu. Kataloga eklenmez; hareket aktarimi yoktur (model kendi klibini oynatir).
    /// </summary>
    public static CharacterVisualCatalogSO.Entry ImportNpc(string manifestPath, List<string> problems, Dictionary<string, object> row) =>
        Import(manifestPath, problems, row);

    private static CharacterVisualCatalogSO.Entry Import(string manifestPath, List<string> problems, Dictionary<string, object> row)
    {
        var data = AssetStudioBridge.Json.Parse(File.ReadAllText(manifestPath)) as Dictionary<string, object>;
        string schema = AssetStudioBridge.Json.Str(data, "schema");
        if (schema != "tb.char.manifest/1")
        {
            problems.Add("beklenmeyen sema: " + schema);
            return null;
        }
        string folder = Path.GetDirectoryName(manifestPath).Replace('\\', '/');
        string fbx = folder + "/" + AssetStudioBridge.Json.Str(data, "fbx");
        var entry = new CharacterVisualCatalogSO.Entry
        {
            id = AssetStudioBridge.Json.Str(data, "id"),
            hero = AssetStudioBridge.Json.Str(data, "kind") == "hero",
            enemyType = AssetStudioBridge.Json.Str(data, "enemyType") ?? ""
        };

        var materials = new Dictionary<string, Material>();
        foreach (Dictionary<string, object> record in Records(data, "materials"))
        {
            string slot = AssetStudioBridge.Json.Str(record, "slot");
            var warnings = new List<string>();
            Material material = VfxMaterialBinder.Build(record, folder, MaterialRoot + "/" + entry.id + "/M_" + slot + ".mat", warnings, true);
            problems.AddRange(warnings.Select(w => slot + ": " + w));
            materials[slot] = material;
            var parameters = record.TryGetValue("params", out object p) ? p as Dictionary<string, object> : null;
            List<object> byTier = AssetStudioBridge.Json.List(parameters, "emissionByTier");
            if (byTier.Count > 0)
                entry.glows.Add(new CharacterVisualCatalogSO.TierGlow
                {
                    material = material,
                    strength = byTier.Select(Convert.ToSingle).ToArray()
                });
        }

        // Dusmanlar: goz ve silah isigi malzeme parametresinde degil, eyeGlowByTier + glowObjects ciftindedir (kristal yuvasi).
        List<object> glowObjects = AssetStudioBridge.Json.List(data, "glowObjects");
        List<object> eyeGlow = AssetStudioBridge.Json.List(data, "eyeGlowByTier");
        if (entry.glows.Count == 0 && glowObjects.Count > 0 && eyeGlow.Count > 0)
        {
            foreach (Dictionary<string, object> record in Records(data, "materials"))
            {
                if (AssetStudioBridge.Json.Str(record, "shader") != "crystal") continue;
                Material material = materials[AssetStudioBridge.Json.Str(record, "slot")];
                if (material == null || !material.HasProperty("_EmissionStrength"))
                {
                    problems.Add("isima malzemesinde _EmissionStrength yok: " + AssetStudioBridge.Json.Str(record, "slot"));
                    continue;
                }
                entry.glows.Add(new CharacterVisualCatalogSO.TierGlow
                {
                    material = material, objects = glowObjects.Select(o => o.ToString()).ToArray(),
                    strength = eyeGlow.Select(Convert.ToSingle).ToArray()
                });
            }
            if (entry.glows.Count == 0) problems.Add("eyeGlowByTier var ama kristal malzeme yok");
        }

        bool npc = AssetStudioBridge.Json.Str(data, "kind") == "npc";
        if (!Configure(fbx, materials, problems, npc)) return null;
        entry.model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (entry.model == null)
        {
            problems.Add("model yuklenemedi: " + fbx);
            return null;
        }

        foreach (Dictionary<string, object> m in Records(data, "modules"))
        {
            int forms = 0;
            foreach (object f in AssetStudioBridge.Json.List(m, "forms"))
            {
                // 'base' (dusman) butun formlarda gorunur; taninmayan ad sessizce "hicbir zaman" olmaz.
                int bit = f as string == "base" ? 7 : f as string == "mixed" ? 1 : f as string == "human" ? 2 : f as string == "demon" ? 4 : 0;
                if (bit == 0) problems.Add("taninmayan form: " + f);
                forms |= bit;
            }
            if (forms == 0) problems.Add("modulun formu yok (hic gorunmez): " + AssetStudioBridge.Json.Str(m, "name"));
            entry.modules.Add(new CharacterVisualCatalogSO.Module
            {
                name = AssetStudioBridge.Json.Str(m, "name"),
                forms = forms,
                tierMin = AssetStudioBridge.Json.Int(m, "tierMin", 0),
                tierMax = AssetStudioBridge.Json.Int(m, "tierMax", 4)
            });
        }
        foreach (Dictionary<string, object> c in Records(data, "clothBones"))
            entry.cloth.Add(new CharacterVisualCatalogSO.ClothBone
            {
                name = AssetStudioBridge.Json.Str(c, "name"),
                parent = AssetStudioBridge.Json.Str(c, "parent"),
                chain = AssetStudioBridge.Json.Str(c, "chain"),
                index = AssetStudioBridge.Json.Int(c, "index", 0),
                length = AssetStudioBridge.Json.Float(c, "length", 0.1f),
                stiffness = AssetStudioBridge.Json.Float(c, "stiffness", 0.35f),
                damping = AssetStudioBridge.Json.Float(c, "damping", 0.25f),
                gravity = AssetStudioBridge.Json.Float(c, "gravity", 0.35f),
                radius = AssetStudioBridge.Json.Float(c, "radius", 0.03f),
                maxAngle = AssetStudioBridge.Json.Float(c, "maxAngle", 180f)
            });
        foreach (Dictionary<string, object> b in Records(data, "extraBones"))
        {
            string axis = AssetStudioBridge.Json.Str(b, "axis");
            if (axis != null && axis != "x" && axis != "y" && axis != "z") problems.Add("taninmayan ek kemik ekseni: " + axis);
            entry.extraBones.Add(new CharacterVisualCatalogSO.ExtraBone
            {
                name = AssetStudioBridge.Json.Str(b, "name"),
                axis = axis == "x" ? Vector3.right : axis == "z" ? Vector3.forward : Vector3.up,
                degPerSec = AssetStudioBridge.Json.Str(b, "role") == "spin" ? AssetStudioBridge.Json.Float(b, "degPerSec", 0f) : 0f
            });
        }
        if (data.TryGetValue("elite", out object eliteValue) && eliteValue is Dictionary<string, object> elite)
        {
            entry.eliteModules.AddRange(AssetStudioBridge.Json.List(elite, "modules").Select(o => o.ToString()));
            entry.eliteScale = AssetStudioBridge.Json.Float(elite, "scaleMultiplier", 1f);
            entry.eliteEmission = AssetStudioBridge.Json.Float(elite, "emissionMultiplier", 1f);
            foreach (string name in entry.eliteModules)
                if (!entry.modules.Any(m => m.name == name)) problems.Add("elit modulu manifestte yok: " + name);
        }
        foreach (Dictionary<string, object> c in Records(data, "colliders"))
            entry.colliders.Add(new CharacterVisualCatalogSO.BodyCollider
            {
                bone = AssetStudioBridge.Json.Str(c, "bone"),
                radius = AssetStudioBridge.Json.Float(c, "radius", 0.08f)
            });

        CheckModel(entry, materials, problems, row);
        // Dusmanlar da Hero.fbx dinlenme pozundadir (V2 sozlesmesi): uyum ona gore olculur. Eski dusman modeli baska olculerde
        // oldugu icin ada gore dogrudan BAGLANMAZ; hareketi aktarilir.
        CompareSkeleton(entry, HeroModel, problems, row);
        if (!entry.hero && !npc)
        {
            entry.unityScale = AssetStudioBridge.Json.Float(data, "unityScale", 1f);
            BuildRetarget(entry, AssetStudioBridge.Json.Str(data, "prefab"), problems, row);
        }
        return entry;
    }

    private static IEnumerable<Dictionary<string, object>> Records(Dictionary<string, object> map, string key) =>
        AssetStudioBridge.Json.List(map, key).OfType<Dictionary<string, object>>();

    private static bool Configure(string path, Dictionary<string, Material> materials, List<string> problems, bool keepHierarchy)
    {
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
        {
            problems.Add("FBX yok: " + path);
            return false;
        }
        importer.useFileScale = true;
        importer.globalScale = 1f;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importVisibility = false;
        importer.importBlendShapes = false;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        importer.optimizeGameObjects = false; // kumas kemikleri hiyerarside kalmali
        if (keepHierarchy) importer.preserveHierarchy = true; // NPC: klip yolu Human.rig/... ile ayni kalsin
        importer.skinWeights = ModelImporterSkinWeights.Standard;
        importer.meshCompression = ModelImporterMeshCompression.Off;
        importer.generateSecondaryUV = false;
        importer.importNormals = ModelImporterNormals.Import;
        importer.importTangents = ModelImporterTangents.CalculateMikk;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        Dictionary<AssetImporter.SourceAssetIdentifier, UnityEngine.Object> map = importer.GetExternalObjectMap();
        foreach (KeyValuePair<string, Material> pair in materials)
        {
            var key = new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key);
            if (map.TryGetValue(key, out UnityEngine.Object mapped) && mapped == pair.Value) continue;
            if (map.ContainsKey(key)) importer.RemoveRemap(key);
            importer.AddRemap(key, pair.Value);
        }
        if (EditorUtility.IsDirty(importer)) importer.SaveAndReimport();
        return true;
    }

    private static void CheckModel(CharacterVisualCatalogSO.Entry entry, Dictionary<string, Material> materials,
        List<string> problems, Dictionary<string, object> row)
    {
        SkinnedMeshRenderer[] meshes = entry.model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var names = new HashSet<string>(meshes.Select(m => m.name));
        foreach (CharacterVisualCatalogSO.Module m in entry.modules)
            if (!names.Contains(m.name)) problems.Add("FBX'te modul yok: " + m.name);
        var known = new HashSet<string>(entry.modules.Select(m => m.name));
        foreach (SkinnedMeshRenderer m in meshes)
        {
            if (!known.Contains(m.name)) problems.Add("manifestte olmayan ag (form kurali uygulanamaz): " + m.name);
            foreach (Material material in m.sharedMaterials)
                if (material == null || !materials.ContainsValue(material)) problems.Add(m.name + ": malzeme eslenmedi");
        }
        var transforms = new HashSet<string>(entry.model.GetComponentsInChildren<Transform>(true).Select(t => t.name));
        foreach (CharacterVisualCatalogSO.ClothBone c in entry.cloth)
            if (!transforms.Contains(c.name)) problems.Add("FBX'te kumas kemigi yok: " + c.name);
        foreach (CharacterVisualCatalogSO.ExtraBone b in entry.extraBones)
            if (!transforms.Contains(b.name)) problems.Add("FBX'te ek kemik yok: " + b.name);
        foreach (CharacterVisualCatalogSO.BodyCollider c in entry.colliders)
            if (!transforms.Contains(c.bone)) problems.Add("FBX'te carpisma kemigi yok: " + c.bone);
        row["meshes"] = meshes.Length;
        row["triangles"] = meshes.Sum(m => m.sharedMesh != null ? (int)(m.sharedMesh.triangles.Length / 3) : 0);
        row["clothBones"] = entry.cloth.Count;
    }

    /// <summary>Iki modelin ortak kemiklerinin dinlenme matrisi (model koku uzayinda, bindpose'lardan).</summary>
    private static void CompareSkeleton(CharacterVisualCatalogSO.Entry entry, string livePath, List<string> problems, Dictionary<string, object> row)
    {
        var live = AssetDatabase.LoadAssetAtPath<GameObject>(livePath);
        if (live == null)
        {
            problems.Add("canli model yok: " + livePath);
            return;
        }
        Dictionary<string, Matrix4x4> a = RestMatrices(entry.model), b = RestMatrices(live);
        Difference d = Compare(a, b);

        // Bosuna gecmesin: sifir/NaN matrisler de "fark yok" uretir. Iki taraf da sonlu, tersi alinabilir ve gercek boyda
        // olmali; ayrica 2 mm kaydirilmis bir kemik yakalanmali (negatif kontrol).
        string sane = Sanity(a) ?? Sanity(b);
        var shifted = new Dictionary<string, Matrix4x4>(a);
        bool controlCaught = false;
        if (shifted.TryGetValue("mixamorig:RightHand", out Matrix4x4 hand))
        {
            hand.SetColumn(3, hand.GetColumn(3) + new Vector4(0.002f, 0f, 0f, 0f));
            shifted["mixamorig:RightHand"] = hand;
            controlCaught = Compare(shifted, b).offset > MaxBoneOffset;
        }
        row["skeleton"] = new Dictionary<string, object>
        {
            ["against"] = livePath, ["commonSkinnedBones"] = d.common, ["maxOffsetMicron"] = d.offset * 1e6f,
            ["maxAngleDeg"] = d.angle, ["maxScaleErrorPpm"] = d.scale * 1e6f, ["worst"] = d.worst,
            ["negativeControlCaught2mm"] = controlCaught,
            ["sampleNew"] = Sample(a), ["sampleLive"] = Sample(b)
        };
        if (sane != null) problems.Add("iskelet olcumu gecersiz: " + sane);
        if (!controlCaught) problems.Add("iskelet denetimi negatif kontrolu yakalamadi");
        if (d.common < 15) problems.Add("ortak kemik cok az: " + d.common);
        // Ters kosul: NaN hicbir esigin altinda sayilmaz.
        if (!(d.offset <= MaxBoneOffset && d.angle <= MaxBoneAngle && d.scale <= 0.005f))
            problems.Add($"dinlenme pozu canli iskeletle uyusmuyor: {d.offset * 1000f:F2} mm, {d.angle:F2} derece, olcek {d.scale:P2} (en kotu {d.worst})");
    }

    // Yonu canli iskelete hizalanan uzuvlar (dinlenme pozlari A/T gibi farkli olabilir) ve yonu belirleyen cocuklari.
    private static readonly string[,] LimbChild =
    {
        { "LeftArm", "LeftForeArm" }, { "LeftForeArm", "LeftHand" }, { "RightArm", "RightForeArm" }, { "RightForeArm", "RightHand" },
        { "LeftUpLeg", "LeftLeg" }, { "LeftLeg", "LeftFoot" }, { "RightUpLeg", "RightLeg" }, { "RightLeg", "RightFoot" }
    };

    /// <summary>
    /// Iki dinlenme pozundan kemik basina donus duzeltmesi. Canli model, oyundaki prefab'in Animator nesnesidir; prefab yalniz
    /// okunur. Farklar (kemik adiyla) rapora yazilir; eski modelle konum farki tek basina hata degildir.
    /// </summary>
    private static void BuildRetarget(CharacterVisualCatalogSO.Entry entry, string prefabName, List<string> problems, Dictionary<string, object> row)
    {
        GameObject live = LiveEnemyModel(prefabName, out string path);
        if (live == null)
        {
            problems.Add("oyundaki dusman modeli bulunamadi: " + prefabName);
            return;
        }
        Dictionary<string, Matrix4x4> a = RestMatrices(entry.model), b = RestMatrices(live);
        string sane = Sanity(a) ?? Sanity(b);
        if (sane != null)
        {
            problems.Add("hareket aktarimi olcumu gecersiz: " + sane);
            return;
        }
        var align = new Dictionary<string, Quaternion>();
        float worstLimb = 0f;
        string worstLimbName = "";
        for (int i = 0; i < LimbChild.GetLength(0); i++)
        {
            string bone = "mixamorig:" + LimbChild[i, 0], child = "mixamorig:" + LimbChild[i, 1];
            if (!a.ContainsKey(bone) || !a.ContainsKey(child) || !b.ContainsKey(bone) || !b.ContainsKey(child))
            {
                problems.Add("uzuv kemigi eksik: " + bone + " / " + child);
                continue;
            }
            Vector3 own = a[child].GetColumn(3) - a[bone].GetColumn(3), other = b[child].GetColumn(3) - b[bone].GetColumn(3);
            float angle = Vector3.Angle(own, other);
            if (angle > worstLimb) { worstLimb = angle; worstLimbName = bone; }
            align[bone] = Quaternion.FromToRotation(own, other);
        }
        foreach (KeyValuePair<string, Matrix4x4> pair in a)
        {
            if (!pair.Key.StartsWith("mixamorig:", StringComparison.Ordinal) || !b.TryGetValue(pair.Key, out Matrix4x4 other)) continue;
            Quaternion fix = align.TryGetValue(pair.Key, out Quaternion q) ? q : Quaternion.identity;
            entry.retarget.Add(new CharacterVisualCatalogSO.RetargetBone
            {
                name = pair.Key, offset = Quaternion.Inverse(other.rotation) * fix * pair.Value.rotation
            });
        }
        float ownHips = a["mixamorig:Hips"].m13, liveHips = b["mixamorig:Hips"].m13;
        entry.hipsRatio = ownHips / liveHips;
        Difference d = Compare(a, b);
        Vector3 liveScale = live.transform.localScale;
        row["retarget"] = new Dictionary<string, object>
        {
            ["live"] = path, ["liveAnimatorScale"] = liveScale.ToString("F3"), ["unityScale"] = entry.unityScale,
            ["bones"] = entry.retarget.Count, ["hipsRatio"] = entry.hipsRatio,
            ["oldModelMaxOffsetMm"] = d.offset * 1000f, ["oldModelWorstBone"] = d.worst,
            ["limbRestDirectionMaxDeg"] = worstLimb, ["limbRestDirectionWorst"] = worstLimbName,
            ["missingInLive"] = a.Keys.Where(k => k.StartsWith("mixamorig:", StringComparison.Ordinal) && !b.ContainsKey(k)).Select(k => (object)k).ToList()
        };
        if (entry.retarget.Count < 15) problems.Add("aktarilacak kemik cok az: " + entry.retarget.Count);
        if (!(entry.hipsRatio > 0.5f && entry.hipsRatio < 2f)) problems.Add("kalca orani gercekci degil: " + entry.hipsRatio);
    }

    /// <summary>Oyundaki dusman prefab'inin Animator nesnesi (prefab yalniz okunur).</summary>
    private static GameObject LiveEnemyModel(string prefabName, out string path)
    {
        path = prefabName;
        if (string.IsNullOrEmpty(prefabName)) return null;
        foreach (string guid in AssetDatabase.FindAssets(prefabName + " t:Prefab"))
        {
            string candidate = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(candidate) != prefabName) continue;
            path = candidate;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(candidate);
            Iso3DVisual visual = prefab != null ? prefab.GetComponentInChildren<Iso3DVisual>(true) : null;
            Animator animator = visual != null ? visual.GetComponentInChildren<Animator>(true) : null;
            return animator != null ? animator.gameObject : null;
        }
        return null;
    }

    private struct Difference
    {
        public float offset, angle, scale;
        public int common;
        public string worst;
    }

    private static Difference Compare(Dictionary<string, Matrix4x4> a, Dictionary<string, Matrix4x4> b)
    {
        var d = new Difference { worst = "" };
        foreach (KeyValuePair<string, Matrix4x4> pair in a)
        {
            if (!b.TryGetValue(pair.Key, out Matrix4x4 other)) continue;
            d.common++;
            float offset = Vector3.Distance(pair.Value.GetColumn(3), other.GetColumn(3));
            if (float.IsNaN(offset)) offset = float.PositiveInfinity;
            if (offset > d.offset)
            {
                d.offset = offset;
                d.worst = pair.Key;
            }
            for (int axis = 0; axis < 3; axis++)
            {
                Vector3 u = pair.Value.GetColumn(axis), v = other.GetColumn(axis);
                d.angle = Mathf.Max(d.angle, Vector3.Angle(u, v));
                d.scale = Mathf.Max(d.scale, Mathf.Abs(u.magnitude - v.magnitude) / Mathf.Max(1e-6f, v.magnitude));
            }
        }
        return d;
    }

    private static string Sanity(Dictionary<string, Matrix4x4> rest)
    {
        foreach (KeyValuePair<string, Matrix4x4> pair in rest)
        {
            float det = pair.Value.determinant;
            if (float.IsNaN(det) || float.IsInfinity(det) || Mathf.Abs(det) < 1e-12f) return pair.Key + " matrisi dejenere (det " + det + ")";
        }
        if (!rest.TryGetValue("mixamorig:Hips", out Matrix4x4 hips) || !rest.TryGetValue("mixamorig:Head", out Matrix4x4 head))
            return "kalca ya da bas kemigi yok";
        float distance = Vector3.Distance(hips.GetColumn(3), head.GetColumn(3));
        return distance > 0.3f && distance < 1.2f ? null : $"kalca-bas uzakligi gercekci degil: {distance:F3} m";
    }

    private static Dictionary<string, object> Sample(Dictionary<string, Matrix4x4> rest)
    {
        var sample = new Dictionary<string, object>();
        foreach (string bone in new[] { "mixamorig:Hips", "mixamorig:Head", "mixamorig:RightHand" })
            if (rest.TryGetValue(bone, out Matrix4x4 m))
            {
                Vector3 p = m.GetColumn(3);
                sample[bone] = $"{p.x:F5} {p.y:F5} {p.z:F5}";
            }
        return sample;
    }

    private static Dictionary<string, Matrix4x4> RestMatrices(GameObject model)
    {
        var result = new Dictionary<string, Matrix4x4>();
        Matrix4x4 toRoot = model.transform.worldToLocalMatrix;
        foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null) continue;
            Matrix4x4[] bind = smr.sharedMesh.bindposes;
            Transform[] bones = smr.bones;
            Matrix4x4 mesh = toRoot * smr.transform.localToWorldMatrix;
            for (int i = 0; i < bones.Length && i < bind.Length; i++)
                if (bones[i] != null && !result.ContainsKey(bones[i].name)) result[bones[i].name] = mesh * bind[i].inverse;
        }
        return result;
    }
}
