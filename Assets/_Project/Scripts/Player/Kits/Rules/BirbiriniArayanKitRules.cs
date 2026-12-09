using System;

/// <summary>Birbirini Arayan'in saydigi basarili eylem turleri.</summary>
public enum DuetFamily
{
    None = 0,
    Hit = 1,
    Parry = 2,
    Dash = 3,
    Clash = 4,
    /// <summary>Tamamlanan Olcu kalibi: yalniz Kesintisiz (Cadence) Yemininde ayri tur sayilir.</summary>
    Pattern = 5,
}

/// <summary>
/// Birbirini Arayan kitinin saf kurallari (K20; Unity'siz, harness dener).
///
/// Uyum: basarili eylemin turu bir oncekinden farkliysa (aralari en cok gap sn) Uyum basamagi artar (en cok maxSteps).
/// Ayni turun tekrari ne artirir ne bozar (yalniz sureyi tazeler). Iska, savunma hatasi ve hasar Uyumu sifirlar.
/// Baska bir turden sonra gelen ilk isabet "gecis isabeti"dir ve basamak basina ek hasar alir.
///
/// Sonsuz Duet (Aclik): Uyum mythicSteps basamaktayken acik; Uyum dusunce yalniz bu guc kapanir.
/// </summary>
public sealed class BirbiriniArayanKitRules
{
    public float gap = 2.5f;
    public int maxSteps = 4;
    public int mythicSteps = 4;
    public bool mythicLayer;

    public int Steps { get; private set; }
    public DuetFamily LastFamily { get; private set; } = DuetFamily.None;
    public float LastTime { get; private set; } = float.NegativeInfinity;

    public bool MythicActive => mythicLayer && Steps >= Math.Max(1, Math.Min(mythicSteps, maxSteps));

    /// <summary>
    /// Basarili eylem. stepGain: tur degisiminde eklenecek basamak (Yemin 2 verebilir). Tur degistiyse (gecis) true.
    /// </summary>
    public bool Push(DuetFamily family, float now, int stepGain = 1)
    {
        if (family == DuetFamily.None) return false;
        if (now - LastTime > gap)
        {
            Steps = 0;
            LastFamily = DuetFamily.None;
        }
        bool switched = LastFamily != DuetFamily.None && family != LastFamily;
        if (switched) Steps = Math.Min(Math.Max(1, maxSteps), Steps + Math.Max(1, stepGain));
        LastFamily = family;
        LastTime = now;
        return switched;
    }

    /// <summary>Iska, savunma hatasi ya da hasar: Uyum sifirlanir.</summary>
    public void Break()
    {
        Steps = 0;
        LastFamily = DuetFamily.None;
    }

    /// <summary>Zaman ilerletir; Uyum sure asiminda dustuyse true.</summary>
    public bool Tick(float now)
    {
        if (LastFamily == DuetFamily.None || now - LastTime <= gap) return false;
        bool had = Steps > 0;
        Steps = 0;
        LastFamily = DuetFamily.None;
        return had;
    }

    public void Reset()
    {
        Steps = 0;
        LastFamily = DuetFamily.None;
        LastTime = float.NegativeInfinity;
    }

    /// <summary>Gecis isabetinin ek hasar payi (basamak basina oran, en cok maxSteps basamak).</summary>
    public float TransitionShare(float perStep) => Math.Max(0f, perStep) * Math.Min(Steps, Math.Max(1, maxSteps));
}
