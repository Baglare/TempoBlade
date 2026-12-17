using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Kısa AS-05 yolu. StartBatch'in kayıt ve ürün adı denetiminden sonra çalışır.
// İnceleme modelleri ayrı GUID taşır. Sahne, katalog ve hasar alanı kaydedilmez.
public static partial class AstralGameplayPlaytest
{
    private static bool CharacterReview => Environment.GetCommandLineArgs().Contains("-tbCharacters");
    private static bool ProductionReview => CharacterReview || Environment.GetCommandLineArgs().Contains("-tbProduction");
    private static string ProductionReport => CharacterReview ? "Docs/AssetStudio/raporlar/characters.json" : "Docs/AssetStudio/raporlar/production.json";
    private const string ReviewShots = "Docs/AssetStudio/onizleme/production/";

    private static string ReviewPath(string id)
    {
        var args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, "-tbRevision");
        int version = at < 0 ? 1 : int.Parse(args[at + 1]);
        return "Assets/StudioReview/" + id + "/v" + version + "/";
    }

    private static void ReviewShot(Camera camera, string name)
    {
        var image = AssetStudioCapture.CaptureCamera(camera, 1600, 900, ReviewShots + name + ".png");
        Check("png/" + name, image.ok && image.lumaStdDev > 0.005f, image.error ?? image.method);
    }

    private static Transform FrameOf(GameObject go, string frame) =>
        go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == frame);

    private static void ReviewMesh(DevAssetCatalog.ModelItem item, int expected, int? limit, int maxSlots)
    {
        var go = item.prefab;
        var rs = go.GetComponentsInChildren<Renderer>(true);
        var meshes = rs.Select(r => r is SkinnedMeshRenderer skin ? skin.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh).ToArray();
        bool valid = meshes.Length > 0 && meshes.All(m => m != null && m.vertexCount > 0 &&
            m.HasVertexAttribute(VertexAttribute.TexCoord0) && m.bounds.size.sqrMagnitude > 0);
        Check(go.name + "/uv", valid);
        if (!valid) return;
        int tris = meshes.Sum(m => Enumerable.Range(0, m.subMeshCount).Sum(i => (int)m.GetIndexCount(i) / 3));
        Check(go.name + "/tris", tris > 0 && tris == expected && (!limit.HasValue || tris <= limit.Value), tris);
        var materials = rs.SelectMany(r => r.sharedMaterials).Distinct().ToArray();
        Check(go.name + "/material", materials.Length > 0 && materials.Length <= maxSlots &&
            rs.Select((r, i) => r.sharedMaterials.Length >= meshes[i].subMeshCount).All(x => x) &&
            materials.All(m => m != null && m.shader != null && m.shader.isSupported &&
                m.shader.name != "Hidden/InternalErrorShader" && AssetDatabase.GetAssetPath(m).EndsWith(".mat")),
            string.Join(", ", materials.Select(m => m == null ? "?" : m.name)));
        Check(go.name + "/prefab", PrefabUtility.IsPartOfModelPrefab(go) &&
            go.GetComponentsInChildren<Transform>(true).All(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0));
    }

    [Serializable]
    private class AudioReview
    {
        public AudioOptions technical;
        [Serializable]
        public class AudioOptions
        {
            public bool loop;
            public int eventId;
            public string @event;
            public float seconds;
        }
    }

    private static void ReviewSound()
    {
        var bank = Resources.Load<AudioCueCatalogSO>("Audio/DefaultAudioCueCatalog");
        var parry = bank.cues.Single(c => c.eventId == AudioEventId.PlayerParry);
        var dash = bank.cues.Single(c => c.eventId == AudioEventId.PlayerDash);
        Check("audio/parry", parry.HasClip && parry.clips[0] != null &&
            AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(parry.clips[0])) == "87aa3d902a82a757cd5dc92fd51a12d8");
        foreach (string id in new[] { "sfx_dash", "music_dormant" })
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ReviewPath(id) + id + ".wav");
            bool music = id == "music_dormant";
            var options = JsonUtility.FromJson<AudioReview>(File.ReadAllText(ReviewPath(id) + "review.json")).technical;
            var source = new GameObject("İnceleme").AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = options.loop;
            Check("audio/" + id, clip != null && clip.samples > 0 && clip.channels > 0 &&
                Mathf.Abs(clip.length - options.seconds) < .02f && source.loop == music &&
                (music || (options.eventId == (int)dash.eventId && options.@event == dash.eventId.ToString() &&
                           dash.HasClip && !dash.clips.Contains(clip))),
                clip == null ? "eksik" : clip.length + " s / " + clip.frequency + " Hz");
            Object.Destroy(source.gameObject);
        }
    }

    private static IEnumerator ProductionScenario()
    {
        report["schema"] = "tb.production-review/1";
        report["gpu"] = SystemInfo.graphicsDeviceName;
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 20);
        keepAlive = true;
        yield return StartRoom("Room_01.asset", null);
        AstralGameplayLook.SetWanted(true);
        yield return Until(() => AstralGameplayLook.IsOpen && IsoStage.ActiveCamera != null, 8);
        yield return Seconds(0.6);
        DevAssetCatalog.Rebuild();
        if (CharacterReview)
        {
            yield return CharacterScenario();
            yield break;
        }
        DevAssetCatalog.ModelItem Candidate(string id) =>
            DevAssetCatalog.Models.SingleOrDefault(m => m.source != null && m.source.StartsWith(ReviewPath(id), StringComparison.Ordinal));
        var character = Candidate("enemy_footman");
        var blade = Candidate("sword_fay_hatti");
        var wall = Candidate("env_balustrade");
        Check("import", character != null && blade != null && wall != null);
        if (character == null || blade == null || wall == null) yield break;
        ReviewMesh(character, 19966, null, 4);
        ReviewMesh(blade, 3700, 8000, 6);
        ReviewMesh(wall, 1616, 6000, 2);
        var skins = character.prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        Check("character/skin", skins.Length > 0 && skins.All(r => r.bones.Length > 0 && r.bones.All(t => t != null)));
        Check("character/binding", character.entry != null && character.entry.retarget.Count >= 15 &&
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Melee.prefab") != null);
        var weapon = AssetDatabase.LoadAssetAtPath<WeaponSO>("Assets/_Project/ScriptableObjects/Weapons/Generated/Weapon_Gen_sword_fay_hatti.asset");
        var mount = DevAssetCatalog.Models.FirstOrDefault(m => m.weapon != null && m.weapon.weaponId == "sword_fay_hatti" &&
            m.weaponCatalog.Find(weapon, out bool fallback) == m.weapon && !fallback && m.weapon.animationKey == "fayhatti");
        Check("weapon/binding", weapon != null && weapon.weaponId == "w_fay_hatti" && mount != null &&
            mount.prefab.GetComponentInChildren<WeaponVisual>(true) != null, weapon?.weaponId);
        ReviewSound();

        Camera camera = IsoStage.ActiveCamera;
        Check("game/camera", camera != null && !camera.orthographic && AstralGameplayLook.IsOpen);
        if (camera != null)
        {
            // Aynı oyun karesini önce boş, sonra üç görsel kopyayla çiz.
            var root = new GameObject("AS-05");
            var origin = Player().transform.position;
            origin.z = Iso3DSettings.DepthForY(origin.y);
            root.transform.SetPositionAndRotation(origin, Iso3DSettings.Tilt);
            GameObject Place(DevAssetCatalog.ModelItem item, Vector3 at)
            {
                var model = Object.Instantiate(item.prefab, root.transform, false);
                model.transform.localPosition = at;
                Iso3DLayer.ApplyRecursively(model);
                return model;
            }
            var soldier = Place(character, new Vector3(-3, 0, -2));
            soldier.transform.localRotation = Quaternion.Euler(0, 155, 0);
            // Gövde maskesi çizmelerin altını keser. Taban zırha, tepe miğfere aittir.
            float feet = float.PositiveInfinity, top = float.NegativeInfinity;
            var baked = new Mesh();
            foreach (var skin in soldier.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var module = character.entry?.modules.Find(m => m.name == skin.name);
                skin.enabled = module == null || module.Visible(TempoBladeForm.Human, 0);
                if (!skin.enabled || skin.name == "Foot_Axe" || skin.name == "Foot_Shield") continue;
                skin.BakeMesh(baked);
                foreach (var v in baked.vertices)
                {
                    float y = soldier.transform.InverseTransformPoint(skin.transform.TransformPoint(v)).y;
                    feet = Mathf.Min(feet, y);
                    top = Mathf.Max(top, y);
                }
            }
            Object.Destroy(baked);
            Check("character/scale", Mathf.Abs(feet) < .08f && top > 1.5f && top < 2.1f, $"taban {feet:F3}, tepe {top:F3}");
            var rail = Place(wall, new Vector3(0, 0, -4));
            var sword = Place(blade, new Vector3(3, .4f, -2));
            var grip = FrameOf(sword, "Grip");
            var tip = FrameOf(sword, "BladeTip");
            var edge = FrameOf(sword, "EdgeRef");
            var visual = sword.AddComponent<WeaponVisual>();
            visual.AutoFill();
            float reach = grip != null && tip != null ? Vector3.Distance(grip.position, tip.position) : 0;
            Check("weapon/frames", reach > 1 && reach < 1.02f && edge != null && visual.bladeBase != null &&
                visual.bladeTip == tip && Vector3.Distance(grip.position, sword.transform.position) < .002f, reach);
            if (reach > 0)
                sword.transform.rotation = Quaternion.FromToRotation(tip.position - grip.position, root.transform.TransformDirection(new Vector3(.6f, 1, 0))) * sword.transform.rotation;
            // Yalnız inceleme örneğinde, fiziğe katılmayan sınır kutuları.
            foreach (var obj in new[] { rail, sword })
            {
                var mesh = obj.GetComponentInChildren<MeshFilter>();
                var box = mesh.gameObject.AddComponent<BoxCollider>();
                box.enabled = false;
                box.center = mesh.sharedMesh.bounds.center;
                box.size = mesh.sharedMesh.bounds.size;
                Check(obj.name + "/bounds", box.size.x > 0 && box.size.y > 0 && box.size.z > 0 && !box.enabled);
            }
            var rb = rail.GetComponentInChildren<Renderer>().bounds;
            Check("environment/grid", Mathf.Abs(rb.size.x - 4) < .03f &&
                Mathf.Abs(rail.transform.InverseTransformPoint(rb.center).y - .535f) < .04f, rb.size.ToString());
            yield return null;
            root.SetActive(false);
            ReviewShot(camera, "oyun-once");
            root.SetActive(true);
            ReviewShot(camera, "oyun-aday");
            Object.Destroy(root);
        }
        SceneManager.LoadScene("Hub");
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 20);
        yield return Seconds(1);
        Check("lab/session", DevSession.EnterTest(DevProfileKind.GercekKopya, out string why), why);
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 15);
        yield return Seconds(1);
        Check("lab/enter", DevAssetLab.Enter(out why), why);
        yield return Seconds(.6);
        var stage = DevAssetLab.Stage;
        if (stage == null) yield break;
        DevModeRoot.Instance.SetOpen(false);
        stage.GameView();
        foreach (var item in new[] { wall, blade, character })
        {
            bool shown = stage.ShowModel(item, out why);
            Check("lab/" + item.name, shown, why);
            if (!shown) continue;
            stage.ModelYaw = item == wall ? 15 : item == blade ? 185 : 202;
            stage.OrthoSize = item == wall ? 1.55f : item == blade ? .79f : 1.5f;
            stage.TargetHeight = item == wall ? .55f : item == blade ? .35f : .9f;
            if (item == blade)
            {
                Vector3 axis = FrameOf(stage.Model, "BladeTip").position - FrameOf(stage.Model, "Grip").position;
                var parent = stage.Model.transform.parent;
                stage.Model.transform.localRotation = Quaternion.FromToRotation(parent.InverseTransformDirection(axis), new Vector3(.6f, 1, 0)) * stage.Model.transform.localRotation;
            }
            yield return Seconds(.15);
            ReviewShot(stage.Cam, item.prefab.name);
        }
        var animator = stage.ModelAnimator;
        bool human = animator != null && animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman;
        Check("character/humanoid", human);
        var swing = DevAssetCatalog.Clips.FirstOrDefault(c => c.heroSet && c.attack != null &&
            c.attack.attackId == "fayhatti" && c.attack.motion == AttackMotion.SlashLeftToRight && c.clip.isHumanMotion);
        Check("anim/clip", swing != null, swing?.Label);
        if (swing != null && human)
        {
            var timing = DevContactTiming.Hero(swing.attack, weapon, 0, DevContactTiming.DefaultSweep, true);
            DevContactTiming.Frames(ref timing, swing.clip.frameRate);
            Check("anim/contact", timing.visualFrame > 0 && timing.visualFrame == timing.mechanicalFrame && timing.ok && Mathf.Abs(timing.deviation) <= .04f,
                $"görsel {timing.visual:F4} s / mekanik {timing.mechanical:F4} s / kare {timing.visualFrame}");
            Check("anim/play", stage.Clip.Play(animator, swing.clip, out why), why);
            stage.Clip.Paused = true;
            stage.Clip.Loop = false;
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var start = hand.position;
            stage.Clip.SetNormalized(swing.attack.impactNormalized);
            Check("anim/retarget", Vector3.Distance(start, hand.position) > .01f && !animator.applyRootMotion &&
                !swing.clip.isLooping && swing.clip.events.Length == 0,
                $"{swing.clip.frameRate} fps / {swing.clip.events.Length} olay / el {Vector3.Distance(start, hand.position):F3} m");
            foreach (Renderer r in stage.Renderers)
                if (r.name == "Foot_Axe" || r.name == "Foot_Shield") r.enabled = false;
            if (mount != null) Check("weapon/socket", stage.AttachWeapon(mount, out why), why);
            stage.ModelYaw = 200;
            stage.OrthoSize = 1.8f;
            yield return Seconds(.1);
            ReviewShot(stage.Cam, "temas");
        }
        var vfx = AssetDatabase.LoadAssetAtPath<AstralVfxProfileSO>("Assets/_Project/AstralSlice/Settings/VfxProfiles/AstralVfx_fay_hatti.asset");
        Check("vfx/profile", vfx != null && vfx.weaponId == "sword_fay_hatti" && Mathf.Approximately(vfx.trail.life, .28f) &&
            vfx.trail.colorA.maxColorComponent > 0 && vfx.trail.intensity <= 2 && vfx.Get(AstralVfxEvent.Hit).shards == 6);
        string fired = DevLabEffects.All.First(x => x.id == "feel.death").fire(Vector2.zero, stage.Follow, .3f);
        Check("vfx/lab", fired.Length > 0, fired);
        yield return Seconds(.08);
        ReviewShot(stage.Cam, "vfx");
        Check("senaryoBitti", true);
    }
}
