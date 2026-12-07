using System;
using System.Collections.Generic;

// TempoPedia (2B): Ebe'nin kayit defteri. Saf kurallar (Unity cagrisi yok; Tools/OmurgaHarness ile denenir).
// Belge: Docs/design/tempopedia.md. Defter yeni oyun kurali getirmez: yalniz olmus olani sayar ve mevcut kurallari anlatir.

/// <summary>Defterin bolumleri (sol sutun sirasi).</summary>
public enum PediaCategory { Dusmanlar = 0, Bosslar = 1, Silahlar = 2, Muhurdarlar = 3, Mekanikler = 4, Dunya = 5 }

/// <summary>Bir satirin hangi kosulla yazildigi.</summary>
public enum PediaGate
{
    /// <summary>Sayfa acilinca hemen yazili (ad, gorunus, tek satir).</summary>
    Open = 0,
    /// <summary>Sayfanin olum sayacinin kademesi (1..3 -> PediaTuning.killTiers).</summary>
    KillTier = 1,
    /// <summary>Herhangi bir sayac belirli esige ulasinca (Parry, Clash, Onsezi okumasi...).</summary>
    Counter = 2,
    /// <summary>"Olum de ogretir": bu dusman seni n. kez oldurunce (n <= deathHintCap).</summary>
    Death = 3,
    /// <summary>
    /// 3B "donan saniye": Ebe'nin o anki notu. Sayac "an:&lt;id&gt;" (DonanSaniyeRules.LineKey) 1 olunca yazilir; olum ipucu
    /// gibi yazilana kadar gorunmez (iz birakmaz: ani bekleten bir hedef olmasin).
    /// </summary>
    Moment = 4,
}

/// <summary>Satirin sesi: Ebe'nin kaydi, kenar notu (olumden dusen) ya da hikaye.</summary>
public enum PediaVoice { Kayit = 0, Kenar = 1, Hikaye = 2 }

public sealed class PediaLine
{
    public PediaGate gate;
    public int tier;          // KillTier: 1..3
    public string counter;    // Counter: sayac anahtari (bos ise sayfanin anahtari)
    public int threshold;     // Counter: esik
    public int deathIndex;    // Death: 1..
    public PediaVoice voice;
    public string text;
}

public sealed class PediaPage
{
    public string id;
    public PediaCategory category;
    public string title;
    public string subtitle;
    /// <summary>Sayfayi acan bayrak (bos = hep acik). Dusman sayfasi: "seen:Enemy_X" (ilk karsilasma).</summary>
    public string openFlag;
    /// <summary>Bayrak yerine sayacla acilan sayfa (ornegin ilk olumden sonra): openCounter >= openAt.</summary>
    public string openCounter;
    public int openAt;
    /// <summary>Dusman/boss sayfalarinin sayac anahtari (EnemySO varlik adi); oldurme ve olum sayaclari bundan.</summary>
    public string enemyKey;
    /// <summary>Silah sayfalari: WeaponSO varlik adi (Silah Kimligi cizelgesi bundan cizilir).</summary>
    public string weaponKey;
    /// <summary>Muhurdar sayfalari: Sealkeeper sirasi (0..3), yoksa -1.</summary>
    public int keeper = -1;
    /// <summary>Bu sayfadaki "Dene" alistirmasi (bos = yok).</summary>
    public string trialId;
    public readonly List<PediaLine> lines = new List<PediaLine>();
}

/// <summary>Sayilar veridedir (Resources/TempoPedia/TempoPediaAyar, TempoPediaTuningSO); bu yalniz varsayilan.</summary>
public struct PediaTuning
{
    /// <summary>Oldurme kademeleri: 1 "seni nasil okur", 2 "zaaf ve en iyi karsilik", 3 "hikaye" (oneri 5/15/30).</summary>
    public int[] killTiers;
    /// <summary>Bir dusmanin sayfasina olumden dusebilecek en cok ipucu (oneri 2).</summary>
    public int deathHintCap;
    /// <summary>Olumcul darbe bu sureden eskiyse olum hicbir dusmana yazilmaz (saniye; ornegin yariga dusme).</summary>
    public float deathBlameSeconds;

    public static PediaTuning Default => new PediaTuning { killTiers = new[] { 5, 15, 30 }, deathHintCap = 2, deathBlameSeconds = 6f };

