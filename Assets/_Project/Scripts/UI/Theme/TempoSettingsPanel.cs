using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Ayarlar (UI-03, konsept 3.5-01..04). Ortak kit uzerine kurulur: Ana panel, dort sekme, solda bagimsiz kayan satir listesi,
/// sagda baglamsal aciklama/onizleme, altta sabit islem alani. Degerler TempoSettings / TempoKeybinds uzerinden aninda
/// uygulanir, kapatinca kaydedilir; ayar anahtarlari degismez (yalniz yeni: Azaltilmis hareket). Yalniz gercekten
/// desteklenen ayarlar listelenir; tus adlari gercek Input System atamalarindan okunur.
/// Acilis: Open(canvas) — ayni tuvalde ikinci panel acilmaz. Esc: tus atamasi suruyorsa atamayi, yoksa paneli kapatir.
/// </summary>
public class TempoSettingsPanel : MonoBehaviour
{
    private enum Tab { Goruntu, Ses, Oynanis, Kontroller }
    private enum Preview { Text, Keyboard, Levels, Fracture }

    private const float PanelW = 1480f, PanelH = 860f, Pad = 56f;
    private const float ListX = Pad, ListY = 226f, ListW = 900f, ListH = 522f;
    private const float CtxX = 1004f, CtxW = 420f;
    private const float RowH = 54f;

    private sealed class RowInfo
    {
        public string title;
        public Func<string> value;
        public string description;
        public Preview preview;
        public Func<float> level;
        public Key? key;            // Kontroller: secili eylemin klavye tusu
        public string mouseButton;  // Kontroller: secili eylemin fare dugmesi ("leftButton" ...)
        public TempoFrame frame;
    }

    private Action onClosed;
    private GameObject previousSelection;
    private Selectable firstControl;
    private Tab currentTab = Tab.Goruntu;
    private TempoWidgets.Tabs tabs;
    private RectTransform listContent;
    private ScrollRect scroll;
    private TextMeshProUGUI footerNote;
    private readonly List<RowInfo> rows = new List<RowInfo>();
    private RowInfo shownRow;

    // Sag baglam paneli
    private TextMeshProUGUI ctxTitle, ctxValue, ctxBody;
    private RectTransform ctxPreview;

    // Tus atama durumu
    private InputActionRebindingExtensions.RebindingOperation rebindOp;
    private int rebindEndedFrame = -1;
    private TempoKeybinds.ExtraKey? waitingExtra;
    private TMP_Text waitingLabel;
    private readonly List<TempoKeybindRules.Slot> bindSlots = new List<TempoKeybindRules.Slot>();
    private string bindWarning;

    // ---------------------------------------------------------------- acilis / kapanis

    public static TempoSettingsPanel Open(Canvas canvas, Action closed = null)
    {
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) return null;
        canvas = canvas.rootCanvas;

        var existing = canvas.GetComponentInChildren<TempoSettingsPanel>(true);
        if (existing != null)
        {
            existing.onClosed = closed;
            existing.gameObject.SetActive(true);
            existing.transform.SetAsLastSibling();
            existing.ShowTab(existing.currentTab);
            existing.FocusFirst();
            return existing;
        }

        TempoCanvasFactory.EnsureEventSystem();
        var go = new GameObject("TempoSettingsPanel", typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        var panel = go.AddComponent<TempoSettingsPanel>();
        panel.onClosed = closed;
        panel.Build();
        panel.FocusFirst();
        return panel;
    }

    public static bool Toggle(Canvas canvas)
    {
        if (canvas != null)
        {
            var existing = canvas.rootCanvas.GetComponentInChildren<TempoSettingsPanel>(false);
            if (existing != null) { existing.Close(); return false; }
        }
        Open(canvas);
        return true;
    }

    /// <summary>Galeri/yakalama: paneli verilen ebeveynde kurar (Esc/odak yok) ve sekmeyi gosterir.</summary>
    public static TempoSettingsPanel BuildPreview(Transform parent, int tab)
    {
        var go = new GameObject("TempoSettingsPreview", typeof(RectTransform));
        go.SetActive(false); // OnEnable (Esc kaydi) onizlemede calismasin
        go.transform.SetParent(parent, false);
        var panel = go.AddComponent<TempoSettingsPanel>();
        panel.enabled = false;
        panel.Build();
        go.SetActive(true);
        panel.tabs.Select(Mathf.Clamp(tab, 0, 3));
        return panel;
    }

    /// <summary>Paneli Kontroller sekmesinde gosterir.</summary>
    public void ShowControlsTab() => tabs.Select((int)Tab.Kontroller);
    /// <summary>0 Goruntu, 1 Ses, 2 Oynanis, 3 Kontroller (kabul ortami).</summary>
    public void ShowTab(int i) => tabs.Select(Mathf.Clamp(i, 0, 3));

    public void Close()
    {
        CancelRebind();
        bindWarning = null;
        TempoSettings.Save();
        gameObject.SetActive(false);
        if (EventSystem.current != null && previousSelection != null && previousSelection.activeInHierarchy)
            EventSystem.current.SetSelectedGameObject(previousSelection);
        var cb = onClosed;
        onClosed = null;
        cb?.Invoke();
    }

    private void OnEnable() => EscapeRouter.Push(this, HandleEscape);

    private void OnDisable()
    {
        EscapeRouter.Pop(this);
        CancelRebind();
    }

