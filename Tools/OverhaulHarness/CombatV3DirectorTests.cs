using System;
using System.Collections.Generic;

// Combat V3 P7: direktor, adalet ve yogunluk (combat-v3-teknik-plan.md P7; tasarim 6.2, 6.3).
public static partial class Program
{
    private static void CombatV3DirectorGroups()
    {
        Group("V3-P7a StrikeFairness V3 savunma modeli", V3FairnessModel);
        Group("V3-P7b yonlu savunma, Gard, Parry'ye dayanan zincir", V3FairnessDirectional);
        Group("V3-P7c gorunur zorunlu kilit ve cezalandirma", V3FairnessLocks);
        Group("V3-P7d mermiler cizelgede", V3FairnessProjectiles);
        Group("V3-P7e tehdit karmasikligi", V3Complexity);
        Group("V3-P7f butce kiplari: oncelikli, zorunlu, sifir saldirgan yok", V3BudgetModes);
        Group("V3-P7g kalabalik rolleri", V3Roles);
        Group("V3-P7h yogunluk olum odulu (XP)", V3DensityReward);
    }

    private static Strike V3S(float t, int owner, int chain, float angle = float.NaN, bool parryable = true)
    {
        Strike k = new Strike { time = t, ownerId = owner, chainId = chain, parryable = parryable };
        if (!float.IsNaN(angle)) { k.hasAngle = true; k.angle = angle; }
        return k;
    }

    private static void V3FairnessModel()
    {
        ActionRules r = new ActionRules();
        DefenseProfile p = DefenseProfile.Parry(r, 0.22f, 0.65f, 0.18f, 0.05f, 0.5f);
        NearEq("Parry hazirligi V3 0.03", 0.03f, p.handStartup);
        NearEq("normal basari beklemesi 0.18 (uzun baglam beklemesi yok)", 0.18f, p.handCooldown);
        NearEq("Dash baslangici 0.02 (dokunulmazlik yok)", 0.02f, p.dashStartup);
        NearEq("Dash dokunulmazligi V3 0.16", 0.16f, p.dashCover);
        NearEq("hareketli pencere x0.85", 0.85f, p.MovingWindow);
        NearEq("hareketli basari beklemesi x1.5", 1.5f, p.movingSuccessCooldownMultiplier);
        NearEq("Insan sektoru 55 - pay 10", 45f, p.handHalfAngle);
        NearEq("Gard kapasitesi 100", 100f, p.guardCapacity);
        DefenseProfile d = DefenseProfile.BloodAccept(r, 0.22f, 0.65f, 0.18f, 1f);
        NearEq("Kanli Kabul sektoru 45 - pay 10", 35f, d.handHalfAngle);
        NearEq("Kanli Durus gard tuketimi x1.3", 1.3f, d.guardCostMultiplier);
        Check("Kanli Kabul zinciri kesmez, kabul edilemeyeni karsilamaz", !d.handStopsChain && d.handAnswersUnparryable);

        DefenseSolver s = new DefenseSolver();
        // Dash baslangic evresi dokunulmaz degil: tek Dash 0.16'dan uzun aralikli iki darbeyi kapsayamaz.
        List<Strike> two = new List<Strike> { V3S(1f, 1, 1, float.NaN, false), V3S(1.2f, 2, 2, float.NaN, false) };
        Check("0.2 sn arayla iki savusturulamaz darbe tek Dash'le savunulamaz", !s.Solve(two, p));
        List<Strike> close = new List<Strike> { V3S(1f, 1, 1, float.NaN, false), V3S(1.06f, 2, 2, float.NaN, false) };
        Check("0.06 sn arayla iki savusturulamaz darbe tek Dash dokunulmazligina sigar", s.Solve(close, p));
        // Kisa basari beklemesi: ayni yonden 0.45 sn arayla gelen uc darbe art arda Parry'lenir (V2'de 0.96 sn bekleme).
        List<Strike> three = new List<Strike> { V3S(1f, 1, 1), V3S(1.45f, 2, 2), V3S(1.9f, 3, 3) };
        for (int i = 0; i < three.Count; i++) { Strike k = three[i]; k.notDodgeable = true; three[i] = k; }
        Check("V3: 0.45 sn arayla uc ayri saldirgan Parry'yle karsilanir", s.Solve(three, p));
        DefenseProfile v2like = p; v2like.handCooldown = 1.2f; v2like.guardCapacity = 0f;
        Check("V2 beklemesiyle (1.2 sn) ayni dizi savunulamazdi", !s.Solve(three, v2like));
    }

