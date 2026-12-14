/// <summary>Fay Hatti kitinin saf tanimi (K20): metinler, Yeminler ve butun sayisal baslangic degerleri.</summary>
/// <remarks>
/// Kimlik: kilic, tek rakibe biriken "fay" baskisi. Yetim Celik ritmi, Fay Hatti AYNI rakibe israri odullendirir.
/// Butce dayanagi: Yetim Celik (Ses dalgasi 0.35 x isabet, Akort denge 0.6 x isabet, Kanon 14 sn) ve Igne (yansima
/// 0.25 / 0.40 / 0.50, Mekik 0.8 x taban, Sok 12 sn). Sayilar ilk uygulama degeridir; nihai denge degildir.
/// </remarks>
public static class FayHattiKitDef
{
    public const string OathOverdrive = WeaponKitCatalog.FayHatti + "_oath_overdrive";
    public const string OathCadence = WeaponKitCatalog.FayHatti + "_oath_cadence";
    public const string OathParry = WeaponKitCatalog.FayHatti + "_oath_parry";

    public const int MaxPressure = 4;
    public const int OverdriveExtraPressure = 2;
    public const int MythicMinPressure = 3;
    public const int SesMinPressure = 2;

    public static WeaponKitDef Build()
    {
        var d = new WeaponKitDef(WeaponKitCatalog.FayHatti)
        {
            akortName = "Fay Baskısı",
            akortDescription = "Aynı rakibe art arda inen gerçek isabetler fay baskısı biriktirir (en çok " + MaxPressure
                + "). Fay hedefine inen sonraki isabet, baskıya göre ek hasar ve denge hasarı verir. Iska, uzun ara ya da başka rakibe dönmek fayı kapatır.",
            sesName = "Artçı",
            sesDescription = "T2 ve üstünde fay en az " + SesMinPressure
                + " baskıya ulaşınca fay hedefine inen her ağır isabet artçı doğurur; T3'te artçı daha serttir.",
            abilityName = "Fay Kırılması",
            abilityDescription = "Kısa bir hazırlıktan sonra nişan yönünde uzun, dar bir yarık açar. Hazırlıkta Dash atarsan ya da hasar alırsan kesik düşer. "
                + "Yarıkta kalan fay hedefi biriken bütün baskıyı ek hasar olarak alır. Önünde rakip yoksa bekleme harcanmaz.",
            abilityCooldown = 14f,
            mythicName = "Kırık Zemin",
            mythicDescription = "Fay baskısı " + MythicMinPressure
                + " ve üstündeyken fay hedefine inen ağır isabetler ek hasar ve ağır denge hasarı verir. Baskı düşünce yalnız bu güç kapanır.",
            oaths = new[]
            {
                new KitOathDef(OathOverdrive, "Derin Fay", SkillTreeIds.Overdrive,
                    "Fay baskısının üst sınırı " + OverdriveExtraPressure + " artar (en çok " + (MaxPressure + OverdriveExtraPressure) + ")."),
                new KitOathDef(OathCadence, "Ölçülü Kırık", SkillTreeIds.Cadence,
                    "Fay hedefine inen Vurgu isabeti bir yerine iki baskı ekler."),
                new KitOathDef(OathParry, "Fay Bekçisi", SkillTreeIds.Parry,
                    "Fay hedefinin saldırısını savuşturmak fayı açık tutar ve bir baskı ekler."),
            }
        };

        d.Param("akort_window", 1.4f, "Ardisik isabetler arasi en uzun ara (sn). Igne'nin dikis baglama penceresi 1.5 sn; tek hedefte biraz daha dar.")
         .Param("akort_max_pressure", MaxPressure, "Baski ust siniri. Dort kombo adimi: tam zincirde baski dolar, sonsuz buyumez.")
         .Param("akort_per_pressure", 0.06f, "Baski basina ek ikincil hasar (isabetin payi). Tam baskida 0.24 ~ Igne Akort yansimasi 0.25.")
         .Param("akort_stability_per_pressure", 0.15f, "Baski basina ek denge hasari (isabetin payi). Tam baskida 0.6 = Yetim Celik Akort denge bonusu.")
         .Param("ses_min_tier", 2f, "Ses kademe esigi (T2). S12: T2/T3'te her uygun agir isabet.")
         .Param("ses_min_pressure", SesMinPressure, "Artci icin isabetten sonraki en az baski. Iki ardisik isabet: tek acilis vurusu artci dogurmasin.")
         .Param("ses_heavy_bonus", 0.35f, "T2 artci ek hasari (agir isabetin payi) = Yetim Celik Ses dalgasi 0.35.")
         .Param("ses_heavy_bonus_t3", 0.5f, "T3 artci ek hasari = Igne'nin en yuksek yansima payi 0.5.")
         .Param("ses_heavy_stability", 0.6f, "Artci denge hasari (isabetin payi) = Yetim Celik Akort denge bonusu.")
         .Param("ability_windup", 0.5f, "Fay Kirilmasi hazirligi (sn): uzun ve taahhutlu; Dash ya da hasar iptal eder.")
         .Param("ability_length", 6f, "Yarik uzunlugu (birim). Uzun dogrusal kesik.")
         .Param("ability_half_width", 0.55f, "Yarik yari genisligi (birim). Dar: genis alan silahi degil.")
         .Param("ability_damage", 1.1f, "Yarigin her rakibe ikincil hasari (taban vurus x). Kanon tekrar toplami ~1.8; tek kesik oldugu icin daha dusuk.")
         .Param("ability_per_pressure", 0.25f, "Fay hedefinin bosaltilan baski basina ek hasari (taban vurus x). Tam baskida +1.0.")
         .Param("ability_max_targets", 6f, "Yarigin vurdugu en cok rakip (sinirsiz cok hedef olmasin).")
         .Param("mythic_min_pressure", MythicMinPressure, "Aclik esigi: baski uc ve ustu (tam zincirin cogu).")
         .Param("mythic_heavy_bonus", 0.3f, "Aclikta agir isabetin ek hasari (isabetin payi). T3 artciyla toplami 0.8 ~ Igne Mekik 0.8.")
         .Param("mythic_heavy_stability", 0.8f, "Aclikta agir isabetin ek denge hasari (isabetin payi). Ikincil hasar gard/denge kirmaz.")
         .Param("oath_overdrive_extra_pressure", OverdriveExtraPressure, "Derin Fay: baski sinirina eklenen basamak.")
         .Param("oath_cadence_accent_gain", 2f, "Olculu Kirik: Vurgu isabetinin baski artisi (normal 1).")
         .Param("oath_parry_gain", 1f, "Fay Bekcisi: fay hedefinin saldirisini savusturmanin baski artisi (tehdit basina bir).");
        return d;
    }
}
