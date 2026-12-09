/// <summary>
/// Onden Giden kitinin saf tanimi (K20): metinler, Yeminler ve butun sayisal baslangic degerleri.
/// Kimlik (silah-kimlikleri-onden-giden-2026-12-07): mesafe yonetimi; uzun, dar, dogrusal erisim; ucla isabet daha
/// verimli; yakin isabet cezalandirilmaz, yalniz ustalik bonusunu almaz. Ayri kaynak cubugu yok.
/// Sayilar ilk uygulama degeridir (mevcut Yetim Celik / Igne kit butcesinden), nihai denge onayi degildir.
/// </summary>
public static class OndenGidenKitDef
{
    public const string OathDash = WeaponKitCatalog.OndenGiden + "_oath_ileri_hat";
    public const string OathParry = WeaponKitCatalog.OndenGiden + "_oath_sinir";
    public const string OathCadence = WeaponKitCatalog.OndenGiden + "_oath_olculu_adim";

    public static WeaponKitDef Build()
    {
        var d = new WeaponKitDef(WeaponKitCatalog.OndenGiden)
        {
            akortName = "Uç Nokta",
            akortDescription = "Erişiminin son %30'luk bölümünden gelen gerçek isabet, vuruş hasarının %30'u kadar ek hasar verir. "
                + "Yakın isabet cezalandırılmaz; yalnız bu bonusu almaz.",
            sesName = "Ufuk",
            sesDescription = "T2 ve üstünde uç isabeti, vurduğun düşmanın ardına 2,5 birimlik dar bir saplama uzatır: hattaki diğer "
                + "düşmanlar vuruş hasarının %35'ini alır.",
            abilityName = "Ufku Delen",
            abilityDescription = "0,35 sn hazırlıktan sonra nişan yönünde 6 birimlik dar bir saplama: hattaki en çok 5 düşman silah "
                + "hasarının %90'ını alır, hattın uzak %35'indekiler bunun 1,6 katını. Hatta düşman yoksa bekleme harcanmaz; "
                + "hazırlıkta Dash atar ya da hasar alırsan saplama düşer.",
            abilityCooldown = 13f,
            mythicName = "Dokunulmaz Mesafe",
            mythicDescription = "Art arda 3 saldırını uçla indirirsen açılır: Uç Nokta bonusu %55'e çıkar, Ufuk Tempo kademesine bakmaz. "
                + "Yakın isabet zinciri bozmaz; ıska, hasar almak ya da 2,5 sn uç isabetsiz kalmak yalnız bu gücü kapatır.",
            oaths = new[]
            {
                new KitOathDef(OathDash, "İleri Hat", SkillTreeIds.Dash,
                    "Gerçek bir saldırıdan Dash ile kaçındıktan sonraki 1,2 sn içinde başlayan ilk saldırının uç bölgesi erişimin "
                    + "son %55'ine genişler."),
                new KitOathDef(OathParry, "Sınır", SkillTreeIds.Parry,
                    "Başarılı Parry'den sonraki 1,5 sn içinde ilk uç isabeti, vuruş hasarının 1 katı kadar ek denge hasarı verir."),
                new KitOathDef(OathCadence, "Ölçülü Adım", SkillTreeIds.Cadence,
                    "Vurgulu uç isabeti Tempo kademesine bakmadan Ufuk saplaması gönderir; saplama 1,5 kat uzun."),
            }
        };

        // Uc Nokta (Akort)
        d.Param("tip_zone", 0.30f, "Uc bolgesi: erisimin son %30'u. Tasarim notundaki temsili %25'ten biraz genis, cunku olcu temas noktasi (collider'in oyuncuya en yakin yuzeyi) uzerinden yapilir; govde merkezi daha ileride kalir.");
        d.Param("tip_bonus", 0.30f, "Uc isabeti ek ikincil hasari (vurus hasarinin %30'u). Tasarim notundaki temsili x1,30 ile ayni; Igne Akort yansitmasi %25 ile ayni bantta (her isabette degil, yalniz uc isabetinde).");

        // Ufuk (Ses)
        d.Param("ses_min_tier", 2f, "Ses esigi T2: Yetim Celik ve Igne Ses katmanlarinin ses_min_tier degeri.");
        d.Param("ses_line_length", 2.5f, "Ufuk saplamasinin vurulan dusmanin ardindaki uzunlugu (birim). Yetim Celik Yanki dalgasi 2,2 birim; dogrusal ve dar oldugu icin biraz uzun.");
        d.Param("ses_line_half_width", 0.35f, "Ufuk hattinin yari genisligi: tek sira dusmani deler, yan siralari almaz (mizrak alan silahi degil).");
        d.Param("ses_line_damage", 0.35f, "Ufuk hattindaki diger dusmanlara vurus hasarinin %35'i: Yetim Celik Yanki dalgasi ses_wave_damage 0,35 ile ayni.");

        // Ufku Delen (aktif)
        d.Param("ability_windup", 0.35f, "Hazirlik (sn): taahhut riski; Dash ya da hasar saplamayi dusurur. Klibe uydurulmaz.");
        d.Param("ability_length", 6.0f, "Saplama hatti uzunlugu (birim): normal erisimin yaklasik iki kati; 'ufku delen' uzun dogrusal erisim.");
        d.Param("ability_half_width", 0.45f, "Hat yari genisligi: dar cok hedefli; Ufuk'tan biraz genis ki hareketli sira tutulabilsin.");
        d.Param("ability_damage", 0.9f, "Hedef basina silah hasarinin %90'i: Igne Mekik 0,8 ve Kanon tekrar 0,6 arasinda ust bant, cunku hat dar ve nisan gerektirir.");
        d.Param("ability_tip_zone", 0.35f, "Hattin uzak %35'i uc sayilir (Uc Nokta kimligi yetenege de tasinir).");
        d.Param("ability_tip_mult", 1.6f, "Hattin ucundaki hedefe carpan: mesafe ustaligi odulu (0,9 x 1,6 = 1,44 silah hasari).");
        d.Param("ability_max_targets", 5f, "Hatta en cok 5 hedef (yakindan uzaga): sinirsiz delme yok.");

        // Dokunulmaz Mesafe (Mitik)
        d.Param("mythic_chain", 3f, "Acilma: art arda 3 uc isabetli saldiri (Yetim Celik Bitmeyen Olcu 6 akort; uc isabeti daha zor oldugu icin yarisi).");
        d.Param("mythic_window", 2.5f, "Iki uc isabeti arasinda en cok 2,5 sn: mizragin daha yavas adim suresine gore Igne dikis penceresinden (1,5) uzun.");
        d.Param("mythic_tip_bonus", 0.55f, "Aciksa Uc Nokta bonusu %55 (Igne Ses yansitmasi 0,4 ile Mekik 0,8 arasinda).");
        d.Param("mythic_chain_cap", 8f, "Zincir sayaci ust siniri (gosterim ve tasma korumasi; etkiyi buyutmez).");

        // Yeminler
        d.Param("oath_dash_window", 1.2f, "Ileri Hat: kacinmadan sonra saldirinin baslamasi icin pencere; Yetim Celik Soz Kesmem penceresi 1,2 ile ayni.");
        d.Param("oath_dash_tip_zone", 0.55f, "Ileri Hat: tek saldirilik genis uc bolgesi (%55); kacinip one cikan oyuncu yarim erisimden de uc sayar.");
        d.Param("oath_parry_window", 1.5f, "Sinir: Parry'den sonra uc isabeti icin pencere; Igne dikis baglanti penceresi 1,5 ile ayni.");
        d.Param("oath_parry_stability", 1.0f, "Sinir: vurus hasarinin 1 kati ek denge hasari; Igne Teyel oath_teyel_stability 1,0 ile ayni.");
        d.Param("oath_cadence_length_mult", 1.5f, "Olculu Adim: vurgulu Ufuk saplamasinin uzunluk carpani (2,5 -> 3,75 birim).");
        return d;
    }
}
