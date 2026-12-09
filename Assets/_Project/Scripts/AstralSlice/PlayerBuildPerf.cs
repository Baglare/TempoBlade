// K48/K50: gercek build'de performans olcumu. Developer Mode test altyapisinin parcasidir; yalniz editorde, development
// build'de ve TB_SMOKE simgeli test build'inde derlenir. Normal yayin build'inde bu dosya derlenmez.
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

/// <summary>
/// Oyun derlemesinde performans olcumu ("-tbPerf DOSYA.json"). Yoklama (PlayerBuildSmoke) ile ayni kayit yalitimini
/// kullanir: ilk sahneden once SaveSandbox acilir, yalitim dogrulanamazsa olcmeden cikar (cikis 4).
///
/// OLCULENLER
///  - soguk acilis: surec basindan ana menunun ilk karesine, Hub'a ve ilk odaya kadar gecen gercek sure;
///  - oda gecisi: Gameplay sahnesinin art arda yeniden yuklenmesi (sure, ilk iki saniyedeki en uzun kare, bellek);
///  - kalabalik: odanin kendi dusmanlari, +N sersem dusman kamera icinde, ayni N kamera disinda, +N canli dusman;
///    her kosulda kare suresi (p50 / p95 / p99 / en uzun), Animator ve gorunen cizici sayisi;
///  - bellek: Unity sayaclari (toplam, GC, grafik) ve surecin calisma kumesi. VRAM surec icinden okunamaz; kosturan
///    betik nvidia-smi ile disaridan ornekler.
/// Mekanik saatine, kalite ayarina ve kayda dokunmaz; VSync ve kare siniri yalniz bu surecte kapatilir (kaydedilmez).
/// Olculemeyen her sey raporda "olculemedi" olarak yazilir; sure dolarsa eldeki veriler yazilip cikilir (cikis 3).
/// </summary>
public sealed class PlayerBuildPerf : MonoBehaviour
{
    private const string Flag = "-tbPerf";
    private const float WatchdogSeconds = 420f;
    private const int Warmup = 120, Samples = 600, Crowd = 24, Transitions = 5;

    private static string requested;
    private static string saveDir;
    private static string saveBefore;

    private string outPath;
    private float startedAt;
    private bool reached, finished;
    private int errors;
    private readonly List<string> errorSamples = new List<string>();
    private readonly StringBuilder json = new StringBuilder();
    private readonly List<string> sections = new List<string>();
    private readonly List<string> unmeasured = new List<string>();
    private readonly List<GameObject> clones = new List<GameObject>();
    private PlayerCombat protectedPlayer;

