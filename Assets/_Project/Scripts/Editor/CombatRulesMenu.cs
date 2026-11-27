#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Genel savas kurallari asset'ini olusturur veya secer (Docs/design/savas-kurallari.md). Ustune yazmaz.</summary>
public static class CombatRulesMenu
{
    private const string AssetPath = "Assets/_Project/Resources/" + CombatRulesSO.ResourcePath + ".asset";

    [MenuItem("TempoBlade/Hissiyat/Ayar Asset'ini Olustur veya Sec")]
    private static void CreateOrSelectFeel() => CreateOrSelectAsset<GameFeelSO>("Assets/_Project/Resources/" + GameFeelSO.ResourcePath + ".asset", "Hissiyat");

    private static void CreateOrSelectAsset<T>(string path, string title) where T : ScriptableObject
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null)
        {
            Selection.activeObject = existing;
            EditorGUIUtility.PingObject(existing);
            return;
        }
        if (!EditorUtility.DisplayDialog(title, $"{path} oluşturulacak (kod varsayılanlarıyla). Devam edilsin mi?", "Oluştur", "Vazgeç"))
            return;
        if (!AssetDatabase.IsValidFolder("Assets/_Project/Resources"))
            AssetDatabase.CreateFolder("Assets/_Project", "Resources");
        var asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        Undo.RegisterCreatedObjectUndo(asset, title + " asset'i");
        AssetDatabase.SaveAssets();
        Selection.activeObject = asset;
        EditorGUIUtility.PingObject(asset);
    }

    [MenuItem("TempoBlade/Savas Kurallari/Ayar Asset'ini Olustur veya Sec")]
    private static void CreateOrSelect()
    {
        var existing = AssetDatabase.LoadAssetAtPath<CombatRulesSO>(AssetPath);
        if (existing != null)
        {
            Selection.activeObject = existing;
            EditorGUIUtility.PingObject(existing);
            return;
        }

        if (!EditorUtility.DisplayDialog("Savaş kuralları",
                $"{AssetPath} oluşturulacak (kod varsayılanlarıyla). Devam edilsin mi?", "Oluştur", "Vazgeç"))
            return;

        if (!AssetDatabase.IsValidFolder("Assets/_Project/Resources"))
            AssetDatabase.CreateFolder("Assets/_Project", "Resources");

        var asset = ScriptableObject.CreateInstance<CombatRulesSO>();
        AssetDatabase.CreateAsset(asset, AssetPath);
        Undo.RegisterCreatedObjectUndo(asset, "Savas kurallari asset'i");
        AssetDatabase.SaveAssets();
        Selection.activeObject = asset;
        EditorGUIUtility.PingObject(asset);
    }
}
#endif
