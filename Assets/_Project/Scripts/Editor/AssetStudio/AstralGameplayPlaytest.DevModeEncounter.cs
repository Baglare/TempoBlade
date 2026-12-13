using System.Collections;
using UnityEngine;

/// <summary>
/// Developer Mode Play denemesi: Dusmanlar ve Bosslar (gercek odalar, test oturumu). Dort M/K senaryosu (M03 Tuzakci,
/// K13 Sovalye, K13 Heroine, M19 Elyra bicagi) kisa sure calistirilir ve olcum satiri uretmesi beklenir; ayrica dogurma /
/// kaldirma, gercek faz gecisi ve ayni yapilandirmayla yeniden baslatma denenir. Oyuncu Karakter alaninda dokunulmaz yapildi.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static IEnumerator DevScenarioSample(string id, float seconds)
    {
        string started = DevScenarios.Run(id);
        yield return Seconds(0.5);
        yield return Until(() => !DevEncounter.Busy && DevEncounter.InGameplayRoom && RoomManager.Instance.isRoomActive, 40);
        yield return Seconds(seconds);
        DevScenarios.Scenario s = DevScenarios.Find(id);
        string status = s != null && s.status != null ? s.status() : "";
        bool measured = status.Length > 0 && !status.StartsWith("Çalıştırılmadı") && !status.StartsWith("Ölçülemedi")
                        && !status.StartsWith("Oda kuruluyor");
        Check("dev:senaryo:" + id, measured, started + " | " + status);
        report["senaryo_" + id] = status;
    }

    private static IEnumerator DevModeEncounterArea()
    {
        // M03: Room_01 (tuzakcili gercek oda), sonra ayni odada dogurma / kaldirma.
        yield return DevScenarioSample("M03-tuzakci", 12f);
        EnemyBase spawned = DevEncounter.SpawnByName("Enemy_Melee", null);
        Check("dev:dusmanDogur", spawned != null, DevEncounter.LastResult);
        if (spawned != null)
        {
            Check("dev:dusmanKaldir", DevEncounter.Remove(spawned, out string rw), rw);
            yield return Seconds(0.3);
            Check("dev:dusmanKaldirildi", spawned == null, DevEncounter.LastResult);
        }

        yield return DevScenarioSample("K13-heroine", 12f);
        yield return DevScenarioSample("K13-sovalye", 12f);

        // Gercek faz gecisi (boss'un kendi TakeDamage'i ile esik) ve ayni yapilandirmayla yeniden baslatma.
        EnemyBoss boss = DevBossControl.LivingBoss();
        Check("dev:bossVar", boss != null);
        if (boss != null && boss.PhaseCount > 1)
        {
            int before = boss.PhaseIndex;
            bool forced = DevBossControl.ForcePhaseReal(boss, before + 1, out string fw);
            yield return Until(() => boss == null || boss.PhaseIndex > before, 20);
            Check("dev:bossGercekFazGecisi", forced && boss != null && boss.PhaseIndex > before, fw + " " + before + "->" + (boss != null ? boss.PhaseIndex : -1));
        }
        int starts = DevEncounter.Current != null ? DevEncounter.Current.starts : 0;
        int seedBefore = RunManager.Instance != null ? RunManager.Instance.EncounterSeed : -1;
        string room = DevEncounter.Current != null && DevEncounter.Current.room != null ? DevEncounter.Current.room.name : "";
        Check("dev:karsilasmaYenidenBaslat", DevEncounter.Restart(out string rsw), rsw);
        yield return Seconds(0.5);
        yield return Until(() => !DevEncounter.Busy && DevEncounter.InGameplayRoom && RoomManager.Instance.isRoomActive, 40);
        int seedAfter = RunManager.Instance != null ? RunManager.Instance.EncounterSeed : -2;
        // Boss bu odada sonraki dalgada gelebilir; ayni yapilandirma = ayni oda + ayni karsilasma tohumu + yeni baslatma.
        Check("dev:yenidenBaslatAyniYapilandirma", DevEncounter.Current != null && DevEncounter.Current.starts == starts + 1
            && DevEncounter.Current.room != null && DevEncounter.Current.room.name == room && seedAfter == seedBefore,
            room + " baslatma " + (DevEncounter.Current != null ? DevEncounter.Current.starts : -1) + " tohum " + seedBefore + "->" + seedAfter);

        yield return DevScenarioSample("M19-elyra-bicak", 15f);
    }
}
