using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hat 3F: ebeveyn silahlari (yazi-masasi-2.md 4.4). Her silahin iki surumu var: Given ("verilen": aciklik gecti, cumle
/// tamamlandi) ve Taken ("alinan": aciklikta olduruldu). Guc ayni; fark gorunum ve sayfadadir (ahlaki secim guc vermez).
/// Resources/Bosses/ParentWeapons.asset.
/// </summary>
[CreateAssetMenu(fileName = "ParentWeapons", menuName = "TempoBlade/Parent Weapons")]
public class ParentWeaponSetSO : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string id;
        public WeaponSO given;
        public WeaponSO taken;
    }

    public List<Entry> entries = new List<Entry>();

    public WeaponSO Get(string id, ParentWindowOutcome outcome)
    {
        Entry e = entries.Find(x => x != null && x.id == id);
        if (e == null) return null;
        return outcome == ParentWindowOutcome.Taken ? e.taken : outcome == ParentWindowOutcome.Given ? e.given : null;
    }
}
