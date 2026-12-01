using System;
using UnityEngine;

/// <summary>tb.vfx/1 olay adlari (V2_SOZLESMESI.md bolum 4). Sira varlikta saklanir: yalniz sona ekle.</summary>
public enum AstralVfxEvent
{
    Swing = 0,
    Hit = 1,
    Accent = 2,
    Parry = 3,
    PerfectParry = 4,
    Clash = 5,
    Dash = 6,
    BloodAccept = 7,
    TierUp = 8,
    TierDown = 9,
    Kill = 10,
    Count = 11
}

/// <summary>Bicak izinin silueti (AstralTrail _Shape ile ayni sira).</summary>
public enum AstralTrailShape
{
    Brush = 0,
    Line = 1,
    Strings = 2,
    Slab = 3,
    Splinter = 4
}

[Serializable]
public class AstralTrailStyle
{
    public AstralTrailShape shape = AstralTrailShape.Brush;
    [ColorUsage(false, true)] public Color colorA = new Color(0.55f, 0.36f, 0.96f);
    [ColorUsage(false, true)] public Color colorB = new Color(0.13f, 0.83f, 0.93f);
    [ColorUsage(false, true)] public Color hot = new Color(3.2f, 2.8f, 4f);
    [Tooltip("Ikinci rengin kuyruktaki payi (T2'den sonra artar).")]
    [Range(0f, 1f)] public float secondary = 0.5f;
    public float intensity = 1.6f;
    [Tooltip("Kuyrugun omru (sn).")]
    public float life = 0.2f;
    [Tooltip("Seridin basladigi yer: 0 bicak tabani, 1 ucu.")]
    [Range(0f, 0.95f)] public float innerCut = 0.15f;
    [Tooltip("Ucun bicak boyunun disina tasmasi (bicak boyu orani).")]
    [Range(0f, 0.3f)] public float tipExtend = 0.03f;
    [Tooltip("En yuksek hizda seridin uctan disari tasmasi (bicak boyu orani): genis firca.")]
    [Range(0f, 1f)] public float speedWidth = 0.4f;
    [Range(0f, 1f)] public float breakup = 0.6f;
    public float brushLength = 0.32f;
    [Range(0f, 1f)] public float opacity = 0.35f;
    [Tooltip("Izin belirmeye basladigi ve tam gorundugu uc hizi (m/sn).")]
    public Vector2 speedRange = new Vector2(4f, 10f);
}

[Serializable]
public class AstralArcStyle
{
    public bool enabled = true;
    [ColorUsage(false, true)] public Color colorA = new Color(0.55f, 0.36f, 0.96f);
    [ColorUsage(false, true)] public Color colorB = new Color(1.6f, 1.3f, 2.2f);
    public float intensity = 0.9f;
    [Tooltip("Ic yaricap / dis yaricap. Dis yaricap her zaman mekanik erisimdir.")]
    [Range(0.2f, 0.98f)] public float innerRatio = 0.62f;
    [Range(0f, 2f)] public float brush = 1f;
    public float life = 0.26f;
    [Tooltip("Yayin zeminden yuksekligi (m).")]
    public float height = 0.06f;
}

[Serializable]
public class AstralEventStyle
{
    public bool enabled = true;
    [ColorUsage(false, true)] public Color colorA = new Color(1.4f, 0.9f, 2.4f);
    [ColorUsage(false, true)] public Color colorB = new Color(0.2f, 1.2f, 1.4f);
    [Tooltip("Ana bicimin yaricapi (m).")]
    public float size = 0.8f;
    public float life = 0.25f;
    [Header("Kiymik")]
    public int shards = 10;
    public float shardSpeed = 7f;
    public float shardSize = 0.22f;
    [Tooltip("Kiymik konisi (derece; 360 her yon).")]
    public float shardSpread = 70f;
    public bool goldSparks;
    [Header("Ek")]
    [Tooltip("Yildiz parlamasinin boyu (m; 0 yok).")]
    public float flare = 0.9f;
    [Tooltip("Anlik nokta isik siddeti (0 yok).")]
    public float light = 3f;
    public float lightRange = 5f;
    public AstralGlitchScale glitch = AstralGlitchScale.None;
    [Range(0f, 1f)] public float glitchStrength = 0.6f;
    public bool invertOneFrame;
    [Tooltip("Yerden yayilan dalga siddeti (0 yok).")]
    public float wave;
}

/// <summary>
/// Bir silahin ya da silah turunun efekt kimligi. Tools/AssetStudio/specs/vfx/*.json tarifinden uretilir
/// (Editor/AssetStudio/VfxFactory); elle duzenlenmez, tarif degisir.
/// </summary>
[CreateAssetMenu(fileName = "AstralVfxProfile", menuName = "TempoBlade/Astral/VFX Profili")]
public class AstralVfxProfileSO : ScriptableObject
{
    public string profileId;
    [Tooltip("Asset Studio silah kimligi (sword_fay_hatti). Doluysa silaha ozeldir.")]
    public string weaponId;
    [Tooltip("weaponId bossa tur profili; Unknown ve bossa varsayilan.")]
    public WeaponType weaponType = WeaponType.Unknown;
    [TextArea] public string intent;

    public AstralTrailStyle trail = new AstralTrailStyle();
    public AstralArcStyle arc = new AstralArcStyle();
    public AstralEventStyle[] events = new AstralEventStyle[(int)AstralVfxEvent.Count];

    public AstralEventStyle Get(AstralVfxEvent e)
    {
        int i = (int)e;
        return events != null && i >= 0 && i < events.Length ? events[i] : null;
    }
}
