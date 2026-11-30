using System;
using System.Collections.Generic;

// Combat V3 P2 "Oyuncu savunmasi": yonlu sektor (komut ani yonu, temas/yaklasma vektoru, mermide hizin tersi), sonuc sinifi
// (bosa / yanlis yon / normal / Perfect) ve beklemeleri, sag tik tutma = Gard / Kanli Durus (ceza kilidini asamaz),
// Kanli Kabul uc kademesi, Gard isabeti odulsuz, manuel Riposte, zengin Parry tepkisi verisi, savunma darbe girdileri.
// Sayilar combat-v3-teknik-plan.md bolum 3 (CombatCoreRules kod varsayilanlari).
public static partial class Program
{
    static void CombatV3DefenseGroups()
    {
        Group("V3-P2-0 Bolum 3 savunma sayilari", P2Numbers);
        Group("V3-P2-1 Yonlu sektor", P2Sector);
        Group("V3-P2-2 Savunma penceresi ve sonuc sinifi", P2Window);
        Group("V3-P2-3 Sonuca bagli bekleme ve Gard kilidi (cozucu)", P2OutcomeInResolver);
        Group("V3-P2-4 Sag tik tutma: Parry -> Gard -> Parry", P2HoldChain);
        Group("V3-P2-5 Kanli Kabul uc kademesi", P2BloodAccept);
        Group("V3-P2-6 Gard / Kanli Durus isabeti", P2GuardHit);
        Group("V3-P2-7 Parry tepkisi verisi", P2ReactionData);
        Group("V3-P2-8 Savunma darbe girdileri", P2Impact);
        Group("V3-P2-9 Odul, ceza ve manuel Riposte", P2Rewards);
        Group("V3-P2-10 Inceleme: gard kirilmasi, tutma zinciri, Kanli Kabul donusumu, Dash dokunulmazligi", P2ReviewFixes);
    }

