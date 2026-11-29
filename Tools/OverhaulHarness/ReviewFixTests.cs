using System;
using System.Collections.Generic;

// Dis inceleme (Codex, e6986fd..ca1e4be) bulgularinin saf koddaki duzeltmeleri. Numaralar inceleme maddeleridir.
public static partial class Program
{
    private static void ReviewFixGroups()
    {
        Group("R3 Kanli Kabul: tek tehdit tek hasar", RvBloodAcceptOnce);
        Group("R5 sahip iptali havadaki mermiyi kapatmaz", RvOwnerExpiryProjectile);
        Group("R6 yansima: kok basina butce yenileme siniri", RvPerRootRefill);
        Group("R2 kesilme olayi (Interrupt) isaretli", RvInterruptFlag);
        Group("R8 takas icin ertelenmis hasar", RvDeferredHit);
        Group("R9 Parry penceresi toplam tavan", RvParryWindowCap);
        Group("R10 uzamsal iska son an kacinmasi", RvSpatialMiss);
        Group("R13 kademe olgusu tekil", RvTierFacts);
        Group("R14 skill tree yukleme dogrulamasi", RvStateValidation);
    }

    private static void RvBloodAcceptOnce()
    {
        ThreatLedger l = new ThreatLedger();
        int id = l.Issue(ThreatInfo.Melee(7, ThreatWeight.Light, ThreatQuality.Boss, "dash"), 0f, 0.5f);
        ThreatResolution res = l.Defend(id, ThreatOutcome.BloodAccepted, 0.5f);
        Check("Kanli Kabul ilk cozum", res.first && res.defended);
        Check("ilk temas hasar verir", l.RegisterHit(id, 0.5f));
        Check("suren temas (0,25 sn sonra) ikinci hasar vermez", !l.RegisterHit(id, 0.75f));
        Check("hasar korumasi bittikten sonra da (0,5 sn) vermez", !l.RegisterHit(id, 1.0f));
        Eq("sonuc Kanli Kabul kalir", ThreatOutcome.BloodAccepted, l.Get(id).outcome);
    }

    private static void RvOwnerExpiryProjectile()
    {
        ThreatLedger l = new ThreatLedger();
        int melee = l.Issue(ThreatInfo.Melee(5, ThreatWeight.Light, ThreatQuality.Normal, "cleave"), 0f, 0.4f);
        ThreatInfo pi = new ThreatInfo { ownerId = 5, weight = ThreatWeight.Light, quality = ThreatQuality.Normal, parryable = true, dodgeable = true, isProjectile = true };
        int shot = l.Issue(pi, 0f, 0.8f);
        int other = l.Issue(ThreatInfo.Melee(6, ThreatWeight.Light, ThreatQuality.Normal, "cleave"), 0f, 0.4f);

        l.ExpireOwner(5, 0.3f); // atici sersemledi
        Eq("saldiranin yakin dovus tehdidi kapanir", ThreatOutcome.Expired, l.Get(melee).outcome);
        Check("havadaki mermi acik kalir", l.Get(shot).IsOpen);
        Check("baska dusmanin tehdidine dokunulmaz", l.Get(other).IsOpen);
        ThreatResolution res = l.Defend(shot, ThreatOutcome.Parried, 0.6f);
        Check("sersemlemeden sonra mermi Parry'lenir (ilk cozum)", res.first && res.defended);

        // Mermi tehdidi kendi yasam dongusuyle kapanir: darbe anindan sonra Sweep.
        int shot2 = l.Issue(pi, 1f, 1.2f);
        l.ExpireOwner(5, 1.1f);
        l.Sweep(1.2f + l.expireAfterHitSeconds + 0.01f);
        Eq("mermi darbe anindan sonra Sweep ile dolar", ThreatOutcome.Expired, l.Get(shot2).outcome);
    }

