using System;
using System.Collections.Generic;
using System.Linq;

// K20 Kirik Akor kitinin saf kural testleri: KirikAkorBeste (tekrarsiz beste) durum gecisleri, ust sinir, kirilma,
// pencere, Dash Yemini affi ve tanim sayilarinin tutarliligi.
public static partial class Program
{
    private static void KitKirikAkorTests()
    {
        WeaponKitDef d = WeaponKitCatalog.Get(WeaponKitCatalog.KirikAkor);
        Check("tanim var", d != null);
        if (d == null) return;
        float window = d.Require("akort_window");
        int cap = (int)d.Require("akort_max_distinct");

        var b = new KirikAkorBeste();
        KirikAkorBeste.Step s = b.Register("A", 0f, window, cap);
        Check("ilk kalip besteyi acar, degisim degil", s.distinct == 1 && !s.changed && !s.repeated);
        s = b.Register("B", 1f, window, cap);
        Check("farkli kalip: degisim, iki farkli", s.changed && s.distinct == 2);
        s = b.Register("C", 2f, window, cap);
        Eq("uc farkli kalip", 3, s.distinct);

        // Ardisik tekrar besteyi o kaliptan kirar (A B C C -> C).
        s = b.Register("C", 3f, window, cap);
        Check("ardisik tekrar: degisim degil, beste kirilir", !s.changed && s.repeated && s.distinct == 1 && b.LastPattern == "C");

        // Araya giren tekrar: onceki yerinden kirilir (C A B C -> A B C).
        b.Register("A", 4f, window, cap);
        b.Register("B", 5f, window, cap);
        s = b.Register("C", 6f, window, cap);
        Check("araya giren tekrar kayan kirilma (uzunluk korunur)", s.changed && s.repeated && s.distinct == 3, "farkli=" + s.distinct);
        s = b.Register("A", 7f, window, cap);
        Check("A B C A -> B C A", s.changed && s.repeated && s.distinct == 3 && b.Contains("B") && b.Contains("C"));

        // Ust sinir: en eski duser.
        b.Reset();
        foreach (string id in new[] { "A", "B", "C", "D", "E" }) b.Register(id, 0.5f, window, cap);
        Check("ust sinir: en eski kalip duser", b.Distinct == cap && !b.Contains("A") && b.Contains("E"));
        int cadCap = cap + (int)d.Require("oath_cadence_extra_distinct");
        var cad = new KirikAkorBeste();
        foreach (string id in new[] { "A", "B", "C", "D", "E", "F" }) cad.Register(id, 0.5f, window, cadCap);
        Check("Uzun Beste siniri buyutur", cad.Distinct == cadCap && cadCap > cap, "farkli=" + cad.Distinct);

        // Pencere.
        b.Reset();
        b.Register("A", 0f, window, cap);
        Check("pencere icinde beste surer", !b.Expire(window - 0.1f, window) && b.Distinct == 1);
        Check("uzun ara besteyi kapatir", b.Expire(window + 0.1f, window) && b.Distinct == 0);
        s = b.Register("A", 0f, window, cap);
        s = b.Register("B", window + 1f, window, cap);
        Check("pencere disindaki kalip yeni beste acar (degisim degil)", !s.changed && s.distinct == 1);

        // Dash Yemini: canli bestede af ve uzatma; bir kacinma bir af; sonsuz uzatma yok.
        float extend = d.Require("oath_dash_extend");
        var k = new KirikAkorBeste();
        Check("beste yokken kacinma bir sey vermez", !k.DodgeGrace(0f, window, extend) && !k.ForgivePending);
        k.Register("A", 0f, window, cap);
        k.Register("B", 1f, window, cap);
        Check("canli bestede kacinma af birakir", k.DodgeGrace(4f, window, extend) && k.ForgivePending);
        Check("uzatma gelecege tasinmaz", Math.Abs(k.LastTime - Math.Min(4f, 1f + extend)) < 1e-5f, "son=" + k.LastTime);
        s = k.Register("B", 4.5f, window, cap);
        Check("af: tekrar besteyi kirmaz", s.repeated && s.forgiven && s.distinct == 2 && !k.ForgivePending);
        s = k.Register("B", 5f, window, cap);
        Check("af bir kez: sonraki tekrar kirar", s.repeated && !s.forgiven && s.distinct == 1);
        var noOath = new KirikAkorBeste();
        noOath.Register("A", 0f, window, cap);
        noOath.Register("B", 1f, window, cap);
        s = noOath.Register("B", 4.5f, window, cap);
        Check("Yeminsiz ayni tekrar besteyi kirar (fark olculur)", s.distinct == 1);
        var late = new KirikAkorBeste();
        late.Register("A", 0f, window, cap);
        Check("pencere disinda kacinma beste canlandirmaz", !late.DodgeGrace(window + 0.5f, window, extend));

        // Hesaplar ve tanim.
        Check("vurgu bonusu farkli kalipla dogrusal", Math.Abs(KirikAkorBeste.BonusShare(3, 0.15f) - 0.45f) < 1e-5f);
        int baseCuts = (int)d.Require("ability_base_cuts"), maxCuts = (int)d.Require("ability_max_cuts");
        Eq("Kirik Beste: beste yokken taban kesik", baseCuts, KirikAkorBeste.AbilityCuts(0, baseCuts, maxCuts));
        Eq("Kirik Beste: tek kalipla taban kesik", baseCuts, KirikAkorBeste.AbilityCuts(1, baseCuts, maxCuts));
        Eq("Kirik Beste: uc kalipla iki ek kesik", Math.Min(maxCuts, baseCuts + 2), KirikAkorBeste.AbilityCuts(3, baseCuts, maxCuts));
        Eq("Kirik Beste: ust sinir", maxCuts, KirikAkorBeste.AbilityCuts(99, baseCuts, maxCuts));
        bool gaps = true;
        for (int i = 1; i <= 4; i++) gaps &= d.Has("ability_gap_" + i) && d.Require("ability_gap_" + i) > 0f;
        Check("kesik araliklari tanimli ve pozitif", gaps && d.Require("ability_delay_1") > 0f);
        var gapValues = Enumerable.Range(1, 4).Select(i => d.Require("ability_gap_" + i)).ToArray();
        Check("ritim degisken (araliklar esit degil)", gapValues.Distinct().Count() > 1);
        Check("Aclik esigi ulasilabilir (<= sinir)", d.Require("mythic_min_distinct") <= cap);
        Check("Ses kesigi sinirli (bekleme > 0, hedef <= 5)", d.Require("ses_cut_cooldown") > 0f && d.Require("ses_cut_max_targets") <= 5f);
        Check("metin sayilari tanimla ayni", d.akortDescription.Contains("en çok " + cap) && d.abilityDescription.Contains(baseCuts + " kesik")
            && d.abilityDescription.Contains("en çok " + maxCuts) && d.mythicDescription.Contains("en az " + (int)d.Require("mythic_min_distinct")));
        Check("Yemin eksenleri tablodaki gibi (Cadence, Dash, Overdrive)",
            d.oaths.Select(o => o.axisId).OrderBy(x => x).SequenceEqual(new[] { SkillTreeIds.Cadence, SkillTreeIds.Dash, SkillTreeIds.Overdrive }));
    }
}
