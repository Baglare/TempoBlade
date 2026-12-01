#if (DEVELOPMENT_BUILD || TB_SLICE_BENCH) && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Dilimin pencereli performans olcumu. Yalniz development build'de ve "-tbSlicePerf cikti.json" argumaniyla calisir.
///
/// GECERLILIK: her kosul kendi karesinde denetlenir (kamera acisi, zemin ve kahraman GERCEK goruntude, cevrenin egimi,
/// pipeline, cozunurluk, shader, gunluk, can, kademe, dusman sayisi). Biri kalirsa kosul gecersizdir ve rapor ok=false olur;
/// sureler yazilir ama kabul sonucu degildir. Kayit yalitimi yoksa OLCMEDEN cikar.
/// "-tbValidateOnly": yalniz T0_1 kosulunu kisa olcer ve denetler (denetimin kendisini sinamak icin).
/// </summary>
public partial class SlicePerfProbe : MonoBehaviour
{
    private const int Samples = 600, Warmup = 240;
    private static string output;
    private static int logErrors;
    private static readonly List<string> logSamples = new List<string>();

    private readonly StringBuilder json = new StringBuilder();
    private float lastHealth;
    private int hits;
    private bool occluderTested;
    private readonly FrameTiming[] timing = new FrameTiming[1];
    private bool first = true, allValid = true;
    private int healthEvents;
    private bool protect = true;

    [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
    private static void Hide()
    {
        if (Argument() == null) return;
        Application.logMessageReceived += OnLog;
        IntPtr window = GetActiveWindow();
        // SWP_NOSIZE | SWP_NOACTIVATE: boyut ayni kalir, odak alinmaz.
        if (window != IntPtr.Zero) SetWindowPos(window, new IntPtr(1), -8000, -8000, 0, 0, 0x0001 | 0x0010);
    }

    private static void OnLog(string text, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        logErrors++;
        if (logSamples.Count < 6) logSamples.Add(type + ": " + text);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        output = Argument();
        if (output != null) DontDestroyOnLoad(new GameObject("SlicePerfProbe").AddComponent<SlicePerfProbe>().gameObject);
    }

    private static string Argument()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-tbSlicePerf");
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    private static string Quote(string text) =>
        "\"" + text.Replace("\\", "\\\\").Replace("\"", "'").Replace("\r", " ").Replace("\n", " ").Replace("\t", " ") + "\"";

    private static string Num(double v) => v.ToString("F3", CultureInfo.InvariantCulture);

    private IEnumerator Start()
    {
        bool validateOnly = Array.IndexOf(Environment.GetCommandLineArgs(), "-tbValidateOnly") >= 0;
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        float limit = Time.realtimeSinceStartup + 60f;
        while ((SliceRoot.Instance == null || SliceRoot.Instance.Player == null || !IsoStage.Active) && Time.realtimeSinceStartup < limit)
        {
            Protect();
            yield return null;
        }
        SliceRoot root = SliceRoot.Instance;
        bool safe = SaveSandbox.Active && SaveManager.Instance != null && SaveManager.Instance.IsSandboxed
                    && Application.productName.Contains("Izole");
        if (root == null || root.Player == null || !safe)
        {
            File.WriteAllText(output, "{\"ok\": false, \"error\": \"dilim, derinlik kamerasi ya da kayit yalitimi hazir degil\"}");
            Application.Quit(3);
            yield break;
        }
        SliceState.breathCamera = false; // aci denetimleri ve olcumler sabit aciyla yapilir
        lastHealth = root.Player.currentHealth;
        root.Player.OnHealthChanged += (current, max) =>
        {
            healthEvents++;
            if (current < lastHealth - 0.001f) hits++;
            lastHealth = current;
        };

        json.Append("{\"schema\": \"tb.slice-perf/2\", \"unity\": ").Append(Quote(Application.unityVersion))
            .Append(", \"gpu\": ").Append(Quote(SystemInfo.graphicsDeviceName))
            .Append(", \"cpu\": ").Append(Quote(SystemInfo.processorType.Trim()))
            .Append(", \"api\": ").Append(Quote(SystemInfo.graphicsDeviceType.ToString()))
            .Append(", \"fullscreen\": ").Append(Screen.fullScreen ? "true" : "false")
            .Append(", \"validateOnly\": ").Append(validateOnly ? "true" : "false")
            .Append(", \"condition\": \"development build, vSync kapali, hiz siniri yok, pencere ekran disinda, bot yok, oyuncu hasar almaz\"")
            .Append(", \"scope\": {\"frameMs\": \"kareler arasi gercek sure\", \"cpuFrameMs\": \"FrameTiming, bekleme dahil\", ")
            .Append("\"cpuMainMs\": \"ana is parcacigi\", \"cpuRenderMs\": \"yalniz render is parcacigi\", ")
            .Append("\"gpuMs\": \"butun karenin GPU suresi; gecis ayrimi DEGIL\", ")
            .Append("\"counters\": \"butun kameralar ve golge gecisleri birlikte (2D yakalama, yansima, sahne)\", ")
            .Append("\"gfxUsedMB\": \"Unity Gfx Used Memory sayaci; surucunun toplam VRAM kullanimi DEGIL\"}")
            .Append(", \"cases\": [");

        string[] args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "-tbFixed") >= 0)
        {
            yield return FixedBench(root, Array.IndexOf(args, "-tbFixedCore") >= 0);
            bool fixedOk = allValid && logErrors == 0;
            json.Append(", \"logErrors\": ").Append(logErrors).Append(", \"logSamples\": [");
            for (int i = 0; i < logSamples.Count; i++) json.Append(i > 0 ? ", " : "").Append(Quote(logSamples[i]));
            json.Append("], \"ok\": ").Append(fixedOk ? "true" : "false").Append('}');
            File.WriteAllText(output, json.ToString());
            Application.Quit(fixedOk ? 0 : 4);
            yield break;
        }

        yield return Case(root, "T0_1", 0, 0, 1);
        json.Append("], \"alignment\": ");
        yield return Alignment(root);
        json.Append(", \"variants\": ");
        yield return Variants(root);
        json.Append(", \"measured\": [");
        first = true;
        if (!validateOnly)
        {
            yield return Case(root, "T3_1", 3, -1, 1);
            yield return Case(root, "T0_14", 0, 2, 14);
            // A-B-A: A1, A2 ve A3 ayni kosuldur; B farki ancak A'lar arasi sapmadan buyukse maliyettir.
            yield return Case(root, "T3_14_A1", 3, -1, 14);
            AstralPlanarReflection reflection = FindAnyObjectByType<AstralPlanarReflection>();
            AstralRenderScope scope = AstralRenderScope.Current;
            if (reflection != null && scope != null && scope.settings != null)
            {
                reflection.Release(); // dokuyu ve zemin parametresini de kapatir (yalniz kamerayi kapatmak eski dokuyu birakirdi)
                yield return Case(root, "T3_14_B_yansimaKapali", 3, -1, 14);
                reflection.Configure(scope.settings);
            }
            yield return Case(root, "T3_14_A2", 3, -1, 14);
            AstralEnvironment env = FindAnyObjectByType<AstralEnvironment>();
            if (env != null && env.moon != null)
            {
                LightShadows before = env.moon.shadows;
                env.moon.shadows = LightShadows.None;
                yield return Case(root, "T3_14_B_ayGolgesiKapali", 3, -1, 14);
                env.moon.shadows = before;
            }
            yield return Case(root, "T3_14_A3", 3, -1, 14);
            // Parca anahtarlari (tek tek; bellek geri verilmez). Iz yalniz savurus varken cizilir: bot yok, dusman izleri olur.
            AstralFeatures.Trails = false;
            yield return Case(root, "T3_14_B_izlerKapali", 3, -1, 14);
            AstralFeatures.Trails = true;
            yield return Case(root, "T3_14_A4", 3, -1, 14);
            AstralFeatures.Channels = false;
            yield return Case(root, "T3_14_B_kanallarKapali", 3, -1, 14);
            AstralFeatures.Channels = true;
            yield return Case(root, "T3_14_A5", 3, -1, 14);
            AstralFeatures.Foreground = false;
            yield return Case(root, "T3_14_B_onPlanKapali", 3, -1, 14);
            AstralFeatures.Foreground = true;
            yield return Case(root, "T3_14_A6", 3, -1, 14);
        }

