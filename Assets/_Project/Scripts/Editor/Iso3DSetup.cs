using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 2.5D (A yolu) kurulum araclari.
/// 1) Proje ayarlari: "Visual3D" layer'i ve 3D (Universal) renderer'i ekler. Onay ister, baska ayara dokunmaz.
/// 2) Sahne: 3D kamera, 3D isik ve kahramana yer tutucu 3D figur ekler. Undo destekli, tekrarlanabilir, sahneyi kaydetmez.
/// </summary>
public static class Iso3DSetup
{
    private const string RendererPath = "Assets/Settings/UniversalRenderer3D.asset";
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Iso3D";
    private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";
    private const string VisualName = "Visual3D";

    // ------------------------------------------------------------------ 1) proje ayarlari

    [MenuItem("TempoBlade/2.5D/1 - Proje Ayarlarini Hazirla")]
    private static void PrepareProject()
    {
        var pipeline = FindPipelineAsset();
        if (pipeline == null)
        {
            EditorUtility.DisplayDialog("2.5D kurulum", "URP Pipeline Asset bulunamadi.", "Tamam");
            return;
        }

        bool needLayer = Iso3DLayer.Index < 0;
        bool needRenderer = FindRenderer3DIndex(pipeline) < 0;
        if (!needLayer && !needRenderer)
        {
            EditorUtility.DisplayDialog("2.5D kurulum", "Proje zaten hazir: 'Visual3D' layer'i ve 3D renderer mevcut.", "Tamam");
            return;
        }

        string msg = "Su degisiklikler yapilacak:\n\n";
        if (needLayer) msg += "- ProjectSettings/TagManager: bos ilk kullanici layer'ina 'Visual3D' eklenecek.\n";
        if (needRenderer)
            msg += $"- {RendererPath} olusturulacak (Universal Renderer) ve '{pipeline.name}' renderer listesine eklenecek.\n" +
                   "  Varsayilan renderer (2D) DEGISMEZ.\n";
        msg += "\nDevam edilsin mi?";
        if (!EditorUtility.DisplayDialog("2.5D kurulum", msg, "Evet", "Vazgec")) return;

        if (needLayer && !AddLayer(Iso3DLayer.Name))
        {
            EditorUtility.DisplayDialog("2.5D kurulum", "Bos layer bulunamadi (8-31 dolu).", "Tamam");
            return;
        }

        if (needRenderer) AddRenderer3D(pipeline);
        AssetDatabase.SaveAssets();
        Debug.Log("Iso3DSetup: Proje ayarlari hazir. Simdi Gameplay sahnesinde '2 - Player Prefabina 3D Yer Tutucu Ekle' menusunu calistir.");
    }

