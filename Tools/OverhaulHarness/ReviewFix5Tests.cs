using System;
using System.Collections.Generic;

// Besinci dis inceleme (Codex, 9b7a45e) bulgularinin saf koddaki duzeltmeleri. Numaralar inceleme maddeleridir.
// Saf olmayan kisimlar (boss mermilerinin sonmesi, Kamikaze temas sirasi, Warden govde temasi cagrisi, atilmanin engelde
// durmasi, gard bakisi) Unity'de oynanarak dogrulanir; burada kurallari denetlenir.
public static partial class Program
{
    private static void ReviewFix5Groups()
    {
        Group("I5-1 sahte hamle durum makinesinde: her kare hizinda hasarsiz iptal", R5FeintFrameRate);
        Group("I5-2 kesilen hamlenin ertelenmis takas darbesi duser", R5DeferredDrop);
        Group("I5-3 Warden govde temasi yalniz serbest durumlarda", R5BodyContact);
        Group("I5-4 boss halka/yelpaze: tek hamle kaydi, ortak kok, parry hamleyle", R5Volley);
        Group("I5-5 kare basina tek donus butcesi", R5TurnBudget);
        Group("I5-6 yanki dizisi saati siradaki adimi olcer", R5SequenceClock);
        Group("I5-8 Sahte Cikis bitiris atisi ayri saldiri adimi", R5FalseExitShot);
        Group("I5-11 yanki cizgisi yalniz kabul edilince tuketilir", R5EchoLine);
        Group("I5-12 duello baska zorunlu girdiyi dusurmez", R5DuelMustKeep);
        Group("I5-13 tuzak cezasi yakalanma aninda, temas basina bir", R5TrapContact);
        Group("I5-14 alan disina Dash ile cikis kacinmadir", R5AreaLeave);
        Group("I5-15 Sarsinti yalniz jetonun canli hedefine", R5CrossPulseTarget);
        Group("I5-16 Kirik Yansima onizlemesi tuketmez", R5BrokenReflectionPeek);
        Group("I5-ek cagri siniri ve run degisimi", R5SummonCapAndRun);
    }

    // Sahte hamleyi verilen adimla surer: ilk hazirlik cikisini dondurur (commit = taahhude girdi).
    private static BrainTransition R5RunUntilLeavesPrepare(EnemyStateMachine sm, AttackDefinition m, float windup, float dt, out bool committed)
    {
        committed = false;
        sm.Begin(m, windup, 0f);
        float now = 0f;
        BrainTransition tr = default(BrainTransition);
        for (int guard = 0; guard < 1000; guard++)
        {
            now += dt;
            bool any = false;
            for (int k = 0; k < 6 && sm.Tick(now, out tr); k++)
            {
                any = true;
                if (tr.from == EnemyBrainState.Prepare)
                {
                    committed = tr.to == EnemyBrainState.Commit;
                    return tr;
                }
            }
            if (!any && sm.State != EnemyBrainState.Prepare) break;
        }
        return tr;
    }

