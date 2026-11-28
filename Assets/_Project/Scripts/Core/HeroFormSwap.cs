/// <summary>
/// Catlak Ayna: secilmis formu obur tarafa cevirir (Docs/design/form-sistemi.md, bolum 6).
/// Bedel altindir (HeroFormTuningSO.crackedMirrorGoldCost). Eski formun skill tree perk'leri silinir (SkillTreeManager),
/// form puanlari iade edilir, ortak form seviyesi korunur. Form secilmemisse (Karma) kullanilamaz.
/// </summary>
public static class HeroFormSwap
{
    public static int GoldCost => HeroFormTuning.Asset.crackedMirrorGoldCost;

    public static TempoBladeForm Opposite(TempoBladeForm form)
    {
        return form == TempoBladeForm.Human ? TempoBladeForm.Demon
            : form == TempoBladeForm.Demon ? TempoBladeForm.Human
            : TempoBladeForm.None;
    }

    public static bool CanSwap(out string reason)
    {
        reason = string.Empty;
        if (!HeroFormState.HasChosen)
        {
            reason = "Henüz bir form seçmedin.";
            return false;
        }

        if (SaveManager.Instance == null || SaveManager.Instance.data == null)
        {
            reason = "Kayıt bulunamadı.";
            return false;
        }

        if (SaveManager.Instance.data.totalGold < GoldCost)
        {
            reason = $"Yetersiz altın ({GoldCost} gerekli).";
            return false;
        }

        return true;
    }

    public static bool TrySwap(out string reason)
    {
        if (!CanSwap(out reason))
            return false;

        if (!SaveManager.Instance.SpendGold(GoldCost))
        {
            reason = "Altın harcanamadı.";
            return false;
        }

        TempoBladeForm previous = HeroFormState.Current;
        // Yeni skill tree: eski formun agacindaki perk'ler silinir, harcanan form puanlari iade olur, ortak form seviyesi korunur.
        int released = SkillTreeManager.EnsureInstance().ReleaseFormPerks(previous);

        HeroFormState.SetForm(Opposite(previous));
        reason = released > 0 ? $"{released} form puanı iade edildi." : string.Empty;
        return true;
    }
}
