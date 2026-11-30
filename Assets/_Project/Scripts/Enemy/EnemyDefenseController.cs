using System;
using UnityEngine;

/// <summary>
/// Dusmanin uc kaynagi (belge 10.4): Can, Gard, Denge. Butun hasar EnemyDamagePayload olarak buradan gecer.
///  - Gard (GuardMeter): yalniz gardi olan turlerde. Gard kalkikken on yaydan gelen darbe canin cogunu keser ve gard
///    sayacindan duser; gard dengeyi korur. Gard kirilinca aktif savunma bir sure acik kalir (sendeleme sart degil).
///  - Denge (stability): sendeleme / kirilma kaynagi; eski davranis.
///  - Gard kirma (ezici carpisma, gard kiran Vurgu): gard sayacini kirar; gardsiz hedefte azami dengenin bir orani olur
///    (eski "1000 denge hasari" sabiti yerine). Yalniz payload.breaksGuard bayragi gard kirar.
///  - Kirilma olgulari (GuardBroken / BalanceBroken) her kirilma icin tam bir kez: oyuncunun dogrudan vurusunda
///    (payload.breakFactsByCaller) PlayerCombat ikisini de yayimlar, diger kaynaklarda burasi yayimlar.
///  - Boss/elit: ardisik kirilma arasi en az sure ve gard yeniden kirma kilidi (devamli sersemletme / gard kilidi yok).
/// </summary>
[DisallowMultipleComponent]
public class EnemyDefenseController : MonoBehaviour
{
    private static readonly EnemyDefenseSettings FallbackSettings = new EnemyDefenseSettings();

    private EnemyBase owner;
    private EnemyOverheadMeter debugMeter;
    private float currentStability;
    private float maxStability;
    private float brokenTimer;
    private float lastStabilityDamageTime = -999f;
    private bool initialized;
    private bool isGuarding;
    private bool armorActive;

    private GuardMeter guard;
    private EnemyGuardProfile guardProfile;
    private bool guardWasBroken;
    private BreakLimiter balanceLimiter = new BreakLimiter(0f);
    // V3 P8 cifte kirilma (gard + denge birlikte): aciklik arasi en az sure (tekrar kontrol siniri).
    private BreakLimiter doubleLimiter = new BreakLimiter(0f);

    /// <summary>V3 P8: cifte kirilma sayisi (boss faz tetigi okur).</summary>
    public int DoubleBreakCount { get; private set; }
    /// <summary>V3 P8: cifte kirilma acikliginin bitisi (Time.time; yoksa negatif sonsuz).</summary>
    public float DoubleBreakOpenUntil { get; private set; } = float.NegativeInfinity;
    public bool InDoubleBreakOpening => Time.time < DoubleBreakOpenUntil;

    public float CurrentStability => currentStability;
    public float MaxStability => maxStability;
    public bool IsBroken { get; private set; }
    /// <summary>Gard su an kalkik ve calisiyor (kirik degil).</summary>
    public bool IsGuarding => (isGuarding || (owner != null && owner.IsDefenseGuardActive)) && HasGuard && !guard.Broken && !IsBroken;
    public bool ArmorActive => armorActive;
    public float LastStabilityDamageTime => lastStabilityDamageTime;
    public bool HasGuard => guard != null && guard.HasGuard;
    public bool IsGuardBroken => guard != null && guard.Broken;
    public float GuardFill01 => guard != null ? guard.Fill01 : 0f;
    public GuardMeter Guard => guard;

    public event Action<EnemyDamageResult> OnDamageResolved;
    public event Action<EnemyDamageResult> OnBrokenStarted;
    public event Action<EnemyDamageResult> OnBrokenEnded;
    /// <summary>Gard kirildi (aktif savunma acildi).</summary>
    public event Action<EnemyDamageResult> OnGuardBroken;
    /// <summary>Gard toparlandi.</summary>
    public event Action OnGuardRecovered;

    public void Initialize(EnemyBase target)
    {
        owner = target != null ? target : GetComponent<EnemyBase>();
        RefreshFromOwnerData(true);
        initialized = true;
    }

    private void Awake()
    {
        if (owner == null)
            owner = GetComponent<EnemyBase>();
    }