    private static void R5FeintFrameRate()
    {
        List<AttackDefinition> boss = EnemyMoveLibrary.BossMoves(new List<EnemyMoveLibrary.BossMoveSpec>
        {
            new EnemyMoveLibrary.BossMoveSpec { type = BossMoveType.DelayedStrike, weight = 1f, maxRange = 99f, windup = 0.65f, recovery = 0.5f }
        }, EnemyMoveLibrary.BossTuning.Default, false);
        AttackDefinition delayed = boss.Find(x => x.id == "delayed");
        AttackDefinition duelFeint = EnemyMoveLibrary.Duelist().Find(x => x.id == "feint");
        float[] steps = { 0.016f, 0.05f, 0.1f, 0.2f };
        foreach (float dt in steps)
        {
            EnemyStateMachine sm = new EnemyStateMachine();
            bool committed;
            BrainTransition tr = R5RunUntilLeavesPrepare(sm, delayed, delayed.windup, dt, out committed);
            Check("gecikmeli vurusun sahte adimi taahhude girmez (adim " + dt + ")", !committed && tr.feint && tr.to == EnemyBrainState.Observe,
                "to=" + tr.to + " feint=" + tr.feint);
            Check("sahte adim zamanli an taahhut noktasindan once (adim " + dt + ")",
                sm.StateStart <= delayed.windup * delayed.commitAt01 + 1e-4f);

            EnemyStateMachine sm2 = new EnemyStateMachine();
            BrainTransition tr2 = R5RunUntilLeavesPrepare(sm2, duelFeint, duelFeint.windup, dt, out committed);
            Check("Duellocu sahte hamlesi her kare hizinda iptal (adim " + dt + ")", !committed && tr2.feint);
            Eq("Duellocu devam hamlesi bekliyor (adim " + dt + ")", "feint_cut", sm2.PendingFollowUpId);
        }
        // Sahte olmayan hamle buyuk adimda da taahhude girer (kural yalniz sahte hamleye).
        AttackDefinition slash = EnemyMoveLibrary.Melee().Find(x => x.id == "slash");
        bool c2;
        BrainTransition t3 = R5RunUntilLeavesPrepare(new EnemyStateMachine(), slash, slash.windup, 0.2f, out c2);
        Check("normal hamle 0.2 sn adimla taahhude girer", c2 && !t3.feint);
        // Iptal ani taahhut noktasinin %95'iyle sinirli; Feint etiketi yoksa yok.
        AttackDefinition late = slash.Clone(); late.tags = AttackTag.Feint; late.feintAt01 = 0.99f; late.commitAt01 = 0.5f;
        NearEq("iptal ani taahhudun %95'iyle sinirli", 1f * 0.5f * 0.95f, EnemyStateMachine.FeintTimeFor(late, 1f, 0f));
        Check("Feint etiketsiz hamlede iptal ani yok", EnemyStateMachine.FeintTimeFor(slash, 1f, 0f) < 0f);
        // Sahte iptal hamle bekleme suresinin yarisini yazar; ayni Tick'te tekrar gecis yok.
        EnemyStateMachine sm3 = new EnemyStateMachine();
        sm3.Begin(duelFeint, duelFeint.windup, 0f);
        BrainTransition f;
        Check("tek Tick buyuk sicramada once sahte iptal", sm3.Tick(5f, out f) && f.feint);
        Check("sahte iptalden sonra baska gecis yok", !sm3.Tick(5f, out f));
        Check("yarim bekleme yazildi", !sm3.OffCooldown("feint", duelFeint.windup * 0.3f + 0.1f));
    }

    private static void R5DeferredDrop()
    {
        ThreatLedger led = new ThreatLedger();
        int id = led.Issue(ThreatInfo.Melee(7, ThreatWeight.Light, ThreatQuality.Normal, "slash"), 0f, 0.2f);
        Check("darbe kaydedildi", led.RegisterHit(id, 1f));
        led.Get(id).deferredDamage = 12f;
        Check("takas penceresinde bekler", led.CheckDeferred(id, 1.1f, true, true) == ThreatLedger.DeferredVerdict.Wait);
        Check("kesilen hamlenin ertelenmis darbesi birakilir", led.CancelDeferred(id));
        Check("birakilan darbe pencere kapaninca uygulanmaz", led.CheckDeferred(id, 1.5f, true, true) == ThreatLedger.DeferredVerdict.Drop);
        Check("ikinci birakma bir sey yapmaz", !led.CancelDeferred(id));
        int other = led.Issue(ThreatInfo.Melee(7, ThreatWeight.Light, ThreatQuality.Normal, "slash"), 0f, 0.2f);
        led.RegisterHit(other, 1f);
        led.Get(other).deferredDamage = 5f;
        Check("baska kimligin darbesi etkilenmez", led.CheckDeferred(other, 1.5f, true, true) == ThreatLedger.DeferredVerdict.Apply);
    }

    private static void R5BodyContact()
    {
        Check("gozu donmus serbest yururken temas", EnemyReactionRules.BodyContactAllowed(true, false, EnemyBrainState.Position, false, false));
        Check("gozlemde temas", EnemyReactionRules.BodyContactAllowed(true, false, EnemyBrainState.Observe, false, false));
        Check("sendelemede yok", !EnemyReactionRules.BodyContactAllowed(true, false, EnemyBrainState.Staggered, false, false));
        Check("kirilmada yok", !EnemyReactionRules.BodyContactAllowed(true, false, EnemyBrainState.Broken, false, false));
        Check("parry tepkisinde yok", !EnemyReactionRules.BodyContactAllowed(true, false, EnemyBrainState.Observe, false, true));
        Check("olurken yok", !EnemyReactionRules.BodyContactAllowed(true, true, EnemyBrainState.Observe, false, false));
        Check("hucum hazirlik/etkin evresinde yok", !EnemyReactionRules.BodyContactAllowed(true, false, EnemyBrainState.Commit, true, false));
        Check("toparlanmada yok", !EnemyReactionRules.BodyContactAllowed(true, false, EnemyBrainState.Recover, false, false));
        Check("gozu donmus degilken yok", !EnemyReactionRules.BodyContactAllowed(false, false, EnemyBrainState.Observe, false, false));
    }

