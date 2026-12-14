using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Profil tabanli boss hamlelerinin yurutmesi (Docs/design/boss-saldirilari.md). Hamle verisi EnemyMoveLibrary.BossMoves'tan;
/// burada yalniz hamleye ozgu etkiler (mermi, alan vurusu, sicrama, cagirma, durus, golge atilmasi, yanki) ve dizi sirasi.
/// Adalet: uyari suresi hamle verisi + adil taban; nisan ve sicrama hedefi yalniz taahhut noktasina kadar izler; kesilen hamle
/// vurmaz (etkiler taahhut aninda ya da etkin evrede, kesinti diziyi de temizler).
/// </summary>
public partial class EnemyBoss
{
    private BossProfileSO profile;
    private bool profileResolved;
    private readonly Dictionary<string, BossMoveEntry> entryById = new Dictionary<string, BossMoveEntry>();
    private readonly Dictionary<string, EnemyMoveLibrary.BossMoveSpec> specBySuffix = new Dictionary<string, EnemyMoveLibrary.BossMoveSpec>();
    private readonly List<EnemyBase> summons = new List<EnemyBase>();
    // Cagirma yeri sorusu ayni karede tekrarlanmasin.
    private int summonSpotFrame = -1;
    private string summonSpotMoveId;
    private bool summonSpotOpen;

    private float contactDamageMultiplier = 1f;
    private bool guardActive;
    private int guardBlocks;
    private bool guardCounterPending;
    private bool bloodStanceActive;
    private float bloodAbsorbed;

    private PlayerStyleReport mirrorReport;
    private float mirrorReportAt = -99f;

    // ── V3 P8 dallanan zincir (BossChainRules): yalniz bir sonraki adim, onceki adim bitince secilir ──
    private string chainFamily;          // null = dallanan zincir yok
    private string chainSfx = "";
    private bool chainHeavyLast;
    private int chainSteps;              // oynanan adim (bas hamle dahil)
    private int chainMax;
    private bool chainFinisherQueued;
    private BossChainBranch[] chainTable;
    private readonly List<string> chainNominal = new List<string>(8);
    // Son saldiri adiminin tehdidi ve o andaki momentum (adim sonucu defterden okunur).
    private int stepThreat;
    private float stepMomentum;
    private bool stepRanged;

    // Hamle dizisi: bas hamleden sonra zorunlu sirayla oynanan adimlar.
    private struct SequenceStep
    {
        public string id;
        public float windup;
        public Vector2 localDir;
    }
    private readonly Queue<SequenceStep> sequence = new Queue<SequenceStep>();
    // Dizinin son kullanma saati yalniz SIRADAKI adimin baslayamadigi sureyi olcer (her adim basinda/sonunda yenilenir;
    // inceleme 5, madde 6): uzun yanki kombosu bitiricisini kaybetmez.
    private readonly ForcedSequenceClock sequenceClock = new ForcedSequenceClock { maxWait = 3f };
    private string sequenceLeadId;
    // Golge atilmasinin mesafesi uyari cizilirken bir kez sabitlenir (inceleme 5, madde 5); taahhutte yeniden hesaplanmaz.
    private float shadowDashDistance = 3f;
    // Ucan (saptirilmamis) boss mermileri: olumde ve faz gecisinde sonerler; sersemlemede ucmaya devam ederler.
    private readonly List<BossProjectile> liveBolts = new List<BossProjectile>();
    private Vector2 echoDashDir;

    // Sicrayip ezme: hedef noktasi yalniz izleme penceresinde (taahhut noktasina kadar) oyuncuyu sinirli hizla izler.
    private Vector2 leapTarget;
    // S33: izlenen ham nisan noktasi; leapTarget bunun govdenin acik yolla ulasabildigi kismidir (LeapReachable).
    private Vector2 leapTrack;
    private Vector2 leapFrom;
    private bool leapAirborne;
    private Transform leapAnchor;
    private const float LeapTrackSpeed = 4f;

    // Golge atilmasi
    private bool shadowCollisionIgnored;
    private bool shadowHit;
    private Vector2 shadowPrevPos;
    private Collider2D[] shadowOwnColliders;
    private Collider2D shadowPlayerCollider;

    private bool IsHumanMirror => profile != null && profile.isMirror && profile.mirrorForm == TempoBladeForm.Human;

    /// <summary>
    /// Gecerli fazda uzak durur mu: V3 faz listesinde fazin verisi; eski iki fazli yolda yalniz 2. fazda (profilsiz boss
    /// mermi fazi gibi, ya da profilin phase2KeepsDistance'i).
    /// </summary>
    private bool CurrentKeepsDistance
    {
        get
        {
            if (profile != null && profile.HasV3Phases) return CurrentPhase.keepsDistance;
            return IsLaterPhase && (profile == null || profile.phase2KeepsDistance);
        }
    }

    // ═══════════ Kurulum ═══════════

    private void EnsureProfile()
    {
        if (profileResolved) return;
        profileResolved = true;
        profile = enemyData != null ? enemyData.bossProfile : null;
        if (profile != null) phase2HealthThreshold = profile.phase2HealthThreshold;
        BuildPhases();
        identity = BossIdentityRules.Derive(profile != null ? profile.v3Identity : BossIdentity.Auto,
            ProfileHas(BossMoveType.GuardStance), ProfileHas(BossMoveType.BloodStance),
            profile != null && profile.isMirror, profile != null ? (int)profile.mirrorForm : 0);
    }

    /// <summary>
    /// V3 P8 faz listesi: profilin v3Phases'i, yoksa eski iki fazli yol (2. faz can esiginde ya da 1. fazda
    /// BossRules.legacyPhaseGuardBreaks kez gard kirilinca). Profilsiz boss da iki fazlidir.
    /// </summary>
    private void BuildPhases()
    {
        phases.Clear();
        if (profile != null && profile.HasV3Phases)
        {
            foreach (BossPhaseEntry e in profile.v3Phases)
                if (e != null) phases.Add(e.ToSpec());
        }
        if (phases.Count == 0)
        {
            float cd = profile != null ? profile.phase2CooldownMultiplier : 1f;
            bool keep = profile == null || profile.phase2KeepsDistance;
            phases.AddRange(BossPhaseRules.Legacy(phase2HealthThreshold, cd, keep, BossR.legacyPhaseGuardBreaks));
        }
    }

    private bool ProfileHas(BossMoveType t)
    {
        if (profile == null) return false;
        if (ListHas(profile.phase1Moves, t) || ListHas(profile.phase2Moves, t)) return true;
        if (profile.v3Phases != null)
            foreach (BossPhaseEntry p in profile.v3Phases)
                if (p != null && ListHas(p.moves, t)) return true;
        return false;
    }

    private static bool ListHas(List<BossMoveEntry> l, BossMoveType t)
    {
        if (l == null) return false;
        foreach (BossMoveEntry e in l) if (e != null && e.weight > 0f && e.type == t) return true;
        return false;
    }

    /// <summary>Gecerli fazin profil girdileri (V3 faz listesi ya da eski phase1/phase2).</summary>
    private List<BossMoveEntry> CurrentPhaseEntries()
    {
        if (profile == null) return null;
        if (profile.HasV3Phases)
        {
            BossPhaseEntry p = phaseIndex >= 0 && phaseIndex < profile.v3Phases.Count ? profile.v3Phases[phaseIndex] : null;
            if (p != null && p.moves != null && p.moves.Count > 0) return p.moves;
            return profile.phase1Moves;
        }
        return IsLaterPhase && profile.phase2Moves != null && profile.phase2Moves.Count > 0 ? profile.phase2Moves : profile.phase1Moves;
    }

