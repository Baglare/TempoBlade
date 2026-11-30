using System;
using System.Collections.Generic;
using System.IO;

// Combat V3 P8: Boss V3 (combat-v3-teknik-plan.md P8; tasarim 6.4, 4.1, 3.3, 3.4).
public static partial class Program
{
    private static void CombatV3BossGroups()
    {
        Group("V3-P8a boss durumlari: acik / savunmaya hazir / taahhutlu", V3BossStates);
        Group("V3-P8b boss savunma kimligi ve okuma profili", V3BossIdentity);
        Group("V3-P8c boss hamle verisi: Parry tepkisi, karsilik, siyrilma, durus", V3BossMoveData);
        Group("V3-P8d dallanan zincir tablosu", V3BossBranching);
        Group("V3-P8e zincir adalet: daha zor dal yeniden sorulur", V3BossBranchFairness);
        Group("V3-P8f tekrar kontrol siniri", V3BossFatigue);
        Group("V3-P8g cifte kirilma", V3DoubleBreak);
        Group("V3-P8h faz listesi (can esigi tek tetik degil)", V3BossPhases);
        Group("V3-P8i cagirma kapasitesi", V3BossSummons);
        Group("V3-P8j alti boss asset'i V3 ile", V3BossAssets);
    }

    private static List<AttackDefinition> V3BossMoves(BossMoveType t, bool heavy = false, float windup = 0.3f, int count = 4, bool human = false)
    {
        EnemyMoveLibrary.BossMoveSpec s = B2Spec(t, 1f, heavy);
        s.windup = windup; s.count = count;
        return EnemyMoveLibrary.BossMoves(new List<EnemyMoveLibrary.BossMoveSpec> { s }, EnemyMoveLibrary.BossTuning.Default, human, true);
    }

    private static void V3BossStates()
    {
        Eq("bosta, aciklik yok: savunmaya hazir", BossDefenseState.GuardReady,
            BossStateRules.Derive(EnemyBrainState.Observe, true, false, false, false, 10f, 9f));
        Eq("saldiri hazirligi: taahhutlu", BossDefenseState.Committed,
            BossStateRules.Derive(EnemyBrainState.Prepare, true, false, false, false, 10f, 0f));
        Eq("saldiri taahhudu: taahhutlu", BossDefenseState.Committed,
            BossStateRules.Derive(EnemyBrainState.Commit, true, false, false, false, 10f, 0f));
        Eq("gard durusu (saldiri degil, gardli): savunmaya hazir", BossDefenseState.GuardReady,
            BossStateRules.Derive(EnemyBrainState.Commit, false, true, false, false, 10f, 0f));
        Eq("gardsiz durus (cagirma): taahhutlu", BossDefenseState.Committed,
            BossStateRules.Derive(EnemyBrainState.Prepare, false, false, false, false, 10f, 0f));
        Eq("toparlanma: acik", BossDefenseState.Open, BossStateRules.Derive(EnemyBrainState.Recover, true, false, false, false, 10f, 0f));
        Eq("saldiri sonrasi aciklik penceresi: acik", BossDefenseState.Open,
            BossStateRules.Derive(EnemyBrainState.Observe, true, false, false, false, 10f, 10.3f));
        Eq("kirik gard: acik (hareketsiz degil)", BossDefenseState.Open,
            BossStateRules.Derive(EnemyBrainState.Observe, true, false, true, false, 10f, 0f));
        Eq("kirik gardla durus: acik", BossDefenseState.Open, BossStateRules.Derive(EnemyBrainState.Commit, false, true, true, false, 10f, 0f));
        Eq("denge kirik: kirik", BossDefenseState.Broken, BossStateRules.Derive(EnemyBrainState.Observe, true, false, false, true, 10f, 0f));
        Eq("zincir adimlari arasi: taahhutlu (keyfi savunma yok)", BossDefenseState.Committed,
            BossStateRules.Derive(EnemyBrainState.Observe, true, false, false, false, 10f, 0f, true));
        Eq("zincir arasi ama acik pencere: acik kalir", BossDefenseState.Open,
            BossStateRules.Derive(EnemyBrainState.Observe, true, false, false, false, 10f, 11f, true));
        Check("yalniz savunmaya hazir boss savunur", BossStateRules.CanDefend(BossDefenseState.GuardReady)
            && !BossStateRules.CanDefend(BossDefenseState.Open) && !BossStateRules.CanDefend(BossDefenseState.Committed)
            && !BossStateRules.CanDefend(BossDefenseState.Broken));
        // CanAct (P4) ile birlikte: taahhutlu saldiri kendi basina da savunmaz.
        Check("P4 kurali korunur: kendi saldirisinda savunma yok", !EnemyDefenseChoice.CanAct(EnemyBrainState.Commit, false, true, true));

        BossRules r = new BossRules();
        NearEq("saldiri sonrasi acik pencere", r.openAfterAttackSeconds, BossStateRules.OpenWindow(false, 1f, r));
        Check("iska daha uzun acik birakir", BossStateRules.OpenWindow(true, 1f, r) > BossStateRules.OpenWindow(false, 1f, r));
        Check("faz carpani pencereyi buyutur (Son Direnis)", BossStateRules.OpenWindow(false, 1.4f, r) > BossStateRules.OpenWindow(false, 1f, r));
        NearEq("faz carpani 0 = 1", BossStateRules.OpenWindow(false, 0f, r), BossStateRules.OpenWindow(false, 1f, r));
    }