    // ───────────────────────── 10 ─────────────────────────
    private static void P2ReviewFixes()
    {
        ActionRules r = new ActionRules();

        // Gard kirilmasi: kiran isabet karsilanmayan kismi gecirir (gard bedava degil).
        GuardHitPlan full = PlayerGuardRules.Plan(r, false, ThreatForce.Heavy, 50f);
        GuardHitPlan same = PlayerGuardRules.ApplyBreak(r, full, false, 80f, 50f, 50f);
        Check("kapasite yetiyorsa plan degismez (tam blok)", !same.breaks && same.damageTaken == 0f && !same.partial);
        GuardHitPlan atZero = PlayerGuardRules.ApplyBreak(r, full, false, 0f, 50f, 50f);
        Check("bos gardla agir isabet: tam hasar gecer", atZero.breaks && atZero.partial && atZero.damageTaken == 50f
            && atZero.damageTaken01 == 1f && atZero.overflow01 == 1f);
        GuardHitPlan part = PlayerGuardRules.ApplyBreak(r, full, false, 40f, 50f, 50f);
        NearEq("40 kapasite, 50 tuketim: %20 gecer", 10f, part.damageTaken, 1e-3f);
        Check("kiran isabet sendeleme direnci vermez", !part.staggerResisted && part.knockback);
        GuardHitPlan exact = PlayerGuardRules.ApplyBreak(r, PlayerGuardRules.Plan(r, false, ThreatForce.Normal, 20f), false, 28f, 28f, 20f);
        Check("tam tukenen kapasite: kirilir ama hasar gecmez", exact.breaks && exact.damageTaken == 0f && !exact.partial);
        GuardHitPlan stance = PlayerGuardRules.Plan(r, true, ThreatForce.Normal, 20f);
        float sCost = r.GuardCost(ThreatForce.Normal) * stance.costMultiplier;
        GuardHitPlan sBreak = PlayerGuardRules.ApplyBreak(r, stance, true, sCost * 0.5f, sCost, 20f);
        NearEq("Kanli Durus kirilmasi: yari karsilanir, karsilananin %55'i engellenir", 20f * (1f - 0.55f * 0.5f), sBreak.damageTaken, 1e-3f);
        Check("Kanli Durus kirilmasi kismi hasar ve direncsiz", sBreak.partial && !sBreak.staggerResisted);

        // Senaryo (inceleme #1/#11): sag tik hep basili, her 1.3 sn agir darbe. Kiran isabet gecer, gard ~0 iken yeniden
        // acilamaz; dolum gercekten olunca acilir.
        PlayerGuard g = new PlayerGuard(r);
        g.BeginHold(0f);
        g.Absorb(ThreatForce.Heavy, 0f);
        GuardHitResult br = g.Absorb(ThreatForce.Heavy, 1.3f);
        Check("ikinci agir isabet kirar", br.broken);
        GuardHitPlan brPlan = PlayerGuardRules.ApplyBreak(r, PlayerGuardRules.Plan(r, false, ThreatForce.Heavy, 50f), false, br.before, br.cost, 50f);
        Check("kiran isabet (tam tukenen 50) hasarsiz kirilir, sonraki aciklik kilitte", brPlan.breaks && brPlan.damageTaken == 0f);
        float lockEnd = 1.3f + r.punishGuardBreak.guard;
        Check("kilit bitince gard ~0: Gard baslamaz", !PlayerGuardRules.CanStart(r, g.Value(lockEnd + 0.01f)));
        float regenAt = 1.3f + r.guardRegenDelaySeconds + r.guardMinStartCapacity / r.guardRegenPerSecond;
        Check("dolum esige ulasmadan Gard baslamaz", !PlayerGuardRules.CanStart(r, g.Value(regenAt - 0.1f)));
        Check("gercek dolumdan sonra Gard baslar", PlayerGuardRules.CanStart(r, g.Value(regenAt + 0.02f)));
        g.BeginHold(regenAt + 0.02f);
        GuardHitResult next = g.Absorb(ThreatForce.Heavy, regenAt + 0.5f);
        GuardHitPlan nextPlan = PlayerGuardRules.ApplyBreak(r, PlayerGuardRules.Plan(r, false, ThreatForce.Heavy, 50f), false, next.before, next.cost, 50f);
        Check("dusuk kapasiteyle acilan gard agir isabette kirilir ve hasarin cogu gecer", next.broken && nextPlan.damageTaken > 25f);
        Check("dolu gard baslar", PlayerGuardRules.CanStart(r, new PlayerGuard(r).Value(0f)));

        // Tutma zinciri (inceleme #8): Parry penceresinde basilan saldiri, pencere kapaninca kendiliginden baslayan Gard
        // tarafindan silinmez; yasal olunca cikar ve Gard'i keser.
        ActionResolver a = new ActionResolver(r);
        a.Begin(P2Parry(r), a.Request(ActionKind.Parry, 0f), 0.18f, 0f);
        Eq("pencerede tiklanan saldiri tampona", ActionVerdict.Buffered, a.Request(ActionKind.Attack, 0.10f).verdict);
        float close = a.Hand.ActiveStart + r.parryWindowSecondsV3;
        a.SetOutcomeCooldown(ActionKind.Parry, 0.18f);
        a.CutActive(ActionKind.Parry, close);
        ActionDecision hold = a.RequestHoldChain(ActionKind.Guard, close + 0.001f, 1f, 0f);
        Check("tutma Gard'i kabul", hold.Accepted && hold.hasAim);
        Check("tutma Gard'i sonradan basilan saldiriyi silmez", a.IsBuffered(ActionKind.Attack));
        a.Begin(ActionSpec.Hold(ActionKind.Guard, 0f, r.guardReleaseRecovery), hold, 0f, close + 0.001f);
        ActionDecision rel;
        Check("saldiri tampondan cikar ve Gard'i keser", a.TryReleaseBuffer(close + 0.01f, out rel) && rel.kind == ActionKind.Attack
            && rel.cancels == ActionKind.Guard);
        a = new ActionResolver(r);
        a.Lock(ActionKind.Guard, 1f, 0f);
        Check("tutma Gard'i yasal degilken tampona alinmaz", !a.RequestHoldChain(ActionKind.Guard, 0.1f, 1f, 0f).Accepted
            && !a.IsBuffered(ActionKind.Guard));
        // Karsilastirma: normal kabul (DropSuperseded) eski davranis, basistan once basilan saldiriyi atar.
        a = new ActionResolver(r);
        a.Begin(P2Parry(r), a.Request(ActionKind.Parry, 0f), 0.18f, 0f);
        a.Request(ActionKind.Attack, 0.10f);
        a.CutActive(ActionKind.Parry, close);
        a.Request(ActionKind.Guard, close + 0.001f);
        Check("dogrudan Gard istegi eski saldiriyi eskitir (karsilastirma)", !a.IsBuffered(ActionKind.Attack));

        // Kanli Kabul donusumu (inceleme #9): Tempo ve Karsilik Gucu donusen hasardan, Perfect daha cok.
        TempoEconomyRules er = new TempoEconomyRules();
        DefenseBudget budget = new DefenseBudget(er);
        BloodAcceptResult n40 = BloodAcceptMath.Resolve(r, DefenseOutcomeClass.Normal, 40f);
        BloodAcceptResult p5 = BloodAcceptMath.Resolve(r, DefenseOutcomeClass.Perfect, 5f);
        CombatFact fn = new CombatFact { kind = CombatFactKind.BloodAccept, magnitude = n40.converted, rootId = 1, time = 0f };
        CombatFact fp = new CombatFact { kind = CombatFactKind.BloodAccept, magnitude = p5.converted, rootId = 2, time = 0f };
        NearEq("normal 40 hasar: 12 donusur -> 12 Tempo", 12f, budget.BaseGain(fn), 1e-3f);
        NearEq("Perfect 5 hasar: 5 Tempo", 5f, budget.BaseGain(fp), 1e-3f);
        Check("buyuk kabul kucukten fazla verir (duz deger degil)", budget.BaseGain(fn) > budget.BaseGain(fp));
        CombatFact big = fn; big.magnitude = 500f;
        NearEq("Tempo tavanli", er.bloodAcceptTempoCapV3, budget.BaseGain(big), 1e-3f);
        CombatFact zero = fn; zero.magnitude = 0f;
        Check("donusum yoksa Tempo yok", budget.BaseGain(zero) == 0f);
        Check("diger turler duz kazanc", budget.BaseGain(new CombatFact { kind = CombatFactKind.Parry }) == er.gainParry);
        CounterPower cp = new CounterPower(er);
        NearEq("Karsilik Gucu donusenden (12 x 0.0125)", 12f * er.bloodAcceptCounterPerConvertedV3, cp.GainOf(fn), 1e-4f);
        NearEq("Karsilik Gucu tavanli", er.bloodAcceptCounterCapV3, cp.GainOf(big), 1e-4f);
        Check("olgudan Karsilik Gucu eklenir", cp.AddDefense(fn) > 0f && new CounterPower(er).AddDefense(fp) < cp.Multiplier - 1f + 1e-4f);
        ActionRules conv = new ActionRules { bloodAcceptConvert01 = 0.3f };
        CombatFact fh = fn; fh.magnitude = BloodAcceptMath.Resolve(conv, DefenseOutcomeClass.Normal, 40f).converted;
        Check("bloodAcceptConvert01 oyunda etkili (yarim donusum yarim Tempo)", Math.Abs(budget.BaseGain(fh) - 6f) < 1e-3f);

        // Dash dokunulmazligi (inceleme #2): engelde biten Dash'in penceresi hareketle biter.
        float from, until;
        AttackMotionMath.DashInvulnerability(0f, 0.25f, r.dashStartupSeconds, r.dashInvulnerabilitySecondsV3, r.dashExitMinSeconds, out from, out until);
        float cut = AttackMotionMath.TruncateDashInvulnerability(from, until, 0.03f);
        Check("0.03'te dusmana carpan Dash 0.1'de dokunulmaz degil", cut == 0.03f && !(0.1f >= from && 0.1f < cut));
        Eq("kesilmemis pencerede 0.1 Perfect Dash olurdu", ThreatOutcome.LastMomentDodged, ThreatLedger.DashContactOutcome(from, until, 0.1f));
        Eq("kesilen pencerede 0.1 Perfect Dash yok", ThreatOutcome.Dodged, ThreatLedger.DashContactOutcome(from, cut, 0.1f));
        float early = AttackMotionMath.TruncateDashInvulnerability(from, until, 0.01f);
        Check("baslangic evresinde kesilen Dash'te pencere bos", early == from && !(0.015f >= from && 0.015f < early));
        Check("dogal bitiste pencere degismez", AttackMotionMath.TruncateDashInvulnerability(from, until, 0.3f) == until);
    }

