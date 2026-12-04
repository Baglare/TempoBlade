#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 2C ses icerigi dogrulamasi (yalniz izole kopyada, batchmode, Play Mode). Gameplay sahnesini kaydetmeden acar, dusmanlari
/// kapatir ve: katalogdaki 2C kliplerinin yuklendigini (kisa, mono), her olayin katmanlariyla caldigini, kristal perde
/// carpaninin calistigini, Tempo kademe seslerinin kademe olgusundan geldigini (gercek kazancla yukselis, hasarla dusus;
/// dogal sonum sessiz) ve muzik katmaninin T0'da sustugunu, T1'de vurus zamanladigini denetler.
/// Kullanim: isolated.py run --method SesIcerigiShowcase.StartBatch --no-quit --expect-result -- -tbSes2C
/// Rapor: Docs/AssetStudio/raporlar/ses-2c.json. Kayit yazmaz; Tempo'yu sonunda sifirlar.
/// </summary>
[InitializeOnLoad]
public static class SesIcerigiShowcase
{
    private const string Flag = "-tbSes2C";
    private const string ScenePath = "Assets/_Project/Scenes/Gameplay.unity";
    private const string ReportPath = "Docs/AssetStudio/raporlar/ses-2c.json";

    private static IEnumerator routine;
    private static double startedAt;
    private static bool finished;
    private static int errors;
    private static readonly List<object> checks = new List<object>();
    private static readonly List<object> errorSamples = new List<object>();
    private static readonly Dictionary<string, object> report = new Dictionary<string, object>();

    static SesIcerigiShowcase()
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
            Debug.LogError("SesIcerigiShowcase yalniz batchmode'da calisir.");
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
            if (EditorApplication.timeSinceStartup - startedAt > 180.0) Finish(false);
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

    private static void Calm()
    {
        foreach (EnemyBase e in EnemyBase.ActiveEnemies.ToList())
            if (e != null) e.gameObject.SetActive(false);
        PlayerCombat pc = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
        if (pc != null) pc.currentHealth = pc.maxHealth;
    }

    private static readonly AudioEventId[] Need =
    {
        AudioEventId.PlayerPerfectParry, AudioEventId.LayerParryCrack, AudioEventId.LayerParryRing, AudioEventId.PlayerParry,
        AudioEventId.LayerParryThud, AudioEventId.PlayerParryFocused, AudioEventId.LayerParryFocusedStart, AudioEventId.PlayerDash,
        AudioEventId.EnemyHurt, AudioEventId.LayerHitCut, AudioEventId.LayerHitMetal, AudioEventId.TempoTierUp1,
        AudioEventId.TempoTierUp2, AudioEventId.TempoTierUp3, AudioEventId.TempoTierDown, AudioEventId.ArenaSlabCrack,
        AudioEventId.ArenaSlabImpact, AudioEventId.ArenaCrystalHit, AudioEventId.ArenaCrystalShatter, AudioEventId.ArenaRiftFall,
    };

    private static Dictionary<string, int> Played(Action play)
    {
        AudioManager.PlayCounts.Clear();
        play();
        return AudioManager.PlayCounts.ToDictionary(k => k.Key.ToString(), k => k.Value);
    }

