using System;
using System.Collections.Generic;

// Savas yazilarinin saf kurallari (Unity cagrisi yok; Tools/OmurgaHarness ile denenir). Calisma katmani: CombatCallout.
// Belge: Docs/design/geri-bildirim-dili.md

/// <summary>Yazinin turu: ogrenilip susup susmayacagini ve ekran butcesine girip girmeyecegini belirler.</summary>
public enum CalloutKind
{
    /// <summary>Ogrenilen an (Parry, gard kirilmasi, dusman davranisi): sayaca gore tam yazi, isaret, sessizlik.</summary>
    Lesson = 0,
    /// <summary>Deger tasiyan an (GARD %61, karsilik carpani): Lesson gibi ogrenilir; anahtar rakamsizdir.</summary>
    Readout = 1,
    /// <summary>Seyrek ve onemli duyuru (boss asamasi, duello odasi): ogrenilmez, her seferinde tam.</summary>
    Announcement = 2,
    /// <summary>Konusma (boss replikleri): ogrenilmez, en yuksek oncelik.</summary>
    Dialogue = 3,
    /// <summary>Ganimet satiri: ogrenilmez, ekran butcesine girmez (kendi yerinde, kucuk).</summary>
    Loot = 4,
    /// <summary>Yazi olmayan durum isareti (perk damgasi gibi tek glif): her zaman, butce disi.</summary>
    Marker = 5,
    /// <summary>Sayi (oyuncunun aldigi hasar, iyilesme): "Hasar sayilari" ayarina bagli, butce disi.</summary>
    Number = 6,
}

/// <summary>Bir anin bu seferki gorunusu.</summary>
public enum CalloutStage { Silent = 0, Mark = 1, Full = 2 }

/// <summary>Oyuncu ayari (TempoSettings.CalloutMode).</summary>
public enum CalloutMode { Full = 0, Learn = 1, Off = 2 }

/// <summary>Yazi kimin icin: oyuncunun kendi eylemi, dusmanin hali/niyeti, dunya duyurusu, ilerleme (perk, ganimet).</summary>
public enum CalloutAudience { Self = 0, Enemy = 1, World = 2, Progress = 3 }

/// <summary>Bir anin tanimi (CalloutCatalog). Renk 0xRRGGBB.</summary>
public struct CalloutSpec
{
    public string id;
    public string text;
    public int color;
    public int priority;
    public CalloutKind kind;
    public CalloutAudience audience;
    /// <summary>"Kucuk isaret" asamasinda tam yazinin yerine cikan tek glif.</summary>
    public string mark;

    public static CalloutSpec Of(string id, string text, int color, int priority, CalloutKind kind, CalloutAudience audience, string mark)
    {
        return new CalloutSpec { id = id, text = text, color = color, priority = priority, kind = kind, audience = audience, mark = mark };
    }

    public bool IsValid => !string.IsNullOrEmpty(id);
}

public static class CalloutRules
{
    /// <summary>Ilk bu kadar gorunus tam yazi (kullanici karari 2026-12-04: 5).</summary>
    public const int FullShows = 5;
    /// <summary>Sonraki bu kadar gorunus kucuk isaret; sonra yalniz ses ve goruntu (kullanici karari 2026-12-04: 15).</summary>
    public const int MarkShows = 15;
    /// <summary>Ayni an bu sureden sik gelirse sayac artmaz (seri Parry uc dersi bir saniyede bitirmesin).</summary>
    public const float RecountSeconds = 1.5f;
    /// <summary>Ekranda ayni anda en cok bu kadar yazi (Lesson, Readout, Announcement, Dialogue).</summary>
    public const int MaxTexts = 2;
    /// <summary>Ayni anda en cok bu kadar kucuk isaret.</summary>
    public const int MaxMarks = 4;
    /// <summary>Yeni cikan yazi bu sure dolmadan ayni oncelikteki yeni yaziya yer vermez (okunacak kadar kalir).</summary>
    public const float MinHoldSeconds = 0.35f;

    public static bool Learns(CalloutKind kind)
    {
        return kind == CalloutKind.Lesson || kind == CalloutKind.Readout;
    }

