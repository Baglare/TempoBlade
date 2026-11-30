using System;
using UnityEngine;

/// <summary>
/// Bir formun (Karma / Insan / Iblis) oynanis ayarlari. Tasarim: Docs/design/form-sistemi.md
/// Karma (None) profilinin varsayilanlari bugunku oynanisi birebir korur (tum carpanlar 1, ozellikler kapali).
/// </summary>
[Serializable]
public class HeroFormProfile
{
    [Header("Tempo")]
    [Tooltip("Pozitif tempo kazanci carpani.")]
    public float tempoGainMultiplier = 1f;
    [Tooltip("Tempo dusus hizi carpani.")]
    public float tempoDecayMultiplier = 1f;
    [Tooltip("Hasar alinca tempo cezasi carpani.")]
    public float tempoDamagePenaltyMultiplier = 1f;
    [Tooltip("Kademe basina hasar carpani (T0, T1, T2, T3).")]
    public float[] tierDamageMultipliers = { 1f, 1.2f, 1.5f, 2f };
    [Tooltip("Tempo kademesine bagli can yenilenmesi carpani.")]
    public float healthRegenMultiplier = 1f;

    [Header("Parry")]
    [Tooltip("V2 Parry penceresi carpani. V3 okumaz (parryWindowMultiplierV3); asset uyumlulugu icin durur.")]
    public float parryWindowMultiplier = 1f;
    [Tooltip("V3 P9 Parry penceresi carpani (plan bolum 3: pencere 0.18 / Perfect 0.08 sn; form farki sektor acisindadir). " +
             "Yeni alan: eski asset'te yok, kod varsayilani 1 gecerli.")]
    public float parryWindowMultiplierV3 = 1f;
    [Tooltip("Yakin dovus parry'si otomatik karsi vurus (riposte) yapar.")]
    public bool riposteOnMeleeParry = false;
    [Tooltip("Riposte hasari: tempo carpanli temel vurus hasarinin kati.")]
    public float riposteDamageMultiplier = 0.8f;
    [Tooltip("Mukemmel parry'de riposte hasarina ek carpan.")]
    public float ripostePerfectMultiplier = 1.5f;
    public float riposteStunSeconds = 0.6f;
    [Tooltip("Parry mermileri perk olmadan da geri yollar.")]
    public bool parryDeflectsProjectiles = false;
    [Tooltip("Parry tusu parry yerine Kanli Kabul baslatir.")]
    public bool parryReplacedByBloodAccept = false;

    [Header("Kanli Kabul")]
    public float bloodAcceptWindow = 0.35f;
    public float bloodAcceptCooldown = 0.55f;
    [Tooltip("Kabul penceresinde alinan hasar orani (0.5 = yarisi).")]
    [Range(0f, 1f)] public float bloodAcceptDamageTaken = 0.5f;
    [Tooltip("Emilen her hasar puani icin tempo.")]
    public float bloodAcceptTempoPerDamage = 1f;
    [Tooltip("Kabulden sonra sonraki vurusa eklenen karsi saldiri bonusu (0.75 = +%75).")]
    public float bloodAcceptCounterBonus = 0.75f;
    [Tooltip("Emilen hasara gore ek karsi saldiri bonusu (hasar puani basina).")]
    public float bloodAcceptCounterBonusPerDamage = 0.02f;
    public float bloodAcceptMaxCounterBonus = 1.5f;

    [Header("Can calma")]
    [Tooltip("Vurulan hasarin can olarak geri donen orani.")]
    public float lifeStealFraction = 0f;
    public TempoManager.TempoTier lifeStealMinTier = TempoManager.TempoTier.T2;

    [Header("Dash")]
    public float dodgeSpeedMultiplier = 1f;
    public float dodgeDurationMultiplier = 1f;
    [Tooltip("Dash bekleme suresi carpani (T0, T1, T2, T3).")]
    public float[] dodgeCooldownByTier = { 1f, 1f, 1f, 1f };
    [Tooltip("V2 Dash form dokunulmazligi. V3 okumaz (formDodgeInvulnerabilityV3); asset uyumlulugu icin durur.")]
    public float formDodgeInvulnerability = 0f;
    [Tooltip("V3 P9 formun Dash dokunulmazlik penceresi (sn; Dash'in kendi 0.16 sn penceresiyle en buyugu). Plan bolum 3 " +
             "tablosu 0.16 sn; yeni alan, kod varsayilani 0 (eski asset'in Insan 0.2 degeri V3 Dash'i uzatmaz).")]
    public float formDodgeInvulnerabilityV3 = 0f;
    [Tooltip("Son anda kacis: dash basladiginda yakin bir dusmanin vurusuna en cok bu kadar kaldiysa tetiklenir. 0 = kapali.")]
    public float nearMissThreshold = 0f;
    public float nearMissRadius = 3f;
    public float nearMissSlowSeconds = 0.4f;
    [Range(0.05f, 1f)] public float nearMissTimeScale = 0.35f;
    public float nearMissCounterBonus = 0.6f;
    [Tooltip("Dash dusmanlarin icinden gecer.")]
    public bool dashPassesThroughEnemies = false;
    [Tooltip("Dash'te temas edilen dusmana verilen hasar (tempo carpanli temel vurus hasarinin kati). 0 = yok.")]
    public float dashContactDamageMultiplier = 0f;
    public float dashContactRadius = 0.7f;