    private static void R5Volley()
    {
        List<AttackDefinition> boss = EnemyMoveLibrary.BossMoves(new List<EnemyMoveLibrary.BossMoveSpec>
        {
            new EnemyMoveLibrary.BossMoveSpec { type = BossMoveType.BulletRing, weight = 1f, maxRange = 99f, windup = 0.5f },
            new EnemyMoveLibrary.BossMoveSpec { type = BossMoveType.ProjectileFan, weight = 1f, maxRange = 99f, windup = 0.5f, count = 3 },
        }, EnemyMoveLibrary.BossTuning.Default, false);
        Check("halka hamle verisi parry'ye izin verir (mermiler tek tek saptirilabilir)", boss.Find(x => x.id == "bullets").parryable);
        Check("yelpaze hamle verisi parry'ye izin verir", boss.Find(x => x.id == "fan").parryable);

        ThreatInfo parent = new ThreatInfo { ownerId = 3, weight = ThreatWeight.Light, quality = ThreatQuality.Boss, parryable = false, dodgeable = true, attackKey = "fan" };
        ThreatInfo v = ThreatLedger.VolleyInfo(parent, true);
        Check("hamle parryable=false: prefab izin verse de mermi saptirilamaz", !v.parryable);
        parent.parryable = true;
        Check("hamle ve prefab izin verirse saptirilir", ThreatLedger.VolleyInfo(parent, true).parryable);
        Check("prefab izin vermezse saptirilmaz", !ThreatLedger.VolleyInfo(parent, false).parryable);
        Check("mermi carpisilmaz, mermi sayilir, hamle kimligini tasir", !v.clashable && v.isProjectile && v.attackKey == "fan" && v.ownerId == 3);

        CombatFactBus bus = new CombatFactBus();
        long root = bus.NewRoot();
        ThreatRecord a = new ThreatRecord { id = 1, rootId = root, sharedRoot = true };
        ThreatRecord b = new ThreatRecord { id = 2, rootId = root, sharedRoot = true };
        Check("yelpazenin ilk savunmasi birincil", ThreatLedger.SharedRootDefenseIsPrimary(bus, a, CombatFactKind.PerfectParry));
        Check("ayni yelpazenin ikinci savunmasi ikincil (odulsuz)", !ThreatLedger.SharedRootDefenseIsPrimary(bus, b, CombatFactKind.Dodge));
        Check("hata/hasar olgulari ortak kok sinirina girmez", ThreatLedger.SharedRootDefenseIsPrimary(bus, b, CombatFactKind.DamageTaken));
        ThreatRecord solo = new ThreatRecord { id = 3, rootId = root, sharedRoot = false };
        Check("bagimsiz mermi her zaman kendi birincil olgusu", ThreatLedger.SharedRootDefenseIsPrimary(bus, solo, CombatFactKind.Parry));
        long root2 = bus.NewRoot();
        Check("sonraki yelpaze yeniden birincil", ThreatLedger.SharedRootDefenseIsPrimary(bus, new ThreatRecord { id = 4, rootId = root2, sharedRoot = true }, CombatFactKind.Parry));
    }

