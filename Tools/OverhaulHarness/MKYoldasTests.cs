using System;
using System.Collections.Generic;

// M/K yoldas ve odul alani (2026-12-14): S08 (oyuncuya ait dolayli oldurmede oldurme Tempo'su), S09 (yoldas oldurmesi tam
// oldurme odulu, sahte eylem odulu yok), K12/K16 (odul/sahiplik etkilesim matrisi). Calisma katmani ve gercek oda
// akisi Unity Play Mode senaryosundadir (AstralGameplayPlaytest.MKYoldas: mky:*).
public static partial class Program
{
    private static void MKYoldasGroups()
    {
        Group("MK-Yoldas S08/S09 oldurme Tempo'su: kimin olumu verir", MKYoldasKillTempoKural);
        Group("MK-Yoldas S08 O04 kapisi: dolayli olum, tekil, kademe, derinlik", MKYoldasO04Kapi);
        Group("MK-Yoldas S09 tetik ayrimi: IndirectKill'i yalniz oldurme odulu dinler", MKYoldasTetikAyrimi);
        Group("MK-Yoldas K12/K16 odul ve sahiplik matrisi (silah, kit, armagan, Nabiz, Onsezi, form, cevre, yoldas)", MKYoldasMatris);
        Group("MK-Yoldas S09 yoldas oldurmesi XP: yalniz oldurme satiri", MKYoldasYoldasXp);
    }

    private static CombatFact MkyFact(CombatFactKind kind, long root, KillCreditKind credit = KillCreditKind.None, int enemy = 7,
        int depth = 0, ThreatQuality q = ThreatQuality.Normal)
    {
        return new CombatFact { kind = kind, rootId = root, killCredit = credit, enemyId = enemy, depth = depth, quality = q, magnitude = 10f };
    }

    private static void MKYoldasKillTempoKural()
    {
        Check("silahin Kill olgusu oldurme Tempo'su verir", KillCreditRules.GrantsKillTempo(CombatFactKind.Kill, KillCreditKind.None));
        foreach (KillCreditKind k in new[] { KillCreditKind.Direct, KillCreditKind.Indirect, KillCreditKind.Environment, KillCreditKind.Companion })
            Check("oyuncuya yazilan dolayli olum oldurme Tempo'su verir: " + k, KillCreditRules.GrantsKillTempo(CombatFactKind.IndirectKill, k));
        Check("sahipsiz dolayli olum Tempo vermez", !KillCreditRules.GrantsKillTempo(CombatFactKind.IndirectKill, KillCreditKind.None));
        foreach (CombatFactKind k in new[] { CombatFactKind.HitLanded, CombatFactKind.Execution, CombatFactKind.Parry, CombatFactKind.GuardBroken })
            Check("oldurme olmayan olgu oldurme Tempo'su degil: " + k, !KillCreditRules.GrantsKillTempo(k, KillCreditKind.Companion));
        Check("oldurme Tempo'su odul, tetik yetkisi degil", !KillCreditRules.AuthorizesKillTriggers(CombatFactKind.IndirectKill));
    }

    private static PerkTriggerGate MkyO04() { return new PerkTriggerGate(PerkRegistry.Find("O04").triggers[0]); }

