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

    public GameObject Find(string roomName)
    {
        if (string.IsNullOrEmpty(roomName) || entries == null) return null;
        foreach (Entry e in entries)
            if (e.room == roomName) return e.arena;
        return null;
    }
}
