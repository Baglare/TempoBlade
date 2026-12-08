using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

// Onaylanmis tasarim kararlari 2026-12-08, Arayuz hatti. K51: derleme yoklamasi (PlayerBuildSmoke) Developer Mode test
// altyapisina ayrilir; normal yayin build'ine derlenmez. Sandbox, parmak izi ve cikis kodu sozlesmesi (K44/K45) korunur;
// onlarin testleri MimariGorselTests.cs'tedir.
// Gercek build'i harness alamaz: burada (1) build'e ozel simge karari (saf), (2) kaynaklarin ayrimi tasiyan yapisi sinanir.
// (K24 cift tiklama Overhaul harness'inde: Tools/OverhaulHarness/KararArayuzTests.cs)
public static partial class Program
{
    private static string KararArayuzKaynak(params string[] parts)
    {
        string path = Path.Combine(Kok(), "Assets", "_Project", "Scripts");
        foreach (string p in parts) path = Path.Combine(path, p);
        return File.ReadAllText(path).Replace("\r\n", "\n");
    }

    /// <summary>Satir yorumlarini atar (kaba: "//" sonrasi). Kaynakta tip adinin KODDA gecip gecmedigine bakmak icin.</summary>
    private static string KararArayuzKod(string source)
    {
        var lines = new List<string>();
        foreach (string line in source.Split('\n'))
        {
            int i = line.IndexOf("//", StringComparison.Ordinal);
            lines.Add(i >= 0 ? line.Substring(0, i) : line);
        }
        return string.Join("\n", lines);
    }

    private static void KararArayuzSmokeSimge()
    {
        Eq("yoklama simgesi", "TB_SMOKE", PlayerBuildSmokeRules.BuildDefine);
        Eq("bayrak yok: yayin build'i, ek simge yok", 0, PlayerBuildSmokeRules.BuildDefines(new[] { "Unity.exe", "-batchmode", "-tbBuildOut", "D:/out" }).Length);
        Eq("komut satiri yok: ek simge yok", 0, PlayerBuildSmokeRules.BuildDefines(null).Length);
        Eq("bos komut satiri: ek simge yok", 0, PlayerBuildSmokeRules.BuildDefines(new string[0]).Length);
        string[] test = PlayerBuildSmokeRules.BuildDefines(new[] { "Unity.exe", "-tbBuildOut", "D:/out", PlayerBuildSmokeRules.BuildFlag });
        Check("test build'i bayragi: yalniz yoklama simgesi", test.Length == 1 && test[0] == PlayerBuildSmokeRules.BuildDefine, string.Join(";", test));
        // Oyunun kendi bayragi ("-tbSmoke DOSYA") build bayragi degildir: editore verilse de simge eklenmez.
        Eq("oyunun -tbSmoke bayragi build simgesi eklemez", 0, PlayerBuildSmokeRules.BuildDefines(new[] { "-tbSmoke", "D:/out/smoke.txt" }).Length);
        Eq("bayrak buyuk-kucuk harfe duyarli (yanlis yazim yayin build'i verir)", 0,
            PlayerBuildSmokeRules.BuildDefines(new[] { PlayerBuildSmokeRules.BuildFlag.ToUpperInvariant() }).Length);
        // Yayin build'inin Assembly-CSharp.dll'inde "-tbSmoke" dizgisi aranarak ayrim kanitlanir: build bayragi onu icermesin.
        Check("build bayragi oyunun bayragini icermez", PlayerBuildSmokeRules.BuildFlag.IndexOf("-tbSmoke", StringComparison.OrdinalIgnoreCase) < 0,
            PlayerBuildSmokeRules.BuildFlag);

        Check("kalici liste bos: simge yok", !PlayerBuildSmokeRules.HasBuildDefine("") && !PlayerBuildSmokeRules.HasBuildDefine(null));
        Check("kalici listede tek basina", PlayerBuildSmokeRules.HasBuildDefine("TB_SMOKE"));
        Check("kalici listede digerlerinin arasinda", PlayerBuildSmokeRules.HasBuildDefine("FOO;TB_SMOKE;BAR"));
        Check("bosluklu yazim da yakalanir", PlayerBuildSmokeRules.HasBuildDefine("FOO; TB_SMOKE ;BAR"));
        Check("virgullu yazim da yakalanir", PlayerBuildSmokeRules.HasBuildDefine("FOO,TB_SMOKE"));
        Check("benzer ad simge sayilmaz", !PlayerBuildSmokeRules.HasBuildDefine("TB_SMOKE_X;XTB_SMOKE;TB_SLICE_BENCH"));
    }

