using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Temaya uygun Ayarlar paneli (calisma aninda kurulur). Docs/design/ayarlar.md
/// Sekmeler: Goruntu, Ses, Oynanis, Kontroller. Degerler TempoSettings / TempoKeybinds uzerinden aninda uygulanir,
/// kapatinca kaydedilir. Open(canvas) ile acilir; ayni tuvalde ikinci panel acilmaz. Esc / Kapat ile kapanir.
/// </summary>
public class TempoSettingsPanel : MonoBehaviour
{
    private enum Tab { Goruntu, Ses, Oynanis, Kontroller }

    private Action onClosed;
    private GameObject previousSelection;
    private Selectable firstControl;
    private RectTransform content;
    private readonly Dictionary<Tab, Button> tabButtons = new Dictionary<Tab, Button>();
    private Tab currentTab = Tab.Goruntu;

    // Tus atama durumu
    private InputActionRebindingExtensions.RebindingOperation rebindOp;
    private int rebindEndedFrame = -1;
    private TempoKeybinds.ExtraKey? waitingExtra;
    private TMP_Text waitingLabel;
    // Cakisma denetimi: Kontroller sekmesi kurulurken satirlardan toplanir (TempoKeybindRules); reddedilen atamanin uyarisi.
    private readonly List<TempoKeybindRules.Slot> bindSlots = new List<TempoKeybindRules.Slot>();
    private string bindWarning;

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

    /// <summary>Paneli Kontroller sekmesinde gosterir.</summary>
    public void ShowControlsTab() => ShowTab(Tab.Kontroller);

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

    // Tus atama surerken (ya da Input System atamayi bu karede iptal ettiyse) Esc yalniz atamayi iptal eder.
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
        if (kb == null) return;

        if (waitingExtra.HasValue)
        {
            foreach (var key in kb.allKeys)
            {
                if (key == null || key.keyCode == Key.Escape || !key.wasPressedThisFrame) continue;
                // Baska bir eylemin ya da sabit tusun (TAB) girdisi: atama yapilmaz, eski atama durur.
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
    }

    private void FocusFirst()
    {
        if (EventSystem.current == null) return;
        previousSelection = EventSystem.current.currentSelectedGameObject;
        if (firstControl != null) EventSystem.current.SetSelectedGameObject(firstControl.gameObject);
    }

    // ------------------------------------------------------------ kurulum

    private void Build()
    {
        var root = (RectTransform)transform;
        Stretch(root);

        var dim = root.gameObject.AddComponent<Image>();
        dim.color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.78f);

        var card = NewRect("Card", root);
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.sizeDelta = new Vector2(860f, 0f);
        var cardImg = card.gameObject.AddComponent<Image>();
        cardImg.sprite = TempoUITheme.RoundedBox;
        cardImg.type = Image.Type.Sliced;
        cardImg.color = TempoUITheme.Panel;
        var frame = NewRect("Frame", card);
        Stretch(frame);
        var frameImg = frame.gameObject.AddComponent<Image>();
        frameImg.sprite = TempoUITheme.RoundedFrame;
        frameImg.type = Image.Type.Sliced;
        frameImg.color = TempoUITheme.Hex(0x3B2A66);
        frameImg.raycastTarget = false;
        frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        var layout = card.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(44, 44, 36, 36);
        layout.spacing = 14f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var fitter = card.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var eyebrow = Text(card, "SİSTEM", 14f, TempoUITheme.FontRole.Heading, TempoUITheme.TextDim);
        eyebrow.characterSpacing = 6f;
        var title = Text(card, "Ayarlar", 44f, TempoUITheme.FontRole.Display, TempoUITheme.TextBright);
        Height(title.gameObject, 52f);

        // Sekmeler
        var tabs = NewRect("Tabs", card);
        var th = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
        th.spacing = 10f;
        th.childControlWidth = true;
        th.childControlHeight = true;
        th.childForceExpandWidth = true;
        Height(tabs.gameObject, 46f);
        AddTab(tabs, Tab.Goruntu, "Görüntü");
        AddTab(tabs, Tab.Ses, "Ses");
        AddTab(tabs, Tab.Oynanis, "Oynanış");
        AddTab(tabs, Tab.Kontroller, "Kontroller");

        var rule = NewRect("Rule", card);
        var ruleImg = rule.gameObject.AddComponent<Image>();
        ruleImg.color = TempoUITheme.Violet;
        ruleImg.raycastTarget = false;
        Height(rule.gameObject, 3f);

        content = NewRect("Content", card);
        var cl = content.gameObject.AddComponent<VerticalLayoutGroup>();
        cl.spacing = 8f;
        cl.childControlWidth = true;
        cl.childControlHeight = true;
        cl.childForceExpandWidth = true;
        cl.childForceExpandHeight = false;

        var footer = NewRect("Footer", card);
        var fh = footer.gameObject.AddComponent<HorizontalLayoutGroup>();
        fh.spacing = 12f;
        fh.childControlWidth = true;
        fh.childControlHeight = true;
        fh.childForceExpandWidth = true;
        Height(footer.gameObject, 52f);
        ButtonControl(footer, "Varsayılana döndür", TempoButtonFX.Variant.Solid, ResetCurrentTab);
        ButtonControl(footer, "Kapat", TempoButtonFX.Variant.Accent, Close);

        ShowTab(Tab.Goruntu);
    }

