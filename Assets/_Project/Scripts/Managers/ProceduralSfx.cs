using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kodla sentezlenen ses efektleri (harici ses dosyasi yok). Klipler tembel uretilir ve (olay, varyasyon) basina onbellege alinir.
/// Katalogda gercek klip atanmissa AudioManager bunu hic kullanmaz; yalniz klipsiz olaylar icin yedek.
/// Her klip deterministik System.Random ile uretilir, calistirmalar arasi ayni sesi verir.
/// </summary>
public static class ProceduralSfx
{
    private const int SampleRate = 44100;
    private const int VariationCount = 4;
    private const float PeakLevel = 0.8f;
    private const float TwoPi = Mathf.PI * 2f;

    private struct Entry
    {
        public AudioClip[] clips;
    }

    private static readonly Dictionary<AudioEventId, Entry> Cache = new Dictionary<AudioEventId, Entry>();
    private static readonly Dictionary<int, AudioClip> NoteCache = new Dictionary<int, AudioClip>();

    // ───────────── Genel API ─────────────

    /// <summary>Olay icin sentezlenmis bir klip (rastgele varyasyon), calma ses seviyesi ve pitch araligini verir. Desteklenmeyen olayda false.</summary>
    public static bool TryGet(AudioEventId id, out AudioClip clip, out float volume, out float pitchMin, out float pitchMax)
    {
        clip = null;
        volume = 1f;
        pitchMin = 0.95f;
        pitchMax = 1.05f;

        switch (id)
        {
            case AudioEventId.PlayerAttack: volume = 0.7f; pitchMin = 0.92f; pitchMax = 1.08f; break;
            case AudioEventId.PlayerWhiff: volume = 0.4f; pitchMin = 0.9f; pitchMax = 1.05f; break;
            case AudioEventId.EnemyHurt: volume = 0.8f; pitchMin = 0.92f; pitchMax = 1.1f; break;
            case AudioEventId.EnemyDeath: volume = 0.85f; pitchMin = 0.95f; pitchMax = 1.05f; break;
            case AudioEventId.PlayerDamageTaken: volume = 0.9f; pitchMin = 0.95f; pitchMax = 1.03f; break;
            case AudioEventId.EnemyStun: volume = 0.6f; pitchMin = 0.95f; pitchMax = 1.05f; break;
            case AudioEventId.PlayerCounter: volume = 0.7f; pitchMin = 0.97f; pitchMax = 1.04f; break;
            case AudioEventId.ProjectileLaunch: volume = 0.5f; pitchMin = 0.9f; pitchMax = 1.1f; break;
            // Parry ailesi (1C yer tutuculari; gercek sesler 2C'de katalogdan gelir ve bunlarin yerine gecer).
            case AudioEventId.LayerParryCrack: volume = 0.9f; pitchMin = 0.98f; pitchMax = 1.05f; break;
            case AudioEventId.LayerParryRing: volume = 0.45f; pitchMin = 0.99f; pitchMax = 1.02f; break;
            case AudioEventId.LayerParryThud: volume = 0.8f; pitchMin = 0.92f; pitchMax = 1.04f; break;
            case AudioEventId.LayerDeflectPing: volume = 0.55f; pitchMin = 0.96f; pitchMax = 1.06f; break;
            case AudioEventId.LayerParryFocusedStart: volume = 0.35f; pitchMin = 0.97f; pitchMax = 1.05f; break;
            case AudioEventId.PlayerParryStart: volume = 0.3f; pitchMin = 0.94f; pitchMax = 1.06f; break;
            case AudioEventId.PlayerParryFail: volume = 0.45f; pitchMin = 0.95f; pitchMax = 1.03f; break;
            case AudioEventId.PlayerParryFocused: volume = 0.22f; pitchMin = 0.99f; pitchMax = 1.01f; break;
            case AudioEventId.PlayerDeflect: volume = 0.45f; pitchMin = 0.95f; pitchMax = 1.08f; break;
            case AudioEventId.ProjectileDeflect: volume = 0.3f; pitchMin = 0.92f; pitchMax = 1.08f; break;
            case AudioEventId.Clash: volume = 0.85f; pitchMin = 0.94f; pitchMax = 1.05f; break;
            case AudioEventId.EnemyParry: volume = 0.7f; pitchMin = 0.93f; pitchMax = 1.04f; break;
            case AudioEventId.EnemyPerfectParry: volume = 0.85f; pitchMin = 0.97f; pitchMax = 1.02f; break;
            default: return false;
        }

        if (!Cache.TryGetValue(id, out Entry entry))
        {
            entry = new Entry { clips = new AudioClip[VariationCount] };
            Cache[id] = entry;
        }

        int v = UnityEngine.Random.Range(0, VariationCount);
        clip = entry.clips[v];
        if (clip == null)
        {
            clip = Build(id, v);
            entry.clips[v] = clip;
        }

        return clip != null;
    }

