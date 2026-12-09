using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// K23: kosu kaydi (build / oda / form / profil / tohum / eylem). Her oda baslarken tek satir yazar (Player.log'a da
/// duser): bir hata raporundan ayni kosuyu yeniden kurmak icin gereken kimlik. Eylem kaydi (birincil dovus olgulari)
/// yalniz RecordActions acikken tutulur (test erisimi); normal oyunda kapali ve bedelsizdir. Kalici kayda yazilmaz.
/// </summary>
public static class RunReplayLog
{
    private const int MaxLines = 64, MaxActions = 4096;
    private static readonly List<string> lines = new List<string>();
    private static readonly List<string> actions = new List<string>();
    private static float roomStartedAt;
    private static bool listening;

    /// <summary>Test erisimi: birincil dovus olgularini (tur, oda saati, dusman sirasi) kaydeder.</summary>
    public static bool RecordActions;

    public static IReadOnlyList<string> Lines => lines;
    public static IReadOnlyList<string> Actions => actions;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        lines.Clear();
        actions.Clear();
        RecordActions = false;
        listening = false;
        roomStartedAt = 0f;
    }

    public static void Clear() { lines.Clear(); actions.Clear(); }

    /// <summary>Oda baslarken (RoomManager): kosunun kimlik satiri.</summary>
    public static string NoteRoomStart(RoomSO room)
    {
        if (!listening) { CombatCore.AddFactListener(OnFact); listening = true; }
        roomStartedAt = Time.time;
        RunManager run = RunManager.Instance;
        PlayerCombat pc = Object.FindAnyObjectByType<PlayerCombat>();
        WeaponSO w = pc != null ? pc.EquippedWeapon : null;
        var sb = new StringBuilder(200);
        sb.Append("[Kosu] build=").Append(BuildInfo.Label);
        sb.Append(" | karsilasmaTohumu=").Append(run != null ? run.EncounterSeed.ToString() : "-");
        sb.Append(RunManager.EncounterSeedPin.HasValue ? " (igneli)" : "");
        sb.Append(" | tekrarTohumu=").Append(RunRng.ReplaySeed.HasValue ? RunRng.ReplaySeed.Value.ToString() : "yok");
        sb.Append(" | oda=").Append(run != null ? (run.roomsCleared + 1) + "/" + run.TotalRoomCount : "-");
        sb.Append(' ').Append(room != null ? room.name : "-");
        sb.Append(" | form=").Append(HeroFormState.Current);
        sb.Append(" | silah=").Append(w != null ? WeaponKeyResolver.KeyOf(w) : "-");
        if (w != null)
        {
            sb.Append(" +").Append(SaveManager.Instance != null && SaveManager.Instance.data != null ? SaveManager.Instance.data.GetWeaponLevel(WeaponKeyResolver.KeyOf(w)) : 0);
            sb.Append(' ').Append(WeaponProgressionService.GetWeaponRarity(w));
            string oath = WeaponProgressionService.GetActiveOathId(w);
            if (!string.IsNullOrEmpty(oath)) sb.Append(" yemin=").Append(oath);
        }
        sb.Append(" | armagan=").Append(SealBoonRun.Owned.Count);
        sb.Append(" | yalitim=").Append(SaveSandbox.Active ? "evet" : "hayir");
        string line = sb.ToString();
        if (lines.Count >= MaxLines) lines.RemoveAt(0);
        lines.Add(line);
        Debug.Log(line);
        return line;
    }

    private static void OnFact(CombatFact f)
    {
        if (!RecordActions || !f.IsPrimary || actions.Count >= MaxActions) return;
        actions.Add(f.kind + "@" + (Time.time - roomStartedAt).ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
    }
}