    [Header("Vurus")]
    [Tooltip("Ritim vurusu: kombo penceresinin son bu kadarlik kisminda basilan vurus. 0 = kapali.")]
    [Range(0f, 1f)] public float rhythmWindowFraction = 0f;
    public float rhythmDamageBonus = 0.35f;
    [Tooltip("Erken basma: kombo penceresinin ilk bu kadarlik kisminda basilan vurus ritmi bozar. 0 = kapali.")]
    [Range(0f, 1f)] public float rhythmEarlyFraction = 0f;
    [Tooltip("Ritmi bozan vurusun hasar kaybi (0.2 = %20 eksik).")]
    public float rhythmEarlyPenalty = 0.2f;
    [Tooltip("Kombo son adimdan sonra bitmez, basa doner.")]
    public bool endlessCombo = false;
    [Tooltip("Her tam tur icin saldiri hizi bonusu.")]
    public float comboLoopSpeedBonus = 0.12f;
    public float comboLoopMaxSpeedBonus = 0.6f;

    [Header("Carpisma")]
    public float clashTempoMultiplier = 1f;
    public float clashStabilityMultiplier = 1f;
    public float clashPushMultiplier = 1f;
    [Tooltip("Carpismada dusmana verilen can hasari (tempo carpanli temel vurus hasarinin kati). 0 = yok.")]
    public float clashHealthDamageMultiplier = 0f;

    [Header("Infaz")]
    [Tooltip("Infazdan sonra tempo dusmez.")]
    public bool finisherKeepsTempo = false;
    [Tooltip("Infaz cevresindeki dusmanlara alan hasari (yaricap). 0 = yok.")]
    public float finisherAreaRadius = 0f;
    public float finisherAreaDamageMultiplier = 1.5f;

    public float GetTierDamageMultiplier(TempoManager.TempoTier tier)
    {
        int i = (int)tier;
        if (tierDamageMultipliers == null || i >= tierDamageMultipliers.Length)
            return 1f;
        return tierDamageMultipliers[i];
    }

    public float GetDodgeCooldownMultiplier(TempoManager.TempoTier tier)
    {
        int i = (int)tier;
        if (dodgeCooldownByTier == null || i >= dodgeCooldownByTier.Length)
            return 1f;
        return Mathf.Max(0.05f, dodgeCooldownByTier[i]);
    }

    public static HeroFormProfile CreateHuman()
    {
        return new HeroFormProfile
        {
            tempoDecayMultiplier = 0.6f,
            tempoDamagePenaltyMultiplier = 0.5f,
            tierDamageMultipliers = new[] { 1f, 1.2f, 1.45f, 1.7f },
            parryWindowMultiplier = 1.2f,
            riposteOnMeleeParry = true,
            parryDeflectsProjectiles = true,
            rhythmEarlyFraction = 0.2f,
            dodgeSpeedMultiplier = 0.85f,
            dodgeDurationMultiplier = 0.8f,
            formDodgeInvulnerability = 0.2f,
            nearMissThreshold = 0.25f,
            rhythmWindowFraction = 0.5f,
            clashTempoMultiplier = 0.5f,
            finisherKeepsTempo = true,
        };
    }

    public static HeroFormProfile CreateDemon()
    {
        return new HeroFormProfile
        {
            tempoGainMultiplier = 1.3f,
            tempoDecayMultiplier = 1.5f,
            tempoDamagePenaltyMultiplier = 1.5f,
            tierDamageMultipliers = new[] { 0.8f, 1.25f, 1.65f, 2.4f },
            healthRegenMultiplier = 0.5f,
            parryReplacedByBloodAccept = true,
            lifeStealFraction = 0.08f,
            dodgeSpeedMultiplier = 1.15f,
            dodgeCooldownByTier = new[] { 1f, 0.85f, 0.7f, 0.55f },
            dashPassesThroughEnemies = true,
            dashContactDamageMultiplier = 0.5f,
            endlessCombo = true,
            clashTempoMultiplier = 1.2f,
            clashStabilityMultiplier = 1.5f,
            clashPushMultiplier = 1.8f,
            clashHealthDamageMultiplier = 0.6f,
            finisherAreaRadius = 2.5f,
        };
    }
}

