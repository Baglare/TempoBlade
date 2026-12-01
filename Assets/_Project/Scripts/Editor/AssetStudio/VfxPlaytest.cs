using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Astral goruntu ve efekt zincirinin Play Mode kaniti (yalniz IZOLE kopyada, batchmode):
///   isolated.py run --method VfxPlaytest.StartBatch --no-quit --expect-result -- -tbVfxPlay
/// Oyunun gercek akisiyla Gameplay'e girer, AstralSlice kapisini ve AstralRig prefab'ini yalniz bu oturumda acar ve
/// dogrular:
///   1) kapi KAPALIYKEN rig hicbir seyi degistirmez (pipeline ayni, yonetmen olay saymaz),
///   2) kapi acikken dilim pipeline'i, sahne renderer'i, post, ayna kamerasi ve 2D yakalama kamerasinin 2D renderer'i,
///   3) gercek saldiri kapisindan saldiri: olay sayisi, mekanik yay (aci, erisim) = canli WeaponArcVisual, izin acisi,
///      yonetmenin bir karede ayirdigi bellek,
///   4) Tempo T0-T3 (test duzenegi SetTempoImmediate) ve T4 onizlemesi (SetTaskinVisual),
///   5) kapi kapaninca pipeline geri gelir; kapi saldiri ortasinda da tekrar tekrar acilip kapanabilir.
/// Oynanis kodu degismez, sahne kaydedilmez.
/// </summary>
[InitializeOnLoad]
public static class VfxPlaytest
{
    private const string Flag = "-tbVfxPlay";
    private static IEnumerator routine;
    private static double startedAt;
    private static bool finished;
    private static int errors;
    private static string outDir;
    private static readonly List<string> problems = new List<string>();
    private static readonly List<string> errorSamples = new List<string>();
    private static readonly Dictionary<string, string> metrics = new Dictionary<string, string>();

    static VfxPlaytest()
    {
        if (!Application.isBatchMode || !HasArg(Flag)) return;
        EditorApplication.playModeStateChanged += OnState;
        Application.logMessageReceived += OnLog;
        if (EditorApplication.isPlaying) Begin();
    }

    public static void StartBatch()
    {
        if (!Application.isBatchMode || !HasArg(Flag))
        {
            Debug.LogError("VfxPlaytest yalniz batchmode'da ve " + Flag + " argumaniyla calisir.");
            return;
        }
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gameplay.unity", OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    private static bool HasArg(string a) => Array.IndexOf(Environment.GetCommandLineArgs(), a) >= 0;

    private static void OnState(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.EnteredPlayMode) Begin();
    }

    private static void OnLog(string message, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        if (message != null && message.StartsWith("Coroutine couldn't be started")) return; // kapatilan oda dusmanlari
        errors++;
        if (errorSamples.Count < 8) errorSamples.Add(type + ": " + message);
    }

    private static void Begin()
    {
        if (routine != null) return;
        outDir = "D:/TempoBladeStudio/work/render-vfx/play";
        Directory.CreateDirectory(outDir);
        startedAt = EditorApplication.timeSinceStartup;
        routine = Scenario();
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (finished) return;
        try
        {
            if (EditorApplication.timeSinceStartup - startedAt > 300.0)
            {
                problems.Add("zaman asimi (300 sn)");
                Finish();
            }
            else if (!routine.MoveNext()) Finish();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            problems.Add("surucu istisnasi: " + e.Message);
            Finish();
        }
    }

