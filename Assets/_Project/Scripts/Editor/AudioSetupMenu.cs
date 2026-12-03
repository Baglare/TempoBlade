#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ses katalogu kurulumu. Katalog yoksa olusturur; varsa yalniz eksik olaylari ekler (var olan klip ve degerlere dokunmaz).
/// Katman olaylari (AudioRouting.IsLayer) da eklenir: 2C onlarin kliplerini buraya koyar. Grup, oncelik, ses siniri,
/// bastirma ve katmanlarin kendisi kodda (AudioRouting). Geri alinabilir; sahne kaydetmez.
/// </summary>
public static class AudioSetupMenu
{
    private const string CatalogFolder = "Assets/_Project/Resources/Audio";
    private const string CatalogPath = CatalogFolder + "/DefaultAudioCueCatalog.asset";

    [MenuItem("TempoBlade/Audio/Ses Katalogunu Kur ya da Tamamla")]
    public static void CreateOrCompleteCatalog()
    {
        if (!AssetDatabase.IsValidFolder("Assets/_Project/Resources"))
            AssetDatabase.CreateFolder("Assets/_Project", "Resources");
        if (!AssetDatabase.IsValidFolder(CatalogFolder))
            AssetDatabase.CreateFolder("Assets/_Project/Resources", "Audio");

        AudioCueCatalogSO catalog = AssetDatabase.LoadAssetAtPath<AudioCueCatalogSO>(CatalogPath);
        bool created = catalog == null;
        if (created)
        {
            catalog = ScriptableObject.CreateInstance<AudioCueCatalogSO>();
            catalog.cues = new AudioCueDefinition[0];
            AssetDatabase.CreateAsset(catalog, CatalogPath);
            Undo.RegisterCreatedObjectUndo(catalog, "Ses katalogu");
        }

        var cues = new List<AudioCueDefinition>(catalog.cues ?? new AudioCueDefinition[0]);
        var present = new HashSet<AudioEventId>();
        foreach (AudioCueDefinition c in cues) if (c != null) present.Add(c.eventId);

        int added = 0;
        foreach (AudioEventId id in (AudioEventId[])System.Enum.GetValues(typeof(AudioEventId)))
        {
            if (id == AudioEventId.None || present.Contains(id)) continue;
            AudioRoute route = AudioRouting.IsLayer(id) ? AudioRouting.For(AudioEventId.PlayerParry) : AudioRouting.For(id);
            cues.Add(new AudioCueDefinition
            {
                eventId = id,
                clips = new AudioClip[0],
                volume = 1f,
                pitch = 1f,
                pitchRandomRange = 0.05f,
                spatialBlend = route.group == AudioGroup.Player ? 0f : 0.8f,
                maxDistance = 14f,
            });
            added++;
        }

        if (added > 0)
        {
            Undo.RecordObject(catalog, "Ses katalogunu tamamla");
            catalog.cues = cues.ToArray();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }

        Selection.activeObject = catalog;
        EditorGUIUtility.PingObject(catalog);
        Debug.Log("[AudioSetup] Ses katalogu: " + CatalogPath + (created ? " (olusturuldu)" : "") + ", eklenen olay: " + added);
    }
}
#endif