    /// <summary>Hit melodisi notasi: D3 tabanindan yariton ofseti ve tempo kademesi (0..3) icin pluck. Onbellekli.</summary>
    public static AudioClip GetNote(int semitone, int tier)
    {
        tier = Mathf.Clamp(tier, 0, 3);
        int key = semitone * 8 + tier;
        if (NoteCache.TryGetValue(key, out AudioClip clip) && clip != null)
            return clip;

        clip = BuildNote(semitone, tier);
        NoteCache[key] = clip;
        return clip;
    }

    // ───────────── Uretici dagitimi ─────────────

    private static AudioClip Build(AudioEventId id, int v)
    {
        System.Random r = new System.Random((int)id * 1000 + v * 37 + 11);
        float[] d;
        switch (id)
        {
            case AudioEventId.PlayerAttack: d = Whoosh(r, 0.12f + 0.01f * v, 1100f, 3600f, 0.35f, 1f); break;
            case AudioEventId.PlayerWhiff: d = Whoosh(r, 0.2f + 0.015f * v, 400f, 1400f, 1.1f, 0.8f); break;
            case AudioEventId.EnemyHurt: d = Hurt(r, v); break;
            case AudioEventId.EnemyDeath: d = Death(r, v); break;
            case AudioEventId.PlayerDamageTaken: d = DamageTaken(r, v); break;
            case AudioEventId.EnemyStun: d = Stun(r, v); break;
            case AudioEventId.PlayerCounter: d = Counter(r, v); break;
            case AudioEventId.ProjectileLaunch: d = Launch(r, v); break;
            case AudioEventId.LayerParryCrack: d = Crack(r, 1f, 0.07f); break;
            case AudioEventId.LayerParryRing: d = Ring(r, 1870f, 0.5f); break;
            case AudioEventId.LayerParryThud: d = Thud(r, 180f, 0.13f); break;
            case AudioEventId.LayerDeflectPing: d = Ping(r, 1700f, 2600f, 0.22f); break;
            case AudioEventId.LayerParryFocusedStart: d = Whoosh(r, 0.09f, 2000f, 5000f, 0.4f, 1f); break;
            case AudioEventId.PlayerParryStart: d = Whoosh(r, 0.12f + 0.01f * v, 1400f, 3200f, 0.5f, 1f); break;
            case AudioEventId.PlayerParryFail: d = Fail(r); break;
            case AudioEventId.PlayerParryFocused: d = Tink(r, 3136f, 0.08f); break;
            case AudioEventId.PlayerDeflect: d = Whoosh(r, 0.14f, 2500f, 6000f, 0.35f, 1f); break;
            case AudioEventId.ProjectileDeflect: d = Whoosh(r, 0.16f, 3000f, 1200f, 0.6f, 1f); break;
            case AudioEventId.Clash: d = Clang(r, v); break;
            case AudioEventId.EnemyParry: d = Clank(r); break;
            case AudioEventId.EnemyPerfectParry: d = EnemyPerfect(r); break;
            default: return null;
        }

        return MakeClip("Proc_" + id + "_" + v, d);
    }

