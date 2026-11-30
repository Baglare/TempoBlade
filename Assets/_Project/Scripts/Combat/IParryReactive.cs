using UnityEngine;

/// <summary>
/// Düşmanların parry'e özel reaksiyonlarını özelleştirmesine izin verir.
/// </summary>
public interface IParryReactive
{
    bool AllowParryExecute { get; }
    void OnParryReaction(ParryReactionContext context);
}

[System.Serializable]
public struct ParryReactionContext
{
    public bool isProjectile;
    public bool isPerfect;
    public bool breakGuard;
    public bool interruptOnly;
    public float duration;
    public GameObject instigator;

    // ── V3 (P2) zengin baglam: P2 tasir, hamleye ozgu uygulama P4'tedir. Eski alanlar aynen doldurulur. ──
    /// <summary>Savunma kademesi (Normal / Perfect).</summary>
    public DefenseOutcomeClass outcome;
    /// <summary>Dusmanin gardina uygulanacak baski (ParryReactionMath.GuardDamage; Perfect normalden az degil).</summary>
    public float guardDamage;
    /// <summary>Varsayilan tepki sinifi (Perfect zinciri keser, normal geri sektirir).</summary>
    public ParryReactionClass reaction;
    /// <summary>Temasin yonu: oyuncudan dusmana dogru savrulma yonu (birim; bilinmiyorsa sifir).</summary>
    public Vector2 contactDirection;
    /// <summary>Karsilanan tehdidin kimligi (hamle verisi P4'te buradan okunur); yoksa 0.</summary>
    public int threatId;
    /// <summary>
    /// V3 P9 oyuncu tarafi gard baskisi carpani (P05 Celigin Sesi: Parry ilave GARD). 0 = 1 (eski baglam). guardDamage bunu
    /// zaten icerir; hamleye ozgu planla tepki veren dusman (EnemyBrain) plan gard hasarini bununla carpar.
    /// </summary>
    public float guardPressureMult;

    /// <summary>Gard baskisi carpani (alan bos ise 1).</summary>
    public float GuardPressureMultiplier { get { return guardPressureMult > 0f ? guardPressureMult : 1f; } }
}

/// <summary>
/// Dusmana Parry tepkisinin tek giris noktasi (eski ParryPerkController'in dagitimi; o bilesen artik etkisizdir).
/// IParryReactive uygulayan dusman kendi tepkisini verir; karar motorundaki diger dusmanlar V3 hamleye ozgu tepkiyi
/// (EnemyBrain.ApplyParryReaction) alir; karar motoru disindakilerde temel tepki: gard kiran tepki
/// Defense.ForceGuardBreak() cagirir, ardindan sersemletir. Mermi kaynagi mermiyi atan dusmana cozulur. Donus: bir
/// dusman tepki aldi mi.
/// </summary>
public static class ParryReaction
{
    public static bool Apply(GameObject source, ParryReactionContext context)
    {
        if (source == null) return false;
        GameObject owner = source;
        if (source.TryGetComponent<IDeflectable>(out var deflectable) && deflectable.SourceOwner != null)
            owner = deflectable.SourceOwner;
        EnemyBase enemy = owner.GetComponentInParent<EnemyBase>();
        if (enemy == null || enemy.IsDying) return false;

        IParryReactive reactive = enemy.GetComponent<IParryReactive>();
        EnemyBrain brain = enemy as EnemyBrain;
        if (reactive != null)
        {
            // Karar motorundaki dusman: tepkinin sersemlemesi durum makinesinden gecer (zirh reddetmez).
            if (brain != null) brain.RunParryReaction(() => reactive.OnParryReaction(context));
            else reactive.OnParryReaction(context);
            return true;
        }

        // V3 P4: karar motorundaki dusman hamleye ozgu tepki verir (gard baskisi, zincirin surmesi/kesilmesi, karar gecikmesi).
        if (brain != null) brain.RunParryReaction(() => brain.ApplyParryReaction(context));
        else ApplyDefault(enemy, context);
        return true;
    }

    private static void ApplyDefault(EnemyBase enemy, ParryReactionContext context)
    {
        if (context.breakGuard && enemy.Defense != null)
            enemy.Defense.ForceGuardBreak(true); // V3 P9: Parry urunu (butce dongusu kurulmaz)
        // V3: Perfect hicbir zaman normalden zayif degildir. Eskiden gard kirilinca sersemleme atlaniyordu; taban sinif
        // (EnemyBase.HandleGuardBroken) bos oldugundan Perfect normal Parry'den zayif kalabiliyordu. Simdi gard kirilsa da
        // sersemleme uygulanir (Perfect suresi ParryReactionMath.StunSeconds ile normalden uzun).
        if (!context.interruptOnly && context.duration > 0f)
            enemy.Stun(context.duration);
    }

    /// <summary>
    /// Yakin dovus Parry'si cozuldu (ParrySystem, tehdit basina ILK cozum): varsayilan tepki baglami. Sure
    /// CombatRules.ParriedStun; gard kirma yalniz kusursuz Parry'de ve gardi olan dusmanda.
    /// </summary>
    public static ParryReactionContext MeleeContext(EnemyBase enemy, bool isPerfect, GameObject instigator)
    {
        return MeleeContext(enemy, isPerfect ? DefenseOutcomeClass.Perfect : DefenseOutcomeClass.Normal, Vector2.zero, 0, instigator);
    }

    /// <summary>
    /// V3 yakin dovus Parry baglami: kademe, gard hasari (normal baski / Perfect yuksek), varsayilan tepki sinifi ve temas
    /// yonu. Sure CombatRules.ParriedStun; Perfect normalin perfectParryStunMultiplier kati. Gard kirma yalniz Perfect'te.
    /// </summary>
    public static ParryReactionContext MeleeContext(EnemyBase enemy, DefenseOutcomeClass outcome, Vector2 contactDirection,
        int threatId, GameObject instigator)
    {
        bool isPerfect = outcome == DefenseOutcomeClass.Perfect;
        ActionRules rules = CombatCore.Actions.Rules;
        // V3 P9: P05 Celigin Sesi Parry'ye gard baskisi ekler (Clash'e denge BladeClash'te).
        float pressure = 1f + Mathf.Max(0f, PerkStats.Get(PerkStat.ParryGuardPressureAdd));
        return new ParryReactionContext
        {
            isProjectile = false,
            isPerfect = isPerfect,
            breakGuard = ParryReactionRules.BreaksGuard(isPerfect, enemy != null && enemy.Defense != null && enemy.Defense.HasGuard),
            interruptOnly = false,
            duration = ParryReactionMath.StunSeconds(rules, CombatRules.ParriedStun(enemy), outcome),
            instigator = instigator,
            outcome = outcome,
            guardDamage = ParryReactionMath.GuardDamage(rules, outcome) * pressure,
            guardPressureMult = pressure,
            reaction = ParryReactionMath.Reaction(outcome),
            contactDirection = contactDirection.sqrMagnitude > 0.0001f ? contactDirection.normalized : Vector2.zero,
            threatId = threatId
        };
    }
}
