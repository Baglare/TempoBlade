using System;

/// <summary>Gard ile karsilanan tek isabetin sonucu.</summary>
public struct GuardHitResult
{
    /// <summary>
    /// Isabet gard ile karsilandi (tehdit Guarded). Kiran isabette karsilanmayan kisim (overflow / cost) hasar olarak gecer:
    /// PlayerGuardRules.ApplyBreak (inceleme: eskiden kiran isabet de tamamen engelleniyordu).
    /// </summary>
    public bool absorbed;
    /// <summary>Bu isabetle gard kirildi: cagiran ActionRules.punishGuardBreak'i yazar ve PlayerGuardBroken yayimlar.</summary>
    public bool broken;
    /// <summary>Agir isabet: geri itme (tasarim 3.4).</summary>
    public bool knockback;
    /// <summary>Istenen tuketim (carpanli) ve gard degerleri.</summary>
    public float cost;
    public float before;
    public float after;
    /// <summary>Kapasiteyi asan tuketim (kiran isabette > 0).</summary>
    public float overflow;
}

/// <summary>
/// Oyuncunun gard kapasitesi (tasarim 3.4; plan karari 4). Genel stamina degildir: tutmak bedelsizdir, yalniz karsilanan
/// isabet agirligina gore tuketir; tutma birakildiktan (ve son isabetten) guardRegenDelaySeconds sonra guardRegenPerSecond
/// ile dolar, tutarken dolmaz. Sifira inince kirilir: kirilma kilidi (Parry/Gard/saldiri) ActionResolver.ApplyPunish ile
/// ayrica yazilir. Saf C#: zaman disaridan verilir (olcekli oyun zamani), deger tembel hesaplanir.
/// </summary>
public sealed class PlayerGuard
{
    private readonly ActionRules rules;
    private float value;
    private bool holding;
    private float regenFrom = float.NegativeInfinity;
    private float lastUpdate = float.NegativeInfinity;
    private float brokenAt = float.NegativeInfinity;
    private int breaks;

    public PlayerGuard(ActionRules rules)
    {
        this.rules = rules ?? new ActionRules();
        value = Max;
    }

    public float Max { get { return Math.Max(1f, rules.guardCapacity); } }
    public bool Holding { get { return holding; } }
    /// <summary>Bu karsilasmadaki kirilma sayisi (rapor/AI).</summary>
    public int BreakCount { get { return breaks; } }
    public float LastBrokenAt { get { return brokenAt; } }

    public float Value(float now) { Advance(now); return value; }

    public float Value01(float now) { return Value(now) / Max; }

    /// <summary>Tutma basladi (Gard eylemi etkin): dolum durur, tutmak bir sey tuketmez.</summary>
    public void BeginHold(float now)
    {
        Advance(now);
        holding = true;
    }

    /// <summary>Tutma birakildi: dolum guardRegenDelaySeconds sonra baslar.</summary>
    public void EndHold(float now)
    {
        Advance(now);
        if (!holding) return;
        holding = false;
        regenFrom = Math.Max(regenFrom, now + Math.Max(0f, rules.guardRegenDelaySeconds));
    }

    /// <summary>
    /// Karsilanan isabet: agirliga gore (x costMultiplier; Kanli Durus 1.3) tuketir. Kapasite biterse kirilir; tutma
    /// biter, dolum gecikmeden sonra sifirdan baslar.
    /// </summary>
    public GuardHitResult Absorb(ThreatForce force, float now, float costMultiplier = 1f)
    {
        Advance(now);
        GuardHitResult r = new GuardHitResult();
        r.cost = rules.GuardCost(force) * Math.Max(0f, costMultiplier);
        r.before = value;
        r.knockback = force == ThreatForce.Heavy;
        r.absorbed = true;
        value -= r.cost;
        regenFrom = Math.Max(regenFrom, now + Math.Max(0f, rules.guardRegenDelaySeconds));
        if (value <= 0f)
        {
            r.overflow = -value;
            value = 0f;
            r.broken = true;
            holding = false;
            brokenAt = now;
            breaks++;
        }
        r.after = value;
        return r;
    }

    private void Advance(float now)
    {
        if (!holding && value < Max && now > regenFrom && rules.guardRegenPerSecond > 0f)
        {
            float from = Math.Max(lastUpdate, regenFrom);
            if (now > from) value = Math.Min(Max, value + (now - from) * rules.guardRegenPerSecond);
        }
        lastUpdate = now;
    }

    /// <summary>Yeni karsilasma: kapasite dolu, tutma yok.</summary>
    public void Reset()
    {
        value = Max;
        holding = false;
        regenFrom = float.NegativeInfinity;
        lastUpdate = float.NegativeInfinity;
        brokenAt = float.NegativeInfinity;
        breaks = 0;
    }
}
