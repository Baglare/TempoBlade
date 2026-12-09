/// <summary>
/// K22: kalici silah kimlikleri. Gorunen addan, WeaponSO.weaponName'den ve asset GUID'sinden bagimsizdir; kayit anahtari
/// ve silah -> kit eslemesi bunlari kullanir. Bir kimlik atandiktan sonra DEGISMEZ; silah yeniden adlandirilirsa yalniz
/// displayNameTr degisir. Yeni silah yeni kimlik alir, eski kimlik baska silaha verilmez. Saf veri.
/// </summary>
public static class WeaponIds
{
    public const string YetimCelik = "w_yetim_celik";
    public const string Igne = "w_igne";
    public const string FayHatti = "w_fay_hatti";
    public const string KirikAkor = "w_kirik_akor";
    public const string IkizKiymik = "w_ikiz_kiymik";
    public const string Dikilitas = "w_dikilitas";
    public const string SonCinlama = "w_son_cinlama";
    public const string OndenGiden = "w_onden_giden";
    public const string KalanIplik = "w_kalan_iplik";
    public const string CokenYildiz = "w_coken_yildiz";
    public const string BirbiriniArayan = "w_birbirini_arayan";
    public const string DogumPencesi = "w_dogum_pencesi";
    public const string AnneninKiliciAlinan = "w_annenin_kilici_alinan";
    public const string AnneninKiliciVerilen = "w_annenin_kilici_verilen";
    public const string BabaninBoynuzuAlinan = "w_babanin_boynuzu_alinan";
    public const string BabaninBoynuzuVerilen = "w_babanin_boynuzu_verilen";

    public static readonly string[] All =
    {
        YetimCelik, Igne, FayHatti, KirikAkor, IkizKiymik, Dikilitas, SonCinlama, OndenGiden, KalanIplik, CokenYildiz,
        BirbiriniArayan, DogumPencesi, AnneninKiliciAlinan, AnneninKiliciVerilen, BabaninBoynuzuAlinan, BabaninBoynuzuVerilen
    };
}