    public int KillThreshold(int tier)
    {
        int[] t = killTiers != null && killTiers.Length > 0 ? killTiers : Default.killTiers;
        if (tier <= 0) return 0;
        return Math.Max(1, t[Math.Min(tier, t.Length) - 1]);
    }

    public PediaTuning Sanitized()
    {
        PediaTuning d = Default;
        var s = this;
        if (s.killTiers == null || s.killTiers.Length == 0) s.killTiers = d.killTiers;
        // Kademeler artan olmali: bozuk veri (ornegin 30/15/5) ust kademeyi alttakinden once acmasin.
        var fixedTiers = new int[s.killTiers.Length];
        int last = 0;
        for (int i = 0; i < s.killTiers.Length; i++) last = fixedTiers[i] = Math.Max(last + (i > 0 ? 1 : 0), Math.Max(1, s.killTiers[i]));
        s.killTiers = fixedTiers;
        s.deathHintCap = Math.Max(0, Math.Min(5, s.deathHintCap));
        if (s.deathBlameSeconds <= 0f) s.deathBlameSeconds = d.deathBlameSeconds;
        return s;
    }
}

[Serializable]
public class PediaCount
{
    public string id;
    public int count;
}

/// <summary>
/// Defterin kaydi (SaveData.pedia). Eklemeli alan, kayit surumu artmaz: eski kayitta blok yoktur, JsonUtility bos blok kurar
/// (schema 0) ve PediaRules.Backfill eski kayittan cikarilabilenleri bir kez doldurur. Ensure idempotenttir.
/// </summary>
[Serializable]
public class TempoPediaSaveState
{
    /// <summary>0: blok yeni (eski kayit ya da yeni oyun), geri doldurma bekliyor. PediaRules.CurrentSchema: guncel.</summary>
    public int schema;
    public List<PediaCount> counts = new List<PediaCount>();
    /// <summary>Gorulenler ve acilan sayfa bayraklari: "seen:Enemy_X", "weapon:Ad", "keeper:0", "boon:Id", "form:Human"...</summary>
    public List<string> flags = new List<string>();
    /// <summary>Okunmus satir kimlikleri ("sayfa#sira"): yeni yazilan satir isaretlenir, okununca isaret kalkar.</summary>
    public List<string> readLines = new List<string>();
    /// <summary>Bitirilen "Dene" alistirmalari.</summary>
    public List<string> trialsDone = new List<string>();
    /// <summary>Son olumcul darbelerin hamle anahtarlari ("Enemy_X|hamle", 3B'deki baglamsal an icin; en cok 16).</summary>
    public List<string> deathMoves = new List<string>();

    public void Ensure()
    {
        if (counts == null) counts = new List<PediaCount>();
        if (flags == null) flags = new List<string>();
        if (readLines == null) readLines = new List<string>();
        if (trialsDone == null) trialsDone = new List<string>();
        if (deathMoves == null) deathMoves = new List<string>();
        var index = new Dictionary<string, PediaCount>();
        for (int i = counts.Count - 1; i >= 0; i--)
        {
            PediaCount c = counts[i];
            if (c == null || string.IsNullOrEmpty(c.id)) { counts.RemoveAt(i); continue; }
            c.count = Math.Max(0, Math.Min(PediaRules.CountCap, c.count));
            if (index.TryGetValue(c.id, out PediaCount kept))
            {
                kept.count = Math.Max(kept.count, c.count);
                counts.RemoveAt(i);
                continue;
            }
            index[c.id] = c;
        }
        Dedupe(flags);
        Dedupe(readLines);
        Dedupe(trialsDone);
        while (deathMoves.Count > PediaRules.DeathMoveMemory) deathMoves.RemoveAt(0);
        if (schema < 0) schema = 0;
    }

    private static void Dedupe(List<string> list)
    {
        var seen = new HashSet<string>();
        for (int i = 0; i < list.Count; i++)
            if (string.IsNullOrEmpty(list[i]) || !seen.Add(list[i])) { list.RemoveAt(i); i--; }
    }

    public int Count(string id)
    {
        if (string.IsNullOrEmpty(id) || counts == null) return 0;
        for (int i = 0; i < counts.Count; i++)
            if (counts[i] != null && counts[i].id == id) return counts[i].count;
        return 0;
    }

