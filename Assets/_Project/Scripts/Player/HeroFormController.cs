using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Forma ozel oyuncu davranislari (Docs/design/form-sistemi.md):
/// Insan: riposte, son anda kacis, formun dash dokunulmazligi.
/// Iblis: Kanli Kabul (parry yerine), can calma, Golge Atilmasi (dusmanlarin icinden gecen, temasla hasar veren dash).
/// Ayarlar HeroFormTuning.Active'ten okunur; Karma (None) profilinde hicbiri calismaz.
/// PlayerCombat calisma aninda ekler (prefab degisikligi gerekmez).
/// </summary>
/// <summary>Forma ozel eylemler (Savas Okuyucu dinler).</summary>
public enum HeroFormAction
{
    BloodAcceptStarted,
    BloodAbsorbed,
    Riposte,
    NearMiss,
    BloodBurst
}

[DisallowMultipleComponent]
public class HeroFormController : MonoBehaviour
{
    /// <summary>Forma ozel bir eylem oldu (analiz/ses/gorsel icin; oynanis buna bagli degil).</summary>
    public static event System.Action<HeroFormAction> OnFormAction;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => OnFormAction = null;

    private static readonly Color HumanColor = new Color32(0xC9, 0xCE, 0xD6, 0xFF);
    private static readonly Color DemonColor = new Color32(0xEF, 0x44, 0x44, 0xFF);

    private PlayerCombat combat;
    private PlayerController controller;
    private ParrySystem parrySystem;

    // Kanli Kabul (eylem cozucusunde El seridinde; pencere etkin evrede acik)
    private float bloodAcceptUntil = -99f;
    private float bloodAcceptAbsorbed;
    private BloodAcceptAura bloodAura;
    private int bloodSerial;
    private bool bloodWindowOpen;
    private float lastEmptyBloodEnd = -99f;
    private int emptyBloodSerial;
    private int emptyBloodConsumed;
    private long dashRoot;
    private static string BloodKey => CooldownLedger.KeyOf(ActionKind.BloodAccept);
    // V3 (P2): yonlu ve uc kademeli Kanli Kabul. Yon komut anindaki nisandir; pencere ve Perfect penceresi CombatCoreRules.
    private readonly DefenseWindow bloodWindow = new DefenseWindow();
    private Vector2 bloodAim = Vector2.right;
    private bool bloodMoving;
    // Acilistaki pencere (sn): pencere acikken katilan Dash bunu hareketli olcuye kisaltir.
    private float bloodWindowSeconds;
    private DefenseOutcomeClass lastBloodOutcome = DefenseOutcomeClass.Whiff;

    // Golge Atilmasi
    private bool demonDashActive;
    private readonly HashSet<EnemyBase> dashHitEnemies = new HashSet<EnemyBase>();
    private readonly List<KeyValuePair<Collider2D, Collider2D>> ignoredPairs = new List<KeyValuePair<Collider2D, Collider2D>>();
    private Collider2D[] ownColliders;
    private Collider2D[] contactBuffer = new Collider2D[16];
    private float restoreCollisionsAt = -1f;

    public bool IsBloodAcceptActive => bloodWindowOpen && Time.time < bloodAcceptUntil;
    /// <summary>Kanli Kabul komut anindaki yonu (birim).</summary>
    public Vector2 BloodAcceptAim => bloodAim;
    /// <summary>Son kapanan Kanli Kabul penceresinin sonuc sinifi.</summary>
    public DefenseOutcomeClass LastBloodAcceptOutcome => lastBloodOutcome;
    /// <summary>V3 Kanli Kabul / Kanli Durus sektor yari acisi: ActionRules.bloodAcceptHalfAngle x silah x perk.</summary>
    public float BloodHalfAngle => DefenseSector.HalfAngle(CombatCore.Actions.Rules, true,
        WeaponArchetypeDefaults.GetParryArcMultiplier(combat != null ? combat.currentWeapon : null),
        PerkStats.Get(PerkStat.DefenseArcMult));
    public bool IsBloodAcceptReady => CombatCore.Actions.Cooldowns.IsReady(BloodKey, CombatCore.Now)
        && CombatCore.Actions.PhaseOf(ActionKind.BloodAccept, CombatCore.Now) == ActionPhase.None;

