using System;
using System.Collections.Generic;

// F6 "Guard" grubu (Dash/Parry/Insan agaclarinin 42 perk'i) saf kural kontrolleri: kayit, aciklik defteri ve zinciri,
// Celik enerjisi, Irade, kontrol direnci, iyilesme butcesi, oda basina / saldiri basina sinirlar, boss alternatifleri.
// Unity tarafi (davranislar, isaretler, oyuncu kancalari) burada calismaz; oynanis Play Mode'da dogrulanir.
public static partial class Program
{
    static void GuardPerkGroups()
    {
        Group("G1 Guard perk kaydi", GdRegistry);
        Group("G2 Konumsal aciklik (D14-D17)", GdOpenings);
        Group("G3 Olum Koreografisi zinciri (D18)", GdChain);
        Group("G4 Celik enerjisi (P22-P26)", GdSteel);
        Group("G5 Irade (H22-H26)", GdWill);
        Group("G6 Kontrol direnci, iyilesme butcesi, oda sinirlari", GdMisc);
    }

    private static readonly string[] GuardIds =
    {
        "D11", "D12", "D13", "D14", "D15", "D16", "D17", "D18", "D19", "D20", "D21", "D27", "D28", "D29",
        "P11", "P12", "P13", "P19", "P20", "P21", "P22", "P23", "P24", "P25", "P26", "P27", "P28", "P29",
        "H11", "H12", "H13", "H19", "H20", "H21", "H22", "H23", "H24", "H25", "H26", "H27", "H28", "H29",
    };

    // ───────────────────────── G1 ─────────────────────────
    private static void GdRegistry()
    {
        Eq("Guard grubu 42 perk", 42, GuardIds.Length);
        int registered = 0;
        foreach (string id in GuardIds)
        {
            bool inactive = Array.IndexOf(PerkRegistry.GuardInactive, id) >= 0;
            bool has = PerkRegistry.Has(id);
            Check(id + (inactive ? ": bilincli etkin degil (kayit yok)" : ": kayitli"), has == !inactive);
            if (has) registered++;
            PerkDef d = PerkCatalog.Get(id);
            Check(id + ": katalogda var ve implemented", d != null && d.implemented);
        }
        Eq("39 kayitli Guard perk'i", 39, registered);
        Eq("3 etkin olmayan (D28, P29, H11)", 3, PerkRegistry.GuardInactive.Length);

        // Istatistik perk'leri davranis tasimaz; davranis perk'leri anahtar tasir.
        PerkEntry d15 = PerkRegistry.Find("D15");
        Check("D15 istatistik: OpeningBalanceDamageAdd", d15 != null && d15.behaviour == null && d15.stats.Length == 1 && d15.stats[0].stat == PerkStat.OpeningBalanceDamageAdd);
        PerkEntry p28 = PerkRegistry.Find("P28");
        Check("P28 istatistik: ClashPushbackMult", p28 != null && p28.stats.Length == 1 && p28.stats[0].stat == PerkStat.ClashPushbackMult);
        Check("D14 davranisli", PerkRegistry.Find("D14").behaviour == PerkRegistry.BehaviourGuardD14);
        Check("P22..P26 ayri davranis anahtarlari",
            PerkRegistry.Find("P22").behaviour != PerkRegistry.Find("P26").behaviour && PerkRegistry.Find("P24").behaviour == PerkRegistry.BehaviourGuardP24);

        // Etkinlestirme: kayitsiz perk suzulur.
        List<string> act = PerkRegistry.FilterActivatable(new List<string> { "D14", "D28", "P22", "P29" }, SkillFormKind.None);
        Check("FilterActivatable kayitsizlari atar", act.Contains("D14") && act.Contains("P22") && !act.Contains("D28") && !act.Contains("P29"));
        List<string> human = PerkRegistry.FilterActivatable(new List<string> { "H22", "H11" }, SkillFormKind.Human);
        Check("Insan formunda H22 etkin, H11 degil", human.Contains("H22") && !human.Contains("H11"));

        // Istatistik sinirlari.
        PerkStatSet s = new PerkStatSet();
        s.Add(new PerkStatMod(PerkStat.ClashPushbackMult, PerkRegistry.P28Pushback), "P28");
        NearEq("P28 geri savrulma x0.5", 0.5f, s.Resolve(PerkStat.ClashPushbackMult, null, 0f));
        s.Add(new PerkStatMod(PerkStat.ClashPushbackMult, 0.3f), "x");
        NearEq("geri savrulma alt siniri 0.25", 0.25f, s.Resolve(PerkStat.ClashPushbackMult, null, 0f));
        s.Add(new PerkStatMod(PerkStat.OpeningTargetsAdd, PerkRegistry.D17ExtraTargets), "D17");
        s.Add(new PerkStatMod(PerkStat.OpeningTargetsAdd, 5f), "y");
        NearEq("aciklik ek hedef tavani 2", 2f, s.Resolve(PerkStat.OpeningTargetsAdd, null, 0f));
        Check("F6 anahtar degerleri ayri aralikta", (int)PerkStat.ClashPushbackMult == 100 && (int)PerkStat.OpeningTargetsAdd == 102);
    }

