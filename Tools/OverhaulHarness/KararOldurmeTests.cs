using System;
using System.Collections.Generic;

// Son kullanici kararlari (Docs/design/kaynak-kod-inceleme-son-kararlar-2026-12-09.md): K08.1 Ors Donusu duvari,
// K08.2 dolayli oldurme odulu, K34 oldurme sahipligi. Saf kurallar burada; hasar yolu, ganimet, Tempo abonesi ve kayit
// sirasi Unity Play Mode senaryolarindadir (AstralGameplayPlaytest: kOldurme:*).
public static partial class Program
{
    private static void KararOldurmeGroups()
    {
        Group("K-Oldurme K34 sahiplik: oyuncu, yoldas, cevre, sahipsiz", KararOldurmeSahiplik);
        Group("K-Oldurme K08.2 odul ve tetik ayri politikalar", KararOldurmeOdulTetik);
        Group("K-Oldurme K08.2 tekil cozum: dusman basina bir odul", KararOldurmeTekil);
        Group("K-Oldurme K08.2 XP: Kill satirlari, ayni tutar, zincirde katlanmaz", KararOldurmeXp);
        Group("K-Oldurme K08.2 olgu siniflari: saldiri, savunma ya da hata degil", KararOldurmeSinif);
        Group("K-Oldurme K08.2 iletim koku: yan etki hangi eylemden", KararOldurmeIletimKoku);
        Group("K-Oldurme K08.1 Ors Donusu duvar sersemletmesi", KararOldurmeOrsDuvar);
    }

    private static void KararOldurmeSahiplik()
    {
        Eq("oyuncunun kendi saldirisi", DamageOwner.Player, KillCreditRules.OwnerOf(DamageOwner.None, true, false, false));
        Eq("kaynagi oyuncu nesnesi olan ikincil etki", DamageOwner.Player, KillCreditRules.OwnerOf(DamageOwner.None, false, true, false));
        Eq("yoldasin darbesi", DamageOwner.Companion, KillCreditRules.OwnerOf(DamageOwner.None, false, false, true));
        Eq("kaynaksiz hasar sahipsiz", DamageOwner.None, KillCreditRules.OwnerOf(DamageOwner.None, false, false, false));
        Eq("acik bildirilen cevre sahibi kaynaktan once", DamageOwner.PlayerEnvironment,
            KillCreditRules.OwnerOf(DamageOwner.PlayerEnvironment, false, false, false));
        Eq("oyuncu saldirisi yoldas kaynagindan once", DamageOwner.Player, KillCreditRules.OwnerOf(DamageOwner.None, true, false, true));

        Eq("oyuncunun birincil oldurucu darbesi dogrudan", KillCreditKind.Direct, KillCreditRules.CreditOf(DamageOwner.Player, false));
        Eq("oyuncunun ikincil hasari dolayli", KillCreditKind.Indirect, KillCreditRules.CreditOf(DamageOwner.Player, true));
        Eq("tetiklenen cevre tehlikesi", KillCreditKind.Environment, KillCreditRules.CreditOf(DamageOwner.PlayerEnvironment, true));
        Eq("yoldas destekli", KillCreditKind.Companion, KillCreditRules.CreditOf(DamageOwner.Companion, true));
        Eq("yoldas birincil yoldan vursa da yoldas destekli", KillCreditKind.Companion, KillCreditRules.CreditOf(DamageOwner.Companion, false));
        Eq("dusmanin kendiliginden olumu", KillCreditKind.None, KillCreditRules.CreditOf(DamageOwner.None, true));
        Eq("sahipsiz birincil hasar da yazilmaz", KillCreditKind.None, KillCreditRules.CreditOf(DamageOwner.None, false));

        Check("sahipli hasar ganimet dokunmasidir", KillCreditRules.OwnerTouches(DamageOwner.Player)
            && KillCreditRules.OwnerTouches(DamageOwner.Companion) && KillCreditRules.OwnerTouches(DamageOwner.PlayerEnvironment));
        Check("sahipsiz hasar dokunma degil", !KillCreditRules.OwnerTouches(DamageOwner.None));
    }

