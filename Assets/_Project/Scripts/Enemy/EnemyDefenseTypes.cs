using System;
using UnityEngine;

public enum EnemyStabilityRecoveryMode
{
    None,
    DelayedRegeneration,
    FullAfterBroken,
    PartialAfterBrokenThenRegenerate
}

public enum EnemyPoiseLevel
{
    Low,
    Medium,
    High,
    SuperArmor
}

public enum EnemySpecialDefenseType
{
    None,
    BossSpecialHook,
    TempoShieldHook
}

public enum EnemyDamageSource
{
    Unknown,
    PlayerAttack,
    PlayerFinisher,
    ParryCounter,
    DashAttack,
    ProjectileDeflect,
    Skill,
    Environment
}

[Serializable]
public class EnemyDefenseSettings
{
    [Header("Stability")]
    public float maxStability = 0f;
    public EnemyStabilityRecoveryMode stabilityRecoveryMode = EnemyStabilityRecoveryMode.DelayedRegeneration;
    public float stabilityRecoveryDelay = 1.25f;
    public float stabilityRecoveryRate = 18f;
    public float brokenDuration = 0.9f;
    public float brokenDamageMultiplier = 1.2f;
    public float stabilityDamageTakenMultiplier = 1f;
    [Range(0f, 1f)] public float brokenRecoveryStabilityPercent = 1f;

    [Header("Poise / Interrupt")]
    public EnemyPoiseLevel poiseLevel = EnemyPoiseLevel.Low;
    [Range(0f, 1f)] public float interruptResistance = 0f;

    [Header("Armor")]
    public bool hasArmor = false;
    [Range(0f, 0.95f)] public float armorDamageReduction = 0.25f;
    public float armorStabilityMultiplier = 1f;

    [Header("Guard")]
    public bool hasGuard = false;
    [Range(0f, 0.95f)] public float guardDamageReduction = 0.65f;
    public float guardStabilityMultiplier = 1.25f;
    [Range(1f, 360f)] public float guardArcAngle = 150f;
    [Tooltip("Gard sayaci kapasitesi (F3). 0 = dusman turunun kod varsayilani (gardi olmayan turde gard yok).")]
    public float guardMax = 0f;

    [Header("Counter / Special Hooks")]
    public bool counterEnabled = false;
    public bool hasCounterWindow = false;
    public EnemySpecialDefenseType specialDefenseType = EnemySpecialDefenseType.None;

    [Header("Debug")]
    public bool logDebug = false;
    public bool showDebugStabilityMeter = false;
}

/// <summary>
/// Dusman turunun gard varsayilani (F3; EnemyBase.DefaultGuardProfile). Asset'te guardMax &gt; 0 ise asset degerleri kullanilir.
/// capacity 0 = gard yok (Caster, Assassin...).
/// </summary>
public struct EnemyGuardProfile
{
    public float capacity;
    /// <summary>On yay (derece); 0 = asset guardArcAngle.</summary>
    public float arcDegrees;
    /// <summary>Gard emerken cana gecen hasarin azalmasi (0..0.95).</summary>
    public float healthReduction;
    /// <summary>Gardin aldigi hasar = max(denge hasari, can hasari) x bu carpan.</summary>
    public float guardDamageMultiplier;
    public float regenDelay;
    public float regenPerSecond;

    public bool HasGuard => capacity > 0f;
}

[Serializable]
public struct EnemyDamagePayload
{
    public float healthDamage;
    public float stabilityDamage;
    public bool hasExplicitStabilityDamage;
    public EnemyDamageSource damageSource;
    public Vector2 hitDirection;
    public GameObject instigator;
    /// <summary>
    /// Hasarin acikca bildirilen sahibi (K34). None = kaynaktan okunur (KillOwnership.OwnerOf: oyuncu ya da yoldas
    /// nesnesi). Kaynagi oyuncu olmayan ama oyuncunun tetikledigi hasar (arena nesnesi) sahibini burada tasir.
    /// </summary>
    public DamageOwner owner;
    public bool isFinisher;
    public bool isParryCounter;
    public bool isDashAttack;
    public bool isCritical;
    public bool isPerfectTiming;
    /// <summary>Ikincil hasar (silah kiti, yankı, yan etki): dusman tepkisi (blok, kacis, kesinti) tetiklemez.</summary>
    public bool isSecondary;
    /// <summary>Hasar bir Olcu kalibi vurgusundan (accent) geldi.</summary>
    public bool isAccent;
    /// <summary>Gardi kirar (ezici carpisma, gard kiran Vurgu). Gardsiz hedefte denge hasarina doner (F3).</summary>
    public bool breaksGuard;
    /// <summary>Hedefin azami dengesinin (gardliysa gardinin) bu orani kadar ek hasar (0..1; carpisma bantlari).</summary>
    public float stabilityFractionOfMax;
    /// <summary>Kaynak kilic carpismasi (BladeClash): kirilma olgusunu savunma denetleyicisi yayimlar.</summary>
    public bool isClash;
    /// <summary>
    /// Kirilma olgularini (GuardBroken / BalanceBroken) cagiran yayimlar (PlayerCombat.PublishHitFacts, saldiri koku ve
    /// tehdit kalitesiyle). Isaretliyse savunma denetleyicisi yayimlamaz: her kirilma tam bir olgu.
    /// </summary>
    public bool breakFactsByCaller;
    /// <summary>
    /// Hasar bir savunma sonucunun urunu (Riposte, Golge Atilmasi govde temasi): kirilma olgusu yine birincildir (XP,
    /// acilis takibi) ama CombatFact.defenseOutcome isaretli yayimlanir; Savunma Butcesini ilerleme olarak yenilemez
    /// (savunma kendi kendini besleyemez).
    /// </summary>
    public bool breakIsDefenseOutcome;
    /// <summary>
    /// V3 P4: dusmanin bu darbeye aktif savunma karari (EnemyBrain.ResolvePlayerStrike). Block: gard bu darbe icin kalkar
    /// (on yay ve gard varsa); Parry / PerfectParry: hasar islenmez, sonuc bayragi doner. None: normal yol.
    /// </summary>
    public EnemyDefenseKind enemyDefense;
    /// <summary>V3 P4: gard baskisi carpani (saldiri agirligi; hafif dusuk baski). 0 = 1.</summary>
    public float guardPressureMultiplier;

