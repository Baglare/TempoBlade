using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Paket 5 (oda cesitliligi): savas odasi ve boss arenalarinin ortam prefab'lari ve oda -> arena katalogu. Yerlesimler
/// (oda_*/boss_*.layout.json) kitte, Environment Factory uretir; burada AstralEnvBridge Hub ile ayni kurallarla prefab'a
/// cevirir ve oyun verisini (AstralArenaData) yazar. Sahneye ve RoomSO'ya dokunmaz: odayi calisma aninda AstralRoom kurar
/// (yalniz editor, F8). Tekrarlanabilir.
/// </summary>
public static class AstralArenaBuilder
{
    public const string LayoutFolder = "Assets/_Project/Art/Generated/Environment/astral_gothic/";
    public const string PrefabFolder = "Assets/_Project/AstralSlice/Prefabs/Arenas";
    /// <summary>Dusman dogus noktasi sayisi (cok dalgali odalarda RoomManager noktalari dolasir).</summary>
    private const int SpawnCount = 8;
    /// <summary>Dogus noktasinin engellere en az uzakligi (oyun duzlemi).</summary>
    private const float BlockerClearance = 1.4f;
    /// <summary>Boss oyuncudan bu kadar uzakta baslar (eski oda ~8,5).</summary>
    private const float BossDistance = 8.5f;

    /// <summary>
    /// Kullanici onayli eslesme (2026-12-04). Route_Human_* "Seytan Kalesi" kirik giyimi, Route_Demon_* "Insan Krallligi"
    /// butun giyimi alir. Kosu yapisi (2A, Docs/design/kosu-yapisi.md): ortak bolum kirik; elit odalari fay arenasinda;
    /// mini boss Bos Kalip'ta, ilk buyuk boss Yildiz Meydani'nda, rota bossu efendisinin salonunda. Tools/Balance/
    /// kosu_yapisi_uygula.py katalogu ayni eslemeyle yazar (ikisi birlikte degisir).
    /// </summary>
    public static readonly (string scene, string[] rooms)[] Map =
    {
        ("oda_meydan_kirik", new[] { "Room_01", "Route_Human_03", "Room_05", "Room_Boss_Ilk" }),
        ("oda_meydan_butun", new[] { "Route_Demon_03" }),
        ("oda_devrik_kirik", new[] { "Room_02", "Route_Human_02", "Room_TestFlow_2", "Room_03", "Room_06", "Route_Human_04" }),
        ("oda_devrik_butun", new[] { "Route_Demon_02", "Route_Demon_04" }),
        ("oda_fay_kirik", new[] { "Route_Human_01", "Room_TestFlow_1", "Room_04", "Room_07", "Room_Elite_Ortak", "Route_Human_Elite" }),
        ("oda_fay_butun", new[] { "Route_Demon_01", "Route_Demon_Elite" }),
        ("boss_zincir_kuyusu", new[] { "Room_Boss" }),
        ("boss_bos_kalip", new[] { "Room_BossEcho", "Room_MiniBoss" }),
        ("boss_taht_salonu", new[] { "Room_Boss_DemonKing", "Room_Boss_Komutan" }),
        ("boss_saray_avlusu", new[] { "Room_Boss_Heroine", "Room_Boss_Sovalye" }),
        ("boss_durmus_zaman", new[] { "Room_Final_ShadowDemon", "Room_Final_ShadowHuman" }),
    };

    public static string PrefabPath(string scene) => PrefabFolder + "/" + scene + ".prefab";

    [MenuItem("TempoBlade/Astral/Oda Arenalarini Kur (Paket 5)")]
    public static void BuildMenu()
    {
        if (!EditorUtility.DisplayDialog("Oda arenalari", "Yerlesimlerden " + Map.Length + " arena prefab'i ve oda katalogu yeniden yazilacak ("
                + PrefabFolder + ", " + AstralArenaCatalog.AssetPath + "). Sahne ve oda verisi degismez.", "Kur", "Vazgec")) return;
        var errors = new List<string>();
        var rows = new List<object>();
        BuildAll(errors, rows);
        if (errors.Count > 0) Debug.LogError("[Astral] Oda arenalari: " + string.Join(" | ", errors));
        else Debug.Log("[Astral] Oda arenalari kuruldu: " + Map.Length + " arena");
    }

    /// <summary>izole kopya: isolated.py run --method AstralArenaBuilder.BuildBatch --expect-result</summary>
    public static void BuildBatch()
    {
        var errors = new List<string>();
        var rows = new List<object>();
        try
        {
            BuildAll(errors, rows);
        }
        catch (System.Exception e)
        {
            errors.Add("istisna: " + e.Message);
            Debug.LogException(e);
        }
        var map = new Dictionary<string, object>
        {
            ["step"] = "arena-build", ["ok"] = errors.Count == 0, ["catalog"] = AstralArenaCatalog.AssetPath,
            ["arenas"] = rows, ["errors"] = errors.ConvertAll(e => (object)e)
        };
        AssetStudioCapture.Result(AssetStudioShowcase.ToJson(map, -1));
        if (Application.isBatchMode) EditorApplication.Exit(errors.Count == 0 ? 0 : 3);
    }

