using System;
using System.Collections.Generic;

/// <summary>
/// Oyundaki olaylari iliski durumuna ceviren tek yer (saf C#). Calisma katmani (IliskiService) Unity olaylarini buraya
/// iletir; hangi konusmanin ne zaman siraya girdigi burada yazilidir ve Omurga testleriyle denetlenir.
/// </summary>
public static class IliskiDirector
{
    /// <summary>Ozan bu gunden itibaren Hub'a gelir (hikaye-temeli §5: yaklasik 5. gun).</summary>
    public const int OzanArrivalDayIndex = 4;
    /// <summary>Elyra'nın kesfi: kosunun bu kadar odasini ilk kez temizlemek (Ortak A icinde bir karsilasma odasi).</summary>
    public const int ElyraDiscoveryRooms = 2;
    public const int PediaPagesForEmptyPage = 10;

    /// <summary>Ozan'in dizeleri sirasiyla kimin hakkinda (her dize o NPC'nin gumusunu acar).</summary>
    public static readonly string[] VerseOwners = { NpcIds.Ebe, NpcIds.Silahtar, NpcIds.Elyra, NpcIds.Lilith, NpcIds.Ayaz };

    // ---------------------------------------------------------------- Hub'a giris

    /// <summary>
    /// Hub'a her giriste: acilislar (Ozan gunu), Ebe'nin gorunum ve yorgunluk gumusleri, NPC'ler arasi gumusler, kademe
    /// sahneleri. Kuyruga giren kimlikleri doner (rapor ve test icin).
    /// </summary>
    public static List<string> OnHubEnter(IliskiSaveState all, int dayIndex)
    {
        var queued = new List<string>();
        if (all == null) return queued;
        all.Ensure();

        // Acilislar
        NpcBondState ozan = all.Get(NpcIds.Ozan);
        if (!ozan.unlocked && dayIndex >= OzanArrivalDayIndex) ozan.unlocked = true;

        // Ebe: ilk beyaz sac (gorunum 0 -> 1) ve yorgunluk.
        NpcBondState ebe = all.Get(NpcIds.Ebe);
        int look = IliskiRules.EbeLook(dayIndex, all.nameWrittenDay);
        if (look > all.ebeLookSeen)
        {
            if (all.ebeLookSeen == 0) Add(queued, ebe, "gumus:ilk-beyaz-sac");
            all.ebeLookSeen = look;
        }
        if (IliskiRules.EbeTired(all.deathDays, dayIndex)) Add(queued, ebe, "gumus:yorgun");
        if (!string.IsNullOrEmpty(all.heroName)) ebe.finaleReady = true;

        // Lilith: emir okunduysa son adim hazir; Silahtar ile kapinin iki yani (tek iki-NPC altini).
        NpcBondState lilith = all.Get(NpcIds.Lilith);
        NpcBondState silahtar = all.Get(NpcIds.Silahtar);
        if (all.HasFlag("emir-okundu"))
        {
            lilith.finaleReady = true;
            if (silahtar.tier >= (int)BondTier.Guven && lilith.tier >= (int)BondTier.Guven) Add(queued, silahtar, "altin:kapinin-iki-yani");
        }

        // NPC'ler arasi gumusler (Guven'den sonra).
        if (Both(all, NpcIds.Ebe, NpcIds.Silahtar, BondTier.Guven))
        {
            Add(queued, silahtar, "gumus:arasi-ebe");
            Add(queued, ebe, "gumus:arasi-silahtar");
        }
        if (Both(all, NpcIds.Elyra, NpcIds.Lilith, BondTier.Guven))
        {
            Add(queued, all.Get(NpcIds.Elyra), "gumus:arasi-lilith");
            Add(queued, lilith, "gumus:arasi-elyra");
        }

        // Kademe sahneleri (Lilith Kirik Boynuz sogukluguna girdiyse once o sahne).
        foreach (string id in NpcIds.All)
        {
            NpcBondState s = all.Get(id);
            if (NpcIds.IsCompanion(id) && !s.unlocked) continue;
            if (id == NpcIds.Lilith && all.HasFlag("lilith-soguk") && !s.seen.Contains("altin:soguk-kirik-boynuz"))
            {
                if (IliskiRules.TierReady(s)) Add(queued, s, "altin:soguk-kirik-boynuz");
                continue;
            }
            if (s.tier == (int)BondTier.Yabanci) continue; // tanisma ilk konusmada oynar
            string tierScene = IliskiRules.QueueTierSceneIfReady(s);
            if (tierScene != null) queued.Add(id + ":" + tierScene);
        }
        return queued;
    }

    /// <summary>
    /// Kosuya cikis: Ozan Hub'da calarken konusmadan cikilan gun sayilir; art arda ucuncu gunde "Sarkimi dinlemedin" kirginligi.
    /// </summary>
    public static bool OnRunStart(IliskiSaveState all, int dayIndex)
    {
        if (all == null) return false;
        NpcBondState ozan = all.Get(NpcIds.Ozan);
        if (!ozan.unlocked || ozan.tier < (int)BondTier.Tanidik) return false;
        if (ozan.lastDailyDay == dayIndex) { ozan.ignoredStreak = 0; return false; }
        if (ozan.ignoredLastDay == dayIndex) return false;
        ozan.ignoredLastDay = dayIndex;
        ozan.ignoredStreak++;
        if (ozan.ignoredStreak >= 3)
        {
            ozan.ignoredStreak = 0;
            return IliskiRules.StartGrudge(ozan, "sarkimi-dinlemedin", dayIndex);
        }
        return false;
    }