    public static HeroFormController EnsureFor(GameObject player)
    {
        var existing = player.GetComponent<HeroFormController>();
        return existing != null ? existing : player.AddComponent<HeroFormController>();
    }

    private void Awake()
    {
        combat = GetComponent<PlayerCombat>();
        controller = GetComponent<PlayerController>();
        parrySystem = GetComponent<ParrySystem>();
        ownColliders = GetComponentsInChildren<Collider2D>();
    }

    private void OnEnable()
    {
        if (combat != null) combat.OnAttackHit += HandleAttackHit;
        if (controller != null)
        {
            controller.OnDodgeStarted += HandleDodgeStarted;
            controller.OnDodgeEnded += HandleDodgeEnded;
        }
        HeroFormState.OnFormChanged += HandleFormChanged;
    }

    private void OnDisable()
    {
        if (combat != null) combat.OnAttackHit -= HandleAttackHit;
        if (controller != null)
        {
            controller.OnDodgeStarted -= HandleDodgeStarted;
            controller.OnDodgeEnded -= HandleDodgeEnded;
        }
        HeroFormState.OnFormChanged -= HandleFormChanged;
        RestoreEnemyCollisions();
    }

    private void HandleFormChanged(TempoBladeForm previous, TempoBladeForm current)
    {
        bloodAcceptUntil = -99f;
        bloodWindowOpen = false;
    }

    // ═══════════ Kanli Kabul (Iblis) ═══════════

    /// <summary>
    /// Eski giris noktasi. Parry tusu formda Kanli Kabul'e donusmusse istegi eylem kapisina verir ve true doner.
    /// </summary>
    public bool TryHandleParryInput(Vector2 aimDirection)
    {
        if (!HeroFormTuning.Active.parryReplacedByBloodAccept)
            return false;
        PlayerActionDriver.EnsureFor(gameObject).Request(ActionKind.BloodAccept);
        return true;
    }

    /// <summary>Eski giris: yon tampondaki karardan, yoksa fareden.</summary>
    public bool BeginBloodAcceptAction(ActionDecision decision)
    {
        Vector2 aim = decision.hasAim ? new Vector2(decision.aimX, decision.aimY)
            : (controller != null ? controller.ReadAimDirection() : Vector2.right);
        return BeginBloodAcceptAction(decision, aim);
    }

    /// <summary>
    /// V3 Kanli Kabul karari (tasarim 7): yonu komut anindaki nisan, hazirlik ActionRules.parryPrepSecondsV3, pencere
    /// bloodAcceptWindowSecondsV3 (hareketli x movingParryWindowMultiplier). Bekleme sonuca baglidir ve pencere kapaninca
    /// yazilir (CloseBloodWindow). Perfect sonrasi yeni yonle hemen yeniden Kanli Kabul yasaldir.
    /// </summary>
    public bool BeginBloodAcceptAction(ActionDecision decision, Vector2 aim)
    {
        HeroFormProfile profile = HeroFormTuning.Active;
        if (!profile.parryReplacedByBloodAccept)
            return false;

        if (bloodWindowOpen)
        {
            if (!DefenseOutcomeRules.AllowsRepeat(bloodWindow.Outcome))
                return false;
            CloseBloodWindow(false);
        }

        ActionRules rules = CombatCore.Actions.Rules;
        bloodAim = aim.sqrMagnitude > 0.0001f ? aim.normalized : (controller != null ? controller.ReadAimDirection() : Vector2.right);
        bloodMoving = decision.combinedWith == ActionKind.Dash;
        float window = DefenseOutcomeRules.WindowSeconds(rules, true, bloodMoving);
        bloodWindowSeconds = window;
        // Perk: P03 savunma toparlanmasi V3'te basariya bagli (kisaltan carpan kapanista, uzatan hemen), C03 farkli eyleme gecis.
        ActionSpec spec = ActionSpec.Make(ActionKind.BloodAccept, rules.parryPrepSecondsV3, window, rules.bloodAcceptRecovery)
            .Scaled(1f, DefenseOutcomeRules.BeginRecoveryMultiplier(PerkStats.Get(PerkStat.DefenseRecoveryMult)), rules);
        spec.crossKindWindowShift01 = PerkStats.Get(PerkStat.CrossKindWindowShiftAdd);
        spec.recoveryWindowShift01 = PerkStats.Get(PerkStat.RecoveryWindowShiftAdd);
        // Taban yalniz pencere kapanmadan kesilen eylem icindir (normal basari beklemesi); sonuc beklemesi kapanista yazilir.
        float baseCooldown = DefenseOutcomeRules.Cooldown(rules, DefenseOutcomeClass.Normal, true, bloodMoving) * BloodCooldownMultiplier;
        bloodSerial = CombatCore.Actions.Begin(spec, decision, baseCooldown, CombatCore.Now);
        GetComponent<IsoFacingController>()?.SetActionFacingOverride(bloodAim, spec.windup + window);
        AudioManager.Play(AudioEventId.PlayerParryStart, gameObject);
        return true;
    }

