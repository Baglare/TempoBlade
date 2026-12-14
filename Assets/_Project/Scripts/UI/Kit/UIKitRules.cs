// UI-02 ortak arayuz kitinin saf (Unity'siz) kurallari. Tools/UIHarness bunlari dogrudan derler ve dener.
// Gorunus, Unity bilesenleri ve sahne kurulumu burada yoktur; yalniz sayi, sira ve karar kurallari.
using System;
using System.Collections.Generic;
using System.Text;

// ---------------------------------------------------------------- tasarim token'lari (sayisal)

/// <summary>
/// Sayisal tasarim token'lari (UI-01 §3.1). 1920x1080 tasarim tabani, CanvasScaler match 0.5. Renkler TempoUITheme'dedir
/// (Unity Color); burada yalniz olcek, bosluk ve sure vardir. Yeni kod sayi yazmak yerine bunlari kullanir.
/// </summary>
public static class UITokens
{
    public const float RefWidth = 1920f;
    public const float RefHeight = 1080f;
    public const float MatchWidthOrHeight = 0.5f;

    // Tip olcegi (1080p piksel).
    public const float TypeTitle = 64f;
    public const float TypeMenu = 32f;
    public const float TypeSection = 30f;
    public const float TypeBody = 22f;
    public const float TypeHelper = 18f;
    public const float TypeFootnote = 15f;

    // 4 tabanli bosluk izgarasi.
    public const float Space1 = 4f, Space2 = 8f, Space3 = 12f, Space4 = 16f, Space5 = 24f, Space6 = 32f, Space7 = 48f;
    public const float PanelPadding = 24f;
    public const float CardGap = 12f;

    // Sureler (sn; sartname §1 araliklarinin ortasi).
    public const float DurHover = 0.11f;
    public const float DurTab = 0.14f;
    public const float DurMenu = 0.20f;
    public const float DurFeedback = 0.20f;
    public const float DurAction = 0.50f;
    public const float DurPhase = 0.70f;
    public const float TooltipDelay = 0.30f;
    public const float ToastSeconds = 4f;

    /// <summary>Izgaraya oturtur (en yakin 4'un kati).</summary>
    public static float Snap(float px) => (float)Math.Round(px / 4f) * 4f;
}

// ---------------------------------------------------------------- Turkce buyuk/kucuk harf

/// <summary>
/// Kulturden bagimsiz Turkce harf donusumu (IL2CPP'de kultur verisi eksik olabilir; tr-TR'ye guvenilmez).
/// i → İ, ı → I, I → ı, İ → i; geri kalan invariant donusur.
/// </summary>
public static class TurkishCase
{
    public static string Upper(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (c == 'i') sb.Append('İ');
            else if (c == 'ı') sb.Append('I');
            else sb.Append(char.ToUpperInvariant(c));
        }
        return sb.ToString();
    }

    public static string Lower(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (c == 'I') sb.Append('ı');
            else if (c == 'İ') sb.Append('i');
            else sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    /// <summary>Statik font atlasini once dolduran karakter seti (Turkce + oyunun kullandigi noktalama).</summary>
    public const string GlyphSet =
        " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
        "ÇçĞğİıÖöŞşÜüÂâÎîÛû’‘“”…—–·•×÷±°%";
}

// ---------------------------------------------------------------- tween nesli ve tek callback

/// <summary>
/// Nesil sayaci: her yeni istek eskisini gecersiz kilar. Eski tween'in tamamlanma callback'i calismaz
/// (ornek: hizli secim degisiminde onceki secimin "bitti" isi). Panel kapaninca Invalidate hepsini dusurur.
/// </summary>
public sealed class TweenGeneration
{
    private int current;

    public int Current => current;

    /// <summary>Yeni nesil baslatir; donen jeton yalniz bir sonraki Begin/Invalidate'e kadar gecerlidir.</summary>
    public int Begin() => ++current;

    public bool IsCurrent(int token) => token != 0 && token == current;

    /// <summary>Butun bekleyen islerin jetonunu gecersiz kilar.</summary>
    public void Invalidate() => current++;
}

