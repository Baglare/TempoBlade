using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Kahramanin bir silah turu icin animasyon seti.</summary>
[Serializable]
public class WeaponAnimationBinding
{
    public WeaponType weaponType = WeaponType.Sword;
    public CombatAnimationSetSO set;
}

/// <summary>Bir dusman tipi icin animasyon seti. Anahtar EnemySO asset adinin basiyla eslesir ("Enemy_Duelist").</summary>
[Serializable]
public class EnemyAnimationBinding
{
    [Tooltip("EnemySO asset adinin basi (buyuk/kucuk harf duyarsiz). Ornek: Enemy_Duelist")]
    public string enemyKey = "";
    public CombatAnimationSetSO set;
}

/// <summary>
/// Kilic carpismasi eslesme kurali: (kahramanin silahi + hareketi) x (dusman + saldirisi) -> iki tarafin tepkisi.
/// Bos/Any birakilan alanlar "hepsi" demektir; en cok alani dolu olan (en ozel) kural kazanir.
/// Hic kural eslesmezse ClashChoreography icindeki genel yon mantigi kullanilir.
/// </summary>
[Serializable]
public class ClashRule
{
    [Tooltip("Aciklama (yalnizca editor icin).")]
    public string note;

    [Header("Kahraman tarafi")]
    [Tooltip("Unknown = butun silahlar.")]
    public WeaponType weaponType = WeaponType.Unknown;
    [Tooltip("Auto = butun hareketler.")]
    public AttackMotion playerMotion = AttackMotion.Auto;

    [Header("Dusman tarafi")]
    [Tooltip("EnemySO asset adinin basi. Bos = butun dusmanlar.")]
    public string enemyKey = "";
    [Tooltip("Auto = butun hareketler.")]
    public AttackMotion enemyMotion = AttackMotion.Auto;
    [Tooltip("Saldiri kimligi ('cleave', 'stab', 'punish'...). Bos = hepsi.")]
    public string enemyAttackId = "";

    [Header("Sonuc")]
    public ClashReaction playerReaction = ClashReaction.RecoilBack;
    public ClashReaction enemyReaction = ClashReaction.RecoilBack;
    [Tooltip("Bu eslesmeye ozel kahraman klibi (bossa setteki tepki klibi / prosedurel poz).")]
    public AnimationClip playerClip;
    [Tooltip("Bu eslesmeye ozel dusman klibi (bossa setteki tepki klibi / prosedurel poz).")]
    public AnimationClip enemyClip;
    [Tooltip("Tepkinin siddeti (prosedurel pozun buyuklugu).")]
    [Range(0.25f, 2.5f)] public float intensity = 1f;

    public int Specificity(WeaponType weapon, AttackMotion pMotion, string eKey, AttackMotion eMotion, string eAttackId)
    {
        int score = 0;
        if (weaponType != WeaponType.Unknown) { if (weaponType != weapon) return -1; score += 4; }
        if (playerMotion != AttackMotion.Auto) { if (playerMotion != pMotion) return -1; score += 3; }
        if (!string.IsNullOrEmpty(enemyKey))
        {
            if (string.IsNullOrEmpty(eKey) || !eKey.StartsWith(enemyKey, StringComparison.OrdinalIgnoreCase)) return -1;
            score += 5;
        }
        if (enemyMotion != AttackMotion.Auto) { if (enemyMotion != eMotion) return -1; score += 3; }
        if (!string.IsNullOrEmpty(enemyAttackId))
        {
            if (!string.Equals(enemyAttackId, eAttackId, StringComparison.OrdinalIgnoreCase)) return -1;
            score += 6;
        }
        return score;
    }
}

/// <summary>Prosedurel tepki pozu: karakter uzayinda (X sag, Y yukari, Z ileri) derece cinsinden kemik donusleri.</summary>
[Serializable]
public class ReactionPose
{
    public ClashReaction reaction = ClashReaction.RecoilBack;
    [Tooltip("Bel/omurga donusu (X: one(+)/arkaya(-) egilme, Y: saga(+)/sola(-) donme, Z: yana yatma).")]
    public Vector3 spine;
    public Vector3 chest;
    public Vector3 head;
    [Tooltip("Silah kolu (sag ust kol).")]
    public Vector3 weaponArm;
    [Tooltip("Silah on kolu.")]
    public Vector3 weaponForearm;
    [Tooltip("Bos kol (sol ust kol).")]
    public Vector3 offArm;
    [Tooltip("Modelin karakter uzayinda kaymasi (m).")]
    public Vector3 rootOffset;
    [Tooltip("Poza ulasma suresi (sn).")]
    public float attack = 0.05f;
    [Tooltip("Pozda kalma suresi (sn).")]
    public float hold = 0.09f;
    [Tooltip("Normale donme suresi (sn).")]
    public float release = 0.28f;
}

