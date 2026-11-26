using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// TempoBlade/2.5D/7 - Footman Modelini Normal Dusmana Tak:
/// - Footman.fbx'i Humanoid (avatar modelden) alir, Blender malzeme adlarini proje URP malzemelerine baglar.
/// - Enemy_Melee.prefab'a "Visual3D" (Iso3DVisual) + Model ekler; Animator kahramanin Hero.controller'ini kullanir
///   (Humanoid, Sword And Shield klipleri). EnemyAnimatorDriver oynanis olaylarindan surer.
/// - Tempo parlamasi (TempoEmissionDriver) mifer gozlerine baglanir: yuksek tempoda X gozler yanar.
/// Tekrar calistirmada eski Visual3D silinip yeniden kurulur. Onay ister; prefab'i kaydeder.
/// Geri almak: prefab'dan Visual3D nesnesini silmek (2D sprite geri gelir).
/// </summary>
public static class EnemyModelSetup
{
    private const string ModelPath = "Assets/_Project/Art/Models/Enemies/Footman.fbx";
    private const string PrefabPath = "Assets/_Project/Prefabs/Enemies/Enemy_Melee.prefab";
    private const string ControllerPath = "Assets/_Project/Art/Animations/Hero/Hero.controller";
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Enemies";

    private struct MatDef
    {
        public string name; public Color color; public float smooth; public float metal; public Color emission;
        public MatDef(string n, Color c, float s, float m, Color e) { name = n; color = c; smooth = s; metal = m; emission = e; }
    }

    private static readonly MatDef[] Materials =
    {
        new MatDef("Foot_Skin", new Color(0.54f, 0.42f, 0.35f), 0.35f, 0f, Color.black),
        new MatDef("Foot_Gambeson", new Color(0.23f, 0.17f, 0.13f), 0.12f, 0f, Color.black),
        new MatDef("Foot_Steel", new Color(0.37f, 0.38f, 0.41f), 0.6f, 0.85f, Color.black),
        new MatDef("Foot_Tabard", new Color(0.70f, 0.64f, 0.51f), 0.08f, 0f, Color.black),
        new MatDef("Foot_Trim", new Color(0.54f, 0.42f, 0.23f), 0.55f, 0.7f, Color.black),
        new MatDef("Foot_Wood", new Color(0.23f, 0.16f, 0.11f), 0.15f, 0f, Color.black),
        new MatDef("Foot_Eyes", new Color(0.55f, 0.36f, 0.96f), 0.5f, 0f, new Color(0.55f, 0.36f, 0.96f)),
    };

    [MenuItem("TempoBlade/2.5D/7 - Footman Modelini Normal Dusmana Tak")]
    private static void Run()
    {
        var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        if (importer == null || controller == null)
        {
            EditorUtility.DisplayDialog("Footman", $"{(importer == null ? ModelPath : ControllerPath)} bulunamadi.", "Tamam");
            return;
        }

        if (!EditorUtility.DisplayDialog("Footman",
                "Su degisiklikler yapilacak:\n\n" +
                $"- {ModelPath}: Humanoid (avatar modelden), malzemeler projeye baglanir.\n" +
                $"- {MaterialFolder}: {Materials.Length} URP malzemesi olusturulur (varsa korunur).\n" +
                $"- {PrefabPath}: 'Visual3D' (3D model, Hero.controller animasyonlari) eklenir ve prefab kaydedilir.\n" +
                "  Dusmanin 2D sprite'i oyun sirasinda gizlenir; oynanis degismez.\n\nDevam edilsin mi?", "Evet", "Vazgec"))
            return;

        Directory.CreateDirectory(MaterialFolder);
        var mats = new Dictionary<string, Material>();
        foreach (var d in Materials) mats[d.name] = LoadOrCreate(d);
        Attach(ModelPath, PrefabPath, mats, controller, "Foot_Helmet");
    }

    // ------------------------------------------------------------ diger insan krallik dusmanlari

    private struct EnemyDef
    {
        public string label, model, prefab, glow; public MatDef[] mats; public float scale;
    }