    private static void RvPerRootRefill()
    {
        TempoEconomyRules rules = new TempoEconomyRules();
        DefenseBudget b = new DefenseBudget(rules);
        // Butceyi bosalt ki yenileme gorunsun.
        for (int i = 0; i < 40 && b.Remaining > 0.01f; i++) b.GrantDefense(100f);
        float start = b.Remaining;
        long root = 4242;
        ProgressGrant g1 = b.NotifyProgress(1f, root);   // ilk isabet: tavana kadar
        ProgressGrant g2 = b.NotifyProgress(1f, root);   // delip gecen isabet: ayni kok
        ProgressGrant g3 = b.NotifyProgress(0.5f, root); // bolunme parcasi: ayni kok
        NearEq("ilk isabet olay tavani kadar yeniler", rules.maxRefillPerEvent, g1.refilled);
        NearEq("ayni kokun ikinci isabeti yenilemez", 0f, g2.refilled);
        NearEq("ayni kokun parcasi yenilemez", 0f, g3.refilled);
        NearEq("kok basina toplam = bir olay tavani", start + rules.maxRefillPerEvent, b.Remaining);

        DefenseBudget c = new DefenseBudget(rules);
        for (int i = 0; i < 40 && c.Remaining > 0.01f; i++) c.GrantDefense(100f);
        float small = 0.1f; // 0,1 x 24 = 2,4 < tavan
        ProgressGrant s1 = c.NotifyProgress(small, 9);
        ProgressGrant s2 = c.NotifyProgress(small, 9);
        ProgressGrant s3 = c.NotifyProgress(small, 9);
        ProgressGrant s4 = c.NotifyProgress(small, 9);
        ProgressGrant s5 = c.NotifyProgress(small, 9);
        NearEq("kucuk isabetler kok tavanina kadar toplanir", rules.maxRefillPerEvent, s1.refilled + s2.refilled + s3.refilled + s4.refilled + s5.refilled);
        ProgressGrant other = c.NotifyProgress(small, 10);
        Check("baska kok bagimsiz yeniler", other.refilled > 0f);
        c.ResetEncounter();
        for (int i = 0; i < 40 && c.Remaining > 0.01f; i++) c.GrantDefense(100f);
        Check("karsilasma sifirlaninca kok bellegi temizlenir", c.NotifyProgress(small, 9).refilled > 0f);
        Check("kok 0: sinirsiz eski yol", c.NotifyProgress(1f, 0).refilled > 0f && c.NotifyProgress(1f, 0).refilled > 0f);
    }

    private static void RvInterruptFlag()
    {
        ActionResolver a = new ActionResolver(new ActionRules());
        List<ActionEvent> ev = new List<ActionEvent>();
        ActionDecision d = a.Request(ActionKind.Attack, 0f);
        int serial = a.Begin(ActionSpec.Make(ActionKind.Attack, 0.2f, 0.1f, 0.3f), d, 0f, 0f);
        a.Tick(0.05f);
        a.Interrupt(0.05f);
        a.Drain(ev);
        ActionEvent fin = ev.Find(e => e.finished && e.kind == ActionKind.Attack);
        Check("sendeleme/olum bitisi kesildi + interrupted", fin.finished && fin.cancelled && fin.interrupted && fin.serial == serial);

        // Yasal gecis (hazirlikta Dash) kesme olayi interrupted DEGIL: acik savurus kapanmaz.
        ActionResolver b = new ActionResolver(new ActionRules());
        ActionDecision da = b.Request(ActionKind.Attack, 0f);
        b.Begin(ActionSpec.Make(ActionKind.Attack, 0.3f, 0.1f, 0.3f), da, 0f, 0f);
        ActionDecision dd = b.Request(ActionKind.Dash, 0.02f);
        ev.Clear();
        if (dd.Accepted) b.Begin(ActionSpec.Make(ActionKind.Dash, 0f, 0.2f, 0.1f), dd, 0f, 0.02f);
        b.Drain(ev);
        ActionEvent cancel = ev.Find(e => e.finished && e.kind == ActionKind.Attack);
        Check("yasal gecis kabul edildi", dd.Accepted);
        Check("gecis bitisi kesildi ama interrupted degil", cancel.finished && cancel.cancelled && !cancel.interrupted);
    }

