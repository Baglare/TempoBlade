using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Bridge V2, NPC (Hat 3G): karakter fabrikasinin NPC'leri (kind "npc") + anim_npc klipleri -> oynanabilir prefab.
///   Art/Generated/Characters/npc_*/*.char.json  -> malzeme, FBX ayari, kumas (AstralCharBridge.ImportNpc)
///   Art/Generated/Animations/Npc/*.npcclip.json -> Generic klip (kemik yoluyla baglanir; butun NPC'ler ayni iskelet)
///   -> AstralSlice/Npc/&lt;id&gt;.controller ve AstralSlice/Resources/Iliski/Npc/&lt;id&gt;.prefab (NpcModel; NpcBody yukler).
/// Klip adi durumu verir: Npc_&lt;Ad&gt;_Idle/Talk/IdleFree/CombatIdle/Pause, Throw/Finish/Strum = Act; ortak Npc_Down, Npc_Run.
/// Model +Z'ye bakacak bicimde dondurulur (omuzlardan olculur). Menu: TempoBlade/Asset Studio/NPC Modellerini Kur.
/// Batch: isolated.py run --method AstralNpcBridge.BuildBatch --expect-result
/// </summary>
public static class AstralNpcBridge
{
    private const string CharRoot = "Assets/_Project/Art/Generated/Characters";
    public const string ClipRoot = "Assets/_Project/Art/Generated/Animations/Npc";
    private const string ControllerRoot = "Assets/_Project/AstralSlice/Npc";
    public const string PrefabRoot = "Assets/_Project/AstralSlice/Resources/Iliski/Npc";

    private class ClipInfo
    {
        public string name, character, state;
        public bool loop;
        public float length;
        public Dictionary<string, object> events;
        public AnimationClip clip;
    }

    [MenuItem("TempoBlade/Asset Studio/NPC Modellerini Kur")]
    public static void Menu()
    {
        var errors = new List<string>();
        var report = new List<object>();
        Build(errors, report);
        if (errors.Count == 0) Debug.Log("[AstralNpcBridge] " + report.Count + " NPC kuruldu.");
        else Debug.LogError("[AstralNpcBridge] " + string.Join("\n", errors));
    }

    public static void BuildBatch()
    {
        var errors = new List<string>();
        var report = new List<object>();
        try
        {
            Build(errors, report);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            errors.Add(e.GetType().Name + ": " + e.Message);
        }
        var map = new Dictionary<string, object>
        {
            ["step"] = "npc-build", ["ok"] = errors.Count == 0, ["npcs"] = report,
            ["errors"] = errors.ConvertAll(e => (object)e.Replace("\\", "/"))
        };
        AssetStudioCapture.Result(AssetStudioShowcase.ToJson(map, -1));
        if (errors.Count > 0) EditorApplication.Exit(3);
    }