    private string PhaseLine(int index)
    {
        if (profile == null) return null;
        if (profile.HasV3Phases)
            return index >= 0 && index < profile.v3Phases.Count && profile.v3Phases[index] != null ? profile.v3Phases[index].line : null;
        return profile.phase2Line;
    }

    private void ProfileStart()
    {
        AnvilStart(); // Ors Parcasi sayaci (EnemyBoss.Anvil)
        if (profile == null || !profile.isMirror) return;
        RefreshMirrorReport(true);
        // V3 P8: Insan golgesi oyuncunun saldiri baslangicini dinlemez (girdi okumaz); Adim ritim okumasiyla siyrilmadir.
    }

    private void OnDestroy()
    {
        DestroyLeapAnchor();
        AnvilStop();
    }

    private EnemyMoveLibrary.BossTuning Tuning => new EnemyMoveLibrary.BossTuning
    {
        meleeWindup = meleeWindup, meleeRange = meleeAttackRange, moveSpeed = moveSpeed, dashSpeed = dashSpeed, comboCount = comboCount
    };

    /// <summary>Gecerli fazin hamle listesi. Profil girdisi -> AttackDefinition (EnemyMoveLibrary.BossMoves).</summary>
    private List<AttackDefinition> BuildBossMoves()
    {
        entryById.Clear();
        specBySuffix.Clear();
        List<EnemyMoveLibrary.BossMoveSpec> specs = new List<EnemyMoveLibrary.BossMoveSpec>();
        List<BossMoveEntry> entries = null;
        if (profile != null)
        {
            entries = CurrentPhaseEntries();
            if (entries != null)
                foreach (BossMoveEntry e in entries)
                    if (e != null && e.weight > 0f) specs.Add(e.ToSpec());
        }
        if (specs.Count == 0)
        {
            entries = null;
            specs = EnemyMoveLibrary.LegacyBossSpecs(IsLaterPhase ? 2 : 1, Tuning, meleeAttackCooldown, timeBetweenBursts);
        }

        // Girdi <-> kimlik eslemesi (ayni turden ikinci girdi "#2"): cagirma, yaricap, dinlenme buradan okunur.
        Dictionary<BossMoveType, int> seen = new Dictionary<BossMoveType, int>();
        int entryIndex = 0;
        for (int i = 0; i < specs.Count; i++)
        {
            EnemyMoveLibrary.BossMoveSpec s = specs[i];
            int n;
            seen.TryGetValue(s.type, out n);
            seen[s.type] = n + 1;
            string sfx = n == 0 ? "" : "#" + (n + 1);
            specBySuffix[TypeSuffixKey(s.type, sfx)] = s;
            if (entries != null)
            {
                while (entryIndex < entries.Count && (entries[entryIndex] == null || entries[entryIndex].weight <= 0f)) entryIndex++;
                if (entryIndex < entries.Count) entryById[EnemyMoveLibrary.BossKey(s.type) + sfx] = entries[entryIndex];
                entryIndex++;
            }
        }
        // V3 P8: ortak karsilik ve geri adim her bossta (EnemyMoveLibrary.AddBossCore).
        return EnemyMoveLibrary.BossMoves(specs, Tuning, IsHumanMirror, true);
    }

    private static string TypeSuffixKey(BossMoveType t, string sfx) => (int)t + sfx;

    private static BossMoveType TypeOfKey(string key)
    {
        switch (key)
        {
            case "combo": case "combo_2": case "combo_last": case "combo_lunge": case "combo_delay": return BossMoveType.MeleeCombo;
            case "chain_lunge": case "chain_delay": return BossMoveType.ChainStrike;
            // V3 P8 ortak hamleler profil girdisi degildir (TrySpec bulmaz: kendi agirligi ve dinlenmesi).
            case "boss_riposte": case "boss_backstep": case "sidestep": return (BossMoveType)(-1);
            case "dash": return BossMoveType.SprintDash;
            case "bullets": return BossMoveType.BulletRing;
            case "fan": return BossMoveType.ProjectileFan;
            case "ground_slam": return BossMoveType.GroundSlam;
            case "leap": return BossMoveType.LeapSlam;
            case "summon": return BossMoveType.Summon;
            case "guard": case "guard_counter": return BossMoveType.GuardStance;
            case "delayed": case "delayed_strike": return BossMoveType.DelayedStrike;
            case "chain": case "chain_next": case "chain_last": case "chain_last_heavy": return BossMoveType.ChainStrike;
            case "blood_stance": case "blood_lunge": return BossMoveType.BloodStance;
            case "shadow_dash": return BossMoveType.ShadowDash;
            case "anvil": case "anvil_next": case "anvil_heavy": case "anvil_crimson": return BossMoveType.AnvilVolley;
            default: return BossMoveType.EchoCombo; // echo, echo_next, echo_last, echo_last_heavy, echo_dash
        }
    }

    private bool TrySpec(string moveId, out EnemyMoveLibrary.BossMoveSpec spec)
    {
        string key = EnemyMoveLibrary.StripSuffix(moveId);
        return specBySuffix.TryGetValue(TypeSuffixKey(TypeOfKey(key), EnemyMoveLibrary.SuffixOf(moveId)), out spec);
    }

    private void ShowIntroLine()
    {
        if (profile == null) return;
        string line = profile.isMirror && mirrorReport != null && !string.IsNullOrEmpty(mirrorReport.taunt) ? mirrorReport.taunt : profile.introLine;
        Say(line);
    }

    /// <summary>Boss repligi (giris, asama, olum): konusma, ogrenilmez.</summary>
    private void Say(string line)
    {
        CombatCallout.Show(CalloutCatalog.BossLine, transform.position + Vector3.up * 2.6f, line);
    }

    /// <summary>Hamle haberi ("OKUYOR", "GARD"...): her metin ayri ogrenilen an.</summary>
    private void Tell(string text)
    {
        CombatCallout.ShowDynamic(CalloutCatalog.BossTellPrefix, transform.position + Vector3.up * 2.6f, text);
    }

    private void RefreshMirrorReport(bool force = false)
    {
        if (profile == null || !profile.isMirror) return;
        if (!force && Time.time - mirrorReportAt < 5f) return;
        mirrorReportAt = Time.time;
        mirrorReport = PlayerStyleAnalyzer.Instance != null ? PlayerStyleAnalyzer.Instance.BuildReport() : null;
    }

    // ═══════════ Secim ═══════════

    /// <summary>
    /// Karar ani: bas hamlelerin puan agirligi = profil agirligi x (ayna) (1 + uyum x karsi taktik). Mesafe uyumu, tekrar cezasi
    /// ve gozlenebilir aciklik UtilityBrain'de. Girdi okunmaz: rapor gerceklesmis davranistan.
    /// </summary>
    protected override void ModifyContext(ref BrainContext context)
    {
        RefreshMirrorReport();
        for (int i = 0; i < Moves.Count; i++)
        {
            AttackDefinition m = Moves[i];
            if (m.Has(AttackTag.FollowUp)) continue;
            EnemyMoveLibrary.BossMoveSpec s;
            if (!TrySpec(m.id, out s)) continue;
            float w = Mathf.Max(0.01f, s.weight);
            if (profile != null && profile.isMirror && mirrorReport != null)
                w *= Mathf.Max(0.05f, 1f + profile.mirrorAdaptStrength * CounterBoost(s.type, mirrorReport));
            m.baseWeight = w;
        }
    }

