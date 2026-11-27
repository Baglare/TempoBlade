using System;
using UnityEngine;

// Savas Okuyucu (oyuncu savas bicimi analizi) veri turleri. Tasarim: Docs/design/savas-okuyucu.md

/// <summary>Kaba eylem alfabesi (aliskanlik modeli ve eylem dagilimi icin).</summary>
public enum StyleAction
{
    Attack = 0,
    Parry = 1,
    Dash = 2,
    Clash = 3,
    BloodAccept = 4,
    Finisher = 5,
    Idle = 6
}

/// <summary>Bir dusman uyarisina (tehdit) oyuncunun ilk cevabi.</summary>
public enum ThreatResponse
{
    None = 0,         // tepki yok, hasar da yok (dusman iskaladi / menzil disi)
    Parry = 1,        // parry basladi, blok olmadi
    PerfectParry = 2, // mukemmel parry
    Blocked = 3,      // normal parry ile bloklandi
    Dash = 4,
    Attack = 5,       // uzerine vurdu (takas ya da erken carpisma denemesi)
    Clash = 6,
    BloodAccept = 7,
    Hit = 8           // tepkisiz hasar aldi
}

/// <summary>Dash yonu, tehdide gore.</summary>
public enum DodgeDirection
{
    Away = 0,
    Toward = 1,
    Left = 2,
    Right = 3
}

/// <summary>Ussel hareketli ortalama + varyans (yeni davranis daha agir basar).</summary>
[Serializable]
public struct EmaStat
{
    public float mean;
    public float variance;
    public float samples;

    public float StdDev => Mathf.Sqrt(Mathf.Max(0f, variance));

    public void Add(float value, float alpha)
    {
        if (samples <= 0f)
        {
            mean = value;
            variance = 0f;
        }
        else
        {
            float delta = value - mean;
            mean += alpha * delta;
            variance = (1f - alpha) * (variance + alpha * delta * delta);
        }
        samples += 1f;
    }

    public static EmaStat Blend(EmaStat a, EmaStat b, float wB)
    {
        if (a.samples <= 0f) return b;
        if (b.samples <= 0f) return a;
        return new EmaStat
        {
            mean = Mathf.Lerp(a.mean, b.mean, wB),
            variance = Mathf.Lerp(a.variance, b.variance, wB),
            samples = a.samples + b.samples
        };
    }
}

/// <summary>Zamanla unutan histogram: her eklemede eski kutular soner, yeni kutu buyur. Paylar toplami ~1.</summary>
[Serializable]
public class DecayHistogram
{
    public float[] bins;
    public float samples;

    public DecayHistogram() { }
    public DecayHistogram(int size) { bins = new float[size]; }

    public void Add(int index, float alpha)
    {
        if (bins == null || index < 0 || index >= bins.Length)
            return;
        if (samples <= 0f)
        {
            bins[index] = 1f;
        }
        else
        {
            for (int i = 0; i < bins.Length; i++)
                bins[i] *= 1f - alpha;
            bins[index] += alpha;
        }
        samples += 1f;
    }

    public float Share(int index)
    {
        if (bins == null || index < 0 || index >= bins.Length)
            return 0f;
        float total = 0f;
        foreach (float b in bins) total += b;
        return total > 0f ? bins[index] / total : 0f;
    }

    public int ArgMax()
    {
        int best = 0;
        for (int i = 1; bins != null && i < bins.Length; i++)
            if (bins[i] > bins[best]) best = i;
        return best;
    }

    /// <summary>Normalize Shannon entropisi (0 = hep ayni, 1 = tamamen dagnik).</summary>
    public float NormalizedEntropy()
    {
        if (bins == null || bins.Length < 2) return 0f;
        float total = 0f;
        foreach (float b in bins) total += b;
        if (total <= 0f) return 1f;
        float h = 0f;
        foreach (float b in bins)
        {
            float p = b / total;
            if (p > 0f) h -= p * Mathf.Log(p);
        }
        return h / Mathf.Log(bins.Length);
    }

    public static DecayHistogram Blend(DecayHistogram a, DecayHistogram b, float wB)
    {
        int n = Mathf.Max(a?.bins?.Length ?? 0, b?.bins?.Length ?? 0);
        var result = new DecayHistogram(n) { samples = (a?.samples ?? 0f) + (b?.samples ?? 0f) };
        for (int i = 0; i < n; i++)
            result.bins[i] = Mathf.Lerp(a != null ? a.Share(i) : 0f, b != null ? b.Share(i) : 0f,
                a == null || a.samples <= 0f ? 1f : b == null || b.samples <= 0f ? 0f : wB);
        return result;
    }
}

