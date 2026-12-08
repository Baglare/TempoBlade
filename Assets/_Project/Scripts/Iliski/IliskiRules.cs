using System;
using System.Collections.Generic;

/// <summary>Ani turleri (NpcMemory.kind). Kademe kapilari bunlara bakar.</summary>
public static class MemoryKinds
{
    public const string Tanisma = "tanisma";
    public const string Koruma = "koruma";
    public const string Kurtardi = "kurtardi";
    public const string Gorev1 = "gorev1";
    public const string Gorev2 = "gorev2";
    public const string Gorev3 = "gorev3";
    public const string Fedakar = "fedakar";
    public const string SeninIcinDustu = "senin-icin-dustu";
    public const string AgirAn = "agir-an";
    public const string Dustu = "dustu";
    public const string BirlikteDustuk = "birlikte-dustuk";
    public const string Borc = "borc";
    public const string Kirginlik = "kirginlik";
    public const string Barisma = "barisma";
    public const string Kademe = "kademe";
    public const string SarkimSeniGordu = "sarkim-seni-gordu";
}

/// <summary>
/// Iliski sistemi kurallari (saf C#; iliski-sistemi.md, yazi-masasi-2.md §1). Dort ilke: puan kapiyi acmaz ani acar;
/// savas iliskiyi etkiler, iliski savasi etkilemez (tek istisna Demirci bonusu, silah gelistirmede); NPC anilari hatirlar;
/// bag zamanla erimez, yalniz kirginlik geri goturur.
/// </summary>
public static class IliskiRules
{
    public const int MemoryCap = 24;
    public const int FormCount = 8;
    public const int VerseCount = 5;
    /// <summary>Demirci bonusu (kullanici karari 2026-12-05): Silahtar eli cekerse silah gelistirme basarisina +%5.</summary>
    public const float SmithBonus = 0.05f;

    // Soz kaynagi (§4)
    public const int BondDaily = 1;
    public const int BondSilverGood = 3;
    public const int BondSilverBad = -2;
    public const int BondQuestStep = 8;
    public const int BondPromiseKept = 5;
    public const int BondGift = 3;
    // Savas kaynagi (§5)
    public const int BondCall = 1;
    public const int BondRoomTogether = 1;
    public const int BondGuard = 2;
    public const int BondGuardCritical = 3;
    public const int BondSaved = 3;
    public const int BondSacrifice = 10;
    public const int BondFellForYou = 5;

    // Ebe (yazi-masasi-2 §1.1)
    // Pencere 10 gun (kaynak kod incelemesi K38; kullanici karari 2026-12-08): gun basina en cok bir olum kaydedildigi
    // icin 3 gunluk pencerede 6'dan cok olum mumkun degildi, yorgunluk sahnesi hic tetiklenmiyordu.
    public const int EbeTiredWindowDays = 10;
    public const int EbeTiredDeaths = 6;

    public static int Threshold(BondTier t)
    {
        switch (t)
        {
            case BondTier.Tanidik: return 10;
            case BondTier.Guven: return 30;
            case BondTier.Yakinlik: return 60;
            case BondTier.Baglilik: return 100;
            default: return 0;
        }
    }

    public static string TierKey(BondTier t)
    {
        switch (t)
        {
            case BondTier.Tanidik: return "tanidik";
            case BondTier.Guven: return "guven";
            case BondTier.Yakinlik: return "yakinlik";
            case BondTier.Baglilik: return "baglilik";
            default: return "yabanci";
        }
    }

    public static bool TryParseTier(string key, out BondTier tier)
    {
        for (int i = 0; i <= (int)BondTier.Baglilik; i++)
            if (TierKey((BondTier)i) == key) { tier = (BondTier)i; return true; }
        tier = BondTier.Yabanci;
        return false;
    }

    /// <summary>Bagin su anki tavani: bir sonraki kademenin esigi (Baglilik'ta 100). Fazlasi tasmaz, birikmez.</summary>
    public static int Cap(NpcBondState s)
    {
        if (s == null) return 0;
        return s.tier >= (int)BondTier.Baglilik ? Threshold(BondTier.Baglilik) : Threshold((BondTier)(s.tier + 1));
    }