    private static void MKYoldasO04Kapi()
    {
        PerkTriggerDef d = PerkRegistry.Find("O04").triggers[0];
        Check("O04 hem Kill hem IndirectKill dinler", d.Matches(CombatFactKind.Kill) && d.Matches(CombatFactKind.IndirectKill));
        Eq("O04 etkisi yalniz Tempo (hasar/olgu uretmez)", PerkTriggerEffect.OffenseTempo, d.effect);

        // Once: dolayli olum O04 vermiyordu (Kill dinleyicisi). Sonra: oyuncuya yazilan dolayli olum T2'de verir.
        Check("T2: oyuncunun ikincil hasariyla olum O04 verir", MkyO04().Accept(MkyFact(CombatFactKind.IndirectKill, 10, KillCreditKind.Indirect), 2, 0f));
        Check("T2: Kill olgusuz birincil (yansitilan mermi) O04 verir", MkyO04().Accept(MkyFact(CombatFactKind.IndirectKill, 11, KillCreditKind.Direct), 2, 0f));
        Check("T2: tetiklenen cevre tehlikesi O04 verir", MkyO04().Accept(MkyFact(CombatFactKind.IndirectKill, 12, KillCreditKind.Environment), 2, 0f));
        Check("T2: yoldas oldurmesi O04 verir (S09 tam oldurme odulu)", MkyO04().Accept(MkyFact(CombatFactKind.IndirectKill, 13, KillCreditKind.Companion), 2, 0f));
        Check("sahipsiz dolayli olum O04 vermez", !MkyO04().Accept(MkyFact(CombatFactKind.IndirectKill, 14, KillCreditKind.None), 3, 0f));
        Check("T1: dolayli olum O04 vermez (kademe sarti Kill ile ayni)", !MkyO04().Accept(MkyFact(CombatFactKind.IndirectKill, 15, KillCreditKind.Indirect), 1, 0f));
        Check("ikincil (derinlik 1) dolayli olum O04 vermez", !MkyO04().Accept(MkyFact(CombatFactKind.IndirectKill, 16, KillCreditKind.Indirect, depth: 1), 3, 0f));
        Check("tehditsiz olum O04 vermez", !MkyO04().Accept(MkyFact(CombatFactKind.IndirectKill, 17, KillCreditKind.Indirect, q: ThreatQuality.None), 3, 0f));

        // Mukerrer yok: ayni oyuncu eylemi (ayni kok) Kill + kare sonu IndirectKill + zincir -> bir kez.
        PerkTriggerGate g = MkyO04();
        int granted = 0;
        if (g.Accept(MkyFact(CombatFactKind.Kill, 100, enemy: 1), 2, 0f)) granted++;
        if (g.Accept(MkyFact(CombatFactKind.IndirectKill, 100, KillCreditKind.Indirect, enemy: 2), 2, 0f)) granted++;
        if (g.Accept(MkyFact(CombatFactKind.IndirectKill, 100, KillCreditKind.Indirect, enemy: 3), 2, 0f)) granted++;
        Eq("tek kokte Kill + iki dolayli olum: O04 bir kez", 1, granted);

        // Kok hafizasi: ayni karede baska koklerin Kill olgulari araya girse de kare sonu IndirectKill ayni koku ikinci kez saymaz.
        g = MkyO04(); granted = 0;
        if (g.Accept(MkyFact(CombatFactKind.Kill, 200, enemy: 1), 2, 0f)) granted++;
        if (g.Accept(MkyFact(CombatFactKind.Kill, 201, enemy: 2), 2, 0f)) granted++;
        if (g.Accept(MkyFact(CombatFactKind.IndirectKill, 200, KillCreditKind.Indirect, enemy: 3), 2, 0f)) granted++;
        Eq("araya baska kok girince de ayni kok bir kez (200, 201)", 2, granted);

        // Ayri olaylar ayri odul (iki ayri savurus, iki ayri yoldas atisi).
        g = MkyO04(); granted = 0;
        for (long r = 300; r < 304; r++) if (g.Accept(MkyFact(CombatFactKind.IndirectKill, r, KillCreditKind.Companion, enemy: (int)r), 2, 0f)) granted++;
        Eq("dort ayri yoldas oldurmesi dort odul", 4, granted);
        g.Reset();
        Check("oda degisimi kok hafizasini siler", g.Accept(MkyFact(CombatFactKind.IndirectKill, 300, KillCreditKind.Companion), 2, 0f));
    }

    private static void MKYoldasTetikAyrimi()
    {
        // Veri tetikleyicilerinden IndirectKill'i yalniz oldurme odulu olan O04 dinler; Kill dinleyen diger perk tetikleri
        // (bekleme iadesi, sureli stat, savunma bonusu) dolayli olumu gormez.
        var listeners = new List<string>();
        int killListeners = 0;
        foreach (string id in PerkRegistry.Ids)
        {
            PerkEntry e = PerkRegistry.Find(id);
            if (e == null || e.triggers == null) continue;
            foreach (PerkTriggerDef t in e.triggers)
            {
                if (t.Matches(CombatFactKind.Kill)) killListeners++;
                if (t.Matches(CombatFactKind.IndirectKill)) listeners.Add(id + ":" + t.effect);
            }
        }
        Check("Kill dinleyen veri tetikleri var (olcum anlamli)", killListeners >= 1, "Kill dinleyen " + killListeners);
        Eq("IndirectKill dinleyen tek tetik O04 (Tempo)", "O04:OffenseTempo", string.Join(",", listeners));
        Check("tetik yetkisi yalniz Kill", KillCreditRules.AuthorizesKillTriggers(CombatFactKind.Kill)
            && !KillCreditRules.AuthorizesKillTriggers(CombatFactKind.IndirectKill));
    }

    /// <summary>Gercek olum kaynaklari: (ad, hasar sahibi bildirimi, oyuncu saldirisi, kaynak oyuncu, kaynak yoldas, ikincil, olgu).</summary>
    private struct MkySource
    {
        public string name; public DamageOwner declared; public bool playerSource, fromPlayer, fromCompanion, secondary;
        public CombatFactKind fact; // olumden dogan odul olgusu (Kill: silah yolu kendi yayimlar; digerleri IndirectKill)
        public KillCreditKind expectCredit; public bool expectReward, expectKillTempo, expectTriggers;
    }