    /// <summary>Sayaci arttirir (CountCap'te durur). Yeni degeri dondurur.</summary>
    public int Add(string id, int amount = 1)
    {
        if (string.IsNullOrEmpty(id) || amount <= 0) return Count(id);
        if (counts == null) counts = new List<PediaCount>();
        for (int i = 0; i < counts.Count; i++)
            if (counts[i] != null && counts[i].id == id)
                return counts[i].count = Math.Min(PediaRules.CountCap, counts[i].count + amount);
        var c = new PediaCount { id = id, count = Math.Min(PediaRules.CountCap, amount) };
        counts.Add(c);
        return c.count;
    }

    /// <summary>Sayaci en az bu degere cikarir (geri doldurma; azaltmaz).</summary>
    public void Raise(string id, int value)
    {
        int now = Count(id);
        if (value > now) Add(id, value - now);
    }

    public bool HasFlag(string flag) => !string.IsNullOrEmpty(flag) && flags != null && flags.Contains(flag);

    /// <summary>Bayragi yazar; yeniyse true.</summary>
    public bool SetFlag(string flag)
    {
        if (string.IsNullOrEmpty(flag)) return false;
        if (flags == null) flags = new List<string>();
        if (flags.Contains(flag)) return false;
        flags.Add(flag);
        return true;
    }

    public bool IsRead(string lineId) => readLines != null && readLines.Contains(lineId);

    public bool MarkRead(string lineId)
    {
        if (string.IsNullOrEmpty(lineId)) return false;
        if (readLines == null) readLines = new List<string>();
        if (readLines.Contains(lineId)) return false;
        readLines.Add(lineId);
        return true;
    }

    public bool TrialDone(string id) => !string.IsNullOrEmpty(id) && trialsDone != null && trialsDone.Contains(id);

    public bool MarkTrialDone(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        if (trialsDone == null) trialsDone = new List<string>();
        if (trialsDone.Contains(id)) return false;
        trialsDone.Add(id);
        return true;
    }
}

/// <summary>
/// Son hasarin baglami (olum ipucu icin): kim, hangi hamleyle, ne zaman. Kayda girmez; yalniz suren kosuya aittir.
/// Kosu NASIL biterse bitsin (olum, tamamlama, terk) ve sahne degisince temizlenir: onceki kosunun ya da odanin
/// darbesi sonraki olumun ipucu olmasin.
/// </summary>
public sealed class PediaHurtMemory
{
    public string enemyKey { get; private set; }
    public string attackKey { get; private set; }
    private float at;
    private bool has;

    public void Note(string enemyKey, string attackKey, float now)
    {
        this.enemyKey = enemyKey;
        this.attackKey = attackKey;
        at = now;
        has = true;
    }

    public void Clear()
    {
        enemyKey = attackKey = null;
        has = false;
    }

    /// <summary>Son darbeden bu yana gecen sure; darbe yoksa -1 (PediaRules.RecordDeath bunu "bilinmiyor" sayar).</summary>
    public float SecondsSince(float now) => has ? now - at : -1f;

    /// <summary>
    /// Kosu bitti. Olumse olumu deftere yazar (PediaRules.RecordDeath); her durumda baglami temizler.
    /// Dondurur: olum bir dusmana yazildi mi.
    /// </summary>
    public bool EndRun(TempoPediaSaveState s, bool death, float now, PediaTuning tuning)
    {
        bool blamed = death && PediaRules.RecordDeath(s, enemyKey, attackKey, SecondsSince(now), tuning);
        Clear();
        return blamed;
    }
}

/// <summary>"Dene" alistirmasi: Hub'da donmus andan bir yanki kopyasi cagrilir, kisa bir hedef verilir.</summary>
public sealed class PediaTrial
{
    public string id;
    public string title;
    /// <summary>Hedef cumlesi ("3 kez Parry").</summary>
    public string goal;
    /// <summary>Sayilan olgu anahtari (PediaRules.Key*: parry, parry.perfect, dodge, clash...).</summary>
    public string counter;
    /// <summary>Bu anahtarlardan biri de sayilir (Kusursuz Parry, Parry hedefini de doldurur).</summary>
    public string[] alsoCounts;
    public int target;
    /// <summary>Once bitmesi gereken alistirma (bos = ilk).</summary>
    public string requires;
    /// <summary>Yanki kopyasinin turu (EnemySO varlik adi).</summary>
    public string echoEnemy;
    /// <summary>Egitim kategorisi (Temel Savas, Donan Saniye...). Siradaki alistirma ayni izde aranir.</summary>
    public string track;
}

