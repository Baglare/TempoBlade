using System;
using System.Collections.Generic;

// F6 "Edge" ikinci dalga: Cadence agacinin Bestekar (C06-C10) ve Rezonans (C14-C18) uzmanlasmalari saf kurallari.
// Unity tarafi: Perks/EdgePerks.Composer.cs ve Perks/EdgePerks.Resonance.cs. Zaman disaridan verilir.
// Nabiz jetonlari burada int olarak tutulur (PulseTokenId degerleri; kayitta adiyla saklanan enum, degerler sabit):
// 0 Es, 1 Kivilcim, 2 Yarik, 3 Patlama, 4 Kanatma, 5 Yanki, 6 Aclik, 7 Nefes, 8 Durus, 9 Okuma, 10 Sogukkanlilik.

// ═══════════════════════════════ Bestekar: kalip kurallari ═══════════════════════════════

/// <summary>
/// C07 Cift Yorum: ayni Vurgu icin alternatif nota dizileri. Kurallar (belge 3.3: "Normal/Imza kaliplarini kopyalayarak
/// bedelsiz kolaylastirma olmamali"):
///  - ayni uzunluk, son nota V, ilk nota Es degil, ardisik Es yok;
///  - asildan en az bir notada farkli;
///  - baska hicbir mevcut kalibin dizisiyle ayni degil;
///  - zorluk puani asilinkinden dusuk degil (V=1, A=2, Es=2, S=3, C=3: savunma notalari gercek dusman saldirisi ister).
/// Uretim deterministiktir: zorluk farki en az, sonra en az degisen nota, sonra sayisal sira; en cok "max" secenek.
/// </summary>
public static class ComposerRules
{
    public const int MaxAlternates = 3;

    public static int NoteWeight(ComboNote n)
    {
        switch (n)
        {
            case ComboNote.Vurus: return 1;
            case ComboNote.Atilma: return 2;
            case ComboNote.Es: return 2;
            case ComboNote.Savusturma: return 3;
            case ComboNote.Carpisma: return 3;
            default: return 1;
        }
    }

    public static int Weight(IList<ComboNote> notes)
    {
        int w = 0;
        if (notes == null) return 0;
        for (int i = 0; i < notes.Count; i++) w += NoteWeight(notes[i]);
        return w;
    }

    public static bool SameNotes(IList<ComboNote> a, IList<ComboNote> b)
    {
        if (a == null || b == null || a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
        return true;
    }

    public static int Differences(IList<ComboNote> a, IList<ComboNote> b)
    {
        if (a == null || b == null || a.Count != b.Count) return int.MaxValue;
        int d = 0;
        for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) d++;
        return d;
    }

    /// <summary>Kalip bicim kurali (ComboPatternMatcher.IsValidPattern ile ayni) + ilk nota Es olamaz.</summary>
    public static bool IsWellFormed(IList<ComboNote> notes)
    {
        if (notes == null || notes.Count < 2) return false;
        if (notes[notes.Count - 1] != ComboNote.Vurus) return false;
        if (notes[0] == ComboNote.Es) return false;
        for (int i = 1; i < notes.Count; i++)
            if (notes[i] == ComboNote.Es && notes[i - 1] == ComboNote.Es) return false;
        return true;
    }

    public static bool IsValidAlternate(IList<ComboNote> original, IList<ComboNote> alt, IList<ComboNote[]> others)
    {
        if (original == null || alt == null || alt.Count != original.Count) return false;
        if (!IsWellFormed(alt)) return false;
        if (SameNotes(original, alt)) return false;
        if (Weight(alt) < Weight(original)) return false;
        if (others != null)
            for (int i = 0; i < others.Count; i++)
                if (SameNotes(others[i], alt)) return false;
        return true;
    }

    private static readonly ComboNote[] Alphabet = { ComboNote.Vurus, ComboNote.Atilma, ComboNote.Savusturma, ComboNote.Carpisma, ComboNote.Es };

