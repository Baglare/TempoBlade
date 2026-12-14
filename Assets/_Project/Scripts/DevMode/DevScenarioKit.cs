#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>Senaryo cagrisinin (DevScenarioApi.Run) gecici ek girdileri: tohum ve oda. Senaryolar bunu kendi varsayilanindan once okur.</summary>
public static class DevScenarioOverrides
{
    public static int? Seed;
    public static string Room;
    public static void Clear() { Seed = null; Room = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Clear();
}

/// <summary>
/// Senaryo yalitimi. Her senaryo (DevScenarios.Run) baslamadan once bir onceki senaryonun biraktigi gecici durum taban cizgisine
/// geri alinir ve yeni taban cizgisi alinir: kusanilan silah ve dokunulan silahlarin nadirlik/seviyesi, tutulan kademe,
/// test bagisikligi, zaman hizi/duraklatma, gecici denge degerleri, zorlanmis dusman durumlari, dogurulan kukla, ignelenmis tohum,
/// calisan olcum abonelikleri. Boylece sonuc calistirma sirasina bagli olmaz (Fingerprint iki sirada ayni olmali).
/// </summary>
public static class DevScenarioBaseline
{
    private struct WData { public WeaponRarity rarity; public int level; }

    private static bool dirty, restoring;
    private static string lastId = "";
    private static WeaponSO weapon0;
    private static int hold0 = -1;
    private static bool invuln0;
    private static float speed0 = 1f;
    private static bool paused0;
    private static readonly Dictionary<WeaponSO, WData> touched = new Dictionary<WeaponSO, WData>();
    private static WeaponSO pendingEquip;
    private static float pendingEquipUntil;

    public static bool Dirty => dirty;
    public static string LastId => lastId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        dirty = restoring = false; lastId = ""; weapon0 = null; hold0 = -1; invuln0 = false; speed0 = 1f; paused0 = false;
        touched.Clear(); pendingEquip = null;
    }

    /// <summary>Senaryo baslarken: onceki senaryonun izi varsa geri al, sonra yeni taban cizgisini al.</summary>
    public static void Begin(string id)
    {
        if (dirty) Restore("yeni senaryo: " + id);
        PlayerCombat pc = DevPlayer.Combat;
        weapon0 = pc != null ? pc.currentWeapon : null;
        hold0 = DevCharacterOps.HoldTier;
        invuln0 = DevCharacterOps.Invulnerable;
        speed0 = DevTime.Speed;
        paused0 = DevTime.Paused;
        touched.Clear();
        lastId = id;
        dirty = true;
    }

    /// <summary>Silah verisi yazilmadan once cagrilir (DevCharacterOps): ozgun nadirlik ve seviye bir kez saklanir.</summary>
    internal static void NoteWeaponWrite(WeaponSO w)
    {
        if (!dirty || restoring || w == null || touched.ContainsKey(w)) return;
        SaveManager sm = SaveManager.Instance;
        if (sm == null || sm.data == null) return;
        touched[w] = new WData { rarity = WeaponProgressionService.GetWeaponRarity(w), level = sm.data.GetWeaponLevel(WeaponKeyResolver.KeyOf(w)) };
    }

