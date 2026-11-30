using System;
using System.Collections.Generic;

// Combat V3 P9: Savunma Butcesi disindaki ekonomi kurallari (ceza Tempo'su, kontrol direnci), basarisiz savunmanin iade
// almayan beklemesi, basariya bagli perk carpanlari, Parry baskisi kirilmasi, XP (rakip, hamle) tekrari, perk uyarlamalari,
// plan bolum 3 sayi uzlasmasi ve rapor etiketleri. Butcenin uc katmani Program.cs grup 6'da.
public static partial class Program
{
    static void CombatV3EconomyGroups()
    {
        Group("V3-P9-1 Ceza Tempo'su ve kontrol direnci", P9PunishTempoResist);
        Group("V3-P9-2 Basarisiz savunmanin beklemesi iade almaz", P9PenaltyCooldown);
        Group("V3-P9-3 Perk carpanlari basariya bagli", P9SuccessOnlyPerks);
        Group("V3-P9-4 Parry baskisi kirilmasi butce olgusu", P9PressureFact);
        Group("V3-P9-5 XP: (rakip, hamle) tekrari, manuel Riposte, Gard farmi yok", P9Xp);
        Group("V3-P9-6 Perk kayitlari ve V3 metinleri", P9PerkRegistry);
        Group("V3-P9-7 Sayi uzlasmasi (plan bolum 3)", P9Numbers);
        Group("V3-P9-8 Rapor etiketleri ve notlari", P9Report);
    }

    private static void P9PunishTempoResist()
    {
        TempoEconomyRules t = new TempoEconomyRules();
        NearEq("dusman Parry'si -4 Tempo", 4f, PunishTempo.LossOf(t, CombatFactKind.AttackParriedByEnemy));
        NearEq("dusman Perfect Parry'si -8 Tempo", 8f, PunishTempo.LossOf(t, CombatFactKind.AttackPerfectParriedByEnemy));
        NearEq("ezici Clash yenilgisi -6 Tempo", 6f, PunishTempo.LossOf(t, CombatFactKind.ClashCrushed));
        NearEq("kirilan gard -4 Tempo", 4f, PunishTempo.LossOf(t, CombatFactKind.PlayerGuardBroken));
        NearEq("blok olagan baski: Tempo kaybi yok", 0f, PunishTempo.LossOf(t, CombatFactKind.AttackBlocked));
        NearEq("savunma basarisi ceza degil", 0f, PunishTempo.LossOf(t, CombatFactKind.PerfectParry));
        NearEq("Gard ceza degil", 0f, PunishTempo.LossOf(t, CombatFactKind.Guarded));

        Check("agir ceza: Perfect Parry'lenme, ezici Clash, kirilan gard",
            PunishResistMath.IsHeavy(PunishSource.EnemyPerfectParry) && PunishResistMath.IsHeavy(PunishSource.ClashCrushed)
            && PunishResistMath.IsHeavy(PunishSource.GuardBreak));
        Check("normal ceza agir degil", !PunishResistMath.IsHeavy(PunishSource.EnemyParry) && !PunishResistMath.IsHeavy(PunishSource.ClashLost)
            && !PunishResistMath.IsHeavy(PunishSource.EnemyBlock));
        Check("dengeli Clash ve bilinmeyen kaynak direnc almaz",
            !PunishResistMath.Resistible(PunishSource.ClashEven) && !PunishResistMath.Resistible(PunishSource.None)
            && PunishResistMath.Resistible(PunishSource.EnemyParry));
        NearEq("direncler toplanmaz, en buyugu", 0.3f, PunishResistMath.Combine(0.2f, 0.3f, 0.4f));
        NearEq("tavan maxPunishResist01", 0.4f, PunishResistMath.Combine(0.9f, 0.8f, 0.4f));
        NearEq("negatif katki 0", 0f, PunishResistMath.Combine(-1f, -1f, 0.4f));

        // Direnc kilidi kisaltir ama silmez.
        ActionRules r = new ActionRules();
        ActionResolver a = new ActionResolver(r);
        a.ApplyPunish(r.punishEnemyPerfectParry, 0f, PunishResistMath.Combine(0f, 0.9f, r.maxPunishResist01));
        NearEq("en guclu direncle Perfect Parry saldiri kilidi 1.0 x 0.6", 0.6f, a.LockedUntil(ActionKind.Attack, 0f));
        Check("kilit silinmez", a.IsLocked(ActionKind.Attack, 0.55f) && a.IsLocked(ActionKind.Parry, 0.3f));
    }

