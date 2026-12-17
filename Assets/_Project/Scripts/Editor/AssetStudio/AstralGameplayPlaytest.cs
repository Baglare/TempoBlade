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
/// Entegrasyon asama 1'in kisa Play denemesi (AstralGameplayLook, F8). YALNIZ izole kopya. IMGUI yakalama haric batchmode.
/// Kayit yalitimi SaveSandbox ile DEGIL (o zaman kaydin surdugu olculemezdi), ayri klasor ve urun adiyla yapilir.
/// Derlenmis kodda ve Player ayarinda SafeName yoksa Play'e HIC girilmez. Performans olcmez.
/// </summary>
[InitializeOnLoad]
public static partial class AstralGameplayPlaytest
{
    private const string Flag = "-tbGameplayLook";
    private const string SafeName = "TempoBlade_AstralTest";
    /// <summary>Ikinci izole kopya (unity-b) ayni anda kosabilsin diye ayri test adi "TempoBlade_AstralTestB" kullanir; ikisi de guvenli.</summary>
    private static bool IsSafeName(string n) => n == SafeName || n == SafeName + "B";
    private const string ScenePath = "Assets/_Project/Scenes/Gameplay.unity";
    private const string Rooms = "Assets/_Project/ScriptableObjects/Rooms/";
    private const string Shots = "Docs/AssetStudio/onizleme/unity/anaoyun";
    public const string ReportPath = "Docs/AssetStudio/raporlar/gameplay-look.json";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;

    private static readonly string[] RoomFour = { "EnemyAssassin", "EnemyDuelist", "EnemyMelee", "EnemyWarden" };
    private static readonly string[] Covered = { "EnemyAssassin", "EnemyDuelist", "EnemyMelee", "EnemyWarden", "EnemyKamikaze", "EnemyCaster", "EnemyDasher", "EnemyDeadeye", "EnemyTrapper", "EnemyResonator", "EnemyWardenLinker", "EnemyBoss", "EnemyBerserker", "EnemyColossus" };

    private static IEnumerator routine;
    private static double startedAt;
    private static bool finished, keepAlive;
    private static int errors, lastFrame = -1;
    private static readonly List<object> checks = new List<object>();
    private static readonly List<object> errorSamples = new List<object>();
    private static readonly Dictionary<string, object> report = new Dictionary<string, object>();

