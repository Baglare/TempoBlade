using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Profil tabanli boss hamleleri (Docs/design/boss-saldirilari.md). EnemySO.bossProfile yoksa bu dosyadaki hicbir sey calismaz.
/// Butun vuruslar ortak yollardan gecer: uyari (TelegraphAttack), hasar (EnemyPlayerHitUtility: parry, dash, carpisma),
/// adil uyari alt siniri (CombatRules.FairWindup). Ayna boss Savas Okuyucu raporuyla hamle agirliklarini degistirir.
/// </summary>
public partial class EnemyBoss
{
    private BossProfileSO profile;
    private BossMoveType lastMove = (BossMoveType)(-1);
    private readonly Dictionary<BossMoveType, float> moveReadyAt = new Dictionary<BossMoveType, float>();
    private readonly List<EnemyBase> summons = new List<EnemyBase>();

    private float contactDamageMultiplier = 1f;
    private bool guardActive;
    private int guardBlocks;
    private bool guardCounterPending;
    private bool guardBrokenPending;
    private bool bloodStanceActive;
    private float bloodAbsorbed;
    private float sidestepUntil = -1f;

    private PlayerStyleReport mirrorReport;
    private float mirrorReportAt = -99f;
    private PlayerCombat boundPlayerCombat;

    private bool HasProfile => profile != null;
    private bool KeepDistanceInPhase2 => profile == null || profile.phase2KeepsDistance;

    // ═══════════ Kurulum ═══════════

    private void ProfileStart()
    {
        profile = enemyData != null ? enemyData.bossProfile : null;
        if (profile == null) return;

        phase2HealthThreshold = profile.phase2HealthThreshold;
        if (profile.isMirror)
        {
            RefreshMirrorReport(true);
            if (profile.mirrorForm == TempoBladeForm.Human && player != null)
            {
                boundPlayerCombat = player.GetComponent<PlayerCombat>();
                if (boundPlayerCombat != null)
                    boundPlayerCombat.OnAttackStarted += HandlePlayerAttackForSidestep;
            }
        }
    }

    private void ProfileOnDestroy()
    {
        if (boundPlayerCombat != null)
            boundPlayerCombat.OnAttackStarted -= HandlePlayerAttackForSidestep;
        boundPlayerCombat = null;
    }

    private void OnDestroy() => ProfileOnDestroy();

    private void ShowIntroLine()
    {
        if (profile == null) return;
        string line = profile.isMirror && mirrorReport != null && !string.IsNullOrEmpty(mirrorReport.taunt)
            ? mirrorReport.taunt
            : profile.introLine;
        Say(line, 7f);
    }

