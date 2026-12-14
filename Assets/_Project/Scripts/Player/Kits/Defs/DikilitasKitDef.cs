/// <summary>
/// Dikilitas kitinin saf tanimi (K20): metinler, Yeminler ve butun sayisal baslangic degerleri.
/// Kimlik (silah-kimlikleri-dikilitas-coken-yildiz-2026-12-07): rakibin SALDIRISINI yenen buyuk kilic. Kazanilan Clash bir
/// "hukum" kurar; hukmu bir sonraki saldiri tasir ve isabette ek ikincil hasar verir, iskalarsa yanar (agir taahhut).
/// Sayilar ilk uygulama degeridir, nihai denge degil: mevcut iki kitin butcesinden (Yetim Celik: akort denge 0,6, Ses
/// dalgasi 0,35, Kanon 3 x 0,6, bekleme 14 sn; Igne: yansitma 0,25-0,4, Mekik 0,8, Sok 0,5, bekleme 12 sn) turetildi.
/// </summary>
public static class DikilitasKitDef
{
    public const string OathParry = WeaponKitCatalog.Dikilitas + "_oath_goguste";
    public const string OathOverdrive = WeaponKitCatalog.Dikilitas + "_oath_hukumdar";
    public const string OathCadence = WeaponKitCatalog.Dikilitas + "_oath_ferman";

