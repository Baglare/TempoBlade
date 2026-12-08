using System;
using System.Collections.Generic;

/// <summary>Alti NPC'nin kimlikleri (veri dosyalari, kayit ve Hub ayni kimligi kullanir).</summary>
public static class NpcIds
{
    public const string Ebe = "ebe";
    public const string Silahtar = "silahtar";
    public const string Ayaz = "ayaz";
    public const string Elyra = "elyra";
    public const string Lilith = "lilith";
    public const string Ozan = "ozan";

    public static readonly string[] All = { Ebe, Silahtar, Ayaz, Elyra, Lilith, Ozan };
    public static readonly string[] Companions = { Elyra, Lilith, Ozan };
    public static readonly string[] HubOnly = { Ebe, Silahtar, Ayaz };

    public static bool IsCompanion(string id) { return id == Elyra || id == Lilith || id == Ozan; }
    public static bool IsRomanceCandidate(string id) { return id == Elyra || id == Lilith; }
    public static bool Known(string id) { return Array.IndexOf(All, id) >= 0; }

    /// <summary>Eski kimlikler (kullanici karari 2026-12-05: Nare -> Elyra, Vesa -> Lilith); eski kayit baglari kaybolmaz.</summary>
    public static string Migrate(string id)
    {
        switch (id)
        {
            case "nare": return Elyra;
            case "vesa": return Lilith;
            default: return id;
        }
    }

    public static string DisplayName(string id)
    {
        switch (id)
        {
            case Ebe: return "Ebe";
            case Silahtar: return "Silahtar";
            case Ayaz: return "Ayaz";
            case Elyra: return "Elyra";
            case Lilith: return "Lilith";
            case Ozan: return "Ozan";
            default: return id;
        }
    }
}

/// <summary>Iliski kademeleri (iliski-sistemi.md §3). Sayi oyuncuya gosterilmez.</summary>
public enum BondTier { Yabanci = 0, Tanidik = 1, Guven = 2, Yakinlik = 3, Baglilik = 4 }

/// <summary>Yakinlik'ta secilen yol (yalniz iki aday).</summary>
public enum BondPath { Belirsiz = 0, Dostluk = 1, Romantizm = 2 }

/// <summary>
/// NPC'nin hafizasindaki tek kayit (iliski-sistemi.md ilke 3). Kademe anilari kalici, digerleri son 24; kapi anisi
/// turlerinin (IliskiRules.GateKinds) en yenisi budanmaz.
/// </summary>
[Serializable]
public class NpcMemory
{
    public string kind;
    public int day;
    public string enemy = "";
    public string room = "";
    public string context = "";
    /// <summary>Kademe anisi: silinmez (kapiyi acan ani).</summary>
    public bool permanent;
}

/// <summary>Bir NPC'nin kalici iliski durumu (kayitta, kosudan bagimsiz).</summary>
[Serializable]
public class NpcBondState
{
    public string id = "";
    /// <summary>Gizli bag 0-100; kademe esiginde durur, tasmaz.</summary>
    public int bond;
    public int tier;
    public int path;
    public List<NpcMemory> memories = new List<NpcMemory>();
    /// <summary>Sirada bekleyen gumus/altin konusma kimlikleri ("gumus:ilk-olum", "altin:guven").</summary>
    public List<string> pending = new List<string>();
    /// <summary>Oynanmis gumus/altin konusmalar (bir kez).</summary>
    public List<string> seen = new List<string>();
    /// <summary>Etkin kirginlik nedeni; bos = yok.</summary>
    public string grudge = "";
    /// <summary>Omur boyu kirginlik sayisi (romantizm oncesi dahil; ani olarak kalir, ayrilik hesabina girmez).</summary>
    public int grudgeCount;
    /// <summary>
    /// Romantik ayrilik sayaci (K42): yalniz bu NPC ile romantizm SURERKEN baslayan kirginliklar. Ikincisinin barismasi
    /// ayriliktir (IliskiRules.Forgive). Eski kayitta alan yoktur: 0 gelir, IliskiSaveState.Ensure kanittan bir kez turetir.
    /// </summary>
    public int romanceGrudgeCount;
    public int grudgeDay = -1;
    /// <summary>Son gundelik bag gunu (gunde bir).</summary>
    public int lastDailyDay = -1;
    /// <summary>Son soylenen gundelik satir (hemen tekrar etmez).</summary>
    public string lastCasual = "";
    /// <summary>Kisisel gorev adimi 0-3.</summary>
    public int questStep;
    /// <summary>Verilmis ve tutulmamis sozler.</summary>
    public List<string> promises = new List<string>();
    /// <summary>
    /// Kisisel gorevin son adimi icin her sey hazir (Ebe: ad biliniyor; Silahtar: sovalye yenildi; Ayaz: faz 3 goruldu;
    /// Elyra: harita acilabilir; Lilith: emir okundu; Ozan: son dize yazildi). Baglilik sahnesi gorevin kendisini bitirir.
    /// </summary>
    public bool finaleReady;
    /// <summary>Ozan: Hub'da calarken konusmadan cikilan art arda gun (kirginlik 3).</summary>
    public int ignoredStreak;
    public int ignoredLastDay = -1;