    private static void KararOldurmeOdulTetik()
    {
        foreach (KillCreditKind k in new[] { KillCreditKind.Direct, KillCreditKind.Indirect, KillCreditKind.Environment, KillCreditKind.Companion })
        {
            Check("oyuncuya yazilan olum odul bekletir: " + k, KillCreditRules.PendsKillReward(k, true));
            Check("olu oyuncuya odul yok: " + k, !KillCreditRules.PendsKillReward(k, false));
        }
        Check("sahipsiz olum odul vermez", !KillCreditRules.PendsKillReward(KillCreditKind.None, true));
        Check("tetik yalniz Kill olgusunda yetkili", KillCreditRules.AuthorizesKillTriggers(CombatFactKind.Kill));
        Check("dolayli oldurme olgusu tetik yetkisi vermez", !KillCreditRules.AuthorizesKillTriggers(CombatFactKind.IndirectKill));
        Check("isabet ve infaz oldurme tetigi degil", !KillCreditRules.AuthorizesKillTriggers(CombatFactKind.HitLanded)
            && !KillCreditRules.AuthorizesKillTriggers(CombatFactKind.Execution));

        Check("odul aboneleri iki olguyu da oldurme odulu okur", KillCreditRules.IsKillReward(CombatFactKind.Kill)
            && KillCreditRules.IsKillReward(CombatFactKind.IndirectKill));
        Check("isabet, kirilma ve infaz oldurme odulu degil", !KillCreditRules.IsKillReward(CombatFactKind.HitLanded)
            && !KillCreditRules.IsKillReward(CombatFactKind.BalanceBroken) && !KillCreditRules.IsKillReward(CombatFactKind.Execution));
        // Kare ici olay anahtari: ayni kaynak + ayni tur tek olay; ayri kaynak ya da ayri tur ayri olay.
        Eq("ayni kaynak, ayni tur: tek olay", KillCreditRules.FrameEventKey(41, KillCreditKind.Indirect), KillCreditRules.FrameEventKey(41, KillCreditKind.Indirect));
        Check("ayri kaynak ayri olay (yoldas ile arena nesnesi ayni karede)",
            KillCreditRules.FrameEventKey(41, KillCreditKind.Companion) != KillCreditRules.FrameEventKey(42, KillCreditKind.Environment));
        Check("ayni kaynagin ayri turu ayri olay", KillCreditRules.FrameEventKey(41, KillCreditKind.Indirect) != KillCreditRules.FrameEventKey(41, KillCreditKind.Direct));
        Check("kaynaksiz (0) ve negatif kimlik carpismaz", KillCreditRules.FrameEventKey(0, KillCreditKind.Environment) != KillCreditRules.FrameEventKey(-1, KillCreditKind.Environment)
            && KillCreditRules.FrameEventKey(-7, KillCreditKind.Indirect) != KillCreditRules.FrameEventKey(7, KillCreditKind.Indirect));
        Eq("XP satiri: dolayli oldurme Kill satirlarini kullanir", CombatFactKind.Kill, KillCreditRules.XpSourceKind(CombatFactKind.IndirectKill));
        Eq("XP satiri: diger olgular kendi satiri", CombatFactKind.Parry, KillCreditRules.XpSourceKind(CombatFactKind.Parry));
    }

    private static PendingIndirectKill KoPending(int enemy, long root = 0, KillCreditKind credit = KillCreditKind.Indirect)
    {
        return new PendingIndirectKill { enemyId = enemy, rootId = root, credit = credit, quality = ThreatQuality.Normal };
    }