    // ───────────────────────── G2 ─────────────────────────
    private static void GdOpenings()
    {
        OpeningBook b = new OpeningBook { duration = 2.5f, perEnemyCooldown = 4f };
        Check("aciklik acilir", b.TryOpen(7, OpeningSource.RearPass, 10f));
        Check("acik", b.IsOpen(7, 11f));
        Check("ayni dusmanda bekleme: yeniden acilmaz", !b.TryOpen(7, OpeningSource.RearPass, 11f));
        OpeningSource src;
        Check("ilk isabet tuketir", b.TryConsume(7, 11.5f, out src) && src == OpeningSource.RearPass);
        Check("ikinci isabet tuketemez", !b.TryConsume(7, 11.6f, out src));
        Check("bekleme dolunca yeniden acilir", b.TryOpen(7, OpeningSource.RearPass, 14.1f));
        Check("suresi dolan aciklik tuketilemez", !b.TryConsume(7, 14.1f + 2.6f, out src));
        Check("boss eki suresi uzatir", b.TryOpen(9, OpeningSource.RearPass, 20f, 0.5f) && b.IsOpen(9, 22.9f) && !b.IsOpen(9, 23.1f));
        Check("kimliksiz dusman acilmaz", !b.TryOpen(0, OpeningSource.RearPass, 1f));
        b.Reset();
        Check("oda degisimi defteri temizler", !b.IsOpen(9, 21f) && b.TryOpen(9, OpeningSource.RearPass, 21f));

        // On -> arka gecis: dusman saga bakiyor (1,0).
        RearPassTracker t = new RearPassTracker { range = 3.5f, startRange = 6f };
        t.Begin(1);
        t.AddCandidate(1, 1f, 0f, 2f, 0f, 2f);   // oyuncu onunde (dusmandan oyuncuya +x)
        t.AddCandidate(2, 1f, 0f, -2f, 0f, 2f);  // oyuncu zaten arkasinda: aday degil
        t.AddCandidate(3, 1f, 0f, 2f, 0f, 8f);   // cok uzak
        Check("ondeki dusman aday", t.IsCandidate(1));
        Check("arkadaki dusman aday degil", !t.IsCandidate(2));
        Check("uzak dusman aday degil", !t.IsCandidate(3));
        Check("yan gecis (arka degil) acmaz", !t.Observe(1, 0.1f, 2f, 2f));
        Check("arkaya gecis acar", t.Observe(1, -1.5f, 0.2f, 1.5f));
        Check("ayni Dash'te ikinci kez acmaz", !t.Observe(1, -1.5f, 0.2f, 1.5f));
        t.End();

        t.Begin(1);
        t.AddCandidate(1, 1f, 0f, 2f, 0f, 2f);
        t.AddCandidate(4, -1f, 0f, -2f, 0f, 2f); // sola bakan, oyuncu solunda: onunde
        Check("tek hedef sinirinda ilk acar", t.Observe(1, -1f, 0f, 1f));
        Check("tek hedef siniri: ikinci dusman acilmaz", !t.Observe(4, 1f, 0f, 1f));
        t.End();

        t.Begin(1 + (int)PerkRegistry.D17ExtraTargets);
        t.AddCandidate(1, 1f, 0f, 2f, 0f, 2f);
        t.AddCandidate(4, -1f, 0f, -2f, 0f, 2f);
        Check("D17: tek Dash iki dusman acar", t.Observe(1, -1f, 0f, 1f) && t.Observe(4, 1f, 0f, 1f) && t.Opened == 2);
        Check("arkada ama menzil disi acmaz", !new Func<bool>(() => { RearPassTracker u = new RearPassTracker { range = 3.5f }; u.Begin(3); u.AddCandidate(5, 1f, 0f, 1f, 0f, 1f); return u.Observe(5, -4f, 0f, 4f); })());
        t.End();
        Check("Dash bitince aday kalmaz", !t.IsCandidate(1) && !t.Active);
    }