/// <summary>
/// Oyuncu savas profili. Ayni yapi iki hizda tutulur: run ici (hizli ogrenir) ve kalici (kayitta, yavas ogrenir).
/// Tum alanlar JsonUtility ile kaydedilebilir.
/// </summary>
[Serializable]
public class PlayerStyleProfile
{
    public const int ActionCount = 7;
    public const int ResponseCount = 9;
    public const int DistanceBins = 5; // 0-1.5, 1.5-3, 3-5, 5-8, 8+

    public static readonly float[] DistanceEdges = { 1.5f, 3f, 5f, 8f };

    [Header("Eylem ve tepki")]
    public DecayHistogram actions = new DecayHistogram(ActionCount);
    public DecayHistogram threatResponses = new DecayHistogram(ResponseCount);
    public DecayHistogram heavyThreatResponses = new DecayHistogram(ResponseCount);
    public DecayHistogram dodgeDirections = new DecayHistogram(4);

    [Header("Zamanlama (sn)")]
    [Tooltip("Uyari basindan ilk tepkiye kadar gecen sure.")]
    public EmaStat reactionLatency;
    [Tooltip("Parry'nin darbe anina gore zamani (eksi = erken).")]
    public EmaStat parryTiming;
    [Tooltip("Dash'in darbe anina gore zamani (eksi = erken).")]
    public EmaStat dashTiming;
    [Tooltip("Ardisik iki vurus arasi sure (ritim).")]
    public EmaStat attackInterval;
    public EmaStat comboLength;

    [Header("Konum")]
    public DecayHistogram distance = new DecayHistogram(DistanceBins);
    [Tooltip("En yakin dusmanin cevresinde donme yonu (+ saat yonu tersi, - saat yonu).")]
    public EmaStat orbit;
    [Tooltip("Hareket halinde gecen zaman payi.")]
    public EmaStat moving;

    [Header("Karar")]
    [Tooltip("Basarili savunmadan hemen sonra saldirma orani.")]
    public EmaStat punishRate;
    [Tooltip("Tehdit basina hasar alma orani.")]
    public EmaStat hitRate;
    [Tooltip("Can %30 altindayken dash payi.")]
    public EmaStat lowHealthDash;
    [Tooltip("T3'te gecen zaman payi.")]
    public EmaStat timeInT3;

    [Header("Aliskanlik modeli")]
    public ActionSequenceModel sequence = new ActionSequenceModel();

    public float threatsSeen;

    public void EnsureValid()
    {
        actions = Fix(actions, ActionCount);
        threatResponses = Fix(threatResponses, ResponseCount);
        heavyThreatResponses = Fix(heavyThreatResponses, ResponseCount);
        dodgeDirections = Fix(dodgeDirections, 4);
        distance = Fix(distance, DistanceBins);
        sequence ??= new ActionSequenceModel();
        sequence.EnsureValid();
    }

    private static DecayHistogram Fix(DecayHistogram h, int size)
    {
        if (h == null || h.bins == null || h.bins.Length != size)
            return new DecayHistogram(size);
        return h;
    }

    public static int DistanceBin(float d)
    {
        for (int i = 0; i < DistanceEdges.Length; i++)
            if (d < DistanceEdges[i]) return i;
        return DistanceEdges.Length;
    }

    /// <summary>Iki profili karistirir. wB = b'nin agirligi.</summary>
    public static PlayerStyleProfile Blend(PlayerStyleProfile a, PlayerStyleProfile b, float wB)
    {
        return new PlayerStyleProfile
        {
            actions = DecayHistogram.Blend(a.actions, b.actions, wB),
            threatResponses = DecayHistogram.Blend(a.threatResponses, b.threatResponses, wB),
            heavyThreatResponses = DecayHistogram.Blend(a.heavyThreatResponses, b.heavyThreatResponses, wB),
            dodgeDirections = DecayHistogram.Blend(a.dodgeDirections, b.dodgeDirections, wB),
            reactionLatency = EmaStat.Blend(a.reactionLatency, b.reactionLatency, wB),
            parryTiming = EmaStat.Blend(a.parryTiming, b.parryTiming, wB),
            dashTiming = EmaStat.Blend(a.dashTiming, b.dashTiming, wB),
            attackInterval = EmaStat.Blend(a.attackInterval, b.attackInterval, wB),
            comboLength = EmaStat.Blend(a.comboLength, b.comboLength, wB),
            distance = DecayHistogram.Blend(a.distance, b.distance, wB),
            orbit = EmaStat.Blend(a.orbit, b.orbit, wB),
            moving = EmaStat.Blend(a.moving, b.moving, wB),
            punishRate = EmaStat.Blend(a.punishRate, b.punishRate, wB),
            hitRate = EmaStat.Blend(a.hitRate, b.hitRate, wB),
            lowHealthDash = EmaStat.Blend(a.lowHealthDash, b.lowHealthDash, wB),
            timeInT3 = EmaStat.Blend(a.timeInT3, b.timeInT3, wB),
            sequence = ActionSequenceModel.Blend(a.sequence, b.sequence, wB),
            threatsSeen = a.threatsSeen + b.threatsSeen
        };
    }
}