    private static void R5TurnBudget()
    {
        const float dt = 0.1f;
        float idle = AimTurnBudget.Allowed(540f, dt, 0f);
        NearEq("bosta donus kendi siniri", 54f, idle);
        NearEq("ayni karede hamlenin ilk izlemesi butceyi asamaz", 0f, AimTurnBudget.Allowed(220f, dt, idle));
        NearEq("bosta az dondu: hamle kalan kadar", 12f, AimTurnBudget.Allowed(220f, dt, 10f));
        Check("toplam donus en hizli cagrinin bir karelik sinirini asmaz", 10f + AimTurnBudget.Allowed(220f, dt, 10f) <= Math.Max(54f, 22f) + 1e-4f);
        NearEq("yeni karede butce taze", 22f, AimTurnBudget.Allowed(220f, dt, 0f));

        // Golge atilmasi temasi katedilen parcaya gore: 0.2 sn adimda 4 birim atlayan govde oyuncuyu iskalamaz.
        Check("buyuk adimda parca ustundeki oyuncuya temas", SweepContact.PointSegmentDistance(2f, 0.3f, 0f, 0f, 4f, 0f) < 0.9f);
        Check("yalniz bitis noktasina bakmak iskalardi", Math.Sqrt(2 * 2 + 0.3 * 0.3) > 0.9);
        Check("parcadan uzak oyuncuya temas yok", SweepContact.PointSegmentDistance(2f, 2f, 0f, 0f, 4f, 0f) >= 0.9f);
        NearEq("sifir uzunluklu parca nokta uzakligi", 1f, SweepContact.PointSegmentDistance(1f, 0f, 0f, 0f, 0f, 0f));
    }

    private static void R5SequenceClock()
    {
        // Alti adimli yanki kombosu: adim basina hazirlik + etkin + toparlanma ~0.9 sn; toplam 3 sn'yi gecer.
        ForcedSequenceClock clock = new ForcedSequenceClock { maxWait = 3f };
        float now = 0f;
        clock.Touch(now); // dizi kuruldu
        bool lost = false;
        for (int step = 0; step < 6; step++)
        {
            now += 0.12f; // karar araligi
            if (clock.Expired(now)) { lost = true; break; }
            clock.Touch(now);  // adim basladi
            now += 0.9f;
            clock.Touch(now);  // adim bitti
        }
        Check("uzun kombo bitiricisini kaybetmez", !lost && now > 3f, "now=" + now);
        Check("siradaki adim baslayamazsa dizi duser", clock.Expired(now + 3.01f));
        Check("eski kural (kurulustan 3 sn) bu komboyu keserdi", now > 3f);
        clock.Clear();
        Check("temizlenen saat dolmus sayilir", clock.Expired(now));
    }

    private static void R5FalseExitShot()
    {
        List<AttackDefinition> fe = EnemyMoveLibrary.DasherFalseExit(0.22f, 0.3f, 0.38f);
        AttackDefinition shot = fe.Find(x => x.id == "false_exit_shot");
        AttackDefinition escape = fe.Find(x => x.id == "false_exit_escape");
        Check("bitiris atisi var ve saldiri", shot != null && shot.IsAttack);
        Check("bitiris atisi menzilli ve zorunlu adim", shot != null && EnemyMoveLibrary.IsRangedMotion(shot.motionIndex) && shot.Has(AttackTag.FollowUp));
        Check("bitiris atisi butceye girer (maliyet > 0)", shot != null && shot.threatCost > 0);
        Check("bitiris atisinin adil uyarisi var", shot != null && AttackDefinition.FairWindupSeconds(shot, 0.22f, 0.35f) >= 0.22f);
        Check("kacis yalniz hareket (saldiri degil)", escape != null && !escape.IsAttack);
        List<string> issues = new List<string>();
        foreach (AttackDefinition m in fe) issues.AddRange(AttackDefinition.Validate(m, 0.22f, 0.35f));
        Check("Sahte Cikis listesi gecerli", issues.Count == 0, string.Join("; ", issues));
    }

    private static void R5EchoLine()
    {
        Check("gozlemde kabul", EchoLineRules.AcceptRefire(false, true, EnemyBrainState.Observe, false));
        Check("toparlanmada kabul", EchoLineRules.AcceptRefire(false, true, EnemyBrainState.Recover, false));
        Check("hazirlikta red (cizgi kalir)", !EchoLineRules.AcceptRefire(false, true, EnemyBrainState.Prepare, false));
        Check("taahhutte red", !EchoLineRules.AcceptRefire(false, true, EnemyBrainState.Commit, false));
        Check("sendelemede red", !EchoLineRules.AcceptRefire(false, true, EnemyBrainState.Staggered, false));
        Check("baska zorunlu hamle beklerken red", !EchoLineRules.AcceptRefire(false, true, EnemyBrainState.Observe, true));
        Check("olurken red", !EchoLineRules.AcceptRefire(true, true, EnemyBrainState.Observe, false));
    }