    private void Update()
    {
        if (!initialized && owner != null)
            Initialize(owner);

        EnemyDefenseSettings settings = GetSettings();
        if (IsBroken)
        {
            brokenTimer -= Time.deltaTime;
            if (brokenTimer <= 0f)
                EndBroken(settings);
        }
        else if (settings.stabilityRecoveryMode == EnemyStabilityRecoveryMode.DelayedRegeneration ||
                 settings.stabilityRecoveryMode == EnemyStabilityRecoveryMode.PartialAfterBrokenThenRegenerate)
        {
            if (Time.time - lastStabilityDamageTime >= Mathf.Max(0f, settings.stabilityRecoveryDelay))
            {
                currentStability = Mathf.MoveTowards(
                    currentStability,
                    maxStability,
                    Mathf.Max(0f, settings.stabilityRecoveryRate) * PerkHooks.EnemyBalanceRegenMult(owner) * Time.deltaTime);
            }
        }

        if (guard != null)
        {
            // Perk kancasi (Tahakkum): gard yenilenmesi yavaslayabilir (0.25..1; kirilma ve yeniden kirma kilidi degismez).
            guard.RegenMultiplier = PerkHooks.EnemyGuardRegenMult(owner);
            guard.Tick(Time.time);
            if (guardWasBroken && !guard.Broken)
            {
                guardWasBroken = false;
                OnGuardRecovered?.Invoke();
                owner?.HandleGuardRecovered();
            }
        }

        RefreshDebugMeter(settings);
    }

    public void RefreshFromOwnerData(bool resetStability)
    {
        EnemyCombatClass combatClass = owner != null ? owner.CombatClass : EnemyCombatClass.Normal;
        EnemyDefenseSettings settings = GetSettings();
        float oldMax = maxStability;
        maxStability = ResolveMaxStability(settings, combatClass);
        armorActive = settings.hasArmor;

        if (resetStability || oldMax <= 0f)
            currentStability = maxStability;
        else
            currentStability = Mathf.Clamp(currentStability * (maxStability / oldMax), 0f, maxStability);

        RefreshGuard(settings, combatClass, resetStability);
        CombatRulesSO rules = CombatRules.Asset;
        balanceLimiter.MinGapSeconds = Mathf.Max(0f, rules.ByClass(rules.balanceBreakGapByClass, combatClass, 0f));
        doubleLimiter.MinGapSeconds = Mathf.Max(0f, DoubleBreak.ByClass(DoubleTuning.gapByClass, (int)combatClass, 0f));
    }

    private static DoubleBreakTuning DoubleTuning => CombatCore.Rules.enemy.doubleBreak ?? new DoubleBreakTuning();

    /// <summary>
    /// V3 P8 cifte kirilma (tasarim 3.4 "ikisinin birlikte kirilmasi buyuk aciklik"): bu kirilma digerinin suren kirikligiyla
    /// ya da ayni darbeyle birlesti mi. Birlestiyse denge kirikligi aciklik suresine uzar, sahibi acikligi alir
    /// (EnemyBase.HandleDoubleBreak) ve DoubleBreak olgusu (ikincil, odulsuz) yayimlanir. Aciklik arasi sinif suresi dolmadan
    /// gelen ikinci birlesim olagan kirilma olarak kalir (tekrar kontrol siniri).
    /// </summary>
    private bool NoteBreaks(bool guardBrokeNow, bool balanceBrokeNow, bool guardBrokenBefore, bool balanceBrokenBefore)
    {
        if (!DoubleBreak.Detect(guardBrokeNow, balanceBrokeNow, guardBrokenBefore, balanceBrokenBefore)) return false;
        float now = Time.time;
        if (!doubleLimiter.CanBreak(now)) return false;
        EnemyCombatClass combatClass = owner != null ? owner.CombatClass : EnemyCombatClass.Normal;
        float opening = Mathf.Max(0.1f, DoubleBreak.ByClass(DoubleTuning.openingByClass, (int)combatClass, 1.6f));
        doubleLimiter.NoteBreakStarted();
        doubleLimiter.NoteBreakEnded(now + opening);
        if (IsBroken) brokenTimer = Mathf.Max(brokenTimer, opening);
        DoubleBreakOpenUntil = now + opening;
        DoubleBreakCount++;
        PublishDoubleBreak(opening);
        if (owner != null)
        {
            EnemyStateFeedback.EnsureFor(owner.gameObject)?.ShowState(EnemyStateFeedbackType.Broken, opening);
            if (DamagePopupManager.Instance != null)
                DamagePopupManager.Instance.CreateText(owner.transform.position + Vector3.up * 2f, "ÇİFTE KIRILMA!", new Color(1f, 0.25f, 0.2f), 8.5f);
            owner.HandleDoubleBreak(opening);
        }
        return true;
    }