    private static void KararOldurmeTekil()
    {
        var led = new IndirectKillLedger();
        var got = new List<PendingIndirectKill>();
        Check("kimliksiz dusman kaydedilmez", !led.Note(KoPending(0)) && led.PendingCount == 0);
        Check("ilk kayit alinir", led.Note(KoPending(7, 100)) && led.PendingCount == 1);
        Check("ayni dusman ikinci kez kaydedilmez (ayni karede iki hasar sonucu)", !led.Note(KoPending(7, 200)) && led.PendingCount == 1);
        led.Drain(got);
        Check("kare sonu bir kez verir", got.Count == 1 && got[0].enemyId == 7 && got[0].rootId == 100 && led.PendingCount == 0);
        Check("odullenen dusman yeniden odullenmez", !led.Note(KoPending(7, 300)));
        got.Clear(); led.Drain(got);
        Eq("ikinci bosaltma bos", 0, got.Count);

        // Ayni karede oyuncunun Kill olgusu geldi: olum dogrudandir, dolayli odul iptal.
        led = new IndirectKillLedger(); got.Clear();
        led.Note(KoPending(11, 50));
        led.Note(KoPending(12, 50));
        led.NoteDirectKill(11);
        led.Drain(got);
        Check("Kill olgusu gelen dusmanin dolayli odulu iptal", got.Count == 1 && got[0].enemyId == 12);
        Check("Kill ile odullenen dusman sonradan dolayli odul almaz", !led.Note(KoPending(11, 60)));

        // Kill once, dolayli olum kaydi sonra (siralama ters): yine tek odul.
        led = new IndirectKillLedger(); got.Clear();
        led.NoteDirectKill(21);
        Check("once Kill: sonraki dolayli kayit reddedilir", !led.Note(KoPending(21, 70)) && led.PendingCount == 0);

        // Zincirleme olum: ayni kokten uc dusman, her biri bir kez; sira korunur.
        led = new IndirectKillLedger(); got.Clear();
        led.Note(KoPending(31, 900)); led.Note(KoPending(32, 900)); led.Note(KoPending(33, 900)); led.Note(KoPending(32, 900));
        led.Drain(got);
        Check("zincirde her dusman bir kez, sirayla", got.Count == 3 && got[0].enemyId == 31 && got[1].enemyId == 32 && got[2].enemyId == 33);

        // Yeni karsilasma: hafiza silinir (kimlikler yeniden kullanilmaz ama bekleyen odul tasinmaz).
        led.Note(KoPending(41, 1));
        led.Reset();
        got.Clear(); led.Drain(got);
        Check("sifirlama bekleyeni dusurur", got.Count == 0 && led.PendingCount == 0);
        Check("sifirlamadan sonra hafiza bos", led.Note(KoPending(31, 2)));
    }

    private static CombatFact KoFact(CombatFactKind kind, long root, int enemy, int depth = 0, ThreatQuality q = ThreatQuality.Normal)
    {
        return new CombatFact { kind = kind, rootId = root, enemyId = enemy, depth = depth, quality = q };
    }