public static class PediaRules
{
    public const int CurrentSchema = 1;
    public const int CountCap = 9999;
    public const int DeathMoveMemory = 16;

    // Sayac anahtarlari (dusmana bagli olanlar varlik adiyla).
    public const string KeyParry = "parry";
    public const string KeyPerfectParry = "parry.perfect";
    public const string KeyDeflect = "deflect";
    public const string KeyDodge = "dodge";
    public const string KeyLastMomentDodge = "dodge.lastmoment";
    public const string KeyClash = "clash";
    public const string KeyBloodAccept = "blood";
    public const string KeyOnsezi = "onsezi";
    public const string KeyDoubleBreak = "doublebreak";
    public const string KeyTierT3 = "tier.t3";
    public const string KeyRuns = "runs";
    public const string KeyDeaths = "deaths";
    /// <summary>3B alistirmalari: Parry'lenmeyen (kizil) yakin darbeden ve alan tehdidinden Dash; dusman dengesini kirmak.</summary>
    public const string KeyDodgeRed = "dodge.red";
    public const string KeyDodgeArea = "dodge.area";
    public const string KeyBalanceBreak = "balance";

    public static string KillKey(string enemyKey) => "kill:" + enemyKey;
    public static string DeathKey(string enemyKey) => "death:" + enemyKey;
    public static string SeenFlag(string enemyKey) => "seen:" + enemyKey;
    public static string WeaponFlag(string weaponKey) => "weapon:" + weaponKey;
    public static string KeeperFlag(int keeper) => "keeper:" + keeper;
    public static string BoonFlag(string boonId) => "boon:" + boonId;
    /// <summary>Mühürlü elit (3A): ilk muhurlu elit gorulunce sayfa; Muhurdar basina gorulen elit sayaci; olduruler.</summary>
    public const string SealedEliteFlag = "seen:muhurlu";
    public const string SealedEliteKills = "kill:muhurlu";
    public static string SealedSeenKey(int keeper) => "muhurlu:" + keeper;
    public static string LineId(PediaPage page, int index) => page.id + "#" + index;

    public static bool PageOpen(PediaPage page, TempoPediaSaveState s)
    {
        if (page == null) return false;
        if (!string.IsNullOrEmpty(page.openCounter) && (s == null || s.Count(page.openCounter) < Math.Max(1, page.openAt))) return false;
        return string.IsNullOrEmpty(page.openFlag) || (s != null && s.HasFlag(page.openFlag));
    }

    /// <summary>Satirin sayaci ve esigi (Open: 0/0). Death satirinda sayac olum sayacidir.</summary>
    public static void Requirement(PediaPage page, PediaLine line, PediaTuning tuning, out string counter, out int need)
    {
        counter = null;
        need = 0;
        if (page == null || line == null) return;
        switch (line.gate)
        {
            case PediaGate.KillTier:
                counter = KillKey(page.enemyKey);
                need = tuning.KillThreshold(line.tier);
                break;
            case PediaGate.Counter:
                counter = string.IsNullOrEmpty(line.counter) ? KillKey(page.enemyKey) : line.counter;
                need = Math.Max(1, line.threshold);
                break;
            case PediaGate.Death:
                counter = DeathKey(page.enemyKey);
                need = Math.Max(1, line.deathIndex);
                break;
            case PediaGate.Moment:
                counter = line.counter;
                need = 1;
                break;
        }
    }

    /// <summary>Satir yazili mi. Sayfa acik degilse hicbir satir yazili degildir.</summary>
    public static bool LineOpen(PediaPage page, PediaLine line, TempoPediaSaveState s, PediaTuning tuning)
    {
        if (!PageOpen(page, s) || line == null) return false;
        if (line.gate == PediaGate.Open) return true;
        // Olum ipucu sinirli: sinirin otesindeki ipucu hic acilmaz (zorlanan oyuncu yardim alir, olum odul olmaz).
        if (line.gate == PediaGate.Death && line.deathIndex > tuning.deathHintCap) return false;
        Requirement(page, line, tuning, out string counter, out int need);
        return counter != null && s != null && s.Count(counter) >= need;
    }

