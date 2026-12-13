using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Developer Mode Play denemesi: Ilerleme ve Dunya/Hikaye alanlari (Hub'da, test oturumunda).
/// Demirci uc kipi birbirine karismaz: onizleme durumu degistirmez, sabit zar tam o zari kullanir, normal zar oyunun zarini.
/// Hikaye onizlemesi gercek durumu (form, ikinci secim) degistirmez.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static IEnumerator DevModeProgressArea()
    {
        // Kaynak ver (test profili): Demirci islemi malzeme/altin ister.
        bool granted = true;
        foreach (ProgressionResourceType t in System.Enum.GetValues(typeof(ProgressionResourceType)))
            granted &= DevProgress.AddPersistent(t, 100000, out _);
        Check("dev:ilerlemeKaynakVer", granted && ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold) >= 100000);

        WeaponSO weapon = null;
        foreach (WeaponSO w in DevSmith.Weapons())
        {
            WeaponUpgradeAttempt a = WeaponProgressionService.BuildAttempt(w, 0);
            if (a.action != WeaponNextAction.LevelUp || !string.IsNullOrEmpty(a.blockedReason) || a.successRate <= 0f) continue;
            foreach (ItemCostLine m in a.missingItems) DevProgress.AddItemPersistent(m.itemId, m.count, out _); // tur malzemesi
            if (WeaponProgressionService.BuildAttempt(w, 0).CanAttempt) { weapon = w; break; }
        }
        Check("dev:demirciSilahBulundu", weapon != null, DevSmith.Weapons().Count + " silah");
        if (weapon != null)
        {
            int lvl0 = WeaponProgressionService.BuildAttempt(weapon, 0).currentLevel;
            DevSmith.Preview p = DevSmith.BuildPreview(weapon, 0, 0.5f);
            int lvl1 = WeaponProgressionService.BuildAttempt(weapon, 0).currentLevel;
            Check("dev:demirciOnizlemeDurumuDegistirmez", p.outcomes.Count > 0 && p.atRoll.HasValue && lvl0 == lvl1, weapon.name + " L" + lvl0);

            WeaponUpgradeAttempt a = WeaponProgressionService.BuildAttempt(weapon, 0);
            DevSmithDice.RollFor(true, a.successRate, out float roll, out _);
            WeaponUpgradeResult r = DevSmith.Execute(weapon, 0, roll, out string why);
            Check("dev:demirciSabitZar", r != null && r.executed && r.succeeded && Mathf.Abs(r.rolledValue - roll) < 1e-6f
                && r.resultingLevel == lvl0 + 1, why + " zar " + roll.ToString("0.0000") + " -> " + (r != null ? r.rolledValue.ToString("0.0000") : "-"));
            Check("dev:demirciSabitZarTekKullanimlik", WeaponProgressionService.DevNextRoll == null);

            WeaponUpgradeAttempt b = WeaponProgressionService.BuildAttempt(weapon, 0);
            foreach (ItemCostLine m in b.missingItems) DevProgress.AddItemPersistent(m.itemId, m.count, out _);
            b = WeaponProgressionService.BuildAttempt(weapon, 0);
            WeaponUpgradeResult n = b.action == WeaponNextAction.LevelUp && b.CanAttempt ? DevSmith.Execute(weapon, 0, null, out why) : null;
            Check("dev:demirciNormalZar", n != null && n.executed && n.rolledValue >= 0f && n.rolledValue <= 1f, why);
        }

        // Hikaye: gorsel onizleme gercek gecis degildir.
        TempoBladeForm formBefore = HeroFormState.Current;
        bool shown = DevStory.PreviewEnding(TempoBladeForm.Human, true, out string pwhy);
        yield return Seconds(0.3);
        bool showing = StoryPanelUI.Instance != null && StoryPanelUI.Instance.IsShowing;
        Check("dev:hikayeOnizlemeGosterildi", shown && showing, pwhy);
        Check("dev:hikayeOnizlemeDurumDegistirmez", HeroFormState.Current == formBefore, formBefore + " -> " + HeroFormState.Current);
        if (showing)
        {
            Button close = StoryPanelUI.Instance.GetComponentInChildren<Button>(false);
            if (close != null) close.onClick.Invoke();
            yield return Seconds(0.4);
        }
        Check("dev:hikayeOnizlemeKapandi", StoryPanelUI.Instance == null || !StoryPanelUI.Instance.IsShowing);
    }
}
