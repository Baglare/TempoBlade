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
    private static IEnumerator UI03BScenario()
    {
        report["schema"] = "tb.ui03e/1";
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

        ArtMapping();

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
        // UI-03C-R: galeri karesinde ayrinti karti dolu olsun (konsept 02): ilk alinabilir perk odakta.
        SkillTreePanel tree = SkillTreePanel.Current;
        if (tree != null) tree.ProbeFocus(tree.ProbeFirst(SealNodeState.Purchasable));
        yield return Seconds(0.3);
        yield return UiPanel(seals, "05_perk_agaci");
        string chained = tree != null ? tree.ProbeFirst(SealNodeState.MissingPrerequisite) : null;
        if (chained != null)
        {
            tree.ProbeFocus(chained); // Buyuk perk: on kosullar ve dal dizisi dolu
            yield return Seconds(0.3);
            yield return UiPanel(seals, "05b_perk_agaci_buyuk");
        }
        yield return PerkInteractions(tree);
        yield return SixTrees(seals);
        yield return Esc();
        yield return Esc();
        yield return Seconds(0.3);

        // Dukkan, Demirci, Envanter (3B onizleme ilk karelerde kadrajlanir: kisa bekleme)
        string[] shop = { "06_dukkan_malzeme", "07_dukkan_silah" };
        for (int t = 0; t < 2; t++) { var s = UIAcceptanceKit.OpenShop(t); yield return Seconds(0.6); yield return UiPanel(s, shop[t]); yield return t == 0 ? MerchantAlive(s) : ShopPurchases(s); }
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
        yield return ForgeStrike();
        yield return ForgeAwaken();
        yield return ForgeOath();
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
            if (t == 0) yield return EquipAndBack(s, before);
        }
        // UI-03C dusuk butce: kese 5 altina iner (yalniz test oturumu; raftaki 250 altinlik silah artik gercekten satin alindi); terazi egilir, islem dugmeleri kapanir.
        UIAcceptanceKit.CloseAll();
        yield return Seconds(0.2);
        int purse = ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold);
        Check("ui:dusukButce", DevProgress.AddPersistent(ProgressionResourceType.Gold, 5 - purse, out string low), low);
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

        // UI-03E: yetenek yuvasi yalniz Efsanevi ve ustunde acilir; eldeki silah (yalniz test oturumunda) yukseltilir.
        Check("ui:yetenekAcildi", DevCharacterOps.SetRarity(Player().currentWeapon, WeaponRarity.Efsanevi, out string rarityWhy), rarityWhy);
        // Savas HUD'u: normal, P19 eski/yeni, boss
        Check("ui:kosuBasladi", DevProgress.StartRunFromHub(out string run), run);
        yield return Until(() => SceneManager.GetActiveScene().name == "Gameplay" && Player() != null && RoomManager.Instance != null && Living().Count > 0, 30);
        yield return Seconds(2.0);
        Check("ui:savasSahnesi", SceneManager.GetActiveScene().name == "Gameplay", SceneManager.GetActiveScene().name);
        // UI-03C-R temiz HUD: test bagisikligi + tam can (dusuk can nabzi ve hasar flasi karede kalmasin).
        yield return CleanHud();
        // Kademe gecis efekti (TempoTransitionFX) karede kalmasin: tempo once, cekim gecis sondukten sonra.
        if (TempoManager.Instance != null) TempoManager.Instance.SetTempoImmediate(62f, true);
        yield return Seconds(3.0);
        Check("ui:p19Varsayilan", TempoMeterV2Layer.P19Notch); // UI-03C: yeni metal centik varsayilan
        AbilitySlot("normal");
        yield return UiComposite("14_hud_normal");
        bool used = DevCharacterOps.UseAbility(out string useWhy);
        yield return Seconds(0.5);
        Check("ui:yetenekBekleme", used, useWhy);
        AbilitySlot("bekleme");
        yield return UiComposite("14b_hud_yetenek_bekleme");
        // UI-03C-R P19 cifti: oyun durdurulur; iki kare ayni form, ayni Tempo, ayni kamera ve ayni dunya durumunda.
        PlayerCombat holder = Player();
        if (holder != null) GamePause.Hold(holder);
        for (int i = 0; i < 3; i++) yield return null;
        float tempoA = TempoManager.Instance != null ? TempoManager.Instance.tempo : -1f;
        TempoMeterV2Layer.SetP19Notch(false);
        for (int i = 0; i < 3; i++) yield return null;
        yield return UiComposite("15_p19_eski");
        TempoMeterV2Layer.SetP19Notch(true);
        for (int i = 0; i < 3; i++) yield return null;
        Check("ui:p19Yeni", TempoMeterV2Layer.P19Notch);
        yield return UiComposite("16_p19_yeni");
        float tempoB = TempoManager.Instance != null ? TempoManager.Instance.tempo : -2f;
        Check("ui:p19AyniDurum", Mathf.Approximately(tempoA, tempoB), tempoA.ToString("F1") + " / " + tempoB.ToString("F1"));
        if (holder != null) GamePause.Release(holder);
        yield return StartRoom("Route/Room_Boss_Heroine.asset", null);
        yield return ReachBoss();
        Check("ui:boss", LivingBoss() != null, LivingBoss() == null ? BossDiag() : "");
        if (TempoManager.Instance != null) TempoManager.Instance.SetTempoImmediate(78f, true);
        yield return Seconds(3.0);
        yield return CleanHud();
        // Ikinci bir kit: boss HUD'unda ikon gercekten kit kimligiyle degisiyor mu.
        WeaponSO second = AllWeapons().FirstOrDefault(w => w.weaponId == WeaponIds.Dikilitas);
        Check("ui:ikinciKit", DevCharacterOps.SetRarity(second, WeaponRarity.Efsanevi, out _) & DevCharacterOps.EquipWeapon(second, out string equipWhy), equipWhy);
        yield return Seconds(0.8);
        AbilitySlot("boss");
        yield return UiComposite("17_hud_boss");
        DevCharacterOps.SetInvulnerable(false, out _);
        Check("ui:gercekKayitDokunulmadi", DevFingerprint.Of(SaveManager.RealSaveDirectory) == DevSession.FingerprintAtEntry);
        Check("senaryoBitti", true);
    }

    /// <summary>UI-03C-R: Perk Agaci'nin daha once denenmeyen temel etkilesimleri, gercek olay isleyicileri uzerinden.</summary>
    private static IEnumerator PerkInteractions(SkillTreePanel tree)
    {
        Check("ui:perkPanel", tree != null);
        if (tree == null) yield break;
        float z0 = tree.ProbeZoom;
        tree.ProbeScroll(1f);
        yield return null;
        Check("ui:perkYakinlastir", tree.ProbeZoom > z0 + 0.01f, z0.ToString("F2") + " → " + tree.ProbeZoom.ToString("F2"));
        Vector2 p0 = tree.ProbePan;
        tree.ProbeDrag(new Vector2(90f, -50f));
        yield return null;
        Check("ui:perkKaydir", (tree.ProbePan - p0).sqrMagnitude > 1f, p0 + " → " + tree.ProbePan);
        tree.ProbeFilter(2); // Alinabilir
        yield return null;
        int dimmed = tree.ProbeDimmedCount();
        tree.ProbeFilter(0);
        yield return null;
        Check("ui:perkSuzgec", dimmed > 0 && tree.ProbeDimmedCount() == 0, "soluk " + dimmed);
        string id = tree.ProbeFirst(SealNodeState.Purchasable);
        Check("ui:perkAlinabilirVar", id != null);
        if (id == null) yield break;
        bool fav0 = tree.ProbeIsFavourite(id);
        tree.ProbeClick(id, UnityEngine.EventSystems.PointerEventData.InputButton.Right);
        bool fav1 = tree.ProbeIsFavourite(id);
        tree.ProbeClick(id, UnityEngine.EventSystems.PointerEventData.InputButton.Right);
        Check("ui:perkFavori", fav1 != fav0 && tree.ProbeIsFavourite(id) == fav0, fav0 + " → " + fav1);
        tree.ProbeTogglePlanMode();
        tree.ProbeClick(id, UnityEngine.EventSystems.PointerEventData.InputButton.Left);
        yield return null;
        bool planned = tree.ProbeIsPlanned(id);
        tree.ProbeClick(id, UnityEngine.EventSystems.PointerEventData.InputButton.Left);
        yield return null;
        bool unplanned = !tree.ProbeIsPlanned(id);
        tree.ProbeTogglePlanMode();
        Check("ui:perkPlan", planned && unplanned && !tree.ProbePlanMode, "eklendi " + planned + ", cikti " + unplanned);
        // K24: ayni dugume iki sol tik = satin alma (Enter ve "Perki Ac" ile ayni Buy yolu); test oturumunun puani harcanir.
        tree.ProbeClick(id, UnityEngine.EventSystems.PointerEventData.InputButton.Left);
        tree.ProbeClick(id, UnityEngine.EventSystems.PointerEventData.InputButton.Left);
        yield return null;
        yield return null;
        Check("ui:perkCiftTikSatinAl", tree.ProbeState(id) == SealNodeState.Owned, id + " → " + tree.ProbeState(id));
    }

    /// <summary>UI-03C-R: Demirci'de gercek Dov islemi; P22 isik/kivilcim animasyonu sonucla oynuyor mu.</summary>
    private static IEnumerator ForgeStrike()
    {
        var s = UIAcceptanceKit.OpenSmith(0);
        yield return Seconds(0.6);
        AtelierForge forge = s != null ? s.Forge : null;
        Check("ui:dovSahnesi", forge != null);
        if (forge == null) yield break;
        Color idle = forge.ArcLight, emberIdle = forge.EmberLight;
        s.Strike();
        bool executed = forge.SinceStrike < 0.5f;
        yield return Seconds(0.12);
        Color mid = forge.ArcLight;
        float ember = LightDiff(emberIdle, forge.EmberLight);
        Check("ui:tablaKoru", ember > 0.05f, "kor farki " + ember.ToString("F2"));
        float spark = forge.SparkAlpha;
        bool ok = forge.LastStrikeOk;
        string res = s.ResultMessage ?? string.Empty;
        yield return UiPanel(s, ok ? "08b_demirci_dov_basari" : "08b_demirci_dov_basarisiz");
        float diff = Mathf.Abs(idle.r - mid.r) + Mathf.Abs(idle.g - mid.g) + Mathf.Abs(idle.b - mid.b) + Mathf.Abs(idle.a - mid.a);
        Check("ui:dovAnimasyonu", executed && diff > 0.05f && spark > 0.05f && res.Contains(ok ? "Kaynadı" : "Tutmadı"),
            (ok ? "basari" : "basarisiz") + " isik farki " + diff.ToString("F2") + " kivilcim " + spark.ToString("F2"));
        yield return Seconds(1.0);
    }

    private static float LightDiff(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) + Mathf.Abs(a.a - b.a);

    /// <summary>UI-03C-R2: sinirdaki silahta gercek Uyandir islemi (yalniz test oturumu); sonuc isigi ve metni.</summary>
    private static IEnumerator ForgeAwaken()
    {
        var s = UIAcceptanceKit.OpenSmith(1);
        yield return Seconds(0.6);
        AtelierForge forge = s != null ? s.Forge : null;
        if (forge == null) { Check("ui:uyandirIslemi", false, "sahne yok"); yield break; }
        Color idle = forge.ArcLight;
        WeaponRarity before = WeaponProgressionService.GetWeaponRarity(s.SelectedWeapon);
        s.Strike();
        bool executed = forge.SinceStrike < 0.5f;
        yield return Seconds(0.12);
        float diff = LightDiff(idle, forge.ArcLight);
        bool ok = forge.LastStrikeOk;
        string res = s.ResultMessage ?? string.Empty;
        yield return UiPanel(s, ok ? "09b_demirci_uyandir_basari" : "09b_demirci_uyandir_basarisiz");
        WeaponRarity after = WeaponProgressionService.GetWeaponRarity(s.SelectedWeapon);
        Check("ui:uyandirIslemi", executed && diff > 0.05f && (after > before) == ok && res.Contains(ok ? "Kaynadı" : "Tutmadı"),
            before + " -> " + after + ", isik farki " + diff.ToString("F2"));
        yield return Seconds(1.0);
    }

    /// <summary>UI-03C-R2: Efsanevi yapilan test silahinda gercek yemin secimi; oyma isigi, etkin yemin ve metin.</summary>
    private static IEnumerator ForgeOath()
    {
        var s = UIAcceptanceKit.OpenSmith(2);
        if (s == null || s.SelectedWeapon == null || !DevSession.Mutable(out _)) { Check("ui:yeminIslemi", false, "silah/oturum yok"); yield break; }
        WeaponSO w = s.SelectedWeapon;
        WeaponProgressionService.SetWeaponRarity(WeaponKeyResolver.KeyOf(w), WeaponRarity.Efsanevi, false);
        s.RefreshAll();
        yield return Seconds(0.4);
        yield return UiPanel(s, "10b_demirci_yemin_secilebilir");
        string active = WeaponProgressionService.GetActiveOathId(w), pick = null;
        foreach (OathOption o in WeaponProgressionService.GetOathOptions(w))
            if (o != null && !string.IsNullOrWhiteSpace(o.id) && o.id != active) { pick = o.id; break; }
        Color idle = s.Forge != null ? s.Forge.EngravingLight : Color.clear;
        s.SelectOath(pick);
        yield return Seconds(0.12);
        float diff = s.Forge != null ? LightDiff(idle, s.Forge.EngravingLight) : 0f;
        yield return UiPanel(s, "10c_demirci_yemin_kazindi");
        Check("ui:yeminIslemi", pick != null && WeaponProgressionService.GetActiveOathId(w) == pick && diff > 0.05f && !string.IsNullOrEmpty(s.ResultMessage),
            w.weaponName + " / " + pick + ", oyma isigi farki " + diff.ToString("F2"));
        yield return Seconds(0.6);
    }

    private static IEnumerator CleanHud()
    {
        DevCharacterOps.SetInvulnerable(true, out _);
        PlayerCombat pc = Player();
        if (pc != null) DevCharacterOps.SetHealth(pc.maxHealth, out _);
        yield return Seconds(1.6); // hasar flasi ve nabiz soner
        Check("ui:temizHud", pc != null && pc.currentHealth >= pc.maxHealth - 0.01f, pc != null ? pc.currentHealth.ToString("F0") : "yok");
    }

    private static IEnumerator UiPanel(Component inside, string name)
    {
        if (inside == null) { Check("goruntu:" + name, false, "panel yok"); yield break; }
        Component c = inside.GetComponentInParent<Canvas>(true) != null ? inside : inside.GetComponentInChildren<Canvas>(true);
        yield return ShotPanelTo(c, uiShots + "/" + name + ".png");
        Check("goruntu:" + name, System.IO.File.Exists(System.IO.Path.Combine(AssetStudioCapture.ProjectRoot, uiShots + "/" + name + ".png")));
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
    private static IEnumerator UiComposite(string name, int w = 1600, int h = 900, System.Action<Camera> measure = null)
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
        // Dunyaya bagli yazilar (kapi, mercek) yerini oyun kamerasindan okur: o da ayni boyutta hedefe cizsin.
        Camera world = IsoStage.ActiveCamera;
        RenderTexture worldTarget = world != null ? world.targetTexture : null, sized = new RenderTexture(w, h, 24);
        if (world != null) world.targetTexture = sized;
        for (int i = 0; i < 4; i++) yield return null;
        Canvas.ForceUpdateCanvases();
        measure?.Invoke(camera);
        Texture2D ui = AssetStudioCapture.CaptureTexture(camera, w, h, 0);
        if (world != null) world.targetTexture = worldTarget;
        Object.Destroy(sized);
        foreach (Canvas c in canvases) { if (c == null) continue; c.renderMode = RenderMode.ScreenSpaceOverlay; c.worldCamera = null; }
        RenderTexture target = camera.targetTexture;
        camera.targetTexture = null;
        Object.Destroy(camera.gameObject);
        Object.Destroy(target);
        if (bg == null && ui != null) // ana menude dunya kamerasi yok: zemin bos, arayuz tam ekran
        {
            bg = new Texture2D(w, h, TextureFormat.RGBA32, false);
            bg.SetPixels32(new Color32[w * h]);
        }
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
            AssetStudioCapture.WritePng(bg, uiShots + "/" + name + ".png");
        }
        Check("goruntu:" + name, ok, "oyun " + (bg != null) + ", ui " + (ui != null) + ", tuval " + canvases.Count);
        if (bg != null) Object.DestroyImmediate(bg);
        if (ui != null) Object.DestroyImmediate(ui);
        yield return null;
    }
}