    private static void R5DuelMustKeep()
    {
        Check("iki zorunlu elit: biri secilirse duello iptal", EncounterDensity.DuelDropsMustKeep(new List<bool> { true, true }, 0));
        Check("secilen tek zorunlu girdi: duello surer", !EncounterDensity.DuelDropsMustKeep(new List<bool> { true, false, false }, 0));
        Check("zorunlu girdi yok: duello surer", !EncounterDensity.DuelDropsMustKeep(new List<bool> { false, false }, 1));
        Check("secilmeyen zorunlu girdi: duello iptal", EncounterDensity.DuelDropsMustKeep(new List<bool> { false, true }, 0));
    }

    private static void R5TrapContact()
    {
        HazardDashTracker h = new HazardDashTracker { window = 1.0f };
        Check("Dash'ten hemen sonra yakalanma: ceza", h.OnTrapCaught(11, 10.6f, 5f, 1, false, 10f));
        Check("ayni tuzagin zehri sonra yeni Dash olsa da ceza yok", !h.OnTrapCaught(11, 11.5f, 5f, 2, true, 11f));
        Check("yuruyerek yakalanma cezasiz", !h.OnTrapCaught(12, 20f, 5f, 2, false, 11f));
        Check("yuruyerek yakalanan tuzak sonraki Dash'le ceza uretmez", !h.OnTrapCaught(12, 21f, 5f, 3, true, 20.5f));
        Check("baska tuzak, yeni Dash: ceza", h.OnTrapCaught(13, 22f, 5f, 4, true, 20.5f));
        Check("kimliksiz tuzak cezasiz", !h.OnTrapCaught(0, 23f, 5f, 5, true, 22.5f));
        h.Reset(5);
        Check("oda gecisinde onceki Dash sayilmaz", !h.OnTrapCaught(14, 23.2f, 5f, 5, false, 22.9f));
    }

    private static ThreatRecord R5AreaRecord(ThreatLedger led, bool circle)
    {
        ThreatInfo info = new ThreatInfo { ownerId = 9, weight = ThreatWeight.Area, quality = ThreatQuality.Boss, dodgeable = true, attackKey = "ground_slam" };
        ThreatRecord r = led.Get(led.Issue(info, 0f, 1f));
        if (circle) { r.areaCircle = true; r.areaCenterX = 4f; r.areaCenterY = 0f; r.areaRadius = 2.5f; }
        else { r.areaReach = 3f; r.areaArcDegrees = 140f; r.areaAimX = 1f; r.areaAimY = 0f; }
        return r;
    }

    private static void R5AreaLeave()
    {
        ThreatLedger led = new ThreatLedger();
        ThreatRecord c = R5AreaRecord(led, true);
        const float slack = 0.45f;
        Check("dairenin icinde", ThreatLedger.InsideArea(c, 0f, 0f, 5f, 0f, slack));
        Check("dairenin disinda", !ThreatLedger.InsideArea(c, 0f, 0f, 8f, 0f, slack));
        Check("hic Dash yokken disarida durmak kacinma degil", !ThreatLedger.AreaLeaveDodge(c, false));
        c.dashStartedInside = true;
        Check("icinde Dash'e baslayip disarida kalan kacinmis", ThreatLedger.AreaLeaveDodge(c, false));
        Check("icinde Dash'e baslayip icerde kalan kacinmamis", !ThreatLedger.AreaLeaveDodge(c, true));
        led.Defend(c.id, ThreatOutcome.Dodged, 1f);
        Check("cozulmus tehdit ikinci kez cozulmez", !ThreatLedger.AreaLeaveDodge(c, false));

        ThreatRecord s = R5AreaRecord(led, false);
        Check("dilim alani: sahibin onunde icerde", ThreatLedger.InsideArea(s, 0f, 0f, 2f, 0f, slack));
        Check("dilim alani: arkada disarida", !ThreatLedger.InsideArea(s, 0f, 0f, -2f, 0f, slack));
        s.dashStartedInside = true;
        Check("dilim alanindan Dash ile cikis kacinma", ThreatLedger.AreaLeaveDodge(s, ThreatLedger.InsideArea(s, 0f, 0f, -2f, 0f, slack)));

        ThreatRecord light = led.Get(led.Issue(ThreatInfo.Melee(9, ThreatWeight.Light, ThreatQuality.Normal, "slash"), 0f, 1f));
        light.dashStartedInside = true;
        Check("alan olmayan saldiri bu yoldan cozulmez", !ThreatLedger.AreaLeaveDodge(light, false));
        ThreatRecord proj = R5AreaRecord(led, true);
        proj.info.isProjectile = true; proj.dashStartedInside = true;
        Check("mermi bu yoldan cozulmez", !ThreatLedger.AreaLeaveDodge(proj, false));
        Check("cozulen alan kacinmasi AreaDodge niteligi tasir", Wave2XpRules.IsAreaDodge(c.info.weight, c.info.isProjectile));
    }

