using System;
using System.Collections.Generic;
using System.Linq;

// Karar paketi 2026-12-08, "egitim" hatti: K59 (donan saniye elle/otomatik ilerleme, iki adimli bilincli girdi) ve
// K60 (karsilasildi / gosterildi / ogrenildi ayri; ogrenme mekanik basarisindan). Saf kurallar: DonanSaniyeRules.
public static partial class Program
{
    private static readonly DonanSaniyeAn[] KararAnlar = DonanSaniyeRules.Anlar;

    private static DonanSaniyeAn An(string id) => DonanSaniyeRules.Get(id);

    // ───────────────────────── K59 ─────────────────────────
    private static void KararEgitimIlerleme()
    {
        DonanSaniyeAyar ay = DonanSaniyeAyar.Default;
        // Mevcut sayilar degismedi (karar sayi vermedi).
        Check("sure 2,8 sn, koruma 0,35 sn, yazi 0,3 + 0,55 sn (degismedi)", Near(ay.holdSeconds, 2.8f) && Near(ay.skipAfter, 0.35f)
            && Near(ay.typeStart, 0.3f) && Near(ay.typeSeconds, 0.55f));
        Check("yazi 0,3'te baslar", Near(DonanSaniyeRules.TypeProgress(0.3f, ay), 0f) && Near(DonanSaniyeRules.TypeProgress(0.1f, ay), 0f));
        Check("yazi 0,85'te biter", Near(DonanSaniyeRules.TypeProgress(0.85f, ay), 1f) && Near(DonanSaniyeRules.TypeProgress(0.575f, ay), 0.5f));
        Check("otomatik sure yazinin bitisinden uzun (okuma payi kalir)", DonanSaniyeRules.AutoHold(ay) > ay.typeStart + ay.typeSeconds + 1.5f);
        Check("otomatik sure en az 0,6 (mevcut kural)", Near(DonanSaniyeRules.AutoHold(new DonanSaniyeAyar { holdSeconds = 0.1f }), 0.6f));

        // Elle (varsayilan): girdi yoksa an kapanmaz, sure dolsa da.
        var m = new DonanSaniyeAkis();
        bool closed = false;
        for (float t = 0f; t <= 60f; t += 0.05f)
            if (m.Step(t, false, false, ay) != DonanSaniyeAdim.Yok) closed = true;
        Check("elle: girdisiz bir dakika, an hala acik", !closed);
        Check("elle: yazi kendi suresinde tamamlandi", m.TextComplete(60f, ay) && !m.TextForced);

        // Otomatik: sure dolunca kendiliginden kapanir, once degil.
        var a = new DonanSaniyeAkis();
        Eq("otomatik: sure dolmadan kapanmaz", DonanSaniyeAdim.Yok, a.Step(ay.holdSeconds - 0.05f, false, true, ay));
        Eq("otomatik: sure dolunca kapanir", DonanSaniyeAdim.SureDoldu, a.Step(ay.holdSeconds, false, true, ay));

        // Iki adim: yazi surerken ilk bilincli girdi tamamlar, sonraki AYRI girdi kapatir.
        var two = new DonanSaniyeAkis();
        Eq("acilis karesindeki basis sayilmaz", DonanSaniyeAdim.Yok, two.Step(0f, true, false, ay));
        two.Reset();
        for (float t = 0.05f; t < 0.5f; t += 0.05f) two.Step(t, false, false, ay);
        Check("sessizlikten sonra silahlandi", two.Armed);
        Eq("yazi surerken ilk girdi yaziyi tamamlar", DonanSaniyeAdim.MetniTamamla, two.Step(0.5f, true, false, ay));
        Check("yazi tamam, an acik", two.TextComplete(0.5f, ay) && two.TextForced);
        Eq("hemen ardindan gelen basis ayri girdi degil: kapatmaz", DonanSaniyeAdim.Yok, two.Step(0.5f + ay.skipAfter - 0.1f, true, false, ay));
        Eq("girdisiz kare kapatmaz", DonanSaniyeAdim.Yok, two.Step(0.9f, false, false, ay));
        Eq("ayri ikinci girdi kapatir", DonanSaniyeAdim.Kapat, two.Step(0.5f + ay.skipAfter + 0.4f, true, false, ay));

        // Yazi kendiliginden bittiyse tek girdi kapatir.
        var one = new DonanSaniyeAkis();
        for (float t = 0.05f; t < 1.5f; t += 0.05f) one.Step(t, false, false, ay);
        Eq("yazi bittikten sonra tek girdi kapatir", DonanSaniyeAdim.Kapat, one.Step(1.5f, true, false, ay));

        // Basili tutulan tus yeni basis kenari uretmez (cagiran tus bazinda kenar verir): an ne tamamlanir ne kapanir.
        var held = new DonanSaniyeAkis();
        bool any = false;
        for (float t = 0f; t <= 5f; t += 0.05f)
            if (held.Step(t, false, false, ay) != DonanSaniyeAdim.Yok) any = true;
        Check("basili tus (kenar yok): an suruyor", !any);
        Eq("birakip yeniden basinca kapatir (yazi bitmisti)", DonanSaniyeAdim.Kapat, held.Step(5.1f, true, false, ay));

        // Dovusten tasan art arda basislar (saldiri tusuna 0,2 sn arayla basan oyuncu): hicbiri sayilmaz.
        DonanSaniyeAyar slow = ay;
        slow.typeSeconds = 30f; // yazi uzun: "tamamla" ile "kapat" ayirt edilsin
        var mash = new DonanSaniyeAkis();
        bool mashed = false;
        float last = 0f;
        for (float t = 0.1f; t <= 3f; t += 0.2f)
        {
            if (mash.Step(t, true, false, slow) != DonanSaniyeAdim.Yok) mashed = true;
            last = t;
        }
        Check("art arda basislar ani ne tamamlar ne kapatir", !mashed && !mash.TextForced && !mash.Armed);
        Eq("koruma dolmadan gelen basis hala sayilmaz", DonanSaniyeAdim.Yok, mash.Step(last + ay.skipAfter - 0.05f, true, false, slow));
        float quiet = last + ay.skipAfter - 0.05f + ay.skipAfter + 0.01f;
        Eq("sessizlikten sonraki ilk basis yaziyi tamamlar", DonanSaniyeAdim.MetniTamamla, mash.Step(quiet, true, false, slow));
        Eq("sonraki ayri basis kapatir", DonanSaniyeAdim.Kapat, mash.Step(quiet + ay.skipAfter + 0.01f, true, false, slow));

        // Otomatik ilerlemede de ayni girdi kurali; sure yine dolar.
        var au = new DonanSaniyeAkis();
        for (float t = 0.05f; t < 0.5f; t += 0.05f) au.Step(t, false, true, ay);
        Eq("otomatik: ilk girdi yaziyi tamamlar, kapatmaz", DonanSaniyeAdim.MetniTamamla, au.Step(0.5f, true, true, ay));
        Eq("otomatik: sure dolmadan girdisiz kapanmaz", DonanSaniyeAdim.Yok, au.Step(1.5f, false, true, ay));
        Eq("otomatik: okuma suresi korunur (2,8 sn'de kapanir)", DonanSaniyeAdim.SureDoldu, au.Step(ay.holdSeconds, false, true, ay));
        var au2 = new DonanSaniyeAkis();
        for (float t = 0.05f; t < 1.2f; t += 0.05f) au2.Step(t, false, true, ay);
        Eq("otomatik: yazi bittiyse bilincli girdi erken kapatir", DonanSaniyeAdim.Kapat, au2.Step(1.2f, true, true, ay));

        // Sifirlama: yeni an temiz baslar.
        two.Reset();
        Check("Reset: silahsiz, yazi zorlanmamis", !two.Armed && !two.TextForced && !two.TextComplete(0f, ay));
    }