    public static WeaponKitDef Build()
    {
        var d = new WeaponKitDef(WeaponKitCatalog.Dikilitas)
        {
            akortName = "Hüküm",
            akortDescription = "Kazandığın Clash'ten sonra başlattığın ilk saldırı hükmü taşır: isabet ettiği rakiplere (en çok 3) ek hasar verir. Iskalarsa hüküm yanar.",
            sesName = "Sarsılmaz",
            sesDescription = "Tempo 2. kademe ve üstündeyken hükümlü isabet rakibin dengesine de baskı yapar; hükümlü ağır vuruş daha sert iner.",
            abilityName = "Gök Yarığı",
            abilityDescription = "Kısa bir hazırlıktan sonra önündeki geniş yayı yarar. Hazırlıkta Dash atar ya da hasar alırsan yarık düşer. Bekleyen hükmü yutarak daha sert iner.",
            abilityCooldown = 14f,
            mythicName = "Boyun Eğmez",
            mythicDescription = "Art arda kazanılan Clash'ler (aralarında en çok 6 sn) zincir kurar. Zincir 2 ve üstündeyken hüküm daha güçlüdür ve saldırılarının toparlanması kısalır. Clash kaybedersen ya da hasar alırsan zincir kopar.",
            oaths = new[]
            {
                new KitOathDef(OathParry, "Göğüs Geren", SkillTreeIds.Parry,
                    "Kusursuz Parry de bir hüküm kurar (Clash zincirini büyütmez)."),
                new KitOathDef(OathOverdrive, "Hükümdar", SkillTreeIds.Overdrive,
                    "Tempo 3. kademedeyken hükümlü isabet, hedefin ardındaki çizgide en çok 3 rakibe hükmün bir kısmını taşır."),
                new KitOathDef(OathCadence, "Ferman", SkillTreeIds.Cadence,
                    "Tamamlanan Ölçü kalıbı daha hafif bir hüküm kurar."),
            }
        };

        // ── Akort: Hukum ──
        d.Param("hukum_window", 2.5f, "Clash'ten sonra hukmun bir saldiriya baglanma suresi (sn). Igne'nin 1,5 sn bag penceresinden uzun: buyuk kilic yavas, Clash sonrasi geri savrulma var. Ilk deger, olculecek.");
        d.Param("hukum_damage", 0.6f, "Hukumlu isabetin ek hasari, silah vurus hasarinin orani. Kanon tekrari 0,6 ile ayni; Clash kazanmak tek basina zor bir sart. Ilk deger.");
        d.Param("hukum_overwhelm_power", 1.5f, "Ezici Clash zaferinin hukum gucu (normal zafer 1). Ezici band daha dar zamanlama ister. Ilk deger.");
        d.Param("hukum_bound_max", 3f, "Hukmu tasiyan saldirinin savurus sonu gelmezse (iptal) hukmun dusme suresi (sn): en uzun buyuk kilic savurusundan uzun, sizinti olmasin.");
        d.Param("hukum_max_targets", 3f, "Hukumlu saldirinin ek hasar verdigi en cok rakip: genis savurus kalabaliga hukum dagitir ama sinirsiz degil.");

        // ── Ses: Sarsilmaz ──
        d.Param("ses_min_tier", 2f, "Sarsilmaz'in acildigi en dusuk Tempo kademesi (Yetim Celik ve Igne Ses'i de 2. kademe).");
        d.Param("ses_stability", 0.8f, "Hukumlu isabetin dengeye ek baskisi, isabet hasarinin orani (Yetim Celik akort denge 0,6; agir silah biraz fazla). Ikincil denge hasari kirmaz. Ilk deger.");
        d.Param("ses_heavy_mult", 1.35f, "Hukumlu AGIR vurusun hukum carpani (agir taahhut odulu). Ilk deger.");

        // ── Aktif: Gok Yarigi ──
        d.Param("gok_windup", 0.5f, "Hazirlik (sn). Dash ya da hasar hazirligi dusurur: taahhut riski. Mekanik sure, klibe uydurulmaz. Ilk deger.");
        d.Param("gok_range", 3.4f, "Yarigin erisimi (dunya birimi): buyuk kilicin uzun erisimi. Ilk deger.");
        d.Param("gok_arc", 150f, "Yarigin yay acisi (derece): genis savurus kimligi. Yetim Celik Ses dalgasi 120.");
        d.Param("gok_damage", 1.4f, "Yarigin hasari, silah vurus hasarinin orani. Kanon'un 3 x 0,6 toplamindan az ama tek anda ve genis. Ilk deger.");
        d.Param("gok_max_targets", 6f, "Yarigin en cok vurdugu rakip.");
        d.Param("gok_verdict_mult", 1.5f, "Bekleyen hukmu yutan yarigin carpani (hukum gucuyle carpilir). Ilk deger.");

        // ── Aclik: Boyun Egmez ──
        d.Param("mythic_chain", 2f, "Boyun Egmez icin gereken ardisik kazanilan Clash sayisi. Clash nadir oldugu icin 2. Ilk deger.");
        d.Param("mythic_chain_window", 6f, "Iki Clash zaferi arasindaki en uzun sure (sn); asilirsa zincir kopar. Ilk deger.");
        d.Param("mythic_power", 1.3f, "Boyun Egmez acikken hukum gucu carpani. Ilk deger.");
        d.Param("mythic_recovery_mult", 0.8f, "S11: Boyun Egmez acikken saldiri toparlanma carpani (1 = yok). 0,8: Dikilitas'ta sonraki saldiri 1,02 yerine ~0,90 sn'de yasal (~%12 hizli ritim), hafif silah seviyesine inmez. [0,5; 1] icine kirpilir; ACIK denge sayisi, olculecek.");

        // ── Yeminler ──
        d.Param("oath_parry_power", 1f, "Goguste Geren: Kusursuz Parry'nin kurdugu hukmun gucu (Clash zaferine esit; zincire girmez).");
        d.Param("oath_hukumdar_tier", 3f, "Hukumdar'in calistigi Tempo kademesi (Overdrive ekseni: en yuksek Tempo).");
        d.Param("oath_hukumdar_share", 0.6f, "Hukumdar: ardindaki rakiplere tasinan hukum payi. Ilk deger.");
        d.Param("oath_hukumdar_length", 2.5f, "Hukumdar cizgisinin hedefin ardindaki uzunlugu.");
        d.Param("oath_hukumdar_width", 0.6f, "Hukumdar cizgisinin yari genisligi.");
        d.Param("oath_hukumdar_max", 3f, "Hukumdar'in tasidigi en cok ek rakip.");
        d.Param("oath_ferman_power", 0.6f, "Ferman: Olcu kalibinin kurdugu hukmun gucu (Clash'ten kolay elde edildigi icin dusuk). Ilk deger.");
        return d;
    }
}
