/// <summary>Annenin Kilici kitinin saf tanimi (K20): metinler, Yeminler ve butun sayisal baslangic degerleri.</summary>
/// <remarks>
/// DANISMAN TASLAGI (ebeveyn silahi; kullanici karari degil): yon "koruma ve hassas karsilik". Alinan ve Verilen
/// varyantlari ayni kiti, ayni gucu kullanir (varyanta gore dallanma yok). Kit kendi basina savunma odulu (Tempo, XP)
/// URETMEZ: yalniz basarili savunmayi izleyen gercek isabete ikincil hasar ekler. Butce dayanagi Yetim Celik / Igne.
/// </remarks>
public static class AnneninKiliciKitDef
{
    public const string OathParry = WeaponKitCatalog.AnneninKilici + "_oath_parry";
    public const string OathCadence = WeaponKitCatalog.AnneninKilici + "_oath_cadence";
    public const string OathDash = WeaponKitCatalog.AnneninKilici + "_oath_dash";

    public const int MythicMinChain = 3;
    public const int SesMaxTargets = 2;

    public static WeaponKitDef Build()
    {
        var d = new WeaponKitDef(WeaponKitCatalog.AnneninKilici)
        {
            advisorDraft = true,
            akortName = "Sakınan El",
            akortDescription = "Başarılı Parry ya da kazanılan Clash kısa bir karşılık penceresi açar. Pencere içinde o rakibe inen ilk gerçek isabet ek hasar verir; Perfect Parry'den gelen karşılık daha serttir.",
            sesName = "Astral Karşılık",
            sesDescription = "T2 ve üstünde karşılık isabeti, rakibin ardına doğru dar bir astral hamle salar (en çok " + SesMaxTargets + " ek rakip).",
            abilityName = "Koruyan Yay",
            abilityDescription = "Kısa bir hazırlıktan sonra önce nişan yönüne düz bir hamle, hemen ardından orta genişlikte bir yay keser. Hazırlıkta hasar alırsan saldırı düşer. Yakında rakip yoksa bekleme harcanmaz.",
            abilityCooldown = 12f,
            mythicName = "Sürdürülen Yemin",
            mythicDescription = "Art arda en az " + MythicMinChain
                + " savunma-karşılık tamamlayınca karşılıklar daha sert vurur ve pencereler uzar. Hasar alırsan, bir pencereyi boşa harcarsan ya da savunman bozulursa yalnız bu güç kapanır.",
            oaths = new[]
            {
                new KitOathDef(OathParry, "Kalkan Yemini", SkillTreeIds.Parry,
                    "Perfect Parry'den gelen karşılık ayrıca ağır denge hasarı verir ve penceresi daha uzun açık kalır."),
                new KitOathDef(OathCadence, "Ninni", SkillTreeIds.Cadence,
                    "Karşılık isabeti aynı zamanda Vurgu ise ek hasarı belirgin biçimde artar."),
                new KitOathDef(OathDash, "Siper", SkillTreeIds.Dash,
                    "Gerçek bir saldırıdan Dash ile kaçınmak da daha hafif bir karşılık penceresi açar."),
            }
        };

        d.Param("akort_window", 1.2f, "Karsilik penceresi (sn) = Yetim Celik Parry Yemini penceresi 1.2.")
         .Param("akort_counter_bonus", 0.4f, "Parry / Clash karsiligi ek ikincil hasari (isabetin payi) = Igne Ses yansimasi 0.4.")
         .Param("akort_perfect_bonus", 0.6f, "Perfect Parry karsiligi ek hasari (isabetin payi): zor savunma daha cok; Yetim Celik Akort denge payi 0.6 ile ayni olcek.")
         .Param("ses_min_tier", 2f, "Ses kademe esigi (T2): yuksek Tempo.")
         .Param("ses_line_length", 3.5f, "Astral hamle uzunlugu (birim), karsilik verilen rakipten ileri.")
         .Param("ses_line_half_width", 0.45f, "Astral hamle yari genisligi (birim): dar, hassas.")
         .Param("ses_damage", 0.35f, "Astral hamle hasari (karsilik isabetinin payi) = Yetim Celik Ses dalgasi 0.35.")
         .Param("ses_max_targets", SesMaxTargets, "Astral hamlenin en cok ek rakibi (sinirli).")
         .Param("ability_range", 3.2f, "Koruyan Yay kosulu: bu yaricapta canli rakip yoksa yetenek calismaz.")
         .Param("ability_windup", 0.3f, "Hazirlik (sn): kontrollu, Fay Kirilmasindan kisa; hasar iptal eder.")
         .Param("ability_thrust_length", 3.2f, "Duz hamle uzunlugu (birim).")
         .Param("ability_thrust_half_width", 0.5f, "Duz hamle yari genisligi (birim).")
         .Param("ability_thrust_damage", 0.7f, "Duz hamle hasari (taban vurus x).")
         .Param("ability_arc_delay", 0.22f, "Hamleden yaya gecis (sn).")
         .Param("ability_arc_range", 2.6f, "Yay erisimi (birim).")
         .Param("ability_arc_deg", 100f, "Yay acisi (derece): orta yay, genis alan degil.")
         .Param("ability_arc_damage", 0.6f, "Yay hasari (taban vurus x). Iki parcanin toplami 1.3 (Kanon ~1.8, Sok degisken); ayni rakibe ikisi de inebilir.")
         .Param("mythic_min_chain", MythicMinChain, "Aclik esigi: art arda uc savunma-karsilik.")
         .Param("mythic_bonus_mult", 1.5f, "Aclikta karsilik ek hasar carpani.")
         .Param("mythic_window_bonus", 0.4f, "Aclikta pencereye eklenen sure (sn).")
         .Param("mythic_chain_timeout", 8f, "Zincir zaman asimi (sn): son karsiliktan bu yana. Sonsuz surdurme yok.")
         .Param("oath_parry_stability", 1f, "Kalkan Yemini: Perfect Parry karsiliginin ek denge hasari (isabetin payi). Ikincil hasar gard/denge kirmaz.")
         .Param("oath_parry_window_bonus", 0.4f, "Kalkan Yemini: Perfect Parry penceresine eklenen sure (sn).")
         .Param("oath_cadence_mult", 1.6f, "Ninni: Vurgu olan karsilik isabetinin ek hasar carpani.")
         .Param("oath_dash_bonus", 0.25f, "Siper: Dash ile acilan pencerenin karsilik payi (Parry'den dusuk: kacinma daha kolay).");
        return d;
    }
}
