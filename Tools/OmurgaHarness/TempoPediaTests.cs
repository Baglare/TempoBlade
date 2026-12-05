using System;
using System.Collections.Generic;
using System.Linq;

// 2B TempoPedia: sayac esikleri, olum ipucu, alistirma sirasi, kayit gocu, katalog butunlugu.
public static partial class Program
{
    private static PediaPage FakeEnemyPage()
    {
        var p = new PediaPage { id = "dusman.Test", category = PediaCategory.Dusmanlar, title = "Test", openFlag = PediaRules.SeenFlag("Enemy_Test"), enemyKey = "Enemy_Test" };
        p.lines.Add(new PediaLine { gate = PediaGate.Open, text = "ad" });
        p.lines.Add(new PediaLine { gate = PediaGate.KillTier, tier = 1, text = "okur" });
        p.lines.Add(new PediaLine { gate = PediaGate.KillTier, tier = 2, text = "zaaf" });
        p.lines.Add(new PediaLine { gate = PediaGate.KillTier, tier = 3, text = "hikaye" });
        p.lines.Add(new PediaLine { gate = PediaGate.Counter, counter = PediaRules.KeyParry, threshold = 10, text = "parry" });
        p.lines.Add(new PediaLine { gate = PediaGate.Death, deathIndex = 1, text = "kenar1" });
        p.lines.Add(new PediaLine { gate = PediaGate.Death, deathIndex = 2, text = "kenar2" });
        p.lines.Add(new PediaLine { gate = PediaGate.Death, deathIndex = 3, text = "kenar3 (sinir disi)" });
        return p;
    }

    // ───────────────────────── 27 ─────────────────────────
    private static void PediaThresholds()
    {
        PediaTuning tun = PediaTuning.Default;
        Eq("varsayilan kademeler 5", 5, tun.KillThreshold(1));
        Eq("varsayilan kademeler 15", 15, tun.KillThreshold(2));
        Eq("varsayilan kademeler 30", 30, tun.KillThreshold(3));
        Eq("kademe 4 son esigi kullanir", 30, tun.KillThreshold(4));

        PediaPage p = FakeEnemyPage();
        var s = new TempoPediaSaveState();
        Check("gorulmeden sayfa kapali", !PediaRules.PageOpen(p, s));
        s.Add(PediaRules.KillKey("Enemy_Test"), 40);
        Check("oldurme sayisi gorulmeden sayfa acmaz", !PediaRules.LineOpen(p, p.lines[1], s, tun));
        s = new TempoPediaSaveState();
        Check("ilk karsilasma bayragi yeni", s.SetFlag(PediaRules.SeenFlag("Enemy_Test")));
        Check("ikinci kez yeni degil", !s.SetFlag(PediaRules.SeenFlag("Enemy_Test")));
        Check("gorulunce sayfa acik", PediaRules.PageOpen(p, s));
        Check("ad satiri acik", PediaRules.LineOpen(p, p.lines[0], s, tun));
        Check("0 oldurme: okur kapali", !PediaRules.LineOpen(p, p.lines[1], s, tun));

        string kill = PediaRules.KillKey("Enemy_Test");
        for (int i = 0; i < 4; i++) s.Add(kill);
        Check("4 oldurme: okur kapali", !PediaRules.LineOpen(p, p.lines[1], s, tun));
        Eq("4/5 ilerleme 0.8", 0.8f, PediaRules.Progress(p, p.lines[1], s, tun));
        s.Add(kill);
        Check("5 oldurme: okur acik", PediaRules.LineOpen(p, p.lines[1], s, tun));
        Check("5 oldurme: zaaf kapali", !PediaRules.LineOpen(p, p.lines[2], s, tun));
        s.Add(kill, 10);
        Check("15: zaaf acik", PediaRules.LineOpen(p, p.lines[2], s, tun));
        Check("15: hikaye kapali", !PediaRules.LineOpen(p, p.lines[3], s, tun));
        s.Add(kill, 15);
        Check("30: hikaye acik", PediaRules.LineOpen(p, p.lines[3], s, tun));

        Check("Parry sayaci 9: kapali", !PediaRules.LineOpen(p, p.lines[4], Raised(s, PediaRules.KeyParry, 9), tun));
        Check("Parry sayaci 10: acik", PediaRules.LineOpen(p, p.lines[4], Raised(s, PediaRules.KeyParry, 10), tun));

        // Sayilar veride ayarlanir (TempoPediaTuningSO): 3/6/9.
        var custom = new PediaTuning { killTiers = new[] { 3, 6, 9 }, deathHintCap = 2, deathBlameSeconds = 6f }.Sanitized();
        var c = new TempoPediaSaveState();
        c.SetFlag(PediaRules.SeenFlag("Enemy_Test"));
        c.Add(kill, 3);
        Check("ozel esik 3: okur acik", PediaRules.LineOpen(p, p.lines[1], c, custom));
        Check("ozel esik 3: zaaf (6) kapali", !PediaRules.LineOpen(p, p.lines[2], c, custom));
        // Bozuk veri: azalan kademeler artana cevrilir, ust kademe alttakinden once acilmaz.
        var broken = new PediaTuning { killTiers = new[] { 30, 15, 5 }, deathHintCap = 99 }.Sanitized();
        Check("bozuk kademeler artan", broken.killTiers[0] < broken.killTiers[1] && broken.killTiers[1] < broken.killTiers[2], string.Join(",", broken.killTiers));
        Eq("olum siniri en cok 5", 5, broken.deathHintCap);
        Check("bos kademe varsayilana", new PediaTuning().Sanitized().KillThreshold(1) == 5);

        // Yeni satir algisi ve okunmamis sayisi.
        var before = PediaRules.OpenLines(new[] { p }, s, tun);
        var after = PediaRules.OpenLines(new[] { p }, Raised(s, PediaRules.KeyParry, 10), tun);
        Check("esik gecince yeni satir algilanir", after.Except(before).SequenceEqual(new[] { PediaRules.LineId(p, 4) }));
        int unread = PediaRules.Unread(p, s, tun);
        Eq("okunmamis: ad + 3 kademe", 4, unread);
        s.MarkRead(PediaRules.LineId(p, 0));
        Eq("okununca azalir", 3, PediaRules.Unread(p, s, tun));

        // Sayac siniri.
        var cap = new TempoPediaSaveState();
        cap.Add("x", PediaRules.CountCap + 50);
        Eq("sayac CountCap'te durur", PediaRules.CountCap, cap.Count("x"));
        Eq("eksi ekleme degistirmez", PediaRules.CountCap, cap.Add("x", -3));
    }