    private static void BuildAll(List<string> errors, List<object> rows)
    {
        AssetDatabase.Refresh();
        EnsureFolder(PrefabFolder);
        EnsureFolder(Path.GetDirectoryName(AstralArenaCatalog.AssetPath).Replace('\\', '/'));
        var entries = new List<AstralArenaCatalog.Entry>();
        foreach ((string scene, string[] rooms) in Map)
        {
            string layoutPath = LayoutFolder + scene + ".layout.json";
            var local = new List<string>();
            var summary = new AstralEnvBridge.Summary();
            GameObject prefab = null;
            if (!File.Exists(layoutPath)) local.Add("yerlesim yok: " + layoutPath);
            else prefab = AstralEnvBridge.Build(layoutPath, PrefabPath(scene), local, summary);
            if (prefab == null && local.Count == 0) local.Add("prefab yazilamadi");
            Dictionary<string, object> row = null;
            if (prefab != null) row = WriteData(scene, layoutPath, local);
            if (row == null) row = new Dictionary<string, object>();
            row["scene"] = scene;
            row["rooms"] = new List<object>(rooms);
            row["instances"] = summary.instances;
            row["lights"] = summary.lights;
            row["movers"] = summary.movers;
            row["errors"] = local.ConvertAll(e => (object)e);
            rows.Add(row);
            foreach (string e in local) errors.Add(scene + ": " + e);
            if (local.Count > 0) continue;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(scene));
            foreach (string room in rooms) entries.Add(new AstralArenaCatalog.Entry { room = room, arena = asset });
        }
        foreach ((string _, string[] rooms) in Map)
            foreach (string room in rooms)
                if (AssetDatabase.FindAssets(room + " t:RoomSO").Length == 0) errors.Add("oda verisi yok: " + room);

        var catalog = AssetDatabase.LoadAssetAtPath<AstralArenaCatalog>(AstralArenaCatalog.AssetPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<AstralArenaCatalog>();
            AssetDatabase.CreateAsset(catalog, AstralArenaCatalog.AssetPath);
        }
        Undo.RecordObject(catalog, "Arena katalogu");
        catalog.entries = entries.ToArray();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // ------------------------------------------------------------------ oyun verisi

    private static float F(object o) => System.Convert.ToSingle(o);

    private static Vector2 Gp(List<object> xz) => AstralArenaData.ToGameplay(F(xz[0]), F(xz[1]));

    private static Dictionary<string, object> WriteData(string scene, string layoutPath, List<string> errors)
    {
        var layout = AssetStudioBridge.Json.Parse(File.ReadAllText(layoutPath)) as Dictionary<string, object>;
        var arena = layout != null && layout.TryGetValue("arena", out object a) ? a as Dictionary<string, object> : null;
        var floor = layout != null && layout.TryGetValue("floor", out object f) ? f as Dictionary<string, object> : null;
        if (arena == null || floor == null)
        {
            errors.Add("yerlesim okunamadi");
            return null;
        }
        var walkable = new List<Vector2>();
        var walkableScene = new List<Vector2>();
        foreach (object item in AssetStudioBridge.Json.List(arena, "walkable"))
        {
            var xz = (List<object>)item;
            walkableScene.Add(new Vector2(F(xz[0]), F(xz[1])));
            walkable.Add(Gp(xz));
        }
        if (walkable.Count < 3) errors.Add("yurunebilir alan yok");

        var blockers = new List<AstralArenaData.Polygon>();
        foreach (object item in AssetStudioBridge.Json.List(arena, "blockers"))
        {
            var blocker = item as Dictionary<string, object>;
            string shape = AssetStudioBridge.Json.Str(blocker, "shape");
            var points = new List<Vector2>();
            if (shape == "polygon")
                foreach (object p in AssetStudioBridge.Json.List(blocker, "points")) points.Add(Gp((List<object>)p));
            else if (shape == "circle")
            {
                List<object> pos = AssetStudioBridge.Json.List(blocker, "pos");
                float radius = AssetStudioBridge.Json.Float(blocker, "radius", 0f);
                const int sides = 24;
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    points.Add(AstralArenaData.ToGameplay(F(pos[0]) + Mathf.Cos(angle) * radius, F(pos[1]) + Mathf.Sin(angle) * radius));
                }
            }
            if (points.Count < 3) errors.Add("taninmayan engel: " + (shape ?? "(bos)"));
            blockers.Add(new AstralArenaData.Polygon { reason = AssetStudioBridge.Json.Str(blocker, "reason") ?? "", points = points.ToArray() });
        }