    private static void P9PenaltyCooldown()
    {
        ActionRules r = new ActionRules();
        CooldownLedger L = new CooldownLedger(r);
        L.Start("Parry", 0.75f, 0f, false);
        Check("ceza beklemesi", L.IsPenalty("Parry", 0.1f));
        NearEq("ceza beklemesi indirim almaz", 0f, L.Reduce("Parry", 0.5f, 0.1f));
        NearEq("ceza beklemesi yenilenmez (Refresh)", 0f, L.Refresh("Parry", 0.1f));
        NearEq("ceza beklemesi oransal iade almaz", 0f, L.ReduceFraction("Parry", 0.5f, 0.1f));
        NearEq("sure aynen", 0.65f, L.Remaining("Parry", 0.1f));
        L.Start("Parry", 0.18f, 1f);
        Check("normal bekleme ceza degil", !L.IsPenalty("Parry", 1.05f));
        Check("normal bekleme iade alir", L.Reduce("Parry", 0.05f, 1.05f) > 0f);

        // Cozucu: bosa Parry'nin sonuc beklemesi iade almaz, perk indirimi (0.5) carpana inmez.
        ActionResolver a = new ActionResolver(r);
        a.Begin(V3Parry(), a.Request(ActionKind.Parry, 0f), r.parryCooldown, 0f);
        float mult = DefenseOutcomeRules.OutcomeCooldownMultiplier(DefenseOutcomeClass.Whiff, 0.5f);
        a.SetOutcomeCooldown(ActionKind.Parry, r.ParryOutcomeCooldown(DefenseOutcomeClass.Whiff), mult, false,
            DefenseOutcomeRules.RefundableCooldown(DefenseOutcomeClass.Whiff));
        float end = a.Hand.EndTime;
        a.Tick(end + 0.01f); a.Drain(null);
        NearEq("bosa: 0.75 x baglam (perk indirimi yok)", 0.75f * r.focusedCooldownMultiplier, a.Cooldowns.Remaining("Parry", end), 1e-4f);
        Check("bosa beklemesi ceza beklemesi", a.Cooldowns.IsPenalty("Parry", end));
        NearEq("bosa beklemesine perk iadesi islemez (I16 vb.)", 0f, a.Cooldowns.ReduceFraction("Parry", 0.5f, end));

        // Sonraki basarili Parry yine iade alabilir (bayrak eylem basina sifirlanir).
        float t1 = end + 2f;
        a.Begin(V3Parry(), a.Request(ActionKind.Parry, t1), r.parryCooldown, t1);
        a.SetOutcomeCooldown(ActionKind.Parry, r.ParryOutcomeCooldown(DefenseOutcomeClass.Normal),
            DefenseOutcomeRules.OutcomeCooldownMultiplier(DefenseOutcomeClass.Normal, 1f), false, true);
        float end2 = a.Hand.EndTime;
        a.Tick(end2 + 0.01f); a.Drain(null);
        Check("basari beklemesi ceza degil", !a.Cooldowns.IsPenalty("Parry", end2) && a.Cooldowns.Remaining("Parry", end2) > 0f);
    }

