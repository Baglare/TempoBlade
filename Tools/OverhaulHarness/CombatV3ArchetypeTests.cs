using System;
using System.Collections.Generic;

// Combat V3 P6 "Arketip repertuvari, Assassin, elitler": tasarim 6.1 tablosundaki hamleler veri olarak (Melee, Duelist,
// Warden, Assassin, Berserker + elitler), repertuvar kurallari (okunur hazirlik, uzun erisim yalniz uyarili atilmada,
// Perfect asla zayif degil, Berserker agir zinciri normal Parry'de surer, cezalandirma yalniz gorunur kilitte), atilma
// oncusu (once govde, sonra bicak), durus savunmasi, Assassin gizlilik katmanlari (regresyon), Berserker momentum ofkesi
// ve profilsiz elit dogusun arketip varsayilani. Menzilliler ve destekler mevcut hamleleriyle ayni kurallardan gecer.
public static partial class Program
{
    static void CombatV3ArchetypeGroups()
    {
        Group("V3-A1 Repertuvar tasarim 6.1 tablosu", V3ARepertoire);
        Group("V3-A2 Repertuvar kurallari (butun arketipler + elitler)", V3ARules);
        Group("V3-A3 Atilma oncusu: once govde, sonra bicak", V3ALeadLunge);
        Group("V3-A4 Acikca isaretli savunma durusu", V3AStance);
        Group("V3-A5 Assassin gizlilik katmanlari (regresyon)", V3AStealth);
        Group("V3-A6 Berserker momentum ofkesi", V3ARage);
        Group("V3-A7 Elit kimligi ve varsayilan", V3AElite);
    }

    private static bool HasMove(List<AttackDefinition> l, string id) { return l.Exists(m => m.id == id); }
    private static AttackDefinition Mv(List<AttackDefinition> l, string id) { return l.Find(m => m.id == id); }

    private static List<AttackDefinition> EliteList(EnemyArchetype a)
    {
        List<AttackDefinition> l = EnemyMoveLibrary.For(a);
        EnemyMoveLibrary.ApplyElite(a, l);
        return l;
    }

