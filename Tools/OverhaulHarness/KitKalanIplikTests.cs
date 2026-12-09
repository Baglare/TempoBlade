using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// K20 KalanIplik kitinin saf kural testleri: tanim, metin-sayi tutarliligi, Hasat siniri, Kaderin Makasi, Olum Cemberi
// esigi, Kacinilmaz Son zinciri, iplik kumesi ve Yemin farklari.
public static partial class Program
{
    private static void KitKalanIplikTests()
    {
        string Pct(float v) => "%" + Math.Round(v * 100f).ToString(CultureInfo.InvariantCulture);
        string Tr(float v) => v.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');

        WeaponKitDef d = WeaponKitCatalog.Get(WeaponKitCatalog.KalanIplik);
        Check("KI tanim var", d != null);
        if (d == null) return;
        float P(string k) => d.Require(k);

        Eq("KI kit kimligi", "kalan_iplik", d.kitId);
        Check("KI bekleme 12-14 sn bandinda", d.abilityCooldown >= 12f && d.abilityCooldown <= 14f, "bekleme=" + d.abilityCooldown);
        var axes = new HashSet<string>(d.oaths.Select(o => o.axisId));
        Check("KI Yemin eksenleri Dash/Cadence/Overdrive", axes.SetEquals(new[] { SkillTreeIds.Dash, SkillTreeIds.Cadence, SkillTreeIds.Overdrive }),
            string.Join(",", axes));
        KitOathDef oDash = d.FindOath(KalanIplikKitDef.OathDash), oCad = d.FindOath(KalanIplikKitDef.OathCadence), oOver = d.FindOath(KalanIplikKitDef.OathOverdrive);
        Check("KI Yemin kimlikleri sabitlerle ayni", oDash != null && oCad != null && oOver != null);
        if (oDash == null || oCad == null || oOver == null) return;
        Eq("KI Dash Yemini ekseni", SkillTreeIds.Dash, oDash.axisId);
        Eq("KI Cadence Yemini ekseni", SkillTreeIds.Cadence, oCad.axisId);
        Eq("KI Overdrive Yemini ekseni", SkillTreeIds.Overdrive, oOver.axisId);

        string[] keys =
        {
            "harvest_per_extra", "harvest_cap_extra", "ses_min_tier", "ses_min_targets", "ses_delay", "ses_radius", "ses_damage",
            "ses_max_targets", "ability_windup", "ability_gap", "ability_radius", "ability_damage", "ability_per_extra",
            "ability_extra_cap", "mythic_need", "mythic_chain", "mythic_window", "mythic_chain_cap", "mythic_thread_life",
            "mythic_thread_max", "mythic_thread_damage", "oath_dash_window", "oath_dash_mult", "oath_cadence_cap",
            "oath_overdrive_tier", "oath_overdrive_threshold", "oath_overdrive_radius_mult"
        };
        bool allKeys = true;
        foreach (string k in keys) { bool has = d.Has(k); allKeys &= has; Check("KI davranisin okudugu parametre tanimda: " + k, has); }
        if (!allKeys) return;

        // Metin-sayi tutarliligi
        Check("KI Hasat metni", d.akortDescription.Contains(Pct(P("harvest_per_extra"))) && d.akortDescription.Contains("en çok " + (int)P("harvest_cap_extra")));
        Check("KI Olum Cemberi metni", d.sesDescription.Contains("en az " + (int)P("ses_min_targets")) && d.sesDescription.Contains(Tr(P("ses_delay")) + " sn")
            && d.sesDescription.Contains(Tr(P("ses_radius")) + " birim") && d.sesDescription.Contains("en çok " + (int)P("ses_max_targets"))
            && d.sesDescription.Contains(Pct(P("ses_damage"))) && d.sesDescription.Contains("T" + (int)P("ses_min_tier")));
        Check("KI Kaderin Makasi metni", d.abilityDescription.Contains(Tr(P("ability_windup")) + " sn") && d.abilityDescription.Contains(Tr(P("ability_gap")) + " sn")
            && d.abilityDescription.Contains(Tr(P("ability_radius")) + " birim") && d.abilityDescription.Contains(Pct(P("ability_damage")))
            && d.abilityDescription.Contains(Pct(P("ability_per_extra"))) && d.abilityDescription.Contains("en çok " + (int)P("ability_extra_cap")));
        Check("KI Kacinilmaz Son metni", d.mythicDescription.Contains((int)P("mythic_chain") + " savuruş") && d.mythicDescription.Contains("en az " + (int)P("mythic_need"))
            && d.mythicDescription.Contains(Tr(P("mythic_thread_life")) + " sn") && d.mythicDescription.Contains("en çok " + (int)P("mythic_thread_max"))
            && d.mythicDescription.Contains(Pct(P("mythic_thread_damage"))) && d.mythicDescription.Contains(Tr(P("mythic_window")) + " sn"));
        Check("KI Gezgin Bicici metni", oDash.description.Contains(Tr(P("oath_dash_window")) + " sn") && oDash.description.Contains(Tr(P("oath_dash_mult")) + " katına"));
        Check("KI Son Hasat metni", oCad.description.Contains("en çok " + (int)P("oath_cadence_cap")));
        Check("KI Kara Tirpan metni", oOver.description.Contains("T" + (int)P("oath_overdrive_tier"))
            && oOver.description.Contains((int)P("oath_overdrive_threshold") + " düşmanı")
            && oOver.description.Contains(Tr(P("oath_overdrive_radius_mult")) + " katına"));

        // Hasat
        float per = P("harvest_per_extra");
        int cap = (int)P("harvest_cap_extra");
        NearEq("KI Hasat tek hedefte 0 (tek hedef zaafi)", 0f, KalanIplikKitRules.HarvestFraction(1, per, cap));
        NearEq("KI Hasat iska 0", 0f, KalanIplikKitRules.HarvestFraction(0, per, cap));
        NearEq("KI Hasat iki hedef", per, KalanIplikKitRules.HarvestFraction(2, per, cap));
        NearEq("KI Hasat sinirda", per * cap, KalanIplikKitRules.HarvestFraction(cap + 1, per, cap));
        NearEq("KI Hasat sinirsiz carpan uretmez", per * cap, KalanIplikKitRules.HarvestFraction(40, per, cap));
        NearEq("KI Son Hasat siniri genisletir (Yemin farki)", per * P("oath_cadence_cap"), KalanIplikKitRules.HarvestFraction(40, per, (int)P("oath_cadence_cap")));
        Check("KI Son Hasat siniri tabandan buyuk", P("oath_cadence_cap") > cap);
        Check("KI Gezgin Bicici carpani 1'den buyuk ve tavan 1,1'i asmaz", P("oath_dash_mult") > 1f
            && KalanIplikKitRules.HarvestFraction(40, per, (int)P("oath_cadence_cap")) * P("oath_dash_mult") <= 1.1f);

        // Kaderin Makasi
        float ab = P("ability_damage"), ape = P("ability_per_extra");
        int acap = (int)P("ability_extra_cap");
        NearEq("KI Makas hedefsiz 0", 0f, KalanIplikKitRules.ScissorMultiplier(0, ab, ape, acap));
        NearEq("KI Makas tek hedefte taban", ab, KalanIplikKitRules.ScissorMultiplier(1, ab, ape, acap));
        NearEq("KI Makas kalabalikta buyur", ab + 2 * ape, KalanIplikKitRules.ScissorMultiplier(3, ab, ape, acap));
        NearEq("KI Makas sinirli", ab + acap * ape, KalanIplikKitRules.ScissorMultiplier(99, ab, ape, acap));

        // Olum Cemberi esigi ve Kara Tirpan
        Eq("KI Cember esigi tabanda", (int)P("ses_min_targets"), KalanIplikKitRules.RingThreshold((int)P("ses_min_targets"), false, (int)P("oath_overdrive_threshold")));
        Eq("KI Kara Tirpan T3'te esigi dusurur (Yemin farki)", (int)P("oath_overdrive_threshold"),
            KalanIplikKitRules.RingThreshold((int)P("ses_min_targets"), true, (int)P("oath_overdrive_threshold")));
        Eq("KI Cember esigi 2'nin altina inmez", 2, KalanIplikKitRules.RingThreshold(1, true, 0));
        Check("KI Kara Tirpan yaricapi buyutur", P("oath_overdrive_radius_mult") > 1f);

        // Kacinilmaz Son zinciri
        int need = (int)P("mythic_need");
        int chainNeed = (int)P("mythic_chain");
        var c = new KalanIplikHarvestChain { Cap = (int)P("mythic_chain_cap") };
        for (int i = 0; i < chainNeed - 1; i++) c.RegisterSwing(3, need, i);
        Check("KI zincir esik altinda kapali", !c.Active(chainNeed));
        c.RegisterSwing(need, need, chainNeed);
        Check("KI zincir esikte acik", c.Active(chainNeed), "zincir=" + c.Chain);
        c.RegisterSwing(1, need, chainNeed + 0.5f);
        Check("KI tek hedefli isabet zinciri bozar", c.Chain == 0 && !c.Active(chainNeed));
        for (int i = 0; i < chainNeed; i++) c.RegisterSwing(2, need, 10 + i);
        Check("KI pencere icinde surer", !c.Expire(10 + chainNeed - 1 + P("mythic_window") - 0.01f, P("mythic_window")));
        Check("KI pencere dolunca soner", c.Expire(10 + chainNeed - 1 + P("mythic_window") + 0.01f, P("mythic_window")) && c.Chain == 0);
        for (int i = 0; i < 40; i++) c.RegisterSwing(5, need, 20 + i * 0.1f);
        Eq("KI zincir ust sinirli", (int)P("mythic_chain_cap"), c.Chain);

        // Iplik kumesi
        var t = new KalanIplikThreadSet();
        int max = (int)P("mythic_thread_max");
        float life = P("mythic_thread_life");
        for (int i = 1; i <= max + 3; i++) t.Add(i, 0f, life, max);
        Eq("KI iplik sayisi sinirli", max, t.Count);
        Check("KI dolunca en eski iplik duser", !t.Contains(1) && !t.Contains(3) && t.Contains(max + 3));
        t.Add(0, 0f, life, max);
        Eq("KI kimlik 0 iplik olmaz", max, t.Count);
        t.Add(max + 3, life - 0.5f, life, max);
        Eq("KI omur dolunca kopar (yenilenen kalir)", max - 1, t.Expire(life + 0.01f));
        Check("KI yenilenen iplik kaldi", t.Count == 1 && t.Contains(max + 3));
        Check("KI iplik kaldirma", t.Remove(max + 3) && t.Count == 0 && !t.Remove(max + 3));
        t.Add(7, 0f, life, max); t.Clear();
        Eq("KI temizlik", 0, t.Count);

        Check("KI iplik hasari Ses payindan buyuk, 1'den kucuk", P("mythic_thread_damage") >= P("ses_damage") && P("mythic_thread_damage") < 1f);
        Check("KI Cember hedef sinirli", P("ses_max_targets") >= 1f && P("ses_max_targets") <= 8f);
    }
}