    public static void Build(List<string> errors, List<object> report)
    {
        EnsureFolder(ControllerRoot);
        EnsureFolder(PrefabRoot);
        List<ClipInfo> clips = ImportClips(errors);
        if (!Directory.Exists(CharRoot)) return;
        foreach (string raw in Directory.GetFiles(CharRoot, "*.char.json", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
        {
            string file = raw.Replace('\\', '/');
            if (!AstralCharBridge.IsNpc(file)) continue;
            var problems = new List<string>();
            var row = new Dictionary<string, object> { ["manifest"] = file };
            report.Add(row);
            try
            {
                CharacterVisualCatalogSO.Entry entry = AstralCharBridge.ImportNpc(file, problems, row);
                if (entry != null && problems.Count == 0) BuildPrefab(entry, clips, problems, row);
            }
            catch (Exception e)
            {
                problems.Add(e.GetType().Name + ": " + e.Message);
            }
            row["ok"] = problems.Count == 0;
            row["problems"] = problems.ConvertAll(p => (object)p);
            errors.AddRange(problems.Select(p => Path.GetFileName(file) + ": " + p));
        }
        AssetDatabase.SaveAssets();
    }

    // ---------------------------------------------------------------- klipler

    private static List<ClipInfo> ImportClips(List<string> errors)
    {
        var list = new List<ClipInfo>();
        if (!Directory.Exists(ClipRoot))
        {
            errors.Add("NPC klip klasoru yok: " + ClipRoot);
            return list;
        }
        foreach (string raw in Directory.GetFiles(ClipRoot, "*.npcclip.json").OrderBy(p => p, StringComparer.Ordinal))
        {
            string file = raw.Replace('\\', '/');
            var data = AssetStudioBridge.Json.Parse(File.ReadAllText(file)) as Dictionary<string, object>;
            if (AssetStudioBridge.Json.Str(data, "schema") != "tb.npcclip.manifest/1" || data == null || !(data.TryGetValue("ok", out object okv) && okv is bool ok && ok))
            {
                errors.Add(Path.GetFileName(file) + ": gecersiz ya da dogrulanmamis klip manifesti");
                continue;
            }
            var info = new ClipInfo
            {
                name = AssetStudioBridge.Json.Str(data, "clip"),
                character = AssetStudioBridge.Json.Str(data, "character") ?? "",
                loop = data.TryGetValue("loop", out object l) && l is bool b && b,
                length = AssetStudioBridge.Json.Float(data, "length", 1f),
                events = data.TryGetValue("events", out object ev) ? ev as Dictionary<string, object> : null
            };
            info.state = StateOf(info.name);
            if (info.state == null)
            {
                errors.Add(info.name + ": klip adindan durum cikmiyor");
                continue;
            }
            string fbx = ClipRoot + "/" + info.name + ".fbx";
            info.clip = ConfigureClip(fbx, info, errors);
            if (info.clip != null) list.Add(info);
        }
        return list;
    }

    private static string StateOf(string clip)
    {
        if (clip == "Npc_Down") return "Down";
        if (clip == "Npc_Run") return "Run";
        string tail = clip.Substring(clip.LastIndexOf('_') + 1);
        switch (tail)
        {
            case "Idle": case "Talk": case "IdleFree": case "CombatIdle": case "Pause": return tail;
            case "Throw": case "Finish": case "Strum": return "Act";
        }
        return null;
    }

    private static AnimationClip ConfigureClip(string path, ClipInfo info, List<string> errors)
    {
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
        {
            errors.Add("klip FBX'i yok: " + path);
            return null;
        }
        importer.importCameras = false;
        importer.importLights = false;
        importer.importVisibility = false;
        importer.importBlendShapes = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        importer.preserveHierarchy = true;          // yol Human.rig/mixamorig:... (NPC modeli de oyle aktarilir)
        importer.importAnimation = true;
        importer.animationCompression = ModelImporterAnimationCompression.Off;
        importer.resampleCurves = true;
        ModelImporterClipAnimation[] defaults = importer.defaultClipAnimations;
        if (defaults.Length == 0)
        {
            errors.Add("klip FBX'inde animasyon yok: " + path);
            return null;
        }
        ModelImporterClipAnimation want = defaults[0];
        want.name = info.name;
        want.loopTime = info.loop;
        want.loopPose = false;
        want.lockRootRotation = false;
        want.lockRootHeightY = false;
        want.lockRootPositionXZ = false;
        ModelImporterClipAnimation[] have = importer.clipAnimations;
        bool same = have.Length == 1 && have[0].name == want.name && have[0].loopTime == want.loopTime
                    && Mathf.Approximately(have[0].firstFrame, want.firstFrame) && Mathf.Approximately(have[0].lastFrame, want.lastFrame);
        if (!same) importer.clipAnimations = new[] { want };
        if (EditorUtility.IsDirty(importer) || !same) importer.SaveAndReimport();
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal));
        if (clip == null) errors.Add("klip yuklenemedi: " + path);
        else if (!clip.legacy && clip.isHumanMotion) errors.Add("klip Generic degil: " + path);
        return clip;
    }

    // ---------------------------------------------------------------- prefab

