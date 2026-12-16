using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// On kontrollu build araci. Amac: build'in editordeki guncel oyunla ayni olmasi ve hangi build'in oynandiginin
/// bilinmesi.
///
/// - TempoBlade/Build/On Kontrolu Calistir: yalniz denetler, hicbir sey degistirmez.
/// - TempoBlade/Build/Oyunu Derle: denetler; hata yoksa onay ister, sonra
///     1) build'de kaybolabilecek shader'lar icin Resources/ShaderKeep malzemelerini olusturur (eksikse),
///     2) Resources/BuildInfo.txt damgasini yazar (surum, tarih, git kisa hash),
///     3) PlayerSettings.bundleVersion'i surume esitler,
///     4) Builds/TempoBlade_vX.Y klasorune Windows 64 build alir.
///   Sahne kaydetmez, paket degistirmez. Yaptigi her degisiklik onay penceresinde yazilidir.
/// - Komut satiri: Unity -batchmode -quit -projectPath . -executeMethod TempoBuild.BuildFromCommandLine
///
/// Bu arac YAYIN build'i alir (K51): build'e ozel simge vermez, derleme yoklamasi (PlayerBuildSmoke, "-tbSmoke") icine
/// derlenmez. Test build'i yalniz otomasyon yolundan alinir (AstralPlayerBuild.BuildWindows, "-tbTestBuild").
/// </summary>
public static class TempoBuild
{
    private const string BuildsFolder = "Builds";
    private const string BuildPrefix = "TempoBlade_v";
    private const string ExeName = "TempoBlade.exe";
    private const string ResourcesFolder = "Assets/_Project/Resources";
    private const string BuildInfoPath = ResourcesFolder + "/BuildInfo.txt";
    private const string ShaderKeepFolder = ResourcesFolder + "/ShaderKeep";
    private const string PrefabFolder = "Assets/_Project/Prefabs";

    private static readonly string[] ExpectedScenes =
    {
        "Assets/_Project/Scenes/MainMenu.unity",
        "Assets/_Project/Scenes/Hub.unity",
        "Assets/_Project/Scenes/Gameplay.unity"
    };

    private static readonly string[] OldUiNames = { "PausePanel", "SettingsPanel", "TempoSlider" };

    // Kod varsayilani olan (yoksa oyun yine calisir ama ayarlar kod degerlerine duser) Resources varliklari.
    private static readonly string[] OptionalResources =
    {
        "GameFeel", "CombatRules", "HeroFormTuning", "CombatAnimationLibrary", "DevTuning", "InputActionsHolder"
    };

    // Yoklugu oyunu gorunur bicimde bozan Resources varliklari.
    private static readonly string[] RequiredResources =
    {
        "RouteChapter", "Audio/DefaultAudioCueCatalog",
        "Shaders/TempoNeonComposite", "Shaders/TempoNeonScreen", "Shaders/TempoNeonShell",
        "Shaders/TempoBodyFX", "Shaders/TempoStageGround",
        "Fonts/ChakraPetch-Bold", "Fonts/ChakraPetch-Medium", "Fonts/Inter"
    };

    private static readonly string[] RequiredLayers = { "Enemy", "Visual3D", "Arena3D" };