    private void AddTab(RectTransform parent, Tab tab, string label)
    {
        var b = ButtonControl(parent, label, TempoButtonFX.Variant.Solid, () => { bindWarning = null; ShowTab(tab); });
        tabButtons[tab] = b;
    }

    private void ShowTab(Tab tab)
    {
        currentTab = tab;
        foreach (var kv in tabButtons)
        {
            var fx = kv.Value.GetComponent<TempoButtonFX>();
            if (fx != null) fx.variant = kv.Key == tab ? TempoButtonFX.Variant.Accent : TempoButtonFX.Variant.Solid;
        }

        for (int i = content.childCount - 1; i >= 0; i--)
            Destroy(content.GetChild(i).gameObject);
        firstControl = null;

        switch (tab)
        {
            case Tab.Goruntu: BuildDisplay(); break;
            case Tab.Ses: BuildAudio(); break;
            case Tab.Oynanis: BuildGameplay(); break;
            case Tab.Kontroller: BuildControls(); break;
        }
    }

    /// <summary>"Varsayılana döndür": yalniz acik sekmenin ayarlari (her sekmenin satirlari kendi Build* yonteminde).</summary>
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

    // ------------------------------------------------------------ sekmeler

    private void BuildDisplay()
    {
        var modes = new[] { TempoSettings.WindowModeOption.TamEkran, TempoSettings.WindowModeOption.CercevesizPencere, TempoSettings.WindowModeOption.Pencere };
        CycleRow(content, "Pencere modu", Array.IndexOf(modes, TempoSettings.WindowMode), modes.Length,
            i => TempoSettings.WindowModeLabel(modes[i]), i => TempoSettings.WindowMode = modes[i]);

        List<Vector2Int> res = TempoSettings.ResolutionOptions();
        int resIndex = Mathf.Max(0, res.IndexOf(TempoSettings.Resolution));
        if (res.IndexOf(TempoSettings.Resolution) < 0) resIndex = res.Count - 1;
        CycleRow(content, "Çözünürlük", resIndex, res.Count, i => $"{res[i].x} × {res[i].y}", i => TempoSettings.Resolution = res[i]);

        ToggleRow(content, "Dikey eşitleme (VSync)", TempoSettings.VSync, v => TempoSettings.VSync = v);

        int[] fps = TempoSettings.FpsOptions;
        int fpsIndex = Mathf.Max(0, Array.IndexOf(fps, TempoSettings.FpsLimit));
        CycleRow(content, "FPS sınırı (VSync kapalıyken)", fpsIndex, fps.Length, i => fps[i] <= 0 ? "Sınırsız" : fps[i].ToString(), i => TempoSettings.FpsLimit = fps[i]);

        string[] q = QualitySettings.names;
        if (q.Length > 0)
            CycleRow(content, "Grafik kalitesi", TempoSettings.QualityLevel, q.Length, i => q[i], i => TempoSettings.QualityLevel = i);

#if UNITY_EDITOR
        Note("Editörde pencere modu ve çözünürlük uygulanmaz; oyun derlemesinde geçerlidir.");
#endif
    }

