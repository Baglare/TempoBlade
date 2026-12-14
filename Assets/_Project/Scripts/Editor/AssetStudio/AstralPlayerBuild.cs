using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

/// <summary>
/// Windows oyun derlemesi (yalniz batchmode; izole kopyada). Cikti klasoru "-tbBuildOut KLASOR". Sahneler Build Settings'ten;
/// AstralAssetRegistryBuilder derleme oncesi yeni gorunumun varliklarini Resources'a baglar. Son satir TB_RESULT.
///
/// YAYIN / TEST (K51): bayraksiz build yayin build'idir; derleme yoklamasi (PlayerBuildSmoke) icine DERLENMEZ, "-tbSmoke"
/// hicbir sey yapmaz. "-tbTestBuild" verilirse test build'i alinir: TB_SMOKE simgesi YALNIZ bu build'e eklenir
/// (extraScriptingDefines); kalici simge listesi ve proje ayarlari degismez. Sonuc satirindaki "smoke" hangisinin
/// alindigini soyler. Kalici listede TB_SMOKE varsa yayin build'i alinmaz (yoklama sizardi).
/// </summary>
/// <summary>
/// S31: test kaydinin (TestBuildAssetRegistrySO) build'e girisi. Kalici yeri Resources disidir; test build'i derleme
/// suresince StagedPath'e tasinir ve finally ile geri konur (MoveAsset GUID'i korur, referanslar bozulmaz). Yayin build'inden
/// once kayit Resources'ta kalmissa (yarim kalan test build'i) geri tasinir.
/// </summary>
public static class TestBuildAssetStaging
{
    /// <summary>test: true ise kaydi Resources'a tasir ve true doner (geri konmali). Yayin: kaydin Resources disinda oldugunu garanti eder.</summary>
    public static bool Prepare(bool test)
    {
        bool atStage = AssetDatabase.LoadMainAssetAtPath(TestBuildAssetRegistrySO.StagedPath) != null;
        bool atHome = AssetDatabase.LoadMainAssetAtPath(TestBuildAssetRegistrySO.EditorPath) != null;
        // Iki kopya (eski kopya/senkron artigi): hangisinin gecerli oldugu belli degil; build durur, sessizce sizdirmaz.
        if (atStage && atHome) throw new InvalidOperationException("test kaydi iki yerde: " + TestBuildAssetRegistrySO.StagedPath
                                                                   + " silinmeli (gecerli kayit " + TestBuildAssetRegistrySO.EditorPath + ")");
        if (!test)
        {
            if (atStage) Move(TestBuildAssetRegistrySO.StagedPath, TestBuildAssetRegistrySO.EditorPath); // yarim kalan test build'i
            return false;
        }
        if (atStage) return true; // onceki yarim kosudan yerinde; bitince geri konur
        if (!atHome) throw new InvalidOperationException("test kaydi yok: " + TestBuildAssetRegistrySO.EditorPath);
        Move(TestBuildAssetRegistrySO.EditorPath, TestBuildAssetRegistrySO.StagedPath);
        return true;
    }

    public static void Restore()
    {
        if (AssetDatabase.LoadMainAssetAtPath(TestBuildAssetRegistrySO.StagedPath) != null)
            Move(TestBuildAssetRegistrySO.StagedPath, TestBuildAssetRegistrySO.EditorPath);
    }

    private static void Move(string from, string to)
    {
        string err = AssetDatabase.MoveAsset(from, to);
        if (!string.IsNullOrEmpty(err)) throw new InvalidOperationException("test kaydi tasinamadi: " + err);
        AssetDatabase.SaveAssets();
    }
}

public static class AstralPlayerBuild
{
    public static void BuildWindows()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-tbBuildOut");
        string outDir = i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        string error = null;
        BuildReport report = null;
        string[] defines = PlayerBuildSmokeRules.BuildDefines(args); // bos: yayin build'i
        bool staged = false;
        try
        {
            if (string.IsNullOrEmpty(outDir)) throw new ArgumentException("-tbBuildOut yok");
            if (defines.Length == 0 && PlayerBuildSmokeRules.HasBuildDefine(PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone)))
                throw new InvalidOperationException("kalici simge listesinde " + PlayerBuildSmokeRules.BuildDefine
                    + " var: yayin build'ine derleme yoklamasi girerdi (test build'i icin " + PlayerBuildSmokeRules.BuildFlag + ")");
            Directory.CreateDirectory(outDir);
            // Dilim pipeline'i calisirken QualitySettings'e takilir; URP derlemede yalniz kalite seviyelerini gorur. Etiket
            // (UniversalRenderPipelineGlobalSettings: IncludeAdditionalRPAssets) olmazsa SSAO vb. kaynaklari ayiklanir.
            var slice = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(VfxSetup.PipelinePath);
            if (slice == null || !AssetDatabase.GetLabels(slice).Contains("AstralBuild"))
                throw new InvalidOperationException("dilim pipeline'i AstralBuild etiketli degil: " + VfxSetup.PipelinePath);
            // Oyunun kendi build yolundaki shader koruma adimi (TempoBuild.RunBuild ile ayni).
            var keeps = typeof(TempoBuild).GetMethod("EnsureShaderKeeps",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (keeps == null) throw new InvalidOperationException("TempoBuild.EnsureShaderKeeps bulunamadi");
            object[] keepArgs = { null };
            keeps.Invoke(null, keepArgs);
            if (keepArgs[0] is System.Collections.Generic.List<string> keepProblems && keepProblems.Count > 0)
                throw new InvalidOperationException("korunamayan shader: " + string.Join(", ", keepProblems));
            // Menudeki surum satiri (TempoBuild ile ayni dosya); damga betikten gelir: -tbStamp "Studio 05.12.2026 - abc1234".
            int st = Array.IndexOf(args, "-tbStamp");
            if (st >= 0 && st + 1 < args.Length)
            {
                Directory.CreateDirectory("Assets/_Project/Resources");
                File.WriteAllText("Assets/_Project/Resources/BuildInfo.txt", args[st + 1] + "\n", new System.Text.UTF8Encoding(false));
                AssetDatabase.ImportAsset("Assets/_Project/Resources/BuildInfo.txt", ImportAssetOptions.ForceUpdate);
            }
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            // S31: test kaydi (kukla, ek silahlar) yalniz test build'inde Resources'a girer; yayin build'inde Resources disinda.
            staged = TestBuildAssetStaging.Prepare(defines.Length > 0);
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(outDir, PlayerSettings.productName + ".exe"),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
                extraScriptingDefines = defines,
            });
            if (report.summary.result != BuildResult.Succeeded) error = "sonuc " + report.summary.result + ", hata " + report.summary.totalErrors;
        }
        catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
        finally { if (staged) TestBuildAssetStaging.Restore(); }
        var reg = AssetDatabase.LoadAssetAtPath<AstralAssetRegistry>(AstralAssetRegistryBuilder.AssetPath);
        string json = "{\"step\":\"player-build\",\"ok\":" + (error == null ? "true" : "false")
                      + ",\"bytes\":" + (report != null ? report.summary.totalSize : 0)
                      + ",\"seconds\":" + (report != null ? (int)report.summary.totalTime.TotalSeconds : 0)
                      + ",\"kayit\":" + (reg != null ? reg.entries.Count : 0)
                      + ",\"smoke\":" + (defines.Length > 0 ? "true" : "false")
                      + ",\"error\":\"" + (error ?? "").Replace("\\", "/").Replace("\"", "'") + "\"}";
        AssetStudioCapture.Result(json);
        EditorApplication.Exit(error == null ? 0 : 3);
    }
}