    private static void MKYoldasMatris()
    {
        var rows = new[]
        {
            new MkySource { name = "silah vurusu (Kill)", playerSource = true, fact = CombatFactKind.Kill,
                expectCredit = KillCreditKind.Direct, expectReward = true, expectKillTempo = true, expectTriggers = true },
            new MkySource { name = "yansitilan mermi / form darbesi (Kill olgusuz birincil)", playerSource = true, fact = CombatFactKind.IndirectKill,
                expectCredit = KillCreditKind.Direct, expectReward = true, expectKillTempo = true },
            new MkySource { name = "silah kiti / Yemin ikincil hasari", fromPlayer = true, secondary = true, fact = CombatFactKind.IndirectKill,
                expectCredit = KillCreditKind.Indirect, expectReward = true, expectKillTempo = true },
            new MkySource { name = "armagan (Son Soz patlamasi, Ors duvari)", fromPlayer = true, secondary = true, fact = CombatFactKind.IndirectKill,
                expectCredit = KillCreditKind.Indirect, expectReward = true, expectKillTempo = true },
            new MkySource { name = "Nabiz / Onsezi dalgasi / perk ikincili", fromPlayer = true, secondary = true, fact = CombatFactKind.IndirectKill,
                expectCredit = KillCreditKind.Indirect, expectReward = true, expectKillTempo = true },
            new MkySource { name = "levha / kristal (oyuncu tetikledi)", declared = DamageOwner.PlayerEnvironment, secondary = true, fact = CombatFactKind.IndirectKill,
                expectCredit = KillCreditKind.Environment, expectReward = true, expectKillTempo = true },
            new MkySource { name = "Elyra bicagi / Lilith bitirmesi", fromCompanion = true, secondary = true, fact = CombatFactKind.IndirectKill,
                expectCredit = KillCreditKind.Companion, expectReward = true, expectKillTempo = true },
            new MkySource { name = "yarik: yoldasin itisi", declared = DamageOwner.Companion, secondary = true, fact = CombatFactKind.IndirectKill,
                expectCredit = KillCreditKind.Companion, expectReward = true, expectKillTempo = true },
            new MkySource { name = "boss/dusman kendi patlamasi, bag kopmasi", secondary = true, fact = CombatFactKind.IndirectKill,
                expectCredit = KillCreditKind.None },
            new MkySource { name = "kaynaksiz birincil hasar", fact = CombatFactKind.IndirectKill, expectCredit = KillCreditKind.None },
        };
        foreach (MkySource r in rows)
        {
            DamageOwner owner = KillCreditRules.OwnerOf(r.declared, r.playerSource, r.fromPlayer, r.fromCompanion);
            KillCreditKind credit = KillCreditRules.CreditOf(owner, r.secondary);
            bool reward = KillCreditRules.PendsKillReward(credit, true);
            bool tempo = reward && KillCreditRules.GrantsKillTempo(r.fact, credit);
            bool triggers = reward && KillCreditRules.AuthorizesKillTriggers(r.fact);
            Eq("matris kredi: " + r.name, r.expectCredit, credit);
            Eq("matris odul (XP + Butce + altin/ganimet sahipligi): " + r.name, r.expectReward, reward && KillCreditRules.OwnerTouches(owner));
            Eq("matris oldurme Tempo'su: " + r.name, r.expectKillTempo, tempo);
            Eq("matris Kill tetikleri (Son Soz, Ufuk, kenar perk'leri): " + r.name, r.expectTriggers, triggers);
            Check("olu oyuncuya odul yok: " + r.name, !KillCreditRules.PendsKillReward(credit, false));
        }
    }

    private static void MKYoldasYoldasXp()
    {
        SkillTreeRules rules = new SkillTreeRules();
        var sKill = new SkillTreeSaveState(); var lKill = new SkillXpLedger(sKill);
        lKill.Handle(MkyFact(CombatFactKind.Kill, 9301, enemy: 3), SkillFormKind.None, 2);
        int killXp = rules.GetXp(sKill, SkillTreeIds.Overdrive);

        var s = new SkillTreeSaveState(); var l = new SkillXpLedger(s);
        int touched = l.Handle(MkyFact(CombatFactKind.IndirectKill, 9302, KillCreditKind.Companion, enemy: 3), SkillFormKind.None, 2);
        Check("yoldas oldurmesi Kill ile ayni oldurme XP'si", killXp > 0 && rules.GetXp(s, SkillTreeIds.Overdrive) == killXp,
            "Kill " + killXp + ", yoldas " + rules.GetXp(s, SkillTreeIds.Overdrive));
        Eq("yoldas oldurmesi yalniz oldurme satirinin agaci", 1, touched);
        foreach (string tree in new[] { SkillTreeIds.Parry, SkillTreeIds.Dash })
            Eq("yoldas oldurmesi savunma/eylem agacina XP yazmaz: " + tree, 0, rules.GetXp(s, tree));
        Eq("yoldas oldurmesi form havuzuna XP yazmaz", 0, s.formPool.xp);
    }
}