    // ───────────────────────── 0 ─────────────────────────
    private static void P2Numbers()
    {
        ActionRules r = new ActionRules();
        Check("Parry 0.03 / 0.18 / Perfect ilk 0.08", r.parryPrepSecondsV3 == 0.03f && r.parryWindowSecondsV3 == 0.18f
            && r.parryPerfectWindowSecondsV3 == 0.08f);
        Check("Kanli Kabul penceresi Parry ile ayni olcu", r.bloodAcceptWindowSecondsV3 == 0.18f && r.bloodAcceptPerfectWindowSecondsV3 == 0.08f);
        Check("sektor Insan 55, Iblis 45", r.parryHalfAngleHuman == 55f && r.bloodAcceptHalfAngle == 45f);
        Check("hareketli Parry x0.85 pencere, x1.5 basari beklemesi", r.movingParryWindowMultiplier == 0.85f
            && r.movingParrySuccessCooldownMultiplier == 1.5f);
        Check("Kanli Kabul Perfect beklemesi 0.05", r.BloodAcceptOutcomeCooldown(DefenseOutcomeClass.Perfect) == 0.05f
            && r.BloodAcceptOutcomeCooldown(DefenseOutcomeClass.Whiff) == r.parryCooldownWhiff);
        Check("Perfect gard hasari normalden buyuk", r.parryGuardDamagePerfect > r.parryGuardDamageNormal && r.parryGuardDamageNormal > 0f);
        Check("Perfect sersemleme carpani en az 1", r.perfectParryStunMultiplier >= 1f);
        Check("eski bosa Parry Tempo kaybi 6 korunur", r.parryMissTempoLoss == 6f);
    }

    // ───────────────────────── 1 ─────────────────────────
    private static void P2Sector()
    {
        ActionRules r = new ActionRules();
        NearEq("Insan taban yari aci", 55f, DefenseSector.HalfAngle(r, false, 1f, 1f));
        NearEq("Iblis taban yari aci", 45f, DefenseSector.HalfAngle(r, true, 1f, 1f));
        NearEq("silah ve perk carpani", 55f * 1.15f * 1.2f, DefenseSector.HalfAngle(r, false, 1.15f, 1.2f), 1e-2f);
        Check("aci sinirli", DefenseSector.HalfAngle(r, false, 10f, 10f) == DefenseSector.MaxHalfAngle
            && DefenseSector.HalfAngle(r, false, 0f, 1f) == DefenseSector.MinHalfAngle);

        // Nisan +x, sektor 55: 50 derece icinde, 60 disinda, arka disinda.
        float a50 = 50f * (float)Math.PI / 180f, a60 = 60f * (float)Math.PI / 180f;
        Check("50 derece sektor icinde", DefenseSector.Contains(1f, 0f, (float)Math.Cos(a50), (float)Math.Sin(a50), 55f));
        Check("60 derece sektor disinda (yanlis yon)", !DefenseSector.Contains(1f, 0f, (float)Math.Cos(a60), (float)Math.Sin(a60), 55f));
        Check("arkadaki tehdit korunmaz (otomatik donme yok)", !DefenseSector.Contains(1f, 0f, -1f, 0f, 55f));
        Check("sifir yon sektor icinde sayilmaz", !DefenseSector.Contains(1f, 0f, 0f, 0f, 55f));

        // Temas noktasi saldirgan merkezinden onceliklidir: saldirgan saga, bicak ustten degiyor.
        float ax, ay;
        Check("temas noktasi verilince o", DefenseSector.Approach(0f, 0f, true, 0f, 0.5f, 3f, 0f, out ax, out ay) && ax == 0f && ay == 1f);
        Check("temas yoksa yedek yon", DefenseSector.Approach(0f, 0f, false, 0f, 0f, 3f, 0f, out ax, out ay) && ax == 1f && ay == 0f);

        // Yakin dovus: savrulan bicak govdeye yandan (90 derece) degse de karsidaki dusmana yapilan Parry tutar; arkadan
        // gelen bicak one sayilmaz (temas ve kaynak birlikte).
        float w = r.meleeContactWeight01;
        Check("yandan degen bicak, ondeki dusman: sektor icinde", DefenseSector.BlendApproach(true, 0f, 1f, true, 3f, 0f, w, out ax, out ay)
            && DefenseSector.Contains(1f, 0f, ax, ay, 55f) && DefenseSector.Contains(1f, 0f, ax, ay, 45f));
        Check("yandan degen bicak, arkadaki dusman: sektor disinda", DefenseSector.BlendApproach(true, 0f, 1f, true, -3f, 0f, w, out ax, out ay)
            && !DefenseSector.Contains(1f, 0f, ax, ay, 55f));
        Check("temas agirligi 0 = saldirgan yonu", DefenseSector.BlendApproach(true, 0f, 1f, true, 3f, 0f, 0f, out ax, out ay) && ax == 1f && ay == 0f);
        Check("kaynak yoksa temas", DefenseSector.BlendApproach(true, 0f, 2f, false, 0f, 0f, w, out ax, out ay) && ay == 1f);
        Check("ikisi de yoksa yon yok", !DefenseSector.BlendApproach(false, 0f, 0f, false, 0f, 0f, w, out ax, out ay));

        // Mermi: yaklasma = hizin tersi; atanin anlik konumu hic kullanilmaz.
        Check("mermi yaklasmasi -hiz", DefenseSector.ProjectileApproach(-4f, 0f, 0f, 0f, 3f, 2f, out ax, out ay) && ax == 1f && ay == 0f);
        Check("hiz yoksa oyuncudan mermiye", DefenseSector.ProjectileApproach(0f, 0f, 0f, 0f, 0f, 2f, out ax, out ay) && ax == 0f && ay == 1f);
        // Merminin konumu sektorde (on) ama arkadan gelip on tarafa gecmis: hiz yonu karar verir.
        DefenseSector.ProjectileApproach(4f, 0f, 0f, 0f, 1f, 0f, out ax, out ay);
        Check("onden gecip arkadan gelen mermi on sektorde sayilmaz", !DefenseSector.Contains(1f, 0f, ax, ay, 55f));

        // Gard yonu fareye sinirli hizla doner.
        float x, y;
        DefenseSector.Steer(1f, 0f, 0f, 1f, 30f, out x, out y);
        NearEq("en cok 30 derece doner", 30f, (float)(Math.Atan2(y, x) * 180.0 / Math.PI), 1e-2f);
        DefenseSector.Steer(1f, 0f, 0f, -1f, 360f, out x, out y);
        Check("hedefe ulasinca durur", Math.Abs(x) < 1e-3f && Math.Abs(y + 1f) < 1e-3f);
        DefenseSector.Steer(1f, 0f, -1f, 0.01f, 0f, out x, out y);
        Check("donus kilitliyken yon degismez", x == 1f && y == 0f);
    }