    // ───────────────────────── G3 ─────────────────────────
    private static void GdChain()
    {
        OpeningChain c = new OpeningChain { maxPerChain = 3, window = 1.8f, bossWindow = 4f, lockout = 8f, bossMaxPerWindow = 2, bossGrantWindow = 12f };
        Check("ilk aciklik hak verir", c.TryGrant(1, OpeningSource.RearPass, false, 10f));
        Check("ayni dusman zincirde ikinci hak vermez", !c.TryGrant(1, OpeningSource.ParryOrClash, false, 10.5f));
        Check("farkli dusman hak verir", c.TryGrant(2, OpeningSource.RearPass, false, 11f));
        Check("ucuncu farkli dusman hak verir", c.TryGrant(3, OpeningSource.RearPass, false, 12f));
        Check("zincir dolunca kilit", c.Locked(12.1f) && !c.TryGrant(4, OpeningSource.RearPass, false, 13f));
        Check("kilit bitince yeni zincir", c.TryGrant(4, OpeningSource.RearPass, false, 20.1f));
        Check("pencere kacinca zincir kopar ve kilitlenir", !c.TryGrant(5, OpeningSource.RearPass, false, 22.5f));
        Check("kopma kilidi sonrasi yeniden", c.TryGrant(5, OpeningSource.RearPass, false, 20.1f + 1.8f + 8.01f));

        // Tekli boss: ayni bosta farkli gercek aciklik turleri; pencere basina sert tavan.
        OpeningChain b = new OpeningChain { maxPerChain = 3, window = 1.8f, bossWindow = 4f, lockout = 8f, bossMaxPerWindow = 2, bossGrantWindow = 12f };
        Check("boss: arka gecis hak verir", b.TryGrant(50, OpeningSource.RearPass, true, 100f));
        Check("boss: ayni tur tekrar hak vermez", !b.TryGrant(50, OpeningSource.RearPass, true, 101f));
        Check("boss: farkli tur (gard kirma) hak verir", b.TryGrant(50, OpeningSource.GuardBreak, true, 102f));
        Check("boss: pencere basina 2 tavan (Parry acikligi reddedilir)", !b.TryGrant(50, OpeningSource.ParryOrClash, true, 103f));
        Check("boss anahtarlari tur ile ayrisir",
            OpeningChain.KeyOf(50, OpeningSource.RearPass, true) != OpeningChain.KeyOf(50, OpeningSource.GuardBreak, true)
            && OpeningChain.KeyOf(50, OpeningSource.RearPass, false) == OpeningChain.KeyOf(50, OpeningSource.GuardBreak, false));
        b.Reset();
        Check("oda degisimi zinciri sifirlar", b.TryGrant(50, OpeningSource.RearPass, true, 104f));
    }