    /// <summary>Form ve perk bekleme orani: profil suresinin kod varsayilanina orani (0.55 sn) x dis carpanlar.</summary>
    private float BloodCooldownMultiplier
    {
        get
        {
            HeroFormProfile profile = HeroFormTuning.Active;
            float formRatio = Mathf.Max(0.05f, profile.bloodAcceptCooldown / 0.55f);
            float perkRatio = parrySystem != null ? parrySystem.externalCooldownMultiplier : 1f;
            return formRatio * perkRatio;
        }
    }

    /// <summary>Eylem cozucusunun evre olaylari: pencere etkin evrede acik.</summary>
    public void OnActionEvent(ActionEvent e)
    {
        // Kanli Kabul suerken katilan Dash (girdi sirasi hareketli bedeli silmez): pencere hareketli olcuye kisalir.
        if (e.kind == ActionKind.Dash && !e.finished)
        {
            RefreshBloodMoving();
            return;
        }
        if (e.kind != ActionKind.BloodAccept || e.serial != bloodSerial)
            return;

        if (e.entered == ActionPhase.Active && !e.finished)
        {
            ActionTimeline lane = CombatCore.Actions.Hand;
            bloodWindowOpen = true;
            bloodAcceptAbsorbed = 0f;
            bloodAcceptUntil = lane.RecoveryStart;
            bloodWindow.Open(CombatCore.Now, DefenseOutcomeRules.PerfectSeconds(CombatCore.Actions.Rules, true));
            Popup("KANLI KABUL", DemonColor, 5.5f);
            bloodAura = BloodAcceptAura.Show(transform, Mathf.Max(0.05f, bloodAcceptUntil - Time.time));
            OnFormAction?.Invoke(HeroFormAction.BloodAcceptStarted);
            return;
        }

        if (e.entered == ActionPhase.Recovery || e.finished)
            CloseBloodWindow(e.cancelled);
    }

    /// <summary>
    /// Hareketli Kanli Kabul mu: Dash icinde basladi ya da Kanli Kabul suerken Dash katildi (ActionResolver.CombinedWith).
    /// Sonradan katilan Dash'te pencere (hazirlikta ya da acikken) hareketli olcuye kisalir; simdiden geriye inmez.
    /// </summary>
    private bool RefreshBloodMoving()
    {
        if (bloodMoving) return true;
        ActionResolver actions = CombatCore.Actions;
        if (actions.CombinedWith(ActionKind.BloodAccept) != ActionKind.Dash) return false;
        bloodMoving = true;
        float now = CombatCore.Now;
        float delta = DefenseOutcomeRules.LateMovingWindowDelta(actions.Rules, bloodWindowSeconds);
        if (delta < 0f && actions.ShortenActive(ActionKind.BloodAccept, -delta, now) && bloodWindowOpen)
            bloodAcceptUntil = actions.Hand.RecoveryStart;
        return true;
    }

