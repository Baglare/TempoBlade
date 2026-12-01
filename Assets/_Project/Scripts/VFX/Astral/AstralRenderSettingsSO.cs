using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Sahnenin atmosferi (sis ve ortam isigi). Yerlesim JSON'u yetkilidir: dilim sahnesi onu AstralRenderScope.SetAtmosphere
/// ile calisma aninda verir; AstralRenderSettings yalniz varsayilandir ve degismez.
/// </summary>
[System.Serializable]
public struct AstralAtmosphere
{
    public Color fogColor;
    public float fogMax;
    [Tooltip("ARENA MERKEZINDEN uzaklik (m). Kameradan olculen deger icin FromCameraDistance kullan.")]
    public float fogStart;
    public float fogEnd;
    public Color underColor;
    public float underMax;
    [Tooltip("Zeminin altinda derinlik (m, arti deger).")]
    public float underStart;
    public float underEnd;
    public Color ambientSky;
    public Color ambientEquator;
    public Color ambientGround;
    public float environmentIntensity;

    /// <summary>IsoStage kamerasinin odak noktasina uzakligi: boyut 8 x zoom 0.85 / tan(12 derece).</summary>
    public const float CameraDistance = 32f;

    /// <summary>Kameradan olculen sis uzakligini (yerlesim JSON'u) arena merkezine gore cevirir.</summary>
    public static float FromCameraDistance(float metres) => Mathf.Max(0f, metres - CameraDistance);
}

/// <summary>
/// Dilimin goruntu kurulumu: kendi pipeline'i, Volume profili, cevre kupu, sis ve yansima ayarlari.
/// Editor/AssetStudio/VfxSetup uretir (AstralSlice/Settings/AstralRenderSettings.asset). Ortak URP varliklarina
/// basvurur ama onlari degistirmez.
/// </summary>
[CreateAssetMenu(fileName = "AstralRenderSettings", menuName = "TempoBlade/Astral/Goruntu Ayarlari")]
public class AstralRenderSettingsSO : ScriptableObject
{
    [Header("URP (yalniz dilim)")]
    public UniversalRenderPipelineAsset pipeline;
    [Tooltip("Ayna kamerasinin renderer sirasi (pipeline listesinde). Sahne renderer'i her zaman ilk Universal siradadir.")]
    public int reflectionRendererIndex = 2;
    public VolumeProfile volumeProfile;
    [Tooltip("TempoNeonDirector'un Volume'u 50'dir; dilim profili onun ustunde olmalidir.")]
    public float volumePriority = 100f;

    [Header("Ortam")]
    public Cubemap environment;
    [Range(0f, 4f)] public float environmentIntensity = 1f;
    [Range(0f, 3f)] public float rimScale = 1f;
    [ColorUsage(false, true)] public Color ambientSky = new Color(0.088f, 0.082f, 0.125f);
    [ColorUsage(false, true)] public Color ambientEquator = new Color(0.056f, 0.050f, 0.080f);
    [ColorUsage(false, true)] public Color ambientGround = new Color(0.024f, 0.020f, 0.034f);

    [Header("Sis (uzaklik ve zeminin alti)")]
    public Color fogColor = new Color(0.30f, 0.265f, 0.40f);
    [Range(0f, 1f)] public float fogMax = 0.92f;
    [Tooltip("Arena merkezinden sisin basladigi uzaklik (m). Oynanis alanindan buyuk tut.")]
    public float fogStart = 19f;
    public float fogEnd = 95f;
    public float underStart = 2f;
    public float underEnd = 22f;

    [Header("Uzak sis duzeltmesi (yerlesimin atmosferine de uygulanir)")]
    [Tooltip("Uzak sis renginin dogrusal carpani: arka plan oynanis zemininden acik kalir.")]
    [Range(0.5f, 3f)] public float farFogGain = 1.55f;
    [Tooltip("Sis baslangicindan cikarilan uzaklik (m).")]
    public float farFogAdvance = 2f;
    [Tooltip("Sis araliginin (bitis - baslangic) carpani.")]
    [Range(0.2f, 1f)] public float farFogRange = 0.55f;

    /// <summary>Bu varligin varsayilan atmosferi (yerlesim vermezse).</summary>
    public AstralAtmosphere DefaultAtmosphere => new AstralAtmosphere
    {
        fogColor = fogColor, fogMax = fogMax, fogStart = fogStart, fogEnd = fogEnd,
        underColor = fogColor, underMax = fogMax, underStart = underStart, underEnd = underEnd,
        ambientSky = ambientSky, ambientEquator = ambientEquator, ambientGround = ambientGround,
        environmentIntensity = environmentIntensity
    };

    [Header("Yansima")]
    public bool planarReflection = true;
    [Range(0.25f, 1f)] public float reflectionScale = 0.5f;
    [Range(0f, 3f)] public float reflectionStrength = 1f;
    [Tooltip("Ayna kirpma duzleminin zeminden yuksekligi (m): zeminin kendisi ve 2D uyari katmani yansimaya girmez.")]
    public float reflectionClip = 0.03f;
    public float reflectionFar = 80f;
    [Tooltip("Yansimada arena disinin parlakligi (sis renginin kati).")]
    [Range(0f, 3f)] public float reflectionHaze = 0.22f;

    [Header("T3 donusumu")]
    [Tooltip("Agirligi T2 -> T3 arasinda 0 -> 1 olan ikinci profil (onceligi ana profilin bir ustu).")]
    public VolumeProfile brokenProfile;
}