    protected override bool CanUseMove(AttackDefinition move, float now)
    {
        string key = EnemyMoveLibrary.StripSuffix(move.id);
        if (key == "summon")
        {
            BossMoveEntry e;
            if (!entryById.TryGetValue(move.id, out e) || e.summon == null || e.summon.prefab == null) return false;
            return SummonsAllowed(e) > 0 && HasSummonSpot(move.id, e.summon.prefab);
        }
        if (key == "bullets" || key == "fan") return projectilePrefab != null;
        if (key == "anvil") return AnvilReady(); // Ors: yalniz kapanmis sayac varken
        return true;
    }

    /// <summary>Ayna boss: hamle turunun oyuncunun tarzina karsi ne kadar uygun oldugu (0..~2).</summary>
    private static float CounterBoost(BossMoveType type, PlayerStyleReport r)
    {
        switch (type)
        {
            case BossMoveType.DelayedStrike: return r.delayedStrike + r.feint;
            case BossMoveType.LeapSlam: return r.chaseDodge + r.gapCloser * 0.5f;
            case BossMoveType.ShadowDash:
            case BossMoveType.SprintDash: return r.gapCloser + r.chaseDodge * 0.5f;
            case BossMoveType.GroundSlam: return r.areaDenial + r.dancer * 0.3f;
            case BossMoveType.GuardStance:
            case BossMoveType.BloodStance: return r.armoredFollowUp + r.berserker * 0.3f;
            case BossMoveType.ChainStrike:
            case BossMoveType.MeleeCombo: return r.relentless + r.antiRhythm * 0.5f;
            case BossMoveType.ProjectileFan:
            case BossMoveType.BulletRing: return r.spacer;
            case BossMoveType.EchoCombo: return r.readMeter + (r.echoCombos != null && r.echoCombos.Count > 0 ? 0.3f : -1f);
            default: return 0f;
        }
    }

    protected override AttackDefinition ForcedNextMove(float now)
    {
        // Hat 3F: senaryonun zorunlu hamlesi (zincir adimlari surerken sorulmaz).
        if (script != null && sequence.Count == 0 && chainFamily == null)
        {
            string forcedId = script.ForcedMoveId(now, out float forcedWindup);
            AttackDefinition fm = forcedId != null ? FindMove(forcedId) : null;
            if (fm != null)
            {
                if (forcedWindup > 0f) fm.windup = forcedWindup;
                return fm;
            }
        }
        if (sequence.Count == 0) return null;
        if (sequenceClock.Expired(now)) { ClearSequence(); return null; }
        SequenceStep step = sequence.Peek();
        AttackDefinition m = FindMove(step.id);
        if (m == null) { sequence.Dequeue(); return null; }
        if (step.windup > 0f) m.windup = step.windup; // yanki adimi: oyuncunun kendi araligi (adil taban yine uygulanir)
        return m;
    }

    private bool Enqueue(string id, float windup = 0f, Vector2 localDir = default)
    {
        if (FindMove(id) == null) return false;
        sequence.Enqueue(new SequenceStep { id = id, windup = windup, localDir = localDir });
        sequenceClock.Touch(Time.time);
        return true;
    }

    private void ClearSequence()
    {
        sequence.Clear();
        sequenceClock.Clear();
        sequenceLeadId = null;
        chainFamily = null;
        chainNominal.Clear();
        chainFinisherQueued = false;
    }

    /// <summary>Bossun bakisindan bu rakiple Clash momentumu (+ = boss ustun).</summary>
    private float BossMomentum(float now)
    {
        return CombatCore.Momentum != null ? -CombatCore.Momentum.Value(ThreatBridge.EntityId(this), now) : 0f;
    }

    /// <summary>
    /// V3 P8 dallanan zincir basladi (bas hamlenin hazirliginda): yalniz aile, en cok adim ve tablo kaydedilir; adimlar
    /// onceki adim bitince secilir (BossChainRules). Cizelgeye olagan yol (BossSequence) yazilir; daha zor dal adimi
    /// cizelgeye yeniden sorulur.
    /// </summary>
    private void BeginBranchingChain(BossMoveType type, EnemyMoveLibrary.BossMoveSpec s, bool heavyLast, string sfx)
    {
        string family = EnemyMoveLibrary.BossChainFamily(type);
        int max = type == BossMoveType.MeleeCombo ? Mathf.Max(1, comboCount) : Mathf.Max(2, s.count);
        if (family == null || max <= 1) return;
        chainFamily = family;
        chainSfx = sfx ?? "";
        chainHeavyLast = heavyLast;
        chainMax = max;
        chainSteps = 1;
        chainFinisherQueued = false;
        chainTable = EnemyMoveLibrary.BossBranchTable(s);
        chainNominal.Clear();
        chainNominal.AddRange(EnemyMoveLibrary.BossSequence(type, s.count, heavyLast, comboCount, chainSfx));
    }

    private bool IsChainMove(AttackDefinition move)
    {
        if (chainFamily == null || move == null) return false;
        string key = EnemyMoveLibrary.StripSuffix(move.id);
        return key == chainFamily || key.StartsWith(chainFamily + "_");
    }

    /// <summary>Bitirilen adimin gozlenen sonucu (tehdit defteri; momentum degisimi Clash kazananini verir).</summary>
    private BossStepOutcome StepOutcome(float now)
    {
        if (stepRanged) return BossStepOutcome.None;
        ThreatRecord rec = stepThreat != 0 ? CombatCore.Threats.Get(stepThreat) : null;
        return BossStepOutcomes.From(rec != null, rec != null ? rec.outcome : ThreatOutcome.Pending, BossMomentum(now) - stepMomentum);
    }

    /// <summary>Zincirin sonraki adimi (hamle kimligi) ya da null (zincir biter).</summary>
    private string ResolveChainNext(float now, BossStepOutcome outcome)
    {
        if (chainFamily == null) return null;
        float dist = PlayerTransform != null ? Vector2.Distance(transform.position, PlayerTransform.position) : 0f;
        BossStepContext c = new BossStepContext
        {
            outcome = outcome, distance = dist, momentum = BossMomentum(now), playerLocked = PlayerVisiblyPunished(now),
            stepsDone = chainSteps, maxSteps = chainMax, finisherPlayed = chainFinisherQueued
        };
        string token = BossChainRules.NextToken(chainTable, c, BossR);
        if (token == BossChainRules.End) return null;
        string id = BossChainRules.StepId(chainFamily, token, chainHeavyLast, chainSfx);
        int slot = chainSteps - 1;
        string nominalId = slot >= 0 && slot < chainNominal.Count ? chainNominal[slot] : null;
        AttackDefinition m = FindMove(id);
        if (m == null) { id = nominalId; m = FindMove(id); }
        if (m == null) return null;
        chainFinisherQueued = BossChainRules.IsFinisher(token);
        // Adalet: cizelgedeki olagan adimdan daha zor dal adimi cizelgeye yeniden sorulur (planli adimlar duser; adim kendi
        // sirasinda StrikesAllow'dan gecer, gecemezse bekler).
        AttackDefinition nominal = FindMove(nominalId);
        if (id != nominalId && BossChainRules.WorseThan(m, FairWindupFor(m), nominal, nominal != null ? FairWindupFor(nominal) : 0f))
            CombatDirector.CancelStrikesFor(this, false); // dal secimi: oyuncunun cevabi Parry sayilmaz
        if (brainLog) Debug.Log($"[Boss] {name} zincir {chainSteps}/{chainMax} sonuc={outcome} -> {token} ({id})", this);
        return id;
    }

