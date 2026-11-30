using System;
using System.Collections.Generic;

// Combat V3 P5 "Clash V3": bes bant (ezici zafer / zafer / dengeli / yenilgi / ezici yenilgi), fiziksel temas girdileri
// (aci ustunlugu, rakip dengesi), rakibe ozgu momentum defteri (karar 2: isaretli -3..+3, kartopu freni, sonme, Parry
// azaltmasi, olumde ve karsilasmada silinme, gercek ardisik saldiriyla zincir), ceza profilleri, Karsilik Gucu kaynak bilesimi
// ve rakip basina tekrar azalmasi, AI momentum puani, darbe hissi hiyerarsisi. Sayilar combat-v3-teknik-plan.md bolum 2-3.
public static partial class Program
{
    static void CombatV3ClashGroups()
    {
        Group("V3-C0 P5 sayilari", V3ClashNumbers);
        Group("V3-C1 Bes bant ve tek cozum", V3ClashBands);
        Group("V3-C2 Temas girdileri ve garanti ezici yok", V3ClashInputs);
        Group("V3-C3 Momentum defteri", V3MomentumLedger);
        Group("V3-C4 Gercek ardisik saldiriyla zincir", V3MomentumChain);
        Group("V3-C5 Clash ceza profilleri", V3ClashPunish);
        Group("V3-C6 Karsilik Gucu kaynak bilesimi", V3CounterComposition);
        Group("V3-C7 AI momentum puani", V3BrainMomentum);
        Group("V3-C8 Darbe hissi hiyerarsisi", V3ClashImpact);
    }

    private static void V3ClashNumbers()
    {
        ClashRules c = new ClashRules();
        Check("bantlar plan tablosu: 1.5 / 1.15 / 0.85 / 0.58", c.overwhelmAt == 1.5f && c.winAbove == 1.15f && c.evenFrom == 0.85f
            && c.crushedBelowV3 == 0.58f);
        ClashMomentumRules m = new ClashMomentumRules();
        Check("momentum: tavan 3, puan basina %8, ezici 2, zafer 1, dengeli 0.25", m.cap == 3f && m.powerPerPoint == 0.08f
            && m.crushingGain == 2f && m.winGain == 1f && m.evenGain == 0.25f);
        Check("sonme: 2.5 sn temassizliktan sonra 0.5/sn, Parry 1 azaltir", m.decayDelay == 2.5f && m.decayPerSecond == 0.5f
            && m.parryReduce == 1f);
        Check("CombatCoreRules momentum alani kod varsayilaniyla", new CombatCoreRules().clashMomentum != null);
    }

    private static void V3ClashBands()
    {
        ClashRules r = new ClashRules();
        Eq("1.5 ezici zafer", ClashBand.Overwhelm, ClashMath.BandOfRatio(r, 1.5f));
        Eq("1.16 zafer", ClashBand.Won, ClashMath.BandOfRatio(r, 1.16f));
        Eq("1.0 dengeli", ClashBand.Even, ClashMath.BandOfRatio(r, 1f));
        Eq("0.7 yenilgi", ClashBand.Lost, ClashMath.BandOfRatio(r, 0.7f));
        Eq("0.5 ezici yenilgi", ClashBand.Crushed, ClashMath.BandOfRatio(r, 0.5f));
        Eq("ezici yenilgi olgusu ClashCrushed", CombatFactKind.ClashCrushed, ClashMath.FactOf(ClashBand.Crushed));
        Eq("yenilgi olgusu ClashLost (tek olgu, cift ceza yok)", CombatFactKind.ClashLost, ClashMath.FactOf(ClashBand.Lost));
        Check("yenilgi ailesi Lost ve Crushed", ClashMath.IsLoss(ClashBand.Lost) && ClashMath.IsLoss(ClashBand.Crushed)
            && !ClashMath.IsLoss(ClashBand.Even) && !ClashMath.IsLoss(ClashBand.Won));
        Check("Crushed Lost'un altinda (>= Even karsilastirmalari gecerli)", ClashBand.Crushed < ClashBand.Lost
            && !(ClashBand.Crushed >= ClashBand.Even));
        Check("ClashCrushed hata bandinda, odul degil", CombatFact.IsMistake(CombatFactKind.ClashCrushed)
            && CombatFact.IsDefenseFailure(CombatFactKind.ClashCrushed) && !CombatFact.IsDefenseSuccess(CombatFactKind.ClashCrushed));

        // Perk denetimi: Celik yolu ezici yenilgiyi yenilgi ailesi sayar (P9 oncesi perk'ler bozulmaz).
        Check("GuardMath ClashCrushed'i Clash olgusu ve ezici yenilgi bandi sayar", GuardMath.IsClashKind(CombatFactKind.ClashCrushed)
            && GuardMath.BandOf(CombatFactKind.ClashCrushed) == ClashBand.Crushed);
        SteelEnergy steel = new SteelEnergy();
        NearEq("Celik: ezici yenilgi yenilgi kadar az enerji, farkli-dusman eki yok", 5f, steel.OnClash(ClashBand.Crushed, 1f, 9, true, 0f));
        Check("Celik dalgasi ezici yenilgide bosalmaz", !steel.TryDischargeWave(ClashBand.Crushed, 0f));

        // Notr girdi (aci 0, denge bilinmiyor, momentum 0) eski oran cozumuyle ayni.
        ClashResolution n = ClashMath.ResolveV3(r, new ClashMomentumRules(), new ClashInput { playerPower = 1.2f, enemyPower = 1f });
        NearEq("notr girdide kaydirma 1", 1f, n.bias);
        Eq("notr girdi Resolve ile ayni", ClashMath.Resolve(r, 1.2f, 1f), n.band);
    }