    private static void V3FairnessDirectional()
    {
        DefenseProfile p = DefenseProfile.Parry(new ActionRules(), 0.22f, 0.65f, 0.18f, 0.05f, 0.5f);
        DefenseSolver s = new DefenseSolver();
        // Iki farkli saldirgan, ayni anda; Dash yok (yalniz el savunmasi sinanir).
        List<Strike> near = new List<Strike> { V3S(1f, 1, 1, 0f), V3S(1.05f, 2, 2, 30f) };
        List<Strike> far = new List<Strike> { V3S(1f, 1, 1, 0f), V3S(1.05f, 2, 2, 120f) };
        foreach (List<Strike> l in new[] { near, far })
            for (int i = 0; i < l.Count; i++) { Strike k = l[i]; k.notDodgeable = true; l[i] = k; }
        Check("ayni sektordeki iki saldirgan tek pencereyle karsilanir", s.Solve(near, p));
        Check("farkli yonden (120 derece) iki eszamanli darbe tek pencereyle karsilanmaz", !s.Solve(far, p));
        List<Strike> unknown = new List<Strike> { V3S(1f, 1, 1), V3S(1.05f, 2, 2) };
        for (int i = 0; i < unknown.Count; i++) { Strike k = unknown[i]; k.notDodgeable = true; unknown[i] = k; }
        Check("yon bilinmiyorsa eski kural: farkli saldirgan ayri pencere ister", !s.Solve(unknown, p));
        Check("yon bilinmiyorsa ayni saldiranin darbeleri paylasilir", s.Solve(new List<Strike> { V3S(1f, 1, 1), V3S(1.05f, 1, 1) }, p));

        // Parry'ye dayanan zincir: normal Parry kesmez, sonraki adim cevap ister; Gard ayni yondeki devami emer.
        List<Strike> chain = new List<Strike> { V3S(1f, 1, 1, 0f), V3S(1.3f, 1, 1, 0f), V3S(1.6f, 1, 1, 0f) };
        for (int i = 0; i < chain.Count; i++) { Strike k = chain[i]; k.notDodgeable = true; k.survivesParry = true; chain[i] = k; }
        Check("Parry'ye dayanan zincir Parry + Gard ile savunulur", s.Solve(chain, p));
        DefenseProfile noGuard = p; noGuard.guardCapacity = 0f;
        Check("Gardsiz model ayni zinciri savunamaz (devam adimlari cevap ister)", !s.Solve(chain, noGuard));
        List<Strike> cut = new List<Strike>(chain);
        for (int i = 0; i < cut.Count; i++) { Strike k = cut[i]; k.survivesParry = false; cut[i] = k; }
        Check("Parry'ye dayanmayan zincir ilk Parry'de kesilir (gardsiz da savunulur)", s.Solve(cut, noGuard));
        bool shared = s.Solve(chain, p);
        bool guardUsed = false;
        foreach (DefenseStep q in s.Plan) guardUsed |= q.guard;
        Check("plan Parry'den sonra Gard'i tutar", shared && guardUsed);

        // Gard kapasitesi: agir devam adimlari kapasiteyi bitirir (sifira inen gard kirilir: cevap sayilmaz).
        List<Strike> fast = new List<Strike> { V3S(1f, 1, 1, 0f), V3S(1.2f, 1, 1, 0f), V3S(1.27f, 1, 1, 0f) };
        for (int i = 0; i < fast.Count; i++) { Strike k = fast[i]; k.notDodgeable = true; k.survivesParry = true; fast[i] = k; }
        Check("hizli iki normal devam gardla emilir (100 - 28 - 28)", s.Solve(fast, p));
        List<Strike> heavy = new List<Strike>(fast);
        for (int i = 0; i < heavy.Count; i++) { Strike k = heavy[i]; k.heavy = true; heavy[i] = k; }
        Check("hizli iki agir devam (50 + 50) gardi kirar: savunulamaz", !s.Solve(heavy, p));
        List<Strike> back = new List<Strike>(chain);
        Strike b2 = back[1]; b2.angle = 180f; back[1] = b2;
        Check("arkadan gelen devam adimi gardla karsilanmaz (yeniden Parry de yetismez)", !s.Solve(back, p));
        List<Strike> notG = new List<Strike>(chain);
        for (int i = 1; i < notG.Count; i++) { Strike k = notG[i]; k.notGuardable = true; notG[i] = k; }
        Check("gardlanamaz devam adimlari gardla karsilanmaz", !s.Solve(notG, p));
    }

