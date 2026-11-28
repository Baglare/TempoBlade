using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Savasin Yankilari: run sonu performans raporu paneli (belge 4.4). Calisma aninda kurulur, sahneye dokunmaz.
/// Akis: EconomyManager.OnRunEnded -> rapor kurulur ve saklanir; olum/zafer icin GameOverManager paneli acilinca
/// ayri bir tuvalle UZERINE cizilir (eski istatistik metni altta kalir; her sey ters giderse eski ekran aynen gorunur).
/// Terk edilen run'da ekran gosterilmez (ana menuye aninda donulur), yalniz rapor saklanir.
/// Eski panelin dugmeleri GameOverManager.RetryRun / GoToMainMenu uzerinden alt cubukta tekrar sunulur.
/// Tum animasyon unscaled zamanla calisir (oyun bu noktada duraklatilmis olabilir).
/// </summary>
public class SavasinYankilariPanel : MonoBehaviour
{
    /// <summary>Son kurulan rapor (Hub'da yeniden acmak icin); yoksa null.</summary>
    public static RunReportDoc LastReport { get; private set; }

    private static SavasinYankilariPanel instance;
    private static List<string> lootCache = new List<string>();

    private Canvas canvas;
    private CanvasGroup group;
    private ScrollRect scroll;
    private RectTransform content;
    private GameObject root;
    private readonly List<BarAnim> bars = new List<BarAnim>();
    private bool pendingShow;
    private float showTime;
    private float nextPoll;
    private float nextFind;
    private GameOverManager boundGameOver;

    private struct BarAnim { public RectTransform fill; public float target; }