    /// <summary>Kilitli satirin ilerlemesi 0..1 (defterdeki iz bunu cizer).</summary>
    public static float Progress(PediaPage page, PediaLine line, TempoPediaSaveState s, PediaTuning tuning)
    {
        if (LineOpen(page, line, s, tuning)) return 1f;
        if (line == null || line.gate == PediaGate.Open || line.gate == PediaGate.Death || line.gate == PediaGate.Moment) return 0f;
        Requirement(page, line, tuning, out string counter, out int need);
        if (counter == null || need <= 0 || s == null) return 0f;
        return Math.Max(0f, Math.Min(1f, s.Count(counter) / (float)need));
    }

    /// <summary>Kilitli satir gorunur mu (iz olarak). Olum ipucu, yazilana kadar hic gorunmez: oyuncuya olmeyi hedef yapmaz.</summary>
    public static bool LineVisibleLocked(PediaLine line, PediaTuning tuning)
    {
        return line != null && line.gate != PediaGate.Death && line.gate != PediaGate.Moment;
    }

    /// <summary>Butun yazili satirlarin kimlikleri (yeni satir algilamasi: once/sonra farki).</summary>
    public static HashSet<string> OpenLines(IList<PediaPage> pages, TempoPediaSaveState s, PediaTuning tuning)
    {
        var set = new HashSet<string>();
        if (pages == null) return set;
        foreach (PediaPage p in pages)
        {
            if (!PageOpen(p, s)) continue;
            set.Add(p.id);
            for (int i = 0; i < p.lines.Count; i++)
                if (LineOpen(p, p.lines[i], s, tuning)) set.Add(LineId(p, i));
        }
        return set;
    }

    /// <summary>Okunmamis yazili satir sayisi (sayfa ya da bolum isareti).</summary>
    public static int Unread(PediaPage page, TempoPediaSaveState s, PediaTuning tuning)
    {
        if (!PageOpen(page, s)) return 0;
        int n = 0;
        for (int i = 0; i < page.lines.Count; i++)
            if (LineOpen(page, page.lines[i], s, tuning) && (s == null || !s.IsRead(LineId(page, i)))) n++;
        return n;
    }

    // ---------------------------------------------------------------- olum ipucu

    /// <summary>
    /// Olum kaydi: son olumcul darbenin sahibi biliniyorsa ve darbe deathBlameSeconds icindeyse o dusmanin olum sayaci artar.
    /// Hamle anahtari biliniyorsa son olumler listesine yazilir. Dondurur: olum bir dusmana yazildi mi.
    /// </summary>
    public static bool RecordDeath(TempoPediaSaveState s, string enemyKey, string attackKey, float secondsSinceHit, PediaTuning tuning)
    {
        if (s == null) return false;
        s.Add(KeyDeaths);
        if (string.IsNullOrEmpty(enemyKey) || secondsSinceHit < 0f || secondsSinceHit > tuning.deathBlameSeconds) return false;
        s.Add(DeathKey(enemyKey));
        if (!string.IsNullOrEmpty(attackKey))
        {
            if (s.deathMoves == null) s.deathMoves = new List<string>();
            s.deathMoves.Add(enemyKey + "|" + attackKey);
            while (s.deathMoves.Count > DeathMoveMemory) s.deathMoves.RemoveAt(0);
        }
        return true;
    }

    // ---------------------------------------------------------------- alistirmalar

    /// <summary>Alistirma acik mi: oncesi bitmis olmali. Siradaki tek alistirma oyuncunun onune konur.</summary>
    public static bool TrialAvailable(PediaTrial t, TempoPediaSaveState s)
    {
        if (t == null) return false;
        return string.IsNullOrEmpty(t.requires) || (s != null && s.TrialDone(t.requires));
    }

    /// <summary>Siradaki (acik ve bitmemis) ilk alistirma; hepsi bittiyse null. track verilirse yalniz o izde.</summary>
    public static PediaTrial NextTrial(IList<PediaTrial> trials, TempoPediaSaveState s, string track = null)
    {
        if (trials == null) return null;
        foreach (PediaTrial t in trials)
            if ((track == null || t.track == track) && TrialAvailable(t, s) && (s == null || !s.TrialDone(t.id))) return t;
        return null;
    }