    // ---------------------------------------------------------------- olum, boss

    public static List<string> OnDeath(IliskiSaveState all, int deathDay, string killerBossKey)
    {
        var queued = new List<string>();
        if (all == null) return queued;
        NpcBondState ebe = all.Get(NpcIds.Ebe);
        foreach (string id in IliskiRules.RecordDeath(all, deathDay)) Add(queued, ebe, id);
        if (!string.IsNullOrEmpty(killerBossKey))
        {
            int losses = 0;
            string key = "boss-yenilgisi:" + killerBossKey;
            all.flags.Add(key); // sayac: ayni bayrak tekrar eder (bilincli; HasFlag ile degil sayimla okunur)
            foreach (string f in all.flags) if (f == key) losses++;
            if (losses == 3) Add(queued, ebe, "gumus:ayni-boss-3");
        }
        return queued;
    }

    /// <summary>
    /// Dizenin Ozan gumusu. Son dize (5) gorev sonu yazildiktan sonra geldiyse "gumus:dize-5-son": ayni dize, gorevin
    /// kalan adimini (son boss'a goturme) istemeyen kapanisla. Diger butun durumlarda "gumus:dize-N".
    /// </summary>
    public static string VerseScene(int verse, bool finalVerseReady)
    {
        return verse == IliskiRules.VerseCount && finalVerseReady ? "gumus:dize-5-son" : "gumus:dize-" + verse;
    }

    /// <summary>Boss yenildi: Ozan'in dizesi geri gelir; o dizenin sahibi NPC'nin gumusu acilir.</summary>
    public static List<string> OnBossDefeated(IliskiSaveState all, string bossKey)
    {
        var queued = new List<string>();
        int verse = IliskiRules.RecoverVerse(all, bossKey);
        if (verse <= 0) return queued;
        NpcBondState ozan = all.Get(NpcIds.Ozan);
        // K43.2 (2026-12-09): besinci dize gorev sonundan SONRA geldiyse sahnenin gorev sirasina uyan hali oynar
        // ("beni son boss'a gotur" istegi zaten yerine gelmistir). Ilk gecerli sonun kilidi degismez.
        bool afterEnding = IliskiRules.FinalVerseReady(all);
        Add(queued, ozan, VerseScene(verse, afterEnding));
        Add(queued, all.Get(VerseOwners[verse - 1]), "gumus:ozan-dizesi");
        // Besinci dize gorev sonundan sonra geldiyse son dize simdi hazir (K43.2: anahtar gorev sonunda yazilan).
        if (afterEnding) ozan.finaleReady = true;
        return queued;
    }

    // ---------------------------------------------------------------- hikaye olaylari (3A/3F)

    /// <summary>
    /// ozanInFinalBossRoom yalniz SonGoruldu icin anlamlidir: Ozan o kosunun son boss odasinda bulundu (K43; kosu sonunu
    /// isleyen IliskiService.RunCompleted verir). Olay yolundan gelen cagri bu bilgiyi tasimaz: false.
    /// </summary>
    public static List<string> OnStoryEvent(IliskiSaveState all, string id, string arg, int dayIndex, bool ozanInFinalBossRoom = false)
    {
        var queued = new List<string>();
        if (all == null || string.IsNullOrEmpty(id)) return queued;
        switch (id)
        {
            case HikayeOlaylari.AdSoylendi:
                if (string.IsNullOrEmpty(all.heroName) && !string.IsNullOrEmpty(arg)) all.heroName = arg.Trim();
                if (!string.IsNullOrEmpty(all.heroName))
                {
                    NpcBondState ebe = all.Get(NpcIds.Ebe);
                    ebe.finaleReady = true;
                    Add(queued, ebe, "gumus:ad-soylendi");
                }
                break;
            case HikayeOlaylari.SovalyeYenildi:
            {
                NpcBondState s = all.Get(NpcIds.Silahtar);
                all.SetFlag(HikayeOlaylari.SovalyeYenildi);
                s.finaleReady = true;
                Add(queued, s, "gumus:sovalye-yenildi");
                break;
            }
            case HikayeOlaylari.EmirKagidi:
                all.SetFlag(HikayeOlaylari.EmirKagidi);
                Add(queued, all.Get(NpcIds.Lilith), "gumus:emir-kagidi");
                break;
            case HikayeOlaylari.HeroineFaz3Goruldu:
            {
                NpcBondState s = all.Get(NpcIds.Ayaz);
                s.finaleReady = true;
                Add(queued, s, "gumus:heroine-faz3");
                break;
            }
            case HikayeOlaylari.HeroinePenceredeOldu:
                if (IliskiRules.StartGrudge(all.Get(NpcIds.Ayaz), "sozunu-kestin", dayIndex)) queued.Add(NpcIds.Ayaz + ":kirgin");
                break;
            case HikayeOlaylari.DemonKingOldu:
                if (IliskiRules.StartGrudge(all.Get(NpcIds.Lilith), "demonking-oldu", dayIndex)) queued.Add(NpcIds.Lilith + ":kirgin");
                break;
            case HikayeOlaylari.HeroineOldu:
                if (IliskiRules.StartGrudge(all.Get(NpcIds.Silahtar), "heroine-oldu", dayIndex)) queued.Add(NpcIds.Silahtar + ":kirgin");
                break;
            case HikayeOlaylari.AnneninKilici:
            {
                NpcBondState s = all.Get(NpcIds.Silahtar);
                if (s.Grudging && s.grudge == "heroine-oldu" && IliskiRules.Forgive(all, s, dayIndex, out _)) queued.Add(NpcIds.Silahtar + ":barisma");
                break;
            }
            case HikayeOlaylari.BossYenildi:
                queued.AddRange(OnBossDefeated(all, arg));
                break;
            case HikayeOlaylari.SonGoruldu:
                if (IliskiRules.SeeEnding(all, arg, ozanInFinalBossRoom)) all.Get(NpcIds.Ozan).finaleReady = true;
                break;
        }
        return queued;
    }