    private void CloseBloodWindow(bool cancelled)
    {
        if (!bloodWindowOpen)
            return;
        bloodWindowOpen = false;
        bloodAcceptUntil = -99f;
        DefenseOutcomeClass outcome = bloodWindow.Close();
        lastBloodOutcome = outcome;
        if (cancelled)
            return;

        // V3 sonuca bagli bekleme (bosa / yanlis yon / normal / Perfect 0.05) ve basarisizlikta Gard (Kanli Durus) kilidi.
        ActionResolver actions = CombatCore.Actions;
        ActionRules rules = actions.Rules;
        float now = CombatCore.Now;
        bool moving = RefreshBloodMoving();
        float seconds = DefenseOutcomeRules.Cooldown(rules, outcome, true, moving);
        // V3 P9: indirim yalniz basariya; bosa / yanlis yon cezasi kisalmaz ve iade almaz.
        float mult = DefenseOutcomeRules.OutcomeCooldownMultiplier(outcome, BloodCooldownMultiplier);
        bool refundable = DefenseOutcomeRules.RefundableCooldown(outcome);
        // Baglam bedeli cozucude korunur; hareketli basarida tablo degeri (x1.5) Birlesik carpaninin yerine (cift bedel yok).
        if (!actions.SetOutcomeCooldown(ActionKind.BloodAccept, seconds, mult, moving && DefenseOutcomeRules.IsSuccess(outcome), refundable))
            actions.Cooldowns.Start(BloodKey, seconds * mult, now, refundable);
        float guardLock = DefenseOutcomeRules.GuardLockAfter(rules, outcome, true, rules.bloodAcceptRecovery);
        if (guardLock > 0f)
            actions.Lock(ActionKind.Guard, guardLock, now, ActionLockClass.DefenseMiss);
        if (DefenseOutcomeRules.AllowsRepeat(outcome))
        {
            actions.AllowRepeat(ActionKind.BloodAccept);
            actions.ShortenRecovery(ActionKind.BloodAccept, 1f, now);
        }
        else
        {
            // V3 P9 P03: basarili kabulun normal toparlanmasi kisalir.
            float cut = DefenseOutcomeRules.SuccessRecoveryCut(outcome, PerkStats.Get(PerkStat.DefenseRecoveryMult));
            if (cut > 0f) actions.ShortenRecovery(ActionKind.BloodAccept, cut, now);
        }

        if (outcome == DefenseOutcomeClass.Whiff && bloodAcceptAbsorbed <= 0f)
        {
            lastEmptyBloodEnd = now;
            emptyBloodSerial++;
        }
    }

    /// <summary>
    /// V3 yonlu Kanli Kabul (ThreatBridge.ApplyHit, hasardan once): pencere acik, tehdit acik ve kabul edilebilir
    /// (ThreatInfo.bloodAcceptable), temas sektor icinde ise tehdit BloodAccepted olur ve kademe (Normal / Perfect) yazilir.
    /// Perfect kabul edilebilir saldirida can hasari yoktur (ThreatRecord.fullyAbsorbed). Odul (BloodAccept olgusu; buyukluk
    /// engellenenin donusen kismi) burada, tehdit basina bir kez. Sektor disi korumaz: pencere basina bir BloodAcceptFailed.
    /// approach sifirsa (yon bilinmiyor) sektor icinde sayilir. Donen deger: ilk cozum bu cagrida mi.
    /// </summary>
    public bool TryAcceptThreat(int threatId, Vector2 approach, float damage, EnemyBase attacker)
    {
        if (!IsBloodAcceptActive) return false;
        ThreatRecord rec = CombatCore.Threats.Get(threatId);
        if (rec == null || !rec.IsOpen) return false;
        if (!rec.info.bloodAcceptable) return false; // kabul edilemez saldiri: tam hasar (yanlis yon degil)

        float now = CombatCore.Now;
        bool inSector = approach.sqrMagnitude < 0.0001f
            || DefenseSector.Contains(bloodAim.x, bloodAim.y, approach.x, approach.y, BloodHalfAngle);
        DefenseOutcomeClass tier = bloodWindow.Classify(inSector, now, PerkHooks.PerfectParryWindowBonus(threatId));
        if (tier == DefenseOutcomeClass.WrongDirection)
        {
            if (bloodWindow.ConsumeWrongDirectionReport())
            {
                AudioManager.Play(AudioEventId.PlayerParryFail, gameObject);
                ThreatBridge.Publish(CombatFactKind.BloodAcceptFailed, threatId, 0f, attacker);
            }
            return false;
        }

        ThreatResolution res = CombatCore.Threats.Defend(threatId, ThreatOutcome.BloodAccepted, now);
        if (!res.defended || !res.first) return false;

        bloodWindow.Commit(tier);
        rec.defenseClass = tier;
        BloodAcceptResult br = BloodAcceptMath.Resolve(CombatCore.Actions.Rules, tier, damage);
        rec.fullyAbsorbed = br.noDamage;
        if (br.noDamage)
        {
            // Hasar yolu hic calismayacak: emilen burada sayilir (pencere bos sayilmaz).
            bloodAcceptAbsorbed += br.absorbed;
            if (bloodAura != null) bloodAura.Absorb();
        }
        if (tier == DefenseOutcomeClass.Perfect)
            CombatCore.Actions.AllowRepeat(ActionKind.BloodAccept);

        ThreatBridge.Publish(CombatFactKind.BloodAccept, threatId, br.converted, attacker);
        Popup(tier == DefenseOutcomeClass.Perfect ? "KUSURSUZ KABUL" : "KAN EMİLDİ", DemonColor, 6f);
        OnFormAction?.Invoke(HeroFormAction.BloodAbsorbed);
        return true;
    }

