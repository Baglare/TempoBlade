using System;
using System.Collections.Generic;
using System.Linq;

// K20 Birbirini Arayan kitinin saf kural testleri: BirbiriniArayanKitRules Uyum gecisleri, ust sinir, kirilma, sure
// asimi, Aclik, Yemin farki (Dash basamagi, Olcu turu) ve tanim sayilarinin metinle tutarliligi.
public static partial class Program
{
    private static BirbiriniArayanKitRules BaaRules(WeaponKitDef d, bool mythic)
    {
        return new BirbiriniArayanKitRules
        {
            gap = d.Require("akort_gap"), maxSteps = (int)Math.Round(d.Require("akort_max_steps")),
            mythicSteps = (int)Math.Round(d.Require("mythic_steps")), mythicLayer = mythic
        };
    }

    private static void KitBirbiriniArayanTests()
    {
        WeaponKitDef d = WeaponKitCatalog.Get(WeaponKitCatalog.BirbiriniArayan);
        Check("tanim var", d != null);
        if (d == null) return;
        int max = (int)Math.Round(d.Require("akort_max_steps"));
        float gap = d.Require("akort_gap"), per = d.Require("akort_per_step");

        // 1) Ilk eylem basamak vermez; tur degisimi verir; ayni tur ne verir ne bozar.
        var r = BaaRules(d, false);
        Check("ilk eylem gecis degil", !r.Push(DuetFamily.Hit, 0f) && r.Steps == 0);
        Check("ayni tur tekrari gecis degil", !r.Push(DuetFamily.Hit, 0.5f) && r.Steps == 0);
        Check("Dash -> gecis", r.Push(DuetFamily.Dash, 1f) && r.Steps == 1);
        Check("isabet -> gecis", r.Push(DuetFamily.Hit, 1.5f) && r.Steps == 2);
        Check("isabet tekrari Uyumu bozmaz", !r.Push(DuetFamily.Hit, 2f) && r.Steps == 2);
        NearEq("gecis payi basamakla", 2 * per, r.TransitionShare(per));

        // 2) Ust sinir.
        r = BaaRules(d, false);
        DuetFamily[] cycle = { DuetFamily.Hit, DuetFamily.Parry, DuetFamily.Hit, DuetFamily.Dash, DuetFamily.Hit, DuetFamily.Clash, DuetFamily.Hit, DuetFamily.Parry, DuetFamily.Hit };
        for (int i = 0; i < cycle.Length; i++) r.Push(cycle[i], i * 0.5f);
        Eq("Uyum ust sinirda durur", max, r.Steps);
        NearEq("en yuksek gecis payi", max * per, r.TransitionShare(per));

        // 3) Kirilma ve sure asimi.
        r.Break();
        Check("Break Uyumu sifirlar", r.Steps == 0 && r.LastFamily == DuetFamily.None);
        r = BaaRules(d, false);
        r.Push(DuetFamily.Hit, 0f); r.Push(DuetFamily.Dash, 1f);
        Check("ara asilinca Push sifirdan baslar", !r.Push(DuetFamily.Hit, 1f + gap + 0.01f) && r.Steps == 0);
        r = BaaRules(d, false);
        r.Push(DuetFamily.Hit, 0f); r.Push(DuetFamily.Dash, 1f);
        Check("Tick sure asiminda sifirlar", r.Tick(1f + gap + 0.01f) && r.Steps == 0);
        Check("bos tur sayilmaz", !r.Push(DuetFamily.None, 5f));

        // 4) Adim Adim (Dash Yemini): Dash gecisi iki basamak; tavan korunur.
        int dashStep = (int)Math.Round(d.Require("oath_dash_step"));
        var plain = BaaRules(d, false); var oath = BaaRules(d, false);
        plain.Push(DuetFamily.Hit, 0f); oath.Push(DuetFamily.Hit, 0f);
        plain.Push(DuetFamily.Dash, 0.5f, 1); oath.Push(DuetFamily.Dash, 0.5f, dashStep);
        Check("Adim Adim: Dash gecisi daha cok basamak", oath.Steps == dashStep && plain.Steps == 1 && dashStep > 1);
        for (int i = 0; i < 6; i++) oath.Push(i % 2 == 0 ? DuetFamily.Hit : DuetFamily.Dash, 1f + i * 0.3f, dashStep);
        Eq("Adim Adim tavani asmaz", max, oath.Steps);

        // 5) Kesintisiz (Cadence Yemini): Olcu kalibi ayri tur sayilinca isabet tekrari gecis olur.
        var noCad = BaaRules(d, false); var cad = BaaRules(d, false);
        noCad.Push(DuetFamily.Hit, 0f); cad.Push(DuetFamily.Hit, 0f);
        cad.Push(DuetFamily.Pattern, 0.4f);                   // yalniz Yemin varken kit bu turu iter
        bool cadSwitch = cad.Push(DuetFamily.Hit, 0.4f);
        bool noCadSwitch = noCad.Push(DuetFamily.Hit, 0.4f);
        Check("Kesintisiz: kalip sonrasi isabet gecis, yeminsiz degil", cadSwitch && !noCadSwitch && cad.Steps == 2 && noCad.Steps == 0);

        // 6) Aclik: tavanda acik; dusunce kapanir; mitik katmansiz acilmaz.
        var m = BaaRules(d, true);
        for (int i = 0; i < cycle.Length; i++) m.Push(cycle[i], i * 0.5f);
        Check("Aclik tavanda acilir", m.MythicActive);
        var noLayer = BaaRules(d, false);
        for (int i = 0; i < cycle.Length; i++) noLayer.Push(cycle[i], i * 0.5f);
        Check("mitik katmansiz Aclik yok", !noLayer.MythicActive);
        m.Break();
        Check("kirilma Acligi kapatir", !m.MythicActive);

        // 7) Sifirlama.
        var z = BaaRules(d, true);
        for (int i = 0; i < cycle.Length; i++) z.Push(cycle[i], i * 0.5f);
        z.Reset();
        Check("Reset her seyi sifirlar", z.Steps == 0 && z.LastFamily == DuetFamily.None && !z.MythicActive);

        // 8) Tanim sayilari metinle tutarli; Ikiz Kiymik'in kopyasi degil (farkli eksen kumesi, farkli tetik).
        Check("Akort metni", d.akortDescription.Contains(IkzTr(gap) + " sn") && d.akortDescription.Contains("en çok " + max)
            && d.akortDescription.Contains("%" + IkzTr(per * 100f)));
        Check("Ses metni", d.sesDescription.Contains("%" + IkzTr(d.Require("ses_duet") * 100f)) && d.sesDescription.Contains(IkzTr(d.Require("ses_seek_radius")) + " m"));
        Check("Yetenek metni", d.abilityDescription.Contains(IkzTr(d.Require("ability_interval")) + " sn")
            && d.abilityDescription.Contains("dört kesik") && (int)Math.Round(d.Require("ability_cuts")) == 4
            && d.abilityDescription.Contains(IkzTr(d.Require("ability_side_angle")) + "°")
            && d.abilityDescription.Contains(IkzTr(d.Require("ability_range")) + " m")
            && d.abilityDescription.Contains(IkzTr(d.Require("ability_arc")) + "°")
            && d.abilityDescription.Contains("%" + IkzTr(d.Require("ability_damage") * 100f)));
        Check("Aclik metni", d.mythicDescription.Contains("Uyum " + (int)Math.Round(d.Require("mythic_steps"))));
        Check("Adim Adim metni", d.oaths[1].description.Contains("iki basamak") && dashStep == 2);
        Check("Karsi Ezgi metni", d.oaths[2].description.Contains("%" + IkzTr(d.Require("oath_parry_duet") * 100f)));
        Eq("Yemin eksenleri tablodaki uc eksen", "cadence,dash,parry", string.Join(",", d.oaths.Select(o => o.axisId)));
        Check("Ikiz Kiymik ile parametre kumesi ayri (kopya degil)",
            !WeaponKitCatalog.Get(WeaponKitCatalog.IkizKiymik).Parameters.Select(p => p.Key).OrderBy(k => k)
                .SequenceEqual(d.Parameters.Select(p => p.Key).OrderBy(k => k)));
        Check("bekleme mevcut kit butcesinde (12-14 sn)", d.abilityCooldown >= 12f && d.abilityCooldown <= 14f);
    }
}