    private static void V3FairnessLocks()
    {
        DefenseProfile p = DefenseProfile.Parry(new ActionRules(), 0.22f, 0.65f, 0.18f, 0.05f, 0.5f);
        DefenseSolver s = new DefenseSolver();
        DefenseStart locked = DefenseStart.None;
        locked.handLockedUntil = 10.55f; // dusman Perfect Parry'si: Parry 0.55, Dash 0.45
        locked.dashLockedUntil = 10.45f;
        Strike k = V3S(10.35f, 1, 1); k.fresh = true;
        List<Strike> one = new List<Strike> { k };
        Eq("kilitsiz oyuncu 0.35 sn sonraki darbeyi savunur", DefenseSolver.Result.Ok, s.Evaluate(one, p, 10f));
        Eq("kilitli oyuncuya cevapsiz darbe verilmez", DefenseSolver.Result.Fail, s.Evaluate(one, p, 10f, 0f, locked));
        Strike pun = k; pun.concede = true;
        Eq("acik cezalandirma hamlesi kilit icinde cevapsiz kalabilir", DefenseSolver.Result.Ok, s.Evaluate(new List<Strike> { pun }, p, 10f, 0f, locked));
        Strike pun2 = pun; pun2.ownerId = 2; pun2.chainId = 2; pun2.time = 10.38f;
        Eq("ikinci bir cezalandirici ayni kilitte cevapsiz darbe veremez", DefenseSolver.Result.Fail,
            s.Evaluate(new List<Strike> { pun, pun2 }, p, 10f, 0f, locked));
        Strike late = pun; late.time = 10.9f;
        Eq("kilitten sonra inen cezalandirma darbesi savunulabilir olmali (savunulur)", DefenseSolver.Result.Ok,
            s.Evaluate(new List<Strike> { late }, p, 10f, 0f, locked));
        Strike lateUnanswerable = late; lateUnanswerable.notDodgeable = true; lateUnanswerable.parryable = false; lateUnanswerable.notGuardable = true;
        Eq("kilit bittikten sonra cevapsiz cezalandirma yok", DefenseSolver.Result.Fail,
            s.Evaluate(new List<Strike> { lateUnanswerable }, p, 10f, 0f, locked));

        // Cizelge: kilitli oyuncuya normal saldiri ertelenir, cezalandirma baslar.
        AttackDefinition slash = new AttackDefinition { id = "slash", windup = 0.35f, active = 0.1f, recovery = 0.4f };
        AttackDefinition punish = slash.Clone(); punish.id = "punish"; punish.tags = AttackTag.Punish;
        List<StrikeStep> normal = new List<StrikeStep> { new StrikeStep { move = slash, windup = 0.35f } };
        List<StrikeStep> punishSteps = new List<StrikeStep> { new StrikeStep { move = punish, windup = 0.35f } };
        StrikeSchedule sched = new StrikeSchedule { PlayerLocks = locked };
        Check("kilitli oyuncuya normal saldiri ertelenir", !sched.CanAdmit(1, normal, 10f, p));
        Check("cezalandirma hamlesi kilitte baslar", sched.CanAdmit(2, punishSteps, 10f, p));
        sched.PlayerLocks = DefenseStart.None;
        Check("kilit kalkinca normal saldiri baslar", sched.CanAdmit(1, normal, 10f, p));
    }

