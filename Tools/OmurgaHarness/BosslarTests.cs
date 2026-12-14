using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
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
    private static void BossEbeveyn()
    {
        var forms = HeroineFormChain.Default();
        var issues = HeroineFormChain.Validate(forms);
        Check("Dokuz Ay: sekiz form gecerli", issues.Count == 0, string.Join(", ", issues));
        Check("Dokuz Ay: bekleme 1,4 -> 0,6 ve azalir", Near(HeroineFormChain.IntervalFor(1), 1.4f) && Near(HeroineFormChain.IntervalFor(8), 0.6f)
            && HeroineFormChain.IntervalFor(4) < HeroineFormChain.IntervalFor(3));
        Check("Dokuz Ay: 8. ay dort atlayis", forms[7].strikes == 4 && forms[7].move == "leap");
        Check("Dokuz Ay: 7. ay iki ayri capadan yanki", forms[6].hasEcho && forms[6].echoAnchor != forms[6].anchor && Near(forms[6].echoDelay, 0.3f));
        Check("Dokuz Ay: her capa en az bir kez", Enum.GetValues(typeof(HeroineAnchor)).Cast<HeroineAnchor>()
            .All(a => forms.Any(f => f.anchor == a) || a == HeroineFormChain.WindowAnchor));
        string b = HeroineFormChain.Broken(forms[3].line, 1);
        Check("Dokuz Ay: tekrarda cumle kirilir", b == "Dördüncü ay... dördüncü ay kıpırdadın.", b);
        Check("Dokuz Ay: ikinci tekrar daha kirik", HeroineFormChain.Broken(forms[3].line, 2).Length > b.Length);
        Check("Dokuz Ay: Turkce I", HeroineFormChain.Broken(forms[0].line, 1).StartsWith("İlk ay... ilk ay"), HeroineFormChain.Broken(forms[0].line, 1));
        var st = new NineMonthsState();
        st.Finish(false); st.Finish(true); st.Finish(true);
        Check("Dokuz Ay: vurulunca ay tekrarlanir", st.Month == 2 && st.Repeats == 2 && st.TotalRepeats == 2);
        for (int i = 0; i < 7; i++) st.Finish(false);
        Check("Dokuz Ay: sekiz temiz formdan sonra aciklik", st.AtWindow && st.Month == 9);
        st.Finish(true);
        Check("Dokuz Ay: aciklikta sayac durur", st.Month == 9);

        var arena = new Rect(-14f, -7f, 28f, 14f);
        bool shrinks = true, minOk = true, bandsOnFloor = true;
        foreach (float px in new[] { -3f, 3f })
        {
            float area = arena.width * arena.height;
            for (int k = 0; k < BurdenRules.Burdens; k++)
            {
                Rect before = BurdenRules.FloorAfter(arena, k, px), after = BurdenRules.FloorAfter(arena, k + 1, px);
                Rect band = BurdenRules.Band(arena, k, px);
                float a2 = after.width * after.height;
                if (a2 >= area - 0.01f) shrinks = false;
                area = a2;
                if (after.width < BurdenRules.MinFloorWidth || after.height < BurdenRules.MinFloorHeight) minOk = false;
                if (band.Overlaps(after) && Rect.MinMaxRect(Math.Max(band.xMin, after.xMin), Math.Max(band.yMin, after.yMin), Math.Min(band.xMax, after.xMax), Math.Min(band.yMax, after.yMax)).width > 0.01f
                    && Rect.MinMaxRect(Math.Max(band.xMin, after.xMin), Math.Max(band.yMin, after.yMin), Math.Min(band.xMax, after.xMax), Math.Min(band.yMax, after.yMax)).height > 0.01f)
                    bandsOnFloor = false;
            }
            Rect last = BurdenRules.FloorAfter(arena, 5, px);
            Check("Bes Yuk: son zemin oyuncunun yarisinda (" + px + ")", px < 0 ? last.center.x < arena.center.x : last.center.x > arena.center.x, last.ToString());
        }
        Check("Bes Yuk: her yukte oda kuculur", shrinks);
        Check("Bes Yuk: en kucuk zemin rahat kacilacak boyda", minOk, BurdenRules.FloorAfter(arena, 5, 3f).ToString());
        Check("Bes Yuk: serit kalan zemine tasmaz", bandsOnFloor);
        Check("Bes Yuk: bes cumle, bes hamle", BurdenRules.Lines.Length == 5 && BurdenRules.Moves.Length == 5);
        Rect fl = BurdenRules.FloorAfter(arena, 1, 0f);
        Vector2 pushed = BurdenRules.PushOut(new Vector2(-13f, 0f), BurdenRules.Band(arena, 0, 0f), fl);
        Check("Bes Yuk: seritteki oyuncu zemine itilir", fl.Contains(pushed) && !BurdenRules.Band(arena, 0, 0f).Contains(pushed), pushed.ToString());
        Rect son = BurdenRules.FloorAfter(arena, 5, 3f);
        Vector2 kept = BurdenRules.KeepOn(new Vector2(arena.xMax + 4f, arena.yMin - 2f), son);
        Check("Bes Yuk: zeminin disindaki oyuncu zemine alinir", son.Contains(kept) && BurdenRules.KeepOn(son.center, son) == son.center, kept.ToString());

        var people = new List<Vector2> { new Vector2(0f, 0f) };
        Check("donmus halk: arkasinda saklanir", FrozenPeopleRules.Hidden(new Vector2(-4f, 0f), new Vector2(3f, 0.2f), people));
        Check("donmus halk: yaninda saklanmaz", !FrozenPeopleRules.Hidden(new Vector2(-4f, 0f), new Vector2(3f, 2.5f), people));
        Check("donmus halk: heykelin onunde saklanmaz", !FrozenPeopleRules.Hidden(new Vector2(-4f, 0f), new Vector2(-1.5f, 0f), people));
        var hc = new HideCounter();
        hc.Tick(true, 0f); hc.Tick(false, 1f); hc.Tick(true, 1.2f); hc.Tick(false, 2f); hc.Tick(true, 3f);
        Check("donmus halk: kisa acikta kalis yeni saklanis sayilmaz", hc.Count == 2, hc.Count.ToString());
        Check("donmus halk: cumle sayaca gore", FrozenPeopleRules.MomentLine(0) == FrozenPeopleRules.LineUntouched && FrozenPeopleRules.MomentLine(2) == FrozenPeopleRules.LineShielded);

        BossEbeveynVeri();
    }

    // Veri: bosslar_uygula.py ciktisi. Form zinciri varligi koddaki Default ile ayni; silah seti dort ayri silaha baglanir;
    // iki ebeveynin uc fazi ve iki arena degisimi var (son faz durmus zaman).
    private static void BossEbeveynVeri()
    {
        string a = Path.Combine(Kok(), "Assets", "_Project");
        string chain = File.ReadAllText(Path.Combine(a, "Resources", "Bosses", "HeroineFormChain.asset")).Replace("\r\n", "\n");
        MatchCollection months = Regex.Matches(chain, @"\n  - month: (\d+)\n    move: (\w+)\n    anchor: (\d+)\n    strikes: (\d+)");
        List<HeroineForm> def = HeroineFormChain.Default();
        bool same = months.Count == def.Count;
        for (int i = 0; same && i < def.Count; i++)
        {
            GroupCollection g = months[i].Groups;
            same = g[1].Value == def[i].month.ToString() && g[2].Value == def[i].move
                   && g[3].Value == ((int)def[i].anchor).ToString() && g[4].Value == def[i].strikes.ToString();
        }
        Check("form zinciri verisi: varlik Default ile ayni (HeroineFormChain.asset)", same, months.Count + " form");

        string set = File.ReadAllText(Path.Combine(a, "Resources", "Bosses", "ParentWeapons.asset"));
        List<string> guids = Regex.Matches(set, @"guid: ([0-9a-f]{32}), type: 2").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
        var names = new HashSet<string>();
        foreach (string meta in Directory.GetFiles(Path.Combine(a, "ScriptableObjects", "Weapons"), "*.asset.meta", SearchOption.AllDirectories))
        {
            string mt = File.ReadAllText(meta);
            if (!guids.Any(g => mt.Contains("guid: " + g))) continue;
            Match w = Regex.Match(File.ReadAllText(meta.Substring(0, meta.Length - 5)), @"\n  weaponName: ([^\r\n]*)");
            if (w.Success) names.Add(w.Groups[1].Value.Trim());
        }
        Check("ebeveyn silahlari: dort surum, dort ayri ad", guids.Count == 4 && names.Count == 4, guids.Count + " / " + names.Count);

        foreach (string boss in new[] { "Boss_Heroine", "Boss_DemonKing" })
        {
            string t = File.ReadAllText(Path.Combine(a, "ScriptableObjects", "Bosses", boss + ".asset")).Replace("\r\n", "\n");
            int at = t.IndexOf("\n  v3Phases:", StringComparison.Ordinal);
            string ph = at < 0 ? "" : t.Substring(at);
            int phases = Regex.Matches(ph, @"\n  - name: ").Count;
            List<string> arenas = Regex.Matches(ph, @"\n    arena: (\w+)").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            bool exist = arenas.Count == 2 && arenas.All(n => File.Exists(Path.Combine(a, "Art", "Generated", "Environment", "astral_gothic", n + ".layout.json")));
            Check("ebeveyn verisi: " + boss + " uc faz, iki arena degisimi", phases == 3 && exist, phases + " faz, " + string.Join("/", arenas));
            Check("ebeveyn verisi: " + boss + " son faz durmus zaman", arenas.Count == 2 && arenas[1] == "boss_durmus_zaman");
        }
    }

    private static void BossRota()
    {
        var arena = new Rect(-10f, -6f, 20f, 12f);
        // Komutan: duruma gore emir; ayni emir art arda gelmez (Geri haric); yoldas yoksa "Yanindakini al!" yok.
        Check("Komutan: oyuncu yakinsa Geri", CommanderOrders.Choose(3f, 0f, null, 0, false) == CommanderOrder.Back);
        Check("Komutan: oyuncu kosuyorsa Kes", CommanderOrders.Choose(9f, 4f, null, 0, false) == CommanderOrder.Cut);
        Check("Komutan: oyuncu duruyorsa Kusat", CommanderOrders.Choose(9f, 0f, null, 0, false) == CommanderOrder.Surround);
        Check("Komutan: ayni emir art arda gelmez", CommanderOrders.Choose(9f, 0f, CommanderOrder.Surround, 1, false) == CommanderOrder.Cut);
        bool noCompanion = true, withCompanion = false;
        for (int i = 0; i < 9; i++)
        {
            if (CommanderOrders.Choose(9f, 0f, null, i, false) == CommanderOrder.TakeCompanion) noCompanion = false;
            if (CommanderOrders.Choose(9f, 0f, null, i, true) == CommanderOrder.TakeCompanion) withCompanion = true;
        }
        Check("Komutan: Yanindakini al yalniz yoldas varken", noCompanion && withCompanion);
        Vector2 player = new Vector2(2f, 0f), commander = new Vector2(8f, 0f);
        List<Vector2> sur = CommanderOrders.Points(CommanderOrder.Surround, player, Vector2.zero, commander, player, arena);
        bool ringOk = sur.Count == 3 && sur.All(p => Math.Abs(Vector2.Distance(p, player) - CommanderOrders.SurroundRadius) < 0.01f);
        Check("Komutan: Kusat uc nokta, oyuncunun cevresinde", ringOk);
        Check("Komutan: Kusat bir noktayla kacis yolunu tutar", sur.Any(p => p.x < player.x - 1f), string.Join(" ", sur));
        List<Vector2> cut = CommanderOrders.Points(CommanderOrder.Cut, player, new Vector2(0f, 3f), commander, player, arena);
        Check("Komutan: Kes oyuncunun gittigi yolun onune", cut.Count == 1 && cut[0].y > player.y + 2f, cut[0].ToString());
        List<Vector2> back = CommanderOrders.Points(CommanderOrder.Back, player, Vector2.zero, commander, player, arena);
        Check("Komutan: Geri Komutan'in onune", back.Count == 1 && back[0].x < commander.x && back[0].x > player.x, back[0].ToString());
        List<Vector2> edge = CommanderOrders.Points(CommanderOrder.Cut, new Vector2(9.5f, 5.5f), new Vector2(3f, 3f), commander, player, arena);
        Check("Komutan: emir noktasi arenada", edge.All(p => arena.Contains(p)), edge[0].ToString());
        Vector2 rear = CommanderOrders.RearPoint(arena, new Vector2(-8f, 0f));
        Check("Komutan: oyuncunun tersinde, arenanin gerisinde durur", rear.x > 6f && arena.Contains(rear), rear.ToString());
        Check("Komutan: emir uyarisi Parry'ye yetisilir, sasirma 1,5 sn", CommanderOrders.OrderWindup >= 0.9f && Near(CommanderOrders.ConfusedSeconds, 1.5f));
        Check("Komutan: faz 2 yari hizli ve kisa", CommanderOrders.Phase2WindupScale >= 1.4f && CommanderOrders.Phase2DamageScale > 1f);

        // Sovalye: cember; iceri/disari hamle havuzu; faz 2 daralma; tokezleme disari.
        Vector2 c = new Vector2(1f, -1f);
        bool kept = true;
        var rng = new System.Random(7);
        for (int i = 0; i < 300; i++)
        {
            var p = new Vector2((float)rng.NextDouble() * 20f - 10f, (float)rng.NextDouble() * 12f - 6f);
            Vector2 k = KnightCircleRules.Keep(p, c, KnightCircleRules.Radius1);
            if (Vector2.Distance(k, c) > KnightCircleRules.Radius1 - KnightCircleRules.BodyMargin + 0.001f) kept = false;
            if (KnightCircleRules.Inside(p, c, KnightCircleRules.Radius1 - KnightCircleRules.BodyMargin) && k != p) kept = false;
        }
        Check("Sovalye: govde cemberden cikmaz (icerideyse kipirdamaz)", kept);
        bool outsideRanged = true, insideMelee = true;
        for (int i = 0; i < 6; i++)
        {
            if (!KnightCircleRules.OutsideMoves.Contains(KnightCircleRules.Pick(false, i))) outsideRanged = false;
            if (!KnightCircleRules.InsideMoves.Contains(KnightCircleRules.Pick(true, i))) insideMelee = false;
        }
        Check("Sovalye: disarida mesafeli, iceride yakin", outsideRanged && insideMelee && KnightCircleRules.Pick(false, 0) != KnightCircleRules.Pick(false, 1));
        Check("Sovalye: faz 2 cember daralir", Near(KnightCircleRules.RadiusAt(0, 0f), KnightCircleRules.Radius1) && Near(KnightCircleRules.RadiusAt(1, 5f), KnightCircleRules.Radius2)
            && KnightCircleRules.RadiusAt(1, 0.5f) < KnightCircleRules.Radius1 && KnightCircleRules.RadiusAt(1, 0.5f) > KnightCircleRules.Radius2);
        Vector2 st = KnightCircleRules.StumblePoint(c + new Vector2(1f, 0f), c, KnightCircleRules.Radius2, c + new Vector2(5f, 0f));
        Check("Sovalye: tokezleme cemberin disina bir adim", !KnightCircleRules.Inside(st, c, KnightCircleRules.Radius2) && Near(Vector2.Distance(st, c), KnightCircleRules.Radius2 + KnightCircleRules.StumbleOut, 0.01f), st.ToString());
        Vector2 st0 = KnightCircleRules.StumblePoint(c, c, KnightCircleRules.Radius2, c + new Vector2(0f, 3f));
        Check("Sovalye: merkezdeyken oyuncuya dogru tokezler", st0.y > c.y + KnightCircleRules.Radius2, st0.ToString());
        KnightShrinkTowardLine();
    }

    // S24: saray avlusu olcusu (cesme engeli 2,1 x 2,1·sin35 + mermi 0,5; cember merkezi 0.5,2; giris 0,-6.5).
    private static bool SaraySegmentClear(Vector2 a, Vector2 b)
    {
        Vector2 f = new Vector2(0f, -0.574f);
        float rx = 2.1f + 0.5f, ry = 2.1f * 0.574f + 0.5f;
        for (int i = 0; i <= 64; i++)
        {
            Vector2 q = Vector2.Lerp(a, b, i / 64f) - f;
            if ((q.x * q.x) / (rx * rx) + (q.y * q.y) / (ry * ry) <= 1f) return false;
        }
        return true;
    }

    private static bool SarayDiskHasLine(Vector2 center, float keep, Vector2 player)
    {
        float[] scales = { 1f, 0.75f, 0.5f, 0.25f, 0f };
        foreach (float s in scales)
            for (int k = 0; k < 24; k++)
            {
                float a = k * Mathf.PI * 2f / 24f;
                Vector2 at = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * keep * s;
                if (SaraySegmentClear(at, player)) return true;
            }
        return false;
    }

    private static void KnightShrinkTowardLine()
    {
        Vector2 origin = new Vector2(0.5f, 2f), player = new Vector2(0f, -6.5f);
        float keep1 = KnightCircleRules.Radius1 - KnightCircleRules.BodyMargin, keep2 = KnightCircleRules.Radius2 - KnightCircleRules.BodyMargin;
        Func<Vector2, bool> has = c => SarayDiskHasLine(c, keep2, player);
        Check("Sovalye S24: faz 1 cemberinden giristeki oyuncuya hat var", SarayDiskHasLine(origin, keep1, player));
        Check("Sovalye S24: ayni merkezli faz 2 cemberinden hat yok (kok neden)", !has(origin));
        Vector2 dir = KnightCircleRules.PickShrinkDir(origin, player, 24, has);
        Vector2 c2 = KnightCircleRules.CenterAt(origin, dir, KnightCircleRules.Radius2);
        Check("Sovalye S24: daralan cember hat veren tarafa kayar", dir.sqrMagnitude > 0.5f && has(c2), dir + " " + c2);
        Check("Sovalye S24: kayan cember ilk cemberin icinde kalir",
            Vector2.Distance(c2, origin) + KnightCircleRules.Radius2 <= KnightCircleRules.Radius1 + 0.001f, c2.ToString());
        Check("Sovalye S24: daralma basinda merkez yerinde",
            KnightCircleRules.CenterAt(origin, dir, KnightCircleRules.Radius1) == origin);
        Vector2 open = new Vector2(6f, 2f);
        Check("Sovalye S24: hat zaten varsa ayni merkezde daralir",
            KnightCircleRules.PickShrinkDir(origin, open, 24, c => SarayDiskHasLine(c, keep2, open)) == Vector2.zero);
    }
}