    private static void V3ClashInputs()
    {
        ClashRules r = new ClashRules();
        ClashMomentumRules mr = new ClashMomentumRules();
        // Momentum: puan basina %8.
        ClashResolution up = ClashMath.ResolveV3(r, mr, new ClashInput { playerPower = 1f, enemyPower = 1f, momentum = 3f });
        NearEq("+3 momentum orani 1.24 kaydirir", 1.24f, up.ratio);
        Eq("+3 momentumla esit guc zafer", ClashBand.Won, up.band);
        ClashResolution down = ClashMath.ResolveV3(r, mr, new ClashInput { playerPower = 1f, enemyPower = 1f, momentum = -3f });
        NearEq("-3 momentum 0.76", 0.76f, down.ratio);
        Eq("rakip lehine -3 ile esit guc yenilgi", ClashBand.Lost, down.band);
        ClashResolution over = ClashMath.ResolveV3(r, mr, new ClashInput { playerPower = 1f, enemyPower = 1f, momentum = 9f });
        NearEq("momentum tavana kirpilir", 1.24f, over.ratio);

        // Aci ustunlugu: oyuncu karsi bicaga dik vuruyor, rakip bicagi oyuncu bicagi boyunca kayiyor.
        float adv = ClashMath.AngleAdvantage(0f, 1f, 1f, 0f, 1f, 0f, 1f, 0f);
        NearEq("kare vuran taraf ustun (+1)", 1f, adv);
        NearEq("simetrik temas notr", 0f, ClashMath.AngleAdvantage(0f, 1f, 1f, 0f, 0f, -1f, -1f, 0f));
        NearEq("hareket bilinmiyorsa notr", 0f, ClashMath.AngleAdvantage(0f, 0f, 1f, 0f, 1f, 0f, 1f, 0f));
        ClashResolution ang = ClashMath.ResolveV3(r, mr, new ClashInput { playerPower = 1f, enemyPower = 1f, angleAdvantage = adv });
        NearEq("aci ustunlugu orani angleSwingV3 kadar artirir", 1f + r.angleSwingV3, ang.ratio);

        // Rakip dengesi: bosalmis denge rakibin gucunu dusurur.
        ClashResolution bal = ClashMath.ResolveV3(r, mr, new ClashInput { playerPower = 1f, enemyPower = 1f, hasEnemyBalance = true, enemyBalance01 = 0f });
        NearEq("dengesi bos rakip: oran 1/(1-0.2)", 1.25f, bal.ratio);
        ClashResolution fullBal = ClashMath.ResolveV3(r, mr, new ClashInput { playerPower = 1f, enemyPower = 1f, hasEnemyBalance = true, enemyBalance01 = 1f });
        NearEq("tam dengeli rakip etkisiz", 1f, fullBal.ratio);

        // Garanti ezici sonuc yok: butun girdiler lehte iken toplam kaydirma maxBiasV3 ile sinirli.
        ClashResolution all = ClashMath.ResolveV3(r, mr, new ClashInput
        {
            playerPower = 1f, enemyPower = 1f, angleAdvantage = 1f, hasEnemyBalance = true, enemyBalance01 = 0f, momentum = 3f
        });
        NearEq("toplam kaydirma tavani 1.35", r.maxBiasV3, all.bias);
        Check("esit gucte butun girdiler lehte olsa da ezici zafer yok", all.band != ClashBand.Overwhelm, "oran=" + all.ratio);
        ClashResolution worst = ClashMath.ResolveV3(r, mr, new ClashInput { playerPower = 1f, enemyPower = 1f, angleAdvantage = -1f, momentum = -3f });
        NearEq("toplam kaydirma tabani 0.7", r.minBiasV3, worst.bias);
        Check("esit gucte butun girdiler aleyhte olsa da ezici yenilgi yok", worst.band != ClashBand.Crushed, "oran=" + worst.ratio);
    }

