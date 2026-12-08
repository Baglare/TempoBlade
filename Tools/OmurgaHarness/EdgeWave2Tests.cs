using System;
using System.Collections.Generic;
using System.Text;

// F6 Edge ikinci dalga: Nabiz halkasi yonu/tam tur/Es atlama (C15, C17, C18) ve Bestekar kaydi (C07, C10).
// PulseRing ve SaveManager bu harness'te gercek kaynaklariyla derlenir.
public static partial class Program
{
    private static void EdgeWave2()
    {
        // ── Tam tur: ileri yonde eskisiyle ayni an (Head 0'a donus) ──
        PulseRing r = new PulseRing(new[] { PulseTokenId.Kivilcim, PulseTokenId.Es, PulseTokenId.Yarik, PulseTokenId.Patlama });
        bool[] turns = new bool[8];
        for (int i = 0; i < 8; i++) turns[i] = r.Step().turnCompleted;
        Check("ileri: 4 adimda bir tam tur", !turns[0] && !turns[2] && turns[3] && !turns[4] && turns[7]);
        Eq("ileri: tur sayaci", 2, r.Laps);

        // ── Yon degisimi: onceki yuvalara doner, ayni yuva tekrar adimlanmaz; sallanarak tur yok ──
        PulseRing d = new PulseRing(new[] { PulseTokenId.Kivilcim, PulseTokenId.Yarik, PulseTokenId.Patlama, PulseTokenId.Yanki });
        PulseStep a = d.Step();       // yuva 0
        PulseStep b = d.Step();       // yuva 1
        d.Reverse();
        PulseStep c = d.Step();       // geri: yuva 0
        Check("ters: onceki yuva", a.slot == 0 && b.slot == 1 && c.slot == 0, "c=" + c.slot);
        Eq("ters: yon -1", -1, d.Direction);
        PulseStep e = d.Step();       // yuva 3 (sararak)
        Eq("ters: geriye sarar", 3, e.slot);
        d.Reverse();
        PulseStep f = d.Step();
        Eq("ileri yeniden: kaldigi yerden (yuva 0)", 0, f.slot);
        // Head 0 civarinda ileri-geri sallanmak tur saymaz.
        PulseRing w = new PulseRing(new[] { PulseTokenId.Kivilcim, PulseTokenId.Yarik, PulseTokenId.Patlama, PulseTokenId.Yanki });
        int wobbleTurns = 0;
        for (int i = 0; i < 6; i++)
        {
            if (w.Step().turnCompleted) wobbleTurns++;
            w.Reverse();
        }
        Eq("sallanma: tam tur yok", 0, wobbleTurns);
        PulseRing back = new PulseRing(new[] { PulseTokenId.Kivilcim, PulseTokenId.Yarik, PulseTokenId.Patlama });
        back.Reverse();
        int backTurns = 0;
        for (int i = 0; i < 6; i++) if (back.Step().turnCompleted) backTurns++;
        Eq("geri yonde de halka uzunlugu kadar adim = tur", 2, backTurns);

        // ── C17: Es yuvasi atlanir, jeton yuvasi atlanmaz; tur sayimi bozulmaz ──
        PulseRing s = new PulseRing(new[] { PulseTokenId.Kivilcim, PulseTokenId.Es, PulseTokenId.Yarik, PulseTokenId.Patlama });
        s.Step(true);                       // yuva 0 jeton: atlama yok
        Check("siradaki Es", s.NextIsRest);
        PulseStep sk = s.Step(true);        // Es atlanir, yuva 2
        Check("Es atlandi, sonraki yuva adimlandi", sk.skippedRest && sk.slot == 2 && sk.fired);
        PulseStep last = s.Step(false);     // yuva 3: tur tamam (4 yuva = 4 adim sayildi)
        Check("atlama turu kisaltmaz ama kaybetmez", last.turnCompleted && last.slot == 3);
        PulseRing tail = new PulseRing(new[] { PulseTokenId.Kivilcim, PulseTokenId.Yarik, PulseTokenId.Es });
        tail.Step(); tail.Step();
        PulseStep wrap = tail.Step(true);   // son yuva Es atlanir, yuva 0'a sarar: tur yine sayilir
        Check("sondaki Es atlanip sarinca tur sayilir", wrap.skippedRest && wrap.slot == 0 && wrap.turnCompleted);

        // ── Oda gecisi: hafizadan geri yukleme ileri yonde ve eski tur noktasinda ──
        PulseRing m = new PulseRing(new[] { PulseTokenId.Kivilcim, PulseTokenId.Yarik, PulseTokenId.Patlama, PulseTokenId.Yanki });
        m.Reverse();
        m.Restore(2, m.CopyRest());
        Eq("geri yukleme ileri yon", 1, m.Direction);
        m.Step();
        Check("geri yukleme: tur eski noktada (Head 0'a donus)", m.Step().turnCompleted);

        // ── Bestekar kaydi ──
        ComposerSaveState cs = new ComposerSaveState();
        cs.alternates = null;
        cs.suites = null;
        cs.Ensure();
        Check("eski kayit: bos bloklar", cs.alternates != null && cs.suites != null && cs.alternates.Count == 0);
        cs.SetAlternate("duraksama", "0120");
        cs.SetAlternate("duraksama", "0130");
        Eq("alternatif: kalip basina tek secim (son yazilan)", "0130", cs.GetAlternate("duraksama"));
        cs.SetAlternate("duraksama", null);
        Check("alternatif: kaldirilinca asil dizi", cs.GetAlternate("duraksama") == null);
        cs.SetSuite("Sword", new List<string> { "sokul", "karsilik", "duraksama" });
        Eq("beste: silah turu basina", "sokul,karsilik,duraksama", string.Join(",", cs.GetSuite("Sword")));
        Check("beste: baska silah turu bos", cs.GetSuite("Greatsword").Count == 0);
        cs.alternates.Add("bozuk");
        cs.alternates.Add("x:1");
        cs.alternates.Add("x:2");
        cs.suites.Add("Sword|a,b,c");
        cs.Ensure();
        cs.Ensure(); // idempotent
        Check("temizlik: bozuk satir atilir, tekrar edenden son kalir", !cs.alternates.Contains("bozuk") && cs.GetAlternate("x") == "2" && cs.alternates.Count == 1);
        Eq("temizlik: ayni silah turunun son bestesi", "a,b,c", string.Join(",", cs.GetSuite("Sword")));
        SaveData sd = new SaveData();
        sd.composer = null;
        sd.EnsureProgressionState();
        Check("SaveData: eksik blok olusturulur", sd.composer != null && sd.composer.alternates != null);
        StringBuilder why = new StringBuilder();
        Check("ComposerSaveState JsonUtility ile uyumlu sekil", JsonShapeOk(typeof(ComposerSaveState), new HashSet<Type>(), why), why.ToString());

        HiddenSynergySave();
    }