    /// <summary>Bas hamleden sonra oynanacak sabit adimlar (kombo, zincir, yanki) hazirlikta kurulur; sonradan degismez.</summary>
    private void BuildSequenceFor(AttackDefinition lead)
    {
        ClearSequence();
        sequenceLeadId = lead.id;
        string key = EnemyMoveLibrary.StripSuffix(lead.id);
        string sfx = EnemyMoveLibrary.SuffixOf(lead.id);
        EnemyMoveLibrary.BossMoveSpec s;
        TrySpec(lead.id, out s);
        switch (key)
        {
            case "combo":
                // V3 P8: dallanan zincir; adimlar onceki adimin gorunur sonucuna gore (OnMoveFinished).
                BeginBranchingChain(BossMoveType.MeleeCombo, s, true, sfx);
                break;
            case "chain":
            {
                bool mirrorHeavy = profile != null && profile.isMirror && mirrorReport != null && Roll01() < mirrorReport.unclashable;
                BeginBranchingChain(BossMoveType.ChainStrike, s, s.heavy || mirrorHeavy, sfx);
                break;
            }
            case "echo":
            {
                RecordedCombo combo = mirrorReport != null && mirrorReport.echoCombos != null && mirrorReport.echoCombos.Count > 0 ? mirrorReport.echoCombos[0] : null;
                if (combo == null || combo.steps == null || combo.steps.Length == 0)
                {
                    foreach (string id in EnemyMoveLibrary.BossSequence(BossMoveType.EchoCombo, s.count, s.heavy, comboCount, sfx)) Enqueue(id);
                    break;
                }
                Tell("BU SENİN KOMBON");
                // Ilk vurus bas hamledir; kalan adimlar oyuncunun kaydindan (en cok 6 adim toplam).
                int steps = Mathf.Min(combo.steps.Length, 6);
                float previousTime = combo.steps[0].time;
                for (int i = 1; i < steps; i++)
                {
                    RecordedCombo.Step st = combo.steps[i];
                    float gap = Mathf.Clamp(st.time - previousTime, 0.25f, 0.8f);
                    previousTime = st.time;
                    if (st.action == StyleAction.Dash) Enqueue("echo_dash" + sfx, 0f, st.localDirection);
                    else Enqueue((i == steps - 1 ? "echo_last_heavy" : "echo_next") + sfx, gap);
                }
                break;
            }
            case "anvil":
                AnvilBuildSequence(sfx);
                break;
        }
    }

    /// <summary>
    /// Savunulabilirlik cizelgesi icin dizi (BuildSequenceFor ile ayni adimlar). Ayna bossun rastgele agir sonu burada hep
    /// agir sayilir (guvenli taraf). Kosullu karsiliklar (gard, Kanli Kabul) siralari gelince kendileri sorulur.
    /// </summary>
    protected override void CollectStrikeSteps(AttackDefinition lead, List<StrikeStep> into)
    {
        AddStrikeStep(into, lead.id, 0f, 0f);
        if (lead.Has(AttackTag.FollowUp)) return; // siradaki adim: yalniz kendisi
        string key = EnemyMoveLibrary.StripSuffix(lead.id);
        string sfx = EnemyMoveLibrary.SuffixOf(lead.id);
        EnemyMoveLibrary.BossMoveSpec s;
        TrySpec(lead.id, out s);
        switch (key)
        {
            case "combo":
                foreach (string id in EnemyMoveLibrary.BossSequence(BossMoveType.MeleeCombo, 0, true, comboCount, sfx)) AddStrikeStep(into, id, 0f, 0f);
                break;
            case "chain":
                foreach (string id in EnemyMoveLibrary.BossSequence(BossMoveType.ChainStrike, s.count, s.heavy || (profile != null && profile.isMirror), comboCount, sfx))
                    AddStrikeStep(into, id, 0f, 0f);
                break;
            case "delayed":
                AddStrikeStep(into, "delayed_strike" + sfx, 0f, DelayedStrikePause);
                break;
            case "echo":
            {
                RecordedCombo combo = mirrorReport != null && mirrorReport.echoCombos != null && mirrorReport.echoCombos.Count > 0 ? mirrorReport.echoCombos[0] : null;
                if (combo == null || combo.steps == null || combo.steps.Length == 0)
                {
                    foreach (string id in EnemyMoveLibrary.BossSequence(BossMoveType.EchoCombo, s.count, s.heavy, comboCount, sfx)) AddStrikeStep(into, id, 0f, 0f);
                    break;
                }
                int steps = Mathf.Min(combo.steps.Length, 6);
                for (int i = 1; i < steps; i++)
                {
                    float gap = Mathf.Clamp(combo.steps[i].time - combo.steps[i - 1].time, 0.25f, 0.8f);
                    if (combo.steps[i].action == StyleAction.Dash) AddStrikeStep(into, "echo_dash" + sfx, 0f, 0f);
                    else AddStrikeStep(into, (i == steps - 1 ? "echo_last_heavy" : "echo_next") + sfx, gap, 0f);
                }
                break;
            }
            case "anvil":
                AnvilCollectSteps(into, sfx);
                break;
        }
    }

    private void AddStrikeStep(List<StrikeStep> into, string id, float windup, float pause)
    {
        AttackDefinition m = FindMove(id);
        if (m == null) return;
        // Yanki adiminin uyarisi oyuncunun araligidir (ForcedNextMove yazar); adil taban yine uygulanir.
        float w = windup > 0f ? CombatRules.FairWindup(windup, m.IsHeavy) : FairWindupFor(m);
        into.Add(new StrikeStep { move = m, windup = w, pause = pause });
    }

    /// <summary>Gecikmeli vurusun iki uyarisi arasindaki duraksama (sn).</summary>
    private const float DelayedStrikePause = 0.28f;

    // ═══════════ Uyari ═══════════

    // Mermi halkasi ve yelpaze de uyari yolundan gecer: buyu klibi uyariya esitlenir, her mermi kendi tehdidini tasir.
    protected override bool TelegraphsRangedMove(AttackDefinition move)
    {
        string key = EnemyMoveLibrary.StripSuffix(move.id);
        return key == "bullets" || key == "fan";
    }

    protected override void TelegraphAttackMove(AttackDefinition move, float windup)
    {
        string key = EnemyMoveLibrary.StripSuffix(move.id);
        if (key == "bullets")
        {
            TelegraphProjectileMove(move, windup, Aim, 0f, 0f); // halka: her yon (alan cizgisi yok)
            return;
        }
        if (key == "fan")
        {
            TelegraphProjectileMove(move, windup, Aim, move.reach, move.arcDegrees);
            return;
        }
        if (key == "leap")
        {
            leapTrack = LeapAimPoint();
            leapTarget = LeapReachable(leapTrack);
            leapAirborne = false;
            Vector2 to = leapTarget - (Vector2)transform.position;
            TelegraphMove(move, windup, to, to.magnitude + move.reach, 30f);
            ThreatBridge.SetAreaCircle(CurrentThreatId, leapTarget, move.reach); // inis dairesi (isaretle ayni merkez)
            return;
        }
        if (key == "shadow_dash")
        {
            // Cizilen uyari ile atilmanin uzunlugu ayni ve bu anda sabit (CommitLungeDistance bunu okur).
            float d = PlayerTransform != null ? Vector2.Distance(transform.position, PlayerTransform.position) : 3f;
            shadowDashDistance = d + 3f;
            TelegraphMove(move, windup, Aim, shadowDashDistance, 20f);
            return;
        }
        if (key == "ground_slam")
        {
            base.TelegraphAttackMove(move, windup);
            // Gercek alan: bossun cevresindeki daire (isaretle ayni merkez; boss hazirlikta yerinde durur).
            ThreatBridge.SetAreaCircle(CurrentThreatId, transform.position, move.reach);
            return;
        }
        base.TelegraphAttackMove(move, windup);
    }

