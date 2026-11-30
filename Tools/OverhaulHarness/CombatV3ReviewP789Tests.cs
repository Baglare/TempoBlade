using System;
using System.Collections.Generic;

// Combat V3 P7-P9 inceleme duzeltmeleri: oyuncu savunmasinin kesmedigi zincir Parry'lenmis sayilmaz, suren zincirin
// karmasikligi devam adiminda korunur, ac sirali bekleyene oncelikli kiralara karsi saldirgan yeri ayrilir, Gard yalniz
// gardlanan saldiranin okumasini sifirlar, kayan zincir adimi yeniden sorulur, yedek hamle suzgeci V3 butce sorusuyla.
public static partial class Program
{
    static void CombatV3ReviewP789Groups()
    {
        Group("V3-R9 Oyuncunun kesmedigi zincir Parry'lenmis sayilmaz", V3RCancelNotParried);
        Group("V3-R10 Suren zincir devam adiminda orta kalir", V3RChainKeepsComplexity);
        Group("V3-R11 Ac sirali bekleyene saldirgan yeri ayrilir", V3RStarvingSlot);
        Group("V3-R12 Gard yalniz gardlanan saldiranin okumasini sifirlar", V3RGuardReach);
        Group("V3-R13 Kayan zincir adimi yeniden sorulur", V3RShiftedStepReasked);
        Group("V3-R14 Yedek hamle suzgeci V3 butce sorusuyla", V3RBudgetProbe);
    }

    private static DefenseProfile V3RParry() { return DefenseProfile.Parry(new ActionRules(), 0.22f, 0.65f, 0.18f, 0.05f, 0.5f); }

    private static AttackDefinition V3RMove(string id, float windup, bool parryable = true, bool guardable = true)
    {
        return new AttackDefinition { id = id, windup = windup, active = 0.1f, recovery = 0.3f, parryable = parryable, notGuardable = !guardable };
    }

    private static void V3RCancelNotParried()
    {
        DefenseProfile p = V3RParry();
        AttackDefinition a = V3RMove("a", 0.3f), b = V3RMove("b", 0.3f);
        List<StrikeStep> chain = new List<StrikeStep> { new StrikeStep { move = a, windup = 0.3f }, new StrikeStep { move = b, windup = 0.3f } };

        StrikeSchedule cut = new StrikeSchedule();
        cut.Admit(1, chain, 0f, p, 0f);
        cut.Cancel(1, 0.35f);
        Check("Parry tepkisiyle kesilen zincir: inmis son darbe Parry'lenmis sayilir (eski kural)", cut.Count == 1 && cut.Strikes[0].handOnly);

        StrikeSchedule ended = new StrikeSchedule();
        ended.Admit(1, chain, 0f, p, 0f);
        ended.Cancel(1, 0.35f, false);
        Check("boss dali kendi bitirdi: planli adim duser", ended.Count == 1);
        Check("boss dali kendi bitirdi: inmis darbe Parry'lenmis sayilmaz (oyuncu Dash'lemis olabilir)", !ended.Strikes[0].handOnly);

        // Ayni durumda 0.25 sn sonra gelen savusturulamaz, gardlanamaz darbe: Parry varsayilirsa Dash bos sanilir ve girer;
        // oyuncu gercekte Dash'lemis olabilir (bekleme 0.65 sn) -> cevapsiz kalabilir, girmemeli.
        AttackDefinition bolt = V3RMove("u", 0.25f, false, false);
        List<StrikeStep> late = new List<StrikeStep> { new StrikeStep { move = bolt, windup = 0.25f } };
        Check("Parry varsayilan gecmiste Dash bos sanilir (eski davranis kabul ederdi)", cut.CanAdmit(2, late, 0.35f, p, false, 90f));
        Check("oyuncunun kesmedigi zincirden sonra Dash'e dayali darbe ertelenir", !ended.CanAdmit(2, late, 0.35f, p, false, 90f));
    }