    /// <summary>Bag ekler; kirginlik varken artis gelmez (dusus gelir). Uygulanan farki doner.</summary>
    public static int AddBond(NpcBondState s, int amount)
    {
        if (s == null || amount == 0) return 0;
        if (amount > 0 && s.Grudging) return 0;
        int before = s.bond;
        int floor = Threshold(s.Tier); // kademe esiginin altina dusmez: kademe geri gitmez (yalniz kirginlik dondurur)
        s.bond = Math.Max(floor, Math.Min(Cap(s), s.bond + amount));
        return s.bond - before;
    }

    // ---------------------------------------------------------------- anilar

    public static NpcMemory Remember(NpcBondState s, string kind, int day, string enemy = "", string room = "", string context = "", bool permanent = false)
    {
        if (s == null || string.IsNullOrEmpty(kind)) return null;
        var m = new NpcMemory { kind = kind, day = day, enemy = enemy ?? "", room = room ?? "", context = context ?? "", permanent = permanent };
        s.memories.Add(m);
        // Son 24 kalici olmayan ani tutulur; kademe anilari hep kalir. Kapi anilarinin (GateKinds) her turunden en yenisi
        // siniri assa da dusmez: kapiyi acacak ani, kademe sahnesi oynanip kalici olana dek budanmamali (K41).
        int transient = 0, keptGates = 0;
        for (int i = s.memories.Count - 1; i >= 0; i--)
        {
            if (s.memories[i].permanent) continue;
            transient++;
            int gate = Array.IndexOf(GateKinds, s.memories[i].kind);
            bool newestOfGate = gate >= 0 && (keptGates & (1 << gate)) == 0;
            if (newestOfGate) keptGates |= 1 << gate;
            if (transient > MemoryCap && !newestOfGate) s.memories.RemoveAt(i);
        }
        return m;
    }

    /// <summary>
    /// Kademe kapilarinin baktigi (GateMet) ya da kademe sahnesinde kalicilastirilan (Pin) gecici ani turleri. Fedakar
    /// zaten kalici yazilir. Budama bunlarin her turunden en yeni kaydi korur; kayit bicimi degismez.
    /// </summary>
    public static readonly string[] GateKinds =
    {
        MemoryKinds.Tanisma, MemoryKinds.Koruma, MemoryKinds.Kurtardi, MemoryKinds.SeninIcinDustu, MemoryKinds.AgirAn,
        MemoryKinds.Gorev1, MemoryKinds.Gorev2,
    };

    public static bool HasMemory(NpcBondState s, string kind)
    {
        if (s == null) return false;
        for (int i = 0; i < s.memories.Count; i++) if (s.memories[i].kind == kind) return true;
        return false;
    }

    /// <summary>Bu turden anilarin sayisi (kalici ya da degil).</summary>
    public static int CountMemories(NpcBondState s, string kind)
    {
        int c = 0;
        if (s != null) for (int i = 0; i < s.memories.Count; i++) if (s.memories[i].kind == kind) c++;
        return c;
    }

    /// <summary>Bu anidan bir tane kademe icin kalici yapar (kapiyi acan ani silinmesin).</summary>
    private static void Pin(NpcBondState s, string kind)
    {
        for (int i = s.memories.Count - 1; i >= 0; i--)
            if (s.memories[i].kind == kind) { s.memories[i].permanent = true; return; }
    }

    // ---------------------------------------------------------------- kademe kapilari (§3)

    /// <summary>Bir sonraki kademe icin gereken ani yasandi mi (bag esigi ayrica).</summary>
    public static bool GateMet(NpcBondState s, out string gateMemory)
    {
        gateMemory = null;
        if (s == null || s.tier >= (int)BondTier.Baglilik) return false;
        bool companion = NpcIds.IsCompanion(s.id);
        switch ((BondTier)(s.tier + 1))
        {
            case BondTier.Tanidik:
                gateMemory = MemoryKinds.Tanisma;
                return HasMemory(s, MemoryKinds.Tanisma);
            case BondTier.Guven:
                if (companion)
                {
                    if (HasMemory(s, MemoryKinds.Koruma)) { gateMemory = MemoryKinds.Koruma; return true; }
                    if (HasMemory(s, MemoryKinds.Kurtardi)) { gateMemory = MemoryKinds.Kurtardi; return true; }
                    return false;
                }
                gateMemory = MemoryKinds.Gorev1;
                return s.questStep >= 1;
            case BondTier.Yakinlik:
                if (s.questStep < 2) return false;
                foreach (string k in new[] { MemoryKinds.Fedakar, MemoryKinds.SeninIcinDustu, MemoryKinds.AgirAn })
                    if (HasMemory(s, k)) { gateMemory = k; return true; }
                return false;
            case BondTier.Baglilik:
                // Baglilik sahnesi kisisel gorevin son adimidir (ad yazilir, el cekilir, harita acilir...): ikinci adim ve
                // son adimin hazir olmasi yeter.
                gateMemory = MemoryKinds.Gorev2;
                return s.questStep >= 3 || (s.questStep >= 2 && s.finaleReady);
        }
        return false;
    }

