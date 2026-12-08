using System;
using System.Collections.Generic;

// Onaylanmis tasarim kararlari, teklif hatti (kullanici kararlari 2026-12-08): K05 B Onsezi goruntusu ile kural ayri,
// K07 A sahip olunan armagan yeniden teklif edilmez ve yeniden verilince yukselmez, K26 A kapida kazanma kosulu,
// K28 B garantili Muhur kapisinin yeri rastgele. Saf kurallar: SealOfferRules (SealBoonCatalog.cs).
public static partial class Program
{
    // ───────────────────────── K05 ─────────────────────────

    private static void KararTeklifOnsezi()
    {
        // Oyun (test anahtari yok): ayar goruntuyu degistirir, kurali degistirmez.
        Check("oyun: ayar kapaliyken goruntu kapali", !SealOfferRules.OnseziVisible(null, false));
        Check("oyun: ayar acikken goruntu acik", SealOfferRules.OnseziVisible(null, true));
        Check("oyun: kural her zaman acik (ayar parametresi bile degil)", SealOfferRules.OnseziRules(null));

        // Test anahtari (OnseziSystem.Override): prototip ve olcum yolu ikisini birden yonetir.
        Check("test anahtari kapali: kural da kapali", !SealOfferRules.OnseziRules(false) && !SealOfferRules.OnseziVisible(false, true));
        Check("test anahtari acik: ayar kapali olsa da ikisi acik", SealOfferRules.OnseziRules(true) && SealOfferRules.OnseziVisible(true, false));

        // Teklif havuzu: Onsezi isteyen armagan, goruntu ayari ne olursa olsun havuzdadir.
        int needs = 0;
        bool poolSame = true, testPathFilters = true, othersUntouched = true;
        foreach (BoonDef d in SealBoonCatalog.All)
        {
            if (d.IsTwin) continue;
            bool inGame = SealOfferRules.InSealPool(d, false, SealOfferRules.OnseziRules(null));
            bool inTestOff = SealOfferRules.InSealPool(d, false, SealOfferRules.OnseziRules(false));
            if (!inGame) poolSame = false;
            if (d.needsOnsezi) { needs++; if (inTestOff) testPathFilters = false; }
            else if (!inTestOff) othersUntouched = false;
        }
        Check("katalogda Onsezi isteyen armagan var (sinama bos degil)", needs > 0, "sayi=" + needs);
        Check("oyun: sahip olunmayan her tekli armagan havuzda", poolSame);
        Check("test anahtari kapali: Onsezi isteyen armagan havuz disi", testPathFilters);
        Check("test anahtari kapali: diger armaganlar havuzda", othersUntouched);
        for (int k = 0; k < 4; k++)
        {
            int size = 0;
            foreach (BoonDef d in SealBoonCatalog.All)
                if ((int)d.keeper == k && SealOfferRules.InSealPool(d, false, SealOfferRules.OnseziRules(null))) size++;
            Eq(SealBoonCatalog.KeeperNames[k] + ": bos kosuda dort armagan teklif edilebilir", 4, size);
        }
    }

    // ───────────────────────── K07 ─────────────────────────

    /// <summary>SealBoonRun.Grant'in sahiplik tablosuna yaptigi is (kural SealOfferRules.GrantsNew).</summary>
    private static bool KararGrant(Dictionary<BoonId, BoonRarity> owned, BoonId id, BoonRarity requested)
    {
        if (!SealOfferRules.GrantsNew(SealBoonCatalog.Get(id), owned.ContainsKey(id), requested, out BoonRarity rarity)) return false;
        owned[id] = rarity;
        return true;
    }