    private static void V3RChainKeepsComplexity()
    {
        DefenseProfile p = V3RParry();
        AttackDefinition light = V3RMove("l", 0.3f);
        List<StrikeStep> three = new List<StrikeStep>
        {
            new StrikeStep { move = light, windup = 0.3f }, new StrikeStep { move = light, windup = 0.3f }, new StrikeStep { move = light, windup = 0.3f }
        };
        StrikeSchedule s = new StrikeSchedule();
        s.Admit(1, three, 0f, p, 0f);
        Eq("bas hamlede uc planli darbe", 3, s.ProjectedCount(1, 0.05f));
        Eq("ikinci adim basinda iki planli darbe kalir", 2, s.ProjectedCount(1, 0.4f));
        Eq("ikinci adim zincir (orta) siniflanir", ThreatShape.Chain, ThreatComplexity.Classify(light, s.ProjectedCount(1, 0.4f), false));
        Eq("son adim tek darbe: basit", ThreatShape.Simple, ThreatComplexity.Classify(light, s.ProjectedCount(1, 1.2f), false));
        Eq("baska dusmanin darbesi sayilmaz", 0, s.ProjectedCount(2, 0.05f));

        // Kapasite 4: A zinciri (2), B basit (1). A'nin ikinci adimi zincir olarak uzarsa diger yonden gelen ikinci zincir sigmaz.
        ThreatComplexityRules cr = new ThreatComplexityRules();
        ThreatBudget kept = new ThreatBudget { Capacity = 4, MaxAttackers = 3, HeavyGapSeconds = 0f };
        ThreatBudget shrunk = new ThreatBudget { Capacity = 4, MaxAttackers = 3, HeavyGapSeconds = 0f };
        foreach (ThreatBudget b in new[] { kept, shrunk })
        {
            b.TryReserve(1, new ThreatRequest { cost = 2, duration = 0.5f, mode = ThreatLeaseMode.Queued, shape = ThreatShape.Chain, hasAngle = true, angle = 0f }, 0f);
            b.TryReserve(2, new ThreatRequest { cost = 1, duration = 3f, mode = ThreatLeaseMode.Queued, shape = ThreatShape.Simple, hasAngle = true, angle = 10f }, 0f);
        }
        kept.TryExtend(1, new ThreatRequest { cost = 2, duration = 0.8f, mode = ThreatLeaseMode.Queued, shape = ThreatShape.Chain, hasAngle = true, angle = 0f }, 0.4f);
        shrunk.TryExtend(1, new ThreatRequest { cost = 1, duration = 0.8f, mode = ThreatLeaseMode.Queued, shape = ThreatShape.Simple, hasAngle = true, angle = 0f }, 0.4f);
        Eq("devam adimi zincir maliyetini korur", 3, kept.Used(0.5f));
        ThreatRequest other = new ThreatRequest { cost = ThreatComplexity.BaseCost(cr, ThreatShape.Chain), duration = 1f, mode = ThreatLeaseMode.Queued, shape = ThreatShape.Chain, hasAngle = true, angle = 180f };
        Check("eski davranis: devam adimi basite inince ikinci zincir araya girerdi", shrunk.TryReserve(3, other, 0.5f));
        Check("V3: zincir surerken ikinci zincir kapasiteye sigmaz", !kept.TryReserve(3, other, 0.5f));
    }

