using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Asset Studio -> Unity koprusu (Docs/AssetStudio/SOZLESMELER.md bolum 5). Ureticilerin biraktigi dosyalari okur:
///   Art/Generated/Weapons/**/&lt;id&gt;.weapon.json  -> FBX ice aktarma ayarlari, &lt;id&gt;_&lt;yuva&gt;.mat (TempoBlade/AstralWeapon),
///                                                 WPN_&lt;id&gt;_&lt;rol&gt;.prefab (kok Grip'te, +z bicak, +x kenar), katalog girisi
///   Art/Animations/Hero/*.move.json            -> klibin Humanoid avatari Hero.fbx'ten, HeroSet_&lt;Tur&gt; kaydi, kutuphane baglama
///   Art/Models/Hero/Hero.fbx                   -> kahraman soketlerinin olcumu (bolum 3), katalogda saklanir
///   (prototip) katalogdaki her silah icin ScriptableObjects/Weapons/Generated/ altinda WeaponSO (WeaponDatabase'e KAYDETMEZ)
///
/// Iki giris:
///   - Menu "TempoBlade/Asset Studio/Uretilenleri Ice Aktar": ne yapilacagini onay penceresinde soyler.
///   - Batch: -batchmode -executeMethod AssetStudioBridge.ImportAllBatch (onaysiz). Hata olursa EditorApplication.Exit(1).
///     Ek arguman -asNoWeaponSO: prototip WeaponSO uretimini atlar. Son satir "TB_RESULT {json}".
///   - Denetim: ValidateAllBatch / menu "Ice Aktarmayi Denetle" -> Docs/AssetStudio/raporlar/unity-import.json
/// Sahneye dokunmaz ve sahne kaydetmez: gecici nesneler ayri bir onizleme sahnesinde kurulur. Tekrar calistirilabilir:
/// var olan malzeme/prefab/set/katalog guncellenir (GUID'ler korunur); yeni varliklar Undo'ya kaydedilir.
/// </summary>
public static class AssetStudioBridge
{
    public const string WeaponsRoot = "Assets/_Project/Art/Generated/Weapons";
    public const string HeroAnimFolder = "Assets/_Project/Art/Animations/Hero";
    public const string PrefabFolder = "Assets/_Project/Prefabs/Weapons/Generated";
    public const string MaterialFolder = "Assets/_Project/Materials/Weapons/Generated";
    public const string CatalogPath = "Assets/_Project/Resources/" + WeaponVisualCatalogSO.ResourcePath + ".asset";
    public const string HeroFbxPath = "Assets/_Project/Art/Models/Hero/Hero.fbx";
    public const string SetFolder = "Assets/_Project/ScriptableObjects/Animations/Combat";
    public const string LibraryPath = "Assets/_Project/Resources/CombatAnimationLibrary.asset";
    public const string WeaponTemplateFolder = "Assets/_Project/ScriptableObjects/Weapons";
    public const string WeaponSOFolder = "Assets/_Project/ScriptableObjects/Weapons/Generated";
    /// <summary>Yalniz V2'de olan silahlarin WeaponSO'su (V1 klasoru Generated dokunulmazdir, V2_SOZLESMESI 4b).</summary>
    public const string WeaponSOFolderV2 = "Assets/_Project/ScriptableObjects/Weapons/GeneratedV2";
    public const string ReportPath = "Docs/AssetStudio/raporlar/unity-import.json";
    public const string ShaderName = "TempoBlade/AstralWeapon";

    public const int TriBudgetPerPart = 1500;
    public const int MaxMaterialSlots = 6;
    private const float ScaleTolerance = 0.02f;

    private static readonly string[] Slots = { "AF_Obsidian", "AF_DarkMetal", "AF_Core", "AF_Trim", "AF_Wrap", "AF_Crystal" };

    /// <summary>
    /// Prototip tur varsayilanlari: manifestte "typeDefault" alani YOKSA bu tablo kullanilir (rapora yazilir).
    /// Bu yalniz girisin typeDefault BAYRAGINI isaretler. Bayrak, katalogdaki applyTypeDefaults anahtari ACIKKEN gecerlidir;
    /// anahtar varsayilan olarak KAPALIDIR ve koprü onu hic degistirmez. Kapaliyken mevcut silahlar (Weapon_Starter = Sword,
    /// Weapon_Dagger = DualBlades) eski kilici gostermeye devam eder; yeni gorseli yalniz adi
    /// birebir eslesen uretilmis silahlar (Weapon_Gen_*) alir. Anahtari kullanici acar:
    /// "TempoBlade/Asset Studio/Prototip Gorselleri: Mevcut Silahlara Uygula".
    /// </summary>
    private static readonly Dictionary<WeaponType, string> PrototypeTypeDefaults = new Dictionary<WeaponType, string>
    {
        { WeaponType.Sword, "sword_fay_hatti" },
        { WeaponType.Greatsword, "greatsword_dikilitas" },
        { WeaponType.DualBlades, "dualblades_ikiz_kiymik" },
    };

    /// <summary>Prototip WeaponSO sablonlari (mevcut tur silahlari; kopyalanir, kendileri degismez).</summary>
    private static readonly Dictionary<WeaponType, string> WeaponTemplates = new Dictionary<WeaponType, string>
    {
        { WeaponType.Sword, "Weapon_Starter" },
        { WeaponType.DualBlades, "Weapon_Dagger" },
        { WeaponType.Greatsword, "Generated/Weapon_Gen_greatsword_dikilitas" }, // oyundaki buyuk kilic (Test Weapon kaldirildi)
    };

    // ------------------------------------------------------------------ gunluk

    public class BridgeLog
    {
        public readonly List<string> info = new List<string>();
        public readonly List<string> warnings = new List<string>();
        public readonly List<string> errors = new List<string>();
        public int weapons, prefabs, materials, clips, weaponSOs;
        public bool socketsMeasured;
        public void Info(string s) { info.Add(s); Debug.Log("[AssetStudioBridge] " + s); }
        public void Warn(string s) { warnings.Add(s); Debug.LogWarning("[AssetStudioBridge] " + s); }
        public void Error(string s) { errors.Add(s); Debug.LogError("[AssetStudioBridge] " + s); }
    }

    private class WeaponManifest
    {
        public string path, folder, id, displayName, animationKey, weaponName;
        public WeaponType weaponType = WeaponType.Unknown;
        public int rarity = 1, hands = 1;
        public bool? typeDefault;
        public Color coreColor = new Color(0.545f, 0.361f, 0.965f);
        public float coreStrength = 2.2f;
        public bool hasCombat;
        public readonly List<PartManifest> parts = new List<PartManifest>();
    }

    private class PartManifest
    {
        public string role, fbxPath, objectName;
        public int tris;
        public float bladeLength, reach;
        public readonly List<string> materials = new List<string>();
        public readonly Dictionary<string, Vector3> frames = new Dictionary<string, Vector3>(); // Blender koordinati, metre
    }

    private class MoveManifest
    {
        public string path, clip, layer, weaponTypeName, weaponId, animationKey;
        public WeaponType weaponType = WeaponType.Unknown;
        public AttackMotion motion = AttackMotion.SlashRightToLeft;
        public bool motionOk;
        public int comboStep = -1;
        public float windup, active, recovery, impactNormalized = -1f, length = -1f;
        public bool committed;
        public bool hasMechanics;
        public float mechImpactTime = -1f;
        public string FbxPath => HeroAnimFolder + "/" + clip + ".fbx";
    }

    // ------------------------------------------------------------------ girisler

    [MenuItem("TempoBlade/Asset Studio/Uretilenleri Ice Aktar")]
    private static void MenuImport()
    {
        var log = new BridgeLog();
        List<WeaponManifest> weapons = LoadWeaponManifests(log);
        List<MoveManifest> moves = LoadMoveManifests(log);
        if (weapons.Count == 0 && moves.Count == 0)
        {
            EditorUtility.DisplayDialog("Asset Studio", $"Ice aktarilacak bir sey yok.\n{WeaponsRoot}/**/*.weapon.json ve {HeroAnimFolder}/*.move.json bos.", "Tamam");
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine($"Silah ({weapons.Count}): " + string.Join(", ", weapons.Select(w => w.id)));
        sb.AppendLine($"Hamle klibi ({moves.Count}): " + string.Join(", ", moves.Select(m => m.clip).Take(12)));
        sb.AppendLine();
        sb.AppendLine("Yazilacaklar:");
        sb.AppendLine($"- Uretilen FBX'lerin ice aktarma ayarlari (.meta), {MaterialFolder}, {PrefabFolder}");
        sb.AppendLine($"- {CatalogPath} (soketler Hero.fbx'ten olculur; applyTypeDefaults anahtarina dokunulmaz: mevcut silahlarin gorunusu degismez)");
        sb.AppendLine($"- {SetFolder}/HeroSet_<Tur> ve {LibraryPath} baglamasi (hamle klibi varsa)");
        sb.AppendLine($"- {WeaponSOFolder}: prototip WeaponSO'lar (WeaponDatabase'e eklenmez)");
        sb.AppendLine($"- {ReportPath}");
        sb.AppendLine();
        sb.AppendLine("Sahne degismez ve kaydedilmez. Devam edilsin mi?");
        if (!EditorUtility.DisplayDialog("Asset Studio: Uretilenleri Ice Aktar", sb.ToString(), "Evet", "Vazgec")) return;

        log = ImportAll(true);
        ValidateAll(log, true);
        EditorUtility.DisplayDialog("Asset Studio", Summary(log), "Tamam");
        var catalog = AssetDatabase.LoadAssetAtPath<WeaponVisualCatalogSO>(CatalogPath);
        if (catalog != null) Selection.activeObject = catalog;
    }

    [MenuItem("TempoBlade/Asset Studio/Ice Aktarmayi Denetle")]
    private static void MenuValidate()
    {
        var log = new BridgeLog();
        bool ok = ValidateAll(log, true);
        EditorUtility.DisplayDialog("Asset Studio denetimi", (ok ? "Butun denetimler gecti." : "Basarisiz denetim var.") + $"\nRapor: {ReportPath}", "Tamam");
    }

    private const string MenuApplyDefaults = "TempoBlade/Asset Studio/Prototip Gorselleri: Mevcut Silahlara Uygula";
    private const string MenuRemoveDefaults = "TempoBlade/Asset Studio/Prototip Gorselleri: Kaldir";

    [MenuItem(MenuApplyDefaults)]
    private static void MenuApplyTypeDefaults() => SetTypeDefaultsFromMenu(true);

    [MenuItem(MenuApplyDefaults, true)]
    private static bool MenuApplyTypeDefaultsValid()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<WeaponVisualCatalogSO>(CatalogPath);
        return catalog != null && !catalog.applyTypeDefaults;
    }

    [MenuItem(MenuRemoveDefaults)]
    private static void MenuRemoveTypeDefaults() => SetTypeDefaultsFromMenu(false);

