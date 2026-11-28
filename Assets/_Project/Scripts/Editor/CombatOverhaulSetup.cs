#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Combat Overhaul F3 kurulum menuleri (tekrar calistirilabilir, onay ister, sahne KAYDETMEZ, sahneye dokunmaz):
///  1) Yeni Arketipleri Kur: Vahsi (Berserker) ve Dev (Colossus) icin EnemySO ve prefab varyantlari.
///     Vahsi = Enemy_Melee (Footman) varyanti, Dev = Enemy_Boss (GreatDemon) varyanti, bosstan kucuk olcek.
///     Var olan asset'lerde tasarimci alanlarina dokunmaz; yalniz eksik bag (prefab, bilesen, enemyData) tamamlanir.
///  2) Oda Yogunluklarini Yaz: calisma ani yogunluk katmaninin (EncounterDensityLayer) sonucunu RoomSO'lara isler:
///     dalga ust siniri, dalga basina hedef sayi, kaybolan oldurme altini RoomSO.extraKillGold'a. Tek Undo grubu.
/// Yeni prefab/asset dosyalari Undo ile geri alinmaz (Unity kisiti): silmek icin dosyalari kaldirin.
/// </summary>
public static class CombatOverhaulSetup
{
    private const string MenuRoot = "TempoBlade/Kurulum/Combat Overhaul/";
    private const string EnemyFolder = "Assets/_Project/ScriptableObjects/Enemies/Normal";
    private const string PrefabFolder = "Assets/_Project/Prefabs/Enemies";

    private const string MeleeSOPath = EnemyFolder + "/Enemy_Melee.asset";
    private const string BossSOPath = EnemyFolder + "/Enemy_Boss.asset";
    private const string MeleePrefabPath = PrefabFolder + "/Enemy_Melee.prefab";
    private const string BossPrefabPath = PrefabFolder + "/Enemy_Boss.prefab";

    private const string BerserkerSOPath = EnemyFolder + "/Enemy_Berserker.asset";
    private const string ColossusSOPath = EnemyFolder + "/Enemy_Colossus.asset";
    private const string BerserkerPrefabPath = PrefabFolder + "/Enemy_Berserker.prefab";
    private const string ColossusPrefabPath = PrefabFolder + "/Enemy_Colossus.prefab";

    /// <summary>Dev, boss olceginin bu orani.</summary>
    private const float ColossusScaleOfBoss = 0.72f;

