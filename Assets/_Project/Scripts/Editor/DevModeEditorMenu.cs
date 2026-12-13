using UnityEditor;

/// <summary>
/// Developer Mode editor girisleri (TempoBlade/Developer Mode). Hicbiri sahne ya da asset kaydetmez; yalniz Play'i
/// istenen test oturumuyla baslatir. "Normal oyuna donus" Play'den cikip yeniden girer (DevSession.ReturnToNormal).
/// </summary>
[InitializeOnLoad]
public static class DevModeEditorMenu
{
    static DevModeEditorMenu()
    {
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    private static void OnPlayMode(PlayModeStateChange change)
    {
        // Normal oyuna donus: Play bitti, istenmisse normal oturumla yeniden girilir.
        if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(DevModeEditorKeys.Reenter, false))
        {
            SessionState.EraseBool(DevModeEditorKeys.Reenter);
            EditorApplication.delayCall += EditorApplication.EnterPlaymode;
        }
    }

    [MenuItem("TempoBlade/Developer Mode/Play: bağımsız test profiliyle", false, 300)]
    private static void PlayIndependent() => Play("bagimsiz");

    [MenuItem("TempoBlade/Developer Mode/Play: gerçek kaydın geçici kopyasıyla", false, 301)]
    private static void PlayCopy() => Play("kopya");

    [MenuItem("TempoBlade/Developer Mode/Asset Lab sahnesi (bağımsız profil)", false, 320)]
    private static void PlayAssetLab()
    {
        SessionState.SetBool(DevModeEditorKeys.AssetLab, true);
        Play("bagimsiz");
    }

    [MenuItem("TempoBlade/Developer Mode/Play: bağımsız test profiliyle", true)]
    [MenuItem("TempoBlade/Developer Mode/Play: gerçek kaydın geçici kopyasıyla", true)]
    [MenuItem("TempoBlade/Developer Mode/Asset Lab sahnesi (bağımsız profil)", true)]
    private static bool CanPlay() => !EditorApplication.isPlayingOrWillChangePlaymode;

    private static void Play(string mode)
    {
        SessionState.SetString(DevModeEditorKeys.StartMode, mode);
        EditorApplication.EnterPlaymode();
    }
}