    private static void V3MomentumLedger()
    {
        ClashMomentumRules mr = new ClashMomentumRules();
        ClashMomentumLedger L = new ClashMomentumLedger(mr);
        const int A = 11, B = 22;
        ClashMomentumStep s = L.RecordClash(A, ClashBand.Won, 1.2f, 1, 0f);
        NearEq("zafer +1", 1f, s.after);
        NearEq("adim oncesi deger saklanir", 0f, s.before);
        s = L.RecordClash(A, ClashBand.Overwhelm, 1.6f, 2, 0.5f);
        NearEq("kartopu freni: +1'den ezici kazanc 2 x (1 - 1/3)", 1f + 2f * (1f - 1f / 3f), s.after);
        float m = s.after;
        s = L.RecordClash(A, ClashBand.Won, 1.2f, 3, 1f);
        NearEq("fren: lehteki kazanc |m|/3 oraninda kuculur", m + 1f * (1f - m / 3f), s.after);
        NearEq("rakibe ozgu: baska rakip etkilenmez", 0f, L.Value(B, 1f));
        float before = L.Value(A, 1f);
        s = L.RecordClash(A, ClashBand.Lost, 0.7f, 4, 1.1f);
        NearEq("aleyhteki sonuc frensiz (-1)", before - 1f, s.after);
        for (int i = 0; i < 6; i++) L.RecordClash(A, ClashBand.Overwhelm, 2f, 10 + i, 1.2f + i * 0.1f);
        Check("ust sinir +3", L.Value(A, 1.8f) <= 3f + 1e-4f && L.Value(A, 1.8f) > 2.5f);

        // Rakip lehine momentum ve fren ayni sekilde.
        ClashMomentumLedger E = new ClashMomentumLedger(mr);
        E.RecordClash(B, ClashBand.Crushed, 0.4f, 1, 0f);
        NearEq("ezici yenilgi -2", -2f, E.Value(B, 0f));
        E.RecordClash(B, ClashBand.Lost, 0.7f, 2, 0.2f);
        NearEq("rakibin kazanci da frenlenir: -2 - 1 x (1 - 2/3)", -2f - (1f - 2f / 3f), E.Value(B, 0.2f));

        // Dengeli: o carpismada zayif kalan taraf kucuk avantaj alir; tam esitlikte sifira dogru.
        ClashMomentumLedger D = new ClashMomentumLedger(mr);
        D.RecordClash(A, ClashBand.Even, 0.9f, 1, 0f);
        NearEq("dengeli, oyuncu zayif: +0.25", 0.25f, D.Value(A, 0f));
        D.RecordClash(B, ClashBand.Even, 1.1f, 1, 0f);
        NearEq("dengeli, rakip zayif: -0.25", -0.25f, D.Value(B, 0f));
        D.RecordClash(A, ClashBand.Even, 1f, 2, 0.1f);
        NearEq("tam esit dengeli sifira ceker", 0f, D.Value(A, 0.1f));

        // Sonme: 2.5 sn temassizlik, sonra 0.5/sn.
        ClashMomentumLedger T = new ClashMomentumLedger(mr);
        T.RecordClash(A, ClashBand.Overwhelm, 2f, 1, 0f);
        NearEq("2.5 sn icinde sonme yok", 2f, T.Value(A, 2.5f));
        NearEq("3.5 sn: 0.5 sondu", 1.5f, T.Value(A, 3.5f));
        NearEq("sifirin otesine gecmez", 0f, T.Value(A, 20f));
        T.RecordClash(B, ClashBand.Crushed, 0.3f, 1, 0f);
        NearEq("negatif de sifira doner", -1.5f, T.Value(B, 3.5f));

        // Oyuncunun Parry'si rakip lehine momentumu azaltir, oyuncu lehine olani degistirmez.
        ClashMomentumLedger P = new ClashMomentumLedger(mr);
        P.RecordClash(A, ClashBand.Crushed, 0.3f, 1, 0f);
        P.OnFact(new CombatFact { kind = CombatFactKind.Parry, enemyId = A, time = 0.5f });
        NearEq("Parry: -2 -> -1", -1f, P.Value(A, 0.5f));
        P.OnFact(new CombatFact { kind = CombatFactKind.Parry, enemyId = A, time = 0.55f, depth = 1 });
        NearEq("ikincil Parry olgusu momentuma dokunmaz", -1f, P.Value(A, 0.55f));
        P.OnFact(new CombatFact { kind = CombatFactKind.PerfectParry, enemyId = A, time = 0.6f });
        P.OnFact(new CombatFact { kind = CombatFactKind.Parry, enemyId = A, time = 0.7f });
        NearEq("Parry sifirin otesine itmez", 0f, P.Value(A, 0.7f));
        P.RecordClash(B, ClashBand.Won, 1.2f, 1, 0f);
        P.OnFact(new CombatFact { kind = CombatFactKind.Parry, enemyId = B, time = 0.5f });
        NearEq("oyuncu lehine momentum Parry ile degismez", 1f, P.Value(B, 0.5f));

        // Olum ve karsilasma.
        P.OnFact(new CombatFact { kind = CombatFactKind.Kill, enemyId = B, time = 1f });
        NearEq("oldurme rakibin kaydini siler", 0f, P.Value(B, 1f));
        P.RecordClash(A, ClashBand.Won, 1.2f, 9, 1f);
        P.Reset();
        Check("karsilasma sifirlamasi butun kayitlari temizler", P.Count == 0 && P.Value(A, 1f) == 0f);
        Check("rakip kimligi 0 yazilmaz", P.RecordClash(0, ClashBand.Won, 1.2f, 1, 0f).after == 0f && P.Count == 0);

        // Sonuc etkisi carpani: yalniz lehine momentumu olan kazanan icin buyur.
        NearEq("oyuncu lehine +2: etki 1 + 0.08 x 2", 1.16f, L.EffectScale(2f, true));
        NearEq("aleyhteyken oyuncunun etkisi buyumez", 1f, L.EffectScale(-2f, true));
        NearEq("rakip lehine -3: rakibin etkisi (oyuncu cezasi) 1.24", 1.24f, L.EffectScale(-3f, false));
    }