    /// <summary>Taban cizgisine don: senaryonun biraktigi gecici durumlar silinir. Test oturumu yoksa yalniz yerel durum sifirlanir.</summary>
    public static void Restore(string why)
    {
        if (!dirty) return;
        dirty = false;
        restoring = true;
        try
        {
            DevCombatScenarios.Stop();
            DevCharacterOps.SetEnemyScenarioPlayer(false);
            DevInvestigations.StopAll();
            DevScenarioGuard.Reset();
            DevScenarioOverrides.Clear();
            DevForced.ReleaseAll(null);
            DevDummy.ClearSpawned();
            DevTuning.RevertAll();
            DevEncounter.ClearSeedPin();
            if (DevSession.IsTest)
            {
                DevCharacterOps.SetHoldTier(hold0, out _);
                if (DevCharacterOps.Invulnerable != invuln0) DevCharacterOps.SetInvulnerable(invuln0, out _);
                if (!Mathf.Approximately(DevTime.Speed, speed0)) DevTime.SetSpeed(speed0, out _);
                if (DevTime.Paused != paused0) DevTime.SetPaused(paused0, out _);
                foreach (KeyValuePair<WeaponSO, WData> kv in touched)
                {
                    DevCharacterOps.SetRarity(kv.Key, kv.Value.rarity, out _);
                    DevCharacterOps.SetLevel(kv.Key, kv.Value.level, out _);
                }
                PlayerCombat pc = DevPlayer.Combat;
                if (weapon0 != null && pc != null && pc.currentWeapon != weapon0)
                {
                    // Senaryo iptal edildi: suren saldiri beklenmez, silah dogrudan (oyunun kendi EquipWeapon yolu) geri verilir.
                    pc.EquipWeapon(weapon0);
                    WeaponKitController kit = DevPlayer.Kit;
                    if (kit != null) kit.ResolveNow();
                    if (pc.currentWeapon != weapon0) { pendingEquip = weapon0; pendingEquipUntil = Time.realtimeSinceStartup + 4f; }
                }
            }
            DevEventLog.Add(DevEventLog.Cat.Dev, "Senaryo taban cizgisine donuldu (" + why + "; onceki: " + lastId + ")");
        }
        finally { restoring = false; touched.Clear(); }
    }

    internal static void Tick()
    {
        if (pendingEquip == null) return;
        if (Time.realtimeSinceStartup > pendingEquipUntil || !DevSession.IsTest) { pendingEquip = null; return; }
        PlayerCombat pc = DevPlayer.Combat;
        if (pc == null || pc.currentWeapon == pendingEquip) { pendingEquip = null; return; }
        if (DevCharacterOps.EquipWeapon(pendingEquip, out _)) pendingEquip = null;
    }

    /// <summary>Senaryo kurulum durumunun parmak izi (iki calistirma sirasinin ayni olmasi icin karsilastirilir).</summary>
    public static string Fingerprint()
    {
        var sb = new StringBuilder();
        void F(string k, string v) { sb.Append(k).Append('=').Append(v).Append(';'); }
        PlayerCombat pc = DevPlayer.Combat;
        WeaponSO w = pc != null ? pc.currentWeapon : null;
        F("silah", w != null ? WeaponKeyResolver.KeyOf(w) : "-");
        SaveManager sm = SaveManager.Instance;
        if (w != null && sm != null && sm.data != null)
        {
            F("nadirlik", WeaponProgressionService.GetWeaponRarity(w).ToString());
            F("seviye", sm.data.GetWeaponLevel(WeaponKeyResolver.KeyOf(w)).ToString(CultureInfo.InvariantCulture));
        }
        F("tutulanKademe", DevCharacterOps.HoldTier.ToString(CultureInfo.InvariantCulture));
        F("bagisiklik", DevCharacterOps.Invulnerable ? "acik" : "kapali");
        F("hiz", DevTime.Speed.ToString("0.##", CultureInfo.InvariantCulture));
        F("duraklatma", DevTime.Paused ? "evet" : "hayir");
        F("gecicidenge", DevTuning.Ledger.Modified().Count.ToString(CultureInfo.InvariantCulture));
        F("karsilasmaTohumu", RunManager.EncounterSeedPin.HasValue ? RunManager.EncounterSeedPin.Value.ToString(CultureInfo.InvariantCulture) : "yok");
        F("tekrarTohumu", RunRng.ReplaySeed.HasValue ? RunRng.ReplaySeed.Value.ToString(CultureInfo.InvariantCulture) : "yok");
        F("kukla", DevDummy.Spawned.Count.ToString(CultureInfo.InvariantCulture));
        F("zorlama", DevForced.All.Count.ToString(CultureInfo.InvariantCulture));
        F("senaryoCalisiyor", (DevCombatScenarios.Running ? "evet" : "hayir"));
        return sb.ToString();
    }
}