    /// <summary>Kademe sahnesi acilabilir: bag esikte, kapi anisi var, kirginlik yok.</summary>
    public static bool TierReady(NpcBondState s)
    {
        if (s == null || s.tier >= (int)BondTier.Baglilik || s.Grudging) return false;
        return s.bond >= Threshold((BondTier)(s.tier + 1)) && GateMet(s, out _);
    }

    public static string TierSceneId(BondTier next) { return "altin:" + TierKey(next); }

    /// <summary>Hazirsa siradaki kademe altin sahnesini bekleyenlere koyar. Konduysa sahne kimligi, yoksa null.</summary>
    public static string QueueTierSceneIfReady(NpcBondState s)
    {
        if (!TierReady(s)) return null;
        string id = TierSceneId((BondTier)(s.tier + 1));
        return Queue(s, id) ? id : null;
    }

    /// <summary>Kademe altin sahnesi oynandi: kademe ilerler, kapiyi acan ani kalici olur.</summary>
    public static bool CompleteTierScene(NpcBondState s, int day)
    {
        if (!TierReady(s)) return false;
        GateMet(s, out string gate);
        if (gate != null) Pin(s, gate);
        s.tier++;
        Remember(s, MemoryKinds.Kademe, day, context: TierKey(s.Tier), permanent: true);
        return true;
    }

    // ---------------------------------------------------------------- bekleyen konusmalar (§9)

    public static bool IsGold(string id) { return id != null && id.StartsWith("altin:", StringComparison.Ordinal); }
    public static bool IsSilver(string id) { return id != null && id.StartsWith("gumus:", StringComparison.Ordinal); }

    /// <summary>Gumus/altin konusmayi siraya koyar (her biri bir kez). Konduysa true.</summary>
    public static bool Queue(NpcBondState s, string id)
    {
        if (s == null || string.IsNullOrEmpty(id)) return false;
        if (s.seen.Contains(id) || s.pending.Contains(id)) return false;
        s.pending.Add(id);
        return true;
    }

    /// <summary>
    /// Siradaki konusma: once altin, sonra gumus, en yeni olay once. Kirginlik varken yalniz kirginlik/barisma konusmalari ve
    /// gumusler; kademe sahnesi acilmaz. Yoksa null (gundelik havuz).
    /// </summary>
    public static string NextPending(NpcBondState s)
    {
        if (s == null || s.pending.Count == 0) return null;
        for (int i = s.pending.Count - 1; i >= 0; i--)
        {
            string id = s.pending[i];
            if (!IsGold(id)) continue;
            if (s.Grudging && id.StartsWith("altin:", StringComparison.Ordinal) && TryParseTier(id.Substring(6), out _)) continue;
            return id;
        }
        for (int i = s.pending.Count - 1; i >= 0; i--)
            if (IsSilver(s.pending[i])) return s.pending[i];
        return null;
    }

    public static void MarkSeen(NpcBondState s, string id)
    {
        if (s == null || string.IsNullOrEmpty(id)) return;
        s.pending.Remove(id);
        if (!s.seen.Contains(id)) s.seen.Add(id);
    }

    // ---------------------------------------------------------------- gundelik (§4)

    /// <summary>Gunde bir gundelik konusma bag verir (kirginlik yoksa). Bag verdiyse true.</summary>
    public static bool TryDailyTalk(NpcBondState s, int day)
    {
        if (s == null || s.lastDailyDay == day) return false;
        s.lastDailyDay = day;
        return AddBond(s, BondDaily) > 0;
    }