    private ProfilerRecorder recTotal, recGc, recGfx, recSystem, recAnim, recMain;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Isolate()
    {
        requested = null;
        if (Application.isEditor) return;
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, Flag);
        if (i < 0 || i + 1 >= args.Length) return;
        requested = args[i + 1];
        Debug.Log("[Perf] Olcum acik (test build'i): " + requested);
        SaveSandbox.Enter();
        saveDir = SaveManager.RealSaveDirectory;
        saveBefore = Fingerprint(saveDir);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (requested == null) return;
        if (PlayerBuildSmokeRules.IsInside(requested, saveDir))
        {
            Debug.LogError("[Perf] Cikti dosyasi kayit klasorunun icinde; olcum calismadi: " + requested);
            Application.Quit(4);
            return;
        }
        var go = new GameObject("PlayerBuildPerf");
        DontDestroyOnLoad(go);
        PlayerBuildPerf perf = go.AddComponent<PlayerBuildPerf>();
        perf.outPath = requested;
        if (!Isolated()) perf.Finish(4);
    }

    private static bool Isolated() =>
        SaveSandbox.Active && (SaveManager.Instance == null || SaveManager.Instance.IsSandboxed);

    private void Awake()
    {
        startedAt = Time.realtimeSinceStartup;
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        recTotal = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
        recGc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
        recGfx = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
        recSystem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
        recAnim = ProfilerRecorder.StartNew(ProfilerCategory.Animation, "Animators.Update", 1);
        recMain = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
    }

    private void OnDestroy()
    {
        recTotal.Dispose(); recGc.Dispose(); recGfx.Dispose(); recSystem.Dispose(); recAnim.Dispose(); recMain.Dispose();
    }

    private void OnEnable() => Application.logMessageReceived += OnLog;
    private void OnDisable() => Application.logMessageReceived -= OnLog;

    private void OnLog(string msg, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        errors++;
        if (errorSamples.Count < 8) errorSamples.Add(type + ": " + msg);
    }

    private void Update()
    {
        // Olcum boyunca oyuncu olmesin: kalabalik kosulu yarida kesilmesin (yalniz bu surecte, yalitilmis kayitla).
        if (protectedPlayer != null && protectedPlayer.currentHealth < protectedPlayer.maxHealth)
            protectedPlayer.currentHealth = protectedPlayer.maxHealth;
        if (finished || Time.realtimeSinceStartup - startedAt < WatchdogSeconds) return;
        unmeasured.Add("bekci: sure doldu");
        Finish(3);
    }

    private IEnumerator Start()
    {
        if (finished) yield break;

        // 1) Soguk acilis.
        yield return Wait(() => SceneManager.GetActiveScene().name == "MainMenu", 30);
        yield return null;
        float menuAt = Time.realtimeSinceStartup;
        string menuMem = Memory();
        // Ekran orani olcumu ("-tbPerfPencere G Y"): oyun acilista kendi ekran ayarini uyguladigi icin Unity'nin
        // -screen-width bayraklari etkisiz kaliyor. Yalniz olcum sondasinda, ayar yazmadan pencere boyutu zorlanir.
        string[] perfArgs = Environment.GetCommandLineArgs();
        int wi = Array.IndexOf(perfArgs, "-tbPerfPencere");
        if (wi >= 0 && wi + 2 < perfArgs.Length && int.TryParse(perfArgs[wi + 1], out int pw) && int.TryParse(perfArgs[wi + 2], out int ph))
        {
            Screen.SetResolution(pw, ph, FullScreenMode.Windowed);
            for (int i = 0; i < 30; i++) yield return null;
        }
        if (!reached) unmeasured.Add("menu");

        float t0 = Time.realtimeSinceStartup;
        SceneManager.LoadScene("Hub");
        yield return Wait(() => HubManager.Instance != null && GameObject.FindGameObjectWithTag("Player") != null, 40);
        float hubLoad = Time.realtimeSinceStartup - t0;
        bool hubOk = reached;
        if (!Isolated()) { Finish(4); yield break; }
        yield return Seconds(3f);
        string hubMem = Memory();
        string hubFrames = null;
        yield return Measure(s => hubFrames = s);

        t0 = Time.realtimeSinceStartup;
        SceneManager.LoadScene("Gameplay");
        yield return Wait(RoomReady, 60);
        float roomLoad = Time.realtimeSinceStartup - t0;
        bool roomOk = reached;
        float firstRoomAt = Time.realtimeSinceStartup;
        sections.Add("\"sogukAcilis\":{\"menuSn\":" + N(menuAt) + ",\"hubYuklemeSn\":" + (hubOk ? N(hubLoad) : "null")
            + ",\"ilkOdaYuklemeSn\":" + (roomOk ? N(roomLoad) : "null") + ",\"surecBasindanIlkOdaSn\":" + (roomOk ? N(firstRoomAt) : "null")
            + ",\"menuBellek\":" + menuMem + ",\"hubBellek\":" + hubMem + ",\"hubKare\":" + (hubFrames ?? "null") + "}");
        if (!hubOk) unmeasured.Add("hub");
        if (!roomOk) { unmeasured.Add("oda"); Finish(3); yield break; }

        // 2) Oda gecisi: ayni sahne art arda yeniden yuklenir.
        var trans = new List<string>();
        for (int i = 0; i < Transitions; i++)
        {
            yield return Seconds(1.5f);
            t0 = Time.realtimeSinceStartup;
            SceneManager.LoadScene("Gameplay");
            yield return null;
            yield return Wait(RoomReady, 60);
            float load = Time.realtimeSinceStartup - t0;
            if (!reached) { unmeasured.Add("odaGecisi" + i); break; }
            float worst = 0f;
            float end = Time.realtimeSinceStartup + 2f;
            while (Time.realtimeSinceStartup < end) { worst = Mathf.Max(worst, Time.unscaledDeltaTime); yield return null; }
            trans.Add("{\"yuklemeSn\":" + N(load) + ",\"ilkIkiSnEnUzunKareMs\":" + N(worst * 1000f) + ",\"bellek\":" + Memory() + "}");
        }
        sections.Add("\"odaGecisi\":[" + string.Join(",", trans) + "]");

        // 3) Kalabalik.
        yield return Wait(() => EnemyBase.ActiveEnemies.Count > 0, 15);
        if (!reached) { unmeasured.Add("kalabalik: odada dusman yok"); Finish(3); yield break; }
        protectedPlayer = FindAnyObjectByType<PlayerCombat>();
        yield return Seconds(2f);
        var crowd = new List<string>();
        string r = null;
        yield return Condition("odaninKendisi", s => r = s); crowd.Add(r);

        Vector2 center = protectedPlayer != null ? (Vector2)protectedPlayer.transform.position : Vector2.zero;
        SpawnClones(center, 3.5f, 6.5f, true);
        yield return Seconds(1f);
        yield return Condition("sersemKameraIcinde", s => r = s); crowd.Add(r);

        MoveClones(center, 38f, 46f);
        yield return Seconds(1f);
        yield return Condition("sersemKameraDisinda", s => r = s); crowd.Add(r);

        ClearClones();
        yield return Seconds(0.5f);
        SpawnClones(center, 3.5f, 6.5f, false);
        yield return Seconds(1f);
        yield return Condition("canliKameraIcinde", s => r = s); crowd.Add(r);
        ClearClones();
        sections.Add("\"kalabalik\":[" + string.Join(",", crowd) + "]");

        Finish(errors == 0 && unmeasured.Count == 0 ? 0 : (errors > 0 ? 2 : 3));
    }

    private static bool RoomReady() =>
        RoomManager.Instance != null && GameObject.FindGameObjectWithTag("Player") != null && AstralRoom.Current != null;

    // ───────────── kalabalik ─────────────

    private void SpawnClones(Vector2 center, float minR, float maxR, bool stunned)
    {
        var sources = new List<EnemyBase>();
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
            if (e != null && !e.IsDying && !(e is EnemyBoss)) sources.Add(e);
        if (sources.Count == 0) { unmeasured.Add("kalabalik: kopyalanacak dusman yok"); return; }
        for (int i = 0; i < Crowd; i++)
        {
            float a = i * (Mathf.PI * 2f / Crowd);
            float rad = Mathf.Lerp(minR, maxR, (i % 4) / 3f);
            Vector3 p = new Vector3(center.x + Mathf.Cos(a) * rad, center.y + Mathf.Sin(a) * rad, 0f);
            GameObject go = Instantiate(sources[i % sources.Count].gameObject, p, Quaternion.identity);
            clones.Add(go);
            EnemyBase eb = go.GetComponent<EnemyBase>();
            if (stunned && eb != null) eb.Stun(600f);
        }
    }

    private void MoveClones(Vector2 center, float minR, float maxR)
    {
        for (int i = 0; i < clones.Count; i++)
        {
            if (clones[i] == null) continue;
            float a = i * (Mathf.PI * 2f / Mathf.Max(1, clones.Count));
            float rad = Mathf.Lerp(minR, maxR, (i % 4) / 3f);
            Vector3 p = new Vector3(center.x + Mathf.Cos(a) * rad, center.y + Mathf.Sin(a) * rad, 0f);
            Rigidbody2D rb = clones[i].GetComponent<Rigidbody2D>();
            if (rb != null) rb.position = p;
            clones[i].transform.position = p;
        }
    }

    private void ClearClones()
    {
        foreach (GameObject go in clones) if (go != null) Destroy(go);
        clones.Clear();
    }

    private IEnumerator Condition(string name, Action<string> done)
    {
        string frames = null;
        yield return Measure(s => frames = s);
        int enemies = 0;
        foreach (EnemyBase e in EnemyBase.ActiveEnemies) if (e != null && !e.IsDying) enemies++;
        int animators = 0, enabledAnimators = 0;
        foreach (Animator a in FindObjectsByType<Animator>(FindObjectsSortMode.None))
        {
            animators++;
            if (a.isActiveAndEnabled) enabledAnimators++;
        }
        int cloneCulledAnimators = 0, cloneAnimators = 0;
        foreach (GameObject go in clones)
        {
            if (go == null) continue;
            foreach (Animator a in go.GetComponentsInChildren<Animator>())
            {
                cloneAnimators++;
                if (a.cullingMode != AnimatorCullingMode.AlwaysAnimate) cloneCulledAnimators++;
            }
        }
        // Dusman modelleri govdenin cocugu olmayabilir (Iso3DVisual ayri kokte): butun derili cizicilere bakilir.
        int skinned = 0, skinnedVisible = 0, skinnedOffscreenUpdate = 0;
        foreach (SkinnedMeshRenderer smr in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
        {
            skinned++;
            if (smr.isVisible) skinnedVisible++;
            if (smr.updateWhenOffscreen) skinnedOffscreenUpdate++;
        }
        done("{\"kosul\":\"" + name + "\",\"dusman\":" + enemies + ",\"kopya\":" + clones.Count + ",\"animator\":" + animators
            + ",\"etkinAnimator\":" + enabledAnimators + ",\"kopyaAnimator\":" + cloneAnimators + ",\"kopyaAnimatorKirpmali\":" + cloneCulledAnimators
            + ",\"deriliCizici\":" + skinned + ",\"deriliGorunen\":" + skinnedVisible + ",\"deriliEkranDisiGuncellenen\":" + skinnedOffscreenUpdate
            + ",\"kare\":" + frames + ",\"bellek\":" + Memory() + "}");
    }

    // ───────────── olcum ─────────────

    private IEnumerator Measure(Action<string> done)
    {
        for (int i = 0; i < Warmup; i++) yield return null;
        var ms = new float[Samples];
        double anim = 0, main = 0;
        int animN = 0, mainN = 0;
        for (int i = 0; i < Samples; i++)
        {
            yield return null;
            ms[i] = Time.unscaledDeltaTime * 1000f;
            if (recAnim.Valid && recAnim.LastValue > 0) { anim += recAnim.LastValue / 1e6; animN++; }
            if (recMain.Valid && recMain.LastValue > 0) { main += recMain.LastValue / 1e6; mainN++; }
        }
        Array.Sort(ms);
        double sum = 0;
        for (int i = 0; i < ms.Length; i++) sum += ms[i];
        done("{\"ornek\":" + Samples + ",\"isinma\":" + Warmup + ",\"ortMs\":" + N((float)(sum / Samples)) + ",\"p50Ms\":" + N(Pct(ms, 0.50f))
            + ",\"p95Ms\":" + N(Pct(ms, 0.95f)) + ",\"p99Ms\":" + N(Pct(ms, 0.99f)) + ",\"enUzunMs\":" + N(ms[ms.Length - 1])
            + ",\"p50Fps\":" + N(1000f / Mathf.Max(0.001f, Pct(ms, 0.50f)))
            + ",\"animatorGuncellemeOrtMs\":" + (animN > 0 ? N((float)(anim / animN)) : "\"olculemedi\"")
            + ",\"anaIzlekOrtMs\":" + (mainN > 0 ? N((float)(main / mainN)) : "\"olculemedi\"") + "}");
    }

    private static float Pct(float[] sorted, float q)
    {
        int i = Mathf.Clamp(Mathf.CeilToInt(sorted.Length * q) - 1, 0, sorted.Length - 1);
        return sorted[i];
    }

    private string Memory()
    {
        long ws = -1;
        try { ws = System.Diagnostics.Process.GetCurrentProcess().WorkingSet64; } catch (Exception) { }
        return "{\"unityToplamMb\":" + Mb(recTotal) + ",\"gcMb\":" + Mb(recGc) + ",\"grafikMb\":" + Mb(recGfx) + ",\"sistemMb\":" + Mb(recSystem)
            + ",\"ayrilanMb\":" + N(Profiler.GetTotalAllocatedMemoryLong() / 1048576f) + ",\"rezerveMb\":" + N(Profiler.GetTotalReservedMemoryLong() / 1048576f)
            + ",\"calismaKumesiMb\":" + (ws >= 0 ? N(ws / 1048576f) : "\"olculemedi\"") + "}";
    }

    private static string Mb(ProfilerRecorder r) => r.Valid && r.LastValue > 0 ? N(r.LastValue / 1048576f) : "\"olculemedi\"";
    private static string N(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private void Finish(int code)
    {
        if (finished) return;
        finished = true;
        SaveManager save = SaveManager.Instance;
        bool sandboxed = SaveSandbox.Active && save != null && save.IsSandboxed;
        string after = Fingerprint(saveDir);
        string real = saveBefore == null || after == null ? "olculemedi" : after == saveBefore ? "degismedi" : "DEGISTI";
        if (real == "DEGISTI" || (save != null && !sandboxed)) code = 4;

        json.Append("{\"schema\":\"tb.perf/1\",\"ok\":").Append(code == 0 ? "true" : "false").Append(",\"cikis\":").Append(code);
        json.Append(",\"kayitYalitimi\":").Append(sandboxed ? "true" : "false").Append(",\"gercekKayit\":\"").Append(real).Append("\"");
        json.Append(",\"ortam\":{\"cozunurluk\":\"").Append(Screen.width).Append("x").Append(Screen.height).Append("\",\"tamEkran\":")
            .Append(Screen.fullScreen ? "true" : "false").Append(",\"kalite\":\"").Append(Esc(QualitySettings.names[QualitySettings.GetQualityLevel()]))
            .Append("\",\"gpu\":\"").Append(Esc(SystemInfo.graphicsDeviceName)).Append("\",\"gpuBellekMb\":").Append(SystemInfo.graphicsMemorySize)
            .Append(",\"api\":\"").Append(SystemInfo.graphicsDeviceType).Append("\",\"cpu\":\"").Append(Esc(SystemInfo.processorType))
            .Append("\",\"cekirdek\":").Append(SystemInfo.processorCount).Append(",\"ramMb\":").Append(SystemInfo.systemMemorySize)
            .Append(",\"surum\":\"").Append(Esc(Application.version)).Append("\",\"unity\":\"").Append(Esc(Application.unityVersion))
            .Append("\",\"vsync\":").Append(QualitySettings.vSyncCount).Append(",\"kareSiniri\":").Append(Application.targetFrameRate).Append("}");
        foreach (string s in sections) json.Append(',').Append(s);
        json.Append(",\"olculemeyen\":[");
        for (int i = 0; i < unmeasured.Count; i++) json.Append(i > 0 ? "," : "").Append('"').Append(Esc(unmeasured[i])).Append('"');
        json.Append("],\"hata\":").Append(errors).Append(",\"hataOrnek\":[");
        for (int i = 0; i < errorSamples.Count; i++) json.Append(i > 0 ? "," : "").Append('"').Append(Esc(errorSamples[i])).Append('"');
        json.Append("]}");
        try { File.WriteAllText(outPath, json.ToString()); }
        catch (Exception e) { Debug.LogError("[Perf] Rapor yazilamadi: " + e.Message); if (code == 0) code = 3; }
        Application.Quit(code);
    }

    private static string Esc(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (c == '"' || c == (char)92) sb.Append('_');
            else if (c < ' ') sb.Append(' ');
            else sb.Append(c);
        }
        return sb.Length > 200 ? sb.ToString(0, 200) : sb.ToString();
    }

    private IEnumerator Wait(Func<bool> cond, float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!cond() && Time.realtimeSinceStartup < end) yield return null;
        reached = cond();
    }

    private static IEnumerator Seconds(float s)
    {
        float end = Time.realtimeSinceStartup + s;
        while (Time.realtimeSinceStartup < end) yield return null;
    }

    private static string Fingerprint(string directory)
    {
        try
        {
            if (!Directory.Exists(directory)) return "yok";
            string[] files = Directory.GetFiles(directory);
            Array.Sort(files, StringComparer.Ordinal);
            var sb = new StringBuilder();
            foreach (string file in files)
            {
                var info = new FileInfo(file);
                sb.Append(info.Name).Append('|').Append(info.Length).Append('|').Append(info.LastWriteTimeUtc.Ticks).Append(';');
            }
            return sb.ToString();
        }
        catch (Exception) { return null; }
    }
}
#endif