    private static void V3RStarvingSlot()
    {
        // Kapasite 4, uc saldirgan yeri: uc menzilli oncelikli kirayi ust uste yeniler; yakin dovuscu sirada bekler.
        ThreatBudget b = new ThreatBudget { Capacity = 4, MaxAttackers = 3, HeavyGapSeconds = 0f, StarvationSeconds = 1f };
        ThreatRequest shot = new ThreatRequest { cost = 1, duration = 0.5f, mode = ThreatLeaseMode.Priority, shape = ThreatShape.Simple };
        ThreatRequest swing = new ThreatRequest { cost = 1, duration = 1f, mode = ThreatLeaseMode.Queued, shape = ThreatShape.Simple };
        for (int r = 1; r <= 3; r++) b.TryReserve(r, shot, 0f);
        bool meleeGranted = false;
        float grantedAt = -1f;
        for (float t = 0.1f; t < 4f && !meleeGranted; t += 0.1f)
        {
            if (b.TryReserve(10, swing, t)) { meleeGranted = true; grantedAt = t; break; }
            for (int r = 1; r <= 3; r++) b.TryReserve(r, shot, t); // her menzilli atisini hemen yeniler
        }
        Check("ust uste binen oncelikli kiralar ac yakin dovuscuyu sonsuza dek bekletmez", meleeGranted, "t=" + grantedAt);
        Check("yer aclik suresinden sonra acilir (" + grantedAt.ToString("0.0") + " sn)", grantedAt >= 1f && grantedAt < 1.5f);

        // Aclik yokken oncelikli kira yer kuralina tabi degil (eski davranis korunur).
        ThreatBudget c = new ThreatBudget { Capacity = 4, MaxAttackers = 3, HeavyGapSeconds = 0f, StarvationSeconds = 1f };
        for (int r = 1; r <= 3; r++) Check("oncelikli kira " + r + " bos butceye girer", c.TryReserve(r, shot, 0f));
        // Ac bekleyen de oncelikliyse (boss) yer ayrilmaz, yalniz kapasite payi.
        ThreatBudget d = new ThreatBudget { Capacity = 8, MaxAttackers = 2, HeavyGapSeconds = 0f, StarvationSeconds = 1f };
        d.TryReserve(1, new ThreatRequest { cost = 1, duration = 5f, mode = ThreatLeaseMode.Queued }, 0f);
        d.TryReserve(2, new ThreatRequest { cost = 1, duration = 5f, mode = ThreatLeaseMode.Queued }, 0f);
        d.TryReserve(3, new ThreatRequest { cost = 5, duration = 1.5f, mode = ThreatLeaseMode.Priority, shape = ThreatShape.Area }, 0f);
        ThreatRequest bossArea = new ThreatRequest { cost = 3, duration = 1f, mode = ThreatLeaseMode.Priority, shape = ThreatShape.Area };
        bool bossWaited = true;
        for (float t = 0f; t < 1.45f; t += 0.1f) bossWaited &= !d.TryReserve(9, bossArea, t);
        Check("oncelikli boss kapasite dolu oldukca bekler", bossWaited);
        Check("ac oncelikli bekleyen yer istemez: oncelikli atis kapasite payindan sonra girer (yerler dolu)",
            d.TryReserve(5, new ThreatRequest { cost = 1, duration = 0.3f, mode = ThreatLeaseMode.Priority }, 1.6f));
    }

    private static void V3RGuardReach()
    {
        Eq("Parry butun okumalari sifirlar", PlayerDefenseReach.All, PlayerDefenseReading.Reach(CombatFactKind.Parry, true));
        Eq("Dash butun okumalari sifirlar", PlayerDefenseReach.All, PlayerDefenseReading.Reach(CombatFactKind.Dodge, true));
        Eq("Gard yalniz gardlanan saldiranin okumasini", PlayerDefenseReach.Owner, PlayerDefenseReading.Reach(CombatFactKind.Guarded, true));
        Eq("ikincil olgu okumaya dokunmaz", PlayerDefenseReach.None, PlayerDefenseReading.Reach(CombatFactKind.Parry, false));
        Eq("isabet savunma degil", PlayerDefenseReach.None, PlayerDefenseReading.Reach(CombatFactKind.HitLanded, true));

        // Okuma: gardlanmayan Duelist'in okumasi surer.
        AttackPressure duelist = new AttackPressure();
        AttackPressure melee = new AttackPressure();
        V3ESpam(duelist, 5);
        V3ESpam(melee, 5);
        float at = 4 * 0.45f + 0.05f;
        float before = duelist.Readability(at);
        if (PlayerDefenseReading.Reach(CombatFactKind.Guarded, true) == PlayerDefenseReach.Owner) melee.NotePlayerDefense();
        Check("gardlanan saldiranin okumasi sifirlanir", melee.Readability(at) < 0.01f);
        Check("oteki okuyucunun okumasi gard yuzunden silinmez (" + before.ToString("0.00") + ")", before >= 0.82f && Math.Abs(duelist.Readability(at) - before) < 1e-4f);
    }