    private static void V3BossIdentity()
    {
        Eq("Insan golgesi teknik", BossIdentity.Technical, BossIdentityRules.Derive(BossIdentity.Auto, true, false, true, 1));
        Eq("Iblis golgesi vahsi", BossIdentity.Feral, BossIdentityRules.Derive(BossIdentity.Auto, false, true, true, 2));
        Eq("Kanli Kabul durusu olan vahsi", BossIdentity.Feral, BossIdentityRules.Derive(BossIdentity.Auto, true, true, false, 0));
        Eq("gard durusu olan disiplinli", BossIdentity.Disciplined, BossIdentityRules.Derive(BossIdentity.Auto, true, false, false, 0));
        Eq("digerleri fiziksel", BossIdentity.Physical, BossIdentityRules.Derive(BossIdentity.Auto, false, false, false, 0));
        Eq("profil kimligi ustundur", BossIdentity.Technical, BossIdentityRules.Derive(BossIdentity.Technical, true, false, false, 0));

        BossRules r = new BossRules();
        EnemyDefenseProfile tech = BossIdentityRules.Profile(BossIdentity.Technical, r, false, 0f);
        EnemyDefenseProfile disc = BossIdentityRules.Profile(BossIdentity.Disciplined, r, false, 0f);
        EnemyDefenseProfile phys = BossIdentityRules.Profile(BossIdentity.Physical, r, false, 0f);
        EnemyDefenseProfile feral = BossIdentityRules.Profile(BossIdentity.Feral, r, false, 0f);
        Check("teknik: Parry ve Perfect var, blok yok", EnemyDefenseProfiles.Allows(tech, EnemyDefenseKind.PerfectParry) && !EnemyDefenseProfiles.Allows(tech, EnemyDefenseKind.Block));
        Check("disiplinli: blok, Parry, Perfect", EnemyDefenseProfiles.Allows(disc, EnemyDefenseKind.Block) && EnemyDefenseProfiles.Allows(disc, EnemyDefenseKind.PerfectParry));
        Check("fiziksel: yalniz blok", EnemyDefenseProfiles.Allows(phys, EnemyDefenseKind.Block) && !EnemyDefenseProfiles.Allows(phys, EnemyDefenseKind.Parry));
        Check("vahsi: Parry var, Perfect yok", EnemyDefenseProfiles.Allows(feral, EnemyDefenseKind.Parry) && !EnemyDefenseProfiles.Allows(feral, EnemyDefenseKind.PerfectParry));
        Check("boss profilleri pasif gard kaldirmaz (rastgele/otomatik savunma yok)", !EnemyDefenseChoice.GuardUp(disc, 1f) && !EnemyDefenseChoice.GuardUp(tech, 1f));
        Check("Perfect kararinin gecikmesi normalden kisa degil", disc.perfectParryDecisionDelay >= disc.parryDecisionDelay && tech.perfectParryDecisionDelay >= tech.parryDecisionDelay);

        // Insan golgesi: gorunur siyrilma (zar yok). V3 esigi yeni alandan (v3SlipThreshold; negatif = kimlik varsayilani);
        // eski mirrorSidestepChance okunmaz (asset tuzagi, inceleme P7-9 #10).
        EnemyDefenseProfile h35 = BossIdentityRules.Profile(BossIdentity.Technical, r, true, -1f);
        EnemyDefenseProfile h80 = BossIdentityRules.Profile(BossIdentity.Technical, r, true, 0.4f);
        Check("Insan golgesi siyrilabilir", EnemyDefenseProfiles.Allows(h35, EnemyDefenseKind.Slip));
        NearEq("negatif alan: kimlik varsayilani (eski 0.35 verisinin karsiligi 0.59)", 0.59f, h35.slipThreshold);
        NearEq("V3 alani esigi dogrudan verir", 0.4f, h80.slipThreshold);
        NearEq("esik alt siniri 0.2", 0.2f, BossIdentityRules.Profile(BossIdentity.Technical, r, true, 0.05f).slipThreshold);
        Check("Insan disi teknik boss siyrilmaz", !EnemyDefenseProfiles.Allows(tech, EnemyDefenseKind.Slip));

        // Ayni okuma kurali: esik alti hic, esik ustu Parry, Perfect esigi ustu Perfect; kendi saldirisinda hic.
        Eq("okuma dusuk: savunma yok", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(tech, 0.3f, true, true, true, true));
        Eq("okuma Parry esiginde", EnemyDefenseKind.Parry, EnemyDefenseChoice.Choose(tech, 0.6f, true, true, true, false));
        Eq("okuma Perfect esiginde", EnemyDefenseKind.PerfectParry, EnemyDefenseChoice.Choose(tech, 0.9f, true, true, true, false));
        Eq("taahhutlu/acik boss savunmaz", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(tech, 0.95f, false, true, true, true));
        Eq("fiziksel boss okununca bloklar", EnemyDefenseKind.Block, EnemyDefenseChoice.Choose(phys, 0.7f, true, true, true, false));
        Eq("kirik gard: fiziksel boss bloklayamaz", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(phys, 0.7f, true, false, false, false));
        // Gosterilmeden kullanilmaz: mor Parry durusu kirmizi Perfect'e donusmez.
        Eq("gosterilen durustan guclu savunma yok", EnemyDefenseKind.Parry, EnemyDefenseChoice.CapToShown(EnemyDefenseKind.PerfectParry, EnemyDefenseKind.Parry));
        Eq("durus gosterilmediyse savunma yok", EnemyDefenseKind.None, EnemyDefenseChoice.CapToShown(EnemyDefenseKind.Parry, EnemyDefenseKind.None));
    }

