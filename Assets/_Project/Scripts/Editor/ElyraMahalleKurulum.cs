using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// K35 Elyra'nin mahallesi: gorev odasinin verisi (RoomSO) ve ortam dekoru (prefab) Resources/Iliski altina yazilir; calisma
/// ani ElyraMahalle bunlari yukler. Tekrarlanabilir: ayni yollar yerinde guncellenir (kopya uretmez, GUID korunur). Sahneye,
/// proje ayarina ve mevcut odalara dokunmaz; sahne KAYDEDILMEZ (dekor onizleme sahnesinde kurulur). Menu onay ister.
/// Yerlesim: gorev yuvasindaki planli odanin (Room_02) geometrisi ve kapi yonleri; dalgalar mevcut dusmanlarla ozgun dizilis
/// (sokak agzi pususu, firinin cevresi, meydan). Yeni boss yok. Dekor yalniz gorunumdur (carpisma yok): terk edilmis evler,
/// firin izi, eski tabelalar ve Astral catlak (kristaller, asili tas) mevcut astral_gothic kit modellerinden. Nihai sanat
/// kabulu acik; yer tutucu duzeyidir.
/// izole kopya: isolated.py run --method ElyraMahalleKurulum.BuildBatch --expect-result
/// </summary>
public static class ElyraMahalleKurulum
{
    private const string MenuPath = "TempoBlade/Iliski/Elyra'nin Mahallesi Odasini Kur (K35)";
    private const string Folder = "Assets/_Project/Resources/Iliski";
    public const string RoomPath = Folder + "/" + ElyraMahalleRules.RoomAsset + ".asset";
    public const string DecorPath = Folder + "/ElyraMahalleDekor.prefab";
    /// <summary>Geometri sablonu: gorev yuvasindaki planli oda (RouteChapter ortak bolum indeks 4).</summary>
    private const string TemplateRoom = "Assets/_Project/ScriptableObjects/Rooms/Room_02.asset";
    private const string Enemies = "Assets/_Project/ScriptableObjects/Enemies/Normal/";
    private const string Kit = "Assets/_Project/Art/Generated/Environment/astral_gothic/Models/";

    /// <summary>Dalgalar: (dusman, sayi, aralik). Mevcut savas odasi olcusunde; yogunluk katmani calisma aninda azaltir.</summary>
    private static readonly (string enemy, int count, float delay)[][] Waves =
    {
        // 1) Sokak agzi: tuzakci sokagi kapatir, yakin dovusculer evlerden cikar, intiharcilar kosar.
        new[] { ("Enemy_Trapper", 2, 0.1f), ("Enemy_Melee", 5, 0.1f), ("Enemy_Kamikaze", 2, 0.2f), ("Enemy_Dasher", 2, 0.1f) },
        // 2) Firinin cevresi: catilardaki nisancilar ve buyucuyle carprazlama, altta hizli saldiranlar.
        new[] { ("Enemy_Caster", 3, 0.2f), ("Enemy_Deadeye", 2, 0.1f), ("Enemy_Dasher", 4, 0.1f), ("Enemy_Melee", 4, 0.1f) },
        // 3) Meydan: bekciler ve baglayicilar meydani tutar.
        new[] { ("Enemy_Warden", 2, 0.1f), ("Enemy_WardenLinker", 2, 0.2f), ("Enemy_Melee", 5, 0.1f), ("Enemy_Dasher", 3, 0.1f), ("Enemy_Kamikaze", 2, 0.1f) },
    };

