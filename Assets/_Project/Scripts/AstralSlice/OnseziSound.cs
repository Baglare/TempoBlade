using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Onsezi yankisi (asama 6, prototip 7): sesler kodla uretilir (dis dosya ya da servis yok), ana ses ayarina
/// (AudioListener.volume) uyar, 2B calinir.
///  - Yanki: hayalet belirdiginde gelecek saldirinin sesi once, tersine akan bir dalga gibi gelir (yakin dovus: ters
///    savurus, menzilli: yukselen ince ses, alan: yukselen bogukluk).
///  - Cakisma: gercek darbe hayaletin ustune indiginde cam gibi kisa bir tik.
///  - Okuma sesleri: her okuma yolunun kendi kisa cani (arkaya Dash, kesme, savunma, saptirma, gedik, merkez, muhur).
/// </summary>
public static class OnseziSound
{
    public enum Kind { EchoMelee, EchoShot, EchoArea, Converge, Dash, Strike, Guard, Reverse, Cut, Center, Seal }

    private const int Rate = 44100;
    private static readonly Dictionary<Kind, AudioClip> clips = new Dictionary<Kind, AudioClip>();
    private static readonly Dictionary<Kind, int> plays = new Dictionary<Kind, int>();
    private static AudioSource source;

    /// <summary>Test: bu oturumda calinan ses sayisi.</summary>
    public static int Plays(Kind k) => plays.TryGetValue(k, out int n) ? n : 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        plays.Clear();
        source = null; // klipler oturumlar arasi kalir (ayni veri)
    }

    public static void Play(Kind k, float volume = 0.45f)
    {
        plays[k] = Plays(k) + 1;
        AudioClip clip = Clip(k);
        if (clip == null) return;
        if (source == null)
        {
            var go = new GameObject("OnseziSound");
            Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }
        source.PlayOneShot(clip, volume);
    }

    /// <summary>Test: klibin tepe genligi (sessiz uretim yakalanir).</summary>
    public static float Peak(Kind k)
    {
        AudioClip c = Clip(k);
        if (c == null) return 0f;
        var d = new float[c.samples];
        c.GetData(d, 0);
        float m = 0f;
        foreach (float v in d) m = Mathf.Max(m, Mathf.Abs(v));
        return m;
    }

    public static AudioClip Clip(Kind k)
    {
        if (clips.TryGetValue(k, out AudioClip c) && c != null) return c;
        float[] d = Make(k);
        Finish(d);
        c = AudioClip.Create("Onsezi_" + k, d.Length, 1, Rate, false);
        c.SetData(d, 0);
        clips[k] = c;
        return c;
    }

    private static float[] Make(Kind k)
    {
        var rng = new System.Random(7 + (int)k);
        switch (k)
        {
            case Kind.EchoMelee: return ReverseWhoosh(0.42f, rng);
            case Kind.EchoShot: return Sweep(0.36f, 520f, 1500f, rising: true);
            case Kind.EchoArea: return Swell(0.55f, rng);
            case Kind.Converge: return Glass(0.24f, rng);
            case Kind.Dash: return Bells(new[] { 880f, 1318.5f }, 0.16f, 0.45f);
            case Kind.Strike: return Bells(new[] { 1318.5f }, 0f, 0.32f, sharp: true);
            case Kind.Guard: return Bells(new[] { 440f, 659.3f }, 0.02f, 0.5f);
            case Kind.Reverse: return Reverse(Bells(new[] { 987.8f }, 0f, 0.42f));
            case Kind.Cut: return Cut(0.3f, rng);
            case Kind.Center: return Mix(Thump(0.5f, 62f), Bells(new[] { 1046.5f }, 0f, 0.5f), 0.7f);
            case Kind.Seal: return Bells(new[] { 784f, 1174.7f }, 0.18f, 0.6f);
        }
        return new float[1];
    }

    // Ters savurus: alcak geciren gurultu, frekans ve genlik yukselir, sonda kesilir.
    private static float[] ReverseWhoosh(float seconds, System.Random rng)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float cut = Mathf.Lerp(0.02f, 0.35f, t * t);
            lp += cut * ((float)rng.NextDouble() * 2f - 1f - lp);
            d[i] = lp * t * t * t * 2.5f;
        }
        return d;
    }

    private static float[] Sweep(float seconds, float f0, float f1, bool rising)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        double ph = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float f = Mathf.Lerp(f0, f1, t * t);
            ph += 2 * Mathf.PI * f / Rate;
            float env = rising ? t * t : (1f - t);
            d[i] = (float)System.Math.Sin(ph) * env * (0.8f + 0.2f * Mathf.Sin(t * 60f));
        }
        return d;
    }

    private static float[] Swell(float seconds, System.Random rng)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        double ph = 0;
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            ph += 2 * Mathf.PI * Mathf.Lerp(48f, 82f, t) / Rate;
            lp += 0.03f * ((float)rng.NextDouble() * 2f - 1f - lp);
            d[i] = ((float)System.Math.Sin(ph) * 0.8f + lp * 1.5f) * t * t;
        }
        return d;
    }

    private static float[] Glass(float seconds, System.Random rng)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float time = (float)i / Rate;
            float e = Mathf.Exp(-time * 26f);
            d[i] = (Mathf.Sin(2 * Mathf.PI * 1760f * time) + 0.6f * Mathf.Sin(2 * Mathf.PI * 2637f * time)) * e
                   + ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-time * 160f) * 0.5f;
        }
        return d;
    }

    // Can: temel + 2,76 kat kismi; notalar arka arkaya (gap sn).
    private static float[] Bells(float[] notes, float gap, float seconds, bool sharp = false)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        for (int k = 0; k < notes.Length; k++)
        {
            int start = (int)(gap * k * Rate);
            for (int i = start; i < n; i++)
            {
                float time = (float)(i - start) / Rate;
                float e = Mathf.Exp(-time * (sharp ? 14f : 8f));
                d[i] += (Mathf.Sin(2 * Mathf.PI * notes[k] * time) + 0.35f * Mathf.Sin(2 * Mathf.PI * notes[k] * 2.76f * time) * Mathf.Exp(-time * 20f)) * e;
            }
        }
        return d;
    }

    private static float[] Cut(float seconds, System.Random rng)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        float hp = 0f, prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float time = (float)i / Rate;
            float x = (float)rng.NextDouble() * 2f - 1f;
            hp = 0.85f * (hp + x - prev);
            prev = x;
            d[i] = hp * Mathf.Exp(-time * 40f) * 0.8f + Mathf.Sin(2 * Mathf.PI * 2093f * time) * Mathf.Exp(-time * 12f) * 0.6f;
        }
        return d;
    }

    private static float[] Thump(float seconds, float f)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float time = (float)i / Rate;
            d[i] = Mathf.Sin(2 * Mathf.PI * f * time * (1f - time * 0.4f)) * Mathf.Exp(-time * 7f);
        }
        return d;
    }

    private static float[] Mix(float[] a, float[] b, float bGain)
    {
        var d = new float[Mathf.Max(a.Length, b.Length)];
        for (int i = 0; i < d.Length; i++) d[i] = (i < a.Length ? a[i] : 0f) + (i < b.Length ? b[i] * bGain : 0f);
        return d;
    }

    private static float[] Reverse(float[] d)
    {
        System.Array.Reverse(d);
        return d;
    }

    // Tepe normalizasyonu (0,9) ve 3 ms giris/cikis.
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
