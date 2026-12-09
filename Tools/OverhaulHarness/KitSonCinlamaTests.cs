using System;
using System.Collections.Generic;
using System.Linq;

// K20 Son Cinlama kitinin saf kural testleri: SonCinlamaKitRules isaret/karsilik gecisleri, kok ayrimi, ust sinirlar,
// zincir kirilmasi, sifirlanma, Yemin farki ve tanim sayilarinin metinle tutarliligi.
public static partial class Program
{
    private static SonCinlamaKitRules SncRules(WeaponKitDef d, bool mythic)
    {
        return new SonCinlamaKitRules
        {
            markCap = (int)Math.Round(d.Require("akort_mark_cap")), mythicGap = d.Require("mythic_gap"),
            mythicChain = (int)Math.Round(d.Require("mythic_chain")), chainCap = (int)Math.Round(d.Require("mythic_chain_cap")),
            mythicLayer = mythic
        };
    }

    private static void KitSonCinlamaTests()
    {
        WeaponKitDef d = WeaponKitCatalog.Get(WeaponKitCatalog.SonCinlama);
        Check("tanim var", d != null);
        if (d == null) return;
        float win = d.Require("akort_window");

        // 1) Isaret ve karsilik: yalniz isaretli dusmana, farkli kokten, pencere icinde, bir kez.
        var r = SncRules(d, false);
        Check("isaretsiz dusmanda karsilik yok", !r.TryCounter(7, 100, 0f));
        r.MarkEnemy(7, 50, 0f, win, 1);
        Check("isaret var", r.IsMarked(7, 0.1f));
        Check("baska dusmana isabet isareti tuketmez", !r.TryCounter(8, 100, 0.2f) && r.IsMarked(7, 0.2f));
        Check("isaretin kendi kokunden isabet karsilik degil", !r.TryCounter(7, 50, 0.3f) && r.IsMarked(7, 0.3f));
        Check("yeni kokten isabet karsiliktir", r.TryCounter(7, 101, 0.4f));
        Check("isaret tek karsilikta tukenir", !r.IsMarked(7, 0.45f) && !r.TryCounter(7, 102, 0.5f));
        Eq("zincir bir", 1, r.Chain);

        // 2) Pencere: suresi dolan isaret karsilik vermez; Tick temizler.
        r = SncRules(d, false);
        r.MarkEnemy(3, 1, 0f, win, 1);
        Check("sure dolunca karsilik yok", !r.TryCounter(3, 2, win + 0.01f));
        r.MarkEnemy(4, 1, 0f, win, 1);
        Check("Tick sureli isareti siler", r.Tick(win + 0.01f) && r.MarkCount == 0);

        // 3) Isaret ust siniri: en eski duser.
        int cap = (int)Math.Round(d.Require("akort_mark_cap"));
        r = SncRules(d, false);
        for (int i = 1; i <= cap + 3; i++) r.MarkEnemy(i, i, i * 0.01f, win, 1);
        Eq("isaret sayisi ust sinirda", cap, r.MarkCount);
        Check("en eski isaret dustu", !r.IsMarked(1, 0.1f) && r.IsMarked(cap + 3, 0.1f));

        // 4) Taskin Cinlama (Overdrive): bir isaret iki karsilik; ayni kokten ikinci isabet yine sayilmaz.
        int odHits = (int)Math.Round(d.Require("oath_overdrive_hits"));
        r = SncRules(d, false);
        r.MarkEnemy(9, 1, 0f, win, odHits);
        int got = 0;
        for (int i = 0; i < odHits + 2; i++) if (r.TryCounter(9, 10 + i, 0.1f * (i + 1))) got++;
        Eq("Taskin Cinlama: isaret basina karsilik", odHits, got);
        var single = SncRules(d, false);
        single.MarkEnemy(9, 1, 0f, win, 1);
        int got1 = 0;
        for (int i = 0; i < 3; i++) if (single.TryCounter(9, 10 + i, 0.1f * (i + 1))) got1++;
        Check("yeminsiz isaret tek karsilik (Yemin farki)", got1 == 1 && odHits > 1);

        // 5) Sessizlik (Parry Yemini): uzun cinlama gec karsiligi kabul eder.
        float pm = d.Require("oath_parry_window_mult");
        var a = SncRules(d, false); var b = SncRules(d, false);
        a.MarkEnemy(5, 1, 0f, win, 1); b.MarkEnemy(5, 1, 0f, win * pm, 1);
        float late = win * (1f + pm) * 0.5f;
        Check("Sessizlik: gec karsilik yeminsiz yok, yeminle var", !a.TryCounter(5, 2, late) && b.TryCounter(5, 2, late));

        // 6) Aclik: art arda karsiliklar esikte acar; kirilma ve ara kapatir; mitik katmansiz acilmaz; zincir ust siniri.
        int need = (int)Math.Round(d.Require("mythic_chain"));
        float gap = d.Require("mythic_gap");
        int chainCap = (int)Math.Round(d.Require("mythic_chain_cap"));
        Func<bool, SonCinlamaKitRules> chain = layer =>
        {
            var x = SncRules(d, layer);
            for (int i = 0; i < need; i++) { x.MarkEnemy(1, 1000 + i, i, win, 1); x.TryCounter(1, 2000 + i, i + 0.2f); }
            return x;
        };
        var m = chain(true);
        Check("Aclik esikte acilir", m.MythicActive, "zincir=" + m.Chain);
        Check("mitik katmansiz Aclik yok", !chain(false).MythicActive);
        m.BreakChain();
        Check("hata / hasar Acligi kapatir", !m.MythicActive && m.Chain == 0);
        var gp = chain(true);
        gp.Tick(gp.LastCounterTime + gap + 0.01f);
        Check("ara asilinca Aclik kapanir", !gp.MythicActive && gp.Chain == 0);
        var big = SncRules(d, true);
        for (int i = 0; i < chainCap + 5; i++) { big.MarkEnemy(1, 5000 + i, i * 0.5f, win, 1); big.TryCounter(1, 6000 + i, i * 0.5f + 0.1f); }
        Eq("zincir ust sinirda durur", chainCap, big.Chain);
        var gapped = SncRules(d, true);
        gapped.MarkEnemy(1, 1, 0f, win, 1); gapped.TryCounter(1, 2, 0.1f);
        gapped.MarkEnemy(1, 3, gap + 1f, win, 1); gapped.TryCounter(1, 4, gap + 1.1f);
        Eq("araliklı karsiliklar zinciri buyutmez", 1, gapped.Chain);

        // 7) Sifirlama.
        var z = chain(true);
        z.MarkEnemy(2, 1, 10f, win, 1);
        z.Reset();
        Check("Reset her seyi sifirlar", z.MarkCount == 0 && z.Chain == 0 && !z.MythicActive);

        // 8) Tanim sayilari metinle tutarli; katana genis alan silahi degil (Tek Cizgi dar).
        Check("Akort metni", d.akortDescription.Contains(IkzTr(win) + " sn") && d.akortDescription.Contains("%" + IkzTr(d.Require("akort_bonus") * 100f)));
        Check("Ses metni", d.sesDescription.Contains(IkzTr(d.Require("ses_delay")) + " sn") && d.sesDescription.Contains("%" + IkzTr(d.Require("ses_echo") * 100f)));
        Check("Yetenek metni", d.abilityDescription.Contains(IkzTr(d.Require("ability_windup")) + " sn")
            && d.abilityDescription.Contains(IkzTr(d.Require("ability_length")) + " m")
            && d.abilityDescription.Contains((int)Math.Round(d.Require("ability_max_targets")) + " düşman")
            && d.abilityDescription.Contains("%" + IkzTr(d.Require("ability_damage") * 100f))
            && d.abilityDescription.Contains("×" + IkzTr(d.Require("ability_marked_mult"))));
        Check("Aclik metni", d.mythicDescription.Contains(IkzTr(gap) + " sn") && d.mythicDescription.Contains(need + " karşılık")
            && d.mythicDescription.Contains(IkzTr(d.Require("mythic_bonus") * 100f) + " puan")
            && d.mythicDescription.Contains("%" + IkzTr((d.Require("akort_bonus") + d.Require("mythic_bonus")) * 100f)));
        Check("Sessizlik metni", d.oaths[0].description.Contains(IkzTr(pm) + " kat") && d.oaths[0].description.Contains(IkzTr(win * pm) + " sn")
            && d.oaths[0].description.Contains("%" + IkzTr(d.Require("oath_parry_stability") * 100f)));
        Check("Son Nota metni", d.oaths[1].description.Contains(IkzTr(d.Require("oath_cadence_window")) + " sn"));
        Check("Taskin Cinlama metni", d.oaths[2].description.Contains("T" + IkzTr(d.Require("oath_overdrive_tier"))) && odHits == 2
            && d.oaths[2].description.Contains("iki karşılık"));
        Check("Tek Cizgi dar (yari genislik <= 0,5 m, hedef <= 2)", d.Require("ability_half_width") <= 0.5f && d.Require("ability_max_targets") <= 2f);
        Eq("Yemin eksenleri tablodaki uc eksen", "parry,cadence,overdrive", string.Join(",", d.oaths.Select(o => o.axisId)));
        Check("bekleme mevcut kit butcesinde (12-14 sn)", d.abilityCooldown >= 12f && d.abilityCooldown <= 14f);
    }
}