    private static void V3MomentumChain()
    {
        ClashMomentumLedger L = new ClashMomentumLedger(new ClashMomentumRules());
        const int A = 5, B = 6;
        Eq("ilk Clash zincir 1", 1, L.RecordClash(A, ClashBand.Won, 1.2f, 100, 0f).chain);
        Eq("ayni saldirinin ikinci temasi zinciri ilerletmez", 1, L.RecordClash(A, ClashBand.Even, 1f, 100, 0.1f).chain);
        Eq("oyuncunun yeni saldirisi zinciri ilerletir", 2, L.RecordClash(A, ClashBand.Won, 1.2f, 101, 0.6f).chain);
        Eq("yeni saldiri, pencere icinde: 3", 3, L.RecordClash(A, ClashBand.Overwhelm, 1.6f, 102, 1.5f).chain);
        Eq("baska rakibin zinciri ayri", 1, L.RecordClash(B, ClashBand.Won, 1.2f, 103, 1.6f).chain);
        Eq("pencere disinda zincir yeniden baslar", 1, L.RecordClash(A, ClashBand.Won, 1.2f, 104, 3f).chain);
        Eq("yenilgi zinciri bozar", 0, L.RecordClash(A, ClashBand.Lost, 0.7f, 105, 3.2f).chain);
        Eq("yenilgiden sonra yeniden 1", 1, L.RecordClash(A, ClashBand.Won, 1.2f, 106, 3.4f).chain);
        Eq("saldiri koku bilinmiyorsa zincir ilerlemez", 1, L.RecordClash(A, ClashBand.Won, 1.2f, 0, 3.6f).chain);
    }