    /// <summary>Hata olgusu (ThreatBridge): son bos Kanli Kabul penceresi "window" sn icinde kapandiysa pencere basina bir kez true.</summary>
    public bool ConsumeEmptyBloodAcceptMistake(float now, float window)
    {
        if (emptyBloodSerial == 0 || emptyBloodConsumed == emptyBloodSerial) return false;
        if (now - lastEmptyBloodEnd > window) return false;
        emptyBloodConsumed = emptyBloodSerial;
        return true;
    }

    /// <summary>
    /// PlayerCombat.TakeDamage cagirir. Kanli Kabul aciksa hasari azaltir (bedel korunur: hasarin bir kismi yine alinir).
    /// Odul (Tempo butcesi, Karsilik Gucu, Nabiz) BloodAccept olgusundan gelir ve her tehdit icin bir kez verilir.
    /// skipTempoPenalty = true ise hasar tempo cezasi uygulanmaz.
    /// </summary>
    public float ModifyIncomingDamage(float amount, out bool skipTempoPenalty)
    {
        skipTempoPenalty = false;
        if (amount <= 0f)
            return amount;

        ActionRules rules = CombatCore.Actions.Rules;
        int threatId = combat != null ? combat.IncomingThreatId : 0;
        ThreatRecord rec = threatId != 0 ? CombatCore.Threats.Get(threatId) : null;
        if (rec != null)
        {
            // V3: tehdit kimligi bilinen darbe yalniz bu tehdit Kanli Kabul ile karsilandiysa azalir (yon, uygunluk ve kademe
            // TryAcceptThreat'te). Odul orada verildi. Yanlis yon / kabul edilemez saldiri tam hasar alir.
            if (rec.outcome != ThreatOutcome.BloodAccepted)
                return amount;
            DefenseOutcomeClass tier = rec.defenseClass == DefenseOutcomeClass.Perfect ? DefenseOutcomeClass.Perfect : DefenseOutcomeClass.Normal;
            BloodAcceptResult br = BloodAcceptMath.Resolve(rules, tier, amount);
            bloodAcceptAbsorbed += br.absorbed;
            skipTempoPenalty = true;
            if (bloodAura != null)
                bloodAura.Absorb();
            return br.taken;
        }

        // Kimliksiz darbe (dogrudan IDamageable.TakeDamage: patlama, tuzak zehri, bag, mermi parcasi): V3 Kanli Kabul yonlu
        // ve uygunluga bagli (ThreatInfo.bloodAcceptable; alan saldirisi kabul edilemez). Yonu ve turu bilinmeyen darbe
        // kabul edilmez: tam hasar, BloodAccept olgusu yok (inceleme: eski V2 yolu yonsuz %50 ve odul veriyordu).
        return amount;
    }

    // ═══════════ Can calma (Iblis) ═══════════

    private void HandleAttackHit(PlayerAttackHitFeedbackData data)
    {
        HeroFormProfile profile = HeroFormTuning.Active;
        if (profile.lifeStealFraction <= 0f || combat == null || data.healthDamage <= 0f)
            return;

        TempoManager.TempoTier tier = TempoManager.Instance != null ? TempoManager.Instance.CurrentTier : TempoManager.TempoTier.T0;
        if (tier < profile.lifeStealMinTier)
            return;

        // Can calma gercek dogrudan hasar uzerinden (data.healthDamage = uygulanan can hasari); I01 carpani tavanli.
        combat.Heal(data.healthDamage * profile.lifeStealFraction * PerkStats.Get(PerkStat.LifeStealMult));
    }

