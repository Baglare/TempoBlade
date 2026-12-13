#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Kimlik kaydi (build, tohumlar, test profili, oda, form, silah, eylem kaydi) ve RNG kontrolu. RNG yalniz test
/// oturumunda degistirilir (DevSession.Mutable); test oturumu disinda normal rastgelelik hic degismez.
/// RunRng.ReplaySeed: kosu akislari (Muhurdar, ganimet, oda kurulumu); RunManager.EncounterSeedPin: karsilasma plani.
/// </summary>
public static class DevIdentity
{
    public static string Build()
    {
        var sb = new StringBuilder(1024);
        RunManager run = RunManager.Instance;
        RoomManager rm = RoomManager.Instance;
        PlayerCombat pc = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
        WeaponSO w = pc != null ? pc.EquippedWeapon : null;
        sb.Append("Zaman: ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append('\n');
        sb.Append("Build: ").Append(BuildInfo.Label).Append('\n');
        sb.Append("Unity: ").Append(Application.unityVersion).Append(" · platform ").Append(Application.platform).Append('\n');
        sb.Append("Oturum: ").Append(DevSession.IsTest ? "TEST · " + DevSession.KindLabel(DevSession.Kind) : "inceleme").Append('\n');
        sb.Append("Kayıt yalıtımı: ").Append(SaveSandbox.Active ? "açık" : "kapalı").Append('\n');
        sb.Append("Sahne: ").Append(SceneManager.GetActiveScene().name).Append('\n');
        sb.Append("Karşılaşma tohumu: ").Append(run != null ? run.EncounterSeed.ToString(CultureInfo.InvariantCulture) : "—")
          .Append(RunManager.EncounterSeedPin.HasValue ? " (iğneli)" : "").Append('\n');
        sb.Append("Tekrar tohumu (RunRng.ReplaySeed): ").Append(RunRng.ReplaySeed.HasValue ? RunRng.ReplaySeed.Value.ToString(CultureInfo.InvariantCulture) : "yok (normal rastgelelik)").Append('\n');
        sb.Append("Oda: ").Append(rm != null && rm.currentRoomData != null ? rm.currentRoomData.name + (rm.currentRoomData.isBossRoom ? " (boss)" : "") : "—");
        if (run != null) sb.Append(" · sıra ").Append(run.roomsCleared + 1).Append('/').Append(run.TotalRoomCount);
        sb.Append('\n');
        sb.Append("Form: ").Append(HeroFormState.Current).Append('\n');
        sb.Append("Silah: ").Append(w != null ? WeaponKeyResolver.KeyOf(w) + " (" + WeaponArchetypeDefaults.ResolveWeaponType(w) + ")" : "—").Append('\n');
        sb.Append("Eylem kaydı (RunReplayLog.RecordActions): ").Append(RunReplayLog.RecordActions ? "açık" : "kapalı").Append('\n');
        return sb.ToString();
    }

    /// <summary>Kimlik + RunReplayLog satirlari ve eylemleri + savas sayaclari + sayac anlik goruntusu. Donus: dosya yolu.</summary>
    public static string Export()
    {
        var sb = new StringBuilder(8192);
        sb.Append("# TempoBlade kimlik kaydı\n\n").Append(Build()).Append('\n');
        sb.Append("## Koşu satırları (RunReplayLog.Lines)\n");
        foreach (string l in RunReplayLog.Lines) sb.Append(l).Append('\n');
        sb.Append("\n## Eylem kaydı (RunReplayLog.Actions, Tür@oda saati)\n");
        foreach (string a in RunReplayLog.Actions) sb.Append(a).Append('\n');
        sb.Append("\n## Koşu saati\n");
        DevRunClock c = DevRunClockDriver.Clock;
        sb.Append("toplam ").Append(c.Total.ToString("0.00", CultureInfo.InvariantCulture)).Append(" sn, aktif ").Append(c.Active.ToString("0.00", CultureInfo.InvariantCulture))
          .Append(" sn, duraklatma ").Append(c.Paused.ToString("0.00", CultureInfo.InvariantCulture)).Append(" sn, yükleme ").Append(c.Loading.ToString("0.00", CultureInfo.InvariantCulture)).Append(" sn\n");
        foreach (DevRunClock.RoomSpan r in c.Rooms)
            sb.Append(r.room).Append(r.boss ? " (boss)" : "").Append(": aktif ").Append(r.active.ToString("0.00", CultureInfo.InvariantCulture))
              .Append(" / toplam ").Append(r.total.ToString("0.00", CultureInfo.InvariantCulture)).Append(r.cleared ? " temizlendi" : "").Append('\n');
        sb.Append("\n## Savaş sayaçları\n").Append(DevCombatStats.Dump());
        sb.Append("\n## Sayaçlar\n").Append(DevPerfCounters.SnapshotText());
        string path = DevPaths.Write("kimlik-" + DevPaths.Stamp() + ".md", sb.ToString());
        DevEventLog.Add(DevEventLog.Cat.Telemetri, "Kimlik kaydı yazıldı: " + path);
        return path;
    }

    public static bool SetReplaySeed(int seed, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        RunRng.ReplaySeed = seed;
        DevEventLog.Add(DevEventLog.Cat.Dev, "Tekrar tohumu (RunRng.ReplaySeed) = " + seed + ". Sonraki oda kurulumundan itibaren geçerli.");
        return true;
    }

    public static bool ClearReplaySeed(out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        RunRng.ReplaySeed = null;
        DevEventLog.Add(DevEventLog.Cat.Dev, "Tekrar tohumu temizlendi (normal rastgelelik).");
        return true;
    }

    public static bool PinEncounterSeed(int seed, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        RunManager.EncounterSeedPin = seed;
        DevEventLog.Add(DevEventLog.Cat.Dev, "Karşılaşma tohumu iğnelendi: " + seed + ".");
        return true;
    }

    public static bool ClearEncounterSeedPin(out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        RunManager.EncounterSeedPin = null;
        DevEventLog.Add(DevEventLog.Cat.Dev, "Karşılaşma tohumu iğnesi kaldırıldı.");
        return true;
    }

    /// <summary>Gecerli (sifir olmayan) rastgele tohum; yalniz tohum uretmek icin (oyun rastgeleligine dokunmaz).</summary>
    public static int NewSeed() => new System.Random().Next(1, int.MaxValue);
}
#endif