    private static void KararOldurmeXp()
    {
        SkillTreeRules rules = new SkillTreeRules();

        var sKill = new SkillTreeSaveState(); var lKill = new SkillXpLedger(sKill);
        lKill.Handle(KoFact(CombatFactKind.Kill, 9001, 3), SkillFormKind.None, 2);
        int killXp = rules.GetXp(sKill, SkillTreeIds.Overdrive);
        Check("taban: Kill T2'de Overdrive XP'si verir", killXp > 0, "xp=" + killXp);

        var s = new SkillTreeSaveState(); var l = new SkillXpLedger(s);
        int touched = l.Handle(KoFact(CombatFactKind.IndirectKill, 9002, 3), SkillFormKind.None, 2);
        Eq("dolayli oldurme ayni XP (yeni tutar yok)", killXp, rules.GetXp(s, SkillTreeIds.Overdrive));
        Check("yalniz oldurme satirinin agaci dokunuldu", touched == 1, "touched=" + touched);
        foreach (string tree in new[] { SkillTreeIds.Parry, SkillTreeIds.Dash })
            Eq("dolayli oldurme baska agaca XP yazmaz: " + tree, 0, rules.GetXp(s, tree));
        Eq("form havuzuna XP yazmaz", 0, s.formPool.xp);

        // Kademe sarti aynen: T2 altinda Kill de dolayli oldurme de XP vermez.
        var sLow = new SkillTreeSaveState(); var lLow = new SkillXpLedger(sLow);
        lLow.Handle(KoFact(CombatFactKind.IndirectKill, 9003, 3), SkillFormKind.None, 1);
        var sLowK = new SkillTreeSaveState(); var lLowK = new SkillXpLedger(sLowK);
        lLowK.Handle(KoFact(CombatFactKind.Kill, 9003, 3), SkillFormKind.None, 1);
        Eq("kademe sarti Kill ile ayni (T1)", rules.GetXp(sLowK, SkillTreeIds.Overdrive), rules.GetXp(sLow, SkillTreeIds.Overdrive));
        Eq("T1'de dolayli oldurme XP'si yok", 0, rules.GetXp(sLow, SkillTreeIds.Overdrive));

        // Ayni kok (tek oyuncu eylemi) zinciri: uc dusman, oldurme XP'si bir kez (dogrudan coklu oldurmeyle ayni kural).
        var sChain = new SkillTreeSaveState(); var lChain = new SkillXpLedger(sChain);
        for (int e = 1; e <= 3; e++) lChain.Handle(KoFact(CombatFactKind.IndirectKill, 9100, e), SkillFormKind.None, 2);
        Eq("tek kokte zincir oldurme XP'sini katlamaz", killXp, rules.GetXp(sChain, SkillTreeIds.Overdrive));
        var sSwing = new SkillTreeSaveState(); var lSwing = new SkillXpLedger(sSwing);
        for (int e = 1; e <= 3; e++) lSwing.Handle(KoFact(CombatFactKind.Kill, 9101, e), SkillFormKind.None, 2);
        Eq("dogrudan coklu oldurmeyle ayni sonuc", rules.GetXp(sSwing, SkillTreeIds.Overdrive), rules.GetXp(sChain, SkillTreeIds.Overdrive));

        // Ayni kokte Kill + dolayli oldurme (Son Soz patlamasi): toplam yine tek oldurme XP'si.
        var sMix = new SkillTreeSaveState(); var lMix = new SkillXpLedger(sMix);
        lMix.Handle(KoFact(CombatFactKind.Kill, 9200, 1), SkillFormKind.None, 2);
        lMix.Handle(KoFact(CombatFactKind.IndirectKill, 9200, 2), SkillFormKind.None, 2);
        lMix.Handle(KoFact(CombatFactKind.IndirectKill, 9200, 3), SkillFormKind.None, 2);
        Eq("Kill + ayni kokten dolayli olumler: mukerrer XP yok", killXp, rules.GetXp(sMix, SkillTreeIds.Overdrive));

        // Ayri olaylar (ayri kok) ayri odullenir: odul kaybolmaz.
        var sTwo = new SkillTreeSaveState(); var lTwo = new SkillXpLedger(sTwo);
        lTwo.Handle(KoFact(CombatFactKind.IndirectKill, 9300, 1), SkillFormKind.None, 2);
        lTwo.Handle(KoFact(CombatFactKind.IndirectKill, 9301, 2), SkillFormKind.None, 2);
        Check("ayri olaylarin olumleri ayri XP verir", rules.GetXp(sTwo, SkillTreeIds.Overdrive) > killXp,
            "xp=" + rules.GetXp(sTwo, SkillTreeIds.Overdrive));

        // Ikincil (depth > 0) dolayli oldurme olgusu XP vermez; tehditsiz dusman (egitim kuklasi) XP vermez.
        var sDepth = new SkillTreeSaveState(); var lDepth = new SkillXpLedger(sDepth);
        lDepth.Handle(KoFact(CombatFactKind.IndirectKill, 9400, 1, depth: 1), SkillFormKind.None, 2);
        Eq("ikincil derinlikte XP yok", 0, rules.GetXp(sDepth, SkillTreeIds.Overdrive));
        var sDummy = new SkillTreeSaveState(); var lDummy = new SkillXpLedger(sDummy);
        lDummy.Handle(KoFact(CombatFactKind.IndirectKill, 9401, 1, q: ThreatQuality.None), SkillFormKind.None, 2);
        var sDummyK = new SkillTreeSaveState(); var lDummyK = new SkillXpLedger(sDummyK);
        lDummyK.Handle(KoFact(CombatFactKind.Kill, 9401, 1, q: ThreatQuality.None), SkillFormKind.None, 2);
        Eq("tehditsiz dusmanda Kill ile ayni sonuc", rules.GetXp(sDummyK, SkillTreeIds.Overdrive), rules.GetXp(sDummy, SkillTreeIds.Overdrive));

        // Yogunluk carpani (kucultulen dalga) dolayli oldurmede de oda payini tasir.
        var sD = new SkillTreeSaveState(); var lD = new SkillXpLedger(sD);
        lD.KillXpScale = f => 2f;
        lD.Handle(KoFact(CombatFactKind.IndirectKill, 9500, 1), SkillFormKind.None, 2);
        Eq("yogunluk carpani dolayli oldurmede de uygulanir", killXp * 2, rules.GetXp(sD, SkillTreeIds.Overdrive));

        // Rapor: dolayli oldurme ayri sayilir, Kill sayisina karismaz.
        SkillRunReport rep = lMix.BuildReport();
        int kills = 0, indirect = 0;
        foreach (FactKindCount c in rep.kindCounts)
        {
            if (c.kind == CombatFactKind.Kill) kills = c.count;
            if (c.kind == CombatFactKind.IndirectKill) indirect = c.count;
        }
        Check("rapor: 1 oldurme + 2 dolayli oldurme ayri", kills == 1 && indirect == 2, kills + "/" + indirect);
    }