    // ---- yoldas (yalniz Elyra, Lilith, Ozan) ----
    public bool unlocked;
    public float companionXp;
    /// <summary>Bu gune kadar (dahil) yarali; -1 = yarali degil.</summary>
    public int injuredThroughDay = -1;
    /// <summary>Dusus gunleri (son 5 gun icin; tekrar eden dusus kirginligi).</summary>
    public List<int> fallDays = new List<int>();
    /// <summary>Art arda cagrilip dusurulen oda sayisi (Elyra kirginligi).</summary>
    public int fallStreak;
    /// <summary>Art arda hic bitirilecek dusman birakilmayan oda (Lilith "Beni sus diye mi getirdin?").</summary>
    public int idleFinisherStreak;

    public BondTier Tier { get { return (BondTier)tier; } }
    public bool Grudging { get { return !string.IsNullOrEmpty(grudge); } }

    public void Ensure()
    {
        if (memories == null) memories = new List<NpcMemory>();
        if (pending == null) pending = new List<string>();
        if (seen == null) seen = new List<string>();
        if (promises == null) promises = new List<string>();
        if (fallDays == null) fallDays = new List<int>();
        if (grudge == null) grudge = "";
        if (lastCasual == null) lastCasual = "";
        memories.RemoveAll(m => m == null || string.IsNullOrEmpty(m.kind));
        pending.RemoveAll(string.IsNullOrEmpty);
        tier = Math.Max(0, Math.Min((int)BondTier.Baglilik, tier));
        path = Math.Max(0, Math.Min((int)BondPath.Romantizm, path));
        bond = Math.Max(0, Math.Min(IliskiRules.Threshold(BondTier.Baglilik), bond));
        questStep = Math.Max(0, Math.Min(3, questStep));
        romanceGrudgeCount = Math.Max(0, romanceGrudgeCount);
        if (companionXp < 0f || float.IsNaN(companionXp)) companionXp = 0f;
    }
}

/// <summary>
/// Iliski ve NPC hikaye kaydi (SaveData.iliski; eklemeli alan, eski kayitta bos kurulur: her NPC Yabanci ve 0). Ensure idempotent.
/// </summary>
[Serializable]
public class IliskiSaveState
{
    /// <summary>
    /// 2: NpcBondState.romanceGrudgeCount tutulur (K42). Kayitta 1 gorulurse Ensure sayaci kayittaki kanittan bir kez
    /// turetir. Yeni kayit dogrudan guncel surumle kurulur (turetilecek gecmisi yoktur).
    /// </summary>
    public const int CurrentSchema = 2;
    public int schema = CurrentSchema;
    public List<NpcBondState> npcs = new List<NpcBondState>();
    /// <summary>Olum gunleri (Ebe'nin yorgunlugu: son 3 gunde 6'dan cok olum).</summary>
    public List<int> deathDays = new List<int>();
    public int totalDeaths;
    /// <summary>Hikaye olay bayraklari (HikayeOlaylari): "sovalye-yenildi", "ad-soylendi", "emir-kagidi"...</summary>
    public List<string> flags = new List<string>();

    // ---- Ebe: Adsiz kayit ----
    /// <summary>Saniye aninda soylenen ad (3F); bos = henuz bilinmiyor.</summary>
    public string heroName = "";
    /// <summary>Adin kayda yazildigi gun (dayIndex); -1 = yazilmadi. Yaslanma bu gunde durur.</summary>
    public int nameWrittenDay = -1;
    /// <summary>Ad yazildiktan sonraki ilk yeniden dogus sahnesi (bir kez) oynandi.</summary>
    public bool selfBirthSeen;
    /// <summary>Ebe'nin ilk beyaz sac gumusu icin son gorulen gorunum.</summary>
    public int ebeLookSeen;

    // ---- Silahtar: Pervaz ----
    /// <summary>0 karar yok, 1 eli ceker (Demirci +%5), 2 birakir (demir eldiven).</summary>
    public int doorframeChoice;
    /// <summary>Ayni gun zorlanan Uyandirma sayisi (Demirci kirginligi).</summary>
    public int forceAwakenDay = -1;
    public int forceAwakenCount;

