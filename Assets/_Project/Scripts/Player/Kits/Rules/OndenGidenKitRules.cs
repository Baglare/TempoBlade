using System;

/// <summary>
/// Onden Giden kitinin saf kurallari (Unity'siz; OverhaulHarness klasorden derler).
/// Uc Nokta olcusu, Dokunulmaz Mesafe zinciri ve Ufku Delen'in uc carpani.
/// </summary>
public static class OndenGidenKitRules
{
    /// <summary>
    /// Isabet erisimin uc bolgesinde mi: oyuncudan temas noktasina uzaklik, erisimin (1 - tipZone) kesrine ulasti mi.
    /// Erisim bilinmiyorsa (0 ya da negatif) uc sayilmaz. tipZone 0..1'e sikistirilir.
    /// </summary>
    public static bool IsTip(float distance, float reach, float tipZone)
    {
        if (reach <= 0f || distance < 0f || float.IsNaN(distance)) return false;
        float z = Math.Max(0f, Math.Min(1f, tipZone));
        if (z <= 0f) return false;
        return distance >= reach * (1f - z) - 1e-4f;
    }

    /// <summary>Ufku Delen: saplama dogrusunun uc kesimindeki (uzak) hedefin carpani; yakin kisimda 1.</summary>
    public static float LineTipMultiplier(float along, float length, float tipZone, float tipMult)
    {
        if (length <= 0f) return 1f;
        return IsTip(along, length, tipZone) ? Math.Max(1f, tipMult) : 1f;
    }
}

/// <summary>
/// Dokunulmaz Mesafe (Mitik): art arda uc isabetli saldirilar zinciri. Yakin isabet zinciri ne buyutur ne bozar (yakin
/// dovus cezalandirilmaz); iska ve oyuncunun hasar almasi bozar; pencere icinde yeni uc isabeti gelmezse soner.
/// </summary>
public sealed class OndenGidenTipChain
{
    public int Chain { get; private set; }
    public float LastTipTime { get; private set; } = float.NegativeInfinity;
    public int Cap { get; set; } = 8;

    /// <summary>Saldirinin ilk gercek isabeti. tip: uc bolgesinde mi. Uc isabetiyse (zincir surdu/buyudu) true.</summary>
    public bool RegisterAttack(bool tip, float now)
    {
        if (!tip) return false; // yakin isabet: notr
        Chain = Math.Min(Math.Max(1, Cap), Chain + 1);
        LastTipTime = now;
        return true;
    }

    /// <summary>Hicbir seye degmeyen savurus.</summary>
    public bool RegisterWhiff() { return Reset(); }

    /// <summary>Oyuncu gercek hasar aldi: mesafe korunamadi.</summary>
    public bool RegisterHurt() { return Reset(); }

    /// <summary>Pencere doldu mu (son uc isabetinden bu yana window sn). Sondurduyse true.</summary>
    public bool Expire(float now, float window)
    {
        if (Chain <= 0 || now - LastTipTime <= window) return false;
        return Reset();
    }

    public bool Active(int threshold) { return Chain >= Math.Max(1, threshold); }

    public bool Reset()
    {
        if (Chain == 0) return false;
        Chain = 0;
        LastTipTime = float.NegativeInfinity;
        return true;
    }
}