    // S33: sicrama engeli asmaz. Govde MovePosition ile tasinirken sabit engelde durur; eskiden darbe yine isaretli noktaya
    // iniyordu (govde baska yerde). Inis noktasi, govdenin bu andaki konumundan acik yolla ulasabildigi yere kisaltilir;
    // isaret, tehdit dairesi, govdenin indigi yer ve darbe ayni noktadir.
    private Vector2 LeapReachable(Vector2 target)
    {
        Vector2 from = transform.position;
        Vector2 to = target - from;
        float len = to.magnitude;
        if (len < 0.0001f) return target;
        Vector2 dir = to / len;
        float r = LeapBodyRadius;
        Transform self = transform;
        float d = LeapReachRules.Reach(len, 0f, 0.15f, s => EnemyLineOfSightUtility.IsClearOfFixedObstacles(from + dir * s, r, self));
        return from + dir * d;
    }

    private float leapBodyRadius = -1f;
    private float LeapBodyRadius
    {
        get
        {
            if (leapBodyRadius >= 0f) return leapBodyRadius;
            Collider2D c = GetComponent<Collider2D>();
            leapBodyRadius = c != null ? Mathf.Clamp(Mathf.Min(c.bounds.extents.x, c.bounds.extents.y), 0.2f, 1.2f) : 0.5f;
            return leapBodyRadius;
        }
    }

    // Sicrama hedefi: oyuncu (+ ayna: kacis yonu egilimine gore biraz onde).
    private Vector2 LeapAimPoint()
    {
        Vector2 target = PlayerTransform != null ? (Vector2)PlayerTransform.position : (Vector2)transform.position;
        if (profile != null && profile.isMirror && mirrorReport != null && PlayerTransform != null)
        {
            Vector2 away = target - (Vector2)transform.position;
            away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.right;
            Vector2 left = new Vector2(-away.y, away.x);
            Vector2 bias = mirrorReport.dodgeSideBias;
            target += (away * bias.x + left * bias.y) * 1.5f * mirrorReport.chaseDodge;
        }
        return target;
    }

    // ═══════════ Hazirlik ═══════════

    protected override void OnMovePrepare(AttackDefinition move, float windup)
    {
        string key = EnemyMoveLibrary.StripSuffix(move.id);
        bool isStep = sequence.Count > 0 && sequence.Peek().id == move.id;
        SequenceStep step = default(SequenceStep);
        if (move.IsAttack)
        {
            // V3 P8: adimin sonucu (dal karari, acik pencere) bu tehdidin defter kaydindan okunur.
            stepThreat = CurrentThreatId;
            stepMomentum = BossMomentum(Time.time);
            stepRanged = EnemyMoveLibrary.IsRangedMotion(move.motionIndex);
            AnvilBlowPrepared(move, windup);
        }
        if (isStep)
        {
            step = sequence.Dequeue();
            sequenceClock.Touch(Time.time); // adim basladi: sonraki adimin bekleme saati yeniden
            if (IsChainMove(move)) chainSteps++;
        }
        else if (!move.Has(AttackTag.FollowUp))
        {
            BuildSequenceFor(move);
            EnemyMoveLibrary.BossMoveSpec s;
            // Adil okuma: ayna boss bir karsi taktik kullanirken bunu belli eder.
            if (TrySpec(move.id, out s) && profile != null && profile.isMirror && mirrorReport != null && CounterBoost(s.type, mirrorReport) > 0.45f)
                Tell("OKUYOR");
        }

        switch (key)
        {
            case "bullets":
                // Uyari ve hamle kaydi TelegraphAttackMove'da (TelegraphProjectileMove); mermiler kimligi ondan turetir.
                AudioManager.Play(AudioEventId.EnemyBossBulletBurst, gameObject);
                break;
            case "fan":
                break;
            case "ground_slam":
                BossGroundMarker.Show(transform.position, move.reach, windup, true, transform);
                break;
            case "leap":
                EnsureLeapAnchor();
                leapAnchor.position = leapTarget;
                BossGroundMarker.Show(leapTarget, move.reach, windup, true, leapAnchor);
                break;
            case "summon":
                EmitCombatAction(EnemyCombatActionType.Summon);
                Tell(profile != null && profile.mirrorForm == TempoBladeForm.None && enemyData != null && enemyData.faction == EnemyFaction.Human ? "MUHAFIZLAR!" : "GELİN!");
                break;
            case "guard":
                guardActive = true;
                guardBlocks = 0;
                guardCounterPending = false;
                Tell("GARD");
                break;
            case "guard_counter":
                Tell("KARŞILIK!");
                break;
            case "blood_stance":
            {
                bloodStanceActive = true;
                bloodAbsorbed = 0f;
                BloodAcceptAura.Show(transform, move.active + windup);
                Tell("KANLI KABUL");
                break;
            }
            case "blood_lunge":
                contactDamageMultiplier = 1f + Mathf.Min(1f, bloodAbsorbed / Mathf.Max(1f, maxHealth * 0.08f)) * 0.75f;
                break;
            case "sidestep":
                Tell("ADIM");
                break;
            case "boss_riposte":
                Tell("KARŞILIK!");
                break;
            case "echo_dash":
            {
                Vector2 toP = PlayerTransform != null ? ((Vector2)PlayerTransform.position - (Vector2)transform.position).normalized : Vector2.right;
                Vector2 side = new Vector2(-toP.y, toP.x);
                Vector2 dir = (toP * step.localDir.x + side * step.localDir.y);
                echoDashDir = dir.sqrMagnitude > 0.01f ? dir.normalized : side;
                break;
            }
        }
    }

    protected override void OnPrepareTick(AttackDefinition move, float now)
    {
        string key = EnemyMoveLibrary.StripSuffix(move.id);
        if (key == "ground_slam")
        {
            // Isaret bossa bagli: alan dairesi de bossun guncel konumu (darbe StrikeArea'da ayni merkezden).
            ThreatBridge.SetAreaCircle(CurrentThreatId, transform.position, move.reach);
            return;
        }
        if (key != "leap") return;
        // Hedef yalniz izleme penceresinde (taahhut noktasina kadar) ve sinirli hizla oyuncuya gider; sonra donuk.
        // Onsezi muhuru inis noktasini oldugu yere civiler.
        if (Machine.CanTrack(now) && !IsSealed)
        {
            Vector2 aim = LeapAimPoint();
            leapTrack = Vector2.MoveTowards(leapTrack, aim, LeapTrackSpeed * Time.deltaTime);
            leapTarget = LeapReachable(leapTrack);
            if (leapAnchor != null) leapAnchor.position = leapTarget;
            ThreatBridge.SetAreaCircle(CurrentThreatId, leapTarget, move.reach);
        }
        float p = Machine.Progress01(now);
        if (p < move.commitAt01) return;
        if (!leapAirborne)
        {
            leapAirborne = true;
            leapFrom = transform.position;
            Motor.Halt(); // senaryolu sicrama: yuruyus hizi sifirlanir, sicrama MovePosition ile tasinir
        }
        // Sicrama surerken yuruyus motoru hiz yazmaz (MovePosition ile kavga etmesin).
        Motor.Yield();
        // Sicrama kalan uyari suresinde hedefe varir (uyari kisalmaz; boss uyari biterken iner).
        float k = Mathf.Clamp01((p - move.commitAt01) / Mathf.Max(0.01f, 1f - move.commitAt01));
        Vector2 pos = Vector2.Lerp(leapFrom, leapTarget, k);
        if (rb != null) rb.MovePosition(pos); else transform.position = pos;
    }

