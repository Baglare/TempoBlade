using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Blender'dan gelen kahraman modelini (Hero.fbx) oyuna takar.
/// - FBX'i Humanoid olarak ayarlar, Blender malzeme adlarini proje URP malzemelerine baglar.
/// - Player.prefab icindeki Visual3D/Model yer tutucusunu kahraman modeliyle degistirir.
/// - Tempo parlamasini (TempoEmissionDriver) boynuz ve kilic renderer'larina baglar.
/// Onay ister; yalnizca Hero.fbx ayarlarina, Hero malzemelerine ve Player.prefab'a dokunur.
/// </summary>
public static class HeroModelSetup
{
    private const string ModelPath = "Assets/_Project/Art/Models/Hero/Hero.fbx";
    private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Hero";

    private struct MatDef
    {
        public string name; public Color color; public float smooth; public float metal; public Color emission;
        public MatDef(string n, Color c, float s, float m, Color e) { name = n; color = c; smooth = s; metal = m; emission = e; }
    }

    private static readonly MatDef[] Materials =
    {
        new MatDef("Hero_Skin", new Color(0.55f, 0.46f, 0.42f), 0.35f, 0f, Color.black),
        new MatDef("Hero_Undersuit", new Color(0.09f, 0.09f, 0.11f), 0.2f, 0f, Color.black),
        new MatDef("Hero_Coat", new Color(0.14f, 0.14f, 0.16f), 0.1f, 0f, Color.black),
        new MatDef("Hero_Horn", new Color(0.24f, 0.14f, 0.40f), 0.6f, 0f, new Color(0.55f, 0.36f, 0.96f)),
        new MatDef("Hero_Blade", new Color(0.70f, 0.72f, 0.78f), 0.75f, 0.9f, new Color(0.13f, 0.83f, 0.93f)),
    };

    [MenuItem("TempoBlade/2.5D/3 - Kahraman Modelini Player'a Tak")]
    private static void Run()
    {
        var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer == null)
        {
            EditorUtility.DisplayDialog("Kahraman modeli", $"{ModelPath} bulunamadi. Once Blender'dan disa aktar.", "Tamam");
            return;
        }

        if (!EditorUtility.DisplayDialog("Kahraman modeli",
                "Su degisiklikler yapilacak:\n\n" +
                $"- {ModelPath}: Humanoid (avatar modelden), blend shape kapali, malzemeler projeye baglanir.\n" +
                $"- {MaterialFolder}: 5 URP malzemesi olusturulur (varsa korunur).\n" +
                $"- {PlayerPrefabPath}: Visual3D/Model yer tutucusu kahraman modeliyle degistirilir ve prefab kaydedilir.\n\n" +
                "Devam edilsin mi?", "Evet", "Vazgec"))
            return;

        // 1) Malzemeler
        Directory.CreateDirectory(MaterialFolder);
        var mats = new Dictionary<string, Material>();
        foreach (var d in Materials) mats[d.name] = LoadOrCreate(d);

        // 2) Ice aktarma ayarlari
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

        // 3) Player.prefab'a tak
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            var visual = root.GetComponentInChildren<Iso3DVisual>(true);
            if (visual == null)
            {
                EditorUtility.DisplayDialog("Kahraman modeli",
                    "Player.prefab'da Visual3D yok. Once '2 - Player Prefabina 3D Yer Tutucu Ekle' menusunu calistir.", "Tamam");
                return;
            }

            var old = visual.transform.Find("Model");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var hero = (GameObject)PrefabUtility.InstantiatePrefab(model, visual.transform);
            hero.name = "Model";
            hero.transform.localPosition = Vector3.zero;
            hero.transform.localRotation = Quaternion.identity;
            hero.transform.localScale = Vector3.one;

            var animator = hero.GetComponent<Animator>();
            if (animator == null) animator = hero.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            visual.modelRoot = hero.transform;

            var driver = visual.GetComponent<TempoEmissionDriver>();
            if (driver == null) driver = visual.gameObject.AddComponent<TempoEmissionDriver>();
            driver.emissiveRenderers = hero.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name.Contains("Hero_Horns") || r.name.Contains("Hero_Sword"))
                .ToArray();

            int layer = Iso3DLayer.Index;
            if (layer >= 0)
                foreach (var t in visual.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = layer;

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            Debug.Log($"HeroModelSetup: Kahraman modeli Player.prefab'a takildi ({avatarInfo}; parlayan renderer: {driver.emissiveRenderers.Length}).");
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
