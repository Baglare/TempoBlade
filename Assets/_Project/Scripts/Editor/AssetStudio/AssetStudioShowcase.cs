using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Asset Studio vitrini: uretilmis silahlari ve hamle kliplerini GERCEK Unity render'i ile goruntuler ve olcer.
/// Gecici bos sahnede calisir (kaydetmez, proje ayari degistirmez); batch girisi RenderAllBatch.
///
/// Her (klip, silah) cifti icin:
///   - kahraman (Hero.fbx, proje malzemeleriyle) kurulur, silah oyundaki yolla takilir (HeroWeaponSocket.Refresh:
///     katalog soketi -> prefab -> eski Hero_Sword gizlenir),
///   - klip oyundaki gibi Playables ile ornegin (ayak IK kapali, kok hareketi uygulanmaz) bes ana karede pozlanir:
///     baslangic, kurulum %75, darbe, etkin sonu, toparlanma ortasi,
///   - iki aci cizilir: yakin studyo ve OYUN KAMERASI esdegeri (FOV 24, zemine 30 derece, 32 birim; 1080p'de kahraman
///     ~130 px; koyu obsidyen zemin + mor kenar isigi + bloom),
///   - olculur: bicak ucu/tabani yolu manifestteki bladeTrack ile (karakter uzayi), ayak kaymasi, iki elli tutusta sol
///     el soketi ile GripOff arasi uzaklik.
/// Her silah icin: _Fracture 0 / 0.3 / 0.6 / 1.0 dizisi + bir _GlitchAmount karesi, el yakin cekimi.
/// Cikti: Docs/AssetStudio/onizleme/unity/*.png, Docs/AssetStudio/raporlar/unity-vitrin.json, son satir TB_RESULT.
/// Ek arguman: -tbTiles &lt;klasor&gt; tek tek karolari da (buyuk) o klasore yazar.
/// </summary>
public static class AssetStudioShowcase
{
    public const string OutDir = "Docs/AssetStudio/onizleme/unity";
    public const string ReportPath = "Docs/AssetStudio/raporlar/unity-vitrin.json";
    private const string WeaponSOFolder = "Assets/_Project/ScriptableObjects/Weapons/Generated";

    // Oyun kamerasi esdegeri (arastirma 03, IsoStage): FOV 24, zemine 30 derece, 32 birim -> merkezde 79.4 px/birim.
    private const float GameFov = 24f;
    private const float GamePitch = 30f;
    private const float GameDistance = 32f;
    private const int GameW = 1920, GameH = 1080;
    private const int GameCropW = 300, GameCropH = 260, GameUpscale = 2;
    private const int StudioTile = 560;

    private static readonly Color32 BandWindup = new Color32(150, 160, 185, 255);
    private static readonly Color32 BandImpact = new Color32(255, 204, 51, 255);
    private static readonly Color32 BandActive = new Color32(255, 72, 72, 255);
    private static readonly Color32 BandRecovery = new Color32(51, 204, 230, 255);
    private static readonly Color32 Gap = new Color32(6, 6, 8, 255);

    private class Move
    {
        public string clipName, weaponId, layer, attackId, stepFoot, grip;
        public WeaponType weaponType;
        public AttackMotion motion;
        public int comboStep, frameCount, impactFrame, windupFrames, activeFrames, recoveryFrames;
        public float length, fps = 30f, impactNormalized, mechImpactTime = -1f;
        public readonly List<Vector3> tip = new List<Vector3>(), bas = new List<Vector3>(), offTip = new List<Vector3>(), offBase = new List<Vector3>();
        public AnimationClip clip;
    }

    private class Stage
    {
        public Camera cam;
        public Light key, rim, fill;
        public GameObject ground;
    }

    private static string tilesDir;
    private static readonly List<object> files = new List<object>();
    private static readonly List<object> problems = new List<object>();
    private static Dictionary<string, object> postProbe;

    // ------------------------------------------------------------------ giris

    public static void RenderAllBatch()
    {
        int code = 1;
        try
        {
            code = Run() ? 0 : 3;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            AssetStudioCapture.Result("{\"step\":\"AssetStudioShowcase\",\"ok\":false,\"error\":" + AssetStudioBridge.Json.Quote(e.GetType().Name + ": " + e.Message) + "}");
            code = 1;
        }
        EditorApplication.Exit(code);
    }

