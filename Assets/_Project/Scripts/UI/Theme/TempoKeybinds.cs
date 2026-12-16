using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Tus atamalari (Docs/design/ayarlar.md).
/// 1) Input System eylemleri (PlayerInputActions: Saldiri, Parry, Dash, Infaz, Hareket): yeniden atama
///    PerformInteractiveRebinding ile; degisiklikler PlayerPrefs'e JSON olarak yazilir, her sahnede oyuncunun PlayerInput'una uygulanir.
/// 2) Kodda dogrudan okunan tuslar (etkilesim, istatistik, geri sicrama, ek duraklatma): ExtraKey ile atanabilir.
/// Iki yol ayni girdiye baglanamaz, sabit tuslar (Esc, TAB) atanamaz: karar TempoKeybindRules, uyari Ayarlar panelinde.
/// Eylem dosyasina menude (oyuncu yokken) de ulasmak icin Resources/InputActionsHolder (kurulum menusu) kullanilir.
/// </summary>
public static class TempoKeybinds
{
    private const string KeyOverrides = "TempoBlade.Bindings";
    private const string KeyExtraPrefix = "TempoBlade.Key.";

    public enum ExtraKey { Interact, Stats, PauseAlt, Ability, PatternBook, PerkTempo, PerkForm }

    // Yeni degerler HEP sona eklenir: kayitli PlayerPrefs degerleri kaymasin.
    private static readonly Key[] ExtraDefaults = { Key.E, Key.I, Key.P, Key.Q, Key.K, Key.R, Key.F };

    public static string ExtraLabel(ExtraKey k) => k switch
    {
        ExtraKey.Interact => "Etkileşim",
        ExtraKey.Stats => "İstatistikler",
        ExtraKey.PauseAlt => "Duraklat (ek tuş)",
        ExtraKey.Ability => "Silah Yeteneği",
        ExtraKey.PatternBook => "Kalıp Defteri",
        ExtraKey.PerkTempo => "Tempo Yeteneği",
        ExtraKey.PerkForm => "Form Yeteneği",
        _ => k.ToString()
    };

    // ═══════════ Ek tuslar ═══════════

    public static Key GetExtra(ExtraKey k) =>
        (Key)TbPrefs.GetInt(KeyExtraPrefix + k, (int)ExtraDefaults[(int)k]);

    public static void SetExtra(ExtraKey k, Key key)
    {
        TbPrefs.SetInt(KeyExtraPrefix + k, (int)key);
        TbPrefs.Save();
    }

