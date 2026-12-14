using System;

/// <summary>
/// Coken Yildiz saf kurallari (Unity'siz). Kit hicbir zaman "kirik savunma" URETMEZ: dusmanin kirik durumu (denge kirik,
/// gard kirik, cifte kirilma acikligi) dusman tarafindan okunur, kirilma anlari birincil GuardBroken / BalanceBroken
/// olgularindan gelir. Ikincil hasar gard ve denge kiramaz.
/// </summary>
public static class CokenYildizRules
{
    /// <summary>Savunmasi kirik mi (herhangi biri).</summary>
    public static bool IsOpen(bool balanceBroken, bool guardBroken, bool doubleBreakOpening)
    {
        return balanceBroken || guardBroken || doubleBreakOpening;
    }

    /// <summary>
    /// Catlak bu isabete uygulanir mi: hedef acik olmali ve savunmayi KIRAN saldiri (ayni kok) Catlak almaz; avantaj
    /// acikligi degerlendiren sonraki saldirinindir. Kok bilinmiyorsa (0) yalniz aciklik bakilir.
    /// </summary>
    public static bool CatlakApplies(bool open, long hitRoot, long breakRoot)
    {
        if (!open) return false;
        return hitRoot == 0 || hitRoot != breakRoot;
    }

    public static float CatlakBonus(float hitDamage, float ratio, float mult)
    {
        return Math.Max(0f, hitDamage) * Math.Max(0f, ratio) * Math.Max(0f, mult);
    }

    /// <summary>Sarsinti bu isabetle tetiklenir mi: Ses ve Tempo esigi, agir vurus (Dovum Yemininde Olcu vurgusu da).</summary>
    public static bool SarsintiTriggers(bool sesLayer, int tier, int minTier, bool heavyHit, bool accentHit, bool dovumOath)
    {
        if (!sesLayer || tier < minTier) return false;
        return heavyHit || (dovumOath && accentHit);
    }

    /// <summary>
    /// S14: Sarsinti'nin hasar tabani. Gercek isabette can hasari; gardin yuttugu ya da bloklanan darbede (can hasari 0 ya da
    /// sizinti) savunmadan onceki hasar: cekicin gucu garda inse de cevreye yayilir. Negatif girdi 0.
    /// </summary>
    public static float SarsintiBasis(float healthDamage, bool onGuard, float preDefenseDamage)
    {
        float h = Math.Max(0f, healthDamage);
        return onGuard ? Math.Max(h, Math.Max(0f, preDefenseDamage)) : h;
    }
}

/// <summary>
/// Enkaz Acligi (saf): oyuncunun kirdigi bir savunma acligi acar; acikken gelen her yeni kirilma bir sok dalgasi dogurur.
/// Son kirilmadan "window" sn gecerse aclik kapanir (yalniz Mitik guc kapanir). Ilk kirilma dalga dogurmaz, acligi acar.
/// </summary>
public sealed class CokenYildizHunger
{
    public bool Active { get; private set; }
    public float LastBreak { get; private set; } = float.NegativeInfinity;
    public int Breaks { get; private set; }

    /// <summary>Kirilma kaydi. Dalga dogacaksa true.</summary>
    public bool RegisterBreak(float now, float window)
    {
        bool wave = Active && now - LastBreak <= window;
        Active = true;
        LastBreak = now;
        Breaks = wave ? Breaks + 1 : 1;
        return wave;
    }

    /// <summary>Pencere doldu mu (kapandiysa true).</summary>
    public bool Expire(float now, float window)
    {
        if (!Active || now - LastBreak <= window) return false;
        Reset();
        return true;
    }

    public void Reset()
    {
        Active = false;
        LastBreak = float.NegativeInfinity;
        Breaks = 0;
    }
}