        // Ornek yolu: AstralEnvBridge "Group_<grup>/<modul>_<sira>" adlandirir.
        List<object> instances = AssetStudioBridge.Json.List(layout, "instances");
        string PathOf(Dictionary<string, object> rec, string key)
        {
            if (!rec.ContainsKey(key)) return null;
            int index = AssetStudioBridge.Json.Int(rec, key, -1);
            if (index < 0 || index >= instances.Count || !(instances[index] is Dictionary<string, object> inst))
            {
                errors.Add("etkilesim ornegi yok: " + key + " " + index);
                return null;
            }
            return "Group_" + (AssetStudioBridge.Json.Str(inst, "group") ?? "other") + "/" + AssetStudioBridge.Json.Str(inst, "module") + "_" + index;
        }

        var interactables = new List<AstralArenaData.Interactable>();
        foreach (object item in AssetStudioBridge.Json.List(arena, "interactables"))
        {
            var rec = item as Dictionary<string, object>;
            string kind = AssetStudioBridge.Json.Str(rec, "kind");
            var it = new AstralArenaData.Interactable
            {
                point = Gp(AssetStudioBridge.Json.List(rec, "pos")),
                radius = AssetStudioBridge.Json.Float(rec, "radius", 1f),
                height = AssetStudioBridge.Json.Float(rec, "height", 0f),
                hits = AssetStudioBridge.Json.Int(rec, "hits", 0),
                burst = AssetStudioBridge.Json.Float(rec, "burst", 0f),
                nail = PathOf(rec, "nail"),
                slab = PathOf(rec, "slab"),
                crystal = PathOf(rec, "crystal"),
                blocker = AssetStudioBridge.Json.Int(rec, "blocker", -1),
            };
            if (kind == "hangSlab") it.kind = AstralArenaData.InteractableKind.HangSlab;
            else if (kind == "crystalCover") it.kind = AstralArenaData.InteractableKind.CrystalCover;
            else errors.Add("bilinmeyen etkilesim: " + kind);
            if (it.kind == AstralArenaData.InteractableKind.HangSlab && (it.nail == null || it.slab == null)) errors.Add("levhanin parcasi eksik");
            if (it.kind == AstralArenaData.InteractableKind.CrystalCover && (it.crystal == null || it.blocker < 0 || it.blocker >= blockers.Count))
                errors.Add("kristalin parcasi ya da engeli eksik");
            interactables.Add(it);
        }

        var rifts = new List<AstralArenaData.Rift>();
        foreach (object item in AssetStudioBridge.Json.List(floor, "holes"))
        {
            var rec = item as Dictionary<string, object>;
            List<object> pos = AssetStudioBridge.Json.List(rec, "pos");
            rifts.Add(new AstralArenaData.Rift { center = new Vector2(F(pos[0]), F(pos[1])), radius = AssetStudioBridge.Json.Float(rec, "radius", 0f) });
        }

        var doors = new List<AstralArenaData.Door>();
        foreach (object item in AssetStudioBridge.Json.List(arena, "doors"))
        {
            var rec = item as Dictionary<string, object>;
            List<object> pos = AssetStudioBridge.Json.List(rec, "pos"), inward = AssetStudioBridge.Json.List(rec, "inward"),
                edge = AssetStudioBridge.Json.List(rec, "edge");
            doors.Add(new AstralArenaData.Door
            {
                point = Gp(edge),
                bay = new Vector3(F(pos[0]), 0f, F(pos[1])),
                inward = new Vector3(F(inward[0]), 0f, F(inward[1])).normalized
            });
        }
        if (doors.Count == 0) errors.Add("kapi yok");

        Vector2 start = Gp(AssetStudioBridge.Json.List(arena, "start"));
        Vector2[] walk = walkable.ToArray();
        if (!Inside(walk, start) || Blocked(blockers, start, 0.8f)) errors.Add("baslangic noktasi yurunebilir degil: " + start);
        // Kapi noktasi yurunebilir kenarin tam ustundedir; yarim metre iceride yurunebilir olmali.
        foreach (AstralArenaData.Door d in doors)
            if (!Inside(walk, d.point + AstralArenaData.ToGameplay(d.inward.x, d.inward.z) * 0.5f))
                errors.Add("kapi tetigi yurunebilir alanin disinda: " + d.point);

