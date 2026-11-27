/// <summary>
/// Catlak Ayna: secilmis formu obur tarafa cevirir (Docs/design/form-sistemi.md, bolum 6).
/// Bedel altindir (HeroFormTuningSO.crackedMirrorGoldCost). Eski formun acik T3 dugumleri kapatilir,
/// perk puanlari iade edilir. Form secilmemisse (Karma) kullanilamaz.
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
        int released = AxisProgressionManager.Instance != null
            ? AxisProgressionManager.Instance.ReleaseFormT3Nodes(previous)
            : 0;

        HeroFormState.SetForm(Opposite(previous));
        reason = released > 0 ? $"{released} T3 düğümü iade edildi." : string.Empty;
        return true;
    }
}
