using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Suikastci - karar motorunda (F3, belge 10.2). Veteran. Gorunmez dolasir, oyuncunun cevresinde yoldaslarinin
/// birakmadigi en genis bosluga (kacis yolunu tamamen kapatmadan) yerlesir, gorunur olup kisa saplamayla atilir,
/// sonra geri cekilip yeniden gizlenir. Veteran: oyuncu surekli kaciyorsa/ayni komboyu tekrarliyorsa yan saplama.
/// T3'te iskalayan/parry'lenen saldiridan sonra cezalandirma penceresi (gorunur, yavas): okunabilir aciklik.
/// Elit Golge Yankisi (AssassinShadowEcho): iki darbelik aldatmaca; her darbe adil uyari ve tehdit tasir.
/// Gardi yoktur (belge 10.4).
/// V3 P6 (tasarim 6.1 Assassin regresyonu): gizlilik katmanlari AssassinStealth kuralindan (konumlanmada neredeyse
/// gorunmez, hazirlikta kisa siluet + ses, taahhutten sonra ve atilmada belirgin, toparlanmada acik; az dusman / yalniz
/// Assassin'ler kalinca kismi). Atilma once govdeyi tasir, bicak govde varinca savrulur (gercek temas: yonlu Parry ve
/// Clash bu savurusla); Parry ve kaybedilen Clash gizliligi bozar (Perfect daha uzun), Perfect atilmayi keser.
/// </summary>
public class EnemyAssassin : EnemyBrain
{
    [System.Serializable]
    public class AssassinTempoConfig
    {
        [Tooltip("Kullanilmiyor (F3): gorunur olma (uyari) suresi tempoyla kisalmaz.")]
        public TempoTierFloatValue preAttackVisibleMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 0.9f, t2 = 0.78f, t3 = 0.78f };
        public TempoTierFloatValue attackCooldownMultiplier = new TempoTierFloatValue { t0 = 1f, t1 = 1f, t2 = 0.9f, t3 = 0.9f };
        public TempoTierFloatValue orbitDistance = new TempoTierFloatValue { t0 = 0f, t1 = 0.8f, t2 = 1.25f, t3 = 1.45f };
        public TempoTierFloatValue orbitRefreshInterval = new TempoTierFloatValue { t0 = 99f, t1 = 0.7f, t2 = 0.4f, t3 = 0.3f };
        public float t3DoubleRepositionChance = 0.35f;
        public float t3PunishWindowDuration = 1.1f;
        public float t3PunishSpeedMultiplier = 0.55f;
        public float shortRepositionDistance = 1f;
        public float shortRepositionDuration = 0.08f;
    }

    [Header("Assassin Settings")]
    public float detectionRange = 8f;
    public float attackRange = 1.4f;
    public float attackDamage = 20f;
    public float attackCooldown = 2.5f;
    public float retreatDuration = 1.6f;

    [Header("Visibility")]
    public float invisibleAlpha = 0f;
    public float semiVisibleAlpha = 0.3f;
    [Tooltip("Kullanilmiyor (F3): uyari hamle verisinden (en az adil taban).")]
    public float preAttackVisibleTime = 0.15f;

    [Header("Kilic supurmesi")]
    public float bladeSwingArc = 140f;
    public float bladeSwingSeconds = 0.1f;

    [Header("Tempo")]
    public AssassinTempoConfig tempoConfig = new AssassinTempoConfig();

    [Header("Animation")]
    [SerializeField] private float deathAnimDuration = 0.5f;

    private float retreatUntil = -1f;
    private float punishWindowEndTime;
    private float nextEliteShadowEchoTime;
    private bool lastStrikeLanded;
    private Coroutine echoRoutine;
    private float currentAlpha = -1f;
    private Collider2D[] attackHitBuffer = new Collider2D[16];
    // V3 P6 gizlilik: bozuk kaldigi son an (toparlanma kuyrugu, Parry/Clash ifsasi, T3 cezalandirma), son katman.
    private float exposedUntil = -1f;
    private StealthTier lastTier = StealthTier.Hidden;
    // Eski yan dolasma (orbitDistance / orbitRefreshInterval): gizliyken yan degistirir.
    private int orbitSide = 1;
    private float nextOrbitRefreshTime;

    private static StealthRules Stealth => CombatCore.Rules.enemy.stealth;

    protected override EnemyArchetype Archetype => EnemyArchetype.Assassin;
    protected override float DetectRange => detectionRange;
    protected override float BaseMoveSpeed =>
        (enemyData != null ? enemyData.moveSpeed : 3f) * (IsPunishWindowActive() ? tempoConfig.t3PunishSpeedMultiplier : 1f);
    protected override float ExtraCooldownScale =>
        tempoConfig.attackCooldownMultiplier.Evaluate(CurrentTempoTier) * Mathf.Max(0.3f, attackCooldown / 2.5f);

    protected override void Start()
    {
        base.Start();
        deathDelay = ResolveDeathAnimationDelay(deathAnimDuration);
        SetAlpha(invisibleAlpha);
    }

    protected override void OnMovesBuilt(List<AttackDefinition> moves)
    {
        foreach (AttackDefinition m in moves)
        {
            if (!m.IsAttack) continue;
            m.reach = attackRange;
            m.arcDegrees = bladeSwingArc;
            m.active = Mathf.Max(0.08f, bladeSwingSeconds);
            m.maxRange = Mathf.Max(m.maxRange, attackRange * 2.5f);
        }

        if (HasEliteMechanic(EliteMechanicType.AssassinShadowEcho) && ActiveEliteProfile != null && ActiveEliteProfile.assassinShadowEcho != null)
        {
            EliteAssassinShadowEchoSettings s = ActiveEliteProfile.assassinShadowEcho;
            moves.Add(new AttackDefinition
            {
                id = "shadow_echo", motionIndex = EnemyMoveLibrary.MotionThrust, weight = ThreatWeight.Light, parryable = true,
                clashable = true, dodgeable = true, clashPower = 1f, windup = 0.3f, commitAt01 = 0.5f,
                active = s.entryDashDuration + 2f * (Mathf.Max(0.22f, s.entryDashDuration + 0.05f) + 0.05f) + s.halfBeatDelay,
                recovery = 0.4f, trackSeconds = 0.15f, trackDegreesPerSecond = 300f, minRange = 0f, maxRange = attackRange * 3f,
                cooldown = attackCooldown * 1.65f, damageMultiplier = s.strikeDamageMultiplier, reach = s.strikeRadius,
                arcDegrees = 360f, threatCost = 1, baseWeight = 1.4f, tags = AttackTag.AntiParry, minIntelligence = EnemyIntelligence.Instinct
            });
        }
    }

    protected override float MoveDamage(AttackDefinition move) => GetEffectiveDamage(attackDamage) * Mathf.Max(0f, move.damageMultiplier);

    protected override void Update()
    {
        base.Update();
        RefreshVisibility();
    }

    // ───────────────────────── hamleler ─────────────────────────

    // Golge yankisi zinciri hazirlikta (taahhutten once) kurulur: kose sirasi ve gercek/yanki sirasi sonradan degismez.
    private int echoFirstIndex;
    private int echoSecondIndex;
    private bool echoRealFirst;

    protected override void OnMovePrepare(AttackDefinition move, float windup)
    {
        // V3 P6: gorunurluk hazirligin evresinden (RefreshVisibility -> AssassinStealth): once siluet + ses, taahhutte tam.
        lastStrikeLanded = false;
        if (move != null && move.id == "shadow_echo")
        {
            echoFirstIndex = (int)(Roll01() * EchoOffsets.Length) % EchoOffsets.Length;
            echoSecondIndex = (echoFirstIndex + 1 + (int)(Roll01() * (EchoOffsets.Length - 1))) % EchoOffsets.Length;
            echoRealFirst = Roll01() < 0.5f;
        }
    }

    protected override void ExecuteCommit(AttackDefinition move)
    {
        if (move.id == "shadow_echo")
        {
            if (echoRoutine != null) StopCoroutine(echoRoutine);
            // Taahhut ani: zincirin merkez noktasi burada saklanir (sonradan yeniden nisan yok).
            Vector2 committedCenter = PlayerTransform != null ? (Vector2)PlayerTransform.position : (Vector2)transform.position;
            echoRoutine = StartCoroutine(EliteShadowEchoRoutine(committedCenter));
            return;
        }
        base.ExecuteCommit(move);
    }

    protected override void OnSwingResult(AttackDefinition move, EnemyPlayerHitResult result)
    {
        if (result.damaged) lastStrikeLanded = true;
        base.OnSwingResult(move, result);
    }

    protected override void OnMoveRecover(AttackDefinition move)
    {
        retreatUntil = Time.time + retreatDuration;
        // V3 P6: saldiridan sonra toparlanma acik, ardindan kisa kuyruk (gizlenmeye donus gorulur).
        if (move.IsAttack) Expose(move.recovery + Stealth.exposedTailSeconds);
        if (move.IsAttack && CurrentTempoTier == TempoManager.TempoTier.T3 && !lastStrikeLanded)
            EnterPunishWindow();
    }

    protected override void OnMoveInterrupted(AttackDefinition move, bool feint)
    {
        if (echoRoutine != null) { StopCoroutine(echoRoutine); echoRoutine = null; }
        if (CurrentTempoTier == TempoManager.TempoTier.T3 && !feint)
            EnterPunishWindow();
    }

    // V3 P6: Parry gizliligi bozar (Perfect daha uzun; Perfect atilmayi zaten keser: tepki plani). Kaybedilen ezici Clash da.
    protected override void OnParryReactionResolved(bool perfect, EnemyParryReactionPlan plan, bool broke)
    {
        Expose(AssassinStealth.RevealSeconds(perfect, false, Stealth));
        if (perfect && DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.6f, "GİZLİLİK BOZULDU", new Color(0.8f, 0.55f, 1f), 4.5f);
    }

    protected override void OnClashChainCut() { Expose(AssassinStealth.RevealSeconds(false, true, Stealth)); }

    private void Expose(float seconds)
    {
        if (seconds > 0f) exposedUntil = Mathf.Max(exposedUntil, Time.time + seconds);
    }

    // ───────────────────────── konumlanma ─────────────────────────

    protected override void TickPositioning(float now, float dist, bool refused)
    {
        if (PlayerTransform == null) { Motor.Stop(); return; }
        Vector2 pp = PlayerTransform.position;
        Vector2 self = transform.position;
        float speed = GetEffectiveMoveSpeed(BaseMoveSpeed);

        if (now < retreatUntil)
        {
            Motor.MoveDirection(self - pp, speed * 1.2f);
            return;
        }

        // Yan aci: yoldaslarin birakmadigi en genis bosluk (kacis yolunu kapatmadan).
        Vector2 from = self - pp;
        float selfAngle = Mathf.Atan2(from.y, from.x) * Mathf.Rad2Deg;
        CombatDirector d = CombatDirector.EnsureInstance();
        bool sealing = false;
        float angle = d != null
            ? EscapeLanes.ChooseHoldAngle(selfAngle, d.AnglesAroundPlayer(this, pp), d.MinEscapeGap, 220f * Time.deltaTime, out sealing)
            : selfAngle;
        // V3 P6: gizliyken biraz daha yakin halka (atilma oncusu govdeyi erisime tasir) ve eski yan dolasma: tempo kademesine
        // gore yan degistirir (orbitRefreshInterval), aci kacis yolu kuralinin verdigi aciya eklenir.
        float orbit = tempoConfig.orbitDistance.Evaluate(CurrentTempoTier);
        float ring = attackRange * (refused ? 2.6f : 1.65f) + orbit * 0.5f;
        if (sealing) ring += 1.5f;
        if (orbit > 0f && now >= nextOrbitRefreshTime)
        {
            nextOrbitRefreshTime = now + Mathf.Max(0.1f, tempoConfig.orbitRefreshInterval.Evaluate(CurrentTempoTier));
            orbitSide = Roll01() < 0.5f ? -1 : 1;
        }
        if (orbit > 0f && !sealing) angle += orbitSide * Mathf.Atan2(orbit, Mathf.Max(0.5f, ring)) * Mathf.Rad2Deg;
        float rad = angle * Mathf.Deg2Rad;
        Vector2 target = pp + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * ring;
        Motor.MoveTo(target, speed, 0.15f);
    }

    // ───────────────────────── elit golge yankisi ─────────────────────────

    private static readonly Vector2[] EchoOffsets = { new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, -1f), new Vector2(1f, 1f) };

    private IEnumerator EliteShadowEchoRoutine(Vector2 playerPos)
    {
        EliteAssassinShadowEchoSettings settings = ActiveEliteProfile != null ? ActiveEliteProfile.assassinShadowEcho : null;
        if (settings == null || PlayerTransform == null)
            yield break;

        EmitCombatAction(EnemyCombatActionType.Dash);
        SetAlpha(0f);

        // Sira hazirlikta secildi, merkez taahhut aninda saklandi.
        bool realFirst = echoRealFirst;
        Vector2 realPos = playerPos + EchoOffsets[echoFirstIndex].normalized * settings.offsetDistance;
        Vector2 echoPos = playerPos + EchoOffsets[echoSecondIndex].normalized * settings.offsetDistance;
        if (!realFirst) { Vector2 t = realPos; realPos = echoPos; echoPos = t; }

        yield return EntryDashTo(playerPos, settings);
        yield return PerformEliteShadowStrike(realFirst ? realPos : echoPos, realFirst, settings);
        yield return new WaitForSeconds(settings.halfBeatDelay);
        yield return PerformEliteShadowStrike(realFirst ? echoPos : realPos, !realFirst, settings);
        echoRoutine = null;
    }

    private IEnumerator PerformEliteShadowStrike(Vector2 strikePosition, bool realStrike, EliteAssassinShadowEchoSettings settings)
    {
        // Alt darbe yeni hedef secer: bu yuzden KENDI uyari/taahhut penceresi vardir. Hedef uyari basinda secilir ve
        // kilitlenir (izleme penceresi sifir); uyaridan sonra yeniden nisan yok, uyari tam adil taban kadar surer.
        Vector2 strikeTarget = PlayerTransform != null ? (Vector2)PlayerTransform.position : strikePosition;
        // Her darbe (gercek ya da yanki) ayni adil uyariyi gosterir; yankinin tehdidi bos gecer (aldatmaca, taahhut oncesi).
        float windup = CombatRules.FairWindup(settings.entryDashDuration + 0.05f);
        TelegraphAttack(windup, strikeTarget - strikePosition, Vector2.Distance(strikePosition, strikeTarget) + settings.strikeRadius,
            60f, false, AttackMotion.Thrust, realStrike ? "shadow_real" : "shadow_echo");
        EmitCombatAction(EnemyCombatActionType.Attack);
        if (realStrike)
        {
            transform.position = strikePosition;
            SetAlpha(0.85f);
            yield return new WaitForSeconds(Mathf.Max(0f, windup - settings.entryDashDuration));
            yield return LungeTo(strikeTarget, settings.entryDashDuration);
        }
        else
        {
            SpawnEchoBody(strikePosition, settings);
            SupportPulseVisualUtility.SpawnPulse(strikeTarget, 0.08f, settings.strikeRadius, 0.1f, settings.echoColor);
            yield return new WaitForSeconds(windup);
        }

        yield return new WaitForSeconds(0.05f);

        if (!realStrike)
        {
            ExpireOwnThreats();
            yield break;
        }

        ThreatBridge.MarkActive(CurrentThreatId); // vurus indi (oyuncu alanda olmasa da)
        int hitCount = CombatPhysicsQueryUtility.OverlapCircleAllLayers(strikeTarget, settings.strikeRadius, ref attackHitBuffer, 16);
        for (int i = 0; i < hitCount; i++)
        {
            // Ertelenen (takas) darbe: isabet bayragi darbe gercekten uygulaninca yazilir.
            EnemyPlayerHitResult hitResult = EnemyPlayerHitUtility.ApplyMeleeHit(this, attackHitBuffer[i], strikeTarget,
                GetEffectiveDamage(attackDamage) * settings.strikeDamageMultiplier, false, CurrentThreatId,
                landed => { if (landed.damaged) lastStrikeLanded = true; });
            if (!hitResult.isPlayer) continue;
            if (hitResult.damaged) lastStrikeLanded = true;
            if (hitResult.parried) Stun(settings.heavyParryStun);
            break;
        }
    }

    private IEnumerator EntryDashTo(Vector2 playerPos, EliteAssassinShadowEchoSettings settings)
    {
        Vector2 toPlayer = (playerPos - (Vector2)transform.position).normalized;
        if (toPlayer.sqrMagnitude <= 0.001f) yield break;
        Vector2 start = transform.position;
        Vector2 end = start + toPlayer * settings.entryDashDistance;
        float elapsed = 0f;
        while (elapsed < settings.entryDashDuration)
        {
            elapsed += Time.deltaTime;
            transform.position = Vector2.Lerp(start, end, elapsed / settings.entryDashDuration);
            yield return null;
        }
    }

    private IEnumerator LungeTo(Vector2 target, float duration)
    {
        Vector2 start = transform.position;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            transform.position = Vector2.Lerp(start, target, elapsed / Mathf.Max(0.01f, duration));
            yield return null;
        }
    }

    private static readonly Vector2 EchoGhostSize = new Vector2(1.2f, 1.8f);

    private void SpawnEchoBody(Vector2 position, EliteAssassinShadowEchoSettings settings)
    {
        GameObject echoObject = new GameObject("AssassinShadowEcho");
        echoObject.transform.position = position;
        SpriteRenderer ghost = echoObject.AddComponent<SpriteRenderer>();
        ghost.sprite = TempoUITheme.SoftGlow;
        ghost.sortingOrder = -1;
        ghost.color = new Color(settings.echoColor.r, settings.echoColor.g, settings.echoColor.b, Mathf.Max(0.45f, settings.echoColor.a));
        Vector2 glowSize = ghost.sprite.bounds.size;
        echoObject.transform.localScale = new Vector3(
            EchoGhostSize.x / Mathf.Max(0.0001f, glowSize.x),
            EchoGhostSize.y / Mathf.Max(0.0001f, glowSize.y),
            1f);
        Destroy(echoObject, Mathf.Max(0.18f, settings.halfBeatDelay + 0.12f));
    }

    // ───────────────────────── gorunurluk ─────────────────────────

    private void RefreshVisibility()
    {
        if (IsDying) return;
        EnemyBrainState s = BrainState;
        if (s == EnemyBrainState.Commit && echoRoutine != null) return; // yanki kendi gorunurlugunu yonetir
        float now = Time.time;
        if (IsPunishWindowActive()) exposedUntil = Mathf.Max(exposedUntil, punishWindowEndTime);
        int count;
        bool onlyAssassins;
        CountRoom(out count, out onlyAssassins);
        AttackDefinition m = CurrentMove;
        StealthTier tier = AssassinStealth.Tier(new StealthInput
        {
            state = s, prepareProgress01 = Machine.Progress01(now), attackMove = m != null && m.IsAttack, now = now,
            exposedUntil = exposedUntil, activeEnemies = count, onlyStealthersRemain = onlyAssassins, dying = IsDying
        }, Stealth);
        // Ses ipucu: gizliden siluete gecerken bir kez (gorunmezlik kacinilmaz hasar degildir).
        // Katalogda Assassin saldiri sesi yoksa prosedurel bicak hisirtisi (PlayerWhiff) yer tutucudur (yeni ses uretimi yok).
        if (AssassinStealth.CueOnEnter(lastTier, tier) && !AudioManager.Play(AudioEventId.EnemyAttack, gameObject, transform.position))
            AudioManager.Play(AudioEventId.PlayerWhiff, gameObject, transform.position);
        lastTier = tier;
        // Eski serilestirilmis alanlar (invisibleAlpha / semiVisibleAlpha) prefab'da kalir; V3 katman alfasi kuraldan.
        SetAlpha(AssassinStealth.Alpha(tier, Stealth));
    }

    /// <summary>Odadaki canli dusman sayisi ve hepsi Assassin mi (kismi gorunurluk girdisi; eski kural).</summary>
    private static void CountRoom(out int count, out bool onlyAssassins)
    {
        count = 0;
        onlyAssassins = false;
        if (RoomManager.Instance == null) return;
        var enemies = RoomManager.Instance.activeEnemies;
        bool all = true;
        foreach (var enemy in enemies)
        {
            if (enemy == null) continue;
            count++;
            if (enemy.GetComponent<EnemyAssassin>() == null) all = false;
        }
        onlyAssassins = count > 0 && all;
    }

    private void SetAlpha(float alpha)
    {
        if (Mathf.Approximately(alpha, currentAlpha)) return;
        currentAlpha = alpha;
        NotifyVisualAlpha(alpha); // 3D model: gorunmezken yalniz gozler
    }

    private void EnterPunishWindow() { punishWindowEndTime = Time.time + tempoConfig.t3PunishWindowDuration; }
    private bool IsPunishWindowActive() => Time.time < punishWindowEndTime;

    protected override void OnDeathAnimationStart()
    {
        base.OnDeathAnimationStart();
        if (echoRoutine != null) { StopCoroutine(echoRoutine); echoRoutine = null; }
        SetAlpha(1f);
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.5f, 0f, 0.5f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