    static AstralGameplayPlaytest()
    {
        if (!UI06Capture && (!Application.isBatchMode || Array.IndexOf(Environment.GetCommandLineArgs(), Flag) < 0)) return;
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) Begin(); };
        Application.logMessageReceived += OnLog;
        if (EditorApplication.isPlaying) Begin();
    }

    /// <summary>Yalitim tamsa null, degilse bulunan adlar.</summary>
    private static string Unsafe()
    {
        string a = typeof(SaveManager).GetField("FOLDER_NAME", Hidden)?.GetRawConstantValue() as string;
        return IsSafeName(a) && PlayerSettings.productName == a && Application.productName == a
            ? null : a + " | " + PlayerSettings.productName + " | " + Application.productName;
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
        string[] args = Environment.GetCommandLineArgs();
        routine = ProductionReview ? ProductionScenario() : UI07Run ? UI07Entry() : UI06Capture ? UI06Scenario() : Array.IndexOf(args, "-tbUI05") >= 0 ? UI05Scenario() : Array.IndexOf(args, "-tbUI04Duzeltme") >= 0 ? UI04RScenario() : Array.IndexOf(args, "-tbUI04") >= 0 ? UI04Scenario() : Array.IndexOf(args, "-tbMKEkonomi") >= 0 ? MKEkonomiScenario() : Array.IndexOf(args, "-tbMKDusman") >= 0 ? MKDusmanScenario() : Array.IndexOf(args, "-tbMKSilah") >= 0 ? MKSilahScenario() : Array.IndexOf(args, "-tbMKYoldas") >= 0 ? MKYoldasScenario() : Array.IndexOf(args, "-tbMKDev") >= 0 ? MKDevScenario() : Array.IndexOf(args, "-tbDevMode") >= 0 ? DevModeScenario() : Array.IndexOf(args, "-tbIliski") >= 0 ? IliskiScenario() : Array.IndexOf(args, "-tbParry2D") >= 0 ? Parry2DScenario() : Array.IndexOf(args, "-tbHub") >= 0 ? HubScenario() : Array.IndexOf(args, "-tbStage1") >= 0 ? Stage1Scenario() : Array.IndexOf(args, "-tbStage3") >= 0 ? Stage3Scenario() : Array.IndexOf(args, "-tbStage4") >= 0 ? Stage4Scenario() : Array.IndexOf(args, "-tbStage5") >= 0 ? Stage5Scenario() : Array.IndexOf(args, "-tbStage6") >= 0 ? Stage6Scenario() : Array.IndexOf(args, "-tbStage8c") >= 0 ? Stage8cScenario(): Array.IndexOf(args, "-tbStage8b") >= 0 ? Stage8bScenario() : Array.IndexOf(args, "-tbStage8") >= 0 ? Stage8Scenario() : Array.IndexOf(args, "-tbOnsezi") >= 0 ? OnseziScenario() : Array.IndexOf(args, "-tbOlcum") >= 0 ? OlcumScenario() : Array.IndexOf(args, "-tbKombinasyon") >= 0 ? KombinasyonScenario() : Array.IndexOf(args, "-tbTemas") >= 0 ? TemasScenario() : Array.IndexOf(args, "-tbTekrar") >= 0 ? TekrarScenario() : Array.IndexOf(args, "-tbKitler") >= 0 ? KitlerScenario() : Array.IndexOf(args, "-tbMuhur") >= 0 ? MuhurScenario() : Array.IndexOf(args, "-tbMenus") >= 0 ? MenusScenario() : Array.IndexOf(args, "-tbUI03B") >= 0 ? UI03BScenario() : Array.IndexOf(args, "-tbRooms") >= 0 ? RoomsScenario() : Array.IndexOf(args, "-tbKosu") >= 0 ? KosuScenario() : Array.IndexOf(args, "-tbVahsiDev") >= 0 ? VahsiDevScenario() : Array.IndexOf(args, "-tbOrsMuhur") >= 0 ? OrsMuhurScenario() : Array.IndexOf(args, "-tbBosslar") >= 0 ? BosslarScenario() : Array.IndexOf(args, "-tbDonanSaniye") >= 0 ? DonanSaniyeScenario() : Scenario();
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
            if (EditorApplication.timeSinceStartup - startedAt > 780.0)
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
        bool isolated = IsSafeName(Path.GetFileName(folder));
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
        Check("dortTurGoruldu", RoomFour.All(c => Living().Any(e => e.GetType().Name == c)),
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
        Check("kapanincaYeniGovdeKalmadi", NewBodies() == 0, string.Join(", ", Object.FindObjectsByType<AstralCharacterVisual>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(v => v.Shown).Select(v => v.Id + "@" + (v.GetComponentInParent<EnemyBase>() != null ? v.GetComponentInParent<EnemyBase>().name + (v.GetComponentInParent<EnemyBase>().IsDying ? "(oluyor)" : "") : v.transform.root.name))));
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
        // Paket 4: secim acikken Hub da yeni gorunumle (Duran Saniye) acilir; eskiden Hub'da gorunum hic yoktu.
        CheckOpen("hub");
        Check("hubdaYeniOrtam", AstralHub.Current != null && AstralHub.Current.Modern);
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

    // ---- Asama 2 (-tbRooms): butun odalar, kapilar, Hub secimi, dovuste F8, boss sonrasi rota ----

    /// <summary>
    /// Oyun noktasinin yurunebilir alanin disinda kalan uzakligi (sahne metresi; iceride 0). Alan su anki Astral odanin
    /// arenasidir (oda yoksa dilim arenasi); dis bukey cokgen varsayimi (arenalar kose kesikli dikdortgen).
    /// </summary>
    private static float Outside(Vector2 gameplay)
    {
        Vector3 s = AstralRoom.ToScene(gameplay);
        var q = new Vector2(s.x, s.z);
        // Arena yurunebilir alani icbukey olabilir (kemer cukurlari, kesik koseler): icerideyse 0, degilse kenara uzaklik.
        Vector2[] o = AstralRoom.Current != null ? AstralRoom.Current.SceneOutline : AstralRoom.SliceOutline;
        if (AstralArenaBuilder.Inside(o, q)) return 0f;
        float best = float.MaxValue;
        for (int i = 0; i < o.Length; i++)
        {
            Vector2 a = o[i], b = o[(i + 1) % o.Length], ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            best = Mathf.Min(best, Vector2.Distance(q, a + ab * t));
        }
        return best;
    }

    private static float ActiveContrast()
    {
        AstralRenderScope scope = AstralRenderScope.Current;
        return scope != null && scope.settings != null && scope.settings.volumeProfile != null
            && scope.settings.volumeProfile.TryGet(out ColorAdjustments c) ? c.contrast.value : float.NaN;
    }

    private static void PlacePlayer(Vector2 at)
    {
        Rigidbody2D body = Player().GetComponent<Rigidbody2D>();
        if (body != null) body.position = at;
        Player().transform.position = at;
    }

    private static IEnumerator RoomsScenario()
    {
        report["schema"] = "tb.gameplay-rooms/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        Check("kayitKlasoruAyri", IsSafeName(Path.GetFileName((string)typeof(SaveManager).GetProperty("SaveDirectory", Hidden).GetValue(SaveManager.Instance))));
        Check("outlineDisiKarsiOrnek", Outside(new Vector2(0f, 0f)) == 0f && Outside(new Vector2(-15f, 8f)) > 3f && Outside(new Vector2(30f, 0f)) > 10f,
            Outside(new Vector2(-15f, 8f)));

        // 1) Kapaliyken baglanti hicbir sey degistirmez.
        Check("kapaliykenEskiOda", AstralRoom.Current == null && RoomManager.RoomBuilder != null);

        // 2) Secim Hub'da; ilk oda Astral gelir.
        SceneManager.LoadScene("Hub");
        yield return Until(() => Object.FindAnyObjectByType<HubManager>() != null, 15);
        yield return Seconds(1.0);
        yield return F8();
        Check("hubdaSecildi", AstralGameplayLook.Wanted && AstralSlice.Active && AstralHub.Current != null && AstralHub.Current.Modern);
        Object.FindAnyObjectByType<HubManager>().StartRun();
        yield return Until(() => Look() != null && Look().Open && Player() != null && AstralRoom.Current != null, 20);
        keepAlive = true;
        yield return Seconds(2.0);
        Check("hubdanIlkOdaAstral", AstralRoom.Current != null && RoomManager.Instance.currentRoomData != null,
            AstralRoom.Current != null ? AstralRoom.Current.name : "yok");
        CheckOpen("hubdanSonra");
        Check("astralOdadaDilimAyari", Mathf.Abs(ActiveContrast() - 27f) < 0.01f && AstralRenderScope.Current != null
            && EditorUtility.IsPersistent(AstralRenderScope.Current.settings) && AstralRenderScope.Current.settings.planarReflection, ActiveContrast());
        Check("eskiArenaYok", Object.FindObjectsByType<Iso3DArena>(FindObjectsSortMode.None).Length == 0);
        Shot("a_ilk_oda");

        // 3) Dovuste F8: oda AYNI kalir, yalniz gorunum degisir.
        yield return StartRoom("Room_01.asset", null);
        AstralRoom kept = AstralRoom.Current;
        yield return F8();
        yield return Seconds(1.0);
        Check("dovusteKapandiOdaAyni", kept != null && AstralRoom.Current == kept && !AstralSlice.Active
            && Object.FindObjectsByType<Iso3DArena>(FindObjectsSortMode.None).Length == 1 && !IsoStage.SliceGroundClip.HasValue);
        Shot("b_dovuste_kapali");
        yield return F8();
        yield return Seconds(1.0);
        Check("dovusteAcildiOdaAyni", AstralRoom.Current == kept && AstralSlice.Active && IsoStage.SliceGroundClip.HasValue);

        // 4) Kapaliyken kurulan oda eski prefab; acilinca eski odaya dusuk kontrast, sonraki oda yine Astral.
        yield return F8();
        yield return StartRoom("Room_01.asset", null);
        Check("secimKapaliEskiOda", AstralRoom.Current == null && IsoStage.SliceFocusShift == Vector2.zero);
        yield return F8();
        yield return Seconds(0.8);
        Check("eskiOdadaDusukKontrast", Mathf.Abs(ActiveContrast() - AstralGameplayLook.OldArenaContrast) < 0.01f && AstralRoom.Current == null, ActiveContrast());
        yield return StartRoom("Room_01.asset", null);
        Check("sonrakiOdaAstral", AstralRoom.Current != null && Mathf.Abs(ActiveContrast() - 27f) < 0.01f, ActiveContrast());

        // 5) Butun oda verileri.
        string[] paths = AssetDatabase.FindAssets("t:RoomSO", new[] { Rooms.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath)
            .Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var rows = new List<object>();
        var shotArenas = new HashSet<string>(StringComparer.Ordinal);
        report["odalar"] = rows;
        foreach (string path in paths)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            RoomSO data = AssetDatabase.LoadAssetAtPath<RoomSO>(path);
            GameObject prefab = data.roomPrefab;
            yield return StartRoom(path.Substring(Rooms.Length), null);
            AstralRoom room = AstralRoom.Current;
            RoomLayout layout = room != null ? room.GetComponent<RoomLayout>() : null;
            RoomLayout old = prefab != null ? prefab.GetComponent<RoomLayout>() : null;
            // Paket 5: her oda verisi katalogdaki arenasiyla kurulur; kapi sayisi arenanin kapilaridir.
            bool built = room != null && layout != null && RoomManager.Instance.currentRoomData == data && data.roomPrefab == prefab
                && room.Arena != null && room.Doors.Length == room.Arena.doors.Length && room.Doors.Length >= 1;
            Check("kuruldu:" + name, built, room != null && room.Arena != null ? room.Arena.scene + ", " + room.Doors.Length + " kapi" : "arena yok");
            if (!built) continue;
            bool directions = old.rewardDoors.Length == 0 || room.Doors.Select((d, i) => d.direction == old.rewardDoors[i % old.rewardDoors.Length].direction).All(x => x);
            bool locked = room.Doors.All(d => d.State == RewardDoor.DoorState.Locked);
            float spawnToPlayer = layout.enemySpawnPoints.Min(s => Vector2.Distance(s.position, layout.playerStartPoint.position));
            float spawnToDoor = layout.enemySpawnPoints.Min(s => room.Doors.Min(d => Vector2.Distance(s.position, d.transform.position)));
            bool startInside = Outside(layout.playerStartPoint.position) == 0f && room.Doors.All(d => Outside(d.transform.position) < 0.05f); // kapi kenarin ustunde
            Check("yerlesim:" + name, directions && locked && startInside && spawnToPlayer >= AstralRoom.SpawnClearance && spawnToDoor >= AstralRoom.DoorClearance && layout.enemySpawnPoints.Length >= (old.enemySpawnPoints.Length == 1 ? 1 : 3),
                layout.enemySpawnPoints.Length + " nokta, oyuncuya " + spawnToPlayer.ToString("F2") + ", kapiya " + spawnToDoor.ToString("F2") + ", yon " + directions + ", kilitli " + locked);
            float worst = 0f, worstPlayer = 0f;
            string who = "-";
            var types = new SortedSet<string>(StringComparer.Ordinal);
            // Boss odasi: once boss sahneye gelene kadar dalgalar temizlenir, sonra bossun kendisi izlenir.
            bool wantsBoss = data.waves.Any(w => w.enemyGroups.Any(g => g.enemyType != null && g.enemyType.prefab != null && g.enemyType.prefab.GetComponent<EnemyBoss>() != null));
            if (wantsBoss)
            {
                double limit = EditorApplication.timeSinceStartup + 25.0;
                while (!Living().Any(e => e is EnemyBoss) && EditorApplication.timeSinceStartup < limit)
                {
                    foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
                    yield return Seconds(0.2);
                }
                Check("bossGeldi:" + name, Living().Any(e => e is EnemyBoss));
                yield return Seconds(1.0);
            }
            for (double until = EditorApplication.timeSinceStartup + (wantsBoss ? 16.0 : 5.0); EditorApplication.timeSinceStartup < until;)
            {
                foreach (EnemyBase e in Living())
                {
                    types.Add(e.GetType().Name);
                    float d = Outside(e.transform.position);
                    if (d > worst) { worst = d; who = e.GetType().Name; }
                }
                worstPlayer = Mathf.Max(worstPlayer, Outside(Player().transform.position));
                yield return null;
            }
            rows.Add(name + " | " + string.Join(",", types) + " | disari en cok " + worst.ToString("F2") + " (" + who + "), oyuncu " + worstPlayer.ToString("F2"));
            Check("icerideKaldi:" + name, types.Count > 0 && worst < 0.6f && worstPlayer < 0.6f, worst.ToString("F2") + " " + who + " / oyuncu " + worstPlayer.ToString("F2"));
            // Her arena ailesinden bir goruntu (ilk eslenen odada).
            if (shotArenas.Add(room.Arena.scene)) Shot("c_" + room.Arena.scene + "_" + name);
        }
        Check("butunOdalarDenendi", paths.Length >= 16 && rows.Count == paths.Length, rows.Count + "/" + paths.Length);

        // 5b) Paket 5: etkilesimli nesneler (Yildiz Meydani: asili levhalar, kirilir kristaller, yarik). Savurus testten
        // StrikeAt ile verilir (oyuncu olayi ayni yoldan gecer); levhanin altina bir dusman tutulur.
        yield return StartRoom("Room_01.asset", null);
        yield return Until(() => Living().Count > 0, 10);
        AstralRoom propRoom = AstralRoom.Current;
        AstralArenaProps props = propRoom != null ? propRoom.Props : null;
        Check("etkilesimKuruldu", props != null && props.Count == propRoom.Arena.interactables.Length && props.Count >= 3,
            props != null ? props.Count + " nesne, " + propRoom.Arena.rifts.Length + " yarik" : "yok");
        if (props != null)
        {
            // K34 A: arena nesnesinin hasari oyuncunun tetikledigi cevre hasaridir (kaynak nesne, sahip oyuncu).
            var envProbe = new KillProbe(Player().gameObject);
            int slabVictims = 0, slabOwned = 0, slabFresh = 0;
            for (int k = 0; k < propRoom.Arena.interactables.Length; k++)
            {
                AstralArenaData.Interactable it = propRoom.Arena.interactables[k];
                bool slab = it.kind == AstralArenaData.InteractableKind.HangSlab;
                EnemyBase victim = slab ? Living().FirstOrDefault(e => e.CombatClass == EnemyCombatClass.Normal && !LootBehaviourTracker.IsTouched(e)) : null;
                if (slab && victim == null) victim = Living().FirstOrDefault(e => e.CombatClass == EnemyCombatClass.Normal);
                float before = victim != null ? victim.CurrentHealth : 0f;
                int victimId = ThreatBridge.EntityId(victim);
                bool victimFresh = victim != null && !LootBehaviourTracker.IsTouched(victim);
                int swings = slab ? 1 : Mathf.Max(1, it.hits);
                for (int h = 0; h < swings; h++)
                {
                    props.StrikeAt(it.point + Vector2.left * 1.3f, Vector2.right, 2.2f, 120f);
                    yield return Seconds(0.12);
                }
                for (double until = EditorApplication.timeSinceStartup + 3.0; !props.IsSpent(k) && EditorApplication.timeSinceStartup < until;)
                {
                    if (victim != null && victim.IsAlive)
                    {
                        Rigidbody2D body = victim.GetComponent<Rigidbody2D>();
                        if (body != null) body.position = it.point;
                        victim.transform.position = it.point;
                    }
                    yield return null;
                }
                bool hurt = victim == null || !victim.IsAlive || victim.CurrentHealth < before;
                if (slab && victim != null && hurt)
                {
                    slabVictims++;
                    if (victimFresh) slabFresh++;
                    // Sag kaldiysa ganimet sahipligi yazildi; olduyse cevre oldurmesi olarak bir kez odullendi.
                    yield return KoSettle();
                    if (victim.IsAlive ? LootBehaviourTracker.IsTouched(victim)
                        : envProbe.Indirect(victimId) == 1 && envProbe.Credit(victimId) == KillCreditKind.Environment && envProbe.Kills(victimId) == 0)
                        slabOwned++;
                }
                Check("etkilesim:" + k + ":" + it.kind, props.IsSpent(k) && hurt,
                    "harcandi " + props.IsSpent(k) + (slab ? ", dusman " + (victim != null ? before.ToString("F0") + " -> " + (victim.IsAlive ? victim.CurrentHealth.ToString("F0") : "oldu") : "yok") : ""));
                if (k == 0) Shot("h_levha_dustu");
            }
            Check("k34:levhaOyuncununCevreHasari", slabVictims > 0 && slabFresh > 0 && slabOwned == slabVictims,
                "levha altinda " + slabVictims + " dusman (onceden dokunulmamis " + slabFresh + "), oyuncuya yazilan " + slabOwned);
            if (propRoom.Arena.rifts.Length > 0)
            {
                AstralArenaData.Rift rift = propRoom.Arena.rifts[0];
                yield return Until(() => Living().Any(e => e.CombatClass == EnemyCombatClass.Normal), 10);
                EnemyBase faller = Living().FirstOrDefault(e => e.CombatClass == EnemyCombatClass.Normal);
                int fallerId = ThreatBridge.EntityId(faller);
                int fallsBefore = props.RiftFalls;
                bool lightFell = false, killEvent = false;
                System.Action<EnemyBase> onKilled = e => killEvent |= e == faller;
                EnemyBase.OnAnyEnemyKilled += onKilled;
                if (faller != null)
                {
                    Vector2 edge = AstralArenaData.ToGameplay(rift.center.x - rift.radius - 0.5f, rift.center.y);
                    Rigidbody2D body = faller.GetComponent<Rigidbody2D>();
                    if (body != null) body.position = edge;
                    faller.transform.position = edge;
                    yield return null;
                    // Hafif darbe (denge baskisi yok) dusurmez; agirlik silah verisinin denge baskisindan okunur.
                    EnemyDamagePayload tap = EnemyDamagePayload.FromHealthDamage(1f, Player().gameObject);
                    tap.hitDirection = Vector2.right;
                    tap.isFinisher = true; // eylem bayragi tek basina agir saymaz
                    faller.TakeDamage(tap);
                    yield return Seconds(0.4);
                    lightFell = props.RiftFalls != fallsBefore;
                    if (faller != null && faller.IsAlive)
                    {
                        if (body != null) body.position = edge;
                        faller.transform.position = edge;
                        EnemyDamagePayload push = EnemyDamagePayload.FromHealthDamage(1f, Player().gameObject);
                        push.stabilityDamage = 100000f;
                        push.hasExplicitStabilityDamage = true;
                        push.hitDirection = Vector2.right;
                        faller.TakeDamage(push);
                        yield return Seconds(0.8);
                    }
                }
                EnemyBase.OnAnyEnemyKilled -= onKilled;
                Check("yarigaDustu", faller != null && !lightFell && props.RiftFalls == fallsBefore + 1 && (faller == null || !faller.IsAlive) && killEvent,
                    "hafif darbe dusurdu " + lightFell + ", dusus " + (props.RiftFalls - fallsBefore) + ", canli " + (faller != null && faller.IsAlive) + ", olum olayi " + killEvent);
                // K34 A: oyuncunun darbesiyle yariga dusen dusman oyuncunun cevre oldurmesidir: tam bir odul, Kill olgusu yok.
                yield return KoSettle(() => envProbe.Indirect(fallerId) > 0);
                Check("k34:yarikOyuncuItinceCevreOdulu", faller != null && envProbe.Indirect(fallerId) == 1 && envProbe.Kills(fallerId) == 0
                    && envProbe.Credit(fallerId) == KillCreditKind.Environment && envProbe.Deaths(fallerId) == 1, envProbe.Row(fallerId));
                // Oyuncuya ait olmayan darbe dusurduyse olum sahipsizdir: gecmis temas ya da nesnenin kendisi odul yazdirmaz.
                {
                    Vector2 strayEdge = AstralArenaData.ToGameplay(rift.center.x - rift.radius - 0.5f, rift.center.y);
                    EnemyBase stray = SpawnDummy(strayEdge, "Enemy_Melee");
                    yield return Seconds(0.3);
                    int strayId = ThreatBridge.EntityId(stray), strayFalls = props.RiftFalls;
                    if (stray != null)
                    {
                        Rigidbody2D strayBody = stray.GetComponent<Rigidbody2D>();
                        if (strayBody != null) strayBody.position = strayEdge;
                        stray.transform.position = strayEdge;
                        yield return null;
                        EnemyDamagePayload shove = EnemyDamagePayload.FromHealthDamage(1f, null);
                        shove.stabilityDamage = 100000f;
                        shove.hasExplicitStabilityDamage = true;
                        shove.hitDirection = Vector2.right;
                        stray.TakeDamage(shove);
                        yield return Seconds(0.8);
                    }
                    yield return KoSettle();
                    Check("k34:yarikSahipsizItmeOdulVermez", stray != null && props.RiftFalls == strayFalls + 1 && !stray.IsAlive
                        && envProbe.Indirect(strayId) == 0 && envProbe.Kills(strayId) == 0 && envProbe.Deaths(strayId) == 1,
                        "dusus " + (props.RiftFalls - strayFalls) + ", " + envProbe.Row(strayId));
                }
                Check("k34:cevreOlumuTekOdul", envProbe.MaxIndirect <= 1 && envProbe.DoublePaid == 0,
                    "dusman basina en cok " + envProbe.MaxIndirect + " dolayli odul, cift odenen " + envProbe.DoublePaid);
                envProbe.Dispose();
                var catalog = AssetDatabase.LoadAssetAtPath<AstralArenaCatalog>(AstralArenaCatalog.AssetPath);
                Check("yarikMuafiyet", catalog != null && catalog.rift.normalFalls && catalog.rift.eliteFalls && catalog.rift.eliteTeeterSeconds > 0f
                    && Living().Where(e => e.CombatClass == EnemyCombatClass.Boss || e.CombatClass == EnemyCombatClass.MiniBoss).All(e => !props.CanFall(e)),
                    catalog != null ? "elit " + catalog.rift.eliteFalls + ", tutunma " + catalog.rift.eliteTeeterSeconds + ", esik " + catalog.rift.heavyPressure01 : "katalog yok");
                Shot("i_yarik");

                // Elit tutunmasi: ilk agir darbe dusurmez, elit kenarda tutunur; ikinci vurus gelmezse toparlanip geri itilir;
                // tutunurken gelen hafif ikinci vurus dusurur.
                yield return Until(() => Living().Any(e => e.CombatClass == EnemyCombatClass.Normal), 10);
                EnemyBase elite = Living().FirstOrDefault(e => e.CombatClass == EnemyCombatClass.Normal);
                string eliteGuid = AssetDatabase.FindAssets("t:EliteProfileSO").FirstOrDefault();
                EliteProfileSO eliteProfile = eliteGuid != null ? AssetDatabase.LoadAssetAtPath<EliteProfileSO>(AssetDatabase.GUIDToAssetPath(eliteGuid)) : null;
                if (elite != null && eliteProfile != null) elite.ApplyEliteProfile(eliteProfile);
                bool isElite = elite != null && elite.CombatClass == EnemyCombatClass.Elite;
                float hold = catalog != null ? catalog.rift.eliteTeeterSeconds : 1.1f;
                Vector2 riftAt = AstralArenaData.ToGameplay(rift.center.x, rift.center.y);
                Vector2 eliteEdge = AstralArenaData.ToGameplay(rift.center.x - rift.radius - 0.5f, rift.center.y);
                System.Action<Vector2> place = at =>
                {
                    Rigidbody2D eb = elite.GetComponent<Rigidbody2D>();
                    if (eb != null) eb.position = at;
                    elite.transform.position = at;
                };
                System.Func<EnemyDamagePayload> heavy = () =>
                {
                    EnemyDamagePayload h = EnemyDamagePayload.FromHealthDamage(1f, Player().gameObject);
                    h.stabilityDamage = 100000f;
                    h.hasExplicitStabilityDamage = true;
                    h.hitDirection = Vector2.right;
                    return h;
                };
                int teeterFalls = props.RiftFalls, teeters = props.RiftTeeters, recovers = props.RiftRecoveries;
                bool clung = false, aliveWhileClinging = false, recovered = false, movedAway = false, secondFell = false;
                if (isElite)
                {
                    place(eliteEdge);
                    yield return null;
                    elite.TakeDamage(heavy());
                    yield return Seconds(0.3);
                    clung = props.IsTeetering(elite) && props.RiftTeeters == teeters + 1;
                    aliveWhileClinging = elite != null && elite.IsAlive && props.RiftFalls == teeterFalls;
                    Shot("i2_elit_tutunuyor");
                    // Itme olcusu itmenin hemen arkasinda: tutunma bitene kadar her kare beklenir, toparlanmadan sonraki 0,25 sn
                    // (itme 0,16 sn) icindeki en buyuk yarik uzakligi alinir. Eskiden hold+0,5 sn sonra tek olcu aliniyordu; o
                    // arada elitin kendi yuruyusu sonucu degistirebiliyordu (Hat 3D kosusunda bir kez dustu).
                    for (double until = EditorApplication.timeSinceStartup + hold + 1.0; elite != null && props.IsTeetering(elite)
                         && EditorApplication.timeSinceStartup < until;) yield return null;
                    float pushedMax = 0f;
                    for (double until = EditorApplication.timeSinceStartup + 0.25; elite != null && EditorApplication.timeSinceStartup < until;)
                    {
                        pushedMax = Mathf.Max(pushedMax, Vector2.Distance(elite.transform.position, riftAt));
                        yield return null;
                    }
                    recovered = elite != null && elite.IsAlive && !props.IsTeetering(elite) && props.RiftRecoveries == recovers + 1 && props.RiftFalls == teeterFalls;
                    movedAway = elite != null && pushedMax > Vector2.Distance(eliteEdge, riftAt) + 0.3f;
                    // Hat 3D yarik zekasi: toparlanan elit 1 sn icinde yeniden kenara (tutundugu yerden daha yakina) yurumemeli.
                    float pinEdge = EnemyFieldPoints.HazardEdge(eliteEdge, out _), edgeMin = float.MaxValue;
                    for (double until = EditorApplication.timeSinceStartup + 1.0; elite != null && elite.IsAlive && EditorApplication.timeSinceStartup < until;)
                    {
                        edgeMin = Mathf.Min(edgeMin, EnemyFieldPoints.HazardEdge(elite.transform.position, out _));
                        yield return null;
                    }
                    float playerEdge = EnemyFieldPoints.HazardEdge(Player().transform.position, out _);
                    Check("toparlananElitKenaraDonmez", elite != null && edgeMin > pinEdge,
                        "tutundugu kenar " + pinEdge.ToString("F2") + " m, sonraki 1 sn en yakin " + edgeMin.ToString("F2") + " m, oyuncu kenara "
                        + playerEdge.ToString("F2") + " m, itme sonrasi en uzak " + pushedMax.ToString("F2") + " m");

                    // Ikinci deneme: tutunurken hafif bir vurus (agir degil, yone bakmaz) dusurur.
                    if (elite != null && elite.IsAlive)
                    {
                        place(eliteEdge);
                        yield return null;
                        elite.TakeDamage(heavy());
                        yield return Seconds(0.3);
                        EnemyDamagePayload tap2 = EnemyDamagePayload.FromHealthDamage(1f, Player().gameObject);
                        tap2.hitDirection = Vector2.left;
                        if (elite != null && elite.IsAlive) elite.TakeDamage(tap2);
                        yield return Seconds(0.6);
                        secondFell = (elite == null || !elite.IsAlive) && props.RiftFalls == teeterFalls + 1;
                    }
                }
                Check("elitTutunma", isElite && clung && aliveWhileClinging && recovered && movedAway && secondFell,
                    "elit " + isElite + " (" + (eliteProfile != null ? eliteProfile.name : "profil yok") + "), tutundu " + clung + ", tutunurken canli " + aliveWhileClinging
                    + ", toparlandi " + recovered + ", geri itildi " + movedAway + ", ikinci vurusla dustu " + secondFell);

                // Yarik oyuncuya kati sinirdir: kenarindan iceri dogru Dash atilsa da oyuncu yarigin disinda kalir.
                PlayerController mover = Player().GetComponent<PlayerController>();
                Rigidbody2D prb = Player().GetComponent<Rigidbody2D>();
                Vector2 outside = AstralArenaData.ToGameplay(rift.center.x + rift.radius + 1.4f, rift.center.y);
                foreach (EnemyBase e in Living().Where(e => Vector2.Distance(e.transform.position, outside) < 7f).ToArray()) e.TakeDamage(100000f);
                yield return Seconds(0.6);
                prb.position = outside;
                Player().transform.position = outside;
                yield return Seconds(0.3);
                Vector2 into = (AstralArenaData.ToGameplay(rift.center.x, rift.center.y) - outside).normalized;
                ActionDecision dash = PlayerActionDriver.EnsureFor(mover.gameObject).Request(ActionKind.Dash, into);
                yield return Seconds(0.7);
                Vector3 ps = AstralArenaData.ToScene(prb.position);
                float depth = rift.radius - Vector2.Distance(new Vector2(ps.x, ps.z), rift.center);
                float moved = Vector2.Distance(prb.position, outside);
                Check("yarikOyuncuyuTutar", depth < 0.35f && moved > 0.4f,
                    "dash " + dash.verdict + ", ilerleme " + moved.ToString("F2") + ", yarigin icine " + depth.ToString("F2"));

                // Mermi ve nisan yarigin ustunden gecer; kristal siper ikisini de keser (dusman ve oyuncu mermisi ayni kural).
                Transform riftBlocker = AstralRoom.Current.transform.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.EndsWith("_rift"));
                Transform[] crystalBlockers = AstralRoom.Current.transform.GetComponentsInChildren<Transform>(true).Where(t => t.name.EndsWith("_crystalCover")).ToArray();
                Vector2 a = AstralArenaData.ToGameplay(rift.center.x - rift.radius - 0.6f, rift.center.y);
                Vector2 b = AstralArenaData.ToGameplay(rift.center.x + rift.radius + 0.6f, rift.center.y);
                // Cizgi uzerinde govde kalmasin: oyuncu yarigin uzagina, yakin dusmanlar oldurulur.
                Vector2 riftMid = AstralArenaData.ToGameplay(rift.center.x, rift.center.y);
                prb.position = riftMid + Vector2.down * 7f;
                Player().transform.position = prb.position;
                foreach (EnemyBase e in Living().Where(e => Vector2.Distance(e.transform.position, riftMid) < 8f).ToArray()) e.TakeDamage(100000f);
                yield return Seconds(0.6);
                bool riftOnLine = Physics2D.RaycastAll(a, (b - a).normalized, Vector2.Distance(a, b)).Any(h => h.collider != null && h.collider.transform == riftBlocker);
                Check("yarikMermiGecer", riftBlocker != null && riftBlocker.GetComponent<ProjectilePassThrough>() != null && riftOnLine
                    && EnemyLineOfSightUtility.HasLineOfSight(a, b) && !EnemyLineOfSightUtility.HasSolidLineOfSight(a, b)
                    && crystalBlockers.Length > 0 && crystalBlockers.All(t => t.GetComponent<ProjectilePassThrough>() == null
                        && t.GetComponent<Collider2D>() != null && !t.GetComponent<Collider2D>().isTrigger), // kati: Projectile (Caster, yansitilan) durur
                    "yarik " + (riftBlocker != null) + ", cizgide " + riftOnLine + ", nisan " + EnemyLineOfSightUtility.HasLineOfSight(a, b)
                    + ", yakin dovus gorusu " + EnemyLineOfSightUtility.HasSolidLineOfSight(a, b) + ", kristal engeli " + crystalBlockers.Length);
            }
        }

        // 6) Uc kapi da gercek klavye hareketiyle yurunerek gecilir; muhur ve simge acilir.
        for (int i = 0; i < 3; i++)
        {
            RunManager.Instance.roomsCleared = 0; // uc odalik test akisinda son oda olmasin (kosu biterse kapilar acilmaz)
            yield return StartRoom("Room_01.asset", null);
            AstralRoom room = AstralRoom.Current;
            if (i == 0)
            {
                PlacePlayer(room.DoorPoint(1) + room.DoorInward(1) * 4.5f);
                yield return Seconds(1.2);
                Shot("d_muhur_kapali_genel");
            }
            yield return ClearRoom("kapi" + (i + 1));
            RewardDoor door = room.Doors[i];
            Check("kapiHemenAcildi:" + (i + 1), door.State == RewardDoor.DoorState.Unlocked);
            if (i == 0)
            {
                PlacePlayer(room.DoorPoint(1) + room.DoorInward(1) * 5.7f);
                for (int k = 0; k < 4; k++)
                {
                    yield return Seconds(0.3);
                    Shot("e_muhur_" + k);
                }
            }
            yield return Seconds(2.2);
            AstralSeal seal = room.Seals[i];
            Check("muhurAcildi:" + (i + 1), seal.Opening >= 0.999f && seal.IconShown && door.doorReward != null,
                seal.Opening.ToString("F2") + ", simge " + seal.IconShown + ", odul " + (door.doorReward != null ? door.doorReward.rewardName : "yok"));
            Check("odullerFarkli:" + (i + 1), room.Doors.All(d => d.doorReward != null) && room.Doors.Select(d => d.doorReward).Distinct().Count() >= Mathf.Min(3, room.Doors.Length), room.Doors.Select(d => d.doorReward).Distinct().Count() + "/" + room.Doors.Length);
            PlacePlayer(room.DoorPoint(i) + room.DoorInward(i) * 3.1f);
            yield return Seconds(1.2);
            Shot("f_kapi_" + (i + 1) + "_yakindan");
            AstralSliceInputRig.Pair(Player().gameObject);
            // Kapiya dogru yuru: kapinin ic yonunun tersi; klavye eksenlerine ayrilir.
            Vector2 toward = -room.DoorInward(i);
            if (toward.y > 0.3f) AstralSliceInputRig.Hold(Key.W, true);
            if (toward.y < -0.3f) AstralSliceInputRig.Hold(Key.S, true);
            if (toward.x > 0.3f) AstralSliceInputRig.Hold(Key.D, true);
            if (toward.x < -0.3f) AstralSliceInputRig.Hold(Key.A, true);
            yield return Until(() => door == null || door.State == RewardDoor.DoorState.Used, 6);
            Check("yuruyerekGecildi:" + (i + 1), door == null || door.State == RewardDoor.DoorState.Used,
                Player() != null ? ((Vector2)Player().transform.position).ToString() : "-");
            AstralSliceInputRig.ReleaseAll();
            yield return Until(() => room == null && Look() != null && Look().Open && AstralRoom.Current != null && Player() != null, 15);
            yield return Seconds(1.5);
            Check("sonrakiOdadaAstral:" + (i + 1), room == null && AstralRoom.Current != null);
            Check("oyuncuBaslangicta:" + (i + 1), Player() != null && Outside(Player().transform.position) < 0.1f);
        }

        // 7) Boss sonrasi rota: eski boss odasinda kapi yok; yenisinde kapi acilir ve rota odasina gecilir.
        RoomSO echo = AssetDatabase.LoadAssetAtPath<RoomSO>(Rooms + "Route/Room_BossEcho.asset");
        Check("eskiBossOdasindaKapiYok", echo != null && echo.roomPrefab.GetComponent<RoomLayout>().rewardDoors.Length == 0);
        HeroFormState.SetForm(TempoBladeForm.Demon, false);
        RunManager run = RunManager.Instance;
        run.roomsCleared = run.roomSequence.Count - 1;
        yield return StartRoom("Route/Room_BossEcho.asset", null);
        yield return ClearRoom("boss");
        yield return Seconds(2.5);
        AstralRoom bossRoom = AstralRoom.Current;
        bool unlocked = bossRoom != null && bossRoom.Doors.All(d => d.State == RewardDoor.DoorState.Unlocked);
        Check("bossSonrasiKapiVeRota", unlocked && run.routeStarted, "kapi " + unlocked + ", rota " + run.routeStarted + ", timeScale " + Time.timeScale);
        Shot("g_boss_sonrasi");
        if (unlocked)
        {
            RoomSO expected = RouteFlow.CurrentRoute != null && RouteFlow.CurrentRoute.rooms.Count > 0 ? RouteFlow.CurrentRoute.rooms[0] : null;
            bossRoom.Doors[1].InteractDoor(Player().gameObject);
            yield return Until(() => bossRoom == null && AstralRoom.Current != null && Player() != null, 15);
            yield return Seconds(1.0);
            Check("rotaOdasinaGecildi", expected != null && RoomManager.Instance.currentRoomData == expected,
                RoomManager.Instance.currentRoomData != null ? RoomManager.Instance.currentRoomData.name : "yok");
        }

        // 8) Hub'a donunce savas odasinin izi kalmaz; Hub kendi ortamiyla acilir (paket 4).
        SceneManager.LoadScene("Hub");
        yield return Until(() => Object.FindAnyObjectByType<HubManager>() != null && AstralRoom.Current == null
            && AstralHub.Current != null && AstralHub.Current.Modern, 15);
        yield return Seconds(1.0);
        CheckOpen("hub");
        AstralHub hubNow = AstralHub.Current;
        AstralEnvironment[] envs = Object.FindObjectsByType<AstralEnvironment>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        // Odak kaymasi (oyuncunun biraz alti) savas odalarindaki gibi Hub'da da calisir: iz sayilmaz.
        Check("hubdaOdaIziYok", AstralRoom.Current == null && hubNow != null && hubNow.Modern
            && IsoStage.SliceGroundClip.HasValue && IsoStage.SliceGroundClip.Value == hubNow.Data.groundArea
            && envs.All(e => e.transform.IsChildOf(hubNow.transform)) && AssetContrast() == 27f,
            "oda " + (AstralRoom.Current != null) + ", odak " + IsoStage.SliceFocusShift + ", hub " + (hubNow != null && hubNow.Modern)
            + ", kirpma " + IsoStage.SliceGroundClip + " / " + (hubNow != null && hubNow.Data != null ? hubNow.Data.groundArea.ToString() : "-")
            + ", ortamlar " + string.Join(",", envs.Select(e => e.name + (hubNow != null && e.transform.IsChildOf(hubNow.transform) ? "" : "(disarida)")))
            + ", kontrast " + AssetContrast());
        Check("senaryoBitti", true);
    }

    // ---- Asama 1 (-tbStage1 -tbSaveCopies <klasor>): kayit kopyalari, tek satis yolu, sureli yavaslatma, sabit dusman boyu ----

    private const string Greatsword = SaveMigrations.ReplacementGreatsword;
    private static float measured;

    /// <summary>Kopya kayit oyunun kendi Load yoluyla acilir. Yalniz TempoBlade_AstralTest'e yazilir; rapora deger yazilmaz.</summary>
    private static void SaveCopyChecks(string source, string id)
    {
        SaveManager saves = SaveManager.Instance;
        string dir = (string)typeof(SaveManager).GetProperty("SaveDirectory", Hidden).GetValue(saves);
        if (!IsSafeName(Path.GetFileName(dir))) throw new InvalidOperationException("guvenli olmayan kayit klasoru");
        foreach (string f in Directory.GetFiles(dir, "save*")) File.Delete(f);
        byte[] bytes = File.ReadAllBytes(source);
        string path = Path.Combine(dir, "save.json");
        File.WriteAllBytes(path, bytes);
        SaveData before = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
        before.EnsureProgressionState();
        int version = before.saveVersion;
        bool owned = before.unlockedWeapons.Contains(SaveMigrations.RetiredGreatsword);
        int level = before.GetWeaponLevel(SaveMigrations.RetiredGreatsword), gold = before.totalGold, weapons = before.unlockedWeapons.Count;
        string spec = before.GetWeaponSpecializationChoice(SaveMigrations.RetiredGreatsword);
        WeaponProgressionEntry entry = before.weaponProgressionState.FindEntry(SaveMigrations.RetiredGreatsword);

        saves.Load();
        SaveData after = saves.data;
        string backup = Path.Combine(dir, "save.v" + version + ".bak.json");
        if (version < SaveMigrations.OldestSupportedVersion)
        {
            string[] aside = Directory.GetFiles(dir, "save.eski-v" + version + "-*.json");
            Check("cokEskiKenaraAlindi:" + id, aside.Length == 1 && File.ReadAllBytes(aside[0]).SequenceEqual(bytes)
                && after.saveVersion == SaveMigrations.CurrentVersion && after.totalGold == 0 && after.unlockedWeapons.Count == 1
                && after.pendingNotices.Any(x => x.Contains("açılamıyor")), aside.Length);
            return;
        }
        if (version == SaveMigrations.CurrentVersion)
        {
            // Zaten guncel (ornegin kullanici deneme kopyasinda acti): tasinmaz, yedek alinmaz, icerik ayni kalir.
            Check("guncelKayitDokunulmadi:" + id, after.saveVersion == version && !File.Exists(Path.Combine(dir, "save.v" + version + ".bak.json"))
                && after.unlockedWeapons.Count == weapons && after.totalGold == gold && after.pendingNotices.Count == before.pendingNotices.Count,
                "surum " + after.saveVersion + ", yedek " + File.Exists(Path.Combine(dir, "save.v" + version + ".bak.json")) + ", silah " + (after.unlockedWeapons.Count - weapons)
                + ", altin farki " + (after.totalGold - gold) + ", bildirim " + after.pendingNotices.Count + "/" + before.pendingNotices.Count);
            return;
        }
        Check("kayitSurumu:" + id, version < SaveMigrations.CurrentVersion && after.saveVersion == SaveMigrations.CurrentVersion, "v" + version + " -> v" + after.saveVersion);
        Check("kayitYedegiAyni:" + id, File.Exists(backup) && File.ReadAllBytes(backup).SequenceEqual(bytes));
        Check("sahiplikTasindi:" + id, after.OwnsWeapon(Greatsword) == owned && after.unlockedWeapons.Count == weapons, "sahipti " + owned);
        Check("seviyeVeSecimTasindi:" + id, after.GetWeaponLevel(Greatsword) == level && after.GetWeaponSpecializationChoice(Greatsword) == spec);
        WeaponProgressionEntry moved = after.weaponProgressionState.FindEntry(Greatsword);
        Check("nadirlikVeYeminTasindi:" + id, entry == null || moved != null && (version < 1 || moved.rarity == entry.rarity)
            && moved.oathId == entry.oathId && moved.highestUpgradeLevel >= entry.highestUpgradeLevel && moved.failureCount == entry.failureCount,
            "ilerleme satiri " + (entry != null));
        if (version >= 2) Check("altinAyni:" + id, after.totalGold == gold);
        int told = after.pendingNotices.Count(x => x.Contains("Dikilita"));
        Check("bildirim:" + id, told == (owned ? 1 : 0), told);

        // Diskteki dosya da tasinmis olmali; bildirim metni disinda eski ad kalmamali; ikinci yukleme degistirmemeli.
        SaveData disk = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
        disk.pendingNotices.Clear();
        Check("disktekiKayit:" + id, disk.saveVersion == 3 && !JsonUtility.ToJson(disk).Contains(SaveMigrations.RetiredGreatsword));
        string first = JsonUtility.ToJson(saves.data);
        saves.Load();
        Check("ikinciYuklemeAyni:" + id, JsonUtility.ToJson(saves.data) == first);

        if (version == 2)
        {
            // Silah adi, surum, bildirim ve ozel yuva disinda hicbir alan degismemeli. Ilk yuklemenin butunluk adimlari iki tarafta da kosar.
            SaveData a = JsonUtility.FromJson<SaveData>(System.Text.Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'));
            SaveData b = JsonUtility.FromJson<SaveData>(first);
            a.EnsureProgressionState();
            WeaponProgressionService.SyncLegacyWeaponState(a, false);
            foreach (SaveData x in new[] { a, b }) { x.saveVersion = 0; x.pendingNotices.Clear(); x.shopPurchasedSlots.Clear(); }
            string[] left = JsonUtility.ToJson(a, true).Replace(SaveMigrations.RetiredGreatsword, Greatsword).Split('\n');
            string[] right = JsonUtility.ToJson(b, true).Split('\n');
            int different = left.Length == right.Length ? left.Where((x, i) => x != right[i]).Count() : -1;
            Check("baskaAlanDegismedi:" + id, different == 0, "farkli satir " + different + ", satir " + left.Length + "/" + right.Length);
        }
    }

    /// <summary>
    /// Hub'da tusla kosup gercek hizi olcer (Rigidbody2D); saga ve sola dener, buyugunu alir (duvar). Batch kosusunda
    /// saniyede ~700 kare, 50 fizik adimi var: hiz ancak sonraki fizik adiminda degisir. Once oturmasi beklenir, yoksa onceki
    /// olcumun hizi okunur (s1a ve s1b kosulari).
    /// </summary>
    private static IEnumerator MeasureSpeed(PlayerController mover)
    {
        Rigidbody2D rb = mover.GetComponent<Rigidbody2D>();
        measured = 0f;
        foreach (Key key in new[] { Key.D, Key.A })
        {
            AstralSliceInputRig.Hold(key, true);
            yield return GameSeconds(0.1f);
            float until = Time.time + 0.1f;
            while (Time.time < until)
            {
                yield return null;
                measured = Mathf.Max(measured, rb.linearVelocity.magnitude);
            }
            AstralSliceInputRig.Hold(key, false);
            yield return GameSeconds(0.1f);
        }
    }

    private static IEnumerator GameSeconds(float s)
    {
        float until = Time.time + s;
        while (Time.time < until) yield return null;
    }

    private static IEnumerator Stage1Scenario()
    {
        report["schema"] = "tb.stage1/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        keepAlive = true;

        // 1) Gercek kayitlarin KOPYALARI
        string[] args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, "-tbSaveCopies");
        string copies = at >= 0 && at + 1 < args.Length ? args[at + 1] : "";
        foreach (string rel in new[] { "TempoBlade/save.json", "TempoBlade/save.v0.bak.json", "TempoBlade_Izole/save.json" })
        {
            string source = Path.Combine(copies, rel);
            Check("kopyaVar:" + rel, File.Exists(source));
            if (File.Exists(source)) SaveCopyChecks(source, rel);
        }
        string saveDir = (string)typeof(SaveManager).GetProperty("SaveDirectory", Hidden).GetValue(SaveManager.Instance);
        if (IsSafeName(Path.GetFileName(saveDir)))
            foreach (string f in Directory.GetFiles(saveDir, "save*")) File.Delete(f);
        SaveManager.Instance.Load(); // sonrasi bos test kaydiyla surer
        SaveData data = SaveManager.Instance.data;
        Check("yeniKayitTemiz", data.saveVersion == SaveMigrations.CurrentVersion && data.totalGold == 0 && data.unlockedWeapons.Count == 1);

        // 2) Dukkan: gercek pencere dugmeleri
        SceneManager.LoadScene("Hub");
        yield return Until(() => Find<HubManager>() != null && Object.FindAnyObjectByType<PlayerController>() != null, 15);
        yield return Seconds(1.5);
        Find<HubManager>().OpenShop();
        for (int i = 0; i < 10; i++) yield return null;
        ShopUI shop = Find<ShopUI>();
        string[] Texts(Component root) => root.GetComponentsInChildren<TMPro.TMP_Text>(false).Select(x => x.text).ToArray();
        string[] onScreen = Texts(shop);
        List<ShopOffer> weaponOffers = ShopDayService.GetOffers().Where(o => o.kind == ShopOfferKind.Weapon).ToList();
        // Raf: Dikilitas basta; sayi dukkan verisinden (paket 3'un bes silahi gecici olarak 1 altinla rafta).
        ShopStockSO stockAsset = ShopStockSO.Load();
        int listed = stockAsset != null ? stockAsset.weapons.Count(w => w != null) : -1;
        Check("silahListesi", weaponOffers.Count == listed && listed >= 2 && weaponOffers[0].weaponName == Greatsword && onScreen.Contains(Greatsword)
            && onScreen.Contains("Silah rafı") && !onScreen.Any(x => x.Contains("Test")), string.Join(" | ", weaponOffers.Select(o => o.weaponName)));
        Check("silahBaskaYerdeSatilmiyor", weaponOffers.All(o => o.layer == ShopLayer.Weapon)
            && ShopDayService.GetOffers().Count(o => o.weaponName == Greatsword) == 1);
        shop.PickOffer("w:" + Greatsword);
        yield return null;
        Check("altinYokkenTeraziEgik", !shop.DealButton.interactable && shop.TiltTarget > 3f, shop.TiltTarget);
        shop.DealButton.onClick.Invoke(); // kapali dugme yine de cagrilirsa servis reddeder
        yield return null;
        Check("altinYokkenAlinmaz", !data.OwnsWeapon(Greatsword) && data.totalGold == 0
            && shop.LastMessage == "Yeterli altın yok.", shop.LastMessage);
        SaveManager.Instance.AddGold(300);
        shop.RefreshUI();
        yield return null;
        Check("altinVarkenTeraziDenk", shop.DealButton.interactable && shop.TiltTarget == 0f, shop.TiltTarget);
        shop.DealButton.onClick.Invoke();
        yield return null;
        Check("birKezAlindi", data.unlockedWeapons.Count(x => WeaponKeyResolver.SameWeapon(x, Greatsword)) == 1 && data.totalGold == 50
            && data.persistentResourceWallet.GetAmount(ProgressionResourceType.Gold) == 50, data.totalGold + " | " + shop.LastMessage);
        shop.PickOffer("w:" + Greatsword);
        yield return null;
        Check("alininceDugmeKapali", !shop.DealButton.interactable && Texts(shop).Contains("Sende var"), shop.LastMessage);
        bool again = ShopDayService.TryBuy("w:" + Greatsword, out string refused);
        Check("ikinciKezAlinmaz", !again && data.totalGold == 50, refused);
        Check("diskeYazildi", File.ReadAllText(Path.Combine(saveDir, "save.json")).Contains(Greatsword));
        yield return ShotPanel(shop, "asama1_dukkan");
        shop.CloseShop();
        for (int i = 0; i < 8; i++) yield return null;
        Find<HubManager>().OpenBlacksmith();
        for (int i = 0; i < 10; i++) yield return null;
        string[] smith = Texts(Find<BlacksmithUI>());
        Check("demircideVar", smith.Any(x => x.Contains(Greatsword)), string.Join(" | ", smith.Take(12)));
        yield return ShotPanel(Find<BlacksmithUI>(), "asama1_demirci");
        Find<BlacksmithUI>().CloseBlacksmith();
        for (int i = 0; i < 8; i++) yield return null;

        // 3) Yavaslatma: kaynak yok edilse de suresinde kalkar. Hiz gercek kosuyla olculur.
        PlayerController mover = Object.FindAnyObjectByType<PlayerController>();
        AstralSliceInputRig.Pair(mover.gameObject);
        yield return MeasureSpeed(mover);
        float normal = measured;
        Check("hizOlculdu", normal > 1f, normal);

        TrapArea NewTrap(Vector3 position)
        {
            var go = new GameObject("TestTrap");
            go.transform.position = position;
            TrapArea made = go.AddComponent<TrapArea>();
            made.enabled = false; // Start calismasin; yalniz etki denenir
            made.poisonTicks = 0;
            return made;
        }

        TrapArea trap = NewTrap(mover.transform.position + Vector3.up * 50f);
        trap.slowDuration = 1.5f;
        trap.speedMultiplier = 0.5f;
        trap.StartCoroutine((IEnumerator)typeof(TrapArea).GetMethod("DebuffRoutine", Hidden).Invoke(trap, new object[] { mover, null }));
        yield return null;
        Object.Destroy(trap.gameObject); // oda temizlenince RoomManager'in yaptigi
        float began = Time.time, realBegan = Time.realtimeSinceStartup;
        yield return MeasureSpeed(mover);
        float trapped = measured / normal;
        report["olcumSuresi"] = "oyun " + (Time.time - began).ToString("F2") + " sn, gercek " + (Time.realtimeSinceStartup - realBegan).ToString("F2") + " sn";
        yield return GameSeconds(2f);
        yield return MeasureSpeed(mover);
        float afterTrap = measured / normal;
        Check("tuzakYavaslatir", trapped > 0.4f && trapped < 0.65f, trapped);
        Check("tuzakSilinceHizDoner", Mathf.Abs(afterTrap - 1f) < 0.05f, afterTrap);

        TrapArea left = NewTrap(mover.transform.position + Vector3.left * 2f), right = NewTrap(mover.transform.position + Vector3.right * 2f);
        TrapperTetherLink link = new GameObject("TestTether").AddComponent<TrapperTetherLink>();
        link.Configure(left, right, new EliteTrapperTetherSettings { miniBurstDamage = 0f, slowMultiplier = 0.6f, slowDuration = 1.5f, touchCooldown = 0.4f });
        for (int i = 0; i < 4; i++) yield return null;
        Object.Destroy(link.gameObject);
        yield return MeasureSpeed(mover);
        float tethered = measured / normal;
        yield return GameSeconds(2f);
        yield return MeasureSpeed(mover);
        float afterTether = measured / normal;
        Check("bagYavaslatir", tethered > 0.5f && tethered < 0.75f, tethered);
        Check("bagKopuncaHizDoner", Mathf.Abs(afterTether - 1f) < 0.05f && !mover.HasCleansableEffect, afterTether);
        Object.Destroy(left.gameObject);
        Object.Destroy(right.gameObject);
        AstralSliceInputRig.ReleaseAll();

        // 4) Dikilitas kusanilip kosuya girilir; dusman boyu Tempo ile degismez.
        PlayerCombat hubPlayer = Player();
        if (hubPlayer != null) hubPlayer.EquipWeapon(ShopDayService.FindWeapon(Greatsword));
        Check("kusanildi", hubPlayer != null && WeaponKeyResolver.SameWeapon(data.equippedWeaponName, Greatsword));
        Find<HubManager>().StartRun();
        yield return Until(() => RoomManager.Instance != null && Player() != null, 20);
        yield return Until(() => Object.FindObjectsByType<EnemyBase>(FindObjectsSortMode.None).Length >= 3, 20);
        yield return Seconds(1.0);
        Check("kosudaDikilitas", Player().currentWeapon != null && Player().currentWeapon.weaponName == Greatsword && Player().currentWeapon.damage == 150f,
            Player().currentWeapon != null ? Player().currentWeapon.weaponName : "yok");
        WeaponVisual model = Player().GetComponentInChildren<WeaponVisual>(true);
        Check("silahModeliVar", model != null, model != null ? model.name : "yok");

        EnemyBase[] enemies = Object.FindObjectsByType<EnemyBase>(FindObjectsSortMode.None)
            .Where(e => !(e is EnemyKamikaze) && e.GetComponent<Collider2D>() != null).ToArray(); // Kamikaze patlarken bilerek buyur
        var start = enemies.ToDictionary(e => e, e => (Vector2)e.GetComponent<Collider2D>().bounds.size);
        bool same = enemies.Length > 0, reached = true;
        float worst = 0f;
        foreach (float tempo in new[] { 0f, 50f, 80f, 97f, 0f })
        {
            double until = EditorApplication.timeSinceStartup + 0.8;
            while (EditorApplication.timeSinceStartup < until)
            {
                TempoManager.Instance.SetTempoImmediate(tempo, true);
                yield return null;
            }
            if (tempo > 90f && TempoManager.Instance.CurrentTier != TempoManager.TempoTier.T3) reached = false;
            Physics2D.SyncTransforms();
            foreach (EnemyBase e in enemies)
            {
                if (e == null || e.IsDying) continue;
                Vector2 size = e.GetComponent<Collider2D>().bounds.size;
                worst = Mathf.Max(worst, Mathf.Abs(size.x - start[e].x), Mathf.Abs(size.y - start[e].y));
                Vector3 s = e.transform.localScale;
                if (Mathf.Abs(Mathf.Abs(s.x) - 1f) > 0.001f || Mathf.Abs(s.y - 1f) > 0.001f) same = false;
            }
        }
        Check("dusmanBoyuSabit", same && reached && worst < 0.01f, "dusman " + enemies.Length + ", en buyuk fark " + worst + ", T3 " + reached);
        Check("senaryoBitti", true);
    }

    // ---- Asama 3 (-tbStage3): tehlikeler savunma sisteminde. Patlama Kamikaze kuraliyla; bag Dash ile gecilir, Parry yok, kilicla kesilir ----

    private static readonly Dictionary<string, int> s3Facts = new Dictionary<string, int>();

    private static readonly List<string> s3Log = new List<string>();

    private static void S3OnFact(CombatFact f)
    {
        s3Log.Add(f.kind + (f.IsPrimary ? "" : "*") + "#" + f.threatId + "@" + f.time.ToString("F2") + (f.magnitude != 0f ? "=" + f.magnitude.ToString("F1") : ""));
        if (!f.IsPrimary) return;
        s3Facts.TryGetValue(f.kind.ToString(), out int n);
        s3Facts[f.kind.ToString()] = n + 1;
    }

    private static int S3(string kind) => s3Facts.TryGetValue(kind, out int n) ? n : 0;
    private static int S3Rewards() => S3("Dodge") + S3("Parry") + S3("PerfectParry") + S3("LastMomentDodge") + S3("Clash");

    private static UnstableCoreObject S3Core(Vector2 at, float radius)
    {
        var go = new GameObject("TestCore");
        go.transform.position = at;
        UnstableCoreObject core = go.AddComponent<UnstableCoreObject>();
        core.Configure(new EliteKamikazeUnstableCoreSettings { coreLifetime = 30f, fullExplosionRadius = radius, fullExplosionDamageMultiplier = 1f,
            brokenExplosionRadius = radius * 0.5f }, 10f);
        return core;
    }

    private static void S3Fuse(UnstableCoreObject core, float seconds) =>
        typeof(UnstableCoreObject).GetField("expireTime", Hidden).SetValue(core, Time.time + seconds);

    private static int S3Threat(Component c) => (int)c.GetType().GetField("threatId", Hidden).GetValue(c);

    private static string S3Outcome(int id) => CombatCore.Threats.Get(id) != null ? CombatCore.Threats.Get(id).outcome.ToString() : "kayit yok";

    private static TrapArea S3Trap(Vector2 at)
    {
        var go = new GameObject("TestTrap");
        go.transform.position = at;
        TrapArea made = go.AddComponent<TrapArea>();
        made.enabled = false;
        made.poisonTicks = 0;
        return made;
    }

    private static TrapperTetherLink S3Tether(Vector2 a, Vector2 b, float damage, out TrapArea ta, out TrapArea tb)
    {
        ta = S3Trap(a);
        tb = S3Trap(b);
        TrapperTetherLink link = new GameObject("TestTether").AddComponent<TrapperTetherLink>();
        link.Configure(ta, tb, new EliteTrapperTetherSettings { miniBurstDamage = damage, slowMultiplier = 0.6f, slowDuration = 1.5f, touchCooldown = 0.4f });
        return link;
    }

    private static IEnumerator Stage3Scenario()
    {
        report["schema"] = "tb.stage3/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        Check("kayitKlasoruAyri", IsSafeName(Path.GetFileName((string)typeof(SaveManager).GetProperty("SaveDirectory", Hidden).GetValue(SaveManager.Instance))));
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(1.0);
        CombatCore.AddFactListener(S3OnFact);
        PlayerCombat p = Player();
        PlayerController mover = p.GetComponent<PlayerController>();
        ParrySystem parry = p.GetComponent<ParrySystem>();
        Rigidbody2D rb = p.GetComponent<Rigidbody2D>();
        AstralSliceInputRig.Pair(p.gameObject);
        Vector2 aim = Vector2.right;
        var rows = new List<object>();
        report["denemeler"] = rows;

        var trace = new List<string>();
        IEnumerator Watch(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until)
            {
                trace.Add(CombatCore.Now.ToString("F2") + ":" + rb.position.x.ToString("F2") + "," + rb.position.y.ToString("F2")
                    + (mover.IsDashInvulnerable ? "D" : "") + (Living().Count > 0 ? "E" + Living().Count : "") + (parry != null && parry.IsParryActive ? "P" : "") + "h" + p.currentHealth.ToString("F0"));
                yield return GameSeconds(0.04f);
            }
        }

        int strays = 0;
        IEnumerator Rest()
        {
            AstralSliceInputRig.ReleaseAll();
            float quiet = Time.time + 1.6f; // isabet dokunulmazligi, Dash/Parry beklemesi; sonradan doğan düşman denemeye karışmasın
            while (Time.time < quiet)
            {
                foreach (EnemyBase e in Living()) { strays++; e.TakeDamage(100000f); }
                yield return null;
            }
            p.currentHealth = p.maxHealth;
            rb.linearVelocity = Vector2.zero;
            s3Log.Clear();
            trace.Clear();
        }

        void Row(string name, bool ok, int id, float hpBefore, int rewardsBefore, string extra = "")
        {
            string detail = "sonuc " + S3Outcome(id) + ", can " + hpBefore.ToString("F1") + "->" + p.currentHealth.ToString("F1")
                + ", odul olgusu +" + (S3Rewards() - rewardsBefore) + (extra.Length > 0 ? ", " + extra : "") + " | olgular " + string.Join(" ", s3Log)
                + " | iz " + string.Join(" ", trace);
            rows.Add(name + ": " + detail);
            Check(name, ok, detail);
        }

        // 1) Patlama, savunma yok: hasar.
        yield return Rest();
        Vector2 me = rb.position;
        float hp = p.currentHealth;
        int rw = S3Rewards();
        UnstableCoreObject core = S3Core(me + aim * 0.9f, 1.6f);
        S3Fuse(core, 0.3f);
        yield return null;
        int id = S3Threat(core);
        yield return Until(() => core == null, 3);
        Row("patlamaHasarVerir", id != 0 && S3Outcome(id) == "Hit" && p.currentHealth < hp && S3Rewards() == rw, id, hp, rw);

        // 2) Patlama aninda halkada Parry: sondurur (odul bir kez), hasar yok.
        yield return Rest();
        me = rb.position;
        hp = p.currentHealth;
        rw = S3Rewards();
        core = S3Core(me + aim * 0.9f, 1.6f);
        S3Fuse(core, 0.6f);
        yield return null;
        id = S3Threat(core);
        AstralSliceInputRig.PointAtGameplay(me + aim * 0.9f);
        AstralSliceInputRig.ClickRight();
        yield return Until(() => parry != null && parry.IsParryActive, 1);
        bool parryOpen = parry != null && parry.IsParryActive;
        S3Fuse(core, 0f);
        yield return Until(() => core == null, 2);
        string po = S3Outcome(id);
        Row("patlamaParrySondurur", parryOpen && (po == "Parried" || po == "PerfectParried") && p.currentHealth >= hp
            && S3("Parry") + S3("PerfectParry") > 0 && S3Rewards() == rw + 1, id, hp, rw, "parry acik " + parryOpen);

        // 3) Halkada Dash'e baslayip disari cikma: kacinma (odul bir kez), hasar yok.
        yield return Rest();
        me = rb.position;
        hp = p.currentHealth;
        rw = S3Rewards();
        core = S3Core(me - aim * 0.9f, 1.4f); // govdesi (0,4) oyuncuya degmesin
        S3Fuse(core, 0.7f);
        yield return null;
        id = S3Threat(core);
        AstralSliceInputRig.PointAtGameplay(me + aim * 3f);
        {
            ActionResolver ar = CombatCore.Actions;
            float n = CombatCore.Now;
            trace.Add("[dash " + ar.Evaluate(ActionKind.Dash, n).verdict + ", bekleme " + ar.Cooldowns.Remaining(CooldownLedger.KeyOf(ActionKind.Dash), n).ToString("F2")
                + ", serit " + ar.PhaseOf(ActionKind.Dash, n) + "/" + ar.PhaseOf(ActionKind.Parry, n)
                + ", zaman " + Time.timeScale.ToString("F2") + ", hareket " + mover.canMove + ", kilit " + mover.IsMovementLocked
                + ", girdi " + AstralSliceInputRig.Ready + ", tempo " + (TempoManager.Instance != null ? TempoManager.Instance.tempo.ToString("F0") : "-") + "]");
        }
        // Dash govdeye carpinca durur: sahnenin yeni dogurdugu bir dusman yola dusmesin (yakinda canli dusman kalmayana dek).
        double clearUntil = EditorApplication.timeSinceStartup + 3.0;
        while (EditorApplication.timeSinceStartup < clearUntil && Living().Any(e => Vector2.Distance(e.transform.position, me) < 6f))
        {
            foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
            yield return null;
        }
        System.Action<Vector2> onDash = d => trace.Add("[Dash yonu " + d.x.ToString("F2") + "," + d.y.ToString("F2") + "]");
        mover.OnDodgeStarted += onDash;
        AstralSliceInputRig.Tap(Key.LeftShift);
        Vector2 center = me - aim * 0.9f;
        for (int k = 0; k < 6 && !mover.IsDashInvulnerable; k++) yield return null;
        if (!mover.IsDashInvulnerable)
        {
            // Teshis: tus Dash baslatmadiysa ayni istegi oyunun kendi yolundan dogrudan ver ve sonucunu yaz.
            ActionDecision d = PlayerActionDriver.EnsureFor(mover.gameObject).Request(ActionKind.Dash, aim);
            trace.Add("[tus Dash baslatmadi; dogrudan istek " + d.verdict + "]");
        }
        mover.OnDodgeStarted -= onDash;
        yield return Watch(1.0f);
        float away = Vector2.Distance(rb.position, center);
        Row("patlamaDashIleCikis", S3Outcome(id) == "Dodged" && p.currentHealth >= hp && S3Rewards() == rw + 1 && away > 1.4f, id, hp, rw,
            "merkeze uzaklik " + away.ToString("F2"));

        // 4) Dash'siz disarida olmak: hasar yok ama odul de yok.
        yield return Rest();
        me = rb.position;
        hp = p.currentHealth;
        rw = S3Rewards();
        core = S3Core(me + aim * 0.9f, 1.4f);
        S3Fuse(core, 0.5f);
        yield return null;
        id = S3Threat(core);
        rb.position = me - aim * 3f;
        p.transform.position = rb.position;
        yield return Until(() => core == null, 3);
        Row("patlamaDisaridaOdulsuz", S3Outcome(id) == "Expired" && p.currentHealth >= hp && S3Rewards() == rw, id, hp, rw);

        // 5) Bag temasi: Parry acik olsa da hasar ve yavaslatma.
        yield return Rest();
        me = rb.position;
        hp = p.currentHealth;
        rw = S3Rewards();
        AstralSliceInputRig.PointAtGameplay(me + aim);
        AstralSliceInputRig.ClickRight();
        yield return Until(() => parry != null && parry.IsParryActive, 1);
        parryOpen = parry != null && parry.IsParryActive;
        TrapperTetherLink link = S3Tether(me + Vector2.up * 2f, me + Vector2.down * 2f, 5f, out TrapArea ta, out TrapArea tb);
        int parriesBefore = S3("Parry") + S3("PerfectParry");
        yield return Watch(0.3f);
        Row("bagParryIleKorunmaz", parryOpen && p.currentHealth < hp && mover.HasCleansableEffect && S3("Parry") + S3("PerfectParry") == parriesBefore,
            0, hp, rw, "parry acik " + parryOpen + ", yavas " + mover.HasCleansableEffect);
        Object.Destroy(link.gameObject);
        Object.Destroy(ta.gameObject);
        Object.Destroy(tb.gameObject);
        yield return GameSeconds(1.6f);

        // 6) Bagin icinden Dash ile gecis: kacinma, hasar ve yavaslatma yok.
        yield return Rest();
        me = rb.position;
        hp = p.currentHealth;
        rw = S3Rewards();
        link = S3Tether(me + aim * 1.2f + Vector2.up * 2f, me + aim * 1.2f + Vector2.down * 2f, 5f, out ta, out tb);
        yield return null;
        AstralSliceInputRig.PointAtGameplay(me + aim * 4f);
        AstralSliceInputRig.Tap(Key.LeftShift);
        yield return Watch(0.6f);
        float passed = rb.position.x - (me.x + 1.2f);
        Row("bagDashIleGecilir", passed > 0f && p.currentHealth >= hp && !mover.HasCleansableEffect && S3("Dodge") + S3("LastMomentDodge") > 0 && S3Rewards() == rw + 1,
            0, hp, rw, "bagin otesine " + passed.ToString("F2") + ", yavas " + mover.HasCleansableEffect);
        Object.Destroy(link.gameObject);
        Object.Destroy(ta.gameObject);
        Object.Destroy(tb.gameObject);

        // 7) Kilic savurusu bagi keser; odul yok.
        yield return Rest();
        me = rb.position;
        hp = p.currentHealth;
        rw = S3Rewards();
        float tempo = TempoManager.Instance != null ? TempoManager.Instance.tempo : 0f;
        link = S3Tether(me + aim * 1.0f + Vector2.up * 1.5f, me + aim * 1.0f + Vector2.down * 1.5f, 5f, out ta, out tb);
        TrapperTetherLink watched = link;
        yield return null;
        AstralSliceInputRig.PointAtGameplay(me + aim * 3f);
        AstralSliceInputRig.ClickLeft();
        yield return Until(() => watched == null, 1.5);
        bool cut = watched == null && watched.Cut; // yok edilen bilesenin C# nesnesi okunabilir
        float tempoAfter = TempoManager.Instance != null ? TempoManager.Instance.tempo : 0f;
        Row("bagKilicIleKesilir", cut && p.currentHealth >= hp && S3Rewards() == rw && tempoAfter <= tempo + 0.01f, 0, hp, rw,
            "kesildi " + cut + ", tempo " + tempo.ToString("F1") + "->" + tempoAfter.ToString("F1"));
        if (ta != null) Object.Destroy(ta.gameObject);
        if (tb != null) Object.Destroy(tb.gameObject);

        report["temizlenenDusman"] = strays;
        CombatCore.RemoveFactListener(S3OnFact);
        AstralSliceInputRig.ReleaseAll();
        Check("senaryoBitti", true);
    }

    // ---- Asama 4 (-tbStage4): atolye pencereleri (terazi, kirik hat, beden haritasi) gercek dugme yollariyla ----

    private static IEnumerator Stage4Scenario()
    {
        report["schema"] = "tb.stage4/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || SaveManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        keepAlive = true;
        string saveDir = (string)typeof(SaveManager).GetProperty("SaveDirectory", Hidden).GetValue(SaveManager.Instance);
        Check("kayitKlasoruAyri", IsSafeName(Path.GetFileName(saveDir)), Path.GetFileName(saveDir));
        if (!IsSafeName(Path.GetFileName(saveDir))) yield break;
        foreach (string f in Directory.GetFiles(saveDir, "save*")) File.Delete(f);
        SaveManager.Instance.Load();
        SaveData data = SaveManager.Instance.data;

        SceneManager.LoadScene("Hub");
        yield return Until(() => Find<HubManager>() != null && Object.FindAnyObjectByType<PlayerController>() != null, 15);
        yield return Seconds(1.5);
        SaveManager.Instance.AddGold(2000);
        foreach (string id in new[] { "ham_demir", "kivilcim_celigi", "kizil_cevher", "golge_lifi", "ikiz_oz", "yogun_demir", "yanki_cami", "delici_kristal", "ruh_ipligi" })
            InventoryService.AddPersistent(id, 12, false);
        InventoryService.AddPersistent("tavlama_tasi", 3, false);
        if (!data.OwnsWeapon("Combo Dagger")) data.unlockedWeapons.Add(WeaponIds.Igne);
        SaveManager.Instance.Save();
        string[] Texts(Component root) => root.GetComponentsInChildren<TMPro.TMP_Text>(false).Select(x => x.text).ToArray();

        Debug.Log("[S4] 1) Dukkan"); report["adim"] = "1) Dukkan";
        // 1) Dukkan: sekme yok; tezgahtan alim, heybeden satis ayni terazide.
        Find<HubManager>().OpenShop();
        for (int i = 0; i < 10; i++) yield return null;
        ShopUI shop = Find<ShopUI>();
        string[] shopTexts = Texts(shop);
        Check("dukkanSekmeYok", !shopTexts.Contains("Satın Al") && !shopTexts.Contains("Sat") && shopTexts.Contains("Kesen") && shopTexts.Contains("Tezgâh"),
            string.Join(" | ", shopTexts.Take(14)));
        report["kimlik"] = identityRows = new List<object>();
        IdentityCheck("dukkanAcilis", shop.IdentityBox, WeaponIdentityBox.ViewMode.Single, 1);
        ShopOffer weaponOffer = ShopDayService.GetOffers().FirstOrDefault(o => o.kind == ShopOfferKind.Weapon && ShopDayService.FindWeapon(o.weaponName) != null
            && ShopDayService.FindWeapon(o.weaponName) != Player().currentWeapon);
        Check("dukkandaSilahTeklifi", weaponOffer != null);
        if (weaponOffer != null)
        {
            shop.PickOffer(weaponOffer.slotId);
            yield return Seconds(0.6);
            IdentityCheck("dukkanSilah:" + weaponOffer.weaponName, shop.IdentityBox, WeaponIdentityBox.ViewMode.Compare, 2);
            yield return ShotPanel(shop, "asama4_kimlik_dukkan");
            yield return ShotAside(shop, shop.IdentityBox, "asama4_kimlik_dukkan_yakin");
        }
        ShopOffer basic = ShopDayService.GetOffers().FirstOrDefault(o => o.layer == ShopLayer.Base && o.kind == ShopOfferKind.Item && !o.SoldOut);
        Check("temelStokVar", basic != null);
        if (basic != null)
        {
            int gold0 = data.totalGold, have0 = InventoryService.GetCount(basic.itemId);
            shop.PickOffer(basic.slotId);
            shop.ChangeQuantity(1);
            shop.ChangeQuantity(1);
            yield return Seconds(0.6);
            Check("alimTeraziDenk", shop.DealButton.interactable && shop.TiltTarget == 0f && Texts(shop).Any(x => x.StartsWith("Al  (−" + basic.unitPrice * 3)),
                shop.TiltTarget);
            yield return ShotPanel(shop, "asama4_dukkan_alim");
            shop.DealButton.onClick.Invoke();
            yield return null;
            Check("ucAdetAlindi", InventoryService.GetCount(basic.itemId) == have0 + 3 && data.totalGold == gold0 - basic.unitPrice * 3, shop.LastMessage);
        }
        SellableEntry sellable = ShopDayService.GetSellableItems().FirstOrDefault(e => e.info.itemId == "ham_demir");
        Check("satilacakVar", sellable != null);
        if (sellable != null)
        {
            int gold1 = data.totalGold, have1 = InventoryService.GetCount("ham_demir");
            shop.PickSellable("ham_demir");
            shop.ChangeQuantity(1);
            yield return Seconds(0.6);
            Check("satisDugmesi", shop.DealButton.interactable && Texts(shop).Any(x => x.StartsWith("Sat  (+" + sellable.unitPrice * 2)), shop.LastMessage);
            yield return ShotPanel(shop, "asama4_dukkan_satis");
            yield return ShotPanel(shop, "asama4_dukkan_satis_1610", 1600, 1000);
            shop.DealButton.onClick.Invoke();
            yield return null;
            Check("ikiAdetSatildi", InventoryService.GetCount("ham_demir") == have1 - 2 && data.totalGold == gold1 + sellable.unitPrice * 2, shop.LastMessage);
        }
        ShopOffer dear = ShopDayService.GetOffers().Where(o => !o.SoldOut).OrderByDescending(o => o.unitPrice).FirstOrDefault();
        if (dear != null)
        {
            int keep = data.totalGold;
            data.totalGold = Mathf.Max(0, dear.unitPrice / 3); // eksik altin gorunumu icin gecici
            shop.PickOffer(dear.slotId);
            yield return Seconds(0.8);
            Check("eksikteEgikVeKapali", !shop.DealButton.interactable && shop.TiltTarget > 3f, shop.TiltTarget);
            yield return ShotPanel(shop, "asama4_dukkan_eksik");
            data.totalGold = keep;
        }
        shop.CloseShop();
        for (int i = 0; i < 8; i++) yield return null;

        Debug.Log("[S4] 2) Demirci"); report["adim"] = "2) Demirci";
        // 2) Demirci: tas araligi daraltir; Dov sonucu servis belirler, cizim oynatir.
        Find<HubManager>().OpenBlacksmith();
        for (int i = 0; i < 10; i++) yield return null;
        BlacksmithUI smith = Find<BlacksmithUI>();
        WeaponSO starter = smith.weaponDatabase.weapons.FirstOrDefault(w => w != null && w.weaponName == "Starting Weapon");
        smith.SelectWeapon(starter);
        yield return null;
        float gap0 = smith.GapWidth;
        int stones0 = InventoryService.GetCount("tavlama_tasi");
        smith.ChangeStones(1);
        yield return null;
        Check("tasAraligiDaraltir", gap0 <= 0.5f || smith.GapWidth < gap0 - 1f, gap0 + " -> " + smith.GapWidth);
        yield return ShotPanel(smith, "asama4_demirci");
        yield return Seconds(0.4);
        IdentityCheck("demirciBuyume", smith.IdentityBox, WeaponIdentityBox.ViewMode.Growth, 2);
        Check("demirciCumlesiBuyuyenEkseni", smith.IdentityBox.Sentence.Contains(" büyütür."), smith.IdentityBox.Sentence);
        yield return ShotAside(smith, smith.IdentityBox, "asama4_kimlik_demirci");
        int lvl0 = data.GetWeaponLevel("Starting Weapon");
        int committed = smith.CommittedStones;
        smith.Strike();
        yield return Seconds(1.6);
        bool welded = smith.ResultMessage.Contains("Kaynadı"), broke = smith.ResultMessage.Contains("Tutmadı");
        int lvl1 = data.GetWeaponLevel("Starting Weapon");
        Check("dovuldu", (welded && lvl1 == lvl0 + 1) || (broke && lvl1 <= lvl0), smith.ResultMessage + " | +" + lvl0 + " -> +" + lvl1);
        Check("taslarHarcandi", InventoryService.GetCount("tavlama_tasi") == stones0 - committed, stones0 + " -> " + InventoryService.GetCount("tavlama_tasi"));
        yield return ShotPanel(smith, "asama4_demirci_sonra");
        smith.CloseBlacksmith();
        for (int i = 0; i < 8; i++) yield return null;

        Debug.Log("[S4] 3) Istatistik"); report["adim"] = "3) Istatistik";
        // 3) Istatistik: kilic boyu menzil; rafin hayaleti; kusaninca silah degisir, boy menzil oraninda degisir.
        StatsPanel stats = Find<StatsPanel>();
        Call(stats, "OpenPanel");
        for (int i = 0; i < 6; i++) yield return null;
        PlayerCombat pc = Player();
        float range0 = pc.GetEffectiveRange(), blade0 = stats.BladeLength;
        Check("istatistikAcildi", stats.IsOpen && blade0 > 10f && Texts(stats).Contains("Can"), blade0);
        WeaponSO dagger = stats.weaponDatabase.weapons.FirstOrDefault(w => w != null && w.weaponName == "Combo Dagger");
        stats.ShowGhost(dagger);
        yield return null;
        Check("hayaletVar", stats.Ghost == dagger && Texts(stats).Any(x => x.EndsWith(" kuşan")));
        yield return ShotPanel(stats, "asama4_istatistik_hayalet");
        yield return Seconds(0.4);
        IdentityCheck("istatistikHayalet", stats.IdentityBox, WeaponIdentityBox.ViewMode.Compare, 2);
        Check("istatistikCumlesiHayaletin", stats.IdentityBox.Sentence.Contains(dagger.DisplayName + ":"), stats.IdentityBox.Sentence);
        yield return ShotAside(stats, stats.IdentityBox, "asama4_kimlik_istatistik");
        stats.EquipGhost();
        yield return null;
        float range1 = Player().GetEffectiveRange(), blade1 = stats.BladeLength;
        Check("kusanildi", Player().currentWeapon != null && Player().currentWeapon.weaponName == "Combo Dagger" && stats.Ghost == null,
            Player().currentWeapon != null ? Player().currentWeapon.weaponName : "yok");
        Check("kilicBoyuMenzilOraninda", range0 > 0f && Mathf.Abs(blade1 / blade0 - range1 / range0) < 0.02f, blade0 + "/" + range0 + " -> " + blade1 + "/" + range1);
        yield return ShotPanel(stats, "asama4_istatistik");
        Call(stats, "ClosePanel");
        for (int i = 0; i < 4; i++) yield return null;
        Check("senaryoBitti", true);
    }

    // ---- Asama 8 paket 3 (-tbStage8c): bes yeni silah dukkanda 1 altin; Hub'da I ile secilir, kayitta kalir ----

    private static readonly string[] Stage8cIds =
        { "spear_onden_giden", "katana_son_cinlama", "scythe_kalan_iplik", "warhammer_coken_yildiz", "dualswords_birbirini_arayan" };

    private static IEnumerator Stage8cScenario()
    {
        report["schema"] = "tb.stage8c/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || SaveManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        keepAlive = true;
        string saveDir = (string)typeof(SaveManager).GetProperty("SaveDirectory", Hidden).GetValue(SaveManager.Instance);
        Check("kayitKlasoruAyri", IsSafeName(Path.GetFileName(saveDir)), Path.GetFileName(saveDir));
        if (!IsSafeName(Path.GetFileName(saveDir))) yield break;
        foreach (string f in Directory.GetFiles(saveDir, "save*")) File.Delete(f);
        SaveManager.Instance.Load();

        var weapons = Stage8cIds.Select(id => AssetDatabase.LoadAssetAtPath<WeaponSO>(AssetStudioBridge.WeaponSOFolderV2 + "/Weapon_Gen_" + id + ".asset")).ToList();
        for (int i = 0; i < weapons.Count; i++) Check("silahVerisi:" + Stage8cIds[i], weapons[i] != null);
        if (weapons.Any(w => w == null)) yield break;
        var db = AssetDatabase.LoadAssetAtPath<WeaponDatabase>("Assets/_Project/WeaponDatabase.asset");
        Check("veritabanindaBesi", db != null && weapons.All(w => db.GetWeaponByName(w.weaponName) == w));

        SceneManager.LoadScene("Hub");
        yield return Until(() => Find<HubManager>() != null && Object.FindAnyObjectByType<PlayerController>() != null, 15);
        yield return Seconds(1.5);
        SaveData data = SaveManager.Instance.data;
        SaveManager.Instance.AddGold(10);
        SaveManager.Instance.Save();

        Debug.Log("[S8c] 1) Dukkan"); report["adim"] = "1) Dukkan";
        List<ShopOffer> offers = ShopDayService.GetOffers();
        var rows = new List<object>();
        report["dukkan"] = rows;
        foreach (WeaponSO w in weapons)
        {
            ShopOffer o = offers.FirstOrDefault(x => x.kind == ShopOfferKind.Weapon && x.weaponName == w.weaponName);
            rows.Add(new Dictionary<string, object> { ["silah"] = w.weaponName, ["fiyat"] = o != null ? o.unitPrice : -1, ["tukendi"] = o != null && o.SoldOut });
            Check("dukkanda1Altin:" + w.weaponName, o != null && o.unitPrice == 1 && !o.SoldOut, o != null ? o.unitPrice : -1);
        }
        Find<HubManager>().OpenShop();
        for (int i = 0; i < 10; i++) yield return null;
        ShopUI shop = Find<ShopUI>();
        int gold0 = data.totalGold;
        foreach (WeaponSO w in weapons)
        {
            shop.PickOffer("w:" + w.weaponName);
            yield return Seconds(0.3);
            if (w == weapons[0]) yield return ShotPanel(shop, "asama8c_dukkan");
            shop.DealButton.onClick.Invoke();
            yield return null;
            Check("satinAlindi:" + w.weaponName, data.OwnsWeapon(w.weaponName), shop.LastMessage);
        }
        Check("besAltinGitti", data.totalGold == gold0 - 5, gold0 + " -> " + data.totalGold);
        Check("ikinciKezSatilmaz", ShopDayService.GetOffers().Where(x => x.kind == ShopOfferKind.Weapon && weapons.Any(w => w.weaponName == x.weaponName)).All(x => x.SoldOut));
        shop.CloseShop();
        for (int i = 0; i < 8; i++) yield return null;

        Debug.Log("[S8c] 2) I ile secim"); report["adim"] = "2) I ile secim";
        StatsPanel stats = Find<StatsPanel>();
        AstralSliceInputRig.Tap(TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Stats));
        for (int i = 0; i < 8; i++) yield return null;
        Check("iIleAcildi", stats != null && stats.IsOpen);
        var rack = (List<WeaponSO>)typeof(StatsPanel).GetMethod("RackWeapons", Hidden).Invoke(stats, null);
        Check("raftaBesi", weapons.All(rack.Contains), string.Join(", ", rack.Select(w => w.weaponName)));
        var vfxLib = AssetDatabase.LoadAssetAtPath<AstralVfxLibrarySO>(VfxFactory.LibraryPath);
        var picks = new List<object>();
        report["secimler"] = picks;
        for (int i = 0; i < weapons.Count; i++)
        {
            WeaponSO w = weapons[i];
            stats.ShowGhost(w);
            yield return null;
            stats.EquipGhost();
            for (int k = 0; k < 6; k++) yield return null;
            PlayerCombat pc = Player();
            picks.Add(new Dictionary<string, object>
            {
                ["silah"] = w.weaponName, ["elde"] = pc != null && pc.currentWeapon != null ? pc.currentWeapon.weaponName : null,
                ["kayit"] = data.equippedWeaponName
            });
            Check("kusanildi:" + w.weaponName, pc != null && pc.currentWeapon == w && WeaponKeyResolver.SameWeapon(data.equippedWeaponName, w.weaponName));
            if (i == 0) yield return ShotPanel(stats, "asama8c_raf");
        }
        Call(stats, "ClosePanel");
        for (int i = 0; i < 4; i++) yield return null;

        Debug.Log("[S8c] 3) Kayit"); report["adim"] = "3) Kayit";
        WeaponSO last = weapons[weapons.Count - 1];
        SaveManager.Instance.Load();
        data = SaveManager.Instance.data;
        Check("kayittanSahiplik", weapons.All(w => data.OwnsWeapon(w.weaponName)), string.Join(", ", data.unlockedWeapons));
        Check("kayittanKusanilan", WeaponKeyResolver.SameWeapon(data.equippedWeaponName, last.weaponName), data.equippedWeaponName);
        SceneManager.LoadScene("Hub");
        yield return Until(() => Find<HubManager>() != null && Player() != null, 15);
        yield return Seconds(1.0);
        Check("sahneYenilenceElde", Player() != null && Player().currentWeapon != null && Player().currentWeapon.weaponName == last.weaponName,
            Player() != null && Player().currentWeapon != null ? Player().currentWeapon.weaponName : "yok");

        // 4) Oyunda (F8 burada Gameplay'de acilir; Hub'daki gorunum -tbHub'da denenir): kayittaki silahla baslanir; her silah kendi modelini ve efekt profilini alir.
        Debug.Log("[S8c] 4) Oyunda gorunum"); report["adim"] = "4) Oyunda gorunum";
        SceneManager.LoadScene("Gameplay");
        yield return Until(() => RoomManager.Instance != null && Player() != null, 30);
        yield return Seconds(1.0);
        Check("oyundaKayittakiSilah", Player() != null && Player().currentWeapon != null && Player().currentWeapon.weaponName == last.weaponName,
            Player() != null && Player().currentWeapon != null ? Player().currentWeapon.weaponName : "yok");
        yield return StartRoom("Room_01.asset", null);
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.5);
        yield return F8();
        yield return Seconds(1.0);
        Check("yeniGorunumAcik", Look() != null && Look().Open);
        var views = new List<object>();
        report["gorunumler"] = views;
        for (int i = 0; i < weapons.Count; i++)
        {
            WeaponSO w = weapons[i];
            PlayerCombat pc = Player();
            pc.EquipWeapon(w);
            for (int k = 0; k < 8; k++) yield return null;
            HeroWeaponSocket socket = pc.GetComponentInChildren<HeroWeaponSocket>(true);
            string entryId = socket != null && socket.ActiveEntry != null ? socket.ActiveEntry.weaponId : null;
            AstralVfxDirector director = Object.FindAnyObjectByType<AstralVfxDirector>();
            AstralVfxProfileSO profile = director != null ? director.ActiveProfile : null;
            AstralVfxProfileSO fromLibrary = vfxLib != null ? vfxLib.Resolve(Stage8cIds[i], w.weaponType) : null;
            views.Add(new Dictionary<string, object>
            {
                ["silah"] = w.weaponName, ["gorsel"] = entryId, ["yonetmen"] = director != null,
                ["efekt"] = profile != null ? profile.profileId : null, ["kutuphane"] = fromLibrary != null ? fromLibrary.profileId : null
            });
            Check("kendiGorseli:" + w.weaponName, entryId == Stage8cIds[i], entryId);
            AstralVfxProfileSO used = director != null ? profile : fromLibrary;
            Check("kendiEfektProfili:" + w.weaponName, used != null && used.weaponId == Stage8cIds[i],
                (director != null ? "yonetmen " : "kutuphane ") + (used != null ? used.profileId : "yok"));
        }
        Shot("asama8c_oyunda");
        Check("senaryoBitti", true);
    }

    // ---- Asama 5 (-tbStage5): dort yeni dusman govdesi (Kamikaze, Caster, Dasher, Deadeye) ana oyunda ----

    private static Bounds S5Bounds(AstralCharacterVisual v)
    {
        var b = new Bounds(v.transform.position, Vector3.zero);
        bool any = false;
        foreach (SkinnedMeshRenderer r in v.GetComponentsInChildren<SkinnedMeshRenderer>(false))
        {
            if (!r.enabled) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    private static IEnumerator Stage5Scenario()
    {
        report["schema"] = "tb.stage5/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        keepAlive = true;
        yield return StartRoom("Room_01.asset", null);
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.5);
        yield return F8();
        yield return Seconds(1.0);
        Check("yeniGorunumAcik", Look() != null && Look().Open);

        var rows = new List<object>();
        report["dusmanlar"] = rows;
        string[] prefabs = { "Enemy_Kamikaze", "Enemy_Caster", "Enemy_Dasher", "Enemy_Deadeye" };
        string[] ids = { "enemy_imp", "enemy_warlock", "enemy_skirmisher", "enemy_marksman" };
        var made = new List<EnemyBase>();
        Vector3 p = Player().transform.position;
        for (int i = 0; i < prefabs.Length; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/" + prefabs[i] + ".prefab");
            Check("prefab:" + prefabs[i], prefab != null);
            if (prefab == null) continue;
            GameObject go = Object.Instantiate(prefab, p + new Vector3(-4.5f + i * 3f, 3.2f, 0f), Quaternion.identity);
            made.Add(go.GetComponent<EnemyBase>());
            // Hemen durdurulur: Kamikaze bekleme suresinde oyuncuya ulasip patlayabiliyordu (olcum rastlantisi).
            yield return null;
            go.GetComponent<EnemyBase>()?.Stun(30f);
        }
        yield return Seconds(2.0);
        for (int i = 0; i < made.Count; i++)
        {
            EnemyBase e = made[i];
            if (e != null) e.Stun(30f); // yerinde dursun, saldirmasin
            AstralCharacterVisual v = e != null ? e.GetComponentInChildren<AstralCharacterVisual>(true) : null;
            bool ok = v != null && v.Shown && v.Id == ids[i];
            Bounds b = v != null ? S5Bounds(v) : default;
            rows.Add(prefabs[i] + ": " + (v != null ? v.Id + " gorunur " + v.Shown : "govde yok") + ", boy " + b.size.y.ToString("F2"));
            Check("yeniGovde:" + prefabs[i], ok && b.size.y > 0.5f, v != null ? v.Id : "yok");
        }
        yield return Seconds(1.0);
        Shot("asama5_dortlu");

        // Kamikaze: esit buyume govdeye gecer (fitil uyarisi), aynalama boyu degistirmez.
        EnemyBase imp = made.Count > 0 ? made[0] : null;
        AstralCharacterVisual iv = imp != null ? imp.GetComponentInChildren<AstralCharacterVisual>(true) : null;
        if (iv != null)
        {
            Vector3 baseScale = imp.transform.localScale;
            float h0 = S5Bounds(iv).size.y;
            imp.transform.localScale = new Vector3(-baseScale.x, baseScale.y, baseScale.z);
            for (int k = 0; k < 4; k++) yield return null;
            float hMirror = S5Bounds(iv).size.y;
            imp.transform.localScale = baseScale * 1.5f;
            for (int k = 0; k < 4; k++) yield return null;
            float hGrow = S5Bounds(iv).size.y;
            imp.transform.localScale = baseScale;
            rows.Add("Kamikaze boy: normal " + h0.ToString("F2") + ", aynali " + hMirror.ToString("F2") + ", x1.5 " + hGrow.ToString("F2"));
            Check("aynalamaBoyuDegistirmez", Mathf.Abs(hMirror - h0) < 0.05f * h0, hMirror / h0);
            // Bilgi (denetim degil): Iso3DVisual kok olcegini iptal eder; fitil buyumesi 3B gorunumde hicbir modelde gorunmez.
            report["fitilBuyumesi3B"] = (hGrow / h0).ToString("F2");
        }

        // Saldiri pozlari: sersem kalkar, dusmanlar oyuncuya saldirir; birkac kare alinir.
        foreach (EnemyBase e in made) if (e != null) e.Stun(0f);
        for (int k = 0; k < 3; k++)
        {
            yield return Seconds(1.2);
            Shot("asama5_hareket_" + k);
        }
        foreach (EnemyBase e in made) if (e != null && !e.IsDying) e.TakeDamage(100000f);
        yield return Seconds(1.0);
        Check("senaryoBitti", true);
    }

    // ---- Asama 8 paket 1 (-tbStage8): Dikisci (Trapper), Catlak Can (Resonator), Kilit Yuzlu (WardenLinker) ana oyunda ----

    private static IEnumerator Stage8Scenario()
    {
        report["schema"] = "tb.stage8/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        keepAlive = true;
        yield return StartRoom("Room_01.asset", null);
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.5);
        yield return F8();
        yield return Seconds(1.0);
        Check("yeniGorunumAcik", Look() != null && Look().Open);

        var rows = new List<object>();
        report["dusmanlar"] = rows;
        string[] prefabs = { "Enemy_Trapper", "Enemy_Resonator", "Enemy_WardenLinker" };
        string[] ids = { "enemy_stitcher", "enemy_bell", "enemy_lockface" };
        var made = new List<EnemyBase>();
        Vector3 p = Player().transform.position;
        for (int i = 0; i < prefabs.Length; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/" + prefabs[i] + ".prefab");
            Check("prefab:" + prefabs[i], prefab != null);
            if (prefab == null) continue;
            GameObject go = Object.Instantiate(prefab, p + new Vector3(-3f + i * 3f, 3.2f, 0f), Quaternion.identity);
            made.Add(go.GetComponent<EnemyBase>());
            yield return null;
            go.GetComponent<EnemyBase>()?.Stun(30f);
        }
        yield return Seconds(2.0);
        var lib = CombatAnimationLibrarySO.Instance;
        for (int i = 0; i < made.Count; i++)
        {
            EnemyBase e = made[i];
            if (e != null) e.Stun(30f);
            AstralCharacterVisual v = e != null ? e.GetComponentInChildren<AstralCharacterVisual>(true) : null;
            bool ok = v != null && v.Shown && v.Id == ids[i];
            Bounds b = v != null ? S5Bounds(v) : default;
            rows.Add(prefabs[i] + ": " + (v != null ? v.Id + " gorunur " + v.Shown : "govde yok") + ", boy " + b.size.y.ToString("F2"));
            Check("yeniGovde:" + prefabs[i], ok && b.size.y > 0.5f, v != null ? v.Id : "yok");

            // Kendi V2 seti: dort durus klibi AstralV2'den gelir.
            CombatAnimationSetSO set = e != null && lib != null ? lib.EnemySet(ClashChoreography.EnemyKey(e)) : null;
            int v2 = 0;
            foreach (StanceKind k in new[] { StanceKind.Idle, StanceKind.Walk, StanceKind.Run, StanceKind.Stagger })
            {
                var st = set != null ? set.FindStance(k) : null;
                if (st != null && st.clip != null && AssetDatabase.GetAssetPath(st.clip).Contains("/AstralV2/")) v2++;
            }
            Check("v2Durus:" + prefabs[i], v2 == 4, v2 + "/4");
        }

        // Beceri ve buyu klipleri: EnemyAnimatorDriver.PlayUntelegraphed beceriyi Shot, buyuyu Cast hareketinden bulur;
        // ses patlamasi uyarili saldiri (Spin, sound_burst).
        bool Has(EnemyBase e, AttackMotion m, string id)
        {
            CombatAnimationSetSO set = e != null && lib != null ? lib.EnemySet(ClashChoreography.EnemyKey(e)) : null;
            var a = set != null ? set.FindAttack(m, id, -1) : null;
            return a != null && a.clip != null && AssetDatabase.GetAssetPath(a.clip).Contains("/AstralV2/") && a.clip.name.Contains(e.GetType().Name.Substring(5));
        }
        if (made.Count == 3)
        {
            Check("klip:Trapper_tether", Has(made[0], AttackMotion.Shot, null));
            Check("klip:Resonator_sesPatlamasi", Has(made[1], AttackMotion.Spin, "sound_burst"));
            Check("klip:Resonator_tempoStatik", Has(made[1], AttackMotion.Cast, null));
            Check("klip:Resonator_toplanma", Has(made[1], AttackMotion.Shot, null));
            Check("klip:WardenLinker_bag", Has(made[2], AttackMotion.Shot, null));
        }
        yield return Seconds(1.0);
        Shot("asama8_uclu");

        // Aynalama boyu degistirmez (cubbeli can icin).
        EnemyBase bell = made.Count > 1 ? made[1] : null;
        AstralCharacterVisual bv = bell != null ? bell.GetComponentInChildren<AstralCharacterVisual>(true) : null;
        if (bv != null)
        {
            Vector3 baseScale = bell.transform.localScale;
            float h0 = S5Bounds(bv).size.y;
            bell.transform.localScale = new Vector3(-baseScale.x, baseScale.y, baseScale.z);
            for (int k = 0; k < 4; k++) yield return null;
            float hMirror = S5Bounds(bv).size.y;
            bell.transform.localScale = baseScale;
            Check("aynalamaBoyuDegistirmez", Mathf.Abs(hMirror - h0) < 0.05f * h0, hMirror / h0);
        }

        // Hareket: sersem kalkar, dusmanlar kendi davranisini yapar; birkac kare alinir.
        foreach (EnemyBase e in made) if (e != null) e.Stun(0f);
        for (int k = 0; k < 4; k++)
        {
            yield return Seconds(1.5);
            Shot("asama8_hareket_" + k);
        }
        foreach (EnemyBase e in made) if (e != null && !e.IsDying) e.TakeDamage(100000f);
        yield return Seconds(1.0);
        Check("senaryoBitti", true);
    }

    // ---- Asama 8 paket 2 (-tbStage8b): alti boss (ayni EnemyBoss sinifi, veri adindan kendi govdesi ve klip seti) ----

    private static IEnumerator Stage8bScenario()
    {
        report["schema"] = "tb.stage8b/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        keepAlive = true;
        yield return StartRoom("Room_01.asset", null);
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.5);
        yield return F8();
        yield return Seconds(1.0);
        Check("yeniGorunumAcik", Look() != null && Look().Open);

        var rows = new List<object>();
        report["bosslar"] = rows;
        string[] data = { "Normal/Enemy_Boss", "Route/Enemy_BossEcho", "Route/Enemy_DemonKing", "Route/Enemy_Heroine", "Route/Enemy_ShadowDemon", "Route/Enemy_ShadowHuman" };
        string[] ids = { "boss_greatdemon", "boss_echo", "boss_demonking", "boss_heroine", "boss_mirror_demon", "boss_mirror_human" };
        bool[] casts = { true, true, false, false, false, true };
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Boss.prefab");
        Check("prefab:Enemy_Boss", prefab != null);
        if (prefab == null) yield break;
        var made = new List<EnemyBase>();
        Vector3 p = Player().transform.position;
        for (int i = 0; i < data.Length; i++)
        {
            var so = AssetDatabase.LoadAssetAtPath<EnemySO>("Assets/_Project/ScriptableObjects/Enemies/" + data[i] + ".asset");
            Check("veri:" + data[i], so != null);
            // Oda yoneticisi gibi: veri, ornekten hemen sonra ve ayni karede atanir (RoomManager.SpawnPlan).
            GameObject go = Object.Instantiate(prefab, p + new Vector3(-4.5f + (i % 3) * 4.5f, i < 3 ? 5.6f : 2.4f, 0f), Quaternion.identity);
            EnemyBase eb = go.GetComponent<EnemyBase>();
            if (eb != null && so != null) eb.enemyData = so;
            made.Add(eb);
            yield return null;
            eb?.Stun(30f);
        }
        yield return Seconds(2.5);
        var lib = CombatAnimationLibrarySO.Instance;
        AttackMotion[] motions = { AttackMotion.SlashRightToLeft, AttackMotion.SlashLeftToRight, AttackMotion.Overhead, AttackMotion.Thrust, AttackMotion.Slam };
        var heights = new List<float>();
        for (int i = 0; i < made.Count; i++)
        {
            EnemyBase e = made[i];
            if (e != null) e.Stun(30f);
            string key = e != null && e.enemyData != null ? e.enemyData.name.Substring(6) : "?";
            AstralCharacterVisual v = e != null ? e.GetComponentInChildren<AstralCharacterVisual>(true) : null;
            bool ok = v != null && v.Shown && v.Id == ids[i];
            Bounds b = v != null ? S5Bounds(v) : default;
            heights.Add(b.size.y);
            rows.Add(key + ": " + (v != null ? v.Id + " gorunur " + v.Shown : "govde yok") + ", boy " + b.size.y.ToString("F2"));
            Check("yeniGovde:" + key, ok && b.size.y > 0.5f, v != null ? v.Id : "yok");

            CombatAnimationSetSO set = e != null && lib != null ? lib.EnemySet(ClashChoreography.EnemyKey(e)) : null;
            string own = "/AstralV2/";
            bool Mine(AnimationClip c) => c != null && AssetDatabase.GetAssetPath(c).Contains(own) && c.name.StartsWith("Enemy_" + key + "_", StringComparison.Ordinal);
            int v2 = 0;
            foreach (StanceKind k in new[] { StanceKind.Idle, StanceKind.Walk, StanceKind.Run, StanceKind.Stagger })
            {
                var st = set != null ? set.FindStance(k) : null;
                if (st != null && Mine(st.clip)) v2++;
            }
            Check("v2Durus:" + key, v2 == 4, v2 + "/4");
            // Boss saldiri kimlikleri cok cesitli (combo, echo_chain, riposte...): kimliksiz klip her kimlige uymali.
            var missing = new List<string>();
            foreach (AttackMotion m in casts[i] ? motions.Append(AttackMotion.Cast).ToArray() : motions)
            {
                var a = set != null ? set.FindAttack(m, "boss_herhangi_kimlik", -1) : null;
                if (a == null || !Mine(a.clip)) missing.Add(m.ToString());
            }
            Check("klipler:" + key, missing.Count == 0, missing.Count == 0 ? "tamam" : string.Join(",", missing));
        }
        Check("bosslarFarkli", made.Count == 6 && made.Select(e => e != null ? e.GetComponentInChildren<AstralCharacterVisual>(true) : null)
            .Where(v => v != null).Select(v => v.Id).Distinct().Count() == 6);
        report["boylar"] = string.Join(", ", heights.Select(h => h.ToString("F2")));
        yield return Seconds(1.0);
        Shot("asama8b_altili");

        // Hareket: sersem kalkar, bosslar kendi profillerini oynar; birkac kare alinir.
        foreach (EnemyBase e in made) if (e != null) e.Stun(0f);
        for (int k = 0; k < 4; k++)
        {
            yield return Seconds(1.5);
            Shot("asama8b_hareket_" + k);
        }
        foreach (EnemyBase e in made) if (e != null && !e.IsDying) e.TakeDamage(100000f);
        yield return Seconds(1.5);
        Check("senaryoBitti", true);
    }

    // ---- Asama 6 ilk adim (-tbStage6): menzil uyarilari varsayilan kapali, ayarla acilir; nisan cizgisi temaya uygun ----

    private static IEnumerator Stage6Scenario()
    {
        report["schema"] = "tb.stage6/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        keepAlive = true;
        report["kayitliAyar"] = TempoSettings.ShowAttackRanges; // bilgi: kullanicinin kendi ayari; test yazmaz
        AttackRangeDisplay.Override = false; // varsayilan davranis (kalici ayar okunmaz, yazilmaz)
        yield return StartRoom("Room_01.asset", null);
        yield return F8();
        yield return Seconds(1.0);

        EnemyAttackTelegraph warned = null;
        double until = EditorApplication.timeSinceStartup + 25.0;
        while (warned == null && EditorApplication.timeSinceStartup < until)
        {
            foreach (EnemyBase e in Living())
                if (e.TryGetComponent(out EnemyAttackTelegraph t) && t.TryGetWedge(out _)) { warned = t; break; }
            yield return null;
        }
        Check("uyariYakalandi", warned != null);
        if (warned != null)
        {
            var wedge = (MeshRenderer)typeof(EnemyAttackTelegraph).GetField("wedgeRenderer", Hidden).GetValue(warned);
            var marker = (SpriteRenderer)typeof(EnemyAttackTelegraph).GetField("markerRenderer", Hidden).GetValue(warned);
            Check("menzilVarsayilanGizli", wedge != null && !wedge.enabled && warned.TryGetWedge(out _), wedge != null ? wedge.enabled.ToString() : "yok");
            Check("basUstuUyariKalir", marker != null && marker.enabled);
            Shot("asama6_menzil_kapali");
            AttackRangeDisplay.Override = true;
            yield return null;
            yield return null;
            // Yeni gorunumde eski yay bilerek kapanir, yerine dilim konisi cizilir (SliceTelegraphs): ikisi de 'gorunur' sayilir.
            bool shown = !(warned != null && warned.TryGetWedge(out _)) || (AttackRangeDisplay.VisibleFor(warned) && (AstralSlice.Active || wedge.enabled));
            Check("ayarlaAcilir", shown);
            Shot("asama6_menzil_acik");
            AttackRangeDisplay.Override = false;
        }
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.5);

        // Nisan cizgisi: Yatay Goz'un cizgisi kalir, rengi temaya uygun (kizil degil).
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Deadeye.prefab");
        GameObject dead = Object.Instantiate(prefab, Player().transform.position + new Vector3(5f, 2f, 0f), Quaternion.identity);
        LineRenderer line = null;
        until = EditorApplication.timeSinceStartup + 25.0;
        while (line == null && EditorApplication.timeSinceStartup < until)
        {
            EnemyAimTelegraph aim = dead != null ? dead.GetComponent<EnemyAimTelegraph>() : null;
            LineRenderer l = aim != null ? aim.GetComponentInChildren<LineRenderer>(true) : null;
            if (l != null && l.enabled) line = l;
            yield return null;
        }
        Check("nisanCizgisiVar", line != null);
        if (line != null)
        {
            Color c = line.startColor;
            Check("nisanCizgisiTemaRengi", c.b > 0.9f && c.r < 0.9f && c.g > 0.5f, c.ToString());
            Shot("asama6_nisan_cizgisi");
        }
        if (dead != null) dead.GetComponent<EnemyBase>().TakeDamage(100000f);
        AttackRangeDisplay.Override = null;
        yield return Seconds(0.5);
        Check("senaryoBitti", true);
    }

    // ---- Asama 6 Onsezi prototipi (-tbOnsezi): hayalet kademeye bagli, arkaya gecen Dash, can, kapatma ----

    private static IEnumerator HoldTempo(float tempo, double seconds)
    {
        double until = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < until)
        {
            TempoManager.Instance.SetTempoImmediate(tempo, true);
            yield return null;
        }
    }

    private static IEnumerator OnseziScenario()
    {
        report["schema"] = "tb.onsezi/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        keepAlive = true;
        AttackRangeDisplay.Override = false;
        OnseziSystem.Override = true;
        yield return StartRoom("Room_01.asset", null);
        yield return F8();
        yield return Seconds(0.5);

        // 1) T0: uyari var ama hayalet yok.
        int t0Warn = 0, t0Revealed = 0;
        double t0Start = EditorApplication.timeSinceStartup, until = t0Start + 20.0;
        while (EditorApplication.timeSinceStartup < until && !(t0Warn > 30 && EditorApplication.timeSinceStartup > t0Start + 4.0))
        {
            TempoManager.Instance.SetTempoImmediate(0f, true);
            foreach (EnemyBase e in Living()) if (e.TryGetComponent(out EnemyAttackTelegraph t) && t.HasWedge) t0Warn++;
            t0Revealed += OnseziSystem.RevealedCount;
            yield return null;
        }
        Check("t0HayaletYok", t0Warn > 0 && t0Revealed == 0, t0Warn + " uyari karesi, " + t0Revealed + " hayalet");

        // 2) T3: vurustan once hayalet ve mor iz.
        EnemyAttackTelegraph seen = null;
        int ghostsAtSeen = 0;
        bool drawnAtSeen = false;
        until = EditorApplication.timeSinceStartup + 15.0;
        while (seen == null && EditorApplication.timeSinceStartup < until)
        {
            TempoManager.Instance.SetTempoImmediate(97f, true);
            foreach (EnemyBase e in Living())
                if (e.TryGetComponent(out EnemyAttackTelegraph t) && OnseziSystem.Reveals(t)) { seen = t; ghostsAtSeen = OnseziSystem.GhostCount; drawnAtSeen = OnseziSystem.GhostsDrawn; break; }
            yield return null; // mor iz bir sonraki karede cizilir
        }
        // Sayim bulundugu karede: bir kare sonra darbe inip hayalet kapanmis olabilir (olcum yarisi).
        Check("t3Hayalet", seen != null && ghostsAtSeen > 0, ghostsAtSeen);
        Check("t3HayaletCiziliyor", drawnAtSeen, "gorsel " + OnseziSystem.GhostObjects);
        Check("hayaletBelirinceYavaslar", GameFeel.HitStopMultiplier <= 0f || OnseziSystem.Glimpses > 0, OnseziSystem.Glimpses);
        Check("darbePozu", OnseziSystem.ImpactPoses > 0 && OnseziSystem.LastPoseShift > 0.02f,
            "poz " + OnseziSystem.ImpactPoses + ", kayma " + OnseziSystem.LastPoseShift.ToString("F3") + " m");
        if (seen != null)
        {
            var wedge = (MeshRenderer)typeof(EnemyAttackTelegraph).GetField("wedgeRenderer", Hidden).GetValue(seen);
            bool cone = AstralSlice.Active ? seen.TryGetWedge(out EnemyAttackTelegraph.WedgeState ws) && ws.color.b > ws.color.r : wedge != null && wedge.enabled;
            Check("t3VurusIziMor", cone, AstralSlice.Active ? "dilim konisi" : "eski yay");
            report["hayaletPenceresi"] = seen.SecondsUntilHit.ToString("F2") + " sn kala";
            Shot("onsezi_hayalet");
        }

        // 3) Hayaletin izinden dusmana Dash: dusmanin arkasina gecer, can gelir (bir kez).
        keepAlive = false;
        PlayerCombat pc = Player();
        PlayerController mover = pc.GetComponent<PlayerController>();
        AstralSliceInputRig.Pair(pc.gameObject);
        bool behind = false;
        string detail = "denenmedi";
        int tries = 0;
        until = EditorApplication.timeSinceStartup + 40.0;
        while (!behind && EditorApplication.timeSinceStartup < until && tries < 6)
        {
            TempoManager.Instance.SetTempoImmediate(97f, true);
            pc.currentHealth = Mathf.Max(pc.currentHealth, pc.maxHealth - 30f);
            EnemyAttackTelegraph target = null;
            foreach (EnemyBase e in Living())
            {
                if (!e.TryGetComponent(out EnemyAttackTelegraph t) || !OnseziSystem.Reveals(t)) continue;
                Vector2 toPlayer = (Vector2)pc.transform.position - (Vector2)e.transform.position;
                if (toPlayer.magnitude <= t.WedgeReach && Vector2.Angle(toPlayer, t.WedgeDirection) <= t.WedgeArc * 0.5f) { target = t; break; }
            }
            if (target == null)
            {
                pc.currentHealth = pc.maxHealth - 30f;
                yield return null;
                continue;
            }
            tries++;
            pc.currentHealth = pc.maxHealth - 30f; // dolu canda iyilesme olculemez
            float hp = pc.currentHealth;
            int dashes = OnseziSystem.PhaseDashes;
            Vector2 enemyAt = target.transform.position, attackDir = target.WedgeDirection.normalized;
            AstralSliceInputRig.PointAtGameplay(enemyAt);
            yield return null;
            AstralSliceInputRig.Tap(Key.LeftShift);
            yield return Seconds(0.6);
            Vector2 rel = (Vector2)pc.transform.position - enemyAt;
            behind = OnseziSystem.PhaseDashes > dashes && Vector2.Dot(rel, attackDir) < 0f;
            detail = "dash " + (OnseziSystem.PhaseDashes - dashes) + ", konum " + Vector2.Dot(rel, attackDir).ToString("F2")
                     + ", can " + hp.ToString("F0") + "->" + pc.currentHealth.ToString("F0");
            if (behind) Shot("onsezi_arkada");
            yield return Seconds(1.0);
        }
        Check("dashArkayaGecer", behind, detail);
        Check("okumakCanVerir", OnseziSystem.Healed > 0f, OnseziSystem.Healed);

        // 3b) Saldiri okumasi: hayaleti gorunen dusmana vurmak saldirisini keser (zirh kurallariyla) ve okuma sayilir.
        int reads0 = OnseziSystem.Reads, cuts0 = OnseziSystem.Interrupts;
        until = EditorApplication.timeSinceStartup + 40.0;
        while (OnseziSystem.Interrupts == cuts0 && EditorApplication.timeSinceStartup < until)
        {
            TempoManager.Instance.SetTempoImmediate(97f, true);
            pc.currentHealth = pc.maxHealth;
            EnemyBase prey = Living().FirstOrDefault(e => e.TryGetComponent(out EnemyAttackTelegraph t) && OnseziSystem.Reveals(t)
                && Vector2.Distance(e.transform.position, pc.transform.position) < 2.2f);
            if (prey == null) { yield return null; continue; }
            AstralSliceInputRig.PointAtGameplay(prey.transform.position);
            yield return null;
            AstralSliceInputRig.ClickLeft();
            yield return Seconds(0.5);
        }
        Check("saldiriOkumasiKeser", OnseziSystem.Interrupts > cuts0 && OnseziSystem.Reads > reads0,
            "kesme " + (OnseziSystem.Interrupts - cuts0) + ", okuma " + (OnseziSystem.Reads - reads0));

        // 3c) Parry okumasi: hayaleti gorunen saldiriyi Parry'lemek okuma sayilir.
        int def0 = OnseziSystem.DefenseReads;
        int assist0 = OnseziSystem.ParryAssists;
        until = EditorApplication.timeSinceStartup + 50.0;
        while (OnseziSystem.DefenseReads == def0 && EditorApplication.timeSinceStartup < until)
        {
            TempoManager.Instance.SetTempoImmediate(97f, true);
            pc.currentHealth = pc.maxHealth;
            EnemyAttackTelegraph soon = null;
            foreach (EnemyBase e in Living())
                if (e.TryGetComponent(out EnemyAttackTelegraph t) && OnseziSystem.Reveals(t) && t.SecondsUntilHit < 0.12f
                    && Vector2.Distance(e.transform.position, pc.transform.position) <= t.WedgeReach + 0.3f) { soon = t; break; }
            if (soon == null) { yield return null; continue; }
            AstralSliceInputRig.PointAtGameplay(soon.transform.position);
            AstralSliceInputRig.ClickRight();
            yield return Seconds(0.6);
        }
        Check("parryOkumasi", OnseziSystem.DefenseReads > def0, OnseziSystem.DefenseReads - def0);
        Check("parryPenceresiGenisler", OnseziSystem.ParryAssists > assist0, OnseziSystem.ParryAssists - assist0);
        report["okumalar"] = "toplam " + OnseziSystem.Reads + ", kesme " + OnseziSystem.Interrupts + ", savunma " + OnseziSystem.DefenseReads + ", Dash " + OnseziSystem.PhaseDashes + ", can " + OnseziSystem.Healed.ToString("F0");

        // 3c2) T3 Kehanet: zincir hayaleti ve muhur (nisan donar).
        Check("kehanetZincirHayaleti", OnseziSystem.ChainGhosts > 0, OnseziSystem.ChainGhosts);
        int seals0 = OnseziSystem.Seals;
        float turned = -1f;
        bool hintSeen = false;
        float sealTempo = -1f;
        int sealTier = -1;
        until = EditorApplication.timeSinceStartup + 40.0;
        while (turned < 0f && EditorApplication.timeSinceStartup < until)
        {
            TempoManager.Instance.SetTempoImmediate(97f, true);
            pc.currentHealth = pc.maxHealth;
            EnemyAttackTelegraph cand = null;
            foreach (EnemyBase e in Living())
                if (e is EnemyBrain && e.TryGetComponent(out EnemyAttackTelegraph t) && OnseziSystem.Reveals(t) && t.SecondsUntilHit > 0.3f) { cand = t; break; }
            if (cand == null) { yield return null; continue; }
            Vector2 enemyAt = cand.transform.position;
            AstralSliceInputRig.PointAtGameplay(enemyAt);
            TempoManager.Instance.SetTempoImmediate(93f, true); // T3 sinirinda: muhur bedeli T2'ye dusurur
            yield return null;
            hintSeen |= OnseziSystem.HintTarget != null;
            AstralSliceInputRig.Tap(Key.E);
            for (int k = 0; k < 4 && OnseziSystem.Seals == seals0; k++) yield return null;
            if (OnseziSystem.Seals == seals0 || OnseziSystem.LastSealed == null || !OnseziSystem.LastSealed.IsSealed) { yield return Seconds(0.5); continue; }
            sealTempo = TempoManager.Instance.tempo;
            sealTier = (int)TempoManager.Instance.CurrentTier;
            Vector2 before = cand.WedgeDirection;
            // Oyuncu dusmanin cevresinde 90 derece yer degistirir: muhurlu hamle izlemez.
            Vector2 rel = (Vector2)pc.transform.position - enemyAt;
            Vector2 side = new Vector2(-rel.y, rel.x);
            pc.GetComponent<Rigidbody2D>().position = enemyAt + side;
            pc.transform.position = enemyAt + side;
            for (int k = 0; k < 8; k++) yield return null;
            turned = cand.HasWedge ? Vector2.Angle(before, cand.WedgeDirection) : 0f;
            Shot("onsezi_muhur");
        }
        Check("muhurIpucu", hintSeen, OnseziHintView.LastText ?? "(cizim yok)");
        Check("muhurTempoHarcar", sealTempo >= 0f && sealTempo <= 93f - OnseziSystem.SealTempoCost + 0.5f && sealTier == 2,
            "Tempo " + sealTempo.ToString("F1") + ", kademe T" + sealTier);
        Check("muhurNisaniDondurur", OnseziSystem.Seals > seals0 && turned >= 0f && turned < 3f, "muhur " + (OnseziSystem.Seals - seals0) + ", donus " + turned.ToString("F1"));

        // 3e) Menzilli hayalet: atisin mermisi once ucar; savurusla onceden saptirma; atis yolunda Dash aticiya uzar.
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.4);
        var shooters = new List<EnemyBrain>();
        foreach (string pf in new[] { "Enemy_Deadeye", "Enemy_Caster" })
        {
            var sp = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/" + pf + ".prefab");
            if (sp == null) continue;
            Vector3 at = pc.transform.position + (pf == "Enemy_Deadeye" ? new Vector3(6f, 0.5f, 0f) : new Vector3(-6f, 0.5f, 0f));
            shooters.Add(Object.Instantiate(sp, at, Quaternion.identity).GetComponent<EnemyBrain>());
        }
        Check("aticilarGeldi", shooters.Count == 2 && shooters.All(x => x != null), shooters.Count);
        float ahead = 0f;
        int shotGhosts0 = OnseziSystem.ShotGhosts;
        until = EditorApplication.timeSinceStartup + 25.0;
        while (ahead < 0.8f && EditorApplication.timeSinceStartup < until)
        {
            TempoManager.Instance.SetTempoImmediate(97f, true);
            pc.currentHealth = pc.maxHealth;
            foreach (EnemyBrain b in shooters)
                if (b != null && OnseziSystem.TryGetShotGhost(b, out Vector2 gp))
                    ahead = Mathf.Max(ahead, Vector2.Distance(gp, b.transform.position));
            yield return null;
        }
        Check("menzilliHayalet", OnseziSystem.ShotGhosts > shotGhosts0 && ahead >= 0.8f, "hayalet " + (OnseziSystem.ShotGhosts - shotGhosts0) + ", namludan " + ahead.ToString("F1") + " m");
        if (ahead >= 0.8f) Shot("onsezi_mermi");

        // Onceden saptirma: hayalet mermi oyuncuya yaklasinca ona savrulur; gercek mermi aticiya geri doner.
        int marks0 = OnseziSystem.PreDeflectMarks, defl0 = OnseziSystem.PreDeflects;
        until = EditorApplication.timeSinceStartup + 40.0;
        while (OnseziSystem.PreDeflects == defl0 && EditorApplication.timeSinceStartup < until)
        {
            TempoManager.Instance.SetTempoImmediate(97f, true);
            pc.currentHealth = pc.maxHealth;
            Vector2 target = default;
            bool near = false;
            foreach (EnemyBrain b in shooters)
                if (b != null && OnseziSystem.TryGetShotGhost(b, out Vector2 gp) && Vector2.Distance(gp, pc.transform.position) < 2.0f) { target = gp; near = true; break; }
            if (!near) { yield return null; continue; }
            AstralSliceInputRig.PointAtGameplay(target);
            yield return null;
            AstralSliceInputRig.ClickLeft();
            yield return Seconds(1.0);
        }
        Check("oncedenSaptirma", OnseziSystem.PreDeflectMarks > marks0 && OnseziSystem.PreDeflects > defl0,
            "isaret " + (OnseziSystem.PreDeflectMarks - marks0) + ", geri donen " + (OnseziSystem.PreDeflects - defl0));

        // Atis yolu: yolun uzerindeyken aticiya Dash, normal Dash'ten uzun gider ve aticinin dibinde biter.
        int rides0 = OnseziSystem.Rides;
        string rideDetail = "denenmedi";
        bool rode = false;
        until = EditorApplication.timeSinceStartup + 40.0;
        while (!rode && EditorApplication.timeSinceStartup < until)
        {
            TempoManager.Instance.SetTempoImmediate(97f, true);
            pc.currentHealth = pc.maxHealth;
            EnemyBrain b = shooters.FirstOrDefault(x => x != null && OnseziSystem.Foresees(x)
                && Vector2.Distance(x.transform.position, pc.transform.position) > 3.5f);
            if (b == null) { yield return null; continue; }
            Vector2 start = pc.transform.position;
            AstralSliceInputRig.PointAtGameplay(b.transform.position);
            yield return null;
            AstralSliceInputRig.Tap(Key.LeftShift);
            yield return Seconds(0.6);
            float moved = Vector2.Distance(start, pc.transform.position);
            float gap = Vector2.Distance(pc.transform.position, b.transform.position);
            rode = OnseziSystem.Rides > rides0 && moved > mover.DashLength + 0.5f && gap < 2.2f;
            rideDetail = "yol " + (OnseziSystem.Rides - rides0) + ", gidilen " + moved.ToString("F1") + " m (normal " + mover.DashLength.ToString("F1") + "), aticiya " + gap.ToString("F1") + " m";
            if (rode) Shot("onsezi_yol");
            yield return Seconds(1.0);
        }
        Check("atisYoluDash", rode, rideDetail);
        report["menzilli"] = "okuma " + OnseziSystem.ShotReads + ", yol " + OnseziSystem.Rides + ", saptirma " + OnseziSystem.PreDeflects;

        // 3f) Alan hayaleti: krater, kendi hayaletin, gedik (savurus), merkez (Dash) ve dalga. Kamikaze fitili.
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.4);
        var kamiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Kamikaze.prefab");
        System.Func<EnemyBase> spawnKami = () => kamiPrefab == null ? null
            : Object.Instantiate(kamiPrefab, pc.transform.position + new Vector3(3f, 1f, 0f), Quaternion.identity).GetComponent<EnemyBase>();
        bool craterSeen = false, selfSeen = false;
        int craters0 = OnseziSystem.Craters;
        EnemyBase kami = spawnKami();
        until = EditorApplication.timeSinceStartup + 25.0;
        while (!(craterSeen && selfSeen) && EditorApplication.timeSinceStartup < until)
        {
            TempoManager.Instance.SetTempoImmediate(97f, true);
            pc.currentHealth = pc.maxHealth;
            if (kami == null || kami.IsDying) { yield return Seconds(0.3); kami = spawnKami(); }
            craterSeen |= OnseziSystem.CraterCount > 0;
            if (OnseziSystem.SelfGhostShown && !selfSeen) { selfSeen = true; Shot("onsezi_krater"); }
            yield return null;
        }
        Check("kraterGorunur", craterSeen && OnseziSystem.Craters > craters0, OnseziSystem.Craters - craters0);
        Check("kendiHayaletin", selfSeen, OnseziSystem.SelfGhosts);

        // Gedik: darbe inmeden ~0,15 sn once kraterin icinden savur; darbe islemez.
        int gedik0 = OnseziSystem.Cuts;
        string cutDetail = "denenmedi";
        int cutTries = 0;
        until = EditorApplication.timeSinceStartup + 60.0;
        while (OnseziSystem.Cuts == gedik0 && EditorApplication.timeSinceStartup < until && cutTries < 6)
        {
            TempoManager.Instance.SetTempoImmediate(97f, true);
            pc.currentHealth = pc.maxHealth;
            if (kami == null || kami.IsDying) { yield return Seconds(0.3); kami = spawnKami(); continue; }
            ThreatRecord rec = kami.CurrentThreatId != 0 ? CombatCore.Threats.Get(kami.CurrentThreatId) : null;
            if (rec == null || !rec.IsOpen || !rec.areaCircle || OnseziSystem.CraterCount == 0
                || Vector2.Distance(pc.transform.position, new Vector2(rec.areaCenterX, rec.areaCenterY)) > rec.areaRadius * 0.8f
                || rec.hitAt - Time.time > 0.16f) { yield return null; continue; }
            cutTries++;
            float hp = pc.currentHealth;
            AstralSliceInputRig.PointAtGameplay(new Vector2(rec.areaCenterX, rec.areaCenterY));
            AstralSliceInputRig.ClickLeft();
            yield return Seconds(0.6);
            cutDetail = "deneme " + cutTries + ", gedik " + (OnseziSystem.Cuts - gedik0) + ", can " + hp.ToString("F0") + "->" + pc.currentHealth.ToString("F0");
            if (OnseziSystem.Cuts > gedik0) Shot("onsezi_gedik");
        }
        Check("gedikDarbeyiKeser", OnseziSystem.Cuts > gedik0 && pc.currentHealth >= pc.maxHealth - 0.5f, cutDetail);

        // Merkez: darbeye az kala merkeze 0,4 m ve merkeze dogru Dash (govde durdurur); hasar yok, sonraki savurus dalga.
        int center0 = OnseziSystem.CenterRides, waves0 = OnseziSystem.Waves;
        string centerDetail = "denenmedi";
        int centerTries = 0;
        until = EditorApplication.timeSinceStartup + 60.0;
        while (OnseziSystem.CenterRides == center0 && EditorApplication.timeSinceStartup < until && centerTries < 6)
        {
            TempoManager.Instance.SetTempoImmediate(97f, true);
            pc.currentHealth = pc.maxHealth;
            if (kami == null || kami.IsDying) { yield return Seconds(0.3); kami = spawnKami(); continue; }
            ThreatRecord rec = kami.CurrentThreatId != 0 ? CombatCore.Threats.Get(kami.CurrentThreatId) : null;
            if (rec == null || !rec.IsOpen || !rec.areaCircle || OnseziSystem.CraterCount == 0 || rec.hitAt - Time.time > 0.3f) { yield return null; continue; }
            centerTries++;
            Vector2 c = new Vector2(rec.areaCenterX, rec.areaCenterY);
            Vector2 at = c + new Vector2(-0.4f, 0f);
            pc.GetComponent<Rigidbody2D>().position = at;
            pc.transform.position = at;
            AstralSliceInputRig.PointAtGameplay(c);
            yield return null;
            AstralSliceInputRig.Tap(Key.LeftShift);
            float hp = pc.currentHealth;
            yield return Seconds(0.6);
            centerDetail = "deneme " + centerTries + ", merkez " + (OnseziSystem.CenterRides - center0) + ", can " + hp.ToString("F0") + "->" + pc.currentHealth.ToString("F0");
        }
        Check("merkezDarbeyeBinilir", OnseziSystem.CenterRides > center0, centerDetail);
        if (OnseziSystem.WaveReady)
        {
            kami = spawnKami();
            yield return Seconds(0.2);
            if (kami != null) { kami.Stun(5f); kami.transform.position = pc.transform.position + new Vector3(1.2f, 0f, 0f); }
            AstralSliceInputRig.PointAtGameplay(kami != null ? (Vector2)kami.transform.position : (Vector2)pc.transform.position + Vector2.right);
            yield return null;
            AstralSliceInputRig.ClickLeft();
            yield return Seconds(0.6);
        }
        Check("merkezDalgasi", OnseziSystem.Waves > waves0, OnseziSystem.Waves - waves0);
        report["alan"] = "krater " + OnseziSystem.Craters + ", kendi " + OnseziSystem.SelfGhosts + ", gedik " + OnseziSystem.Cuts + "/" + OnseziSystem.CutTries
            + ", merkez " + OnseziSystem.CenterRides + ", dalga " + OnseziSystem.Waves + ", okuma " + OnseziSystem.AreaReads;
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.4);

        // 3d) Onsezi acikken Tempo kendiliginden can doldurmaz; kapaliyken doldurur.
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.3);
        pc.currentHealth = pc.maxHealth * 0.5f;
        float hpOn = pc.currentHealth;
        yield return HoldTempo(97f, 1.6);
        float gainOn = pc.currentHealth - hpOn;
        OnseziSystem.Override = false;
        pc.currentHealth = pc.maxHealth * 0.5f;
        float hpOff = pc.currentHealth;
        yield return HoldTempo(97f, 1.6);
        float gainOff = pc.currentHealth - hpOff;
        OnseziSystem.Override = true;
        Check("pasifCanYok", gainOn <= 0.01f && gainOff > 5f, "acik +" + gainOn.ToString("F1") + ", kapali +" + gainOff.ToString("F1"));
        keepAlive = true;

        // 4) Kapali: T3'te de hayalet yok.
        OnseziSystem.Override = false;
        yield return null;
        yield return null; // sistem bir kare sonra temizler
        int offRevealed = 0, offWarn = 0;
        until = EditorApplication.timeSinceStartup + 5.0;
        while (EditorApplication.timeSinceStartup < until)
        {
            TempoManager.Instance.SetTempoImmediate(97f, true);
            foreach (EnemyBase e in Living()) if (e.TryGetComponent(out EnemyAttackTelegraph t) && t.HasWedge) offWarn++;
            offRevealed += OnseziSystem.RevealedCount;
            yield return null;
        }
        Check("kapaliykenYok", offRevealed == 0, offWarn + " uyari karesi, " + offRevealed + " hayalet");

        // 5) Boss: mermi halkasi/yelpazesinde bosluk izleri; sicramada krater.
        OnseziSystem.Override = true;
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.4);
        // Boss odasi once normal dalgalarla baslar: boss dogrudan cagrilir, digerleri temizlenir.
        var bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Boss.prefab");
        Check("bossPrefab", bossPrefab != null);
        EnemyBoss bossInst = bossPrefab != null
            ? Object.Instantiate(bossPrefab, Player().transform.position + new Vector3(4f, 2f, 0f), Quaternion.identity).GetComponent<EnemyBoss>() : null;
        yield return Seconds(1.0);
        // Halka ve yelpaze ikinci fazda (%50 can): can %45'e indirilir (yalniz test).
        if (bossInst != null)
        {
            float max = bossInst.MaxHealth;
            typeof(EnemyBase).GetField("currentHealth", Hidden).SetValue(bossInst, max * 0.45f);
        }
        int gaps0 = OnseziSystem.GapGhosts, bossCraters0 = OnseziSystem.Craters;
        bool gapShot = false;
        var bossMoves = new HashSet<string>();
        until = EditorApplication.timeSinceStartup + 90.0;
        while (OnseziSystem.GapGhosts == gaps0 && EditorApplication.timeSinceStartup < until)
        {
            TempoManager.Instance.SetTempoImmediate(97f, true);
            if (Player() != null) Player().currentHealth = Player().maxHealth;
            foreach (EnemyBase e in Living()) if (!(e is EnemyBoss)) e.TakeDamage(100000f);
            foreach (EnemyBase e in Living()) if (e is EnemyBrain eb && eb.CurrentMoveId != null) bossMoves.Add(e.GetType().Name + ":" + eb.CurrentMoveId);
            yield return null;
        }
        report["bossHamleleri"] = string.Join(", ", bossMoves) + " | canli: " + string.Join(", ", Living().Select(e => e.GetType().Name));
        if (OnseziSystem.GapGhosts > gaps0) { yield return null; Shot("onsezi_bosluk"); gapShot = true; }
        Check("bosHalkaBosluklari", gapShot, OnseziSystem.GapGhosts - gaps0);
        report["boss"] = "bosluk " + (OnseziSystem.GapGhosts - gaps0) + ", krater " + (OnseziSystem.Craters - bossCraters0);
        // Cozum durumu belgesindeki acik Play Mode grubu (AstralGameplayPlaytest.AcikGruplar.cs).
        yield return Acik2Onsezi();
        OnseziSystem.Override = null;
        AttackRangeDisplay.Override = null;
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.5);
        // 6) Yanki: uretilen seslerin hepsi duyulur genlikte; hayalet, cakisma ve okuma sesleri calindi.
        string quiet = string.Join(",", System.Enum.GetValues(typeof(OnseziSound.Kind)).Cast<OnseziSound.Kind>().Where(k => OnseziSound.Peak(k) < 0.5f));
        Check("yankiSesleriUretildi", quiet.Length == 0, quiet.Length == 0 ? "hepsi" : "sessiz: " + quiet);
        Check("yankiCalindi", OnseziSound.Plays(OnseziSound.Kind.EchoMelee) > 0 && OnseziSound.Plays(OnseziSound.Kind.EchoShot) > 0
            && OnseziSound.Plays(OnseziSound.Kind.EchoArea) > 0,
            "yakin " + OnseziSound.Plays(OnseziSound.Kind.EchoMelee) + ", menzilli " + OnseziSound.Plays(OnseziSound.Kind.EchoShot) + ", alan " + OnseziSound.Plays(OnseziSound.Kind.EchoArea));
        Check("cakismaVar", OnseziSystem.Converges > 0 && OnseziSound.Plays(OnseziSound.Kind.Converge) > 0, OnseziSystem.Converges);
        Check("okumaSesleri", OnseziSound.Plays(OnseziSound.Kind.Dash) > 0 && OnseziSound.Plays(OnseziSound.Kind.Cut) > 0
            && OnseziSound.Plays(OnseziSound.Kind.Center) > 0 && OnseziSound.Plays(OnseziSound.Kind.Reverse) > 0,
            "dash " + OnseziSound.Plays(OnseziSound.Kind.Dash) + ", kesme " + OnseziSound.Plays(OnseziSound.Kind.Strike) + ", savunma " + OnseziSound.Plays(OnseziSound.Kind.Guard)
            + ", saptirma " + OnseziSound.Plays(OnseziSound.Kind.Reverse) + ", gedik " + OnseziSound.Plays(OnseziSound.Kind.Cut) + ", merkez " + OnseziSound.Plays(OnseziSound.Kind.Center)
            + ", muhur " + OnseziSound.Plays(OnseziSound.Kind.Seal));

        // K-teklif K05: Ayarlar'daki Onsezi goruntu tercihi kapaliyken (test anahtari yok) goruntu kapanir ama oyun kurali
        // surer: Tempo yine kendiliginden can doldurmaz (eski kodda ayar kapaninca doldururdu; bkz. pasifCanYok'taki +5).
        // K05-A (kullanici karari 2026-12-09): okuma kurallari da ayardan bagimsizdir. Ayar kapaliyken hayalet KURULUR ama
        // CIZILMEZ; hayaleti "gorulen" dusmana vurmak yine saldirisini keser ve okuma sayilir. Ayar acilinca cizim doner.
        // Kalici ayar ve keepAlive denetimden sonra eski degerine doner.
        bool k05Setting = TempoSettings.Onsezi;
        PlayerCombat k05Pc = Player();
        bool k05View = true, k05Rule = false;
        float k05Gain = 999f;
        int k05Seen = 0, k05Built = 0, k05Reads = 0, k05Cuts = 0;
        bool k05Drawn = false, k05RootOff = false, k05RootOn = false, k05Wedge = false;
        try
        {
            OnseziSystem.Override = null;
            TempoSettings.Onsezi = false;
            k05View = OnseziSystem.Enabled;
            k05Rule = OnseziSystem.RulesActive;
            if (k05Pc != null)
            {
                keepAlive = false;
                foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
                k05Pc.currentHealth = k05Pc.maxHealth * 0.5f;
                float k05Hp = k05Pc.currentHealth;
                yield return HoldTempo(97f, 1.6);
                k05Gain = k05Pc.currentHealth - k05Hp;

                keepAlive = true;
                int k05Reads0 = OnseziSystem.Reads, k05Cuts0 = OnseziSystem.Interrupts;
                EnemyBase k05Foe = null;
                double k05Until = EditorApplication.timeSinceStartup + 60.0;
                while (OnseziSystem.Interrupts == k05Cuts0 && EditorApplication.timeSinceStartup < k05Until)
                {
                    TempoManager.Instance.SetTempoImmediate(97f, true);
                    k05Pc.currentHealth = k05Pc.maxHealth;
                    if (k05Foe == null || k05Foe.IsDying)
                    {
                        k05Foe = SpawnDummy((Vector2)k05Pc.transform.position + new Vector2(1.6f, 0f), "Enemy_Melee");
                        yield return Seconds(0.3);
                        continue;
                    }
                    if (!k05Foe.TryGetComponent(out EnemyAttackTelegraph k05T) || !OnseziSystem.Reveals(k05T)) { yield return null; continue; }
                    k05Seen++;
                    k05Built = Mathf.Max(k05Built, OnseziSystem.GhostObjects);
                    k05Drawn |= OnseziSystem.GhostsDrawn;
                    k05RootOff |= !OnseziSystem.VisualsActive;
                    k05Wedge |= AttackRangeDisplay.VisibleFor(k05T) || OnseziSystem.Draws(k05T);
                    if (Vector2.Distance(k05Foe.transform.position, k05Pc.transform.position) >= 2.2f) { yield return null; continue; }
                    AstralSliceInputRig.PointAtGameplay(k05Foe.transform.position);
                    yield return null;
                    AstralSliceInputRig.ClickLeft();
                    yield return Seconds(0.5);
                }
                k05Reads = OnseziSystem.Reads - k05Reads0;
                k05Cuts = OnseziSystem.Interrupts - k05Cuts0;
                // Ayar oyun icinde acilinca cizim bir sonraki guncellemede doner (yeniden baslatma gerekmez).
                TempoSettings.Onsezi = true;
                yield return Seconds(0.3);
                k05RootOn = OnseziSystem.Enabled && OnseziSystem.VisualsActive;
            }
        }
        finally
        {
            TempoSettings.Onsezi = k05Setting;
            keepAlive = true;
        }
        Check("K05:ayarKapaliGoruntuKapaliKuralAcik", !k05View && k05Rule, "goruntu " + k05View + ", kural " + k05Rule);
        Check("K05:ayarKapaliykenPasifCanYok", k05Pc != null && k05Gain <= 0.01f, "+" + k05Gain.ToString("F1"));
        Check("K05:ayarKapaliykenHayaletKurulurCizilmez", k05Seen > 0 && k05Built > 0 && !k05Drawn && k05RootOff && !k05Wedge,
            "gorulen kare " + k05Seen + ", kurulu gorsel " + k05Built + ", cizildi " + k05Drawn + ", kok kapali " + k05RootOff + ", mor iz " + k05Wedge);
        Check("K05:ayarKapaliykenOkumaOdulVerir", k05Cuts > 0 && k05Reads > 0, "kesme " + k05Cuts + ", okuma " + k05Reads);
        Check("K05:ayarAcilincaCizimDoner", k05RootOn, k05RootOn);
        // K-hasar (K08, K34; kullanici karari 2026-12-08): Merkez dalgasi ikincil yoldan gider. Dalga test kancasiyla
        // yuklenir (kraterin ortasinda Dash zamanlamasi burada yeniden aranmaz); kukla oyuncunun ARKASINDA durur: savurus
        // degmez, dalga (2,4 m) deger. Olcum: EnemyBase.OnAnyDamageResolved, kirilma olgulari, ganimet sahipligi.
        {
            keepAlive = true;
            OnseziSystem.Override = true;
            PlayerCombat khPc = Player();
            EnemyBase khProbe = null;
            int khSec = 0, khSecOwned = 0, khPrim = 0, khBreaks = 0;
            float khSecDamage = 0f;
            Action<EnemyBase, EnemyDamageResult> khOnDamage = (khEnemy, khResult) =>
            {
                if (khEnemy != khProbe || khResult.ignored) return;
                if (!khResult.isSecondary) { khPrim++; return; }
                khSec++;
                khSecDamage += khResult.healthDamageDealt;
                if (khPc != null && khResult.payload.instigator == khPc.gameObject) khSecOwned++;
            };
            Action<CombatFact> khOnFact = khFact =>
            {
                if (khFact.IsPrimary && (khFact.kind == CombatFactKind.GuardBroken || khFact.kind == CombatFactKind.BalanceBroken)
                    && ReferenceEquals(khFact.subject, khProbe)) khBreaks++;
            };
            EnemyBase.OnAnyDamageResolved += khOnDamage;
            CombatCore.AddFactListener(khOnFact);
            bool khWave = false, khUntouched = false, khTouched = false, khBroken = true;
            string khDetail = "denenmedi";
            for (int khTry = 0; khTry < 3 && !khWave && khPc != null; khTry++)
            {
                foreach (EnemyBase khOld in Living()) khOld.TakeDamage(100000f);
                yield return Seconds(0.5);
                khProbe = SpawnDummy((Vector2)khPc.transform.position + new Vector2(-1.6f, 0f));
                yield return Seconds(0.3);
                if (khProbe == null) { khDetail = "kukla yok"; break; }
                khProbe.Stun(20f);
                // Denge kirilma esiginin hemen ustune indirilir (kaynaksiz ikincil hasar: dokunma sayilmaz): birincil yoldan
                // gelen dalga bu durumda dengeyi kirar ve BalanceBroken yayimlardi.
                khProbe.TakeSecondaryDamage(0f, khProbe.Defense.MaxStability * 2f, null);
                TempoManager.Instance.SetTempoImmediate(97f, true);
                yield return null;
                khUntouched = !LootBehaviourTracker.IsTouched(khProbe);
                khSec = khSecOwned = khPrim = khBreaks = 0;
                khSecDamage = 0f;
                int khWaves0 = OnseziSystem.Waves;
                float khHp = khProbe.CurrentHealth;
                OnseziSystem.ChargeWaveForTest(khHp * 0.4f);
                AstralSliceInputRig.PointAtGameplay((Vector2)khPc.transform.position + Vector2.right * 3f);
                yield return null;
                AstralSliceInputRig.ClickLeft();
                yield return Until(() => OnseziSystem.Waves > khWaves0, 2);
                yield return Seconds(0.4);
                khWave = OnseziSystem.Waves > khWaves0;
                bool khAlive = khProbe != null && !khProbe.IsDying;
                khTouched = khAlive && LootBehaviourTracker.IsTouched(khProbe);
                khBroken = !khAlive || khProbe.Defense.IsBroken;
                khDetail = "deneme " + (khTry + 1) + ", dalga " + (OnseziSystem.Waves - khWaves0) + ", ikincil " + khSec + " (oyuncunun "
                    + khSecOwned + "), birincil " + khPrim + ", kirilma olgusu " + khBreaks + ", can " + khHp.ToString("F0") + "->"
                    + (khAlive ? khProbe.CurrentHealth : 0f).ToString("F0");
            }
            Check("kHasar:dalgaIkincil", khWave && khSec > 0 && khSecOwned == khSec && khPrim == 0 && khSecDamage > 0f, khDetail);
            Check("kHasar:dalgaKirilmaOlgusuYok", khWave && khSec > 0 && khBreaks == 0 && !khBroken, khDetail);
            Check("kHasar:dalgaSahiplikVerir", khWave && khUntouched && khTouched, "once dokunulmamis " + khUntouched + ", sonra dokunulmus " + khTouched);
            EnemyBase.OnAnyDamageResolved -= khOnDamage;
            CombatCore.RemoveFactListener(khOnFact);
            OnseziSystem.Override = null;
            foreach (EnemyBase khOld in Living()) khOld.TakeDamage(100000f);
            yield return Seconds(0.5);
        }
        Check("senaryoBitti", true);
    }

    // ---- Asama 7 Muhurdarlar (-tbMuhur): kapilar, Tempo gorusu, olgunluk, akis ve 18 armaganin davranisi ----

    private static EnemyBase SpawnDummy(Vector2 at, string prefab = "Enemy_Dummy")
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/" + prefab + ".prefab");
        if (pf == null) return null;
        return Object.Instantiate(pf, new Vector3(at.x, at.y, 0f), Quaternion.identity).GetComponent<EnemyBase>();
    }

    private static void Grant(BoonId id) => SealBoonRun.Grant(id, BoonRarity.Efsane);

    private static IEnumerator MuhurScenario()
    {
        report["schema"] = "tb.muhur/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null) { Check("oyunAcildi", false); yield break; }
        keepAlive = true;
        AttackRangeDisplay.Override = false;
        OnseziSystem.Override = true;
        SealBoonRun.ResetRun();
        SealBoonRun.SeedForTest(7);
        yield return StartRoom("Room_01.asset", null);
        yield return F8();
        yield return Seconds(0.5);
        PlayerCombat pc = Player();
        PlayerController mover = pc.GetComponent<PlayerController>();
        AstralSliceInputRig.Pair(pc.gameObject);

        // 1) Katalog: 16 armagan x (cekirdek + 3 damar) + 2 ikiz muhur, her Muhurdar'da dort.
        int singles = SealBoonCatalog.All.Count(d => !d.IsTwin && d.veins.Length == 3 && d.core.Length > 10);
        int twins = SealBoonCatalog.All.Count(d => d.IsTwin);
        bool four = Enumerable.Range(0, 4).All(k => SealBoonCatalog.All.Count(d => !d.IsTwin && (int)d.keeper == k) == 4);
        Check("katalog", singles == 16 && twins == 2 && four, singles + " armagan, " + twins + " ikiz");
        // Damar satirlari "\n+ " ile baslar (metnin icindeki "+6" sayilmaz).
        int Lines(BoonRarity r) => SealBoonCatalog.Describe(SealBoonCatalog.Get(BoonId.AsiliAn), r).Split(new[] { "\n+ " }, System.StringSplitOptions.None).Length - 1;
        Check("nadirlikDamar", Lines(BoonRarity.Siradan) == 0 && Lines(BoonRarity.Nadir) == 1 && Lines(BoonRarity.Destansi) == 2 && Lines(BoonRarity.Efsane) == 3,
            Lines(BoonRarity.Siradan) + "/" + Lines(BoonRarity.Nadir) + "/" + Lines(BoonRarity.Destansi) + "/" + Lines(BoonRarity.Efsane));

        // 2) Kapilar: oda temizlenince teklif, en az bir kapi Muhur (yeri rastgele, K28); T0 gorusu yalniz tur, T3 nadirlik.
        RewardDoor[] doors = Object.FindObjectsByType<RewardDoor>(FindObjectsSortMode.None);
        TempoManager.Instance.SetTempoImmediate(0f, true);
        yield return ClearRoom("muhur");
        yield return Seconds(1.0);
        var infos = SealBoonRun.Doors.ToList();
        Check("kapilarTeklifAldi", infos.Count > 0 && infos.Count == doors.Count(d => d != null && d.State == RewardDoor.DoorState.Unlocked),
            string.Join(" | ", infos.Select(i => i.Value.offer + ":" + SealBoonView.FarText(i.Value))));
        var seal = infos.FirstOrDefault(i => i.Value.offer == SealBoonRun.Offer.Seal);
        Check("enAzBirMuhur", seal.Key != null);
        if (seal.Key != null)
        {
            Check("t0YalnizTur", SealBoonRun.VisionTier == 0 && SealBoonView.FarText(seal.Value) == "Mühür", SealBoonView.FarText(seal.Value));
            Check("t0GenelIsaret", seal.Value.reward.icon == SealSigils.Seal());
            Check("yakindaTamKart", SealBoonView.NearText(seal.Value).Contains(SealBoonCatalog.Get(seal.Value.boon).name), SealBoonView.NearText(seal.Value).Replace("\n", " / "));
        }
        Shot("muhur_kapilar_t0");
        TempoManager.Instance.SetTempoImmediate(97f, true);
        SealBoonRun.AssignDoors(RoomManagerDoors(), PossibleRewards(), true);
        var t3 = SealBoonRun.Doors.FirstOrDefault(i => i.Value.offer == SealBoonRun.Offer.Seal);
        Check("t3NadirlikVeElit", t3.Key != null && SealBoonRun.VisionTier == 3 && SealBoonView.FarText(t3.Value).Contains(SealBoonCatalog.RarityLabel(SealBoonCatalog.Get(t3.Value.boon), t3.Value.rarity))
            && SealBoonView.FarText(t3.Value).Contains("elit"), t3.Key != null ? SealBoonView.FarText(t3.Value) : "yok");
        if (t3.Key != null) Check("t1MuhurdarIsareti", t3.Value.reward.icon == SealSigils.Keeper(SealBoonCatalog.Get(t3.Value.boon).keeper));
        yield return null;
        Shot("muhur_kapilar_t3");

        // 3) Olgunluk: Muhur kapisi gorulup baska kapi secilince o Muhurdar'in sonraki teklifi nadirlesir.
        string maturity = "denenmedi";
        bool matured = false;
        for (int tries = 0; tries < 30 && !matured; tries++)
        {
            SealBoonRun.AssignDoors(RoomManagerDoors(), PossibleRewards(), false);
            var s0 = SealBoonRun.Doors.FirstOrDefault(i => i.Value.offer == SealBoonRun.Offer.Seal);
            var other = SealBoonRun.Doors.FirstOrDefault(i => i.Value.offer != SealBoonRun.Offer.Seal);
            if (s0.Key == null || other.Key == null) continue;
            Sealkeeper k = SealBoonCatalog.Get(s0.Value.boon).keeper;
            int before = SealBoonRun.Maturity(k);
            SealBoonRun.OnDoorChosen(other.Key);
            int after = SealBoonRun.Maturity(k);
            int minRarity = Enumerable.Range(0, 20).Select(_ => (int)SealBoonRun.RollRarity(k)).Min();
            matured = after == before + 1 && minRarity >= after;
            maturity = k + " olgunluk " + before + "->" + after + ", en dusuk nadirlik " + minRarity;
        }
        Check("olgunlukNadirlestirir", matured, maturity);
        RoomManager.Instance.currentRoomData = AssetDatabase.LoadAssetAtPath<RoomSO>(Rooms + "Room_01.asset");

        // 4) Akis: kapinin odulu bir sonraki oda temizlenince verilir (RunManager); Derinlestirme; On-Tempo; ikiz muhur.
        SealBoonRun.ResetRun();
        var so = ScriptableObject.CreateInstance<SealBoonRewardSO>();
        so.Setup(BoonId.GecikmisSes, BoonRarity.Nadir, 2);
        RunManager.Instance.SetNextRewardContext(so);
        RunManager.Instance.GrantPendingReward();
        Check("odulAkisiArmaganVerir", SealBoonRun.Has(BoonId.GecikmisSes) && SealBoonRun.Veins(BoonId.GecikmisSes) == 1, SealBoonRun.Veins(BoonId.GecikmisSes));
        SealBoonRun.Deepen(BoonId.GecikmisSes);
        Check("derinlestirmeDamarEkler", SealBoonRun.Veins(BoonId.GecikmisSes) == 2);
        SealBoonRun.Grant(BoonId.AsiliAn, BoonRarity.Siradan);
        bool twinSeen = false, preSeen = false;
        for (int tries = 0; tries < 60 && !(twinSeen && preSeen); tries++)
        {
            SealBoonRun.AssignDoors(RoomManagerDoors(), PossibleRewards(), false);
            foreach (var d in SealBoonRun.Doors)
            {
                if (d.Value.offer == SealBoonRun.Offer.Seal && SealBoonCatalog.Get(d.Value.boon).IsTwin) twinSeen = true;
                if (d.Value.offer == SealBoonRun.Offer.PreTempo && !preSeen)
                {
                    preSeen = true;
                    SealBoonRun.OnDoorChosen(d.Key);
                    break;
                }
            }
        }
        Check("ikizMuhurCikar", twinSeen);
        TempoManager.Instance.SetTempoImmediate(0f, true);
        int pre0 = SealBoonRun.PreTempoApplied;
        SealBoonRun.OnRoomStarting(RoomManager.Instance);
        yield return Seconds(1.0);
        Check("onTempoT2", preSeen && SealBoonRun.PreTempoApplied > pre0 && (int)TempoManager.Instance.CurrentTier >= 2
            && OnseziSystem.WindowFor(2) > OnseziSystem.Window[2] + 0.1f, "kademe T" + (int)TempoManager.Instance.CurrentTier + ", pencere " + OnseziSystem.WindowFor(2).ToString("F2"));
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.3);

        // 5) Davranislar (hepsi Efsane: cekirdek + 3 damar). Sayac Fired: armaganin is gordugu an.
        SealBoonRun.ResetRun();
        foreach (BoonDef d in SealBoonCatalog.All) Grant(d.id);
        Check("hepsiKuruldu", SealBoonRun.Owned.Count == 18, SealBoonRun.Owned.Count);
        Vector2 P() => pc.transform.position;
        var rows = new List<string>();
        report["armaganlar"] = rows;
        System.Func<BoonId, int> F = SealBoonBehaviour.Fired;

        // Asili An: kademe esiginin hemen ustunde Tempo duserken askida kalir.
        keepAlive = true;
        int f0 = F(BoonId.AsiliAn);
        TempoManager.Instance.SetTempoImmediate(TempoManager.Instance.tier2Start + 0.3f, true);
        bool held = false;
        double until = EditorApplication.timeSinceStartup + 6.0;
        while (EditorApplication.timeSinceStartup < until && !held)
        {
            if (SealBoonBehaviour.HangingNow && (int)TempoManager.Instance.CurrentTier == 2) held = true;
            yield return null;
        }
        Check("asiliAn", F(BoonId.AsiliAn) > f0 && held);

        // Erken Can: pencere ve muhur kurallari.
        Check("erkenCan", OnseziSystem.WindowFor(3) >= OnseziSystem.Window[3] + 0.149f && SealBoonRun.SealMinTier == 1 && SealBoonRun.SealFree,
            OnseziSystem.WindowFor(3).ToString("F2"));

        // Geri Sarma: darbe + 0,6 sn icinde isabet = can geri; olumcul darbe bir kez geri sarilir.
        keepAlive = false;
        pc.currentHealth = pc.maxHealth * 0.5f;
        PerkHooks.ModifyIncomingDamage(20f, 0);
        float hp0 = pc.currentHealth;
        EnemyBase dm = SpawnDummy(P() + new Vector2(1.2f, 0f));
        yield return Seconds(0.1);
        CombatCore.Publish(CombatFactKind.HitLanded, CombatCore.Facts.NewRoot(), 10f, 0, 0, ThreatQuality.None, dm);
        yield return null;
        bool healed = pc.currentHealth > hp0 + 5f;
        float lethal = PerkHooks.ModifyIncomingDamage(pc.currentHealth + 50f, 0);
        float lethal2 = PerkHooks.ModifyIncomingDamage(pc.currentHealth + 50f, 0);
        Check("geriSarma", healed && lethal <= 0.01f && lethal2 > 1f, "can " + hp0.ToString("F0") + "->" + pc.currentHealth.ToString("F0") + ", olumcul " + lethal.ToString("F0") + " / ikinci " + lethal2.ToString("F0"));
        keepAlive = true;

        // Kum Tasmasi: tasan Tempo birikir; bitirici kumu harcar.
        PerkHooks.TempoOverflow(30f);
        float sand = BoonKumTasmasi.Sand;
        float dHp = dm != null ? dm.CurrentHealth : 0f;
        CombatCore.Publish(CombatFactKind.Execution, CombatCore.Facts.NewRoot(), 10f, 0, 0, ThreatQuality.None, dm);
        yield return null;
        Check("kumTasmasi", sand >= 29.9f && dm != null && dm.CurrentHealth < dHp - 20f && BoonKumTasmasi.Sand <= sand * 0.5f + 0.1f,
            "kum " + sand.ToString("F0") + ", hasar " + (dHp - (dm != null ? dm.CurrentHealth : 0f)).ToString("F0"));
        if (dm != null) dm.TakeDamage(100000f);
        yield return Seconds(0.3);

        // Ors Donusu: Perfect Parry saldirani geri iter.
        EnemyBase pushT = SpawnDummy(P() + new Vector2(1.3f, 0f), "Enemy_Melee");
        yield return Seconds(0.3);
        Vector2 pushFrom = pushT != null ? (Vector2)pushT.transform.position : Vector2.zero;
        CombatCore.Publish(CombatFactKind.PerfectParry, CombatCore.Facts.NewRoot(), 0f, 0, 0, ThreatQuality.None, pushT);
        yield return Seconds(0.45);
        float pushed = pushT != null ? Vector2.Distance(pushFrom, pushT.transform.position) : 0f;
        Check("orsDonusu", F(BoonId.OrsDonusu) > 0 && pushed > 0.8f, "itildi " + pushed.ToString("F2") + " m");

        // Kivilcim: kazanilan carpisma yakindakilere vurur.
        EnemyBase sparkT = pushT != null ? SpawnDummy((Vector2)pushT.transform.position + new Vector2(0.9f, 0.3f)) : null;
        yield return Seconds(0.2);
        float sHp = sparkT != null ? sparkT.CurrentHealth : 0f;
        if (pushT != null) PerkHooks.ClashResolved(pc.gameObject, pushT, ClashBand.Won);
        yield return null;
        Check("kivilcim", F(BoonId.Kivilcim) > 0 && sparkT != null && sparkT.CurrentHealth < sHp, sparkT != null ? (sHp - sparkT.CurrentHealth).ToString("F0") + " hasar" : "yok");

        // Koro Kalkani: Parry halka birakir, sonraki darbe yariya iner.
        CombatCore.Publish(CombatFactKind.Parry, CombatCore.Facts.NewRoot(), 0f, 0, 0, ThreatQuality.None, pushT);
        yield return null;
        int rings = BoonKoroKalkani.Rings;
        float halved = PerkHooks.ModifyIncomingDamage(40f, 0);
        Check("koroKalkani", rings >= 1 && halved <= 21f && BoonKoroKalkani.Rings == rings - 1, "halka " + rings + ", 40 -> " + halved.ToString("F0"));

        // Son Soz: olen dusman patlar.
        EnemyBase victim = SpawnDummy(P() + new Vector2(0f, 2.2f));
        EnemyBase nearV = SpawnDummy(P() + new Vector2(0.8f, 2.6f));
        yield return Seconds(0.3);
        float nHp = nearV != null ? nearV.CurrentHealth : 0f;
        CombatCore.Publish(CombatFactKind.Kill, CombatCore.Facts.NewRoot(), 10f, 0, 0, ThreatQuality.None, victim);
        yield return Seconds(0.5);
        Check("sonSoz", F(BoonId.SonSoz) > 0 && nearV != null && nearV.CurrentHealth < nHp, "komsu " + nHp.ToString("F0") + "->" + (nearV != null ? nearV.CurrentHealth : 0f).ToString("F0"));
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.4);

        // Agirlasma: sersemlemis dusman yakindakini ceker.
        EnemyBase center = SpawnDummy(P() + new Vector2(3f, 0f), "Enemy_Melee");
        EnemyBase drawn = SpawnDummy(P() + new Vector2(5.2f, 0f));
        yield return Seconds(0.3);
        if (center != null) center.Stun(3f);
        float gap0 = center != null && drawn != null ? Vector2.Distance(center.transform.position, drawn.transform.position) : 0f;
        yield return Seconds(1.0);
        float gap1 = center != null && drawn != null ? Vector2.Distance(center.transform.position, drawn.transform.position) : 0f;
        Check("agirlasma", F(BoonId.Agirlasma) > 0 && gap1 < gap0 - 0.5f, gap0.ToString("F2") + " -> " + gap1.ToString("F2") + " m");

        // Agir Kuyu (ikiz): gardi kirilan dusman cekim merkezi olur.
        if (center != null) CombatCore.Publish(CombatFactKind.GuardBroken, CombatCore.Facts.NewRoot(), 0f, 0, 0, ThreatQuality.None, center);
        yield return Seconds(0.3);
        Check("agirKuyu", F(BoonId.AgirKuyu) > 0);
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.4);

        // Kuyu Agzi: Kanli Kabul kuyu acar ve ceker. Hedef onceki adimin olmekte olan govdelerinin ustune dogmasin:
        // govdeler yok olana dek beklenir (yoksa fizik ayrismasi hedefi kuyudan disari iter, sure yuke gore degisir).
        yield return Until(() => Object.FindObjectsByType<EnemyBase>(FindObjectsSortMode.None).Length == 0, 5);
        EnemyBase wellT = SpawnDummy(P() + new Vector2(2.6f, 0f));
        yield return Seconds(0.3);
        // Hedef gercek bir yakin dovuscu (EnemyMelee): bazen yer degistirmek icin kuyunun cekiminden hizli yurur. Olcum yalniz
        // cekimi gormeli: hedef sersemletilir (yurumez, etkin dusmanlar arasinda kalir, kuyu onu ceker).
        if (wellT != null) wellT.Stun(2f);
        float w0 = wellT != null ? Vector2.Distance(P(), wellT.transform.position) : 0f;
        Vector2 p0 = P(), t0 = wellT != null ? (Vector2)wellT.transform.position : Vector2.zero;
        var firedBefore = SealBoonCatalog.All.ToDictionary(d => d.id, d => F(d.id));
        float scaleBefore = Time.timeScale;
        CombatCore.Publish(CombatFactKind.BloodAccept, CombatCore.Facts.NewRoot(), 0f, 0, 0, ThreatQuality.None, wellT);
        yield return Seconds(0.8);
        float w1 = wellT != null ? Vector2.Distance(P(), wellT.transform.position) : 0f;
        Vector2 t1 = wellT != null ? (Vector2)wellT.transform.position : Vector2.zero;
        Check("kuyuAgzi", F(BoonId.KuyuAgzi) > 0 && w1 < w0 - 0.4f, w0.ToString("F2") + " -> " + w1.ToString("F2") + " m; oyuncu "
            + p0.ToString("F2") + " -> " + P().ToString("F2") + ", hedef " + t0.ToString("F2") + " -> " + t1.ToString("F2")
            + ", dusman " + Object.FindObjectsByType<EnemyBase>(FindObjectsSortMode.None).Length
            + ", zaman " + scaleBefore.ToString("F2") + "/" + Time.timeScale.ToString("F2")
            + ", calisan " + string.Join(" ", SealBoonCatalog.All.Where(d => F(d.id) != firedBefore[d.id]).Select(d => d.id + "+" + (F(d.id) - firedBefore[d.id]))));
        yield return Seconds(2.0);

        // Ufuk: bitiriciyle olen dusmanin yerinde cekim noktasi.
        EnemyBase exec = SpawnDummy(P() + new Vector2(-3f, 0f));
        EnemyBase pulledU = SpawnDummy(P() + new Vector2(-5.3f, 0.2f));
        yield return Seconds(0.3);
        long root = CombatCore.Facts.NewRoot();
        CombatCore.Publish(CombatFactKind.Execution, root, 10f, 0, 0, ThreatQuality.None, exec);
        CombatCore.Publish(CombatFactKind.Kill, root, 10f, 0, 0, ThreatQuality.None, exec);
        float u0 = exec != null && pulledU != null ? Vector2.Distance(exec.transform.position, pulledU.transform.position) : 0f;
        yield return Seconds(0.8);
        float u1 = exec != null && pulledU != null ? Vector2.Distance(exec.transform.position, pulledU.transform.position) : 0f;
        Check("ufuk", F(BoonId.Ufuk) > 0 && u1 < u0 - 0.4f, u0.ToString("F2") + " -> " + u1.ToString("F2") + " m");
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(2.0);

        // Kutle: canin yarinin ustundeyken sana gelen mermi kivrilir (ilki geri doner).
        keepAlive = true;
        EnemyBase shooter = SpawnDummy(P() + new Vector2(6f, 0f), "Enemy_Deadeye");
        yield return Seconds(0.3);
        var shotPf = shooter != null ? (GameObject)typeof(EnemyDeadeye).GetField("projectilePrefab").GetValue(shooter) : null;
        int k0 = F(BoonId.Kutle);
        for (int i = 0; i < 2 && shotPf != null; i++)
        {
            GameObject shot = Object.Instantiate(shotPf, (Vector3)(P() + new Vector2(3f, 0.1f)), Quaternion.identity);
            Projectile pr = shot.GetComponent<Projectile>();
            pr.owner = shooter.gameObject;
            pr.Launch(Vector2.left);
            yield return Seconds(0.6);
        }
        Check("kutle", F(BoonId.Kutle) > k0, F(BoonId.Kutle) - k0);
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.4);

        // Gercek girdi: Dash + uclu kombo stunlu kuklalara. Sert Adim, Ikinci Golge, Gecikmis Ses, Agir Agiz, Dun.
        var dummies = new List<EnemyBase>();
        for (int i = 0; i < 3; i++) dummies.Add(SpawnDummy(P() + new Vector2(2.2f + i * 0.4f, -0.3f + i * 0.3f), "Enemy_Melee"));
        yield return Seconds(0.4);
        foreach (EnemyBase e in dummies) if (e != null) e.Stun(20f);
        AstralSliceInputRig.PointAtGameplay(P() + Vector2.right * 3f);
        yield return null;
        AstralSliceInputRig.Tap(Key.LeftShift);
        yield return Seconds(0.7);
        for (int i = 0; i < 6; i++)
        {
            EnemyBase t = dummies.FirstOrDefault(e => e != null && !e.IsDying);
            if (t == null) break;
            AstralSliceInputRig.PointAtGameplay(t.transform.position);
            yield return null;
            AstralSliceInputRig.ClickLeft();
            yield return Seconds(0.35);
        }
        yield return Seconds(0.8);
        Shot("muhur_kombo");
        Check("sertAdim", F(BoonId.SertAdim) > 0);
        Check("ikinciGolge", F(BoonId.IkinciGolge) > 0);
        Check("gecikmisSes", F(BoonId.GecikmisSes) > 0);
        Check("agirAgiz", F(BoonId.AgirAgiz) > 0);
        Check("dun", F(BoonId.Dun) > 0);
        foreach (BoonDef d in SealBoonCatalog.All) rows.Add(d.name + ": " + F(d.id));
        Check("hataYok", true);

        // 6) Yeni kosu armaganlari siler.
        RunManager.Instance.ResetRunData();
        Check("yeniKosuSifirlar", SealBoonRun.Owned.Count == 0);
        // Cozum durumu belgesindeki acik Play Mode grubu (AstralGameplayPlaytest.AcikGruplar.cs).
        yield return Acik1Muhurdar();
        OnseziSystem.Override = null;
        AttackRangeDisplay.Override = null;
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        yield return Seconds(0.5);

        // K-teklif (K05, K07, K26, K28). Giris durumu: kosu bos (ResetRunData), test anahtari yok. Zarlar tohumludur; kalici
        // Onsezi ayari eski degerine doner; sonunda kosu yeniden sifirlanir (armagan, olgunluk, kapi teklifi, oda sayaci).
        RewardDoor[] kDoors = RoomManagerDoors();
        string KSig() => string.Join("|", kDoors.Select(kx =>
            SealBoonRun.Doors.TryGetValue(kx, out SealBoonRun.DoorInfo kv) ? kv.offer + ":" + kv.boon + ":" + kv.rarity : "-"));
        bool kSetting = TempoSettings.Onsezi;
        bool kOnseziBoon = false, kAlwaysSeal = true, kMoved = false, kRepeat = true, kEarn = true, kPreCard = false;
        try
        {
            OnseziSystem.Override = null;
            TempoSettings.Onsezi = false; // K05: goruntu tercihi kapali; teklif havuzu degismemeli
            SealBoonRun.ResetRun();
            for (int ki = 0; ki < 300; ki++)
            {
                SealBoonRun.SeedForTest(5000 + ki);
                SealBoonRun.AssignDoors(kDoors, PossibleRewards(), false);
                string kFirst = KSig();
                bool kHasSeal = false;
                foreach (KeyValuePair<RewardDoor, SealBoonRun.DoorInfo> kd in SealBoonRun.Doors)
                {
                    // K26: yakin kartin son satiri kazanma kosulu (On-Tempo giriste, digerleri oda temizlenince).
                    bool kEntry = kd.Value.offer == SealBoonRun.Offer.PreTempo;
                    if (!SealBoonView.NearText(kd.Value).EndsWith("\n" + (kEntry ? SealOfferRules.EarnOnEntry : SealOfferRules.EarnOnClear))) kEarn = false;
                    if (kEntry) kPreCard = true;
                    if (kd.Value.offer != SealBoonRun.Offer.Seal) continue;
                    kHasSeal = true;
                    BoonDef kb = SealBoonCatalog.Get(kd.Value.boon);
                    if (kb != null && kb.needsOnsezi) kOnseziBoon = true;
                }
                if (!kHasSeal) kAlwaysSeal = false;
                // K28: garantili Muhur artik hep ilk kapida degil (ilk kapi baska bir teklif alabiliyor).
                if (kDoors.Length >= 2 && SealBoonRun.Doors.TryGetValue(kDoors[0], out SealBoonRun.DoorInfo kHead) && kHead.offer != SealBoonRun.Offer.Seal) kMoved = true;
                SealBoonRun.SeedForTest(5000 + ki);
                SealBoonRun.AssignDoors(kDoors, PossibleRewards(), false);
                if (KSig() != kFirst) kRepeat = false;
            }
        }
        finally
        {
            TempoSettings.Onsezi = kSetting;
        }
        Check("K05:ayarKapaliykenOnseziArmaganiHavuzda", kOnseziBoon, kDoors.Length + " kapi");
        Check("K28:garantiliMuhur", kDoors.Length > 0 && kAlwaysSeal, kDoors.Length + " kapi");
        Check("K28:muhurKapisiYerDegistirir", kDoors.Length < 2 || kMoved, kDoors.Length + " kapi");
        Check("K28:tohumTekrarlanir", kRepeat);
        Check("K26:kartKazanimSatiri", kEarn && (kDoors.Length < 2 || kPreCard), "On-Tempo karti " + kPreCard);

        // K07: tekrar verilen armagan yukselmez; nadirlik Derinlestirme ile artar; ikiz tek parca; sahip olunan teklif edilmez.
        SealBoonRun.ResetRun();
        bool kNew = SealBoonRun.Grant(BoonId.GecikmisSes, BoonRarity.Nadir);
        bool kSame = SealBoonRun.Grant(BoonId.GecikmisSes, BoonRarity.Nadir);
        bool kHigher = SealBoonRun.Grant(BoonId.GecikmisSes, BoonRarity.Efsane);
        Check("K07:tekrarGrantYukseltmez", kNew && !kSame && !kHigher && SealBoonRun.Veins(BoonId.GecikmisSes) == 1, SealBoonRun.Veins(BoonId.GecikmisSes));
        SealBoonRun.Deepen(BoonId.GecikmisSes);
        Check("K07:derinlestirmeYukseltir", SealBoonRun.Veins(BoonId.GecikmisSes) == 2, SealBoonRun.Veins(BoonId.GecikmisSes));
        SealBoonRun.Grant(BoonId.Dun, BoonRarity.Destansi);
        SealBoonRun.Grant(BoonId.Dun, BoonRarity.Destansi);
        SealBoonRun.Deepen(BoonId.Dun);
        Check("K07:ikizTekParca", SealBoonRun.Veins(BoonId.Dun) == 0, SealBoonRun.Veins(BoonId.Dun));
        SealBoonRun.Grant(BoonId.AsiliAn, BoonRarity.Siradan);
        bool kOwnedOffered = false;
        for (int ki = 0; ki < 200; ki++)
        {
            SealBoonRun.SeedForTest(6000 + ki);
            SealBoonRun.AssignDoors(kDoors, PossibleRewards(), false);
            foreach (KeyValuePair<RewardDoor, SealBoonRun.DoorInfo> kd in SealBoonRun.Doors)
                if (kd.Value.offer == SealBoonRun.Offer.Seal && SealBoonRun.Has(kd.Value.boon)) kOwnedOffered = true;
        }
        Check("K07:sahipOlunanTeklifEdilmez", !kOwnedOffered);

        // K26: kapidan gecmek odulu vermez, oda temizlenince bir kez verilir (ikinci cagri bos; Derinlestirme iki kez islemez).
        SealBoonRun.ResetRun();
        var kSeal = ScriptableObject.CreateInstance<SealBoonRewardSO>();
        kSeal.Setup(BoonId.Kutle, BoonRarity.Siradan, 0);
        RunManager.Instance.SetNextRewardContext(kSeal);
        bool kEarly = SealBoonRun.Has(BoonId.Kutle);
        RunManager.Instance.GrantPendingReward();
        Check("K26:odulOdaTemizlenince", !kEarly && SealBoonRun.Has(BoonId.Kutle) && SealBoonRun.Veins(BoonId.Kutle) == 0, "erken " + kEarly);
        var kDeepen = ScriptableObject.CreateInstance<SealDeepenRewardSO>();
        kDeepen.Setup(BoonId.Kutle);
        RunManager.Instance.SetNextRewardContext(kDeepen);
        RunManager.Instance.GrantPendingReward();
        RunManager.Instance.GrantPendingReward();
        Check("K26:odulCiftVerilmez", RunManager.Instance.pendingReward == null && SealBoonRun.Veins(BoonId.Kutle) == 1, SealBoonRun.Veins(BoonId.Kutle));

        // K26: On-Tempo kapida degil, oda baslarken ve bir kez uygulanir.
        RewardDoor kPre = null;
        for (int ki = 0; ki < 300 && kPre == null; ki++)
        {
            SealBoonRun.SeedForTest(7000 + ki);
            SealBoonRun.AssignDoors(kDoors, PossibleRewards(), false);
            foreach (KeyValuePair<RewardDoor, SealBoonRun.DoorInfo> kd in SealBoonRun.Doors)
                if (kd.Value.offer == SealBoonRun.Offer.PreTempo) { kPre = kd.Key; break; }
        }
        if (kPre != null)
        {
            int kPre0 = SealBoonRun.PreTempoApplied;
            SealBoonRun.OnDoorChosen(kPre);
            bool kAtDoor = SealBoonRun.PreTempoApplied != kPre0;
            SealBoonRun.OnRoomStarting(RoomManager.Instance);
            yield return Until(() => SealBoonRun.PreTempoApplied > kPre0, 5);
            SealBoonRun.OnRoomStarting(RoomManager.Instance); // bekleyen On-Tempo kalmadi: ikinci oda baslangici uygulamaz
            yield return Seconds(1.0);
            Check("K26:onTempoGiristeBirKez", !kAtDoor && SealBoonRun.PreTempoApplied == kPre0 + 1, SealBoonRun.PreTempoApplied - kPre0);
        }
        else Check("K26:onTempoGiristeBirKez", kDoors.Length < 2, "On-Tempo kapisi cikmadi, " + kDoors.Length + " kapi");
        RunManager.Instance.ResetRunData();
        // K-hasar (K08, K04, K34; kullanici kararlari 2026-12-08): armagan ek hasarlarinin yolu ve savurus kancasi.
        // Olcum: EnemyBase.OnAnyDamageResolved (yol + kaynak), kirilma olgulari ve ganimet sahipligi (LootBehaviourTracker).
        {
            keepAlive = true;
            SealBoonRun.ResetRun();
            foreach (EnemyBase khOld in Living()) khOld.TakeDamage(100000f);
            yield return Until(() => Object.FindObjectsByType<EnemyBase>(FindObjectsSortMode.None).Length == 0, 5);
            EnemyBase khProbe = null;
            int khSec = 0, khSecOwned = 0, khPrim = 0, khPrimOwned = 0, khBreaks = 0;
            float khSecDamage = 0f;
            long khStarted = 0, khCancelled = 0;
            Action<EnemyBase, EnemyDamageResult> khOnDamage = (khEnemy, khResult) =>
            {
                if (khEnemy != khProbe || khResult.ignored) return;
                bool khMine = khResult.payload.instigator == pc.gameObject;
                if (khResult.isSecondary) { khSec++; khSecDamage += khResult.healthDamageDealt; if (khMine) khSecOwned++; }
                else { khPrim++; if (khMine) khPrimOwned++; }
            };
            Action<CombatFact> khOnFact = khFact =>
            {
                if (!khFact.IsPrimary) return;
                if (khFact.kind == CombatFactKind.AttackStarted) khStarted = khFact.rootId;
                else if (khFact.kind == CombatFactKind.AttackCancelled) khCancelled = khFact.rootId;
                else if ((khFact.kind == CombatFactKind.GuardBroken || khFact.kind == CombatFactKind.BalanceBroken)
                         && ReferenceEquals(khFact.subject, khProbe)) khBreaks++;
            };
            void KhReset() { khSec = khSecOwned = khPrim = khPrimOwned = khBreaks = 0; khSecDamage = 0f; }
            string KhCounts() => "ikincil " + khSec + " (oyuncunun " + khSecOwned + "), birincil " + khPrim + " (oyuncunun " + khPrimOwned
                + "), kirilma olgusu " + khBreaks;
            EnemyBase.OnAnyDamageResolved += khOnDamage;
            CombatCore.AddFactListener(khOnFact);

            // 1) Kivilcim (savunma urununun alan hasari): ikincil yol, kaynak oyuncu, kirilma olgusu yok, sahiplik var.
            Grant(BoonId.Kivilcim);
            khProbe = SpawnDummy(P() + new Vector2(3f, 0f));
            yield return Seconds(0.3);
            if (khProbe != null)
            {
                khProbe.Stun(20f);
                // Denge kirilma esiginin hemen ustune indirilir (kaynaksiz ikincil hasar: dokunma sayilmaz). Birincil yoldan
                // gelen ek hasar bu durumda dengeyi kirar ve BalanceBroken yayimlardi.
                khProbe.TakeSecondaryDamage(0f, khProbe.Defense.MaxStability * 2f, null);
            }
            yield return null;
            bool khUntouched = khProbe != null && !LootBehaviourTracker.IsTouched(khProbe);
            float khHp = khProbe != null ? khProbe.CurrentHealth : 0f;
            KhReset();
            if (khProbe != null) PerkHooks.ClashResolved(pc.gameObject, khProbe, ClashBand.Won);
            yield return null;
            Check("kHasar:kivilcimIkincil", khProbe != null && khSec > 0 && khSecOwned == khSec && khPrim == 0 && khProbe.CurrentHealth < khHp,
                KhCounts() + ", can " + khHp.ToString("F0") + "->" + (khProbe != null ? khProbe.CurrentHealth : 0f).ToString("F0"));
            Check("kHasar:kivilcimKirilmaOlgusuYok", khProbe != null && khSec > 0 && khBreaks == 0 && !khProbe.Defense.IsBroken, KhCounts());
            Check("kHasar:ikincilHasarSahiplikVerir", khUntouched && khProbe != null && LootBehaviourTracker.IsTouched(khProbe),
                "once dokunulmamis " + khUntouched);

            // 2) Kutle 3. damar (can tamken her kare isleyen alan): butun vuruslar ikincil ve oyuncunun, kirilma olgusu yok.
            if (khProbe != null) khProbe.TakeDamage(100000f);
            yield return Until(() => Object.FindObjectsByType<EnemyBase>(FindObjectsSortMode.None).Length == 0, 5);
            SealBoonRun.ResetRun();
            Grant(BoonId.Kutle);
            khProbe = SpawnDummy(P() + new Vector2(1.1f, 0f));
            yield return Seconds(0.3);
            if (khProbe != null)
            {
                khProbe.Stun(20f);
                khProbe.TakeSecondaryDamage(0f, khProbe.Defense.MaxStability * 2f, null);
            }
            // 3. damar yalniz can tamken isler (senaryonun onceki adimlari cani dusurdu); sonunda eski can geri konur.
            float khPlayerHp = pc.currentHealth;
            pc.currentHealth = pc.maxHealth;
            yield return null;
            KhReset();
            yield return Seconds(0.8);
            pc.currentHealth = khPlayerHp;
            Check("kHasar:kutleHerKareIkincil", khProbe != null && khSec >= 3 && khSecOwned == khSec && khPrim == 0 && khSecDamage > 0f,
                KhCounts() + ", hasar " + khSecDamage.ToString("F1"));
            Check("kHasar:kutleKirilmaOlgusuYok", khProbe != null && khSec >= 3 && khBreaks == 0 && !khProbe.Defense.IsBroken, KhCounts());

            // 3) Kum Tasmasi hedefi (bitiricinin ana darbesinin buyutmesi): birincil yolda kalir, kaynagi oyuncudur.
            if (khProbe != null) khProbe.TakeDamage(100000f);
            yield return Until(() => Object.FindObjectsByType<EnemyBase>(FindObjectsSortMode.None).Length == 0, 5);
            SealBoonRun.ResetRun();
            Grant(BoonId.KumTasmasi);
            khProbe = SpawnDummy(P() + new Vector2(3f, 0f));
            yield return Seconds(0.3);
            if (khProbe != null) khProbe.Stun(20f);
            PerkHooks.TempoOverflow(30f);
            KhReset();
            if (khProbe != null) CombatCore.Publish(CombatFactKind.Execution, CombatCore.Facts.NewRoot(), 10f, 0, 0, ThreatQuality.None, khProbe);
            yield return null;
            Check("kHasar:kumHedefBirincilVeOyuncunun", khProbe != null && khPrim == 1 && khPrimOwned == 1 && khSec == 0, KhCounts());

            // 4) K04: Ikinci Golge hazirlikta degil taahhutte vurur. Golge kancayla oyuncunun yerine birakilir; saldiri gercek
            // girdiyle baslar, taahhutten once PlayerActionDriver.InterruptAll ile kesilir (AttackCancelled): golge vurmamali.
            if (khProbe != null) khProbe.TakeDamage(100000f);
            yield return Until(() => Object.FindObjectsByType<EnemyBase>(FindObjectsSortMode.None).Length == 0, 5);
            SealBoonRun.ResetRun();
            SealBoonRun.Grant(BoonId.IkinciGolge, BoonRarity.Siradan);
            khProbe = SpawnDummy(P() + new Vector2(1.1f, 0f));
            yield return Seconds(0.3);
            if (khProbe != null) khProbe.Stun(20f);
            bool khCancelMeasured = false, khCancelClean = false;
            string khCancelDetail = "denenmedi";
            for (int khTry = 0; khTry < 4 && !khCancelMeasured && khProbe != null; khTry++)
            {
                yield return Seconds(0.7); // onceki denemenin eylemi kapansin
                PerkHooks.DashStarted(Vector2.right);
                PerkHooks.DashEnded();
                yield return null;
                if (BoonIkinciGolge.LiveShades == 0) { khCancelDetail = "golge kurulmadi"; continue; }
                AstralSliceInputRig.PointAtGameplay(khProbe.transform.position);
                yield return null;
                int khFired = F(BoonId.IkinciGolge);
                long khRootBefore = pc.CurrentAttackRoot, khRun = 0;
                KhReset();
                khStarted = khCancelled = 0;
                AstralSliceInputRig.ClickLeft();
                for (int khWait = 0; khWait < 30 && khRun == 0; khWait++)
                {
                    yield return null;
                    long khNow = pc.CurrentAttackRoot;
                    if (khNow != 0 && khNow != khRootBefore) khRun = khNow;
                }
                if (khRun == 0) { khCancelDetail = "saldiri baslamadi"; continue; }
                if (khStarted == khRun) { khCancelDetail = "adim gorulmeden taahhut edildi (hazirlik kesilemedi)"; continue; }
                int khFiredPrep = F(BoonId.IkinciGolge) - khFired, khHitsPrep = khSec + khPrim;
                PlayerActionDriver.InterruptAll(pc.gameObject);
                yield return Seconds(0.4);
                khCancelMeasured = khCancelled == khRun && khStarted != khRun;
                khCancelClean = khFiredPrep == 0 && khHitsPrep == 0 && F(BoonId.IkinciGolge) == khFired && khSec + khPrim == 0;
                khCancelDetail = "deneme " + (khTry + 1) + ", iptal " + (khCancelled == khRun) + ", hazirlikta calisma " + khFiredPrep
                    + " / hasar " + khHitsPrep + ", sonra calisma " + (F(BoonId.IkinciGolge) - khFired) + " / hasar " + (khSec + khPrim);
            }
            Check("kHasar:golgeIptaldeVurmaz", khCancelMeasured && khCancelClean, khCancelDetail);

            // Kontrol: ayni duzende kesilmeyen saldiri taahhut edilince golgeden bir kez vurur (ikincil, kaynak oyuncu).
            bool khCommitOk = false;
            string khCommitDetail = "denenmedi";
            for (int khTry = 0; khTry < 3 && !khCommitOk; khTry++)
            {
                yield return Seconds(0.8);
                if (khProbe == null || khProbe.IsDying)
                {
                    khProbe = SpawnDummy(P() + new Vector2(1.1f, 0f));
                    yield return Seconds(0.3);
                    if (khProbe == null) { khCommitDetail = "kukla yok"; break; }
                    khProbe.Stun(20f);
                }
                PerkHooks.DashStarted(Vector2.right);
                PerkHooks.DashEnded();
                yield return null;
                AstralSliceInputRig.PointAtGameplay(khProbe.transform.position);
                yield return null;
                int khFired = F(BoonId.IkinciGolge);
                KhReset();
                khStarted = khCancelled = 0;
                AstralSliceInputRig.ClickLeft();
                yield return Until(() => khStarted != 0 || khCancelled != 0, 2);
                int khFiredAtCommit = F(BoonId.IkinciGolge) - khFired, khSecAtCommit = khSec, khOwnedAtCommit = khSecOwned;
                yield return Seconds(0.5);
                khCommitOk = khStarted != 0 && khFiredAtCommit == 1 && F(BoonId.IkinciGolge) - khFired == 1
                    && khSecAtCommit >= 1 && khOwnedAtCommit == khSecAtCommit;
                khCommitDetail = "deneme " + (khTry + 1) + ", taahhut " + (khStarted != 0) + ", taahhutte calisma " + khFiredAtCommit
                    + " / ikincil hasar " + khSecAtCommit + " (oyuncunun " + khOwnedAtCommit + "), toplam calisma " + (F(BoonId.IkinciGolge) - khFired);
            }
            Check("kHasar:golgeTaahhutteVurur", khCommitOk, khCommitDetail);

            EnemyBase.OnAnyDamageResolved -= khOnDamage;
            CombatCore.RemoveFactListener(khOnFact);
            SealBoonRun.ResetRun();
            foreach (EnemyBase khOld in Living()) khOld.TakeDamage(100000f);
            yield return Seconds(0.5);
        }
        // K08.1, K08.2, K34 (kullanici kararlari 2026-12-09): dolayli oldurme odulu, sahiplik, zincir, Ors Donusu duvari.
        yield return OldurmeChecks(pc);
        // Son teslimden kalan kabul noktalari (sahneyi yeniden yukler: en son adim).
        yield return AcikNoktaChecks(pc);
        Check("senaryoBitti", true);
    }

    private static RewardDoor[] RoomManagerDoors() =>
        Object.FindObjectsByType<RewardDoor>(FindObjectsSortMode.None).Where(d => d != null && d.gameObject.activeInHierarchy).ToArray();

    private static RewardDefinitionSO[] PossibleRewards() => RoomManager.Instance != null ? RoomManager.Instance.possibleRewards : null;

    // ---- Paket 4 (-tbHub): Hub "Duran Saniye" (F8): ortam, istasyonlar, carpisma, gun ilerlemesi, insan kalbi, cozulme ----

    private static float FrozenSpread(AstralHub hub)
    {
        Transform group = hub != null && hub.Environment != null ? hub.Environment.Find("Group_frozen") : null;
        if (group == null || group.childCount == 0) return -1f;
        float sum = 0f;
        foreach (Transform t in group)
        {
            Vector3 d = t.localPosition - hub.Data.epicenter;
            d.y = 0f;
            sum += d.magnitude;
        }
        return sum / group.childCount;
    }

    /// <summary>Istasyonun yanindaki bos, yurunebilir bir nokta (engellere ve duvarlara degmeyen).</summary>
    private static bool StandNear(Vector2 station, float reach, out Vector2 stand)
    {
        int mask = LayerMask.GetMask("Environment");
        Vector2 spawn = AstralHub.Current.Data.spawn;
        Vector2 toward = (spawn - station).sqrMagnitude > 0.01f ? (spawn - station).normalized : Vector2.down;
        float baseAngle = Mathf.Atan2(toward.y, toward.x);
        for (int ring = 0; ring < 4; ring++)
            for (int k = 0; k < 16; k++)
            {
                float a = baseAngle + (k % 2 == 0 ? 1 : -1) * ((k + 1) / 2) * Mathf.PI / 8f;
                stand = station + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (reach - 0.35f * ring);
                if (Physics2D.OverlapCircle(stand, 0.5f, mask) == null) return true;
            }
        stand = station;
        return false;
    }

    private static Unity.Cinemachine.CinemachineCamera HubCamera() => Object.FindAnyObjectByType<Unity.Cinemachine.CinemachineCamera>();

    /// <summary>Testin isinlamasindan sonra kamera sonumlemeden yeni yere otursun (goruntu oyuncuyu gostersin).</summary>
    private static void SnapHubCamera()
    {
        Unity.Cinemachine.CinemachineCamera cam = HubCamera();
        if (cam != null) cam.PreviousStateIsValid = false;
    }

    private static Vector2 MainCameraXY() => Camera.main != null ? (Vector2)Camera.main.transform.position : Vector2.zero;

    private static Dictionary<HubInteractable.InteractionType, HubInteractable> HubItems() =>
        Object.FindObjectsByType<HubInteractable>(FindObjectsSortMode.None).Where(h => h.interactionType < HubInteractable.InteractionType.TalkNpc).GroupBy(h => h.interactionType) // 3C NPC/Egitim: -tbIliski denetler
            .ToDictionary(g => g.Key, g => g.First());

    private static IEnumerator HubScenario()
    {
        report["schema"] = "tb.hub/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null, 60);
        if (Player() == null || SaveManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        keepAlive = true;
        string saveDir = (string)typeof(SaveManager).GetProperty("SaveDirectory", Hidden).GetValue(SaveManager.Instance);
        Check("kayitKlasoruAyri", IsSafeName(Path.GetFileName(saveDir)), Path.GetFileName(saveDir));
        if (!IsSafeName(Path.GetFileName(saveDir))) yield break;
        foreach (string f in Directory.GetFiles(saveDir, "save*")) File.Delete(f);
        SaveManager.Instance.Load();

        // 1) Kapaliyken Hub eskisi gibi.
        Debug.Log("[Hub] 1) Kapali"); report["adim"] = "1) Kapali";
        SceneManager.LoadScene("Hub");
        yield return Until(() => Find<HubManager>() != null && Object.FindAnyObjectByType<PlayerController>() != null, 15);
        yield return Seconds(1.5);
        AstralHub hub = AstralHub.Current;
        Check("hubBileseni", hub != null && !hub.Modern && hub.Environment == null);
        Dictionary<HubInteractable.InteractionType, HubInteractable> items = HubItems();
        // Alti eski istasyon + 2B'nin Ebe kursusu (TempoPediaStation, calisma aninda kurulan yer tutucu; 3C'de Ebe'nin yanina tasinir).
        Check("altiEtkilesim", items.Count == 7 && items.ContainsKey(HubInteractable.InteractionType.OpenTempoPedia), string.Join(", ", items.Keys));
        var oldPositions = items.ToDictionary(p => p.Key, p => (Vector2)p.Value.transform.position);
        Transform oldWalls = Find<HubManager>().transform.Find("HubRuntimeWalls");
        Check("eskiDuvarVar", oldWalls != null && oldWalls.GetComponentsInChildren<Collider2D>().All(c => c.enabled));
        Vector2 oldSpawn = Find<PlayerSpawnPoint>().transform.position;
        Vector3 oldCamera = HubCamera() != null ? HubCamera().transform.position : Vector3.zero;
        Check("eskiKameraSabit", HubCamera() != null && HubCamera().GetComponent<Unity.Cinemachine.CinemachinePositionComposer>() == null);
        Shot("hub_0_eski");

        // 2) F8: yeni ortam, istasyonlar yeni yerinde, oyuncu yildizda.
        Debug.Log("[Hub] 2) F8"); report["adim"] = "2) F8";
        yield return F8();
        yield return Until(() => hub.Modern, 5);
        yield return Seconds(1.5);
        CheckOpen("hub");
        Check("yeniOrtam", hub.Modern && hub.Environment != null && hub.Environment.gameObject.activeInHierarchy && hub.Data != null);
        if (!hub.Modern || hub.Data == null) yield break;
        Transform legacyArena = Find<HubManager>().transform.Find("Arena3D");
        Check("eskiArenaGizli", legacyArena == null || !legacyArena.gameObject.activeInHierarchy);
        Check("eskiDuvarKapali", oldWalls == null || oldWalls.GetComponentsInChildren<Collider2D>(true).All(c => !c.enabled));
        Check("zeminKirpmasi", IsoStage.SliceGroundClip.HasValue && IsoStage.SliceGroundClip.Value == hub.Data.groundArea);
        Check("sakinAci30", Mathf.Abs(Angle() - SliceState.CalmAngle) < 0.1f, Angle());
        Check("astralAyarAynen", Mathf.Abs(ActiveContrast() - 27f) < 0.01f && AstralRenderScope.Current != null
            && EditorUtility.IsPersistent(AstralRenderScope.Current.settings) && AstralRenderScope.Current.settings.planarReflection, ActiveContrast());
        var stations = new List<object>();
        report["istasyonlar"] = stations;
        foreach (var pair in items)
        {
            if (pair.Key == HubInteractable.InteractionType.OpenTempoPedia)
            {
                // Kursu ortam verisinde degil: yeni gorunumde dogusun sol altina kendisi gecer, kendi cizimi gorunur kalir.
                Vector2 want = hub.Data.spawn + new Vector2(-2.6f, -1.4f);
                float pediaOff = Vector2.Distance(pair.Value.transform.position, want);
                bool pediaShown = pair.Value.GetComponentsInChildren<Renderer>(true).Any(r => !r.forceRenderingOff && r.enabled);
                stations.Add(new Dictionary<string, object> { ["tur"] = pair.Key.ToString(), ["nokta"] = want.ToString("F2"), ["sapma"] = pediaOff, ["eskiModelGizli"] = false });
                Check("istasyonTasindi:" + pair.Key, pediaOff < 0.01f && pediaShown, pediaOff);
                continue;
            }
            bool has = hub.TryStation(pair.Key, out Vector2 at);
            float off = Vector2.Distance(pair.Value.transform.position, at);
            bool hidden = pair.Value.GetComponentsInChildren<Renderer>(true).All(r => r.forceRenderingOff);
            stations.Add(new Dictionary<string, object> { ["tur"] = pair.Key.ToString(), ["nokta"] = at.ToString("F2"), ["sapma"] = off, ["eskiModelGizli"] = hidden });
            Check("istasyonTasindi:" + pair.Key, has && off < 0.01f && hidden, off);
        }
        Vector2 spawnAt = Player().transform.position;
        Check("oyuncuYildizda", Vector2.Distance(spawnAt, hub.Data.spawn) < 0.3f, spawnAt.ToString("F2"));
        Check("dogusNoktasiTasindi", Vector2.Distance(Find<PlayerSpawnPoint>().transform.position, hub.Data.spawn) < 0.01f);
        float day0 = FrozenSpread(hub);
        Check("gun0", hub.DriftDay == 0 && hub.Drift == 0f && !hub.HumanAwake, hub.DriftDay);
        Check("kameraTakipEder", HubCamera() != null && HubCamera().GetComponent<Unity.Cinemachine.CinemachinePositionComposer>() != null);
        Vector2 cameraAtSpawn = MainCameraXY();
        Check("kameraDogustaOyuncuda", Mathf.Abs(cameraAtSpawn.x - spawnAt.x) < 3f && Mathf.Abs(cameraAtSpawn.y - spawnAt.y) < 2f,
            cameraAtSpawn.ToString("F2") + " / " + spawnAt.ToString("F2"));
        Shot("hub_1_dogus");

        // 3) Her istasyona yuruyerek yetisilir: yanindaki bos noktadan etkilesim yazisi acilir.
        Debug.Log("[Hub] 3) Istasyonlar"); report["adim"] = "3) Istasyonlar";
        FieldInfo inRange = typeof(HubInteractable).GetField("playerInRange", Hidden);
        foreach (var pair in items)
        {
            if (!hub.TryStation(pair.Key, out Vector2 at)) at = pair.Value.transform.position;
            bool free = StandNear(at, pair.Value.interactionRadius - 0.15f, out Vector2 stand);
            PlacePlayer(stand);
            SnapHubCamera();
            yield return Seconds(0.6);
            bool reach = (bool)inRange.GetValue(pair.Value);
            Check("yetisilir:" + pair.Key, free && reach, stand.ToString("F2") + " -> " + Vector2.Distance(stand, at).ToString("F2"));
            Vector2 view = MainCameraXY();
            Check("kameraGosterir:" + pair.Key, Mathf.Abs(view.x - stand.x) < 3f && Mathf.Abs(view.y - stand.y) < 2f, view.ToString("F2"));
            Shot("hub_2_" + pair.Key);
        }

        // 4) Dukkan yeni tezgahta E ile acilir ve kapanir.
        Debug.Log("[Hub] 4) Dukkan"); report["adim"] = "4) Dukkan";
        hub.TryStation(HubInteractable.InteractionType.OpenShop, out Vector2 stall);
        StandNear(stall, items[HubInteractable.InteractionType.OpenShop].interactionRadius - 0.15f, out Vector2 atStall);
        PlacePlayer(atStall);
        yield return Seconds(0.5);
        AstralSliceInputRig.Pair(Player().gameObject);
        AstralSliceInputRig.Tap(TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Interact));
        for (int i = 0; i < 10; i++) yield return null;
        ShopUI shop = Find<ShopUI>();
        Check("dukkanEIleAcildi", shop != null && shop.IsOpen);
        if (shop != null && shop.IsOpen) shop.CloseShop();
        for (int i = 0; i < 6; i++) yield return null;

        // 5) Carpisma: alan disina ve canin icine yurunemez.
        Debug.Log("[Hub] 5) Carpisma"); report["adim"] = "5) Carpisma";
        Vector2 min = hub.Data.walkable[0], max = hub.Data.walkable[0];
        foreach (Vector2 p in hub.Data.walkable)
        {
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }
        PlacePlayer(new Vector2(max.x - 6f, hub.Data.spawn.y));
        SnapHubCamera();
        yield return Seconds(0.3);
        float cameraBefore = MainCameraXY().x;
        AstralSliceInputRig.Hold(Key.D, true);
        yield return GameSeconds(2.5f);
        AstralSliceInputRig.Hold(Key.D, false);
        yield return Seconds(1.2);
        float right = Player().transform.position.x;
        Check("sagDuvar", right <= max.x + 0.6f && right > max.x - 1.2f, right.ToString("F2") + " / " + max.x.ToString("F2"));
        // Kamera yuruyusu sonumlemeyle izler (isinlama degil).
        Check("kameraYuruyusuIzler", MainCameraXY().x - cameraBefore > 2f && right - MainCameraXY().x < 3f,
            cameraBefore.ToString("F2") + " -> " + MainCameraXY().x.ToString("F2"));
        PlacePlayer(new Vector2(0f, min.y + 1.5f));
        yield return Seconds(0.3);
        AstralSliceInputRig.Hold(Key.S, true);
        yield return GameSeconds(1.5f);
        AstralSliceInputRig.Hold(Key.S, false);
        float bottom = Player().transform.position.y;
        Check("onKenar", bottom >= min.y - 0.6f, bottom.ToString("F2") + " / " + min.y.ToString("F2"));
        hub.TryStation(HubInteractable.InteractionType.OpenPulseRoom, out Vector2 bell);
        PlacePlayer(bell + new Vector2(0f, -2.2f));
        yield return Seconds(0.3);
        AstralSliceInputRig.Hold(Key.W, true);
        yield return GameSeconds(1.5f);
        AstralSliceInputRig.Hold(Key.W, false);
        float underBell = Player().transform.position.y;
        Check("canaGirilmez", underBell < bell.y - 0.5f, underBell.ToString("F2") + " / " + bell.y.ToString("F2"));
        AstralSliceInputRig.ReleaseAll();

        // 6) Kapat: eski Hub aynen geri gelir.
        Debug.Log("[Hub] 6) Kapat"); report["adim"] = "6) Kapat";
        yield return F8();
        yield return Seconds(1.0);
        Check("kapandi", !hub.Modern && !AstralSlice.Active && !IsoStage.SliceGroundClip.HasValue);
        items = HubItems();
        Check("istasyonlarGeriDondu", items.All(p => Vector2.Distance(p.Value.transform.position, oldPositions[p.Key]) < 0.01f
            && p.Value.GetComponentsInChildren<Renderer>(true).All(r => !r.forceRenderingOff)));
        Check("eskiDuvarGeri", oldWalls != null && oldWalls.GetComponentsInChildren<Collider2D>(true).All(c => c.enabled));
        Check("eskiArenaGeri", legacyArena == null || legacyArena.gameObject.activeInHierarchy);
        Check("oyuncuEskiDogusta", Vector2.Distance(Player().transform.position, oldSpawn) < 0.3f, ((Vector2)Player().transform.position).ToString("F2"));
        Check("yeniOrtamGizli", hub.Environment == null || !hub.Environment.gameObject.activeInHierarchy);
        Check("kameraEskiYerinde", HubCamera() != null && HubCamera().GetComponent<Unity.Cinemachine.CinemachinePositionComposer>() == null
            && Vector3.Distance(HubCamera().transform.position, oldCamera) < 0.01f, HubCamera() != null ? HubCamera().transform.position.ToString("F2") : "-");
        Shot("hub_3_kapali");

        // 7) Gun 30 ve uyanmis insan kalbi: donmus an ilerlemis, insan yarisi isikli.
        Debug.Log("[Hub] 7) Gun ve kalp"); report["adim"] = "7) Gun ve kalp";
        SaveData data = SaveManager.Instance.data;
        data.dayIndex = AstralHub.DriftDays;
        data.humanHeartAwakened = true;
        SaveManager.Instance.Save();
        yield return F8();
        SceneManager.LoadScene("Hub");
        yield return Until(() => AstralHub.Current != null && AstralHub.Current != hub && AstralHub.Current.Modern && Player() != null, 15);
        yield return Seconds(1.5);
        hub = AstralHub.Current;
        float day30 = FrozenSpread(hub);
        report["donmusYayilim"] = new Dictionary<string, object> { ["gun0"] = day0, ["gun30"] = day30 };
        Check("gun30Ilerledi", hub != null && hub.DriftDay == AstralHub.DriftDays && Mathf.Approximately(hub.Drift, 1f)
            && day30 - day0 > AstralHub.DriftMeters * 0.75f, day0.ToString("F2") + " -> " + day30.ToString("F2"));
        Transform wake = hub.Environment != null ? hub.Environment.Find("Lights/Light_humanWake") : null;
        Check("insanYarisiUyandi", hub.HumanAwake && wake != null && wake.GetComponent<Light>().enabled);
        hub.TryStation(HubInteractable.InteractionType.OpenPulseRoom, out bell);
        PlacePlayer(bell + new Vector2(0.4f, -2.0f));
        SnapHubCamera();
        yield return Seconds(0.8);
        Shot("hub_4_gun30_uyanik");

        // 8) Baslat: an ~1 sn cozulur, sonra kosu baslar.
        Debug.Log("[Hub] 8) Cozulme"); report["adim"] = "8) Cozulme";
        hub.TryStation(HubInteractable.InteractionType.StartRun, out Vector2 rift);
        StandNear(rift, 1.05f, out Vector2 atRift);
        PlacePlayer(atRift);
        SnapHubCamera();
        yield return Seconds(0.6);
        float spreadBefore = FrozenSpread(hub);
        double pressed = EditorApplication.timeSinceStartup;
        Find<HubManager>().StartRun();
        yield return null;
        Check("cozulmeBasladi", hub.Unfreezing && SceneManager.GetActiveScene().name == "Hub");
        Find<HubManager>().StartRun(); // ikinci basis ayni gecisi bekler
        yield return Seconds(0.55);
        Check("cozulurkenHubda", SceneManager.GetActiveScene().name == "Hub" && FrozenSpread(hub) > spreadBefore + 0.4f,
            spreadBefore.ToString("F2") + " -> " + FrozenSpread(hub).ToString("F2"));
        Shot("hub_5_cozulme");
        yield return Until(() => SceneManager.GetActiveScene().name == "Gameplay" && Player() != null, 15);
        double took = EditorApplication.timeSinceStartup - pressed;
        Check("kosuBasladi", SceneManager.GetActiveScene().name == "Gameplay" && took >= AstralHub.UnfreezeSeconds * 0.9, took.ToString("F2"));
        yield return Until(() => Look() != null && Look().Open, 10);
        yield return Seconds(1.0);
        CheckOpen("oyun");
        Check("tekKosu", Object.FindObjectsByType<RoomManager>(FindObjectsSortMode.None).Length == 1);

        foreach (string f in Directory.GetFiles(saveDir, "save*")) File.Delete(f);
        Check("senaryoBitti", true);
    }

    // ---- Menuler (-tbMenus): her panelde art arda uc Esc, olum ekraninda eski menu, olumden sonra Esc ----

    private static object Read(object target, string field) =>
        target.GetType().GetField(field, Hidden | BindingFlags.Public)?.GetValue(target);

    private static void Call(object target, string method) =>
        target.GetType().GetMethod(method, Hidden | BindingFlags.Public, null, Type.EmptyTypes, null).Invoke(target, null);

    private static bool PauseOpen => PauseManager.Instance != null && PauseManager.Instance.IsMenuOpen;

    private static string MenuState(Object panel) =>
        "panel " + (panel != null && Equals(Read(panel, "isOpen"), true)) + ", duraklatma " + PauseOpen + ", modal " + ModalUIManager.HasOpenModal
        + ", durum " + (GameManager.Instance != null ? GameManager.Instance.CurrentState.ToString() : "-") + ", hiz " + Time.timeScale;

    private static IEnumerator Esc()
    {
        AstralSliceInputRig.Tap(Key.Escape);
        for (int i = 0; i < 12; i++) yield return null;
    }

    private static T Find<T>() where T : Object => Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);

    /// <summary>Ekran ustu tuvali gecici bir kameraya baglayip cizer (batchmode'da ekran goruntusu alinamaz). Yalniz arayuz
    /// gorunur; arkasi duz koyudur, oyun goruntusu yoktur.</summary>
    // ---- Silah Kimligi (yol haritasi 1B): kutu gorunur, kip dogru, cokgen sayisi, eksenler 0..1, tek cumle ----

    private static List<object> identityRows;

    private static void IdentityCheck(string name, WeaponIdentityBox box, WeaponIdentityBox.ViewMode mode, int series)
    {
        bool shown = box != null && box.gameObject.activeInHierarchy;
        WeaponIdentityChart chart = box != null ? box.Chart : null;
        bool axesOk = chart != null && chart.SeriesCount == series;
        var axes = new List<string>();
        for (int i = 0; axesOk && i < chart.SeriesCount; i++)
        {
            float[] a = chart.SeriesAxes(i);
            axesOk &= a != null && a.Length == WeaponIdentityMath.AxisCount && a.All(v => v >= 0f && v <= 1f);
            if (a != null) axes.Add(string.Join(" ", a.Select(v => v.ToString("F2", System.Globalization.CultureInfo.InvariantCulture))));
        }
        string sentence = box != null ? box.Sentence : string.Empty;
        identityRows?.Add(new Dictionary<string, object>
        {
            ["adim"] = name, ["kip"] = box != null ? box.Mode.ToString() : "yok", ["eksenler"] = axes,
            ["catlak"] = chart != null ? chart.CrackAxis : -1, ["cumle"] = sentence,
        });
        Check("kimlik:" + name, shown && box.Mode == mode && axesOk && sentence.Length > 10 && sentence.Length < 200,
            (box != null ? box.Mode.ToString() : "yok") + " | " + string.Join(" / ", axes) + " | " + sentence);
    }

    /// <summary>Yan sutunu kutuya kaydirip pencerenin goruntusunu alir (kutu listenin altinda kalabilir).</summary>
    private static IEnumerator ShotAside(Component window, Component box, string name)
    {
        UnityEngine.UI.ScrollRect scroll = box != null ? box.GetComponentInParent<UnityEngine.UI.ScrollRect>() : null;
        float keep = scroll != null ? scroll.verticalNormalizedPosition : 1f;
        if (scroll != null)
        {
            Canvas.ForceUpdateCanvases();
            RectTransform content = scroll.content, view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            float overflow = content.rect.height - view.rect.height;
            RectTransform br = (RectTransform)box.transform;
            float top = -br.anchoredPosition.y - br.rect.height * (1f - br.pivot.y) - 8f; // kutunun ust kenari, icerik tepesinden
            scroll.verticalNormalizedPosition = overflow > 1f ? Mathf.Clamp01(1f - top / overflow) : 1f;
        }
        yield return Seconds(0.5); // cokgen gecisi bitsin
        yield return ShotPanel(window, name);
        if (scroll != null) scroll.verticalNormalizedPosition = keep;
    }

    private static IEnumerator ShotPanel(Component inside, string name, int width = 1600, int height = 900)
    {
        Canvas canvas = inside != null ? inside.GetComponentInParent<Canvas>(true) : null;
        if (canvas == null) yield break;
        canvas = canvas.rootCanvas;
        RenderMode mode = canvas.renderMode;
        var camera = new GameObject("MenuShotCamera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0f, 5000f, 0f);
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.10f, 0.09f, 0.13f);
        camera.targetTexture = new RenderTexture(width, height, 24);
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 5f;
        for (int i = 0; i < 3; i++) yield return null;
        Canvas.ForceUpdateCanvases();
        AssetStudioCapture.CaptureCamera(camera, width, height, Shots + "/" + name + ".png", 0);
        canvas.renderMode = mode;
        canvas.worldCamera = null;
        RenderTexture target = camera.targetTexture;
        camera.targetTexture = null;
        Object.Destroy(camera.gameObject);
        Object.Destroy(target);
        for (int i = 0; i < 3; i++) yield return null;
    }

    /// <summary>Panel acilir; 1. Esc yalniz paneli kapatmali, 2. Esc duraklatmayi acmali, 3. Esc onu kapatmali.</summary>
    private static IEnumerator EscCycle(string name, Func<Object> find, Action open, List<object> rows)
    {
        for (int round = 1; round <= 2; round++)
        {
            string id = name + "#" + round;
            Object panel = find();
            if (panel == null)
            {
                rows.Add(id + " | sahnede yok");
                yield break;
            }
            open();
            for (int i = 0; i < 8; i++) yield return null;
            string s0 = MenuState(panel);
            bool opened = Equals(Read(panel, "isOpen"), true);
            if (round == 1 && id.StartsWith("hub1/") && panel is Component view)
            {
                // Tuval panelin ustunde de altinda da (calisma aninda kurulan paneller) olabilir.
                Component inside = view.GetComponentInParent<Canvas>(true) != null ? view : view.GetComponentInChildren<Canvas>(true);
                yield return ShotPanel(inside, "menu_" + id.Substring(5, id.Length - 7));
            }
            yield return Esc();
            string s1 = MenuState(panel);
            bool first = !Equals(Read(panel, "isOpen"), true) && !PauseOpen && !ModalUIManager.HasOpenModal && Time.timeScale == 1f;
            yield return Esc();
            string s2 = MenuState(panel);
            bool second = PauseOpen && Time.timeScale == 0f;
            yield return Esc();
            string s3 = MenuState(panel);
            bool third = !PauseOpen && Time.timeScale == 1f
                && (GameManager.Instance == null || GameManager.Instance.CurrentState == GameManager.GameState.Menu); // Hub savas durumuna gecmez
            rows.Add(id + " | acik: " + s0 + " | 1.Esc: " + s1 + " | 2.Esc: " + s2 + " | 3.Esc: " + s3);
            Check("panelAcildi:" + id, opened, s0);
            Check("escYalnizPaneliKapatir:" + id, first, s1);
            Check("ikinciEscDuraklatir:" + id, second, s2);
            Check("ucuncuEscDevamEder:" + id, third, s3);
            // Sonraki deneme temiz baslasin (hatali durum bir sonrakini bozmasin); denetimler yukarida yazildi.
            if (PauseOpen) PauseManager.Instance.ResumeGame();
            yield return Seconds(0.3);
        }
    }

    private static IEnumerator HubPanels(string when, List<object> rows)
    {
        // Egitim Alani halkasi (3C) Hub'i yalniz oyuncu halkaya yuruyunce dovus durumuna alir; halkanin icinde dogmak almaz.
        // Eski Hub dogusu halkaya 1,6 birim: Hub'a donen oyuncu halkada dogar (entegrasyon bulgusu 2026-12-05).
        TrainingArea ring = Find<TrainingArea>();
        PlayerCombat pc = Player();
        if (ring != null && pc != null)
        {
            float d = Vector2.Distance(pc.transform.position, ring.transform.position);
            rows.Add(when + " | oyuncu-halka " + d.ToString("0.00") + " (" + pc.transform.position + " / " + ring.transform.position + ")");
            Check("hubDogusDovusAcmaz:" + when, GameManager.Instance == null || GameManager.Instance.CurrentState == GameManager.GameState.Menu,
                "halka " + d.ToString("0.00") + ", " + MenuState(null));
        }
        HubManager hub = Find<HubManager>();
        yield return EscCycle(when + "/magaza", () => Find<ShopUI>(), () => hub.OpenShop(), rows);
        yield return EscCycle(when + "/demirci", () => Find<BlacksmithUI>(), () => hub.OpenBlacksmith(), rows);
        yield return EscCycle(when + "/nabiz", () =>
        {
            if (Find<NabizOdasiPanel>() == null) // ilk Open kurar; kurulunca kapatilip denemeye temiz girilir
            {
                NabizOdasiPanel.Open();
                Call(Find<NabizOdasiPanel>(), "Close");
            }
            return Find<NabizOdasiPanel>();
        }, () => NabizOdasiPanel.Open(), rows);
        yield return EscCycle(when + "/kalip", () => Find<KalipDefteriPanel>(), () => Call(Find<KalipDefteriPanel>(), "TryOpen"), rows);
        yield return EscCycle(when + "/karakter", () => Find<StatsPanel>(), () => Call(Find<StatsPanel>(), "OpenPanel"), rows);
        yield return EscCycle(when + "/beceriAgaci", () => Find<SkillTreePanel>(), () => SkillTreePanel.OpenPanel(false), rows);
    }

    private static bool OldDeathMenuVisible() =>
        Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Any(r => r.name == "GameOverPanel");

    private static IEnumerator Die()
    {
        keepAlive = false;
        double limit = EditorApplication.timeSinceStartup + 15.0;
        while (Player() != null && !Player().IsDead && EditorApplication.timeSinceStartup < limit)
        {
            Player().TakeDamage(100000f);
            yield return null;
        }
    }

    private static IEnumerator MenusScenario()
    {
        report["schema"] = "tb.menus/1";
        var rows = new List<object>();
        report["escDenemeleri"] = rows;
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        Check("kayitKlasoruAyri", IsSafeName(Path.GetFileName((string)typeof(SaveManager).GetProperty("SaveDirectory", Hidden).GetValue(SaveManager.Instance))));

        // 1) Savas sahnesinden Hub'a (PauseManager'in hangi sahneden geldigi guncelleme sirasini degistirebilir).
        SceneManager.LoadScene("Hub");
        yield return Until(() => Find<HubManager>() != null, 15);
        yield return Seconds(1.5);
        yield return HubPanels("hub1", rows);

        // 2) Ayarlar: Esc ayarlari kapatir, duraklatma acik kalir; sonraki Esc oyunu surdurur.
        PauseManager.Instance.PauseGame();
        yield return null;
        TempoPausePanel pause = TempoPausePanel.Instance;
        TempoSettingsPanel.Toggle(pause.GetComponentInChildren<Canvas>(true));
        for (int i = 0; i < 8; i++) yield return null;
        bool settingsOpen = pause.IsSettingsOpen;
        yield return Esc();
        Check("ayarlarEscDuraklatmaKalir", settingsOpen && !pause.IsSettingsOpen && PauseOpen, "acildi " + settingsOpen + ", duraklatma " + PauseOpen);
        yield return Esc();
        Check("ayarlarSonrasiEscSurdurur", !PauseOpen && Time.timeScale == 1f);
        if (PauseOpen) PauseManager.Instance.ResumeGame();

        // 2b) Magaza dugmeyle kapaninca da oyun surer; pencere acikken sahne degisirse kilit ve donma kalmaz.
        Find<HubManager>().OpenShop();
        for (int i = 0; i < 8; i++) yield return null;
        bool shopPaused = Time.timeScale == 0f && ModalUIManager.HasOpenModal;
        Find<ShopUI>().CloseShop();
        for (int i = 0; i < 8; i++) yield return null;
        Check("magazaDugmeyleKapaninca", shopPaused && Time.timeScale == 1f && !ModalUIManager.HasOpenModal, MenuState(Find<ShopUI>()));
        Find<HubManager>().OpenShop();
        for (int i = 0; i < 8; i++) yield return null;
        Find<HubManager>().OpenBlacksmith();
        for (int i = 0; i < 8; i++) yield return null;
        Check("ikinciPencereGorunurKalmaz", !Find<BlacksmithUI>().IsOpen && !Find<BlacksmithUI>().gameObject.activeInHierarchy && Find<ShopUI>().IsOpen);
        SceneManager.LoadScene("Hub");
        yield return Seconds(1.5);
        Check("pencereAcikkenSahneDegisti", !ModalUIManager.HasOpenModal && !GamePause.IsPaused && !EscapeRouter.HasOpenPanel && Time.timeScale == 1f,
            "modal " + ModalUIManager.HasOpenModal + ", hiz " + Time.timeScale);

        // 2c) Duraklatmada baska ekran acilmaz; duraklatma acikken sahne degisirse menu ustte kalmaz; ana menude acilmaz.
        yield return Esc();
        bool paused = PauseOpen;
        Call(Find<StatsPanel>(), "OpenPanel");
        yield return null;
        Check("duraklatmadaIstatistikAcilmaz", paused && Equals(Read(Find<StatsPanel>(), "isOpen"), false));
        SceneManager.LoadScene("MainMenu");
        yield return Until(() => SceneManager.GetActiveScene().name == "MainMenu", 15);
        yield return Seconds(1.0);
        Check("sahneDegisinceDuraklatmaKapanir", !PauseOpen && Time.timeScale == 1f);
        yield return Esc();
        Check("anaMenudeDuraklatmaAcilmaz", !PauseOpen && Time.timeScale == 1f, MenuState(null));
        SceneManager.LoadScene("Hub");
        yield return Until(() => Find<HubManager>() != null, 15);
        yield return Seconds(1.5);

        // 3) Gercek kosu, olum: eski menu kac karede gorunuyor, olumden sonra Esc ne yapiyor?
        Find<HubManager>().StartRun();
        yield return Until(() => RoomManager.Instance != null && Player() != null, 20);
        yield return Seconds(1.5);
        LevelManager.Instance.LoadNextLevel(); // ikinci oda: yoneticilerin kopyalari kendini silmeli
        yield return Seconds(2.5);
        yield return Until(() => RoomManager.Instance != null && Player() != null, 20);
        int owners = Object.FindObjectsByType<GameOverManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        Check("olumunTekSahibi", owners == 1 && GameOverManager.Instance != null, owners);
        int runsBefore = SaveManager.Instance.data.totalRunsPlayed;
        yield return Die();
        Check("oyuncuOldu", Player() == null || Player().IsDead);
        yield return Esc();
        Check("olumdenSonraEscDuraklatmaz", !PauseOpen && GameManager.Instance.CurrentState == GameManager.GameState.GameOver,
            "duraklatma " + PauseOpen + ", durum " + GameManager.Instance.CurrentState);
        if (PauseOpen) PauseManager.Instance.ResumeGame();
        if (GameManager.Instance.CurrentState != GameManager.GameState.GameOver) GameManager.Instance.SetState(GameManager.GameState.GameOver);

        int oldFrames = 0, frames = 0;
        double until = EditorApplication.timeSinceStartup + 6.0;
        while (EditorApplication.timeSinceStartup < until)
        {
            frames++;
            if (OldDeathMenuVisible()) oldFrames++;
            yield return null;
        }
        report["olumEkraniKare"] = frames;
        report["eskiMenuGorunenKare"] = oldFrames;
        Check("eskiOlumMenusuHicGorunmedi", oldFrames == 0, oldFrames + "/" + frames);
        Check("olumKosuSayildi", SaveManager.Instance.data.totalRunsPlayed == runsBefore + 1, runsBefore + " -> " + SaveManager.Instance.data.totalRunsPlayed);
        Check("raporAcikkenOyunDurur", Time.timeScale == 0f && GameManager.Instance.CurrentState == GameManager.GameState.GameOver, MenuState(null));
        Call(Find<StatsPanel>(), "OpenPanel");
        yield return null;
        Check("raporArkasindaIstatistikAcilmaz", Equals(Read(Find<StatsPanel>(), "isOpen"), false) && !ModalUIManager.HasOpenModal);
        yield return Esc();
        Check("rapordaEscDuraklatmaz", !PauseOpen && Time.timeScale == 0f, MenuState(null));
        GameObject canvas = GameObject.Find("SavasinYankilariCanvas");
        UnityEngine.UI.Button[] buttons = canvas != null ? canvas.GetComponentsInChildren<UnityEngine.UI.Button>(false) : new UnityEngine.UI.Button[0];
        string[] labels = buttons.Select(b => b.GetComponentInChildren<TMPro.TMP_Text>(true)).Where(x => x != null).Select(x => x.text).ToArray();
        report["raporDugmeleri"] = labels.Select(x => (object)x).ToList();
        yield return ShotPanel(canvas != null ? canvas.transform : null, "menu_olum_raporu");
        Check("yeniRaporGeldi", canvas != null && labels.Length >= 2, string.Join(" | ", labels));
        Check("eskiOzetDugmesiYok", !labels.Any(x => x.ToLowerInvariant().Contains("eski")), string.Join(" | ", labels));
        // 4) Rapordan Hub'a donus ve panellerin ikinci turu (sahne gecisinden sonra).
        UnityEngine.UI.Button hubButton = buttons.FirstOrDefault(b => b.GetComponentInChildren<TMPro.TMP_Text>(true)?.text.StartsWith("Hub") == true);
        if (hubButton != null) hubButton.onClick.Invoke();
        else
        {
            GameOverManager over = Find<GameOverManager>();
            if (over != null) over.RetryRun();
        }
        yield return Until(() => SceneManager.GetActiveScene().name == "Hub" && Find<HubManager>() != null, 15);
        yield return Seconds(1.5);
        Check("raporDugmesiyleHubaDonuldu", hubButton != null && SceneManager.GetActiveScene().name == "Hub" && Time.timeScale == 1f, Time.timeScale);
        PlayerController mover = Object.FindAnyObjectByType<PlayerController>();
        Check("hubdaKilitKalmadi", !ModalUIManager.HasOpenModal && !GamePause.IsPaused && (mover == null || mover.canMove), MenuState(null));
        yield return HubPanels("hub2", rows);

        // 5) Rapor yoksa ayni ekran ozetsiz acilir ve dugmesi calisir (eski menuye donulmez).
        Find<HubManager>().StartRun();
        yield return Until(() => RoomManager.Instance != null && Player() != null, 20);
        yield return Seconds(1.5);
        GamePause.Hold(GameOverManager.Instance);
        bool shown = SavasinYankilariPanel.ShowRunEnd(GameOverManager.Instance, false);
        yield return Seconds(0.8);
        GameObject plain = GameObject.Find("SavasinYankilariCanvas");
        string[] texts = plain != null ? plain.GetComponentsInChildren<TMPro.TMP_Text>(false).Select(x => x.text).ToArray() : new string[0];
        yield return ShotPanel(plain != null ? plain.transform : null, "menu_olum_ozetsiz");
        Check("ozetsizEkranAcildi", shown && texts.Any(x => x.Contains("hazırlanamadı")) && !texts.Any(x => x.StartsWith("Ganimet")), string.Join(" | ", texts));
        UnityEngine.UI.Button menuButton = plain != null ? plain.GetComponentsInChildren<UnityEngine.UI.Button>(false)
            .FirstOrDefault(b => b.GetComponentInChildren<TMPro.TMP_Text>(true)?.text == "Ana Menü") : null;
        if (menuButton != null) menuButton.onClick.Invoke();
        yield return Until(() => SceneManager.GetActiveScene().name == "MainMenu", 15);
        yield return Seconds(1.0);
        Check("ozetsizEkranDugmesiCalisti", menuButton != null && SceneManager.GetActiveScene().name == "MainMenu" && Time.timeScale == 1f && !GamePause.IsPaused);
        // K-arayuz K24 (M22): Skill Tree'de cift tiklama bugunku "Satin al" yolundan gecer (SkillTreePanel.Buy ->
        // SkillTreeManager.Unlock); tek tik yalniz secer; acilamayan dugumde, plan kipinde ve yalniz inceleme kipinde durum
        // degismez. Tiklamalar dugumun kendi isaretci olayindan verilir (ayni karede iki tik: sure olcumu kareye bagli kalmaz).
        // Blok agacin durumunu geri yukler ve senaryoyu buldugu sahnede (MainMenu) birakir.
        SceneManager.LoadScene("Hub");
        yield return Until(() => SceneManager.GetActiveScene().name == "Hub" && Find<HubManager>() != null && SkillTreeManager.Instance != null, 15);
        yield return Seconds(1.5);
        SkillTreeManager k24Trees = SkillTreeManager.Instance;
        SkillTreePanel k24Panel = Find<SkillTreePanel>();
        string k24Tree = null;
        List<PerkDef> k24Free = null;
        if (k24Trees != null)
        {
            k24Trees.State.Ensure();
            foreach (string k24Candidate in SkillTreeIds.BaseTrees)
            {
                // Alinmamis, bu dalgada etkin iki Temel perk ve iki puanlik seviye payi olan ilk temel agac.
                List<PerkDef> k24Open = PerkCatalog.Select(k24Candidate, PerkKind.Temel).Where(k24d => k24Trees.IsPerkLive(k24d.id) && !k24Trees.Has(k24d.id)).ToList();
                if (k24Open.Count < 2 || k24Trees.GetSpentPoints(k24Candidate) + 2 > SkillXpCurve.MaxLevel) continue;
                k24Tree = k24Candidate;
                k24Free = k24Open;
                break;
            }
        }
        Check("k24:hazirlik", k24Panel != null && k24Tree != null, "panel " + (k24Panel != null) + ", agac " + (k24Tree ?? "yok"));
        if (k24Panel != null && k24Tree != null)
        {
            SkillTreeEntry k24Entry = k24Trees.State.BaseEntry(k24Tree);
            int k24Level = k24Entry.level, k24Xp = k24Entry.xp;
            string k24Spec = k24Entry.activeSpecId;
            var k24Perks = new List<string>(k24Entry.unlockedPerkIds);
            string k24A = k24Free[0].id, k24B = k24Free[1].id;
            MethodInfo k24OpenSeal = typeof(SkillTreePanel).GetMethod("OpenSeal", Hidden);
            // Bos puan: seviye = harcanan + istenen (puan saklanmaz, seviyeden turetilir). Sonda eski seviye geri yazilir.
            void K24Points(int k24Wanted)
            {
                k24Entry.level = k24Trees.GetSpentPoints(k24Tree) + k24Wanted;
                k24Entry.xp = SkillXpCurve.XpForLevel(k24Entry.level);
            }
            string K24State() => string.Join(",", k24Entry.unlockedPerkIds) + " | bos puan " + k24Trees.GetAvailablePoints(k24Tree);
            string K24Status() => Read(k24Panel, "status") as string ?? string.Empty;
            void K24Click(PerkNodeView k24Target) => k24Target.OnPointerClick(
                new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                    { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left });

            SkillTreePanel.OpenPanel(true);
            for (int k24i = 0; k24i < 8; k24i++) yield return null;
            k24OpenSeal.Invoke(k24Panel, new object[] { Array.IndexOf(SkillTreeIds.AllTrees, k24Tree) });
            for (int k24i = 0; k24i < 4; k24i++) yield return null;
            PerkNodeView[] k24Nodes = Object.FindObjectsByType<PerkNodeView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            PerkNodeView k24NodeA = k24Nodes.FirstOrDefault(k24n => k24n.PerkId == k24A), k24NodeB = k24Nodes.FirstOrDefault(k24n => k24n.PerkId == k24B);
            bool k24Ready = Equals(Read(k24Panel, "isOpen"), true) && Equals(Read(k24Panel, "editable"), true) && k24NodeA != null && k24NodeB != null;
            Check("k24:panelDuzenlemeAcik", k24Ready, MenuState(k24Panel) + ", dugum " + (k24NodeA != null) + "/" + (k24NodeB != null));
            if (k24Ready)
            {
                K24Points(2);
                string k24Before = K24State();

                K24Click(k24NodeA);
                float k24At = Time.unscaledTime;
                yield return Until(() => Time.unscaledTime - k24At > PerkDoubleClick.WindowSeconds + 0.1f, 10);
                Check("k24:tekTikAcmaz", K24State() == k24Before && (Read(k24Panel, "ctx") as SealContext)?.selectedId == k24A, K24State());

                // Onceki tikin suresi doldu: bu tik yeniden ilk tiktir; ikincisi baska dugume denk gelir.
                K24Click(k24NodeA);
                K24Click(k24NodeB);
                yield return null;
                Check("k24:ikinciTikBaskaDugumdeAcmaz", K24State() == k24Before, K24State());

                K24Click(k24NodeA);
                K24Click(k24NodeA);
                yield return null;
                yield return null;
                Check("k24:ciftTikAcar", k24Trees.Has(k24A) && !k24Trees.Has(k24B), K24State() + " | " + K24Status());
                Check("k24:ciftTikPuanDuser", k24Trees.GetAvailablePoints(k24Tree) == 2 - SkillTreeRules.Cost(PerkKind.Temel), K24State());

                string k24Owned = K24State();
                K24Click(k24NodeA);
                K24Click(k24NodeA);
                yield return null;
                Check("k24:acikDugumdeCiftTikDegistirmez",
                    K24State() == k24Owned && K24Status().EndsWith(SkillTreeUiText.ReasonText(UnlockReason.AlreadyUnlocked)), K24State() + " | " + K24Status());

                K24Points(0);
                string k24Poor = K24State();
                K24Click(k24NodeB);
                K24Click(k24NodeB);
                yield return null;
                Check("k24:puaniYetmeyenDugumdeCiftTikDegistirmez",
                    K24State() == k24Poor && K24Status().EndsWith(SkillTreeUiText.ReasonText(UnlockReason.NotEnoughPoints)), K24State() + " | " + K24Status());

                K24Points(1);
                string k24Rich = K24State();
                Call(k24Panel, "TogglePlanMode"); // plan kipi: tik plana ekler/cikarir, puan harcanmaz (iki tik plani eski haline getirir)
                K24Click(k24NodeB);
                K24Click(k24NodeB);
                yield return null;
                Call(k24Panel, "TogglePlanMode");
                Check("k24:planKipindeCiftTikAcmaz", K24State() == k24Rich, K24State() + " | " + K24Status());

                Call(k24Panel, "Close");
                for (int k24i = 0; k24i < 6; k24i++) yield return null;
                SkillTreePanel.OpenPanel(false); // yalniz inceleme: Hub disindaki panelle ayni kip
                for (int k24i = 0; k24i < 8; k24i++) yield return null;
                k24OpenSeal.Invoke(k24Panel, new object[] { Array.IndexOf(SkillTreeIds.AllTrees, k24Tree) });
                for (int k24i = 0; k24i < 4; k24i++) yield return null;
                bool k24ReadOnly = Equals(Read(k24Panel, "isOpen"), true) && Equals(Read(k24Panel, "editable"), false);
                K24Click(k24NodeB);
                K24Click(k24NodeB);
                yield return null;
                Check("k24:incelemeKipindeCiftTikAcmaz", k24ReadOnly && K24State() == k24Rich, K24State() + " | " + K24Status());
            }

            if (Equals(Read(k24Panel, "isOpen"), true)) Call(k24Panel, "Close");
            for (int k24i = 0; k24i < 6; k24i++) yield return null;
            k24Entry.unlockedPerkIds.Clear();
            k24Entry.unlockedPerkIds.AddRange(k24Perks);
            k24Entry.activeSpecId = k24Spec;
            k24Entry.level = k24Level;
            k24Entry.xp = k24Xp;
            k24Trees.MarkDirty();
            bool k24Saved = k24Trees.SaveIfDirty();
            k24Trees.RefreshActivePerks();
            Check("k24:durumGeriYuklendi", k24Saved && !k24Trees.Has(k24A) && !k24Trees.Has(k24B) && k24Trees.GetLevel(k24Tree) == k24Level
                && !ModalUIManager.HasOpenModal && !GamePause.IsPaused && Time.timeScale == 1f, K24State() + " | " + MenuState(k24Panel));
        }
        SceneManager.LoadScene("MainMenu");
        yield return Until(() => SceneManager.GetActiveScene().name == "MainMenu", 15);
        yield return Seconds(1.0);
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
        string output = ProductionReview ? ProductionReport : ReportPath;
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        File.WriteAllText(output, AssetStudioShowcase.ToJson(report, 0));
        AssetStudioCapture.Result(AssetStudioShowcase.ToJson(new Dictionary<string, object>
        {
            ["step"] = "gameplay-look", ["ok"] = ok, ["completed"] = completed, ["checks"] = checks.Count,
            ["failed"] = failed, ["errors"] = errors, ["report"] = output
        }, -1));
        EditorApplication.Exit(ok ? 0 : 3);
    }
}