    /// <summary>
    /// Alistirma olgusu alistirmanin kendi yankisina mi ait. Olgunun dusmani (enemyId) ya da cozulen tehdidin sahibi
    /// (threatOwnerId) yankilardan biriyse sayilir; ikisi de sahnedeki BASKA bir dusmani gosteriyorsa sayilmaz (Hub'da ayni
    /// anda duran Egitim Alani yankisi gibi). Sahibi bilinmeyen olgu (kimlik 0 ya da dusman olmayan bir kaynak: kopuk
    /// mermi/alan nesnesi) eskisi gibi sayilir: yankinin kendi tehdidini kaybetmemek icin.
    /// </summary>
    public static bool TrialFactCounts(ICollection<int> echoIds, ICollection<int> otherEnemyIds, int enemyId, int threatOwnerId)
    {
        if (HasId(echoIds, enemyId) || HasId(echoIds, threatOwnerId)) return true;
        if (HasId(otherEnemyIds, enemyId) || HasId(otherEnemyIds, threatOwnerId)) return false;
        return true;
    }

    private static bool HasId(ICollection<int> ids, int id) => id != 0 && ids != null && ids.Contains(id);

    /// <summary>Alistirma sirasinda bir olgu: hedefe sayilir mi.</summary>
    public static bool TrialCounts(PediaTrial t, string key)
    {
        if (t == null || string.IsNullOrEmpty(key)) return false;
        if (key == t.counter) return true;
        if (t.alsoCounts != null)
            foreach (string k in t.alsoCounts)
                if (k == key) return true;
        return false;
    }

    // ---------------------------------------------------------------- eski kayit gocu

    /// <summary>
    /// Eski kayittan defteri bir kez doldurur (schema 0 -> CurrentSchema). Yalniz kayitta kaniti olan sey yazilir:
    /// ogrenilen savas yazilarinin sayaclari (Parry, Kusursuz, saptirma, carpisma, Onsezi; en cok 20'ye kadar sayilmisti),
    /// acik silahlar, secilmis form (Buyuk Seytan yenilmis demektir) ve oynanmis kosular. Dusman oldurme sayilari eski
    /// kayitta yoktur: dusman sayfalari ilk karsilasmayla acilir. Ikinci cagri bir sey degistirmez.
    /// </summary>
    public static bool Backfill(TempoPediaSaveState s, List<CalloutCount> callouts, List<string> weapons, string heroForm, int runsPlayed)
    {
        if (s == null) return false;
        s.Ensure();
        if (s.schema >= CurrentSchema) return false;
        if (callouts != null)
        {
            int clash = 0, onsezi = 0;
            foreach (CalloutCount c in callouts)
            {
                if (c == null || string.IsNullOrEmpty(c.id) || c.count <= 0) continue;
                if (c.id == CalloutCatalog.PerfectParry) s.Raise(KeyPerfectParry, c.count);
                else if (c.id == CalloutCatalog.Parry) s.Raise(KeyParry, c.count);
                else if (c.id == CalloutCatalog.Deflect) s.Raise(KeyDeflect, c.count);
                else if (c.id.StartsWith("clash.", StringComparison.Ordinal) && c.id != CalloutCatalog.ClashLost
                         && c.id != CalloutCatalog.ClashCrushed) clash += c.count;
                else if (c.id.StartsWith("onsezi.", StringComparison.Ordinal)) onsezi += c.count;
            }
            if (clash > 0) s.Raise(KeyClash, clash);
            if (onsezi > 0) s.Raise(KeyOnsezi, onsezi);
        }
        if (weapons != null)
            foreach (string w in weapons)
                if (!string.IsNullOrEmpty(w)) s.SetFlag(WeaponFlag(w));
        if (!string.IsNullOrEmpty(heroForm) && heroForm != "None")
        {
            s.SetFlag("form:" + heroForm);
            s.SetFlag(SeenFlag(GreatDemonKey));
            s.Raise(KillKey(GreatDemonKey), 1);
        }
        if (runsPlayed > 0) s.Raise(KeyRuns, runsPlayed);
        s.schema = CurrentSchema;
        return true;
    }

    /// <summary>Buyuk Seytan'in varlik adi (form secimi onu yenmeyi gerektirir).</summary>
    public const string GreatDemonKey = "Enemy_Boss";
}