    private static MatDef[] DemonMats(params MatDef[] extra)
    {
        var cyan = new Color(0.13f, 0.83f, 0.93f);
        var list = new List<MatDef>
        {
            new MatDef("Dem_Skin", C(0x17121c), 0.45f, 0f, Color.black), new MatDef("Dem_Horn", C(0x2a2233), 0.65f, 0.6f, Color.black),
            new MatDef("Dem_Mask", C(0x1d1826), 0.6f, 0.5f, Color.black), new MatDef("Dem_Robe", C(0x241a33), 0.15f, 0f, Color.black),
            new MatDef("Dem_Dark", C(0x0c0a10), 0.1f, 0f, Color.black), new MatDef("Dem_Neon", Violet, 0.6f, 0f, Violet * 2f),
            new MatDef("Dem_Neon2", cyan, 0.6f, 0f, cyan * 2f), new MatDef("Dem_Eyes", cyan, 0.6f, 0f, cyan),
            new MatDef("Dem_Bone", C(0xcfc6b6), 0.4f, 0f, Color.black), new MatDef("Dem_Chain", C(0x3a3540), 0.6f, 0.85f, Color.black),
            new MatDef("Dem_Trim", C(0x6b5a7a), 0.6f, 0.7f, Color.black), new MatDef("Dem_Leather", C(0x221a26), 0.2f, 0f, Color.black),
        };
        list.AddRange(extra);
        return list.ToArray();
    }

