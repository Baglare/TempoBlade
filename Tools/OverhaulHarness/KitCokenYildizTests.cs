using System;
using System.Collections.Generic;
using System.Linq;

// K20 Coken Yildiz kitinin saf kural testleri: Catlak kosulu (kirik savunma OKUNUR, uretilmez), Sarsinti tetigi,
// Enkaz acligi, tanim tutarliligi.
public static partial class Program
{
    private static void KitCokenYildizTests()
    {
        WeaponKitDef d = WeaponKitCatalog.Get(WeaponKitCatalog.CokenYildiz);
        Check("Coken Yildiz: tanim var", d != null);
        if (d == null) return;

        // ── Tanim ──
        Eq("Coken Yildiz: Akort adi", "Çatlak", d.akortName);
        Eq("Coken Yildiz: Ses adi", "Sarsıntı", d.sesName);
        Eq("Coken Yildiz: aktif adi", "Yıldız Düşüşü", d.abilityName);
        Eq("Coken Yildiz: Aclik adi", "Enkaz", d.mythicName);
        var axes = d.oaths.Select(o => o.axisId).OrderBy(a => a).ToArray();
        Check("Coken Yildiz: Yemin eksenleri Overdrive/Parry/Cadence",
            axes.SequenceEqual(new[] { SkillTreeIds.Cadence, SkillTreeIds.Overdrive, SkillTreeIds.Parry }), string.Join(",", axes));
        Check("Coken Yildiz: Yemin kimlikleri sabitlerle ayni", d.FindOath(CokenYildizKitDef.OathOverdrive) != null
            && d.FindOath(CokenYildizKitDef.OathParry) != null && d.FindOath(CokenYildizKitDef.OathCadence) != null);
        string[] keys =
        {
            "catlak_damage", "ses_min_tier", "ses_radius", "ses_max_targets", "ses_stability", "ses_health", "ability_windup",
            "ability_offset", "ability_radius", "ability_damage", "ability_broken_mult", "ability_max_targets",
            "ability_reach_margin", "enkaz_window", "enkaz_delay", "enkaz_radius", "enkaz_damage", "enkaz_stability",
            "enkaz_max_targets", "oath_cokus_tier", "oath_cokus_mult", "oath_kalkan_mult"
        };
        foreach (string k in keys) Check("Coken Yildiz: parametre tanimli " + k, d.Has(k));
        Check("Coken Yildiz: Ses metni sinirla tutarli (4)", d.sesDescription.Contains("en çok 4") && Math.Abs(d.Require("ses_max_targets") - 4f) < 0.01f);
        Check("Coken Yildiz: Aclik metni pencereyle tutarli (10 sn)", d.mythicDescription.Contains("10 sn") && Math.Abs(d.Require("enkaz_window") - 10f) < 0.01f);
        Check("Coken Yildiz: Ses kademesi metinle tutarli (2)", d.sesDescription.Contains("2. kademe") && Math.Abs(d.Require("ses_min_tier") - 2f) < 0.01f);
        Check("Coken Yildiz: Dikilitas'tan ayri Yemin kimlikleri",
            d.oaths.All(o => WeaponKitCatalog.Get(WeaponKitCatalog.Dikilitas).FindOath(o.id) == null));

        // ── Catlak: kirik savunma okunur ──
        Check("Catlak: denge kirik acik", CokenYildizRules.IsOpen(true, false, false));
        Check("Catlak: gard kirik acik", CokenYildizRules.IsOpen(false, true, false));
        Check("Catlak: cifte kirilma acikligi acik", CokenYildizRules.IsOpen(false, false, true));
        Check("Catlak: saglam savunma kapali", !CokenYildizRules.IsOpen(false, false, false));
        Check("Catlak: acik hedefe sonraki saldiri", CokenYildizRules.CatlakApplies(true, 7, 5));
        Check("Catlak: savunmayi kiran saldiri (ayni kok) almaz", !CokenYildizRules.CatlakApplies(true, 5, 5));
        Check("Catlak: kapali hedef almaz", !CokenYildizRules.CatlakApplies(false, 7, 5));
        Check("Catlak: kok bilinmiyorsa yalniz aciklik", CokenYildizRules.CatlakApplies(true, 0, 0));
        NearEq("Catlak: hasar orani", 20f * 0.35f * 1.6f, CokenYildizRules.CatlakBonus(20f, 0.35f, 1.6f));
        NearEq("Catlak: negatif hasar sifir", 0f, CokenYildizRules.CatlakBonus(-1f, 0.35f, 1f));

        // ── Sarsinti tetigi ──
        Check("Sarsinti: Ses + T2 + agir", CokenYildizRules.SarsintiTriggers(true, 2, 2, true, false, false));
        Check("Sarsinti: dusuk Tempo tetiklemez", !CokenYildizRules.SarsintiTriggers(true, 1, 2, true, false, false));
        Check("Sarsinti: Ses katmani yoksa tetiklemez", !CokenYildizRules.SarsintiTriggers(false, 3, 2, true, false, false));
        Check("Sarsinti: hafif vurus tetiklemez", !CokenYildizRules.SarsintiTriggers(true, 3, 2, false, false, false));
        // ── S14: garda inen agir vurus ──
        NearEq("S14: gercek isabette taban can hasari", 30f, CokenYildizRules.SarsintiBasis(30f, false, 50f));
        NearEq("S14: gardin yuttugu isabette taban savunmadan onceki hasar", 50f, CokenYildizRules.SarsintiBasis(0f, true, 50f));
        NearEq("S14: sizintili gard isabetinde buyuk olan", 50f, CokenYildizRules.SarsintiBasis(8f, true, 50f));
        NearEq("S14: gard disinda can hasari 0 ise taban 0", 0f, CokenYildizRules.SarsintiBasis(0f, false, 50f));
        NearEq("S14: negatif girdi 0", 0f, CokenYildizRules.SarsintiBasis(-3f, true, -5f));
        Check("S14: metin garda inen vurusu soyler", d.sesDescription.Contains("gardına"));
        Check("Sarsinti: vurgu Dovum'suz tetiklemez", !CokenYildizRules.SarsintiTriggers(true, 3, 2, false, true, false));
        Check("Sarsinti: Dovum ile vurgu tetikler (Yemin farki)", CokenYildizRules.SarsintiTriggers(true, 3, 2, false, true, true));

        // ── Enkaz acligi ──
        var h = new CokenYildizHunger();
        Check("Enkaz: ilk kirilma acligi acar, dalga yok", !h.RegisterBreak(0f, 10f) && h.Active);
        Check("Enkaz: pencere icinde yeni kirilma dalga", h.RegisterBreak(5f, 10f) && h.Breaks == 2);
        Check("Enkaz: pencere icinde suruyor", !h.Expire(14.9f, 10f) && h.Active);
        Check("Enkaz: pencere dolunca kapanir", h.Expire(15.1f, 10f) && !h.Active);
        Check("Enkaz: kapandiktan sonra ilk kirilma yine dalgasiz", !h.RegisterBreak(20f, 10f));
        Check("Enkaz: gecikmis kirilma dalga dogurmaz", !h.RegisterBreak(40f, 10f) && h.Active);
        h.Reset();
        Check("Enkaz: sifirlama", !h.Active && h.Breaks == 0);

        // ── Butce ──
        Check("Coken Yildiz: Catlak en guclu hali 1x isabeti asmaz",
            d.Require("catlak_damage") * d.Require("oath_cokus_mult") * d.Require("oath_kalkan_mult") <= 1f);
        Check("Coken Yildiz: Sarsinti can hasari Yetim Celik Ses dalgasindan (0,35) dusuk", d.Require("ses_health") < 0.35f);
    }
}