    // ───────────────────────── K60 ─────────────────────────
    private static void KararEgitimUcDurum()
    {
        DonanSaniyeAyar ay = DonanSaniyeAyar.Default;
        DonanSaniyeAn er = An(DonanSaniyeRules.Er);
        Check("otomatik egitim sinirlari ayni (5 kosu, toplam 10, kosu basina 4)", ay.maxRuns == 5 && ay.maxMoments == 10 && ay.perRunCap == 4);

        // Yalniz oldurme: karsilasildi; gosterildi ve ogrenildi DEGIL.
        var kill = new TempoPediaSaveState();
        kill.Add(PediaRules.KillKey("Enemy_Melee"), 200);
        Check("oldurme: karsilasildi", DonanSaniyeRules.Encountered(er, kill));
        Check("oldurme: gosterildi degil", !DonanSaniyeRules.Shown(er, kill));
        Check("oldurme: ogrenildi degil", !DonanSaniyeRules.Learned(er, kill) && DonanSaniyeRules.Successes(er, kill) == 0);
        Eq("oldurme ani kapatmaz", DonanSaniyeRules.Er, DonanSaniyeRules.Pick(KararAnlar, Tehdit("Enemy_Melee"), kill, ay)?.id);
        Check("durum satiri gorunmez (not yazilmadi, an gosterilmedi)", !DonanSaniyeRules.StatusVisible(er, kill));

        // Hic yasanmamis: uc bilgi de yok.
        var empty = new TempoPediaSaveState();
        Check("bos kayit: karsilasilmadi, gosterilmedi, ogrenilmedi", !DonanSaniyeRules.Encountered(er, empty)
            && !DonanSaniyeRules.Shown(er, empty) && !DonanSaniyeRules.Learned(er, empty));

        // Gosterildi: ogrenildi degil.
        var shown = new TempoPediaSaveState();
        DonanSaniyeRules.MarkShown(shown, er);
        Check("gosterildi: karsilasildi ve gosterildi", DonanSaniyeRules.Encountered(er, shown) && DonanSaniyeRules.Shown(er, shown));
        Check("gosterildi: ogrenildi degil", !DonanSaniyeRules.Learned(er, shown));
        Check("gosterilen an icin durum satiri gorunur", DonanSaniyeRules.StatusVisible(er, shown));
        Eq("durum satiri: uc bilgi ayri", "Donan saniye: karşılaşıldı · gösterildi · öğrenilmedi  (dövüşte doğru karşılık 0 / "
            + DonanSaniyeOgrenmeEsik.Er + ")", DonanSaniyeRules.StatusLine(er, shown));
        // "Dene"yi bitirmek de tek basina ogrenildi uretmez.
        shown.MarkTrialDone(er.trialId);
        Check("Dene bitti: ogrenildi degil", !DonanSaniyeRules.Learned(er, shown));

        // Mekanik basarisi: Er'in Parry'lenir darbesine Parry.
        var s = new TempoPediaSaveState();
        int need = DonanSaniyeRules.LearnThreshold(er);
        Check("Er esigi tanimli", need >= 1, need.ToString());
        for (int i = 0; i < need - 1; i++)
            DonanSaniyeRules.NoteFact(s, KararAnlar, Tehdit("Enemy_Melee"), true, PediaRules.KeyParry, null, false);
        Check("esigin altinda ogrenildi degil", need < 2 || !DonanSaniyeRules.Learned(er, s));
        Check("ilk basariyla karsilasildi", need < 2 || DonanSaniyeRules.Encountered(er, s));
        Check("esik dolduran olgu kaydi degistirir",
            DonanSaniyeRules.NoteFact(s, KararAnlar, Tehdit("Enemy_Melee"), true, PediaRules.KeyPerfectParry, null, false));
        Eq("basari sayaci", need, DonanSaniyeRules.Successes(er, s));
        Check("mekanik basarisiyla ogrenildi", DonanSaniyeRules.Learned(er, s));
        Check("ogrenildi ama gosterilmedi (ayri bilgiler)", !DonanSaniyeRules.Shown(er, s) && DonanSaniyeRules.Encountered(er, s));
        Eq("durum satiri: ogrenildi, gosterilmedi", "Donan saniye: karşılaşıldı · gösterilmedi · öğrenildi  (dövüşte doğru karşılık "
            + need + " / " + need + ")", DonanSaniyeRules.StatusLine(er, s));
        Check("ogrenilen tehdit icin durum satiri gorunur", DonanSaniyeRules.StatusVisible(er, s));
        Eq("hic oldurme yok: ogrenme oldurmeye bagli degil", 0, s.Count(PediaRules.KillKey("Enemy_Melee")));

        // Ogrenilmis, gosterilmemis an sessizce kapanir (eski "bilinen" yolunun yeni dayanagi).
        Check("ogrenilen tehdide an secilmez", DonanSaniyeRules.Pick(KararAnlar, Tehdit("Enemy_Melee"), s, ay) == null);
        DonanSaniyeAn closing = DonanSaniyeRules.KnownMatch(KararAnlar, Tehdit("Enemy_Melee"), s, ay);
        Eq("kapanacak an Er", DonanSaniyeRules.Er, closing?.id);
        Check("kapanir", DonanSaniyeRules.MarkKnown(s, closing));
        Check("kapandi: tavana sayilmaz, gosterildi okunmaz, not yazili", s.Count(DonanSaniyeRules.ShownCount) == 0
            && !DonanSaniyeRules.Shown(er, s) && s.Count(DonanSaniyeRules.LineKey(er.id)) == 1 && DonanSaniyeRules.Done(er, s));

        // Yeniden goster: ogrenilmis tehdidin ani da yeniden gelir; ogrenildi bilgisi silinmez.
        DonanSaniyeRules.ResetShown(s, 3);
        Eq("yeniden goster: ogrenilmis Er yine secilir", DonanSaniyeRules.Er, DonanSaniyeRules.Pick(KararAnlar, Tehdit("Enemy_Melee"), s, ay)?.id);
        Check("yeniden goster: sessiz kapanma yok", DonanSaniyeRules.KnownMatch(KararAnlar, Tehdit("Enemy_Melee"), s, ay) == null);
        Check("yeniden goster: ogrenildi ve karsilasildi kalir", DonanSaniyeRules.Learned(er, s) && DonanSaniyeRules.Encountered(er, s)
            && DonanSaniyeRules.Successes(er, s) == need);
        s.Ensure();
        Check("kayit butunlugu (Ensure) yeni bayrak ve sayaclari korur", DonanSaniyeRules.Learned(er, s)
            && s.HasFlag(DonanSaniyeRules.EncounterFlag(er.id)) && s.HasFlag(DonanSaniyeRules.ReteachFlag));
    }