    /// <summary>Iki yazilik ekran butcesine girer mi.</summary>
    public static bool Budgeted(CalloutKind kind)
    {
        return kind == CalloutKind.Lesson || kind == CalloutKind.Readout
            || kind == CalloutKind.Announcement || kind == CalloutKind.Dialogue;
    }

    /// <summary>
    /// Anin bu seferki asamasi. seen: oyuncunun bu ani kac kez gordugu (kayitli sayac). Sayi turu kendi ayarina bagli oldugu
    /// icin her zaman tamdir; Kapali'da yalniz yazi olmayan isaretler (Marker) kalir.
    /// </summary>
    public static CalloutStage StageFor(CalloutMode mode, CalloutKind kind, int seen, int fullShows = FullShows, int markShows = MarkShows)
    {
        if (kind == CalloutKind.Number || kind == CalloutKind.Marker) return CalloutStage.Full;
        if (mode == CalloutMode.Off) return CalloutStage.Silent;
        if (mode == CalloutMode.Full || !Learns(kind)) return CalloutStage.Full;
        if (seen < fullShows) return CalloutStage.Full;
        if (seen < fullShows + Math.Max(0, markShows)) return CalloutStage.Mark;
        return CalloutStage.Silent;
    }

    /// <summary>Sayacin ulasabilecegi en buyuk deger: bundan sonrasi asamayi degistirmez, kayit sismez.</summary>
    public static int CountCap => FullShows + MarkShows;

    /// <summary>
    /// Dinamik metinden ogrenme anahtari: rakamlar '#'a, ardisik '#' teke iner ("GARD 61%" ve "GARD 5%" ayni andir).
    /// </summary>
    public static string KeyOf(string prefix, string text)
    {
        if (string.IsNullOrEmpty(text)) return prefix ?? string.Empty;
        var sb = new System.Text.StringBuilder((prefix?.Length ?? 0) + text.Length);
        sb.Append(prefix);
        bool lastHash = false;
        foreach (char c in text)
        {
            if (char.IsDigit(c))
            {
                if (!lastHash) sb.Append('#');
                lastHash = true;
                continue;
            }
            lastHash = false;
            sb.Append(char.ToUpperInvariant(c));
        }
        return sb.ToString();
    }
}

/// <summary>
/// Iki yazilik ekran butcesi (saf). Yuva doluysa yeni yazi en dusuk oncelikli (esitse en eski) yazinin yerini alir; daha
/// dusuk oncelikliyse reddedilir. Yeni cikan yazi MinHoldSeconds dolmadan yalniz daha yuksek oncelige yer verir.
/// </summary>
public sealed class CalloutBudget
{
    public enum Verdict { Accept = 0, Replace = 1, Reject = 2 }

    private struct Slot
    {
        public int handle;
        public int priority;
        public float since;
    }

    private readonly List<Slot> slots = new List<Slot>();
    private readonly int capacity;
    private readonly float minHold;

    public CalloutBudget(int capacity = CalloutRules.MaxTexts, float minHold = CalloutRules.MinHoldSeconds)
    {
        this.capacity = Math.Max(1, capacity);
        this.minHold = Math.Max(0f, minHold);
    }

    public int Count => slots.Count;
    public int Capacity => capacity;

    /// <summary>Yer var mi; yoksa kimin yerini alir (evict, Replace'te gecerli).</summary>
    public Verdict Request(int priority, float now, out int evict)
    {
        evict = 0;
        if (slots.Count < capacity) return Verdict.Accept;

        int victim = -1;
        for (int i = 0; i < slots.Count; i++)
        {
            Slot s = slots[i];
            bool fresh = now - s.since < minHold;
            // Taze yazi yalniz kesin daha yuksek oncelige yer verir; eskimis yazi esit oncelige de.
            bool beatable = fresh ? priority > s.priority : priority >= s.priority;
            if (!beatable) continue;
            if (victim < 0 || s.priority < slots[victim].priority
                || (s.priority == slots[victim].priority && s.since < slots[victim].since))
                victim = i;
        }

        if (victim < 0) return Verdict.Reject;
        evict = slots[victim].handle;
        return Verdict.Replace;
    }

