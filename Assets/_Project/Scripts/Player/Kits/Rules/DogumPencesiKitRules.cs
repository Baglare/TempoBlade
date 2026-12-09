using System;

/// <summary>Dogum Pencesi kurallarinin form karsiligi (HeroFormState'in Unity'siz izdusumu).</summary>
public enum DogumPencesiForm
{
    Oncesi = 0, // form secilmeden: kismi donusum
    Insan = 1,  // muhurlu astral pence: odakli ve istikrarli
    Iblis = 2   // acik donusum: genis ve dalgali
}

/// <summary>Koparis'in forma gore bicimi.</summary>
public struct DogumPencesiKoparisShape
{
    /// <summary>Tek hedefe eklenen odak carpani (taban hasar carpanina eklenir).</summary>
    public float focusBonus;
    /// <summary>Cevreye sicrayan astral darbenin payi (0 = alan yok).</summary>
    public float splashShare;
}

/// <summary>Dogum Pencesi kitinin saf kurallari (Unity'siz; OverhaulHarness klasorden derler).</summary>
public static class DogumPencesiKitRules
{
    /// <summary>
    /// Koparis: Insan formunda tam odak, alan yok; Iblis formunda odak yok, tam ikincil alan; form oncesinde ikisinin
    /// 'partialShare' kadari (kismi donusum). Hicbir formda ikisi birden tam degildir (duz ustunluk yok).
    /// </summary>
    public static DogumPencesiKoparisShape Koparis(DogumPencesiForm form, float humanFocus, float partialShare)
    {
        float p = Math.Max(0f, Math.Min(1f, partialShare));
        switch (form)
        {
            case DogumPencesiForm.Insan: return new DogumPencesiKoparisShape { focusBonus = Math.Max(0f, humanFocus), splashShare = 0f };
            case DogumPencesiForm.Iblis: return new DogumPencesiKoparisShape { focusBonus = 0f, splashShare = 1f };
            default: return new DogumPencesiKoparisShape { focusBonus = Math.Max(0f, humanFocus) * p, splashShare = p };
        }
    }

    /// <summary>Tasan Doga uzantisinin yay acisi: forma gore; Iblis Yemini her formda Iblis uzantisini acar.</summary>
    public static float SesArc(DogumPencesiForm form, bool demonOath, float humanArc, float partialArc, float demonArc)
    {
        if (demonOath || form == DogumPencesiForm.Iblis) return demonArc;
        return form == DogumPencesiForm.Insan ? humanArc : partialArc;
    }
}

/// <summary>
/// Kanin Cagrisi (Akort): art arda gercek yakin isabetli saldirilar zinciri. Ust sinirli; pencere asilirsa ya da iska
/// olursa soner (Icgudu Yemini zirvede iskayi yumusatir). Koparis zinciri tuketir.
/// </summary>
public sealed class DogumPencesiBloodChain
{
    public int Chain { get; private set; }
    public float LastTime { get; private set; } = float.NegativeInfinity;

    /// <summary>Saldirinin ilk gercek yakin isabeti. bonusSteps: Yeminin ek basamagi. Yeni zinciri dondurur.</summary>
    public int RegisterHit(float now, float window, int cap, int bonusSteps = 0)
    {
        if (Chain > 0 && now - LastTime > window) Chain = 0;
        Chain = Math.Min(Math.Max(1, cap), Chain + 1 + Math.Max(0, bonusSteps));
        LastTime = now;
        return Chain;
    }

    /// <summary>Iska. soften: zincir sifirlanmaz, 'loss' basamak duser.</summary>
    public void RegisterWhiff(bool soften, int loss)
    {
        Chain = soften ? Math.Max(0, Chain - Math.Max(1, loss)) : 0;
        if (Chain == 0) LastTime = float.NegativeInfinity;
    }

    public bool Expire(float now, float window)
    {
        if (Chain <= 0 || now - LastTime <= window) return false;
        Chain = 0;
        LastTime = float.NegativeInfinity;
        return true;
    }

    /// <summary>Ust sinir dustuyse zinciri ona indirir (Mitik kapaninca genisletilmis sinir geri alinir).</summary>
    public void ClampTo(int cap) { if (Chain > cap) Chain = Math.Max(0, cap); }

    /// <summary>Koparis: zinciri tuketir, tuketilen basamagi dondurur.</summary>
    public int Consume()
    {
        int c = Chain;
        Chain = 0;
        LastTime = float.NegativeInfinity;
        return c;
    }
}

/// <summary>
/// Dogum Hakki (Mitik): Tempo kademesi esikte ya da ustunde 'hold' sn kesintisiz surdukce acik. Kademe esigin altina
/// iner inmez kapanir ve sure yeniden baslar.
/// </summary>
public sealed class DogumPencesiTierHold
{
    private float since = float.NaN;
    public bool Active { get; private set; }

    /// <summary>Durum degistiyse true.</summary>
    public bool Update(float now, bool tierOk, float hold)
    {
        bool before = Active;
        if (!tierOk)
        {
            since = float.NaN;
            Active = false;
        }
        else
        {
            if (float.IsNaN(since)) since = now;
            Active = now - since >= Math.Max(0f, hold);
        }
        return before != Active;
    }

    public void Reset()
    {
        since = float.NaN;
        Active = false;
    }
}