/// <summary>
/// Senaryo bekcisi. Senaryo calisirken oyunu durduran bekleme durumlarini oyuncunun mesru yoluyla kapatir ve gunluge yazar
/// (Donan Saniye: Esc yolu DonanSaniye.Skip; duraklatma menusu: ResumeGame). Kapatilamayan durumlar (olum ekrani, form secimi,
/// hikaye penceresi, bilinmeyen) 3 sn sonra "stalled: neden" olarak bildirilir; senaryo sessizce asili kalmaz.
/// </summary>
public static class DevScenarioGuard
{
    public static string Watching { get; private set; } = "";
    public static string Stalled { get; private set; } = "";
    public static int Closed { get; private set; }
    public static readonly List<string> ClosedLog = new List<string>();
    private static float until, pausedSince = -1f;
    private static bool hooked;
    public const float StallSeconds = 3f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Watching = ""; Stalled = ""; Closed = 0; ClosedLog.Clear(); until = 0f; pausedSince = -1f; hooked = false; }

    public static void Reset() { Watching = ""; Stalled = ""; pausedSince = -1f; until = 0f; }

    /// <summary>Senaryo suresince izle (gercek saniye).</summary>
    public static void Watch(string id, float realSeconds)
    {
        Watching = id; Stalled = ""; pausedSince = -1f;
        until = Time.realtimeSinceStartup + Mathf.Max(5f, realSeconds);
        Closed = 0; ClosedLog.Clear();
        if (!hooked) { hooked = true; }
        DevEncounter.Runner.Ticked -= Tick; DevEncounter.Runner.Ticked += Tick;
    }

    /// <summary>Senaryo govdelerinin kendi dongusunden (Wrap) de cagrilabilir: true = bir bekleme kapatildi.</summary>
    public static bool Handle(string id)
    {
        if (DonanSaniye.Active)
        {
            DonanSaniye.Skip();
            Note(id, "Donan Saniye açıldı; Esc yoluyla kapatıldı");
            return true;
        }
        PauseManager pm = PauseManager.Instance;
        if (pm != null && pm.IsMenuOpen)
        {
            pm.ResumeGame();
            Note(id, "duraklatma menüsü açıktı; kapatıldı");
            return true;
        }
        return false;
    }

    private static void Note(string id, string text)
    {
        Closed++;
        string line = text + " (" + id + ")";
        if (ClosedLog.Count < 32) ClosedLog.Add(line);
        DevEventLog.Add(DevEventLog.Cat.Dev, "Senaryo beklemesi: " + line);
    }

    /// <summary>Calisan bekleme nedeni (oyun duruyor ama bilinen kapatma yolu yok); yoksa bos.</summary>
    public static string WaitReason()
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.GameOver) return "oyuncu öldü (Savaşın Yankıları ekranı)";
        if (FormChoiceUI.Instance != null && FormChoiceUI.Instance.IsShowing) return "form seçim ekranı açık";
        if (StoryPanelUI.Instance != null && StoryPanelUI.Instance.IsShowing) return "hikâye penceresi açık";
        if (ModalUIManager.HasOpenModal) return "pencere açık: " + ModalUIManager.CurrentModalId;
        if (GamePause.IsPaused && !DevTime.Paused) return "oyun durdurulmuş (GamePause sahibi bilinmiyor)";
        return "";
    }

    internal static void Tick()
    {
        DevScenarioBaseline.Tick();
        if (DevCharacterOps.KeepHealthy) DevCharacterOps.Tick(); // can doldurma: panel kapaliyken de her karede
        if (Watching.Length == 0 || Time.realtimeSinceStartup > until) return;
        if (!DevSession.IsTest) return;
        if (Handle(Watching)) { pausedSince = -1f; return; }
        bool frozen = Time.timeScale == 0f && !DevTime.Paused;
        string why = frozen || GamePause.IsPaused ? WaitReason() : "";
        if (why.Length == 0 && frozen) why = "oyun hızı 0 (neden bilinmiyor)";
        if (why.Length == 0) { pausedSince = -1f; return; }
        if (pausedSince < 0f) pausedSince = Time.realtimeSinceStartup;
        if (Stalled.Length == 0 && Time.realtimeSinceStartup - pausedSince >= StallSeconds)
        {
            Stalled = "stalled: " + why;
            DevEventLog.Add(DevEventLog.Cat.Dev, "Senaryo " + Watching + " " + Stalled);
        }
    }
}