    private static Color C(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
    private static readonly Color Violet = new Color(0.55f, 0.36f, 0.96f);

    // Renkler Blender kaynagindaki (ArtSource/Enemies/*.blend) malzemelerle ayni.
    private static readonly EnemyDef[] Others =
    {
        new EnemyDef
        {
            label = "Duelist Knight", model = "Assets/_Project/Art/Models/Enemies/Duelist.fbx",
            prefab = "Assets/_Project/Prefabs/Enemies/Enemy_Duelist.prefab", glow = "Duel_Helmet",
            mats = new[]
            {
                new MatDef("Duel_Skin", C(0x8a6a58), 0.35f, 0f, Color.black), new MatDef("Duel_Cloth", C(0x1d2233), 0.12f, 0f, Color.black),
                new MatDef("Duel_Leather", C(0x3a2a1e), 0.2f, 0f, Color.black), new MatDef("Duel_Steel", C(0x6a6f78), 0.65f, 0.9f, Color.black),
                new MatDef("Duel_Dark", C(0x101114), 0.1f, 0f, Color.black), new MatDef("Duel_Trim", C(0xa07c3c), 0.6f, 0.75f, Color.black),
                new MatDef("Duel_Tabard", C(0x2a3350), 0.08f, 0f, Color.black), new MatDef("Duel_Buckler", C(0x5d6168), 0.6f, 0.85f, Color.black),
                new MatDef("Duel_Eyes", Violet, 0.5f, 0f, Violet),
            }
        },
        new EnemyDef
        {
            label = "Shield Paladin (Warden)", model = "Assets/_Project/Art/Models/Enemies/Paladin.fbx",
            prefab = "Assets/_Project/Prefabs/Enemies/Enemy_Warden.prefab", glow = "Pal_Helmet",
            mats = new[]
            {
                new MatDef("Pal_Skin", C(0x8a6a58), 0.35f, 0f, Color.black), new MatDef("Pal_Cloth", C(0x2b2622), 0.12f, 0f, Color.black),
                new MatDef("Pal_Leather", C(0x3a2a1e), 0.2f, 0f, Color.black), new MatDef("Pal_Steel", C(0x7a7e86), 0.68f, 0.9f, Color.black),
                new MatDef("Pal_Dark", C(0x101114), 0.1f, 0f, Color.black), new MatDef("Pal_Trim", C(0xb08a3e), 0.65f, 0.8f, Color.black),
                new MatDef("Pal_Tabard", C(0xc9bb98), 0.08f, 0f, Color.black), new MatDef("Pal_ShieldFace", C(0x3a3d44), 0.55f, 0.7f, Color.black),
                new MatDef("Pal_Eyes", Violet, 0.5f, 0f, Violet),
            }
        },
        new EnemyDef
        {
            label = "Bounty Marksman (Deadeye)", model = "Assets/_Project/Art/Models/Enemies/Marksman.fbx",
            prefab = "Assets/_Project/Prefabs/Enemies/Enemy_Deadeye.prefab", glow = "Mark_Mask",
            mats = new[]
            {
                new MatDef("Mark_Skin", C(0x7d5e4c), 0.35f, 0f, Color.black), new MatDef("Mark_Cloth", C(0x2e2a24), 0.12f, 0f, Color.black),
                new MatDef("Mark_Leather", C(0x4a3524), 0.25f, 0f, Color.black), new MatDef("Mark_Steel", C(0x5d6168), 0.6f, 0.85f, Color.black),
                new MatDef("Mark_Dark", C(0x141210), 0.1f, 0f, Color.black), new MatDef("Mark_Trim", C(0x8a6a3a), 0.55f, 0.7f, Color.black),
                new MatDef("Mark_Coat", C(0x3b3026), 0.08f, 0f, Color.black), new MatDef("Mark_Wood", C(0x4a3020), 0.25f, 0f, Color.black),
                new MatDef("Mark_Feather", C(0xd8cfbf), 0.1f, 0f, Color.black), new MatDef("Mark_Eyes", Violet, 0.5f, 0f, Violet),
            }
        },
    };

    private static readonly EnemyDef[] Rest =
    {
        new EnemyDef
        {
            label = "Monster Trapper", model = "Assets/_Project/Art/Models/Enemies/Trapper.fbx",
            prefab = "Assets/_Project/Prefabs/Enemies/Enemy_Trapper.prefab", glow = "Trap_Mask",
            mats = new[]
            {
                new MatDef("Trap_Skin", C(0x7d5e4c), 0.35f, 0f, Color.black), new MatDef("Trap_Cloth", C(0x2f2a22), 0.12f, 0f, Color.black),
                new MatDef("Trap_Leather", C(0x4a3524), 0.25f, 0f, Color.black), new MatDef("Trap_Steel", C(0x5d6168), 0.6f, 0.85f, Color.black),
                new MatDef("Trap_Dark", C(0x141210), 0.1f, 0f, Color.black), new MatDef("Trap_Trim", C(0x8a6a3a), 0.55f, 0.7f, Color.black),
                new MatDef("Trap_Fur", C(0x6b5a45), 0.05f, 0f, Color.black), new MatDef("Trap_Hood", C(0x3a3128), 0.1f, 0f, Color.black),
                new MatDef("Trap_Rope", C(0x9c8a62), 0.1f, 0f, Color.black), new MatDef("Trap_Horn", C(0xd8cfbf), 0.4f, 0f, Color.black),
                new MatDef("Trap_Eyes", Violet, 0.5f, 0f, Violet),
            }
        },
        new EnemyDef
        {
            label = "Chain Inquisitor (WardenLinker)", model = "Assets/_Project/Art/Models/Enemies/Inquisitor.fbx",
            prefab = "Assets/_Project/Prefabs/Enemies/Enemy_WardenLinker.prefab", glow = "Inq_Veil",
            mats = new[]
            {
                new MatDef("Inq_Skin", C(0x8a6a58), 0.35f, 0f, Color.black), new MatDef("Inq_Cloth", C(0x1c1a18), 0.12f, 0f, Color.black),
                new MatDef("Inq_Leather", C(0x3a2a1e), 0.2f, 0f, Color.black), new MatDef("Inq_Dark", C(0x101010), 0.1f, 0f, Color.black),
                new MatDef("Inq_Trim", C(0xb08a3e), 0.65f, 0.8f, Color.black), new MatDef("Inq_Robe", C(0xc9bb98), 0.1f, 0f, Color.black),
                new MatDef("Inq_Underrobe", C(0x24211d), 0.1f, 0f, Color.black), new MatDef("Inq_Sigil", C(0xb08a3e), 0.6f, 0.7f, Color.black),
                new MatDef("Inq_CenserGlow", C(0xffb347), 0.5f, 0f, new Color(1f, 0.63f, 0.19f) * 2f),
                new MatDef("Inq_Veil", C(0x1a1816), 0.1f, 0f, Color.black), new MatDef("Inq_Eyes", Violet, 0.5f, 0f, Violet),
            }
        },
        new EnemyDef { label = "Demon Warlock (Caster)", model = "Assets/_Project/Art/Models/Enemies/Warlock.fbx",
            prefab = "Assets/_Project/Prefabs/Enemies/Enemy_Caster.prefab", glow = "Warl_Mask", mats = DemonMats() },
        new EnemyDef { label = "Volatile Imp (Kamikaze)", model = "Assets/_Project/Art/Models/Enemies/Imp.fbx",
            prefab = "Assets/_Project/Prefabs/Enemies/Enemy_Kamikaze.prefab", glow = "Imp_Mask", mats = DemonMats() },
        new EnemyDef { label = "Shade Assassin", model = "Assets/_Project/Art/Models/Enemies/Shade.fbx",
            prefab = "Assets/_Project/Prefabs/Enemies/Enemy_Assassin.prefab", glow = "Shade_Mask", mats = DemonMats() },
        new EnemyDef { label = "Horned Skirmisher (Dasher)", model = "Assets/_Project/Art/Models/Enemies/Skirmisher.fbx",
            prefab = "Assets/_Project/Prefabs/Enemies/Enemy_Dasher.prefab", glow = "Skir_Mask", mats = DemonMats() },
        new EnemyDef { label = "Resonance Chanter (Resonator)", model = "Assets/_Project/Art/Models/Enemies/Chanter.fbx",
            prefab = "Assets/_Project/Prefabs/Enemies/Enemy_Resonator.prefab", glow = "Chant_Mask", mats = DemonMats() },
        new EnemyDef { label = "Buyuk Seytan (Boss)", model = "Assets/_Project/Art/Models/Enemies/GreatDemon.fbx",
            prefab = "Assets/_Project/Prefabs/Enemies/Enemy_Boss.prefab", glow = "Boss_Face", scale = 1.3f,
            mats = DemonMats(new MatDef("Boss_Scale", C(0x241c2c), 0.5f, 0.3f, Color.black), new MatDef("Boss_Loin", C(0x2a2230), 0.1f, 0f, Color.black)) },
    };

    [MenuItem("TempoBlade/2.5D/9 - Kalan Tum Dusmanlari 3D'ye Gecir")]
    private static void RunRest() => RunDefs("Kalan dusmanlar", Rest);

    [MenuItem("TempoBlade/2.5D/8 - Diger Insan Dusmanlarini 3D'ye Gecir")]
    private static void RunOthers() => RunDefs("Insan dusmanlari", Others);

    private static void RunDefs(string title, EnemyDef[] defs)
    {
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        var ready = defs.Where(d => AssetImporter.GetAtPath(d.model) is ModelImporter && AssetDatabase.LoadAssetAtPath<GameObject>(d.prefab) != null).ToList();
        if (controller == null || ready.Count == 0)
        {
            EditorUtility.DisplayDialog(title, controller == null ? $"{ControllerPath} bulunamadi." : "Model/prefab bulunamadi.", "Tamam");
            return;
        }

        string list = string.Join("\n", ready.Select(d => $"- {d.label}: {System.IO.Path.GetFileName(d.prefab)}"));
        if (!EditorUtility.DisplayDialog(title,
                "Su dusmanlara 3D model takilacak (Footman ile ayni islem):\n\n" + list + "\n\n" +
                $"- Modeller Humanoid alinir, URP malzemeleri {MaterialFolder} altina olusturulur (varsa korunur).\n" +
                "- Prefab'lara 'Visual3D' eklenir ve kaydedilir; 2D sprite oyun sirasinda gizlenir, oynanis degismez.\n\nDevam edilsin mi?",
                "Evet", "Vazgec"))
            return;

        Directory.CreateDirectory(MaterialFolder);
        foreach (var d in ready)
        {
            var mats = new Dictionary<string, Material>();
            foreach (var m in d.mats) mats[m.name] = LoadOrCreate(m);
            Attach(d.model, d.prefab, mats, controller, d.glow, d.scale > 0f ? d.scale : 1f);
        }
    }

    private static void Attach(string modelPath, string prefabPath, Dictionary<string, Material> mats,
        RuntimeAnimatorController controller, string glowObjectName, float modelScale = 1f)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importBlendShapes = false;
        importer.importAnimation = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        foreach (var kv in mats)
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
        importer.SaveAndReimport();

        var avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
        string avatarInfo = avatar == null ? "avatar YOK" : (avatar.isHuman && avatar.isValid ? "Humanoid avatar gecerli" : "avatar gecersiz");
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);

        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            var old = root.transform.Find("Visual3D");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var visualGo = new GameObject("Visual3D");
            visualGo.transform.SetParent(root.transform, false);
            var visual = visualGo.AddComponent<Iso3DVisual>();
            visual.gameplayTarget = root.transform;
            visual.hide2DSprites = true;

