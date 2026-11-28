using System.Collections.Generic;

/// <summary>
/// Saf C# nota tamponu (UnityEngine yok; zaman saniye olarak disaridan verilir).
/// Son 8 (nota, zaman) girdisini tutar.
/// </summary>
public class ComboPatternMatcher
{
    public const float MaxGap = 1.1f;
    public const float RestMin = 0.45f;
    public const int Capacity = 8;

    /// <summary>Dogruysa requiredWeaponLevel yok sayilir (OlcuDefaults.UnlockAllForPrototype buna baglidir).</summary>
    public static bool IgnoreLevelRequirement = true;

    private readonly ComboNote[] notes = new ComboNote[Capacity];
    private readonly float[] times = new float[Capacity];
    private int count;                 // en eski girdi index 0 (mantiksal)
    private int start;                 // halka tamponunda en eskinin yeri
    private readonly List<ComboNote> view = new List<ComboNote>(Capacity);
    private bool viewDirty = true;

    public int Count => count;

    public ComboNote GetNote(int index) => notes[(start + index) % Capacity];
    public float GetTime(int index) => times[(start + index) % Capacity];
    public float LastTime => count > 0 ? GetTime(count - 1) : 0f;

    /// <summary>Notalar eskiden yeniye; HUD icin salt okunur.</summary>
    public IReadOnlyList<ComboNote> Notes
    {
        get
        {
            if (viewDirty)
            {
                view.Clear();
                for (int i = 0; i < count; i++) view.Add(GetNote(i));
                viewDirty = false;
            }
            return view;
        }
    }

    public void Clear()
    {
        count = 0;
        start = 0;
        viewDirty = true;
    }

    public void Push(ComboNote note, float now)
    {
        if (count > 0)
        {
            float gap = now - LastTime;
            if (gap > MaxGap)
                Clear();
            else if (gap >= RestMin)
                Append(ComboNote.Es, LastTime + gap * 0.5f);
        }
        Append(note, now);
    }

    private void Append(ComboNote note, float time)
    {
        if (count == Capacity)
        {
            start = (start + 1) % Capacity;
            count--;
        }
        int idx = (start + count) % Capacity;
        notes[idx] = note;
        times[idx] = time;
        count++;
        viewDirty = true;
    }

    /// <summary>Tampon su an bos sayilmali mi (bos ya da son notadan beri MaxGap'ten fazla).</summary>
    public bool IsExpired(float now) => count == 0 || now - LastTime > MaxGap;

    /// <summary>
    /// Su an bir Vurus eklense hangi acik kalibi tamamlardi? Tampon degismez.
    /// En uzun kalip kazanir; esitlikte listede onceki.
    /// </summary>
    public ComboPattern MatchAttack(float now, IReadOnlyList<ComboPattern> patterns, int weaponLevel)
    {
        if (patterns == null) return null;
        // Varsayimsal akis: gecerli notalar + (gerekirse Es) + Vurus.
        int effective = IsExpired(now) ? 0 : count;
        bool hypotheticalRest = effective > 0 && (now - LastTime) >= RestMin;
        int total = effective + (hypotheticalRest ? 1 : 0) + 1;
        // Halka kapasitesi: en fazla 8 girdi kalir.
        int skip = total > Capacity ? total - Capacity : 0;

        ComboPattern best = null;
        for (int p = 0; p < patterns.Count; p++)
        {
            ComboPattern pattern = patterns[p];
            if (pattern == null || pattern.notes == null || pattern.notes.Length < 2) continue;
            if (pattern.requiredWeaponLevel > weaponLevel && !IgnoreLevelRequirement) continue;
            if (pattern.notes[pattern.notes.Length - 1] != ComboNote.Vurus) continue;
            if (best != null && pattern.notes.Length <= best.notes.Length) continue;
            if (EndsWithPattern(pattern, effective, hypotheticalRest, total, skip))
                best = pattern;
        }
        return best;
    }

    private bool EndsWithPattern(ComboPattern pattern, int effective, bool rest, int total, int skip)
    {
        int len = pattern.notes.Length;
        if (len > total - skip) return false;
        for (int k = 0; k < len; k++)
        {
            // pattern.notes[len-1-k] bitisten k. nota
            ComboNote have = NoteFromEnd(k, effective, rest);
            if (have != pattern.notes[len - 1 - k]) return false;
        }
        return true;
    }

    // Varsayimsal akistaki sondan k. nota: 0 = Vurus, sonra (varsa) Es, sonra tampon.
    private ComboNote NoteFromEnd(int k, int effective, bool rest)
    {
        if (k == 0) return ComboNote.Vurus;
        k--;
        if (rest)
        {
            if (k == 0) return ComboNote.Es;
            k--;
        }
        return GetNote(effective - 1 - k);
    }

    /// <summary>Kalibin bastan kac notasi tampon sonuyla karsilaniyor (0..Length-1). Suresi dolmus tampon bos sayilir.</summary>
    public int GetProgress(ComboPattern pattern, float now)
    {
        if (pattern == null || pattern.notes == null || pattern.notes.Length < 2) return 0;
        if (IsExpired(now)) return 0;
        // Tamponun sonunda, kalibin onegi (prefix) olan en uzun eslesme.
        // Bekleyen duraklama varsa sonuna sanal bir Es eklenir (Es'li kaliplarin ilerlemesi gorunsun).
        bool rest = (now - LastTime) >= RestMin;
        int maxLen = pattern.notes.Length - 1;
        for (int n = maxLen; n >= 1; n--)
        {
            if (PrefixMatchesTail(pattern, n, rest)) return n;
        }
        return 0;
    }

    private bool PrefixMatchesTail(ComboPattern pattern, int n, bool rest)
    {
        int avail = count + (rest ? 1 : 0);
        if (n > avail) return false;
        for (int k = 0; k < n; k++)
        {
            ComboNote have;
            if (rest)
                have = k == 0 ? ComboNote.Es : GetNote(count - k);
            else
                have = GetNote(count - 1 - k);
            if (have != pattern.notes[n - 1 - k]) return false;
        }
        return true;
    }
}
