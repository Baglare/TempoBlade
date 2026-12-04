using System;
using UnityEngine;

/// <summary>
/// Paket 5: oda verisi (RoomSO varlik adi) -> arena ortam prefab'i. RoomSO'ya alan eklenmez; eslesme burada tutulur ve
/// AstralArenaBuilder yazar. Eslesmesi olmayan oda eski dilim arenasiyla (SliceRoom) kurulur.
/// </summary>
[CreateAssetMenu(menuName = "TempoBlade/Astral/Arena Katalogu", fileName = "AstralArenaCatalog")]
public class AstralArenaCatalog : ScriptableObject
{
    public const string AssetPath = "Assets/_Project/AstralSlice/Data/AstralArenaCatalog.asset";

    [Serializable]
    public struct Entry
    {
        [Tooltip("RoomSO varlik adi (Room_01, Route_Human_02 ...).")]
        public string room;
        [Tooltip("Arena ortam prefab'i (AstralArenaData tasir).")]
        public GameObject arena;
    }

    public Entry[] entries = new Entry[0];

    /// <summary>Yarik kurallari: kim duser, hangi darbe "agir" sayilir. Veride durur, kod sabiti degildir.</summary>
    [Serializable]
    public class RiftRules
    {
        [Tooltip("Agir darbe esigi: darbenin denge (gard) baskisi / dusmanin en cok dengesi. Baski silahin " +
                 "stabilityDamageMultiplier ve eylem carpanlarindan gelir; silah adi ya da turu okunmaz. Dengeyi kiran darbe her zaman agirdir.")]
        [Range(0.05f, 1f)] public float heavyPressure01 = 0.3f;
        [Tooltip("Siradan (Normal) dusmanlar yariga duser mi.")]
        public bool normalFalls = true;
        [Tooltip("Elitler yariga duser mi (kullanici karari 2026-12-04: evet, once tutunarak).")]
        public bool eliteFalls = true;
        [Tooltip("Elit tutunmasi (sn): kenarda agir darbe alan elit hemen dusmez, bu sure kenarda tutunup sendeler. " +
                 "Bu sirada gelen ikinci bir birincil vurus onu dusurur; gelmezse toparlanip yariktan uzaklasir. 0 = hemen duser.")]
        [Range(0f, 3f)] public float eliteTeeterSeconds = 1.1f;
        // Boss ve mini boss hic dusmez (sinif verisi EnemySO.combatClass); tek tek muafiyet IRiftFallImmune ile.
    }

    public RiftRules rift = new RiftRules();

    public GameObject Find(string roomName)
    {
        if (string.IsNullOrEmpty(roomName) || entries == null) return null;
        foreach (Entry e in entries)
            if (e.room == roomName) return e.arena;
        return null;
    }
}
