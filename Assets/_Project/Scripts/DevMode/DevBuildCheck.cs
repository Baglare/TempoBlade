#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Test build'inde Developer Mode oz denetimi: "-tbDev bagimsiz -tbDevCheck DOSYA". Yalniz oyuncu build'inde (editorde
/// calismaz) ve yalniz bayrakla kurulur. Bagimsiz test profiliyle acilan oturumda: panel, yalitim, gercek bir odada
/// dusman, zaman adimi, kare olcumu (P50/P95/P99/en buyuk), kisa girdi kaydi/tekrari ve gercek kayit izi denetlenir;
/// sonuc dosyaya yazilir ve oyundan cikilir. Cikis 0 basarili, 2 kalan denetim, 3 zaman asimi, 4 yalitim yok.
/// </summary>
public sealed class DevBuildCheck : MonoBehaviour
{
    private const string Flag = "-tbDevCheck";
    private static string outPath;
    private readonly List<string> lines = new List<string>();
    private readonly Dictionary<string, bool> checks = new Dictionary<string, bool>();
    private readonly List<string> errors = new List<string>();
    private float started;

    /// <summary>Kategoriler kendi kisa denetimlerini ekleyebilir (test build'i): ad -> (calistir, sonuc).</summary>
    public static readonly List<Func<DevBuildCheck, IEnumerator>> Extra = new List<Func<DevBuildCheck, IEnumerator>>();

    /// <summary>Tani: oyunu durduran sahipler (GamePause listesi ozeldir; yalniz bu denetim yansima ile okur).</summary>
    private static string PauseHolders()
    {
        var f = typeof(GamePause).GetField("holders", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        if (!(f?.GetValue(null) is System.Collections.IList list)) return "okunamadi";
        var names = new List<string>();
        foreach (object o in list) names.Add(o is UnityEngine.Object u && u != null ? u.GetType().Name + ":" + u.name : "null");
        return string.Join(",", names);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { outPath = null; Extra.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Application.isEditor) return;
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, Flag);
        if (i < 0 || i + 1 >= args.Length) return;
        outPath = args[i + 1];
        var go = new GameObject("DevBuildCheck");
        DontDestroyOnLoad(go);
        go.AddComponent<DevBuildCheck>();
    }

    public void Check(string name, bool ok, string detail = null)
    {
        checks[name] = ok;
        lines.Add((ok ? "GECTI " : "KALDI ") + name + (detail != null ? " | " + detail : ""));
    }

    public void Note(string line) => lines.Add("     " + line);

    private void Awake()
    {
        started = Time.realtimeSinceStartup;
        Application.runInBackground = true;
        Application.logMessageReceived += OnLog;
    }

    private void OnDestroy() => Application.logMessageReceived -= OnLog;