    /// <summary>Oyuncu bir arama alanina yaziyor mu (yazilan harf dunya ve panel kisayolu sayilmaz).</summary>
    public static bool Typing
    {
        get
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            GameObject go = es != null ? es.currentSelectedGameObject : null;
            return go != null && go.TryGetComponent(out TMPro.TMP_InputField field) && field.isFocused;
        }
    }

    /// <summary>Atanmis ek tusa bu karede basildi mi? Arama alanina ya da gelistirici paneline yazarken hayir.</summary>
    public static bool WasPressed(ExtraKey k)
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || Typing || GameplayInputBlock.Blocked) return false;
        Key key = GetExtra(k);
        if (key == Key.None) return false;
        try { return kb[key].wasPressedThisFrame; }
        catch (ArgumentOutOfRangeException) { return false; }
    }

    /// <summary>Atanmis ek tus su an basili mi?</summary>
    public static bool IsHeld(ExtraKey k)
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return false;
        Key key = GetExtra(k);
        if (key == Key.None) return false;
        try { return kb[key].isPressed; }
        catch (ArgumentOutOfRangeException) { return false; }
    }

    /// <summary>Atanmis ek tus bu karede birakildi mi?</summary>
    public static bool WasReleased(ExtraKey k)
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return false;
        Key key = GetExtra(k);
        if (key == Key.None) return false;
        try { return kb[key].wasReleasedThisFrame; }
        catch (ArgumentOutOfRangeException) { return false; }
    }

    public static string KeyName(Key key)
    {
        if (key == Key.None) return "—";
        Keyboard kb = Keyboard.current;
        try
        {
            string display = kb != null ? kb[key].displayName : null;
            return string.IsNullOrEmpty(display) ? key.ToString() : display.ToUpperInvariant();
        }
        catch (ArgumentOutOfRangeException) { return key.ToString(); }
    }

    /// <summary>
    /// Tusun Input System yolu ("&lt;Keyboard&gt;/e"). Cakisma denetimi (TempoKeybindRules) ek tuslari InputAction baglariyla
    /// ayni bicimde karsilastirir; kontrol adi klavyeden gelir (Key.Digit1 -> "1"), klavye yoksa enum adi.
    /// </summary>
    public static string KeyPath(Key key)
    {
        if (key == Key.None) return "";
        Keyboard kb = Keyboard.current;
        try
        {
            if (kb != null) return "<Keyboard>/" + kb[key].name;
        }
        catch (ArgumentOutOfRangeException) { }
        return "<Keyboard>/" + key;
    }

    /// <summary>Atanmis tuslarin ozeti (duraklatma ve ana menu yardimi). Satir ayirici: '\n'.</summary>
    public static string ControlsSummary(bool full)
    {
        string B(string action)
        {
            InputAction a = Actions != null ? Actions.FindAction(action) : null;
            return "<b>" + (a != null ? a.GetBindingDisplayString() : "?") + "</b>";
        }
        string X(ExtraKey k) => "<b>" + KeyName(GetExtra(k)) + "</b>";
        string combat = "Saldırı " + B("Attack") + "   ·   Parry " + B("Parry") + "   ·   Dash " + B("Dodge") + "   ·   İnfaz " + B("Finisher");
        string world = "Etkileşim " + X(ExtraKey.Interact) + "   ·   İstatistikler " + X(ExtraKey.Stats);
        if (!full) return combat + "\n" + world;
        return "Hareket " + B("Move") + "\n" + combat + "\n" + world + "   ·   Kalıp Defteri " + X(ExtraKey.PatternBook)
               + "\nBeceri ağacı <b>TAB</b>   ·   Duraklat <b>ESC</b> / " + X(ExtraKey.PauseAlt)
               + "\n\n<size=80%><color=#A3A3A3>Tuşları Ayarlar > Kontroller'den değiştirebilirsin.</color></size>";
    }

    // ═══════════ Input System eylemleri ═══════════

    /// <summary>Oyuncu eylem dosyasi: sahnedeki PlayerInput, yoksa Resources'taki tutucu.</summary>
    public static InputActionAsset Actions
    {
        get
        {
            var pi = UnityEngine.Object.FindAnyObjectByType<PlayerInput>();
            if (pi != null && pi.actions != null) return pi.actions;
            var holder = Resources.Load<InputActionsHolder>(InputActionsHolder.ResourcePath);
            return holder != null ? holder.actions : null;
        }
    }

    public static void SaveOverrides(InputActionAsset asset)
    {
        if (asset == null) return;
        TbPrefs.SetString(KeyOverrides, asset.SaveBindingOverridesAsJson());
        TbPrefs.Save();
    }

    public static void LoadOverrides(InputActionAsset asset)
    {
        if (asset == null) return;
        string json = TbPrefs.GetString(KeyOverrides, "");
        asset.RemoveAllBindingOverrides();
        if (!string.IsNullOrEmpty(json))
            asset.LoadBindingOverridesFromJson(json);
    }

    /// <summary>Butun tuslari varsayilana dondurur.</summary>
    public static void ResetAll()
    {
        TbPrefs.DeleteKey(KeyOverrides);
        foreach (ExtraKey k in Enum.GetValues(typeof(ExtraKey)))
            TbPrefs.DeleteKey(KeyExtraPrefix + k);
        TbPrefs.Save();
        Actions?.RemoveAllBindingOverrides();
        lastAppliedId = 0;
    }

    private static int lastAppliedId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        var go = new GameObject("TempoKeybindsRuntime");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<TempoKeybindsRuntime>();
    }

    /// <summary>Yeni dogan oyuncunun eylemlerine kayitli atamalari uygular (bir kez).</summary>
    internal static void ApplyToCurrentPlayer()
    {
        var pi = UnityEngine.Object.FindAnyObjectByType<PlayerInput>();
        if (pi == null || pi.actions == null) return;
        int id = pi.GetHashCode();
        if (id == lastAppliedId) return;
        lastAppliedId = id;
        LoadOverrides(pi.actions);
    }

    internal static void ResetAppliedMarker() => lastAppliedId = 0;
}

/// <summary>Sahne yuklenince ve oyuncu dogunca kayitli tus atamalarini uygular.</summary>
public class TempoKeybindsRuntime : MonoBehaviour
{
    private float nextCheck;

    private void OnEnable() => SceneManager.sceneLoaded += HandleSceneLoaded;
    private void OnDisable() => SceneManager.sceneLoaded -= HandleSceneLoaded;

    private void HandleSceneLoaded(Scene s, LoadSceneMode m) => TempoKeybinds.ResetAppliedMarker();

    private void Update()
    {
        // Oyuncu prefab'dan sahne basladiktan sonra dogar; birkac kez yoklamak yeterli ve ucuz.
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.5f;
        TempoKeybinds.ApplyToCurrentPlayer();
    }
}
