using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

/// <summary>
/// Quality Inspector V2 (Unity tarafi; yalniz okur, rapor yazar):
///   isolated.py run --method AstralInspector.RunBatch --expect-result
///
/// Kahraman klipleri gercek Hero.fbx avatari uzerinde, gercek soket ve V2 silah prefab'iyla ORNEKLENIR; uretici
/// manifestindeki olcumlere guvenilmez (manifest yalniz retarget farkini gostermek icin yanina yazilir).
/// Olculen: darbe karesinde BladeTip erisimi ve etkin evredeki suprulen azimut x mekanik erisim/yay, klip darbe ani x
/// mekanik darbe ani (gereken oynatma hizi), kosu adim hizi x hareket hizi, eksik doku/shader, ucgen ve malzeme sayisi.
/// OLCULMEZ: dusman vurusunda gorsel temas x gercek isabet ani (calisma zamaninda olculmeli).
/// Duzeyler: error = teknik bozukluk; warn = gorsel/mekanik uyumsuzluk (sanat ya da tasarim karari).
/// </summary>
public static class AstralInspector
{
    private const string Root = "Assets/_Project/AstralSlice";
    public const string ReportPath = "Docs/AssetStudio/raporlar/astral-inspector.json";
    private const string HeroModel = "Assets/_Project/Art/Models/Hero/Hero.fbx";
    private const string PlayerPrefab = "Assets/_Project/Prefabs/Player.prefab";
    private const float ReachWarning = 0.40f;
    private const float SweepRatioWarning = 0.5f;

    private static readonly List<object> checks = new List<object>();

    private static void Add(string id, string name, bool ok, string level, object value, object limit, string note = "") =>
        checks.Add(new Dictionary<string, object>
        {
            ["id"] = id, ["name"] = name, ["ok"] = ok, ["level"] = level, ["value"] = value, ["limit"] = limit, ["note"] = note
        });