    [MenuItem(MenuRemoveDefaults, true)]
    private static bool MenuRemoveTypeDefaultsValid()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<WeaponVisualCatalogSO>(CatalogPath);
        return catalog != null && catalog.applyTypeDefaults;
    }

    /// <summary>
    /// Katalogdaki applyTypeDefaults anahtarini onayla acar/kapar (Undo'lu). Baska hicbir varliga dokunmaz; sahne
    /// kaydetmez. Play'deyken takili gorseller hemen yenilenir.
    /// </summary>
    private static void SetTypeDefaultsFromMenu(bool on)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<WeaponVisualCatalogSO>(CatalogPath);
        if (catalog == null)
        {
            EditorUtility.DisplayDialog("Asset Studio", $"Katalog yok: {CatalogPath}\nOnce 'Uretilenleri Ice Aktar' calistirilmali.", "Tamam");
            return;
        }

        var defaults = catalog.entries.Where(e => e != null && e.typeDefault && e.mainPrefab != null).ToList();
        var sb = new StringBuilder();
        if (on)
        {
            if (defaults.Count == 0)
            {
                EditorUtility.DisplayDialog("Asset Studio", "Katalogda tur varsayilani (typeDefault) isaretli giris yok; acilacak bir sey yok.", "Tamam");
                return;
            }
            sb.AppendLine("Ozel eslesmesi olmayan MEVCUT silahlar, turlerinin prototip gorselini takacak:");
            foreach (var e in defaults) sb.AppendLine($"- {e.weaponType}: {e.displayName} ({e.weaponId})");
            sb.AppendLine();
            sb.AppendLine("Etkilenen mevcut silahlar (bu turlerdeki her WeaponSO):");
            foreach (string line in AffectedWeapons(catalog)) sb.AppendLine("- " + line);
            sb.AppendLine();
            sb.AppendLine("Yalniz gorunum degisir (model ve saldiri klibi); hasar, menzil ve zamanlama ayni kalir.");
        }
        else
        {
            sb.AppendLine("Mevcut silahlar eski kilica (Hero_Sword) doner. Uretilmis silahlar (Weapon_Gen_*) kendi gorselini korur.");
        }
        sb.AppendLine($"Degisen tek dosya: {CatalogPath} (applyTypeDefaults = {(on ? "acik" : "kapali")}). Geri almak icin Ctrl+Z ya da obur menu.");
        sb.AppendLine("Devam edilsin mi?");
        if (!EditorUtility.DisplayDialog(on ? "Prototip gorsellerini mevcut silahlara uygula" : "Prototip gorsellerini kaldir", sb.ToString(), "Evet", "Vazgec")) return;

        SetApplyTypeDefaults(catalog, on);
        Debug.Log($"[AssetStudioBridge] applyTypeDefaults = {on} ({CatalogPath})");
    }

    /// <summary>Anahtari yazar (Undo'lu, kaydeder) ve Play'deyse takili gorselleri yeniler. Zaten o degerdeyse bir sey yapmaz.</summary>
    public static void SetApplyTypeDefaults(WeaponVisualCatalogSO catalog, bool on)
    {
        if (catalog == null || catalog.applyTypeDefaults == on) return;
        Undo.RecordObject(catalog, on ? "Prototip gorsellerini uygula" : "Prototip gorsellerini kaldir");
        catalog.applyTypeDefaults = on;
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssetIfDirty(catalog);
        if (!Application.isPlaying) return;
        foreach (HeroWeaponSocket socket in UnityEngine.Object.FindObjectsByType<HeroWeaponSocket>(FindObjectsInactive.Exclude))
            if (socket.combat != null) socket.Refresh(socket.combat.currentWeapon);
    }

    /// <summary>Tur varsayilani acilirsa gorseli degisecek mevcut silahlar (ad eslesmesi olmayan, turunde varsayilan bulunanlar).</summary>
    private static List<string> AffectedWeapons(WeaponVisualCatalogSO catalog)
    {
        var list = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:WeaponSO"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var so = AssetDatabase.LoadAssetAtPath<WeaponSO>(path);
            if (so == null) continue;
            bool byName = catalog.entries.Any(e => e != null && e.mainPrefab != null && !string.IsNullOrEmpty(e.weaponName)
                                                   && string.Equals(e.weaponName, so.weaponName, StringComparison.Ordinal));
            if (byName) continue;
            WeaponVisualCatalogSO.Entry def = catalog.FindTypeDefault(so.weaponType);
            if (def != null) list.Add($"{so.name} ({so.weaponType}) -> {def.displayName}");
        }
        if (list.Count == 0) list.Add("(yok)");
        return list;
    }

    /// <summary>Batch girisi: onaysiz ice aktarma + denetim raporu. Hata ya da basarisiz denetimde cikis kodu 1.</summary>
    public static void ImportAllBatch()
    {
        int code = 1;
        try
        {
            bool weaponSOs = !Environment.GetCommandLineArgs().Any(a => string.Equals(a, "-asNoWeaponSO", StringComparison.OrdinalIgnoreCase));
            BridgeLog log = ImportAll(weaponSOs);
            bool valid = ValidateAll(log, true);
            code = log.errors.Count == 0 && valid ? 0 : 1;
            EmitResult(log, code == 0, valid);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Debug.Log("TB_RESULT " + "{\"ok\":false,\"error\":" + Json.Quote(e.GetType().Name + ": " + e.Message) + "}");
            code = 1;
        }
        EditorApplication.Exit(code);
    }

    /// <summary>Batch girisi: yalniz denetim raporu (yazma yok, rapor dosyasi haric). Basarisiz denetimde cikis kodu 1.</summary>
    public static void ValidateAllBatch()
    {
        int code = 1;
        try
        {
            var log = new BridgeLog();
            bool ok = ValidateAll(log, true);
            code = ok ? 0 : 1;
            EmitResult(log, ok, ok);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Debug.Log("TB_RESULT " + "{\"ok\":false,\"error\":" + Json.Quote(e.GetType().Name + ": " + e.Message) + "}");
            code = 1;
        }
        EditorApplication.Exit(code);
    }

    private static void EmitResult(BridgeLog log, bool ok, bool valid)
    {
        var sb = new StringBuilder("{");
        sb.Append("\"ok\":").Append(ok ? "true" : "false");
        sb.Append(",\"valid\":").Append(valid ? "true" : "false");
        sb.Append(",\"weapons\":").Append(log.weapons).Append(",\"prefabs\":").Append(log.prefabs);
        sb.Append(",\"materials\":").Append(log.materials).Append(",\"clips\":").Append(log.clips);
        sb.Append(",\"weaponSOs\":").Append(log.weaponSOs);
        sb.Append(",\"socketsMeasured\":").Append(log.socketsMeasured ? "true" : "false");
        sb.Append(",\"report\":").Append(Json.Quote(ReportPath));
        sb.Append(",\"errors\":").Append(Json.Array(log.errors));
        sb.Append(",\"warnings\":").Append(Json.Array(log.warnings));
        sb.Append("}");
        Debug.Log("TB_RESULT " + sb);
    }

    private static string Summary(BridgeLog log)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Silah {log.weapons}, prefab {log.prefabs}, malzeme {log.materials}, klip {log.clips}, WeaponSO {log.weaponSOs}.");
        sb.AppendLine(log.socketsMeasured ? "Soketler Hero.fbx'ten olculdu." : "Soketler OLCULEMEDI (calisma ani yaklasik soket kurar).");
        if (log.errors.Count > 0) sb.AppendLine("\nHATALAR:\n- " + string.Join("\n- ", log.errors.Take(10)));
        if (log.warnings.Count > 0) sb.AppendLine("\nUyarilar:\n- " + string.Join("\n- ", log.warnings.Take(10)));
        sb.AppendLine($"\nRapor: {ReportPath}");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ ice aktarma

    public static BridgeLog ImportAll(bool generateWeaponSOs)
    {
        var log = new BridgeLog();
        List<WeaponManifest> weapons = LoadWeaponManifests(log);
        List<MoveManifest> moves = LoadMoveManifests(log);

        EnsureFolder(PrefabFolder);
        EnsureFolder(MaterialFolder);
        EnsureFolder(Path.GetDirectoryName(CatalogPath).Replace('\\', '/'));

        Shader shader = Shader.Find(ShaderName);
        if (shader == null) log.Error($"{ShaderName} shader'i bulunamadi (derleme hatasi olabilir); malzemeler hatali gorunur.");

        var prefabs = new Dictionary<string, (GameObject main, GameObject off)>();
        Scene preview = EditorSceneManager.NewPreviewScene();
        try
        {
            foreach (WeaponManifest w in weapons)
            {
                try
                {
                    prefabs[w.id] = ImportWeapon(w, shader, preview, log);
                    log.weapons++;
                }
                catch (Exception e)
                {
                    log.Error($"{w.id}: {e.GetType().Name}: {e.Message}");
                }
            }

            WeaponVisualCatalogSO catalog = LoadOrCreateCatalog();
            MeasureHeroSockets(catalog, preview, log);

            ImportMoves(moves, catalog, log);

            Dictionary<string, WeaponSO> generated = generateWeaponSOs
                ? GenerateWeaponSOs(weapons, moves, log)
                : new Dictionary<string, WeaponSO>();

            UpdateCatalog(catalog, weapons, prefabs, generated, log);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }

        AssetDatabase.SaveAssets();
        return log;
    }

    // ---------------------------------------------------- silah

    private static (GameObject main, GameObject off) ImportWeapon(WeaponManifest w, Shader shader, Scene preview, BridgeLog log)
    {
        if (w.parts.Count == 0) throw new Exception("manifestte parca yok");

        // 1) Malzemeler (silah basina, yuva adiyla). Eksenler model olculunce yazilir.
        // FBX, manifestin "materials" listesinde olmayan yuvayi da tasiyabilir (or. kullanilmayan AF_Trim): alti sabit yuva
        // her zaman kurulur ve eslenir, manifestteki ek adlar da eklenir.
        var slotNames = new List<string>(Slots);
        foreach (PartManifest p in w.parts)
            foreach (string s in p.materials)
                if (!slotNames.Contains(s)) slotNames.Add(s);
        var mats = new Dictionary<string, Material>();
        foreach (string slot in slotNames) mats[slot] = EnsureMaterial(w, slot, shader, log);

        GameObject main = null, off = null;
        Vector3? sharedEdge = null, sharedFlat = null, sharedAlong = null;

        foreach (PartManifest p in w.parts)
        {
            if (!File.Exists(p.fbxPath)) { log.Error($"{w.id}/{p.role}: FBX yok: {p.fbxPath}"); continue; }

            // 2) Ice aktarma ayarlari + malzeme yeniden eslemesi.
            ConfigureWeaponImporter(p, mats, 0f, log);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(p.fbxPath);
            if (model == null) { log.Error($"{w.id}/{p.role}: model yuklenemedi"); continue; }

            // 3) Olcek denetimi: Grip->BladeTip uzakligi manifestle ayni olmali (1 birim = 1 m). Sapma varsa duzeltilir.
            float measured = FrameDistance(model.transform, "Grip", "BladeTip");
            float expected = p.frames.TryGetValue("Grip", out Vector3 g0) && p.frames.TryGetValue("BladeTip", out Vector3 t0) ? Vector3.Distance(g0, t0) : -1f;
            if (measured > 1e-5f && expected > 1e-5f && Mathf.Abs(measured / expected - 1f) > ScaleTolerance)
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(p.fbxPath);
                float factor = expected / measured;
                log.Warn($"{w.id}/{p.role}: olcek sapmasi (olculen {measured:F4} m, beklenen {expected:F4} m); globalScale x{factor:F4}.");
                ConfigureWeaponImporter(p, mats, mi.globalScale * factor, log);
                model = AssetDatabase.LoadAssetAtPath<GameObject>(p.fbxPath);
            }

            // 4) Prefab + eksenler.
            GameObject prefab = BuildWeaponPrefab(w, p, model, preview, log, out Vector3 axEdge, out Vector3 axFlat, out Vector3 axAlong);
            if (prefab == null) continue;
            log.prefabs++;

            if (sharedEdge == null)
            {
                sharedEdge = axEdge; sharedFlat = axFlat; sharedAlong = axAlong;
            }
            else if ((sharedEdge.Value - axEdge).sqrMagnitude > 1e-4f || (sharedFlat.Value - axFlat).sqrMagnitude > 1e-4f || (sharedAlong.Value - axAlong).sqrMagnitude > 1e-4f)
            {
                log.Error($"{w.id}/{p.role}: agin nesne uzayi ekseni ana parcadan farkli; silah basina ortak malzeme bu parcada yanlis kirilir (insan karari gerekli).");
            }

            if (p.role == "off") off = prefab;
            else if (main == null) main = prefab;
        }

        if (sharedEdge != null)
        {
            foreach (Material m in mats.Values)
            {
                if (m == null) continue;
                Undo.RecordObject(m, "Asset Studio malzeme");
                m.SetVector("_AxisEdge", sharedEdge.Value);
                m.SetVector("_AxisFlat", sharedFlat.Value);
                m.SetVector("_AxisAlong", sharedAlong.Value);
                EditorUtility.SetDirty(m);
            }
        }

        if (main == null) log.Error($"{w.id}: ana (main) prefab uretilemedi");
        return (main, off);
    }

    private static Material EnsureMaterial(WeaponManifest w, string slot, Shader shader, BridgeLog log)
    {
        string path = $"{MaterialFolder}/{w.id}_{slot}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool created = false;
        if (mat == null)
        {
            if (shader == null) return null;
            mat = new Material(shader) { name = $"{w.id}_{slot}" };
            ApplySlotLook(mat, slot, w);
            AssetDatabase.CreateAsset(mat, path);
            Undo.RegisterCreatedObjectUndo(mat, "Asset Studio malzeme");
            created = true;
        }
        Undo.RecordObject(mat, "Asset Studio malzeme");
        if (shader != null && mat.shader != shader) mat.shader = shader;

        // Oz rengi manifestten gelir (her calismada); diger yuva ayarlari yalniz ilk kurulusta yazilir (elle ayar korunur).
        Color core = w.coreColor;
        mat.SetColor("_CoreColor", core);
        if (slot == "AF_Core") mat.SetFloat("_CoreGlow", CoreGlowFor(w));
        EditorUtility.SetDirty(mat);
        log.materials++;
        if (created) log.Info($"malzeme olusturuldu: {path}");
        return mat;
    }

    /// <summary>Yuva gorunusleri (Kabuk ve Oz). Isima koşe rengi R maskesiyle carpilir; maskesiz yuzey isimaz.</summary>
    /// <summary>
    /// Oz isimasi. Varsayilan goruntu kipinde (IsoStage) post-processing ve tonemapping cizilmedigi icin HDR deger
    /// beyaza kirpilir ve mor/camgobegi ayrimi kaybolur; bu yuzden en parlak kanal 1 civarinda tutulur.
    /// Post-processing duzeltilirse (Art Bible 17.10) PrototypeCoreGlowScale 1 yapilip Bloom'a birakilabilir.
    /// </summary>
    private const float PrototypeCoreGlowScale = 0.5f;
    private static float CoreGlowFor(WeaponManifest w) => Mathf.Clamp(w.coreStrength * PrototypeCoreGlowScale, 0.6f, 1.15f);

    private static void ApplySlotLook(Material m, string slot, WeaponManifest w)
    {
        Color core = w.coreColor;
        switch (slot)
        {
            case "AF_Obsidian": // cok koyu mor-siyah cam
                m.SetColor("_BaseColor", new Color(0.030f, 0.020f, 0.045f, 1f));
                m.SetFloat("_Metallic", 0.15f);
                m.SetFloat("_Smoothness", 0.93f);
                m.SetColor("_RimColor", new Color(0.62f, 0.48f, 1.00f, 1f));
                m.SetFloat("_RimPower", 2.2f);
                m.SetFloat("_CoreGlow", 1.6f);
                break;
            case "AF_DarkMetal": // koyu celik
                m.SetColor("_BaseColor", new Color(0.13f, 0.13f, 0.15f, 1f));
                m.SetFloat("_Metallic", 0.9f);
                m.SetFloat("_Smoothness", 0.55f);
                m.SetColor("_RimColor", new Color(0.10f, 0.09f, 0.14f, 1f));
                m.SetFloat("_RimPower", 5f);
                m.SetFloat("_CoreGlow", 1.0f);
                break;
            case "AF_Core": // oz rengi HDR isima
                m.SetColor("_BaseColor", new Color(core.r * 0.5f, core.g * 0.5f, core.b * 0.5f, 1f));
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Smoothness", 0.6f);
                m.SetColor("_RimColor", core * 0.6f);
                m.SetFloat("_RimPower", 2f);
                m.SetFloat("_CoreGlow", CoreGlowFor(w));
                break;
            case "AF_Trim": // soluk pirinc
                m.SetColor("_BaseColor", new Color(0.60f, 0.50f, 0.32f, 1f));
                m.SetFloat("_Metallic", 1f);
                m.SetFloat("_Smoothness", 0.6f);
                m.SetColor("_RimColor", new Color(0.12f, 0.10f, 0.06f, 1f));
                m.SetFloat("_RimPower", 5f);
                m.SetFloat("_CoreGlow", 0.8f);
                break;
            case "AF_Wrap": // koyu deri
                m.SetColor("_BaseColor", new Color(0.09f, 0.055f, 0.045f, 1f));
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Smoothness", 0.3f);
                m.SetColor("_RimColor", new Color(0.05f, 0.03f, 0.03f, 1f));
                m.SetFloat("_RimPower", 6f);
                m.SetFloat("_CoreGlow", 0.5f);
                break;
            case "AF_Crystal": // yari isiyan oz rengi
                m.SetColor("_BaseColor", new Color(core.r * 0.3f, core.g * 0.3f, core.b * 0.3f, 1f));
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Smoothness", 0.95f);
                m.SetColor("_RimColor", core * 0.9f);
                m.SetFloat("_RimPower", 2.5f);
                m.SetFloat("_CoreGlow", 1.4f);
                break;
        }
    }

    /// <summary>
    /// Silah FBX ayarlari: 1 birim = 1 m (dosya olcegi; Hero.fbx ile ayni), animasyon/iskelet yok, ag sikistirma kapali,
    /// koşe kaynagi aynen (kaynasma ve ikincil UV uretimi kapali: UV2 = TEXCOORD1 kirilma verisidir), malzemeler adla
    /// koprünun &lt;id&gt;_&lt;yuva&gt;.mat dosyalarina yeniden eslenir. Degisiklik varsa yeniden ice aktarir.
    /// overrideScale &gt; 0 ise globalScale olarak yazilir.
    /// </summary>
    private static void ConfigureWeaponImporter(PartManifest p, Dictionary<string, Material> mats, float overrideScale, BridgeLog log)
    {
        var mi = AssetImporter.GetAtPath(p.fbxPath) as ModelImporter;
        if (mi == null) { log.Error($"{p.fbxPath}: ModelImporter yok"); return; }
        bool changed = false;
        void Set<T>(T current, T wanted, Action<T> apply)
        {
            if (EqualityComparer<T>.Default.Equals(current, wanted)) return;
            apply(wanted);
            changed = true;
        }

        if (overrideScale > 0f) Set(mi.globalScale, overrideScale, v => mi.globalScale = v);
        Set(mi.useFileScale, true, v => mi.useFileScale = v);
        Set(mi.importCameras, false, v => mi.importCameras = v);
        Set(mi.importLights, false, v => mi.importLights = v);
        Set(mi.importVisibility, false, v => mi.importVisibility = v);
        Set(mi.importBlendShapes, false, v => mi.importBlendShapes = v);
        Set(mi.animationType, ModelImporterAnimationType.None, v => mi.animationType = v);
        Set(mi.importAnimation, false, v => mi.importAnimation = v);
        Set(mi.meshCompression, ModelImporterMeshCompression.Off, v => mi.meshCompression = v);
        Set(mi.isReadable, true, v => mi.isReadable = v); // denetim kose rengini okur; ag kucuk
        Set(mi.weldVertices, false, v => mi.weldVertices = v);
        Set(mi.generateSecondaryUV, false, v => mi.generateSecondaryUV = v);
        Set(mi.importNormals, ModelImporterNormals.Import, v => mi.importNormals = v);
        Set(mi.importTangents, ModelImporterTangents.None, v => mi.importTangents = v);
        Set(mi.materialImportMode, ModelImporterMaterialImportMode.ImportStandard, v => mi.materialImportMode = v);
        Set(mi.materialLocation, ModelImporterMaterialLocation.InPrefab, v => mi.materialLocation = v);

        Dictionary<AssetImporter.SourceAssetIdentifier, UnityEngine.Object> map = mi.GetExternalObjectMap();
        foreach (var kv in mats)
        {
            if (kv.Value == null) continue;
            var key = new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key);
            if (map.TryGetValue(key, out UnityEngine.Object existing) && existing == kv.Value) continue;
            if (map.ContainsKey(key)) mi.RemoveRemap(key);
            mi.AddRemap(key, kv.Value);
            changed = true;
        }

        if (changed)
        {
            mi.SaveAndReimport();
            log.Info($"ice aktarma ayarlari yazildi: {p.fbxPath}");
        }
    }

    /// <summary>
    /// Cerceve bos nesnesi: once tam ad, yoksa Blender'in tekrar son ekiyle ("Grip.001", "Grip_001", "Grip 1").
    /// "GripOff" aranirken "Grip" ile, "Grip" aranirken "GripOff" ile karismaz (son ek yalniz rakam olabilir).
    /// rename acikken bulunan nesnenin adi sozlesme adina cevrilir.
    /// </summary>
    private static Transform FindFrame(Transform root, string frameName, bool rename)
    {
        Transform exact = HeroWeaponSocket.FindDeep(root, frameName);
        if (exact != null) return exact;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            if (n.Length <= frameName.Length || !n.StartsWith(frameName, StringComparison.Ordinal)) continue;
            string rest = n.Substring(frameName.Length).TrimStart('.', '_', ' ');
            if (rest.Length == 0 || !rest.All(char.IsDigit)) continue;
            if (rename) t.name = frameName;
            return t;
        }
        return null;
    }

    /// <summary>
    /// Dilimin V2 silahlari (tb.weapon.manifest/2, yalniz Art/Generated/WeaponsV2). V1 dokunulmazligi (sozlesme 4b):
    /// FBX ayarlari V2 dosyalarinin kendi .meta'sina, malzeme/prefab/katalog yalniz AstralSlice altina yazilir; ortak
    /// katalog yalniz OKUNUR (soketler, klip listesi ve ad eslesmesi ondan kopyalanir). V2 silahi yoksa kopya V1
    /// prefab'larini gosterir ve rapora yazilir.
    /// </summary>
    private const string WeaponsV2Root = "Assets/_Project/Art/Generated/WeaponsV2";

    public static WeaponVisualCatalogSO BuildSliceWeapons(string root, List<string> errors, List<object> report)
    {
        var shared = AssetDatabase.LoadAssetAtPath<WeaponVisualCatalogSO>(CatalogPath);
        if (shared == null)
        {
            errors.Add("ortak silah katalogu yok: " + CatalogPath);
            return null;
        }
        string catalogPath = root + "/Data/SliceWeaponCatalog.asset";
        string prefabFolder = root + "/Prefabs/Weapons";
        VfxTextures.EnsureFolder(prefabFolder);
        var catalog = AssetDatabase.LoadAssetAtPath<WeaponVisualCatalogSO>(catalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<WeaponVisualCatalogSO>();
            AssetDatabase.CreateAsset(catalog, catalogPath);
        }
        EditorUtility.CopySerialized(shared, catalog);
        catalog.name = Path.GetFileNameWithoutExtension(catalogPath);

        var log = new BridgeLog();
        Scene preview = EditorSceneManager.NewPreviewScene();
        try
        {
            List<WeaponManifest> v2 = LoadWeaponManifests(log, WeaponsV2Root);
            if (v2.Count == 0) report.Add("WeaponsV2 bos: dilim V1 silah gorsellerini gosteriyor");
            foreach (WeaponManifest w in v2)
            {
                var manifest = (Dictionary<string, object>)Json.Parse(File.ReadAllText(w.path));
                if (Json.Str(manifest, "schema") != "tb.weapon.manifest/2")
                {
                    errors.Add(w.path + ": sema tb.weapon.manifest/2 degil");
                    continue;
                }
                var row = new Dictionary<string, object>
                {
                    ["id"] = w.id, ["family"] = Json.Str(manifest, "family"), ["vfxProfile"] = Json.Str(manifest, "vfxProfile")
                };
                report.Add(row);
                WeaponVisualCatalogSO.Entry entry = catalog.FindById(w.id);
                if (entry == null)
                    entry = SliceOnlyEntry(w, catalog, log, row);
                if (entry == null)
                {
                    errors.Add(w.id + ": ortak katalogda giris yok ve dilim girisi kurulamadi");
                    continue;
                }

                var materials = new Dictionary<string, Material>();
                foreach (object item in Json.List(manifest, "materials"))
                {
                    if (!(item is Dictionary<string, object> record)) continue;
                    string slot = Json.Str(record, "slot");
                    var warnings = new List<string>();
                    materials[slot] = VfxMaterialBinder.Build(record, w.folder, $"{root}/Materials/Weapons/{w.id}/M_{slot}.mat", warnings);
                    foreach (string warning in warnings) errors.Add($"{w.id}/{slot}: {warning}");
                }
                // Aynali yuzlerin UV'si U+1'dedir: sarma Repeat degilse bozulur.
                foreach (Texture texture in materials.Values.SelectMany(m => m.GetTexturePropertyNames().Select(m.GetTexture)).Where(t => t != null).Distinct())
                    if (AssetDatabase.GetAssetPath(texture).StartsWith(w.folder, StringComparison.Ordinal) && texture.wrapMode != TextureWrapMode.Repeat)
                        errors.Add($"{w.id}: {texture.name} sarma modu Repeat degil ({texture.wrapMode})");

                GameObject main = null, off = null;
                foreach (PartManifest p in w.parts)
                {
                    var importer = AssetImporter.GetAtPath(p.fbxPath) as ModelImporter;
                    if (importer == null)
                    {
                        errors.Add("FBX yok: " + p.fbxPath);
                        continue;
                    }
                    ConfigureWeaponImporter(p, materials, 0f, log); // remap dogrudan dilim malzemelerine (V2 .meta)
                    if (importer.importTangents != ModelImporterTangents.CalculateMikk)
                    {
                        importer.importTangents = ModelImporterTangents.CalculateMikk; // V2 normal haritasi tanjant ister
                        importer.SaveAndReimport();
                    }
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(p.fbxPath);
                    float measured = FrameDistance(model.transform, "Grip", "BladeTip");
                    float expected = p.frames.TryGetValue("Grip", out Vector3 g) && p.frames.TryGetValue("BladeTip", out Vector3 t)
                        ? Vector3.Distance(g, t) : -1f;
                    row["reach_" + p.role] = new Dictionary<string, object> { ["unityM"] = measured, ["manifestM"] = expected };
                    if (expected > 0f && Mathf.Abs(measured / expected - 1f) > ScaleTolerance)
                        errors.Add($"{w.id}/{p.role}: olcek sapmasi (Unity {measured:F3} m, manifest {expected:F3} m)");

                    GameObject prefab = BuildWeaponPrefab(w, p, model, preview, log, out Vector3 edge, out Vector3 flat, out Vector3 along,
                        prefabFolder, materials);
                    if (prefab == null) continue;
                    if (p.role == "off") off = prefab;
                    else main = prefab;
                    foreach (Material m in materials.Values)
                    {
                        m.SetVector("_AxisEdge", edge);
                        m.SetVector("_AxisFlat", flat);
                        m.SetVector("_AxisAlong", along);
                        EditorUtility.SetDirty(m);
                    }
                }
                if (main == null) errors.Add(w.id + ": ana prefab uretilemedi");
                else
                {
                    entry.mainPrefab = main;
                    entry.offPrefab = off;
                }
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
        errors.AddRange(log.errors);
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        return catalog;
    }

    /// <summary>
    /// Yalniz V2'de olan silah (V1 karsiligi yok, ortak katalogda giris yok): giris yalniz DILIM kopyasina eklenir, ortak
    /// katalog degismez. Ad eslesmesi icin Weapon_Gen_&lt;id&gt; yoksa tur sablonundan uretilir (WeaponDatabase'e eklenmez).
    /// Sablonun turu farkliysa kombo adimlari ve olcu kaliplari bosaltilir: oyun bu turun kod varsayilanlarini
    /// (WeaponComboDefaults / OlcuDefaults) kullanir; V2 klipleri de o varsayilanlardan uretildi.
    /// </summary>
    private static WeaponVisualCatalogSO.Entry SliceOnlyEntry(WeaponManifest w, WeaponVisualCatalogSO catalog, BridgeLog log,
        Dictionary<string, object> row)
    {
        if (w.weaponType == WeaponType.Unknown) return null;
        // Eski kosularda V1 klasorune yazilmis kopya varsa GUID korunarak V2 klasorune tasinir.
        EnsureFolder(WeaponSOFolderV2);
        string oldPath = $"{WeaponSOFolder}/Weapon_Gen_{w.id}.asset", newPath = $"{WeaponSOFolderV2}/Weapon_Gen_{w.id}.asset";
        if (AssetDatabase.LoadAssetAtPath<WeaponSO>(newPath) == null && AssetDatabase.LoadAssetAtPath<WeaponSO>(oldPath) != null)
        {
            string moveError = AssetDatabase.MoveAsset(oldPath, newPath);
            if (!string.IsNullOrEmpty(moveError)) log.Warn($"{w.id}: WeaponSO V2 klasorune tasinamadi: {moveError}");
        }
        Dictionary<string, WeaponSO> generated = GenerateWeaponSOs(new List<WeaponManifest> { w }, null, log, WeaponSOFolderV2);
        if (!generated.TryGetValue(w.id, out WeaponSO so) || so == null) return null;
        string templateName = WeaponTemplates.TryGetValue(w.weaponType, out string t) ? t : "Weapon_Starter";
        var template = AssetDatabase.LoadAssetAtPath<WeaponSO>($"{WeaponTemplateFolder}/{templateName}.asset");
        if (template != null && template.weaponType != w.weaponType
            && ((so.comboSteps != null && so.comboSteps.Length > 0) || (so.patterns != null && so.patterns.Length > 0)))
        {
            so.comboSteps = new ComboStepData[0];
            so.patterns = new ComboPattern[0];
            EditorUtility.SetDirty(so);
            log.Info($"{so.name}: sablon {templateName} baska turdan; kombo ve olcu kaliplari {w.weaponType} varsayilanlarina birakildi");
        }
        var entry = new WeaponVisualCatalogSO.Entry
        {
            weaponId = w.id, displayName = w.displayName, weaponType = w.weaponType, animationKey = w.animationKey,
            hands = Mathf.Clamp(w.hands, 1, 2), rarity = Mathf.Clamp(w.rarity, 1, 5),
            weaponName = string.IsNullOrEmpty(w.weaponName) ? so.weaponName : w.weaponName, typeDefault = false
        };
        catalog.entries.Add(entry);
        row["sliceOnly"] = true;
        row["weaponSO"] = AssetDatabase.GetAssetPath(so);
        return entry;
    }

    private static float FrameDistance(Transform root, string a, string b)
    {
        Transform ta = FindFrame(root, a, false), tb = FindFrame(root, b, false);
        if (ta == null || tb == null) return -1f;
        return Vector3.Distance(root.InverseTransformPoint(ta.position), root.InverseTransformPoint(tb.position));
    }

    /// <summary>
    /// Prefab: kok "WPN_&lt;id&gt;_&lt;rol&gt;" Grip noktasinda; +z = BladeTip - Grip, +x = (EdgeRef - BladeBase) z'ye diklestirilmis,
    /// y = cross(z, x). Model (FBX ic ice prefab ornegi) cocuk olarak bu cerceveye hizalanir. Kokte WeaponVisual.
    /// Cikti eksenleri: TempoBlade/AstralWeapon _AxisEdge/_AxisFlat/_AxisAlong (agin nesne uzayinda, 1 m silah cercevesi
    /// birim vektorunun karsiligi).
    /// </summary>
    private static GameObject BuildWeaponPrefab(WeaponManifest w, PartManifest p, GameObject model, Scene preview, BridgeLog log,
        out Vector3 axEdge, out Vector3 axFlat, out Vector3 axAlong, string folder = null, Dictionary<string, Material> slots = null)
    {
        axEdge = Vector3.right; axFlat = Vector3.up; axAlong = Vector3.forward;
        string tag = $"{w.id}/{p.role}";

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, preview);
        if (instance == null) { log.Error($"{tag}: model ornegi kurulamadi"); return null; }
        var root = new GameObject($"WPN_{w.id}_{p.role}");
        SceneManager.MoveGameObjectToScene(root, preview);
        try
        {
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            instance.transform.localScale = Vector3.one;

            // Blender ayni adi ikinci kez kullaninca ".001" ekler (cift silahin off parcasi: "Grip.001"). Cerceve nesneleri
            // son eke bakmadan bulunur ve prefab orneginde sozlesme adina cevrilir (calisma ani adla arar).
            Transform grip = FindFrame(instance.transform, "Grip", true);
            Transform bladeBase = FindFrame(instance.transform, "BladeBase", true);
            Transform tip = FindFrame(instance.transform, "BladeTip", true);
            Transform edgeRef = FindFrame(instance.transform, "EdgeRef", true);
            Transform gripOff = FindFrame(instance.transform, "GripOff", true);
            if (grip == null || bladeBase == null || tip == null || edgeRef == null)
            {
                log.Error($"{tag}: FBX'te cerceve bos nesneleri eksik (Grip/BladeBase/BladeTip/EdgeRef)");
                return null;
            }
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            MeshFilter mf = instance.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.sharedMesh != null);
            if (renderers.Length == 0 || mf == null) { log.Error($"{tag}: FBX'te ag yok"); return null; }

            // Cerceve (model uzayinda; ornek kimlik dönüsumunde oldugu icin dunya = model).
            Vector3 g = grip.position;
            Vector3 z = tip.position - g;
            if (z.sqrMagnitude < 1e-8f) { log.Error($"{tag}: Grip ve BladeTip ayni noktada"); return null; }
            z.Normalize();
            Vector3 x = Vector3.ProjectOnPlane(edgeRef.position - bladeBase.position, z);
            if (x.sqrMagnitude < 1e-10f) { log.Error($"{tag}: EdgeRef bicak ekseni uzerinde; kenar yonu yok"); return null; }
            x.Normalize();
            Quaternion frame = Quaternion.LookRotation(z, Vector3.Cross(z, x));

            instance.transform.SetParent(root.transform, false);
            Quaternion inv = Quaternion.Inverse(frame);
            instance.transform.localRotation = inv;
            instance.transform.localPosition = inv * (-g);

            // Shader eksenleri: Blender silah cercevesinden (manifest) Unity'ye dogrusal donusum. Blender sag el, Unity sol el:
            // FBX aktarimi bir yansima icerir (det -1), bu yuzden ucuncu eksen -(a x b) olarak tasinir (sozlesme bolum 0.3).
            if (!SolveBlenderToUnity(p, grip, bladeBase, edgeRef, instance.transform, out Matrix4x4 m, out string why))
                log.Warn($"{tag}: eksen cozumu yaklasik ({why}); prefab cercevesi kullanildi.");
            Transform meshT = mf.transform;
            Vector3 eW = m.MultiplyVector(Vector3.right), fW = m.MultiplyVector(Vector3.up), aW = m.MultiplyVector(Vector3.forward);
            // m model (instance) uzayina gore; once dunyaya, sonra agin nesne uzayina (olcek dahil).
            axEdge = meshT.InverseTransformVector(instance.transform.TransformVector(eW));
            axFlat = meshT.InverseTransformVector(instance.transform.TransformVector(fW));
            axAlong = meshT.InverseTransformVector(instance.transform.TransformVector(aW));

            // Dilim: yalniz bu prefab'da yuva malzemeleri degisir; FBX'in ortak eslemesi aynen kalir.
            if (slots != null)
            {
                foreach (Renderer r in renderers)
                {
                    Material[] shared = r.sharedMaterials;
                    for (int k = 0; k < shared.Length; k++)
                    {
                        string current = shared[k] != null ? shared[k].name : "";
                        string slot = slots.Keys.FirstOrDefault(s => current == s || current == "M_" + s || current.EndsWith("_" + s, StringComparison.Ordinal));
                        if (slot == null) log.Error($"{tag}: yuva malzemesi eslenemedi ({current})");
                        else shared[k] = slots[slot];
                    }
                    r.sharedMaterials = shared;
                }
            }

            var visual = root.AddComponent<WeaponVisual>();
            visual.weaponId = w.id;
            visual.role = p.role;
            visual.bladeBase = bladeBase;
            visual.bladeTip = tip;
            visual.gripOff = gripOff;
            visual.renderers = renderers;

            string path = $"{folder ?? PrefabFolder}/WPN_{w.id}_{p.role}.prefab";
            bool existed = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
            if (!success || saved == null) { log.Error($"{tag}: prefab kaydedilemedi: {path}"); return null; }
            if (!existed) Undo.RegisterCreatedObjectUndo(saved, "Asset Studio prefab");
            log.Info($"prefab {(existed ? "guncellendi" : "olusturuldu")}: {path}");
            return saved;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            if (instance != null) UnityEngine.Object.DestroyImmediate(instance);
        }
    }

    /// <summary>
    /// Manifest cerceve noktalarindan (Blender, metre) model uzayindaki karsiliklarina dogrusal donusum M: v_unity = M v_blender.
    /// Taban: a = BladeBase - Grip, b = EdgeRef - BladeBase, c = a x b (Blender) / -(A x B) (Unity, yansima).
    /// </summary>
    private static bool SolveBlenderToUnity(PartManifest p, Transform grip, Transform bladeBase, Transform edgeRef, Transform modelRoot,
        out Matrix4x4 m, out string why)
    {
        m = Matrix4x4.identity;
        why = "";
        Vector3 gu = modelRoot.InverseTransformPoint(grip.position);
        Vector3 bu = modelRoot.InverseTransformPoint(bladeBase.position);
        Vector3 eu = modelRoot.InverseTransformPoint(edgeRef.position);
        Vector3 A = bu - gu, B = eu - bu;

        if (!p.frames.TryGetValue("Grip", out Vector3 gb) || !p.frames.TryGetValue("BladeBase", out Vector3 bb) || !p.frames.TryGetValue("EdgeRef", out Vector3 eb))
        {
            why = "manifestte frames eksik";
            return FallbackFrame(A, B, out m);
        }
        Vector3 a = bb - gb, b = eb - bb;
        Vector3 c = Vector3.Cross(a, b);
        Vector3 C = -Vector3.Cross(A, B);
        if (c.sqrMagnitude < 1e-12f || C.sqrMagnitude < 1e-12f)
        {
            why = "cerceve noktalari dogrusal";
            return FallbackFrame(A, B, out m);
        }
        var bm = new Matrix4x4(a, b, c, new Vector4(0, 0, 0, 1));
        var um = new Matrix4x4(A, B, C, new Vector4(0, 0, 0, 1));
        if (Mathf.Abs(bm.determinant) < 1e-12f) { why = "tekil taban"; return FallbackFrame(A, B, out m); }
        m = um * bm.inverse;
        return true;
    }

    private static bool FallbackFrame(Vector3 along, Vector3 edge, out Matrix4x4 m)
    {
        Vector3 z = along.sqrMagnitude > 1e-12f ? along.normalized : Vector3.forward;
        Vector3 x = Vector3.ProjectOnPlane(edge, z);
        x = x.sqrMagnitude > 1e-12f ? x.normalized : Vector3.right;
        Vector3 y = -Vector3.Cross(z, x);
        m = new Matrix4x4(x, y, z, new Vector4(0, 0, 0, 1));
        return false;
    }

    // ---------------------------------------------------- kahraman soketleri

    private static void MeasureHeroSockets(WeaponVisualCatalogSO catalog, Scene preview, BridgeLog log)
    {
        var hero = AssetDatabase.LoadAssetAtPath<GameObject>(HeroFbxPath);
        if (hero == null) { log.Warn($"{HeroFbxPath} yok; soketler olculmedi."); return; }
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(hero, preview);
        try
        {
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (!HeroWeaponSocket.MeasureSockets(inst.transform, out Pose right, out Pose left, out string note))
            {
                log.Warn("soket olcumu basarisiz: " + note);
                return;
            }
            Undo.RecordObject(catalog, "Asset Studio katalog");
            catalog.rightLocalPosition = right.position;
            catalog.rightLocalRotation = right.rotation;
            catalog.leftLocalPosition = left.position;
            catalog.leftLocalRotation = left.rotation;
            catalog.socketsMeasured = true;
            catalog.socketNote = $"{HeroFbxPath}; {note}; {DateTime.Now:yyyy-MM-dd HH:mm}";
            EditorUtility.SetDirty(catalog);
            log.socketsMeasured = true;
            log.Info("soketler olculdu: " + note);
        }
        finally
        {
            if (inst != null) UnityEngine.Object.DestroyImmediate(inst);
        }
    }

    // ---------------------------------------------------- katalog

    private static WeaponVisualCatalogSO LoadOrCreateCatalog()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<WeaponVisualCatalogSO>(CatalogPath);
        if (catalog != null) return catalog;
        catalog = ScriptableObject.CreateInstance<WeaponVisualCatalogSO>();
        AssetDatabase.CreateAsset(catalog, CatalogPath);
        Undo.RegisterCreatedObjectUndo(catalog, "Asset Studio katalog");
        return catalog;
    }

    private static void UpdateCatalog(WeaponVisualCatalogSO catalog, List<WeaponManifest> weapons,
        Dictionary<string, (GameObject main, GameObject off)> prefabs, Dictionary<string, WeaponSO> generated, BridgeLog log)
    {
        Undo.RecordObject(catalog, "Asset Studio katalog");
        bool usedPrototypeTable = false;
        foreach (WeaponManifest w in weapons)
        {
            if (!prefabs.TryGetValue(w.id, out var pf) || pf.main == null) continue;
            WeaponVisualCatalogSO.Entry e = catalog.FindById(w.id);
            if (e == null) catalog.entries.Add(e = new WeaponVisualCatalogSO.Entry { weaponId = w.id });
            e.displayName = w.displayName;
            e.weaponType = w.weaponType;
            e.mainPrefab = pf.main;
            e.offPrefab = pf.off;
            e.animationKey = w.animationKey;
            e.hands = Mathf.Clamp(w.hands, 1, 2);
            e.rarity = Mathf.Clamp(w.rarity, 1, 5);

            // Ad eslesmesi: manifest > uretilen WeaponSO > var olan (elle girilmis) deger.
            if (!string.IsNullOrEmpty(w.weaponName)) e.weaponName = w.weaponName;
            else if (generated.TryGetValue(w.id, out WeaponSO so) && so != null) e.weaponName = so.weaponName;

            if (w.typeDefault.HasValue) e.typeDefault = w.typeDefault.Value;
            else
            {
                e.typeDefault = PrototypeTypeDefaults.TryGetValue(w.weaponType, out string protoId) && protoId == w.id;
                usedPrototypeTable = true;
            }
        }

        // Tur basina tek varsayilan.
        foreach (var group in catalog.entries.Where(x => x != null && x.typeDefault).GroupBy(x => x.weaponType))
        {
            var list = group.ToList();
            for (int i = 1; i < list.Count; i++)
            {
                list[i].typeDefault = false;
                log.Warn($"{group.Key}: birden cok tur varsayilani; {list[0].weaponId} kaldi, {list[i].weaponId} kapatildi.");
            }
        }
        foreach (var e in catalog.entries.Where(x => x != null && x.mainPrefab == null))
            log.Warn($"katalog girisi {e.weaponId}: prefab yok (manifest silinmis olabilir); giris korunuyor, eslesmez.");
        if (usedPrototypeTable)
            log.Info("tur varsayilani icin kopru prototip tablosu kullanildi (manifestte typeDefault yok): " +
                     string.Join(", ", PrototypeTypeDefaults.Select(kv => $"{kv.Key}={kv.Value}")));
        // Anahtar kullanicinindir: koprü yalniz okur.
        log.Info(catalog.applyTypeDefaults
            ? "applyTypeDefaults ACIK: tur varsayilanlari mevcut silahlara uygulanir (kullanici acmis; koprü degistirmedi)."
            : "applyTypeDefaults KAPALI: yeni gorseli yalniz adi eslesen silahlar alir; mevcut silahlar eski kilici gosterir.");

        EditorUtility.SetDirty(catalog);
    }

    // ---------------------------------------------------- hamle klipleri

    private static void ImportMoves(List<MoveManifest> moves, WeaponVisualCatalogSO catalog, BridgeLog log)
    {
        // Studyo klip listesi her calismada bastan kurulur (silinen manifestin klibi listeden duser).
        var studioClips = new List<AnimationClip>();
        try
        {
            ImportMovesCore(moves, studioClips, log);
        }
        finally
        {
            if (catalog != null)
            {
                Undo.RecordObject(catalog, "Asset Studio katalog");
                catalog.studioClips = studioClips;
                EditorUtility.SetDirty(catalog);
            }
        }
    }

    private static void ImportMovesCore(List<MoveManifest> moves, List<AnimationClip> studioClips, BridgeLog log)
    {
        if (moves.Count == 0) return;
        Avatar heroAvatar = HeroAnimationImporter.LoadHeroAvatar();
        if (heroAvatar == null) log.Warn("Hero.fbx'te gecerli Humanoid avatar yok; klipler kendi avatarini kurar.");

        EnsureFolder(SetFolder);
        var library = AssetDatabase.LoadAssetAtPath<CombatAnimationLibrarySO>(LibraryPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<CombatAnimationLibrarySO>();
            AssetDatabase.CreateAsset(library, LibraryPath);
            Undo.RegisterCreatedObjectUndo(library, "Dovus animasyon kutuphanesi");
        }
        Undo.RecordObject(library, "Dovus animasyon kutuphanesi");

        foreach (MoveManifest mv in moves)
        {
            string tag = mv.clip;
            if (!File.Exists(mv.FbxPath)) { log.Error($"{tag}: klip FBX'i yok: {mv.FbxPath}"); continue; }
            if (!mv.motionOk) { log.Error($"{tag}: bilinmeyen motion"); continue; }

            // Avatar: HeroAnimationImporter yan dosyayi gorur ve Hero.fbx avatarini kopyalar. Yan dosya FBX'ten sonra
            // geldiyse ayar eski kalmis olabilir: yeniden ice aktar.
            // Ayar .meta'ya da yazilir (on isleyicinin ice aktarma anindaki ayariyla ayni; denetim .meta'dan okur).
            var mi = AssetImporter.GetAtPath(mv.FbxPath) as ModelImporter;
            if (mi != null && heroAvatar != null && (mi.animationType != ModelImporterAnimationType.Human || mi.sourceAvatar != heroAvatar || !mi.preserveHierarchy))
            {
                // preserveHierarchy: klip FBX'inde tek ust nesne (Human.rig) var; Unity onu dosya kokuyle birlestirir ve
                // Hero.fbx avatariyla hiyerarsi uyusmaz ("Parent for 'mixamorig:Hips' differs"). Acikken Human.rig korunur.
                mi.preserveHierarchy = true;
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                mi.sourceAvatar = heroAvatar;
                mi.SaveAndReimport();
            }

            AnimationClip clip = LoadClip(mv.FbxPath);
            if (clip == null) { log.Error($"{tag}: FBX'te animasyon klibi yok"); continue; }

            // Klip ayarlari on isleyiciden gelir (.meta'ya yazilmaz). On isleyici kodu klipten sonra degistiyse klip eski
            // ayarla kalmis olabilir: yatay kok konumu poza islenmemisse zorla yeniden ice aktar.
            if (!AnimationUtility.GetAnimationClipSettings(clip).loopBlendPositionXZ)
            {
                AssetDatabase.ImportAsset(mv.FbxPath, ImportAssetOptions.ForceUpdate);
                clip = LoadClip(mv.FbxPath);
                if (clip == null) { log.Error($"{tag}: yeniden ice aktarmadan sonra klip yok"); continue; }
                log.Info($"{tag}: klip ayarlari eskiydi; yeniden ice aktarildi.");
            }

            CombatAnimationSetSO set;
            if (mv.layer == "common") set = EnsureDefaultHeroSet(library);
            else
            {
                if (mv.weaponType == WeaponType.Unknown) { log.Error($"{tag}: weaponType bilinmiyor ({mv.weaponTypeName})"); continue; }
                set = EnsureTypeHeroSet(library, mv.weaponType, log);
            }

            Undo.RecordObject(set, "Dovus animasyon seti");
            float impact = mv.impactNormalized > 0f ? mv.impactNormalized
                : (mv.windup + mv.active + mv.recovery > 0f ? mv.windup / (mv.windup + mv.active + mv.recovery) : 0.45f);
            string attackId = mv.layer == "weapon" ? AnimationKeyOf(mv) : "";
            AttackAnimationEntry entry = set.attacks.FirstOrDefault(a => a != null && a.clip == clip);
            if (entry == null) set.attacks.Insert(0, entry = new AttackAnimationEntry { clip = clip, speed = 1f });
            entry.motion = mv.motion;
            entry.attackId = attackId;
            entry.comboStep = mv.comboStep;
            entry.impactNormalized = Mathf.Clamp(impact, 0.05f, 0.95f);
            EditorUtility.SetDirty(set);
            if (!studioClips.Contains(clip)) studioClips.Add(clip);
            log.clips++;
            log.Info($"klip kaydedildi: {clip.name} -> {set.name} (motion {mv.motion}, attackId '{attackId}', adim {mv.comboStep}, darbe {entry.impactNormalized:F3})");
        }
        EditorUtility.SetDirty(library);
    }

    /// <summary>Bireysel klibin attackId'si: dosya adinin son parcasi (sozlesme bolum 4 ad kurali).</summary>
    private static string AnimationKeyOf(MoveManifest mv)
    {
        if (!string.IsNullOrEmpty(mv.animationKey)) return mv.animationKey;
        int i = mv.clip.LastIndexOf('_');
        return i >= 0 && i < mv.clip.Length - 1 ? mv.clip.Substring(i + 1) : "";
    }

    private static AnimationClip LoadClip(string fbxPath) =>
        AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));

    private static CombatAnimationSetSO EnsureDefaultHeroSet(CombatAnimationLibrarySO library)
    {
        if (library.defaultHeroSet != null) return library.defaultHeroSet;
        string path = $"{SetFolder}/HeroSet_Default.asset";
        var set = AssetDatabase.LoadAssetAtPath<CombatAnimationSetSO>(path);
        if (set == null)
        {
            set = ScriptableObject.CreateInstance<CombatAnimationSetSO>();
            set.label = "Kahraman: varsayilan (tek elli kilic klipleri)";
            AssetDatabase.CreateAsset(set, path);
            Undo.RegisterCreatedObjectUndo(set, "Dovus animasyon seti");
        }
        library.defaultHeroSet = set;
        return set;
    }

    /// <summary>
    /// HeroSet_&lt;Tur&gt; (CombatAnimationSetup ile ayni yol ve ad). Yoksa olusturulur, varsayilan setin klipleri de eklenir
    /// (menunun "kendi klipleri + varsayilan klipler" kurali) ve kutuphaneye baglanir.
    /// </summary>
    private static CombatAnimationSetSO EnsureTypeHeroSet(CombatAnimationLibrarySO library, WeaponType type, BridgeLog log)
    {
        WeaponAnimationBinding binding = library.heroSets.FirstOrDefault(b => b != null && b.weaponType == type);
        if (binding != null && binding.set != null) return binding.set;

        string path = $"{SetFolder}/HeroSet_{type}.asset";
        var set = AssetDatabase.LoadAssetAtPath<CombatAnimationSetSO>(path);
        if (set == null)
        {
            set = ScriptableObject.CreateInstance<CombatAnimationSetSO>();
            set.label = $"Kahraman: {type}";
            CombatAnimationSetSO def = library.defaultHeroSet;
            if (def != null)
            {
                foreach (var a in def.attacks.Where(a => a != null && a.clip != null))
                    set.attacks.Add(new AttackAnimationEntry { motion = a.motion, attackId = a.attackId, comboStep = a.comboStep, clip = a.clip, speed = a.speed, impactNormalized = a.impactNormalized });
                foreach (var r in def.reactions.Where(r => r != null && r.clip != null))
                    set.reactions.Add(new ReactionAnimationEntry { reaction = r.reaction, clip = r.clip, speed = r.speed, proceduralBlend = r.proceduralBlend });
            }
            AssetDatabase.CreateAsset(set, path);
            Undo.RegisterCreatedObjectUndo(set, "Dovus animasyon seti");
            log.Info($"set olusturuldu: {path} (varsayilan setten {set.attacks.Count} klip)");
        }

        library.heroSets.RemoveAll(b => b == null);
        if (binding == null) library.heroSets.Add(binding = new WeaponAnimationBinding { weaponType = type });
        binding.set = set;
        return set;
    }

    // ---------------------------------------------------- prototip WeaponSO

    private static Dictionary<string, WeaponSO> GenerateWeaponSOs(List<WeaponManifest> weapons, List<MoveManifest> moves, BridgeLog log,
        string folder = WeaponSOFolder)
    {
        var result = new Dictionary<string, WeaponSO>();
        EnsureFolder(folder);
        foreach (WeaponManifest w in weapons)
        {
            string path = $"{folder}/Weapon_Gen_{w.id}.asset";
            var so = AssetDatabase.LoadAssetAtPath<WeaponSO>(path);
            if (so == null)
            {
                string templateName = WeaponTemplates.TryGetValue(w.weaponType, out string t) ? t : "Weapon_Starter";
                var template = AssetDatabase.LoadAssetAtPath<WeaponSO>($"{WeaponTemplateFolder}/{templateName}.asset");
                if (template == null) { log.Warn($"{w.id}: sablon {templateName} yok; WeaponSO uretilmedi."); continue; }
                if (template.weaponType != w.weaponType)
                    log.Warn($"{w.id}: {w.weaponType} turu icin sablon yok; {templateName} ({template.weaponType}) kopyalandi, tur {w.weaponType} yapildi.");
                so = ScriptableObject.CreateInstance<WeaponSO>();
                EditorUtility.CopySerialized(template, so);
                so.name = $"Weapon_Gen_{w.id}";
                so.weaponName = string.IsNullOrEmpty(w.weaponName) ? w.displayName : w.weaponName;
                so.displayNameTr = w.displayName;
                so.weaponType = w.weaponType;
                AssetDatabase.CreateAsset(so, path);
                Undo.RegisterCreatedObjectUndo(so, "Asset Studio WeaponSO");
                log.Info($"WeaponSO olusturuldu: {path} (sablon {templateName}; WeaponDatabase'e eklenmedi)");
            }

            // Mekanik saat yetkilidir (sozlesme bolum 0.2): klibin "timing" degerleri klibin KENDI suresidir, oyun saati
            // degildir; "mechanics" blogu da oyun verisinden turetilmis bir kopyadir. Bu yuzden WeaponSO'nun kombo
            // adimlarina klipten hicbir zamanlama YAZILMAZ: prototip, tur sablonunun mekanigini aynen tasir.
            // Klip oyunda HeroAnimatorDriver'in hiz carpaniyla mekanik darbe anina hizalanir.
            result[w.id] = so;
            log.weaponSOs++;
        }
        return result;
    }

    // ------------------------------------------------------------------ denetim

    private class Check
    {
        public string name, value, limit, note;
        public bool ok;
    }

    private class Item
    {
        public string id, kind;
        public readonly List<Check> checks = new List<Check>();
        public bool Ok => checks.All(c => c.ok);
        public Check Add(string name, bool ok, object value = null, object limit = null, string note = null)
        {
            var c = new Check { name = name, ok = ok, value = Fmt(value), limit = Fmt(limit), note = note };
            checks.Add(c);
            return c;
        }
    }

    private static string Fmt(object o)
    {
        if (o == null) return null;
        if (o is float f) return f.ToString("0.####", CultureInfo.InvariantCulture);
        if (o is double d) return d.ToString("0.####", CultureInfo.InvariantCulture);
        return Convert.ToString(o, CultureInfo.InvariantCulture);
    }

    /// <summary>Prefab, cerceve, ucgen butcesi, malzeme, klip Humanoid gecerliligi, set kaydi. Raporu yazar; hepsi gectiyse true.</summary>
    public static bool ValidateAll(BridgeLog log, bool writeReport)
    {
        var items = new List<Item>();
        var weapons = LoadWeaponManifests(log);
        var moves = LoadMoveManifests(log);
        var catalog = AssetDatabase.LoadAssetAtPath<WeaponVisualCatalogSO>(CatalogPath);

        foreach (WeaponManifest w in weapons)
            foreach (PartManifest p in w.parts)
                items.Add(ValidatePart(w, p));

        var cat = new Item { id = "WeaponVisualCatalog", kind = "catalog" };
        cat.Add("exists", catalog != null, CatalogPath);
        if (catalog != null)
        {
            cat.Add("socketsMeasured", catalog.socketsMeasured, catalog.socketNote);
            foreach (WeaponManifest w in weapons)
            {
                var e = catalog.FindById(w.id);
                cat.Add($"entry:{w.id}", e != null && e.mainPrefab != null && (w.parts.All(p => p.role != "off") || e.offPrefab != null),
                    e == null ? "yok" : $"main={(e.mainPrefab != null ? e.mainPrefab.name : "-")}, off={(e.offPrefab != null ? e.offPrefab.name : "-")}, typeDefault={e.typeDefault}, weaponName='{e.weaponName}'");
            }
            var dupes = catalog.entries.Where(e => e != null && e.typeDefault).GroupBy(e => e.weaponType).Where(gr => gr.Count() > 1).Select(gr => gr.Key.ToString()).ToList();
            cat.Add("typeDefaultUnique", dupes.Count == 0, dupes.Count == 0 ? "tamam" : string.Join(",", dupes));
            // Bilgi (basarisizlik degil): anahtar kullanicinin kararidir. Kapaliyken mevcut silahlarin gorunusu degismez.
            cat.Add("applyTypeDefaults", true, catalog.applyTypeDefaults ? "ACIK" : "KAPALI", "varsayilan KAPALI",
                catalog.applyTypeDefaults ? "tur varsayilanlari mevcut silahlara uygulaniyor" : "yalniz ad eslesmesi; mevcut silahlar eski kilici gosterir");
            // Ad eslesmesi zinciri: uretilmis WeaponSO anahtara bagli olmadan kendi gorselini bulmali.
            foreach (WeaponManifest w in weapons)
            {
                var so = AssetDatabase.LoadAssetAtPath<WeaponSO>($"{WeaponSOFolder}/Weapon_Gen_{w.id}.asset");
                if (so == null) continue;
                WeaponVisualCatalogSO.Entry found = catalog.Find(so, out bool byType);
                cat.Add($"nameMatch:{w.id}", found != null && found.weaponId == w.id && !byType,
                    found == null ? "eslesmedi" : $"{found.weaponId} ({(byType ? "tur varsayilani" : "ad")})", w.id, $"Weapon_Gen_{w.id}.weaponName = '{so.weaponName}'");
            }
        }
        items.Add(cat);

        Avatar heroAvatar = HeroAnimationImporter.LoadHeroAvatar();
        var library = AssetDatabase.LoadAssetAtPath<CombatAnimationLibrarySO>(LibraryPath);
        foreach (MoveManifest mv in moves) items.Add(ValidateMove(mv, heroAvatar, library, catalog));

        bool ok = items.All(i => i.Ok) && log.errors.Count == 0;
        if (writeReport) WriteReport(items, log, ok);
        return ok;
    }

    private static Item ValidatePart(WeaponManifest w, PartManifest p)
    {
        var item = new Item { id = $"{w.id}_{p.role}", kind = "weapon" };
        string prefabPath = $"{PrefabFolder}/WPN_{w.id}_{p.role}.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        item.Add("prefab", prefab != null, prefabPath);
        if (prefab == null) return item;

        var visual = prefab.GetComponent<WeaponVisual>();
        item.Add("weaponVisual", visual != null && visual.bladeBase != null && visual.bladeTip != null && visual.renderers != null && visual.renderers.Length > 0,
            visual == null ? "yok" : $"renderer {visual.renderers?.Length ?? 0}");
        Transform root = prefab.transform;
        Transform grip = FindFrame(root, "Grip", false);
        Transform tip = FindFrame(root, "BladeTip", false);
        Transform bladeBase = FindFrame(root, "BladeBase", false);
        Transform edgeRef = FindFrame(root, "EdgeRef", false);
        if (grip != null && tip != null && bladeBase != null && edgeRef != null)
        {
            Vector3 g = root.InverseTransformPoint(grip.position);
            Vector3 t = root.InverseTransformPoint(tip.position);
            Vector3 e = root.InverseTransformPoint(edgeRef.position) - root.InverseTransformPoint(bladeBase.position);
            item.Add("gripAtRoot", g.magnitude < 0.001f, g.magnitude, 0.001f, "m");
            item.Add("tipOnPlusZ", t.z > 0f && new Vector2(t.x, t.y).magnitude < 0.001f, $"({t.x:F4},{t.y:F4},{t.z:F4})");
            item.Add("edgeOnPlusX", e.x > 0f && Mathf.Abs(e.y) < 0.001f, $"({e.x:F4},{e.y:F4},{e.z:F4})");
            if (p.frames.TryGetValue("Grip", out Vector3 gb) && p.frames.TryGetValue("BladeTip", out Vector3 tb))
            {
                float expected = Vector3.Distance(gb, tb), measured = (t - g).magnitude;
                item.Add("scale", expected > 0f && Mathf.Abs(measured / expected - 1f) <= ScaleTolerance, measured, expected, "Grip-BladeTip m (1 birim = 1 m)");
            }
        }
        else item.Add("frames", false, "Grip/BladeBase/BladeTip/EdgeRef eksik");

        MeshFilter mf = prefab.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.sharedMesh != null);
        Renderer rend = mf != null ? mf.GetComponent<Renderer>() : null;
        if (mf == null || rend == null) { item.Add("mesh", false, "yok"); return item; }
        Mesh mesh = mf.sharedMesh;
        long tris = 0;
        for (int s = 0; s < mesh.subMeshCount; s++) tris += (long)mesh.GetIndexCount(s) / 3;
        item.Add("triBudget", tris <= TriBudgetPerPart, tris, TriBudgetPerPart, p.tris > 0 ? $"manifest {p.tris}" : null);
        item.Add("vertexColor", mesh.HasVertexAttribute(VertexAttribute.Color), null, null, "R isima, G boy, B parca");
        item.Add("uv1Drift", mesh.HasVertexAttribute(VertexAttribute.TexCoord1), null, null, "UV1 = (kenar, yuz)");
        item.Add("uv2Drift", mesh.HasVertexAttribute(VertexAttribute.TexCoord2), null, null, "UV2 = (boy, faz)");

        Material[] mats = rend.sharedMaterials;
        item.Add("materialSlots", mats.Length <= MaxMaterialSlots && mats.Length == mesh.subMeshCount, mats.Length, MaxMaterialSlots);
        var wrong = mats.Where(m => m == null || m.shader == null || m.shader.name != ShaderName).Select(m => m == null ? "null" : m.name).ToList();
        item.Add("materialShader", wrong.Count == 0, wrong.Count == 0 ? ShaderName : string.Join(",", wrong));

        // Isima maskesi: AF_Core yuvasinin koselerinde R ortalamasi (maske yoksa oz parlamaz).
        int coreSlot = Array.FindIndex(mats, m => m != null && m.name.EndsWith("_AF_Core", StringComparison.Ordinal));
        if (coreSlot >= 0 && coreSlot < mesh.subMeshCount)
        {
            if (mesh.isReadable)
            {
                Color[] colors = mesh.colors;
                int[] idx = mesh.GetIndices(coreSlot);
                if (colors != null && colors.Length > 0 && idx.Length > 0)
                {
                    double sum = 0;
                    for (int i = 0; i < idx.Length; i++) sum += colors[idx[i]].r;
                    float mean = (float)(sum / idx.Length);
                    item.Add("coreGlowMask", mean > 0.5f, mean, 0.5f, "AF_Core kose rengi R ortalamasi");
                }
                else item.Add("coreGlowMask", false, "kose rengi yok");
            }
            else item.Add("coreGlowMask", true, null, null, "DOGRULANMADI: ag okunamaz (isReadable kapali)");
        }
        return item;
    }

    private static Item ValidateMove(MoveManifest mv, Avatar heroAvatar, CombatAnimationLibrarySO library, WeaponVisualCatalogSO catalog)
    {
        var item = new Item { id = mv.clip, kind = "move" };
        bool exists = File.Exists(mv.FbxPath);
        item.Add("fbx", exists, mv.FbxPath);
        if (!exists) return item;
        var mi = AssetImporter.GetAtPath(mv.FbxPath) as ModelImporter;
        item.Add("humanoid", mi != null && mi.animationType == ModelImporterAnimationType.Human, mi?.animationType.ToString());
        item.Add("avatarFromHero", heroAvatar != null && mi != null && mi.sourceAvatar == heroAvatar,
            mi?.avatarSetup.ToString(), "CopyFromOther(Hero.fbx)");
        Avatar own = AssetDatabase.LoadAllAssetsAtPath(mv.FbxPath).OfType<Avatar>().FirstOrDefault();
        Avatar used = mi != null && mi.sourceAvatar != null ? mi.sourceAvatar : own;
        item.Add("avatarValid", used != null && used.isValid && used.isHuman, used != null ? used.name : "yok");

        AnimationClip clip = LoadClip(mv.FbxPath);
        item.Add("clip", clip != null, clip != null ? clip.name : "yok");
        if (clip == null) return item;
        float expectedLen = mv.length > 0f ? mv.length : mv.windup + mv.active + mv.recovery;
        if (expectedLen > 0f)
        {
            float frame = clip.frameRate > 0f ? 1f / clip.frameRate : 1f / 30f;
            item.Add("length", Mathf.Abs(clip.length - expectedLen) <= frame * 1.5f, clip.length, expectedLen, "sn (+-1.5 kare)");
        }
        item.Add("humanMotion", clip.humanMotion, clip.humanMotion ? "Humanoid kas klibi" : "Generic", null, "Humanoid olmayan klip kahramana aktarilmaz");
        AnimationClipSettings cs = AnimationUtility.GetAnimationClipSettings(clip);
        item.Add("rootXZBaked", cs.loopBlendPositionXZ, cs.loopBlendPositionXZ ? "poza islenmis" : "kok hareketi", null,
            "kok hareketi oyunda uygulanmaz; islenmezse ayaklar kayar");

        item.Add("studioClipListed", catalog != null && catalog.IsStudioClip(clip), null, null,
            "katalog.studioClips: eski kilic gorunurken bu klip oynatilmaz");

        CombatAnimationSetSO set = null;
        if (library != null)
            set = mv.layer == "common" ? library.defaultHeroSet : library.heroSets.FirstOrDefault(b => b != null && b.weaponType == mv.weaponType)?.set;
        var entry = set != null ? set.attacks.FirstOrDefault(a => a != null && a.clip == clip) : null;
        string wantId = mv.layer == "weapon" ? AnimationKeyOf(mv) : "";
        item.Add("registered", entry != null && entry.motion == mv.motion && string.Equals(entry.attackId ?? "", wantId, StringComparison.OrdinalIgnoreCase)
                               && entry.comboStep == mv.comboStep,
            entry == null ? (set == null ? "set yok" : "kayit yok") : $"{set.name}: {entry.motion} '{entry.attackId}' adim {entry.comboStep}");
        if (entry != null)
        {
            if (mv.impactNormalized > 0f)
                item.Add("impactNormalized", Mathf.Abs(entry.impactNormalized - mv.impactNormalized) <= 0.005f, entry.impactNormalized, mv.impactNormalized, "set kaydi = manifest");
            if (mv.mechImpactTime > 0f)
            {
                // HeroAnimatorDriver.HandleAttack ile ayni hesap: darbe ani mekanik saate hizalanir, hiz 0.75-8 bandina kistirilir.
                float raw = clip.length * entry.impactNormalized / Mathf.Clamp(mv.mechImpactTime, 0.04f, 0.4f) * Mathf.Max(0.1f, entry.speed);
                item.Add("playbackSpeed", raw >= 0.75f && raw <= 8f, raw, "0.75-8", $"mekanik darbe ani {mv.mechImpactTime.ToString("0.###", CultureInfo.InvariantCulture)} sn; bant disinda klip hizalanamaz");
            }
        }
        return item;
    }

    private static void WriteReport(List<Item> items, BridgeLog log, bool ok)
    {
        var sb = new StringBuilder();
        sb.Append("{\n  \"schema\": \"tb.unity-import/1\",\n");
        sb.Append("  \"generatedAt\": ").Append(Json.Quote(DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture))).Append(",\n");
        sb.Append("  \"unity\": ").Append(Json.Quote(Application.unityVersion)).Append(",\n");
        sb.Append("  \"ok\": ").Append(ok ? "true" : "false").Append(",\n");
        sb.Append("  \"items\": [\n");
        for (int i = 0; i < items.Count; i++)
        {
            Item it = items[i];
            sb.Append("    { \"id\": ").Append(Json.Quote(it.id)).Append(", \"kind\": ").Append(Json.Quote(it.kind))
              .Append(", \"ok\": ").Append(it.Ok ? "true" : "false").Append(", \"checks\": [\n");
            for (int k = 0; k < it.checks.Count; k++)
            {
                Check c = it.checks[k];
                sb.Append("      { \"name\": ").Append(Json.Quote(c.name)).Append(", \"ok\": ").Append(c.ok ? "true" : "false")
                  .Append(", \"value\": ").Append(Json.Quote(c.value)).Append(", \"limit\": ").Append(Json.Quote(c.limit))
                  .Append(", \"note\": ").Append(Json.Quote(c.note)).Append(" }").Append(k < it.checks.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("    ] }").Append(i < items.Count - 1 ? ",\n" : "\n");
        }
        sb.Append("  ],\n");
        sb.Append("  \"errors\": ").Append(Json.Array(log.errors)).Append(",\n");
        sb.Append("  \"warnings\": ").Append(Json.Array(log.warnings)).Append("\n}\n");

        string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), ReportPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, sb.ToString(), new UTF8Encoding(false));
    }

    // ------------------------------------------------------------------ manifest okuma

    private static List<WeaponManifest> LoadWeaponManifests(BridgeLog log, string root0 = null)
    {
        var list = new List<WeaponManifest>();
        string weaponsRoot = root0 ?? WeaponsRoot;
        if (!Directory.Exists(weaponsRoot)) return list;
        foreach (string file in Directory.GetFiles(weaponsRoot, "*.weapon.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            string path = file.Replace('\\', '/');
            try
            {
                var root = Json.Parse(File.ReadAllText(path)) as Dictionary<string, object>;
                if (root == null) throw new Exception("kok nesne degil");
                var w = new WeaponManifest
                {
                    path = path,
                    folder = Path.GetDirectoryName(path).Replace('\\', '/'),
                    id = Json.Str(root, "id"),
                    displayName = Json.Str(root, "displayName"),
                    animationKey = Json.Str(root, "animationKey"),
                    weaponName = Json.Str(root, "weaponName"),
                    rarity = Json.Int(root, "rarity", 1),
                    hands = Json.Int(root, "hands", 1),
                    hasCombat = root.ContainsKey("combat"),
                };
                if (string.IsNullOrEmpty(w.id)) throw new Exception("id yok");
                if (string.IsNullOrEmpty(w.displayName)) w.displayName = w.id;
                if (!Enum.TryParse(Json.Str(root, "weaponType"), true, out w.weaponType)) log.Warn($"{w.id}: weaponType taninmadi ({Json.Str(root, "weaponType")})");
                if (root.TryGetValue("typeDefault", out object td) && td is bool tdb) w.typeDefault = tdb;
                if (root.TryGetValue("core", out object coreObj) && coreObj is Dictionary<string, object> core)
                {
                    w.coreColor = ParseColor(core.TryGetValue("color", out object cc) ? cc : null, w.coreColor);
                    w.coreStrength = Json.Float(core, "strength", w.coreStrength);
                }
                foreach (object po in Json.List(root, "parts"))
                {
                    if (!(po is Dictionary<string, object> pd)) continue;
                    var p = new PartManifest
                    {
                        role = Json.Str(pd, "role") ?? "main",
                        objectName = Json.Str(pd, "object"),
                        tris = Json.Int(pd, "tris", 0),
                        bladeLength = Json.Float(pd, "bladeLength", 0f),
                        reach = Json.Float(pd, "reach", 0f),
                    };
                    string fbx = Json.Str(pd, "fbx");
                    if (string.IsNullOrEmpty(fbx)) fbx = $"{w.id}_{p.role}.fbx";
                    p.fbxPath = $"{w.folder}/{fbx}";
                    foreach (object mo in Json.List(pd, "materials")) if (mo is string ms) p.materials.Add(ms);
                    if (pd.TryGetValue("frames", out object fo) && fo is Dictionary<string, object> frames)
                        foreach (var kv in frames)
                            if (Json.TryVec3(kv.Value, out Vector3 v)) p.frames[kv.Key] = v;
                    w.parts.Add(p);
                }
                list.Add(w);
            }
            catch (Exception e)
            {
                log.Error($"{path}: okunamadi: {e.Message}");
            }
        }
        return list;
    }

    private static List<MoveManifest> LoadMoveManifests(BridgeLog log)
    {
        var list = new List<MoveManifest>();
        if (!Directory.Exists(HeroAnimFolder)) return list;
        foreach (string file in Directory.GetFiles(HeroAnimFolder, "*.move.json", SearchOption.TopDirectoryOnly).OrderBy(f => f, StringComparer.Ordinal))
        {
            string path = file.Replace('\\', '/');
            try
            {
                var root = Json.Parse(File.ReadAllText(path)) as Dictionary<string, object>;
                if (root == null) throw new Exception("kok nesne degil");
                // anim_factory tarifin kopyasini "spec" altina yazar (tb.move.manifest/1); ust duzeyde yalniz olcumler ve
                // bazi kisayollar (layer, motion, weaponId, comboStep) bulunur. Alan once ust duzeyde, yoksa spec'te aranir.
                var spec = root.TryGetValue("spec", out object so) ? so as Dictionary<string, object> : null;
                string Pick(string key) => Json.Str(root, key) ?? Json.Str(spec, key);
                var mv = new MoveManifest
                {
                    path = path,
                    clip = Pick("clip"),
                    layer = (Pick("layer") ?? "weapon").Trim(),
                    weaponTypeName = Pick("weaponType"),
                    weaponId = Pick("weaponId"),
                    animationKey = Pick("attackId") ?? Pick("animationKey"),
                    comboStep = Json.Int(root, "comboStep", Json.Int(spec, "comboStep", -1)),
                    impactNormalized = Json.Float(root, "impactNormalized", -1f),
                    length = Json.Float(root, "length", -1f),
                };
                if (string.IsNullOrEmpty(mv.clip)) mv.clip = Path.GetFileName(path).Replace(".move.json", "");
                if (mv.layer.Equals("weaponType", StringComparison.OrdinalIgnoreCase)) mv.layer = "weaponType";
                else if (mv.layer.Equals("common", StringComparison.OrdinalIgnoreCase)) mv.layer = "common";
                else mv.layer = "weapon";
                Enum.TryParse(mv.weaponTypeName ?? "", true, out mv.weaponType);
                mv.motionOk = Enum.TryParse(Pick("motion") ?? "", true, out mv.motion);
                if (Section(root, spec, "timing") is Dictionary<string, object> timing)
                {
                    // Klibin KENDI suresi (sn); mekanik saat degildir (ANIMASYON_FABRIKASI.md).
                    mv.windup = Json.Float(timing, "windup", 0f);
                    mv.active = Json.Float(timing, "active", 0f);
                    mv.recovery = Json.Float(timing, "recovery", 0f);
                }
                if (Section(root, spec, "mechanics") is Dictionary<string, object> mech)
                {
                    mv.hasMechanics = true;
                    mv.committed = mech.TryGetValue("committed", out object cm) && cm is bool cb && cb;
                    mv.mechImpactTime = Json.Float(mech, "impactTime", -1f);
                }
                list.Add(mv);
            }
            catch (Exception e)
            {
                log.Error($"{path}: okunamadi: {e.Message}");
            }
        }
        return list;
    }

    private static object Section(Dictionary<string, object> root, Dictionary<string, object> spec, string key)
    {
        if (root != null && root.TryGetValue(key, out object a) && a is Dictionary<string, object>) return a;
        if (spec != null && spec.TryGetValue(key, out object b) && b is Dictionary<string, object>) return b;
        return null;
    }

    private static Color ParseColor(object o, Color fallback)
    {
        if (o is string s)
        {
            switch (s.Trim().ToLowerInvariant())
            {
                case "violet": case "mor": return new Color(0.545f, 0.361f, 0.965f);
                case "cyan": case "camgobegi": return new Color(0.133f, 0.827f, 0.933f);
                case "red": case "kizil": return new Color(0.937f, 0.267f, 0.267f);
            }
            if (ColorUtility.TryParseHtmlString(s, out Color c)) return c;
            return fallback;
        }
        if (o is List<object> l && l.Count >= 3)
        {
            float r = Convert.ToSingle(l[0], CultureInfo.InvariantCulture), g = Convert.ToSingle(l[1], CultureInfo.InvariantCulture), b = Convert.ToSingle(l[2], CultureInfo.InvariantCulture);
            if (r > 1f || g > 1f || b > 1f) { r /= 255f; g /= 255f; b /= 255f; }
            return new Color(r, g, b, 1f);
        }
        return fallback;
    }

    private static void EnsureFolder(string folder)
    {
        folder = folder.Replace('\\', '/');
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }

    // ------------------------------------------------------------------ kucuk JSON (yalniz standart tipler)

    /// <summary>
    /// Manifestler icin kucuk JSON okuyucu: nesne -> Dictionary&lt;string, object&gt;, dizi -> List&lt;object&gt;, sayi -> double,
    /// metin, bool, null. (JsonUtility sozluk ve karisik tipli alanlari okuyamaz: frames, core.color.)
    /// </summary>
    public static class Json
    {
        public static object Parse(string text)
        {
            int i = 0;
            object v = ReadValue(text, ref i);
            SkipWs(text, ref i);
            if (i < text.Length) throw new FormatException($"fazla karakter ({i})");
            return v;
        }

        public static string Str(Dictionary<string, object> d, string key) => d != null && d.TryGetValue(key, out object o) && o is string s ? s : null;

        public static float Float(Dictionary<string, object> d, string key, float fallback) =>
            d != null && d.TryGetValue(key, out object o) && o is double v ? (float)v : fallback;

        public static int Int(Dictionary<string, object> d, string key, int fallback) =>
            d != null && d.TryGetValue(key, out object o) && o is double v ? (int)Math.Round(v) : fallback;

        public static List<object> List(Dictionary<string, object> d, string key) =>
            d != null && d.TryGetValue(key, out object o) && o is List<object> l ? l : new List<object>();

        public static bool TryVec3(object o, out Vector3 v)
        {
            v = Vector3.zero;
            if (!(o is List<object> l) || l.Count < 3 || !(l[0] is double a) || !(l[1] is double b) || !(l[2] is double c)) return false;
            v = new Vector3((float)a, (float)b, (float)c);
            return true;
        }

        public static string Quote(string s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            foreach (char ch in s)
            {
                switch (ch)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < 0x20) sb.Append("\\u").Append(((int)ch).ToString("x4"));
                        else sb.Append(ch);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        public static string Array(IEnumerable<string> items) => "[" + string.Join(", ", items.Select(Quote)) + "]";

        private static void SkipWs(string t, ref int i)
        {
            while (i < t.Length && char.IsWhiteSpace(t[i])) i++;
        }

        private static object ReadValue(string t, ref int i)
        {
            SkipWs(t, ref i);
            if (i >= t.Length) throw new FormatException("beklenmeyen son");
            char c = t[i];
            if (c == '{') return ReadObject(t, ref i);
            if (c == '[') return ReadArray(t, ref i);
            if (c == '"') return ReadString(t, ref i);
            if (Match(t, ref i, "true")) return true;
            if (Match(t, ref i, "false")) return false;
            if (Match(t, ref i, "null")) return null;
            return ReadNumber(t, ref i);
        }

        private static bool Match(string t, ref int i, string word)
        {
            if (string.CompareOrdinal(t, i, word, 0, word.Length) != 0) return false;
            i += word.Length;
            return true;
        }

        private static Dictionary<string, object> ReadObject(string t, ref int i)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            i++; // {
            SkipWs(t, ref i);
            if (i < t.Length && t[i] == '}') { i++; return d; }
            while (true)
            {
                SkipWs(t, ref i);
                if (i >= t.Length || t[i] != '"') throw new FormatException($"anahtar bekleniyordu ({i})");
                string key = ReadString(t, ref i);
                SkipWs(t, ref i);
                if (i >= t.Length || t[i] != ':') throw new FormatException($"':' bekleniyordu ({i})");
                i++;
                d[key] = ReadValue(t, ref i);
                SkipWs(t, ref i);
                if (i < t.Length && t[i] == ',') { i++; continue; }
                if (i < t.Length && t[i] == '}') { i++; return d; }
                throw new FormatException($"',' ya da '}}' bekleniyordu ({i})");
            }
        }

        private static List<object> ReadArray(string t, ref int i)
        {
            var l = new List<object>();
            i++; // [
            SkipWs(t, ref i);
            if (i < t.Length && t[i] == ']') { i++; return l; }
            while (true)
            {
                l.Add(ReadValue(t, ref i));
                SkipWs(t, ref i);
                if (i < t.Length && t[i] == ',') { i++; continue; }
                if (i < t.Length && t[i] == ']') { i++; return l; }
                throw new FormatException($"',' ya da ']' bekleniyordu ({i})");
            }
        }

        private static string ReadString(string t, ref int i)
        {
            var sb = new StringBuilder();
            i++; // "
            while (i < t.Length)
            {
                char c = t[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= t.Length) break;
                char e = t[i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 > t.Length) throw new FormatException("eksik \\u");
                        sb.Append((char)Convert.ToInt32(t.Substring(i, 4), 16));
                        i += 4;
                        break;
                    default: sb.Append(e); break;
                }
            }
            throw new FormatException("kapanmayan metin");
        }

        private static double ReadNumber(string t, ref int i)
        {
            int start = i;
            while (i < t.Length && "+-0123456789.eE".IndexOf(t[i]) >= 0) i++;
            if (i == start) throw new FormatException($"beklenmeyen karakter '{t[i]}' ({i})");
            return double.Parse(t.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }
}