    // ---------------------------------------------------------------- kirginlik ve barisma (§7)

    public const string GrudgeSilverPrefix = "gumus:kirgin:";
    public const string ReconcileGold = "altin:barisma";

    /// <summary>
    /// Kirginlik baslatir. Ebe kirilmaz (yorulur). Zaten kirginsa yeni kirginlik baslamaz. Gumus konusma siraya girer.
    /// Her kirginlik ani olarak kalir ve omur boyu sayilir; romantik ayrilik sayaci yalniz romantizm surerken baslayan
    /// kirginlikla artar (K42, kullanici karari 2026-12-08): romantizm oncesinin kirginliklari ayriliga sayilmaz.
    /// </summary>
    public static bool StartGrudge(NpcBondState s, string reason, int day)
    {
        if (s == null || string.IsNullOrEmpty(reason) || s.id == NpcIds.Ebe || s.Grudging) return false;
        s.grudge = reason;
        s.grudgeCount++;
        if (s.path == (int)BondPath.Romantizm) s.romanceGrudgeCount++;
        s.grudgeDay = day;
        Remember(s, MemoryKinds.Kirginlik, day, context: reason, permanent: true);
        s.seen.Remove(GrudgeSilverPrefix + reason);
        Queue(s, GrudgeSilverPrefix + reason);
        // Bekleyen kademe sahnesi acilmaz (NextPending atlar); sira korunur.
        return true;
    }

    /// <summary>
    /// Barisma istegi yerine geldi: kirginlik biter, ani kalir, barisma altin sahnesi siraya girer. Romantizm surerken
    /// yasanan ikinci kirginligin barismasi ayrilik olur (iliski-sistemi §3.1 madde 8): romantizm kapanir, dostluk surer.
    /// Sayilan romantizm surerken BASLAYAN kirginliklardir (romanceGrudgeCount; K42). Ayrilik olduysa true doner (out).
    /// </summary>
    public static bool Forgive(IliskiSaveState all, NpcBondState s, int day, out bool breakup)
    {
        breakup = false;
        if (s == null || !s.Grudging) return false;
        string reason = s.grudge;
        s.grudge = "";
        s.pending.Remove(GrudgeSilverPrefix + reason);
        Remember(s, MemoryKinds.Barisma, day, context: reason, permanent: true);
        if (s.path == (int)BondPath.Romantizm && s.romanceGrudgeCount >= 2)
        {
            breakup = true;
            EndRomance(all, s);
            s.seen.Remove("altin:ayrilik");
            Queue(s, "altin:ayrilik");
        }
        else
        {
            s.seen.Remove(ReconcileGold);
            Queue(s, ReconcileGold);
        }
        return true;
    }

    /// <summary>
    /// Eski kayit gocu (K42): romantizm SIRASINDA basladigi kayittaki anilardan kanitlanabilen kirginlik sayisi. Romantizm
    /// yalniz Yakinlik altin sahnesinin ardindan kurulur; o sahnenin kalici kademe anisinin gunu romantizmin baslamis
    /// olabilecegi en erken gundur. O gunden SONRAKI gunlerde baslayan kirginliklar (kalici ani, gunuyle) sayilir. Ayni
    /// gunun kirginligi sahneden once de yasanmis olabilir: kanit sayilmaz. Kademe anisi yoksa baslangic bilinmez: 0.
    /// Omur boyu sayaci asmaz (eski kuralin ayiracagindan erken ayirmaz). Durumu degistirmez.
    /// </summary>
    public static int ProvenRomanceGrudges(NpcBondState s)
    {
        if (s == null || s.memories == null) return 0;
        string yakinlik = TierKey(BondTier.Yakinlik);
        int since = int.MaxValue;
        for (int i = 0; i < s.memories.Count; i++)
            if (s.memories[i].kind == MemoryKinds.Kademe && s.memories[i].context == yakinlik) since = Math.Min(since, s.memories[i].day);
        if (since == int.MaxValue) return 0;
        int proven = 0;
        for (int i = 0; i < s.memories.Count; i++)
            if (s.memories[i].kind == MemoryKinds.Kirginlik && s.memories[i].day > since) proven++;
        return Math.Min(proven, Math.Max(0, s.grudgeCount));
    }

