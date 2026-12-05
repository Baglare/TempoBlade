using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Oyun derlemesinden once AstralAssetRegistry'yi kurar: yeni gorunumun yol ile yukledigi butun varliklar (AstralAssets.RequiredPaths
/// ve arena prefab'lari) Resources'a baglanir. Eksik varlik derlemeyi durdurur.
/// </summary>
public sealed class AstralAssetRegistryBuilder : IPreprocessBuildWithReport
{
    public const string AssetPath = "Assets/_Project/Resources/AstralAssetRegistry.asset";
    public int callbackOrder => -100;

    public void OnPreprocessBuild(BuildReport report)
    {
        List<string> missing = Build();
        if (missing.Count > 0) throw new BuildFailedException("Astral kaydi eksik: " + string.Join(", ", missing));
    }

    [MenuItem("TempoBlade/Astral/Derleme kaydini kur")]
    private static void Menu()
    {
        List<string> missing = Build();
        Debug.Log("[Astral] Derleme kaydi kuruldu" + (missing.Count > 0 ? ", eksik: " + string.Join(", ", missing) : "."));
    }

    public static List<string> Build()
    {
        var paths = new List<string>(AstralAssets.RequiredPaths);
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { AstralRoom.ArenaPrefabFolder.TrimEnd('/') }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetDirectoryName(p).Replace('\\', '/') + "/" == AstralRoom.ArenaPrefabFolder) paths.Add(p);
        }
        var reg = AssetDatabase.LoadAssetAtPath<AstralAssetRegistry>(AssetPath);
        if (reg == null)
        {
            reg = ScriptableObject.CreateInstance<AstralAssetRegistry>();
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            AssetDatabase.CreateAsset(reg, AssetPath);
        }
        var missing = new List<string>();
        reg.entries.Clear();
        foreach (string p in paths)
        {
            Object o = AssetDatabase.LoadMainAssetAtPath(p);
            if (o == null) { missing.Add(p); continue; }
            reg.entries.Add(new AstralAssetRegistry.Entry { path = p, asset = o });
        }
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
        return missing;
    }
}
