using System;
using System.Collections.Generic;
using System.IO;

// Developer Mode saf kurallari (DevMode/Rules/DevModeRules.cs): guvenli nokta, gecici denge defteri, kare istatistigi,
// kosu saatleri, tekrar sapma raporu, parmak izi. Kisa tutuldu: her kural icin ayirt edici durumlar.
public static partial class Program
{
    private static void DevModeGuvenliNokta()
    {
        var s = new DevSafePoint.Situation { scene = "Hub" };
        Check("Hub guvenli", DevSafePoint.Allows(s, out _));
        s.modalOpen = true;
        Check("acik pencerede gecilmez", !DevSafePoint.Allows(s, out _));
        s = new DevSafePoint.Situation { scene = "Gameplay", roomActive = true, livingEnemies = 3 };
        Check("savas surerken gecilmez (yalniz inceleme)", !DevSafePoint.Allows(s, out string why) && why.Contains("salt okunur"));
        s = new DevSafePoint.Situation { scene = "Gameplay", runInProgress = true };
        Check("gercek kosu surerken gecilmez", !DevSafePoint.Allows(s, out _));
        s = new DevSafePoint.Situation { scene = "Gameplay" };
        Check("bos oda (kosu yok) guvenli", DevSafePoint.Allows(s, out _));
        s = new DevSafePoint.Situation { scene = "MainMenu", transitioning = true };
        Check("gecis surerken gecilmez", !DevSafePoint.Allows(s, out _));
    }

    private static void DevModeDengeDefteri()
    {
        var l = new DevTuningLedger();
        float real = 10f;
        l.Track("silah/menzil", "Menzil", "WeaponSO:x", real);
        l.SetPending("silah/menzil", 12f);
        Check("bekleyen uygulanana yazilmadan ayri", l.Get("silah/menzil").HasPending && !l.Get("silah/menzil").IsModified);
        real = l.Apply("silah/menzil");
        Check("uygula: ozgun korunur, uygulanan degisir", Near(real, 12f) && Near(l.Get("silah/menzil").original, 10f) && l.Get("silah/menzil").IsModified);
        l.Track("silah/menzil", "Menzil", "WeaponSO:x", 99f);
        Check("ikinci Track ozgunu ezmez", Near(l.Get("silah/menzil").original, 10f));
        string json = l.ExportJson("v1", "bagimsiz", "t");
        string md = l.ExportMarkdown("v1", "bagimsiz", "t");
        Check("disa aktarma ozgun ve uygulanani tasir", json.Contains("\"ozgun\":10") && json.Contains("\"uygulanan\":12") && md.Contains("| silah/menzil |"));
        Eq("degisen satir sayisi", 1, l.Modified().Count);
        real = l.Revert("silah/menzil");
        Check("geri al ozgune doner", Near(real, 10f) && !l.Get("silah/menzil").IsModified);
        l.SetPending("silah/menzil", 5f); l.Apply("silah/menzil");
        l.RevertAllRows();
        Eq("hepsini geri al", 0, l.Modified().Count);
    }

    private static void DevModeKareIstatistigi()
    {
        var f = new DevFrameStats(10f, 64);
        Check("ornek yokken olculemedi (NaN)", float.IsNaN(f.Percentile(50)) && float.IsNaN(f.AverageFps()));
        for (int i = 1; i <= 100; i++) f.Add(i * 0.01f, i); // 1..100 ms, kapasite 64 -> son 64 ornek (37..100)
        Eq("kapasite siniri", 64, f.Count);
        Check("p50 / p95 / en buyuk", Near(f.Percentile(50), 68f) && Near(f.Percentile(95), 97f) && Near(f.Max(), 100f));
        var w = new DevFrameStats(10f, 4096);
        w.Add(0f, 50f); w.Add(5f, 8f); w.Add(12f, 8f);
        Eq("10 sn penceresi eskiyi atar", 2, w.Count);
        Check("60 FPS esigi ustu orani", Near(w.ShareAbove(16.67f), 0f));
    }

    private static void DevModeKosuSaati()
    {
        var c = new DevRunClock();
        c.Tick(1, DevRunClock.Phase.Aktif);
        Check("kosu baslamadan sayilmaz", c.Total == 0);
        c.StartRun();
        c.StartRoom("Room_01", false);
        c.Tick(10, DevRunClock.Phase.Aktif);
        c.Tick(4, DevRunClock.Phase.Duraklatildi);
        c.EndRoom(true);
        c.Tick(2, DevRunClock.Phase.Yukleniyor);
        c.StartRoom("Room_Boss", true);
        c.Tick(30, DevRunClock.Phase.Aktif);
        c.Tick(1, DevRunClock.Phase.Menu);
        c.EndRun();
        Check("toplam her seyi sayar", Math.Abs(c.Total - 47) < 1e-9);
        Check("aktif yalniz akan oyun", Math.Abs(c.Active - 40) < 1e-9 && Math.Abs(c.Paused - 4) < 1e-9 && Math.Abs(c.Loading - 2) < 1e-9);
        Check("oda ve boss sureleri ayri", c.Rooms.Count == 2 && Math.Abs(c.Rooms[0].active - 10) < 1e-9 && c.Rooms[0].cleared
              && Math.Abs(c.BossActive() - 30) < 1e-9 && !c.Rooms[1].cleared);
    }

    private static void DevModeTekrarSapmasi()
    {
        var a = new List<string> { "HitLanded@0.50", "Kill@1.00", "Parry@2.00" };
        Check("ayni dizi: sapma yok", DevReplayDiff.Compare(a, new List<string>(a), 0.05f).Identical);
        var b = new List<string> { "HitLanded@0.52", "Kill@1.30", "Parry@2.00" };
        DevReplayDiff.Report r = DevReplayDiff.Compare(a, b, 0.05f);
        Check("zaman toleransi asilinca sapma sirasi", r.firstDivergence == 1 && r.matched == 1 && Near(r.maxTimeDrift, 0.02f, 1e-3f));
        var c = new List<string> { "HitLanded@0.50", "Kill@1.00" };
        r = DevReplayDiff.Compare(a, c, 0.05f);
        Check("eksik olay sapma sayilir", r.firstDivergence == 2 && r.replayedAt == "(bitti)");
        var d = new List<string> { "HitLanded@0.50", "Dodge@1.00" };
        Check("farkli tur sapma", DevReplayDiff.Compare(a, d, 0.05f).firstDivergence == 1);
    }

    private static void DevModeParmakIzi()
    {
        string dir = Path.Combine(Path.GetTempPath(), "tb-devfp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "save.json"), "{\"a\":1}");
            string f1 = DevFingerprint.Of(dir);
            Check("ayni icerik ayni iz", f1 == DevFingerprint.Of(dir));
            File.WriteAllText(Path.Combine(dir, "save.json"), "{\"a\":2}");
            Check("icerik degisince iz degisir", f1 != DevFingerprint.Of(dir));
            Eq("olmayan klasor", "yok", DevFingerprint.Of(Path.Combine(dir, "yok")));
            Eq("kisa ozet 12 hane", 12, DevFingerprint.Short(f1).Length);
        }
        finally { Directory.Delete(dir, true); }
    }
}