    /// <summary>Form secildi: tanidik NPC'lerin form gumusu; Lilith acilir (karar ekseni); Kirik Boynuz'da Lilith sogukluga girer.</summary>
    public static List<string> OnFormChosen(IliskiSaveState all, bool brokenHorn)
    {
        var queued = new List<string>();
        if (all == null) return queued;
        NpcBondState lilith = all.Get(NpcIds.Lilith);
        lilith.unlocked = true;
        foreach (string id in NpcIds.All)
        {
            NpcBondState s = all.Get(id);
            if (s.tier >= (int)BondTier.Tanidik) Add(queued, s, "gumus:form-secimi");
        }
        if (brokenHorn) all.SetFlag("lilith-soguk");
        return queued;
    }

    // ---------------------------------------------------------------- Hub etkinlikleri

    public static List<string> OnPediaPagesOpened(IliskiSaveState all, int openedPages)
    {
        var queued = new List<string>();
        if (all != null && openedPages >= PediaPagesForEmptyPage) Add(queued, all.Get(NpcIds.Ebe), "gumus:bos-sayfa");
        return queued;
    }

    public static List<string> OnFirstTrial(IliskiSaveState all)
    {
        var queued = new List<string>();
        if (all != null) Add(queued, all.Get(NpcIds.Ebe), "gumus:ilk-dene");
        return queued;
    }

    /// <summary>Egitimde form ogrenildi: 1, 4 ve 8'de Ayaz'in gumusu.</summary>
    public static List<string> OnFormLearned(IliskiSaveState all)
    {
        var queued = new List<string>();
        if (all == null) return queued;
        NpcBondState ayaz = all.Get(NpcIds.Ayaz);
        if (all.formsLearned == 1) Add(queued, ayaz, "gumus:ilk-form");
        if (all.formsLearned == 4) Add(queued, ayaz, "gumus:dort-form");
        if (all.formsLearned == IliskiRules.FormCount) Add(queued, ayaz, "gumus:sekiz-form");
        return queued;
    }

    // ---------------------------------------------------------------- kosu ici (yoldas)

    /// <summary>Kosunun bu odasi temizlendi. Elyra'nın kesfi (ilk kez) ve harita adimlari.</summary>
    public static List<string> OnRoomCleared(IliskiSaveState all, int roomsCleared, string activeCompanion, bool companionStanding,
        bool isNareHomeRoom, bool inCommonAorB)
    {
        var queued = new List<string>();
        if (all == null) return queued;
        NpcBondState elyra = all.Get(NpcIds.Elyra);
        if (!elyra.unlocked && roomsCleared >= ElyraDiscoveryRooms) elyra.unlocked = true;
        if (activeCompanion == NpcIds.Elyra && companionStanding)
        {
            if (inCommonAorB && !all.HasFlag("harita-parcasi") && elyra.tier >= (int)BondTier.Tanidik)
            {
                all.SetFlag("harita-parcasi");
                Add(queued, elyra, "gumus:harita-parcasi");
            }
            if (isNareHomeRoom && elyra.questStep >= 1 && !all.HasFlag("mahalle-temizlendi"))
            {
                all.SetFlag("mahalle-temizlendi");
                elyra.finaleReady = true;
                Add(queued, elyra, "gumus:mahalle-temizlendi");
            }
        }
        return queued;
    }

    // ---------------------------------------------------------------- yardimci

    private static bool Both(IliskiSaveState all, string a, string b, BondTier t)
    {
        return all.Get(a).tier >= (int)t && all.Get(b).tier >= (int)t;
    }

    private static void Add(List<string> queued, NpcBondState s, string id)
    {
        if (IliskiRules.Queue(s, id)) queued.Add(s.id + ":" + id);
    }
}
