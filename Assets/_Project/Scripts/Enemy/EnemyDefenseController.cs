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
    public bool ForceGuardBreak()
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
        PublishBreakFact(CombatFactKind.GuardBroken, 0f);
        ShowGuardBrokenFeedback();
        return true;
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

        // Ikincil hasar (silah kiti, yanki) gard kirmaz, gard sayacina islemez ve blok tepkisi uretmez.
        bool secondary = payload.isSecondary;
        if (secondary)
        {
            breaksGuard = false;
            fraction = 0f;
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
        bool guardRaised = IsGuarding && IsHitInsideGuardArc(settings, payload.hitDirection);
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
            float gd = Mathf.Max(stabilityDamage, healthDamage) * Mathf.Max(0f, guardProfile.guardDamageMultiplier > 0f ? guardProfile.guardDamageMultiplier : 1.25f)
                       + guard.Max * fraction;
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

    private void PublishBreakFact(CombatFactKind kind, float magnitude, bool defenseOutcome = false)
    {
        if (owner == null) return;
        CombatFact f = CombatCore.Facts.Primary(kind, CombatCore.Facts.NewRoot(), CombatCore.Now);
        f.magnitude = magnitude;
        f.enemyId = ThreatBridge.EntityId(owner);
        f.quality = ThreatBridge.QualityOf(owner);
        f.subject = owner;
        f.defenseOutcome = defenseOutcome; // Riposte / savunma Dash'i: butce ilerlemesi degil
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