    private static IEnumerator Scenario()
    {
        // ---- gercek giris akisi
        double since = EditorApplication.timeSinceStartup;
        string last = null;
        bool menuPressed = false, hubPressed = false;
        while (SceneManager.GetActiveScene().name != "Gameplay" && EditorApplication.timeSinceStartup - startedAt < 60.0)
        {
            string scene = SceneManager.GetActiveScene().name;
            if (scene != last)
            {
                last = scene;
                since = EditorApplication.timeSinceStartup;
            }
            if (EditorApplication.timeSinceStartup - since > 1.5)
            {
                if (scene == "MainMenu" && !menuPressed)
                {
                    menuPressed = true;
                    UnityEngine.Object.FindAnyObjectByType<MainMenuManager>()?.StartGame();
                }
                else if (scene == "Hub" && !hubPressed)
                {
                    hubPressed = true;
                    UnityEngine.Object.FindAnyObjectByType<HubManager>()?.StartRun();
                }
            }
            yield return null;
        }

        PlayerCombat combat = null;
        while (combat == null && EditorApplication.timeSinceStartup - startedAt < 90.0)
        {
            combat = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
            yield return null;
        }
        if (combat == null)
        {
            problems.Add("oyuncu dogmadi");
            yield break;
        }
        for (int i = 0; i < 60; i++) yield return null;
        Time.captureFramerate = 60;

        PlayerController controller = combat.GetComponent<PlayerController>();
        foreach (EnemyBase e in UnityEngine.Object.FindObjectsByType<EnemyBase>(FindObjectsInactive.Exclude)) e.gameObject.SetActive(false);
        WeaponSO weapon = AssetDatabase.LoadAssetAtPath<WeaponSO>(
            "Assets/_Project/ScriptableObjects/Weapons/Generated/Weapon_Gen_sword_fay_hatti.asset");
        if (weapon != null) combat.EquipWeapon(weapon);
        else problems.Add("Weapon_Gen_sword_fay_hatti yok");

        WeaponArcVisual arcVisual = combat.weaponArcVisual;
        Color arcBefore = arcVisual != null ? arcVisual.arcColor : Color.clear;
        float widthBefore = arcVisual != null ? arcVisual.lineWidth : 0f;
        TempoEmissionDriver emission = UnityEngine.Object.FindAnyObjectByType<TempoEmissionDriver>();
        Color tier3Before = emission != null ? emission.tier3 : Color.clear;

        // ---- 1) kapi kapaliyken rig etkisiz
        RenderPipelineAsset before = GraphicsSettings.currentRenderPipeline;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VfxSetup.RigPath);
        GameObject rig = UnityEngine.Object.Instantiate(prefab);
        AstralVfxDirector director = rig.GetComponent<AstralVfxDirector>();
        AstralTempoDriver tempo = rig.GetComponent<AstralTempoDriver>();
        AstralSlice.SetActive(false);
        for (int i = 0; i < 30; i++) yield return null;
        foreach (object o in Attack(combat, controller)) yield return o;
        Check(GraphicsSettings.currentRenderPipeline == before, "kapi kapaliyken pipeline degisti");
        Check(director.EventCount == 0, "kapi kapaliyken yonetmen olay isledi: " + director.EventCount);
        Check(Shader.GetGlobalVector("_AstralTempo") == Vector4.zero, "kapi kapaliyken _AstralTempo yazildi");
        metrics["closedGatePipeline"] = before != null ? before.name : "null";