/// <summary>Iki asamali karar durumu.</summary>
public enum CommitStage { Idle, Candidate, Committed }

/// <summary>
/// Iki asamali karar (UI-01 §3.6): ilk girdi aday, ikinci ayri girdi onay. Callback tek sefer calisir; ayni karede ya da
/// pes pese gelen cift tik ikinci asamayi atlayamaz (en kisa onay araligi). Aday degisirse onay sifirlanir.
/// K24'un cift tikla perk alimi bilincli istisnadir; bu deseni kullanmaz.
/// </summary>
public sealed class CommitGuard
{
    private readonly float minConfirmGap;
    private string candidate;
    private float candidateAt = float.NegativeInfinity;
    private bool committed;

    public CommitGuard(float minConfirmGapSeconds = 0.25f) { minConfirmGap = Math.Max(0f, minConfirmGapSeconds); }

    public CommitStage Stage => committed ? CommitStage.Committed : candidate != null ? CommitStage.Candidate : CommitStage.Idle;
    public string Candidate => candidate;

    /// <summary>Aday secer (onay degil). Karar verilmisse yok sayilir.</summary>
    public bool Choose(string id, float now)
    {
        if (committed || string.IsNullOrEmpty(id)) return false;
        if (candidate != id) { candidate = id; candidateAt = now; }
        return true;
    }

    /// <summary>
    /// Onay. Yalniz aday varken, adayla ayni kimlik icin ve en kisa aralik gectiyse true doner; true donus kararin tek
    /// seferidir, sonraki cagrilar hep false.
    /// </summary>
    public bool Confirm(string id, float now)
    {
        if (committed || candidate == null || id != candidate) return false;
        if (now - candidateAt < minConfirmGap) return false;
        committed = true;
        return true;
    }

    /// <summary>Vazgec: aday duser (karar verilmisse etkisiz).</summary>
    public void Cancel()
    {
        if (committed) return;
        candidate = null;
        candidateAt = float.NegativeInfinity;
    }
}

// ---------------------------------------------------------------- astral kirilma butcesi

/// <summary>Kirilma yogunlugu (3.7-06): I Ortam, II Etkilesim, III Olay, IV Sinematik.</summary>
public enum FractureLevel { Ambient = 1, Interaction = 2, Event = 3, Cinematic = 4 }

/// <summary>Kirilma efekt aileleri (3.7-06).</summary>
public enum FractureFamily { AstralCrack, Displacement, TemporalEcho, EnergyFlow, CrystalShatter, Resonance }

/// <summary>Kirilma egrisinin evresi: Baslangic → Gelisme → Zirve → Sonum.</summary>
public enum FracturePhase { Start, Develop, Peak, Decay, Done }

/// <summary>
/// UIFractureDirector'in saf karari: yogunluk tavani (ayar carpani, savas tavani, azaltilmis hareket) ve ayni anda calisan
/// efekt sayisi. Savasta en fazla II'nin ust siniri (sartname: savasta Event yogunlugu II'yi asmaz).
/// </summary>
public sealed class FractureBudget
{
    public const int DefaultConcurrent = 3;

    private readonly int maxConcurrent;
    private int running;

    public FractureBudget(int maxConcurrentEffects = DefaultConcurrent) { maxConcurrent = Math.Max(1, maxConcurrentEffects); }

    public int Running => running;

    /// <summary>
    /// Istenen seviyenin uygulanan siddeti (0..1). <paramref name="setting01"/> "Astral Efekt Yogunlugu" ayari
    /// (TempoSettings.NeonEffects, anahtar korunur). Azaltilmis harekette efekt statik iz olarak en fazla 0.25 kalir ve
    /// hareket etmez (bkz. <see cref="Animates"/>).
    /// </summary>
    public static float Strength(FractureLevel level, float setting01, bool inCombat, bool reducedMotion)
    {
        float s = setting01 < 0f ? 0f : (setting01 > 1f ? 1f : setting01);
        float baseStrength = LevelStrength(level);
        if (inCombat && baseStrength > LevelStrength(FractureLevel.Interaction)) baseStrength = LevelStrength(FractureLevel.Interaction);
        float v = baseStrength * s;
        if (reducedMotion && v > 0.25f) v = 0.25f;
        return v;
    }

