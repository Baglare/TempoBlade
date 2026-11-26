using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Temaya uygun Ayarlar paneli (calisma aninda kurulur): ana ses, ekran sarsintisi, tam ekran, dikey esitleme.
/// Degerler TempoSettings uzerinden aninda uygulanir ve kapatinca kaydedilir.
/// Open(canvas) ile acilir; ayni tuvalde ikinci panel acilmaz. Esc / Kapat ile kapanir.
/// </summary>
public class TempoSettingsPanel : MonoBehaviour
{
    private Action onClosed;
    private GameObject previousSelection;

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

    public void Close()
    {
        TempoSettings.Save();
        gameObject.SetActive(false);
        if (EventSystem.current != null && previousSelection != null && previousSelection.activeInHierarchy)
            EventSystem.current.SetSelectedGameObject(previousSelection);
        var cb = onClosed;
        onClosed = null;
        cb?.Invoke();
    }

    private void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
    }

    private Selectable firstControl;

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

        // Arkadaki menuyu karart ve tiklamalari yut.
        var dim = root.gameObject.AddComponent<Image>();
        dim.color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.78f);

        var card = NewRect("Card", root);
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.sizeDelta = new Vector2(620f, 0f);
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
        layout.padding = new RectOffset(44, 44, 40, 40);
        layout.spacing = 18f;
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

        var rule = NewRect("Rule", card);
        var ruleImg = rule.gameObject.AddComponent<Image>();
        ruleImg.color = TempoUITheme.Violet;
        ruleImg.raycastTarget = false;
        Height(rule.gameObject, 3f);

        firstControl = SliderRow(card, "Ana ses", TempoSettings.MasterVolume, v => TempoSettings.MasterVolume = v);
        SliderRow(card, "Ekran sarsıntısı", TempoSettings.ScreenShake, v => TempoSettings.ScreenShake = v);
        ToggleRow(card, "Tam ekran", TempoSettings.Fullscreen, v => TempoSettings.Fullscreen = v);
        ToggleRow(card, "Dikey eşitleme (VSync)", TempoSettings.VSync, v => TempoSettings.VSync = v);

        var close = ButtonControl(card, "Kapat", TempoButtonFX.Variant.Accent, Close);
        Height(close.gameObject, 52f);
    }

    private Slider SliderRow(RectTransform parent, string label, float value, Action<float> onChange)
    {
        var row = Row(parent, label, out var valueText);
        var sliderRect = NewRect("Slider", row);
        var le = sliderRect.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 230f;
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
        button.onClick.AddListener(() => onClick());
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
