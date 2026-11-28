#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Omurga dalgasi (esya, Olcu, silah seviyeleri, kitler, Nabiz, dukkan, ganimet) icin kod varsayilanlarini asset'lere isler.
/// Menuler:
///   1 - Icerik Varliklarini Kur : yalniz asset (tek onay, tek Undo grubu). Var olan asset'lerde tasarimci alanlarina dokunmaz,
///       yalniz eksikleri ekler. Tekrar calistirmak guvenlidir.
///   2 - Nabiz Odasini Hub Sahnesine Ekle : acik Hub sahnesine "NabizOdasi" HubInteractable'i ekler (Undo; sahneyi KAYDETMEZ).
///   3 / 4 - Test menuleri (yalniz Play Mode): anahtar + malzeme ver, silah nadirligini bir basamak yukselt.
/// Paket ayarlarina, proje ayarlarina dokunmaz.
/// </summary>
public static class OmurgaDalgasiSetup
{
    private const string MenuRoot = "TempoBlade/Kurulum/Omurga Dalgasi/";

    private const string ItemFolder = "Assets/_Project/ScriptableObjects/Items";
    private const string WeaponFolder = "Assets/_Project/ScriptableObjects/Weapons";
    private const string KitFolder = "Assets/_Project/ScriptableObjects/Weapons/Kits";
    private const string LootFolder = "Assets/_Project/ScriptableObjects/Loot";
    private const string EnemyFolder = "Assets/_Project/ScriptableObjects/Enemies";
    private const string ResourcesFolder = "Assets/_Project/Resources";

    private const string ItemDatabasePath = ResourcesFolder + "/ItemDatabase.asset";
    private const string OlcuLibraryPath = ResourcesFolder + "/OlcuPatternLibrary.asset";
    private const string PulseLibraryPath = ResourcesFolder + "/PulseTokenLibrary.asset";
    private const string ShopStockPath = ResourcesFolder + "/ShopStock.asset";

    private const string StarterWeaponPath = WeaponFolder + "/Weapon_Starter.asset";
    private const string DaggerWeaponPath = WeaponFolder + "/Weapon_Dagger.asset";

    private const string HubSceneName = "Hub";
    private const string PulseRoomObjectName = "NabizOdasi";

    // ------------------------------------------------------------------ sayac
    private class Tally
    {
        public string label;
        public int created, updated, skipped;
    }

    private static List<Tally> tallies;

    private static Tally T(string label)
    {
        foreach (Tally t in tallies)
            if (t.label == label) return t;
        var n = new Tally { label = label };
        tallies.Add(n);
        return n;
    }

