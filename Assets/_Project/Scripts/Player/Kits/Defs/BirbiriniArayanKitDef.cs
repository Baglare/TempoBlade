/// <summary>
/// Birbirini Arayan kitinin saf tanimi (K20): metinler, Yeminler ve butun sayisal baslangic degerleri.
/// Kimlik: iki kilic birbirini arar; eylem turunu degistirdikce (isabet, Parry, Dash, Clash) Uyum birikir ve gecis
/// isabetleri guclenir. Ikinci kilic (Duet) kombo bitirisinde ayni hedefe ya da yakindaki BASKA bir dusmana iner.
/// Ikiz Kiymik'tan ayrimi: tek bir Dash->isabet cifti degil, tur cesitliligi; etki birikimli ve yakin ikinci hedefi arar.
/// Sayilar ilk uygulama degeridir, nihai denge onayi degildir (manuel denge kabulu acik).
/// </summary>
public static class BirbiriniArayanKitDef
{
    public const string OathCadence = WeaponKitCatalog.BirbiriniArayan + "_oath_cadence";
    public const string OathDash = WeaponKitCatalog.BirbiriniArayan + "_oath_dash";
    public const string OathParry = WeaponKitCatalog.BirbiriniArayan + "_oath_parry";

    public static WeaponKitDef Build()
    {
        var d = new WeaponKitDef(WeaponKitCatalog.BirbiriniArayan)
        {
            akortName = "Uyum",
            akortDescription = "Başarılı eyleminin türünü değiştirdikçe (isabet, Parry, Dash, Clash; araları en çok 2,5 sn) Uyum bir basamak artar (en çok 4). Başka bir eylemden sonra gelen ilk isabet basamak başına vuruş hasarının %8'i kadar ek hasar verir. Iska, savunma hatası ya da hasar Uyumu sıfırlar.",
            sesName = "Düet",
            sesDescription = "T2 ve üstünde kombo bitirişinin isabeti ikinci kılıcı çağırır: vuruş hasarının %40'ı. 2,2 m içinde başka bir düşman varsa ikinci kılıç onu arar.",
            abilityName = "Karşılıklı Dans",
            abilityDescription = "0,12 sn arayla dört kesik, nişanın 35° sağına ve soluna dönüşümlü: 2,4 m, 70°'lik yaylar, her biri silah hasarının %35'i. Hasar alırsan kalan kesikler düşer. Önünde düşman yoksa bekleme harcanmaz.",
            abilityCooldown = 12f,
            mythicName = "Sonsuz Düet",
            mythicDescription = "Uyum 4 basamaktayken her geçiş isabeti de Düet'i çağırır (kademe ve bitiriş şartı yok). Uyum düşünce yalnız bu güç kapanır.",
            oaths = new[]
            {
                new KitOathDef(OathCadence, "Kesintisiz", SkillTreeIds.Cadence,
                    "Tamamladığın Ölçü kalıbı da Uyum için ayrı bir eylem türü sayılır."),
                new KitOathDef(OathDash, "Adım Adım", SkillTreeIds.Dash,
                    "Başka bir eylemden sonra gerçek bir saldırıdan Dash ile kaçmak Uyumu iki basamak artırır (tavan yine 4)."),
                new KitOathDef(OathParry, "Karşı Ezgi", SkillTreeIds.Parry,
                    "Başarılı Parry, savuşturduğun düşmana ikinci kılıcı gönderir: silah hasarının %40'ı."),
            }
        };

        // Akort: Uyum
        d.Param("akort_gap", 2.5f, "Eylemler arasi en uzun sure (sn): cekirdekteki cesitli eylem zinciri (VariedChainTracker 3 sn) biraz siki.")
         .Param("akort_max_steps", 4f, "Uyum ust siniri: dort ayri eylem turu (isabet, Parry, Dash, Clash).")
         .Param("akort_per_step", 0.08f, "Basamak basina gecis isabeti payi; tavan 4 x 0,08 = 0,32 (Yanki 0,35'in alti, surekli bakim ister).")
         // Ses: Duet
         .Param("ses_min_tier", 2f, "Mevcut iki kitte Ses T2'de acilir.")
         .Param("ses_duet", 0.40f, "Ikinci kilic payi; Igne T2 yansimasi 0,4 ile ayni (kombo basina bir kez).")
         .Param("ses_seek_radius", 2.2f, "Ikinci kilicin baska dusman aradigi yaricap (m, hedef cevresi): yakin, genis alan degil.")
         // Aktif: Karsilikli Dans
         .Param("ability_cuts", 4f, "Kesik sayisi (ust sinir).")
         .Param("ability_interval", 0.12f, "Kesikler arasi sure (sn): hizli dizi; toplam ~0,36 sn.")
         .Param("ability_range", 2.4f, "Kesik yayinin erisimi (m): cift kilic erisimi + adim.")
         .Param("ability_arc", 70f, "Kesik yayi (derece): hancerden genis, tek kesik genis alan degil.")
         .Param("ability_side_angle", 35f, "Kesiklerin nisandan sapmasi (derece, saga/sola donusumlu): yonlu dans.")
         .Param("ability_damage", 0.35f, "Kesik basina silah hasari orani; tek hedefe en cok 4 x 0,35 = 1,4 (Kanon 3 x 0,6 = 1,8 alti).")
         .Param("ability_front_arc", 180f, "Etkinlestirme sarti: onundeki yarim dairede (bu yayda, erisimde) dusman olmali.")
         // Aclik: Sonsuz Duet
         .Param("mythic_steps", 4f, "Aclik esigi: Uyum tavanda.")
         // Yeminler
         .Param("oath_dash_step", 2f, "Adim Adim: Dash gecisi iki basamak (tavan yine 4).")
         .Param("oath_parry_duet", 0.40f, "Karsi Ezgi: Parry basina ikinci kilic payi (silah hasari orani, tehdit kokune bir kez).");
        return d;
    }
}
