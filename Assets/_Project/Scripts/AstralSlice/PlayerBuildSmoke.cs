// K51: derleme yoklamasi Developer Mode test altyapisinin parcasidir; yalniz editorde, development build'de ve
// TB_SMOKE simgeli test build'inde derlenir (PlayerBuildSmokeRules.BuildDefine). Normal yayin build'inde bu dosya
// derlenmez: "-tbSmoke" bayragini okuyan kod yoktur, oyun normal acilir.
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Oyun derlemesi yoklamasi: yalniz test build'inde derlenir (dosyanin basindaki kosul) ve yalniz "-tbSmoke DOSYA" komut
/// satiri bayragiyla calisir; arayuz acmadan, komut satirindan surulur (normal oyunda hic kurulmaz).
/// Menu -> Hub (Duran Saniye) -> Gameplay (Astral oda) gecer, yeni gorunumun derlemede acildigini, hatalari ve kareleri
/// yazar, oyundan cikar.
///
/// KAYIT: bayrak varsa ilk sahne yuklenmeden once (BeforeSceneLoad) SaveSandbox acilir. SaveManager ancak bir sahneyle
/// uyanir, yani yalitim ilk Load/Save'den once kurulmustur: oyuncunun kaydi okunmaz ve yazilmaz, yoklama sabit deneme
/// profiliyle (temiz kayit) bellekte calisir. Yalitim dogrulanamazsa ya da cikti dosyasi kayit klasorunu gosteriyorsa
/// yoklama HIC calismaz (cikis 4). Gercek kayit klasorunun parmak izi yoklamadan once ve sonra karsilastirilir.
/// SaveSandbox acikken RouteFlow ortak bolumu uygulamaz: yoklanan oda Gameplay sahnesinin kendi listesinin ilk odasidir.
///
/// SONUC: PlayerBuildSmokeRules. Cikis kodu 0 basarili, 2 basarisiz, 3 olculemedi (zaman asimi), 4 yalitim yok. Cikti
/// dosyasinin ilk satiri "ok=True/False"; ardindan sonuc, kalan ve olculemeyen adimlar, degerler, "hata=N" ve hatalar.
/// </summary>
public sealed class PlayerBuildSmoke : MonoBehaviour
{
    private const string Flag = "-tbSmoke";
    /// <summary>Butun beklemelerin toplamindan (~110 sn) uzun: yoklama takilirsa (or. rutinde istisna) rapor yazilip cikilir.</summary>
    private const float WatchdogSeconds = 240f;

    private static string requested;  // bayragin verdigi cikti dosyasi (bayrak yoksa null)
    private static string saveDir;    // oyunun gercek kayit klasoru
    private static string saveBefore; // ilk sahneden onceki parmak izi (null: okunamadi)

    private string outPath;
    private float startedAt;
    private bool reached;  // son Wait kosulu suresi icinde olustu mu
    private bool finished;
    private readonly List<string> errors = new List<string>();
    private readonly Dictionary<string, object> checks = new Dictionary<string, object>();
    private readonly Dictionary<string, PlayerBuildSmokeRules.StepResult> steps = new Dictionary<string, PlayerBuildSmokeRules.StepResult>();