    private static TempoPediaSaveState Raised(TempoPediaSaveState src, string key, int value)
    {
        var copy = new TempoPediaSaveState
        {
            counts = src.counts.Select(x => new PediaCount { id = x.id, count = x.count }).ToList(),
            flags = new List<string>(src.flags),
        };
        copy.counts.RemoveAll(x => x.id == key);
        copy.Add(key, value);
        return copy;
    }

    // ───────────────────────── 28 ─────────────────────────
    private static void PediaDeathHints()
    {
        PediaTuning tun = PediaTuning.Default;
        PediaPage p = FakeEnemyPage();
        var s = new TempoPediaSaveState();
        s.SetFlag(PediaRules.SeenFlag("Enemy_Test"));
        Check("kenar notu kilitliyken gorunmez (olum hedef olmasin)", !PediaRules.LineVisibleLocked(p.lines[5], tun));
        Check("kademe satiri kilitliyken iz olarak gorunur", PediaRules.LineVisibleLocked(p.lines[1], tun));

        Check("darbe 2 sn once: olum dusmana yazilir", PediaRules.RecordDeath(s, "Enemy_Test", "cleave", 2f, tun));
        Eq("olum sayaci 1", 1, s.Count(PediaRules.DeathKey("Enemy_Test")));
        Eq("toplam olum 1", 1, s.Count(PediaRules.KeyDeaths));
        Check("1. kenar notu acik", PediaRules.LineOpen(p, p.lines[5], s, tun));
        Check("2. kenar notu kapali", !PediaRules.LineOpen(p, p.lines[6], s, tun));
        Check("son olumcul hamle kaydi", s.deathMoves.Count == 1 && s.deathMoves[0] == "Enemy_Test|cleave");

        Check("darbe 20 sn once (yariga dusme gibi): dusmana yazilmaz", !PediaRules.RecordDeath(s, "Enemy_Test", "cleave", 20f, tun));
        Eq("toplam olum yine artar", 2, s.Count(PediaRules.KeyDeaths));
        Eq("dusmanin olum sayaci degismez", 1, s.Count(PediaRules.DeathKey("Enemy_Test")));
        Check("sahipsiz darbe: dusmana yazilmaz", !PediaRules.RecordDeath(s, null, null, 0.5f, tun));
        Check("bilinmeyen zaman (-1): dusmana yazilmaz", !PediaRules.RecordDeath(s, "Enemy_Test", null, -1f, tun));

        for (int i = 0; i < 5; i++) PediaRules.RecordDeath(s, "Enemy_Test", "stab", 0.1f, tun);
        Check("2. kenar notu acik", PediaRules.LineOpen(p, p.lines[6], s, tun));
        Check("3. kenar notu sinir (2) disinda: hic acilmaz", !PediaRules.LineOpen(p, p.lines[7], s, tun));
        var wide = tun;
        wide.deathHintCap = 3;
        Check("sinir veride 3 olunca 3. not acilir", PediaRules.LineOpen(p, p.lines[7], s, wide));

        for (int i = 0; i < 30; i++) PediaRules.RecordDeath(s, "Enemy_Test", "k" + i, 0.1f, tun);
        Eq("son olum hamleleri en cok 16", PediaRules.DeathMoveMemory, s.deathMoves.Count);
        Check("en eskisi duser", s.deathMoves[s.deathMoves.Count - 1] == "Enemy_Test|k29");
    }