    // ═══════════ Taahhut ═══════════

    protected override float CommitLungeDistance(AttackDefinition move)
    {
        string key = EnemyMoveLibrary.StripSuffix(move.id);
        if (key == "shadow_dash")
            return shadowDashDistance; // uyari cizilirken sabitlendi (oyuncunun sonraki hareketi mesafeyi degistirmez)
        return move.lungeDistance;
    }

    protected override Vector2 CommitLungeDirection(AttackDefinition move)
    {
        string key = EnemyMoveLibrary.StripSuffix(move.id);
        if (key == "echo_dash") return echoDashDir;
        // V3 P8: siyrilma (Adim) ve geri adim tabanin yolundan (tepkisel yanal yon / nisana gore aci).
        return base.CommitLungeDirection(move);
    }

    protected override float MoveDamage(AttackDefinition move)
    {
        return GetEffectiveContactDamage(10f) * Mathf.Max(0f, move.damageMultiplier) * contactDamageMultiplier;
    }

    protected override void ExecuteCommit(AttackDefinition move)
    {
        string key = EnemyMoveLibrary.StripSuffix(move.id);
        switch (key)
        {
            case "bullets": FireRing(); return;
            case "fan":
            {
                EnemyMoveLibrary.BossMoveSpec s;
                FireFan(TrySpec(move.id, out s) ? Mathf.Max(1, s.count) : 3, move.arcDegrees);
                return;
            }
            case "ground_slam": StrikeArea(transform.position, move.reach, move); return;
            case "leap":
                Motor.Yield(); // inis karesi: yuruyus motoru MovePosition ile kavga etmez
                if (rb != null) rb.MovePosition(leapTarget); else transform.position = leapTarget;
                StrikeArea(leapTarget, move.reach, move);
                DestroyLeapAnchor();
                return;
            case "summon": SpawnSummons(move.id); return;
            case "sidestep": return; // V3 P8: gorunur siyrilma; dokunulmazlik yok (kacinma yalniz konumla)
            case "shadow_dash": BeginShadowPass(); return;
            case "guard":
            case "blood_stance":
            case "echo_dash":
                return;
        }
        base.ExecuteCommit(move); // atilmali bicak vuruslari: savurus atilmayla birlikte, hamlenin tehdit kimligiyle
    }

    protected override void OnCommitTick(AttackDefinition move, float now)
    {
        string key = EnemyMoveLibrary.StripSuffix(move.id);
        if (key == "guard")
        {
            // Gard durusu yana gecilebilen bir durustur (inceleme 5, madde 7): gorunen bakis ve gard yayi AYNI kaynaktan,
            // taahhutte donan nisandan (GetDefenseForward = Aim). Durus boyunca ikisi de oyuncuyu izlemez.
            ApplyFacing(transform.position.x + Aim.x);
            if (guardCounterPending && guardActive)
            {
                guardCounterPending = false;
                guardActive = false;
                Enqueue("guard_counter" + EnemyMoveLibrary.SuffixOf(move.id));
                FinishActiveEarly();
            }
            else if (!guardActive) FinishActiveEarly(); // gard kirildi
            return;
        }
        if (key == "shadow_dash" && !shadowHit && PlayerTransform != null && shadowPlayerCollider != null)
        {
            // Temas bu karenin katettigi parcaya gore (kare hizindan bagimsiz): dusuk kare hizinda hizli atilma oyuncunun
            // ustunden atlayip "iskalamaz", yuksek kare hizinda da fazladan temas olmaz (tek darbe).
            Vector2 cur = transform.position;
            Vector2 pp = PlayerTransform.position;
            bool touched = SweepContact.PointSegmentDistance(pp.x, pp.y, shadowPrevPos.x, shadowPrevPos.y, cur.x, cur.y) < 0.9f;
            shadowPrevPos = cur;
            if (touched)
            {
                shadowHit = true;
                EnemyPlayerHitUtility.ApplyMeleeHit(this, shadowPlayerCollider, transform.position, MoveDamage(move), !move.parryable, CurrentThreatId);
            }
        }
    }

    protected override void OnMoveRecover(AttackDefinition move)
    {
        string key = EnemyMoveLibrary.StripSuffix(move.id);
        switch (key)
        {
            case "shadow_dash": RestoreShadowCollisions(); break;
            case "guard": guardActive = false; break;
            case "blood_stance":
                bloodStanceActive = false;
                // Emilen hasar bir sonraki saldiriyi guclendirir, hemen saldirir (yine tam uyariyla).
                if (bloodAbsorbed > 0f) Enqueue("blood_lunge" + EnemyMoveLibrary.SuffixOf(move.id));
                break;
            case "blood_lunge": contactDamageMultiplier = 1f; break;
        }
    }

    protected override void OnMoveFinished(AttackDefinition move)
    {
        float now = Time.time;
        AnvilBlowFinished(move); // Ors: darbe sonucu ve zincir sonu
        if (sequence.Count > 0)
        {
            sequenceClock.Touch(now); // adim bitti: siradaki adim bu andan itibaren olculur
            return;
        }
        BossStepOutcome outcome = move != null && move.IsAttack ? StepOutcome(now) : BossStepOutcome.None;
        // V3 P8 dallanan zincir: siradaki adim onceki adimin gorunur sonucuna gore (taahhut edilen adim degismez).
        if (chainFamily != null && IsChainMove(move))
        {
            string next = ResolveChainNext(now, outcome);
            if (next != null && Enqueue(next)) return;
            // Zincir bitti (kisa bitiris, cekilme): cizelgedeki planli adimlar duser (kimseyi bosuna bekletmesin).
            CombatDirector.CancelStrikesFor(this, false); // zinciri boss bitirdi: inmis son adim Parry'lenmis sayilmaz
            chainFamily = null;
        }
        // Dizi bitti: profilin dinlenmesi (faz carpani, ayna ritim kirici duzensizligi). Bekleme olcekleri gecerli; uyari degil.
        string lead = sequenceLeadId ?? move.id;
        sequenceLeadId = null;
        float rest = RestAfter(lead);
        if (lead != "sidestep") restUntil = now + rest;
        DelayNextDecision(rest);
        // V3 P8 acik durum: saldiri (zincir) bitince kisa pencere aktif savunma yok; iska daha uzun acik birakir.
        if (move != null && move.IsAttack && !stepRanged)
        {
            bool whiffed = outcome == BossStepOutcome.Whiffed;
            openUntil = now + BossStateRules.OpenWindow(whiffed, CurrentPhase.openWindowScale, BossR);
            if (whiffed)
                CombatCallout.Show(CalloutCatalog.BossOpening, transform.position + Vector3.up * 2.2f);
        }
    }

    private float restUntil;