/// <summary>
/// Uc formun ayar seti. Asset yoksa kod varsayilanlari kullanilir;
/// ayarlamak icin "TempoBlade/Form (Test)/Ayar Asset'ini Olustur" menusuyle Resources altina olusturulur.
/// </summary>
[CreateAssetMenu(menuName = "TempoBlade/Hero Form Tuning", order = 110)]
public class HeroFormTuningSO : ScriptableObject
{
    public const string ResourcePath = "HeroFormTuning";

    [Tooltip("Secimden onceki karma hal. Varsayilanlar bugunku oynanisi korur.")]
    public HeroFormProfile none = new HeroFormProfile();
    [Tooltip("Insan: Kirik Boynuz (kontrol).")]
    public HeroFormProfile human = HeroFormProfile.CreateHuman();
    [Tooltip("Iblis: Kana Teslim (risk).")]
    public HeroFormProfile demon = HeroFormProfile.CreateDemon();

    [Header("Rota dusmanlari")]
    [Tooltip("Form secildikten sonra kahramanin kendi tarafindaki bir dusmanin karsi taraftaki karsiligiyla degistirilme olasiligi.")]
    [Range(0f, 1f)] public float routeEnemySwapChance = 0.75f;

    [Header("Catlak Ayna (form degisimi)")]
    [Tooltip("Formu obur tarafa ceviren esyanin altin bedeli.")]
    [Min(0)] public int crackedMirrorGoldCost = 600;

    public HeroFormProfile Get(TempoBladeForm form)
    {
        switch (form)
        {
            case TempoBladeForm.Human: return human ?? (human = HeroFormProfile.CreateHuman());
            case TempoBladeForm.Demon: return demon ?? (demon = HeroFormProfile.CreateDemon());
            default: return none ?? (none = new HeroFormProfile());
        }
    }
}

/// <summary>
/// Forma bagli T3 skill dugumlerinin etki anahtarlari. Her biri yuzde (Percent) StatModifier'dir
/// ve aktif formun profilindeki ilgili alani (1 + yuzde) ile carpar. Ornek: +0.5 = %50 artis, -0.3 = %30 azalis.
/// </summary>
public static class HeroFormEffectKeys
{
    // Parry ekseni
    public const string RiposteDamage = "formRiposteDamage";
    public const string ParryWindow = "formParryWindow";
    public const string RiposteStun = "formRiposteStun";
    public const string BloodTaken = "formBloodTaken";
    public const string BloodCounter = "formBloodCounter";
    public const string BloodWindow = "formBloodWindow";
    // Dash ekseni
    public const string NearMissSlow = "formNearMissSlow";
    public const string DashInvulnerability = "formDashInvulnerability";
    public const string NearMissCounter = "formNearMissCounter";
    public const string DashContactDamage = "formDashContactDamage";
    public const string DashCooldown = "formDashCooldown";
    public const string DashContactRadius = "formDashContactRadius";
    // Overdrive ekseni
    public const string TempoDecay = "formTempoDecay";
    public const string TempoPenalty = "formTempoPenalty";
    public const string T3Damage = "formT3Damage";
    public const string LifeSteal = "formLifeSteal";
    public const string FinisherRadius = "formFinisherRadius";
    // Cadence ekseni
    public const string RhythmDamage = "formRhythmDamage";
    public const string RhythmWindow = "formRhythmWindow";
    public const string HealthRegen = "formHealthRegen";
    public const string LoopSpeed = "formLoopSpeed";
    public const string LoopMax = "formLoopMax";
    public const string ClashDamage = "formClashDamage";

    public static readonly string[] All =
    {
        RiposteDamage, ParryWindow, RiposteStun, BloodTaken, BloodCounter, BloodWindow,
        NearMissSlow, DashInvulnerability, NearMissCounter, DashContactDamage, DashCooldown, DashContactRadius,
        TempoDecay, TempoPenalty, T3Damage, LifeSteal, FinisherRadius,
        RhythmDamage, RhythmWindow, HealthRegen, LoopSpeed, LoopMax, ClashDamage
    };
}