    private static void KararTeklifTekrar()
    {
        var owned = new Dictionary<BoonId, BoonRarity>();
        Check("yeni armagan verilir", KararGrant(owned, BoonId.GecikmisSes, BoonRarity.Nadir));
        Eq("yeni armagan istenen nadirlikle girer", BoonRarity.Nadir, owned[BoonId.GecikmisSes]);

        // Eski davranis: ayni ya da dusuk nadirlikle tekrar = bir basamak yukseltme; yuksek nadirlikle tekrar = o nadirlik.
        Check("ayni nadirlikle tekrar: verilmez", !KararGrant(owned, BoonId.GecikmisSes, BoonRarity.Nadir));
        Eq("ayni nadirlikle tekrar: nadirlik artmaz", BoonRarity.Nadir, owned[BoonId.GecikmisSes]);
        Check("dusuk nadirlikle tekrar: verilmez", !KararGrant(owned, BoonId.GecikmisSes, BoonRarity.Siradan));
        Eq("dusuk nadirlikle tekrar: nadirlik degismez", BoonRarity.Nadir, owned[BoonId.GecikmisSes]);
        Check("yuksek nadirlikle tekrar: verilmez", !KararGrant(owned, BoonId.GecikmisSes, BoonRarity.Efsane));
        Eq("yuksek nadirlikle tekrar: ortuk yukseltme yok", BoonRarity.Nadir, owned[BoonId.GecikmisSes]);
        Eq("tekrarlar yeni kayit acmaz", 1, owned.Count);

        // Nadirlik artisinin yolu Derinlestirme.
        BoonDef ses = SealBoonCatalog.Get(BoonId.GecikmisSes);
        Check("derinlestirme: Siradan, Nadir, Destansi artar", SealOfferRules.CanDeepen(ses, BoonRarity.Siradan)
            && SealOfferRules.CanDeepen(ses, BoonRarity.Nadir) && SealOfferRules.CanDeepen(ses, BoonRarity.Destansi));
        Check("derinlestirme: Efsane tavan", !SealOfferRules.CanDeepen(ses, BoonRarity.Efsane));

        // Ikiz muhur tek parca: teklifteki nadirlik ne olursa olsun Siradan tutulur, tekrar verilmez, derinlesmez.
        Check("ikiz muhur verilir", KararGrant(owned, BoonId.Dun, BoonRarity.Destansi));
        Eq("ikiz muhur tek parca tutulur", BoonRarity.Siradan, owned[BoonId.Dun]);
        Check("ikiz muhur tekrar verilmez", !KararGrant(owned, BoonId.Dun, BoonRarity.Destansi));
        Eq("ikiz muhur tekrarla yukselmez", BoonRarity.Siradan, owned[BoonId.Dun]);
        bool twinDeepens = false;
        foreach (BoonDef d in SealBoonCatalog.All)
            if (d.IsTwin)
                for (int r = 0; r < 4; r++) if (SealOfferRules.CanDeepen(d, (BoonRarity)r)) twinDeepens = true;
        Check("ikiz muhur hicbir basamakta derinlesmez", !twinDeepens);

        // Normal Muhur teklifi: sahip olunan armagan havuzda degildir; ikizler tekli havuza hic girmez.
        bool ownedOut = true, freeIn = true, twinOut = true;
        foreach (BoonDef d in SealBoonCatalog.All)
        {
            if (d.IsTwin) { if (SealOfferRules.InSealPool(d, false, true) || SealOfferRules.InSealPool(d, true, true)) twinOut = false; continue; }
            if (SealOfferRules.InSealPool(d, true, true)) ownedOut = false;
            if (!SealOfferRules.InSealPool(d, false, true)) freeIn = false;
        }
        Check("sahip olunan armagan teklif havuzunda degil", ownedOut);
        Check("sahip olunmayan armagan teklif havuzunda", freeIn);
        Check("ikiz muhur tekli havuza girmez", twinOut);

        Check("tanimsiz armagan: verilmez, derinlesmez, havuzda degil", !SealOfferRules.GrantsNew(null, false, BoonRarity.Nadir, out _)
            && !SealOfferRules.CanDeepen(null, BoonRarity.Siradan) && !SealOfferRules.InSealPool(null, false, true));
    }

    // ───────────────────────── K26 ─────────────────────────

    private static void KararTeklifKazanim()
    {
        Eq("oda temizlenince verilen odulun satiri", SealOfferRules.EarnOnClear, SealOfferRules.EarnLine(false));
        Eq("giriste verilen odulun (On-Tempo) satiri", SealOfferRules.EarnOnEntry, SealOfferRules.EarnLine(true));
        Check("iki kosul ayri metin", SealOfferRules.EarnOnClear != SealOfferRules.EarnOnEntry);
        foreach (string line in new[] { SealOfferRules.EarnOnClear, SealOfferRules.EarnOnEntry })
            Check("kisa ve tek satir: " + line, line.Length > 0 && line.Length <= 40 && line.IndexOf('\n') < 0, "uzunluk=" + line.Length);
        Check("metin kosulu soyler", SealOfferRules.EarnOnClear.Contains("temizlenince") && SealOfferRules.EarnOnEntry.Contains("girince"));
    }

    // ───────────────────────── K28 ─────────────────────────

    /// <summary>
    /// SealBoonRun.AssignDoors'un zar duzeninin modeli: teklifler sirayla kurulur (her biri zar harcar), garantili teklifin
    /// kapisi hepsinden sonra secilir. place=false eski dizilis (garantili teklif ilk kapida).
    /// </summary>
    private static int[] KararKapiDizilisi(int n, int seed, bool place, out int slot, out int nextDraw)
    {
        var rng = new Random(seed);
        var offers = new int[n];
        for (int i = 0; i < n; i++)
        {
            int draws = 1 + rng.Next(3); // teklif kurulusu degisen sayida zar harcar (Muhurdar, armagan, nadirlik, ikiz)
            int v = 0;
            for (int k = 0; k < draws; k++) v = v * 31 + rng.Next(1000);
            offers[i] = v;
        }
        slot = place ? SealOfferRules.GuaranteedSlot(n, rng) : 0;
        var doors = new int[n];
        for (int p = 0; p < n; p++) doors[p] = offers[SealOfferRules.OfferAt(p, slot)];
        nextDraw = rng.Next();
        return doors;
    }

