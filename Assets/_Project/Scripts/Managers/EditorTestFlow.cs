using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Yalnizca Unity Editor'de: "Test Akisi" aciksa run'in oda sirasi test odalariyla degistirilir
/// (menu: TempoBlade/Test/Test Akisini Ac-Kapat). Sahne ve RunManager verisi degismez; build'i etkilemez.
/// </summary>
public static class EditorTestFlow
{
    public const string EnabledKey = "TempoBlade.TestFlow.Enabled";
    public const string RoomsKey = "TempoBlade.TestFlow.Rooms";

    public static void Apply(RunManager run)
    {
#if UNITY_EDITOR
        if (SaveSandbox.Active && !SaveSandbox.DevSession) return; // dilim kendi oda sirasini kullanir; kullanicinin test akisi onu ezmesin
        if (run == null || !UnityEditor.EditorPrefs.GetBool(EnabledKey, false)) return;

        string joined = UnityEditor.EditorPrefs.GetString(RoomsKey, "");
        var rooms = new List<RoomSO>();
        foreach (string path in joined.Split('|'))
        {
            if (string.IsNullOrEmpty(path)) continue;
            var room = UnityEditor.AssetDatabase.LoadAssetAtPath<RoomSO>(path);
            if (room != null) rooms.Add(room);
        }

        if (rooms.Count == 0)
        {
            Debug.LogWarning("EditorTestFlow: test akisi acik ama oda bulunamadi. TempoBlade/Test menusunden yeniden kur.");
            return;
        }

        run.roomSequence = rooms;
        Debug.Log($"<color=#22D3EE>TEST AKISI AKTIF</color>: {rooms.Count} oda ({string.Join(" > ", rooms.ConvertAll(r => r.roomName))}).");
#endif
    }
}