    private static UniversalRenderPipelineAsset FindPipelineAsset()
    {
        if (QualitySettings.renderPipeline is UniversalRenderPipelineAsset q) return q;
        if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset g) return g;
        return AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/UniversalRP.asset");
    }

    private static int FindRenderer3DIndex(UniversalRenderPipelineAsset pipeline)
    {
        var so = new SerializedObject(pipeline);
        var list = so.FindProperty("m_RendererDataList");
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).objectReferenceValue is UniversalRendererData) return i;
        return -1;
    }

    private static void AddRenderer3D(UniversalRenderPipelineAsset pipeline)
    {
        var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(data, RendererPath);
        }

        var so = new SerializedObject(pipeline);
        var list = so.FindProperty("m_RendererDataList");
        list.arraySize++;
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = data;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(pipeline);
    }

    private static bool AddLayer(string name)
    {
        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tagManager.FindProperty("layers");
        for (int i = 8; i < layers.arraySize; i++)
        {
            var p = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(p.stringValue))
            {
                p.stringValue = name;
                tagManager.ApplyModifiedProperties();
                return true;
            }
        }
        return false;
    }

    // ------------------------------------------------------------------ 2) sahne

    [MenuItem("TempoBlade/2.5D/2 - Player Prefabina 3D Yer Tutucu Ekle")]
    private static void SetupScene()
    {
        int layer = Iso3DLayer.Index;
        var pipeline = FindPipelineAsset();
        int rendererIndex = pipeline != null ? FindRenderer3DIndex(pipeline) : -1;
        if (layer < 0 || rendererIndex < 0)
        {
            EditorUtility.DisplayDialog("2.5D kurulum", "Once '1 - Proje Ayarlarini Hazirla' menusunu calistir.", "Tamam");
            return;
        }

        // Kamera ve isik artik Play'de Iso3DCamera.EnsureExists ile kendiliginden kuruluyor; sahneye bir sey eklenmez.
        // Oyuncu sahnede degil, PlayerSpawnPoint tarafindan Player.prefab'dan olusturuluyor: yer tutucu prefab'a girer.
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (prefab == null)
        {
            EditorUtility.DisplayDialog("2.5D kurulum", $"{PlayerPrefabPath} bulunamadi.", "Tamam");
            return;
        }

        if (prefab.transform.Find(VisualName) != null)
        {
            EditorUtility.DisplayDialog("2.5D kurulum", "Player.prefab'da zaten bir 'Visual3D' var; bir sey eklenmedi.", "Tamam");
            return;
        }

        if (!EditorUtility.DisplayDialog("2.5D kurulum",
                $"{PlayerPrefabPath} icine 'Visual3D' adli yer tutucu 3D figur eklenecek ve prefab kaydedilecek.\n" +
                $"Malzemeler {MaterialFolder} altina olusturulacak.\n\nGeri almak icin prefab'dan 'Visual3D' nesnesini silmen yeterli.\n\nDevam edilsin mi?",
                "Evet", "Vazgec"))
            return;

        var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            BuildPlaceholder(root.transform, layer, false);
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        Debug.Log("Iso3DSetup: Player.prefab'a 3D yer tutucu eklendi. Play'e basinca 3D kamera ve isik kendiliginden kurulur.");
    }

    private static void BuildPlaceholder(Transform player, int layer, bool useUndo)
    {
        Directory.CreateDirectory(MaterialFolder);
        var body = LoadOrCreateMaterial("Iso3D_Body", new Color(0.16f, 0.16f, 0.16f), false);
        var skin = LoadOrCreateMaterial("Iso3D_Skin", new Color(0.35f, 0.33f, 0.32f), false);
        var glow = LoadOrCreateMaterial("Iso3D_Glow", new Color(0.13f, 0.83f, 0.93f), true);

        var root = new GameObject(VisualName);
        if (useUndo) Undo.RegisterCreatedObjectUndo(root, "Yer tutucu");
        root.transform.SetParent(player, false);
        var model = new GameObject("Model").transform;
        model.SetParent(root.transform, false);

        // Boyutlar: toplam ~1.8 birim (oyuncu 1.8 m)
        Part(PrimitiveType.Capsule, "Body", model, new Vector3(0f, 0.7f, 0f), Vector3.zero, new Vector3(0.55f, 0.7f, 0.45f), body);
        Part(PrimitiveType.Cylinder, "CoatHem", model, new Vector3(0f, 0.35f, -0.02f), Vector3.zero, new Vector3(0.7f, 0.35f, 0.6f), body);
        Part(PrimitiveType.Sphere, "Head", model, new Vector3(0f, 1.55f, 0f), Vector3.zero, Vector3.one * 0.42f, skin);
        var hornL = Part(PrimitiveType.Capsule, "HornL", model, new Vector3(-0.13f, 1.8f, -0.02f), new Vector3(0f, 0f, 25f), new Vector3(0.07f, 0.16f, 0.07f), glow);
        var hornR = Part(PrimitiveType.Capsule, "HornR", model, new Vector3(0.13f, 1.8f, -0.02f), new Vector3(0f, 0f, -25f), new Vector3(0.07f, 0.16f, 0.07f), glow);
        var sword = Part(PrimitiveType.Cube, "Sword", model, new Vector3(0.42f, 0.8f, 0.35f), new Vector3(60f, 0f, 0f), new Vector3(0.05f, 1.1f, 0.12f), glow);

        var visual = root.AddComponent<Iso3DVisual>();
        visual.gameplayTarget = player;
        visual.modelRoot = model;

        var driver = root.AddComponent<TempoEmissionDriver>();
        driver.emissiveRenderers = new Renderer[]
        {
            hornL.GetComponent<Renderer>(), hornR.GetComponent<Renderer>(), sword.GetComponent<Renderer>()
        };

        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = layer;
    }

    private static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static Material LoadOrCreateMaterial(string name, Color color, bool emissive)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        mat = new Material(shader) { name = name };
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", 0.25f);
        if (emissive)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 2f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
