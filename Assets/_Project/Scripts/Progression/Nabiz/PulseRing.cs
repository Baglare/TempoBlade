using System.Collections.Generic;

/// <summary>Bir halka adiminin sonucu: hangi yuva, hangi token, dinleniyor muydu (dinleniyorsa etki yok).</summary>
public struct PulseStep
{
    public int slot;
    public PulseTokenId token;
    public bool resting;
    /// <summary>Token gercekten atesledi (Es degil, dinlenmiyor).</summary>
    public bool fired;
}

/// <summary>Saf C# nabiz halkasi: 3-8 adim, her adimda bir token; ates eden guclu tokenlar bir sure dinlenir.</summary>
public class PulseRing
{
    public const int MinSteps = 3;
    public const int MaxSteps = 8;

    public static readonly PulseTokenId[] DefaultDemonSteps =
        { PulseTokenId.Kivilcim, PulseTokenId.Es, PulseTokenId.Yarik, PulseTokenId.Patlama };
    public static readonly PulseTokenId[] DefaultHumanSteps =
        { PulseTokenId.Nefes, PulseTokenId.Es, PulseTokenId.Durus };

    private readonly List<PulseTokenId> steps = new List<PulseTokenId>();
    private readonly int[] rest = new int[MaxSteps];

    public PulseRing() : this(DefaultDemonSteps) { }

    public PulseRing(IEnumerable<PulseTokenId> initial)
    {
        SetSteps(initial);
    }

    public IReadOnlyList<PulseTokenId> Steps => steps;
    public int Head { get; private set; }

    /// <summary>Yuvanin kalan dinlenme turu (0 = hazir).</summary>
    public int GetRest(int slot) => slot >= 0 && slot < steps.Count ? rest[slot] : 0;

    /// <summary>Head'deki tokeni dondurur, sonra Head'i (sararak) ilerletir. Dinlenmeyi hesaba katmaz.</summary>
    public PulseTokenId Advance()
    {
        PulseTokenId token = steps[Head];
        Head = (Head + 1) % steps.Count;
        return token;
    }

    /// <summary>
    /// Bir adim ilerler. Dinlenen yuva ates etmez ve dinlenmesi bir tur azalir; ates eden yuva tokenin restSteps kadar dinlenir.
    /// </summary>
    public PulseStep Step()
    {
        int slot = Head;
        PulseTokenId token = steps[slot];
        Head = (Head + 1) % steps.Count;

        var result = new PulseStep { slot = slot, token = token };
        if (token == PulseTokenId.Es) return result;

        if (rest[slot] > 0)
        {
            rest[slot]--;
            result.resting = true;
            return result;
        }

        result.fired = true;
        rest[slot] = PulseTokenLibrarySO.Get(token).restSteps;
        return result;
    }

    /// <summary>Uzunluk 3..8'e kirpilir; eksik adimlar Es ile doldurulur. Head ve dinlenmeler sifirlanir.</summary>
    public void SetSteps(IEnumerable<PulseTokenId> source)
    {
        steps.Clear();
        if (source != null)
        {
            foreach (PulseTokenId t in source)
            {
                if (steps.Count >= MaxSteps) break;
                steps.Add(t);
            }
        }
        while (steps.Count < MinSteps) steps.Add(PulseTokenId.Es);
        Reset();
    }

    /// <summary>Oda gecisinde kaldigi yerden surdurmek icin Head ve dinlenmeleri geri yukler.</summary>
    public void Restore(int head, int[] restState)
    {
        Head = steps.Count > 0 ? ((head % steps.Count) + steps.Count) % steps.Count : 0;
        for (int i = 0; i < MaxSteps; i++)
            rest[i] = restState != null && i < restState.Length && i < steps.Count ? System.Math.Max(0, restState[i]) : 0;
    }

    public int[] CopyRest()
    {
        var copy = new int[MaxSteps];
        System.Array.Copy(rest, copy, MaxSteps);
        return copy;
    }

    public void Reset()
    {
        Head = 0;
        for (int i = 0; i < MaxSteps; i++) rest[i] = 0;
    }
}