    // ───────────────────────── 2 ─────────────────────────
    private static void P2Window()
    {
        DefenseWindow w = new DefenseWindow();
        Eq("kapali pencere bosa", DefenseOutcomeClass.Whiff, w.Classify(true, 0f));
        w.Open(1f, 0.08f);
        Eq("ilk 0.08 Perfect", DefenseOutcomeClass.Perfect, w.Classify(true, 1.05f));
        Eq("sonrasi Normal", DefenseOutcomeClass.Normal, w.Classify(true, 1.12f));
        Eq("perk genislemesi Perfect'i uzatir", DefenseOutcomeClass.Perfect, w.Classify(true, 1.12f, 0.05f));
        Eq("hicbir sey karsilanmazsa bosa", DefenseOutcomeClass.Whiff, w.Outcome);
        Eq("sektor disi yanlis yon", DefenseOutcomeClass.WrongDirection, w.Classify(false, 1.1f));
        Eq("yanlis yon sinifi", DefenseOutcomeClass.WrongDirection, w.Outcome);
        Check("yanlis yon olgusu pencere basina bir", w.ConsumeWrongDirectionReport() && !w.ConsumeWrongDirectionReport());
        w.Commit(DefenseOutcomeClass.Normal);
        Eq("blok yanlis yonu ezer (basari)", DefenseOutcomeClass.Normal, w.Outcome);
        w.Commit(DefenseOutcomeClass.Perfect);
        Eq("herhangi bir Perfect pencereyi Perfect yapar", DefenseOutcomeClass.Perfect, w.Outcome);
        Eq("ayni pencerede farkli tehditler", 2, w.Blocks);
        Eq("kapanis sonucu", DefenseOutcomeClass.Perfect, w.Close());
        Check("kapandi", !w.IsOpen);
        w.Open(5f, 0.08f);
        Check("yeni pencere temiz", w.Outcome == DefenseOutcomeClass.Whiff && w.Blocks == 0 && !w.HadWrongDirection && w.Serial == 2);
    }

    // ───────────────────────── 3 ─────────────────────────
    private static ActionSpec P2Parry(ActionRules r)
    {
        return ActionSpec.Make(ActionKind.Parry, r.parryPrepSecondsV3, r.parryWindowSecondsV3 + 0.05f, r.parryRecovery);
    }

