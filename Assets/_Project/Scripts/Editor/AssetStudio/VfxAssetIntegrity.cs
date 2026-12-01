using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Dilim Play'de oynaninca proje dosyalari kirlenmemeli. Yalniz izole kopya, batchmode (AssetDatabase.SaveAssets cagirir):
///   isolated.py run --method VfxAssetIntegrity.StartBatch --no-quit --expect-result -- -tbVfxAssets
/// Tur A (proje ayariyla): T0 -> T4 -> T0, sahne Play'de kapatilir, Play'den cikilir.
/// Tur B (domain reload kapali): T4 yarim acikken Play'den cikilir (en kotu an).
/// T4'un ortasinda, T4'te, T0'a donunce, sahne kapaninca ve Edit Mode'da SaveAssets; her adimda dosyalarin SHA-256'si.
/// Ayrica varliklarin bellekteki serilesmis hali karsilastirilir (dirty olmayan degisiklik de yakalansin).
/// T4, AstralTempoDriver onizlemesiyle acilir: gercek T4 ile ayni cizim yolu.
/// </summary>
[InitializeOnLoad]
public static class VfxAssetIntegrity
{
    private const string Flag = "-tbVfxAssets";
    private const string Out = "D:/TempoBladeStudio/work/render-vfx/varlik";
    private const string Key = "TempoBlade.VfxAssetIntegrity.";
    private static readonly string[] Extensions = { ".mat", ".asset", ".prefab", ".unity", ".controller", ".lighting", ".renderTexture" };
    private static readonly string[] SliceRoots = { "Assets/_Project/AstralSlice/", "Assets/_Project/Art/Generated/" };

    private static IEnumerator routine;

    static VfxAssetIntegrity()
    {
        if (!Application.isBatchMode || !HasArg(Flag)) return;
        EditorApplication.playModeStateChanged += OnState;
        // Domain reload acikken bu kurucu EnteredPlayMode'dan once calisir; olay kacmaz.
    }

    private static bool HasArg(string a) => Array.IndexOf(Environment.GetCommandLineArgs(), a) >= 0;

    private static string Round
    {
        get => SessionState.GetString(Key + "round", "");
        set => SessionState.SetString(Key + "round", value);
    }

    public static void StartBatch()
    {
        if (!Application.isBatchMode || !HasArg(Flag))
        {
            Debug.LogError("VfxAssetIntegrity yalniz batchmode'da ve " + Flag + " argumaniyla calisir.");
            return;
        }
        Directory.CreateDirectory(Out);
        foreach (string f in Directory.GetFiles(Out)) File.Delete(f);
        SessionState.SetBool(Key + "optionsOn", EditorSettings.enterPlayModeOptionsEnabled);
        SessionState.SetInt(Key + "options", (int)EditorSettings.enterPlayModeOptions);
        EditorSceneManager.OpenScene(SliceRoot.ScenePath, OpenSceneMode.Single);
        // Testten once kirli olan bir sey sonuca karismasin: once kaydet, sonra taban olarak al.
        AssetDatabase.SaveAssets();
        Write("taban_dosya.txt", HashFiles());
        Write("taban_bellek.txt", HashMemory());
        Note("onceki ayar", "enterPlayModeOptions " + EditorSettings.enterPlayModeOptionsEnabled + "/" + EditorSettings.enterPlayModeOptions);
        Note("eclipse taban _Coverage", Coverage());
        Note("calisma ani Astral malzemesi (baslangic)", RuntimeMaterials());
        Enter("A");
    }

