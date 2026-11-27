using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Blender'dan gelen kahraman modelini (Hero.fbx, kaynak: ArtSource/Hero/hero_esik.blend) oyuna takar.
/// - FBX'i Humanoid olarak ayarlar, Blender malzeme adlarini proje URP malzemelerine baglar.
///   Malzeme renkleri asagidaki tablodan gelir ve her calistirmada tabloya esitlenir (palet tek yerden yonetilir).
/// - Player.prefab'da Visual3D/Model zaten Hero.fbx ise yerinde birakir (kilic noktalari, Animator baglantisi korunur);
///   degilse yer tutucuyu kahraman modeliyle degistirir.
/// - Tempo parlamasini (TempoEmissionDriver) yalnizca parlayan malzeme yuvalarina baglar: boynuz, kilic agzi,
///   palto/kapuson kenari, gozler. Deri, celik, kumas yuvalarina dokunulmaz.
/// - HeroPresence (kenar isigi + zemin halkasi) ekler.
/// Onay ister; yalnizca Hero.fbx ayarlarina, Hero malzemelerine ve Player.prefab'a dokunur.
/// </summary>
public static class HeroModelSetup
{
    private const string ModelPath = "Assets/_Project/Art/Models/Hero/Hero.fbx";
    private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Hero";

    /// <summary>Tempoyla renk degistiren (parlayan) malzeme adlari.</summary>
    private static readonly string[] GlowMaterials = { "Hero_Horn", "Hero_Blade", "Hero_Trim", "Hero_Eye" };

    private struct MatDef
    {
        public string name; public string hex; public float smooth; public float metal; public string emissionHex; public float emission;
        public MatDef(string n, string h, float s, float m, string e = null, float ei = 0f) { name = n; hex = h; smooth = s; metal = m; emissionHex = e; emission = ei; }
    }

    // Degerler koyu zeminden ayrissin diye orta tonlarda; sicak deri/pirinc ile soguk celik birbirini ayirir.
    private static readonly MatDef[] Materials =
    {
        new MatDef("Hero_Skin", "D9B39A", 0.4f, 0f),
        new MatDef("Hero_Undersuit", "2B2A3A", 0.25f, 0f),
        new MatDef("Hero_Coat", "4A4763", 0.2f, 0f),
        new MatDef("TB_Astar", "6B2D4F", 0.25f, 0f),
        new MatDef("TB_Deri", "7A4A2E", 0.4f, 0f),
        new MatDef("TB_Dikis", "8F89B3", 0.35f, 0f),
        new MatDef("TB_Dokuma", "35334A", 0.2f, 0f),
        new MatDef("TB_Karacelik", "6F7A92", 0.65f, 0.85f),
        new MatDef("TB_Kenar", "C3CBE0", 0.7f, 0.9f),
        new MatDef("TB_Pirinc", "D9A441", 0.65f, 0.9f),
        new MatDef("TB_Sac", "1D1A2B", 0.5f, 0f),
        new MatDef("TB_Sac_Vurgu", "4B3F78", 0.55f, 0f),
        new MatDef("TB_Obsidyen", "3B2A6E", 0.7f, 0f),
        new MatDef("TB_BicakCelik", "AEB9D1", 0.8f, 0.95f),
        new MatDef("Hero_Horn", "8B5CF6", 0.6f, 0f, "8B5CF6", 1.6f),
        new MatDef("Hero_Blade", "BFEFFA", 0.8f, 0f, "22D3EE", 1.8f),
        new MatDef("Hero_Trim", "6E63A8", 0.4f, 0f, "8B5CF6", 0.8f),
        new MatDef("Hero_Eye", "E8FBFF", 0.5f, 0f, "22D3EE", 2.5f),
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
                $"- {MaterialFolder}: {Materials.Length} URP malzemesi olusturulur; var olanlarin rengi tabloya esitlenir.\n" +
                $"- {PlayerPrefabPath}: kahraman modeli takilir (zaten takiliysa yerinde kalir), tempo parlamasi ve gorunurluk isiklari baglanir; prefab kaydedilir.\n\n" +
                "Devam edilsin mi?", "Evet", "Vazgec"))
            return;

        // 1) Malzemeler
        Directory.CreateDirectory(MaterialFolder);
        var mats = new Dictionary<string, Material>();
        foreach (var d in Materials) mats[d.name] = LoadOrCreate(d);
        AssetDatabase.SaveAssets();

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

        // 3) Player.prefab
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

            var existing = visual.transform.Find("Model");
            bool alreadyHero = existing != null && PrefabUtility.GetCorrespondingObjectFromSource(existing.gameObject) == model;
            GameObject hero;
            if (alreadyHero)
            {
                hero = existing.gameObject; // FBX yeniden ice aktarilinca kendiliginden guncellenir
            }
            else
            {
                if (existing != null) Object.DestroyImmediate(existing.gameObject);
                hero = (GameObject)PrefabUtility.InstantiatePrefab(model, visual.transform);
                hero.name = "Model";
                hero.transform.localPosition = Vector3.zero;
                hero.transform.localRotation = Quaternion.identity;
                hero.transform.localScale = Vector3.one;
            }

            var animator = hero.GetComponent<Animator>();
            if (animator == null) animator = hero.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            visual.modelRoot = hero.transform;

            var driver = visual.GetComponent<TempoEmissionDriver>();
            if (driver == null) driver = visual.gameObject.AddComponent<TempoEmissionDriver>();
            driver.emissiveRenderers = hero.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.sharedMaterials.Any(m => m != null && GlowMaterials.Any(g => m.name.StartsWith(g))))
                .ToArray();
            driver.materialNamePrefixes = GlowMaterials;
            driver.tintBaseColor = false;
            // T0'da da okunur: soluk, soguk bir isilti (eskiden neredeyse siyahti).
            driver.tier0 = new Color(0.45f, 0.62f, 0.75f) * 0.9f;

            if (visual.GetComponent<HeroPresence>() == null) visual.gameObject.AddComponent<HeroPresence>();
            if (visual.GetComponent<CombatAnimationPlayer>() == null)
                visual.gameObject.AddComponent<CombatAnimationPlayer>().animator = animator;

            int layer = Iso3DLayer.Index;
            if (layer >= 0)
                foreach (var t in visual.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = layer;

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            Debug.Log($"HeroModelSetup: Kahraman modeli Player.prefab'a takildi ({avatarInfo}; parlayan renderer: {driver.emissiveRenderers.Length}; " +
                      (alreadyHero ? "model yerinde guncellendi" : "model yeniden eklendi: 4 ve 5 numarali menuleri de calistir") + ").");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;

    private static Material LoadOrCreate(MatDef d)
    {
        string path = $"{MaterialFolder}/{d.name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool created = mat == null;
        if (created) mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = d.name };

        mat.SetColor("_BaseColor", Hex(d.hex));
        mat.SetFloat("_Smoothness", d.smooth);
        mat.SetFloat("_Metallic", d.metal);
        if (d.emissionHex != null)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Hex(d.emissionHex) * d.emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
        }

        if (created) AssetDatabase.CreateAsset(mat, path);
        else EditorUtility.SetDirty(mat);
        return mat;
    }
}
