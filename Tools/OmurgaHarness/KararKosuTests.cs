using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

// Onaylanan tasarim kararlari, kosu hatti (Docs/design/kaynak-kod-inceleme-acik-kararlar-2026-12-08.md):
// K18 Ters Nabiz yonu oda gecisinde korunur, yeni kosu ileri baslar; K09 ileri surumlu (korunan) kayit silinmez;
// K10/K31 run bitisinde banka bir kez yatar. (K25 karsilasma tohumu: Tools/OverhaulHarness/KararKosuTests.cs.)
// PulseRingController / SaveManager / EconomyManager MonoBehaviour oldugu icin kullandiklari saf kapilar sinanir
// (PulseRing.Restore, SaveFileIO.TryDelete, RunResourceBankState).
public static partial class Program
{
    // ───────────────────────── K18 ─────────────────────────

    // Oda gecisi: yeni sahnenin halkasi ayni adimlarla bastan kurulur (SetSteps -> Reset), sonra halka hafizasindan geri
    // yuklenir. PulseRingController.SaveMemory'nin yazdigi ve LoadHeart'in okudugu alanlarin aynisi.
    private static PulseRing KararKosuOdaGecisi(PulseRing from)
    {
        PulseRing next = new PulseRing(from.Steps);
        next.Restore(from.Head, from.CopyRest(), from.VisitedMask, from.Laps, from.Direction);
        return next;
    }

