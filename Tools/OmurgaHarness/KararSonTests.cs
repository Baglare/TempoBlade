using System;
using System.Collections.Generic;
using System.Linq;

// Son kullanici kararlari (Docs/design/kaynak-kod-inceleme-son-kararlar-2026-12-09.md): K60 Muhurlu esigi 0'in anlami ve
// K43.2 diyalog sirasi. Oldurme sahipligi ve odulu (K08.2, K34) OverhaulHarness/KararOldurmeTests.cs icindedir.
public static partial class Program
{
    // K60: Muhurlu esik 0 "bilgi ani"dir. 0, "sifir basariyla ogrenildi" demek DEGILDIR: hicbir yoldan ogrenildi olamaz.
    private static void KararSonMuhurluEsik()
    {
        DonanSaniyeAn muhurlu = DonanSaniyeRules.Get(DonanSaniyeRules.Muhurlu);
        Check("Muhurlu an tanimli, Dene'siz ve esigi 0", muhurlu != null && string.IsNullOrEmpty(muhurlu.trialId)
            && DonanSaniyeOgrenmeEsik.Of(DonanSaniyeRules.Muhurlu) == 0 && DonanSaniyeRules.LearnThreshold(muhurlu) == 0);

        // Bos kayit: esik 0 "0 >= 0" diye kendiliginden ogrenildi sayilmaz.
        var bos = new TempoPediaSaveState();
        Check("bos kayitta Muhurlu ogrenildi degil", !DonanSaniyeRules.Learned(muhurlu, bos) && !DonanSaniyeRules.LearnedCloses(muhurlu, bos));

        // Gercek olgular: muhurlu elite karsi her sayac anahtari; Muhurlu anin basari sayaci artmaz.
        string[] keys = { PediaRules.KeyParry, PediaRules.KeyDodge, PediaRules.KeyBalanceBreak };
        var s = new TempoPediaSaveState();
        foreach (string k in keys)
            for (int i = 0; i < 5; i++)
                DonanSaniyeRules.NoteFact(s, DonanSaniyeRules.Anlar, Tehdit("Enemy_Melee", sealedElite: true), true, k, null, false);
        Check("muhurlu elite karsi olgular Muhurlu ani karsilasildi yapar", DonanSaniyeRules.Encountered(muhurlu, s));
        Eq("hicbir olgu Muhurlu basari sayacini artirmaz", 0, DonanSaniyeRules.Successes(muhurlu, s));
        Check("olgulardan sonra da ogrenildi degil", !DonanSaniyeRules.Learned(muhurlu, s) && !DonanSaniyeRules.LearnedCloses(muhurlu, s));

        // Bozuk / elle yazilmis kayit: basari sayaci dolu olsa bile esik 0 ogrenildi uretmez, an sessizce kapanmaz.
        var forged = new TempoPediaSaveState();
        for (int i = 0; i < 20; i++) forged.Add(DonanSaniyeRules.SuccessKey(DonanSaniyeRules.Muhurlu));
        Eq("elle yazilmis sayac okunur", 20, DonanSaniyeRules.Successes(muhurlu, forged));
        Check("elle yazilmis sayac Muhurlu'yu ogrenildi yapmaz", !DonanSaniyeRules.Learned(muhurlu, forged));
        Check("ogrenildi olmayan an sessizce kapanmaz", !DonanSaniyeRules.LearnedCloses(muhurlu, forged));
        forged.SetFlag(DonanSaniyeRules.EncounterFlag(DonanSaniyeRules.Muhurlu));
        DonanSaniyeRules.MarkShown(forged, muhurlu);
        Eq("durum satiri ogrenme tasimaz (sayac dolu olsa da)", "Donan saniye: karşılaşıldı · gösterildi",
            DonanSaniyeRules.StatusLine(muhurlu, forged));

        // Muhurlu disinda her anin esigi pozitif ve bir Dene'ye bagli: 0 yalniz bilgi aninda.
        foreach (DonanSaniyeAn a in DonanSaniyeRules.Anlar)
        {
            if (a.id == DonanSaniyeRules.Muhurlu) continue;
            Check("esik pozitif: " + a.id, DonanSaniyeRules.LearnThreshold(a) > 0, "esik=" + DonanSaniyeRules.LearnThreshold(a));
        }
        Eq("onaylanan baslangic esikleri", "3,2,2,2,2,2,2,2,1,0", string.Join(",", new[]
        {
            DonanSaniyeOgrenmeEsik.Er, DonanSaniyeOgrenmeEsik.Atilgan, DonanSaniyeOgrenmeEsik.Buyucu, DonanSaniyeOgrenmeEsik.Kor,
            DonanSaniyeOgrenmeEsik.Kizil, DonanSaniyeOgrenmeEsik.Nisanci, DonanSaniyeOgrenmeEsik.Suikastci, DonanSaniyeOgrenmeEsik.Ors,
            DonanSaniyeOgrenmeEsik.Muhafiz, DonanSaniyeOgrenmeEsik.Muhurlu
        }));
    }

