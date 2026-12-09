using System;
using System.Collections.Generic;
using UnityEngine;

public class TempoManager : MonoBehaviour
{
    public static TempoManager Instance { get; private set; }

    public enum TempoTier { T0, T1, T2, T3 }

    [Serializable]
    public class TempoRegenConfig
    {
        public float healAmount = 0f;
        [Tooltip("0 ise regen kapali")]
        public float healInterval = 0f;
    }

    [Header("HP Regen per Tier (T0, T1, T2, T3)")]
    public TempoRegenConfig[] regenConfigs = new TempoRegenConfig[4];

    [Header("Tempo")]
    [Range(0f, 100f)]
    public float tempo = 0f;
    public float maxTempo = 100f;

    [Header("Run Modifiers")]
    public float tempoGainMultiplier = 1.0f;

    [Header("Tier Thresholds (Non-Linear)")]
    [Tooltip("0-39")] public float tier1Start = 40f;
    [Tooltip("40-69")] public float tier2Start = 70f;
    [Tooltip("90-100")] public float tier3Start = 90f;

    [Header("Gain")]
    public float gainOnPerfectParry = 20f;

    [Header("Decay")]
    public bool enableDecay = true;
    public float decayPerSecond = 6f;
    private float overdriveDecayMultiplier = 1f;
    private float cadenceDecayMultiplier = 1f;
    private float supportZoneGainMultiplier = 1f;
    private float supportZoneDecayMultiplier = 1f;
    private float overdriveDamagePenaltyMultiplier = 1f;
    private float cadenceDamagePenaltyMultiplier = 1f;

    private float decayTimer;
    private float decayFrozenUntil;
    private float regenTimer;
    private int positiveTempoGainSuppressionCount;

    public TempoTier CurrentTier { get; private set; } = TempoTier.T0;
    public bool IsPositiveTempoGainSuppressed => positiveTempoGainSuppressionCount > 0;

    public Action<TempoTier> OnTierChanged;
    public Action<float> OnTempoChanged;

    private PlayerCombat cachedPlayer;
    private PlayerController cachedController;
    private ComboPatternTracker cachedTracker;

    // Baglamsal dusus (belge 8.3) icin son birincil basari ve son saldiri girisimi.
    private float lastSuccessTime = -99f;
    private float lastAttackStartTime = -99f;

    /// <summary>Savunma Butcesinin kalan orani (0..1); arayuz icin.</summary>
    public float DefenseBudget01 => CombatCore.Budget.Max > 0f ? Mathf.Clamp01(CombatCore.Budget.Remaining / CombatCore.Budget.Max) : 0f;
    /// <summary>Butce yuzunden verilemeyip ilerlemeyle tahsil edilecek savunma Tempo'su; arayuz icin.</summary>
    public float Alacak => CombatCore.Budget.Alacak;
    /// <summary>Su anki dusus durumu (hata ayiklama/arayuz).</summary>
    public CombatActivity CurrentActivity { get; private set; } = CombatActivity.Passive;

    // ── Taskin / T4 (O06-O10) ──
    // T4, 40/70/90 kademe tablosunda yeni bir esik DEGILDIR: T3 ustunde gecici bir durumdur. Sahibi perk davranisidir
    // (EdgeOverflowPerk) ve her kare yazar; arayuz ve his (sayac, parlama, ImpactDirector, carpisma gucu) buradan okur.
    /// <summary>Taskin enerjisinin doluluk orani (0..1; Taskin uzmanligi yoksa 0). Tempo sayacinin ucunun otesinde cizilir.</summary>
    public float Overflow01 { get; private set; }
    /// <summary>T4 "Dorduncu Esik" suruyor (yalniz T3 ustunde).</summary>
    public bool Tier4Active { get; private set; }
    /// <summary>Etkin kademe 0-4: T3 + T4 durumu = 4. Kademe esikleri ve CurrentTier degismez.</summary>
    public int EffectiveTierIndex => CurrentTier == TempoTier.T3 && Tier4Active ? 4 : (int)CurrentTier;
    /// <summary>Taskin/T4 durumu degisti (arayuz).</summary>
    public event Action OnOverflowStateChanged;

