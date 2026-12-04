using System;
using UnityEngine;

// Hat 3F: boss senaryolarinin saf kurallari (Docs/design/yazi-masasi-2.md bolum 4).
public static partial class Program
{
    // ── Asama 1: Pencere, dal karari, run kaydi, saniye ani cumlesi, arena degisimi ──
    private static void BossPencere()
    {
        var w = new ParentWindowState();
        Check("kural kapaliyken hasar aynen gecer", Near(w.Gate(40f, false), 40f));
        w.BeginChain();
        Check("zincirde can dusmez (hafif)", Near(w.Gate(40f, false), 0f));
        Check("zincirde can dusmez (agir)", Near(w.Gate(400f, true), 0f));
        Check("zincirde kilitli", w.Locked && !w.Open && w.IgnoredHits == 2);
        w.OpenWindow(10f, 300f);
        Check("aciklik 3,5 sn", Near(w.WindowEnd - w.WindowStart, 3.5f) && w.Open);
        Check("aciklikta hafif vurus can dusurmez", Near(w.Gate(50f, false), 0f));
        Check("aciklikta kucuk agir darbe 1/3'e cikar (3 darbe)", Near(w.Gate(10f, true), 100f));
        Check("aciklikta buyuk agir darbe 1/2'ye iner (2 darbe)", Near(w.Gate(1000f, true), 150f));
        Check("aciklikta ortada kalan agir darbe aynen", Near(w.Gate(120f, true), 120f));
        Check("agir darbe sayaci", w.HeavyHits == 3);
        // Hangi silah olursa olsun 2-3 agir darbe: en kucuk ve en buyuk darbe dizisi.
        for (int k = 0; k < 2; k++)
        {
            float hit = k == 0 ? 1f : 99999f;
            var s = new ParentWindowState();
            s.BeginChain();
            s.OpenWindow(0f, 333f);
            float hp = 333f;
            int n = 0;
            while (hp > 0.001f && n < 10) { hp -= s.Gate(hit, true); n++; }
            Check("aciklik cani " + (k == 0 ? "en kucuk" : "en buyuk") + " agir darbeyle 2-3 vurusta biter", n >= 2 && n <= 3, "n=" + n);
        }
        Check("sure dolmadan kapanmaz", !w.Tick(13.4f) && w.Open);
        Check("sure dolunca Given", w.Tick(13.5f) && w.Outcome == ParentWindowOutcome.Given && !w.Open);
        Check("kapandiktan sonra tekrar tetiklenmez", !w.Tick(20f));
        Check("kapandiktan sonra can kilitli", Near(w.Gate(500f, true), 0f));
        var t = new ParentWindowState();
        t.BeginChain();
        Check("zincirde olum Taken sayilmaz", !t.NoteKilled());
        t.OpenWindow(0f, 100f);
        Check("aciklikta olum Taken", t.NoteKilled() && t.Outcome == ParentWindowOutcome.Taken);
        Check("Taken'dan sonra sure dolsa da Given olmaz", !t.Tick(99f) && t.Outcome == ParentWindowOutcome.Taken);

        // Agir darbe esigi yarikla ayni.
        Check("agir: denge kirildi", ParentWindowState.IsHeavy(false, true, 0f, 100f, 0.3f));
        Check("agir: gard kirildi", ParentWindowState.IsHeavy(true, false, 0f, 100f, 0.3f));
        Check("agir: baski esik payinda", ParentWindowState.IsHeavy(false, false, 30.5f, 100f, 0.3f));
        Check("hafif: baski esigin altinda", !ParentWindowState.IsHeavy(false, false, 29f, 100f, 0.3f));
        Check("hafif: dengesiz (0) hedef", !ParentWindowState.IsHeavy(false, false, 50f, 0f, 0.3f));
    }

    private static void BossDalKarari()
    {
        Check("ilk ebeveyn aciklikta olduruldu: menusuz oldur",
            ParentBranchRules.After(true, ParentWindowOutcome.Taken) == ParentBranchAction.KillSilently);
        Check("ilk ebeveyn aciklik gecti: mevcut secim",
            ParentBranchRules.After(true, ParentWindowOutcome.Given) == ParentBranchAction.OfferChoice);
        Check("obur ebeveyn aciklikta olduruldu: dal degismez",
            ParentBranchRules.After(false, ParentWindowOutcome.Taken) == ParentBranchAction.None);
        Check("obur ebeveyn aciklik gecti: dal degismez",
            ParentBranchRules.After(false, ParentWindowOutcome.Given) == ParentBranchAction.None);
        Check("sonuc yok: islem yok", ParentBranchRules.After(true, ParentWindowOutcome.None) == ParentBranchAction.None);

        var r = new ParentRunRecord();
        r.Set(true, ParentWindowOutcome.Taken);
        r.Set(false, ParentWindowOutcome.Given);
        r.hidBehindPeople = 2;
        r.namedMoments = 1;
        Check("run kaydi iki ebeveyni ayri tutar", r.Get(true) == ParentWindowOutcome.Taken && r.Get(false) == ParentWindowOutcome.Given);
        Check("run kaydi enum degerleri sabit (kayit/3C okur)", (int)ParentWindowOutcome.Taken == 1 && (int)ParentWindowOutcome.Given == 2);
        r.Clear();
        Check("yeni run kaydi temizler", r.firstParent == ParentWindowOutcome.None && r.otherParent == ParentWindowOutcome.None
            && r.hidBehindPeople == -1 && r.namedMoments == 0);
    }

    private static void BossSaniyeAni()
    {
        string line = "Seni kimsenin silahi olma diye kacirdim.";
        Check("ad yokken cumle aynen", SecondMomentRules.Compose(line, null, true) == line);
        Check("ad varken ilk kez sona eklenir", SecondMomentRules.Compose(line, "Arin", true) == line + " Arin.");
        Check("ilk kez degilse ad soylenmez", SecondMomentRules.Compose(line, "Arin", false) == line);
        Check("isaretli cumle: ad yerine oturur", SecondMomentRules.Compose("{ad}, halkim icin.", "Arin", true) == "Arin, halkim icin.");
        Check("isaretli cumle, ad yok: isaret ve virgul duser",
            SecondMomentRules.Compose("Halkim icin, {ad}", null, true) == "Halkim icin", SecondMomentRules.Compose("Halkim icin, {ad}", null, true));
        Check("bos cumle bos kalir", SecondMomentRules.Compose("", "Arin", true) == "");
        Check("ebeveyn saniye ani 2-5 sn", SecondMomentRules.ParentHoldSeconds >= 2f && SecondMomentRules.ParentHoldSeconds <= 5f);

        Check("arena degisimi: bos hedef istenmez", !ArenaShiftRules.Wants("boss_saray_avlusu", ""));
        Check("arena degisimi: ayni arena istenmez", !ArenaShiftRules.Wants("boss_saray_avlusu", "boss_saray_avlusu"));
        Check("arena degisimi: yeni arena", ArenaShiftRules.Wants("boss_saray_avlusu", "boss_kacis_koridoru"));
        Check("arena degisimi: dilimden de", ArenaShiftRules.Wants(null, "boss_dogum_odasi"));
    }
}