    private void BuildAudio()
    {
        firstControl = SliderRow(content, "Ana ses", TempoSettings.MasterVolume, v => TempoSettings.MasterVolume = v);
        SliderRow(content, "Efekt sesleri", TempoSettings.SfxVolume, v => TempoSettings.SfxVolume = v);
        SliderRow(content, "Müzik", TempoSettings.MusicVolume, v => TempoSettings.MusicVolume = v);
        SliderRow(content, "Kendi savaş seslerin", TempoSettings.GroupVolume(AudioGroup.Player), v => TempoSettings.SetGroupVolume(AudioGroup.Player, v));
        SliderRow(content, "Düşman sesleri", TempoSettings.GroupVolume(AudioGroup.Enemy), v => TempoSettings.SetGroupVolume(AudioGroup.Enemy, v));
        SliderRow(content, "Ortam ve mermi sesleri", TempoSettings.GroupVolume(AudioGroup.World), v => TempoSettings.SetGroupVolume(AudioGroup.World, v));
        ToggleRow(content, "Arka planda sessiz", TempoSettings.MuteInBackground, v => TempoSettings.MuteInBackground = v);
    }

    private void BuildGameplay()
    {
        firstControl = SliderRow(content, "Ekran sarsıntısı", TempoSettings.ScreenShake, v => TempoSettings.ScreenShake = v);
        SliderRow(content, "Ekran parlaması", TempoSettings.ScreenFlash, v => TempoSettings.ScreenFlash = v);
        SliderRow(content, "Neon ve glitch efektleri", TempoSettings.NeonEffects, v => TempoSettings.NeonEffects = v);
        SliderRow(content, "Vuruş duraklaması", TempoSettings.HitStopStrength, v => TempoSettings.HitStopStrength = v);
        SliderRow(content, "Sinematik yoğunluk", TempoSettings.CinematicIntensity, v => TempoSettings.CinematicIntensity = v);
        ToggleRow(content, "Hasar sayıları", TempoSettings.DamageNumbers, v => TempoSettings.DamageNumbers = v);
        ToggleRow(content, "Saldırı menzillerini göster", TempoSettings.ShowAttackRanges, v => TempoSettings.ShowAttackRanges = v);
        ToggleRow(content, "Önsezi hayaletlerini göster", TempoSettings.Onsezi, v => TempoSettings.Onsezi = v);
        ToggleRow(content, "Nişan yardımı", TempoSettings.AimAssist, v => TempoSettings.AimAssist = v);
        ToggleRow(content, "Derinlik kamerası (perspektif)", IsoStage.Enabled, v => IsoStage.Enabled = v);
        CalloutMode[] calloutModes = { CalloutMode.Full, CalloutMode.Learn, CalloutMode.Off };
        CycleRow(content, "Savaş yazıları", Array.IndexOf(calloutModes, TempoSettings.CalloutMode), calloutModes.Length,
            i => TempoSettings.CalloutModeLabel(calloutModes[i]), i => TempoSettings.CalloutMode = calloutModes[i]);
        ActionRow(content, "Öğrenilen yazılar", "Sıfırla", () =>
        {
            CombatCallout.ResetLearned();
            if (SaveManager.Instance != null) SaveManager.Instance.Save();
        });
        ToggleRow(content, "Donan saniye (yeni tehditte dur)", TempoSettings.DonanSaniye, v => TempoSettings.DonanSaniye = v);
        // K59: varsayilan elle (tusla devam); otomatik secilirse an okuma suresi dolunca kendiliginden kapanir.
        CycleRow(content, "Donan saniye ilerlemesi", TempoSettings.DonanSaniyeOtomatik ? 1 : 0, 2,
            i => i == 1 ? "Otomatik" : "Elle", i => TempoSettings.DonanSaniyeOtomatik = i == 1);
        ActionRow(content, "Gösterilen donan saniyeler", "Yeniden göster", () =>
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.data : null;
            DonanSaniyeRules.ResetShown(TempoPediaBook.State, d != null ? d.totalRunsPlayed : 0);
            if (SaveManager.Instance != null) SaveManager.Instance.Save();
        });
        ToggleRow(content, "İmleci pencerede tut", TempoSettings.ConfineCursor, v => TempoSettings.ConfineCursor = v);
        ToggleRow(content, "Odak kaybında duraklat", TempoSettings.PauseOnFocusLoss, v => TempoSettings.PauseOnFocusLoss = v);
    }

    private void BuildControls()
    {
        bindSlots.Clear();
        InputActionAsset asset = TempoKeybinds.Actions;
        if (asset == null)
        {
            Note("Eylem dosyası bulunamadı. Oyun içinden açın ya da 'TempoBlade/Kurulum/Ayar Asset'lerini Kur' menüsünü çalıştırın.");
        }
        else
        {
            RebindRow(asset, "Saldırı", "Attack", null);
            RebindRow(asset, "Parry", "Parry", null);
            RebindRow(asset, "Dash", "Dodge", null);
            RebindRow(asset, "İnfaz", "Finisher", null);
            RebindRow(asset, "Yukarı", "Move", "up");
            RebindRow(asset, "Aşağı", "Move", "down");
            RebindRow(asset, "Sol", "Move", "left");
            RebindRow(asset, "Sağ", "Move", "right");
        }

        foreach (TempoKeybinds.ExtraKey k in Enum.GetValues(typeof(TempoKeybinds.ExtraKey)))
            ExtraKeyRow(k);
        bindSlots.AddRange(TempoKeybindRules.Reserved);
        if (!string.IsNullOrEmpty(bindWarning)) Note(bindWarning, TempoUITheme.Crimson);
        Note("Değiştirmek için düğmeye tıklayıp yeni tuşa basın. Esc iptal eder. Esc ile duraklatma sabittir.");
    }

    private static string ActionSlotId(string actionName, string compositePart) => "action:" + actionName + "/" + compositePart;
    private static string ExtraSlotId(TempoKeybinds.ExtraKey k) => "extra:" + k;

    // ------------------------------------------------------------ tus atama

    private void RebindRow(InputActionAsset asset, string label, string actionName, string compositePart)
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
        bindSlots.Add(new TempoKeybindRules.Slot(slotId, label, action.bindings[index].effectivePath));
        var row = Row(content, label, out var valueText);
        valueText.gameObject.SetActive(false);
        Button button = null;
        button = ButtonControl(row, action.GetBindingDisplayString(index), TempoButtonFX.Variant.Solid, () =>
            StartRebind(asset, action, index, slotId, button.GetComponentInChildren<TMP_Text>()));
        var le = button.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 220f;
        le.preferredHeight = 40f;
        Height(row.gameObject, 42f);
        if (firstControl == null) firstControl = button;
    }

    private void StartRebind(InputActionAsset asset, InputAction action, int index, string slotId, TMP_Text label)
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
            // Secilen girdi baska bir eylemde ya da sabit tusta ise uygulanmaz (eski bag durur), uyari gosterilir.
            .OnApplyBinding((op, path) =>
            {
                if (TempoKeybindRules.TryFindConflict(bindSlots, slotId, path, out var hit))
                    bindWarning = TempoKeybindRules.ConflictText(InputControlPath.ToHumanReadableString(path,
                        InputControlPath.HumanReadableStringOptions.OmitDevice), hit);
                else
                    action.ApplyBindingOverride(index, path);
            })
            .OnComplete(op => FinishRebind(asset, action, wasEnabled, true))
            .OnCancel(op => FinishRebind(asset, action, wasEnabled, false))
            .Start();
    }

    private void FinishRebind(InputActionAsset asset, InputAction action, bool reEnable, bool save)
    {
        rebindOp?.Dispose();
        rebindOp = null;
        rebindEndedFrame = Time.frameCount;
        if (reEnable) action.Enable();
        if (save) TempoKeybinds.SaveOverrides(asset);
        if (this != null && isActiveAndEnabled) ShowTab(currentTab);
    }

    private void ExtraKeyRow(TempoKeybinds.ExtraKey k)
    {
        bindSlots.Add(new TempoKeybindRules.Slot(ExtraSlotId(k), TempoKeybinds.ExtraLabel(k), TempoKeybinds.KeyPath(TempoKeybinds.GetExtra(k))));
        var row = Row(content, TempoKeybinds.ExtraLabel(k), out var valueText);
        valueText.gameObject.SetActive(false);
        Button button = null;
        button = ButtonControl(row, TempoKeybinds.KeyName(TempoKeybinds.GetExtra(k)), TempoButtonFX.Variant.Solid, () =>
        {
            CancelRebind();
            bindWarning = null;
            waitingExtra = k;
            waitingLabel = button.GetComponentInChildren<TMP_Text>();
            waitingLabel.text = "Tuşa basın…";
        });
        var le = button.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 220f;
        le.preferredHeight = 40f;
        Height(row.gameObject, 42f);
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

    // ------------------------------------------------------------ satirlar

    private void CycleRow(RectTransform parent, string label, int startIndex, int count, Func<int, string> display, Action<int> apply)
    {
        if (count <= 0) return;
        int index = Mathf.Clamp(startIndex, 0, count - 1);
        var row = Row(parent, label, out var valueText);
        valueText.gameObject.SetActive(false);

        Button prev = ButtonControl(row, "◀", TempoButtonFX.Variant.Solid, null);
        var value = Text(row, display(index), 18f, TempoUITheme.FontRole.Heading, TempoUITheme.TextBright);
        value.alignment = TextAlignmentOptions.Center;
        value.gameObject.AddComponent<LayoutElement>().preferredWidth = 220f;
        Button next = ButtonControl(row, "▶", TempoButtonFX.Variant.Solid, null);
        foreach (var b in new[] { prev, next })
        {
            var le = b.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 48f;
            le.preferredHeight = 40f;
        }

        void Step(int d)
        {
            index = (index + d + count) % count;
            value.text = display(index);
            apply(index);
        }
        prev.onClick.AddListener(() => Step(-1));
        next.onClick.AddListener(() => Step(1));
        if (firstControl == null) firstControl = prev;
    }

    private Slider SliderRow(RectTransform parent, string label, float value, Action<float> onChange)
    {
        var row = Row(parent, label, out var valueText);
        var sliderRect = NewRect("Slider", row);
        var le = sliderRect.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 260f;
        le.preferredHeight = 28f;

        var bg = NewRect("Track", sliderRect);
        bg.anchorMin = new Vector2(0f, 0.5f);
        bg.anchorMax = new Vector2(1f, 0.5f);
        bg.sizeDelta = new Vector2(0f, 6f);
        var bgImg = bg.gameObject.AddComponent<Image>();
        bgImg.sprite = TempoUITheme.RoundedBox;
        bgImg.type = Image.Type.Sliced;
        bgImg.color = TempoUITheme.Graphite;

        var fillArea = NewRect("FillArea", sliderRect);
        fillArea.anchorMin = new Vector2(0f, 0.5f);
        fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.sizeDelta = new Vector2(0f, 6f);
        var fill = NewRect("Fill", fillArea);
        Stretch(fill);
        var fillImg = fill.gameObject.AddComponent<Image>();
        fillImg.sprite = TempoUITheme.RoundedBox;
        fillImg.type = Image.Type.Sliced;
        fillImg.color = TempoUITheme.Violet;

        var handleArea = NewRect("HandleArea", sliderRect);
        Stretch(handleArea);
        var handle = NewRect("Handle", handleArea);
        handle.sizeDelta = new Vector2(16f, 16f);
        var handleImg = handle.gameObject.AddComponent<Image>();
        handleImg.color = TempoUITheme.Cyan;
        handle.localRotation = Quaternion.Euler(0f, 0f, 45f); // elmas, stil panosundaki dugum isareti

        var slider = sliderRect.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImg;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = value;
        var colors = slider.colors;
        colors.normalColor = TempoUITheme.Cyan;
        colors.highlightedColor = TempoUITheme.TextBright;
        colors.selectedColor = TempoUITheme.TextBright;
        colors.pressedColor = TempoUITheme.VioletSoft;
        slider.colors = colors;

        valueText.text = Percent(value);
        slider.onValueChanged.AddListener(v => { valueText.text = Percent(v); onChange(v); });
        return slider;
    }

    private void ToggleRow(RectTransform parent, string label, bool value, Action<bool> onChange)
    {
        var row = Row(parent, label, out var valueText);
        valueText.gameObject.SetActive(false);
        bool state = value;
        Button button = null;
        button = ButtonControl(row, state ? "Açık" : "Kapalı", state ? TempoButtonFX.Variant.Accent : TempoButtonFX.Variant.Solid, () =>
        {
            state = !state;
            onChange(state);
            var fx = button.GetComponent<TempoButtonFX>();
            fx.variant = state ? TempoButtonFX.Variant.Accent : TempoButtonFX.Variant.Solid;
            button.GetComponentInChildren<TMP_Text>().text = state ? "Açık" : "Kapalı";
        });
        var le = button.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 150f;
        le.preferredHeight = 44f;
        if (firstControl == null) firstControl = button;
    }

    private void ActionRow(RectTransform parent, string label, string buttonLabel, Action onClick)
    {
        var row = Row(parent, label, out var valueText);
        valueText.gameObject.SetActive(false);
        Button button = null;
        button = ButtonControl(row, buttonLabel, TempoButtonFX.Variant.Solid, () =>
        {
            onClick();
            button.GetComponentInChildren<TMP_Text>().text = "Sıfırlandı";
        });
        var le = button.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 150f;
        le.preferredHeight = 44f;
        if (firstControl == null) firstControl = button;
    }

    private void Note(string text, Color? color = null)
    {
        var t = Text(content, text, 15f, TempoUITheme.FontRole.Body, color ?? TempoUITheme.TextDim);
        t.textWrappingMode = TextWrappingModes.Normal;
        t.fontStyle = FontStyles.Italic;
        Height(t.gameObject, 40f);
    }

    private RectTransform Row(RectTransform parent, string label, out TMP_Text valueText)
    {
        var row = NewRect(label, parent);
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 14f;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        Height(row.gameObject, 48f);

        var labelText = Text(row, label, 20f, TempoUITheme.FontRole.Body, TempoUITheme.Text);
        labelText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        valueText = Text(row, "", 18f, TempoUITheme.FontRole.Heading, TempoUITheme.TextDim);
        valueText.alignment = TextAlignmentOptions.MidlineRight;
        valueText.gameObject.AddComponent<LayoutElement>().preferredWidth = 64f;
        return row;
    }

    private Button ButtonControl(RectTransform parent, string label, TempoButtonFX.Variant variant, Action onClick)
    {
        var rect = NewRect($"{label}Button", parent);
        rect.gameObject.AddComponent<Image>();
        var button = rect.gameObject.AddComponent<Button>();
        var text = Text(rect, label, 20f, TempoUITheme.FontRole.Heading, TempoUITheme.TextBright);
        text.alignment = TextAlignmentOptions.Center;
        Stretch(text.rectTransform);
        if (onClick != null) button.onClick.AddListener(() => onClick());
        TempoButtonFX.Apply(button, variant);
        return button;
    }

    private static TMP_Text Text(RectTransform parent, string content, float size, TempoUITheme.FontRole role, Color color)
    {
        var rect = NewRect("Text", parent);
        var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = content;
        tmp.fontSize = size;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        TempoUITheme.StyleText(tmp, role, color);
        return tmp;
    }

    private static string Percent(float v) => $"%{Mathf.RoundToInt(v * 100f)}";

    private static void Height(GameObject go, float h)
    {
        var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
        le.preferredHeight = h;
        le.minHeight = h;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }
}