    private static void Enter(string round)
    {
        Round = round;
        int ticks = 0;
        EditorApplication.CallbackFunction enter = null;
        enter = () =>
        {
            if (++ticks < 10) return; // StartSceneBootstrap'in gecikmeli cagrisi bitsin
            EditorApplication.update -= enter;
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SliceRoot.ScenePath);
            EditorApplication.EnterPlaymode();
        };
        EditorApplication.update += enter;
    }

    private static void OnState(PlayModeStateChange state)
    {
        if (Round == "") return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            routine = Play(Round == "B");
            EditorApplication.update += Tick;
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            EditorApplication.update -= Tick;
            routine = null;
            string round = Round;
            if (round == "B")
            {
                EditorSettings.enterPlayModeOptions = (EnterPlayModeOptions)SessionState.GetInt(Key + "options", 0);
                EditorSettings.enterPlayModeOptionsEnabled = SessionState.GetBool(Key + "optionsOn", true);
            }
            Check(round + " Edit Mode (SaveAssets oncesi)");
            AssetDatabase.SaveAssets();
            Check(round + " Edit Mode (SaveAssets sonrasi)");
            CheckMemory(round + " Edit Mode");
            Note(round + " sonu calisma ani Astral malzemesi", RuntimeMaterials());
            Note(round + " sonu dilim kapisi / T4", AstralSlice.Active + " / " + F(AstralGlitch.Eclipse));
            if (round == "A")
            {
                EditorSettings.enterPlayModeOptionsEnabled = true;
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
                Enter("B");
            }
            else Finish();
        }
    }

    private static void Tick()
    {
        try
        {
            if (routine != null && routine.MoveNext()) return;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Problem("surucu istisnasi: " + e.Message);
        }
        EditorApplication.update -= Tick;
        routine = null;
        EditorApplication.ExitPlaymode();
    }

    private static IEnumerator Play(bool leaveDuringEclipse)
    {
        string name = Round;
        double began = EditorApplication.timeSinceStartup;
        while ((SliceRoot.Instance == null || SliceRoot.Instance.Player == null || AstralTempoDriver.Instance == null || IsoStage.ActiveCamera == null)
               && EditorApplication.timeSinceStartup - began < 90.0)
            yield return null;
        AstralTempoDriver tempo = AstralTempoDriver.Instance;
        Camera cam = IsoStage.ActiveCamera;
        if (tempo == null || cam == null || !AstralSlice.Active)
        {
            Problem(name + ": dilim acilmadi (olculmedi)");
            yield break;
        }
        cam.aspect = 1920f / 1080f;
        SliceState.lockedTier = 0;
        for (float t = Time.unscaledTime; Time.unscaledTime - t < 2.5f;) yield return null;
        Shot(cam, name + "_T0_once.png");
        Check(name + " T0");

        for (int i = 0; i < 20; i++) yield return null; // cekim ve ozet uzun kare yapar; surucu T4'u atlamasin
        tempo.SetTaskinPreviewRemaining(0.6f);
        tempo.SetTaskinVisual(true);
        for (float t = Time.unscaledTime; Time.unscaledTime - t < 5f && AstralGlitch.Eclipse < 0.35f;) yield return null;
        float middle = AstralGlitch.Eclipse;
        Shot(cam, name + "_T4_yarim.png");
        Note(name + " yarim T4", "tutulma " + F(middle) + ", asset _Coverage " + Coverage());
        if (middle < 0.3f || middle > 0.97f) Problem(name + ": yarim T4 yakalanamadi (" + F(middle) + ")");
        CheckMemory(name + " yarim T4");
        AssetDatabase.SaveAssets();
        Check(name + " yarim T4 (Play'de SaveAssets)");
        for (int i = 0; i < 3; i++) yield return null; // kayittan sonra da cizilsin
        if (leaveDuringEclipse)
        {
            // Kayit uzun kare yapar ve T4 tamamlanir: kapanisa gecilir, yarim aciklikta cizilip Play'den cikilir.
            for (int i = 0; i < 20; i++) yield return null;
            tempo.SetTaskinVisual(false);
            for (float t = Time.unscaledTime; Time.unscaledTime - t < 5f && AstralGlitch.Eclipse > 0.65f;) yield return null;
            Shot(cam, name + "_cikis.png");
            if (AstralGlitch.Eclipse < 0.03f || AstralGlitch.Eclipse > 0.97f) Problem(name + ": yarim T4'te cikilamadi");
            Note(name + " cikis ani", "tutulma " + F(AstralGlitch.Eclipse));
            yield break;
        }

        for (float t = Time.unscaledTime; Time.unscaledTime - t < 3f;) yield return null;
        Shot(cam, name + "_T4.png");
        Note(name + " tam T4", "tutulma " + F(AstralGlitch.Eclipse));
        AssetDatabase.SaveAssets();
        Check(name + " tam T4 (Play'de SaveAssets)");

        for (int i = 0; i < 20; i++) yield return null;
        tempo.SetTaskinVisual(false);
        for (float t = Time.unscaledTime; Time.unscaledTime - t < 5f && AstralGlitch.Eclipse > 0.65f;) yield return null;
        Shot(cam, name + "_T4_kapanirken.png"); // batch'te gecis yalniz cekimde cizilir; cekimsiz denetim bos olurdu
        Note(name + " T4 kapanirken", "tutulma " + F(AstralGlitch.Eclipse) + ", asset _Coverage " + Coverage());
        if (AstralGlitch.Eclipse < 0.03f || AstralGlitch.Eclipse > 0.97f) Problem(name + ": T4 kapanisi yakalanamadi");
        CheckMemory(name + " T4 kapanirken");
        AssetDatabase.SaveAssets();
        Check(name + " T4 kapanirken (Play'de SaveAssets)");
        for (float t = Time.unscaledTime; Time.unscaledTime - t < 3f;) yield return null;
        Shot(cam, name + "_T0_sonra.png");
        Note(name + " T0'a donus", "tutulma " + F(AstralGlitch.Eclipse) + ", asset _Coverage " + Coverage());
        AssetDatabase.SaveAssets();
        Check(name + " T0'a donus (Play'de SaveAssets)");

        // Sahne degisimi: bos sahne acilir, dilim sahnesi kapatilir.
        Scene slice = SceneManager.GetSceneByPath(SliceRoot.ScenePath);
        Scene empty = SceneManager.CreateScene("VarlikDenetimi_Bos");
        SceneManager.SetActiveScene(empty);
        AsyncOperation unload = slice.IsValid() ? SceneManager.UnloadSceneAsync(slice) : null;
        if (unload == null) Problem(name + ": dilim sahnesi kapatilamadi");
        for (float t = Time.unscaledTime; Time.unscaledTime - t < 10f && unload != null && !unload.isDone;) yield return null;
        for (float t = Time.unscaledTime; Time.unscaledTime - t < 1f;) yield return null;
        UnityEngine.Rendering.RenderPipelineAsset pipeline = QualitySettings.renderPipeline;
        Note(name + " sahne kapaninca", "dilim kapisi " + AstralSlice.Active + ", pipeline " + (pipeline != null ? pipeline.name : "yok")
             + ", calisma ani Astral malzemesi " + RuntimeMaterials());
        if (AstralSlice.Active) Problem(name + ": sahne kapaninca dilim kapisi acik kaldi");
        if (pipeline != null && AssetDatabase.GetAssetPath(pipeline) == VfxSetup.PipelinePath) Problem(name + ": sahne kapaninca dilim pipeline'i kaldi");
        AssetDatabase.SaveAssets();
        Check(name + " sahne kapaninca (Play'de SaveAssets)");
    }

    // ------------------------------------------------------------------ olcum

    private static string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);

    private static string Coverage()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/AstralSlice/Settings/M_AstralEclipse.mat");
        return m != null ? F(m.GetFloat("_Coverage")) : "yok";
    }

    // Diske kaydedilmeyen Astral malzemeleri (ekran gecisi ve olasi kopyalar), shader basina sayi.
    private static string RuntimeMaterials()
    {
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
        {
            if (m == null || m.shader == null || EditorUtility.IsPersistent(m) || !m.shader.name.Contains("Astral")) continue;
            counts.TryGetValue(m.shader.name, out int n);
            counts[m.shader.name] = n + 1;
        }
        var sb = new StringBuilder();
        foreach (KeyValuePair<string, int> c in counts) sb.Append(c.Key).Append(" x").Append(c.Value).Append("; ");
        return sb.Length > 0 ? sb.ToString().Trim() : "yok";
    }

    private static bool IsSlice(string path)
    {
        foreach (string root in SliceRoots)
            if (path.StartsWith(root, StringComparison.Ordinal)) return true;
        return false;
    }

    private static string Sha(byte[] data)
    {
        using (SHA256 sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
    }

    private static SortedDictionary<string, string> HashFiles()
    {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string root in new[] { "Assets", "ProjectSettings" })
            foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                if (Array.IndexOf(Extensions, Path.GetExtension(file)) >= 0)
                    result[file.Replace('\\', '/')] = Sha(File.ReadAllBytes(file));
        return result;
    }

    // Dilimin malzeme ve ScriptableObject varliklari (alt varliklar dahil: renderer ozellikleri, Volume bilesenleri).
    private static SortedDictionary<string, string> HashMemory()
    {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string guid in AssetDatabase.FindAssets("t:Material t:ScriptableObject", new[] { "Assets/_Project/AstralSlice", "Assets/_Project/Art/Generated" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".mat", StringComparison.Ordinal) && !path.EndsWith(".asset", StringComparison.Ordinal)) continue;
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (!(o is Material) && !(o is ScriptableObject)) continue;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out string _, out long id);
                // Nesne kimlikleri (instanceID/entityId) oturumdan oturuma degisir, icerik degildir.
                string json = System.Text.RegularExpressions.Regex.Replace(
                    EditorJsonUtility.ToJson(o), "\"(instanceID|entityId)\":\\s*(\"[^\"]*\"|[^,}]*)", "\"ref\":0");
                result[path + "#" + id + "#" + o.name] = Sha(Encoding.UTF8.GetBytes(json));
            }
        }
        return result;
    }

    private static void Check(string step)
    {
        List<string> changed = Compare(Read("taban_dosya.txt"), HashFiles(), out int total);
        var slice = changed.FindAll(IsSlice);
        changed.RemoveAll(IsSlice);
        Note(step, total + " dosya; dilimde degisen " + slice.Count + List(slice) + "; dilim disinda degisen " + changed.Count + List(changed));
        if (slice.Count > 0) Problem(step + ": dilim dosyasi degisti" + List(slice));
    }

    private static void CheckMemory(string step)
    {
        List<string> changed = Compare(Read("taban_bellek.txt"), HashMemory(), out int total);
        Note(step + " (bellek)", total + " varlik nesnesi; degisen " + changed.Count + List(changed));
        if (changed.Count > 0) Problem(step + ": varlik bellekte degisti" + List(changed));
    }

    private static string List(List<string> items)
        => items.Count == 0 ? "" : " [" + string.Join(", ", items.GetRange(0, Mathf.Min(8, items.Count))) + "]";

    private static List<string> Compare(Dictionary<string, string> before, SortedDictionary<string, string> after, out int total)
    {
        var changed = new List<string>();
        total = after.Count;
        foreach (KeyValuePair<string, string> a in after)
            if (!before.TryGetValue(a.Key, out string old)) changed.Add(a.Key + " (yeni)");
            else if (old != a.Value) changed.Add(a.Key);
        foreach (string key in before.Keys)
            if (!after.ContainsKey(key)) changed.Add(key + " (silindi)");
        return changed;
    }

    private static void Write(string name, SortedDictionary<string, string> hashes)
    {
        var sb = new StringBuilder();
        foreach (KeyValuePair<string, string> h in hashes) sb.Append(h.Value).Append(' ').Append(h.Key).Append('\n');
        File.WriteAllText(Out + "/" + name, sb.ToString());
    }

    private static Dictionary<string, string> Read(string name)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string line in File.ReadAllLines(Out + "/" + name))
            if (line.Length > 65) result[line.Substring(65)] = line.Substring(0, 64);
        return result;
    }

    private static void Shot(Camera cam, string name)
    {
        Texture2D t = AssetStudioCapture.CaptureTexture(cam, 1920, 1080, 0);
        File.WriteAllBytes(Out + "/" + name, t.EncodeToPNG());
        UnityEngine.Object.Destroy(t);
    }

    // Domain reload'dan sag cikmasi icin notlar dosyada tutulur.
    private static void Note(string key, string value) => File.AppendAllText(Out + "/notlar.txt", key + "\t" + value + "\n");
    private static void Problem(string text) => File.AppendAllText(Out + "/sorunlar.txt", text + "\n");

    private static void Finish()
    {
        Round = "";
        Write("son_dosya.txt", HashFiles());
        string[] problems = File.Exists(Out + "/sorunlar.txt") ? File.ReadAllLines(Out + "/sorunlar.txt") : new string[0];
        var sb = new StringBuilder("{\"step\":\"VfxAssetIntegrity\",\"ok\":" + (problems.Length == 0 ? "true" : "false"));
        foreach (string line in File.ReadAllLines(Out + "/notlar.txt"))
        {
            int tab = line.IndexOf('\t');
            sb.Append(',').Append(AssetStudioBridge.Json.Quote(line.Substring(0, tab))).Append(':')
              .Append(AssetStudioBridge.Json.Quote(line.Substring(tab + 1)));
        }
        sb.Append(",\"problems\":").Append(AssetStudioBridge.Json.Array(problems)).Append('}');
        AssetStudioCapture.Result(sb.ToString());
        EditorApplication.Exit(problems.Length == 0 ? 0 : 3);
    }
}