    // ───────────────────────── V3-A1 ─────────────────────────
    private static void V3ARepertoire()
    {
        List<AttackDefinition> melee = EnemyMoveLibrary.Melee();
        foreach (string id in new[] { "slash", "slash_back", "vertical_slash", "lunge", "basic_guard", "backstep", "slow_punish" })
            Check("Melee: " + id, HasMove(melee, id));
        Check("Melee yatay + geri kesik ikili kombo", Mv(melee, "slash").followUpId == "slash_back");
        Check("Melee basit blok durusu saldiri degil, blok", !Mv(melee, "basic_guard").IsAttack
            && Mv(melee, "basic_guard").stanceDefense == (int)EnemyDefenseKind.Block);
        Check("Melee geri adim geriye atilma", !Mv(melee, "backstep").IsAttack && Mv(melee, "backstep").lungeAngleDegrees == 180f
            && Mv(melee, "backstep").lungeDistance > 1f);
        Check("Melee dikey kesik parry'lenir", Mv(melee, "vertical_slash").parryable && Mv(melee, "vertical_slash").IsAttack);

        List<AttackDefinition> duelist = EnemyMoveLibrary.Duelist();
        foreach (string id in new[] { "h_slash", "thrust", "double", "double2", "double3", "delayed", "feint", "feint_cut", "counter", "guard", "riposte" })
            Check("Duelist: " + id, HasMove(duelist, id));
        Check("Duelist uclu zincir", Mv(duelist, "double").followUpId == "double2" && Mv(duelist, "double2").followUpId == "double3");
        Check("uclu zincirin ilk iki adimi normal Parry'de surer, son adim keser",
            Mv(duelist, "double").chainSurvivesParry && Mv(duelist, "double2").chainSurvivesParry && !Mv(duelist, "double3").chainSurvivesParry);
        Check("zincir adimi okunur (double2 0.26 -> 0.32)", Mv(duelist, "double2").windup >= 0.32f - 1e-4f);
        Check("sahte hamle devami okunur (feint_cut >= 0.32)", Mv(duelist, "feint_cut").windup >= 0.32f - 1e-4f);

        List<AttackDefinition> warden = EnemyMoveLibrary.Warden();
        foreach (string id in new[] { "shove", "heavy_slash", "sweep", "shield_charge", "shield_wall", "shield_bash", "punish" })
            Check("Warden: " + id, HasMove(warden, id));
        AttackDefinition charge = Mv(warden, "shield_charge");
        Check("kalkan hucumu uyarili uzun atilma, parry'lenmez, gardlanmaz, Kanli Kabul edilmez",
            charge.lungeDistance >= 2f && !charge.parryable && !charge.Guardable(false) && !charge.BloodAcceptable(false) && charge.windup >= 0.6f);
        Check("Warden ezmesi yalniz gorunur kilitte (onden spami cezalandirir)", Mv(warden, "punish").Has(AttackTag.Punish));
        Check("Warden agir kesik agir ama parry'lenir", Mv(warden, "heavy_slash").weight == ThreatWeight.Heavy && Mv(warden, "heavy_slash").parryable);

        List<AttackDefinition> assassin = EnemyMoveLibrary.Assassin();
        foreach (string id in new[] { "stab", "flank_stab", "twin_slash_1", "twin_slash_2", "smoke_sidestep", "execution_cut" })
            Check("Assassin: " + id, HasMove(assassin, id));
        Check("Assassin atilmasi once govde sonra bicak", Mv(assassin, "stab").LeadSeconds > 0.05f && Mv(assassin, "flank_stab").LeadSeconds > 0.05f);
        Check("Assassin ikili saldiri zinciri", Mv(assassin, "twin_slash_1").followUpId == "twin_slash_2");

        List<AttackDefinition> bz = EnemyMoveLibrary.Berserker();
        foreach (string id in new[] { "chain1", "chain2", "chain3", "charge", "wide_sweep", "leap_slam", "armored_counter", "crushing_punish" })
            Check("Berserker: " + id, HasMove(bz, id));
        AttackDefinition leap = Mv(bz, "leap_slam");
        Check("sicrama alan darbesi: yalniz kacinilir", leap.weight == ThreatWeight.Area && !leap.parryable && !leap.clashable && leap.dodgeable
            && !leap.Guardable(false) && !leap.BloodAcceptable(false) && leap.threatCost == 3);
        Check("sicrama havada tasinir (atilma oncusu) ve iz surmez", leap.LeadSeconds > 0.2f && leap.trackSeconds == 0f);
        Check("Berserker agir zinciri: agir, parry'lenir, normal Parry'de surer",
            Mv(bz, "chain1").weight == ThreatWeight.Heavy && Mv(bz, "chain1").parryable && Mv(bz, "chain1").chainSurvivesParry
            && Mv(bz, "chain2").weight == ThreatWeight.Heavy && Mv(bz, "chain2").chainSurvivesParry);
        Check("zincir adimlari okunur (chain2 0.3 -> 0.5, chain3 0.45 -> 0.58)",
            Mv(bz, "chain2").windup >= 0.5f - 1e-4f && Mv(bz, "chain3").windup >= 0.58f - 1e-4f);
        Check("Vahsi butun hamleler zirhli", bz.TrueForAll(m => m.superArmor));
    }

