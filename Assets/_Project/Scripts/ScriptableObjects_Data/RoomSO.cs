using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public enum EliteSpawnMode
{
    NormalOnly = 0,
    LegacyPrefabDefault = 1,
    ForceElite = 2,
    ChanceBased = 3
}

[CreateAssetMenu(fileName = "New Room", menuName = "TempoBlade/Room")]
public class RoomSO : ScriptableObject
{
    public string roomName;

    [Tooltip("Odanin fiziksel geometri ve noktalarini tasiyan Prefab. Uzerinde RoomLayout bileseni olmali.")]
    public GameObject roomPrefab;

    [Header("Encounter Config")]
    public List<RoomWave> waves;
    public bool isBossRoom;
    public EncounterType encounterType = EncounterType.Normal;
    public DifficultyTier difficulty = DifficultyTier.Normal;
    public MiniBossEncounterSO miniBossEncounter;
    [Tooltip("V3 yogunluk turu (Teknik 3-5, Karma 6-10, Kalabalik 10-18 / dalga). Auto: normal oda Karma, elit ve boss oncesi Teknik; nadir kalabalik zari ayrica.")]
    public RoomDensityKind densityKind = RoomDensityKind.Auto;

    [Header("Elite Spawn Layer")]
    public EliteSpawnConfig eliteSpawnConfig = new EliteSpawnConfig();

    [Header("Rewards")]
    public int goldReward;
    [Tooltip("F3 yogunluk: azaltilan dalgalardan kalan oldurme altini; kalan dusmanlara dagitilir ('Oda Yogunluklarini Yaz' yazar).")]
    public int extraKillGold;
    public WeaponSO possibleWeaponDrop;
}

[System.Serializable]
public class RoomWave
{
    [Tooltip("Wave baslamadan onceki bekleme suresi")]
    public float waveDelay = 1.0f;

    [Tooltip("Bu wave icinde cikacak dusman gruplari (Ayni anda cikabilirler)")]
    public List<EnemySpawn> enemyGroups;
}

[System.Serializable]
public class EnemySpawn
{
    public EnemySO enemyType;

    [Tooltip("NormalOnly: her zaman normal. ForceElite: her zaman elite. ChanceBased: yuzdelik olasilikla elite. LegacyPrefabDefault eski veri uyumlulugu icin kaldi, kullanma.")]
    public EliteSpawnMode eliteSpawnMode = EliteSpawnMode.NormalOnly;

    [Range(0f, 1f)]
    [Tooltip("ChanceBased modunda elite dogma olasiligi.")]
    public float eliteChance = 0.15f;

    [HideInInspector] public bool isElite;

    [Tooltip("ForceElite/ChanceBased icin dogrudan kullanilir. NormalOnly modunda da doluysa yeni elite conversion layer bunu aday profile olarak kullanir.")]
    public EliteProfileSO eliteProfile;

    public int count;

    [Tooltip("Bu gruptaki dusmanlarin tek tek basilma araligi")]
    public float spawnDelay = 0.5f;

    public bool ShouldSpawnElite()
    {
        if (isElite && eliteSpawnMode == EliteSpawnMode.NormalOnly)
            return true;

        switch (eliteSpawnMode)
        {
            case EliteSpawnMode.ForceElite:
                return true;
            case EliteSpawnMode.ChanceBased:
                return Random.value <= eliteChance;
            case EliteSpawnMode.LegacyPrefabDefault:
            case EliteSpawnMode.NormalOnly:
            default:
                return false;
        }
    }
}
