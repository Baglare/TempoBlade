using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Duraklatma paneli (UI-03, konsept 3.4-02 "NEFES AL."). PauseManager acar; calisma aninda kurulur, sahnede nesnesi yok.
/// Solda dar, uzun, ana cerceveli panel: baslik, gercek Form ve Can satirlari (Gameplay'de ayrica Oda ve Tempo), dort
/// eylem (Devam Et, Ayarlar, Kontroller, Ana Menu) ve gercek Esc ipucu. Sahne sag tarafta seyreltilerek gorunur kalir.
/// Ana menu kritik onay modaliyla (varsayilan Vazgec) sorulur. Savas duraklatmasinin armagan ve Olgunluk bolumleri UI-04'tedir.
/// </summary>
public class TempoPausePanel : MonoBehaviour
{
    public static TempoPausePanel Instance { get; private set; }

    private const float PanelW = 560f, PanelX = 64f;

    private Canvas canvas;
    private GameObject root;
    private RectTransform card;
    private TempoFrame frame;
    private Button firstButton;
    private readonly List<(RectTransform row, Image icon, TextMeshProUGUI label)> infoRows = new List<(RectTransform, Image, TextMeshProUGUI)>();
    private RectTransform ruleBottom, buttons, hint;
    private TextMeshProUGUI hintKey;
    private TempoModal quitModal;

    public bool IsOpen => root != null && root.activeSelf;