    private static void R5CrossPulseTarget()
    {
        CrossPulseTracker t = new CrossPulseTracker();
        float p;
        // Iblis saldiri jetonu (Yarik 2) + Insan savunma jetonu (Durus 8) = Sarsinti.
        Check("Iblis ates: henuz etki yok", t.Match(false, 2, 100, 1f, true, false, out p) == CrossPulseEffect.None);
        Check("Insan ates: Sarsinti eslesir", t.Match(true, 8, 200, 1.5f, true, false, out p) == CrossPulseEffect.Sarsinti);
        Check("hedef yok: Sarsinti uygulanmaz", !CrossPulseTracker.SarsintiTargetValid(false, false));
        Check("hedef olmus: uygulanmaz", !CrossPulseTracker.SarsintiTargetValid(true, true));
        Check("canli hedef: uygulanir", CrossPulseTracker.SarsintiTargetValid(true, false));
        // Uygulanmadi -> tuketilmedi: bekleme baslamadi, ayni pencerede yeni eslesme hala mumkun.
        Check("tuketilmeyen eslesme bekleme baslatmaz", float.IsNegativeInfinity(t.LastEffectTime));
        Check("sonraki Iblis atesi yine eslesir", t.Match(false, 3, 300, 1.8f, true, false, out p) == CrossPulseEffect.Sarsinti);
        t.Consume(1.8f);
        NearEq("uygulanan eslesme bekleme baslatir", 1.8f, t.LastEffectTime);
        Check("bekleme suresince yeni etki yok", t.Match(true, 8, 400, 2.0f, true, false, out p) == CrossPulseEffect.None);
        // Eski tek adimli yol (OnFire) aynen tuketir.
        CrossPulseTracker t2 = new CrossPulseTracker();
        t2.OnFire(false, 2, 1, 1f, true, false, out p);
        Check("OnFire eslesmeyi hemen tuketir", t2.OnFire(true, 8, 2, 1.2f, true, false, out p) == CrossPulseEffect.Sarsinti && t2.LastEffectTime > 0f);
    }

    private static void R5BrokenReflectionPeek()
    {
        BrokenReflectionState s = new BrokenReflectionState { window = 1.5f };
        s.NoteSwap(2f, 3f, 10f);
        float x, y;
        Check("onizleme takas noktasini gorur", s.Peek(10.5f, out x, out y) && x == 2f && y == 3f);
        Check("onizleme tuketmez", s.Peek(10.6f, out x, out y));
        Check("gecerli yuk ateslenince tuketilir", s.TryTake(10.7f, out x, out y));
        Check("tuketildikten sonra yok", !s.Peek(10.8f, out x, out y));
        s.NoteSwap(0f, 0f, 20f);
        Check("pencere disinda onizleme yok", !s.Peek(21.6f, out x, out y));
    }

    private static void R5SummonCapAndRun()
    {
        Check("cagri yok: izin", SummonCapRules.Allows(0, 0, 1, 2));
        Check("bu bagcinin canli muhafizi var: yok", !SummonCapRules.Allows(1, 1, 1, 2));
        Check("odada iki canli cagri: yok", !SummonCapRules.Allows(0, 2, 1, 2));
        Check("odada bir, bu bagcida yok: izin", SummonCapRules.Allows(0, 1, 1, 2));
        Check("sinir 0: hic cagri yok", !SummonCapRules.Allows(0, 0, 0, 2));

        RunEpochWatcher w = new RunEpochWatcher();
        object runA = new object();
        Check("ilk gozlem yeni run", w.Changed(runA, 1));
        Check("ayni run ayni epoch: degisim yok", !w.Changed(runA, 1));
        Check("epoch artti: yeni run", w.Changed(runA, 2));
        Check("run nesnesi degisti: yeni run", w.Changed(new object(), 2));
    }
}
