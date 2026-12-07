using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Batchmode OLMAYAN editorde Play'in yeni gorunumle basladigini dogrular (playtest'ler batchmode'da kostugu icin bu yolu
/// gormez). Kullanim: Unity -projectPath KOPYA -executeMethod EditorPlayLookCheck.Run -tbEditorLook SONUC_DOSYASI
/// (gizli masaustunde). Play'e girer; oyuncunun yolu gibi once Hub'a, sonra Gameplay'e gecer, her birinde gorunumu yazar
/// ve editoru kapatir (0 basarili, 2 basarisiz).
/// </summary>
[InitializeOnLoad]
public static class EditorPlayLookCheck
{
    private const string Key = "tbEditorLookOut";
    private static int stage;
    private static double stageStart;
    private static readonly StringBuilder report = new StringBuilder();
    private static bool ok = true;

    static EditorPlayLookCheck()
    {
        if (string.IsNullOrEmpty(SessionState.GetString(Key, ""))) return;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    public static void Run()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-tbEditorLook");
        if (i < 0 || i + 1 >= args.Length) { EditorApplication.Exit(3); return; }
        SessionState.SetString(Key, args[i + 1]);
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainMenu.unity");
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        string output = SessionState.GetString(Key, "");
        if (string.IsNullOrEmpty(output) || !EditorApplication.isPlaying) return;
        double now = EditorApplication.timeSinceStartup;
        if (stage == 0) { stage = 1; stageStart = now; report.Append("batchmode=").Append(Application.isBatchMode).Append('\n'); return; }
        if (now - stageStart < 6.0) return;
        switch (stage)
        {
            case 1:
                report.Append("baslangicSahne=").Append(SceneManager.GetActiveScene().name).Append(" secili=").Append(AstralGameplayLook.Wanted).Append('\n');
                ok &= AstralGameplayLook.Wanted && !Application.isBatchMode;
                SceneManager.LoadScene("Hub");
                break;
            case 2:
            {
                bool modern = AstralHub.Current != null && AstralHub.Current.Modern;
                report.Append("hub sahne=").Append(SceneManager.GetActiveScene().name).Append(" acik=").Append(AstralGameplayLook.IsOpen)
                      .Append(" hubYeni=").Append(modern).Append('\n');
                ok &= AstralGameplayLook.IsOpen && modern;
                SceneManager.LoadScene("Gameplay");
                break;
            }
            case 3:
                report.Append("oyun sahne=").Append(SceneManager.GetActiveScene().name).Append(" acik=").Append(AstralGameplayLook.IsOpen)
                      .Append(" astralOda=").Append(AstralRoom.Current != null).Append('\n');
                ok &= AstralGameplayLook.IsOpen;
                File.WriteAllText(output, "ok=" + ok + "\n" + report);
                SessionState.EraseString(Key);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(ok ? 0 : 2);
                return;
        }
        stage++;
        stageStart = now;
    }
}