    public static void RunBatch()
    {
        checks.Clear();
        bool crashed = false;
        try
        {
            InspectWeaponsAndClips();
            InspectRuns();
            InspectMaterials();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            crashed = true;
            Add("inspector", "istisna", false, "error", e.GetType().Name + ": " + e.Message, null);
        }
        var rows = checks.Cast<Dictionary<string, object>>().ToList();
        int errors = rows.Count(r => !(bool)r["ok"] && (string)r["level"] == "error");
        int warnings = rows.Count(r => !(bool)r["ok"] && (string)r["level"] == "warn");
        bool ok = !crashed && errors == 0 && rows.Count > 0;
        var report = new Dictionary<string, object>
        {
            ["schema"] = "tb.inspect/1", ["kind"] = "astral-unity", ["generatedAt"] = DateTime.Now.ToString("s"),
            ["ok"] = ok, ["errors"] = errors, ["warnings"] = warnings, ["checks"] = checks,
            ["notMeasured"] = new List<object>
            {
                "dusman vurusunda gorsel silah temasi x gercek isabet ani",
                "kosuda gercek ayak kaymasi (burada yalniz adim hizi orani var)"
            }
        };
        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, AssetStudioShowcase.ToJson(report, 0));
        AssetStudioCapture.Result(AssetStudioShowcase.ToJson(new Dictionary<string, object>
        {
            ["step"] = "astral-inspect", ["ok"] = ok, ["checks"] = rows.Count, ["errors"] = errors, ["warnings"] = warnings,
            ["report"] = ReportPath
        }, -1));
        if (!ok) EditorApplication.Exit(3);
    }

    // ------------------------------------------------------------------ silah + klip

    private static void InspectWeaponsAndClips()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<WeaponVisualCatalogSO>(Root + "/Data/SliceWeaponCatalog.asset");
        var library = AssetDatabase.LoadAssetAtPath<CombatAnimationLibrarySO>(Root + "/Animations/AstralCombatAnimationLibrary.asset");
        var hero = AssetDatabase.LoadAssetAtPath<GameObject>(HeroModel);
        if (catalog == null || library == null || hero == null || !catalog.socketsMeasured)
        {
            Add("silah", "girdiler", false, "error",
                $"katalog {catalog != null}, kutuphane {library != null}, kahraman {hero != null}, soket {catalog != null && catalog.socketsMeasured}", true);
            return;
        }

        Scene preview = EditorSceneManager.NewPreviewScene();
        try
        {
            string[] weaponFolders = new[] { AssetStudioBridge.WeaponSOFolder, AssetStudioBridge.WeaponSOFolderV2 }
                .Where(AssetDatabase.IsValidFolder).ToArray();
            foreach (string guid in AssetDatabase.FindAssets("t:WeaponSO", weaponFolders))
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponSO>(AssetDatabase.GUIDToAssetPath(guid));
                WeaponVisualCatalogSO.Entry entry = weapon != null ? catalog.Find(weapon) : null;
                if (entry == null || entry.mainPrefab == null)
                {
                    Add(weapon != null ? weapon.name : guid, "gorsel", false, "error", "dilim katalogunda girisi yok", "var");
                    continue;
                }
                bool v2 = AssetDatabase.GetAssetPath(entry.mainPrefab).StartsWith(Root, StringComparison.Ordinal);
                Add(weapon.name, "gorselKaynagi", true, "info", v2 ? "V2" : "V1 (V2 silahi yok)", "V2");
                InspectCombo(weapon, entry, library, catalog, hero, preview);
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    /// <summary>
    /// Oyunun kombo cozumu (PlayerCombat.GetComboSteps): bos listede tur varsayilani. Hareketi belirtilmemis adimlar
    /// BeginActionFacing'deki gibi cozulur (Dash vurusu saplama, digerleri sirayla sag-sol; kombo bastan basliyor sayilir).
    /// </summary>
    public static List<(ComboStepData step, AttackMotion motion)> ResolveCombo(WeaponSO weapon)
    {
        ComboStepData[] steps = weapon.comboSteps != null && weapon.comboSteps.Length > 0
            ? weapon.comboSteps : WeaponComboDefaults.For(WeaponArchetypeDefaults.ResolveWeaponType(weapon));
        var result = new List<(ComboStepData, AttackMotion)>();
        bool alternate = false;
        foreach (ComboStepData step in steps)
        {
            AttackMotion motion = step.motion;
            if (motion == AttackMotion.Auto && step.type == ComboStepType.DashStrike) motion = AttackMotion.Thrust;
            result.Add((step, AttackMotionUtility.Resolve(motion, false, ref alternate)));
        }
        return result;
    }

    private static void InspectCombo(WeaponSO weapon, WeaponVisualCatalogSO.Entry visual, CombatAnimationLibrarySO library,
        WeaponVisualCatalogSO catalog, GameObject hero, Scene preview)
    {
        CombatAnimationSetSO set = library.HeroSet(weapon.weaponType);
        List<(ComboStepData step, AttackMotion motion)> combo = ResolveCombo(weapon);
        if (set == null || combo.Count == 0)
        {
            Add(weapon.name, "kombo", false, "error", "set ya da kombo adimi yok", "var");
            return;
        }
        // Yukseltmesiz (+0), yeminsiz cozulmus degerler: oyunun okudugu kaynak.
        WeaponResolvedStats stats = WeaponUpgradeResolver.Resolve(weapon, 0, string.Empty);
        float arc = stats.arcDegrees;
        for (int step = 0; step < combo.Count; step++)
        {
            ComboStepData data = combo[step].step;
            AttackMotion motion = combo[step].motion;
            string id = weapon.name + " #" + step + " " + motion;
            AttackAnimationEntry clip = set.FindAttack(motion, visual.animationKey, step, 0);
            if (clip == null)
            {
                Add(id, "klip", false, "error", "klip yok", "var");
                continue;
            }
            string clipPath = AssetDatabase.GetAssetPath(clip.clip);
            Add(id, "klipKaynagi", true, "info", Path.GetFileName(clipPath) + (clipPath.Contains("/AstralV2/") ? " (V2)" : " (ortak)"), "bilgi");

            // PlayerCombat.BeginAttackAction: adim hazirligi x silah carpani + darbe gecikmesi (Dash vurusunda gecikme yok).
            float mechanicalImpact = Mathf.Max(0f, data.windupTime * stats.windupMultiplier)
                                     + (data.type == ComboStepType.DashStrike ? 0f : stats.impactLead);
            float neededSpeed = clip.clip.length * clip.impactNormalized / Mathf.Max(0.01f, mechanicalImpact);
            Add(id, "darbeHizi", neededSpeed >= 0.75f && neededSpeed <= 8f, "warn", neededSpeed, "0.75 - 8",
                $"klip darbesi {clip.clip.length * clip.impactNormalized:F3} sn, mekanik {mechanicalImpact:F3} sn; surucu hizi bu araliga kirpar");

            Track track = Sample(hero, visual.mainPrefab, catalog, clip, preview);
            if (!track.ok)
            {
                Add(id, "ornekleme", false, "error", track.note, "sonlu bicak izi");
                continue;
            }
            float mechanicalReach = stats.attackOffset + stats.range + data.rangeBonus;
            Add(id, "erisim", Mathf.Abs(track.reach - mechanicalReach) <= ReachWarning, "warn", track.reach, mechanicalReach,
                $"darbe karesinde kokten BladeTip'e yatay uzaklik (m); fark {track.reach - mechanicalReach:+0.00;-0.00} m. Mekanik yetkilidir");
            bool vertical = motion == AttackMotion.Overhead || motion == AttackMotion.Slam || motion == AttackMotion.Rising;
            bool thrust = motion == AttackMotion.Thrust || motion == AttackMotion.Lunge;
            if (!vertical && !thrust)
                Add(id, "yay", track.sweep >= arc * SweepRatioWarning && track.sweep <= arc * 1.6f, "warn", track.sweep, arc,
                    "darbeden once 0,10 sn ile sonra 0,12 sn arasinda suprulen azimut (derece), klip normal hizinda");
        }
    }

    private struct Track
    {
        public bool ok;
        public string note;
        public float reach, sweep;
    }

    /// <summary>Klibi gercek avatarda oynatir ve BladeTip'i model uzayinda izler (Y yukari).</summary>
    private static Track Sample(GameObject hero, GameObject weaponPrefab, WeaponVisualCatalogSO catalog, AttackAnimationEntry entry, Scene preview)
    {
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(hero, preview);
        PlayableGraph graph = default;
        try
        {
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Animator animator = instance.GetComponent<Animator>();
            if (animator == null || !animator.isHuman) return new Track { note = "Hero.fbx Humanoid degil" };
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand == null) return new Track { note = "sag el yok" };
            var weapon = (GameObject)PrefabUtility.InstantiatePrefab(weaponPrefab, hand);
            weapon.transform.localPosition = catalog.rightLocalPosition;
            weapon.transform.localRotation = catalog.rightLocalRotation;
            var visual = weapon.GetComponent<WeaponVisual>();
            if (visual == null || visual.bladeTip == null) return new Track { note = "BladeTip yok" };

            graph = PlayableGraph.Create("AstralInspector");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            AnimationClipPlayable clip = AnimationClipPlayable.Create(graph, entry.clip);
            clip.SetApplyFootIK(false);
            AnimationPlayableOutput.Create(graph, "out", animator).SetSourcePlayable(clip);
            graph.Play();

            float length = entry.clip.length;
            float impact = length * entry.impactNormalized;
            Vector3 first = Tip(graph, clip, 0f, visual), atImpact = Tip(graph, clip, impact, visual);
            if (float.IsNaN(atImpact.x) || float.IsNaN(first.x)) return new Track { note = "NaN" };
            // Klip pozu hic uygulanmadiysa ornekleme gecersizdir: bicak klip boyunca kimildamali.
            float travel = 0f;
            Vector3 previous = first;
            for (int i = 1; i <= 20; i++)
            {
                Vector3 p = Tip(graph, clip, length * i / 20f, visual);
                travel += Vector3.Distance(p, previous);
                previous = p;
            }
            if (travel < 0.3f) return new Track { note = $"bicak klipte hareket etmiyor ({travel:F3} m)" };

            float sweep = 0f, last = Azimuth(Tip(graph, clip, Mathf.Max(0f, impact - 0.10f), visual));
            float end = Mathf.Min(length, impact + 0.12f);
            for (float t = Mathf.Max(0f, impact - 0.10f); t <= end; t += 1f / 120f)
            {
                float azimuth = Azimuth(Tip(graph, clip, t, visual));
                sweep += Mathf.Abs(Mathf.DeltaAngle(last, azimuth));
                last = azimuth;
            }
            return new Track { ok = true, reach = new Vector2(atImpact.x, atImpact.z).magnitude, sweep = sweep };
        }
        finally
        {
            if (graph.IsValid()) graph.Destroy();
            UnityEngine.Object.DestroyImmediate(instance);
        }
    }

    private static Vector3 Tip(PlayableGraph graph, AnimationClipPlayable clip, float time, WeaponVisual visual)
    {
        clip.SetTime(time);
        clip.SetTime(time); // ikinci yazim onceki zamani da esitler: kok hareketi birikmez
        graph.Evaluate(0f);
        return visual.bladeTip.position;
    }

    private static float Azimuth(Vector3 p) => Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg;

    // ------------------------------------------------------------------ kosu

    private static void InspectRuns()
    {
        var library = AssetDatabase.LoadAssetAtPath<CombatAnimationLibrarySO>(Root + "/Animations/AstralCombatAnimationLibrary.asset");
        var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        PlayerController controller = player != null ? player.GetComponent<PlayerController>() : null;
        if (library == null || controller == null)
        {
            Add("kosu", "girdiler", false, "error", "kutuphane ya da oyuncu yok", true);
            return;
        }
        foreach (WeaponAnimationBinding binding in library.heroSets)
        {
            if (binding.set == null || binding.set.stances == null) continue;
            foreach (StanceAnimationEntry run in binding.set.stances.Where(s => s != null && s.kind == StanceKind.Run))
                Ratio("Hero " + binding.weaponType + " " + run.weaponKey, controller.moveSpeed, run.strideSpeed);
        }
    }

    private static void Ratio(string id, float speed, float stride)
    {
        float ratio = stride > 0f ? speed / stride : 0f;
        Add(id.Trim(), "kosuOrani", ratio >= 0.7f && ratio <= 1.5f, "warn", ratio, "0.7 - 1.5",
            $"temel hareket hizi {speed:F2} / klip adim hizi {stride:F2} m/sn (Tempo ve perk carpanlari haric)");
    }

    // ------------------------------------------------------------------ malzeme, doku, ucgen

    private static void InspectMaterials()
    {
        foreach (string path in AssetDatabase.FindAssets("t:Material", new[] { Root }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal))
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool shader = material != null && material.shader != null && material.shader.name != "Hidden/InternalErrorShader"
                          && !ShaderUtil.ShaderHasError(material.shader);
            if (!shader) Add(path, "shader", false, "error", material != null && material.shader != null ? material.shader.name : "yok", "gecerli");
        }
        foreach (string prefabPath in AssetDatabase.FindAssets("t:Prefab", new[] { Root + "/Prefabs" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal))
            Mesh(prefabPath, AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));
        var characters = AssetDatabase.LoadAssetAtPath<CharacterVisualCatalogSO>(AstralCharBridge.CatalogPath);
        if (characters != null)
            foreach (CharacterVisualCatalogSO.Entry entry in characters.entries) Mesh("karakter " + entry.id, entry.model);
    }

    private static void Mesh(string id, GameObject prefab)
    {
        if (prefab == null) return;
        long triangles = 0;
        var materials = new HashSet<Material>();
        int missing = 0, renderers = 0;
        foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            renderers++;
            Mesh mesh = r is SkinnedMeshRenderer skinned ? skinned.sharedMesh : r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
            if (mesh == null) missing++;
            else
                for (int i = 0; i < mesh.subMeshCount; i++) triangles += mesh.GetIndexCount(i) / 3;
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null) missing++;
                else materials.Add(m);
            }
        }
        if (renderers == 0) return;
        Add(id, "eksikAgYaDaMalzeme", missing == 0, "error", missing, 0);
        Add(id, "boyut", true, "info", $"{triangles} ucgen, {materials.Count} malzeme, {renderers} renderer", "bilgi (butce: Art Bible 12.1)");
    }
}