    /// <summary>Gecerli alternatiflerin kucuk listesi (others: silahin diger kaliplari; asil dahil olabilir).</summary>
    public static List<ComboNote[]> GenerateAlternates(IList<ComboNote> original, IList<ComboNote[]> others, int max = MaxAlternates)
    {
        List<ComboNote[]> found = new List<ComboNote[]>();
        if (original == null || original.Count < 2 || original.Count > 6) return found;
        int len = original.Count;
        int free = len - 1; // son nota V sabit
        int combos = 1;
        for (int i = 0; i < free; i++) combos *= Alphabet.Length;
        int ow = Weight(original);
        for (int c = 0; c < combos; c++)
        {
            ComboNote[] alt = new ComboNote[len];
            int k = c;
            for (int i = 0; i < free; i++) { alt[i] = Alphabet[k % Alphabet.Length]; k /= Alphabet.Length; }
            alt[len - 1] = ComboNote.Vurus;
            if (IsValidAlternate(original, alt, others)) found.Add(alt);
        }
        found.Sort((a, b) =>
        {
            int wa = Weight(a) - ow, wb = Weight(b) - ow;
            if (wa != wb) return wa.CompareTo(wb);
            int da = Differences(original, a), db = Differences(original, b);
            if (da != db) return da.CompareTo(db);
            return string.CompareOrdinal(Encode(a), Encode(b));
        });
        if (found.Count > max) found.RemoveRange(max, found.Count - max);
        return found;
    }

    /// <summary>Kayit metni: notalarin sayisal degerleri ("0120").</summary>
    public static string Encode(IList<ComboNote> notes)
    {
        if (notes == null) return string.Empty;
        char[] c = new char[notes.Count];
        for (int i = 0; i < notes.Count; i++) c[i] = (char)('0' + (int)notes[i]);
        return new string(c);
    }

    public static ComboNote[] Decode(string s)
    {
        if (string.IsNullOrEmpty(s)) return null;
        ComboNote[] n = new ComboNote[s.Length];
        for (int i = 0; i < s.Length; i++)
        {
            int v = s[i] - '0';
            if (v < 0 || v > 4) return null;
            n[i] = (ComboNote)v;
        }
        return n;
    }

    /// <summary>Kayitli secim (kalip kimligi -> nota dizisi) yine gecerli mi: yalniz uretilen listedeki diziler kabul edilir.</summary>
    public static bool IsStoredChoiceValid(IList<ComboNote> original, string stored, IList<ComboNote[]> others)
    {
        ComboNote[] alt = Decode(stored);
        if (alt == null) return false;
        List<ComboNote[]> list = GenerateAlternates(original, others);
        for (int i = 0; i < list.Count; i++) if (SameNotes(list[i], alt)) return true;
        return false;
    }

    /// <summary>"kimlik:dizi" kayit satiri.</summary>
    public static string ChoiceLine(string patternId, IList<ComboNote> notes) { return patternId + ":" + Encode(notes); }

    public static bool TryParseChoiceLine(string line, out string patternId, out string notes)
    {
        patternId = null; notes = null;
        if (string.IsNullOrEmpty(line)) return false;
        int i = line.LastIndexOf(':');
        if (i <= 0 || i >= line.Length - 1) return false;
        patternId = line.Substring(0, i);
        notes = line.Substring(i + 1);
        return true;
    }

    /// <summary>C06 Bagli Nota: tasinan notayla ayni kalip hemen tekrar tamamlanamaz (her saldiri vurgu olmasin).</summary>
    public static bool CarryBlocks(bool carryPresent, bool samePatternAsCarried, int patternLength, int hypotheticalLength)
    {
        // Esleme tasinan notayi (akisin en eski girdisi) ancak kalip butun akisi kapsiyorsa kullanir.
        return carryPresent && samePatternAsCarried && patternLength >= hypotheticalLength;
    }
}