    private static void V3ClashPunish()
    {
        ActionRules r = new ActionRules();
        Check("dengeli: yalniz kilic kisa kilitli, Parry/Gard/Dash serbest", r.punishClashEvenV3.attack > 0f && r.punishClashEvenV3.attack < 0.2f
            && r.punishClashEvenV3.parry == 0f && r.punishClashEvenV3.guard == 0f && r.punishClashEvenV3.dash == 0f);
        ActionResolver a = new ActionResolver(r);
        a.ApplyPunish(r.punishClashEvenV3, 0f);
        Check("dengeli sonrasi Parry ve Dash hemen yasal", a.Evaluate(ActionKind.Parry, 0.01f).Accepted && a.Evaluate(ActionKind.Dash, 0.01f).Accepted);
        Check("dengeli sonrasi saldiri kisa sure kilitli", a.IsLocked(ActionKind.Attack, 0.05f) && !a.IsLocked(ActionKind.Attack, 0.2f));

        a = new ActionResolver(r);
        a.ApplyPunish(r.punishClashLost, 0f);
        Check("yenilgi: saldiri 0.60, Parry 0.25, Dash 0.20", a.IsLocked(ActionKind.Attack, 0.55f) && !a.IsLocked(ActionKind.Attack, 0.65f)
            && a.IsLocked(ActionKind.Parry, 0.2f) && !a.IsLocked(ActionKind.Parry, 0.3f) && !a.IsLocked(ActionKind.Dash, 0.25f));
        a = new ActionResolver(r);
        a.ApplyPunish(r.punishClashCrushed, 0f);
        Check("ezici yenilgi: Parry ve Dash kacislari 0.6 sn kapali", a.IsLocked(ActionKind.Parry, 0.55f) && a.IsLocked(ActionKind.Dash, 0.55f)
            && a.IsLocked(ActionKind.BloodAccept, 0.55f) && a.IsLocked(ActionKind.Attack, 0.95f));

        // Rakip lehine momentum cezayi uzatir, oyuncu lehine olan kisaltmaz (kilit perk/Tempo/iade ile kisalmaz).
        ClashMomentumLedger L = new ClashMomentumLedger(new ClashMomentumRules());
        PunishProfile longer = r.punishClashLost.Scaled(L.EffectScale(-3f, false));
        NearEq("rakip +3 ustunken yenilgi kilidi 0.60 x 1.24", 0.60f * 1.24f, longer.attack);
        PunishProfile same = r.punishClashLost.Scaled(L.EffectScale(3f, false));
        NearEq("oyuncu ustunken yenilgi kilidi kisalmaz", 0.60f, same.attack);
    }

