#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// TempoBlade/2.5D/8 - Portal ve Hub Yapilarini Bagla (Docs/design/varliklar-2-5d.md):
/// - ArtSource/Props/props_builder.py ile uretilen FBX'ler icin URP malzemeleri (Art/Materials/Props, TB_* adlariyla) kurar.
/// - Door.prefab (odul kapisi) ve ExitPortal.prefab'a "Visual3D" (Iso3DVisual + model + PropAnimator + isik) ekler, prefab'lari kaydeder.
/// - Acik sahnede Hub varsa StartPortal, GoToMainMenuPortal, Blacksmith, UpgradeTable nesnelerine ayni kurulumu ekler
///   (Undo destekli; sahne KAYDEDILMEZ, kaydetmek sana kalir).
/// Tekrar calistirmada eski Visual3D silinip yeniden kurulur. Onay ister.
/// Geri almak: ilgili nesnedeki Visual3D cocugunu silmek (2D sprite geri gelir).
/// </summary>
public static class PropModelSetup
{
    private const string ModelFolder = "Assets/_Project/Art/Models/Props";
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Props";

    // (renk, metalik, puruzsuzluk, isik rengi, isik siddeti)
    private static readonly Dictionary<string, (string color, float metal, float smooth, string emit, float intensity)> Palette =
        new Dictionary<string, (string, float, float, string, float)>
        {
            ["TB_Stone"] = ("1B1B21", 0f, 0.15f, null, 0f),
            ["TB_StoneDark"] = ("0F0F13", 0f, 0.1f, null, 0f),
            ["TB_Graphite"] = ("292929", 0.2f, 0.3f, null, 0f),
            ["TB_Iron"] = ("3A3D44", 0.85f, 0.55f, null, 0f),
            ["TB_Gold"] = ("B8963E", 0.9f, 0.65f, null, 0f),
            ["TB_Wood"] = ("3B2A22", 0f, 0.2f, null, 0f),
            ["TB_Cloth"] = ("2A1B47", 0f, 0.1f, null, 0f),
            ["TB_Leather"] = ("2B211C", 0f, 0.25f, null, 0f),
            ["TB_Silver"] = ("C9CED6", 0.9f, 0.7f, null, 0f),
            ["TB_GlowViolet"] = ("8B5CF6", 0f, 0.6f, "8B5CF6", 2.6f),
            ["TB_GlowCyan"] = ("22D3EE", 0f, 0.6f, "22D3EE", 2.6f),
            ["TB_GlowCrimson"] = ("EF4444", 0f, 0.6f, "EF4444", 2.4f),
            ["TB_GlowEmber"] = ("FF6A2A", 0f, 0.5f, "FF6A2A", 3.0f),
            ["TB_GlowDim"] = ("5F7C8A", 0f, 0.5f, "6FA8B8", 0.8f),
        };

    private struct Target
    {
        public string model;      // FBX adi
        public string lightColor; // bos ise isik yok
        public float lightIntensity, lightRange, lightHeight;
        public bool hideAllSprites;
        public string[] spritesToHide; // hideAllSprites false ise yalniz bunlar
    }

    private static readonly Dictionary<string, Target> PrefabTargets = new Dictionary<string, Target>
    {
        ["Assets/_Project/Prefabs/Rooms/Door.prefab"] = new Target
        {
            model = "Door_Reward", lightColor = "8B5CF6", lightIntensity = 1.2f, lightRange = 3.5f, lightHeight = 1.3f,
            hideAllSprites = false, spritesToHide = new[] { "DoorSprite" } // odul ve kilit ikonlari gorunur kalir
        },
        ["Assets/_Project/Prefabs/ExitPortal.prefab"] = new Target
        {
            model = "Portal_Exit", lightColor = "22D3EE", lightIntensity = 2f, lightRange = 5f, lightHeight = 1.4f, hideAllSprites = true
        },
    };

    private static readonly Dictionary<string, Target> HubTargets = new Dictionary<string, Target>
    {
        ["StartPortal"] = new Target { model = "Portal_Run", lightColor = "8B5CF6", lightIntensity = 2.5f, lightRange = 6f, lightHeight = 1.6f, hideAllSprites = true },
        ["GoToMainMenuPortal"] = new Target { model = "Portal_Menu", lightColor = "6FA8B8", lightIntensity = 1.2f, lightRange = 4f, lightHeight = 1.4f, hideAllSprites = true },
        ["Blacksmith"] = new Target { model = "Blacksmith", lightColor = "FF6A2A", lightIntensity = 2.2f, lightRange = 5f, lightHeight = 1.0f, hideAllSprites = true },
        ["UpgradeTable"] = new Target { model = "Shop", lightColor = "22D3EE", lightIntensity = 1.4f, lightRange = 4.5f, lightHeight = 1.8f, hideAllSprites = true },
    };