    public static EnemyDamagePayload FromHealthDamage(float healthDamage, GameObject instigator = null)
    {
        return new EnemyDamagePayload
        {
            healthDamage = healthDamage,
            stabilityDamage = 0f,
            hasExplicitStabilityDamage = false,
            damageSource = EnemyDamageSource.Unknown,
            hitDirection = Vector2.zero,
            instigator = instigator
        };
    }
}

[Serializable]
public struct EnemyDamageResult
{
    public EnemyDamagePayload payload;
    public EnemyCombatClass targetClass;
    public EnemySpecialDefenseType specialDefenseType;
    public float originalHealthDamage;
    public float originalStabilityDamage;
    public float appliedHealthDamage;
    public float appliedStabilityDamage;
    public float currentStability;
    public float maxStability;
    public bool armorApplied;
    public bool guardApplied;
    public bool brokenBeforeHit;
    public bool didBreak;
    public bool isBroken;
    public bool shouldInterrupt;
    public float interruptDuration;
    public bool ignored;

    // ── F3: uc kaynak (Can / Gard / Denge) ──
    /// <summary>Bu darbe gardi kirdi (aktif savunma acildi; sendeleme sart degil).</summary>
    public bool guardBroke;
    /// <summary>Bu darbe dengeyi kirdi (fiziksel kontrol kaybi).</summary>
    public bool balanceBroke;
    /// <summary>Gardin emdigi hasar (gard sayacindan dusen).</summary>
    public float appliedGuardDamage;
    /// <summary>Darbe sonrasi gard dolulugu (0..1; gard yoksa 0).</summary>
    public float guardFill01;

    // ── V3 P4: dusmanin aktif savunma sonucu (oyuncuya ceza profili ve olgu buradan) ──
    /// <summary>Dusman bu darbeyi aktif olarak blokladi (gard emdi, kirilmadi): oyuncu geri teper.</summary>
    public bool blockedByEnemy;
    /// <summary>Dusman bu darbeyi Parry'ledi (hasar yok).</summary>
    public bool parriedByEnemy;
    /// <summary>Dusman bu darbeyi Perfect Parry'ledi (hasar yok, agir aciklik).</summary>
    public bool perfectParriedByEnemy;
    /// <summary>Gard darbeyi emdi (pasif ya da aktif) ve kirilmadi: oyuncuya isabet Tempo'su yok.</summary>
    public bool AbsorbedByGuard => guardApplied && !guardBroke;
    /// <summary>V3 P8: bu darbe cifte kirilmayi tamamladi (gard + denge birlikte; buyuk aciklik basladi).</summary>
    public bool doubleBreak;

    // ── OnAnyDamageResolved dinleyicileri icin yuklenin bayraklari ve sonuc (EnemyBase doldurur) ──
    public bool isSecondary;
    public bool isAccent;
    public bool isDashAttack;
    public bool isParryCounter;
    public bool isFinisher;
    /// <summary>Gercekten dusen can (zirh/gard sonrasi, 0 = hicbiri dusmedi).</summary>
    public float healthDamageDealt;
    /// <summary>Bu hasar dusmani oldurdu.</summary>
    public bool killed;

    public static EnemyDamageResult Ignored(EnemyDamagePayload payload, EnemyCombatClass targetClass)
    {
        return new EnemyDamageResult
        {
            payload = payload,
            targetClass = targetClass,
            originalHealthDamage = Mathf.Max(0f, payload.healthDamage),
            originalStabilityDamage = Mathf.Max(0f, payload.stabilityDamage),
            ignored = true
        };
    }
}
