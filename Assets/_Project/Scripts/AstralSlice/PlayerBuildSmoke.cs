using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Oyun derlemesi yoklamasi: yalniz "-tbSmoke DOSYA" komut satiri bayragiyla calisir (normal oyunda hic kurulmaz).
/// Menu -> Hub (Duran Saniye) -> Gameplay (Astral oda) gecer, yeni gorunumun derlemede acildigini, hatalari ve kareleri
/// yazar, oyundan cikar. Kayit klasorune dokunmaz (sahneler dogrudan yuklenir, kayit yazilmaz).
/// </summary>
public sealed class PlayerBuildSmoke : MonoBehaviour
{
    private string outPath;
    private readonly List<string> errors = new List<string>();
    private readonly Dictionary<string, object> checks = new Dictionary<string, object>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Application.isEditor) return;
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-tbSmoke");
        if (i < 0 || i + 1 >= args.Length) return;
        var go = new GameObject("PlayerBuildSmoke");
        DontDestroyOnLoad(go);
        go.AddComponent<PlayerBuildSmoke>().outPath = args[i + 1];
    }

    private void OnEnable() => Application.logMessageReceived += OnLog;
    private void OnDisable() => Application.logMessageReceived -= OnLog;

    private void OnLog(string msg, string stack, LogType type)
    {
        if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && errors.Count < 40) errors.Add(type + ": " + msg);
        if (msg.StartsWith("[Astral] Yeni gorunum acilmadi")) errors.Add(msg);
    }

    private IEnumerator Start()
    {
        yield return Wait(() => SceneManager.GetActiveScene().name == "MainMenu", 20);
        checks["menu"] = SceneManager.GetActiveScene().name;
        checks["gorunumSecili"] = AstralGameplayLook.Wanted;
        yield return Shot("1_menu");

        SceneManager.LoadScene("Hub");
        yield return Wait(() => HubManager.Instance != null && GameObject.FindGameObjectWithTag("Player") != null, 30);
        yield return Seconds(3f);
        checks["hubDuranSaniye"] = AstralHub.Current != null && AstralHub.Current.Modern;
        checks["hubNpc"] = FindObjectsByType<HubNpc>(FindObjectsSortMode.None).Length;
        yield return Shot("2_hub");

        SceneManager.LoadScene("Gameplay");
        yield return Wait(() => RoomManager.Instance != null && GameObject.FindGameObjectWithTag("Player") != null, 40);
        yield return Seconds(4f);
        checks["astralOda"] = AstralRoom.Current != null;
        checks["oyunGorunumu"] = AstralGameplayLook.IsOpen;
        checks["dusman"] = EnemyBase.ActiveEnemies.Count;
        yield return Shot("3_oda");
        yield return Seconds(3f);
        yield return Shot("4_oda_sonra");

        checks["fps"] = Mathf.Round(1f / Mathf.Max(0.0001f, Time.smoothDeltaTime));
        bool ok = checks["hubDuranSaniye"] is true && checks["astralOda"] is true && checks["oyunGorunumu"] is true;
        var lines = new List<string> { "ok=" + ok };
        foreach (var kv in checks) lines.Add(kv.Key + "=" + kv.Value);
        lines.Add("hata=" + errors.Count);
        lines.AddRange(errors);
        File.WriteAllLines(outPath, lines);
        Application.Quit(ok ? 0 : 2);
    }

    private IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
        if (tex == null) yield break;
        File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(outPath) ?? ".", "smoke_" + name + ".png"), tex.EncodeToPNG());
        Destroy(tex);
    }

    private static IEnumerator Wait(Func<bool> cond, float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!cond() && Time.realtimeSinceStartup < end) yield return null;
    }

    private static IEnumerator Seconds(float s)
    {
        float end = Time.realtimeSinceStartup + s;
        while (Time.realtimeSinceStartup < end) yield return null;
    }
}
