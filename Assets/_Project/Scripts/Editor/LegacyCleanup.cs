using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sahnelerde ve prefab'larda kalan eski (2D donemi / gecici arayuz) nesnelerini temizler.
/// Kod tarafi zaten bu nesnelere bakmiyor; bu menu serilestirilmis kalintilari siler:
/// - MainMenu: guncel menu duzeni sahneye islenir (TempoMenuStyler.BakeInEditor), eski arka plan ve ayar paneli silinir.
/// - Hub / Gameplay: eski PausePanel, SettingsPanel ve TempoSlider nesneleri silinir.
/// - Hub: 3D modeli olan yapilarin (portal, demirci, dukkan) eski 2D sprite'lari kaldirilir; oyun alani HubPlayArea'ya yazilir.
/// - Prefab'lar: Enemy_* altindaki eski "Hitbox" cocugu, Door.prefab'daki "DoorSprite", eksik script bilesenleri;
///   3D modeli olan karakterlerin (Player, dusmanlar) eski govde/silah sprite'lari ve eski sprite Animator'lari.
/// - Varliklar: artik hicbir seyin kullanmadigi eski sprite animasyonlari ve 2D karakter paketleri (kullanim kontrol edilir).
/// Onay ister ve neyi kaydedecegini soyler; acik sahnedeki kaydedilmemis degisiklikleri once sorar.
/// Tekrar calistirilabilir (ikinci calistirmada yapacak is bulamaz). Geri donus: git.
/// </summary>
public static class LegacyCleanup
{
    private const string MainMenuScene = "Assets/_Project/Scenes/MainMenu.unity";
    private const string HubScene = "Assets/_Project/Scenes/Hub.unity";
    private const string GameplayScene = "Assets/_Project/Scenes/Gameplay.unity";
    private const string PrefabFolder = "Assets/_Project/Prefabs";
    private const string OldSettingsPrefab = "Assets/_Project/Prefabs/UI/SettingsPanel.prefab";

    private static readonly string[] OldUiNames = { "PausePanel", "SettingsPanel", "TempoSlider" };

