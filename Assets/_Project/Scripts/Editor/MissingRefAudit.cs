using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// K53: eksik referans denetimi (yalniz okur; hicbir varligi ya da sahneyi kaydetmez). Butun prefab'lar, build
/// sahneleri ve ScriptableObject / Material varliklari taranir: Missing Script, kirik nesne referansi (Sprite, Material,
/// Mesh, AudioClip, prefab ...) ve bos SpriteRenderer / Renderer malzemesi sayilir.
/// izole kopya: isolated.py run --method MissingRefAudit.RunBatch --expect-result
/// </summary>
public static class MissingRefAudit
{
    private static void ScanObject(Object o, string where, List<object> missing, ref int props)
    {
        if (o == null) return;
        var so = new SerializedObject(o);
        SerializedProperty p = so.GetIterator();
        while (p.NextVisible(true))
        {
            if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
            props++;
            if (p.objectReferenceValue == null && p.objectReferenceEntityIdValue != EntityId.None)
                missing.Add(where + " :: " + o.GetType().Name + "." + p.propertyPath);
        }
    }

    private static void ScanGameObject(GameObject root, string where, List<object> missing, List<object> scripts, ref int props, ref int comps)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            int lost = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
            if (lost > 0) scripts.Add(where + " :: " + PathOf(t) + " (" + lost + ")");
            foreach (Component c in t.GetComponents<Component>())
            {
                if (c == null) continue;
                comps++;
                ScanObject(c, where + " :: " + PathOf(t), missing, ref props);
            }
        }
    }

    private static string PathOf(Transform t)
    {
        string s = t.name;
        for (Transform p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
        return s;
    }

    public static void RunBatch()
    {
        var missing = new List<object>();
        var scripts = new List<object>();
        var errors = new List<object>();
        int props = 0, comps = 0, prefabs = 0, assets = 0, scenes = 0;
        try
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) { errors.Add("prefab yuklenemedi: " + path); continue; }
                prefabs++;
                ScanGameObject(go, path, missing, scripts, ref props, ref comps);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/_Project" }).Concat(AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Project" })))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (o == null) { scripts.Add(path + " :: (betigi kayip alt nesne)"); continue; }
                    if (o is GameObject || o is Component) continue;
                    assets++;
                    ScanObject(o, path, missing, ref props);
                }
            }
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            {
                if (!s.enabled) continue;
                var scene = EditorSceneManager.OpenScene(s.path, OpenSceneMode.Single);
                scenes++;
                foreach (GameObject root in scene.GetRootGameObjects()) ScanGameObject(root, s.path, missing, scripts, ref props, ref comps);
            }
        }
        catch (System.Exception e) { errors.Add("istisna: " + e.Message); Debug.LogException(e); }
        var info = new Dictionary<string, object>
        {
            ["step"] = "k53-eksik-referans", ["ok"] = errors.Count == 0 && missing.Count == 0 && scripts.Count == 0,
            ["prefab"] = prefabs, ["varlik"] = assets, ["sahne"] = scenes, ["bilesen"] = comps, ["nesneReferansi"] = props,
            ["kirikReferans"] = missing, ["kayipBetik"] = scripts, ["errors"] = errors
        };
        AssetStudioCapture.Result(AssetStudioShowcase.ToJson(info, -1));
        if (Application.isBatchMode) EditorApplication.Exit(errors.Count == 0 && missing.Count == 0 && scripts.Count == 0 ? 0 : 3);
    }
}