    private static void RvDeferredHit()
    {
        ThreatLedger l = new ThreatLedger();
        ThreatInfo blade = ThreatInfo.Melee(3, ThreatWeight.Light, ThreatQuality.Boss, "lunge");
        int id = l.Issue(blade, 0f, 0.3f);
        ThreatRecord r = l.Get(id);
        Check("islenmis vurus pencere icinde: ertele", l.ShouldDeferHit(r, true, 0.1f));
        Check("vurus yok: erteleme yok", !l.ShouldDeferHit(r, false, 0.1f));
        Check("bicak takas penceresinden gec cikacak: erteleme yok", !l.ShouldDeferHit(r, true, l.tradeGraceSeconds + 0.05f));
        ThreatInfo area = blade; area.clashable = false;
        Check("carpisilamaz tehdit ertelenmez", !l.ShouldDeferHit(l.Get(l.Issue(area, 0f, 0.3f)), true, 0f));
        ThreatInfo shot = blade; shot.isProjectile = true;
        Check("mermi ertelenmez", !l.ShouldDeferHit(l.Get(l.Issue(shot, 0f, 0.3f)), true, 0f));

        // Darbe kaydedildi, hasar ertelendi; pencere icinde carpisma gelirse hasar hic uygulanmaz.
        Check("darbe kaydedilir", l.RegisterHit(id, 0.3f));
        r.deferredDamage = 12f;
        Eq("pencere suruyor: bekle", ThreatLedger.DeferredVerdict.Wait, l.CheckDeferred(id, 0.4f));
        ThreatResolution clash = l.Defend(id, ThreatOutcome.Clashed, 0.45f);
        Check("gec takas carpismasi tehdidi cevirir", clash.first && clash.defended);
        Eq("carpisildi: ertelenmis hasar birakilir", ThreatLedger.DeferredVerdict.Drop, l.CheckDeferred(id, 0.6f));
        Check("geri alinacak can yok (hasar hic uygulanmadi)", r.damageTaken == 0f && r.tempoLost == 0f);

        int id2 = l.Issue(blade, 1f, 1.3f);
        l.RegisterHit(id2, 1.3f);
        l.Get(id2).deferredDamage = 8f;
        Eq("pencere sinirinda hala bekle", ThreatLedger.DeferredVerdict.Wait, l.CheckDeferred(id2, 1.3f + l.tradeGraceSeconds - 0.001f));
        Eq("pencere kapandi, carpisma yok: uygula", ThreatLedger.DeferredVerdict.Apply, l.CheckDeferred(id2, 1.3f + l.tradeGraceSeconds + 0.01f));
        ThreatResolution late = l.Defend(id2, ThreatOutcome.Clashed, 1.3f + l.tradeGraceSeconds + 0.01f);
        Check("pencere disinda carpisma hasari cevirmez", !late.first && !late.defended);
        Eq("ertelenmis hasar yoksa birak", ThreatLedger.DeferredVerdict.Drop, l.CheckDeferred(l.Issue(blade, 2f, 2f), 2.5f));
    }

    private static void RvParryWindowCap()
    {
        const float baseWindow = 0.2f, maxWindow = 0.5f, ext = 0.15f;
        float elapsed = 0f, remaining = baseWindow, timelineActive = baseWindow;
        bool neverShorter = true;
        // Her 0,1 sn bir blok (farkli tehditler): eski kod kalani kisitlardi, pencere sonsuza dek acik kalirdi.
        for (int i = 0; i < 40 && remaining > 0f; i++)
        {
            float before = remaining;
            remaining = ParryWindowMath.ExtendedRemaining(elapsed, remaining, ext, baseWindow, maxWindow);
            if (remaining < before) neverShorter = false;
            timelineActive += remaining - before;   // zaman cizgisine yalniz gercek bitis farki
            elapsed += 0.1f;
            remaining -= 0.1f;
        }
        Check("pencere hic kisalmaz", neverShorter);
        Check("duzenli bloklar pencereyi tavanda kapatir", remaining <= 0f);
        NearEq("toplam acik kalma = acilis + tavan", maxWindow, timelineActive, 1e-4f);
        NearEq("ilk blok tam uzatir", baseWindow + ext, ParryWindowMath.ExtendedRemaining(0f, baseWindow, ext, baseWindow, maxWindow));
        NearEq("tavana yakinken yalniz kalan fark", maxWindow - 0.4f, ParryWindowMath.ExtendedRemaining(0.4f, 0.05f, ext, baseWindow, maxWindow));
        NearEq("tavan pencereden kucukse pencere tavandir", 0.05f, ParryWindowMath.ExtendedRemaining(0.25f, 0.05f, ext, 0.3f, 0.1f));
    }