    private void OnLog(string msg, string stack, LogType type)
    {
        if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && errors.Count < 30) errors.Add(type + ": " + msg);
    }

    private void Update()
    {
        if (Time.realtimeSinceStartup - started > 300f) Finish(3);
    }

    public static IEnumerator Wait(Func<bool> cond, float seconds)
    {
        float until = Time.realtimeSinceStartup + seconds;
        while (!cond() && Time.realtimeSinceStartup < until) yield return null;
    }

    public static IEnumerator Real(float seconds)
    {
        float until = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < until) yield return null;
    }

    private IEnumerator Start()
    {
        // Ana menude SaveManager yoktur (Hub'da uyanir): ilk sahne oncesi yalitim burada, kayit nesnesi Hub'da denetlenir.
        yield return Wait(() => DevModeRoot.Instance != null, 30);
        bool isolated = DevSession.IsTest && SaveSandbox.Active && (SaveManager.Instance == null || SaveManager.Instance.IsSandboxed);
        Check("yalitim", isolated, "oturum " + DevSession.State + ", yalitim " + SaveSandbox.Active);
        if (!isolated) { Finish(4); yield break; }
        string fp0 = DevSession.FingerprintAtEntry;
        Check("panel", DevModeRoot.Instance.Categories.Count == 9);
        DevModeRoot.Instance.SetOpen(true);

        // Hub, sonra gercek oda (Gameplay sahnesinin kendi ilk odasi).
        SceneManager.LoadScene("Hub");
        yield return Wait(() => HubManager.Instance != null, 40);
        Check("hub", HubManager.Instance != null);
        bool saveIsolated = SaveManager.Instance != null && SaveManager.Instance.IsSandboxed;
        Check("kayitNesnesiYalitik", saveIsolated, SaveManager.Instance != null ? "IsSandboxed " + SaveManager.Instance.IsSandboxed : "SaveManager yok");
        if (!saveIsolated) { Finish(4); yield break; }
        yield return Real(2f);
        DevModeRoot.Instance.Frames.Clear();
        yield return Real(5f);
        Frames("hubKare");

        SceneManager.LoadScene("Gameplay");
        yield return Wait(() => EnemyBase.ActiveEnemies.Count > 0, 60);
        Check("odaDusman", EnemyBase.ActiveEnemies.Count > 0, "dusman " + EnemyBase.ActiveEnemies.Count);
        PlayerCombat pc = FindAnyObjectByType<PlayerCombat>();
        yield return Real(1f);
        DevModeRoot.Instance.Frames.Clear();
        DevPerfCounters.EnsureStarted();
        float measureUntil = Time.realtimeSinceStartup + 8f;
        while (Time.realtimeSinceStartup < measureUntil)
        {
            if (pc != null && !pc.IsDead) pc.currentHealth = pc.maxHealth; // olcum suresince olmesin
            DevPerfCounters.Sample();
            yield return null;
        }
        Frames("odaKare");
        string snap = DevPerfCounters.SnapshotText();
        Check("sayaclar", snap.Length > 0, "");
        foreach (string l in snap.Split('\n')) if (l.Trim().Length > 0) lines.Add("  sayac " + l.Trim());

        // Zaman adimi (gercek build'de).
        Check("duraklat", DevTime.SetPaused(true, out string why), why);
        yield return null; yield return null;
        float t0 = Time.time;
        DevTime.Step(5, out _);
        yield return Wait(() => Time.time - t0 >= 5f / 60f - 1e-4f, 5);
        yield return Real(0.2f);
        float adv = Time.time - t0;
        Check("kareIlerlet", Mathf.Abs(adv - 5f / 60f) < 0.002f, (adv * 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " ms");
        DevTime.SetPaused(false, out _);

        // Bir M/K senaryosu gercek build'de (K49 Igne / Ikiz Kiymik temas zamani): olcum satiri uretmeli.
        DevCharacterOps.SetInvulnerable(true, out _); // odadaki dusmanlar olcumu kesmesin
        string started = DevScenarios.Run(DevCombatScenarios.IgneIkizId);
        yield return Wait(() => DevCombatScenarios.Running, 3);
        yield return Wait(() => !DevCombatScenarios.Running, 90);
        string k49 = DevCombatScenarios.StatusIgneIkiz().Replace('\n', ' ');
        bool k49ok = !DevCombatScenarios.Running && DevCombatScenarios.Accepted > 0 && !k49.StartsWith("Kurulamad") && !k49.StartsWith("Henüz");
        Check("senaryoK49", k49ok, started + " | " + k49 + " | suruyor " + DevCombatScenarios.Running + " timeScale " + Time.timeScale
              + " duraklatma " + GamePause.IsPaused + " (" + PauseHolders() + ") captureDelta " + Time.captureDeltaTime);
        if (!k49ok)
        {
            string[] log = DevEventLog.Dump().Split('\n');
            for (int i = Mathf.Max(0, log.Length - 25); i < log.Length; i++) if (log[i].Trim().Length > 0) lines.Add("  olay " + log[i].Trim());
        }

        foreach (Func<DevBuildCheck, IEnumerator> extra in Extra)
        {
            IEnumerator e = null;
            try { e = extra(this); } catch (Exception ex) { Check("ek:" + extra.Method.Name, false, ex.Message); }
            if (e != null) yield return e;
        }

        Check("gercekKayitDegismedi", DevSession.VerifyRealUntouched(out string vd) && DevSession.FingerprintAtEntry == fp0, vd);
        Finish(0);
    }

    private void Frames(string label)
    {
        DevFrameStats f = DevModeRoot.Instance.Frames;
        string s = "n=" + f.Count + " ort FPS " + DevGui.F(f.AverageFps(), "0.0") + " p50 " + DevGui.F(f.Percentile(50), "0.00") + " p95 " + DevGui.F(f.Percentile(95), "0.00")
                   + " p99 " + DevGui.F(f.Percentile(99), "0.00") + " max " + DevGui.F(f.Max(), "0.00") + " ms, >16.67ms %" + DevGui.F(f.ShareAbove(16.67f) * 100f, "0.0")
                   + ", >8.33ms %" + DevGui.F(f.ShareAbove(8.333f) * 100f, "0.0") + " | " + Screen.width + "x" + Screen.height + " " + SystemInfo.graphicsDeviceType
                   + " " + SystemInfo.graphicsDeviceName + " vsync " + QualitySettings.vSyncCount + " kalite " + QualitySettings.names[QualitySettings.GetQualityLevel()];
        Check(label, f.Count > 30, s);
    }

    private bool done;

    private void Finish(int code)
    {
        if (done) return;
        done = true;
        bool failed = false;
        foreach (KeyValuePair<string, bool> kv in checks) if (!kv.Value) failed = true;
        if (code == 0 && (failed || errors.Count > 0)) code = 2;
        var sb = new StringBuilder();
        sb.Append("ok=").Append(code == 0).Append('\n');
        sb.Append("build=").Append(BuildInfo.Label).Append('\n');
        foreach (string l in lines) sb.Append(l).Append('\n');
        sb.Append("hata=").Append(errors.Count).Append('\n');
        foreach (string e in errors) sb.Append(e).Append('\n');
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
            File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
        }
        catch (Exception e) { Debug.LogError("[DevCheck] rapor yazilamadi: " + e.Message); }
        Debug.Log("[DevCheck] bitti, cikis " + code);
        Application.Quit(code);
    }
}
#endif