    private static void V3FairnessProjectiles()
    {
        DefenseProfile p = DefenseProfile.Parry(new ActionRules(), 0.22f, 0.65f, 0.18f, 0.05f, 0.5f);
        AttackDefinition bolt = new AttackDefinition { id = "bolt", motionIndex = 0, windup = 0.5f, active = 0.1f, recovery = 0.5f };
        foreach (AttackDefinition m in EnemyMoveLibrary.Caster()) if (m.IsAttack && EnemyMoveLibrary.IsRangedMotion(m.motionIndex)) { bolt = m; break; }
        Check("mermi hamlesi bulundu", EnemyMoveLibrary.IsRangedMotion(bolt.motionIndex));
        List<Strike> into = new List<Strike>();
        StrikeSchedule.Project(new List<StrikeStep> { new StrikeStep { move = bolt, windup = 0.5f } }, 0f, 1, 1, into);
        Eq("ucus suresi bilinmeyen mermi cizelgeye girmez (eski davranis)", 0, into.Count);
        StrikeSchedule.Project(new List<StrikeStep> { new StrikeStep { move = bolt, windup = 0.5f, travel = 0.3f } }, 0f, 1, 1, into, 90f);
        Eq("ucus suresi verilen mermi varista darbe yazar", 1, into.Count);
        NearEq("darbe ani = hazirlik + ucus", 0.5f + bolt.LeadSeconds + 0.3f, into[0].time);
        Check("mermi darbesi yonlu ve mermi", into[0].projectile && into[0].hasAngle && Math.Abs(into[0].angle - 90f) < 0.01f);

        DefenseSolver s = new DefenseSolver();
        Strike far = into[0]; far.sidestep = true; far.notDodgeable = true; far.parryable = false; far.notGuardable = true;
        Check("uzun ucan mermiden konumla kacinilir", s.Solve(new List<Strike> { far }, p));
        DefenseStart moveLock = DefenseStart.None; moveLock.moveLockedUntil = 5f;
        Eq("hareket kilidinde uzun ucan mermi de cevap ister", DefenseSolver.Result.Fail, s.Evaluate(new List<Strike> { far }, p, 0f, 0f, moveLock));

        // Ateslenmis mermi atici kesilince cizelgede kalir.
        StrikeSchedule sched = new StrikeSchedule();
        sched.Admit(1, new List<StrikeStep> { new StrikeStep { move = bolt, windup = 0.5f, travel = 0.6f } }, 0f, p, 0f);
        Eq("mermi yazildi", 1, sched.Count);
        sched.Cancel(1, 0.7f);
        Eq("ateslenmis mermi atici kesilince kalir", 1, sched.Count);
        sched.Cancel(1, 0.2f);
        StrikeSchedule s2 = new StrikeSchedule();
        s2.Admit(1, new List<StrikeStep> { new StrikeStep { move = bolt, windup = 0.5f, travel = 0.6f } }, 0f, p, 0f);
        s2.Cancel(1, 0.2f);
        Eq("ateslenmeden kesilen atisin mermisi duser", 0, s2.Count);
    }