    private static void RvSpatialMiss()
    {
        // Dusman (0,0), saga nisan, erisim 2, yay 90.
        Check("yay ve erisim icinde", ThreatLedger.InsideAttackArea(0f, 0f, 1f, 0f, 2f, 90f, 1.5f, 0.3f, 0.45f));
        Check("erisim disinda (yaricap icinde olsa da)", !ThreatLedger.InsideAttackArea(0f, 0f, 1f, 0f, 2f, 90f, 2.6f, 0f, 0.45f));
        Check("yayin disinda (dusmanin arkasi)", !ThreatLedger.InsideAttackArea(0f, 0f, 1f, 0f, 2f, 90f, -1f, 0f, 0.45f));
        Check("yayin yaninda, 60 derece", !ThreatLedger.InsideAttackArea(0f, 0f, 1f, 0f, 2f, 90f, 1f, 1.73f, 0.1f));
        Check("yay kenarinda govde payi", ThreatLedger.InsideAttackArea(0f, 0f, 1f, 0f, 2f, 90f, 1.4f, 1.6f, 0.45f));
        Check("alan bilinmiyor (erisim 0): odul yok", !ThreatLedger.InsideAttackArea(0f, 0f, 1f, 0f, 0f, 90f, 0.5f, 0f, 0.45f));
        Check("360 derece alan", ThreatLedger.InsideAttackArea(0f, 0f, 1f, 0f, 2f, 360f, -1.5f, 0f, 0f));
        Check("yonsuz uyari daire sayilir", ThreatLedger.InsideAttackArea(0f, 0f, 0f, 0f, 2f, 45f, 0f, -1.5f, 0f));

        ThreatLedger l = new ThreatLedger();
        int id = l.Issue(ThreatInfo.Melee(1, ThreatWeight.Light, ThreatQuality.Normal, "cleave"), 0f, 0.2f);
        Check("etkin evreye girmemis saldiri cozulmez", !ThreatLedger.SpatialMissResolvable(l.Get(id)));
        l.Get(id).activeStarted = true;
        Check("etkin evreye girdi ve acik: cozulur", ThreatLedger.SpatialMissResolvable(l.Get(id)));
        l.Expire(id, 0.5f);
        Check("iptal edilmis saldiri cozulmez", !ThreatLedger.SpatialMissResolvable(l.Get(id)));
    }

    private static void RvTierFacts()
    {
        Eq("T3->T2 kayip", CombatFactKind.TierDown, TierFacts.KindOf(3, 2));
        Eq("T3->T1 yalniz cokus", CombatFactKind.TierCrash, TierFacts.KindOf(3, 1));
        Eq("T3->T0 yalniz cokus", CombatFactKind.TierCrash, TierFacts.KindOf(3, 0));
        Eq("T1->T2 yukselis", CombatFactKind.TierUp, TierFacts.KindOf(1, 2));
        Eq("degisim yok", CombatFactKind.None, TierFacts.KindOf(2, 2));
        bool exclusive = true;
        for (int a = 0; a <= 3; a++)
            for (int b = 0; b < a; b++)
            {
                CombatFactKind k = TierFacts.KindOf(a, b);
                if (k != CombatFactKind.TierDown && k != CombatFactKind.TierCrash) exclusive = false;
                if ((a - b >= 2) != (k == CombatFactKind.TierCrash)) exclusive = false;
            }
        Check("her dusus tam bir tur (TierDown ya da TierCrash)", exclusive);
    }

