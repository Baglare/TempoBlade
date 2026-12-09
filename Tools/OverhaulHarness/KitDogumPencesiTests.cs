using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// K20 DogumPencesi kitinin saf kural testleri: tanim, metin-sayi tutarliligi, Kanin Cagrisi zinciri, form bicimleri
// (Tasan Doga yayi, Koparis), Dogum Hakki surdurme sarti ve Yemin farklari.
public static partial class Program
{
    private static void KitDogumPencesiTests()
    {
        string Pct(float v) => "%" + Math.Round(v * 100f).ToString(CultureInfo.InvariantCulture);
        string Tr(float v) => v.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');

        WeaponKitDef d = WeaponKitCatalog.Get(WeaponKitCatalog.DogumPencesi);
        Check("DP tanim var", d != null);
        if (d == null) return;
        float P(string k) => d.Require(k);

        Eq("DP kit kimligi", "dogum_pencesi", d.kitId);
        Check("DP bekleme 12-14 sn bandinda", d.abilityCooldown >= 12f && d.abilityCooldown <= 14f, "bekleme=" + d.abilityCooldown);
        var axes = new HashSet<string>(d.oaths.Select(o => o.axisId));
        Check("DP Yemin eksenleri Overdrive/Dash/Iblis", axes.SetEquals(new[] { SkillTreeIds.Overdrive, SkillTreeIds.Dash, SkillTreeIds.Demon }),
            string.Join(",", axes));
        KitOathDef oOver = d.FindOath(DogumPencesiKitDef.OathOverdrive), oDash = d.FindOath(DogumPencesiKitDef.OathDash), oDemon = d.FindOath(DogumPencesiKitDef.OathDemon);
        Check("DP Yemin kimlikleri sabitlerle ayni", oOver != null && oDash != null && oDemon != null);
        if (oOver == null || oDash == null || oDemon == null) return;
        Eq("DP Iblis Yemini ekseni 'demon'", "demon", oDemon.axisId);
        Eq("DP Overdrive Yemini ekseni", SkillTreeIds.Overdrive, oOver.axisId);
        Eq("DP Dash Yemini ekseni", SkillTreeIds.Dash, oDash.axisId);

        string[] keys =
        {
            "akort_window", "akort_max_chain", "akort_close_range", "akort_stability_per_step", "ses_min_tier", "ses_min_chain",
            "ses_reach", "ses_damage", "ses_arc_human", "ses_arc_partial", "ses_arc_demon", "ability_range", "ability_arc",
            "ability_windup", "ability_reach_slack", "ability_damage", "ability_per_chain", "ability_stability",
            "ability_human_focus", "ability_partial_share", "ability_splash_radius", "ability_splash_damage", "ability_splash_max",
            "mythic_min_tier", "mythic_hold", "mythic_max_chain", "mythic_bonus", "oath_overdrive_tier", "oath_overdrive_loss",
            "oath_dash_window", "oath_dash_steps", "oath_demon_window", "oath_demon_return"
        };
        bool allKeys = true;
        foreach (string k in keys) { bool has = d.Has(k); allKeys &= has; Check("DP davranisin okudugu parametre tanimda: " + k, has); }
        if (!allKeys) return;

        // Metin-sayi tutarliligi
        Check("DP Kanin Cagrisi metni", d.akortDescription.Contains(Tr(P("akort_window")) + " sn") && d.akortDescription.Contains(Tr(P("akort_close_range")) + " birim")
            && d.akortDescription.Contains("en çok " + (int)P("akort_max_chain")) && d.akortDescription.Contains(Pct(P("akort_stability_per_step"))));
        Check("DP Tasan Doga metni", d.sesDescription.Contains("en az " + (int)P("ses_min_chain")) && d.sesDescription.Contains(Tr(P("ses_reach")) + " birim")
            && d.sesDescription.Contains(Pct(P("ses_damage"))) && d.sesDescription.Contains((int)P("ses_arc_human") + "°")
            && d.sesDescription.Contains((int)P("ses_arc_partial") + "°") && d.sesDescription.Contains((int)P("ses_arc_demon") + "°")
            && d.sesDescription.Contains("T" + (int)P("ses_min_tier")));
        Check("DP Koparis metni", d.abilityDescription.Contains(Tr(P("ability_windup")) + " sn") && d.abilityDescription.Contains(Tr(P("ability_range")) + " birim")
            && d.abilityDescription.Contains(Pct(P("ability_damage"))) && d.abilityDescription.Contains(Pct(P("ability_per_chain")))
            && d.abilityDescription.Contains(Tr(P("ability_stability")) + " katı") && d.abilityDescription.Contains(Pct(P("ability_human_focus")))
            && d.abilityDescription.Contains("en çok " + (int)P("ability_splash_max")) && d.abilityDescription.Contains(Pct(P("ability_splash_damage"))));
        Check("DP Dogum Hakki metni", d.mythicDescription.Contains(Tr(P("mythic_hold")) + " sn") && d.mythicDescription.Contains("T" + (int)P("mythic_min_tier"))
            && d.mythicDescription.Contains((int)P("mythic_max_chain") + "'ya") && d.mythicDescription.Contains(Pct(P("mythic_bonus"))));
        Check("DP Icgudu metni", oOver.description.Contains("T" + (int)P("oath_overdrive_tier")) && oOver.description.Contains((int)P("oath_overdrive_loss") + " basamak"));
        Check("DP Sicrayis metni", oDash.description.Contains(Tr(P("oath_dash_window")) + " sn") && oDash.description.Contains((int)P("oath_dash_steps") + " basamak"));
        Check("DP Kanla Karsilik metni", oDemon.description.Contains(Tr(P("oath_demon_window")) + " sn") && oDemon.description.Contains(Pct(P("oath_demon_return")))
            && oDemon.description.Contains((int)P("ses_arc_demon") + "°"));

        // Kanin Cagrisi zinciri
        int cap = (int)P("akort_max_chain");
        float win = P("akort_window");
        var c = new DogumPencesiBloodChain();
        for (int i = 0; i < cap + 3; i++) c.RegisterHit(i * 0.5f, win, cap);
        Eq("DP zincir sinirli", cap, c.Chain);
        Eq("DP pencere asilinca zincir yeniden baslar", 1, c.RegisterHit(100f, win, cap));
        c.RegisterHit(100.5f, win, cap);
        c.RegisterWhiff(false, 1);
        Eq("DP iska zinciri sondurur", 0, c.Chain);
        c.RegisterHit(200f, win, cap); c.RegisterHit(200.3f, win, cap); c.RegisterHit(200.6f, win, cap);
        c.RegisterWhiff(true, (int)P("oath_overdrive_loss"));
        Eq("DP Icgudu: zirvede iska yalniz basamak dusurur (Yemin farki)", 3 - (int)P("oath_overdrive_loss"), c.Chain);
        Check("DP pencere icinde sonmez", !c.Expire(200.6f + win - 0.01f, win) && c.Chain > 0);
        Check("DP beklemek zinciri sondurur", c.Expire(200.6f + win + 0.01f, win) && c.Chain == 0);
        var s = new DogumPencesiBloodChain();
        s.RegisterHit(0f, win, cap);
        Eq("DP Sicrayis ek basamagi (Yemin farki)", 2 + (int)P("oath_dash_steps"), s.RegisterHit(0.3f, win, cap, (int)P("oath_dash_steps")));
        c.RegisterHit(300f, win, cap); c.RegisterHit(300.2f, win, cap);
        Eq("DP Koparis zinciri tuketir", 2, c.Consume());
        Eq("DP tuketilen zincir sifir", 0, c.Chain);
        int mcap = (int)P("mythic_max_chain");
        for (int i = 0; i < mcap + 2; i++) c.RegisterHit(400f + i * 0.2f, win, mcap);
        Eq("DP Dogum Hakki genis sinir", mcap, c.Chain);
        c.ClampTo(cap);
        Eq("DP Mitik kapaninca zincir taban sinirina iner", cap, c.Chain);

        // Form bicimleri
        DogumPencesiKoparisShape hu = DogumPencesiKitRules.Koparis(DogumPencesiForm.Insan, P("ability_human_focus"), P("ability_partial_share"));
        DogumPencesiKoparisShape de = DogumPencesiKitRules.Koparis(DogumPencesiForm.Iblis, P("ability_human_focus"), P("ability_partial_share"));
        DogumPencesiKoparisShape pr = DogumPencesiKitRules.Koparis(DogumPencesiForm.Oncesi, P("ability_human_focus"), P("ability_partial_share"));
        Check("DP Insan Koparis odakli, alan yok", hu.focusBonus > 0f && hu.splashShare == 0f);
        Check("DP Iblis Koparis ikincil alanli, odak yok", de.focusBonus == 0f && de.splashShare > 0f);
        Check("DP form oncesi kismi (ikisinin arasi)", pr.focusBonus > 0f && pr.focusBonus < hu.focusBonus && pr.splashShare > 0f && pr.splashShare < de.splashShare);
        Check("DP hicbir formda ikisi birden tam degil", !(hu.splashShare >= 1f && hu.focusBonus >= P("ability_human_focus"))
            && !(de.splashShare >= 1f && de.focusBonus >= P("ability_human_focus")));
        Check("DP Iblis sicramasi sinirli", P("ability_splash_max") >= 1f && P("ability_splash_max") <= 5f && P("ability_splash_damage") < P("ability_damage"));
        float ah = P("ses_arc_human"), ap = P("ses_arc_partial"), adm = P("ses_arc_demon");
        NearEq("DP Tasan Doga Insan yayi", ah, DogumPencesiKitRules.SesArc(DogumPencesiForm.Insan, false, ah, ap, adm));
        NearEq("DP Tasan Doga form oncesi yayi", ap, DogumPencesiKitRules.SesArc(DogumPencesiForm.Oncesi, false, ah, ap, adm));
        NearEq("DP Tasan Doga Iblis yayi", adm, DogumPencesiKitRules.SesArc(DogumPencesiForm.Iblis, false, ah, ap, adm));
        NearEq("DP Kanla Karsilik Insan formunda da Iblis uzantisi (Yemin farki)", adm, DogumPencesiKitRules.SesArc(DogumPencesiForm.Insan, true, ah, ap, adm));
        NearEq("DP Kanla Karsilik form oncesinde de Iblis uzantisi", adm, DogumPencesiKitRules.SesArc(DogumPencesiForm.Oncesi, true, ah, ap, adm));
        Check("DP yaylar dardan genise", ah < ap && ap < adm && adm < 180f);

        // Dogum Hakki surdurme
        var h = new DogumPencesiTierHold();
        float hold = P("mythic_hold");
        h.Update(0f, true, hold);
        Check("DP Dogum Hakki anlik tirmanisla acilmaz", !h.Active);
        Check("DP Dogum Hakki surdurunce acilir", h.Update(hold + 0.01f, true, hold) && h.Active);
        Check("DP kademe dusunce hemen kapanir", h.Update(hold + 0.5f, false, hold) && !h.Active);
        h.Update(hold + 0.6f, true, hold);
        Check("DP yeniden acmak icin sure bastan", !h.Active && !h.Update(hold + 0.6f + hold - 0.1f, true, hold));
        h.Reset();
        Check("DP sifirlama kapatir", !h.Active);

        Check("DP Ses payi mevcut bantta (<= 0,4)", P("ses_damage") > 0f && P("ses_damage") <= 0.4f);
        Check("DP Akort denge tavani Yetim Celik tavanini asmaz (0,6)", P("akort_stability_per_step") * P("akort_max_chain") <= 0.6f + 1e-4f);
    }
}
