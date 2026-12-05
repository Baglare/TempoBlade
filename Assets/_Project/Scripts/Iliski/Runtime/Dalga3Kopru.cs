using UnityEngine;

/// <summary>
/// Dalga 3 entegrasyon koprusu: boss'lar (3F) ile iliski sistemi (3C) arasindaki baglar tek yerde. Bagimlilik tek yonlu kalir:
/// boss kodu yalniz kendi olaylarini yayar, burasi onlari 3C'nin hikaye olaylarina ve yoldas listesine baglar.
///  - Heroine'in Dokuz Ay zinciri (Resources/Bosses/HeroineFormChain) Egitim Alani'nin formlarina (HeroineForms.Source).
///  - Sovalye dustu -> HikayeOlaylari.SovalyeYenildi (Silahtar "Pervaz" adim 2).
///  - Komutan emir kagidini dusurdu -> HikayeOlaylari.EmirKagidi (Lilith "Emir" adim 1).
///  - Komutan'in "Yanindakini al!" emri odadaki hedef alinabilir yoldasi gorur (CompanionRoster.Active).
///  - Heroine faz 3 basladi -> HeroineFaz3Goruldu (Ayaz "Dokuzuncu" adim 2).
///  - Pencere sonucu: Heroine aciklikta olduruldu -> HeroinePenceredeOldu (Ayaz: "Sozunu kestin."). Ebeveyn olduruldu
///    (aciklikta alinan ya da "oldur" dalinin obur ebeveyni) -> HeroineOldu / DemonKingOldu (Silahtar / Lilith kirginligi).
///  - Kahramanin adi (HikayeAdlari.Kahraman, "Edge") saniye anina verilir (BossHeroName.Provider); ilk kez soylenince
///    HikayeOlaylari.AdSoylendi (Ebe "Adsiz kayit" adim 2).
/// </summary>
public static class Dalga3Kopru
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bind()
    {
        HeroineFormChainSO so = Resources.Load<HeroineFormChainSO>(HeroineFormChainSO.ResourcePath);
        HeroineForms.Source = new HeroineFormsFromChain(
            so != null && so.forms != null && HeroineFormChain.Validate(so.forms).Count == 0 ? so.forms : HeroineFormChain.Default());

        KnightScript.KnightFell -= OnKnightFell;
        KnightScript.KnightFell += OnKnightFell;
        CommanderScript.OrderPaperDropped -= OnOrderPaper;
        CommanderScript.OrderPaperDropped += OnOrderPaper;
        CommanderScript.CompanionProvider = ActiveCompanion;
        ParentScript.Phase3Began -= OnPhase3;
        ParentScript.Phase3Began += OnPhase3;
        ParentScript.WindowRecorded -= OnWindow;
        ParentScript.WindowRecorded += OnWindow;
        BossHeroName.Provider = () => HikayeAdlari.Kahraman;
        ParentScript.HeroNameSpoken -= OnHeroName;
        ParentScript.HeroNameSpoken += OnHeroName;
    }

    private static void OnKnightFell() => HikayeOlaylari.Raise(HikayeOlaylari.SovalyeYenildi);

    private static void OnOrderPaper(Vector2 at) => HikayeOlaylari.Raise(HikayeOlaylari.EmirKagidi);

    private static Transform ActiveCompanion()
    {
        ICompanionTarget c = CompanionRoster.Active;
        return c is Component comp && comp != null ? comp.transform : null;
    }

    private static void OnHeroName(ParentScript parent, string name) => HikayeOlaylari.Raise(HikayeOlaylari.AdSoylendi, name);

    private static void OnPhase3(ParentScript parent)
    {
        if (parent is HeroineScript) HikayeOlaylari.Raise(HikayeOlaylari.HeroineFaz3Goruldu);
    }

    private static void OnWindow(ParentScript parent, ParentWindowOutcome outcome)
    {
        bool heroine = parent is HeroineScript;
        if (heroine && outcome == ParentWindowOutcome.Taken) HikayeOlaylari.Raise(HikayeOlaylari.HeroinePenceredeOldu);
        // Obur ebeveyn yalniz "oldur" dalinda dovulur: Pencere'si nasil biterse bitsin o gece oldurulur.
        bool killed = outcome == ParentWindowOutcome.Taken || (!parent.FirstParent && outcome != ParentWindowOutcome.None);
        if (killed) HikayeOlaylari.Raise(heroine ? HikayeOlaylari.HeroineOldu : HikayeOlaylari.DemonKingOldu);
    }
}