    // Gizli Sinerji kesif kaydi (SaveData.synergies) ve Capraz Nabiz jeton ailesi eslemesinin gercek enum ile uyumu.
    private static void HiddenSynergySave()
    {
        HiddenSynergySaveState h = new HiddenSynergySaveState();
        Check("sinerji: ilk kesif yazar", h.MarkDiscovered("kirik_yansima"));
        Check("sinerji: ikinci kesif degisiklik yapmaz", !h.MarkDiscovered("kirik_yansima") && h.discovered.Count == 1);
        Check("sinerji: bos kimlik yazilmaz", !h.MarkDiscovered("") && !h.MarkDiscovered(null));
        Check("sinerji: kesif okunur", h.IsDiscovered("kirik_yansima") && !h.IsDiscovered("sakli_irade"));
        h.discovered.Add("kirik_yansima");
        h.discovered.Add("");
        h.discovered.Add("gelecek_sinerji");
        h.Ensure();
        h.Ensure(); // idempotent
        Check("sinerji: temizlik tekrar ve bosu atar, bilinmeyeni korur",
            h.discovered.Count == 2 && h.discovered[0] == "kirik_yansima" && h.discovered[1] == "gelecek_sinerji");
        h.discovered = null;
        h.Ensure();
        Check("sinerji: null liste onarilir", h.discovered != null && h.discovered.Count == 0);

        SaveData sd = new SaveData();
        Check("SaveData: yeni kayitta bos sinerji blogu", sd.synergies != null && sd.synergies.discovered.Count == 0);
        sd.synergies = null;
        sd.EnsureProgressionState();
        sd.EnsureProgressionState();
        Check("SaveData: eski kayitta eksik sinerji blogu olusturulur", sd.synergies != null && sd.synergies.discovered != null);
        Check("SaveData: sinerji blogu kesif tutar", sd.synergies.MarkDiscovered("saf_yansima") && sd.synergies.IsDiscovered("saf_yansima"));
        StringBuilder why = new StringBuilder();
        Check("HiddenSynergySaveState JsonUtility ile uyumlu sekil", JsonShapeOk(typeof(HiddenSynergySaveState), new HashSet<Type>(), why), why.ToString());
        Check("SaveData.synergies alani serilesen tipte", typeof(SaveData).GetField("synergies").FieldType == typeof(HiddenSynergySaveState));

        // CrossPulseRules int eslemesi gercek PulseTokenId sayilariyla ayni.
        Check("Capraz Nabiz: Kivilcim tempo", CrossPulseRules.FamilyOfToken((int)PulseTokenId.Kivilcim) == PulseFamily.Tempo);
        Check("Capraz Nabiz: Yarik/Patlama/Kanatma/Yanki saldiri",
            CrossPulseRules.FamilyOfToken((int)PulseTokenId.Yarik) == PulseFamily.Attack && CrossPulseRules.FamilyOfToken((int)PulseTokenId.Patlama) == PulseFamily.Attack
            && CrossPulseRules.FamilyOfToken((int)PulseTokenId.Kanatma) == PulseFamily.Attack && CrossPulseRules.FamilyOfToken((int)PulseTokenId.Yanki) == PulseFamily.Attack);
        Check("Capraz Nabiz: Aclik ve Nefes iyilesme",
            CrossPulseRules.FamilyOfToken((int)PulseTokenId.Aclik) == PulseFamily.Healing && CrossPulseRules.FamilyOfToken((int)PulseTokenId.Nefes) == PulseFamily.Healing);
        Check("Capraz Nabiz: Durus ve Okuma savunma",
            CrossPulseRules.FamilyOfToken((int)PulseTokenId.Durus) == PulseFamily.Defence && CrossPulseRules.FamilyOfToken((int)PulseTokenId.Okuma) == PulseFamily.Defence);
        Check("Capraz Nabiz: Sogukkanlilik tempo, Es ailesiz",
            CrossPulseRules.FamilyOfToken((int)PulseTokenId.Sogukkanlilik) == PulseFamily.Tempo && CrossPulseRules.FamilyOfToken((int)PulseTokenId.Es) == PulseFamily.None);
        bool allKnown = true;
        foreach (PulseTokenId id in PulseTokens.All)
            if (id != PulseTokenId.Es && CrossPulseRules.FamilyOfToken((int)id) == PulseFamily.None) allKnown = false;
        Check("Capraz Nabiz: her jetonun ailesi var", allKnown);
    }
}

