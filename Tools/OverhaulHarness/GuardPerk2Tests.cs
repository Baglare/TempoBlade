using System;
using System.Collections.Generic;

// Dalga 2 "Guard" uzmanlasmalari (Hayalet, Yarik, Duellocu, Ayna, Muhafiz, Arindirici; 30 perk) saf kural kontrolleri:
// kayit ve katalog, suret sayisi/omru/takas siniri, iz geometrisi ve cekim (boss alternatifi), yonsel aciklik / okuma /
// muhur / hukum / repertuvar, ayna havuzu kapasite / harcama / salvo, Siginak birikmezligi ve run basina kurtarma,
// arinma ritmi ve Beyaz Alev (boss alternatifi). Unity tarafi (davranislar, cizimler, kancalar) Play Mode'da dogrulanir.
public static partial class Program
{
    static void GuardPerk2Groups()
    {
        Group("G7 Guard dalga 2 kaydi ve katalog", G2Registry);
        Group("G8 Hayalet suret ve takas (D06-D10)", G2Ghost);
        Group("G9 Yarik iz geometrisi ve cekim (D22-D26)", G2Rift);
        Group("G10 Duellocu aciklik, okuma, muhur, hukum, repertuvar (P06-P10)", G2Duel);
        Group("G11 Ayna havuzu, prizma, salvo (P14-P18)", G2Mirror);
        Group("G12 Siginak ve son kale (H06-H10)", G2Sanctuary);
        Group("G13 Arinma ve Beyaz Alev (H14-H18)", G2Purifier);
    }

    /// <summary>Kural denemesi icin katalog "implemented" bayragini gecici kapatir (sonra geri yazar).</summary>
    private static void WithUnimplemented(string[] ids, Action body)
    {
        List<PerkDef> changed = new List<PerkDef>();
        try
        {
            foreach (string id in ids)
            {
                PerkDef d = PerkCatalog.Get(id);
                if (d != null && d.implemented) { d.implemented = false; changed.Add(d); }
            }
            body();
        }
        finally
        {
            foreach (PerkDef d in changed) d.implemented = true;
        }
    }

    // ───────────────────────── G7 ─────────────────────────
    private static void G2Registry()
    {
        Eq("dalga 2 Guard: 30 perk", 30, PerkRegistry.GuardSpecIds.Length);
        HashSet<string> keys = new HashSet<string>();
        foreach (string id in PerkRegistry.GuardSpecIds)
        {
            Check(id + ": PerkRegistry.Has", PerkRegistry.Has(id));
            PerkDef d = PerkCatalog.Get(id);
            Check(id + ": katalogda implemented", d != null && d.implemented);
            Check(id + ": Buyuk ya da Ustalik", d != null && (d.kind == PerkKind.Buyuk || d.kind == PerkKind.Ustalik));
            PerkEntry e = PerkRegistry.Find(id);
            Check(id + ": davranis anahtari", e != null && !string.IsNullOrEmpty(e.behaviour));
            if (e != null) keys.Add(e.behaviour);
        }
        Eq("30 ayri davranis anahtari", 30, keys.Count);
        string[] specs = { SkillTreeIds.DashHayalet, SkillTreeIds.DashYarik, SkillTreeIds.ParryDuellocu, SkillTreeIds.ParryAyna, SkillTreeIds.HumanMuhafiz, SkillTreeIds.HumanArindirici };
        int big = 0;
        foreach (string spec in specs)
            foreach (PerkDef p in PerkCatalog.ForSpec(spec))
                if (p.kind == PerkKind.Buyuk || p.kind == PerkKind.Ustalik)
                {
                    big++;
                    Check(p.id + ": dalga 2 listesinde", Array.IndexOf(PerkRegistry.GuardSpecIds, p.id) >= 0);
                }
        Eq("alti uzmanlasmanin Buyuk+Ustalik'i = 30", 30, big);
        List<string> human = PerkRegistry.FilterActivatable(new List<string> { "H06", "H14", "D06", "P14" }, SkillFormKind.Human);
        Check("Insan formunda H06/H14 ve taban agac perk'leri etkin", human.Contains("H06") && human.Contains("H14") && human.Contains("D06") && human.Contains("P14"));
        List<string> demon = PerkRegistry.FilterActivatable(new List<string> { "H06", "P06" }, SkillFormKind.Demon);
        Check("Iblis formunda Muhafiz pasif, Duellocu (Parry agaci) etkin", !demon.Contains("H06") && demon.Contains("P06"));
    }