    private static void KararOldurmeSinif()
    {
        CombatFactKind k = CombatFactKind.IndirectKill;
        Eq("olgu numarasi sabit (saldiri bandinda bos yer)", 23, (int)k);
        Check("savunma basarisi degil", !CombatFact.IsDefenseSuccess(k));
        Check("hata degil", !CombatFact.IsMistake(k));
        Check("notr savunma degil", !CombatFact.IsNeutralDefense(k));
        Check("genel butce ilerlemesi listesinde degil (odulu Tempo abonesindeki acik daldadir)",
            !CombatFact.CountsAsBudgetProgress(KoFact(k, 1, 1)));
        Check("baski kirilmasi degil", !CombatFact.CountsAsPressureProgress(KoFact(k, 1, 1)));
        Eq("kosu raporu etiketi", "Dolaylı öldürme", RunReportBuilder.LabelFor(k));
        Eq("skill tree olgu adi", "dolaylı öldürme", SkillTreeUiText.FactName(k));
        Check("Kill etiketi degismedi", RunReportBuilder.LabelFor(CombatFactKind.Kill) == "Öldürme");
    }

    private static void KararOldurmeIletimKoku()
    {
        var bus = new CombatFactBus();
        Eq("iletim disinda kok yok", 0L, bus.DispatchRoot);
        long seenOuter = -1, seenInner = -1, afterNested = -1;
        long rootA = bus.NewRoot(), rootB = bus.NewRoot();
        bool nested = false;
        bus.OnFact += f =>
        {
            if (f.rootId == rootA)
            {
                seenOuter = bus.DispatchRoot;
                if (!nested)
                {
                    nested = true;
                    // Isleyicinin icinden yayim: kuyruga girer, kendi koku ile iletilir.
                    bus.Publish(new CombatFact { kind = CombatFactKind.HitLanded, rootId = rootB, depth = 0 });
                    afterNested = bus.DispatchRoot;
                }
            }
            else if (f.rootId == rootB) seenInner = bus.DispatchRoot;
        };
        bus.Publish(new CombatFact { kind = CombatFactKind.Kill, rootId = rootA, depth = 0 });
        Eq("isleyici kendi olgusunun kokunu gorur", rootA, seenOuter);
        Eq("ic yayimdan sonra dis kok geri gelir", rootA, afterNested);
        Eq("sonraki olgu kendi kokuyle iletilir", rootB, seenInner);
        Eq("iletim bitince kok sifirlanir", 0L, bus.DispatchRoot);

        // Isleyici hata atsa da kok sizmaz.
        var bus2 = new CombatFactBus();
        bus2.OnFact += f => { throw new InvalidOperationException("test"); };
        try { bus2.Publish(new CombatFact { kind = CombatFactKind.Kill, rootId = bus2.NewRoot() }); } catch (InvalidOperationException) { }
        Eq("hatadan sonra kok sifir", 0L, bus2.DispatchRoot);
    }

