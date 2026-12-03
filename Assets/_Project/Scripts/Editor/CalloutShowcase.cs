#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 1C dogrulama ve karsilastirma goruntuleri (yalniz izole kopyada, batchmode, Play Mode). Gameplay sahnesini kaydetmeden acar,
/// dusmanlari kapatir ve: yazi tipi/boy secenekleri, isaret asamasi, Kusursuz/normal Parry cizgisi goruntulerini alir;
/// iki yazi butcesi, ogrenme sayaci, Kapali ayari, kayit alani (JsonUtility) ve Parry ses katmanlarini denetler.
/// Kullanim: isolated.py run --method CalloutShowcase.StartBatch --no-quit --expect-result -- -tbCallout
/// Rapor: Docs/AssetStudio/raporlar/geri-bildirim-1c.json, goruntuler: Docs/AssetStudio/onizleme/geri-bildirim/.
/// Kayit yazmaz (SaveManager.Save cagrilmaz); degistirdigi ayari sonunda geri koyar.
/// </summary>
[InitializeOnLoad]
public static class CalloutShowcase
{
    private const string Flag = "-tbCallout";
    private const string ScenePath = "Assets/_Project/Scenes/Gameplay.unity";
    private const string ReportPath = "Docs/AssetStudio/raporlar/geri-bildirim-1c.json";
    private const string Shots = "Docs/AssetStudio/onizleme/geri-bildirim";

    private static IEnumerator routine;
    private static double startedAt;
    private static bool finished;
    private static int errors;
    private static readonly List<object> checks = new List<object>();
    private static readonly List<object> errorSamples = new List<object>();
    private static readonly Dictionary<string, object> report = new Dictionary<string, object>();
    private static readonly List<KeyValuePair<string, CalloutStage>> shown = new List<KeyValuePair<string, CalloutStage>>();

