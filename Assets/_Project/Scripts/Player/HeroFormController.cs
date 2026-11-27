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

    // Kanli Kabul
    private float bloodAcceptUntil = -99f;
    private float bloodAcceptReadyAt = -99f;
    private float bloodAcceptAbsorbed;
    private BloodAcceptAura bloodAura;

    // Golge Atilmasi
    private bool demonDashActive;
    private readonly HashSet<EnemyBase> dashHitEnemies = new HashSet<EnemyBase>();
    private readonly List<KeyValuePair<Collider2D, Collider2D>> ignoredPairs = new List<KeyValuePair<Collider2D, Collider2D>>();
    private Collider2D[] ownColliders;
    private Collider2D[] contactBuffer = new Collider2D[16];
    private float restoreCollisionsAt = -1f;

    public bool IsBloodAcceptActive => Time.time < bloodAcceptUntil;
    public bool IsBloodAcceptReady => Time.time >= bloodAcceptReadyAt;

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
        if (parrySystem != null) parrySystem.OnParryResolved += HandleParryResolved;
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
        if (parrySystem != null) parrySystem.OnParryResolved -= HandleParryResolved;
        HeroFormState.OnFormChanged -= HandleFormChanged;
        RestoreEnemyCollisions();
    }

    private void HandleFormChanged(TempoBladeForm previous, TempoBladeForm current)
    {
        bloodAcceptUntil = -99f;
    }

    // ═══════════ Kanli Kabul (Iblis) ═══════════

    /// <summary>Parry tusu formda Kanli Kabul'e donusmusse true doner (parry baslatilmamali).</summary>
    public bool TryHandleParryInput(Vector2 aimDirection)
    {
        HeroFormProfile profile = HeroFormTuning.Active;
        if (!profile.parryReplacedByBloodAccept)
            return false;

        if (!IsBloodAcceptReady || IsBloodAcceptActive)
            return true;

        bloodAcceptUntil = Time.time + Mathf.Max(0.05f, profile.bloodAcceptWindow);
        bloodAcceptReadyAt = bloodAcceptUntil + Mathf.Max(0f, profile.bloodAcceptCooldown);
        bloodAcceptAbsorbed = 0f;
        AudioManager.Play(AudioEventId.PlayerParryStart, gameObject);
        Popup("KANLI KABUL", DemonColor, 5.5f);
        bloodAura = BloodAcceptAura.Show(transform, bloodAcceptUntil - Time.time);
        OnFormAction?.Invoke(HeroFormAction.BloodAcceptStarted);
        return true;
    }

    /// <summary>
    /// PlayerCombat.TakeDamage cagirir. Kanli Kabul aciksa hasari azaltir, emilen kismi tempoya ve sonraki vurusa cevirir.
    /// skipTempoPenalty = true ise hasar tempo cezasi uygulanmaz.
    /// </summary>
    public float ModifyIncomingDamage(float amount, out bool skipTempoPenalty)
    {
        skipTempoPenalty = false;
        if (amount <= 0f || !IsBloodAcceptActive)
            return amount;

        HeroFormProfile profile = HeroFormTuning.Active;
        float taken = amount * Mathf.Clamp01(profile.bloodAcceptDamageTaken);
        float absorbed = amount - taken;
        bloodAcceptAbsorbed += absorbed;
        skipTempoPenalty = true;

        if (TempoManager.Instance != null && absorbed > 0f)
            TempoManager.Instance.AddTempo(absorbed * profile.bloodAcceptTempoPerDamage);

        float bonus = Mathf.Min(profile.bloodAcceptMaxCounterBonus,
            profile.bloodAcceptCounterBonus + bloodAcceptAbsorbed * profile.bloodAcceptCounterBonusPerDamage);
        combat?.GrantExternalCounterBonus(bonus, CounterFeedbackSource.Parry);

        if (HitStopManager.Instance != null)
            HitStopManager.Instance.PlayHitStop(0.06f, 0.08f);
        Popup($"+%{Mathf.RoundToInt(bonus * 100f)} KAN", DemonColor, 6f);
        if (bloodAura != null)
            bloodAura.Absorb();
        OnFormAction?.Invoke(HeroFormAction.BloodAbsorbed);
        return taken;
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

        combat.Heal(data.healthDamage * profile.lifeStealFraction);
    }

    // ═══════════ Riposte (Insan) ═══════════

    private void HandleParryResolved(ParryEventData data)
    {
        HeroFormProfile profile = HeroFormTuning.Active;
        if (!profile.riposteOnMeleeParry || data.isRanged || data.source == null || combat == null)
            return;

        EnemyBase enemy = data.source.GetComponentInParent<EnemyBase>();
        if (enemy == null || enemy.IsDying)
            return;

        float damage = combat.GetFormBaseHitDamage() * profile.riposteDamageMultiplier;
        if (data.isPerfect)
            damage *= profile.ripostePerfectMultiplier;

        Vector2 dir = (Vector2)enemy.transform.position - (Vector2)transform.position;
        EnemyDamageUtility.ApplyDamage(enemy, damage, EnemyDamageSource.ParryCounter, gameObject,
            dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right, isParryCounter: true, isPerfectTiming: data.isPerfect);
        enemy.Stun(profile.riposteStunSeconds);
        Popup(data.isPerfect ? "KUSURSUZ RİPOSTE" : "RİPOSTE", HumanColor, 6f);
        OnFormAction?.Invoke(HeroFormAction.Riposte);
    }

    // ═══════════ Dash ═══════════

    private void HandleDodgeStarted(Vector2 direction)
    {
        HeroFormProfile profile = HeroFormTuning.Active;

        if (profile.formDodgeInvulnerability > 0f && controller != null)
            controller.GrantFormInvulnerability(profile.formDodgeInvulnerability);

        if (profile.nearMissThreshold > 0f)
            TryNearMiss(profile);

        if (profile.dashPassesThroughEnemies || profile.dashContactDamageMultiplier > 0f)
        {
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

            if (HitStopManager.Instance != null)
                HitStopManager.Instance.PlayHitStop(profile.nearMissSlowSeconds, profile.nearMissTimeScale);
            combat?.GrantExternalCounterBonus(profile.nearMissCounterBonus, CounterFeedbackSource.Dash);
            Popup("SON AN!", HumanColor, 6.5f);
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

        int count = CombatPhysicsQueryUtility.OverlapCircleAllLayers(transform.position, profile.dashContactRadius, ref contactBuffer, 16);
        for (int i = 0; i < count; i++)
        {
            Collider2D hit = contactBuffer[i];
            if (hit == null)
                continue;
            EnemyBase enemy = hit.GetComponentInParent<EnemyBase>();
            if (enemy == null || enemy.IsDying || !dashHitEnemies.Add(enemy))
                continue;

            Vector2 dir = (Vector2)enemy.transform.position - (Vector2)transform.position;
            EnemyDamageUtility.ApplyDamage(enemy, combat.GetFormBaseHitDamage() * profile.dashContactDamageMultiplier,
                EnemyDamageSource.DashAttack, gameObject, dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right,
                isDashAttack: true);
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

        if (CameraShakeManager.Instance != null)
            CameraShakeManager.Instance.ShakeCamera(4f, 0.25f);
        Popup("KAN PATLAMASI", DemonColor, 7f);
        OnFormAction?.Invoke(HeroFormAction.BloodBurst);
    }

    private void Popup(string text, Color color, float size)
    {
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 1.2f, text, color, size);
    }
}