    // ───────────────────────── K60: hangi olgu hangi anin basarisi ─────────────────────────
    private static void KararEgitimBasariOlgusu()
    {
        int Succ(TempoPediaSaveState st, string id) => DonanSaniyeRules.Successes(An(id), st);

        // Yanlis tehdit ya da yanlis karsilik sayilmaz.
        var s = new TempoPediaSaveState();
        DonanSaniyeRules.NoteFact(s, KararAnlar, Tehdit("Enemy_Duelist"), true, PediaRules.KeyParry, null, false);
        Eq("Duellocuya Parry, Er'in basarisi degil", 0, Succ(s, DonanSaniyeRules.Er));
        DonanSaniyeRules.NoteFact(s, KararAnlar, Tehdit("Enemy_Melee"), true, PediaRules.KeyDodge, null, false);
        Eq("Er'in darbesinden Dash, Er aninin (Parry) basarisi degil", 0, Succ(s, DonanSaniyeRules.Er));
        Check("ama Er'le karsilasildi", s.HasFlag(DonanSaniyeRules.EncounterFlag(DonanSaniyeRules.Er)));
        DonanSaniyeRules.NoteFact(s, KararAnlar, Tehdit("Enemy_Melee", parryable: false), true, PediaRules.KeyParry, null, false);
        Eq("Er'in kizil darbesi Er anina sayilmaz", 0, Succ(s, DonanSaniyeRules.Er));
        Check("sahibi bilinmeyen olgu bir sey yazmaz",
            !DonanSaniyeRules.NoteFact(new TempoPediaSaveState(), KararAnlar, Tehdit(null, parryable: false), true, PediaRules.KeyDodge, PediaRules.KeyDodgeRed, true));

        // Hasar (anahtarsiz olgu): karsilasildi, basari degil.
        var hurt = new TempoPediaSaveState();
        Check("isabet eden tehdit kaydi degistirir", DonanSaniyeRules.NoteFact(hurt, KararAnlar, Tehdit("Enemy_Melee"), true, null, null, false));
        Check("isabet: karsilasildi, basari yok", DonanSaniyeRules.Encountered(An(DonanSaniyeRules.Er), hurt) && Succ(hurt, DonanSaniyeRules.Er) == 0);
        Check("ayni olgu ikinci kez bir sey degistirmez", !DonanSaniyeRules.NoteFact(hurt, KararAnlar, Tehdit("Enemy_Melee"), true, null, null, false));

        // Kizil: Parry'lenmez yakin darbeden Dash (dodge + dodge.red ayni olgunun iki okunusu: BIR basari).
        var k = new TempoPediaSaveState();
        DonanSaniyeRules.NoteFact(k, KararAnlar, Tehdit("Enemy_Duelist", parryable: false), true, PediaRules.KeyDodge, PediaRules.KeyDodgeRed, false);
        Eq("kizildan Dash: Kizil +1", 1, Succ(k, DonanSaniyeRules.Kizil));
        DonanSaniyeRules.NoteFact(k, KararAnlar, Tehdit("Enemy_Duelist", parryable: false), true, PediaRules.KeyLastMomentDodge, PediaRules.KeyDodgeRed, false);
        Check("ikinci kizil Dash ile ogrenildi", DonanSaniyeRules.Learned(An(DonanSaniyeRules.Kizil), k) == (DonanSaniyeOgrenmeEsik.Kizil <= 2));
        DonanSaniyeRules.NoteFact(k, KararAnlar, Tehdit("Enemy_OrsParcasi", parryable: false), true, PediaRules.KeyDodge, PediaRules.KeyDodgeRed, false);
        Eq("Ors'un kizilindan Dash: Ors +1", 1, Succ(k, DonanSaniyeRules.Ors));
        Eq("ve kizil kurali da islenir (ayni dogru karsilik)", 3, Succ(k, DonanSaniyeRules.Kizil));
        DonanSaniyeRules.NoteFact(k, KararAnlar, Tehdit("Enemy_Kamikaze", parryable: false, area: true), true, PediaRules.KeyDodge, PediaRules.KeyDodgeArea, false);
        Eq("Kor'un patlamasindan Dash: Kor +1", 1, Succ(k, DonanSaniyeRules.Kor));
        Eq("alan Dash'i kizil sayilmaz", 3, Succ(k, DonanSaniyeRules.Kizil));

        // Mermiler: saptirma isabeti (tehdidin sahibi atan dusman).
        var p = new TempoPediaSaveState();
        DonanSaniyeRules.NoteFact(p, KararAnlar, Tehdit("Enemy_Dasher", projectile: true), true, PediaRules.KeyDeflect, null, false);
        DonanSaniyeRules.NoteFact(p, KararAnlar, Tehdit("Enemy_Caster", projectile: true), true, PediaRules.KeyDeflect, null, false);
        DonanSaniyeRules.NoteFact(p, KararAnlar, Tehdit("Enemy_Deadeye", projectile: true), true, PediaRules.KeyDodge, null, false);
        DonanSaniyeRules.NoteFact(p, KararAnlar, Tehdit("Enemy_Assassin"), true, PediaRules.KeyPerfectParry, null, false);
        Check("Atilgan, Buyucu, Nisanci, Suikastci birer basari", Succ(p, DonanSaniyeRules.Atilgan) == 1 && Succ(p, DonanSaniyeRules.Buyucu) == 1
            && Succ(p, DonanSaniyeRules.Nisanci) == 1 && Succ(p, DonanSaniyeRules.Suikastci) == 1);
        DonanSaniyeRules.NoteFact(p, KararAnlar, Tehdit("Enemy_Dasher", projectile: true), true, PediaRules.KeyParry, null, false);
        Eq("Atilganin mermisine isabetsiz Parry sayilmaz (Dene de yalniz isabeti sayar)", 1, Succ(p, DonanSaniyeRules.Atilgan));

        // Tehditsiz olgu (denge kirma): yalniz turu belli, tehdit sekli sarti olmayan ana.
        var w = new TempoPediaSaveState();
        DonanSaniyeRules.NoteFact(w, KararAnlar, Tehdit("Enemy_Warden", parryable: false), false, PediaRules.KeyBalanceBreak, null, false);
        Eq("Muhafizin dengesi kirildi: Muhafiz +1", 1, Succ(w, DonanSaniyeRules.Muhafiz));
        Check("tehditsiz olgu kizil anini karsilasildi yapmaz", !w.HasFlag(DonanSaniyeRules.EncounterFlag(DonanSaniyeRules.Kizil)));
        DonanSaniyeRules.NoteFact(w, KararAnlar, Tehdit("Enemy_Melee", parryable: false), false, PediaRules.KeyParry, null, false);
        Eq("tehditsiz Parry olgusu Er'e sayilmaz (tehdit sekli bilinmiyor)", 0, Succ(w, DonanSaniyeRules.Er));
        DonanSaniyeRules.NoteFact(w, KararAnlar, Tehdit("Enemy_Melee", parryable: false), false, PediaRules.KeyBalanceBreak, null, false);
        Eq("Er'in dengesi Muhafiz basarisi degil", 1, Succ(w, DonanSaniyeRules.Muhafiz));

        // Muhurlu elit: bilgi ani, basari olgusu yok.
        DonanSaniyeAn muhurlu = An(DonanSaniyeRules.Muhurlu);
        var m = new TempoPediaSaveState();
        DonanSaniyeRules.NoteFact(m, KararAnlar, Tehdit("Enemy_Melee", sealedElite: true), true, PediaRules.KeyParry, null, false);
        Check("muhurlu Er'e Parry: Er +1, Muhurlu karsilasildi", Succ(m, DonanSaniyeRules.Er) == 1 && DonanSaniyeRules.Encountered(muhurlu, m));
        Check("Muhurlu an ogrenildi olamaz (esik 0)", DonanSaniyeRules.LearnThreshold(muhurlu) == 0 && !DonanSaniyeRules.Learned(muhurlu, m));
        DonanSaniyeRules.MarkShown(m, muhurlu);
        Eq("Muhurlu durum satiri ogrenme tasimaz", "Donan saniye: karşılaşıldı · gösterildi", DonanSaniyeRules.StatusLine(muhurlu, m));

        // Esik tablosu: tek yer, her basari olgusu olan anin esigi var; oneri = ayni mekanigin Dene hedefi.
        foreach (DonanSaniyeAn a in KararAnlar)
        {
            PediaTrial t = TempoPediaCatalog.Trial(a.trialId);
            int th = DonanSaniyeRules.LearnThreshold(a);
            if (t == null) { Eq("Dene'siz anin esigi yok: " + a.id, 0, th); continue; }
            Check("esik tanimli: " + a.id, th >= 1, th.ToString());
            Eq("onerilen esik = Dene hedefi (kullanici onayi bekliyor): " + a.id, t.target, th);
            Check("sayilan olgu tanimli: " + a.id, DonanSaniyeRules.SuccessCounts(a, t.counter));
            Check("anin sayfasi bulunur: " + a.id, DonanSaniyeRules.ForPage(a.pageId) == a);
        }
        Check("her sayfada en cok bir an", KararAnlar.Select(x => x.pageId).Distinct().Count() == KararAnlar.Length);
    }

