using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// "V1 degismedi" regresyonu (V2_SOZLESMESI.md 4b). Yalniz izole kopya, batchmode; DILIM SAHNESI ACILMAZ:
///   isolated.py run --method AstralV1Regression.StartBatch --no-quit --expect-result -- -tbV1Regression
///
/// Gercek Gameplay sahnesinde iki seyi olcer: (1) V2 hicbir yoldan gelmiyor (kapilar kapali, katalog ve animasyon
/// kutuphanesi V2/dilim varligina bagli degil), (2) eski davranis SURUYOR (V1 shader ve aglar, neon katmani, kizil T3).
/// Checkpoint'le piksel karsilastirmasi DEGILDIR; dosya esitligini Tools/AssetStudio/unity/v1_check.py gosterir.
/// </summary>
[InitializeOnLoad]
public static class AstralV1Regression
{
    private const string Flag = "-tbV1Regression";
    private const string ScenePath = "Assets/_Project/Scenes/Gameplay.unity";
    private const string CatalogPath = "Assets/_Project/Resources/AssetStudio/WeaponVisualCatalog.asset";
    private const string LibraryPath = "Assets/_Project/Resources/CombatAnimationLibrary.asset";
    private const string PipelineBeforeKey = "AstralV1Regression.Pipeline";
    public const string ReportPath = "Docs/AssetStudio/raporlar/v1-regresyon.json";

    private static readonly string[] Forbidden = { "/WeaponsV2/", "/AstralV2/", "/AstralSlice/", "/Art/Generated/Characters/", "AstralWeaponV2" };

    private static IEnumerator routine;
    private static double startedAt;
    private static bool finished;
    private static int errors;
    private static readonly List<object> checks = new List<object>();
    private static readonly List<object> errorSamples = new List<object>();
    private static readonly Dictionary<string, object> report = new Dictionary<string, object>();

