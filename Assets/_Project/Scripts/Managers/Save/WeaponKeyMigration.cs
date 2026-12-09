using System;
using System.Collections.Generic;

/// <summary>
/// K22 gocunun kayitta biraktigi iz (SaveData.weaponKeyMigration; eklemeli alan, eski kayitta bos).
///  - report: gocun yaptiklari, okunabilir satirlar (cakisma, birlesen sahiplik, tanınmayan anahtar).
///  - unknownKeys: hicbir silaha cozulemeyen anahtarlar. Bunlar YERINDE birakilir; burada yalniz listelenir.
///  - archived*: ayni silaha dusen ikinci (kaybeden) satirlar. Silinmez; okuma yollari bu listeleri gormez.
/// </summary>
[Serializable]
public class WeaponKeyMigrationState
{
    /// <summary>Gocun calistigi kaydin eski surumu (0 = goc hic calismadi, kayit v4 olarak dogdu).</summary>
    public int migratedFromVersion;
    public List<string> report = new List<string>();
    public List<string> unknownKeys = new List<string>();
    public List<WeaponUpgradeEntry> archivedUpgrades = new List<WeaponUpgradeEntry>();
    public List<WeaponSpecializationEntry> archivedSpecializations = new List<WeaponSpecializationEntry>();
    public List<WeaponProgressionEntry> archivedProgression = new List<WeaponProgressionEntry>();

    public void Ensure()
    {
        if (report == null) report = new List<string>();
        if (unknownKeys == null) unknownKeys = new List<string>();
        if (archivedUpgrades == null) archivedUpgrades = new List<WeaponUpgradeEntry>();
        if (archivedSpecializations == null) archivedSpecializations = new List<WeaponSpecializationEntry>();
        if (archivedProgression == null) archivedProgression = new List<WeaponProgressionEntry>();
    }
}

/// <summary>
/// K22 surum gecisi v3 -> v4 (saf C#; SaveMigrations.ApplyUpTo cagirir). Silah kayit anahtarlarini ic addan kalici
/// kimlige (WeaponIds) cevirir: sahiplik, kusanilan silah, yukseltme seviyeleri, eski uzmanlasma, ilerleme satirlari
/// (nadirlik, yemin, eski yemin, basarisizlik sayaci) ve TempoPedia silah bayraklari ("weapon:&lt;anahtar&gt;").
///
/// Kurallar (kaynak kod incelemesi K22):
///  - Bilinen ad/alias kimligine cevrilir (WeaponKeyResolver). Bilinmeyen anahtar oldugu gibi yerinde kalir ve raporlanir.
///  - Ayni kimlige dusen birden cok eski anahtar CAKISMADIR, alanlar karistirilmaz: "en ileri kayit" butun olarak
///    korunur (once etkin nadirlik, sonra seviye; esitlikte zaten kimlikle yazilmis satir, sonra kayittaki ilk sira).
///    Kaybeden satirlar silinmez, weaponKeyMigration.archived* listelerine alinir ve rapor satiri yazilir.
///    Tek istisna bos alan: korunan satirin yemini/eski yemini/uzmanlasma secimi bossa ayni silahin kaybeden satirindaki
///    secim tasinir (ayni silahin oyuncu secimi; yeni yemin uydurulmaz). Iki farkli secim varsa korunanin secimi kalir.
///  - Sahiplik bir kumedir: ayni silaha dusen iki ad tek kimlik olur (kayip yok), rapor satiri yazilir.
///  - Yemin kimlikleri (oathId, legacyOathId) silah anahtari degildir; degerlerine dokunulmaz.
///  - Tekrar calistirilabilir: ikinci calisma hicbir seyi degistirmez (anahtarlar zaten kimlik, rapor tekrar yazilmaz).
/// </summary>
public static class WeaponKeyMigration
{
    public const int Version = 4;
    private const string WeaponFlagPrefix = "weapon:"; // PediaRules.WeaponFlag ile ayni

