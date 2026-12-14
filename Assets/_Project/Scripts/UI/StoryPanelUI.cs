using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hikaye paneli: rota bolumundeki ikinci secim (digerini de oldur / birak) ve ara/son metinleri.
/// Secim kartlari iki tiklamayla onaylanir (geri alinamaz). Hiyerarsiyi calisma aninda kurar, DontDestroyOnLoad.
/// Acikken ModalUIManager uzerinden oyunu duraklatir.
/// </summary>
public class StoryPanelUI : MonoBehaviour
{
    private const string ModalId = "StoryPanel";

    public static StoryPanelUI Instance { get; private set; }

    private GameObject root;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI bodyText;
    private Button buttonA, buttonB;
    private Image buttonAImage, buttonBImage;
    private TextMeshProUGUI labelA, labelB;
    private string labelAText, labelBText;
    private int pendingConfirm = -1;
    // UI-03: kalici kararda secenek yalniz aday; karar ayri Onayla dugmesiyle (cift tik onay sayilmaz).
    private CommitGuard guard = new CommitGuard(0f);
    private Button confirmButton;
    private bool isChoice;
    private Action<bool> choiceCallback;
    private Action messageCallback;
    private bool isShowing;

    public bool IsShowing => isShowing;

    public static StoryPanelUI EnsureInstance()
    {
        if (Instance != null)
            return Instance;

        GameObject go = new GameObject("StoryPanelUI");
        Instance = go.AddComponent<StoryPanelUI>();
        DontDestroyOnLoad(go);
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        BuildUi();
        root.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Iki secenekli, geri alinamaz secim. Callback: true = A (oldur), false = B (birak).</summary>
    public void ShowChoice(string title, string body, string optionA, Color colorA, string optionB, Color colorB, Action<bool> onChosen)
    {
        isChoice = true;
        choiceCallback = onChosen;
        messageCallback = null;
        labelAText = string.IsNullOrEmpty(optionA) ? "ÖLDÜR" : optionA;
        labelBText = string.IsNullOrEmpty(optionB) ? "BIRAK" : optionB;
        buttonAImage.color = TempoUITheme.WithAlpha(colorA, 0.9f);
        buttonBImage.color = TempoUITheme.WithAlpha(colorB, 0.9f);
        buttonB.gameObject.SetActive(true);
        Open(title, body);
    }

    /// <summary>Tek dugmeli metin (ara sahne, son).</summary>
    public void ShowMessage(string title, string body, string buttonLabel, Action onClosed)
    {
        isChoice = false;
        choiceCallback = null;
        messageCallback = onClosed;
        labelAText = string.IsNullOrEmpty(buttonLabel) ? "Devam" : buttonLabel;
        buttonAImage.color = TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.9f);
        buttonB.gameObject.SetActive(false);
        Open(title, body);
    }

    private void Open(string title, string body)
    {
        titleText.text = string.IsNullOrEmpty(title) ? "" : title.ToUpperInvariant();
        bodyText.text = body ?? "";
        pendingConfirm = -1;
        guard = new CommitGuard(0f);
        RefreshLabels();
        root.SetActive(true);

        if (!isShowing)
        {
            isShowing = true;
            GamePause.Hold(this);
            ModalUIManager.Instance.TryOpenModal(ModalId, root);
        }
    }

    private void OnButton(int index)
    {
        if (!isShowing)
            return;

        if (isChoice)
        {
            pendingConfirm = index;
            guard.Choose(index.ToString(), Time.unscaledTime);
            RefreshLabels();
            return;
        }
        Finish(index);
    }

    private void ConfirmChoice()
    {
        if (!isShowing || !isChoice || pendingConfirm < 0) return;
        if (!guard.Confirm(pendingConfirm.ToString(), Time.unscaledTime)) return;
        Finish(pendingConfirm);
    }

    private void Finish(int index)
    {
        Action<bool> choice = choiceCallback;
        Action message = messageCallback;
        bool wasChoice = isChoice;
        Close();

        if (wasChoice)
            choice?.Invoke(index == 0);
        else
            message?.Invoke();
    }

    private void Close()
    {
        isShowing = false;
        root.SetActive(false);
        choiceCallback = null;
        messageCallback = null;

        ModalUIManager.Release(ModalId);
        GamePause.Release(this);
    }

    private void RefreshLabels()
    {
        const string mark = "◆ ";
        labelA.text = isChoice && pendingConfirm == 0 ? mark + labelAText + " ◆" : labelAText;
        labelB.text = isChoice && pendingConfirm == 1 ? mark + labelBText + " ◆" : labelBText;
        if (confirmButton != null)
        {
            confirmButton.gameObject.SetActive(isChoice);
            confirmButton.interactable = isChoice && pendingConfirm >= 0;
        }
    }

    private void BuildUi()
    {
        GameObject canvasGo = new GameObject("StoryPanelCanvas");
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 225;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        root = Panel(canvasGo.transform, "Root", TempoUITheme.WithAlpha(TempoUITheme.Black, 0.95f));
        Stretch((RectTransform)root.transform);

        GameObject card = Panel(root.transform, "Card", TempoUITheme.PanelRaised);
        Place((RectTransform)card.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 640f));

        titleText = Text(card.transform, "Title", "", 44, FontStyles.Bold, TempoUITheme.TextBright);
        Place(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(1000f, 60f));

        bodyText = Text(card.transform, "Body", "", 24, FontStyles.Italic, TempoUITheme.Text);
        bodyText.alignment = TextAlignmentOptions.Top;
        Place(bodyText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(940f, 320f));

        (buttonA, buttonAImage, labelA) = Button(card.transform, "ButtonA", new Vector2(-230f, 50f), () => OnButton(0));
        (buttonB, buttonBImage, labelB) = Button(card.transform, "ButtonB", new Vector2(230f, 50f), () => OnButton(1));
        confirmButton = TempoWidgets.Button(root.transform, "Onayla · geri alınamaz", ButtonKind.Primary, ConfirmChoice, 380f, 58f);
        Place((RectTransform)confirmButton.transform, new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(380f, 58f));
        confirmButton.gameObject.SetActive(false);
    }

    private (Button, Image, TextMeshProUGUI) Button(Transform parent, string name, Vector2 position, Action onClick)
    {
        GameObject go = Panel(parent, name, TempoUITheme.Violet);
        Place((RectTransform)go.transform, new Vector2(0.5f, 0f), position, new Vector2(420f, 70f));
        Button button = go.AddComponent<Button>();
        button.onClick.AddListener(() => onClick());
        var label = Text(go.transform, "Label", "", 22, FontStyles.Bold, TempoUITheme.Black);
        Stretch(label.rectTransform);
        return (button, go.GetComponent<Image>(), label);
    }

    private static GameObject Panel(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.AddComponent<Image>().color = color;
        return go;
    }

    private static TextMeshProUGUI Text(Transform parent, string name, string content, float size, FontStyles style, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        return text;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, anchor.y);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
