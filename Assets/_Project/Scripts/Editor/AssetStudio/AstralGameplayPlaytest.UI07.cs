using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// UI-07 butunlesik kabul (StartUI06 -tbUI07; gercek Game View, ayri masaustu, izole kopya). Dort ekran orani, azaltilmis
/// hareket, girdi sizmasi, odak ve Esc, hareketli Ayaz egitimi, kapi yazilari, kukla temizligi, UI maliyeti, UI-05'te yalniz
/// onizlemeyle gorulen iki son (gercek rotadan) ve Developer Mode'dan normal oyuna donus.
/// Oran karsilastirmasi farka bakar: 16:9 yerlesimi onayli oldugundan, 16:9'da olmayan tasma ve cakisma kusurdur.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static bool UI07Run => !Application.isBatchMode && UI07Has("-tbUI07");
    private static bool UI07Has(string flag) => Array.IndexOf(Environment.GetCommandLineArgs(), flag) >= 0;
    private const string UI07Phase = "TempoBlade.UI07.Donus", UI07Part = "Docs/AssetStudio/raporlar/ui07-bolum1.json";

    private static readonly (string id, int w, int h)[] UI07Sizes =
        { ("16x9", 1920, 1080), ("21x9", 2560, 1080), ("16x10", 1920, 1200), ("5x4", 1280, 1024) };

    private static IEnumerator UI07Entry() => SessionState.GetString(UI07Phase, "").Length > 0 ? UI07Return() : UI07Scenario();

    private static IEnumerator UI07Scenario()
    {
        report["schema"] = "tb.ui07/1";
        uiShots = "Docs/AssetStudio/onizleme/unity/ui07";
        Application.runInBackground = true;
        yield return UI06GameView();
        yield return Until(() => DevModeRoot.Instance != null && SaveManager.Instance != null && Player() != null, 30);
        SceneManager.LoadScene("Hub");
        yield return UI07Hub();
        bool entered = DevSession.EnterTest(DevProfileKind.Bagimsiz, out string why);
        Check("ui07:testOturumu", entered && DevSession.IsTest && SaveSandbox.DevSession, why);
        if (!entered) yield break;
        yield return Seconds(0.2);
        yield return UI07Hub();
        Check("ui07:profil", UIAcceptanceKit.Seed(out string seed), seed);
        DonanSaniye.Ayar.perRunCap = 0;
        HeroFormState.SetForm(TempoBladeForm.None, false);
        if (!AstralGameplayLook.Wanted) yield return F8();

        if (UI07Has("-tbUI07Duzeltme")) yield return UI07Fixes();
        else if (!UI07Has("-tbUI07Rota"))
        {
            yield return UI07Menus();
            yield return UI07Input();
            yield return UI07Motion();
            yield return UI07Ayaz();
            yield return UI05StartRun();
            yield return UI07Hud();
            yield return UI07Dummy();
            yield return UI07Perf("savas");
            yield return UI07Doors();
            SceneManager.LoadScene("Hub");
            yield return UI07Hub();
            yield return UI07PerfScreens();
        }
        if (!UI07Has("-tbUI07Kisa") && !UI07Has("-tbUI07Duzeltme"))
        {
            yield return UI07Route(TempoBladeForm.Human, true);
            yield return UI07Route(TempoBladeForm.Demon, false);
        }

        Check("ui07:parmakIzi", DevSession.VerifyRealUntouched(out string detail), detail);
        Check("ui07:temizDurum", !GamePause.IsPaused && !ModalUIManager.HasOpenModal && !EscapeRouter.HasOpenPanel && Time.timeScale == 1f);
        // Normal oyuna donus Play'i kapatip yeniden acar (alan yeniden yuklenir): ilk bolum dosyaya, izler SessionState'e yazilir.
        report["checks"] = checks;
        report["errors"] = errors;
        report["errorSamples"] = errorSamples;
        Directory.CreateDirectory(Path.GetDirectoryName(UI07Part));
        File.WriteAllText(UI07Part, AssetStudioShowcase.ToJson(report, 0));
        string failed = string.Join(", ", checks.Cast<Dictionary<string, object>>().Where(c => !(bool)c["ok"]).Select(c => (string)c["name"]));
        SessionState.SetString(UI07Phase, checks.Count + "|" + errors + "|" + failed);
        SessionState.SetString(UI07Phase + ".iz", DevSession.FingerprintAtEntry);
        AstralSliceInputRig.End();
        DevSession.ReturnToNormal();
        while (true) yield return null;
    }

    private static IEnumerator UI07Return()
    {
        string[] part = SessionState.GetString(UI07Phase, "").Split('|');
        string print = SessionState.GetString(UI07Phase + ".iz", "");
        SessionState.EraseString(UI07Phase);
        SessionState.EraseString(UI07Phase + ".iz");
        report["schema"] = "tb.ui07.donus/1";
        report["bolum1"] = UI07Part;
        Check("ui07:bolum1", part.Length == 3 && part[1] == "0" && part[2] == "", string.Join(" | ", part));
        yield return Until(() => SaveManager.Instance != null && Player() != null, 30);
        yield return Seconds(0.5);
        Check("donus:normalOturum", !DevSession.IsTest && !SaveSandbox.Active && !SaveManager.Instance.IsSandboxed && !DevModeRoot.Open);
        Check("donus:degisiklikKapali", !DevSession.Mutable(out string why) && !DevTime.SetSpeed(2f, out _) && Time.timeScale == 1f, why);
        Check("donus:kayitAyni", print.Length > 0 && DevFingerprint.Of(SaveManager.RealSaveDirectory) == print);
        Check("donus:azaltilmisHareketSizmadi", !TempoSettings.ReducedMotion);
        Check("senaryoBitti", true);
    }

    private static IEnumerator UI07Hub()
    {
        yield return Until(() => SceneManager.GetActiveScene().name == "Hub" && HubManager.Instance != null && Player() != null, 30);
        yield return Seconds(0.8);
    }

    // ---------------------------------------------------------------- dort oran

    private static readonly Dictionary<string, object> ratioNotes = new Dictionary<string, object>();

    private static float UI07Alpha(Transform t)
    {
        float a = 1f;
        foreach (CanvasGroup g in t.GetComponentsInParent<CanvasGroup>()) { a *= g.alpha; if (g.ignoreParentGroups) break; }
        return a;
    }

    private static string UI07Path(Transform t)
    {
        string p = t.name;
        for (Transform u = t.parent; u != null; u = u.parent) p = u.name + "#" + u.GetSiblingIndex() + "/" + p;
        return p;
    }

    private static Rect UI07View(Camera cam, Transform t, Vector3 min, Vector3 max)
    {
        Vector3 a = cam.WorldToViewportPoint(t.TransformPoint(min)), b = cam.WorldToViewportPoint(t.TransformPoint(max));
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    private static Rect UI07View(Camera cam, RectTransform t) => UI07View(cam, t, t.rect.min, t.rect.max);

    /// <summary>Gorunen yazilar ve dugmeler ekranda mi, kirpilan yazi var mi; ust uste binen yazi ciftleri (yol adiyla).</summary>
    private static void UI07Measure(Camera cam, HashSet<string> cut, HashSet<string> outside, HashSet<string> pairs)
    {
        var seen = new List<(string path, string text, Rect r, Canvas canvas)>();
        foreach (TMPro.TMP_Text t in Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None))
        {
            var ui = t as TMPro.TextMeshProUGUI;
            Canvas c = ui != null ? ui.canvas : null;
            if (c == null || c.rootCanvas.worldCamera != cam || !t.isActiveAndEnabled || string.IsNullOrWhiteSpace(t.text) || t.color.a < 0.05f || UI07Alpha(t.transform) < 0.05f) continue;
            bool clipped = t.GetComponentInParent<RectMask2D>() != null || t.GetComponentInParent<Mask>() != null;
            string path = UI07Path(t.transform);
            if (path.StartsWith("PromptCanvas")) continue; // dunyaya bagli Hub etiketi: kadraj disina cikmasi dogaldir
            if (t.isTextTruncated) cut.Add(path + " = " + t.text);
            if (clipped) continue;
            Rect r = UI07View(cam, t.transform, t.textBounds.min, t.textBounds.max);
            if (r.xMin < -0.002f || r.yMin < -0.002f || r.xMax > 1.002f || r.yMax > 1.002f) outside.Add(path + " = " + t.text);
            seen.Add((path, t.text, r, c.rootCanvas));
        }
        foreach (Selectable s in Object.FindObjectsByType<Selectable>(FindObjectsSortMode.None))
        {
            Canvas c = s.GetComponentInParent<Canvas>();
            if (c == null || c.rootCanvas.worldCamera != cam || UI07Alpha(s.transform) < 0.05f || s.GetComponentInParent<RectMask2D>() != null || s.GetComponentInParent<Mask>() != null) continue;
            Rect r = UI07View(cam, (RectTransform)s.transform);
            if (r.width < 0.98f && (r.xMin < -0.004f || r.yMin < -0.004f || r.xMax > 1.004f || r.yMax > 1.004f)) outside.Add(UI07Path(s.transform) + " (dugme)");
        }
        for (int i = 0; i < seen.Count; i++)
            for (int j = i + 1; j < seen.Count; j++)
            {
                if (seen[i].canvas != seen[j].canvas) continue;
                float area = EgitimYerlesim.Overlap(seen[i].r, seen[j].r), small = Mathf.Min(seen[i].r.width * seen[i].r.height, seen[j].r.width * seen[j].r.height);
                if (small > 0f && area > small * 0.12f) pairs.Add(seen[i].path + " [" + seen[i].text + "] x " + seen[j].path + " [" + seen[j].text + "]");
            }
    }

    private static IEnumerator UI07Ratios(string screen, Action<Camera, string> also = null)
    {
        HashSet<string> cut0 = null, out0 = null, pair0 = null;
        foreach ((string id, int w, int h) in UI07Sizes)
        {
            var cut = new HashSet<string>();
            var outside = new HashSet<string>();
            var pairs = new HashSet<string>();
            yield return UiComposite(screen + "_" + id, w, h, cam => { UI07Measure(cam, cut, outside, pairs); also?.Invoke(cam, id); });
            if (cut0 == null) { cut0 = cut; out0 = outside; pair0 = pairs; ratioNotes[screen + ":16x9"] = string.Join(" || ", cut.Concat(outside).Take(6)); }
            string[] bad = (id == "16x9" ? cut.Concat(outside) : cut.Except(cut0).Concat(outside.Except(out0)).Concat(pairs.Except(pair0))).Take(6).ToArray();
            Check("oran:" + screen + ":" + id, bad.Length == 0, string.Join(" || ", bad));
        }
        report["oranNotlari"] = ratioNotes;
    }

    private static IEnumerator UI07Menus()
    {
        SceneManager.LoadScene("MainMenu");
        yield return Until(() => SceneManager.GetActiveScene().name == "MainMenu" && Object.FindAnyObjectByType<TempoMenuList>() != null, 20);
        yield return Seconds(0.8);
        yield return UI07Ratios("01_anamenu");
        SceneManager.LoadScene("Hub");
        yield return UI07Hub();
        yield return UI07Ratios("02_hub");
        PauseManager.Instance.PauseGame();
        yield return Seconds(0.3);
        yield return UI07Ratios("03_duraklatma");
        TempoSettingsPanel.Toggle(TempoPausePanel.Instance.GetComponentInChildren<Canvas>(true));
        yield return Seconds(0.3);
        var settings = Object.FindAnyObjectByType<TempoSettingsPanel>();
        Check("esc:ayarlarAcik", settings != null);
        if (settings != null)
        {
            yield return UI07Ratios("04_ayarlar");
            settings.ShowTab(3);
            yield return Seconds(0.2);
            yield return UI07Ratios("05_kontroller");
        }
        yield return Esc();
        Check("esc:ayarlardanDuraklatmaya", PauseOpen && GamePause.IsPaused && !TempoPausePanel.Instance.IsSettingsOpen);
        yield return Esc();
        Check("esc:duraklatmadanOyuna", !PauseOpen && !GamePause.IsPaused && !EscapeRouter.HasOpenPanel);

        UIAcceptanceKit.OpenSeals(-1);
        yield return Seconds(0.5);
        yield return UI07Ratios("06_alti_muhur");
        SkillTreePanel.ShowSeal(1);
        yield return Seconds(0.5);
        yield return UI07Ratios("07_perk_agaci");
        yield return Esc();
        if (SkillTreePanel.IsOpenNow) yield return Esc();
        Check("esc:agacKapandi", !SkillTreePanel.IsOpenNow && !ModalUIManager.HasOpenModal && !PauseOpen);
        for (int t = 0; t < 2; t++) { UIAcceptanceKit.OpenShop(t); yield return Seconds(0.4); yield return UI07Ratios("08_dukkan" + t); }
        for (int t = 0; t < 3; t++) { UIAcceptanceKit.OpenSmith(t); yield return Seconds(0.4); yield return UI07Ratios("09_demirci" + t); }
        for (int t = 0; t < 3; t++) { UIAcceptanceKit.OpenInventory(t); yield return Seconds(0.4); yield return UI07Ratios("10_envanter" + t); }
        UIAcceptanceKit.CloseAll();
        yield return Seconds(0.2);
        KalipDefteriPanel kalip = Find<KalipDefteriPanel>();
        if (kalip != null) { Call(kalip, "TryOpen"); yield return Seconds(0.3); yield return UI07Ratios("11_kalip"); yield return Esc(); }
        TempoPediaSaveState s = TempoPediaBook.State;
        s.SetFlag(PediaRules.SeenFlag("Enemy_Melee"));
        s.Add(PediaRules.KillKey("Enemy_Melee"), 16);
        TempoPediaPanel.Open("dusman.Enemy_Melee");
        yield return Seconds(0.3);
        yield return UI07Ratios("12_tempopedia");
        yield return Esc();
        NabizOdasiPanel.Open();
        yield return Seconds(0.3);
        yield return UI07Ratios("13_nabiz");
        yield return Esc();
        yield return UI05Scene(NpcIds.Lilith, "altin:guven", DiyalogAilesi.Altin, "14_diyalog", true);
        yield return UI07Ratios("14_diyalog");
        NpcDialoguePanel.Close();
        yield return null;
        Check("ui07:menulerTemizKapandi", !GamePause.IsPaused && !ModalUIManager.HasOpenModal && !EscapeRouter.HasOpenPanel, ModalUIManager.CurrentModalId);
    }

    /// <summary>Hedefli duzeltme turu: yalniz ilk kosuda kusurlu bulunan ekranlar ve girdi.</summary>
    private static IEnumerator UI07Fixes()
    {
        SceneManager.LoadScene("MainMenu");
        yield return Until(() => SceneManager.GetActiveScene().name == "MainMenu" && Object.FindAnyObjectByType<TempoMenuList>() != null, 20);
        yield return Seconds(0.6);
        yield return UI07Ratios("01_anamenu");
        SceneManager.LoadScene("Hub");
        yield return UI07Hub();
        UIAcceptanceKit.OpenSeals(-1);
        yield return Seconds(0.4);
        yield return UI07Ratios("06_alti_muhur");
        SkillTreePanel.ShowSeal(1);
        yield return Seconds(0.4);
        yield return UI07Ratios("07_perk_agaci");
        yield return Esc();
        if (SkillTreePanel.IsOpenNow) yield return Esc();
        UIAcceptanceKit.OpenShop(0); yield return Seconds(0.3); yield return UI07Ratios("08_dukkan0");
        UIAcceptanceKit.OpenSmith(0); yield return Seconds(0.3); yield return UI07Ratios("09_demirci0");
        UIAcceptanceKit.OpenInventory(0); yield return Seconds(0.5); yield return UI07Ratios("10_envanter0");
        UIAcceptanceKit.OpenInventory(2); yield return Seconds(0.4); yield return UI07Ratios("10_envanter2");
        UIAcceptanceKit.CloseAll();
        yield return Seconds(0.2);
        yield return UI07Input();
        yield return UI05StartRun();
        Check("rota:formSecimi", DevStory.RunBigBossFlow(out string open) && FormChoiceUI.Instance != null && FormChoiceUI.Instance.IsShowing, open);
        yield return Seconds(0.3);
        Press(FormChoiceUI.Instance, "BOYNUZU KIR");
        yield return UI07Ratios("21_form");
        Press(FormChoiceUI.Instance, "Onayla");
        yield return Seconds(0.3);
        foreach ((string shot, Func<bool> show) in new (string, Func<bool>)[]
        {
            ("24_karar_onizleme", () => DevStory.PreviewSecondChoice(TempoBladeForm.Human, out _)),
            ("25_zamandurdu_onizleme", () => DevStory.PreviewFinalIntro(TempoBladeForm.Human, out _)),
            ("26_son_onizleme", () => DevStory.PreviewEnding(TempoBladeForm.Demon, false, out _))
        })
        {
            Check("onizleme:" + shot, show());
            yield return Seconds(1.1);
            StoryPanelUI ui = StoryPanelUI.Instance;
            bool choice = ui.Presentation.sahne == HikayeSahnesi.Karar;
            if (choice) Press(ui, DevStory.Route(TempoBladeForm.Human).spareOptionLabel);
            yield return UI07Ratios(shot);
            Press(ui, choice ? "Onayla" : "Kapat");
            yield return Seconds(0.2);
        }
    }

    // ---------------------------------------------------------------- girdi, odak, Esc

    /// <summary>Girdi tutucu oyun dongusunde okunur: EditorApplication.update icinde Screen editor penceresinin boyutudur.</summary>
    private static IEnumerator UI07Blocked(bool[] result)
    {
        bool done = false;
        Canvas.WillRenderCanvases read = () => { result[0] = GameplayInputBlock.Blocked; done = true; };
        Canvas.willRenderCanvases += read;
        yield return Until(() => done, 2);
        Canvas.willRenderCanvases -= read;
    }

    private static IEnumerator UI07Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

    private static IEnumerator UI07Input()
    {
        PlayerCombat pc = Player();
        AstralSliceInputRig.Pair(pc.gameObject);
        int attacks = 0;
        Action<PlayerAttackFeedbackData> count = _ => attacks++;
        pc.OnAttackStarted += count;
        Vector2 at = pc.transform.position;
        ShopUI shop = UIAcceptanceKit.OpenShop(0);
        yield return Seconds(0.3);
        AstralSliceInputRig.PointAtScreen(new Vector2(6f, 6f));
        AstralSliceInputRig.Hold(Key.S, true);
        AstralSliceInputRig.ClickLeft(4);
        AstralSliceInputRig.Tap(Key.Space);
        yield return Seconds(0.5);
        AstralSliceInputRig.Hold(Key.S, false);
        Check("girdi:pencereAcikkenSizmaz", shop != null && attacks == 0 && Vector2.Distance(at, pc.transform.position) < 0.02f,
            attacks + " saldiri, " + Vector2.Distance(at, pc.transform.position).ToString("F3") + " m");
        AstralSliceInputRig.Tap(Key.Tab);
        yield return UI07Frames(8);
        Check("girdi:ikinciPencereAcilmaz", !SkillTreePanel.IsOpenNow);
        yield return Esc();
        Check("esc:tekKatmanKapatir", !ModalUIManager.HasOpenModal && !PauseOpen);

        // Developer Mode: imlec panelin ustundeyken arayuz kisayollari oyuna gecmez.
        var view = new Vector2(UI07Sizes[0].w, UI07Sizes[0].h);
        var blocked = new bool[1];
        AstralSliceInputRig.PointAtScreen(new Vector2(view.x * 0.5f, view.y - 8f));
        AstralSliceInputRig.Tap(Key.F12);
        yield return Until(() => DevModeRoot.Open, 2);
        yield return UI07Frames(6);
        yield return UI07Blocked(blocked);
        Check("dev:girdiTutulur", DevModeRoot.Open && blocked[0], "acik " + DevModeRoot.Open + ", tutuldu " + blocked[0]);
        var stats = Object.FindAnyObjectByType<StatsPanel>(FindObjectsInactive.Include);
        AstralSliceInputRig.Tap(Key.Tab);
        yield return UI07Frames(8);
        bool tree = SkillTreePanel.IsOpenNow;
        if (tree) yield return Esc();
        AstralSliceInputRig.Tap(TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Stats));
        yield return UI07Frames(8);
        Check("dev:kisayolSizmaz", !tree && !(stats != null && stats.IsOpen) && attacks == 0, "agac " + tree + ", envanter " + (stats != null && stats.IsOpen));
        if (stats != null && stats.IsOpen) stats.ClosePanel();
        AstralSliceInputRig.Tap(Key.F12);
        yield return Until(() => !DevModeRoot.Open, 2);
        AstralSliceInputRig.PointAtScreen(view * 0.5f);
        yield return UI07Frames(6);
        yield return UI07Blocked(blocked);
        // Test oturumunda Tab (Perk Agaci) bilerek kapalidir (SkillTreeManager.RequestOpenPanel); envanter tusu kullanilir.
        AstralSliceInputRig.Tap(TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Stats));
        yield return UI07Frames(10);
        stats = Object.FindAnyObjectByType<StatsPanel>(FindObjectsInactive.Include);
        Check("dev:kapanincaKisayolDoner", !blocked[0] && stats != null && stats.IsOpen, "tutuldu " + blocked[0]);
        if (stats != null && stats.IsOpen) stats.ClosePanel();
        yield return UI07Frames(6);
        pc.OnAttackStarted -= count;

        // Odak: duraklatmada klavye; gamepad yalniz olculur (UI-K14: tam destek erteli).
        PauseManager.Instance.PauseGame();
        yield return Seconds(0.3);
        GameObject first = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        AstralSliceInputRig.Tap(Key.DownArrow);
        yield return UI07Frames(12);
        GameObject second = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        Check("odak:klavye", second != null && second != first && second.GetComponentInParent<TempoPausePanel>() != null,
            (first != null ? first.name : "yok") + " -> " + (second != null ? second.name : "yok"));
        Gamepad pad = InputSystem.AddDevice<Gamepad>("UI07Gamepad");
        yield return UI07Frames(3);
        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadDown));
        yield return UI07Frames(6);
        InputSystem.QueueStateEvent(pad, new GamepadState());
        yield return UI07Frames(6);
        GameObject third = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.East));
        yield return UI07Frames(6);
        bool padBack = !PauseOpen;
        InputSystem.QueueStateEvent(pad, new GamepadState());
        yield return UI07Frames(3);
        report["gamepad"] = new Dictionary<string, object> { ["yonTusuOdakTasir"] = third != null && third != second, ["BGeriKapatir"] = padBack, ["karar"] = "UI-K14: tam destek erteli" };
        InputSystem.RemoveDevice(pad);
        if (PauseOpen) yield return Esc();
        Check("odak:kapaninca", !PauseOpen && !GamePause.IsPaused);
    }

    // ---------------------------------------------------------------- azaltilmis hareket

    private static IEnumerator UI07Movers(HashSet<string> moved, double seconds)
    {
        var start = new Dictionary<RectTransform, (Vector3 p, Quaternion r, Vector3 s)>();
        foreach (RectTransform t in Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None)) start[t] = (t.localPosition, t.localRotation, t.localScale);
        for (double until = EditorApplication.timeSinceStartup + seconds; EditorApplication.timeSinceStartup < until;)
        {
            yield return null;
            foreach (var k in start)
                if (k.Key != null && ((k.Key.localPosition - k.Value.p).sqrMagnitude > 0.01f || Quaternion.Angle(k.Key.localRotation, k.Value.r) > 0.05f
                    || (k.Key.localScale - k.Value.s).sqrMagnitude > 1e-6f))
                    moved.Add(k.Key.name);
        }
    }

    private static IEnumerator UI07MotionPair(string where, Action open)
    {
        TempoSettings.ReducedMotion = false;
        open();
        yield return Seconds(1.4);
        var normal = new HashSet<string>();
        yield return UI07Movers(normal, 0.6);
        TempoSettings.ReducedMotion = true;
        open();
        yield return Seconds(1.2);
        var still = new HashSet<string>();
        yield return UI07Movers(still, 0.6);
        TempoSettings.ReducedMotion = false;
        Check("hareket:" + where, still.Count == 0 && normal.Count > 0, "normal " + normal.Count + " (" + string.Join(", ", normal.Take(6)) + "), azaltilmis "
            + still.Count + " (" + string.Join(", ", still.Take(8)) + ")");
    }

    private static IEnumerator UI07Motion()
    {
        for (int t = 1; t < 3; t++) { int tab = t; yield return UI07MotionPair("demirci" + tab, () => UIAcceptanceKit.OpenSmith(tab)); }
        yield return UI07MotionPair("perkAgaci", () => UIAcceptanceKit.OpenSeals(1));
        for (int i = 0; i < 3 && (SkillTreePanel.IsOpenNow || PauseOpen); i++) yield return Esc();
        UIAcceptanceKit.CloseAll();
        yield return Seconds(0.2);
    }

    // ---------------------------------------------------------------- hareketli Ayaz

    /// <summary>Oyuncu dort yone kosarken serit ve balon karakterleri ne kadar sure ortuyor (kare kare).</summary>
    private static IEnumerator UI07Ayaz()
    {
        HubNpc ayaz = HubNpc.Find(NpcIds.Ayaz);
        if (ayaz == null) { Check("ayaz:var", false); yield break; }
        IliskiService.Data.formsLearned = 3;
        Vector2 spot = (Vector2)ayaz.transform.position + new Vector2(-0.8f, -3.6f);
        Move(Player().transform, spot + Vector2.down * 2.4f);
        yield return Seconds(1.2);
        Move(Player().transform, spot);
        yield return Seconds(0.6);
        AstralSliceInputRig.Pair(Player().gameObject);
        if (!TrainingArea.Begin()) { Check("ayaz:basladi", false); yield break; }
        yield return Until(() => TrainingArea.Echo != null && TrainingArea.Hud != null, 3);
        DevCharacterOps.SetInvulnerable(true, out _);
        AyazHud hud = TrainingArea.Hud;
        int frames = 0, covered = 0, flips = 0, bubbleHits = 0;
        float run = 0f, worst = 0f, walked = 0f, next = 0f;
        bool low = hud.IsLow;
        Vector2 last = Player().transform.position;
        Key[] path = { Key.W, Key.D, Key.W, Key.A, Key.S, Key.A, Key.W, Key.D, Key.S, Key.W };
        for (int i = 0; i < path.Length; i++)
        {
            AstralSliceInputRig.Hold(path[i], true);
            for (double until = EditorApplication.timeSinceStartup + 0.8; EditorApplication.timeSinceStartup < until;)
            {
                yield return null;
                if (!TrainingArea.Running || TrainingArea.Hud == null) break;
                if (Time.unscaledTime > next) { next = Time.unscaledTime + 3f; IliskiBubble.Show(ayaz.transform, IliskiBubble.LastText, 3f); }
                Vector2 now = Player().transform.position;
                walked += Vector2.Distance(now, last);
                last = now;
                frames++;
                Rect strip = hud.StripRect, bubble = IliskiBubble.LastRect;
                bool over = false;
                foreach (Transform t in TrainingArea.Actors)
                {
                    Rect r = EgitimYerlesim.Actor(t, hud.Canvas);
                    over |= EgitimYerlesim.Overlap(r, strip) > r.width * r.height * 0.1f;
                }
                if (EgitimYerlesim.Overlap(bubble, strip) > 0f) bubbleHits++;
                if (over) { covered++; run += Time.unscaledDeltaTime; worst = Mathf.Max(worst, run); } else run = 0f;
                if (hud.IsLow != low) { low = hud.IsLow; flips++; }
            }
            AstralSliceInputRig.Hold(path[i], false);
            if (!TrainingArea.Running || TrainingArea.Hud == null) break;
            if (i == 2 || i == 6) yield return UiComposite("15_ayaz_hareket_" + i, 1920, 1080);
        }
        string detail = frames + " kare, " + walked.ToString("F1") + " m; serit ortme " + covered + " kare, en uzun " + worst.ToString("F2") + " sn; yer degistirme " + flips + "; balon-serit " + bubbleHits;
        Check("ayaz:hareketliYurudu", walked > 4f && frames > 60, detail);
        Check("ayaz:hareketliSeritAcik", worst <= 0.6f && flips <= 8, detail);
        Check("ayaz:hareketliBalonAcik", bubbleHits <= frames * 0.05f, detail);
        if (TrainingArea.Running) yield return UI07Ratios("16_ayaz");
        yield return Esc();
        Check("ayaz:escBirakir", !TrainingArea.Running && !PauseOpen);
        yield return Seconds(0.3);
    }

    // ---------------------------------------------------------------- savas HUD'u ve kapilar

    private static Dictionary<string, RectTransform> UI07HudBlocks()
    {
        var d = new Dictionary<string, RectTransform>();
        void Add(string n, Transform t) { if (t is RectTransform r && t.gameObject.activeInHierarchy && UI07Alpha(t) > 0.05f) d[n] = r; }
        var heart = Object.FindAnyObjectByType<HeartHealthView>();
        if (heart != null) Add("can", heart.Root);
        var blade = Object.FindAnyObjectByType<TempoBladeMeterUI>();
        if (blade != null) Add("tempo", blade.transform);
        var hud = Object.FindAnyObjectByType<OlcuNabizHUD>();
        if (hud != null)
            foreach ((string field, string name) in new[] { ("olcuRoot", "olcu"), ("abilityRoot", "yetenek"), ("laneTutorial", "ders") })
            {
                object v = typeof(OlcuNabizHUD).GetField(field, Hidden | System.Reflection.BindingFlags.Instance)?.GetValue(hud);
                Add(name, v is GameObject g ? (g != null ? g.transform : null) : v is Component c && c != null ? c.transform : null);
            }
        GameObject n1 = GameObject.Find("Nabiz"), b1 = GameObject.Find("BossHealthBar");
        if (n1 != null) Add("nabiz", n1.transform);
        if (b1 != null) Add("boss", b1.transform);
        return d;
    }

    /// <summary>HUD bloklari ekranda kalir; 16:9'da ayrik olan iki blok baska oranda ust uste binmez.</summary>
    private static Action<Camera, string> UI07HudProbe(string where)
    {
        HashSet<string> basePairs = null;
        return (cam, id) =>
        {
            Dictionary<string, Rect> r = UI07HudBlocks().ToDictionary(k => k.Key, k => UI07View(cam, k.Value));
            var pairs = new HashSet<string>();
            string[] n = r.Keys.ToArray();
            for (int i = 0; i < n.Length; i++)
                for (int j = i + 1; j < n.Length; j++)
                    if (EgitimYerlesim.Overlap(r[n[i]], r[n[j]]) > 0.00002f) pairs.Add(n[i] + "-" + n[j]);
            if (basePairs == null) basePairs = pairs;
            string[] bad = pairs.Except(basePairs).Concat(r.Where(k => k.Value.xMin < -0.01f || k.Value.xMax > 1.01f || k.Value.yMin < -0.01f || k.Value.yMax > 1.01f)
                .Select(k => k.Key + " tasti")).ToArray();
            Check("hud:" + where + ":" + id, bad.Length == 0 && r.Count >= 3, string.Join(", ", bad) + " | " + string.Join(" ", n) + " | 16:9 " + string.Join(" ", basePairs));
        };
    }

    private static IEnumerator UI07Hud()
    {
        DevCharacterOps.SetRarity(Player().currentWeapon, WeaponRarity.Efsanevi, out _);
        yield return CleanHud();
        TempoManager.Instance.SetTempoImmediate(92f, true);
        yield return Seconds(1.0);
        yield return UI07Ratios("17_hud", UI07HudProbe("savas"));

        // Azaltilmis hareket, dusuk can ve yuksek tempo: kalp, kilic ve rakam kipirdamaz.
        foreach (EnemyBase e in Living()) e.Stun(20f);
        keepAlive = false;
        var sets = new[] { new HashSet<string>(), new HashSet<string>() };
        for (int i = 0; i < 2; i++)
        {
            TempoSettings.ReducedMotion = i == 1;
            TempoManager.Instance.SetTempoImmediate(92f, true);
            DevCharacterOps.SetHealth(Player().maxHealth * 0.2f, out _);
            yield return Seconds(1.2);
            var all = new HashSet<string>();
            foreach (Component root in new Component[] { Object.FindAnyObjectByType<HeartHealthView>(), Object.FindAnyObjectByType<TempoBladeMeterUI>() })
                if (root != null)
                    foreach (RectTransform t in root.GetComponentsInChildren<RectTransform>()) all.Add(t.name);
            var moved = new HashSet<string>();
            yield return UI07Movers(moved, 0.8);
            sets[i].UnionWith(moved.Intersect(all));
        }
        TempoSettings.ReducedMotion = false;
        keepAlive = true;
        Check("hareket:hud", sets[0].Count > sets[1].Count, "normal " + string.Join(", ", sets[0]) + " | azaltilmis " + string.Join(", ", sets[1]));
        yield return Seconds(0.2);
    }

    private static int UI07DummyCount() =>
        Object.FindObjectsByType<EnemyBase>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(e => e.name.StartsWith("Enemy_Dummy", StringComparison.Ordinal));

    private static IEnumerator UI07Dummy()
    {
        int before = UI07DummyCount();
        Vector2 at = (Vector2)Player().transform.position + Vector2.right * 2f;
        EnemyBase a = DevDummy.Spawn(at, out string why);
        bool spawned = a != null;
        DevDummy.ClearSpawned();
        yield return Seconds(1.0);
        Check("dev:ayniKaredeTemizlenenKuklaKalmaz", spawned && a == null && UI07DummyCount() == before, why + " " + before + " -> " + UI07DummyCount());
        EnemyBase b = DevDummy.Spawn(at, out why);
        yield return Seconds(0.4);
        bool born = b != null && b.IsAlive;
        DevDummy.ClearSpawned();
        yield return Seconds(2.0);
        Check("dev:dogmusKuklaOlumAkisiylaGider", born && UI07DummyCount() == before, UI07DummyCount());
    }

    private static IEnumerator UI07Doors()
    {
        SealBoonRun.ResetRun();
        SealBoonRun.SeedForTest(7);
        TempoManager.Instance.SetTempoImmediate(97f, true);
        yield return ClearRoom("ui07");
        yield return Until(() => SealBoonRun.Doors.Keys.Any(d => d != null && d.State == RewardDoor.DoorState.Unlocked), 10);
        TempoManager.Instance.SetTempoImmediate(97f, true);
        SealBoonRun.AssignDoors(RoomManagerDoors(), PossibleRewards(), true);
        yield return Seconds(1.6);
        int labels = 0, hits = 0, frames = 0;
        var where = new List<string>();
        string[] keep = { "can", "tempo", "nabiz", "olcu", "yetenek" };
        void Probe(Camera cam, string id)
        {
            frames++;
            Rect[] hud = UI07HudBlocks().Where(k => keep.Contains(k.Key)).Select(k => UI07View(cam, k.Value)).ToArray();
            var mine = new List<Rect>();
            GameObject root = GameObject.Find("SealBoonCanvas");
            if (root == null) return;
            foreach (TMPro.TMP_Text t in root.GetComponentsInChildren<TMPro.TMP_Text>(false))
            {
                if (string.IsNullOrEmpty(t.text) || t.transform.parent.name != "Door" || UI07Alpha(t.transform) < 0.05f) continue;
                labels++;
                Rect r = UI07View(cam, t.transform, t.textBounds.min, t.textBounds.max);
                if (hud.Any(x => EgitimYerlesim.Overlap(x, r) > 0f) || mine.Any(x => EgitimYerlesim.Overlap(x, r) > 0f)) { hits++; where.Add(id + ":" + t.text); }
                mine.Add(r);
            }
        }
        Transform pc = Player().transform;
        var spots = SealBoonRun.Doors.Keys.Where(d => d != null && d.State == RewardDoor.DoorState.Unlocked).Select(d => (Vector2)d.transform.position).ToList();
        if (spots.Count == 0) { Check("kapi:var", false); yield break; }
        for (int i = 0; i < Mathf.Min(3, spots.Count); i++)
        {
            Vector2 inward = (Vector2.zero - spots[i]).normalized;
            Move(pc, spots[i] + inward * (i == 0 ? 4.4f : 3.2f));
            yield return Seconds(1.6);
            foreach ((string id, int w, int h) in UI07Sizes) yield return UiComposite("18_kapi" + i + "_" + id, w, h, cam => Probe(cam, id));
        }
        Check("kapi:yaziHUDaBinmez", labels > 0 && hits == 0, labels + " yazi, " + frames + " kare; " + string.Join(", ", where.Take(8)));
        Move(pc, spots[0] + (Vector2.zero - spots[0]).normalized * 2.2f);
        yield return Seconds(1.2);
        yield return UI07Ratios("19_kapi_yakin");
        yield return Esc();
        yield return Seconds(0.3);
        Check("nefes:acildi", PauseOpen && Time.timeScale == 0f);
        yield return UI07Ratios("20_nefes");
        yield return Esc();
        Check("nefes:kapandi", !PauseOpen && Time.timeScale == 1f);
    }

    // ---------------------------------------------------------------- UI maliyeti

    private static readonly string[] UI07Markers =
        { "PlayerLoop", "Canvas.SendWillRenderCanvases", "UGUI.Rendering.UpdateBatches", "UGUI.Rendering.RenderOverlays", "EventSystem.Update", "GC Allocated In Frame" };

    private static Dictionary<string, object> UI07Stats(List<float> v)
    {
        v.Sort();
        float P(float p) => v.Count == 0 ? -1f : v[Mathf.Clamp(Mathf.CeilToInt(v.Count * p) - 1, 0, v.Count - 1)];
        return new Dictionary<string, object> { ["n"] = v.Count, ["p50"] = P(0.5f), ["p95"] = P(0.95f), ["ort"] = v.Count > 0 ? v.Average() : -1f };
    }

    private static IEnumerator UI07Sample(int frames, List<float> ms, Dictionary<string, List<float>> marks, List<float> gpu)
    {
        var rec = UI07Markers.ToDictionary(n => n, n => new ProfilerRecorder(n, 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.StartImmediately));
        var timing = new FrameTiming[1];
        yield return UI07Frames(30);
        for (int i = 0; i < frames; i++)
        {
            FrameTimingManager.CaptureFrameTimings();
            yield return null;
            ms.Add(Time.unscaledDeltaTime * 1000f);
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0) gpu.Add((float)timing[0].gpuFrameTime);
            foreach (KeyValuePair<string, ProfilerRecorder> r in rec)
            {
                if (!r.Value.Valid) continue;
                if (!marks.TryGetValue(r.Key, out List<float> l)) marks[r.Key] = l = new List<float>();
                l.Add(r.Key.StartsWith("GC") ? r.Value.LastValue / 1024f : r.Value.LastValue / 1e6f);
            }
        }
        foreach (ProfilerRecorder r in rec.Values) r.Dispose();
    }

    private static Dictionary<string, object> UI07Pack(List<float> ms, Dictionary<string, List<float>> marks, List<float> gpu)
    {
        var d = new Dictionary<string, object> { ["kareMs"] = UI07Stats(ms), ["gpuMs"] = UI07Stats(gpu) };
        foreach (KeyValuePair<string, List<float>> m in marks) d[m.Key + (m.Key.StartsWith("GC") ? " (KB)" : " (ms)")] = UI07Stats(m.Value);
        return d;
    }

    /// <summary>Ayni sahnede tuvaller acik / kapali, dort dilim halinde sirayla (isinma ve kayma iki kosula esit dagilir).</summary>
    private static IEnumerator UI07Perf(string where)
    {
        foreach (EnemyBase e in Living()) e.Stun(60f);
        DevCharacterOps.SetInvulnerable(true, out _);
        yield return Seconds(1.0);
        int vsync = QualitySettings.vSyncCount, cap = Application.targetFrameRate;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        var ms = new[] { new List<float>(), new List<float>() };
        var gpu = new[] { new List<float>(), new List<float>() };
        var marks = new[] { new Dictionary<string, List<float>>(), new Dictionary<string, List<float>>() };
        List<Canvas> roots = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay).ToList();
        for (int lap = 0; lap < 4; lap++)
        {
            int off = lap % 2;
            foreach (Canvas c in roots) if (c != null) c.enabled = off == 0;
            yield return UI07Sample(250, ms[off], marks[off], gpu[off]);
        }
        foreach (Canvas c in roots) if (c != null) c.enabled = true;
        QualitySettings.vSyncCount = vsync;
        Application.targetFrameRate = cap;
        report["performans:" + where] = new Dictionary<string, object>
        {
            ["kosul"] = "Unity editoru Play Mode, Game View " + Screen.width + "x" + Screen.height + ", kalite " + QualitySettings.names[QualitySettings.GetQualityLevel()]
                + ", vsync kapali, kare siniri yok, " + Living().Count + " sersem dusman",
            ["donanim"] = SystemInfo.processorType + " | " + SystemInfo.graphicsDeviceName + " | " + SystemInfo.systemMemorySize + " MB | " + SystemInfo.graphicsDeviceType,
            ["tuval"] = roots.Count, ["uiAcik"] = UI07Pack(ms[0], marks[0], gpu[0]), ["uiKapali"] = UI07Pack(ms[1], marks[1], gpu[1])
        };
        Check("performans:" + where + ":olculdu", ms[0].Count == 500 && ms[1].Count == 500, roots.Count + " tuval");
    }

    private static IEnumerator UI07PerfScreens()
    {
        int vsync = QualitySettings.vSyncCount, cap = Application.targetFrameRate;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        var all = new Dictionary<string, object>();
        foreach ((string name, Action open) in new (string, Action)[]
        {
            ("hubPenceresiz", () => { }), ("dukkan", () => UIAcceptanceKit.OpenShop(1)), ("demirci", () => UIAcceptanceKit.OpenSmith(0)),
            ("envanter", () => UIAcceptanceKit.OpenInventory(0)), ("perkAgaci", () => UIAcceptanceKit.OpenSeals(1))
        })
        {
            open();
            yield return Seconds(0.8);
            var ms = new List<float>();
            var gpu = new List<float>();
            var marks = new Dictionary<string, List<float>>();
            yield return UI07Sample(250, ms, marks, gpu);
            all[name] = UI07Pack(ms, marks, gpu);
        }
        for (int i = 0; i < 3 && (SkillTreePanel.IsOpenNow || PauseOpen); i++) yield return Esc();
        UIAcceptanceKit.CloseAll();
        QualitySettings.vSyncCount = vsync;
        Application.targetFrameRate = cap;
        report["performans:ekranlar"] = all;
        Check("performans:ekranlar:olculdu", all.Count == 5);
        yield return Seconds(0.3);
    }

    // ---------------------------------------------------------------- onizlemeyle kalan iki son, gercek rotadan

    private static IEnumerator UI07Route(TempoBladeForm form, bool kill)
    {
        string who = form + (kill ? ":oldur" : ":birak"), tag = form + (kill ? "_oldur" : "_birak");
        HeroFormState.SetForm(TempoBladeForm.None, false);
        yield return UI05StartRun();
        RunManager run = RunManager.Instance;
        if (form == TempoBladeForm.Human)
        {
            Check("rota:formSecimi", DevStory.RunBigBossFlow(out string open) && FormChoiceUI.Instance != null && FormChoiceUI.Instance.IsShowing, open);
            yield return Seconds(0.3);
            Press(FormChoiceUI.Instance, "BOYNUZU KIR");
            yield return UI07Ratios("21_form");
            Press(FormChoiceUI.Instance, "Onayla");
            yield return Seconds(0.3);
        }
        else
        {
            HeroFormState.SetForm(form, false);
            DevStory.RunBigBossFlow(out _);
        }
        RouteDefinition route = RouteFlow.CurrentRoute;
        Check("rota:basladi:" + who, HeroFormState.Current == form && run.routeStarted && route != null);
        if (route == null) yield break;
        yield return UI05Jump(route.parentBossRoom, "ebeveyn:" + who);
        EnemyBoss boss = LivingBoss();
        Check("rota:ebeveyn:" + who, boss != null && boss.Script is ParentScript);
        if (boss == null || !(boss.Script is ParentScript script)) yield break;
        yield return Seconds(1.0);
        yield return UI07Ratios("22_boss_" + form, UI07HudProbe("boss" + form));
        yield return UI05Moment(boss, script.Kisi, "23_saniye_" + form);
        yield return Until(() => run.parentRecord.firstParent != ParentWindowOutcome.None, 10);
        Check("rota:pencereGecti:" + who, run.parentRecord.firstParent == ParentWindowOutcome.Given && run.routeSecondChoice == RouteSecondChoice.None, run.parentRecord.firstParent);
        yield return Until(() => StoryPanelUI.Instance != null && StoryPanelUI.Instance.IsShowing, 15);
        StoryPanelUI ui = StoryPanelUI.Instance;
        bool shown = ui != null && ui.IsShowing && ui.Presentation.sahne == HikayeSahnesi.Karar && ui.Presentation.iblis == (form == TempoBladeForm.Demon) && ShowsTitle(ui, route.parentDefeatedTitle);
        Check("rota:ikinciKararGercek:" + who, shown);
        if (!shown) yield break;
        yield return Seconds(0.3);
        Press(ui, kill ? route.killOptionLabel : route.spareOptionLabel);
        yield return UI07Ratios("24_karar_" + tag);
        Press(ui, "Onayla");
        yield return null;
        Check("rota:kararUygulandi:" + who, run.routeSecondChoice == (kill ? RouteSecondChoice.KillOther : RouteSecondChoice.SpareOther), run.routeSecondChoice);
        if (kill)
        {
            Check("rota:oldurYansimayiErteler:" + who, !ui.IsShowing && DevStory.IndexOf(route.otherParentBossRoom) >= 0);
            yield return Seconds(0.4);
            yield return UI05Jump(route.otherParentBossRoom, "oburEbeveyn:" + who);
            Check("rota:oburEbeveyn:" + who, LivingBoss() != null && RouteFlow.IsOtherParentFight(route.otherParentBossRoom));
            yield return ClearRoom("oburEbeveyn:" + who);
        }
        yield return Until(() => ui.IsShowing && ui.Presentation.sahne == HikayeSahnesi.Yansima, 15);
        bool still = ui.IsShowing && ui.Presentation.sahne == HikayeSahnesi.Yansima && ui.Presentation.iblis == (form == TempoBladeForm.Demon) && ShowsTitle(ui, route.finalBossIntroTitle);
        Check("rota:zamanDurduGercek:" + who, still);
        if (!still) yield break;
        yield return Seconds(1.2);
        yield return UI07Ratios("25_zamandurdu_" + tag);
        Press(ui, "Devam");
        yield return Seconds(0.5);

        yield return UI05Jump(route.finalBossRoom, "sonBoss:" + who);
        ui = StoryPanelUI.EnsureInstance();
        Check("son:bossYasarkenYok:" + who, LivingBoss() != null && !ui.IsShowing);
        yield return ClearRoom("sonBoss:" + who);
        yield return Until(() => ui.IsShowing, 12);
        string title = kill ? route.endingKillTitle : route.endingSpareTitle;
        Check("son:gercekSonuc:" + who, ui.IsShowing && ui.Presentation.sahne == HikayeSahnesi.Son && ui.Presentation.oldurdu == kill && ShowsTitle(ui, title), title);
        if (!ui.IsShowing) yield break;
        yield return Seconds(1.4);
        yield return Esc();
        Check("son:escGecmez:" + who, ui.IsShowing && !PauseOpen);
        yield return UI07Ratios("26_son_" + tag);
        int runs = SaveManager.Instance.data.totalRunsPlayed;
        Button end = UiButton(ui, "Son");
        Check("son:dugme:" + who, end != null);
        if (end == null) yield break;
        end.onClick.Invoke();
        end.onClick.Invoke();
        yield return Until(() => Shows(GameObject.Find("SavasinYankilariCanvas")?.transform, "Zafer"), 12);
        Component yanki = GameObject.Find("SavasinYankilariCanvas")?.transform;
        Check("son:kosuBirKezBiter:" + who, !ui.IsShowing && SaveManager.Instance.data.totalRunsPlayed == runs + 1, runs + " -> " + SaveManager.Instance.data.totalRunsPlayed);
        yield return Seconds(0.6);
        yield return UI07Ratios("27_yankilar_" + tag);
        Press(yanki, "Hub'a Dön");
        yield return UI07Hub();
        Check("son:hubTemiz:" + who, !GamePause.IsPaused && !ModalUIManager.HasOpenModal && Time.timeScale == 1f);
    }
}