    // ───────────────────────── V3-A2 ─────────────────────────
    private static void V3ARules()
    {
        EnemyArchetype[] core = { EnemyArchetype.Melee, EnemyArchetype.Duelist, EnemyArchetype.Warden, EnemyArchetype.Assassin, EnemyArchetype.Berserker };
        ActionRules r = new ActionRules();
        EnemyDefenseRules e = new EnemyDefenseRules();
        foreach (EnemyArchetype a in core)
            foreach (bool elite in new[] { false, true })
            {
                List<AttackDefinition> l = elite ? EliteList(a) : EnemyMoveLibrary.For(a);
                string tag = a + (elite ? " elit" : "");
                List<string> issues = new List<string>();
                HashSet<string> ids = new HashSet<string>();
                bool idsOk = true;
                foreach (AttackDefinition m in l)
                {
                    issues.AddRange(AttackDefinition.ValidateRepertoire(m, 0.22f, 0.35f));
                    if (!ids.Add(m.id)) idsOk = false;
                }
                Check(tag + " repertuvar kurallarina uyar", issues.Count == 0, string.Join("; ", issues));
                Check(tag + " kimlikler tekil", idsOk);
                bool chainOk = true;
                foreach (AttackDefinition m in l) if (!string.IsNullOrEmpty(m.followUpId) && !ids.Contains(m.followUpId)) chainOk = false;
                Check(tag + " zincir devamlari var", chainOk);

                // Perfect hicbir hamlede normalden zayif degil (elit profilleriyle).
                EnemyDefenseProfile prof = EnemyDefenseProfiles.For(e, a, elite);
                bool never = true;
                string bad = "";
                foreach (AttackDefinition m in l)
                {
                    if (!m.IsAttack) continue;
                    EnemyParryReactionPlan x = EnemyParryReactionRules.Plan(m, DefenseOutcomeClass.Normal, r, 0.45f, prof);
                    EnemyParryReactionPlan y = EnemyParryReactionRules.Plan(m, DefenseOutcomeClass.Perfect, r, 0.45f, prof);
                    bool ok = y.guardDamage >= x.guardDamage && (!x.interrupt || y.interrupt) && y.decisionDelay >= x.decisionDelay
                              && (!x.interrupt || y.stunSeconds >= x.stunSeconds);
                    if (!ok) { never = false; bad += m.id + " "; }
                }
                Check(tag + " Perfect asla normalden zayif degil", never, bad);

                // Uzun erisim yalniz uyarili atilmada: gercek erisime cekilmis menzil (ClampToReach).
                bool reachOk = true;
                string far = "";
                foreach (AttackDefinition m0 in l)
                {
                    AttackDefinition m = m0.Clone();
                    EnemyReachRules.ClampToReach(m, e);
                    if (!m.IsAttack || m.Has(AttackTag.FollowUp) || m.weight == ThreatWeight.Area || EnemyMoveLibrary.IsRangedMotion(m.motionIndex)) continue;
                    if (m.maxRange > m.reach + 1f && m.lungeDistance < 1f) { reachOk = false; far += m.id + " "; }
                }
                Check(tag + " uzun erisim yalniz atilmada (atilmasiz hamle erisimin otesinden baslamaz)", reachOk, far);

                // Cezalandirma hamlesi yalniz gorunur kilitte (ve butceyle).
                bool punishOk = true;
                foreach (AttackDefinition m in l)
                {
                    if (!m.Has(AttackTag.Punish)) continue;
                    BrainContext c = new BrainContext { distance = Math.Min(1.2f, m.maxRange), lineOfSight = true, intelligence = EnemyIntelligence.Master,
                        budgetAvailable = 99, pendingFollowUpId = null };
                    if (UtilityBrain.IsValid(m, c, null)) punishOk = false;
                    c.playerPunishLocked = true;
                    if (!UtilityBrain.IsValid(m, c, null)) punishOk = false;
                }
                Check(tag + " cezalandirma yalniz oyuncu gorunur kilitteyken", punishOk);
            }

        // Menzilliler ve destekler mevcut hamleleriyle V3 kurallarina uyar (Validate + Perfect alt siniri).
        foreach (EnemyArchetype a in new[] { EnemyArchetype.Caster, EnemyArchetype.Trapper, EnemyArchetype.Resonator, EnemyArchetype.Colossus,
                     EnemyArchetype.Dasher, EnemyArchetype.Deadeye, EnemyArchetype.Kamikaze, EnemyArchetype.WardenLinker })
        {
            List<string> issues = new List<string>();
            foreach (AttackDefinition m in EnemyMoveLibrary.For(a)) issues.AddRange(AttackDefinition.Validate(m, 0.22f, 0.35f));
            Check(a + " mevcut hamleleri V3 kurallarina uyar", issues.Count == 0, string.Join("; ", issues));
        }

        // Validate yeni kurallari yakalar.
        Check("uzun atilma kisa hazirlikla yakalanir", AttackDefinition.ValidateRepertoire(new AttackDefinition
        { id = "x", windup = 0.24f, lungeDistance = 2.5f, threatCost = 1 }, 0.22f, 0.35f).Count > 0);
        Check("atilmasiz uzun erisim yakalanir", AttackDefinition.ValidateRepertoire(new AttackDefinition
        { id = "y", windup = 0.5f, reach = 3.4f, threatCost = 1 }, 0.22f, 0.35f).Count > 0);
        Check("atilmasiz onculuk yakalanir", AttackDefinition.Validate(new AttackDefinition
        { id = "z", windup = 0.5f, lungeLeadSeconds = 0.1f, threatCost = 1 }, 0.22f, 0.35f).Count > 0);
        Check("gardsiz durus savunmasi yakalanir", AttackDefinition.Validate(new AttackDefinition
        { id = "w", tags = AttackTag.NonAttack, threatCost = 0, windup = 0.1f, stanceDefense = (int)EnemyDefenseKind.Block }, 0.22f, 0.35f).Count > 0);
        Check("saldirida acili atilma yakalanir", AttackDefinition.Validate(new AttackDefinition
        { id = "v", windup = 0.5f, lungeAngleDegrees = 180f, threatCost = 1 }, 0.22f, 0.35f).Count > 0);
        Check("saldiri olmayan ofke hamlesi yakalanir", AttackDefinition.Validate(new AttackDefinition
        { id = "u", tags = AttackTag.NonAttack, threatCost = 0, windup = 0.1f, requiresRage = true }, 0.22f, 0.35f).Count > 0);

        // Tehdit bayraklari hamle verisinden.
        ThreatInfo t = Mv(EnemyMoveLibrary.Warden(), "shield_charge").ToThreat(1, ThreatQuality.Normal);
        Check("hucum tehdidi gardlanmaz ve Kanli Kabul edilmez", !t.guardable && !t.bloodAcceptable);
        ThreatInfo s = Mv(EnemyMoveLibrary.Melee(), "slash").ToThreat(1, ThreatQuality.Normal);
        Check("siradan kesik gardlanir ve kabul edilir", s.guardable && s.bloodAcceptable);
    }