    // ═══════════ Riposte (Insan) ═══════════
    // V3 (tasarim 4.4): temel Riposte otomatik DEGILDIR. Eski otomatik karsi vurus (riposteOnMeleeParry) kaldirildi;
    // profil alanlari kayit/asset uyumlulugu icin durur ama okunmaz. Manuel karsilik: basarili Parry'den sonra o dusmana
    // oyuncunun kendi saldirisi riposteWindowSeconds icinde isabet ederse Riposte olgusu (SkillFactProducers).

    /// <summary>Manuel Riposte gerceklesti (SkillFactProducers): yalniz gosterim ve Savas Okuyucu olayi.</summary>
    public void NotifyManualRiposte(bool perfect)
    {
        Popup(perfect ? "KUSURSUZ RİPOSTE" : "RİPOSTE", HumanColor, 6f);
        OnFormAction?.Invoke(HeroFormAction.Riposte);
    }

    // ═══════════ Dash ═══════════

    private void HandleDodgeStarted(Vector2 direction)
    {
        HeroFormProfile profile = HeroFormTuning.Active;

        // V3 Dash evreleri (tasarim 5): form penceresi Dash'in kendi dokunulmazligini uzatir (baslangic evresinde dokunulmazlik
        // yok, hareket sonunu asmaz); eskiden Dash'in ilk karesinden baslayip butun hareketi kapliyordu.
        // V3 P9 sayi uzlasmasi: eski serilestirilmis formDodgeInvulnerability (Insan 0.2) plan bolum 3'un 0.16 sn Dash
        // dokunulmazligini uzatmasin diye yeni alan okunur (kod varsayilani 0).
        if (profile.formDodgeInvulnerabilityV3 > 0f && controller != null)
            controller.GrantDashInvulnerability(profile.formDodgeInvulnerabilityV3);

        if (profile.nearMissThreshold > 0f)
            TryNearMiss(profile);

        if (profile.dashPassesThroughEnemies || profile.dashContactDamageMultiplier > 0f)
        {
            dashRoot = CombatCore.Facts.NewRoot();
            RestoreEnemyCollisions();
            demonDashActive = true;
            dashHitEnemies.Clear();
            if (profile.dashPassesThroughEnemies)
                IgnoreNearbyEnemyCollisions();
        }
    }

    private void HandleDodgeEnded()
    {
        if (!demonDashActive)
            return;

        demonDashActive = false;
        // Dusmanin icinde biterse itilip sikismasin diye kisa sure sonra geri ac.
        restoreCollisionsAt = Time.time + 0.15f;
    }