    public static List<string> Migrate(SaveData d)
    {
        List<string> notices = new List<string>();
        if (d == null) return notices;
        d.EnsureProgressionState();
        WeaponKeyMigrationState st = d.weaponKeyMigration;
        if (st.migratedFromVersion == 0 && d.saveVersion > 0 && d.saveVersion < Version)
            st.migratedFromVersion = d.saveVersion;

        Counter c = new Counter();
        Dictionary<string, string> winners = PickWinners(d);

        MigrateUpgrades(d, st, winners, c);
        MigrateProgression(d, st, winners, c);
        MigrateSpecializations(d, st, winners, c);
        MigrateOwnership(d, st, c);

        string eq = d.equippedWeaponName;
        if (!string.IsNullOrEmpty(eq))
        {
            NoteUnknown(st, eq, "kusanilan", c);
            string key = WeaponKeyResolver.Resolve(eq);
            if (key != eq) { d.equippedWeaponName = key; c.renamed++; }
        }

        MigratePediaFlags(d, st, c);

        if (c.renamed > 0 || c.conflicts > 0 || c.unknownNew > 0 || c.merged > 0)
            st.report.Add("v" + (st.migratedFromVersion > 0 ? st.migratedFromVersion : d.saveVersion) + " -> v" + Version + ": "
                + c.renamed + " anahtar kimlige cevrildi, " + c.merged + " sahiplik birlesti, " + c.conflicts + " cakisma (kenara alindi), "
                + c.unknownNew + " taninmayan anahtar yerinde birakildi.");
        if (c.conflicts > 0)
            notices.Add("Silah kaydında aynı silaha ait birden çok satır bulundu: en ileri olanı kullanılıyor, öteki silinmeden saklandı.");
        return notices;
    }

    private sealed class Counter
    {
        public int renamed, conflicts, unknownNew, merged;
    }

    // ───────────────────────── kazanan eski anahtar ─────────────────────────