/// <summary>
/// Dovus animasyon kutuphanesi (Resources/CombatAnimationLibrary). Uc isi vardir:
/// 1) Kahramanin her silah turu icin animasyon setini,
/// 2) her dusman tipi icin animasyon setini,
/// 3) carpisma eslesme kurallarini ve prosedurel tepki pozlarini tutar.
/// Asset yoksa kod varsayilanlari calisir (ClashChoreography, CombatAnimationPlayer).
/// Kurulum: TempoBlade/Animasyon/Dovus Animasyon Kutuphanesini Kur.
/// </summary>
[CreateAssetMenu(fileName = "CombatAnimationLibrary", menuName = "TempoBlade/Animasyon/Dovus Animasyon Kutuphanesi")]
public class CombatAnimationLibrarySO : ScriptableObject
{
    public const string ResourcePath = "CombatAnimationLibrary";

    [Header("Kahraman: silah turu -> set")]
    public CombatAnimationSetSO defaultHeroSet;
    public List<WeaponAnimationBinding> heroSets = new List<WeaponAnimationBinding>();

    [Header("Dusman: tip -> set")]
    public CombatAnimationSetSO defaultEnemySet;
    public List<EnemyAnimationBinding> enemySets = new List<EnemyAnimationBinding>();

    [Header("Carpisma eslesmeleri (ozelden genele; bos ise yon mantigi)")]
    public List<ClashRule> clashRules = new List<ClashRule>();

    [Header("Prosedurel tepki pozlari (bos birakilanlar kod varsayilanini kullanir)")]
    public List<ReactionPose> reactionPoses = new List<ReactionPose>();

    [Header("Baglamsal savunma eslesmeleri (2D; bos ise DefenseAnimationMatch.DefaultRules)")]
    [Tooltip("Parry / Kusursuz Parry / saptirma / Kanli Kabul -> hareket adi. En ozel kural kazanir; eslesme yoksa genel Parry klibi.")]
    public List<DefenseAnimationRule> defenseRules = new List<DefenseAnimationRule>();

    private List<DefenseAnimationRule> defaultDefenseRules;

    /// <summary>Gecerli savunma kurallari: asset'te liste doluysa o, bossa koddaki varsayilan tablo.</summary>
    public IReadOnlyList<DefenseAnimationRule> DefenseRules
    {
        get
        {
            if (defenseRules != null && defenseRules.Count > 0) return defenseRules;
            return defaultDefenseRules ?? (defaultDefenseRules = DefenseAnimationMatch.DefaultRules());
        }
    }

    /// <summary>
    /// Dilimin kendi kutuphanesi (SliceRoot verir). Yalniz AstralSlice.Active iken ortak kutuphanenin yerine gecer;
    /// V2 klipleri yalniz burada kayitlidir, ortak kutuphane ve setler degismez.
    /// </summary>
    public static CombatAnimationLibrarySO SliceOverride { get; set; }

    private static CombatAnimationLibrarySO cached;
    private static bool searched;

    /// <summary>Resources'taki kutuphane; yoksa null (kod varsayilanlari calisir).</summary>
    public static CombatAnimationLibrarySO Instance
    {
        get
        {
            if (AstralSlice.Active && SliceOverride != null) return SliceOverride;
            if (cached == null && !searched)
            {
                cached = Resources.Load<CombatAnimationLibrarySO>(ResourcePath);
                searched = true;
            }
            return cached;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cached = null;
        searched = false;
        SliceOverride = null;
    }

    public CombatAnimationSetSO HeroSet(WeaponType weaponType)
    {
        for (int i = 0; i < heroSets.Count; i++)
            if (heroSets[i] != null && heroSets[i].set != null && heroSets[i].weaponType == weaponType)
                return heroSets[i].set;
        return defaultHeroSet;
    }

    public CombatAnimationSetSO EnemySet(string enemyKey)
    {
        CombatAnimationSetSO best = null;
        int bestLength = -1;
        if (!string.IsNullOrEmpty(enemyKey))
        {
            for (int i = 0; i < enemySets.Count; i++)
            {
                var b = enemySets[i];
                if (b == null || b.set == null || string.IsNullOrEmpty(b.enemyKey)) continue;
                if (enemyKey.StartsWith(b.enemyKey, StringComparison.OrdinalIgnoreCase) && b.enemyKey.Length > bestLength)
                {
                    best = b.set;
                    bestLength = b.enemyKey.Length;
                }
            }
        }
        return best != null ? best : defaultEnemySet;
    }

    public ClashRule FindRule(WeaponType weapon, AttackMotion playerMotion, string enemyKey, AttackMotion enemyMotion, string enemyAttackId)
    {
        ClashRule best = null;
        int bestScore = -1;
        for (int i = 0; i < clashRules.Count; i++)
        {
            var r = clashRules[i];
            if (r == null) continue;
            int s = r.Specificity(weapon, playerMotion, enemyKey, enemyMotion, enemyAttackId);
            if (s > bestScore) { bestScore = s; best = r; }
        }
        return best;
    }

    public ReactionPose FindPose(ClashReaction reaction)
    {
        for (int i = 0; i < reactionPoses.Count; i++)
            if (reactionPoses[i] != null && reactionPoses[i].reaction == reaction)
                return reactionPoses[i];
        return null;
    }
}