// Dorduncu dis inceleme (madde 8): Senkop turu jetondan once kapatir; oda gecisi gercek ziyaret maskesini tasir.
public static partial class Program
{
    private static void ReviewFix4Pulse()
    {
        // Nefes -> Durus -> Es: son Es atlaninca eski tur, yeni turun Nefes'i atesmeden ONCE kapanir.
        PulseRing h = new PulseRing(new[] { PulseTokenId.Nefes, PulseTokenId.Durus, PulseTokenId.Es });
        h.Step(); h.Step();
        PulseStep sk = h.Step(true);
        Check("Senkop: atlanan Es turu jetondan once kapatir", sk.skippedRest && sk.lapClosedBeforeStep && sk.turnCompleted);
        Check("Senkop: atesleyen Nefes yeni turun ilk adimi", sk.slot == 0 && sk.fired && h.VisitedSinceTurn == 1);
        Eq("Senkop: tek tur sayildi", 1, h.Laps);
        PulseRing plain = new PulseRing(new[] { PulseTokenId.Nefes, PulseTokenId.Durus, PulseTokenId.Es });
        plain.Step(); plain.Step();
        PulseStep normal = plain.Step();
        Check("atlamasiz turda kapanis adimin kendisinde", normal.turnCompleted && !normal.lapClosedBeforeStep);

        // Ters yonde ilerlemis halka: oda gecisi gercek ziyaret maskesini ve yonu tasir (Head'den maske turetilmez; K18).
        PulseRing rev = new PulseRing(new[] { PulseTokenId.Kivilcim, PulseTokenId.Yarik, PulseTokenId.Patlama, PulseTokenId.Yanki });
        rev.Reverse();
        PulseStep first = rev.Step(); // ters yonde yuva 2
        Eq("ters yonde ilk adim yuva 2", 2, first.slot);
        PulseRing next = new PulseRing(rev.Steps);
        next.Restore(rev.Head, rev.CopyRest(), rev.VisitedMask, rev.Laps, rev.Direction);
        Eq("geri yukleme: yalniz gercekten ziyaret edilen yuva", 1 << 2, next.VisitedMask);
        Eq("geri yukleme: ters yon korunur", -1, next.Direction);
        bool early = false;
        for (int i = 0; i < 2; i++) early |= next.Step().turnCompleted; // ters yonde yuva 1, 0
        Check("ziyaret edilmemis yuva sayilmaz: 2 adimda tur yok", !early);
        Check("eksik yuva (3) adimlaninca tur tamam", next.Step().turnCompleted);
    }
}