        // ---- 2) kapi acik
        AstralSlice.SetActive(true);
        for (int i = 0; i < 60; i++) yield return null;
        var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        Check(pipeline != null && AssetDatabase.GetAssetPath(pipeline) == VfxSetup.PipelinePath, "dilim pipeline'i etkin degil");
        Camera stage = IsoStage.ActiveCamera;
        Check(stage != null, "IsoStage kamerasi yok");
        if (stage != null)
        {
            UniversalAdditionalCameraData data = stage.GetUniversalAdditionalCameraData();
            Check(data.renderPostProcessing, "sahne kamerasinda post kapali");
            metrics["stageRenderer"] = data.scriptableRenderer != null ? data.scriptableRenderer.GetType().Name : "null";
        }
        foreach (Camera c in Camera.allCameras)
        {
            UniversalAdditionalCameraData d = c.GetUniversalAdditionalCameraData();
            metrics["camera_" + c.name] = (d.scriptableRenderer != null ? d.scriptableRenderer.GetType().Name : "null") +
                                          ", derinlik " + c.depth.ToString(CultureInfo.InvariantCulture);
            if (c.name == "IsoStage GroundCapture")
                Check(d.scriptableRenderer != null && d.scriptableRenderer.GetType().Name == "Renderer2D", "2D yakalama kamerasi 2D renderer'da degil");
        }
        Check(Camera.allCameras.Any(c => c.name.StartsWith("AstralMirror")), "ayna kamerasi calismiyor");
        metrics["neonDirectorInSlice"] = TempoNeonDirector.Instance != null && TempoNeonDirector.Instance.enabled
            ? "acik (dilim kapisi slice'in kancasinda)" : "kapali";
        if (stage != null)
        {
            Capture(stage, "play_T0.png");
            ColorAdjustments live = VolumeManager.instance.stack.GetComponent<ColorAdjustments>();
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VfxSetup.VolumePath);
            profile.TryGet(out ColorAdjustments expected);
            metrics["playVolume"] = string.Format(CultureInfo.InvariantCulture, "kontrast {0:0.#} (profil {1:0.#})",
                live.contrast.value, expected.contrast.value);
            Check(Mathf.Abs(live.contrast.value - expected.contrast.value) < 0.5f, "dilim Volume'u Play'de uygulanmiyor");
            AstralRenderScope.SetPost(false);
            yield return null;
            yield return null;
            Check(!stage.GetUniversalAdditionalCameraData().renderPostProcessing, "SetPost(false) etkisiz");
            AstralRenderScope.SetPost(true);
            yield return null;
            yield return null;
            Check(stage.GetUniversalAdditionalCameraData().renderPostProcessing, "SetPost(true) etkisiz");
        }
        Check(arcVisual == null || (arcVisual.arcColor == arcBefore && Mathf.Approximately(arcVisual.lineWidth, widthBefore)),
            "render-vfx katmani WeaponArcVisual alanina yazdi (sahibi slice)");
        Check(emission == null || emission.tier3 == tier3Before, "render-vfx katmani TempoEmissionDriver alanina yazdi (sahibi slice)");

        // ---- 3) gercek saldirilar
        int events = director.EventCount;
        Time.captureFramerate = 60;
        long worstAlloc = 0;
        for (int i = 0; i < 3; i++)
        {
            int frame = 0;
            foreach (object o in Attack(combat, controller))
            {
                long a = GC.GetAllocatedBytesForCurrentThread();
                if (i > 0 && director.Batch != null) director.Step(0f, stage); // ilk saldiri havuzlari isitir
                long used = GC.GetAllocatedBytesForCurrentThread() - a;
                if (i > 0) worstAlloc = Math.Max(worstAlloc, used);
                frame++;
                if (stage != null && i == 1 && frame % 4 == 0 && frame <= 28) Capture(stage, $"play_saldiri_{frame:00}.png");
                yield return o;
            }
            WeaponArcVisual live = combat.weaponArcVisual;
            if (live != null)
            {
                metrics[$"attack{i}"] = string.Format(CultureInfo.InvariantCulture,
                    "mekanik yay {0:0.0} derece / erisim {1:0.00} (canli {2:0.0} / {3:0.00}); iz {4:0}..{5:0} = {6:0} derece, uc erisimi {7:0.00}",
                    director.LastMechanicalArc, director.LastMechanicalRange, live.arcAngle, live.range,
                    director.LastSweep.minAngle, director.LastSweep.maxAngle, director.LastSweep.Span, director.LastSweep.reach);
                Check(Mathf.Abs(director.LastMechanicalRange - live.range) < 0.01f, $"saldiri {i}: yay erisimi mekanikten farkli");
                Check(director.LastMechanicalArc > 1f, $"saldiri {i}: yay cizilmedi");
            }
        }
        metrics["eventsFromAttacks"] = (director.EventCount - events).ToString(CultureInfo.InvariantCulture);
        Check(director.EventCount > events, "saldirilar yonetmene ulasmadi");
        metrics["directorStepWorstAllocBytes"] = worstAlloc.ToString(CultureInfo.InvariantCulture);
        metrics["profile"] = director.ActiveProfile != null ? director.ActiveProfile.profileId : "null";
        Check(director.ActiveProfile != null && director.ActiveProfile.profileId == "fay_hatti", "silah profili cozulmedi");

        // ---- 4) kademeler ve T4 onizlemesi
        TempoManager tm = TempoManager.Instance;
        if (tm != null && stage != null)
        {
            float[] values = { 45f, 75f, 95f };
            for (int t = 0; t < values.Length; t++)
            {
                // Surucu olceksiz (gercek) zamanla yumusar; captureFramerate onu sabitlemez. Kare sayisi yetmez.
                float began = Time.unscaledTime;
                for (int i = 0; i < 100 || Time.unscaledTime - began < 2f; i++)
                {
                    tm.SetTempoImmediate(values[t], true);
                    if (controller != null) controller.IsInvulnerable = true;
                    yield return null;
                }
                metrics["kademe" + (t + 1)] = string.Format(CultureInfo.InvariantCulture, "surucu {0:0.000}, {1:0.00} sn", tempo.SmoothTier, Time.unscaledTime - began);
                Check((int)tm.CurrentTier == t + 1, $"kademe {t + 1} kurulamadi");
                Check(Mathf.Abs(tempo.SmoothTier - (t + 1)) < 0.1f, $"surucu T{t + 1} degerini izlemedi: {tempo.SmoothTier:0.00}");
                Capture(stage, $"play_T{t + 1}.png");
            }
            tempo.SetTaskinPreviewRemaining(0.5f);
            tempo.SetTaskinVisual(true);
            float t4Began = Time.unscaledTime;
            for (int i = 0; i < 70 || Time.unscaledTime - t4Began < 1.5f; i++) yield return null;
            Check(tempo.Eclipse > 0.95f, "T4 onizlemesi acilmadi");
            Check(!tm.Tier4Active, "onizleme mekanik T4 durumunu degistirdi");
            Capture(stage, "play_T4.png");
            tempo.SetTaskinVisual(false);
            t4Began = Time.unscaledTime;
            float at90 = -1f;
            for (int i = 0; i < 90 || Time.unscaledTime - t4Began < 2f; i++)
            {
                if (i == 89) at90 = Time.unscaledTime - t4Began;
                yield return null;
            }
            metrics["t4Kapanis"] = string.Format(CultureInfo.InvariantCulture, "90 kare {0:0.00} sn surdu (kapanma {1:0.00} sn), sonda {2:0.000}", at90, tempo.eclipseOut, tempo.Eclipse);
            Check(tempo.Eclipse < 0.01f, "T4 gorseli kapanmadi");
            tm.SetTempoImmediate(0f, true);
        }

        // ---- 5) geri yukleme
        AstralSlice.SetActive(false);
        for (int i = 0; i < 20; i++) yield return null;
        Check(GraphicsSettings.currentRenderPipeline == before, "kapi kapaninca pipeline geri gelmedi");
        Check(AstralRenderScope.Saved.Count == 0, "geri yuklenmemis kalite seviyesi kaldi");
        Check(arcVisual == null || (arcVisual.arcColor == arcBefore && Mathf.Approximately(arcVisual.lineWidth, widthBefore)),
            "kapi kapaninca WeaponArcVisual geri gelmedi");
        Check(emission == null || emission.tier3 == tier3Before, "kapi kapaninca TempoEmissionDriver renkleri geri gelmedi");
        // Eski/yeni gorunum anahtari: kapi Play sirasinda, saldiri ortasinda da acilip kapanir.
        for (int cycle = 0; cycle < 3; cycle++)
        {
            AstralSlice.SetActive(true);
            int frames = 0;
            foreach (object o in Attack(combat, controller))
            {
                if (++frames == 12 + cycle * 4) AstralSlice.SetActive(false);
                yield return o;
            }
            AstralSlice.SetActive(true);
            for (int i = 0; i < 40; i++) yield return null;
            int countBefore = director.EventCount;
            foreach (object o in Attack(combat, controller)) yield return o;
            Check(director.EventCount > countBefore, $"{cycle + 1}. acilistan sonra yonetmen olay islemiyor");
            AstralSlice.SetActive(false);
            for (int i = 0; i < 20; i++) yield return null;
            Check(GraphicsSettings.currentRenderPipeline == before, $"{cycle + 1}. kapanista pipeline geri gelmedi");
            Check(arcVisual == null || arcVisual.arcColor == arcBefore, $"{cycle + 1}. kapanista yay rengi geri gelmedi");
        }
        // Bilesen yok edilirken de geri yuklenir.
        AstralSlice.SetActive(true);
        for (int i = 0; i < 20; i++) yield return null;
        UnityEngine.Object.Destroy(rig);
        for (int i = 0; i < 5; i++) yield return null;
        Check(GraphicsSettings.currentRenderPipeline == before, "rig yok olunca pipeline geri gelmedi");
        AstralSlice.SetActive(false);
    }

    /// <summary>Gercek eylem kapisindan bir saldiri ister ve bitene kadar bekler.</summary>
    private static IEnumerable<object> Attack(PlayerCombat combat, PlayerController controller)
    {
        bool started = false;
        Action<PlayerAttackFeedbackData> onStart = _ => started = true;
        combat.OnAttackStarted += onStart;
        PlayerActionDriver driver = PlayerActionDriver.EnsureFor(combat.gameObject);
        for (int i = 0; i < 180 && !started; i++)
        {
            if (controller != null) controller.IsInvulnerable = true;
            driver.Request(ActionKind.Attack, Vector2.right);
            yield return null;
        }
        combat.OnAttackStarted -= onStart;
        Check(started, "saldiri baslamadi");
        for (int i = 0; i < 180 && combat.IsAttackActionActive; i++) yield return null;
        for (int i = 0; i < 6; i++) yield return null;
    }

    // Bu kareler DILIM KANITI DEGILDIR: eski Gameplay sahnesinde kapiyi bu test acar (adi da bunu soyler).
    private static void Capture(Camera cam, string name)
    {
        if (name.StartsWith("play_")) name = "sentetik_Gameplay_kapiAcik_" + name.Substring(5);
        AssetStudioCapture.CaptureInfo info = AssetStudioCapture.CaptureCamera(cam, 1920, 1080, Path.Combine(outDir, name), 0);
        Check(info.ok, "goruntu alinamadi: " + name + " " + info.error);
    }

    private static void Check(bool ok, string problem)
    {
        if (!ok && !problems.Contains(problem)) problems.Add(problem);
    }

    private static void Finish()
    {
        if (finished) return;
        finished = true;
        EditorApplication.update -= Tick;
        AstralSlice.SetActive(false);
        AstralRenderScope.RestoreAllLevels();
        if (errors > 0) problems.Add(errors + " hata: " + string.Join(" | ", errorSamples));
        bool ok = problems.Count == 0;
        var sb = new StringBuilder("{\"step\":\"VfxPlaytest\",\"ok\":" + (ok ? "true" : "false"));
        foreach (KeyValuePair<string, string> m in metrics)
            sb.Append(',').Append(AssetStudioBridge.Json.Quote(m.Key)).Append(':').Append(AssetStudioBridge.Json.Quote(m.Value));
        sb.Append(",\"problems\":").Append(AssetStudioBridge.Json.Array(problems)).Append('}');
        AssetStudioCapture.Result(sb.ToString());
        EditorApplication.Exit(ok ? 0 : 3);
    }
}
