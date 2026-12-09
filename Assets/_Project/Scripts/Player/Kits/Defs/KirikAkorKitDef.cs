/// <summary>Kirik Akor kitinin saf tanimi (K20): metinler, Yeminler ve butun sayisal baslangic degerleri.</summary>
/// <remarks>
/// Kimlik: kilic, "kirik beste". Yetim Celik ayni ritmi surdurmeyi odullendirir; Kirik Akor ayni kalibi TEKRAR ETMEMEYI.
/// Odak vurgu (Olcu kalibi tamamlama) isabetleridir: bunlar siradan isabetten seyrek oldugu icin pay daha yuksek, ama
/// besteye eklenen her farkli kalip ile kademeli. Butce dayanagi Yetim Celik / Igne P(...) degerleri; nihai denge degildir.
/// </remarks>
public static class KirikAkorKitDef
{
    public const string OathCadence = WeaponKitCatalog.KirikAkor + "_oath_cadence";
    public const string OathDash = WeaponKitCatalog.KirikAkor + "_oath_dash";
    public const string OathOverdrive = WeaponKitCatalog.KirikAkor + "_oath_overdrive";

    public const int MaxDistinct = 3;
    public const int CadenceExtraDistinct = 2;
    public const int MythicMinDistinct = 3;
    public const int AbilityBaseCuts = 3;
    public const int AbilityMaxCuts = 5;

    public static WeaponKitDef Build()
    {
        var d = new WeaponKitDef(WeaponKitCatalog.KirikAkor)
        {
            akortName = "Ayrık Ses",
            akortDescription = "Tamamladığın her Ölçü kalıbı besteye girer. Bestede birbirinden farklı kalıp arttıkça Vurgu isabetin ek hasar verir (en çok "
                + MaxDistinct + " kalıp). Aynı kalıbı tekrar etmek besteyi o kalıptan kırar; uzun ara besteyi kapatır.",
            sesName = "Kırık Geçiş",
            sesDescription = "T2 ve üstünde bir kalıptan farklı bir kalıba geçtiğinde önüne kısa, sınırlı bir ek kesik çıkar.",
            abilityName = "Kırık Beste",
            abilityDescription = "Önündeki rakiplere düzensiz aralıklarla " + AbilityBaseCuts + " kesik dizisi salar; bestedeki her ek farklı kalıp bir kesik ekler (en çok "
                + AbilityMaxCuts + "). Dizi sürerken hasar alırsan kalan kesikler düşer. Yakında rakip yoksa bekleme harcanmaz.",
            abilityCooldown = 13f,
            mythicName = "Tekrarsız Beste",
            mythicDescription = "Beste en az " + MythicMinDistinct
                + " farklı kalıba ulaşınca Kırık Geçiş kademe şartı ve ara beklemesi olmadan, daha sert çıkar. Beste kırılınca yalnız bu güç kapanır.",
            oaths = new[]
            {
                new KitOathDef(OathCadence, "Uzun Beste", SkillTreeIds.Cadence,
                    "Beste " + CadenceExtraDistinct + " kalıp daha uzun tutulur (en çok " + (MaxDistinct + CadenceExtraDistinct) + " farklı kalıp)."),
                new KitOathDef(OathDash, "Kayan Akor", SkillTreeIds.Dash,
                    "Beste açıkken gerçek bir saldırıdan kaçınmak besteyi canlı tutar; ardından gelen ilk tekrar besteyi kırmaz."),
                new KitOathDef(OathOverdrive, "Taşkın Akor", SkillTreeIds.Overdrive,
                    "Kırık Geçiş kesiği daha sert vurur ve daha çok rakibe ulaşır."),
            }
        };

        d.Param("akort_window", 6f, "Beste penceresi (sn): iki kalip tamamlama arasi en uzun ara. Kalip 2-4 nota surdugu icin Igne dikisinin (4 sn) ustunde.")
         .Param("akort_max_distinct", MaxDistinct, "Bestedeki farkli kalip ust siniri. Uc: erken acilan kalip sayisi icinde ulasilabilir.")
         .Param("akort_per_distinct", 0.15f, "Farkli kalip basina vurgu isabetine ek ikincil hasar (payi). Uc kalipta 0.45; vurgu seyrek oldugu icin Yetim Celik Ses 0.35'in biraz ustu.")
         .Param("ses_min_tier", 2f, "Ses kademe esigi (T2): yuksek Tempo.")
         .Param("ses_cut_range", 2.6f, "Kirik Gecis kesik erisimi (birim). Yetim Celik Ses dalgasi 2.2'den biraz uzun, daha dar.")
         .Param("ses_cut_arc", 80f, "Kirik Gecis kesik yayi (derece). Yetim Celik dalgasi 120; sinirli tek kesik.")
         .Param("ses_cut_damage", 0.4f, "Kesik hasari (vurgu isabetinin payi) = Igne Ses yansimasi 0.4.")
         .Param("ses_cut_max_targets", 3f, "Kesigin vurdugu en cok rakip (sinirli).")
         .Param("ses_cut_cooldown", 1.5f, "Kesikler arasi en kisa sure (sn): sinirli ek kesik.")
         .Param("ability_range", 3.2f, "Kirik Beste kosulu: bu yaricapta canli rakip yoksa yetenek calismaz, bekleme harcanmaz.")
         .Param("ability_cut_range", 2.8f, "Her kesigin erisimi (birim).")
         .Param("ability_cut_arc", 100f, "Her kesigin yayi (derece). Orta yay; dizi yonu etkinlestirmede kilitlenir.")
         .Param("ability_cut_damage", 0.45f, "Kesik basina ikincil hasar (taban vurus x). Uc kesik 1.35, bes kesik 2.25 (Kanon 3 x 0.6 = 1.8 cevresinde).")
         .Param("ability_cut_swing", 25f, "Kesikler arasi aci kaymasi (derece, sirayla sag/sol): kirik dizi gorunumu.")
         .Param("ability_base_cuts", AbilityBaseCuts, "Taban kesik sayisi.")
         .Param("ability_max_cuts", AbilityMaxCuts, "En cok kesik (taban + bestedeki ek farkli kalip basina bir).")
         .Param("ability_delay_1", 0.15f, "Ilk kesik gecikmesi (sn). Duzensiz ritim: kisa-uzun-kisa-uzun.")
         .Param("ability_gap_1", 0.4f, "1->2 kesik arasi (sn).")
         .Param("ability_gap_2", 0.2f, "2->3 kesik arasi (sn).")
         .Param("ability_gap_3", 0.55f, "3->4 kesik arasi (sn).")
         .Param("ability_gap_4", 0.25f, "4->5 kesik arasi (sn).")
         .Param("mythic_min_distinct", MythicMinDistinct, "Aclik esigi: tekrarsiz uc farkli kalip.")
         .Param("mythic_cut_mult", 1.3f, "Aclikta Kirik Gecis hasar carpani.")
         .Param("oath_cadence_extra_distinct", CadenceExtraDistinct, "Uzun Beste: farkli kalip sinirina eklenen basamak.")
         .Param("oath_dash_extend", 2f, "Kayan Akor: gercek kacinmanin besteyi uzattigi sure (sn; en cok kacinma anina kadar, sonsuz uzatma yok).")
         .Param("oath_overdrive_cut_mult", 1.6f, "Taskin Akor: Kirik Gecis hasar carpani.")
         .Param("oath_overdrive_extra_targets", 2f, "Taskin Akor: Kirik Gecisin ek hedef sayisi.");
        return d;
    }
}
