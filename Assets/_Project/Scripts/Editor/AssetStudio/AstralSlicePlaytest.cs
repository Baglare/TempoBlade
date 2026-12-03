using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Dilimin Play Mode kaniti (yalniz IZOLE kopya, batchmode):
///   isolated.py run --method AstralSlicePlaytest.StartBatch --no-quit --expect-result -- -tbSlicePlay [-tbSliceShots] [-tbSliceVideo]
///
/// Eylemler sanal klavye ve fareden (AstralSliceInputRig) Input System olayi olarak gelir: WASD, sol/sag tik, Sol Shift;
/// nisan fareyledir. Bot dovusmedigi anda arena ortasina yurur. Dusman uyarisina (OnAttackTelegraphedDetailed) gore sirayla Parry, Dash ve Clash (Iblis'te Kanli Kabul) denenir. Sonuclar
/// CombatFact olgularindan sayilir; denenen eylem sayisi basari sayilmaz.
/// Test duzenegi: oyuncunun cani her kare doldurulur (olum denemesine kadar) ve zaman kare basina 1/60 sn'dir. Bu yuzden
/// CPU kare suresi gercek oynanis olcumu DEGILDIR; raporda kosullariyla yazilir.
/// </summary>
[InitializeOnLoad]
public static class AstralSlicePlaytest
{
    private const string Flag = "-tbSlicePlay";
    public const string ReportPath = "Docs/AssetStudio/raporlar/slice-playtest.json";
    private const string ShotFolder = "Docs/AssetStudio/onizleme/unity/dilim/tur2";
    private static readonly Vector2 HomePoint = new Vector2(0f, -1f);
    private const int Fps = 60;
    private const double TimeoutSeconds = 1400.0;

    private sealed class Pending
    {
        public EnemyBase source;
        public float hitAt;
        public int action; // 0 Parry/Kanli Kabul, 1 Dash, 2 Clash
    }

    private static IEnumerator routine;
    private static double startedAt;
    private static bool finished;
    private static bool keepAlive = true;
    private static bool autoFight;
    private static int responseIndex;
    private static int errorCount, warningCount;
    private static float nextAttackAt;
    private static int lastDriveFrame = -1;
    private static int attacksStarted, parriesStarted, dashesStarted;
    private static PlayerCombat subscribed;
    private static PlayerCombat player;
    private static readonly Dictionary<string, object> report = new Dictionary<string, object>();
    private static readonly SortedDictionary<string, int> facts = new SortedDictionary<string, int>();
    private static readonly SortedDictionary<string, int> requests = new SortedDictionary<string, int>();
    private static readonly SortedDictionary<string, int> warnings = new SortedDictionary<string, int>();
    private static readonly List<object> errorSamples = new List<object>();
    private static readonly List<object> notes = new List<object>();
    private static readonly List<object> checks = new List<object>();
    private static readonly List<object> shots = new List<object>();
    private static readonly HashSet<EnemyBase> watched = new HashSet<EnemyBase>();
    private static readonly List<Pending> pending = new List<Pending>();

    static AstralSlicePlaytest()
    {
        if (!Application.isBatchMode || !HasArg(Flag)) return;
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) Begin(); };
        Application.logMessageReceived += OnLog;
        if (EditorApplication.isPlaying) Begin();
    }

    public static void StartBatch()
    {
        if (!Application.isBatchMode || !HasArg(Flag))
        {
            Debug.LogError("AstralSlicePlaytest yalniz batchmode'da ve " + Flag + " argumaniyla calisir.");
            EditorApplication.Exit(1);
            return;
        }
        EditorSceneManager.OpenScene(SliceRoot.ScenePath, OpenSceneMode.Single);
        // StartSceneBootstrap, MainMenu ayarini delayCall ile yapar ve -executeMethod ondan once calisabilir. Bu yuzden
        // bekleyen cagrilar bittikten sonra ayni anda dilime cevrilir ve Play'e girilir (oturum durumu; dosyaya yazilmaz).
        int ticks = 0;
        EditorApplication.CallbackFunction enter = null;
        enter = () =>
        {
            if (++ticks < 10) return;
            EditorApplication.update -= enter;
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SliceRoot.ScenePath);
            SessionState.SetString(AssetPrintKey, string.Join("\n", AssetPrint().Select(p => p.Key + "|" + p.Value)));
            EditorApplication.EnterPlaymode();
        };
        EditorApplication.update += enter;
    }

    private const string AssetPrintKey = "AstralSlicePlaytest.AssetPrint";

    /// <summary>
    /// AstralSlice altindaki butun malzeme, .asset ve alt varliklarin BELLEKTEKI icerigi (kaydedilmemis degisiklik de gorunur).
    /// Sahne ve prefab dosyalari diskte ayrica karsilastirilir (full2.sh). Varlik yuklenir, degistirilmez ve kaydedilmez.
    /// </summary>
    private static SortedDictionary<string, string> AssetPrint()
    {
        var map = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string path in AssetDatabase.FindAssets("t:Object", new[] { "Assets/_Project/AstralSlice" })
                     .Select(AssetDatabase.GUIDToAssetPath).Distinct())
        {
            if (!path.EndsWith(".mat", StringComparison.Ordinal) && !path.EndsWith(".asset", StringComparison.Ordinal)) continue;
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(all[i], out string _, out long id);
                map[path + "#" + id] = Hash128.Compute(EditorJsonUtility.ToJson(all[i])).ToString();
            }
        }
        return map;
    }

    /// <summary>
    /// T4 gorunumune GIRILIR ve cikilir, sonra iceriklerin Play oncesiyle ayni oldugu denetlenir. Gameplay gecisinden sonra
    /// tekrar cagrilir. Baslangic izi yoksa ya da bossa denetim dusuktur.
    /// </summary>
    private static bool CompareAssets(string when)
    {
        var before = new Dictionary<string, string>();
        foreach (string line in SessionState.GetString(AssetPrintKey, "").Split('\n'))
        {
            int cut = line.LastIndexOf('|');
            if (cut > 0) before[line.Substring(0, cut)] = line.Substring(cut + 1);
        }
        SortedDictionary<string, string> now = AssetPrint();
        List<object> changed = before.Where(p => now.TryGetValue(p.Key, out string v) && v != p.Value).Select(p => (object)p.Key).ToList();
        List<object> missing = before.Keys.Where(k => !now.ContainsKey(k)).Select(k => (object)k).ToList();
        List<object> added = now.Keys.Where(k => !before.ContainsKey(k)).Select(k => (object)k).ToList();
        bool same = before.Count > 0 && changed.Count == 0 && missing.Count == 0 && added.Count == 0;
        report["assetMemory_" + when] = new Dictionary<string, object>
        {
            ["compared"] = before.Count, ["changed"] = changed, ["missing"] = missing, ["added"] = added
        };
        foreach (object path in changed) notes.Add("Play bellekte degistirdi (" + when + "): " + path);
        return same;
    }

    private static IEnumerable AssetChecks()
    {
        AstralTempoDriver driver = AstralTempoDriver.Instance;
        Check("t4OncesiSurucuVar", driver != null);
        if (driver == null) yield break;
        float peak = 0f;
        try
        {
            SliceState.previewT4 = true;
            SliceRoot.Instance.NotifyLook();
            driver.SetTaskinPreviewRemaining(0.6f); // kapsama degeri gercekten yazilsin (render-vfx testiyle ayni yol)
            for (int f = 0; f < 150; f++)
            {
                foreach (object o in Frames(1)) yield return o;
                peak = Mathf.Max(peak, driver.Eclipse);
            }
            if (HasArg("-tbSliceShots")) Shot("varlik_T4");
        }
        finally
        {
            SliceState.previewT4 = false;
            if (SliceRoot.Instance != null) SliceRoot.Instance.NotifyLook();
        }
        foreach (object o in Frames(150)) yield return o;
        Check("t4GercektenGirildi", peak > 0.5f);
        report["t4EclipsePeak"] = peak;
        Check("varlikBellekteAyni_T4", CompareAssets("T4sonrasi"));
    }

    private static void Begin()
    {
        if (routine != null) return;
        startedAt = EditorApplication.timeSinceStartup;
        // Bu test menzil ciziminin mekanikle ayni oldugunu olcer: menzil gorunur zorlanir (kalici ayara dokunulmaz).
        AttackRangeDisplay.Override = true;
        CombatCore.AddFactListener(OnFact);
        routine = Scenario();
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (finished) return;
        Pace();
        try
        {
            if (EditorApplication.timeSinceStartup - startedAt > TimeoutSeconds)
            {
                notes.Add("zaman asimi");
                Finish(false);
                return;
            }
            // Bot surucusu bolumlerin disinda calisir: istisnasi butun turu bitirmez, ama denetim duser (tur ok=false).
            try
            {
                Drive();
            }
            catch (Exception e)
            {
                if (driveErrors++ == 0)
                {
                    Debug.LogException(e);
                    Check("botSurucusuIstisnasiz", false);
                }
                SliceRoot alive = SliceRoot.Instance;
                player = alive != null ? alive.Player : null;
            }
            report["driveErrors"] = driveErrors;
            if (!routine.MoveNext()) Finish(true);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            notes.Add("surucu istisnasi: " + e.Message);
            Finish(false);
        }
    }

    private static int driveErrors;

    private static void OnLog(string text, string stack, LogType type)
    {
        if (text != null && text.StartsWith("TB_RESULT")) return;
        if (type == LogType.Warning)
        {
            warningCount++;
            Count(warnings, text != null && text.Length > 160 ? text.Substring(0, 160) : text ?? "");
            return;
        }
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        errorCount++;
        string at = (stack ?? "").Split('\n').FirstOrDefault(l => l.Trim().Length > 0);
        if (errorSamples.Count < 20) errorSamples.Add("[" + type + "] " + text + " @ " + at);
    }

    private static void OnFact(CombatFact f)
    {
        if (f.IsPrimary) Count(facts, f.kind.ToString());
    }

    // ------------------------------------------------------------------ otomatik oyuncu

    private static void Drive()
    {
        if (player == null || player.IsDead || !Application.isPlaying) return;
        if (Time.frameCount == lastDriveFrame) return;
        lastDriveFrame = Time.frameCount;
        Subscribe();
        AstralSliceInputRig.Pair(player.gameObject);
        if (keepAway)
        {
            foreach (EnemyBase e in EnemyBase.ActiveEnemies)
                if (e != null && !e.IsDying && e != dummy && e != deathTarget) e.transform.position = new Vector3(-13.5f, 1.5f, e.transform.position.z);
        }
        if (dummy != null && !dummy.IsDying)
        {
            EnemyHealthField.SetValue(dummy, 1000000f);
            if (Time.frameCount % 10 == 0) dummy.Stun(0.5f);
            Vector3 p = player.transform.position;
            dummy.transform.position = new Vector3(p.x + 1.3f, p.y, dummy.transform.position.z);
        }
        if (player.currentHealth < lastHealth - 0.01f) lastHurtAt = Time.time;
        if (keepAlive) player.currentHealth = player.maxHealth;
        lastHealth = player.currentHealth;
        if (keepAlive && GameFeelDirector.Instance != null)
            typeof(GameFeelDirector).GetField("lastHealth", Private).SetValue(GameFeelDirector.Instance, player.currentHealth);
        if (autoFight)
        {
            Fight();
            SampleSpeeds();
            SampleAlignment();
            SampleStrikeAngles();
            SampleClipWatches();
            ContactShots();
            if (clashShotsLeft > 0 && HasArg("-tbSliceShots"))
                Shot($"dogalClash_{naturalClashes.Count:00}_{3 - clashShotsLeft--}");
        }
        else
        {
            speedBefore.Clear(); // olcum turlari arasindaki isinlanma hiz sayilmasin
            walkers.Clear();
        }
        AstralSliceInputRig.Flush();
    }

    /// <summary>Goruntu turlarinda: her saldiriya savunma, vurusa az istek, ortaya yakin durus. Bot basarisi iddiasi degildir.</summary>
    private static bool cautious;
    /// <summary>Hareket ve parlaklik olcumunde dusmanlar her kare arenanin uzak kenarinda tutulur (yalniz test).</summary>
    private static bool keepAway;
    private static bool dodging;
    /// <summary>Kombo olcumunun hedefi: her kare sabitlenir, sersemletilir ve cani doldurulur (iska kurali komboyu kesmesin).</summary>
    private static EnemyBase dummy;
    private static EnemyBase deathTarget;
    private static readonly System.Reflection.FieldInfo EnemyHealthField = typeof(EnemyBase).GetField("currentHealth",
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
    private static float lastHealth;
    private static float lastHurtAt = -10f;

    private static readonly SortedDictionary<string, List<float>> speedSamples = new SortedDictionary<string, List<float>>();
    private static readonly Dictionary<Transform, Vector3> speedBefore = new Dictionary<Transform, Vector3>();

    /// <summary>
    /// Dovus turunda gorsel kokun 3D zemin hizi; tur basina (kahramanda kademe ve Dash ayri). Itilme, dusman atilmasi ve
    /// yurume AYRILMAZ: en yuksek deger bunlari da icerir. Durma (0,3 m/sn alti) orneklere girmez.
    /// </summary>
    private static void SampleSpeeds()
    {
        float dt = Time.deltaTime;
        if (dt <= 1e-4f) return;
        Add(player.GetComponentInChildren<Iso3DVisual>(true), "Kahraman T" + (int)TempoManager.Instance.CurrentTier
            + (dodging ? " dash" : ""));
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
        {
            if (e == null || e.IsDying) continue;
            Add(e.GetComponentInChildren<Iso3DVisual>(true), e.GetType().Name);
            SampleFeet(e, dt);
        }

        void Add(Iso3DVisual visual, string key)
        {
            if (visual == null) return;
            Vector3 now = visual.transform.position;
            if (speedBefore.TryGetValue(visual.transform, out Vector3 before))
            {
                float speed = Vector3.Distance(now, before) / dt;
                if (!speedSamples.TryGetValue(key, out List<float> list)) speedSamples[key] = list = new List<float>();
                if (speed > 0.3f) list.Add(speed);
            }
            speedBefore[visual.transform] = now;
        }
    }

    /// <summary>Kesintisiz basista 6 karelik net yer degistirme (m/sn). Basis bozulunca pencere bastan baslar.</summary>
    private sealed class PlantWindow
    {
        private readonly List<Vector3> at = new List<Vector3>();
        private float seconds;

        public void Reset() { at.Clear(); seconds = 0f; }

        /// <summary>from: onceki karedeki konum (yalniz ilk ornekte kullanilir).</summary>
        public bool Add(Vector3 from, Vector3 now, float dt, Vector3 up, out float speed)
        {
            speed = 0f;
            if (at.Count == 0) at.Add(from);
            at.Add(now);
            seconds += dt;
            if (at.Count < 7) return false;
            Vector3 move = at[6] - at[0];
            speed = (move - up * Vector3.Dot(move, up)).magnitude / Mathf.Max(1e-4f, seconds);
            Reset();
            return true;
        }
    }

    private sealed class Walker
    {
        public readonly PlantWindow[] windows = { new PlantWindow(), new PlantWindow() };
        public readonly PlantWindow[] toeWindows = { new PlantWindow(), new PlantWindow() };
        public readonly Transform[] toes = new Transform[2];
        public readonly Vector3[] toeAt = new Vector3[2];
        public readonly PlantWindow[] restWindows = { new PlantWindow(), new PlantWindow() };
        public readonly float[] toeHeightAt = { float.MaxValue, float.MaxValue };
        public float restLimit;
        public readonly GaitSync shadow = new GaitSync();
        public int shadowCount = -1, shadowWanted = -1, realWanted = -1, jumps, segment = -1;
        public float movedAt = -10f;
        public readonly Queue<(Vector3 ground, Vector2 game)> path = new Queue<(Vector3, Vector2)>();
        public bool acting, sustained;
        public readonly Queue<(float path, float dt)> trail = new Queue<(float, float)>();
        public readonly Queue<float> speeds = new Queue<float>();
        public Quaternion rotationAt = Quaternion.identity;
        public EnemyAnimatorDriver driver;
        public IsoFacingController facing;
        public Vector2 facingBefore;

        public Transform left, right, root;
        public CombatAnimationPlayer clips;
        public Vector3 leftAt, rightAt, rootAt;
        public int frame = -10, gait = -1;
        public float health, hurtAt = -10f;
        public bool steady, leftDown, rightDown;
        public string clipPath = "";
        public EnemyBrainState brain;
    }

    private static readonly Dictionary<EnemyBase, Walker> walkers = new Dictionary<EnemyBase, Walker>();
    private static readonly SortedDictionary<string, List<float>> footSamples = new SortedDictionary<string, List<float>>();
    private static readonly SortedDictionary<string, List<float>> walkSamples = new SortedDictionary<string, List<float>>();
    private static readonly SortedDictionary<string, List<float>> toeHeights = new SortedDictionary<string, List<float>>();
    private static readonly SortedDictionary<string, List<float>> driverSpeeds = new SortedDictionary<string, List<float>>();
    private static readonly SortedDictionary<string, List<float>> driverCompare = new SortedDictionary<string, List<float>>();
    private static readonly SortedDictionary<string, List<float>> sustainedWalk = new SortedDictionary<string, List<float>>();
    private static readonly SortedDictionary<string, int> driverCounts = new SortedDictionary<string, int>();
    private static readonly SortedDictionary<string, float> driverSeconds = new SortedDictionary<string, float>();
    private static readonly SortedDictionary<string, List<float>> walkMeans = new SortedDictionary<string, List<float>>();
    private static readonly SortedDictionary<string, int> footNotes = new SortedDictionary<string, int>();

    /// <summary>
    /// GERCEK dovuste dusmanin GORUNEN (kendi iskeleti) ayak bilegi. Yalniz Observe/Position: hazirlik, vurus, toparlanma ve
    /// sersemleme disarida. Son 0,6 sn'de can kaybi (itilme), eylem klibi, tam acik olmayan durus ve 8 m/sn ustu (isinlanma,
    /// atilma) da sayilmaz. Kararli: iki karede de ayni TEK adim ve tam adim agirligi. Gecis: iki adimin karisimi.
    /// </summary>
    private static void SampleFeet(EnemyBase e, float dt)
    {
        string type = e.GetType().Name;
        if (!walkers.TryGetValue(e, out Walker w))
        {
            AstralCharacterVisual visual = e.GetComponentInChildren<AstralCharacterVisual>(true);
            Iso3DVisual iso = e.GetComponentInChildren<Iso3DVisual>(true);
            CombatAnimationPlayer player3d = e.GetComponentInChildren<CombatAnimationPlayer>(true);
            GameObject body = visual != null && visual.Shown ? Hidden<GameObject>(visual, "body") : null;
            w = new Walker { health = e.CurrentHealth, clips = player3d, root = iso != null ? iso.transform : null };
            if (body != null)
                foreach (Transform bone in body.GetComponentsInChildren<Transform>(true))
                {
                    if (bone.name.EndsWith("LeftFoot", StringComparison.Ordinal)) w.left = bone;
                    else if (bone.name.EndsWith("RightFoot", StringComparison.Ordinal)) w.right = bone;
                    else if (bone.name.EndsWith("LeftToeBase", StringComparison.Ordinal)) w.toes[0] = bone;
                    else if (bone.name.EndsWith("RightToeBase", StringComparison.Ordinal)) w.toes[1] = bone;
                }
            w.driver = e.GetComponentInChildren<EnemyAnimatorDriver>(true);
            w.facing = iso != null ? iso.facing : null;
            CharacterVisualCatalogSO catalog = SliceRoot.Instance != null ? SliceRoot.Instance.characters : null;
            CharacterVisualCatalogSO.Entry look = catalog != null ? catalog.Enemy(type.Replace("Enemy", "")) : null;
            w.restLimit = look != null ? 0.0285f * look.unityScale + 0.015f : -1f; // animasyon ajaninin tanimi
            // Govde sonradan takilabilir: eksikken kaydetme, sonraki karede yeniden dene.
            if (w.left == null || w.right == null || w.root == null || w.clips == null)
            {
                Count(footNotes, type + " ayak/oynatici henuz yok (kare)");
                return;
            }
            walkers[e] = w;
        }
        if (w.left == null || w.right == null || w.root == null || w.clips == null) return;
        if (e.CurrentHealth < w.health - 0.01f) w.hurtAt = Time.time;
        w.health = e.CurrentHealth;

        int gait = -1;
        bool steady = false, blending = false;
        AnimationClip clip = null;
        float clipTime = 0f;
        if (Hidden<bool>(w.clips, "hasGaits") && !w.clips.IsPlayingClip && Hidden<float>(w.clips, "stanceWeight") >= 0.99f
            && Hidden<float>(w.clips, "stanceRun") >= 0.99f)
        {
            float[] weights = Hidden<float[]>(w.clips, "gaitWeight");
            var slots = Hidden<UnityEngine.Animations.AnimationClipPlayable[]>(w.clips, "stanceSlots");
            for (int s = 1; s < slots.Length; s++)
                if (slots[s].IsValid() && (gait < 0 || weights[s] > weights[gait])) gait = s;
            if (gait > 0)
            {
                steady = weights[gait] >= 0.999f;
                blending = !steady;
                clip = slots[gait].GetAnimationClip();
                clipTime = (float)slots[gait].GetTime();
            }
            if (!Hidden<GaitSync>(w.clips, "gaitSync").Synced) Count(footNotes, type + " Synced=false (kare)");
            else Count(footNotes, type + " Synced=true (kare)");
        }
        EnemyBrain brain = e as EnemyBrain;
        EnemyBrainState state = brain != null ? brain.BrainState : EnemyBrainState.Staggered;
        bool calm = state == EnemyBrainState.Observe || state == EnemyBrainState.Position;
        bool wasCalm = w.brain == EnemyBrainState.Observe || w.brain == EnemyBrainState.Position;
        bool consecutive = w.frame == Time.frameCount - 1;
        float speed = Vector3.Distance(w.root.position, w.rootAt) / dt;
        string pathNow = clip != null ? AssetDatabase.GetAssetPath(clip) : "";
        int clipFrame = clip != null ? (int)(clipTime % clip.length * clip.frameRate) : 0;
        bool leftDown = clip != null && InContact(pathNow, "L", clipFrame), rightDown = clip != null && InContact(pathNow, "R", clipFrame);
        // Tasima ya da kesinti: 8 m/sn ustu kare ya da surucunun saydigi kesinti. Sonraki 0,5 sn hicbir olcume girmez.
        GroundSpeedEstimator estimator = w.driver != null ? Hidden<GroundSpeedEstimator>(w.driver, "groundSpeed") : null;
        int jumpsNow = estimator != null ? estimator.Jumps : 0;
        if (consecutive && speed >= 8f && speed <= 45f) Count(driverCounts, type + " 8-45 m/sn kare (yalniz o kare dusuldu)");
        if (consecutive && (speed > 45f || jumpsNow > w.jumps))
        {
            w.movedAt = Time.time;
            Count(driverCounts, type + (jumpsNow > w.jumps ? " Jumps artisi (kare)" : " 45 m/sn ustu kare, Jumps artmadi"));
        }
        w.jumps = jumpsNow;
        bool settled = Time.time - w.movedAt > 0.5f;
        if (consecutive && !settled) Count(driverCounts, type + " tasima sonrasi 0,5 sn atlanan kare");
        bool usable = consecutive && clip != null && calm && wasCalm && Time.time - w.hurtAt > 0.6f && speed < 8f && settled;
        CompareDriver(type, w, estimator, usable, steady, clip, speed, dt);
        // Son 24 karelik gercek yer degistirme (zemin ve oyun duzlemi). Olcum bozulunca pencere bastan baslar.
        if (!usable) w.path.Clear();
        w.path.Enqueue((w.root.position, e.transform.position));
        if (w.path.Count > 25) w.path.Dequeue();
        Vector3 groundUp = Iso3DSettings.Tilt * Vector3.up;
        int segmentNow = clip != null ? Hidden<int>(Hidden<GaitSync>(w.clips, "gaitSync"), "segment") : -1;
        for (int i = 0; i < 2; i++)
        {
            bool kept = usable && steady && w.steady && gait == w.gait && w.clipPath == pathNow
                        && (i == 0 ? leftDown && w.leftDown : rightDown && w.rightDown);
            if (!kept) w.windows[i].Reset();
            else if (w.windows[i].Add(i == 0 ? w.leftAt : w.rightAt, i == 0 ? w.left.position : w.right.position, dt, groundUp, out float net))
                Sample(footSamples, type + " kararli 6kare", net);
            // Animasyon ajaninin noktasi: parmak koku ve yerden 1,5 cm'den alcak. Yukseklik ayrica yazilir (hic inmiyorsa n = 0 kalir).
            if (w.toes[i] == null) { Count(footNotes, type + " ToeBase yok (kare)"); continue; }
            Vector3 toe = w.toes[i].position;
            float height = Vector3.Dot(toe - w.root.position, groundUp);
            if (kept) Sample(toeHeights, type, height);
            // Temas penceresinden bagimsiz: ardisik iki ornegin YUKSEK olani sinirin altinda. Dunya yer degistirmesi (govde dahil).
            bool rest = usable && steady && w.steady && gait == w.gait && w.restLimit > 0f
                        && Mathf.Max(height, w.toeHeightAt[i]) < w.restLimit;
            bool turning = Quaternion.Angle(w.root.rotation, w.rotationAt) / dt > 30f;
            if (rest)
            {
                Vector3 slip = toe - w.toeAt[i];
                Sample(footSamples, type + " ToeBase dinlenme kare" + (turning ? " donerken" : ""), (slip - groundUp * Vector3.Dot(slip, groundUp)).magnitude / dt);
                if (!turning && w.path.Count == 25 && Heading(w.root, w.path.Peek(), (w.root.position, e.transform.position),
                        out float groundAngle, out float gameAngle, out Vector3 ahead, out Vector3 right))
                {
                    IsoFacingController source = w.facing;
                    string from = source == null ? " [kaynak yok]" : source.ActionFacingOverrideActive ? " [eylem yonu]" : " [" + source.ChosenFacingSource + "]";
                    string bucket = type + from + " zemin acisi " + AngleBucket(Mathf.Abs(groundAngle));
                    Sample(headingSamples, bucket + " | ileri", Vector3.Dot(slip, ahead) / dt);
                    Sample(headingSamples, bucket + " | yan", Vector3.Dot(slip, right) / dt);
                    Sample(headingSamples, bucket + " | buyukluk", (slip - groundUp * Vector3.Dot(slip, groundUp)).magnitude / dt);
                    Sample(headingSamples, type + from + " | zemin acisi (isaretli)", groundAngle);
                    Sample(headingSamples, type + from + " | oyun duzlemi acisi (isaretli)", gameAngle);
                }
            }
            // Pencere (GaitSync basma bolumu: 0 sol, 2 sag), yukseklikten bagimsiz.
            if (usable && steady && w.steady && gait == w.gait && w.segment == segmentNow && segmentNow == i * 2)
            {
                Vector3 slide = toe - w.toeAt[i];
                Sample(footSamples, type + " ToeBase pencere kare" + (turning ? " donerken" : ""),
                    (slide - groundUp * Vector3.Dot(slide, groundUp)).magnitude / dt);
            }
            if (!rest || turning) w.restWindows[i].Reset();
            else if (w.restWindows[i].Add(w.toeAt[i], toe, dt, groundUp, out float restNet))
                Sample(footSamples, type + " ToeBase dinlenme 6kare", restNet);
            w.toeHeightAt[i] = height;
            if (!kept || height > 0.015f) w.toeWindows[i].Reset();
            else if (w.toeWindows[i].Add(w.toeAt[i], toe, dt, groundUp, out float toeNet))
                Sample(footSamples, type + " kararli 6kare ToeBase", toeNet);
        }
        if (usable && steady && w.driver != null)
            Sample(driverSpeeds, type, Hidden<float>(w.driver, "smoothedGroundSpeed"));
        if (settled && consecutive && calm && wasCalm && speed < 8f && clip != null && Time.time - w.hurtAt > 0.6f)
        {
            // Duran kareler (fizik adimi yok) DAHIL ortalama: gercek hiz budur.
            Sample(walkMeans, type + " " + Path.GetFileNameWithoutExtension(pathNow) + (blending ? " (gecis)" : ""), speed);
        }
        if (settled && consecutive && clip != null && calm && wasCalm && Time.time - w.hurtAt > 0.6f && speed > 0.3f && speed < 8f)
        {
            string clipName = Path.GetFileNameWithoutExtension(pathNow);
            Sample(walkSamples, type + " " + clipName + (blending ? " (gecis)" : ""), speed);
            if (state == EnemyBrainState.Position && w.brain == state) Sample(walkSamples, type + " [Position]", speed);
            bool stable = steady && w.steady && gait == w.gait;
            Vector3 up = Iso3DSettings.Tilt * Vector3.up;
            bool any = false;
            for (int i = 0; i < 2; i++)
            {
                if (!(i == 0 ? leftDown : rightDown)) continue;
                any = true;
                if (!(i == 0 ? w.leftDown : w.rightDown) || w.clipPath != pathNow)
                {
                    Count(footNotes, type + " inis/klip degisimi karesi atlandi");
                    continue;
                }
                Vector3 move = i == 0 ? w.left.position - w.leftAt : w.right.position - w.rightAt;
                Sample(footSamples, type + (stable ? " kararli" : " gecis"), (move - up * Vector3.Dot(move, up)).magnitude / dt);
            }
            if (!any) Count(footNotes, type + " basan ayak yok (kare)");
        }
        // Gecikme: iki LateUpdate de varsayilan sirada. Model bu karenin yonune mi, onceki karenin yonune mi dondu?
        // Yalniz yon degistiginde (2 derece ustu) ve fark donus sinirindan (900 derece/sn) kucukken ayirt edilebilir.
        if (w.facing != null)
        {
            Vector2 facingNow = w.facing.CurrentVisualFacingDirection;
            float turn = Vector2.Angle(facingNow, w.facingBefore);
            if (consecutive && w.facingBefore.sqrMagnitude > 0.1f && turn > 2f && turn < 10f)
            {
                float modelYaw = (Quaternion.Inverse(Iso3DSettings.Tilt) * w.root.rotation).eulerAngles.y;
                float toNow = Mathf.Abs(Mathf.DeltaAngle(modelYaw, Mathf.Atan2(facingNow.x, facingNow.y) * Mathf.Rad2Deg));
                float toBefore = Mathf.Abs(Mathf.DeltaAngle(modelYaw, Mathf.Atan2(w.facingBefore.x, w.facingBefore.y) * Mathf.Rad2Deg));
                Count(driverCounts, toNow < 0.5f ? type + " yon ayni karede" : toBefore < 0.5f ? type + " yon BIR KARE geride" : type + " yon ayirt edilemedi (donus suruyor)");
            }
            w.facingBefore = facingNow;
        }
        w.leftDown = leftDown;
        w.rightDown = rightDown;
        w.clipPath = pathNow;
        for (int i = 0; i < 2; i++) if (w.toes[i] != null) w.toeAt[i] = w.toes[i].position;
        w.leftAt = w.left.position;
        w.rightAt = w.right.position;
        w.rootAt = w.root.position;
        w.rotationAt = w.root.rotation;
        w.frame = Time.frameCount;
        w.gait = gait;
        w.segment = segmentNow;
        w.steady = steady;
        w.brain = state;
    }

    /// <summary>
    /// Surucunun eski ve yeni hizi AYNI karelerde; 24 karelik gercek hizla birlikte. Eski hizin yaptiracagi klip secimi ayri bir
    /// GaitSync'te ilerletilir (yalniz secim; gorsele dokunmaz). Surekli yurume: 24 karelik hiz > 0,25 ve 30 kare boyunca
    /// ortalamasindan en cok yuzde 15 sapar. Bolum, kosul saglanmadan saglanana gecistir.
    /// </summary>
    private static void CompareDriver(string type, Walker w, GroundSpeedEstimator estimator, bool usable, bool steady,
        AnimationClip clip, float speed, float dt)
    {
        GaitSync real = Hidden<GaitSync>(w.clips, "gaitSync");
        bool gaits = Hidden<bool>(w.clips, "hasGaits");
        int count = Hidden<int>(w.clips, "gaitCount");
        float legacy = w.driver != null ? Hidden<float>(w.driver, "legacyGroundSpeed") : 0f;
        if (w.driver != null && gaits)
        {
            if (count != w.shadowCount)
            {
                w.shadow.Set(Hidden<GaitSync.Gait[]>(w.clips, "gaitList"), count);
                w.shadowCount = count;
                w.shadowWanted = w.realWanted = -1;
            }
            w.shadow.Step(legacy, dt);
        }
        int realNow = Hidden<int>(real, "wantedGait"), shadowNow = Hidden<int>(w.shadow, "wantedGait");
        if (usable && gaits)
        {
            driverSeconds[type] = (driverSeconds.TryGetValue(type, out float total) ? total : 0f) + dt;
            if (w.realWanted >= 0 && realNow != w.realWanted) Count(driverCounts, type + " gecis yeni " + (realNow > w.realWanted ? "yukari" : "asagi"));
            if (w.shadowWanted >= 0 && shadowNow != w.shadowWanted) Count(driverCounts, type + " gecis eski " + (shadowNow > w.shadowWanted ? "yukari" : "asagi"));
            w.realWanted = realNow;
            w.shadowWanted = shadowNow;
        }
        else w.realWanted = w.shadowWanted = -1;

        // Eylem klibi biterken alttaki adim (IsPlayingClip acikken -> kapaliyken; agirlik gecisinin tamami degil).
        bool acting = w.clips.IsPlayingClip;
        if (w.acting && !acting && w.driver != null)
            Count(driverCounts, type + " eylem bitti, istenen adim sirasi " + realNow);
        w.acting = acting;

        if (!usable || w.driver == null || estimator == null)
        {
            w.trail.Clear();
            w.speeds.Clear();
            w.sustained = false;
            return;
        }
        w.trail.Enqueue((speed * dt, dt));
        if (w.trail.Count > 24) w.trail.Dequeue();
        if (w.trail.Count < 24) return;
        float true24 = w.trail.Sum(s => s.path) / Mathf.Max(1e-4f, w.trail.Sum(s => s.dt));
        string key = type + " " + clip.name + (steady ? "" : " (gecis)");
        Sample(driverCompare, key + " | gercek24", true24);
        Sample(driverCompare, key + " | eskiHam", Hidden<float>(w.driver, "legacyRawGroundSpeed"));
        Sample(driverCompare, key + " | eskiYumusak", legacy);
        Sample(driverCompare, key + " | yeniHam", estimator.Raw);
        Sample(driverCompare, key + " | yeniYumusak", estimator.Value);

        w.speeds.Enqueue(true24);
        if (w.speeds.Count > 30) w.speeds.Dequeue();
        float mean = w.speeds.Average();
        bool sustained = steady && w.speeds.Count == 30 && true24 > 0.25f && w.speeds.All(v => Mathf.Abs(v - mean) <= mean * 0.15f);
        if (sustained)
        {
            if (!w.sustained) Count(driverCounts, type + " " + clip.name + " surekli yurume bolumu");
            Sample(sustainedWalk, type + " " + clip.name + " | hiz", true24);
            Sample(sustainedWalk, type + " " + clip.name + " | oynatma", Hidden<float>(w.clips, "gaitPhaseRate") * clip.length);
        }
        w.sustained = sustained;
    }

    private static Dictionary<string, object> FullStats(List<float> v)
    {
        Dictionary<string, object> s = Stats(v);
        if (v.Count == 0) return s;
        float mean = v.Average();
        s["mean"] = mean;
        s["std"] = Mathf.Sqrt(v.Average(x => (x - mean) * (x - mean)));
        s["max"] = v[v.Count - 1];
        return s;
    }

    private static readonly SortedDictionary<string, List<float>> headingSamples = new SortedDictionary<string, List<float>>();

    private static string AngleBucket(float degrees) =>
        degrees < 3f ? "00-03" : degrees < 8f ? "03-08" : degrees < 12f ? "08-12" : degrees < 20f ? "12-20" : "20+";

    /// <summary>
    /// Modelin zemindeki ileri yonu -> 24 karelik gercek yer degistirme (isaretli derece). Oyun duzleminde ayni sey, modelin
    /// kendi yaw'undan: burada 0 iken zeminde 0 degilse fark izdusumdendir. 5 cm'den kisa yolda yon guvenilmez, olculmez.
    /// </summary>
    private static bool Heading(Transform model, (Vector3 ground, Vector2 game) from, (Vector3 ground, Vector2 game) to,
        out float groundAngle, out float gameAngle, out Vector3 ahead, out Vector3 right)
    {
        Vector3 up = Iso3DSettings.Tilt * Vector3.up;
        groundAngle = gameAngle = 0f;
        ahead = model.forward - up * Vector3.Dot(model.forward, up);
        right = Vector3.Cross(up, ahead).normalized;
        Vector3 moved = to.ground - from.ground;
        moved -= up * Vector3.Dot(moved, up);
        Vector2 game = to.game - from.game;
        if (moved.magnitude < 0.05f || game.magnitude < 0.03f || ahead.sqrMagnitude < 1e-6f) return false;
        ahead.Normalize();
        groundAngle = Vector3.SignedAngle(ahead, moved, up);
        float yaw = (Quaternion.Inverse(Iso3DSettings.Tilt) * model.rotation).eulerAngles.y;
        gameAngle = Mathf.DeltaAngle(yaw, Mathf.Atan2(game.x, game.y) * Mathf.Rad2Deg);
        return true;
    }

    /// <summary>
    /// Kahraman, sekiz yon, T0, 60 fps, yumusatma kapali ve acik. Nisan hareket yonunde tutulur, donus 0,75 sn oturur.
    /// Tahmin (animasyon ajani): D/A/W/S'de zemin acisi yaklasik 0, caprazda yaklasik 15,2 derece. Yalniz olcum: gecti/kaldi yok.
    /// </summary>
    private static IEnumerable HeadingChecks(SliceRoot root)
    {
        var rows = new List<object>();
        report["heading"] = new Dictionary<string, object>
        {
            ["note"] = "kayma ToeBase (dinlenme 2,85 cm x olcek + 1,5 cm alti, ardisik iki ornek); bilesenler modelin zemindeki ileri/sag yonune gore; "
                + "fizik 50 Hz / 60 fps sicramasi yumusatma kapaliyken kare basi degerlere girer",
            ["rows"] = rows
        };
        Iso3DVisual visual = player.GetComponentInChildren<Iso3DVisual>(true);
        IsoFacingController facing = visual.facing;
        Transform[] toes = new[] { "LeftToeBase", "RightToeBase" }.Select(n => visual.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(b => b.name.EndsWith(n, StringComparison.Ordinal))).ToArray();
        Check("yonOlcumuHazir", toes.All(b => b != null));
        if (toes.Any(b => b == null)) yield break;
        Vector3 up = Iso3DSettings.Tilt * Vector3.up;
        float limit = 0.0285f * root.characters.Hero.unityScale + 0.015f;
        root.SetWeapon(0);
        SliceState.lockedTier = 0;
        try
        {
            foreach (bool on in new[] { false, true })
            foreach (Key[] keys in new[]
                     {
                         new[] { Key.D }, new[] { Key.A }, new[] { Key.W }, new[] { Key.S },
                         new[] { Key.D, Key.W }, new[] { Key.D, Key.S }, new[] { Key.A, Key.W }, new[] { Key.A, Key.S }
                     })
            {
                SliceState.smoothVisuals = on;
                var direction = new Vector2((keys.Contains(Key.D) ? 1f : 0f) - (keys.Contains(Key.A) ? 1f : 0f),
                    (keys.Contains(Key.W) ? 1f : 0f) - (keys.Contains(Key.S) ? 1f : 0f)).normalized;
                // Yol arenada kalsin: hareketin tersinden baslanir.
                Vector2 begin = HomePoint - direction * 3f;
                player.transform.position = new Vector3(begin.x, begin.y, player.transform.position.z);
                foreach (object o in Frames(20)) yield return o;
                foreach (Key k in keys) AstralSliceInputRig.Hold(k, true);
                for (int f = 0; f < 45; f++)
                {
                    AstralSliceInputRig.PointAtGameplay((Vector2)player.transform.position + direction * 4f);
                    foreach (object o in Frames(1)) yield return o;
                }
                var path = new Queue<(Vector3, Vector2)>();
                var angles = new List<float>();
                var gameAngles = new List<float>();
                var ahead = new List<float>();
                var side = new List<float>();
                var size = new List<float>();
                var net = new List<float>();
                var windows = new[] { new PlantWindow(), new PlantWindow() };
                Vector3 start = visual.transform.position;
                Vector3[] toeAt = toes.Select(b => b.position).ToArray();
                float[] heightAt = toes.Select(b => Vector3.Dot(b.position - visual.transform.position, up)).ToArray();
                bool overridden = false;
                const int Count24 = 48;
                float elapsed = 0f;
                for (int f = 0; f < Count24; f++)
                {
                    AstralSliceInputRig.PointAtGameplay((Vector2)player.transform.position + direction * 4f);
                    foreach (object o in Frames(1)) yield return o;
                    float dt = Mathf.Max(1e-4f, Time.deltaTime);
                    elapsed += dt;
                    overridden |= facing != null && facing.ActionFacingOverrideActive;
                    path.Enqueue((visual.transform.position, (Vector2)player.transform.position));
                    if (path.Count > 25) path.Dequeue();
                    float ga = 0f, pa = 0f;
                    Vector3 fwd = Vector3.zero, rgt = Vector3.zero;
                    bool known = path.Count == 25 && Heading(visual.transform, path.Peek(), (visual.transform.position, player.transform.position),
                        out ga, out pa, out fwd, out rgt);
                    if (known)
                    {
                        angles.Add(ga);
                        gameAngles.Add(pa);
                    }
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 now = toes[i].position, slip = now - toeAt[i];
                        float height = Vector3.Dot(now - visual.transform.position, up);
                        bool rest = Mathf.Max(height, heightAt[i]) < limit;
                        if (!rest) windows[i].Reset();
                        else
                        {
                            if (windows[i].Add(toeAt[i], now, dt, up, out float speed6)) net.Add(speed6);
                            size.Add((slip - up * Vector3.Dot(slip, up)).magnitude / dt);
                            if (known)
                            {
                                ahead.Add(Vector3.Dot(slip, fwd) / dt);
                                side.Add(Vector3.Dot(slip, rgt) / dt);
                            }
                        }
                        toeAt[i] = now;
                        heightAt[i] = height;
                    }
                }
                Vector3 total = visual.transform.position - start;
                foreach (Key k in keys) AstralSliceInputRig.Hold(k, false);
                rows.Add(new Dictionary<string, object>
                {
                    ["smooth"] = on, ["keys"] = string.Join("+", keys), ["groundSpeed"] = total.magnitude / Mathf.Max(1e-4f, elapsed),
                    ["groundAngleDeg"] = Stats(angles), ["gameAngleDeg"] = Stats(gameAngles), ["actionFacingOverride"] = overridden,
                    ["toeSlip"] = Stats(size), ["toeSlipForward"] = Stats(ahead), ["toeSlipSide"] = Stats(side), ["toeSlip6Frames"] = Stats(net),
                    ["toeNote"] = size.Count > 0 ? "" : "basan ayak bulunamadi: olculemez",
                    ["net6Note"] = net.Count > 0 ? "" : "kesintisiz 6 karelik basis yok: olculemez"
                });
                foreach (object o in Frames(20)) yield return o;
            }
        }
        finally
        {
            SliceState.smoothVisuals = false;
            SliceState.lockedTier = -1;
            AstralSliceInputRig.ReleaseAll();
        }
        Check("yonOlculdu", rows.Count == 16);
    }

    private static void Sample(SortedDictionary<string, List<float>> into, string key, float value)
    {
        if (!into.TryGetValue(key, out List<float> list)) into[key] = list = new List<float>();
        list.Add(value);
    }

    private static Dictionary<string, object> Stats(List<float> v)
    {
        if (v == null || v.Count == 0)
            return new Dictionary<string, object> { ["n"] = 0, ["p10"] = null, ["median"] = null, ["p90"] = null, ["p95"] = null };
        v.Sort();
        return new Dictionary<string, object>
        {
            ["n"] = v.Count, ["p10"] = v[(int)(v.Count * 0.1f)], ["median"] = v[v.Count / 2],
            ["p90"] = v[(int)(v.Count * 0.9f)], ["p95"] = v[(int)(v.Count * 0.95f)]
        };
    }

    /// <summary>Dort tur icin kararli ve gecis. Ornek yoksa deger null kalir ve denetim duser (0 yazilmaz).</summary>
    private static Dictionary<string, object> CombatFeetRows()
    {
        var feet = new Dictionary<string, object>();
        foreach (string type in new[] { "EnemyWarden", "EnemyDuelist", "EnemyMelee", "EnemyAssassin" })
        {
            foreach (string mode in new[] { " kararli", " kararli 6kare", " kararli 6kare ToeBase", " ToeBase dinlenme kare",
                " ToeBase dinlenme kare donerken", " ToeBase dinlenme 6kare", " ToeBase pencere kare",
                " ToeBase pencere kare donerken", " gecis" })
            {
                footSamples.TryGetValue(type + mode, out List<float> v);
                feet[type + mode] = Stats(v);
                if (mode == " kararli") Check("dovusAyakOrnegi_" + type, v != null && v.Count >= 10);
            }
        }
        var speeds = new Dictionary<string, object>();
        foreach (KeyValuePair<string, List<float>> pair in walkSamples) speeds[pair.Key] = Stats(pair.Value);
        return new Dictionary<string, object>
        {
            ["method"] = "gercek dovus turu; gorunen iskeletin ayak bilegi, dunya uzayi (zemin duzlemi), manifest contacts. "
                + "Yalniz Observe/Position; saldiri, sersemleme, can kaybindan sonraki 0,6 sn ve 8 m/sn ustu haric. "
                + "Esik uydurulmadi: animasyon ajaninin siniri medyan 0,10 / p95 0,35 m/sn (Blender'da 1,5 cm altindaki ayak; yontem farkli)",
            ["windowNote"] = "6kare: kesintisiz basista 6 karelik (60 fps, tam 5 fizik adimi) net yer degistirme; m_Interpolate 0 oldugu icin "
                + "kare basi deger fizik adiminin atlamasini da icerir. groundSpeedByClip ham ve 0,3 m/sn ustu karelerdir, meanWithStillFrames hepsinin ortalamasi",
            ["smoothVisuals"] = HasArg("-tbFeetSmooth"),
            ["randomness"] = "rastgelelik ve karsilasma turlar arasinda ESITLENMEDI",
            ["headingNote"] = "yalniz donmeyen (30 derece/sn alti) ve basan ToeBase; aci modelin zemindeki ileri yonunden 24 karelik gercek yer degistirmeye",
            ["heading"] = headingSamples.ToDictionary(p => p.Key, p => (object)FullStats(p.Value)),
            ["driverCompare"] = driverCompare.ToDictionary(p => p.Key, p => (object)FullStats(p.Value)),
            ["sustainedWalk"] = sustainedWalk.ToDictionary(p => p.Key, p => (object)FullStats(p.Value)),
            ["driverCounts"] = ToObjects(driverCounts),
            ["driverSeconds"] = driverSeconds.ToDictionary(p => p.Key, p => (object)p.Value),
            ["restNote"] = "ToeBase dinlenme: kemik basi, zemin duzlemine gore; sinir 2,85 cm x unityScale + 1,5 cm; kararli adim; donus 30 derece/sn ustu ayri. "
                + "'kararli 6kare ToeBase' eski (yanlis) zeminden 1,5 cm tanimidir, karsilastirma icin durur",
            ["toeHeightM"] = toeHeights.ToDictionary(p => p.Key, p => (object)Stats(p.Value)),
            ["driverSmoothedGroundSpeed"] = driverSpeeds.ToDictionary(p => p.Key, p =>
            {
                float mean = p.Value.Average();
                Dictionary<string, object> s = Stats(p.Value);
                s["mean"] = mean;
                s["std"] = Mathf.Sqrt(p.Value.Average(x => (x - mean) * (x - mean)));
                return (object)s;
            }),
            ["meanWithStillFrames"] = walkMeans.ToDictionary(p => p.Key, p => (object)new Dictionary<string, object>
                { ["n"] = p.Value.Count, ["mean"] = p.Value.Count > 0 ? (object)p.Value.Average() : null }),
            ["plantedFootSpeed"] = feet, ["groundSpeedByClip"] = speeds, ["counts"] = ToObjects(footNotes)
        };
    }

    private static Dictionary<string, object> SpeedRows()
    {
        var rows = new Dictionary<string, object>();
        foreach (KeyValuePair<string, List<float>> pair in speedSamples)
        {
            List<float> v = pair.Value;
            if (v.Count == 0) continue;
            v.Sort();
            rows[pair.Key] = new Dictionary<string, object>
            {
                ["n"] = v.Count, ["p10"] = v[(int)(v.Count * 0.1f)], ["median"] = v[v.Count / 2],
                ["p90"] = v[(int)(v.Count * 0.9f)], ["max"] = v[v.Count - 1]
            };
        }
        return rows;
    }

    private static Dictionary<string, object> combatFeet;

    private static bool HeroFlashing()
    {
        ModelHitFlash flash = player != null ? player.GetComponentInChildren<ModelHitFlash>(true) : null;
        return flash != null && flash.IsFlashing;
    }

    private static bool Calm() => player != null && !HeroFlashing() && Time.time - lastHurtAt > 0.6f
                                  && Vector2.Distance(player.transform.position, HomePoint) < 2.5f;

    /// <summary>Hasarsiz ve ortada bir kare bekler. Bulunamazsa kare yine alinir; durumu goruntu satirina yazilir.</summary>
    private static IEnumerable WaitCalm(float seconds)
    {
        foreach (object o in WaitUntil(Calm, seconds)) yield return o;
        foreach (object o in WaitUntil(() => !HeroFlashing(), 1f)) yield return o;
    }

    private static readonly List<object> naturalClashes = new List<object>();
    private static readonly SortedDictionary<string, List<float>> alignment = new SortedDictionary<string, List<float>>();
    private static int clashShotsLeft;
    private static bool clashHooked;

    // Yalniz gercek oyun olayi: Clash olcumu isleyicileri dogrudan cagirir, bu olayi tetiklemez.
    private static void OnNaturalClash(GameObject hero, EnemyBase enemy, Vector2 point, ClashBand band)
    {
        if (!autoFight || hero == null || enemy == null) return;
        ClashOutcome o = ClashChoreography.Resolve(hero, enemy, band);
        Iso3DVisual a = hero.GetComponentInChildren<Iso3DVisual>(true), b = enemy.GetComponentInChildren<Iso3DVisual>(true);
        float distance = a != null && b != null ? Vector3.Distance(a.transform.position, b.transform.position) : -1f;
        naturalClashes.Add(new Dictionary<string, object>
        {
            ["enemy"] = enemy.GetType().Name, ["band"] = band.ToString(), ["source"] = o.source, ["frame"] = Time.frameCount,
            ["weapon"] = player != null && player.currentWeapon != null ? player.currentWeapon.weaponType.ToString() : "yok",
            ["gameDistance"] = Vector2.Distance(hero.transform.position, enemy.transform.position), ["visualDistance"] = distance,
            ["outOfReach"] = distance >= 0f && SliceClashSpacing.OutOfReach(distance)
        });
        if (naturalClashes.Count <= 6) clashShotsLeft = 3;
        CombatAnimationPlayer clips = enemy.GetComponentInChildren<CombatAnimationPlayer>(true);
        if (enemy is EnemyDuelist && clips != null)
            clipWatches.Add(new ClipWatch { row = (Dictionary<string, object>)naturalClashes[naturalClashes.Count - 1], clips = clips, enemy = enemy });
    }

    private sealed class ClipWatch
    {
        public Dictionary<string, object> row;
        public CombatAnimationPlayer clips;
        public EnemyBase enemy;
        public int frame, clashFrames;
        public string last = "";
        public EnemyBrainState stateWas = EnemyBrainState.Observe;
        public bool ownAttack, lost;
        public readonly List<string> steps = new List<string>();
    }

    private static readonly List<ClipWatch> clipWatches = new List<ClipWatch>();

    /// <summary>Dogal Duelist Clash'i: olaydan sonraki 30 karede dusmanin klibi ve beyin durumu (yalniz okur).</summary>
    private static void SampleClipWatches()
    {
        for (int i = clipWatches.Count - 1; i >= 0; i--)
        {
            ClipWatch w = clipWatches[i];
            if (w.enemy == null || w.clips == null || w.enemy.IsDying) w.lost = true;
            else
            {
                string clip = Path.GetFileNameWithoutExtension(PlayingClip(w.clips, out bool action));
                EnemyBrainState state = w.enemy is EnemyBrain b ? b.BrainState : EnemyBrainState.Observe;
                string now = (action ? clip : "eylem klibi yok") + " / " + state;
                if (action && clip.Contains("Clash")) w.clashFrames++;
                if (w.frame > 0 && state == EnemyBrainState.Prepare && w.stateWas != EnemyBrainState.Prepare) w.ownAttack = true;
                w.stateWas = state;
                if (now != w.last) w.steps.Add("k" + w.frame + " " + now);
                w.last = now;
                w.frame++;
            }
            if (!w.lost && w.frame < 30) continue;
            w.row["watchedFrames"] = w.frame;
            w.row["enemyClashClipFrames"] = w.clashFrames;
            w.row["ownAttackWithin30"] = w.ownAttack;
            w.row["diedOrLost"] = w.lost;
            w.row["clipSteps"] = string.Join(" | ", w.steps);
            clipWatches.RemoveAt(i);
        }
    }

    /// <summary>Gorsel ile oynanis konumu arasindaki fark: dusmanda uyari cizilirken, kahramanda her kare (dovus turlari).</summary>
    private static void SampleAlignment()
    {
        Iso3DVisual hero = player.GetComponentInChildren<Iso3DVisual>(true);
        if (hero != null) Sample(alignment, "kahraman", Vector2.Distance(hero.transform.position, player.transform.position));
        if (hero != null && Time.time - lastHurtAt < 0.001f)
            Sample(alignment, "kahraman hasar aninda", Vector2.Distance(hero.transform.position, player.transform.position));
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
        {
            if (e == null || e.IsDying) continue;
            EnemyAttackTelegraph t = e.GetComponent<EnemyAttackTelegraph>();
            Iso3DVisual v = e.GetComponentInChildren<Iso3DVisual>(true);
            if (t == null || v == null) continue;
            float offset = Vector2.Distance(v.transform.position, e.transform.position);
            if (t.TryGetWedge(out EnemyAttackTelegraph.WedgeState w))
                Sample(alignment, e.GetType().Name + (w.striking ? " vurus" : " uyari"), offset);
        }
    }

    private static int lastHitFacts, contactSeries, contactFrame = -1, contactPhase = -1;
    private static float nextContactAt;

    /// <summary>Kahramanin gercek vurusundan (HitLanded) sonraki 0, 2, 4 ve 6. kareler. Kalabalikta yalniz T3'te.</summary>
    private static void ContactShots()
    {
        int hits = facts.GetValueOrDefault("HitLanded");
        bool landed = hits > lastHitFacts;
        lastHitFacts = hits;
        SliceRoot root = SliceRoot.Instance;
        if (!HasArg("-tbSliceShots") || root == null || root.Phase < 1 || TempoManager.Instance == null) return;
        if (root.Phase != contactPhase)
        {
            contactPhase = root.Phase;
            contactSeries = 0;
            contactFrame = -1;
        }
        if (contactFrame < 0)
        {
            bool wanted = root.Phase == 1 || (int)TempoManager.Instance.CurrentTier >= 3;
            if (!landed || !wanted || contactSeries >= 4 || Time.time < nextContactAt) return;
            contactFrame = 0;
            contactSeries++;
            nextContactAt = Time.time + 1.5f;
        }
        if (contactFrame % 2 == 0) Shot($"temas_{(root.Phase == 1 ? "normal" : "kalabalik")}_{contactSeries}_{contactFrame}");
        if (++contactFrame > 6) contactFrame = -1;
    }

    /// <summary>
    /// Uyari/vurus suresince modelin zemindeki ileri yonu ve sag elin yonu ile yayin zemindeki yonu (derece). Yay oyun
    /// duzlemindedir; zeminde ayni noktaya gider: y, derinlikle birlikte uzar. El, kilic ucunun kendisi degildir.
    /// </summary>
    private static void SampleStrikeAngles()
    {
        Vector3 up = Iso3DSettings.Tilt * Vector3.up;
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
        {
            if (e == null || e.IsDying) continue;
            EnemyAttackTelegraph telegraph = e.GetComponent<EnemyAttackTelegraph>();
            Iso3DVisual v = e.GetComponentInChildren<Iso3DVisual>(true);
            if (telegraph == null || v == null || !telegraph.TryGetWedge(out EnemyAttackTelegraph.WedgeState w)) continue;
            Vector3 wedge = new Vector3(w.direction.x, w.direction.y, Iso3DSettings.DepthForY(w.direction.y) - Iso3DSettings.DepthForY(0f));
            wedge -= up * Vector3.Dot(wedge, up);
            Vector3 forward = v.transform.forward - up * Vector3.Dot(v.transform.forward, up);
            string key = e.GetType().Name + (w.striking ? " vurus" : " uyari");
            float modelAngle = Vector3.Angle(forward, wedge);
            Sample(strikeAngles, key + " | model ileri", modelAngle);
            if (e is EnemyAssassin && player != null)
            {
                // 360 derecelik golge yankisinda yayin yonu anlam tasimaz; arkadan = kahramanin nisaninin arkasinda.
                string side = w.arcDegrees >= 359f ? "golge yankisi (360)"
                    : Vector2.Dot(e.transform.position - player.transform.position, player.CurrentAimDirection) < 0f ? "arkadan" : "onden";
                Sample(strikeAngles, key + " | model ileri | " + side, modelAngle);
            }
            StrikeShots(e, v, w.striking);
            if (!w.striking) continue;
            AstralCharacterVisual own = e.GetComponentInChildren<AstralCharacterVisual>(true);
            GameObject body = own != null && own.Shown ? Hidden<GameObject>(own, "body") : null;
            Transform hand = body != null ? body.GetComponentsInChildren<Transform>(true).FirstOrDefault(b => b.name == "mixamorig:RightHand") : null;
            if (hand == null) continue;
            Vector3 reach = hand.position - v.transform.position;
            reach -= up * Vector3.Dot(reach, up);
            Sample(strikeAngles, key + " | sag el", Vector3.Angle(reach, wedge));
            if (!TryBladeSegment(e, body, hand, out Vector3 grip, out Vector3 tip))
            {
                Count(strikeMissing, e.GetType().Name + " bicak segmenti olculemedi (kare)");
                continue;
            }
            Vector3 blade = tip - grip, fromRoot = tip - v.transform.position;
            blade -= up * Vector3.Dot(blade, up);
            fromRoot -= up * Vector3.Dot(fromRoot, up);
            if (blade.magnitude > 0.05f) Sample(strikeAngles, key + " | bicak segmenti (kabza-uc)", Vector3.Angle(blade, wedge));
            else Count(strikeMissing, e.GetType().Name + " bicak zemine dik: yonu olculemedi (kare)");
            Sample(strikeAngles, key + " | uc, kokten", Vector3.Angle(fromRoot, wedge));
        }
    }

    private static readonly Dictionary<EnemyBase, (bool striking, int frame)> strikeShotState = new Dictionary<EnemyBase, (bool, int)>();
    private static readonly Dictionary<string, int> strikeShotCounts = new Dictionary<string, int>();

    /// <summary>Tur basina ilk iki dogal vurus (secme yok): vurusun ilk karesi ile 3. ve 6. karesi. Once/sonra karsilastirmasi icindir.</summary>
    private static void StrikeShots(EnemyBase e, Iso3DVisual v, bool striking)
    {
        if (!HasArg("-tbSliceShots")) return;
        string type = e.GetType().Name;
        // frame: -1 = bu vurus cekilmiyor; shot: bu vurusun sira numarasi (ayni turden iki dusman karismasin)
        if (!strikeShotState.TryGetValue(e, out (bool striking, int frame) was)) was = (false, -1);
        if (striking && !was.striking)
        {
            int n = strikeShotCounts.TryGetValue(type, out int c) ? c : 0;
            was.frame = n < 2 ? 0 : -1;
            if (n < 2)
            {
                strikeShotCounts[type] = n + 1;
                strikeShotNumber[e] = n + 1;
            }
        }
        else if (striking && was.frame >= 0) was.frame++;
        if (striking && (was.frame == 0 || was.frame == 3 || was.frame == 6))
            CloseUpAt($"bakis_{type}_{strikeShotNumber[e]}_{was.frame}", v.transform.position, 640);
        strikeShotState[e] = (striking, striking ? was.frame : -1);
    }

    private static readonly Dictionary<EnemyBase, int> strikeShotNumber = new Dictionary<EnemyBase, int>();

    private static readonly Dictionary<EnemyBase, (Vector3 grip, Vector3 tip)> bladeSegments =
        new Dictionary<EnemyBase, (Vector3 grip, Vector3 tip)>();
    private static readonly SortedDictionary<string, int> strikeMissing = new SortedDictionary<string, int>();

    /// <summary>
    /// Silah aginin sag ele en uzak kosesi (uc) ve uca en uzak kosesi (kabza), el kemiginin yerelinde; dusman basina bir kez
    /// pisirilir (silah ele sabittir). Ag ya da parca bulunamazsa deger URETILMEZ.
    /// </summary>
    private static bool TryBladeSegment(EnemyBase e, GameObject body, Transform hand, out Vector3 grip, out Vector3 tip)
    {
        grip = tip = Vector3.zero;
        if (!bladeSegments.TryGetValue(e, out (Vector3 grip, Vector3 tip) local))
        {
            string type = e.GetType().Name;
            string part = type == "EnemyDuelist" ? "Duel_Sword" : type == "EnemyMelee" ? "Foot_Axe"
                : type == "EnemyAssassin" ? "Shade_Dagger" : type == "EnemyWarden" ? "Pal_Mace" : "";
            SkinnedMeshRenderer weapon = body.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == part);
            if (weapon == null || weapon.sharedMesh == null) return false;
            var baked = new Mesh();
            weapon.BakeMesh(baked, true);
            Matrix4x4 toWorld = weapon.transform.localToWorldMatrix;
            Vector3[] points = baked.vertices.Select(v => toWorld.MultiplyPoint3x4(v)).ToArray();
            UnityEngine.Object.DestroyImmediate(baked);
            if (points.Length < 3) return false;
            Vector3 far = points.OrderByDescending(p => (p - hand.position).sqrMagnitude).First();
            Vector3 near = points.OrderByDescending(p => (p - far).sqrMagnitude).First();
            if ((far - near).magnitude < 0.1f) return false;
            local = (hand.InverseTransformPoint(near), hand.InverseTransformPoint(far));
            bladeSegments[e] = local;
        }
        grip = hand.TransformPoint(local.grip);
        tip = hand.TransformPoint(local.tip);
        return true;
    }

    private static readonly SortedDictionary<string, List<float>> strikeAngles = new SortedDictionary<string, List<float>>();

    private static void Subscribe()
    {
        if (!clashHooked)
        {
            clashHooked = true;
            BladeClash.OnClashResolved += OnNaturalClash;
        }
        if (subscribed == player) return;
        subscribed = player;
        player.OnAttackStarted += _ => attacksStarted++;
        ParrySystem parry = player.GetComponent<ParrySystem>();
        if (parry != null) parry.OnParryStarted += _ => parriesStarted++;
        PlayerController controller = player.GetComponent<PlayerController>();
        dodging = false;
        if (controller != null)
        {
            controller.OnDodgeStarted += _ => { dashesStarted++; dodging = true; };
            controller.OnDodgeEnded += () => dodging = false;
        }
    }

    private static void StopMoving()
    {
        AstralSliceInputRig.Hold(Key.W, false);
        AstralSliceInputRig.Hold(Key.A, false);
        AstralSliceInputRig.Hold(Key.S, false);
        AstralSliceInputRig.Hold(Key.D, false);
    }

    private static void WalkTowards(Vector2 target, Vector2 me)
    {
        Vector2 d = target - me;
        AstralSliceInputRig.Hold(Key.D, d.x > 0.4f);
        AstralSliceInputRig.Hold(Key.A, d.x < -0.4f);
        AstralSliceInputRig.Hold(Key.W, d.y > 0.4f);
        AstralSliceInputRig.Hold(Key.S, d.y < -0.4f);
    }

    private static void Fight()
    {

        foreach (EnemyBase enemy in UnityEngine.Object.FindObjectsByType<EnemyBase>(FindObjectsInactive.Exclude))
            if (watched.Add(enemy)) enemy.OnAttackTelegraphedDetailed += OnTelegraph;

        Vector2 me = player.transform.position;
        float now = Time.time;
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            Pending p = pending[i];
            if (p.source == null || p.source.IsDying || now > p.hitAt)
            {
                pending.RemoveAt(i);
                continue;
            }
            float lead = p.action == 2 ? 0.16f : 0.09f;
            if (p.hitAt - now > lead) continue;
            pending.RemoveAt(i);
            Vector2 toEnemy = ((Vector2)p.source.transform.position - me).normalized;
            ActionKind kind = p.action == 1 ? ActionKind.Dash
                : p.action == 2 ? ActionKind.Attack
                : SliceState.form == TempoBladeForm.Demon ? ActionKind.BloodAccept : ActionKind.Parry;
            Send(kind, cautious && kind == ActionKind.Dash ? HomePoint : me + toEnemy * 2f);
            nextAttackAt = now + (cautious ? 0.8f : 0.5f);
        }

        // Ortadan uzaklasinca geri yuru (kadraj temsili kalsin); ortadayken yakin dusmana yurur.
        EnemyBase target = Nearest(me, out float distance);
        bool far = Vector2.Distance(me, HomePoint) > (cautious ? 1.2f : 3.5f);
        if (far) WalkTowards(HomePoint, me);
        else if (cautious) StopMoving();
        else if (target != null && distance > 1.6f && Vector2.Distance(target.transform.position, HomePoint) < 5f)
            WalkTowards(target.transform.position, me);
        else StopMoving();

        if (now < nextAttackAt || pending.Count > 0) return;
        if (target == null || distance > 2.2f) return;
        Send(ActionKind.Attack, target.transform.position);
        nextAttackAt = now + 0.3f; // kombo penceresi icinde yeniden istek
    }

    private static void OnTelegraph(EnemyAttackInfo info)
    {
        if (!autoFight || player == null || info.source == null) return;
        if (Vector2.Distance(info.source.transform.position, player.transform.position) > 4f) return;
        pending.Add(new Pending { source = info.source, hitAt = Time.time + info.secondsUntilHit, action = cautious ? (info.heavy ? 1 : 0) : responseIndex++ % 3 });
    }

    // Nisan ayni olay karesinde yazilir; PlayerController basis aninda fareyi okur.
    private static void Send(ActionKind kind, Vector2 aimPoint)
    {
        AstralSliceInputRig.PointAtGameplay(aimPoint);
        if (kind == ActionKind.Attack) AstralSliceInputRig.ClickLeft();
        else if (kind == ActionKind.Dash) AstralSliceInputRig.Tap(Key.LeftShift);
        else AstralSliceInputRig.ClickRight(); // Parry; Iblis formunda ayni tus Kanli Kabul'dur
        Count(requests, kind.ToString());
    }

    private static EnemyBase Nearest(Vector2 from, out float distance)
    {
        EnemyBase best = null;
        distance = float.MaxValue;
        foreach (EnemyBase e in UnityEngine.Object.FindObjectsByType<EnemyBase>(FindObjectsInactive.Exclude))
        {
            if (e.IsDying) continue;
            float d = Vector2.Distance(from, e.transform.position);
            if (d >= distance) continue;
            distance = d;
            best = e;
        }
        return best;
    }

    // ------------------------------------------------------------------ senaryo

    private static IEnumerator Scenario()
    {
        report["schema"] = "tb.slice-playtest/1";
        report["generatedAt"] = DateTime.Now.ToString("s");
        report["unity"] = Application.unityVersion;
        report["graphics"] = SystemInfo.graphicsDeviceType + " / " + SystemInfo.graphicsDeviceName;
        report["inputPath"] = "Input System olaylari: sanal klavye ve fare (WASD, sol/sag tik, Sol Shift)";
        AstralSliceInputRig.Begin();
        report["rig"] = "can her kare dolu (olum denemesi haric), captureFramerate " + Fps;

        report["startScene"] = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
        Check("dilimdenBasladi", (string)report["startScene"] == SliceRoot.ScenePath);
        foreach (object o in WaitUntil(() => SliceRoot.Instance != null && SliceRoot.Instance.Player != null, 60f)) yield return o;
        SliceRoot root = SliceRoot.Instance;
        player = root != null ? root.Player : null;
        Check("oyuncuDogdu", player != null);
        if (player == null) yield break;
        SliceState.breathCamera = false; // sabit aci denetimleri cameraIndex'i okur; otomatik kamerayi -tbFikir acip olcer
        Time.captureFramerate = Fps;
        foreach (object o in Frames(60)) yield return o;

        // 1) Yalitim ve ana akistan ayriklik.
        Check("kayitYalitimi", SaveSandbox.Active && SaveManager.Instance != null && SaveManager.Instance.IsSandboxed);
        Check("denemeTohumu", SaveManager.Instance != null && SaveManager.Instance.data.saveSeed == SaveSandbox.TrialSeed);
        Check("anaAkisKapali", UnityEngine.Object.FindAnyObjectByType<PauseManager>() == null
                               && UnityEngine.Object.FindAnyObjectByType<GameOverManager>() == null);
        Check("derinlikKamerasi", IsoStage.Active);
        BoxCollider2D[] walls = GameObject.Find("SliceRoom(Clone)") != null
            ? GameObject.Find("SliceRoom(Clone)").GetComponentsInChildren<BoxCollider2D>() : new BoxCollider2D[0];
        Check("dortDuvar", walls.Length == 4 && walls.All(c => !c.isTrigger));
        int blockers = Blockers().Length;
        report["blockers"] = blockers;
        Check("yerlesimEngelleri", !File.Exists(AstralSliceBuilder.LayoutPath) || blockers > 0);

        // 2) Silahlar: gercek kusanma yolu ve takilan gorsel.
        var weaponRows = new List<object>();
        HeroWeaponSocket socket = UnityEngine.Object.FindAnyObjectByType<HeroWeaponSocket>();
        for (int i = 0; i < root.weapons.Length; i++)
        {
            root.SetWeapon(i);
            foreach (object o in Frames(20)) yield return o;
            weaponRows.Add(new Dictionary<string, object>
            {
                ["weapon"] = root.weapons[i].weaponName,
                ["equipped"] = player.currentWeapon == root.weapons[i],
                ["visual"] = socket != null && socket.ActiveEntry != null ? socket.ActiveEntry.weaponId : null
            });
            Check("silah:" + root.weapons[i].name, player.currentWeapon == root.weapons[i] && socket != null && socket.ActiveEntry != null);
            Shot("silah_" + i);
        }
        report["weapons"] = weaponRows;
        root.SetWeapon(0);

        if (HasArg("-tbAyirici"))
        {
            report["kisaTur"] = "yalniz ayirici kosuldu; oteki bolumler BILEREK kosmadi";
            foreach (object o in Section("ayirici", "ayiriciTamam", () => Discriminator())) yield return o;
            yield break;
        }

        if (HasArg("-tbKarsilastir"))
        {
            report["kisaTur"] = "yalniz karsilastirma kosuldu; oteki bolumler BILEREK kosmadi";
            foreach (object o in Section("karsilastirma", "karsilastirmaTamam", () => Comparison())) yield return o;
            yield break;
        }

        if (HasArg("-tbFikir"))
        {
            report["kisaTur"] = "yalniz fikir denemesi kosuldu; oteki bolumler BILEREK kosmadi";
            foreach (object o in Section("fikir", "fikirKareleriAlindi", () => IdeaShots())) yield return o;
            yield break;
        }

        if (HasArg("-tbSequenceOnly"))
        {
            report["kisaTur"] = "yalniz ardisikKareler kosuldu; oteki bolumler BILEREK kosmadi";
            foreach (object o in Section("ardisikKareler", "ardisikKarelerAlindi", () => SequenceShots(SliceRoot.Instance))) yield return o;
            yield break;
        }

        if (HasArg("-tbAngleOnly"))
        {
            report["kisaTur"] = "yalniz aciDeneyi ve dogalClashKlip kosuldu; oteki bolumler BILEREK kosmadi";
            foreach (object o in Section("aciDeneyi", "aciDeneyiOlculdu", () => AngleExperiment())) yield return o;
            foreach (object o in Section("dogalClashKlip", "dogalClashKlipOlculdu", () => NaturalClashClips())) yield return o;
            yield break;
        }

        Vector2 bornAt = player.transform.position;
        foreach (object o in Section("baslangic", "baslangicDogusGuvenli", () => StartChecks(bornAt))) yield return o;
        foreach (object o in Section("titreme", "titremeZCakismasiYok", () => FlickerChecks())) yield return o;
        foreach (object o in Section("onPlan", "onPlanEkranPayi", () => ForegroundChecks())) yield return o;
        foreach (object o in Section("girdi", "tamamlandi:girdi", () => InputChecks(SliceRoot.Instance))) yield return o;
        foreach (object o in Section("gorunum", "tamamlandi:gorunum", () => LookChecks(SliceRoot.Instance))) yield return o;
        foreach (object o in Section("karakter", "tamamlandi:karakter", () => CharacterChecks(SliceRoot.Instance))) yield return o;
        foreach (object o in Section("animasyon", "tamamlandi:animasyon", () => AnimationChecks(SliceRoot.Instance))) yield return o;
        keepAway = true;
        foreach (object o in Section("hareket", "ayakKaymasiOlculdu", () => MotionChecks(SliceRoot.Instance))) yield return o;
        if (HasArg("-tbSmooth")) foreach (object o in Section("yumusatma", "yumusatmaIsinlanmadaSifir", () => SmoothingChecks(SliceRoot.Instance))) yield return o;
        if (HasArg("-tbHeading")) foreach (object o in Section("yon", "yonOlculdu", () => HeadingChecks(SliceRoot.Instance))) yield return o;
        if (HasArg("-tbExtra")) foreach (object o in Section("buyukKilic", "buyukKilicGirdiOlculdu", () => GreatswordInput(SliceRoot.Instance))) yield return o;
        keepAway = false;

        // 3) Asama 1-3, gercek saldirilar ve savunmalar.
        var phaseRows = new List<object>();
        report["phases"] = phaseRows;
        for (int phase = 0; phase < root.phases.Length; phase++)
        {
            // Form dogumdan once ayarlanir: RouteEnemySubstitution dogum anindaki forma gore dusman cevirir.
            root.SetForm(TempoBladeForm.None);
            // Uzun olcumlerde oyuncu egitim dusmanini oldurup dalgayi ilerletebilir: ilk dalga da gerekiyorsa bastan kurulur.
            if (phase > 0 || root.Phase != 0 || Living().Count != 1)
            {
                root.StartPhase(phase);
                foreach (object o in Frames(30)) yield return o;
            }
            int wanted = root.phases[phase].waves[0].enemyGroups.Sum(g => g.count);
            foreach (object o in WaitUntil(() => Living().Count >= wanted, 20f)) yield return o;
            List<EnemyBase> spawned = Living();
            var row = new Dictionary<string, object>
            {
                ["phase"] = root.phases[phase].name,
                ["planned"] = wanted,
                ["spawned"] = spawned.Count,
                ["types"] = string.Join(", ", spawned.GroupBy(e => e.GetType().Name).OrderBy(g => g.Key).Select(g => g.Key + " x" + g.Count()))
            };
            phaseRows.Add(row);
            foreach (object o in Frames(10)) yield return o;
            DressChecks(root, spawned, row, phase);
            var scaleLog = new List<object>();
            row["scaleTimeline"] = scaleLog;
            ScaleSnapshot(root, spawned, "0", scaleLog);
            foreach (object o in Frames(1)) yield return o;
            ScaleSnapshot(root, spawned, "+1", scaleLog);
            foreach (object o in Frames(9)) yield return o;
            ScaleSnapshot(root, spawned, "+10", scaleLog);
            foreach (object o in Frames(20)) yield return o;
            ScaleSnapshot(root, spawned, "+30", scaleLog);
            if (phase == 1 && HasArg("-tbSliceShots")) EnemyCloseUps(spawned);
            if (phase == 1) foreach (object o in Section("elit", "elitGeriKapandi", () => EliteChecks(SliceRoot.Instance))) yield return o;
            if (phase == 1) foreach (object o in Section("clash", "clashCiftiOynadi", () => ClashChecks(SliceRoot.Instance))) yield return o;
            Check("dalga" + (phase + 1) + "Dogum", spawned.Count == wanted);
            Check("dalga" + (phase + 1) + "DilimOdasi", RoomManager.Instance.currentRoomData == root.phases[phase]);
            if (phase == 2)
            {
                // Dovusten once: butun kalabalik hayattayken olculur.
                SliceState.lockedTier = 3;
                foreach (object o in Section("editorOlcumu", "tamamlandi:editorOlcumu", () => Perf())) yield return o;
                SliceState.lockedTier = -1;
                foreach (object o in Section("uyari", "tamamlandi:uyari", () => TelegraphChecks(SliceRoot.Instance))) yield return o;
                foreach (object o in Section("kose", "tamamlandi:kose", () => CornerChecks(SliceRoot.Instance))) yield return o;
                foreach (object o in Section("kadraj", "tamamlandi:kadraj", () => FramingChecks())) yield return o;
            }

            if (HasArg("-tbSliceShots") && phase > 0)
                foreach (object o in CameraMatrix(phase == 1 ? "normal" : "kalabalik")) yield return o;

            // Karisik dalga Iblis formunda: parry tusunun yerine gecen Kanli Kabul denenir.
            root.SetForm(phase == 1 ? TempoBladeForm.Demon : TempoBladeForm.None);
            foreach (object o in Frames(30)) yield return o;
            autoFight = true;
            SliceState.smoothVisuals = HasArg("-tbFeetSmooth");
            if (phase == 2 && HasArg("-tbSliceVideo"))
                foreach (object o in Video("kalabalik", 6f)) yield return o;
            if (phase == 2 && HasArg("-tbSliceVideo"))
            {
                foreach (object o in Section("kayit", "kayitParryDashOlum", () => PlayRecording(SliceRoot.Instance))) yield return o;
                foreach (object o in WaitUntil(() => SliceRoot.Instance != null && SliceRoot.Instance.Player != null, 30f)) yield return o;
                foreach (object o in Section("silahKaydi", "silahKaydi:DualBlades", () => WeaponRecordings())) yield return o;
                foreach (object o in WaitUntil(() => SliceRoot.Instance != null && SliceRoot.Instance.Player != null, 30f)) yield return o;
                player = SliceRoot.Instance != null ? SliceRoot.Instance.Player : null;
            }
            foreach (object o in Frames(Fps * (phase == 0 ? 25 : phase == 1 ? 35 : 20))) yield return o;
            autoFight = false;
            SliceState.smoothVisuals = false;
            pending.Clear();
            AstralSliceInputRig.ReleaseAll();
            row["livingAfter"] = Living().Count;
            if (phase == 2)
            {
                if (SliceRoot.Instance != root) // bot kalabaligi bitirdiyse dilim yeniden yuklenmis olabilir
                {
                    foreach (object o in WaitUntil(() => SliceRoot.Instance != null && SliceRoot.Instance.Player != null, 30f)) yield return o;
                    root = SliceRoot.Instance;
                    player = root.Player;
                    notes.Add("dovus turunda dilim kendiliginden yeniden basladi; olum denetimi yeni oturumda");
                }
                root.StartPhase(2);
                foreach (object o in Frames(30)) yield return o;
                foreach (object o in WaitUntil(() => Living().Count >= wanted, 20f)) yield return o;
                foreach (object o in Frames(20)) yield return o;
                foreach (object o in Section("olumKesigi", "kesikOlumDortTur", () => DeathChecks(row))) yield return o;
                // Gercek olum: uyarisi suren bir dusman oldugunde yay bir sure sonra hicbir cizimde kalmamali.
                EnemyBase dying = Living().FirstOrDefault();
                Check("yayOlumIcinDusmanVar", dying != null);
                if (dying != null)
                {
                    EnemyAttackTelegraph t = Telegraph(dying);
                    t.Warn(5f, Vector2.right, 2f, 90f, 0.25f, true);
                    foreach (object o in Frames(3)) yield return o;
                    bool drawn = root.telegraphs.TryGetDrawn(t, out _, out _, out _);
                    var legacy = (MeshRenderer)WedgeRendererField.GetValue(t);
                    dying.TakeDamage(100000f);
                    foreach (object o in Frames(20)) yield return o;
                    row["deathWedge"] = new Dictionary<string, object>
                    {
                        ["drawnBefore"] = drawn, ["died"] = dying == null || dying.IsDying, ["stillDrawn"] = root.telegraphs.TryGetDrawn(t, out _, out _, out _),
                        ["legacyStillShown"] = legacy != null && legacy.enabled
                    };
                    Check("yayOlumdeKalkiyor", drawn && !root.telegraphs.TryGetDrawn(t, out _, out _, out _) && (legacy == null || !legacy.enabled));
                }
                if (HasArg("-tbHooks"))
                    foreach (object o in Section("kanca", "kancaSonrasiDilimAcik", () => HookChecks(SliceRoot.Instance, wanted))) yield return o;
                if (HasArg("-tbExtra"))
                {
                    foreach (object o in Section("beyazLeke", "dilimdeBeyazLekeYok", () => BlobProof(SliceRoot.Instance, wanted))) yield return o;
                    foreach (object o in Section("kivilcim", "kivilcimDilimRengi", () => SprayProof(SliceRoot.Instance))) yield return o;
                }
            }
            Check("dalga" + (phase + 1) + "EngelIcindeKimseYok", !Living().Select(e => (Vector2)e.transform.position)
                .Append((Vector2)player.transform.position).Any(q => Blockers().Any(b => b.OverlapPoint(q))));
        }
        root.SetForm(TempoBladeForm.None);
        if (HasArg("-tbExtra"))
        {
            foreach (object o in Section("gercekSaldiri", "gercekSaldiriUcKez", () => RealAttacks(SliceRoot.Instance))) yield return o;
            foreach (object o in Section("menzilDisiClash", "menzilDisiClashSiradanTepki", () => ClashOutOfReach(SliceRoot.Instance))) yield return o;
            foreach (object o in Section("olcekKorumasi", "olcekKorumasiGeriAliniyor", () => ScaleGuardChecks(SliceRoot.Instance))) yield return o;
            foreach (object o in Section("olcekKapatma", "olcekKorumasiKapatmaVeYokEtme", () => GuardLifecycle(SliceRoot.Instance))) yield return o;
            foreach (object o in Section("bakis", "bakisYasamDongusu", () => FacingLifecycle(SliceRoot.Instance))) yield return o;
            foreach (object o in Section("saldiriOlcutu", "saldiriAlaniCizimleAyni", () => AttackAudit(SliceRoot.Instance))) yield return o;
            foreach (object o in Section("bakisBirakma", "bakisBirakmaOlculdu", () => FacingRelease(SliceRoot.Instance))) yield return o;
            foreach (object o in Section("ayrikKare", "ayrikKareOlculdu", () => DetachedFrame(SliceRoot.Instance))) yield return o;
            foreach (object o in Section("koseTekrar", "koseTekrarOlculdu", () => CornerRepeats())) yield return o;
            if (HasArg("-tbSequence")) foreach (object o in Section("ardisikKareler", "ardisikKarelerAlindi", () => SequenceShots(SliceRoot.Instance))) yield return o;
            foreach (object o in Section("dogalDalga", "dogumdanBeriOlcekSabit", () => SpawnScaleTimeline())) yield return o;
            // Dilim bu arada kendini bastan baslatmis olabilir: eski kok ve oyuncu kullanilmaz.
            root = SliceRoot.Instance;
            player = root != null ? root.Player : null;
            Check("olcekTestindenSonraOyuncuVar", root != null && player != null && !player.IsDead);
        }

        // 4) Olum: gercek TakeDamage, dilim ana akisa cikmadan yeniden yuklenmeli.
        keepAlive = false;
        SliceRoot before = root;
        double deathAt = EditorApplication.timeSinceStartup;
        while (player != null && !player.IsDead && EditorApplication.timeSinceStartup - deathAt < 30.0)
        {
            player.TakeDamage(player.maxHealth * 2f);
            yield return null;
        }
        Check("oyuncuOldu", player != null && player.IsDead);
        foreach (object o in WaitUntil(() => SliceRoot.Instance != null && SliceRoot.Instance != before && SliceRoot.Instance.Player != null, 30f))
            yield return o;
        bool reloaded = SliceRoot.Instance != null && SliceRoot.Instance != before;
        Check("olumdenSonraDilimYenilendi", reloaded
            && UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == SliceRoot.ScenePath);
        Check("yenidenYuklemedeYalitim", SaveManager.Instance != null && SaveManager.Instance.IsSandboxed);
        player = reloaded ? SliceRoot.Instance.Player : null;
        Check("yenidenBaslayanCanli", player != null && !player.IsDead && player.currentHealth > 0f);
        if (player == null) yield break;

        // 5) Dalgalar StartPhase CAGRILMADAN ilerlemeli, son dalgadan sonra dilim yeniden baslamali.
        keepAlive = true;
        combatFeet = CombatFeetRows();
        foreach (object o in Section("kendiligindenIlerleme", "yenidenBaslamadaYalitim", () => AutoProgression())) yield return o;
        // EN SON: normal sahneye gecilir, dilime donulmez. Kayit yalitimi Play bitene kadar acik kalir (tasarim geregi).
        foreach (object o in Section("varliklar", "varlikBellekteAyni_T4", () => AssetChecks())) yield return o;
        foreach (object o in Section("cikisYollari", "cikisYollariTamamlandi", () => ExitRoutes())) yield return o;
        foreach (object o in Section("kapiSizintisi", "normalSahnedeDilimYok", () => LeakChecks())) yield return o;
    }

    /// <summary>
    /// Gorsel yumusatma acik/kapali, 60 ve 120 fps: kare basi adimin dalgalanmasi, duran kare orani, gorsel-oynanis farkinin en
    /// buyugu ve basan bilegin kaymasi. Dash sirasinda fark 0 olmali. Oynanis yolu ve isabet noktasi AYNI kalmali.
    /// </summary>
    private static IEnumerable SmoothingChecks(SliceRoot root)
    {
        var rows = new List<object>();
        report["smoothing"] = new Dictionary<string, object>
        {
            ["note"] = "kontrollu kosu, T0, dusmanlar uzakta; kare hizi captureFramerate ile sabit (gercek ekran hizi degil)",
            ["rows"] = rows
        };
        var smoother = root.GetComponent<SliceVisualSmoothing>();
        Check("yumusatmaVarsayilanKapali", smoother != null && !SliceState.smoothVisuals);
        if (smoother == null) yield break;
        Iso3DVisual visual = player.GetComponentInChildren<Iso3DVisual>(true);
        Animator animator = visual.GetComponentInChildren<Animator>();
        CombatAnimationPlayer clips = player.GetComponentInChildren<CombatAnimationPlayer>(true);
        Transform[] feet = { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) };
        Vector3 up = Iso3DSettings.Tilt * Vector3.up;
        int fpsWas = Time.captureFramerate;
        root.SetWeapon(0);
        SliceState.lockedTier = 0;
        try
        {
            foreach (int fps in new[] { 60, 120 })
            foreach (bool on in new[] { false, true })
            foreach (Key key in new[] { Key.D, Key.W })
            {
                Time.captureFramerate = fps;
                SliceState.smoothVisuals = on;
                player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
                foreach (object o in Frames(fps / 2)) yield return o;
                AstralSliceInputRig.Hold(key, true);
                foreach (object o in Frames(fps / 2)) yield return o;
                var steps = new List<float>();
                var game = new List<float>();
                var planted = new List<float>();
                float worst = 0f;
                int still = 0;
                Vector3 at = visual.transform.position, gameAt = player.transform.position;
                Vector3[] feetAt = feet.Select(f => f.position).ToArray();
                var down = new bool[2];
                string lastClip = "";
                for (int f = 0; f < fps / 5 * 2; f++) // 0,4 sn: iki hizda da tam 20 fizik adimi
                {
                    foreach (object o in Frames(1)) yield return o;
                    float dt = Mathf.Max(1e-4f, Time.deltaTime);
                    Vector3 move = visual.transform.position - at;
                    steps.Add(move.magnitude / dt);
                    if (move.magnitude < 1e-4f) still++;
                    game.Add(Vector3.Distance(player.transform.position, gameAt) / dt);
                    at = visual.transform.position;
                    gameAt = player.transform.position;
                    worst = Mathf.Max(worst, Vector2.Distance(at, gameAt));
                    var slots = Hidden<UnityEngine.Animations.AnimationClipPlayable[]>(clips, "stanceSlots");
                    float[] weights = Hidden<float[]>(clips, "gaitWeight");
                    int gait = 1;
                    for (int s = 2; s < slots.Length; s++) if (slots[s].IsValid() && weights[s] > weights[gait]) gait = s;
                    string path = slots[gait].IsValid() ? AssetDatabase.GetAssetPath(slots[gait].GetAnimationClip()) : "";
                    AnimationClip clip = slots[gait].IsValid() ? slots[gait].GetAnimationClip() : null;
                    int frame = clip != null ? (int)(slots[gait].GetTime() % clip.length * clip.frameRate) : 0;
                    for (int i = 0; i < 2; i++)
                    {
                        bool now = clip != null && InContact(path, i == 0 ? "L" : "R", frame);
                        if (now && down[i] && path == lastClip)
                        {
                            Vector3 foot = feet[i].position - feetAt[i];
                            planted.Add((foot - up * Vector3.Dot(foot, up)).magnitude / dt);
                        }
                        down[i] = now;
                        feetAt[i] = feet[i].position;
                    }
                    lastClip = path;
                }
                AstralSliceInputRig.Hold(key, false);
                float mean = steps.Average();
                rows.Add(new Dictionary<string, object>
                {
                    ["fps"] = fps, ["on"] = on, ["key"] = key.ToString(), ["frames"] = steps.Count,
                    ["visualMean"] = mean, ["visualStd"] = Mathf.Sqrt(steps.Average(v => (v - mean) * (v - mean))),
                    ["stillFrames"] = still, ["gameMean"] = game.Average(), ["maxVisualToGameM"] = worst,
                    ["plantedAnkle"] = Stats(planted)
                });
                if (!on) Check($"yumusatmaKapaliFarkYok:{fps}{key}", worst < 0.001f);
                foreach (object o in Frames(fps / 3)) yield return o;
            }

            // Dash: acikken fark sifirlanmali; isinlanmada da ilk kare oynanis konumundadir.
            Time.captureFramerate = 60;
            SliceState.smoothVisuals = true;
            player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
            foreach (object o in Frames(40)) yield return o;
            AstralSliceInputRig.Hold(Key.D, true);
            foreach (object o in Frames(20)) yield return o;
            AstralSliceInputRig.PointAtGameplay((Vector2)player.transform.position + Vector2.right * 3f);
            AstralSliceInputRig.Tap(Key.LeftShift);
            float dashWorst = 0f;
            int dashFrames = 0;
            for (int f = 0; f < 30; f++)
            {
                foreach (object o in Frames(1)) yield return o;
                if (!dodging) continue;
                dashFrames++;
                dashWorst = Mathf.Max(dashWorst, Vector2.Distance(visual.transform.position, player.transform.position));
            }
            foreach (object o in Frames(10)) yield return o;
            player.transform.position += new Vector3(-3f, 0f, 0f);
            foreach (object o in Frames(1)) yield return o;
            float jump = Vector2.Distance(visual.transform.position, player.transform.position);
            AstralSliceInputRig.Hold(Key.D, false);
            rows.Add(new Dictionary<string, object> { ["dashFrames"] = dashFrames, ["dashMaxVisualToGameM"] = dashWorst, ["afterTeleportM"] = jump });
            Check("yumusatmaDashteSifir", dashFrames > 0 && dashWorst < 0.001f);
            Check("yumusatmaIsinlanmadaSifir", jump < 0.001f);

            // Kullanici karari icin iki kayit: ayni yol, kare atlamadan (60 fps).
            if (HasArg("-tbSliceVideo"))
                foreach (bool on in new[] { false, true })
                {
                    SliceState.smoothVisuals = on;
                    player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
                    foreach (object o in Frames(40)) yield return o;
                    string folder = ShotFolder + "/kareler_yumusatma_" + (on ? "acik" : "kapali");
                    int shot = 0;
                    foreach (Key key in new[] { Key.D, Key.W, Key.A, Key.S })
                    {
                        AstralSliceInputRig.Hold(key, true);
                        for (int f = 0; f < 45; f++)
                        {
                            AssetStudioCapture.CaptureCamera(IsoStage.ActiveCamera, 1280, 720, folder + "/kare_" + shot++.ToString("0000") + ".png", 0);
                            foreach (object o in Frames(1)) yield return o;
                        }
                        AstralSliceInputRig.Hold(key, false);
                    }
                    report["video_yumusatma_" + (on ? "acik" : "kapali")] = folder + " (" + shot + " kare, 60 fps)";
                }
        }
        finally
        {
            SliceState.smoothVisuals = false;
            SliceState.lockedTier = -1;
            Time.captureFramerate = fpsWas;
            AstralSliceInputRig.ReleaseAll();
        }
    }

    /// <summary>
    /// Buyuk kilic: ikinci adim hangi basis zamanlamasinda geliyor. Dilim silahi (oyundaki Dikilitas), hedef sabit ve canli,
    /// perk yok. Rapor olcumdur; sayilara dokunulmaz ve mevcut kirmizi denetim yumusatilmaz.
    /// </summary>
    private static IEnumerable GreatswordInput(SliceRoot root)
    {
        var rows = new List<object>();
        report["greatswordInput"] = rows;
        int slot = Array.FindIndex(root.weapons, w => w.weaponType == WeaponType.Greatsword);
        if (slot < 0)
        {
            Check("buyukKilicGirdiOlculdu", false);
            yield break;
        }
        player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
        EnemyBase keep = dummy;
        dummy = Living().FirstOrDefault();
        foreach (WeaponSO weapon in new[] { root.weapons[slot] })
        {
            player.EquipWeapon(weapon);
            // Ilk vurustan sonraki tek basisin ani (sn); son satir tampona guvenmeden surekli 8 karede bir basar.
            foreach (float pressAt in new[] { 0.25f, 0.5f, 0.75f, 0.95f, 1.05f, 1.15f, -1f })
            {
                foreach (object o in Frames(150)) yield return o; // onceki kombo ve pencere kapansin
                var steps = new List<int>();
                var times = new List<float>();
                float began = -1f, windowOpen = -1f, windowClosed = -1f;
                void Record(PlayerAttackFeedbackData data)
                {
                    if (data.comboStep < 0) return;
                    if (began < 0f) began = Time.time;
                    steps.Add(data.comboStep);
                    times.Add(Time.time - began);
                }
                player.OnAttackStarted += Record;
                bool second = false;
                int lastPress = 0;
                AstralSliceInputRig.PointAtGameplay((Vector2)player.transform.position + Vector2.right * 2f);
                AstralSliceInputRig.ClickLeft(2);
                for (int f = 0; f < 150; f++)
                {
                    foreach (object o in Frames(1)) yield return o;
                    float window = (float)ComboWindowField.GetValue(player);
                    if (began >= 0f && steps.Count == 1)
                    {
                        if (window > 0f && windowOpen < 0f) windowOpen = Time.time - began;
                        if (window <= 0f && windowOpen >= 0f && windowClosed < 0f) windowClosed = Time.time - began;
                    }
                    bool press = began >= 0f && (pressAt < 0f ? f - lastPress >= 8 : !second && Time.time - began >= pressAt);
                    if (!press) continue;
                    second = true;
                    lastPress = f;
                    AstralSliceInputRig.PointAtGameplay((Vector2)player.transform.position + Vector2.right * 2f);
                    AstralSliceInputRig.ClickLeft(2);
                }
                player.OnAttackStarted -= Record;
                rows.Add(new Dictionary<string, object>
                {
                    ["weapon"] = weapon.name, ["press"] = pressAt < 0f ? "8 karede bir" : pressAt.ToString("F2") + " sn",
                    ["steps"] = string.Join(",", steps), ["startTimes"] = string.Join(", ", times.Select(v => v.ToString("F3"))),
                    ["windowOpen"] = windowOpen, ["windowClosed"] = windowClosed,
                    ["targetAlive"] = dummy != null && !dummy.IsDying
                });
            }
        }
        dummy = keep;
        root.SetWeapon(0);
        foreach (object o in Frames(60)) yield return o;
        Check("buyukKilicGirdiOlculdu", rows.Count == 7 && rows.All(r => ((string)((Dictionary<string, object>)r)["steps"]).Length > 0));
    }

    /// <summary>
    /// Donmus parcaciklarla acik / kapali / acik. Oyun hizi bekleme sirasinda geri acilabildigi icin yalniz timeScale'e
    /// guvenilmez: sistemler Pause edilir. Her karede canli parcacik sayisi yazilir; biri 0 ise kanit gecersizdir.
    /// </summary>
    private static IEnumerable OnOffOn(string name, List<ParticleSystem> systems, Vector3 foot, float settle, Dictionary<string, object> row)
    {
        var renderers = systems.Select(s => s.GetComponent<ParticleSystemRenderer>()).Where(r => r != null).ToList();
        int Alive() => systems.Where(s => s != null).Sum(s => s.particleCount);
        float scaleWas = Time.timeScale;
        var counts = new List<object>();
        foreach (ParticleSystem s in systems) s.Pause(false);
        try
        {
            double until = EditorApplication.timeSinceStartup + settle; // olceksiz efektler (kesik govde, flaslar) bitsin
            while (EditorApplication.timeSinceStartup < until)
            {
                Time.timeScale = 0f;
                foreach (object o in Frames(1)) yield return o;
            }
            for (int pass = 0; pass < 3; pass++)
            {
                foreach (ParticleSystemRenderer r in renderers) if (r != null) r.forceRenderingOff = pass == 1;
                for (int f = 0; f < 3; f++)
                {
                    Time.timeScale = 0f;
                    foreach (object o in Frames(1)) yield return o;
                }
                counts.Add(Alive());
                CloseUpAt(name + (pass == 0 ? "_1_acik" : pass == 1 ? "_2_kapali" : "_3_acik"), foot, 900);
            }
        }
        finally
        {
            foreach (ParticleSystemRenderer r in renderers) if (r != null) r.forceRenderingOff = false;
            foreach (ParticleSystem s in systems) if (s != null) s.Play(false);
            Time.timeScale = 1f; // scaleWas vurus duraklamasinin yavas degeri olabilir (t3j: oyun yavas kaldi)
            row["timeScaleWas"] = scaleWas;
        }
        row["aliveInShots"] = counts;
        Check(name + "ParcacikCanli", renderers.Count > 0 && counts.Count == 3 && counts.All(c => (int)c > 0));
    }

    /// <summary>
    /// Beyaz leke: ayni olumde, oyun zamani durmusken yalniz pfDeathEffect parcacik renderer'lari acik / kapali / yeniden acik.
    /// Ilk ve son kare ayni kalmali (gurultu); hukum goruntuden ve piksel farkindan verilir.
    /// </summary>
    private static IEnumerable BlobProof(SliceRoot root, int wanted)
    {
        foreach (object o in FreshWave(root, wanted)) yield return o;
        EnemyBase target = Living().FirstOrDefault(e => e.GetType().Name == "EnemyDuelist");
        Check("lekeHedefiVar", target != null);
        if (target == null) yield break;
        keepAway = true;
        deathTarget = target;
        player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
        for (int f = 0; f < 40; f++)
        {
            target.transform.position = new Vector3(HomePoint.x + 2.5f, HomePoint.y, target.transform.position.z);
            if (f % 10 == 0) target.Stun(1f);
            foreach (object o in Frames(1)) yield return o;
        }
        Vector3 foot = target.GetComponentInChildren<Iso3DVisual>(true).transform.position;
        target.TakeDamage(100000f);
        foreach (object o in Frames(18)) yield return o;
        List<ParticleSystem> particles = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude)
            .Where(s => s.transform.root.name.StartsWith("pfDeathEffect", StringComparison.Ordinal)).ToList();
        if (particles.Count == 0)
        {
            keepAway = false;
            deathTarget = null;
            report["blobProof"] = new Dictionary<string, object> { ["particleSystems"] = 0, ["note"] = "dilimde pfDeathEffect dogmadi (kanit: t3j acik/kapali kareleri)" };
            CloseUpAt("leke_yok", foot, 900);
            Check("dilimdeBeyazLekeYok", true);
            yield break;
        }
        Check("dilimdeBeyazLekeYok", false);
        var blob = new Dictionary<string, object>();
        string materials = string.Join(", ", particles.Select(s => s.GetComponent<ParticleSystemRenderer>())
            .Where(r => r != null && r.sharedMaterial != null).Select(r => r.sharedMaterial.name + " / " + r.sharedMaterial.shader.name).Distinct());
        foreach (object o in OnOffOn("leke", particles, foot, 1.2f, blob)) yield return o;
        keepAway = false;
        deathTarget = null;
        report["blobProof"] = new Dictionary<string, object>
        {
            ["particleSystems"] = particles.Count, ["materials"] = materials, ["shots"] = blob,
            ["method"] = "pfDeathEffect Pause ile donuk; 1,2 sn sonra (kesik govde bitti) acik / yalniz pfDeathEffect kapali / yeniden acik"
        };
        Check("lekeParcacigiBulundu", particles.Count > 0);
    }

    /// <summary>
    /// Kirmizi bloklar: gercek hasardan 3 kare sonra zaman durur; yalniz HitSpray renderer'i acik / kapali / yeniden acik.
    /// Hasar islenmezse ya da parcacik yoksa denetim duser.
    /// </summary>
    private static IEnumerable SprayProof(SliceRoot root)
    {
        keepAway = true;
        player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
        foreach (object o in Frames(90)) yield return o;
        float lost = 0f;
        for (int tries = 0; tries < 10 && lost <= 0.01f; tries++)
        {
            if (tries > 0) foreach (object o in Frames(30)) yield return o;
            float was = player.currentHealth;
            player.TakeDamage(player.maxHealth * 0.2f);
            lost = (was - player.currentHealth) / player.maxHealth;
        }
        foreach (object o in Frames(3)) yield return o;
        ParticleSystem spray = UnityEngine.Object.FindObjectsByType<HitSpray>(FindObjectsInactive.Exclude)
            .Select(s => s.GetComponent<ParticleSystem>()).FirstOrDefault(s => s != null);
        int alive = spray != null ? spray.particleCount : 0;
        string colors = "";
        var sprayRow = new Dictionary<string, object>();
        if (spray != null && alive > 0)
        {
            var live = new ParticleSystem.Particle[alive];
            int n = spray.GetParticles(live);
            colors = string.Join(" ", live.Take(Mathf.Min(n, 6)).Select(p => ColorUtility.ToHtmlStringRGB(p.startColor)));
            Vector3 foot = player.GetComponentInChildren<Iso3DVisual>(true).transform.position;
            foreach (object o in OnOffOn("kivilcim", new List<ParticleSystem> { spray }, foot, 1.2f, sprayRow)) yield return o;
        }
        keepAway = false;
        report["sprayProof"] = new Dictionary<string, object> { ["lost"] = lost, ["particles"] = alive, ["startColors"] = colors, ["shots"] = sprayRow };
        Check("kivilcimKanitiCekildi", lost > 0.01f && alive > 0);
        bool palette = false;
        if (colors.Length > 0)
        {
            palette = true;
            foreach (string hex in colors.Split(' '))
            {
                // Kemik (#DCD6CC) ile mor (#8B5CF6) arasinda dogrusal: kirmizi baskin olamaz.
                if (!ColorUtility.TryParseHtmlString("#" + hex, out Color c) || c.b < c.r - 0.08f) palette = false;
            }
        }
        Check("kivilcimDilimRengi", palette);
    }

    /// <summary>
    /// On plan: iki parca, yalniz solabilen malzeme, collider yok; korunan nokta varken solar, birakilinca geri gelir. Ekran
    /// payi ayni anda acik/kapali karelerden (dort aci + Capraz 35, 16:9) ve acik/acik gurultusuyle olculur: en cok yuzde 8.
    /// Gurultu farkin yarisini gecerse deger olculemedi sayilir. 16:10 burada olculmez.
    /// </summary>
    // Parca Time.unscaledDeltaTime ile solar (7/sn) ve doner (1,8/sn: 0,95 icin 0,53 sn). Eski test 120 KARE bekliyordu; bu,
    // 60 karede 2 sn demekti ama hizli editorde cok daha kisa surer. Amaclanan 2 sn artik gecen OLCEKSIZ sureyle beklenir.
    private const float FadeSettle = 2f, FadeProtect = 1f;
    private const int FadeFrameCap = 4000;

    /// <summary>Kare basina saatler. captureDeltaTime altinda unscaled saatin nasil aktigi VARSAYILMAZ, yazilir.</summary>
    private sealed class ClockLog
    {
        private readonly double real = EditorApplication.timeSinceStartup, unscaled = Time.unscaledTimeAsDouble;
        private readonly float scaled = Time.time;
        private int last = Time.frameCount;
        public float sumUnscaled, sumScaled;
        public int frames, missed, slow;
        public bool complete;

        /// <summary>Yeni kare islendiyse true.</summary>
        public bool Sample()
        {
            int now = Time.frameCount;
            if (now == last) return false;
            missed += now - last - 1;
            last = now;
            frames++;
            sumUnscaled += Time.unscaledDeltaTime;
            sumScaled += Time.deltaTime;
            if (Time.timeScale < 0.99f) slow++;
            return true;
        }

        public Dictionary<string, object> Report() => new Dictionary<string, object>
        {
            ["frames"] = frames, ["missedFrames"] = missed, ["slowScaleFrames"] = slow, ["complete"] = complete,
            ["sumUnscaledDelta"] = sumUnscaled, ["sumDelta"] = sumScaled, ["unscaledTime"] = Time.unscaledTimeAsDouble - unscaled,
            ["gameTime"] = Time.time - scaled, ["realSeconds"] = EditorApplication.timeSinceStartup - real,
            ["captureDeltaTime"] = Time.captureDeltaTime
        };
    }

    /// <summary>En az minFrames kare VE seconds olceksiz sure gecene kadar bekler. Kare siniri dolarsa complete false kalir.</summary>
    private static IEnumerable UnscaledWait(float seconds, int minFrames, ClockLog clock, Action before = null, Action after = null)
    {
        while (clock.frames < FadeFrameCap && (clock.frames < minFrames || clock.sumUnscaled < seconds))
        {
            before?.Invoke();
            foreach (object o in Frames(1)) yield return o;
            if (clock.Sample()) after?.Invoke();
        }
        clock.complete = clock.frames >= minFrames && clock.sumUnscaled >= seconds;
    }

    // Sinir eskisiyle ayni.
    private static bool FadeOk(float before, float hidden, float back) => before > 0.95f && hidden < 0.05f && back > 0.95f;

    private static bool? LeftBlocked(AstralForeground fore)
    {
        if (!(typeof(AstralForeground).GetField("pieces", Private)?.GetValue(fore) is IEnumerable pieces)) return null;
        foreach (object piece in pieces)
            if (piece.GetType().GetField("right")?.GetValue(piece) is bool right && !right)
                return piece.GetType().GetField("blocked")?.GetValue(piece) as bool?;
        return null;
    }

    /// <summary>
    /// Solma ve geri donus, ardindan iki karsi deneme (ikisi de AYNI sinirda kalmali): geri donmeyen parca ve cok kisa bekleme.
    /// Donus beklenirken parca yeniden kapanirsa bu ayri neden olarak yazilir; sonuc yine ayni sinirla verilir.
    /// </summary>
    private static IEnumerable FadeTrial(AstralForeground fore, Dictionary<string, object> row)
    {
        // Solma: kadrajin sol alt kosesindeki zemin noktasi korunur (ekrandan zemine isin).
        SliceState.diagonal = false;
        SliceState.cameraIndex = 1;
        var settle = new ClockLog();
        foreach (object o in UnscaledWait(FadeSettle, 150, settle)) yield return o;
        Camera stage = IsoStage.ActiveCamera;
        Vector3 up = Iso3DSettings.Tilt * Vector3.up;
        Ray ray = stage.ViewportPointToRay(new Vector3(0.05f, 0.08f, 0f));
        Vector3 corner = ray.origin + ray.direction * (-Vector3.Dot(ray.origin, up) / Vector3.Dot(ray.direction, up));
        Action protect = () => fore.Protect(new Vector2(corner.x, corner.y));
        float before = fore.Fade(false);
        var closing = new ClockLog();
        foreach (object o in UnscaledWait(FadeProtect, 60, closing, protect)) yield return o;
        float hidden = fore.Fade(false);

        var trace = new List<object>();
        int reblocked = 0, unread = 0;
        var opening = new ClockLog();
        foreach (object o in UnscaledWait(FadeSettle, 120, opening, null, () =>
                 {
                     bool? blocked = LeftBlocked(fore);
                     if (!blocked.HasValue) unread++;
                     else if (blocked.Value && opening.frames > 2) reblocked++; // ilk iki kare: son Protect hala islenmis olabilir
                     trace.Add((blocked.HasValue ? blocked.Value ? "K" : "A" : "?") + " " + fore.Fade(false).ToString("F3")
                               + " dt" + (Time.unscaledDeltaTime * 1000f).ToString("F1"));
                 })) yield return o;
        float back = fore.Fade(false);
        bool complete = settle.complete && closing.complete && opening.complete;

        // Karsi deneme 1: koruma hic kalkmaz. 2: koruma kalkar ama yalniz ~0,1 sn beklenir.
        var stuck = new ClockLog();
        foreach (object o in UnscaledWait(FadeProtect, 60, new ClockLog(), protect)) yield return o;
        foreach (object o in UnscaledWait(FadeSettle, 120, stuck, protect)) yield return o;
        float stuckBack = fore.Fade(false);
        var brief = new ClockLog();
        foreach (object o in UnscaledWait(0.1f, 1, brief)) yield return o;
        float briefBack = fore.Fade(false);
        foreach (object o in UnscaledWait(FadeSettle, 120, new ClockLog())) yield return o;

        bool stuckCaught = stuck.complete && !FadeOk(before, hidden, stuckBack);
        bool briefCaught = brief.complete && !FadeOk(before, hidden, briefBack);
        row["fade"] = $"once {before:F2}, korunurken {hidden:F2}, birakinca {back:F2}";
        row["fadeClocks"] = new Dictionary<string, object>
        {
            ["settle"] = settle.Report(), ["protect"] = closing.Report(), ["return"] = opening.Report(), ["brief"] = brief.Report()
        };
        row["fadeReturnFrames"] = trace; // K: kapali (engelli), A: acik; solma; olceksiz kare suresi (ms)
        row["fadeReblockedFrames"] = reblocked;
        row["fadeUnreadFrames"] = unread;
        row["fadeReason"] = !complete ? "bekleme tamamlanamadi (kare siniri)" : FadeOk(before, hidden, back) ? "gecti"
            : reblocked > 0 ? "parca donerken yeniden kapandi (" + reblocked + " kare)" : "yeniden kapanma yok, sinir tutmadi";
        row["fadeCounters"] = $"geri donmeyen {stuckBack:F2} yakalandi={stuckCaught}, kisa bekleme {briefBack:F2} yakalandi={briefCaught}";
        Check("onPlanSoluyorVeDonuyor", complete && FadeOk(before, hidden, back));
        Check("onPlanKarsiDenemeler", stuckCaught && briefCaught);
    }

    private static IEnumerable ForegroundChecks()
    {
        var rows = new List<object>();
        var row = new Dictionary<string, object> { ["shareByView"] = rows };
        report["foreground"] = row;
        AstralForeground fore = AstralForeground.Instance;
        Check("onPlanKuruldu", fore != null && fore.leftPrefab != null && fore.rightPrefab != null);
        if (fore == null) yield break;
        Renderer[] renderers = fore.GetComponentsInChildren<Renderer>(true);
        Check("onPlanMalzeme", renderers.Length >= 2 && renderers.SelectMany(r => r.sharedMaterials)
            .All(m => m != null && m.shader != null && m.shader.name == "TempoBlade/AstralForeground"));
        Check("onPlanColliderYok", fore.GetComponentsInChildren<Collider>(true).Length == 0
            && fore.GetComponentsInChildren<Collider2D>(true).Length == 0);
        keepAway = true;
        int cameraWas = SliceState.cameraIndex;
        bool diagonalWas = SliceState.diagonal;
        float worst = 0f;
        bool measured = true;
        try
        {
            for (int view = 0; view < 5; view++)
            {
                SliceState.diagonal = view == 4;
                SliceState.cameraIndex = view == 4 ? 1 : view;
                player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
                foreach (object o in UnscaledWait(FadeSettle, 150, new ClockLog())) yield return o;
                float left = fore.Fade(false), right = fore.Fade(true);
                Camera cam = IsoStage.ActiveCamera;
                if (cam == null)
                {
                    measured = false;
                    break;
                }
                // Uc cekim ayni editor adiminda: oyun ilerlemez.
                Texture2D on = AssetStudioCapture.CaptureTexture(cam, 1920, 1080, 0);
                Texture2D again = AssetStudioCapture.CaptureTexture(cam, 1920, 1080, 0);
                foreach (Renderer r in renderers) r.enabled = false;
                Texture2D off = AssetStudioCapture.CaptureTexture(cam, 1920, 1080, 0);
                foreach (Renderer r in renderers) r.enabled = true;
                float share = PixelShare(on, off), noise = PixelShare(on, again);
                foreach (Texture2D t in new[] { on, again, off }) UnityEngine.Object.Destroy(t);
                bool usable = left > 0.95f && right > 0.95f && share > 0f && noise < share * 0.5f;
                if (!usable) measured = false;
                worst = Mathf.Max(worst, share);
                rows.Add(new Dictionary<string, object>
                {
                    ["view"] = view == 4 ? "Capraz 35" : SliceState.CameraAngles[view] + " derece", ["share"] = usable ? (object)share : null,
                    ["rawShare"] = share, ["noise"] = noise, ["fadeLeft"] = left, ["fadeRight"] = right,
                    ["note"] = usable ? "" : "olculemedi: parca solmus ya da gurultu buyuk"
                });
                if (HasArg("-tbSliceShots")) Shot("onPlan_" + (view == 4 ? "capraz" : SliceState.CameraAngles[view].ToString()));
            }

            foreach (object o in FadeTrial(fore, row)) yield return o;
        }
        finally
        {
            foreach (Renderer r in renderers) if (r != null) r.enabled = true;
            SliceState.cameraIndex = cameraWas;
            SliceState.diagonal = diagonalWas;
            keepAway = false;
        }
        row["worstShare"] = worst;
        Check("onPlanEkranPayi", measured && rows.Count == 5 && worst <= 0.08f);
    }

    private static float PixelShare(Texture2D a, Texture2D b)
    {
        Color32[] x = a.GetPixels32(), y = b.GetPixels32();
        if (x.Length != y.Length || x.Length == 0) return -1f;
        int changed = 0;
        for (int i = 0; i < x.Length; i++)
            if (Mathf.Abs(x[i].r - y[i].r) + Mathf.Abs(x[i].g - y[i].g) + Mathf.Abs(x[i].b - y[i].b) > 18) changed++;
        return (float)changed / x.Length;
    }

    /// <summary>
    /// Baslangic noktasi: gercek dogus yeri, kadraj karesi, dort yonde erisim ve dusman dogusu. Eski (0, -3) ve yeni nokta AYNI
    /// turda olculur. Dogus noktalari ve dalga kurallari degismez; hasar bot KAPALIYKEN, dogumdan sonraki ilk 1 sn'de sayilir.
    /// Sinirlar onceden: dogus en az 4 m uzakta, dort yonde en az 2 m yol, ilk 1 sn'de hasar yok.
    /// </summary>
    private static IEnumerable StartChecks(Vector2 bornAt)
    {
        var rows = new List<object>();
        Vector2 fresh = AstralSliceBuilder.PlayerStart, old = new Vector2(0f, -3f);
        var summary = new Dictionary<string, object> { ["bornAt"] = bornAt.ToString("F2"), ["expected"] = fresh.ToString("F2"), ["rows"] = rows };
        report["start"] = summary;
        Check("baslangicKonumu", Vector2.Distance(bornAt, fresh) < 0.5f);
        Check("baslangicYurunebilir", Walkable(fresh) && !Blockers().Any(b => b.OverlapPoint(fresh)));
        SliceRoot root = SliceRoot.Instance;
        if (HasArg("-tbSliceShots"))
            foreach (int tier in new[] { 1, 3 })
            {
                SliceState.lockedTier = tier;
                player.transform.position = new Vector3(fresh.x, fresh.y, player.transform.position.z);
                foreach (object o in Frames(150)) yield return o; // kamera ve kademe otursun
                Shot("baslangic_T" + tier);
            }
        SliceState.lockedTier = -1;

        keepAway = true;
        var reach = new Dictionary<string, object>();
        summary["reachM"] = reach;
        bool free = true;
        foreach (Key key in new[] { Key.D, Key.A, Key.W, Key.S })
        {
            player.transform.position = new Vector3(fresh.x, fresh.y, player.transform.position.z);
            foreach (object o in Frames(15)) yield return o;
            AstralSliceInputRig.Hold(key, true);
            foreach (object o in Frames(60)) yield return o;
            AstralSliceInputRig.Hold(key, false);
            float way = Vector2.Distance(player.transform.position, fresh);
            reach[key.ToString()] = way;
            if (way < 2f || Blockers().Any(b => b.OverlapPoint(player.transform.position))) free = false;
            foreach (object o in Frames(15)) yield return o;
        }
        keepAway = false;
        Check("baslangicDortYonAcik", free);

        bool safe = true;
        int tested = 0;
        foreach (bool isNew in new[] { false, true })
        foreach (int phase in new[] { 0, 0, 0, 0, 0, 0, 1, 2 })
        {
            Vector2 at = isNew ? fresh : old;
            player.transform.position = new Vector3(at.x, at.y, player.transform.position.z);
            foreach (object o in Frames(5)) yield return o;
            root = SliceRoot.Instance;
            int planned = root.phases[phase].waves[0].enemyGroups.Sum(g => g.count);
            root.StartPhase(phase); // oyuncu yerinde kalir
            int Damage() => facts.GetValueOrDefault("DamageTaken") + facts.GetValueOrDefault("HeavyDamageTaken");
            var known = new HashSet<EnemyBase>(Living()); // StartRoom eskileri bu karenin sonunda yok eder
            var born = new Dictionary<EnemyBase, float>();
            float nearest = float.MaxValue, firstWarning = -1f, began = Time.time;
            int damageBefore = Damage(), earlyDamage = 0;
            for (int f = 0; f < 600; f++)
            {
                foreach (object o in Frames(1)) yield return o;
                foreach (EnemyBase e in Living())
                {
                    if (known.Contains(e) || born.ContainsKey(e)) continue;
                    born[e] = Time.time;
                    nearest = Mathf.Min(nearest, Vector2.Distance(e.transform.position, player.transform.position));
                }
                if (firstWarning < 0f && Living().Any(e => e.GetComponent<EnemyAttackTelegraph>() is EnemyAttackTelegraph t && t.IsWarning))
                    firstWarning = Time.time - began;
                int now = Damage();
                // Hasar, herhangi bir dusmanin dogumundan sonraki ilk 1 sn'de geldiyse erken sayilir (kaynak ayrilmaz: temkinli).
                if (now > damageBefore && born.Values.Any(t => Time.time - t < 1f) && born.Count <= 1) earlyDamage += now - damageBefore;
                damageBefore = now;
                if (born.Count >= planned && Time.time - born.Values.Max() > 1.5f) break;
            }
            bool complete = born.Count >= planned;
            if (complete) tested++;
            // Kalabalikta ilk dusman, sonrakiler dogarken coktan saldirabilir: erken hasar yalniz tek dusman varken sayilir.
            if (isNew && (!complete || nearest < 4f || earlyDamage > 0)) safe = false;
            rows.Add(new Dictionary<string, object>
            {
                ["start"] = isNew ? "yeni" : "eski", ["phase"] = phase, ["planned"] = planned, ["born"] = born.Count,
                ["nearestSpawnM"] = born.Count > 0 ? (object)nearest : null, ["firstWarningSeconds"] = firstWarning, ["earlyDamageFacts"] = earlyDamage
            });
        }
        Check("baslangicTumDogumlarTamam", tested == 16);
        Check("baslangicDogusGuvenli", safe && tested == 16);
        root = SliceRoot.Instance;
        root.StartPhase(0);
        foreach (object o in WaitUntil(() => Living().Count >= 1, 20f)) yield return o;
        player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
        foreach (object o in Frames(30)) yield return o;
    }

    /// <summary>Normal oda: arenasi var, oda sirasi ve acik oda dilimin odasi degil.</summary>
    private static bool NormalRoom(out Dictionary<string, object> detail)
    {
        RunManager run = RunManager.Instance;
        RoomSO room = RoomManager.Instance != null ? RoomManager.Instance.currentRoomData : null;
        List<string> sequence = run != null && run.roomSequence != null
            ? run.roomSequence.Select(r => r != null ? AssetDatabase.GetAssetPath(r) : "bos").ToList() : new List<string>();
        string roomPath = room != null ? AssetDatabase.GetAssetPath(room) : "yok";
        int arenas = UnityEngine.Object.FindObjectsByType<Iso3DArena>(FindObjectsInactive.Exclude).Length;
        bool sliceData = roomPath.Contains("/AstralSlice/") || sequence.Any(p => p.Contains("/AstralSlice/"));
        detail = new Dictionary<string, object>
        {
            ["roomSequence"] = string.Join(", ", sequence.Select(Path.GetFileName).Take(6)), ["currentRoom"] = roomPath,
            ["activeArenas"] = arenas, ["sliceRoomData"] = sliceData, ["runManager"] = run != null
        };
        return run != null && room != null && arenas > 0 && !sliceData;
    }

    /// <summary>
    /// Dilimden NORMAL Gameplay sahnesine gecis (ayni Play oturumu): butun kapilar kapanmali, dilim nesnesi ve ayari kalmamali.
    /// Kayit yalitimi bilerek acik kalir: kapansaydi bellekteki deneme profili gercek kaydin ustune yazilabilirdi.
    /// </summary>
    private static IEnumerable LeakChecks()
    {
        const string normalScene = "Assets/_Project/Scenes/Gameplay.unity";
        var row = new Dictionary<string, object>();
        report["gateLeak"] = row;
        Check("gecistenOnceDilimAcik", AstralSlice.Active && SliceRoot.Instance != null && SaveSandbox.Active);
        autoFight = false;
        AstralSliceInputRig.ReleaseAll();
        player = null;
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(normalScene,
            new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
        foreach (object o in WaitUntil(() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == normalScene
            && UnityEngine.Object.FindAnyObjectByType<PlayerCombat>() != null, 30f)) yield return o;
        foreach (object o in Frames(120)) yield return o;
        bool loaded = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == normalScene
                      && UnityEngine.Object.FindAnyObjectByType<PlayerCombat>() != null;
        var state = new Dictionary<string, bool>
        {
            ["normalSahneYuklendi"] = loaded,
            ["AstralSliceKapali"] = !AstralSlice.Active,
            ["SliceRootYok"] = SliceRoot.Instance == null,
            ["silahKatalogu"] = WeaponVisualCatalogSO.SliceOverride == null,
            ["animasyonKutuphanesi"] = CombatAnimationLibrarySO.SliceOverride == null,
            ["durusKatmani"] = !HeroAnimatorDriver.StanceLayerEnabled && !HeroAnimatorDriver.StanceLayerActive,
            ["isoStage"] = !IsoStage.SliceGroundClip.HasValue && IsoStage.SliceFocusShift == Vector2.zero && IsoStage.SliceYaw == 0f && IsoStage.SliceZoom == 1f,
            ["kapsamVeRig"] = AstralRenderScope.Current == null && AstralTempoDriver.Instance == null && AstralVfxDirector.Instance == null
                              && AstralForeground.Instance == null,
            ["dilimBilesenleri"] = UnityEngine.Object.FindAnyObjectByType<SliceTelegraphs>(FindObjectsInactive.Include) == null
                                   && UnityEngine.Object.FindAnyObjectByType<SliceScaleGuard>(FindObjectsInactive.Include) == null
                                   && UnityEngine.Object.FindAnyObjectByType<SliceVisualSmoothing>(FindObjectsInactive.Include) == null
                                   && UnityEngine.Object.FindAnyObjectByType<AstralCharacterVisual>(FindObjectsInactive.Include) == null
                                   && UnityEngine.Object.FindAnyObjectByType<AstralEnvironment>(FindObjectsInactive.Include) == null,
            ["pipeline"] = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null
                           && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name != "AstralPipeline",
            ["genelShaderDegeri"] = Shader.GetGlobalVector("_AstralTempo") == Vector4.zero,
            ["neonYonetmeni"] = TempoNeonDirector.Instance != null && TempoNeonDirector.Instance.isActiveAndEnabled,
            ["gecisPerdesi"] = UnityEngine.Object.FindAnyObjectByType<TempoTransitionFX>(FindObjectsInactive.Include) is TempoTransitionFX fx
                               && fx.flashOverlay != null && fx.flashOverlay.enabled
        };
        row["state"] = state.ToDictionary(p => p.Key, p => (object)p.Value);
        row["pipelineName"] = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null
            ? UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name : "yok";
        row["_AstralTempo"] = Shader.GetGlobalVector("_AstralTempo").ToString();
        row["sandboxStillActive"] = SaveSandbox.Active;
        foreach (KeyValuePair<string, bool> p in state)
            if (!p.Value) notes.Add("kapi sizintisi: " + p.Key);
        if (HasArg("-tbSliceShots")) Shot("kapi_normalSahne");
        // Kapi bayraklari kapali olsa da normal oda gelmis mi? RunManager sahneler arasi yasar ve dilimin oda sirasini tasir.
        bool dataClean = NormalRoom(out Dictionary<string, object> carried);
        row["roomDataAfterSlice"] = carried;
        if (!dataClean) notes.Add("OTURUM VERISI: dilimin RunManager'i normal sahnede kaldi (kapi degil; yalniz ayni Play oturumunda gecis)");
        Check("normalOdaDilimVerisiTasimiyor", dataClean);
        // Karsi deneme (yalniz test): eski RunManager kaldirilip AYNI sahne yeniden yuklenince normal arena gelmeli.
        if (RunManager.Instance != null) UnityEngine.Object.Destroy(RunManager.Instance.gameObject);
        foreach (object o in Frames(3)) yield return o;
        PlayerCombat carriedPlayer = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(normalScene,
            new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
        foreach (object o in Frames(5)) yield return o; // eski sahnenin oyuncusu yok edilsin
        foreach (object o in WaitUntil(() => UnityEngine.Object.FindAnyObjectByType<PlayerCombat>() is PlayerCombat p && p != carriedPlayer, 30f))
            yield return o;
        foreach (object o in Frames(120)) yield return o;
        bool restored = NormalRoom(out Dictionary<string, object> clean);
        row["roomDataWithFreshRunManager"] = clean;
        if (HasArg("-tbSliceShots")) Shot("kapi_normalSahne_tazeRun");
        Check("karsiDenemeNormalArenaGeldi", restored);
        row["sandboxNote"] = "SIZINTI DEGIL, BILEREK ACIK: Play bitene kadar deneme profili gercek kaydin ustune yazilamaz";
        Check("gecistenSonraYalitimAcik", SaveSandbox.Active);
        Check("varlikBellekteAyni_Gameplay", CompareAssets("gameplaySonrasi"));
        Check("normalSahnedeDilimYok", state.Values.All(v => v));
    }

    /// <summary>
    /// Dusmanin KENDI uc saldirisi (Warn cagrilmaz, bot kapali, kahraman yerinde). Tasimadan sonra 1 sn hic yay gorulmeden
    /// baslanmaz, sonra kimse tasinmaz. Her karede mekanik nisan, durum, shader ve eski yay agi ayni yonu gostermeli. Asil
    /// soru: kahraman cizilen yayin DISINDAYKEN hasar aliyor mu? Isabet 0,5 m govde payiyla degerlendirilir.
    /// </summary>
    private static IEnumerable RealAttacks(SliceRoot root)
    {
        var rows = new List<object>();
        report["realAttacks"] = rows;
        root.SetForm(TempoBladeForm.None);
        foreach (object o in NewWave(root, 1)) yield return o;
        EnemyBase enemy = Living().FirstOrDefault(e => e.GetType().Name == "EnemyMelee");
        Check("gercekSaldiriDusmaniVar", enemy != null);
        if (enemy == null) yield break;
        keepAway = true;
        deathTarget = enemy; // keepAway bu dusmani tasimaz
        player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
        enemy.transform.position = new Vector3(HomePoint.x + 1.6f, HomePoint.y, enemy.transform.position.z);
        var aimProperty = typeof(EnemyBrain).GetProperty("Aim", Private);
        double until = EditorApplication.timeSinceStartup + 90.0;
        float quietSince = Time.time;
        while (Time.time - quietSince < 1f && EditorApplication.timeSinceStartup < until)
        {
            foreach (object o in Frames(1)) yield return o;
            EnemyAttackTelegraph q = enemy != null ? enemy.GetComponent<EnemyAttackTelegraph>() : null;
            if (q != null && q.TryGetWedge(out _)) quietSince = Time.time;
        }
        bool quiet = Time.time - quietSince >= 1f;
        report["realAttacksStart"] = new Dictionary<string, object>
        {
            ["quiet"] = quiet, ["enemyAlive"] = enemy != null && !enemy.IsDying,
            ["distance"] = enemy != null ? Vector2.Distance(enemy.transform.position, player.transform.position) : -1f,
            ["brain"] = enemy is EnemyBrain startBrain ? startBrain.BrainState.ToString() : "yok"
        };
        int hitOutside = 0, wrongFirst = 0, wrongDraw = 0;
        while (quiet && rows.Count < 3 && enemy != null && !enemy.IsDying && EditorApplication.timeSinceStartup < until)
        {
            bool seen = false, ended = false, striking = false, insideAtStrike = false;
            float firstAngle = -1f, beforeStrike = -1f, aimAtStrike = -1f, worstAim = 0f, worstShader = 0f, worstLegacy = 0f, arc = 0f, reach = 0f;
            string brain = "";
            var aimLog = new List<object>();
            int frames = 0, undrawn = 0, damageBefore = 0;
            while (!ended && enemy != null && !enemy.IsDying && EditorApplication.timeSinceStartup < until)
            {
                foreach (object o in Frames(1)) yield return o;
                EnemyAttackTelegraph t = enemy != null ? enemy.GetComponent<EnemyAttackTelegraph>() : null;
                if (t == null) continue;
                // Bu satir LateUpdate'ten sonra, ayni kare icinde calisiyorsa durum okunur; degilse once gorulen kare sayilmaz.
                bool state = t.TryGetWedge(out EnemyAttackTelegraph.WedgeState w);
                if (!state)
                {
                    if (seen) ended = true;
                    continue;
                }
                Vector2 toPlayer = player.transform.position - enemy.transform.position;
                float angle = Vector2.Angle(w.direction, toPlayer);
                if (!seen)
                {
                    seen = true;
                    firstAngle = angle;
                    arc = w.arcDegrees;
                    reach = w.reach;
                    brain = enemy is EnemyBrain b ? b.BrainState.ToString() : "yok";
                    damageBefore = facts.GetValueOrDefault("DamageTaken") + facts.GetValueOrDefault("HeavyDamageTaken");
                    if (HasArg("-tbSliceShots")) Shot("gercekSaldiri_" + (rows.Count + 1));
                }
                frames++;
                if (!w.striking) beforeStrike = angle;
                if (enemy is EnemyBrain && aimProperty != null)
                {
                    var aim = (Vector2)aimProperty.GetValue(enemy);
                    float aimGap = Vector2.Angle(aim, w.direction);
                    worstAim = Mathf.Max(worstAim, aimGap);
                    if ((frames <= 3 || aimGap > 0.5f) && aimLog.Count < 24)
                        aimLog.Add(frames + " " + ((EnemyBrain)enemy).BrainState + (w.striking ? " vurus" : " uyari") + " nisan-yay "
                                   + aimGap.ToString("F2") + " oyuncu-yay " + angle.ToString("F1"));
                    if (w.striking && !striking) aimAtStrike = Vector2.Angle(aim, toPlayer);
                }
                if (w.striking && !striking)
                {
                    float spare = Mathf.Asin(Mathf.Clamp01(0.5f / Mathf.Max(0.5f, toPlayer.magnitude))) * Mathf.Rad2Deg;
                    insideAtStrike = toPlayer.magnitude <= w.reach + 0.5f && angle <= w.arcDegrees * 0.5f + spare;
                }
                striking |= w.striking;
                if (root.telegraphs.TryGetDrawn(t, out Vector4 shape, out _, out _))
                    worstShader = Mathf.Max(worstShader, Vector2.Angle(w.direction, new Vector2(Mathf.Cos(shape.x), Mathf.Sin(shape.x))));
                else undrawn++;
                Vector3[] old = ((Mesh)WedgeMeshField.GetValue(t)).vertices;
                worstLegacy = old.Length > 21 ? Mathf.Max(worstLegacy, Vector2.Angle(w.direction, old[21])) : 999f;
            }
            if (!seen) break;
            foreach (object o in Frames(6)) yield return o; // hasar olgusu vurus bitisinden sonra yazilabilir
            int damage = facts.GetValueOrDefault("DamageTaken") + facts.GetValueOrDefault("HeavyDamageTaken") - damageBefore;
            if (damage > 0 && !insideAtStrike) hitOutside++;
            if (arc < 180f && firstAngle > 15f) wrongFirst++;
            if (undrawn > 0 || worstShader > 1f || worstLegacy > 1f || worstAim > 1f) wrongDraw++;
            rows.Add(new Dictionary<string, object>
            {
                ["brain"] = brain, ["firstAngle"] = firstAngle, ["angleBeforeStrike"] = beforeStrike, ["aimToPlayerAtStrike"] = aimAtStrike,
                ["arc"] = arc, ["reach"] = reach, ["frames"] = frames, ["struck"] = striking, ["ended"] = ended, ["undrawnFrames"] = undrawn,
                ["aimVsWedge"] = worstAim, ["shaderVsWedge"] = worstShader, ["legacyVsWedge"] = worstLegacy,
                ["playerInsideWedgeAtStrike"] = insideAtStrike, ["damageFacts"] = damage, ["aimLog"] = aimLog
            });
        }
        keepAway = false;
        deathTarget = null;
        int struck = rows.Count(r => (bool)((Dictionary<string, object>)r)["struck"]);
        Check("gercekSaldiriIlkYon15", rows.Count == 3 && wrongFirst == 0);
        Check("gercekSaldiriCizimMekanikAyni", rows.Count == 3 && wrongDraw == 0);
        Check("gercekSaldiriYayDisindaHasarYok", struck == 3 && hitOutside == 0);
        Check("gercekSaldiriUcKez", quiet && rows.Count == 3 && struck == 3);
    }

    /// <summary>
    /// Dalgayi baslatir ve YENI doganlari bekler. StartRoom eskileri karenin SONUNDA yok eder: ayni karede Living() onlari da
    /// bulur ve test yok edilecek bir dusmani secebilir (t3m_0925: uc saldiri ve olcek testi bu yuzden bos kaldi).
    /// </summary>
    private static IEnumerable NewWave(SliceRoot root, int phase)
    {
        var old = new HashSet<EnemyBase>(Living());
        int planned = root.phases[phase].waves[0].enemyGroups.Sum(g => g.count);
        root.StartPhase(phase);
        foreach (object o in WaitUntil(() => Living().Count(e => !old.Contains(e)) >= planned, 30f)) yield return o;
        foreach (object o in Frames(30)) yield return o; // son dogan giyinsin
    }

    /// <summary>Menzil disi Clash: olay isleyicileri dogrudan cagrilir (mekanik Clash yok). Esli klip surmemeli, siradan tepki oynamali.</summary>
    private static IEnumerable ClashOutOfReach(SliceRoot root)
    {
        root.SetForm(TempoBladeForm.None);
        root.SetWeapon(0);
        foreach (object o in NewWave(root, 1)) yield return o;
        EnemyBase duelist = Living().FirstOrDefault(e => e.GetType().Name == "EnemyDuelist");
        var rows = new List<object>();
        report["clashOutOfReach"] = rows;
        Check("menzilDisiClashHazir", duelist != null && root.clashSpacing != null);
        if (duelist == null || root.clashSpacing == null) yield break;
        var heroDriver = player.GetComponentInChildren<HeroAnimatorDriver>(true);
        var enemyDriver = duelist.GetComponentInChildren<EnemyAnimatorDriver>(true);
        var heroClash = typeof(HeroAnimatorDriver).GetMethod("HandleClash", Private);
        var enemyClash = typeof(EnemyAnimatorDriver).GetMethod("HandleClash", Private);
        CombatAnimationPlayer a = player.GetComponentInChildren<CombatAnimationPlayer>(true), b = duelist.GetComponentInChildren<CombatAnimationPlayer>(true);
        keepAway = true;
        deathTarget = duelist; // keepAway bu dusmani tasimasin
        bool ok = true;
        foreach (float distance in new[] { 1.9f, 4f })
        foreach (ClashBand band in new[] { ClashBand.Even, ClashBand.Overwhelm, ClashBand.Crushed })
        {
            for (int f = 0; f < 60; f++)
            {
                player.GetComponent<PlayerController>().IsInvulnerable = true;
                player.transform.position = new Vector3(HomePoint.x - distance * 0.5f, HomePoint.y, player.transform.position.z);
                duelist.transform.position = new Vector3(HomePoint.x + distance * 0.5f, HomePoint.y, duelist.transform.position.z);
                foreach (object o in Frames(1)) yield return o;
            }
            int before = root.clashSpacing.OrdinaryCount;
            var args = new object[] { player.gameObject, duelist, (Vector2)HomePoint, band };
            root.clashSpacing.HandleClash(player.gameObject, duelist, HomePoint, band); // dinleyici sirasindan bagimsiz: suruculerden ONCE
            heroClash.Invoke(heroDriver, args);
            enemyClash.Invoke(enemyDriver, args);
            foreach (object o in Frames(3)) yield return o;
            string h = Path.GetFileNameWithoutExtension(PlayingClip(a, out bool heroAction)), e = Path.GetFileNameWithoutExtension(PlayingClip(b, out bool enemyAction));
            bool paired = heroAction && h.Contains("Clash") || enemyAction && e.Contains("Clash");
            int ordinary = root.clashSpacing.OrdinaryCount - before;
            bool right = distance < 3f ? ordinary == 0 && paired : ordinary == 1 && !paired;
            if (!right) ok = false;
            rows.Add(new Dictionary<string, object>
            {
                ["distance"] = distance, ["band"] = band.ToString(), ["ordinary"] = ordinary, ["pairedClipPlaying"] = paired,
                ["heroClip"] = heroAction ? h : "-", ["enemyClip"] = enemyAction ? e : "-", ["ok"] = right
            });
            foreach (object o in Frames(60)) yield return o;
        }
        player.GetComponent<PlayerController>().IsInvulnerable = false;
        keepAway = false;
        deathTarget = null;
        Check("menzilDisiClashSiradanTepki", ok);
    }

    /// <summary>
    /// Kademe gecisinde egilme: uc kosul (eski gorunum yalniz olcum, dilim koruma KAPALI = hata kasten, dilim koruma acik).
    /// Sola donuk (x eksi) Warden/Duelist. Oyundaki kademe kuculmesi kaldirildi (2026-12-02): kok olcegini TEST oynatir
    /// (x sifirdan gecer). Dusman bileseni kapali tutulur; iki dilim kosulunun serisi kare kare karsilastirilabilir.
    /// </summary>
    private static IEnumerable ScaleGuardChecks(SliceRoot root)
    {
        var rows = new List<object>();
        report["scaleGuard"] = rows;
        var series = new Dictionary<string, List<Vector4>>();
        var stretches = new Dictionary<string, float>();
        bool finite = true, calmYaw = true, wrapped = true, restored = true, connected = true;
        foreach (string mode in new[] { "eski", "dilim_korumasiz", "dilim_korumali" })
        {
            bool legacy = mode == "eski";
            SliceScaleGuard.Allowed = mode != "dilim_korumasiz";
            if (SliceState.legacyLook != legacy) AstralSliceInputRig.Tap(Key.F6);
            foreach (object o in Frames(40)) yield return o;
            foreach (object o in NewWave(root, 1)) yield return o;
            SliceState.lockedTier = 2;
            foreach (object o in Frames(90)) yield return o;
            foreach (string type in new[] { "EnemyWarden", "EnemyDuelist" })
            {
                EnemyBase e = Living().FirstOrDefault(x => x.GetType().Name == type);
                if (e == null)
                {
                    rows.Add(new Dictionary<string, object> { ["mode"] = mode, ["type"] = type, ["error"] = "dusman yok" });
                    wrapped = false;
                    continue;
                }
                e.enabled = false;
                keepAway = true;
                deathTarget = e;
                SliceState.lockedTier = 2;
                foreach (object o in Frames(45)) yield return o;
                Iso3DVisual iso = e.GetComponentInChildren<Iso3DVisual>(true);
                Collider2D body = e.GetComponent<Collider2D>();
                SliceScaleGuard guard = e.GetComponent<SliceScaleGuard>();
                bool isWrapped = guard != null && guard.Wrapped;
                if (mode == "dilim_korumali" && !isWrapped) wrapped = false;
                if (mode != "dilim_korumali" && (isWrapped || iso.transform.parent != e.transform)) restored = false;
                if (iso.gameplayTarget != e.transform || iso.GetComponentInParent<EnemyBase>() != e
                    || e.GetComponentInChildren<EnemyAnimatorDriver>(true) == null || e.GetComponentInChildren<Animator>(true) == null) connected = false;
                Vector3 rest = e.transform.localScale;
                foreach (int tier in new[] { 3, 2 })
                {
                    Vector3 s = rest;
                    e.transform.localScale = new Vector3(-Mathf.Abs(s.x), s.y, s.z); // sola donuk baslangic (test kurulumu)
                    e.transform.position = new Vector3(HomePoint.x + 2.5f, HomePoint.y, e.transform.position.z);
                    foreach (object o in Frames(10)) yield return o;
                    string key = mode + "|" + type + "|T" + tier;
                    var list = series[key] = new List<Vector4>();
                    float worstStretch = 1f, worstSkew = 0f, worstTurn = 0f;
                    Quaternion before = iso.transform.rotation;
                    Vector3 from = e.transform.localScale;
                    Vector3 to = new Vector3(Mathf.Abs(s.x), s.y, s.z) * (tier == 3 ? 0.5f : 0.8f);
                    for (int f = 0; f < 45; f++)
                    {
                        e.transform.localScale = Vector3.Lerp(from, to, (f + 1) / 18f);
                        foreach (object o in Frames(1)) yield return o;
                        Matrix4x4 m = iso.transform.localToWorldMatrix; // lossyScale egilmede yaklasiktir: gercek sutunlar olculur
                        Vector3 x = m.GetColumn(0), y = m.GetColumn(1), z = m.GetColumn(2);
                        float lx = x.magnitude, ly = y.magnitude, lz = z.magnitude;
                        float stretch = Mathf.Max(lx, ly, lz) / Mathf.Max(1e-6f, Mathf.Min(lx, ly, lz));
                        float skew = Mathf.Max(Mathf.Abs(Vector3.Dot(x, y)) / Mathf.Max(1e-6f, lx * ly),
                            Mathf.Abs(Vector3.Dot(x, z)) / Mathf.Max(1e-6f, lx * lz), Mathf.Abs(Vector3.Dot(y, z)) / Mathf.Max(1e-6f, ly * lz));
                        if (float.IsNaN(stretch) || float.IsInfinity(stretch) || float.IsNaN(skew) || float.IsNaN(iso.transform.position.x)) finite = false;
                        worstStretch = Mathf.Max(worstStretch, stretch, Mathf.Abs(lx), 1f / Mathf.Max(1e-6f, lx));
                        worstSkew = Mathf.Max(worstSkew, skew);
                        worstTurn = Mathf.Max(worstTurn, Quaternion.Angle(before, iso.transform.rotation));
                        before = iso.transform.rotation;
                        Physics2D.SyncTransforms(); // iki kosulda da collider BU karenin kok olcegiyle okunur
                        Vector3 size = body != null ? body.bounds.size : Vector3.zero;
                        list.Add(new Vector4(e.transform.localScale.x, e.transform.localScale.y, size.x, size.y));
                        if (f == 9 && HasArg("-tbSliceShots")) CloseUpAt($"olcek_{mode}_{type}_T{tier}", iso.transform.position, 640);
                    }
                    if (mode == "dilim_korumali" && worstTurn > 16f) calmYaw = false; // Iso3DVisual siniri 900 derece/sn = 15 derece/kare
                    stretches[key] = worstStretch;
                    rows.Add(new Dictionary<string, object>
                    {
                        ["mode"] = mode, ["type"] = type, ["toTier"] = tier, ["wrapped"] = isWrapped, ["worstStretch"] = worstStretch,
                        ["worstSkewCos"] = worstSkew, ["worstTurnDegPerFrame"] = worstTurn, ["heldFrames"] = guard != null ? guard.HeldFrames : 0,
                        ["refused"] = guard != null ? guard.Refused : "bilesen yok", ["hasCollider"] = body != null,
                        ["rootXMin"] = list.Min(v => v.x), ["rootXMax"] = list.Max(v => v.x)
                    });
                }
                e.transform.localScale = rest;
                e.enabled = true;
                keepAway = false;
                deathTarget = null;
            }
            SliceState.lockedTier = -1;
        }
        SliceScaleGuard.Allowed = true;
        if (SliceState.legacyLook) AstralSliceInputRig.Tap(Key.F6);
        foreach (object o in Frames(40)) yield return o;

        float worstMechanics = -1f;
        bool compared = true, reproduced = true, repaired = true;
        var alignment = new Dictionary<string, object>();
        var rawSeries = new Dictionary<string, object>();
        foreach (string type in new[] { "EnemyWarden", "EnemyDuelist" })
        foreach (int tier in new[] { 3, 2 })
        {
            string off = $"dilim_korumasiz|{type}|T{tier}", on = $"dilim_korumali|{type}|T{tier}";
            if (!series.TryGetValue(off, out List<Vector4> a) || !series.TryGetValue(on, out List<Vector4> b) || a.Count != 45 || b.Count != 45)
            {
                compared = reproduced = repaired = false;
                continue;
            }
            for (int i = 0; i < a.Count; i++)
            {
                Vector4 d = a[i] - b[i];
                worstMechanics = Mathf.Max(worstMechanics, Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z), Mathf.Abs(d.w));
            }
            // Yalniz tani: -2..+2 kare kaydirmayla en iyi fark. Denetim HAM farka bakar.
            var shifts = new Dictionary<string, object>();
            for (int shift = -2; shift <= 2; shift++)
            {
                float worst = 0f;
                for (int i = 2; i < a.Count - 2; i++)
                {
                    Vector4 d = a[i] - b[i + shift];
                    worst = Mathf.Max(worst, Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Max(Mathf.Abs(d.z), Mathf.Abs(d.w)));
                }
                shifts[shift.ToString()] = worst;
            }
            alignment[type + "|T" + tier] = shifts;
            rawSeries[off] = a.Select(v => (object)v.ToString("F5")).ToList();
            rawSeries[on] = b.Select(v => (object)v.ToString("F5")).ToList();
            if (stretches[off] < 1.1f) reproduced = false;
            if (stretches[on] > 1.01f) repaired = false;
        }
        report["scaleGuardMechanics"] = new Dictionary<string, object>
        {
            ["worstRootOrColliderDifference"] = worstMechanics, ["worstByFrameShift"] = alignment, ["series"] = rawSeries,
            ["note"] = "dilimde koruma kapali ve acik: kok olcegi ile collider sinir boyu ayni kare sirasinda; eski gorunum yalniz olcumdur"
        };
        Check("olcekHatasiUretildi", reproduced);
        Check("olcekKorumasiDuzeltiyor", wrapped && repaired && finite);
        Check("olcekKorumasiYonSicratmiyor", calmYaw);
        Check("olcekKorumasiMekanigeDokunmuyor", compared && worstMechanics >= 0f && worstMechanics < 0.001f);
        Check("olcekKorumasiBaglantilar", connected);
        Check("olcekKorumasiGeriAliniyor", restored);
    }

    /// <summary>
    /// Ayrik karede (kok x = 0) KAPATILAN dusmanin gorseli cizilmemeli, yeniden acilinca (havuz gibi) ayni gorsel dusmanin altina
    /// donmeli; ayrik karede YOK EDILEN dusmandan geriye gorsel kalmamali. Oyunda havuz yok: kapat/ac elle yapilir.
    /// </summary>
    private static IEnumerable GuardLifecycle(SliceRoot root)
    {
        var row = new Dictionary<string, object>();
        report["scaleGuardLifecycle"] = row;
        foreach (object o in NewWave(root, 1)) yield return o;
        EnemyBase e = Living().FirstOrDefault(x => x.GetComponent<SliceScaleGuard>() is SliceScaleGuard g && g.Wrapped);
        Check("olcekKapatmaHazir", e != null);
        if (e == null) yield break;
        keepAway = true;
        deathTarget = e;
        Iso3DVisual visual = e.GetComponentInChildren<Iso3DVisual>(true);
        GameObject enemy = e.gameObject;
        Vector3 scale = enemy.transform.localScale;

        enemy.transform.localScale = new Vector3(0f, scale.y, scale.z);
        bool detached = false;
        for (int f = 0; f < 10 && !detached; f++)
        {
            foreach (object o in Frames(1)) yield return o;
            detached = !visual.transform.IsChildOf(enemy.transform);
        }
        enemy.SetActive(false);
        bool hiddenNow = !visual.gameObject.activeInHierarchy;
        foreach (object o in Frames(5)) yield return o;
        bool hiddenLater = visual != null && !visual.gameObject.activeInHierarchy;
        enemy.transform.localScale = scale;
        enemy.SetActive(true);
        foreach (object o in Frames(3)) yield return o;
        bool back = visual != null && visual.gameObject.activeInHierarchy && visual.transform.IsChildOf(enemy.transform)
                    && Vector2.Distance(visual.transform.position, enemy.transform.position) < 0.5f;

        enemy.transform.localScale = new Vector3(0f, scale.y, scale.z);
        bool again = false;
        for (int f = 0; f < 10 && !again; f++)
        {
            foreach (object o in Frames(1)) yield return o;
            again = visual != null && !visual.transform.IsChildOf(enemy.transform);
        }
        UnityEngine.Object.Destroy(enemy);
        foreach (object o in Frames(3)) yield return o;
        bool gone = visual == null;
        deathTarget = null;
        keepAway = false;
        row["detached"] = detached;
        row["hiddenSameFrame"] = hiddenNow;
        row["hiddenAfter5Frames"] = hiddenLater;
        row["reattachedAfterEnable"] = back;
        row["detachedAgain"] = again;
        row["goneAfterDestroy"] = gone;
        Check("olcekKorumasiKapatmaVeYokEtme", detached && hiddenNow && hiddenLater && back && again && gone);
    }

    /// <summary>
    /// Bakis override'i: uyarida yayin yonune doner ve SetAim'i izler, Cancel'dan sonra en gec bir karede biter, kapi (F6)
    /// kapaninca kalmaz; baskasinin override'ini silmez. Uyari elle acilir, hasar yoktur.
    /// </summary>
    private static IEnumerable FacingLifecycle(SliceRoot root)
    {
        var row = new Dictionary<string, object>();
        report["facingLifecycle"] = row;
        foreach (object o in NewWave(root, 1)) yield return o;
        EnemyBase e = Living().FirstOrDefault(x => x.GetType().Name == "EnemyDuelist" && x.GetComponent<SliceEnemyFacing>() != null
            && x.GetComponentInChildren<IsoFacingController>(true) != null);
        Check("bakisHazir", e != null && root.clashSpacing != null);
        if (e == null || root.clashSpacing == null) yield break;
        Iso3DVisual enemyModel = e.GetComponentInChildren<Iso3DVisual>(true), heroModel = player.GetComponentInChildren<Iso3DVisual>(true);
        keepAway = true;
        IsoFacingController facing = e.GetComponentInChildren<IsoFacingController>(true);
        EnemyAttackTelegraph t = e.GetComponent<EnemyAttackTelegraph>();
        if (t == null) t = e.gameObject.AddComponent<EnemyAttackTelegraph>();
        bool Uses(Vector2 d) => facing.ActionFacingOverrideActive && Vector2.Angle(facing.ActionFacingDirection, d) < 0.5f;

        t.Cancel();
        foreach (object o in Frames(12)) yield return o;
        t.Warn(1f, Vector2.up, 2f, 60f);
        foreach (object o in Frames(3)) yield return o;
        bool follows = Uses(Vector2.up);
        t.SetAim(Vector2.left);
        foreach (object o in Frames(2)) yield return o;
        bool tracks = Uses(Vector2.left);
        t.Cancel();
        foreach (object o in Frames(2)) yield return o;
        bool released = !facing.ActionFacingOverrideActive;

        facing.SetActionFacingOverride(Vector2.down, 1f); // baskasinin override'i
        foreach (object o in Frames(1)) yield return o;
        t.Warn(0.5f, Vector2.right, 2f, 60f);
        foreach (object o in Frames(3)) yield return o;
        bool foreignKept = Uses(Vector2.down);
        t.Cancel();
        foreach (object o in Frames(2)) yield return o;
        bool foreignStill = Uses(Vector2.down);
        facing.ClearActionFacingOverride();

        // Esli Clash: override yukari bakarken yon kilidi iki modeli birbirine cevirmeli (klip degil, yalniz DONUS olculur).
        root.SetWeapon(0);
        root.SetForm(TempoBladeForm.None);
        deathTarget = e; // keepAway bunu tasimaz
        void Pair()
        {
            player.GetComponent<PlayerController>().IsInvulnerable = true;
            player.transform.position = new Vector3(HomePoint.x - 0.95f, HomePoint.y, player.transform.position.z);
            e.transform.position = new Vector3(HomePoint.x + 0.95f, HomePoint.y, e.transform.position.z);
        }
        for (int f = 0; f < 30; f++) { Pair(); foreach (object o in Frames(1)) yield return o; }
        t.Cancel();
        t.Warn(2f, Vector2.up, 2f, 60f);
        for (int f = 0; f < 20; f++) { Pair(); foreach (object o in Frames(1)) yield return o; }
        bool overrideBefore = Uses(Vector2.up);
        root.clashSpacing.HandleClash(player.gameObject, e, HomePoint, ClashBand.Even);
        float lockDot = 1f, heroDot = 1f;
        int overrideFrames = 0;
        for (int f = 0; f < 26; f++)
        {
            Pair();
            foreach (object o in Frames(1)) yield return o;
            if (f < 8) continue; // kilit 0,07 sn'de oturur
            Vector3 line = (enemyModel.transform.position - heroModel.transform.position).normalized;
            lockDot = Mathf.Min(lockDot, Vector3.Dot(enemyModel.transform.forward, -line));
            heroDot = Mathf.Min(heroDot, Vector3.Dot(heroModel.transform.forward, line));
            if (facing.ActionFacingOverrideActive) overrideFrames++;
        }
        player.GetComponent<PlayerController>().IsInvulnerable = false;
        t.Cancel();
        deathTarget = null;
        foreach (object o in Frames(20)) yield return o;
        row["clashOverrideBefore"] = overrideBefore;
        row["clashOverrideFrames"] = overrideFrames;
        row["clashEnemyDot"] = lockDot;
        row["clashHeroDot"] = heroDot;
        Check("bakisClashKilidiniBozmuyor", overrideBefore && overrideFrames >= 10 && lockDot > 0.99f && heroDot > 0.99f);

        t.Warn(1f, Vector2.up, 2f, 60f);
        foreach (object o in Frames(3)) yield return o;
        bool again = Uses(Vector2.up);
        AstralSliceInputRig.Tap(Key.F6);
        foreach (object o in Frames(12)) yield return o;
        bool offWithGate = !AstralSlice.Active && !facing.ActionFacingOverrideActive;
        AstralSliceInputRig.Tap(Key.F6);
        foreach (object o in Frames(40)) yield return o;
        t.Cancel();
        keepAway = false;
        row["follows"] = follows;
        row["tracksSetAim"] = tracks;
        row["releasedAfterCancel"] = released;
        row["foreignKeptDuringWarning"] = foreignKept;
        row["foreignKeptAfterCancel"] = foreignStill;
        row["followsAgain"] = again;
        row["offWithGate"] = offWithGate;
        row["enemy"] = e != null ? e.GetType().Name : "yok";
        Check("bakisYasamDongusu", follows && tracks && released && foreignKept && foreignStill && again && offWithGate && AstralSlice.Active);
    }

    /// <summary>Dilim sahnesi: kapi acik/kapali x V1/eski yerlestirme (ortak kod). Aciya hukum yok, yalniz olcum tamamlanmali.</summary>
    private static IEnumerable AngleExperiment()
    {
        var rows = new List<object>();
        report["angleRows"] = rows;
        autoFight = false;
        SliceState.lockedTier = 0; // olcum boyunca kademe degismesin
        bool gates = true;
        foreach (bool open in new[] { true, false })
        {
            SliceState.legacyLook = !open;
            SliceRoot.Instance.NotifyLook();
            foreach (object o in Frames(60)) yield return o;
            if (AstralSlice.Active != open) gates = false;
            string gate = "dilim sahnesi, kapi " + (open ? "ACIK" : "KAPALI");
            SliceRoot root = SliceRoot.Instance;
            root.SetForm(TempoBladeForm.None);
            root.SetWeapon(0);
            foreach (object o in NewWave(root, 1)) yield return o;
            player.GetComponent<PlayerController>().IsInvulnerable = false;
            player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
            EnemyBase enemy = EnemyBase.ActiveEnemies.Where(e => e != null && !e.IsDying)
                .OrderByDescending(e => e is EnemyMelee).FirstOrDefault(e => e is EnemyMelee || e is EnemyDuelist || e is EnemyWarden);
            foreach (object o in AstralAngleExperiment.PlacementV1(player, enemy, gate + " | V1 yerlestirmesi", rows, 150.0)) yield return o;
            foreach (object o in AstralAngleExperiment.PlacementOld(() => player, () => NewWave(SliceRoot.Instance, 1), HomePoint,
                         new Vector2(-13.5f, 1.5f), gate + " | eski yerlestirme", rows, 4, 300.0)) yield return o;
        }
        SliceState.lockedTier = -1;
        SliceState.legacyLook = false;
        SliceRoot.Instance.NotifyLook();
        foreach (object o in Frames(60)) yield return o;
        report["angleSummary"] = AstralAngleExperiment.Summary(rows);
        var cells = rows.Cast<Dictionary<string, object>>().Where(r => r.ContainsKey("firstAngle")).GroupBy(r => (string)r["cell"]).ToList();
        Check("aciDeneyiKapiDogru", gates && AstralSlice.Active);
        Check("aciDeneyiOlculdu", cells.Count == 4 && cells.All(g => g.Count() >= 6));
    }

    /// <summary>Bot dogal dovusur; Duelist'in kilicla esli Clash'lerinde ilk 30 karenin klipleri toplanir. Oran hukme baglanmaz.</summary>
    private static IEnumerable NaturalClashClips()
    {
        SliceRoot.Instance.SetForm(TempoBladeForm.None);
        SliceRoot.Instance.SetWeapon(0);
        foreach (object o in NewWave(SliceRoot.Instance, 1)) yield return o;
        int Done() => naturalClashes.Cast<Dictionary<string, object>>()
            .Count(r => r.ContainsKey("watchedFrames") && ((string)r["source"]).StartsWith("dilim", StringComparison.Ordinal));
        autoFight = true;
        double until = EditorApplication.timeSinceStartup + 300.0;
        while (Done() < 15 && EditorApplication.timeSinceStartup < until)
        {
            foreach (object o in Frames(1)) yield return o;
            SliceRoot now = SliceRoot.Instance;
            if (now != null && now.Player != null && player != now.Player) player = now.Player; // dilim kendini yeniden baslatabilir
        }
        autoFight = false;
        AstralSliceInputRig.ReleaseAll();
        List<Dictionary<string, object>> paired = naturalClashes.Cast<Dictionary<string, object>>()
            .Where(r => r.ContainsKey("watchedFrames") && ((string)r["source"]).StartsWith("dilim", StringComparison.Ordinal)).ToList();
        report["naturalClashClips"] = new Dictionary<string, object>
        {
            ["pairedDuelistClashes"] = paired.Count, ["neverPlayed"] = paired.Count(r => (int)r["enemyClashClipFrames"] == 0),
            ["ownAttackWithin30"] = paired.Count(r => (bool)r["ownAttackWithin30"]), ["diedOrLost"] = paired.Count(r => (bool)r["diedOrLost"]),
            ["outOfReach"] = paired.Count(r => (bool)r["outOfReach"])
        };
        Check("dogalClashKlipOlculdu", true); // ornek sayisi raporda; oran gecti/kaldi degildir
    }

    /// <summary>Editor ve build ayni kodu kosar (SliceAttackAudit): b) 5 derece kosullu uc saldiri, c) cizilen = mekanik ve alan.</summary>
    private static IEnumerable AttackAudit(SliceRoot root)
    {
        root.SetForm(TempoBladeForm.None);
        root.SetWeapon(0);
        foreach (object o in NewWave(root, 1)) yield return o;
        EnemyBase enemy = Living().FirstOrDefault(x => x.GetType().Name == "EnemyMelee");
        Check("saldiriOlcutuDusmaniVar", enemy != null);
        if (enemy == null) yield break;
        keepAway = true;
        deathTarget = enemy; // keepAway bunu tasimaz
        player.GetComponent<PlayerController>().IsInvulnerable = false;
        player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
        var result = new SliceAttackAudit.Result();
        foreach (object o in SliceAttackAudit.Run(root, enemy, () => Frames(1), () => { }, result, 180f)) yield return o;
        keepAway = false;
        deathTarget = null;
        report["attackAudit"] = result.ToString().Split('\n').Select(s => (object)s.Trim()).ToList();
        Check("saldiriHizali5Derece", result.AlignedPass);
        Check("saldiriCizilenMekanikAyni", result.DrawnPass);
        Check("saldiriAlaniCizimleAyni", result.AreaPass);
    }

    /// <summary>Bakis override'i sersemlemede, GERCEK parry'de ve olumde birakilir (olaydan sonra gecen kare yazilir; sinir 2).</summary>
    private static IEnumerable FacingRelease(SliceRoot root)
    {
        var row = new Dictionary<string, object>();
        report["facingRelease"] = row;
        root.SetForm(TempoBladeForm.None);
        root.SetWeapon(0);
        foreach (object o in NewWave(root, 1)) yield return o;
        List<EnemyBase> all = Living().Where(x => x.GetComponent<SliceEnemyFacing>() != null).ToList();
        EnemyBase e = all.FirstOrDefault(x => x.GetType().Name == "EnemyMelee");
        EnemyBase victim = all.FirstOrDefault(x => x != e);
        Check("bakisBirakmaHazir", e != null && victim != null);
        if (e == null || victim == null) yield break;
        keepAway = true;
        int limit = 2;

        // 1) sersemleme
        IsoFacingController f1 = e.GetComponentInChildren<IsoFacingController>(true);
        EnemyAttackTelegraph t1 = e.GetComponent<EnemyAttackTelegraph>();
        if (t1 == null) t1 = e.gameObject.AddComponent<EnemyAttackTelegraph>();
        t1.Cancel();
        foreach (object o in Frames(12)) yield return o;
        t1.Warn(2f, Vector2.up, 2f, 60f);
        foreach (object o in Frames(4)) yield return o;
        bool stunBefore = f1.ActionFacingOverrideActive;
        e.Stun(0.6f);
        int stunFrames = 0;
        while (f1.ActionFacingOverrideActive && stunFrames < 60)
        {
            foreach (object o in Frames(1)) yield return o;
            stunFrames++;
        }
        row["stun"] = "once " + stunBefore + ", kare " + stunFrames + ", beyin " + (e is EnemyBrain sb ? sb.BrainState.ToString() : "yok")
                      + ", uyari surdu " + t1.IsWarning;
        Check("bakisSersemlemedeBirakiyor", stunBefore && stunFrames <= limit);
        t1.Cancel();

        // 2) gercek parry: dusmanin kendi saldirisi, gercek sag tik
        deathTarget = e;
        foreach (object o in Frames(90)) yield return o;
        var parries = new List<object>();
        row["parries"] = parries;
        int done = 0, worst = 0;
        double until = EditorApplication.timeSinceStartup + 120.0;
        player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
        e.transform.position = new Vector3(HomePoint.x + 1.6f, HomePoint.y, e.transform.position.z);
        bool sent = false;
        int Parried() => facts.GetValueOrDefault("Parry") + facts.GetValueOrDefault("PerfectParry");
        int before = Parried(), perfectBefore = facts.GetValueOrDefault("PerfectParry");
        bool overrideAtSend = false;
        while (done < 3 && e != null && !e.IsDying && EditorApplication.timeSinceStartup < until)
        {
            foreach (object o in Frames(1)) yield return o;
            EnemyAttackTelegraph t = e.GetComponent<EnemyAttackTelegraph>();
            if (t == null) continue;
            if (!sent && t.IsWarning && t.TimeUntilHit < 0.09f)
            {
                sent = true;
                before = Parried();
                perfectBefore = facts.GetValueOrDefault("PerfectParry");
                overrideAtSend = f1.ActionFacingOverrideActive;
                Send(ActionKind.Parry, e.transform.position);
            }
            if (sent && Parried() > before)
            {
                int frames = 0;
                while (f1 != null && f1.ActionFacingOverrideActive && frames < 60)
                {
                    foreach (object o in Frames(1)) yield return o;
                    frames++;
                }
                bool perfect = facts.GetValueOrDefault("PerfectParry") > perfectBefore;
                parries.Add((perfect ? "kusursuz" : "normal") + ", once " + overrideAtSend + ", kare " + frames + ", beyin "
                            + (e is EnemyBrain pb ? pb.BrainState.ToString() : "yok"));
                if (overrideAtSend)
                {
                    done++;
                    worst = Mathf.Max(worst, frames);
                }
                sent = false;
                foreach (object o in Frames(60)) yield return o;
            }
            else if (sent && !t.IsWarning && !t.TryGetWedge(out _)) sent = false; // parry tutmadi: sonraki saldiri
        }
        deathTarget = null;
        Check("bakisParrydeBirakiyor", done == 3 && worst <= limit);

        // 3) olum
        IsoFacingController f2 = victim != null ? victim.GetComponentInChildren<IsoFacingController>(true) : null;
        bool deathBefore = false, deathOk = false;
        int deathFrames = 0;
        if (victim != null && f2 != null)
        {
            EnemyAttackTelegraph t2 = victim.GetComponent<EnemyAttackTelegraph>();
            if (t2 == null) t2 = victim.gameObject.AddComponent<EnemyAttackTelegraph>();
            t2.Cancel();
            foreach (object o in Frames(12)) yield return o;
            t2.Warn(2f, Vector2.up, 2f, 60f);
            foreach (object o in Frames(4)) yield return o;
            deathBefore = f2 != null && f2.ActionFacingOverrideActive;
            if (victim != null) victim.TakeDamage(100000f);
            bool died = victim == null || victim.IsDying;
            while (f2 != null && f2.ActionFacingOverrideActive && deathFrames < 60)
            {
                foreach (object o in Frames(1)) yield return o;
                deathFrames++;
            }
            deathOk = died && deathBefore && deathFrames <= limit;
            row["death"] = "once " + deathBefore + ", oldu " + died + ", kare " + deathFrames + ", nesne duruyor " + (f2 != null);
        }
        keepAway = false;
        Check("bakisOlumdeBirakiyor", deathOk);
        Check("bakisBirakmaOlculdu", true);
    }

    /// <summary>
    /// ScaleGuard'in ayrik karesinde (gorsel dusmanin altinda DEGIL) modeli arayan gercek oyun cagrilari: istisna atmamali.
    /// Olum kesigi: ayni karede oldurulen dusmanda kesik kuruluyor mu, govde acikta kaliyor mu (davranis yazilir).
    /// Ayrica kaynak taramasi: aranan sonucu denetimsiz (zincirleme) kullanan oyun kodu.
    /// </summary>
    private static IEnumerable DetachedFrame(SliceRoot root)
    {
        var row = new Dictionary<string, object>();
        report["detachedFrame"] = row;
        var chain = new System.Text.RegularExpressions.Regex(
            @"GetComponentIn(Children|Parent)<(Iso3DVisual|Animator|CombatAnimationPlayer|EnemyAnimatorDriver|AstralCharacterVisual|"
            + @"SkinnedMeshRenderer|Renderer|EnemyBase|ModelHitFlash|HitRecoil)>\([^()]*\)\s*\.");
        var hits = new List<object>();
        foreach (string file in Directory.GetFiles("Assets/_Project/Scripts", "*.cs", SearchOption.AllDirectories))
        {
            if (file.Replace('\\', '/').Contains("/Editor/")) continue;
            foreach (System.Text.RegularExpressions.Match m in chain.Matches(File.ReadAllText(file)))
                hits.Add(Path.GetFileName(file) + ": " + m.Value);
        }
        row["uncheckedChains"] = hits;
        Check("ayrikKareKodTaramasi", hits.Count == 0);

        bool noErrors = true, detachedBoth = true, slicedInFrame = false;
        foreach (string mode in new[] { "cagrilar", "olum" })
        {
            foreach (object o in NewWave(root, 1)) yield return o;
            EnemyBase e = Living().FirstOrDefault(x => x.GetComponent<SliceScaleGuard>() is SliceScaleGuard g && g.Wrapped);
            if (e == null)
            {
                detachedBoth = false;
                continue;
            }
            keepAway = true;
            deathTarget = e;
            Iso3DVisual visual = e.GetComponentInChildren<Iso3DVisual>(true);
            Vector3 scale = e.transform.localScale;
            e.transform.localScale = new Vector3(0f, scale.y, scale.z);
            bool detached = false;
            for (int f = 0; f < 10 && !detached; f++)
            {
                foreach (object o in Frames(1)) yield return o;
                detached = visual != null && e.GetComponentInChildren<Iso3DVisual>(true) == null;
            }
            if (!detached) detachedBoth = false;
            int errorsBefore = errorCount;
            HashSet<GameObject> effects = DeathEffects();
            string failure = "";
            try
            {
                if (mode == "cagrilar")
                {
                    ModelHitFlash.Flash(e.gameObject);
                    HitRecoil.Kick(e.gameObject, Vector2.right, 5f);
                    LocalFreeze.Apply(e.gameObject, 0.05f);
                    SliceDeathVfx.Replaces(e);
                    e.TakeDamage(1f);
                }
                else e.TakeDamage(100000f); // fizik adiminda (mermi) olumle ayni yol
            }
            catch (Exception x)
            {
                failure = x.GetType().Name + ": " + x.Message.Split('\n')[0];
            }
            bool slice = GameObject.FindObjectsByType<Transform>(FindObjectsInactive.Exclude).Any(x => x.name.StartsWith("DeathSlice (", StringComparison.Ordinal));
            int visibleParts = visual != null
                ? visual.GetComponentsInChildren<Renderer>(false).Count(r => r.enabled && (r is SkinnedMeshRenderer || r is MeshRenderer)) : 0;
            foreach (object o in Frames(3)) yield return o;
            if (failure.Length > 0 || errorCount > errorsBefore) noErrors = false;
            if (mode == "olum") slicedInFrame = slice;
            row[mode] = new Dictionary<string, object>
            {
                ["detached"] = detached, ["exception"] = failure, ["newErrors"] = errorCount - errorsBefore, ["deathSliceBuilt"] = slice,
                ["visibleBodyRenderersRightAfter"] = visibleParts, ["newWhiteDeathEffects"] = NewDeathEffects(effects), ["type"] = e != null ? e.GetType().Name : "yok"
            };
            if (mode == "cagrilar" && e != null) e.transform.localScale = scale;
            deathTarget = null;
            keepAway = false;
            foreach (object o in Frames(60)) yield return o;
        }
        Check("ayrikKareIstisnaYok", noErrors && detachedBoth);
        Check("ayrikKaredeOlumKesigi", slicedInFrame); // kirmiziysa: o tek karede oldurulen dusmanda kesik yerine eski olum efekti
        Check("ayrikKareOlculdu", detachedBoth);
    }

    /// <summary>
    /// Yalniz KAYIT (hukum yok): her karede hareketi neyin durdurabilecegi. Duran karelerde kilit/sendeleme, girdi, istenen hiz
    /// ve temaslar (dusman govdesi / engel; normali gidis yonune karsi olanlar "onde") ayri sayilir. Bir karede birden cok
    /// neden olabilir: sayilar toplanmaz.
    /// </summary>
    private sealed class CornerTrace
    {
        private readonly PlayerController controller;
        private readonly Rigidbody2D body;
        private readonly System.Reflection.FieldInfo input = typeof(PlayerController).GetField("moveInput", Private);
        private readonly SortedDictionary<string, int> all = new SortedDictionary<string, int>(StringComparer.Ordinal);
        private readonly SortedDictionary<string, int> still = new SortedDictionary<string, int>(StringComparer.Ordinal);
        private readonly SortedDictionary<string, int> touched = new SortedDictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> factsBefore = new Dictionary<string, int>(facts);
        private readonly List<object> timeline = new List<object>();
        private readonly ContactPoint2D[] contacts = new ContactPoint2D[32];
        private readonly RaycastHit2D[] ahead2D = new RaycastHit2D[32];
        private readonly List<object> everyFrame = new List<object>();
        private readonly ClockLog clock = new ClockLog();
        private readonly CircleCollider2D shape;
        private Vector2 previous;

        public CornerTrace(PlayerCombat p)
        {
            controller = p.GetComponent<PlayerController>();
            body = p.GetComponent<Rigidbody2D>();
            shape = p.GetComponent<CircleCollider2D>();
            previous = p.transform.position;
        }

        // Yalniz SORGU (AutoSyncTransforms kapali: sorgu fizik durumunu esitlemez). Bulunamazsa 3 m serbest sayilir.
        private string FreeAhead(Vector2 direction)
        {
            if (shape == null || direction.sqrMagnitude < 0.01f) return "yon yok";
            float radius = shape.radius * Mathf.Abs(body.transform.lossyScale.x) * 0.98f;
            int n = Physics2D.CircleCastNonAlloc(body.position + shape.offset, radius, direction.normalized, ahead2D, 3f);
            float best = 3f;
            string what = "bos";
            for (int i = 0; i < n; i++)
            {
                Collider2D c = ahead2D[i].collider;
                if (c == null || c.isTrigger || c.attachedRigidbody == body || ahead2D[i].distance >= best) continue;
                // QueriesStartInColliders acik: arkadan dokunan govde de 0 uzaklikla doner. Yalniz ondeki govde sayilir.
                if (Vector2.Dot(c.ClosestPoint(body.position) - body.position, direction) <= 0f) continue;
                best = ahead2D[i].distance;
                EnemyBase enemy = c.GetComponentInParent<EnemyBase>();
                what = enemy != null ? enemy.GetType().Name : "engel:" + c.name;
            }
            return best.ToString("F2") + " " + what;
        }

        public void Sample(int frame, bool stopped, Vector2 wanted)
        {
            if (controller == null || body == null) return;
            var tags = new List<string>();
            if (!controller.canMove) tags.Add("canMove kapali");
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Gameplay) tags.Add("oyun durumu " + GameManager.Instance.CurrentState);
            if (controller.IsExternallyStaggered) tags.Add("sendeleme");
            if (controller.IsExternallyMovementLocked) tags.Add("dis hareket kilidi");
            else if (controller.IsMovementLocked) tags.Add("eylem kilidi");
            Vector2 move = input != null ? (Vector2)input.GetValue(controller) : Vector2.zero;
            if (move.sqrMagnitude < 0.01f) tags.Add("girdi yok");
            tags.Add("durum " + controller.currentState);
            tags.Add("hareket " + controller.CurrentMoveState);
            Vector2 velocity = body.linearVelocity;
            tags.Add(velocity.magnitude > 0.5f ? "hiz var" : "hiz ~0");
            clock.Sample();
            if (Time.timeScale < 0.99f) tags.Add("oyun zamani yavas");
            Vector2 position = body.transform.position;
            float dt = Time.deltaTime;
            Vector2 actual = dt > 1e-6f ? (position - previous) / dt : Vector2.zero;
            previous = position;
            var touching = new List<string>();
            int count = body.GetContacts(contacts);
            bool enemyAhead = false, wallAhead = false, enemyAny = false, wallAny = false;
            for (int i = 0; i < count; i++)
            {
                Collider2D other = contacts[i].collider != null && contacts[i].collider.attachedRigidbody != body ? contacts[i].collider : contacts[i].otherCollider;
                if (other == null) continue;
                EnemyBase enemy = other.GetComponentInParent<EnemyBase>();
                // Normalin isareti hangi collider'in "other" olduguna baglidir: yon, temas noktasindan bulunur.
                bool ahead = Vector2.Dot(contacts[i].point - body.position, wanted) > 0f;
                if (enemy != null) { enemyAny = true; enemyAhead |= ahead; }
                else { wallAny = true; wallAhead |= ahead; }
                Vector2 otherVelocity = other.attachedRigidbody != null ? other.attachedRigidbody.linearVelocity : Vector2.zero;
                touching.Add((enemy != null ? enemy.GetType().Name : "engel:" + other.name) + " n" + contacts[i].normal.ToString("F2")
                             + " ayrim" + contacts[i].separation.ToString("F3") + " v" + otherVelocity.ToString("F2") + (ahead ? " onde" : " arkada"));
                if (stopped) Count(touched, (enemy != null ? enemy.GetType().Name : "engel:" + other.name) + (ahead ? " onde" : " arkada"));
            }
            if (enemyAhead) tags.Add("onde dusman temasi");
            if (wallAhead) tags.Add("onde engel temasi");
            if (enemyAny) tags.Add("dusman temasi");
            if (wallAny) tags.Add("engel temasi");
            if (count == 0) tags.Add("temas yok");
            foreach (string tag in tags)
            {
                Count(all, tag);
                if (stopped) Count(still, tag);
            }
            if (everyFrame.Count < 700)
                everyFrame.Add("k" + frame + (stopped ? " DURDU" : "") + " yer" + position.ToString("F2") + " istek" + move.ToString("F2")
                    + " govdeHizi" + velocity.ToString("F2") + " gercekHiz" + actual.ToString("F2") + " olcek" + Time.timeScale.ToString("F2")
                    + " dt" + dt.ToString("F4") + " onSerbest[" + FreeAhead(move.sqrMagnitude > 0.01f ? move : wanted) + "] temas["
                    + string.Join("; ", touching) + "]");
            if (frame % 30 == 1 && timeline.Count < 20)
                timeline.Add("k" + frame + " yer=" + body.position.ToString("F2") + " girdi=" + move.ToString("F2") + " hiz=" + velocity.ToString("F2")
                    + (stopped ? " DURDU" : "") + " | " + string.Join(", ", tags));
        }

        public Dictionary<string, object> Report()
        {
            var happened = new Dictionary<string, object>();
            foreach (KeyValuePair<string, int> p in facts)
            {
                int delta = p.Value - (factsBefore.TryGetValue(p.Key, out int was) ? was : 0);
                if (delta != 0) happened[p.Key] = delta;
            }
            return new Dictionary<string, object>
            {
                ["allFrames"] = ToObjects(all), ["stillFramesOnly"] = ToObjects(still), ["stillContacts"] = ToObjects(touched),
                ["facts"] = happened, ["timeline"] = timeline, ["everyFrame"] = everyFrame, ["clock"] = clock.Report()
            };
        }
    }

    /// <summary>
    /// Goz denetimi icin ART ARDA 14 kare (60 fps sabit adim): Dash hayaleti, kosarken kahraman kumasi ve golgesi, yuruyen Warden.
    /// Gecikme hukmu verilmez; yalniz karelerin ve hayaletin gercekten alindigi denetlenir.
    /// </summary>
    private static IEnumerable SequenceShots(SliceRoot root)
    {
        const int count = 14;
        var rows = new List<object>();
        report["sequences"] = rows;
        bool fightBefore = autoFight;
        autoFight = false;
        int taken = 0, ghostFrames = 0;
        foreach (string kind in new[] { "dash", "kumas", "warden", "golge" })
        {
            foreach (object o in NewWave(root, kind == "warden" ? 2 : 0)) yield return o;
            player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
            EnemyBase warden = kind == "warden" ? Living().FirstOrDefault(e => e is EnemyWarden) : null;
            // golge: tek dusman, kahramanin zemin isigindan uzakta ve ona dogru yuruyor; ay golgesi zeminde ayirt edilebilsin.
            EnemyBase walker = kind == "golge" ? Living().FirstOrDefault() : null;
            keepAway = kind == "dash" || kind == "kumas";
            if (walker != null) walker.transform.position = new Vector3(HomePoint.x - 6.5f, HomePoint.y + 0.5f, walker.transform.position.z);
            foreach (object o in Frames(kind == "golge" ? 12 : 60)) yield return o;
            if (keepAway) AstralSliceInputRig.Hold(Key.D, true);
            foreach (object o in Frames(20)) yield return o;
            if (kind == "dash") AstralSliceInputRig.Tap(Key.LeftShift);
            var ghosts = new List<object>();
            var numbers = new List<object>();
            for (int i = 0; i < count; i++)
            {
                foreach (object o in Frames(1)) yield return o;
                int alive = LivingGhosts();
                ghosts.Add(alive);
                numbers.Add(Time.frameCount);
                if (kind == "dash" && alive > 0) ghostFrames++;
                string name = "dizi_" + kind + "_" + i.ToString("00");
                int shotsBefore = shots.Count;
                if (kind == "warden")
                {
                    Iso3DVisual v = warden != null ? warden.GetComponentInChildren<Iso3DVisual>(true) : null;
                    if (v != null) CloseUpAt(name, v.transform.position, 640);
                }
                else if (kind == "golge")
                {
                    Iso3DVisual v = walker != null ? walker.GetComponentInChildren<Iso3DVisual>(true) : null;
                    if (v != null) CloseUpAt(name, v.transform.position, 640, 8f);
                }
                else CloseUpAt(name, player.GetComponentInChildren<Iso3DVisual>(true).transform.position, 640);
                if (shots.Count > shotsBefore) taken++;
                // Golgenin karede gercekten gorundugunun kaniti: ilk karede, ayni editor adiminda, ay golgesi kapali ikinci cekim.
                AstralEnvironment scenery = kind == "golge" && i == 0 ? UnityEngine.Object.FindAnyObjectByType<AstralEnvironment>() : null;
                if (scenery != null && scenery.moon != null && walker != null && walker.GetComponentInChildren<Iso3DVisual>(true) is Iso3DVisual shown)
                {
                    LightShadows was = scenery.moon.shadows;
                    try
                    {
                        scenery.moon.shadows = LightShadows.None;
                        CloseUpAt("dizi_golge_00_golgesiz", shown.transform.position, 640, 8f);
                    }
                    finally { scenery.moon.shadows = was; }
                }
            }
            AstralSliceInputRig.Hold(Key.D, false);
            keepAway = false;
            rows.Add(new Dictionary<string, object> { ["kind"] = kind, ["livingGhosts"] = ghosts, ["gameFrames"] = numbers, ["wardenFound"] = warden != null });
            foreach (object o in Frames(30)) yield return o;
        }
        autoFight = fightBefore;
        Check("ardisikDashHayaletiGoruldu", ghostFrames >= 3);
        Check("ardisikKarelerAlindi", taken == count * 4);
    }

    private static string FileHash(string path)
    {
        if (!File.Exists(path)) return "yok";
        string text = File.ReadAllText(path).Replace("\r\n", "\n");
        using (var sha = System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(new System.Text.UTF8Encoding(false).GetBytes(text))).Replace("-", "").ToLowerInvariant();
    }

    /// <summary>
    /// Yalniz test: UnityEngine.Random ve canli beyinlerin kendi uretecleri ayni sirayla tohumlanir. Tam belirlenimcilik DEGILDIR:
    /// vurus duraklamasi (HitStopManager, LocalFreeze) olceksiz saate baglidir, kare hizi degisince dovus ayrisir.
    /// </summary>
    private static int SeedTrial(int seed)
    {
        UnityEngine.Random.InitState(seed);
        System.Reflection.FieldInfo rng = typeof(EnemyBrain).GetField("rng", Private);
        int n = 0;
        foreach (EnemyBase e in Living().OrderBy(x => x.GetType().Name, StringComparer.Ordinal)) // kararli siralama: ayni turde dogus sirasi
            if (rng != null && e is EnemyBrain) rng.SetValue(e, new System.Random(seed * 1000 + n++));
        return n;
    }

    /// <summary>
    /// Iki kodu ayirmak icin KISA mod (-tbAyirici): on plan x3, kayit x3 (videosuz), guneydogu kosesi kalabalikla x5 ve dusmansiz
    /// x1, ardisik kareler. Tam Play'in AYNI denetim kodu kosar. Denemelere burada hukum verilmez; yalniz hepsinin kostugu denetlenir.
    /// </summary>
    private static IEnumerable Discriminator()
    {
        var trials = new List<object>();
        report["ayirici"] = trials;
        report["ayiriciKod"] = new Dictionary<string, object>
        {
            ["AstralClothChains.cs"] = FileHash("Assets/_Project/Scripts/AstralSlice/AstralClothChains.cs"),
            ["AstralCharacterVisual.cs"] = FileHash("Assets/_Project/Scripts/AstralSlice/AstralCharacterVisual.cs"),
            ["gpuSkinning"] = PlayerSettings.gpuSkinning
        };
        int done = 0;
        var plan = new List<(string kind, int repeat)>();
        for (int i = 1; i <= 3; i++) plan.Add(("onPlan", i));
        for (int i = 1; i <= 3; i++) plan.Add(("kayit", i));
        for (int i = 1; i <= 5; i++) plan.Add(("koseKalabalik", i));
        plan.Add(("koseDusmansiz", 1));
        foreach ((string kind, int repeat) in plan)
        {
            foreach (object o in WaitUntil(() => SliceRoot.Instance != null && SliceRoot.Instance.Player != null, 30f)) yield return o;
            SliceRoot root = SliceRoot.Instance;
            player = root.Player;
            autoFight = false;
            keepAway = false;
            SliceState.lockedTier = -1;
            SliceState.diagonal = false;
            SliceState.cameraIndex = 1;
            root.SetForm(TempoBladeForm.None);
            root.SetWeapon(0);
            player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
            foreach (object o in NewWave(root, kind == "kayit" || kind == "koseKalabalik" ? 2 : 0)) yield return o;
            int seed = 7000 + plan.IndexOf((kind, repeat));
            var row = new Dictionary<string, object>
            {
                ["kind"] = kind, ["repeat"] = repeat, ["seed"] = seed, ["seededBrains"] = SeedTrial(seed), ["waveAtStart"] = LivingTypes(),
                ["complete"] = false
            };
            trials.Add(row);
            var clock = new ClockLog();
            captured = new Dictionary<string, object>();
            row["checks"] = captured;
            try
            {
                if (kind == "onPlan")
                {
                    keepAway = true;
                    foreach (object o in FadeTrial(AstralForeground.Instance, row)) yield return o;
                }
                else if (kind == "kayit")
                {
                    // Tam Play'deki gibi: kayittan once bot 6 sn dovusur, kayit kalan dusmanlarla baslar.
                    autoFight = true;
                    foreach (object o in Frames(6 * Fps)) yield return o;
                    recordVideo = false;
                    foreach (object o in PlayRecording(root)) yield return o;
                    row["recording"] = report["playRecording"];
                    row["diagnostics"] = report["playRecordingDiagnostics"];
                }
                else
                {
                    keepAway = kind == "koseDusmansiz";
                    onlyCorner = "guneydogu";
                    foreach (object o in CornerChecks(root)) yield return o;
                    row["corner"] = report["corners"];
                }
                row["complete"] = true;
                done++;
            }
            finally
            {
                captured = null;
                recordVideo = true;
                onlyCorner = null;
                keepAway = false;
                autoFight = false;
                StopMoving();
                clock.Sample();
                row["clock"] = clock.Report();
            }
        }
        foreach (object o in WaitUntil(() => SliceRoot.Instance != null && SliceRoot.Instance.Player != null, 30f)) yield return o;
        player = SliceRoot.Instance.Player;
        Check("ayiriciDenemelerTamam", done == plan.Count);
        foreach (object o in SequenceShots(SliceRoot.Instance)) yield return o;
        Check("ayiriciTamam", true); // yalniz sona ulasilinca
    }

    // ---- Uc dilim fikrinin goruntu denemesi (-tbFikir) ----

    private static readonly System.Reflection.FieldInfo IdeaBrainReady = typeof(EnemyBrain).GetField("brainReady", Private);

    private static List<EnemyBrain> HoldBrains()
    {
        var held = new List<EnemyBrain>();
        foreach (EnemyBase e in Living())
        {
            if (!(e is EnemyBrain brain) || IdeaBrainReady == null || !(bool)IdeaBrainReady.GetValue(brain)) continue;
            IdeaBrainReady.SetValue(brain, false);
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

    private static EnemyAttackTelegraph TelegraphOf(EnemyBase e)
    {
        EnemyAttackTelegraph t = e.GetComponent<EnemyAttackTelegraph>();
        return t != null ? t : e.gameObject.AddComponent<EnemyAttackTelegraph>();
    }

    /// <summary>
    /// Goruntu denemesi: shader'lar, isik golge, kanal isiginin donusu ve nefes alan kamera; her biri kapali ve
    /// acik. Begeni ya da performans hukmu VERMEZ; yalniz calistiklarini ve karelerin alindigini denetler.
    /// </summary>
    private static IEnumerable IdeaShots()
    {
        var data = new Dictionary<string, object>();
        report["fikirler"] = data;
        var held = new List<EnemyBrain>();
        try
        {
            // 1) T4 isik golgesi: kalabalik durur, en yakin dusmanin agir uyarisi kahramanin ustune gelir.
            foreach (object o in FreshSlice()) yield return o;
            SliceRoot root = SliceRoot.Instance;
            foreach (object o in NewWave(root, 2)) yield return o;
            player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
            held.AddRange(HoldBrains());
            Gather(HomePoint, 4f);
            SliceState.previewT4 = true;
            root.NotifyLook();
            foreach (object o in WaitUntil(() => AstralTempoDriver.Instance != null && AstralTempoDriver.Instance.Eclipse > 0.95f, 5f)) yield return o;
            Check("fikirT4Geldi", AstralTempoDriver.Instance != null && AstralTempoDriver.Instance.Eclipse > 0.9f);
            foreach (object o in Frames(20)) yield return o;
            EnemyBase near = Living().OrderBy(e => Vector2.Distance(e.transform.position, player.transform.position)).FirstOrDefault();
            EnemyAttackTelegraph warn = near != null ? TelegraphOf(near) : null;
            if (near != null) warn.Warn(30f, (Vector2)(player.transform.position - near.transform.position), 5f, 70f, 0.25f, true);
            foreach (object o in Frames(10)) yield return o;
            Time.timeScale = 0.0001f; // 0 duraklatma demektir
            foreach (object o in Frames(4)) yield return o;
            Check("fikirGolgeUyariVar", warn != null && warn.TryGetWedge(out _));
            foreach (bool on in new[] { false, true })
            {
                SliceState.lightShadow = on;
                foreach (object o in Frames(4)) yield return o;
                string name = "fikir_golge_uyarili_" + (on ? "acik" : "kapali");
                Shot(name);
                CloseUp(name + "_yakin");
            }
            if (warn != null) warn.Cancel();
            foreach (bool on in new[] { false, true })
            {
                SliceState.lightShadow = on;
                foreach (object o in Frames(4)) yield return o;
                string name = "fikir_golge_uyarisiz_" + (on ? "acik" : "kapali");
                Shot(name);
                CloseUp(name + "_yakin");
            }
            Time.timeScale = 1f;
            SliceState.lightShadow = false;
            SliceState.previewT4 = false;
            root.NotifyLook();

            // 2) Uyari bitince kanal isiginin donusu: ayni uyari, once kapali sonra acik.
            foreach (object o in FreshSlice()) yield return o;
            root = SliceRoot.Instance;
            held.Clear();
            held.AddRange(HoldBrains());
            SliceState.lockedTier = 3;
            foreach (object o in Settle(3)) yield return o;
            player.transform.position = new Vector3(HomePoint.x - 5f, HomePoint.y - 3f, player.transform.position.z);
            EnemyBase source = Living().FirstOrDefault();
            Check("fikirKanalDusmanVar", source != null);
            if (source != null)
            {
                EnemyAttackTelegraph wedge = TelegraphOf(source);
                foreach (bool soft in new[] { false, true })
                {
                    SliceState.softChannelReturn = soft;
                    wedge.Cancel();
                    source.transform.position = new Vector3(HomePoint.x, HomePoint.y, source.transform.position.z);
                    foreach (object o in Frames(90)) yield return o;
                    string name = "fikir_kanal_" + (soft ? "yumusak" : "ani") + "_";
                    Shot(name + "0_once");
                    wedge.Warn(10f, Vector2.right, 6f, 120f, 0.25f, true);
                    foreach (object o in Frames(20)) yield return o;
                    Check("fikirKanalUyari:" + soft, wedge.TryGetWedge(out _));
                    Shot(name + "1_uyari");
                    wedge.Cancel();
                    foreach (object o in Frames(6)) yield return o;
                    Shot(name + "2_100ms");
                    foreach (object o in Frames(18)) yield return o;
                    Shot(name + "3_400ms");
                    foreach (object o in Frames(36)) yield return o;
                    Shot(name + "4_1000ms");
                }
            }
            SliceState.softChannelReturn = false;
            SliceState.lockedTier = -1;

            // 3) Nefes alan kamera: oda temizlenir, sonraki dalganin ilk dusmanina ve dovusun basina kadar aci her kare okunur.
            foreach (object o in FreshSlice()) yield return o;
            root = SliceRoot.Instance;
            IsoStage stage = UnityEngine.Object.FindAnyObjectByType<IsoStage>();
            SliceState.breathCamera = true;
            foreach (object o in Frames(5)) yield return o;
            float Angle() => stage != null ? Iso3DSettings.ElevationDeg - stage.extraPitch : -1f;
            float start = Angle(), lowest = 99f, atEnemy = -1f, fightMin = 99f, fightMax = -1f;
            Shot("fikir_kamera_0_dovus");
            foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
            foreach (object o in WaitUntil(() => Living().Count == 0, 5f)) yield return o;
            bool calmShot = false;
            for (int f = 0; f < 10 * Fps && Living().Count == 0; f++)
            {
                foreach (object o in Frames(1)) yield return o;
                lowest = Mathf.Min(lowest, Angle());
                if (calmShot || Angle() > 30.05f) continue;
                calmShot = true;
                Shot("fikir_kamera_1_sakin");
            }
            if (Living().Count > 0) atEnemy = Angle();
            for (int f = 0; f < 2 * Fps; f++)
            {
                foreach (object o in Frames(1)) yield return o;
                fightMin = Mathf.Min(fightMin, Angle());
                fightMax = Mathf.Max(fightMax, Angle());
            }
            Shot("fikir_kamera_2_yeniDalga");
            data["kamera"] = new Dictionary<string, object>
            {
                ["start"] = start, ["lowest"] = lowest, ["atFirstEnemy"] = atEnemy, ["fightMin"] = fightMin, ["fightMax"] = fightMax,
                ["snaps"] = SliceRoot.Instance != null ? SliceRoot.Instance.BreathSnaps : -1, ["sameSlice"] = ReferenceEquals(SliceRoot.Instance, root)
            };
            Check("fikirKameraDovusteBaslar", Mathf.Abs(start - 40f) < 0.01f);
            Check("fikirKameraSakinAci", calmShot && Mathf.Abs(lowest - 30f) < 0.05f);
            Check("fikirKameraDusmandanOnceHazir", Mathf.Abs(atEnemy - 40f) < 0.01f && root != null && root.BreathSnaps == 0);
            Check("fikirKameraDovusteSabit", fightMax - fightMin < 0.001f && Mathf.Abs(fightMax - 40f) < 0.01f);
            SliceState.breathCamera = false;
            foreach (object o in Frames(5)) yield return o;
            Check("fikirKameraKapaninca35", Mathf.Abs(Angle() - 35f) < 0.01f);

            // 4) Shader'lar EN SONDA okunur: kullanilan varyantlar artik derlenmistir.
            var shaders = new List<object>();
            data["shaderlar"] = shaders;
            foreach (string name in new[] { "AstralLightShadow", "AstralFloor", "AstralSurface" })
            {
                Shader s = Resources.Load<Shader>("Shaders/" + name);
                bool bad = s == null || !s.isSupported || ShaderUtil.ShaderHasError(s);
                var messages = new List<object>();
                if (s != null)
                    foreach (var m in ShaderUtil.GetShaderMessages(s))
                        messages.Add(m.severity + " " + m.file + ":" + m.line + " " + m.message);
                shaders.Add(new Dictionary<string, object> { ["name"] = name, ["bad"] = bad, ["messages"] = messages });
                Check("fikirShader:" + name, !bad);
            }
            Check("fikirKareleriAlindi", true); // yalniz sona ulasilinca
        }
        finally
        {
            SliceState.breathCamera = false; // tur boyunca sabit aci
            SliceState.lightShadow = SliceState.softChannelReturn = true; // dilimin varsayilani
            SliceState.previewT4 = false;
            SliceState.lockedTier = -1;
            Time.timeScale = 1f;
            keepAway = false;
            foreach (EnemyBrain b in held)
                if (b != null && !b.IsDying) IdeaBrainReady.SetValue(b, true);
        }
    }

    // ---- Esit kare sureli karsilastirma (-tbKarsilastir) ----

    /// <summary>
    /// Vurus duraklamasi olceksiz (gercek) saate, test sureleri kare sayisina baglidir: hizli cizen kodda ayni duraklama daha cok
    /// kare surer. Burada her kare EN AZ bu kadar gercek sure alir, iki kod ayni tempoda kosar. Yalniz -tbKarsilastir.
    /// </summary>
    private const double PaceSeconds = 0.025;

    private const double PaceLateSeconds = 0.027;
    private static bool pacing;
    private static int pacedFrame = -1;
    private static double pacedAt;
    private static List<double> pacedTimes;

    // Yuksek cozunurluklu sayac; Sleep kullanilmaz (Windows'ta 1 ms istenen uyku ~15 ms surebilir, tempo bozulurdu).
    private static double PaceClock() => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;

    private static void Pace()
    {
        if (!pacing || Time.frameCount == pacedFrame) return;
        bool consecutive = Time.frameCount == pacedFrame + 1;
        if (consecutive)
        {
            while (PaceClock() < pacedAt + PaceSeconds) System.Threading.Thread.SpinWait(100);
        }
        double now = PaceClock();
        if (pacedTimes != null && pacedFrame >= 0) pacedTimes.Add(consecutive ? now - pacedAt : -1d); // -1: kare atlandi
        pacedAt = now;
        pacedFrame = Time.frameCount;
    }

    private static Dictionary<string, object> PaceReport(List<double> times)
    {
        List<double> real = times.Where(t => t >= 0d).OrderBy(t => t).ToList();
        return new Dictionary<string, object>
        {
            ["frames"] = real.Count, ["skippedFrames"] = times.Count - real.Count,
            ["meanMs"] = real.Count > 0 ? (float)(real.Average() * 1000d) : -1f,
            ["minMs"] = real.Count > 0 ? (float)(real[0] * 1000d) : -1f,
            ["p95Ms"] = real.Count > 0 ? (float)(real[Mathf.Min(real.Count - 1, (int)(real.Count * 0.95f))] * 1000d) : -1f,
            ["lateShare"] = real.Count > 0 ? (float)real.Count(t => t > PaceLateSeconds) / real.Count : -1f
        };
    }

    /// <summary>
    /// Dilimi kendi yoluyla (Restart) bastan yukler ve YENI oyuncuya gecer; denemeler birbirine durum tasimaz. Eski oyuncu
    /// tutulursa can dolduran koruma yenisine ulasmaz (karsilastirmanin ilk turu bu yuzden gecersizdi). Dilim zaten yeniden
    /// yukleniyorsa Restart etkisizdir, yenisi yine beklenir. Olmazsa istisna: tur gecersiz biter, yeniden denenmez.
    /// </summary>
    private static IEnumerable FreshSlice()
    {
        foreach (object o in WaitUntil(() => SliceRoot.Instance != null, 30f)) yield return o;
        SliceRoot old = SliceRoot.Instance;
        if (old == null) throw new InvalidOperationException("YONTEM: yeniden yuklenecek dilim yok");
        player = null;
        AstralSliceInputRig.ReleaseAll();
        old.Restart();
        foreach (object o in WaitUntil(() => SliceRoot.Instance != null && !ReferenceEquals(SliceRoot.Instance, old)
                                             && SliceRoot.Instance.Player != null, 30f)) yield return o;
        SliceRoot root = SliceRoot.Instance;
        if (root == null || ReferenceEquals(root, old) || root.Player == null)
            throw new InvalidOperationException("YONTEM: dilim yeniden yuklenmedi");
        player = root.Player; // koruma bu kareden sonra yeni oyuncuda calisir
        // Sahne kendi ilk odasini baslatir: bitmeden istenen dalga onunla karisabilirdi.
        int first = root.phases[0].waves[0].enemyGroups.Sum(g => g.count);
        foreach (object o in WaitUntil(() => Living().Count >= first, 30f)) yield return o;
        foreach (object o in Frames(60)) yield return o;
        RequireSameSlice(root, "yeni dilim");
        if (root.Phase != 0 || Living().Count < first)
            throw new InvalidOperationException("YONTEM: ilk oda hazir degil (faz " + root.Phase + ", " + Living().Count + " dusman)");
    }

    private static void RequireSameSlice(SliceRoot root, string where)
    {
        if (root == null || !ReferenceEquals(SliceRoot.Instance, root) || player == null || root.Player != player || player.IsDead)
            throw new InvalidOperationException("YONTEM: dilim ya da oyuncu degisti (" + where + ")");
    }

    /// <summary>
    /// Kayit x8 (tam dalgayla, on dovus YOK) ve kalabalik guneydogu kosesi x20, tam Play'in AYNI denetim koduyla. Turler
    /// serpistirilir. Burada hukum verilmez: kural karsilastirma_kurali.py'dedir.
    /// </summary>
    private static IEnumerable Comparison()
    {
        var trials = new List<object>();
        report["karsilastirma"] = trials;
        report["karsilastirmaKod"] = new Dictionary<string, object>
        {
            ["AstralClothChains.cs"] = FileHash("Assets/_Project/Scripts/AstralSlice/AstralClothChains.cs"),
            ["AstralCharacterVisual.cs"] = FileHash("Assets/_Project/Scripts/AstralSlice/AstralCharacterVisual.cs"),
            ["gpuSkinning"] = PlayerSettings.gpuSkinning, ["paceMs"] = (float)(PaceSeconds * 1000d), ["fps"] = Fps
        };
        var plan = new List<(string kind, int repeat)>();
        int recordings = 0, corners = 0;
        for (int i = 0; i < 28; i++)
        {
            bool recording = (i + 1) * 8 / 28 > i * 8 / 28;
            plan.Add(recording ? ("kayit", ++recordings) : ("koseKalabalik", ++corners));
        }
        int done = 0;
        for (int index = 0; index < plan.Count; index++)
        {
            (string kind, int repeat) = plan[index];
            autoFight = false;
            keepAway = false;
            foreach (object o in FreshSlice()) yield return o;
            SliceRoot root = SliceRoot.Instance;
            SliceState.lockedTier = -1;
            SliceState.diagonal = false;
            SliceState.cameraIndex = 1;
            root.SetForm(TempoBladeForm.None);
            root.SetWeapon(0);
            player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
            foreach (object o in NewWave(root, 2)) yield return o;
            RequireSameSlice(root, "dalga hazirligi");
            int seed = 9000 + index;
            var row = new Dictionary<string, object>
            {
                ["kind"] = kind, ["repeat"] = repeat, ["seed"] = seed, ["seededBrains"] = SeedTrial(seed),
                ["livingAtStart"] = Living().Count, ["waveAtStart"] = LivingTypes(),
                ["freshSlice"] = true, ["sameSlice"] = false, ["complete"] = false
            };
            trials.Add(row);
            if ((int)row["livingAtStart"] != 14 || (int)row["seededBrains"] != 14)
                throw new InvalidOperationException("YONTEM: deneme 14 dusmanla baslamadi (" + row["livingAtStart"] + "/" + row["seededBrains"] + ")");
            captured = new Dictionary<string, object>();
            row["checks"] = captured;
            var times = new List<double>();
            pacedTimes = times;
            pacedFrame = -1;
            pacing = true;
            try
            {
                if (kind == "kayit")
                {
                    autoFight = true;
                    recordVideo = false;
                    foreach (object o in PlayRecording(root)) yield return o;
                    row["recording"] = report["playRecording"];
                    row["diagnostics"] = report["playRecordingDiagnostics"];
                }
                else
                {
                    onlyCorner = "guneydogu";
                    foreach (object o in CornerChecks(root)) yield return o;
                    row["corner"] = report["corners"];
                }
                RequireSameSlice(root, "deneme sonu");
                row["sameSlice"] = true;
                row["complete"] = true;
                done++;
            }
            finally
            {
                pacing = false;
                pacedTimes = null;
                row["pace"] = PaceReport(times);
                captured = null;
                recordVideo = true;
                onlyCorner = null;
                autoFight = false;
                StopMoving();
            }
        }
        Check("karsilastirmaDenemelerTamam", done == plan.Count && recordings == 8 && corners == 20);
        Check("karsilastirmaTamam", true); // yalniz sona ulasilinca
    }

    // Hayaletler DontSave nesnelerdir, FindObjectsByType gormez: yonetmenin kendi havuzu okunur. Okunamazsa -1 (kanit degil).
    private static int LivingGhosts()
    {
        AstralVfxDirector director = AstralVfxDirector.Instance;
        object pool = director != null ? typeof(AstralVfxDirector).GetField("ghosts", Private)?.GetValue(director) : null;
        if (!(pool?.GetType().GetField("ghosts", Private)?.GetValue(pool) is Array slots)) return -1;
        int n = 0;
        foreach (object slot in slots)
        {
            object alive = slot.GetType().GetField("alive")?.GetValue(slot), used = slot.GetType().GetField("used")?.GetValue(slot);
            if (alive is bool a && a && used is int u && u > 0) n++;
        }
        return n;
    }

    /// <summary>t3p'de cikilamayan nokta: ucer kez dusmansiz ve kalabalikla. Yalniz yurume (Dash yok), sinir 10 sn.</summary>
    private static IEnumerable CornerRepeats()
    {
        var rows = new List<object>();
        report["cornerRepeats"] = rows;
        var point = new Vector2(15.36f, -5.34f);
        bool fightBefore = autoFight;
        autoFight = false;
        int aloneOut = 0, crowdOut = 0;
        foreach (bool crowd in new[] { false, true })
        for (int rep = 0; rep < 3; rep++)
        {
            SliceRoot root = SliceRoot.Instance;
            foreach (object o in NewWave(root, crowd ? 2 : 0)) yield return o;
            keepAway = !crowd;
            player.transform.position = new Vector3(point.x, point.y, player.transform.position.z);
            foreach (object o in Frames(5)) yield return o;
            if (crowd)
            {
                Gather(point, 6f);
                for (int f = 0; f < Fps * 8; f++) foreach (object o in Frames(1)) yield return o;
            }
            else foreach (object o in Frames(60)) yield return o;
            Vector2 from = player.transform.position;
            int Close() => Living().Count(x => Vector2.Distance(x.transform.position, player.transform.position) < 1.5f);
            int closeAtStart = Close(), closeSum = 0, frames = 0, inside = 0, still = 0;
            Vector2 last = from;
            var trace = new CornerTrace(player);
            if (rep == 0 && HasArg("-tbSliceShots")) Shot("koseTekrar_" + (crowd ? "kalabalik" : "dusmansiz"));
            while (Vector2.Distance(player.transform.position, HomePoint) > 2.5f && frames < Fps * 10)
            {
                WalkTowards(HomePoint, player.transform.position);
                foreach (object o in Frames(1)) yield return o;
                frames++;
                closeSum += Close();
                Vector2 now = player.transform.position;
                bool stopped = Vector2.Distance(now, last) < 0.005f;
                if (stopped) still++;
                trace.Sample(frames, stopped, HomePoint - now);
                last = now;
                if (Blockers().Any(b => b.OverlapPoint(now))) inside++;
            }
            StopMoving();
            bool escaped = Vector2.Distance(player.transform.position, HomePoint) <= 2.5f;
            if (escaped && crowd) crowdOut++;
            if (escaped && !crowd) aloneOut++;
            rows.Add(new Dictionary<string, object>
            {
                ["crowd"] = crowd, ["repeat"] = rep + 1, ["walkedFrom"] = from.ToString("F2"), ["endedAt"] = last.ToString("F2"),
                ["exitSeconds"] = frames / (float)Fps, ["escaped"] = escaped, ["living"] = Living().Count, ["closeAtStart"] = closeAtStart,
                ["meanWithin1_5m"] = frames > 0 ? (float)closeSum / frames : 0f, ["stillFrames"] = still, ["framesInsideBlocker"] = inside,
                ["why"] = trace.Report()
            });
            keepAway = false;
            foreach (object o in Frames(30)) yield return o;
        }
        autoFight = fightBefore;
        Check("koseDusmansizCikis", aloneOut == 3);
        Check("koseKalabalikCikis", crowdOut == 3);
        Check("koseTekrarOlculdu", rows.Count == 6);
    }

    /// <summary>
    /// Oyunun uc cikis cagrisi dilimden: PauseManager.QuitToMainMenu, GameOverManager.GoToMainMenu ve RetryRun (Hub). Dilim
    /// sahnesinde bu bilesenler YOKTUR (uretici kaldirir): cagri gecici bilesenden yapilir. Ardindan Gameplay acilir ve oda
    /// verisine bakilir. Sahneler arasi yasayan yoneticiler listelenir. Sonunda normalden dilime girip donmek de sinanir.
    /// </summary>
    private static IEnumerable ExitRoutes()
    {
        const string gameplay = "Assets/_Project/Scenes/Gameplay.unity";
        var rows = new List<object>();
        report["exitRoutes"] = rows;
        autoFight = false;
        AstralSliceInputRig.ReleaseAll();
        bool complete = true;
        foreach (string route in new[] { "PauseManager.QuitToMainMenu", "GameOverManager.GoToMainMenu", "GameOverManager.RetryRun" })
        {
            var row = new Dictionary<string, object> { ["route"] = route };
            rows.Add(row);
            RunManager sliceRun = RunManager.Instance;
            row["sliceHasPauseManager"] = PauseManager.Instance != null;
            row["sliceHasGameOverManager"] = UnityEngine.Object.FindAnyObjectByType<GameOverManager>(FindObjectsInactive.Include) != null;
            row["note"] = "cagri gecici bilesenden: dilimde bu dugme yok";
            player = null;
            var go = new GameObject("TestExitRoute");
            string target = route.EndsWith("RetryRun", StringComparison.Ordinal) ? "Hub" : "MainMenu";
            if (target == "Hub") go.AddComponent<GameOverManager>().RetryRun();
            else if (route.StartsWith("Pause", StringComparison.Ordinal)) go.AddComponent<PauseManager>().QuitToMainMenu();
            else go.AddComponent<GameOverManager>().GoToMainMenu();
            foreach (object o in WaitUntil(() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == target, 30f)) yield return o;
            foreach (object o in Frames(60)) yield return o;
            bool arrived = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == target && SliceRoot.Instance == null;
            row["arrived"] = arrived;
            row["gateClosed"] = !AstralSlice.Active;
            row["sameRunManagerInMenu"] = RunManager.Instance != null && RunManager.Instance == sliceRun;
            row["persistent"] = PersistentManagers();
            if (go != null) UnityEngine.Object.Destroy(go); // PauseManager kalicidir: Gameplay'inkine karismasin
            foreach (object o in Frames(3)) yield return o;

            foreach (object o in OpenGameplay(gameplay)) yield return o;
            bool clean = NormalRoom(out Dictionary<string, object> detail);
            row["gameplay"] = detail;
            row["gameplayHasPauseManager"] = PauseManager.Instance != null;
            row["gameplayHasGameOverManager"] = UnityEngine.Object.FindAnyObjectByType<GameOverManager>(FindObjectsInactive.Include) != null;
            row["persistentInGameplay"] = PersistentManagers();
            row["sandboxActive"] = SaveSandbox.Active && SaveManager.Instance != null && SaveManager.Instance.IsSandboxed;
            if (HasArg("-tbSliceShots")) Shot("cikis_" + route.Replace('.', '_'));
            Check("cikisYolu:" + route, arrived && !AstralSlice.Active && clean && SaveSandbox.Active);
            if (!arrived) complete = false;

            // Sonraki yol temiz baslasin (yalniz test): kalan RunManager kaldirilir, dilim kendininkiyle acilir.
            if (RunManager.Instance != null) UnityEngine.Object.Destroy(RunManager.Instance.gameObject);
            foreach (object o in Frames(3)) yield return o;
            foreach (object o in OpenSlice()) yield return o;
            if (player == null) yield break;
        }

        // Normalden (temiz RunManager ile Gameplay) dilime, sonra geri: normal RunManager AYNI nesne kalmali.
        var round = new Dictionary<string, object>();
        report["normalSliceNormal"] = round;
        player = null;
        // Dilimin RunManager'i bilerek kaldirilir; normal sahne kendininkini kursun.
        if (RunManager.Instance != null) UnityEngine.Object.Destroy(RunManager.Instance.gameObject);
        foreach (object o in Frames(3)) yield return o;
        foreach (object o in OpenGameplay(gameplay)) yield return o;
        RunManager normal = RunManager.Instance;
        bool cleanStart = NormalRoom(out Dictionary<string, object> first);
        round["before"] = first;
        foreach (object o in OpenSlice()) yield return o;
        bool sliceOpened = SliceRoot.Instance != null && AstralSlice.Active;
        round["sliceOpened"] = sliceOpened;
        round["sliceUsesNormalRunManager"] = normal != null && RunManager.Instance == normal;
        player = null;
        foreach (object o in OpenGameplay(gameplay)) yield return o;
        bool cleanEnd = NormalRoom(out Dictionary<string, object> last);
        round["after"] = last;
        round["sameNormalRunManager"] = normal != null && RunManager.Instance == normal;
        round["note"] = "kayit yalitimi acikken sinandi; gercek kayitla acilmis oturumdan dilime giris SliceRoot.Awake'te reddedilir (kod, kosmadi)";
        Check("normaldenDilimeVeGeri", sliceOpened && normal != null && RunManager.Instance == normal && cleanStart && cleanEnd);

        if (RunManager.Instance != null) UnityEngine.Object.Destroy(RunManager.Instance.gameObject);
        foreach (object o in Frames(3)) yield return o;
        foreach (object o in OpenSlice()) yield return o;
        if (SliceRoot.Instance == null || player == null || !AstralSlice.Active) complete = false;
        Check("cikisYollariTamamlandi", complete && rows.Count == 3);
    }

    private static IEnumerable OpenSlice()
    {
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(SliceRoot.ScenePath,
            new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
        foreach (object o in WaitUntil(() => SliceRoot.Instance != null && SliceRoot.Instance.Player != null, 30f)) yield return o;
        foreach (object o in Frames(60)) yield return o;
        player = SliceRoot.Instance != null ? SliceRoot.Instance.Player : null;
    }

    private static IEnumerable OpenGameplay(string path)
    {
        PlayerCombat old = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path,
            new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
        foreach (object o in Frames(5)) yield return o;
        foreach (object o in WaitUntil(() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == path
            && UnityEngine.Object.FindAnyObjectByType<PlayerCombat>() is PlayerCombat p && p != old, 30f)) yield return o;
        foreach (object o in Frames(90)) yield return o;
    }

    /// <summary>DontDestroyOnLoad sahnesindeki kok nesneler ve uzerlerindeki oyun bilesenleri (motor bilesenleri haric).</summary>
    private static List<object> PersistentManagers()
    {
        return UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include)
            .Where(m => m != null && m.gameObject.scene.name == "DontDestroyOnLoad" && m.transform.parent == null
                        && m.GetType().Assembly.GetName().Name.StartsWith("Assembly-CSharp", StringComparison.Ordinal))
            .Select(m => m.gameObject.name + ":" + m.GetType().Name).Distinct().OrderBy(s => s, StringComparer.Ordinal)
            .Select(s => (object)s).ToList();
    }

    /// <summary>
    /// Oyunun KENDI alti dalga gecisi (StartPhase cagrilmaz; gerekirse dilim kendini bastan baslatir). Her gecisten sonraki ilk
    /// kareden, planlanan herkes dogduktan 90 kare sonrasina kadar beklenen olcekten sapan her dusman kaydedilir.
    /// </summary>
    private static IEnumerable SpawnScaleTimeline()
    {
        var runs = new List<object>();
        report["spawnScale"] = runs;
        int deviating = 0, incomplete = 0;
        for (int run = 0; run < 6; run++)
        {
            SliceRoot old = SliceRoot.Instance;
            int phaseWas = old != null ? old.Phase : -1;
            SliceState.lockedTier = run % 2 == 0 ? 3 : -1; // kademe artik olcegi degistirmez (kuculme kaldirildi)
            bool Changed() => SliceRoot.Instance != null && SliceRoot.Instance.Player != null
                              && (SliceRoot.Instance != old || SliceRoot.Instance.Phase != phaseWas);
            double until = EditorApplication.timeSinceStartup + 60.0;
            while (!Changed() && EditorApplication.timeSinceStartup < until)
            {
                foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
                foreach (object o in Frames(1)) yield return o;
            }
            SliceRoot now = SliceRoot.Instance;
            bool changed = Changed();
            if (now != null && now.Player != null) player = now.Player;
            var log = new List<object>();
            int samples = 0, most = 0, fullAt = -1;
            int planned = changed ? now.phases[now.Phase].waves[0].enemyGroups.Sum(g => g.count) : 0;
            int phaseSeen = changed ? now.Phase : -1;
            for (int f = 0; changed && f < 1500 && (fullAt < 0 || f < fullAt + 90) && SliceRoot.Instance == now && now.Phase == phaseSeen; f++)
            {
                var bucket = new List<object>();
                List<EnemyBase> living = Living();
                most = Mathf.Max(most, living.Count);
                if (fullAt < 0 && living.Count >= planned) fullAt = f;
                ScaleSnapshot(now, living, "+" + f, bucket);
                samples += bucket.Count;
                if (log.Count < 60) log.AddRange(bucket);
                foreach (object o in Frames(1)) yield return o;
            }
            deviating += samples;
            if (!changed || fullAt < 0) incomplete++;
            runs.Add(new Dictionary<string, object>
            {
                ["run"] = run, ["from"] = phaseWas, ["phase"] = phaseSeen, ["restarted"] = now != old, ["lockedTier"] = SliceState.lockedTier,
                ["planned"] = planned, ["fullAtFrame"] = fullAt, ["enemies"] = most, ["deviatingSamples"] = samples, ["first"] = log
            });
        }
        SliceState.lockedTier = -1;
        Check("olcekTumDalgalarTamam", runs.Count == 6 && incomplete == 0);
        Check("dogumdanBeriOlcekSabit", runs.Count == 6 && incomplete == 0 && deviating == 0);
    }

    private static IEnumerable InputChecks(SliceRoot root)
    {
        foreach (object o in Frames(30)) yield return o;
        var row = new Dictionary<string, object>();
        report["input"] = row;

        foreach ((Key key, Vector2 direction, string label) step in new[]
                 {
                     (Key.D, Vector2.right, "D"), (Key.A, Vector2.left, "A"),
                     (Key.W, Vector2.up, "W"), (Key.S, Vector2.down, "S")
                 })
        {
            Vector2 from = player.transform.position;
            AstralSliceInputRig.Hold(step.key, true);
            foreach (object o in Frames(25)) yield return o;
            AstralSliceInputRig.Hold(step.key, false);
            float moved = Vector2.Dot((Vector2)player.transform.position - from, step.direction);
            row["yurume" + step.label] = moved;
            Check("girdiYurume" + step.label, moved > 0.5f);
            foreach (object o in Frames(10)) yield return o;
        }

        Vector2 aim = (Vector2)player.transform.position + Vector2.right * 3f;
        AstralSliceInputRig.PointAtGameplay(aim);
        foreach (object o in Frames(5)) yield return o;

        int before = attacksStarted;
        AstralSliceInputRig.ClickLeft();
        foreach (object o in Frames(70)) yield return o;
        Check("girdiSaldiri", attacksStarted > before);
        before = parriesStarted;
        AstralSliceInputRig.ClickRight();
        foreach (object o in Frames(120)) yield return o;
        Check("girdiParry", parriesStarted > before);
        before = dashesStarted;
        AstralSliceInputRig.Tap(Key.LeftShift);
        foreach (object o in Frames(90)) yield return o;
        Check("girdiDash", dashesStarted > before);

        // Panel: acikken ustune tiklamak saldiri baslatmaz; imlec cikinca saldiri yeniden calisir.
        SlicePanel panel = UnityEngine.Object.FindAnyObjectByType<SlicePanel>();
        AstralSliceInputRig.Tap(Key.F1);
        foreach (object o in Frames(10)) yield return o;
        Check("panelF1Acildi", panel != null && panel.IsOpen);
        if (panel != null)
            AstralSliceInputRig.PointAtScreen(new Vector2(panel.LastRect.x + 20f, panel.LastScreenHeight - panel.LastRect.y - 20f));
        foreach (object o in Frames(5)) yield return o;
        Check("panelImlecUstunde", panel != null && panel.PointerOver);
        before = attacksStarted;
        AstralSliceInputRig.ClickLeft();
        foreach (object o in Frames(60)) yield return o;
        Check("panelTiklamasiSaldirmaz", attacksStarted == before);
        AstralSliceInputRig.PointAtGameplay((Vector2)player.transform.position + Vector2.right * 3f);
        foreach (object o in Frames(5)) yield return o;
        AstralSliceInputRig.ClickLeft();
        foreach (object o in Frames(60)) yield return o;
        Check("panelDisindaSaldiriCalisir", attacksStarted > before);
        AstralSliceInputRig.Tap(Key.F1);
        foreach (object o in Frames(10)) yield return o;
        Check("panelF1Kapandi", panel != null && !panel.IsOpen);
        row["saldiri"] = attacksStarted;
        row["parry"] = parriesStarted;
        row["dash"] = dashesStarted;
        Check("tamamlandi:girdi", true); // yalniz sona ulasilinca: erken cikan bolum tamam sayilmaz
    }

    /// <summary>F6, F7 ve F10 yalniz alan degistirmemeli: olculen sonuc pipeline, kamera ve tutulma degeridir.</summary>
    private static IEnumerable LookChecks(SliceRoot root)
    {
        var row = new Dictionary<string, object>();
        report["look"] = row;
        AstralRenderScope scope = AstralRenderScope.Current;
        bool ready = root.environment != null && scope != null && scope.Applied && AstralTempoDriver.Instance != null;
        Check("gorunumKatmaniBagli", ready);
        if (!ready) yield break;

        UnityEngine.Rendering.RenderPipelineAsset modern = QualitySettings.renderPipeline;
        row["pipeline"] = modern != null ? modern.name : null;
        Check("dilimPipeline", modern == scope.settings.pipeline);
        Check("yeniCevreAcikEskiKapali", root.environment.activeInHierarchy && !root.legacyArena.activeInHierarchy);

        AstralSliceInputRig.Tap(Key.F7);
        foreach (object o in Frames(20)) yield return o;
        Camera cam = IsoStage.ActiveCamera;
        Check("F7PostKapandi", cam != null && !cam.GetUniversalAdditionalCameraData().renderPostProcessing);
        Shot("gorunum_postKapali");
        AstralSliceInputRig.Tap(Key.F7);
        foreach (object o in Frames(20)) yield return o;
        Check("F7PostAcildi", cam != null && cam.GetUniversalAdditionalCameraData().renderPostProcessing);
        Shot("gorunum_yeni");

        // Tutulma ve kademe yumusamasi olceksiz (gercek) zamanla surer; kare saymak yetmez.
        // Profil gercekten yigina ulasiyor mu (varligin atanmis olmasi yetmez).
        var stacked = UnityEngine.Rendering.VolumeManager.instance.stack.GetComponent<ColorAdjustments>();
        bool hasProfile = scope.settings.volumeProfile.TryGet(out ColorAdjustments profiled);
        row["volumeContrast"] = new Dictionary<string, object>
        {
            ["stack"] = stacked != null ? (object)stacked.contrast.value : null, ["profile"] = hasProfile ? (object)profiled.contrast.value : null
        };
        Check("volumeUygulandi", hasProfile && profiled.contrast.overrideState && stacked != null
                                 && Mathf.Abs(stacked.contrast.value - profiled.contrast.value) < 0.01f);

        int tierBefore = TempoManager.Instance.EffectiveTierIndex;
        AstralSliceInputRig.Tap(Key.F10);
        foreach (object o in Frames(5)) yield return o;
        Check("F10SecimAcildi", SliceState.previewT4);
        foreach (object o in WaitUntil(() => AstralTempoDriver.Instance.Eclipse > 0.95f, 5f)) yield return o;
        row["f10Tutulma"] = AstralTempoDriver.Instance.Eclipse;
        Check("F10TutulmaGorundu", AstralTempoDriver.Instance.Eclipse > 0.9f);
        Check("F10MekanikDegismedi", TempoManager.Instance.EffectiveTierIndex == tierBefore);
        Shot("gorunum_T4");
        AstralSliceInputRig.Tap(Key.F10);
        foreach (object o in Frames(5)) yield return o;
        Check("F10SecimKapandi", !SliceState.previewT4);
        foreach (object o in WaitUntil(() => AstralTempoDriver.Instance.Eclipse < 0.05f, 5f)) yield return o;
        Check("F10Kapandi", AstralTempoDriver.Instance.Eclipse < 0.1f);

        AstralSliceInputRig.Tap(Key.F6);
        foreach (object o in Frames(60)) yield return o;
        row["f6Pipeline"] = QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline.name : null;
        Check("F6EskiGorunum", !AstralSlice.Active && QualitySettings.renderPipeline != modern
                               && root.legacyArena.activeInHierarchy && !root.environment.activeInHierarchy);
        Check("F6YalitimAcikKaldi", SaveSandbox.Active && SaveManager.Instance.IsSandboxed);
        Shot("gorunum_eski");
        AstralSliceInputRig.Tap(Key.F6);
        foreach (object o in Frames(60)) yield return o;
        Check("F6YeniyeDondu", AstralSlice.Active && QualitySettings.renderPipeline == modern
                               && root.environment.activeInHierarchy && !root.legacyArena.activeInHierarchy);

        // Neon katmani T3'te hicbir sey cizmemeli.
        SliceState.lockedTier = 3;
        foreach (object o in Frames(120)) yield return o;
        int shells = UnityEngine.Object.FindObjectsByType<TempoNeonShellPart>(FindObjectsInactive.Exclude)
            .Count(p => p.GetComponent<Renderer>() != null && p.GetComponent<Renderer>().enabled);
        int lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude)
            .Count(l => l.enabled && l.name.StartsWith("TempoNeon"));
        row["neonKabukT3"] = shells;
        row["neonIsikT3"] = lights;
        row["isiklar"] = string.Join(", ", UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude)
            .Where(l => l.enabled).GroupBy(l => l.name).OrderBy(g => g.Key).Select(g => g.Key + " x" + g.Count()));
        Check("neonKabukKapali", shells == 0);
        Check("neonIsikKapali", lights == 0);
        SliceState.lockedTier = -1;
        foreach (object o in Frames(30)) yield return o;
        Check("tamamlandi:gorunum", true); // yalniz sona ulasilinca: erken cikan bolum tamam sayilmaz
    }

    /// <summary>Kahraman: form ve kademe modulleri manifest kuraliyla ayni, eski ag gorunmuyor, kumas govdeye ve zemine girmiyor.</summary>
    private static IEnumerable CharacterChecks(SliceRoot root)
    {
        CharacterVisualCatalogSO.Entry entry = root.characters != null ? root.characters.Hero : null;
        if (entry == null)
        {
            report["hero"] = "katalogda kahraman yok (eski model)";
            yield break;
        }
        var rows = new List<object>();
        report["hero"] = rows;
        AstralCharacterVisual visual = player.GetComponentInChildren<AstralCharacterVisual>(true);
        Check("kahramanBaglandi", visual != null && visual.Shown);
        if (visual == null) yield break;

        foreach (TempoBladeForm form in new[] { TempoBladeForm.None, TempoBladeForm.Human, TempoBladeForm.Demon })
        foreach (int tier in new[] { 0, 3 })
        {
            root.SetForm(form);
            SliceState.lockedTier = tier;
            foreach (object o in Settle(tier)) yield return o;
            string expected = string.Join(",", entry.modules.Where(m => m.Visible(form, tier)).Select(m => m.name)
                .OrderBy(n => n, StringComparer.Ordinal));
            visual.Describe(out string visible, out int visibleLegacy);
            string label = form + "_T" + tier;
            Check("kahramanModulleri:" + label, visible == expected);
            Check("eskiGovdeGizli:" + label, visibleLegacy == 0);
            rows.Add(new Dictionary<string, object> { ["state"] = label, ["visible"] = visible, ["legacyVisible"] = visibleLegacy });
            foreach (object o in WaitUntil(() => !HeroFlashing(), 1f)) yield return o;
            Shot("kahraman_" + label);
            CloseUp("kahraman_yakin_" + label);
            rows.Add(new Dictionary<string, object> { ["greenSources:" + label] = GreenSources() });
        }
        root.SetForm(TempoBladeForm.None);
        SliceState.lockedTier = -1;

        // Kosu, donus ve Dash boyunca kumasin en derin girisi.
        float worstCapsule = 0f, worstGround = 0f, worstAngle = 0f;
        string worstPair = "";
        Key[] keys = { Key.D, Key.W, Key.A, Key.S };
        for (int k = 0; k < keys.Length; k++)
        {
            AstralSliceInputRig.Hold(keys[k], true);
            if (k == 2) AstralSliceInputRig.Tap(Key.LeftShift);
            for (int f = 0; f < 40; f++)
            {
                foreach (object o in Frames(1)) yield return o;
                visual.Cloth.Measure(out float capsule, out float groundDepth, out string pair);
                if (capsule > worstCapsule) worstPair = pair;
                worstCapsule = Mathf.Max(worstCapsule, capsule);
                worstGround = Mathf.Max(worstGround, groundDepth);
                worstAngle = Mathf.Max(worstAngle, visual.Cloth.AngleExcess());
            }
            AstralSliceInputRig.Hold(keys[k], false);
        }
        rows.Add(new Dictionary<string, object>
        {
            ["clothBones"] = visual.Cloth.BoneCount, ["worstCapsuleDepthMm"] = worstCapsule * 1000f, ["worstPair"] = worstPair, ["worstGroundDepthMm"] = worstGround * 1000f,
            ["worstAngleExcessDeg"] = worstAngle
        });
        Check("kumasAciSiniri", worstAngle < 0.5f);
        Check("kumasGovdeyeGirmiyor", worstCapsule < 0.02f);
        Check("kumasZemineGirmiyor", worstGround < 0.01f);
        Check("tamamlandi:karakter", true); // yalniz sona ulasilinca: erken cikan bolum tamam sayilmaz
    }

    /// <summary>
    /// V2 klipleri: dilim kutuphanesi secili, durus katmani oynuyor, her silahin saldirisi V2 klibini seciyor ve eski
    /// gorunumde ortak kutuphane geri geliyor. Ayak kaymasi ve bicak bulusmasi burada OLCULMEZ.
    /// </summary>
    private static IEnumerable AnimationChecks(SliceRoot root)
    {
        var row = new Dictionary<string, object>();
        report["animations"] = row;
        if (root.animations == null)
        {
            row["durum"] = "V2 kutuphanesi yok; ortak klipler oynuyor";
            yield break;
        }
        Check("dilimKutuphanesi", CombatAnimationLibrarySO.Instance == root.animations && HeroAnimatorDriver.StanceLayerActive);
        CombatAnimationPlayer clips = player.GetComponentInChildren<CombatAnimationPlayer>(true);
        HeroWeaponSocket animationSocket = player.GetComponentInChildren<HeroWeaponSocket>(true);
        for (int i = 0; i < root.weapons.Length; i++)
        {
            root.SetWeapon(i);
            foreach (object o in Frames(60)) yield return o;
            CombatAnimationSetSO set = root.animations.HeroSet(root.weapons[i].weaponType);
            bool stance = clips != null && clips.StanceActive;
            // Surucunun kullandigi ayni anahtar (takili silahin kimligi).
            string key = animationSocket != null ? animationSocket.CurrentAnimationKey : null;
            var steps = new List<object>();
            string path = "";
            bool personal = false;
            List<(ComboStepData step, AttackMotion motion)> combo = AstralInspector.ResolveCombo(root.weapons[i]);
            for (int step = 0; set != null && step < combo.Count; step++)
            {
                AttackAnimationEntry entry = set.FindAttack(combo[step].motion, key, step);
                string clipPath = entry != null ? AssetDatabase.GetAssetPath(entry.clip) : "(yok)";
                if (step == 0) path = clipPath;
                if (entry != null && !string.IsNullOrEmpty(key) && string.Equals(entry.attackId, key, StringComparison.OrdinalIgnoreCase)) personal = true;
                steps.Add(combo[step].motion + " -> " + Path.GetFileName(clipPath));
            }
            // Silaha ozel klibi olan silah (eski dort silah) onu secmeli; olmayan silah (asama 8 paket 3: klipler tur
            // katmaninda, ayni turun her silahi icin) her adimda kendi turunun klibini secmeli.
            bool hasPersonal = set != null && !string.IsNullOrEmpty(key) && set.attacks.Exists(a => a != null
                && string.Equals(a.attackId, key, StringComparison.OrdinalIgnoreCase));
            string typePrefix = "Hero_" + root.weapons[i].weaponType + "_";
            bool typeClips = steps.Count == combo.Count && combo.Count > 0
                && steps.TrueForAll(s => ((string)s).Contains("-> " + typePrefix));
            row[root.weapons[i].name] = new Dictionary<string, object>
            {
                ["stanceActive"] = stance, ["animationKey"] = key, ["comboClips"] = steps, ["anyPersonalClip"] = personal,
                ["hasPersonalClips"] = hasPersonal, ["typeClips"] = typeClips, ["note"] = "kutuphane secimi (oynatilan klip degil)"
            };
            if (hasPersonal) Check("bireyselKlipSeciliyor:" + root.weapons[i].name, personal);
            else Check("turKlibiSeciliyor:" + root.weapons[i].name, typeClips);
            // Kullanici karari (asama 8 paket 3): mizrak savrulmaz, her adim saplamadir.
            if (root.weapons[i].weaponType == WeaponType.Spear)
                Check("mizrakHerAdimdaSaplar", combo.Count > 0 && combo.TrueForAll(c => c.motion == AttackMotion.Thrust)
                    && steps.TrueForAll(s => ((string)s).Contains("Hero_Spear_Thrust")));
            Check("durusOynuyor:" + root.weapons[i].name, stance);
            Check("saldiriKlibiV2:" + root.weapons[i].name, path.Contains("/AstralV2/"));
            CloseUp("durus_" + i);
        }
        root.SetWeapon(0);
        AstralSliceInputRig.Tap(Key.F6);
        foreach (object o in Frames(30)) yield return o;
        Check("eskiGorunumdeOrtakKutuphane", CombatAnimationLibrarySO.Instance != root.animations && !HeroAnimatorDriver.StanceLayerActive);
        AstralSliceInputRig.Tap(Key.F6);
        foreach (object o in Frames(60)) yield return o;
        Check("yeniGorunumdeDilimKutuphanesi", CombatAnimationLibrarySO.Instance == root.animations && HeroAnimatorDriver.StanceLayerActive);
        Check("tamamlandi:animasyon", true); // yalniz sona ulasilinca: erken cikan bolum tamam sayilmaz
    }

    // ------------------------------------------------------------------ gercek oyunda hareket

    private static readonly System.Reflection.FieldInfo ComboWindowField = typeof(PlayerCombat).GetField("comboWindowTimer", Private);

    private static readonly System.Reflection.FieldInfo ComboIndexField = typeof(PlayerCombat).GetField("comboIndex", Private);

    private static readonly Dictionary<string, Dictionary<string, object>> contactCache = new Dictionary<string, Dictionary<string, object>>();

    /// <summary>Klip karesi bu ayagin temas penceresinde mi. [34, 5] gibi araliklar dongu sinirini gecer.</summary>
    private static bool InContact(string clipPath, string side, int frame)
    {
        if (!contactCache.TryGetValue(clipPath, out Dictionary<string, object> contacts))
        {
            string manifest = Path.ChangeExtension(clipPath, null) + ".move.json";
            var data = File.Exists(manifest) ? AssetStudioBridge.Json.Parse(File.ReadAllText(manifest)) as Dictionary<string, object> : null;
            contacts = data != null && data.TryGetValue("contacts", out object value) ? value as Dictionary<string, object> : null;
            contactCache[clipPath] = contacts;
        }
        if (contacts == null) return false;
        foreach (object window in AssetStudioBridge.Json.List(contacts, side))
        {
            var pair = (List<object>)window;
            int first = Convert.ToInt32(pair[0]), last = Convert.ToInt32(pair[1]);
            if (first <= last ? frame >= first && frame <= last : frame >= first || frame <= last) return true;
        }
        return false;
    }

    private static T Hidden<T>(object target, string field) => (T)target.GetType().GetField(field, Private).GetValue(target);

    /// <summary>O an OYNAYAN klibin yolu (grafikten okunur, kutuphane secimi degil): once eylem, yoksa durus bekleme klibi.</summary>
    private static string PlayingClip(CombatAnimationPlayer clips, out bool action)
    {
        action = clips.IsPlayingClip;
        if (action)
        {
            var slots = Hidden<UnityEngine.Animations.AnimationClipPlayable[]>(clips, "slots");
            int active = Hidden<int>(clips, "activeSlot");
            if (active >= 0 && slots[active].IsValid()) return AssetDatabase.GetAssetPath(slots[active].GetAnimationClip());
        }
        if (!clips.StanceActive) return "";
        AnimationClip idle = Hidden<AnimationClip[]>(clips, "stanceClips")[0];
        return idle != null ? AssetDatabase.GetAssetPath(idle) : "";
    }

    /// <summary>
    /// 1) Kapinin iki yani: gercek tikla baslayan saldirida oynayan klip. 2) Durus -> uc vuruslu kombo -> durus, kare kare
    /// goruntu ve kemik donus hizi. 3) Kosuda ayagin dunya uzayindaki kaymasi (kok hareketi dahil). 4) Cift bicakta iki elin izi.
    /// Gecis ve kayma icin esik UYDURULMAZ: sayilar rapordur, hukum goruntuyle verilir.
    /// </summary>
    private static IEnumerable MotionChecks(SliceRoot root)
    {
        var row = new Dictionary<string, object>();
        report["motion"] = row;
        CombatAnimationPlayer clips = player.GetComponentInChildren<CombatAnimationPlayer>(true);
        Animator animator = clips != null ? clips.animator : null;
        Check("hareketOlcumuHazir", animator != null && animator.isHuman);
        if (animator == null || !animator.isHuman) yield break;
        root.SetWeapon(0);

        foreach (bool modern in new[] { true, false })
        {
            if (SliceState.legacyLook == modern) AstralSliceInputRig.Tap(Key.F6);
            foreach (object o in Frames(60)) yield return o;
            Check("kapi" + (modern ? "Acik" : "Kapali"), AstralSlice.Active == modern);
            AstralSliceInputRig.PointAtGameplay((Vector2)player.transform.position + Vector2.right * 2f);
            AstralSliceInputRig.ClickLeft();
            string played = "";
            for (int f = 0; f < 40 && played.Length == 0; f++)
            {
                foreach (object o in Frames(1)) yield return o;
                string path = PlayingClip(clips, out bool action);
                if (action) played = path;
            }
            bool v2 = played.Contains("/AstralV2/");
            row[modern ? "kapiAcikKlip" : "kapiKapaliKlip"] = played;
            Check(modern ? "acikkenV2Oynuyor" : "kapaliykenV1Oynuyor", played.Length > 0 && v2 == modern);
            foreach (object o in Frames(90)) yield return o;
        }
        if (SliceState.legacyLook) AstralSliceInputRig.Tap(Key.F6);
        foreach (object o in Frames(90)) yield return o;

        // Iska kurali devrede oldugu icin kare kare gecis kaydi da gercek hedefe karsi alinir.
        dummy = Living().FirstOrDefault();
        Check("komboHedefiVar", dummy != null);
        foreach (object o in Frames(30)) yield return o;
        // Kombo gecisi: her karede klip adi ve izlenen kemiklerin en buyuk donus hizi.
        var bones = new[] { HumanBodyBones.Spine, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperArm,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftUpperLeg }.Select(b => animator.GetBoneTransform(b)).Where(t => t != null).ToArray();
        var before = bones.Select(b => b.localRotation).ToArray();
        var frames = new List<object>();
        string last = "";
        int switches = 0, emptyFrames = 0;
        float worst = 0f;
        var actions = new List<object>();
        for (int f = 0; f < 130; f++)
        {
            if (f >= 10 && f < 90 && f % 5 == 0) // kisa araliklarla basis: adim oyunun kendi kombo penceresinde ilerler
            {
                AstralSliceInputRig.PointAtGameplay((Vector2)player.transform.position + Vector2.right * 2f);
                AstralSliceInputRig.ClickLeft();
            }
            foreach (object o in Frames(1)) yield return o;
            string clip = Path.GetFileNameWithoutExtension(PlayingClip(clips, out bool action));
            if (clip.Length == 0) emptyFrames++;
            float turn = 0f;
            for (int b = 0; b < bones.Length; b++)
            {
                turn = Mathf.Max(turn, Quaternion.Angle(before[b], bones[b].localRotation));
                before[b] = bones[b].localRotation;
            }
            bool changed = clip != last;
            if (changed && f > 0) switches++;
            last = clip;
            if (action && !actions.Contains(clip)) actions.Add(clip);
            worst = Mathf.Max(worst, turn);
            frames.Add(new Dictionary<string, object> { ["f"] = f, ["clip"] = clip, ["action"] = action, ["maxBoneDegPerFrame"] = turn, ["switch"] = changed });
            if (HasArg("-tbSliceShots") && f >= 8 && f < 128 && f % 4 == 0)
                CloseUpAt($"gecis_{f:000}", player.GetComponentInChildren<Iso3DVisual>(true).transform.position, 480);
        }
        row["comboFrames"] = frames;
        row["comboClipSwitches"] = switches;
        row["comboEmptyFrames"] = emptyFrames;
        row["comboWorstBoneDegPerFrame"] = worst;
        row["comboActions"] = actions;
        Check("komboKlipleriOynadi", actions.Count >= 2 && switches >= 3 && emptyFrames == 0);

        // Iska kurali (art arda iskada kombo dusurulur) devrede: gercek bir hedef gerekir. Hedef yoksa denetim basarisizdir.
        var combos = new List<object>();
        row["combos"] = combos;
        for (int trial = 0; trial < root.weapons.Length * 2; trial++)
        {
            int w = trial / 2;
            bool byWindow = trial % 2 == 0; // false: 5 karede bir basis (yalniz karsilastirma, denetim degil)
            var trace = new List<object>();
            root.SetWeapon(w);
            foreach (object o in Frames(90)) yield return o;
            int length = AstralInspector.ResolveCombo(root.weapons[w]).Count;
            var steps = new List<int>();
            var clipsSeen = new List<object>();
            int pressedAt = -100;
            void Record(PlayerAttackFeedbackData data) { if (data.comboStep >= 0) steps.Add(data.comboStep); }
            player.OnAttackStarted += Record;
            for (int f = 0; f < 120 * length + 60 && steps.Count < length; f++)
            {
                float window = (float)ComboWindowField.GetValue(player);
                bool press = !byWindow ? f % 5 == 0 : steps.Count == 0 ? f % 20 == 0 : window > 0f && f - pressedAt >= 6;
                if (byWindow && trace.Count < 160)
                    trace.Add($"{f}: pencere {window:F3} dizin {(int)ComboIndexField.GetValue(player)} adim {steps.Count}{(press ? " BAS" : "")}{(clips.IsPlayingClip ? " klip" : "")}");
                if (press)
                {
                    pressedAt = f;
                    AstralSliceInputRig.PointAtGameplay((Vector2)player.transform.position + Vector2.right * 2f);
                    AstralSliceInputRig.ClickLeft(2);
                }
                foreach (object o in Frames(1)) yield return o;
                string playing = Path.GetFileNameWithoutExtension(PlayingClip(clips, out bool acting));
                if (acting && (clipsSeen.Count == 0 || (string)clipsSeen[clipsSeen.Count - 1] != playing)) clipsSeen.Add(playing);
            }
            player.OnAttackStarted -= Record;
            bool alive = dummy != null && !dummy.IsDying;
            if (!alive) notes.Add("kombo hedefi oldu: " + root.weapons[w].name);
            bool ordered = steps.Count >= length && Enumerable.Range(0, length).All(i => steps[i] == i);
            combos.Add(new Dictionary<string, object>
            {
                ["targetAlive"] = alive, ["rhythm"] = byWindow ? "pencere" : "5 kare", ["trace"] = trace, ["weapon"] = root.weapons[w].name, ["length"] = length, ["steps"] = string.Join(",", steps), ["clips"] = clipsSeen
            });
            if (byWindow) Check("komboAdimlari:" + root.weapons[w].name, alive && length >= 2 && ordered);
            foreach (object o in Frames(90)) yield return o;
        }
        if (dummy != null) EnemyHealthField.SetValue(dummy, dummy.MaxHealth);
        dummy = null;
        root.SetWeapon(0);
        // Saldiri adimlari oyuncuyu duvara tasiyabilir: kosu olcumu ortadan baslar.
        player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
        foreach (object o in Frames(60)) yield return o;

        // Ayak kaymasi: basan ayak ve kare araligi manifestteki contacts'tan (tahmin yok); kok hareketi dahil dunya hizi.
        // Olculen sey ayak bilegi kemigidir: topuk-burun yuvarlanmasi da hiza katilir.
        Transform[] feet = { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) };
        Iso3DVisual visual = player.GetComponentInChildren<Iso3DVisual>(true);
        Vector3 up = Iso3DSettings.Tilt * Vector3.up;
        var slide = new List<float>();
        var speeds = new List<float>();
        var slideRows = new List<object>();
        row["footSlideByDirection"] = slideRows;
        foreach (Key key in new[] { Key.D, Key.A, Key.W, Key.S })
        {
            player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
            foreach (object o in Frames(30)) yield return o;
            AstralSliceInputRig.Hold(key, true);
            foreach (object o in Frames(30)) yield return o; // hizlanma
            var planted = new List<float>();
            var body = new List<float>();
            var gaits = new SortedDictionary<string, int>();
            int noContact = 0, edgeFrames = 0;
            var plantedBefore = new bool[2];
            var windows = new[] { new PlantWindow(), new PlantWindow() };
            var net6 = new List<float>();
            string clipBefore = "";
            var feetBefore = feet.Select(f => f.position).ToArray();
            Vector3 rootBefore = visual.transform.position;
            for (int f = 0; f < 36; f++)
            {
                foreach (object o in Frames(1)) yield return o;
                float dt = Mathf.Max(1e-4f, Time.deltaTime);
                var slots = Hidden<UnityEngine.Animations.AnimationClipPlayable[]>(clips, "stanceSlots");
                float[] weights = Hidden<float[]>(clips, "gaitWeight");
                int gait = 1;
                for (int s = 2; s < slots.Length; s++)
                    if (Hidden<bool>(clips, "hasGaits") && slots[s].IsValid() && weights[s] > weights[gait]) gait = s;
                AnimationClip clip = slots[gait].IsValid() ? slots[gait].GetAnimationClip() : null;
                Vector3 rootNow = visual.transform.position;
                body.Add((rootNow - rootBefore).magnitude / dt);
                if (clip != null)
                {
                    string name = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(clip));
                    Count(gaits, name);
                    int frame = (int)(slots[gait].GetTime() % clip.length * clip.frameRate);
                    bool any = false;
                    for (int i = 0; i < 2; i++)
                    {
                        bool now = InContact(AssetDatabase.GetAssetPath(clip), i == 0 ? "L" : "R", frame);
                        bool kept = now && plantedBefore[i] && clipBefore == name;
                        plantedBefore[i] = now;
                        if (!kept) windows[i].Reset();
                        else if (windows[i].Add(feetBefore[i], feet[i].position, dt, up, out float net)) net6.Add(net);
                        if (!now) continue;
                        any = true;
                        if (!kept)
                        {
                            edgeFrames++; // hareketin bir ucu havada: kayma degil inistir
                            continue;
                        }
                        Vector3 move = feet[i].position - feetBefore[i];
                        planted.Add((move - up * Vector3.Dot(move, up)).magnitude / dt);
                    }
                    clipBefore = name;
                    if (!any) noContact++;
                }
                for (int i = 0; i < 2; i++) feetBefore[i] = feet[i].position;
                rootBefore = rootNow;
            }
            AstralSliceInputRig.Hold(key, false);
            planted.Sort();
            body.Sort();
            slide.AddRange(planted);
            speeds.AddRange(body);
            slideRows.Add(new Dictionary<string, object>
            {
                ["key"] = key.ToString(), ["bodyMedian"] = body[body.Count / 2], ["plantedSamples"] = planted.Count,
                ["bodyMean"] = body.Average(), ["planted6Frames"] = Stats(net6),
                ["planted6FramesNote"] = net6.Count > 0 ? "" : "bu yontemle olculemez: kesintisiz basis 7 ornekten kisa",
                ["airborneFrames"] = noContact, ["edgeFramesSkipped"] = edgeFrames, ["gaits"] = ToObjects(gaits),
                ["plantedMedian"] = Stats(planted)["median"], ["plantedP90"] = Stats(planted)["p90"], ["plantedP95"] = Stats(planted)["p95"]
            });
            foreach (object o in Frames(30)) yield return o;
        }
        var directions = new List<object>();
        row["groundSpeedByDirection"] = directions;
        foreach (Key[] keys in new[] { new[] { Key.D }, new[] { Key.A }, new[] { Key.W }, new[] { Key.S }, new[] { Key.D, Key.W }, new[] { Key.A, Key.S } })
        {
            player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
            foreach (object o in Frames(20)) yield return o;
            foreach (Key k in keys) AstralSliceInputRig.Hold(k, true);
            foreach (object o in Frames(45)) yield return o; // isinlanma ve hizlanma geride kalsin
            var game = new List<float>();
            var ground = new List<float>();
            Vector2 gameBefore = player.transform.position;
            Vector3 groundBefore = visual.transform.position;
            for (int f = 0; f < 24; f++) // 6'nin kati: ortalama fizik adimi sayisindan etkilenmez
            {
                foreach (object o in Frames(1)) yield return o;
                float dt = Mathf.Max(1e-4f, Time.deltaTime);
                game.Add(Vector2.Distance(player.transform.position, gameBefore) / dt);
                ground.Add(Vector3.Distance(visual.transform.position, groundBefore) / dt);
                gameBefore = player.transform.position;
                groundBefore = visual.transform.position;
            }
            foreach (Key k in keys) AstralSliceInputRig.Hold(k, false);
            game.Sort();
            ground.Sort();
            directions.Add(new Dictionary<string, object>
            {
                ["keys"] = string.Join("+", keys), ["tier"] = (int)TempoManager.Instance.CurrentTier,
                ["gameMean"] = game.Average(), ["groundMean"] = ground.Average(), ["gameMedian"] = game[game.Count / 2], ["groundMedian"] = ground[ground.Count / 2], ["groundMax"] = ground[ground.Count - 1]
            });
            foreach (object o in Frames(20)) yield return o;
        }
        var tierThree = new List<object>();
        row["heroFixedT3"] = tierThree;
        SliceState.lockedTier = 3;
        foreach (object o in WaitUntil(() => (int)TempoManager.Instance.CurrentTier == 3, 3f)) yield return o;
        foreach (Key[] keys in new[] { new[] { Key.D }, new[] { Key.W }, new[] { Key.D, Key.W } })
        {
            player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
            foreach (object o in Frames(30)) yield return o;
            foreach (Key k in keys) AstralSliceInputRig.Hold(k, true);
            foreach (object o in Frames(30)) yield return o; // isinlanma ve hizlanma geride kalsin
            var v = new List<float>();
            bool held = true;
            int dashes = dashesStarted;
            Vector3 groundAt = visual.transform.position;
            for (int f = 0; f < 24; f++)
            {
                foreach (object o in Frames(1)) yield return o;
                v.Add(Vector3.Distance(visual.transform.position, groundAt) / Mathf.Max(1e-4f, Time.deltaTime));
                groundAt = visual.transform.position;
                held &= (int)TempoManager.Instance.CurrentTier == 3;
            }
            foreach (Key k in keys) AstralSliceInputRig.Hold(k, false);
            Dictionary<string, object> stat = Stats(v);
            stat["keys"] = string.Join("+", keys);
            stat["mean"] = v.Average();
            stat["t3Held"] = held;
            stat["dash"] = dashesStarted > dashes;
            tierThree.Add(stat);
            Check("sabitT3Hiz_" + string.Join("", keys), held && dashesStarted == dashes && v[v.Count / 2] > 1f);
            foreach (object o in Frames(20)) yield return o;
        }
        SliceState.lockedTier = -1;
        // Dash: basistan sonraki yarim saniyede gorunen en buyuk zemin hizi (yatay ve dikey).
        foreach (Key k in new[] { Key.D, Key.W })
        {
            player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
            foreach (object o in Frames(40)) yield return o;
            AstralSliceInputRig.Hold(k, true);
            AstralSliceInputRig.PointAtGameplay((Vector2)player.transform.position + (k == Key.D ? Vector2.right : Vector2.up) * 3f);
            AstralSliceInputRig.Tap(Key.LeftShift);
            int dashesBefore = dashesStarted;
            float peak = 0f;
            Vector3 at = visual.transform.position;
            for (int f = 0; f < 30; f++)
            {
                foreach (object o in Frames(1)) yield return o;
                peak = Mathf.Max(peak, Vector3.Distance(visual.transform.position, at) / Mathf.Max(1e-4f, Time.deltaTime));
                at = visual.transform.position;
            }
            AstralSliceInputRig.Hold(k, false);
            directions.Add(new Dictionary<string, object> { ["keys"] = "Dash " + k, ["started"] = dashesStarted > dashesBefore, ["groundMax"] = peak });
            foreach (object o in Frames(60)) yield return o;
        }
        player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);

        slide.Sort();
        speeds.Sort();
        row["footSlide"] = new Dictionary<string, object>
        {
            ["method"] = "dunya uzayi; basan ayak ve kareler baskin adim klibinin manifest contacts alanindan; ayak bilegi kemigi (topuk-burun yuvarlanmasi dahil)",
            ["strideSpeed"] = Hidden<float>(clips, "stanceStride"), ["gaitPhaseRate"] = Hidden<float>(clips, "gaitPhaseRate"),
            ["note"] = "stanceRunRate sprint klibi varken oynatma hizi DEGILDIR",
            ["plantedSamples"] = slide.Count,
            ["plantedFootSpeedMedian"] = Stats(slide)["median"],
            ["plantedFootSpeedP90"] = Stats(slide)["p90"], ["plantedFootSpeedP95"] = Stats(slide)["p95"],
            ["bodySpeedMedian"] = speeds.Count > 0 ? speeds[speeds.Count / 2] : -1f
        };
        Check("ayakKaymasiOlculdu", slide.Count >= 10 && speeds.Count > 0 && speeds[speeds.Count / 2] > 1f);

        // Cift bicak: her elin izi ayri ayri ilerliyor mu (lead 'off' klipler dahil).
        AstralVfxDirector director = UnityEngine.Object.FindAnyObjectByType<AstralVfxDirector>();
        int dual = Array.FindIndex(root.weapons, w => w.weaponType == WeaponType.DualBlades);
        Check("ciftBicakVeYonetmen", director != null && dual >= 0);
        if (director != null && dual >= 0)
        {
            root.SetWeapon(dual);
            foreach (object o in Frames(60)) yield return o;
            HeroWeaponSocket socket = player.GetComponentInChildren<HeroWeaponSocket>(true);
            var hands = new List<object>();
            row["dualTrails"] = hands;
            for (int step = 0; step < 4; step++)
            {
                AstralSliceInputRig.PointAtGameplay((Vector2)player.transform.position + Vector2.right * 2f);
                AstralSliceInputRig.ClickLeft();
                int[] emitted = new int[2];
                float[] travel = new float[2];
                string clip = "";
                var tips = new Vector3[2];
                for (int f = 0; f < 26; f++)
                {
                    for (int h = 0; h < 2 && h < socket.ActiveVisuals.Count; h++) tips[h] = socket.ActiveVisuals[h].bladeTip.position;
                    foreach (object o in Frames(1)) yield return o;
                    string now = Path.GetFileNameWithoutExtension(PlayingClip(clips, out bool action));
                    if (action) clip = now;
                    for (int h = 0; h < 2 && h < socket.ActiveVisuals.Count; h++)
                    {
                        if (director.Trail(h).VertexCount > 0) emitted[h]++;
                        travel[h] += Vector3.Distance(tips[h], socket.ActiveVisuals[h].bladeTip.position);
                    }
                }
                hands.Add(new Dictionary<string, object>
                {
                    ["step"] = step, ["clip"] = clip, ["mainTrailFrames"] = emitted[0], ["offTrailFrames"] = emitted[1],
                    ["mainTipTravelM"] = travel[0], ["offTipTravelM"] = travel[1]
                });
            }
            Check("solElIziCikiyor", hands.Cast<Dictionary<string, object>>().Any(h => (int)h["offTrailFrames"] > 0));
            root.SetWeapon(0);
            foreach (object o in Frames(60)) yield return o;
        }
    }

    /// <summary>
    /// Clash gorselinin mesafe olcumu. Oyunun gercek Clash'i degildir: uc SUNUM isleyicisi (kahraman ve dusman surucusu ile
    /// SliceClashSpacing) secilen bantla dogrudan cagrilir, hicbir savas sonucu uretilmez. Iki karakter her kare verilen
    /// mesafeye konur. Bosluk: dusman kilicinin cizilen agi ile kahramanin bicak dogru parcasi arasindaki en kucuk uzaklik.
    /// </summary>
    private static IEnumerable ClashChecks(SliceRoot root)
    {
        var rows = new List<object>();
        report["clashSpacing"] = rows;
        var clashDetached = new Dictionary<string, object>();
        report["clashDetachedFrames"] = clashDetached; // bos: hic ayrik kare yok
        EnemyBase duelist = Living().FirstOrDefault(e => e.GetType().Name == "EnemyDuelist");
        HeroAnimatorDriver heroDriver = player.GetComponentInChildren<HeroAnimatorDriver>(true);
        EnemyAnimatorDriver enemyDriver = duelist != null ? duelist.GetComponentInChildren<EnemyAnimatorDriver>(true) : null;
        HeroWeaponSocket socket = player.GetComponentInChildren<HeroWeaponSocket>(true);
        SkinnedMeshRenderer blade = duelist != null
            ? duelist.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "Duel_Sword" && r.enabled) : null;
        bool ready = root.clashSpacing != null && heroDriver != null && enemyDriver != null && blade != null && socket != null;
        Check("clashOlcumuHazir", ready);
        if (!ready) yield break;
        ClashOutcome even = ClashChoreography.Resolve(player.gameObject, duelist, ClashBand.Even);
        Check("clashKuraliSecildi", even.source == "dilim: Sword x Duelist" && even.playerReaction == ClashReaction.Bind && even.enemyReaction == ClashReaction.Bind);

        var heroClash = typeof(HeroAnimatorDriver).GetMethod("HandleClash", Private);
        var enemyClash = typeof(EnemyAnimatorDriver).GetMethod("HandleClash", Private);
        CombatAnimationPlayer heroClips = player.GetComponentInChildren<CombatAnimationPlayer>(true);
        CombatAnimationPlayer enemyClips = duelist.GetComponentInChildren<CombatAnimationPlayer>(true);
        Vector3 heroKeep = player.transform.position;
        var baked = new Mesh();
        // Gercek Clash'te iki taraf birbirine saldirir. Testte bakis sabitlenir (yalniz gorsel) ve sonunda geri verilir.
        Iso3DVisual heroVisual = player.GetComponentInChildren<Iso3DVisual>(true), enemyVisual = duelist.GetComponentInChildren<Iso3DVisual>(true);
        IsoFacingController heroFacing = heroVisual.facing, enemyFacing = enemyVisual.facing;
        heroVisual.facing = enemyVisual.facing = null;
        bool allFacing = true, allMeet = true;
        Transform enemyHand = blade.bones.First(b => b.name == "mixamorig:RightHand");
        var others = Living().Where(e => e != duelist).ToDictionary(e => e, e => e.transform.position);
        bool moved = false;

        var clashCases = new List<(ClashBand band, float distance, bool spacing, int repeat)>();
        foreach (ClashBand b in new[] { ClashBand.Even, ClashBand.Overwhelm, ClashBand.Crushed })
        foreach (float d in new[] { 1.3f, 1.9f, 2.5f })
        foreach (bool s in new[] { false, true })
            clashCases.Add((b, d, s, 0));
        for (int r = 1; r <= 10; r++) clashCases.Add((ClashBand.Overwhelm, 1.3f, true, r)); // "hic oynamayan klip" orani
        foreach ((ClashBand band, float distance, bool spacing, int repeat) in clashCases)
        {
            int attempt = 0;
            var interrupted = new List<object>(); // dusmanin KENDI yeni saldirisinin kestigi denemeler (hepsi yazilir)
            clashRetry:
            attempt++;
            float measuredFrom = Time.time;
            root.clashSpacing.enabled = spacing;
            Vector3 heroAt = new Vector3(HomePoint.x - distance * 0.5f, HomePoint.y, heroKeep.z);
            Vector3 enemyAt = new Vector3(HomePoint.x + distance * 0.5f, HomePoint.y, duelist.transform.position.z);
            void Pin()
            {
                player.GetComponent<PlayerController>().IsInvulnerable = true; // yalniz sunum olculur: gercek vurus girmesin
                player.transform.position = heroAt;
                duelist.transform.position = enemyAt;
                foreach (EnemyBase e in others.Keys) if (e != null) e.transform.position = new Vector3(-13f, 3f, e.transform.position.z);
                AstralSliceInputRig.PointAtGameplay(enemyAt);
                // Karsilikli bakis artik SliceClashSpacing'in yon kilidinden gelir: ters yonden baslatilir ki kilit gercekten sinansin.
                Face(heroVisual, Vector2.left);
                Face(enemyVisual, Vector2.right);
            }
            for (int f = 0; f < 45; f++) { Pin(); foreach (object o in Frames(1)) yield return o; }
            Vector2 point = (heroAt + enemyAt) * 0.5f;
            var args = new object[] { player.gameObject, duelist, point, band };
            heroClash.Invoke(heroDriver, args);
            enemyClash.Invoke(enemyDriver, args);
            if (spacing) root.clashSpacing.HandleClash(player.gameObject, duelist, point, band);
            // Tani: ayni cagrida kapi, set, secilen tepki ve oynatma istegi (klip sonradan kesilirse ayrica gorulur).
            ClashOutcome resolved = ClashChoreography.Resolve(player.gameObject, duelist, band);
            var enemySet = (CombatAnimationSetSO)typeof(EnemyAnimatorDriver).GetMethod("CurrentSet", Private).Invoke(enemyDriver, null);
            ReactionAnimationEntry enemyEntry = enemySet != null ? enemySet.FindReaction(resolved.enemyReaction) : null;
            string askedClip = Path.GetFileNameWithoutExtension(PlayingClip(enemyClips, out bool askedAction));
            var clashDiag = new Dictionary<string, object>
            {
                ["gate"] = AstralSlice.Active, ["stanceLayer"] = HeroAnimatorDriver.StanceLayerActive, ["enemySet"] = enemySet != null ? enemySet.name : "yok",
                ["source"] = resolved.source, ["enemyReaction"] = resolved.enemyReaction.ToString(),
                ["setClip"] = enemyEntry != null && enemyEntry.clip != null ? enemyEntry.clip.name : "yok",
                ["handledThisFrame"] = Hidden<int>(enemyDriver, "clashFrame") == Time.frameCount,
                ["playingRightAfter"] = askedAction ? askedClip : "-",
                ["brain"] = duelist is EnemyBrain duelBrain ? duelBrain.BrainState.ToString() : "yok", ["dying"] = duelist.IsDying,
                ["ordinaryCount"] = root.clashSpacing.OrdinaryCount
            };

            var bursts = new SortedDictionary<string, int>();
            int hurtBefore = AstralVfxDirector.Instance != null ? AstralVfxDirector.Instance.HurtCount : -1;
            facts.TryGetValue("DamageTaken", out int damageBefore);
            facts.TryGetValue("HeavyDamageTaken", out int heavyBefore);
            float segment = float.MaxValue, facing = 1f, gap = float.MaxValue, visualMin = float.MaxValue, visualMax = 0f;
            int heroFrames = 0, enemyFrames = 0, contactFrame = -1;
            string heroClip = "", enemyClip = "", replacedBy = "";
            bool ownAttack = false;
            EnemyBrainState brainWas = duelist is EnemyBrain startState ? startState.BrainState : EnemyBrainState.Observe;
            for (int f = 0; f < 30; f++)
            {
                Pin();
                foreach (object o in Frames(1)) yield return o;
                EnemyBrainState brainNow = duelist is EnemyBrain nowState ? nowState.BrainState : EnemyBrainState.Observe;
                if (brainNow == EnemyBrainState.Prepare && brainWas != EnemyBrainState.Prepare) ownAttack = true;
                brainWas = brainNow;
                foreach (FeelBurst burst in UnityEngine.Object.FindObjectsByType<FeelBurst>(FindObjectsInactive.Exclude)) Count(bursts, burst.name);
                string h = Path.GetFileNameWithoutExtension(PlayingClip(heroClips, out bool heroAction));
                string e = Path.GetFileNameWithoutExtension(PlayingClip(enemyClips, out bool enemyAction));
                if (heroAction && h.Contains("Clash")) { heroFrames++; heroClip = h; }
                if (enemyAction && e.Contains("Clash")) { enemyFrames++; enemyClip = e; }
                else if (replacedBy.Length == 0)
                    replacedBy = "kare " + f + ": " + (enemyAction ? e : "klip yok") + ", beyin " + brainNow;
                // Editor dongusu LateUpdate'ten sonra calisir: ScaleGuard'in ayirdigi karede gorsel dusmanin altinda BULUNAMAZ.
                if (duelist.GetComponentInChildren<Iso3DVisual>(true) == null) clashDetached[band + " " + distance + " " + spacing] = (clashDetached.TryGetValue(band + " " + distance + " " + spacing, out object seen) ? (int)seen : 0) + 1;
                float between = Vector3.Distance(heroVisual.transform.position, enemyVisual.transform.position);
                if (f >= 6) // kilit araliginin basi (0,1 sn)
                {
                    Vector3 toEnemy = (enemyVisual.transform.position - heroVisual.transform.position).normalized;
                    facing = Mathf.Min(facing, Mathf.Min(Vector3.Dot(heroVisual.transform.forward, toEnemy), Vector3.Dot(enemyVisual.transform.forward, -toEnemy)));
                    visualMin = Mathf.Min(visualMin, between);
                    visualMax = Mathf.Max(visualMax, between);
                    // Dusman bicagi: elden agin en uzak kosesine (uc). Kose-bicak mesafesi ayrica tutulur (kabaca yuzey).
                    blade.BakeMesh(baked, true);
                    Matrix4x4 toWorld = blade.transform.localToWorldMatrix; // useScale: true -> koseler nesnenin olcekli yerelinde
                    WeaponVisual weapon = socket.ActiveVisuals[0];
                    Vector3 a = weapon.bladeBase.position, ab = weapon.bladeTip.position - a;
                    Vector3 enemyTip = enemyHand.position;
                    foreach (Vector3 v in baked.vertices)
                    {
                        Vector3 q = toWorld.MultiplyPoint3x4(v);
                        if ((q - enemyHand.position).sqrMagnitude > (enemyTip - enemyHand.position).sqrMagnitude) enemyTip = q;
                    }
                    segment = Mathf.Min(segment, SegmentDistance(weapon.bladeBase.position, weapon.bladeTip.position, enemyHand.position, enemyTip));
                    foreach (Vector3 v in baked.vertices)
                    {
                        Vector3 p = toWorld.MultiplyPoint3x4(v);
                        float d = Vector3.Distance(p, a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude)));
                        if (d < gap) { gap = d; contactFrame = f; }
                    }
                }
                // Gorsel kayma oynanis konumuna sizmamali (sabitledigimiz yer disina cikmamali).
                if (Vector2.Distance(player.transform.position, heroAt) > 0.25f) moved = true;
                if (f == 15 && repeat == 0 && HasArg("-tbSliceShots")) CloseUpAt($"clash_{band}_{distance * 100f:000}_{(spacing ? "kaydirmali" : "ham")}", (heroVisual.transform.position + enemyVisual.transform.position) * 0.5f, 720, 11f);
            }
            bool hurt = lastHurtAt >= measuredFrom;
            if (hurt && attempt < 3)
            {
                foreach (object o in Frames(30)) yield return o;
                goto clashRetry;
            }
            // Yalniz klip BASLADIKTAN sonra kendi saldirisi kestiyse yinelenir. Hic baslamayan klip (0 kare) gizlenmez.
            if (ownAttack && enemyFrames > 0 && enemyFrames < 30 && interrupted.Count < 4)
            {
                interrupted.Add("deneme " + attempt + ", " + enemyFrames + " kare, " + replacedBy);
                foreach (object o in Frames(30)) yield return o;
                goto clashRetry;
            }
            if (hurt) notes.Add("Clash olcumu hasarli kaldi: " + band + " " + distance);
            if (spacing && facing < 0.9f) allFacing = false; // kaydirmasiz satirlar kilitsiz karsilastirmadir
            if (spacing && segment > 0.06f) allMeet = false;
            rows.Add(new Dictionary<string, object>
            {
                ["feelBursts"] = ToObjects(bursts),
                ["astralHurtCountDelta"] = hurtBefore < 0 ? -1 : AstralVfxDirector.Instance.HurtCount - hurtBefore,
                ["damageFactsDelta"] = facts.GetValueOrDefault("DamageTaken") + facts.GetValueOrDefault("HeavyDamageTaken") - damageBefore - heavyBefore,
                ["attempts"] = attempt, ["hurt"] = hurt, ["minFacingDot"] = facing, ["bladeGapValid"] = facing >= 0.9f, ["band"] = band.ToString(), ["gameDistance"] = distance, ["spacing"] = spacing, ["visualMin"] = visualMin, ["visualMax"] = visualMax,
                ["segmentGapM"] = segment, ["minBladeGapM"] = gap, ["gapFrame"] = contactFrame, ["heroClip"] = heroClip, ["enemyClip"] = enemyClip,
                ["diag"] = clashDiag, ["brainAfter"] = duelist is EnemyBrain brainAfter ? brainAfter.BrainState.ToString() : "yok",
                ["heroClashFrames"] = heroFrames, ["enemyClashFrames"] = enemyFrames,
                ["replacedBy"] = replacedBy, ["interruptedByOwnAttack"] = interrupted, ["repeat"] = repeat
            });
        }
        player.GetComponent<PlayerController>().IsInvulnerable = false;
        heroVisual.facing = heroFacing;
        enemyVisual.facing = enemyFacing;
        var repeats = rows.Cast<Dictionary<string, object>>().Where(r => (int)r["repeat"] > 0).ToList();
        report["clashRepeatOverwhelm13"] = new Dictionary<string, object>
        {
            ["repeats"] = repeats.Count, ["neverPlayed"] = repeats.Count(r => (int)r["enemyClashFrames"] == 0),
            ["full30"] = repeats.Count(r => (int)r["enemyClashFrames"] == 30)
        };
        Check("clashKarsilikliBakis", allFacing);
        Check("clashBicaklar6cm", allMeet);
        root.clashSpacing.enabled = true;
        UnityEngine.Object.DestroyImmediate(baked);
        foreach (KeyValuePair<EnemyBase, Vector3> pair in others) if (pair.Key != null) pair.Key.transform.position = pair.Value;
        player.transform.position = heroKeep;
        Check("clashCiftiOynadi", rows.Cast<Dictionary<string, object>>().All(r => (int)r["heroClashFrames"] > 0 && (int)r["enemyClashFrames"] > 0));
        Check("clashGorselMesafe190", rows.Cast<Dictionary<string, object>>().Where(r => (bool)r["spacing"])
            .All(r => Mathf.Abs((float)r["visualMin"] - 1.9f) < 0.12f));
        Check("clashOynanisKonumuDegismedi", !moved);
    }

    /// <summary>Iki dogru parcasinin en kucuk uzakligi.</summary>
    private static float SegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
    {
        Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
        float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
        if (a < 1e-8f || e < 1e-8f) return float.MaxValue;
        float c = Vector3.Dot(d1, r), b = Vector3.Dot(d1, d2), denominator = a * e - b * b;
        float s = denominator > 1e-8f ? Mathf.Clamp01((b * f - c * e) / denominator) : 0f;
        float t = (b * s + f) / e;
        if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
        else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
        return Vector3.Distance(p1 + d1 * s, p2 + d2 * t);
    }

    private static void Face(Iso3DVisual visual, Vector2 direction) =>
        typeof(Iso3DVisual).GetField("currentYaw", Private).SetValue(visual, Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg + visual.yawOffset);

    private static Vector3 PositionOf(Component c) => c.GetComponentInChildren<Iso3DVisual>(true).transform.position;

    // ------------------------------------------------------------------ dusman govdeleri

    private static void DressChecks(SliceRoot root, List<EnemyBase> spawned, Dictionary<string, object> row, int phase)
    {
        var dressed = new SortedDictionary<string, int>();
        var measures = new List<object>();
        bool bound = true, hidden = true, shade = true, limbs = true, scale = true, glowing = true;
        int shadedCount = 0;
        foreach (EnemyBase e in spawned)
        {
            if (e == null || e.IsDying) continue;
            string type = e.GetType().Name.Replace("Enemy", "");
            CharacterVisualCatalogSO.Entry entry = root.characters != null ? root.characters.Enemy(type) : null;
            AstralCharacterVisual visual = e.GetComponentInChildren<AstralCharacterVisual>(true);
            bool shown = visual != null && visual.Shown;
            Count(dressed, type + (shown ? " yeni" : " eski"));
            if (entry == null || !shown) { bound = false; continue; } // dilimdeki dort turun hepsinin manifesti var
            visual.Describe(out string visible, out int legacyVisible);
            if (visible.Length == 0 || legacyVisible > 0) hidden = false;
            if (!visual.ShadeMatchesLegacy(out bool shaded)) shade = false;
            if (shaded) shadedCount++;
            if (!visual.MeasureFollow(out float degrees, out float ownFoot, out float liveFoot, out float worldScale)) { bound = false; continue; }
            if (degrees > 1f) limbs = false;
            if (Mathf.Abs(worldScale - entry.unityScale) > 0.005f) scale = false;
            // Kademe isimasi manifest degeriyle ayni mi (golgede de blok yazilir).
            int glowSlots = visual.GlowState(out float glow);
            int tempoTier = TempoManager.Instance != null ? Mathf.Clamp((int)TempoManager.Instance.CurrentTier, 0, 3) : 0;
            if (glowSlots == 0 || Mathf.Abs(glow - entry.glows[0].strength[tempoTier]) > 0.01f) glowing = false;
            measures.Add(new Dictionary<string, object>
            {
                ["soleM"] = SoleHeight(visual), ["handDeg"] = HandDifference(visual), ["type"] = type, ["limbDeg"] = degrees, ["ownFootM"] = ownFoot, ["liveFootM"] = liveFoot, ["worldScale"] = worldScale
            });
        }
        row["dressed"] = ToObjects(dressed);
        row["dressMeasures"] = measures;
        row["shadedAtCheck"] = shadedCount; // 0 ise golge denetimi yalniz "golge yok" durumunu gordu
        string prefix = "dalga" + (phase + 1);
        Check(prefix + "DusmanlarYeniGovdede", bound);
        Check(prefix + "EskiGovdeGizli", hidden);
        Check(prefix + "GolgeYeniGovdede", shade);
        Check(prefix + "UzuvlarCanliIskeletle", limbs);
        Check(prefix + "OlcekBirKez", scale);
        Check(prefix + "GozIsigiKademeyle", glowing);
    }

    /// <summary>Yeni govdenin cizilen en alcak noktasi (silah, pelerin ve etek haric), ayak duzlemine gore metre. - gomulu, + yuzuyor.</summary>
    private static float SoleHeight(AstralCharacterVisual visual)
    {
        Vector3 up = Iso3DSettings.Tilt * Vector3.up;
        BakedSpan(visual.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.enabled && (r.name == "Body" || r.name == "Armor")),
            out float low, out float high);
        return high > low ? low - Vector3.Dot(visual.transform.position, up) : -99f;
    }

    /// <summary>El -> orta parmak yonunun canli iskeletten sapmasi (derece, iki elin buyugu); olculemezse -1.</summary>
    private static float HandDifference(AstralCharacterVisual visual)
    {
        Transform[] all = visual.GetComponentsInChildren<Transform>(true);
        Transform own = all.FirstOrDefault(t => t.name == "AstralBody");
        if (own == null) return -1f;
        float worst = -1f;
        foreach (string side in new[] { "Left", "Right" })
        {
            string a = "mixamorig:" + side + "Hand", b = a + "Middle1";
            Transform ownA = all.FirstOrDefault(t => t.name == a && t.IsChildOf(own)), ownB = all.FirstOrDefault(t => t.name == b && t.IsChildOf(own));
            Transform liveA = all.FirstOrDefault(t => t.name == a && !t.IsChildOf(own)), liveB = all.FirstOrDefault(t => t.name == b && !t.IsChildOf(own));
            if (ownA == null || ownB == null || liveA == null || liveB == null) continue;
            worst = Mathf.Max(worst, Vector3.Angle(ownB.position - ownA.position, liveB.position - liveA.position));
        }
        return worst;
    }

    private static float VerticalSize(IEnumerable<Renderer> renderers)
    {
        float low = float.MaxValue, high = float.MinValue;
        foreach (Renderer r in renderers)
        {
            MeshFilter f = r.GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null) continue;
            foreach (Vector3 v in f.sharedMesh.vertices)
            {
                float h = Vector3.Dot(r.transform.TransformPoint(v), Iso3DSettings.Tilt * Vector3.up);
                low = Mathf.Min(low, h);
                high = Mathf.Max(high, h);
            }
        }
        return high > low ? high - low : 0f;
    }

    /// <summary>
    /// Cizilen govdenin boyu: BakeMesh(useScale) + localToWorldMatrix. DeathSlice de BakeMesh kullandigi icin tek basina
    /// bagimsiz kanit degildir; olcek ayrica bas kemigiyle denetlenir (HeadMargin).
    /// </summary>
    /// <summary>Govde agi tepesinin bas kemigine uzakligi (m). Olcek iki kez ya da hic uygulanmazsa bu pay bozulur; olculemezse -1.</summary>
    private static float HeadMargin(EnemyBase enemy)
    {
        AstralCharacterVisual visual = enemy.GetComponentInChildren<AstralCharacterVisual>(true);
        if (visual == null) return -1f;
        Transform body = visual.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "AstralBody");
        Transform head = body != null ? body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "mixamorig:Head") : null;
        if (head == null) return -1f;
        BakedSpan(body.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.enabled && (r.name == "Body" || r.name.EndsWith("_Helmet")
            || r.name.EndsWith("_Mask"))), out float low, out float high);
        return high > low ? high - Vector3.Dot(head.position, Iso3DSettings.Tilt * Vector3.up) : -1f;
    }

    private static float BakedHeight(IEnumerable<Renderer> renderers)
    {
        BakedSpan(renderers, out float low, out float high);
        return high > low ? high - low : 0f;
    }

    private static void BakedSpan(IEnumerable<Renderer> renderers, out float low, out float high)
    {
        Vector3 up = Iso3DSettings.Tilt * Vector3.up;
        low = float.MaxValue;
        high = float.MinValue;
        foreach (SkinnedMeshRenderer r in renderers.OfType<SkinnedMeshRenderer>())
        {
            if (r.sharedMesh == null) continue;
            var baked = new Mesh();
            r.BakeMesh(baked, true);
            Matrix4x4 toWorld = r.transform.localToWorldMatrix;
            foreach (Vector3 v in baked.vertices)
            {
                float h = Vector3.Dot(toWorld.MultiplyPoint3x4(v), up);
                low = Mathf.Min(low, h);
                high = Mathf.Max(high, h);
            }
            UnityEngine.Object.DestroyImmediate(baked);
        }
    }

    /// <summary>2D yakalama katmaninda, noktanin yakinindaki acik cizimler (beyaz lekenin kaynagi icin; denetim degil).</summary>
    private static List<object> Nearby2D(Vector3 foot)
    {
        var found = new List<object>();
        foreach (Renderer r in Resources.FindObjectsOfTypeAll<Renderer>())
        {
            if (!r.gameObject.scene.IsValid() || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (r.gameObject.layer == Iso3DLayer.Index || r.gameObject.layer == Iso3DBackgroundCamera.LayerIndex) continue;
            if (Vector2.Distance(r.bounds.center, foot) > 3f) continue;
            string path = r.name;
            for (Transform t = r.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
            string color = r is SpriteRenderer s ? s.color.ToString("F2") : r is LineRenderer l ? "cizgi " + l.startColor.ToString("F2") : r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Color")
                ? r.sharedMaterial.color.ToString("F2") : "-";
            found.Add(r.GetType().Name + " | " + path + " | " + color + " | boy " + r.bounds.size.ToString("F2") + " | sira "
                + r.sortingLayerName + ":" + r.sortingOrder);
            if (found.Count >= 24) break;
        }
        return found;
    }

    private static IEnumerable EliteChecks(SliceRoot root)
    {
        var row = new Dictionary<string, object>();
        report["elite"] = row;
        List<EnemyBase> tested = Living().Where(e =>
        {
            CharacterVisualCatalogSO.Entry entry = root.characters.Enemy(e.GetType().Name.Replace("Enemy", ""));
            return entry != null && entry.eliteModules.Count > 0;
        }).ToList();
        row["status"] = tested.Count == 0 ? "denenmedi: elit modulu iceren manifest yok" : tested.Count + " dusman";
        if (tested.Count == 0) yield break;
        var before = tested.ToDictionary(e => e, e => (e.CurrentHealth, e.MaxHealth));
        for (int pass = 0; pass < 3; pass++)
        {
            SliceState.eliteLook = pass == 1;
            foreach (object o in Frames(10)) yield return o;
            bool ok = true;
            foreach (EnemyBase e in tested)
            {
                if (e == null || e.IsDying) continue;
                CharacterVisualCatalogSO.Entry entry = root.characters.Enemy(e.GetType().Name.Replace("Enemy", ""));
                int visible = e.GetComponentInChildren<AstralCharacterVisual>(true).EliteState(out float scale, out int spins);
                float expected = entry.unityScale * (pass == 1 ? entry.eliteScale : 1f);
                if (visible != (pass == 1 ? entry.eliteModules.Count : 0) || Mathf.Abs(scale - expected) > 0.005f || spins == 0) ok = false;
                if (!Mathf.Approximately(e.MaxHealth, before[e].MaxHealth)) ok = false;
            }
            Check(pass == 0 ? "elitVarsayilanKapali" : pass == 1 ? "elitAcik" : "elitGeriKapandi", ok);
            if (pass == 1 && HasArg("-tbSliceShots"))
                foreach (EnemyBase e in tested.Where(x => x != null && !x.IsDying).GroupBy(x => x.GetType().Name).Select(g => g.First()))
                    CloseUpAt("elit_" + e.GetType().Name.Replace("Enemy", ""), e.GetComponentInChildren<Iso3DVisual>(true).transform.position, 1080);
        }
        SliceState.eliteLook = false;
    }

    /// <summary>Yalniz beklenen olcekten sapan dusmanlar: oyun nesnesi, 3D kok ve govde olcegi birlikte (kaynagi ayirmak icin).</summary>
    private static void ScaleSnapshot(SliceRoot root, List<EnemyBase> list, string when, List<object> into)
    {
        foreach (EnemyBase e in list)
        {
            if (e == null || e.IsDying) continue;
            CharacterVisualCatalogSO.Entry entry = root.characters.Enemy(e.GetType().Name.Replace("Enemy", ""));
            AstralCharacterVisual visual = e.GetComponentInChildren<AstralCharacterVisual>(true);
            if (entry == null || visual == null || !visual.Shown
                || !visual.MeasureFollow(out _, out float ownFoot, out float liveFoot, out float worldScale)) continue;
            if (Mathf.Abs(worldScale - entry.unityScale) <= 0.005f) continue;
            Iso3DVisual iso = e.GetComponentInChildren<Iso3DVisual>(true);
            into.Add(new Dictionary<string, object>
            {
                ["when"] = when, ["frame"] = Time.frameCount, ["timeScale"] = Time.timeScale, ["id"] = e.name + "#" + spawnedIndex(e),
                ["worldScale"] = worldScale, ["expected"] = entry.unityScale, ["ownFootM"] = ownFoot, ["liveFootM"] = liveFoot,
                ["enemyLossy"] = e.transform.lossyScale.ToString("F3"), ["isoEnabled"] = iso != null && iso.isActiveAndEnabled,
                ["isoLocal"] = iso != null ? iso.transform.localScale.ToString("F3") : "yok",
                ["isoLossy"] = iso != null ? iso.transform.lossyScale.ToString("F3") : "yok",
                ["tier"] = TempoManager.Instance != null ? (int)TempoManager.Instance.CurrentTier : -1, ["elite"] = e.IsElite
            });
        }

        int spawnedIndex(EnemyBase e) => list.IndexOf(e);
    }

    private static void EnemyCloseUps(List<EnemyBase> spawned)
    {
        foreach (EnemyBase e in spawned.Where(x => x != null && !x.IsDying).GroupBy(x => x.GetType().Name).Select(g => g.First()))
        {
            Iso3DVisual visual = e.GetComponentInChildren<Iso3DVisual>(true);
            if (visual != null) CloseUpAt("dusman_" + e.GetType().Name.Replace("Enemy", ""), visual.transform.position, 1080);
        }
    }

    /// <summary>
    /// Her turden bir dusman gercek TakeDamage ile oldurulur: kesik parca sayisi gorunen govde renderer'i sayisinin iki kati
    /// mi (eksik ya da cift parca yok) ve kareler. Efekt olceksiz gercek zamanla calisir; kare adi gecen ms'yi tasir.
    /// </summary>
    private static Color EdgeColor() => (Color)typeof(GameFeelDirector).GetField("edgeColor", Private).GetValue(GameFeelDirector.Instance);

    private static void ClearEdge()
    {
        typeof(GameFeelDirector).GetField("edgeAlpha", Private).SetValue(GameFeelDirector.Instance, 0f);
        typeof(GameFeelDirector).GetField("edgeColor", Private).SetValue(GameFeelDirector.Instance, Color.clear);
    }

    private static float HurtAlpha(GameFeelSO feel, bool modern, float lost)
    {
        float s = Mathf.InverseLerp(0.03f, 0.3f, lost);
        return modern ? Mathf.Lerp(0.16f, 0.30f, s) : Mathf.Lerp(feel.hurtFlashMin, feel.hurtFlashMax, s);
    }

    /// <summary>
    /// Hasar ve kademe dususu flaslarinin sirasi. Aralik tam olsun diye GameFeelDirector'in iki isleyicisi DOGRUDAN cagrilir
    /// (gercek can ve kademe degismez; gercek hasar ayri sinanir). Olaylar arasinda flas kendi hizinda soner.
    /// Denetlenen: ayni karede iki sirada da hasar kazanir (dilim), carpan 0 iken flas hic yok. Aralikli satirlar yalniz rapor.
    /// </summary>
    private static IEnumerable FlashOrder(GameFeelSO feel, bool modern, Dictionary<string, object> row)
    {
        var rows = new List<object>();
        row["flashOrder_" + (modern ? "dilim" : "eski")] = rows;
        GameFeelDirector director = GameFeelDirector.Instance;
        Type type = typeof(GameFeelDirector);
        var health = type.GetMethod("HandleHealthChanged", Private);
        var tierEvent = type.GetMethod("HandleTierChanged", Private);
        var lastHealthField = type.GetField("lastHealth", Private);
        var lastTierField = type.GetField("lastTier", Private);
        var lastHurtField = type.GetField("lastHurtTime", Private);
        var edgeAlphaField = type.GetField("edgeAlpha", Private);
        Check("flasSirasiAlanlari:" + (modern ? "dilim" : "eski"), director != null && health != null && tierEvent != null
            && lastHealthField != null && lastTierField != null && lastHurtField != null && edgeAlphaField != null);
        if (director == null || health == null || tierEvent == null) yield break;
        object healthWas = lastHealthField.GetValue(director), tierWas = lastTierField.GetValue(director), hurtWas = lastHurtField.GetValue(director);
        float multiplierWas = feel.flashMultiplier;
        bool sameFrameHurtWins = true, zeroSilent = true, valuesRight = true;
        int contaminated = 0;
        PlayerController guarded = player.GetComponent<PlayerController>();
        try
        {
            foreach (float multiplier in new[] { 1f, 0.5f, 0f })
            foreach (float loss in new[] { 0.03f, 0.3f })
            foreach (bool hurtFirst in new[] { true, false })
            foreach (int gapMs in new[] { 0, 50, 100, 200, 300 })
            {
                feel.flashMultiplier = multiplier;
                float effective = GameFeel.FlashMultiplier; // kullanici ayari da carpandir
                ClearEdge();
                foreach (object o in Frames(1)) yield return o;
                ClearEdge();
                float max = 100f;
                void Hurt()
                {
                    lastHealthField.SetValue(director, max);
                    health.Invoke(director, new object[] { max * (1f - loss), max });
                }
                void Drop()
                {
                    // Gri flas yalniz son 0,3 sn'de hasar varsa calisir: ters sirada kisa sure onceki bir hasar varsayilir.
                    if (!hurtFirst) lastHurtField.SetValue(director, Time.unscaledTime - 0.1f);
                    lastTierField.SetValue(director, TempoManager.TempoTier.T2);
                    tierEvent.Invoke(director, new object[] { TempoManager.TempoTier.T1 });
                }
                if (hurtFirst) Hurt(); else Drop();
                float firstAlpha = (float)edgeAlphaField.GetValue(director);
                double began = Time.unscaledTimeAsDouble;
                int frames = 0;
                while (gapMs > 0 && (Time.unscaledTimeAsDouble - began) * 1000.0 < gapMs && frames++ < 600)
                {
                    guarded.IsInvulnerable = true;
                    foreach (object o in Frames(1)) yield return o;
                }
                bool dirty = (float)edgeAlphaField.GetValue(director) > firstAlpha + 0.001f;
                if (dirty) contaminated++;
                float beforeSecond = (float)edgeAlphaField.GetValue(director);
                float realGap = (float)((Time.unscaledTimeAsDouble - began) * 1000.0);
                if (hurtFirst) Drop(); else Hurt();
                float alpha = (float)edgeAlphaField.GetValue(director);
                Color color = EdgeColor();
                string winner = alpha <= 0.0001f ? "yok" : Same(color, feel.hurtColor) ? "hasar" : Same(color, feel.tierDownColor) ? "gri" : "baska";
                float expectedFirst = Mathf.Clamp01((hurtFirst ? HurtAlpha(feel, modern, loss) : modern ? 0.12f : feel.tierDownFlash) * effective);
                if (effective <= 0f) { if (alpha > 0.0001f || firstAlpha > 0.0001f) zeroSilent = false; }
                else
                {
                    if (Mathf.Abs(firstAlpha - expectedFirst) > 0.005f) valuesRight = false;
                    if (modern && gapMs == 0 && winner != "hasar") sameFrameHurtWins = false;
                }
                rows.Add(new Dictionary<string, object>
                {
                    ["multiplier"] = multiplier, ["effective"] = effective, ["loss"] = loss, ["order"] = hurtFirst ? "hasar>dusus" : "dusus>hasar",
                    ["gapMs"] = gapMs, ["realGapMs"] = realGap, ["first"] = firstAlpha, ["beforeSecond"] = beforeSecond,
                    ["alpha"] = alpha, ["winner"] = winner, ["contaminated"] = dirty
                });
            }
        }
        finally
        {
            guarded.IsInvulnerable = false;
            feel.flashMultiplier = multiplierWas;
            lastHealthField.SetValue(director, healthWas);
            lastTierField.SetValue(director, tierWas);
            lastHurtField.SetValue(director, hurtWas);
            ClearEdge();
        }
        string tag = modern ? "dilim" : "eski";
        Check("flasIlkAlfaFormulde:" + tag, valuesRight);
        Check("flasSirasiTemiz:" + tag, contaminated == 0);
        Check("flasCarpanSifirdaYok:" + tag, zeroSilent);
        if (modern) Check("ayniKaredeHasarKazanir", sameFrameHurtWins);
    }

    private static bool Same(Color a, Color b) =>
        Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.01f;

    private static HashSet<GameObject> DeathEffects() => new HashSet<GameObject>(
        UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include)
            .Select(s => s.transform.root.gameObject).Where(g => g.name.StartsWith("pfDeathEffect", StringComparison.Ordinal)));

    private static int NewDeathEffects(HashSet<GameObject> before) => DeathEffects().Count(g => !before.Contains(g));

    private static bool RingShown(EnemyBase e) => e != null && e.GetComponentsInChildren<LineRenderer>(true)
        .Any(l => l.name == "EnemyStateRing" && l.enabled && !l.forceRenderingOff && l.gameObject.activeInHierarchy);

    /// <summary>Butun yasayanlara uzun "Broken" halkasi verir (yalniz gorsel bilesen cagrilir).</summary>
    private static List<EnemyBase> MarkRings()
    {
        List<EnemyBase> list = Living();
        foreach (EnemyBase e in list) EnemyStateFeedback.EnsureFor(e.gameObject).ShowState(EnemyStateFeedbackType.Broken, 4f);
        return list;
    }

    /// <summary>Olenlerde ve yasayanlarda gorunen halka. Olumden sonra gelen ShowState de denenir.</summary>
    private static string CountRings(List<EnemyBase> marked, out int dead, out int deadShown, out int alive, out int aliveShown)
    {
        dead = deadShown = alive = aliveShown = 0;
        foreach (EnemyBase e in marked)
        {
            if (e == null) continue;
            if (e.IsDying)
            {
                dead++;
                EnemyStateFeedback.EnsureFor(e.gameObject).ShowState(EnemyStateFeedbackType.Broken, 1f);
                if (RingShown(e)) deadShown++;
            }
            else
            {
                alive++;
                if (RingShown(e)) aliveShown++;
            }
        }
        return $"olen {dead}, halkali {deadShown}; yasayan {alive}, halkali {aliveShown}";
    }

    private static IEnumerable FreshWave(SliceRoot root, int wanted)
    {
        root.StartPhase(2);
        foreach (object o in Frames(30)) yield return o;
        foreach (object o in WaitUntil(() => Living().Count >= wanted, 20f)) yield return o;
        Gather(HomePoint, 5f);
        foreach (object o in Frames(20)) yield return o;
    }

    /// <summary>Verilen sayida dusmani ayni karede gercek TakeDamage ile oldurur; cikan DeathSlice'larin malzemelerini dondurur.</summary>
    private static List<Material> KillTogether(int count, out int slices, out int bursts)
    {
        var before = new HashSet<DeathSlice>(UnityEngine.Object.FindObjectsByType<DeathSlice>(FindObjectsInactive.Exclude));
        int burstsBefore = AstralVfxDirector.Instance != null ? AstralVfxDirector.Instance.SealBreakCount : 0;
        foreach (EnemyBase e in Living().Where(x => x.CombatClass != EnemyCombatClass.Boss).Take(count).ToList()) e.TakeDamage(100000f);
        List<DeathSlice> made = UnityEngine.Object.FindObjectsByType<DeathSlice>(FindObjectsInactive.Exclude).Where(s => !before.Contains(s)).ToList();
        slices = made.Count;
        bursts = (AstralVfxDirector.Instance != null ? AstralVfxDirector.Instance.SealBreakCount : 0) - burstsBefore;
        return made.SelectMany(s => s.GetComponentsInChildren<MeshRenderer>(true)).SelectMany(r => r.sharedMaterials).Distinct().ToList();
    }

    /// <summary>
    /// Kancalar: kalabalikta art arda olum, deathBursts kapali, malzeme null, kapi kapali; ortak malzeme kopyalanmiyor; flas
    /// renkleri iki kapi durumunda. Bellekte degistirilen ortak varlik alanlari finally ile geri konur, diske yazilmaz.
    /// </summary>
    private static IEnumerable HookChecks(SliceRoot root, int wanted)
    {
        var row = new Dictionary<string, object>();
        report["hooks"] = row;
        AstralVfxDirector director = AstralVfxDirector.Instance;
        Material seal = AstralSealBreak.Material;
        Check("muhurMalzemesiHazir", director != null && director.library != null && seal != null);
        if (director == null || director.library == null || seal == null) yield break;
        GameFeelSO feel = GameFeel.Asset;
        bool burstsWere = feel.deathBursts;
        Material libraryWas = director.library.sealBreakMaterial;
        bool dropWas = autoFight;
        autoFight = false;
        player.currentHealth = player.maxHealth;
        try
        {
            // 1) Kalabalik: 5 olum ayni karede. Tek ortak malzeme; her olumde bir muhur patlamasi; hata yok.
            foreach (object o in FreshWave(root, wanted)) yield return o;
            int errorsBefore = errorCount;
            ClearEdge();
            List<EnemyBase> marked = MarkRings();
            HashSet<GameObject> effectsOpen = DeathEffects();
            List<Material> used = KillTogether(5, out int slices, out int bursts);
            row["whiteEffectsOpen"] = NewDeathEffects(effectsOpen);
            Check("kapiAcikBeyazEfektYok", (int)row["whiteEffectsOpen"] == 0);
            Color streak = EdgeColor();
            foreach (object o in Frames(3)) yield return o;
            row["ringsOpen"] = CountRings(marked, out int dead, out int deadShown, out int alive, out int aliveShown);
            Check("kalabalikOlumdeHalkaYok", dead > 0 && deadShown == 0);
            Check("yasayanHalkasiAyni", alive > 0 && aliveShown == alive);
            if (HasArg("-tbSliceShots")) Shot("kanca_kalabalikOlum");
            foreach (object o in Frames(70)) yield return o;
            row["crowd"] = new Dictionary<string, object>
            {
                ["slices"] = slices, ["bursts"] = bursts, ["materials"] = string.Join(", ", used.Select(m => m.name)), ["streakFlash"] = streak.ToString("F3")
            };
            Check("kancaKalabalik", slices == 5 && bursts == 5 && used.Count == 1 && used[0] == seal && errorCount == errorsBefore);
            Check("ortakMalzemeDegismedi", director.library.sealBreakMaterial == libraryWas && AstralSealBreak.Material == seal && seal != null);
            Check("seriFlasDilimdeKemik", Same(streak, new Color32(0xDC, 0xD6, 0xCC, 0xFF)));

            // 2) deathBursts kapali: muhur patlamasi da yok, govde kesigi surer.
            feel.deathBursts = false;
            KillTogether(1, out int offSlices, out int offBursts);
            feel.deathBursts = burstsWere;
            foreach (object o in Frames(70)) yield return o;
            row["deathBurstsOff"] = new Dictionary<string, object> { ["slices"] = offSlices, ["bursts"] = offBursts };
            Check("deathBurstsKapaliykenPatlamaYok", offSlices == 1 && offBursts == 0);

            // 3) Malzeme kurulamazsa eski BodyFX.
            director.library.sealBreakMaterial = null;
            bool nullNow = AstralSealBreak.Material == null;
            List<Material> fallback = KillTogether(1, out int fallbackSlices, out _);
            director.library.sealBreakMaterial = libraryWas;
            foreach (object o in Frames(70)) yield return o;
            row["nullMaterial"] = string.Join(", ", fallback.Select(m => m.name + " / " + m.shader.name));
            Check("malzemeNullOluncaEskiYol", nullNow && fallbackSlices == 1 && fallback.Count == 1 && fallback[0] == ModelHitFlash.SharedBodyFxMaterial);

            // 3b) Kesik govde kurulamazsa (DeathSlice kapali) eski beyaz efekt geri gelmeli: olum efektsiz kalmaz.
            bool sliceWas = DeathSlice.Enabled;
            HashSet<GameObject> effectsNoSlice = DeathEffects();
            int noSliceEffects;
            try
            {
                DeathSlice.Enabled = false;
                KillTogether(1, out int noSlices, out _);
                noSliceEffects = NewDeathEffects(effectsNoSlice);
                row["noDeathSlice"] = new Dictionary<string, object> { ["slices"] = noSlices, ["whiteEffects"] = noSliceEffects };
            }
            finally { DeathSlice.Enabled = sliceWas; }
            foreach (object o in Frames(30)) yield return o;
            Check("kesikYoksaEskiEfektCikar", noSliceEffects == 1);

            // 4) T3 ve T1/T2 yukselis flaslari: dilimde ve eski gorunumde (kapi kapali).
            var flashes = new Dictionary<string, object>();
            row["tierFlash"] = flashes;
            foreach (bool modern in new[] { true, false })
            {
                if (SliceState.legacyLook == modern) AstralSliceInputRig.Tap(Key.F6);
                foreach (object o in Frames(40)) yield return o;
                Check("flasKapisi" + (modern ? "Acik" : "Kapali"), AstralSlice.Active == modern);
                TempoTransitionFX transition = UnityEngine.Object.FindAnyObjectByType<TempoTransitionFX>(FindObjectsInactive.Include);
                Check("gecisPerdesi" + (modern ? "Kapali" : "EskisiGibi"), transition != null && transition.isActiveAndEnabled
                    && transition.flashOverlay != null && transition.flashOverlay.enabled != modern);
                // Gercek hasar: kapi kapaliyken eski formul, dilimde ayni siddet egrisiyle 0,16-0,30 (FlashMultiplier sonra uygulanir).
                foreach (object o in WaitUntil(() => !player.GetComponent<PlayerController>().IsInvulnerable, 3f)) yield return o;
                foreach (object o in Frames(90)) yield return o; // onceki hasar korumasi bitsin
                float lost = 0f;
                int tries = 0;
                while (lost <= 0.01f && tries < 10)
                {
                    if (tries++ > 0) foreach (object o in Frames(30)) yield return o;
                    ClearEdge();
                    float healthWas = player.currentHealth;
                    player.TakeDamage(player.maxHealth * 0.2f);
                    lost = Mathf.Clamp01((healthWas - player.currentHealth) / player.maxHealth);
                }
                row["hurtTries_" + (modern ? "dilim" : "eski")] = tries;
                float edgeNow = (float)typeof(GameFeelDirector).GetField("edgeAlpha", Private).GetValue(GameFeelDirector.Instance);
                float fade = (float)typeof(GameFeelDirector).GetField("edgeFadePerSecond", Private).GetValue(GameFeelDirector.Instance);
                float formula = HurtAlpha(feel, modern, lost);
                float wantedAlpha = Mathf.Clamp01(formula * GameFeel.FlashMultiplier);
                flashes[(modern ? "dilim" : "eski") + "_hasar"] = "kayip " + lost.ToString("F3") + " alfa " + edgeNow.ToString("F3")
                    + " beklenen " + wantedAlpha.ToString("F3") + " formul " + formula.ToString("F3") + " sure "
                    + (fade > 0f ? edgeNow / fade : -1f).ToString("F3") + " renk " + EdgeColor().ToString("F3");
                Check("hasarFlasi:" + (modern ? "dilim" : "eski"), lost > 0.01f && GameFeel.FlashMultiplier > 0f
                    && Mathf.Abs(edgeNow - wantedAlpha) < 0.005f && fade > 0f
                    && Mathf.Abs(edgeNow / fade - feel.hurtFlashSeconds) < 0.01f && Same(EdgeColor(), feel.hurtColor));
                foreach (object o in FlashOrder(feel, modern, row)) yield return o;
                for (int tier = 1; tier <= 3; tier++)
                {
                    SliceState.lockedTier = tier - 1;
                    foreach (object o in Frames(30)) yield return o;
                    ClearEdge();
                    SliceState.lockedTier = tier;
                    Color seen = Color.clear;
                    for (int f = 0; f < 12 && Same(seen, Color.clear); f++)
                    {
                        foreach (object o in Frames(1)) yield return o;
                        seen = EdgeColor();
                    }
                    Color expected = modern && tier == 3
                        ? AstralTempoDriver.Instance.broken : feel.tierUpColors[Mathf.Clamp(tier - 1, 0, feel.tierUpColors.Length - 1)];
                    flashes[(modern ? "dilim" : "eski") + "_T" + tier] = seen.ToString("F3") + " beklenen " + expected.ToString("F3");
                    Check("flasRengi:" + (modern ? "dilim" : "eski") + "_T" + tier, Same(seen, expected));
                }
            }
            SliceState.lockedTier = -1;

            // Kademe T3'te sabit: yukselis flasi araya giremez. Seri flasi yine beklenen renk degilse gercek hatadir.
            SliceState.lockedTier = 3;
            foreach (object o in WaitUntil(() => (int)TempoManager.Instance.CurrentTier == 3, 3f)) yield return o;
            foreach (object o in Frames(60)) yield return o;
            row["tierAtClosedStreak"] = (int)TempoManager.Instance.CurrentTier;
            // 5) Kapi KAPALI (eski gorunum): eski malzeme, muhur patlamasi yok, seri flasi kizil.
            foreach (object o in FreshWave(root, wanted)) yield return o;
            ClearEdge();
            List<EnemyBase> oldMarked = MarkRings();
            HashSet<GameObject> effectsClosed = DeathEffects();
            int closedTierBefore = (int)TempoManager.Instance.CurrentTier;
            List<Material> old = KillTogether(5, out int oldSlices, out int oldBursts);
            bool streakReady = closedTierBefore == 3 && (int)TempoManager.Instance.CurrentTier == 3 && oldSlices == 5;
            Check("seriFlasiOnKosulu", streakReady);
            row["closedStreakTiers"] = closedTierBefore + " -> " + (int)TempoManager.Instance.CurrentTier + ", kenar alfa "
                + ((float)typeof(GameFeelDirector).GetField("edgeAlpha", Private).GetValue(GameFeelDirector.Instance)).ToString("F3");
            row["whiteEffectsClosed"] = NewDeathEffects(effectsClosed);
            Check("kapiKapaliBeyazEfektEskisi", (int)row["whiteEffectsClosed"] == 5);
            Color oldStreak = EdgeColor();
            foreach (object o in Frames(3)) yield return o;
            row["ringsClosed"] = CountRings(oldMarked, out int oldDead, out int oldDeadShown, out _, out _);
            Check("kapiKapaliHalkaEskisi", oldDead > 0 && oldDeadShown == oldDead);
            foreach (object o in Frames(70)) yield return o;
            row["gateClosed"] = new Dictionary<string, object>
            {
                ["slices"] = oldSlices, ["bursts"] = oldBursts, ["materials"] = string.Join(", ", old.Select(m => m.name)), ["streakFlash"] = oldStreak.ToString("F3")
            };
            Check("kapiKapaliEskiOlum", oldSlices == 5 && oldBursts == 0 && old.Count == 1 && old[0] == ModelHitFlash.SharedBodyFxMaterial);
            Check("kapiKapaliSeriFlasEski", streakReady && Same(oldStreak, TempoUITheme.Crimson));
        }
        finally
        {
            feel.deathBursts = burstsWere;
            director.library.sealBreakMaterial = libraryWas;
            autoFight = dropWas;
            SliceState.lockedTier = -1;
        }
        if (SliceState.legacyLook) AstralSliceInputRig.Tap(Key.F6);
        foreach (object o in Frames(60)) yield return o;
        Check("kancaSonrasiDilimAcik", AstralSlice.Active);
    }

    private static IEnumerable DeathChecks(Dictionary<string, object> row)
    {
        SliceRoot root = SliceRoot.Instance;
        var rows = new List<object>();
        row["deathSlice"] = rows;
        var missing = new HashSet<string> { "EnemyMelee", "EnemyDuelist", "EnemyWarden", "EnemyAssassin" };
        foreach (string type in missing.ToList())
        {
            EnemyBase target = Living().FirstOrDefault(e => e.GetType().Name == type);
            if (target == null) continue; // dovuste olmus: denenmedi olarak kalir
            missing.Remove(type);
            // Once/sonra ayni kare: hedef sabit noktada ve sersemde, digerleri uzakta, oyuncu ortada, kamera ayni.
            keepAway = true;
            deathTarget = target;
            player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
            for (int settle = 0; settle < 40; settle++)
            {
                target.transform.position = new Vector3(HomePoint.x + 2.5f, HomePoint.y, target.transform.position.z);
                if (settle % 10 == 0) target.Stun(1f);
                foreach (object o in Frames(1)) yield return o;
            }
            Iso3DVisual visual = target.GetComponentInChildren<Iso3DVisual>(true);
            Vector3 foot = visual.transform.position;
            List<Renderer> bodyParts = visual.GetComponentsInChildren<Renderer>(false)
                .Where(r => r.enabled && (r is SkinnedMeshRenderer || r is MeshRenderer) && r.GetComponent<TempoNeonShellPart>() == null).ToList();
            float bodyHeight = BakedHeight(bodyParts);
            float headMargin = HeadMargin(target);
            var before = new HashSet<DeathSlice>(UnityEngine.Object.FindObjectsByType<DeathSlice>(FindObjectsInactive.Exclude));
            int errorsBefore = errorCount;
            string label = type.Replace("Enemy", "");
            double at = EditorApplication.timeSinceStartup;
            EnemyStateFeedback.EnsureFor(target.gameObject).ShowState(EnemyStateFeedbackType.Broken, 4f);
            bool ringBefore = RingShown(target);
            int ringFrames = 0, ringSamples = 0;
            target.TakeDamage(100000f);
            DeathSlice slice = UnityEngine.Object.FindObjectsByType<DeathSlice>(FindObjectsInactive.Exclude).FirstOrDefault(s => !before.Contains(s));
            bool appeared = slice != null; // efekt 0,78 sn sonra kendini yok eder: sonda null olmasi hata degildir
            int halves = slice != null ? slice.GetComponentsInChildren<MeshRenderer>(true).Length : 0;
            float sliceHeight = appeared ? VerticalSize(slice.GetComponentsInChildren<MeshRenderer>(true)) : 0f;
            bool modelHidden = visual != null && visual.GetComponentsInChildren<Renderer>(true).All(r => !r.enabled);
            var frames = new List<object>();
            List<object> sources = null;
            Material sliceMaterial = appeared ? slice.GetComponentsInChildren<MeshRenderer>(true)[0].sharedMaterial : null;
            float unevenScale = bodyParts.Select(r => r.transform.lossyScale)
                .Max(s => Mathf.Max(Mathf.Abs(s.x - s.y), Mathf.Abs(s.x - s.z)));
            int[] schedule = { 0, 110, 220, 330, 450, 570, 690, 810 };
            int next = 0;
            // Kare cekimi uzun surerse son noktalar 0,9 sn'den sonraya kalabilir: takvim bitene kadar (en cok 3 sn) beklenir.
            var actualMs = new List<object>();
            while (EditorApplication.timeSinceStartup - at < 0.9
                   || (next < schedule.Length && EditorApplication.timeSinceStartup - at < 3.0))
            {
                int ms = (int)((EditorApplication.timeSinceStartup - at) * 1000.0);
                if (target != null)
                {
                    ringSamples++;
                    if (RingShown(target)) ringFrames++;
                }
                if (next >= schedule.Length || ms < schedule[next])
                {
                    foreach (object o in Frames(1)) yield return o;
                    if (visual != null && visual.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled && !(r is TrailRenderer))) modelHidden = false;
                    continue;
                }
                actualMs.Add(ms);
                ms = schedule[next++]; // kare adi: en erken cekildigi zaman noktasi (iki turda ayni ad)
                if (HasArg("-tbSliceShots")) CloseUpAt($"olum_{label}_{frames.Count:00}_{ms:0000}ms", foot, 640);
                frames.Add(ms);
                foreach (object o in Frames(1)) yield return o;
                if (frames.Count == 3) sources = Nearby2D(foot);
                if (visual != null && visual.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled && !(r is TrailRenderer))) modelHidden = false;
            }
            keepAway = false;
            deathTarget = null;
            rows.Add(new Dictionary<string, object>
            {
                ["sliceMaterial"] = sliceMaterial != null ? sliceMaterial.name + " / " + sliceMaterial.shader.name : "yok",
                ["ringBeforeDeath"] = ringBefore, ["ringSamplesAfter"] = ringSamples, ["ringShownAfter"] = ringFrames,
                ["unevenLossyScale"] = unevenScale, // > 0 ise lossyScale yaklasiktir (dondurulmus ya da eksenleri farkli ust nesne)
                ["type"] = label, ["bodyRenderers"] = bodyParts.Count, ["halves"] = halves, ["modelHidden"] = modelHidden,
                ["shaders"] = string.Join(", ", bodyParts.SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.shader.name).Distinct()),
                ["newErrors"] = errorCount - errorsBefore, ["framesMs"] = frames, ["framesActualMs"] = actualMs,
                ["headMarginM"] = headMargin, ["bodyHeightM"] = bodyHeight, ["sliceHeightM"] = sliceHeight, ["near2D"] = sources
            });
            float unitScale = root != null && root.characters.Enemy(label) != null ? root.characters.Enemy(label).unityScale : 1f;
            Check("pisirmeOlcegi:" + label, headMargin > 0f && headMargin / unitScale < 0.45f);
            Check("kesikOlumBoyu:" + label, bodyHeight > 0.5f && Mathf.Abs(sliceHeight - bodyHeight) < 0.06f);
            Check("olumdeHalkaYok:" + label, ringBefore && ringSamples > 0 && ringFrames == 0);
            Check("kesikOlum:" + label, appeared && halves == bodyParts.Count * 2 && halves > 0 && modelHidden && errorCount == errorsBefore);
        }
        row["deathSliceNotTried"] = string.Join(", ", missing);
        Check("kesikOlumDortTur", missing.Count == 0);
    }

    // ------------------------------------------------------------------ dusman yayi ve kadraj

    private const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    private static readonly System.Reflection.FieldInfo WedgeMeshField = typeof(EnemyAttackTelegraph).GetField("wedgeMesh", Private);
    private static readonly System.Reflection.PropertyInfo TelegraphProperty = typeof(EnemyBase).GetProperty("Telegraph", Private);
    private static readonly System.Reflection.FieldInfo WedgeRendererField = typeof(EnemyAttackTelegraph).GetField("wedgeRenderer", Private);

    private sealed class WedgeTally
    {
        public int samples, gaps, doubles, legacyShown, newShown, mismatches, wrongStyle;
        public float worst;
        public string sample = "";
    }

    /// <summary>
    /// Ekranda gorunmesi gereken her yay icin: tam bir cizim var mi, yeni cizimin shader'a giden sayilari ESKI AGIN
    /// koselerinden okunan sayilarla ayni mi (yon, aci, ic/dis yaricap, dolum cephesi).
    /// </summary>
    private static void SampleWedges(SliceTelegraphs drawer, WedgeTally tally)
    {
        foreach (EnemyAttackTelegraph t in UnityEngine.Object.FindObjectsByType<EnemyAttackTelegraph>(FindObjectsInactive.Exclude))
        {
            if (!t.TryGetWedge(out EnemyAttackTelegraph.WedgeState w)) continue;
            var legacy = (MeshRenderer)WedgeRendererField.GetValue(t);
            bool old = legacy != null && legacy.enabled;
            bool fresh = drawer.TryGetDrawn(t, out Vector4 shape, out Vector4 state, out float size);
            tally.samples++;
            if (old) tally.legacyShown++;
            if (fresh) tally.newShown++;
            if (!old && !fresh) tally.gaps++;
            if (old && fresh) tally.doubles++;
            if (!fresh) continue;

            Vector3[] v = ((Mesh)WedgeMeshField.GetValue(t)).vertices;
            if (v.Length < 84) { tally.mismatches++; tally.sample = "eski ag eksik"; continue; }
            Vector2 middle = v[21];
            float inner = v[0].magnitude, reach = v[1].magnitude;
            float arc = 2f * Vector2.Angle(v[1], middle);
            float front = v.Length >= 126 ? v[43].magnitude : inner;
            float direction = Mathf.Abs(Mathf.DeltaAngle(shape.x * Mathf.Rad2Deg, Mathf.Atan2(middle.y, middle.x) * Mathf.Rad2Deg));
            float worst = Mathf.Max(
                Mathf.Max(direction, Mathf.Abs(shape.y * 2f * Mathf.Rad2Deg - arc)) / 0.1f, // derece
                Mathf.Max(Mathf.Abs(shape.z - inner), Mathf.Max(Mathf.Abs(shape.w - reach),
                    Mathf.Abs(Mathf.Lerp(shape.z, shape.w, state.x) - front))) / 0.0015f);  // metre
            if (size < reach) worst = 99f; // dortgen yayi kirpar
            tally.worst = Mathf.Max(tally.worst, worst);
            if (worst > 1f)
            {
                tally.mismatches++;
                tally.sample = $"yon farki {direction:F3}, aci {shape.y * 2f * Mathf.Rad2Deg:F2}/{arc:F2}, ic {shape.z:F3}/{inner:F3}, dis {shape.w:F3}/{reach:F3}, cephe {front:F3}";
            }
            if ((state.w > 0.5f) != w.heavy || (state.z > 0.5f) != w.striking) tally.wrongStyle++;
        }
    }

    private static void WarnAll(List<EnemyBase> enemies, float seconds)
    {
        float[] arcs = { 40f, 75f, 110f, 160f, 360f };
        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyAttackTelegraph t = Telegraph(enemies[i]);
            float angle = i * 47f * Mathf.Deg2Rad;
            t.Warn(seconds, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), 1.4f + 0.2f * i, arcs[i % arcs.Length], 0.25f, i % 2 == 1);
        }
    }

    private static EnemyAttackTelegraph Telegraph(EnemyBase enemy)
    {
        return (EnemyAttackTelegraph)TelegraphProperty.GetValue(enemy);
    }

    private static Dictionary<string, object> Row(WedgeTally t) => new Dictionary<string, object>
    {
        ["samples"] = t.samples, ["newShown"] = t.newShown, ["legacyShown"] = t.legacyShown, ["gaps"] = t.gaps, ["doubles"] = t.doubles,
        ["mismatches"] = t.mismatches, ["worstOfTolerance"] = t.worst, ["wrongHeavyOrStrike"] = t.wrongStyle, ["sample"] = t.sample
    };

    private static IEnumerable TelegraphChecks(SliceRoot root)
    {
        var row = new Dictionary<string, object>
        {
            ["method"] = "butun canli dusmanlarda ayni anda Warn (yalniz uyari gorseli, hasar vermez); tolerans 0,1 derece ve 1,5 mm"
        };
        report["telegraphs"] = row;
        SliceTelegraphs drawer = root.telegraphs;
        Check("yayCizicisiHazir", drawer != null && drawer.isActiveAndEnabled && drawer.Ready);
        if (drawer == null) yield break;

        // Ilk kare: uyaridan sonraki ilk LateUpdate'te bosluk ya da cift cizim olmamali.
        List<EnemyBase> enemies = Living();
        WarnAll(enemies, 1.0f);
        foreach (object o in Frames(1)) yield return o;
        var first = new WedgeTally();
        SampleWedges(drawer, first);
        row["firstFrame"] = Row(first);
        Check("yayIlkKare", first.samples >= enemies.Count - 1 && first.gaps == 0 && first.doubles == 0 && first.newShown == first.samples);

        // Dolum, vurus ve sonme boyunca (1,0 sn uyari + 0,18 sn).
        var run = new WedgeTally();
        for (int i = 0; i < 70; i++)
        {
            SampleWedges(drawer, run);
            foreach (object o in Frames(1)) yield return o;
        }
        row["fullWarning"] = Row(run);
        Check("yayEskiAglaBirebir", run.samples > 200 && run.mismatches == 0 && run.gaps == 0 && run.doubles == 0 && run.wrongStyle == 0);

        // Iptal ve olum: yay kalmamali.
        enemies = Living();
        WarnAll(enemies, 1.5f);
        foreach (object o in Frames(3)) yield return o;
        EnemyAttackTelegraph cancelled = Telegraph(enemies[0]);
        bool wasDrawn = drawer.TryGetDrawn(cancelled, out _, out _, out _);
        cancelled.Cancel();
        foreach (object o in Frames(1)) yield return o;
        var legacyCancelled = (MeshRenderer)WedgeRendererField.GetValue(cancelled);
        // Gercek beyin ayni karede yeni bir uyari baslatmis olabilir; o zaman yay gecerlidir.
        bool rewarned = cancelled.TryGetWedge(out _);
        Check("yayIptaldeKalkiyor", wasDrawn && (rewarned || (!drawer.TryGetDrawn(cancelled, out _, out _, out _) && !legacyCancelled.enabled)));
        row["cancelRewarned"] = rewarned;

        // Shader kapali ve cizici kapali: eski ag gorunur kalmali (gercek Play Mode geri donusu).
        Shader shader = drawer.shader;
        drawer.enabled = false;
        drawer.shader = null;
        drawer.enabled = true;
        WarnAll(Living(), 1.0f);
        foreach (object o in Frames(1)) yield return o;
        var noShader = new WedgeTally();
        for (int i = 0; i < 20; i++) { SampleWedges(drawer, noShader); foreach (object o in Frames(1)) yield return o; }
        row["shaderOff"] = Row(noShader);
        Check("shaderYokkenEskiYay", noShader.samples > 0 && noShader.gaps == 0 && noShader.newShown == 0 && noShader.legacyShown == noShader.samples);

        drawer.enabled = false;
        foreach (object o in Frames(2)) yield return o;
        WarnAll(Living(), 1.0f);
        foreach (object o in Frames(1)) yield return o;
        var off = new WedgeTally();
        for (int i = 0; i < 20; i++) { SampleWedges(drawer, off); foreach (object o in Frames(1)) yield return o; }
        row["drawerOff"] = Row(off);
        Check("ciziciKapaliykenEskiYay", off.samples > 0 && off.gaps == 0 && off.newShown == 0 && off.legacyShown == off.samples);
        drawer.shader = shader;
        drawer.enabled = true;

        WarnAll(Living(), 1.2f);
        foreach (object o in Frames(3)) yield return o;
        var back = new WedgeTally();
        SampleWedges(drawer, back);
        row["restored"] = Row(back);
        Check("yayGeriGeldi", back.samples > 0 && back.gaps == 0 && back.doubles == 0 && back.newShown == back.samples);

        if (HasArg("-tbSliceShots"))
        {
            foreach (object o in WaitUntil(() => !HeroFlashing(), 1f)) yield return o;
            WarnAll(Living(), 1.2f);
            foreach (object o in Frames(40)) yield return o;
            Shot("yay_yeni");
            CloseUp("yay_yeni_yakin");
            drawer.enabled = false;
            WarnAll(Living(), 1.2f);
            foreach (object o in Frames(40)) yield return o;
            Shot("yay_eski");
            CloseUp("yay_eski_yakin");
            drawer.enabled = true;
        }
        foreach (EnemyBase e in Living()) Telegraph(e).Cancel();
        // Olum denetimi dalga sayimini bozmasin diye burada degil, her karede: olu dusmanin yayi cizilmez (SampleWedges yalniz
        // etkin bilesenleri gorur). Gercek olumler dovus turundadir.
        row["deathCheck"] = "dovus turunda: yayOlumdeKalkiyor";
        Check("tamamlandi:uyari", true); // yalniz sona ulasilinca: erken cikan bolum tamam sayilmaz
    }

    /// <summary>
    /// Kalabalik dalgada koseler: oyuncu bir koseye konur, 8 sn boyunca gercek yapay zeka gelir; sonra oyuncu yalniz
    /// WASD ile ortaya yurur (bot dovusmez). Olculen: engel icine giren, oyuncuya yaklasan dusman sayisi, cikis suresi.
    /// </summary>
    private static string onlyCorner; // yalniz -tbAyirici

    private static IEnumerable CornerChecks(SliceRoot root)
    {
        var rows = new List<object>();
        report["corners"] = rows;
        bool fightBefore = autoFight;
        autoFight = false;
        var corners = new Dictionary<string, Vector2>
        {
            ["guneydogu"] = CornerPoint(root, new Vector2(1f, -1f)), ["kuzeybati"] = CornerPoint(root, new Vector2(-1f, 1f))
        };
        foreach (KeyValuePair<string, Vector2> corner in corners)
        {
            if (onlyCorner != null && corner.Key != onlyCorner) continue;
            player.transform.position = new Vector3(corner.Value.x, corner.Value.y, player.transform.position.z);
            foreach (object o in Frames(5)) yield return o;
            Gather(corner.Value, 6f); // hepsi fark etme menzilinde baslar; oyuncuya kendi yapay zekalariyla gelirler
            foreach (object o in Frames(2)) yield return o;
            bool startOk = !Blockers().Any(b => b.OverlapPoint(player.transform.position));
            int living = Living().Count, inside = 0;
            var closest = new Dictionary<EnemyBase, float>();
            for (int f = 0; f < Fps * 8; f++)
            {
                foreach (object o in Frames(1)) yield return o;
                foreach (EnemyBase e in Living())
                {
                    float d = Vector2.Distance(e.transform.position, player.transform.position);
                    closest[e] = closest.TryGetValue(e, out float best) ? Mathf.Min(best, d) : d;
                    if (Blockers().Any(b => b.OverlapPoint(e.transform.position))) inside++;
                }
            }
            int near = closest.Values.Count(d => d < 4f);
            if (HasArg("-tbSliceShots")) Shot("kose_" + corner.Key);
            Vector2 from = player.transform.position, last = from;
            int frames = 0, still = 0;
            var trace = new CornerTrace(player);
            while (Vector2.Distance(player.transform.position, HomePoint) > 2.5f && frames < Fps * 10)
            {
                WalkTowards(HomePoint, player.transform.position);
                foreach (object o in Frames(1)) yield return o;
                frames++;
                Vector2 now = player.transform.position;
                bool stopped = Vector2.Distance(now, last) < 0.005f;
                if (stopped) still++;
                trace.Sample(frames, stopped, HomePoint - now);
                last = now;
                if (Blockers().Any(b => b.OverlapPoint(player.transform.position))) inside++;
            }
            StopMoving();
            bool escaped = Vector2.Distance(player.transform.position, HomePoint) <= 2.5f;
            rows.Add(new Dictionary<string, object>
            {
                ["corner"] = corner.Key, ["point"] = corner.Value.ToString("F2"), ["startClear"] = startOk, ["living"] = living,
                ["cameWithin4m"] = near, ["framesInsideBlocker"] = inside, ["exitSeconds"] = frames / (float)Fps,
                ["escaped"] = escaped, ["walkedFrom"] = from.ToString("F2"), ["endedAt"] = last.ToString("F2"),
                ["stillFrames"] = still, ["why"] = trace.Report()
            });
            Check("koseBaslangic:" + corner.Key, startOk);
            Check("koseEngelIci:" + corner.Key, inside == 0);
            Check("koseDusmanGeliyor:" + corner.Key, near >= Mathf.Min(4, living));
            Check("koseCikis:" + corner.Key, escaped);
            foreach (object o in Frames(60)) yield return o;
        }
        autoFight = fightBefore;
        Check("tamamlandi:kose", true); // yalniz sona ulasilinca: erken cikan bolum tamam sayilmaz
    }

    // Yurunebilir cokgenin verilen yondeki en uc noktasindan iceri dogru, capraz kesigin ortasi (1,2 m pay).
    private static Vector2 CornerPoint(SliceRoot root, Vector2 direction)
    {
        float sin = Mathf.Sin(Iso3DSettings.ElevationDeg * Mathf.Deg2Rad);
        Vector2[] outline = root.walkable;
        float best = float.MinValue;
        Vector2 point = Vector2.zero;
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 mid = (outline[i] + outline[(i + 1) % outline.Length]) * 0.5f;
            Vector2 edge = outline[(i + 1) % outline.Length] - outline[i];
            if (Mathf.Abs(edge.x) < 0.5f || Mathf.Abs(edge.y) < 0.5f) continue; // yalniz capraz kesikler
            float score = Vector2.Dot(mid, direction);
            if (score <= best) continue;
            best = score;
            point = mid;
        }
        point -= point.normalized * 1.2f;
        return new Vector2(point.x, point.y * sin);
    }

    /// <summary>On kenarda odak kaymasi, dort acida nisan gidis-donusu ve 2D yakalama kapsami.</summary>
    private static IEnumerable FramingChecks()
    {
        var rows = new List<object>();
        report["framing"] = rows;
        int camera = SliceState.cameraIndex;
        Vector3 keep = player.transform.position;
        Rect area = SliceRoot.Instance.groundArea;
        GameObject captureGo = GameObject.Find("IsoStage GroundCapture");
        Camera capture = captureGo != null ? captureGo.GetComponent<Camera>() : null;
        Check("yakalamaKamerasiBulundu", capture != null);
        if (capture == null) yield break;
        float worstAim = 0f, worstOutside = 0f, lowest = 1f;
        for (int c = 0; c < SliceState.CameraAngles.Length; c++)
        {
            SliceState.cameraIndex = c;
            for (int f = 0; f < 120; f++)
            {
                player.transform.position = new Vector3(0f, -8.2f, keep.z);
                foreach (object o in Frames(1)) yield return o;
            }
            Camera cam = IsoStage.ActiveCamera;
            Vector2 me = player.transform.position;
            float aim = 0f;
            for (int x = -6; x <= 6; x += 3)
            for (int y = 0; y <= 6; y += 2)
            {
                Vector2 p = me + new Vector2(x, y);
                aim = Mathf.Max(aim, Vector2.Distance(p, IsoView.ScreenToGameplay(IsoView.GameplayToScreen(p))));
            }
            // Gorunen dikdortgenin oyun alanina dusen kenar noktalari yakalanan alanda mi?
            float outside = 0f;
            float halfH = capture.orthographicSize, halfW = halfH * capture.aspect;
            Vector2 centre = capture.transform.position;
            for (int i = 0; i <= 10; i++)
            for (int j = 0; j <= 10; j++)
            {
                Vector2 g = IsoView.ScreenToGameplay(new Vector2(cam.pixelWidth * i / 10f, cam.pixelHeight * j / 10f));
                if (!area.Contains(g)) continue;
                outside = Mathf.Max(outside, Mathf.Max(Mathf.Abs(g.x - centre.x) - halfW, Mathf.Abs(g.y - centre.y) - halfH));
            }
            float viewport = IsoView.GameplayToScreen(me).y / cam.pixelHeight;
            rows.Add(new Dictionary<string, object>
            {
                ["angle"] = SliceState.CameraAngles[c], ["shift"] = IsoStage.SliceFocusShift.y, ["aimRoundTripMm"] = aim * 1000f,
                ["outsideCaptureM"] = outside, ["heroViewportY"] = viewport
            });
            worstAim = Mathf.Max(worstAim, aim);
            worstOutside = Mathf.Max(worstOutside, outside);
            lowest = Mathf.Min(lowest, viewport);
            if (HasArg("-tbSliceShots")) Shot("onkenar_" + SliceState.CameraAngles[c]);
        }
        Check("nisanGidisDonusu", worstAim < 0.005f);
        Check("gorunenAlanYakalamaIcinde", worstOutside <= 0f);
        Check("onKenardaOyuncuUstYarida", lowest >= 0.5f);
        SliceState.cameraIndex = camera;
        player.transform.position = new Vector3(HomePoint.x, HomePoint.y, keep.z);
        foreach (object o in Frames(90)) yield return o;

        // Capraz 35: karsilastirma icin ayni yerde ayni T1 karesi; girdi DONDURULMEZ, ekrandaki sapma olculur.
        var diagonalRow = new Dictionary<string, object>();
        report["diagonal"] = diagonalRow;
        SliceState.cameraIndex = 1;
        SliceState.lockedTier = 1;
        foreach (object o in Settle(1)) yield return o;
        if (HasArg("-tbSliceShots")) Shot("capraz_kapali");
        SliceState.diagonal = true;
        foreach (object o in Frames(30)) yield return o;
        {
            Camera cam = IsoStage.ActiveCamera;
            Vector2 me = player.transform.position;
            float aim = 0f, outside = 0f;
            for (int x = -6; x <= 6; x += 3)
            for (int y = -2; y <= 4; y += 2)
                aim = Mathf.Max(aim, Vector2.Distance(me + new Vector2(x, y), IsoView.ScreenToGameplay(IsoView.GameplayToScreen(me + new Vector2(x, y)))));
            float halfH = capture.orthographicSize, halfW = halfH * capture.aspect;
            Vector2 centre = capture.transform.position;
            for (int i = 0; i <= 10; i++)
            for (int j = 0; j <= 10; j++)
            {
                Vector2 g = IsoView.ScreenToGameplay(new Vector2(cam.pixelWidth * i / 10f, cam.pixelHeight * j / 10f));
                if (area.Contains(g)) outside = Mathf.Max(outside, Mathf.Max(Mathf.Abs(g.x - centre.x) - halfW, Mathf.Abs(g.y - centre.y) - halfH));
            }
            Vector2 origin = IsoView.GameplayToScreen(me);
            float horizontal = Vector2.Angle((Vector2)IsoView.GameplayToScreen(me + Vector2.right) - origin, Vector2.right);
            float vertical = Vector2.Angle((Vector2)IsoView.GameplayToScreen(me + Vector2.up) - origin, Vector2.up);
            diagonalRow["aimRoundTripMm"] = aim * 1000f;
            diagonalRow["outsideCaptureM"] = outside;
            diagonalRow["screenAngleForD"] = horizontal;
            diagonalRow["screenAngleForW"] = vertical;
            Check("caprazNisan", aim < 0.005f);
            Check("caprazYakalamaIcinde", outside <= 0f);
            List<EnemyBase> warned = Living();
            WarnAll(warned, 1.2f);
            foreach (object o in Frames(30)) yield return o;
            var wedges = new WedgeTally();
            SampleWedges(SliceRoot.Instance.telegraphs, wedges);
            diagonalRow["wedges"] = Row(wedges);
            Check("caprazUyarilar", wedges.samples > 0 && wedges.mismatches == 0 && wedges.gaps == 0 && wedges.doubles == 0);
            if (HasArg("-tbSliceShots")) Shot("capraz_acik");
            foreach (EnemyBase e in Living()) Telegraph(e).Cancel();
        }
        SliceState.diagonal = false;

        // Kontrast: ayni karede kahraman gorunur ve gizli iki goruntu. Fark kahramanin maskesidir (cevrimdisi olculur).
        if (HasArg("-tbSliceShots"))
        {
            Iso3DVisual visual = player.GetComponentInChildren<Iso3DVisual>(true);
            keepAway = true;
            foreach (EnemyBase e in Living()) Telegraph(e).Cancel();
            for (int tier = 0; tier <= 3; tier++)
            {
                SliceState.lockedTier = tier;
                foreach (object o in Settle(tier)) yield return o;
                foreach (object o in WaitUntil(() => !HeroFlashing() && Time.time - lastHurtAt > 1.5f, 6f)) yield return o;
                Shot("kontrast_T" + tier + "_acik");
                var hidden = visual.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && !r.forceRenderingOff).ToList();
                foreach (Renderer r in hidden) r.forceRenderingOff = true;
                Shot("kontrast_T" + tier + "_gizli");
                foreach (Renderer r in hidden) if (r != null) r.forceRenderingOff = false;
            }
            keepAway = false;
            Gather(HomePoint, 6f); // fark etme menzili 8 m: uzakta birakilan dusman dovuse gelmez (oyunun kurali)
        }
        SliceState.lockedTier = -1;
        SliceState.cameraIndex = camera;
        Check("tamamlandi:kadraj", true); // yalniz sona ulasilinca: erken cikan bolum tamam sayilmaz
    }

    /// <summary>Yasayan dusmanlari merkezin cevresine, engel disina ve yurunebilir alana dagitir (yalniz test baslangici).</summary>
    private static void Gather(Vector2 centre, float radius)
    {
        List<EnemyBase> living = Living();
        int placed = 0;
        for (int i = 0; i < 96 && placed < living.Count; i++)
        {
            float angle = i * 2.399963f; // altin aci: ust uste binmez
            Vector2 p = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * (0.75f + 0.25f * (i % 3) / 2f));
            if (!Walkable(p) || Blockers().Any(b => b.OverlapPoint(p))) continue;
            living[placed].transform.position = new Vector3(p.x, p.y, living[placed].transform.position.z);
            placed++;
        }
        if (placed < living.Count) notes.Add("Gather: " + (living.Count - placed) + " dusman yerlestirilemedi");
    }

    private static bool Walkable(Vector2 gameplay)
    {
        SliceRoot root = SliceRoot.Instance;
        if (root == null || root.walkable == null || root.walkable.Length < 3) return false;
        Vector2 p = new Vector2(gameplay.x, gameplay.y / Mathf.Sin(Iso3DSettings.ElevationDeg * Mathf.Deg2Rad));
        Vector2[] o = root.walkable;
        for (int i = 0; i < o.Length; i++)
        {
            Vector2 a = o[i], b = o[(i + 1) % o.Length], edge = (b - a).normalized;
            if (edge.x * (p.y - a.y) - edge.y * (p.x - a.x) < 0.8f) return false; // kenardan 0,8 m iceride
        }
        return true;
    }

    /// <summary>Kahramanin yakinindaki yesil baskin cizimler (kaynak bulmak icin; denetim degil).</summary>
    private static List<object> GreenSources()
    {
        bool Green(Color c) => c.a > 0.02f && c.g > 0.25f && c.g > c.r * 1.25f && c.g > c.b * 1.15f;
        var found = new List<object>();
        Vector2 me = player.transform.position;
        foreach (Renderer r in Resources.FindObjectsOfTypeAll<Renderer>())
        {
            if (!r.gameObject.scene.IsValid() || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (Vector2.Distance(r.bounds.center, me) > 4f) continue;
            Color? hit = null;
            if (r is SpriteRenderer sprite && Green(sprite.color)) hit = sprite.color;
            else if (r is LineRenderer line && (Green(line.startColor) || Green(line.endColor))) hit = line.startColor;
            else if (r is TrailRenderer trail && (Green(trail.startColor) || Green(trail.endColor))) hit = trail.startColor;
            else if (r is ParticleSystemRenderer)
            {
                var system = r.GetComponent<ParticleSystem>();
                var particles = new ParticleSystem.Particle[256];
                int n = system != null ? system.GetParticles(particles) : 0;
                for (int i = 0; i < n && hit == null; i++)
                {
                    Color c = particles[i].GetCurrentColor(system);
                    if (Green(c)) hit = c;
                }
            }
            else if (r is MeshRenderer && r.GetComponent<MeshFilter>() != null && r.GetComponent<MeshFilter>().sharedMesh != null
                     && r.GetComponent<MeshFilter>().sharedMesh.isReadable && r.GetComponent<MeshFilter>().sharedMesh.vertexCount < 2000)
            {
                foreach (Color c in r.GetComponent<MeshFilter>().sharedMesh.colors)
                    if (Green(c)) { hit = c; break; }
            }
            if (hit == null && r.sharedMaterial != null)
            {
                foreach (string name in new[] { "_BaseColor", "_Color", "_TintColor", "_EmissionColor" })
                    if (r.sharedMaterial.HasProperty(name) && Green(r.sharedMaterial.GetColor(name))) hit = r.sharedMaterial.GetColor(name);
            }
            if (hit == null) continue;
            string path = r.name;
            for (Transform t = r.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
            found.Add(r.GetType().Name + " | " + path + " | " + hit.Value.ToString("F2") + " | " + (r.sharedMaterial != null ? r.sharedMaterial.shader.name : "-"));
            if (found.Count >= 12) break;
        }
        foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            if (l.enabled && Green(l.color)) found.Add("Light | " + l.name + " | " + l.color.ToString("F2"));
        return found;
    }

    /// <summary>Oyun kamerasinin acisindan, kahramana yaklasilmis kare (gecici kamera; oyun kamerasi degismez).</summary>
    private static void CloseUp(string name)
    {
        Iso3DVisual visual = player != null ? player.GetComponentInChildren<Iso3DVisual>(true) : null;
        if (visual != null) CloseUpAt(name, visual.transform.position, 1080);
    }

    private static void CloseUpAt(string name, Vector3 foot, int pixels, float distance = 7f)
    {
        Camera cam = IsoStage.ActiveCamera;
        if (cam == null) return;
        Vector3 focus = foot + Iso3DSettings.Tilt * Vector3.up * 0.95f;
        // IsoStage kendi kamerasini her cizimden once yerine koyar; bu yuzden ayri, gecici bir kopya kullanilir.
        var go = new GameObject("AstralCloseUp") { hideFlags = HideFlags.HideAndDontSave };
        Camera close = go.AddComponent<Camera>();
        close.CopyFrom(cam);
        close.enabled = false;
        close.targetTexture = null;
        UniversalAdditionalCameraData source = cam.GetUniversalAdditionalCameraData();
        UniversalAdditionalCameraData data = close.GetUniversalAdditionalCameraData();
        data.renderType = CameraRenderType.Base;
        data.SetRenderer(1); // dilim pipeline'inda sahne renderer'i (ilk Universal)
        data.renderShadows = source.renderShadows;
        data.renderPostProcessing = source.renderPostProcessing;
        data.antialiasing = source.antialiasing;
        close.transform.SetPositionAndRotation(focus - cam.transform.forward * distance, cam.transform.rotation);
        string path = ShotFolder + "/" + name + ".png";
        AssetStudioCapture.CaptureInfo info = AssetStudioCapture.CaptureCamera(close, pixels, pixels, path);
        UnityEngine.Object.DestroyImmediate(go);
        shots.Add(new Dictionary<string, object>
        {
            ["file"] = path, ["ok"] = info.ok, ["meanLuma"] = info.meanLuma, ["error"] = info.error,
            ["note"] = "gecici yakin kamera: IsoStage'e bagli ekran efektleri (glitch, T4 silueti) bu karede olmayabilir"
        });
    }

    /// <summary>
    /// Titreme: oyun zamani durmusken sahne kamerasinin gecici kopyasi piksel altindan kucuk adimlarla kaydirilir (dort aci).
    /// Olcu: ayni pikselin ard arda iki farkinin isaret degistirmesi ve ikisinin de esigi asmasi (titremenin kendisi); duz
    /// kayma tek yonlu fark verir ve sayilmaz. Karsi deneme: supheli parca 5 mm yukselince deger duserse titreme z-cakismasidir.
    /// Sinir onceden: fark 0,0005'ten (karenin yuzde 0,05'i) kucuk ya da gurultunun (kaydirmasiz) iki katindan kucuk olmali.
    /// Parca statik toplulasmissa tasinamaz: olculemedi sayilir, gecmis sayilmaz. Hale icin kanal acik/kapali karsilastirilir.
    /// </summary>
    private static IEnumerable FlickerChecks()
    {
        var rows = new List<object>();
        report["flicker"] = rows;
        SliceRoot root = SliceRoot.Instance;
        Check("titremeCevreVar", root != null && root.environment != null);
        if (root == null || root.environment == null) yield break;
        MeshRenderer[] all = root.environment.GetComponentsInChildren<MeshRenderer>(false);
        var parts = new Dictionary<string, MeshRenderer[]>
        {
            ["kakma ve metal cerceve"] = all.Where(r => r.name.StartsWith("Inlay_", StringComparison.Ordinal)).ToArray(),
            ["cikartma ve ayrinti"] = all.Where(r => r.name.StartsWith("Details_", StringComparison.Ordinal)).ToArray()
        };
        Vector3 up = Iso3DSettings.Tilt * Vector3.up;
        bool measured = parts.Values.All(p => p.Length > 0 && p.All(r => !r.isPartOfStaticBatch));
        bool clean = true;
        int cameraWas = SliceState.cameraIndex;
        bool channelsWas = AstralFeatures.Channels;
        keepAway = true;
        SliceState.lockedTier = 3;
        try
        {
            for (int view = 0; view < SliceState.CameraAngles.Length; view++)
            {
                SliceState.cameraIndex = view;
                Time.timeScale = 1f;
                player.transform.position = new Vector3(HomePoint.x, HomePoint.y, player.transform.position.z);
                foreach (object o in Frames(150)) yield return o; // kamera, kademe ve hale otursun
                Time.timeScale = 0f;
                foreach (object o in Frames(5)) yield return o;
                string angle = SliceState.CameraAngles[view] + "";
                bool save = HasArg("-tbSliceShots");
                float still = Flicker(0f, null);
                float normal = Flicker(0.35f, save ? "titreme_" + angle + "_normal" : null);
                AstralFeatures.Channels = false;
                AstralTempoDriver.Instance?.Tick(0f);
                float noHalo = Flicker(0.35f, null);
                AstralFeatures.Channels = channelsWas;
                AstralTempoDriver.Instance?.Tick(0f);
                rows.Add(new Dictionary<string, object>
                {
                    ["angle"] = angle, ["part"] = "hale ve kanal (acik - kapali)", ["still"] = still, ["normal"] = normal, ["control"] = noHalo,
                    ["excess"] = normal - noHalo, ["note"] = "z-cakismasi degil: kanalin kendi parlama farki da girer, hukum karelerden"
                });
                foreach (KeyValuePair<string, MeshRenderer[]> part in parts)
                {
                    bool movable = part.Value.Length > 0 && part.Value.All(r => !r.isPartOfStaticBatch);
                    float raised = -1f;
                    if (movable)
                    {
                        foreach (MeshRenderer r in part.Value) r.transform.position += up * 0.005f;
                        try { raised = Flicker(0.35f, save ? "titreme_" + angle + "_" + (part.Key[0] == 'k' ? "kakma" : "cikartma") + "_5mm" : null); }
                        finally { foreach (MeshRenderer r in part.Value) r.transform.position -= up * 0.005f; }
                    }
                    float excess = movable ? normal - raised : -1f;
                    bool flickers = movable && excess > 0.0005f && excess > still * 2f;
                    if (flickers) clean = false;
                    if (!movable || normal < 0f || raised < 0f || still < 0f) measured = false;
                    rows.Add(new Dictionary<string, object>
                    {
                        ["angle"] = angle, ["part"] = part.Key, ["renderers"] = part.Value.Length, ["still"] = still, ["normal"] = normal,
                        ["control"] = movable ? (object)raised : null, ["excess"] = movable ? (object)excess : null, ["zFighting"] = flickers,
                        ["note"] = movable ? "" : "olculemedi: statik toplulasmis ya da bulunamadi"
                    });
                }
            }
        }
        finally
        {
            Time.timeScale = 1f;
            AstralFeatures.Channels = channelsWas;
            SliceState.cameraIndex = cameraWas;
            SliceState.lockedTier = -1;
            keepAway = false;
        }
        foreach (object o in Frames(60)) yield return o;
        Check("titremeOlculdu", measured && rows.Count == SliceState.CameraAngles.Length * 3);
        Check("titremeZCakismasiYok", measured && clean);
    }

    /// <summary>Sahne kamerasinin kopyasi sag yonde stepPixels'lik adimlarla 8 kare ceker; titreyen piksel orani (-1: olculemedi).</summary>
    private static float Flicker(float stepPixels, string saveAs)
    {
        Camera cam = IsoStage.ActiveCamera;
        if (cam == null) return -1f;
        const int width = 1920, height = 1080, count = 8, threshold = 24;
        var go = new GameObject("AstralFlicker") { hideFlags = HideFlags.HideAndDontSave };
        var frames = new List<Color32[]>();
        try
        {
            // IsoStage kendi kamerasini her cizimden once yerine koyar; bu yuzden gecici kopya kaydirilir.
            Camera copy = go.AddComponent<Camera>();
            copy.CopyFrom(cam);
            copy.enabled = false;
            copy.targetTexture = null;
            UniversalAdditionalCameraData source = cam.GetUniversalAdditionalCameraData();
            UniversalAdditionalCameraData target = copy.GetUniversalAdditionalCameraData();
            target.renderType = CameraRenderType.Base;
            target.SetRenderer(1);
            target.renderShadows = source.renderShadows;
            target.renderPostProcessing = source.renderPostProcessing;
            target.antialiasing = source.antialiasing;
            Vector3 heroGround = player.GetComponentInChildren<Iso3DVisual>(true).transform.position;
            float depth = Vector3.Dot(heroGround - cam.transform.position, cam.transform.forward);
            float pixel = 2f * depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / height;
            for (int i = 0; i < count; i++)
            {
                copy.transform.SetPositionAndRotation(cam.transform.position + cam.transform.right * (pixel * stepPixels * i), cam.transform.rotation);
                Texture2D shot = AssetStudioCapture.CaptureTexture(copy, width, height, 0);
                if (shot == null) return -1f;
                frames.Add(shot.GetPixels32());
                if (saveAs != null)
                {
                    // Art arda kareler: merkezden ayni 640 x 360 kirpim (buyutme yok).
                    var crop = new Texture2D(640, 360, TextureFormat.RGBA32, false);
                    crop.SetPixels(shot.GetPixels((width - 640) / 2, (height - 360) / 2, 640, 360));
                    string path = ShotFolder + "/" + saveAs + "_" + i + ".png";
                    Directory.CreateDirectory(ShotFolder);
                    File.WriteAllBytes(path, crop.EncodeToPNG());
                    UnityEngine.Object.Destroy(crop);
                    shots.Add(new Dictionary<string, object> { ["file"] = path, ["ok"] = true, ["note"] = "titreme dizisi, " + stepPixels + " piksel adim" });
                }
                UnityEngine.Object.Destroy(shot);
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
        int flickering = 0, total = frames[0].Length;
        for (int p = 0; p < total; p++)
        {
            int last = 0;
            bool flips = false;
            for (int i = 1; i < count && !flips; i++)
            {
                Color32 a = frames[i - 1][p], b = frames[i][p];
                int d = (b.r - a.r) + (b.g - a.g) + (b.b - a.b);
                if (Mathf.Abs(d) < threshold) { last = 0; continue; }
                flips = last != 0 && (last > 0) != (d > 0);
                last = d;
            }
            if (flips) flickering++;
        }
        return (float)flickering / total;
    }

    private static IEnumerable AutoProgression()
    {
        var log = new List<object>();
        report["autoProgression"] = new Dictionary<string, object>
        {
            ["method"] = "dusmanlar dogdukca EnemyBase.TakeDamage ile olduruldu (bot zaferi degil); StartPhase cagrilmadi",
            ["steps"] = log
        };
        SliceRoot run = SliceRoot.Instance;
        int seen = run.Phase;
        log.Add("basladi: dalga " + (seen + 1));
        Check("ilerlemeIlkDalga", seen == 0);
        double until = EditorApplication.timeSinceStartup + 120.0;
        while (EditorApplication.timeSinceStartup < until && SliceRoot.Instance == run)
        {
            foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
            if (run.Phase != seen)
            {
                Check("kendiligindenGecis" + (seen + 1) + "-" + (run.Phase + 1), run.Phase == seen + 1);
                seen = run.Phase;
                log.Add("dalga " + (seen + 1) + " kendiliginden basladi");
            }
            yield return null;
        }
        Check("butunDalgalarGecildi", seen == 2);
        foreach (object o in WaitUntil(() => SliceRoot.Instance != null && SliceRoot.Instance != run && SliceRoot.Instance.Player != null, 30f))
            yield return o;
        SliceRoot next = SliceRoot.Instance;
        bool restarted = next != null && next != run && next.Phase == 0;
        Check("sonDalgadanSonraYenidenBasladi", restarted);
        Check("yenidenBaslamadaYalitim", SaveManager.Instance != null && SaveManager.Instance.IsSandboxed);
        log.Add(restarted ? "son dalgadan sonra dilim bastan basladi" : "yeniden baslamadi");
        player = next != null ? next.Player : null;
    }

    private static PolygonCollider2D[] Blockers()
    {
        GameObject room = GameObject.Find("SliceRoom(Clone)");
        return room != null ? room.GetComponentsInChildren<PolygonCollider2D>() : new PolygonCollider2D[0];
    }

    private static List<EnemyBase> Living() =>
        UnityEngine.Object.FindObjectsByType<EnemyBase>(FindObjectsInactive.Exclude).Where(e => !e.IsDying).ToList();

    private static IEnumerable CameraMatrix(string label)
    {
        int camera = SliceState.cameraIndex;
        // Onceki turlarda bu matris bot KAPALIYKEN cekiliyordu: kahraman hareketsiz dayak yiyip kenara itiliyordu.
        cautious = true;
        autoFight = true;
        for (int c = 0; c < SliceState.CameraAngles.Length; c++)
        for (int tier = 0; tier <= 3; tier++)
        {
            SliceState.cameraIndex = c;
            SliceState.lockedTier = tier;
            foreach (object o in Settle(tier)) yield return o;
            foreach (object o in WaitCalm(8f)) yield return o;
            Shot(label + "_" + SliceState.CameraAngles[c] + "_T" + tier);
        }
        cautious = false;
        autoFight = false;
        pending.Clear();
        AstralSliceInputRig.ReleaseAll();
        SliceState.cameraIndex = camera;
        SliceState.lockedTier = -1;
    }

    /// <summary>
    /// Kademe gorseli gercekten oturana kadar bekler (gercek zaman). Oturmazsa bu bir denetim hatasidir: kare baska bir
    /// kademeyi gosterir.
    /// </summary>
    private static IEnumerable Settle(int tier)
    {
        foreach (object o in Frames(20)) yield return o;
        AstralTempoDriver driver = AstralTempoDriver.Instance;
        if (driver == null || !AstralSlice.Active) yield break;
        foreach (object o in WaitUntil(() => Mathf.Abs(driver.SmoothTier - tier) < 0.03f, 8f)) yield return o;
        if (Mathf.Abs(driver.SmoothTier - tier) >= 0.03f) Check("kademeOturmadi:T" + tier, false);
        double until = EditorApplication.timeSinceStartup + 1.6; // catlak kapanisi ve nesne gecisleri
        while (EditorApplication.timeSinceStartup < until) yield return null;
    }

    /// <summary>
    /// Tek parca kayit (36 sn, kalabalik dalga): kayittan ONCE bir kez toplanir, kayit sirasinda kimse tasinmaz ve kademe
    /// kilitlenmez. Yarida panel eylemiyle silah degisir. Dort tur, iki silah, T0'dan T3'e cikis, Parry, Dash ve olum
    /// GERCEKTEN olmazsa denetim duser ve kayit kanit sayilmaz.
    /// </summary>
    private static bool recordVideo = true;

    private static Dictionary<string, object> LivingTypes()
    {
        var types = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (EnemyBase e in Living()) Count(types, e.GetType().Name);
        return ToObjects(types);
    }

    /// <summary>Yalniz KAYIT: baslangicta ve sonda kim yasiyor, kademe ve sayim ne zaman degisti, kayit neden bitti, saatler.</summary>
    private sealed class FightDiagnostics
    {
        private readonly SliceRoot root;
        private readonly Dictionary<string, object> startLiving = LivingTypes();
        private readonly int startPhase;
        private readonly ClockLog clock = new ClockLog();
        private readonly List<object> tiers = new List<object>(), counts = new List<object>(), killed = new List<object>();
        private readonly SortedDictionary<string, int> firstNear = new SortedDictionary<string, int>(StringComparer.Ordinal);
        private readonly Action<EnemyBase> onKilled;
        private int lastTier = -1, lastCount = -1, sample;

        public FightDiagnostics(SliceRoot r)
        {
            root = r;
            startPhase = r.Phase;
            onKilled = e => killed.Add((e != null ? e.GetType().Name : "yok") + " @" + sample);
            EnemyBase.OnAnyEnemyKilled += onKilled;
        }

        public void Sample(int index, Vector2 me)
        {
            sample = index;
            clock.Sample();
            int tier = (int)TempoManager.Instance.CurrentTier;
            if (tier != lastTier) tiers.Add("T" + tier + " @" + index);
            lastTier = tier;
            List<EnemyBase> living = Living();
            if (living.Count != lastCount) counts.Add(living.Count + " @" + index);
            lastCount = living.Count;
            foreach (EnemyBase e in living)
                if (Vector2.Distance(e.transform.position, me) < 4f && !firstNear.ContainsKey(e.GetType().Name)) firstNear[e.GetType().Name] = index;
        }

        public Dictionary<string, object> Finish(string reason)
        {
            EnemyBase.OnAnyEnemyKilled -= onKilled;
            SliceRoot now = SliceRoot.Instance;
            return new Dictionary<string, object>
            {
                ["endReason"] = reason, ["endSample"] = sample, ["endFrame"] = Time.frameCount, ["startPhase"] = startPhase,
                ["endPhase"] = now != null ? now.Phase : -1, ["sameSlice"] = now == root, ["livingAtStart"] = startLiving,
                ["livingAtEnd"] = LivingTypes(), ["firstSampleWithin4m"] = ToObjects(firstNear), ["tierChanges"] = tiers,
                ["livingChanges"] = counts, ["killed"] = killed, ["clock"] = clock.Report()
            };
        }
    }

    private static IEnumerable PlayRecording(SliceRoot root)
    {
        root.SetForm(TempoBladeForm.None);
        root.SetWeapon(0);
        SliceState.lockedTier = 0;
        Gather(HomePoint, 5f);
        foreach (object o in Frames(20)) yield return o;
        SliceState.lockedTier = -1;
        Dictionary<string, int> Copy(IEnumerable<KeyValuePair<string, int>> from) => from.ToDictionary(p => p.Key, p => p.Value);
        Dictionary<string, int> sentBefore = Copy(requests), factsBefore = Copy(facts);
        int near = 0, samples = 0, kills = 0, dashesBefore = dashesStarted, clashesBefore = naturalClashes.Count;
        float travelled = 0f;
        var types = new SortedDictionary<string, int>();
        var weapons = new SortedDictionary<string, int>();
        var tierFrames = new SortedDictionary<string, int>();
        int firstTier = (int)TempoManager.Instance.CurrentTier, best = firstTier;
        Vector2 at = player.transform.position;
        void Killed(EnemyBase e) => kills++;
        EnemyBase.OnAnyEnemyKilled += Killed;
        var diagnostics = new FightDiagnostics(root);
        string endReason = "istisna ya da bolum kesildi";
        try
        {
            bool finished = true;
            foreach (object o in recordVideo ? Video("kesintisiz", 36f) : Frames(36 * Fps))
            {
                // Dovus bitti (kalabalik oldu ya da dilim yeniden basladi): bos arena kaydedilmez.
                if (SliceRoot.Instance != root || player == null || Living().Count == 0)
                {
                    finished = false;
                    endReason = SliceRoot.Instance != root ? "dilim yeniden basladi" : player == null ? "oyuncu yok" : "kalabalik bitti";
                    break;
                }
                {
                    samples++;
                    diagnostics.Sample(samples, player.transform.position);
                    if (samples == 18 * Fps && root.weapons.Length > 1) root.SetWeapon(1);
                    Vector2 now = player.transform.position;
                    travelled += Vector2.Distance(now, at);
                    at = now;
                    bool any = false;
                    foreach (EnemyBase e in Living())
                    {
                        if (Vector2.Distance(e.transform.position, now) >= 4f) continue;
                        any = true;
                        Count(types, e.GetType().Name);
                    }
                    if (any) near++;
                    if (player.currentWeapon != null) Count(weapons, player.currentWeapon.name);
                    int tier = (int)TempoManager.Instance.CurrentTier;
                    best = Mathf.Max(best, tier);
                    Count(tierFrames, "T" + tier);
                }
                yield return o;
            }
            if (finished) endReason = "sure doldu";
        }
        finally
        {
            EnemyBase.OnAnyEnemyKilled -= Killed;
            report["playRecordingDiagnostics"] = diagnostics.Finish(endReason);
        }
        var sent = new Dictionary<string, object>();
        foreach (KeyValuePair<string, int> p in requests) sent[p.Key] = p.Value - (sentBefore.TryGetValue(p.Key, out int was) ? was : 0);
        var happened = new Dictionary<string, object>();
        foreach (KeyValuePair<string, int> p in facts)
        {
            int delta = p.Value - (factsBefore.TryGetValue(p.Key, out int was) ? was : 0);
            if (delta != 0) happened[p.Key] = delta;
        }
        int Sent(string key) => sent.TryGetValue(key, out object v) ? (int)v : 0;
        float nearShare = samples > 0 ? (float)near / samples : 0f;
        report["playRecording"] = new Dictionary<string, object>
        {
            ["requests"] = sent, ["facts"] = happened, ["typesWithin4m"] = ToObjects(types), ["weapons"] = ToObjects(weapons),
            ["tierFrames"] = ToObjects(tierFrames), ["firstTier"] = firstTier, ["bestTier"] = best, ["kills"] = kills,
            ["dashesStarted"] = dashesStarted - dashesBefore, ["naturalClashes"] = naturalClashes.Count - clashesBefore,
            ["travelledM"] = travelled, ["enemyWithin4mShare"] = nearShare,
            ["note"] = "gercek girdi, bot; oyuncunun cani test icin dolu tutulur; silah panel eylemiyle 18. saniyede degisir; kademe kilitli degil"
        };
        float recorded = (float)samples / Fps;
        ((Dictionary<string, object>)report["playRecording"])["recordedSeconds"] = recorded;
        ((Dictionary<string, object>)report["playRecording"])["smoothVisuals"] = SliceState.smoothVisuals;
        Check("kayitEnAz30sn", recorded >= 30f);
        Check("kayitDovus", Sent("Attack") >= 10 && nearShare >= 0.5f && travelled > 3f);
        Check("kayitDortTur", types.Count >= 4);
        Check("kayitIkiSilah", weapons.Count >= 2);
        Check("kayitT0dan T3e", firstTier == 0 && best >= 3);
        int parried = (happened.TryGetValue("Parry", out object p1) ? (int)p1 : 0) + (happened.TryGetValue("PerfectParry", out object p2) ? (int)p2 : 0);
        Check("kayitParryDashOlum", parried > 0 && dashesStarted > dashesBefore && kills > 0);
        SliceRoot current = SliceRoot.Instance;
        if (current != root) notes.Add("kayit sirasinda kalabalik bitti, dilim kendini bastan baslatti (kayitta " + samples + " kare eski oturumdan)");
        if (current != null && current.Player != null)
        {
            player = current.Player;
            current.SetWeapon(0);
        }
    }

    /// <summary>Buyuk kilic ve cift bicak: ayri, 10 sn'lik kisa dovus kayitlari (taze kalabalik dalga). Vurus yoksa kanit degildir.</summary>
    private static IEnumerable WeaponRecordings()
    {
        var rows = new List<object>();
        report["weaponRecordings"] = rows;
        foreach (WeaponType type in new[] { WeaponType.Greatsword, WeaponType.DualBlades })
        {
            SliceRoot root = SliceRoot.Instance;
            int index = root != null ? Array.FindIndex(root.weapons, w => w.weaponType == type) : -1;
            bool ready = root != null && root.Player != null && index >= 0;
            int hitsBefore = facts.GetValueOrDefault("HitLanded"), startsBefore = facts.GetValueOrDefault("AttackStarted"), frames = 0, equipped = 0;
            string label = type == WeaponType.Greatsword ? "silah_buyukKilic" : "silah_ciftBicak";
            if (ready)
            {
                player = root.Player;
                foreach (object o in FreshWave(root, root.phases[2].waves[0].enemyGroups.Sum(g => g.count))) yield return o;
                root.SetWeapon(index);
                foreach (object o in Frames(30)) yield return o;
                hitsBefore = facts.GetValueOrDefault("HitLanded");
                startsBefore = facts.GetValueOrDefault("AttackStarted");
                foreach (object o in Video(label, 10f))
                {
                    if (SliceRoot.Instance != root || player == null || Living().Count == 0) break;
                    frames++;
                    if (player.currentWeapon == root.weapons[index]) equipped++;
                    yield return o;
                }
            }
            int hits = facts.GetValueOrDefault("HitLanded") - hitsBefore, starts = facts.GetValueOrDefault("AttackStarted") - startsBefore;
            rows.Add(new Dictionary<string, object>
            {
                ["weapon"] = type.ToString(), ["label"] = label, ["seconds"] = (float)frames / Fps, ["hits"] = hits, ["attacksStarted"] = starts,
                ["equippedShare"] = frames > 0 ? (float)equipped / frames : 0f
            });
            Check("silahKaydi:" + type, ready && frames >= 8 * Fps && hits > 0 && equipped == frames);
        }
        if (SliceRoot.Instance != null && SliceRoot.Instance.Player != null)
        {
            player = SliceRoot.Instance.Player;
            SliceRoot.Instance.SetWeapon(0);
        }
    }

    private static IEnumerable Video(string label, float seconds)
    {
        string folder = ShotFolder + "/kareler_" + label;
        // Yarida kesilen kayitta onceki turun kareleri kalmasin (yalniz izole kopyadaki kendi kare klasoru).
        if (Directory.Exists(folder)) foreach (string old in Directory.GetFiles(folder, "kare_*.png")) File.Delete(old);
        int total = Mathf.RoundToInt(seconds * 30f);
        for (int i = 0; i < total; i++)
        {
            AssetStudioCapture.CaptureCamera(IsoStage.ActiveCamera, 1280, 720, folder + "/kare_" + i.ToString("0000") + ".png", 0);
            foreach (object o in Frames(Fps / 30)) yield return o;
        }
        report["video_" + label] = folder + " (" + total + " kare, 30 fps; derinlik kamerasi, ekran ustu HUD yok)";
    }

    private static void Shot(string name)
    {
        Camera cam = IsoStage.ActiveCamera;
        if (cam == null)
        {
            notes.Add("goruntu alinamadi (derinlik kamerasi yok): " + name);
            return;
        }
        string path = ShotFolder + "/" + name + ".png";
        AssetStudioCapture.CaptureInfo info = AssetStudioCapture.CaptureCamera(cam, 1920, 1080, path);
        shots.Add(new Dictionary<string, object>
        {
            ["file"] = path, ["ok"] = info.ok, ["meanLuma"] = info.meanLuma, ["pitchDeg"] = cam.transform.eulerAngles.x, ["error"] = info.error,
            ["heroFlashing"] = HeroFlashing(), ["secondsSinceHurt"] = Time.time - lastHurtAt,
            ["tier"] = TempoManager.Instance != null ? (int)TempoManager.Instance.CurrentTier : -1,
            ["heroFromHome"] = player != null ? Vector2.Distance(player.transform.position, HomePoint) : -1f,
            ["heroViewportY"] = player != null ? IsoView.GameplayToScreen(player.transform.position).y / Mathf.Max(1, cam.pixelHeight) : -1f
        });
    }

    private static IEnumerable Perf()
    {
        const int samples = 240;
        Time.captureFramerate = 0;
        foreach (object o in Frames(60)) yield return o;
        var recorders = new Dictionary<string, ProfilerRecorder>
        {
            ["mainThreadNs"] = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", samples),
            ["batches"] = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", samples),
            ["setPass"] = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count", samples),
            ["triangles"] = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", samples),
            ["usedMemoryBytes"] = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory", samples)
        };
        // Her kare son degeri okunur: kaydedicinin kendi gecmisi tek ornege dusebiliyordu (medyan = p95).
        var perFrame = recorders.Keys.ToDictionary(k => k, k => new List<long>(samples));
        int living = Living().Count;
        // Hasar kademeyi dusurebilir: orneklerin kacinin gercekten T3'te alindigi sayilir (baslik tek basina kanit degil).
        int framesAtT3 = 0, framesSampled = 0, lastFrame = Time.frameCount;
        while (framesSampled < samples)
        {
            if (Time.frameCount != lastFrame)
            {
                lastFrame = Time.frameCount;
                framesSampled++;
                if (TempoManager.Instance != null && TempoManager.Instance.CurrentTier == TempoManager.TempoTier.T3) framesAtT3++;
                foreach (KeyValuePair<string, ProfilerRecorder> r in recorders)
                    if (r.Value.Valid) perFrame[r.Key].Add(r.Value.LastValue);
            }
            yield return null;
        }
        var perf = new Dictionary<string, object>
        {
            ["condition"] = "Unity EDITOR batchmode, pencere yok; oyun kamerasi bu kosulda her kare cizilmiyor. Batch/SetPass/ucgen sayilari GECERSIZDIR, mainThread yalniz oyun mantigi ve editor yukudur; GPU olculmedi.",
            ["livingEnemies"] = living,
            ["framesSampled"] = framesSampled, ["framesAtT3"] = framesAtT3,
            ["validAsT3"] = framesAtT3 >= framesSampled * 0.95f
        };
        foreach (KeyValuePair<string, ProfilerRecorder> r in recorders)
        {
            List<long> values = perFrame[r.Key];
            perf[r.Key + "_samples"] = values.Count;
            perf[r.Key + "_distinct"] = values.Distinct().Count();
            values.Sort();
            perf[r.Key + "_median"] = values.Count > 0 ? (double)values[values.Count / 2] : 0.0;
            perf[r.Key + "_p95"] = values.Count > 0 ? (double)values[Mathf.Min(values.Count - 1, (int)(values.Count * 0.95f))] : 0.0;
            r.Value.Dispose();
        }
        report["perfCrowdT3"] = perf;
        Time.captureFramerate = Fps;
        Check("tamamlandi:editorOlcumu", true); // yalniz sona ulasilinca: erken cikan bolum tamam sayilmaz
    }

    // ------------------------------------------------------------------ yardimcilar

    private static IEnumerable Frames(int count)
    {
        int until = Time.frameCount + count;
        while (Time.frameCount < until) yield return null;
    }

    private static IEnumerable WaitUntil(Func<bool> done, float seconds)
    {
        double until = EditorApplication.timeSinceStartup + seconds;
        while (!done() && EditorApplication.timeSinceStartup < until) yield return null;
    }

    /// <summary>Bolumler ve onlari acan arguman (bos: her turda). Listedeki bir bolum hic baslamadiysa tur dusuktur.</summary>
    private static readonly (string name, string argument)[] ExpectedSections =
    {
        ("girdi", ""),
        ("gorunum", ""),
        ("karakter", ""),
        ("animasyon", ""),
        ("hareket", ""),
        ("yumusatma", "-tbSmooth"),
        ("yon", "-tbHeading"),
        ("buyukKilic", "-tbExtra"),
        ("elit", ""),
        ("clash", ""),
        ("editorOlcumu", ""),
        ("uyari", ""),
        ("kose", ""),
        ("kadraj", ""),
        ("kayit", "-tbSliceVideo"),
        ("silahKaydi", "-tbSliceVideo"),
        ("olumKesigi", ""),
        ("kanca", "-tbHooks"),
        ("beyazLeke", "-tbExtra"),
        ("kivilcim", "-tbExtra"),
        ("menzilDisiClash", "-tbExtra"),
        ("olcekKorumasi", "-tbExtra"),
        ("dogalDalga", "-tbExtra"),
        ("kendiligindenIlerleme", ""),
        ("gercekSaldiri", "-tbExtra"),
        ("baslangic", ""),
        ("kapiSizintisi", ""),
        ("onPlan", ""),
        ("titreme", ""),
        ("varliklar", ""),
        ("olcekKapatma", "-tbExtra"),
        ("cikisYollari", ""),
        ("bakis", "-tbExtra"),
        ("saldiriOlcutu", "-tbExtra"),
        ("bakisBirakma", "-tbExtra"),
        ("ayrikKare", "-tbExtra"),
        ("koseTekrar", "-tbExtra"),
        ("ardisikKareler", "-tbSequence"),
        ("ayirici", "-tbAyirici"),
        ("karsilastirma", "-tbKarsilastir"),
        ("fikir", "-tbFikir"),
        ("aciDeneyi", "-tbAngleOnly"),
        ("dogalClashKlip", "-tbAngleOnly")
    };

    private static readonly SortedDictionary<string, string> sections = new SortedDictionary<string, string>();

    /// <summary>
    /// Bir bolumu kendi icinde kosar. Istisna YALNIZ bu bolumu dusurur (denetim yazilir, tur ok=false olur) ve sonraki bolumler
    /// temiz durumla surer. marker: bolumun en sonda yazdigi denetim; yazilmadiysa bolum erken cikmistir ve "tamam" sayilmaz.
    /// </summary>
    private static IEnumerable Section(string name, string marker, Func<IEnumerable> body)
    {
        sections[name] = "basladi, bitmedi";
        int checksBefore = checks.Count;
        IEnumerator steps = null;
        Exception failure = null;
        while (failure == null)
        {
            bool more = false;
            object current = null;
            try
            {
                if (steps == null) steps = body().GetEnumerator();
                more = steps.MoveNext();
                if (more) current = steps.Current;
            }
            catch (Exception e)
            {
                failure = e;
            }
            if (failure != null || !more) break;
            yield return current;
        }
        if (failure != null)
        {
            Debug.LogException(failure);
            sections[name] = "ISTISNA: " + failure.GetType().Name + ": " + failure.Message.Split('\n')[0];
            Check("bolum:" + name, false);
            // Yarida kalan bolumun biraktigi test durumu sonraki bolume tasinmaz.
            keepAway = autoFight = cautious = false;
            keepAlive = true;
            dummy = deathTarget = null;
            pending.Clear();
            SliceScaleGuard.Allowed = DeathSlice.Enabled = true;
            SliceState.smoothVisuals = false;
            SliceState.lockedTier = -1;
            Time.timeScale = 1f;
            Time.captureFramerate = Fps;
            AstralSliceInputRig.ReleaseAll();
            foreach (object o in WaitUntil(() => SliceRoot.Instance != null && SliceRoot.Instance.Player != null, 30f)) yield return o;
            player = SliceRoot.Instance != null ? SliceRoot.Instance.Player : null;
            if (player != null) player.GetComponent<PlayerController>().IsInvulnerable = false;
            if (SliceState.legacyLook)
            {
                SliceState.legacyLook = false;
                if (SliceRoot.Instance != null) SliceRoot.Instance.NotifyLook();
            }
            foreach (object o in Frames(30)) yield return o;
            yield break;
        }
        bool marked = marker.Length == 0 || checks.Skip(checksBefore)
            .Any(c => (string)((Dictionary<string, object>)c)["name"] == marker);
        sections[name] = marked ? "tamam" : "ERKEN CIKTI (" + marker + " yazilmadi)";
        if (!marked) Check("bolum:" + name, false);
    }

    /// <summary>Beklenip hic baslamayan ya da bitmeyen bolumler denetim olarak yazilir (ok hesaplanmadan once).</summary>
    private static void CloseSections()
    {
        foreach ((string name, string argument) in ExpectedSections)
        {
            if (argument.Length > 0 && !HasArg(argument)) continue;
            if (HasArg("-tbAngleOnly") && argument != "-tbAngleOnly") continue;
            if (HasArg("-tbSequenceOnly") && argument != "-tbSequence") continue;
            if (HasArg("-tbAyirici") && argument != "-tbAyirici") continue;
            if (HasArg("-tbKarsilastir") && argument != "-tbKarsilastir") continue;
            if (HasArg("-tbFikir") && argument != "-tbFikir") continue;
            if (!sections.TryGetValue(name, out string state)) sections[name] = state = "KOSMADI";
            if (state == "KOSMADI" || state.StartsWith("basladi", StringComparison.Ordinal)) Check("bolum:" + name + ":" + state, false);
        }
        report["sections"] = sections.ToDictionary(p => p.Key, p => (object)p.Value);
    }

    // Kisa ayirici modda AYNI denetim kodu tekrar tekrar kosar; sonuclar denemeye yazilir, ana denetim listesine karismaz.
    private static Dictionary<string, object> captured;

    private static void Check(string name, bool ok)
    {
        if (captured != null)
        {
            captured[name] = ok;
            return;
        }
        checks.Add(new Dictionary<string, object> { ["name"] = name, ["ok"] = ok });
        if (!ok) notes.Add("basarisiz: " + name);
    }

    private static void Count(SortedDictionary<string, int> map, string key)
    {
        map.TryGetValue(key, out int n);
        map[key] = n + 1;
    }

    private static Dictionary<string, object> ToObjects(SortedDictionary<string, int> map) =>
        map.ToDictionary(p => p.Key, p => (object)p.Value);

    private static void Finish(bool completed)
    {
        AttackRangeDisplay.Override = null;
        if (finished) return;
        finished = true;
        EditorApplication.update -= Tick;
        CombatCore.RemoveFactListener(OnFact);
        BladeClash.OnClashResolved -= OnNaturalClash;
        AstralSliceInputRig.End();
        Time.captureFramerate = 0;
        CloseSections();
        bool ok = completed && errorCount == 0 && checks.Count > 0
                  && checks.All(c => (bool)((Dictionary<string, object>)c)["ok"]);
        report["ok"] = ok;
        report["completed"] = completed;
        report["checks"] = checks;
        report["requests"] = ToObjects(requests);
        report["groundSpeeds"] = SpeedRows();
        report["combatFeet"] = combatFeet;
        report["naturalClashes"] = naturalClashes;
        report["strikeAngles"] = new Dictionary<string, object>
        {
            ["note"] = "yayin zemindeki yonune gore derece. Silah ucu: silah aginin sag elden en uzak kosesi, kokten yone cevrilir; "
                + "ayni karedeki savurma konumudur (ucun gecme ani degil), bu yuzden buyuk aci tek basina hata degildir",
            ["notMeasured"] = ToObjects(strikeMissing),
            ["rows"] = strikeAngles.ToDictionary(p => p.Key, p => (object)FullStats(p.Value))
        };
        report["alignment"] = new Dictionary<string, object>
        {
            ["smoothVisuals"] = HasArg("-tbFeetSmooth"),
            ["note"] = "gorsel kok - oynanis konumu (m). Isabet ve yay oynanis konumundan hesaplanir; Clash kaydirmasi da farka girer",
            ["rows"] = alignment.ToDictionary(p => p.Key, p => (object)FullStats(p.Value))
        };
        report["primaryFacts"] = ToObjects(facts);
        report["errors"] = errorCount;
        report["errorSamples"] = errorSamples;
        report["warnings"] = warningCount;
        report["warningKinds"] = ToObjects(warnings);
        report["shots"] = shots;
        report["notes"] = notes;
        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, AssetStudioShowcase.ToJson(report, 0));
        AssetStudioCapture.Result(AssetStudioShowcase.ToJson(new Dictionary<string, object>
        {
            ["step"] = "slice-play", ["ok"] = ok, ["completed"] = completed, ["errors"] = errorCount,
            ["checks"] = checks.Count, ["notes"] = notes, ["report"] = ReportPath
        }, -1));
        EditorApplication.Exit(ok ? 0 : 3);
    }

    private static bool HasArg(string arg) => Array.IndexOf(Environment.GetCommandLineArgs(), arg) >= 0;
}