    private static void V3Complexity()
    {
        ThreatComplexityRules r = new ThreatComplexityRules();
        AttackDefinition light = new AttackDefinition { weight = ThreatWeight.Light, parryable = true };
        AttackDefinition heavy = new AttackDefinition { weight = ThreatWeight.Heavy, parryable = false };
        AttackDefinition area = new AttackDefinition { weight = ThreatWeight.Area, parryable = false };
        AttackDefinition stance = new AttackDefinition { tags = AttackTag.NonAttack };
        Eq("tek hafif darbe basit", ThreatShape.Simple, ThreatComplexity.Classify(light, 1, false));
        Eq("tek mermi basit", ThreatShape.Simple, ThreatComplexity.Classify(light, 1, true));
        Eq("zincir orta", ThreatShape.Chain, ThreatComplexity.Classify(light, 3, false));
        Eq("agir", ThreatShape.Heavy, ThreatComplexity.Classify(heavy, 1, false));
        Eq("alan", ThreatShape.Area, ThreatComplexity.Classify(area, 1, false));
        Eq("savusturulamaz zincir ozel", ThreatShape.Special, ThreatComplexity.Classify(heavy, 3, false));
        Eq("saldiri olmayan basit", ThreatShape.Simple, ThreatComplexity.Classify(stance, 1, false));

        List<ThreatLeaseView> active = new List<ThreatLeaseView> { new ThreatLeaseView { ownerId = 1, shape = ThreatShape.Simple, hasAngle = true, angle = 0f } };
        Eq("basit tehdit 1", 1, ThreatComplexity.Cost(r, ThreatShape.Simple, true, 180f, 2, active));
        Eq("ayni yonden agir 2", 2, ThreatComplexity.Cost(r, ThreatShape.Heavy, true, 30f, 2, active));
        Eq("farkli yonden agir 3", 3, ThreatComplexity.Cost(r, ThreatShape.Heavy, true, 150f, 2, active));
        Eq("kendi kirasi sayilmaz", 2, ThreatComplexity.Cost(r, ThreatShape.Heavy, true, 150f, 1, active));
        List<ThreatLeaseView> spec = new List<ThreatLeaseView> { new ThreatLeaseView { ownerId = 1, shape = ThreatShape.Area, hasAngle = true, angle = 0f } };
        Eq("ayni yonden ortusen ozel tehdit cok yuksek (3 + 1)", 4, ThreatComplexity.Cost(r, ThreatShape.Area, true, 10f, 2, spec));
        Eq("farkli yonden ortusen ozel tehdit (3 + 1 + 1)", 5, ThreatComplexity.Cost(r, ThreatShape.Special, true, 120f, 2, spec));
        Eq("farkli yonden basit, agir varken (1 + 1)", 2, ThreatComplexity.Cost(r, ThreatShape.Simple, true, 120f, 2, spec));

        // Kapasite 4: uc basit ya da bir karmasik tehdit sigar.
        ThreatBudget b = new ThreatBudget { Capacity = 4, MaxAttackers = 3, HeavyGapSeconds = 0f };
        int granted = 0;
        for (int e = 1; e <= 4; e++)
            if (b.TryReserve(e, new ThreatRequest { cost = 1, duration = 2f, mode = ThreatLeaseMode.Queued, shape = ThreatShape.Simple }, 0f)) granted++;
        Eq("uc basit saldirgan ayni anda (yumusak tavan 3)", 3, granted);
        ThreatBudget c = new ThreatBudget { Capacity = 4, MaxAttackers = 3, HeavyGapSeconds = 0f };
        c.TryReserve(1, new ThreatRequest { cost = 4, duration = 2f, mode = ThreatLeaseMode.Queued, shape = ThreatShape.Special, heavy = true }, 0f);
        Check("ozel tehdit surerken basit tehdit bile bekler", !c.TryReserve(2, new ThreatRequest { cost = 1, duration = 1f, mode = ThreatLeaseMode.Queued }, 0.1f));
        ThreatBudget g = new ThreatBudget { Capacity = 8, MaxAttackers = 4, HeavyGapSeconds = 0.6f };
        g.TryReserve(1, new ThreatRequest { cost = 2, duration = 2f, mode = ThreatLeaseMode.Queued, shape = ThreatShape.Chain }, 0f);
        Check("zincir agir aralik kuralina girmez", g.TryReserve(2, new ThreatRequest { cost = 2, duration = 2f, mode = ThreatLeaseMode.Queued, shape = ThreatShape.Heavy, heavy = true }, 0.1f));
        Check("iki agir arasinda aralik kurali", !g.TryReserve(4, new ThreatRequest { cost = 1, duration = 1f, mode = ThreatLeaseMode.Queued, shape = ThreatShape.Heavy, heavy = true }, 0.2f));
    }

