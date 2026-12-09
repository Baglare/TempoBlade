using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// K20 OndenGiden kitinin saf kural testleri: tanim, metin-sayi tutarliligi, Uc Nokta olcusu, Dokunulmaz Mesafe zinciri,
// Ufku Delen uc carpani ve Yemin farklari.
public static partial class Program
{
    private static void KitOndenGidenTests()
    {
        string Pct(float v) => "%" + Math.Round(v * 100f).ToString(CultureInfo.InvariantCulture);
        string Tr(float v) => v.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');

        WeaponKitDef d = WeaponKitCatalog.Get(WeaponKitCatalog.OndenGiden);
        Check("OG tanim var", d != null);
        if (d == null) return;
        float P(string k) => d.Require(k);

        // Tanim ve Yeminler
        Eq("OG kit kimligi", "onden_giden", d.kitId);
        Check("OG danisman taslagi degil", !d.advisorDraft && !d.legacyTexts);
        Check("OG bekleme 12-14 sn bandinda", d.abilityCooldown >= 12f && d.abilityCooldown <= 14f, "bekleme=" + d.abilityCooldown);
        var axes = new HashSet<string>(d.oaths.Select(o => o.axisId));
        Check("OG Yemin eksenleri Dash/Parry/Cadence", axes.SetEquals(new[] { SkillTreeIds.Dash, SkillTreeIds.Parry, SkillTreeIds.Cadence }),
            string.Join(",", axes));
        Check("OG Yemin kimlikleri sabitlerle ayni", d.FindOath(OndenGidenKitDef.OathDash) != null && d.FindOath(OndenGidenKitDef.OathParry) != null
            && d.FindOath(OndenGidenKitDef.OathCadence) != null);
        if (d.FindOath(OndenGidenKitDef.OathDash) == null || d.FindOath(OndenGidenKitDef.OathParry) == null || d.FindOath(OndenGidenKitDef.OathCadence) == null) return;
        Eq("OG Dash Yemini ekseni", SkillTreeIds.Dash, d.FindOath(OndenGidenKitDef.OathDash).axisId);
        Eq("OG Parry Yemini ekseni", SkillTreeIds.Parry, d.FindOath(OndenGidenKitDef.OathParry).axisId);
        Eq("OG Cadence Yemini ekseni", SkillTreeIds.Cadence, d.FindOath(OndenGidenKitDef.OathCadence).axisId);

        string[] keys =
        {
            "tip_zone", "tip_bonus", "ses_min_tier", "ses_line_length", "ses_line_half_width", "ses_line_damage", "ability_windup",
            "ability_length", "ability_half_width", "ability_damage", "ability_tip_zone", "ability_tip_mult", "ability_max_targets",
            "mythic_chain", "mythic_window", "mythic_tip_bonus", "mythic_chain_cap", "oath_dash_window", "oath_dash_tip_zone",
            "oath_parry_window", "oath_parry_stability", "oath_cadence_length_mult"
        };
        bool allKeys = true;
        foreach (string k in keys) { bool has = d.Has(k); allKeys &= has; Check("OG davranisin okudugu parametre tanimda: " + k, has); }
        if (!allKeys) return;

        // Metin-sayi tutarliligi (oyuncuya gorunen sayi tanimdaki degerle ayni)
        Check("OG Uc Nokta metni bolge ve bonusu soyler", d.akortDescription.Contains(Pct(P("tip_zone"))) && d.akortDescription.Contains(Pct(P("tip_bonus"))));
        Check("OG Ufuk metni uzunluk ve payi soyler", d.sesDescription.Contains(Tr(P("ses_line_length"))) && d.sesDescription.Contains(Pct(P("ses_line_damage")))
            && d.sesDescription.Contains("T" + (int)P("ses_min_tier")));
        Check("OG Ufku Delen metni sayilari soyler", d.abilityDescription.Contains(Tr(P("ability_windup"))) && d.abilityDescription.Contains(Tr(P("ability_length")) + " birim")
            && d.abilityDescription.Contains(Pct(P("ability_damage"))) && d.abilityDescription.Contains(Pct(P("ability_tip_zone")))
            && d.abilityDescription.Contains(Tr(P("ability_tip_mult"))) && d.abilityDescription.Contains("en çok " + (int)P("ability_max_targets")));
        Check("OG Dokunulmaz Mesafe metni sayilari soyler", d.mythicDescription.Contains((int)P("mythic_chain") + " saldırını")
            && d.mythicDescription.Contains(Pct(P("mythic_tip_bonus"))) && d.mythicDescription.Contains(Tr(P("mythic_window")) + " sn"));
        Check("OG Ileri Hat metni", d.FindOath(OndenGidenKitDef.OathDash).description.Contains(Tr(P("oath_dash_window")) + " sn")
            && d.FindOath(OndenGidenKitDef.OathDash).description.Contains(Pct(P("oath_dash_tip_zone"))));
        Check("OG Sinir metni", d.FindOath(OndenGidenKitDef.OathParry).description.Contains(Tr(P("oath_parry_window")) + " sn")
            && d.FindOath(OndenGidenKitDef.OathParry).description.Contains(Tr(P("oath_parry_stability")) + " katı"));
        Check("OG Olculu Adim metni", d.FindOath(OndenGidenKitDef.OathCadence).description.Contains(Tr(P("oath_cadence_length_mult")) + " kat"));

        // Uc Nokta olcusu
        Check("OG uc: erisimin sonu uctur", OndenGidenKitRules.IsTip(3.0f, 3f, 0.3f));
        Check("OG uc: esik dahil", OndenGidenKitRules.IsTip(2.1f, 3f, 0.3f));
        Check("OG uc: yakin isabet uc degil", !OndenGidenKitRules.IsTip(2.0f, 3f, 0.3f) && !OndenGidenKitRules.IsTip(0.4f, 3f, 0.3f));
        Check("OG uc: erisim bilinmiyorsa uc yok", !OndenGidenKitRules.IsTip(2.9f, 0f, 0.3f));
        Check("OG uc: bolge 0 ise uc yok", !OndenGidenKitRules.IsTip(3f, 3f, 0f));
        Check("OG uc: NaN uzaklik uc degil", !OndenGidenKitRules.IsTip(float.NaN, 3f, 0.3f));
        Check("OG Ileri Hat bolgeyi genisletir (Yemin farki)", OndenGidenKitRules.IsTip(1.4f, 3f, P("oath_dash_tip_zone"))
            && !OndenGidenKitRules.IsTip(1.4f, 3f, P("tip_zone")));
        Check("OG Ileri Hat bolgesi tabandan genis ve 1'den kucuk", P("oath_dash_tip_zone") > P("tip_zone") && P("oath_dash_tip_zone") < 1f);

        // Dokunulmaz Mesafe zinciri
        int need = (int)P("mythic_chain");
        var c = new OndenGidenTipChain { Cap = (int)P("mythic_chain_cap") };
        for (int i = 0; i < need - 1; i++) c.RegisterAttack(true, i * 0.5f);
        Check("OG zincir esik altinda kapali", !c.Active(need), "zincir=" + c.Chain);
        Check("OG yakin isabet zinciri bozmaz ve buyutmez", !c.RegisterAttack(false, 1.0f) && c.Chain == need - 1);
        c.RegisterAttack(true, 1.2f);
        Check("OG zincir esikte acik", c.Active(need), "zincir=" + c.Chain);
        Check("OG pencere icinde sonmez", !c.Expire(1.2f + P("mythic_window") - 0.01f, P("mythic_window")) && c.Active(need));
        Check("OG pencere dolunca soner", c.Expire(1.2f + P("mythic_window") + 0.01f, P("mythic_window")) && c.Chain == 0);
        for (int i = 0; i < need; i++) c.RegisterAttack(true, 10f + i * 0.2f);
        Check("OG iska zinciri bozar", c.RegisterWhiff() && c.Chain == 0);
        for (int i = 0; i < need; i++) c.RegisterAttack(true, 20f + i * 0.2f);
        Check("OG hasar almak zinciri bozar", c.RegisterHurt() && c.Chain == 0);
        Check("OG bos zincirde iska degisiklik degil", !c.RegisterWhiff());
        for (int i = 0; i < 50; i++) c.RegisterAttack(true, 30f + i * 0.1f);
        Eq("OG zincir ust sinirli", (int)P("mythic_chain_cap"), c.Chain);

        // Ufku Delen
        float len = P("ability_length");
        NearEq("OG Ufku Delen ucundaki hedef carpan alir", P("ability_tip_mult"), OndenGidenKitRules.LineTipMultiplier(len * 0.9f, len, P("ability_tip_zone"), P("ability_tip_mult")));
        NearEq("OG Ufku Delen yakin hedef tabanda", 1f, OndenGidenKitRules.LineTipMultiplier(len * 0.3f, len, P("ability_tip_zone"), P("ability_tip_mult")));
        NearEq("OG carpan 1'in altina inmez", 1f, OndenGidenKitRules.LineTipMultiplier(len, len, 0.3f, 0.5f));

        // Butce akli (nihai denge degil; ust sinir korumasi)
        Check("OG Mitik bonus Akort'tan buyuk, 1'den kucuk", P("mythic_tip_bonus") > P("tip_bonus") && P("mythic_tip_bonus") < 1f);
        Check("OG Ufuk payi mevcut Ses bandinda (<= 0,4)", P("ses_line_damage") > 0f && P("ses_line_damage") <= 0.4f);
        Check("OG Ufku Delen hedef sinirli", P("ability_max_targets") >= 1f && P("ability_max_targets") <= 6f);
        Check("OG Ufku Delen en yuksek hedef hasari 1,5 silah hasarini asmaz", P("ability_damage") * P("ability_tip_mult") <= 1.5f);
        Check("OG Olculu Adim uzatir", P("oath_cadence_length_mult") > 1f);
        Check("OG Sinir denge hasari pozitif", P("oath_parry_stability") > 0f);
    }
}