    public void Add(int handle, int priority, float now)
    {
        Remove(handle);
        slots.Add(new Slot { handle = handle, priority = priority, since = now });
    }

    public bool Remove(int handle)
    {
        for (int i = slots.Count - 1; i >= 0; i--)
        {
            if (slots[i].handle != handle) continue;
            slots.RemoveAt(i);
            return true;
        }
        return false;
    }

    public bool Contains(int handle)
    {
        for (int i = 0; i < slots.Count; i++)
            if (slots[i].handle == handle) return true;
        return false;
    }

    public void Clear() { slots.Clear(); }
}

/// <summary>Bir anin kayitli sayaci (SaveData.callouts.seen).</summary>
[Serializable]
public class CalloutCount
{
    public string id;
    public int count;
}

/// <summary>
/// Ogrenilen anlar (SaveData.callouts; eklemeli alan, surum artmaz, eski kayitta bos). Yeni kayitta yazilar yeniden gorunur
/// (istenen davranis). Ensure idempotenttir: bos/tekrar eden satirlar birlesir, sayac 0..CountCap araliginda tutulur.
/// </summary>
[Serializable]
public class CalloutSaveState
{
    public List<CalloutCount> seen = new List<CalloutCount>();

    public void Ensure()
    {
        if (seen == null) seen = new List<CalloutCount>();
        var index = new Dictionary<string, CalloutCount>();
        for (int i = seen.Count - 1; i >= 0; i--)
        {
            CalloutCount c = seen[i];
            if (c == null || string.IsNullOrEmpty(c.id)) { seen.RemoveAt(i); continue; }
            c.count = Math.Max(0, Math.Min(CalloutRules.CountCap, c.count));
            if (index.TryGetValue(c.id, out CalloutCount kept))
            {
                kept.count = Math.Max(kept.count, c.count);
                seen.RemoveAt(i);
                continue;
            }
            index[c.id] = c;
        }
    }
}

/// <summary>
/// Sayac hafizasi (saf). Bir CalloutSaveState'e baglanir ve onu dogrudan gunceller; kayit dosyasina yazmak SaveManager'in
/// isidir. Bagli durum yoksa (kayitsiz deneme sahnesi) bellekte tutar.
/// </summary>
public sealed class CalloutMemory
{
    private CalloutSaveState state = new CalloutSaveState();
    private readonly Dictionary<string, CalloutCount> index = new Dictionary<string, CalloutCount>();
    private readonly Dictionary<string, float> lastCounted = new Dictionary<string, float>();

    public CalloutSaveState State => state;

    /// <summary>Baska bir duruma baglanir (kayit yeniden yuklendiyse). Ayni durumsa bir sey yapmaz.</summary>
    public void Bind(CalloutSaveState next)
    {
        if (next == null) next = new CalloutSaveState();
        if (ReferenceEquals(next, state)) return;
        state = next;
        state.Ensure();
        index.Clear();
        lastCounted.Clear();
        foreach (CalloutCount c in state.seen) index[c.id] = c;
    }

    public int Seen(string id)
    {
        if (string.IsNullOrEmpty(id)) return 0;
        return index.TryGetValue(id, out CalloutCount c) ? c.count : 0;
    }

    /// <summary>Ani bir kez sayar. RecountSeconds icindeki tekrar sayilmaz; CountCap'te durur. Sayildiysa true.</summary>
    public bool Count(string id, float now)
    {
        if (string.IsNullOrEmpty(id)) return false;
        if (lastCounted.TryGetValue(id, out float last) && now - last < CalloutRules.RecountSeconds) return false;
        lastCounted[id] = now;
        if (!index.TryGetValue(id, out CalloutCount c))
        {
            c = new CalloutCount { id = id, count = 0 };
            index[id] = c;
            state.seen.Add(c);
        }
        if (c.count >= CalloutRules.CountCap) return false;
        c.count++;
        return true;
    }

    /// <summary>Butun sayaclari sifirlar (Ayarlar: "Ogrenilen yazilari sifirla").</summary>
    public void ResetAll()
    {
        state.seen.Clear();
        index.Clear();
        lastCounted.Clear();
    }
}
