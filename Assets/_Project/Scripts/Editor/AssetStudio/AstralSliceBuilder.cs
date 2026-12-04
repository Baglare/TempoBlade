using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Astral Fracture diliminin sahnesini, odalarini ve oda prefab'ini kurar. Tekrarlanabilir: var olan asset'ler yerinde
/// guncellenir, GUID'ler korunur. Gameplay.unity yalniz OKUNUR (kopyasi dilim sahnesi olur); EditorBuildSettings,
/// ProjectSettings ve korunan prefab'lar degismez.
///   isolated.py run --method AstralSliceBuilder.BuildBatch --expect-result
/// </summary>
[InitializeOnLoad]
public static class AstralSliceBuilder
{
    private const string Root = "Assets/_Project/AstralSlice";
    private const string SourceScene = "Assets/_Project/Scenes/Gameplay.unity";
    private const string RoomPrefabPath = Root + "/Prefabs/SliceRoom.prefab";
    private const string EnemyFolder = "Assets/_Project/ScriptableObjects/Enemies/Normal/";
    private const string WeaponFolder = "Assets/_Project/ScriptableObjects/Weapons/Generated/Weapon_Gen_";
    private const string ArenaKitPath = "Assets/_Project/Art/Models/Arena/ArenaKit.fbx";
    private const string StartSceneBefore = "AstralSlice.StartSceneBefore";
    private const string StartSceneOverridden = "AstralSlice.StartSceneOverridden";

    /// <summary>Yerlesim (environment ajani uretir). Yoksa oda engelsiz 32x18 dikdortgendir.</summary>
    public const string LayoutPath = "Assets/_Project/Art/Generated/Environment/astral_gothic/astral_slice.layout.json";
    private const float SpawnClearance = 1.2f;

    private static readonly Vector2[] SpawnPoints =
    {
        new Vector2(-9f, 2.5f), new Vector2(0f, 6f), new Vector2(5f, 6f), new Vector2(-12f, -4f),
        new Vector2(12f, -4f), new Vector2(-4f, 6f), new Vector2(13f, 0.5f)
    };

    /// <summary>
    /// Dilimde oyuncunun baslangici (yalniz SliceRoom; dogus noktalari, engeller ve normal odalar degismez). Kule ve dogu
    /// korkulugu kadraja girer. Referans karedeki yer (yaklasik 12, 1,5) kullanilmadi: bir dusman dogusuna 1,4 m uzakti.
    /// Burada en yakin dogus 4,7 m, kule 2,6 m, dis duvar 7,0 m; eski baslangicta (0, -3) en yakin dogus 9,0 m idi.
    /// </summary>
    public static readonly Vector2 PlayerStart = new Vector2(8.5f, 2f);

    public static readonly Vector2 ArenaSize = new Vector2(32f, 18f);
    private const float WallThickness = 1f;

    /// <summary>
    /// Dilim panelindeki silahlar. Asama 8 paket 3'un bes silahi yalniz V2'dedir: WeaponSO'lari dilim koprusu uretir
    /// (WeaponDatabase'e eklenmez; oyunda elde edilebilirlik kullanici karari).
    /// </summary>
    private static readonly string[] WeaponIds =
    {
        "sword_fay_hatti", "sword_kirik_akor", "greatsword_dikilitas", "dualblades_ikiz_kiymik",
        "spear_onden_giden", "katana_son_cinlama", "scythe_kalan_iplik", "warhammer_coken_yildiz", "dualswords_birbirini_arayan",
        "demonhand_dogum_pencesi"
    };

    // ------------------------------------------------------------------ Play baslangic sahnesi

    static AstralSliceBuilder()
    {
        EditorSceneManager.activeSceneChangedInEditMode += (_, next) => UpdateStartScene(next);
        // StartSceneBootstrap de delayCall kullanir; onun ayarindan sonra calismak icin iki kez ertelenir.
        EditorApplication.delayCall += () => EditorApplication.delayCall += () => UpdateStartScene(SceneManager.GetActiveScene());
    }