            var footman = (GameObject)PrefabUtility.InstantiatePrefab(model, visualGo.transform);
            footman.name = "Model";
            footman.transform.localPosition = Vector3.zero;
            footman.transform.localRotation = Quaternion.identity;
            footman.transform.localScale = Vector3.one * modelScale;
            visual.modelRoot = footman.transform;

            var animator = footman.GetComponent<Animator>() ?? footman.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var driver = visualGo.AddComponent<EnemyAnimatorDriver>();
            driver.animator = animator;
            driver.enemy = root.GetComponent<EnemyBase>();

            var glow = visualGo.AddComponent<TempoEmissionDriver>();
            glow.emissiveRenderers = footman.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name.Contains(glowObjectName)).ToArray();

            int layer = Iso3DLayer.Index;
            if (layer >= 0)
                foreach (var t in visualGo.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = layer;

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Debug.Log($"EnemyModelSetup: {System.IO.Path.GetFileName(modelPath)} -> {System.IO.Path.GetFileName(prefabPath)} ({avatarInfo}; animator: Hero.controller).");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static Material LoadOrCreate(MatDef d)
    {
        string path = $"{MaterialFolder}/{d.name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = d.name };
        mat.SetColor("_BaseColor", d.color);
        mat.SetFloat("_Smoothness", d.smooth);
        mat.SetFloat("_Metallic", d.metal);
        if (d.emission != Color.black)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", d.emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
