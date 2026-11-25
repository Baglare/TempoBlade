using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor acilisinda bos sahne kaldiysa MainMenu'yu acar ve Play Mode'u her zaman
/// Build Settings'teki ilk sahneden (MainMenu) baslatir. Sahne kaydetmez; menuden kapatilabilir.
/// </summary>
[InitializeOnLoad]
public static class StartSceneBootstrap
{
    private const string MainMenuPath = "Assets/_Project/Scenes/MainMenu.unity";
    private const string PlayFromStartPref = "TempoBlade.PlayFromMainMenu";
    private const string MenuPath = "TempoBlade/Play From MainMenu";

    static StartSceneBootstrap()
    {
        EditorApplication.delayCall += OnEditorReady;
    }

    private static bool PlayFromStart
    {
        get => EditorPrefs.GetBool(PlayFromStartPref, true);
        set => EditorPrefs.SetBool(PlayFromStartPref, value);
    }

    private static void OnEditorReady()
    {
        ApplyPlayModeStartScene();

        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        Scene active = SceneManager.GetActiveScene();
        bool isUntitledEmpty = string.IsNullOrEmpty(active.path) && !active.isDirty && SceneManager.sceneCount == 1;
        if (isUntitledEmpty && AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuPath) != null)
            EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Single);
    }

    private static void ApplyPlayModeStartScene()
    {
        EditorSceneManager.playModeStartScene = PlayFromStart
            ? AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuPath)
            : null;
    }

    [MenuItem(MenuPath)]
    private static void TogglePlayFromStart()
    {
        PlayFromStart = !PlayFromStart;
        ApplyPlayModeStartScene();
    }

    [MenuItem(MenuPath, true)]
    private static bool TogglePlayFromStartValidate()
    {
        Menu.SetChecked(MenuPath, PlayFromStart);
        return true;
    }
}