    // ───────────────────────── G8 ─────────────────────────
    private static void G2Ghost()
    {
        DecoyBook b = new DecoyBook { capacity = 1, lifetime = PerkRegistry.D06Lifetime, spawnCooldown = PerkRegistry.D06SpawnCooldown };
        int id, ev;
        Check("gercek tehditle suret", b.TrySpawn(11, 0f, 0f, 0f, out id, out ev) && ev == 0 && b.Count == 1);
        Check("tehditsiz suret yok", !b.TrySpawn(0, 0f, 0f, 5f, out id, out ev));
        Check("uretim araliginda ikinci suret yok", !b.TrySpawn(12, 1f, 0f, 1f, out id, out ev));
        Check("ayni tehdit ikinci suret vermez", !b.TrySpawn(11, 1f, 0f, 2f, out id, out ev));
        Check("kapasite 1: yenisi eskisini siler", b.TrySpawn(13, 2f, 0f, 2f, out id, out ev) && ev != 0 && b.Count == 1);
        List<DecoyBook.Decoy> exp = new List<DecoyBook.Decoy>();
        b.Expire(2f + PerkRegistry.D06Lifetime - 0.01f, exp);
        Check("omur dolmadan silinmez", exp.Count == 0 && b.Count == 1);
        b.Expire(2f + PerkRegistry.D06Lifetime, exp);
        Check("omur dolunca silinir ve konumu doner", exp.Count == 1 && b.Count == 0 && Math.Abs(exp[0].x - 2f) < 1e-4f);

        DecoyBook dance = new DecoyBook { capacity = PerkRegistry.D10Capacity, lifetime = PerkRegistry.D10Lifetime, spawnCooldown = PerkRegistry.D06SpawnCooldown };
        for (int i = 0; i < 4; i++) dance.TrySpawn(100 + i, i * 2f, 0f, i * 2f, out id, out ev);
        Eq("D10: en cok uc suret", 3, dance.Count);
        DecoyBook.Decoy d;
        Check("en yeni uygun suret", dance.TryNewest(0f, 0f, 20f, 7f, out d) && Math.Abs(d.x - 6f) < 1e-4f);
        Check("menzil disindaki suret takas hedefi olmaz", !dance.TryNewest(-50f, 0f, PerkRegistry.D08MaxRange, 7f, out d));
        Check("en yakin suret (dusman hedefi)", dance.TryNearest(2.2f, 0f, 3f, 6f, out d) && Math.Abs(d.x - 2f) < 1e-4f);

        SwapGate g = new SwapGate { window = PerkRegistry.D08Window, minInterval = PerkRegistry.D08MinInterval, maxPerWindow = 1, rollingWindow = PerkRegistry.D08MinInterval };
        Check("kurulmadan takas yok", !g.CanSwap(0f));
        g.Arm(0f);
        Check("pencere icinde takas", g.CanSwap(0.5f));
        Check("pencere disinda takas yok", !g.CanSwap(PerkRegistry.D08Window + 0.01f));
        g.OnSwap(0.5f);
        g.Arm(0.6f);
        Check("takas araligi: hemen ikinci takas yok", !g.CanSwap(0.7f));
        SwapGate g10 = new SwapGate { window = PerkRegistry.D08Window, minInterval = PerkRegistry.D10SwapInterval, maxPerWindow = PerkRegistry.D10SwapsPerWindow, rollingWindow = PerkRegistry.D10SwapWindow };
        float t = 0f; int swaps = 0;
        for (int i = 0; i < 10; i++) { g10.Arm(t); if (g10.CanSwap(t)) { g10.OnSwap(t); swaps++; } t += 1.05f; }
        Check("D10: kayan 6 sn'de en cok 2 takas (sinirsiz takas yok)", swaps <= 4 && swaps >= 2, swaps.ToString());
        g10.Reset();
        g10.Arm(0f); g10.OnSwap(0f); g10.Arm(1.1f); g10.OnSwap(1.1f); g10.Arm(2.2f);
        Check("D10: ucuncu takas pencere dolunca reddedilir", !g10.CanSwap(2.2f));

        Check("takas niyeti: girdi yok", DecoyRules.InputAllowsSwap(0f, 0f, 1f, 0f));
        Check("takas niyeti: surete dogru", DecoyRules.InputAllowsSwap(1f, 0.3f, 1f, 0f));
        Check("takas niyeti: ters yone basili normal Dash", !DecoyRules.InputAllowsSwap(-1f, 0f, 1f, 0f));
        Check("boss sureti hedeflemez", !DecoyRules.Eligible(ThreatQuality.Boss, 0f, 1f, 1f, 5f, 3f, 1.5f));
        Check("mini boss sureti hedeflemez", !DecoyRules.Eligible(ThreatQuality.MiniBoss, 0f, 1f, 1f, 5f, 3f, 1.5f));
        Check("normal dusman erisimdeki sureti hedefler", DecoyRules.Eligible(ThreatQuality.Normal, 0.9f, 0.5f, 1f, 2f, 3f, 1.5f));
        Check("elit zar tutmazsa hedeflemez", !DecoyRules.Eligible(ThreatQuality.Elite, 0.9f, 0.5f, 1f, 2f, 3f, 1.5f));
        Check("erisim disindaki suret hedeflenmez", !DecoyRules.Eligible(ThreatQuality.Normal, 0f, 0.5f, 4f, 2f, 3f, 1.5f));
        Check("oyuncudan cok uzak suret hedeflenmez", !DecoyRules.Eligible(ThreatQuality.Normal, 0f, 0.5f, 2.9f, 1f, 3f, 1.5f));
    }