    private static void V3CounterComposition()
    {
        TempoEconomyRules tr = new TempoEconomyRules();

        // Saf Parry: gard baskisi, Parry karsiligi; can hasari payi azaltilmis.
        CounterPower cp = new CounterPower(tr);
        cp.AddDefense(CombatFactKind.PerfectParry, 0f, 1);
        CounterSpend sp = cp.ConsumeSpend();
        NearEq("Perfect Parry harcamasi 1.20", 1.2f, sp.multiplier);
        NearEq("paylar: tamami Parry", 1f, sp.parry01);
        CounterEffect e = CounterComposition.Of(tr, sp);
        NearEq("Parry: gard baskisi 1 + 0.2 x 2", 1.4f, e.guardPressureMult);
        NearEq("Parry: can bonusu 0.2 x 0.6", 0.12f, e.healthBonus);
        Check("Parry baskin: Parry karsiligi, aciklik yok", e.parryCounter && !e.opening && e.stabilityMult == 1f);
        Check("harcamadan sonra havuz bos", cp.Multiplier == 1f && cp.ShareFraction(CounterPower.ShareParry) == 0f);

        // Saf Clash: denge hasari.
        cp = new CounterPower(tr);
        cp.AddDefense(CombatFactKind.ClashWon, 0f, 1);
        e = CounterComposition.Of(tr, cp.ConsumeSpend());
        NearEq("Clash: denge 1 + 0.4 x 1.5", 1.6f, e.stabilityMult);
        Check("Clash: Parry karsiligi degil", !e.parryCounter && e.guardPressureMult == 1f);

        // Saf Dash: aciklik.
        cp = new CounterPower(tr);
        cp.AddDefense(CombatFactKind.LastMomentDodge, 0f, 1);
        e = CounterComposition.Of(tr, cp.ConsumeSpend());
        Check("Dash payi baskin ve yeterli: aciklik", e.opening);
        cp = new CounterPower(tr);
        cp.AddExternal(0.05f, 0f);
        cp.AddDefense(CombatFactKind.Dodge, 0f, 1);
        Check("Dash payi baskin (0.75) ve bonus esigin ustunde: aciklik", CounterComposition.Of(tr, cp.ConsumeSpend()).opening);
        cp = new CounterPower(tr);
        cp.AddExternal(0.05f, 0f);
        Check("Dash payi yoksa aciklik yok", !CounterComposition.Of(tr, cp.ConsumeSpend()).opening);
        cp = new CounterPower(tr);
        cp.AddDefense(CombatFactKind.Parry, 0f, 1);
        cp.AddDefense(CombatFactKind.Dodge, 0f, 2);
        CounterSpend mix = cp.ConsumeSpend();
        NearEq("karisik havuz paylari toplami 1", 1f, mix.parry01 + mix.dash01 + mix.clash01 + mix.blood01 + mix.general01);
        Check("Dash payi 0.6 (0.15 / 0.25): aciklik", CounterComposition.Of(tr, mix).opening);
        Check("Parry payi 0.4: Parry karsiligi degil", !CounterComposition.Of(tr, mix).parryCounter);

        // Kanli Kabul: fiziksel hasar.
        cp = new CounterPower(tr);
        cp.AddDefense(CombatFactKind.BloodAccept, 0f, 1);
        CounterSpend bs = cp.ConsumeSpend();
        NearEq("Kanli Kabul: can bonusu B x 1.4", bs.Bonus * 1.4f, CounterComposition.Of(tr, bs).healthBonus);
        // Eski dis bonus: niteliksiz, tam can hasari.
        cp = new CounterPower(tr);
        cp.AddExternal(0.3f, 0f);
        CounterSpend gs = cp.ConsumeSpend();
        NearEq("dis bonus genel pay: can bonusu B", 0.3f, CounterComposition.Of(tr, gs).healthBonus);
        NearEq("bos havuz etkisiz", 0f, CounterComposition.Of(tr, CounterSpend.None).healthBonus);
        Check("Consume eski davranis: carpan", new CounterPower(tr).Consume() == 1f);

        // Kayip ve sonme bilesimi korur.
        cp = new CounterPower(tr);
        cp.AddDefense(CombatFactKind.Parry, 0f, 1);
        cp.AddDefense(CombatFactKind.ClashWon, 0f, 2);
        float parryShare = cp.ShareFraction(CounterPower.ShareParry);
        cp.OnDamageTaken(false);
        NearEq("hasar kaybi paylari orantili eritir", parryShare, cp.ShareFraction(CounterPower.ShareParry));
        cp.Tick(6f);
        NearEq("sonme paylari orantili eritir", parryShare, cp.ShareFraction(CounterPower.ShareParry));

        // Rakip basina tekrar azalmasi: ayni rakibe karsi Parry ve Clash sirayla da azalir.
        cp = new CounterPower(tr);
        float g1 = cp.AddDefense(CombatFactKind.Parry, 0f, 7);
        float g2 = cp.AddDefense(CombatFactKind.ClashWon, 0.1f, 7);
        NearEq("ilk kazanc tam", tr.counterParry, g1);
        NearEq("ayni rakipten ikinci (farkli aile) x0.7", tr.counterClash * tr.counterEnemyRepeatFalloffV3, g2);
        CounterPower other = new CounterPower(tr);
        other.AddDefense(CombatFactKind.Parry, 0f, 7);
        NearEq("baska rakipten tam kazanc", tr.counterClash, other.AddDefense(CombatFactKind.ClashWon, 0.1f, 8));
        cp = new CounterPower(tr);
        cp.AddDefense(CombatFactKind.Parry, 0f, 7);
        float famRepeat = cp.AddDefense(CombatFactKind.Parry, 0.1f, 7);
        NearEq("ayni rakip + ayni aile: en guclu azalma (aile 0.5)", tr.counterParry * tr.counterRepeatFalloff, famRepeat);
        cp.ConsumeSpend();
        NearEq("harcamadan sonra rakip hafizasi temiz", tr.counterParry, cp.AddDefense(CombatFactKind.Parry, 1f, 7));
        CounterPower viaFact = new CounterPower(tr);
        viaFact.AddDefense(new CombatFact { kind = CombatFactKind.Parry, enemyId = 3, time = 0f });
        NearEq("olgu yolu rakip kimligini tasir (Dash x0.7)", tr.counterDodge * tr.counterEnemyRepeatFalloffV3,
            viaFact.AddDefense(new CombatFact { kind = CombatFactKind.Dodge, enemyId = 3, time = 0.1f }));
    }