    private static void P2OutcomeInResolver()
    {
        ActionRules r = new ActionRules();
        NearEq("bosa 0.75", 0.75f, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Whiff, false, false));
        NearEq("yanlis yon 0.60", 0.60f, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.WrongDirection, false, false));
        NearEq("normal 0.18", 0.18f, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Normal, false, false));
        NearEq("Perfect 0.04", 0.04f, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Perfect, false, false));
        NearEq("hareketli basari x1.5", 0.06f, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Perfect, false, true));
        NearEq("hareketli pencere x0.85", 0.18f * 0.85f, DefenseOutcomeRules.WindowSeconds(r, false, true));
        NearEq("Kanli Kabul Perfect 0.05", 0.05f, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Perfect, true, false));
        NearEq("bosa Gard kilidi = toparlanma + bekleme", 0.08f + 0.75f, DefenseOutcomeRules.GuardLockAfter(r, DefenseOutcomeClass.Whiff, false, 0.08f));
        Check("basarida Gard kilidi yok", DefenseOutcomeRules.GuardLockAfter(r, DefenseOutcomeClass.Normal, false, 0.08f) == 0f
            && DefenseOutcomeRules.GuardLockAfter(r, DefenseOutcomeClass.Perfect, false, 0.08f) == 0f);
        Check("yalniz Perfect yeniden savunma acar", DefenseOutcomeRules.AllowsRepeat(DefenseOutcomeClass.Perfect)
            && !DefenseOutcomeRules.AllowsRepeat(DefenseOutcomeClass.Normal) && !DefenseOutcomeRules.AllowsRepeat(DefenseOutcomeClass.Whiff));

        // Yurutucu akisi (ParrySystem.ApplyOutcome ile ayni): bosa pencere -> uzun bekleme ve Gard kilidi.
        ActionResolver a = new ActionResolver(r);
        a.Begin(P2Parry(r), a.Request(ActionKind.Parry, 0f), DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Normal, false, false), 0f);
        float close = a.Hand.ActiveStart + r.parryWindowSecondsV3;
        a.SetOutcomeCooldown(ActionKind.Parry, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Whiff, false, false));
        a.Lock(ActionKind.Guard, DefenseOutcomeRules.GuardLockAfter(r, DefenseOutcomeClass.Whiff, false, r.parryRecovery), close, ActionLockClass.DefenseMiss);
        a.CutActive(ActionKind.Parry, close);
        float end = a.Hand.EndTime;
        Eq("bosa sonrasi Gard'a gecilemez (ceza kilidini asamaz)", ActionVerdict.Buffered, a.Evaluate(ActionKind.Guard, close + 0.01f).verdict);
        Eq("kilit sinifi DefenseMiss", ActionLockClass.DefenseMiss, a.LockOf(ActionKind.Guard, close + 0.01f).lockClass);
        a.Tick(end + 0.01f); a.Drain(null);
        // Sonuc beklemesi baglam carpanini tasir (bu Parry odaklanmis: x0.8; inceleme: eskiden siliniyordu).
        float whiffCd = 0.75f * r.focusedCooldownMultiplier;
        NearEq("bosa: Parry 0.75 x baglam bekler", whiffCd, a.Cooldowns.Remaining("Parry", end), 1e-4f);
        Eq("bekleme bitmeden Parry yok", ActionVerdict.Buffered, a.Evaluate(ActionKind.Parry, end + whiffCd - 0.1f).verdict);
        Check("bekleme ve kilit bitince ikisi de yasal", a.Evaluate(ActionKind.Parry, end + 0.76f).Accepted
            && a.Evaluate(ActionKind.Guard, end + 0.76f).Accepted);
        Check("Dash bosa Parry'den etkilenmez", a.Evaluate(ActionKind.Dash, end + 0.01f).Accepted);

        // Normal basari: kisa bekleme, ayni pencerede yeniden Parry yok.
        a = new ActionResolver(r);
        a.Begin(P2Parry(r), a.Request(ActionKind.Parry, 0f), 0.18f, 0f);
        float mid = a.Hand.ActiveStart + 0.1f;
        Eq("normal Parry sonrasi etkin evrede yeniden basis yok", ActionVerdict.Buffered, a.Evaluate(ActionKind.Parry, mid).verdict);
        a.SetOutcomeCooldown(ActionKind.Parry, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Normal, false, false));
        a.CutActive(ActionKind.Parry, mid);
        end = a.Hand.EndTime;
        a.Tick(end + 0.01f); a.Drain(null);
        NearEq("normal: 0.18 x baglam", 0.18f * r.focusedCooldownMultiplier, a.Cooldowns.Remaining("Parry", end), 1e-4f);

        // Perfect: yeni yonle aninda yeniden Parry (etkin evrede ve toparlanmada); toparlanma alt sinira kisalir.
        a = new ActionResolver(r);
        a.Begin(P2Parry(r), a.Request(ActionKind.Parry, 0f), 0.18f, 0f);
        float perfectAt = a.Hand.ActiveStart + 0.03f;
        a.AllowRepeat(ActionKind.Parry);
        ActionDecision again = a.Request(ActionKind.Parry, perfectAt, 0f, 1f);
        Check("Perfect sonrasi yeni yonle hemen Parry", again.Accepted && again.cancels == ActionKind.Parry && again.hasAim && again.aimY == 1f);
        a.SetOutcomeCooldown(ActionKind.Parry, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Perfect, false, false));
        a.CutActive(ActionKind.Parry, perfectAt);
        float cut = a.ShortenRecovery(ActionKind.Parry, 1f, perfectAt);
        NearEq("Perfect toparlanmayi alt sinira keser", r.parryRecovery * (1f - r.minRecovery01), cut, 1e-4f);
        a.Begin(P2Parry(r), again, 0.18f, perfectAt);
        NearEq("eski pencerenin Perfect beklemesi 0.04 x baglam", 0.04f * r.focusedCooldownMultiplier, a.Cooldowns.Remaining("Parry", perfectAt), 1e-4f);
        Eq("yeni Parry calisiyor", ActionKind.Parry, a.Hand.Kind);
    }

    // ───────────────────────── 4 ─────────────────────────
    private static void P2HoldChain()
    {
        ActionRules r = new ActionRules();
        ActionResolver a = new ActionResolver(r);
        a.Begin(P2Parry(r), a.Request(ActionKind.Parry, 0f), 0.18f, 0f);
        float close = a.Hand.ActiveStart + r.parryWindowSecondsV3;
        Eq("pencere acikken tutma Gard baslatmaz", ActionVerdict.Buffered, a.Evaluate(ActionKind.Guard, close - 0.02f).verdict);
        a.SetOutcomeCooldown(ActionKind.Parry, 0.18f);
        a.CutActive(ActionKind.Parry, close);
        ActionDecision g = a.Request(ActionKind.Guard, close + 0.001f, 1f, 0f);
        Check("basarili Parry penceresi kapaninca tus basili: Gard hemen", g.Accepted && g.cancels == ActionKind.Parry);
        a.Begin(ActionSpec.Hold(ActionKind.Guard, 0f, r.guardReleaseRecovery), g, 0f, close + 0.001f);
        Eq("Gard tutuluyor", ActionPhase.Active, a.PhaseOf(ActionKind.Guard, close + 5f));
        NearEq("Parry'nin sonuc beklemesi Gard'a geciste baslar", 0.18f * r.focusedCooldownMultiplier, a.Cooldowns.Remaining("Parry", close + 0.001f), 1e-4f);
        // Birak - bas: bekleme bittiyse yeniden Parry (gecis bedeli yok).
        a.ReleaseHold(ActionKind.Guard, close + 0.5f);
        a.Tick(close + 0.51f); a.Drain(null);
        ActionDecision p = a.Request(ActionKind.Parry, close + 0.52f);
        Check("Gard birakilip basilinca yeniden Parry", p.Accepted);

        // Tamponda bekleyen Gard, tus birakilinca atilir (tutulmayan tusla Gard baslamaz).
        a = new ActionResolver(r);
        a.Lock(ActionKind.Guard, 0.5f, 0f);
        Eq("kilitliyken Gard tampona", ActionVerdict.Buffered, a.Request(ActionKind.Guard, 0.1f).verdict);
        Check("tampondaki Gard", a.IsBuffered(ActionKind.Guard));
        a.ClearBuffered(ActionKind.Guard);
        Check("ClearBuffered yalniz Gard'i atar", !a.IsBuffered(ActionKind.Guard));
        a.Begin(ActionSpec.Make(ActionKind.Attack, 0.2f, 0.1f, 0.3f), a.Request(ActionKind.Attack, 0.1f), 0f, 0.1f);
        Eq("taahhutte Parry tampona", ActionVerdict.Buffered, a.Request(ActionKind.Parry, 0.2f).verdict);
        a.ClearBuffered(ActionKind.Guard);
        Check("baska tamponlar korunur", a.IsBuffered(ActionKind.Parry));

        // Ceza kilidi (dusman Parry'si) Gard'i da acmaz.
        a = new ActionResolver(r);
        a.ApplyPunish(r.punishEnemyParry, 0f);
        Eq("dusman Parry'si sonrasi Gard kilitli", ActionVerdict.Buffered, a.Evaluate(ActionKind.Guard, 0.2f).verdict);
        Check("kilit bitince Gard", a.Evaluate(ActionKind.Guard, r.punishEnemyParry.guard + 0.01f).Accepted);
    }

    // ───────────────────────── 5 ─────────────────────────
    private static void P2BloodAccept()
    {
        ActionRules r = new ActionRules();
        BloodAcceptResult n = BloodAcceptMath.Resolve(r, DefenseOutcomeClass.Normal, 20f);
        NearEq("normal: hasarin %50'si alinir", 10f, n.taken);
        NearEq("normal: engellenen 10", 10f, n.absorbed);
        NearEq("normal: engellenenin %60'i donusur", 6f, n.converted);
        Check("normal hasarsiz degil", !n.noDamage);
        BloodAcceptResult p = BloodAcceptMath.Resolve(r, DefenseOutcomeClass.Perfect, 20f);
        Check("Perfect: can hasari yok", p.taken == 0f && p.noDamage);
        NearEq("Perfect: guc emilir (tam donusum)", 20f, p.converted);
        Check("Perfect normalden zayif degil", p.converted >= n.converted && p.taken <= n.taken);
        BloodAcceptResult wd = BloodAcceptMath.Resolve(r, DefenseOutcomeClass.WrongDirection, 20f);
        Check("yanlis yon: tam hasar, donusum yok", wd.taken == 20f && wd.converted == 0f);
        Check("bosa: tam hasar", BloodAcceptMath.Resolve(r, DefenseOutcomeClass.Whiff, 20f).taken == 20f);

        // Uygunluk: alan saldirisi kabul edilemez; yakin dovus ve mermi edilir.
        Check("alan saldirisi Kanli Kabul'e kapali", !ThreatInfo.DefaultBloodAcceptable(ThreatWeight.Area, false)
            && !ThreatInfo.Melee(1, ThreatWeight.Area, ThreatQuality.Normal, "slam").bloodAcceptable);
        Check("yakin dovus ve mermi kabul edilir", ThreatInfo.DefaultBloodAcceptable(ThreatWeight.Heavy, false)
            && ThreatInfo.DefaultBloodAcceptable(ThreatWeight.Light, true));

        // Defter: Perfect tam emme hasar uygulamaz; normal tek hasar.
        ThreatLedger l = new ThreatLedger();
        ThreatInfo light = ThreatInfo.Melee(2, ThreatWeight.Light, ThreatQuality.Normal, "slash");
        int t = l.Issue(light, 0f, 0.3f);
        Check("Kanli Kabul", l.Defend(t, ThreatOutcome.BloodAccepted, 0.3f).first);
        l.Get(t).defenseClass = DefenseOutcomeClass.Perfect;
        l.Get(t).fullyAbsorbed = true;
        Check("Perfect Kabul: hasar gecmez", !l.Get(t).TakesDamageThroughDefense && !l.RegisterHit(t, 0.3f));
        Check("Perfect Kabul savunulmus", l.Get(t).Defended && !l.Get(t).damaged);
        int t2 = l.Issue(light, 0f, 0.3f);
        l.Defend(t2, ThreatOutcome.BloodAccepted, 0.3f);
        Check("normal Kabul bir kez hasar", l.RegisterHit(t2, 0.3f) && !l.RegisterHit(t2, 0.4f));
        int ar = l.Issue(ThreatInfo.Melee(2, ThreatWeight.Area, ThreatQuality.Normal, "slam"), 0f, 0.3f);
        Check("alan saldirisi Kanli Kabul ile cozulmez", !l.Defend(ar, ThreatOutcome.BloodAccepted, 0.3f).first && l.Get(ar).IsOpen);

        // Kanli Kabul sektoru Insan'dan dar.
        Check("Iblis sektoru 45 (50 derece disarida)", !DefenseSector.Contains(1f, 0f, (float)Math.Cos(50 * Math.PI / 180), (float)Math.Sin(50 * Math.PI / 180),
            DefenseSector.HalfAngle(r, true, 1f, 1f)));
    }

    // ───────────────────────── 6 ─────────────────────────
    private static void P2GuardHit()
    {
        ActionRules r = new ActionRules();
        GuardHitPlan h = PlayerGuardRules.Plan(r, false, ThreatForce.Normal, 20f);
        Check("Insan Gard'i hasari tamamen engeller", h.damageTaken == 0f && !h.partial && h.costMultiplier == 1f);
        Check("Insan Gard'i normal isabette itmez", !h.knockback && h.staggerResisted);
        Check("agir isabet geri iter", PlayerGuardRules.Plan(r, false, ThreatForce.Heavy, 20f).knockback);
        GuardHitPlan d = PlayerGuardRules.Plan(r, true, ThreatForce.Normal, 20f);
        NearEq("Kanli Durus %55 azaltir", 9f, d.damageTaken);
        Check("Kanli Durus kismi hasar", d.partial);
        NearEq("Kanli Durus tuketimi x1.3", 1.3f, d.costMultiplier);
        Check("Kanli Durus hafif/normal sendelemeye direncli", d.staggerResisted && PlayerGuardRules.Plan(r, true, ThreatForce.Light, 5f).staggerResisted);
        GuardHitPlan dh = PlayerGuardRules.Plan(r, true, ThreatForce.Heavy, 20f);
        Check("Kanli Durus agirda direncsiz ve geri itilir (kirilabilir)", !dh.staggerResisted && dh.knockback);

        // Kapasite: Kanli Durus normal isabeti 28 x 1.3 tuketir; agir isabetler gardi kirar.
        PlayerGuard g = new PlayerGuard(r);
        g.BeginHold(0f);
        GuardHitResult hit = g.Absorb(ThreatForce.Normal, 0.1f, d.costMultiplier);
        NearEq("Kanli Durus tuketimi", 28f * 1.3f, hit.cost, 1e-3f);
        g.Absorb(ThreatForce.Heavy, 0.2f);
        GuardHitResult br = g.Absorb(ThreatForce.Heavy, 0.3f);
        Check("ard arda agir isabet gardi kirar", br.broken);

        // Defter: Gard odulsuz tek sonuc; kismi Gard bir kez hasar.
        ThreatLedger l = new ThreatLedger();
        int t = l.Issue(ThreatInfo.Melee(4, ThreatWeight.Heavy, ThreatQuality.Normal, "cleave"), 0f, 0.3f);
        Check("agir (parry'lenemez) saldiri gardlanir", l.Defend(t, ThreatOutcome.Guarded, 0.3f).first);
        Check("Gard odul bandi disinda", !CombatFact.IsDefenseSuccess(CombatFactKind.Guarded));
    }

    // ───────────────────────── 7 ─────────────────────────
    private static void P2ReactionData()
    {
        ActionRules r = new ActionRules();
        float gn = ParryReactionMath.GuardDamage(r, DefenseOutcomeClass.Normal);
        float gp = ParryReactionMath.GuardDamage(r, DefenseOutcomeClass.Perfect);
        Check("normal Parry gard baskisi uygular", gn > 0f);
        Check("Perfect gard hasari normalden az degil", gp >= gn);
        Check("basarisiz savunmada gard hasari yok", ParryReactionMath.GuardDamage(r, DefenseOutcomeClass.Whiff) == 0f);
        Eq("Perfect zinciri keser", ParryReactionClass.Interrupt, ParryReactionMath.Reaction(DefenseOutcomeClass.Perfect));
        Eq("normal geri sektirir", ParryReactionClass.Recoil, ParryReactionMath.Reaction(DefenseOutcomeClass.Normal));
        Check("Perfect sersemlemesi normalden kisa degil", ParryReactionMath.StunSeconds(r, 0.45f, DefenseOutcomeClass.Perfect)
            >= ParryReactionMath.StunSeconds(r, 0.45f, DefenseOutcomeClass.Normal));
        NearEq("normal sersemleme degismez", 0.45f, ParryReactionMath.StunSeconds(r, 0.45f, DefenseOutcomeClass.Normal));
        ActionRules weak = new ActionRules { parryGuardDamagePerfect = 1f, perfectParryStunMultiplier = 0.5f };
        Check("yanlis ayarda bile Perfect normalden zayif olmaz", ParryReactionMath.GuardDamage(weak, DefenseOutcomeClass.Perfect)
            >= ParryReactionMath.GuardDamage(weak, DefenseOutcomeClass.Normal)
            && ParryReactionMath.StunSeconds(weak, 0.45f, DefenseOutcomeClass.Perfect) >= 0.45f);
    }

    // ───────────────────────── 8 ─────────────────────────
    private static void P2Impact()
    {
        ImpactRules ir = new ImpactRules();
        ImpactInput g = new ImpactInput { weaponWeight = 1f, counterMultiplier = 1f };
        Check("Gard olgusu girdisi", ImpactFacts.Relevant(CombatFactKind.Guarded) && ImpactFacts.Merge(ref g, CombatFactKind.Guarded) && g.guarded);
        Check("yalniz savunma geri bildirimi", ImpactMath.IsDefenseFeedbackOnly(g));
        ImpactPlan gp = ImpactMath.Plan(ir, g);
        Check("Gard: kisa yerel duraklama, yavas cekim/zoom yok", gp.cls == ImpactClass.Light && gp.hitstopSeconds > 0f
            && !gp.slowMotion && gp.zoom01 == 0f);
        g.heavyAttack = true;
        ImpactPlan gh = ImpactMath.Plan(ir, g);
        Check("agir Gard isabeti daha tok (Normal sinif, sarsinti)", gh.cls == ImpactClass.Normal && gh.shake01 > gp.shake01 && !gh.slowMotion);

        ImpactInput w = new ImpactInput { weaponWeight = 1f, counterMultiplier = 1f };
        Check("yanlis yon girdisi", ImpactFacts.Relevant(CombatFactKind.ParryWrongDirection)
            && ImpactFacts.Merge(ref w, CombatFactKind.ParryWrongDirection) && w.defenseMiss);
        ImpactPlan wp = ImpactMath.Plan(ir, w);
        Check("yanlis yon: duraklama yok, belirgin sarsinti", wp.hitstopSeconds == 0f && wp.shake01 > 0.2f && !wp.slowMotion && wp.zoom01 == 0f);

        ImpactInput b = new ImpactInput { weaponWeight = 1f, counterMultiplier = 1f };
        Check("bosa Parry girdisi", ImpactFacts.Relevant(CombatFactKind.ParryWhiffed)
            && ImpactFacts.Merge(ref b, CombatFactKind.ParryWhiffed) && b.defenseWhiff);
        ImpactPlan bp = ImpactMath.Plan(ir, b);
        Check("bosa: duraklama yok, en hafif", bp.hitstopSeconds == 0f && bp.shake01 > 0f && bp.shake01 < wp.shake01);
        Check("uc geri bildirim birbirinden ayri", gp.hitstopSeconds > 0f && wp.hitstopSeconds == 0f && bp.shake01 != wp.shake01);

        // Ayni karede gercek bir Parry varsa normal plan gecerli (odul ani bastirilmaz).
        ImpactInput mix = new ImpactInput { weaponWeight = 1f, counterMultiplier = 1f, parry = true, defenseMiss = true };
        Check("Parry ile birlikte normal plan", !ImpactMath.IsDefenseFeedbackOnly(mix)
            && ImpactMath.Plan(ir, mix).intensity == ImpactMath.Intensity(mix));
        Check("iska yine efektsiz", ImpactMath.Plan(ir, new ImpactInput { whiff = true, guarded = true }).cls == ImpactClass.None);
    }

    // ───────────────────────── 9 ─────────────────────────
    private static void P2Rewards()
    {
        SkillXpRules xp = new SkillXpRules();
        bool whiffPenalty = false, wrongPenalty = false, failedPenalty = false;
        foreach (SkillXpPenalty p in xp.penalties)
        {
            if (p.kind == CombatFactKind.ParryWhiffed) whiffPenalty = true;
            if (p.kind == CombatFactKind.ParryWrongDirection && p.xp < 0) wrongPenalty = true;
            if (p.kind == CombatFactKind.ParryFailed && p.xp < 0) failedPenalty = true;
        }
        Check("bosa Parry XP cezasi yok (tasarim B.4.3 bosluga Parry notr)", !whiffPenalty);
        Check("yanlis yon ve kacirilan Parry + hasar cezali", wrongPenalty && failedPenalty);

        // Gard odulsuz: Tempo butcesi, Karsilik Gucu, XP yok.
        DefenseBudget budget = new DefenseBudget(new TempoEconomyRules());
        CounterPower counter = new CounterPower(new TempoEconomyRules());
        bool guardXp = false;
        foreach (SkillXpSource s in xp.sources) if (s.kind == CombatFactKind.Guarded && s.xp > 0) guardXp = true;
        Check("Gard: Tempo, Karsilik Gucu, XP yok", budget.BaseGain(CombatFactKind.Guarded) == 0f
            && counter.AddDefense(CombatFactKind.Guarded, 0f) == 0f && !guardXp);

        // Riposte XP kaynagi korunur (uretici artik manuel karsilik).
        bool riposteXp = false;
        foreach (SkillXpSource s in xp.sources) if (s.kind == CombatFactKind.Riposte && s.xp > 0) riposteXp = true;
        Check("Riposte XP kaynagi korunur", riposteXp);

        // Manuel Riposte penceresi (SkillFactProducers ile ayni kural): Parry o dusman icin pencere acar; oyuncunun BASKA
        // kokten (kendi saldirisi) ilk isabeti karsiliktir, tehdit basina bir kez; sure dolunca yok.
        CounterWindowTracker parry = new CounterWindowTracker { window = new ActionRules().riposteWindowSeconds };
        parry.Open(7, 101, 5, 10f);
        Eq("ayni kok (savunmanin kendisi) karsilik degil", 0, parry.TryUse(7, 5, 10.2f));
        Eq("baska dusmana isabet sayilmaz", 0, parry.TryUse(8, 9, 10.3f));
        Eq("kendi saldirisiyla isabet Riposte", 101, parry.TryUse(7, 9, 10.4f));
        Eq("tehdit basina bir kez", 0, parry.TryUse(7, 10, 10.5f));
        parry.Open(7, 102, 6, 20f);
        Eq("pencere dolunca karsilik yok", 0, parry.TryUse(7, 11, 21.5f));
    }
}
