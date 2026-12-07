using System;
using System.Collections.Generic;
using System.IO;

// Mimari inceleme, kosu hatti: ileri surumlu kaydin ustune yazmama (K09), tamamlanan kosuda ulasilan oda (K32),
// run sonu raporunun kesin ganimet goruntusu (K58). SaveManager/EconomyManager MonoBehaviour oldugu icin burada
// kullandiklari saf kapilar sinanir (SaveMigrations.IsFromFuture, SaveFileIO.IsOverwriteBlocked, RunEndRules).
public static partial class Program
{
    // SaveManager.TrySave'in yazma adimi: koruma kapisi, sonra atomik yazma. Yazildiysa true.
    private static bool MimariKosuTrySave(string path, string json, ref bool writesBlocked)
    {
        if (SaveFileIO.IsOverwriteBlocked(path, ref writesBlocked))
            return false;
        SaveFileIO.WriteAtomic(path, json);
        return true;
    }

    // ───────────────────────── K09 ─────────────────────────
    private static void MimariKosuIleriSurum()
    {
        int cur = SaveMigrations.CurrentVersion;
        SaveData future = new SaveData { saveVersion = cur + 1, totalGold = 500 };
        Check("ileri surum taninir", SaveMigrations.IsFromFuture(future));
        Check("cok ileri surum taninir", SaveMigrations.IsFromFuture(new SaveData { saveVersion = cur + 40 }));
        Check("guncel surum ileri sayilmaz", !SaveMigrations.IsFromFuture(new SaveData { saveVersion = cur }));
        Check("v2 ileri sayilmaz", !SaveMigrations.IsFromFuture(new SaveData { saveVersion = SaveMigrations.OldestSupportedVersion }));
        Check("v0 ileri sayilmaz", !SaveMigrations.IsFromFuture(new SaveData { saveVersion = 0 }));
        Check("null kayit ileri sayilmaz", !SaveMigrations.IsFromFuture(null));

        // Ileri surum ne cok eski ne tasinacak sayilir; gecis ona dokunmaz (surum dusurulmez).
        string before = Snapshot(future);
        Check("ileri surum: eski degil, gecis istemez", !SaveMigrations.IsTooOld(future) && !SaveMigrations.NeedsMigration(future));
        Check("ileri surum: Apply dokunmaz", SaveMigrations.Apply(future).Count == 0 && Snapshot(future) == before && future.saveVersion == cur + 1);

        // Mevcut siniflandirma degismedi.
        SaveData v2 = new SaveData { saveVersion = 2 };
        Check("v2 hala tasinir", SaveMigrations.NeedsMigration(v2) && !SaveMigrations.IsTooOld(v2));
        Check("v1 hala cok eski", SaveMigrations.IsTooOld(new SaveData { saveVersion = 1 }));
        SaveData fresh = new SaveData();
        SaveMigrations.InitializeNewSave(fresh);
        Check("yeni kayit: ileri degil, eski degil, gecis istemez",
            !SaveMigrations.IsFromFuture(fresh) && !SaveMigrations.IsTooOld(fresh) && !SaveMigrations.NeedsMigration(fresh));

        string dir = Path.Combine(Path.GetTempPath(), "omurga-mimari-kosu-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            // Diskte daha yeni build'in kaydi var; Load ileri surumu gorunce yazmayi kapatir.
            string path = Path.Combine(dir, "save.json");
            const string newer = "{ \"saveVersion\": 99, \"yeniAlan\": \"bu build bilmiyor\" }";
            File.WriteAllText(path, newer);
            bool blocked = SaveMigrations.IsFromFuture(future);

            Check("ileri surum: yazma reddedilir", !MimariKosuTrySave(path, "{ \"saveVersion\": 3 }", ref blocked));
            Check("ileri surum: dosya degismedi", File.ReadAllText(path) == newer);
            Check("ileri surum: gecici dosya birakilmadi", !File.Exists(path + ".tmp") && !File.Exists(path + ".old"));
            bool again = MimariKosuTrySave(path, "{ \"saveVersion\": 3, \"totalGold\": 9 }", ref blocked);
            Check("ileri surum: oturum boyunca her yazma reddedilir", !again && blocked && File.ReadAllText(path) == newer);

            // Korunan dosya artik yoksa (oyuncu tasidi/sildi) korunacak bir sey kalmaz: yazma acilir.
            File.Delete(path);
            Check("korunan dosya yoksa yazilir", MimariKosuTrySave(path, "yeni", ref blocked) && File.ReadAllText(path) == "yeni");
            Check("korunan dosya yoksa koruma kalkar", !blocked);

            // Guncel ve eski (tasinan) surumler eskisi gibi yazar.
            string cpath = Path.Combine(dir, "guncel.json");
            File.WriteAllText(cpath, "eski icerik");
            bool cBlocked = SaveMigrations.IsFromFuture(fresh);
            Check("guncel surum: yazma serbest", !cBlocked && MimariKosuTrySave(cpath, "guncel", ref cBlocked) && File.ReadAllText(cpath) == "guncel");
            string opath = Path.Combine(dir, "v2.json");
            File.WriteAllText(opath, "v2 icerik");
            bool oBlocked = SaveMigrations.IsFromFuture(v2);
            Check("v2 (gecis sonrasi): yazma serbest", !oBlocked && MimariKosuTrySave(opath, "tasindi", ref oBlocked) && File.ReadAllText(opath) == "tasindi");
            string npath = Path.Combine(dir, "yok", "save.json");
            bool nBlocked = false;
            Check("dosya yokken ilk kayit yazilir", MimariKosuTrySave(npath, "ilk", ref nBlocked) && File.ReadAllText(npath) == "ilk");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (Exception) { }
        }
    }