    // Ilk sahnenin Awake'lerinden once: SaveManager henuz hicbir sahnede uyanmadi (SaveSandbox.Enter sozlesmesi).
    // SaveSandbox kendi sifirlamasini SubsystemRegistration'da yapar; o asama bundan once biter.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Isolate()
    {
        requested = null;
        if (Application.isEditor) return;
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, Flag);
        if (i < 0 || i + 1 >= args.Length) return;
        requested = args[i + 1];
        Debug.Log("[Smoke] Yoklama acik (test build'i): " + requested); // Player.log'da test build'inin izi
        SaveSandbox.Enter();
        saveDir = RealSaveDirectory();
        saveBefore = Fingerprint(saveDir);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (requested == null) return;
        if (PlayerBuildSmokeRules.IsInside(requested, saveDir))
        {
            // Rapor ve kareler kayit klasorune yazilmaz; neden yalniz Player.log'a duser.
            Debug.LogError("[Smoke] Cikti dosyasi kayit klasorunun icinde; yoklama calismadi: " + requested);
            Application.Quit(PlayerBuildSmokeRules.ExitCode(PlayerBuildSmokeRules.Verdict.YalitimYok));
            return;
        }
        var go = new GameObject("PlayerBuildSmoke");
        DontDestroyOnLoad(go);
        PlayerBuildSmoke smoke = go.AddComponent<PlayerBuildSmoke>();
        smoke.outPath = requested;
        if (!Isolated()) smoke.Finish(); // gercek kayitla acilmis oturum: hicbir sahneye gecilmez
    }

    /// <summary>Yalitim acik ve (uyandiysa) SaveManager deneme profiliyle calisiyor.</summary>
    private static bool Isolated() =>
        SaveSandbox.Active && (SaveManager.Instance == null || SaveManager.Instance.IsSandboxed);

    private void Awake()
    {
        startedAt = Time.realtimeSinceStartup;
        // Beklemeler gercek zamanla olculur: pencere odagi kaybedince oyun dursaydi adimlar bosuna "olculemedi" yazilirdi.
        Application.runInBackground = true;
    }

    private void OnEnable() => Application.logMessageReceived += OnLog;
    private void OnDisable() => Application.logMessageReceived -= OnLog;

    private void OnLog(string msg, string stack, LogType type)
    {
        if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && errors.Count < 40) errors.Add(type + ": " + msg);
        if (msg.StartsWith("[Astral] Yeni gorunum acilmadi")) errors.Add(msg);
    }

    private void Update()
    {
        if (finished || Time.realtimeSinceStartup - startedAt < WatchdogSeconds) return;
        checks["bekci"] = "sure doldu";
        Finish();
    }

    private IEnumerator Start()
    {
        if (finished) yield break;
        yield return Wait(() => SceneManager.GetActiveScene().name == "MainMenu", 20);
        checks["menu"] = SceneManager.GetActiveScene().name;
        Step("menu", reached, true);
        checks["gorunumSecili"] = AstralGameplayLook.Wanted;
        yield return Shot("1_menu");

        SceneManager.LoadScene("Hub");
        yield return Wait(() => HubManager.Instance != null && GameObject.FindGameObjectWithTag("Player") != null, 30);
        bool hub = reached;
        Step("hub", hub, true);
        if (!Isolated()) { Finish(); yield break; } // SaveManager Hub'da uyanir: deneme profiliyle uyanmadiysa devam edilmez
        yield return Seconds(3f);
        bool duranSaniye = AstralHub.Current != null && AstralHub.Current.Modern;
        int npc = FindObjectsByType<HubNpc>(FindObjectsSortMode.None).Length;
        checks["hubDuranSaniye"] = duranSaniye;
        checks["hubNpc"] = npc;
        Step("hubDuranSaniye", hub, duranSaniye);
        Step("hubNpc", hub, npc > 0);
        yield return Shot("2_hub");

        SceneManager.LoadScene("Gameplay");
        yield return Wait(() => RoomManager.Instance != null && GameObject.FindGameObjectWithTag("Player") != null, 40);
        bool room = reached;
        Step("oda", room, true);
        yield return Seconds(4f);
        checks["astralOda"] = AstralRoom.Current != null;
        checks["oyunGorunumu"] = AstralGameplayLook.IsOpen;
        Step("astralOda", room, AstralRoom.Current != null);
        Step("oyunGorunumu", room, AstralGameplayLook.IsOpen);
        // Ilk dalga gecikmeli dogabilir: dusman yoksa biraz daha beklenir; yine yoksa adim olculemedi sayilir.
        yield return Wait(() => EnemyBase.ActiveEnemies.Count > 0, 10);
        checks["dusman"] = EnemyBase.ActiveEnemies.Count;
        Step("dusman", room && reached, true);
        yield return Shot("3_oda");
        yield return Seconds(3f);
        yield return Shot("4_oda_sonra");

        checks["fps"] = Mathf.Round(1f / Mathf.Max(0.0001f, Time.smoothDeltaTime));
        Finish();
    }

    private void Step(string name, bool measured, bool passed) => steps[name] = PlayerBuildSmokeRules.Grade(measured, passed);

    /// <summary>Karari verir, raporu yazar ve oyundan cikar. Bir kez calisir (normal bitis, yalitim kaybi ya da bekci).</summary>
    private void Finish()
    {
        if (finished) return;
        finished = true;

        SaveManager save = SaveManager.Instance;
        bool sandboxed = SaveSandbox.Active && save != null && save.IsSandboxed;
        checks["kayitYalitimi"] = sandboxed;
        Step("kayitYalitimi", save != null, sandboxed);
        string after = Fingerprint(saveDir);
        string real = saveBefore == null || after == null ? "olculemedi" : after == saveBefore ? "degismedi" : "DEGISTI";
        checks["gercekKayit"] = real;
        // Parmak izi okunamadiysa yoklama "basarili" sayilmaz (olculemedi); gercek kayit degistiyse yalitim tutmamistir.
        steps["gercekKayit"] = PlayerBuildSmokeRules.Grade(real != "olculemedi", real == "degismedi");

        PlayerBuildSmokeRules.Verdict verdict = PlayerBuildSmokeRules.Decide(steps, errors.Count, Isolated() && real != "DEGISTI");
        int code = PlayerBuildSmokeRules.ExitCode(verdict);
        List<string> lines = PlayerBuildSmokeRules.Header(verdict, steps);
        foreach (var kv in checks) lines.Add(kv.Key + "=" + kv.Value);
        lines.Add("hata=" + errors.Count);
        lines.AddRange(errors);
        try
        {
            File.WriteAllLines(outPath, lines);
        }
        catch (Exception e)
        {
            Debug.LogError("[Smoke] Rapor yazilamadi: " + e.Message);
            if (code == 0) code = PlayerBuildSmokeRules.ExitCode(PlayerBuildSmokeRules.Verdict.Olculemedi);
        }
        Application.Quit(code);
    }

    private IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
        if (tex == null) yield break;
        try
        {
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(outPath) ?? ".", "smoke_" + name + ".png"), tex.EncodeToPNG());
        }
        catch (Exception e)
        {
            Debug.LogError("[Smoke] Kare yazilamadi (" + name + "): " + e.Message); // hata sayisina girer, yoklama surer
        }
        Destroy(tex);
    }

    /// <summary>Kosulu bekler; sure dolarsa sessizce gecmez: reached false kalir ve bagli adimlar olculemedi yazilir.</summary>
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

    /// <summary>Oyunun gercek kayit klasoru (SaveManager'in kendi kurali; izole kopyalarin degistirdigi ad da izlenir).</summary>
    private static string RealSaveDirectory() => SaveManager.RealSaveDirectory;

    /// <summary>Klasordeki dosyalarin adi, boyu ve son yazilma ani; klasor yoksa "yok", okunamazsa null. Yalniz okur.</summary>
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
        catch (Exception)
        {
            return null;
        }
    }
}
#endif