    // ───────────────────────── G9 ─────────────────────────
    private static void G2Rift()
    {
        float ix, iy;
        Check("kesisen parcalar", TrailGeometry.SegmentIntersect(-1f, 0f, 1f, 0f, 0f, -1f, 0f, 1f, out ix, out iy) && Math.Abs(ix) < 1e-4f && Math.Abs(iy) < 1e-4f);
        Check("paralel parcalar kesismez", !TrailGeometry.SegmentIntersect(0f, 0f, 2f, 0f, 0f, 1f, 2f, 1f, out ix, out iy));
        Check("uzanti kesisimi sayilmaz", !TrailGeometry.SegmentIntersect(0f, 0f, 1f, 0f, 2f, -1f, 2f, 1f, out ix, out iy));
        NearEq("parcaya uzaklik (ortadan)", 1f, TrailGeometry.DistanceToSegment(0f, 1f, -1f, 0f, 1f, 0f));
        NearEq("parcaya uzaklik (uctan)", 1f, TrailGeometry.DistanceToSegment(2f, 0f, -1f, 0f, 1f, 0f));
        Check("ucgen icinde", TrailGeometry.PointInTriangle(0.2f, 0.2f, 0f, 0f, 2f, 0f, 0f, 2f));
        Check("ucgen disinda", !TrailGeometry.PointInTriangle(2f, 2f, 0f, 0f, 2f, 0f, 0f, 2f));

        Eq("hafif: tam cekim", PullClass.Full, TrailGeometry.ClassOf(ThreatQuality.Normal));
        Eq("elit: azaltilmis cekim", PullClass.Reduced, TrailGeometry.ClassOf(ThreatQuality.Elite));
        Eq("boss: cekilmez", PullClass.None, TrailGeometry.ClassOf(ThreatQuality.Boss));
        Eq("mini boss: cekilmez", PullClass.None, TrailGeometry.ClassOf(ThreatQuality.MiniBoss));
        Check("boss cekim adimi 0", TrailGeometry.PullStep(2f, 3f, 5f, 0.1f, 2f, 0.3f, PullClass.None, 0.3f) == 0f);
        float full = TrailGeometry.PullStep(2.5f, 3f, 3f, 0.1f, 2f, 0.3f, PullClass.Full, 0.3f);
        float red = TrailGeometry.PullStep(2.5f, 3f, 3f, 0.1f, 2f, 0.3f, PullClass.Reduced, 0.3f);
        Check("elit daha az cekilir", red > 0f && red < full);
        float edge = TrailGeometry.PullStep(2.9f, 3f, 3f, 0.1f, 2f, 0.3f, PullClass.Full, 0.3f);
        float mid = TrailGeometry.PullStep(0.6f, 3f, 3f, 0.1f, 2f, 0.3f, PullClass.Full, 0.3f);
        Check("merkeze yaklastikca zayiflar", mid < edge);
        Check("merkezi asmaz", TrailGeometry.PullStep(0.35f, 3f, 100f, 1f, 5f, 0.3f, PullClass.Full, 0.3f) <= 0.05f + 1e-4f);
        Check("cekim butcesini asmaz", TrailGeometry.PullStep(2.9f, 3f, 100f, 1f, 0.2f, 0.3f, PullClass.Full, 0.3f) <= 0.2f + 1e-4f);
        Check("alan disinda cekim yok", TrailGeometry.PullStep(3.5f, 3f, 3f, 0.1f, 2f, 0.3f, PullClass.Full, 0.3f) == 0f);

        TrailField f = new TrailField { capacity = PerkRegistry.D22Capacity, duration = PerkRegistry.D22Duration, nodeCapacity = PerkRegistry.D24Capacity, nodeDuration = PerkRegistry.D24Duration };
        List<float> cr = new List<float>();
        int id, ev;
        Check("cok kisa iz reddedilir", !f.AddSegment(0f, 0f, 0.1f, 0f, 0f, cr, out id, out ev));
        Check("ilk iz kesisim vermez", f.AddSegment(-2f, 0f, 2f, 0f, 0f, cr, out id, out ev) && cr.Count == 0);
        Check("kesen iz kesisim noktasi verir", f.AddSegment(0f, -2f, 0f, 2f, 0.5f, cr, out id, out ev) && cr.Count == 2);
        int nid;
        Check("cekim noktasi kurulur", f.TryAddNode(cr[0], cr[1], 0.5f, out nid));
        Check("cok yakin ikinci nokta yok", !f.TryAddNode(cr[0] + 0.5f, cr[1], 0.5f, out nid));
        Check("ikinci nokta (uzak)", f.TryAddNode(5f, 5f, 0.5f, out nid));
        Check("nokta kapasitesi 2", !f.TryAddNode(-5f, -5f, 0.5f, out nid));
        Check("izin uzerinde", f.OnAnySegment(1f, 0.3f, PerkRegistry.D22HalfWidth));
        Check("izin disinda", !f.OnAnySegment(1f, 1.5f, PerkRegistry.D22HalfWidth));
        int kind; float ax, ay;
        Check("D25: once cekim noktasi tuketilir", f.TryNearestAnchor(0.3f, 0.3f, PerkRegistry.D25AnchorRadius, out kind, out id, out ax, out ay) && kind == 1);
        f.RemoveNode(id);
        f.Expire(0.5f + PerkRegistry.D24Duration, null, null);
        Check("cekim noktalari suresi dolunca kaybolur", f.Nodes.Count == 0);
        Check("D25: nokta yoksa iz parcasi", f.TryNearestAnchor(1.5f, 0.2f, PerkRegistry.D25AnchorRadius, out kind, out id, out ax, out ay) && kind == 2);
        for (int i = 0; i < 4; i++) f.AddSegment(10f + i, 10f, 10f + i, 12f, 1f, cr, out id, out ev);
        Eq("iz kapasitesi 4", PerkRegistry.D22Capacity, f.Segments.Count);
        f.Expire(1f + PerkRegistry.D22Duration, null, null);
        Eq("izler suresi dolunca kaybolur", 0, f.Segments.Count);

        TrailField tri = new TrailField { capacity = 4, duration = 10f };
        tri.AddSegment(-3f, 0f, 3f, 0f, 0f, cr, out id, out ev);
        tri.AddSegment(-2f, -1f, 1f, 4f, 0f, cr, out id, out ev);
        int[] ids = new int[3]; float[] corners = new float[6];
        Check("iki iz ucgen kapatmaz", !tri.TryFindTriangle(PerkRegistry.D26MinArea, PerkRegistry.D26MaxRadius, ids, corners));
        tri.AddSegment(2f, -1f, -1f, 4f, 0f, cr, out id, out ev);
        Check("uc kesisen iz ucgen kapatir", tri.TryFindTriangle(PerkRegistry.D26MinArea, PerkRegistry.D26MaxRadius, ids, corners));
        Check("ucgenin merkezi icinde", TrailGeometry.PointInTriangle((corners[0] + corners[2] + corners[4]) / 3f, (corners[1] + corners[3] + corners[5]) / 3f,
            corners[0], corners[1], corners[2], corners[3], corners[4], corners[5]));
        Check("cok kucuk ucgen cokmez", !tri.TryFindTriangle(100f, PerkRegistry.D26MaxRadius, ids, corners));
        Check("cok buyuk ucgen cokmez", !tri.TryFindTriangle(PerkRegistry.D26MinArea, 0.5f, ids, corners));
    }