    private static void V3BossMoveData()
    {
        List<AttackDefinition> chain = V3BossMoves(BossMoveType.ChainStrike, false, 0.26f, 5);
        List<AttackDefinition> special = V3BossMoves(BossMoveType.ChainStrike, true, 0.26f, 5);
        List<AttackDefinition> combo = V3BossMoves(BossMoveType.MeleeCombo);
        B2ValidateList("V3 zincir + ortak hamleler", chain);
        B2ValidateList("V3 ozel zincir", special);
        B2ValidateList("V3 kombo", combo);
        ActionRules ar = new ActionRules();
        EnemyDefenseProfile prof = BossIdentityRules.Profile(BossIdentity.Disciplined, new BossRules(), false, 0f);

        AttackDefinition next = B2Find(chain, "chain_next");
        Check("akiskan boss zinciri normal Parry'ye dayanir, Perfect'e dayanmaz", next.chainSurvivesParry && !next.chainSurvivesPerfect);
        Check("boss adimi Perfect gard hasari normalden az degil", next.perfectParryGuardDamage >= next.parryGuardDamage && next.parryGuardDamage > 0f);
        Check("boss adimi Perfect tepkisi normalden kisa degil", next.perfectParriedRecovery >= next.parriedRecovery);
        EnemyParryReactionPlan pn = EnemyParryReactionRules.Plan(next, DefenseOutcomeClass.Normal, ar, 0.25f, prof);
        EnemyParryReactionPlan pp = EnemyParryReactionRules.Plan(next, DefenseOutcomeClass.Perfect, ar, 0.25f, prof);
        Check("normal Parry: yalniz bu darbe, zincir surer (gard baskisi var)", !pn.interrupt && pn.guardDamage > 0f && pn.weakenChain);
        Check("Perfect Parry: zincir kesilir, hamleye ozgu toparlanma", pp.interrupt && Math.Abs(pp.stunSeconds - next.perfectParriedRecovery) < 1e-3f);
        Check("Perfect hicbir zaman normalden zayif degil (gard hasari)", pp.guardDamage >= pn.guardDamage);
        EnemyParryReactionPlan br = EnemyParryReactionRules.OnBreak(pn, 0.25f, prof.parryDecisionDelay);
        Check("gard/denge kirilirsa dayanan zincir de kesilir", br.interrupt && br.stunSeconds >= 0.25f - 1e-4f);

        AttackDefinition specialLead = B2Find(special, "chain");
        AttackDefinition specialNext = B2Find(special, "chain_next");
        Check("ozel (agir) zincirin bas hamlesi Perfect'e de dayanir", specialLead.chainSurvivesPerfect && specialLead.chainSurvivesParry);
        Check("ozel zincirin ara adimi zayif halka: her Parry keser", !specialNext.chainSurvivesPerfect && !specialNext.chainSurvivesParry
            && EnemyParryReactionRules.Plan(specialNext, DefenseOutcomeClass.Normal, ar, 0.25f, prof).interrupt);
        Check("ozel zincir Perfect'te gard hasarini alip surer",
            !EnemyParryReactionRules.Plan(specialLead, DefenseOutcomeClass.Perfect, ar, 0.25f, prof).interrupt);
        Check("hafif zincirin bas hamlesi Perfect'e dayanmaz", !B2Find(chain, "chain").chainSurvivesPerfect);
        Check("kombo ilk iki vurusu normal Parry'ye dayanir", B2Find(combo, "combo").chainSurvivesParry && B2Find(combo, "combo_2").chainSurvivesParry);
        Check("kombo sonu savusturulamaz (Parry verisi anlamsiz)", !B2Find(combo, "combo_last").parryable);

        // Ortak V3 hamleleri: karsilik yalniz gorunur kilitte; geri adim saldiri degil.
        AttackDefinition rip = B2Find(chain, "boss_riposte");
        Check("karsilik saldiri ve cezalandirma etiketli", rip != null && rip.IsAttack && rip.Has(AttackTag.Punish) && !rip.Has(AttackTag.FollowUp));
        BrainContext c = new BrainContext { distance = 1.5f, lineOfSight = true, intelligence = EnemyIntelligence.Master, budgetAvailable = 9 };
        Check("oyuncu kilitli degilken karsilik secilmez (gizli bekleme okunmaz)", !UtilityBrain.IsValid(rip, c, null));
        c.playerPunishLocked = true;
        Check("oyuncu gorunur kilitteyken karsilik gecerli", UtilityBrain.IsValid(rip, c, null));
        Check("karsiligin uyarisi adil tabandan kisa degil", rip.windup >= 0.22f && rip.windup >= AttackDefinition.LongLungeMinWindup);
        AttackDefinition back = B2Find(chain, "boss_backstep");
        Check("geri adim saldiri degil, 180 derece atilma", back != null && !back.IsAttack && Math.Abs(back.lungeAngleDegrees - 180f) < 1e-3f && back.threatCost == 0);
        Check("3 arguman BossMoves ortak hamle eklemez (eski cagiranlar)",
            B2Find(EnemyMoveLibrary.BossMoves(new List<EnemyMoveLibrary.BossMoveSpec> { B2Spec(BossMoveType.ChainStrike) }, EnemyMoveLibrary.BossTuning.Default, false), "boss_riposte") == null);

        // Insan golgesinin Adim'i: gorunur siyrilma (tepkisel), zincir adimi degil, dokunulmazlik yok.
        AttackDefinition side = B2Find(V3BossMoves(BossMoveType.GuardStance, false, 0.6f, 3, true), "sidestep");
        Check("Adim tepkisel siyrilma (ritim okumasi baslatir)", side != null && side.Has(AttackTag.Reactive) && side.defenseKind == (int)EnemyDefenseKind.Slip);
        Check("Adim puanlamayla secilmez (zar yok)", !UtilityBrain.IsValid(side, c, null));
        Check("Adim saldiri degil, zincir adimi degil", !side.IsAttack && !side.Has(AttackTag.FollowUp) && side.lungeDistance > 0f);

        // Gard durusu: acikca isaretli blok durusu; gosterilmeden once taahhut edilen saldiriyi karsilamaz.
        AttackDefinition guard = B2Find(V3BossMoves(BossMoveType.GuardStance), "guard");
        Eq("gard durusu blok savunmasi tasir", (int)EnemyDefenseKind.Block, guard.stanceDefense);
        Eq("durus gorundukten sonra taahhut edilen hafif vurus bloklanir", EnemyDefenseKind.Block,
            EnemyStanceRules.Resolve(guard, EnemyBrainState.Commit, true, false, false, false, true, true, 0f, prof, 5f, 5.3f, 0.2f));
        Eq("durustan once taahhut edilen vurus bloklanmaz", EnemyDefenseKind.None,
            EnemyStanceRules.Resolve(guard, EnemyBrainState.Commit, true, false, false, false, true, true, 0f, prof, 5f, 5.05f, 0.2f));
        Eq("agir darbe durusu deler", EnemyDefenseKind.None,
            EnemyStanceRules.Resolve(guard, EnemyBrainState.Commit, true, true, false, false, true, true, 0f, prof, 5f, 5.5f, 0.2f));
        Eq("yandan gelen vurus durusla karsilanmaz", EnemyDefenseKind.None,
            EnemyStanceRules.Resolve(guard, EnemyBrainState.Commit, false, false, false, false, true, true, 0f, prof, 5f, 5.5f, 0.2f));

        // Dal adimlari: kendi uyarisi; uzun atilma okunur hazirlik; gecikmeli adim olagan adimdan uzun uyarir.
        AttackDefinition lunge = B2Find(chain, "chain_lunge");
        AttackDefinition delay = B2Find(chain, "chain_delay");
        Check("zincir dal adimlari var (atilma, gecikme)", lunge != null && delay != null && B2Find(combo, "combo_lunge") != null && B2Find(combo, "combo_delay") != null);
        Check("dal adimlari zincir adimi", lunge.Has(AttackTag.FollowUp) && delay.Has(AttackTag.FollowUp));
        Check("mesafe kapatan atilma okunur hazirlikla", lunge.lungeDistance >= AttackDefinition.LongLungeDistance && lunge.windup >= AttackDefinition.LongLungeMinWindup);
        Check("gecikmeli adim olagan adimdan uzun uyarir (ritim kirar)", delay.windup > next.windup + 0.2f && delay.Has(AttackTag.AntiParry));
        Check("dal adimlari normal Parry'ye dayanir, Perfect keser", lunge.chainSurvivesParry && !lunge.chainSurvivesPerfect && delay.chainSurvivesParry);
        List<string> issues = new List<string>();
        List<EnemyMoveLibrary.BossMoveSpec> all = new List<EnemyMoveLibrary.BossMoveSpec>();
        for (int i = 0; i < EnemyMoveLibrary.BossMoveTypeCount; i++) { EnemyMoveLibrary.BossMoveSpec sp = B2Spec((BossMoveType)i); sp.windup = 0.24f; all.Add(sp); }
        foreach (AttackDefinition m in EnemyMoveLibrary.BossMoves(all, EnemyMoveLibrary.BossTuning.Default, true, true))
            issues.AddRange(AttackDefinition.ValidateRepertoire(m, 0.22f, 0.35f));
        Check("butun boss hamleleri (hizli profil dahil) repertuvar kurallarindan gecer: uzun atilma okunur, erisim gercek", issues.Count == 0, string.Join("; ", issues));
    }

