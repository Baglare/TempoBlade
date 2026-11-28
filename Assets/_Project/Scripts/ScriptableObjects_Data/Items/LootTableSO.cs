using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Bir ganimet girdisinin agirligini artiran baglam (vurus tipi / silah turu).</summary>
public enum LootBiasKey
{
    WeaponType = 0,
    DashHit = 1,
    Parried = 2,
    Clashed = 3,
    AccentHit = 4,
    HighTempo = 5,
    Finisher = 6
}

[Serializable]
public class LootBias
{
    public LootBiasKey key;
    [Tooltip("key = WeaponType ise hangi silah turu.")]
    public WeaponType weaponType;
    [Tooltip("Baglam gecerliyse girdi agirligi bu kadar carpilir.")]
    public float multiplier = 2f;
}

[Serializable]
public class LootEntry
{
    public string itemId;
    public float weight = 1f;
    public int minCount = 1;
    public int maxCount = 1;
    public List<LootBias> biases = new List<LootBias>();
}

[Serializable]
public class GuaranteedDrop
{
    public string itemId;
    public int count = 1;
    [Tooltip("Acik: oyuncu bu esyaya zaten sahipse dusmez (anahtar esyalar icin).")]
    public bool onlyIfNotOwned = true;
}

/// <summary>Dusman (ya da sandik) ganimet tablosu. Secim mantigi tuketen koddadir; burasi yalniz veridir.</summary>
[CreateAssetMenu(fileName = "New Loot Table", menuName = "TempoBlade/Loot Table")]
public class LootTableSO : ScriptableObject
{
    [Range(0f, 1f)] public float dropChance = 1f;
    [Min(1)] public int rolls = 1;
    [Tooltip("Birden cok yanlilik ust uste binse de bir girdinin agirlik carpani bunu asmaz.")]
    public float maxBiasMultiplier = 4f;

    public List<LootEntry> entries = new List<LootEntry>();
    public List<GuaranteedDrop> guaranteed = new List<GuaranteedDrop>();
}