    /// <summary>Perk katmani taskin/T4 durumunu yazar (her kare cagrilabilir; degisince olay). Tempo'ya dokunmaz.</summary>
    public void SetOverflowState(float overflow01, bool tier4)
    {
        overflow01 = Mathf.Clamp01(overflow01);
        tier4 = tier4 && CurrentTier == TempoTier.T3;
        bool changed = tier4 != Tier4Active || Mathf.Abs(overflow01 - Overflow01) > 0.001f;
        Overflow01 = overflow01;
        Tier4Active = tier4;
        if (changed) OnOverflowStateChanged?.Invoke();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnEnable()
    {
        if (Instance == null || Instance == this)
            CombatCore.AddFactListener(HandleFact);
    }

    private void OnDisable()
    {
        CombatCore.RemoveFactListener(HandleFact);
    }

    // ───────────────────────── Tempo ekonomisi (belge 8.2) ─────────────────────────

    /// <summary>
    /// Savunmadan gelen HER Tempo bu yoldan verilir: Savunma Butcesi ardisik basamak ve tavanla sinirlar, verilemeyen
    /// kismin bir bolumu alacaga yazilir. Eski perk denetcilerinin savunma Tempo'su da buradan gecer.
    /// </summary>
    public void AddDefenseTempo(float amount)
    {
        if (amount <= 0f)
            return;
        // Kimliksiz eski yol (perk denetcisi, I21): yalniz karsilasma havuzu (katman 3).
        RefreshEncounterBudget(true);
        DefenseGrant grant = CombatCore.Budget.GrantDefense(amount);
        if (grant.tempo > 0f)
            AddTempo(grant.tempo);
    }

    /// <summary>
    /// V3 P9 savunma olgusunun Tempo'su: uc katmanli Savunma Butcesi (tehdit kimligi, (rakip, hamle, savunma ailesi) tekrar
    /// carpani, karsilasma havuzu). Hamle adi tehdit defterinden.
    /// </summary>
    private void AddDefenseTempo(CombatFact fact, float amount)
    {
        if (amount <= 0f)
            return;
        RefreshEncounterBudget(true);
        ThreatRecord record = fact.threatId != 0 ? CombatCore.Threats.Get(fact.threatId) : null;
        DefenseGrant grant = CombatCore.Budget.GrantDefense(fact, amount, record != null ? record.info.attackKey : null);
        if (grant.tempo > 0f)
            AddTempo(grant.tempo);
    }

    private float nextBudgetRefresh;

    /// <summary>Karsilasma havuzunun buyuklugu canli dusman sayisina (ve boss'a) gore (30 + 4 x canli, boss +30).</summary>
    private void RefreshEncounterBudget(bool force)
    {
        if (!force && Time.unscaledTime < nextBudgetRefresh)
            return;
        nextBudgetRefresh = Time.unscaledTime + 0.25f;
        int live = 0;
        bool boss = false;
        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        if (enemies != null)
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyBase e = enemies[i];
                if (e == null || e.IsDying) continue;
                live++;
                if (ThreatBridge.QualityOf(e) == ThreatQuality.Boss) boss = true;
            }
        }
        if (live != CombatCore.Budget.LiveEnemies || boss != CombatCore.Budget.BossPresent)
            CombatCore.Budget.SetEncounter(live, boss);
    }

    /// <summary>Birincil olgular: savunma basarisi butceden Tempo, gercek ilerleme butceyi yeniler ve alacagi oder.</summary>
    private void HandleFact(CombatFact fact)
    {
        if (Instance != this)
            return;
        if (!fact.IsPrimary)
        {
            // Yansimanin ikincil isabetleri (delip gecme, bolunme parcalari) gercek ilerlemedir ama ayni kokun yenileme
            // siniri icinde kalir: bir yansima bir olaydan fazla butce yenileyemez. Savunma urunu (Ayna kirigi, salvo) ise
            // ilerleme degildir: butce yenilemez, Alacak odemez (inceleme 4, madde 1).
            if (fact.kind == CombatFactKind.ProjectileReflectHit && !fact.defenseOutcome)
                ReflectProgress(fact);
            return;
        }

        // Bu olgunun verdigi Tempo bir kademe atlatirsa TierUp olgusu ayni dusman kokenini tasir (XP uygunlugu).
        int prevId = originEnemyId; ThreatQuality prevQ = originQuality; object prevS = originSubject;
        originEnemyId = fact.enemyId; originQuality = fact.quality; originSubject = fact.subject;
        try { HandlePrimaryFact(fact); }
        finally { originEnemyId = prevId; originQuality = prevQ; originSubject = prevS; }
    }

    private void ReflectProgress(CombatFact fact)
    {
        EnemyBase enemy = fact.subject as EnemyBase;
        float maxHealth = enemy != null ? enemy.MaxHealth : 100f;
        ProgressGrant grant = CombatCore.Budget.NotifyProgress(DefenseBudget.DamageProgress(fact.magnitude, maxHealth), fact.rootId);
        if (grant.alacakPaid > 0f)
        {
            // Ikincil (cocuk) yansima isabetinin tahsil ettigi Alacak da ikincil kalir: TierUp XP'si / Hazne tasmasi yok.
            if (fact.IsPrimary) AddTempo(grant.alacakPaid);
            else
            {
                PerkHooks.SecondaryScope++;
                try { AddTempo(grant.alacakPaid); }
                finally { PerkHooks.SecondaryScope--; }
            }
        }
        if (fact.magnitude > 0f)
            lastSuccessTime = fact.time;
    }

    // Tempo kazancinin kokeni (kademe olgusunun XP kalitesi): olgu ya da isabet isleyen kod bunu kisa sureligine yazar.
    private int originEnemyId;
    private ThreatQuality originQuality;
    private object originSubject;

    /// <summary>Bir dusmana bagli Tempo kazanci (isabet, Vurgu): kademe atlarsa TierUp bu dusmanin kalitesini tasir.</summary>
    public void AddTempoFrom(float amount, EnemyBase origin)
    {
        int prevId = originEnemyId; ThreatQuality prevQ = originQuality; object prevS = originSubject;
        if (origin != null)
        {
            originEnemyId = ThreatBridge.EntityId(origin);
            originQuality = ThreatBridge.QualityOf(origin);
            originSubject = origin;
        }
        try { AddTempo(amount); }
        finally { originEnemyId = prevId; originQuality = prevQ; originSubject = prevS; }
    }

    private void HandlePrimaryFact(CombatFact fact)
    {
        if (CombatFact.IsDefenseSuccess(fact.kind))
        {
            lastSuccessTime = fact.time;
            // V3 Kanli Kabul: taban, donusen hasardan (olgunun buyuklugu); digerleri turun duz kazanci.
            float baseGain = CombatCore.Budget.BaseGain(fact);
            float bonus = 0f;
            switch (fact.kind)
            {
                case CombatFactKind.ClashWon:
                case CombatFactKind.ClashOverwhelm:
                case CombatFactKind.ClashEven:
                    bonus = baseGain * (Mathf.Max(0f, HeroFormTuning.Active.clashTempoMultiplier) - 1f);
                    break;
                case CombatFactKind.Parry:
                case CombatFactKind.PerfectParry:
                    ParrySystem parry = cachedPlayer != null ? cachedPlayer.GetComponent<ParrySystem>() : null;
                    if (parry != null) bonus = baseGain * (parry.externalTempoMultiplier - 1f);
                    break;
            }
            // Perk savunma Tempo'su (D04, I03 ...) taban kazanca eklenir ve AYNI Savunma Butcesi cagrisindan gecer:
            // ayri bir odul basamagi acmaz, butceyi dolayli yoldan asamaz (tekrar carpani ve havuz ikisine birden isler).
            AddDefenseTempo(fact, Mathf.Max(0f, baseGain + bonus + PerkHooks.DefenseTempoBonus(fact)));
            return;
        }

        // V3 P9: rakip oyuncunun saldirisini karsiladi / ezici Clash yenilgisi / kirilan gard: Tempo kaybi (kademe silmez,
        // Hazne karsilamaz: neden Other). Odul yok.
        float punishLoss = PunishTempo.LossOf(CombatCore.Rules.tempo, fact.kind);
        if (punishLoss > 0f)
        {
            AddTempo(-punishLoss, TempoChangeCause.Other);
            return;
        }

        switch (fact.kind)
        {
            case CombatFactKind.AttackStarted:
                lastAttackStartTime = fact.time;
                break;
            case CombatFactKind.ProjectileReflectHit:
                ReflectProgress(fact);
                break;
            case CombatFactKind.HitLanded:
            case CombatFactKind.ShadowLungeHit:
            {
                EnemyBase enemy = fact.subject as EnemyBase;
                float maxHealth = enemy != null ? enemy.MaxHealth : 100f;
                Progress(DefenseBudget.DamageProgress(fact.magnitude, maxHealth));
                lastSuccessTime = fact.time;
                break;
            }
            case CombatFactKind.GuardBroken:
            case CombatFactKind.BalanceBroken:
                // Savunma sonucunun (Riposte, savunma Dash'i) kirmasi basari sayilir ama butceyi yenilemez. V3 P9: Parry
                // gard baskisinin gercek kirmasi azaltilmis, rakip basi sinirli ilerlemedir.
                if (CombatFact.CountsAsBudgetProgress(fact))
                    Progress(CombatCore.Budget.BreakProgress(fact.enemyId, fact.kind == CombatFactKind.GuardBroken));
                else if (CombatFact.CountsAsPressureProgress(fact))
                    Progress(CombatCore.Budget.PressureBreakProgress(fact.enemyId, fact.kind == CombatFactKind.GuardBroken));
                lastSuccessTime = fact.time;
                break;
            case CombatFactKind.Kill:
            // K08.2: oyuncuya yazilan dolayli olum ayni oldurme odulunu verir (ayni ilerleme; yeni carpan yok).
            case CombatFactKind.IndirectKill:
                Progress(CombatCore.Budget.KillProgress);
                lastSuccessTime = fact.time;
                break;
            case CombatFactKind.ParryWhiffed:
            case CombatFactKind.ParryWrongDirection:
                // V3 (P2): gercek tehdit karsisinda bosa / yanlis yon Parry'nin Tempo kaybi olgu abonesinde (eskiden
                // PlayerController.HandleParryFail dogrudan AddTempo yaziyordu). Perk: P04 Sogukkanlilik kaybi azaltir.
                AddTempo(-Mathf.Max(0f, CombatCore.Rules.action.parryMissTempoLoss) * PerkStats.Get(PerkStat.ParryFailTempoLossMult));
                break;
            case CombatFactKind.AccentLanded:
            case CombatFactKind.PatternCompleted:
            case CombatFactKind.Execution:
            case CombatFactKind.Riposte:
                // Basari sayilir (dusus durur) ama ilerleme degildir: Riposte savunmanin kendi sonucudur, dongu kurmaz.
                lastSuccessTime = fact.time;
                break;
        }
    }

    private void Progress(float progressValue)
    {
        ProgressGrant grant = CombatCore.Budget.NotifyProgress(progressValue);
        if (grant.alacakPaid > 0f)
            AddTempo(grant.alacakPaid);
    }

    public void InitializeLoadedState()
    {
        OnTempoChanged?.Invoke(tempo);
        CurrentTier = EvaluateTier(tempo);
        ApplyGlobalSpeed(CurrentTier);
        OnTierChanged?.Invoke(CurrentTier);
        decayTimer = GetDecayDelayForTier(CurrentTier);
    }

    public IDisposable SuppressPositiveTempoGain(string reason = "")
    {
        positiveTempoGainSuppressionCount++;
        return new TempoGainSuppressionHandle(this);
    }

    public void ResetTempoToZero()
    {
        SetTempoImmediate(0f, false);
    }

    /// <summary>Nedeni belirtilmemis eski yol: dusus cezasiz, yukselis odulsuz (Other).</summary>
    public void SetTempoImmediate(float value, bool refreshDecayTimer)
    {
        SetTempoImmediate(value, refreshDecayTimer, TempoChangeCause.Other);
    }

    /// <summary>
    /// Tempo'yu ayarlar; kademe olgusu nedenine gore (TierFacts.KindFor): dusus olgusu yalniz hasar kaynakli dususte,
    /// yukselis olgusu yalniz gercek kazancta yayimlanir. Perk kademe kancasi (PerkHooks.TierChanged) her degisimde calisir.
    /// </summary>
    public void SetTempoImmediate(float value, bool refreshDecayTimer, TempoChangeCause cause)
    {
        float clamped = Mathf.Clamp(value, 0f, maxTempo);
        bool changed = !Mathf.Approximately(tempo, clamped);
        tempo = clamped;

        if (changed)
            OnTempoChanged?.Invoke(tempo);

        TempoTier newTier = EvaluateTier(tempo);
        if (newTier != CurrentTier)
        {
            TempoTier oldTier = CurrentTier;
            CurrentTier = newTier;
            ApplyGlobalSpeed(CurrentTier);
            OnTierChanged?.Invoke(CurrentTier);
            // Kademe olgusu: tek dusus tek olgu; iki ve daha fazla kademe birden dusus yalniz "cokus" (TierCrash), TierDown
            // ile birlikte yayimlanmaz (TierFacts.KindOf).
            // Dogal dusus, harcama ve dusman etkisi olgu uretmez (XP cezasi yok); yalniz hasar kademe kaybi hatadir.
            CombatFactKind kind = TierFacts.KindFor((int)oldTier, (int)newTier, cause);
            // Perk/jeton ciktisi Tempo verirken (ikincil kapsam) kademe olgusu ikincildir: XP ve perk zinciri kurmaz.
            bool primary = PerkHooks.SecondaryScope <= 0;
            if (kind != CombatFactKind.None)
                PublishTierFact(kind, newTier, primary);
            PerkHooks.TierChanged((int)oldTier, (int)newTier, primary);
        }

        if (refreshDecayTimer)
            decayTimer = GetDecayDelayForTier(CurrentTier);
    }

    private void PublishTierFact(CombatFactKind kind, TempoTier newTier, bool primary)
    {
        CombatFact fact = CombatCore.Facts.Primary(kind, CombatCore.Facts.NewRoot(), CombatCore.Now);
        fact.magnitude = (int)newTier;
        // XP kokeni: Tempo'yu veren olayin dusmani; yoksa savasilan en guclu canli dusman; canli dusman yoksa None (XP yok).
        if (originQuality != ThreatQuality.None)
        {
            fact.enemyId = originEnemyId;
            fact.quality = originQuality;
            fact.subject = originSubject;
        }
        else
        {
            EnemyBase strongest = SkillFactProducers.StrongestLiveEnemy();
            fact.enemyId = ThreatBridge.EntityId(strongest);
            fact.quality = ThreatBridge.QualityOf(strongest);
            fact.subject = strongest;
        }
        if (!primary) fact.depth = 1;
        CombatCore.Facts.Publish(fact);
    }

    /// <summary>Eski yol: artis savas kazanci (Gain), azalis nedeni belirtilmemis (Other, cezasiz) sayilir.</summary>
    public void AddTempo(float amount)
    {
        AddTempo(amount, amount > 0f ? TempoChangeCause.Gain : TempoChangeCause.Other);
    }

    public void AddTempo(float amount, TempoChangeCause cause)
    {
        if (amount > 0f && IsPositiveTempoGainSuppressed)
            return;

        if (amount > 0f)
            decayTimer = GetDecayDelayForTier(CurrentTier);

        float actualAmount = amount > 0f
            ? amount * tempoGainMultiplier * supportZoneGainMultiplier * HeroFormTuning.Active.tempoGainMultiplier
            : amount;

        // Perk kancalari: birincil kazancin tavani asan kismi (Hazne), kaybin karsilanmasi (Hazne rezervi, Fermata).
        if (actualAmount > 0f && cause == TempoChangeCause.Gain)
            PerkHooks.TempoOverflow(tempo + actualAmount - maxTempo);
        else if (actualAmount < 0f && (cause == TempoChangeCause.Decay || cause == TempoChangeCause.Spend || cause == TempoChangeCause.Damage))
            actualAmount = -PerkHooks.ModifyTempoLoss(-actualAmount, cause);

        SetTempoImmediate(tempo + actualAmount, false, cause);

        if (amount > 0f)
            decayTimer = GetDecayDelayForTier(CurrentTier);
    }

    /// <summary>Tempo dususu verilen sure boyunca isler durur; ard arda cagrilar son bitis anini uzatir, hicbir zaman kisaltmaz.</summary>
    public void FreezeDecay(float seconds)
    {
        if (seconds <= 0f)
            return;

        decayFrozenUntil = Mathf.Max(decayFrozenUntil, Time.time + seconds);
    }

    public void ApplyDamagePenalty()
    {
        float penaltyMultiplier = overdriveDamagePenaltyMultiplier * cadenceDamagePenaltyMultiplier
            * Mathf.Max(0f, HeroFormTuning.Active.tempoDamagePenaltyMultiplier);

        float target;
        if (CurrentTier == TempoTier.T3)
        {
            float penalty = Mathf.Max(0f, tempo - (tier3Start - 1f));
            target = tempo - penalty * penaltyMultiplier;
        }
        else if (CurrentTier == TempoTier.T2)
        {
            target = Mathf.Clamp(tempo - 15f * penaltyMultiplier, tier1Start, maxTempo);
        }
        else if (CurrentTier == TempoTier.T1)
        {
            target = tempo - 10f * penaltyMultiplier;
        }
        else
        {
            target = tempo - 5f * penaltyMultiplier;
        }
        // Perk kancasi: hasar kaybinin bir kismi baska kaynaktan karsilanabilir (Hazne); kayip artmaz.
        float loss = Mathf.Max(0f, tempo - target);
        SetTempoImmediate(tempo - PerkHooks.ModifyTempoLoss(loss, TempoChangeCause.Damage), false, TempoChangeCause.Damage);

        decayTimer = GetDecayDelayForTier(EvaluateTier(tempo));
    }

    public void SetOverdriveTempoMultipliers(float decayMultiplier, float damagePenaltyMultiplier)
    {
        overdriveDecayMultiplier = Mathf.Max(0f, decayMultiplier);
        overdriveDamagePenaltyMultiplier = Mathf.Max(0f, damagePenaltyMultiplier);
    }

    public void SetCadenceTempoMultipliers(float decayMultiplier, float damagePenaltyMultiplier)
    {
        cadenceDecayMultiplier = Mathf.Max(0f, decayMultiplier);
        cadenceDamagePenaltyMultiplier = Mathf.Max(0f, damagePenaltyMultiplier);
    }

    public void SetSupportZoneTempoMultipliers(float gainMultiplier, float decayMultiplier)
    {
        supportZoneGainMultiplier = Mathf.Max(0.05f, gainMultiplier);
        supportZoneDecayMultiplier = Mathf.Max(0.05f, decayMultiplier);
    }

    /// <summary>Kademe hasar carpani; forma gore degisir (Karma: 1 / 1.2 / 1.5 / 2.0).</summary>
    public float GetDamageMultiplier()
    {
        return HeroFormTuning.Active.GetTierDamageMultiplier(CurrentTier);
    }

    public float GetSpeedMultiplier()
    {
        return CurrentTier switch
        {
            TempoTier.T1 => 1.1f,
            TempoTier.T2 => 1.25f,
            TempoTier.T3 => 1.5f,
            _ => 1.0f
        };
    }

    private float GetDecayDelayForTier(TempoTier tier)
    {
        return tier switch
        {
            TempoTier.T3 => 1.1f,
            TempoTier.T2 => 1.9f,
            TempoTier.T1 => 2.8f,
            _ => 4.0f
        };
    }

    private TempoTier EvaluateTier(float value)
    {
        if (value >= tier3Start) return TempoTier.T3;
        if (value >= tier2Start) return TempoTier.T2;
        if (value >= tier1Start) return TempoTier.T1;
        return TempoTier.T0;
    }

    private void ApplyGlobalSpeed(TempoTier tier)
    {
        // Eskiden burada oyun hizi zorla 1 yapiliyordu; kademe degisince suren yavas cekim/duraklama kesiliyordu.
        // Zaman olcegi artik HitStopManager'in isidir (istek bitince 1'e kendisi doner).
    }

    private float nextPlayerSearch;

    private void TryCachePlayer()
    {
        // Oyuncu yokken (menu, gecis) her kare sahne aramasi yapilmasin.
        if (cachedPlayer == null && Time.unscaledTime >= nextPlayerSearch)
        {
            nextPlayerSearch = Time.unscaledTime + 0.5f;
            cachedPlayer = FindFirstObjectByType<PlayerCombat>();
            cachedController = null;
            cachedTracker = null;
        }
    }

    private void Update()
    {
        // Savunma havuzunun buyuklugu (arayuz DefenseBudget01 ve yeni dalga) karede bir degil, ceyrek saniyede bir.
        RefreshEncounterBudget(false);
        if (!enableDecay)
            return;

        if (regenConfigs != null && regenConfigs.Length > (int)CurrentTier)
        {
            TempoRegenConfig currentConfig = regenConfigs[(int)CurrentTier];
            // Onsezi (asama 6, kullanici karari): Tempo kendiliginden can doldurmaz; can hayaleti okumaktan gelir. Bu oyun
            // kuralidir (K05): Ayarlar'daki Onsezi goruntu tercihi degistirmez; yalniz test Override'i kapatir.
            if (currentConfig.healInterval > 0f && currentConfig.healAmount > 0f && !OnseziSystem.RulesActive)
            {
                regenTimer -= Time.deltaTime;
                if (regenTimer <= 0f)
                {
                    TryCachePlayer();
                    float formRegen = HeroFormTuning.Active.healthRegenMultiplier;
                    if (cachedPlayer != null && formRegen > 0f)
                        cachedPlayer.Heal(currentConfig.healAmount * formRegen);

                    regenTimer = currentConfig.healInterval;
                }
            }
            else
            {
                regenTimer = 0f;
            }
        }

        if (decayTimer > 0f)
        {
            decayTimer -= Time.deltaTime;
            return;
        }

        if (Time.time < decayFrozenUntil)
            return;

        if (tempo > 0f)
            AddTempo(-decayPerSecond * overdriveDecayMultiplier * cadenceDecayMultiplier * supportZoneDecayMultiplier
                * Mathf.Max(0f, HeroFormTuning.Active.tempoDecayMultiplier) * EvaluateActivityDecayMultiplier()
                * PerkDecayMultiplier() * Time.deltaTime, TempoChangeCause.Decay);
    }

    /// <summary>
    /// Perk dusus carpani: C01 Sabit Ritim baglamsal dususe uygulanir (baglam carpaninin ustune), C04 Olculu Sessizlik
    /// yalniz bilincli Es acikken. Alt sinirlar PerkStatTable'da.
    /// </summary>
    private float PerkDecayMultiplier()
    {
        float m = PerkStats.Get(PerkStat.TempoDecayMult);
        if (cachedTracker != null && cachedTracker.IsRestWindowOpen)
            m *= PerkStats.Get(PerkStat.RestTempoLossMult);
        return m;
    }

    /// <summary>
    /// Baglamsal dusus (belge 8.3): basarili savasta korunur, gercek tehdit okunurken yavas, toparlanma/Es sirasinda cok
    /// yavas, pasif beklemede normal, savasta dusmandan uzaklasarak kacista hizli.
    /// </summary>
    private float EvaluateActivityDecayMultiplier()
    {
        float now = CombatCore.Now;
        TryCachePlayer();
        ActionResolver actions = CombatCore.Actions;
        // V3 P9 (tasarim 8.1 "zorunlu recovery'de sinirli"): rakibin zorladigi ceza kilidi de toparlanma sayilir; oyuncu
        // kilitliyken etkisiz bekleme hizinda Tempo kaybetmez.
        bool recovery = actions.Hand.PhaseAt(now) == ActionPhase.Recovery || actions.Move.PhaseAt(now) == ActionPhase.Recovery
            || actions.AnyLocked(now);
        if (cachedPlayer != null && cachedTracker == null)
            cachedTracker = cachedPlayer.GetComponent<ComboPatternTracker>();
        bool rest = cachedTracker != null && cachedTracker.IsRestWindowOpen;

        bool inCombat = false;
        bool movingAway = false;
        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        if (enemies != null && cachedPlayer != null)
        {
            Vector2 p = cachedPlayer.transform.position;
            EnemyBase nearest = null;
            float best = float.MaxValue;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyBase e = enemies[i];
                if (e == null || e.IsDying) continue;
                inCombat = true;
                float d = ((Vector2)e.transform.position - p).sqrMagnitude;
                if (d < best) { best = d; nearest = e; }
            }
            if (cachedController == null)
                cachedController = cachedPlayer.GetComponent<PlayerController>();
            if (nearest != null && cachedController != null && cachedController.HasMoveInput)
            {
                Vector2 toEnemy = ((Vector2)nearest.transform.position - p).normalized;
                movingAway = Vector2.Dot(cachedController.CurrentMoveInput.normalized, toEnemy) < -0.3f;
            }
        }

        TempoEconomyRules rules = CombatCore.Rules.tempo;
        CurrentActivity = TempoActivity.Classify(rules, now - lastSuccessTime, CombatCore.Threats.AnyOpen(now, 1f),
            recovery || rest, inCombat, movingAway, now - lastAttackStartTime);
        return TempoActivity.DecayMultiplier(rules, CurrentActivity);
    }

    private void ReleasePositiveTempoGainSuppression()
    {
        positiveTempoGainSuppressionCount = Mathf.Max(0, positiveTempoGainSuppressionCount - 1);
    }

    private sealed class TempoGainSuppressionHandle : IDisposable
    {
        private TempoManager owner;

        public TempoGainSuppressionHandle(TempoManager owner)
        {
            this.owner = owner;
        }

        public void Dispose()
        {
            if (owner == null)
                return;

            owner.ReleasePositiveTempoGainSuppression();
            owner = null;
        }
    }
}