    // ───────────────────────── G10 ─────────────────────────
    private static void G2Duel()
    {
        float fx, fy;
        DuelGeometry.FlankDirection(1f, 0f, 0f, 0f, out fx, out fy);
        Check("kanat dusman-oyuncu yonune dik", Math.Abs(fx) < 1e-4f && Math.Abs(fy - 1f) < 1e-4f);
        DuelGeometry.FlankDirection(1f, 0f, 0f, -1f, out fx, out fy);
        Check("oyuncu egilimi kanadi secer", Math.Abs(fy + 1f) < 1e-4f);
        Check("kanat yayinda", DuelGeometry.InArc(0f, 1f, 0.4f, 1f, PerkRegistry.P06HalfArc));
        Check("onden vurus yay disinda", !DuelGeometry.InArc(0f, 1f, 1f, 0f, PerkRegistry.P06HalfArc));

        DirectionalOpeningBook b = new DirectionalOpeningBook { duration = PerkRegistry.P06Duration, bossDuration = PerkRegistry.P06BossDuration, halfArcDegrees = PerkRegistry.P06HalfArc };
        DirectionalOpeningBook.Entry e;
        Check("aciklik acilir", b.TryOpen(1, 50, 0f, 1f, false, "slash", 0f));
        Check("ayni tehdit ikinci aciklik acmaz", !b.TryOpen(1, 50, 0f, 1f, false, "slash", 0.1f));
        Check("yay disindan isabet tuketmez", !b.TryConsume(1, 1f, 0f, 0.5f, out e) && b.IsOpen(1, 0.5f));
        Check("yay icinden isabet tuketir (saldiri adi ile)", b.TryConsume(1, 0.2f, 1f, 0.6f, out e) && e.attackKey == "slash" && !b.IsOpen(1, 0.6f));
        Check("tek kullanim", !b.TryConsume(1, 0.2f, 1f, 0.7f, out e));
        b.TryOpen(2, 51, 0f, 1f, true, "slam", 0f);
        Check("boss acikligi daha kisa", b.IsOpen(2, PerkRegistry.P06BossDuration - 0.01f) && !b.IsOpen(2, PerkRegistry.P06BossDuration + 0.01f));
        b.TryOpen(3, 52, 0f, 1f, false, "slash", 0f);
        Check("P07: beklemeden okuma yok", !b.TryConvertToRead(3, PerkRegistry.P07Hold, 2f, PerkRegistry.P07MaxDistance, 0.5f));
        Check("P07: uzaktayken okuma yok", !b.TryConvertToRead(3, PerkRegistry.P07Hold, 6f, PerkRegistry.P07MaxDistance, 1.2f));
        Check("P07: bekleyip yakin kalinca okuma (aciklik kapanir)", b.TryConvertToRead(3, PerkRegistry.P07Hold, 2f, PerkRegistry.P07MaxDistance, 1.2f) && !b.IsOpen(3, 1.2f));

        ReadBook rb = new ReadBook { duration = PerkRegistry.P07ReadSeconds, cooldown = PerkRegistry.P07Cooldown, bossCooldown = PerkRegistry.P07BossCooldown };
        Check("okuma verilir", rb.TryGrant(3, false, 0f));
        Check("okuma bekleme suresinde tekrar verilmez", !rb.TryGrant(3, false, 1f));
        Check("okuma sonraki saldirida tuketilir", rb.TryConsume(3, 1f) && !rb.TryConsume(3, 1.1f));

        MoveSeal s = new MoveSeal { seconds = PerkRegistry.P08Seconds, bossSeconds = PerkRegistry.P08BossSeconds, immunity = PerkRegistry.P08Immunity, bossImmunity = PerkRegistry.P08BossImmunity };
        Check("hamle muhurlenir", s.TryLock(1, "slash", false, 0f) && s.IsLocked(1, "slash", 1f));
        Check("yalniz ayni hamle (diger hamleler serbest)", !s.IsLocked(1, "thrust", 1f));
        Check("muhur biter", !s.IsLocked(1, "slash", PerkRegistry.P08Seconds + 0.01f));
        Check("bitince bagisiklik: hemen yeniden muhurlenmez", !s.TryLock(1, "slash", false, PerkRegistry.P08Seconds + 0.5f));
        Check("bagisiklik sonrasi yeniden muhurlenebilir", s.TryLock(1, "slash", false, PerkRegistry.P08Seconds + PerkRegistry.P08Immunity + 0.01f));
        Check("yeni muhur eskisini acar (dusman basina tek)", s.TryLock(1, "thrust", false, 20f) && !s.IsLocked(1, "slash", 20.1f) && s.IsLocked(1, "thrust", 20.1f));
        s.TryLock(9, "slam", true, 0f);
        Check("boss muhru kisa", !s.IsLocked(9, "slam", PerkRegistry.P08BossSeconds + 0.01f));

        VerdictLedger v = new VerdictLedger { required = PerkRegistry.P09Required, cooldown = PerkRegistry.P09Cooldown };
        Check("ayni saldiri tekrar sayilmaz", !v.Answer(1, "slash", 0f) && !v.Answer(1, "slash", 1f) && v.CountOf(1) == 1);
        Check("iki farkli saldiri yetmez", !v.Answer(1, "thrust", 2f));
        Check("ucuncu farkli saldiri hukmu hazirlar", v.Answer(1, "slam", 3f) && v.CountOf(1) == 0);
        Check("hukum beklemesi", !v.Answer(1, "a", 4f) && !v.Answer(1, "b", 4f) && !v.Answer(1, "c", 4f));
        Check("dusmanlar ayri sayilir", !v.Answer(2, "slash", 5f) && v.CountOf(2) == 1);

        Repertoire r = new Repertoire { maxStacks = PerkRegistry.P10MaxStacks, minGap = PerkRegistry.P10Gap, windowPerStack = PerkRegistry.P10WindowPerStack,
            windowCap = PerkRegistry.P10WindowCap, bossWindowCap = PerkRegistry.P10BossWindowCap };
        string k = Repertoire.KeyOf("Melee", "slash");
        Eq("ilk ogrenme 1 yigin", 1, r.Learn(k, 0f));
        Eq("aralik dolmadan yigin artmaz", 1, r.Learn(k, 1f));
        Eq("ikinci yigin", 2, r.Learn(k, 5f));
        Eq("en cok 2 yigin", 2, r.Learn(k, 20f));
        NearEq("ogrenilen saldiriya pencere eki (tavanli)", Math.Min(2 * PerkRegistry.P10WindowPerStack, PerkRegistry.P10WindowCap), r.WindowBonus(k, false));
        Check("boss pencere eki daha dusuk tavanli", r.WindowBonus(k, true) <= PerkRegistry.P10BossWindowCap + 1e-5f);
        NearEq("ogrenilmemis saldiriya pencere eki yok", 0f, r.WindowBonus(Repertoire.KeyOf("Melee", "thrust"), false));
        Check("pencere eki genel kanca tavaninin altinda (otomatik Parry yok)", PerkRegistry.P10WindowCap <= 0.03f + 1e-5f);
        r.Reset();
        Eq("oda degisince repertuvar sifirlanir", 0, r.Stacks(k));
    }

