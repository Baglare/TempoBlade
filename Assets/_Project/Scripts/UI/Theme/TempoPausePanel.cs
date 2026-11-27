using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Temaya uygun duraklatma paneli (calisma aninda kurulur, Docs/design/ayarlar.md). Eski sahne "PausePanel"inin yerine
/// PauseManager tarafindan acilir. Sol: run bilgisi (oda, form, tempo) ve tus hatirlatmasi; sag: Devam et, Ayarlar,
/// Kontroller, Ana menu (iki tiklamayla onay). Ayarlar ayni tuvalde TempoSettingsPanel olarak acilir.
/// </summary>
public class TempoPausePanel : MonoBehaviour
{
    public static TempoPausePanel Instance { get; private set; }

    private Canvas canvas;
    private GameObject root;
    private RectTransform card;
    private TMP_Text infoText;
    private TMP_Text keysText;
    private TMP_Text quitLabel;
    private bool quitArmed;
    private Button firstButton;

    public bool IsOpen => root != null && root.activeSelf;

    public static TempoPausePanel EnsureInstance()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("TempoPausePanel");
        DontDestroyOnLoad(go);
        return go.AddComponent<TempoPausePanel>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        Build();
        root.SetActive(false);
    }

    public void Show()
    {
        quitArmed = false;
        quitLabel.text = "Ana menü";
        Refresh();
        card.gameObject.SetActive(true);
        root.SetActive(true);
        if (EventSystem.current != null && firstButton != null)
            EventSystem.current.SetSelectedGameObject(firstButton.gameObject);
    }

    public void Hide()
    {
        if (root != null) root.SetActive(false);
        var settings = canvas != null ? canvas.GetComponentInChildren<TempoSettingsPanel>(false) : null;
        if (settings != null) settings.Close();
    }

    /// <summary>Ayarlar bu panelin ustunde acik mi (Esc onu kapatir, oyunu surdurmez).</summary>
    public bool IsSettingsOpen => canvas != null && canvas.GetComponentInChildren<TempoSettingsPanel>(false) != null;

    private void Refresh()
    {
        RunManager run = RunManager.Instance;
        string room = run != null ? $"{Mathf.Min(run.roomsCleared + 1, Mathf.Max(1, run.TotalRoomCount))} / {Mathf.Max(1, run.TotalRoomCount)}" : "—";
        TempoBladeForm form = HeroFormState.Current;
        string formName = form == TempoBladeForm.Human ? "İnsan · Kırık Boynuz" : form == TempoBladeForm.Demon ? "İblis · Kana Teslim" : "Karma (seçilmedi)";
        string tier = TempoManager.Instance != null ? $"T{(int)TempoManager.Instance.CurrentTier}  ({Mathf.RoundToInt(TempoManager.Instance.tempo)})" : "—";
        string health = "—";
        var combat = FindAnyObjectByType<PlayerCombat>();
        if (combat != null) health = $"{Mathf.CeilToInt(combat.CurrentHealth)} / {Mathf.CeilToInt(combat.MaxHealth)}";

        infoText.text =
            $"<color=#A3A3A3>ODA</color>   {room}\n" +
            $"<color=#A3A3A3>FORM</color>   {formName}\n" +
            $"<color=#A3A3A3>TEMPO</color>   {tier}\n" +
            $"<color=#A3A3A3>CAN</color>   {health}";

        var actions = TempoKeybinds.Actions;
        string B(string action)
        {
            var a = actions != null ? actions.FindAction(action) : null;
            return a != null ? a.GetBindingDisplayString() : "?";
        }
        keysText.text =
            $"Saldırı <b>{B("Attack")}</b>   ·   Parry <b>{B("Parry")}</b>   ·   Dash <b>{B("Dodge")}</b>   ·   İnfaz <b>{B("Finisher")}</b>\n" +
            $"Etkileşim <b>{TempoKeybinds.KeyName(TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Interact))}</b>   ·   " +
            $"İstatistikler <b>{TempoKeybinds.KeyName(TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Stats))}</b>";
    }

    // ------------------------------------------------------------ eylemler

    private void Resume() => PauseManager.Instance?.ResumeGame();

    private void OpenSettings(bool controls)
    {
        card.gameObject.SetActive(false);
        var panel = TempoSettingsPanel.Open(canvas, () =>
        {
            if (root != null && root.activeSelf)
            {
                card.gameObject.SetActive(true);
                Refresh();
            }
        });
        if (panel != null && controls) panel.ShowControlsTab();
    }

    private void QuitToMenu()
    {
        if (!quitArmed)
        {
            quitArmed = true;
            quitLabel.text = "Emin misin? Run kaybolur";
            return;
        }
        Hide();
        PauseManager.Instance?.QuitToMainMenu();
    }

    // ------------------------------------------------------------ kurulum

    private void Build()
    {
        var canvasGo = new GameObject("PauseCanvas");
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        root = new GameObject("Root", typeof(RectTransform));
        root.transform.SetParent(canvasGo.transform, false);
        Stretch((RectTransform)root.transform);
        root.AddComponent<Image>().color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.72f);

        // Sol kenarda dikey mor cizgi (stil panosundaki kilic/rune dili)
        var stripe = NewRect("Stripe", root.transform);
        stripe.anchorMin = new Vector2(0f, 0f);
        stripe.anchorMax = new Vector2(0f, 1f);
        stripe.pivot = new Vector2(0f, 0.5f);
        stripe.sizeDelta = new Vector2(6f, 0f);
        stripe.anchoredPosition = new Vector2(120f, 0f);
        var stripeImg = stripe.gameObject.AddComponent<Image>();
        stripeImg.color = TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.8f);
        stripeImg.raycastTarget = false;

        card = NewRect("Card", root.transform);
        card.anchorMin = card.anchorMax = new Vector2(0f, 0.5f);
        card.pivot = new Vector2(0f, 0.5f);
        card.anchoredPosition = new Vector2(170f, 0f);
        card.sizeDelta = new Vector2(980f, 0f);
        var v = card.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 18f;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var eyebrow = Text(card, "OYUN DURAKLATILDI", 16f, TempoUITheme.FontRole.Heading, TempoUITheme.Cyan);
        eyebrow.characterSpacing = 8f;
        var title = Text(card, "Nefes al.", 72f, TempoUITheme.FontRole.Display, TempoUITheme.TextBright);
        Height(title.gameObject, 84f);

        var rule = NewRect("Rule", card);
        var ruleImg = rule.gameObject.AddComponent<Image>();
        ruleImg.color = TempoUITheme.Violet;
        ruleImg.raycastTarget = false;
        Height(rule.gameObject, 3f);

        // Iki sutun: bilgi | dugmeler
        var columns = NewRect("Columns", card);
        var h = columns.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 48f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        h.childAlignment = TextAnchor.UpperLeft;

        var info = NewRect("Info", columns);
        var iv = info.gameObject.AddComponent<VerticalLayoutGroup>();
        iv.spacing = 14f;
        iv.childControlWidth = true;
        iv.childControlHeight = true;
        info.gameObject.AddComponent<LayoutElement>().preferredWidth = 520f;
        infoText = Text(info, "", 26f, TempoUITheme.FontRole.Body, TempoUITheme.Text);
        infoText.richText = true;
        infoText.lineSpacing = 18f;
        infoText.textWrappingMode = TextWrappingModes.Normal;
        Height(infoText.gameObject, 190f);
        keysText = Text(info, "", 17f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
        keysText.richText = true;
        keysText.textWrappingMode = TextWrappingModes.Normal;
        Height(keysText.gameObject, 64f);

        var buttons = NewRect("Buttons", columns);
        var bv = buttons.gameObject.AddComponent<VerticalLayoutGroup>();
        bv.spacing = 12f;
        bv.childControlWidth = true;
        bv.childControlHeight = true;
        bv.childForceExpandWidth = true;
        buttons.gameObject.AddComponent<LayoutElement>().preferredWidth = 360f;

        firstButton = ButtonControl(buttons, "Devam et", TempoButtonFX.Variant.Accent, Resume);
        ButtonControl(buttons, "Ayarlar", TempoButtonFX.Variant.Solid, () => OpenSettings(false));
        ButtonControl(buttons, "Kontroller", TempoButtonFX.Variant.Solid, () => OpenSettings(true));
        var quit = ButtonControl(buttons, "Ana menü", TempoButtonFX.Variant.Solid, QuitToMenu);
        quitLabel = quit.GetComponentInChildren<TMP_Text>();
    }

    private Button ButtonControl(RectTransform parent, string label, TempoButtonFX.Variant variant, Action onClick)
    {
        var rect = NewRect($"{label}Button", parent);
        rect.gameObject.AddComponent<Image>();
        var button = rect.gameObject.AddComponent<Button>();
        var text = Text(rect, label, 22f, TempoUITheme.FontRole.Heading, TempoUITheme.TextBright);
        text.alignment = TextAlignmentOptions.Center;
        Stretch(text.rectTransform);
        button.onClick.AddListener(() => onClick());
        TempoButtonFX.Apply(button, variant);
        Height(rect.gameObject, 58f);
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

    private static void Height(GameObject go, float hgt)
    {
        var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
        le.preferredHeight = hgt;
        le.minHeight = hgt;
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