    private static void V3BudgetModes()
    {
        ThreatBudget b = new ThreatBudget { Capacity = 4, MaxAttackers = 2, HeavyGapSeconds = 0f, StarvationSeconds = 2.5f };
        ThreatRequest q1 = new ThreatRequest { cost = 2, duration = 1f, mode = ThreatLeaseMode.Queued };
        b.TryReserve(1, q1, 0f);
        b.TryReserve(2, q1, 0f);
        ThreatRequest boss = new ThreatRequest { cost = 3, duration = 2f, mode = ThreatLeaseMode.Priority, shape = ThreatShape.Area, heavy = true };
        Check("V3: oncelikli kira (boss) kapasite doluyken reddedilir (butce icinde)", !b.TryReserve(9, boss, 0.1f));
        Check("V3: kiralar bitince oncelikli kira sira beklemeden alir", b.TryReserve(9, boss, 1.1f));
        Check("V3: boss saldirirken destekci kapasite disina cikamaz", !b.TryReserve(3, q1, 1.2f));
        ThreatRequest ranged = new ThreatRequest { cost = 1, duration = 0.5f, mode = ThreatLeaseMode.Priority };
        Check("V3: menzilli oncelikli kira bos kapasiteye saldirgan yerinden bagimsiz girer", b.TryReserve(5, ranged, 1.2f));
        Check("V3: menzilli ikinci atis kapasiteyi asamaz", !b.TryReserve(6, ranged, 1.25f));
        ThreatRequest fuse = new ThreatRequest { cost = 1, duration = 0.5f, mode = ThreatLeaseMode.Mandatory };
        Check("zorunlu kira (fitil) her zaman", b.TryReserve(7, fuse, 1.3f));

        // Aclik: uzun bekleyen siradaki dusmanin payi oncelikli kiraya karsi da ayrilir (sonsuza dek bekleyen yok).
        ThreatBudget c = new ThreatBudget { Capacity = 3, MaxAttackers = 3, HeavyGapSeconds = 0f, StarvationSeconds = 1f };
        c.TryReserve(1, new ThreatRequest { cost = 2, duration = 1.5f, mode = ThreatLeaseMode.Queued }, 0f);
        Check("siradaki pahali istek bekler", !c.TryReserve(2, new ThreatRequest { cost = 2, duration = 1f, mode = ThreatLeaseMode.Queued }, 0.1f));
        bool rangedBlocked = false;
        for (float t = 0.2f; t < 1.4f; t += 0.1f)
        {
            c.TryReserve(2, new ThreatRequest { cost = 2, duration = 1f, mode = ThreatLeaseMode.Queued }, t);
            if (t > 1.15f && !c.TryReserve(8, new ThreatRequest { cost = 1, duration = 0.2f, mode = ThreatLeaseMode.Priority }, t)) rangedBlocked = true;
        }
        Check("ac bekleyenin payi oncelikli kiraya ayrilir", rangedBlocked);
        bool granted = false;
        for (float t = 1.5f; t < 3f && !granted; t += 0.1f)
            granted = c.TryReserve(2, new ThreatRequest { cost = 2, duration = 1f, mode = ThreatLeaseMode.Queued }, t);
        Check("bekleyen sonunda saldirir", granted);

        // Sifir saldirgan yok: kapasiteden pahali tehdit bos butceye sigar.
        ThreatBudget e = new ThreatBudget { Capacity = 4, MaxAttackers = 3 };
        Check("kapasiteden pahali tehdit bos butceye sigar", e.TryReserve(1, new ThreatRequest { cost = 9, duration = 1f, mode = ThreatLeaseMode.Queued, shape = ThreatShape.Special, heavy = true }, 0f));
        Eq("kirpilan maliyet kapasite kadar", 4, e.Used(0f));

        List<ThreatLeaseView> views = new List<ThreatLeaseView>();
        ThreatBudget f = new ThreatBudget { Capacity = 4, MaxAttackers = 3 };
        f.TryReserve(3, new ThreatRequest { cost = 2, duration = 1f, mode = ThreatLeaseMode.Queued, shape = ThreatShape.Heavy, hasAngle = true, angle = 45f, heavy = true }, 0f);
        f.ActiveLeases(0.1f, views);
        Check("kira ozeti sinif ve yonu tasir", views.Count == 1 && views[0].shape == ThreatShape.Heavy && views[0].hasAngle && Math.Abs(views[0].angle - 45f) < 0.01f);
        Check("eski giris: maliyet 2 agir sayilir", ThreatRequest.Legacy(2, 1f, false).heavy && !ThreatRequest.Legacy(1, 1f, false).heavy);
        Eq("eski giris: muaf = zorunlu", ThreatLeaseMode.Mandatory, ThreatRequest.Legacy(1, 1f, true).mode);
    }

