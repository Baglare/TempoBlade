using System;
using System.Collections.Generic;

// Combat V3 P1 "Eylem cekirdegi": zorunlu kilit + PunishProfile, sonuca bagli bekleme, alt evreler, Gard tutma eylemi,
// oncelikli girdi tamponu (komut anindaki nisan), yeni olgu turleri ve siniflandirmalari, ThreatOutcome.Guarded ve
// ThreatInfo bayraklari, PlayerGuard. Sayilar combat-v3-teknik-plan.md bolum 3 (CombatCoreRules kod varsayilanlari).
public static partial class Program
{
    static void CombatV3CoreGroups()
    {
        Group("V3-0 Bolum 3 sayilari", V3Numbers);
        Group("V3-1 Zorunlu kilit ve PunishProfile", V3ForcedLocks);
        Group("V3-2 Sonuca bagli bekleme", V3OutcomeCooldown);
        Group("V3-3 Bes alt evre", V3SubPhases);
        Group("V3-4 Gard tutma eylemi ve yasal gecisler", V3GuardAction);
        Group("V3-5 Oncelikli girdi tamponu", V3PriorityBuffer);
        Group("V3-6 Yeni olgu turleri ve odulsuzluk", V3FactKinds);
        Group("V3-7 Guarded sonucu ve ThreatInfo bayraklari", V3ThreatFlags);
        Group("V3-8 PlayerGuard", V3PlayerGuard);
    }

    private static ActionSpec V3Attack() { return ActionSpec.Make(ActionKind.Attack, 0.2f, 0.1f, 0.4f); }
    private static ActionSpec V3Parry() { return ActionSpec.Make(ActionKind.Parry, 0.06f, 0.16f, 0.1f); }

    // ───────────────────────── V3-0 ─────────────────────────
    private static void V3Numbers()
    {
        ActionRules r = new ActionRules();
        // P2: plan bolum 3 tablosuna (29 Kasim yumusatmasi) cekildi; tablo kod varsayilanina ustundur.
        Check("Parry hazirlik/pencere/Perfect 0.03/0.18/0.08",
            r.parryPrepSecondsV3 == 0.03f && r.parryWindowSecondsV3 == 0.18f && r.parryPerfectWindowSecondsV3 == 0.08f);
        Check("sektor yari acisi Insan 55, Iblis 45", r.parryHalfAngleHuman == 55f && r.bloodAcceptHalfAngle == 45f);
        Check("Parry beklemeleri 0.75/0.60/0.18/0.04",
            r.ParryOutcomeCooldown(DefenseOutcomeClass.Whiff) == 0.75f && r.ParryOutcomeCooldown(DefenseOutcomeClass.WrongDirection) == 0.60f
            && r.ParryOutcomeCooldown(DefenseOutcomeClass.Normal) == 0.18f && r.ParryOutcomeCooldown(DefenseOutcomeClass.Perfect) == 0.04f);
        Check("hareketli Parry pencere x0.85, basari beklemesi x1.5", r.movingParryWindowMultiplier == 0.85f && r.movingParrySuccessCooldownMultiplier == 1.5f);
        Check("Gard hareket x0.40, donus 360, darbede 0.25 sn donus yok",
            r.guardMoveScale == 0.40f && r.guardTurnDegreesPerSecond == 360f && r.guardHitNoTurnSeconds == 0.25f);
        Check("Gard tuketimi 18/28/50, kapasite 100, 1.2 sn sonra 35/sn",
            r.GuardCost(ThreatForce.Light) == 18f && r.GuardCost(ThreatForce.Normal) == 28f && r.GuardCost(ThreatForce.Heavy) == 50f
            && r.guardCapacity == 100f && r.guardRegenDelaySeconds == 1.2f && r.guardRegenPerSecond == 35f);
        Check("Kanli Kabul %50 hasar, %60 donusum, Perfect 0 hasar ve 0.05 bekleme",
            r.bloodAcceptDamageTakenNormal == 0.5f && r.bloodAcceptConvert01 == 0.6f && r.bloodAcceptDamageTakenPerfect == 0f
            && r.bloodAcceptCooldownPerfect == 0.05f);
        Check("Kanli Durus %55 azaltma, x1.3 tuketim, direnc hafif/normal",
            r.bloodStanceDamageReduction == 0.55f && r.bloodStanceGuardCostMultiplier == 1.3f && r.bloodStanceStaggerResistUpTo == ThreatForce.Normal);
        Check("saldiri evreleri: hazirligin %35'i iptal, toparlanmanin %60'i yeni saldiri",
            r.windupCancelUntil01 == 0.35f && r.recoveryToAttackFrom01 == 0.6f);
        Check("saldirida hareket 0.45 (ters x0.4) / 0 / 0.15 / 0.35->1, donus 540",
            r.attackMovePrep == 0.45f && r.attackMovePrepAgainstAim == 0.4f && r.attackMoveCommitted == 0f
            && r.attackMoveFollowThrough == 0.15f && r.attackMoveRecoveryFrom == 0.35f && r.attackTurnPrepDegreesPerSecond == 540f);
        // P3: plan bolum 3 tablosu (baslangic 0.02, dokunulmazlik 0.16) yeni alanda; eski 0.12 yalniz StrikeFairness modelinde.
        Check("Dash baslangic 0.02, V3 dokunulmazlik 0.16 (eski alan 0.12 korunur)",
            r.dashStartupSeconds == 0.02f && r.dashInvulnerabilitySecondsV3 == 0.16f && r.dashInvulnerabilitySeconds == 0.12f);
        Check("ceza: dusman bloku saldiri 0.35", r.punishEnemyBlock.attack == 0.35f && r.punishEnemyBlock.parry == 0f && r.punishEnemyBlock.dash == 0f);
        Check("ceza: dusman Parry'si 0.70/0.30/0.15",
            r.punishEnemyParry.attack == 0.70f && r.punishEnemyParry.parry == 0.30f && r.punishEnemyParry.guard == 0.30f && r.punishEnemyParry.dash == 0.15f);
        Check("ceza: dusman Perfect Parry'si 1.00/0.55/0.45, hareket x0.3",
            r.punishEnemyPerfectParry.attack == 1.00f && r.punishEnemyPerfectParry.parry == 0.55f && r.punishEnemyPerfectParry.guard == 0.55f
            && r.punishEnemyPerfectParry.dash == 0.45f && r.punishEnemyPerfectParry.moveScale == 0.3f && r.punishEnemyPerfectParry.move > 0f);
        Check("ceza: Clash yenilgi 0.60/0.25/0.20, ezici 1.00/0.60/0.60",
            r.punishClashLost.attack == 0.60f && r.punishClashLost.parry == 0.25f && r.punishClashLost.dash == 0.20f
            && r.punishClashCrushed.attack == 1.00f && r.punishClashCrushed.parry == 0.60f && r.punishClashCrushed.dash == 0.60f);
        Check("gard kirilmasi Parry/Gard 1.2, saldiri 0.45",
            r.punishGuardBreak.parry == 1.2f && r.punishGuardBreak.guard == 1.2f && r.punishGuardBreak.attack == 0.45f && r.punishGuardBreak.dash == 0f);
        // Inceleme: plan tablosu (29 Kasim yumusatmasi) "yenilgi >=0,58; alti ezici yenilgi"; eski 0.65 tabloyla celisiyordu.
        Check("Clash ezici yenilgi bandi 0.58 alti (plan tablosu)", new ClashRules().crushedBelowV3 == 0.58f);
    }

