using UnityEngine;

/// <summary>
/// Hissiyat ayarlari (Docs/design/hissiyat.md): butun duraklama, sarsinti ve ekran efekti siddetleri tek yerde.
/// Asset yoksa kod varsayilanlari kullanilir ("TempoBlade/Hissiyat/Ayar Asset'ini Olustur" ile Resources'a kurulur).
/// Oyuncu ayarlari (Ayarlar > Ekran sarsintisi / Ekran parlamasi) bunlarin ustune carpilir.
/// </summary>
[CreateAssetMenu(menuName = "TempoBlade/Game Feel", order = 113)]
public class GameFeelSO : ScriptableObject
{
    public const string ResourcePath = "GameFeel";

    [Header("Genel carpanlar")]
    [Tooltip("Tum vurus duraklamalarinin sure carpani (0 = kapali).")]
    [Min(0f)] public float hitStopMultiplier = 1f;
    [Tooltip("Tum kamera sarsintilarinin guc carpani.")]
    [Min(0f)] public float shakeMultiplier = 1f;
    [Tooltip("Tum ekran kenari efektlerinin parlaklik carpani.")]
    [Min(0f)] public float flashMultiplier = 1f;

    [Header("Hasar alma")]
    [Tooltip("Hasar alininca kirmizi ekran kenari (can yuzdesine gore buyur).")]
    public Color hurtColor = new Color32(0xEF, 0x44, 0x44, 0xFF);
    public float hurtFlashMin = 0.35f;
    public float hurtFlashMax = 0.85f;
    public float hurtFlashSeconds = 0.35f;
    [Tooltip("Hasar sarsintisi: taban + can yuzdesi x olcek.")]
    public float hurtShakeBase = 2.5f;
    public float hurtShakePerHealthFraction = 18f;
    public float hurtShakeSeconds = 0.22f;
    [Tooltip("Bu can yuzdesinin ustundeki darbeler 'agir' sayilir: kisa duraklama.")]
    [Range(0f, 1f)] public float heavyHurtFraction = 0.15f;
    public float heavyHurtStopSeconds = 0.07f;
    [Range(0.01f, 1f)] public float heavyHurtStopScale = 0.15f;
    [Tooltip("Can bu yuzdenin altindayken kenarda yavas nabiz.")]
    [Range(0f, 1f)] public float lowHealthPulseBelow = 0.3f;
    public float lowHealthPulseAlpha = 0.28f;

    [Header("Kanli Kabul (normal hasardan ayri okunsun)")]
    public Color bloodAcceptColor = new Color32(0xB0, 0x2A, 0x6A, 0xFF);
    public float bloodAcceptFlash = 0.55f;

    [Header("Parry")]
    public Color perfectParryColor = new Color32(0x22, 0xD3, 0xEE, 0xFF);
    public float perfectParryFlash = 0.55f;
    [Tooltip("Mukemmel parry'de kisa yavas cekim (vurus duraklamasinin ustune).")]
    public float perfectParrySlowSeconds = 0.14f;
    [Range(0.01f, 1f)] public float perfectParrySlowScale = 0.3f;
    public Color parryColor = new Color32(0xF5, 0xF5, 0xF5, 0xFF);
    public float parryFlash = 0.22f;
    public Color deflectColor = new Color32(0x22, 0xD3, 0xEE, 0xFF);
    public float deflectFlash = 0.2f;
    public Color riposteColor = new Color32(0xC9, 0xCE, 0xD6, 0xFF);
    public float riposteFlash = 0.35f;

    [Header("Tempo kademesi")]
    [Tooltip("Kademe yukselince kenar rengi (T1, T2, T3).")]
    public Color[] tierUpColors =
    {
        new Color32(0x22, 0xD3, 0xEE, 0xFF),
        new Color32(0x8B, 0x5C, 0xF6, 0xFF),
        new Color32(0xEF, 0x44, 0x44, 0xFF)
    };
    public float tierUpFlash = 0.4f;
    [Tooltip("Hasar yuzunden kademe dusunce gri kenar.")]
    public Color tierDownColor = new Color32(0x5A, 0x5A, 0x5A, 0xFF);
    public float tierDownFlash = 0.45f;

