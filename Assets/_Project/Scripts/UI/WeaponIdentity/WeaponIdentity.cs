using UnityEngine;

/// <summary>
/// Silah Kimligi icin Unity koprusu: silah varligini, seviyesini ve yeminini WeaponUpgradeResolver ile cozer, kombo adimlarini
/// (varliktakiler, yoksa tur varsayilani: PlayerCombat.GetComboSteps ile ayni kural) ve dovus kurallarini WeaponIdentityMath'e verir.
/// Olcu: baslangic kilicinin denge degerleri (20 hasar, 0,5 sn, 0,95 menzil; Docs/design/denge-1-tur.md) ile kurulan sanal kilic.
/// </summary>
public static class WeaponIdentity
{
    public const float MeasureDamage = 20f, MeasureAttackRate = 0.5f, MeasureRange = 0.95f;
    private const float DefaultSweep = 0.14f;

    private static WeaponSO measureWeapon;
    private static WeaponIdentityMath.Profile measure;
    private static bool measureReady;

    public static WeaponIdentityMath.Profile Measure
    {
        get
        {
            if (!measureReady)
            {
                measure = Compute(MeasureWeapon, 0, null);
                measureReady = true;
            }
            return measure;
        }
    }

    private static WeaponSO MeasureWeapon
    {
        get
        {
            if (measureWeapon != null) return measureWeapon;
            measureWeapon = ScriptableObject.CreateInstance<WeaponSO>();
            measureWeapon.hideFlags = HideFlags.HideAndDontSave;
            measureWeapon.name = measureWeapon.weaponName = "__OlcuKilici";
            measureWeapon.weaponType = WeaponType.Sword;
            measureWeapon.damage = MeasureDamage;
            measureWeapon.attackRate = MeasureAttackRate;
            measureWeapon.range = MeasureRange;
            measureWeapon.attackOffset = 1f;
            measureWeapon.comboSteps = null;
            return measureWeapon;
        }
    }

    /// <summary>Kayittaki seviye ve yeminle (kayit yoksa +0).</summary>
    public static WeaponIdentityMath.Profile ForOwned(WeaponSO weapon)
    {
        if (weapon == null) return default;
        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        string key = WeaponKeyResolver.KeyOf(weapon); // K22
        int level = data != null ? data.GetWeaponLevel(key) : 0;
        string spec = data != null ? data.GetWeaponSpecializationChoice(key) : null;
        return Compute(weapon, level, spec);
    }

    public static WeaponIdentityMath.Profile Compute(WeaponSO weapon, int level, string specializationId)
    {
        if (weapon == null) return default;
        return WeaponIdentityMath.Compute(BuildInput(weapon, level, specializationId));
    }

    public static string Describe(in WeaponIdentityMath.Profile profile) => WeaponIdentityMath.Describe(profile, Measure);

    public static WeaponIdentityMath.Input BuildInput(WeaponSO weapon, int level, string specializationId)
    {
        WeaponResolvedStats stats = WeaponUpgradeResolver.Resolve(weapon, level, specializationId);
        CombatCoreRules rules = CombatCore.Rules;
        WeaponType type = WeaponArchetypeDefaults.ResolveWeaponType(weapon);

        ComboStepData[] combo = weapon.comboSteps != null && weapon.comboSteps.Length > 0
            ? weapon.comboSteps
            : WeaponComboDefaults.For(type);
        var steps = new WeaponIdentityMath.Step[combo.Length];
        for (int i = 0; i < combo.Length; i++)
        {
            ComboStepData c = combo[i];
            if (c == null) { steps[i] = new WeaponIdentityMath.Step { damageMultiplier = 1f, hits = 1 }; continue; }
            bool multi = c.type == ComboStepType.MultiHit;
            steps[i] = new WeaponIdentityMath.Step
            {
                damageMultiplier = c.damageMultiplier,
                windup = c.windupTime,
                cooldownAfter = c.cooldownAfter,
                hits = multi ? Mathf.Max(2, c.hitCount) : 1,
                timeBetweenHits = c.timeBetweenHits,
                dashStrike = c.type == ComboStepType.DashStrike,
                dashDuration = c.dashDuration,
                activeTime = c.activeTime,
                recoveryTime = c.recoveryTime,
                committed = c.committed || c.isUninterruptible,
                rangeBonus = c.rangeBonus,
            };
        }

        WeaponRiskProfile risk = WeaponArchetypeDefaults.GetRiskProfile(weapon);
        PlayerCombat player = Object.FindAnyObjectByType<PlayerCombat>();
        return new WeaponIdentityMath.Input
        {
            damage = stats.damage,
            attackRate = stats.attackRate,
            reach = stats.attackOffset + stats.range,
            arcDegrees = stats.arcDegrees,
            impactLead = stats.impactLead,
            windupMultiplier = stats.windupMultiplier,
            cadenceMultiplier = stats.recoveryMultiplier,
            comboWindowMultiplier = stats.comboWindowMultiplier,
            whiffPenaltyMultiplier = risk != null ? risk.whiffPenaltyMultiplier : 1f,
            heavyHitThreshold = stats.heavyHitThreshold,
            weaponWeight = ClashChoreography.WeaponWeight(type),
            steps = steps,
            sweepDuration = player != null ? player.sweepDuration : DefaultSweep,
            minAttackRecovery = rules.action.minAttackRecovery,
            recoveryToAttackFrom01 = rules.action.recoveryToAttackFrom01,
            heavyAttackPower = rules.clash.heavyAttackPower,
            lightAttackPower = rules.clash.lightAttackPower,
            blockGuardLight = rules.enemy.blockGuardMultLight,
            blockGuardNormal = rules.enemy.blockGuardMultNormal,
            blockGuardHeavy = rules.enemy.blockGuardMultHeavy,
        };
    }
}
