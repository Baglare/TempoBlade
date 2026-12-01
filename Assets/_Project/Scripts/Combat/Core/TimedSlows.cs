using System.Collections.Generic;

/// <summary>
/// Sureli hiz yavaslatmalari (saf C#). Carpan, etkiyi veren nesnede degil yavaslayanda tutulur: kaynak yok olsa da
/// etki kendi suresinde kalkar. Ust uste binenler carpilir. Oyunda hiz artiran dis etki yoktur; 1 ve ustu yok sayilir.
/// </summary>
public sealed class TimedSlows
{
    private struct Slow { public float multiplier, until; }

    private readonly List<Slow> active = new List<Slow>();

    public void Add(float multiplier, float seconds, float now)
    {
        if (!(multiplier < 1f) || !(seconds > 0f)) return;
        active.Add(new Slow { multiplier = multiplier > 0f ? multiplier : 0f, until = now + seconds });
    }

    /// <summary>Suren yavaslatmalarin carpimi (hicbiri yoksa 1). Suresi dolanlar dusurulur.</summary>
    public float Factor(float now)
    {
        float factor = 1f;
        for (int i = active.Count - 1; i >= 0; i--)
        {
            if (now >= active[i].until) active.RemoveAt(i);
            else factor *= active[i].multiplier;
        }
        return factor;
    }
}