    // ───────────────────────── V3-A3 ─────────────────────────
    private static void V3ALeadLunge()
    {
        AttackDefinition stab = Mv(EnemyMoveLibrary.Assassin(), "stab");
        NearEq("taahhut evresi = onculuk + etkin", stab.lungeLeadSeconds + stab.active, stab.CommitSeconds);
        NearEq("toplam sure onculugu icerir", stab.windup + stab.lungeLeadSeconds + stab.active + stab.recovery, stab.Total);
        AttackDefinition plain = Mv(EnemyMoveLibrary.Melee(), "slash");
        NearEq("onculuksuz hamlede taahhut = etkin", plain.active, plain.CommitSeconds);

        // Durum makinesi: taahhut onculuk + etkin surer.
        EnemyStateMachine sm = new EnemyStateMachine();
        Check("hamle basladi", sm.Begin(stab, stab.windup, 0f));
        BrainTransition tr;
        sm.Tick(stab.windup, out tr);
        Check("taahhutte", sm.State == EnemyBrainState.Commit);
        sm.Tick(stab.windup + stab.lungeLeadSeconds + 0.01f, out tr);
        Check("bicak savrulurken hala taahhutte (atilma bitti)", sm.State == EnemyBrainState.Commit);
        sm.Tick(stab.windup + stab.CommitSeconds + 0.001f, out tr);
        Check("onculuk + etkin bitince toparlanma", sm.State == EnemyBrainState.Recover);

        // Atilma mesafesi: taahhut aninda bir kez, govde hedefin icine gecmez.
        NearEq("uzaktaki hedefe tam atilma", 2.2f, LeadLungeRules.Distance(2.2f, 4f, 1.4f, 0.55f));
        NearEq("yakin hedefte erisimin bir kismi kalana dek", 2.5f - 1.4f * 0.55f, LeadLungeRules.Distance(2.2f, 2.5f, 1.4f, 0.55f));
        NearEq("dipteki hedefte yerinde vurur", 0f, LeadLungeRules.Distance(2.2f, 0.5f, 1.4f, 0.55f));
        Check("halkadan (2.3-3.2) atilan govde bicak erisimine girer",
            3.2f - LeadLungeRules.Distance(2.2f, 3.2f, 1.4f, 0.55f) <= 1.4f && 2.3f - LeadLungeRules.Distance(2.2f, 2.3f, 1.4f, 0.55f) <= 1.4f);

        // Cizelge darbeyi onculuk sonrasina yazar (gercek temas ani).
        List<StrikeStep> steps = new List<StrikeStep> { new StrikeStep { move = stab, windup = stab.windup } };
        List<Strike> into = new List<Strike>();
        StrikeSchedule.Project(steps, 0f, 1, 1, into);
        Check("cizelgede tek darbe", into.Count == 1);
        NearEq("darbe ani = hazirlik + onculuk", stab.windup + stab.lungeLeadSeconds, into.Count > 0 ? into[0].time : -1f);
    }