    /// <summary>
    /// Dekor (sahne uzayi metre: x, kaldirma, z; z = oyun y / sin35; dilim arenasinin yurunebilir alani x ±16, z ±15,7, kapilar
    /// sol arka caprazda). Yukseklik model sinir kutusuna olceklenir. Uzun parcalar arenanin arka ve sag kenarinin disinda;
    /// on kenar (kameraya yakin) bos kalir.
    /// </summary>
    private static readonly (string group, string model, Vector3 at, float yaw, float height)[] Pieces =
    {
        // Terk edilmis evler: arka sira ve sag kenar (kapi gozu kirik kemerler, yikik duvarlar, cokmus kolonlar).
        ("Evler", "ArchBay_Broken", new Vector3(1f, 0f, 19f), 0f, 5.0f),
        ("Evler", "Parapet_Broken", new Vector3(-2.6f, 0f, 18.8f), 0f, 1.6f),
        ("Evler", "Column_Broken", new Vector3(3.9f, 0f, 18.4f), 0f, 3.4f),
        ("Evler", "ArchBay_A", new Vector3(8f, 0f, 19.6f), 0f, 5.4f),
        ("Evler", "Parapet_Broken", new Vector3(10.9f, 0f, 19.2f), 10f, 1.5f),
        ("Evler", "ArchBay_Broken", new Vector3(19.2f, 0f, 9.5f), -90f, 4.8f),
        ("Evler", "BackArcade_Broken", new Vector3(19.8f, 0f, 2f), -90f, 4.2f),
        ("Evler", "Column_Fallen", new Vector3(18.2f, 0f, -3.5f), -60f, 1.0f),
        ("Evler", "Hub_Stall", new Vector3(-1.5f, 0f, 16.9f), 8f, 2.6f),
        // Firin izi: sogumus ocak (demirci ocagi govdesi), sonmus mangal, kul ve moloz.
        ("Firin", "Hub_Forge", new Vector3(13.6f, 0f, 17.2f), -20f, 3.2f),
        ("Firin", "Brazier", new Vector3(15.2f, 0f, 13.6f), 0f, 1.0f),
        ("Firin", "Rubble", new Vector3(11.8f, 0f, 14.6f), 35f, 0.6f),
        ("Firin", "Rubble", new Vector3(16.4f, 0f, 11.2f), -15f, 0.5f),
        // Eski tabelalar: direkler, solmus sancak, sonmus fener.
        ("Tabelalar", "Post_Tall", new Vector3(5.2f, 0f, 16.6f), 0f, 3.6f),
        ("Tabelalar", "Banner", new Vector3(5.2f, 1.1f, 16.4f), 0f, 2.2f),
        ("Tabelalar", "Post_Low", new Vector3(16.9f, 0f, 4.6f), 0f, 1.4f),
        ("Tabelalar", "Lantern_Post", new Vector3(17.2f, 0f, 14.4f), 0f, 3.0f),
        // Astral Fracture bozulmasi: evlerin icinden suren kristaller, donmus parcalar, havada asili tas ve kirik hale.
        ("Catlak", "Crystal_A", new Vector3(-0.8f, 0f, 17.4f), 15f, 3.2f),
        ("Catlak", "Crystal_B", new Vector3(9.2f, 0f, 18.2f), -25f, 2.6f),
        ("Catlak", "Crystal_C", new Vector3(18.3f, 0f, 6.4f), 40f, 2.0f),
        ("Catlak", "FrozenShard", new Vector3(6.4f, 0f, 14.9f), 0f, 1.2f),
        ("Catlak", "FrozenSlab_A", new Vector3(16.6f, 0f, -6.4f), 20f, 0.9f),
        ("Catlak", "FloatStone_A", new Vector3(3.8f, 4.6f, 21.2f), 30f, 1.6f),
        ("Catlak", "BrokenHalo", new Vector3(8.5f, 6.2f, 22.5f), 0f, 3.4f),
    };

    /// <summary>Tabela yazilari (oyuncuya gorunur; kullanici onayi bekler).</summary>
    private static readonly (string name, string text, Vector3 at, float size, Color color)[] Signs =
    {
        ("Tabela_Firin", "FIRIN", new Vector3(13.6f, 3.7f, 16.3f), 9f, new Color(0.86f, 0.76f, 0.58f)),
        ("Tabela_Sokak", "YILDIZ SOKAĞI", new Vector3(16.9f, 1.7f, 4.3f), 4.5f, new Color(0.62f, 0.86f, 0.92f)),
    };

