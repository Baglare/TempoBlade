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
/// Ana menu kritik onay modaliyla (varsayilan Vazgec) sorulur.
/// Savasta (UI-04, R09) ayni eylemler uc plakali sahnede durur: Mevcut Kosu, Muhurdar Armaganlari ve Olgunluk. Yalniz okur:
/// acilisi odul, ses ya da bildirim uretmez.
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

    // Savas duraklatmasi: her acilista gercek kosu verisinden kurulur.
    private RectTransform runView, boonDetail;
    private CanvasGroup runGroup;
    private Button runFirst;
    private readonly List<(BoonId id, TempoFrame frame, Color tint)> boonCards = new List<(BoonId, TempoFrame, Color)>();

    /// <summary>Kabul denetimi: savas duruslu gorunum ve secili armagan.</summary>
    public RectTransform RunView => runView != null && runView.gameObject.activeSelf ? runView : null;
    public BoonId? SelectedBoon { get; private set; }

    private Button FirstButton => runView != null && runView.gameObject.activeSelf ? runFirst : firstButton;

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
        ShowContent();
        root.SetActive(true);
        UITween.To(this, "in", 0f, 1f, UITokens.DurMenu, t =>
        {
            card.anchoredPosition = new Vector2(PanelX - 40f * (1f - t), card.anchoredPosition.y);
            canvasGroup.alpha = t;
            if (runGroup != null) runGroup.alpha = t;
        });
        Focus();
    }

    private void Focus()
    {
        if (EventSystem.current != null && FirstButton != null) EventSystem.current.SetSelectedGameObject(FirstButton.gameObject);
    }

    /// <summary>Hub'da dar panel, savasta uc plaka.</summary>
    private void ShowContent()
    {
        bool run = InRun && !preview;
        Refresh();
        card.gameObject.SetActive(!run);
        if (run) BuildRun();
        else if (runView != null) runView.gameObject.SetActive(false);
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

    // ------------------------------------------------------------ savas duraklatmasi

    private void BuildRun()
    {
        BoonId? keep = SelectedBoon;
        if (runView != null) { runView.gameObject.SetActive(false); Destroy(runView.gameObject); }
        runView = TempoCanvasFactory.Rect("RunView", root.transform);
        TempoCanvasFactory.Stretch(runView);
        runGroup = runView.gameObject.AddComponent<CanvasGroup>();
        Image shade = TempoCanvasFactory.Image(runView, "Shade", null, TempoUITheme.WithAlpha(TempoUITheme.Hex(0x0A0712), 0.72f));
        TempoCanvasFactory.Stretch(shade.rectTransform);
        RectTransform stage = KosuKit.Stage(runView);
        KosuKit.Header(stage, "Savaş", "NEFES AL.");
        BuildRunPlate(stage);
        BuildBoonPlate(stage, keep);
        BuildMaturityPlate(stage);
        KosuKit.KeyHint(stage, "Esc", "Devam Et", 88f, 1000f);
    }

    private void BuildRunPlate(RectTransform stage)
    {
        RectTransform p = KosuKit.Plate(stage, "RunPlate", 88f, 192f, 400f, 768f);
        KosuKit.Section(p, "Mevcut koşu", 0f, 44f, 400f);
        TempoBladeForm form = HeroFormState.Current;
        RunManager run = RunManager.Instance;
        var combat = FindAnyObjectByType<PlayerCombat>();
        var rows = new List<(string, string, Color)>
        {
            ("Oda", $"{Mathf.Min(run.roomsCleared + 1, Mathf.Max(1, run.TotalRoomCount))} / {Mathf.Max(1, run.TotalRoomCount)}", TempoUITheme.Ivory),
            ("Form", form == TempoBladeForm.Human ? "İnsan" : form == TempoBladeForm.Demon ? "İblis" : "Karma",
                form == TempoBladeForm.Demon ? TempoUITheme.BloodBright : TempoUITheme.Ivory),
            ("Tempo", TempoManager.Instance != null ? $"T{(int)TempoManager.Instance.CurrentTier} · {Mathf.RoundToInt(TempoManager.Instance.tempo)}" : "—", TempoUITheme.VioletSoft),
            ("Can", combat != null ? $"{Mathf.CeilToInt(combat.CurrentHealth)} / {Mathf.CeilToInt(combat.MaxHealth)}" : "—", TempoUITheme.Ivory),
        };
        for (int i = 0; i < rows.Count; i++) KosuKit.Pair(p, rows[i].Item1, rows[i].Item2, 54f, 118f + i * 56f, 292f, 23f, rows[i].Item3);
        KosuKit.Hair(p, 54f, 352f, 292f);
        string[] labels = { "Devam Et", "Ayarlar", "Kontroller", "Ana Menü" };
        Action[] actions = { Resume, () => OpenSettings(false), () => OpenSettings(true), QuitToMenu };
        for (int i = 0; i < labels.Length; i++)
        {
            Button b = KosuKit.Act(p, labels[i], i == 0 ? ButtonKind.Primary : ButtonKind.Secondary, 46f, 380f + i * 84f, 308f, 66f, actions[i]);
            if (i == 0) runFirst = b;
        }
    }

    private void BuildBoonPlate(RectTransform stage, BoonId? keep)
    {
        RectTransform p = KosuKit.Plate(stage, "BoonPlate", 502f, 192f, 828f, 768f);
        KosuKit.Section(p, "Mühürdar armağanları", 0f, 44f, 828f);
        boonCards.Clear();
        SelectedBoon = null;
        boonDetail = TempoCanvasFactory.Rect("Detail", p);
        TempoCanvasFactory.Place(boonDetail, 420f, 110f, 380f, 620f);
        if (SealBoonRun.Owned.Count == 0)
        {
            KosuKit.Pic(p, SealSigils.Seal(), 354f, 250f, 120f, 120f, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.35f));
            KosuKit.Text(p, "Bu koşuda henüz bir Mühürdar armağanın yok.\nMühür kapısını seçip sonraki odayı temizlediğinde armağan burada görünür.",
                124f, 400f, 580f, 110f, 22f, KosuKit.Soft, TextAlignmentOptions.Top);
            return;
        }
        RectTransform list = KosuKit.Scroll(p, "BoonList", 34f, 110f, 366f, 620f, 14f, out _);
        BoonId? first = null;
        foreach (KeyValuePair<BoonId, BoonRarity> pair in SealBoonRun.Owned)
        {
            BoonDef b = SealBoonCatalog.Get(pair.Key);
            if (b == null) continue;
            if (first == null || (keep.HasValue && keep.Value == b.id)) first = b.id;
            Color tint = SealBoonCatalog.KeeperColors[(int)b.keeper];
            RectTransform row = KosuKit.Row(list, "Boon_" + b.id, 128f);
            TempoFrame f = TempoFrame.Create(row, "Frame", FrameStyle.Sub, FrameTone.Default, false);
            TempoCanvasFactory.Stretch((RectTransform)f.transform);
            KosuKit.Pic(row, KosuKit.BoonArt(b.id), 12f, 12f, 104f, 104f);
            KosuKit.Name(row, b.name, 126f, 18f, 228f, 25f, TempoUITheme.Ivory);
            KosuKit.Text(row, Keepers(b), 126f, 54f, 228f, 26f, 18f, tint);
            KosuKit.Text(row, SealBoonCatalog.RarityLabel(b, pair.Value), 126f, 82f, 228f, 26f, 17f, KosuKit.Soft);
            var hit = row.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.004f);
            Button btn = row.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            BoonId id = b.id;
            btn.onClick.AddListener(() => SelectBoon(id));
            boonCards.Add((id, f, tint));
        }
        if (first.HasValue) SelectBoon(first.Value);
    }

    private static string Keepers(BoonDef b) => b.IsTwin
        ? SealBoonCatalog.KeeperNames[(int)b.keeper] + " + " + SealBoonCatalog.KeeperNames[(int)b.partner]
        : SealBoonCatalog.KeeperNames[(int)b.keeper];

    public void SelectBoon(BoonId id)
    {
        BoonDef b = SealBoonCatalog.Get(id);
        if (b == null || boonDetail == null || !SealBoonRun.Owned.TryGetValue(id, out BoonRarity rarity)) return;
        SelectedBoon = id;
        foreach ((BoonId card, TempoFrame f, Color tint) in boonCards)
            KosuKit.Tint(f, card == id ? tint : TempoUITheme.Hex(0x5A4A66), card == id ? 0.4f : 0f);
        KosuKit.Clear(boonDetail);
        Color c = SealBoonCatalog.KeeperColors[(int)b.keeper];
        KosuKit.Pic(boonDetail, KosuKit.BoonArt(id), 62f, 0f, 256f, 256f);
        KosuKit.Name(boonDetail, b.name, 0f, 268f, 380f, 38f, TempoUITheme.Ivory, TextAlignmentOptions.Center);
        KosuKit.Text(boonDetail, Keepers(b) + " · " + SealBoonCatalog.RarityLabel(b, rarity), 0f, 326f, 380f, 28f, 20f, c, TextAlignmentOptions.Top);
        KosuKit.Hair(boonDetail, 40f, 366f, 300f);
        RectTransform text = KosuKit.Scroll(boonDetail, "Effect", 0f, 382f, 380f, 238f, 0f, out _);
        TextMeshProUGUI t = TempoCanvasFactory.Text(text, SealBoonCatalog.Describe(b, rarity), TempoUITheme.FontRole.Text, 21f, TempoUITheme.Ivory, TextAlignmentOptions.Top, "Text");
        t.richText = true;
        t.textWrappingMode = TextWrappingModes.Normal;
    }

    private static void BuildMaturityPlate(RectTransform stage)
    {
        RectTransform p = KosuKit.Plate(stage, "MaturityPlate", 1344f, 192f, 488f, 768f);
        KosuKit.Section(p, "Olgunluk", 0f, 44f, 488f);
        for (int k = 0; k < 4; k++)
        {
            float y = 112f + k * 124f;
            int n = SealBoonRun.Maturity((Sealkeeper)k), max = SealBoonRun.MaxMaturity;
            KosuKit.Pic(p, KosuKit.Crest(k), 38f, y, 106f, 106f);
            KosuKit.Name(p, SealBoonCatalog.KeeperNames[k], 164f, y + 14f, 290f, 26f, TempoUITheme.Ivory);
            KosuKit.Diamonds(p, 166f, y + 62f, max, n, 24f, 16f);
            KosuKit.Text(p, n + " / " + max, 344f, y + 60f, 106f, 28f, 21f, KosuKit.Soft, TextAlignmentOptions.MidlineRight);
        }
        KosuKit.Hair(p, 54f, 622f, 380f);
        KosuKit.Text(p, "Seçmediğin teklifler ilgili Mühürdarın Olgunluğunu artırır.", 54f, 642f, 380f, 64f, 20f, KosuKit.Soft);
    }

    // ------------------------------------------------------------ eylemler

    private void Resume() => PauseManager.Instance?.ResumeGame();

    private void OpenSettings(bool controls)
    {
        card.gameObject.SetActive(false);
        if (runView != null) runView.gameObject.SetActive(false);
        var panel = TempoSettingsPanel.Open(canvas, () =>
        {
            if (root != null && root.activeSelf)
            {
                ShowContent();
                Focus();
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
                Focus();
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
