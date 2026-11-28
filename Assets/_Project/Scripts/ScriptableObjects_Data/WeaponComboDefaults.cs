using System.Collections.Generic;

/// <summary>
/// WeaponSO.comboSteps bos olan silahlar icin silah turune gore kod varsayilani kombo (eski tek vurus yolu yoktur).
/// Varliklar degismez: kombo adimlari dolu silah kendi adimlarini kullanir. Sayilar baslangic degeridir.
/// Sure alanlari silah carpanlarindan once taban degerlerdir (PlayerCombat silah ritmiyle carpar).
/// </summary>
public static class WeaponComboDefaults
{
    private static readonly Dictionary<WeaponType, ComboStepData[]> cache = new Dictionary<WeaponType, ComboStepData[]>();

    public static ComboStepData[] For(WeaponType type)
    {
        if (cache.TryGetValue(type, out ComboStepData[] steps))
            return steps;
        steps = Build(type);
        cache[type] = steps;
        return steps;
    }

    private static ComboStepData Step(float damage, AttackMotion motion, float windup, float cooldown, float window,
        float stability = 1f, float rangeBonus = 0f, bool committed = false)
    {
        return new ComboStepData
        {
            type = ComboStepType.Normal,
            damageMultiplier = damage,
            stabilityDamageMultiplier = stability,
            rangeBonus = rangeBonus,
            motion = motion,
            windupTime = windup,
            cooldownAfter = cooldown,
            comboWindow = window,
            committed = committed
        };
    }

    private static ComboStepData Multi(float damage, int hits, float between, AttackMotion motion, float windup, float cooldown)
    {
        ComboStepData s = Step(damage, motion, windup, cooldown, 0f);
        s.type = ComboStepType.MultiHit;
        s.hitCount = hits;
        s.timeBetweenHits = between;
        return s;
    }

    private static ComboStepData[] Build(WeaponType type)
    {
        switch (type)
        {
            case WeaponType.Greatsword:
            case WeaponType.WarHammer:
            {
                AttackMotion finish = type == WeaponType.WarHammer ? AttackMotion.Slam : AttackMotion.Overhead;
                // Iki yavas, agir adim: ikincisi taahhutlu (hazirlikta vazgecilmez).
                return new[]
                {
                    Step(1.25f, AttackMotion.SlashRightToLeft, 0.08f, 0.6f, 0.8f, 1.15f),
                    Step(1.8f, finish, 0.16f, 0.8f, 0f, 1.5f, 0.1f, true),
                };
            }
            case WeaponType.DualBlades:
            case WeaponType.DualSwords:
                return new[]
                {
                    Step(0.8f, AttackMotion.SlashRightToLeft, 0.02f, 0.26f, 0.6f),
                    Step(0.8f, AttackMotion.SlashLeftToRight, 0.02f, 0.26f, 0.6f),
                    Step(0.85f, AttackMotion.SlashRightToLeft, 0.03f, 0.28f, 0.6f),
                    Multi(1.6f, 3, 0.07f, AttackMotion.Thrust, 0.06f, 0.45f),
                };
            case WeaponType.Katana:
                return new[]
                {
                    Step(1.0f, AttackMotion.SlashRightToLeft, 0.03f, 0.32f, 0.7f),
                    Step(1.1f, AttackMotion.SlashLeftToRight, 0.03f, 0.34f, 0.7f),
                    Step(1.45f, AttackMotion.Thrust, 0.09f, 0.5f, 0f, 1.2f, 0.15f),
                };
            case WeaponType.Spear:
                return new[]
                {
                    Step(1.0f, AttackMotion.Thrust, 0.04f, 0.36f, 0.7f),
                    Step(1.05f, AttackMotion.Thrust, 0.04f, 0.36f, 0.7f),
                    Step(1.45f, AttackMotion.Thrust, 0.1f, 0.55f, 0f, 1.3f, 0.3f),
                };
            case WeaponType.Scythe:
                return new[]
                {
                    Step(1.0f, AttackMotion.SlashRightToLeft, 0.05f, 0.42f, 0.75f),
                    Step(1.1f, AttackMotion.SlashLeftToRight, 0.05f, 0.44f, 0.75f),
                    Step(1.5f, AttackMotion.Spin, 0.12f, 0.6f, 0f, 1.3f),
                };
            case WeaponType.DemonHand:
                return new[]
                {
                    Step(1.0f, AttackMotion.SlashRightToLeft, 0.05f, 0.42f, 0.7f),
                    Step(1.05f, AttackMotion.SlashLeftToRight, 0.05f, 0.42f, 0.7f),
                    Step(1.5f, AttackMotion.Slam, 0.12f, 0.6f, 0f, 1.4f),
                };
            default:
                // Kilic (ve bilinmeyen): sagdan sola -> soldan saga -> daha agir yukaridan bitiris.
                return new[]
                {
                    Step(1.0f, AttackMotion.SlashRightToLeft, 0.04f, 0.3f, 0.75f),
                    Step(1.05f, AttackMotion.SlashLeftToRight, 0.04f, 0.32f, 0.75f),
                    Step(1.5f, AttackMotion.Overhead, 0.12f, 0.5f, 0f, 1.4f),
                };
        }
    }
}