    private static BossStepContext V3Ctx(BossStepOutcome o, float dist = 1.5f, float mom = 0f, int done = 1, int max = 4)
    {
        return new BossStepContext { outcome = o, distance = dist, momentum = mom, stepsDone = done, maxSteps = max };
    }

    private static void V3BossBranching()
    {
        BossRules r = new BossRules();
        BossChainBranch[] t = BossChainRules.DefaultTable();
        Eq("isabet: zincir olagan devam", BossChainRules.Next, BossChainRules.NextToken(t, V3Ctx(BossStepOutcome.Hit), r));
        Eq("Gard'a sinen oyuncuya agir bitiris", BossChainRules.Heavy, BossChainRules.NextToken(t, V3Ctx(BossStepOutcome.Guarded), r));
        Eq("ritmiyle Parry'leyene ritmi kiran gecikmeli adim", BossChainRules.Delay, BossChainRules.NextToken(t, V3Ctx(BossStepOutcome.Parried), r));
        Eq("Dash ile uzaklasana atilma", BossChainRules.Lunge, BossChainRules.NextToken(t, V3Ctx(BossStepOutcome.Dodged, 4f), r));
        Eq("yakinda kacinan oyuncuya olagan devam", BossChainRules.Next, BossChainRules.NextToken(t, V3Ctx(BossStepOutcome.Dodged, 1.5f), r));
        Eq("uzakta iska: atilma", BossChainRules.Lunge, BossChainRules.NextToken(t, V3Ctx(BossStepOutcome.Whiffed, 4f), r));
        Eq("Clash'i kazanan boss agir baskiyla surer", BossChainRules.Heavy, BossChainRules.NextToken(t, V3Ctx(BossStepOutcome.ClashWon), r));
        Eq("Clash'i kaybeden boss cekilir", BossChainRules.End, BossChainRules.NextToken(t, V3Ctx(BossStepOutcome.ClashLost), r));
        Eq("Perfect'e dayanan zincir kisa biter", BossChainRules.Last, BossChainRules.NextToken(t, V3Ctx(BossStepOutcome.PerfectParried), r));
        Eq("momentumda geride kalan kisa biter", BossChainRules.Last, BossChainRules.NextToken(t, V3Ctx(BossStepOutcome.Hit, 1.5f, -1.5f), r));
        Eq("son yasal konumda devam bitirise doner", "finisher", BossChainRules.NextToken(t, V3Ctx(BossStepOutcome.Hit, 1.5f, 0f, 3, 4), r));
        Eq("son konumda atilma da bitirise doner", "finisher", BossChainRules.NextToken(t, V3Ctx(BossStepOutcome.Dodged, 4f, 0f, 3, 4), r));
        Eq("en cok adima ulasildi: biter", BossChainRules.End, BossChainRules.NextToken(t, V3Ctx(BossStepOutcome.Hit, 1.5f, 0f, 4, 4), r));
        BossStepContext fin = V3Ctx(BossStepOutcome.Hit); fin.finisherPlayed = true;
        Eq("bitiristen sonra zincir biter", BossChainRules.End, BossChainRules.NextToken(t, fin, r));
        Eq("bos tablo kod varsayilani", BossChainRules.Heavy, BossChainRules.NextToken(new BossChainBranch[0], V3Ctx(BossStepOutcome.Guarded), r));
        BossChainBranch[] custom = { BossChainBranch.Of(BossBranchWhen.Hit, BossChainRules.End), BossChainBranch.Of(BossBranchWhen.Always, BossChainRules.Lunge) };
        Eq("profil tablosu: isabette biter", BossChainRules.End, BossChainRules.NextToken(custom, V3Ctx(BossStepOutcome.Hit), r));
        Eq("profil tablosu: digerinde atilma", BossChainRules.Lunge, BossChainRules.NextToken(custom, V3Ctx(BossStepOutcome.Guarded), r));
        BossChainBranch[] both = { BossChainBranch.Of(BossBranchWhen.Defended, BossChainRules.Heavy, BossBranchWhen.Near) };
        Eq("iki kosul: savunuldu ve yakin", BossChainRules.Heavy, BossChainRules.NextToken(both, V3Ctx(BossStepOutcome.Parried, 1f), r));
        Eq("iki kosul: savunuldu ama uzak -> olagan", BossChainRules.Next, BossChainRules.NextToken(both, V3Ctx(BossStepOutcome.Parried, 3f), r));
        BossStepContext locked = V3Ctx(BossStepOutcome.Hit); locked.playerLocked = true;
        Check("gorunur kilit kosulu", BossChainRules.Matches(BossBranchWhen.PlayerLocked, locked, r) && !BossChainRules.Matches(BossBranchWhen.PlayerLocked, V3Ctx(BossStepOutcome.Hit), r));
        Check("momentum onde kosulu", BossChainRules.Matches(BossBranchWhen.MomentumAhead, V3Ctx(BossStepOutcome.Hit, 1f, 1f), r));

        Eq("kombo devam", "combo_2", BossChainRules.StepId("combo", BossChainRules.Next, true, ""));
        Eq("kombo agir son", "combo_last#2", BossChainRules.StepId("combo", BossChainRules.Heavy, false, "#2"));
        Eq("zincir agir", "chain_last_heavy", BossChainRules.StepId("chain", BossChainRules.Heavy, false, ""));
        Eq("hafif zincir bitirisi", "chain_last", BossChainRules.StepId("chain", "finisher", false, ""));
        Eq("agir zincir bitirisi", "chain_last_heavy", BossChainRules.StepId("chain", "finisher", true, ""));
        Eq("zincir atilma", "chain_lunge", BossChainRules.StepId("chain", BossChainRules.Lunge, false, ""));
        Check("End adim degil", BossChainRules.StepId("chain", BossChainRules.End, false, "") == null);
        Check("bitiris jetonlari", BossChainRules.IsFinisher(BossChainRules.Last) && BossChainRules.IsFinisher(BossChainRules.Heavy)
            && BossChainRules.IsFinisher("finisher") && !BossChainRules.IsFinisher(BossChainRules.Next));
        Eq("kombo ailesi", "combo", EnemyMoveLibrary.BossChainFamily(BossMoveType.MeleeCombo));
        Check("dallanmayan tur ailesiz", EnemyMoveLibrary.BossChainFamily(BossMoveType.GroundSlam) == null);
        // Her dal adimi gercek bir hamleye karsilik gelir.
        List<AttackDefinition> chain = V3BossMoves(BossMoveType.ChainStrike);
        bool allExist = true;
        foreach (string tok in new[] { BossChainRules.Next, BossChainRules.Last, BossChainRules.Heavy, BossChainRules.Lunge, BossChainRules.Delay, "finisher" })
            if (B2Find(chain, BossChainRules.StepId("chain", tok, true, "")) == null) allExist = false;
        List<AttackDefinition> combo = V3BossMoves(BossMoveType.MeleeCombo);
        foreach (string tok in new[] { BossChainRules.Next, BossChainRules.Last, BossChainRules.Heavy, BossChainRules.Lunge, BossChainRules.Delay, "finisher" })
            if (B2Find(combo, BossChainRules.StepId("combo", tok, true, "")) == null) allExist = false;
        Check("her jetonun hamlesi var (kombo ve zincir)", allExist);

        // Defter sonucu -> adim sonucu.
        Eq("isabet", BossStepOutcome.Hit, BossStepOutcomes.From(true, ThreatOutcome.Hit, 0f));
        Eq("Gard", BossStepOutcome.Guarded, BossStepOutcomes.From(true, ThreatOutcome.Guarded, 0f));
        Eq("Kanli Kabul Parry sayilir", BossStepOutcome.Parried, BossStepOutcomes.From(true, ThreatOutcome.BloodAccepted, 0f));
        Eq("son anda kacinma Dash", BossStepOutcome.Dodged, BossStepOutcomes.From(true, ThreatOutcome.LastMomentDodged, 0f));
        Eq("Clash + boss lehine momentum: boss kazandi", BossStepOutcome.ClashWon, BossStepOutcomes.From(true, ThreatOutcome.Clashed, 1f));
        Eq("Clash + momentum dustu: boss kaybetti", BossStepOutcome.ClashLost, BossStepOutcomes.From(true, ThreatOutcome.Clashed, -1f));
        Eq("kayit yok: iska", BossStepOutcome.Whiffed, BossStepOutcomes.From(false, ThreatOutcome.Hit, 0f));
        Eq("hala acik / suresi doldu: iska", BossStepOutcome.Whiffed, BossStepOutcomes.From(true, ThreatOutcome.Expired, 0f));
        Check("savunma sayilan sonuclar", BossStepOutcomes.Defended(BossStepOutcome.Guarded) && BossStepOutcomes.Defended(BossStepOutcome.Dodged)
            && !BossStepOutcomes.Defended(BossStepOutcome.Hit) && !BossStepOutcomes.Defended(BossStepOutcome.Whiffed));
    }