    // ───────────────────────── V3-1 ─────────────────────────
    private static void V3ForcedLocks()
    {
        ActionRules r = new ActionRules();
        ActionResolver a = new ActionResolver(r);

        a.Lock(ActionKind.Attack, 0.7f, 10f);
        Eq("kilitli saldiri tampona (reddedilmez)", ActionVerdict.Buffered, a.Evaluate(ActionKind.Attack, 10.1f).verdict);
        Check("baska komut kilitli degil (Dash acik)", a.Evaluate(ActionKind.Dash, 10.1f).Accepted);
        NearEq("EarliestLegal kilidi sayar", 10.7f, a.EarliestLegal(ActionKind.Attack, 10.1f));
        Check("kilit bitince kabul", a.Evaluate(ActionKind.Attack, 10.71f).Accepted);
        Eq("kilit sinifi Punish", ActionLockClass.Punish, a.LockOf(ActionKind.Attack, 10.1f).lockClass);

        // Uzatir, kisaltmaz.
        a.Lock(ActionKind.Attack, 0.1f, 10.1f);
        NearEq("kisa yeni kilit eskisini kisaltmaz", 10.7f, a.LockedUntil(ActionKind.Attack, 10.1f));
        a.Lock(ActionKind.Attack, 1f, 10.1f);
        NearEq("uzun yeni kilit uzatir", 11.1f, a.LockedUntil(ActionKind.Attack, 10.1f));

        // Perk iadesi / toparlanma kisaltmasi / pencere kaymasi kilide erismez.
        a = new ActionResolver(r);
        a.Begin(V3Attack(), a.Request(ActionKind.Attack, 0f), 0.5f, 0f);
        a.Lock(ActionKind.Dash, 0.6f, 0.05f);
        a.Cooldowns.Refresh("Dash", 0.1f);
        a.Cooldowns.Reduce("Dash", 5f, 0.1f);
        a.ShortenRecovery(ActionKind.Attack, 1f, 0.25f);
        a.ShiftWindows(ActionKind.Attack, -1f, -1f);
        NearEq("Reduce/Refresh/ShortenRecovery/ShiftWindows kilidi kisaltamaz", 0.65f, a.LockedUntil(ActionKind.Dash, 0.3f));
        Eq("kilitli Dash toparlanmada da tampona", ActionVerdict.Buffered, a.Evaluate(ActionKind.Dash, 0.6f).verdict);

        // Profil: komut basina ayri acilma.
        a = new ActionResolver(r);
        PunishProfile applied = a.ApplyPunish(r.punishEnemyPerfectParry, 0f);
        NearEq("Perfect Parry cezasi: saldiri 1.00", 1.00f, a.LockedUntil(ActionKind.Attack, 0f));
        NearEq("yetenek saldiriyla kilitli", 1.00f, a.LockedUntil(ActionKind.Ability, 0f));
        NearEq("Parry 0.55", 0.55f, a.LockedUntil(ActionKind.Parry, 0f));
        NearEq("Kanli Kabul Parry ile", 0.55f, a.LockedUntil(ActionKind.BloodAccept, 0f));
        NearEq("Gard 0.55", 0.55f, a.LockedUntil(ActionKind.Guard, 0f));
        NearEq("Dash 0.45", 0.45f, a.LockedUntil(ActionKind.Dash, 0f));
        Check("etkilesim kilitlenmez", !a.IsLocked(ActionKind.Interact, 0f));
        NearEq("hareket x0.3", 0.3f, a.MoveScaleAt(0.2f));
        NearEq("hareket kilidi bitince 1", 1f, a.MoveScaleAt(applied.move + 0.01f));
        Check("Dash saldiridan once acilir", a.Evaluate(ActionKind.Dash, 0.5f).Accepted && !a.Evaluate(ActionKind.Attack, 0.5f).Accepted);
        Check("AnyLocked", a.AnyLocked(0.9f) && !a.AnyLocked(1.01f));

        // Acik kontrol direnci sinirli.
        a = new ActionResolver(r);
        a.ApplyPunish(r.punishEnemyParry, 0f, 0.9f);
        NearEq("direnc maxPunishResist01 ile sinirli (0.70 x 0.6)", 0.70f * (1f - r.maxPunishResist01), a.LockedUntil(ActionKind.Attack, 0f));
        a = new ActionResolver(r);
        a.ApplyPunish(r.punishEnemyParry, 0f, 0.25f);
        NearEq("sinir icindeki direnc uygulanir", 0.70f * 0.75f, a.LockedUntil(ActionKind.Attack, 0f));

        // Kesen ceza: seritler durur, kilitler yazilir, kaynak saklanir; kilitli komut tamponda bekler, kilit acilinca cikar.
        a = new ActionResolver(r);
        a.Begin(V3Attack(), a.Request(ActionKind.Attack, 0f), 0f, 0f);
        a.Interrupt(0.25f, PunishProfile.Of(0.1f, 0.1f, 0.1f, 0.1f), 0f, 77);
        Check("kesen ceza seritleri durdurur", !a.IsBusy(0.25f));
        Eq("kilit kaynagi saklanir", 77L, a.LockOf(ActionKind.Attack, 0.26f).source);
        Eq("kilitte istenen Dash tampona", ActionVerdict.Buffered, a.Request(ActionKind.Dash, 0.27f).verdict);
        ActionDecision rel;
        Check("kilit bitmeden cikmaz", !a.TryReleaseBuffer(0.33f, out rel));
        Check("kilit bitince tampon cikar", a.TryReleaseBuffer(0.36f, out rel) && rel.kind == ActionKind.Dash);

        // Dis kilit (olum, panel) hala reddeder; zorunlu kilit tampona alir.
        a = new ActionResolver(r);
        a.ExternalGate = k => k != ActionKind.Attack;
        a.Lock(ActionKind.Dash, 1f, 0f);
        Eq("dis kilit reddeder", ActionVerdict.Rejected, a.Request(ActionKind.Attack, 0f).verdict);
        Eq("zorunlu kilit tampona", ActionVerdict.Buffered, a.Request(ActionKind.Dash, 0f).verdict);
        a.ClearLocks();
        Check("ClearLocks", !a.IsLocked(ActionKind.Dash, 0.1f) && a.MoveScaleAt(0.1f) == 1f);
        Check("profil bos degil", r.punishClashCrushed.Longest == 1.00f);
    }