    private static void KararTeklifKapiYeri()
    {
        // Tek kapi (ve kapisiz): zar atilmaz, garantili teklif o kapida.
        foreach (int n in new[] { 0, 1 })
        {
            var a = new Random(41);
            var b = new Random(41);
            Eq(n + " kapi: yer 0", 0, SealOfferRules.GuaranteedSlot(n, a));
            Eq(n + " kapi: zar harcanmaz", b.Next(), a.Next());
        }

        // Coklu kapi: tek zar, aralik icinde, tohumla tekrarlanir, butun kapilara esit dagilir.
        for (int n = 2; n <= 4; n++)
        {
            var a = new Random(77);
            var b = new Random(77);
            int s = SealOfferRules.GuaranteedSlot(n, a);
            b.Next(n);
            Eq(n + " kapi: tam bir zar harcanir", b.Next(), a.Next());
            Eq(n + " kapi: ayni tohum ayni yer", s, SealOfferRules.GuaranteedSlot(n, new Random(77)));

            const int trials = 6000;
            var hits = new int[n];
            bool inRange = true;
            for (int seed = 0; seed < trials; seed++)
            {
                int slot = SealOfferRules.GuaranteedSlot(n, new Random(seed));
                if (slot < 0 || slot >= n) { inRange = false; break; }
                hits[slot]++;
            }
            Check(n + " kapi: yer aralik icinde", inRange);
            bool even = true;
            float mean = trials / (float)n;
            for (int i = 0; i < n; i++) if (hits[i] < mean * 0.85f || hits[i] > mean * 1.15f) even = false;
            Check(n + " kapi: her kapi esit olasilikla (ilk kapiya yigilma yok)", even, string.Join("/", hits));
        }

        // Yerlestirme: garantili teklif secilen kapida, digerleri kendi sirasinda, hicbir teklif kaybolmaz ya da cogalmaz.
        bool permutation = true, guaranteedAtSlot = true, orderKept = true, slotZeroIsOld = true;
        for (int n = 1; n <= 5; n++)
            for (int slot = 0; slot < n; slot++)
            {
                var seen = new HashSet<int>();
                int last = 0;
                for (int p = 0; p < n; p++)
                {
                    int o = SealOfferRules.OfferAt(p, slot);
                    if (o < 0 || o >= n || !seen.Add(o)) permutation = false;
                    if (p == slot) { if (o != 0) guaranteedAtSlot = false; continue; }
                    if (o <= last) orderKept = false;
                    last = o;
                    if (slot == 0 && o != p) slotZeroIsOld = false;
                }
            }
        Check("yerlestirme: her teklif tam bir kapida", permutation);
        Check("yerlestirme: garantili teklif secilen kapida", guaranteedAtSlot);
        Check("yerlestirme: diger teklifler kendi sirasini korur", orderKept);
        Check("yerlestirme: yer 0 eski dizilisle ayni", slotZeroIsOld);

        // Zar duzeni: kapi yeri zarindan once atilan teklif zarlari ayni kalir (olasiliklar kaymaz); yalniz yer degisir.
        bool sameOffers = true, guaranteedMoved = false, repeatable = true, oneExtraDraw = true, singleUntouched = true;
        for (int n = 1; n <= 4; n++)
            for (int seed = 0; seed < 300; seed++)
            {
                int[] old = KararKapiDizilisi(n, seed, false, out _, out int oldNext);
                int[] now = KararKapiDizilisi(n, seed, true, out int slot, out int nowNext);
                int[] again = KararKapiDizilisi(n, seed, true, out int slot2, out _);
                if (now[slot] != old[0]) sameOffers = false;
                for (int p = 0, o = 1; p < n; p++)
                {
                    if (p == slot) continue;
                    if (now[p] != old[o++]) sameOffers = false;
                }
                if (slot != 0) guaranteedMoved = true;
                if (slot != slot2) repeatable = false;
                for (int p = 0; p < n; p++) if (now[p] != again[p]) repeatable = false;
                if (n == 1 && (nowNext != oldNext || slot != 0)) singleUntouched = false;
                if (n >= 2)
                {
                    // Eski duzende bir zar daha atilirsa akis yeni duzenle ayni yere gelir: fazladan tam bir zar.
                    var probe = new Random(seed);
                    for (int i = 0; i < n; i++) { int draws = 1 + probe.Next(3); for (int k = 0; k < draws; k++) probe.Next(1000); }
                    probe.Next(n);
                    if (probe.Next() != nowNext) oneExtraDraw = false;
                }
            }
        Check("zar duzeni: ayni tohumda teklifler eskisiyle ayni, yalniz yeri degisir", sameOffers);
        Check("zar duzeni: garantili teklif ilk kapidan ayrilabiliyor", guaranteedMoved);
        Check("zar duzeni: ayni tohum ayni dizilis", repeatable);
        Check("zar duzeni: coklu kapida teklif zarlarindan sonra tam bir zar", oneExtraDraw);
        Check("zar duzeni: tek kapida akis eskisiyle birebir", singleUntouched);
    }
}
