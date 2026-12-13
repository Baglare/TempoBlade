using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Developer Mode Play denemesi (-tbDevMode). YALNIZ izole kopya ve batchmode (AstralGameplayPlaytest yalitim kapisi).
/// Iki asama:
///  1) Normal oturum: F12 paneli var, savas sirasinda test oturumuna gecis reddedilir ve degisiklik kapilari kapalidir.
///     Hub'da gercek kaydin gecici kopyasiyla test oturumu acilir; profil, PlayerPrefs, zaman, denge, oda/dusman, bosslar,
///     ilerleme, hikaye, Asset Lab, telemetri ve tekrar oynatma kisa kisa denenir; gercek kayit izi karsilastirilir.
///     Sonra DevSession.ReturnToNormal cagrilir (editorde Play'den cikip yeniden girer).
///  2) Yeniden girilen Play: oturum normal, yalitim kapali, gercek kayit ve PlayerPrefs test degerlerini tasimiyor.
/// Ara sonuclar SessionState'te tasinir (alan yeniden yuklenir).
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private const string DevPhaseKey = "TB.DevModeTest.Phase";
    private const string DevChecksKey = "TB.DevModeTest.Checks";
    private const string DevFingerprintKey = "TB.DevModeTest.Fingerprint";
    private const string DevPrefKey = "tb.devmode.test.pref";

    private static bool DevPhase2 => SessionState.GetInt(DevPhaseKey, 0) == 2;

    private static IEnumerator DevModeScenario()
    {
        if (DevPhase2) { yield return DevModePhase2(); yield break; }

        // ---- 1a. Normal oturum: inceleme salt okunur.
        yield return Until(() => DevModeRoot.Instance != null, 10);
        Check("dev:kokVar", DevModeRoot.Instance != null);
        Check("dev:dokuzKategori", DevModeRoot.Instance != null && DevModeRoot.Instance.Categories.Count == 9,
            DevModeRoot.Instance != null ? string.Join(",", DevModeRoot.Instance.Categories.Select(c => c.Title)) : "-");
        Check("dev:baslangictaInceleme", !DevSession.IsTest && !SaveSandbox.Active);
        PlayerPrefs.DeleteKey(DevPrefKey);

        yield return Until(() => Living().Count > 0, 15);
        bool canInCombat = DevSession.CanEnter(out string combatWhy);
        Check("dev:savastaGecisReddedilir", Living().Count > 0 && !canInCombat, combatWhy);
        Check("dev:salOkunurZamanKapali", !DevTime.SetPaused(true, out _) && !DevTime.Paused);
        DevTuning.Track("code:clash.tempoGain", "Tempo kazancı", "BladeClash", () => BladeClash.TempoGain, v => BladeClash.TempoGain = v);
        float tg = BladeClash.TempoGain;
        DevTuning.Ledger.SetPending("code:clash.tempoGain", tg + 7f);
        Check("dev:salOkunurDengeKapali", !DevTuning.Apply("code:clash.tempoGain", out _) && Mathf.Approximately(BladeClash.TempoGain, tg));
        DevTuning.Ledger.SetPending("code:clash.tempoGain", tg);
        DevModeRoot.Instance.SetOpen(true);
        yield return Seconds(0.3);
        Check("dev:panelAcik", DevModeRoot.Open);

        // ---- 1b. Hub: guvenli nokta, gercek kaydin gecici kopyasi.
        int realGold = ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold);
        SceneManager.LoadScene("Hub");
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(1.0);
        bool can = DevSession.CanEnter(out string hubWhy);
        Check("dev:hubGuvenliNokta", can, hubWhy);
        bool entered = DevSession.EnterTest(DevProfileKind.GercekKopya, out string enterWhy);
        Check("dev:testOturumuAcildi", entered && DevSession.IsTest && SaveSandbox.Active && SaveManager.Instance.IsSandboxed, enterWhy);
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(1.0);
        Check("dev:kopyaGercekVeriyiTasir", ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold) == realGold, realGold + " / " + ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold));

        // ---- 1c. Kayit ve PlayerPrefs yalitimi.
        SaveManager.Instance.AddGold(12345);
        bool saved = SaveManager.Instance.TrySave();
        TbPrefs.SetInt(DevPrefKey, 7);
        TbPrefs.Save();
        string fpEntry = DevSession.FingerprintAtEntry;
        SessionState.SetString(DevFingerprintKey, fpEntry ?? "?");
        SessionState.SetInt("TB.DevModeTest.Gold", realGold);
        Check("dev:kayitYazmaBellekte", saved && fpEntry != null && DevFingerprint.Of(SaveManager.RealSaveDirectory) == fpEntry, saved + " " + DevFingerprint.Short(fpEntry ?? ""));
        Check("dev:playerPrefsKatmani", TbPrefs.GetInt(DevPrefKey, -1) == 7 && PlayerPrefs.GetInt(DevPrefKey, -1) == -1 && TbPrefs.BlockedWrites > 0);
        Check("dev:sifirlama", DevSession.ResetProfile(out string resetWhy), resetWhy);
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(0.8);
        Check("dev:sifirlamaGeriDondu", ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold) == realGold, ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold).ToString());

        // ---- 1d. Zaman: duraklat, kare ilerlet, yavaslat.
        Check("dev:duraklat", DevTime.SetPaused(true, out _) && Time.timeScale == 0f);
        yield return null; yield return null;
        float t0 = Time.time;
        Check("dev:kareIlerletIstek", DevTime.Step(3, out string stepWhy), stepWhy);
        yield return Until(() => Time.time - t0 >= 3f / 60f - 1e-4f, 3);
        for (int i = 0; i < 4; i++) yield return null;
        float adv = Time.time - t0;
        Check("dev:kareIlerletUcKare", Mathf.Abs(adv - 3f / 60f) < 0.002f && Time.timeScale == 0f, adv.ToString("F4"));
        Check("dev:surdur", DevTime.SetPaused(false, out _));
        Check("dev:yavaslat", DevTime.SetSpeed(0.5f, out _));
        yield return Seconds(0.3);
        Check("dev:yavasOlcek", Mathf.Approximately(Time.timeScale, 0.5f), Time.timeScale.ToString("F3"));
        DevTime.SetSpeed(1f, out _);
        yield return Seconds(0.2);
        Check("dev:hizNormal", Mathf.Approximately(Time.timeScale, 1f), Time.timeScale.ToString("F3"));

        // ---- 1e. Gecici denge: uygula, geri al, disa aktar.
        DevTuning.Ledger.SetPending("code:clash.tempoGain", tg + 7f);
        Check("dev:dengeUygula", DevTuning.Apply("code:clash.tempoGain", out _) && Mathf.Approximately(BladeClash.TempoGain, tg + 7f));
        string export = DevTuning.Export();
        Check("dev:dengeDisaAktar", System.IO.File.Exists(export) && System.IO.File.ReadAllText(export).Contains("clash.tempoGain"), export);
        DevTuning.Revert("code:clash.tempoGain");
        Check("dev:dengeGeriAl", Mathf.Approximately(BladeClash.TempoGain, tg));

        // ---- 1f. Kategori alanlari (DevModeAreas: karakter/savas, dusman/boss, ilerleme/hikaye, Asset Lab/telemetri).
        yield return DevModeAreas();

        // ---- 1g. Gercek kayit izi ve donus.
        Check("dev:gercekKayitDegismedi", DevSession.VerifyRealUntouched(out string vd), vd);
        Check("dev:gecmisHataYok", errors == 0, errors.ToString());
        // Gercek ScriptableObject'e yazilan gecici deger: editorde alan yeniden yuklense de asset'te kalirdi; donus geri yazmali.
        GameFeelSO feel = Resources.Load<GameFeelSO>("GameFeel");
        float feelOrig = feel != null ? feel.hurtShakeSeconds : float.NaN;
        if (feel != null)
        {
            DevTuning.Track("asset:GameFeel/hurtShakeSeconds", "Hasar sarsıntısı (sn)", "GameFeel", () => feel.hurtShakeSeconds, v => feel.hurtShakeSeconds = v);
            DevTuning.Ledger.SetPending("asset:GameFeel/hurtShakeSeconds", feelOrig + 0.5f);
            Check("dev:assetDegeriGeciciUygulandi", DevTuning.Apply("asset:GameFeel/hurtShakeSeconds", out _) && Mathf.Approximately(feel.hurtShakeSeconds, feelOrig + 0.5f));
        }
        else Check("dev:gameFeelVar", false);
        SessionState.SetFloat("TB.DevModeTest.FeelOrig", feelOrig);
        int failedSoFar = checks.Cast<Dictionary<string, object>>().Count(c => !(bool)c["ok"]);
        SessionState.SetInt(DevPhaseKey, 2);
        SessionState.SetInt("TB.DevModeTest.Failed", failedSoFar + errors);
        SessionState.SetString(DevChecksKey, AssetStudioShowcase.ToJson(new Dictionary<string, object> { ["checks"] = checks, ["errors"] = errors, ["samples"] = errorSamples }, -1));
        DevSession.ReturnToNormal();
        while (true) yield return null; // Play kapanir; alan yeniden yuklenince 2. asama baslar
    }

    private static IEnumerator DevModePhase2()
    {
        SessionState.EraseInt(DevPhaseKey);
        string prior = SessionState.GetString(DevChecksKey, "");
        SessionState.EraseString(DevChecksKey);
        report["phase1"] = prior;
        Check("dev:ikinciAsama", true);
        yield return Until(() => DevModeRoot.Instance != null, 20);
        // Iz, normal oyun kaydi yazabilecek bir sahneye gecmeden once: test oturumuna giristeki izle ayni olmali.
        string fpNow = DevFingerprint.Of(SaveManager.RealSaveDirectory), fpEntry = SessionState.GetString(DevFingerprintKey, "?");
        Check("dev:donusGercekKayitAyni", fpNow == fpEntry, DevFingerprint.Short(fpNow) + " / " + DevFingerprint.Short(fpEntry));
        if (SaveManager.Instance == null || SceneManager.GetActiveScene().name != "Hub")
        {
            SceneManager.LoadScene("Hub");
            yield return Until(() => HubManager.Instance != null && SaveManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        }
        yield return Seconds(1.0);
        Check("dev:donusNormalOturum", !DevSession.IsTest && DevSession.State == DevSessionState.Inceleme);
        Check("dev:donusYalitimKapali", !SaveSandbox.Active && SaveManager.Instance != null && !SaveManager.Instance.IsSandboxed,
            "yalitim " + SaveSandbox.Active + " sm " + (SaveManager.Instance != null ? SaveManager.Instance.IsSandboxed.ToString() : "yok"));
        int goldNow = ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold), goldEntry = SessionState.GetInt("TB.DevModeTest.Gold", -1);
        SessionState.EraseInt("TB.DevModeTest.Gold");
        Check("dev:donusTestAltiniYok", goldNow == goldEntry, goldNow + " / " + goldEntry);
        Check("dev:donusPlayerPrefsTemiz", PlayerPrefs.GetInt(DevPrefKey, -1) == -1 && TbPrefs.GetInt(DevPrefKey, -1) == -1);
        float feelOrig = SessionState.GetFloat("TB.DevModeTest.FeelOrig", float.NaN);
        GameFeelSO feel = Resources.Load<GameFeelSO>("GameFeel");
        Check("dev:donusAssetDegeriGeriYazildi", feel != null && Mathf.Approximately(feel.hurtShakeSeconds, feelOrig), (feel != null ? feel.hurtShakeSeconds : -1f) + " / " + feelOrig);
        int failed1 = SessionState.GetInt("TB.DevModeTest.Failed", -1);
        SessionState.EraseInt("TB.DevModeTest.Failed");
        Check("dev:ilkAsamaBasarili", failed1 == 0 && prior.Length > 0, "kalan+hata " + failed1);
        Check("senaryoBitti", true);
    }

    /// <summary>Kategori alanlarinin kisa denemesi: Hub'da ilerleme/hikaye, gercek odada karakter/savas, dusman/boss, telemetri; sonra Asset Lab ve Hub'a donus.</summary>
    private static IEnumerator DevModeAreas()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tbDevYalnizTelemetri") >= 0) { yield return DevModeTelemetryArea(); yield break; } // hizli tani
        yield return DevModeProgressArea();
        yield return DevModeCombatArea();
        yield return DevModeEncounterArea();
        yield return DevModeTelemetryArea();
        yield return DevModeAssetLabArea();
    }
}