/// <summary>Aktif formun ayarlarina tek erisim noktasi (temel profil + forma bagli T3 skill bonuslari).</summary>
public static class HeroFormTuning
{
    private static HeroFormTuningSO cached;
    private static HeroFormProfile effective;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cached = null;
        effective = null;
    }

    /// <summary>Form veya skill build degisince cagrilir; etkin profil yeniden hesaplanir.</summary>
    public static void Invalidate() => effective = null;

    public static HeroFormTuningSO Asset
    {
        get
        {
            if (cached == null)
            {
                cached = Resources.Load<HeroFormTuningSO>(HeroFormTuningSO.ResourcePath);
                if (cached == null)
                {
                    cached = ScriptableObject.CreateInstance<HeroFormTuningSO>();
                    cached.hideFlags = HideFlags.DontSave;
                }
            }
            return cached;
        }
    }

    /// <summary>Su anki formun etkin profili (temel ayar + acik T3 dugumleri). Degistirmeyin; kopyadir.</summary>
    public static HeroFormProfile Active
    {
        get
        {
            if (effective == null)
                effective = BuildEffective(Asset.Get(HeroFormState.Current));
            return effective;
        }
    }

    /// <summary>
    /// Etkin profil = temel profilin kopyasi. Eski forma bagli T3 skill dugumleri (HeroFormEffectKeys) emeklidir ve artik
    /// okunmaz; yeni form perk'leri (Insan/Iblis agaclari) PerkStats uzerinden ilgili sistemlerde uygulanir.
    /// ApplyLegacyT3 eski davranis icin (testler/geri donus) korunur, oynanista cagrilmaz.
    /// </summary>
    private static HeroFormProfile BuildEffective(HeroFormProfile source)
    {
        return JsonUtility.FromJson<HeroFormProfile>(JsonUtility.ToJson(source));
    }

    /// <summary>Emekli: eski T3 form dugumlerinin yuzde bonuslarini profile uygular. Oynanista kullanilmaz.</summary>
    public static HeroFormProfile ApplyLegacyT3(HeroFormProfile source, PlayerBuild build)
    {
        HeroFormProfile p = JsonUtility.FromJson<HeroFormProfile>(JsonUtility.ToJson(source));
        if (build == null)
            return p;

        float M(string key) => Mathf.Max(0f, 1f + build.GetPercentBonus(key));

        p.riposteDamageMultiplier *= M(HeroFormEffectKeys.RiposteDamage);
        p.parryWindowMultiplier *= M(HeroFormEffectKeys.ParryWindow);
        p.riposteStunSeconds *= M(HeroFormEffectKeys.RiposteStun);
        p.bloodAcceptDamageTaken = Mathf.Clamp01(p.bloodAcceptDamageTaken * M(HeroFormEffectKeys.BloodTaken));
        p.bloodAcceptCounterBonus *= M(HeroFormEffectKeys.BloodCounter);
        p.bloodAcceptMaxCounterBonus *= M(HeroFormEffectKeys.BloodCounter);
        p.bloodAcceptWindow *= M(HeroFormEffectKeys.BloodWindow);

        p.nearMissSlowSeconds *= M(HeroFormEffectKeys.NearMissSlow);
        p.formDodgeInvulnerability *= M(HeroFormEffectKeys.DashInvulnerability);
        p.nearMissCounterBonus *= M(HeroFormEffectKeys.NearMissCounter);
        p.dashContactDamageMultiplier *= M(HeroFormEffectKeys.DashContactDamage);
        p.dashContactRadius *= M(HeroFormEffectKeys.DashContactRadius);
        if (p.dodgeCooldownByTier != null)
            for (int i = 0; i < p.dodgeCooldownByTier.Length; i++)
                p.dodgeCooldownByTier[i] *= M(HeroFormEffectKeys.DashCooldown);

        p.tempoDecayMultiplier *= M(HeroFormEffectKeys.TempoDecay);
        p.tempoDamagePenaltyMultiplier *= M(HeroFormEffectKeys.TempoPenalty);
        if (p.tierDamageMultipliers != null && p.tierDamageMultipliers.Length > 3)
            p.tierDamageMultipliers[3] *= M(HeroFormEffectKeys.T3Damage);
        p.lifeStealFraction *= M(HeroFormEffectKeys.LifeSteal);
        p.finisherAreaRadius *= M(HeroFormEffectKeys.FinisherRadius);

        p.rhythmDamageBonus *= M(HeroFormEffectKeys.RhythmDamage);
        p.rhythmWindowFraction = Mathf.Clamp01(p.rhythmWindowFraction * M(HeroFormEffectKeys.RhythmWindow));
        p.healthRegenMultiplier *= M(HeroFormEffectKeys.HealthRegen);
        p.comboLoopSpeedBonus *= M(HeroFormEffectKeys.LoopSpeed);
        p.comboLoopMaxSpeedBonus *= M(HeroFormEffectKeys.LoopMax);
        p.clashHealthDamageMultiplier *= M(HeroFormEffectKeys.ClashDamage);
        return p;
    }
}
