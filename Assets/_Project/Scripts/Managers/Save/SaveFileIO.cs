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
                // Bazi dosya sistemlerinde Replace desteklenmez: kopyalayip gecici dosyayi sil.
                File.Copy(tmp, path, true);
                File.Delete(tmp);
            }
        }
        else
        {
            File.Move(tmp, path);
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
    public static string Quarantine(string path)
    {
        try
        {
            if (!File.Exists(path))
                return null;

            string dir = Path.GetDirectoryName(path);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string target = Path.Combine(dir ?? string.Empty, "save.corrupt-" + stamp + ".json");
            int n = 1;
            while (File.Exists(target))
            {
                target = Path.Combine(dir ?? string.Empty, "save.corrupt-" + stamp + "-" + n + ".json");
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