    private static void V3BrainMomentum()
    {
        AttackDefinition press = new AttackDefinition { id = "press", clashable = true, clashPower = 1.5f };
        AttackDefinition guard = new AttackDefinition { id = "guard", tags = AttackTag.NonAttack };
        AttackDefinition poke = new AttackDefinition { id = "poke", clashable = false, clashPower = 1f };
        NearEq("momentum yokken etkisiz", 1f, UtilityBrain.MomentumFactor(press, 0f));
        NearEq("ustun dusman (+3) carpisilabilir guclu saldiriyla baskiyi artirir", 1f + UtilityBrain.MomentumWeight, UtilityBrain.MomentumFactor(press, 3f));
        NearEq("ustun dusmanda savunma hamlesi degismez", 1f, UtilityBrain.MomentumFactor(guard, 3f));
        NearEq("geride kalan dusman (-3) teknik/savunma hamlesine egilir", 1f + UtilityBrain.MomentumWeight, UtilityBrain.MomentumFactor(guard, -3f));
        NearEq("geride kalan dusmanda saldiri puani artmaz", 1f, UtilityBrain.MomentumFactor(press, -3f));
        NearEq("carpisilamaz saldiri baskiya girmez", 1f, UtilityBrain.MomentumFactor(poke, 3f));
        BrainContext c = new BrainContext { distance = 1.1f, clashMomentum = 3f };
        BrainContext n = new BrainContext { distance = 1.1f };
        Check("Score momentumu okur", UtilityBrain.Score(press, c) > UtilityBrain.Score(press, n));
    }

    private static void V3ClashImpact()
    {
        ImpactInput won = ImClash(CombatFactKind.ClashWon);
        ImpactInput pp = ImHit(); ImpactFacts.Merge(ref pp, CombatFactKind.PerfectParry);
        Check("guclu Clash (zafer) Perfect Parry'den siddetli (tasarim 11)", ImpactMath.Intensity(won) > ImpactMath.Intensity(pp));
        ImpactInput lost = ImClash(CombatFactKind.ClashLost);
        ImpactInput even = ImClash(CombatFactKind.ClashEven);
        ImpactInput crushed = ImClash(CombatFactKind.ClashCrushed);
        Check("yenilgi dengeliden ayri ve hafif", ImpactMath.Intensity(lost) < ImpactMath.Intensity(even));
        Check("ezici yenilgi yenilgiden cok agir", ImpactMath.Intensity(crushed) > ImpactMath.Intensity(won));
        Check("ezici zafer en ustte", ImpactMath.Intensity(ImClash(CombatFactKind.ClashOverwhelm)) >= ImpactMath.Intensity(crushed));
        ImpactInput wonM = won; wonM.clashMomentum01 = 1f;
        Check("momentum darbe hissinde okunur", ImpactMath.Intensity(wonM) > ImpactMath.Intensity(won));
    }
}