    private void PublishDoubleBreak(float opening)
    {
        if (owner == null) return;
        CombatFact parent = CombatCore.Facts.Primary(CombatFactKind.BalanceBroken, CombatCore.Facts.NewRoot(), CombatCore.Now);
        parent.enemyId = ThreatBridge.EntityId(owner);
        parent.quality = ThreatBridge.QualityOf(owner);
        parent.subject = owner;
        parent.defenseOutcome = true;
        CombatFact f = CombatFactBus.Child(parent, CombatFactKind.DoubleBreak);
        f.magnitude = opening;
        CombatCore.Facts.Publish(f);
    }

    private void RefreshGuard(EnemyDefenseSettings settings, EnemyCombatClass combatClass, bool reset)
    {
        guardProfile = ResolveGuardProfile(settings);
        float capacity = guardProfile.capacity * ResolveClassGuardMultiplier(combatClass);
        if (capacity <= 0f)
        {
            guard = null;
            return;
        }

        CombatRulesSO rules = CombatRules.Asset;
        if (guard == null || reset)
            guard = new GuardMeter(capacity);
        else
            guard.Resize(capacity);
        guard.RegenDelay = guardProfile.regenDelay > 0f ? guardProfile.regenDelay : 1.5f;
        guard.RegenPerSecond = guardProfile.regenPerSecond > 0f ? guardProfile.regenPerSecond : Mathf.Max(8f, capacity * 0.25f);
        guard.BrokenSeconds = Mathf.Max(0.2f, rules.ByClass(rules.guardBrokenSecondsByClass, combatClass, 1.3f));
        guard.RebreakLockSeconds = Mathf.Max(0f, rules.ByClass(rules.guardRebreakLockByClass, combatClass, 0f));
    }

    /// <summary>Asset'te guardMax doluysa asset; yoksa dusman turunun kod varsayilani; eski hasGuard bayragi icin can tabanli.</summary>
    private EnemyGuardProfile ResolveGuardProfile(EnemyDefenseSettings settings)
    {
        EnemyGuardProfile fromOwner = owner != null ? owner.DefaultGuardProfile : default;
        if (settings.guardMax > 0f)
        {
            return new EnemyGuardProfile
            {
                capacity = settings.guardMax,
                arcDegrees = settings.guardArcAngle,
                healthReduction = settings.guardDamageReduction,
                guardDamageMultiplier = settings.guardStabilityMultiplier,
                regenDelay = fromOwner.regenDelay,
                regenPerSecond = fromOwner.regenPerSecond
            };
        }

        if (fromOwner.HasGuard)
            return fromOwner;

        if (settings.hasGuard)
        {
            float hp = owner != null && owner.enemyData != null ? owner.enemyData.maxHealth : 100f;
            return new EnemyGuardProfile
            {
                capacity = Mathf.Max(20f, hp * 0.5f),
                arcDegrees = settings.guardArcAngle,
                healthReduction = settings.guardDamageReduction,
                guardDamageMultiplier = settings.guardStabilityMultiplier
            };
        }

        return default;
    }

    public void SetGuarding(bool active)
    {
        isGuarding = active;
    }

    public void SetArmorActive(bool active)
    {
        armorActive = active;
    }

    /// <summary>Gardi zorla kirar (parry'nin gard kiran tepkisi gibi). Kirildiysa true.</summary>
    public bool ForceGuardBreak() { return ForceGuardBreak(false); }

    /// <summary>
    /// Gardi zorla kirar. defenseOutcome: kirilma oyuncunun savunmasinin urunu (Perfect Parry): olgu birincildir (XP) ama
    /// Savunma Butcesini ilerleme olarak yenilemez.
    /// </summary>
    public bool ForceGuardBreak(bool defenseOutcome)
    {
        if (!HasGuard) return false;
        if (!guard.Break(Time.time)) return false;
        guardWasBroken = true;
        EnemyDamageResult r = new EnemyDamageResult
        {
            targetClass = owner != null ? owner.CombatClass : EnemyCombatClass.Normal,
            guardBroke = true, guardApplied = true, didBreak = true, guardFill01 = 0f,
            currentStability = currentStability, maxStability = maxStability
        };
        OnGuardBroken?.Invoke(r);
        owner?.HandleGuardBroken(r);
        // V3 P9: zorla kirma yalniz Parry tepkisinden gelir: savunma urunu ise Parry baskisi kirilmasidir (pressureBreak).
        PublishBreakFact(CombatFactKind.GuardBroken, 0f, defenseOutcome, defenseOutcome);
        ShowGuardBrokenFeedback();
        NoteBreaks(true, false, false, IsBroken);
        return true;
    }