    private static void KararOldurmeOrsDuvar()
    {
        Eq("duvar hasari ikincil yolda kalir", EffectDamageRoute.Secondary, EffectDamagePolicy.RouteOf(EffectDamageId.OrsDonusuDuvar));
        float s = EffectDamagePolicy.OrsWallStunSeconds;
        NearEq("oneri: 0,4 sn", 0.4f, s);
        // Mevcut tepki sureleri (kaynak: EnemyDefenseController isabet sendelemesi 0,2 / agir 0,28; EnemyBase.Stun gercek
        // sersemleme esigi 0,25; EnemyBrain.AcceptStun super zirh reddi 0,9; Ikinci Golge 0,5; Ors carpma 0,8).
        Check("agir isabet sendelemesinden uzun (duvar okunur)", s > 0.28f);
        Check("gercek sersemleme (acik tehdidi kapatir)", s >= 0.25f);
        Check("en kisa armagan sersemletmesinden kisa", s < 0.5f);
        Check("ayni armaganin carpma sersemletmesinden kisa", s < 0.8f);
        Check("super zirhli taahhut onu reddeder (0,9 sn alti)", s < 0.9f);
        NearEq("sag kalan, boss olmayan dusman sersemler", s, EffectDamagePolicy.OrsWallStun(true, false));
        NearEq("duvarda olen dusmana sersemletme yok", 0f, EffectDamagePolicy.OrsWallStun(false, false));
        NearEq("itilemeyen govde (Boss, MiniBoss) sersemlemez", 0f, EffectDamagePolicy.OrsWallStun(true, true));
        NearEq("itilemeyen ve olen: yine yok", 0f, EffectDamagePolicy.OrsWallStun(false, true));
        // Mantik acigi (2026-12-09): itilemeyen govde yerinden oynamadigi icin "duvara carpti" sayiliyordu.
        Check("itilen ve yolu kesilen dusman duvar hasari alir", EffectDamagePolicy.OrsWallApplies(0.4f, false));
        Check("itilen ve yolu acik dusman duvar hasari almaz", !EffectDamagePolicy.OrsWallApplies(2.5f, false));
        Check("esik: tam 1,6 m yol acik sayilir", !EffectDamagePolicy.OrsWallApplies(EffectDamagePolicy.OrsWallBlockedMeters, false));
        Check("itilemeyen govde (Boss, MiniBoss) duvarsiz duvar hasari almaz", !EffectDamagePolicy.OrsWallApplies(0f, true));
        Check("itilemeyen govde hic ilerlemese de almaz", !EffectDamagePolicy.OrsWallApplies(0.05f, true));
    }
}