    private static void P9SuccessOnlyPerks()
    {
        NearEq("basari: perk indirimi aynen", 0.6f, DefenseOutcomeRules.OutcomeCooldownMultiplier(DefenseOutcomeClass.Normal, 0.6f));
        NearEq("Perfect: perk indirimi aynen", 0.6f, DefenseOutcomeRules.OutcomeCooldownMultiplier(DefenseOutcomeClass.Perfect, 0.6f));
        NearEq("bosa: indirim cezayi kisaltmaz", 1f, DefenseOutcomeRules.OutcomeCooldownMultiplier(DefenseOutcomeClass.Whiff, 0.6f));
        NearEq("yanlis yon: indirim cezayi kisaltmaz", 1f, DefenseOutcomeRules.OutcomeCooldownMultiplier(DefenseOutcomeClass.WrongDirection, 0.6f));
        NearEq("uzatan carpan basarisizlikta da isler", 1.3f, DefenseOutcomeRules.OutcomeCooldownMultiplier(DefenseOutcomeClass.WrongDirection, 1.3f));
        Check("yalniz basari iade alabilir", DefenseOutcomeRules.RefundableCooldown(DefenseOutcomeClass.Normal)
            && DefenseOutcomeRules.RefundableCooldown(DefenseOutcomeClass.Perfect)
            && !DefenseOutcomeRules.RefundableCooldown(DefenseOutcomeClass.Whiff)
            && !DefenseOutcomeRules.RefundableCooldown(DefenseOutcomeClass.WrongDirection));
        NearEq("P03 baslangicta kisaltmaz", 1f, DefenseOutcomeRules.BeginRecoveryMultiplier(PerkRegistry.P03DefenseRecovery));
        NearEq("uzatan toparlanma baslangicta", 1.4f, DefenseOutcomeRules.BeginRecoveryMultiplier(1.4f));
        NearEq("P03 basarida kalan toparlanmanin %25'i", 1f - PerkRegistry.P03DefenseRecovery,
            DefenseOutcomeRules.SuccessRecoveryCut(DefenseOutcomeClass.Normal, PerkRegistry.P03DefenseRecovery));
        NearEq("P03 bosa Parry'de 0", 0f, DefenseOutcomeRules.SuccessRecoveryCut(DefenseOutcomeClass.Whiff, PerkRegistry.P03DefenseRecovery));
        NearEq("P03 yanlis yonde 0 (yanlis yon basari olmaz)", 0f,
            DefenseOutcomeRules.SuccessRecoveryCut(DefenseOutcomeClass.WrongDirection, PerkRegistry.P03DefenseRecovery));
        NearEq("carpan 1 ustu kesmez", 0f, DefenseOutcomeRules.SuccessRecoveryCut(DefenseOutcomeClass.Perfect, 1.2f));

        // Toparlanma kesimi ActionTimeline alt sinirina takilir (minRecovery01).
        ActionRules r = new ActionRules();
        ActionResolver a = new ActionResolver(r);
        a.Begin(V3Parry(), a.Request(ActionKind.Parry, 0f), r.parryCooldown, 0f);
        a.CutActive(ActionKind.Parry, 0.1f);
        float before = a.Hand.EndTime;
        a.ShortenRecovery(ActionKind.Parry, DefenseOutcomeRules.SuccessRecoveryCut(DefenseOutcomeClass.Normal, 0.5f), 0.1f);
        Check("basarida toparlanma kisalir, alt sinir korunur", a.Hand.EndTime < before && a.Hand.EndTime >= 0.1f + 0.1f * r.minRecovery01 - 1e-4f);
    }

    private static void P9PressureFact()
    {
        CombatFact f = new CombatFact { kind = CombatFactKind.GuardBroken, defenseOutcome = true, pressureBreak = true, enemyId = 3 };
        Check("Parry baskisi kirilmasi normal ilerleme degil", !CombatFact.CountsAsBudgetProgress(f));
        Check("Parry baskisi kirilmasi kontrollu ilerleme", CombatFact.CountsAsPressureProgress(f));
        f.kind = CombatFactKind.BalanceBroken;
        Check("denge kirilmasi da", CombatFact.CountsAsPressureProgress(f));
        f.kind = CombatFactKind.HitLanded;
        Check("isabet baski olgusu degil", !CombatFact.CountsAsPressureProgress(f));
        f = new CombatFact { kind = CombatFactKind.GuardBroken, pressureBreak = true, depth = 1 };
        Check("ikincil kirilma ilerleme degil", !CombatFact.CountsAsPressureProgress(f));
        f = new CombatFact { kind = CombatFactKind.GuardBroken };
        Check("oyuncunun dogrudan kirmasi normal ilerleme", CombatFact.CountsAsBudgetProgress(f) && !CombatFact.CountsAsPressureProgress(f));
    }

    private static CombatFact P9XpFact(CombatFactKind k, long root, int threat, int enemy, ThreatQuality q = ThreatQuality.Normal)
    {
        return new CombatFact { kind = k, rootId = root, threatId = threat, enemyId = enemy, quality = q };
    }