    private float RestAfter(string leadId)
    {
        if (leadId == "sidestep") return Mathf.Max(0f, restUntil - Time.time); // Adim oncesi kalan dinlenme
        EnemyMoveLibrary.BossMoveSpec s;
        float rest = TrySpec(leadId, out s) ? s.recovery : 0.6f;
        if (profile == null)
        {
            // Eski profilsiz bekleme: T2+ hizli tempoda kisalir (yalniz bekleme).
            bool fast = TempoManager.Instance != null && TempoManager.Instance.CurrentTier >= TempoManager.TempoTier.T2;
            if (fast) rest *= EnemyMoveLibrary.StripSuffix(leadId) == "bullets" ? 0.6f : 0.8f;
            return Mathf.Max(0.05f, rest);
        }
        rest *= Mathf.Max(0.05f, CurrentPhase.cooldownMultiplier > 0f ? CurrentPhase.cooldownMultiplier : 1f);
        if (profile.isMirror && mirrorReport != null) rest += Roll01() * 0.4f * mirrorReport.antiRhythm;
        return GetEffectiveCooldownDuration(Mathf.Max(0.1f, rest));
    }

    protected override void OnMoveInterrupted(AttackDefinition move, bool feint)
    {
        string key = EnemyMoveLibrary.StripSuffix(move.id);
        if (feint && key == "delayed")
        {
            // Gecikmeli vurus: uyari bitti, vurmadi; duraksar ve yeniden (tam, adil) uyariyla vurur.
            ClearSequence();
            sequenceLeadId = move.id;
            Enqueue("delayed_strike" + EnemyMoveLibrary.SuffixOf(move.id));
            DelayNextDecision(DelayedStrikePause);
            return;
        }
        AnvilInterrupted();
        ClearSequence();
        ResetProfileMoveState();
        DelayNextDecision(0.5f); // kendine gelis
    }

    /// <summary>Kesinti/faz gecisi: gecici durumlar temizlenir.</summary>
    private void ResetProfileMoveState()
    {
        guardActive = false;
        guardCounterPending = false;
        bloodStanceActive = false;
        contactDamageMultiplier = 1f;
        leapAirborne = false;
        RestoreShadowCollisions();
        DestroyLeapAnchor();
    }

    /// <summary>Gard durusunda: emilen darbe karsilik hazirlar, kirilma durusu bitirir (gard sayaci kurali).</summary>
    protected override void OnHitResolved(EnemyDamageResult result)
    {
        if (!guardActive || result.isSecondary) return;
        if (result.guardBroke)
        {
            guardActive = false;
            Tell("GARD KIRILDI!");
            return;
        }
        if (result.guardApplied)
        {
            guardBlocks++;
            guardCounterPending = true;
            Tell("BLOK");
        }
    }

    /// <summary>Boss gardi: gard sayaci kapasitesi; yalniz Gard durusunda kalkik.</summary>
    public override EnemyGuardProfile DefaultGuardProfile => new EnemyGuardProfile
    {
        capacity = 110f, arcDegrees = 170f, healthReduction = 0.85f, guardDamageMultiplier = 1.2f, regenDelay = 1.2f, regenPerSecond = 40f
    };

    public override bool IsDefenseGuardActive => guardActive;

    // ═══════════ Etkiler ═══════════

    // Halka ve yelpaze: hazirlikta acilan TEK hamle kaydi (TelegraphProjectileMove). Her mermi kimligini ondan turetir (ortak
    // kok, hamlenin savunma kurallari); atesten sonra hamle kaydi kapanir, temaslari mermiler tasir (inceleme 5, madde 4).
    /// <summary>
    /// Onsezi bosluk izleri: halka/yelpaze hazirligi suruyorsa merminin cikacagi yon listesi (halkada sabit acilar,
    /// yelpazede o anki nisan), cikis noktasi ve atisa kalan sure.
    /// </summary>
    public bool TryForeseeVolley(System.Collections.Generic.List<Vector2> directions, out Vector2 origin, out float secondsUntilShot)
    {
        origin = firePoint != null ? (Vector2)firePoint.position : (Vector2)transform.position;
        secondsUntilShot = -1f;
        directions.Clear();
        AttackDefinition m = Machine.Move;
        if (IsDying || m == null || Machine.State != EnemyBrainState.Prepare || projectilePrefab == null) return false;
        string key = EnemyMoveLibrary.StripSuffix(m.id);
        if (key == "bullets")
        {
            int n = Mathf.Max(1, bulletBurstCount);
            for (int i = 0; i < n; i++)
            {
                float a = 360f / n * i * Mathf.Deg2Rad;
                directions.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
            }
        }
        else if (key == "fan")
        {
            int count = TrySpec(m.id, out EnemyMoveLibrary.BossMoveSpec s) ? Mathf.Max(1, s.count) : 3;
            float baseAngle = Mathf.Atan2(Aim.y, Aim.x) * Mathf.Rad2Deg;
            for (int i = 0; i < count; i++)
            {
                float a = (count == 1 ? baseAngle : baseAngle - m.arcDegrees * 0.5f + m.arcDegrees * i / (count - 1)) * Mathf.Deg2Rad;
                directions.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
            }
        }
        else return false;
        secondsUntilShot = Machine.StateEnd - Time.time;
        return true;
    }

    private void FireRing()
    {
        if (projectilePrefab == null || firePoint == null) { Debug.LogWarning("Boss Projectile Prefab eksik!"); return; }
        int moveThreat = CurrentThreatId;
        int n = Mathf.Max(1, bulletBurstCount);
        float step = 360f / n;
        for (int i = 0; i < n; i++)
        {
            float a = step * i;
            Vector2 dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
            GameObject proj = Instantiate(projectilePrefab, firePoint.position, Quaternion.Euler(0, 0, a));
            LaunchBolt(proj, dir, moveThreat);
        }
        CloseMoveRecord(moveThreat);
    }

    // Yelpaze yonu taahhut anindaki donuk nisandir.
    private void FireFan(int count, float spread)
    {
        if (projectilePrefab == null) return;
        int moveThreat = CurrentThreatId;
        Vector3 origin = firePoint != null ? firePoint.position : transform.position;
        float baseAngle = Mathf.Atan2(Aim.y, Aim.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            float a = count == 1 ? baseAngle : baseAngle - spread * 0.5f + spread * i / (count - 1);
            Vector2 dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
            GameObject proj = Instantiate(projectilePrefab, origin, Quaternion.Euler(0, 0, a));
            LaunchBolt(proj, dir, moveThreat);
        }
        CloseMoveRecord(moveThreat);
        AudioManager.Play(AudioEventId.EnemyBossBulletBurst, gameObject);
    }

    private void LaunchBolt(GameObject proj, Vector2 dir, int moveThreat)
    {
        BossProjectile bp = proj != null ? proj.GetComponent<BossProjectile>() : null;
        if (bp == null) return;
        bp.FireForMove(dir, gameObject, moveThreat);
        liveBolts.RemoveAll(b => b == null);
        liveBolts.Add(bp);
    }

    // Hamle kaydi kimsenin temasi degil: mermiler cikinca kapanir (kok mermilerde yasar; odul tasimaz).
    private static void CloseMoveRecord(int moveThreat)
    {
        if (moveThreat != 0) CombatCore.Threats.Expire(moveThreat, CombatCore.Now);
    }

    /// <summary>
    /// Ucan, saptirilmamis mermiler soner (inceleme 5, madde 4 karari): boss olunce ve faz gecisinde. Sersemlemede/parry
    /// tepkisinde ucmaya devam ederler (firlatilmis mermi kendi yasam dongusune aittir; ThreatLedger.ExpireOwner).
    /// </summary>
    private void DissipateBolts()
    {
        for (int i = 0; i < liveBolts.Count; i++)
            if (liveBolts[i] != null) liveBolts[i].Dissipate();
        liveBolts.Clear();
    }

