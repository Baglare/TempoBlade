/// <summary>
/// Dogum Pencesi kitinin saf tanimi (K20): metinler, Yeminler ve butun sayisal baslangic degerleri.
/// Kimlik (silah-kimlikleri-kalan-iplik-dogum-pencesi-2026-12-07, form karari B): dizginlenmis vahset, cok kisa erisim,
/// saldirgan yakin baski, yuksek denge hasari. Form oncesi, Insan ve Iblis formunda kullanilir; Insan tam deneyim,
/// Iblis ozgun davranis (fark duz hasara indirgenmez: geometri ve Koparis bicimi degisir). Kit Tempo vermez.
/// Sayilar ilk uygulama degeridir (mevcut Yetim Celik / Igne kit butcesinden), nihai denge onayi degildir.
/// </summary>
public static class DogumPencesiKitDef
{
    public const string OathOverdrive = WeaponKitCatalog.DogumPencesi + "_oath_icgudu";
    public const string OathDash = WeaponKitCatalog.DogumPencesi + "_oath_sicrayis";
    public const string OathDemon = WeaponKitCatalog.DogumPencesi + "_oath_kanla_karsilik";

    public static WeaponKitDef Build()
    {
        var d = new WeaponKitDef(WeaponKitCatalog.DogumPencesi)
        {
            akortName = "Kanın Çağrısı",
            akortDescription = "1,2 sn içinde art arda gelen gerçek yakın isabetler (1,8 birim) zincir kurar (en çok 4). Zincirdeki "
                + "her isabet, basamak başına vuruş hasarının %15'i kadar ek denge hasarı verir. Iska ya da 1,2 sn beklemek zinciri söndürür.",
            sesName = "Taşan Doğa",
            sesDescription = "T2 ve üstünde, zincir en az 2 iken isabet 2,4 birimlik astral bir pençe uzantısı salar: uzantıdaki diğer "
                + "düşmanlar vuruş hasarının %30'unu alır. Uzantı İnsan formunda dar (40°), form öncesinde orta (70°), İblis formunda "
                + "geniştir (110°).",
            abilityName = "Koparış",
            abilityDescription = "0,25 sn hazırlıktan sonra önündeki en yakın düşmanı (1,8 birim) koparır: silah hasarının %120'si, "
                + "zincir basamağı başına +%10 ve 2 katı denge hasarı; zincir tükenir. İnsan formunda odaklıdır (+%50); İblis "
                + "formunda çevresindeki en çok 4 düşmana silah hasarının %50'si sıçrar; form öncesinde ikisinin yarısı. Önünde "
                + "düşman yoksa bekleme harcanmaz; hazırlıkta hasar alırsan pençe boşa iner.",
            abilityCooldown = 12f,
            mythicName = "Doğum Hakkı",
            mythicDescription = "Tempo 4 sn boyunca T2 ve üstünde kalırsa açılır: zincir sınırı 6'ya çıkar ve her gerçek isabet vuruş "
                + "hasarının %20'si kadar ek hasar verir. Tempo T2'nin altına inince yalnız bu güç kapanır.",
            oaths = new[]
            {
                new KitOathDef(OathOverdrive, "İçgüdü", SkillTreeIds.Overdrive,
                    "T3'te ıska Kanın Çağrısı zincirini söndürmez; yalnız 1 basamak düşürür."),
                new KitOathDef(OathDash, "Sıçrayış", SkillTreeIds.Dash,
                    "Gerçek bir saldırıdan Dash ile kaçındıktan sonraki 1 sn içinde gelen ilk yakın isabet zinciri 1 basamak fazla büyütür."),
                new KitOathDef(OathDemon, "Kanla Karşılık", SkillTreeIds.Demon,
                    "Taşan Doğa her formda İblis uzantısıyla (110°) taşar. İblis formunda başarılı Kanlı Kabul'den sonraki 1,5 sn "
                    + "içinde ilk isabet, silah hasarının %50'si kadar ek hasar verir."),
            }
        };

        // Kanin Cagrisi (Akort)
        d.Param("akort_window", 1.2f, "Iki yakin isabet arasinda en cok 1,2 sn: Yetim Celik Soz Kesmem penceresi; pencenin hizli adimina gore.");
        d.Param("akort_max_chain", 4f, "Zincir siniri 4: en fazla 4 x %15 = %60 ek denge hasari (Yetim Celik akort_stability_bonus 0,6 ile ayni tavan).");
        d.Param("akort_close_range", 1.8f, "Yakin isabet: temas noktasi oyuncudan en cok 1,8 birim (pence erisimi kisa; uzantilar sayilmaz).");
        d.Param("akort_stability_per_step", 0.15f, "Basamak basina vurus hasarinin %15'i ek denge hasari (ikincil; gard/denge kiramaz ama denge birikimine yazar).");

        // Tasan Doga (Ses)
        d.Param("ses_min_tier", 2f, "Ses esigi T2: Yetim Celik ve Igne Ses katmanlarinin ses_min_tier degeri.");
        d.Param("ses_min_chain", 2f, "Uzanti icin zincir en az 2: once yakinda kan cagrilmali.");
        d.Param("ses_reach", 2.4f, "Uzanti erisimi (birim): kisa pencenin disina tasan astral uzanti; Yanki 2,2 ile ayni bant.");
        d.Param("ses_damage", 0.30f, "Uzantidaki diger dusmanlara vurus hasarinin %30'u (Yanki 0,35'in biraz alti; saldiri basina bir).");
        d.Param("ses_arc_human", 40f, "Insan formunda uzanti yayi 40 derece: muhurlu, dar ve istikrarli.");
        d.Param("ses_arc_partial", 70f, "Form oncesinde uzanti yayi 70 derece: kismi donusum.");
        d.Param("ses_arc_demon", 110f, "Iblis formunda uzanti yayi 110 derece: acik donusum, genis ve dalgali (Yanki 120 dereceden dar).");

        // Koparis (aktif)
        d.Param("ability_range", 1.8f, "Hedef arama erisimi (birim): yakin baski silahi; Kanin Cagrisi yakin esigiyle ayni.");
        d.Param("ability_arc", 100f, "Hedef arama yayi (derece): nisanin onundeki en yakin dusman.");
        d.Param("ability_windup", 0.25f, "Hazirlik (sn): kisa ve saldirgan; hasar alinirsa pence bosa iner. Klibe uydurulmaz.");
        d.Param("ability_reach_slack", 1.5f, "Hazirlik bitince hedef en cok erisimin 1,5 kati uzakta olabilir (kacan hedefe yine de iner, cok uzaga degil).");
        d.Param("ability_damage", 1.2f, "Hedefe silah hasarinin %120'si: tek hedef yetenegi; hat/alan yeteneklerinin hedef basi degerinden yuksek.");
        d.Param("ability_per_chain", 0.1f, "Tuketilen zincir basamagi basina +%10 (4 basamakta +%40; Dogum Hakki'nda 6'da +%60).");
        d.Param("ability_stability", 2.0f, "Silah hasarinin 2 kati ek denge hasari: pencenin yuksek denge hasari kimligi (ikincil; kirma yetkisi yok).");
        d.Param("ability_human_focus", 0.5f, "Insan formunda odak: +%50 tek hedef hasari (alan yok).");
        d.Param("ability_partial_share", 0.5f, "Form oncesinde odak ve sicramanin yarisi (kismi donusum).");
        d.Param("ability_splash_radius", 1.8f, "Iblis sicramasinin hedef cevresindeki yaricapi (birim).");
        d.Param("ability_splash_damage", 0.5f, "Iblis sicramasi: cevredeki dusmanlara silah hasarinin %50'si (Igne Sok payi 0,5 ile ayni).");
        d.Param("ability_splash_max", 4f, "Sicrama en cok 4 dusmana (sinirli ikincil alan).");

        // Dogum Hakki (Mitik)
        d.Param("mythic_min_tier", 2f, "Yuksek Tempo esigi T2.");
        d.Param("mythic_hold", 4.0f, "Esikte kesintisiz 4 sn: surdurme sarti (bir anlik tirmanis yetmez).");
        d.Param("mythic_max_chain", 6f, "Aciksa zincir siniri 6.");
        d.Param("mythic_bonus", 0.2f, "Aciksa her gercek isabete vurus hasarinin %20'si ek ikincil hasar (dusman basina saldiri basina bir).");

        // Yeminler
        d.Param("oath_overdrive_tier", 3f, "Icgudu: zirve kademesi T3.");
        d.Param("oath_overdrive_loss", 1f, "Icgudu: T3'te iska zinciri sondurmez, 1 basamak dusurur.");
        d.Param("oath_dash_window", 1.0f, "Sicrayis: kacinmadan sonra yakin isabet icin pencere (sn); pence hizli oldugu icin kisa.");
        d.Param("oath_dash_steps", 1f, "Sicrayis: zincire eklenen fazladan basamak.");
        d.Param("oath_demon_window", 1.5f, "Kanla Karsilik: Kanli Kabul'den sonra isabet penceresi (sn).");
        d.Param("oath_demon_return", 0.5f, "Kanla Karsilik: silah hasarinin %50'si ek hasar (Igne Sok payi 0,5 ile ayni).");
        return d;
    }
}
