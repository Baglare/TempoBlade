using System;
using System.Collections.Generic;

/// <summary>
/// Kalan Iplik kitinin saf kurallari (Unity'siz; OverhaulHarness klasorden derler).
/// Hasat orani, Kaderin Makasi carpani, Kacinilmaz Son zinciri ve iplik kumesi.
/// </summary>
public static class KalanIplikKitRules
{
    /// <summary>
    /// Hasat: tek saldiri kokunde 'distinct' farkli dusmana gercek isabet. Ilk hedeften sonraki her hedef perExtra ekler,
    /// en cok capExtra hedef sayilir (sinirsiz carpan yok). Tek hedefte 0.
    /// </summary>
    public static float HarvestFraction(int distinct, float perExtra, int capExtra)
    {
        int extra = Math.Max(0, Math.Min(distinct - 1, Math.Max(0, capExtra)));
        return extra * Math.Max(0f, perExtra);
    }

    /// <summary>Kaderin Makasi hasar carpani: taban + her ek hedef icin perExtra (en cok capExtra).</summary>
    public static float ScissorMultiplier(int targetsInReach, float baseMult, float perExtra, int capExtra)
    {
        if (targetsInReach <= 0) return 0f;
        int extra = Math.Max(0, Math.Min(targetsInReach - 1, Math.Max(0, capExtra)));
        return Math.Max(0f, baseMult) + extra * Math.Max(0f, perExtra);
    }

    /// <summary>Olum Cemberi icin gereken hedef sayisi (Kara Tirpan Yemini T3'te esigi dusurur).</summary>
    public static int RingThreshold(int baseThreshold, bool overdriveOathAtPeak, int oathThreshold)
    {
        int b = Math.Max(2, baseThreshold);
        return overdriveOathAtPeak ? Math.Max(2, Math.Min(b, oathThreshold)) : b;
    }
}

/// <summary>
/// Kacinilmaz Son (Mitik): her biri en az 'need' farkli hedefe degen art arda saldirilar. Tek hedefli isabet ya da iska
/// zinciri bozar; pencere icinde yeni bicim gelmezse soner.
/// </summary>
public sealed class KalanIplikHarvestChain
{
    public int Chain { get; private set; }
    public float LastTime { get; private set; } = float.NegativeInfinity;
    public int Cap { get; set; } = 8;

    /// <summary>Savurus bitti. distinct: bu saldirinin gercek isabet aldigi farkli dusman sayisi (iska = 0).</summary>
    public void RegisterSwing(int distinct, int need, float now)
    {
        if (distinct >= Math.Max(2, need))
        {
            Chain = Math.Min(Math.Max(1, Cap), Chain + 1);
            LastTime = now;
        }
        else
        {
            Reset();
        }
    }

    public bool Expire(float now, float window)
    {
        if (Chain <= 0 || now - LastTime <= window) return false;
        Reset();
        return true;
    }

    public bool Active(int threshold) { return Chain >= Math.Max(1, threshold); }

    public void Reset()
    {
        Chain = 0;
        LastTime = float.NegativeInfinity;
    }
}

/// <summary>
/// Iplik kumesi (Kacinilmaz Son): biclen dusmanlar kisa sureligine birbirine baglanir. Ust sinir ve omur sabittir;
/// kume sonsuz buyumez. Kimlikler oturum ici dusman kimligidir (ThreatBridge.EntityId).
/// </summary>
public sealed class KalanIplikThreadSet
{
    private readonly List<int> ids = new List<int>();
    private readonly List<float> until = new List<float>();

    public int Count => ids.Count;
    public int IdAt(int i) { return ids[i]; }
    public bool Contains(int id) { return ids.IndexOf(id) >= 0; }

    /// <summary>Ekler ya da omrunu yeniler. Doluysa en eski iplik dusar. Kimlik 0 eklenmez.</summary>
    public void Add(int id, float now, float life, int max)
    {
        if (id == 0 || max <= 0) return;
        int i = ids.IndexOf(id);
        if (i >= 0) { until[i] = now + life; return; }
        while (ids.Count >= max) { ids.RemoveAt(0); until.RemoveAt(0); }
        ids.Add(id);
        until.Add(now + life);
    }

    public bool Remove(int id)
    {
        int i = ids.IndexOf(id);
        if (i < 0) return false;
        ids.RemoveAt(i);
        until.RemoveAt(i);
        return true;
    }

    /// <summary>Omru dolan iplikleri koparir; kopan sayisini dondurur.</summary>
    public int Expire(float now)
    {
        int n = 0;
        for (int i = ids.Count - 1; i >= 0; i--)
        {
            if (now < until[i]) continue;
            ids.RemoveAt(i);
            until.RemoveAt(i);
            n++;
        }
        return n;
    }

    public void Clear() { ids.Clear(); until.Clear(); }
}