    // ───────────────────────── G11 ─────────────────────────
    private static void G2Mirror()
    {
        MirrorPool p = new MirrorPool { capacity = PerkRegistry.P14Capacity, lifetime = PerkRegistry.P14Lifetime, damageCap = PerkRegistry.P14DamageCap,
            shardCooldown = PerkRegistry.P14ShardCooldown, interceptCooldown = PerkRegistry.P17Cooldown, salvoCooldown = PerkRegistry.P18Cooldown, fuseCooldown = PerkRegistry.P16FuseCooldown };
        Check("mermi saklanir", p.TryStore(new MirrorCharge { damage = 50f, source = MirrorSource.Ranged, typeKey = 1, root = 7 }, 0f));
        NearEq("saklanan hasar tavanli", PerkRegistry.P14DamageCap, p.All[0].damage);
        Check("kirik saklanir", p.TryStoreShard(PerkRegistry.P14ShardDamage, 2, 8, 0f));
        Check("kapasite 2: ucuncu reddedilir", !p.TryStore(new MirrorCharge { damage = 5f }, 0.1f) && p.Count == 2);
        MirrorCharge c;
        Check("salma en eskiyi verir", p.TryTakeOldest(0.2f, out c) && c.root == 7 && !c.fragment);
        Check("kirik araligi: hemen ikinci kirik yok", !p.TryStoreShard(12f, 2, 9, 1f));
        Check("aralik sonrasi kirik", p.TryStoreShard(12f, 2, 9, PerkRegistry.P14ShardCooldown + 0.01f));
        p.Expire(PerkRegistry.P14Lifetime + 5f);
        Eq("omur dolunca havuz bosalir", 0, p.Count);

        p.Reset();
        p.TryStore(new MirrorCharge { damage = 10f, source = MirrorSource.Shard, typeKey = 3 }, 0f);
        p.TryStore(new MirrorCharge { damage = 10f, source = MirrorSource.Shard, typeKey = 3 }, 0f);
        MirrorCharge a, b2;
        Check("ayni kaynakli iki mermi birlesmez", !p.TryTakeFusion(0.1f, out a, out b2) && p.Count == 2);
        p.Reset();
        p.TryStore(new MirrorCharge { damage = 20f, source = MirrorSource.Ranged, typeKey = 1 }, 0f);
        p.TryStore(new MirrorCharge { damage = 10f, source = MirrorSource.Shard, typeKey = 2 }, 0f);
        Check("farkli kaynak birlesir (ikisi harcanir)", p.TryTakeFusion(0.1f, out a, out b2) && p.Count == 0);
        Eq("prizma: kirik + menzilli = Shatter", PrismEffect.Shatter, PrismTable.Resolve(MirrorSource.Shard, MirrorSource.Ranged));
        Eq("prizma tablosu simetrik", PrismTable.Resolve(MirrorSource.Ranged, MirrorSource.Heavy), PrismTable.Resolve(MirrorSource.Heavy, MirrorSource.Ranged));
        Eq("prizma: iki menzilli = Scatter", PrismEffect.Scatter, PrismTable.Resolve(MirrorSource.Ranged, MirrorSource.Ranged));
        NearEq("birlesik hasar", 26f, PrismTable.FusedDamage(20f, 10f, PerkRegistry.P16SecondShare, PerkRegistry.P16DamageCap));
        NearEq("birlesik hasar tavanli", PerkRegistry.P16DamageCap, PrismTable.FusedDamage(28f, 28f, PerkRegistry.P16SecondShare, PerkRegistry.P16DamageCap));

        p.Reset();
        Check("bos havuzla engelleme yok", !p.TrySpendIntercept(0f));
        p.TryStore(new MirrorCharge { damage = 10f, source = MirrorSource.Ranged, typeKey = 1 }, 0f);
        p.TryStore(new MirrorCharge { damage = 10f, source = MirrorSource.Ranged, typeKey = 1 }, 0f);
        Check("engelleme bir mermi harcar", p.TrySpendIntercept(0f) && p.Count == 1);
        Check("engelleme araligi", !p.TrySpendIntercept(0.5f) && p.Count == 1);
        Check("aralik sonrasi engelleme", p.TrySpendIntercept(PerkRegistry.P17Cooldown + 0.01f) && p.Count == 0);

        MirrorPool crown = new MirrorPool { capacity = PerkRegistry.P18Capacity, lifetime = 100f, salvoCooldown = PerkRegistry.P18Cooldown };
        for (int i = 0; i < 4; i++) crown.TryStore(new MirrorCharge { damage = 20f }, 0f);
        Check("dolu olmadan salvo yok", !crown.SalvoReady(0f));
        crown.TryStore(new MirrorCharge { damage = 20f }, 0f);
        Check("bes mermiyle salvo hazir", crown.SalvoReady(0f));
        List<MirrorCharge> into = new List<MirrorCharge>();
        Eq("salvo bes mermiyi bosaltir", 5, crown.TakeSalvo(0f, into));
        Check("salvo sonrasi havuz bos", crown.Count == 0 && into.Count == 5);
        for (int i = 0; i < 5; i++) crown.TryStore(new MirrorCharge { damage = 20f }, 1f);
        Check("salvo beklemesi (sinirsiz salvo yok)", !crown.SalvoReady(2f) && crown.TakeSalvo(2f, null) == 0);
        Check("bekleme sonrasi salvo", crown.SalvoReady(PerkRegistry.P18Cooldown + 0.01f));
        NearEq("salvo mermisi tavanli", PerkRegistry.P18BoltCap, PrismTable.SalvoBoltDamage(28f, 0, false, PerkRegistry.P18BoltCap, PerkRegistry.P18BossFollowShare));
        NearEq("bossa ikinci mermi azaltilmis", PerkRegistry.P18BoltCap * PerkRegistry.P18BossFollowShare,
            PrismTable.SalvoBoltDamage(28f, 1, true, PerkRegistry.P18BoltCap, PerkRegistry.P18BossFollowShare));
        float total = 0f;
        for (int i = 0; i < PerkRegistry.P18Capacity; i++) total += PrismTable.SalvoBoltDamage(1000f, i, false, PerkRegistry.P18BoltCap, 1f);
        Check("salvo toplam hasari tavanli (5 x mermi tavani)", total <= PerkRegistry.P18Capacity * PerkRegistry.P18BoltCap + 1e-3f);
    }