    // ───────────────────────── K60: sonradan karsilasilan tehdide istege bagli yardim ─────────────────────────
    private static void KararEgitimSonradanYardim()
    {
        DonanSaniyeAyar ay = DonanSaniyeAyar.Default;
        PediaTuning tun = PediaTuning.Default;
        DonanSaniyeAn muhafiz = An(DonanSaniyeRules.Muhafiz);
        PediaPage page = TempoPediaCatalog.Get(muhafiz.pageId);
        PediaLine note = page.lines.First(l => l.gate == PediaGate.Moment && l.counter == DonanSaniyeRules.LineKey(muhafiz.id));

        var s = new TempoPediaSaveState();
        Check("ilk kosularda otomatik egitim bitmis degil", !DonanSaniyeRules.AutoExhausted(s, ay, 0) && !DonanSaniyeRules.AutoExhausted(s, ay, ay.maxRuns - 1));
        Check("ilk kosular gecince biter", DonanSaniyeRules.AutoExhausted(s, ay, ay.maxRuns));
        Check("bitince an baslamaz (sinir korunur)", !DonanSaniyeRules.Eligible(true, s, ay, ay.maxRuns, 0, -1f));
        var full = new TempoPediaSaveState();
        full.Add(DonanSaniyeRules.ShownCount, ay.maxMoments);
        Check("toplam tavan dolunca biter", DonanSaniyeRules.AutoExhausted(full, ay, 0));
        Check("kosu tavani gecicidir: otomatik egitim bitmis sayilmaz", !DonanSaniyeRules.AutoExhausted(s, ay, 0)
            && !DonanSaniyeRules.Eligible(true, s, ay, 0, ay.perRunCap, -1f));

        // 7. kosuda ilk kez Muhafiz: an artik gelmez; tehdit cozulunce not deftere yazilir, sayfa Dene'yi tasir.
        s.SetFlag(PediaRules.SeenFlag("Enemy_Warden")); // defter taramasi turu gordu, sayfa acik
        Check("an gosterilmeden not yazili degil", !PediaRules.LineOpen(page, note, s, tun));
        bool exhausted = DonanSaniyeRules.AutoExhausted(s, ay, 7);
        Check("sonradan karsilasma kaydi degistirir", DonanSaniyeRules.NoteFact(s, KararAnlar, Tehdit("Enemy_Warden", parryable: false), true, null, null, exhausted));
        Check("not deftere yazildi (istege bagli yardim)", PediaRules.LineOpen(page, note, s, tun));
        Check("sayfa Dene tasir", !string.IsNullOrEmpty(page.trialId) && TempoPediaCatalog.Trial(page.trialId) != null);
        Check("an gosterilmis sayilmaz, tavana sayilmaz, kapanmaz", !DonanSaniyeRules.Shown(muhafiz, s) && !DonanSaniyeRules.Done(muhafiz, s)
            && s.Count(DonanSaniyeRules.ShownCount) == 0);
        Eq("durum satiri: karsilasildi, gosterilmedi, ogrenilmedi", "Donan saniye: karşılaşıldı · gösterilmedi · öğrenilmedi  (dövüşte doğru karşılık 0 / "
            + DonanSaniyeOgrenmeEsik.Muhafiz + ")", DonanSaniyeRules.StatusLine(muhafiz, s));
        Check("durum satiri gorunur", DonanSaniyeRules.StatusVisible(muhafiz, s));
        Check("ayni tehdit ikinci kez bir sey degistirmez", !DonanSaniyeRules.NoteFact(s, KararAnlar, Tehdit("Enemy_Warden", parryable: false), true, null, null, exhausted));
        // Oyuncu "Yeniden goster" derse an yine gosterilebilir.
        DonanSaniyeRules.ResetShown(s, 7);
        Eq("yeniden goster: Muhafiz ani secilir", DonanSaniyeRules.Muhafiz,
            DonanSaniyeRules.Pick(KararAnlar, Tehdit("Enemy_Warden", parryable: false), s, ay)?.id);

        // Otomatik egitim surerken (ilk kosular) not erken yazilmaz: an gosterilince yazilir.
        var early = new TempoPediaSaveState();
        early.SetFlag(PediaRules.SeenFlag("Enemy_Warden"));
        DonanSaniyeRules.NoteFact(early, KararAnlar, Tehdit("Enemy_Warden", parryable: false), true, null, null, DonanSaniyeRules.AutoExhausted(early, ay, 1));
        Check("ilk kosularda not ani beklemez yazilmaz", !PediaRules.LineOpen(page, note, early, tun) && !DonanSaniyeRules.StatusVisible(muhafiz, early));
        Check("ama karsilasildi", DonanSaniyeRules.Encountered(muhafiz, early));
    }
}
