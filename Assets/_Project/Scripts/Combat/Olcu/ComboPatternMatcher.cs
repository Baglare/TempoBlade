using System;
using System.Collections.Generic;

/// <summary>
/// Saf C# nota tamponu (UnityEngine yok; zaman saniye olarak disaridan verilir).
/// Son 8 (nota, zaman) girdisini tutar.
///
/// Es (duraklama) kurali: referans noktasi (anchor) saldiri notasinda max(savurusun bitisi, sonraki saldiri hazir zamani),
/// diger notalarda notanin kendi zamanidir. Sonraki nota anchor'dan t sonra gelirse (bkz. OlcuTimingProfile):
/// t &lt; RestOpen: Es yok; RestOpen..RestOpen+RestWindow: tam bir Es araya girer; daha gec: tampon korunur (MaxGap'e kadar) ya da sifirlanir.
/// Iki ardisik Es hicbir zaman olusmaz.
/// </summary>
public class ComboPatternMatcher
{
    public const int Capacity = 8;
    /// <summary>Savurus bitis bildirimi hic gelmezse, "savurus suruyor" varsayiminin en uzun suresi (sn).</summary>
    public const float SwingOpenCap = 4f;

    public const float DefaultMaxGap = 1.1f;
    public const float DefaultRestOpen = 0.15f;
    public const float DefaultRestWindow = 0.6f;

    public enum RestPhase
    {
        /// <summary>Tampon bos.</summary>
        None = 0,
        /// <summary>Ardisik bolge: bir sonraki nota Es'siz eklenir.</summary>
        Chain = 1,
        /// <summary>Es penceresi acik: bir sonraki nota oncesine tek Es ekler.</summary>
        Open = 2,
        /// <summary>Pencere kapandi ama tampon hala canli: Es girmez.</summary>
        Grace = 3,
        /// <summary>Tampon bos sayilir.</summary>
        Expired = 4
    }

    private readonly ComboNote[] notes = new ComboNote[Capacity];
    private readonly float[] times = new float[Capacity];
    private int count;                 // en eski girdi index 0 (mantiksal)
    private int start;                 // halka tamponunda en eskinin yeri
    private readonly List<ComboNote> view = new List<ComboNote>(Capacity);
    private bool viewDirty = true;

    private float anchor;
    private bool swingOpen;            // son nota Vurus ve savurusu henuz bitmedi

    public float MaxGap { get; private set; } = DefaultMaxGap;
    public float RestOpen { get; private set; } = DefaultRestOpen;
    public float RestWindow { get; private set; } = DefaultRestWindow;
    public float RestEnd => RestOpen + RestWindow;
    /// <summary>Anchor'dan bu kadar sonra tampon sifirlanir.</summary>
    public float ClearAfter => Math.Max(MaxGap, RestEnd);

    public int Count => count;

    public ComboNote GetNote(int index) => notes[(start + index) % Capacity];
    public float GetTime(int index) => times[(start + index) % Capacity];
    public float LastTime => count > 0 ? GetTime(count - 1) : 0f;
    /// <summary>Son notanin Es olcum referansi (savurus suruyorsa notanin kendi zamani).</summary>
    public float Anchor => anchor;
    public bool SwingOpen => swingOpen;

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

    public void SetTiming(float maxGap, float restOpen, float restWindow)
    {
        RestOpen = Math.Max(0f, restOpen);
        RestWindow = Math.Max(0.05f, restWindow);
        MaxGap = Math.Max(0.1f, maxGap);
    }

    public void SetDefaultTiming() => SetTiming(DefaultMaxGap, DefaultRestOpen, DefaultRestWindow);

    public void Clear()
    {
        count = 0;
        start = 0;
        swingOpen = false;
        viewDirty = true;
    }

    /// <summary>
    /// Son saldirinin savurusu bitti. Son nota o saldirinin Vurus'uysa Es referansi
    /// max(bitis, sonraki saldiri hazir zamani) olur; aksi halde yok sayilir.
    /// </summary>
    public void NotifySwingFinished(float finishTime, float nextReadyTime)
    {
        if (count == 0 || !swingOpen) return;
        if (GetNote(count - 1) != ComboNote.Vurus) return;
        anchor = Math.Max(Math.Max(finishTime, nextReadyTime), LastTime);
        swingOpen = false;
    }

    /// <summary>now aninda Es durumu (tampon degismez).</summary>
    public RestPhase GetRestPhase(float now)
    {
        if (count == 0) return RestPhase.None;
        if (swingOpen && now - LastTime < SwingOpenCap) return RestPhase.Chain;
        float d = now - anchor;
        if (d < RestOpen) return RestPhase.Chain;
        if (d <= RestEnd) return RestPhase.Open;
        if (d <= ClearAfter) return RestPhase.Grace;
        return RestPhase.Expired;
    }

    /// <summary>Tampon su an bos sayilmali mi (bos ya da referanstan beri cok gecmis).</summary>
    public bool IsExpired(float now)
    {
        RestPhase phase = GetRestPhase(now);
        return phase == RestPhase.None || phase == RestPhase.Expired;
    }

