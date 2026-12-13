using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Developer Mode Play denemesi: Karakter ve Savas alanlari (test oturumunda gercek bir Gameplay odasinda).
/// Durum yazma, silah takma, hitbox erisimi ve uc M/K senaryosunun (K20 Fay Hatti, K49 Igne/Ikiz, K49 Babanin Boynuzu)
/// gercek eylem kapisindan calisip olcum uretmesi denenir. Senaryolar duzeltmez, olcer.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static IEnumerator DevModeEnterGameplay()
    {
        if (SceneManager.GetActiveScene().name == "Gameplay" && DevPlayer.Combat != null) yield break;
        Check("dev:kosuBaslat", DevProgress.StartRunFromHub(out string why), why);
        yield return Until(() => SceneManager.GetActiveScene().name == "Gameplay" && DevPlayer.Combat != null, 40);
        yield return Seconds(1.5);
        Check("dev:gameplayOdasi", DevPlayer.Combat != null, SceneManager.GetActiveScene().name);
    }

    private static IEnumerator DevModeCombatArea()
    {
        yield return DevModeEnterGameplay();
        PlayerCombat pc = DevPlayer.Combat;
        if (pc == null) yield break;

        Check("dev:karakterDokunulmaz", DevCharacterOps.SetInvulnerable(true, out string w) && DevCharacterOps.Invulnerable, w);
        Check("dev:karakterCan", DevCharacterOps.SetHealth(37f, out w) && Mathf.Approximately(pc.CurrentHealth, 37f), w + " " + pc.CurrentHealth);
        DevCharacterOps.SetHealth(pc.maxHealth, out _);
        Check("dev:karakterKademe", DevCharacterOps.SetTier(2, out w) && TempoManager.Instance != null && TempoManager.Instance.CurrentTier == TempoManager.TempoTier.T2, w);
        DevCharacterOps.SetTier(0, out _);

        WeaponSO igne = DevWeaponCatalog.Find(WeaponIds.Igne) ?? DevWeaponCatalog.All.Select(e => e.weapon).FirstOrDefault(x => x != null);
        Check("dev:silahTak", igne != null && DevCharacterOps.EquipWeapon(igne, out w) && pc.currentWeapon == igne, w + " " + (igne != null ? igne.name : "-"));
        Check("dev:hitboxErisim", DevHitboxView.TryPlayerReach(pc, out float inner, out float outer, out float arc) && outer > inner && arc > 0f,
            outer.ToString("F2") + " / " + arc.ToString("F0"));

        // Uc senaryo: gercek eylem kapisindan saldiri, olcum satiri.
        foreach (string id in new[] { DevCombatScenarios.FayHattiId, DevCombatScenarios.IgneIkizId, DevCombatScenarios.BabaId })
        {
            DevAttackRecorder.Clear();
            string started = DevScenarios.Run(id);
            yield return Until(() => DevCombatScenarios.Running, 3);
            yield return Until(() => !DevCombatScenarios.Running, 90);
            if (DevCombatScenarios.Running) DevCombatScenarios.Stop();
            string status = id == DevCombatScenarios.FayHattiId ? DevCombatScenarios.StatusFayHatti()
                : id == DevCombatScenarios.IgneIkizId ? DevCombatScenarios.StatusIgneIkiz() : DevCombatScenarios.StatusBaba();
            int contacts = DevAttackRecorder.Records.Count(r => !float.IsNaN(r.firstHitAt));
            Check("dev:senaryo:" + id, DevCombatScenarios.Accepted > 0 && DevAttackRecorder.Records.Count > 0 && contacts > 0,
                started + " | kabul " + DevCombatScenarios.Accepted + "/" + DevCombatScenarios.Requested + " temas " + contacts + " | " + status);
            report["senaryo_" + id] = status;
        }
        DevDummy.ClearSpawned();
    }
}
