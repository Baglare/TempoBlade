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
        (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tbUI06") >= 0 || UI07Run);

    public static void StartUI06()
    {
        if (!UI06Capture || Unsafe() != null) { EditorApplication.Exit(5); return; }
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        EditorApplication.EnterPlaymode();
    }

    private static bool MouseCheck => UI06Capture &&
        System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tbMouse") >= 0;

    private static IEnumerator UI06Scenario()
    {
        report["schema"] = MouseCheck ? "tb.ui06.mouse/1" : "tb.ui06/1";
        Application.runInBackground = true;
        yield return UI06GameView();

        yield return Until(() => DevModeRoot.Instance != null && (MouseCheck || SaveManager.Instance != null), 20);
        var root = DevModeRoot.Instance;
        Check("ui06:saltOkunur", !DevSession.IsTest && !DevTime.SetSpeed(2, out _) && !DevTime.SetPaused(true, out _));
        SceneManager.LoadScene("Hub");
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 15);
        yield return Seconds(0.7);
        if (MouseCheck)
        {
            yield return Until(() => Player() != null && SaveManager.Instance != null, 8);
            yield return UI06Mouse(root);
            yield break;
        }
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

    /// <summary>Game View one alinir ve yerlesik Full HD boyutu secilir.</summary>
    private static IEnumerator UI06GameView()
    {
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
        yield return null;
    }

    private static IEnumerator UI06Mouse(DevModeRoot root)
    {
        // Her profili ayri editor surecinde sina. Yalitimi ayni surecte geri alma.
        bool copy = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tbMouseCopy") >= 0;
        var kind = copy ? DevProfileKind.GercekKopya : DevProfileKind.Bagimsiz;
        report["profile"] = kind.ToString();
        var controls = new System.Collections.Generic.Dictionary<string, Vector2>();
        DevGui.ObserveControl = (label, point) => controls[label] = new Vector2(point.x, Screen.height - point.y);
        var pc = Player();
        AstralSliceInputRig.Pair(pc.gameObject);
        int attacks = 0;
        pc.OnAttackStarted += _ => attacks++;
        AstralSliceInputRig.PointAtScreen(new Vector2(Screen.width, Screen.height) * 0.5f);
        AstralSliceInputRig.Tap(Key.F12, 5);
        yield return Until(() => controls.ContainsKey(kind.ToString()), 3);
        Check("fare:F12", DevModeRoot.Open && controls.ContainsKey(kind.ToString()));
        Check("fare:guvenli", DevSession.CanEnter(out string why), why);
        if (!controls.ContainsKey(kind.ToString())) yield break;
        var probe = new InputAction(type: InputActionType.PassThrough, binding: "<Mouse>/leftButton");
        int downs = 0, ups = 0;
        probe.performed += ctx =>
        {
            var mouse = (Mouse)ctx.control.device;
            if (ctx.ReadValueAsButton()) downs++; else ups++;
            Debug.Log("[UI06Mouse] " + mouse.name + " " + mouse.position.ReadValue() + " " + ctx.ReadValueAsButton());
        };
        probe.Enable();
        var controller = pc.GetComponent<PlayerController>();
        IEnumerator Click(string label)
        {
            if (!controls.TryGetValue(label, out Vector2 point)) { Check("fare:eksik:" + label, false); yield break; }
            Debug.Log("[UI06Mouse] " + label + " " + point + " / " + Screen.width + "x" + Screen.height);
            AstralSliceInputRig.PointAtScreen(point);
            AstralSliceInputRig.ClickLeft(10000);
            for (int i = 0; i < 4; i++) yield return null;
            if (label == "Silah")
            {
                AstralSliceInputRig.Hold(Key.D, true);
                for (int i = 0; i < 5; i++) yield return null;
                Check("fare:girdiKilidi", GameplayInputBlock.Blocked && !controller.HasMoveInput);
            }
            AstralSliceInputRig.ReleaseAll();
            for (int i = 0; i < 6; i++) yield return null;
        }
        Vector3 before = pc.transform.position;
        yield return Click("Karakter");
        Check("fare:kategori", controls.ContainsKey("Silah"));
        yield return Click("Silah");
        Check("fare:sekme", (int)typeof(DevCharacterCategory).GetField("tab", Hidden).GetValue(root.Get<DevCharacterCategory>()) == 1);
        Check("fare:hareket", !controller.HasMoveInput &&
            Vector2.Distance(before, pc.transform.position) < 0.1f, (pc.transform.position - before).ToString());
        yield return Click("Genel");
        var hub = SceneManager.GetActiveScene().handle;
        string fingerprint = DevFingerprint.Of(SaveManager.RealSaveDirectory);
        yield return Click(kind.ToString());
        yield return Until(() => SceneManager.GetActiveScene().handle != hub && HubManager.Instance != null, 3);
        probe.Dispose();
        Check("fare:aygit", downs >= 4 && ups >= 4, downs + "/" + ups);
        Check("fare:saldiri", attacks == 0, attacks);
        Check("fare:profil", DevSession.IsTest && DevSession.Kind == kind && SaveSandbox.DevSession && SaveManager.Instance.IsSandboxed);
        Check("fare:Hub", SceneManager.GetActiveScene().handle != hub && SceneManager.GetActiveScene().name == "Hub" && HubManager.Instance != null);
        Check("fare:iz", fingerprint == DevSession.FingerprintAtEntry && fingerprint == DevFingerprint.Of(SaveManager.RealSaveDirectory));
        DevGui.ObserveControl = null;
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