/// <summary>
/// C08 Dogaclama: tam eslesme yokken tek yanlis notayi affeden esleme. Kosullar: kalip en az 3 nota; yanlis nota ilk ve
/// son konumda degil; ne beklenen ne gelen nota Es (zamanlama affedilmez; yalniz gercek eylem notasi yanlis olabilir).
/// Gelen notalar zaten gecerli eylemlerden yazilmistir (bosluga savunma notasi yazilmaz); yanlis notayi gecerli saymaz,
/// yalniz kalibi bozmasini engeller. En uzun kalip kazanir; esitlikte listede onceki.
/// </summary>
public static class ForgivingMatch
{
    public static int Find(IList<ComboNote> stream, IList<ComboNote[]> patterns, out int wrongIndex)
    {
        wrongIndex = -1;
        if (stream == null || patterns == null || stream.Count < 3) return -1;
        int best = -1, bestLen = 0, bestWrong = -1;
        for (int p = 0; p < patterns.Count; p++)
        {
            ComboNote[] pat = patterns[p];
            if (pat == null || pat.Length < 3 || pat.Length > stream.Count || pat.Length <= bestLen) continue;
            int offset = stream.Count - pat.Length;
            int wrong = -1, misses = 0;
            for (int i = 0; i < pat.Length; i++)
            {
                if (stream[offset + i] == pat[i]) continue;
                misses++;
                wrong = i;
                if (misses > 1) break;
            }
            if (misses != 1) continue; // tam eslesme (affa gerek yok) ya da iki ve daha fazla yanlis
            if (wrong == 0 || wrong == pat.Length - 1) continue;
            if (pat[wrong] == ComboNote.Es || stream[offset + wrong] == ComboNote.Es) continue;
            best = p; bestLen = pat.Length; bestWrong = wrong;
        }
        wrongIndex = bestWrong;
        return best;
    }

    /// <summary>Zayif Vurgu carpani: bonus kismin "keep" orani kalir (1.6 -> 1 + 0.6*0.6 = 1.36).</summary>
    public static float Weaken(float mult, float keep) { return mult <= 1f ? mult : 1f + (mult - 1f) * Math.Max(0f, Math.Min(1f, keep)); }
}

/// <summary>C08 hakki: affetme sonrasi bekleme; kalip (Vurgu) basina en cok bir affetme zaten eslemenin kendisinde.</summary>
public sealed class ImproviseCharge
{
    public float cooldown = 4f;
    private float readyAt = float.NegativeInfinity;

    public bool Ready(float now) { return now >= readyAt; }
    public bool TryUse(float now)
    {
        if (now < readyAt) return false;
        readyAt = now + cooldown;
        return true;
    }
    public void Reset() { readyAt = float.NegativeInfinity; }

    /// <summary>
    /// Hakkin su anki durumu (kaynak kod incelemesi K19). Vurgu cozumu saldirinin Hazirliginda calisir; saldiri taahhutten
    /// once iptal edilirse (AttackCancelled) Restore ile cozumden onceki hale doner: vazgecilen saldiri hakki beklemeye
    /// sokmaz. Taahhut edilen saldirida (iska dahil) bekleme aynen kalir.
    /// </summary>
    public float Capture() { return readyAt; }
    public void Restore(float captured) { readyAt = captured; }
}

/// <summary>
/// C09 Motif: gercek hedefe inen uc FARKLI Vurgu (affedilmis Vurgu sayilmaz) motifi hazirlar; sonraki Vurgu toparlanma
/// kesintisi alir (alt sinir ActionResolver'da). Hazir motif "lifetime" kadar bekler; kullanildiktan sonra "rebuildLock"
/// boyunca yeni sayim baslamaz; Vurgular arasi "gap"i asan bosluk sayimi sifirlar.
/// </summary>
public sealed class MotifCounter
{
    public int required = 3;
    public float lifetime = 8f;
    public float rebuildLock = 3f;
    public float gap = 15f;

    private readonly List<string> distinct = new List<string>();
    private bool ready;
    private float readyUntil;
    private float lockedUntil = float.NegativeInfinity;
    private float lastAt = float.NegativeInfinity;

    public int Count { get { return distinct.Count; } }
    public bool IsReady(float now) { return ready && now <= readyUntil; }

    /// <summary>Gercek hedefe inen Vurgu. Donus true: bu Vurgu motifi tuketir (toparlanma kesintisi alir).</summary>
    public bool OnAccentLanded(string patternId, bool forgiven, float now)
    {
        if (ready && now > readyUntil) { ready = false; distinct.Clear(); }
        if (ready)
        {
            ready = false;
            distinct.Clear();
            lockedUntil = now + rebuildLock;
            lastAt = now;
            return true;
        }
        if (now - lastAt > gap) distinct.Clear();
        lastAt = now;
        if (forgiven || string.IsNullOrEmpty(patternId) || now < lockedUntil) return false;
        if (!distinct.Contains(patternId)) distinct.Add(patternId);
        if (distinct.Count >= required)
        {
            ready = true;
            readyUntil = now + lifetime;
        }
        return false;
    }

