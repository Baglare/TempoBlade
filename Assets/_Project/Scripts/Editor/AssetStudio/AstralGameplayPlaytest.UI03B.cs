using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// UI-03B gorsel kabul: tek toplu yakalama turu (-tbUI03B). Gercek runtime ekranlari UIAcceptanceKit ile acilir; profil
/// Developer Mode'un yalitilmis test oturumunda kurulur (izole kopyanin ayri kayit klasoru ustune ikinci kat koruma).
/// Ciktilar kopyadan geri alinabilen Docs/AssetStudio altina yazilir; galeriye (Docs/design/ui-03b-galeri) elle tasinir.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private const string UiShots = "Docs/AssetStudio/onizleme/unity/ui03c"; // UI-03C: ayni senaryo, P20–P25 sanatiyla

    private static IEnumerator UI03BScenario()
    {
        report["schema"] = "tb.ui03c/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null, 60);
        SceneManager.LoadScene("Hub");
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(1.0);
        bool entered = DevSession.EnterTest(DevProfileKind.Bagimsiz, out string why);
        Check("ui:testOturumu", entered && DevSession.IsTest, why);
        if (!entered) yield break;
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(1.5);
        Check("ui:profil", UIAcceptanceKit.Seed(out string seed), seed);
        report["profil"] = seed;
        yield return Seconds(0.5);

        // Duraklatma, Ayarlar, Kontroller
        PauseManager.Instance.PauseGame();
        for (int i = 0; i < 6; i++) yield return null;
        TempoPausePanel pause = TempoPausePanel.Instance;
        yield return UiPanel(pause, "01_hub_duraklatma");
        TempoSettingsPanel.Toggle(pause.GetComponentInChildren<Canvas>(true));
        for (int i = 0; i < 6; i++) yield return null;
        TempoSettingsPanel settings = Object.FindAnyObjectByType<TempoSettingsPanel>();
        Check("ui:ayarlar", settings != null);
        if (settings != null)
        {
            settings.ShowTab(0);
            yield return UiPanel(settings, "02_ayarlar_goruntu");
            settings.ShowTab(3);
            yield return UiPanel(settings, "03_kontroller");
        }
        yield return Esc();
        yield return Esc();
        if (GamePause.IsPaused) PauseManager.Instance.ResumeGame();
        yield return Seconds(0.3);

        // Alti Muhur ve Perk Agaci
        UIAcceptanceKit.OpenSeals(-1);
        yield return Seconds(0.6);
        SkillTreePanel seals = Object.FindAnyObjectByType<SkillTreePanel>();
        Check("ui:altiMuhur", seals != null);
        yield return UiPanel(seals, "04_alti_muhur");
        SkillTreePanel.ShowSeal(1);
        yield return Seconds(0.6);
        yield return UiPanel(seals, "05_perk_agaci");
        yield return Esc();
        yield return Esc();
        yield return Seconds(0.3);

        // Dukkan, Demirci, Envanter (3B onizleme ilk karelerde kadrajlanir: kisa bekleme)
        string[] shop = { "06_dukkan_malzeme", "07_dukkan_silah" };
        for (int t = 0; t < 2; t++) { var s = UIAcceptanceKit.OpenShop(t); yield return Seconds(0.6); yield return UiPanel(s, shop[t]); }
        string[] smith = { "08_demirci_dov", "09_demirci_uyandir", "10_demirci_yemin" };
        for (int t = 0; t < 3; t++)
        {
            var s = UIAcceptanceKit.OpenSmith(t);
            yield return Seconds(0.6);
            if (t == 0) Check("ui:silahOnizleme", s != null && s.GetComponentInChildren<UIModelPreview>(true) != null && s.GetComponentInChildren<UIModelPreview>(true).HasModel,
                s != null && s.GetComponentInChildren<UIModelPreview>(true) != null ? s.GetComponentInChildren<UIModelPreview>(true).Status : "yok");
            if (t == 1) Check("ui:uyandirSekmesi", s != null && s.SmithTab == 1);
            yield return UiPanel(s, smith[t]);
        }
        string[] inv = { "11_envanter_silahlar", "12_envanter_heybe", "13_envanter_istatistikler" };
        PlayerCombat pc = Player();
        WeaponSO before = pc != null ? pc.currentWeapon : null;
        string equippedBefore = SaveManager.Instance.data.equippedWeaponName;
        int liveBefore = UIModelPreview.LiveResources;
        for (int t = 0; t < 3; t++)
        {
            var s = UIAcceptanceKit.OpenInventory(t);
            yield return Seconds(0.6);
            if (t == 0)
            {
                var prev = s != null ? s.GetComponentInChildren<UIModelPreview>(true) : null;
                Check("ui:edgeOnizleme", prev != null && prev.HasModel, prev != null ? prev.Status : "yok");
                // Aday silah yalniz onizlemede: gercek kusanma degismez.
                Check("ui:adayKusanmaDegistirmez", s != null && s.Ghost != null && Player().currentWeapon == before && SaveManager.Instance.data.equippedWeaponName == equippedBefore,
                    (s != null && s.Ghost != null ? s.Ghost.weaponName : "aday yok") + " / elde " + (Player().currentWeapon != null ? Player().currentWeapon.weaponName : "-"));
            }
            yield return UiPanel(s, inv[t]);
        }
        // UI-03C dusuk butce: kese 40 altina iner (yalniz test oturumu); terazi egilir, islem dugmeleri kapanir.
        UIAcceptanceKit.CloseAll();
        yield return Seconds(0.2);
        int purse = ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold);
        Check("ui:dusukButce", DevProgress.AddPersistent(ProgressionResourceType.Gold, 40 - purse, out string low), low);
        var lowShop = UIAcceptanceKit.OpenShop(1);
        yield return Seconds(0.6);
        Check("ui:teraziEgik", lowShop != null && Mathf.Abs(lowShop.TiltTarget) > 0.5f, lowShop != null ? lowShop.TiltTarget.ToString("F1") : "yok");
        yield return UiPanel(lowShop, "18_dusuk_butce_dukkan");
        var lowSmith = UIAcceptanceKit.OpenSmith(0);
        yield return Seconds(0.6);
        yield return UiPanel(lowSmith, "19_dusuk_butce_demirci");
        UIAcceptanceKit.CloseAll();
        yield return Seconds(0.3);
        Check("ui:kaynaklarBirakildi", UIModelPreview.LiveResources == 0, "acik " + UIModelPreview.LiveResources + " (once " + liveBefore + ")");

        // Savas HUD'u: normal, P19 eski/yeni, boss
        Check("ui:kosuBasladi", DevProgress.StartRunFromHub(out string run), run);
        yield return Until(() => SceneManager.GetActiveScene().name == "Gameplay" && Player() != null && RoomManager.Instance != null && Living().Count > 0, 30);
        yield return Seconds(2.0);
        Check("ui:savasSahnesi", SceneManager.GetActiveScene().name == "Gameplay", SceneManager.GetActiveScene().name);
        // Kademe gecis efekti (TempoTransitionFX) karede kalmasin: tempo once, cekim gecis sondukten sonra.
        if (TempoManager.Instance != null) TempoManager.Instance.SetTempoImmediate(62f, true);
        yield return Seconds(3.0);
        Check("ui:p19Varsayilan", TempoMeterV2Layer.P19Notch); // UI-03C: yeni metal centik varsayilan
        yield return UiComposite("14_hud_normal");
        TempoMeterV2Layer.SetP19Notch(false);
        yield return Seconds(0.2);
        yield return UiComposite("15_p19_eski");
        TempoMeterV2Layer.SetP19Notch(true);
        yield return Seconds(0.2);
        Check("ui:p19Yeni", TempoMeterV2Layer.P19Notch);
        yield return UiComposite("16_p19_yeni");
        yield return StartRoom("Route/Room_Boss_Heroine.asset", null);
        yield return ReachBoss();
        Check("ui:boss", LivingBoss() != null, LivingBoss() == null ? BossDiag() : "");
        if (TempoManager.Instance != null) TempoManager.Instance.SetTempoImmediate(78f, true);
        yield return Seconds(3.0);
        yield return UiComposite("17_hud_boss");
        Check("ui:gercekKayitDokunulmadi", DevFingerprint.Of(SaveManager.RealSaveDirectory) == DevSession.FingerprintAtEntry);
        Check("senaryoBitti", true);
    }

    private static IEnumerator UiPanel(Component inside, string name)
    {
        if (inside == null) { Check("goruntu:" + name, false, "panel yok"); yield break; }
        Component c = inside.GetComponentInParent<Canvas>(true) != null ? inside : inside.GetComponentInChildren<Canvas>(true);
        yield return ShotPanelTo(c, UiShots + "/" + name + ".png");
        Check("goruntu:" + name, System.IO.File.Exists(System.IO.Path.Combine(AssetStudioCapture.ProjectRoot, UiShots + "/" + name + ".png")));
    }

    /// <summary>ShotPanel'in yol alan hali (panel tuvali gecici kameraya; arkasi koyu duz renk).</summary>
    private static IEnumerator ShotPanelTo(Component inside, string path, int width = 1600, int height = 900)
    {
        Canvas canvas = inside != null ? inside.GetComponentInParent<Canvas>(true) : null;
        if (canvas == null) yield break;
        canvas = canvas.rootCanvas;
        RenderMode mode = canvas.renderMode;
        var camera = new GameObject("UiShotCamera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0f, 5000f, 0f);
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.10f, 0.09f, 0.13f);
        camera.targetTexture = new RenderTexture(width, height, 24);
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 5f;
        for (int i = 0; i < 3; i++) yield return null;
        Canvas.ForceUpdateCanvases();
        AssetStudioCapture.CaptureCamera(camera, width, height, path, 0);
        canvas.renderMode = mode;
        canvas.worldCamera = null;
        RenderTexture target = camera.targetTexture;
        camera.targetTexture = null;
        Object.Destroy(camera.gameObject);
        Object.Destroy(target);
        for (int i = 0; i < 2; i++) yield return null;
    }

    /// <summary>Oyun goruntusu + tum ekran-ustu tuvaller (HUD) tek karede: iki ayri cizim, CPU'da alfa bindirme.</summary>
    private static IEnumerator UiComposite(string name, int w = 1600, int h = 900)
    {
        Texture2D bg = AssetStudioCapture.CaptureTexture(IsoStage.ActiveCamera, w, h, 1);
        var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .Where(c => c.isRootCanvas && c.isActiveAndEnabled && c.renderMode == RenderMode.ScreenSpaceOverlay).ToList();
        var camera = new GameObject("UiCompositeCamera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0f, 5000f, 0f);
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        camera.targetTexture = new RenderTexture(w, h, 24);
        foreach (Canvas c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = camera; c.planeDistance = 5f; }
        for (int i = 0; i < 3; i++) yield return null;
        Canvas.ForceUpdateCanvases();
        Texture2D ui = AssetStudioCapture.CaptureTexture(camera, w, h, 0);
        foreach (Canvas c in canvases) { if (c == null) continue; c.renderMode = RenderMode.ScreenSpaceOverlay; c.worldCamera = null; }
        RenderTexture target = camera.targetTexture;
        camera.targetTexture = null;
        Object.Destroy(camera.gameObject);
        Object.Destroy(target);
        bool ok = bg != null && ui != null;
        if (ok)
        {
            Color32[] a = bg.GetPixels32(), b = ui.GetPixels32();
            for (int i = 0; i < a.Length; i++)
            {
                float k = b[i].a / 255f; // uGUI saydam tampona onceden carpilmis yazar
                a[i] = new Color32((byte)Mathf.Min(255, b[i].r + a[i].r * (1f - k)), (byte)Mathf.Min(255, b[i].g + a[i].g * (1f - k)),
                    (byte)Mathf.Min(255, b[i].b + a[i].b * (1f - k)), 255);
            }
            bg.SetPixels32(a);
            bg.Apply();
            AssetStudioCapture.WritePng(bg, UiShots + "/" + name + ".png");
        }
        Check("goruntu:" + name, ok, "oyun " + (bg != null) + ", ui " + (ui != null) + ", tuval " + canvases.Count);
        if (bg != null) Object.DestroyImmediate(bg);
        if (ui != null) Object.DestroyImmediate(ui);
        yield return null;
    }
}
