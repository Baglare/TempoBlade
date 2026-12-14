using System;
using System.Collections.Generic;
using System.Linq;

// K20 Ikiz Kiymik kitinin saf kural testleri: IkizKiymikKitRules durum gecisleri, ust sinirlar, sifirlanma, Yemin farki
// ve tanim sayilarinin metinle tutarliligi.
public static partial class Program
{
    private static string IkzTr(float v) { return v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ','); }

    private static IkizKiymikKitRules IkzRules(WeaponKitDef d, bool mythic)
    {
        return new IkizKiymikKitRules
        {
            window = d.Require("akort_window"), nearRange = d.Require("akort_near_range"), mythicGap = d.Require("mythic_gap"),
            mythicPairs = (int)Math.Round(d.Require("mythic_pairs")), mythicCharges = (int)Math.Round(d.Require("mythic_charges")),
            mythicLayer = mythic
        };
    }

    private static void KitIkizKiymikTests()
    {
        WeaponKitDef d = WeaponKitCatalog.Get(WeaponKitCatalog.IkizKiymik);
        Check("tanim var", d != null);
        if (d == null) return;
        float win = d.Require("akort_window"), near = d.Require("akort_near_range");

        // 1) Hak yalniz gercek kacinmadan: kacinma olmadan isabet ikizlenmez.
        var r = IkzRules(d, false);
        Check("kacinma yokken ikiz yok", !r.TryTwin(0f, 1f));
        r.OnRealDodge(10f, false);
        Eq("kacinma tek hak verir", 1, r.Charges);
        Check("uzak isabet hakki tuketmez", !r.TryTwin(10.1f, near + 0.01f) && r.Charges == 1);
        Check("yakin isabet ikizlenir", r.TryTwin(10.2f, near - 0.1f));
        Check("hak bir kez tuketilir", !r.TryTwin(10.3f, 0.5f));

        // 2) Pencere: suresi gecince hak duser.
        r = IkzRules(d, false);
        r.OnRealDodge(0f, false);
        Check("pencere sonunda hak yok", !r.TryTwin(win + 0.01f, 0.5f));
        Check("Tick pencereyi kapatir", r.Tick(win + 0.02f) && r.Charges == 0);

        // 3) Son an kacinmasi bilgisi ve pay hesabi.
        r = IkzRules(d, false);
        r.OnRealDodge(0f, true);
        Check("son an bilgisi tasinir", r.LastMoment);
        float b = d.Require("akort_bonus"), lm = d.Require("akort_lastmoment_mult"), acc = d.Require("oath_cadence_accent_bonus");
        NearEq("taban pay", b, IkizKiymikKitRules.TwinShare(b, false, lm, false, acc));
        NearEq("son an payi", b * lm, IkizKiymikKitRules.TwinShare(b, true, lm, false, acc));
        NearEq("Cift Nota vurgu payi", b + acc, IkizKiymikKitRules.TwinShare(b, false, lm, true, acc));

        // 4) Uzun Adim (Dash Yemini): pencere ve yakinlik carpani gercek fark yaratir.
        float wm = d.Require("oath_dash_window_mult"), rm = d.Require("oath_dash_range_mult");
        var plain = IkzRules(d, false);
        var oath = IkzRules(d, false);
        plain.OnRealDodge(0f, false);
        oath.OnRealDodge(0f, false, wm, rm);
        float farHit = near * (1f + rm) * 0.5f;      // yalniz genis sinirin icinde
        float lateHit = win * (1f + wm) * 0.5f;      // yalniz uzun pencerenin icinde
        Check("Uzun Adim: uzak isabet yeminsiz ikizlenmez", !plain.TryTwin(0.1f, farHit));
        Check("Uzun Adim: uzak isabet yeminle ikizlenir", oath.TryTwin(0.1f, farHit));
        plain = IkzRules(d, false); oath = IkzRules(d, false);
        plain.OnRealDodge(0f, false); oath.OnRealDodge(0f, false, wm, rm);
        Check("Uzun Adim: gec isabet yeminsiz ikizlenmez", !plain.TryTwin(lateHit, 0.5f));
        Check("Uzun Adim: gec isabet yeminle ikizlenir", oath.TryTwin(lateHit, 0.5f));

        // 5) Aclik: kacinma-isabet ciftleri esige ulasinca iki hak; mitik katman kapaliyken acilmaz.
        int pairs = (int)Math.Round(d.Require("mythic_pairs"));
        int charges = (int)Math.Round(d.Require("mythic_charges"));
        float gap = d.Require("mythic_gap");
        var m = IkzRules(d, true);
        float t = 0f;
        for (int i = 0; i < pairs; i++) { m.OnRealDodge(t, false); m.TryTwin(t + 0.2f, 0.5f); t += 1f; }
        Check("Aclik esikte acilir", m.MythicActive, "cift=" + m.Pairs);
        Eq("cift sayaci esikte durur", pairs, m.Pairs);
        m.OnRealDodge(t, false);
        Eq("Aclikta kacinma iki hak verir", charges, m.Charges);
        Check("Aclik: iki isabet ikizlenir", m.TryTwin(t + 0.1f, 0.5f) && m.TryTwin(t + 0.2f, 0.5f));
        Check("Aclik: ucuncu isabet ikizlenmez (ust sinir)", !m.TryTwin(t + 0.3f, 0.5f));
        Eq("ayni kacinmanin ikinci isabeti cift sayilmaz", pairs, m.Pairs);
        var noLayer = IkzRules(d, false);
        t = 0f;
        for (int i = 0; i < pairs; i++) { noLayer.OnRealDodge(t, false); noLayer.TryTwin(t + 0.2f, 0.5f); t += 1f; }
        Check("mitik katman kapaliyken Aclik acilmaz", !noLayer.MythicActive);
        noLayer.OnRealDodge(t, false);
        Eq("mitik katmansiz kacinma tek hak", 1, noLayer.Charges);

        // 6) Aclik kapanislari: hasar, isabetsiz Dash, uzun ara.
        Func<IkizKiymikKitRules> armed = () =>
        {
            var x = IkzRules(d, true);
            float tt = 0f;
            for (int i = 0; i < pairs; i++) { x.OnRealDodge(tt, false); x.TryTwin(tt + 0.2f, 0.5f); tt += 1f; }
            return x;
        };
        var h = armed();
        h.OnDamageTaken();
        Check("hasar Acligi kapatir", !h.MythicActive && h.Pairs == 0);
        var e = armed();
        e.OnRealDodge(pairs, false);
        e.OnRealDodge(pairs + 0.3f, false); // ilk Dash isabetsiz kaldi
        Check("isabetsiz Dash Acligi kapatir", !e.MythicActive);
        var w = armed();
        w.OnRealDodge(pairs, false);
        w.Tick(pairs + Math.Max(win, gap) + 0.5f); // pencere bos kapandi, ara asildi
        Check("bos kapanan pencere / uzun ara Acligi kapatir", !w.MythicActive && w.Charges == 0);
        var g = armed();
        float last = g.LastPairTime;
        g.Tick(last + gap + 0.01f);
        Check("ara asilinca cift sayaci sifir", g.Pairs == 0);

        // 7) Sifirlama (oda siniri / silah degisimi).
        var z = armed();
        z.OnRealDodge(10f, false);
        z.Reset();
        Check("Reset her seyi sifirlar", z.Charges == 0 && z.Pairs == 0 && !z.MythicActive && !z.HasCharge(10.1f));

        // 8) Tanim sayilari metinle tutarli.
        Check("Akort metni pencere", d.akortDescription.Contains(IkzTr(win) + " sn"));
        Check("Akort metni yakinlik", d.akortDescription.Contains(IkzTr(near) + " m"));
        Check("Akort metni pay", d.akortDescription.Contains("%" + IkzTr(b * 100f)));
        Check("Akort metni son an carpani", d.akortDescription.Contains("×" + IkzTr(lm)));
        Check("Ses metni gecikme ve pay", d.sesDescription.Contains(IkzTr(d.Require("ses_follow_delay")) + " sn")
            && d.sesDescription.Contains("%" + IkzTr(d.Require("ses_follow") * 100f)));
        Check("Yetenek metni", d.abilityDescription.Contains(IkzTr(d.Require("ability_range")) + " m")
            && d.abilityDescription.Contains(IkzTr(d.Require("ability_behind")) + " m")
            && d.abilityDescription.Contains("%" + IkzTr(d.Require("ability_damage") * 100f))
            && d.abilityDescription.Contains(IkzTr(d.Require("ability_second_delay")) + " sn"));
        Check("S13/S19: gecis suresi kisa ve metinde (dokunulmazlik yalniz gecis)", d.Require("ability_travel_time") > 0f
            && d.Require("ability_travel_time") <= 0.2f && d.abilityDescription.Contains(IkzTr(d.Require("ability_travel_time")) + " sn")
            && d.abilityDescription.Contains("dokunulmaz"));
        Check("Aclik metni", d.mythicDescription.Contains(IkzTr(gap) + " sn") && d.mythicDescription.Contains(pairs + " kaçınma"));
        Check("Uzun Adim metni", d.oaths[0].description.Contains(IkzTr(wm) + " kat") && d.oaths[0].description.Contains(IkzTr(rm) + " kat")
            && d.oaths[0].description.Contains(IkzTr(win * wm) + " sn"));
        Check("Cift Nota metni", d.oaths[1].description.Contains(IkzTr(acc * 100f) + " puan")
            && d.oaths[1].description.Contains("%" + IkzTr((b + acc) * 100f)));
        Check("Taskin Kiymik metni", d.oaths[2].description.Contains("T" + IkzTr(d.Require("oath_overdrive_tier")))
            && d.oaths[2].description.Contains(IkzTr(d.Require("oath_overdrive_radius")) + " m")
            && d.oaths[2].description.Contains("%" + IkzTr(d.Require("oath_overdrive_share") * 100f)));
        Eq("Yemin eksenleri tablodaki uc eksen", "dash,cadence,overdrive", string.Join(",", d.oaths.Select(o => o.axisId)));
        Check("bekleme mevcut kit butcesinde (12-14 sn)", d.abilityCooldown >= 12f && d.abilityCooldown <= 14f);
        Check("danisman taslagi degil", !d.advisorDraft);
    }
}