    // ───────────────────────── yasam dongusu ─────────────────────────

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        LastReport = null;
        lootCache = new List<string>();
        EconomyManager.OnRunEnded -= HandleRunEnded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EconomyManager.OnRunEnded -= HandleRunEnded;
        EconomyManager.OnRunEnded += HandleRunEnded;
        EnsureInstance();
    }

    private static SavasinYankilariPanel EnsureInstance()
    {
        if (instance != null) return instance;
        GameObject go = new GameObject("SavasinYankilariPanel");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SavasinYankilariPanel>();
        return instance;
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (instance == this) instance = null;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Sahne degisti: rapor ekrani kapanir, bekleyen gosterim iptal olur.
        pendingShow = false;
        boundGameOver = null;
        Hide();
    }

    private static void HandleRunEnded(RunEndInfo info)
    {
        try
        {
            RunReportDoc doc = RunReportCollector.Collect(info, new List<string>(lootCache));
            if (doc == null) return;
            LastReport = doc;
            SavasinYankilariPanel p = EnsureInstance();
            // Terk edilen run ana menuye aninda doner; ekran yalniz olum ve zafer icin.
            p.pendingShow = !info.abandoned;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SavasinYankilari] Rapor kurulamadi, eski ekran kullanilacak: " + e.Message);
        }
    }

    /// <summary>Hub gibi sonraki bir ekran son raporu buradan yeniden acabilir (yalniz "Kapat" dugmesiyle).</summary>
    public static bool ShowLast()
    {
        if (LastReport == null) return false;
        SavasinYankilariPanel p = EnsureInstance();
        p.pendingShow = false;
        p.boundGameOver = null;
        return p.Show(LastReport, false);
    }

    private void Update()
    {
        // Run bitmeden once ganimet ozetini onbellekle: EndRun envanteri bosaltir, olaydan sonra okunamaz.
        bool ended = EconomyManager.Instance != null && EconomyManager.Instance.RunEndCommitted;
        if (!ended && Time.unscaledTime >= nextPoll)
        {
            nextPoll = Time.unscaledTime + 0.5f;
            try { lootCache = RunLootSummary.GetLines(); } catch (Exception) { }
        }

        if (pendingShow && Time.unscaledTime >= nextFind)
        {
            // GameOverManager'in paneli gorununce rapor uzerine binsin.
            nextFind = Time.unscaledTime + 0.2f;
            GameOverManager gom = FindAnyObjectByType<GameOverManager>();
            if (gom != null && gom.gameOverPanel != null && gom.gameOverPanel.activeInHierarchy && LastReport != null)
            {
                pendingShow = false;
                boundGameOver = gom;
                if (!Show(LastReport, true)) boundGameOver = null; // kurulamadi: eski ekran kalir
            }
        }

        if (root != null && root.activeSelf) Animate();
    }

    // ───────────────────────── gosterim ─────────────────────────

    public void Hide()
    {
        if (root != null) root.SetActive(false);
    }

    private bool Show(RunReportDoc doc, bool runEnd)
    {
        try
        {
            Teardown();
            Build(doc, runEnd);
            showTime = Time.unscaledTime;
            group.alpha = 0f;
            scroll.verticalNormalizedPosition = 1f;
            root.SetActive(true);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SavasinYankilari] Panel kurulamadi, eski ekran kullanilacak: " + e.Message);
            Teardown();
            return false;
        }
    }

    private void Teardown()
    {
        if (canvas != null) Destroy(canvas.gameObject);
        canvas = null; root = null; group = null; scroll = null; content = null;
        bars.Clear();
    }

    private void Animate()
    {
        float t = Time.unscaledTime - showTime;
        if (group != null) group.alpha = Mathf.Clamp01(t / 0.35f);
        float k = Mathf.Clamp01((t - 0.25f) / 0.9f);
        k = 1f - (1f - k) * (1f - k) * (1f - k);
        for (int i = 0; i < bars.Count; i++)
            if (bars[i].fill != null) bars[i].fill.anchorMax = new Vector2(bars[i].target * k, 1f);

        // Klavye ile kaydirma (fare tekerlegini ScrollRect kendisi isler).
        if (scroll != null && Keyboard.current != null && !float.IsNaN(Time.unscaledDeltaTime))
        {
            float dir = 0f;
            if (Keyboard.current.downArrowKey.isPressed) dir -= 1f;
            if (Keyboard.current.upArrowKey.isPressed) dir += 1f;
            if (Keyboard.current.pageDownKey.wasPressedThisFrame) dir -= 12f;
            if (Keyboard.current.pageUpKey.wasPressedThisFrame) dir += 12f;
            if (dir != 0f && content != null)
            {
                float range = Mathf.Max(1f, content.rect.height - ((RectTransform)scroll.transform).rect.height);
                scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + dir * 900f * Time.unscaledDeltaTime / range);
            }
        }
    }

    // ───────────────────────── renkler ─────────────────────────

    private static readonly Color Amber = TempoUITheme.Hex(0xF59E0B);
    private static readonly Color Mint = TempoUITheme.Hex(0x34D399);
    private static readonly Color Sky = TempoUITheme.Hex(0x93C5FD);
    private static readonly Color Orchid = TempoUITheme.Hex(0xE879F9);

    private static Color TreeColor(string treeId)
    {
        switch (treeId)
        {
            case SkillTreeIds.Dash: return TempoUITheme.Cyan;
            case SkillTreeIds.Parry: return TempoUITheme.VioletSoft;
            case SkillTreeIds.Cadence: return Mint;
            case SkillTreeIds.Overdrive: return Amber;
            case SkillTreeIds.Human: return Sky;
            case SkillTreeIds.Demon: return Orchid;
            default: return TempoUITheme.Cyan;
        }
    }

    private static Color ToneColor(RunReportRow r)
    {
        switch (r.tone)
        {
            case RunReportTone.Positive: return string.IsNullOrEmpty(r.treeId) ? TempoUITheme.Cyan : TreeColor(r.treeId);
            case RunReportTone.Loss: return TempoUITheme.Crimson;
            case RunReportTone.Muted: return TempoUITheme.TextDim;
            default: return TempoUITheme.TextBright;
        }
    }

    // ───────────────────────── kurulum ─────────────────────────

    private void Build(RunReportDoc doc, bool runEnd)
    {
        GameObject canvasGo = new GameObject("SavasinYankilariCanvas");
        canvasGo.transform.SetParent(transform, false);
        canvasGo.AddComponent<TempoThemeIgnore>();
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        int order = 180;
        if (boundGameOver != null && boundGameOver.gameOverPanel != null)
        {
            Canvas host = boundGameOver.gameOverPanel.GetComponentInParent<Canvas>();
            if (host != null) order = Mathf.Max(order, host.rootCanvas.sortingOrder + 1);
        }
        canvas.sortingOrder = order;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        group = canvasGo.AddComponent<CanvasGroup>();

        root = new GameObject("Root", typeof(RectTransform));
        root.transform.SetParent(canvasGo.transform, false);
        Stretch((RectTransform)root.transform);
        root.AddComponent<Image>().color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.94f);

        // Orta sutun
        RectTransform column = NewRect("Column", root.transform);
        column.anchorMin = new Vector2(0.5f, 0f);
        column.anchorMax = new Vector2(0.5f, 1f);
        column.pivot = new Vector2(0.5f, 0.5f);
        column.sizeDelta = new Vector2(1500f, -48f);
        VerticalLayoutGroup cv = column.gameObject.AddComponent<VerticalLayoutGroup>();
        cv.spacing = 14f;
        cv.childControlWidth = true; cv.childControlHeight = true;
        cv.childForceExpandWidth = true; cv.childForceExpandHeight = false;

        // Baslik
        TMP_Text eyebrow = Txt(column, "SAVAŞIN YANKILARI", 20f, TempoUITheme.FontRole.Body, TempoUITheme.Cyan, false);
        eyebrow.fontStyle = FontStyles.Bold;
        eyebrow.characterSpacing = 8f;
        Height(eyebrow.gameObject, 26f);
        TMP_Text title = Txt(column, doc.outcomeTitle, 70f, TempoUITheme.FontRole.Display,
            doc.outcomeTitle == "Düştün" ? TempoUITheme.Crimson : TempoUITheme.TextBright, false);
        Height(title.gameObject, 84f);

        // Kaydirma alani
        RectTransform scrollRect = NewRect("Scroll", column);
        scrollRect.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
        scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 60f;
        RectTransform viewport = NewRect("Viewport", scrollRect);
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        content = NewRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = new Vector2(0f, 0f);
        content.offsetMax = new Vector2(0f, 0f);
        VerticalLayoutGroup v = content.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 16f;
        v.padding = new RectOffset(0, 0, 4, 24);
        v.childControlWidth = true; v.childControlHeight = true;
        v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport;
        scroll.content = content;

        BuildHeaderCard(doc);
        if (!doc.hasAnyXp) BuildNoteCard(doc.noXpLine);
        for (int i = 0; i < doc.trees.Count; i++) BuildTreeCard(doc.trees[i]);
        for (int i = 0; i < doc.sections.Count; i++) BuildSection(doc.sections[i]);

        // Alt cubuk
        TMP_Text hint = Txt(column, "Fare tekerleği veya ↑ ↓ ile kaydır", 18f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim, false);
        hint.alignment = TextAlignmentOptions.Center;
        Height(hint.gameObject, 24f);

        RectTransform bar = NewRect("Buttons", column);
        HorizontalLayoutGroup h = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 16f;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = true; h.childControlHeight = true;
        h.childForceExpandWidth = false; h.childForceExpandHeight = false;
        Height(bar.gameObject, 62f);

        GameOverManager gom = boundGameOver;
        if (runEnd && gom != null)
        {
            Button first = MakeButton(bar, "Hub'a dön", TempoButtonFX.Variant.Accent, delegate { gom.RetryRun(); });
            MakeButton(bar, "Ana menü", TempoButtonFX.Variant.Solid, delegate { gom.GoToMainMenu(); });
            MakeButton(bar, "Eski özeti göster", TempoButtonFX.Variant.Solid, Hide);
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(first.gameObject);
        }
        else
        {
            Button close = MakeButton(bar, "Kapat", TempoButtonFX.Variant.Accent, Hide);
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(close.gameObject);
        }
    }

    private RectTransform NewCard(string name, Color accent)
    {
        RectTransform card = NewRect(name, content);
        Image bg = card.gameObject.AddComponent<Image>();
        bg.sprite = TempoUITheme.RoundedBox;
        bg.type = Image.Type.Sliced;
        bg.color = TempoUITheme.PanelHigh;
        bg.raycastTarget = false;
        VerticalLayoutGroup vg = card.gameObject.AddComponent<VerticalLayoutGroup>();
        vg.padding = new RectOffset(32, 32, 22, 24);
        vg.spacing = 8f;
        vg.childControlWidth = true; vg.childControlHeight = true;
        vg.childForceExpandWidth = true; vg.childForceExpandHeight = false;
        // Ince renkli ust serit
        RectTransform strip = NewRect("Accent", card);
        strip.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        strip.anchorMin = new Vector2(0f, 1f); strip.anchorMax = new Vector2(1f, 1f);
        strip.pivot = new Vector2(0.5f, 1f);
        strip.sizeDelta = new Vector2(-24f, 3f);
        strip.anchoredPosition = new Vector2(0f, -1f);
        Image si = strip.gameObject.AddComponent<Image>();
        si.color = TempoUITheme.WithAlpha(accent, 0.85f);
        si.raycastTarget = false;
        return card;
    }

    private void BuildHeaderCard(RunReportDoc doc)
    {
        RectTransform card = NewCard("Ozet", TempoUITheme.Violet);
        for (int i = 0; i < doc.headerRows.Count; i++) AddRow(card, doc.headerRows[i]);
        string loot = doc.lootLines.Count > 0 ? "Ganimet: " + string.Join(", ", doc.lootLines) : "Ganimet: bu run'da eşya toplanmadı";
        TMP_Text t = Txt(card, loot, 24f, TempoUITheme.FontRole.Body, doc.lootLines.Count > 0 ? TempoUITheme.Text : TempoUITheme.TextDim, true);
        t.richText = false;
    }

    private void BuildNoteCard(string line)
    {
        RectTransform card = NewCard("XpYok", TempoUITheme.Locked);
        Txt(card, line, 24f, TempoUITheme.FontRole.Body, TempoUITheme.TextMuted, true);
    }

    private void BuildTreeCard(RunReportTreeCard c)
    {
        Color col = TreeColor(c.treeId);
        RectTransform card = NewCard("Agac_" + c.treeId, col);
        TMP_Text name = Txt(card, c.name, 34f, TempoUITheme.FontRole.Display, col, false);
        name.fontStyle = FontStyles.Bold;
        name.characterSpacing = 3f;
        Height(name.gameObject, 44f);

        if (!string.IsNullOrEmpty(c.barLabel))
        {
            RectTransform barBg = NewRect("Bar", card);
            Image bgImg = barBg.gameObject.AddComponent<Image>();
            bgImg.color = TempoUITheme.Line;
            bgImg.raycastTarget = false;
            Height(barBg.gameObject, 14f);
            RectTransform fill = NewRect("Fill", barBg);
            fill.anchorMin = new Vector2(0f, 0f);
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            Image fi = fill.gameObject.AddComponent<Image>();
            fi.color = col;
            fi.raycastTarget = false;
            bars.Add(new BarAnim { fill = fill, target = Mathf.Clamp01(c.barFraction) });
            TMP_Text bl = Txt(card, c.barLabel, 20f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim, false);
            bl.alignment = TextAlignmentOptions.Right;
            Height(bl.gameObject, 26f);
        }

        for (int i = 0; i < c.rows.Count; i++) AddRow(card, c.rows[i]);
        for (int i = 0; i < c.notes.Count; i++)
            Txt(card, c.notes[i], 22f, TempoUITheme.FontRole.Body, col, true);
    }

    private void BuildSection(RunReportSection s)
    {
        RectTransform card = NewCard("Bolum_" + s.id, TempoUITheme.VioletSoft);
        TMP_Text title = Txt(card, s.title, 30f, TempoUITheme.FontRole.Heading, TempoUITheme.VioletSoft, false);
        title.fontStyle = FontStyles.Bold; // buyuk harfe cevirme yok (Turkce i/İ sorunu)
        title.characterSpacing = 2f;
        Height(title.gameObject, 40f);
        for (int i = 0; i < s.rows.Count; i++) AddRow(card, s.rows[i]);
        for (int i = 0; i < s.lines.Count; i++)
            Txt(card, s.lines[i], 24f, TempoUITheme.FontRole.Body, TempoUITheme.Text, true);
    }

    /// <summary>Etiket solda, sayi sagda hizali; not varsa altinda soluk metin. Yon/renk disinda isaret de metinde.</summary>
    private void AddRow(RectTransform parent, RunReportRow r)
    {
        RectTransform rowRect = NewRect("Row", parent);
        HorizontalLayoutGroup hg = rowRect.gameObject.AddComponent<HorizontalLayoutGroup>();
        hg.spacing = 20f;
        hg.childControlWidth = true; hg.childControlHeight = true;
        hg.childForceExpandWidth = false; hg.childForceExpandHeight = false;
        hg.childAlignment = TextAnchor.MiddleLeft;
        Height(rowRect.gameObject, 34f);

        TMP_Text label = Txt(rowRect, r.label, 24f, TempoUITheme.FontRole.Body, TempoUITheme.TextMuted, false);
        label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        label.textWrappingMode = TextWrappingModes.Normal;
        TMP_Text value = Txt(rowRect, r.value, 26f, TempoUITheme.FontRole.Body, ToneColor(r), false);
        value.fontStyle = FontStyles.Bold;
        value.alignment = TextAlignmentOptions.Right;
        LayoutElement le = value.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 300f; le.minWidth = 300f;

        if (!string.IsNullOrEmpty(r.note))
        {
            TMP_Text note = Txt(parent, r.note, 21f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim, true);
            note.margin = new Vector4(20f, 0f, 20f, 6f);
        }
    }

    // ───────────────────────── ui yardimcilari ─────────────────────────

    private Button MakeButton(RectTransform parent, string label, TempoButtonFX.Variant variant, Action onClick)
    {
        RectTransform rect = NewRect(label + "Button", parent);
        rect.gameObject.AddComponent<Image>();
        Button button = rect.gameObject.AddComponent<Button>();
        TMP_Text text = Txt(rect, label, 24f, TempoUITheme.FontRole.Heading, TempoUITheme.TextBright, false);
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        Stretch(text.rectTransform);
        button.onClick.AddListener(delegate { onClick(); });
        TempoButtonFX.Apply(button, variant);
        LayoutElement le = rect.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 340f; le.preferredHeight = 58f; le.minHeight = 58f;
        return button;
    }

    private static TMP_Text Txt(Transform parent, string content, float size, TempoUITheme.FontRole role, Color color, bool wrap)
    {
        RectTransform rect = NewRect("Text", parent);
        TextMeshProUGUI tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = content;
        tmp.fontSize = size;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        TempoUITheme.StyleText(tmp, role, color);
        return tmp;
    }

    private static void Height(GameObject go, float h)
    {
        LayoutElement le = go.GetComponent<LayoutElement>();
        if (le == null) le = go.AddComponent<LayoutElement>();
        le.preferredHeight = h;
        le.minHeight = h;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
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