    // ---------------------------------------------------------------- romantizm (§3, §3.1)

    /// <summary>Bitmis romantizmin bayrak on eki ("romantizm-bitti:elyra"): bir kez biten geri gelmez.</summary>
    public const string RomanceEndedFlag = "romantizm-bitti:";

    /// <summary>
    /// Bu NPC ile romantizm su an secilebilir mi (ChooseRomance'in kurali; durumu degistirmez). Konusma, secilemeyecek
    /// romantik secenegi bununla gizler: basari cevabi gosterilip iliski kurulmamis olmasin (K37).
    /// </summary>
    public static bool CanChooseRomance(IliskiSaveState all, NpcBondState s)
    {
        if (all == null || s == null || !NpcIds.IsRomanceCandidate(s.id)) return false;
        if (s.tier < (int)BondTier.Guven) return false; // Yakinlik altin sahnesinde (Guven -> Yakinlik) sorulur
        if (!string.IsNullOrEmpty(all.romance) && all.romance != s.id) return false;
        return !all.HasFlag(RomanceEndedFlag + s.id); // bir kez bitirilen geri gelmez
    }

    /// <summary>Romantizm yalniz iki adayda, Yakinlik'ta ve ayni anda tek. Secildiyse true; obur adaya gumus siraya girer.</summary>
    public static bool ChooseRomance(IliskiSaveState all, NpcBondState s)
    {
        if (!CanChooseRomance(all, s)) return false;
        s.path = (int)BondPath.Romantizm;
        all.romance = s.id;
        string other = s.id == NpcIds.Elyra ? NpcIds.Lilith : NpcIds.Elyra;
        Queue(all.Get(other), "gumus:romantizm-" + s.id);
        return true;
    }

    public static void ChooseFriendship(NpcBondState s)
    {
        if (s != null && s.path == (int)BondPath.Belirsiz) s.path = (int)BondPath.Dostluk;
    }

    /// <summary>Romantizm biter (oyuncu ya da ikinci kirginlik): dostluk surer, geri alinamaz.</summary>
    public static void EndRomance(IliskiSaveState all, NpcBondState s)
    {
        if (all == null || s == null) return;
        if (s.path == (int)BondPath.Romantizm) s.path = (int)BondPath.Dostluk;
        if (all.romance == s.id) all.romance = "";
        all.SetFlag(RomanceEndedFlag + s.id);
    }

    // ---------------------------------------------------------------- Ebe

    /// <summary>Oyuncunun gordugu gun (1'den baslar).</summary>
    public static int DisplayDay(int dayIndex) { return Math.Max(0, dayIndex) + 1; }

    /// <summary>
    /// Ebe'nin Hub gorunumu: 0 (gun 1-10), 1 (11-30), 2 (31+). Ad kayda yazildiysa yaslanma o gunde durur. Oyun gucune dokunmaz.
    /// </summary>
    public static int EbeLook(int dayIndex, int nameWrittenDay)
    {
        int d = nameWrittenDay >= 0 ? Math.Min(dayIndex, nameWrittenDay) : dayIndex;
        int day = DisplayDay(d);
        return day <= 10 ? 0 : day <= 30 ? 1 : 2;
    }

    /// <summary>Ebe yorgun: son EbeTiredWindowDays gunde (bugun dahil) EbeTiredDeaths'ten cok olum.</summary>
    public static bool EbeTired(IList<int> deathDays, int dayIndex)
    {
        if (deathDays == null) return false;
        int c = 0;
        for (int i = 0; i < deathDays.Count; i++)
            if (deathDays[i] > dayIndex - EbeTiredWindowDays && deathDays[i] <= dayIndex) c++;
        return c > EbeTiredDeaths;
    }

    /// <summary>Olum kaydi (gun = olumun oldugu gun). Ebe gumuslerinin tetiklerini doner: ilk olum, 10. olum.</summary>
    public static List<string> RecordDeath(IliskiSaveState all, int deathDay)
    {
        var silvers = new List<string>();
        if (all == null) return silvers;
        all.deathDays.Add(deathDay);
        if (all.deathDays.Count > 64) all.deathDays.RemoveAt(0);
        all.totalDeaths++;
        if (all.totalDeaths == 1) silvers.Add("gumus:ilk-olum");
        if (all.totalDeaths == 10) silvers.Add("gumus:olum-10");
        return silvers;
    }

