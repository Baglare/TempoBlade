#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

/// <summary>Girdi kaydinin baslangic noktasi ve birincil olgu dizisi (DevPaths'e JSON olarak yazilir).</summary>
[Serializable]
public sealed class DevInputRecordingMeta
{
    public string tur = "tempoblade-girdi-kaydi/1";
    public string build;
    public string created;
    public string scene;
    public string room;
    public int roomIndex;
    public int encounterSeed;
    public bool hasReplaySeed;
    public int replaySeed;
    public float fixedDelta;      // 0 = sabit adim yok (gercek kare suresi)
    public float seconds;
    public int frames;
    public long events;
    public string traceFile;
    public List<string> facts = new List<string>();
    /// <summary>Kayit anindaki baslangic durumu (StartSnapshot) ve her olgunun kaynagi ("o" oyuncu kokü, "d" dusman tehdidi): tekrar sapmasinin nedenini ayirt etmek icin.</summary>
    public string startState = "";
    public List<string> factSources = new List<string>();
}

/// <summary>
/// Gercek oyuncu girdisi kaydi ve tekrar oynatmasi (Input System InputEventTrace). YALNIZ test oturumunda.
///
/// Baslangic noktasi: kayit ve tekrar ayni odadan ayni tohumlarla baslar. Tohumlar (RunRng.ReplaySeed, EncounterSeedPin)
/// iğnelenir, Gameplay sahnesi yeniden yuklenir (oda temizlenmedigi icin ayni oda kurulur), oyuncu ve RoomManager
/// gorundukten sonra AnchorFrames kare beklenir ve kayit / tekrar o karede baslar. Istenirse kayit ve tekrar ayni sabit
/// adimla (Time.captureDeltaTime = 1/60) calisir: kare sayisi ve oyun saati iki oturumda aynidir.
///
/// Kayit: klavye, fare ve gamepad olaylari + kare isaretleri. Ayni pencerede birincil dovus olgulari "Tur@sn" olarak
/// tutulur (RunReplayLog.Actions bicimi; saat kaydin basindan).
/// Tekrar: kare kare (PlayAllFramesOneByOne) ya da zaman damgasina gore. "Canlı girdiyi kapat" aciksa olaylar yeni,
/// gecici aygitlara oynatilir (WithAllDevicesMappedToNewInstances; aygitlar oyuncunun PlayerInput kullanicisina acikca
/// eslenir ve "current" yapilir: PairReplayDevices) ve gercek klavye / fare / gamepad tekrar bitene kadar devre disi birakilir
/// (InputSystem.DisableDevice; olaylari islenmez). Panel dugmeleri (IMGUI) calismaya devam eder; F12 calismaz.
///
/// Sapma raporu DevReplayDiff.Compare ile yazilir. TAM BELIRLENIMCILIK IDDIASI YOKTUR: fizik, kare suresine bagli AI
/// kararlari, editorun ek girdi guncellemeleri ve zamanlama sapabilir; rapor yalniz iki olgu dizisini karsilastirir.
/// </summary>
public static class DevInputReplay
{
    public enum Phase { Bos, KayitHazirlik, Kayit, TekrarHazirlik, Tekrar }

    public const int AnchorFrames = 5;
    public const float FixedStep = 1f / 60f;
    public const float Tolerance = 0.1f;

    public static Phase State { get; private set; }
    public static string Status { get; private set; } = "";
    public static DevInputRecordingMeta Meta { get; private set; }
    public static bool HasRecording => Meta != null && trace != null && trace.eventCount > 0;
    public static readonly List<string> ReplayedFacts = new List<string>();
    public static DevReplayDiff.Report? LastReport { get; private set; }
    public static string LastReportText { get; private set; } = "";
    public static bool IsBusy => State != Phase.Bos;
    /// <summary>Tekrarda gercek aygitlari devre disi birak (varsayilan acik).</summary>
    public static bool BlockLiveInput = true;
    /// <summary>Tekrari zaman damgasina gore oynat (varsayilan kare kare).</summary>
    public static bool ByTimestamps;
    public static float Progress01 { get; private set; }

    private static InputEventTrace trace;
    private static InputEventTrace.ReplayController controller;
    private static readonly List<InputDevice> disabledDevices = new List<InputDevice>();
    private static readonly List<string> capture = new List<string>();
    private static readonly List<string> captureSource = new List<string>();
    private static string replayStartState = "";
    private const float RosterWaitMax = 5f;
    private static float rosterWaitSeconds;
    private static bool rosterWaitMatched;