    /// <summary>
    /// V3 P4: oyuncunun Parry'sinin gard baskisi (tasarim 4.1 "normal Parry gard baskisi"). Gardi olan hedefte gard sayacina
    /// islenir (kirilabilir); gardsiz ya da gardi zaten kirik hedefte guardlessBalanceFactor oraninda dengeye gecer (denge de
    /// kirilabilir). Kirilma olgulari savunma urunu olarak yayimlanir. Gard kirildiysa true; denge kirildiysa balanceBroke.
    /// </summary>
    public bool ApplyParryPressure(float guardDamage, float guardlessBalanceFactor, out bool balanceBroke)
    {
        balanceBroke = false;
        if (!initialized && owner != null) Initialize(owner);
        if (guardDamage <= 0f) return false;
        float now = Time.time;
        EnemyDefenseSettings settings = GetSettings();
        EnemyCombatClass combatClass = owner != null ? owner.CombatClass : EnemyCombatClass.Normal;
        if (HasGuard && !guard.Broken)
        {
            bool broke = guard.Absorb(guardDamage, now);
            if (!broke)
            {
                if (DamagePopupManager.Instance != null && owner != null)
                    DamagePopupManager.Instance.CreateText(owner.transform.position + Vector3.up * 1.25f, "GARD " + Mathf.RoundToInt(GuardFill01 * 100f) + "%", Color.cyan, 5f);
                return false;
            }
            guardWasBroken = true;
            EnemyDamageResult gr = new EnemyDamageResult
            {
                targetClass = combatClass, guardBroke = true, guardApplied = true, didBreak = true, guardFill01 = 0f,
                appliedGuardDamage = guardDamage, currentStability = currentStability, maxStability = maxStability
            };
            OnGuardBroken?.Invoke(gr);
            owner?.HandleGuardBroken(gr);
            // V3 P9: Parry baskisinin kirilmasi savunma urunudur (pressureBreak): Savunma Butcesi azaltilmis, rakip basi
            // sinirli ilerleme sayar; normal kirilma ilerlemesi vermez.
            PublishBreakFact(CombatFactKind.GuardBroken, guardDamage, true, true);
            ShowGuardBrokenFeedback();
            NoteBreaks(true, false, false, IsBroken);
            return true;
        }

        if (IsBroken || maxStability <= 0f) return false;
        bool guardBrokenBefore = guard != null && guard.Broken;
        float st = guardDamage * Mathf.Max(0f, guardlessBalanceFactor) * Mathf.Max(0f, settings.stabilityDamageTakenMultiplier)
                   * ResolveClassStabilityDamageTakenMultiplier(combatClass);
        if (st <= 0f) return false;
        float next = currentStability - st;
        if (next <= 0f && !balanceLimiter.CanBreak(now))
            next = Mathf.Max(next, Mathf.Min(currentStability, maxStability * 0.05f));
        currentStability = Mathf.Max(0f, next);
        lastStabilityDamageTime = now;
        if (currentStability > 0f) return false;
        EnemyDamageResult br = new EnemyDamageResult
        {
            targetClass = combatClass, specialDefenseType = settings.specialDefenseType, didBreak = true, balanceBroke = true,
            appliedStabilityDamage = st, currentStability = 0f, maxStability = maxStability
        };
        StartBroken(settings, combatClass, ref br);
        PublishBreakFact(CombatFactKind.BalanceBroken, st, true, true);
        EmitFeedback(settings, br);
        balanceBroke = true;
        NoteBreaks(false, true, guardBrokenBefore, false);
        return false;
    }

