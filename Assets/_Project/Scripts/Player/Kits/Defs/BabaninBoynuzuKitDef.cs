/// <summary>
/// Babanin Boynuzu kitinin saf tanimi (K20). DANISMAN TASLAGI (advisorDraft): calisir prototip, kullanici karari degil.
/// Alinan ve Verilen varyantlari ayni kiti ve gucu kullanir (dallanma yok). Yon: agir taahhut, baski ve yikici guc.
/// Coken Yildiz'dan ayrimi: kirik savunma OKUMAZ; her rakipte biriken "Baski" yukuyle calisir (yuk agir taahhut ve Clash
/// basarisindan dogar, agir vurusla harcanir), aktif yetenegi oyuncunun cevresini bicer ve hasarla bozulmaz.
/// Sayilar ilk uygulama degeridir: mevcut iki kitin butcesinden (Yetim Celik: akort denge 0,6, Ses dalgasi 0,35, Kanon
/// 3 x 0,6, bekleme 14 sn; Igne: yansitma 0,25-0,4, Mekik 0,8, Sok 0,5, bekleme 12 sn) turetildi.
/// </summary>
public static class BabaninBoynuzuKitDef
{
    public const string OathOverdrive = WeaponKitCatalog.BabaninBoynuzu + "_oath_kor";
    public const string OathParry = WeaponKitCatalog.BabaninBoynuzu + "_oath_siper";
    public const string OathCadence = WeaponKitCatalog.BabaninBoynuzu + "_oath_ezgi";

    public static WeaponKitDef Build()
    {
        var d = new WeaponKitDef(WeaponKitCatalog.BabaninBoynuzu)
        {
            advisorDraft = true,
            akortName = "Baskı",
            akortDescription = "Ağır vuruşun ya da kazandığın Clash rakibe Baskı yükler (en çok 3, 5 sn). Baskı yüklü rakibe indirdiğin her ağır isabet, yük başına ek hasar verir.",
            sesName = "Boynuz Darbesi",
            sesDescription = "Tempo 2. kademe ve üstündeyken yükü dolan rakip kısa bir gecikmeyle ağır bir boynuz darbesi yer; darbe ardındaki en çok 2 rakibe de taşar. Yük sıfırlanır.",
            abilityName = "Kök Salış",
            abilityDescription = "Ayaklarını yere gömüp çevreni boynuzlarla biçersin: yakındaki rakiplere ağır hasar ve birer Baskı. Hazırlıkta Dash atarsan bozulur; hasar almak durdurmaz.",
            abilityCooldown = 13f,
            mythicName = "Ocak",
            mythicDescription = "Tempo 2. kademe ve üstündeyken art arda iki ağır saldırın isabet ederse Ocak yanar: ağır vuruş 2 Baskı yükler, yük sınırı 4 olur. Iskalarsan ya da hasar alırsan Ocak söner.",
            oaths = new[]
            {
                new KitOathDef(OathOverdrive, "Kor", SkillTreeIds.Overdrive,
                    "Tempo 3. kademedeyken yük başına ek hasar artar."),
                new KitOathDef(OathParry, "Siper", SkillTreeIds.Parry,
                    "Kusursuz Parry, karşıladığın rakibe Baskı yükler."),
                new KitOathDef(OathCadence, "Ata Ezgisi", SkillTreeIds.Cadence,
                    "Ölçü vurgusu ağır vuruş sayılır: Baskı yükler ve yükten beslenir."),
            }
        };

        // ── Akort: Baski ──
        d.Param("akort_cap", 3f, "Rakip basina en cok Baski yuku. Uc agir isabet, cekic kombosunun agir adim sayisiyla olculebilir bir hedef. Ilk deger.");
        d.Param("akort_life", 5f, "Baski yukunun omru (sn), her eklemede tazelenir. Igne dikisi 4 sn; agir silah yavas oldugu icin biraz uzun. Ilk deger.");
        d.Param("akort_gain", 1f, "Bir agir isabetin ya da kazanilan Clash'in ekledigi yuk.");
        d.Param("akort_per_stack", 0.15f, "Agir isabette hedefteki yuk basina ek hasar, silah vurus hasarinin orani. Dolu yukte 0,45: Yetim Celik akort denge 0,6 ve Igne Ses 0,4 bandinda. Ilk deger.");

        // ── Ses: Boynuz Darbesi ──
        d.Param("ses_min_tier", 2f, "Boynuz Darbesi'nin acildigi en dusuk Tempo kademesi (mevcut kitlerle ayni).");
        d.Param("ses_delay", 0.3f, "Yuk dolduktan sonra darbeye gecikme (sn): okunur agir vurus. Ilk deger.");
        d.Param("ses_burst", 0.9f, "Yuku dolan rakibe darbe hasari, silah vurus hasarinin orani (Igne Mekik 0,8 civari). Ilk deger.");
        d.Param("ses_splash", 0.45f, "Darbenin ardindaki rakiplere tasan hasar orani. Ilk deger.");
        d.Param("ses_splash_range", 2f, "Tasma konisinin erisimi (hedefin ardinda).");
        d.Param("ses_splash_arc", 70f, "Tasma konisinin acisi (derece): dar, itici boynuz darbesi.");
        d.Param("ses_splash_max", 2f, "Tasmanin en cok vurdugu rakip: sinirli ikincil darbe.");

        // ── Aktif: Kok Salis ──
        d.Param("ability_windup", 0.55f, "Hazirlik (sn). Yalniz Dash bozar; hasar almak bozmaz (agir taahhut: darbe gelir ama sen de yersin). Mekanik sure. Ilk deger.");
        d.Param("ability_radius", 2f, "Oyuncunun cevresindeki bicme alani (yakin alan). Ilk deger.");
        d.Param("ability_damage", 1.2f, "Bicme hasari, silah vurus hasarinin orani: Yildiz Dususu'nden dusuk cunku yuk de verir. Ilk deger.");
        d.Param("ability_stacks", 1f, "Bicmenin her rakibe ekledigi Baski.");
        d.Param("ability_max_targets", 6f, "Bicmenin en cok vurdugu rakip.");

        // ── Aclik: Ocak ──
        d.Param("mythic_min_tier", 2f, "Ocak icin gereken en dusuk Tempo kademesi (yuksek Tempo sarti).");
        d.Param("mythic_min_streak", 2f, "Ocak icin gereken ardisik gercek agir saldiri isabeti (iska ya da hasar sifirlar). Tek isabet yetmez: surdurulen taahhut. Ilk deger.");
        d.Param("mythic_gain", 2f, "Ocak acikken agir isabetin ekledigi yuk.");
        d.Param("mythic_cap_bonus", 1f, "Ocak acikken yuk ust sinirina eklenen.");

        // ── Yeminler ──
        d.Param("oath_kor_tier", 3f, "Kor'un calistigi Tempo kademesi (Overdrive ekseni).");
        d.Param("oath_kor_mult", 1.5f, "Kor: yuk basina ek hasar carpani. Ilk deger.");
        d.Param("oath_siper_stacks", 1f, "Siper: Kusursuz Parry'nin karsilanan rakibe ekledigi yuk.");
        return d;
    }
}