    private static void V3BossBranchFairness()
    {
        List<AttackDefinition> chain = V3BossMoves(BossMoveType.ChainStrike, false, 0.3f, 4);
        AttackDefinition next = B2Find(chain, "chain_next");
        AttackDefinition heavy = B2Find(chain, "chain_last_heavy");
        AttackDefinition last = B2Find(chain, "chain_last");
        AttackDefinition lunge = B2Find(chain, "chain_lunge");
        AttackDefinition delay = B2Find(chain, "chain_delay");
        float fw(AttackDefinition m) => AttackDefinition.FairWindupSeconds(m, 0.22f, 0.35f);
        Check("savusturulamaz agir dal olagan adimdan zor: yeniden sorulur", BossChainRules.WorseThan(heavy, fw(heavy), next, fw(next)));
        Check("gecikmeli dal daha yavas: ek soru yok", !BossChainRules.WorseThan(delay, fw(delay), next, fw(next)));
        Check("atilma dali daha yavas ve savusturulur: ek soru yok", !BossChainRules.WorseThan(lunge, fw(lunge), next, fw(next)));
        Check("kisa bitiris (kesilir) olagandan zor degil", !BossChainRules.WorseThan(last, fw(last), next, fw(next)));
        AttackDefinition quick = next.Clone(); quick.windup = 0.1f;
        Check("daha kisa uyari zordur", BossChainRules.WorseThan(quick, 0.1f, next, fw(next)));
        Check("cizelgede adim yokken saldiri sorulur", BossChainRules.WorseThan(next, fw(next), null, 0f));

        // Cizelge: Parry'ye dayanan boss adimi zinciri kesmez (StrikeSchedule kalan darbeleri modeller).
        List<StrikeStep> steps = new List<StrikeStep>();
        steps.Add(new StrikeStep { move = B2Find(chain, "chain"), windup = fw(B2Find(chain, "chain")) });
        foreach (string id in EnemyMoveLibrary.BossSequence(BossMoveType.ChainStrike, 4, false, 3, ""))
            steps.Add(new StrikeStep { move = B2Find(chain, id), windup = fw(B2Find(chain, id)) });
        List<Strike> into = new List<Strike>();
        StrikeSchedule.Project(steps, 0f, 7, 1, into);
        Check("cizelge: akiskan boss adimlari Parry'ye dayanir", into.Count == 4 && into[0].survivesParry && into[1].survivesParry);
        DefenseProfile p = DefenseProfile.Parry(new ActionRules(), 0.22f, 0.65f, 0.18f, 0.05f, 0.5f);
        Check("V3 boss zinciri (0.3 sn x 4) hatasiz oyuncuyla savunulur", new DefenseSolver().Solve(into, p));
    }

