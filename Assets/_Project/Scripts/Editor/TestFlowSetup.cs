using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Son duzeltmeleri tek oyunda denemek icin test akisi.
/// - "Test Odalarini Kur": ScriptableObjects/Rooms/TestFlow altinda iki test odasi (RoomSO) olusturur/gunceller
///   ve akisi acar. Sira: Test 1 (yakin dovus) > Test 2 (elite, parry, mermi) > mevcut Boss odasi.
/// - "Test Akisini Ac-Kapat": yalnizca Editor tercihi (EditorPrefs); sahneye ve RunManager verisine dokunmaz.
/// Hub'dan normal sekilde run baslatinca test odalari oynanir. Kapatinca eski oda sirasina doner.
/// </summary>
public static class TestFlowSetup
{
    private const string Folder = "Assets/_Project/ScriptableObjects/Rooms/TestFlow";
    private const string EnemyFolder = "Assets/_Project/ScriptableObjects/Enemies";
    private const string RoomPrefabFolder = "Assets/_Project/Prefabs/Rooms";
    private const string BossRoomPath = "Assets/_Project/ScriptableObjects/Rooms/Room_Boss.asset";
    private const string ToggleMenu = "TempoBlade/Test/Test Akisini Ac-Kapat";

    [MenuItem("TempoBlade/Test/Test Odalarini Kur ve Akisi Ac")]
    private static void Build()
    {
        if (!EditorUtility.DisplayDialog("Test akisi",
                $"{Folder} altinda 2 test odasi olusturulacak/guncellenecek ve test akisi acilacak.\n\n" +
                "Sira: Test 1 (yakin dovus) > Test 2 (elite, parry, mermi) > Boss.\n" +
                "Sahne ve RunManager degismez; akis yalnizca bu Editor'de gecerli.\n\nDevam edilsin mi?", "Evet", "Vazgec"))
            return;

        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/_Project/ScriptableObjects/Rooms", "TestFlow");

        var melee = Enemy("Normal/Enemy_Melee");
        var duelist = Enemy("Normal/Enemy_Duelist");
        var assassin = Enemy("Normal/Enemy_Assassin");
        var warden = Enemy("Normal/Enemy_Warden");
        var dasher = Enemy("Normal/Enemy_Dasher");
        var caster = Enemy("Normal/Enemy_Caster");
        var meleeElite = AssetDatabase.LoadAssetAtPath<EliteProfileSO>($"{EnemyFolder}/Elite/Elite_Melee_Default.asset");
        var duelistElite = AssetDatabase.LoadAssetAtPath<EliteProfileSO>($"{EnemyFolder}/Elite/Elite_Duelist_Default.asset");

        // Test 1: dalga yarisi (sirayla, aralikli dogum) + parry sonrasi donma + yeni kilic supurmeleri.
        var room1 = Room("Room_TestFlow_1", "Test 1 - Yakin dovus", "Room_01_Arena", new List<RoomWave>
        {
            Wave(1f, Spawn(melee, 3, 1.5f)),
            Wave(1.5f, Spawn(duelist, 1, 0.5f), Spawn(melee, 2, 0.8f)),
            Wave(1.5f, Spawn(assassin, 2, 1.2f)),
        });

        // Test 2: elite kombo (Rend), Warden cezalandirma, ust uste sersemletme (Dasher), mermi deflect (Caster), elite Duelist.
        var room2 = Room("Room_TestFlow_2", "Test 2 - Elite ve parry", "Room_02_Arena", new List<RoomWave>
        {
            Wave(1f, Spawn(melee, 1, 0.5f, meleeElite), Spawn(warden, 1, 0.5f)),
            Wave(1.5f, Spawn(dasher, 2, 0.8f), Spawn(caster, 1, 0.5f)),
            Wave(1.5f, Spawn(duelist, 1, 0.5f, duelistElite), Spawn(melee, 2, 1f)),
        });

        var boss = AssetDatabase.LoadAssetAtPath<RoomSO>(BossRoomPath);
        var paths = new List<string> { AssetDatabase.GetAssetPath(room1), AssetDatabase.GetAssetPath(room2) };
        if (boss != null) paths.Add(BossRoomPath);

        AssetDatabase.SaveAssets();
        EditorPrefs.SetString(EditorTestFlow.RoomsKey, string.Join("|", paths));
        EditorPrefs.SetBool(EditorTestFlow.EnabledKey, true);
        Debug.Log($"TestFlowSetup: test akisi acik ({paths.Count} oda). MainMenu'den Play > Hub > run baslat.");
    }

    [MenuItem(ToggleMenu)]
    private static void Toggle()
    {
        bool on = !EditorPrefs.GetBool(EditorTestFlow.EnabledKey, false);
        EditorPrefs.SetBool(EditorTestFlow.EnabledKey, on);
        Debug.Log(on ? "Test akisi ACIK (Play'e yeniden gir)." : "Test akisi KAPALI: normal oda sirasi.");
    }

    [MenuItem(ToggleMenu, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(ToggleMenu, EditorPrefs.GetBool(EditorTestFlow.EnabledKey, false));
        return !string.IsNullOrEmpty(EditorPrefs.GetString(EditorTestFlow.RoomsKey, ""));
    }

    private static EnemySO Enemy(string relative)
    {
        var e = AssetDatabase.LoadAssetAtPath<EnemySO>($"{EnemyFolder}/{relative}.asset");
        if (e == null) Debug.LogWarning($"TestFlowSetup: {relative} bulunamadi, atlandi.");
        return e;
    }

    private static RoomSO Room(string file, string displayName, string prefabName, List<RoomWave> waves)
    {
        string path = $"{Folder}/{file}.asset";
        var room = AssetDatabase.LoadAssetAtPath<RoomSO>(path);
        if (room == null)
        {
            room = ScriptableObject.CreateInstance<RoomSO>();
            AssetDatabase.CreateAsset(room, path);
        }

        room.roomName = displayName;
        room.roomPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{RoomPrefabFolder}/{prefabName}.prefab");
        waves.RemoveAll(w => w.enemyGroups.Count == 0);
        room.waves = waves;
        room.isBossRoom = false;
        room.goldReward = 20;
        EditorUtility.SetDirty(room);
        return room;
    }

    private static RoomWave Wave(float delay, params EnemySpawn[] groups)
    {
        var list = new List<EnemySpawn>();
        foreach (var g in groups) if (g != null) list.Add(g);
        return new RoomWave { waveDelay = delay, enemyGroups = list };
    }

    private static EnemySpawn Spawn(EnemySO enemy, int count, float spawnDelay, EliteProfileSO elite = null)
    {
        if (enemy == null) return null;
        return new EnemySpawn
        {
            enemyType = enemy,
            count = count,
            spawnDelay = spawnDelay,
            eliteSpawnMode = elite != null ? EliteSpawnMode.ForceElite : EliteSpawnMode.NormalOnly,
            eliteProfile = elite
        };
    }
}