public sealed class DevScenarioRunResult
{
    public string id = "", room = "", startMessage = "", status = "", stalled = "", targetType = "", setupFingerprint = "";
    public int? seed;
    public float requestedSeconds, elapsedSeconds;
    public bool started, completed;
    public int closedWaits;
    public override string ToString()
        => id + " seed=" + (seed.HasValue ? seed.Value.ToString() : "-") + " " + elapsedSeconds.ToString("0.0") + "/" + requestedSeconds.ToString("0.0") + " sn"
           + (stalled.Length > 0 ? " " + stalled : "") + (closedWaits > 0 ? " kapatılan bekleme " + closedWaits : "") + "\n" + status;
}

public struct DevTrapperSweepResult
{
    public string room;
    public int seed;
    public string position;      // "varsayilan" ya da (x,y)
    public float seconds;        // olculen pencere (gercek sn)
    public bool ready;           // oda kuruldu ve tuzakci izlendi
    public int trappers, alive, samples, goalChanges;
    public int episodes, oscillations, still, nearOwnTrap;
    public float stuckSeconds;        // takili pencere ornekleri x 0,2 sn (tum tuzakcilar toplami)
    public float maxStuckRunSeconds;  // en uzun kesintisiz takilma
    public float idleIntentSeconds;   // gitmek istedigi halde ornekler arasi ~yer degistirmedigi sure
    public string lastEpisode;        // son takilma satiri (konum, hedef, en yakin kendi tuzagi)
    public string lastPositions;      // her tuzakcinin son ~2 sn konum izi
    public string stalled;            // "stalled: ..." ya da bos
    public bool forcedSpawn;          // dogal tuzakci dogmadi, oyuncunun yanina doguruldu
    public string note;
    public bool Stuck => episodes > 0;
    public override string ToString()
        => room + " seed " + seed + " @" + position + " " + seconds.ToString("0") + " sn: tuzakçı " + trappers + " (canlı " + alive + "), takılma " + episodes
           + " (salınım " + oscillations + ", kıpırtısız " + still + ", tuzak yanı " + nearOwnTrap + "), takılı " + stuckSeconds.ToString("0.0") + " sn (en uzun " + maxStuckRunSeconds.ToString("0.0")
           + "), niyetli durgun " + idleIntentSeconds.ToString("0.0") + " sn" + (forcedSpawn ? " [zorlanmış doğum]" : "") + (stalled.Length > 0 ? " " + stalled : "")
           + " · örnek " + samples + (string.IsNullOrEmpty(note) ? "" : " · not: " + note)
           + (episodes > 0 ? "\n  son takılma: " + lastEpisode : "") + "\n  son konumlar: " + lastPositions;
}

/// <summary>
/// Diger kismi (partial) MK senaryolarindan cagrilacak genel olcum yardimcilari (Developer Mode test oturumu gerekir).
///   yield return DevScenarioApi.Run("K13-sovalye", 1313, 12f, result);     // result.status = durum satiri
///   yield return DevScenarioApi.TrapperSweep(rooms, seeds, 45f, positions, list);
/// </summary>
public static class DevScenarioApi
{
    public static bool Ready(out string why)
    {
        if (!DevSession.IsTest) { why = "test oturumu yok"; return false; }
        why = "";
        return true;
    }

