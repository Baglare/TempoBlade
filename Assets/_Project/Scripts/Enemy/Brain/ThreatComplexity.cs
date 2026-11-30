using System;
using System.Collections.Generic;

/// <summary>
/// V3 P7 tehdit karmasikligi sinifi (tasarim 6.2: "sabit saldirgan siniri yerine eszamanli tehdit karmasikligina gore
/// yonetim"): tek darbe / mermi basit, zincir orta, agir ya da savusturulamaz agir, alan yuksek, ozel (savusturulamaz
/// zincir, alan zinciri) en yuksek. Kesin sayilar ThreatComplexityRules'ta.
/// </summary>
public enum ThreatShape
{
    Simple = 0,
    Chain = 1,
    Heavy = 2,
    Area = 3,
    Special = 4,
}

/// <summary>Kiranin butceyle iliskisi.</summary>
public enum ThreatLeaseMode
{
    /// <summary>Normal: sira, saldirgan yeri, agir aralik ve kapasite.</summary>
    Queued = 0,
    /// <summary>
    /// Oncelikli (boss, menzilli): sira beklemez, saldirgan yeri ve agir aralik kurali yok; ama kapasiteye (ve ac bekleyenin
    /// ayrilan payina) sigmalidir. V3: boss ve menzilliler butce icindedir, koordinasyon disinda sinirsiz tehdit uretmez.
    /// </summary>
    Priority = 1,
    /// <summary>Zorunlu (durdurulamaz zincir fitili gibi baslamis olay): her zaman kabul, butceyi tuketir.</summary>
    Mandatory = 2,
}

/// <summary>Karmasiklik maliyetlerinin verisi (asistan varsayimi; oynanarak ayarlanir). Hepsi yeni alan.</summary>
[Serializable]
public class ThreatComplexityRules
{
    public int costSimple = 1;
    public int costChain = 2;
    public int costHeavy = 2;
    public int costArea = 3;
    public int costSpecial = 3;
    /// <summary>Iki tehdit bu acidan (derece) daha farkli yonden geliyorsa "farkli yon" sayilir.</summary>
    public float otherDirectionDegrees = 70f;
    /// <summary>Farkli yonden agir / alan / ozel tehdit ortusmesi (biri agir yeter): ek maliyet.</summary>
    public int otherDirectionExtra = 1;
    /// <summary>Ozel / alan tehdidi baska bir ozel / alan tehdidiyle ortusurse ek maliyet ("cok yuksek").</summary>
    public int overlapSpecialExtra = 1;
}

/// <summary>
/// Kira istegi (CombatDirector doldurur). cost: karmasiklik maliyeti (ThreatComplexity.Cost; butce kapasiteyle kirpar),
/// heavy: agir aralik kurali (iki agir/alan saldirisi arasinda HeavyGapSeconds) bu istege uygulanir mi.
/// </summary>
public struct ThreatRequest
{
    public int cost;
    public float duration;
    public ThreatLeaseMode mode;
    public ThreatShape shape;
    public bool heavy;
    public bool hasAngle;
    public float angle;

    /// <summary>Eski (V2) istek: maliyet 2 ve ustu agir sayilir, yon yok; exempt zorunlu kiradir.</summary>
    public static ThreatRequest Legacy(int cost, float duration, bool exempt)
    {
        return new ThreatRequest
        {
            cost = cost, duration = duration, mode = exempt ? ThreatLeaseMode.Mandatory : ThreatLeaseMode.Queued,
            shape = cost >= 2 ? ThreatShape.Heavy : ThreatShape.Simple, heavy = cost >= 2
        };
    }
}

/// <summary>Butcede suren bir kiranin karmasiklik ozeti (maliyet hesabinda okunur).</summary>
public struct ThreatLeaseView
{
    public int ownerId;
    public ThreatShape shape;
    public bool hasAngle;
    public float angle;
}

/// <summary>Saf karmasiklik hesabi (CombatDirector kira maliyetini buradan alir).</summary>
public static class ThreatComplexity
{
    /// <summary>
    /// Hamlenin sinifi: strikeCount = cizelgeye yazilan darbe sayisi (zincir adimlari dahil), ranged = mermi. Mermi tek
    /// atis basittir; mermi dizisi (boss yelpazesi, cok atis) zincir sayilir.
    /// </summary>
    public static ThreatShape Classify(AttackDefinition lead, int strikeCount, bool ranged)
    {
        if (lead == null || !lead.IsAttack) return ThreatShape.Simple;
        bool chain = strikeCount > 1;
        bool area = lead.weight == ThreatWeight.Area;
        bool unparryable = !lead.parryable && !ranged;
        if ((area && chain) || (unparryable && chain)) return ThreatShape.Special;
        if (area) return ThreatShape.Area;
        if (lead.weight == ThreatWeight.Heavy || unparryable) return ThreatShape.Heavy;
        return chain ? ThreatShape.Chain : ThreatShape.Simple;
    }

    public static int BaseCost(ThreatComplexityRules r, ThreatShape shape)
    {
        r = r ?? new ThreatComplexityRules();
        switch (shape)
        {
            case ThreatShape.Chain: return Math.Max(1, r.costChain);
            case ThreatShape.Heavy: return Math.Max(1, r.costHeavy);
            case ThreatShape.Area: return Math.Max(1, r.costArea);
            case ThreatShape.Special: return Math.Max(1, r.costSpecial);
            default: return Math.Max(1, r.costSimple);
        }
    }

    public static bool IsHeavyClass(ThreatShape s) { return s == ThreatShape.Heavy || s == ThreatShape.Area || s == ThreatShape.Special; }
    public static bool IsSpecialClass(ThreatShape s) { return s == ThreatShape.Area || s == ThreatShape.Special; }

    public static float AngleDiff(float a, float b)
    {
        float d = (a - b) % 360f;
        if (d < 0f) d += 360f;
        return d > 180f ? 360f - d : d;
    }

    /// <summary>
    /// Yeni tehdidin maliyeti: sinif tabani + farkli yonden agir ortusme (+1, bir kez) + ozel ortusme (+1, bir kez).
    /// Kendi kirasi (ownerId) sayilmaz. Alt sinir 1; kapasite kirpmasi ThreatBudget'ta.
    /// </summary>
    public static int Cost(ThreatComplexityRules r, ThreatShape shape, bool hasAngle, float angle, int ownerId, IList<ThreatLeaseView> active)
    {
        r = r ?? new ThreatComplexityRules();
        int cost = BaseCost(r, shape);
        if (active == null) return cost;
        bool otherDir = false, overlap = false;
        for (int i = 0; i < active.Count; i++)
        {
            ThreatLeaseView v = active[i];
            if (v.ownerId == ownerId) continue;
            if (!otherDir && hasAngle && v.hasAngle && (IsHeavyClass(shape) || IsHeavyClass(v.shape))
                && AngleDiff(angle, v.angle) > r.otherDirectionDegrees)
                otherDir = true;
            if (!overlap && IsSpecialClass(shape) && IsSpecialClass(v.shape)) overlap = true;
        }
        if (otherDir) cost += Math.Max(0, r.otherDirectionExtra);
        if (overlap) cost += Math.Max(0, r.overlapSpecialExtra);
        return Math.Max(1, cost);
    }
}