    public void Reset()
    {
        distinct.Clear();
        ready = false;
        lockedUntil = float.NegativeInfinity;
        lastAt = float.NegativeInfinity;
    }
}

/// <summary>
/// C10 Buyuk Beste: oyuncunun Hub'da siraladigi uc FARKLI kalip. Sirayla gercek hedefe inen Vurgular ilerletir (iska
/// ilerletmez, affedilmis Vurgu sayilmaz); ucuncu kalibin Vurgusu "final"dir. Yanlis kalip sirayi bozar (o kalip ilk adimsa
/// yeni sira baslar), iki adim arasi "window" asilirsa sifirlanir. Finalden sonra "cooldown".
/// </summary>
public sealed class SuiteTracker
{
    public float window = 10f;
    public float cooldown = 14f;

    private readonly string[] suite = new string[3];
    private int progress;
    private float lastAt = float.NegativeInfinity;
    private float readyAt = float.NegativeInfinity;
    private long pendingRoot;
    private bool pendingFinale;

    public int Progress { get { return progress; } }
    public bool Configured { get { return !string.IsNullOrEmpty(suite[0]) && !string.IsNullOrEmpty(suite[1]) && !string.IsNullOrEmpty(suite[2]); } }

    public static bool IsValidSuite(IList<string> ids, IList<string> available)
    {
        if (ids == null || ids.Count != 3) return false;
        for (int i = 0; i < 3; i++)
        {
            if (string.IsNullOrEmpty(ids[i])) return false;
            for (int j = 0; j < i; j++) if (ids[j] == ids[i]) return false;
            if (available != null && !available.Contains(ids[i])) return false;
        }
        return true;
    }

    public void Configure(IList<string> ids)
    {
        for (int i = 0; i < 3; i++) suite[i] = ids != null && i < ids.Count ? ids[i] : null;
        progress = 0;
        pendingRoot = 0;
        pendingFinale = false;
    }

    public string Step(int i) { return i >= 0 && i < 3 ? suite[i] : null; }

    /// <summary>Vurgu basladi (eslesme bulundu). Donus true: bu Vurgu final olacak (kalip guclenir).</summary>
    public bool OnAccentStarted(string patternId, bool forgiven, long rootId, float now)
    {
        pendingRoot = 0;
        pendingFinale = false;
        if (!Configured) return false;
        if (progress > 0 && now - lastAt > window) progress = 0;
        if (forgiven) { progress = 0; return false; }
        if (patternId != suite[progress])
        {
            progress = 0;
            if (patternId != suite[0]) return false;
        }
        pendingRoot = rootId;
        pendingFinale = progress == 2 && now >= readyAt;
        if (progress == 2 && !pendingFinale) { pendingRoot = 0; return false; } // final beklemede
        return pendingFinale;
    }

    /// <summary>Vurgu gercek hedefe indi. Donus true: final tamamlandi (ozgun etki uygulanir).</summary>
    public bool OnAccentLanded(long rootId, float now)
    {
        if (rootId == 0 || rootId != pendingRoot) return false;
        pendingRoot = 0;
        lastAt = now;
        if (pendingFinale)
        {
            pendingFinale = false;
            progress = 0;
            readyAt = now + cooldown;
            return true;
        }
        progress = Math.Min(2, progress + 1);
        return false;
    }

    public void Reset()
    {
        progress = 0;
        pendingRoot = 0;
        pendingFinale = false;
        lastAt = float.NegativeInfinity;
    }

    /// <summary>OnAccentStarted'in degistirdigi durum (kaynak kod incelemesi K19).</summary>
    public struct State
    {
        public int progress;
        public long pendingRoot;
        public bool pendingFinale;
    }

    /// <summary>
    /// OnAccentStarted'dan ONCE alinir. Vurgu saldirisi taahhutten once iptal edilirse (AttackCancelled) Restore ile geri
    /// yuklenir: vazgecilen saldiri sirayi bozmaz, ilerlemeyi sifirlamaz. Taahhut edilen yanlis / affedilmis kalibin
    /// sifirlamasi ve inmeyen Vurgu'nun ilerletmemesi aynen kalir.
    /// </summary>
    public State Capture() { return new State { progress = progress, pendingRoot = pendingRoot, pendingFinale = pendingFinale }; }