    // ───────────────────────── K32 ─────────────────────────
    private static void MimariKosuUlasilanOda()
    {
        // Olum: icinde olunan oda sayilir (temizlenen + 1).
        Eq("ilk odada olum -> 1", 1, RunEndRules.RoomReached(0, false));
        Eq("7 oda temizleyip 8. odada olum -> 8", 8, RunEndRules.RoomReached(7, false));
        Eq("19 odali kosunun son odasinda olum -> 19", 19, RunEndRules.RoomReached(18, false));
        // Tamamlanan kosu: son oda temizlenenlere dahil, olmayan bir sonraki oda sayilmaz.
        Eq("tamamlanan 19 odali kosu -> 19", 19, RunEndRules.RoomReached(RunLayout.FullRun(false).Count, true));
        Eq("tamamlanan 20 odali kosu -> 20", 20, RunEndRules.RoomReached(RunLayout.FullRun(true).Count, true));
        Eq("odasiz tamamlanan kosu -> 0", 0, RunEndRules.RoomReached(0, true));
        Eq("negatif sayac guvenli (olum)", 1, RunEndRules.RoomReached(-5, false));
        Eq("negatif sayac guvenli (tamamlama)", 0, RunEndRules.RoomReached(-5, true));
        Check("tamamlanan kosu son odada olumden ileri yazmaz",
            RunEndRules.RoomReached(19, true) == RunEndRules.RoomReached(18, false));
    }

    // ───────────────────────── K58 ─────────────────────────
    private static void MimariKosuGanimetGoruntusu()
    {
        InventoryState snapshot = new InventoryState();
        InventoryState run = new InventoryState();
        InventoryState persistent = new InventoryState();
        persistent.Add("lif", 10);
        run.Add("lif", 2);
        run.Add("oz", 1);

        // Ilk bitis: goruntu, sonra tasima (EconomyManager.DepositRunInventory sirasi).
        RunEndRules.CaptureRunLoot(snapshot, run);
        Check("goruntu run envanterini degistirmez", run.GetCount("lif") == 2 && run.GetCount("oz") == 1);
        persistent.MergeFrom(run);
        run.Clear();
        Check("goruntu tasinanla ayni", snapshot.GetCount("lif") == 2 && snapshot.GetCount("oz") == 1);
        Check("goruntu kalici envanterin eski adedini icermez", snapshot.GetCount("lif") != persistent.GetCount("lif"));

        // Bitisten sonra bos envanterle tekrar cagri bir sey eklemez.
        RunEndRules.CaptureRunLoot(snapshot, run);
        Check("bos run envanteri goruntuyu degistirmez", snapshot.GetCount("lif") == 2 && snapshot.GetCount("oz") == 1);

        // Gec dusen esya (odayi kapatan son dusmanin ganimeti): ikinci tasimadan once goruntuye eklenir, iki kez sayilmaz.
        run.Add("lif", 1);
        run.Add("cekirdek", 1);
        RunEndRules.CaptureRunLoot(snapshot, run);
        persistent.MergeFrom(run);
        run.Clear();
        Check("gec esya goruntuye eklenir", snapshot.GetCount("lif") == 3 && snapshot.GetCount("cekirdek") == 1 && snapshot.GetCount("oz") == 1);
        Check("goruntu toplam tasinana esit", persistent.GetCount("lif") == 13 && persistent.GetCount("oz") == 1 && persistent.GetCount("cekirdek") == 1);

        // Kosu siniri: goruntu sifirlanir, onceki kosunun ganimeti yeni rapora sizmaz.
        snapshot.Clear();
        Check("kosu sinirinda goruntu bos", snapshot.IsEmpty);
        run.Add("oz", 4);
        RunEndRules.CaptureRunLoot(snapshot, run);
        Check("yeni kosu yalniz kendi ganimetini gosterir", snapshot.GetCount("oz") == 4 && snapshot.GetCount("lif") == 0 && snapshot.GetCount("cekirdek") == 0);

        // Guvenlik.
        RunEndRules.CaptureRunLoot(null, run);
        RunEndRules.CaptureRunLoot(snapshot, null);
        Check("null goruntu/envanter istisna atmaz", snapshot.GetCount("oz") == 4);
    }
}