    /// <summary>
    /// Adli senaryoyu (DevScenarios.All) baslatir, kurulum bitince verilen sure (gercek sn; seconds &lt;= 0: savas senaryosu
    /// kendi bitene kadar, en cok 90 sn) bekler, durum satirini ve olcumu result'a yazar. seed/room: senaryonun varsayilanini ezer
    /// (yalniz oda kuran senaryolar: M03, K13, M19). Bekleme durumlari (Donan Saniye vb.) kapatilir; kapatilamazsa result.stalled
    /// "stalled: neden" olur ve beklemeden doner. Bitince taban cizgisine donulmez (durum satiri okunabilsin); sonraki senaryo
    /// baslarken ya da DevScenarios.Teardown ile geri alinir.
    /// </summary>
    public static IEnumerator Run(string id, int? seed, float seconds, DevScenarioRunResult result, string room = null)
    {
        result.id = id; result.seed = seed; result.room = room ?? ""; result.requestedSeconds = seconds;
        if (!DevSession.IsTest) { result.startMessage = "test oturumu yok"; yield break; }
        if (DevScenarios.Find(id) == null) { result.startMessage = "Senaryo yok: " + id; yield break; }
        DevScenarioOverrides.Seed = seed;
        DevScenarioOverrides.Room = room;
        string msg = DevScenarios.Run(id);
        result.startMessage = msg;
        DevScenarioOverrides.Clear();
        result.started = true;
        DevScenarioGuard.Watch(id, Mathf.Max(seconds, 20f) + 60f);
        float t0 = Time.realtimeSinceStartup;
        // Kurulum: oda yeniden yukleniyorsa bitmesini bekle.
        yield return null;
        while (DevEncounter.Busy && Time.realtimeSinceStartup - t0 < 45f && DevScenarioGuard.Stalled.Length == 0) yield return null;
        for (int i = 0; i < 10; i++) yield return null; // RoomManager.Start / dalga
        result.setupFingerprint = DevScenarioBaseline.Fingerprint();
        float t1 = Time.realtimeSinceStartup;
        float limit = seconds > 0f ? seconds : 90f;
        while (Time.realtimeSinceStartup - t1 < limit && DevScenarioGuard.Stalled.Length == 0)
        {
            if (seconds <= 0f && !DevCombatScenarios.Running && Time.realtimeSinceStartup - t1 > 1f) break;
            yield return null;
        }
        result.elapsedSeconds = Time.realtimeSinceStartup - t1;
        result.completed = DevScenarioGuard.Stalled.Length == 0;
        result.stalled = DevScenarioGuard.Stalled;
        result.closedWaits = DevScenarioGuard.Closed;
        result.targetType = DevDummy.TargetType;
        Scenario(id, result);
    }

    private static void Scenario(string id, DevScenarioRunResult r)
    {
        DevScenarios.Scenario s = DevScenarios.Find(id);
        try { r.status = s != null && s.status != null ? s.status() : ""; } catch (Exception e) { r.status = "durum hatası: " + e.Message; }
    }