    // ───────────────────────── G12 ─────────────────────────
    private static void G2Sanctuary()
    {
        SanctuaryZone z = new SanctuaryZone
        {
            radius = PerkRegistry.H06Radius, duration = PerkRegistry.H06Duration, reduction = PerkRegistry.H06Reduction,
            weakRadius = PerkRegistry.H08WeakRadius, weakReduction = PerkRegistry.H08WeakReduction, spawnCooldown = PerkRegistry.H06Cooldown,
            fortifyInterval = PerkRegistry.H08Interval, wardSeconds = PerkRegistry.H09Seconds, wardShare = PerkRegistry.H09Share,
            wardRefresh = PerkRegistry.H09Refresh, sacrificeLockout = PerkRegistry.H10Lockout,
        };
        bool replaced;
        Check("siginak kurulur", z.TrySpawn(0f, 0f, 0f, out replaced) && !replaced && z.Active(0.1f));
        Check("icerideyken azaltma", z.Contains(1f, 1f, 0.1f) && Math.Abs(z.InsideReduction(0.1f) - PerkRegistry.H06Reduction) < 1e-4f);
        Check("disarida icerilmez", !z.Contains(PerkRegistry.H06Radius + 0.1f, 0f, 0.1f));
        Check("kurma araliginda yeni alan yok", !z.TrySpawn(5f, 5f, 1f, out replaced));
        Check("yeni alan eskisini tasir (birikmez)", z.TrySpawn(10f, 0f, PerkRegistry.H06Cooldown + 0.01f, out replaced) && replaced
            && !z.Contains(0f, 0f, 3f) && z.Contains(10f, 0f, 3f));
        List<float> red = new List<float> { z.InsideReduction(3f), z.InsideReduction(3f), z.InsideReduction(3f), PerkRegistry.H07Reduction, PerkRegistry.H10Reduction };
        Check("birlesik azaltma %75 tavanini asmaz", EffectMath.CombineReductions(red) <= EffectMath.MaxDamageReduction + 1e-5f);
        Check("H07 alan basina bir kez", z.TryAegis(3f) && !z.TryAegis(3.1f));
        Check("H08 alan basina bir kez ve alan zayiflar", z.TryFortify(3f) && !z.TryFortify(3.1f) && z.Weakened
            && Math.Abs(z.InsideReduction(3.1f) - PerkRegistry.H08WeakReduction) < 1e-4f && Math.Abs(z.Radius - PerkRegistry.H08WeakRadius) < 1e-4f);
        z.ObserveInside(true, 3.2f);
        Check("H09 cikista tasinan koruma", z.ObserveInside(false, 3.3f) && z.WardReduction(3.4f) > 0f && z.WardReduction(3.4f) < z.InsideReduction(3.4f) + 1e-4f);
        Check("H09 tasinan koruma kisa", z.WardReduction(3.3f + PerkRegistry.H09Seconds + 0.01f) == 0f);
        z.ObserveInside(true, 3.5f);
        Check("H09 kenar dansi: aralikta yeniden baslamaz", !z.ObserveInside(false, 3.6f));
        Check("alan suresi dolunca biter", !z.Active(PerkRegistry.H06Cooldown + 0.01f + PerkRegistry.H06Duration));

        SanctuaryZone z2 = new SanctuaryZone { spawnCooldown = 0.5f, sacrificeLockout = PerkRegistry.H10Lockout };
        z2.TrySpawn(0f, 0f, 0f, out replaced);
        Check("H10 feda: alan kalkar", z2.TrySacrifice(1f) && !z2.Active(1f));
        Check("H10 feda sonrasi kilit", !z2.TrySpawn(0f, 0f, 1f + PerkRegistry.H10Lockout - 0.1f, out replaced));
        bool saved;
        NearEq("olumcul darbe kirpilir (minHealth kalir)", 9f, BastionRules.ClampLethal(50f, 10f, 1f, false, out saved));
        Check("kurtarma oldu", saved);
        NearEq("run hakki harcandiysa darbe degismez", 50f, BastionRules.ClampLethal(50f, 10f, 1f, true, out saved));
        Check("harcanmis hak kurtarmaz (run basina bir)", !saved);
        NearEq("olumcul olmayan darbe degismez", 5f, BastionRules.ClampLethal(5f, 10f, 1f, false, out saved));
        Check("olumcul olmayan darbe hakki harcamaz", !saved);
    }