    /// <summary>Ad kayda yazilir (Adsiz kayit adim 3): bir sonraki yeniden dogus bir kez degisir, yaslanma durur.</summary>
    public static bool WriteName(IliskiSaveState all, int dayIndex)
    {
        if (all == null || string.IsNullOrEmpty(all.heroName) || all.nameWrittenDay >= 0) return false;
        all.nameWrittenDay = Math.Max(0, dayIndex);
        NpcBondState ebe = all.Get(NpcIds.Ebe);
        ebe.questStep = Math.Max(ebe.questStep, 3);
        return true;
    }

    /// <summary>Yeniden dogus sahnesi: "tutuldu" (olagan), "kendin" (ad yazildiktan sonraki ilk; bir kez), "yok".</summary>
    public static string RebirthScene(IliskiSaveState all)
    {
        if (all == null) return "tutuldu";
        if (all.nameWrittenDay >= 0 && !all.selfBirthSeen) return "kendin";
        return all.nameWrittenDay >= 0 ? "yok" : "tutuldu";
    }

    // ---------------------------------------------------------------- Silahtar

    /// <summary>Demirci bonusu: yalniz Pervaz'da eli cekme karariyla, yalniz silah gelistirme basarisinda.</summary>
    public static float SmithSuccessBonus(IliskiSaveState all)
    {
        return all != null && all.doorframeChoice == 1 ? SmithBonus : 0f;
    }

    /// <summary>Pervaz karari (Baglilik sahnesi). pull: eli ceker. Bir kez verilir.</summary>
    public static bool ChooseDoorframe(IliskiSaveState all, bool pull)
    {
        if (all == null || all.doorframeChoice != 0) return false;
        all.doorframeChoice = pull ? 1 : 2;
        if (!pull) all.SetFlag("demir-eldiven");
        NpcBondState s = all.Get(NpcIds.Silahtar);
        s.questStep = 3;
        return true;
    }

    /// <summary>Demirci basarisizligindan sonra ayni gun Uyandirma'yi zorlama sayaci; ucuncude kirginlik. Kirginlik basladiysa true.</summary>
    public static bool NoteForcedAwaken(IliskiSaveState all, int dayIndex)
    {
        if (all == null) return false;
        if (all.forceAwakenDay != dayIndex) { all.forceAwakenDay = dayIndex; all.forceAwakenCount = 0; }
        all.forceAwakenCount++;
        return all.forceAwakenCount >= 3 && StartGrudge(all.Get(NpcIds.Silahtar), "demiri-dinlemiyorsun", dayIndex);
    }

    /// <summary>
    /// Demirci'de Uyandirma denemesi (WeaponProgressionService cagirir): ilk basari Silahtar'in gumusunu acar; Tavlama
    /// Tasi ile %100'e tamamlanmamis deneme "zorlama" sayilir (ayni gun ucuncude kirginlik). Kirginlik basladiysa true.
    /// </summary>
    public static bool NoteAwakenAttempt(IliskiSaveState all, int dayIndex, float successRate, bool succeeded)
    {
        if (all == null) return false;
        if (succeeded) Queue(all.Get(NpcIds.Silahtar), "gumus:ilk-uyandirma");
        return successRate < 0.999f && NoteForcedAwaken(all, dayIndex);
    }

    // ---------------------------------------------------------------- Ayaz

    /// <summary>Egitim ilerlemesi: form basariyla gecildi (Parry/kacis, vurulmadan). Yeni form acildiysa true.</summary>
    public static bool LearnForm(IliskiSaveState all, int formIndex)
    {
        if (all == null || formIndex < 0 || formIndex >= FormCount) return false;
        if (formIndex != all.formsLearned) return false; // sira sira: siradaki form
        all.formsLearned++;
        NpcBondState s = all.Get(NpcIds.Ayaz);
        if (all.formsLearned >= 1 && s.questStep < 1) s.questStep = 1;
        return true;
    }