    static CalloutShowcase()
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
            Debug.LogError("CalloutShowcase yalniz batchmode'da calisir.");
            return;
        }
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); // kaydedilmez
        int ticks = 0;
        EditorApplication.CallbackFunction enter = null;
        enter = () =>
        {
            if (++ticks < 10) return;
            EditorApplication.update -= enter;
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            EditorApplication.EnterPlaymode();
        };
        EditorApplication.update += enter;
    }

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

    private static IEnumerable Wait(double seconds)
    {
        for (double until = EditorApplication.timeSinceStartup + seconds; EditorApplication.timeSinceStartup < until;)
        {
            Calm();
            yield return null;
        }
    }

    /// <summary>Oda yeni dalga dogurur: goruntu sakin kalsin diye her karede dusmanlar kapanir, oyuncu dolu canda tutulur.</summary>
    private static void Calm()
    {
        foreach (EnemyBase e in EnemyBase.ActiveEnemies.ToList())
            if (e != null) e.gameObject.SetActive(false);
        PlayerCombat pc = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
        if (pc != null) pc.currentHealth = pc.maxHealth;
    }

    private static IEnumerator Scenario()
    {
        report["schema"] = "tb.geri-bildirim-1c/1";
        report["generatedAt"] = DateTime.Now.ToString("s");
        Directory.CreateDirectory(Shots);

        PlayerCombat player = null;
        double until = EditorApplication.timeSinceStartup + 60.0;
        while ((player == null || DamagePopupManager.Instance == null) && EditorApplication.timeSinceStartup < until)
        {
            player = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
            yield return null;
        }
        Check("oyuncuVeYaziYoneticisi", player != null && DamagePopupManager.Instance != null);
        if (player == null || DamagePopupManager.Instance == null) yield break;
        for (int i = 0, start = Time.frameCount; i < 100000 && Time.frameCount < start + 90; i++) yield return null;

        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        Check("kayitVerisi", data != null && data.callouts != null);
        CalloutMode modeBefore = TempoSettings.CalloutMode;
        CalloutFontChoice fontBefore = CombatCallout.FontChoice;
        CombatCallout.Shown += OnShown;
        try
        {
            foreach (object o in Run(player, data)) yield return o;
        }
        finally
        {
            CombatCallout.Shown -= OnShown;
            TempoSettings.CalloutMode = modeBefore;
            CombatCallout.FontChoice = fontBefore;
            CombatCallout.SizeScale = 1f;
            CombatCallout.ResetLearned();
        }
    }

    private static void OnShown(string id, CalloutStage stage) => shown.Add(new KeyValuePair<string, CalloutStage>(id, stage));

    private static IEnumerable Run(PlayerCombat player, SaveData data)
    {
        // Sahne sakin olsun: dusmanlar kapanir, oyuncu olmez.
        foreach (EnemyBase e in EnemyBase.ActiveEnemies.ToList())
            if (e != null) e.gameObject.SetActive(false);
        ParrySystem parry = player.GetComponent<ParrySystem>();
        Check("parryImzasiTakili", player.GetComponent<ParrySignature>() != null && player.GetComponent<ParryFocusCue>() != null);
        Vector3 p = player.transform.position;

        // ---- 1. Yazi tipi ve boy secenekleri (Tam kipte: sayac etkilemesin).
        TempoSettings.CalloutMode = CalloutMode.Full;
        var variants = new (string name, CalloutFontChoice font, float scale)[]
        {
            ("A_chakra_medium", CalloutFontChoice.ChakraMedium, 1f),
            ("B_chakra_bold", CalloutFontChoice.ChakraBold, 1f),
            ("C_inter", CalloutFontChoice.Inter, 1f),
            ("A_kucuk", CalloutFontChoice.ChakraMedium, 0.8f),
            ("A_buyuk", CalloutFontChoice.ChakraMedium, 1.25f),
        };
        var fontsUsed = new Dictionary<string, object>();
        foreach (var v in variants)
        {
            foreach (object o in Wait(1.3)) yield return o; // onceki yazilar sonsun
            CombatCallout.FontChoice = v.font;
            CombatCallout.SizeScale = v.scale;
            bool a = CombatCallout.Show(CalloutCatalog.PerfectParry, p + Vector3.up * 2.3f);
            bool b = CombatCallout.Show(CalloutCatalog.EnemyRead, p + new Vector3(1.7f, 1.1f, 0f));
            DamagePopupManager.Instance.Create(p + new Vector3(-1.4f, 0.9f, 0f), 37, false);
            foreach (object o in Wait(0.15)) yield return o;
            TextMeshPro t = LiveCallouts().FirstOrDefault(x => x.text == "KUSURSUZ");
            fontsUsed[v.name] = t != null && t.font != null ? t.font.name + " @" + t.fontSize.ToString("0.0") : "yok";
            Check("yazi:" + v.name, a && b && t != null, fontsUsed[v.name]);
            Shot(v.name, p);
        }
        report["fonts"] = fontsUsed;
        CombatCallout.FontChoice = CalloutFontChoice.ChakraMedium;
        CombatCallout.SizeScale = 1f;

        // ---- 2. Iki yazi butcesi: dort ogrenme ani ayni anda -> en onemli ikisi kalir.
        foreach (object o in Wait(1.3)) yield return o;
        CombatCallout.Show(CalloutCatalog.AttackEarly, p + Vector3.up);
        CombatCallout.Show(CalloutCatalog.ParryWhiff, p + Vector3.up * 1.2f);
        CombatCallout.Show(CalloutCatalog.EnemyRead, p + new Vector3(1.5f, 1f, 0f));
        CombatCallout.Show(CalloutCatalog.PerfectParry, p + Vector3.up * 2.3f);
        foreach (object o in Wait(0.25)) yield return o; // yerinden edilen yazi 0,12 sn'de soner
        List<string> live = LiveCallouts().Select(x => x.text).ToList();
        Check("butceIkiYazi", live.Count == 2 && live.Contains("KUSURSUZ") && live.Contains("OKUDU"), string.Join(", ", live));

        // ---- 3. Ogrenince sustur: sayac kayda yazilir; FullShows sonra isaret, CountCap sonra sessiz.
        foreach (object o in Wait(1.3)) yield return o;
        TempoSettings.CalloutMode = CalloutMode.Learn;
        CombatCallout.ResetLearned();
        shown.Clear();
        CombatCallout.Show(CalloutCatalog.PerfectParry, p + Vector3.up * 2.3f);
        Check("sayacKaydaYazildi", CombatCallout.Seen(CalloutCatalog.PerfectParry) == 1
            && data != null && data.callouts.seen.Any(c => c.id == CalloutCatalog.PerfectParry && c.count == 1));
        Check("ilkGorusTam", shown.Count == 1 && shown[0].Value == CalloutStage.Full);
        SetSeen(data, CalloutCatalog.PerfectParry, CalloutRules.FullShows);
        SetSeen(data, CalloutCatalog.EnemyRead, CalloutRules.FullShows);
        foreach (object o in Wait(1.3)) yield return o;
        shown.Clear();
        CombatCallout.Show(CalloutCatalog.PerfectParry, p + Vector3.up * 2.3f);
        CombatCallout.Show(CalloutCatalog.EnemyRead, p + new Vector3(1.7f, 1.1f, 0f));
        foreach (object o in Wait(0.12)) yield return o;
        List<string> marks = LiveCallouts().Select(x => x.text).ToList();
        Check("tamdanSonraIsaret", shown.Count == 2 && shown.All(s => s.Value == CalloutStage.Mark)
            && marks.Contains("♦") && marks.Contains("!"), string.Join(", ", marks));
        Shot("D_isaret_asamasi", p);
        SetSeen(data, CalloutCatalog.PerfectParry, CalloutRules.CountCap);
        Check("ogrenilinceSessiz", !CombatCallout.Show(CalloutCatalog.PerfectParry, p));

        // ---- 4. Kapali: ogrenme yazisi yok, hasar sayisi kendi ayarina bagli.
        TempoSettings.CalloutMode = CalloutMode.Off;
        CombatCallout.ResetLearned();
        bool lessonOff = !CombatCallout.Show(CalloutCatalog.Parry, p);
        bool numberOn = !TempoSettings.DamageNumbers || CombatCallout.Show(CalloutCatalog.PlayerDamage, p, "-5");
        Check("kapaliAyari", lessonOff && numberOn);
        TempoSettings.CalloutMode = CalloutMode.Learn;

        // ---- 5. Kayit alani: JsonUtility yazar; eski kayit (alan yok) acilinca bos kurulur.
        string json = JsonUtility.ToJson(data);
        Check("kayitAlaniJsonda", json.Contains("\"callouts\""));
        SaveData old = JsonUtility.FromJson<SaveData>("{\"saveVersion\":3}");
        old.EnsureProgressionState();
        Check("eskiKayitUyumu", old.callouts != null && old.callouts.seen != null && old.callouts.seen.Count == 0);

        // ---- 6. Parry kimligi: ses katmanlari ve bicak cizgisi.
        AudioManager.PlayCounts.Clear();
        AudioManager.Play(AudioEventId.PlayerPerfectParry, player.gameObject, player.transform.position);
        foreach (object o in Wait(0.25)) yield return o;
        Dictionary<string, int> perfectAudio = AudioManager.PlayCounts.ToDictionary(k => k.Key.ToString(), k => k.Value);
        AudioManager.PlayCounts.Clear();
        AudioManager.Play(AudioEventId.PlayerParry, player.gameObject, player.transform.position);
        foreach (object o in Wait(0.25)) yield return o;
        Dictionary<string, int> normalAudio = AudioManager.PlayCounts.ToDictionary(k => k.Key.ToString(), k => k.Value);
        report["sesKusursuz"] = perfectAudio;
        report["sesNormal"] = normalAudio;
        Check("sesKusursuzKatmanli", perfectAudio.ContainsKey("PlayerPerfectParry") && perfectAudio.ContainsKey("LayerParryCrack")
            && perfectAudio.ContainsKey("LayerParryRing"), string.Join(",", perfectAudio.Keys));
        Check("sesNormalFarkli", normalAudio.ContainsKey("PlayerParry") && normalAudio.ContainsKey("LayerParryThud")
            && !normalAudio.ContainsKey("LayerParryCrack"), string.Join(",", normalAudio.Keys));

        if (parry != null)
        {
            TempoSettings.CalloutMode = CalloutMode.Learn;
            CombatCallout.ResetLearned();
            foreach (object o in Wait(1.3)) yield return o;
            Vector2 aim = Vector2.right;
            parry.OnParryResolved?.Invoke(new ParryEventData { isPerfect = true, parryDirection = aim, blockedCount = 1 });
            int perfectLines = ActiveLines(); // Emit esanli; batch karesi cizgi omrunden uzun olabilir
            Check("kusursuzCizgi", perfectLines >= 2, perfectLines);
            // Kazinan yazi: tam yazi asamasinda KUSURSUZ bicagin ustunde, havada degil; sayac yine artar.
            TextMeshPro[] parts = UnityEngine.Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Exclude)
                .Where(t => t.gameObject.name.StartsWith("ParryEngraving")).OrderBy(t => t.gameObject.name).ToArray();
            string carved = string.Join("|", parts.Select(t => t.text));
            Camera shotCam = IsoStage.ActiveCamera != null ? IsoStage.ActiveCamera : Camera.main;
            string onScreen = string.Join(" ", parts.Select(t =>
            {
                Vector3 v = shotCam != null ? shotCam.WorldToViewportPoint(t.bounds.center) : Vector3.zero;
                return t.text + "@" + v.ToString("F2") + " h=" + t.bounds.size.ToString("F2") + " katman=" + LayerMask.LayerToName(t.gameObject.layer)
                       + " kamera=" + (shotCam != null && (shotCam.cullingMask & (1 << t.gameObject.layer)) != 0);
            }));
            report["kazinanYaziYeri"] = onScreen;
            Check("kazinanYazi", parts.Length == 2 && carved == "KUSUR|SUZ", carved);
            Check("kazinanYaziSayildi", CombatCallout.Seen(CalloutCatalog.PerfectParry) == 1, CombatCallout.Seen(CalloutCatalog.PerfectParry));
            Check("kazinincaHavadaYaziYok", !LiveCallouts().Any(t => t.text == "KUSURSUZ"));
            Shot("E_kusursuz_parry", p);
            foreach (object o in Wait(0.45)) yield return o;
            Shot("E2_kazinan_yazi_kirilir", p);
            foreach (object o in Wait(0.5)) yield return o;
            parry.OnParryResolved?.Invoke(new ParryEventData { isPerfect = false, parryDirection = aim, blockedCount = 1 });
            int normalLines = ActiveLines();
            Check("normalKivilcim", normalLines == 1, normalLines);
            Shot("F_normal_parry", p);
            yield return null;
        }
        else
        {
            Check("parrySistemi", false, "ParrySystem yok");
        }
    }

    private static void SetSeen(SaveData data, string id, int count)
    {
        if (data == null) return;
        CalloutCount c = data.callouts.seen.FirstOrDefault(x => x.id == id);
        if (c == null) data.callouts.seen.Add(c = new CalloutCount { id = id });
        c.count = count;
        // CalloutMemory ayni nesneyi tutar; yeni eklenen satiri gormesi icin yeniden baglanir.
        CalloutSaveState state = data.callouts;
        data.callouts = new CalloutSaveState { seen = state.seen };
    }

    private static List<TextMeshPro> LiveCallouts()
    {
        return UnityEngine.Object.FindObjectsByType<DamagePopup>(FindObjectsInactive.Exclude)
            .Where(d => d.IsCallout && d.gameObject.activeInHierarchy)
            .Select(d => d.GetComponent<TextMeshPro>()).Where(t => t != null && t.color.a > 0.05f).ToList();
    }

    private static int ActiveLines()
    {
        return UnityEngine.Object.FindObjectsByType<LineRenderer>(FindObjectsInactive.Exclude)
            .Count(l => l.enabled && l.gameObject.name == "ParrySignatureLine");
    }

    /// <summary>Tam kare ve oyuncu cevresinden kirpilmis yakin cekim.</summary>
    private static void Shot(string name, Vector3 around)
    {
        Camera cam = IsoStage.ActiveCamera != null ? IsoStage.ActiveCamera : Camera.main;
        string full = Shots + "/" + name + "_tam.png";
        AssetStudioCapture.CaptureInfo info = AssetStudioCapture.CaptureCamera(cam, 1600, 900, full, 0);
        Check("goruntu:" + name, info.ok, info.error);
        if (!info.ok || cam == null) return;

        Vector3 screen = IsoView.GameplayToScreen(around, 1.2f);
        float vx = screen.x / Mathf.Max(1, cam.pixelWidth), vy = screen.y / Mathf.Max(1, cam.pixelHeight);
        var tex = new Texture2D(2, 2);
        if (!tex.LoadImage(File.ReadAllBytes(full))) return;
        int w = 720, h = 405;
        int x = Mathf.Clamp(Mathf.RoundToInt(vx * tex.width) - w / 2, 0, tex.width - w);
        int y = Mathf.Clamp(Mathf.RoundToInt(vy * tex.height) - h / 2, 0, tex.height - h);
        var crop = new Texture2D(w, h, TextureFormat.RGBA32, false);
        crop.SetPixels(tex.GetPixels(x, y, w, h));
        crop.Apply();
        File.WriteAllBytes(Shots + "/" + name + ".png", crop.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(crop);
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
            ["step"] = "geri-bildirim-1c", ["ok"] = ok, ["completed"] = completed, ["checks"] = checks.Count,
            ["failed"] = failed, ["errors"] = errors, ["report"] = ReportPath
        }, -1));
        EditorApplication.Exit(ok ? 0 : 3);
    }
}
#endif
