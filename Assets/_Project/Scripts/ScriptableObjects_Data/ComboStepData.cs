using UnityEngine;

public enum ComboStepType { Normal, MultiHit, DashStrike }

[System.Serializable]
public class ComboStepData
{
    [Header("Hit")]
    public ComboStepType type = ComboStepType.Normal;
    [Tooltip("Silah hasarına çarpan (1.0 = base hasar)")]
    public float damageMultiplier = 1f;
    [Tooltip("Bu adimin stability damage carpani. 1.0 = silahin varsayilan stability baskisi.")]
    public float stabilityDamageMultiplier = 1f;
    [Tooltip("Bu adımda silah menzeline eklenen bonus")]
    public float rangeBonus = 0f;

    [Header("Animation")]
    [Tooltip("Bu adimin hareket sekli (animasyon ve kilic carpismasi eslesmesi). Auto = sirayla sag-sol.")]
    public AttackMotion motion = AttackMotion.Auto;

    [Header("Timing")]
    [Tooltip("Vuruş öncesi bekleme süresi (saniye). 0 = anında.")]
    public float windupTime = 0f;
    [Tooltip("Sonraki adım inputu için minimum bekleme (saniye)")]
    public float cooldownAfter = 0.15f;
    [Tooltip("Sonraki adım için input penceresi (saniye). Son adımda 0 bırak.")]
    public float comboWindow = 0.6f;

    [Header("Evreler (0 = turet)")]
    [Tooltip("Etkin evre suresi (sn). 0: savurus suresi (coklu vurusta vuruslar arasi + savurus).")]
    public float activeTime = 0f;
    [Tooltip("Toparlanma suresi (sn). 0: eski bekleme formulunden turetilir (max(cooldownAfter, attackRate)).")]
    public float recoveryTime = 0f;
    [Tooltip("Hazirlikta Dash/Parry ile vazgecilemez (taahhutlu agir adim).")]
    public bool committed = false;

    [Header("V3 hareket (kapali = silah profili)")]
    [Tooltip("Acik: bu adimin saldiri yurumesi asagidaki profildir (silah/tur profilini ezer). Dash+saldiri hucum adimini ezmez.")]
    public bool overrideMotionV3 = false;
    [Tooltip("Mesafe (saldiri yonunde, negatif = geri), sure (sn), baslangic (hazirligin orani), yanal aci (derece).")]
    public AttackStepProfile motionV3;
    [Tooltip("Hazirlikta en buyuk donus (derece/sn). 0 = silah profili.")]
    public float prepTurnDegreesPerSecondV3 = 0f;

    [Header("Flags")]
    [Tooltip("Windup sırasında tüm oyuncu inputları bloke edilir")]
    public bool isUninterruptible = false;

    [Header("MultiHit (yalnızca MultiHit tipinde)")]
    [Tooltip("Ardışık vuruş sayısı. Toplam hasar = damageMultiplier × base hasar")]
    public int hitCount = 5;
    [Tooltip("Ardışık vuruşlar arası gecikme (saniye)")]
    public float timeBetweenHits = 0.07f;

    [Header("DashStrike (yalnızca DashStrike tipinde)")]
    public float dashSpeed = 20f;
    public float dashDuration = 0.25f;
}