    private static AudioClip MakeClip(string name, float[] data)
    {
        Finish(data);
        AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // Tepe normalizasyonu + 3 ms giris/cikis (tik sesi olmasin).
    private static void Finish(float[] d)
    {
        float peak = 0f;
        for (int i = 0; i < d.Length; i++)
            peak = Mathf.Max(peak, Mathf.Abs(d[i]));
        float g = peak > 1e-5f ? PeakLevel / peak : 1f;

        int fade = Mathf.Min(d.Length / 2, Mathf.RoundToInt(0.003f * SampleRate));
        for (int i = 0; i < d.Length; i++)
        {
            float s = d[i] * g;
            if (i < fade) s *= (float)i / fade;
            int j = d.Length - 1 - i;
            if (j < fade) s *= (float)j / fade;
            d[i] = s;
        }
    }

    private static float Rnd(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
    private static float Jit(System.Random r, float amount) => 1f + Rnd(r) * amount;
    private static int N(float seconds) => Mathf.Max(1, Mathf.RoundToInt(seconds * SampleRate));

    // ───────────── Sesler ─────────────

    // Bant gecirgen gurultu: merkez frekans yukselip alcalir (Chamberlin durum degiskenli filtre).
    private static float[] Whoosh(System.Random r, float len, float fLo, float fHi, float damping, float gain)
    {
        float[] d = new float[N(len)];
        fLo *= Jit(r, 0.12f);
        fHi *= Jit(r, 0.12f);
        float low = 0f, band = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float p = (float)i / d.Length;
            float bell = Mathf.Sin(p * Mathf.PI);
            float fc = Mathf.Min(5000f, fLo + (fHi - fLo) * bell);
            float f = 2f * Mathf.Sin(Mathf.PI * fc / SampleRate);
            float x = Rnd(r);
            low += f * band;
            float high = x - low - damping * band;
            band += f * high;
            float env = Mathf.Pow(bell, 1.4f);
            d[i] = band * env * gain;
        }
        return d;
    }

    private static float[] Hurt(System.Random r, int v)
    {
        float[] d = new float[N(0.3f)];
        float baseF = 620f * Jit(r, 0.25f);
        float[] ratios = { 1f, 2.76f, 5.4f, 8.9f };
        float phase = 0f;
        float[] pp = new float[4];
        int clickLen = N(0.008f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / SampleRate;
            // Alcak tok: 90 -> 55 Hz
            float fr = 55f + 35f * Mathf.Exp(-t * 45f);
            phase += TwoPi * fr / SampleRate;
            float s = Mathf.Sin(phase) * Mathf.Exp(-t * 14f) * 0.9f;
            // Metalik halka
            for (int k = 0; k < 4; k++)
            {
                pp[k] += TwoPi * baseF * ratios[k] / SampleRate;
                s += Mathf.Sin(pp[k]) * Mathf.Exp(-t * (28f + k * 18f)) * 0.22f / (1f + k * 0.4f);
            }
            // 8 ms tik
            if (i < clickLen)
                s += Rnd(r) * (1f - (float)i / clickLen) * 0.5f;
            d[i] = s;
        }
        return d;
    }

    private static float[] Death(System.Random r, int v)
    {
        int sweepN = N(0.34f);
        int grain = N(0.03f);
        int reps = 3 + (v % 2);
        int gap = N(0.012f);
        float[] d = new float[sweepN + reps * (grain + gap) + N(0.02f)];
        float phase = 0f;
        float f0 = 900f * Jit(r, 0.15f);
        for (int i = 0; i < sweepN; i++)
        {
            float p = (float)i / sweepN;
            float t = (float)i / SampleRate;
            float fr = Mathf.Lerp(f0, 70f, 1f - Mathf.Pow(1f - p, 2.2f));
            phase += TwoPi * fr / SampleRate;
            float sq = Mathf.Sign(Mathf.Sin(phase)) * 0.35f + Mathf.Sin(phase) * 0.5f;
            float env = Mathf.Exp(-t * 7f);
            float noise = Rnd(r) * Mathf.Exp(-t * 18f) * 0.55f;
            d[i] = (sq * env + noise);
        }

        // Dijital bozulma: siradan bit kirpma (sample-hold)
        int hold = 3;
        for (int i = 0; i < sweepN; i += hold)
            for (int k = 1; k < hold && i + k < sweepN; k++)
                d[i + k] = d[i];

        // Kekeleme: erken bir parcayi azalan genlikle tekrarla
        int src = N(0.04f);
        for (int rep = 0; rep < reps; rep++)
        {
            int start = sweepN + rep * (grain + gap);
            float amp = Mathf.Pow(0.62f, rep + 1);
            for (int i = 0; i < grain && start + i < d.Length; i++)
            {
                float w = Mathf.Min(1f, Mathf.Min(i, grain - 1 - i) / 40f);
                d[start + i] += d[src + i] * amp * w;
            }
        }
        return d;
    }

    private static float[] DamageTaken(System.Random r, int v)
    {
        float[] d = new float[N(0.25f)];
        float fb = 55f * Jit(r, 0.15f);
        float detune = 2.5f + v * 0.7f;
        float ph = 0f, pa = 0f, pb = 0f, lp = 0f;
        float a = 1f - Mathf.Exp(-TwoPi * 480f / SampleRate);
        int clickLen = N(0.004f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / SampleRate;
            ph += TwoPi * (40f + 35f * Mathf.Exp(-t * 25f)) / SampleRate;
            float thud = Mathf.Sin(ph) * Mathf.Exp(-t * 11f);

            pa += fb / SampleRate; if (pa >= 1f) pa -= 1f;
            pb += (fb + detune) / SampleRate; if (pb >= 1f) pb -= 1f;
            float saw = (pa * 2f - 1f) + (pb * 2f - 1f);
            lp += a * (saw - lp);
            float buzz = lp * Mathf.Exp(-t * 8f) * 0.6f;

            float s = thud + buzz;
            if (i < clickLen) s += Rnd(r) * 0.3f;
            d[i] = s;
        }
        return d;
    }

    private static float[] Stun(System.Random r, int v)
    {
        float[] d = new float[N(0.3f)];
        float baseF = 520f * Jit(r, 0.12f);
        float wobbleHz = 13f + v * 1.5f;
        float ph = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float p = (float)i / d.Length;
            float t = (float)i / SampleRate;
            float fr = baseF * (1f - 0.45f * p) * (1f + 0.09f * Mathf.Sin(TwoPi * wobbleHz * t));
            ph += TwoPi * fr / SampleRate;
            float s = Mathf.Sin(ph) * 0.8f + Mathf.Sin(ph * 2f) * 0.2f;
            float env = Mathf.Min(1f, p * 20f) * (1f - p) * (1f - p);
            d[i] = s * env;
        }
        return d;
    }