    private static void V3RShiftedStepReasked()
    {
        // Yalniz Dash'le savunulan darbeler: Dash dokunulmazligi ilk darbeye ortalanir (0.16, pay 0.02): +0.06 sn icindeki
        // ikinci darbeyi de kapsar.
        DefenseProfile p = V3RParry();
        AttackDefinition u1 = V3RMove("u1", 0.2f, false, false), u2 = V3RMove("u2", 1.3f, false, false), v = V3RMove("v", 0.5f, false, false);
        StrikeSchedule s = new StrikeSchedule();
        s.Admit(1, new List<StrikeStep> { new StrikeStep { move = u1, windup = 0.2f }, new StrikeStep { move = u2, windup = 1.3f } }, 0f, p);
        List<StrikeStep> vSteps = new List<StrikeStep> { new StrikeStep { move = v, windup = 0.5f } };
        Check("ikinci dusman planli zincirin yanina yerlesir (tek Dash)", s.CanAdmit(2, vSteps, 1.36f, p));
        s.Admit(2, vSteps, 1.36f, p);
        Check("plan: 1.86 ve 1.9 tek Dash'le", s.Count == 3 && Math.Abs(s.Strikes[2].time - 1.9f) < 1e-3f, "adet=" + s.Count);
        Check("kaymasiz devam adimi sorulmadan onaylanir", s.CanConfirm(1, 1.9f, 1.5f, p));
        Check("plani bozmayan kayma onaylanir", s.CanConfirm(1, 1.88f, 1.5f, p));
        Check("tek Dash'in kapsamindan cikaran kayma (0.05 sn) onaylanmaz: adim yeniden sorulur", !s.CanConfirm(1, 1.95f, 1.5f, p));
        Check("CanConfirm cizelgeyi degistirmez", s.Count == 3 && Math.Abs(s.Strikes[2].time - 1.9f) < 1e-3f);
        Check("planli darbesi olmayan dusman icin soru yok", s.CanConfirm(7, 3f, 1.5f, p));
        s.Cancel(1, 1.5f, false);
        Check("kaymis plan duser; yeniden soruda o an savunulamayan adim ertelenir",
            !s.CanAdmit(1, new List<StrikeStep> { new StrikeStep { move = u2, windup = 0.46f } }, 1.5f, p, true));
    }

    private static void V3RBudgetProbe()
    {
        AttackDefinition m = new AttackDefinition { id = "x", minRange = 0f, maxRange = 3f, threatCost = 2 };
        BrainContext c = new BrainContext { distance = 1.5f, lineOfSight = true, budgetAvailable = 0 };
        Check("eski yol: threatCost butceden buyukse gecersiz", !UtilityBrain.IsValid(m, c, null));
        c.budgetAllows = mv => true;
        Check("V3 butce sorusu izin verirse V2 threatCost suzmez (menzilli oncelikli atis)", UtilityBrain.IsValid(m, c, null));
        c.budgetAvailable = 99;
        c.budgetAllows = mv => false;
        Check("V3 butce sorusu reddederse butce rakami gecersiz kilmaz", !UtilityBrain.IsValid(m, c, null));
        AttackDefinition guard = new AttackDefinition { id = "g", minRange = 0f, maxRange = 3f, tags = AttackTag.NonAttack, threatCost = 0 };
        Check("saldiri olmayan hamle butceye sorulmaz", UtilityBrain.IsValid(guard, c, null));

        // Kira modu: oncelikli istek saldirgan yeri kuralina girmez (eski Legacy yoklamasi Queued sorardi).
        ThreatBudget b = new ThreatBudget { Capacity = 6, MaxAttackers = 2, HeavyGapSeconds = 0.6f };
        b.TryReserve(1, new ThreatRequest { cost = 1, duration = 2f, mode = ThreatLeaseMode.Queued }, 0f);
        b.TryReserve(2, new ThreatRequest { cost = 1, duration = 2f, mode = ThreatLeaseMode.Queued, shape = ThreatShape.Heavy, heavy = true }, 0f);
        Check("eski yoklama: yerler doluyken sirali soru reddeder", !b.CanReserve(3, ThreatRequest.Legacy(1, 1f, false), 0.1f));
        Check("V3 yoklama: menzilli oncelikli atis yer kuralina girmez", b.CanReserve(3, new ThreatRequest { cost = 1, duration = 1f, mode = ThreatLeaseMode.Priority }, 0.1f));
        ThreatBudget g = new ThreatBudget { Capacity = 6, MaxAttackers = 4, HeavyGapSeconds = 0.6f };
        g.TryReserve(1, new ThreatRequest { cost = 2, duration = 2f, mode = ThreatLeaseMode.Queued, shape = ThreatShape.Heavy, heavy = true }, 0f);
        Check("eski yoklama: maliyet 2 agir sayilir, agir aralikta reddedilir", !g.CanReserve(2, ThreatRequest.Legacy(2, 1f, false), 0.1f));
        Check("V3 yoklama: zincir agir aralik kuralina girmez", g.CanReserve(2, new ThreatRequest { cost = 2, duration = 1f, mode = ThreatLeaseMode.Queued, shape = ThreatShape.Chain }, 0.1f));
    }
}
