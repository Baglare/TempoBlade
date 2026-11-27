#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Ayar asset'lerini tek seferde kurar (var olanlara dokunmaz): DevTuning, CombatRules, GameFeel, HeroFormTuning,
/// InputActionsHolder (PlayerInputActions'a baglanir). Hepsi Assets/_Project/Resources altinda.
/// Asset'ler yokken oyun kod varsayilanlariyla calisir; kurulum yalniz duzenlenebilir hale getirir.
/// </summary>
public static class SettingsSetupMenu
{
    private const string Folder = "Assets/_Project/Resources";
    private const string ActionsPath = "Assets/_Project/PlayerInputActions.inputactions";

    [MenuItem("TempoBlade/Kurulum/Ayar Asset'lerini Kur")]
    public static void CreateAllWithDialog()
    {
        if (!EditorUtility.DisplayDialog("Ayar asset'leri",
                "Resources altında eksik ayar asset'leri oluşturulacak (DevTuning, CombatRules, GameFeel, HeroFormTuning, InputActionsHolder). " +
                "Var olanlara dokunulmaz. Devam edilsin mi?", "Kur", "Vazgeç"))
            return;
        int created = CreateAll();
        Debug.Log($"<color=green>[SettingsSetup] {created} asset olusturuldu.</color>");
    }

    /// <summary>Eksikleri olusturur, olusturulan sayisini dondurur.</summary>
    public static int CreateAll()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/_Project", "Resources");

        Undo.SetCurrentGroupName("Ayar asset'leri");
        int group = Undo.GetCurrentGroup();
        int n = 0;
        n += Ensure<DevTuningSO>(DevTuningSO.ResourcePath) ? 1 : 0;
        n += Ensure<CombatRulesSO>(CombatRulesSO.ResourcePath) ? 1 : 0;
        n += Ensure<GameFeelSO>(GameFeelSO.ResourcePath) ? 1 : 0;
        n += Ensure<HeroFormTuningSO>(HeroFormTuningSO.ResourcePath) ? 1 : 0;
        if (Ensure<InputActionsHolder>(InputActionsHolder.ResourcePath)) n++;

        var holder = AssetDatabase.LoadAssetAtPath<InputActionsHolder>($"{Folder}/{InputActionsHolder.ResourcePath}.asset");
        if (holder != null && holder.actions == null)
        {
            Undo.RecordObject(holder, "Eylem dosyasi bagla");
            holder.actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
            EditorUtility.SetDirty(holder);
        }

        Undo.CollapseUndoOperations(group);
        AssetDatabase.SaveAssets();
        return n;
    }

    private static bool Ensure<T>(string name) where T : ScriptableObject
    {
        string path = $"{Folder}/{name}.asset";
        if (AssetDatabase.LoadAssetAtPath<T>(path) != null) return false;
        var asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        Undo.RegisterCreatedObjectUndo(asset, "Ayar asset'i");
        return true;
    }
}
#endif