    private void Say(string line, float size)
    {
        if (string.IsNullOrEmpty(line) || DamagePopupManager.Instance == null) return;
        DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 2.6f, line, TempoUITheme.TextBright, size);
    }

    private void RefreshMirrorReport(bool force = false)
    {
        if (profile == null || !profile.isMirror) return;
        if (!force && Time.time - mirrorReportAt < 5f) return;
        mirrorReportAt = Time.time;
        mirrorReport = PlayerStyleAnalyzer.Instance != null ? PlayerStyleAnalyzer.Instance.BuildReport() : null;
    }

    // ═══════════ Hamle secimi ═══════════

    private void ChooseProfileMove(float dist)
    {
        List<BossMoveEntry> list = isPhase2 && profile.phase2Moves.Count > 0 ? profile.phase2Moves : profile.phase1Moves;
        RefreshMirrorReport();

        BossMoveEntry chosen = null;
        float total = 0f;
        var weights = new List<(BossMoveEntry e, float w)>();
        foreach (BossMoveEntry e in list)
        {
            if (e == null || e.weight <= 0f) continue;
            if (dist < e.minRange || dist > e.maxRange) continue;
            if (moveReadyAt.TryGetValue(e.type, out float ready) && Time.time < ready) continue;
            if (e.type == BossMoveType.Summon && CountLiveSummons() >= Mathf.Max(1, e.count) * 2) continue;

            float w = e.weight;
            if (e.type == lastMove) w *= 0.4f;
            if (profile.isMirror && mirrorReport != null)
                w *= 1f + profile.mirrorAdaptStrength * CounterBoost(e.type, mirrorReport);
            weights.Add((e, w));
            total += w;
        }

        if (weights.Count == 0)
        {
            // Hicbir hamle uymadi: yaklas ya da eski temel saldiri.
            if (dist <= meleeAttackRange) StartCoroutine(MeleeComboRoutine());
            else StartCoroutine(SprintDashRoutine());
            return;
        }

        float pick = Random.value * total;
        foreach (var (e, w) in weights)
        {
            pick -= w;
            if (pick <= 0f) { chosen = e; break; }
        }
        chosen ??= weights[weights.Count - 1].e;

        lastMove = chosen.type;
        if (chosen.moveCooldown > 0f)
            moveReadyAt[chosen.type] = Time.time + chosen.moveCooldown;

        // Adil okuma: ayna boss bir karsi taktik kullanirken bunu belli eder.
        if (profile.isMirror && mirrorReport != null && CounterBoost(chosen.type, mirrorReport) > 0.45f)
            Say("OKUYOR", 4.5f);

        StartCoroutine(RunMove(chosen));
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

    private IEnumerator RunMove(BossMoveEntry e)
    {
        // Eski hamleler kendi durum/bekleme yonetimini yapar.
        switch (e.type)
        {
            case BossMoveType.MeleeCombo: yield return MeleeComboRoutine(); yield break;
            case BossMoveType.SprintDash: yield return SprintDashRoutine(); yield break;
            case BossMoveType.BulletRing: yield return BulletBurstRoutine(); yield break;
        }

        currentState = BossState.ProfileMove;
        rb.linearVelocity = Vector2.zero;
        FacePlayer();

        switch (e.type)
        {
            case BossMoveType.ProjectileFan: yield return MoveProjectileFan(e); break;
            case BossMoveType.GroundSlam: yield return MoveGroundSlam(e); break;
            case BossMoveType.LeapSlam: yield return MoveLeapSlam(e); break;
            case BossMoveType.Summon: yield return MoveSummon(e); break;
            case BossMoveType.GuardStance: yield return MoveGuardStance(e); break;
            case BossMoveType.DelayedStrike: yield return MoveDelayedStrike(e); break;
            case BossMoveType.ChainStrike: yield return MoveChainStrike(e); break;
            case BossMoveType.BloodStance: yield return MoveBloodStance(e); break;
            case BossMoveType.ShadowDash: yield return MoveShadowDash(e); break;
            case BossMoveType.EchoCombo: yield return MoveEchoCombo(e); break;
        }

        FinishMove(e);
    }

    private void FinishMove(BossMoveEntry e)
    {
        isMeleeAttacking = false;
        meleeHitUnparryable = false;
        ReleaseAttackLease(); // tamamlanma: iptal yoluyla ayni kira temizligi
        rb.linearVelocity = Vector2.zero;
        float recovery = e.recovery * (isPhase2 ? profile.phase2CooldownMultiplier : 1f);
        if (profile.isMirror && mirrorReport != null)
            recovery += Random.value * 0.4f * mirrorReport.antiRhythm; // ritim kirici: duzensiz bosluklar
        nextAttackTime = Time.time + GetEffectiveCooldownDuration(Mathf.Max(0.1f, recovery));
        if (currentState != BossState.Dead)
            currentState = BossState.Idle;
    }

    /// <summary>Parry/denge kirilmasi hamleyi yarida kestiginde gecici durumlari temizler.</summary>
    private void ResetProfileMoveState()
    {
        guardActive = false;
        guardCounterPending = false;
        guardBrokenPending = false;
        bloodStanceActive = false;
        contactDamageMultiplier = 1f;
        isMeleeAttacking = false;
        meleeHitUnparryable = false;
    }

    // ═══════════ Ortak yardimcilar ═══════════

    /// <summary>
    /// F3 boss uyarisi: TelegraphAttack + hamle basina savunma uyumlulugu (EnemyMoveLibrary.BossThreat: alan vuruslari
    /// parry/carpisma kabul etmez, atilma ve kombo carpisilir...) + direktor butcesi (boss muaf ama tuketir: boss
    /// saldirirken destekciler geri durur). Sure FairWindup'tan gecmis olarak gelir; baski kisaltmaz.
    /// </summary>
    private void BossTelegraph(float secondsUntilHit, Vector2 aim = default, float reach = 0f, float arcDegrees = 0f, bool heavy = false,
        AttackMotion motion = AttackMotion.Auto, string attackId = null)
    {
        string id = string.IsNullOrEmpty(attackId) ? "combo" : attackId;
        TelegraphAttack(secondsUntilHit, aim, reach, arcDegrees, heavy, motion, id);
        AttackDefinition compat = EnemyMoveLibrary.BossThreat(id, heavy);
        ApplyMoveCompatibility(compat);
        bossAttackThreatId = CurrentThreatId; // saldirinin tek kimligi: butun temaslar bunu tasir
        CombatDirector d = CombatDirector.EnsureInstance();
        if (d != null) d.Reserve(this, Mathf.Max(1, compat.threatCost), secondsUntilHit + 0.5f, true);
    }

    /// <summary>Boss gardi (F3): gard sayaci kapasitesi; yalniz Gard durusunda kalkik.</summary>
    public override EnemyGuardProfile DefaultGuardProfile => new EnemyGuardProfile
    {
        capacity = 110f, arcDegrees = 170f, healthReduction = 0.85f, guardDamageMultiplier = 1.2f, regenDelay = 1.2f, regenPerSecond = 40f
    };

    public override bool IsDefenseGuardActive => guardActive;

    /// <summary>Gard durusunda: emilen darbe karsilik hazirlar, kirilma durusu bitirir (gard sayaci kurali).</summary>
    protected override void OnHitResolved(EnemyDamageResult result)
    {
        if (!guardActive || result.isSecondary) return;
        if (result.guardBroke)
        {
            guardActive = false;
            guardBrokenPending = true;
            SetDefenseGuarding(false);
            Say("GARD KIRILDI!", 6f);
            return;
        }
        if (result.guardApplied)
        {
            guardBlocks++;
            guardCounterPending = true;
            Say("BLOK", 4.5f);
        }
    }

    private Vector2 ToPlayer()
    {
        if (player == null) return Vector2.right;
        Vector2 d = (Vector2)player.position - (Vector2)transform.position;
        return d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.right;
    }

    private float DistToPlayer() => player != null ? Vector2.Distance(transform.position, player.position) : 99f;

    /// <summary>Uyarili tek atilma vurusu (govde temasi eski HandleMeleeHit ile hasar verir).</summary>
    private IEnumerator TelegraphedLunge(float windup, float speedMul, float activeSeconds, bool heavy, string attackId = "lunge")
    {
        windup = CombatRules.FairWindup(windup, heavy);
        Vector2 dir = ToPlayer();
        meleeHitUnparryable = heavy;
        BossTelegraph(windup, dir, moveSpeed * speedMul * activeSeconds + 1.2f, heavy ? 60f : 45f, heavy, AttackMotion.Auto, attackId);
        yield return new WaitForSeconds(windup);

        // Taahhut: yon uyari aninda saklandi; uyari basladiktan sonra yeniden nisan alinmaz.
        float oldDamping = rb.linearDamping;
        rb.linearDamping = 0f;
        rb.linearVelocity = dir * moveSpeed * speedMul;
        isMeleeAttacking = true;
        yield return new WaitForSeconds(activeSeconds);
        isMeleeAttacking = false;
        rb.linearDamping = oldDamping;
        rb.linearVelocity = Vector2.zero;
        meleeHitUnparryable = false;
    }

    /// <summary>Alan vurusu: oyuncu yaricap icindeyse ortak yakin dovus yolundan (parry/dash/carpisma) hasar.</summary>
    private void StrikeArea(Vector2 center, float radius, float damageMultiplier, bool heavy)
    {
        ImpactDirector.Jolt(heavy ? 4.5f : 3f, 0.2f);
        ThreatBridge.MarkActive(bossAttackThreatId); // vurus indi (oyuncu disarida olsa da)
        if (player == null) return;
        if (Vector2.Distance(center, player.position) > radius + 0.3f) return;
        Collider2D col = player.GetComponent<Collider2D>();
        if (col == null) return;
        EnemyPlayerHitUtility.ApplyMeleeHit(this, col, center, GetEffectiveContactDamage(10f) * damageMultiplier * contactDamageMultiplier, heavy, bossAttackThreatId);
    }

    private int CountLiveSummons()
    {
        summons.RemoveAll(s => s == null || s.IsDying);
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

    // ═══════════ Hamleler ═══════════

    private IEnumerator MoveProjectileFan(BossMoveEntry e)
    {
        float windup = CombatRules.FairWindup(e.windup);
        float spread = 50f;
        // Taahhut: yelpazenin yonu uyarida gosterilen yondur (bekleme sonunda yeniden nisan yok).
        Vector2 baseDir = ToPlayer();
        BossTelegraph(windup, baseDir, 8f, spread, false, AttackMotion.Cast, "fan");
        yield return new WaitForSeconds(windup);

        if (projectilePrefab != null)
        {
            Vector3 origin = firePoint != null ? firePoint.position : transform.position;
            int n = Mathf.Max(1, e.count);
            float baseAngle = Mathf.Atan2(baseDir.y, baseDir.x) * Mathf.Rad2Deg;
            for (int i = 0; i < n; i++)
            {
                float a = n == 1 ? baseAngle : baseAngle - spread * 0.5f + spread * i / (n - 1);
                Vector2 dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                GameObject proj = Instantiate(projectilePrefab, origin, Quaternion.Euler(0, 0, a));
                proj.GetComponent<BossProjectile>()?.Fire(dir, gameObject);
            }
            AudioManager.Play(AudioEventId.EnemyBossBulletBurst, gameObject);
        }
    }

    private IEnumerator MoveGroundSlam(BossMoveEntry e)
    {
        float windup = CombatRules.FairWindup(e.windup, e.heavy);
        BossGroundMarker.Show(transform.position, e.radius, windup, e.heavy, transform);
        meleeHitUnparryable = e.heavy;
        BossTelegraph(windup, ToPlayer(), e.radius, 360f, e.heavy, AttackMotion.Slam, "ground_slam");
        yield return new WaitForSeconds(windup);
        StrikeArea(transform.position, e.radius, e.damageMultiplier, e.heavy);
        yield return new WaitForSeconds(0.15f);
    }

    private IEnumerator MoveLeapSlam(BossMoveEntry e)
    {
        float windup = CombatRules.FairWindup(e.windup, e.heavy);
        Vector2 target = player != null ? (Vector2)player.position : (Vector2)transform.position;

        // Ayna: oyuncunun kacis yonu egilimine gore biraz onden nisan al.
        if (profile.isMirror && mirrorReport != null && player != null)
        {
            Vector2 away = ToPlayer();
            Vector2 left = new Vector2(-away.y, away.x);
            Vector2 bias = mirrorReport.dodgeSideBias;
            target += (away * bias.x + left * bias.y) * 1.5f * mirrorReport.chaseDodge;
        }

        BossGroundMarker.Show(target, e.radius, windup, e.heavy);
        BossTelegraph(windup, target - (Vector2)transform.position, Vector2.Distance(transform.position, target) + e.radius, 30f, e.heavy, AttackMotion.Slam, "leap");
        yield return new WaitForSeconds(windup * 0.45f);

        // Sicrama: kalan uyari suresinde hedefe varir.
        Vector2 from = transform.position;
        float travel = windup * 0.55f;
        float t0 = Time.time;
        while (Time.time - t0 < travel)
        {
            float k = (Time.time - t0) / travel;
            rb.MovePosition(Vector2.Lerp(from, target, k));
            yield return null;
        }
        rb.MovePosition(target);
        StrikeArea(target, e.radius, e.damageMultiplier, e.heavy);
        yield return new WaitForSeconds(0.2f);
    }

    private IEnumerator MoveSummon(BossMoveEntry e)
    {
        if (e.summon == null || e.summon.prefab == null) yield break;
        Say(profile.mirrorForm == TempoBladeForm.None && enemyData != null && enemyData.faction == EnemyFaction.Human ? "MUHAFIZLAR!" : "GELİN!", 5.5f);
        yield return new WaitForSeconds(CombatRules.FairWindup(e.windup));

        int n = Mathf.Max(1, e.count);
        for (int i = 0; i < n; i++)
        {
            Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(2f, 3.2f);
            GameObject go = Instantiate(e.summon.prefab, (Vector2)transform.position + offset, Quaternion.identity);
            EnemyBase eb = go.GetComponent<EnemyBase>();
            if (eb != null)
            {
                eb.enemyData = e.summon;
                eb.SetSuppressDeathRewards(true);
                summons.Add(eb);
            }
        }
    }

    private IEnumerator MoveGuardStance(BossMoveEntry e)
    {
        guardActive = true;
        guardBlocks = 0;
        guardCounterPending = false;
        guardBrokenPending = false;
        Say("GARD", 5f);

        float end = Time.time + Mathf.Max(0.3f, e.duration);
        while (Time.time < end && guardActive && !guardCounterPending)
        {
            FacePlayer();
            yield return null;
        }

        bool counter = guardCounterPending && guardActive;
        guardActive = false;

        // Gard kirildi: hamle icinde acik kalir (boss hamle sirasinda sersemlemeye karsi zirhli oldugundan Stun yerine).
        if (guardBrokenPending)
        {
            guardBrokenPending = false;
            yield return new WaitForSeconds(0.8f);
            yield break;
        }

        // Gard sirasinda vurulduysa karsilik: hizli atilma.
        if (counter)
        {
            Say("KARŞILIK!", 5f);
            yield return TelegraphedLunge(0.25f, 6f, 0.2f, false, "counter_lunge");
        }
    }

    private IEnumerator MoveDelayedStrike(BossMoveEntry e)
    {
        // 1) Normal bir vurus gibi uyar.
        float first = CombatRules.FairWindup(e.windup * 0.6f);
        BossTelegraph(first, ToPlayer(), meleeAttackRange + 1.2f, 45f, false, AttackMotion.Overhead, "delayed");
        yield return new WaitForSeconds(first);

        // 2) Vurmaz, duraksar (erken parry/dash bosa gider).
        CancelTelegraph();
        yield return new WaitForSeconds(0.28f);

        // 3) Yeniden (kisa ama adil) uyarip vurur.
        yield return TelegraphedLunge(e.windup * 0.4f, 6f, 0.2f, e.heavy, "delayed");
    }

    private IEnumerator MoveChainStrike(BossMoveEntry e)
    {
        int n = Mathf.Max(2, e.count);
        bool mirrorHeavy = profile.isMirror && mirrorReport != null && Random.value < mirrorReport.unclashable;
        for (int i = 0; i < n; i++)
        {
            if (currentHealth <= 0 || currentState == BossState.Dead) yield break;
            bool heavy = i == n - 1 && (e.heavy || mirrorHeavy);
            FacePlayer();
            yield return TelegraphedLunge(e.windup, 5f, 0.16f, heavy, "chain");
            yield return new WaitForSeconds(0.08f);
        }
    }

    private IEnumerator MoveBloodStance(BossMoveEntry e)
    {
        bloodStanceActive = true;
        bloodAbsorbed = 0f;
        BloodAcceptAura.Show(transform, e.duration);
        Say("KANLI KABUL", 5.5f);

        float end = Time.time + Mathf.Max(0.3f, e.duration);
        while (Time.time < end && bloodStanceActive)
        {
            FacePlayer();
            yield return null;
        }

        bloodStanceActive = false;

        // Emilen hasar bir sonraki saldiriyi guclendirir, hemen saldirir.
        if (bloodAbsorbed > 0f)
        {
            contactDamageMultiplier = 1f + Mathf.Min(1f, bloodAbsorbed / Mathf.Max(1f, maxHealth * 0.08f)) * 0.75f;
            yield return TelegraphedLunge(0.3f, 7f, 0.22f, true, "blood_lunge");
            contactDamageMultiplier = 1f;
        }
    }

    private IEnumerator MoveShadowDash(BossMoveEntry e)
    {
        float windup = CombatRules.FairWindup(e.windup);
        Vector2 dir = ToPlayer();
        float distance = DistToPlayer() + 3f;
        BossTelegraph(windup, dir, distance, 20f, false, AttackMotion.Lunge, "shadow_dash");
        yield return new WaitForSeconds(windup);

        // Oyuncunun icinden gec.
        Collider2D playerCol = player != null ? player.GetComponent<Collider2D>() : null;
        Collider2D[] mine = GetComponentsInChildren<Collider2D>();
        if (playerCol != null)
            foreach (Collider2D c in mine) if (c != null && !c.isTrigger) Physics2D.IgnoreCollision(c, playerCol, true);

        bool hit = false;
        Vector2 from = transform.position;
        Vector2 to = from + dir * distance;
        float travel = 0.28f;
        float t0 = Time.time;
        ThreatBridge.MarkActive(bossAttackThreatId);
        while (Time.time - t0 < travel)
        {
            rb.MovePosition(Vector2.Lerp(from, to, (Time.time - t0) / travel));
            if (!hit && player != null && Vector2.Distance(transform.position, player.position) < 0.9f && playerCol != null)
            {
                EnemyPlayerHitUtility.ApplyMeleeHit(this, playerCol, transform.position, GetEffectiveContactDamage(10f) * e.damageMultiplier, false, bossAttackThreatId);
                hit = true;
            }
            yield return null;
        }

        if (playerCol != null)
            foreach (Collider2D c in mine) if (c != null && !c.isTrigger) Physics2D.IgnoreCollision(c, playerCol, false);
    }

    private IEnumerator MoveEchoCombo(BossMoveEntry e)
    {
        RecordedCombo combo = mirrorReport != null && mirrorReport.echoCombos != null && mirrorReport.echoCombos.Count > 0
            ? mirrorReport.echoCombos[0]
            : null;
        if (combo == null || combo.steps == null || combo.steps.Length == 0)
        {
            yield return MoveChainStrike(e);
            yield break;
        }

        Say("BU SENİN KOMBON", 5f);
        float previousTime = 0f;
        int steps = Mathf.Min(combo.steps.Length, 6);
        for (int i = 0; i < steps; i++)
        {
            RecordedCombo.Step step = combo.steps[i];
            float gap = Mathf.Clamp(step.time - previousTime, 0.25f, 0.8f);
            previousTime = step.time;

            if (step.action == StyleAction.Dash)
            {
                // Oyuncunun kacis yonunu yansit.
                Vector2 toP = ToPlayer();
                Vector2 side = new Vector2(-toP.y, toP.x);
                Vector2 dir = (toP * step.localDirection.x + side * step.localDirection.y).normalized;
                rb.linearVelocity = (dir.sqrMagnitude > 0.01f ? dir : side) * moveSpeed * 5f;
                yield return new WaitForSeconds(0.15f);
                rb.linearVelocity = Vector2.zero;
            }
            else
            {
                yield return TelegraphedLunge(gap, 5f, 0.16f, i == steps - 1, "chain");
            }
        }
    }

    // ═══════════ Ayna: Insan golgesinin Adim'i ═══════════

    private void HandlePlayerAttackForSidestep(PlayerAttackFeedbackData data)
    {
        if (profile == null || currentState == BossState.Dead || currentState == BossState.ProfileMove || isMeleeAttacking) return;
        if (currentState != BossState.Idle && currentState != BossState.Chase) return;
        if (DistToPlayer() > 3f) return;

        float chance = profile.mirrorSidestepChance * (mirrorReport != null ? 0.6f + mirrorReport.predictability : 1f);
        if (Random.value > chance) return;

        Vector2 toP = ToPlayer();
        Vector2 side = Random.value < 0.5f ? new Vector2(-toP.y, toP.x) : new Vector2(toP.y, -toP.x);
        rb.linearVelocity = side * moveSpeed * 4f;
        sidestepUntil = Time.time + 0.2f;
        Say("ADIM", 4f);
    }

    /// <summary>
    /// TakeDamage oncesi profil durumlari: Adim dokunulmazligi, Kanli Kabul yarisini emer (gard: gard sayaci, F3).
    /// true donerse hasar tamamen islenmez.
    /// </summary>
    private bool TryProfileIntercept(ref float damageAmount)
    {
        if (profile == null) return false;

        if (Time.time < sidestepUntil)
            return true;

        // F3: Gard artik gard sayacidir (EnemyDefenseController); karsilik/kirilma OnHitResolved'da.

        if (bloodStanceActive)
        {
            float absorbed = damageAmount * 0.5f;
            bloodAbsorbed += absorbed;
            damageAmount -= absorbed;
        }
        return false;
    }
}