    // ================================================================== 1 - ARKETIPLER
    [MenuItem(MenuRoot + "Yeni Arketipleri Kur", false, 1)]
    public static void SetupArchetypes()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Combat Overhaul", "Play Mode açıkken kurulum yapılamaz. Önce Play Mode'dan çık.", "Tamam");
            return;
        }

        GameObject meleePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MeleePrefabPath);
        GameObject bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath);
        if (meleePrefab == null || bossPrefab == null)
        {
            EditorUtility.DisplayDialog("Combat Overhaul", "Kaynak prefab bulunamadı:\n" + MeleePrefabPath + "\n" + BossPrefabPath, "Tamam");
            return;
        }

        string plan =
            "Şunlar oluşturulacak ya da eksikleri tamamlanacak:\n\n" +
            "• " + BerserkerSOPath + " (Vahşi: 150 can, 16 hasar, orta duruş)\n" +
            "• " + ColossusSOPath + " (Dev: 320 can, 22 hasar, süper zırh)\n" +
            "• " + BerserkerPrefabPath + " (Enemy_Melee varyantı; EnemyMelee → EnemyBerserker)\n" +
            "• " + ColossusPrefabPath + " (Enemy_Boss varyantı, ölçek ×" + ColossusScaleOfBoss.ToString("0.00") + "; EnemyBoss → EnemyColossus)\n\n" +
            "Var olan asset'lerdeki tasarımcı değerlerine dokunulmaz. Odalara eklenmez (RoomSO dalgalarına kendin ekle).\n" +
            "Sahne açılmaz, değiştirilmez ve kaydedilmez. Yeni dosyalar Undo ile geri alınmaz. Devam edilsin mi?";
        if (!EditorUtility.DisplayDialog("Yeni Arketipleri Kur", plan, "Kur", "Vazgeç"))
            return;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Combat Overhaul: Yeni Arketipler");
        StringBuilder log = new StringBuilder();

        EnemySO meleeSO = AssetDatabase.LoadAssetAtPath<EnemySO>(MeleeSOPath);
        EnemySO bossSO = AssetDatabase.LoadAssetAtPath<EnemySO>(BossSOPath);

        EnemySO berserker = EnsureEnemySO(BerserkerSOPath, "Vahşi", so =>
        {
            so.maxHealth = 150f; so.damage = 16f; so.moveSpeed = 3.8f; so.goldDrop = 12;
            so.detectionRange = 9f; so.attackRange = 2.2f; so.attackCooldown = 2f;
            so.combatClass = EnemyCombatClass.Normal; so.eliteEligible = true; so.eliteCostMultiplier = 1.3f;
            so.faction = meleeSO != null ? meleeSO.faction : EnemyFaction.Unassigned;
            so.defense = new EnemyDefenseSettings
            {
                poiseLevel = EnemyPoiseLevel.Medium, interruptResistance = 0.3f, stabilityRecoveryRate = 22f,
                brokenDuration = 1.1f, brokenDamageMultiplier = 1.3f
            };
        }, log);

        EnemySO colossus = EnsureEnemySO(ColossusSOPath, "Dev", so =>
        {
            so.maxHealth = 320f; so.damage = 22f; so.moveSpeed = 2.4f; so.goldDrop = 25;
            so.detectionRange = 10f; so.attackRange = 2.6f; so.attackCooldown = 3f;
            so.combatClass = EnemyCombatClass.Normal; so.eliteEligible = true; so.eliteCostMultiplier = 1.8f;
            so.faction = bossSO != null ? bossSO.faction : EnemyFaction.Unassigned;
            so.defense = new EnemyDefenseSettings
            {
                poiseLevel = EnemyPoiseLevel.SuperArmor, interruptResistance = 0.6f, stabilityRecoveryDelay = 1.6f,
                stabilityRecoveryRate = 26f, brokenDuration = 1.4f, brokenDamageMultiplier = 1.35f
            };
        }, log);

        GameObject berserkerPrefab = EnsureVariant<EnemyMelee, EnemyBerserker>(meleePrefab, BerserkerPrefabPath, "Enemy_Berserker", berserker, 1f, log);
        GameObject colossusPrefab = EnsureVariant<EnemyBoss, EnemyColossus>(bossPrefab, ColossusPrefabPath, "Enemy_Colossus", colossus, ColossusScaleOfBoss, log);

        LinkPrefab(berserker, berserkerPrefab, log);
        LinkPrefab(colossus, colossusPrefab, log);

        AssetDatabase.SaveAssets();
        Debug.Log("[CombatOverhaulSetup] Yeni arketipler:\n" + log);
        EditorUtility.DisplayDialog("Yeni Arketipleri Kur", log.Length > 0 ? log.ToString() : "Her şey zaten kurulu.", "Tamam");
    }

    private static EnemySO EnsureEnemySO(string path, string displayName, System.Action<EnemySO> defaults, StringBuilder log)
    {
        EnemySO so = AssetDatabase.LoadAssetAtPath<EnemySO>(path);
        if (so != null)
        {
            log.AppendLine("Var: " + path + " (değerlere dokunulmadı)");
            return so;
        }
        so = ScriptableObject.CreateInstance<EnemySO>();
        so.enemyName = displayName;
        defaults(so);
        AssetDatabase.CreateAsset(so, path);
        log.AppendLine("Oluşturuldu: " + path);
        return so;
    }

    private static void LinkPrefab(EnemySO so, GameObject prefab, StringBuilder log)
    {
        if (so == null || prefab == null || so.prefab != null) return;
        Undo.RecordObject(so, "EnemySO prefab bagla");
        so.prefab = prefab;
        EditorUtility.SetDirty(so);
        log.AppendLine("Bağlandı: " + so.name + ".prefab → " + prefab.name);
    }

    /// <summary>
    /// Kaynak prefabin varyanti: eski dusman bileseni yenisiyle degisir, ona bakan referanslar yeniye cevrilir.
    /// Gecici bir onizleme sahnesinde kurulur (acik sahneler kirlenmez). Varyant varsa yalniz eksik bilesen/veri tamamlanir.
    /// </summary>
    private static GameObject EnsureVariant<TOld, TNew>(GameObject source, string path, string objectName, EnemySO data, float scaleOfSource, StringBuilder log)
        where TOld : EnemyBase where TNew : EnemyBase
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                bool changed = false;
                TNew comp = root.GetComponent<TNew>();
                if (comp == null)
                {
                    comp = root.AddComponent<TNew>();
                    changed = true;
                }
                TOld old = root.GetComponent<TOld>();
                if (old != null && !(old is TNew))
                {
                    RetargetReferences(root, old, comp);
                    Object.DestroyImmediate(old, true);
                    changed = true;
                }
                if (comp.enemyData == null && data != null)
                {
                    comp.enemyData = data;
                    changed = true;
                }
                if (changed)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    log.AppendLine("Tamamlandı: " + path);
                }
                else log.AppendLine("Var: " + path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        Scene preview = EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(source, preview);
            inst.name = objectName;
            if (!Mathf.Approximately(scaleOfSource, 1f))
                inst.transform.localScale = source.transform.localScale * scaleOfSource;

            TOld old = inst.GetComponent<TOld>();
            TNew comp = inst.AddComponent<TNew>();
            comp.enemyData = data;
            if (old != null)
            {
                RetargetReferences(inst, old, comp);
                try
                {
                    Object.DestroyImmediate(old);
                }
                catch (System.Exception)
                {
                    // Bilesen kaldirilamadiysa varyant yerine bagimsiz kopya.
                    PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    old = inst.GetComponent<TOld>();
                    if (old != null) Object.DestroyImmediate(old);
                    log.AppendLine("Uyarı: " + objectName + " varyant yerine bağımsız prefab olarak kaydedildi.");
                }
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(inst, path);
            log.AppendLine("Oluşturuldu: " + path + (saved != null && PrefabUtility.GetPrefabAssetType(saved) == PrefabAssetType.Variant ? " (varyant)" : ""));
            return saved;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    /// <summary>Kok altindaki butun bilesenlerde eski dusman bilesenine bakan referanslari yenisine cevirir.</summary>
    private static void RetargetReferences(GameObject root, Object oldComponent, Object newComponent)
    {
        foreach (Component c in root.GetComponentsInChildren<Component>(true))
        {
            if (c == null || c == oldComponent || c == newComponent) continue;
            SerializedObject so = new SerializedObject(c);
            SerializedProperty p = so.GetIterator();
            bool changed = false;
            while (p.Next(true))
            {
                if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue == oldComponent)
                {
                    p.objectReferenceValue = newComponent;
                    changed = true;
                }
            }
            if (changed) so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // ================================================================== 2 - ODA YOGUNLUKLARI
    [MenuItem(MenuRoot + "Oda Yogunluklarini Yaz", false, 2)]
    public static void WriteRoomDensities()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Combat Overhaul", "Play Mode açıkken yazılamaz. Önce Play Mode'dan çık.", "Tamam");
            return;
        }

        CombatRulesSO rulesAsset = Resources.Load<CombatRulesSO>(CombatRulesSO.ResourcePath);
        EncounterDensityRules rules = rulesAsset != null && rulesAsset.density != null ? rulesAsset.density : new EncounterDensityRules();

        List<RoomSO> rooms = new List<RoomSO>();
        foreach (string guid in AssetDatabase.FindAssets("t:RoomSO"))
        {
            RoomSO room = AssetDatabase.LoadAssetAtPath<RoomSO>(AssetDatabase.GUIDToAssetPath(guid));
            if (room != null && room.waves != null && room.waves.Count > 0 && room.encounterType != EncounterType.MiniBoss)
                rooms.Add(room);
        }
        if (rooms.Count == 0)
        {
            EditorUtility.DisplayDialog("Oda Yoğunluklarını Yaz", "Dalgası olan oda bulunamadı.", "Tamam");
            return;
        }

        StringBuilder preview = new StringBuilder();
        List<RoomEdit> edits = new List<RoomEdit>();
        foreach (RoomSO room in rooms)
        {
            RoomEdit e = Plan(room, rules);
            edits.Add(e);
            preview.AppendLine($"{room.name}: {e.beforeEnemies} düşman/{e.beforeWaves} dalga → {e.afterEnemies}/{e.afterWaves}" +
                               (e.lostGold > 0 ? $" (+{e.lostGold} altın extraKillGold)" : ""));
        }

        string msg = "Çalışma anı yoğunluk katmanının sonucu RoomSO'lara yazılacak (mini boss odaları hariç):\n\n" + preview +
                     "\nElitler ve bosslar korunur; ilk/son ve boss dalgaları kalır; her dalgada önce her türden biri.\n" +
                     "Normal odaların son dalgası nadir kalabalık için yeterince büyükse (≥" + rules.crowdMinPlanned + ") dokunulmaz.\n" +
                     "Tek Undo grubu (Edit > Undo). Tekrar çalıştırmak güvenlidir. Sahne kaydedilmez. Devam edilsin mi?";
        if (!EditorUtility.DisplayDialog("Oda Yoğunluklarını Yaz", msg, "Yaz", "Vazgeç"))
            return;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Combat Overhaul: Oda Yogunluklari");
        int group = Undo.GetCurrentGroup();
        Undo.RecordObjects(rooms.ToArray(), "Oda yogunluklari");
        foreach (RoomEdit e in edits) Apply(e);
        Undo.CollapseUndoOperations(group);
        AssetDatabase.SaveAssets();
        Debug.Log("[CombatOverhaulSetup] Oda yogunluklari yazildi:\n" + preview);
    }

    private sealed class RoomEdit
    {
        public RoomSO room;
        public List<RoomWave> newWaves = new List<RoomWave>();
        public int beforeEnemies, afterEnemies, beforeWaves, afterWaves, lostGold;
    }

    private static bool IsBossType(EnemySO so)
    {
        if (so == null) return false;
        if (so.combatClass == EnemyCombatClass.Boss || so.combatClass == EnemyCombatClass.MiniBoss || so.bossProfile != null) return true;
        return so.prefab != null && so.prefab.GetComponent<EnemyBoss>() != null;
    }

    private static RoomEdit Plan(RoomSO room, EncounterDensityRules rules)
    {
        RoomEdit edit = new RoomEdit { room = room, beforeWaves = room.waves.Count };
        DensityEncounter enc = (DensityEncounter)(int)room.encounterType;
        int difficulty = (int)room.difficulty;

        int n = room.waves.Count;
        List<bool> bossWave = new List<bool>();
        int totalGold = 0;
        for (int w = 0; w < n; w++)
        {
            bool b = false;
            RoomWave wave = room.waves[w];
            if (wave != null && wave.enemyGroups != null)
                foreach (EnemySpawn s in wave.enemyGroups)
                {
                    if (s == null || s.enemyType == null || s.count <= 0) continue;
                    edit.beforeEnemies += s.count;
                    totalGold += Mathf.Max(0, s.enemyType.goldDrop) * s.count;
                    if (IsBossType(s.enemyType)) b = true;
                }
            bossWave.Add(b);
        }

        int cap = rules.maxWaves != null && rules.maxWaves.Length > 0 ? rules.maxWaves[Mathf.Clamp((int)enc, 0, rules.maxWaves.Length - 1)] : 0;
        List<int> keepWaves = EncounterDensity.SelectWaves(n, cap, bossWave);
        int keptGold = 0;
        for (int pi = 0; pi < keepWaves.Count; pi++)
        {
            RoomWave src = room.waves[keepWaves[pi]];
            if (src == null || src.enemyGroups == null) continue;

            List<DensityEntry> entries = new List<DensityEntry>();
            List<int> groupOf = new List<int>();
            for (int g = 0; g < src.enemyGroups.Count; g++)
            {
                EnemySpawn s = src.enemyGroups[g];
                if (s == null || s.enemyType == null || s.count <= 0) continue;
                bool boss = IsBossType(s.enemyType);
                bool elite = s.eliteSpawnMode == EliteSpawnMode.ForceElite;
                for (int c = 0; c < s.count; c++)
                {
                    entries.Add(new DensityEntry { typeKey = s.enemyType.name, mustKeep = boss || elite, isBoss = boss, isElite = elite, goldDrop = s.enemyType.goldDrop });
                    groupOf.Add(g);
                }
            }

            bool isLast = pi == keepWaves.Count - 1;
            bool keepForCrowd = enc == DensityEncounter.Normal && isLast && entries.Count >= rules.crowdMinPlanned && rules.crowdChance > 0f;
            int[] newCounts = new int[src.enemyGroups.Count];
            if (keepForCrowd)
            {
                for (int i = 0; i < entries.Count; i++) newCounts[groupOf[i]]++;
            }
            else
            {
                int target = EncounterDensity.TargetCount(rules, enc, difficulty, pi, entries, false);
                foreach (int k in EncounterDensity.Select(entries, target)) newCounts[groupOf[k]]++;
            }

            RoomWave copy = new RoomWave { waveDelay = src.waveDelay, enemyGroups = new List<EnemySpawn>() };
            for (int g = 0; g < src.enemyGroups.Count; g++)
            {
                EnemySpawn s = src.enemyGroups[g];
                if (s == null || newCounts[g] <= 0) continue;
                copy.enemyGroups.Add(new EnemySpawn
                {
                    enemyType = s.enemyType, eliteSpawnMode = s.eliteSpawnMode, eliteChance = s.eliteChance, isElite = s.isElite,
                    eliteProfile = s.eliteProfile, count = newCounts[g], spawnDelay = s.spawnDelay
                });
                edit.afterEnemies += newCounts[g];
                keptGold += Mathf.Max(0, s.enemyType.goldDrop) * newCounts[g];
            }
            edit.newWaves.Add(copy);
        }
        edit.afterWaves = edit.newWaves.Count;
        edit.lostGold = Mathf.Max(0, totalGold - keptGold);
        return edit;
    }

    private static void Apply(RoomEdit e)
    {
        if (e.afterEnemies == e.beforeEnemies && e.afterWaves == e.beforeWaves) return;
        e.room.waves = e.newWaves;
        e.room.extraKillGold += e.lostGold;
        EditorUtility.SetDirty(e.room);
    }
}
#endif
