using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Paket 4: Hub "Duran Saniye" ortaminin prefab'i. Yerlesim (hub_duran_saniye.layout.json) kitte, Environment Factory
/// uretir; burada AstralEnvBridge ayni kurallarla AstralHubEnvironment.prefab'ina cevirir. Sahneye dokunmaz: Hub sahnesine
/// calisma aninda AstralHub kurar (yalniz editor, F8). Tekrarlanabilir; dilimin ortami ve zemin malzemesi degismez.
/// </summary>
public static class AstralHubBuilder
{
    public const string LayoutPath = "Assets/_Project/Art/Generated/Environment/astral_gothic/hub_duran_saniye.layout.json";
    public const string PrefabPath = "Assets/_Project/AstralSlice/Prefabs/AstralHubEnvironment.prefab";

    [MenuItem("TempoBlade/Astral/Hub Ortamini Kur (Duran Saniye)")]
    public static void BuildMenu()
    {
        var errors = new List<string>();
        AstralEnvBridge.Summary summary = Build(errors);
        if (errors.Count > 0) Debug.LogError("[Astral] Hub ortami kurulamadi: " + string.Join(" | ", errors));
        else Debug.Log("[Astral] Hub ortami kuruldu: " + PrefabPath + " (" + summary.instances + " ornek, " + summary.lights + " isik)");
    }

    /// <summary>izole kopya: isolated.py run --method AstralHubBuilder.BuildBatch --expect-result</summary>
    public static void BuildBatch()
    {
        var errors = new List<string>();
        AstralEnvBridge.Summary summary = null;
        try
        {
            summary = Build(errors);
        }
        catch (System.Exception e)
        {
            errors.Add("istisna: " + e.Message);
            Debug.LogException(e);
        }
        var map = new Dictionary<string, object>
        {
            ["step"] = "hub-build", ["ok"] = errors.Count == 0, ["prefab"] = PrefabPath,
            ["errors"] = errors.ConvertAll(e => (object)e)
        };
        if (summary != null)
        {
            map["modules"] = summary.modules;
            map["materials"] = summary.materials;
            map["instances"] = summary.instances;
            map["lights"] = summary.lights;
            map["fogCards"] = summary.fogCards;
            map["particles"] = summary.particles;
            map["movers"] = summary.movers;
            map["inlayHasChannelUv"] = summary.inlayHasChannelUv;
            map["inlayValidity"] = summary.inlayValidity;
            map["warnings"] = summary.warnings.ConvertAll(w => (object)w);
        }
        AssetStudioCapture.Result(AssetStudioShowcase.ToJson(map, -1));
        if (Application.isBatchMode) EditorApplication.Exit(errors.Count == 0 ? 0 : 3);
    }

    private static AstralEnvBridge.Summary Build(List<string> errors)
    {
        var summary = new AstralEnvBridge.Summary();
        if (!File.Exists(LayoutPath))
        {
            errors.Add("hub yerlesimi yok: " + LayoutPath);
            return summary;
        }
        AssetDatabase.Refresh();
        GameObject prefab = AstralEnvBridge.Build(LayoutPath, PrefabPath, errors, summary);
        if (prefab == null && errors.Count == 0) errors.Add("prefab yazilamadi: " + PrefabPath);
        if (prefab != null) WriteData(errors);
        AssetDatabase.SaveAssets();
        return summary;
    }

    // ------------------------------------------------------------------ oyun verisi

    /// <summary>Istasyon modulu -> Hub etkilesimi. Cikis (ana menu) on kenardaki StepRing'dir.</summary>
    private static readonly Dictionary<string, HubInteractable.InteractionType> StationTypes =
        new Dictionary<string, HubInteractable.InteractionType>
        {
            ["Hub_Epicenter"] = HubInteractable.InteractionType.StartRun,
            ["Hub_HeartBell"] = HubInteractable.InteractionType.OpenPulseRoom,
            ["Hub_SealStones"] = HubInteractable.InteractionType.OpenSealAltar,
            ["Hub_Forge"] = HubInteractable.InteractionType.OpenBlacksmith,
            ["Hub_Stall"] = HubInteractable.InteractionType.OpenShop,
            ["StepRing"] = HubInteractable.InteractionType.GoToMainMenu,
        };

    /// <summary>
    /// Etkilesim yaricapi sahnede 1,2 birimdir, istasyon engellerinden kucuk: nokta engelin kameraya bakan on kenarina konur
    /// (oyuncu istasyona onden yaklasir). Engelin adi yerlesimde modul adidir; patlamaninki "epicenter".
    /// </summary>
    private static string BlockerName(string module) => module == "Hub_Epicenter" ? "epicenter" : module;

    private static float SinElevation => Mathf.Sin(Iso3DSettings.ElevationDeg * Mathf.Deg2Rad);

    private static Vector2 ToGameplay(float x, float z) => new Vector2(x, z * SinElevation);

    private static float F(object o) => System.Convert.ToSingle(o);