    private static void KararArayuzSmokeKaynak()
    {
        string smoke = KararArayuzKaynak("AstralSlice", "PlayerBuildSmoke.cs");
        string guard = "#if UNITY_EDITOR || DEVELOPMENT_BUILD || " + PlayerBuildSmokeRules.BuildDefine;
        var code = new List<string>();
        foreach (string line in KararArayuzKod(smoke).Split('\n'))
            if (line.Trim().Length > 0) code.Add(line.TrimEnd());
        Check("yoklama dosyasinin ilk kod satiri derleme kosulu", code.Count > 0 && code[0] == guard, code.Count > 0 ? code[0] : "bos");
        Check("yoklama dosyasinin son satiri #endif", code.Count > 0 && code[code.Count - 1] == "#endif", code.Count > 0 ? code[code.Count - 1] : "bos");
        Eq("dosyada tek kosul var (yari acik bolum yok)", 2, Regex.Matches(smoke, @"(?m)^\s*#(if|elif|else|endif)\b").Count);
        Check("oyunun bayragi yalniz bu dosyada okunur", smoke.Contains("private const string Flag = \"-tbSmoke\";"));

        // K44/K45 sozlesmesi yerinde: yalitim ilk sahneden once, parmak izi once ve sonra, cikis kodu kuraldan.
        Check("yalitim ilk sahneden once kurulur (BeforeSceneLoad -> Isolate)",
            Regex.IsMatch(smoke, @"RuntimeInitializeLoadType\.BeforeSceneLoad\)\]\s*private static void Isolate\(\)"));
        Check("Isolate kayit yalitimini acar", smoke.Contains("SaveSandbox.Enter();"));
        Eq("gercek kayit parmak izi once ve sonra alinir", 2, Regex.Matches(smoke, @"Fingerprint\(saveDir\)").Count);
        Check("cikis kodu kuraldan gelir", smoke.Contains("PlayerBuildSmokeRules.ExitCode(verdict)") && smoke.Contains("Application.Quit(code);"));
        Eq("cikis kodlari: 0 basarili", 0, PlayerBuildSmokeRules.ExitCode(PlayerBuildSmokeRules.Verdict.Basarili));
        Eq("cikis kodlari: 2 basarisiz", 2, PlayerBuildSmokeRules.ExitCode(PlayerBuildSmokeRules.Verdict.Basarisiz));
        Eq("cikis kodlari: 3 olculemedi", 3, PlayerBuildSmokeRules.ExitCode(PlayerBuildSmokeRules.Verdict.Olculemedi));
        Eq("cikis kodlari: 4 yalitim yok", 4, PlayerBuildSmokeRules.ExitCode(PlayerBuildSmokeRules.Verdict.YalitimYok));

        // Yayin build'inde tip yok: oyun kodunda (Editor disi) baska hicbir dosya PlayerBuildSmoke tipine dayanmamali,
        // yoksa yayin build'i derlenmez. (PlayerBuildSmokeRules saf kuraldir, her build'de kalir.)
        string scripts = Path.Combine(Kok(), "Assets", "_Project", "Scripts");
        var users = new List<string>();
        int scanned = 0;
        foreach (string file in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories))
        {
            string rel = file.Substring(scripts.Length + 1).Replace('\\', '/');
            if (rel == "AstralSlice/PlayerBuildSmoke.cs" || rel.StartsWith("Editor/") || rel.Contains("/Editor/")) continue;
            scanned++;
            if (Regex.IsMatch(KararArayuzKod(File.ReadAllText(file)), @"\bPlayerBuildSmoke\b")) users.Add(rel);
        }
        Check("oyun kaynaklari tarandi", scanned > 100, scanned.ToString());
        Check("oyun kodunda yoklama tipine baska dayanan yok", users.Count == 0, string.Join(", ", users));

        // Yayin build'i (kullanici: TempoBuild) simge vermez, development build almaz, kalici listeyi yazmaz; on kontrolde denetler.
        string release = KararArayuzKod(KararArayuzKaynak("Editor", "TempoBuild.cs"));
        Check("yayin build'i build'e ozel simge vermez", !release.Contains("extraScriptingDefines") && !release.Contains("BuildDefines("));
        Check("yayin build'i development build degil", !release.Contains("BuildOptions.Development") && release.Contains("options = BuildOptions.None"));
        Check("yayin build'i kalici simge listesini yazmaz", !release.Contains("SetScriptingDefineSymbols"));
        Check("yayin on kontrolu kalici listede yoklama simgesini arar",
            release.Contains("CheckReleaseDefines(report);") && release.Contains("PlayerBuildSmokeRules.HasBuildDefine("));

        // Otomasyon build'i: simge yalniz bayrakla ve yalniz o build'e; bayraksiz yayin build'idir.
        string auto = KararArayuzKod(KararArayuzKaynak("Editor", "AssetStudio", "AstralPlayerBuild.cs"));
        Check("otomasyon build'i simgeyi kuraldan alir", auto.Contains("PlayerBuildSmokeRules.BuildDefines(args)"));
        Check("otomasyon build'i simgeyi yalniz o build'e verir", auto.Contains("extraScriptingDefines = defines") && !auto.Contains("SetScriptingDefineSymbols"));
        Check("otomasyon build'i development build degil", !auto.Contains("BuildOptions.Development"));
        Check("otomasyon yayin build'i kalici listede simge varsa durur", auto.Contains("PlayerBuildSmokeRules.HasBuildDefine("));
        Check("otomasyon sonucu hangi build'in alindigini yazar", auto.Contains("\\\"smoke\\\":"));
    }
}