    // K43.2: ilk gecerli son korunur; besinci dize sonradan gelirse Ozan'in sahnesi gorev sirasina uyar.
    private static void KararSonDizeSirasi()
    {
        Eq("dize 1-4 her zaman kendi sahnesi", "gumus:dize-3", IliskiDirector.VerseScene(3, true));
        Eq("besinci dize, gorev sonu henuz yok: eski sahne", "gumus:dize-5", IliskiDirector.VerseScene(IliskiRules.VerseCount, false));
        Eq("besinci dize, gorev sonu yazilmis: siraya uyan sahne", "gumus:dize-5-son", IliskiDirector.VerseScene(IliskiRules.VerseCount, true));

        DialogueBook ozan = IliskiBook(NpcIds.Ozan);
        Check("Ozan kitabi hatasiz", ozan.errors.Count == 0, string.Join(" | ", ozan.errors));
        DialogueScene eski = ozan.Scene("gumus:dize-5"), yeni = ozan.Scene("gumus:dize-5-son");
        Check("iki sahne de kitapta", eski != null && yeni != null);
        if (eski != null && yeni != null)
        {
            string eskiMetin = string.Join(" ", eski.steps.Select(x => x.text)), yeniMetin = string.Join(" ", yeni.steps.Select(x => x.text));
            Check("ayni dize iki sahnede de soylenir", eskiMetin.Contains("dokuzuncunun sesi yok") && yeniMetin.Contains("dokuzuncunun sesi yok"));
            Check("eski sahne son boss'a goturmeyi ister", eskiMetin.Contains("götürmen lazım"));
            Check("yeni sahne yerine gelmis istegi yeniden istemez", !yeniMetin.Contains("götürmen lazım") && !yeniMetin.Contains("bulacaksın"));
        }

        string first = IliskiRules.EndingKey("Human", "KillOther");
        // Sira A: bes dize ONCE, gorev sonu SONRA: besinci dize eski sahneyle gelir (istek henuz yerine gelmedi).
        var a = FreshIliski();
        a.Get(NpcIds.Ozan).unlocked = true;
        List<string> qa = null;
        for (int i = 0; i < IliskiRules.VerseCount; i++) qa = IliskiDirector.OnBossDefeated(a, "Boss_a" + i);
        Check("sira A: besinci dize eski sahne", qa.Contains("ozan:gumus:dize-5") && !qa.Contains("ozan:gumus:dize-5-son"), string.Join(",", qa));
        Check("sira A: son dize hazir degil (gorev sonu yok)", !a.Get(NpcIds.Ozan).finaleReady && !IliskiRules.FinalVerseReady(a));

        // Sira B: gorev sonu ONCE (dort dize), besinci dize SONRA: yeni sahne; ilk sonun kilidi ayni.
        var b = FreshIliski();
        b.Get(NpcIds.Ozan).unlocked = true;
        for (int i = 0; i < IliskiRules.VerseCount - 1; i++) IliskiDirector.OnBossDefeated(b, "Boss_b" + i);
        IliskiDirector.OnStoryEvent(b, HikayeOlaylari.SonGoruldu, first, 5, true);
        string kilit = b.finalVerse;
        List<string> qb = IliskiDirector.OnBossDefeated(b, "Boss_b_son");
        Check("sira B: besinci dize siraya uyan sahne", qb.Contains("ozan:gumus:dize-5-son") && !qb.Contains("ozan:gumus:dize-5"), string.Join(",", qb));
        Check("sira B: dize sahibinin gumusu yine acilir", qb.Any(x => x.EndsWith(":gumus:ozan-dizesi")), string.Join(",", qb));
        Check("sira B: ilk sonun kilidi degismedi, son dize hazir", b.finalVerse == kilit && kilit == first && b.Get(NpcIds.Ozan).finaleReady
            && b.Get(NpcIds.Ozan).questStep == 3);
        // Ayni boss ikinci kez: dize ve sahne tekrarlanmaz.
        List<string> again = IliskiDirector.OnBossDefeated(b, "Boss_b_son");
        Check("sira B: ayni boss dizeyi ve sahneyi tekrarlamaz", again.Count == 0 && b.versesRecovered == IliskiRules.VerseCount, string.Join(",", again));
    }
}