    /// <summary>Ozetteki "dusman" alani: adet ve konumsuz sirali tur adlari (konum toleransi yok).</summary>
    private static string RosterOf(string state)
    {
        if (string.IsNullOrEmpty(state)) return "";
        foreach (string f in state.Split(';'))
        {
            if (!f.StartsWith("dusman=", StringComparison.Ordinal)) continue;
            string v = f.Substring(7);
            int sp = v.IndexOf(' ');
            string n = sp < 0 ? v : v.Substring(0, sp);
            var names = new List<string>();
            if (sp >= 0)
                foreach (string e in v.Substring(sp + 1).Split('|'))
                {
                    int at = e.IndexOf('@');
                    names.Add(at < 0 ? e : e.Substring(0, at));
                }
            names.Sort(StringComparer.Ordinal);
            return n + " " + string.Join("|", names);
        }
        return "";
    }

    private static int RosterCount(string roster)
    {
        int sp = roster.IndexOf(' ');
        return int.TryParse(sp < 0 ? roster : roster.Substring(0, sp), NumberStyles.Integer, CultureInfo.InvariantCulture, out int c) ? c : 0;
    }
    private static bool capturing, listening, ownsCaptureDelta, abort, expectingLoad, gameplayLoaded, panelWasOpen, replayFinished;
    private static float captureStart;
    private static DevInputReplayRunner runner;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        State = Phase.Bos;
        Status = "";
        Meta = null;
        trace = null;
        controller = null;
        disabledDevices.Clear();
        capture.Clear();
        ReplayedFacts.Clear();
        LastReport = null;
        LastReportText = "";
        capturing = listening = ownsCaptureDelta = abort = expectingLoad = gameplayLoaded = panelWasOpen = replayFinished = false;
        BlockLiveInput = true;
        ByTimestamps = false;
        runner = null;
        Progress01 = 0f;
    }

    // ───────────── genel API ─────────────

    public static bool StartRecord(float seconds, bool fixedDelta, out string reason) => Begin(seconds, fixedDelta, false, out reason);

    /// <summary>Kaydeder, bitince ayni baslangictan tekrar oynatir ve sapma raporu yazar (TEL-replay senaryosu).</summary>
    public static bool StartRecordThenReplay(float seconds, bool fixedDelta, out string reason) => Begin(seconds, fixedDelta, true, out reason);

    public static bool StartReplay(out string reason)
    {
        if (!CanStart(out reason)) return false;
        if (!HasRecording) { reason = "Kayıt yok: önce kaydet ya da dosyadan yükle."; return false; }
        if (!SameStart(out reason)) return false;
        Runner().StartCoroutine(ReplayRoutine());
        return true;
    }

    /// <summary>Suren kaydi / tekrari keser (girdi aygitlari ve sabit adim geri alinir).</summary>
    public static void Stop()
    {
        if (!IsBusy) return;
        abort = true;
        Status = "Durduruldu.";
    }

    public static bool Save(out string pathOrReason)
    {
        if (!HasRecording) { pathOrReason = "Kaydedilecek girdi yok."; return false; }
        try
        {
            string dir = Path.Combine(DevPaths.OutputDir, "girdi");
            Directory.CreateDirectory(dir);
            string stamp = DevPaths.Stamp();
            string tracePath = Path.Combine(dir, "girdi-" + stamp + ".inputtrace");
            trace.WriteTo(tracePath);
            Meta.traceFile = Path.GetFileName(tracePath);
            string json = Path.Combine(dir, "girdi-" + stamp + ".json");
            File.WriteAllText(json, JsonUtility.ToJson(Meta, true), new UTF8Encoding(false));
            pathOrReason = json;
            DevEventLog.Add(DevEventLog.Cat.Telemetri, "Girdi kaydı yazıldı: " + json);
            return true;
        }
        catch (Exception e) { pathOrReason = "Yazılamadı: " + e.Message; return false; }
    }

    public static string[] ListSaved()
    {
        string dir = Path.Combine(DevPaths.OutputDir, "girdi");
        if (!Directory.Exists(dir)) return new string[0];
        string[] files = Directory.GetFiles(dir, "girdi-*.json");
        Array.Sort(files, StringComparer.Ordinal);
        Array.Reverse(files);
        return files;
    }

    public static bool Load(string jsonPath, out string reason)
    {
        if (IsBusy) { reason = "Kayıt / tekrar sürüyor."; return false; }
        try
        {
            var meta = JsonUtility.FromJson<DevInputRecordingMeta>(File.ReadAllText(jsonPath));
            if (meta == null || string.IsNullOrEmpty(meta.traceFile)) { reason = "Kayıt dosyası çözülemedi."; return false; }
            string tracePath = Path.Combine(Path.GetDirectoryName(jsonPath) ?? "", meta.traceFile);
            InputEventTrace loaded = InputEventTrace.LoadFrom(tracePath);
            trace?.Dispose();
            trace = loaded;
            Meta = meta;
            LastReport = null;
            LastReportText = "";
            reason = "";
            Status = "Yüklendi: " + Path.GetFileName(jsonPath) + " (" + trace.eventCount + " olay, " + meta.facts.Count + " olgu).";
            return true;
        }
        catch (Exception e) { reason = "Yüklenemedi: " + e.Message; return false; }
    }

    // ───────────── ic ─────────────

    private static DevInputReplayRunner Runner()
    {
        if (runner == null)
        {
            var go = new GameObject("DevInputReplay");
            UnityEngine.Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<DevInputReplayRunner>();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        return runner;
    }

    private static void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        if (expectingLoad && s.name == "Gameplay") { expectingLoad = false; gameplayLoaded = true; return; }
        if (State == Phase.Kayit || State == Phase.Tekrar || State == Phase.KayitHazirlik || State == Phase.TekrarHazirlik)
        {
            abort = true;
            Status = "Sahne değişti (" + s.name + "): durduruldu.";
        }
    }

    private static bool CanStart(out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (IsBusy) { reason = "Kayıt / tekrar zaten sürüyor."; return false; }
        if (DevTime.Paused) { reason = "Ortak zaman duraklatılmış: önce sürdür (kare ilerletme sabit adımı kullanır)."; return false; }
        Scene a = SceneManager.GetActiveScene();
        if (a.name != "Gameplay") { reason = "Girdi kaydı yalnız Gameplay odasında (şimdi " + a.name + ")."; return false; }
        if (RunManager.Instance == null || RoomManager.Instance == null) { reason = "RunManager / RoomManager yok."; return false; }
        if (RunManager.Instance.GetNextRoom() == null) { reason = "Koşunun sıradaki odası yok (koşu bitmiş)."; return false; }
        reason = "";
        return true;
    }

    private static bool SameStart(out string reason)
    {
        RunManager run = RunManager.Instance;
        RoomSO next = run.GetNextRoom();
        if (run.roomsCleared != Meta.roomIndex || next == null || next.name != Meta.room)
        {
            reason = "Başlangıç odası farklı: kayıt " + Meta.room + " (sıra " + (Meta.roomIndex + 1) + "), şimdi "
                     + (next != null ? next.name : "—") + " (sıra " + (run.roomsCleared + 1) + "). Aynı odaya gelince tekrar oynat.";
            return false;
        }
        reason = "";
        return true;
    }

    private static bool Begin(float seconds, bool fixedDelta, bool thenReplay, out string reason)
    {
        if (!CanStart(out reason)) return false;
        seconds = Mathf.Clamp(seconds, 0.5f, 300f);
        Runner().StartCoroutine(RecordRoutine(seconds, fixedDelta, thenReplay));
        return true;
    }

    private static void ApplySeeds(DevInputRecordingMeta m)
    {
        RunRng.ReplaySeed = m.hasReplaySeed ? m.replaySeed : (int?)null;
        RunManager.EncounterSeedPin = m.encounterSeed;
    }

    private static void SetFixed(float step)
    {
        if (step > 0f) { Time.captureDeltaTime = step; ownsCaptureDelta = true; }
    }

    private static void ReleaseFixed()
    {
        if (ownsCaptureDelta) Time.captureDeltaTime = 0f;
        ownsCaptureDelta = false;
    }

    private static void ClosePanel()
    {
        panelWasOpen = DevModeRoot.Open;
        if (DevModeRoot.Instance != null) DevModeRoot.Instance.SetOpen(false); // imlec panel uzerinde girdiyi tutmasin
    }

    private static void RestorePanel()
    {
        if (panelWasOpen && DevModeRoot.Instance != null) DevModeRoot.Instance.SetOpen(true);
        panelWasOpen = false;
    }

    private static IEnumerator ReloadAndAnchor()
    {
        abort = false;
        gameplayLoaded = false;
        expectingLoad = true;
        SceneManager.LoadScene("Gameplay");
        int guard = 0;
        while (!abort && (!gameplayLoaded || RoomManager.Instance == null || UnityEngine.Object.FindAnyObjectByType<PlayerCombat>() == null))
        {
            if (++guard > 900) { abort = true; Status = "Oda yüklenemedi (oyuncu / RoomManager görünmedi)."; yield break; }
            yield return null;
        }
        for (int i = 0; i < AnchorFrames && !abort; i++) yield return null;
    }

    /// <summary>
    /// Kayit / tekrar basinda ayni karede alinan durum ozeti ("alan=deger;..."). Tekrarin baslangic sapmasi (fazladan ilk olgu)
    /// oyuncu girdisi, tasinan kosu durumu, tohum ya da dusman yerlesiminden gelebilir; iki ozet karsilastirilarak hangisi
    /// oldugu raporda gorulur. Yalniz okur.
    /// </summary>
    public static string StartSnapshot()
    {
        var sb = new StringBuilder();
        void F(string k, string v) { sb.Append(k).Append('=').Append(v).Append(';'); }
        RunManager run = RunManager.Instance;
        F("oda", run != null && run.GetNextRoom() != null ? run.GetNextRoom().name : "-");
        F("sira", run != null ? run.roomsCleared.ToString(CultureInfo.InvariantCulture) : "-");
        F("karsilasmaTohumu", RunManager.EncounterSeedPin.HasValue ? RunManager.EncounterSeedPin.Value.ToString(CultureInfo.InvariantCulture) : "yok");
        F("tekrarTohumu", RunRng.ReplaySeed.HasValue ? RunRng.ReplaySeed.Value.ToString(CultureInfo.InvariantCulture) : "yok");
        PlayerCombat pc = DevPlayer.Combat;
        if (pc != null)
        {
            F("oyuncuKonum", pc.transform.position.x.ToString("0.0", CultureInfo.InvariantCulture) + "," + pc.transform.position.y.ToString("0.0", CultureInfo.InvariantCulture));
            F("can", pc.currentHealth.ToString("0", CultureInfo.InvariantCulture) + "/" + pc.maxHealth.ToString("0", CultureInfo.InvariantCulture));
            F("silah", pc.currentWeapon != null ? WeaponKeyResolver.KeyOf(pc.currentWeapon) : "-");
            F("hasarCarpani", pc.damageMultiplier.ToString("0.00", CultureInfo.InvariantCulture));
            F("saldiriSuruyor", pc.IsAttackActionActive ? "evet" : "hayir");
        }
        else F("oyuncu", "yok");
        TempoManager tm = TempoManager.Instance;
        F("tempo", tm != null ? tm.tempo.ToString("0", CultureInfo.InvariantCulture) : "-");
        F("tempoKademeTutma", DevCharacterOps.HoldTier.ToString(CultureInfo.InvariantCulture));
        Mouse ms = Mouse.current;
        F("fareTusu", ms != null && (ms.leftButton.isPressed || ms.rightButton.isPressed) ? "BASILI" : "bos");
        Keyboard kb = Keyboard.current;
        F("klavyeTusu", kb != null && kb.anyKey.isPressed ? "BASILI" : "bos");
        F("girdiTutuluyor", GameplayInputBlock.Blocked ? "evet" : "hayir");
        int n = 0;
        var pos = new List<string>();
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
        {
            if (e == null || e.IsDying) continue;
            n++;
            pos.Add(e.name + "@" + e.transform.position.x.ToString("0.0", CultureInfo.InvariantCulture) + "," + e.transform.position.y.ToString("0.0", CultureInfo.InvariantCulture));
        }
        pos.Sort(StringComparer.Ordinal);
        F("dusman", n + (pos.Count > 0 ? " " + string.Join("|", pos.GetRange(0, Math.Min(4, pos.Count))) : ""));
        return sb.ToString();
    }

    /// <summary>Iki ozet arasinda farkli alanlar ("alan: kayit -> tekrar"); fark yoksa bos.</summary>
    public static string StartDiff(string recorded, string replayed)
    {
        if (string.IsNullOrEmpty(recorded) || string.IsNullOrEmpty(replayed)) return "";
        string[] a = recorded.Split(';'), b = replayed.Split(';');
        var d = new List<string>();
        for (int i = 0; i < a.Length && i < b.Length; i++)
            if (a[i] != b[i] && a[i].Length > 0) d.Add(a[i].Replace("=", ": ") + " -> " + b[i].Substring(b[i].IndexOf('=') + 1));
        return string.Join(" · ", d);
    }

    private static void StartCapture()
    {
        capture.Clear();
        captureSource.Clear();
        captureStart = Time.time;
        capturing = true;
        if (!listening) { CombatCore.AddFactListener(OnFact); listening = true; }
    }

    private static void OnFact(CombatFact f)
    {
        if (!capturing || !f.IsPrimary || capture.Count >= 4096) return;
        capture.Add(f.kind + "@" + (Time.time - captureStart).ToString("F2", CultureInfo.InvariantCulture));
        captureSource.Add(f.threatId != 0 || f.enemyId != 0 ? "d" : "o");
    }

    /// <summary>Klavye / fare / gamepad olaylari ve kare isaretleri. Isaretin aygiti yoktur (null); elenirse kare kare tekrar
    /// butun olaylari tek karede oynatir.</summary>
    private static bool Filter(InputEventPtr e, InputDevice d)
        => e.type == InputEventTrace.FrameMarkerEvent || d is Keyboard || d is Mouse || d is Gamepad;

    private static IEnumerator RecordRoutine(float seconds, bool fixedDelta, bool thenReplay)
    {
        State = Phase.KayitHazirlik;
        Status = "Kayda hazırlanıyor: tohumlar iğneleniyor, oda yeniden yükleniyor…";
        Progress01 = 0f;
        RunManager run = RunManager.Instance;
        if (!RunRng.ReplaySeed.HasValue) RunRng.ReplaySeed = DevIdentity.NewSeed();
        if (!RunManager.EncounterSeedPin.HasValue) RunManager.EncounterSeedPin = run.EncounterSeed;
        var meta = new DevInputRecordingMeta
        {
            build = BuildInfo.Label,
            created = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            scene = "Gameplay",
            room = run.GetNextRoom().name,
            roomIndex = run.roomsCleared,
            encounterSeed = RunManager.EncounterSeedPin.Value,
            hasReplaySeed = true,
            replaySeed = RunRng.ReplaySeed.Value,
            fixedDelta = fixedDelta ? FixedStep : 0f,
            seconds = seconds,
        };
        DevEventLog.Add(DevEventLog.Cat.Telemetri, "Girdi kaydı başlıyor: " + meta.room + ", karşılaşma " + meta.encounterSeed + ", tekrar " + meta.replaySeed
                                                    + (fixedDelta ? ", sabit adım 1/60" : ""));
        SetFixed(meta.fixedDelta);
        ClosePanel();
        yield return ReloadAndAnchor();
        if (abort) { Finish("Kayıt iptal: " + Status); yield break; }

        var t = new InputEventTrace(1 << 20, growBuffer: true) { recordFrameMarkers = true, onFilterEvent = Filter };
        meta.startState = StartSnapshot();
        StartCapture();
        t.Enable();
        State = Phase.Kayit;
        int startFrame = Time.frameCount;
        float startTime = Time.time;
        int targetFrames = Mathf.RoundToInt(seconds / FixedStep);
        while (!abort)
        {
            yield return null;
            int frames = Time.frameCount - startFrame;
            float elapsed = Time.time - startTime;
            Progress01 = fixedDelta ? frames / (float)targetFrames : elapsed / seconds;
            Status = "KAYIT: " + elapsed.ToString("0.0", CultureInfo.InvariantCulture) + " / " + seconds.ToString("0.0", CultureInfo.InvariantCulture) + " sn · " + t.eventCount + " olay";
            if (fixedDelta ? frames >= targetFrames : elapsed >= seconds) break;
        }
        t.Disable();
        capturing = false;
        meta.frames = Time.frameCount - startFrame;
        meta.events = t.eventCount;
        meta.facts = new List<string>(capture);
        meta.factSources = new List<string>(captureSource);
        bool aborted = abort;
        if (aborted && t.eventCount == 0) { t.Dispose(); Finish("Kayıt iptal: " + Status); yield break; }
        trace?.Dispose();
        trace = t;
        Meta = meta;
        LastReport = null;
        LastReportText = "";
        Finish((aborted ? "Kayıt erken kesildi" : "Kayıt bitti") + ": " + meta.frames + " kare, " + meta.events + " girdi olayı, " + meta.facts.Count + " birincil olgu.");
        // Ayni karede baslatilir: arada IsBusy false gorunen bir kare kalmasin (izleyen arac kaydi bitmis sanmasin).
        if (thenReplay && !aborted && !StartReplay(out string why)) Status = "Tekrar başlamadı: " + why;
    }

    private static IEnumerator ReplayRoutine()
    {
        State = Phase.TekrarHazirlik;
        Status = "Tekrara hazırlanıyor: aynı tohumlar, oda yeniden yükleniyor…";
        Progress01 = 0f;
        ApplySeeds(Meta);
        SetFixed(Meta.fixedDelta);
        ClosePanel();
        // Gercek aygitlar (ve test donaniminin sanal aygitlari) sahne yuklenmeden ONCE kapatilir: yoksa yukleme ve capa
        // karelerinde gelen / tutulan girdi (kaydin sonundaki tik, yurume tuslari) tekrar baslamadan saldiri ya da hareket baslatir.
        if (BlockLiveInput)
        {
            disabledDevices.Clear();
            foreach (InputDevice d in InputSystem.devices)
                if (d.enabled && (d is Keyboard || d is Mouse || d is Gamepad)) disabledDevices.Add(d);
            foreach (InputDevice d in disabledDevices) InputSystem.DisableDevice(d);
        }
        yield return ReloadAndAnchor();
        if (abort) { Finish("Tekrar iptal: " + Status); yield break; }

        // Dalga gec dogduysa kayit anindaki dusman listesi tekrar baslangicinda henuz yok: girdi vermeden (aygitlar hala kapali) bekle.
        rosterWaitSeconds = 0f;
        rosterWaitMatched = string.IsNullOrEmpty(Meta.startState);
        if (!rosterWaitMatched)
        {
            string wantRoster = RosterOf(Meta.startState);
            float t0 = Time.realtimeSinceStartup;
            while (true)
            {
                string haveRoster = RosterOf(StartSnapshot());
                if (haveRoster == wantRoster) { rosterWaitMatched = true; break; }
                // Fazla dusman varsa beklemek eksilmeyi getirmez; yalniz eksik sayida iken bekle.
                if (RosterCount(haveRoster) > RosterCount(wantRoster)) break;
                if (Time.realtimeSinceStartup - t0 >= RosterWaitMax || abort) break;
                yield return null;
            }
            rosterWaitSeconds = Time.realtimeSinceStartup - t0;
            if (abort) { Finish("Tekrar iptal: " + Status); yield break; }
        }

        ReplayedFacts.Clear();
        replayStartState = StartSnapshot();
        StartCapture();
        replayFinished = false;
        controller = trace.Replay();
        if (BlockLiveInput)
        {
            controller.WithAllDevicesMappedToNewInstances();
        }
        controller.OnFinished(() => replayFinished = true);
        if (ByTimestamps) controller.PlayAllEventsAccordingToTimestamps();
        else controller.PlayAllFramesOneByOne();
        State = Phase.Tekrar;
        int startFrame = Time.frameCount;
        float startTime = Time.time;
        bool fixedDelta = Meta.fixedDelta > 0f;
        while (!abort)
        {
            yield return null;
            if (BlockLiveInput) PairReplayDevices();
            SampleReplayInput();
            int frames = Time.frameCount - startFrame;
            float elapsed = Time.time - startTime;
            Progress01 = fixedDelta ? frames / (float)Mathf.Max(1, Meta.frames) : elapsed / Mathf.Max(0.01f, Meta.seconds);
            Status = "TEKRAR: " + elapsed.ToString("0.0", CultureInfo.InvariantCulture) + " / " + Meta.seconds.ToString("0.0", CultureInfo.InvariantCulture) + " sn"
                     + (replayFinished ? " · girdi bitti" : " · olay " + controller.position);
            // Pencere kayitla ayni: sabit adimda ayni kare sayisi, degilse ayni oyun suresi.
            if (fixedDelta ? frames >= Meta.frames : elapsed >= Meta.seconds) break;
        }
        capturing = false;
        ReplayedFacts.AddRange(capture);
        bool aborted = abort;
        string diag = ReplayDiagnostics();
        ReleaseDevices();
        if (aborted) { Finish("Tekrar kesildi: " + Status + " (rapor yazılmadı)."); yield break; }
        DevReplayDiff.Report r = DevReplayDiff.Compare(Meta.facts, ReplayedFacts, Tolerance);
        LastReport = r;
        LastReportText = ReportText(r, replayFinished) + "\n" + StartCause(r) + "\n" + diag;
        DevEventLog.Add(DevEventLog.Cat.Telemetri, "Tekrar sapma raporu: " + LastReportText.Replace('\n', ' '));
        Finish("Tekrar bitti. " + (r.Identical ? "Olgu dizileri aynı." : "Sapma var: sıra #" + (r.firstDivergence + 1) + "."));
    }

    /// <summary>Baslangic durumu farki ve ilk sapan olgunun kaynagi (oyuncu eylemi mi dusman tehdidi mi).</summary>
    private static string StartCause(DevReplayDiff.Report r)
    {
        string diff = StartDiff(Meta.startState, replayStartState);
        var sb = new StringBuilder("Başlangıç durumu: ");
        if (!string.IsNullOrEmpty(Meta.startState))
            sb.Append("[düşman listesi beklemesi ").Append(rosterWaitSeconds.ToString("0.00", CultureInfo.InvariantCulture)).Append(" sn, ")
              .Append(rosterWaitMatched ? "eşleşti" : "eşleşmedi, yine de başlatıldı").Append("] ");
        sb.Append(string.IsNullOrEmpty(Meta.startState) ? "kayıtta özet yok (eski kayıt)" : diff.Length == 0 ? "kayıt ve tekrar aynı" : "FARKLI → " + diff);
        if (!r.Identical && r.firstDivergence >= 0)
        {
            string rs = r.firstDivergence < Meta.factSources.Count ? Meta.factSources[r.firstDivergence] : "?";
            string ps = r.firstDivergence < captureSource.Count ? captureSource[r.firstDivergence] : "?";
            sb.Append("\nİlk sapan olgunun kaynağı: kayıt ").Append(rs == "d" ? "düşman tehdidi" : rs == "o" ? "oyuncu eylemi" : "—")
              .Append(" / tekrar ").Append(ps == "d" ? "düşman tehdidi" : ps == "o" ? "oyuncu eylemi" : "—");
        }
        return sb.ToString();
    }

    public static string ReportText(DevReplayDiff.Report r, bool inputFinished)
    {
        var sb = new StringBuilder();
        sb.Append("Kayıt ").Append(r.recorded).Append(" olgu · tekrar ").Append(r.replayed).Append(" olgu · eşleşen ").Append(r.matched)
          .Append(" · en büyük zaman kayması ").Append(r.maxTimeDrift.ToString("0.00", CultureInfo.InvariantCulture)).Append(" sn (eşik ")
          .Append(Tolerance.ToString("0.00", CultureInfo.InvariantCulture)).Append(" sn)\n");
        if (r.Identical) sb.Append("Sapma yok: iki dizi tür ve sıra olarak aynı, zaman farkı eşik içinde.\n");
        else sb.Append("İlk sapma: sıra #").Append(r.firstDivergence + 1).Append(" · kayıt '").Append(r.recordedAt).Append("' / tekrar '").Append(r.replayedAt).Append("'\n");
        if (!inputFinished) sb.Append("Not: pencere bittiğinde kayıttaki girdinin hepsi oynatılmamıştı.\n");
        sb.Append("Tam belirlenimcilik iddiası yok: fizik, kare süresi, AI zamanlaması ve editörün ek girdi güncellemeleri sapabilir; rapor yalnız iki olgu dizisini karşılaştırır.");
        return sb.ToString();
    }

    private static readonly HashSet<InputDevice> pairedReplay = new HashSet<InputDevice>();

    private static int diagFrames, diagKeyFrames, diagClickFrames, diagMoveFrames, diagMouseUpdates;
    private static double diagMouseLast;

    private static void SampleReplayInput()
    {
        if (controller == null) return;
        diagFrames++;
        foreach (InputDevice d in controller.createdDevices)
        {
            if (d is Keyboard k && k.anyKey.isPressed) diagKeyFrames++;
            if (d is Mouse m)
            {
                if (m.leftButton.isPressed) diagClickFrames++;
                if (m.lastUpdateTime != diagMouseLast) { diagMouseUpdates++; diagMouseLast = m.lastUpdateTime; }
            }
        }
        UnityEngine.InputSystem.PlayerInput pi = UnityEngine.Object.FindAnyObjectByType<UnityEngine.InputSystem.PlayerInput>();
        InputAction move = pi != null && pi.actions != null ? pi.actions.FindAction("Move") : null;
        if (move != null && move.ReadValue<Vector2>().sqrMagnitude > 0.01f) diagMoveFrames++;
    }

    /// <summary>Tani satiri: tekrarin aygitlari, oynatilan olay sayisi ve oyuncunun girdi kullanicisinin aygitlari.</summary>
    private static string ReplayDiagnostics()
    {
        var sb = new StringBuilder("Tanı: ");
        int recClicks = 0, recMouse = 0;
        if (trace != null)
            foreach (InputEventPtr e in trace)
            {
                if (!(InputSystem.GetDeviceById(e.deviceId) is Mouse m) || !(e.IsA<StateEvent>() || e.IsA<DeltaStateEvent>())) continue;
                recMouse++;
                if (m.leftButton.ReadValueFromEvent(e, out float v) && v > 0.5f) recClicks++;
            }
        sb.Append("kayıtta fare olayı ").Append(recMouse).Append(" (sol basılı ").Append(recClicks).Append(") · ");
        sb.Append("kare ").Append(diagFrames).Append(" · tuşlu kare ").Append(diagKeyFrames).Append(" · tıklamalı kare ").Append(diagClickFrames)
          .Append(" · Move okunan kare ").Append(diagMoveFrames).Append(" · fare güncellenen kare ").Append(diagMouseUpdates).Append(" · ");
        diagFrames = diagKeyFrames = diagClickFrames = diagMoveFrames = diagMouseUpdates = 0;
        int created = 0;
        if (controller != null)
        {
            foreach (InputDevice d in controller.createdDevices) { created++; sb.Append(d.name).Append(d.enabled ? "" : "(kapalı)").Append(' '); }
            sb.Append("· oluşturulan aygıt ").Append(created).Append(" · oynatılan olay ").Append(controller.position).Append('/').Append(trace != null ? trace.eventCount : 0);
        }
        UnityEngine.InputSystem.PlayerInput pi = UnityEngine.Object.FindAnyObjectByType<UnityEngine.InputSystem.PlayerInput>();
        if (pi != null && pi.user.valid)
        {
            sb.Append(" · oyuncu aygıtları:");
            foreach (InputDevice d in pi.user.pairedDevices) sb.Append(' ').Append(d.name);
            sb.Append(" · şema ").Append(pi.currentControlScheme ?? "-");
        }
        else sb.Append(" · PlayerInput yok");
        return sb.ToString();
    }

    /// <summary>
    /// Tekrarin olusturdugu gecici aygitlar oyuncunun PlayerInput kullanicisina eslenir ve "current" yapilir; yoksa
    /// PlayerInput (gercek aygitlara esli) bu olaylari okumaz ve Mouse.current ile nisan alan kod gercek fareye bakar.
    /// </summary>
    private static void PairReplayDevices()
    {
        if (controller == null) return;
        UnityEngine.InputSystem.PlayerInput pi = UnityEngine.Object.FindAnyObjectByType<UnityEngine.InputSystem.PlayerInput>();
        foreach (InputDevice d in controller.createdDevices)
        {
            if (d == null || !d.added) continue;
            d.MakeCurrent();
            if (pi == null || !pi.user.valid || pairedReplay.Contains(d)) continue;
            UnityEngine.InputSystem.Users.InputUser.PerformPairingWithDevice(d, pi.user);
            pairedReplay.Add(d);
        }
    }

    private static void ReleaseDevices()
    {
        pairedReplay.Clear();
        if (controller != null)
        {
            try { controller.Dispose(); } catch (Exception e) { Debug.LogException(e); }
            controller = null;
        }
        foreach (InputDevice d in disabledDevices)
            if (d != null && d.added && !d.enabled) InputSystem.EnableDevice(d);
        disabledDevices.Clear();
    }

    private static void Finish(string status)
    {
        capturing = false;
        ReleaseDevices();
        ReleaseFixed();
        RestorePanel();
        State = Phase.Bos;
        Progress01 = 0f;
        Status = status;
        abort = false;
        DevEventLog.Add(DevEventLog.Cat.Telemetri, status);
    }

    /// <summary>Kosucu yok olurken / cikista: aygitlari ve sabit adimi geri ver.</summary>
    internal static void EmergencyCleanup()
    {
        capturing = false;
        if (trace != null && trace.enabled) trace.Disable();
        ReleaseDevices();
        ReleaseFixed();
        State = Phase.Bos;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        runner = null;
    }
}