    // ───────────────────────── 29 ─────────────────────────
    private static void PediaTrials()
    {
        var s = new TempoPediaSaveState();
        IList<PediaTrial> trials = TempoPediaCatalog.Trials;
        string basic = TempoPediaCatalog.TrackBasic;
        int basicCount = trials.Count(t => t.track == basic);
        Check("Temel Savas: 2-3 ornek alistirma", basicCount >= 2 && basicCount <= 3, basicCount.ToString());
        Eq("ilk siradaki: Parry", TempoPediaCatalog.TrialParry, PediaRules.NextTrial(trials, s, basic)?.id);
        Check("Dash, Parry bitmeden kapali", !PediaRules.TrialAvailable(TempoPediaCatalog.Trial(TempoPediaCatalog.TrialDash), s));
        Check("Kusursuz da kapali (sira sira)", !PediaRules.TrialAvailable(TempoPediaCatalog.Trial(TempoPediaCatalog.TrialPerfect), s));
        PediaTrial parry = TempoPediaCatalog.Trial(TempoPediaCatalog.TrialParry);
        Check("Parry hedefine Parry sayilir", PediaRules.TrialCounts(parry, PediaRules.KeyParry));
        Check("Parry hedefine Kusursuz da sayilir", PediaRules.TrialCounts(parry, PediaRules.KeyPerfectParry));
        Check("Parry hedefine Dash sayilmaz", !PediaRules.TrialCounts(parry, PediaRules.KeyDodge));
        Check("bitti bir kez yazilir", s.MarkTrialDone(parry.id) && !s.MarkTrialDone(parry.id));
        Eq("sonra Dash", TempoPediaCatalog.TrialDash, PediaRules.NextTrial(trials, s, basic)?.id);
        s.MarkTrialDone(TempoPediaCatalog.TrialDash);
        Eq("sonra Kusursuz", TempoPediaCatalog.TrialPerfect, PediaRules.NextTrial(trials, s, basic)?.id);
        s.MarkTrialDone(TempoPediaCatalog.TrialPerfect);
        Check("hepsi bitince siradaki yok", PediaRules.NextTrial(trials, s, basic) == null);
        foreach (PediaTrial t in trials)
        {
            Check("alistirma sayfasi var: " + t.id, TempoPediaCatalog.Pages.Any(pg => pg.trialId == t.id));
            Check("alistirma hedefi pozitif: " + t.id, t.target > 0 && !string.IsNullOrEmpty(t.echoEnemy) && !string.IsNullOrEmpty(t.goal));
            Check("onceki alistirma var: " + t.id, string.IsNullOrEmpty(t.requires) || TempoPediaCatalog.Trial(t.requires) != null);
        }
    }