    public static TempoPausePanel EnsureInstance()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("TempoPausePanel");
        DontDestroyOnLoad(go);
        return go.AddComponent<TempoPausePanel>();
    }

    private static Transform pendingPreviewParent;
    private bool preview;

    private void Awake()
    {
        if (pendingPreviewParent != null)
        {
            // Galeri onizlemesi: tekil degil, kendi tuvali yok, kayitsiz.
            preview = true;
            Build(pendingPreviewParent);
            pendingPreviewParent = null;
            return;
        }
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        Build(null);
        root.SetActive(false);
    }

    public void Show()
    {
        Refresh();
        card.gameObject.SetActive(true);
        root.SetActive(true);
        UITween.To(this, "in", 0f, 1f, UITokens.DurMenu, t =>
        {
            card.anchoredPosition = new Vector2(PanelX - 40f * (1f - t), card.anchoredPosition.y);
            canvasGroup.alpha = t;
        });
        if (EventSystem.current != null && firstButton != null)
            EventSystem.current.SetSelectedGameObject(firstButton.gameObject);
    }

    public void Hide()
    {
        if (quitModal != null) { quitModal.Close(); quitModal = null; }
        if (root != null) root.SetActive(false);
        var settings = canvas != null ? canvas.GetComponentInChildren<TempoSettingsPanel>(false) : null;
        if (settings != null) settings.Close();
    }

    /// <summary>Ayarlar bu panelin ustunde acik mi (Esc onu kapatir, oyunu surdurmez).</summary>
    public bool IsSettingsOpen => canvas != null && canvas.GetComponentInChildren<TempoSettingsPanel>(false) != null;

    private CanvasGroup canvasGroup;

    // ------------------------------------------------------------ icerik

    private static bool InRun => SceneManager.GetActiveScene().name == "Gameplay" && RunManager.Instance != null;

    private void Refresh()
    {
        TempoBladeForm form = HeroFormState.Current;
        string formName = form == TempoBladeForm.Human ? "İnsan (Kırık Boynuz)" : form == TempoBladeForm.Demon ? "İblis (Kana Teslim)" : "Karma (seçilmedi)";
        HeartVariant variant = HeartHealthRules.VariantFor((int)form);
        Color formColor = form == TempoBladeForm.Human ? TempoUITheme.Ivory : form == TempoBladeForm.Demon ? TempoUITheme.BloodBright : TempoUITheme.Gold;

        string health = "—";
        var combat = FindAnyObjectByType<PlayerCombat>();
        if (combat != null) health = $"{Mathf.CeilToInt(combat.CurrentHealth)} / {Mathf.CeilToInt(combat.MaxHealth)}";

        var lines = new List<(Sprite icon, Color tint, string label, string value)>
        {
            (UIGlyphs.Get(UIGlyphs.Kind.Diamond), formColor, "Form", formName),
            (UIArtSlots.Get(UIArtSlots.HeartHud(variant)), Color.white, "Can", health),
        };
        if (InRun)
        {
            RunManager run = RunManager.Instance;
            lines.Add((UIGlyphs.Get(UIGlyphs.Kind.Ring), TempoUITheme.Gold, "Oda",
                $"{Mathf.Min(run.roomsCleared + 1, Mathf.Max(1, run.TotalRoomCount))} / {Mathf.Max(1, run.TotalRoomCount)}"));
            if (TempoManager.Instance != null)
                lines.Add((UIGlyphs.Get(UIGlyphs.Kind.Disc), TempoUITheme.VioletSoft, "Tempo",
                    $"T{(int)TempoManager.Instance.CurrentTier} · {Mathf.RoundToInt(TempoManager.Instance.tempo)}"));
        }

        for (int i = 0; i < infoRows.Count; i++)
        {
            bool on = i < lines.Count;
            infoRows[i].row.gameObject.SetActive(on);
            if (!on) continue;
            infoRows[i].icon.sprite = lines[i].icon;
            infoRows[i].icon.color = lines[i].tint;
            infoRows[i].icon.preserveAspect = true;
            infoRows[i].label.text = $"<color=#{ColorUtility.ToHtmlStringRGB(TempoUITheme.TextMuted)}>{lines[i].label}:</color>  {lines[i].value}";
        }
        Layout(lines.Count);
        hintKey.text = "Esc";
    }

    private void Layout(int infoCount)
    {
        float y = 218f + infoCount * 50f + 10f;
        TempoCanvasFactory.Place(ruleBottom, 52f, y, PanelW - 104f, 1.5f);
        y += 34f;
        TempoCanvasFactory.Place(buttons, 40f, y, PanelW - 80f, 4f * 66f + 3f * 14f);
        y += 4f * 66f + 3f * 14f + 44f;
        TempoCanvasFactory.Place(hint, 0f, y, PanelW, 30f);
        y += 30f + 52f;
        card.sizeDelta = new Vector2(PanelW, y);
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
                if (EventSystem.current != null && firstButton != null) EventSystem.current.SetSelectedGameObject(firstButton.gameObject);
            }
        });
        if (panel != null && controls) panel.ShowControlsTab();
    }

    private void QuitToMenu()
    {
        if (quitModal != null) return;
        bool run = InRun;
        quitModal = TempoModal.Show(new TempoModal.Spec
        {
            kind = ModalKind.Critical,
            title = run ? "Koşuyu bırak?" : "Ana menüye dön?",
            body = run
                ? "Bu koşu burada biter. Toplanan ganimet hesabına yatırılır; gün ilerlemez ve koşu istatistiğine sayılmaz."
                : "Hub'dan ana menüye dönülür.",
            confirm = run ? "Koşuyu bırak" : "Ana menü",
            cancel = "Vazgeç",
            onConfirm = _ =>
            {
                quitModal = null;
                Hide();
                PauseManager.Instance?.QuitToMainMenu();
            },
            onCancel = () =>
            {
                quitModal = null;
                if (EventSystem.current != null && firstButton != null) EventSystem.current.SetSelectedGameObject(firstButton.gameObject);
            }
        });
    }

    // ------------------------------------------------------------ kurulum

    private void Build(Transform previewParent)
    {
        canvas = previewParent != null ? previewParent.GetComponentInParent<Canvas>() : TempoCanvasFactory.Create("PauseCanvas", 200, transform);

        root = new GameObject("Root", typeof(RectTransform));
        root.transform.SetParent(previewParent != null ? previewParent : canvas.transform, false);
        TempoCanvasFactory.Stretch((RectTransform)root.transform);
        // Sahne gorunur kalir: sol tarafa dogru koyulasan ortu (panelin arkasi okunur, sag taraf Hub'i gosterir).
        var dim = root.AddComponent<Image>();
        dim.color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.38f);
        var shade = TempoCanvasFactory.Image(root.transform, "LeftShade", TempoCanvasFactory.WhiteSprite, TempoUITheme.WithAlpha(TempoUITheme.Black, 0.4f));
        shade.rectTransform.anchorMin = new Vector2(0f, 0f);
        shade.rectTransform.anchorMax = new Vector2(0f, 1f);
        shade.rectTransform.pivot = new Vector2(0f, 0.5f);
        shade.rectTransform.sizeDelta = new Vector2(PanelX * 2f + PanelW, 0f);
        shade.raycastTarget = false;

        frame = TempoFrame.Create(root.transform, "Card", FrameStyle.Main, FrameTone.Karma, true);
        card = (RectTransform)frame.transform;
        card.anchorMin = card.anchorMax = new Vector2(0f, 0.5f);
        card.pivot = new Vector2(0f, 0.5f);
        card.anchoredPosition = new Vector2(PanelX, 0f);
        canvasGroup = card.gameObject.AddComponent<CanvasGroup>();

        var eyebrow = TempoCanvasFactory.Text(card, TurkishCase.Upper("Oyun duraklatıldı"), TempoUITheme.FontRole.Title, 20f, TempoUITheme.Gold, TextAlignmentOptions.Center, "Eyebrow");
        eyebrow.characterSpacing = 4f;
        TempoCanvasFactory.Place(eyebrow.rectTransform, 0f, 64f, PanelW, 28f);
        float ew = eyebrow.GetPreferredValues().x;
        for (int s = -1; s <= 1; s += 2)
        {
            var line = TempoCanvasFactory.Image(card, "EyebrowRule", TempoCanvasFactory.WhiteSprite, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.55f));
            float x = s < 0 ? PanelW * 0.5f - ew * 0.5f - 58f : PanelW * 0.5f + ew * 0.5f + 14f;
            TempoCanvasFactory.Place(line.rectTransform, x, 78f, 44f, 1.5f);
        }
        var title = TempoCanvasFactory.Text(card, TurkishCase.Upper("Nefes al."), TempoUITheme.FontRole.Title, UITokens.TypeTitle, TempoUITheme.Ivory, TextAlignmentOptions.Center, "Title");
        TempoCanvasFactory.Place(title.rectTransform, 0f, 96f, PanelW, 78f);
        DiamondRule(card, 186f);

        for (int i = 0; i < 4; i++)
        {
            var row = TempoCanvasFactory.Rect("Info" + i, card);
            TempoCanvasFactory.Place(row, 80f, 218f + i * 50f, PanelW - 140f, 40f);
            var icon = TempoCanvasFactory.Image(row, "Icon", null, Color.white);
            TempoCanvasFactory.Place(icon.rectTransform, 0f, 2f, 36f, 36f);
            icon.raycastTarget = false;
            var label = TempoCanvasFactory.Text(row, "", TempoUITheme.FontRole.Text, UITokens.TypeBody, TempoUITheme.Ivory, TextAlignmentOptions.Left, "Label");
            label.richText = true;
            TempoCanvasFactory.Place(label.rectTransform, 54f, 4f, PanelW - 200f, 32f);
            infoRows.Add((row, icon, label));
        }
        ruleBottom = DiamondRule(card, 0f);

        buttons = TempoCanvasFactory.Rect("Buttons", card);
        string[] labels = { "Devam Et", "Ayarlar", "Kontroller", "Ana Menü" };
        Action[] actions = { Resume, () => OpenSettings(false), () => OpenSettings(true), QuitToMenu };
        for (int i = 0; i < labels.Length; i++)
        {
            var b = TempoWidgets.Button(buttons, labels[i], i == 0 ? ButtonKind.Primary : ButtonKind.Secondary, actions[i], PanelW - 80f, 66f);
            TempoCanvasFactory.Place((RectTransform)b.transform, 0f, i * 80f, PanelW - 80f, 66f);
            var l = b.GetComponent<TempoSelectableVisual>().Label;
            l.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title);
            l.fontSize = UITokens.TypeMenu - 2f;
            if (i == 0) firstButton = b;
        }

        hint = TempoCanvasFactory.Rect("Hint", card);
        var cap = TempoCanvasFactory.Image(hint, "KeyCap", TempoUITheme.RoundedFrame, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.8f));
        cap.type = Image.Type.Sliced;
        TempoCanvasFactory.Place(cap.rectTransform, PanelW * 0.5f - 96f, 0f, 52f, 30f);
        hintKey = TempoCanvasFactory.Text(cap.rectTransform, "Esc", TempoUITheme.FontRole.Text, UITokens.TypeHelper - 2f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "Key");
        TempoCanvasFactory.Stretch(hintKey.rectTransform);
        var hintText = TempoCanvasFactory.Text(hint, "·  Devam Et", TempoUITheme.FontRole.Text, UITokens.TypeHelper, TempoUITheme.TextMuted, TextAlignmentOptions.Left, "Text");
        TempoCanvasFactory.Place(hintText.rectTransform, PanelW * 0.5f - 34f, 2f, 200f, 26f);

        Layout(2);
    }

    private static RectTransform DiamondRule(RectTransform parent, float y)
    {
        var rule = TempoCanvasFactory.Rect("Rule", parent);
        TempoCanvasFactory.Place(rule, 52f, y, PanelW - 104f, 1.5f);
        var line = TempoCanvasFactory.Image(rule, "Line", TempoCanvasFactory.WhiteSprite, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.45f));
        TempoCanvasFactory.Stretch(line.rectTransform);
        line.raycastTarget = false;
        var d = TempoCanvasFactory.Image(rule, "Diamond", UIGlyphs.Get(UIGlyphs.Kind.Diamond), TempoUITheme.GoldBright);
        TempoCanvasFactory.Anchor(d.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 14f));
        d.raycastTarget = false;
        return rule;
    }

    /// <summary>Galeri/yakalama: paneli verilen tuvalde kurar ve Hub icerigiyle gosterir (duraklatma, Esc yok).</summary>
    public static TempoPausePanel BuildPreview(Transform parent)
    {
        var go = new GameObject("TempoPausePreview", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TempoCanvasFactory.Stretch((RectTransform)go.transform);
        pendingPreviewParent = go.transform;
        var p = go.AddComponent<TempoPausePanel>();
        pendingPreviewParent = null;
        if (p.root == null) { p.preview = true; p.Build(go.transform); } // editorde Awake calismaz
        p.Refresh();
        return p;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