    private static void V3BossFatigue()
    {
        BossRules r = new BossRules();
        ControlFatigue f = new ControlFatigue();
        NearEq("ilk kontrol tam sure", 0.8f, f.Apply(0.8f, 10f, r));
        float second = f.Apply(0.8f, 10.2f, r);
        Check("ard arda ikinci kontrol kisalir", second < 0.8f - 1e-3f, second.ToString("0.000"));
        for (int i = 0; i < 6; i++) f.Apply(0.8f, 10.3f + i * 0.1f, r);
        NearEq("taban oran (bagisiklik degil)", 0.8f * r.fatigueFloor, f.Apply(0.8f, 11f, r), 1e-3f);
        Check("yigin zamanla soner", f.Factor(40f, r) > 0.999f);
        f.Clear();
        NearEq("temizlenince tam sure", 1f, f.Factor(11f, r));
        NearEq("sifir sure sifir", 0f, f.Apply(0f, 12f, r));
    }

    private static void V3DoubleBreak()
    {
        Check("gard kirikken denge kirilirsa cifte", DoubleBreak.Detect(false, true, true, false));
        Check("denge kirikken gard kirilirsa cifte", DoubleBreak.Detect(true, false, false, true));
        Check("ayni darbede ikisi cifte", DoubleBreak.Detect(true, true, false, false));
        Check("yalniz gard cifte degil", !DoubleBreak.Detect(true, false, false, false));
        Check("yalniz denge cifte degil", !DoubleBreak.Detect(false, true, false, false));
        Check("kirilma yokken cifte yok", !DoubleBreak.Detect(false, false, true, true));
        DoubleBreakTuning t = new DoubleBreakTuning();
        Check("boss acikligi normalden kisa degil", DoubleBreak.ByClass(t.openingByClass, 3, 0f) >= DoubleBreak.ByClass(t.openingByClass, 0, 0f));
        Check("boss tekrar araligi en uzun (tekrar kontrol siniri)", DoubleBreak.ByClass(t.gapByClass, 3, 0f) >= DoubleBreak.ByClass(t.gapByClass, 1, 0f)
            && DoubleBreak.ByClass(t.gapByClass, 3, 0f) > 0f);
        NearEq("sinif disi indeks sona sabitlenir", DoubleBreak.ByClass(t.openingByClass, 3, 0f), DoubleBreak.ByClass(t.openingByClass, 9, 0f));
        NearEq("bos dizi yedek", 1.5f, DoubleBreak.ByClass(null, 2, 1.5f));
        Check("aciklik hasar carpani ek firsat (1 ustu)", t.openingDamageTakenMultiplier > 1f);
        BreakLimiter gap = new BreakLimiter(DoubleBreak.ByClass(t.gapByClass, 3, 0f));
        Check("ilk cifte kirilma serbest", gap.CanBreak(0f));
        gap.NoteBreakStarted(); gap.NoteBreakEnded(2.4f);
        Check("aralik dolmadan ikinci cifte aciklik yok", !gap.CanBreak(10f));
        Check("aralik dolunca serbest", gap.CanBreak(14.5f));

        // Olgu: darbe hissi iki kirilmayi birlikte okur; birincil odul uretmez (ikincil olgu).
        ImpactInput ii = default;
        Check("cifte kirilma darbe girdisi", ImpactFacts.Relevant(CombatFactKind.DoubleBreak) && ImpactFacts.Merge(ref ii, CombatFactKind.DoubleBreak)
            && ii.guardBreak && ii.balanceBreak);
        CombatFact parent = new CombatFactBus().Primary(CombatFactKind.BalanceBroken, 5, 1f);
        CombatFact child = CombatFactBus.Child(parent, CombatFactKind.DoubleBreak);
        Check("cifte kirilma olgusu ikincil (birincil odul yok)", !child.IsPrimary && !CombatFact.CountsAsBudgetProgress(child));
        Check("cifte kirilma savunma/hata bandinda degil", !CombatFact.IsDefenseSuccess(CombatFactKind.DoubleBreak) && !CombatFact.IsMistake(CombatFactKind.DoubleBreak));
        Eq("rapor etiketi", "Çifte kırılma", RunReportBuilder.LabelFor(CombatFactKind.DoubleBreak));
    }