    private static IEnumerator Scenario()
    {
        report["schema"] = "tb.ses-2c/1";
        report["generatedAt"] = DateTime.Now.ToString("s");

        PlayerCombat player = null;
        double until = EditorApplication.timeSinceStartup + 60.0;
        while ((player == null || TempoManager.Instance == null) && EditorApplication.timeSinceStartup < until)
        {
            player = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
            yield return null;
        }
        Check("oyuncuVeTempo", player != null && TempoManager.Instance != null);
        if (player == null || TempoManager.Instance == null) yield break;
        foreach (object _ in Wait(1.0)) yield return null;

        // 1) Katalog: her 2C olayinin klibi yuklu, kisa ve mono.
        AudioManager mgr = AudioManager.EnsureInstance();
        var clipInfo = new Dictionary<string, object>();
        foreach (AudioEventId id in Need)
        {
            AudioCueDefinition cue = mgr.catalog != null ? mgr.catalog.cues.FirstOrDefault(c => c != null && c.eventId == id) : null;
            bool ok = cue != null && cue.HasClip && cue.clips.All(c => c != null && c.length > 0.02f && c.length < 2.5f && c.channels == 1);
            clipInfo[id.ToString()] = cue == null || cue.clips == null ? "yok"
                : string.Join(",", cue.clips.Select(c => c == null ? "null" : c.name + ":" + c.length.ToString("0.000")));
            Check("klip:" + id, ok, clipInfo[id.ToString()]);
        }
        report["klipler"] = clipInfo;

        // 2) Katmanlar: Kusursuz/normal Parry ve vurus.
        Vector3 at = player.transform.position;
        Dictionary<string, int> perfect = Played(() => AudioManager.Play(AudioEventId.PlayerPerfectParry, player.gameObject, at));
        Check("kusursuzKatmanli", perfect.ContainsKey("PlayerPerfectParry") && perfect.ContainsKey("LayerParryCrack")
            && perfect.ContainsKey("LayerParryRing"), string.Join(",", perfect.Keys));
        foreach (object _ in Wait(0.1)) yield return null;
        Dictionary<string, int> normal = Played(() => AudioManager.Play(AudioEventId.PlayerParry, player.gameObject, at));
        Check("normalFarkli", normal.ContainsKey("PlayerParry") && normal.ContainsKey("LayerParryThud")
            && !normal.ContainsKey("LayerParryCrack"), string.Join(",", normal.Keys));
        var dummy = new GameObject("SesTestKaynagi");
        Dictionary<string, int> hurt = Played(() => AudioManager.Play(AudioEventId.EnemyHurt, dummy, at));
        Check("vurusUcKatman", hurt.ContainsKey("EnemyHurt") && hurt.ContainsKey("LayerHitCut") && hurt.ContainsKey("LayerHitMetal"),
            string.Join(",", hurt.Keys));
        Dictionary<string, int> dash = Played(() => AudioManager.Play(AudioEventId.PlayerDash, player.gameObject, at));
        Check("dash", dash.ContainsKey("PlayerDash"), string.Join(",", dash.Keys));

        // 3) Arena olaylari; kristal perde carpani calar.
        foreach (AudioEventId id in new[] { AudioEventId.ArenaSlabCrack, AudioEventId.ArenaSlabImpact, AudioEventId.ArenaCrystalShatter,
                     AudioEventId.ArenaRiftFall })
        {
            Dictionary<string, int> a = Played(() => AudioManager.Play(id, dummy, at));
            Check("arena:" + id, a.ContainsKey(id.ToString()), string.Join(",", a.Keys));
            foreach (object _ in Wait(0.05)) yield return null;
        }
        Dictionary<string, int> crystal = Played(() => AudioManager.Play(AudioEventId.ArenaCrystalHit, dummy, at, 1.2544f));
        Check("arena:kristalPerdeli", crystal.ContainsKey("ArenaCrystalHit"), string.Join(",", crystal.Keys));
        float pitch = mgr.GetComponentsInChildren<AudioSource>().Where(s => s.clip != null && s.clip.name.StartsWith("Crystal_Hit"))
            .Select(s => s.pitch).DefaultIfEmpty(0f).Max();
        Check("arena:kristalPerdeYukseldi", pitch > 1.15f, pitch);
        UnityEngine.Object.Destroy(dummy);
        foreach (object _ in Wait(0.3)) yield return null;

        // 4) Tempo kademe sesi kademe olgusundan: kazancla yukselis, hasarla dusus, dogal sonum sessiz.
        TempoManager tempo = TempoManager.Instance;
        var tierAudio = new Dictionary<string, object>();
        (float value, TempoChangeCause cause, string expect, bool silent)[] steps =
        {
            (45f, TempoChangeCause.Gain, "TempoTierUp1", false),
            (75f, TempoChangeCause.Gain, "TempoTierUp2", false),
            (95f, TempoChangeCause.Gain, "TempoTierUp3", false),
            (60f, TempoChangeCause.Damage, "TempoTierDown", false),
            (30f, TempoChangeCause.Decay, "TempoTierDown", true),
        };
        tempo.SetTempoImmediate(0f, false, TempoChangeCause.Debug);
        foreach (object _ in Wait(0.4)) yield return null;
        foreach (var s in steps)
        {
            Dictionary<string, int> got = Played(() => tempo.SetTempoImmediate(s.value, false, s.cause));
            string key = s.value + ":" + s.cause;
            tierAudio[key] = string.Join(",", got.Keys);
            bool tierSound = got.Keys.Any(k => k.StartsWith("TempoTier"));
            Check("tempo:" + key, s.silent ? !tierSound : got.ContainsKey(s.expect), tierAudio[key]);
            foreach (object _ in Wait(0.4)) yield return null;
        }
        report["tempoSesleri"] = tierAudio;

        // 5) Muzik katmani: T0'da susar, T1'de vurus zamanlar (savas muzigi calarken). Batchmode'da ses aygiti yoksa muzik
        // kaynagi calmaz; o durumda denetim atlanir ve raporda yazar.
        MusicManager music = MusicManager.Instance;
        Check("muzikYoneticisi", music != null);
        if (music != null)
        {
            until = EditorApplication.timeSinceStartup + 8.0;
            while (music.CurrentState != MusicManager.MusicState.Combat && EditorApplication.timeSinceStartup < until)
            {
                Calm();
                yield return null;
            }
            report["muzikDurumu"] = music.CurrentState.ToString();
            bool playing = music.GetComponentsInChildren<AudioSource>().Any(s => s.isPlaying && s.clip != null
                && s.clip.name == "BGM_BladeInMotion");
            report["savasMuzigiCaliyor"] = playing;
            if (music.CurrentState == MusicManager.MusicState.Combat && playing)
            {
                tempo.SetTempoImmediate(10f, false, TempoChangeCause.Debug);
                foreach (object _ in Wait(0.3)) yield return null;
                int t0 = music.LayerHitsScheduled;
                foreach (object _ in Wait(1.5)) yield return null;
                Check("katman:T0sessiz", music.LayerHitsScheduled == t0, music.LayerHitsScheduled - t0);
                tempo.SetTempoImmediate(45f, false, TempoChangeCause.Debug);
                int t1 = music.LayerHitsScheduled;
                foreach (object _ in Wait(2.0)) yield return null;
                int hits = music.LayerHitsScheduled - t1;
                Check("katman:T1vurusZamanladi", hits >= 3 && hits <= 8, hits); // ~166 BPM: 2 sn'de ~5-6 tik
            }
            else
            {
                report["muzikKatmaniAtlandi"] = "savas muzigi calmiyor (durum " + music.CurrentState + ", calma " + playing + ")";
            }
        }

        tempo.SetTempoImmediate(0f, false, TempoChangeCause.Debug);
        foreach (object _ in Wait(0.5)) yield return null;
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
            ["step"] = "ses-2c", ["ok"] = ok, ["completed"] = completed, ["checks"] = checks.Count,
            ["failed"] = failed, ["errors"] = errors, ["report"] = ReportPath
        }, -1));
        EditorApplication.Exit(ok ? 0 : 3);
    }
}
#endif
