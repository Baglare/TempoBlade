using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyunun PlayerPrefs kapisi. Kayit yalitimi (SaveSandbox) kapaliyken birebir PlayerPrefs'tir; normal oyunun davranisi
/// degismez. Yalitim acikken (test profili, derleme yoklamasi, Developer Mode test oturumu) yazmalar bellekteki bir ust
/// katmana gider: oturum icinde okunur ve etkisini gosterir, ama kalici PlayerPrefs'e (Windows kayit defteri) hic
/// dokunulmaz. Okuma once ust katmana, yoksa gercek degere bakar (gercek ayarlar salt okunur kullanilir).
/// SaveSandbox kalici oldugu icin (surec boyunca kapanmaz) ust katman da surec boyunca yasar.
/// Saf olmayan tek bagimlilik PlayerPrefs'tir; Editor kodu dogrudan PlayerPrefs kullanmaya devam eder.
/// </summary>
public static class TbPrefs
{
    private enum Kind { Int, Float, String }

    private struct Value
    {
        public Kind kind;
        public int i;
        public float f;
        public string s;
    }

    private static readonly Dictionary<string, Value> overlay = new Dictionary<string, Value>();
    private static readonly HashSet<string> deleted = new HashSet<string>();
    private static bool deletedAll;

    /// <summary>Yalitim acikken engellenen (bellekte tutulan) yazma sayisi; Developer Mode guvenlik ozetinde gosterilir.</summary>
    public static int BlockedWrites { get; private set; }

    /// <summary>Yalitimda yazilmaya calisilan anahtarlar (tekil).</summary>
    public static IEnumerable<string> OverlayKeys => overlay.Keys;

    private static bool Isolated => SaveSandbox.Active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        overlay.Clear();
        deleted.Clear();
        deletedAll = false;
        BlockedWrites = 0;
    }

    private static bool TryOverlay(string key, out Value v)
    {
        if (overlay.TryGetValue(key, out v)) return true;
        v = default;
        return false;
    }

    private static bool Hidden(string key) => deletedAll || deleted.Contains(key);

    public static int GetInt(string key, int defaultValue = 0)
    {
        if (Isolated)
        {
            if (TryOverlay(key, out Value v)) return v.kind == Kind.Int ? v.i : defaultValue;
            if (Hidden(key)) return defaultValue;
        }
        return PlayerPrefs.GetInt(key, defaultValue);
    }

    public static float GetFloat(string key, float defaultValue = 0f)
    {
        if (Isolated)
        {
            if (TryOverlay(key, out Value v)) return v.kind == Kind.Float ? v.f : defaultValue;
            if (Hidden(key)) return defaultValue;
        }
        return PlayerPrefs.GetFloat(key, defaultValue);
    }

    public static string GetString(string key, string defaultValue = "")
    {
        if (Isolated)
        {
            if (TryOverlay(key, out Value v)) return v.kind == Kind.String ? v.s : defaultValue;
            if (Hidden(key)) return defaultValue;
        }
        return PlayerPrefs.GetString(key, defaultValue);
    }

    public static bool HasKey(string key)
    {
        if (Isolated)
        {
            if (overlay.ContainsKey(key)) return true;
            if (Hidden(key)) return false;
        }
        return PlayerPrefs.HasKey(key);
    }

    public static void SetInt(string key, int value)
    {
        if (!Isolated) { PlayerPrefs.SetInt(key, value); return; }
        overlay[key] = new Value { kind = Kind.Int, i = value };
        BlockedWrites++;
    }

    public static void SetFloat(string key, float value)
    {
        if (!Isolated) { PlayerPrefs.SetFloat(key, value); return; }
        overlay[key] = new Value { kind = Kind.Float, f = value };
        BlockedWrites++;
    }

    public static void SetString(string key, string value)
    {
        if (!Isolated) { PlayerPrefs.SetString(key, value); return; }
        overlay[key] = new Value { kind = Kind.String, s = value ?? "" };
        BlockedWrites++;
    }

    public static void DeleteKey(string key)
    {
        if (!Isolated) { PlayerPrefs.DeleteKey(key); return; }
        overlay.Remove(key);
        deleted.Add(key);
        BlockedWrites++;
    }

    public static void DeleteAll()
    {
        if (!Isolated) { PlayerPrefs.DeleteAll(); return; }
        overlay.Clear();
        deletedAll = true;
        BlockedWrites++;
    }

    public static void Save()
    {
        if (!Isolated) PlayerPrefs.Save();
    }
}
