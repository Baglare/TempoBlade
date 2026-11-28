using System.Collections.Generic;

/// <summary>Saf C# nabiz halkasi: 3-8 adim, her adimda bir token.</summary>
public class PulseRing
{
    public const int MinSteps = 3;
    public const int MaxSteps = 8;

    private readonly List<PulseTokenId> steps = new List<PulseTokenId>();

    public PulseRing()
    {
        SetSteps(new[] { PulseTokenId.Kivilcim, PulseTokenId.Es, PulseTokenId.Yarik, PulseTokenId.Patlama });
    }

    public IReadOnlyList<PulseTokenId> Steps => steps;
    public int Head { get; private set; }

    /// <summary>Head'deki tokeni dondurur, sonra Head'i (sararak) ilerletir.</summary>
    public PulseTokenId Advance()
    {
        PulseTokenId token = steps[Head];
        Head = (Head + 1) % steps.Count;
        return token;
    }

    /// <summary>Uzunluk 3..8'e kirpilir; eksik adimlar Es ile doldurulur. Head sifirlanir.</summary>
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
        Head = 0;
    }

    public void Reset() => Head = 0;
}