        // Dogus noktalari: yurunebilir izgarada engellerden, baslangictan ve kapilardan uzak adaylar; en uzak nokta orneklemesi.
        var candidates = new List<Vector2>();
        Rect box = Bounds(walk);
        for (float x = box.xMin + 0.5f; x <= box.xMax - 0.5f; x += 0.75f)
            for (float y = box.yMin + 0.5f; y <= box.yMax - 0.5f; y += 0.75f)
            {
                var p = new Vector2(x, y);
                if (!Inside(walk, p) || EdgeDistance(walk, p) < 1.2f || Blocked(blockers, p, BlockerClearance)) continue;
                bool nearDoor = false;
                foreach (AstralArenaData.Door d in doors) nearDoor |= Vector2.Distance(p, d.point) < AstralRoom.DoorClearance + 0.5f;
                if (nearDoor) continue;
                candidates.Add(p);
            }
        var spawns = new List<Vector2>();
        var picked = new List<Vector2> { start };
        while (spawns.Count < SpawnCount)
        {
            float best = -1f;
            Vector2 bestPoint = Vector2.zero;
            foreach (Vector2 c in candidates)
            {
                if (Vector2.Distance(c, start) < AstralRoom.SpawnClearance + 0.5f) continue;
                float near = float.MaxValue;
                foreach (Vector2 q in picked) near = Mathf.Min(near, Vector2.Distance(c, q));
                if (near > best)
                {
                    best = near;
                    bestPoint = c;
                }
            }
            if (best < 2.5f) break;
            spawns.Add(bestPoint);
            picked.Add(bestPoint);
        }
        if (spawns.Count < 3) errors.Add("yeterli dogus noktasi yok: " + spawns.Count);

        // Boss: oyuncudan arenanin ortasina dogru ~8,5; o noktaya en yakin uygun aday.
        Vector2 centroid = Vector2.zero;
        foreach (Vector2 p in walk) centroid += p;
        centroid /= walk.Length;
        Vector2 toward = (centroid - start).sqrMagnitude > 0.01f ? (centroid - start).normalized : Vector2.up;
        Vector2 want = start + toward * BossDistance;
        Vector2 boss = want;
        float bossBest = float.MaxValue;
        foreach (Vector2 c in candidates)
        {
            float d = Vector2.Distance(c, want);
            if (Vector2.Distance(c, start) >= AstralRoom.SpawnClearance && d < bossBest)
            {
                bossBest = d;
                boss = c;
            }
        }
        if (bossBest == float.MaxValue) errors.Add("boss dogus noktasi bulunamadi");

        List<object> r = AssetStudioBridge.Json.List(floor, "uvRect");
        float sin = AstralArenaData.SinElevation;
        Rect ground = r.Count >= 4 ? Rect.MinMaxRect(F(r[0]), F(r[1]) * sin, F(r[2]), F(r[3]) * sin) : new Rect();
        if (errors.Count > 0) return null;

        string prefabPath = PrefabPath(scene);
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            AstralArenaData data = root.GetComponent<AstralArenaData>();
            if (data == null) data = root.AddComponent<AstralArenaData>();
            data.scene = scene;
            data.walkable = walk;
            data.walkableScene = walkableScene.ToArray();
            data.blockers = blockers.ToArray();
            data.groundArea = ground;
            data.start = start;
            data.spawns = spawns.ToArray();
            data.bossSpawn = boss;
            data.doors = doors.ToArray();
            data.interactables = interactables.ToArray();
            data.rifts = rifts.ToArray();
            foreach (AstralArenaData.Interactable it in data.interactables)
                foreach (string path in new[] { it.nail, it.slab, it.crystal })
                    if (path != null && root.transform.Find(path) == null) errors.Add("prefab'da etkilesim parcasi yok: " + path);
            if (errors.Count > 0) return null;
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return new Dictionary<string, object>
        {
            ["doors"] = doors.Count, ["spawns"] = spawns.Count, ["blockers"] = blockers.Count,
            ["interactables"] = interactables.Count, ["rifts"] = rifts.Count,
            ["size"] = new List<object> { box.width, box.height }
        };
    }

    private static Rect Bounds(Vector2[] points)
    {
        Vector2 min = points[0], max = points[0];
        foreach (Vector2 p in points)
        {
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    public static bool Inside(Vector2[] polygon, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            Vector2 a = polygon[i], b = polygon[j];
            if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
        }
        return inside;
    }

    public static float EdgeDistance(Vector2[] polygon, Vector2 p)
    {
        float best = float.MaxValue;
        for (int i = 0; i < polygon.Length; i++)
        {
            Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Length];
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
        }
        return best;
    }

    private static bool Blocked(List<AstralArenaData.Polygon> blockers, Vector2 p, float clearance)
    {
        foreach (AstralArenaData.Polygon b in blockers)
        {
            if (b.points == null || b.points.Length < 3) continue;
            if (Inside(b.points, p) || EdgeDistance(b.points, p) < clearance) return true;
        }
        return false;
    }
}