    private static RoleCandidate V3R(int id, EnemyArchetype a, float dist, float angle = 0f, bool attacking = false, EncounterRole prev = EncounterRole.None)
    {
        return new RoleCandidate { id = id, affinity = RoleAssigner.AffinityOf(a), distance = dist, angle = angle, attacking = attacking, previous = prev };
    }

    private static void V3Roles()
    {
        EncounterRoleRules r = new EncounterRoleRules();
        Dictionary<int, EncounterRole> roles = new Dictionary<int, EncounterRole>();
        List<RoleCandidate> c = new List<RoleCandidate>
        {
            V3R(1, EnemyArchetype.Melee, 3f), V3R(2, EnemyArchetype.Melee, 2f), V3R(3, EnemyArchetype.Duelist, 4f),
            V3R(4, EnemyArchetype.Berserker, 5f), V3R(5, EnemyArchetype.Assassin, 1.5f), V3R(6, EnemyArchetype.Caster, 7f),
            V3R(7, EnemyArchetype.Resonator, 6f), V3R(8, EnemyArchetype.Warden, 2.5f),
        };
        RoleAssigner.Assign(c, r, false, roles);
        Eq("en yakin yakin dovuscu baskici", EncounterRole.Pressure, roles[2]);
        Eq("hizli suikastci baskici olmaz: cezalandirici", EncounterRole.Punisher, roles[5]);
        Eq("menzilli alan kontrolcu", EncounterRole.Zone, roles[6]);
        Eq("destek destekci", EncounterRole.Support, roles[7]);
        Eq("korunacak yoldas varken muhafiz destekci", EncounterRole.Support, roles[8]);
        int flanks = 0, punishers = 0;
        foreach (var kv in roles) { if (kv.Value == EncounterRole.Flank) flanks++; if (kv.Value == EncounterRole.Punisher) punishers++; }
        Eq("iki kusatici", 2, flanks);
        Eq("fazla yakin dovuscu ve hizli cezalandirici", 2, punishers);

        RoleAssigner.Assign(new List<RoleCandidate> { V3R(1, EnemyArchetype.Warden, 3f), V3R(2, EnemyArchetype.Melee, 4f) }, r, false, roles);
        Eq("korunacak yoldas yoksa muhafiz baskici", EncounterRole.Pressure, roles[1]);
        RoleAssigner.Assign(new List<RoleCandidate> { V3R(1, EnemyArchetype.Melee, 2f, 0f, false, EncounterRole.Pressure), V3R(2, EnemyArchetype.Melee, 1.5f) }, r, false, roles);
        Eq("onceki baskici yapiskan (titreme yok)", EncounterRole.Pressure, roles[1]);
        RoleAssigner.Assign(new List<RoleCandidate> { V3R(1, EnemyArchetype.Melee, 1f), V3R(2, EnemyArchetype.Melee, 5f, 0f, true) }, r, false, roles);
        Eq("saldirmakta olan baskici sayilir", EncounterRole.Pressure, roles[2]);
        RoleAssigner.Assign(new List<RoleCandidate> { V3R(1, EnemyArchetype.Assassin, 3f), V3R(2, EnemyArchetype.Assassin, 2f) }, r, false, roles);
        Eq("yalniz hizlilar kalinca biri baskici (sifir baskici yok)", EncounterRole.Pressure, roles[2]);
        RoleAssigner.Assign(new List<RoleCandidate> { V3R(1, EnemyArchetype.Melee, 1f), V3R(2, EnemyArchetype.Melee, 2f), V3R(3, EnemyArchetype.Melee, 3f) }, r, true, roles);
        Eq("kalabalikta iki baskici", EncounterRole.Pressure, roles[2]);

        AttackDefinition atk = new AttackDefinition { id = "a" };
        AttackDefinition pun = new AttackDefinition { id = "p", tags = AttackTag.Punish };
        AttackDefinition guard = new AttackDefinition { id = "g", tags = AttackTag.NonAttack };
        Check("baskici saldiriya egilir", RoleAssigner.ScoreFactor(EncounterRole.Pressure, atk, false, false, r) > 1f);
        Check("cezalandirici acikliksiz saldiriyi geciktirir", RoleAssigner.ScoreFactor(EncounterRole.Punisher, atk, false, false, r) < 1f);
        Check("cezalandirici aciklikta girer", RoleAssigner.ScoreFactor(EncounterRole.Punisher, atk, true, false, r) > 1f);
        Check("cezalandirici cezalandirma hamlesini one cikarir", RoleAssigner.ScoreFactor(EncounterRole.Punisher, pun, false, true, r) > 1.5f);
        Check("destekci saldiri olmayan hamleye egilir", RoleAssigner.ScoreFactor(EncounterRole.Support, guard, false, false, r) > 1f);
        NearEq("rolsuz etkisiz", 1f, RoleAssigner.ScoreFactor(EncounterRole.None, atk, true, true, r));
        BrainContext ctx = new BrainContext { distance = 1.5f, lineOfSight = true, budgetAvailable = 9 };
        AttackDefinition m = new AttackDefinition { id = "x", minRange = 0f, maxRange = 3f };
        float baseScore = UtilityBrain.Score(m, ctx);
        ctx.role = EncounterRole.Pressure;
        NearEq("UtilityBrain rol carpanini uygular", baseScore * r.pressureAttack, UtilityBrain.Score(m, ctx));
        NearEq("kusatici baskicinin yaninda (100 derece)", 100f, RoleAssigner.FlankAngle(0f, 80f, r));
        NearEq("kusatici kendi tarafini secer", 260f, RoleAssigner.FlankAngle(0f, 250f, r));
        NearEq("aciya sinirli adim", 10f, RoleAssigner.StepToward(0f, 90f, 10f));
    }