    private void TryNearMiss(HeroFormProfile profile)
    {
        float radiusSq = profile.nearMissRadius * profile.nearMissRadius;
        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        if (enemies == null)
            return;

        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyBase enemy = enemies[i];
            if (enemy == null || enemy.IsDying)
                continue;
            if (((Vector2)enemy.transform.position - (Vector2)transform.position).sqrMagnitude > radiusSq)
                continue;

            var telegraph = enemy.GetComponent<EnemyAttackTelegraph>();
            if (telegraph == null || !telegraph.IsWarning || telegraph.TimeUntilHit > profile.nearMissThreshold)
                continue;

            // Yalniz his (yavas cekim). Odul (Karsilik Gucu, Tempo) gercek sonuctan gelir: tehdit hic degmeden ya da
            // dokunulmazlikla gecerse LastMomentDodge olgusu (ThreatBridge).
            ImpactDirector.Emphasis(profile.nearMissTimeScale, profile.nearMissSlowSeconds);
            OnFormAction?.Invoke(HeroFormAction.NearMiss);
            return;
        }
    }

    private void IgnoreNearbyEnemyCollisions()
    {
        if (ownColliders == null || ownColliders.Length == 0)
            return;

        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        if (enemies == null)
            return;

        const float range = 8f;
        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyBase enemy = enemies[i];
            if (enemy == null || ((Vector2)enemy.transform.position - (Vector2)transform.position).sqrMagnitude > range * range)
                continue;

            foreach (Collider2D enemyCollider in enemy.GetComponentsInChildren<Collider2D>())
            {
                if (enemyCollider == null || enemyCollider.isTrigger)
                    continue;
                foreach (Collider2D own in ownColliders)
                {
                    if (own == null || own.isTrigger)
                        continue;
                    Physics2D.IgnoreCollision(own, enemyCollider, true);
                    ignoredPairs.Add(new KeyValuePair<Collider2D, Collider2D>(own, enemyCollider));
                }
            }
        }
    }

    private void RestoreEnemyCollisions()
    {
        restoreCollisionsAt = -1f;
        foreach (var pair in ignoredPairs)
        {
            if (pair.Key != null && pair.Value != null)
                Physics2D.IgnoreCollision(pair.Key, pair.Value, false);
        }
        ignoredPairs.Clear();
    }

    private void FixedUpdate()
    {
        if (restoreCollisionsAt > 0f && Time.time >= restoreCollisionsAt)
            RestoreEnemyCollisions();

        if (!demonDashActive || combat == null)
            return;

        HeroFormProfile profile = HeroFormTuning.Active;
        if (profile.dashContactDamageMultiplier <= 0f)
            return;

        // Perk: I02 Vahsi Icgudu temas kontrolu (yaricap, tavanli).
        float contactRadius = profile.dashContactRadius * PerkStats.Get(PerkStat.ShadowContactRadiusMult);
        int count = CombatPhysicsQueryUtility.OverlapCircleAllLayers(transform.position, contactRadius, ref contactBuffer, 16);
        for (int i = 0; i < count; i++)
        {
            Collider2D hit = contactBuffer[i];
            if (hit == null)
                continue;
            EnemyBase enemy = hit.GetComponentInParent<EnemyBase>();
            if (enemy == null || enemy.IsDying || !dashHitEnemies.Add(enemy))
                continue;

            Vector2 dir = (Vector2)enemy.transform.position - (Vector2)transform.position;
            float before = enemy.CurrentHealth;
            EnemyDamageUtility.ApplyDamage(enemy, combat.GetFormBaseHitDamage() * profile.dashContactDamageMultiplier,
                EnemyDamageSource.DashAttack, gameObject, dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right,
                isDashAttack: true, breakIsDefenseOutcome: true); // savunma Dash'i: kirilma butceyi yenilemez
            float dealt = Mathf.Max(0f, before - enemy.CurrentHealth);
            if (dealt > 0f)
                CombatCore.Publish(CombatFactKind.ShadowLungeHit, dashRoot != 0 ? dashRoot : CombatCore.Facts.NewRoot(), dealt,
                    0, ThreatBridge.EntityId(enemy), ThreatBridge.QualityOf(enemy), enemy);
            if (DamagePopupManager.Instance != null)
                DamagePopupManager.Instance.CreateHitParticle(enemy.transform.position);
        }
    }

    // ═══════════ Infaz ═══════════

    /// <summary>FinisherExecutor infaz bittikten sonra cagirir (Iblis: kan patlamasi).</summary>
    public void OnFinisherCompleted(Vector2 center, ICollection<EnemyBase> alreadyHit, float baseDamage)
    {
        HeroFormProfile profile = HeroFormTuning.Active;
        if (profile.finisherAreaRadius <= 0f)
            return;

        float radiusSq = profile.finisherAreaRadius * profile.finisherAreaRadius;
        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        if (enemies == null)
            return;

        // Liste hasar sirasinda degisebilir (olen dusmanlar cikar); kopya uzerinde dolas.
        var snapshot = new List<EnemyBase>(enemies);
        foreach (EnemyBase enemy in snapshot)
        {
            if (enemy == null || enemy.IsDying || (alreadyHit != null && alreadyHit.Contains(enemy)))
                continue;
            Vector2 offset = (Vector2)enemy.transform.position - center;
            if (offset.sqrMagnitude > radiusSq)
                continue;

            EnemyDamageUtility.ApplyDamage(enemy, baseDamage * profile.finisherAreaDamageMultiplier, EnemyDamageSource.PlayerFinisher,
                gameObject, offset.sqrMagnitude > 0.0001f ? offset.normalized : Vector2.right, isFinisher: true);
            if (DamagePopupManager.Instance != null)
                DamagePopupManager.Instance.CreateHitParticle(enemy.transform.position);
        }

        ImpactDirector.Jolt(4f, 0.25f);
        Popup("KAN PATLAMASI", DemonColor, 7f);
        OnFormAction?.Invoke(HeroFormAction.BloodBurst);
    }

    private void Popup(string text, Color color, float size)
    {
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.2f, text, color, size);
    }
}