    public EnemyDamageResult ResolveDamage(EnemyDamagePayload payload)
    {
        if (!initialized)
            Initialize(owner);

        EnemyDefenseSettings settings = GetSettings();
        CombatRulesSO rules = CombatRules.Asset;
        EnemyCombatClass combatClass = owner != null ? owner.CombatClass : EnemyCombatClass.Normal;
        float now = Time.time;
        float healthDamage = Mathf.Max(0f, payload.healthDamage);
        float stabilityDamage = payload.hasExplicitStabilityDamage
            ? Mathf.Max(0f, payload.stabilityDamage)
            : healthDamage * 0.65f;

        // Gard kirma yalniz acik bayraktan gelir (gard kiran Vurgu, ezici carpisma); eski "1000 denge hasari" isareti emekli.
        bool breaksGuard = payload.breaksGuard;
        float fraction = Mathf.Clamp01(payload.stabilityFractionOfMax);

        EnemyDamageResult result = new EnemyDamageResult
        {
            payload = payload,
            targetClass = combatClass,
            specialDefenseType = settings.specialDefenseType,
            originalHealthDamage = healthDamage,
            originalStabilityDamage = stabilityDamage,
            brokenBeforeHit = IsBroken,
            currentStability = currentStability,
            maxStability = maxStability,
            // Yuk bayraklari sonuc olusurken doldurulur: OnHitResolved tepkileri (Warden kalkan cezasi, Duelist blok
            // karsiligi) ikincil hasari ayni karede taniyabilsin (eskiden yayindan sonra kopyalaniyordu).
            isSecondary = payload.isSecondary,
            isAccent = payload.isAccent,
            isDashAttack = payload.isDashAttack,
            isParryCounter = payload.isParryCounter,
            isFinisher = payload.isFinisher
        };

        // V3 P8 cifte kirilma: darbeden onceki kiriklik durumu.
        bool guardBrokenBefore = guard != null && guard.Broken;
        bool balanceBrokenBefore = IsBroken;

        // Ikincil hasar (silah kiti, yanki) gard kirmaz, gard sayacina islemez ve blok tepkisi uretmez.
        bool secondary = payload.isSecondary;
        if (secondary)
        {
            breaksGuard = false;
            fraction = 0f;
        }

        // V3 P4: dusmanin aktif Parry'si: hasar, gard ve denge islenmez; sonuc bayragi oyuncu tarafinin cezasini belirler.
        EnemyDefenseKind active = secondary ? EnemyDefenseKind.None : payload.enemyDefense;
        if (active == EnemyDefenseKind.Parry || active == EnemyDefenseKind.PerfectParry)
        {
            result.ignored = true;
            result.parriedByEnemy = active == EnemyDefenseKind.Parry;
            result.perfectParriedByEnemy = active == EnemyDefenseKind.PerfectParry;
            result.guardFill01 = GuardFill01;
            OnDamageResolved?.Invoke(result);
            return result;
        }

        if (healthDamage <= 0f && stabilityDamage <= 0f && !breaksGuard && fraction <= 0f)
        {
            result.ignored = true;
            OnDamageResolved?.Invoke(result);
            return result;
        }

        if (IsBroken)
            healthDamage *= Mathf.Max(0f, settings.brokenDamageMultiplier);

        if (!IsBroken && settings.hasArmor && armorActive)
        {
            result.armorApplied = true;
            healthDamage *= 1f - Mathf.Clamp(settings.armorDamageReduction, 0f, 0.95f);
            stabilityDamage *= Mathf.Max(0f, settings.armorStabilityMultiplier);
        }

        // ── Gard ──
        // V3 P4: aktif blok karari gardi bu darbe icin kaldirir (gard varsa, kirik degilse; yon yine on yay).
        bool activeBlock = active == EnemyDefenseKind.Block && HasGuard && !guard.Broken && !IsBroken;
        bool guardRaised = (IsGuarding || activeBlock) && IsHitInsideGuardArc(settings, payload.hitDirection);
        float pressureMult = payload.guardPressureMultiplier > 0f ? payload.guardPressureMultiplier : 1f;
        if (secondary && guardRaised)
        {
            // Kalkik gard ikincil hasarin canini azaltir ve dengeyi korur; ama gard sayaci ve blok sonucu yoktur.
            healthDamage *= 1f - Mathf.Clamp(guardProfile.healthReduction, 0f, 0.95f);
            stabilityDamage = 0f;
            guardRaised = false;
        }
        if (HasGuard && !guard.Broken && breaksGuard)
        {
            if (guard.Break(now))
            {
                result.guardBroke = true;
                result.guardApplied = true;
                result.appliedGuardDamage = guard.Max;
            }
            else if (guardRaised)
            {
                // Yeniden kirma kilidi: gard darbeyi emer ama kirilmaz (boss/elit gard kilidi yok).
                guard.Absorb(guard.Max, now);
                result.guardApplied = true;
                healthDamage *= 1f - Mathf.Clamp(guardProfile.healthReduction, 0f, 0.95f);
                stabilityDamage = 0f;
                fraction = 0f;
            }
            breaksGuard = false;
        }
        else if (guardRaised)
        {
            // V3 P4: gard baskisi saldiri agirligiyla (hafif spam dusuk baski).
            float gd = Mathf.Max(stabilityDamage, healthDamage) * Mathf.Max(0f, guardProfile.guardDamageMultiplier > 0f ? guardProfile.guardDamageMultiplier : 1.25f)
                       * pressureMult + guard.Max * fraction;
            healthDamage *= 1f - Mathf.Clamp(guardProfile.healthReduction, 0f, 0.95f);
            bool broke = guard.Absorb(gd, now);
            result.guardApplied = true;
            result.appliedGuardDamage = gd;
            if (broke) result.guardBroke = true;
            // Gard dengeyi korur.
            stabilityDamage = 0f;
            fraction = 0f;
        }

        // Gardi olmayan (ya da zaten acik) hedefte gard kirma: denge hasarina doner.
        if (breaksGuard)
            stabilityDamage += maxStability * Mathf.Clamp01(rules.guardlessBreakFraction);
        if (fraction > 0f)
            stabilityDamage += maxStability * fraction;

        stabilityDamage *= Mathf.Max(0f, settings.stabilityDamageTakenMultiplier);
        stabilityDamage *= ResolveClassStabilityDamageTakenMultiplier(combatClass);
        if (owner != null)
            stabilityDamage *= Mathf.Max(0f, owner.BalanceDamageMultiplierFor(payload.hitDirection));

        if (!IsBroken && stabilityDamage > 0f && maxStability > 0f)
        {
            float next = currentStability - stabilityDamage;
            // Ardisik kirilma siniri: aralik dolmadan denge cok az bir payda kalir.
            if (next <= 0f && !balanceLimiter.CanBreak(now))
                next = Mathf.Max(next, Mathf.Min(currentStability, maxStability * 0.05f));
            // Ikincil hasar dengeyi azaltabilir ama KIRAMAZ: kirilma (StartBroken) saldiriyi keser ve ikincil hasarin
            // kesmeme kuralini atlardi. Denge ince bir payda kalir; kirilmayi sonraki birincil vurus yapar.
            if (secondary)
                next = Mathf.Max(next, SecondaryBalanceFloor(currentStability, maxStability));
            currentStability = Mathf.Max(0f, next);
            lastStabilityDamageTime = now;
            result.appliedStabilityDamage = stabilityDamage;
            result.currentStability = currentStability;
            result.maxStability = maxStability;

            if (currentStability <= 0f && !secondary)
            {
                result.didBreak = true;
                result.balanceBroke = true;
                StartBroken(settings, combatClass, ref result);
            }
        }

        if (result.guardBroke)
        {
            // PlayerCombat gard kirilmasini didBreak + guardApplied ile tanir (GuardBroken olgusu).
            result.didBreak = true;
            guardWasBroken = true;
        }
        // V3 P4: aktif blok gercekten gardla karsilandi ve gard dayandi: oyuncu geri teper (PlayerCombat cezasi).
        result.blockedByEnemy = active == EnemyDefenseKind.Block && result.guardApplied && !result.guardBroke;

        result.appliedHealthDamage = healthDamage;
        result.isBroken = IsBroken;
        result.currentStability = currentStability;
        result.maxStability = maxStability;
        result.guardFill01 = GuardFill01;
        result.shouldInterrupt = ShouldInterrupt(settings, result);
        result.interruptDuration = ResolveInterruptDuration(settings, result);

        if (result.guardBroke)
        {
            OnGuardBroken?.Invoke(result);
            owner?.HandleGuardBroken(result);
        }

        // V3 P8: gard ve denge birlikte (ayni darbe ya da biri kirikken digeri): buyuk aciklik.
        if (!secondary && (result.guardBroke || result.balanceBroke)
            && NoteBreaks(result.guardBroke, result.balanceBroke, guardBrokenBefore, balanceBrokenBefore))
        {
            result.doubleBreak = true;
            result.interruptDuration = Mathf.Max(result.interruptDuration, brokenTimer);
        }

        OnDamageResolved?.Invoke(result);
        PublishBreakFacts(payload, result);
        EmitFeedback(settings, result);
        return result;
    }