    /// <summary>
    /// Calisma aninda Shader.Find ile aranan ve anahtar kelimeyle (emisyon, saydamlik) kullanilan shader'lar.
    /// Build yalnizca bir varligin kullandigi shader ve varyantlari icerir; hicbir varlik kullanmiyorsa
    /// Shader.Find null doner ya da emisyon/saydamlik varyanti ayiklanir. Resources altindaki bu malzemeler onlari tutar.
    /// </summary>
    private static readonly ShaderKeep[] ShaderKeeps =
    {
        new ShaderKeep("Keep_Lit_Opaque", "Universal Render Pipeline/Lit", false, false),
        new ShaderKeep("Keep_Lit_Emission", "Universal Render Pipeline/Lit", true, false),
        new ShaderKeep("Keep_Lit_Transparent", "Universal Render Pipeline/Lit", true, true),
        new ShaderKeep("Keep_Unlit_Opaque", "Universal Render Pipeline/Unlit", false, false),
        new ShaderKeep("Keep_Unlit_Transparent", "Universal Render Pipeline/Unlit", false, true),
        new ShaderKeep("Keep_ParticlesUnlit_Transparent", "Universal Render Pipeline/Particles/Unlit", false, true),
        new ShaderKeep("Keep_SpriteUnlit", "Universal Render Pipeline/2D/Sprite-Unlit-Default", false, false),
        new ShaderKeep("Keep_SpritesDefault", "Sprites/Default", false, false),
        // Asset Studio silahlari (WeaponVisualCatalog prefab malzemeleri de tasir; katalogsuz build'de de shader kalsin).
        new ShaderKeep("Keep_AstralWeapon", "TempoBlade/AstralWeapon", false, false),
        // UI-02 ortak cerceve (TempoFrame, Shader.Find ile).
        new ShaderKeep("Keep_UIFrame", "TempoBlade/UI/Frame", false, false),
        // UI-03C-R2 silah/kahraman siluet isigi (UIAura, Shader.Find ile).
        new ShaderKeep("Keep_UIAura", "TempoBlade/UI/Aura", false, false),
        // UI-03E uzmanlasma illustrasyonunun kenar maskesi (SpecializationArt, Shader.Find ile).
        new ShaderKeep("Keep_UIMaskedArt", "TempoBlade/UI/MaskedArt", false, false),
        // UI-05 hikaye illustrasyonlarinin maskeleri (HikayeKit, Shader.Find ile).
        new ShaderKeep("Keep_UIHikaye", "TempoBlade/UI/Hikaye", false, false)
    };

    private readonly struct ShaderKeep
    {
        public readonly string file, shader;
        public readonly bool emission, transparent;

        public ShaderKeep(string file, string shader, bool emission, bool transparent)
        {
            this.file = file;
            this.shader = shader;
            this.emission = emission;
            this.transparent = transparent;
        }

        public string Path => ShaderKeepFolder + "/" + file + ".mat";
    }

    private class Report
    {
        public readonly List<string> errors = new List<string>();
        public readonly List<string> warnings = new List<string>();
        public readonly List<string> ok = new List<string>();

        public string ToText()
        {
            var sb = new StringBuilder();
            if (errors.Count > 0)
            {
                sb.AppendLine("HATALAR (build alinmaz):");
                foreach (var e in errors) sb.AppendLine("  x " + e);
                sb.AppendLine();
            }

            if (warnings.Count > 0)
            {
                sb.AppendLine("UYARILAR:");
                foreach (var w in warnings) sb.AppendLine("  ! " + w);
                sb.AppendLine();
            }

            sb.AppendLine("TAMAM:");
            foreach (var o in ok) sb.AppendLine("  + " + o);
            return sb.ToString();
        }
    }

    // ------------------------------------------------------------------ menuler

    [MenuItem("TempoBlade/Build/On Kontrolu Calistir", priority = 0)]
    private static void MenuPreflight()
    {
        Report report = RunPreflight();
        Debug.Log("[TempoBuild] On kontrol raporu\n" + report.ToText());
        EditorUtility.DisplayDialog(
            report.errors.Count > 0 ? "On kontrol: HATA var" : "On kontrol: build alinabilir",
            Shorten(report.ToText()) + "\n\nTam rapor Console'da.", "Tamam");
    }