    private static void V3BossPhases()
    {
        List<BossPhaseSpec> legacy = BossPhaseRules.Legacy(0.5f, 0.8f, false, 3);
        Eq("eski profil iki faz", 2, legacy.Count);
        BossPhaseSpec p2 = legacy[1];
        Check("2. faz can esiginde", BossPhaseRules.ShouldEnter(p2, new BossPhaseSignals { health01 = 0.5f }) && BossPhaseRules.HealthTriggered(p2, new BossPhaseSignals { health01 = 0.49f }));
        Check("2. faz can esigi ustunde girmez", !BossPhaseRules.ShouldEnter(p2, new BossPhaseSignals { health01 = 0.7f, guardBreaks = 2 }));
        Check("V3: can esigi tek tetik degil (3 gard kirilmasi)", BossPhaseRules.ShouldEnter(p2, new BossPhaseSignals { health01 = 0.9f, guardBreaks = 3 }));
        Check("gard tetigi can esigi sayilmaz (can sabitlenmez)", !BossPhaseRules.HealthTriggered(p2, new BossPhaseSignals { health01 = 0.9f, guardBreaks = 3 }));
        NearEq("2. faz bekleme carpani profilden", 0.8f, p2.cooldownMultiplier);
        Check("legacy guardBreaks 0: yalniz can", !BossPhaseRules.ShouldEnter(BossPhaseRules.Legacy(0.5f, 0.8f, false, 0)[1], new BossPhaseSignals { health01 = 0.9f, guardBreaks = 9 }));
        BossPhaseSpec dbl = new BossPhaseSpec { trigger = BossPhaseTrigger.DoubleBreaks, value = 1 };
        Check("cifte kirilma tetigi", BossPhaseRules.ShouldEnter(dbl, new BossPhaseSignals { health01 = 1f, doubleBreaks = 1 }) && !BossPhaseRules.ShouldEnter(dbl, new BossPhaseSignals { health01 = 1f }));
        BossPhaseSpec sum = new BossPhaseSpec { trigger = BossPhaseTrigger.SummonsDefeated, value = 2 };
        Check("destekci tetigi", BossPhaseRules.ShouldEnter(sum, new BossPhaseSignals { health01 = 1f, summonsDefeated = 2 }) && !BossPhaseRules.ShouldEnter(sum, new BossPhaseSignals { health01 = 1f, summonsDefeated = 1 }));
        BossPhaseSpec time = new BossPhaseSpec { trigger = BossPhaseTrigger.Elapsed, value = 40 };
        Check("sure tetigi", BossPhaseRules.ShouldEnter(time, new BossPhaseSignals { health01 = 1f, phaseElapsed = 41f }));
        BossPhaseSpec read = new BossPhaseSpec { trigger = BossPhaseTrigger.PlayerReadable, value = 0.8f };
        Check("tekduze oyuncu tetigi (gozlenen okunabilirlik)", BossPhaseRules.ShouldEnter(read, new BossPhaseSignals { health01 = 1f, readability = 0.85f })
            && !BossPhaseRules.ShouldEnter(read, new BossPhaseSignals { health01 = 1f, readability = 0.5f }));
        Check("deger 0 tetik calismaz", !BossPhaseRules.ShouldEnter(new BossPhaseSpec { trigger = BossPhaseTrigger.GuardBreaks }, new BossPhaseSignals { health01 = 1f, guardBreaks = 5 }));
        Check("ilk faz (HealthOnly, esik 0) hicbir zaman tetiklenmez", !BossPhaseRules.ShouldEnter(legacy[0], new BossPhaseSignals { health01 = 0f, guardBreaks = 99 }));
    }

