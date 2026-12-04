using System;
using System.Collections.Generic;
using System.Linq;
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
    // ── Asama 2: Saniye Bekcisi ──
    private static void BossBekci()
    {
        var r = new ClockRhythm(10f, ClockRhythm.MetronomePeriod, ClockRhythm.SteadyPattern);
        var ticks = new System.Collections.Generic.List<(float time, bool tock)>();
        r.TicksBetween(10f, 14f, ticks);
        Check("metronom: 4 sn'de 5 tik (0,8 sn)", ticks.Count == 5, "n=" + ticks.Count);
        Check("metronom: tik/tak sirayla", ticks.Count >= 2 && ticks[0].tock != ticks[1].tock);
        // Darbe tike oturur, uyari asla kisalmaz.
        for (int i = 0; i < 20; i++)
        {
            float now = 10f + i * 0.137f, fair = 0.5f + (i % 4) * 0.15f, lead = (i % 3) * 0.1f;
            float scale = r.WindupScale(now, fair, lead);
            float impact = now + fair * scale + lead;
            if (scale < 1f || Math.Abs(r.OffsetToHeardTick(impact)) > 0.001f)
            {
                Check("metronom: darbe tike oturur (ornek " + i + ")", false, "olcek " + scale + ", sapma " + r.OffsetToHeardTick(impact));
                return;
            }
        }
        Check("metronom: 20 ornekte darbe tike oturur, olcek >= 1", true);
        float worst = 0f;
        for (int i = 0; i < 50; i++)
        {
            float now = 10f + i * 0.091f, fair = 0.6f;
            worst = Math.Max(worst, r.WindupScale(now, fair) * fair - fair);
        }
        Check("metronom: uyari en cok bir vurus uzar", worst <= ClockRhythm.MetronomePeriod + 0.001f, worst.ToString("F3"));

        var c = new ClockRhythm(0f, ClockRhythm.CrackedPeriod, ClockRhythm.CrackedPattern);
        ticks.Clear();
        c.TicksBetween(-0.01f, ClockRhythm.CrackedPeriod * ClockRhythm.CrackedPattern.Length - 0.01f, ticks);
        int expected = 0;
        foreach (int k in ClockRhythm.CrackedPattern) expected += k;
        Check("catlak saat: atlanan tik yok, cift iki tik", ticks.Count == expected, ticks.Count + " / " + expected);
        bool landsOnSkipped = true, normalAvoidsSkipped = true;
        for (int i = 0; i < 30; i++)
        {
            float now = i * 0.23f, fair = 0.55f;
            float a = now + fair * c.WindupScale(now, fair, 0f, true);
            if (c.NearestBeatKind(a) != 0) landsOnSkipped = false;
            float b = now + fair * c.WindupScale(now, fair, 0f, false);
            if (Math.Abs(c.OffsetToHeardTick(b)) > 0.001f) normalAvoidsSkipped = false;
        }
        Check("catlak saat: gecikmeli vurus atlanan vurusa iner", landsOnSkipped);
        Check("catlak saat: olagan darbe duyulan tike iner (atlanana inmez)", normalAvoidsSkipped);
        Check("catlak saat: kalipta atlanan ve cift var", Array.IndexOf(ClockRhythm.CrackedPattern, 0) >= 0 && Array.IndexOf(ClockRhythm.CrackedPattern, 2) >= 0);

        // Donan alan: her oyuncu saati ve tohumda bosluk yetisilebilir, oyuncunun saatinde bosluk yok.
        bool reachable = true, noneAtPlayer = true, count = true, separate = true;
        for (int ph = 0; ph < 12; ph++)
            for (int seed = 0; seed < 40; seed++)
            {
                int[] g = FrozenFieldRules.GapHours(ph, seed);
                if (g.Length != FrozenFieldRules.Gaps) count = false;
                if (FrozenFieldRules.IsGap(ph, g) || FrozenFieldRules.IsGap(ph + 1, g) || FrozenFieldRules.IsGap(ph - 1, g)) noneAtPlayer = false;
                if (FrozenFieldRules.HoursToSafety(ph, g) > 1) reachable = false;
                for (int i = 0; i < g.Length; i++)
                    for (int j = i + 1; j < g.Length; j++)
                    {
                        int d = Math.Abs(g[i] - g[j]);
                        if (Math.Min(d, 12 - d) < 2) separate = false;
                    }
            }
        Check("donan alan: dort bosluk", count);
        Check("donan alan: donmadan once oyuncunun saati ve yanlari dolu", noneAtPlayer);
        Check("donan alan: yarim turdan sonra bosluk en cok bir saat uzakta", reachable);
        Check("donan alan: bosluklar ayri ayri okunur", separate);
        Check("donan alan: yarim tur 6 saat", FrozenFieldRules.Turned(0) == 6 && FrozenFieldRules.Turned(9) == 3);
        Check("donan alan: donma 1,2 sn", Math.Abs(FrozenFieldRules.FreezeSeconds - 1.2f) < 0.001f);
        Check("donan alan: halka oyuncunun iceresinde durur", FrozenFieldRules.FreezeRadius(7f) < 7f && FrozenFieldRules.FreezeRadius(1f) >= FrozenFieldRules.FreezeMinRadius);
        var bounds = new Rect(-15f, -9f, 30f, 18f);
        float worstStand = 99f;
        for (float x = -14f; x <= 14f; x += 1f)
            for (float y = -8f; y <= 8f; y += 1f)
            {
                Vector2 pl = new Vector2(x, y), at = FrozenFieldRules.StandPoint(Vector2.zero, pl, bounds);
                worstStand = Math.Min(worstStand, Vector2.Distance(pl, at) - FrozenFieldRules.FreezeRadius(Vector2.Distance(pl, at)));
            }
        Check("donan alan: Bekci her oyuncu konumunda halkayi oyuncunun iceresine kurar", worstStand >= 1.0f, worstStand.ToString("F2"));
        Check("donan alan: saat-aci donusumu", FrozenFieldRules.HourOf(FrozenFieldRules.HourAngle(7)) == 7 && FrozenFieldRules.HourOf(-30f) == 11);
    }
    // ── Asama 3: ebeveynler ──
}