    [MenuItem(MenuPath)]
    public static void BuildMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Elyra'nın mahallesi", "Play Mode açıkken yazılmaz. Önce Play Mode'dan çık.", "Tamam");
            return;
        }
        bool exists = File.Exists(RoomPath) || File.Exists(DecorPath);
        if (!EditorUtility.DisplayDialog("Elyra'nın mahallesi (K35)",
                (exists ? "Mevcut görev odası ve dekor yerinde güncellenecek" : "Görev odası ve dekor oluşturulacak") + ":\n\n"
                + RoomPath + "\n" + DecorPath + "\n\nSahne, proje ayarları ve mevcut odalar değişmez; sahne kaydedilmez. Devam edilsin mi?",
                "Kur", "Vazgeç")) return;
        var errors = new List<string>();
        var info = new Dictionary<string, object>();
        Build(errors, info);
        if (errors.Count > 0) Debug.LogError("[K35] Elyra'nin mahallesi: " + string.Join(" | ", errors));
        else Debug.Log("[K35] Elyra'nin mahallesi kuruldu: " + RoomPath + ", " + DecorPath);
    }

    /// <summary>Batch: sonuc satiri (TB_RESULT) ve cikis kodu (0 tamam, 3 hata).</summary>
    public static void BuildBatch()
    {
        var errors = new List<string>();
        var info = new Dictionary<string, object>();
        try { Build(errors, info); }
        catch (System.Exception e)
        {
            errors.Add("istisna: " + e.Message);
            Debug.LogException(e);
        }
        info["step"] = "k35-elyra-mahalle";
        info["ok"] = errors.Count == 0;
        info["errors"] = errors.ConvertAll(e => (object)e);
        AssetStudioCapture.Result(AssetStudioShowcase.ToJson(info, -1));
        if (Application.isBatchMode) EditorApplication.Exit(errors.Count == 0 ? 0 : 3);
    }

    private static void Build(List<string> errors, Dictionary<string, object> info)
    {
        if (!AssetDatabase.IsValidFolder(Folder)) errors.Add("klasor yok: " + Folder);
        var template = AssetDatabase.LoadAssetAtPath<RoomSO>(TemplateRoom);
        if (template == null || template.roomPrefab == null || template.roomPrefab.GetComponent<RoomLayout>() == null)
            errors.Add("sablon oda yok ya da RoomLayout'suz: " + TemplateRoom);
        if (errors.Count > 0) return;
        BuildRoom(template, errors, info);
        BuildDecor(errors, info);
        AssetDatabase.SaveAssets();
    }

    private static void BuildRoom(RoomSO template, List<string> errors, Dictionary<string, object> info)
    {
        var waves = new List<RoomWave>();
        int enemies = 0;
        foreach ((string enemy, int count, float delay)[] wave in Waves)
        {
            var w = new RoomWave { waveDelay = 0.2f, enemyGroups = new List<EnemySpawn>() };
            foreach ((string enemy, int count, float delay) g in wave)
            {
                var so = AssetDatabase.LoadAssetAtPath<EnemySO>(Enemies + g.enemy + ".asset");
                if (so == null) { errors.Add("dusman yok: " + g.enemy); continue; }
                w.enemyGroups.Add(new EnemySpawn { enemyType = so, count = g.count, spawnDelay = g.delay });
                enemies += g.count;
            }
            waves.Add(w);
        }
        if (errors.Count > 0) return;

        var room = AssetDatabase.LoadAssetAtPath<RoomSO>(RoomPath);
        bool created = room == null;
        if (created)
        {
            room = ScriptableObject.CreateInstance<RoomSO>();
            AssetDatabase.CreateAsset(room, RoomPath);
        }
        else Undo.RecordObject(room, "Elyra'nin mahallesi odasi");
        room.roomName = "Elyra'nın Mahallesi";
        room.roomPrefab = template.roomPrefab;
        room.waves = waves;
        room.isBossRoom = false;
        room.encounterType = EncounterType.Normal;
        room.difficulty = template.difficulty;
        room.densityKind = template.densityKind;
        room.eliteSpawnConfig = JsonUtility.FromJson<EliteSpawnConfig>(JsonUtility.ToJson(template.eliteSpawnConfig ?? new EliteSpawnConfig()));
        room.goldReward = template.goldReward;
        room.extraKillGold = 0; // 'Oda Yogunluklarini Yaz' kendi hesabini yazar
        EditorUtility.SetDirty(room);
        info["room"] = RoomPath;
        info["roomCreated"] = created;
        info["waves"] = waves.Count;
        info["enemies"] = enemies;
    }

    private static void BuildDecor(List<string> errors, Dictionary<string, object> info)
    {
        Scene preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject("ElyraMahalleDekor");
            SceneManager.MoveGameObjectToScene(root, preview);
            var groups = new Dictionary<string, Transform>();
            int placed = 0;
            foreach ((string group, string model, Vector3 at, float yaw, float height) p in Pieces)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + p.model + ".fbx");
                if (prefab == null) { errors.Add("model yok: " + p.model); continue; }
                if (!groups.TryGetValue(p.group, out Transform g))
                {
                    g = new GameObject(p.group).transform;
                    g.SetParent(root.transform, false);
                    groups[p.group] = g;
                }
                Transform holder = new GameObject(p.model + "_" + placed).transform;
                holder.SetParent(g, false);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
                if (!TryBounds(inst, out Bounds b)) { errors.Add("modelde ag yok: " + p.model); Object.DestroyImmediate(holder.gameObject); continue; }
                // Taban zemine, ayak izi kabin ortasina; yukseklik istenen olcuye.
                inst.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
                float s = p.height > 0f && b.size.y > 0.01f ? p.height / b.size.y : 1f;
                holder.localScale = Vector3.one * s;
                holder.localPosition = p.at;
                holder.localRotation = Quaternion.Euler(0f, p.yaw, 0f);
                foreach (Collider c in holder.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                placed++;
            }
            Transform signs = new GameObject("Yazilar").transform;
            signs.SetParent(root.transform, false);
            foreach ((string name, string text, Vector3 at, float size, Color color) sign in Signs)
            {
                var go = new GameObject(sign.name);
                go.transform.SetParent(signs, false);
                go.transform.localPosition = sign.at;
                var tmp = go.AddComponent<TextMeshPro>();
                if (TMP_Settings.defaultFontAsset != null) tmp.font = TMP_Settings.defaultFontAsset;
                tmp.text = sign.text;
                tmp.fontSize = sign.size;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.color = sign.color;
                tmp.rectTransform.sizeDelta = new Vector2(8f, 2f);
            }
            int layer = Iso3DBackgroundCamera.LayerIndex;
            if (layer < 0) errors.Add("'Arena3D' layer'i yok (TempoBlade/2.5D/1); dekor calisma aninda yine ayni layer'a alinir");
            else foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            if (errors.Count > 0) return;
            PrefabUtility.SaveAsPrefabAsset(root, DecorPath, out bool ok);
            if (!ok) errors.Add("prefab yazilamadi: " + DecorPath);
            info["decor"] = DecorPath;
            info["pieces"] = placed;
            info["signs"] = Signs.Length;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    private static bool TryBounds(GameObject go, out Bounds bounds)
    {
        bounds = new Bounds();
        bool any = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!any) bounds = r.bounds;
            else bounds.Encapsulate(r.bounds);
            any = true;
        }
        return any;
    }
}