    /// <summary>Kimlik -> korunacak eski anahtar (o kimlige dusen anahtarlar arasindan en ileri olan).</summary>
    private static Dictionary<string, string> PickWinners(SaveData d)
    {
        var order = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Add(string raw) { if (!string.IsNullOrEmpty(raw) && seen.Add(raw)) order.Add(raw); }
        foreach (WeaponUpgradeEntry e in d.weaponUpgrades) if (e != null) Add(e.weaponName);
        foreach (WeaponProgressionEntry e in d.weaponProgressionState.entries) if (e != null) Add(e.weaponName);
        foreach (WeaponSpecializationEntry e in d.weaponSpecializations) if (e != null) Add(e.weaponName);

        var winners = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < order.Count; i++)
        {
            string raw = order[i];
            string id = WeaponKeyResolver.Resolve(raw);
            if (!winners.TryGetValue(id, out string best)) { winners[id] = raw; continue; }
            if (Compare(d, raw, best, id) > 0) winners[id] = raw;
        }
        return winners;
    }

    /// <summary>a, b'den ilerideyse &gt; 0. Esitlikte kimlikle yazilmis satir one gecer; yine esitse 0 (ilk sira kalir).</summary>
    private static int Compare(SaveData d, string a, string b, string id)
    {
        int la = RawLevel(d, a), lb = RawLevel(d, b);
        int r = EffectiveRarity(d, a, la).CompareTo(EffectiveRarity(d, b, lb));
        if (r != 0) return r;
        if (la != lb) return la.CompareTo(lb);
        bool ia = a == id, ib = b == id;
        return ia == ib ? 0 : (ia ? 1 : -1);
    }

    private static int RawLevel(SaveData d, string raw)
    {
        int level = 0;
        foreach (WeaponUpgradeEntry e in d.weaponUpgrades)
            if (e != null && e.weaponName == raw) level = Math.Max(level, e.upgradeLevel);
        return level;
    }

    private static WeaponRarity EffectiveRarity(SaveData d, string raw, int level)
    {
        WeaponRarity best = WeaponRarity.Normal;
        bool any = false;
        foreach (WeaponProgressionEntry e in d.weaponProgressionState.entries)
        {
            if (e == null || e.weaponName != raw || string.IsNullOrEmpty(e.rarity)) continue;
            WeaponRarity r = WeaponRarityRules.Parse(e.rarity);
            if (!any || r > best) best = r;
            any = true;
        }
        return any ? best : WeaponRarityRules.FromLegacyLevel(level);
    }

    // ───────────────────────── satir listeleri ─────────────────────────

    private static void MigrateUpgrades(SaveData d, WeaponKeyMigrationState st, Dictionary<string, string> winners, Counter c)
    {
        List<WeaponUpgradeEntry> list = d.weaponUpgrades;
        var keeper = new Dictionary<string, WeaponUpgradeEntry>(StringComparer.Ordinal);
        foreach (WeaponUpgradeEntry e in list)
        {
            if (e == null || string.IsNullOrEmpty(e.weaponName)) continue;
            string id = WeaponKeyResolver.Resolve(e.weaponName);
            if (!keeper.TryGetValue(id, out WeaponUpgradeEntry k) || Better(e.weaponName, k.weaponName, winners[id], e.upgradeLevel, k.upgradeLevel))
                keeper[id] = e;
        }

        var result = new List<WeaponUpgradeEntry>(list.Count);
        foreach (WeaponUpgradeEntry e in list)
        {
            if (e == null || string.IsNullOrEmpty(e.weaponName)) { result.Add(e); continue; }
            string id = WeaponKeyResolver.Resolve(e.weaponName);
            WeaponUpgradeEntry k = keeper[id];
            if (e != k)
            {
                st.archivedUpgrades.Add(e);
                st.report.Add("cakisma " + id + ": seviye satiri '" + e.weaponName + "' (+" + e.upgradeLevel + ") kenara alindi, korunan '"
                    + k.weaponName + "' (+" + k.upgradeLevel + ").");
                c.conflicts++;
                continue;
            }
            NoteUnknown(st, e.weaponName, "seviye", c);
            if (e.weaponName != id) { e.weaponName = id; c.renamed++; }
            result.Add(e);
        }
        d.weaponUpgrades = result;
    }

    private static void MigrateProgression(SaveData d, WeaponKeyMigrationState st, Dictionary<string, string> winners, Counter c)
    {
        List<WeaponProgressionEntry> list = d.weaponProgressionState.entries;
        var keeper = new Dictionary<string, WeaponProgressionEntry>(StringComparer.Ordinal);
        foreach (WeaponProgressionEntry e in list)
        {
            if (e == null || string.IsNullOrEmpty(e.weaponName)) continue;
            string id = WeaponKeyResolver.Resolve(e.weaponName);
            if (!keeper.TryGetValue(id, out WeaponProgressionEntry k) || Better(e.weaponName, k.weaponName, winners[id], Progress(e), Progress(k)))
                keeper[id] = e;
        }

        var result = new List<WeaponProgressionEntry>(list.Count);
        foreach (WeaponProgressionEntry e in list)
        {
            if (e == null || string.IsNullOrEmpty(e.weaponName)) { result.Add(e); continue; }
            string id = WeaponKeyResolver.Resolve(e.weaponName);
            WeaponProgressionEntry k = keeper[id];
            if (e != k)
            {
                // Bos secim ayni silahin kaybeden satirindan tamamlanir; farkli secim varsa korunanin secimi kalir.
                if (string.IsNullOrEmpty(k.oathId) && !string.IsNullOrEmpty(e.oathId))
                {
                    k.oathId = e.oathId;
                    st.report.Add("cakisma " + id + ": korunan satirda yemin yoktu, '" + e.weaponName + "' satirindaki yemin '" + e.oathId + "' tasindi.");
                }
                else if (!string.IsNullOrEmpty(e.oathId) && e.oathId != k.oathId)
                    st.report.Add("cakisma " + id + ": yemin '" + e.oathId + "' ('" + e.weaponName + "') yerine korunan '" + k.oathId + "' gecerli; oteki arsivde.");
                if (string.IsNullOrEmpty(k.legacyOathId) && !string.IsNullOrEmpty(e.legacyOathId))
                {
                    k.legacyOathId = e.legacyOathId;
                    st.report.Add("cakisma " + id + ": eski yemin '" + e.legacyOathId + "' '" + e.weaponName + "' satirindan tasindi.");
                }
                st.archivedProgression.Add(e);
                st.report.Add("cakisma " + id + ": ilerleme satiri '" + e.weaponName + "' (" + Describe(e) + ") kenara alindi, korunan '"
                    + k.weaponName + "' (" + Describe(k) + ").");
                c.conflicts++;
                continue;
            }
            NoteUnknown(st, e.weaponName, "ilerleme", c);
            if (e.weaponName != id) { e.weaponName = id; c.renamed++; }
            result.Add(e);
        }
        d.weaponProgressionState.entries = result;
    }

    private static void MigrateSpecializations(SaveData d, WeaponKeyMigrationState st, Dictionary<string, string> winners, Counter c)
    {
        List<WeaponSpecializationEntry> list = d.weaponSpecializations;
        var keeper = new Dictionary<string, WeaponSpecializationEntry>(StringComparer.Ordinal);
        foreach (WeaponSpecializationEntry e in list)
        {
            if (e == null || string.IsNullOrEmpty(e.weaponName)) continue;
            string id = WeaponKeyResolver.Resolve(e.weaponName);
            int has = string.IsNullOrEmpty(e.specializationChoiceId) ? 0 : 1;
            if (!keeper.TryGetValue(id, out WeaponSpecializationEntry k)
                || Better(e.weaponName, k.weaponName, winners[id], has, string.IsNullOrEmpty(k.specializationChoiceId) ? 0 : 1))
                keeper[id] = e;
        }

        var result = new List<WeaponSpecializationEntry>(list.Count);
        foreach (WeaponSpecializationEntry e in list)
        {
            if (e == null || string.IsNullOrEmpty(e.weaponName)) { result.Add(e); continue; }
            string id = WeaponKeyResolver.Resolve(e.weaponName);
            WeaponSpecializationEntry k = keeper[id];
            if (e != k)
            {
                if (string.IsNullOrEmpty(k.specializationChoiceId) && !string.IsNullOrEmpty(e.specializationChoiceId))
                {
                    k.specializationChoiceId = e.specializationChoiceId;
                    st.report.Add("cakisma " + id + ": uzmanlasma secimi '" + e.specializationChoiceId + "' '" + e.weaponName + "' satirindan tasindi.");
                }
                st.archivedSpecializations.Add(e);
                st.report.Add("cakisma " + id + ": uzmanlasma satiri '" + e.weaponName + "' (" + e.specializationChoiceId + ") kenara alindi, korunan '"
                    + k.weaponName + "' (" + k.specializationChoiceId + ").");
                c.conflicts++;
                continue;
            }
            NoteUnknown(st, e.weaponName, "uzmanlasma", c);
            if (e.weaponName != id) { e.weaponName = id; c.renamed++; }
            result.Add(e);
        }
        d.weaponSpecializations = result;
    }

    /// <summary>Sahiplik: anahtarlar kimlige; ayni silaha dusen ikinci ad tek satira iner (kume; kayip yok). Bos satira dokunulmaz.</summary>
    private static void MigrateOwnership(SaveData d, WeaponKeyMigrationState st, Counter c)
    {
        var result = new List<string>(d.unlockedWeapons.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string raw in d.unlockedWeapons)
        {
            if (string.IsNullOrEmpty(raw)) { result.Add(raw); continue; }
            NoteUnknown(st, raw, "sahiplik", c);
            string id = WeaponKeyResolver.Resolve(raw);
            if (!seen.Add(id))
            {
                st.report.Add("sahiplik " + id + ": '" + raw + "' ayni silah, tek satira indi.");
                c.merged++;
                continue;
            }
            if (raw != id) c.renamed++;
            result.Add(id);
        }
        d.unlockedWeapons = result;
    }

    private static void MigratePediaFlags(SaveData d, WeaponKeyMigrationState st, Counter c)
    {
        if (d.pedia == null || d.pedia.flags == null) return;
        var result = new List<string>(d.pedia.flags.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string flag in d.pedia.flags)
        {
            if (flag == null || !flag.StartsWith(WeaponFlagPrefix, StringComparison.Ordinal)) { result.Add(flag); continue; }
            string raw = flag.Substring(WeaponFlagPrefix.Length);
            NoteUnknown(st, raw, "defter", c);
            string next = WeaponFlagPrefix + WeaponKeyResolver.Resolve(raw);
            if (!seen.Add(next)) continue; // ayni silahin ikinci bayragi: ayni anlam, tek bayrak
            if (next != flag) c.renamed++;
            result.Add(next);
        }
        d.pedia.flags = result;
    }

    // ───────────────────────── yardimcilar ─────────────────────────

    /// <summary>Aday mevcut korunandan iyi mi: once kazanan eski anahtar, sonra olcu (buyuk iyi); esitlikte ilk sira kalir.</summary>
    private static bool Better(string candRaw, string keptRaw, string winnerRaw, int candMetric, int keptMetric)
    {
        bool cw = candRaw == winnerRaw, kw = keptRaw == winnerRaw;
        if (cw != kw) return cw;
        return candMetric > keptMetric;
    }

    private static int Progress(WeaponProgressionEntry e)
    {
        int rarity = string.IsNullOrEmpty(e.rarity) ? (int)WeaponRarityRules.FromLegacyLevel(e.highestUpgradeLevel) : (int)WeaponRarityRules.Parse(e.rarity);
        return rarity * 100 + e.highestUpgradeLevel;
    }

    private static string Describe(WeaponProgressionEntry e)
    {
        return "nadirlik " + (string.IsNullOrEmpty(e.rarity) ? "-" : e.rarity) + ", en yuksek +" + e.highestUpgradeLevel + ", yemin "
            + (string.IsNullOrEmpty(e.oathId) ? "-" : e.oathId) + ", basarisizlik " + e.failureCount;
    }

    private static void NoteUnknown(WeaponKeyMigrationState st, string raw, string where, Counter c)
    {
        if (string.IsNullOrEmpty(raw) || WeaponKeyResolver.TryResolve(raw, out _)) return;
        if (st.unknownKeys.Contains(raw)) return;
        st.unknownKeys.Add(raw);
        st.report.Add("taninmayan anahtar '" + raw + "' (" + where + ") yerinde birakildi.");
        c.unknownNew++;
    }
}