    private static float[] Counter(System.Random r, int v)
    {
        float[] d = new float[N(0.3f)];
        float root = 784f * Mathf.Pow(2f, (v - 1.5f) / 12f); // varyasyon: yariton kaydirma
        float f1 = root, f2 = root * 1.5f;
        float p1 = 0f, p2 = 0f;
        int second = N(0.09f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / SampleRate;
            float s = 0f;
            float glide1 = 1f + 0.04f * Mathf.Min(1f, t / 0.08f);
            p1 += TwoPi * f1 * glide1 / SampleRate;
            s += (Mathf.Sin(p1) + Mathf.Sin(p1 * 2f) * 0.35f + Mathf.Sin(p1 * 3f) * 0.15f) * Mathf.Exp(-t * 14f) * 0.7f;
            if (i >= second)
            {
                float t2 = (float)(i - second) / SampleRate;
                float glide2 = 1f + 0.04f * Mathf.Min(1f, t2 / 0.08f);
                p2 += TwoPi * f2 * glide2 / SampleRate;
                s += (Mathf.Sin(p2) + Mathf.Sin(p2 * 2f) * 0.35f + Mathf.Sin(p2 * 3f) * 0.15f) * Mathf.Exp(-t2 * 11f);
            }
            d[i] = s;
        }
        return d;
    }