    /// <summary>
    /// M03 Tuzakci taramasi: her oda x tohum x oyuncu konumu icin tuzakci izlenir (takilma tespiti: salinim / kipirtisizlik /
    /// kendi tuzagi yaninda, son konumlar). rooms null: Room_01. positions null: odanin dogus konumu. Oyuncu bagisik tutulur.
    /// Sonuclar results'a eklenir (her kombinasyon bir satir). Bitince taban cizgisine donulur.
    /// </summary>
    public static IEnumerator TrapperSweep(IList<string> rooms, IList<int> seeds, float seconds, IList<Vector2> positions, List<DevTrapperSweepResult> results)
    {
        if (!DevSession.IsTest) { results.Add(new DevTrapperSweepResult { stalled = "test oturumu yok", lastEpisode = "", lastPositions = "" }); yield break; }
        if (rooms == null || rooms.Count == 0) rooms = new[] { "Room_01" };
        int posCount = positions == null || positions.Count == 0 ? 1 : positions.Count;
        DevScenarioBaseline.Begin("M03-sweep");
        foreach (string roomName in rooms)
        {
            foreach (int seed in seeds)
            {
                for (int pi = 0; pi < posCount; pi++)
                {
                    var r = new DevTrapperSweepResult { room = roomName, seed = seed, position = "varsayılan", lastEpisode = "", lastPositions = "—", stalled = "", note = "" };
                    RoomSO room = DevCatalog.FindRoom(roomName);
                    if (room == null) { r.note = "Katalogda oda yok"; results.Add(r); continue; }
                    DevScenarioGuard.Watch("M03-sweep", seconds + 90f);
                    if (!DevInvestigations.TrapperStart(room, seed, out string why)) { r.note = why; results.Add(r); continue; }
                    float t0 = Time.realtimeSinceStartup;
                    yield return null;
                    while ((DevEncounter.Busy || !DevInvestigations.TrapperRoomReady) && Time.realtimeSinceStartup - t0 < 50f && DevScenarioGuard.Stalled.Length == 0) yield return null;
                    for (int i = 0; i < 10; i++) yield return null;
                    DevCharacterOps.SetEnemyScenarioPlayer(true); // dokunulur oyuncu (mermiler isler), can her karede dolar
                    if (positions != null && positions.Count > 0)
                    {
                        Vector2 p = positions[pi];
                        r.position = p.ToString("F1");
                        PlayerCombat pc = DevPlayer.Combat;
                        if (pc != null && EnemyLineOfSightUtility.IsPointNavigable(p, 0.3f))
                        {
                            Rigidbody2D rb = pc.GetComponent<Rigidbody2D>();
                            pc.transform.position = new Vector3(p.x, p.y, pc.transform.position.z);
                            if (rb != null) { rb.position = p; rb.linearVelocity = Vector2.zero; }
                        }
                        else r.note = "konum yürünemez ya da oyuncu yok: oyuncu doğduğu yerde";
                    }
                    float t1 = Time.realtimeSinceStartup;
                    float forceAt = 8f, nextClear = 0f;
                    int cleared = 0;
                    int targetSamples = Mathf.RoundToInt(seconds / 0.2f);
                    // Pencere = CANLI tuzakci ornekleme suresi: tuzakci yoksa once ikinci dalga icin diger dusmanlar odulsuz kaldirilir,
                    // gelmezse zorla doguruldu. En cok 3x sure beklenir.
                    while (DevScenarioGuard.Stalled.Length == 0 && Time.realtimeSinceStartup - t1 < seconds * 3f
                           && DevInvestigations.TrapperMaxSamples() < targetSamples)
                    {
                        DevInvestigations.TrapperTick(); // aboneligin yaninda sweep kendisi de orneklemeyi surer
                        float el = Time.realtimeSinceStartup - t1;
                        if (!DevInvestigations.TrapperHasLiving())
                        {
                            if (el > 1.5f && Time.realtimeSinceStartup > nextClear) { cleared += DevInvestigations.TrapperClearOthers(); nextClear = Time.realtimeSinceStartup + 0.6f; }
                            if (el > forceAt) DevInvestigations.TrapperForceIfNone();
                        }
                        yield return null;
                    }
                    if (cleared > 0) r.note = (r.note + " | trapper aranırken diğer düşmanlar ödülsüz kaldırıldı: " + cleared).Trim(' ', '|');
                    r.seconds = Time.realtimeSinceStartup - t1;
                    r.stalled = DevScenarioGuard.Stalled;
                    DevInvestigations.TrapperSnapshot(ref r);
                    if (r.trappers == 0) r.note = (r.note + " | tuzakçı izlenemedi: " + DevInvestigations.TrapperDiag()).Trim(' ', '|');
                    results.Add(r);
                    DevInvestigations.StopAll();
                }
            }
        }
        DevScenarioBaseline.Restore("M03-sweep bitti");
    }
}
#endif