    public static float LevelStrength(FractureLevel level)
    {
        switch (level)
        {
            case FractureLevel.Ambient: return 0.15f;
            case FractureLevel.Interaction: return 0.4f;
            case FractureLevel.Event: return 0.7f;
            default: return 1f;
        }
    }

    /// <summary>Azaltilmis harekette ve ayar 0 iken efekt kipirdamaz.</summary>
    public static bool Animates(float setting01, bool reducedMotion) => !reducedMotion && setting01 > 0f;

    /// <summary>Yeni efekt icin yer var mi; varsa ayirir. Ortam (I) butceye girmez.</summary>
    public bool TryAcquire(FractureLevel level)
    {
        if (level == FractureLevel.Ambient) return true;
        if (running >= maxConcurrent) return false;
        running++;
        return true;
    }

    public void Release(FractureLevel level)
    {
        if (level == FractureLevel.Ambient) return;
        if (running > 0) running--;
    }

    /// <summary>Egri: t (0..1 sure orani) → evre ve zarf (0..1). Baslangic %15, gelisme %25, zirve %20, sonum %40.</summary>
    public static float Envelope(float t, out FracturePhase phase)
    {
        if (t < 0f) t = 0f;
        if (t >= 1f) { phase = FracturePhase.Done; return 0f; }
        if (t < 0.15f) { phase = FracturePhase.Start; return t / 0.15f * 0.35f; }
        if (t < 0.40f) { phase = FracturePhase.Develop; return 0.35f + (t - 0.15f) / 0.25f * 0.65f; }
        if (t < 0.60f) { phase = FracturePhase.Peak; return 1f; }
        phase = FracturePhase.Decay;
        float k = 1f - (t - 0.60f) / 0.40f;
        return k * k;
    }
}

// ---------------------------------------------------------------- tooltip kapisi

/// <summary>
/// Tek etkin tooltip kurali (UI-01 §3.5): 300 ms gecikme, zincirlenmez (tooltip icinde yeni tooltip acilmaz),
/// fare ve klavye odagi ayni yoldan, savas sirasinda yalniz duraklatma ya da panel icinde.
/// </summary>
public sealed class TooltipGate
{
    private string pending;
    private float pendingSince;
    private string shown;

    public string Shown => shown;
    public string Pending => pending;

    /// <summary>Isaretci ya da odak bir hedefe girdi. Tooltip icindeki hedefler (<paramref name="insideTooltip"/>) acmaz.</summary>
    public void Enter(string id, float now, bool insideTooltip)
    {
        if (insideTooltip || string.IsNullOrEmpty(id)) return;
        if (shown == id) { pending = null; return; }
        pending = id;
        pendingSince = now;
    }

    /// <summary>Hedeften cikildi: o hedefin bekleyen ya da gosterilen tooltip'i kapanir.</summary>
    public void Exit(string id)
    {
        if (pending == id) pending = null;
        if (shown == id) shown = null;
    }

    /// <summary>
    /// Kare adimi: gecikme dolduysa bekleyeni gosterir (oncekinin yerine; ayni anda tek). Savasta ve panel disinda
    /// gosterilmez. Gosterilmesi gereken kimligi doner (yoksa null).
    /// </summary>
    public string Step(float now, bool inCombat, bool insidePanelOrPaused, float delay = UITokens.TooltipDelay)
    {
        if (inCombat && !insidePanelOrPaused) { pending = null; shown = null; return null; }
        if (pending != null && now - pendingSince >= delay)
        {
            shown = pending;
            pending = null;
        }
        return shown;
    }

    public void Clear() { pending = null; shown = null; }
}

// ---------------------------------------------------------------- terim baglantilari

/// <summary>Terim tooltip icerigi.</summary>
public struct TermInfo
{
    public string pageId;
    public string title;
    public string summary;
    /// <summary>Kesfedilmemis: baslik ve ozet spoiler icermez, TempoPedia'ya yonlendirmez.</summary>
    public bool locked;
}