    // ================================================================== 1 - ICERIK
    [MenuItem(MenuRoot + "1 - Icerik Varliklarini Kur", false, 1)]
    public static void BuildContentAssets()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Omurga dalgası", "Play Mode açıkken kurulum yapılamaz. Önce Play Mode'dan çık.", "Tamam");
            return;
        }

        int itemCount = ItemCatalogDefaults.All.Count;
        string plan =
            "Aşağıdaki varlıklar oluşturulacak ya da eksikleri tamamlanacak (var olan tasarımcı alanlarına dokunulmaz):\n\n" +
            "• Eşyalar: " + itemCount + " ItemSO (" + ItemFolder + ") + Resources/ItemDatabase\n" +
            "• Ölçü: Resources/OlcuPatternLibrary (ortak + tür kalıpları ve zamanlama); Weapon_Starter / Weapon_Dagger adı ve zamanlaması\n" +
            "• Silah seviye dizileri: her WeaponSO için eksik seviyeler +15'e uzatılır (ilk elemanlar değişmez)\n" +
            "• Silah kitleri: Kit_Sword_Rhythm, Kit_Dagger_Seam (boşsa silahlara atanır)\n" +
            "• Nabız: Resources/PulseTokenLibrary (eksik tokenlar)\n" +
            "• Dükkan: Resources/ShopStock (yoksa)\n" +
            "• Ganimet: her EnemySO için Loot_<ad> tablosu (elite adayı normal düşmanlara ATANMAZ)\n\n" +
            "Tek Undo grubu. Sahne kaydedilmez. Devam edilsin mi?";
        if (!EditorUtility.DisplayDialog("Omurga dalgası: içerik varlıkları", plan, "Kur", "Vazgeç"))
            return;

        tallies = new List<Tally>();
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Omurga dalgası içerik varlıkları");
        int group = Undo.GetCurrentGroup();

        try
        {
            EnsureFolder(ItemFolder);
            EnsureFolder(KitFolder);
            EnsureFolder(LootFolder);
            EnsureFolder(ResourcesFolder);

            BuildItems();
            BuildOlcu();
            ExtendWeaponLevels();
            BuildKits();
            BuildPulseTokens();
            BuildShop();
            BuildLoot();
        }
        finally
        {
            Undo.CollapseUndoOperations(group);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        OlcuPatternLibrarySO.Invalidate();

        string summary = BuildSummary();
        Debug.Log("[OmurgaDalgasiSetup] İçerik varlıkları kuruldu.\n" + summary);
        EditorUtility.DisplayDialog("Omurga dalgası: tamam", summary, "Tamam");
    }

    private static string BuildSummary()
    {
        var sb = new StringBuilder();
        foreach (Tally t in tallies)
            sb.AppendLine(t.label + ": " + t.created + " oluşturuldu, " + t.updated + " güncellendi, " + t.skipped + " atlandı");
        return sb.ToString().TrimEnd();
    }

    // ------------------------------------------------------------------ 1. esyalar
    private static void BuildItems()
    {
        Tally tally = T("Eşyalar");

        // Veritabani (var ise) icindeki kimlikler: baska yerde duran esya asset'i tekrar uretilmesin.
        ItemDatabaseSO db = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(ItemDatabasePath);
        var inDb = new Dictionary<string, ItemSO>();
        if (db != null && db.items != null)
            foreach (ItemSO so in db.items)
                if (so != null && !string.IsNullOrEmpty(so.itemId)) inDb[so.itemId] = so;

        var ordered = new List<ItemSO>();
        foreach (ItemInfo info in ItemCatalogDefaults.All)
        {
            string path = ItemFolder + "/Item_" + info.itemId + ".asset";
            ItemSO item = null;
            if (!inDb.TryGetValue(info.itemId, out item) || item == null)
                item = AssetDatabase.LoadAssetAtPath<ItemSO>(path);

            if (item != null)
            {
                tally.skipped++;
                ordered.Add(item);
                continue;
            }

            item = ScriptableObject.CreateInstance<ItemSO>();
            item.name = "Item_" + info.itemId;
            item.itemId = info.itemId;
            item.displayName = info.displayName;
            item.description = info.description;
            item.category = info.category;
            item.rarity = info.rarity;
            item.isUnique = info.isUnique;
            item.sellable = info.sellable;
            item.buyPrice = info.buyPrice;
            item.sellPrice = info.sellPrice;
            item.relatedWeaponType = info.relatedWeaponType;
            item.unlocksTokenId = info.unlocksTokenId ?? string.Empty;
            AssetDatabase.CreateAsset(item, path);
            Undo.RegisterCreatedObjectUndo(item, "Eşya asset'i");
            tally.created++;
            ordered.Add(item);
        }

        // Veritabani: yalniz eksik referanslari ekle.
        Tally dbTally = T("Eşya veritabanı");
        bool dbCreated = false;
        if (db == null)
        {
            db = ScriptableObject.CreateInstance<ItemDatabaseSO>();
            AssetDatabase.CreateAsset(db, ItemDatabasePath);
            Undo.RegisterCreatedObjectUndo(db, "Eşya veritabanı");
            dbCreated = true;
        }
        else
        {
            Undo.RecordObject(db, "Eşya veritabanı");
        }

        if (db.items == null) db.items = new List<ItemSO>();
        int added = 0;
        foreach (ItemSO item in ordered)
        {
            if (item == null || db.items.Contains(item)) continue;
            bool sameId = false;
            foreach (ItemSO other in db.items)
                if (other != null && other.itemId == item.itemId) { sameId = true; break; }
            if (sameId) continue;
            db.items.Add(item);
            added++;
        }

        EditorUtility.SetDirty(db);
        if (dbCreated) dbTally.created++;
        else if (added > 0) dbTally.updated++;
        else dbTally.skipped++;
    }

    // ------------------------------------------------------------------ 2. Olcu
    private static readonly WeaponType[] OlcuTypeSets =
    {
        WeaponType.Sword, WeaponType.DualBlades, WeaponType.DualSwords, WeaponType.Greatsword, WeaponType.WarHammer
    };

    private static void BuildOlcu()
    {
        Tally tally = T("Ölçü kütüphanesi");
        OlcuPatternLibrarySO lib = AssetDatabase.LoadAssetAtPath<OlcuPatternLibrarySO>(OlcuLibraryPath);
        bool created = false;
        bool changed = false;

        if (lib == null)
        {
            lib = ScriptableObject.CreateInstance<OlcuPatternLibrarySO>();
            lib.sharedPatterns = OlcuDefaults.GetSharedDefaultPatterns();
            var sets = new List<OlcuPatternLibrarySO.TypeSet>();
            foreach (WeaponType type in OlcuTypeSets)
                sets.Add(NewTypeSet(type));
            lib.typeSets = sets.ToArray();
            AssetDatabase.CreateAsset(lib, OlcuLibraryPath);
            Undo.RegisterCreatedObjectUndo(lib, "Ölçü kütüphanesi");
            created = true;
        }
        else
        {
            Undo.RecordObject(lib, "Ölçü kütüphanesi");
            lib.sharedPatterns = MergePatterns(lib.sharedPatterns, OlcuDefaults.GetSharedDefaultPatterns(), ref changed);

            var sets = new List<OlcuPatternLibrarySO.TypeSet>(lib.typeSets ?? new OlcuPatternLibrarySO.TypeSet[0]);
            foreach (WeaponType type in OlcuTypeSets)
            {
                OlcuPatternLibrarySO.TypeSet found = null;
                foreach (OlcuPatternLibrarySO.TypeSet s in sets)
                    if (s != null && s.weaponType == type) { found = s; break; }

                if (found == null)
                {
                    sets.Add(NewTypeSet(type));
                    changed = true;
                }
                else
                {
                    found.patterns = MergePatterns(found.patterns, OlcuDefaults.GetTypeDefaultPatterns(type), ref changed);
                    if (found.timing == null)
                    {
                        found.timing = OlcuDefaults.GetDefaultTiming(type);
                        changed = true;
                    }
                }
            }
            lib.typeSets = sets.ToArray();
        }
        EditorUtility.SetDirty(lib);

        if (created) tally.created++;
        else if (changed) tally.updated++;
        else tally.skipped++;

        // Silah varliklari: ad ve zamanlama (kod varsayilani kaynak kalir; overrideDefault KAPALI).
        Tally weaponTally = T("Ölçü silah alanları (Starter/Dagger)");
        PrepareWeaponOlcu(StarterWeaponPath, "Yetim Çelik", weaponTally);
        PrepareWeaponOlcu(DaggerWeaponPath, "İğne", weaponTally);
    }

    private static OlcuPatternLibrarySO.TypeSet NewTypeSet(WeaponType type)
    {
        return new OlcuPatternLibrarySO.TypeSet
        {
            weaponType = type,
            patterns = OlcuDefaults.GetTypeDefaultPatterns(type),
            timing = OlcuDefaults.GetDefaultTiming(type)
        };
    }

    /// <summary>Kimligi (id) olmayan ya da zaten bulunan kaliplar eklenmez; var olan kaliplara dokunulmaz.</summary>
    private static ComboPattern[] MergePatterns(ComboPattern[] existing, ComboPattern[] defaults, ref bool changed)
    {
        var list = new List<ComboPattern>(existing ?? new ComboPattern[0]);
        foreach (ComboPattern d in defaults)
        {
            bool has = false;
            foreach (ComboPattern e in list)
                if (e != null && e.id == d.id) { has = true; break; }
            if (has) continue;
            list.Add(d);
            changed = true;
        }
        return list.ToArray();
    }

    private static void PrepareWeaponOlcu(string path, string displayNameTr, Tally tally)
    {
        WeaponSO w = AssetDatabase.LoadAssetAtPath<WeaponSO>(path);
        if (w == null)
        {
            Debug.LogWarning("[OmurgaDalgasiSetup] Silah bulunamadı: " + path);
            tally.skipped++;
            return;
        }

        Undo.RecordObject(w, "Ölçü silah alanları");
        bool changed = false;

        if (string.IsNullOrWhiteSpace(w.displayNameTr))
        {
            w.displayNameTr = displayNameTr;
            changed = true;
        }

        if (w.olcuTiming == null)
        {
            w.olcuTiming = new OlcuTimingProfile();
            changed = true;
        }
        if (!w.olcuTiming.overrideDefault)
        {
            OlcuTimingProfile def = OlcuDefaults.GetDefaultTiming(WeaponArchetypeDefaults.ResolveWeaponType(w));
            if (!Mathf.Approximately(w.olcuTiming.maxGap, def.maxGap) ||
                !Mathf.Approximately(w.olcuTiming.restOpen, def.restOpen) ||
                !Mathf.Approximately(w.olcuTiming.restWindow, def.restWindow))
            {
                w.olcuTiming.maxGap = def.maxGap;
                w.olcuTiming.restOpen = def.restOpen;
                w.olcuTiming.restWindow = def.restWindow;
                changed = true;
            }
            w.olcuTiming.overrideDefault = false;
        }

        if (changed)
        {
            EditorUtility.SetDirty(w);
            tally.updated++;
        }
        else tally.skipped++;
    }

    // ------------------------------------------------------------------ 3. silah seviye dizileri
    private static void ExtendWeaponLevels()
    {
        Tally tally = T("Silah seviye dizileri");
        foreach (string guid in AssetDatabase.FindAssets("t:WeaponSO", new[] { WeaponFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            WeaponSO w = AssetDatabase.LoadAssetAtPath<WeaponSO>(path);
            if (w == null) continue;

            var so = new SerializedObject(w);
            bool changed = false;
            changed |= ExtendFloats(so.FindProperty("damagePerLevel"), 0.5f);
            changed |= ExtendFloats(so.FindProperty("speedPerLevel"), 0.5f);
            changed |= ExtendFloats(so.FindProperty("rangePerLevel"), 0.5f);
            changed |= ExtendCosts(so.FindProperty("upgradeCosts"));
            changed |= ExtendSuccess(so.FindProperty("successRates"));

            // Ek dizi (useOverrideArrays) yalniz aciksa ve dolu ise gecerlidir; ayni kural.
            SerializedProperty scaling = so.FindProperty("upgradeScalingData");
            SerializedProperty useOverride = scaling != null ? scaling.FindPropertyRelative("useOverrideArrays") : null;
            if (useOverride != null && useOverride.boolValue)
            {
                changed |= ExtendFloats(scaling.FindPropertyRelative("damagePerLevel"), 0.5f);
                changed |= ExtendFloats(scaling.FindPropertyRelative("speedPerLevel"), 0.5f);
                changed |= ExtendFloats(scaling.FindPropertyRelative("rangePerLevel"), 0.5f);
                changed |= ExtendCosts(scaling.FindPropertyRelative("upgradeCosts"));
                changed |= ExtendSuccess(scaling.FindPropertyRelative("successRates"));
            }

            if (changed)
            {
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(w);
                tally.updated++;
            }
            else tally.skipped++;
        }
    }

    private static bool NeedsExtension(SerializedProperty arr)
    {
        return arr != null && arr.isArray && arr.arraySize > 0 && arr.arraySize < WeaponSO.MaxUpgradeLevel;
    }

    /// <summary>Artis dizisi: yeni elemanlar son elemanin carpan kadari (yari adim).</summary>
    private static bool ExtendFloats(SerializedProperty arr, float factorOfLast)
    {
        if (!NeedsExtension(arr)) return false;
        int len = arr.arraySize;
        float last = arr.GetArrayElementAtIndex(len - 1).floatValue;
        arr.arraySize = WeaponSO.MaxUpgradeLevel;
        for (int i = len; i < WeaponSO.MaxUpgradeLevel; i++)
            arr.GetArrayElementAtIndex(i).floatValue = last * factorOfLast;
        return true;
    }

    /// <summary>Maliyet: kod kurali, son + 500 her seviye.</summary>
    private static bool ExtendCosts(SerializedProperty arr)
    {
        if (!NeedsExtension(arr)) return false;
        int len = arr.arraySize;
        int last = arr.GetArrayElementAtIndex(len - 1).intValue;
        arr.arraySize = WeaponSO.MaxUpgradeLevel;
        for (int i = len; i < WeaponSO.MaxUpgradeLevel; i++)
            arr.GetArrayElementAtIndex(i).intValue = last + 500 * (i - len + 1);
        return true;
    }

    /// <summary>Basari orani: kod kurali, son - 0.02, en az 0.01 (dizi bittikten sonra sabit).</summary>
    private static bool ExtendSuccess(SerializedProperty arr)
    {
        if (!NeedsExtension(arr)) return false;
        int len = arr.arraySize;
        float last = arr.GetArrayElementAtIndex(len - 1).floatValue;
        float next = Mathf.Max(0.01f, last - 0.02f);
        arr.arraySize = WeaponSO.MaxUpgradeLevel;
        for (int i = len; i < WeaponSO.MaxUpgradeLevel; i++)
            arr.GetArrayElementAtIndex(i).floatValue = next;
        return true;
    }

    // ------------------------------------------------------------------ 4. kitler
    private static readonly (string key, float value)[] SwordParams =
    {
        ("akort_tolerance", 0.18f), ("akort_min_interval", 0.25f), ("akort_max_interval", 1.6f),
        ("akort_stability_bonus", 0.6f), ("akort_tempo", 3f),
        ("ses_min_tier", 2f), ("ses_wave_range", 2.2f), ("ses_wave_arc", 120f), ("ses_wave_damage", 0.35f),
        ("ses_t3_tolerance_mult", 2f), ("ses_t3_freeze", 1f),
        ("ability_replay_delay", 1.5f), ("ability_replay_damage", 0.6f), ("ability_record_attacks", 3f), ("ability_record_window", 5f),
        ("oath_parry_window", 1.2f), ("oath_cadence_step", 4f),
        ("mythic_chain", 6f)
    };

    private static readonly (string key, float value)[] DaggerParams =
    {
        ("seam_duration", 4f), ("seam_link_window", 1.5f), ("seam_max_nodes", 3f), ("seam_cross_cooldown", 1f), ("single_angle", 110f),
        ("akort_mirror", 0.25f),
        ("ses_min_tier", 2f), ("ses_mirror", 0.4f), ("ses_tighten_tier", 3f), ("ses_tighten_pull", 1f), ("ses_tighten_stun", 0.35f),
        ("ability_rip_share", 0.5f), ("ability_tempo_per_node", 4f),
        ("oath_teyel_mirror", 0.5f), ("oath_teyel_stability", 1f),
        ("mythic_damage", 0.8f)
    };

    private static void BuildKits()
    {
        Tally tally = T("Silah kitleri");
        WeaponKitSO sword = BuildKit(KitFolder + "/Kit_Sword_Rhythm.asset", WeaponType.Sword, SwordParams, tally);
        WeaponKitSO dagger = BuildKit(KitFolder + "/Kit_Dagger_Seam.asset", WeaponType.DualBlades, DaggerParams, tally);

        Tally assign = T("Kit atamaları (Starter/Dagger)");
        AssignKit(StarterWeaponPath, sword, assign);
        AssignKit(DaggerWeaponPath, dagger, assign);
    }

    private static WeaponKitSO BuildKit(string path, WeaponType type, (string key, float value)[] parameters, Tally tally)
    {
        WeaponKitSO kit = AssetDatabase.LoadAssetAtPath<WeaponKitSO>(path);
        bool created = kit == null;
        bool changed = false;

        if (created) kit = ScriptableObject.CreateInstance<WeaponKitSO>();
        else Undo.RecordObject(kit, "Silah kiti");

        KitLayerText akort = WeaponKitDefaults.GetLayerText(type, WeaponRarity.Nadir);
        KitLayerText ses = WeaponKitDefaults.GetLayerText(type, WeaponRarity.Destansi);
        KitLayerText ability = WeaponKitDefaults.GetLayerText(type, WeaponRarity.Efsanevi);
        KitLayerText mythic = WeaponKitDefaults.GetLayerText(type, WeaponRarity.Mitik);

        changed |= FillIfEmpty(ref kit.kitId, WeaponKitDefaults.GetKitId(type));
        changed |= FillIfEmpty(ref kit.akortName, akort.title);
        changed |= FillIfEmpty(ref kit.akortDescription, akort.description);
        changed |= FillIfEmpty(ref kit.sesName, ses.title);
        changed |= FillIfEmpty(ref kit.sesDescription, ses.description);
        changed |= FillIfEmpty(ref kit.abilityName, ability.abilityName);
        changed |= FillIfEmpty(ref kit.abilityDescription, ability.abilityDescription);
        changed |= FillIfEmpty(ref kit.mythicName, mythic.title);
        changed |= FillIfEmpty(ref kit.mythicDescription, mythic.description);

        if (created)
        {
            kit.abilityCooldown = WeaponKitDefaults.GetAbilityCooldown(type);
            changed = true;
        }

        if (kit.oaths == null || kit.oaths.Count == 0)
        {
            kit.oaths = WeaponKitDefaults.GetOaths(type);
            changed = true;
        }

        if (kit.parameters == null) kit.parameters = new List<KitParam>();
        foreach ((string key, float value) in parameters)
        {
            bool has = false;
            foreach (KitParam p in kit.parameters)
                if (p != null && p.key == key) { has = true; break; }
            if (has) continue;
            kit.parameters.Add(new KitParam { key = key, value = value });
            changed = true;
        }

        if (created)
        {
            AssetDatabase.CreateAsset(kit, path);
            Undo.RegisterCreatedObjectUndo(kit, "Silah kiti");
            tally.created++;
        }
        else if (changed)
        {
            EditorUtility.SetDirty(kit);
            tally.updated++;
        }
        else tally.skipped++;

        return kit;
    }

    private static bool FillIfEmpty(ref string field, string value)
    {
        if (!string.IsNullOrEmpty(field) || string.IsNullOrEmpty(value)) return false;
        field = value;
        return true;
    }

    private static void AssignKit(string weaponPath, WeaponKitSO kit, Tally tally)
    {
        WeaponSO w = AssetDatabase.LoadAssetAtPath<WeaponSO>(weaponPath);
        if (w == null || kit == null || w.kit != null)
        {
            tally.skipped++;
            return;
        }
        Undo.RecordObject(w, "Silah kiti ata");
        w.kit = kit;
        EditorUtility.SetDirty(w);
        tally.updated++;
    }

    // ------------------------------------------------------------------ 5. Nabiz tokenlari
    private static void BuildPulseTokens()
    {
        Tally tally = T("Nabız token kütüphanesi");
        PulseTokenLibrarySO lib = AssetDatabase.LoadAssetAtPath<PulseTokenLibrarySO>(PulseLibraryPath);
        List<PulseTokenDefinition> defaults = PulseTokenLibrarySO.GetDefaultDefinitions();

        if (lib == null)
        {
            lib = ScriptableObject.CreateInstance<PulseTokenLibrarySO>();
            lib.tokens = defaults;
            AssetDatabase.CreateAsset(lib, PulseLibraryPath);
            Undo.RegisterCreatedObjectUndo(lib, "Nabız token kütüphanesi");
            tally.created++;
            return;
        }

        Undo.RecordObject(lib, "Nabız token kütüphanesi");
        if (lib.tokens == null) lib.tokens = new List<PulseTokenDefinition>();
        int added = 0;
        foreach (PulseTokenDefinition d in defaults)
        {
            bool has = false;
            foreach (PulseTokenDefinition e in lib.tokens)
                if (e != null && e.id == d.id) { has = true; break; }
            if (has) continue;
            lib.tokens.Add(d);
            added++;
        }

        if (added > 0)
        {
            EditorUtility.SetDirty(lib);
            tally.updated++;
        }
        else tally.skipped++;
    }

    // ------------------------------------------------------------------ 6. dukkan
    private static void BuildShop()
    {
        Tally tally = T("Dükkan stoğu");
        if (AssetDatabase.LoadAssetAtPath<ShopStockSO>(ShopStockPath) != null)
        {
            tally.skipped++;
            return;
        }

        ShopStockData data = ShopStockDefaults.Create();
        var stock = ScriptableObject.CreateInstance<ShopStockSO>();
        stock.baseEntries = data.baseEntries;
        stock.dailyPool = data.dailyPool;
        stock.dailySlotCount = data.dailySlotCount;
        stock.specials = new List<ShopSpecialAuthoring>();

        foreach (ShopSpecialEntry s in data.specials)
        {
            if (s == null) { stock.specials.Add(null); continue; }
            var a = new ShopSpecialAuthoring
            {
                itemId = s.itemId,
                everyNDays = s.everyNDays,
                dayOffset = s.dayOffset,
                onlyIfNotOwned = s.onlyIfNotOwned,
                quantity = s.quantity,
                priceOverride = s.priceOverride
            };

            if (!string.IsNullOrEmpty(s.weaponName))
                a.weapon = FindWeapon(w => w.weaponName == s.weaponName);

            if (a.weapon == null && !string.IsNullOrEmpty(s.weaponTypeName) &&
                System.Enum.TryParse(s.weaponTypeName, out WeaponType wt))
            {
                a.weaponType = wt;
                a.weapon = FindWeapon(w => WeaponArchetypeDefaults.ResolveWeaponType(w) == wt);
            }
            stock.specials.Add(a);
        }

        AssetDatabase.CreateAsset(stock, ShopStockPath);
        Undo.RegisterCreatedObjectUndo(stock, "Dükkan stoğu");
        tally.created++;
    }

    private static WeaponSO FindWeapon(System.Predicate<WeaponSO> match)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:WeaponSO", new[] { WeaponFolder }))
        {
            WeaponSO w = AssetDatabase.LoadAssetAtPath<WeaponSO>(AssetDatabase.GUIDToAssetPath(guid));
            if (w != null && match(w)) return w;
        }
        return null;
    }

    // ------------------------------------------------------------------ 7. ganimet
    private static void BuildLoot()
    {
        Tally tables = T("Ganimet tabloları");
        Tally assign = T("Ganimet tablosu atamaları");

        foreach (string guid in AssetDatabase.FindAssets("t:EnemySO", new[] { EnemyFolder }))
        {
            string enemyPath = AssetDatabase.GUIDToAssetPath(guid);
            EnemySO enemy = AssetDatabase.LoadAssetAtPath<EnemySO>(enemyPath);
            if (enemy == null) continue;

            string lootPath = LootFolder + "/Loot_" + Path.GetFileNameWithoutExtension(enemyPath) + ".asset";
            LootTableSO table = AssetDatabase.LoadAssetAtPath<LootTableSO>(lootPath);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<LootTableSO>();
                LootTableAdapter.ApplyTo(LootDefaults.BuildFor(enemy, false), table);
                AssetDatabase.CreateAsset(table, lootPath);
                Undo.RegisterCreatedObjectUndo(table, "Ganimet tablosu");
                tables.created++;
            }
            else tables.skipped++;

            // LootBehaviourTracker.Resolve: EnemySO.lootTable doluysa elite durumu YOK SAYILIR (kod elite tablosu devre disi).
            // Bu yuzden elite adayi normal dusmana atama yapilmaz; boss/mini boss/elite sinifi rolde elite ayrimi zaten yoktur.
            LootEnemyRole role = LootDefaults.ResolveRole(enemy, false);
            bool eliteCandidate = role == LootEnemyRole.Normal && enemy.eliteEligible;
            if (eliteCandidate || enemy.lootTable != null)
            {
                assign.skipped++;
                continue;
            }

            Undo.RecordObject(enemy, "Ganimet tablosu ata");
            enemy.lootTable = table;
            EditorUtility.SetDirty(enemy);
            assign.updated++;
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
        if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // ================================================================== 2 - HUB SAHNESI
    [MenuItem(MenuRoot + "2 - Nabiz Odasini Hub Sahnesine Ekle", false, 2)]
    public static void AddPulseRoomToHub()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Nabız Odası", "Play Mode açıkken sahneye nesne eklenmez. Önce Play Mode'dan çık.", "Tamam");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != HubSceneName)
        {
            EditorUtility.DisplayDialog("Nabız Odası",
                "Etkin sahne Hub değil (şu an: \"" + scene.name + "\"). Hub sahnesini aç ve etkin yap, sonra menüyü yeniden çalıştır.", "Tamam");
            return;
        }

        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.gameObject.scene == scene && t.name == PulseRoomObjectName)
            {
                EditorUtility.DisplayDialog("Nabız Odası", "\"" + PulseRoomObjectName + "\" zaten sahnede var; bir şey yapılmadı.", "Tamam");
                return;
            }
        }

        HubInteractable template = FindTemplate(scene, out List<HubInteractable> existing);
        Vector2 pos = ResolveAltarPosition(scene, out string how);

        if (!EditorUtility.DisplayDialog("Nabız Odası",
                "Hub sahnesine \"" + PulseRoomObjectName + "\" (HubInteractable, Nabız Odasını Aç) eklenecek.\n\n" +
                "Konum: " + pos.x.ToString("0.00") + ", " + pos.y.ToString("0.00") + " (" + how + ")\n" +
                (template != null ? "Ayarlar \"" + template.name + "\" nesnesinden kopyalanır.\n" : "Sahnede şablon etkileşim nesnesi yok; varsayılan ayarlar kullanılır.\n") +
                "\nSahne KAYDEDİLMEZ; ekledikten sonra kendin kaydet. Devam edilsin mi?", "Ekle", "Vazgeç"))
            return;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Nabız Odası ekle");
        int group = Undo.GetCurrentGroup();

        var go = new GameObject(PulseRoomObjectName);
        SceneManager.MoveGameObjectToScene(go, scene);
        Undo.RegisterCreatedObjectUndo(go, "Nabız Odası ekle");

        if (template != null)
        {
            go.layer = template.gameObject.layer;
            if (template.transform.parent != null)
                go.transform.SetParent(template.transform.parent, false);
        }

        var comp = Undo.AddComponent<HubInteractable>(go);

        if (template != null)
        {
            // Sahnedeki etkilesim nesnesinin serilestirilmis varsayilanlari (yaricap vb.) birebir kopyalanir.
            var src = new SerializedObject(template);
            var dst = new SerializedObject(comp);
            SerializedProperty it = src.GetIterator();
            bool enter = true;
            while (it.NextVisible(enter))
            {
                enter = false;
                if (it.name == "m_Script" || it.name == "interactionType" || it.name == "promptText") continue;
                dst.CopyFromSerializedProperty(it);
            }
            dst.ApplyModifiedPropertiesWithoutUndo();

            // Sablonda tetikleyici collider varsa onu da getir.
            foreach (Component c in template.GetComponents<Component>())
            {
                if (!(c is Collider2D) && !(c is Collider)) continue;
                if (ComponentUtility.CopyComponent(c))
                {
                    ComponentUtility.PasteComponentAsNew(go);
                }
            }
        }

        comp.interactionType = HubInteractable.InteractionType.OpenPulseRoom;
        comp.promptText = "[E] - Nabız Odasını Aç";

        // Cakisan istemci prompt'lari: ayni kisa mesafede iki nesne E'ye birlikte cevap verirdi; asagi (oyuncuya dogru) kaydir.
        bool nudged = false;
        pos = ResolveOverlap(scene, pos, comp.interactionRadius, existing, ref nudged);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = go;

        string msg = "\"" + PulseRoomObjectName + "\" eklendi: " + pos.x.ToString("0.00") + ", " + pos.y.ToString("0.00") + " (" + how + ")." +
                     (nudged ? "\nBaşka bir etkileşim nesnesiyle çakıştığı için aşağı kaydırıldı." : string.Empty) +
                     "\n\nSahne KAYDEDİLMEDİ: Ctrl+S ile Hub sahnesini kaydet. Altar modeli çalışma anında kurulur, nesnede mesh yok.";
        Debug.Log("[OmurgaDalgasiSetup] " + msg);
        EditorUtility.DisplayDialog("Nabız Odası", msg, "Tamam");
    }

    private static HubInteractable FindTemplate(Scene scene, out List<HubInteractable> all)
    {
        all = new List<HubInteractable>();
        HubInteractable blacksmith = null, shop = null, any = null;
        foreach (HubInteractable h in Object.FindObjectsByType<HubInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (h.gameObject.scene != scene) continue;
            all.Add(h);
            if (any == null) any = h;
            if (h.interactionType == HubInteractable.InteractionType.OpenBlacksmith && blacksmith == null) blacksmith = h;
            if (h.interactionType == HubInteractable.InteractionType.OpenShop && shop == null) shop = h;
        }
        return blacksmith != null ? blacksmith : (shop != null ? shop : any);
    }

    /// <summary>
    /// Iso3DArena (Hub) sunagi z = halfD - 4.5'e koyar; z derinlik ekseni oyun y'sine sin(35 derece) ile iner:
    /// y = merkez.y + alan.y/2 - 4.5 * sin(elevasyon). Merkez ve alan calisma aninda duvarlardan okunur
    /// (duvar ic alani = HubPlayArea.size + 2 * 1.25 kenar payi); editorde ayni degerler HubPlayArea'dan turetilir.
    /// </summary>
    private static Vector2 ResolveAltarPosition(Scene scene, out string how)
    {
        float sin = Mathf.Sin(Iso3DSettings.ElevationDeg * Mathf.Deg2Rad);

        Iso3DArena arena = null;
        foreach (Iso3DArena a in Object.FindObjectsByType<Iso3DArena>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (a.gameObject.scene == scene && a.style == Iso3DArena.Style.Hub) { arena = a; break; }

        if (arena != null && arena.size.x > 0f && arena.size.y > 0f)
        {
            Vector2 c = arena.transform.position;
            how = "Iso3DArena sunak formülü, arena boyutu açık veriden";
            return new Vector2(c.x, c.y + arena.size.y * 0.5f - 4.5f * sin);
        }

        HubPlayArea play = null;
        foreach (HubPlayArea p in Object.FindObjectsByType<HubPlayArea>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (p.gameObject.scene == scene) { play = p; break; }

        if (play != null && play.size.x > 0.01f && play.size.y > 0.01f)
        {
            const float wallMargin = 1.25f; // HubRuntimeWallBuilder.EnsureWalls varsayilan kenar payi
            float areaY = play.size.y + wallMargin * 2f;
            how = "Iso3DArena sunak formülü, HubPlayArea + duvar payından türetildi";
            return new Vector2(play.center.x, play.center.y + areaY * 0.5f - 4.5f * sin);
        }

        how = "HubPlayArea yok; varsayılan nokta (0, 0)";
        return Vector2.zero;
    }

    private static Vector2 ResolveOverlap(Scene scene, Vector2 pos, float radius, List<HubInteractable> others, ref bool nudged)
    {
        HubPlayArea play = null;
        foreach (HubPlayArea p in Object.FindObjectsByType<HubPlayArea>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (p.gameObject.scene == scene) { play = p; break; }

        float minY = play != null ? play.center.y - play.size.y * 0.5f + 0.5f : float.NegativeInfinity;

        for (int guard = 0; guard < 200 && Overlaps(pos, radius, others); guard++)
        {
            if (pos.y - 0.1f < minY) break;
            pos.y -= 0.1f;
            nudged = true;
        }
        return pos;
    }

    private static bool Overlaps(Vector2 pos, float radius, List<HubInteractable> others)
    {
        foreach (HubInteractable o in others)
        {
            if (o == null) continue;
            if (Vector2.Distance(pos, o.transform.position) < radius + o.interactionRadius) return true;
        }
        return false;
    }

    // ================================================================== 3 - TEST: ANAHTAR VE MALZEME
    [MenuItem(MenuRoot + "3 - Test: Anahtar ve Malzeme Ver", false, 20)]
    public static void GrantTestItems()
    {
        InventoryState inv = InventoryService.Persistent;
        if (inv == null)
        {
            Debug.LogWarning("[OmurgaDalgasiSetup] Kalıcı envanter yok (SaveManager hazır değil).");
            return;
        }

        var log = new StringBuilder("[OmurgaDalgasiSetup] Test eşyaları verildi: ");

        string[] keys = { ItemIds.OrsParcasi, ItemIds.SeytanBoynuzu, ItemIds.EbeveynMuhru };
        foreach (string id in keys)
        {
            if (InventoryService.HasKey(id)) { log.Append(id + " (zaten var), "); continue; }
            InventoryService.AddPersistent(id, 1, false);
            log.Append(id + " x1, ");
        }

        string[] materials =
        {
            ItemIds.HamDemir, ItemIds.KivilcimCeligi, ItemIds.GolgeLifi, ItemIds.YankiCami, ItemIds.KizilCevher,
            ItemIds.RuhIpligi, ItemIds.DeliciKristal, ItemIds.YogunDemir, ItemIds.IkizOz
        };
        foreach (string id in materials)
            InventoryService.AddPersistent(id, 20, false);
        log.Append("9 malzeme x20, ");

        InventoryService.AddPersistent(ItemIds.TavlamaTasi, 5, false);
        InventoryService.AddPersistent(ItemIds.UyanisOzu, 5, false);
        log.Append("Tavlama Taşı x5, Uyanış Özü x5, ");

        int plaks = 0;
        foreach (ItemInfo info in ItemCatalogDefaults.All)
        {
            if (info.category != ItemCategory.Plak) continue;
            InventoryService.AddPersistent(info.itemId, 1, false);
            plaks++;
        }
        log.Append(plaks + " plak x1.");

        if (SaveManager.Instance != null) SaveManager.Instance.Save();
        Debug.Log(log.ToString());
    }

    [MenuItem(MenuRoot + "3 - Test: Anahtar ve Malzeme Ver", true)]
    private static bool ValidateGrantTestItems() => Application.isPlaying;

    // ================================================================== 4 - TEST: NADIRLIK
    [MenuItem(MenuRoot + "4 - Test: Silah Nadirligini Yukselt", false, 21)]
    public static void RaiseEquippedWeaponRarity()
    {
        PlayerCombat combat = Object.FindAnyObjectByType<PlayerCombat>();
        WeaponSO weapon = combat != null ? combat.EquippedWeapon : null;
        if (weapon == null || SaveManager.Instance == null)
        {
            Debug.LogWarning("[OmurgaDalgasiSetup] Kuşanılmış silah ya da SaveManager bulunamadı (oyuncu sahnede mi?).");
            return;
        }

        string name = weapon.weaponName;
        WeaponRarity current = WeaponProgressionService.GetWeaponRarity(name);
        if (current == WeaponRarity.Mitik)
        {
            Debug.Log("[OmurgaDalgasiSetup] " + weapon.DisplayName + " zaten Mitik.");
            return;
        }

        WeaponRarity next = WeaponRarityRules.Next(current);
        int level = Mathf.Max(SaveManager.Instance.data.GetWeaponLevel(name), WeaponRarityRules.GetLevelFloor(next));

        WeaponProgressionService.SetWeaponRarity(name, next, false);
        SaveManager.Instance.data.SetWeaponLevel(name, level);
        SaveManager.Instance.Save();

        Debug.Log("[OmurgaDalgasiSetup] " + weapon.DisplayName + ": " + WeaponRarityRules.GetDisplayName(current) +
                  " -> " + WeaponRarityRules.GetDisplayName(next) + ", seviye +" + level +
                  " (tavan +" + WeaponRarityRules.GetLevelCap(next) + ").");
    }

    [MenuItem(MenuRoot + "4 - Test: Silah Nadirligini Yukselt", true)]
    private static bool ValidateRaiseEquippedWeaponRarity() => Application.isPlaying;
}
#endif
