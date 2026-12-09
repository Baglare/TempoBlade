/// <summary>
/// Kalan Iplik kitinin saf tanimi (K20): metinler, Yeminler ve butun sayisal baslangic degerleri.
/// Kimlik (silah-kimlikleri-kalan-iplik-dogum-pencesi-2026-12-07): hareketli cevresel alan kontrolu; kalabalikta
/// konumlanma ve coklu isabet avantaji; tek hedefte goreli verim dusuk. Hasat sinirsiz carpan uretmez.
/// Sayilar ilk uygulama degeridir (mevcut Yetim Celik / Igne kit butcesinden), nihai denge onayi degildir.
/// </summary>
public static class KalanIplikKitDef
{
    public const string OathDash = WeaponKitCatalog.KalanIplik + "_oath_gezgin_bicici";
    public const string OathCadence = WeaponKitCatalog.KalanIplik + "_oath_son_hasat";
    public const string OathOverdrive = WeaponKitCatalog.KalanIplik + "_oath_kara_tirpan";

    public static WeaponKitDef Build()
    {
        var d = new WeaponKitDef(WeaponKitCatalog.KalanIplik)
        {
            akortName = "Hasat",
            akortDescription = "Tek savuruşla birden çok düşmana gerçek isabet: savuruş bitince ilk hedeften sonraki her hedef için "
                + "biçilen her düşman aldığı vuruş hasarının %12'si kadar ek hasar alır (en çok 3 ek hedef sayılır). Tek hedefte bonus yok.",
            sesName = "Ölüm Çemberi",
            sesDescription = "T2 ve üstünde bir savuruş en az 3 düşmanı biçerse 0,25 sn sonra çevrende 2,4 birimlik ikinci bir çember "
                + "kesilir: içindeki en çok 6 düşman silah hasarının %30'unu alır.",
            abilityName = "Kaderin Makası",
            abilityDescription = "0,4 sn hazırlıktan sonra makasın iki ağzı kapanır: önce önündeki, 0,2 sn sonra arkandaki yarım "
                + "daire (3 birim) biçilir. Her düşman silah hasarının %80'ini alır; erişimdeki her ek düşman bunu %10 artırır "
                + "(en çok 4 ek). Erişimde düşman yoksa bekleme harcanmaz; hazırlıkta Dash atar ya da hasar alırsan kesik düşer.",
            abilityCooldown = 14f,
            mythicName = "Kaçınılmaz Son",
            mythicDescription = "Art arda 3 savuruşun her biri en az 2 düşmana değerse açılır: biçilen düşmanlar 3 sn'lik iplikle "
                + "bağlanır (en çok 5). İplikli bir düşmanı silahınla öldürmek kalan iplikli düşmanlara silah hasarının %40'ını "
                + "verir. Tek hedefli isabet, ıska ya da 3 sn biçimsiz kalmak yalnız bu gücü kapatır ve iplikleri koparır.",
            oaths = new[]
            {
                new KitOathDef(OathDash, "Gezgin Biçici", SkillTreeIds.Dash,
                    "Gerçek bir saldırıdan Dash ile kaçındıktan sonraki 1,5 sn içinde başlayan ilk savuruşun Hasat bonusu 1,75 katına çıkar."),
                new KitOathDef(OathCadence, "Son Hasat", SkillTreeIds.Cadence,
                    "Vurgulu savuruşta Hasat en çok 5 ek hedefi sayar."),
                new KitOathDef(OathOverdrive, "Kara Tırpan", SkillTreeIds.Overdrive,
                    "T3'te Ölüm Çemberi 2 düşmanı biçen savuruşla da açılır ve yarıçapı 1,25 katına çıkar."),
            }
        };

        // Hasat (Akort)
        d.Param("harvest_per_extra", 0.12f, "Ilk hedeften sonraki her hedef icin vurus hasarinin %12'si: uc hedefte %24 (Igne Akort yansitmasi %25 ile ayni bant); tek hedefte 0, tirpanin tek hedef zaafi korunur.");
        d.Param("harvest_cap_extra", 3f, "En cok 3 ek hedef sayilir (en fazla %36): sinirsiz carpan yok.");

        // Olum Cemberi (Ses)
        d.Param("ses_min_tier", 2f, "Ses esigi T2: Yetim Celik ve Igne Ses katmanlarinin ses_min_tier degeri.");
        d.Param("ses_min_targets", 3f, "Cember icin savurusun en az 3 dusmani bicmesi: kalabalik silahi kalabalikta odullenir.");
        d.Param("ses_delay", 0.25f, "Ikinci kesigin gecikmesi (sn): ana savurustan ayri okunsun; Kanon tekrarinin 1,5 sn'sinden cok kisa.");
        d.Param("ses_radius", 2.4f, "Cember yaricapi (birim): Yetim Celik Yanki 2,2 birim; tam daire oldugu icin benzer erisim.");
        d.Param("ses_damage", 0.30f, "Cemberdeki her dusmana silah hasarinin %30'u: Yanki dalgasi 0,35'in biraz altinda (daha cok hedef alir).");
        d.Param("ses_max_targets", 6f, "Cember en cok 6 dusmani keser (sinirli ikincil genis kesik).");

        // Kaderin Makasi (aktif)
        d.Param("ability_windup", 0.4f, "Hazirlik (sn): agir tirpan taahhudu; Dash ya da hasar kesigi dusurur. Klibe uydurulmaz.");
        d.Param("ability_gap", 0.2f, "Iki agiz arasindaki sure (sn): once on, sonra arka yarim daire.");
        d.Param("ability_radius", 3.0f, "Bicme yaricapi (birim): normal tirpan erisiminin biraz ustu.");
        d.Param("ability_damage", 0.8f, "Hedef basina silah hasarinin %80'i: Igne Mekik 0,8 ile ayni.");
        d.Param("ability_per_extra", 0.1f, "Erisimdeki her ek dusman icin +%10: kalabalikta buyur, tek hedefte buyumez.");
        d.Param("ability_extra_cap", 4f, "En cok 4 ek dusman sayilir (en fazla %120): sinirli.");

        // Kacinilmaz Son (Mitik)
        d.Param("mythic_need", 2f, "Zincire sayilan savurus en az 2 farkli dusmana gercek isabet etmeli (coklu isabet sarti).");
        d.Param("mythic_chain", 3f, "Acilma: art arda 3 coklu isabetli savurus.");
        d.Param("mythic_window", 3.0f, "Iki coklu savurus arasinda en cok 3 sn; asilirsa yalniz Mitik guc kapanir.");
        d.Param("mythic_chain_cap", 8f, "Zincir sayaci ust siniri (gosterim ve tasma korumasi; etkiyi buyutmez).");
        d.Param("mythic_thread_life", 3.0f, "Ipligin omru (sn): her yeni bicim yeniler; sonsuz zincir yok.");
        d.Param("mythic_thread_max", 5f, "En cok 5 iplikli dusman.");
        d.Param("mythic_thread_damage", 0.4f, "Iplikli dusman silahla oldurulunce kalan ipliklilere silah hasarinin %40'i. Bu hasar ikincildir; onun oldurmesi (IndirectKill) iplik tetiklemez.");

        // Yeminler
        d.Param("oath_dash_window", 1.5f, "Gezgin Bicici: kacinmadan sonra savurusun baslamasi icin pencere (sn).");
        d.Param("oath_dash_mult", 1.75f, "Gezgin Bicici: tek savurusluk Hasat carpani (uc hedefte %24 -> %42).");
        d.Param("oath_cadence_cap", 5f, "Son Hasat: vurgulu savurusta sayilan en cok ek hedef (3 -> 5).");
        d.Param("oath_overdrive_tier", 3f, "Kara Tirpan: zirve kademesi T3.");
        d.Param("oath_overdrive_threshold", 2f, "Kara Tirpan: T3'te cember icin gereken hedef (3 -> 2).");
        d.Param("oath_overdrive_radius_mult", 1.25f, "Kara Tirpan: T3'te cember yaricapi carpani (2,4 -> 3,0).");
        return d;
    }
}