    /// <summary>
    /// Kirilma olgulari: her kirilma tam bir kez. Oyuncunun dogrudan vurusunda (payload.breakFactsByCaller) ikisini de
    /// PlayerCombat.PublishHitFacts sonuc bayraklarindan (guardBroke / balanceBroke) yayimlar; burasi o durumda hic
    /// yayimlamaz. Diger kaynaklar (carpisma, form vuruslari, mermi) icin burasi tek yayimcidir. Ikincil hasar olgu uretmez.
    /// </summary>
    private void PublishBreakFacts(EnemyDamagePayload payload, EnemyDamageResult result)
    {
        if (payload.isSecondary || payload.breakFactsByCaller || (!result.guardBroke && !result.balanceBroke)) return;
        if (result.guardBroke)
            PublishBreakFact(CombatFactKind.GuardBroken, result.appliedGuardDamage, payload.breakIsDefenseOutcome);
        if (result.balanceBroke)
            PublishBreakFact(CombatFactKind.BalanceBroken, result.appliedStabilityDamage, payload.breakIsDefenseOutcome);
    }

    /// <summary>Ikincil hasarin dengeyi indirebilecegi en alt deger (saf kural; kirilma esiginin ustu).</summary>
    public static float SecondaryBalanceFloor(float currentStability, float maxStability)
    {
        return Mathf.Min(currentStability, Mathf.Max(0.01f, maxStability * 0.05f));
    }