    [MenuItem("TempoBlade/Build/Oyunu Derle", priority = 1)]
    private static void MenuBuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Build", "Once Play modundan cik.", "Tamam");
            return;
        }

        Report report = RunPreflight();
        Debug.Log("[TempoBuild] On kontrol raporu\n" + report.ToText());
        if (report.errors.Count > 0)
        {
            EditorUtility.DisplayDialog("Build alinmadi", Shorten(report.ToText()) + "\n\nTam rapor Console'da.", "Tamam");
            return;
        }

        string version = NextVersion();
        string folder = BuildsFolder + "/" + BuildPrefix + version;
        int missingKeeps = ShaderKeeps.Count(k => AssetDatabase.LoadAssetAtPath<Material>(k.Path) == null);

        string message =
            $"Surum: v{version}\nKlasor: {folder}\n\n" +
            "Yapilacaklar:\n" +
            (missingKeeps > 0 ? $"- {ShaderKeepFolder} altina {missingKeeps} shader koruma malzemesi olusturulur.\n" : string.Empty) +
            $"- {BuildInfoPath} damgasi yazilir (surum, tarih, git hash).\n" +
            $"- Proje surumu (bundleVersion) {version} yapilir.\n" +
            "- Windows 64-bit build alinir.\n\n" +
            (report.warnings.Count > 0 ? $"{report.warnings.Count} uyari var (Console'da). " : string.Empty) +
            "Acik sahnede kaydedilmemis degisiklik varsa Unity build oncesi sorar.\n\nDevam edilsin mi?";

        if (!EditorUtility.DisplayDialog("Oyunu derle", message, "Evet, derle", "Vazgec"))
            return;

        BuildSummary summary = RunBuild(version, folder);
        if (summary.result == BuildResult.Succeeded)
        {
            EditorUtility.DisplayDialog("Build tamam",
                $"v{version} hazir.\n{folder}\nBoyut: {summary.totalSize / (1024f * 1024f):0.0} MB, sure: {summary.totalTime.TotalSeconds:0} sn\n\n" +
                "Ana menunun sol alt kosesinde build damgasi gorunur.", "Tamam");
            EditorUtility.RevealInFinder(Path.Combine(folder, ExeName));
        }
        else
        {
            EditorUtility.DisplayDialog("Build basarisiz", "Ayrinti Console'da.", "Tamam");
        }
    }

    [MenuItem("TempoBlade/Build/Shader Koruma Malzemelerini Olustur", priority = 20)]
    private static void MenuShaderKeeps()
    {
        int created = EnsureShaderKeeps(out List<string> problems);
        string text = created > 0 ? $"{created} malzeme olusturuldu: {ShaderKeepFolder}" : "Eksik malzeme yok.";
        if (problems.Count > 0) text += "\n\nBulunamayan shader'lar:\n" + string.Join("\n", problems);
        EditorUtility.DisplayDialog("Shader koruma malzemeleri", text, "Tamam");
    }

    /// <summary>Komut satiri girisi (editor kapaliyken). On kontrolde hata varsa cikis kodu 1.</summary>
    public static void BuildFromCommandLine()
    {
        Report report = RunPreflight();
        Debug.Log("[TempoBuild] On kontrol raporu\n" + report.ToText());
        if (report.errors.Count > 0)
        {
            EditorApplication.Exit(1);
            return;
        }

        string version = NextVersion();
        BuildSummary summary = RunBuild(version, BuildsFolder + "/" + BuildPrefix + version);
        EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    // ------------------------------------------------------------------ build

    private static BuildSummary RunBuild(string version, string folder)
    {
        EnsureShaderKeeps(out List<string> problems);
        foreach (string p in problems) Debug.LogWarning("[TempoBuild] Shader bulunamadi: " + p);

        string stamp = $"v{version} · {DateTime.Now:dd.MM.yyyy HH:mm} · {GitShortHash()}";
        Directory.CreateDirectory(ResourcesFolder);
        File.WriteAllText(BuildInfoPath, stamp + "\n", new UTF8Encoding(false));
        AssetDatabase.ImportAsset(BuildInfoPath, ImportAssetOptions.ForceUpdate);

        PlayerSettings.bundleVersion = version;
        AssetDatabase.SaveAssets();

        var options = new BuildPlayerOptions
        {
            scenes = ExpectedScenes,
            locationPathName = folder + "/" + ExeName,
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;
        Debug.Log($"[TempoBuild] {summary.result}: {stamp} -> {folder} ({summary.totalErrors} hata, {summary.totalWarnings} uyari)");
        return summary;
    }

    private static string NextVersion()
    {
        var best = new Version(0, 0);
        if (Directory.Exists(BuildsFolder))
        {
            foreach (string dir in Directory.GetDirectories(BuildsFolder, BuildPrefix + "*"))
            {
                string tail = Path.GetFileName(dir).Substring(BuildPrefix.Length);
                if (Version.TryParse(tail, out Version v) && v > best) best = v;
            }
        }

        return best.Major + "." + (best.Minor + 1);
    }

    private static string GitShortHash()
    {
        try
        {
            string hash = RunGit("rev-parse --short HEAD");
            if (string.IsNullOrEmpty(hash)) return "git yok";
            bool dirty = !string.IsNullOrEmpty(RunGit("status --porcelain --untracked-files=no"));
            return dirty ? hash + "+" : hash;
        }
        catch (Exception)
        {
            return "git yok";
        }
    }

    private static string RunGit(string args)
    {
        var info = new System.Diagnostics.ProcessStartInfo("git", args)
        {
            WorkingDirectory = Directory.GetCurrentDirectory(),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using (var process = System.Diagnostics.Process.Start(info))
        {
            if (process == null) return string.Empty;
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(5000);
            return process.ExitCode == 0 ? output.Trim() : string.Empty;
        }
    }

    // ------------------------------------------------------------------ shader koruma

    private static int EnsureShaderKeeps(out List<string> problems)
    {
        problems = new List<string>();
        int created = 0;
        foreach (ShaderKeep keep in ShaderKeeps)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(keep.Path) != null) continue;
            Shader shader = Shader.Find(keep.shader);
            if (shader == null)
            {
                problems.Add(keep.shader);
                continue;
            }

            if (!AssetDatabase.IsValidFolder(ShaderKeepFolder))
            {
                Directory.CreateDirectory(ShaderKeepFolder);
                AssetDatabase.Refresh();
            }

            var material = new Material(shader) { name = keep.file };
            if (keep.emission)
            {
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.white * 0.01f);
            }

            if (keep.transparent)
            {
                if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
                if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
                if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)RenderQueue.Transparent;
            }

            AssetDatabase.CreateAsset(material, keep.Path);
            created++;
        }

        if (created > 0) AssetDatabase.SaveAssets();
        return created;
    }

    // ------------------------------------------------------------------ on kontrol

    private static Report RunPreflight()
    {
        var report = new Report();
        CheckScenes(report);
        CheckRoomSequence(report);
        CheckSceneLeftovers(report);
        CheckPrefabs(report);
        CheckResources(report);
        CheckFonts(report);
        CheckLayersAndRenderer(report);
        CheckShaderKeeps(report);
        CheckReleaseDefines(report);
        CheckTestRegistry(report);
        return report;
    }

    private static void CheckScenes(Report report)
    {
        string[] enabled = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (enabled.SequenceEqual(ExpectedScenes))
            report.ok.Add("Sahne listesi: MainMenu, Hub, Gameplay");
        else
            report.errors.Add("Build sahne listesi beklenenden farkli. Beklenen: MainMenu, Hub, Gameplay. Bulunan: " +
                              string.Join(", ", enabled.Select(Path.GetFileNameWithoutExtension)));

        foreach (string scene in ExpectedScenes)
            if (!File.Exists(scene))
                report.errors.Add("Sahne dosyasi yok: " + scene);
    }

    /// <summary>
    /// Ana kosunun ortak bolumu: rota verisinde (RouteChapterSO.commonRooms) varsa o denetlenir (RouteFlow.ApplyCommonSection
    /// sahne listesinin yerine onu koyar); yoksa Gameplay sahnesindeki RunManager.roomSequence sahneyi acmadan YAML'dan okunur.
    /// </summary>
    private static void CheckRoomSequence(Report report)
    {
        RouteChapterSO chapter = Resources.Load<RouteChapterSO>(RouteChapterSO.ResourcePath);
        if (chapter != null && chapter.commonRooms != null && chapter.commonRooms.Count > 0)
        {
            var common = new List<string>();
            foreach (RoomSO room in chapter.commonRooms)
            {
                if (room == null) { report.errors.Add($"Ortak bolumun {common.Count + 1}. kaydi bos."); common.Add("?"); continue; }
                common.Add(room.name);
                if (room.name.IndexOf("Test", StringComparison.OrdinalIgnoreCase) >= 0)
                    report.errors.Add($"Ortak bolumde test odasi var: {room.name}. RouteChapter.asset commonRooms'tan cikar.");
                if (room.roomPrefab == null)
                    report.errors.Add($"Odanin prefab'i yok: {room.name}");
            }
            if (chapter.formChoiceBossRoom == null || chapter.commonRooms[chapter.commonRooms.Count - 1] != chapter.formChoiceBossRoom)
                report.errors.Add("Ortak bolumun son odasi buyuk seytan (formChoiceBossRoom) degil.");
            report.ok.Add("Oda sirasi (rota verisi): " + string.Join(" > ", common));
            return;
        }

        string path = ExpectedScenes[2];
        if (!File.Exists(path)) return;

        string[] lines = File.ReadAllLines(path);
        int start = Array.FindIndex(lines, l => l.TrimEnd() == "  roomSequence:");
        if (start < 0)
        {
            report.errors.Add("Gameplay sahnesinde RunManager.roomSequence bulunamadi.");
            return;
        }

        var names = new List<string>();
        var guidPattern = new Regex(@"guid: ([0-9a-f]{32})");
        for (int i = start + 1; i < lines.Length && lines[i].StartsWith("  - "); i++)
        {
            Match m = guidPattern.Match(lines[i]);
            string assetPath = m.Success ? AssetDatabase.GUIDToAssetPath(m.Groups[1].Value) : string.Empty;
            var room = string.IsNullOrEmpty(assetPath) ? null : AssetDatabase.LoadAssetAtPath<RoomSO>(assetPath);
            if (room == null)
            {
                report.errors.Add($"Oda sirasinin {names.Count + 1}. kaydi bos ya da silinmis bir odaya bakiyor.");
                names.Add("?");
                continue;
            }

            names.Add(room.name);
            if (room.name.IndexOf("Test", StringComparison.OrdinalIgnoreCase) >= 0)
                report.errors.Add($"Oda sirasinda test odasi var: {room.name} ({names.Count}. sira). Gameplay sahnesinde RunManager.roomSequence'tan cikar.");
            if (room.roomPrefab == null)
                report.errors.Add($"Odanin prefab'i yok: {room.name}");
        }

        if (names.Count == 0)
            report.errors.Add("Oda sirasi bos.");
        else
            report.ok.Add("Oda sirasi: " + string.Join(" > ", names));
    }

    private static void CheckSceneLeftovers(Report report)
    {
        var scriptPattern = new Regex(@"m_Script: \{fileID: 11500000, guid: ([0-9a-f]{32})");
        foreach (string scene in ExpectedScenes)
        {
            if (!File.Exists(scene)) continue;
            string text = File.ReadAllText(scene);
            string sceneName = Path.GetFileNameWithoutExtension(scene);

            foreach (string old in OldUiNames)
                if (Regex.IsMatch(text, @"m_Name: " + Regex.Escape(old) + @"\r?$", RegexOptions.Multiline))
                    report.errors.Add($"{sceneName}: eski arayuz nesnesi duruyor ({old}). TempoBlade/Temizlik menusunu calistir.");

            int missing = scriptPattern.Matches(text).Cast<Match>()
                .Select(m => m.Groups[1].Value).Distinct()
                .Count(guid => string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(guid)));
            if (missing > 0)
                report.warnings.Add($"{sceneName}: {missing} farkli eksik script (silinmis bilesen) var.");
        }

        report.ok.Add("Sahnelerde eski arayuz kalintisi arandi");
    }

    private static void CheckPrefabs(Report report)
    {
        var spritePattern = new Regex(@"m_Sprite: \{fileID: -?\d+, guid: ([0-9a-f]{32})");
        int missingScripts = 0;
        var brokenSprites = new List<string>();

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;

            int count = prefab.GetComponentsInChildren<Transform>(true)
                .Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            if (count > 0)
            {
                missingScripts += count;
                report.warnings.Add($"{Path.GetFileName(path)}: {count} eksik script bileseni.");
            }

            bool broken = spritePattern.Matches(File.ReadAllText(path)).Cast<Match>()
                .Any(m => string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(m.Groups[1].Value)));
            if (broken) brokenSprites.Add(Path.GetFileNameWithoutExtension(path));
        }

        if (brokenSprites.Count > 0)
            report.warnings.Add("Projede olmayan bir sprite'a bakan prefab'lar (build'de gorunmez): " + string.Join(", ", brokenSprites));
        if (missingScripts == 0 && brokenSprites.Count == 0)
            report.ok.Add("Prefab'larda eksik script ya da kirik sprite yok");
    }

    private static void CheckResources(Report report)
    {
        foreach (string name in RequiredResources)
            if (Resources.Load(name) == null)
                report.errors.Add("Gerekli Resources varligi yok: " + name);

        var missingOptional = OptionalResources.Where(n => Resources.Load(n) == null).ToArray();
        if (missingOptional.Length > 0)
            report.warnings.Add("Ayar varligi yok, kod varsayilanlari kullanilir: " + string.Join(", ", missingOptional));

        report.ok.Add("Resources varliklari denetlendi");
    }

    /// <summary>Tema fontlari calisma aninda dinamik TMP fontuna cevrilir; bunun build'de calismasi icin font verisi dahil olmali.</summary>
    private static void CheckFonts(Report report)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Font", new[] { ResourcesFolder + "/Fonts" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (AssetImporter.GetAtPath(path) is not TrueTypeFontImporter importer) continue;
            if (!importer.includeFontData)
                report.errors.Add($"{Path.GetFileName(path)}: 'Include Font Data' kapali; build'de tema fontu olusturulamaz.");
            else if (importer.fontTextureCase != FontTextureCase.Dynamic)
                report.warnings.Add($"{Path.GetFileName(path)}: karakter kipi Dynamic degil; build'de eksik harf cikabilir.");
        }
    }

    private static void CheckLayersAndRenderer(Report report)
    {
        foreach (string layer in RequiredLayers)
            if (LayerMask.NameToLayer(layer) < 0)
                report.errors.Add($"'{layer}' layer'i yok. TempoBlade/2.5D/1 - Proje Ayarlarini Hazirla menusunu calistir.");

        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            bool hasUniversal = false;
            foreach (ScriptableRendererData data in urp.rendererDataList)
                if (data is UniversalRendererData) hasUniversal = true;

            if (hasUniversal)
                report.ok.Add("3D (Universal) renderer listede");
            else
                report.errors.Add("URP renderer listesinde 3D (Universal) renderer yok; 3D katman build'de cizilmez.");
        }
        else
        {
            report.errors.Add("Etkin render pipeline URP degil.");
        }
    }

    private static void CheckShaderKeeps(Report report)
    {
        int missing = ShaderKeeps.Count(k => AssetDatabase.LoadAssetAtPath<Material>(k.Path) == null);
        if (missing == 0)
            report.ok.Add("Shader koruma malzemeleri yerinde");
        else
            report.warnings.Add($"{missing} shader koruma malzemesi eksik; 'Oyunu Derle' bunlari olusturur. " +
                                "Olmadan build'de arena emisyonu, saydam golge ve atilma izi kaybolabilir.");
    }

    /// <summary>
    /// Yayin build'ine test kodu sizmasin (K51): derleme yoklamasinin simgesi kalici listedeyse build alinmaz. Yalniz okur;
    /// simge listesini degistirmez.
    /// </summary>
    private static void CheckReleaseDefines(Report report)
    {
        if (PlayerBuildSmokeRules.HasBuildDefine(PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone)))
            report.errors.Add("Kalici derleme simgelerinde " + PlayerBuildSmokeRules.BuildDefine + " var: yayin build'ine derleme yoklamasi girer. " +
                              "Player Settings > Scripting Define Symbols'tan cikar (test build'i simgeyi kendisi verir).");
        else
            report.ok.Add("Yayin build'i: derleme yoklamasi (" + PlayerBuildSmokeRules.BuildDefine + ") derlenmez");
    }

    // S31: test kaydi (kukla, ek silahlar) yayin build'ine girmez: Resources disinda olmali.
    private static void CheckTestRegistry(Report report)
    {
        if (AssetDatabase.LoadMainAssetAtPath(TestBuildAssetRegistrySO.StagedPath) != null)
            report.errors.Add("Test kaydi Resources icinde (" + TestBuildAssetRegistrySO.StagedPath + "): yayin build'ine girer. "
                              + TestBuildAssetRegistrySO.EditorPath + " yoluna geri tasi.");
        else
            report.ok.Add("Test kaydi yayin build'inin disinda (" + TestBuildAssetRegistrySO.EditorPath + ")");
    }

    private static string Shorten(string text, int max = 1400) =>
        text.Length <= max ? text : text.Substring(0, max) + "\n...";
}