    // ───────────────────────── V3-A4 ─────────────────────────
    private static void V3AStance()
    {
        EnemyDefenseRules e = new EnemyDefenseRules();
        AttackDefinition guard = Mv(EnemyMoveLibrary.Melee(), "basic_guard");
        Eq("durus etkin evresinde on yaydan hafif vurus bloklanir", EnemyDefenseKind.Block,
            EnemyStanceRules.Resolve(guard, EnemyBrainState.Commit, true, false, false, false, true, true, 0f, e.melee));
        Eq("durusun hazirligi henuz bloklamaz (gorunur uyari)", EnemyDefenseKind.None,
            EnemyStanceRules.Resolve(guard, EnemyBrainState.Prepare, true, false, false, false, true, true, 0f, e.melee));
        Eq("agir darbe durusu deler", EnemyDefenseKind.None,
            EnemyStanceRules.Resolve(guard, EnemyBrainState.Commit, true, true, false, false, true, true, 0f, e.melee));
        Eq("arkadan/yandan gelen vurus bloklanmaz", EnemyDefenseKind.None,
            EnemyStanceRules.Resolve(guard, EnemyBrainState.Commit, false, false, false, false, true, true, 0f, e.melee));
        Eq("gardi kirik dusman bloklayamaz", EnemyDefenseKind.None,
            EnemyStanceRules.Resolve(guard, EnemyBrainState.Commit, true, false, false, false, false, true, 0f, e.melee));
        Eq("infaz ve ikincil hasar durusa takilmaz", EnemyDefenseKind.None,
            EnemyStanceRules.Resolve(guard, EnemyBrainState.Commit, true, false, true, false, true, true, 0f, e.melee));

        AttackDefinition ps = Mv(EliteList(EnemyArchetype.Duelist), "parry_stance");
        Eq("Parry durusu Parry'ler", EnemyDefenseKind.Parry,
            EnemyStanceRules.Resolve(ps, EnemyBrainState.Commit, true, false, false, false, false, true, 0.2f, e.duelistElite));
        Eq("okuma Perfect esigini gecince Perfect", EnemyDefenseKind.PerfectParry,
            EnemyStanceRules.Resolve(ps, EnemyBrainState.Commit, true, false, false, false, false, true, 0.9f, e.duelistElite));
        Eq("kirik gardla Parry yok", EnemyDefenseKind.None,
            EnemyStanceRules.Resolve(ps, EnemyBrainState.Commit, true, false, false, false, false, false, 0.9f, e.duelistElite));
        Eq("saldiri hamlesi durus degildir", EnemyDefenseKind.None,
            EnemyStanceRules.Resolve(Mv(EnemyMoveLibrary.Melee(), "slash"), EnemyBrainState.Commit, true, false, false, false, true, true, 1f, e.melee));

        // Durus saldiri degil, butce tuketmez, savunma acikca isaretli; baski puanini arttirir.
        Check("durus saldiri degil ve maliyet 0", !guard.IsAttack && guard.threatCost == 0 && guard.guardDuringWindup);
        BrainContext lo = Ctx(1.5f, EnemyIntelligence.Instinct, 4);
        BrainContext hi = lo; hi.attackPressure = 1f;
        Check("yuksek baski blok durusunu one cikarir", UtilityBrain.Score(guard, hi) > UtilityBrain.Score(guard, lo) * 2f);
        Check("baskisiz Melee cogunlukla saldirir (durus bandin altinda)",
            Count(Histogram(EnemyMoveLibrary.Melee(), Ctx(1.5f, EnemyIntelligence.Instinct, 4)), "basic_guard") < 150);
    }

    // ───────────────────────── V3-A5 ─────────────────────────
    private static StealthInput SIn(EnemyBrainState s, float progress = 0f, bool attack = true, float now = 10f, float exposedUntil = -1f,
        int enemies = 6, bool onlyAssassins = false)
    {
        return new StealthInput
        {
            state = s, prepareProgress01 = progress, attackMove = attack, now = now, exposedUntil = exposedUntil,
            activeEnemies = enemies, onlyStealthersRemain = onlyAssassins
        };
    }