    /// <summary>Temiz seri kaydi; sekiz form hic vurulmadan gecildiyse ve "Sozunu kestin" kirginligi varsa barisma.</summary>
    public static bool NoteCleanStreak(IliskiSaveState all, int streak, int dayIndex)
    {
        if (all == null) return false;
        all.bestCleanStreak = Math.Max(all.bestCleanStreak, streak);
        NpcBondState s = all.Get(NpcIds.Ayaz);
        if (streak >= FormCount && s.Grudging && s.grudge == "sozunu-kestin")
            return Forgive(all, s, dayIndex, out _);
        return false;
    }

    // ---------------------------------------------------------------- Ozan

    /// <summary>
    /// Her farkli boss yenilgisinde bir dize geri gelir (en cok 5). Yeni dize sirasi (1-5) ya da 0. Besinci dize gorev
    /// sonundan SONRA geldiyse son dize o anda hazir olur (gorev adim 3); anahtar gorev sonunda yazilan anahtardir.
    /// </summary>
    public static int RecoverVerse(IliskiSaveState all, string bossKey)
    {
        if (all == null || string.IsNullOrEmpty(bossKey) || all.versesRecovered >= VerseCount) return 0;
        if (all.verseBosses.Contains(bossKey)) return 0;
        all.verseBosses.Add(bossKey);
        all.versesRecovered++;
        NpcBondState o = all.Get(NpcIds.Ozan);
        if (o.questStep < 1) o.questStep = 1;
        if (FinalVerseReady(all)) o.questStep = 3;
        return all.versesRecovered;
    }

    /// <summary>Dort son: form (Human/Demon) x ikinci secim (KillOther/SpareOther).</summary>
    public static string EndingKey(string form, string secondChoice)
    {
        string f = form == "Demon" ? "Demon" : "Human";
        string c = secondChoice == "KillOther" ? "KillOther" : "SpareOther";
        return f + "|" + c;
    }

    public static readonly string[] EndingKeys = { "Human|KillOther", "Human|SpareOther", "Demon|KillOther", "Demon|SpareOther" };

    /// <summary>Son dize hazir: gorev sonunun anahtari yazildi ve bes dize geri geldi (hangisi once olursa olsun).</summary>
    public static bool FinalVerseReady(IliskiSaveState all)
    {
        return all != null && !string.IsNullOrEmpty(all.finalVerse) && all.versesRecovered >= VerseCount;
    }

    /// <summary>
    /// Kosu gecerli bir sonla bitti; gorulen son her zaman kaydedilir. Ozan'in gorevi (kullanici karari 2026-12-08):
    /// - K43: gorev sonu, Ozan'in o kosunun SON BOSS odasinda gercekten bulundugu sondur (ozanInFinalBossRoom); kosunun
    ///   baska bir odasinda cagrilmis olmasi yetmez. Savasta dusmesi sarti bozmaz (sag kalma sarti kararlastirilmadi).
    /// - K43.2: ilk gecerli gorev sonu son dizenin anahtarini yazar ve kalicidir; sonraki sonlar (Ozan olsun olmasin)
    ///   degistirmez. Dizeler gorev sonundan once ya da sonra tamamlanabilir; son dize ikisi de oldugunda hazirdir.
    /// - Eski kayit: ozanReachedFinal eski kuralla kazanilmis ve anahtar yazilmamissa hak korunur; eski kuraldaki gibi
    ///   dizeler tamamken gorulen ilk son anahtari yazar (bir kez, kalici).
    /// Son dize hazirsa (gorev adim 3) true.
    /// </summary>
    public static bool SeeEnding(IliskiSaveState all, string endingKey, bool ozanInFinalBossRoom)
    {
        if (all == null || Array.IndexOf(EndingKeys, endingKey) < 0) return false;
        if (!all.endingsSeen.Contains(endingKey)) all.endingsSeen.Add(endingKey);
        if (string.IsNullOrEmpty(all.finalVerse))
        {
            if (ozanInFinalBossRoom)
            {
                all.ozanReachedFinal = true;
                all.finalVerse = endingKey;
            }
            else if (all.ozanReachedFinal && all.versesRecovered >= VerseCount)
                all.finalVerse = endingKey;
        }
        NpcBondState o = all.Get(NpcIds.Ozan);
        if (all.ozanReachedFinal && o.questStep < 2) o.questStep = 2;
        if (!FinalVerseReady(all)) return false;
        o.questStep = 3;
        return true;
    }
}