    private static void P9Xp()
    {
        SkillTreeRules rules = new SkillTreeRules();
        SkillTreeSaveState s = new SkillTreeSaveState();
        SkillXpLedger L = new SkillXpLedger(s);
        L.AttackKeyOf = f => f.threatId < 100 ? "cleave" : "stab";
        int[] expected = { 10, 10, 8, 6, 4, 3 };
        int prev = 0;
        for (int i = 0; i < expected.Length; i++)
        {
            L.Handle(P9XpFact(CombatFactKind.Parry, 500 + i, 1 + i, 3), SkillFormKind.None, 0);
            int now = rules.GetXp(s, SkillTreeIds.Parry);
            Eq("ayni rakip ayni hamle Parry XP " + (i + 1), expected[i], now - prev);
            prev = now;
        }
        L.Handle(P9XpFact(CombatFactKind.Parry, 600, 101, 3), SkillFormKind.None, 0);
        // Hamle tekrari taze; rakip basi eski azalma ayrica isler (7. olay: x0.92).
        Eq("ayni rakibin farkli hamlesi taze (yalniz rakip basi azalma)", 9, rules.GetXp(s, SkillTreeIds.Parry) - prev);
        prev = rules.GetXp(s, SkillTreeIds.Parry);
        L.Handle(P9XpFact(CombatFactKind.Parry, 601, 2, 4), SkillFormKind.None, 0);
        Eq("farkli rakibin ayni hamlesi taze", 10, rules.GetXp(s, SkillTreeIds.Parry) - prev);

        // Boss: dusman basi azalmadan muaf, ama hamle tekrari ona da isler.
        s = new SkillTreeSaveState();
        L = new SkillXpLedger(s);
        L.AttackKeyOf = f => "slam";
        int[] boss = { 20, 20, 16, 12 };
        prev = 0;
        for (int i = 0; i < boss.Length; i++)
        {
            L.Handle(P9XpFact(CombatFactKind.Parry, 700 + i, 1 + i, 9, ThreatQuality.Boss), SkillFormKind.None, 0);
            int now = rules.GetXp(s, SkillTreeIds.Parry);
            Eq("boss ayni hamle " + (i + 1), boss[i], now - prev);
            prev = now;
        }
        // Hamle adi bilinmiyorsa eski kural (dusman basi 5 serbest).
        s = new SkillTreeSaveState();
        L = new SkillXpLedger(s);
        for (int i = 0; i < 3; i++) L.Handle(P9XpFact(CombatFactKind.Parry, 800 + i, 1 + i, 3), SkillFormKind.None, 0);
        Eq("hamle adi yoksa uc Parry tam XP", 30, rules.GetXp(s, SkillTreeIds.Parry));

        // Manuel Riposte Parry agacina da XP verir; Gard hic XP vermez.
        s = new SkillTreeSaveState();
        L = new SkillXpLedger(s);
        L.Handle(P9XpFact(CombatFactKind.Riposte, 900, 5, 3), SkillFormKind.None, 0);
        Eq("manuel Riposte Parry +8", 8, rules.GetXp(s, SkillTreeIds.Parry));
        int touched = L.Handle(P9XpFact(CombatFactKind.Guarded, 901, 6, 3), SkillFormKind.Human, 0);
        Eq("Gard farmi yok (hicbir agaca XP)", 0, touched);

        // Dusmanin savusturdugu saldiri: Cadence cezasi; ayni kokteki PatternBroken ust uste binmez; blok cezasiz.
        s = SkState(10);
        for (int i = 0; i < s.trees.Count; i++) s.trees[i].xp += 50; // seviye tabaninin ustu: ceza uygulanabilsin
        L = new SkillXpLedger(s);
        int c0 = rules.GetXp(s, SkillTreeIds.Cadence);
        L.Handle(P9XpFact(CombatFactKind.AttackPerfectParriedByEnemy, 950, 0, 3), SkillFormKind.None, 0);
        L.Handle(P9XpFact(CombatFactKind.PatternBroken, 950, 0, 3), SkillFormKind.None, 0);
        Eq("Perfect Parry'lenme -3, ayni kokte kalip bozulmasi eklenmez", -3, rules.GetXp(s, SkillTreeIds.Cadence) - c0);
        c0 = rules.GetXp(s, SkillTreeIds.Cadence);
        L.Handle(P9XpFact(CombatFactKind.AttackParriedByEnemy, 951, 0, 3), SkillFormKind.None, 0);
        Eq("Parry'lenme -2", -2, rules.GetXp(s, SkillTreeIds.Cadence) - c0);
        c0 = rules.GetXp(s, SkillTreeIds.Cadence);
        Eq("blok XP cezasi yok", 0, L.Handle(P9XpFact(CombatFactKind.AttackBlocked, 952, 0, 3), SkillFormKind.None, 0));
    }