    private static void V3AStealth()
    {
        StealthRules r = new StealthRules();
        Eq("konumlanmada neredeyse gorunmez", StealthTier.Hidden, AssassinStealth.Tier(SIn(EnemyBrainState.Position), r));
        Eq("gozlemde de gizli", StealthTier.Hidden, AssassinStealth.Tier(SIn(EnemyBrainState.Observe), r));
        Eq("hazirligin basinda kisa siluet (tam gorunur degil)", StealthTier.Silhouette, AssassinStealth.Tier(SIn(EnemyBrainState.Prepare, 0.1f), r));
        Eq("taahhut noktasindan sonra belirgin", StealthTier.Visible, AssassinStealth.Tier(SIn(EnemyBrainState.Prepare, 0.6f), r));
        Eq("atilmada belirgin", StealthTier.Visible, AssassinStealth.Tier(SIn(EnemyBrainState.Commit), r));
        Eq("toparlanmada acik (regresyon: eskiden yeniden gizleniyordu)", StealthTier.Exposed, AssassinStealth.Tier(SIn(EnemyBrainState.Recover), r));
        Eq("toparlanma kuyrugunda acik", StealthTier.Exposed, AssassinStealth.Tier(SIn(EnemyBrainState.Position, 0f, true, 10f, 10.3f), r));
        Eq("kuyruk bitince yeniden gizli", StealthTier.Hidden, AssassinStealth.Tier(SIn(EnemyBrainState.Position, 0f, true, 10.5f, 10.3f), r));
        Eq("sersemlemede acik", StealthTier.Exposed, AssassinStealth.Tier(SIn(EnemyBrainState.Staggered), r));
        Eq("kirilmada acik", StealthTier.Exposed, AssassinStealth.Tier(SIn(EnemyBrainState.Broken), r));
        Eq("yalniz Assassin'ler kalinca kismi", StealthTier.Partial, AssassinStealth.Tier(SIn(EnemyBrainState.Position, 0f, true, 10f, -1f, 6, true), r));
        Eq("az dusman kalinca kismi (eski kural)", StealthTier.Partial, AssassinStealth.Tier(SIn(EnemyBrainState.Position, 0f, true, 10f, -1f, 3), r));
        Eq("siyrilma (saldiri degil) gorunur siluet, gizliligi bozmaz", StealthTier.Silhouette,
            AssassinStealth.Tier(SIn(EnemyBrainState.Commit, 0f, false), r));
        Eq("siyrilmanin toparlanmasi gizli", StealthTier.Hidden, AssassinStealth.Tier(SIn(EnemyBrainState.Recover, 0f, false), r));

        // Alfa sirasi ve gorunurluk esigi (3D model 0.5 altinda golge; kismi ve siluet sifirdan ayri).
        float hidden = AssassinStealth.Alpha(StealthTier.Hidden, r), partial = AssassinStealth.Alpha(StealthTier.Partial, r);
        float sil = AssassinStealth.Alpha(StealthTier.Silhouette, r), vis = AssassinStealth.Alpha(StealthTier.Visible, r);
        Check("alfa sirasi gizli < kismi < siluet < gorunur", hidden < partial && partial < sil && sil < vis);
        Check("siluet ve kismi golge esiginin altinda (golge opakligi alfayla artar)", sil < 0.5f && partial < 0.5f && partial > 0f);
        Check("gorunur ve acik tam opak (esigin ustu)", vis >= 0.5f && AssassinStealth.Alpha(StealthTier.Exposed, r) >= 0.5f);

        // Ses ipucu: gizliden siluete gecerken bir kez.
        Check("gizliden siluete ses ipucu", AssassinStealth.CueOnEnter(StealthTier.Hidden, StealthTier.Silhouette));
        Check("kismiden gorunure ses ipucu", AssassinStealth.CueOnEnter(StealthTier.Partial, StealthTier.Visible));
        Check("siluetten gorunure tekrar ses yok", !AssassinStealth.CueOnEnter(StealthTier.Silhouette, StealthTier.Visible));

        // Parry / Clash ifsasi: Perfect daha uzun bozar.
        Check("Perfect Parry gizliligi normalden uzun bozar", AssassinStealth.RevealSeconds(true, false, r) > AssassinStealth.RevealSeconds(false, false, r)
            && AssassinStealth.RevealSeconds(false, false, r) > 0f);
        Check("kaybedilen Clash gizliligi bozar", AssassinStealth.RevealSeconds(false, true, r) > 0f);
        StealthRules odd = new StealthRules { parryRevealSeconds = 3f, perfectParryRevealSeconds = 1f };
        Check("hatali veride bile Perfect ifsasi normalden kisa olmaz", AssassinStealth.RevealSeconds(true, false, odd) >= 3f);

        // Atilma gercek temas: Perfect Parry atilmayi keser (hamle verisi), normal Parry de keser (zincir degil).
        AttackDefinition stab = Mv(EnemyMoveLibrary.Assassin(), "stab");
        EnemyDefenseRules e = new EnemyDefenseRules();
        EnemyParryReactionPlan pp = EnemyParryReactionRules.Plan(stab, DefenseOutcomeClass.Perfect, new ActionRules(), 0.45f, e.assassin);
        Check("Perfect Parry atilmayi keser (uzun tepki)", pp.interrupt && pp.stunSeconds >= 1f);
        Check("atilma yonlu Parry ve Clash ile karsilanir", stab.parryable && stab.clashable && stab.dodgeable);
        Check("gorunmezlik kacinilmaz hasar degil: atilma adil hazirlik + uyarili erisim",
            stab.windup >= 0.22f && stab.commitAt01 > 0f && stab.windup * stab.commitAt01 <= stab.windup);
    }