    [Header("Vurus vurgulari (CombatFeedbackDirector'in ustune)")]
    [Tooltip("Dusmani olduren vurusta ek kisa duraklama.")]
    public float killStopSeconds = 0.05f;
    [Range(0.01f, 1f)] public float killStopScale = 0.1f;
    public float killShake = 1.6f;
    [Tooltip("Karsi saldiri (parry/carpisma/dash sonrasi) bonuslu vurusta ek duraklama.")]
    public float counterHitStopSeconds = 0.04f;
    [Range(0.01f, 1f)] public float counterHitStopScale = 0.08f;
    public Color counterHitColor = new Color32(0x8B, 0x5C, 0xF6, 0xFF);
    public float counterHitFlash = 0.18f;
    [Tooltip("Odadaki son dusman olunce yavas cekim.")]
    public float lastEnemySlowSeconds = 0.45f;
    [Range(0.01f, 1f)] public float lastEnemySlowScale = 0.3f;

    [Header("Olum, iyilesme, hasar alma (2. tur)")]
    public bool deathBursts = true;
    [Tooltip("Olen dusmandan oyuncuya ucan enerji parcaciklari.")]
    public bool deathEnergyWisps = true;
    [Tooltip("Seri oldurme penceresi (sn): ÇİFTE!/ÜÇLÜ!/KATLİAM!")]
    public float multiKillWindow = 1.2f;
    public float multiKillSlowSeconds = 0.25f;
    [Range(0.01f, 1f)] public float multiKillSlowScale = 0.35f;
    public Color healColor = new Color32(0x4A, 0xDE, 0x80, 0xFF);
    public float healFlash = 0.35f;
    [Tooltip("Kucuk iyilesmeler (can calma) bu sure boyunca toplanip tek efekt olarak gosterilir.")]
    public float healGatherSeconds = 0.3f;
    [Tooltip("Bu can oraninin altindaki toplam iyilesme ekran kenari gostermez (yalniz parilti).")]
    [Range(0f, 1f)] public float healEdgeMinFraction = 0.04f;
    public bool hurtGlitch = true;
    [Tooltip("Bu can oraninin ustundeki darbede glitch bantlari.")]
    [Range(0f, 1f)] public float hurtGlitchMinFraction = 0.08f;
    public float hurtMeterShake = 6f;

    [Header("Son anda kacis (Insan)")]
    public Color nearMissColor = new Color32(0xC9, 0xCE, 0xD6, 0xFF);
    public float nearMissFlash = 0.4f;
}

/// <summary>Hissiyat ayarlarina tek erisim noktasi (asset + oyuncu ayarlari).</summary>
public static class GameFeel
{
    private static GameFeelSO cached;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => cached = null;

    public static GameFeelSO Asset
    {
        get
        {
            if (cached == null)
            {
                cached = Resources.Load<GameFeelSO>(GameFeelSO.ResourcePath);
                if (cached == null)
                {
                    cached = ScriptableObject.CreateInstance<GameFeelSO>();
                    cached.hideFlags = HideFlags.DontSave;
                }
            }
            return cached;
        }
    }

    /// <summary>Vurus duraklamasi carpani: asset x oyuncu ayari (Oynanis > Vurus duraklamasi).</summary>
    public static float HitStopMultiplier => Mathf.Max(0f, Asset.hitStopMultiplier) * TempoSettings.HitStopStrength;
    public static float ShakeMultiplier => Mathf.Max(0f, Asset.shakeMultiplier);
    /// <summary>Ekran efekti carpani: asset x oyuncu ayari.</summary>
    public static float FlashMultiplier => Mathf.Max(0f, Asset.flashMultiplier) * TempoSettings.ScreenFlash;
}