    private static void P9PerkRegistry()
    {
        PerkEntry p05 = PerkRegistry.Find("P05");
        bool guard = false, balance = false;
        for (int i = 0; i < p05.stats.Length; i++)
        {
            if (p05.stats[i].stat == PerkStat.ParryGuardPressureAdd && p05.stats[i].value == PerkRegistry.P05GuardPressureAdd) guard = true;
            if (p05.stats[i].stat == PerkStat.DefenseBalanceDamageAdd && p05.stats[i].value == PerkRegistry.P05BalanceAdd) balance = true;
        }
        Check("P05: Parry ilave GARD, Clash ilave DENGE (iki ayri anahtar)", guard && balance);
        Check("P05 eski isaret davranisi yok", string.IsNullOrEmpty(p05.behaviour));

        PerkEntry p02 = PerkRegistry.Find("P02");
        bool resist = false;
        for (int i = 0; i < p02.triggers.Length; i++)
            if (p02.triggers[i].stat == PerkStat.PunishResistAdd && p02.triggers[i].value == PerkRegistry.P02PunishResist) resist = true;
        Check("P02 basarili savunma sonrasi ceza kilidine sinirli direnc", resist);

        ActionRules ar = new ActionRules();
        PerkStatInfo ri = PerkStatTable.Info(PerkStat.PunishResistAdd);
        Check("PunishResistAdd toplamsal, tavan maxPunishResist01", !ri.multiplicative && ri.baseValue == 0f && ri.max == ar.maxPunishResist01);
        PerkStatSet set = new PerkStatSet();
        set.Add(new PerkStatMod(PerkStat.PunishResistAdd, 0.3f), "x");
        set.AddTimed(PerkStat.PunishResistAdd, 0.3f, 5f, "y");
        NearEq("direnc istatistigi tavana kisilir", ar.maxPunishResist01, set.Resolve(PerkStat.PunishResistAdd, null, 0f));
        Check("ParryGuardPressureAdd toplamsal 0..1", !PerkStatTable.Info(PerkStat.ParryGuardPressureAdd).multiplicative
            && PerkStatTable.Info(PerkStat.ParryGuardPressureAdd).max == 1f);
        Check("ceza direnci sabitleri tavani asmaz", PerkRegistry.H23PunishResist <= ar.maxPunishResist01
            && PerkRegistry.H26PunishResist <= ar.maxPunishResist01 && PerkRegistry.P24PunishResist <= ar.maxPunishResist01
            && PerkRegistry.P02PunishResist <= ar.maxPunishResist01);

        Check("P05 metni gard/denge ayrimi", PerkCatalog.Get("P05").description.Contains("gard baskısı"));
        Check("P03 metni basariya bagli", PerkCatalog.Get("P03").revision.Contains("başarılı"));
        Check("H23 metni ceza kilidi", PerkCatalog.Get("H23").revision.Contains("ceza kilidini"));
        Check("P24 metni kilit silinmez", PerkCatalog.Get("P24").revision.Contains("kilit silinmez"));
        Check("D28, P29, H11 pasif kalir (kayitsiz: etki yok)", !PerkRegistry.Has("D28") && !PerkRegistry.Has("P29")
            && !PerkRegistry.Has("H11"));
        int total = 0, registered = 0;
        foreach (PerkDef d in PerkCatalog.All)
        {
            total++;
            if (PerkRegistry.Has(d.id)) registered++;
        }
        Eq("174 perk katalogda", 174, total);
        Eq("171 calisan perk kayitli", 171, registered);
    }