    // ───────────────────────── V3-A6 ─────────────────────────
    private static void V3ARage()
    {
        RageRules r = new RageRules();
        MomentumRage g = new MomentumRage();
        Check("baslangicta ofke yok", !g.Active(0f, 0f, r));
        g.Gain(r.gainHit, 1f, r);
        Check("tek isabet esige ulasmaz", !g.Active(1f, 0f, r));
        g.Gain(r.gainChainSurvived, 1.5f, r);
        Check("isabet + Parry'ye dayanan zincir ofkeyi acar", g.Active(1.5f, 0f, r));
        Check("gecikme icinde sonmez", g.Active(1.5f + r.decayDelay - 0.01f, 0f, r));
        Check("gecikmeden sonra soner", !g.Active(1.5f + r.decayDelay + 1f, 0f, r));
        g.Gain(10f, 20f, r);
        Check("birikim tavanla sinirli", g.Value(20f, r) <= r.maxStacks + 1e-4f);
        g.Spend();
        Check("ofke zinciri baslayinca harcanir", !g.Active(20f, 0f, r));
        Check("kazanilan Clash momentumu ofkeyi acar (fiziksel momentum)", g.Active(20f, r.momentum, r));
        Check("geride kalan momentum acmaz", !g.Active(20f, -2f, r));
        g.Gain(3f, 21f, r);
        g.Clear();
        Check("Perfect Parry / kirilma ofkeyi sondurur", !g.Active(21f, 0f, r));

        List<AttackDefinition> elite = EliteList(EnemyArchetype.Berserker);
        AttackDefinition rc = Mv(elite, "rage_cleave_1");
        Check("ofke zinciri yalniz ofke etkinken gecerli", rc != null && rc.requiresRage
            && !UtilityBrain.IsValid(rc, new BrainContext { distance = 1.5f, lineOfSight = true, intelligence = EnemyIntelligence.Veteran, budgetAvailable = 9 }, null)
            && UtilityBrain.IsValid(rc, new BrainContext { distance = 1.5f, lineOfSight = true, intelligence = EnemyIntelligence.Veteran, budgetAvailable = 9, rageActive = true }, null));
        BrainContext raging = new BrainContext { distance = 1.6f, lineOfSight = true, intelligence = EnemyIntelligence.Veteran, budgetAvailable = 9, rageActive = true };
        Check("ofkeli elit Berserker ofke zincirine egilir", Count(Histogram(elite, raging), "rage_cleave_1") > 120);
        EnemyDefenseRules e = new EnemyDefenseRules();
        EnemyParryReactionPlan pn = EnemyParryReactionRules.Plan(rc, DefenseOutcomeClass.Perfect, new ActionRules(), 0.45f, e.berserkerElite);
        Check("ofke yarmasi Perfect'te de gard hasarini alip surer (gard kirilmazsa)", !pn.interrupt && pn.guardDamage >= 50f);
        Check("ofke zincirinin doruk darbesi parry'lenmez, carpisilir", !Mv(elite, "rage_finisher").parryable && Mv(elite, "rage_finisher").clashable);
        Check("normal Berserker ofke zinciri tasimaz", !HasMove(EnemyMoveLibrary.Berserker(), "rage_cleave_1"));
    }

