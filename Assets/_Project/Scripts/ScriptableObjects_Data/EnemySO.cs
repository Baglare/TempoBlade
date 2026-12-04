using UnityEngine;

[CreateAssetMenu(fileName = "New Enemy", menuName = "TempoBlade/Enemy")]
public class EnemySO : ScriptableObject
{
    [Header("Identity")]
    public string enemyName;
    public GameObject prefab;
    
    [Header("Combat Stats")]
    public float maxHealth = 100f;
    public float damage = 10f;
    public float moveSpeed = 3.5f;

    [Header("Economy")]
    [Tooltip("Bu dusman oldugunde oyuncuya verilecek altin miktari.")]
    public int goldDrop = 5;

    [Header("Progression")]
    [Tooltip("Kapaliysa bu dusman XP/affinity sayaçlarinda kullanilmaz. Training dummy gibi hedefler icin kapat.")]
    public bool countsForProgression = true;

    [Header("Elite Conversion")]
    [Tooltip("Kapaliysa bu dusman elite conversion aday havuzuna girmez.")]
    public bool eliteEligible = true;
    [Tooltip("Bu tipin elite conversion maliyetini carpan olarak etkiler.")]
    public float eliteCostMultiplier = 1f;

    [Header("Warden")]
    [Tooltip("Warden bu dusmani koruma adayi olarak ne kadar oncelikli gorsun?")]
    public WardenProtectPriority wardenProtectPriority = WardenProtectPriority.None;

    [Header("AI Behavior")]
    public float detectionRange = 8f;
    public float attackRange = 1.5f;
    public float attackCooldown = 2f;

    [Header("Combat Class")]
    [Tooltip("Finisher gibi sistemlerin bu dusmani nasil yorumlayacagini belirler. Elite durumu runtime'da ayri da yukselebilir.")]
    public EnemyCombatClass combatClass = EnemyCombatClass.Normal;

    [Header("Defense V1")]
    [Tooltip("HP'ye ek olarak Stability, Broken, Armor/Guard ve ilerideki special defense hook ayarlari.")]
    public EnemyDefenseSettings defense = new EnemyDefenseSettings();

    [Header("Taraf (form rotasi)")]
    [Tooltip("Insan/Seytan tarafi. Form secildikten sonra kahramanin karsi tarafi agirlikla gelir (Docs/design/form-sistemi.md).")]
    public EnemyFaction faction = EnemyFaction.Unassigned;
    [Tooltip("Rota bu dusmani karsi tarafa cevirdiginde yerine gelecek ayni roldeki dusman. Bossa yoksa degistirilmez.")]
    public EnemySO routeCounterpart;

    [Header("Boss")]
    [Tooltip("Yalniz boss'lar: hamle listesi ve repliklar (Docs/design/boss-saldirilari.md). Bossa yoksa eski davranis.")]
    public BossProfileSO bossProfile;

    [Tooltip("Yer tutucu govde: bu verinin kendi 3D govdesi yoksa (tasarlanmamis boss) bu dusman verisinin govdesini giyer. " +
             "Bossa sinif turunun govdesi (Docs/design/kosu-yapisi.md).")]
    public EnemySO bodyStandIn;

    [Header("Karar motoru (F3)")]
    [Tooltip("Hamle listesi. Bos ise dusman turunun kod varsayilani kullanilir (EnemyMoveLibrary).")]
    public EnemyMoveSetSO moveSet;

    [Header("Ganimet")]
    [Tooltip("Bu dusmanin ganimet tablosu. Bos ise kod varsayilani (LootDefaults) kullanilir.")]
    public LootTableSO lootTable;
}

public enum EnemyFaction
{
    Unassigned,
    Human,
    Demon
}

public enum WardenProtectPriority
{
    None,
    RangedSupport
}

public enum EnemyCombatClass
{
    Normal,
    Elite,
    MiniBoss,
    Boss
}