    [MenuItem("TempoBlade/2.5D/8 - Portal ve Hub Yapilarini Bagla")]
    private static void Setup()
    {
        var missing = PrefabTargets.Values.Concat(HubTargets.Values).Select(t => t.model).Distinct()
            .Where(m => AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelFolder}/{m}.fbx") == null).ToList();
        if (missing.Count > 0)
        {
            EditorUtility.DisplayDialog("Yapı modelleri", "Eksik FBX: " + string.Join(", ", missing) +
                "\nÖnce ArtSource/Props/props_builder.py ile üret (Blender arka planda).", "Tamam");
            return;
        }

        var hubObjects = HubTargets.Keys.Select(GameObject.Find).Where(g => g != null).ToList();
        string msg = "Şu değişiklikler yapılacak:\n\n" +
                     $"- {MaterialFolder}: TB_* URP malzemeleri kurulur/güncellenir.\n" +
                     "- Door.prefab ve ExitPortal.prefab: 'Visual3D' (3D model, ışık, canlandırma) eklenir ve prefab'lar kaydedilir.\n" +
                     (hubObjects.Count > 0
                         ? $"- Açık sahnedeki {hubObjects.Count} hub nesnesine Visual3D eklenir (sahne kaydedilmez).\n"
                         : "- Açık sahnede hub nesnesi yok: hub yapıları için Hub sahnesini açıp menüyü tekrar çalıştır.\n") +
                     "\nDevam edilsin mi?";
        if (!EditorUtility.DisplayDialog("Portal ve hub yapıları", msg, "Evet", "Vazgeç")) return;

        var materials = EnsureMaterials();

        foreach (var kv in PrefabTargets)
        {
            var root = PrefabUtility.LoadPrefabContents(kv.Key);
            try
            {
                Attach(root, kv.Value, materials, false);
                PrefabUtility.SaveAsPrefabAsset(root, kv.Key);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        foreach (GameObject go in hubObjects)
        {
            Attach(go, HubTargets[go.name], materials, true);
            EditorSceneManager.MarkSceneDirty(go.scene);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"<color=green>[PropModelSetup] 2 prefab ve {hubObjects.Count} hub nesnesine 2.5D yapı bağlandı.</color>");
    }

    private static Dictionary<string, Material> EnsureMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
        {
            string parent = Path.GetDirectoryName(MaterialFolder).Replace("\\", "/");
            AssetDatabase.CreateFolder(parent, Path.GetFileName(MaterialFolder));
        }

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        var result = new Dictionary<string, Material>();
        foreach (var kv in Palette)
        {
            string path = $"{MaterialFolder}/{kv.Key}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(lit) { name = kv.Key };
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                Undo.RecordObject(m, "Yapi malzemesi");
            }

            var (color, metal, smooth, emit, intensity) = kv.Value;
            Color c = Hex(color);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            if (emit != null)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetColor("_EmissionColor", Hex(emit) * intensity);
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(m);
            result[kv.Key] = m;
        }
        return result;
    }

    private static void Attach(GameObject root, Target target, Dictionary<string, Material> materials, bool undo)
    {
        var old = root.transform.Find("Visual3D");
        if (old != null)
        {
            if (undo) Undo.DestroyObjectImmediate(old.gameObject);
            else Object.DestroyImmediate(old.gameObject);
        }

        var visualGo = new GameObject("Visual3D");
        if (undo) Undo.RegisterCreatedObjectUndo(visualGo, "2.5D yapi");
        visualGo.transform.SetParent(root.transform, false);
        var visual = visualGo.AddComponent<Iso3DVisual>();
        visual.gameplayTarget = root.transform;
        visual.hide2DSprites = target.hideAllSprites;
        visual.turnSpeed = 0f;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelFolder}/{target.model}.fbx");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, visualGo.transform);
        model.name = "Model";
        model.transform.localPosition = Vector3.zero;
        // Duran yapilarda Iso3DVisual yonu guncellemez; on yuzu kameraya cevir.
        model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        model.transform.localScale = Vector3.one;
        visual.modelRoot = model.transform;

        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string key = mats[i].name.Replace(" (Instance)", "");
                if (materials.TryGetValue(key, out Material m)) mats[i] = m;
            }
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        if (!string.IsNullOrEmpty(target.lightColor))
        {
            var lightGo = new GameObject("Glow Light");
            lightGo.transform.SetParent(model.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, target.lightHeight, 0.6f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Hex(target.lightColor);
            light.intensity = target.lightIntensity;
            light.range = target.lightRange;
            light.shadows = LightShadows.None;
            if (Iso3DLayer.Index >= 0) light.cullingMask = 1 << Iso3DLayer.Index; // yalniz 3D katmani aydinlatir
        }

        visualGo.AddComponent<PropAnimator>();

        if (!target.hideAllSprites && target.spritesToHide != null)
        {
            foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (!target.spritesToHide.Contains(sr.gameObject.name)) continue;
                if (undo) Undo.RecordObject(sr, "2.5D yapi");
                sr.enabled = false;
            }
        }

        int layer = Iso3DLayer.Index;
        if (layer >= 0)
            foreach (var t in visualGo.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = layer;
    }

    private static Color Hex(string h)
    {
        ColorUtility.TryParseHtmlString("#" + h, out Color c);
        return c;
    }
}
#endif