    // ───────────────────────── V3-A7 ─────────────────────────
    private static void V3AElite()
    {
        List<AttackDefinition> m = EliteList(EnemyArchetype.Melee);
        Check("elit Melee disiplinli blok (basit blogun yerine)", HasMove(m, "disciplined_guard") && !HasMove(m, "basic_guard")
            && Mv(m, "disciplined_guard").stanceDefense == (int)EnemyDefenseKind.Block
            && Mv(m, "disciplined_guard").active > Mv(EnemyMoveLibrary.Melee(), "basic_guard").active);
        Check("elit Melee bloktan karsilik (yalniz gorunur kilitte) + agir bitiris",
            Mv(m, "guard_counter").Has(AttackTag.Punish) && Mv(m, "guard_counter").followUpId == "disciplined_overhead");
        Check("elit Melee ikili kombosu agir bitirisle uclu", Mv(m, "slash_back").followUpId == "disciplined_overhead");
        Check("elit olmayan Melee listesi degismez", Mv(EnemyMoveLibrary.Melee(), "slash_back").followUpId == "");

        List<AttackDefinition> d = EliteList(EnemyArchetype.Duelist);
        Check("elit Duelist Parry durusu", Mv(d, "parry_stance") != null && Mv(d, "parry_stance").stanceDefense == (int)EnemyDefenseKind.Parry);
        Check("elit Duelist Parry zinciri: karsilik ikilisi gorunur kilitte",
            Mv(d, "parry_riposte_1").Has(AttackTag.Punish) && Mv(d, "parry_riposte_1").followUpId == "parry_riposte_2");
        EnemyDefenseRules e = new EnemyDefenseRules();
        Check("elit Duelist profili daha erken Parry'ler", e.duelistElite.parryThreshold < e.duelist.parryThreshold
            && e.duelistElite.perfectThreshold < e.duelist.perfectThreshold);

        List<AttackDefinition> b = EliteList(EnemyArchetype.Berserker);
        Check("elit Berserker momentum ofkesi zinciri", HasMove(b, "rage_cleave_1") && HasMove(b, "rage_cleave_2") && HasMove(b, "rage_finisher"));
        List<AttackDefinition> a = EliteList(EnemyArchetype.Assassin);
        Check("elit Assassin aldatmaca + atilma zinciri", Mv(a, "phantom_feint").Has(AttackTag.Feint)
            && Mv(a, "phantom_feint").followUpId == "dash_chain_1" && Mv(a, "dash_chain_1").followUpId == "dash_chain_2");
        List<AttackDefinition> w = EliteList(EnemyArchetype.Warden);
        Check("elit Warden kalkan darbesi + agir yarma", Mv(w, "bulwark_bash").Has(AttackTag.Punish) && Mv(w, "bulwark_bash").followUpId == "bulwark_cleave");

        // Profilsiz elit dogus: arketip varsayilani (mekanik Elite_*_Default asset'leriyle ayni).
        Eq("Melee varsayilan mekanigi Yarma Kombosu", 2, EliteArchetypeDefaults.MechanicId(EnemyArchetype.Melee));
        Eq("Duelist varsayilani Gard Borcu", 6, EliteArchetypeDefaults.MechanicId(EnemyArchetype.Duelist));
        Eq("Assassin varsayilani Golge Yankisi", 4, EliteArchetypeDefaults.MechanicId(EnemyArchetype.Assassin));
        Eq("Warden varsayilani Yasayan Duvar", 9, EliteArchetypeDefaults.MechanicId(EnemyArchetype.Warden));
        Eq("Berserker mekaniksiz (kimlik kod repertuvarindan)", 0, EliteArchetypeDefaults.MechanicId(EnemyArchetype.Berserker));
        Check("profilsiz ama elit istenen dogus varsayilan alir", EliteArchetypeDefaults.WantsDefault(false, true));
        Check("profili olan dogus kendi profilini kullanir", !EliteArchetypeDefaults.WantsDefault(true, true));
        Check("NormalOnly profilsiz dogus normal kalir", !EliteArchetypeDefaults.WantsDefault(false, false));
        Check("elit olmayan liste elit hamle tasimaz", !HasMove(EnemyMoveLibrary.Duelist(), "parry_stance"));
    }
}
