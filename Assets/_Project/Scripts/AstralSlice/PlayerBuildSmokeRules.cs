using System;
using System.Collections.Generic;
using System.IO;

/// <summary>
/// Derleme yoklamasinin (PlayerBuildSmoke) basari sozlesmesi. Saf mantik: Unity'ye dokunmaz, harness sinar.
/// Yoklamanin kendisi yalniz test build'inde derlenir (BuildDefine); bu kurallar girisi olmayan saf koddur, her build'de kalir.
///
/// Her adim uc sonuctan birini alir: Gecti, Kaldi (olculdu ve yanlis) ya da Olculemedi (beklenen kosul suresinde olusmadi,
/// adim hic gorulmedi). Karar ve cikis kodu:
///   Basarili   (0): butun kritik adimlar gecti, gunlukte hata yok.
///   Basarisiz  (2): en az bir adim kaldi ya da gunlukte hata var.
///   Olculemedi (3): kalan adim ve hata yok ama en az bir kritik adim olculemedi (zaman asimi) ya da hic yazilmadi.
///   YalitimYok (4): kayit yalitimi kurulamadi ya da bozuldu; sonuc ne olursa olsun yoklama gecersizdir.
/// </summary>
public static class PlayerBuildSmokeRules
{
    public enum StepResult { Gecti, Kaldi, Olculemedi }
    public enum Verdict { Basarili, Basarisiz, Olculemedi, YalitimYok }

    /// <summary>Basari icin hepsi Gecti olmasi gereken adimlar (sirasi raporun sirasidir). Listede olmayan adim da kalirsa sayilir.</summary>
    public static readonly string[] CriticalSteps =
    {
        "menu", "hub", "hubDuranSaniye", "hubNpc", "oda", "astralOda", "oyunGorunumu", "dusman", "kayitYalitimi"
    };

    /// <summary>Adimin sonucu: kosulu gorulmediyse Olculemedi, gorulduyse degerine gore Gecti ya da Kaldi.</summary>
    public static StepResult Grade(bool measured, bool passed) =>
        !measured ? StepResult.Olculemedi : passed ? StepResult.Gecti : StepResult.Kaldi;

    public static Verdict Decide(IDictionary<string, StepResult> steps, int errorCount, bool isolated)
    {
        if (!isolated) return Verdict.YalitimYok;
        if (errorCount > 0 || Failed(steps).Count > 0) return Verdict.Basarisiz;
        return Unmeasured(steps).Count > 0 ? Verdict.Olculemedi : Verdict.Basarili;
    }

    /// <summary>Kalan adimlar: once kritik adimlar kendi sirasiyla, sonra digerleri.</summary>
    public static List<string> Failed(IDictionary<string, StepResult> steps) => Collect(steps, StepResult.Kaldi, false);

    /// <summary>Olculemeyen adimlar; hic yazilmamis kritik adim da olculemedi sayilir (yoklama yarida kaldi).</summary>
    public static List<string> Unmeasured(IDictionary<string, StepResult> steps) => Collect(steps, StepResult.Olculemedi, true);

    private static List<string> Collect(IDictionary<string, StepResult> steps, StepResult wanted, bool missingCounts)
    {
        var names = new List<string>();
        foreach (string name in CriticalSteps)
        {
            bool known = steps != null && steps.TryGetValue(name, out StepResult r) ? r == wanted : missingCounts;
            if (known) names.Add(name);
        }
        if (steps != null)
            foreach (KeyValuePair<string, StepResult> pair in steps)
                if (pair.Value == wanted && Array.IndexOf(CriticalSteps, pair.Key) < 0) names.Add(pair.Key);
        return names;
    }

    public static int ExitCode(Verdict verdict)
    {
        switch (verdict)
        {
            case Verdict.Basarili: return 0;
            case Verdict.Basarisiz: return 2;
            case Verdict.Olculemedi: return 3;
            default: return 4;
        }
    }

    public static string Name(Verdict verdict)
    {
        switch (verdict)
        {
            case Verdict.Basarili: return "basarili";
            case Verdict.Basarisiz: return "basarisiz";
            case Verdict.Olculemedi: return "olculemedi";
            default: return "yalitimYok";
        }
    }

    /// <summary>
    /// Raporun basi. Ilk satir eski bicimdeki "ok=True/False" satiridir (yalniz Basarili iken True); ardindan sonuc,
    /// cikis kodu, kalan ve olculemeyen adimlar gelir. Cagiran olculen degerleri ve hata satirlarini ardina ekler.
    /// </summary>
    public static List<string> Header(Verdict verdict, IDictionary<string, StepResult> steps)
    {
        return new List<string>
        {
            "ok=" + (verdict == Verdict.Basarili),
            "sonuc=" + Name(verdict),
            "cikisKodu=" + ExitCode(verdict),
            "kalan=" + string.Join(",", Failed(steps)),
            "olculemeyen=" + string.Join(",", Unmeasured(steps))
        };
    }

    // ---- test / yayin build ayrimi (K51) ----

    /// <summary>
    /// Yoklamanin (PlayerBuildSmoke) derlendigi simge. Kalici proje ayarlarina YAZILMAZ: yalniz test build'ine, o build'e ozel
    /// verilir (AstralPlayerBuild, BuildPlayerOptions.extraScriptingDefines). PlayerBuildSmoke.cs'in basindaki kosul bu adi kullanir.
    /// </summary>
    public const string BuildDefine = "TB_SMOKE";

    /// <summary>Otomasyon build'inin (AstralPlayerBuild.BuildWindows) test build'i bayragi. Yoksa build yayin build'idir.</summary>
    public const string BuildFlag = "-tbTestBuild";

    /// <summary>Build'e ozel ek simgeler: yalniz test build'i bayragi verildiyse yoklama simgesi; yoksa bos (yayin build'i).</summary>
    public static string[] BuildDefines(string[] commandLine) =>
        commandLine != null && Array.IndexOf(commandLine, BuildFlag) >= 0 ? new[] { BuildDefine } : new string[0];

    /// <summary>Noktali virgulle ayrilmis simge listesinde yoklama simgesi var mi (kalici listede olmasi yayin build'ine sizdirir).</summary>
    public static bool HasBuildDefine(string defineList)
    {
        if (string.IsNullOrEmpty(defineList)) return false;
        foreach (string part in defineList.Split(';', ','))
            if (part.Trim() == BuildDefine) return true;
        return false;
    }

    /// <summary>Yol verilen klasorun kendisi ya da icinde mi (yoklama ciktisi kayit klasorune yazilmasin).</summary>
    public static bool IsInside(string path, string directory)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(directory)) return false;
        string p = Path.GetFullPath(path).Replace('\\', '/').TrimEnd('/') + "/";
        string d = Path.GetFullPath(directory).Replace('\\', '/').TrimEnd('/') + "/";
        return p.StartsWith(d, StringComparison.OrdinalIgnoreCase);
    }
}