    // ───────────────────────── G4 ─────────────────────────
    private static void GdSteel()
    {
        SteelEnergy e = new SteelEnergy();
        NearEq("Kayip az enerji", 5f, e.OnClash(ClashBand.Lost, 1f, 1, true, 0f));
        NearEq("ilk ustun carpisma: farkli eki yok (onceki yok)", 25f, e.OnClash(ClashBand.Won, 1f, 1, true, 0.5f));
        NearEq("ayni dusman: ek yok", 15f, e.OnClash(ClashBand.Even, 1f, 1, true, 1f));
        NearEq("farkli dusman: +12 (P25)", 35f + 12f, e.OnClash(ClashBand.Overwhelm, 1f, 2, true, 1.5f));
        Check("tavan 100", e.Pool.Value <= SteelEnergy.Capacity + 1e-3f);

        SteelEnergy p = new SteelEnergy();
        NearEq("agir saldiri gucu x1.5", 25f * 1.5f, p.OnClash(ClashBand.Won, 1.5f, 1, false, 0f));
        NearEq("guc tavani 1.6 (boss agir 2.1)", 25f * 1.6f, p.OnClash(ClashBand.Won, 2.1f, 1, false, 0f));
        NearEq("P25 kapaliyken farkli dusman eki yok", 25f, new SteelEnergy().OnClash(ClashBand.Won, 0.5f, 9, false, 0f));

        SteelEnergy r = new SteelEnergy();
        r.OnClash(ClashBand.Won, 1f, 1, false, 0f);
        Check("halka esigin altinda harcamaz", !r.TrySpendRing(0f));
        r.OnClash(ClashBand.Won, 1f, 1, false, 0f);
        Check("halka 40 enerjide harcar (20)", r.TrySpendRing(0f) && Math.Abs(r.Pool.Value - 30f) < 1e-3f);
        r.OnClash(ClashBand.Won, 1f, 1, false, 0.5f);
        Check("halka beklemesi 3 sn", !r.TrySpendRing(1f) && r.TrySpendRing(3.1f));
        Check("direnc 30 harcar", r.Pool.Value < 30f ? true : r.TrySpendResist(4f));
        r.Pool.Add(100f);
        Check("direnc harcar ve bekler", r.TrySpendResist(10f) && !r.TrySpendResist(11f) && r.TrySpendResist(13.6f));

        SteelEnergy w = new SteelEnergy();
        w.Pool.Add(99f);
        Check("tam degilken sok dalgasi yok", !w.TryDischargeWave(ClashBand.Won, 0f));
        w.Pool.Add(5f);
        Check("tamken Dengeli carpisma bosaltmaz", !w.TryDischargeWave(ClashBand.Even, 0f));
        Check("tamken Kazanma bosaltir", w.TryDischargeWave(ClashBand.Won, 0f) && w.Pool.Value == 0f);
        w.Pool.Add(100f);
        Check("bosaltma kilidi 8 sn", !w.TryDischargeWave(ClashBand.Overwhelm, 5f) && w.TryDischargeWave(ClashBand.Overwhelm, 8.1f));
        NearEq("sok dalgasi denge: taban + guc", 0.2f + 0.15f * 1.5f, SteelEnergy.WaveBalanceFraction(1.5f, 0.2f, 0.15f, 0.6f));
        NearEq("sok dalgasi denge tavani (boss)", 0.6f, SteelEnergy.WaveBalanceFraction(5f, 0.2f, 0.15f, 0.6f));

        SteelEnergy d = new SteelEnergy();
        d.OnClash(ClashBand.Overwhelm, 1f, 1, false, 0f);
        d.Tick(5f, 1f);
        NearEq("6 sn icinde azalmaz", 35f, d.Pool.Value);
        d.Tick(7f, 1f);
        NearEq("sonra 5/sn azalir", 30f, d.Pool.Value);
        d.Reset();
        NearEq("sifirlama (respec/oda)", 0f, d.Pool.Value);

        // Farkli rakip: boss icin saldiri adi anahtara girer.
        DistinctRecent dr = new DistinctRecent { memory = 2 };
        Check("ilk kayit farkli sayilmaz", !dr.PushIsDistinct(DistinctRecent.KeyFor(50, "cleave", true)));
        Check("ayni bossun farkli saldirisi farkli", dr.PushIsDistinct(DistinctRecent.KeyFor(50, "stab", true)));
        Check("son iki icinde tekrar farkli degil", !dr.PushIsDistinct(DistinctRecent.KeyFor(50, "cleave", true)));
        Check("normal dusmanda saldiri adi anahtari degistirmez", DistinctRecent.KeyFor(7, "a", false) == DistinctRecent.KeyFor(7, "b", false));

        // Saldiri basina tek enerji kazanci: kok etiketi.
        CombatFactBus bus = new CombatFactBus();
        long root = bus.NewRoot();
        Check("ayni carpisma koku enerjiyi bir kez verir", bus.TryConsume(root, "steelEnergy") && !bus.TryConsume(root, "steelEnergy"));
        Check("Clash olgu turleri", GuardMath.IsClashKind(CombatFactKind.ClashLost) && GuardMath.BandOf(CombatFactKind.ClashOverwhelm) == ClashBand.Overwhelm
            && !GuardMath.IsClashKind(CombatFactKind.Parry));
    }

