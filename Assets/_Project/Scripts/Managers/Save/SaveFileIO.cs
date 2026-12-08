using System;
using System.IO;

/// <summary>
/// Kayit dosyasi G/C islemleri (saf System.IO; UnityEngine yok).
/// Yazma once ".tmp" dosyaya yapilir, sonra hedefin yerine gecirilir: yazma yarida kesilse eski kayit bozulmaz.
/// </summary>
public static class SaveFileIO
{
    public static void WriteAtomic(string path, string text)
    {
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        string tmp = path + ".tmp";
        File.WriteAllText(tmp, text ?? string.Empty);

        if (File.Exists(path))
        {
            try
            {
                File.Replace(tmp, path, null);
            }
            catch (IOException)
            {
                // Bazi dosya sistemlerinde Replace desteklenmez. Hedef dogrudan ezilmez: once kenara alinir,
                // gecici dosya yerine tasinir, sonra eski kopya silinir. Her adimda saglam bir kopya diskte kalir.
                string old = path + ".old";
                if (File.Exists(old))
                    File.Delete(old);
                File.Move(path, old);
                File.Move(tmp, path);
                File.Delete(old);
            }
        }
        else
        {
            File.Move(tmp, path);
        }
    }

    /// <summary>
    /// Korunan kaydin ustune yazma kapisi (SaveManager.TrySave). Koruma aciksa ve dosya yerinde duruyorsa true doner:
    /// yazilmaz. Dosya artik yoksa korunacak bir sey kalmamistir: koruma kalkar (blocked = false) ve false doner.
    /// </summary>
    public static bool IsOverwriteBlocked(string path, ref bool blocked)
    {
        if (!blocked)
            return false;
        if (File.Exists(path))
            return true;
        blocked = false;
        return false;
    }

    /// <summary>
    /// Korunan kaydin silinme kapisi (SaveManager.DeleteSave; kaynak kod incelemesi K09). Ustune yazilmasi yasak olan
    /// dosya silinemez de: koruma aciksa ve dosya yerinde duruyorsa dokunulmaz, false doner. Koruma yoksa dosya (varsa)
    /// silinir ve true doner; dosya zaten yoksa da true (silinecek bir sey yok, koruma kalkar).
    /// </summary>
    public static bool TryDelete(string path, ref bool blocked)
    {
        if (IsOverwriteBlocked(path, ref blocked))
            return false;
        if (File.Exists(path))
            File.Delete(path);
        return true;
    }

    /// <summary>
    /// Yarim kalmis bir yazmadan kurtarma: asil dosya yoksa ama ".old" ya da ".tmp" kopyasi varsa onu yerine koyar.
    /// (".old" onceki saglam kayittir; ".tmp" yalniz o da yoksa kullanilir.) Bir sey kurtarildiysa true.
    /// </summary>
    public static bool RecoverInterruptedWrite(string path)
    {
        try
        {
            if (File.Exists(path))
                return false;
            string old = path + ".old";
            string tmp = path + ".tmp";
            if (File.Exists(old)) { File.Move(old, path); return true; }
            if (File.Exists(tmp)) { File.Move(tmp, path); return true; }
            return false;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Dosyayi okur; yoksa ya da okunamazsa false.</summary>
    public static bool TryRead(string path, out string text)
    {
        text = null;
        try
        {
            if (!File.Exists(path))
                return false;
            text = File.ReadAllText(path);
            return true;
        }
        catch (Exception)
        {
            text = null;
            return false;
        }
    }

    /// <summary>Kopyalar; yedek zaten varsa ezmez. Kopyalandiysa true.</summary>
    public static bool Backup(string path, string backupPath)
    {
        try
        {
            if (!File.Exists(path) || File.Exists(backupPath))
                return false;
            File.Copy(path, backupPath, false);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Bozuk dosyayi yanina "save.corrupt-yyyyMMdd-HHmmss.json" olarak tasir; yeni yolu dondurur (tasinamadiysa null).</summary>
    public static string Quarantine(string path, string prefix = "save.corrupt")
    {
        try
        {
            if (!File.Exists(path))
                return null;

            string dir = Path.GetDirectoryName(path);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string target = Path.Combine(dir ?? string.Empty, prefix + "-" + stamp + ".json");
            int n = 1;
            while (File.Exists(target))
            {
                target = Path.Combine(dir ?? string.Empty, prefix + "-" + stamp + "-" + n + ".json");
                n++;
            }

            File.Move(path, target);
            return target;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