    public void Restore(State s)
    {
        progress = Math.Max(0, Math.Min(2, s.progress));
        pendingRoot = s.pendingRoot;
        pendingFinale = s.pendingFinale;
    }
}

// ═══════════════════════════════ Rezonans ═══════════════════════════════

/// <summary>Nabiz jetonunun aile kumesi (C16 uyum, C18 rezonans). Deger: PulseTokenId tam sayisi.</summary>
public enum ResonanceFamily
{
    None = 0,
    Attack = 1,
    Defense = 2,
    Healing = 3,
    Flow = 4, // Tempo / toparlanma
}

public static class ResonanceTokens
{
    public const int Es = 0, Kivilcim = 1, Yarik = 2, Patlama = 3, Kanatma = 4, Yanki = 5, Aclik = 6;
    public const int Nefes = 7, Durus = 8, Okuma = 9, Sogukkanlilik = 10;

    public static ResonanceFamily FamilyOf(int token)
    {
        switch (token)
        {
            case Yarik: case Patlama: case Kanatma: case Yanki: return ResonanceFamily.Attack;
            case Durus: case Okuma: return ResonanceFamily.Defense;
            case Aclik: case Nefes: return ResonanceFamily.Healing;
            case Kivilcim: case Sogukkanlilik: return ResonanceFamily.Flow;
            default: return ResonanceFamily.None;
        }
    }
}

/// <summary>
/// C14 Sakli Vurus: Es ya da dinlenen (ates etmeyen) halka adimi bir sarj biriktirir (en cok maxCharges); sonraki ATES
/// EDEN jeton sarj basina perCharge guc alir ve sarjlar biter. Atlanan Es (C17) sarj vermez.
/// </summary>
public sealed class RestCarry
{
    public int maxCharges = 2;
    public float perCharge = 0.18f;
    public int Charges { get; private set; }

    public void OnQuietStep() { if (Charges < maxCharges) Charges++; }

    /// <summary>Ates eden jeton: guc carpani (1 = sarj yok) ve sarjlar sifirlanir.</summary>
    public float ConsumeForFired()
    {
        float m = 1f + perCharge * Charges;
        Charges = 0;
        return m;
    }

    public void Reset() { Charges = 0; }
}

/// <summary>C15 Ters Nabiz: gercek tehdide karsi kusursuz savunma halka yonunu cevirir; tehdit basina bir kez, bekleme.</summary>
public sealed class RingReversal
{
    public float cooldown = 2.5f;
    public float revisitBonus = 0.1f;
    private readonly Queue<int> order = new Queue<int>();
    private readonly HashSet<int> used = new HashSet<int>();
    private float readyAt = float.NegativeInfinity;
    public bool BonusPending { get; private set; }

    public bool TryReverse(int threatId, float now)
    {
        if (threatId == 0 || now < readyAt || used.Contains(threatId)) return false;
        used.Add(threatId);
        order.Enqueue(threatId);
        while (order.Count > 64) used.Remove(order.Dequeue());
        readyAt = now + cooldown;
        BonusPending = true;
        return true;
    }

    /// <summary>Yon degisiminden sonraki ilk ates eden jeton: kucuk guc bonusu (bir kez).</summary>
    public float ConsumeBonus()
    {
        if (!BonusPending) return 1f;
        BonusPending = false;
        return 1f + revisitBonus;
    }

    public void Reset() { order.Clear(); used.Clear(); readyAt = float.NegativeInfinity; BonusPending = false; }
}

/// <summary>C16 Armoni birlesik etki turu.</summary>
public enum HarmonyKind
{
    None = 0,
    /// <summary>Ikinci jetonun gucu artar (value = carpan).</summary>
    Power = 1,
    /// <summary>Hedef cevresinde ikincil denge darbesi (value = denge hasari).</summary>
    BalancePulse = 2,
    /// <summary>Kucuk iyilesme (value = can; oda butcesinden).</summary>
    Heal = 3,
    /// <summary>Tempo dususu kisa sure durur (value = sn).</summary>
    TempoHold = 4,
    /// <summary>Sonraki darbeye kisa hasar azaltma (value = oran; EffectMath tavani).</summary>
    Ward = 5,
}