    /// <summary>Alan vurusu: oyuncu yaricap icindeyse alan yolundan (parry/carpisma yok, yalniz kacinma) hamlenin kimligiyle.</summary>
    private void StrikeArea(Vector2 center, float radius, AttackDefinition move)
    {
        ImpactDirector.Jolt(4.5f, 0.2f);
        ThreatBridge.MarkActive(CurrentThreatId); // vurus indi (oyuncu disarida olsa da)
        if (PlayerTransform == null || Vector2.Distance(center, PlayerTransform.position) > radius + 0.3f) return;
        Collider2D col = PlayerTransform.GetComponent<Collider2D>();
        if (col == null) return;
        EnemyPlayerHitUtility.ApplyAreaHit(this, col, MoveDamage(move), CurrentThreatId);
    }

    private void SpawnSummons(string moveId)
    {
        BossMoveEntry e;
        if (!entryById.TryGetValue(moveId, out e) || e.summon == null || e.summon.prefab == null) return;
        Vector2 origin = transform.position;
        float clearance = SummonClearance(e.summon.prefab);
        // V3 P8: boss basina ve oda basina canli siniri asmaz (kapasite).
        int allowed = SummonsAllowed(e);
        if (allowed <= 0) return;
        List<SummonPlacement.Spot> spots = SummonPlacement.Plan(allowed, clearance, Roll01, s => IsSummonSpotOpen(origin, s, clearance));
        for (int i = 0; i < spots.Count; i++)
        {
            GameObject go = Instantiate(e.summon.prefab, origin + new Vector2(spots[i].x, spots[i].y), Quaternion.identity);
            EnemyBase eb = go.GetComponent<EnemyBase>();
            if (eb == null) continue;
            eb.enemyData = e.summon;
            eb.SetSuppressDeathRewards(true);
            summons.Add(eb);
        }
    }

    /// <summary>Su an cagrilacak en az bir gecerli yer var mi (yoksa hamle secilmez, bekleme suresi de harcanmaz).</summary>
    private bool HasSummonSpot(string moveId, GameObject prefab)
    {
        if (summonSpotFrame == Time.frameCount && summonSpotMoveId == moveId) return summonSpotOpen;
        Vector2 origin = transform.position;
        float clearance = SummonClearance(prefab);
        summonSpotFrame = Time.frameCount;
        summonSpotMoveId = moveId;
        summonSpotOpen = SummonPlacement.AnyOpen(s => IsSummonSpotOpen(origin, s, clearance));
        return summonSpotOpen;
    }

    /// <summary>
    /// Dogma noktasi odanin icinde mi: bossa kadar arada sabit engel yok (duvarin arkasi ve oda disi elenir) ve govde
    /// duvara girmeden sigiyor.
    /// </summary>
    private bool IsSummonSpotOpen(Vector2 origin, SummonPlacement.Spot spot, float clearance)
    {
        Vector2 p = origin + new Vector2(spot.x, spot.y);
        // V3 P8: nokta oda geometrisinin icinde (RoomManager; bilinmiyorsa yalniz engel/gorus kontrolu).
        if (RoomManager.Instance != null && !RoomManager.Instance.ContainsGameplayPoint(p, clearance)) return false;
        return EnemyLineOfSightUtility.IsClearOfFixedObstacles(p, clearance, transform)
            && EnemyLineOfSightUtility.HasSolidLineOfSight(origin, p, null, transform);
    }

    /// <summary>
    /// V3 P8 (tasarim 6.2): simdi kac destekci cagrilabilir. Boss basina canli siniri (girdi x2, eski kural) ve oda
    /// kapasitesi (canli dusman, BossRules.summonRoomCap; boss dahil).
    /// </summary>
    private int SummonsAllowed(BossMoveEntry e)
    {
        int requested = Mathf.Max(1, e.count);
        int live = CountLiveSummons();
        int room = 0;
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; i < all.Count; i++)
            if (all[i] != null && !all[i].IsDying) room++;
        return BossSummonRules.Allowed(requested, live, requested * 2, room, Mathf.Max(1, BossR.summonRoomCap));
    }

    /// <summary>Cagrilan govdenin cevreleyen yaricapi (kutunun yari kosegeni).</summary>
    private static float SummonClearance(GameObject prefab)
    {
        BoxCollider2D box = prefab.GetComponent<BoxCollider2D>();
        if (box == null) return 0.75f;
        Vector2 scale = prefab.transform.lossyScale;
        return Mathf.Max(0.1f, Vector2.Scale(box.size, scale).magnitude * 0.5f + Vector2.Scale(box.offset, scale).magnitude);
    }

    private int CountLiveSummons()
    {
        int before = summons.Count;
        summons.RemoveAll(s => s == null || s.IsDying);
        // V3 P8 faz tetigi: yenilen destekciler (boss olumunde KillSummons sayilmaz; liste orada bosaltilir).
        if (!dead) phaseSummonsDefeated += before - summons.Count;
        return summons.Count;
    }

    private void KillSummons()
    {
        foreach (EnemyBase s in summons)
        {
            if (s == null || s.IsDying) continue;
            s.SetSuppressDeathRewards(true);
            s.TakeDamage(999999f);
        }
        summons.Clear();
    }

    // Golge atilmasi: oyuncunun icinden gecer (yalniz etkin evrede carpisma kapali), temasta bir kez vurur.
    private void BeginShadowPass()
    {
        shadowHit = false;
        shadowPrevPos = transform.position;
        ThreatBridge.MarkActive(CurrentThreatId);
        shadowPlayerCollider = PlayerTransform != null ? PlayerTransform.GetComponent<Collider2D>() : null;
        if (shadowPlayerCollider == null) return;
        shadowOwnColliders = GetComponentsInChildren<Collider2D>();
        foreach (Collider2D c in shadowOwnColliders)
            if (c != null && !c.isTrigger) Physics2D.IgnoreCollision(c, shadowPlayerCollider, true);
        shadowCollisionIgnored = true;
    }

    private void RestoreShadowCollisions()
    {
        if (!shadowCollisionIgnored) return;
        shadowCollisionIgnored = false;
        if (shadowPlayerCollider == null || shadowOwnColliders == null) return;
        foreach (Collider2D c in shadowOwnColliders)
            if (c != null) Physics2D.IgnoreCollision(c, shadowPlayerCollider, false);
    }

    private void EnsureLeapAnchor()
    {
        if (leapAnchor != null) return;
        leapAnchor = new GameObject("BossLeapTarget").transform;
    }

    private void DestroyLeapAnchor()
    {
        if (leapAnchor != null) Destroy(leapAnchor.gameObject);
        leapAnchor = null;
    }

    // ═══════════ Profil durumu ═══════════

    /// <summary>
    /// TakeDamage oncesi profil durumu: Kanli Kabul durusu (gorunur durus) yarisini emer. V3 P8: Insan golgesinin Adim
    /// dokunulmazligi kaldirildi (tasarim 6.4 "rastgele dokunulmazlik yok"); Adim ritim okumasiyla gorunur siyrilmadir.
    /// Donus her zaman false (hasar islenir).
    /// </summary>
    private bool TryProfileIntercept(ref float damageAmount)
    {
        if (profile == null) return false;
        if (bloodStanceActive)
        {
            float absorbed = damageAmount * 0.5f;
            bloodAbsorbed += absorbed;
            damageAmount -= absorbed;
        }
        return false;
    }
}