    // ───────────────────────── G13 ─────────────────────────
    private static void G2Purifier()
    {
        CleanseCadence c = new CleanseCadence { everyN = PerkRegistry.H14EveryN, cooldown = PerkRegistry.H14Cooldown };
        Check("ilk kalp arinma vermez", !c.OnHeart(0f));
        Check("ikinci kalp arinma verir", c.OnHeart(0.5f));
        Check("aralikta kalpler sayilmaz", !c.OnHeart(1f) && !c.OnHeart(2f) && c.Count == 0);
        Check("aralik sonrasi yeniden iki kalp", !c.OnHeart(PerkRegistry.H14Cooldown + 0.6f) && c.OnHeart(PerkRegistry.H14Cooldown + 0.7f));

        WhiteFlame w = new WhiteFlame();
        w.Add(FlameSource.CutBuff, 0f);
        w.Add(FlameSource.Cleanse, 0f);
        Check("dolmadan dalga yok", !w.Ready(0f) && !w.TryRelease(0f));
        w.Add(FlameSource.CutBuff, 0f);
        w.Add(FlameSource.Zone, 0f);
        Check("bag + temizlik + alan doldurur", w.Ready(0f));
        Check("dalga bosaltir", w.TryRelease(0.1f) && w.Pool.Value <= 0f);
        Check("dalga sonrasi kilitte dolmaz", w.Add(FlameSource.CutBuff, 1f) == 0f && w.Locked(1f));
        WhiteFlame boss = new WhiteFlame();
        float g1 = boss.Add(FlameSource.BossBreak, 0f);
        float g2 = boss.Add(FlameSource.BossBreak, 1f);
        Check("boss alternatifi: gercek kirilma enerji verir, aralikli", g1 > 0f && g2 == 0f);
        boss.Add(FlameSource.BossBreak, boss.bossBreakInterval + 0.01f);
        boss.Add(FlameSource.BossBreak, 2f * boss.bossBreakInterval + 0.02f);
        boss.Add(FlameSource.BossBreak, 3f * boss.bossBreakInterval + 0.03f);
        Check("arindirilacak sey olmayan bossta dalga ulasilabilir (sinirli hizla)", boss.Ready(3f * boss.bossBreakInterval + 0.03f));
        Check("boss alternatifi spam ile hizlanmaz (en az 3 aralik)", 3f * boss.bossBreakInterval >= 15f - 1e-3f);
    }
}