    private static void V3BossSummons()
    {
        Eq("bos odada istenen kadar", 2, BossSummonRules.Allowed(2, 0, 4, 1, 6));
        Eq("boss basina sinir", 1, BossSummonRules.Allowed(2, 3, 4, 1, 6));
        Eq("oda kapasitesi sinirlar", 1, BossSummonRules.Allowed(2, 0, 4, 5, 6));
        Eq("oda dolu: cagirma yok", 0, BossSummonRules.Allowed(2, 0, 4, 6, 6));
        Eq("boss siniri dolu: cagirma yok", 0, BossSummonRules.Allowed(2, 4, 4, 1, 6));
        Check("oda kapasitesi kurali pozitif", new BossRules().summonRoomCap > 1);
    }

    private static void V3BossAssets()
    {
        string folder = B2FindBossFolder();
        Check("boss klasoru", folder != null);
        if (folder == null) return;
        Dictionary<string, BossIdentity> expect = new Dictionary<string, BossIdentity>
        {
            { "Boss_BuyukSeytan", BossIdentity.Physical }, { "Boss_Yanki", BossIdentity.Physical }, { "Boss_DemonKing", BossIdentity.Disciplined },
            { "Boss_Heroine", BossIdentity.Disciplined }, { "Boss_GolgeInsan", BossIdentity.Technical }, { "Boss_GolgeIblis", BossIdentity.Feral }
        };
        foreach (string f in Directory.GetFiles(folder, "*.asset"))
        {
            string name = Path.GetFileNameWithoutExtension(f);
            string[] lines = File.ReadAllLines(f);
            bool mirror = Array.Exists(lines, l => l.Trim() == "isMirror: 1");
            int form = Array.Exists(lines, l => l.Trim() == "mirrorForm: 1") ? 1 : (Array.Exists(lines, l => l.Trim() == "mirrorForm: 2") ? 2 : 0);
            bool guardStance = false, blood = false;
            foreach (string phase in new[] { "phase1Moves", "phase2Moves" })
            {
                List<EnemyMoveLibrary.BossMoveSpec> specs = B2ParsePhase(lines, phase);
                if (specs.Count == 0) continue;
                foreach (EnemyMoveLibrary.BossMoveSpec s in specs)
                {
                    if (s.weight <= 0f) continue;
                    if (s.type == BossMoveType.GuardStance) guardStance = true;
                    if (s.type == BossMoveType.BloodStance) blood = true;
                }
                List<AttackDefinition> moves = EnemyMoveLibrary.BossMoves(specs, EnemyMoveLibrary.BossTuning.Default, mirror && form == 1, true);
                B2ValidateList(name + " " + phase + " V3", moves);
                bool punishOk = B2Find(moves, "boss_riposte") != null;
                Check(name + " " + phase + ": V3 karsilik hamlesi", punishOk);
                // Dallanan aileler: her jetonun hamlesi var.
                bool branchOk = true;
                Dictionary<BossMoveType, int> seen = new Dictionary<BossMoveType, int>();
                foreach (EnemyMoveLibrary.BossMoveSpec s in specs)
                {
                    if (s.weight <= 0f) continue;
                    int n; seen.TryGetValue(s.type, out n); seen[s.type] = n + 1;
                    string fam = EnemyMoveLibrary.BossChainFamily(s.type);
                    if (fam == null) continue;
                    string sfx = n == 0 ? "" : "#" + (n + 1);
                    foreach (string tok in new[] { BossChainRules.Next, BossChainRules.Last, BossChainRules.Heavy, BossChainRules.Lunge, BossChainRules.Delay, "finisher" })
                        if (B2Find(moves, BossChainRules.StepId(fam, tok, s.heavy, sfx)) == null) branchOk = false;
                }
                Check(name + " " + phase + ": dal adimlari var", branchOk);
            }
            BossIdentity id = BossIdentityRules.Derive(BossIdentity.Auto, guardStance, blood, mirror, form);
            BossIdentity want;
            if (expect.TryGetValue(name, out want)) Eq(name + " kimligi", want, id);
        }
    }
}
