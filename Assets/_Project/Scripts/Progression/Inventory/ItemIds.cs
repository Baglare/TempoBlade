/// <summary>Esya kimlikleri (kayitta metin olarak saklanir; degistirme).</summary>
public static class ItemIds
{
    // Genel malzeme
    public const string HamDemir = "ham_demir";

    // Tur malzemeleri (silah turune bagli)
    public const string KivilcimCeligi = "kivilcim_celigi"; // Sword
    public const string GolgeLifi = "golge_lifi";           // DualBlades
    public const string YankiCami = "yanki_cami";           // Katana
    public const string KizilCevher = "kizil_cevher";       // Greatsword
    public const string RuhIpligi = "ruh_ipligi";           // Scythe
    public const string DeliciKristal = "delici_kristal";   // Spear
    public const string YogunDemir = "yogun_demir";         // WarHammer
    public const string IkizOz = "ikiz_oz";                 // DualSwords

    // Ozel malzeme
    public const string TavlamaTasi = "tavlama_tasi";
    public const string UyanisOzu = "uyanis_ozu";

    // Benzersiz (anahtar) esyalar
    public const string OrsParcasi = "ors_parcasi";
    public const string SeytanBoynuzu = "buyuk_seytan_boynuzu";
    public const string EbeveynMuhru = "ebeveynin_muhru";

    /// <summary>Nabiz tokeni plaklarinin on eki.</summary>
    public const string PlakPrefix = "plak_";

    /// <summary>Token (PulseTokenId enum adi) icin plak kimligi: "plak_" + kucuk harf (invariant).</summary>
    public static string PlakFor(string tokenEnumName)
    {
        return PlakPrefix + (tokenEnumName ?? string.Empty).ToLowerInvariant();
    }

    /// <summary>Silah turunun tur malzemesi. Unknown ve DemonHand icin HamDemir.</summary>
    public static string TypeMaterialFor(WeaponType type)
    {
        switch (type)
        {
            case WeaponType.Sword: return KivilcimCeligi;
            case WeaponType.DualBlades: return GolgeLifi;
            case WeaponType.Katana: return YankiCami;
            case WeaponType.Greatsword: return KizilCevher;
            case WeaponType.Scythe: return RuhIpligi;
            case WeaponType.Spear: return DeliciKristal;
            case WeaponType.WarHammer: return YogunDemir;
            case WeaponType.DualSwords: return IkizOz;
            default: return HamDemir;
        }
    }
}
