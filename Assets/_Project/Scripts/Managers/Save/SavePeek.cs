using System;
using UnityEngine;

/// <summary>
/// Kaydin salt okunur on izlemesi. Ana menude SaveManager yoktur; menu temasi formu buradan okur. Dosyaya yazmaz, tasimaz,
/// yarim yazmayi onarmaz ve surum gecisi yapmaz: okunamayan, cok eski ya da olmayan kayit "form secilmemis" sayilir.
/// </summary>
public static class SavePeek
{
    public static TempoBladeForm Form()
    {
        if (SaveManager.Instance != null) return HeroFormState.Current;
        return SaveSandbox.Active ? TempoBladeForm.None : FormIn(SaveManager.RealSavePath);
    }

    /// <summary>Verilen dosyadaki form (test kendi gecici dosyasini verir).</summary>
    public static TempoBladeForm FormIn(string path)
    {
        if (!SaveFileIO.TryRead(path, out string json)) return TempoBladeForm.None;
        try
        {
            SaveData d = JsonUtility.FromJson<SaveData>(json);
            return d == null || SaveMigrations.IsTooOld(d) ? TempoBladeForm.None : HeroFormState.Parse(d.heroForm);
        }
        catch (Exception)
        {
            return TempoBladeForm.None;
        }
    }
}