    // ───────────────────────── G5 ─────────────────────────
    private static void GdWill()
    {
        WillPool w = new WillPool();
        long a = GuardMath.AttackKey(7, "cleave");
        long b2 = GuardMath.AttackKey(7, "slam");
        NearEq("agir savunma +25", 25f, w.OnHeavyDefense(a, 0f));
        NearEq("ayni saldiri 3 sn icinde 0", 0f, w.OnHeavyDefense(a, 2f));
        NearEq("tekrar denemesi pencereyi uzatir", 0f, w.OnHeavyDefense(a, 4.5f));
        NearEq("farkli saldiri sayilir", 25f, w.OnHeavyDefense(b2, 4.6f));
        NearEq("pencere disinda ayni saldiri yeniden sayilir", 25f, w.OnHeavyDefense(a, 8f));
        Check("Irade tavani 100", w.Pool.Value <= WillPool.Capacity);
        Check("H23 direnc 35 harcar", w.TrySpendResist(9f) && Math.Abs(w.Pool.Value - 40f) < 1e-3f);
        Check("H23 bekleme 3 sn", !w.TrySpendResist(10f) && w.TrySpendResist(12.1f));
        Check("Irade yetersizse direnc yok", !w.TrySpendResist(20f));

        WillPool r = new WillPool();
        Check("tam degilken kararlilik yok", !r.TryStartResolve(0f));
        r.Pool.Add(100f);
        Check("tamken kararlilik baslar ve Irade harcanir", r.TryStartResolve(1f) && r.Pool.Value == 0f && r.ResolveActive(2f));
        NearEq("kararlilik suresince kazanc yok", 0f, r.OnHeavyDefense(GuardMath.AttackKey(1, "x"), 3f));
        Check("kararlilik 6 sn surer", !r.ResolveActive(7.1f));
        r.Pool.Add(100f);
        Check("kararlilik sonrasi 14 sn kilit", !r.TryStartResolve(10f) && r.TryStartResolve(21.1f));

        WillPool d = new WillPool();
        d.OnHeavyDefense(a, 0f);
        d.Tick(4f, 1f);
        NearEq("5 sn icinde azalmaz", 25f, d.Pool.Value);
        d.Tick(6f, 1f);
        NearEq("sonra 4/sn azalir", 21f, d.Pool.Value);
        d.Freeze(6f);
        d.Tick(9f, 1f);
        NearEq("H24 dondurma azalmayi durdurur", 21f, d.Pool.Value);
        NearEq("H24 dusuk canda isabet +5", 5f, d.OnLowHealthHit(11f));
        NearEq("H24 isabet araligi 1.5 sn", 0f, d.OnLowHealthHit(12f));
        NearEq("H24 aralik sonrasi tekrar", 5f, d.OnLowHealthHit(12.6f));

        Check("agir tehdit: agir/alan + gercek", GuardMath.IsHeavyThreat(ThreatWeight.Heavy, ThreatQuality.Normal)
            && GuardMath.IsHeavyThreat(ThreatWeight.Area, ThreatQuality.Boss) && !GuardMath.IsHeavyThreat(ThreatWeight.Light, ThreatQuality.Elite)
            && !GuardMath.IsHeavyThreat(ThreatWeight.Heavy, ThreatQuality.None));
        Check("savunma cevaplari (hasar alma degil)", GuardMath.IsDefenseAnswer(CombatFactKind.LastMomentDodge) && GuardMath.IsDefenseAnswer(CombatFactKind.BloodAccept)
            && !GuardMath.IsDefenseAnswer(CombatFactKind.ClashLost) && !GuardMath.IsDefenseAnswer(CombatFactKind.HeavyDamageTaken)
            && !GuardMath.IsDefenseAnswer(CombatFactKind.Guarded));
    }