public struct HarmonyDef
{
    public int first, second;
    public HarmonyKind kind;
    public float value;
    public string name;
}

/// <summary>
/// C16 uyumlu jeton ciftleri (GECICI ICERIK: kullanici gozden gecirmeli). Ayni kalbin halkasinda art arda ATES EDEN iki
/// jeton; etki ikinci jetonda. Cift yonludur degil: sira onemli.
/// </summary>
public static class HarmonyTable
{
    public static readonly HarmonyDef[] Pairs =
    {
        new HarmonyDef { first = ResonanceTokens.Kivilcim, second = ResonanceTokens.Patlama, kind = HarmonyKind.Power, value = 1.3f, name = "Alevli Patlama" },
        new HarmonyDef { first = ResonanceTokens.Yarik, second = ResonanceTokens.Kanatma, kind = HarmonyKind.Power, value = 1.3f, name = "Derin Yara" },
        new HarmonyDef { first = ResonanceTokens.Patlama, second = ResonanceTokens.Yanki, kind = HarmonyKind.BalancePulse, value = 14f, name = "Gök Gürültüsü" },
        new HarmonyDef { first = ResonanceTokens.Kanatma, second = ResonanceTokens.Aclik, kind = HarmonyKind.Heal, value = 3f, name = "Kan Şöleni" },
        new HarmonyDef { first = ResonanceTokens.Yanki, second = ResonanceTokens.Kivilcim, kind = HarmonyKind.TempoHold, value = 1.5f, name = "Yankılı Kıvılcım" },
        new HarmonyDef { first = ResonanceTokens.Kivilcim, second = ResonanceTokens.Yarik, kind = HarmonyKind.BalancePulse, value = 10f, name = "Kıvılcım Yarığı" },
        new HarmonyDef { first = ResonanceTokens.Nefes, second = ResonanceTokens.Durus, kind = HarmonyKind.Ward, value = 0.15f, name = "Sakin Duruş" },
        new HarmonyDef { first = ResonanceTokens.Durus, second = ResonanceTokens.Okuma, kind = HarmonyKind.Power, value = 1.25f, name = "Okunan Kalkan" },
        new HarmonyDef { first = ResonanceTokens.Okuma, second = ResonanceTokens.Sogukkanlilik, kind = HarmonyKind.TempoHold, value = 1f, name = "Soğuk Okuma" },
        new HarmonyDef { first = ResonanceTokens.Sogukkanlilik, second = ResonanceTokens.Nefes, kind = HarmonyKind.Power, value = 1.25f, name = "Derin Nefes" },
    };

    public static HarmonyDef For(int first, int second)
    {
        for (int i = 0; i < Pairs.Length; i++)
            if (Pairs[i].first == first && Pairs[i].second == second) return Pairs[i];
        return default;
    }
}

/// <summary>
/// C16 izleyici: son ates eden jeton (kalp basina). Ikinci jeton cifti tamamlar ve yeni ciftin ilki olamaz (zincir yok);
/// "window" icinde art arda olmali; ciftler arasi "cooldown". Es ya da dinlenen adim zinciri bozmaz (ayni ates sirasi).
/// </summary>
public sealed class HarmonyTracker
{
    public float window = 6f;
    public float cooldown = 2f;
    private int last = -1;
    private float lastAt = float.NegativeInfinity;
    private float readyAt = float.NegativeInfinity;

    public HarmonyDef OnFired(int token, float now)
    {
        int prev = last;
        bool fresh = prev >= 0 && now - lastAt <= window;
        last = token;
        lastAt = now;
        if (!fresh || now < readyAt) return default;
        HarmonyDef d = HarmonyTable.For(prev, token);
        if (d.kind == HarmonyKind.None) return default;
        readyAt = now + cooldown;
        last = -1; // ikinci jeton yeni ciftin ilki olamaz
        return d;
    }

    public void Reset() { last = -1; lastAt = float.NegativeInfinity; readyAt = float.NegativeInfinity; }
}