    // ───────────────────────── 30 ─────────────────────────
    private static void PediaSaveCompat()
    {
        // Yeni kayit: alan var, bos.
        var fresh = new SaveData();
        Check("yeni kayitta pedia blogu", fresh.pedia != null && fresh.pedia.counts != null && fresh.pedia.schema == 0);

        // Eski kayit: JsonUtility eksik blokta null birakabilir (ya da bos blok kurar); Ensure ikisini de karsilar.
        var old = new SaveData { pedia = null };
        old.EnsureProgressionState();
        Check("eski kayit: Ensure bos blok kurar", old.pedia != null && old.pedia.flags != null && old.pedia.readLines != null);

        // Bozuk satirlar: bos kimlik, tekrar, eksi sayi.
        var dirty = new TempoPediaSaveState
        {
            counts = new List<PediaCount> { null, new PediaCount { id = "" , count = 3 }, new PediaCount { id = "parry", count = 4 },
                new PediaCount { id = "parry", count = 9 }, new PediaCount { id = "dodge", count = -5 } },
            flags = new List<string> { "seen:a", "seen:a", null, "" },
            readLines = null, trialsDone = new List<string> { "x", "x" }, deathMoves = null,
        };
        dirty.Ensure();
        Eq("tekrar eden sayac birlesir (buyuk kalir)", 9, dirty.Count("parry"));
        Eq("eksi sayac 0", 0, dirty.Count("dodge"));
        Eq("bos/null sayaclar atilir", 2, dirty.counts.Count);
        Eq("bayrak tekrarlari atilir", 1, dirty.flags.Count);
        Eq("alistirma tekrarlari atilir", 1, dirty.trialsDone.Count);
        Check("null listeler kurulur", dirty.readLines != null && dirty.deathMoves != null);
        string sig = string.Join("|", dirty.counts.Select(x => x.id + x.count)) + string.Join("|", dirty.flags);
        dirty.Ensure();
        Eq("Ensure idempotent", sig, string.Join("|", dirty.counts.Select(x => x.id + x.count)) + string.Join("|", dirty.flags));

        // Goc: eski kayittaki ogrenilen yazi sayaclari, silahlar, form, kosular.
        var legacy = new SaveData
        {
            heroForm = "Human", totalRunsPlayed = 7,
            unlockedWeapons = new List<string> { "Starting Weapon", "Combo Dagger" },
            callouts = new CalloutSaveState
            {
                seen = new List<CalloutCount>
                {
                    new CalloutCount { id = CalloutCatalog.PerfectParry, count = 12 },
                    new CalloutCount { id = CalloutCatalog.Parry, count = 20 },
                    new CalloutCount { id = CalloutCatalog.Deflect, count = 3 },
                    new CalloutCount { id = "clash.ÜSTÜN", count = 4 },
                    new CalloutCount { id = "clash.EZDİN", count = 2 },
                    new CalloutCount { id = CalloutCatalog.ClashLost, count = 9 },
                    new CalloutCount { id = "onsezi.OKUDUN", count = 6 },
                }
            },
            pedia = new TempoPediaSaveState(),
        };
        legacy.EnsureProgressionState();
        Check("goc calisti", PediaRules.Backfill(legacy.pedia, legacy.callouts.seen, legacy.unlockedWeapons, legacy.heroForm, legacy.totalRunsPlayed));
        TempoPediaSaveState g = legacy.pedia;
        Eq("goc: Kusursuz Parry 12", 12, g.Count(PediaRules.KeyPerfectParry));
        Eq("goc: Parry 20", 20, g.Count(PediaRules.KeyParry));
        Eq("goc: saptirma 3", 3, g.Count(PediaRules.KeyDeflect));
        Eq("goc: kazanilan carpismalar (kayip/ezilme sayilmaz)", 6, g.Count(PediaRules.KeyClash));
        Eq("goc: Onsezi 6", 6, g.Count(PediaRules.KeyOnsezi));
        Eq("goc: kosular 7", 7, g.Count(PediaRules.KeyRuns));
        Check("goc: silah bayraklari", g.HasFlag(PediaRules.WeaponFlag("Combo Dagger")) && g.HasFlag(PediaRules.WeaponFlag("Starting Weapon")));
        Check("goc: form secilmis -> Buyuk Seytan goruldu ve yenildi", g.HasFlag(PediaRules.SeenFlag(PediaRules.GreatDemonKey))
              && g.Count(PediaRules.KillKey(PediaRules.GreatDemonKey)) == 1 && g.HasFlag("form:Human"));
        PediaPage boss = TempoPediaCatalog.ForEnemy(PediaRules.GreatDemonKey);
        Check("goc: Buyuk Seytan sayfasinin ilk yenilgi satiri acik", boss != null && PediaRules.LineOpen(boss, boss.lines[1], g, PediaTuning.Default));
        Eq("goc: dusman oldurmeleri uydurulmaz", 0, g.Count(PediaRules.KillKey("Enemy_Melee")));
        Eq("goc sonrasi schema", PediaRules.CurrentSchema, g.schema);

        // Ikinci kez: degisiklik yok; oyuncunun kendi kazandigi sayac geri yazilmaz.
        g.Add(PediaRules.KeyParry, 5);
        Check("ikinci goc calismaz", !PediaRules.Backfill(g, legacy.callouts.seen, legacy.unlockedWeapons, legacy.heroForm, 99));
        Eq("ikinci gocte kosular degismez", 7, g.Count(PediaRules.KeyRuns));
        Eq("oyuncunun sayaci korunur", 25, g.Count(PediaRules.KeyParry));
        // Goc yalniz yukari tasir: blokta daha buyuk sayi varsa dusurmez.
        var keep = new TempoPediaSaveState();
        keep.Add(PediaRules.KeyParry, 50);
        PediaRules.Backfill(keep, legacy.callouts.seen, null, "None", 0);
        Eq("goc daha buyuk sayaci dusurmez", 50, keep.Count(PediaRules.KeyParry));
        Check("form secilmemisse boss bayragi yok", !keep.HasFlag(PediaRules.SeenFlag(PediaRules.GreatDemonKey)));

        // Yeni oyun: goc bos veride calisir, yalniz schema ve baslangic silahi.
        var newGame = new SaveData();
        newGame.EnsureProgressionState();
        PediaRules.Backfill(newGame.pedia, newGame.callouts.seen, newGame.unlockedWeapons, newGame.heroForm, newGame.totalRunsPlayed);
        Check("yeni oyun: schema guncel, sayac yok", newGame.pedia.schema == PediaRules.CurrentSchema && newGame.pedia.counts.Count == 0);
    }