    // ───────────────────────── V3-2 ─────────────────────────
    private static void V3OutcomeCooldown()
    {
        ActionRules r = new ActionRules();
        ActionResolver a = new ActionResolver(r);
        ActionDecision d = a.Request(ActionKind.Parry, 10f);
        a.Begin(V3Parry(), d, r.parryCooldown, 10f);
        NearEq("baslangicta taban x baglam", r.parryCooldown * r.focusedCooldownMultiplier, a.PendingCooldown(ActionKind.Parry));
        Check("serit bitmeden sonuc beklemesi yazilir", a.SetOutcomeCooldown(ActionKind.Parry, r.ParryOutcomeCooldown(DefenseOutcomeClass.Perfect)));
        a.Tick(11f); a.Drain(null);
        // Inceleme: sonuc beklemesi baglam carpanini silmez (Odaklanmis 0.8 / Gecis 1.2 / Birlesik 1.6 savunmanin bedelidir).
        NearEq("Perfect: 0.04 x baglam (odaklanmis)", 0.04f * r.focusedCooldownMultiplier, a.Cooldowns.Remaining("Parry", a.Hand.EndTime), 1e-4f);
        Check("serit bittikten sonra yazilamaz", !a.SetOutcomeCooldown(ActionKind.Parry, 5f));

        // Bosa: uzun bekleme.
        a = new ActionResolver(r);
        a.Begin(V3Parry(), a.Request(ActionKind.Parry, 0f), r.parryCooldown, 0f);
        a.SetOutcomeCooldown(ActionKind.Parry, r.ParryOutcomeCooldown(DefenseOutcomeClass.Whiff));
        float end = a.Hand.EndTime;
        a.Tick(1f); a.Drain(null);
        float whiffFocused = 0.75f * r.focusedCooldownMultiplier;
        NearEq("bosa: 0.75 x baglam", whiffFocused, a.Cooldowns.Remaining("Parry", end), 1e-4f);
        // CooldownLedger alt siniri sonuc beklemesinde de gecerli.
        a.Cooldowns.Reduce("Parry", 10f, end);
        NearEq("alt sinir korunur (minCooldown01)", whiffFocused * r.minCooldown01, a.Cooldowns.Remaining("Parry", end), 1e-4f);
        // Ayni seritte ikinci cagri carpani ikinci kez uygulamaz (son cagri gecerli).
        a = new ActionResolver(r);
        a.Begin(V3Parry(), a.Request(ActionKind.Parry, 0f), r.parryCooldown, 0f);
        a.SetOutcomeCooldown(ActionKind.Parry, 0.5f);
        a.SetOutcomeCooldown(ActionKind.Parry, 0.5f);
        NearEq("tekrar cagri baglami bir kez carpar", 0.5f * r.focusedCooldownMultiplier, a.PendingCooldown(ActionKind.Parry), 1e-4f);

        // Gecis baglaminda (saldiri toparlanmasindan Parry) bosa: 0.75 x 1.2.
        a = new ActionResolver(r);
        a.Begin(V3Attack(), a.Request(ActionKind.Attack, 0f), 0f, 0f);
        float defAt = 0.3f + 0.4f * r.recoveryToDefenseFrom01 + 0.01f;
        d = a.Request(ActionKind.Parry, defAt);
        Eq("saldiri toparlanmasindan Parry gecis baglami", ActionContext.Transition, d.context);
        a.Begin(V3Parry(), d, r.parryCooldown, defAt);
        a.SetOutcomeCooldown(ActionKind.Parry, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Whiff, false, false));
        float tEnd = a.Hand.EndTime;
        a.Tick(tEnd + 0.01f); a.Drain(null);
        NearEq("gecisten bosa Parry: 0.75 x 1.2 = 0.90", 0.75f * r.transitionCooldownMultiplier, a.Cooldowns.Remaining("Parry", tEnd), 1e-4f);