    static AstralV1Regression()
    {
        if (!Application.isBatchMode || Array.IndexOf(Environment.GetCommandLineArgs(), Flag) < 0) return;
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) Begin(); };
        Application.logMessageReceived += OnLog;
        if (EditorApplication.isPlaying) Begin();
    }

    public static void StartBatch()
    {
        if (!Application.isBatchMode)
        {
            Debug.LogError("AstralV1Regression yalniz batchmode'da calisir.");
            return;
        }
        SessionState.SetString(PipelineBeforeKey, PipelineName());
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); // kaydedilmez
        int ticks = 0;
        EditorApplication.CallbackFunction enter = null;
        enter = () =>
        {
            if (++ticks < 10) return; // StartSceneBootstrap'in delayCall'lari bitsin
            EditorApplication.update -= enter;
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            EditorApplication.EnterPlaymode();
        };
        EditorApplication.update += enter;
    }

    private static string PipelineName() =>
        UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null
            ? UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name : "(yok)";

    private static void Begin()
    {
        if (routine != null) return;
        startedAt = EditorApplication.timeSinceStartup;
        routine = Scenario();
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (finished) return;
        try
        {
            if (EditorApplication.timeSinceStartup - startedAt > 240.0) Finish(false);
            else if (!routine.MoveNext()) Finish(true);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Finish(false);
        }
    }

    private static void OnLog(string text, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        if (text != null && text.StartsWith("TB_RESULT")) return;
        errors++;
        if (errorSamples.Count < 10) errorSamples.Add(text);
    }

    private static void Check(string name, bool ok, object value = null) =>
        checks.Add(new Dictionary<string, object> { ["name"] = name, ["ok"] = ok, ["value"] = value });

    private static IEnumerator Scenario()
    {
        report["schema"] = "tb.v1-regression/1";
        report["generatedAt"] = DateTime.Now.ToString("s");
        report["scene"] = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
        Check("gameplaySahnesi", (string)report["scene"] == ScenePath, report["scene"]);

        // Varlik bagimliliklari (tam zincir).
        foreach (string asset in new[] { CatalogPath, LibraryPath })
        {
            string[] dependencies = AssetDatabase.GetDependencies(asset, true);
            List<object> bad = dependencies.Where(d => Forbidden.Any(f => d.Contains(f))).Select(d => (object)d).ToList();
            Check("bagimlilik:" + Path.GetFileName(asset), dependencies.Length > 1 && bad.Count == 0,
                bad.Count > 0 ? (object)bad : dependencies.Length + " varlik, V2 yok");
        }

        PlayerCombat player = null;
        double until = EditorApplication.timeSinceStartup + 60.0;
        while (player == null && EditorApplication.timeSinceStartup < until)
        {
            player = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
            yield return null;
        }
        Check("oyuncuDogdu", player != null);
        if (player == null) yield break;
        for (int i = 0, start = Time.frameCount; i < 100000 && Time.frameCount < start + 90; i++) yield return null;

        // Kapilar kapali.
        Check("kapiKapali", !AstralSlice.Active && !SaveSandbox.Active && SliceRoot.Instance == null);
        Check("dilimKatmaniYok", AstralRenderScope.Current == null && AstralTempoDriver.Instance == null
            && UnityEngine.Object.FindAnyObjectByType<AstralCharacterVisual>() == null);
        Check("kapiGecersizKilmaYok", WeaponVisualCatalogSO.SliceOverride == null && CombatAnimationLibrarySO.SliceOverride == null);
        Check("kapiDurusKatmaniKapali", !HeroAnimatorDriver.StanceLayerEnabled && !HeroAnimatorDriver.StanceLayerActive);
        Check("kapiIsoStageVarsayilan", !IsoStage.SliceGroundClip.HasValue && IsoStage.SliceFocusShift == Vector2.zero
            && IsoStage.SliceYaw == 0f && IsoStage.SliceZoom == 1f);
        Check("kapiDilimBilesenleriYok", AstralVfxDirector.Instance == null && AstralForeground.Instance == null
            && UnityEngine.Object.FindAnyObjectByType<SliceTelegraphs>(FindObjectsInactive.Include) == null
            && UnityEngine.Object.FindAnyObjectByType<SliceScaleGuard>(FindObjectsInactive.Include) == null
            && UnityEngine.Object.FindAnyObjectByType<SliceVisualSmoothing>(FindObjectsInactive.Include) == null
            && UnityEngine.Object.FindAnyObjectByType<AstralEnvironment>(FindObjectsInactive.Include) == null);
        Check("kapiGenelShaderDegeriYok", Shader.GetGlobalVector("_AstralTempo") == Vector4.zero, Shader.GetGlobalVector("_AstralTempo").ToString());
        Check("normalArenaVar", UnityEngine.Object.FindObjectsByType<Iso3DArena>(FindObjectsInactive.Exclude).Length > 0
            && RoomManager.Instance != null && RoomManager.Instance.currentRoomData != null
            && !AssetDatabase.GetAssetPath(RoomManager.Instance.currentRoomData).Contains("/AstralSlice/"),
            RoomManager.Instance != null && RoomManager.Instance.currentRoomData != null
                ? AssetDatabase.GetAssetPath(RoomManager.Instance.currentRoomData) : "oda yok");
        TempoTransitionFX transition = UnityEngine.Object.FindAnyObjectByType<TempoTransitionFX>(FindObjectsInactive.Include);
        Check("kapiGecisPerdesiAcik", transition != null && transition.flashOverlay != null && transition.flashOverlay.enabled);
        string before = SessionState.GetString(PipelineBeforeKey, "");
        Check("pipelineDegismedi", before.Length > 0 && PipelineName() == before, before + " -> " + PipelineName());

        foreach (object o in StageChecks()) yield return o;

        // Silah: ortak katalog, V1 ag ve V1 shader.
        WeaponVisualCatalogSO catalog = WeaponVisualCatalogSO.Instance;
        Check("ortakKatalog", catalog != null && AssetDatabase.GetAssetPath(catalog) == CatalogPath,
            catalog != null ? AssetDatabase.GetAssetPath(catalog) : null);
        HeroWeaponSocket socket = UnityEngine.Object.FindAnyObjectByType<HeroWeaponSocket>();
        report["applyTypeDefaults"] = catalog != null && catalog.applyTypeDefaults;
        report["weapon"] = player.currentWeapon != null ? player.currentWeapon.name : null;
        WeaponVisual visual = socket != null && socket.ActiveVisuals.Count > 0 ? socket.ActiveVisuals[0] : null;
        if (visual != null)
        {
            List<string> meshes = visual.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                .Select(f => AssetDatabase.GetAssetPath(f.sharedMesh)).Distinct().ToList();
            List<string> shaders = visual.renderers.Where(r => r != null).SelectMany(r => r.sharedMaterials)
                .Where(m => m != null).Select(m => m.shader.name).Distinct().ToList();
            Check("silahV1Agi", meshes.Count > 0 && meshes.All(m => m.StartsWith("Assets/_Project/Art/Generated/Weapons/")),
                string.Join(", ", meshes));
            Check("silahV1Shader", shaders.Count > 0 && shaders.All(s => s == "TempoBlade/AstralWeapon"), string.Join(", ", shaders));
        }
        else
        {
            // Takili gorsel yoksa V1 ag/shader denetimi yapilamadi: basari sayilmaz.
            Check("silahGorseliOlculdu", false, "takili WeaponVisual yok; V1 ag ve shader olculemedi");
        }

        // Eski neon katmani ve kizil T3 calismaya devam ediyor.
        TempoManager tm = TempoManager.Instance;
        double settle = EditorApplication.timeSinceStartup + 3.0;
        while (EditorApplication.timeSinceStartup < settle)
        {
            player.currentHealth = player.maxHealth;
            tm.SetTempoImmediate(tm.maxTempo, true);
            yield return null;
        }
        // Vurulan oyuncu kademe kaybeder, V1 parlamasi da emisyon blogunu gecici olarak siler. Esik degismez; kosul saglanmazsa kalir.
        ModelHitFlash flash = player.GetComponentInChildren<ModelHitFlash>(true);
        double ready = EditorApplication.timeSinceStartup + 10.0;
        while (EditorApplication.timeSinceStartup < ready
               && (tm.CurrentTier != TempoManager.TempoTier.T3 || (flash != null && flash.IsFlashing)))
        {
            player.currentHealth = player.maxHealth;
            tm.SetTempoImmediate(tm.maxTempo, true);
            yield return null;
            if (flash == null) flash = player.GetComponentInChildren<ModelHitFlash>(true);
        }
        bool flashing = flash != null && flash.IsFlashing;
        report["flashing"] = flashing;
        Check("olcumT3veFlassiz", tm.CurrentTier == TempoManager.TempoTier.T3 && !flashing, tm.CurrentTier + ", flas=" + flashing);
        report["tier"] = tm.CurrentTier.ToString();
        report["neonIntensity"] = TempoNeon.Intensity;
        report["neonSetting"] = TempoSettings.NeonEffects;
        bool neonOn = TempoSettings.NeonEffects > 0.05f; // oyuncu ayari kapaliysa katman bilerek sonuktur
        Check("neonYonetmeniEtkin", TempoNeonDirector.Instance != null && TempoNeonDirector.Instance.isActiveAndEnabled);
        Check("neonT3Calisiyor", neonOn && TempoNeon.Intensity > 0.3f, TempoNeon.Intensity);
        int shells = UnityEngine.Object.FindObjectsByType<TempoNeonShellPart>(FindObjectsInactive.Exclude)
            .Count(p => p.GetComponent<Renderer>() != null && p.GetComponent<Renderer>().enabled);
        Check("neonKabuguCiziliyor", neonOn && shells > 0, shells);

        TempoEmissionDriver emission = player.GetComponentInChildren<TempoEmissionDriver>(true);
        Color? written = ReadEmission(emission);
        Check("kizilT3Emisyonu", written.HasValue && written.Value.r > 1f && written.Value.r > written.Value.b * 1.5f,
            written.HasValue ? written.Value.ToString("F2") : "okunamadi");

        foreach (object o in FirstAngles(player)) yield return o;
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tbV1Shots") >= 0)
            foreach (object o in Shots()) yield return o;
    }

    /// <summary>
    /// Yalniz goruntu (denetim listesi degismez, hukum yok): T3 neon ile kahraman ve eski olum efekti, art arda 14'er kare.
    /// Dash hayaleti burada CEKILMEZ (girdi gerekir).
    /// </summary>
    private static IEnumerable Shots()
    {
        const string folder = "Docs/AssetStudio/onizleme/unity/dilim/tur2";
        var files = new List<object>();
        report["shots"] = files;
        PlayerCombat player = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
        TempoManager tm = TempoManager.Instance;
        if (player == null || tm == null) yield break;
        double settle = EditorApplication.timeSinceStartup + 2.0;
        while (EditorApplication.timeSinceStartup < settle)
        {
            player.currentHealth = player.maxHealth;
            tm.SetTempoImmediate(tm.maxTempo, true);
            yield return null;
        }
        foreach (string kind in new[] { "neon", "olum" })
        {
            EnemyBase victim = kind == "olum" ? AstralAngleExperiment.Alive().FirstOrDefault() : null;
            if (kind == "olum" && victim == null)
            {
                report["shotsNote"] = "olum karesi yok: canli dusman kalmamis";
                continue;
            }
            if (victim != null) victim.TakeDamage(100000f);
            for (int i = 0; i < 14; i++)
            {
                player.currentHealth = player.maxHealth;
                Camera cam = IsoStage.ActiveCamera;
                string path = folder + "/v1_" + kind + "_" + i.ToString("00") + ".png";
                AssetStudioCapture.CaptureInfo info = cam != null ? AssetStudioCapture.CaptureCamera(cam, 1920, 1080, path, 0) : null;
                files.Add(new Dictionary<string, object> { ["file"] = path, ["ok"] = info != null && info.ok, ["frame"] = Time.frameCount, ["tier"] = tm.CurrentTier.ToString() });
                for (int start = Time.frameCount; Time.frameCount == start;) yield return null;
            }
        }
    }

    /// <summary>
    /// SALT OLCUM (dilim yok): dusman kahramanin yanina konur, 1 sn yay gorulmez, sonra kendi saldirilarinin ilk yay acisi ve
    /// bir onceki karedeki nisan acisi yazilir. Aciya gecti/kaldi hukmu verilmez; yalniz olcumun tamamlanmasi denetlenir.
    /// </summary>
    private static IEnumerable FirstAngles(PlayerCombat player)
    {
        var rows = new List<object>();
        report["firstAttackAngles"] = rows;
        EnemyBase enemy = EnemyBase.ActiveEnemies.Where(e => e != null && !e.IsDying)
            .OrderByDescending(e => e is EnemyMelee).FirstOrDefault(e => e is EnemyMelee || e is EnemyDuelist || e is EnemyWarden);
        Vector3 home = player.transform.position;
        foreach (object o in AstralAngleExperiment.PlacementV1(player, enemy, "normal sahne | V1 yerlestirmesi", rows, 150.0)) yield return o;
        int first = rows.Count;
        Check("ilkSaldiriAcisiOlculdu", first >= 6, first + " saldiri (aciya hukum yok)");

        // Eski dilim yerlestirmesi AYNI kodla; yeni dalga odanin kendi StartRoom akisiyla gelir.
        player.transform.position = home;
        foreach (object o in AstralAngleExperiment.PlacementOld(() => UnityEngine.Object.FindAnyObjectByType<PlayerCombat>(),
                     FreshRoom, home, (Vector2)home + new Vector2(-9f, 0f), "normal sahne | eski yerlestirme", rows, 4, 300.0)) yield return o;
        report["firstAttackSummary"] = AstralAngleExperiment.Summary(rows);
        int old = rows.Count(r => ((Dictionary<string, object>)r).ContainsKey("firstAngle")) - first;
        Check("ilkSaldiriEskiYerlestirmeOlculdu", old >= 6, old + " saldiri (aciya hukum yok)");
    }

    /// <summary>Odayi oyunun kendi StartRoom'uyla yeniden baslatir ve YENI dogan yakin dovusculeri bekler.</summary>
    private static IEnumerable FreshRoom()
    {
        var before = new HashSet<EnemyBase>(AstralAngleExperiment.Alive());
        if (RoomManager.Instance != null) RoomManager.Instance.StartRoom();
        double until = EditorApplication.timeSinceStartup + 30.0;
        while (EditorApplication.timeSinceStartup < until
               && !AstralAngleExperiment.Alive().Any(e => !before.Contains(e) && e is EnemyMelee)) yield return null;
        for (int start = Time.frameCount; Time.frameCount < start + 30;) yield return null;
    }

    private static T Field<T>(object target, string name) =>
        (T)target.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(target);

    /// <summary>
    /// IsoStage'in kamera ve zemin yerlesimi, checkpoint'teki (1b6e93c) Place() formuluyle AYNI girdiden hesaplanan degerlerle
    /// karsilastirilir: acik, F9 ile kapali, yeniden acik. F9 gercek tus olayidir. F9 PlayerPrefs'e yazar: yalniz izole urun
    /// adinda calisir ve onceki deger geri konur.
    /// </summary>
    private static IEnumerable StageChecks()
    {
        IsoStage stage = UnityEngine.Object.FindAnyObjectByType<IsoStage>();
        bool isolated = Application.productName.Contains("Izole");
        Check("isoStageIzoleUrun", isolated, Application.productName);
        Check("isoStageVar", stage != null && IsoStage.Active);
        if (!isolated || stage == null || !IsoStage.Active) yield break;

        const string key = "TempoBlade.DepthCamera";
        bool had = PlayerPrefs.HasKey(key);
        int previous = PlayerPrefs.GetInt(key, 1);
        ComparePlacement(stage, "acik");

        AstralSliceInputRig.Begin();
        foreach (object o in PressF9()) yield return o;
        Camera main = Camera.main;
        Camera stageCamera = Field<Camera>(stage, "stageCamera");
        MeshRenderer ground = Field<MeshRenderer>(stage, "groundRenderer");
        Check("isoStageF9Kapali", !IsoStage.Active && IsoStage.ActiveCamera == null && !stageCamera.enabled && !ground.enabled
            && main != null && main.cullingMask != 0, main != null ? "ana kamera maskesi " + main.cullingMask : "ana kamera yok");
        foreach (object o in PressF9()) yield return o;
        Check("isoStageF9Acik", IsoStage.Active && stageCamera.enabled && ground.enabled);
        AstralSliceInputRig.End();
        if (IsoStage.Active) ComparePlacement(stage, "f9Sonrasi");

        if (had) PlayerPrefs.SetInt(key, previous);
        else PlayerPrefs.DeleteKey(key);
    }

    private static IEnumerable PressF9()
    {
        AstralSliceInputRig.Tap(UnityEngine.InputSystem.Key.F9);
        for (int i = 0; i < 20; i++)
        {
            AstralSliceInputRig.Flush();
            int frame = Time.frameCount;
            double limit = EditorApplication.timeSinceStartup + 2.0;
            while (Time.frameCount == frame && EditorApplication.timeSinceStartup < limit) yield return null;
        }
    }

    private static void ComparePlacement(IsoStage stage, string label)
    {
        // Ayni girdiyle: once gercek Place(), hemen ardindan checkpoint formulu (arada kare yok).
        typeof(IsoStage).GetMethod("Place", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(stage, null);
        Camera source = Field<Camera>(stage, "source"), cam = Field<Camera>(stage, "stageCamera"), capture = Field<Camera>(stage, "captureCamera");
        Mesh ground = Field<Mesh>(stage, "groundMesh");
        Vector2 kick = Field<Vector2>(stage, "kickOffset");
        float tierZoom = Field<float>(stage, "currentTierZoom");

        Vector3 OnGround(float x, float y) => new Vector3(x, y, Iso3DSettings.DepthForY(y));
        Vector3 p = source.transform.position;
        float size0 = Mathf.Max(0.5f, source.orthographicSize);
        float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : source.aspect;
        float halfHeight = size0 * Mathf.Max(1f, stage.coverage), halfWidth = halfHeight * aspect;
        Vector3[] corners =
        {
            OnGround(p.x - halfWidth, p.y - halfHeight), OnGround(p.x + halfWidth, p.y - halfHeight),
            OnGround(p.x + halfWidth, p.y + halfHeight), OnGround(p.x - halfWidth, p.y + halfHeight)
        };
        Vector2[] uvs = { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        Quaternion rotation = Quaternion.Euler(-stage.extraPitch, 0f, 0f);
        float fov = Mathf.Clamp(stage.fieldOfView, 5f, 80f);
        float distance = size0 * Mathf.Max(0.2f, stage.zoom) * tierZoom / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        Vector3 position = OnGround(p.x + kick.x, p.y + kick.y) - rotation * Vector3.forward * distance;

        float worst = Mathf.Max(Vector3.Distance(cam.transform.position, position), Mathf.Abs(cam.fieldOfView - fov));
        worst = Mathf.Max(worst, Quaternion.Angle(cam.transform.rotation, rotation) > 0.05f ? 1f : 0f);
        worst = Mathf.Max(worst, Vector3.Distance(capture.transform.position, p));
        worst = Mathf.Max(worst, Mathf.Max(Mathf.Abs(capture.orthographicSize - halfHeight), Mathf.Abs(capture.aspect - aspect)));
        Vector3[] v = ground.vertices;
        Vector2[] uv = ground.uv;
        for (int i = 0; i < 4; i++)
            worst = Mathf.Max(worst, Mathf.Max(Vector3.Distance(v[i], corners[i]), Vector2.Distance(uv[i], uvs[i])));
        Check("isoStageCheckpointYerlesimi:" + label, worst < 0.0005f, worst);
    }

    /// <summary>Surucunun yazdigi emisyon (renderer ya da yuva blogu).</summary>
    private static Color? ReadEmission(TempoEmissionDriver driver)
    {
        if (driver == null || driver.emissiveRenderers == null) return null;
        int id = Shader.PropertyToID("_EmissionColor");
        var block = new MaterialPropertyBlock();
        foreach (Renderer r in driver.emissiveRenderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            if (block.HasColor(id)) return block.GetColor(id);
            for (int slot = 0; slot < r.sharedMaterials.Length; slot++)
            {
                r.GetPropertyBlock(block, slot);
                if (block.HasColor(id)) return block.GetColor(id);
            }
        }
        return null;
    }

    private static void Finish(bool completed)
    {
        if (finished) return;
        finished = true;
        EditorApplication.update -= Tick;
        List<object> failed = checks.Cast<Dictionary<string, object>>().Where(c => !(bool)c["ok"]).Select(c => c["name"]).ToList();
        bool ok = completed && errors == 0 && checks.Count > 0 && failed.Count == 0;
        report["ok"] = ok;
        report["completed"] = completed;
        report["checks"] = checks;
        report["errors"] = errors;
        report["errorSamples"] = errorSamples;
        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, AssetStudioShowcase.ToJson(report, 0));
        AssetStudioCapture.Result(AssetStudioShowcase.ToJson(new Dictionary<string, object>
        {
            ["step"] = "v1-regression", ["ok"] = ok, ["completed"] = completed, ["checks"] = checks.Count,
            ["failed"] = failed, ["errors"] = errors, ["report"] = ReportPath
        }, -1));
        EditorApplication.Exit(ok ? 0 : 3);
    }
}