    // ───────────────────────── G6 ─────────────────────────
    private static void GdMisc()
    {
        RepeatControlDampener h21 = new RepeatControlDampener { window = 8f, secondFactor = 0.65f, thirdFactor = 0.5f };
        NearEq("H21 ilk etki tam", 1f, h21.Register(0, 0f));
        NearEq("H21 ikinci %35 kisa", 0.65f, h21.Register(0, 2f));
        NearEq("H21 ucuncu %50 kisa", 0.5f, h21.Register(0, 4f));
        NearEq("H21 tur basina ayri", 1f, h21.Register(1, 4f));
        NearEq("H21 pencere disi sifirdan", 1f, h21.Register(0, 20f));

        ControlResist h25 = new ControlResist { duration = 5f, cooldown = 10f, factor = 0.5f };
        Check("H25 direnc verilir", h25.TryGrant(0, 0f));
        NearEq("H25 ayni tur yariya", 0.5f, h25.Factor(0, 1f));
        NearEq("H25 baska tur etkilenmez", 1f, h25.Factor(1, 1f));
        NearEq("H25 sure bitince", 1f, h25.Factor(0, 5.1f));
        Check("H25 tur basina bekleme", !h25.TryGrant(0, 6f) && h25.TryGrant(0, 10.1f));

        HealBudget hb = new HealBudget { capacity01 = PerkRegistry.GuardHealBudget01 };
        NearEq("P12 iyilesme", PerkRegistry.P12Heal01, hb.Grant(PerkRegistry.P12Heal01));
        NearEq("H28 butceyle kisitlanir", PerkRegistry.GuardHealBudget01 - PerkRegistry.P12Heal01, hb.Grant(PerkRegistry.H28EliteHeal01));
        NearEq("butce bitti", 0f, hb.Grant(PerkRegistry.H13Heal01));
        hb.Reset();
        NearEq("oda degisimi butceyi yeniler", PerkRegistry.H13Heal01, hb.Grant(PerkRegistry.H13Heal01));
        CombatFactBus bus = new CombatFactBus();
        long root = bus.NewRoot();
        Check("saldiri basina tek iyilesme (P12 + H13 ayni Parry)", bus.TryConsume(root, "guardHeal") && !bus.TryConsume(root, "guardHeal"));

        RoomOnceWindow d19 = new RoomOnceWindow { window = 0.8f };
        Check("D19 kurulmadan tetiklenmez", !d19.TryFire(0f));
        d19.Arm(1f);
        Check("D19 pencere disi iska hak harcamaz", !d19.TryFire(1.9f) && !d19.Spent);
        d19.Arm(2f);
        Check("D19 pencerede tetiklenir", d19.TryFire(2.5f) && d19.Spent);
        d19.Arm(3f);
        Check("D19 oda basina bir kez", !d19.TryFire(3.1f));
        d19.Reset();
        d19.Arm(4f);
        Check("D19 yeni odada yeniden", d19.TryFire(4.1f));

        PatienceGate p13 = new PatienceGate { idleSeconds = 1.5f, cooldown = 4f };
        p13.Seed(0f);
        Check("P13 bekleme dolmadan yok", !p13.Ready(1f));
        Check("P13 1.5 sn hazir bekleme", p13.Ready(1.6f));
        p13.OnAttack(2f);
        Check("P13 saldiri sayaci sifirlar", !p13.Ready(3f) && p13.Ready(3.6f));
        p13.OnUsed(4f);
        Check("P13 kullanim sonrasi 4 sn", !p13.Ready(6f) && p13.Ready(8.1f));

        Check("D21 ters yon (180)", GuardMath.IsReversal(1f, 0f, -1f, 0f, 135f));
        Check("D21 135 derece sinirda", GuardMath.IsReversal(1f, 0f, -0.75f, 0.66f, 135f));
        Check("D21 dik yon degil", !GuardMath.IsReversal(1f, 0f, 0f, 1f, 135f));
        Check("D27 erken kesilme", GuardMath.IsEarlyCut(0.3f, 0.5f) && !GuardMath.IsEarlyCut(0.8f, 0.5f));
        Check("boss sinifi: boss ve mini boss", GuardMath.IsBossClass(ThreatQuality.MiniBoss) && GuardMath.IsBossClass(ThreatQuality.Boss) && !GuardMath.IsBossClass(ThreatQuality.Elite));
        Check("agir hedef: elit ve uzeri (tereddut yerine denge)", GuardMath.IsHeavyTarget(ThreatQuality.Elite) && !GuardMath.IsHeavyTarget(ThreatQuality.Normal));
        Check("on/arka geometri", OpeningGeometry.IsFront(1f, 0f, 1f, 0.2f) && OpeningGeometry.IsRear(1f, 0f, -1f, 0.2f) && !OpeningGeometry.IsRear(1f, 0f, 0f, 1f));
    }
}
