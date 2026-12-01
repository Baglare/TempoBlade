using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Entegrasyon asama 1'in kisa Play denemesi (AstralGameplayLook, F8). YALNIZ izole kopya ve batchmode.
/// Kayit yalitimi SaveSandbox ile DEGIL (o zaman kaydin surdugu olculemezdi), ayri klasor ve urun adiyla yapilir.
/// Derlenmis kodda ve Player ayarinda SafeName yoksa Play'e HIC girilmez. Performans olcmez.
/// </summary>
[InitializeOnLoad]
public static class AstralGameplayPlaytest
{
    private const string Flag = "-tbGameplayLook";
    private const string SafeName = "TempoBlade_AstralTest";
    private const string ScenePath = "Assets/_Project/Scenes/Gameplay.unity";
    private const string Rooms = "Assets/_Project/ScriptableObjects/Rooms/";
    private const string Shots = "Docs/AssetStudio/onizleme/unity/anaoyun";
    public const string ReportPath = "Docs/AssetStudio/raporlar/gameplay-look.json";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;

    private static readonly string[] Covered = { "EnemyAssassin", "EnemyDuelist", "EnemyMelee", "EnemyWarden" };

    private static IEnumerator routine;
    private static double startedAt;
    private static bool finished, keepAlive;
    private static int errors, lastFrame = -1;
    private static readonly List<object> checks = new List<object>();
    private static readonly List<object> errorSamples = new List<object>();
    private static readonly Dictionary<string, object> report = new Dictionary<string, object>();