/// <summary>DevInputReplay'in eşyordam taşıyıcısı ve küçük durum göstergesi (sağ üst).</summary>
public sealed class DevInputReplayRunner : MonoBehaviour
{
    private void OnDestroy() => DevInputReplay.EmergencyCleanup();
    private void OnApplicationQuit() => DevInputReplay.EmergencyCleanup();

    private void OnGUI()
    {
        if (!DevInputReplay.IsBusy) return;
        DevGui.Ensure();
        var r = new Rect(Screen.width - 430, 8, 420, 66);
        GUI.DrawTexture(r, DevGui.Background);
        GUILayout.BeginArea(new Rect(r.x + 8, r.y + 4, r.width - 16, r.height - 8));
        GUILayout.Label(DevInputReplay.Status, DevGui.Body);
        GUILayout.BeginHorizontal();
        GUILayout.Label("%" + Mathf.RoundToInt(Mathf.Clamp01(DevInputReplay.Progress01) * 100f), DevGui.Small, GUILayout.Width(50));
        if (GUILayout.Button("Durdur", DevGui.Button, GUILayout.Width(80))) DevInputReplay.Stop();
        GUILayout.Label(DevInputReplay.State == DevInputReplay.Phase.Kayit ? "Not: Durdur tıklaması da kayda girebilir." : "", DevGui.Small);
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }
}
#endif
