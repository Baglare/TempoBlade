using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// CH-08. Yalnızca -tbGameplayLook -tbCharacters. StartBatch'in ürün ve kayıt koruması geçerlidir.
public static partial class AstralGameplayPlaytest
{
    private const string CharacterShots = "Docs/AssetStudio/onizleme/characters/";

    private static void CharacterCapture(Camera camera, string id, string view)
    {
        var image = AssetStudioCapture.CaptureCamera(camera, 1280, 720, CharacterShots + id + "/" + view + ".png", 0);
        Check(id + "/" + view, image.ok && image.lumaStdDev > .004f, image.error ?? image.method);
    }

    private static void CharacterAppearance(GameObject instance, string id, bool elite)
    {
        var eclipse = id.EndsWith("_t4", StringComparison.Ordinal)
            ? AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/AstralSlice/Settings/M_AstralEclipse.mat") : null;
        foreach (var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            skin.updateWhenOffscreen = true;
            if (skin.name == "Elite_Halo") skin.enabled = elite;
            if (eclipse != null && !skin.name.StartsWith("T4_", StringComparison.Ordinal))
                skin.sharedMaterials = skin.sharedMaterials.Select(_ => eclipse).ToArray();
        }
    }

    private static AnimationClip CharacterClip(DevAssetCatalog.CharacterReview.CharacterTech data)
    {
        string path;
        if (data.@base.StartsWith("npc_", StringComparison.Ordinal))
        {
            return DevAssetCatalog.Clips.Find(c => c.set == "ch_" + data.@base && c.role == "Konuşma")?.clip;
        }
        else
        {
            string key = data.enemyType;
            if (key == null || key == "" || key == "Dummy") return null;
            if (key.StartsWith("YerTutucu_", StringComparison.Ordinal) || key == "OrsParcasi") key = "Boss";
            path = "Assets/_Project/Art/Animations/AstralV2/Enemy/Enemy_" + key + "_Idle.fbx";
        }
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal));
    }

    private static IEnumerator CharacterScenario()
    {
        report["schema"] = "tb.character-review/1";
        var items = DevAssetCatalog.Models.Where(m => m.source != null &&
            m.source.StartsWith("Assets/StudioReview/ch_", StringComparison.Ordinal) &&
            m.source.StartsWith(ReviewPath(m.prefab.name), StringComparison.Ordinal)).OrderBy(m => m.source).ToArray();
        var args = Environment.GetCommandLineArgs();
        int count = Array.IndexOf(args, "-tbCount");
        Check("CH/count", count >= 0 && items.Length == int.Parse(args[count + 1]) &&
            items.Select(x => x.prefab.name).Distinct().Count() == items.Length, items.Length);
        var camera = IsoStage.ActiveCamera;
        Check("CH/camera", camera != null && !camera.orthographic && AstralGameplayLook.IsOpen);
        if (camera == null || items.Length == 0) yield break;
        Directory.CreateDirectory(CharacterShots);
        foreach (var item in items)
        {
            string id = item.prefab.name;
            var record = DevAssetCatalog.CharacterReview.From(item.source);
            Check(id + "/record", record != null);
            if (record == null) continue;
            var tech = record.technical;
            ReviewMesh(item, tech.tris, tech.maxTris, tech.maxMaterials);
            var skins = item.prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (tech.@base.StartsWith("boss_", StringComparison.Ordinal) || tech.@base == "enemy_anvil")
            {
                var maps = skins.SelectMany(s => s.sharedMaterials).Distinct().Where(m => m != null)
                    .SelectMany(m => m.GetTexturePropertyNames().Select(m.GetTexture))
                    .Where(t => t != null && AssetDatabase.Contains(t)).Distinct().ToArray();
                int largest = maps.Select(t => Mathf.Max(t.width, t.height)).DefaultIfEmpty().Max();
                Check(id + "/atlas", largest > 0 && largest <= 1024 &&
                    maps.All(t => AssetDatabase.GetAssetPath(t).StartsWith(ReviewPath(id), StringComparison.Ordinal)), largest);
            }
            if (id == "ch_npc_elyra")
                report["elyraMeshes"] = skins.ToDictionary(s => s.name, s => Enumerable.Range(0, s.sharedMesh.subMeshCount)
                    .Sum(i => (int)s.sharedMesh.GetIndexCount(i) / 3));
            Check(id + "/skin", skins.Length != 0 && skins.All(s => s.bones.Length != 0 &&
                s.bones.All(b => b != null) && s.bones.Length == s.sharedMesh.bindposes.Length));
            Check(id + "/source", AssetDatabase.LoadAssetAtPath<GameObject>(tech.prefab) != null &&
                item.entry != null && Mathf.Abs(item.entry.unityScale - tech.scale) < .0001f, tech.prefab);
            var root = new GameObject("CH");
            var at = Player().transform.position;
            at.z = Iso3DSettings.DepthForY(at.y);
            root.transform.SetPositionAndRotation(at, Iso3DSettings.Tilt);
            var instance = Object.Instantiate(item.prefab, root.transform, false);
            instance.transform.localPosition = new Vector3(-3, 0, -2);
            instance.transform.localRotation = Quaternion.Euler(0, 155, 0);
            instance.transform.localScale *= tech.scale;
            Iso3DLayer.ApplyRecursively(instance);
            CharacterAppearance(instance, id, tech.elite);
            string prior = "Assets/_Project/Art/Generated/Characters/" + tech.@base + "/" + tech.@base + ".fbx";
            if (tech.enemyType != "Dummy")
            {
                var old = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(prior), root.transform, false);
                old.transform.localPosition = new Vector3(3, 0, -2);
                old.transform.localRotation = instance.transform.localRotation;
                old.transform.localScale *= tech.scale;
                Iso3DLayer.ApplyRecursively(old);
                var src = DevAssetCatalog.Models.Find(v => v.source == "CharacterVisualCatalog" && v.entry.id == tech.@base);
                var form = id.Contains("human") ? TempoBladeForm.Human :
                    id.Contains("demon") || id.StartsWith("ch_i26_") ? (TempoBladeForm)2 : (TempoBladeForm)0;
                foreach (var s in old.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mod = src?.entry.modules.Find(x => x.name == s.name);
                    s.enabled = s.name == "Elite_Halo" ? tech.elite : mod == null || mod.Visible(form, 0);
                    s.updateWhenOffscreen = true;
                }
            }
            Directory.CreateDirectory(CharacterShots + id);
            yield return null;
            CharacterCapture(camera, id, "game");
            root.SetActive(false);
            Object.Destroy(root);
        }

        SceneManager.LoadScene("Hub");
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 20);
        yield return Seconds(.75);
        Check("CH/test", DevSession.EnterTest(DevProfileKind.GercekKopya, out string why), why);
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 15);
        yield return Seconds(.75);
        Check("CH/lab", DevAssetLab.Enter(out why), why);
        yield return Seconds(.65);
        var stage = DevAssetLab.Stage;
        if (stage == null) yield break;
        DevModeRoot.Instance.SetOpen(false);
        stage.GameView();
        var mount = DevAssetCatalog.Models.Find(m => m.weapon != null && m.weapon.weaponId == "sword_fay_hatti");
        var swing = DevAssetCatalog.Clips.Find(c => c.heroSet && c.attack != null && c.attack.attackId == "fayhatti"
            && c.attack.motion == AttackMotion.SlashLeftToRight && c.clip.isHumanMotion);
        Check("CH/clip", swing != null && mount != null);
        foreach (var item in items)
        {
            string id = item.prefab.name;
            var tech = DevAssetCatalog.CharacterReview.From(item.source)?.technical;
            if (tech == null) continue;
            bool shown = stage.ShowModel(item, out why);
            Check(id + "/show", shown, why);
            if (!shown) continue;
            CharacterAppearance(stage.Model, id, tech.elite);
            var anim = stage.ModelAnimator;
            bool human = anim != null && anim.avatar != null && anim.avatar.isValid && anim.isHuman;
            Check(id + "/avatar", human);
            if (!human || swing == null) continue;
            var hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            var left = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            var pelvis = anim.GetBoneTransform(HumanBodyBones.Hips);
            bool sockets = hand && left && head && pelvis && anim.GetBoneTransform(HumanBodyBones.Chest);
            Check(id + "/sockets", sockets);
            if (!sockets) continue;
            var modelClip = CharacterClip(tech);
            bool borrowed = item.kind == DevAssetCatalog.ModelKind.Kahraman || tech.enemyType == "Dummy";
            var first = borrowed ? swing.clip : modelClip;
            bool ready = first != null && stage.Clip.Play(anim, first, out why);
            Check(id + "/clip", ready, first == null ? "?" : first.name);
            if (item.kind == DevAssetCatalog.ModelKind.Npc)
                Check(id + "/generic", ready && !anim.isHuman && !first.isHumanMotion, anim.name);
            if (ready)
            {
                stage.Clip.Paused = true;
                stage.Clip.SetNormalized(.05f);
                Vector3 rh = hand.position, lh = left.position, h = head.position;
                stage.Clip.SetNormalized(.47f);
                float delta = Mathf.Max(Vector3.Distance(hand.position, rh), Vector3.Distance(left.position, lh),
                    Vector3.Distance(head.position, h));
                Check(id + "/motion", delta > .0001f && delta < 5 && !anim.applyRootMotion, delta);
            }
            if (item.kind == DevAssetCatalog.ModelKind.Kahraman)
                Check(id + "/equipment", stage.AttachWeapon(mount, out why), why);
            stage.ModelYaw = 205;
            stage.OrthoSize = 1.64f * tech.scale;
            stage.TargetHeight = 1.02f * tech.scale;
            stage.Pitch = 12;
            yield return null;
            CharacterCapture(stage.Cam, id, "lab");
            // Aynı Humanoid hareketiyle her ikilide el ve skin örneklenir.
            if (!stage.Clip.Play(anim, swing.clip, out why))
            {
                Check(id + "/retarget", false, why);
                continue;
            }
            stage.Clip.Paused = true;
            stage.Clip.SetNormalized(0);
            var start = hand.position;
            stage.Clip.SetNormalized(swing.attack.impactNormalized);
            var skin = stage.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.name == "Body");
            var mesh = new Mesh();
            if (skin != null) skin.BakeMesh(mesh);
            float move = Vector3.Distance(hand.position,start);
            Check(id + "/retarget", move > .01f && move < 4 && mesh.vertexCount > 0 &&
                mesh.bounds.size.sqrMagnitude > 0 && mesh.bounds.size.sqrMagnitude < 100 && !anim.applyRootMotion, move);
            Object.Destroy(mesh);
        }
        Check("senaryoBitti", true);
    }
}
