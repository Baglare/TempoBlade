using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Form secim ekrani (Docs/design/form-sistemi.md): buyuk seytan bossu yenilince, form henuz secilmemisse acilir.
/// Insan "Boynuzu kir" / Iblis "Kanina teslim ol". Secim geri alinamaz: her kart iki tiklamayla onaylanir.
/// Hiyerarsiyi calisma aninda kurar, DontDestroyOnLoad.
/// </summary>
public class FormChoiceUI : MonoBehaviour
{
    private const string ModalId = "FormChoice";

    public static FormChoiceUI Instance { get; private set; }

    private GameObject root;
    private TextMeshProUGUI humanLabel;
    private TextMeshProUGUI demonLabel;
    private TempoBladeForm pendingConfirm = TempoBladeForm.None;
    // UI-03: secim karti yalniz aday yapar; karar ayri Onayla dugmesiyle (cift tik onay sayilmaz).
    private readonly CommitGuard guard = new CommitGuard(0f);
    private Button confirmButton;
    private CommitGuard activeGuard;
    private Action closeCallback;
    private bool isShowing;

    public bool IsShowing => isShowing;

    /// <summary>Bu oda temizlenince secim ekrani acilmali mi?</summary>
    public static bool ShouldOfferAfter(RoomSO room)
    {
        return RouteFlow.IsFormChoiceRoom(room) && !HeroFormState.HasChosen;
    }

    public static FormChoiceUI EnsureInstance()
    {
        if (Instance != null)
            return Instance;

        GameObject go = new GameObject("FormChoiceUI");
        Instance = go.AddComponent<FormChoiceUI>();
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

    public void Show(Action onChosen)
    {
        closeCallback = onChosen;
        pendingConfirm = TempoBladeForm.None;
        activeGuard = new CommitGuard(0f); // ayri dugme cift tiki zaten ayirir; ek bekleme yok
        RefreshLabels();
        isShowing = true;
        root.SetActive(true);
        GamePause.Hold(this);
        ModalUIManager.Instance.TryOpenModal(ModalId, root);
    }

    private void Choose(TempoBladeForm form)
    {
        if (!isShowing)
            return;

        // Kart yalniz aday secer; ayni karta yeniden tiklamak karar vermez.
        pendingConfirm = form;
        (activeGuard ?? guard).Choose(form.ToString(), Time.unscaledTime);
        RefreshLabels();
    }

    private void ConfirmChoice()
    {
        if (!isShowing || pendingConfirm == TempoBladeForm.None) return;
        TempoBladeForm form = pendingConfirm;
        if (!(activeGuard ?? guard).Confirm(form.ToString(), Time.unscaledTime)) return;

        HeroFormState.SetForm(form);
        isShowing = false;
        root.SetActive(false);

        ModalUIManager.Release(ModalId);
        GamePause.Release(this);

        Action callback = closeCallback;
        closeCallback = null;
        callback?.Invoke();
    }

    private void RefreshLabels()
    {
        humanLabel.text = pendingConfirm == TempoBladeForm.Human ? "◆ SEÇİLDİ ◆" : "BOYNUZU KIR";
        demonLabel.text = pendingConfirm == TempoBladeForm.Demon ? "◆ SEÇİLDİ ◆" : "KANINA TESLİM OL";
        if (confirmButton != null)
        {
            confirmButton.interactable = pendingConfirm != TempoBladeForm.None;
            var l = confirmButton.GetComponentInChildren<TextMeshProUGUI>();
            if (l != null) l.text = pendingConfirm == TempoBladeForm.Human ? "Onayla · İnsan" : pendingConfirm == TempoBladeForm.Demon ? "Onayla · İblis" : "Önce bir yol seç";
        }
    }

    private void BuildUi()
    {
        GameObject canvasGo = new GameObject("FormChoiceCanvas");
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 220;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        root = Panel(canvasGo.transform, "Root", TempoUITheme.WithAlpha(TempoUITheme.Black, 0.94f));
        Stretch((RectTransform)root.transform);

        var title = Text(root.transform, "Title", "KİM OLACAKSIN?", 54, FontStyles.Bold, TempoUITheme.TextBright);
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1200f, 70f));
        var subtitle = Text(root.transform, "Subtitle",
            "Şeytan yere serildi. Herkes sana bakıyor. Bu seçim geri alınamaz.", 22, FontStyles.Italic, TempoUITheme.TextMuted);
        Place(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1200f, 40f));

        humanLabel = BuildCard(root.transform, "Human", -330f, TempoUITheme.Cyan, "İNSAN · KIRIK BOYNUZ",
            "Boynuzlarını herkesin önünde kır.\n\n" +
            "• Ritimli kombo: doğru anda vuruş ekstra hasar\n" +
            "• Geniş parry ve otomatik riposte\n" +
            "• Kısa, dokunulmaz Adım; son anda kaçınca zaman yavaşlar\n" +
            "• Tempo yavaş düşer; T3'te uzun kalırsın\n\n" +
            "Yolun: şeytan kalesi.",
            () => Choose(TempoBladeForm.Human));

        demonLabel = BuildCard(root.transform, "Demon", 330f, TempoUITheme.Crimson, "İBLİS · KANA TESLİM",
            "Kanına teslim ol.\n\n" +
            "• Sonu olmayan, hızlanan kombo ve can çalma\n" +
            "• Parry yok: Kanlı Kabul ile darbeyi bile bile ye\n" +
            "• Gölge Atılması: düşmanların içinden geçip keser\n" +
            "• Tempo hızlı dolar, hızlı düşer; T3'te yıkıcısın\n\n" +
            "Yolun: insan krallığı.",
            () => Choose(TempoBladeForm.Demon));

        confirmButton = TempoWidgets.Button(root.transform, "Önce bir yol seç", ButtonKind.Primary, ConfirmChoice, 360f, 58f);
        Place((RectTransform)confirmButton.transform, new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(360f, 58f));
        confirmButton.interactable = false;
    }

    private TextMeshProUGUI BuildCard(Transform parent, string name, float x, Color accent, string header, string body, Action onClick)
    {
        GameObject card = Panel(parent, name + "Card", TempoUITheme.PanelRaised);
        Place((RectTransform)card.transform, new Vector2(0.5f, 0.5f), new Vector2(x, -20f), new Vector2(600f, 620f));

        GameObject stripe = Panel(card.transform, "Accent", accent);
        var stripeRect = (RectTransform)stripe.transform;
        stripeRect.anchorMin = new Vector2(0f, 1f);
        stripeRect.anchorMax = new Vector2(1f, 1f);
        stripeRect.pivot = new Vector2(0.5f, 1f);
        stripeRect.sizeDelta = new Vector2(0f, 6f);
        stripeRect.anchoredPosition = Vector2.zero;

        var head = Text(card.transform, "Header", header, 32, FontStyles.Bold, accent);
        Place(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(540f, 50f));

        var text = Text(card.transform, "Body", body, 21, FontStyles.Normal, TempoUITheme.Text);
        text.alignment = TextAlignmentOptions.TopLeft;
        Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(520f, 380f));

        GameObject buttonGo = Panel(card.transform, "Button", TempoUITheme.WithAlpha(accent, 0.85f));
        Place((RectTransform)buttonGo.transform, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(420f, 64f));
        Button button = buttonGo.AddComponent<Button>();
        button.onClick.AddListener(() => onClick());

        var label = Text(buttonGo.transform, "Label", "", 22, FontStyles.Bold, TempoUITheme.Black);
        Stretch(label.rectTransform);
        return label;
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