    /// <summary>Yeni bir nota ekler; gerekirse once tek Es ekler ya da tamponu sifirlar. Es notasi disaridan eklenemez.</summary>
    public void Push(ComboNote note, float now)
    {
        if (note == ComboNote.Es) return;

        RestPhase phase = GetRestPhase(now);
        if (phase == RestPhase.Expired)
            Clear();
        else if (phase == RestPhase.Open)
            Append(ComboNote.Es, Math.Min(now, anchor + RestOpen));

        Append(note, now);
        anchor = now;
        swingOpen = note == ComboNote.Vurus;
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

    /// <summary>Kalip dizisi gecerli mi: en az 2 nota, son nota Vurus, ardisik iki Es yok.</summary>
    public static bool IsValidPattern(ComboPattern pattern)
    {
        if (pattern == null || pattern.notes == null || pattern.notes.Length < 2) return false;
        if (pattern.notes[pattern.notes.Length - 1] != ComboNote.Vurus) return false;
        for (int i = 1; i < pattern.notes.Length; i++)
            if (pattern.notes[i] == ComboNote.Es && pattern.notes[i - 1] == ComboNote.Es) return false;
        return true;
    }

    /// <summary>
    /// Su an bir Vurus eklense hangi kalibi tamamlardi? Tampon degismez.
    /// patterns onceden kilit filtresinden gecmis olmalidir. En uzun kalip kazanir; esitlikte listede onceki.
    /// </summary>
    public ComboPattern MatchAttack(float now, IReadOnlyList<ComboPattern> patterns)
    {
        if (patterns == null) return null;
        // Varsayimsal akis: gecerli notalar + (gerekirse Es) + Vurus.
        RestPhase phase = GetRestPhase(now);
        int effective = (phase == RestPhase.None || phase == RestPhase.Expired) ? 0 : count;
        bool hypotheticalRest = effective > 0 && phase == RestPhase.Open;
        int total = effective + (hypotheticalRest ? 1 : 0) + 1;
        // Halka kapasitesi: en fazla 8 girdi kalir.
        int skip = total > Capacity ? total - Capacity : 0;

        ComboPattern best = null;
        for (int p = 0; p < patterns.Count; p++)
        {
            ComboPattern pattern = patterns[p];
            if (!IsValidPattern(pattern)) continue;
            if (best != null && pattern.notes.Length <= best.notes.Length) continue;
            if (EndsWithPattern(pattern, effective, hypotheticalRest, total, skip))
                best = pattern;
        }
        return best;
    }

    /// <summary>
    /// Su an bir Vurus eklense olusacak varsayimsal akis (eskiden yeniye; son eleman V). MatchAttack ile ayni kurallar:
    /// suresi dolmus tampon bos, Es penceresi aciksa araya tek Es. Tampon degismez. Donus: akisin uzunlugu.
    /// </summary>
    public int BuildAttackStream(float now, List<ComboNote> into)
    {
        into?.Clear();
        RestPhase phase = GetRestPhase(now);
        int effective = (phase == RestPhase.None || phase == RestPhase.Expired) ? 0 : count;
        bool rest = effective > 0 && phase == RestPhase.Open;
        int total = effective + (rest ? 1 : 0) + 1;
        int skip = total > Capacity ? total - Capacity : 0;
        if (into != null)
        {
            for (int i = 0; i < effective; i++) into.Add(GetNote(i));
            if (rest) into.Add(ComboNote.Es);
            into.Add(ComboNote.Vurus);
            if (skip > 0) into.RemoveRange(0, skip);
        }
        return total - skip;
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
        if (!IsValidPattern(pattern)) return 0;
        RestPhase phase = GetRestPhase(now);
        if (phase == RestPhase.None || phase == RestPhase.Expired) return 0;
        // Tamponun sonunda, kalibin onegi (prefix) olan en uzun eslesme.
        // Es penceresi aciksa sonuna sanal bir Es eklenir (Es'li kaliplarin ilerlemesi gorunsun).
        bool rest = phase == RestPhase.Open;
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

    /// <summary>
    /// Es penceresi su an acik mi ve kalıplardan en az biri tamponun sonundan (Es ile) devam edebilir mi?
    /// patterns onceden kilit filtresinden gecmis olmalidir.
    /// </summary>
    public bool CanContinueWithRest(float now, IReadOnlyList<ComboPattern> patterns)
    {
        if (patterns == null || GetRestPhase(now) != RestPhase.Open) return false;
        for (int p = 0; p < patterns.Count; p++)
        {
            ComboPattern pattern = patterns[p];
            if (!IsValidPattern(pattern)) continue;
            // Es'ten onceki oneki (notes[0..i-1]) tamponun sonuyla eslesen ve notes[i] == Es olan kalip.
            for (int i = 1; i < pattern.notes.Length - 1; i++)
            {
                if (pattern.notes[i] != ComboNote.Es) continue;
                if (TailEndsWithPrefix(pattern, i)) return true;
            }
        }
        return false;
    }

    private bool TailEndsWithPrefix(ComboPattern pattern, int n)
    {
        if (n > count) return false;
        for (int k = 0; k < n; k++)
            if (GetNote(count - 1 - k) != pattern.notes[n - 1 - k]) return false;
        return true;
    }
}