    // Halkanin sonraki adimlarinin izi: yuva, ates/dinlenme/sessiz, tur kapanisi.
    private static string KararKosuIz(PulseRing ring, int count)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < count; i++)
        {
            PulseStep s = ring.Step();
            sb.Append(s.slot).Append(s.fired ? '!' : (s.resting ? 'z' : '-')).Append(s.turnCompleted ? "T " : " ");
        }
        return sb.ToString();
    }

    private static bool KararKosuAyniDurum(PulseRing a, PulseRing b)
    {
        if (a.Head != b.Head || a.Direction != b.Direction || a.Laps != b.Laps || a.VisitedMask != b.VisitedMask) return false;
        for (int i = 0; i < PulseRing.MaxSteps; i++)
            if (a.GetRest(i) != b.GetRest(i)) return false;
        return true;
    }

    private static void KararKosuTersNabiz()
    {
        // Aclik dinlenen jetondur (restSteps 1): dinlenme durumu da gecisle tasinmali.
        PulseTokenId[] demonSteps = { PulseTokenId.Kivilcim, PulseTokenId.Es, PulseTokenId.Yarik, PulseTokenId.Patlama, PulseTokenId.Aclik };

        // Ileri iki adim, yon cevrilir, ters yonde bir adim, sonra oda gecisi.
        PulseRing room1 = new PulseRing(demonSteps);
        room1.Step(); room1.Step();
        room1.Reverse();
        PulseStep back = room1.Step();
        Eq("ters yonde ilk adim: son adimlanan yuvanin bir oncesi", 0, back.slot);
        PulseRing room2 = KararKosuOdaGecisi(room1);
        Eq("oda gecisi: ters yon korunur", -1, room2.Direction);
        Check("oda gecisi: head, dinlenme, ziyaret maskesi ve tur ayni", KararKosuAyniDurum(room1, room2));
        string expected = KararKosuIz(room1, 14);
        Eq("oda gecisinden sonra halka ayni yuvadan ayni yonde surer", expected, KararKosuIz(room2, 14));
        Check("iz gercekten ters yonde (yuva 4, 3, 2...)", expected.StartsWith("4", StringComparison.Ordinal) && expected.Contains("T"), expected);
        Check("14 adim sonra durum yine ayni (tur sayaci dahil)", KararKosuAyniDurum(room1, room2) && room2.Laps >= 2);

        // Yon cevrildikten hemen sonra (adim atilmadan) gecis: siradaki yuva ayni.
        PulseRing fresh = new PulseRing(demonSteps);
        fresh.Step(); fresh.Step(); fresh.Step();
        fresh.Reverse();
        PulseRing freshNext = KararKosuOdaGecisi(fresh);
        Eq("cevirip hemen gecis: siradaki yuva ayni", fresh.Step().slot, freshNext.Step().slot);

        // Ust uste gecisler yonu tasimaya devam eder; gecisten sonra tekrar cevirmek ileriye dondurur.
        PulseRing a = new PulseRing(demonSteps);
        PulseRing b = new PulseRing(demonSteps);
        a.Step(); b.Step();
        a.Reverse(); b.Reverse();
        b = KararKosuOdaGecisi(b);
        a.Step(); b.Step();
        b = KararKosuOdaGecisi(b);
        Eq("iki gecis sonra da ters", -1, b.Direction);
        a.Reverse(); b.Reverse();
        b = KararKosuOdaGecisi(b);
        Eq("gecisten sonra yeniden cevirme: ileri", 1, b.Direction);
        Eq("cevir-gecis-cevir: gecissiz halkayla ayni iz", KararKosuIz(a, 11), KararKosuIz(b, 11));

        // K57: gecisten sonra ters yonde atilan adimin parlayan yuvasi dogru.
        PulseRing hud = new PulseRing(demonSteps);
        hud.Step(); hud.Reverse();
        hud = KararKosuOdaGecisi(hud);
        PulseStep flashed = hud.Step();
        Eq("gecisten sonra ters adimda parlayan yuva (SteppedSlot)", flashed.slot, PulseRing.SteppedSlot(hud.Head, hud.Direction, hud.Steps.Count));

        // Ileri yonde (hic cevrilmemis) halka: gecis eskisi gibi.
        PulseRing fwd = new PulseRing(demonSteps);
        fwd.Step(); fwd.Step(); fwd.Step();
        PulseRing fwdNext = KararKosuOdaGecisi(fwd);
        Eq("ileri halka gecisten sonra ileri", 1, fwdNext.Direction);
        Eq("ileri halka: gecis izi ayni", KararKosuIz(fwd, 12), KararKosuIz(fwdNext, 12));

        // Iki kalp bagimsiz: her kalbin yonu kendi hafizasindan gelir.
        PulseRing demon = new PulseRing(PulseRing.DefaultDemonSteps);
        PulseRing human = new PulseRing(PulseRing.DefaultHumanSteps);
        demon.Step(); human.Step();
        demon.Reverse(); // yalniz Iblis
        PulseRing demon2 = KararKosuOdaGecisi(demon);
        PulseRing human2 = KararKosuOdaGecisi(human);
        Check("yalniz Iblis cevrildi: Iblis ters, Insan ileri", demon2.Direction == -1 && human2.Direction == 1);
        Check("Insan Kalbi durumu Iblis'in yonunden etkilenmez", KararKosuAyniDurum(human, human2));
        human2.Reverse(); // sonraki odada yalniz Insan
        demon2.Reverse();
        PulseRing demon3 = KararKosuOdaGecisi(demon2);
        PulseRing human3 = KararKosuOdaGecisi(human2);
        Check("sonra Iblis ileri, Insan ters", demon3.Direction == 1 && human3.Direction == -1);

        // Yeni kosu: hafiza silinir, halka geri yuklenmez; SetSteps/Reset ileri yonde bastan baslatir.
        PulseRing newRun = new PulseRing(room2.Steps);
        Check("yeni kosu: ileri yon, bastan", newRun.Direction == 1 && newRun.Head == 0 && newRun.Laps == 0 && newRun.VisitedMask == 0);
        room2.SetSteps(room2.Steps);
        Check("halka duzenlenince (SetSteps) yon ileriye doner", room2.Direction == 1 && room2.Head == 0);

        // Bilinmeyen yon degeri ileri sayilir; negatif geri.
        PulseRing odd = new PulseRing(demonSteps);
        odd.Restore(2, null, 0, 0, 0);
        Eq("yon 0 -> ileri", 1, odd.Direction);
        odd.Restore(2, null, 0, 0, 7);
        Eq("yon 7 -> ileri", 1, odd.Direction);
        odd.Restore(2, null, 0, 0, -7);
        Eq("yon -7 -> geri", -1, odd.Direction);
        Eq("geri yuklenen head korunur", 2, odd.Head);
    }

    // ───────────────────────── K09 ─────────────────────────
    private static void KararKosuKayitSilme()
    {
        string dir = Path.Combine(Path.GetTempPath(), "omurga-karar-kosu-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            // Diskte daha yeni build'in kaydi: Load yazmayi kapatti (writesBlocked). Silme de ayni kapidan gecer.
            string path = Path.Combine(dir, "save.json");
            const string newer = "{ \"saveVersion\": 99, \"yeniAlan\": \"bu build bilmiyor\" }";
            File.WriteAllText(path, newer);
            bool blocked = SaveMigrations.IsFromFuture(new SaveData { saveVersion = SaveMigrations.CurrentVersion + 1 });
            Check("ileri surum: silme reddedilir", !SaveFileIO.TryDelete(path, ref blocked));
            Check("ileri surum: dosya yerinde ve ayni", File.Exists(path) && File.ReadAllText(path) == newer);
            Check("ileri surum: koruma surer, ikinci silme de reddedilir", blocked && !SaveFileIO.TryDelete(path, ref blocked) && File.Exists(path));
            Check("ileri surum: silme denemesinden sonra yazma hala kapali", !MimariKosuTrySave(path, "{ \"saveVersion\": 3 }", ref blocked) && File.ReadAllText(path) == newer);

            // Korunmayan (guncel surum) kayit eskisi gibi silinir.
            string cpath = Path.Combine(dir, "guncel.json");
            File.WriteAllText(cpath, "guncel");
            bool cBlocked = false;
            Check("guncel surum: silinir", SaveFileIO.TryDelete(cpath, ref cBlocked) && !File.Exists(cpath) && !cBlocked);
            Check("silinen kaydin yerine yenisi yazilir", MimariKosuTrySave(cpath, "yeni", ref cBlocked) && File.ReadAllText(cpath) == "yeni");

            // Dosya yokken: silinecek bir sey yok, basarili sayilir; koruma acik kaldiysa kalkar.
            string npath = Path.Combine(dir, "yok.json");
            bool nBlocked = false;
            Check("dosya yokken silme basarili sayilir", SaveFileIO.TryDelete(npath, ref nBlocked) && !File.Exists(npath));
            bool gone = true;
            Check("korunan dosya artik yoksa silme serbest ve koruma kalkar", SaveFileIO.TryDelete(npath, ref gone) && !gone);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (Exception) { }
        }
    }

    // ───────────────────────── K10 / K31 ─────────────────────────
    private static void KararKosuBitisSirasi()
    {
        // EnemyBase.Die: altin bankaya, sonra oda bildirimi (son odada EndRun). Son dusmanin altini yatirmadan once bankadadir.
        RunResourceBankState bank = new RunResourceBankState();
        bank.AddAmount(ProgressionResourceType.Gold, 30);
        bank.AddAmount(ProgressionResourceType.Gold, 12); // odayi kapatan son dusman
        int wallet = 100;
        // RunResourceBankService.DepositAllToPersistent ile ayni adimlar (run basina bir kez).
        if (!bank.wasDepositedThisRun)
        {
            wallet += bank.GetAmount(ProgressionResourceType.Gold);
            bank.wasDepositedThisRun = true;
        }
        Eq("son dusmanin altini bitisle birlikte yatar", 142, wallet);

        // Ikinci EndRun (run sonu ekrani) bankayi yeniden yatirmaz: banka yatirilan tutari silmez.
        if (!bank.wasDepositedThisRun) wallet += bank.GetAmount(ProgressionResourceType.Gold);
        Eq("ikinci bitis cagrisi altini iki kez yatirmaz", 142, wallet);
        Eq("banka run toplamini gostermeye devam eder (rapor)", 42, bank.GetAmount(ProgressionResourceType.Gold));

        // Bitisten sonra bankaya giren kaynak "yatirildi" bayragini sifirlar ve banka TOPLAMI tutar: banka korlemesine
        // yeniden yatirilsaydi butun run altini ikinci kez yazilirdi. EconomyManager.EndRun bu yuzden tekrar cagrida
        // yalniz run envanterini tasir (runDepositCommitted).
        bank.AddAmount(ProgressionResourceType.Gold, 5);
        Check("gec kaynak bayragi sifirlar, banka toplami tutar", !bank.wasDepositedThisRun && bank.GetAmount(ProgressionResourceType.Gold) == 47);

        // Yeni run: banka sifirdan baslar, onceki run'in altini tasinmaz.
        bank.Clear();
        Check("yeni run bankasi bos", bank.GetAmount(ProgressionResourceType.Gold) == 0 && !bank.wasDepositedThisRun);
    }
}