    private static void V3DensityReward()
    {
        SkillTreeRules rules = new SkillTreeRules();
        SkillTreeSaveState s = new SkillTreeSaveState();
        SkillXpLedger plain = new SkillXpLedger(s);
        plain.Handle(new CombatFact { kind = CombatFactKind.Kill, rootId = 501, enemyId = 3, quality = ThreatQuality.Normal }, SkillFormKind.None, 2);
        int basic = rules.GetXp(s, SkillTreeIds.Overdrive);
        SkillTreeSaveState s2 = new SkillTreeSaveState();
        SkillXpLedger scaled = new SkillXpLedger(s2);
        scaled.KillXpScale = f => 2f;
        scaled.Handle(new CombatFact { kind = CombatFactKind.Kill, rootId = 502, enemyId = 3, quality = ThreatQuality.Normal }, SkillFormKind.None, 2);
        Check("olum XP'si tabanda verilir", basic > 0, "xp=" + basic);
        Eq("kucultulen dalgada dusman basi olum XP'si oda payini tasir (x2)", basic * 2, rules.GetXp(s2, SkillTreeIds.Overdrive));
        SkillTreeSaveState s3 = new SkillTreeSaveState();
        SkillXpLedger other = new SkillXpLedger(s3);
        other.KillXpScale = f => 2f;
        other.Handle(new CombatFact { kind = CombatFactKind.Dodge, rootId = 503, enemyId = 3, quality = ThreatQuality.Normal }, SkillFormKind.None, 0);
        Eq("yogunluk carpani yalniz olum olgusuna", 10, rules.GetXp(s3, SkillTreeIds.Dash));
        SkillTreeSaveState s4 = new SkillTreeSaveState();
        SkillXpLedger low = new SkillXpLedger(s4);
        low.KillXpScale = f => 0.3f;
        low.Handle(new CombatFact { kind = CombatFactKind.Kill, rootId = 504, enemyId = 3, quality = ThreatQuality.Normal }, SkillFormKind.None, 2);
        Eq("buyuyen oda olum XP'sini kucultmez (1 alti yok)", basic, rules.GetXp(s4, SkillTreeIds.Overdrive));
    }
}
