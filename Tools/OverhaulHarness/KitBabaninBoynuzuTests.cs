using System;
using System.Collections.Generic;
using System.Linq;

// K20 Babanin Boynuzu (danisman taslagi) saf kural testleri: Baski yukleri, Ocak acligi, tanim tutarliligi.
public static partial class Program
{
    private static void KitBabaninBoynuzuTests()
    {
        WeaponKitDef d = WeaponKitCatalog.Get(WeaponKitCatalog.BabaninBoynuzu);
        Check("Babanin Boynuzu: tanim var", d != null);
        if (d == null) return;

        // ── Tanim ──
        Check("Babanin Boynuzu: danisman taslagi", d.advisorDraft);
        Eq("Babanin Boynuzu: Alinan ve Verilen tek kit", WeaponKitCatalog.KitIdForWeapon(WeaponIds.BabaninBoynuzuAlinan),
            WeaponKitCatalog.KitIdForWeapon(WeaponIds.BabaninBoynuzuVerilen));
        var axes = d.oaths.Select(o => o.axisId).OrderBy(a => a).ToArray();
        Check("Babanin Boynuzu: Yemin eksenleri Overdrive/Parry/Cadence",
            axes.SequenceEqual(new[] { SkillTreeIds.Cadence, SkillTreeIds.Overdrive, SkillTreeIds.Parry }), string.Join(",", axes));
        Check("Babanin Boynuzu: Yemin kimlikleri sabitlerle ayni", d.FindOath(BabaninBoynuzuKitDef.OathOverdrive) != null
            && d.FindOath(BabaninBoynuzuKitDef.OathParry) != null && d.FindOath(BabaninBoynuzuKitDef.OathCadence) != null);
        WeaponKitDef cy = WeaponKitCatalog.Get(WeaponKitCatalog.CokenYildiz);
        Check("Babanin Boynuzu: Coken Yildiz'in kopyasi degil (ad ve parametre kumesi farkli)",
            cy != null && d.akortName != cy.akortName && d.abilityName != cy.abilityName && d.mythicName != cy.mythicName
            && !d.Has("catlak_damage") && !cy.Has("akort_per_stack"));
        string[] keys =
        {
            "akort_cap", "akort_life", "akort_gain", "akort_per_stack", "ses_min_tier", "ses_delay", "ses_burst", "ses_splash",
            "ses_splash_range", "ses_splash_arc", "ses_splash_max", "ability_windup", "ability_radius", "ability_damage",
            "ability_stacks", "ability_max_targets", "mythic_min_tier", "mythic_min_streak", "mythic_gain", "mythic_cap_bonus",
            "oath_kor_tier", "oath_kor_mult", "oath_siper_stacks"
        };
        foreach (string k in keys) Check("Babanin Boynuzu: parametre tanimli " + k, d.Has(k));
        Check("Babanin Boynuzu: Akort metni sinir ve omurle tutarli (3, 5 sn)", d.akortDescription.Contains("en çok 3")
            && d.akortDescription.Contains("5 sn") && Math.Abs(d.Require("akort_cap") - 3f) < 0.01f && Math.Abs(d.Require("akort_life") - 5f) < 0.01f);
        Check("Babanin Boynuzu: Ses metni tasma siniriyla tutarli (2)", d.sesDescription.Contains("en çok 2") && Math.Abs(d.Require("ses_splash_max") - 2f) < 0.01f);
        Check("Babanin Boynuzu: Aclik metni sayilarla tutarli (2 Baski, sinir 4, iki saldiri)",
            d.mythicDescription.Contains("2 Baskı") && d.mythicDescription.Contains("sınırı 4") && d.mythicDescription.Contains("iki ağır")
            && Math.Abs(d.Require("mythic_gain") - 2f) < 0.01f && Math.Abs(d.Require("akort_cap") + d.Require("mythic_cap_bonus") - 4f) < 0.01f
            && Math.Abs(d.Require("mythic_min_streak") - 2f) < 0.01f);

        // ── Baski yukleri ──
        var p = new BoynuzPressure();
        Eq("Baski: bos hedef 0", 0, p.Get(1, 0f));
        Eq("Baski: ekleme", 1, p.Add(1, 1, 3, 0f, 5f));
        Eq("Baski: birikir", 2, p.Add(1, 1, 3, 1f, 5f));
        Eq("Baski: ust sinira kirpilir", 3, p.Add(1, 5, 3, 2f, 5f));
        Eq("Baski: rakipler ayri", 0, p.Get(2, 2f));
        Eq("Baski: omur tazelenir (son eklemeden 5 sn)", 3, p.Get(1, 6.9f));
        Eq("Baski: omur dolunca duser", 0, p.Get(1, 7.1f));
        p.Add(1, 2, 3, 10f, 5f);
        Eq("Baski: harcama tamamini siler", 2, p.Consume(1, 10.5f));
        Eq("Baski: harcanmis hedef bos", 0, p.Get(1, 10.6f));
        Eq("Baski: sifir ekleme yuk vermez", 0, p.Add(3, 0, 3, 0f, 5f));
        p.Add(4, 1, 3, 0f, 1f); p.Add(5, 1, 3, 0f, 10f);
        Eq("Baski: toplu sure dusurme", 1, p.Expire(2f));
        Eq("Baski: kalan kayit", 1, p.TrackedCount);
        p.Clear();
        Eq("Baski: temizlik", 0, p.TrackedCount);

        // ── Ocak ──
        var h = new BoynuzHunger();
        Check("Ocak: seri yokken kapali", !h.Active(true, 3, 2, 2));
        h.HeavyLanded();
        Check("Ocak: tek agir isabet yetmez", !h.Active(true, 3, 2, 2));
        h.HeavyLanded();
        Check("Ocak: iki agir isabet + T2 acik", h.Active(true, 2, 2, 2));
        Check("Ocak: Tempo dusunce kapali", !h.Active(true, 1, 2, 2));
        Check("Ocak: Mitik katmani yoksa kapali", !h.Active(false, 3, 2, 2));
        Check("Ocak: iska / hasar seriyi sifirlar", h.Fail() && h.Streak == 0 && !h.Active(true, 3, 2, 2) && !h.Fail());

        // ── Sayisal ──
        NearEq("Baski hasari: yuk basina", 10f * 3 * 0.15f, BoynuzRules.PressureBonus(10f, 3, 0.15f, 1f));
        NearEq("Baski hasari: yuk yoksa 0", 0f, BoynuzRules.PressureBonus(10f, 0, 0.15f, 1.5f));
        Eq("Ocak: kazanc", 2, BoynuzRules.Gain(true, 1, 2));
        Eq("Ocak kapali: kazanc", 1, BoynuzRules.Gain(false, 1, 2));
        Eq("Ocak: sinir +1", 4, BoynuzRules.Cap(true, 3, 1));
        Eq("Ocak kapali: sinir", 3, BoynuzRules.Cap(false, 3, 1));
        float top = d.Require("akort_per_stack") * (d.Require("akort_cap") + d.Require("mythic_cap_bonus")) * d.Require("oath_kor_mult");
        Check("Babanin Boynuzu: en guclu Baski isabeti 1x vurus hasarini asmaz", top <= 1f, "oran=" + top);
    }
}
