using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Dilimin development build'i (yalniz IZOLE kopya, batchmode): olcum icin. EditorBuildSettings'e dokunmaz, yalniz dilim
/// sahnesini derler. AstralPipeline kalite ayarlarinda olmadigi icin varyantlari elenmesin diye build suresince BIR kalite
/// seviyesine atanir ve finally'de geri alinir. Ayar dosyalari bayt bayt karsilastirilir; degisen varsa geri yazilir ve raporlanir.
/// </summary>
public static class AstralPerfBuild
{
    private const string Folder = "D:/TempoBladeStudio/build/slice_perf";
    private static readonly string[] Guarded =
    {
        "ProjectSettings/QualitySettings.asset", "ProjectSettings/GraphicsSettings.asset",
        "ProjectSettings/ProjectSettings.asset", "ProjectSettings/EditorBuildSettings.asset"
    };

    public static void BuildBatch()
    {
        bool ok = false;
        string error = "";
        double sizeMb = 0;
        var changed = new List<object>();
        string root = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/');
        bool isolated = Application.isBatchMode && PlayerSettings.productName.Contains("Izole")
            && string.Equals(root, "D:/TempoBladeStudio/unity/TempoBlade", StringComparison.OrdinalIgnoreCase);
        if (!isolated) error = "yalniz izole kopyada calisir: " + PlayerSettings.productName + " / " + root;
        else
        {
            Dictionary<string, byte[]> before = Guarded.ToDictionary(f => f, File.ReadAllBytes);
            int active = QualitySettings.GetQualityLevel();
            int borrowed = active == 0 ? 1 : 0;
            RenderPipelineAsset original = QualitySettings.GetRenderPipelineAssetAt(borrowed);
            try
            {
                var slice = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(VfxSetup.PipelinePath);
                if (slice == null) throw new InvalidOperationException("dilim pipeline'i yok: " + VfxSetup.PipelinePath);
                // Oyunun kendi build yolundaki shader koruma adimi (TempoBuild.RunBuild ile ayni); yalniz izole kopyada.
                var keeps = typeof(TempoBuild).GetMethod("EnsureShaderKeeps",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                if (keeps == null) throw new InvalidOperationException("TempoBuild.EnsureShaderKeeps bulunamadi");
                object[] keepArgs = { null };
                keeps.Invoke(null, keepArgs);
                if (keepArgs[0] is List<string> keepProblems && keepProblems.Count > 0)
                    throw new InvalidOperationException("korunamayan shader: " + string.Join(", ", keepProblems));
                SetPipeline(borrowed, active, slice);
                Directory.CreateDirectory(Folder);
                WriteExpected(Folder + "/beklenen.txt");
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { SliceRoot.ScenePath },
                    locationPathName = Folder + "/TempoBlade_Izole.exe",
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = BuildOptions.Development
                });
                ok = report.summary.result == BuildResult.Succeeded;
                sizeMb = report.summary.totalSize / 1048576.0;
                if (!ok) error = report.summary.result + ", " + report.summary.totalErrors + " hata";
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                error = e.Message;
                ok = false;
            }
            finally
            {
                SetPipeline(borrowed, active, original);
                AssetDatabase.SaveAssets();
                foreach (string f in Guarded)
                {
                    if (File.ReadAllBytes(f).SequenceEqual(before[f])) continue;
                    changed.Add(f);
                    File.WriteAllBytes(f, before[f]); // kopya ilk haline doner; sessiz gecilmez, rapora yazilir
                }
            }
        }
        AssetStudioCapture.Result(AssetStudioShowcase.ToJson(new Dictionary<string, object>
        {
            ["step"] = "slice-perf-build", ["ok"] = ok, ["error"] = error, ["folder"] = Folder, ["sizeMb"] = sizeMb,
            ["settingsChangedThenRestored"] = changed
        }, -1));
        EditorApplication.Exit(ok ? 0 : 3);
    }

    /// <summary>
    /// Yalniz "beklenen hiza" dosyasini yazar (isolated.py run --method AstralPerfBuild.ExpectedBatch -- -tbExpectedOut yol):
    /// iki ardisik uretimin ayni sonucu verdigini karsilastirmak icin. Sahneyi KAYDETMEZ.
    /// </summary>
    public static void ExpectedBatch()
    {
        bool ok = false;
        string error = "", summary = "";
        try
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-tbExpectedOut");
            if (i < 0 || i + 1 >= args.Length) throw new InvalidOperationException("-tbExpectedOut gerekli");
            summary = WriteExpected(args[i + 1]);
            ok = true;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            error = e.Message;
        }
        AssetStudioCapture.Result(AssetStudioShowcase.ToJson(new Dictionary<string, object>
        {
            ["step"] = "slice-expected", ["ok"] = ok, ["error"] = error, ["summary"] = summary
        }, -1));
        EditorApplication.Exit(ok ? 0 : 3);
    }

    /// <summary>
    /// Statik aglarin dunya sinirlari (koselerden), isiklarin konumu ve yonu, oda engelleri. Cevre, oyunun calisma aninda
    /// alacagi duruşa (ApplyPose) getirilip olculur: sahnede durus yanlissa beklenti yine DOGRU olandir.
    /// Satirlar: POSE | R yol min max | L yol konum yon | B sira merkez.
    /// </summary>
    private static string WriteExpected(string path)
    {
        EditorSceneManager.OpenScene(SliceRoot.ScenePath, OpenSceneMode.Single);
        SliceRoot root = UnityEngine.Object.FindAnyObjectByType<SliceRoot>(FindObjectsInactive.Include);
        if (root == null || root.environment == null) throw new InvalidOperationException("sahnede SliceRoot ya da cevre yok");
        Transform env = root.environment.transform;
        var lines = new List<string> { "POSE\t" + V(env.position) + "\t" + V(env.eulerAngles) + "\t" + V(env.localScale) };
        AstralEnvironment.ApplyPose(env);

        AstralEnvironment data = env.GetComponent<AstralEnvironment>();
        foreach (AstralEnvironment.Mover m in data.movers)
            if (m.target != null)
                foreach (Transform t in m.target.GetComponentsInChildren<Transform>(true))
                    if (GameObjectUtility.AreStaticEditorFlagsSet(t.gameObject, StaticEditorFlags.BatchingStatic))
                        throw new InvalidOperationException("hareketli nesne statik toplulastirmaya girmis: " + t.name);

        int meshes = 0, lights = 0, blockers = 0;
        foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
        {
            if (!GameObjectUtility.AreStaticEditorFlagsSet(r.gameObject, StaticEditorFlags.BatchingStatic)) continue;
            MeshFilter filter = r.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            Matrix4x4 m = r.transform.localToWorldMatrix;
            foreach (Vector3 v in filter.sharedMesh.vertices)
            {
                Vector3 p = m.MultiplyPoint3x4(v);
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            lines.Add("R\t" + SlicePath.Of(r.transform) + "\t" + V(min) + "\t" + V(max));
            meshes++;
        }
        foreach (Light l in env.GetComponentsInChildren<Light>(true))
        {
            lines.Add("L\t" + SlicePath.Of(l.transform) + "\t" + V(l.transform.position) + "\t" + V(l.transform.forward));
            lights++;
        }
        var room = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/AstralSlice/Prefabs/SliceRoom.prefab");
        if (room == null) throw new InvalidOperationException("SliceRoom.prefab bulunamadi");
        foreach (PolygonCollider2D c in room.GetComponentsInChildren<PolygonCollider2D>(true))
        {
            Vector2 sum = Vector2.zero;
            foreach (Vector2 p in c.points) sum += (Vector2)c.transform.TransformPoint(p + c.offset);
            lines.Add("B\t" + blockers + "\t" + V(sum / Mathf.Max(1, c.points.Length)) + "\t" + c.points.Length);
            blockers++;
        }
        // Sira, nesne kimliklerine bagli kalmasin (iki uretim karsilastirilir).
        var sorted = lines.Skip(1).OrderBy(l => l, StringComparer.Ordinal).ToList();
        sorted.Insert(0, lines[0]);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        File.WriteAllText(path, string.Join("\n", sorted) + "\n");
        if (meshes == 0 || lights == 0 || blockers == 0)
            throw new InvalidOperationException($"beklenti eksik: {meshes} ag, {lights} isik, {blockers} engel");
        return $"{meshes} statik ag, {lights} isik, {blockers} engel -> {path}";
    }

    private static string V(Vector3 v) => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:F4} {1:F4} {2:F4}", v.x, v.y, v.z);

    private static void SetPipeline(int level, int active, RenderPipelineAsset asset)
    {
        QualitySettings.SetQualityLevel(level, false);
        QualitySettings.renderPipeline = asset;
        QualitySettings.SetQualityLevel(active, false);
    }
}