        // Hareketli Parry: basari beklemesi x1.5 (tablo degeri; Birlesik 1.6 ayni bedel icin ikinci kez alinmaz); birlesik
        // eylemin Dash bedeli degismez.
        a = new ActionResolver(r);
        a.Begin(DashSpec(), a.Request(ActionKind.Dash, 0f), r.dashCooldown, 0f);
        d = a.Request(ActionKind.Parry, 0.05f);
        Eq("Dash icinde Parry birlesik", ActionContext.Combined, d.context);
        a.Begin(V3Parry(), d, r.parryCooldown, 0.05f);
        Eq("birlesik es okunur", ActionKind.Dash, a.CombinedWith(ActionKind.Parry));
        a.SetOutcomeCooldown(ActionKind.Parry, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Normal, false, true), 1f, true);
        float parryEnd = a.Hand.EndTime;
        a.Tick(2f); a.Drain(null);
        NearEq("hareketli normal Parry: 0.18 x 1.5", 0.18f * 1.5f, a.Cooldowns.Remaining("Parry", parryEnd), 1e-4f);
        NearEq("Dash beklemesi birlesik bedeliyle", r.dashCooldown * r.combinedCooldownMultiplier, a.Cooldowns.Remaining("Dash", 0.25f), 1e-3f);

        // Birlesik bosa: 0.75 x 1.6 = 1.2 ("birlesik eylem iki cooldown uzar" Parry seridinde de gecerli).
        a = new ActionResolver(r);
        a.Begin(DashSpec(), a.Request(ActionKind.Dash, 0f), r.dashCooldown, 0f);
        a.Begin(V3Parry(), a.Request(ActionKind.Parry, 0.05f), r.parryCooldown, 0.05f);
        a.SetOutcomeCooldown(ActionKind.Parry, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Whiff, false, true), 1f, false);
        parryEnd = a.Hand.EndTime;
        a.Tick(2f); a.Drain(null);
        NearEq("birlesik bosa Parry: 0.75 x 1.6", 0.75f * r.combinedCooldownMultiplier, a.Cooldowns.Remaining("Parry", parryEnd), 1e-4f);

        // Girdi sirasi ters (once Parry, pencere acikken Dash): Dash birlesir, Parry seridi birlesik bedeli tasir ve
        // hareketli savunma sayilir (CombinedWith); sonuc ayni.
        a = new ActionResolver(r);
        a.Begin(V3Parry(), a.Request(ActionKind.Parry, 0f), r.parryCooldown, 0f);
        Eq("tek basina Parry birlesik degil", ActionKind.None, a.CombinedWith(ActionKind.Parry));
        ActionDecision late = a.Request(ActionKind.Dash, 0.05f);
        Check("Parry penceresinde Dash birlesik", late.Accepted && late.combinedWith == ActionKind.Parry && late.context == ActionContext.Combined);
        a.Begin(DashSpec(), late, r.dashCooldown, 0.05f);
        Eq("sonradan katilan Dash Parry'de okunur", ActionKind.Dash, a.CombinedWith(ActionKind.Parry));
        a.SetOutcomeCooldown(ActionKind.Parry, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Whiff, false, true), 1f, false);
        NearEq("sonradan Dash + bosa: 0.75 x 1.6", 0.75f * r.combinedCooldownMultiplier, a.PendingCooldown(ActionKind.Parry), 1e-4f);
        a.SetOutcomeCooldown(ActionKind.Parry, DefenseOutcomeRules.Cooldown(r, DefenseOutcomeClass.Normal, false, true), 1f, true);
        NearEq("sonradan Dash + basari: 0.18 x 1.5 (Dash once ile ayni)", 0.18f * 1.5f, a.PendingCooldown(ActionKind.Parry), 1e-4f);

        // Gecisle kesilen Parry'de de sonuc beklemesi yazilir.
        a = new ActionResolver(r);
        a.Begin(V3Parry(), a.Request(ActionKind.Parry, 0f), r.parryCooldown, 0f);
        a.SetOutcomeCooldown(ActionKind.Parry, 0.28f);
        float rs = a.Hand.RecoveryStart;
        ActionDecision g = a.Request(ActionKind.Guard, rs + 0.001f);
        Check("Parry -> Gard kabul", g.Accepted && g.cancels == ActionKind.Parry);
        a.Begin(ActionSpec.Hold(ActionKind.Guard, 0f, 0f), g, 0f, rs + 0.001f);
        NearEq("kesilen Parry'nin beklemesi sonuc degeri x baglam", 0.28f * r.focusedCooldownMultiplier, a.Cooldowns.Remaining("Parry", rs + 0.001f), 1e-4f);

        // Pencere kisaltma (sonradan katilan Dash): etkin evre gecmise inmez.
        a = new ActionResolver(r);
        a.Begin(V3Parry(), a.Request(ActionKind.Parry, 0f), r.parryCooldown, 0f);
        float act0 = a.Hand.ActiveStart;
        Check("etkin evre kisalir", a.ShortenActive(ActionKind.Parry, 0.05f, act0 + 0.02f));
        NearEq("yeni etkin sure", 0.16f - 0.05f, a.Hand.Spec.active, 1e-4f);
        a.ShortenActive(ActionKind.Parry, 5f, act0 + 0.04f);
        NearEq("simdiden geriye inmez", 0.04f, a.Hand.Spec.active, 1e-4f);
        Check("toparlanmada kisaltma yok", !a.ShortenActive(ActionKind.Parry, 0.01f, act0 + 0.06f));
        NearEq("gec katilan Dash farki: acilis x (0.85 - 1)", -0.18f * 0.15f, DefenseOutcomeRules.LateMovingWindowDelta(r, 0.18f), 1e-4f);
    }

    // ───────────────────────── V3-3 ─────────────────────────
    private static void V3SubPhases()
    {
        ActionRules r = new ActionRules();
        ActionResolver a = new ActionResolver(r);
        a.Begin(V3Attack(), a.Request(ActionKind.Attack, 0f), 0f, 0f);
        ActionTimeline h = a.Hand;
        Eq("hazirligin basi Hazirlik", ActionSubPhase.Prep, h.SubPhaseAt(0.05f, r));
        NearEq("taahhut ani hazirligin %35'i", 0.07f, h.CommitTime(r));
        Eq("hazirligin kalani Taahhut", ActionSubPhase.Commit, h.SubPhaseAt(0.1f, r));
        Eq("etkin evre Darbe", ActionSubPhase.Impact, h.SubPhaseAt(0.25f, r));
        NearEq("takip sonu toparlanmanin %45'i", 0.3f + 0.4f * r.followThroughEnd01, h.FollowThroughEndTime(r));
        Eq("toparlanma basi Takip", ActionSubPhase.FollowThrough, h.SubPhaseAt(0.35f, r));
        Eq("toparlanmanin kalani Toparlanma", ActionSubPhase.Recovery, h.SubPhaseAt(0.6f, r));
        Eq("eylem bitince None", ActionSubPhase.None, h.SubPhaseAt(0.8f, r));
        Eq("cozucu alt evresi", ActionSubPhase.Commit, a.SubPhaseOf(ActionKind.Attack, 0.1f));
        Eq("baska tur icin None", ActionSubPhase.None, a.SubPhaseOf(ActionKind.Parry, 0.1f));
        NearEq("alt evre ilerlemesi (Toparlanma ortasi)", 0.5f, h.SubPhase01(0.48f + 0.11f, r), 1e-3f);
        Check("Hazirlikta Dash ile vazgecilir", a.Evaluate(ActionKind.Dash, 0.06f).Accepted);
        Eq("Taahhut'te vazgecilmez", ActionVerdict.Buffered, a.Evaluate(ActionKind.Dash, 0.1f).verdict);

        // Uc degerli evre olaylari degismez.
        List<ActionEvent> ev = new List<ActionEvent>();
        a.Tick(1f); a.Drain(ev);
        string seq = string.Join(",", ev.FindAll(x => !x.finished).ConvertAll(x => x.entered.ToString()));
        Eq("olaylar Windup,Active,Recovery", "Windup,Active,Recovery", seq);

        // Hamleye ozgu iptal siniri ve taahhutlu hazirlik.
        a = new ActionResolver(r);
        ActionSpec s = V3Attack(); s.prepCancel01 = 0.5f;
        a.Begin(s, a.Request(ActionKind.Attack, 0f), 0f, 0f);
        Check("iptal siniri %50: 0.09'da vazgecilir", a.Evaluate(ActionKind.Parry, 0.09f).Accepted);
        Eq("0.12'de taahhut", ActionSubPhase.Commit, a.SubPhaseOf(ActionKind.Attack, 0.12f));
        a = new ActionResolver(r);
        s = V3Attack(); s.committedFromStart = true;
        a.Begin(s, a.Request(ActionKind.Attack, 0f), 0f, 0f);
        Eq("taahhutlu hazirlik bastan Taahhut", ActionSubPhase.Commit, a.SubPhaseOf(ActionKind.Attack, 0.01f));
        Eq("taahhutlu hazirlikta vazgecis yok", ActionVerdict.Buffered, a.Evaluate(ActionKind.Dash, 0.01f).verdict);

        // Saldirida hareket carpani (tasarim 5).
        NearEq("hareket: Hazirlik 0.45", 0.45f, r.AttackMoveScale(ActionSubPhase.Prep, 0f, 0f));
        NearEq("hareket: Hazirlikta tam ters girdi 0.45 x 0.4", 0.18f, r.AttackMoveScale(ActionSubPhase.Prep, 0f, 1f));
        NearEq("hareket: Taahhut 0", 0f, r.AttackMoveScale(ActionSubPhase.Commit, 0.5f, 0f));
        NearEq("hareket: Darbe 0", 0f, r.AttackMoveScale(ActionSubPhase.Impact, 0.5f, 0f));
        NearEq("hareket: Takip 0.15", 0.15f, r.AttackMoveScale(ActionSubPhase.FollowThrough, 0.5f, 0f));
        NearEq("hareket: Toparlanma basi 0.35", 0.35f, r.AttackMoveScale(ActionSubPhase.Recovery, 0f, 0f));
        NearEq("hareket: Toparlanma sonu 1", 1f, r.AttackMoveScale(ActionSubPhase.Recovery, 1f, 0f));
        NearEq("hareket: saldiri yok 1", 1f, r.AttackMoveScale(ActionSubPhase.None, 0f, 1f));
    }

    // ───────────────────────── V3-4 ─────────────────────────
    private static void V3GuardAction()
    {
        ActionRules r = new ActionRules();
        ActionResolver a = new ActionResolver(r);
        ActionDecision d = a.Request(ActionKind.Guard, 5f);
        Check("bosta Gard kabul", d.Accepted);
        a.Begin(ActionSpec.Hold(ActionKind.Guard, 0f, r.guardReleaseRecovery), d, 0f, 5f);
        Eq("Gard El seridinde", ActionKind.Guard, a.Hand.Kind);
        Eq("tutuldukca etkin (100 sn sonra da)", ActionPhase.Active, a.PhaseOf(ActionKind.Guard, 105f));
        Eq("Gard -> Gard yeniden baslamaz", ActionVerdict.Buffered, a.Evaluate(ActionKind.Guard, 6f).verdict);
        ActionDecision p = a.Evaluate(ActionKind.Parry, 6f);
        Check("Gard -> Parry yasal (birak-bas)", p.Accepted && p.cancels == ActionKind.Guard);
        Check("Gard birakmak baglayici gecis degil (odaklanmis Parry)", p.context == ActionContext.Focused);
        Check("Gard -> Dash yasal", a.Evaluate(ActionKind.Dash, 6f).Accepted);
        Check("Gard -> saldiri yasal", a.Evaluate(ActionKind.Attack, 6f).Accepted);
        Check("Gard Dash ile birlesmez", !ActionResolver.CanCombine(ActionKind.Guard, ActionKind.Dash) && !ActionResolver.CanCombine(ActionKind.Dash, ActionKind.Guard));
        Check("birakinca biter", a.ReleaseHold(ActionKind.Guard, 6f));
        a.Tick(6.01f); a.Drain(null);
        Check("birakilan Gard bitti", !a.IsBusy(6.01f));
        Check("Gard'in beklemesi yok", a.Evaluate(ActionKind.Guard, 6.02f).Accepted);
        Check("tutma eylemi olmayan serit birakilmaz", !a.ReleaseHold(ActionKind.Parry, 6.02f));

        // Parry penceresi kapaninca (tus basili) Gard: toparlanma esigi/tabani beklenmez; etkin evrede degil.
        a = new ActionResolver(r);
        a.Begin(V3Parry(), a.Request(ActionKind.Parry, 0f), r.parryCooldown, 0f);
        float rs = a.Hand.RecoveryStart;
        Eq("Parry penceresi acikken Gard tampona", ActionVerdict.Buffered, a.Evaluate(ActionKind.Guard, rs - 0.01f).verdict);
        Check("pencere kapaninca Gard hemen yasal", a.Evaluate(ActionKind.Guard, rs + 0.001f).Accepted);
        NearEq("EarliestLegal(Gard) = toparlanma basi", rs, a.EarliestLegal(ActionKind.Guard, rs - 0.05f));
        // Ceza kilidini asamaz.
        a.Lock(ActionKind.Guard, 0.5f, rs);
        Eq("kilitliyken Gard tampona (ceza asilmaz)", ActionVerdict.Buffered, a.Evaluate(ActionKind.Guard, rs + 0.01f).verdict);

        // Saldiri toparlanmasindan Gard savunma esiginde.
        a = new ActionResolver(r);
        a.Begin(V3Attack(), a.Request(ActionKind.Attack, 0f), 0f, 0f);
        float defenseAt = 0.3f + 0.4f * r.recoveryToDefenseFrom01;
        Eq("saldiri toparlanmasinda esik oncesi Gard tampona", ActionVerdict.Buffered, a.Evaluate(ActionKind.Guard, defenseAt - 0.02f).verdict);
        Check("savunma esiginde Gard yasal", a.Evaluate(ActionKind.Guard, defenseAt + 0.01f).Accepted);

        // Perfect sonrasi Parry -> Parry (yeni yonle hemen).
        a = new ActionResolver(r);
        a.Begin(V3Parry(), a.Request(ActionKind.Parry, 0f), r.parryCooldown, 0f);
        float act = a.Hand.ActiveStart + 0.02f;
        Eq("normalde etkin evrede yeniden Parry yok", ActionVerdict.Buffered, a.Evaluate(ActionKind.Parry, act).verdict);
        Check("AllowRepeat", a.AllowRepeat(ActionKind.Parry));
        ActionDecision rp = a.Evaluate(ActionKind.Parry, act);
        Check("Perfect sonrasi etkin evrede yeniden Parry yasal", rp.Accepted && rp.cancels == ActionKind.Parry);
        Check("yeniden Parry gecis bedeli odemez", rp.context != ActionContext.Transition);
        Eq("baska turler degismez (etkin evrede Dash yok)", ActionVerdict.Buffered, a.Evaluate(ActionKind.Attack, act).verdict);
        Check("toparlanmada da yasal", a.Evaluate(ActionKind.Parry, a.Hand.RecoveryStart + 0.001f).Accepted);
        NearEq("EarliestLegal(Parry) simdi", act, a.EarliestLegal(ActionKind.Parry, act));
    }

    // ───────────────────────── V3-5 ─────────────────────────
    private static void V3PriorityBuffer()
    {
        ActionRules r = new ActionRules();
        ActionResolver a = new ActionResolver(r);
        ActionDecision rel;
        a.Begin(V3Attack(), a.Request(ActionKind.Attack, 0f), 0f, 0f);
        Eq("toparlanma esiginden once Parry tampona", ActionVerdict.Buffered, a.Request(ActionKind.Parry, 0.40f, 0f, 1f).verdict);
        Eq("ardindan saldiri da tampona", ActionVerdict.Buffered, a.Request(ActionKind.Attack, 0.41f).verdict);
        Eq("saldiri spami savunma niyetini ezmez", ActionKind.Parry, a.BufferedKind);
        Eq("saldiri kendi sinifinda bekler", ActionKind.Attack, a.BufferedKindOf(BufferPriority.Attack));
        Eq("Dash da kendi sinifinda", ActionVerdict.Buffered, a.Request(ActionKind.Dash, 0.42f).verdict);
        Check("uc sinif ayri", a.IsBuffered(ActionKind.Parry) && a.IsBuffered(ActionKind.Dash) && a.IsBuffered(ActionKind.Attack));

        // Ilk yasal pencerede once savunma cikar; komut anindaki nisan ve an korunur.
        float defOpen = 0.3f + 0.4f * r.recoveryToDefenseFrom01;
        // Dash esigi (0.45) savunmadan once acilir: yasal olan Dash cikar, savunma beklemeye devam eder.
        float dashOpen = 0.3f + 0.4f * r.recoveryToDashFrom01;
        Check("savunma yasal degilken yasal Dash cikar", a.TryReleaseBuffer(dashOpen + 0.001f, out rel) && rel.kind == ActionKind.Dash);
        Check("Dash'ten ONCE basilan saldiri eskir (atilir)", !a.IsBuffered(ActionKind.Attack));
        Check("savunma girisi korunur", a.IsBuffered(ActionKind.Parry));

        a = new ActionResolver(r);
        a.Begin(V3Attack(), a.Request(ActionKind.Attack, 0f), 0f, 0f);
        a.Request(ActionKind.Parry, defOpen - 0.1f, 0f, 1f);
        a.Request(ActionKind.Attack, defOpen - 0.05f);
        Check("pencerede savunma cikar", a.TryReleaseBuffer(defOpen + 0.001f, out rel) && rel.kind == ActionKind.Parry);
        Check("tampondan cikan karar komut anindaki nisani tasir", rel.hasAim && rel.aimX == 0f && rel.aimY == 1f);
        NearEq("komut ani basis ani", defOpen - 0.1f, rel.commandTime);
        Check("Parry'den SONRA basilan saldiri tamponda kalir (karsilik niyeti)", a.IsBuffered(ActionKind.Attack));

        // Ayni sinifin yeni girdisi eskisinin yerini alir.
        a = new ActionResolver(r);
        a.Begin(V3Attack(), a.Request(ActionKind.Attack, 0f), 0f, 0f);
        a.Request(ActionKind.Parry, 0.21f, 1f, 0f);
        a.Request(ActionKind.BloodAccept, 0.22f, -1f, 0f);
        Eq("ayni sinif: yeni girdi", ActionKind.BloodAccept, a.BufferedKind);
        a.Request(ActionKind.Parry, 0.23f, 0f, -1f);
        Eq("ayni sinif: son basilan", ActionKind.Parry, a.BufferedKind);

        // Sure dolumu sinif basina.
        a.Tick(0.23f + r.inputBufferSeconds + 0.01f);
        Eq("suresi dolan giris atilir", ActionKind.None, a.BufferedKind);

        // Dogrudan kabul de nisani tasir; nisansiz istek tasimaz.
        a = new ActionResolver(r);
        ActionDecision d = a.Request(ActionKind.Parry, 3f, 0.6f, 0.8f);
        Check("dogrudan kabulde nisan", d.Accepted && d.hasAim && d.aimX == 0.6f && d.aimY == 0.8f);
        Check("nisansiz istek nisan tasimaz", !new ActionResolver(r).Request(ActionKind.Dash, 0f).hasAim);

        // Kabul edilen yuksek oncelik eski dusuk oncelikliyi atar.
        a = new ActionResolver(r);
        a.Begin(V3Attack(), a.Request(ActionKind.Attack, 0f), 0f, 0f);
        a.Request(ActionKind.Attack, 0.21f);
        a.Lock(ActionKind.Dash, 0f, 0.21f);
        a.Begin(DashSpec(), a.Request(ActionKind.Dash, 0.3f + 0.4f * r.recoveryToDashFrom01 + 0.01f), r.dashCooldown, 0.3f + 0.4f * r.recoveryToDashFrom01 + 0.01f);
        Check("kabul edilen Dash eski saldiri girdisini atar (Dash+saldiri sanilmaz)", !a.IsBuffered(ActionKind.Attack));

        // Interrupt tamponu siler (V2 ile ayni).
        a = new ActionResolver(r);
        a.Begin(V3Attack(), a.Request(ActionKind.Attack, 0f), 0f, 0f);
        a.Request(ActionKind.Parry, 0.21f); a.Request(ActionKind.Dash, 0.21f); a.Request(ActionKind.Attack, 0.21f);
        a.Interrupt(0.22f);
        Eq("sendeleme butun siniflari siler", ActionKind.None, a.BufferedKind);
        Check("saldiri sinifi da silindi", a.BufferedKindOf(BufferPriority.Attack) == ActionKind.None);

        Check("oncelik siniflari", ActionResolver.PriorityOf(ActionKind.Guard) == BufferPriority.Defense
            && ActionResolver.PriorityOf(ActionKind.BloodAccept) == BufferPriority.Defense
            && ActionResolver.PriorityOf(ActionKind.Dash) == BufferPriority.Dash
            && ActionResolver.PriorityOf(ActionKind.Ability) == BufferPriority.Attack);
    }

    // ───────────────────────── V3-6 ─────────────────────────
    private static void V3FactKinds()
    {
        CombatFactKind[] failures =
        {
            CombatFactKind.ParryWhiffed, CombatFactKind.ParryWrongDirection, CombatFactKind.AttackBlocked,
            CombatFactKind.AttackParriedByEnemy, CombatFactKind.AttackPerfectParriedByEnemy, CombatFactKind.ClashCrushed,
            CombatFactKind.PlayerGuardBroken,
        };
        CombatFactKind[] unrewarded = new CombatFactKind[failures.Length + 2];
        failures.CopyTo(unrewarded, 0);
        unrewarded[failures.Length] = CombatFactKind.Guarded;
        unrewarded[failures.Length + 1] = CombatFactKind.AttackCancelled;

        Check("Guarded odul bandi disinda", !CombatFact.IsDefenseSuccess(CombatFactKind.Guarded) && !CombatFact.IsMistake(CombatFactKind.Guarded)
            && CombatFact.IsNeutralDefense(CombatFactKind.Guarded));
        bool allMistake = true;
        foreach (CombatFactKind k in failures) if (!CombatFact.IsMistake(k) || CombatFact.IsDefenseSuccess(k)) allMistake = false;
        Check("V3 hata turleri hata bandinda", allMistake);
        Check("AttackCancelled notr", !CombatFact.IsMistake(CombatFactKind.AttackCancelled) && !CombatFact.IsDefenseSuccess(CombatFactKind.AttackCancelled));
        Check("oyuncu gard kirilmasi dusmaninkiyle karismaz", CombatFactKind.PlayerGuardBroken != CombatFactKind.GuardBroken
            && CombatFact.IsDefenseFailure(CombatFactKind.PlayerGuardBroken) && !CombatFact.IsDefenseFailure(CombatFactKind.GuardBroken));
        Check("ceza siniflari", CombatFact.IsAttackPunished(CombatFactKind.AttackParriedByEnemy) && !CombatFact.IsAttackPunished(CombatFactKind.Parry));

        // Odul aboneleri: Tempo (Savunma Butcesi), Karsilik Gucu, butce ilerlemesi, XP, Olcu/akis aileleri.
        DefenseBudget budget = new DefenseBudget(new TempoEconomyRules());
        CounterPower counter = new CounterPower(new TempoEconomyRules());
        SkillXpRules xp = new SkillXpRules();
        bool none = true; string bad = "";
        foreach (CombatFactKind k in unrewarded)
        {
            CombatFact f = new CombatFact { kind = k, rootId = 1, quality = ThreatQuality.Normal };
            bool rewarded = budget.BaseGain(k) != 0f || counter.GainOf(k) != 0f || counter.AddDefense(k, 0f) != 0f
                || CombatFact.CountsAsBudgetProgress(f) || GuardMath.IsDefenseAnswer(k) || OpeningTracker.Opens(k)
                || VariedChainTracker.FamilyOf(k) != ActionFamily.None || FlowMeter.ActionOf(k) != FlowAction.None;
            foreach (SkillXpSource s in xp.sources) if (s.kind == k && s.xp > 0) rewarded = true;
            if (rewarded) { none = false; bad += k + " "; }
        }
        Check("Guarded ve hata turleri hicbir odul uretmez (Tempo, Karsilik, butce, XP, zincir, akis)", none, bad);
        Check("Gard zinciri bozmaz, hatalar bozar", !VariedChainTracker.Breaks(CombatFactKind.Guarded)
            && VariedChainTracker.Breaks(CombatFactKind.ParryWhiffed) && VariedChainTracker.Breaks(CombatFactKind.AttackPerfectParriedByEnemy));
        bool pen = false;
        foreach (SkillXpPenalty p in xp.penalties) if (p.kind == CombatFactKind.ParryWrongDirection && p.xp < 0) pen = true;
        Check("yanlis yon Parry eski kacirilan Parry cezasini alir", pen);
        foreach (SkillXpPenalty p in xp.penalties) if (p.kind == CombatFactKind.Guarded) pen = false;
        Check("Gard cezasiz", pen);

        // Darbe hissi: ezici yenilgi Clash girdisi, Gard degil.
        ImpactInput ii = new ImpactInput();
        Check("ClashCrushed darbe girdisi (V3 P5: ayri ezici yenilgi bandi)", ImpactFacts.Relevant(CombatFactKind.ClashCrushed)
            && ImpactFacts.Merge(ref ii, CombatFactKind.ClashCrushed) && ii.isClash && ii.clash == ClashBand.Crushed);
        // P2: Gard artik ayri bir darbe girdisidir (odul degil; tok yerel duraklama, yavas cekim/zoom yok).
        ImpactInput gi = new ImpactInput();
        Check("Guarded ayri darbe girdisi (odul girdisi degil)", ImpactFacts.Relevant(CombatFactKind.Guarded)
            && ImpactFacts.Merge(ref gi, CombatFactKind.Guarded) && gi.guarded && !gi.parry && !gi.perfectParry);

        // Rapor.
        bool labeled = true, advice = true;
        foreach (CombatFactKind k in unrewarded) if (string.IsNullOrEmpty(RunReportBuilder.LabelFor(k))) labeled = false;
        Check("yeni turlerin rapor etiketi var", labeled);
        foreach (CombatFactKind k in new[] { CombatFactKind.ParryWhiffed, CombatFactKind.ParryWrongDirection, CombatFactKind.AttackParriedByEnemy,
            CombatFactKind.AttackPerfectParriedByEnemy, CombatFactKind.ClashCrushed, CombatFactKind.PlayerGuardBroken })
            if (!RunReportBuilder.IsListedMistake(k) || string.IsNullOrEmpty(RunReportBuilder.AdviceFor(k))) advice = false;
        Check("V3 hatalari raporda onerili", advice);
        Check("Gard ve iptal hata listesinde degil", !RunReportBuilder.IsListedMistake(CombatFactKind.Guarded)
            && !RunReportBuilder.IsListedMistake(CombatFactKind.AttackCancelled) && !RunReportBuilder.IsListedMistake(CombatFactKind.AttackBlocked));

        // AI gozlemi: Gard Parry sayilmaz, ayri oran.
        EncounterObserver o = new EncounterObserver();
        o.OnThreatResponse(ThreatOutcome.Guarded);
        Check("Gard gozlemi GuardRate'e", o.GuardRate > 0f && o.ParryRate == 0f && o.DashRate == 0f);
    }

    // ───────────────────────── V3-7 ─────────────────────────
    private static void V3ThreatFlags()
    {
        ThreatInfo light = ThreatInfo.Melee(3, ThreatWeight.Light, ThreatQuality.Normal, "slash");
        ThreatInfo heavy = ThreatInfo.Melee(3, ThreatWeight.Heavy, ThreatQuality.Normal, "cleave");
        ThreatInfo area = ThreatInfo.Melee(3, ThreatWeight.Area, ThreatQuality.Normal, "slam");
        Check("Melee: Kanli Kabul'e acik, gardlanir", light.bloodAcceptable && light.guardable && heavy.guardable);
        Check("alan saldirisi gardlanmaz", !area.guardable);
        Check("agirlik: normal / agir", light.force == ThreatForce.Normal && heavy.force == ThreatForce.Heavy && area.force == ThreatForce.Heavy);
        Check("mermi hafif", ThreatLedger.VolleyInfo(light, true).force == ThreatForce.Light);
        Check("bilinmeyen kimlik Kanli Kabul'e kapali (varsayilan false)", !ThreatLedger.Allows(new ThreatInfo(), ThreatOutcome.BloodAccepted));

        ThreatLedger l = new ThreatLedger();
        int g = l.Issue(light, 0f, 0.5f);
        ThreatResolution res = l.Defend(g, ThreatOutcome.Guarded, 0.5f);
        Check("Gard ilk cozum, savunuldu", res.first && res.defended);
        Check("Gard'dan sonra Parry odulu yok", !l.Defend(g, ThreatOutcome.Parried, 0.5f).first);
        Check("tam Gard hasar vermez", !l.RegisterHit(g, 0.51f));
        Check("tam Gard'da hasar gecmez", !l.Get(g).TakesDamageThroughDefense);

        int ks = l.Issue(light, 0f, 0.5f);
        l.Defend(ks, ThreatOutcome.Guarded, 0.5f);
        l.Get(ks).partialDamage = true;   // Kanli Durus: azaltilmis hasar
        Check("kismi hasarli Gard bir kez hasar verir", l.RegisterHit(ks, 0.5f) && !l.RegisterHit(ks, 0.6f));
        Check("kismi Gard kaydi savunulmus ve hasarli", l.Get(ks).Defended && l.Get(ks).damaged);

        int ar = l.Issue(area, 0f, 0.5f);
        Check("gardlanamaz saldiri Gard ile cozulmez", !l.Defend(ar, ThreatOutcome.Guarded, 0.5f).first && l.Get(ar).IsOpen);

        ThreatInfo noBlood = heavy; noBlood.bloodAcceptable = false;
        int nb = l.Issue(noBlood, 0f, 0.5f);
        Check("bloodAcceptable olmayan saldiri kabul edilemez", !l.Defend(nb, ThreatOutcome.BloodAccepted, 0.5f).first);
        Check("reddedilen kabul tehdidi acik birakir", l.Get(nb).IsOpen);
    }

    // ───────────────────────── V3-8 ─────────────────────────
    private static void V3PlayerGuard()
    {
        ActionRules r = new ActionRules();
        PlayerGuard g = new PlayerGuard(r);
        NearEq("dolu baslar", 100f, g.Value(0f));
        g.BeginHold(0f);
        NearEq("tutmak bedelsiz", 100f, g.Value(30f));
        GuardHitResult h = g.Absorb(ThreatForce.Light, 30f);
        NearEq("hafif 18", 82f, h.after);
        Check("hafif geri itmez", h.absorbed && !h.knockback && !h.broken);
        h = g.Absorb(ThreatForce.Normal, 30.1f);
        NearEq("normal 28", 54f, h.after);
        NearEq("tutarken dolmaz", 54f, g.Value(40f));
        g.EndHold(40f);
        NearEq("biraktiktan 1.2 sn icinde dolmaz", 54f, g.Value(41.1f));
        NearEq("sonra 35/sn", 54f + 35f * 0.8f, g.Value(42f), 1e-2f);
        NearEq("tavan", 100f, g.Value(60f));

        // Kanli Durus carpani ve agir isabet.
        g = new PlayerGuard(r);
        h = g.Absorb(ThreatForce.Normal, 0f, r.bloodStanceGuardCostMultiplier);
        NearEq("Kanli Durus x1.3", 100f - 28f * 1.3f, h.after);
        h = g.Absorb(ThreatForce.Heavy, 0.1f);
        Check("agir isabet geri iter", h.knockback);
        // Isabet dolum gecikmesini yeniler.
        NearEq("isabet sonrasi gecikme", h.after, g.Value(1.2f));

        // Kirilma.
        g = new PlayerGuard(r);
        g.BeginHold(0f);
        g.Absorb(ThreatForce.Heavy, 0f);
        h = g.Absorb(ThreatForce.Heavy, 0.2f);
        Check("ikinci agir isabet kirar", h.broken && h.after == 0f && h.absorbed);
        h = g.Absorb(ThreatForce.Heavy, 0.3f);
        Check("bosken isabet tasma ile kirar", h.broken && h.overflow == 50f);
        Check("kirilinca tutma biter", !g.Holding);
        Eq("kirilma sayisi", 2, g.BreakCount);
        NearEq("kirildiktan sonra gecikmeyle dolar", 35f * 0.5f, g.Value(0.3f + 1.2f + 0.5f), 1e-2f);
        g.Reset();
        NearEq("Reset dolu", 100f, g.Value(5f));

        // Kirilma kilidi cozucuye ceza profiliyle yazilir (surucu AbsorbGuardHit bunu yapar).
        ActionResolver a = new ActionResolver(r);
        a.ApplyPunish(r.punishGuardBreak, 0f, 0f, 9, ActionLockClass.GuardBreak);
        Check("gard kirilmasi: Parry/Gard 1.2 sn kilitli, saldiri 0.45", a.IsLocked(ActionKind.Guard, 1.15f) && a.IsLocked(ActionKind.Parry, 1.15f)
            && !a.IsLocked(ActionKind.Guard, 1.25f) && !a.IsLocked(ActionKind.Attack, 0.5f) && a.IsLocked(ActionKind.Attack, 0.4f));
        Eq("kilit sinifi GuardBreak", ActionLockClass.GuardBreak, a.LockOf(ActionKind.Guard, 1f).lockClass);
        Check("gard kirikken Dash acik", a.Evaluate(ActionKind.Dash, 0.1f).Accepted);
    }
}
