using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

/// <summary>
/// Windows oyun derlemesi (yalniz batchmode; izole kopyada). Cikti klasoru "-tbBuildOut KLASOR". Sahneler Build Settings'ten;
/// AstralAssetRegistryBuilder derleme oncesi yeni gorunumun varliklarini Resources'a baglar. Son satir TB_RESULT.
/// </summary>
public static class AstralPlayerBuild
{
    public static void BuildWindows()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-tbBuildOut");
        string outDir = i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        string error = null;
        BuildReport report = null;
        try
        {
            if (string.IsNullOrEmpty(outDir)) throw new ArgumentException("-tbBuildOut yok");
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
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(outDir, PlayerSettings.productName + ".exe"),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            });
            if (report.summary.result != BuildResult.Succeeded) error = "sonuc " + report.summary.result + ", hata " + report.summary.totalErrors;
        }
        catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
        var reg = AssetDatabase.LoadAssetAtPath<AstralAssetRegistry>(AstralAssetRegistryBuilder.AssetPath);
        string json = "{\"step\":\"player-build\",\"ok\":" + (error == null ? "true" : "false")
                      + ",\"bytes\":" + (report != null ? report.summary.totalSize : 0)
                      + ",\"seconds\":" + (report != null ? (int)report.summary.totalTime.TotalSeconds : 0)
                      + ",\"kayit\":" + (reg != null ? reg.entries.Count : 0)
                      + ",\"error\":\"" + (error ?? "").Replace("\\", "/").Replace("\"", "'") + "\"}";
        AssetStudioCapture.Result(json);
        EditorApplication.Exit(error == null ? 0 : 3);
    }
}
