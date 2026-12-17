#if DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Test build'inde UI-07 kisa denetimi: "-tbDev bagimsiz -tbUI07Build KLASOR". Yalniz oyuncu build'inde ve yalniz bayrakla
/// kurulur. Ilk surec ekranlari gercek pencere oranlarinda kaydeder, F12 panelini fare aygitiyla kullanir ve "normal oyuna
/// don" dugmesine basar. Oyun kendini yeniden acinca ayni bayrak ikinci bolumu calistirir: oturum normal mi, kayit ayni mi.
/// Rapor: bolum1.txt ve bolum2.txt. bolum2.txt yoksa oyun yeniden acilmamistir.
/// </summary>
public sealed class DevReturnCheck : MonoBehaviour
{
    private const string Flag = "-tbUI07Build";
    private const string ReturnLabel = "Test oturumunu kapat ve normal oyuna dön";
    private static readonly (string id, int w, int h)[] Sizes = { ("16x9", 1920, 1080), ("21x9", 1680, 720), ("16x10", 1600, 1000), ("5x4", 1280, 1024) };

    private static string dir;
    private readonly List<string> lines = new List<string>();
    private readonly List<string> errors = new List<string>();
    private Mouse mouse;
    private Keyboard keyboard;
    private Vector2 pointer;
    private bool second, finished;
    private float started;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Application.isEditor) return;
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, Flag);
        if (i < 0 || i + 1 >= args.Length) return;
        dir = args[i + 1];
        var go = new GameObject("DevReturnCheck");
        DontDestroyOnLoad(go);
        go.AddComponent<DevReturnCheck>();
    }

    private void Awake()
    {
        started = Time.realtimeSinceStartup;
        Application.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        Application.logMessageReceived += OnLog;
        second = File.Exists(Path.Combine(dir, "donus-pid.txt"));
    }

    private void OnDestroy() => Application.logMessageReceived -= OnLog;

    private void OnLog(string msg, string stack, LogType type)
    {
        if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && errors.Count < 30) errors.Add(type + ": " + msg);
    }

    private void Update()
    {
        if (finished || Time.realtimeSinceStartup - started < 200f) return;
        Check("sure", false, "200 sn doldu");
        Write();
        Application.Quit(3);
    }

    private void Check(string name, bool ok, string detail = null) =>
        lines.Add((ok ? "GECTI " : "KALDI ") + name + (string.IsNullOrEmpty(detail) ? "" : " | " + detail));

    private void Write()
    {
        finished = true;
        var all = new List<string>(lines) { "hata=" + errors.Count };
        all.AddRange(errors);
        File.WriteAllLines(Path.Combine(dir, second ? "bolum2.txt" : "bolum1.txt"), all);
    }

    private static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    private static string Scene => SceneManager.GetActiveScene().name;

    private static IEnumerator Until(Func<bool> cond, float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!cond() && Time.realtimeSinceStartup < end) yield return null;
    }

    private static IEnumerator Real(float seconds) => Until(() => false, seconds);

    private IEnumerator Start()
    {
        yield return Until(() => DevModeRoot.Instance != null && Scene == "MainMenu", 30);
        if (second) { yield return Returned(); yield break; }
        Check("testOturumu", DevSession.IsTest && SaveSandbox.Active);
        if (!DevSession.IsTest) { Write(); Application.Quit(4); yield break; }
        lines.Add("     " + SystemInfo.graphicsDeviceName + " " + SystemInfo.graphicsDeviceType + " | " + BuildInfo.Label);
        yield return Until(() => FindAnyObjectByType<TempoMenuList>() != null, 20);
        yield return Ratios("01_anamenu");

        SceneManager.LoadScene("Hub");
        yield return Until(() => Scene == "Hub" && HubManager.Instance != null && SaveManager.Instance != null && FindAnyObjectByType<PlayerCombat>() != null, 40);
        Check("hubYalitik", SaveManager.Instance != null && SaveManager.Instance.IsSandboxed);
        if (SaveManager.Instance == null || !SaveManager.Instance.IsSandboxed) { Write(); Application.Quit(4); yield break; }
        yield return Real(1f);
        Check("profil", UIAcceptanceKit.Seed(out string seed), seed);
        yield return Resize(1920, 1080);
        foreach (int tab in new[] { 0, 2 })
        {
            UIAcceptanceKit.OpenInventory(tab);
            yield return Real(0.8f);
            yield return Look("10_envanter" + tab + "_16x9");
        }
        UIAcceptanceKit.OpenSeals(1);
        yield return Real(0.8f);
        yield return Ratios("07_perk_agaci");
        UIAcceptanceKit.CloseAll();

        Check("kosu", DevProgress.StartRunFromHub(out string run), run);
        yield return Until(() => Scene == "Gameplay" && RoomManager.Instance != null && EnemyBase.ActiveEnemies.Count > 0, 40);
        DevCharacterOps.SetInvulnerable(true, out _);
        yield return Perf();
        Check("formAcildi", DevStory.RunBigBossFlow(out string flow) && FormChoiceUI.Instance != null && FormChoiceUI.Instance.IsShowing, flow);
        yield return Real(0.8f);
        Press("BOYNUZU KIR");
        yield return Ratios("21_form");
        Check("formOnay", Press("Onayla"));
        yield return Real(0.5f);

        yield return Panel();
    }

    // ---------------------------------------------------------------- ekran

    private static IEnumerator Resize(int w, int h)
    {
        Screen.SetResolution(w, h, w == 1920 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        yield return Until(() => Screen.width == w && Screen.height == h, 4);
        yield return Real(0.6f);
    }

    private IEnumerator Ratios(string screen)
    {
        foreach ((string id, int w, int h) in Sizes)
        {
            yield return Resize(w, h);
            Check("boyut:" + screen + "_" + id, Screen.width == w && Screen.height == h, Screen.width + "x" + Screen.height);
            yield return Look(screen + "_" + id);
        }
        yield return Resize(1920, 1080);
    }

    /// <summary>Kareyi yazar; gorunen yazilardan kirpilan ya da ekran disina cikan var mi bakar (editor kabuluyle ayni olcut).</summary>
    private IEnumerator Look(string name)
    {
        yield return new WaitForEndOfFrame();
        Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
        Destroy(tex);
        var bad = new List<string>();
        int count = 0;
        foreach (TextMeshProUGUI t in FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None))
        {
            Canvas c = t.canvas;
            if (c == null || !c.rootCanvas.enabled || c.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay || !t.isActiveAndEnabled || string.IsNullOrWhiteSpace(t.text) || t.color.a < 0.05f) continue;
            if (c.rootCanvas.name.StartsWith("PromptCanvas")) continue; // dunyaya bagli Hub etiketi
            float alpha = 1f;
            foreach (CanvasGroup g in t.GetComponentsInParent<CanvasGroup>()) { alpha *= g.alpha; if (g.ignoreParentGroups) break; }
            if (alpha < 0.05f) continue;
            count++;
            if (t.isTextTruncated) bad.Add("kirpik: " + t.text);
            if (t.GetComponentInParent<RectMask2D>() != null || t.GetComponentInParent<Mask>() != null) continue;
            Vector3 a = t.transform.TransformPoint(t.textBounds.min), b = t.transform.TransformPoint(t.textBounds.max);
            if (a.x < -4f || a.y < -4f || b.x > Screen.width + 4f || b.y > Screen.height + 4f) bad.Add("disarida: " + t.text);
        }
        Check("yazi:" + name, count > 0 && bad.Count == 0, count + " yazi" + (bad.Count > 0 ? " || " + string.Join(" || ", bad.Take(6)) : ""));
    }

    private static bool Press(string label)
    {
        foreach (Button b in FindObjectsByType<Button>(FindObjectsSortMode.None))
            if (b.interactable && b.GetComponentsInChildren<TMP_Text>().Any(t => t.text != null && t.text.IndexOf(label, StringComparison.OrdinalIgnoreCase) >= 0))
            { b.onClick.Invoke(); return true; }
        return false;
    }

    /// <summary>S22: 1920x1080, dikey esitleme kapali, savas odasi, arayuz acik; 8 sn kare suresi.</summary>
    private IEnumerator Perf()
    {
        int vsync = QualitySettings.vSyncCount, cap = Application.targetFrameRate;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        yield return Real(3f);
        var ms = new List<float>();
        float end = Time.realtimeSinceStartup + 8f;
        while (Time.realtimeSinceStartup < end) { ms.Add(Time.unscaledDeltaTime * 1000f); yield return null; }
        ms.Sort();
        lines.Add("     kare n=" + ms.Count + " P50=" + F(ms[ms.Count / 2]) + " P95=" + F(ms[(int)(ms.Count * 0.95f)]) + " P99=" + F(ms[(int)(ms.Count * 0.99f)]) + " maks=" + F(ms[ms.Count - 1])
            + " | " + Screen.width + "x" + Screen.height + " kalite " + QualitySettings.names[QualitySettings.GetQualityLevel()] + " vsync " + QualitySettings.vSyncCount
            + " sinir " + Application.targetFrameRate + " dusman " + EnemyBase.ActiveEnemies.Count + " odak " + Application.isFocused);
        QualitySettings.vSyncCount = vsync;
        Application.targetFrameRate = cap;
    }

    // ---------------------------------------------------------------- F12, fare, donus

    private void Move(Rect r, bool down)
    {
        pointer = new Vector2(r.center.x, Screen.height - r.center.y);
        var state = new MouseState { position = pointer };
        InputSystem.QueueStateEvent(mouse, down ? state.WithButton(MouseButton.Left) : state);
    }

    private IEnumerator Click(string label, bool[] found)
    {
        yield return null;
        found[0] = DevGui.TryFind(label, out Rect r);
        if (!found[0]) yield break;
        Move(r, false);
        yield return null;
        Move(r, true);
        yield return Real(0.08f);
        Move(r, false);
        yield return Real(0.25f);
    }

    private IEnumerator Panel()
    {
        mouse = InputSystem.AddDevice<Mouse>("UI07Mouse");
        keyboard = InputSystem.AddDevice<Keyboard>("UI07Keyboard");
        DevModeRoot root = DevModeRoot.Instance;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F12));
        yield return Real(0.1f);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return Real(0.5f);
        Check("f12:panelAcildi", DevModeRoot.Open);
        FieldInfo selected = typeof(DevModeRoot).GetField("selected", BindingFlags.NonPublic | BindingFlags.Instance);
        FieldInfo scroll = typeof(DevModeRoot).GetField("mainScroll", BindingFlags.NonPublic | BindingFlags.Instance);
        var found = new bool[1];
        int right = 0;
        foreach (int i in new[] { 1, 4, 8, 3, 0 })
        {
            yield return Click((i + 1).ToString("00") + "    " + root.Categories[i].Title, found);
            if (found[0] && (int)selected.GetValue(root) == i) right++;
        }
        Check("f12:kategoriTiklama", right == 5, right + "/5");
        // Dugme her tiklamada durum degistirir: tiklama iki kez islenseydi durum ayni kalirdi.
        int once = 0;
        for (int i = 0; i < 4; i++)
        {
            bool before = DevTime.Paused;
            yield return Click(before ? "Sürdür" : "Duraklat", found);
            if (found[0] && DevTime.Paused != before) once++;
        }
        Check("f12:tekTikTekIslem", once == 4 && !DevTime.Paused, once + "/4");
        yield return Look("30_f12_panel");
        yield return NativeProbe(root, selected);

        root.Select<DevGeneralCategory>();
        yield return Real(0.3f);
        bool visible = DevGui.TryFind(ReturnLabel, out _);
        lines.Add("     donus dugmesi kaydirmadan gorunur: " + visible);
        for (int y = 0; !DevGui.TryFind(ReturnLabel, out _) && y < 3000; y += 60) { scroll.SetValue(root, new Vector2(0f, y)); yield return null; yield return null; }
        yield return Look("31_f12_donus");
        Check("f12:donusDugmesi", DevGui.TryFind(ReturnLabel, out _));
        Check("kayitAyni", DevSession.VerifyRealUntouched(out string detail), detail);
        File.WriteAllText(Path.Combine(dir, "donus-iz.txt"), DevSession.FingerprintAtEntry);
        File.WriteAllText(Path.Combine(dir, "donus-pid.txt"), System.Diagnostics.Process.GetCurrentProcess().Id.ToString());
        Write();
        yield return Click(ReturnLabel, found);
        yield return Real(15f);
        lines.Add("KALDI donus:surecKapanmadi");
        Write();
        Application.Quit(2);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowW(string cls, string title);
    [DllImport("user32.dll")] private static extern bool PostMessageW(IntPtr h, uint msg, IntPtr w, IntPtr l);

    /// <summary>Bilgi: Windows pencere iletisiyle gelen tiklama panele ulasiyor mu. Fiziksel farenin yerine gecmez, karara girmez.</summary>
    private IEnumerator NativeProbe(DevModeRoot root, FieldInfo selected)
    {
        IntPtr h = FindWindowW("UnityWndClass", Application.productName);
        if (h == IntPtr.Zero || !DevGui.TryFind("03    " + root.Categories[2].Title, out Rect r)) { lines.Add("     pencere iletisi: olculemedi"); yield break; }
        IntPtr at = (IntPtr)(((int)r.center.y << 16) | ((int)r.center.x & 0xFFFF));
        PostMessageW(h, 0x0200, IntPtr.Zero, at);
        yield return Real(0.1f);
        PostMessageW(h, 0x0201, (IntPtr)1, at);
        yield return Real(0.1f);
        PostMessageW(h, 0x0202, IntPtr.Zero, at);
        yield return Real(0.3f);
        lines.Add("     pencere iletisi: kategori " + selected.GetValue(root) + " (ulasirsa 2)");
    }

    private IEnumerator Returned()
    {
        string old = File.ReadAllText(Path.Combine(dir, "donus-pid.txt")), print = File.ReadAllText(Path.Combine(dir, "donus-iz.txt"));
        File.Delete(Path.Combine(dir, "donus-pid.txt"));
        Check("donus:yeniSurec", System.Diagnostics.Process.GetCurrentProcess().Id.ToString() != old);
        Check("donus:bayrakYok", Array.IndexOf(Environment.GetCommandLineArgs(), DevSession.ArgFlag) < 0);
        Check("donus:anaMenu", Scene == "MainMenu");
        Check("donus:kayitAyni", DevFingerprint.Of(SaveManager.RealSaveDirectory) == print);
        Check("donus:normalOturum", !DevSession.IsTest && !SaveSandbox.Active && !DevModeRoot.Open);
        yield return Real(1f);
        yield return Look("40_donus_anamenu");
        SceneManager.LoadScene("Hub");
        yield return Until(() => Scene == "Hub" && HubManager.Instance != null && SaveManager.Instance != null && FindAnyObjectByType<PlayerCombat>() != null, 40);
        yield return Real(2f);
        Check("donus:hubNormalKayit", SaveManager.Instance != null && !SaveManager.Instance.IsSandboxed);
        Check("donus:degisiklikKapali", !DevSession.Mutable(out string why) && Time.timeScale == 1f, why);
        yield return Look("41_donus_hub");
        Write();
        Application.Quit(0);
    }
}
#endif