    private static void RvStateValidation()
    {
        // Gecerli durum: dogrulama hicbir sey dusurmez.
        SkillTreeSaveState ok = SkState(25);
        SkillTreeRules rules = new SkillTreeRules { ignoreImplementedFlag = true };
        foreach (string id in SkFullBuild(SkillTreeIds.Dash, SkillTreeIds.DashAkinci))
            rules.Unlock(ok, id, SkillFormKind.None, true);
        int before = ok.Book(SkillTreeIds.Dash).unlockedPerkIds.Count;
        ok.Ensure();
        Eq("gecerli kitap korunur", before, ok.Book(SkillTreeIds.Dash).unlockedPerkIds.Count);
        Eq("gecerli kitapta dusurme yok", 0, ok.lastDropped.Count);

        // Bilinmeyen, yinelenen, baska agacin perk'i.
        SkillTreeSaveState s = SkState(25);
        s.Book(SkillTreeIds.Dash).unlockedPerkIds.AddRange(new[] { "D01", "XX99", "D01", "P01", "I06" });
        s.Ensure();
        List<string> dash = s.Book(SkillTreeIds.Dash).unlockedPerkIds;
        Check("bilinmeyen/yinelenen/yanlis agac dusurulur", dash.Count == 1 && dash[0] == "D01", string.Join(",", dash));
        Eq("dort dusurme kaydi", 4, s.lastDropped.Count);

        // Iki uzmanlasmanin Buyuk'u birlikte: aktif uzmanlasma disindaki dusurulur.
        SkillTreeSaveState sp = SkState(25);
        SkillPerkBook pb = sp.Book(SkillTreeIds.Dash);
        pb.unlockedPerkIds.AddRange(new[] { "D01", "D02", "D03", "D14", "D06" });
        pb.activeSpecId = SkillTreeIds.DashAkinci;
        sp.Ensure();
        Check("aktif uzmanlasmanin Buyuk'u kalir", pb.Has("D14"));
        Check("baska uzmanlasmanin Buyuk'u dusurulur", !pb.Has("D06"));

        // Uzmanlasma bos ama Buyuk var: ilk uzmanlasma-kilitli perk'in uzmanlasmasi aktif olur.
        SkillTreeSaveState inf = SkState(25);
        SkillPerkBook ib = inf.Book(SkillTreeIds.Dash);
        ib.unlockedPerkIds.AddRange(new[] { "D01", "D02", "D03", "D06", "D14" });
        inf.Ensure();
        Eq("uzmanlasma ilk Buyuk'tan cikarilir", SkillTreeIds.DashHayalet, ib.activeSpecId);
        Check("cikarilan uzmanlasmanin disi dusurulur", ib.Has("D06") && !ib.Has("D14"));

        // On kosullar: 3 Temel olmadan Buyuk, zincirde atlama, 4 Buyuk olmadan Ustalik.
        SkillTreeSaveState pr = SkState(25);
        SkillPerkBook prb = pr.Book(SkillTreeIds.Dash);
        prb.activeSpecId = SkillTreeIds.DashAkinci;
        prb.unlockedPerkIds.AddRange(new[] { "D01", "D02", "D14", "D16", "D18" });
        pr.Ensure();
        Check("3 Temel yokken Buyuk ve ona bagli her sey dusurulur",
            prb.Has("D01") && prb.Has("D02") && !prb.Has("D14") && !prb.Has("D16") && !prb.Has("D18"), string.Join(",", prb.unlockedPerkIds));

        SkillTreeSaveState ch = SkState(25);
        SkillPerkBook chb = ch.Book(SkillTreeIds.Dash);
        chb.activeSpecId = SkillTreeIds.DashAkinci;
        chb.unlockedPerkIds.AddRange(new[] { "D01", "D02", "D03", "D14", "D16", "D17" });
        ch.Ensure();
        Check("zincirde onceki Buyuk eksikse sonrakiler dusurulur", chb.Has("D14") && !chb.Has("D16") && !chb.Has("D17"), string.Join(",", chb.unlockedPerkIds));

        // Puan asimi: seviye 5, harcama 1+1+1+2+2 = 7 -> en pahali/en son (D15) sonra D14 dusurulur.
        SkillTreeSaveState ov = SkState(5);
        SkillPerkBook ovb = ov.Book(SkillTreeIds.Dash);
        ovb.activeSpecId = SkillTreeIds.DashAkinci;
        ovb.unlockedPerkIds.AddRange(new[] { "D01", "D02", "D03", "D14", "D15" });
        ov.Ensure();
        Check("puan asimi en pahali + en son perk'ten dusurulur", ovb.Has("D14") && !ovb.Has("D15") && ovb.unlockedPerkIds.Count == 4,
            string.Join(",", ovb.unlockedPerkIds));
        Check("harcanan puan seviyeyi asmaz", rules.SpentPoints(ov, SkillTreeIds.Dash) <= 5);

        // Ortak form havuzu: iki formun toplami havuz seviyesini asamaz.
        SkillTreeSaveState fm = SkState(25);
        fm.formPool.level = 3; fm.formPool.xp = SkillXpCurve.XpForLevel(3);
        fm.human.unlockedPerkIds.AddRange(new[] { "H01", "H02" });
        fm.demon.unlockedPerkIds.AddRange(new[] { "I01", "I02" });
        fm.Ensure();
        int formSpent = rules.SpentPoints(fm, SkillTreeIds.Human) + rules.SpentPoints(fm, SkillTreeIds.Demon);
        Check("form havuzu asimi: en son eklenen (I02) dusurulur", formSpent == 3 && !fm.demon.Has("I02") && fm.demon.Has("I01"));

        // Deterministik ve idempotent: ayni bozuk girdi ayni sonucu verir; ikinci Ensure bir sey dusurmez.
        SkillTreeSaveState a1 = SkState(4), a2 = SkState(4);
        string[] bad = { "D14", "D01", "ZZ", "D02", "D06", "D03", "D18", "D04", "D05" };
        a1.Book(SkillTreeIds.Dash).unlockedPerkIds.AddRange(bad);
        a2.Book(SkillTreeIds.Dash).unlockedPerkIds.AddRange(bad);
        a1.Ensure(); a2.Ensure();
        Check("deterministik", string.Join(",", a1.Book(SkillTreeIds.Dash).unlockedPerkIds) == string.Join(",", a2.Book(SkillTreeIds.Dash).unlockedPerkIds)
            && string.Join(",", a1.lastDropped) == string.Join(",", a2.lastDropped));
        Check("bozuk yuklemede dusurme kaydi var", a1.lastDropped.Count > 0);
        a1.Ensure();
        Eq("ikinci Ensure bir sey dusurmez (bir kez gunluk)", 0, a1.lastDropped.Count);
        Check("sonuc kurallara gore gecerli", rules.SpentPoints(a1, SkillTreeIds.Dash) <= 4);
    }
}