    static AstralGameplayPlaytest()
    {
        if (!Application.isBatchMode || Array.IndexOf(Environment.GetCommandLineArgs(), Flag) < 0) return;
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) Begin(); };
        Application.logMessageReceived += OnLog;
        if (EditorApplication.isPlaying) Begin();
    }

    /// <summary>Yalitim tamsa null, degilse bulunan adlar.</summary>
    private static string Unsafe()
    {
        string a = typeof(SaveManager).GetField("FOLDER_NAME", Hidden)?.GetRawConstantValue() as string;
        string b = typeof(SkillTreeTesterSaveStore).GetField("FolderName", Hidden)?.GetRawConstantValue() as string;
        return a == SafeName && b == SafeName && PlayerSettings.productName == SafeName && Application.productName == SafeName
            ? null : a + " | " + b + " | " + PlayerSettings.productName + " | " + Application.productName;
    }

    public static void StartBatch()
    {
        string problem = !Application.isBatchMode ? "batchmode degil" : Unsafe();
        if (problem != null)
        {
            AssetStudioCapture.Result(AssetStudioShowcase.ToJson(new Dictionary<string, object>
                { ["step"] = "gameplay-look", ["ok"] = false, ["blocked"] = "kayit yalitimi yok, Play'e girilmedi: " + problem }, -1));
            if (Application.isBatchMode) EditorApplication.Exit(5);
            return;
        }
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

    private static void Begin()
    {
        if (routine != null || finished) return;
        startedAt = EditorApplication.timeSinceStartup;
        if (Unsafe() != null)
        {
            Check("kayitYalitimi", false, Unsafe());
            Finish(false);
            return;
        }
        AstralSliceInputRig.Begin();
        routine = Scenario();
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (finished || Time.frameCount == lastFrame) return; // oyun karesi basina en cok bir adim
        lastFrame = Time.frameCount;
        try
        {
            AstralSliceInputRig.Flush();
            PlayerCombat p = Player();
            if (keepAlive && p != null && !p.IsDead) p.currentHealth = p.maxHealth;
            if (EditorApplication.timeSinceStartup - startedAt > 300.0)
            {
                Check("zamanAsimi", false);
                Finish(false);
            }
            else if (!Step(routine)) Finish(true);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Finish(false);
        }
    }

    private static readonly Stack<IEnumerator> nested = new Stack<IEnumerator>();

    /// <summary>Senaryonun bir karelik adimi; ic ice IEnumerator donerse once onu bitirir.</summary>
    private static bool Step(IEnumerator root)
    {
        while (true)
        {
            IEnumerator current = nested.Count > 0 ? nested.Peek() : root;
            if (!current.MoveNext())
            {
                if (nested.Count == 0) return false;
                nested.Pop();
                continue;
            }
            if (current.Current is IEnumerator child)
            {
                nested.Push(child);
                continue;
            }
            return true;
        }
    }

    private static void OnLog(string text, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        if (text != null && text.StartsWith("TB_RESULT")) return;
        errors++;
        if (errorSamples.Count < 12)
            errorSamples.Add(checks.Count + ". denetimden sonra: " + text + " || " + (stack != null ? stack.Substring(0, Mathf.Min(300, stack.Length)) : ""));
    }

    private static void Check(string name, bool ok, object value = null) =>
        checks.Add(new Dictionary<string, object> { ["name"] = name, ["ok"] = ok, ["value"] = value });

    private static PlayerCombat Player() => Object.FindAnyObjectByType<PlayerCombat>();
    private static AstralGameplayLook Look() => Object.FindAnyObjectByType<AstralGameplayLook>();
    private static List<EnemyBase> Living() => EnemyBase.ActiveEnemies.Where(e => e != null && !e.IsDying).ToList();

    /// <summary>Gercek bakis acisi (derece), kameranin kendi donusunden: ayar yazilip uygulanmazsa yakalansin.</summary>
    private static float Angle()
    {
        Camera cam = IsoStage.ActiveCamera;
        return cam != null ? Iso3DSettings.ElevationDeg - Mathf.DeltaAngle(cam.transform.eulerAngles.x, 0f) : -1f;
    }

    private static IEnumerator Seconds(double s)
    {
        for (double until = EditorApplication.timeSinceStartup + s; EditorApplication.timeSinceStartup < until;) yield return null;
    }

    private static IEnumerator Until(Func<bool> done, double s)
    {
        for (double until = EditorApplication.timeSinceStartup + s; !done() && EditorApplication.timeSinceStartup < until;) yield return null;
    }

    private static IEnumerator F8()
    {
        AstralSliceInputRig.Tap(Key.F8);
        for (int i = 0; i < 12; i++) yield return null;
    }

    private static void Shot(string name)
    {
        AssetStudioCapture.CaptureInfo i = AssetStudioCapture.CaptureCamera(IsoStage.ActiveCamera, 1600, 900, Shots + "/" + name + ".png", 0);
        Check("goruntu:" + name, i.ok, i.error);
    }

    private static string PipelineName() =>
        QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline.name : "(kalite bos)";

    /// <summary>Kapaninca geri gelmesi gereken durum.</summary>
    private static SortedDictionary<string, string> State()
    {
        PlayerCombat p = Player();
        Camera cam = IsoStage.ActiveCamera;
        UniversalAdditionalCameraData data = cam != null ? cam.GetUniversalAdditionalCameraData() : null;
        TempoTransitionFX fx = Object.FindAnyObjectByType<TempoTransitionFX>(FindObjectsInactive.Include);
        HeroWeaponSocket socket = Object.FindAnyObjectByType<HeroWeaponSocket>();
        return new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["kapi"] = AstralSlice.Active + "/" + (AstralRenderScope.Current != null) + "/" + (AstralTempoDriver.Instance != null),
            ["pipeline"] = PipelineName(),
            ["kataloglar"] = (WeaponVisualCatalogSO.SliceOverride != null) + "/" + (CombatAnimationLibrarySO.SliceOverride != null)
                             + "/" + HeroAnimatorDriver.StanceLayerEnabled,
            ["ortam"] = RenderSettings.ambientMode + " " + RenderSettings.ambientSkyColor + RenderSettings.ambientEquatorColor
                        + RenderSettings.ambientGroundColor + RenderSettings.fog,
            ["shader"] = string.Join(" ", new[] { "_AstralFogColor", "_AstralFogParams", "_AstralUnderColor", "_AstralEnvParams", "_AstralPlane", "_AstralTempo" }
                .Select(n => Shader.GetGlobalVector(n).ToString("F3"))),
            ["aci"] = Angle().ToString("F2"),
            ["kamera"] = data != null ? data.renderPostProcessing + "/" + data.antialiasing : "yok",
            ["perde"] = fx != null && fx.flashOverlay != null ? fx.flashOverlay.enabled.ToString() : "yok",
            ["silah"] = socket == null ? "yok" : string.Join(",", socket.ActiveVisuals.Where(v => v != null)
                .SelectMany(v => v.GetComponentsInChildren<MeshFilter>(true)).Where(f => f.sharedMesh != null)
                .Select(f => AssetDatabase.GetAssetPath(f.sharedMesh) + ":" + f.sharedMesh.name).Distinct().OrderBy(x => x, StringComparer.Ordinal)),
            ["govde"] = p == null ? "yok" : string.Join(",", p.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(r => r.enabled && r.gameObject.activeInHierarchy && r.GetComponent<TempoNeonShellPart>() == null)
                .Select(r => r.name).OrderBy(x => x, StringComparer.Ordinal)),
            ["parcalar"] = Object.FindObjectsByType<SliceTelegraphs>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length + "/"
                + Object.FindObjectsByType<SliceClashSpacing>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length + "/"
                + Object.FindObjectsByType<AstralRenderScope>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length,
            ["yeniGovde"] = NewBodies().ToString(),
            ["olcekKorumasi"] = Object.FindObjectsByType<SliceScaleGuard>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(g => g.Wrapped).ToString(),
            ["savurus"] = p == null ? "yok" : string.Join(",", BladeSweep.ActiveSweeps.Where(b => b != null && b.transform.IsChildOf(p.transform))
                .Select(b => b.trailInnerColor.ToString() + b.trailOuterColor))
        };
    }

    private static float AssetContrast()
    {
        var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>("Assets/_Project/AstralSlice/Settings/AstralVolume.asset");
        return asset != null && asset.TryGet(out ColorAdjustments c) ? c.contrast.value : float.NaN;
    }

    private static int NewBodies() =>
        Object.FindObjectsByType<AstralCharacterVisual>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(v => v.Shown);

    private static List<object> Diff(SortedDictionary<string, string> a, SortedDictionary<string, string> b) =>
        a.Keys.Where(k => a[k] != b[k]).Select(k => (object)(k + ": " + a[k] + " -> " + b[k])).ToList();

    private static void CheckOpen(string where)
    {
        AstralGameplayLook look = Look();
        bool hero = Player() != null && Player().GetComponentsInChildren<AstralCharacterVisual>(true).Any(v => v.Shown);
        Check("acik:" + where, look != null && look.Open && AstralSlice.Active && AstralRenderScope.Current != null
            && AstralRenderScope.Current.Applied && hero, "bilesen " + (look != null && look.Open) + ", kahraman " + hero);
        Check("kayitNormal:" + where, SliceRoot.Instance == null && !SaveSandbox.Active && SaveManager.Instance != null && !SaveManager.Instance.IsSandboxed);
    }

    private static void CheckClosed(string where) =>
        Check("kapali:" + where, !AstralSlice.Active && AstralRenderScope.Current == null && WeaponVisualCatalogSO.SliceOverride == null
            && CombatAnimationLibrarySO.SliceOverride == null && !HeroAnimatorDriver.StanceLayerEnabled, SceneManager.GetActiveScene().name);

    private static void CheckEnemies(string where)
    {
        var seen = new SortedDictionary<string, string>(StringComparer.Ordinal);
        bool ok = true;
        foreach (EnemyBase e in Living())
        {
            string type = e.GetType().Name;
            AstralCharacterVisual v = e.GetComponentInChildren<AstralCharacterVisual>(true);
            bool guard = e.GetComponentInChildren<SliceScaleGuard>(true) != null, facing = e.GetComponentInChildren<SliceEnemyFacing>(true) != null;
            bool good = Covered.Contains(type) ? v != null && v.Shown && guard && facing : v == null && !guard && !facing;
            if (good && seen.ContainsKey(type)) continue;
            seen[type] = good ? (v != null ? "yeni" : "eski") : "HATALI yeni=" + (v != null && v.Shown) + " koruma=" + guard + " bakis=" + facing;
            ok &= good;
        }
        Check("dusmanGorunumu:" + where, ok && seen.Count > 0, string.Join(", ", seen.Select(x => x.Key + "=" + x.Value)));
    }

    private static IEnumerator StartRoom(string asset, List<string> frames)
    {
        RoomManager rooms = RoomManager.Instance;
        RoomSO room = AssetDatabase.LoadAssetAtPath<RoomSO>(Rooms + asset);
        Check("odaVar:" + asset, room != null && rooms != null);
        if (room == null || rooms == null) yield break;
        rooms.currentRoomData = room;
        rooms.StartRoom();
        for (int i = 0; i < 5; i++)
        {
            yield return null;
            frames?.Add(Angle().ToString("F2"));
        }
        yield return Until(() => Living().Count > 0, 12);
        yield return Seconds(1.2);
    }

    private static bool RoomClear() => RoomManager.Instance != null && !RoomManager.Instance.isRoomActive && Living().Count == 0;

    private static IEnumerator ClearRoom(string where)
    {
        double until = EditorApplication.timeSinceStartup + 45.0;
        while (!RoomClear() && EditorApplication.timeSinceStartup < until)
        {
            foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
            yield return Seconds(0.2);
        }
        Check("odaTemizlendi:" + where, RoomClear(), "timeScale " + Time.timeScale + ", kalan " + Living().Count);
    }

    private static IEnumerator Scenario()
    {
        report["schema"] = "tb.gameplay-look/1";
        report["generatedAt"] = DateTime.Now.ToString("s");
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || SaveManager.Instance == null || RoomManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        string folder = (string)typeof(SaveManager).GetProperty("SaveDirectory", Hidden).GetValue(SaveManager.Instance);
        bool isolated = Path.GetFileName(folder) == SafeName;
        Check("kayitKlasoruAyri", isolated, Path.GetFileName(folder));
        if (!isolated) yield break;
        keepAlive = true;

        // 1) Kapali baslar.
        yield return StartRoom("Room_01.asset", null);
        Check("baslangictaKapali", Look() != null && !Look().Open && !AstralGameplayLook.Wanted);
        CheckClosed("baslangic");
        TempoManager.Instance.SetTempoImmediate(0f, true);
        yield return Seconds(0.5);
        SortedDictionary<string, string> before = State();
        report["kapaliDurum"] = before.ToDictionary(x => x.Key, x => (object)x.Value);
        Shot("01_oda1_kapali");

        // 2) F8 (gercek tus olayi) ile acilir. Karsi ornek: durum karsilastirmasi acik/kapali farkini gormeli.
        yield return F8();
        yield return Seconds(1.5);
        CheckOpen("oda1");
        CheckEnemies("oda1");
        SortedDictionary<string, string> open = State();
        report["acikDurum"] = open.ToDictionary(x => x.Key, x => (object)x.Value);
        Check("karsiOrnek:acikDurumFarkli", Diff(before, open).Count >= 6, Diff(before, open).Count + " alan");
        Check("dovusAcisi40", Mathf.Abs(Angle() - 40f) < 0.05f, Angle());
        AstralRenderSettingsSO used = AstralRenderScope.Current != null ? AstralRenderScope.Current.settings : null;
        Check("ayarKopyasi", used != null && !EditorUtility.IsPersistent(used) && !used.planarReflection && used.fogMax == 0f);
        Check("kontrastYalnizKopyada", used != null && used.volumeProfile != null && !EditorUtility.IsPersistent(used.volumeProfile)
            && used.volumeProfile.TryGet(out ColorAdjustments own) && !EditorUtility.IsPersistent(own)
            && own.contrast.value == AstralGameplayLook.OldArenaContrast && AssetContrast() == 27f, "varlik " + AssetContrast());
        Shot("02_oda1_acik");

        // 3) Kapatinca eski durum geri gelir; iki kez.
        for (int round = 1; round <= 2; round++)
        {
            yield return F8();
            TempoManager.Instance.SetTempoImmediate(0f, true);
            yield return Seconds(1.0);
            CheckClosed("tur" + round);
            List<object> left = Diff(before, State());
            Check("geriDondu:tur" + round, left.Count == 0, left);
            if (round == 1) Shot("03_oda1_tekrar_kapali");
            yield return F8();
            yield return Seconds(0.8);
            CheckOpen("tur" + round + "Sonrasi");
        }

        // 4) Oda temizlenince 30; ayni sahnede yeni oda baslarsa ilk cizilen karede 40.
        yield return ClearRoom("oda1");
        yield return Seconds(2.0);
        Check("sakinAci30", Mathf.Abs(Angle() - 30f) < 0.05f, Angle());
        Shot("04_oda1_sakin_acik");
        var frames = new List<string>();
        yield return StartRoom("Room_02.asset", frames);
        Check("yeniOdaIlkKare40", frames.Count == 5 && frames.All(f => f == (40f).ToString("F2")), string.Join(" ", frames));

        // 5) Dort yeni tur kesin gorunsun diye oyuncunun yaninda dogar (oda listesine girmez, sonra silinir).
        var extra = new List<GameObject>();
        Vector3 at = Player().transform.position;
        string[] types = { "Assassin", "Duelist", "Melee", "Warden" };
        EnemySO[] all = AssetDatabase.FindAssets("t:EnemySO").Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<EnemySO>).Where(x => x != null && x.prefab != null).ToArray();
        for (int i = 0; i < types.Length; i++)
        {
            EnemySO so = all.FirstOrDefault(x => x.name == "Enemy_" + types[i]);
            Check("turVar:" + types[i], so != null);
            if (so == null) continue;
            GameObject go = Object.Instantiate(so.prefab, at + new Vector3(i < 2 ? -3.5f : 3.5f, i % 2 == 0 ? 1.8f : -1.8f, 0f), Quaternion.identity);
            go.GetComponent<EnemyBase>().enemyData = so;
            extra.Add(go);
        }
        yield return Seconds(1.5);
        CheckEnemies("oda2");
        Check("dortTurGoruldu", Covered.All(c => Living().Any(e => e.GetType().Name == c)),
            string.Join(",", Living().Select(e => e.GetType().Name).Distinct()));
        Shot("05_oda2_acik");
        for (int i = 0; i < 6; i++) // kumas: art arda kareler
        {
            yield return Seconds(0.25);
            Shot("05_dizi_" + i);
        }
        TempoManager.Instance.SetTempoImmediate(TempoManager.Instance.maxTempo, true);
        yield return Seconds(1.0);
        report["T3karesi"] = TempoManager.Instance.CurrentTier.ToString();
        Shot("06_oda2_T3_acik");
        // Ayni an: zaman neredeyse durur, once acik sonra kapali cekilir (yalniz goruntu).
        Time.timeScale = 0.0001f;
        for (int i = 0; i < 3; i++) yield return null;
        Shot("07_ayni_an_acik");
        yield return F8();
        yield return Seconds(0.6);
        Check("kapanincaYeniGovdeKalmadi", NewBodies() == 0, NewBodies());
        report["ayniAnZaman"] = Time.timeScale;
        Shot("07_ayni_an_kapali");
        Time.timeScale = 1f;
        yield return F8();
        foreach (GameObject go in extra)
            if (go != null) Object.Destroy(go);
        yield return null;
        yield return StartRoom("Room_Boss.asset", null);
        CheckOpen("boss");
        CheckEnemies("boss");
        Shot("08_boss_acik");

        // 6) Kayit surer: normal TrySave test klasorune yazar ve diskteki deger degisir.
        // Oyunun kendi AddGold yolu: totalGold cuzdanin aynasidir, dogrudan yazilan deger kayitta cuzdandan ezilir.
        string file = Path.Combine(folder, "save.json");
        SaveManager.Instance.TrySave();
        int DiskGold() => File.Exists(file) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(file)).totalGold : -1;
        int goldBefore = DiskGold();
        SaveManager.Instance.AddGold(1234);
        bool saved = SaveManager.Instance.TrySave();
        Check("gorunumAcikkenKayitDiskeYazildi", AstralSlice.Active && saved && goldBefore >= 0 && DiskGold() == goldBefore + 1234,
            goldBefore + " -> " + DiskGold());

        // 7) Oyunun kendi kapisi: oda temizlenir, kapi kullanilir, sahne yeniden yuklenir, secim surer.
        yield return StartRoom("Room_01.asset", null);
        yield return ClearRoom("kapi");
        yield return Seconds(1.5);
        AstralGameplayLook old = Look();
        RewardDoor door = Object.FindObjectsByType<RewardDoor>(FindObjectsSortMode.None).FirstOrDefault(d => d.gameObject.activeInHierarchy);
        Check("kapiVar", door != null);
        if (door != null)
        {
            door.InteractDoor(Player().gameObject);
            yield return Until(() => old == null && Look() != null && Look().Open, 15);
            yield return Seconds(2.0);
            Check("kapidanGecildi", old == null && SceneManager.GetActiveScene().name == "Gameplay");
            CheckOpen("kapidanSonra");
            Check("kapidanSonraAci40", Mathf.Abs(Angle() - 40f) < 0.05f, Angle());
            Shot("09_kapidan_sonra");
        }

        // 8) Gercek olum, Tekrar Dene (Hub), yeniden kosu.
        keepAlive = false;
        double kill = EditorApplication.timeSinceStartup + 15.0;
        while (Player() != null && !Player().IsDead && EditorApplication.timeSinceStartup < kill)
        {
            Player().TakeDamage(100000f);
            yield return null;
        }
        Check("oyuncuOldu", Player() != null && Player().IsDead);
        GameOverManager over = Object.FindAnyObjectByType<GameOverManager>();
        yield return Until(() => Time.timeScale == 0f, 8);
        Check("olumEkraniGeldi", over != null && Time.timeScale == 0f, Time.timeScale);
        if (over == null) yield break;
        over.RetryRun();
        yield return Until(() => SceneManager.GetActiveScene().name == "Hub", 15);
        yield return Seconds(1.5);
        Check("hubaDonuldu", SceneManager.GetActiveScene().name == "Hub");
        CheckClosed("hub");
        Check("hubPipelineEski", PipelineName() == before["pipeline"], PipelineName());
        Check("hubdaBilesenYok", Look() == null);
        HubManager hub = Object.FindAnyObjectByType<HubManager>();
        Check("hubVar", hub != null);
        if (hub == null) yield break;
        hub.StartRun();
        yield return Until(() => Look() != null && Look().Open && Player() != null, 15);
        keepAlive = true;
        yield return Seconds(2.0);
        CheckOpen("hubdanSonra");
        Shot("10_hubdan_sonra");
        yield return F8();
        yield return Seconds(0.6);
        CheckClosed("son");
        Check("kontrastVarligiAyniKaldi", AssetContrast() == 27f, AssetContrast());
        Check("senaryoBitti", true);
    }

    private static void Finish(bool completed)
    {
        if (finished) return;
        finished = true;
        EditorApplication.update -= Tick;
        AstralSliceInputRig.End();
        if (!checks.Cast<Dictionary<string, object>>().Any(c => (string)c["name"] == "senaryoBitti")) completed = false; // erken cikis basari sayilmaz
        List<object> failed = checks.Cast<Dictionary<string, object>>().Where(c => !(bool)c["ok"]).Select(c => c["name"]).ToList();
        bool ok = completed && errors == 0 && failed.Count == 0;
        report["ok"] = ok;
        report["completed"] = completed;
        report["seconds"] = EditorApplication.timeSinceStartup - startedAt;
        report["checks"] = checks;
        report["errors"] = errors;
        report["errorSamples"] = errorSamples;
        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, AssetStudioShowcase.ToJson(report, 0));
        AssetStudioCapture.Result(AssetStudioShowcase.ToJson(new Dictionary<string, object>
        {
            ["step"] = "gameplay-look", ["ok"] = ok, ["completed"] = completed, ["checks"] = checks.Count,
            ["failed"] = failed, ["errors"] = errors, ["report"] = ReportPath
        }, -1));
        EditorApplication.Exit(ok ? 0 : 3);
    }
}