    private static void WriteData(List<string> errors)
    {
        var layout = AssetStudioBridge.Json.Parse(File.ReadAllText(LayoutPath)) as Dictionary<string, object>;
        var arena = layout != null && layout.TryGetValue("arena", out object a) ? a as Dictionary<string, object> : null;
        var floor = layout != null && layout.TryGetValue("floor", out object f) ? f as Dictionary<string, object> : null;
        if (arena == null || floor == null)
        {
            errors.Add("hub yerlesimi okunamadi");
            return;
        }
        var walkable = new List<Vector2>();
        var walkableScene = new List<Vector2>();
        foreach (object item in AssetStudioBridge.Json.List(arena, "walkable"))
        {
            var xz = (List<object>)item;
            walkableScene.Add(new Vector2(F(xz[0]), F(xz[1])));
            walkable.Add(ToGameplay(F(xz[0]), F(xz[1])));
        }
        var blockers = new List<AstralHubData.Polygon>();
        foreach (object item in AssetStudioBridge.Json.List(arena, "blockers"))
        {
            var blocker = item as Dictionary<string, object>;
            string shape = AssetStudioBridge.Json.Str(blocker, "shape");
            var points = new List<Vector2>();
            if (shape == "polygon")
                foreach (object p in AssetStudioBridge.Json.List(blocker, "points"))
                {
                    var xz = (List<object>)p;
                    points.Add(ToGameplay(F(xz[0]), F(xz[1])));
                }
            else if (shape == "circle")
            {
                List<object> pos = AssetStudioBridge.Json.List(blocker, "pos");
                float radius = AssetStudioBridge.Json.Float(blocker, "radius", 0f);
                const int sides = 24;
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    points.Add(ToGameplay(F(pos[0]) + Mathf.Cos(angle) * radius, F(pos[1]) + Mathf.Sin(angle) * radius));
                }
            }
            if (points.Count < 3) errors.Add("taninmayan hub engeli: " + (shape ?? "(bos)"));
            else blockers.Add(new AstralHubData.Polygon { points = points.ToArray() });
        }

        var radii = new Dictionary<string, float>();
        foreach (object item in AssetStudioBridge.Json.List(arena, "blockers"))
        {
            var blocker = item as Dictionary<string, object>;
            string reason = AssetStudioBridge.Json.Str(blocker, "reason");
            if (reason != null && AssetStudioBridge.Json.Str(blocker, "shape") == "circle")
                radii[reason] = AssetStudioBridge.Json.Float(blocker, "radius", 0f);
        }
        var stations = new List<AstralHubData.Station>();
        Vector3 epicenter = Vector3.zero, bell = Vector3.zero;
        foreach (object item in AssetStudioBridge.Json.List(layout, "instances"))
        {
            var record = item as Dictionary<string, object>;
            string module = AssetStudioBridge.Json.Str(record, "module");
            if (module == null || !StationTypes.TryGetValue(module, out HubInteractable.InteractionType type)) continue;
            // Ayni modul dekor olarak da kullanilir (burctaki StepRing): istasyon yalniz "station" etiketlidir.
            if (!AssetStudioBridge.Json.List(record, "tags").Contains("station")) continue;
            List<object> pos = AssetStudioBridge.Json.List(record, "pos");
            var at = new Vector3(F(pos[0]), F(pos[1]), F(pos[2]));
            if (module == "Hub_Epicenter") epicenter = at;
            if (module == "Hub_HeartBell") bell = at;
            float z = radii.TryGetValue(BlockerName(module), out float radius) ? at.z - radius : at.z;
            if (stations.Exists(s => s.type == type)) errors.Add("ayni etkilesim iki kez: " + type);
            stations.Add(new AstralHubData.Station { type = type, point = ToGameplay(at.x, z) });
        }
        foreach (HubInteractable.InteractionType type in StationTypes.Values)
            if (!stations.Exists(s => s.type == type)) errors.Add("hub yerlesiminde istasyon yok: " + type);

        // Dogus: baslangic yildizi (kakmadaki ilk "star").
        Vector2 spawn = Vector2.zero;
        bool hasSpawn = false;
        foreach (object item in AssetStudioBridge.Json.List(floor, "inlay"))
        {
            var record = item as Dictionary<string, object>;
            if (hasSpawn || AssetStudioBridge.Json.Str(record, "type") != "star") continue;
            List<object> pos = AssetStudioBridge.Json.List(record, "pos");
            spawn = ToGameplay(F(pos[0]), F(pos[1]));
            hasSpawn = true;
        }
        if (!hasSpawn) errors.Add("hub yerlesiminde dogus yildizi yok");

        List<object> r = AssetStudioBridge.Json.List(floor, "uvRect");
        Rect ground = r.Count >= 4 ? Rect.MinMaxRect(F(r[0]), F(r[1]) * SinElevation, F(r[2]), F(r[3]) * SinElevation) : new Rect();
        if (errors.Count > 0) return;

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            AstralHubData data = root.GetComponent<AstralHubData>();
            if (data == null) data = root.AddComponent<AstralHubData>();
            data.walkable = walkable.ToArray();
            data.walkableScene = walkableScene.ToArray();
            data.blockers = blockers.ToArray();
            data.groundArea = ground;
            data.stations = stations.ToArray();
            data.spawn = spawn;
            data.epicenter = epicenter;
            data.bell = bell;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