    private static float[] Launch(System.Random r, int v)
    {
        float[] d = new float[N(0.18f)];
        float f0 = 240f * Jit(r, 0.15f);
        float ph = 0f, lp = 0f;
        float a = 1f - Mathf.Exp(-TwoPi * 1400f / SampleRate);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / SampleRate;
            float fr = f0 * (0.65f + 0.6f * Mathf.Exp(-t * 28f));
            ph += TwoPi * fr / SampleRate;
            float s = Mathf.Sin(ph) + Mathf.Sin(ph * 2f) * 0.3f;
            s *= Mathf.Exp(-t * 20f);
            s += Rnd(r) * Mathf.Exp(-t * 90f) * 0.25f;
            lp += a * (s - lp);
            d[i] = lp;
        }
        return d;
    }

    // ───────────── Parry ailesi ─────────────

    /// <summary>Tiz, kuru "cat": cok kisa yuksek gecirgen gurultu + uyumsuz metalik kismi sesler, hizli sonum.</summary>
    private static float[] Crack(System.Random r, float pitch, float len)
    {
        float[] d = new float[N(len)];
        float[] f = { 2950f, 4630f, 6870f, 8800f };
        float[] a = { 1f, 0.8f, 0.6f, 0.4f };
        float[] ph = new float[4];
        for (int k = 0; k < 4; k++) f[k] *= pitch * Jit(r, 0.04f);
        float prev = 0f;
        int click = N(0.0015f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / SampleRate;
            float n = Rnd(r);
            float hp = n - prev; // birinci dereceden yuksek gecirgen
            prev = n;
            float s = hp * Mathf.Exp(-t * 90f) * 0.7f;
            for (int k = 0; k < 4; k++)
            {
                ph[k] += TwoPi * f[k] / SampleRate;
                s += Mathf.Sin(ph[k]) * a[k] * Mathf.Exp(-t * (55f + k * 15f)) * 0.5f;
            }
            if (i < click) s += Rnd(r) * (1f - (float)i / click);
            d[i] = s;
        }
        return d;
    }

    /// <summary>Parlak cinlama: hafif vuruklu (iki yakin frekans) kismi sesler, yavas sonum.</summary>
    private static float[] Ring(System.Random r, float baseF, float len)
    {
        float[] d = new float[N(len)];
        baseF *= Jit(r, 0.03f);
        float[] f = { baseF, baseF * 1.0037f, baseF * 1.503f, baseF * 2.374f, baseF * 3.374f };
        float[] a = { 0.6f, 0.5f, 0.45f, 0.3f, 0.18f };
        float[] dec = { 6f, 6.5f, 8f, 11f, 15f };
        float[] ph = new float[f.Length];
        int attack = N(0.002f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / SampleRate;
            float s = 0f;
            for (int k = 0; k < f.Length; k++)
            {
                ph[k] += TwoPi * f[k] / SampleRate;
                s += Mathf.Sin(ph[k]) * a[k] * Mathf.Exp(-t * dec[k]);
            }
            if (i < attack) s *= (float)i / attack;
            d[i] = s;
        }
        return d;
    }

    /// <summary>Bogucuk "tok": alcalan sinus govde + alcak gecirgen gurultu + kisa orta tik.</summary>
    private static float[] Thud(System.Random r, float baseF, float len)
    {
        float[] d = new float[N(len)];
        baseF *= Jit(r, 0.08f);
        float ph = 0f, ph2 = 0f, lp = 0f;
        float a = 1f - Mathf.Exp(-TwoPi * 900f / SampleRate);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / SampleRate;
            ph += TwoPi * (baseF * (0.66f + 0.34f * Mathf.Exp(-t * 40f))) / SampleRate;
            ph2 += TwoPi * 420f / SampleRate;
            lp += a * (Rnd(r) - lp);
            d[i] = Mathf.Sin(ph) * Mathf.Exp(-t * 30f) + lp * Mathf.Exp(-t * 45f) * 1.4f + Mathf.Sin(ph2) * Mathf.Exp(-t * 40f) * 0.35f;
        }
        return d;
    }

    /// <summary>Saptirma "ping": yukari kayan sinus (+ikinci harmonik), kisa tik.</summary>
    private static float[] Ping(System.Random r, float f0, float f1, float len)
    {
        float[] d = new float[N(len)];
        f0 *= Jit(r, 0.05f);
        f1 *= Jit(r, 0.05f);
        float ph = 0f;
        int attack = N(0.002f), click = N(0.002f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / SampleRate;
            float fr = f1 + (f0 - f1) * Mathf.Exp(-t * 30f);
            ph += TwoPi * fr / SampleRate;
            float s = (Mathf.Sin(ph) + Mathf.Sin(ph * 2f) * 0.3f) * Mathf.Exp(-t * 16f);
            if (i < attack) s *= (float)i / attack;
            if (i < click) s += Rnd(r) * 0.4f;
            d[i] = s;
        }
        return d;
    }

    /// <summary>Odak "tink": cok kisa, yumusak, yuksek iki sinus.</summary>
    private static float[] Tink(System.Random r, float f, float len)
    {
        float[] d = new float[N(len)];
        float p1 = 0f, p2 = 0f;
        int attack = N(0.003f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / SampleRate;
            p1 += TwoPi * f / SampleRate;
            p2 += TwoPi * f * 1.5f / SampleRate;
            float s = (Mathf.Sin(p1) + Mathf.Sin(p2) * 0.25f) * Mathf.Exp(-t * 45f);
            if (i < attack) s *= (float)i / attack;
            d[i] = s;
        }
        return d;
    }

    /// <summary>Bosa Parry: asagi inen hava + yumusak alcalan ton ("fff-up").</summary>
    private static float[] Fail(System.Random r)
    {
        float[] air = Whoosh(r, 0.18f, 900f, 300f, 1.2f, 1f);
        float ph = 0f;
        for (int i = 0; i < air.Length; i++)
        {
            float t = (float)i / SampleRate;
            ph += TwoPi * (220f - 80f * Mathf.Min(1f, t / 0.18f)) / SampleRate;
            air[i] += Mathf.Sin(ph) * Mathf.Exp(-t * 18f) * 0.25f;
        }
        return air;
    }

    /// <summary>Kilic kilica: agir, uyumsuz metal + gurultu darbesi + alcak govde.</summary>
    private static float[] Clang(System.Random r, int v)
    {
        float[] d = new float[N(0.35f)];
        float baseF = 520f * Jit(r, 0.06f);
        float[] ratio = { 1f, 2.27f, 3.33f, 5.1f };
        float[] dec = { 9f, 12f, 16f, 20f };
        float[] ph = new float[4];
        float lp = 0f, body = 0f;
        float a = 1f - Mathf.Exp(-TwoPi * 2500f / SampleRate);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / SampleRate;
            float s = 0f;
            for (int k = 0; k < 4; k++)
            {
                ph[k] += TwoPi * baseF * ratio[k] / SampleRate;
                s += Mathf.Sin(ph[k]) * Mathf.Exp(-t * dec[k]) * (0.5f / (1f + k * 0.3f));
            }
            lp += a * (Rnd(r) - lp);
            s += lp * Mathf.Exp(-t * 40f) * 1.2f;
            body += TwoPi * 110f / SampleRate;
            s += Mathf.Sin(body) * Mathf.Exp(-t * 22f) * 0.6f;
            d[i] = s;
        }
        return d;
    }

    /// <summary>Dusmanin Parry'si: kisa, donuk metal "klank".</summary>
    private static float[] Clank(System.Random r)
    {
        float[] d = new float[N(0.2f)];
        float[] f = { 700f, 1530f, 2410f };
        float[] ph = new float[3];
        for (int k = 0; k < 3; k++) f[k] *= Jit(r, 0.05f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / SampleRate;
            float s = 0f;
            for (int k = 0; k < 3; k++)
            {
                ph[k] += TwoPi * f[k] / SampleRate;
                s += Mathf.Sin(ph[k]) * Mathf.Exp(-t * (25f + k * 8f)) * 0.5f;
            }
            d[i] = s;
        }
        return d;
    }

    /// <summary>Dusmanin Kusursuz Parry'si: oyuncunun catinin alcak hali + asagi dusen ton (ceza hissi).</summary>
    private static float[] EnemyPerfect(System.Random r)
    {
        float[] crack = Crack(r, 0.65f, 0.35f);
        float ph = 0f;
        for (int i = 0; i < crack.Length; i++)
        {
            float t = (float)i / SampleRate;
            ph += TwoPi * (300f + 600f * Mathf.Exp(-t * 9f)) / SampleRate;
            crack[i] += Mathf.Sin(ph) * Mathf.Exp(-t * 8f) * 0.45f;
        }
        return crack;
    }

    // ───────────── Hit melodisi notasi ─────────────

    private static AudioClip BuildNote(int semitone, int tier)
    {
        float freq = 146.83f * Mathf.Pow(2f, semitone / 12f);
        System.Random r = new System.Random(semitone * 31 + tier * 7 + 5);
        float len = tier == 3 ? 0.4f : 0.35f;
        float[] d = new float[N(len)];
        float decay = tier >= 2 ? 10f : 8f;
        float attack = tier >= 2 ? 0.0015f : 0.004f;
        float p1 = 0f, p2 = 0f, p3 = 0f, p4 = 0f;
        int clickLen = N(0.002f);

        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / SampleRate;
            p1 += TwoPi * freq / SampleRate;
            // Temel: ucgen + sinus karisimi
            float tri = (2f / Mathf.PI) * Mathf.Asin(Mathf.Sin(p1));
            float s = Mathf.Sin(p1) * 0.6f + tri * 0.4f;

            if (tier >= 1)
            {
                p2 += TwoPi * freq * 2f / SampleRate;
                s += Mathf.Sin(p2) * (tier == 1 ? 0.22f : 0.3f);
            }
            if (tier >= 2)
            {
                p3 += TwoPi * freq * 1.5f * 1.006f / SampleRate; // hafif akortsuz besli
                s += Mathf.Sin(p3) * 0.25f;
                if (i < clickLen) s += Rnd(r) * 0.5f; // daha sert atak
            }
            if (tier >= 3)
            {
                p4 += TwoPi * freq * 4f / SampleRate;
                s += Mathf.Sin(p4) * 0.18f;
            }

            float env = Mathf.Min(1f, t / attack) * Mathf.Exp(-t * decay);
            s *= env;

            if (tier >= 3)
            {
                // Hafif bozulma: tanh benzeri yumusak kirpma
                s = (float)Math.Tanh(s * 2.2f) * 0.8f;
            }
            d[i] = s;
        }

        if (tier >= 3)
        {
            // Hafif bit kirpma + ornek tutma
            const float levels = 24f;
            for (int i = 0; i < d.Length; i++)
            {
                if ((i & 1) == 1) d[i] = d[i - 1];
                d[i] = Mathf.Round(d[i] * levels) / levels;
            }
        }

        return MakeClip("Proc_Note_" + semitone + "_T" + tier, d);
    }
}
