/// <summary>
/// Coken Yildiz kitinin saf tanimi (K20): metinler, Yeminler ve butun sayisal baslangic degerleri.
/// Kimlik (silah-kimlikleri-dikilitas-coken-yildiz-2026-12-07): rakibin SAVUNMASINI yenen savas cekici. Kit kirik savunma
/// uretmez; dusmanin kirik durumunu okur ve o acikligi degerlendiren isabeti odullendirir. Ikincil hasar gard/denge kirmaz.
/// Sayilar ilk uygulama degeridir, nihai denge degil: mevcut iki kitin butcesinden (Yetim Celik: akort denge 0,6, Ses
/// dalgasi 0,35, Kanon 3 x 0,6, bekleme 14 sn; Igne: yansitma 0,25-0,4, Mekik 0,8, Sok 0,5, bekleme 12 sn) turetildi.
/// Not: kirik hedef ikincil hasari da dusmanin kendi kirik hasar carpaniyla alir; oranlar bu yuzden dusuk tutuldu.
/// </summary>
public static class CokenYildizKitDef
{
    public const string OathOverdrive = WeaponKitCatalog.CokenYildiz + "_oath_cokus";
    public const string OathParry = WeaponKitCatalog.CokenYildiz + "_oath_kalkan";
    public const string OathCadence = WeaponKitCatalog.CokenYildiz + "_oath_dovum";

    public static WeaponKitDef Build()
    {
        var d = new WeaponKitDef(WeaponKitCatalog.CokenYildiz)
        {
            akortName = "Çatlak",
            akortDescription = "Gardı ya da dengesi kırılmış rakibe indirdiğin isabet ek hasar verir. Savunmayı kıran darbenin kendisi sayılmaz; açıklığı değerlendiren sonraki darbe ödüllenir.",
            sesName = "Sarsıntı",
            sesDescription = "Tempo 2. kademe ve üstündeyken ağır vuruşun çevresindeki rakiplerin dengesine baskı yapar; vuruş gardına insen de (en çok 4 rakip; denge kırmaz).",
            abilityName = "Yıldız Düşüşü",
            abilityDescription = "Kısa bir hazırlıktan sonra önündeki noktaya ağır bir alan darbesi indirir; savunması kırık rakiplere daha sert vurur. Hazırlıkta Dash atar ya da hasar alırsan darbe düşer.",
            abilityCooldown = 14f,
            mythicName = "Enkaz",
            mythicDescription = "Bir savunmayı kırınca Enkaz açılır. Açıkken kırdığın her yeni savunma çevreye şok dalgası yayar. 10 sn yeni kırılma olmazsa Enkaz kapanır.",
            oaths = new[]
            {
                new KitOathDef(OathOverdrive, "Çöküş", SkillTreeIds.Overdrive,
                    "Tempo 3. kademedeyken Çatlak çok daha sert vurur."),
                new KitOathDef(OathParry, "Kalkan Kıran", SkillTreeIds.Parry,
                    "Parry baskısıyla kırdığın savunmada Çatlak daha sert vurur."),
                new KitOathDef(OathCadence, "Dövüm", SkillTreeIds.Cadence,
                    "Ölçü vurgusu da ağır vuruş gibi Sarsıntı doğurur."),
            }
        };

        // ── Akort: Catlak ──
        d.Param("catlak_damage", 0.35f, "Kirik hedefe isabetin ek hasari, isabet hasarinin orani. Igne Ses yansitmasi 0,4 civari; kirik hedefin kendi hasar carpani bunu zaten buyuttugu icin biraz alti. Ilk deger.");

        // ── Ses: Sarsinti ──
        d.Param("ses_min_tier", 2f, "Sarsinti'nin acildigi en dusuk Tempo kademesi (mevcut kitlerle ayni).");
        d.Param("ses_radius", 2f, "Sarsinti halkasinin yaricapi (vurulan hedefin cevresi). Ilk deger.");
        d.Param("ses_max_targets", 4f, "Sarsinti'nin etkiledigi en cok cevre rakip: sinirli cevresel baski.");
        d.Param("ses_stability", 0.9f, "Cevre rakiplere denge baskisi, isabet hasarinin orani (cekic denge kimligi; ikincil denge kirmaz, en alt %5'te durur). Ilk deger.");
        d.Param("ses_health", 0.2f, "Cevre rakiplere kucuk can hasari, isabet hasarinin orani (Yetim Celik Ses dalgasi 0,35'in alti: asil is denge). Ilk deger.");

        // ── Aktif: Yildiz Dususu ──
        d.Param("ability_windup", 0.6f, "Hazirlik (sn): cekicin en agir taahhudu; Dash ya da hasar dusurur. Mekanik sure, klibe uydurulmaz. Ilk deger.");
        d.Param("ability_offset", 2.2f, "Darbe noktasinin oyuncunun onundeki uzakligi. Ilk deger.");
        d.Param("ability_radius", 2.2f, "Darbe alaninin yaricapi. Ilk deger.");
        d.Param("ability_damage", 1.5f, "Darbe hasari, silah vurus hasarinin orani (Kanon toplami 1,8'in alti; tek anda alan). Ilk deger.");
        d.Param("ability_broken_mult", 1.5f, "Savunmasi kirik rakibe darbe carpani (Catlak kimligi). Ilk deger.");
        d.Param("ability_max_targets", 6f, "Darbenin en cok vurdugu rakip.");
        d.Param("ability_reach_margin", 0.6f, "Etkinlestirmede hedef aranan ek pay (hedef yoksa bekleme harcanmaz).");

        // ── Aclik: Enkaz ──
        d.Param("enkaz_window", 10f, "Enkaz acligi: iki kirilma arasindaki en uzun sure (sn). Kirilma seyrek oldugu icin genis. Ilk deger.");
        d.Param("enkaz_delay", 0.2f, "Kirilmadan sok dalgasina gecikme (sn): okunur bir an. Ilk deger.");
        d.Param("enkaz_radius", 2.4f, "Sok dalgasinin yaricapi. Ilk deger.");
        d.Param("enkaz_damage", 0.7f, "Sok dalgasi hasari, silah vurus hasarinin orani (Igne Mekik 0,8'in alti). Ilk deger.");
        d.Param("enkaz_stability", 0.5f, "Sok dalgasinin denge baskisi, silah vurus hasarinin orani (kirmaz). Ilk deger.");
        d.Param("enkaz_max_targets", 4f, "Sok dalgasinin en cok vurdugu rakip (kirilan hedefin kendisi haric).");

        // ── Yeminler ──
        d.Param("oath_cokus_tier", 3f, "Cokus'un calistigi Tempo kademesi (Overdrive ekseni).");
        d.Param("oath_cokus_mult", 1.6f, "Cokus: Catlak carpani. Ilk deger.");
        d.Param("oath_kalkan_mult", 1.5f, "Kalkan Kiran: Parry baskisinin kirdigi hedefte Catlak carpani. Ilk deger.");
        return d;
    }
}