    private void PublishBreakFact(CombatFactKind kind, float magnitude, bool defenseOutcome = false, bool pressureBreak = false)
    {
        if (owner == null) return;
        CombatFact f = CombatCore.Facts.Primary(kind, CombatCore.Facts.NewRoot(), CombatCore.Now);
        f.magnitude = magnitude;
        f.enemyId = ThreatBridge.EntityId(owner);
        f.quality = ThreatBridge.QualityOf(owner);
        f.subject = owner;
        f.defenseOutcome = defenseOutcome; // Riposte / savunma Dash'i: butce ilerlemesi degil
        f.pressureBreak = pressureBreak && defenseOutcome;
        CombatCore.Facts.Publish(f);
    }

    private void StartBroken(EnemyDefenseSettings settings, EnemyCombatClass combatClass, ref EnemyDamageResult result)
    {
        IsBroken = true;
        balanceLimiter.NoteBreakStarted();
        brokenTimer = Mathf.Max(0.05f, settings.brokenDuration * ResolveClassBrokenDurationMultiplier(combatClass));
        result.interruptDuration = brokenTimer;
        result.shouldInterrupt = true;
        result.isBroken = true;
        OnBrokenStarted?.Invoke(result);
        owner?.HandleDefenseBrokenStarted(result);
    }

    private void EndBroken(EnemyDefenseSettings settings)
    {
        IsBroken = false;
        brokenTimer = 0f;
        balanceLimiter.NoteBreakEnded(Time.time);

        switch (settings.stabilityRecoveryMode)
        {
            case EnemyStabilityRecoveryMode.None:
                currentStability = 0f;
                break;
            case EnemyStabilityRecoveryMode.PartialAfterBrokenThenRegenerate:
                currentStability = maxStability * Mathf.Clamp01(settings.brokenRecoveryStabilityPercent);
                break;
            default:
                currentStability = maxStability;
                break;
        }

        EnemyDamageResult result = new EnemyDamageResult
        {
            targetClass = owner != null ? owner.CombatClass : EnemyCombatClass.Normal,
            specialDefenseType = settings.specialDefenseType,
            currentStability = currentStability,
            maxStability = maxStability,
            isBroken = false
        };

        OnBrokenEnded?.Invoke(result);
        owner?.HandleDefenseBrokenEnded(result);
    }

    private EnemyDefenseSettings GetSettings()
    {
        return owner != null && owner.enemyData != null && owner.enemyData.defense != null
            ? owner.enemyData.defense
            : FallbackSettings;
    }

    private float ResolveMaxStability(EnemyDefenseSettings settings, EnemyCombatClass combatClass)
    {
        if (settings.maxStability > 0f)
            return settings.maxStability;

        float maxHealth = owner != null ? owner.MaxHealth : 100f;
        float classMultiplier = combatClass switch
        {
            EnemyCombatClass.Elite => 1.15f,
            EnemyCombatClass.MiniBoss => 1.65f,
            EnemyCombatClass.Boss => 2.25f,
            _ => 0.85f
        };

        return Mathf.Max(20f, maxHealth * classMultiplier);
    }

    private static float ResolveClassGuardMultiplier(EnemyCombatClass combatClass)
    {
        return combatClass switch
        {
            EnemyCombatClass.Elite => 1.25f,
            EnemyCombatClass.MiniBoss => 1.5f,
            EnemyCombatClass.Boss => 1.8f,
            _ => 1f
        };
    }

    private static float ResolveClassStabilityDamageTakenMultiplier(EnemyCombatClass combatClass)
    {
        return combatClass switch
        {
            EnemyCombatClass.Elite => 0.78f,
            EnemyCombatClass.MiniBoss => 0.45f,
            EnemyCombatClass.Boss => 0.25f,
            _ => 1f
        };
    }

    private static float ResolveClassBrokenDurationMultiplier(EnemyCombatClass combatClass)
    {
        return combatClass switch
        {
            EnemyCombatClass.Elite => 0.7f,
            EnemyCombatClass.MiniBoss => 0.38f,
            EnemyCombatClass.Boss => 0.22f,
            _ => 1f
        };
    }

    private bool ShouldInterrupt(EnemyDefenseSettings settings, EnemyDamageResult result)
    {
        if (result.balanceBroke)
            return true;

        if (settings.poiseLevel == EnemyPoiseLevel.SuperArmor)
            return false;

        if (result.payload.isFinisher || result.payload.isCritical || result.payload.isParryCounter)
            return true;

        return settings.poiseLevel == EnemyPoiseLevel.Low && settings.interruptResistance < 0.85f;
    }