    private static void P9Numbers()
    {
        TempoEconomyRules t = new TempoEconomyRules();
        Check("Savunma Butcesi tekrar carpanlari 1/0.6/0.3/0.1, 4 sn'de bir basamak",
            t.defenseRepeatFactorsV3.Length == 4 && t.defenseRepeatFactorsV3[0] == 1f && t.defenseRepeatFactorsV3[1] == 0.6f
            && t.defenseRepeatFactorsV3[2] == 0.3f && t.defenseRepeatFactorsV3[3] == 0.1f && t.defenseRepeatStepBackSecondsV3 == 4f);
        Check("havuz 30 + 4 x canli dusman, boss +30",
            t.defensePoolBaseV3 == 30f && t.defensePoolPerEnemyV3 == 4f && t.defensePoolBossV3 == 30f
            && DefenseBudget.PoolSize(t, 3, true) == 72f);

        ClashRules c = new ClashRules();
        Check("Clash bantlari 1.5 / 1.15 / 0.85 / 0.58",
            c.overwhelmAt == 1.5f && c.winAbove == 1.15f && c.evenFrom == 0.85f && c.crushedBelowV3 == 0.58f);
        ClashMomentumRules m = new ClashMomentumRules();
        Check("momentum -3..+3, puan basina %8, ezici 2 / zafer 1 / dengeli 0.25, 2.5 sn sonra 0.5/sn, Parry -1",
            m.cap == 3f && m.powerPerPoint == 0.08f && m.crushingGain == 2f && m.winGain == 1f && m.evenGain == 0.25f
            && m.decayDelay == 2.5f && m.decayPerSecond == 0.5f && m.parryReduce == 1f);

        EnemyDefenseRules e = new EnemyDefenseRules();
        Check("okunabilirlik: Melee 0.80 blok, Warden 0.55, Duelist 0.55 / 0.82 (elit 0.48 / 0.75), Assassin 0.60, Berserker 0.70",
            e.melee.blockThreshold == 0.80f && e.warden.blockThreshold == 0.55f
            && e.duelist.parryThreshold == 0.55f && e.duelist.perfectThreshold == 0.82f
            && e.duelistElite.parryThreshold == 0.48f && e.duelistElite.perfectThreshold == 0.75f
            && e.assassin.slipThreshold == 0.60f && e.berserker.armoredThreshold == 0.70f);

        WeaponMotionProfile sword = WeaponMotionArchetypes.Sword();
        Check("kilic yer degistirme 0.45 / 0.45 / 0.75",
            sword.StepAt(0).distance == 0.45f && sword.StepAt(1).distance == 0.45f && sword.StepAt(2).distance == 0.75f);

        ActionRules a = new ActionRules();
        Check("Gard kirilmasi Parry/Gard 1.2, saldiri 0.45; kontrol direnci tavani 0.4",
            a.punishGuardBreak.parry == 1.2f && a.punishGuardBreak.attack == 0.45f && a.maxPunishResist01 == 0.4f);
    }

    private static void P9Report()
    {
        Check("manuel Riposte etiketi", RunReportBuilder.LabelFor(CombatFactKind.Riposte).Contains("Manuel"));
        CombatFactKind[] v3 =
        {
            CombatFactKind.AttackCancelled, CombatFactKind.ParryWhiffed, CombatFactKind.ParryWrongDirection,
            CombatFactKind.AttackBlocked, CombatFactKind.AttackParriedByEnemy, CombatFactKind.AttackPerfectParriedByEnemy,
            CombatFactKind.ClashCrushed, CombatFactKind.PlayerGuardBroken, CombatFactKind.Guarded, CombatFactKind.DoubleBreak,
            CombatFactKind.Riposte, CombatFactKind.PatternBroken,
        };
        bool labeled = true, explained = true;
        foreach (CombatFactKind k in v3)
        {
            if (string.IsNullOrEmpty(RunReportBuilder.LabelFor(k))) labeled = false;
            bool mistake = RunReportBuilder.IsListedMistake(k);
            string text = mistake ? RunReportBuilder.AdviceFor(k) : RunReportBuilder.NoteFor(k);
            if (string.IsNullOrEmpty(text)) explained = false;
        }
        Check("butun V3 olgularinin Turkce etiketi var", labeled);
        Check("V3 hatalarinin onerisi, notr V3 olgularinin notu var", explained);
        Check("blok ve Gard hata listesinde degil", !RunReportBuilder.IsListedMistake(CombatFactKind.AttackBlocked)
            && !RunReportBuilder.IsListedMistake(CombatFactKind.Guarded));
        Check("kalip bozulma onerisi V3 nedenleri", RunReportBuilder.AdviceFor(CombatFactKind.PatternBroken).Contains("kusursuz savuşturma"));
        Check("Gard notu odulsuz guvenlik", RunReportBuilder.NoteFor(CombatFactKind.Guarded).Contains("XP vermez"));
    }
}