    // ───────────────────────── 31 ─────────────────────────
    private static void PediaCatalogRules()
    {
        IList<PediaPage> pages = TempoPediaCatalog.Pages;
        Check("sayfa kimlikleri tekil", pages.Select(p => p.id).Distinct().Count() == pages.Count, pages.Count.ToString());
        foreach (PediaCategory cat in Enum.GetValues(typeof(PediaCategory)))
            Check("bolumde sayfa var: " + cat, pages.Any(p => p.category == cat));
        string[] enemies = { "Enemy_Melee", "Enemy_Duelist", "Enemy_Assassin", "Enemy_Dasher", "Enemy_Deadeye", "Enemy_Caster",
            "Enemy_Kamikaze", "Enemy_Trapper", "Enemy_Resonator", "Enemy_Warden", "Enemy_WardenLinker", "Enemy_Berserker", "Enemy_Colossus" };
        foreach (string e in enemies)
        {
            PediaPage p = TempoPediaCatalog.ForEnemy(e);
            Check("dusman sayfasi: " + e, p != null && p.category == PediaCategory.Dusmanlar && p.openFlag == PediaRules.SeenFlag(e));
            if (p == null) continue;
            Check("uc kademe: " + e, new[] { 1, 2, 3 }.All(t => p.lines.Any(l => l.gate == PediaGate.KillTier && l.tier == t)));
            Check("ilk karsilasma satiri: " + e, p.lines.Any(l => l.gate == PediaGate.Open));
            Check("olum ipucu sinirli (1.." + PediaTuning.Default.deathHintCap + "): " + e,
                p.lines.Where(l => l.gate == PediaGate.Death).All(l => l.deathIndex >= 1 && l.deathIndex <= PediaTuning.Default.deathHintCap)
                && p.lines.Any(l => l.gate == PediaGate.Death));
        }
        string[] bosses = { "Enemy_Boss", "Enemy_BossEcho", "Enemy_DemonKing", "Enemy_Heroine", "Enemy_ShadowDemon", "Enemy_ShadowHuman" };
        foreach (string b in bosses)
            Check("boss sayfasi: " + b, TempoPediaCatalog.ForEnemy(b)?.category == PediaCategory.Bosslar);
        Check("Silah Kimligi alti ekseni anlatir", TempoPediaCatalog.Get(TempoPediaCatalog.WeaponIdentityPage)?.lines.Count >= 7);
        foreach (string m in new[] { "mekanik.tempo", "mekanik.onsezi", "mekanik.parry", "mekanik.formlar" })
            Check("mekanik sayfasi hep acik: " + m, PediaRules.PageOpen(TempoPediaCatalog.Get(m), new TempoPediaSaveState()));
        PediaPage rebirth = TempoPediaCatalog.Get("dunya.dogus");
        var none = new TempoPediaSaveState();
        Check("Yeniden Dogus ilk olumden once kapali", !PediaRules.PageOpen(rebirth, none));
        none.Add(PediaRules.KeyDeaths);
        Check("ilk olumden sonra acik", PediaRules.PageOpen(rebirth, none));
        Check("butun satirlar dolu", pages.All(p => p.lines.All(l => !string.IsNullOrWhiteSpace(l.text)) && !string.IsNullOrEmpty(p.title)));
    }
}
