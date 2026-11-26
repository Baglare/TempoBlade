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

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importBlendShapes = false;
        importer.importAnimation = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        foreach (var kv in mats)
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
        importer.SaveAndReimport();

        var avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
        string avatarInfo = avatar == null ? "avatar YOK" : (avatar.isHuman && avatar.isValid ? "Humanoid avatar gecerli" : "avatar gecersiz");
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);

        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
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
            footman.transform.localScale = Vector3.one;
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
                .Where(r => r.name.Contains("Foot_Helmet")).ToArray();

            int layer = Iso3DLayer.Index;
            if (layer >= 0)
                foreach (var t in visualGo.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = layer;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log($"EnemyModelSetup: Footman Enemy_Melee.prefab'a takildi ({avatarInfo}; animator: Hero.controller).");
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