    private static void BuildPrefab(CharacterVisualCatalogSO.Entry entry, List<ClipInfo> clips, List<string> problems, Dictionary<string, object> row)
    {
        string id = entry.id.StartsWith("npc_", StringComparison.Ordinal) ? entry.id.Substring(4) : entry.id;
        var own = new Dictionary<string, ClipInfo>();
        foreach (ClipInfo c in clips.Where(c => c.character == ""))
            own[c.state] = c;
        foreach (ClipInfo c in clips.Where(c => c.character == entry.id))
            own[c.state] = c; // NPC'nin kendi klibi ortaktan once gelir
        if (!own.ContainsKey("Idle")) problems.Add("Idle klibi yok");
        if (!own.ContainsKey("Talk")) problems.Add("Talk klibi yok");
        if (problems.Count > 0) return;

        // Animator
        string controllerPath = ControllerRoot + "/" + id + ".controller";
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) != null) AssetDatabase.DeleteAsset(controllerPath);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        string[] order = { "Idle", "Talk", "IdleFree", "CombatIdle", "Run", "Act", "Pause", "Down" };
        var states = new List<string>();
        var lengths = new List<float>();
        foreach (string s in order)
        {
            if (!own.TryGetValue(s, out ClipInfo c)) continue;
            AnimatorState st = sm.AddState(s);
            st.motion = c.clip;
            st.writeDefaultValues = false;
            if (s == "Idle") sm.defaultState = st;
            states.Add(s);
            lengths.Add(c.loop ? 0f : c.length);
        }
        EditorUtility.SetDirty(controller);

        // Govde: kok (NpcModel) -> Govde (FBX kopyasi, Animator) -> Human.rig ...
        var root = new GameObject(id);
        GameObject body = UnityEngine.Object.Instantiate(entry.model, root.transform, false);
        body.name = "Govde";
        Transform[] all = body.GetComponentsInChildren<Transform>(true);
        Transform Find(string n) => all.FirstOrDefault(t => t.name == n);
        Transform la = Find("mixamorig:LeftArm"), ra = Find("mixamorig:RightArm");
        if (la == null || ra == null)
        {
            problems.Add("omuz kemikleri bulunamadi (mixamorig:LeftArm/RightArm)");
            UnityEngine.Object.DestroyImmediate(root);
            return;
        }
        Vector3 right = ra.position - la.position;
        Vector3 forward = Vector3.Cross(right, Vector3.up);
        float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        body.transform.localRotation = Quaternion.Euler(0f, -yaw, 0f);
        // Ayak tabani yere: en alcak ayak ucu (Toe) kokte y=0 olsun.
        float sole = all.Where(t => t.name.StartsWith("mixamorig:", StringComparison.Ordinal) && t.name.Contains("Toe"))
            .Select(t => t.position.y).DefaultIfEmpty(0f).Min();
        Transform head = Find("mixamorig:HeadTop_End") ?? Find("mixamorig:Head");

        Animator animator = body.GetComponent<Animator>();
        if (animator == null) animator = body.AddComponent<Animator>();
        animator.avatar = null;
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var model = root.AddComponent<NpcModel>();
        model.npcId = id;
        model.animator = animator;
        model.renderers = body.GetComponentsInChildren<Renderer>(true);
        model.hair = model.renderers.FirstOrDefault(r => r.name == "Hair");
        Transform pervaz = Find("Pervaz");
        model.pervaz = pervaz != null ? pervaz.gameObject : null;
        model.spine = Find("mixamorig:Spine1");
        model.leftShoulder = la;
        model.rightShoulder = ra;
        model.cloth = new CharacterVisualCatalogSO.Entry { id = entry.id };
        model.cloth.cloth.AddRange(entry.cloth);
        model.cloth.colliders.AddRange(entry.colliders);
        model.states = states.ToArray();
        model.lengths = lengths.ToArray();
        if (own.TryGetValue("Act", out ClipInfo act) && act.events != null && act.events.Count > 0)
            model.actEvent = Convert.ToSingle(act.events.Values.First()) * act.length;
        foreach (SkinnedMeshRenderer smr in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            smr.updateWhenOffscreen = true; // dusus/kosu pozlari dinlenme sinirlarinin disina tasar

        if (id == NpcIds.Ebe && model.hair == null) problems.Add("Ebe'nin sac agi (Hair) yok");
        if (id == NpcIds.Silahtar && model.pervaz == null) problems.Add("Silahtar'in pervazi (Pervaz) yok");
        foreach (ClipInfo c in own.Values) CheckBinding(c.clip, body, problems);

        string prefabPath = PrefabRoot + "/" + id + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool saved);
        UnityEngine.Object.DestroyImmediate(root);
        if (!saved) problems.Add("prefab yazilamadi: " + prefabPath);

        row["id"] = id;
        row["prefab"] = prefabPath;
        row["states"] = states.ConvertAll(s => (object)s);
        row["yawFixDeg"] = Math.Round(-yaw, 2);
        row["soleY"] = Math.Round(sole, 4);
        row["headY"] = head != null ? Math.Round(head.position.y, 3) : -1.0;
        row["renderers"] = model.renderers.Length;
        row["clothBones"] = entry.cloth.Count;
        row["actEvent"] = Math.Round(model.actEvent, 3);
        if (Mathf.Abs(sole) > 0.08f) problems.Add("ayak tabani yerde degil: y=" + sole.ToString("F3"));
    }

    /// <summary>Klibin her egrisi govdede bir yola baglanmali (yol tutmazsa klip sessizce hicbir sey oynatmaz).</summary>
    private static void CheckBinding(AnimationClip clip, GameObject body, List<string> problems)
    {
        EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
        int missing = 0;
        string first = null;
        foreach (EditorCurveBinding b in bindings)
        {
            if (b.type != typeof(Transform) || string.IsNullOrEmpty(b.path)) continue;
            if (body.transform.Find(b.path) != null) continue;
            missing++;
            first ??= b.path;
        }
        if (bindings.Length == 0) problems.Add(clip.name + ": klipte egri yok");
        else if (missing > 0) problems.Add(clip.name + ": " + missing + " egri govdede yol bulamadi (or. " + first + ")");
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