        json.Append("], \"redOverlay\": ");
        yield return RedOverlay(root);
        json.Append(", \"playerDeath\": ");
        yield return PlayerDeath();
        bool ok = allValid && logErrors == 0;
        json.Append(", \"logErrors\": ").Append(logErrors).Append(", \"logSamples\": [");
        for (int i = 0; i < logSamples.Count; i++) json.Append(i > 0 ? ", " : "").Append(Quote(logSamples[i]));
        json.Append("], \"allCasesValid\": ").Append(allValid ? "true" : "false").Append(", \"ok\": ").Append(ok ? "true" : "false").Append('}');
        File.WriteAllText(output, json.ToString());
        Application.Quit(ok ? 0 : 4);
    }

    private static int Living()
    {
        int n = 0;
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
            if (e != null && !e.IsDying) n++;
        return n;
    }

    // Yalniz olcum: oyuncu hasar almaz. Can ilk andan beri doludur, HUD da onu gosterir (sonradan sessizce doldurulmaz).
    private void Protect()
    {
        SliceRoot root = SliceRoot.Instance;
        PlayerController controller = root != null && root.Player != null ? root.Player.GetComponent<PlayerController>() : null;
        if (controller != null) controller.IsInvulnerable = protect;
        FixedTick(); // yalniz -tbFixed kosusunda is yapar
    }

    /// <summary>phase &lt; 0: dalga oldugu gibi kalir.</summary>
    private IEnumerator Case(SliceRoot root, string label, int tier, int phase, int expected)
    {
        if (phase >= 0 && root.Phase != phase)
        {
            root.StartPhase(phase);
            for (int i = 0; i < 5; i++)
            {
                Protect();
                yield return null;
            }
        }
        SliceState.lockedTier = tier;
        float limit = Time.realtimeSinceStartup + 25f;
        while (Living() < expected && Time.realtimeSinceStartup < limit)
        {
            Protect();
            yield return null;
        }
        for (int i = 0; i < Warmup; i++)
        {
            Protect();
            yield return null;
        }

        string[] names = { "Batches Count", "Draw Calls Count", "SetPass Calls Count", "Triangles Count", "Vertices Count", "Shadow Casters Count" };
        var recorders = new ProfilerRecorder[names.Length];
        for (int i = 0; i < names.Length; i++) recorders[i] = ProfilerRecorder.StartNew(ProfilerCategory.Render, names[i]);
        ProfilerRecorder gfx = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
        var lists = new SortedDictionary<string, List<double>>(StringComparer.Ordinal);

        void Add(string key, double value)
        {
            if (!lists.TryGetValue(key, out List<double> list)) lists[key] = list = new List<double>(Samples);
            list.Add(value);
        }

        int atTier = 0, atCount = 0, healthBefore = healthEvents;
        for (int i = 0; i < Samples; i++)
        {
            Protect();
            FrameTimingManager.CaptureFrameTimings();
            yield return null;
            Add("frameMs", Time.unscaledDeltaTime * 1000.0);
            if (FrameTimingManager.GetLatestTimings(1, timing) == 1)
            {
                // 0 "olculemedi" demektir: katilmaz; ornek sayisi (n) bunu gosterir.
                if (timing[0].cpuFrameTime > 0) Add("cpuFrameMs", timing[0].cpuFrameTime);
                if (timing[0].cpuMainThreadFrameTime > 0) Add("cpuMainMs", timing[0].cpuMainThreadFrameTime);
                if (timing[0].cpuRenderThreadFrameTime > 0) Add("cpuRenderMs", timing[0].cpuRenderThreadFrameTime);
                if (timing[0].gpuFrameTime > 0) Add("gpuMs", timing[0].gpuFrameTime);
            }
            for (int k = 0; k < names.Length; k++)
                if (recorders[k].Valid) Add(names[k], recorders[k].LastValue);
            if (gfx.Valid) Add("gfxUsedMB", gfx.LastValue / 1048576.0);
            if (TempoManager.Instance != null && (int)TempoManager.Instance.CurrentTier == tier) atTier++;
            if (Living() == expected) atCount++;
        }
        foreach (ProfilerRecorder r in recorders) r.Dispose();
        gfx.Dispose();

        json.Append(first ? "" : ", ").Append("{\"case\": ").Append(Quote(label)).Append(", \"samples\": ").Append(Samples)
            .Append(", \"framesAtTier\": ").Append(atTier).Append(", \"framesAtEnemyCount\": ").Append(atCount);
        first = false;

        // Hic orneklenmeyen ya da surekli 0 gelen sayac gecerli bir olcum degildir: deger yazilmaz.
        var required = new List<string>(names) { "gpuMs", "cpuMainMs", "cpuRenderMs", "gfxUsedMB" };
        var unmeasured = new List<string>();
        foreach (string name in required)
        {
            if (lists.TryGetValue(name, out List<double> values) && !values.TrueForAll(x => x <= 0.0)) continue;
            unmeasured.Add(name);
            lists.Remove(name);
        }
        json.Append(", \"olculemedi\": ").Append(Quote(string.Join(", ", unmeasured)));
        foreach (KeyValuePair<string, List<double>> pair in lists)
        {
            pair.Value.Sort();
            json.Append(", ").Append(Quote(pair.Key)).Append(": {\"n\": ").Append(pair.Value.Count)
                .Append(", \"median\": ").Append(Num(pair.Value[pair.Value.Count / 2]))
                .Append(", \"p95\": ").Append(Num(pair.Value[(int)(pair.Value.Count * 0.95)])).Append('}');
        }

        var failures = new List<string>();
        if (atTier < Samples * 0.95f) failures.Add("kademe " + atTier + "/" + Samples);
        if (atCount < Samples * 0.95f) failures.Add("dusman sayisi " + atCount + "/" + Samples);
        if (healthEvents != healthBefore) failures.Add("olcum sirasinda can degisti");
        if (root.Player.currentHealth < root.Player.maxHealth - 0.01f)
            failures.Add("can dolu degil: " + Num(root.Player.currentHealth) + "/" + Num(root.Player.maxHealth));
        yield return Validate(root, label, failures);
        json.Append(", \"valid\": ").Append(failures.Count == 0 ? "true" : "false").Append(", \"failures\": [");
        for (int i = 0; i < failures.Count; i++) json.Append(i > 0 ? ", " : "").Append(Quote(failures[i]));
        json.Append("]}");
        if (failures.Count > 0) allValid = false;
    }

    /// <summary>Goruntunun dilimi gercekten gosterdigini kanitlar. Olcumden SONRA calisir, sureleri etkilemez.</summary>
    private IEnumerator Validate(SliceRoot root, string label, List<string> failures)
    {
        Camera cam = IsoStage.ActiveCamera;
        if (cam == null)
        {
            failures.Add("derinlik kamerasi kapali");
            yield break;
        }
        // Goruntu karsilastirmasindan ONCE sahne sabitlenir (sureler bitti): beyinler fin4'te dogrulanan yolla durur, kamera
        // gercekten durana kadar beklenir. timeScale TAM sifir olamaz: GameStateGuard sifiri 3 karede 1'e dondurur ve oyun
        // karsilastirilan kareler arasinda akardi.
        float timeScale = Time.timeScale;
        List<EnemyBrain> held = HoldEnemies();
        bool settled = false;
        yield return CameraSettle(cam, x => settled = x);
        Time.timeScale = FrozenScale;
        if (!settled) failures.Add("kamera durmadi: goruntu karsilastirmasi gecersiz");
        // 1) Kamera: bakisin zemin duzlemiyle yaptigi gercek aci ve gorus acisi.
        Vector3 groundNormal = Iso3DSettings.Tilt * Vector3.up;
        float elevation = Mathf.Asin(Mathf.Clamp(-Vector3.Dot(cam.transform.forward, groundNormal), -1f, 1f)) * Mathf.Rad2Deg;
        float wanted = SliceState.diagonal ? 35f : SliceState.CameraAngles[SliceState.cameraIndex];
        if (Mathf.Abs(elevation - wanted) > 0.5f) failures.Add("kamera acisi " + Num(elevation) + ", beklenen " + Num(wanted));
        if (Mathf.Abs(cam.fieldOfView - 24f) > 0.1f) failures.Add("FOV " + Num(cam.fieldOfView));

        // 2) Kahraman kadrajda.
        Vector3 at = root.Player.transform.position;
        Vector3 hero = cam.WorldToViewportPoint(new Vector3(at.x, at.y, Iso3DSettings.DepthForY(at.y)) + groundNormal * 0.9f);
        if (hero.z <= 0f || hero.x < 0.05f || hero.x > 0.95f || hero.y < 0.05f || hero.y > 0.95f)
            failures.Add("kahraman kadraj disinda " + hero.ToString("F2"));

        // 3) Merkez isininin zemin duzlemini kestigi nokta, zemin aginin GERCEK sinirlarinin icinde mi? Egilmemis
        // (toplulastirilmis) zeminin y boyutu birkac santimetredir.
        bool inlaySeen = false, inlayUv = true, inlayMode2 = false;
        Renderer floor = null;
        int staticBatched = 0, environmentRenderers = 0, errorShaders = 0;
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null) continue; // bos yuva shader hatasi degildir
                if (m.shader == null || m.shader.name == "Hidden/InternalErrorShader" || !m.shader.isSupported)
                {
                    errorShaders++;
                    break;
                }
                if (m.shader.name == "TempoBlade/AstralFloor") floor = r;
            }
            if (root.environment == null || !r.transform.IsChildOf(root.environment.transform)) continue;
            if (r.name.StartsWith("Inlay_", StringComparison.Ordinal) && r.GetComponent<MeshFilter>() is MeshFilter inlay && inlay.sharedMesh != null)
            {
                inlaySeen = true;
                inlayUv &= inlay.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord2);
                // Mod 2: shader gecerliligi UV3.y'den okur. Kanalin VARLIGI denetlenir; degerler build'de okunamaz.
                foreach (Material m in r.sharedMaterials)
                    if (m != null && m.HasProperty("_TempoChannel") && Mathf.RoundToInt(m.GetFloat("_TempoChannel")) == 2)
                    {
                        inlayMode2 = true;
                        inlayUv &= inlay.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord3);
                    }
            }
            environmentRenderers++;
            if (r.isPartOfStaticBatch) staticBatched++;
        }
        if (!inlaySeen || !inlayUv) failures.Add("kakma UV kanallari (TexCoord2, mod 2'de TexCoord3): bulundu=" + inlaySeen
            + " kanal=" + inlayUv + " mod2=" + inlayMode2);
        if (AstralForeground.Instance == null || AstralForeground.Instance.leftPrefab == null || AstralForeground.Instance.rightPrefab == null)
            failures.Add("on plan bileseni ya da parcalari yok");
        Bounds floorBounds = floor != null ? floor.bounds : new Bounds();
        Ray centre = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float denominator = Vector3.Dot(centre.direction, groundNormal);
        Vector3 hit = centre.origin + centre.direction
            * (Mathf.Abs(denominator) > 1e-5f ? -Vector3.Dot(centre.origin, groundNormal) / denominator : 0f);
        Bounds tolerant = floorBounds;
        tolerant.Expand(0.5f);
        if (floor == null) failures.Add("zemin agi yok (TempoBlade/AstralFloor)");
        else
        {
            if (floorBounds.size.y < 5f) failures.Add("zemin egik degil: gercek sinir " + floorBounds.size.ToString("F2"));
            if (!tolerant.Contains(hit)) failures.Add("merkez isini zemin sinirinin disinda: " + hit.ToString("F2"));
        }

        // 4) Pipeline, cozunurluk ve shader adi (EnemyShade'in kodda istedigi adla gercek arama).
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp == null || urp.name != "AstralPipeline") failures.Add("pipeline " + (urp != null ? urp.name : "yok"));
        if (Screen.width != 1920 || Screen.height != 1080 || cam.pixelWidth != 1920 || cam.pixelHeight != 1080)
            failures.Add("cozunurluk ekran " + Screen.width + "x" + Screen.height + ", kamera " + cam.pixelWidth + "x" + cam.pixelHeight);
        if (urp != null && Mathf.Abs(urp.renderScale - 1f) > 0.001f) failures.Add("render olcegi " + Num(urp.renderScale));
        bool unlit = Shader.Find("Universal Render Pipeline/Unlit") != null;
        if (!unlit) failures.Add("Shader.Find bulamadi: Universal Render Pipeline/Unlit (EnemyShade)");
        if (errorShaders > 0) failures.Add("hata veren ya da desteklenmeyen shader'li renderer: " + errorShaders);
        if (logErrors > 0) failures.Add("gunlukte hata/istisna: " + logErrors);

        // 5) Gercek piksel: zemini ve kahramani kapatmak goruntuyu degistiriyor mu? Sahne yukarida sabitlendi.
        for (int i = 0; i < 5; i++) yield return null;
        yield return new WaitForEndOfFrame();
        Texture2D normal = ScreenCapture.CaptureScreenshotAsTexture();
        Vector3 shotAt = cam.transform.position;
        Quaternion shotTurn = cam.transform.rotation;
        float scaleAtNormal = Time.timeScale;
        File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(output), "perf_" + label + ".png"), normal.EncodeToPNG());
        for (int i = 0; i < 3; i++) yield return null;
        yield return new WaitForEndOfFrame();
        Texture2D control = ScreenCapture.CaptureScreenshotAsTexture(); // hicbir sey kapatilmadan: ayni kare araliginda gurultu
        float movedControl = CameraMoved(cam, shotAt, shotTurn), movedHidden = -1f;
        float noise = Changed(normal, control, 0.35f), fullNoise = Changed(normal, control, 1f);
        float floorChange = -1f;
        if (floor != null)
        {
            floor.forceRenderingOff = true;
            for (int i = 0; i < 3; i++) yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D hidden = ScreenCapture.CaptureScreenshotAsTexture();
            movedHidden = CameraMoved(cam, shotAt, shotTurn);
            floorChange = Changed(normal, hidden, 0.35f);
            Destroy(hidden);
            floor.forceRenderingOff = false;
        }
        var heroRenderers = new List<Renderer>();
        foreach (Renderer r in root.Player.GetComponentsInChildren<Renderer>(false))
            if (r.enabled && !r.forceRenderingOff && (r is SkinnedMeshRenderer || r is MeshRenderer)) heroRenderers.Add(r);
        foreach (Renderer r in heroRenderers) r.forceRenderingOff = true;
        for (int i = 0; i < 3; i++) yield return null;
        yield return new WaitForEndOfFrame();
        Texture2D noHero = ScreenCapture.CaptureScreenshotAsTexture();
        // Kahramanin kendi kutusu: ekranin baska yerindeki hareket (sis, parcacik) kahraman sayilmasin.
        float heroChange = ChangedAround(normal, noHero, hero, 0.06f, 0.12f);
        float heroNoise = ChangedAround(normal, control, hero, 0.06f, 0.12f);
        foreach (Renderer r in heroRenderers)
            if (r != null) r.forceRenderingOff = false;
        string boxText = "";
        bool[] silhouette = Silhouette(root, cam, out int silhouettePixels, out int unreadable);
        if (silhouettePixels > 0)
        {
            int boxPixels = Mathf.RoundToInt(0.12f * Screen.width * 0.24f * Screen.height / 4f);
            boxText = "siluet/kutu=" + Num((float)silhouettePixels / boxPixels)
                + " gizlemeSiluetIci=" + Num(MaskShare(normal, noHero, silhouette, true, hero, 18))
                + " gizlemeSiluetDisi=" + Num(MaskShare(normal, noHero, silhouette, false, hero, 18))
                + " gurultuSiluetIci=" + Num(MaskShare(normal, control, silhouette, true, hero, 18))
                + " gurultuSiluetDisi=" + Num(MaskShare(normal, control, silhouette, false, hero, 18));
        }
        float maskNoise = silhouettePixels > 0 ? MaskShare(normal, control, silhouette, true, hero, IdThreshold) : 1f;
        Destroy(noHero);
        Destroy(control);
        Destroy(normal);
        float coverage = -1f, leak = -1f, moved = -1f, blocked = -1f;
        yield return HeroMask(root, cam, label, (c, l, m) => { coverage = c; leak = l; moved = m; });
        bool HeroSeen(float c) => c >= 0.6f && c >= maskNoise * 3f;
        if (!occluderTested)
        {
            // Karsi deneme: kahraman bir levhanin arkasinda. Denetim burada KALMALI; gecerse denetimin kendisi gecersizdir.
            occluderTested = true;
            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(plate.GetComponent<Collider>());
            plate.layer = Iso3DLayer.Index;
            Vector3 body = new Vector3(at.x, at.y, Iso3DSettings.DepthForY(at.y)) + groundNormal * 0.9f;
            plate.transform.SetPositionAndRotation(body - cam.transform.forward * 4f, cam.transform.rotation);
            plate.transform.localScale = new Vector3(4f, 4f, 0.05f);
            Material plateMaterial = IdMaterial(Color.gray);
            plate.GetComponent<MeshRenderer>().sharedMaterial = plateMaterial;
            yield return HeroMask(root, cam, label + "_ENGEL", (c, l, m) => blocked = c);
            Destroy(plate);
            Destroy(plateMaterial);
            for (int i = 0; i < 3; i++) yield return null;
            if (blocked < 0f || HeroSeen(blocked)) failures.Add("engel karsi denemesi kalmadi: kaplama " + Num(blocked));
        }
        int running = RunningBrains();
        float scaleAtEnd = Time.timeScale;
        string counters = "";
        if (!floorCountersTested && floor != null)
        {
            floorCountersTested = true;
            yield return FloorCounters(cam, floor, noise, failures, x => counters = x);
        }
        Time.timeScale = timeScale;
        ReleaseEnemies(held);
        bool released = held.TrueForAll(b => b == null || b.IsDying || (bool)BrainReady.GetValue(b));
        if (FloorMissing(floorChange, noise))
            failures.Add("zemin goruntude degil: merkezde degisen piksel " + Num(floorChange) + " (gurultu " + Num(noise) + ")");
        // Ek sartlar yalniz SIKILASTIRIR; ustteki sinir degismedi.
        if (movedControl > CameraStill || movedHidden > CameraStill || movedHidden < 0f)
            failures.Add("karsilastirma sirasinda kamera oynadi: " + Num(movedControl) + " / " + Num(movedHidden));
        if (running != 0) failures.Add("karsilastirma sirasinda calisan dusman beyni: " + running);
        if (scaleAtNormal != FrozenScale || scaleAtEnd != FrozenScale)
            failures.Add("karsilastirma sirasinda oyun zamani akti: " + scaleAtNormal.ToString("R", CultureInfo.InvariantCulture)
                + " -> " + scaleAtEnd.ToString("R", CultureInfo.InvariantCulture));
        if (!released) failures.Add("dusman beyni geri acilmadi");
        if (silhouettePixels == 0 || unreadable > 0)
            failures.Add("kahraman silueti kurulamadi: piksel " + silhouettePixels + ", okunamayan ag " + unreadable);
        else if (!HeroSeen(coverage))
            failures.Add("kahraman goruntude degil: siluetin gorunen orani " + Num(coverage) + " (en az 0.6, gurultu " + Num(maskNoise) + ")");

        var cameras = new List<string>();
        foreach (Camera c in Camera.allCameras)
            cameras.Add(c.name + " d" + c.depth.ToString("F0", CultureInfo.InvariantCulture) + " "
                + (c.targetTexture != null ? c.targetTexture.name : "EKRAN"));
        json.Append(", \"evidence\": {\"elevationDeg\": ").Append(Num(elevation)).Append(", \"fov\": ").Append(Num(cam.fieldOfView))
            .Append(", \"cameraEuler\": ").Append(Quote(cam.transform.eulerAngles.ToString("F1")))
            .Append(", \"heroViewport\": ").Append(Quote(hero.ToString("F2")))
            .Append(", \"floorBoundsCentre\": ").Append(Quote(floorBounds.center.ToString("F2")))
            .Append(", \"floorBoundsSize\": ").Append(Quote(floorBounds.size.ToString("F2")))
            .Append(", \"floorStaticBatched\": ").Append(floor != null && floor.isPartOfStaticBatch ? "true" : "false")
            .Append(", \"environmentEuler\": ")
            .Append(Quote(root.environment != null ? root.environment.transform.eulerAngles.ToString("F1") : "yok"))
            .Append(", \"environmentRenderers\": ").Append(environmentRenderers).Append(", \"staticBatched\": ").Append(staticBatched)
            .Append(", \"centreHit\": ").Append(Quote(hit.ToString("F2")))
            .Append(", \"pixelNoise\": ").Append(Num(noise)).Append(", \"fullFrameNoise\": ").Append(Num(fullNoise))
            .Append(", \"floorPixelChange\": ").Append(Num(floorChange))
            .Append(", \"cameraSettled\": ").Append(settled ? "true" : "false")
            .Append(", \"cameraMovedControl\": ").Append(Num(movedControl)).Append(", \"cameraMovedHidden\": ").Append(Num(movedHidden))
            .Append(", \"heldBrains\": ").Append(held.Count).Append(", \"runningBrains\": ").Append(running)
            .Append(", \"brainsReleased\": ").Append(released ? "true" : "false")
            .Append(", \"frozenScaleKept\": ").Append(scaleAtNormal == FrozenScale && scaleAtEnd == FrozenScale ? "true" : "false")
            .Append(", \"floorCounters\": ").Append(counters.Length > 0 ? counters : "null")
            .Append(", \"heroPixelChange\": ").Append(Num(heroChange)).Append(", \"heroPixelNoise\": ").Append(Num(heroNoise))
            .Append(", \"inlayMode2\": ").Append(inlayMode2 ? "true" : "false")
            .Append(", \"inlayUvOk\": ").Append(inlaySeen && inlayUv ? "true" : "false")
            .Append(", \"heroBoxBreakdown\": ").Append(Quote(boxText))
            .Append(", \"heroSilhouettePixels\": ").Append(silhouettePixels).Append(", \"heroUnreadableMeshes\": ").Append(unreadable)
            .Append(", \"heroMaskCoverage\": ").Append(Num(coverage)).Append(", \"heroMaskNoise\": ").Append(Num(maskNoise))
            .Append(", \"heroMaskLeak\": ").Append(Num(leak)).Append(", \"heroSilhouetteMoved\": ").Append(Num(moved))
            .Append(", \"heroMaskBehindPlate\": ").Append(Num(blocked))
            .Append(", \"heroRenderers\": ").Append(heroRenderers.Count)
            .Append(", \"unlitShaderFound\": ").Append(unlit ? "true" : "false").Append(", \"errorShaders\": ").Append(errorShaders)
            .Append(", \"renderScale\": ").Append(Num(urp != null ? urp.renderScale : -1f))
            .Append(", \"cameras\": ").Append(Quote(string.Join("; ", cameras))).Append('}');
    }

    private const float FrozenScale = 0.0001f, CameraStill = 0.001f;
    private bool floorCountersTested;

    private static bool FloorMissing(float change, float noise) => change < Mathf.Max(0.25f, noise * 3f);

    /// <summary>Kameranin yer degistirmesi (m) ile donusunun (derece) buyugu.</summary>
    private static float CameraMoved(Camera cam, Vector3 at, Quaternion turn) =>
        Mathf.Max(Vector3.Distance(cam.transform.position, at), Quaternion.Angle(cam.transform.rotation, turn));

    /// <summary>Calisan beyinleri durdurur (EnemyBase acik kalir), uyari ve savurusu kapatir, govdeyi durdurur. Yalniz durdurduklarini dondurur.</summary>
    private static List<EnemyBrain> HoldEnemies()
    {
        var held = new List<EnemyBrain>();
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
        {
            if (!(e is EnemyBrain brain) || e.IsDying || BrainReady == null || !(bool)BrainReady.GetValue(brain)) continue;
            BrainReady.SetValue(brain, false);
            held.Add(brain);
            EnemyAttackTelegraph t = e.GetComponent<EnemyAttackTelegraph>();
            if (t != null) t.Cancel();
            EnemyBladeSwing swing = e.GetComponent<EnemyBladeSwing>();
            if (swing != null) swing.Cancel();
            Rigidbody2D body = e.GetComponent<Rigidbody2D>();
            if (body != null) body.linearVelocity = Vector2.zero;
        }
        return held;
    }

    private static void ReleaseEnemies(List<EnemyBrain> held)
    {
        foreach (EnemyBrain brain in held)
            if (brain != null && !brain.IsDying) BrainReady.SetValue(brain, true);
    }

    // Beyni olmayan ya da beyni okunamayan dusman da "calisiyor" sayilir: kanit yoksa gecmez.
    private static int RunningBrains()
    {
        int n = 0;
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
            if (e != null && !e.IsDying && (!(e is EnemyBrain brain) || BrainReady == null || (bool)BrainReady.GetValue(brain))) n++;
        return n;
    }

    /// <summary>Art arda 20 kare kipirdamayan kamera; en cok 6 sn beklenir (tepme ve odak kaymasi olceksiz zamanla soner).</summary>
    private IEnumerator CameraSettle(Camera cam, Action<bool> done)
    {
        int still = 0;
        float limit = Time.realtimeSinceStartup + 6f;
        Vector3 at = cam.transform.position;
        Quaternion turn = cam.transform.rotation;
        while (still < 20 && Time.realtimeSinceStartup < limit)
        {
            Protect();
            yield return new WaitForEndOfFrame();
            still = CameraMoved(cam, at, turn) < CameraStill * 0.1f ? still + 1 : 0;
            at = cam.transform.position;
            turn = cam.transform.rotation;
        }
        done(still >= 20);
    }

    /// <summary>
    /// Kasten bozulmus iki durum; ikisi de YAKALANMALI. (1) Zemin zaten gorunmuyor: kapatmak goruntuyu degistirmez.
    /// (2) Kamera iki kare arasinda doner: hem kamera olcusu hem piksel gurultusu bunu gostermeli.
    /// </summary>
    private IEnumerator FloorCounters(Camera cam, Renderer floor, float noise, List<string> failures, Action<string> done)
    {
        floor.forceRenderingOff = true;
        for (int i = 0; i < 3; i++) yield return null;
        yield return new WaitForEndOfFrame();
        Texture2D a = ScreenCapture.CaptureScreenshotAsTexture();
        for (int i = 0; i < 3; i++) yield return null;
        yield return new WaitForEndOfFrame();
        Texture2D b = ScreenCapture.CaptureScreenshotAsTexture();
        float invisible = Changed(a, b, 0.35f);
        bool invisibleCaught = invisible >= 0f && FloorMissing(invisible, noise);
        Destroy(a);
        Destroy(b);
        floor.forceRenderingOff = false;
        for (int i = 0; i < 3; i++) yield return null;
        yield return new WaitForEndOfFrame();
        Texture2D still = ScreenCapture.CaptureScreenshotAsTexture();
        Vector3 at = cam.transform.position;
        Quaternion turn = cam.transform.rotation;
        // IsoStage.SliceYaw kullanilamaz: SliceRoot.ApplyCamera onu her karede yazar (uz_kapali'da kamera hic oynamadi).
        // Oyunun kendi aci ayari degistirilir; hata olsa da eski deger geri konur.
        int angle = SliceState.cameraIndex;
        float moved = 0f, movingNoise = 0f;
        try
        {
            SliceState.cameraIndex = (angle + 1) % SliceState.CameraAngles.Length;
            for (int i = 0; i < 3; i++) yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D shifted = ScreenCapture.CaptureScreenshotAsTexture();
            moved = CameraMoved(cam, at, turn);
            movingNoise = Changed(still, shifted, 0.35f);
            Destroy(shifted);
        }
        finally
        {
            SliceState.cameraIndex = angle;
        }
        Destroy(still);
        for (int i = 0; i < 3; i++) yield return null;
        yield return new WaitForEndOfFrame();
        float back = CameraMoved(cam, at, turn);
        bool movingCaught = moved > CameraStill && movingNoise > Mathf.Max(0.05f, noise * 3f);
        if (!invisibleCaught) failures.Add("karsi deneme yakalanmadi: gorunmez zemin " + Num(invisible) + " (gurultu " + Num(noise) + ")");
        if (!movingCaught) failures.Add("karsi deneme yakalanmadi: oynayan kamera " + Num(moved) + ", piksel " + Num(movingNoise));
        if (back > CameraStill) failures.Add("karsi denemeden sonra kamera geri donmedi: " + Num(back));
        done("{\"invisibleChange\": " + Num(invisible) + ", \"invisibleCaught\": " + (invisibleCaught ? "true" : "false")
            + ", \"cameraMoved\": " + Num(moved) + ", \"movingNoise\": " + Num(movingNoise)
            + ", \"movingCaught\": " + (movingCaught ? "true" : "false") + ", \"cameraBack\": " + Num(back) + "}");
    }

    private const int IdThreshold = 150;

    private static Material IdMaterial(Color color)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.DontSave };
        m.SetColor("_BaseColor", color);
        return m;
    }

    private static List<SkinnedMeshRenderer> HeroBody(SliceRoot root)
    {
        var list = new List<SkinnedMeshRenderer>();
        foreach (SkinnedMeshRenderer r in root.Player.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            if (r.enabled && !r.forceRenderingOff && r.sharedMesh != null && r.sharedMaterial != null && r.sharedMaterial.renderQueue <= 2500)
                list.Add(r);
        return list;
    }

    /// <summary>Beklenen siluet (yari cozunurluk): pozlanmis ag islemcide kameraya izdusurulur; goruntuden bagimsizdir.</summary>
    private static bool[] Silhouette(SliceRoot root, Camera cam, out int pixels, out int unreadable)
    {
        int w = Screen.width / 2, h = Screen.height / 2;
        var grid = new bool[w * h];
        pixels = unreadable = 0;
        var mesh = new Mesh();
        foreach (SkinnedMeshRenderer r in HeroBody(root))
        {
            r.BakeMesh(mesh, true); // sonuc agi her zaman okunur; kaynak agin isReadable olmasi sart degil
            if (mesh.vertexCount == 0 || mesh.vertexCount != r.sharedMesh.vertexCount)
            {
                unreadable++;
                continue;
            }
            Vector3[] v = mesh.vertices;
            int[] tri = mesh.triangles;
            Matrix4x4 m = r.transform.localToWorldMatrix;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = cam.WorldToViewportPoint(m.MultiplyPoint3x4(v[i]));
                v[i] = new Vector3(p.x * w, p.y * h, p.z);
            }
            for (int i = 0; i + 2 < tri.Length; i += 3)
            {
                Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]];
                if (a.z <= 0f || b.z <= 0f || c.z <= 0f) continue;
                float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                if (Mathf.Abs(area) < 1e-6f) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x))), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x, c.x)));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y, c.y))), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y, c.y)));
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float u = ((b.x - px) * (c.y - py) - (b.y - py) * (c.x - px)) / area;
                    float s = ((c.x - px) * (a.y - py) - (c.y - py) * (a.x - px)) / area;
                    if (u >= 0f && s >= 0f && u + s <= 1f) grid[y * w + x] = true;
                }
            }
        }
        Destroy(mesh);
        foreach (bool on in grid) if (on) pixels++;
        return grid;
    }

    private static int Difference(Color32 p, Color32 q) => Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b);

    /// <summary>Siluetin icinde (ya da eski olcum kutusunun siluet disinda kalan yerinde) esigi asan piksel orani.</summary>
    private static float MaskShare(Texture2D a, Texture2D b, bool[] mask, bool inside, Vector3 centre, int threshold)
    {
        int w = Screen.width / 2, h = Screen.height / 2, changed = 0, total = 0;
        if (a.width != Screen.width || b.width != Screen.width || a.height != Screen.height || b.height != Screen.height) return -1f;
        Color32[] x = a.GetPixels32(), y = b.GetPixels32();
        for (int py = 0; py < h; py++)
        for (int px = 0; px < w; px++)
        {
            if (mask[py * w + px] != inside) continue;
            if (!inside && (Mathf.Abs((px + 0.5f) / w - centre.x) > 0.06f || Mathf.Abs((py + 0.5f) / h - centre.y) > 0.12f)) continue;
            total++;
            int k = py * 2 * a.width + px * 2;
            if (Difference(x[k], y[k]) > threshold) changed++;
        }
        return total > 0 ? (float)changed / total : -1f;
    }

    /// <summary>
    /// Kimlik maskesi: govde bir kare beyaz, bir kare siyah duz malzemeyle cizilir; buyuk fark yalniz gorunen govdedir.
    /// Malzeme ve bloklar cizimden hemen once konur (suruculer her kare geri yazabilir), sonra ilk halleri geri konur.
    /// done(kaplama, siluet disinda kalan maske / siluet, iki kare arasinda siluetin degisen orani).
    /// </summary>
    private IEnumerator HeroMask(SliceRoot root, Camera cam, string label, Action<float, float, float> done)
    {
        List<SkinnedMeshRenderer> body = HeroBody(root);
        var materials = new List<Material[]>();
        var blocks = new List<MaterialPropertyBlock[]>();
        foreach (SkinnedMeshRenderer r in body)
        {
            Material[] own = r.sharedMaterials;
            materials.Add(own);
            var saved = new MaterialPropertyBlock[own.Length + 1];
            for (int i = 0; i <= own.Length; i++)
            {
                saved[i] = new MaterialPropertyBlock();
                if (i == own.Length) r.GetPropertyBlock(saved[i]);
                else r.GetPropertyBlock(saved[i], i);
            }
            blocks.Add(saved);
        }
        Material white = IdMaterial(Color.white), black = IdMaterial(Color.black);
        Material current = white;
        Action<ScriptableRenderContext, List<Camera>> apply = (context, cameras) =>
        {
            for (int k = 0; k < body.Count; k++)
            {
                if (body[k] == null) continue;
                var fill = new Material[materials[k].Length];
                for (int i = 0; i < fill.Length; i++)
                {
                    fill[i] = current;
                    body[k].SetPropertyBlock(null, i);
                }
                body[k].SetPropertyBlock(null);
                body[k].sharedMaterials = fill;
            }
        };
        bool[] first = Silhouette(root, cam, out int count, out _);
        Texture2D a = null, b = null;
        RenderPipelineManager.beginContextRendering += apply;
        try
        {
            for (int i = 0; i < 3; i++) yield return null;
            yield return new WaitForEndOfFrame();
            a = ScreenCapture.CaptureScreenshotAsTexture();
            current = black;
            for (int i = 0; i < 3; i++) yield return null;
            yield return new WaitForEndOfFrame();
            b = ScreenCapture.CaptureScreenshotAsTexture();
        }
        finally
        {
            RenderPipelineManager.beginContextRendering -= apply;
            for (int k = 0; k < body.Count; k++)
            {
                if (body[k] == null) continue;
                body[k].sharedMaterials = materials[k];
                int slots = materials[k].Length;
                for (int i = 0; i < slots; i++) body[k].SetPropertyBlock(blocks[k][i].isEmpty ? null : blocks[k][i], i);
                body[k].SetPropertyBlock(blocks[k][slots].isEmpty ? null : blocks[k][slots]);
            }
            Destroy(white);
            Destroy(black);
        }
        bool[] last = Silhouette(root, cam, out _, out _);
        string folder = Path.GetDirectoryName(output);
        File.WriteAllBytes(Path.Combine(folder, "perf_MASKE_" + label + "_beyaz.png"), a.EncodeToPNG());
        File.WriteAllBytes(Path.Combine(folder, "perf_MASKE_" + label + "_siyah.png"), b.EncodeToPNG());
        int w = Screen.width / 2, h = Screen.height / 2, seen = 0, outside = 0, different = 0;
        bool sized = a.width == Screen.width && b.width == Screen.width && a.height == Screen.height && b.height == Screen.height;
        Color32[] x = a.GetPixels32(), y = b.GetPixels32();
        for (int py = 0; sized && py < h; py++)
        for (int px = 0; px < w; px++)
        {
            int k = py * w + px, pixel = py * 2 * a.width + px * 2;
            if (first[k] != last[k]) different++;
            if (Difference(x[pixel], y[pixel]) <= IdThreshold) continue;
            if (first[k]) seen++;
            else outside++;
        }
        Destroy(a);
        Destroy(b);
        if (sized && count > 0) done((float)seen / count, (float)outside / count, (float)different / count);
        else done(-1f, -1f, -1f);
    }

    /// <summary>Merkez kutuda (kenarin verilen orani) belirgin degisen piksel orani; her 2 pikselde bir ornek.</summary>
    private static float Changed(Texture2D a, Texture2D b, float box) =>
        ChangedIn(a, b, 0.5f - box * 0.5f, 0.5f - box * 0.5f, 0.5f + box * 0.5f, 0.5f + box * 0.5f);

    private static float ChangedAround(Texture2D a, Texture2D b, Vector3 centre, float halfWidth, float halfHeight) =>
        ChangedIn(a, b, centre.x - halfWidth, centre.y - halfHeight, centre.x + halfWidth, centre.y + halfHeight);

    private static float ChangedIn(Texture2D a, Texture2D b, float u0, float v0, float u1, float v1)
    {
        if (a.width != b.width || a.height != b.height) return -1f;
        Color32[] x = a.GetPixels32(), y = b.GetPixels32();
        int w = a.width, h = a.height, changed = 0, total = 0;
        int left = Mathf.Clamp((int)(u0 * w), 0, w), right = Mathf.Clamp((int)(u1 * w), 0, w);
        int bottom = Mathf.Clamp((int)(v0 * h), 0, h), top = Mathf.Clamp((int)(v1 * h), 0, h);
        for (int py = bottom; py < top; py += 2)
        for (int px = left; px < right; px += 2)
        {
            Color32 p = x[py * w + px], q = y[py * w + px];
            total++;
            if (Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b) > 18) changed++;
        }
        return total > 0 ? (float)changed / total : -1f;
    }

    /// <summary>
    /// Kirmizi katmanin kaynagi: (a) hasarsiz T0 -> T3 gecisi, (b) hasar acikken. Kaynak GameFeelDirector'in kendi alanlarindan
    /// okunur (kenar parlamasi, dusuk can nabzi, son hasar, can orani) ve hasar karesinin merkezindeki ortu olculur:
    /// ayni karede katman kapatilip fark alinir. Performans olcumu DEGILDIR.
    /// </summary>
    private IEnumerator RedOverlay(SliceRoot root)
    {
        json.Append('[');
        SliceState.lockedTier = 0;
        for (int i = 0; i < 180; i++)
        {
            Protect();
            yield return null;
        }
        SliceState.lockedTier = 3;
        float peak = -1f;
        string peakText = "", transitionText = "kare alinmadi";
        int beforeTransition = healthEvents;
        for (int i = 0; i < 180; i++)
        {
            Protect();
            yield return null;
            string state = FeelState(root, out float alpha, out _);
            if (alpha <= peak) continue;
            peak = alpha;
            peakText = state;
            if (alpha < 0.3f || transitionText != "kare alinmadi") continue;
            string measured = "";
            yield return Overlay(root, "TANI_T3_gecis_tepe", text => measured = text);
            transitionText = measured;
        }
        yield return Shot("TANI_T3_gecis_hasarsiz");
        json.Append("{\"step\": \"T0->T3, hasar kapali\", \"healthEvents\": ").Append(healthEvents - beforeTransition)
            .Append(", \"peakEdgeAlpha\": ").Append(Num(peak)).Append(", \"state\": ").Append(Quote(peakText)).Append(", \"overlay\": ").Append(Quote(transitionText)).Append("}, ");

        // Uc ayri hasar; her birinden hemen sonra koruma acilir, yeni hasar olcume karismaz.
        string alone = "hasar gelmedi", layers = "hasar gelmedi", overlap = "hasar gelmedi", state1 = "";
        float eventAlpha = -1f;
        SliceState.lockedTier = -1; // yalniz hasar: kademe kilidi dususu hemen geri yukseltmesin
        bool got = false;
        yield return OneHit(root, value => got = value);
        if (got)
        {
            state1 = FeelState(root, out eventAlpha, out _);
            yield return HurtSeries(root, text => alone = text);
        }
        yield return OneHit(root, value => got = value);
        if (got) yield return Overlay(root, "TANI_T3_hasar", text => layers = text);
        SliceState.lockedTier = 3; // kilit, hasarin dusurdugu kademeyi geri yukseltir: dusus + yukselis ust uste
        for (int i = 0; i < 120; i++) yield return null;
        yield return OneHit(root, value => got = value);
        if (got) yield return HurtSeries(root, text => overlap = text);
        json.Append("{\"step\": \"hasar\", \"edgeAlphaAtEvent\": ").Append(Num(eventAlpha)).Append(", \"state\": ").Append(Quote(state1))
            .Append(", \"aloneNoTierLock\": ").Append(Quote(alone)).Append(", \"layers\": ").Append(Quote(layers))
            .Append(", \"withTierDropAndRise\": ").Append(Quote(overlap)).Append("}]");
    }

    /// <summary>
    /// Gercek oyuncuda olum: yeni gorunumde dort tur, sonra ayni build'de kapi kapali (eski modeller) dort tur. Ag okunabilirligi
    /// yalniz oyuncuda farklidir. Eski gorunumun sonucu ayri yazilir; yeni gorunumun hatasi ona yuklenmez.
    /// </summary>
    private IEnumerator PlayerDeath()
    {
        json.Append('[');
        bool firstRow = true;
        foreach (bool modern in new[] { true, false })
        {
            SliceRoot root = SliceRoot.Instance;
            SliceState.lockedTier = 0;
            SliceState.legacyLook = !modern;
            root.NotifyLook();
            for (int i = 0; i < 40; i++) yield return null;
            TempoTransitionFX transition = FindAnyObjectByType<TempoTransitionFX>(FindObjectsInactive.Include);
            bool veilOk = transition != null && transition.flashOverlay != null && transition.flashOverlay.enabled != modern;
            if (!veilOk) allValid = false;
            json.Append(firstRow ? "" : ", ").Append("{\"look\": ").Append(Quote(modern ? "yeni" : "eski"))
                .Append(", \"transitionVeilOk\": ").Append(veilOk ? "true" : "false").Append('}');
            firstRow = false;
            root.StartPhase(1);
            float until = Time.realtimeSinceStartup + 30f;
            var types = new[] { "EnemyMelee", "EnemyDuelist", "EnemyWarden", "EnemyAssassin" };
            while (Time.realtimeSinceStartup < until && !Array.TrueForAll(types, n => FindEnemy(n) != null))
            {
                Protect();
                yield return null;
            }
            for (int i = 0; i < 60; i++)
            {
                Protect();
                yield return null;
            }
            foreach (string type in types)
            {
                EnemyBase enemy = FindEnemy(type);
                json.Append(firstRow ? "" : ", ").Append("{\"look\": ").Append(Quote(modern ? "yeni" : "eski"))
                    .Append(", \"type\": ").Append(Quote(type));
                firstRow = false;
                if (enemy == null || AstralSlice.Active != modern)
                {
                    if (modern) allValid = false;
                    json.Append(", \"ok\": false, \"error\": \"denenemedi (dusman yok ya da gorunum yanlis)\"}");
                    continue;
                }
                Vector3 p = root.Player.transform.position;
                enemy.transform.position = new Vector3(p.x + 2.5f, p.y, enemy.transform.position.z);
                for (int i = 0; i < 3; i++) yield return null;
                int skinned = 0, skinnedUnreadable = 0, filters = 0, filtersUnreadable = 0;
                foreach (Renderer r in enemy.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled) continue;
                    if (r is SkinnedMeshRenderer s && s.sharedMesh != null)
                    {
                        skinned++;
                        if (!s.sharedMesh.isReadable) skinnedUnreadable++;
                    }
                    else if (r is MeshRenderer)
                    {
                        MeshFilter f = r.GetComponent<MeshFilter>();
                        if (f == null || f.sharedMesh == null) continue;
                        filters++;
                        if (!f.sharedMesh.isReadable) filtersUnreadable++;
                    }
                }
                var old = new HashSet<DeathSlice>(FindObjectsByType<DeathSlice>(FindObjectsInactive.Exclude));
                int errorsBefore = logErrors;
                float began = Time.realtimeSinceStartup;
                enemy.TakeDamage(100000f);
                int slices = 0, halves = 0, empty = 0;
                string material = "yok";
                foreach (DeathSlice s in FindObjectsByType<DeathSlice>(FindObjectsInactive.Exclude))
                {
                    if (old.Contains(s)) continue;
                    slices++;
                    foreach (MeshRenderer r in s.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        MeshFilter f = r.GetComponent<MeshFilter>();
                        halves++;
                        if (f == null || f.sharedMesh == null || f.sharedMesh.vertexCount == 0) empty++;
                        if (r.sharedMaterial != null) material = r.sharedMaterial.name;
                    }
                }
                foreach (float at in new[] { 0.1f, 0.3f })
                {
                    while (Time.realtimeSinceStartup - began < at) yield return null;
                    yield return Shot("OLUM_" + (modern ? "yeni_" : "eski_") + type + "_" + (int)(at * 1000f));
                }
                while (Time.realtimeSinceStartup - began < 1.2f)
                {
                    Protect();
                    yield return null;
                }
                bool good = slices == 1 && halves > 0 && empty == 0 && logErrors == errorsBefore;
                if (modern && !good) allValid = false; // eski gorunumun hatasi ayri bulgudur, yine de asagida yazilir
                json.Append(", \"skinned\": ").Append(skinned).Append(", \"skinnedUnreadable\": ").Append(skinnedUnreadable)
                    .Append(", \"meshFilters\": ").Append(filters).Append(", \"meshFiltersUnreadable\": ").Append(filtersUnreadable)
                    .Append(", \"slices\": ").Append(slices).Append(", \"halves\": ").Append(halves).Append(", \"emptyHalves\": ").Append(empty)
                    .Append(", \"material\": ").Append(Quote(material)).Append(", \"newErrors\": ").Append(logErrors - errorsBefore)
                    .Append(", \"ok\": ").Append(good ? "true" : "false").Append('}');
            }
        }
        SliceState.legacyLook = false;
        SliceState.lockedTier = -1;
        if (SliceRoot.Instance != null) SliceRoot.Instance.NotifyLook();
        json.Append(']');
    }

    private static EnemyBase FindEnemy(string type)
    {
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
            if (e != null && !e.IsDying && e.GetType().Name == type) return e;
        return null;
    }

    private IEnumerator OneHit(SliceRoot root, Action<bool> done)
    {
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
        {
            if (e == null || e.IsDying) continue;
            Vector3 p = root.Player.transform.position;
            e.transform.position = new Vector3(p.x + 1.4f, p.y, e.transform.position.z);
            break;
        }
        yield return new WaitForSecondsRealtime(1.5f); // onceki parlama sonsun
        protect = false;
        Protect();
        int before = hits;
        float until = Time.realtimeSinceStartup + 30f;
        while (hits == before && Time.realtimeSinceStartup < until) yield return null;
        protect = true;
        Protect();
        done(hits != before);
    }

    /// <summary>Ayni anda (oyun zamani durmus) kenar katmani acik ve kapali iki kare: merkezdeki gercek ortu farkidir.</summary>
    private IEnumerator Overlay(SliceRoot root, string label, Action<string> done)
    {
        yield return new WaitForEndOfFrame();
        FeelState(root, out _, out UnityEngine.UI.Image edge);
        TempoTransitionFX fx = FindAnyObjectByType<TempoTransitionFX>();
        UnityEngine.UI.Image veil = fx != null ? fx.flashOverlay : null;
        if (edge == null)
        {
            done("kenar katmani okunamadi");
            yield break;
        }
        // Iki katman da olceksiz saatle soner. Kare adimi 1 ms'ye sabitlenir; gercek alfalar her kare icin AYRICA yazilir.
        float timeScale = Time.timeScale;
        Time.timeScale = 0f;
        // Yalniz olcum: iki katman da olceksiz saatle soner. Surucu ve korutin durur; renkler bu andaki degerde kalir.
        GameFeelDirector director = GameFeelDirector.Instance;
        if (director != null) director.enabled = false;
        if (fx != null) fx.StopAllCoroutines();
        Color veilColor = veil != null ? veil.color : Color.clear, edgeColor = edge.color;
        bool frozen = true;
        string[] names = { "tam", "kenarKapali", "ikisiKapali", "perdeKapali", "tam2" };
        var shots = new Texture2D[names.Length];
        var text = new StringBuilder();
        text.Append("perde=").Append(veil != null ? veil.name + " acik=" + veil.enabled : "yok").Append(" kenarAcik=").Append(edge.enabled);
        for (int i = 0; i < names.Length; i++)
        {
            edge.canvasRenderer.SetAlpha(i == 1 || i == 2 ? 0f : 1f);
            if (veil != null) veil.canvasRenderer.SetAlpha(i == 2 || i == 3 ? 0f : 1f);
            if (i > 0) yield return new WaitForEndOfFrame();
            FeelState(root, out float alpha, out _);
            text.Append(" | ").Append(names[i]).Append(": kare=").Append(Time.frameCount).Append(" kenarAlfa=").Append(Num(alpha))
                .Append(" kenarRenk=").Append(edge.color.ToString("F3"))
                .Append(" perdeRenk=").Append(veil != null ? veil.color.ToString("F3") : "yok");
            frozen &= edge.color == edgeColor && (veil == null || veil.color == veilColor);
            shots[i] = ScreenCapture.CaptureScreenshotAsTexture();
        }
        edge.canvasRenderer.SetAlpha(1f);
        if (veil != null)
        {
            veil.canvasRenderer.SetAlpha(1f);
            veil.color = new Color(veilColor.r, veilColor.g, veilColor.b, 0f); // durdurulan korutinin son hali
        }
        if (director != null) director.enabled = true;
        Time.timeScale = timeScale;
        text.Append(" || donuk=").Append(frozen);
        text.Append(" || kenarOrtu(merkez=").Append(Opacity(shots[0], shots[1], edge.color, 0.46f, 0.54f))
            .Append(" kenar=").Append(Opacity(shots[0], shots[1], edge.color, 0f, 0.05f))
            .Append(") perdeOrtu(merkez=").Append(Opacity(shots[0], shots[3], veilColor, 0.46f, 0.54f))
            .Append(") sapma(tam-tam2, merkez=").Append(Opacity(shots[0], shots[4], veilColor, 0.46f, 0.54f)).Append(')');
        string folder = Path.GetDirectoryName(output);
        for (int i = 0; i < names.Length; i++)
        {
            File.WriteAllBytes(Path.Combine(folder, "perf_" + label + "_" + names[i] + ".png"), shots[i].EncodeToPNG());
            Destroy(shots[i]);
        }
        done(text.ToString());
    }

    /// <summary>Dogrusal uzayda ortalama ortu (kanal basina): acik = kapali * (1 - a) + renk * a.</summary>
    private static string Opacity(Texture2D on, Texture2D off, Color color, float u0, float u1)
    {
        Color a = Color.clear, b = Color.clear, c = color.linear;
        int count = 0;
        for (int y = (int)(on.height * 0.46f); y < (int)(on.height * 0.54f); y += 4)
        for (int x = (int)(on.width * u0); x < (int)(on.width * u1); x += 4)
        {
            a += on.GetPixel(x, y).linear;
            b += off.GetPixel(x, y).linear;
            count++;
        }
        if (count == 0) return "yok";
        a /= count;
        b /= count;
        string Channel(float p, float q, float target) => Mathf.Abs(target - q) < 0.05f ? "-" : Num((p - q) / (target - q));
        return "[" + Channel(a.r, b.r, c.r) + " " + Channel(a.g, b.g, c.g) + " " + Channel(a.b, b.b, c.b) + "]";
    }

    /// <summary>Hasardan sonra 1,5 sn boyunca kenar katmani: en yuksek alfa, 0,02'nin altina inme suresi, yeniden alevlenme ve kademe.</summary>
    private IEnumerator HurtSeries(SliceRoot root, Action<string> done)
    {
        float start = Time.unscaledTime, peak = 0f, last = -1f, goneAt = -1f;
        int restarts = 0, frames = 0, extraHits = healthEvents;
        var tiers = new StringBuilder();
        var rises = new StringBuilder();
        int lastTier = -1;
        while (Time.unscaledTime - start < 1.5f)
        {
            string state = FeelState(root, out float alpha, out _);
            frames++;
            peak = Mathf.Max(peak, alpha);
            if (last >= 0f && alpha > last + 0.02f)
            {
                restarts++;
                goneAt = -1f;
                rises.Append(Num((Time.unscaledTime - start) * 1000f)).Append("ms ").Append(state).Append(" | ");
            }
            if (alpha < 0.02f && goneAt < 0f && last >= 0f) goneAt = Time.unscaledTime - start;
            last = alpha;
            int tier = TempoManager.Instance != null ? (int)TempoManager.Instance.CurrentTier : -1;
            if (tier != lastTier)
            {
                tiers.Append('T').Append(tier).Append('@').Append(Num((Time.unscaledTime - start) * 1000f)).Append("ms ");
                lastTier = tier;
            }
            yield return null;
        }
        done("tepe=" + Num(peak) + " sondu=" + (goneAt < 0f ? "1500ms icinde sonmedi" : Num(goneAt * 1000f) + "ms")
            + " yenidenAlevlenme=" + restarts + " ekHasar=" + (healthEvents - extraHits) + " kareler=" + frames
            + " kademeler=" + tiers + " yukselisler=" + rises);
    }

    private static bool TryVector(string text, out Vector3 v)
    {
        string[] p = text.Split(' ');
        v = Vector3.zero;
        return p.Length == 3 && float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out v.x)
            && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out v.y)
            && float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out v.z);
    }

    /// <summary>
    /// Editorde hesaplanan beklentiyle oyuncudaki gercek hiza: toplulastirilmis HER ag, isiklar, oda engelleri, yansima
    /// duzlemi, zemin maskesi ve bir uyari alaninin gorundugu yer. Tek fark bile raporu gecersiz kilar.
    /// </summary>
    private IEnumerator Alignment(SliceRoot root)
    {
        const float tolerance = 0.02f;
        var failures = new List<string>();
        string file = Path.Combine(Path.GetDirectoryName(Application.dataPath), "beklenen.txt");
        var meshes = new Dictionary<string, Vector3[]>();
        var lights = new Dictionary<string, Vector3[]>();
        var blockers = new List<Vector3>();
        string pose = "yok";
        if (!File.Exists(file)) failures.Add("beklenen.txt yok");
        else
        {
            foreach (string line in File.ReadAllLines(file))
            {
                string[] f = line.Split('\t');
                if (f[0] == "POSE") { pose = line; continue; }
                if (f.Length < 4 || !TryVector(f[2], out Vector3 a)) continue;
                if (f[0] == "B") blockers.Add(a);
                else if (TryVector(f[3], out Vector3 b)) (f[0] == "R" ? meshes : lights)[f[1]] = new[] { a, b };
            }
        }

        int batched = 0, compared = 0, different = 0, unknown = 0;
        float worst = 0f;
        string worstName = "";
        foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
        {
            if (!r.isPartOfStaticBatch) continue;
            batched++;
            if (!meshes.TryGetValue(SlicePath.Of(r.transform), out Vector3[] e))
            {
                unknown++;
                continue;
            }
            compared++;
            Bounds bounds = r.bounds;
            float d = Mathf.Max(Vector3.Distance(bounds.min, e[0]), Vector3.Distance(bounds.max, e[1]));
            if (d > worst)
            {
                worst = d;
                worstName = SlicePath.Of(r.transform) + " gercek " + bounds.min.ToString("F2") + ".." + bounds.max.ToString("F2")
                    + " beklenen " + e[0].ToString("F2") + ".." + e[1].ToString("F2");
            }
            if (d > tolerance) different++;
        }
        if (batched == 0) failures.Add("hic toplulastirilmis ag yok: karsilastirma bosuna gecerdi");
        if (unknown > 0) failures.Add("beklentide olmayan toplulastirilmis ag: " + unknown);
        if (different > 0) failures.Add("sinir farki olan ag: " + different + "/" + compared + ", en kotu " + Num(worst) + " m (" + worstName + ")");

        int lightsCompared = 0;
        float worstLight = 0f, worstAngle = 0f;
        foreach (Light l in root.environment.GetComponentsInChildren<Light>(true))
        {
            if (!lights.TryGetValue(SlicePath.Of(l.transform), out Vector3[] e)) continue;
            lightsCompared++;
            worstLight = Mathf.Max(worstLight, Vector3.Distance(l.transform.position, e[0]));
            worstAngle = Mathf.Max(worstAngle, Vector3.Angle(l.transform.forward, e[1]));
        }
        if (lights.Count == 0 || lightsCompared != lights.Count || worstLight > tolerance || worstAngle > 0.1f)
            failures.Add("isiklar: " + lightsCompared + "/" + lights.Count + " esti, konum " + Num(worstLight) + " m, yon " + Num(worstAngle));
        AstralEnvironment env = root.environment.GetComponent<AstralEnvironment>();
        if (env == null || env.moon == null || RenderSettings.sun != env.moon) failures.Add("ay ana isik degil");

        Vector3 normal = Iso3DSettings.Tilt * Vector3.up;
        AstralPlanarReflection reflection = FindAnyObjectByType<AstralPlanarReflection>();
        if (reflection == null || Vector3.Angle(reflection.planeNormal, normal) > 0.01f
            || Mathf.Abs(Vector3.Dot(reflection.planePoint, normal)) > 0.001f) failures.Add("yansima duzlemi zeminle ayni degil");

        GameObject room = GameObject.Find("SliceRoom(Clone)");
        PolygonCollider2D[] polygons = room != null ? room.GetComponentsInChildren<PolygonCollider2D>() : new PolygonCollider2D[0];
        float worstBlocker = 0f;
        foreach (PolygonCollider2D c in polygons)
        {
            Vector2 sum = Vector2.zero;
            foreach (Vector2 p in c.points) sum += (Vector2)c.transform.TransformPoint(p + c.offset);
            sum /= Mathf.Max(1, c.points.Length);
            float best = float.MaxValue;
            foreach (Vector3 e in blockers) best = Mathf.Min(best, Vector2.Distance(sum, e));
            worstBlocker = Mathf.Max(worstBlocker, best);
        }
        if (polygons.Length != 4 || blockers.Count != 4 || worstBlocker > tolerance)
            failures.Add("oda engelleri: oyuncuda " + polygons.Length + ", beklenen " + blockers.Count + ", fark " + Num(worstBlocker));

        // Zemin maskesi: butun koseler zeminin 6 cm ustunde ve yurunebilir alanin disinda.
        int maskVertices = 0;
        float maskWorst = 0f;
        Mesh mask = root.groundMask != null
            ? typeof(SliceGroundMask).GetField("mesh", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(root.groundMask) as Mesh : null;
        if (mask != null)
            foreach (Vector3 v in mask.vertices)
            {
                maskVertices++;
                maskWorst = Mathf.Max(maskWorst, Mathf.Abs(Vector3.Dot(v, normal) - 0.06f));
            }
        if (maskVertices != root.walkable.Length * 2 || maskWorst > 0.001f)
            failures.Add("zemin maskesi: " + maskVertices + " kose, duzlem farki " + Num(maskWorst));

        // Uyari: bir dusman oyuncunun yanina konur; yay, GameplayToScreen'in soyledigi yerde gorunmeli, karsi yanda gorunmemeli.
        string wedgeText = "denenmedi";
        EnemyBase enemy = null;
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
            if (e != null && !e.IsDying) { enemy = e; break; }
        if (enemy == null) failures.Add("uyari denetimi icin dusman yok");
        else
        {
            Vector3 p = root.Player.transform.position;
            enemy.transform.position = new Vector3(p.x + 3f, p.y, enemy.transform.position.z);
            yield return null;
            // Ilk yon ok2 ile ayni ve BILEREK kahramandan uzaga: cizimin verilen yonu izledigini gosterir. Ikincisi kahramana.
            string away = "", toward = "", real = "";
            yield return FrozenWarnings(root, enemy, failures, (first, second) => { away = first; toward = second; });
            yield return RealAttack(root, enemy, failures, text => real = text);
            // Editor testiyle AYNI kod: 5 derece kosullu saldirilar, cizilen = mekanik ve isabet alani. Hasar yalniz burada acilir.
            var audit = new SliceAttackAudit.Result();
            protect = false;
            foreach (object o in SliceAttackAudit.Run(root, enemy, EndOfFrame, () =>
                     {
                         Protect();
                         if (root.Player != null) root.Player.currentHealth = root.Player.maxHealth;
                     }, audit, 180f)) yield return o;
            protect = true;
            Protect();
            if (!audit.AlignedPass) failures.Add("saldiri b) 5 derece kosullu uc saldiri");
            if (!audit.DrawnPass) failures.Add("saldiri c) cizilen yay = mekanik yay");
            if (!audit.AreaPass) failures.Add("saldiri c) isabet alani = cizilen alan");
            wedgeText = "uzaga{" + away + "} kahramana{" + toward + "} gercekSaldiri{" + real + "} denetim{" + audit + "}";
            yield return PanShots(root);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tbWarnRepeat") >= 0) yield return WarnRepeats(root, enemy);
        }

        if (failures.Count > 0) allValid = false;
        json.Append("{\"scenePose\": ").Append(Quote(pose)).Append(", \"batched\": ").Append(batched).Append(", \"compared\": ").Append(compared)
            .Append(", \"worstBoundsM\": ").Append(Num(worst)).Append(", \"worstName\": ").Append(Quote(worstName))
            .Append(", \"lights\": ").Append(lightsCompared).Append(", \"worstLightM\": ").Append(Num(worstLight))
            .Append(", \"worstLightDeg\": ").Append(Num(worstAngle)).Append(", \"blockers\": ").Append(polygons.Length)
            .Append(", \"worstBlockerM\": ").Append(Num(worstBlocker)).Append(", \"maskVertices\": ").Append(maskVertices)
            .Append(", \"maskWorstM\": ").Append(Num(maskWorst)).Append(", \"wedge\": ").Append(Quote(wedgeText))
            .Append(", \"warnRepeats\": [").Append(warnRepeats).Append(']')
            .Append(", \"warnChecks\": [").Append(warnChecks).Append(']')
            .Append(", \"failures\": [");
        for (int i = 0; i < failures.Count; i++) json.Append(i > 0 ? ", " : "").Append(Quote(failures[i]));
        json.Append("]}");
    }

    private static IEnumerable EndOfFrame()
    {
        yield return new WaitForEndOfFrame();
    }

    /// <summary>Gercek oyun kamerasi 35 derecede kahramani izlerken art arda 12 kare (titreme icin goz denetimi; sayisal hukum yok).</summary>
    private IEnumerator PanShots(SliceRoot root)
    {
        int cameraWas = SliceState.cameraIndex;
        int index = Array.IndexOf(SliceState.CameraAngles, 35);
        if (index < 0 || root.Player == null) yield break;
        SliceState.cameraIndex = index;
        for (int i = 0; i < 90; i++)
        {
            Protect();
            yield return null;
        }
        Vector3 start = root.Player.transform.position;
        for (int i = 0; i < 40 && root.Player != null; i++)
        {
            Protect();
            root.Player.transform.position += new Vector3(0.03f, 0f, 0f);
            if (i >= 28) yield return Shot("PAN35_" + (i - 28).ToString("00"));
            else yield return null;
        }
        if (root.Player != null) root.Player.transform.position = start;
        SliceState.cameraIndex = cameraWas;
    }

    /// <summary>Verilen yonde uyari; durum ve cizim KARE SONUNDA okunur (durum LateUpdate'te o kareye yazilir).</summary>
    private IEnumerator Wedge(SliceRoot root, EnemyBase enemy, Vector2 aim, string label, List<string> failures, Action<string> done,
        StringBuilder trace = null)
    {
        float timeScale = Time.timeScale;
        Time.timeScale = 0f;
        EnemyAttackTelegraph t = enemy.GetComponent<EnemyAttackTelegraph>();
        if (t == null) t = enemy.gameObject.AddComponent<EnemyAttackTelegraph>();
        t.Cancel();
        for (int i = 0; i < 3; i++) yield return null;
        yield return new WaitForEndOfFrame();
        Texture2D clean = ScreenCapture.CaptureScreenshotAsTexture();
        string brainBefore = enemy is EnemyBrain b0 ? b0.BrainState.ToString() : "yok";
        t.Warn(5f, aim, 2.4f, 80f, 0.25f, true);
        int warnFrame = Time.frameCount;
        // Dusmanin kendi Update'i nisani degistirebilir: bu satir Update'ten sonra, cizimden (LateUpdate) once calisir.
        for (int i = 0; i < 4; i++)
        {
            yield return null;
            t.SetAim(aim);
        }
        bool early = t.TryGetWedge(out _);
        yield return new WaitForEndOfFrame();
        bool state = t.TryGetWedge(out EnemyAttackTelegraph.WedgeState w);
        bool drawn = root.telegraphs != null && root.telegraphs.TryGetDrawn(t, out _, out _, out _);
        if (trace != null)
        {
            trace.Append("\"warnFrame\": ").Append(warnFrame).Append(", \"cancelFrame\": ").Append(Time.frameCount).Append(", \"frames\": [");
            TraceFrame(trace, root, enemy, t, "iptalOncesi", true);
        }
        Texture2D on = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(output), "perf_HIZA_" + label + ".png"), on.EncodeToPNG());
        Vector2 foot = enemy.transform.position;
        Vector3 hitScreen = IsoView.GameplayToScreen(foot + aim * 2.35f);
        Vector3 missScreen = IsoView.GameplayToScreen(foot + Vector2.up * 2.35f);
        string brainAtCancel = enemy is EnemyBrain b1 ? b1.BrainState.ToString() : "yok";
        t.Cancel();
        if (trace == null)
        {
            for (int i = 0; i < 3; i++) yield return null;
            yield return new WaitForEndOfFrame();
        }
        else
        {
            // Ayni uc kare; yalniz her birinin SONUNDA okunur. Yay ilk gorulen karede goruntu de alinir (sinir asilmasa bile).
            bool captured = false;
            for (int i = 1; i <= 3; i++)
            {
                yield return new WaitForEndOfFrame();
                bool seen = TraceFrame(trace, root, enemy, t, "iptal+" + i, false);
                if (!seen || captured) continue;
                captured = true;
                Texture2D first = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(output), "perf_HIZA_" + label + "_YAY_iptal" + i + ".png"), first.EncodeToPNG());
                Destroy(first);
            }
            trace.Append(']');
        }
        bool stateAfter = t.TryGetWedge(out EnemyAttackTelegraph.WedgeState after);
        // Yapay uyari 2,4 m / 80 derece / agir / 5 sn: Cancel'dan sonra gorunen yay farkliysa dusmanin KENDI uyarisidir.
        string owner = " beyin(once=" + brainBefore + " iptalde=" + brainAtCancel + " sonra="
            + (enemy is EnemyBrain b2 ? b2.BrainState.ToString() : "yok") + ")"
            + (stateAfter ? " sonrakiYay(menzil=" + Num(after.reach) + " yay=" + Num(after.arcDegrees) + " agir=" + after.heavy
                + " vurusaKalan=" + Num(t.TimeUntilHit) + " yon=" + after.direction.ToString("F2") + ")" : "");
        bool drawnAfter = root.telegraphs != null && root.telegraphs.TryGetDrawn(t, out _, out _, out _);
        Texture2D off = ScreenCapture.CaptureScreenshotAsTexture();
        if (trace != null) File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(output), "perf_HIZA_" + label + "_sonra.png"), off.EncodeToPNG());
        var hitAt = new Vector3(hitScreen.x / Screen.width, hitScreen.y / Screen.height);
        var missAt = new Vector3(missScreen.x / Screen.width, missScreen.y / Screen.height);
        float hitChange = ChangedAround(on, off, hitAt, 0.006f, 0.01f), missChange = ChangedAround(on, off, missAt, 0.006f, 0.01f);
        float leftover = ChangedAround(clean, off, hitAt, 0.006f, 0.01f);
        Destroy(clean);
        Destroy(on);
        Destroy(off);
        Time.timeScale = timeScale;
        string text = "yon=" + w.direction.ToString("F2") + " durumLateUpdateOncesi=" + early + " durumKareSonu=" + state + " cizildi=" + drawn
            + " beklenenYerde=" + Num(hitChange) + " yayDisinda=" + Num(missChange)
            + " iptalSonrasi(durum=" + stateAfter + " cizim=" + drawnAfter + " kalanPiksel=" + Num(leftover) + ")" + owner;
        if (!state || !drawn || w.reach < 2.39f || Vector2.Angle(w.direction, aim) > 0.5f || hitChange < 0.3f || missChange > 0.05f
            || stateAfter || drawnAfter || leftover > 0.1f) failures.Add("uyari hizasi " + label + ": " + text);
        done(text);
    }

    /// <summary>
    /// Yapay uyari, sahne GERCEKTEN dururken. Validate ile ayni yol: butun beyinler ve govde hizlari durur, kamera beklenir,
    /// zaman FrozenScale olur (tam sifiri GameStateGuard 1 yapar). Eski olcum yalniz bir beyni durduruyordu; govde son
    /// hiziyla kayinca yay, sabit olcum noktasindan cikabiliyordu. Dusman, kahraman, kamera ya da olcum noktasi uc goruntu
    /// arasinda oynarsa olcum GECERSIZDIR (YONTEM). Dosyalar uc goruntu alindiktan sonra yazilir.
    /// counter 1: Cancel yok. 2: yay ters yone cizilir. 3: Cancel yok ve dusman kasten kaydirilir (hareket yakalanmali).
    /// </summary>
    private IEnumerator FrozenWedge(SliceRoot root, EnemyBase enemy, bool toward, string label, List<string> failures,
        WarnResult result, int counter)
    {
        FieldInfo warned = typeof(EnemyAttackTelegraph).GetField("explicitFrame", BindingFlags.Instance | BindingFlags.NonPublic);
        Camera cam = IsoStage.ActiveCamera;
        Transform player = root.Player.transform;
        if (cam == null || warned == null || BrainReady == null)
        {
            failures.Add("uyari hizasi " + label + ": YONTEM kamera ya da alan yok");
            result.row = "\"methodValid\": false";
            yield break;
        }
        float timeScale = Time.timeScale;
        List<EnemyBrain> held = HoldEnemies();
        // Kahramana dogru olcumde dusman daha uzakta durur: olcum noktasi kahramanin ve kumasinin uzerine dusmez.
        enemy.transform.position = new Vector3(player.position.x + (toward ? 4.5f : 3f), player.position.y, enemy.transform.position.z);
        bool settled = false;
        yield return CameraSettle(cam, x => settled = x);
        Time.timeScale = FrozenScale;
        EnemyAttackTelegraph t = enemy.GetComponent<EnemyAttackTelegraph>();
        if (t == null) t = enemy.gameObject.AddComponent<EnemyAttackTelegraph>();
        t.Cancel();
        for (int i = 0; i < 3; i++) yield return null;
        yield return new WaitForEndOfFrame();

        Vector2 aim = toward ? ((Vector2)(player.position - enemy.transform.position)).normalized : Vector2.right;
        Vector2 drawAim = counter == 2 ? -aim : aim;
        Vector2 enemyAt = enemy.transform.position, heroAt = player.position;
        Vector2 sample = enemyAt + aim * 2.35f;
        Vector3 hitScreen = IsoView.GameplayToScreen(sample);
        Vector3 missScreen = IsoView.GameplayToScreen(enemyAt + Vector2.up * 2.35f);
        Vector3 camAt = cam.transform.position;
        Quaternion camTurn = cam.transform.rotation;
        float clear = Vector2.Distance(sample, heroAt), movedEnemy = 0f, movedHero = 0f, movedCamera = 0f, movedSample = 0f;
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
            if (e != null && e != enemy) clear = Mathf.Min(clear, Vector2.Distance(sample, e.transform.position));
        int running = RunningBrains();
        bool scaleKept = Time.timeScale == FrozenScale;
        // Goruntu aninda (kare sonu) okunur; en kotu deger tutulur.
        void Watch()
        {
            movedEnemy = Mathf.Max(movedEnemy, Vector2.Distance(enemy.transform.position, enemyAt));
            movedHero = Mathf.Max(movedHero, Vector2.Distance(player.position, heroAt));
            movedCamera = Mathf.Max(movedCamera, CameraMoved(cam, camAt, camTurn));
            Vector2 now = IsoView.GameplayToScreen((Vector2)enemy.transform.position + aim * 2.35f);
            movedSample = Mathf.Max(movedSample, Vector2.Distance(now, hitScreen));
            running = Mathf.Max(running, RunningBrains());
            scaleKept &= Time.timeScale == FrozenScale;
        }
        Texture2D clean = ScreenCapture.CaptureScreenshotAsTexture();

        t.Warn(5f, drawAim, 2.4f, 80f, 0.25f, true);
        int warnFrame = Time.frameCount;
        for (int i = 0; i < 4; i++)
        {
            yield return null;
            t.SetAim(drawAim);
        }
        yield return new WaitForEndOfFrame();
        bool state = t.TryGetWedge(out EnemyAttackTelegraph.WedgeState w);
        bool drawn = root.telegraphs != null && root.telegraphs.TryGetDrawn(t, out _, out _, out _);
        Watch();
        Texture2D on = ScreenCapture.CaptureScreenshotAsTexture();
        bool listed = false;
        if (enemy.isActiveAndEnabled)
            foreach (EnemyBase e in EnemyBase.ActiveEnemies) listed |= e == enemy;
        bool stopped = enemy is EnemyBrain && !(bool)BrainReady.GetValue(enemy);

        if (counter != 1 && counter != 3) t.Cancel();
        if (counter == 3) enemy.transform.position -= (Vector3)(aim * CounterShift);
        for (int i = 0; i < 3; i++) yield return null;
        yield return new WaitForEndOfFrame();
        bool stateAfter = t.TryGetWedge(out _);
        bool drawnAfter = root.telegraphs != null && root.telegraphs.TryGetDrawn(t, out _, out _, out _);
        Watch();
        Texture2D off = ScreenCapture.CaptureScreenshotAsTexture();

        bool foreign = (int)warned.GetValue(t) != warnFrame; // araya baska Warn girmemeli
        t.Cancel();
        if (counter == 3) enemy.transform.position += (Vector3)(aim * CounterShift);
        Time.timeScale = timeScale;
        ReleaseEnemies(held);
        bool restored = enemy is EnemyBrain own && held.Contains(own)
                        && held.TrueForAll(b => b == null || b.IsDying || (bool)BrainReady.GetValue(b));

        var hitAt = new Vector3(hitScreen.x / Screen.width, hitScreen.y / Screen.height);
        var missAt = new Vector3(missScreen.x / Screen.width, missScreen.y / Screen.height);
        float hitChange = ChangedAround(on, off, hitAt, 0.006f, 0.01f), missChange = ChangedAround(on, off, missAt, 0.006f, 0.01f);
        float leftover = ChangedAround(clean, off, hitAt, 0.006f, 0.01f);
        string folder = Path.GetDirectoryName(output);
        File.WriteAllBytes(Path.Combine(folder, "perf_HIZA_" + label + ".png"), on.EncodeToPNG());
        SaveCrop(clean, hitScreen, Path.Combine(folder, "perf_HIZA_" + label + "_kirp0_once.png"));
        SaveCrop(on, hitScreen, Path.Combine(folder, "perf_HIZA_" + label + "_kirp1_yay.png"));
        SaveCrop(off, hitScreen, Path.Combine(folder, "perf_HIZA_" + label + "_kirp2_sonra.png"));
        Destroy(clean);
        Destroy(on);
        Destroy(off);

        bool enemyStill = movedEnemy <= BodyStill, sampleStill = movedSample <= 1f;
        // Dusmanin hareketi disindaki butun yontem sartlari: 3. karsi denemede saglam kalmali ki yakalanan yalniz kayma olsun.
        bool restValid = settled && scaleKept && running == 0 && stopped && listed && restored && !foreign
                         && movedHero <= BodyStill && movedCamera <= CameraStill && clear >= SampleClear
                         && hitChange >= 0f && missChange >= 0f && leftover >= 0f;
        result.methodValid = restValid && enemyStill && sampleStill;
        result.motionOnly = restValid && !enemyStill && !sampleStill && Mathf.Abs(movedEnemy - CounterShift) < 0.02f;
        result.hitChange = hitChange;
        result.leftover = leftover;
        string measured = "dusman=" + Num(movedEnemy) + " m kahraman=" + Num(movedHero) + " m kamera=" + Num(movedCamera)
            + " olcumNoktasi=" + Num(movedSample) + " px bosluk=" + Num(clear) + " m";
        result.row = "\"methodValid\": " + Flag(result.methodValid) + ", \"motionOnly\": " + Flag(result.motionOnly)
            + ", \"cameraSettled\": " + Flag(settled) + ", \"frozenScaleKept\": " + Flag(scaleKept)
            + ", \"runningBrains\": " + running + ", \"heldBrains\": " + held.Count + ", \"stopped\": " + Flag(stopped)
            + ", \"listed\": " + Flag(listed) + ", \"restored\": " + Flag(restored) + ", \"foreignWarn\": " + Flag(foreign)
            + ", \"movedEnemyM\": " + Num(movedEnemy) + ", \"movedHeroM\": " + Num(movedHero)
            + ", \"movedCamera\": " + Num(movedCamera) + ", \"movedSamplePx\": " + Num(movedSample)
            + ", \"sampleClearM\": " + Num(clear) + ", \"state\": " + Flag(state) + ", \"drawn\": " + Flag(drawn)
            + ", \"hitChange\": " + Num(hitChange) + ", \"missChange\": " + Num(missChange)
            + ", \"stateAfter\": " + Flag(stateAfter) + ", \"drawnAfter\": " + Flag(drawnAfter) + ", \"leftover\": " + Num(leftover);
        result.text = "yon=" + w.direction.ToString("F2") + " durumKareSonu=" + state + " cizildi=" + drawn
            + " beklenenYerde=" + Num(hitChange) + " yayDisinda=" + Num(missChange)
            + " iptalSonrasi(durum=" + stateAfter + " cizim=" + drawnAfter + " kalanPiksel=" + Num(leftover) + ") hareket(" + measured + ")";
        if (!result.methodValid)
            failures.Add("uyari hizasi " + label + ": YONTEM gecersiz (kameraDurdu=" + settled + " zamanDurdu=" + scaleKept
                + " calisanBeyin=" + running + " durdu=" + stopped + " listede=" + listed + " geriAcildi=" + restored
                + " araya giren Warn=" + foreign + " " + measured + ")");
        // Sinirlar eski denetimle AYNI.
        if (!state || !drawn || w.reach < 2.39f || Vector2.Angle(w.direction, aim) > 0.5f || hitChange < 0.3f || missChange > 0.05f
            || stateAfter || drawnAfter || leftover > 0.1f) failures.Add("uyari hizasi " + label + ": " + result.text);
    }

    private const float BodyStill = 0.005f, SampleClear = 1.2f, CounterShift = 0.35f;

    private sealed class WarnResult
    {
        public bool methodValid, motionOnly;
        public float hitChange = -1f, leftover = -1f;
        public string row = "", text = "";
    }

    private static string Flag(bool value) => value ? "true" : "false";

    /// <summary>Uc goruntunun AYNI yerinden kirpilmis kanit (olcum noktasi ortada).</summary>
    private static void SaveCrop(Texture2D from, Vector3 centre, string path)
    {
        int w = Mathf.Min(480, from.width), h = Mathf.Min(360, from.height);
        int x = Mathf.Clamp((int)centre.x - w / 2, 0, from.width - w), y = Mathf.Clamp((int)centre.y - h / 2, 0, from.height - h);
        var crop = new Texture2D(w, h, TextureFormat.RGB24, false);
        crop.SetPixels(from.GetPixels(x, y, w, h));
        File.WriteAllBytes(path, crop.EncodeToPNG());
        Destroy(crop);
    }

    private readonly StringBuilder warnRepeats = new StringBuilder();
    private readonly StringBuilder warnChecks = new StringBuilder();

    /// <summary>
    /// Iki yapay uyari denetimi, sahne durukken 5'er kez; sonra ayni yontemle kasten bozulmus alti karsi deneme. 1 ve 2 hem
    /// denetimi dusurmeli hem de GORUNTU olcusuyle yakalanmali; 3'te kaydirilan dusmani yontem denetimi yakalamali.
    /// </summary>
    private IEnumerator FrozenWarnings(SliceRoot root, EnemyBase enemy, List<string> failures, Action<string, string> done)
    {
        string firstAway = "", firstToward = "";
        int written = 0;
        string[] names = { "", "_KARSI_iptalYok", "_KARSI_tersYon", "_KARSI_kayanDusman" };
        for (int round = 1; round <= 8; round++)
        {
            int counter = round <= 5 ? 0 : round - 5;
            for (int side = 0; side < 2; side++)
            {
                string kind = side == 0 ? "uyari_uzaga" : "uyari_kahramana";
                string label = kind + (counter > 0 ? names[counter] : round == 1 ? "" : "_" + round);
                var found = new List<string>();
                var result = new WarnResult();
                yield return FrozenWedge(root, enemy, side == 1, label, found, result, counter);
                bool pixels = result.methodValid && (counter == 1 ? result.leftover > 0.1f : counter == 2 && result.hitChange < 0.3f);
                bool caught = found.Count > 0 && (counter == 3 ? result.motionOnly : pixels);
                if (counter == 0) failures.AddRange(found);
                else if (!caught) failures.Add("uyari karsi denemesi yakalanmadi " + label + ": kalan=" + found.Count + " yontem="
                                               + result.methodValid + " goruntu=" + pixels + " yalnizKayma=" + result.motionOnly
                                               + " | " + result.text + " | " + string.Join(" | ", found));
                warnChecks.Append(written++ > 0 ? ", " : "").Append("{\"kind\": ").Append(Quote(kind)).Append(", \"round\": ").Append(round)
                    .Append(", \"counter\": ").Append(counter).Append(", \"pass\": ").Append(Flag(found.Count == 0))
                    .Append(", \"caughtByPixels\": ").Append(Flag(pixels)).Append(", ").Append(result.row)
                    .Append(", \"text\": ").Append(Quote(result.text)).Append('}');
                if (round == 1 && side == 0) firstAway = result.text;
                if (round == 1 && side == 1) firstToward = result.text;
            }
        }
        // Sonraki denetimler eski baslangic yerinden baslar.
        Vector3 p = root.Player.transform.position;
        enemy.transform.position = new Vector3(p.x + 3f, p.y, enemy.transform.position.z);
        yield return null;
        done(firstAway, firstToward);
    }

    /// <summary>Kare sonu kaydi. explicitFrame: telegraph'a son ACIK Warn cagrisinin karesi (iptalden sonra yeni Warn var mi).</summary>
    private static bool TraceFrame(StringBuilder trace, SliceRoot root, EnemyBase enemy, EnemyAttackTelegraph t, string label, bool first)
    {
        bool state = t.TryGetWedge(out EnemyAttackTelegraph.WedgeState w);
        bool drawn = root.telegraphs != null && root.telegraphs.TryGetDrawn(t, out _, out _, out _);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        object warned = typeof(EnemyAttackTelegraph).GetField("explicitFrame", flags)?.GetValue(t);
        trace.Append(first ? "" : ", ").Append("{\"at\": ").Append(Quote(label)).Append(", \"frame\": ").Append(Time.frameCount)
            .Append(", \"state\": ").Append(state ? "true" : "false").Append(", \"drawn\": ").Append(drawn ? "true" : "false")
            .Append(", \"lastWarnFrame\": ").Append(warned is int f ? f.ToString(CultureInfo.InvariantCulture) : "null")
            .Append(", \"brain\": ").Append(Quote(enemy is EnemyBrain b ? b.BrainState.ToString() : "yok"))
            .Append(", \"attackId\": ").Append(Quote(enemy.CurrentAttackId ?? "")).Append(", \"untilHit\": ").Append(Num(t.TimeUntilHit))
            .Append(", \"reach\": ").Append(Num(w.reach)).Append(", \"arc\": ").Append(Num(w.arcDegrees))
            .Append(", \"heavy\": ").Append(w.heavy ? "true" : "false").Append(", \"dir\": ").Append(Quote(w.direction.ToString("F2"))).Append('}');
        return state || drawn;
    }

    /// <summary>
    /// 20 cift: standart denetimle ayni hazirlik (dusman kahramandan 3 m saga, bir kare), once uzaga sonra kahramana. Aralarda
    /// oyun, beyin evresi degissin diye degisen surelerle akar. Denemeler ayni dusmanla yapilir: tam BAGIMSIZ degildir.
    /// </summary>
    private IEnumerator WarnRepeats(SliceRoot root, EnemyBase enemy)
    {
        int written = 0;
        for (int pair = 0; pair < 20; pair++)
        {
            float until = Time.realtimeSinceStartup + 0.35f + (pair * 0.37f) % 1.3f;
            while (Time.realtimeSinceStartup < until)
            {
                Protect();
                yield return null;
            }
            if (enemy == null || enemy.IsDying || root.Player == null) break; // eksik deneme degerlendirmede gecmez
            Vector3 p = root.Player.transform.position;
            enemy.transform.position = new Vector3(p.x + 3f, p.y, enemy.transform.position.z);
            yield return null;
            for (int side = 0; side < 2; side++)
            {
                string kind = side == 0 ? "uyari_uzaga" : "uyari_kahramana";
                Vector2 aim = side == 0 ? Vector2.right : ((Vector2)(p - enemy.transform.position)).normalized;
                var bad = new List<string>();
                var trace = new StringBuilder();
                string text = "";
                yield return Wedge(root, enemy, aim, "TEKRAR_" + pair.ToString("00") + "_" + kind, bad, x => text = x, trace);
                warnRepeats.Append(written++ > 0 ? ", " : "").Append("{\"pair\": ").Append(pair).Append(", \"kind\": ").Append(Quote(kind))
                    .Append(", \"pass\": ").Append(bad.Count == 0 ? "true" : "false").Append(", ").Append(trace)
                    .Append(", \"text\": ").Append(Quote(text)).Append('}');
                if (bad.Count > 0) allValid = false;
            }
        }
    }

    /// <summary>Dusmanin KENDI saldirisi (Warn cagrilmaz): ilk karedeki yon, uyarinin bitisi ve her kare sonunda durum = cizim.</summary>
    private IEnumerator RealAttack(SliceRoot root, EnemyBase enemy, List<string> failures, Action<string> done)
    {
        Vector3 p = root.Player.transform.position;
        enemy.transform.position = new Vector3(p.x + 1.6f, p.y, enemy.transform.position.z);
        float until = Time.realtimeSinceStartup + 60f, quietSince = Time.time;
        // Tasimadan once kurulmus bir uyari olculmez: 1 sn boyunca hic yay gorulmeden baslanmaz. Bundan sonra kimse tasinmaz.
        while (Time.time - quietSince < 1f && Time.realtimeSinceStartup < until)
        {
            Protect();
            yield return new WaitForEndOfFrame();
            EnemyAttackTelegraph q = enemy != null ? enemy.GetComponent<EnemyAttackTelegraph>() : null;
            if (q != null && q.TryGetWedge(out _)) quietSince = Time.time;
        }
        bool quiet = Time.time - quietSince >= 1f;
        var text = new StringBuilder("sakinBaslangic=" + quiet);
        int attacks = 0, bad = 0;
        while (quiet && attacks < 3 && Time.realtimeSinceStartup < until)
        {
            float start = 0f, planned = 0f, lastSeen = 0f, firstAngle = -1f, lastAngle = -1f;
            float aimAtStrike = -1f, worstAimWedge = 0f, worstShader = 0f, worstLegacy = 0f;
            PropertyInfo aimProperty = typeof(EnemyBrain).GetProperty("Aim", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo legacyMesh = typeof(EnemyAttackTelegraph).GetField("wedgeMesh", BindingFlags.Instance | BindingFlags.NonPublic);
            int frames = 0, mismatch = 0;
            bool seen = false, ended = false, strike = false;
            string brain = "";
            EnemyAttackTelegraph.WedgeState firstState = default;
            while (Time.realtimeSinceStartup < until && !ended)
            {
                Protect();
                yield return new WaitForEndOfFrame();
                if (enemy == null || enemy.IsDying) break;
                EnemyAttackTelegraph t = enemy.GetComponent<EnemyAttackTelegraph>();
                if (t == null) continue;
                bool state = t.TryGetWedge(out EnemyAttackTelegraph.WedgeState w);
                Vector4 shape = Vector4.zero;
                bool drawn = root.telegraphs != null && root.telegraphs.TryGetDrawn(t, out shape, out _, out _);
                if (state != drawn) mismatch++;
                if (state)
                {
                    // Ayni karede: mekanik nisan (vurusun yonu), durum, shader'a giden yon ve normal oyunun eski yay agi.
                    Vector2 toPlayer = root.Player.transform.position - enemy.transform.position;
                    if (enemy is EnemyBrain && aimProperty != null)
                    {
                        Vector2 aim = (Vector2)aimProperty.GetValue(enemy);
                        worstAimWedge = Mathf.Max(worstAimWedge, Vector2.Angle(aim, w.direction));
                        if (w.striking && aimAtStrike < 0f) aimAtStrike = Vector2.Angle(aim, toPlayer);
                    }
                    if (drawn) worstShader = Mathf.Max(worstShader,
                        Vector2.Angle(w.direction, new Vector2(Mathf.Cos(shape.x), Mathf.Sin(shape.x))));
                    Mesh old = legacyMesh != null ? legacyMesh.GetValue(t) as Mesh : null;
                    if (old != null && old.vertexCount > 21) worstLegacy = Mathf.Max(worstLegacy, Vector2.Angle(w.direction, old.vertices[21]));
                    else worstLegacy = 999f;
                }
                float angle = Vector2.Angle(w.direction, root.Player.transform.position - enemy.transform.position);
                if (state && !seen)
                {
                    seen = true;
                    start = Time.time;
                    planned = t.TimeUntilHit;
                    firstState = w;
                    firstAngle = angle;
                    brain = enemy is EnemyBrain b ? b.BrainState.ToString() : "beyin yok";
                    yield return Shot("HIZA_gercek_saldiri_" + attacks);
                }
                if (!seen) continue;
                if (!state)
                {
                    ended = true;
                    break;
                }
                frames++;
                if (!w.striking) lastAngle = angle;
                strike |= w.striking;
                lastSeen = Time.time;
            }
            if (!seen) break;
            attacks++;
            // Vurustan sonra en cok 0,18 sn solma var; daha erken bitis iptaldir, yazilir ama hata degildir.
            text.Append(" [mekanikAciVurusta=").Append(Num(aimAtStrike)).Append(" mekanikYayFarki=").Append(Num(worstAimWedge))
                .Append(" shaderYayFarki=").Append(Num(worstShader)).Append(" eskiYayFarki=").Append(Num(worstLegacy)).Append(']');
            bool wrong = !ended || mismatch > 0 || worstShader > 1f || worstLegacy > 1f || worstAimWedge > 1f || (firstState.arcDegrees < 180f && firstAngle > 15f)
                         || lastSeen - start > planned + 0.18f + 0.05f;
            if (wrong) bad++;
            text.Append(" | saldiri").Append(attacks).Append(" durum=").Append(brain).Append(" ilkAci=").Append(Num(firstAngle))
                .Append(" vurusOncesiAci=").Append(Num(lastAngle)).Append(" yay=").Append(Num(firstState.arcDegrees))
                .Append(" planlananVurusSn=").Append(Num(planned)).Append(" sonGorulenSn=").Append(Num(lastSeen - start))
                .Append(" vurusEvresi=").Append(strike).Append(" bitti=").Append(ended).Append(" kare=").Append(frames)
                .Append(" durumCizimFarki=").Append(mismatch).Append(wrong ? " KALDI" : "");
        }
        if (attacks < 3 || bad > 0) failures.Add("gercek saldiri uyarisi (" + attacks + " saldiri, " + bad + " hatali): " + text);
        done(text.ToString());
    }

    /// <summary>Korunan shader_feature durumlari gercekten ciziliyor mu: her malzeme kureye takilir; gorunmez ya da pembe olamaz.</summary>
    private IEnumerator Variants(SliceRoot root)
    {
        var failures = new List<string>();
        json.Append("{\"items\": [");
        bool firstItem = true;
        Camera cam = IsoStage.ActiveCamera;
        if (root.variantKeeps == null || root.variantKeeps.Length != 3) failures.Add("koruma malzemesi sayisi 3 degil");
        float timeScale = Time.timeScale;
        Time.timeScale = 0f;
        foreach (Material m in root.variantKeeps ?? new Material[0])
        {
            if (m == null || cam == null)
            {
                failures.Add("bos koruma malzemesi ya da kamera yok");
                continue;
            }
            GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(ball.GetComponent<Collider>());
            ball.layer = Iso3DLayer.Index;
            Vector3 view = new Vector3(0.3f, 0.62f, 0f);
            ball.transform.position = cam.ViewportToWorldPoint(new Vector3(view.x, view.y, 14f));
            ball.transform.localScale = Vector3.one * 1.2f;
            MeshRenderer r = ball.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            for (int i = 0; i < 4; i++) yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D on = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(output), "perf_VARYANT_" + m.name + ".png"), on.EncodeToPNG());
            r.enabled = false;
            for (int i = 0; i < 3; i++) yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D off = ScreenCapture.CaptureScreenshotAsTexture();
            float visible = ChangedAround(on, off, view, 0.02f, 0.035f);
            float magenta = Magenta(on, view, 0.02f, 0.035f);
            bool supported = m.shader != null && m.shader.isSupported && m.shader.name != "Hidden/InternalErrorShader";
            if (!supported || visible < 0.5f || magenta > 0.05f)
                failures.Add(m.name + ": destek=" + supported + " gorunen=" + Num(visible) + " pembe=" + Num(magenta));
            json.Append(firstItem ? "" : ", ").Append("{\"material\": ").Append(Quote(m.name)).Append(", \"shader\": ")
                .Append(Quote(m.shader != null ? m.shader.name : "yok")).Append(", \"keywords\": ").Append(Quote(string.Join(" ", m.shaderKeywords)))
                .Append(", \"visible\": ").Append(Num(visible)).Append(", \"magenta\": ").Append(Num(magenta)).Append('}');
            firstItem = false;
            Destroy(on);
            Destroy(off);
            Destroy(ball);
        }
        Time.timeScale = timeScale;

        // Takili dort V2 silahin kendi malzemeleri (haritali varyantin gercek kullanicilari).
        HeroWeaponSocket socket = root.Player.GetComponentInChildren<HeroWeaponSocket>(true);
        int before = SliceState.weapon, maps = 0, plain = 0;
        for (int i = 0; i < root.weapons.Length; i++)
        {
            root.SetWeapon(i);
            for (int f = 0; f < 20; f++) yield return null;
            bool any = false;
            foreach (WeaponVisual v in socket != null ? (IEnumerable<WeaponVisual>)socket.ActiveVisuals : new WeaponVisual[0])
            foreach (Renderer r in v.renderers)
            foreach (Material m in r != null ? r.sharedMaterials : new Material[0])
            {
                if (m == null || m.shader == null || m.shader.name != "TempoBlade/AstralWeaponV2") continue;
                any = true;
                if (!m.shader.isSupported) failures.Add("silah shader'i desteklenmiyor: " + m.name);
                if (m.IsKeywordEnabled("_ASTRAL_MAPS")) maps++;
                else plain++;
            }
            if (!any) failures.Add("silahta AstralWeaponV2 yok: " + root.weapons[i].name);
        }
        root.SetWeapon(before);
        if (failures.Count > 0) allValid = false;
        json.Append("], \"weaponMaterialsWithMaps\": ").Append(maps).Append(", \"weaponMaterialsWithoutMaps\": ").Append(plain)
            .Append(", \"failures\": [");
        for (int i = 0; i < failures.Count; i++) json.Append(i > 0 ? ", " : "").Append(Quote(failures[i]));
        json.Append("]}");
    }

    private static float Magenta(Texture2D texture, Vector3 centre, float halfWidth, float halfHeight)
    {
        int count = 0, pink = 0;
        for (int y = (int)((centre.y - halfHeight) * texture.height); y < (int)((centre.y + halfHeight) * texture.height); y += 2)
        for (int x = (int)((centre.x - halfWidth) * texture.width); x < (int)((centre.x + halfWidth) * texture.width); x += 2)
        {
            Color c = texture.GetPixel(x, y);
            count++;
            if (c.r > 0.8f && c.b > 0.8f && c.g < 0.25f) pink++;
        }
        return count > 0 ? (float)pink / count : -1f;
    }

    private static string Mean(Texture2D texture, float u0, float u1)
    {
        Color sum = Color.clear;
        int count = 0;
        for (int y = (int)(texture.height * 0.46f); y < (int)(texture.height * 0.54f); y += 4)
        for (int x = (int)(texture.width * u0); x < (int)(texture.width * u1); x += 4)
        {
            sum += texture.GetPixel(x, y);
            count++;
        }
        return count > 0 ? (sum / count).ToString("F3") : "yok";
    }

    private static string FeelState(SliceRoot root, out float edgeAlpha, out UnityEngine.UI.Image edge)
    {
        edgeAlpha = 0f;
        edge = null;
        GameFeelDirector feel = GameFeelDirector.Instance;
        if (feel == null) return "GameFeelDirector yok";
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        object alpha = typeof(GameFeelDirector).GetField("edgeAlpha", flags)?.GetValue(feel);
        object color = typeof(GameFeelDirector).GetField("edgeColor", flags)?.GetValue(feel);
        object hurtAt = typeof(GameFeelDirector).GetField("lastHurtTime", flags)?.GetValue(feel);
        edge = typeof(GameFeelDirector).GetField("edge", flags)?.GetValue(feel) as UnityEngine.UI.Image;
        var pulse = typeof(GameFeelDirector).GetField("pulse", flags)?.GetValue(feel) as UnityEngine.UI.Image;
        if (!(alpha is float a) || !(color is Color c) || !(hurtAt is float t)) return "GameFeelDirector alanlari okunamadi";
        edgeAlpha = a;
        return "kenarAlfa=" + Num(a) + " renk=" + c.ToString("F2") + " sonHasardanBeri=" + Num(Time.unscaledTime - t)
            + " dusukCanNabzi=" + (pulse != null && pulse.enabled ? pulse.color.ToString("F2") : "kapali")
            + " can=" + Num(root.Player.currentHealth / Mathf.Max(1f, root.Player.maxHealth));
    }

    private IEnumerator Shot(string label)
    {
        yield return new WaitForEndOfFrame();
        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(output), "perf_" + label + ".png"), shot.EncodeToPNG());
        Destroy(shot);
    }
}
#endif