    // ---- Ayaz: Dokuz Ay ----
    /// <summary>Egitim Alaninda acilan form sayisi (0-8).</summary>
    public int formsLearned;
    /// <summary>Hic vurulmadan art arda gecilen en uzun form serisi (barisma: 8).</summary>
    public int bestCleanStreak;

    // ---- Ozan: Son dize ----
    /// <summary>Geri gelen dize sayisi (0-5); her farkli boss yenilgisinde bir.</summary>
    public int versesRecovered;
    public List<string> verseBosses = new List<string>();
    /// <summary>
    /// Ozan gecerli sonla biten bir kosunun son boss odasinda bulundu (gorev adim 2; K43). Eski kayitta "kosunun herhangi
    /// bir odasinda cagrildi" anlamiyla true olabilir: hak korunur (IliskiRules.SeeEnding).
    /// </summary>
    public bool ozanReachedFinal;
    /// <summary>Gorulen sonlar ("Human|KillOther"...).</summary>
    public List<string> endingsSeen = new List<string>();
    /// <summary>
    /// Ozan'in son dizesinin anahtari: ilk gecerli gorev sonu (Ozan'in son boss odasinda bulundugu son); bos = yok. Bir kez
    /// yazilir, sonraki sonlar degistirmez (K43.2). Son dize, bes dize de geldiginde hazirdir (IliskiRules.FinalVerseReady).
    /// </summary>
    public string finalVerse = "";

    /// <summary>Etkin romantizm NPC kimligi (ayni anda tek); bos = yok.</summary>
    public string romance = "";

    public void Ensure()
    {
        if (npcs == null) npcs = new List<NpcBondState>();
        if (deathDays == null) deathDays = new List<int>();
        if (flags == null) flags = new List<string>();
        if (verseBosses == null) verseBosses = new List<string>();
        if (endingsSeen == null) endingsSeen = new List<string>();
        if (heroName == null) heroName = "";
        if (finalVerse == null) finalVerse = "";
        if (romance == null) romance = "";
        foreach (NpcBondState n in npcs) if (n != null) n.id = NpcIds.Migrate(n.id);
        romance = NpcIds.Migrate(romance);
        npcs.RemoveAll(n => n == null || !NpcIds.Known(n.id));
        // Tekrar eden kimlik: ilk kalir.
        var seenIds = new HashSet<string>();
        npcs.RemoveAll(n => !seenIds.Add(n.id));
        foreach (string id in NpcIds.All)
            if (!seenIds.Contains(id)) npcs.Add(new NpcBondState { id = id });
        foreach (NpcBondState n in npcs) n.Ensure();
        formsLearned = Math.Max(0, Math.Min(IliskiRules.FormCount, formsLearned));
        versesRecovered = Math.Max(0, Math.Min(IliskiRules.VerseCount, versesRecovered));
        doorframeChoice = Math.Max(0, Math.Min(2, doorframeChoice));
        if (deathDays.Count > 64) deathDays.RemoveRange(0, deathDays.Count - 64);
        if (!string.IsNullOrEmpty(romance) && !NpcIds.IsRomanceCandidate(romance)) romance = "";
        if (schema < CurrentSchema)
        {
            // K42: eski kayit romantik kirginlik sayacini tutmuyordu. Suren romantizmde sayac yalniz kayittaki kanittan
            // (kalici kirginlik ve kademe anilari) turetilir; kanitlanamayan gecmis sayilmaz. Bitmis romantizme, yola ve
            // ayrilik bayragina dokunulmaz.
            foreach (NpcBondState n in npcs)
                if (n.path == (int)BondPath.Romantizm && !HasFlag(IliskiRules.RomanceEndedFlag + n.id))
                    n.romanceGrudgeCount = Math.Max(n.romanceGrudgeCount, IliskiRules.ProvenRomanceGrudges(n));
            schema = CurrentSchema;
        }
    }

    public NpcBondState Get(string id)
    {
        if (npcs == null) Ensure();
        for (int i = 0; i < npcs.Count; i++) if (npcs[i].id == id) return npcs[i];
        if (!NpcIds.Known(id)) return null;
        var n = new NpcBondState { id = id };
        n.Ensure();
        npcs.Add(n);
        return n;
    }

    public bool HasFlag(string f) { return flags != null && flags.Contains(f); }

    /// <summary>Bayragi koyar; yeni koyulduysa true.</summary>
    public bool SetFlag(string f)
    {
        if (string.IsNullOrEmpty(f)) return false;
        if (flags == null) flags = new List<string>();
        if (flags.Contains(f)) return false;
        flags.Add(f);
        return true;
    }
}