    [MenuItem("TempoBlade/Asset Studio/Vitrin Render'i Al")]
    private static void MenuRun()
    {
        if (!EditorUtility.DisplayDialog("Asset Studio vitrini",
                "Gecici bos bir sahne acilir (acik sahne kaydedilmemisse once sorulur) ve onizleme PNG'leri yazilir:\n" +
                $"- {OutDir}/*.png\n- {ReportPath}\n\nSahne kaydedilmez, proje ayari degismez. Devam edilsin mi?", "Evet", "Vazgec"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        bool ok = Run();
        EditorUtility.DisplayDialog("Asset Studio vitrini", (ok ? "Tamam." : "Sorun var; rapora bak.") + $"\n{ReportPath}", "Tamam");
    }

    private static bool Run()
    {
        files.Clear();
        problems.Clear();
        tilesDir = ArgValue("-tbTiles");

        // Once sahne: NewScene kullanilmayan varliklari bosaltir; ondan ONCE yuklenen katalog/kutuphane "null" gorunur.
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Stage stage = BuildStage();

        var catalog = AssetDatabase.LoadAssetAtPath<WeaponVisualCatalogSO>(AssetStudioBridge.CatalogPath);
        var library = AssetDatabase.LoadAssetAtPath<CombatAnimationLibrarySO>(AssetStudioBridge.LibraryPath);
        if (catalog == null) throw new Exception("katalog yok: once AssetStudioBridge.ImportAllBatch calistir");
        if (library == null) problems.Add("CombatAnimationLibrary yuklenemedi; klip secimi denetlenemedi");

        var report = new Dictionary<string, object>
        {
            ["schema"] = "tb.unity-showcase/1",
            ["generatedAt"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
            ["unity"] = Application.unityVersion,
            ["graphics"] = SystemInfo.graphicsDeviceType.ToString(),
            ["gameCamera"] = new Dictionary<string, object> { ["fov"] = GameFov, ["pitchDeg"] = GamePitch, ["distance"] = GameDistance, ["width"] = GameW, ["height"] = GameH },
        };

        // Shader durumu.
        Shader shader = Shader.Find(AssetStudioBridge.ShaderName);
        var shaderInfo = new Dictionary<string, object> { ["name"] = AssetStudioBridge.ShaderName, ["found"] = shader != null };
        if (shader != null)
        {
            shaderInfo["isSupported"] = shader.isSupported;
            shaderInfo["hasError"] = ShaderUtil.ShaderHasError(shader);
            var msgs = ShaderUtil.GetShaderMessages(shader);
            shaderInfo["messages"] = msgs.Select(m => (object)$"{m.severity}: {m.message} ({m.file}:{m.line})").ToList();
            shaderInfo["passCount"] = shader.passCount;
            if (ShaderUtil.ShaderHasError(shader)) problems.Add("AstralWeapon shader'inda derleme hatasi var");
        }
        else problems.Add("AstralWeapon shader'i bulunamadi");
        report["shader"] = shaderInfo;

        report["catalog"] = new Dictionary<string, object>
        {
            ["applyTypeDefaults"] = catalog.applyTypeDefaults,
            ["socketsMeasured"] = catalog.socketsMeasured,
            ["socketNote"] = catalog.socketNote,
            ["rightLocalPosition"] = V(catalog.rightLocalPosition),
            ["rightLocalEuler"] = V(catalog.rightLocalRotation.eulerAngles),
            ["leftLocalPosition"] = V(catalog.leftLocalPosition),
            ["leftLocalEuler"] = V(catalog.leftLocalRotation.eulerAngles),
            ["studioClips"] = (catalog.studioClips ?? new List<AnimationClip>()).Select(c => (object)(c != null ? c.name : "null")).ToList(),
        };

        // Zincir (EditMode): tur varsayilani ve klip secimi.
        report["chain"] = ChainChecks(catalog, library);

        List<Move> moves = LoadMoves();
        var pairs = new List<(Move move, string weaponId)>();
        foreach (Move m in moves) pairs.Add((m, m.weaponId));
        // Ortak tur klibi obur kilicla da (anim ajani yalniz sword_fay_hatti ile onizledi).
        Move ltr = moves.FirstOrDefault(m => m.layer == "weaponType" && m.weaponType == WeaponType.Sword);
        if (ltr != null && catalog.FindById("sword_kirik_akor") != null && ltr.weaponId != "sword_kirik_akor")
            pairs.Add((ltr, "sword_kirik_akor"));

        var pairReports = new List<object>();
        var swordCompare = new List<Texture2D>();
        var handsDone = new HashSet<string>();
        foreach (var pair in pairs)
        {
            WeaponVisualCatalogSO.Entry entry = catalog.FindById(pair.weaponId);
            if (entry == null || entry.mainPrefab == null) { problems.Add($"{pair.weaponId}: katalogda yok"); continue; }
            if (pair.move.clip == null) { problems.Add($"{pair.move.clipName}: klip yuklenemedi"); continue; }
            bool hands = handsDone.Add(pair.weaponId);
            pairReports.Add(RenderPair(stage, catalog, library, entry, pair.move, hands, swordCompare));
        }
        report["pairs"] = pairReports;

        if (swordCompare.Count > 0)
        {
            Texture2D cmp = Strip(swordCompare, 4);
            Save(cmp, "_kiliclar_oyun_karsilastirma.png", "iki kilic oyun kamerasinda: fay hatti (baslangic, darbe) | kirik akor (baslangic, darbe)");
            foreach (Texture2D t in swordCompare) UnityEngine.Object.DestroyImmediate(t);
        }

        var weaponReports = new List<object>();
        foreach (WeaponVisualCatalogSO.Entry entry in catalog.entries.Where(e => e != null && e.mainPrefab != null))
            weaponReports.Add(RenderFracture(stage, entry));
        report["weapons"] = weaponReports;
        RenderLineup(stage, catalog);
        if (postProbe != null) report["postProcessing"] = postProbe;

        report["files"] = files;
        report["problems"] = problems;
        bool ok = problems.Count == 0;
        report["ok"] = ok;

        string full = Path.Combine(AssetStudioCapture.ProjectRoot, ReportPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, ToJson(report, 0) + "\n", new UTF8Encoding(false));

        var summary = new Dictionary<string, object>
        {
            ["step"] = "AssetStudioShowcase",
            ["ok"] = ok,
            ["files"] = files.Count,
            ["report"] = ReportPath,
            ["pairs"] = pairReports.Select(p =>
            {
                var d = (Dictionary<string, object>)p;
                return (object)new Dictionary<string, object>
                {
                    ["clip"] = d["clip"], ["weapon"] = d["weapon"], ["sampler"] = d["sampler"],
                    ["tipErrorMax"] = d.TryGetValue("tipErrorMax", out object a) ? a : null,
                    ["baseErrorMax"] = d.TryGetValue("baseErrorMax", out object b) ? b : null,
                    ["plantedFootSlideMax"] = d.TryGetValue("plantedFootSlideMax", out object c) ? c : null,
                    ["offGripDistanceMax"] = d.TryGetValue("offGripDistanceMax", out object g) ? g : null,
                };
            }).ToList(),
            ["problems"] = problems,
        };
        AssetStudioCapture.Result(ToJson(summary, -1));
        return ok;
    }

    // ------------------------------------------------------------------ zincir denetimi

    private static object ChainChecks(WeaponVisualCatalogSO catalog, CombatAnimationLibrarySO library)
    {
        var list = new List<object>();
        string[] templates = { "Weapon_Starter", "Weapon_Dagger", "Weapon_Test" };
        var weapons = new List<WeaponSO>();
        foreach (string t in templates)
        {
            var so = AssetDatabase.LoadAssetAtPath<WeaponSO>($"{AssetStudioBridge.WeaponTemplateFolder}/{t}.asset");
            if (so != null) weapons.Add(so);
        }
        if (AssetDatabase.IsValidFolder(WeaponSOFolder))
            foreach (string guid in AssetDatabase.FindAssets("t:WeaponSO", new[] { WeaponSOFolder }))
            {
                var so = AssetDatabase.LoadAssetAtPath<WeaponSO>(AssetDatabase.GUIDToAssetPath(guid));
                if (so != null) weapons.Add(so);
            }

        foreach (WeaponSO w in weapons)
        {
            WeaponVisualCatalogSO.Entry e = catalog.Find(w, out bool byType);
            WeaponVisualCatalogSO.Entry typeDef = catalog.FindTypeDefault(w.weaponType);
            var d = new Dictionary<string, object>
            {
                ["weaponSO"] = w.name, ["weaponName"] = w.weaponName, ["weaponType"] = w.weaponType.ToString(),
                ["visual"] = e != null ? e.weaponId : null,
                ["matchedBy"] = e == null ? "yok (eski kilic)" : (byType ? "tur varsayilani" : "ad"),
                ["animationKey"] = e != null ? e.animationKey : null,
                // applyTypeDefaults acilirsa bu silahin alacagi gorsel (ad eslesmesi yoksa tur varsayilani).
                ["visualIfTypeDefaultsOn"] = e != null && !byType ? e.weaponId : (typeDef != null ? typeDef.weaponId : null),
            };
            if (library != null)
            {
                CombatAnimationSetSO set = library.HeroSet(w.weaponType);
                d["set"] = set != null ? set.name : null;
                if (set != null)
                {
                    var picks = new List<object>();
                    AttackMotion[] motions = { AttackMotion.SlashRightToLeft, AttackMotion.SlashLeftToRight, AttackMotion.Overhead };
                    foreach (AttackMotion motion in motions)
                        for (int step = 0; step < 3; step++)
                        {
                            AttackAnimationEntry a = set.FindAttack(motion, e != null ? e.animationKey : null, step, 0);
                            picks.Add($"{motion} adim {step} -> {(a != null && a.clip != null ? a.clip.name : "yok (Controller)")}");
                        }
                    d["clipPicks"] = picks;
                }
            }
            list.Add(d);
        }
        return list;
    }

    // ------------------------------------------------------------------ sahne

    private static Stage BuildStage()
    {
        var s = new Stage();
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.10f, 0.095f, 0.14f);
        RenderSettings.fog = false;
        RenderSettings.skybox = null;
        // Yansima: varsayilan gokyuzu kupu parlak zemini acik gri-mavi gosterir. Koyu mor tek renk kup (yalniz bu sahne).
        var dark = new Cubemap(16, TextureFormat.RGBA32, false) { name = "VitrinYansima" };
        var darkPx = Enumerable.Repeat(new Color(0.030f, 0.024f, 0.050f, 1f), 16 * 16).ToArray();
        for (int face = 0; face < 6; face++) dark.SetPixels(darkPx, (CubemapFace)face);
        dark.Apply(false);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = dark;
        RenderSettings.reflectionIntensity = 1f;
        DynamicGI.UpdateEnvironment();

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        s.ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        s.ground.name = "VitrinZemin";
        s.ground.transform.localScale = new Vector3(30f, 1f, 30f);
        var groundMat = new Material(lit) { name = "VitrinObsidyen" };
        groundMat.SetColor("_BaseColor", new Color(0.012f, 0.010f, 0.018f));
        groundMat.SetFloat("_Smoothness", 0.3f);
        groundMat.SetFloat("_Metallic", 0.1f);
        // Isiklarin zemindeki parlamasi kapali: mor kenar isigi zemini boyamasin, yalniz karakteri ve silahi cizsin.
        groundMat.SetFloat("_SpecularHighlights", 0f);
        groundMat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        s.ground.GetComponent<Renderer>().sharedMaterial = groundMat;

        s.key = NewLight("VitrinAnaIsik", new Color(0.86f, 0.90f, 1f), 1.5f, LightShadows.Soft);
        s.rim = NewLight("VitrinKenarIsik", new Color(0.545f, 0.361f, 0.965f), 2.2f, LightShadows.None);
        s.fill = NewLight("VitrinDolgu", new Color(0.13f, 0.55f, 0.65f), 0.35f, LightShadows.None);

        // Bloom: yalniz bu gecici sahnedeki Volume (profil bellekte; varlik olarak kaydedilmez).
        var volGo = new GameObject("VitrinVolume");
        var volume = volGo.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "VitrinProfil";
        Bloom bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(0.9f);
        bloom.intensity.Override(1.1f);
        bloom.scatter.Override(0.62f);
        bloom.tint.Override(Color.white);
        volume.sharedProfile = profile;

        var camGo = new GameObject("VitrinKamera", typeof(Camera));
        s.cam = camGo.GetComponent<Camera>();
        s.cam.clearFlags = CameraClearFlags.SolidColor;
        s.cam.backgroundColor = new Color(0.02f, 0.02f, 0.025f, 1f);
        s.cam.nearClipPlane = 0.05f;
        s.cam.farClipPlane = 200f;
        s.cam.allowHDR = true;
        s.cam.cullingMask = ~0;
        AssetStudioCapture.UseUniversalRenderer(s.cam);
        var extra = s.cam.GetUniversalAdditionalCameraData();
        extra.renderPostProcessing = true;
        extra.renderShadows = true;
        extra.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        extra.volumeLayerMask = ~0;
        return s;
    }

    private static Light NewLight(string name, Color color, float intensity, LightShadows shadows)
    {
        var go = new GameObject(name, typeof(Light));
        var l = go.GetComponent<Light>();
        l.type = LightType.Directional;
        l.color = color;
        l.intensity = intensity;
        l.shadows = shadows;
        return l;
    }

    /// <summary>Isiklari kameraya gore yerlestirir: ana isik kameranin sol ustunden, mor kenar isigi arkadan, dolgu sagdan.</summary>
    private static void AimLights(Stage s)
    {
        Transform c = s.cam.transform;
        Vector3 flatFwd = Vector3.ProjectOnPlane(c.forward, Vector3.up).normalized;
        if (flatFwd.sqrMagnitude < 1e-6f) flatFwd = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, flatFwd);
        s.key.transform.rotation = Quaternion.LookRotation((flatFwd * 0.75f - right * -0.55f + Vector3.down * 0.95f).normalized);
        s.rim.transform.rotation = Quaternion.LookRotation((-flatFwd * 1.0f + right * 0.35f + Vector3.down * 0.45f).normalized);
        s.fill.transform.rotation = Quaternion.LookRotation((flatFwd * 0.3f - right * 1.0f + Vector3.down * 0.2f).normalized);
    }

    private static void AimStudio(Stage s, Vector3 target, float halfHeight, float yawDeg = 0f, float pitchDeg = 18f, float fov = 30f)
    {
        s.cam.fieldOfView = fov;
        float dist = halfHeight / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        Quaternion rot = Quaternion.Euler(pitchDeg, yawDeg, 0f);
        s.cam.transform.SetPositionAndRotation(target - rot * Vector3.forward * dist, rot);
        AimLights(s);
    }

    private static void AimGame(Stage s, Vector3 target)
    {
        s.cam.fieldOfView = GameFov;
        Quaternion rot = Quaternion.Euler(GamePitch, 0f, 0f);
        s.cam.transform.SetPositionAndRotation(target - rot * Vector3.forward * GameDistance, rot);
        AimLights(s);
    }

    private static Texture2D Capture(Stage s, int w, int h)
    {
        s.cam.aspect = w / (float)h;
        Texture2D t = AssetStudioCapture.CaptureTexture(s.cam, w, h, 1);
        if (t == null) throw new Exception("render alinamadi (grafik aygiti yok mu?)");
        return t;
    }

    // ------------------------------------------------------------------ kahraman

    private static GameObject SpawnHero(out Animator animator)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(AssetStudioBridge.HeroFbxPath);
        if (model == null) throw new Exception("Hero.fbx yok");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        go.name = "VitrinKahraman";
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        animator = go.GetComponent<Animator>();
        if (animator == null) animator = go.AddComponent<Animator>();
        if (animator.avatar == null) animator.avatar = HeroAnimationImporter.LoadHeroAvatar();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        // Yakin cekimde kamera yalniz eli gorur; SkinnedMeshRenderer sinirlari dinlenme pozuna gore oldugu icin poz
        // disari tasinca ag gorus disi sayilip cizilmiyordu (darbe karesinde el/kol kayboldu). Sinirlar genisletilir.
        foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            smr.updateWhenOffscreen = true;
            smr.localBounds = new Bounds(Vector3.zero, Vector3.one * 8f);
            // Butun kareler tek editor karesinde cizilir; deri kemikleri normalde oyun dongusunde (kare basina bir kez)
            // izler. Bu bayrak olmadan ag ILK pozda kalir, silah (kemigin cocugu) ise hareket eder: sahte "el silahta degil".
            smr.forceMatrixRecalculationPerRender = true;
        }
        return go;
    }

    private static WeaponSO WeaponFor(WeaponVisualCatalogSO.Entry entry, out bool temporary)
    {
        temporary = false;
        var so = AssetDatabase.LoadAssetAtPath<WeaponSO>($"{WeaponSOFolder}/Weapon_Gen_{entry.weaponId}.asset");
        if (so != null) return so;
        temporary = true;
        so = ScriptableObject.CreateInstance<WeaponSO>();
        so.name = "Vitrin_" + entry.weaponId;
        so.weaponName = string.IsNullOrEmpty(entry.weaponName) ? entry.displayName : entry.weaponName;
        so.weaponType = entry.weaponType;
        return so;
    }

    /// <summary>Klibi oyundaki gibi (CombatAnimationPlayer: Playables, ayak IK kapali) pozlar; calismazsa SampleAnimation.</summary>
    private sealed class PoseSampler : IDisposable
    {
        private PlayableGraph graph;
        private AnimationClipPlayable playable;
        private readonly Animator animator;
        private readonly AnimationClip clip;
        public string method;

        public PoseSampler(Animator animator, AnimationClip clip)
        {
            this.animator = animator;
            this.clip = clip;
            Transform probe = HeroWeaponSocket.FindDeep(animator.transform, "mixamorig:RightHand");
            Vector3 rest = probe != null ? probe.position : Vector3.zero;

            graph = PlayableGraph.Create("AssetStudioShowcase");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
            var output = AnimationPlayableOutput.Create(graph, "Vitrin", animator);
            output.SetSourcePlayable(playable);
            method = "PlayableGraph";
            Sample(clip.length * 0.35f);
            if (probe != null && (probe.position - rest).sqrMagnitude < 1e-8f)
            {
                // Grafik pozu yazmadi: klasik ornekleme.
                graph.Destroy();
                method = "SampleAnimation";
                Sample(clip.length * 0.35f);
                if ((probe.position - rest).sqrMagnitude < 1e-8f) method = "POZ YAZILAMADI";
            }
        }

        public void Sample(float time)
        {
            time = Mathf.Clamp(time, 0f, clip.length);
            if (graph.IsValid())
            {
                playable.SetTime(time);
                playable.SetTime(time); // iki kez: onceki zaman da ayni olsun (delta 0)
                graph.Evaluate(0f);
            }
            else
            {
                clip.SampleAnimation(animator.gameObject, time);
            }
        }

        public void Dispose()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }

    // ------------------------------------------------------------------ klip + silah

    private static object RenderPair(Stage stage, WeaponVisualCatalogSO catalog, CombatAnimationLibrarySO library,
        WeaponVisualCatalogSO.Entry entry, Move move, bool renderHands, List<Texture2D> swordCompare)
    {
        var rep = new Dictionary<string, object> { ["clip"] = move.clipName, ["weapon"] = entry.weaponId };
        GameObject hero = SpawnHero(out Animator animator);
        WeaponSO weapon = WeaponFor(entry, out bool tempWeapon);
        try
        {
            // Oyundaki yol: soket bileseni + Refresh (katalog soketi, prefab, eski kilicin gizlenmesi).
            HeroWeaponSocket socket = HeroWeaponSocket.EnsureFor(animator);
            socket.Refresh(weapon);
            rep["attachedEntry"] = socket.ActiveEntry != null ? socket.ActiveEntry.weaponId : null;
            rep["animationKey"] = socket.CurrentAnimationKey;
            rep["socketR"] = socket.RightSocket != null;
            rep["socketL"] = socket.LeftSocket != null;
            if (socket.ActiveEntry == null || socket.ActiveEntry.weaponId != entry.weaponId)
                problems.Add($"{move.clipName}/{entry.weaponId}: soket beklenen gorseli takmadi ({rep["attachedEntry"]})");

            Transform legacy = HeroWeaponSocket.FindDeep(hero.transform, HeroWeaponSocket.LegacySwordName);
            var legacyRenderer = legacy != null ? legacy.GetComponent<MeshRenderer>() : null;
            rep["legacySwordHidden"] = legacyRenderer != null && !legacyRenderer.enabled;

            WeaponVisual main = socket.ActiveVisuals.Count > 0 ? socket.ActiveVisuals[0] : null;
            WeaponVisual off = socket.ActiveVisuals.Count > 1 ? socket.ActiveVisuals[1] : null;
            if (main == null) { problems.Add($"{move.clipName}/{entry.weaponId}: WeaponVisual yok"); return rep; }
            rep["prefabs"] = socket.ActiveVisuals.Select(v => (object)v.gameObject.name).ToList();

            // Oyunun secegi klip (set + attackId + kombo adimi).
            if (library != null)
            {
                CombatAnimationSetSO set = library.HeroSet(entry.weaponType);
                AttackAnimationEntry pick = set != null ? set.FindAttack(move.motion, socket.CurrentAnimationKey, move.comboStep, 0) : null;
                rep["gamePick"] = pick != null && pick.clip != null ? pick.clip.name : null;
                rep["gamePickIsThisClip"] = pick != null && pick.clip == move.clip;
                if (pick != null)
                {
                    rep["impactNormalized"] = pick.impactNormalized;
                    if (move.mechImpactTime > 0f)
                    {
                        float raw = move.clip.length * pick.impactNormalized / Mathf.Clamp(move.mechImpactTime, 0.04f, 0.4f) * Mathf.Max(0.1f, pick.speed);
                        rep["playbackSpeedRaw"] = raw;
                        rep["playbackSpeedClamped"] = Mathf.Clamp(raw, 0.75f, 8f);
                    }
                }
            }

            Transform footL = HeroWeaponSocket.FindDeep(hero.transform, "mixamorig:LeftFoot");
            Transform footR = HeroWeaponSocket.FindDeep(hero.transform, "mixamorig:RightFoot");
            Transform handR = HeroWeaponSocket.FindDeep(hero.transform, "mixamorig:RightHand");
            Transform handL = HeroWeaponSocket.FindDeep(hero.transform, "mixamorig:LeftHand");
            Transform hips = HeroWeaponSocket.FindDeep(hero.transform, "mixamorig:Hips");
            rep["restHips"] = hips != null ? V(hips.position) : null;
            // Tarif karakter uzayinin kokeni kalcanin (dinlenme pozunda) yerdeki izdusumudur; model koku degil.
            charOrigin = hips != null ? new Vector3(hips.position.x, 0f, hips.position.z) : Vector3.zero;
            rep["charOrigin"] = V(charOrigin);
            if (handR != null) rep["gripToWristDistance"] = Vector3.Distance(handR.position, main.transform.position);
            GripGeometry(hero, socket, handR, rep);

            using (var sampler = new PoseSampler(animator, move.clip))
            {
                rep["sampler"] = sampler.method;
                rep["clipLength"] = move.clip.length;
                rep["clipHumanMotion"] = move.clip.humanMotion;
                if (sampler.method == "POZ YAZILAMADI") problems.Add($"{move.clipName}: klip pozu yazilamadi");

                // ---- olcum (kahraman kokende, +Z'ye bakar): karakter uzayi = (sag, ileri, yukari)
                Measure(move, sampler, hero, main, off, socket, footL, footR, handL, rep);

                // ---- render
                int n = Mathf.Max(1, move.frameCount);
                int w75 = Mathf.Clamp(Mathf.RoundToInt(move.windupFrames * 0.75f), 0, n);
                int impact = Mathf.Clamp(move.impactFrame, 0, n);
                int activeEnd = Mathf.Clamp(move.impactFrame + move.activeFrames, 0, n);
                int recMid = Mathf.Clamp(activeEnd + move.recoveryFrames / 2, 0, n);
                int[] frames = { 0, w75, impact, activeEnd, recMid };
                Color32[] bands = { BandWindup, BandWindup, BandImpact, BandActive, BandRecovery };
                rep["frames"] = frames.Select(f => (object)f).ToList();

                float reach = Mathf.Max(0.5f, Vector3.Distance(main.transform.position, main.bladeTip.position));
                float half = 1.15f + reach * 0.62f;
                var studio = new List<Texture2D>();
                var game = new List<Texture2D>();
                Texture2D gameFull = null;
                string tag = $"{entry.weaponId}__{move.clipName}";

                for (int i = 0; i < frames.Length; i++)
                {
                    sampler.Sample(frames[i] / move.fps);

                    // (a) yakin studyo: kahraman kameraya 40 derece donuk.
                    hero.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 140f, 0f));
                    AimStudio(stage, new Vector3(0f, 1.05f + reach * 0.18f, 0f), half);
                    Texture2D st = Capture(stage, StudioTile, StudioTile);
                    Band(st, bands[i], 10);
                    studio.Add(st);
                    Tile(st, $"{tag}_studyo_{i}_k{frames[i]:00}.png");

                    // (b) oyun kamerasi: kahraman ekranin sagina bakar, 20 derece kameraya donuk.
                    hero.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 110f, 0f));
                    AimGame(stage, new Vector3(0f, 0.95f, 0f));
                    Texture2D full = Capture(stage, GameW, GameH);
                    Vector3 vp = stage.cam.WorldToViewportPoint(new Vector3(0.25f, 0.95f, 0f));
                    Texture2D crop = Crop(full, Mathf.RoundToInt(vp.x * GameW), Mathf.RoundToInt(vp.y * GameH), GameCropW, GameCropH);
                    Texture2D up = Upscale(crop, GameUpscale);
                    Band(up, bands[i], 8);
                    game.Add(up);
                    Tile(up, $"{tag}_oyun_{i}_k{frames[i]:00}.png");
                    if ((i == 0 || i == 2) && move.layer == "weapon" && entry.weaponType == WeaponType.Sword)
                        swordCompare.Add(Upscale(crop, 3));
                    UnityEngine.Object.DestroyImmediate(crop);
                    if (i == 2) gameFull = full; else UnityEngine.Object.DestroyImmediate(full);

                    if (i == 0 && rep.ContainsKey("heroPixelHeight") == false)
                    {
                        // Kahramanin ekrandaki boyu (ayak - bas ustu), 1080p.
                        Transform head = HeroWeaponSocket.FindDeep(hero.transform, "mixamorig:HeadTop_End") ?? HeroWeaponSocket.FindDeep(hero.transform, "mixamorig:Head");
                        if (head != null)
                        {
                            float top = stage.cam.WorldToViewportPoint(head.position).y * GameH;
                            float bottom = stage.cam.WorldToViewportPoint(hero.transform.position).y * GameH;
                            rep["heroPixelHeight"] = top - bottom;
                        }
                    }
                }

                Save(Strip(studio, 4), $"{tag}_studyo.png", "yakin studyo: baslangic | kurulum %75 | darbe | etkin sonu | toparlanma ortasi");
                Save(Strip(game, 4), $"{tag}_oyun.png", $"oyun kamerasi (1080p'den {GameCropW}x{GameCropH} kesit, x{GameUpscale}): ayni bes kare");
                if (gameFull != null) Save(gameFull, $"{tag}_oyun_tam_darbe.png", "oyun kamerasi tam kare 1920x1080, darbe karesi");
                foreach (Texture2D t in studio) UnityEngine.Object.DestroyImmediate(t);
                foreach (Texture2D t in game) UnityEngine.Object.DestroyImmediate(t);

                // ---- el yakin cekimi (silah basina bir kez)
                if (renderHands) RenderHands(stage, hero, sampler, move, entry, socket, handR, handL, main, impact);
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(hero);
            if (tempWeapon) UnityEngine.Object.DestroyImmediate(weapon);
        }
        return rep;
    }

    private static void Measure(Move move, PoseSampler sampler, GameObject hero, WeaponVisual main, WeaponVisual off, HeroWeaponSocket socket,
        Transform footL, Transform footR, Transform handL, Dictionary<string, object> rep)
    {
        hero.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        int n = Mathf.Max(1, move.frameCount);
        float tipMax = 0f, baseMax = 0f, tipSum = 0f, offTipMax = 0f, offGripMax = 0f, offGripAtImpact = -1f;
        int tipWorstFrame = -1, count = 0;
        float mirrorTipMax = 0f;
        Vector3 fl0 = Vector3.zero, fr0 = Vector3.zero;
        float slideL = 0f, slideR = 0f;
        var tipUnity = new List<object>();
        bool twoHand = main.gripOff != null && off == null && socket.LeftSocket != null;
        bool sameWeapon = main.weaponId == move.weaponId;
        rep["trackComparedWith"] = sameWeapon ? "uc ve taban (klibin kendi silahi)" : $"yalniz taban (manifest {move.weaponId} ile olculdu)";

        for (int f = 0; f <= n; f++)
        {
            sampler.Sample(f / move.fps);
            Vector3 tip = CharSpace(main.bladeTip.position), bas = CharSpace(main.bladeBase.position);
            if (f < move.tip.Count)
            {
                // Manifest yolu klibin kendi silahiyla olculdu; baska silahta uc, bicak boyu farki kadar kayar: taban esas alinir.
                float e = sameWeapon ? Vector3.Distance(tip, move.tip[f]) : (f < move.bas.Count ? Vector3.Distance(bas, move.bas[f]) : 0f);
                float eb = f < move.bas.Count ? Vector3.Distance(bas, move.bas[f]) : 0f;
                if (e > tipMax) { tipMax = e; tipWorstFrame = f; }
                baseMax = Mathf.Max(baseMax, eb);
                tipSum += e;
                count++;
                // Tani: sag-sol aynali eslesme daha mi iyi (eksen hatasi belirtisi)?
                mirrorTipMax = Mathf.Max(mirrorTipMax, Vector3.Distance(new Vector3(-tip.x, tip.y, tip.z), move.tip[f]));
            }
            if (off != null && f < move.offTip.Count)
                offTipMax = Mathf.Max(offTipMax, Vector3.Distance(CharSpace(off.bladeTip.position), move.offTip[f]));
            if (twoHand)
            {
                float d = Vector3.Distance(socket.LeftSocket.position, main.gripOff.position);
                offGripMax = Mathf.Max(offGripMax, d);
                if (f == move.impactFrame) offGripAtImpact = d;
            }
            if (f == 0) { fl0 = footL != null ? footL.position : Vector3.zero; fr0 = footR != null ? footR.position : Vector3.zero; }
            else
            {
                if (footL != null) slideL = Mathf.Max(slideL, Vector3.Distance(footL.position, fl0));
                if (footR != null) slideR = Mathf.Max(slideR, Vector3.Distance(footR.position, fr0));
            }
            if (f == 0 || f == move.impactFrame || f == n) tipUnity.Add(new Dictionary<string, object> { ["frame"] = f, ["tip"] = V(tip), ["manifest"] = f < move.tip.Count ? V(move.tip[f]) : null });
        }

        if (count > 0)
        {
            rep["tipErrorMax"] = tipMax;
            rep["tipErrorMean"] = tipSum / count;
            rep["tipErrorWorstFrame"] = tipWorstFrame;
            rep["baseErrorMax"] = baseMax;
            rep["tipErrorIfMirrored"] = mirrorTipMax;
            rep["tipSamples"] = tipUnity;
            if (tipMax > 0.05f) problems.Add($"{move.clipName}/{main.weaponId}: bicak ucu Blender yolundan en cok {tipMax:F3} m sapiyor (kare {tipWorstFrame})");
        }
        if (off != null && move.offTip.Count > 0) rep["offTipErrorMax"] = offTipMax;
        if (twoHand)
        {
            rep["offGripDistanceMax"] = offGripMax;
            rep["offGripDistanceAtImpact"] = offGripAtImpact;
            if (offGripMax > 0.05f) problems.Add($"{move.clipName}: iki elli tutusta sol el GripOff'tan en cok {offGripMax:F3} m uzak");
        }
        rep["footMoveMaxL"] = slideL;
        rep["footMoveMaxR"] = slideR;
        rep["stepFoot"] = move.stepFoot;
        // Adim atmayan ayak yere kilitli olmali.
        float planted = move.stepFoot == "L" ? slideR : (move.stepFoot == "R" ? slideL : Mathf.Max(slideL, slideR));
        rep["plantedFootSlideMax"] = planted;
        if (planted > 0.03f) problems.Add($"{move.clipName}: yere kilitli ayak Unity'de {planted:F3} m kayiyor");
    }

    /// <summary>
    /// Kahraman kokende ve +Z'ye bakarken dunya -> tarif karakter uzayi (sag, ileri, yukari). Koken kalcanin dinlenme
    /// pozundaki yer izdusumudur (sozlesme bolum 4); Hero.fbx'te kalca model kokunun 1.4 cm onundedir.
    /// </summary>
    private static Vector3 CharSpace(Vector3 world) => new Vector3(world.x - charOrigin.x, world.z - charOrigin.z, world.y);

    private static Vector3 charOrigin;

    private static void RenderHands(Stage stage, GameObject hero, PoseSampler sampler, Move move, WeaponVisualCatalogSO.Entry entry,
        HeroWeaponSocket socket, Transform handR, Transform handL, WeaponVisual main, int impactFrame)
    {
        if (handR == null || socket.RightSocket == null) return;
        var tiles = new List<Texture2D>();
        bool both = entry.hands >= 2 || entry.offPrefab != null;
        hero.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 140f, 0f));
        Transform middle = HeroWeaponSocket.FindDeep(hero.transform, "mixamorig:RightHandMiddle1");

        // Bakis yonleri soket cercevesinden gelir: yuz (+y / -y) ve kenar (+x / -x). Govde araya girmesin diye her pozda
        // gogusten en uzak iki yon secilir (rank 0 = en acik, 1 = ikinci).
        Transform chest = HeroWeaponSocket.FindDeep(hero.transform, "mixamorig:Spine2") ?? HeroWeaponSocket.FindDeep(hero.transform, "mixamorig:Spine");
        void Shot(int frame, int rank, float fracture)
        {
            sampler.Sample(frame / move.fps);
            foreach (WeaponVisual v in socket.ActiveVisuals) v.SetParams(fracture, 0f);
            Transform sk = socket.RightSocket;
            Vector3 palm = middle != null ? Vector3.Lerp(handR.position, middle.position, 0.6f) : handR.position;
            Vector3 target = Vector3.Lerp(sk.position, palm, 0.5f);
            float half = 0.17f;
            if (both && handL != null)
            {
                target = (target + handL.position) * 0.5f;
                half = Mathf.Max(0.2f, Vector3.Distance(handR.position, handL.position) * 0.5f + 0.16f);
            }
            Vector3 outward = chest != null ? (target - chest.position).normalized : sk.up;
            Vector3[] dirs = { sk.up, -sk.up, sk.right, -sk.right };
            Vector3 from = dirs.OrderByDescending(d => Vector3.Dot(d, outward)).ElementAt(Mathf.Clamp(rank, 0, 3));
            const float fov = 22f;
            float dist = half / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            stage.cam.fieldOfView = fov;
            stage.cam.transform.position = target + from * dist;
            stage.cam.transform.rotation = Quaternion.LookRotation(-from, sk.forward); // bicak yonu ekranda yukari
            AimLights(stage);
            // Yakin cekimde ana isik kameradan gelsin (el govde golgesinde kalmasin).
            stage.key.transform.rotation = Quaternion.LookRotation((-from + sk.forward * -0.3f).normalized);
            Texture2D t = Capture(stage, StudioTile, StudioTile);
            tiles.Add(t);
            Tile(t, $"{entry.weaponId}_el_{tiles.Count - 1}.png");
        }

        Shot(0, 0, 0f);               // baslangic, en acik yon
        Shot(0, 1, 0f);               // baslangic, ikinci yon
        Shot(impactFrame, 0, 0f);     // darbe, en acik yon
        Shot(impactFrame, 1, 0f);     // darbe, ikinci yon
        Shot(impactFrame, 0, 0.55f);  // darbe; T3 kirilma tabani
        foreach (WeaponVisual v in socket.ActiveVisuals) v.SetParams(0f, 0f);
        Save(Strip(tiles, 4), $"{entry.weaponId}_el.png",
            "el yakin cekim (bicak ekranda yukari): baslangic 1. yon | baslangic 2. yon | darbe 1. yon | darbe 2. yon | darbe (_Fracture 0.55)");
        foreach (Texture2D t in tiles) UnityEngine.Object.DestroyImmediate(t);
    }

    /// <summary>
    /// Tutus geometrisi (dinlenme pozunda): Grip noktasi avucun neresinde, bicak ekseni parmak eksenine gore kac derece.
    /// Cekic tutusunda kabza avucun icinden gecer (Grip avuc merkezinde) ve bicak ekseni parmak eksenine dike yakindir.
    /// </summary>
    private static void GripGeometry(GameObject hero, HeroWeaponSocket socket, Transform handR, Dictionary<string, object> rep)
    {
        Transform middle = HeroWeaponSocket.FindDeep(hero.transform, "mixamorig:RightHandMiddle1");
        Transform fore = HeroWeaponSocket.FindDeep(hero.transform, "mixamorig:RightForeArm");
        if (handR == null || middle == null || socket.RightSocket == null) return;
        Transform sk = socket.RightSocket;
        Vector3 fingerAxis = (middle.position - handR.position).normalized;
        Vector3 palm = Vector3.Lerp(handR.position, middle.position, 0.6f);
        rep["gripToPalmCenter"] = Vector3.Distance(sk.position, palm);
        rep["wristToMiddle1"] = Vector3.Distance(handR.position, middle.position);
        rep["bladeVsFingerAxisDeg"] = Vector3.Angle(sk.forward, fingerAxis);
        if (fore != null) rep["bladeVsForearmDeg"] = Vector3.Angle(sk.forward, (handR.position - fore.position).normalized);
        rep["edgeVsFingerAxisDot"] = Vector3.Dot(sk.right, fingerAxis);
    }

    // ------------------------------------------------------------------ kirilma dizisi

    private static object RenderFracture(Stage stage, WeaponVisualCatalogSO.Entry entry)
    {
        var rep = new Dictionary<string, object> { ["weapon"] = entry.weaponId };
        var holder = new GameObject("VitrinSilah_" + entry.weaponId);
        try
        {
            // Bicak yukari (+z -> dunya yukari), kenar saga (+x -> dunya +X), yuz kameraya; 25 derece ceyrek donus.
            Quaternion stand = Quaternion.Euler(0f, 25f, 0f) * Quaternion.LookRotation(Vector3.up, Vector3.back);
            var visuals = new List<WeaponVisual>();
            float maxLen = 0f;
            GameObject[] prefabs = { entry.mainPrefab, entry.offPrefab };
            int placed = 0;
            foreach (GameObject prefab in prefabs)
            {
                if (prefab == null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
                float x = entry.offPrefab != null ? (placed == 0 ? -0.22f : 0.22f) : 0f;
                go.transform.SetPositionAndRotation(new Vector3(x, 0.5f, 0f), stand);
                var v = go.GetComponent<WeaponVisual>();
                if (v == null) continue;
                visuals.Add(v);
                if (v.bladeTip != null) maxLen = Mathf.Max(maxLen, Vector3.Distance(go.transform.position, v.bladeTip.position));
                placed++;
            }
            if (visuals.Count == 0) { problems.Add($"{entry.weaponId}: prefab'da WeaponVisual yok"); return rep; }

            // Malzeme denetimi.
            var mats = visuals.SelectMany(v => v.renderers ?? new Renderer[0]).Where(r => r != null).SelectMany(r => r.sharedMaterials).Distinct().ToList();
            rep["materials"] = mats.Select(m => (object)(m == null ? "null" : $"{m.name} [{(m.shader != null ? m.shader.name : "shader yok")}]")).ToList();
            Material any = mats.FirstOrDefault(m => m != null);
            if (any != null)
            {
                rep["axisEdge"] = V(any.GetVector("_AxisEdge"));
                rep["axisFlat"] = V(any.GetVector("_AxisFlat"));
                rep["axisAlong"] = V(any.GetVector("_AxisAlong"));
            }

            rep["flatDriftVerts"] = FlatDriftProbe(visuals[0], any);

            float half = maxLen * 0.5f + 0.42f;
            Vector3 target = new Vector3(0f, 0.5f + maxLen * 0.5f - 0.08f, 0f);
            int tw = 400, th = 800;
            float aspect = tw / (float)th;
            (float f, float g, string name)[] steps =
            {
                (0f, 0f, "F0"), (0.3f, 0f, "F03"), (0.6f, 0f, "F06"), (1f, 0f, "F10"), (0.3f, 1f, "glitch"),
            };
            var tiles = new List<Texture2D>();
            var stats = new List<object>();
            Color32[] first = null, f03 = null;
            foreach (var step in steps)
            {
                foreach (WeaponVisual v in visuals) v.SetParams(step.f, step.g);
                AimStudio(stage, target, half, 0f, 8f, 20f);
                Texture2D t = Capture(stage, tw, th);
                Color32[] px = t.GetPixels32();
                var st = PixelStats(px);
                st["step"] = step.name;
                if (first == null) first = px;
                else st["diffFromF0"] = MeanDiff(first, px);
                if (step.name == "F03") f03 = px;
                if (step.name == "glitch" && f03 != null) st["diffFromF03"] = MeanDiff(f03, px);
                stats.Add(st);
                if ((float)st["pinkFraction"] > 0.01f) problems.Add($"{entry.weaponId}: {step.name} karesinde pembe (shader hatasi) pikseller var");
                tiles.Add(t);
                Tile(t, $"{entry.weaponId}_kirilma_{step.name}.png");
            }
            rep["tiles"] = stats;

            // Kenardan bakis (_Fracture 1): yuz yonundeki kopma isareti Blender onizlemesiyle karsilastirilir.
            foreach (WeaponVisual v in visuals) v.SetParams(1f, 0f);
            AimStudio(stage, target, half, 90f, 8f, 20f);
            Texture2D edge = Capture(stage, tw, th);
            tiles.Add(edge);
            Tile(edge, $"{entry.weaponId}_kirilma_F10_kenar.png");

            Save(Strip(tiles, 4), $"{entry.weaponId}_kirilma.png", "_Fracture 0 | 0.3 | 0.6 | 1.0 | 0.3 + _GlitchAmount 1 | 1.0 kenardan");
            foreach (Texture2D t in tiles) UnityEngine.Object.DestroyImmediate(t);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(holder);
        }
        return rep;
    }

    /// <summary>
    /// Yuz yonu (_AxisFlat) isaretinin sayisal denetimi icin veri: yuz yonunde en cok kopan koselerin prefab cercevesindeki
    /// (x kenar, y yuz, z boy) konumu ve _Fracture = 1 otelemesi. Blender'daki ayni koselerle (konum.y ile oteleme.y'nin
    /// birbirine gore yonu) karsilastirilir; el tercihi (sag/sol el koordinat) bu karsilastirmayi etkilemez.
    /// </summary>
    private static object FlatDriftProbe(WeaponVisual visual, Material mat)
    {
        var list = new List<object>();
        MeshFilter mf = visual.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.sharedMesh != null);
        if (mf == null || mat == null || !mf.sharedMesh.isReadable) return list;
        Mesh mesh = mf.sharedMesh;
        var uv1 = new List<Vector2>();
        var uv2 = new List<Vector2>();
        mesh.GetUVs(1, uv1);
        mesh.GetUVs(2, uv2);
        Vector3[] verts = mesh.vertices;
        if (uv1.Count != verts.Length || uv2.Count != verts.Length) return list;
        Vector3 e = mat.GetVector("_AxisEdge"), f = mat.GetVector("_AxisFlat"), a = mat.GetVector("_AxisAlong");
        Transform root = visual.transform, mt = mf.transform;
        var seen = new HashSet<string>();
        foreach (int i in Enumerable.Range(0, verts.Length).OrderByDescending(k => Mathf.Abs(uv1[k].y)))
        {
            Vector3 pos = root.InverseTransformPoint(mt.TransformPoint(verts[i]));
            if (Mathf.Abs(pos.y) < 0.002f) continue;
            string key = $"{pos.x:F3}/{pos.y:F3}/{pos.z:F3}";
            if (!seen.Add(key)) continue;
            Vector3 drift = root.InverseTransformVector(mt.TransformVector(uv1[i].x * e + uv1[i].y * f + uv2[i].x * a));
            list.Add(new Dictionary<string, object> { ["pos"] = V(pos), ["drift"] = V(drift), ["uv1"] = V(new Vector3(uv1[i].x, uv1[i].y, uv2[i].x)) });
            if (list.Count >= 8) break;
        }
        return list;
    }

    private static void RenderLineup(Stage stage, WeaponVisualCatalogSO catalog)
    {
        var holder = new GameObject("VitrinDizi");
        try
        {
            Quaternion stand = Quaternion.Euler(0f, 20f, 0f) * Quaternion.LookRotation(Vector3.up, Vector3.back);
            var prefabs = new List<GameObject>();
            foreach (var e in catalog.entries.Where(e => e != null && e.mainPrefab != null))
            {
                prefabs.Add(e.mainPrefab);
                if (e.offPrefab != null) prefabs.Add(e.offPrefab);
            }
            if (prefabs.Count == 0) return;
            float spacing = 0.5f, maxLen = 0f;
            for (int i = 0; i < prefabs.Count; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i], holder.transform);
                go.transform.SetPositionAndRotation(new Vector3((i - (prefabs.Count - 1) * 0.5f) * spacing, 0.5f, 0f), stand);
                var v = go.GetComponent<WeaponVisual>();
                if (v != null)
                {
                    v.SetParams(0.12f, 0f);
                    if (v.bladeTip != null) maxLen = Mathf.Max(maxLen, Vector3.Distance(go.transform.position, v.bladeTip.position));
                }
            }
            int w = 1400, h = 800;
            float half = maxLen * 0.5f + 0.4f;
            AimStudio(stage, new Vector3(0f, 0.5f + maxLen * 0.5f - 0.1f, 0f), half, 0f, 8f, 24f);
            Texture2D t = Capture(stage, w, h);
            // Post-processing (Bloom) gercekten calisiyor mu: ayni kare post kapali cekilir ve fark olculur.
            var extra = stage.cam.GetUniversalAdditionalCameraData();
            extra.renderPostProcessing = false;
            Texture2D noPost = Capture(stage, w, h);
            extra.renderPostProcessing = true;
            Color32[] withPx = t.GetPixels32(), withoutPx = noPost.GetPixels32();
            float postDiff = MeanDiff(withPx, withoutPx);
            postProbe = new Dictionary<string, object>
            {
                ["meanDiffPostOnVsOff"] = postDiff,
                ["brightFractionPostOn"] = PixelStats(withPx)["brightFraction"],
                ["brightFractionPostOff"] = PixelStats(withoutPx)["brightFraction"],
                ["effective"] = postDiff > 0.0005f,
                ["note"] = postDiff > 0.0005f
                    ? "Bloom'lu Volume kameranin renderer'inda calisiyor (post acik/kapali kareler farkli)"
                    : "post-processing bu yakalama yolunda ETKISIZ (post acik/kapali kareler ayni); goruntuler fiilen post'suz",
            };
            UnityEngine.Object.DestroyImmediate(noPost);
            Save(t, "_silahlar_dizi.png", "butun silah prefab'lari yan yana (_Fracture 0.12), katalog sirasiyla");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(holder);
        }
    }

    // ------------------------------------------------------------------ manifest

    private static List<Move> LoadMoves()
    {
        var list = new List<Move>();
        if (!Directory.Exists(AssetStudioBridge.HeroAnimFolder)) return list;
        foreach (string file in Directory.GetFiles(AssetStudioBridge.HeroAnimFolder, "*.move.json").OrderBy(f => f, StringComparer.Ordinal))
        {
            var root = AssetStudioBridge.Json.Parse(File.ReadAllText(file)) as Dictionary<string, object>;
            if (root == null) continue;
            var spec = root.TryGetValue("spec", out object so) ? so as Dictionary<string, object> : null;
            string Pick(string key) => AssetStudioBridge.Json.Str(root, key) ?? AssetStudioBridge.Json.Str(spec, key);
            var m = new Move
            {
                clipName = Pick("clip") ?? Path.GetFileName(file).Replace(".move.json", ""),
                weaponId = Pick("weaponId"),
                layer = Pick("layer") ?? "weapon",
                attackId = Pick("attackId") ?? "",
                grip = Pick("grip"),
                comboStep = AssetStudioBridge.Json.Int(root, "comboStep", AssetStudioBridge.Json.Int(spec, "comboStep", -1)),
                frameCount = AssetStudioBridge.Json.Int(root, "frameCount", 0),
                impactFrame = AssetStudioBridge.Json.Int(root, "impactFrame", 0),
                length = AssetStudioBridge.Json.Float(root, "length", 0f),
                fps = AssetStudioBridge.Json.Float(root, "fps", 30f),
                impactNormalized = AssetStudioBridge.Json.Float(root, "impactNormalized", 0f),
            };
            Enum.TryParse(Pick("weaponType") ?? "", true, out m.weaponType);
            Enum.TryParse(Pick("motion") ?? "", true, out m.motion);
            if (root.TryGetValue("timingFrames", out object tf) && tf is Dictionary<string, object> tfd)
            {
                m.windupFrames = AssetStudioBridge.Json.Int(tfd, "windup", m.impactFrame);
                m.activeFrames = AssetStudioBridge.Json.Int(tfd, "active", 4);
                m.recoveryFrames = AssetStudioBridge.Json.Int(tfd, "recovery", Mathf.Max(0, m.frameCount - m.impactFrame - 4));
            }
            else
            {
                m.windupFrames = m.impactFrame;
                m.activeFrames = 4;
                m.recoveryFrames = Mathf.Max(0, m.frameCount - m.impactFrame - 4);
            }
            if (root.TryGetValue("footStep", out object fs) && fs is Dictionary<string, object> fsd) m.stepFoot = AssetStudioBridge.Json.Str(fsd, "foot");
            if (spec != null && spec.TryGetValue("mechanics", out object mo) && mo is Dictionary<string, object> mech)
                m.mechImpactTime = AssetStudioBridge.Json.Float(mech, "impactTime", -1f);
            foreach (object o in AssetStudioBridge.Json.List(root, "bladeTrack"))
            {
                if (!(o is Dictionary<string, object> d)) continue;
                if (d.TryGetValue("tip", out object tv) && AssetStudioBridge.Json.TryVec3(tv, out Vector3 tip)) m.tip.Add(tip);
                if (d.TryGetValue("base", out object bv) && AssetStudioBridge.Json.TryVec3(bv, out Vector3 bas)) m.bas.Add(bas);
                if (d.TryGetValue("offTip", out object otv) && AssetStudioBridge.Json.TryVec3(otv, out Vector3 ot)) m.offTip.Add(ot);
                if (d.TryGetValue("offBase", out object obv) && AssetStudioBridge.Json.TryVec3(obv, out Vector3 ob)) m.offBase.Add(ob);
            }
            string fbx = $"{AssetStudioBridge.HeroAnimFolder}/{m.clipName}.fbx";
            m.clip = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            list.Add(m);
        }
        return list;
    }

    // ------------------------------------------------------------------ goruntu yardimcilari

    private static void Save(Texture2D tex, string fileName, string note)
    {
        string path = AssetStudioCapture.WritePng(tex, OutDir + "/" + fileName);
        files.Add(new Dictionary<string, object> { ["file"] = OutDir + "/" + fileName, ["width"] = tex.width, ["height"] = tex.height, ["note"] = note });
        UnityEngine.Object.DestroyImmediate(tex);
        Debug.Log("[AssetStudioShowcase] yazildi: " + path);
    }

    private static void Tile(Texture2D tex, string fileName)
    {
        if (string.IsNullOrEmpty(tilesDir)) return;
        AssetStudioCapture.WritePng(tex, Path.Combine(tilesDir, fileName));
    }

    private static Texture2D Crop(Texture2D src, int cx, int cy, int w, int h)
    {
        w = Mathf.Min(w, src.width);
        h = Mathf.Min(h, src.height);
        int x = Mathf.Clamp(cx - w / 2, 0, src.width - w), y = Mathf.Clamp(cy - h / 2, 0, src.height - h);
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        t.SetPixels(src.GetPixels(x, y, w, h));
        t.Apply(false, false);
        return t;
    }

    private static Texture2D Upscale(Texture2D src, int n)
    {
        n = Mathf.Max(1, n);
        int w = src.width, h = src.height;
        Color32[] s = src.GetPixels32();
        var d = new Color32[w * n * h * n];
        for (int y = 0; y < h * n; y++)
        {
            int sy = y / n;
            for (int x = 0; x < w * n; x++) d[y * w * n + x] = s[sy * w + x / n];
        }
        var t = new Texture2D(w * n, h * n, TextureFormat.RGBA32, false, false);
        t.SetPixels32(d);
        t.Apply(false, false);
        return t;
    }

    /// <summary>Karonun ustune evre rengi bandi cizer (gri kurulum, sari darbe, kirmizi etkin, camgobegi toparlanma).</summary>
    private static void Band(Texture2D t, Color32 c, int height)
    {
        Color32[] px = t.GetPixels32();
        int w = t.width, h = t.height;
        for (int y = h - height; y < h; y++)
            for (int x = 0; x < w; x++) px[y * w + x] = c;
        t.SetPixels32(px);
        t.Apply(false, false);
    }

    private static Texture2D Strip(IList<Texture2D> tiles, int gap)
    {
        int w = tiles.Sum(t => t.width) + gap * (tiles.Count + 1);
        int h = tiles.Max(t => t.height) + gap * 2;
        var px = new Color32[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = Gap;
        int x0 = gap;
        foreach (Texture2D t in tiles)
        {
            Color32[] s = t.GetPixels32();
            for (int y = 0; y < t.height; y++)
                Array.Copy(s, y * t.width, px, (y + gap) * w + x0, t.width);
            x0 += t.width + gap;
        }
        var o = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        o.SetPixels32(px);
        o.Apply(false, false);
        return o;
    }

    private static Dictionary<string, object> PixelStats(Color32[] px)
    {
        int pink = 0, bright = 0, violetGlow = 0;
        double luma = 0;
        for (int i = 0; i < px.Length; i++)
        {
            Color32 c = px[i];
            if (c.r > 220 && c.b > 220 && c.g < 70) pink++;
            int mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (mx > 200) bright++;
            if (c.b > 170 && c.b > c.g + 25 && c.r > 90) violetGlow++;
            luma += (0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b) / 255.0;
        }
        return new Dictionary<string, object>
        {
            ["pinkFraction"] = pink / (float)px.Length,
            ["brightFraction"] = bright / (float)px.Length,
            ["violetGlowFraction"] = violetGlow / (float)px.Length,
            ["meanLuma"] = (float)(luma / px.Length),
        };
    }

    private static float MeanDiff(Color32[] a, Color32[] b)
    {
        if (a.Length != b.Length) return -1f;
        double sum = 0;
        for (int i = 0; i < a.Length; i++)
            sum += (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b)) / 765.0;
        return (float)(sum / a.Length);
    }

    private static object V(Vector3 v) => new List<object> { (float)Math.Round(v.x, 4), (float)Math.Round(v.y, 4), (float)Math.Round(v.z, 4) };
    private static object V(Vector4 v) => new List<object> { (float)Math.Round(v.x, 5), (float)Math.Round(v.y, 5), (float)Math.Round(v.z, 5) };

    private static string ArgValue(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    // ------------------------------------------------------------------ JSON yazici

    /// <summary>Sozluk/liste/metin/sayi/bool agacini JSON'a cevirir. indent &lt; 0: tek satir.</summary>
    public static string ToJson(object o, int indent)
    {
        var sb = new StringBuilder();
        WriteJson(sb, o, indent);
        return sb.ToString();
    }

    private static void WriteJson(StringBuilder sb, object o, int indent)
    {
        bool pretty = indent >= 0;
        string pad = pretty ? new string(' ', indent * 2) : "";
        string padIn = pretty ? new string(' ', (indent + 1) * 2) : "";
        switch (o)
        {
            case null: sb.Append("null"); break;
            case string s: sb.Append(AssetStudioBridge.Json.Quote(s)); break;
            case bool b: sb.Append(b ? "true" : "false"); break;
            case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); break;
            case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); break;
            case float f: sb.Append(float.IsNaN(f) || float.IsInfinity(f) ? "null" : f.ToString("0.#####", CultureInfo.InvariantCulture)); break;
            case double d: sb.Append(double.IsNaN(d) || double.IsInfinity(d) ? "null" : d.ToString("0.#####", CultureInfo.InvariantCulture)); break;
            case Dictionary<string, object> dict:
            {
                if (dict.Count == 0) { sb.Append("{}"); break; }
                sb.Append('{');
                int k = 0;
                foreach (var kv in dict)
                {
                    if (pretty) sb.Append('\n').Append(padIn);
                    sb.Append(AssetStudioBridge.Json.Quote(kv.Key)).Append(pretty ? ": " : ":");
                    WriteJson(sb, kv.Value, pretty ? indent + 1 : -1);
                    if (++k < dict.Count) sb.Append(',');
                }
                if (pretty) sb.Append('\n').Append(pad);
                sb.Append('}');
                break;
            }
            case System.Collections.IEnumerable list:
            {
                var items = list.Cast<object>().ToList();
                // Sayi listeleri (vektor) tek satir.
                bool flat = !pretty || items.All(x => x is float || x is double || x is int);
                if (items.Count == 0) { sb.Append("[]"); break; }
                sb.Append('[');
                for (int i = 0; i < items.Count; i++)
                {
                    if (!flat) sb.Append('\n').Append(padIn);
                    WriteJson(sb, items[i], flat ? -1 : indent + 1);
                    if (i < items.Count - 1) sb.Append(flat ? ", " : ",");
                }
                if (!flat) sb.Append('\n').Append(pad);
                sb.Append(']');
                break;
            }
            default: sb.Append(AssetStudioBridge.Json.Quote(Convert.ToString(o, CultureInfo.InvariantCulture))); break;
        }
    }
}
