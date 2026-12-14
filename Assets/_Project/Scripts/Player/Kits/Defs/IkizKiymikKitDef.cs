/// <summary>
/// Ikiz Kiymik kitinin saf tanimi (K20): metinler, Yeminler ve butun sayisal baslangic degerleri.
/// Kimlik: kacinmanin ardindan yakin dovus. Gercek bir tehditten Dash'le kacmak bir "kiymik" birakir; kiymik, kacinmanin
/// hemen ardindan yakina indirilen isabeti ikizler. Igne'den (dusmanlari birbirine diken, cok hedefli yansitma) ayrimi:
/// tetik saldiri cesitliligi degil savunma hareketidir, etki tek isabette yogunlasir ve dikis/dugum yoktur.
/// Sayilar ilk uygulama degeridir, nihai denge onayi degildir (manuel denge kabulu acik).
/// </summary>
public static class IkizKiymikKitDef
{
    public const string OathDash = WeaponKitCatalog.IkizKiymik + "_oath_dash";
    public const string OathCadence = WeaponKitCatalog.IkizKiymik + "_oath_cadence";
    public const string OathOverdrive = WeaponKitCatalog.IkizKiymik + "_oath_overdrive";

    public static WeaponKitDef Build()
    {
        var d = new WeaponKitDef(WeaponKitCatalog.IkizKiymik)
        {
            akortName = "Kıymık Payı",
            akortDescription = "Gerçek bir saldırıdan Dash ile kaçtıktan sonraki 1,2 sn içinde 2,2 m yakınındaki düşmana indirdiğin ilk isabet ikizlenir: vuruş hasarının %30'u kadar ek hasar (son an kaçınmasında ×1,5). Boş Dash ya da ıska hak vermez.",
            sesName = "Takip",
            sesDescription = "T2 ve üstünde ikizlenen isabetten 0,18 sn sonra ikinci bıçak aynı düşmana iner: vuruş hasarının %35'i.",
            abilityName = "İkiz Geçiş",
            abilityDescription = "Nişan yönünde 4 m içindeki en yakın düşmanın içinden geçip 1,2 m arkasına çıkarsın; yalnız geçiş sırasında (0,12 sn) dokunulmazsın. Geçtiğin yoldaki düşmanlar iki kesik yer (her biri silah hasarının %60'ı; ikincisi 0,15 sn sonra, bu arada hasar alırsan düşer). Önünde düşman yoksa bekleme harcanmaz.",
            abilityCooldown = 12f,
            mythicName = "Kesintisiz Kıymık",
            mythicDescription = "Arası 3 sn'yi geçmeyen 2 kaçınma-isabet çifti Açlığı açar: her gerçek kaçınma iki isabeti ikizler. Hasar alırsan, Dash'in isabetsiz kalırsa ya da 3 sn yeni çift kurmazsan yalnız bu güç kapanır.",
            oaths = new[]
            {
                new KitOathDef(OathDash, "Uzun Adım", SkillTreeIds.Dash,
                    "Kıymık Payı penceresi 1,5 kat uzar (1,8 sn) ve yakınlık sınırı 1,6 kat genişler (yaklaşık 3,5 m)."),
                new KitOathDef(OathCadence, "Çift Nota", SkillTreeIds.Cadence,
                    "İkizlenen isabet bir Ölçü vurgusuysa ek hasar payı 25 puan artar (%55) ve Takip, Tempo kademesine bakmadan iner."),
                new KitOathDef(OathOverdrive, "Taşkın Kıymık", SkillTreeIds.Overdrive,
                    "T3'te ikizlenen isabet 2,5 m içindeki en yakın ikinci düşmana da sıçrar: vuruş hasarının %30'u."),
            }
        };

        // Akort: Kiymik Payi
        d.Param("akort_window", 1.2f, "Kacinmadan sonra isabet penceresi. Igne'nin 1,5 sn dikis baglama penceresinden kisa: tek, yakin bir isabeti hedefler; cift bicak saldirisi bu surede rahat cikar.")
         .Param("akort_near_range", 2.2f, "Yakin isabet siniri (oyuncu-hedef, m). Cift bicak erisimi + saldiri adimi; Dash'le uzaklasip uzaktan vurmayi saymaz.")
         .Param("akort_bonus", 0.30f, "Ikiz ek hasar payi. Igne Akort yansimasi 0,25 (cok hedef); burada tek hedef ve gercek kacinma sarti oldugu icin biraz ustu.")
         .Param("akort_lastmoment_mult", 1.5f, "Son an kacinmasi (LastMomentDodge) daha dar zamanlama: pay x1,5 (0,45). Tempo ekonomisindeki son an odul farkiyla ayni yonde.")
         // Ses: Takip
         .Param("ses_min_tier", 2f, "Mevcut iki kitte Ses T2'de acilir (Yetim Celik Yanki, Igne Gergin Ip).")
         .Param("ses_follow_delay", 0.18f, "Takip darbesinin gecikmesi: ayri bir ikinci bicak olarak hissedilsin, birincil vurusla ust uste binmesin.")
         .Param("ses_follow", 0.35f, "Takip payi; Yetim Celik Yanki dalgasi 0,35 ile ayni butce (tek hedef).")
         // Aktif: Ikiz Gecis
         .Param("ability_range", 4f, "Hedef arama menzili (m): Dash mesafesi civari; uzak hedefe isinlanma degil.")
         .Param("ability_cone", 90f, "Nisan konisi (derece): hedef niyet edilen yonden secilir.")
         .Param("ability_behind", 1.2f, "Hedefin arkasina cikis mesafesi (m); duvara carparsa kisalir.")
         .Param("ability_line_half_width", 0.6f, "Gecis yolundaki kesigin yari genisligi (m): yol uzerindeki dusmanlar.")
         .Param("ability_damage", 0.6f, "Kesik basina silah hasari orani. Yetim Celik Kanon tekrari 0,6; iki kesik toplam 1,2.")
         .Param("ability_travel_time", 0.12f, "S13/S19: gecis suresi (sn); dokunulmazlik YALNIZ bu surede, kesikler varista. Dash hareketi (~0,14-0,18 sn) altinda: gorunur gecis, uzun koruma degil. ACIK denge sayisi.")
         .Param("ability_second_delay", 0.15f, "Ikinci kesigin gecikmesi; bu arada hasar alinirsa duser (taahhut riski).")
         // Aclik: Kesintisiz Kiymik
         .Param("mythic_pairs", 2f, "Aclik icin art arda kacinma-isabet cifti: iki basarili okuma.")
         .Param("mythic_gap", 3f, "Ciftler arasi en uzun sure (sn): VariedChainTracker'in 3 sn araligiyla ayni olcek.")
         .Param("mythic_charges", 2f, "Aclik acikken bir kacinmanin ikizleyebildigi isabet (ust sinir).")
         // Yeminler
         .Param("oath_dash_window_mult", 1.5f, "Uzun Adim: pencere x1,5 (1,8 sn).")
         .Param("oath_dash_range_mult", 1.6f, "Uzun Adim: yakinlik siniri x1,6 (~3,5 m): Dash'in ardindan bir adim daha uzaga.")
         .Param("oath_cadence_accent_bonus", 0.25f, "Cift Nota: vurgu isabetinde paya eklenen puan (0,30 -> 0,55).")
         .Param("oath_overdrive_tier", 3f, "Taskin Kiymik T3'te calisir (Overdrive ekseni).")
         .Param("oath_overdrive_radius", 2.5f, "Taskin Kiymik sicrama yaricapi (m).")
         .Param("oath_overdrive_share", 0.30f, "Taskin Kiymik sicrama payi: ikiz payiyla ayni (tek ek hedef).");
        return d;
    }
}
