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

        // Gercek cuzdan bakiyesi (totalGold yalniz aynadir).
        if (!ProgressionResourceWalletService.HasPersistentAmount(ProgressionResourceType.Gold, GoldCost))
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

        // Tek kayit islemi: altin, perk iadesi ve form degisimi once bellekte uygulanir, sonra BIR KEZ yazilir. Arada
        // kapanma ya da yazma hatasi diskteki kaydi yarim birakmaz (ya hepsi ya hicbiri; dosya atomik yazilir).
        SaveManager sm = SaveManager.Instance;
        if (!sm.SpendGold(GoldCost, false))
        {
            reason = "Altın harcanamadı.";
            return false;
        }

        TempoBladeForm previous = HeroFormState.Current;
        SkillTreeManager stm = SkillTreeManager.EnsureInstance();
        // Yeni skill tree: eski formun agacindaki perk'ler silinir, harcanan form puanlari iade olur, ortak form seviyesi korunur.
        int released = stm.ReleaseFormPerks(previous, false);

        HeroFormState.SetForm(Opposite(previous), false);
        bool written = sm.TrySave();
        stm.NotifySavedExternally(written); // basarisizsa kirli kalir: sonraki gecis yeniden yazar
        stm.RefreshActivePerks();
        reason = released > 0 ? $"{released} form puanı iade edildi." : string.Empty;
        if (!written) reason = (reason.Length > 0 ? reason + " " : string.Empty) + "Kayıt şu an yazılamadı; tekrar denenecek.";
        return true;
    }
}