    [MenuItem("TempoBlade/Temizlik/Eski Sahne ve Prefab Kalintilarini Temizle")]
    private static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Temizlik", "Once Play modundan cik.", "Tamam");
            return;
        }

        if (!EditorUtility.DisplayDialog("Eski kalintilari temizle",
                "Su degisiklikler yapilip KAYDEDILECEK:\n\n" +
                "- MainMenu sahnesi: guncel menu duzeni sahneye islenir; eski arka plan, fazla basliklar ve eski ayar paneli silinir.\n" +
                "- Hub ve Gameplay sahneleri: eski PausePanel, SettingsPanel, TempoSlider silinir.\n" +
                "- Hub: 3D modeli olan yapilarin eski 2D sprite'lari kaldirilir; oyun alani 'HubPlayArea' nesnesine yazilir.\n" +
                $"- {PrefabFolder}: dusmanlardaki eski 'Hitbox', kapidaki 'DoorSprite', eksik script bilesenleri silinir;\n" +
                "  3D modeli olan karakterlerin eski govde/silah sprite'lari ve eski sprite Animator'lari kaldirilir.\n" +
                "- Kullanilmayan eski SettingsPanel.prefab ile artik kullanilmayan eski sprite animasyonlari ve 2D karakter paketleri silinir.\n\n" +
                "Acik sahnede kaydedilmemis degisiklik varsa once sorulur. Geri donus icin git kullanilir.\n\nDevam edilsin mi?",
                "Evet, temizle", "Vazgec"))
            return;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string originalScene = SceneManager.GetActiveScene().path;
        var report = new List<string>();

        try
        {
            CleanScene(MainMenuScene, report, scene =>
            {
                int n = 0;
                foreach (var styler in FindInScene<TempoMenuStyler>(scene))
                {
                    if (styler.mode != TempoMenuStyler.Mode.MainMenu) continue;
                    styler.BakeInEditor();
                    EditorUtility.SetDirty(styler);
                    n++;
                }
                if (n > 0) report.Add($"MainMenu: menu duzeni sahneye islendi ({n} tuval)");
                return n;
            });
            CleanScene(HubScene, report, scene => BakeHubPlayArea(scene, report) + RemoveHiddenStructureSprites(scene, report));
            CleanScene(GameplayScene, report, _ => 0);
            CleanPrefabs(report);

            // Eski ayar paneli prefab'i: artik hicbir sahne kullanmiyorsa sil.
            if (AssetDatabase.LoadAssetAtPath<GameObject>(OldSettingsPrefab) != null)
            {
                bool used = new[] { MainMenuScene, HubScene, GameplayScene }
                    .Any(s => AssetDatabase.GetDependencies(s, true).Contains(OldSettingsPrefab));
                if (!used && AssetDatabase.DeleteAsset(OldSettingsPrefab)) report.Add("SettingsPanel.prefab silindi");
            }

            DeleteUnusedLegacyAssets(report);
        }
        finally
        {
            if (!string.IsNullOrEmpty(originalScene) && System.IO.File.Exists(originalScene))
                EditorSceneManager.OpenScene(originalScene, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
        }

        string text = report.Count == 0 ? "Temizlenecek kalinti bulunamadi." : string.Join("\n", report.Select(r => "- " + r));
        Debug.Log("LegacyCleanup:\n" + text);
        EditorUtility.DisplayDialog("Temizlik bitti", text, "Tamam");
    }

    private static void CleanScene(string path, List<string> report, System.Func<Scene, int> extra)
    {
        if (!System.IO.File.Exists(path)) return;
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        string label = System.IO.Path.GetFileNameWithoutExtension(path);
        int changes = 0;

        // Eski arayuz nesneleri (yalnizca bir tuvalin altindakiler).
        foreach (var go in AllObjects(scene).Where(g => g != null && OldUiNames.Contains(g.name) && g.GetComponentInParent<Canvas>(true) != null).ToList())
        {
            if (go == null) continue; // ustu silinmis olabilir
            var target = PrefabUtility.IsPartOfPrefabInstance(go) ? PrefabUtility.GetOutermostPrefabInstanceRoot(go) : go;
            if (target == null) continue;
            report.Add($"{label}: '{target.name}' silindi");
            Object.DestroyImmediate(target);
            changes++;
        }

        changes += extra(scene);

        int missing = 0;
        foreach (var go in AllObjects(scene))
            if (go != null) missing += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
        if (missing > 0) { report.Add($"{label}: {missing} eksik script bileseni silindi"); changes += missing; }

        if (changes > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    /// <summary>Hub oyun alani: yapilarin sprite sinirlarindan hesaplanan alan kalici veriye yazilir (sprite'lar silinmeden once).</summary>
    private static int BakeHubPlayArea(Scene scene, List<string> report)
    {
        if (FindInScene<HubPlayArea>(scene).Any()) return 0;
        if (!HubRuntimeWallBuilder.TryCollectRendererBounds(out Bounds bounds))
        {
            report.Add("Hub: oyun alani hesaplanamadi (renderer yok); HubPlayArea eklenmedi, sprite'lara dokunulmadi");
            return 0;
        }

        var go = new GameObject("HubPlayArea");
        SceneManager.MoveGameObjectToScene(go, scene);
        var area = go.AddComponent<HubPlayArea>();
        area.center = bounds.center;
        area.size = bounds.size;
        report.Add($"Hub: HubPlayArea eklendi (merkez {area.center}, boyut {area.size})");
        return 1;
    }

    /// <summary>3D modeli olan (Visual3D) ve karakter olmayan nesnelerin eski sprite'larini kaldirir.</summary>
    private static int RemoveHiddenStructureSprites(Scene scene, List<string> report)
    {
        if (!FindInScene<HubPlayArea>(scene).Any()) return 0; // alan yazilamadiysa duvarlar hala sprite'lara muhtac
        int removed = 0;
        foreach (var visual in FindInScene<Iso3DVisual>(scene))
        {
            if (!visual.hide2DSprites) continue;
            Transform owner = visual.gameplayTarget != null ? visual.gameplayTarget : visual.transform.parent;
            if (owner == null || owner.GetComponent<EnemyBase>() != null || owner.GetComponent<PlayerCombat>() != null) continue;
            int n = 0;
            foreach (var sr in owner.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr.transform.IsChildOf(visual.transform)) continue;
                Object.DestroyImmediate(sr);
                n++;
            }
            visual.hide2DSprites = false;
            EditorUtility.SetDirty(visual);
            if (n > 0) { report.Add($"Hub: '{owner.name}' eski sprite'i kaldirildi"); removed += n; }
        }
        return removed;
    }

    private static void CleanPrefabs(List<string> report)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var root = PrefabUtility.LoadPrefabContents(path);
            int changes = 0;
            try
            {
                string file = System.IO.Path.GetFileNameWithoutExtension(path);

                // Dusman: eski tetik kutusu (AttackHitbox). Artik kod yok; BoxCollider2D'li "Hitbox" cocugu da gereksiz.
                if (root.GetComponent<EnemyBase>() != null)
                {
                    foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => t != null && t != root.transform && t.name == "Hitbox").ToList())
                    {
                        if (t == null || t.childCount > 0) continue;
                        Object.DestroyImmediate(t.gameObject);
                        report.Add($"{file}.prefab: eski 'Hitbox' silindi");
                        changes++;
                    }
                }

                // Odul kapisi: 3D model varken kapali duran eski kapi sprite'i.
                if (root.GetComponent<RewardDoor>() != null && root.GetComponentInChildren<Iso3DVisual>(true) != null)
                {
                    var doorSprite = root.transform.Find("DoorSprite");
                    if (doorSprite != null && doorSprite.childCount == 0)
                    {
                        Object.DestroyImmediate(doorSprite.gameObject);
                        report.Add($"{file}.prefab: eski 'DoorSprite' silindi");
                        changes++;
                    }
                }

                int missing = 0;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    missing += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                if (missing > 0) { report.Add($"{file}.prefab: {missing} eksik script bileseni silindi"); changes += missing; }

                int stripped = StripCharacterSprites(root);
                if (stripped > 0) { report.Add($"{file}.prefab: {stripped} eski govde/silah sprite'i ve sprite Animator'u kaldirildi"); changes += stripped; }

                if (changes > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    private static readonly string[] BodySpriteNames = { "Visual", "Visuals", "VisualRoot", "Body", "Agis_0", "WeaponSprite", "WeaponVisual" };

    /// <summary>
    /// 3D modeli olan karakter prefab'inda (Player, dusman) eski 2D govde/silah sprite'larini ve onlari suren eski
    /// Animator'lari kaldirir. Zemin golgesi (GroundShadow) ve 3D model (Visual3D) korunur. Bos kalan nesneler silinir.
    /// </summary>
    private static int StripCharacterSprites(GameObject root)
    {
        if (root.GetComponent<EnemyBase>() == null && root.GetComponent<PlayerCombat>() == null) return 0;
        var visual = root.GetComponentInChildren<Iso3DVisual>(true);
        if (visual == null) return 0; // 3D modeli olmayan (ornegin egitim kuklasi) nesneye dokunma

        int removed = 0;
        var candidates = new List<GameObject> { root };
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t == null || t == root.transform || t.IsChildOf(visual.transform)) continue;
            if (BodySpriteNames.Contains(t.name)) candidates.Add(t.gameObject);
        }

        foreach (var go in candidates)
        {
            if (go == null) continue;
            var animator = go.GetComponent<Animator>();
            if (animator != null) { Object.DestroyImmediate(animator, true); removed++; }
            var sprite = go.GetComponent<SpriteRenderer>();
            if (sprite != null) { Object.DestroyImmediate(sprite, true); removed++; }
        }

        // Bos kalan gorsel nesneleri sil (yalnizca Transform'u kalan ve cocugu olmayanlar; icten disa).
        bool again = true;
        while (again)
        {
            again = false;
            foreach (var go in candidates)
            {
                if (go == null || go == root) continue;
                if (go.transform.childCount == 0 && go.GetComponents<Component>().Length == 1)
                {
                    Object.DestroyImmediate(go, true);
                    removed++;
                    again = true;
                }
            }
        }

        if (visual.hide2DSprites) { visual.hide2DSprites = false; removed++; }
        return removed;
    }

    private static readonly string[] LegacyAssetPaths =
    {
        "Assets/_Project/Art/Animations/Directional",
        "Assets/_Project/Art/Animations/EnemyAssassin",
        "Assets/_Project/Art/Animations/EnemyBoss",
        "Assets/_Project/Art/Animations/EnemyDuelist",
        "Assets/_Project/Art/Animations/DirectionalAnimation_README.md",
        "Assets/_Project/ScriptableObjects/Animations/Player_DirectionalAnimationSet.asset",
        "Assets/_Project/ScriptableObjects/Animations/EnemyMelee_DirectionalAnimationSet.asset",
        "Assets/_Project/ScriptableObjects/Animations/EnemyCaster_DirectionalAnimationSet.asset",
        "Assets/_Project/Prefabs/Effects/GhostTrail.prefab",
        "Assets/_Project/FlashMetarial.mat",
        "Assets/_Project/Art/Assets/Hormelz_Knight",
        "Assets/_Project/Art/Assets/MeleeCharacter",
        "Assets/_Project/Art/Assets/GirlSample",
        "Assets/_Project/Art/Assets/Knight_player_1.4",
        "Assets/_Project/Art/Assets/Flying Demon 2D Pixel Art",
        "Assets/_Project/Art/Assets/Agis",
        "Assets/_Project/Art/Assets/Roguelike Dungeon - Asset Bundle",
    };

    /// <summary>
    /// Eski sprite animasyonlari ve 2D karakter paketleri: silinecek kumenin DISINDAKI hicbir varlik (sahne, prefab,
    /// ScriptableObject, malzeme, controller) kullanmiyorsa silinir; kullanan varsa dokunulmaz ve kim kullaniyor yazilir.
    /// </summary>
    private static void DeleteUnusedLegacyAssets(List<string> report)
    {
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var targets = LegacyAssetPaths.Where(p => AssetDatabase.IsValidFolder(p) || System.IO.File.Exists(p)).ToList();
        if (targets.Count == 0) return;
        bool Inside(string path) => targets.Any(t => path == t || path.StartsWith(t + "/"));

        // Kumenin disindaki butun "kullanici" varliklarin bagimliliklari.
        var users = new Dictionary<string, string>(); // kullanilan yol -> kullanan
        var roots = AssetDatabase.FindAssets("t:Scene t:Prefab t:ScriptableObject t:Material t:AnimatorController", new[] { "Assets" })
            .Select(AssetDatabase.GUIDToAssetPath).Where(p => !Inside(p)).Distinct().ToList();
        for (int i = 0; i < roots.Count; i++)
        {
            if (i % 40 == 0) EditorUtility.DisplayProgressBar("Temizlik", "Eski varliklarin kullanimi kontrol ediliyor", (float)i / roots.Count);
            foreach (var dep in AssetDatabase.GetDependencies(roots[i], true))
                if (dep != roots[i] && Inside(dep) && !users.ContainsKey(dep)) users[dep] = roots[i];
        }
        EditorUtility.ClearProgressBar();

        foreach (var target in targets)
        {
            var hit = users.FirstOrDefault(kv => kv.Key == target || kv.Key.StartsWith(target + "/"));
            if (hit.Key != null)
            {
                report.Add($"SILINMEDI {target}: hala kullaniliyor ({System.IO.Path.GetFileName(hit.Key)} <- {hit.Value})");
                continue;
            }
            if (AssetDatabase.DeleteAsset(target)) report.Add($"silindi: {target}");
        }

        // Bos kalan klasor
        const string animSoFolder = "Assets/_Project/ScriptableObjects/Animations";
        if (AssetDatabase.IsValidFolder(animSoFolder) && AssetDatabase.FindAssets("", new[] { animSoFolder }).Length == 0)
            AssetDatabase.DeleteAsset(animSoFolder);
    }

    // ───────────────────────── emekli skill tree bilesenleri (F5b) ─────────────────────────

    /// <summary>Prefab'larda kalan emekli eski perk denetcileri (Player.prefab).</summary>
    private static readonly System.Type[] RetiredPrefabComponents =
    {
        typeof(DashPerkController), typeof(ParryPerkController), typeof(CadencePerkController), typeof(OverdrivePerkController),
    };

    /// <summary>Sahnelerde kalan emekli eski skill tree bilesenleri (Hub / Gameplay).</summary>
    private static readonly System.Type[] RetiredSceneComponents =
    {
        typeof(SkillTreePanelUI), typeof(AxisProgressionManager), typeof(EncounterAffinityManager), typeof(EncounterBreakdownUI),
        typeof(DashPerkController), typeof(ParryPerkController), typeof(CadencePerkController), typeof(OverdrivePerkController),
    };

    /// <summary>
    /// Emekli skill tree bilesenlerini (eski perk denetcileri, eski panel, eski yonetici) prefab ve sahnelerden kaldirir.
    /// Kod bu bilesenlere artik bakmiyor; kabuk siniflar yalniz "eksik script" olusmasin diye duruyor. Bilesenden baska
    /// hicbir sey tasimayan (cocuksuz, tek bilesenli) nesne de silinir. Onay ister, kaydedecegi sahneleri soyler,
    /// tekrar calistirilabilir. Bundan sonra kabuk dosyalar silinebilir. Geri donus: git.
    /// </summary>
    [MenuItem("TempoBlade/Temizlik/Emekli Skill Tree Bilesenlerini Kaldir")]
    private static void RemoveRetiredSkillTreeComponents()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Temizlik", "Once Play modundan cik.", "Tamam");
            return;
        }

        if (!EditorUtility.DisplayDialog("Emekli skill tree bilesenleri",
                "Su degisiklikler yapilip KAYDEDILECEK:\n\n" +
                $"- {PrefabFolder}: DashPerkController, ParryPerkController, CadencePerkController, OverdrivePerkController bilesenleri silinir.\n" +
                "- Hub ve Gameplay sahneleri: SkillTreePanelUI, AxisProgressionManager, EncounterAffinityManager, EncounterBreakdownUI " +
                "(ve varsa eski perk denetcileri) silinir; yalniz bu bileseni tasiyan bos nesneler de silinir.\n\n" +
                "Yeni skill tree (SkillTreeManager) calisma aninda kendini kurar; sahne/prefab bileseni gerekmez.\n" +
                "Acik sahnede kaydedilmemis degisiklik varsa once sorulur. Geri donus icin git kullanilir.\n\nDevam edilsin mi?",
                "Evet, kaldir", "Vazgec"))
            return;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string originalScene = SceneManager.GetActiveScene().path;
        var report = new List<string>();

        try
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    int n = RemoveComponents(root, RetiredPrefabComponents, false);
                    if (n > 0)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        report.Add($"{System.IO.Path.GetFileName(path)}: {n} emekli bilesen silindi");
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            foreach (var scenePath in new[] { HubScene, GameplayScene })
            {
                if (!System.IO.File.Exists(scenePath)) continue;
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                int n = 0;
                foreach (var go in scene.GetRootGameObjects())
                    n += RemoveComponents(go, RetiredSceneComponents, true);
                if (n > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    report.Add($"{System.IO.Path.GetFileNameWithoutExtension(scenePath)}: {n} emekli bilesen/nesne silindi");
                }
            }
        }
        finally
        {
            if (!string.IsNullOrEmpty(originalScene) && System.IO.File.Exists(originalScene))
                EditorSceneManager.OpenScene(originalScene, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
        }

        string text = report.Count == 0 ? "Kaldirilacak emekli bilesen bulunamadi." : string.Join("\n", report.Select(r => "- " + r));
        Debug.Log("LegacyCleanup (skill tree):\n" + text);
        EditorUtility.DisplayDialog("Temizlik bitti", text, "Tamam");
    }

    /// <summary>
    /// root altindaki verilen turden bilesenleri siler. Prefab ornegi icindeki bilesene dokunulmaz (prefab'in kendisi
    /// temizlenir). removeEmptyOwners: bilesen silinince yalniz Transform kalan, cocuksuz nesne de silinir.
    /// </summary>
    private static int RemoveComponents(GameObject root, System.Type[] types, bool removeEmptyOwners)
    {
        int removed = 0;
        var owners = new List<GameObject>();
        foreach (var type in types)
        {
            foreach (var c in root.GetComponentsInChildren(type, true))
            {
                if (c == null) continue;
                if (PrefabUtility.IsPartOfPrefabInstance(c) && !PrefabUtility.IsAddedComponentOverride(c)) continue;
                owners.Add(c.gameObject);
                Object.DestroyImmediate(c, true);
                removed++;
            }
        }

        if (!removeEmptyOwners) return removed;
        foreach (var go in owners.Distinct())
        {
            if (go == null) continue;
            if (go.transform.childCount == 0 && go.GetComponents<Component>().Length == 1
                && !PrefabUtility.IsPartOfPrefabInstance(go))
            {
                Object.DestroyImmediate(go, true);
                removed++;
            }
        }
        return removed;
    }

    private static IEnumerable<GameObject> AllObjects(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != null) yield return t.gameObject;
    }

    private static IEnumerable<T> FindInScene<T>(Scene scene) where T : Component
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var c in root.GetComponentsInChildren<T>(true))
                yield return c;
    }
}