    private void HandleEscape()
    {
        if (waitingExtra.HasValue)
        {
            CancelRebind();
            ShowTab(currentTab);
        }
        else if (rebindOp == null && rebindEndedFrame != Time.frameCount) Close();
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || !waitingExtra.HasValue) return;
        foreach (var key in kb.allKeys)
        {
            if (key == null || key.keyCode == Key.Escape || !key.wasPressedThisFrame) continue;
            if (TempoKeybindRules.TryFindConflict(bindSlots, ExtraSlotId(waitingExtra.Value), TempoKeybinds.KeyPath(key.keyCode), out var hit))
                bindWarning = TempoKeybindRules.ConflictText(TempoKeybinds.KeyName(key.keyCode), hit);
            else
            {
                bindWarning = null;
                TempoKeybinds.SetExtra(waitingExtra.Value, key.keyCode);
            }
            waitingExtra = null;
            ShowTab(currentTab);
            return;
        }
    }

    private void FocusFirst()
    {
        if (EventSystem.current == null) return;
        previousSelection = EventSystem.current.currentSelectedGameObject;
        if (firstControl != null) EventSystem.current.SetSelectedGameObject(firstControl.gameObject);
    }

    // ---------------------------------------------------------------- kurulum

    private void Build()
    {
        var root = (RectTransform)transform;
        TempoCanvasFactory.Stretch(root);
        var dim = root.gameObject.AddComponent<Image>();
        dim.color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.74f);

        var panel = TempoFrame.Create(root, "Panel", FrameStyle.Main);
        var prt = (RectTransform)panel.transform;
        TempoCanvasFactory.Anchor(prt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PanelW, PanelH));

        var eyebrow = TempoCanvasFactory.Text(prt, "◆  SİSTEM  ◆", TempoUITheme.FontRole.Title, 16f, TempoUITheme.Gold, TextAlignmentOptions.Left, "Eyebrow");
        eyebrow.characterSpacing = 6f;
        TempoCanvasFactory.Place(eyebrow.rectTransform, Pad, 40f, 400f, 22f);
        var title = TempoCanvasFactory.Text(prt, TurkishCase.Upper("Ayarlar"), TempoUITheme.FontRole.Title, 54f, TempoUITheme.Ivory, TextAlignmentOptions.Left, "Title");
        TempoCanvasFactory.Place(title.rectTransform, Pad, 62f, 700f, 64f);

        tabs = TempoWidgets.TabGroup(prt, new[] { "Görüntü", "Ses", "Oynanış", "Kontroller" }, 326f, 50f, 18f);
        var trt = (RectTransform)prt.Find("Tabs");
        TempoCanvasFactory.Place(trt, Pad, 140f, trt.sizeDelta.x, 50f);
        tabs.OnChanged += i => { bindWarning = null; ShowTab((Tab)i); };

        Rule(prt, Pad, 206f, PanelW - Pad * 2f, true);
        VerticalRule(prt, CtxX - 24f, ListY + 6f, ListH - 12f);

        BuildList(prt);
        BuildContext(prt);

        Rule(prt, Pad, PanelH - 104f, PanelW - Pad * 2f, false);
        footerNote = TempoCanvasFactory.Text(prt, "", TempoUITheme.FontRole.Text, UITokens.TypeHelper - 1f, TempoUITheme.TextMuted, TextAlignmentOptions.Left, "FooterNote");
        footerNote.fontStyle = FontStyles.Italic;
        footerNote.textWrappingMode = TextWrappingModes.Normal;
        TempoCanvasFactory.Place(footerNote.rectTransform, Pad, PanelH - 84f, 640f, 52f);
        var reset = TempoWidgets.Button(prt, "Varsayılana döndür", ButtonKind.Secondary, ResetCurrentTab, 280f, 56f);
        TempoCanvasFactory.Place((RectTransform)reset.transform, PanelW - Pad - 280f - 24f - 280f, PanelH - 82f, 280f, 56f);
        var close = TempoWidgets.Button(prt, "Kapat", ButtonKind.Primary, Close, 280f, 56f);
        TempoCanvasFactory.Place((RectTransform)close.transform, PanelW - Pad - 280f, PanelH - 82f, 280f, 56f);
        close.GetComponent<TempoSelectableVisual>().Label.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title);

        ShowTab(Tab.Goruntu);
    }

    private void BuildList(RectTransform prt)
    {
        var viewport = TempoCanvasFactory.Rect("ListViewport", prt);
        TempoCanvasFactory.Place(viewport, ListX, ListY, ListW, ListH);
        viewport.gameObject.AddComponent<RectMask2D>();
        var hit = viewport.gameObject.AddComponent<Image>();
        hit.color = Color.clear;

        listContent = TempoCanvasFactory.Rect("Content", viewport);
        listContent.anchorMin = new Vector2(0f, 1f);
        listContent.anchorMax = new Vector2(1f, 1f);
        listContent.pivot = new Vector2(0.5f, 1f);
        listContent.offsetMin = new Vector2(0f, 0f);
        listContent.offsetMax = new Vector2(-28f, 0f);
        var v = listContent.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 8f;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        v.padding = new RectOffset(2, 2, 2, 12);
        listContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Ince altin kaydirma cubugu (konsept: sag kenarda ok uclu cizgi)
        var barRt = TempoCanvasFactory.Rect("Scrollbar", prt);
        TempoCanvasFactory.Place(barRt, ListX + ListW - 14f, ListY + 4f, 8f, ListH - 8f);
        var track = barRt.gameObject.AddComponent<Image>();
        track.sprite = TempoCanvasFactory.WhiteSprite;
        track.color = TempoUITheme.WithAlpha(TempoUITheme.SteelDark, 0.5f);
        var handleArea = TempoCanvasFactory.Stretch(TempoCanvasFactory.Rect("Area", barRt));
        var handle = TempoCanvasFactory.Image(handleArea, "Handle", TempoCanvasFactory.WhiteSprite, TempoUITheme.Gold);
        TempoCanvasFactory.Stretch(handle.rectTransform);
        var bar = barRt.gameObject.AddComponent<Scrollbar>();
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.handleRect = handle.rectTransform;
        bar.targetGraphic = handle;
        var nav = bar.navigation; nav.mode = Navigation.Mode.None; bar.navigation = nav;

        scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = listContent;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 36f;
        scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }

    private void BuildContext(RectTransform prt)
    {
        ctxTitle = TempoCanvasFactory.Text(prt, "", TempoUITheme.FontRole.Title, 24f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "CtxTitle");
        TempoCanvasFactory.Place(ctxTitle.rectTransform, CtxX, ListY, CtxW, 34f);
        var preview = TempoFrame.Create(prt, "CtxPreview", FrameStyle.Sub, FrameTone.Default, false);
        ctxPreview = (RectTransform)preview.transform;
        TempoCanvasFactory.Place(ctxPreview, CtxX, ListY + 50f, CtxW, 214f);
        ctxValue = TempoCanvasFactory.Text(prt, "", TempoUITheme.FontRole.Title, 26f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "CtxValue");
        ctxValue.fontStyle = FontStyles.Italic;
        TempoCanvasFactory.Place(ctxValue.rectTransform, CtxX, ListY + 278f, CtxW, 36f);
        ctxBody = TempoCanvasFactory.Text(prt, "", TempoUITheme.FontRole.Text, UITokens.TypeHelper, TempoUITheme.TextMuted, TextAlignmentOptions.Top, "CtxBody");
        ctxBody.textWrappingMode = TextWrappingModes.Normal;
        TempoCanvasFactory.Place(ctxBody.rectTransform, CtxX + 8f, ListY + 324f, CtxW - 16f, 190f);
    }

    private static void Rule(RectTransform parent, float x, float y, float w, bool diamond)
    {
        var line = TempoCanvasFactory.Image(parent, "Rule", TempoCanvasFactory.WhiteSprite, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.45f));
        TempoCanvasFactory.Place(line.rectTransform, x, y, w, 1.5f);
        line.raycastTarget = false;
        if (!diamond) return;
        var d = TempoCanvasFactory.Image(parent, "RuleDiamond", UIGlyphs.Get(UIGlyphs.Kind.Diamond), TempoUITheme.GoldBright);
        TempoCanvasFactory.Place(d.rectTransform, x + w * 0.5f - 7f, y - 6f, 14f, 14f);
    }

    private static void VerticalRule(RectTransform parent, float x, float y, float h)
    {
        var line = TempoCanvasFactory.Image(parent, "VRule", TempoCanvasFactory.WhiteSprite, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.3f));
        TempoCanvasFactory.Place(line.rectTransform, x, y, 1.5f, h);
        var d = TempoCanvasFactory.Image(parent, "VRuleDiamond", UIGlyphs.Get(UIGlyphs.Kind.Diamond), TempoUITheme.Gold);
        TempoCanvasFactory.Place(d.rectTransform, x - 6f, y + h * 0.5f - 6f, 13f, 13f);
    }

    // ---------------------------------------------------------------- sekmeler

    private void ShowTab(Tab tab)
    {
        currentTab = tab;
        if (tabs != null && tabs.Index != (int)tab) { tabs.Select((int)tab); return; }

        for (int i = listContent.childCount - 1; i >= 0; i--)
        {
            var c = listContent.GetChild(i).gameObject;
            c.SetActive(false);
            SafeDestroy(c);
        }
        rows.Clear();
        shownRow = null;
        firstControl = null;
        listContent.anchoredPosition = Vector2.zero;

        switch (tab)
        {
            case Tab.Goruntu: BuildDisplay(); break;
            case Tab.Ses: BuildAudio(); break;
            case Tab.Oynanis: BuildGameplay(); break;
            case Tab.Kontroller: BuildControls(); break;
        }
        footerNote.text = tab == Tab.Kontroller
            ? (string.IsNullOrEmpty(bindWarning) ? "Değiştirmek için tuşa tıkla, sonra yeni tuşa bas. Esc iptal eder; Esc ile duraklatma sabittir." : "<color=#EF4444>" + bindWarning + "</color>")
            : tab == Tab.Goruntu && Application.isEditor ? "Değişiklikler anında uygulanır. Editörde pencere modu ve çözünürlük uygulanmaz; oyun derlemesinde geçerlidir."
            : "Değişiklikler anında uygulanır.";
        if (rows.Count > 0) ShowContext(rows[0]);
    }

    private void ResetCurrentTab()
    {
        CancelRebind();
        bindWarning = null;
        switch (currentTab)
        {
            case Tab.Goruntu: TempoSettings.ResetDisplayToDefaults(); break;
            case Tab.Ses: TempoSettings.ResetAudioToDefaults(); break;
            case Tab.Oynanis:
                TempoSettings.ResetGameplayToDefaults();
                IsoStage.Enabled = true; // "Derinlik kamerası" satiri TempoSettings disinda saklanir; varsayilani acik
                break;
            case Tab.Kontroller: TempoKeybinds.ResetAll(); break;
        }
        ShowTab(currentTab);
    }

    private void BuildDisplay()
    {
        var modes = new[] { TempoSettings.WindowModeOption.TamEkran, TempoSettings.WindowModeOption.CercevesizPencere, TempoSettings.WindowModeOption.Pencere };
        CycleRow("Pencere modu", Array.IndexOf(modes, TempoSettings.WindowMode), modes.Length,
            i => TempoSettings.WindowModeLabel(modes[i]), i => TempoSettings.WindowMode = modes[i],
            "Tam ekran en düşük gecikmeyi verir. Çerçevesiz pencere masaüstüne hızlı geçişe izin verir.");

        List<Vector2Int> res = TempoSettings.ResolutionOptions();
        int resIndex = res.IndexOf(TempoSettings.Resolution);
        if (resIndex < 0) resIndex = res.Count - 1;
        CycleRow("Çözünürlük", resIndex, res.Count, i => $"{res[i].x} × {res[i].y}", i => TempoSettings.Resolution = res[i],
            "Ekranın desteklediği çözünürlükler. Arayüz her oranda 1920 × 1080 tasarım ölçeğiyle okunur.");

        ToggleRow("Dikey eşitleme (VSync)", () => TempoSettings.VSync, v => TempoSettings.VSync = v,
            "Görüntü yırtılmasını önler. Açıkken FPS sınırı ekran tazeleme hızına bağlanır.");

        int[] fps = TempoSettings.FpsOptions;
        CycleRow("FPS sınırı", Mathf.Max(0, Array.IndexOf(fps, TempoSettings.FpsLimit)), fps.Length,
            i => fps[i] <= 0 ? "Sınırsız" : fps[i].ToString(), i => TempoSettings.FpsLimit = fps[i],
            "VSync kapalıyken geçerlidir. Düşük sınır ısıyı ve fan sesini azaltır.");

        string[] q = QualitySettings.names;
        if (q.Length > 0)
            CycleRow("Grafik kalitesi", TempoSettings.QualityLevel, q.Length, i => q[i], i => TempoSettings.QualityLevel = i,
                "Gölge, çözünürlük ölçeği ve görsel ayrıntı birlikte değişir. Oynanış ve zamanlama etkilenmez.");
    }

    private void BuildAudio()
    {
        Header("Ses düzeyleri");
        SliderRow("Ana ses", () => TempoSettings.MasterVolume, v => TempoSettings.MasterVolume = v, "Bütün sesleri birlikte ölçekler.", Preview.Levels);
        SliderRow("Efekt sesleri", () => TempoSettings.SfxVolume, v => TempoSettings.SfxVolume = v, "Vuruş, savunma ve arayüz efektleri.", Preview.Levels);
        SliderRow("Müzik", () => TempoSettings.MusicVolume, v => TempoSettings.MusicVolume = v, "Savaş ve Hub müziği.", Preview.Levels);
        SliderRow("Kendi savaş seslerin", () => TempoSettings.GroupVolume(AudioGroup.Player), v => TempoSettings.SetGroupVolume(AudioGroup.Player, v),
            "Kılıç, adım ve savunma seslerin. Düşman uyarılarını bastırmamak için ayrı ölçeklenir.", Preview.Levels);
        SliderRow("Düşman sesleri", () => TempoSettings.GroupVolume(AudioGroup.Enemy), v => TempoSettings.SetGroupVolume(AudioGroup.Enemy, v),
            "Düşman saldırı ve uyarı sesleri. Telgraf sesleri bu gruptadır.", Preview.Levels);
        SliderRow("Ortam ve mermi sesleri", () => TempoSettings.GroupVolume(AudioGroup.World), v => TempoSettings.SetGroupVolume(AudioGroup.World, v),
            "Arena, mermi ve çevre sesleri.", Preview.Levels);
        Header("Davranış");
        ToggleRow("Arka planda sessiz", () => TempoSettings.MuteInBackground, v => TempoSettings.MuteInBackground = v,
            "Pencere odağını kaybedince ses kısılır.");
    }

    private void BuildGameplay()
    {
        Header("Efekt yoğunluğu");
        SliderRow("Ekran sarsıntısı", () => TempoSettings.ScreenShake, v => TempoSettings.ScreenShake = v, "Ağır vuruş ve patlamalardaki kamera sarsıntısı.");
        SliderRow("Ekran parlaması", () => TempoSettings.ScreenFlash, v => TempoSettings.ScreenFlash = v, "Kusursuz savunma ve kritik anlardaki tam ekran parlama.");
        SliderRow("Astral Efekt Yoğunluğu", () => TempoSettings.NeonEffects, v => TempoSettings.NeonEffects = v,
            "Arayüzdeki astral kırılma, displacement ve enerji akışı. 0'da kırılma kıpırdamaz; savaş ekranında tavan seviye II'dir.", Preview.Fracture);
        SliderRow("Vuruş duraklaması", () => TempoSettings.HitStopStrength, v => TempoSettings.HitStopStrength = v, "Vuruş anındaki kısa donmanın gücü. Zamanlama pencerelerini değiştirmez.");
        SliderRow("Sinematik yoğunluk", () => TempoSettings.CinematicIntensity, v => TempoSettings.CinematicIntensity = v, "Yavaş çekim ve kamera yakınlaşmalarının gücü.");
        ToggleRow("Azaltılmış hareket", () => TempoSettings.ReducedMotion, v => TempoSettings.ReducedMotion = v,
            "Arayüz geçişleri anlık olur; kırılma kıpırdamaz, Tempo HUD'unda hale ve enerji akışı durur. Gösterilen bilgi değişmez.");
        Header("Savaş bilgisi");
        ToggleRow("Hasar sayıları", () => TempoSettings.DamageNumbers, v => TempoSettings.DamageNumbers = v, "Vuruşlarda hasar sayısını gösterir.");
        ToggleRow("Saldırı menzillerini göster", () => TempoSettings.ShowAttackRanges, v => TempoSettings.ShowAttackRanges = v, "Kılıç yayının erişimini zeminde çizer.");
        ToggleRow("Önsezi hayaletlerini göster", () => TempoSettings.Onsezi, v => TempoSettings.Onsezi = v, "Düşman saldırısının gideceği yeri önceden gösterir.");
        ToggleRow("Nişan yardımı", () => TempoSettings.AimAssist, v => TempoSettings.AimAssist = v, "Saldırı başında en yakın hedefe hafifçe döner.");
        ToggleRow("Derinlik kamerası (perspektif)", () => IsoStage.Enabled, v => IsoStage.Enabled = v, "Perspektif derinlik görüntüsü. Kapalıyken eski ortografik düzen kullanılır.");
        CalloutMode[] calloutModes = { CalloutMode.Full, CalloutMode.Learn, CalloutMode.Off };
        CycleRow("Savaş yazıları", Array.IndexOf(calloutModes, TempoSettings.CalloutMode), calloutModes.Length,
            i => TempoSettings.CalloutModeLabel(calloutModes[i]), i => TempoSettings.CalloutMode = calloutModes[i],
            "Savaş duyurularının ne sıklıkla görüneceği. Öğrenme kipinde öğrendiğin yazılar susar.");
        ActionRow("Öğrenilen yazılar", "Sıfırla", () =>
        {
            CombatCallout.ResetLearned();
            if (SaveManager.Instance != null) SaveManager.Instance.Save();
        }, "Öğrendiğin savaş yazılarını yeniden gösterir.");
        Header("Donan saniye");
        ToggleRow("Donan saniye (yeni tehditte dur)", () => TempoSettings.DonanSaniye, v => TempoSettings.DonanSaniye = v,
            "Yeni bir tehditle ilk karşılaşmada zaman durur ve tehdit tanıtılır.");
        CycleRow("Donan saniye ilerlemesi", TempoSettings.DonanSaniyeOtomatik ? 1 : 0, 2, i => i == 1 ? "Otomatik" : "Elle",
            i => TempoSettings.DonanSaniyeOtomatik = i == 1, "Elle: tuşa basınca devam eder. Otomatik: okuma süresi dolunca kapanır.");
        ActionRow("Gösterilen donan saniyeler", "Yeniden göster", () =>
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.data : null;
            DonanSaniyeRules.ResetShown(TempoPediaBook.State, d != null ? d.totalRunsPlayed : 0);
            if (SaveManager.Instance != null) SaveManager.Instance.Save();
        }, "Gördüğün donan saniyeleri yeniden gösterilecek duruma getirir.");
        Header("Pencere");
        ToggleRow("İmleci pencerede tut", () => TempoSettings.ConfineCursor, v => TempoSettings.ConfineCursor = v, "İmleç oyun penceresinin dışına çıkmaz.");
        ToggleRow("Odak kaybında duraklat", () => TempoSettings.PauseOnFocusLoss, v => TempoSettings.PauseOnFocusLoss = v, "Başka pencereye geçince oyun durur.");
    }

    private void BuildControls()
    {
        bindSlots.Clear();
        InputActionAsset asset = TempoKeybinds.Actions;
        if (asset == null)
        {
            Header("Eylem dosyası bulunamadı");
        }
        else
        {
            Header("Savaş");
            RebindRow(asset, "Saldırı", "Attack", null, "Kılıcınla vur. Kombo adımları zamanlamayla ilerler.");
            RebindRow(asset, "Parry", "Parry", null, "Gelen darbeyi doğru anda karşıla. Kusursuz savunma Tempo verir.");
            RebindRow(asset, "Dash", "Dodge", null, "Kısa atılma. Saldırının içinden geçmek için kullanılır.");
            RebindRow(asset, "İnfaz", "Finisher", null, "Dengesi kırılan düşmanı bitirir.");
            Header("Hareket");
            RebindRow(asset, "Yukarı", "Move", "up", "Yukarı yürü.");
            RebindRow(asset, "Aşağı", "Move", "down", "Aşağı yürü.");
            RebindRow(asset, "Sol", "Move", "left", "Sola yürü.");
            RebindRow(asset, "Sağ", "Move", "right", "Sağa yürü.");
        }
        Header("Ek tuşlar");
        foreach (TempoKeybinds.ExtraKey k in Enum.GetValues(typeof(TempoKeybinds.ExtraKey)))
            ExtraKeyRow(k);
        bindSlots.AddRange(TempoKeybindRules.Reserved);
    }

    private static string ActionSlotId(string actionName, string compositePart) => "action:" + actionName + "/" + compositePart;
    private static string ExtraSlotId(TempoKeybinds.ExtraKey k) => "extra:" + k;

    // ---------------------------------------------------------------- tus atama

    private void RebindRow(InputActionAsset asset, string label, string actionName, string compositePart, string description)
    {
        InputAction action = asset.FindAction(actionName);
        if (action == null) return;

        int index = -1;
        for (int i = 0; i < action.bindings.Count; i++)
        {
            InputBinding b = action.bindings[i];
            if (b.isComposite) continue;
            if (compositePart == null ? !b.isPartOfComposite : b.isPartOfComposite && string.Equals(b.name, compositePart, StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                break;
            }
        }
        if (index < 0) return;

        string slotId = ActionSlotId(actionName, compositePart);
        string path = action.bindings[index].effectivePath;
        bindSlots.Add(new TempoKeybindRules.Slot(slotId, label, path));
        var info = NewInfo(label, () => action.GetBindingDisplayString(index), description, Preview.Keyboard);
        SettingsControlRules.ParseBinding(path, out string keyboardControl, out info.mouseButton);
        info.key = KeyFromControl(keyboardControl);
        var row = Row(info);
        Button button = null;
        button = Control(row, action.GetBindingDisplayString(index), ButtonKind.Secondary, () =>
            StartRebind(action, index, slotId, button.GetComponent<TempoSelectableVisual>().Label), 260f);
        Place(button.transform, ListW - 28f - 260f - 16f, 7f, 260f, 40f);
        Hook(button, info);
    }

    private void StartRebind(InputAction action, int index, string slotId, TMP_Text label)
    {
        CancelRebind();
        bindWarning = null;
        label.text = "Tuşa basın…";
        bool wasEnabled = action.enabled;
        action.Disable();
        rebindOp = action.PerformInteractiveRebinding(index)
            .WithControlsExcluding("<Mouse>/position")
            .WithControlsExcluding("<Mouse>/delta")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnMatchWaitForAnother(0.1f)
            .OnApplyBinding((op, path) =>
            {
                if (TempoKeybindRules.TryFindConflict(bindSlots, slotId, path, out var hit))
                    bindWarning = TempoKeybindRules.ConflictText(InputControlPath.ToHumanReadableString(path,
                        InputControlPath.HumanReadableStringOptions.OmitDevice), hit);
                else
                    action.ApplyBindingOverride(index, path);
            })
            .OnComplete(op => FinishRebind(action, wasEnabled, true))
            .OnCancel(op => FinishRebind(action, wasEnabled, false))
            .Start();
    }

    private void FinishRebind(InputAction action, bool reEnable, bool save)
    {
        rebindOp?.Dispose();
        rebindOp = null;
        rebindEndedFrame = Time.frameCount;
        if (reEnable) action.Enable();
        if (save && TempoKeybinds.Actions != null) TempoKeybinds.SaveOverrides(TempoKeybinds.Actions);
        if (this != null && isActiveAndEnabled) ShowTab(currentTab);
    }

    private void ExtraKeyRow(TempoKeybinds.ExtraKey k)
    {
        Key current = TempoKeybinds.GetExtra(k);
        bindSlots.Add(new TempoKeybindRules.Slot(ExtraSlotId(k), TempoKeybinds.ExtraLabel(k), TempoKeybinds.KeyPath(current)));
        var info = NewInfo(TempoKeybinds.ExtraLabel(k), () => TempoKeybinds.KeyName(TempoKeybinds.GetExtra(k)),
            "Ek eylem tuşu. Esc ve Tab sabittir; başka eylemde kullanılan tuş atanmaz.", Preview.Keyboard);
        info.key = current;
        var row = Row(info);
        Button button = null;
        button = Control(row, TempoKeybinds.KeyName(current), ButtonKind.Secondary, () =>
        {
            CancelRebind();
            bindWarning = null;
            waitingExtra = k;
            waitingLabel = button.GetComponent<TempoSelectableVisual>().Label;
            waitingLabel.text = "Tuşa basın…";
        }, 260f);
        Place(button.transform, ListW - 28f - 260f - 16f, 7f, 260f, 40f);
        Hook(button, info);
    }

    private void CancelRebind()
    {
        waitingExtra = null;
        waitingLabel = null;
        if (rebindOp != null)
        {
            var op = rebindOp;
            rebindOp = null;
            op.Cancel();
            op.Dispose();
        }
    }

    private static Key? KeyFromControl(string control)
    {
        if (string.IsNullOrEmpty(control)) return null;
        if (control.Length == 1 && control[0] >= '0' && control[0] <= '9') return Key.Digit0 + (control[0] - '0');
        return Enum.TryParse(control, true, out Key k) ? k : (Key?)null;
    }

    // ---------------------------------------------------------------- satirlar

    private RowInfo NewInfo(string title, Func<string> value, string description, Preview preview)
    {
        var info = new RowInfo { title = title, value = value, description = description, preview = preview };
        rows.Add(info);
        return info;
    }

    private void Header(string text)
    {
        var rt = TempoCanvasFactory.Rect("Header " + text, listContent);
        rt.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
        var t = TempoCanvasFactory.Text(rt, TurkishCase.Upper(text), TempoUITheme.FontRole.Title, 18f, TempoUITheme.Gold, TextAlignmentOptions.Left, "Label");
        t.characterSpacing = 5f;
        TempoCanvasFactory.Place(t.rectTransform, 4f, 10f, 360f, 26f);
        float tw = Mathf.Min(360f, t.GetPreferredValues().x);
        var d = TempoCanvasFactory.Image(rt, "Diamond", UIGlyphs.Get(UIGlyphs.Kind.Diamond), TempoUITheme.Gold);
        TempoCanvasFactory.Place(d.rectTransform, tw + 16f, 18f, 10f, 10f);
        var line = TempoCanvasFactory.Image(rt, "Line", TempoCanvasFactory.WhiteSprite, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.35f));
        TempoCanvasFactory.Place(line.rectTransform, tw + 34f, 22.5f, ListW - 28f - tw - 40f, 1.5f);
    }

    private RectTransform Row(RowInfo info)
    {
        var frame = TempoFrame.Create(listContent, "Row " + info.title, FrameStyle.Button, FrameTone.Default, false);
        var rt = (RectTransform)frame.transform;
        rt.gameObject.AddComponent<LayoutElement>().preferredHeight = RowH;
        var hit = rt.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        var hover = rt.gameObject.AddComponent<RowHover>();
        hover.onEnter = () => ShowContext(info);
        info.frame = frame;

        var label = TempoCanvasFactory.Text(rt, info.title, TempoUITheme.FontRole.Text, UITokens.TypeBody - 1f, TempoUITheme.Ivory, TextAlignmentOptions.Left, "Label");
        TempoCanvasFactory.Place(label.rectTransform, 22f, 12f, 420f, 30f);
        return rt;
    }

    private Button Control(RectTransform row, string text, ButtonKind kind, Action onClick, float width)
    {
        var b = TempoWidgets.Button(row, text, kind, onClick, width, 40f);
        b.GetComponent<TempoSelectableVisual>().Label.fontSize = UITokens.TypeHelper + 1f;
        if (firstControl == null) firstControl = b;
        return b;
    }

    private void Hook(Selectable s, RowInfo info)
    {
        var f = s.gameObject.AddComponent<RowHover>();
        f.onEnter = () => ShowContext(info);
        f.onSelect = () => { ShowContext(info); KeepVisible((RectTransform)info.frame.transform); };
    }

    private static void Place(Transform t, float x, float y, float w, float h) => TempoCanvasFactory.Place((RectTransform)t, x, y, w, h);

    private void CycleRow(string label, int startIndex, int count, Func<int, string> display, Action<int> apply, string description)
    {
        if (count <= 0) return;
        int index = Mathf.Clamp(startIndex, 0, count - 1);
        var info = NewInfo(label, () => display(index), description, Preview.Text);
        var row = Row(info);
        float right = ListW - 28f - 16f;
        TextMeshProUGUI value = null;
        void Step(int d)
        {
            index = (index + d + count) % count;
            value.text = display(index);
            apply(index);
            ShowContext(info);
        }
        var prev = Control(row, "◀", ButtonKind.Icon, () => Step(-1), 46f);
        Place(prev.transform, right - 46f - 260f - 46f, 7f, 46f, 40f);
        value = TempoCanvasFactory.Text(row, display(index), TempoUITheme.FontRole.Text, UITokens.TypeBody - 1f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "Value");
        Place(value.transform, right - 46f - 260f, 12f, 260f, 30f);
        var next = Control(row, "▶", ButtonKind.Icon, () => Step(1), 46f);
        Place(next.transform, right - 46f, 7f, 46f, 40f);
        Hook(prev, info);
        Hook(next, info);
    }

    private void ToggleRow(string label, Func<bool> get, Action<bool> set, string description)
    {
        var info = NewInfo(label, () => get() ? "Açık" : "Kapalı", description, Preview.Text);
        var row = Row(info);
        float right = ListW - 28f - 16f;
        TempoSelectableVisual on = null, off = null;
        void Refresh()
        {
            bool v = get();
            on.Selected = v;
            off.Selected = !v;
        }
        var onB = Control(row, "Açık", ButtonKind.Secondary, () => { set(true); Refresh(); ShowContext(info); }, 128f);
        Place(onB.transform, right - 256f, 7f, 128f, 40f);
        var offB = Control(row, "Kapalı", ButtonKind.Secondary, () => { set(false); Refresh(); ShowContext(info); }, 128f);
        Place(offB.transform, right - 128f, 7f, 128f, 40f);
        on = onB.GetComponent<TempoSelectableVisual>();
        off = offB.GetComponent<TempoSelectableVisual>();
        Refresh();
        Hook(onB, info);
        Hook(offB, info);
    }

    private void ActionRow(string label, string buttonLabel, Action onClick, string description)
    {
        var info = NewInfo(label, () => "", description, Preview.Text);
        var row = Row(info);
        Button button = null;
        button = Control(row, buttonLabel, ButtonKind.Secondary, () =>
        {
            onClick();
            button.GetComponent<TempoSelectableVisual>().Label.text = "Sıfırlandı";
        }, 256f);
        Place(button.transform, ListW - 28f - 16f - 256f, 7f, 256f, 40f);
        Hook(button, info);
    }

    private void SliderRow(string label, Func<float> get, Action<float> set, string description, Preview preview = Preview.Text)
    {
        var info = NewInfo(label, () => Percent(get()), description, preview);
        info.level = get;
        var row = Row(info);
        float right = ListW - 28f - 16f;

        var sliderRt = TempoCanvasFactory.Rect("Slider", row);
        Place(sliderRt, right - 70f - 300f, 13f, 300f, 28f);
        var track = TempoCanvasFactory.Image(sliderRt, "Track", TempoCanvasFactory.WhiteSprite, TempoUITheme.WithAlpha(TempoUITheme.SteelDark, 0.9f));
        TempoCanvasFactory.Anchor(track.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 4f));
        track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        track.rectTransform.sizeDelta = new Vector2(0f, 4f);
        var fillArea = TempoCanvasFactory.Rect("FillArea", sliderRt);
        fillArea.anchorMin = new Vector2(0f, 0.5f);
        fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.sizeDelta = new Vector2(0f, 4f);
        var fill = TempoCanvasFactory.Image(fillArea, "Fill", TempoCanvasFactory.WhiteSprite, TempoUITheme.Gold);
        TempoCanvasFactory.Stretch(fill.rectTransform);
        var handleArea = TempoCanvasFactory.Stretch(TempoCanvasFactory.Rect("HandleArea", sliderRt));
        var handle = TempoCanvasFactory.Image(handleArea, "Handle", UIGlyphs.Get(UIGlyphs.Kind.Diamond), TempoUITheme.GoldBright);
        handle.rectTransform.sizeDelta = new Vector2(18f, 18f);

        var slider = sliderRt.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.transition = Selectable.Transition.ColorTint;
        var colors = slider.colors;
        colors.normalColor = TempoUITheme.Gold;
        colors.highlightedColor = TempoUITheme.GoldBright;
        colors.selectedColor = TempoUITheme.GoldBright;
        colors.pressedColor = TempoUITheme.Ivory;
        slider.colors = colors;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(get());

        var value = TempoCanvasFactory.Text(row, Percent(get()), TempoUITheme.FontRole.Text, UITokens.TypeBody - 2f, TempoUITheme.GoldBright, TextAlignmentOptions.Right, "Value");
        Place(value.transform, right - 62f, 12f, 62f, 30f);
        slider.onValueChanged.AddListener(v => { set(v); value.text = Percent(v); ShowContext(info); });
        if (firstControl == null) firstControl = slider;
        Hook(slider, info);
    }

    private static string Percent(float v) => $"%{Mathf.RoundToInt(v * 100f)}";

    private static void SafeDestroy(GameObject g)
    {
        if (Application.isPlaying) Destroy(g); else DestroyImmediate(g);
    }

    // ---------------------------------------------------------------- baglam paneli

    private void ShowContext(RowInfo info)
    {
        if (info == null) return;
        if (shownRow != null && shownRow != info && shownRow.frame != null) shownRow.frame.SetStateLayers(0, 0, 0, 0);
        shownRow = info;
        if (info.frame != null)
            info.frame.SetStateLayers(0f, 0f, 0f, 0f, TempoUITheme.Gold, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.4f));

        ctxTitle.text = "◆ — " + TurkishCase.Upper(info.title) + " — ◆";
        string v = info.value != null ? info.value() : string.Empty;
        ctxValue.text = v;
        ctxBody.text = info.description ?? string.Empty;

        for (int i = ctxPreview.childCount - 1; i >= 0; i--)
        {
            var c = ctxPreview.GetChild(i);
            if (c.name.StartsWith("Pv", StringComparison.Ordinal)) { c.gameObject.SetActive(false); SafeDestroy(c.gameObject); }
        }
        switch (info.preview)
        {
            case Preview.Keyboard: DrawKeyboard(info); break;
            case Preview.Levels: DrawLevels(info); break;
            case Preview.Fracture: DrawFracture(info); break;
            default: DrawValueEmblem(v); break;
        }
    }

    private void DrawValueEmblem(string v)
    {
        var ring = TempoCanvasFactory.Image(ctxPreview, "PvRing", UIGlyphs.Get(UIGlyphs.Kind.Ring), TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.5f));
        TempoCanvasFactory.Anchor(ring.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(150f, 150f));
        var t = TempoCanvasFactory.Text(ctxPreview, v, TempoUITheme.FontRole.Title, 30f, TempoUITheme.GoldBright, TextAlignmentOptions.Center, "PvValue");
        TempoCanvasFactory.Anchor(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(CtxW - 40f, 44f));
    }

    private void DrawLevels(RowInfo info)
    {
        // Ses kanallari: gercek degerler (ana ses diger kanallari olcekler).
        var bars = new (string, float)[]
        {
            ("Ana", TempoSettings.MasterVolume), ("Efekt", TempoSettings.SfxVolume), ("Müzik", TempoSettings.MusicVolume),
            ("Sen", TempoSettings.GroupVolume(AudioGroup.Player)), ("Düşman", TempoSettings.GroupVolume(AudioGroup.Enemy)), ("Ortam", TempoSettings.GroupVolume(AudioGroup.World))
        };
        float x0 = 36f, step = (CtxW - 72f) / bars.Length;
        for (int i = 0; i < bars.Length; i++)
        {
            bool sel = bars[i].Item1 == "Ana" && info.title == "Ana ses" || info.title.StartsWith(bars[i].Item1, StringComparison.Ordinal)
                || info.title.StartsWith("Kendi", StringComparison.Ordinal) && bars[i].Item1 == "Sen" || info.title.StartsWith("Ortam", StringComparison.Ordinal) && bars[i].Item1 == "Ortam";
            float h = 130f * Mathf.Clamp01(bars[i].Item2);
            var back = TempoCanvasFactory.Image(ctxPreview, "PvBack" + i, TempoCanvasFactory.WhiteSprite, TempoUITheme.WithAlpha(TempoUITheme.SteelDark, 0.4f));
            TempoCanvasFactory.Place(back.rectTransform, x0 + i * step + step * 0.3f, 30f, step * 0.4f, 130f);
            var bar = TempoCanvasFactory.Image(ctxPreview, "PvBar" + i, TempoCanvasFactory.WhiteSprite, sel ? TempoUITheme.GoldBright : TempoUITheme.VioletSoft);
            TempoCanvasFactory.Place(bar.rectTransform, x0 + i * step + step * 0.3f, 30f + 130f - h, step * 0.4f, h);
            var l = TempoCanvasFactory.Text(ctxPreview, bars[i].Item1, TempoUITheme.FontRole.Text, 13f, sel ? TempoUITheme.GoldBright : TempoUITheme.TextDim, TextAlignmentOptions.Center, "PvLabel" + i);
            TempoCanvasFactory.Place(l.rectTransform, x0 + i * step, 168f, step, 20f);
        }
    }

    private void DrawFracture(RowInfo info)
    {
        var f = TempoFrame.Create(ctxPreview, "PvFrame", FrameStyle.Main, FrameTone.Default, true);
        TempoCanvasFactory.Anchor((RectTransform)f.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CtxW - 120f, 140f));
        float v = info.level != null ? info.level() : 1f;
        float s = FractureBudget.Strength(FractureLevel.Event, v, false, TempoSettings.ReducedMotion);
        f.SetFracture(s, s * 0.5f, s * 0.4f);
    }

    // Klavye semasi: atanmis girdiler mor, secili eylemin tusu altin (konsept 3.5-04). Tuslar gercek atamalardan okunur.
    private static readonly (string label, Key key, float w)[][] KeyRows =
    {
        new[] { ("Esc", Key.Escape, 1f), ("1", Key.Digit1, 1f), ("2", Key.Digit2, 1f), ("3", Key.Digit3, 1f), ("4", Key.Digit4, 1f), ("5", Key.Digit5, 1f),
            ("6", Key.Digit6, 1f), ("7", Key.Digit7, 1f), ("8", Key.Digit8, 1f), ("9", Key.Digit9, 1f), ("0", Key.Digit0, 1f), ("←", Key.Backspace, 1.6f) },
        new[] { ("Tab", Key.Tab, 1.4f), ("Q", Key.Q, 1f), ("W", Key.W, 1f), ("E", Key.E, 1f), ("R", Key.R, 1f), ("T", Key.T, 1f), ("Y", Key.Y, 1f),
            ("U", Key.U, 1f), ("I", Key.I, 1f), ("O", Key.O, 1f), ("P", Key.P, 1f), ("[", Key.LeftBracket, 1f) },
        new[] { ("Caps", Key.CapsLock, 1.7f), ("A", Key.A, 1f), ("S", Key.S, 1f), ("D", Key.D, 1f), ("F", Key.F, 1f), ("G", Key.G, 1f), ("H", Key.H, 1f),
            ("J", Key.J, 1f), ("K", Key.K, 1f), ("L", Key.L, 1f), ("Enter", Key.Enter, 1.7f) },
        new[] { ("Shift", Key.LeftShift, 2.2f), ("Z", Key.Z, 1f), ("X", Key.X, 1f), ("C", Key.C, 1f), ("V", Key.V, 1f), ("B", Key.B, 1f), ("N", Key.N, 1f),
            ("M", Key.M, 1f), (",", Key.Comma, 1f), (".", Key.Period, 1f), ("Shift", Key.RightShift, 1.6f) },
        new[] { ("Ctrl", Key.LeftCtrl, 1.5f), ("Alt", Key.LeftAlt, 1.3f), ("Space", Key.Space, 6f), ("Alt", Key.RightAlt, 1.3f), ("Ctrl", Key.RightCtrl, 1.5f) },
    };

    private void DrawKeyboard(RowInfo info)
    {
        var assigned = new HashSet<Key>();
        var mouse = new HashSet<string>();
        foreach (var slot in bindSlots)
        {
            SettingsControlRules.ParseBinding(slot.input, out string kc, out string mb);
            Key? k = KeyFromControl(kc);
            if (k.HasValue) assigned.Add(k.Value);
            if (!string.IsNullOrEmpty(mb)) mouse.Add(mb);
        }

        const float unit = 22f, gap = 3f; // 13.6 tus + fare 410 birimlik onizlemeye sigar
        float boardW = 13.6f * (unit + gap);
        float x0 = 12f, y0 = 18f;
        for (int r = 0; r < KeyRows.Length; r++)
        {
            float x = x0;
            foreach (var k in KeyRows[r])
            {
                float w = k.w * unit + (k.w - 1f) * gap;
                bool sel = info.key.HasValue && info.key.Value == k.key;
                bool on = assigned.Contains(k.key);
                Color border = sel ? TempoUITheme.GoldBright : on ? TempoUITheme.VioletSoft : TempoUITheme.SteelDark;
                Color fillC = sel ? TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.35f) : on ? TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.45f) : TempoUITheme.WithAlpha(TempoUITheme.Black, 0.6f);
                var keyBg = TempoCanvasFactory.Image(ctxPreview, "PvKey", TempoUITheme.RoundedBox, fillC);
                keyBg.type = Image.Type.Sliced;
                TempoCanvasFactory.Place(keyBg.rectTransform, x, y0 + r * (unit + gap), w, unit);
                var edge = TempoCanvasFactory.Image(keyBg.rectTransform, "Edge", TempoUITheme.RoundedFrame, border);
                edge.type = Image.Type.Sliced;
                TempoCanvasFactory.Stretch(edge.rectTransform);
                var t = TempoCanvasFactory.Text(keyBg.rectTransform, k.label, TempoUITheme.FontRole.Text, k.label.Length > 2 ? 8f : 11f,
                    sel ? TempoUITheme.GoldBright : TempoUITheme.Ivory, TextAlignmentOptions.Center, "L");
                TempoCanvasFactory.Stretch(t.rectTransform);
                x += w + gap;
            }
        }

        // Fare: sol / sag dugme, gercek atamalarla
        float mx = x0 + boardW + 10f, my = y0 + 4f;
        var body = TempoCanvasFactory.Image(ctxPreview, "PvMouse", TempoUITheme.RoundedBox, TempoUITheme.WithAlpha(TempoUITheme.Black, 0.7f));
        body.type = Image.Type.Sliced;
        TempoCanvasFactory.Place(body.rectTransform, mx, my, 34f, 64f);
        string[] buttons = { "leftButton", "rightButton" };
        for (int i = 0; i < 2; i++)
        {
            bool sel = info.mouseButton == buttons[i];
            bool on = mouse.Contains(buttons[i]);
            var b = TempoCanvasFactory.Image(ctxPreview, "PvMouseBtn", TempoUITheme.RoundedBox,
                sel ? TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.7f) : on ? TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.75f) : TempoUITheme.SteelDark);
            b.type = Image.Type.Sliced;
            TempoCanvasFactory.Place(b.rectTransform, mx + 2f + i * 16f, my + 2f, 14f, 24f);
        }

        var legendA = TempoCanvasFactory.Image(ctxPreview, "PvLegendA", TempoUITheme.RoundedFrame, TempoUITheme.VioletSoft);
        legendA.type = Image.Type.Sliced;
        TempoCanvasFactory.Place(legendA.rectTransform, 40f, 184f, 16f, 16f);
        var la = TempoCanvasFactory.Text(ctxPreview, "Atanmış girdi", TempoUITheme.FontRole.Text, 14f, TempoUITheme.TextMuted, TextAlignmentOptions.Left, "PvLegendAText");
        TempoCanvasFactory.Place(la.rectTransform, 62f, 182f, 150f, 20f);
        var legendB = TempoCanvasFactory.Image(ctxPreview, "PvLegendB", TempoUITheme.RoundedFrame, TempoUITheme.GoldBright);
        legendB.type = Image.Type.Sliced;
        TempoCanvasFactory.Place(legendB.rectTransform, 230f, 184f, 16f, 16f);
        var lb = TempoCanvasFactory.Text(ctxPreview, "Seçili eylem", TempoUITheme.FontRole.Text, 14f, TempoUITheme.TextMuted, TextAlignmentOptions.Left, "PvLegendBText");
        TempoCanvasFactory.Place(lb.rectTransform, 252f, 182f, 150f, 20f);
    }

    /// <summary>Odaklanan satiri gorunur alanda tutar (klavye/gamepad ile gezinme).</summary>
    private void KeepVisible(RectTransform row)
    {
        if (scroll == null || row == null) return;
        Canvas.ForceUpdateCanvases();
        var viewport = scroll.viewport;
        float contentH = listContent.rect.height, viewH = viewport.rect.height;
        if (contentH <= viewH) return;
        float top = -row.anchoredPosition.y - row.rect.height * row.pivot.y;
        float bottom = top + row.rect.height;
        float y = listContent.anchoredPosition.y;
        if (top < y) y = top - 8f;
        else if (bottom > y + viewH) y = bottom - viewH + 8f;
        listContent.anchoredPosition = new Vector2(listContent.anchoredPosition.x, Mathf.Clamp(y, 0f, contentH - viewH));
    }

    /// <summary>Satir uzerine gelme ve odak: sag baglam panelini gunceller.</summary>
    private sealed class RowHover : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        public Action onEnter, onSelect;
        public void OnPointerEnter(PointerEventData e) => onEnter?.Invoke();
        public void OnSelect(BaseEventData e) => (onSelect ?? onEnter)?.Invoke();
    }
}