/// <summary>
/// Obsidian usulu terim koprusu (UI-01 §3.5): TMP <c>&lt;link="term:mekanik.parry"&gt;</c> etiketi. Sozluk ayri veri dosyasi
/// degil, TempoPediaCatalog'un Mekanikler kategorisidir; kesif ve spoiler kurallari (PediaRules.PageOpen) aynen uygulanir.
/// </summary>
public static class TermLinkRules
{
    public const string Prefix = "term:";
    public const string LockedTitle = "Henüz keşfedilmedi";
    public const string LockedSummary = "Bu terim, karşılaştığında Ebe'nin Defteri'ne yazılır.";

    public static bool TryParse(string linkId, out string pageId)
    {
        pageId = null;
        if (string.IsNullOrEmpty(linkId) || !linkId.StartsWith(Prefix, StringComparison.Ordinal)) return false;
        pageId = linkId.Substring(Prefix.Length).Trim();
        return pageId.Length > 0;
    }

    public static string Link(string pageId, string visibleText) => "<link=\"" + Prefix + pageId + "\">" + visibleText + "</link>";

    /// <summary>
    /// Terimi cozer. Yalniz Mekanikler kategorisindeki sayfalar terimdir. Sayfa kapaliysa kilitli bilgi doner
    /// (baslik ve metin yazilmaz). Bilinmeyen kimlik ya da baska kategori: false.
    /// </summary>
    public static bool Resolve(string pageId, Func<string, PediaPage> lookup, Func<PediaPage, bool> isOpen, out TermInfo info)
    {
        info = default;
        PediaPage page = lookup != null ? lookup(pageId) : null;
        if (page == null || page.category != PediaCategory.Mekanikler) return false;
        info.pageId = page.id;
        if (isOpen != null && !isOpen(page))
        {
            info.title = LockedTitle;
            info.summary = LockedSummary;
            info.locked = true;
            return true;
        }
        info.title = page.title;
        info.summary = FirstOpenLine(page) ?? page.subtitle ?? string.Empty;
        return true;
    }

    private static string FirstOpenLine(PediaPage page)
    {
        foreach (PediaLine l in page.lines)
            if (l.gate == PediaGate.Open && !string.IsNullOrEmpty(l.text)) return l.text;
        return null;
    }
}

// ---------------------------------------------------------------- bildirim kuyrugu

/// <summary>
/// Bildirim (toast) kuyrugu: gercek olay, gercek sure. Ayni anda en fazla <c>maxVisible</c>; fazlasi sirada bekler, ayni
/// anahtarli bildirim ust uste binmez (sayac artar).
/// </summary>
public sealed class ToastQueue
{
    public sealed class Entry
    {
        public string key;
        public string text;
        public int count = 1;
        public float shownAt = float.NaN;
        public float seconds;
    }

    private readonly int maxVisible;
    private readonly List<Entry> visible = new List<Entry>();
    private readonly List<Entry> waiting = new List<Entry>();

    public ToastQueue(int maxVisibleToasts = 3) { maxVisible = Math.Max(1, maxVisibleToasts); }

    public IReadOnlyList<Entry> Visible => visible;
    public int WaitingCount => waiting.Count;

    public Entry Push(string key, string text, float seconds = UITokens.ToastSeconds)
    {
        foreach (Entry e in visible) if (e.key == key) { e.count++; e.text = text; return e; }
        foreach (Entry e in waiting) if (e.key == key) { e.count++; e.text = text; return e; }
        var n = new Entry { key = key, text = text, seconds = seconds };
        waiting.Add(n);
        return n;
    }

    /// <summary>Suresi dolanlari dusurur, yer acildikca bekleyenleri gosterir.</summary>
    public void Step(float now)
    {
        visible.RemoveAll(e => !float.IsNaN(e.shownAt) && now - e.shownAt >= e.seconds);
        while (visible.Count < maxVisible && waiting.Count > 0)
        {
            Entry e = waiting[0];
            waiting.RemoveAt(0);
            e.shownAt = now;
            visible.Add(e);
        }
    }
}