/// <summary>
/// Editorde (Play disinda) acik sahnenin oyundaki guncel gorunume yakin durmasini saglar:
/// - Islenmis ana menu: calisma aninda uretilen font ve sprite'lar (sahneye kaydedilemez) yeniden uygulanir.
/// - 2.5D yapilar: Iso3DVisual nesneleri izometrik egimle gosterilir (oyunda LateUpdate ayni donusu verir).
/// Sahneyi kirli isaretlemez; hata olursa tek satir uyari yazar ve sahneye dokunmaz.
/// Kapatmak icin: TempoBlade/Temizlik/Editorde Guncel Gorunumu Goster.
/// </summary>
[InitializeOnLoad]
public static class EditorScenePreview
{
    private const string PrefKey = "TempoBlade.EditorScenePreview";
    private const string MenuPath = "TempoBlade/Temizlik/Editorde Guncel Gorunumu Goster";

    static EditorScenePreview()
    {
        EditorSceneManager.sceneOpened += (scene, mode) => Schedule();
        EditorApplication.playModeStateChanged += state => { if (state == PlayModeStateChange.EnteredEditMode) Schedule(); };
        Schedule();
    }

    private static bool Enabled => EditorPrefs.GetBool(PrefKey, true);

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        EditorPrefs.SetBool(PrefKey, !Enabled);
        if (Enabled) Schedule();
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }

    private static void Schedule() => EditorApplication.delayCall += Apply;

    private static void Apply()
    {
        if (!Enabled || EditorApplication.isPlayingOrWillChangePlaymode) return;
        try
        {
            foreach (var styler in Object.FindObjectsByType<TempoMenuStyler>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                // Yalnizca duzeni sahneye islenmis menuler (islenmemis sahnede kurulum yapma: sahneyi degistirir).
                if (styler.mode == TempoMenuStyler.Mode.MainMenu && styler.transform.Find("TempoMainColumn") != null)
                    styler.RefreshEditorPreview();
            }

            foreach (var visual in Object.FindObjectsByType<Iso3DVisual>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (PrefabStageUtility.GetCurrentPrefabStage() != null) break;
                visual.transform.rotation = Iso3DSettings.Tilt;
            }
            SceneView.RepaintAll();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("EditorScenePreview: onizleme uygulanamadi (" + e.Message + "). Menuden kapatilabilir: " + MenuPath);
        }
    }
}