/// <summary>
/// Ikinci dereceden Markov modeli: son iki eyleme gore bir sonrakinin olasiligi.
/// Sayaclar zamanla soner (eski aliskanliklar unutulur). Belirsizlik (entropi) oyuncunun ne kadar tahmin edilebilir oldugunu verir.
/// </summary>
[Serializable]
public class ActionSequenceModel
{
    private const int N = PlayerStyleProfile.ActionCount;
    public float[] counts = new float[N * N * N];
    public int last1 = (int)StyleAction.Idle;
    public int last2 = (int)StyleAction.Idle;

    public void EnsureValid()
    {
        if (counts == null || counts.Length != N * N * N)
            counts = new float[N * N * N];
        last1 = Mathf.Clamp(last1, 0, N - 1);
        last2 = Mathf.Clamp(last2, 0, N - 1);
    }

    private int Index(int a, int b, int next) => (a * N + b) * N + next;

    public void Observe(StyleAction action, float decay)
    {
        int next = (int)action;
        int baseIndex = Index(last2, last1, 0);
        for (int i = 0; i < N; i++)
            counts[baseIndex + i] *= 1f - decay;
        counts[baseIndex + next] += 1f;
        last2 = last1;
        last1 = next;
    }

    /// <summary>Son iki eyleme gore sonraki eylem dagilimi (toplam 1; veri yoksa esit).</summary>
    public float[] PredictNext()
    {
        var p = new float[N];
        int baseIndex = Index(last2, last1, 0);
        float total = 0f;
        for (int i = 0; i < N; i++) total += counts[baseIndex + i];
        for (int i = 0; i < N; i++) p[i] = total > 0f ? counts[baseIndex + i] / total : 1f / N;
        return p;
    }

    /// <summary>Tum baglamlar uzerinden agirlikli ortalama tahmin edilebilirlik (0 = rastgele, 1 = tamamen tahmin edilebilir).</summary>
    public float Predictability()
    {
        float weighted = 0f, totalAll = 0f;
        for (int ctx = 0; ctx < N * N; ctx++)
        {
            float total = 0f, h = 0f;
            for (int i = 0; i < N; i++) total += counts[ctx * N + i];
            if (total <= 0f) continue;
            for (int i = 0; i < N; i++)
            {
                float q = counts[ctx * N + i] / total;
                if (q > 0f) h -= q * Mathf.Log(q);
            }
            weighted += total * (1f - h / Mathf.Log(N));
            totalAll += total;
        }
        return totalAll > 0f ? weighted / totalAll : 0f;
    }

    public static ActionSequenceModel Blend(ActionSequenceModel a, ActionSequenceModel b, float wB)
    {
        var m = new ActionSequenceModel();
        for (int i = 0; i < m.counts.Length; i++)
            m.counts[i] = (a?.counts != null ? a.counts[i] * (1f - wB) : 0f) + (b?.counts != null ? b.counts[i] * wB : 0f);
        m.last1 = b != null ? b.last1 : a?.last1 ?? m.last1;
        m.last2 = b != null ? b.last2 : a?.last2 ?? m.last2;
        return m;
    }
}

/// <summary>Deneysel "Yanki kombosu": oyuncunun gercek bir vurus zinciri (ayna boss geri oynatabilir).</summary>
[Serializable]
public class RecordedCombo
{
    [Serializable]
    public struct Step
    {
        public float time;          // zincir basindan saniye
        public StyleAction action;
        public Vector2 localDirection; // hedefe gore yon (x = hedefe dogru, y = yan)
    }

    public Step[] steps = Array.Empty<Step>();
    public float totalDamage;
    public float duration;
}