    /// <summary>
    /// Proje Play'i hep MainMenu'den baslatir. Dilim sahnesi acikken Play dilimden baslar; baska sahneye gecince onceki
    /// deger geri gelir. Yalniz editor oturumu durumudur, hicbir dosyaya yazilmaz.
    /// </summary>
    private static void UpdateStartScene(Scene scene)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (scene.path == SliceRoot.ScenePath)
        {
            if (!SessionState.GetBool(StartSceneOverridden, false))
            {
                SceneAsset before = EditorSceneManager.playModeStartScene;
                SessionState.SetString(StartSceneBefore, before != null ? AssetDatabase.GetAssetPath(before) : "");
                SessionState.SetBool(StartSceneOverridden, true);
            }
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SliceRoot.ScenePath);
        }
        else if (SessionState.GetBool(StartSceneOverridden, false))
        {
            string before = SessionState.GetString(StartSceneBefore, "");
            EditorSceneManager.playModeStartScene =
                string.IsNullOrEmpty(before) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(before);
            SessionState.SetBool(StartSceneOverridden, false);
        }
    }

    // ------------------------------------------------------------------ menuler

    [MenuItem("TempoBlade/Astral Slice/Sahneyi Ac")]
    private static void OpenMenu() => OpenScene();

    [MenuItem("TempoBlade/Astral Slice/Ac ve Oyna")]
    private static void OpenAndPlayMenu()
    {
        if (OpenScene()) EditorApplication.EnterPlaymode();
    }

    [MenuItem("TempoBlade/Astral Slice/Sahneyi Ac", true)]
    [MenuItem("TempoBlade/Astral Slice/Ac ve Oyna", true)]
    private static bool OpenMenuValidate() => !EditorApplication.isPlayingOrWillChangePlaymode;

    public static bool OpenScene()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SliceRoot.ScenePath) == null)
        {
            EditorUtility.DisplayDialog("Astral Slice", "Dilim sahnesi bulunamadı:\n" + SliceRoot.ScenePath, "Tamam");
            return false;
        }
        // Kaydedilmemis degisiklik varsa kullaniciya sorar; vazgecerse hicbir sey acilmaz.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
        Scene scene = EditorSceneManager.OpenScene(SliceRoot.ScenePath, OpenSceneMode.Single);
        UpdateStartScene(scene);
        return true;
    }

    // ------------------------------------------------------------------ kurulum

    /// <summary>Yalniz batch (izole kopya). Hatada cikis kodu 3.</summary>
    public static void BuildBatch()
    {
        if (!Application.isBatchMode)
        {
            Debug.LogError("AstralSliceBuilder.BuildBatch yalniz batchmode'da calisir.");
            return;
        }
        var errors = new List<string>();
        try
        {
            Build(errors);
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            errors.Add(e.GetType().Name + ": " + e.Message);
        }
        string joined = string.Join(" | ", errors).Replace("\\", "/").Replace("\"", "'");
        AssetStudioCapture.Result("{\"step\":\"slice-build\",\"ok\":" + (errors.Count == 0 ? "true" : "false") +
                                  ",\"scene\":\"" + SliceRoot.ScenePath + "\",\"summary\":" + SummaryJson() + ",\"errors\":\"" + joined + "\"}");
        if (errors.Count > 0) EditorApplication.Exit(3);
    }

    private static AstralEnvBridge.Summary environmentSummary;
    private static bool rigAttached;
    private static readonly List<object> characterReport = new List<object>();
    private static readonly List<object> weaponReport = new List<object>();
    private static readonly Dictionary<string, object> animationReport = new Dictionary<string, object>();

    private static string SummaryJson()
    {
        AstralEnvBridge.Summary s = environmentSummary;
        var map = new Dictionary<string, object> { ["rig"] = rigAttached, ["environment"] = s != null, ["characters"] = characterReport, ["weapons"] = weaponReport, ["animations"] = animationReport };
        if (s != null)
        {
            map["modules"] = s.modules;
            map["materials"] = s.materials;
            map["instances"] = s.instances;
            map["lights"] = s.lights;
            map["fogCards"] = s.fogCards;
            map["particles"] = s.particles;
            map["movers"] = s.movers;
            map["pulses"] = s.pulses;
            map["inlayHasChannelUv"] = s.inlayHasChannelUv;
            map["inlayValidity"] = s.inlayValidity;
            map["foreground"] = s.foregroundLeft != null && s.foregroundRight != null;
            map["warnings"] = s.warnings.ConvertAll(w => (object)w);
        }
        return AssetStudioShowcase.ToJson(map, -1);
    }

    private static void Build(List<string> errors)
    {
        EnsureFolder(Root + "/Scenes");
        EnsureFolder(Root + "/Prefabs");
        EnsureFolder(Root + "/Data");

        EnemySO melee = Enemy("Enemy_Melee", errors);
        EnemySO duelist = Enemy("Enemy_Duelist", errors);
        EnemySO warden = Enemy("Enemy_Warden", errors);
        EnemySO assassin = Enemy("Enemy_Assassin", errors);
        var kit = AssetDatabase.LoadAssetAtPath<GameObject>(ArenaKitPath);
        if (kit == null) errors.Add("arena kiti yok: " + ArenaKitPath);
        if (errors.Count > 0) return;

        // Hatali karakter kataloga girmez (dilim eski modelle calisir) ama uretim basarili sayilmaz.
        characterReport.Clear();
        CharacterVisualCatalogSO characters = AstralCharBridge.Build(errors, characterReport);
        weaponReport.Clear();
        WeaponVisualCatalogSO weaponVisuals = AssetStudioBridge.BuildSliceWeapons(Root, errors, weaponReport);
        animationReport.Clear();
        var v2Clips = new List<AnimationClip>();
        CombatAnimationLibrarySO animations = AstralAnimBridge.Build(Root, errors, animationReport, v2Clips);
        if (weaponVisuals != null)
        {
            // V2 klipleri de soket tutusuna gore cozuludur: eski kilic gorunurken oynamamali (BlocksClip).
            foreach (AnimationClip clip in v2Clips)
                if (!weaponVisuals.studioClips.Contains(clip)) weaponVisuals.studioClips.Add(clip);
            EditorUtility.SetDirty(weaponVisuals);
        }
        // Silahlar gorsel koprusunden SONRA yuklenir: yalniz V2'de olan silahin WeaponSO'sunu o kopru uretir.
        var weapons = new List<WeaponSO>();
        foreach (string id in WeaponIds)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponSO>(AssetStudioBridge.WeaponSOFolderV2 + "/Weapon_Gen_" + id + ".asset")
                         ?? AssetDatabase.LoadAssetAtPath<WeaponSO>(WeaponFolder + id + ".asset");
            if (weapon == null) errors.Add("silah yok: " + id);
            else weapons.Add(weapon);
        }
        if (errors.Count > 0) return;

        GameObject room = BuildRoomPrefab(errors);
        if (errors.Count > 0) return;
        environmentSummary = new AstralEnvBridge.Summary();
        GameObject environmentPrefab = File.Exists(LayoutPath) ? AstralEnvBridge.Build(LayoutPath, errors, environmentSummary) : null;
        if (errors.Count > 0) return;
        RoomSO training = Room("SliceWave_1_Egitim", "Eğitim", room, RoomDensityKind.Technical, (melee, 1));
        RoomSO mixed = Room("SliceWave_2_Karisik", "Karışık", room, RoomDensityKind.Mixed,
            (melee, 3), (duelist, 1), (warden, 1), (assassin, 1));
        RoomSO crowd = Room("SliceWave_3_Kalabalik", "Kalabalık", room, RoomDensityKind.Crowd,
            (melee, 7), (duelist, 2), (warden, 2), (assassin, 3));
        AssetDatabase.SaveAssets();

        Scene scene = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
        // Kopya olarak kaydet: kaynak sahne ne degisir ne de kaydedilir. Var olan dilim sahnesinin GUID'i korunur.
        if (!EditorSceneManager.SaveScene(scene, SliceRoot.ScenePath, true))
        {
            errors.Add("dilim sahnesi kopyalanamadi");
            return;
        }
        AssetDatabase.ImportAsset(SliceRoot.ScenePath);
        scene = EditorSceneManager.OpenScene(SliceRoot.ScenePath, OpenSceneMode.Single);

        // Ana akisa (Hub, menu) ve PlayerPrefs'e acilan kapilar dilimde yoktur; olumu SliceRoot yonetir.
        foreach (GameOverManager c in Object.FindObjectsByType<GameOverManager>(FindObjectsInactive.Include)) Object.DestroyImmediate(c);
        foreach (PauseManager c in Object.FindObjectsByType<PauseManager>(FindObjectsInactive.Include)) Object.DestroyImmediate(c);

        RunManager run = Object.FindAnyObjectByType<RunManager>(FindObjectsInactive.Include);
        RoomManager rooms = Object.FindAnyObjectByType<RoomManager>(FindObjectsInactive.Include);
        SaveManager save = Object.FindAnyObjectByType<SaveManager>(FindObjectsInactive.Include);
        PlayerSpawnPoint spawn = Object.FindAnyObjectByType<PlayerSpawnPoint>(FindObjectsInactive.Include);
        if (run == null || rooms == null || save == null || spawn == null || spawn.playerPrefab == null)
        {
            errors.Add("Gameplay sahnesinde RunManager, RoomManager, SaveManager ya da PlayerSpawnPoint eksik");
            return;
        }
        // Son oda nobetcidir: oynanmaz, yalniz RunManager.IsRunComplete'in dilimde true olmasini onler.
        run.roomSequence = new List<RoomSO> { training, mixed, crowd, training };
        rooms.currentRoomData = training;
        rooms.forceMiniBossEncounterForDebug = false;

        var rootGo = new GameObject("AstralSliceRoot");
        SliceRoot root = rootGo.AddComponent<SliceRoot>();
        root.phases = new[] { training, mixed, crowd };
        root.weapons = weapons.ToArray();
        root.characters = characters;
        root.weaponVisuals = weaponVisuals;
        root.animations = animations;
        root.groundArea = LoadGroundArea();
        root.variantKeeps = BuildVariantKeeps(errors);
        root.walkable = LoadWalkable();
        root.telegraphs = rootGo.AddComponent<SliceTelegraphs>();
        root.telegraphs.shader = LoadSliceShader("SliceTelegraph", errors);
        root.clashSpacing = rootGo.AddComponent<SliceClashSpacing>();
        root.groundMask = rootGo.AddComponent<SliceGroundMask>();
        root.groundMask.shader = LoadSliceShader("SliceGroundMask", errors);
        root.groundMask.outline = root.walkable;
        rootGo.AddComponent<SlicePanel>();

        // Yeni cevre gelene kadar gorunur arena; sonra "eski gorunum" karsilastirmasinda kullanilir.
        var arenaGo = new GameObject("LegacyArena");
        Iso3DArena arena = arenaGo.AddComponent<Iso3DArena>();
        arena.kit = kit;
        arena.size = ArenaSize;
        arena.style = Iso3DArena.Style.Combat;
        root.legacyArena = arenaGo;
        if (environmentPrefab != null)
        {
            arenaGo.SetActive(false); // Iso3DArena Start'i hic calismaz: eski isiklar ve zikzak catlaklar olusmaz
            root.environment = (GameObject)PrefabUtility.InstantiatePrefab(environmentPrefab, scene);
            // Durus sahneye YAZILIR: oyuncu build'i statik aglari sahnedeki duruslarinda birlestirir ve sonradan donen koku
            // izlemez. Yalniz Awake'te donseydi (eski hal) duvarlar oyuncuda egilmeden kalip kamerayi kapatirdi.
            AstralEnvironment.ApplyPose(root.environment.transform);
        }

        // On plan siluetleri kameraya baglanir (render-vfx bileseni); sahne yerlesiminde ve collider'larda yeri yoktur.
        if (environmentSummary != null && environmentSummary.foregroundLeft != null && environmentSummary.foregroundRight != null)
        {
            var foreground = new GameObject("AstralForeground").AddComponent<AstralForeground>();
            foreground.leftPrefab = environmentSummary.foregroundLeft;
            foreground.rightPrefab = environmentSummary.foregroundRight;
            foreground.distance = 6f;
            foreground.fadeOut = 7f;
            foreground.fadeIn = 1.8f;
            foreground.margin = 0.025f;
        }

        // Goruntu kapsami, tempo surucusu ve efekt yonetmeni (render-vfx uretir). Yoksa dilim ortak URP ile calisir.
        var rig = AssetDatabase.LoadAssetAtPath<GameObject>(VfxSetup.RigPath);
        rigAttached = rig != null && PrefabUtility.InstantiatePrefab(rig, scene) != null;

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) errors.Add("dilim sahnesi kaydedilemedi");
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            if (s.path == SliceRoot.ScenePath) errors.Add("dilim sahnesi build listesinde olmamali");
    }

    private static EnemySO Enemy(string assetName, List<string> errors)
    {
        var so = AssetDatabase.LoadAssetAtPath<EnemySO>(EnemyFolder + assetName + ".asset");
        if (so == null || so.prefab == null) errors.Add("dusman yok ya da prefab'i bos: " + assetName);
        return so;
    }

    private static GameObject BuildRoomPrefab(List<string> errors)
    {
        var go = new GameObject("SliceRoom");
        try
        {
            var layout = go.AddComponent<RoomLayout>();
            float w = ArenaSize.x, h = ArenaSize.y, t = WallThickness;
            Wall(go.transform, "TopWall", new Vector2(0f, (h + t) * 0.5f), new Vector2(w + 2f * t, t));
            Wall(go.transform, "BottomWall", new Vector2(0f, -(h + t) * 0.5f), new Vector2(w + 2f * t, t));
            Wall(go.transform, "LeftWall", new Vector2(-(w + t) * 0.5f, 0f), new Vector2(t, h));
            Wall(go.transform, "RightWall", new Vector2((w + t) * 0.5f, 0f), new Vector2(t, h));

            layout.playerStartPoint = Point(go.transform, "PlayerStart", PlayerStart);
            List<Vector2[]> blockers = LoadBlockers(errors);
            for (int i = 0; i < blockers.Count; i++)
            {
                var blocker = new GameObject("Blocker_" + (i + 1));
                blocker.transform.SetParent(go.transform, false);
                blocker.layer = EnvironmentLayer;
                blocker.AddComponent<PolygonCollider2D>().SetPath(0, blockers[i]);
            }
            var points = new List<Transform>();
            foreach (Vector2 p in SpawnPoints)
            {
                foreach (Vector2[] polygon in blockers)
                    if (DistanceToPolygon(p, polygon) < SpawnClearance) errors.Add("dogum noktasi engele cok yakin: " + p);
                points.Add(Point(go.transform, "EnemySpawn_" + (points.Count + 1), p));
            }
            layout.enemySpawnPoints = points.ToArray();
            layout.rewardDoors = new RewardDoor[0];
            return PrefabUtility.SaveAsPrefabAsset(go, RoomPrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    /// <summary>SimpleArena ile ayni carpisma katmani.</summary>
    private static int EnvironmentLayer => Mathf.Max(0, LayerMask.NameToLayer("Environment"));

    /// <summary>
    /// arena.blockers -> oynanis duzlemindeki cokgenler. Sahne uzayindaki z derinligi, oyun y = z * sin(35) olur;
    /// bu yuzden dairesel engel oynanis duzleminde elipstir.
    /// </summary>
    private static List<Vector2[]> LoadBlockers(List<string> errors)
    {
        var result = new List<Vector2[]>();
        if (!File.Exists(LayoutPath)) return result;
        var root = AssetStudioBridge.Json.Parse(File.ReadAllText(LayoutPath)) as Dictionary<string, object>;
        if (root == null || !root.TryGetValue("arena", out object arenaValue) || !(arenaValue is Dictionary<string, object> arena))
        {
            errors.Add("layout okunamadi: " + LayoutPath);
            return result;
        }
        if (!Mathf.Approximately(Number(arena, "width"), ArenaSize.x) || !Mathf.Approximately(Number(arena, "height"), ArenaSize.y))
            errors.Add("layout arena boyutu 32x18 degil");
        if (!arena.TryGetValue("blockers", out object listValue) || !(listValue is List<object> list)) return result;

        foreach (object item in list)
        {
            var blocker = item as Dictionary<string, object>;
            string shape = blocker != null && blocker.TryGetValue("shape", out object shapeValue) ? shapeValue as string : null;
            if (shape == "polygon" && blocker.TryGetValue("points", out object pointsValue) && pointsValue is List<object> raw && raw.Count >= 3)
            {
                var polygon = new Vector2[raw.Count];
                for (int i = 0; i < raw.Count; i++) polygon[i] = ToGameplay(raw[i]);
                result.Add(polygon);
            }
            else if (shape == "circle" && blocker.TryGetValue("pos", out object posValue))
            {
                const int sides = 24;
                float radius = Number(blocker, "radius");
                Vector2 center = ToGameplay(posValue);
                var polygon = new Vector2[sides];
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    polygon[i] = center + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * SinElevation);
                }
                result.Add(polygon);
            }
            else errors.Add("taninmayan layout engeli: " + (shape ?? "(bos)"));
        }
        return result;
    }

    /// <summary>Zeminin gercek kenari (layout.floor.uvRect: x0, z0, x1, z1 metre) oyun duzleminde; yoksa bos.</summary>
    private static Rect LoadGroundArea()
    {
        if (!File.Exists(LayoutPath)) return new Rect();
        var root = AssetStudioBridge.Json.Parse(File.ReadAllText(LayoutPath)) as Dictionary<string, object>;
        var floor = root != null && root.TryGetValue("floor", out object value) ? value as Dictionary<string, object> : null;
        List<object> r = AssetStudioBridge.Json.List(floor, "uvRect");
        if (r.Count < 4) return new Rect();
        return Rect.MinMaxRect(System.Convert.ToSingle(r[0]), System.Convert.ToSingle(r[1]) * SinElevation,
            System.Convert.ToSingle(r[2]), System.Convert.ToSingle(r[3]) * SinElevation);
    }

    /// <summary>
    /// render-vfx'in verdigi shader_feature durumlari: AstralWeaponV2 _ASTRAL_MAPS kapali/acik, AstralSurface _ALPHATEST_ON
    /// kapali (acik hali kullanan malzeme yok). Malzemeler AstralSlice altindadir; normal oyun build'ine girmez.
    /// </summary>
    private static Material[] BuildVariantKeeps(List<string> errors)
    {
        const string folder = "Assets/_Project/AstralSlice/Materials/VariantKeeps";
        VfxTextures.EnsureFolder(folder);
        var result = new List<Material>();
        foreach ((string name, string shaderName, string keyword) in new[]
        {
            ("WeaponV2_kapali", "TempoBlade/AstralWeaponV2", ""), ("WeaponV2_haritali", "TempoBlade/AstralWeaponV2", "_ASTRAL_MAPS"),
            ("Surface_kapali", "TempoBlade/AstralSurface", "")
        })
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                errors.Add("varyant korumasi: shader yok " + shaderName);
                continue;
            }
            string path = folder + "/Keep_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.shaderKeywords = keyword.Length > 0 ? new[] { keyword } : new string[0];
            EditorUtility.SetDirty(material);
            result.Add(material);
        }
        return result.ToArray();
    }

    private static Shader LoadSliceShader(string name, List<string> errors)
    {
        string path = "Assets/_Project/AstralSlice/Shaders/" + name + ".shader";
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
        if (shader == null || ShaderUtil.ShaderHasError(shader)) errors.Add("dilim shader'i yok ya da derlenmiyor: " + path);
        return shader;
    }

    /// <summary>layout.arena.walkable (x, z metre); yoksa bos.</summary>
    private static Vector2[] LoadWalkable()
    {
        if (!File.Exists(LayoutPath)) return new Vector2[0];
        var layout = AssetStudioBridge.Json.Parse(File.ReadAllText(LayoutPath)) as Dictionary<string, object>;
        var arena = layout != null && layout.TryGetValue("arena", out object value) ? value as Dictionary<string, object> : null;
        var points = new List<Vector2>();
        foreach (object pair in AssetStudioBridge.Json.List(arena, "walkable"))
        {
            var xz = (List<object>)pair;
            points.Add(new Vector2(System.Convert.ToSingle(xz[0]), System.Convert.ToSingle(xz[1])));
        }
        return points.ToArray();
    }

    private static float SinElevation => Mathf.Sin(Iso3DSettings.ElevationDeg * Mathf.Deg2Rad);

    private static Vector2 ToGameplay(object pair)
    {
        var xz = (List<object>)pair;
        return new Vector2(System.Convert.ToSingle(xz[0]), System.Convert.ToSingle(xz[1]) * SinElevation);
    }

    private static float Number(Dictionary<string, object> map, string key) =>
        map.TryGetValue(key, out object value) && value != null ? System.Convert.ToSingle(value) : 0f;

    /// <summary>Noktanin cokgene uzakligi; iceride 0.</summary>
    private static float DistanceToPolygon(Vector2 p, Vector2[] polygon)
    {
        bool inside = false;
        float best = float.MaxValue;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            Vector2 a = polygon[i], b = polygon[j];
            if (a.y > p.y != b.y > p.y && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            Vector2 edge = b - a;
            float t = edge.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, edge) / edge.sqrMagnitude) : 0f;
            best = Mathf.Min(best, Vector2.Distance(p, a + edge * t));
        }
        return inside ? 0f : best;
    }

    private static void Wall(Transform parent, string wallName, Vector2 position, Vector2 size)
    {
        var go = new GameObject(wallName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.layer = EnvironmentLayer;
        go.AddComponent<BoxCollider2D>().size = size;
    }

    private static Transform Point(Transform parent, string pointName, Vector2 position)
    {
        var go = new GameObject(pointName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        return go.transform;
    }

    private static RoomSO Room(string assetName, string title, GameObject prefab, RoomDensityKind kind,
        params (EnemySO type, int count)[] groups)
    {
        string path = Root + "/Data/" + assetName + ".asset";
        var room = AssetDatabase.LoadAssetAtPath<RoomSO>(path);
        if (room == null)
        {
            room = ScriptableObject.CreateInstance<RoomSO>();
            AssetDatabase.CreateAsset(room, path);
        }
        room.roomName = title;
        room.roomPrefab = prefab;
        // Elite turu duello zarini kapatir (duello yalniz Normal odada atilir); kimse elite donusmez, yogunluk densityKind'dan gelir.
        room.encounterType = EncounterType.Elite;
        room.difficulty = DifficultyTier.Normal;
        room.densityKind = kind;
        room.isBossRoom = false;
        room.eliteSpawnConfig = new EliteSpawnConfig { enableEliteConversion = false };
        var wave = new RoomWave { waveDelay = 1f, enemyGroups = new List<EnemySpawn>() };
        foreach ((EnemySO type, int count) g in groups)
            wave.enemyGroups.Add(new EnemySpawn { enemyType = g.type, count = g.count, spawnDelay = 0.25f });
        room.waves = new List<RoomWave> { wave };
        EditorUtility.SetDirty(room);
        return room;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
