using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// TempoBlade/2.5D/6 - 2.5D Arenalari Kur:
/// - ProjectSettings/TagManager: 'Arena3D' layer'i (yoksa) eklenir.
/// - SimpleArena'li oda prefab'larina Iso3DArena (Combat) eklenir ve prefab'lar kaydedilir.
/// - Acik sahnede HubManager varsa ona Iso3DArena (Hub) eklenir (Undo destekli; sahne KAYDEDILMEZ).
/// Tekrar calistirmada var olan bilesen cogaltilmaz, yalnizca kit referansi tazelenir. Onay ister.
/// Geri almak: prefab/sahnedeki Iso3DArena bilesenini silmek yeterli.
/// </summary>
public static class ArenaSetup
{
    private const string KitPath = "Assets/_Project/Art/Models/Arena/ArenaKit.fbx";
    private const string RoomFolder = "Assets/_Project/Prefabs/Rooms";

    [MenuItem("TempoBlade/2.5D/6 - 2.5D Arenalari Kur")]
    private static void Setup()
    {
        var kit = AssetDatabase.LoadAssetAtPath<GameObject>(KitPath);
        if (kit == null)
        {
            EditorUtility.DisplayDialog("Arena kurulumu", $"{KitPath} bulunamadi.", "Tamam");
            return;
        }

        var rooms = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { RoomFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go != null && go.GetComponentInChildren<SimpleArena>(true) != null) rooms.Add(path);
        }

        var hub = Object.FindAnyObjectByType<HubManager>();
        bool needLayer = LayerMask.NameToLayer(Iso3DBackgroundCamera.LayerName) < 0;

        string msg = "Su degisiklikler yapilacak:\n\n";
        if (needLayer) msg += "- ProjectSettings/TagManager: bos ilk kullanici layer'ina 'Arena3D' eklenecek.\n";
        msg += $"- {rooms.Count} oda prefab'ina Iso3DArena (savas arenasi) eklenip prefab'lar kaydedilecek:\n";
        foreach (var r in rooms) msg += $"    {System.IO.Path.GetFileName(r)}\n";
        msg += hub != null
            ? $"- Acik sahnedeki '{hub.name}' nesnesine Iso3DArena (Hub) eklenecek. Sahne kaydedilmez; kaydetmek sana kalir.\n"
            : "- Acik sahnede HubManager yok: Hub arenasi icin Hub sahnesini acip menuyu tekrar calistir.\n";
        msg += "\nDevam edilsin mi?";
        if (!EditorUtility.DisplayDialog("Arena kurulumu", msg, "Evet", "Vazgec")) return;

        if (needLayer && !AddLayer(Iso3DBackgroundCamera.LayerName))
        {
            EditorUtility.DisplayDialog("Arena kurulumu", "Bos layer bulunamadi (8-31 dolu).", "Tamam");
            return;
        }

        foreach (var path in rooms)
        {
            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var arenaHost = contents.GetComponentInChildren<SimpleArena>(true).gameObject;
                var arena = arenaHost.GetComponent<Iso3DArena>() ?? arenaHost.AddComponent<Iso3DArena>();
                arena.style = Iso3DArena.Style.Combat;
                arena.kit = kit;
                arena.seed = Mathf.Abs(path.GetHashCode()) % 1000;
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        if (hub != null)
        {
            var arena = hub.GetComponent<Iso3DArena>();
            if (arena == null) arena = Undo.AddComponent<Iso3DArena>(hub.gameObject);
            else Undo.RecordObject(arena, "Hub arenasi");
            arena.style = Iso3DArena.Style.Hub;
            arena.kit = kit;
            EditorSceneManager.MarkSceneDirty(hub.gameObject.scene);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"ArenaSetup: {rooms.Count} oda + {(hub != null ? "Hub" : "Hub yok")} hazir. Play'de arena kendiliginden kurulur.");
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
}
