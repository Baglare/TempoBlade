using System;
using System.Collections.Generic;

/// <summary>
/// Babanin Boynuzu "Baski" yukleri (saf, Unity'siz). Her rakip kendi yukunu tasir (anahtar: oturum ici dusman kimligi).
/// Yuk ust sinirlidir, her eklemede omru tazelenir, omur dolunca tamamen duser. Harcama yukun tamamini siler.
/// </summary>
public sealed class BoynuzPressure
{
    private struct Entry { public int stacks; public float expireAt; }

    private readonly Dictionary<int, Entry> entries = new Dictionary<int, Entry>();
    private readonly List<int> scratch = new List<int>();

    public int TrackedCount => entries.Count;

    /// <summary>Yuk ekler (ust sinira kirpilir), omru tazeler. Yeni yuk sayisini dondurur.</summary>
    public int Add(int id, int amount, int max, float now, float life)
    {
        if (amount <= 0 || max <= 0) return Get(id, now);
        int cur = Get(id, now);
        int next = Math.Min(max, cur + amount);
        entries[id] = new Entry { stacks = next, expireAt = now + Math.Max(0f, life) };
        return next;
    }

    public int Get(int id, float now)
    {
        Entry e;
        if (!entries.TryGetValue(id, out e)) return 0;
        if (now > e.expireAt) { entries.Remove(id); return 0; }
        return e.stacks;
    }

    /// <summary>Yukun tamamini harcar; harcanan sayiyi dondurur.</summary>
    public int Consume(int id, float now)
    {
        int n = Get(id, now);
        entries.Remove(id);
        return n;
    }

    /// <summary>Suresi dolan yukleri dusurur; dusen kayit sayisi.</summary>
    public int Expire(float now)
    {
        scratch.Clear();
        foreach (KeyValuePair<int, Entry> kv in entries) if (now > kv.Value.expireAt) scratch.Add(kv.Key);
        for (int i = 0; i < scratch.Count; i++) entries.Remove(scratch[i]);
        return scratch.Count;
    }

    public void Clear() { entries.Clear(); }
}

/// <summary>
/// Babanin Boynuzu "Ocak" acligi (saf): yuksek Tempo VE surdurulen agir taahhut basarisi. Gercek agir isabet seriyi
/// besler; iskalanan savurus ya da alinan hasar seriyi sifirlar. Kosul bozulunca yalniz Mitik guc kapanir.
/// </summary>
public sealed class BoynuzHunger
{
    public int Streak { get; private set; }

    public void HeavyLanded() { Streak++; }
    public bool Fail() { bool had = Streak > 0; Streak = 0; return had; }

    public bool Active(bool mythicLayer, int tier, int minTier, int minStreak)
    {
        return mythicLayer && tier >= minTier && Streak >= Math.Max(1, minStreak);
    }
}

/// <summary>Babanin Boynuzu sayisal kurallari (saf).</summary>
public static class BoynuzRules
{
    /// <summary>Agir isabetin ek hasari: hedefte ONCEDEN biriken yuk basina oran.</summary>
    public static float PressureBonus(float baseHit, int stacksBefore, float perStack, float mult)
    {
        return Math.Max(0f, baseHit) * Math.Max(0, stacksBefore) * Math.Max(0f, perStack) * Math.Max(0f, mult);
    }

    /// <summary>Bir agir isabetin ekledigi yuk (Ocak acikken fazla).</summary>
    public static int Gain(bool hungerActive, int normalGain, int hungerGain)
    {
        return hungerActive ? Math.Max(normalGain, hungerGain) : Math.Max(0, normalGain);
    }

    /// <summary>Yuk ust siniri (Ocak acikken bir fazla).</summary>
    public static int Cap(bool hungerActive, int normalCap, int hungerBonus)
    {
        return Math.Max(1, normalCap + (hungerActive ? Math.Max(0, hungerBonus) : 0));
    }
}
