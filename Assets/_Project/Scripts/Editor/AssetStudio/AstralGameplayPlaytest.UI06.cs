using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public static partial class AstralGameplayPlaytest
{
    // IMGUI, kamera RenderTexture'inda yok. Yalniz izole kopyada Game View son karesini al.
    private static bool UI06Capture => !Application.isBatchMode &&
        System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tbUI06") >= 0;

    public static void StartUI06()
    {
        if (!UI06Capture || Unsafe() != null) { EditorApplication.Exit(5); return; }
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        EditorApplication.EnterPlaymode();
    }

    private static IEnumerator UI06Scenario()
    {
        report["schema"] = "tb.ui06/1";
        Application.runInBackground = true;
        var view = EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
        view.maximized = true;
        view.Focus();
        // Yerlesik Full HD secenegi varsa onu kullan. Proje ayarlari veya ozel boyut olusturulmaz.
        var sizes = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizes");
        var instance = sizes?.BaseType.GetProperty("instance")?.GetValue(null);
        var group = sizes?.GetProperty("currentGroup")?.GetValue(instance);
        var names = group?.GetType().GetMethod("GetDisplayTexts")?.Invoke(group, null) as string[];
        int hd = names == null ? -1 : System.Array.FindIndex(names, n => n.Contains("1920x1080"));
        if (hd >= 0) view.GetType().GetProperty("selectedSizeIndex", Hidden | System.Reflection.BindingFlags.Public)?.SetValue(view, hd);

        yield return Until(() => DevModeRoot.Instance != null && SaveManager.Instance != null, 20);
        var root = DevModeRoot.Instance;
        Check("ui06:saltOkunur", !DevSession.IsTest && !DevTime.SetSpeed(2, out _) && !DevTime.SetPaused(true, out _));
        SceneManager.LoadScene("Hub");
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 15);
        yield return Seconds(0.7);
        bool entered = DevSession.EnterTest(DevProfileKind.Bagimsiz, out string reason);
        Check("ui06:bagimsiz", entered && DevSession.IsTest && SaveSandbox.DevSession, reason);
        if (!entered) yield break;
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 15);
        yield return Seconds(0.8);
        MkDevRegistryChecks();
        AstralSliceInputRig.Tap(Key.F12);
        yield return Until(() => DevModeRoot.Open, 2);
        Check("ui06:F12", DevModeRoot.Open);
        root.SetOpen(true);
        Check("ui06:dokuz", root.Categories.Count == 9);
        foreach (var category in root.Categories.Concat(new DevCategory[] { root.Get<DevUIAcceptanceCategory>() }))
        {
            typeof(DevModeRoot).GetMethod("Select").MakeGenericMethod(category.GetType()).Invoke(root, null);
            yield return null;
            yield return null;
            Check("ui06:panel:" + category.Title, typeof(DevModeRoot).GetProperty("Active", Hidden).GetValue(root) == category);
        }
        root.Select<DevGeneralCategory>();
        var flags = (bool[])typeof(DevModeRoot).GetField("logCats", Hidden).GetValue(root);
        var search = typeof(DevModeRoot).GetField("logFilter", Hidden);
        var match = typeof(DevModeRoot).GetMethod("Matches", Hidden);
        var entry = DevEventLog.Entries.Last();
        bool Visible() => (bool)match.Invoke(root, new object[] { entry });
        search.SetValue(root, entry.text);
        bool found = Visible();
        flags[(int)entry.cat] = false;
        bool hidden = !Visible();
        flags[(int)entry.cat] = true;
        search.SetValue(root, entry.text + "-ui06-no-match");
        Check("ui06:filtre", found && hidden && !Visible());
        search.SetValue(root, "");
        Check("ui06:senaryolar", DevScenarios.All.Count > 0, DevScenarios.All.Count.ToString());
        yield return UI06Shot("01-genel");
        var progress = root.Get<DevProgressionCategory>();
        root.Select<DevProgressionCategory>();
        typeof(DevProgressionCategory).GetField("tab", Hidden).SetValue(progress, 3);
        typeof(DevProgressionCategory).GetField("weaponSel", Hidden).SetValue(progress, 0);
        Check("ui06:demirci", DevSmith.Weapons().Count > 0);
        yield return UI06Shot("04-ilerleme-dunya");
        root.SetOpen(false);
        yield return DevModeEnterGameplay();
        keepAlive = true;
        MkDevRegistryDummyChecks();
        Check("ui06:durdur", DevTime.SetPaused(true, out _) && Time.timeScale == 0);
        foreach (int n in new[] { 1, 10 })
        {
            int before = DevTime.StepsDone;
            bool step = DevTime.Step(n, out _);
            yield return Until(() => DevTime.StepsDone >= before + n, 4);
            Check("ui06:adim" + n, step && DevTime.StepsDone == before + n && DevTime.LastStepGameAdvance > 0);
        }
        Check("ui06:surdur", DevTime.SetPaused(false, out _));
        foreach (float rate in new[] { 0.1f, 0.5f, 1f, 2f, 0.25f })
            Check("ui06:hiz" + rate, DevTime.SetSpeed(rate, out _) && Mathf.Approximately(DevTime.Speed, rate));
        root.SetOpen(true);
        root.Select<DevCombatCategory>();
        DevHitboxView.Enabled = DevHitboxView.ShowAttackArea = DevHitboxView.ShowPlayerColliders = true;
        yield return UI06Shot("02-karakter-savas");
        Check("ui06:parametreler", DevTuning.Ledger.Rows.Count > 0, DevTuning.Ledger.Rows.Count.ToString());
        DevHitboxView.Enabled = false;
        root.Select<DevEnemiesCategory>();
        var enemies = root.Get<DevEnemiesCategory>();
        typeof(DevEnemiesCategory).GetField("tab", Hidden).SetValue(enemies, 2);
        var target = Living().FirstOrDefault(x => x is EnemyBrain && DevEnemyProbe.Moves(x)?.Count > 0) ?? Living().FirstOrDefault();
        Check("ui06:hedef", target != null);
        typeof(DevEnemiesCategory).GetField("selected", Hidden).SetValue(enemies, target);
        yield return UI06Shot("03-dusman-karsilasma");
        DevTime.SetSpeed(1, out _);
        root.Select<DevTelemetryCategory>();
        yield return Seconds(3.0);
        Check("ui06:olcum", root.Frames.Count > 0 && root.Frames.Percentile(50) <= root.Frames.Percentile(95)
            && root.Frames.Percentile(95) <= root.Frames.Percentile(99) && DevGui.F(float.NaN) == "Ölçülemedi"
            && DevPerfCounters.Read().All(x => x.ok || x.value == "Ölçülemedi"));
        yield return UI06Shot("05-telemetri");
        root.SetOpen(false);
        Check("ui06:kayit", SaveManager.Instance.IsSandboxed && SaveSandbox.Active);
        Check("ui06:parmakIzi", DevSession.VerifyRealUntouched(out string detail), detail);
        Check("senaryoBitti", true);
    }

    private static IEnumerator UI06Shot(string name)
    {
        yield return Seconds(0.35);
        bool saved = false;
        IEnumerator Capture()
        {
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            string folder = Path.Combine(AssetStudioCapture.ProjectRoot, "Docs/design/ui-06-galeri");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), shot.EncodeToPNG());
            UnityEngine.Object.Destroy(shot);
            saved = true;
        }
        DevModeRoot.Instance.StartCoroutine(Capture());
        yield return Until(() => saved, 4);
        Check("ui06:goruntu:" + name, saved, Screen.width + "x" + Screen.height);
    }
}
