/// <summary>
/// Son Cinlama kitinin saf tanimi (K20): metinler, Yeminler ve butun sayisal baslangic degerleri.
/// Kimlik: hassas zamanlama ve kusursuz karsilik. Perfect Parry ya da kazanilan Clash dusmani "cinlatir"; ona yeni bir
/// saldiriyla inen ilk isabet karsiliktir. Etkiler tek hedefe ya da dar bir cizgiye yogunlasir: katana genis alan silahi
/// degildir (koni / daire etkisi yok).
/// Sayilar ilk uygulama degeridir, nihai denge onayi degildir (manuel denge kabulu acik).
/// </summary>
public static class SonCinlamaKitDef
{
    public const string OathParry = WeaponKitCatalog.SonCinlama + "_oath_parry";
    public const string OathCadence = WeaponKitCatalog.SonCinlama + "_oath_cadence";
    public const string OathOverdrive = WeaponKitCatalog.SonCinlama + "_oath_overdrive";

    public static WeaponKitDef Build()
    {
        var d = new WeaponKitDef(WeaponKitCatalog.SonCinlama)
        {
            akortName = "Kusursuz An",
            akortDescription = "Perfect Parry ya da kazandığın Clash o düşmanı 1,5 sn çınlatır. Yeni bir saldırıyla ona indirdiğin ilk isabet karşılıktır: vuruş hasarının %40'ı kadar ek hasar. Sıradan Parry çınlatmaz.",
            sesName = "Geciken Çınlama",
            sesDescription = "T2 ve üstünde karşılık isabetinden 0,45 sn sonra aynı düşmanda ikinci bir kesik çınlar: vuruş hasarının %30'u. Bu arada hasar alırsan çınlama söner.",
            abilityName = "Tek Çizgi",
            abilityDescription = "0,12 sn hazırlıktan sonra nişan yönünde 3,2 m'lik dar bir kesik: çizgideki en yakın 2 düşmana silah hasarının %120'si, çınlayan düşmana ×1,5. Hazırlıkta Dash atar ya da hasar alırsan kesik düşer (bekleme yine işler). Çizgide düşman yoksa bekleme harcanmaz.",
            abilityCooldown = 13f,
            mythicName = "Zamanın Dışında",
            mythicDescription = "Arası 4 sn'yi geçmeyen 3 karşılık isabeti Açlığı açar: karşılık ek hasarı 25 puan artar (%65) ve sıradan Parry de düşmanı çınlatır. Hasar alırsan, bir savunmada hata yaparsan ya da 4 sn karşılık gelmezse yalnız bu güç kapanır.",
            oaths = new[]
            {
                new KitOathDef(OathParry, "Sessizlik", SkillTreeIds.Parry,
                    "Çınlama 2 kat uzun sürer (3 sn) ve karşılık isabeti vuruş hasarının %80'i kadar denge hasarı da verir."),
                new KitOathDef(OathCadence, "Son Nota", SkillTreeIds.Cadence,
                    "Bir Ölçü kalıbını tamamladığın düşman 1 sn çınlar; karşılık için yeni bir saldırı gerekir."),
                new KitOathDef(OathOverdrive, "Taşkın Çınlama", SkillTreeIds.Overdrive,
                    "T3'te bir çınlama iki karşılık isabetine yeter."),
            }
        };

        // Akort: Kusursuz An
        d.Param("akort_window", 1.5f, "Cinlama suresi: cekirdekteki Parry/Clash acikligi (OpeningTracker.window 1,5 sn) ile ayni pencere.")
         .Param("akort_bonus", 0.40f, "Karsilik ek hasar payi. En dar tetik (Perfect Parry / kazanilan Clash + yeni saldiri, tek hedef, tek isabet): Igne 0,25 ve Yanki 0,35'in ustu.")
         .Param("akort_mark_cap", 8f, "Ayni anda cinlayan en cok dusman (en eski duser): bellek ve istismar siniri.")
         // Ses: Geciken Cinlama
         .Param("ses_min_tier", 2f, "Mevcut iki kitte Ses T2'de acilir.")
         .Param("ses_delay", 0.45f, "Cinlamanin gecikmesi: ayri, okunur bir ikinci kesik; hasar alinirsa duser (risk).")
         .Param("ses_echo", 0.30f, "Gecikmeli kesik payi (tek hedef). Yanki 0,35'in biraz alti: zaten akort payi yuksek.")
         // Aktif: Tek Cizgi
         .Param("ability_windup", 0.12f, "Hazirlik (sn): Dash ya da hasar kesigi dusurur; katana taahhudu. Klip suresine uydurulmaz.")
         .Param("ability_length", 3.2f, "Kesik uzunlugu (m): orta-uzun katana erisiminin yaklasik iki kati, dar.")
         .Param("ability_half_width", 0.35f, "Kesigin yari genisligi (m): dar, hassas; genis alan degil.")
         .Param("ability_damage", 1.2f, "Hedef basina silah hasari orani. Az hedefe yogun: Igne Mekik 0,8 (cok hedef) ustu, Kanon toplami 1,8 alti.")
         .Param("ability_max_targets", 2f, "Kesigin vurdugu en cok dusman (en yakindan): dar cizgi kalabaligi bicmez.")
         .Param("ability_marked_mult", 1.5f, "Cinlayan dusmana Tek Cizgi carpani: karsilik okumasi odullendirilir. Isareti tuketmez.")
         // Aclik: Zamanin Disinda
         .Param("mythic_chain", 3f, "Aclik icin art arda karsilik isabeti.")
         .Param("mythic_gap", 4f, "Karsiliklar arasi en uzun sure (sn): dusman saldiri temposuna (2-4 sn) gore.")
         .Param("mythic_chain_cap", 9f, "Zincir sayacinin ust siniri (guc sabit; sayac sonsuz buyumez).")
         .Param("mythic_bonus", 0.25f, "Aclik acikken karsilik payina eklenen puan (0,40 -> 0,65).")
         // Yeminler
         .Param("oath_parry_window_mult", 2f, "Sessizlik: cinlama x2 (3 sn).")
         .Param("oath_parry_stability", 0.8f, "Sessizlik: karsilik isabetinde vurus hasarinin 0,8'i denge hasari (ikincil; gard/denge kirmaz).")
         .Param("oath_cadence_window", 1f, "Son Nota: kalip tamamlaninca cinlama suresi (sn); savunma kaynakli cinlamadan kisa.")
         .Param("oath_overdrive_tier", 3f, "Taskin Cinlama T3'te calisir.")
         .Param("oath_overdrive_hits", 2f, "Taskin Cinlama: bir cinlamanin yettigi karsilik isabeti (ust sinir).");
        return d;
    }
}