/// <summary>
/// C17 Senkop: Es notasi iceren bir kalibin Vurgusu "senkop" hazirlar; halka bir sonraki adimda Es yuvasina gelirse onu
/// atlayip sonraki yuvayi adimlar. Hazirlik "primeSeconds" surer; tur basina en cok bir atlama; jeton yuvasi atlanmaz.
/// </summary>
public sealed class SyncopationPrime
{
    public float primeSeconds = 5f;
    private float primedUntil = float.NegativeInfinity;
    private int lastSkipLap = -1;

    public bool Primed(float now) { return now <= primedUntil; }

    public static bool QualifyingAccent(IList<ComboNote> notes)
    {
        if (notes == null) return false;
        for (int i = 0; i < notes.Count; i++) if (notes[i] == ComboNote.Es) return true;
        return false;
    }

    public void Prime(float now) { primedUntil = now + primeSeconds; }

    /// <summary>Halka Es yuvasina gelmek uzere: atlansin mi (lapIndex: halkanin tamamladigi tur sayaci).</summary>
    public bool TrySkip(bool nextIsRest, int lapIndex, float now)
    {
        if (!nextIsRest || now > primedUntil || lapIndex == lastSkipLap) return false;
        primedUntil = float.NegativeInfinity;
        lastSkipLap = lapIndex;
        return true;
    }

    public void Reset() { primedUntil = float.NegativeInfinity; lastSkipLap = -1; }
}

/// <summary>C18 sonucu.</summary>
public enum SymphonyKind
{
    None = 0,
    /// <summary>Saldiri dalgasi: cevreye ikincil hasar + denge.</summary>
    AttackWave = 1,
    /// <summary>Savunma dengesi: kisa hasar azaltma + cevreye denge darbesi.</summary>
    DefenseBalance = 2,
    /// <summary>Iyilesme (oda butcesinden).</summary>
    Healing = 3,
    /// <summary>Karma: ikincil Tempo + toparlanma kisaltmasi.</summary>
    MixedFlow = 4,
}

/// <summary>
/// C18 Kalbin Senfonisi: bir tam turda GERCEKTEN ATES EDEN jetonlar (Es, dinlenen yuva ve atlanan adim sayilmaz) aileye
/// gore sayilir. Tur tamamlaninca en az "minFired" ates varsa sonuc: tek baskin aile -> o aile; esitlik ya da Flow baskin
/// -> karma. Sonuclar arasi "cooldown". Tur sayimi halkanin turTamamlandi isaretinden gelir (yon degisimi turu kisaltmaz).
/// </summary>
public sealed class LapComposer
{
    public int minFired = 3;
    public float cooldown = 8f;
    private readonly int[] counts = new int[5];
    private int fired;
    private float readyAt = float.NegativeInfinity;

    public int Fired { get { return fired; } }

    public void OnStep(bool tokenFired, int token)
    {
        if (!tokenFired) return;
        ResonanceFamily f = ResonanceTokens.FamilyOf(token);
        if (f == ResonanceFamily.None) return;
        counts[(int)f]++;
        fired++;
    }

    public SymphonyKind OnLapCompleted(float now)
    {
        SymphonyKind k = Evaluate();
        Clear();
        if (k == SymphonyKind.None || now < readyAt) return SymphonyKind.None;
        readyAt = now + cooldown;
        return k;
    }

    private SymphonyKind Evaluate()
    {
        if (fired < minFired) return SymphonyKind.None;
        int best = 0, bestIdx = 0, ties = 0;
        for (int i = 1; i < counts.Length; i++)
        {
            if (counts[i] > best) { best = counts[i]; bestIdx = i; ties = 0; }
            else if (counts[i] == best && best > 0) ties++;
        }
        if (ties > 0) return SymphonyKind.MixedFlow;
        switch ((ResonanceFamily)bestIdx)
        {
            case ResonanceFamily.Attack: return SymphonyKind.AttackWave;
            case ResonanceFamily.Defense: return SymphonyKind.DefenseBalance;
            case ResonanceFamily.Healing: return SymphonyKind.Healing;
            default: return SymphonyKind.MixedFlow;
        }
    }

    private void Clear()
    {
        for (int i = 0; i < counts.Length; i++) counts[i] = 0;
        fired = 0;
    }

    public void Reset() { Clear(); readyAt = float.NegativeInfinity; }
}
