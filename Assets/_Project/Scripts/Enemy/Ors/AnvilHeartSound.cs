using UnityEngine;

/// <summary>
/// Ors kalbinin sesi (ors-muhur 6.2, kullanici karari 2026-12-05: ritim sesle de verilir). Kalp, oyuncunun Ors'e indirdigi
/// isabetlerin ritmini calarken her atista bir ses: alcak bir gumleme ve ustunde ince bir ors cinlamasi. Ses kodla uretilir
/// (dis dosya yok), AudioManager.PlayClip ile ses siniri ve ayarlardan gecer.
///  - Isinma: her biriken isabet atisi bir yariton yukseltir; dolu sayac kulaga sicak ve tiz gelir (isik sayilmadan duyulur).
///  - Kizil: faz 2'de fazlalik darbe bekliyorsa dongu, son atistan sonra uyumsuz, boguk bir vurusla kapanir. Zincirin
///    sonundaki parrylenemez darbe once kulakta yer eder.
/// </summary>
public static class AnvilHeartSound
{
    public enum Kind { Beat, Crimson }

    private const int Rate = 44100;
    private static AudioClip beat, crimson;
    private static int beatPlays, crimsonPlays;

    /// <summary>Test: bu oturumda calinan atis sayisi.</summary>
    public static int Plays(Kind k) => k == Kind.Beat ? beatPlays : crimsonPlays;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { beatPlays = 0; crimsonPlays = 0; }

    /// <summary>Sayac kadar isinmis atis (count 1..7: her biri bir yariton).</summary>
    public static void PlayBeat(int count, float volume = 0.4f)
    {
        beatPlays++;
        AudioManager.PlayClip(Clip(Kind.Beat), AudioGroup.Enemy, volume, Mathf.Pow(2f, Mathf.Clamp(count - 1, 0, 7) / 12f), 45);
    }

    public static void PlayCrimson(float volume = 0.45f)
    {
        crimsonPlays++;
        AudioManager.PlayClip(Clip(Kind.Crimson), AudioGroup.Enemy, volume, 1f, 46);
    }

    public static AudioClip Clip(Kind k)
    {
        if (k == Kind.Beat && beat != null) return beat;
        if (k == Kind.Crimson && crimson != null) return crimson;
        float[] d = k == Kind.Beat ? Make(68f, 523f, 1f, 0.32f) : Make(49f, 740f, 1.06f, 0.42f);
        Finish(d);
        AudioClip c = AudioClip.Create("OrsKalbi_" + k, d.Length, 1, Rate, false);
        c.SetData(d, 0);
        if (k == Kind.Beat) beat = c; else crimson = c;
        return c;
    }

    /// <summary>Test: klibin tepe genligi (sessiz uretim yakalanir).</summary>
    public static float Peak(Kind k)
    {
        AudioClip c = Clip(k);
        var d = new float[c.samples];
        c.GetData(d, 0);
        float m = 0f;
        foreach (float v in d) m = Mathf.Max(m, Mathf.Abs(v));
        return m;
    }

    // Gumleme (perdesi duserek sonen sinus) + ors cinlamasi (uyumsuz kismilar: 1, 2,76, 5,4). detune > 1 kizilda
    // kismilari birbirinden kaydirir: ses "catlak" gelir.
    private static float[] Make(float thumpHz, float ringHz, float detune, float seconds)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        double ph = 0;
        for (int i = 0; i < n; i++)
        {
            float time = (float)i / Rate;
            ph += 2 * Mathf.PI * thumpHz * (1f - Mathf.Min(0.45f, time * 1.6f)) / Rate;
            float thump = (float)System.Math.Sin(ph) * Mathf.Exp(-time * 11f);
            float ring = (Mathf.Sin(2 * Mathf.PI * ringHz * time)
                          + 0.5f * Mathf.Sin(2 * Mathf.PI * ringHz * 2.76f * detune * time)
                          + 0.25f * Mathf.Sin(2 * Mathf.PI * ringHz * 5.4f * detune * detune * time)) * Mathf.Exp(-time * 18f);
            d[i] = thump + 0.22f * ring;
        }
        return d;
    }

    private static void Finish(float[] d)
    {
        float m = 0f;
        foreach (float v in d) m = Mathf.Max(m, Mathf.Abs(v));
        if (m > 0.0001f) for (int i = 0; i < d.Length; i++) d[i] *= 0.9f / m;
        int fade = Mathf.Min(d.Length / 2, Rate * 3 / 1000);
        for (int i = 0; i < fade; i++)
        {
            float g = (float)i / fade;
            d[i] *= g;
            d[d.Length - 1 - i] *= g;
        }
    }
}