    private float ResolveInterruptDuration(EnemyDefenseSettings settings, EnemyDamageResult result)
    {
        if (result.balanceBroke)
            return result.interruptDuration;

        float baseDuration = result.payload.isCritical ? 0.28f : 0.2f;
        float poiseMultiplier = settings.poiseLevel switch
        {
            EnemyPoiseLevel.Medium => 0.65f,
            EnemyPoiseLevel.High => 0.35f,
            EnemyPoiseLevel.SuperArmor => 0f,
            _ => 1f
        };

        return baseDuration * poiseMultiplier * (1f - Mathf.Clamp01(settings.interruptResistance));
    }

    private bool IsHitInsideGuardArc(EnemyDefenseSettings settings, Vector2 hitDirection)
    {
        float arc = guardProfile.arcDegrees > 0f ? guardProfile.arcDegrees : settings.guardArcAngle;
        if (arc >= 359f)
            return true;

        Vector2 directionFromTargetToAttacker = -hitDirection;
        if (directionFromTargetToAttacker.sqrMagnitude <= 0.001f && owner != null)
            directionFromTargetToAttacker = -owner.GetDefenseForward(); // yonsuz hasar (ikincil, alan) gardla karsilanmaz

        Vector2 forward = owner != null ? owner.GetDefenseForward() : Vector2.right;
        return Vector2.Angle(forward, directionFromTargetToAttacker.normalized) <= arc * 0.5f;
    }

    private void ShowGuardBrokenFeedback()
    {
        if (owner == null) return;
        EnemyStateFeedback.EnsureFor(owner.gameObject)?.ShowState(EnemyStateFeedbackType.Broken, guard != null ? guard.BrokenSeconds : 1f);
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(owner.transform.position + Vector3.up * 1.6f, "GARD KIRILDI!", new Color(1f, 0.8f, 0.3f), 7f);
    }

    private void EmitFeedback(EnemyDefenseSettings settings, EnemyDamageResult result)
    {
        if (owner == null || result.ignored)
            return;

        if (result.balanceBroke)
        {
            EnemyStateFeedback.EnsureFor(owner.gameObject)?.ShowState(EnemyStateFeedbackType.Broken, result.interruptDuration);
            if (DamagePopupManager.Instance != null)
                DamagePopupManager.Instance.CreateText(owner.transform.position + Vector3.up * 1.5f, "KIRILDI!", new Color(1f, 0.35f, 0.1f), 7f);
        }

        if (result.guardBroke)
        {
            ShowGuardBrokenFeedback();
        }
        else if (result.guardApplied)
        {
            EnemyStateFeedback.EnsureFor(owner.gameObject)?.ShowState(EnemyStateFeedbackType.Guard, 0.25f);
            if (DamagePopupManager.Instance != null)
            {
                int pct = Mathf.RoundToInt(GuardFill01 * 100f);
                DamagePopupManager.Instance.CreateText(owner.transform.position + Vector3.up * 1.25f, "GARD " + pct + "%", Color.cyan, 5f);
            }
        }
        else if (result.armorApplied && !result.balanceBroke)
        {
            EnemyStateFeedback.EnsureFor(owner.gameObject)?.ShowState(EnemyStateFeedbackType.Armor, 0.25f);
            if (DamagePopupManager.Instance != null)
                DamagePopupManager.Instance.CreateText(owner.transform.position + Vector3.up * 1.25f, "ZIRH", new Color(0.75f, 0.75f, 0.85f), 5f);
        }

        if (settings.logDebug)
        {
            Debug.Log(
                $"[EnemyDefense] {owner.name} class={result.targetClass} stability={result.currentStability:F1}/{result.maxStability:F1} broken={result.isBroken} armor={result.armorApplied} guard={result.guardApplied} guardFill={result.guardFill01:F2} guardBroke={result.guardBroke} hp={result.appliedHealthDamage:F1} stabilityDamage={result.appliedStabilityDamage:F1}");
        }
    }

    private void RefreshDebugMeter(EnemyDefenseSettings settings)
    {
        if (!settings.showDebugStabilityMeter)
        {
            if (debugMeter != null)
                debugMeter.SetVisible(false);
            return;
        }

        if (debugMeter == null)
            debugMeter = GetComponent<EnemyOverheadMeter>() ?? gameObject.AddComponent<EnemyOverheadMeter>();

        Color color = IsBroken ? new Color(1f, 0.28f, 0.12f) : new Color(0.45f, 0.85f, 1f);
        debugMeter.Configure(color, 1f, 0.06f);
        debugMeter.SetVisible(true);
        debugMeter.SetProgress(maxStability > 0f ? currentStability / maxStability : 0f);
    }
}
