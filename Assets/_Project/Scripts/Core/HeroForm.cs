using System;
using UnityEngine;

/// <summary>
/// Kahramanin formu. None = secimden onceki karma hal; Human = "Kirik Boynuz"; Demon = "Kana Teslim".
/// Tasarim: Docs/design/form-sistemi.md
/// </summary>
public enum TempoBladeForm
{
    None,
    Human,
    Demon
}

/// <summary>
/// Kahraman formunun oyun genelindeki tek kaynagi. Form kalici kayittadir (SaveData.heroForm),
/// kayit basina bir kez secilir. SaveManager yoksa (ornegin sahne dogrudan acildiginda)
/// yalniz oturum icinde tutulur.
/// Gorsel/oynanis kodu formu buradan okur ve OnFormChanged olayini dinler.
/// </summary>
public static class HeroFormState
{
    /// <summary>(eski form, yeni form)</summary>
    public static event Action<TempoBladeForm, TempoBladeForm> OnFormChanged;

    private static TempoBladeForm sessionFallback = TempoBladeForm.None;
    private static TempoBladeForm lastKnown = TempoBladeForm.None;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        OnFormChanged = null;
        sessionFallback = TempoBladeForm.None;
        lastKnown = TempoBladeForm.None;
        synced = false;
    }

    private static bool synced;

    /// <summary>Gecerli form (onbellekten; kayit degisince SyncFromSave ile yenilenir).</summary>
    public static TempoBladeForm Current
    {
        get
        {
            if (!synced)
                SyncFromSave();
            return lastKnown;
        }
    }

    private static TempoBladeForm ReadFromSource()
    {
        var save = SaveManager.Instance;
        return save != null && save.data != null ? Parse(save.data.heroForm) : sessionFallback;
    }

    public static bool HasChosen => Current != TempoBladeForm.None;
    public static bool IsHuman => Current == TempoBladeForm.Human;
    public static bool IsDemon => Current == TempoBladeForm.Demon;

    /// <summary>
    /// Formu degistirir, kalici kayda yazar ve olayi yayinlar.
    /// </summary>
    public static void SetForm(TempoBladeForm form, bool saveToDisk = true)
    {
        var save = SaveManager.Instance;
        if (save != null && save.data != null)
        {
            save.data.heroForm = form.ToString();
            if (saveToDisk)
                save.Save();
        }
        else
        {
            sessionFallback = form;
        }

        SyncFromSave();
    }

    /// <summary>
    /// Kayit disaridan degistiginde (yukleme, silme) cagrilir; form degistiyse olayi yayinlar.
    /// </summary>
    public static void SyncFromSave()
    {
        synced = true;
        TempoBladeForm current = ReadFromSource();
        if (current == lastKnown)
            return;

        TempoBladeForm previous = lastKnown;
        lastKnown = current;
        HeroFormTuning.Invalidate();
        Debug.Log($"[HeroForm] {previous} -> {current}");
        OnFormChanged?.Invoke(previous, current);
    }

    /// <summary>Kayittaki metni forma cevirir; bos/bilinmeyen deger None sayilir.</summary>
    public static TempoBladeForm Parse(string value)
    {
        if (!string.IsNullOrEmpty(value) && Enum.TryParse(value, true, out TempoBladeForm parsed)
            && Enum.IsDefined(typeof(TempoBladeForm), parsed))
            return parsed;
        return TempoBladeForm.None;
    }
}
