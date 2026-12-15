using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Savasin Yankilari: run sonu performans raporu paneli (belge 4.4). Calisma aninda kurulur, sahneye dokunmaz.
/// Olum ve zaferin TEK ekrani. Akis: GameOverManager run'i bitirir (EconomyManager.OnRunEnded -> rapor kurulur), sonra
/// ShowRunEnd cagirir. Rapor kurulamazsa ayni ekran ozetsiz acilir; dugmeler her durumda calisir (eski menuye donulmez).
/// Terk edilen run'da ekran gosterilmez (ana menuye aninda donulur).
/// UI-04 (R14): solda sabit zafer/yenilgi gorseli, sagda Genel Bakis, Gelisim ve Savas Analizi. Uc sekme bir kez kurulur;
/// sekme degistirmek yalniz gosterir: hesap, odul ya da kazanim animasyonu tekrarlanmaz.
/// Tum animasyon unscaled zamanla calisir (oyun bu noktada duraklatilmis olabilir).
/// </summary>
public class SavasinYankilariPanel : MonoBehaviour
{
    private static SavasinYankilariPanel instance;

    private Canvas canvas;
    private CanvasGroup group;
    private GameObject root;
    private readonly List<RectTransform> pages = new List<RectTransform>();
    private TempoWidgets.Tabs tabs;
    private RectTransform detail;
    private readonly List<(TempoFrame frame, RunReportTreeCard card)> seals = new List<(TempoFrame, RunReportTreeCard)>();
    private List<KeyValuePair<ItemInfo, int>> loot = new List<KeyValuePair<ItemInfo, int>>();
    private readonly List<BarAnim> bars = new List<BarAnim>();
    private RunReportDoc ready; // biten run'in raporu; gosterilince ya da sahne degisince birakilir
    private RunReportInput readyInput; // ayni raporun girdisi: ekran acilirken XP bolumu yenilenir (K34 D)
    private float showTime;
    private GameOverManager owner;

    /// <summary>Kabul denetimi: acik sekme ve sekme secimi (dugmeyle ayni yol).</summary>
    public static int Tab => instance != null && instance.tabs != null ? instance.tabs.Index : -1;
    public static void ShowTab(int i) { if (instance != null && instance.tabs != null) instance.tabs.Select(i); }

    private struct BarAnim { public RectTransform fill; public float target; }

    // ───────────────────────── yasam dongusu ─────────────────────────

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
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
        // Sahne degisti: rapor ekrani kapanir, gosterilmemis rapor birakilir.
        ready = null;
        readyInput = null;
        owner = null;
        Hide();
    }

    private static void HandleRunEnded(RunEndInfo info)
    {
        try
        {
            RunReportInput input = RunReportCollector.CollectInput(info, FinalLootLines());
            RunReportDoc doc = input != null ? RunReportBuilder.Build(input) : null;
            // Terk edilen run ana menuye aninda doner; ekran yalniz olum ve zafer icin.
            SavasinYankilariPanel p = EnsureInstance();
            p.ready = info.abandoned ? null : doc;
            p.readyInput = info.abandoned ? null : input;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SavasinYankilari] Rapor kurulamadi, ekran ozetsiz acilacak: " + e.Message);
        }
    }

    // Biten run'in ganimet satirlari. EconomyManager.EndRun run envanterini bosaltmadan hemen once kesin goruntuyu alir
    // (RunLootSnapshot); goruntu yeni run baslarken sifirlanir, onceki run'in ganimeti rapora sizmaz.
    private static List<string> FinalLootLines()
    {
        EconomyManager eco = EconomyManager.Instance;
        return eco != null ? RunLootSummary.GetLines(eco.RunLootSnapshot) : new List<string>();
    }

    /// <summary>Run sonu ekranini acar. Rapor yoksa ya da kurulamazsa ozetsiz acilir. Hicbiri kurulamazsa false.</summary>
    public static bool ShowRunEnd(GameOverManager owner, bool completed)
    {
        SavasinYankilariPanel p = EnsureInstance();
        RunReportDoc doc = p.ready;
        RunReportInput input = p.readyInput;
        p.ready = null;
        p.readyInput = null;
        p.owner = owner;
        // Kosuyu bitiren son dusmanin oldurme XP'si bitis cagrisindan sonra deftere girer: XP bolumu ekran acilirken
        // yenilenir. Yenileme basarisizsa bitiste kurulan rapor gosterilir.
        if (doc != null && input != null)
        {
            try
            {
                RunReportCollector.RefreshXp(input);
                doc = RunReportBuilder.Build(input) ?? doc;
            }
            catch (Exception e) { Debug.LogWarning("[SavasinYankilari] XP bolumu yenilenemedi: " + e.Message); }
        }
        // Rapor kurulduktan sonra dusen esya (odayi kapatan son dusmanin ganimeti) GameOverManager'in bu cagridan hemen
        // onceki EndRun'inda yatirilir ve goruntuye eklenir: satirlar ekran acilirken son goruntuyle yenilenir.
        if (doc != null)
        {
            try
            {
                doc.lootLines = FinalLootLines();
                EconomyManager eco = EconomyManager.Instance;
                p.loot = RunLootSummary.GetItems(eco != null ? eco.RunLootSnapshot : null);
            }
            catch (Exception e) { Debug.LogWarning("[SavasinYankilari] Ganimet satirlari yenilenemedi: " + e.Message); }
        }
        return doc != null && p.Show(doc) || p.Show(RunReportDoc.Unavailable(completed));
    }

    private void Update()
    {
        if (root != null && root.activeSelf) Animate();
    }

    // ───────────────────────── gosterim ─────────────────────────

    public void Hide()
    {
        if (root != null) root.SetActive(false);
    }

    private bool Show(RunReportDoc doc)
    {
        try
        {
            Teardown();
            Build(doc);
            showTime = Time.unscaledTime;
            group.alpha = 0f;
            root.SetActive(true);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SavasinYankilari] Panel kurulamadi: " + e.Message);
            Teardown();
            return false;
        }
    }

    private void Teardown()
    {
        if (canvas != null) Destroy(canvas.gameObject);
        canvas = null; root = null; group = null; tabs = null; detail = null;
        bars.Clear();
        pages.Clear();
        seals.Clear();
    }

    private void Animate()
    {
        float t = Time.unscaledTime - showTime;
        if (group != null) group.alpha = Mathf.Clamp01(t / 0.35f);
        float k = Mathf.Clamp01((t - 0.25f) / 0.9f);
        k = 1f - (1f - k) * (1f - k) * (1f - k);
        for (int i = 0; i < bars.Count; i++)
            if (bars[i].fill != null) bars[i].fill.anchorMax = new Vector2(bars[i].target * k, 1f);
    }

    // ───────────────────────── kurulum ─────────────────────────

    private const float ColX = 678f, ColW = 1108f;

    private void Build(RunReportDoc doc)
    {
        canvas = TempoCanvasFactory.Create("SavasinYankilariCanvas", 230, transform); // duraklatma (200), form (220) ve hikayenin (225) ustunde
        canvas.gameObject.AddComponent<TempoThemeIgnore>();
        group = canvas.gameObject.AddComponent<CanvasGroup>();
        root = TempoCanvasFactory.Rect("Root", canvas.transform).gameObject;
        TempoCanvasFactory.Stretch((RectTransform)root.transform);
        KosuKit.Ground(root.transform, "inventory", TempoUITheme.WithAlpha(doc.victory ? TempoUITheme.Hex(0x8A6A3A) : TempoUITheme.Hex(0x7A1E36), 0.5f));
        RectTransform stage = KosuKit.Stage(root.transform);

        // Kahraman: sol alta oturur, sekmeler arasinda yerinde kalir.
        string form = doc.unavailable ? FormTree() : doc.formTreeId;
        Image hero = KosuKit.Pic(stage, UIScreenArt.Get(YankiArtRules.Hero(doc.victory, form)), 0f, 64f, 690f, 1000f);
        hero.gameObject.name = "Hero";

        KosuKit.Title(stage, "Savaşın Yankıları", ColX, 46f, ColW, 48f, TempoUITheme.Ivory, TextAlignmentOptions.Center).characterSpacing = 4f;
        KosuKit.Title(stage, doc.unavailable ? doc.outcomeTitle : doc.victory ? "Zafer" : "Düştün.", ColX, 122f, ColW, 32f,
            doc.victory ? TempoUITheme.Gold : TempoUITheme.Crimson, TextAlignmentOptions.Center).characterSpacing = 6f;

        if (doc.unavailable)
        {
            RectTransform note = KosuKit.Plate(stage, "Ozetsiz", ColX + 154f, 380f, 800f, 220f);
            KosuKit.Text(note, doc.noXpLine, 60f, 70f, 680f, 90f, 24f, TempoUITheme.Ivory, TextAlignmentOptions.Center);
        }
        else
        {
            tabs = TempoWidgets.TabGroup(stage, new[] { "Genel Bakış", "Gelişim", "Savaş Analizi" }, 344f, 64f, 16f);
            TempoCanvasFactory.Place((RectTransform)tabs.items[0].transform.parent, ColX + 22f, 204f, 1064f, 64f);
            for (int i = 0; i < 3; i++)
            {
                RectTransform page = TempoCanvasFactory.Rect("Page" + i, stage);
                TempoCanvasFactory.Place(page, ColX, 300f, ColW, 600f);
                pages.Add(page);
            }
            BuildOverview(pages[0], doc);
            BuildProgress(pages[1], doc);
            BuildAnalysis(pages[2], doc);
            tabs.OnChanged += ShowPage;
            tabs.Select(0);
            ShowPage(0);
        }

        GameOverManager run = owner;
        KosuKit.Act(stage, "Hub'a Dön", ButtonKind.Primary, ColX + 226f, 938f, 318f, 66f, () => run.RetryRun());
        KosuKit.Act(stage, "Ana Menü", ButtonKind.Secondary, ColX + 566f, 938f, 318f, 66f, () => run.GoToMainMenu());
    }

    private static string FormTree()
    {
        TempoBladeForm f = HeroFormState.Current;
        return f == TempoBladeForm.Human ? SkillTreeIds.Human : f == TempoBladeForm.Demon ? SkillTreeIds.Demon : null;
    }

    private void ShowPage(int index)
    {
        for (int i = 0; i < pages.Count; i++) pages[i].gameObject.SetActive(i == index);
    }

    // ---------------------------------------------------------------- Genel Bakis

    private void BuildOverview(RectTransform p, RunReportDoc doc)
    {
        string[] labels = { "Temizlenen oda", "Kazanılan altın", "Net XP" };
        string[] values = { doc.roomsCleared.ToString(), doc.gold.ToString(), RunReportBuilder.Signed(doc.netXp) };
        for (int i = 0; i < 3; i++)
        {
            RectTransform s = KosuKit.Plate(p, "Stat" + i, i * 374f, 0f, 360f, 146f);
            KosuKit.Text(s, labels[i], 0f, 30f, 360f, 30f, 20f, KosuKit.Soft, TextAlignmentOptions.Top);
            KosuKit.Name(s, values[i], 0f, 66f, 360f, 38f, i == 2 && doc.netXp < 0 ? TempoUITheme.Crimson : TempoUITheme.Ivory, TextAlignmentOptions.Center);
        }

        int rows = Mathf.Max(1, (doc.trees.Count + 1) / 2);
        float h = (430f - 12f * (rows - 1)) / rows;
        for (int i = 0; i < doc.trees.Count; i++)
            SealCard(p, doc.trees[i], i % 2 * 374f, 160f + i / 2 * (h + 12f), 360f, h, h > 170f ? 92f : 78f);

        RectTransform box = KosuKit.Plate(p, "Kazanimlar", 748f, 160f, 360f, 430f);
        KosuKit.Section(box, "Kazanımlar", 0f, 36f, 360f, 20f);
        if (loot.Count == 0)
        {
            KosuKit.Text(box, "Bu koşuda eşya toplanmadı.", 34f, 180f, 292f, 60f, 20f, KosuKit.Soft, TextAlignmentOptions.Top);
            return;
        }
        RectTransform list = KosuKit.Scroll(box, "Liste", 26f, 82f, 308f, 322f, 8f, out _);
        foreach (KeyValuePair<ItemInfo, int> item in loot)
        {
            RectTransform row = KosuKit.Row(list, "Esya_" + item.Key.itemId, 72f);
            KosuKit.Pic(row, UIIconCatalog.Get(UIIconIds.Item(item.Key.itemId)), 4f, 2f, 68f, 68f);
            KosuKit.Text(row, RunLootSummary.Line(item), 86f, 4f, 218f, 64f, 20f, TempoUITheme.Ivory, TextAlignmentOptions.MidlineLeft).richText = false;
        }
    }

    private RectTransform SealCard(RectTransform p, RunReportTreeCard c, float x, float y, float w, float h, float icon)
    {
        RectTransform card = TempoCanvasFactory.Rect("Agac_" + c.treeId, p);
        TempoCanvasFactory.Place(card, x, y, w, h);
        TempoFrame f = TempoFrame.Create(card, "Frame", FrameStyle.Sub, FrameTone.Default, false);
        TempoCanvasFactory.Stretch((RectTransform)f.transform);
        bool bottomBar = h > 130f;
        float mid = bottomBar ? (h - 34f) * 0.5f : h * 0.5f;
        KosuKit.Pic(card, UIIconCatalog.Get(UIIconIds.Seal(c.treeId)), 16f, mid - icon * 0.5f, icon, icon);
        float tx = icon + 32f;
        KosuKit.Name(card, SkillTreeIds.TreeDisplayName(c.treeId), tx, mid - 34f, w - tx - (bottomBar ? 20f : 150f), 25f, TempoUITheme.Ivory);
        KosuKit.Text(card, RunReportBuilder.Signed(c.net) + " XP", tx, mid + 4f, 200f, 28f, 19f, c.net < 0 ? TempoUITheme.Crimson : c.net > 0 ? TempoUITheme.Gold : TempoUITheme.TextDim);
        if (bottomBar) Bar(card, 34f, h - 34f, w - 68f, c.barFraction);
        else Bar(card, w - 142f, mid - 3f, 112f, c.barFraction);
        return card;
    }

    private void Bar(Transform parent, float x, float y, float w, float fraction)
    {
        Image track = TempoCanvasFactory.Image(parent, "Bar", null, new Color(1f, 1f, 1f, 0.13f));
        TempoCanvasFactory.Place(track.rectTransform, x, y, w, 6f);
        Image fill = TempoCanvasFactory.Image(track.transform, "Fill", null, TempoUITheme.VioletSoft);
        TempoCanvasFactory.Stretch(fill.rectTransform);
        fill.rectTransform.anchorMax = new Vector2(0f, 1f);
        bars.Add(new BarAnim { fill = fill.rectTransform, target = Mathf.Clamp01(fraction) });
    }

    // ---------------------------------------------------------------- Gelisim

    private void BuildProgress(RectTransform p, RunReportDoc doc)
    {
        int best = 0;
        for (int i = 0; i < doc.trees.Count; i++)
        {
            RunReportTreeCard c = doc.trees[i];
            if (c.gained > doc.trees[best].gained) best = i;
            RectTransform card = SealCard(p, c, 0f, i * 119f, 462f, 108f, 80f);
            HitArea(card, () => SelectTree(c));
            seals.Add((card.GetComponentInChildren<TempoFrame>(), c));
        }
        RectTransform plate = KosuKit.Plate(p, "Detay", 478f, 0f, 630f, 590f);
        detail = TempoCanvasFactory.Rect("Icerik", plate);
        TempoCanvasFactory.Stretch(detail);
        RunReportSection sources = doc.Section("sources");
        if (sources != null)
        {
            // Kosu geneli: agaca bolunmus kaynak verisi yoktur, bu yuzden acikca boyle etiketlenir.
            KosuKit.Hair(plate, 50f, 454f, 530f, 0.35f);
            KosuKit.Section(plate, "Koşu genelinde XP kaynakları", 0f, 466f, 630f, 16f);
            if (sources.rows.Count == 0 && sources.lines.Count > 0)
                KosuKit.Text(plate, doc.hasAnyXp ? sources.lines[0] : doc.noXpLine, 50f, 502f, 530f, 62f, 16f, KosuKit.Soft, TextAlignmentOptions.Top);
            for (int i = 0; i < sources.rows.Count; i++)
                Small(plate, sources.rows[i].label, sources.rows[i].value, 50f + i % 2 * 275f, 498f + i / 2 * 26f, 255f, TempoUITheme.Gold);
        }
        if (doc.trees.Count > 0) SelectTree(doc.trees[best]);
    }

    /// <summary>Gorunmez tiklama alani (satir ve kart secimi).</summary>
    private static void HitArea(RectTransform rect, Action onClick)
    {
        var hit = rect.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0.004f);
        var b = rect.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => onClick());
    }

    /// <summary>Dar sutun: carpisma satirinin uzun aciklamasi kisalir, sayilar ayni sirada.</summary>
    private static string ShortLabel(string label) => label.Replace("(kazanılan / berabere / kaybedilen)", "(kazanç / eşit / kayıp)");

    private static void Small(Transform p, string label, string value, float x, float y, float w, Color color)
    {
        TextMeshProUGUI v = KosuKit.Text(p, value, x, y, w, 26f, 17f, color, TextAlignmentOptions.MidlineRight);
        float vw = v.GetPreferredValues(value).x + 12f;
        TextMeshProUGUI l = KosuKit.Text(p, label, x, y, w - vw, 26f, 17f, KosuKit.Soft, TextAlignmentOptions.MidlineLeft);
        l.textWrappingMode = TextWrappingModes.NoWrap;
        l.enableAutoSizing = true;
        l.fontSizeMax = 17f;
        l.fontSizeMin = 12.5f;
    }

    private void SelectTree(RunReportTreeCard c)
    {
        foreach ((TempoFrame f, RunReportTreeCard card) in seals)
            KosuKit.Tint(f, card == c ? TempoUITheme.Gold : TempoUITheme.Hex(0x5A4A66), card == c ? 0.3f : 0f);
        KosuKit.Clear(detail);
        KosuKit.Pic(detail, UIIconCatalog.Get(UIIconIds.Seal(c.treeId)), 40f, 30f, 116f, 116f);
        KosuKit.Name(detail, c.name, 182f, 42f, 400f, 40f, TempoUITheme.Ivory);
        string level = !c.hasLevel ? "" : c.levelBefore == c.levelAfter ? "Seviye " + c.levelAfter : "Seviye " + c.levelBefore + " → " + c.levelAfter;
        KosuKit.Text(detail, level + (string.IsNullOrEmpty(c.barLabel) ? "" : "  ·  " + c.barLabel), 184f, 102f, 400f, 30f, 19f, KosuKit.Soft);
        Image track = TempoCanvasFactory.Image(detail, "Bar", null, new Color(1f, 1f, 1f, 0.13f));
        TempoCanvasFactory.Place(track.rectTransform, 50f, 160f, 530f, 8f);
        Image fill = TempoCanvasFactory.Image(track.transform, "Fill", null, TempoUITheme.Gold); // secimde kazanim animasyonu tekrarlanmaz
        TempoCanvasFactory.Stretch(fill.rectTransform);
        fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(c.barFraction), 1f);

        float y = 182f;
        void Line(string label, string value, Color color)
        {
            KosuKit.Pair(detail, label, value, 50f, y, 530f, 20f, color);
            y += 34f;
        }
        Line("Kazanılan XP", RunReportBuilder.Plus(c.gained), c.gained > 0 ? TempoUITheme.Gold : TempoUITheme.TextDim);
        Line("Nominal ceza", RunReportBuilder.Loss(c.nominalPenalty), KosuKit.Soft);
        Line("Engellenen ceza", c.PreventedLoss.ToString(), c.PreventedLoss > 0 ? TempoUITheme.VioletSoft : TempoUITheme.TextDim);
        Line("Gerçek kayıp", RunReportBuilder.Loss(c.actualLoss), c.actualLoss > 0 ? TempoUITheme.Crimson : TempoUITheme.TextDim);
        Line("Net XP", RunReportBuilder.Signed(c.net), c.net < 0 ? TempoUITheme.Crimson : TempoUITheme.Ivory);
        Line("Yeni perk puanı", c.newPoints > 0 ? "+" + c.newPoints : "0", c.newPoints > 0 ? TempoUITheme.Gold : TempoUITheme.TextDim);
        string note = c.notes.Count > 0 ? c.notes[0] : c.PreventedLoss > 0 ? "Engellenen ceza seviye korumasıdır; seviye içi ilerleme sıfırın altına inmez." : "";
        KosuKit.Text(detail, note, 50f, y + 4f, 530f, 52f, 17f, KosuKit.Soft);
    }

    // ---------------------------------------------------------------- Savas Analizi

    private static void BuildAnalysis(RectTransform p, RunReportDoc doc)
    {
        RectTransform style = KosuKit.Plate(p, "Tarz", 0f, 0f, 396f, 300f);
        KosuKit.Section(style, "Savaş tarzı", 0f, 30f, 396f, 18f);
        if (doc.styleKey != null)
        {
            KosuKit.Pic(style, UIScreenArt.Get(YankiArtRules.Style(doc.styleKey)), 128f, 62f, 140f, 140f).gameObject.name = "Emblem";
            KosuKit.Name(style, RunReportBuilder.ArchetypeName(doc.styleKey), 0f, 206f, 396f, 28f, TempoUITheme.Ivory, TextAlignmentOptions.Center);
            KosuKit.Text(style, doc.secondStyleKey != null ? "İkinci yön: " + RunReportBuilder.ArchetypeName(doc.secondStyleKey) : "", 0f, 250f, 396f, 28f, 18f, KosuKit.Soft, TextAlignmentOptions.Top);
        }
        else
            KosuKit.Text(style, doc.Section("style") != null ? "Belirgin bir savaş tarzı oluşmadı; farklı yöntemleri dengeli kullandın." : "Tarz okumak için yeterli örnek yok.",
                40f, 110f, 316f, 110f, 20f, KosuKit.Soft, TextAlignmentOptions.Center);

        RectTransform acts = KosuKit.Plate(p, "Eylemler", 410f, 0f, 698f, 300f);
        KosuKit.Section(acts, "Temel eylemler", 0f, 30f, 698f, 18f);
        RunReportSection stats = doc.Section("stats");
        if (stats != null)
        {
            int half = (stats.rows.Count + 1) / 2;
            float step = Mathf.Min(30f, 216f / Mathf.Max(1, half));
            for (int i = 0; i < stats.rows.Count; i++)
                Small(acts, ShortLabel(stats.rows[i].label), stats.rows[i].value, i < half ? 38f : 366f, 64f + i % half * step, 294f,
                    stats.rows[i].tone == RunReportTone.Muted ? TempoUITheme.TextDim : TempoUITheme.Ivory);
        }

        RectTransform box = KosuKit.Plate(p, "Hatalar", 0f, 314f, 1108f, 278f);
        KosuKit.Section(box, "Nereden başlamalı?", 0f, 28f, 560f, 18f);
        if (doc.mistakes.Count == 0)
        {
            KosuKit.Text(box, "Bu koşuda kayıtlı bir hata yok.", 40f, 130f, 480f, 40f, 21f, KosuKit.Soft, TextAlignmentOptions.Center);
            return;
        }
        Image paper = TempoCanvasFactory.Image(box, "Ogut", UIScreenArt.Get("p35_page"), Color.white);
        paper.type = Image.Type.Sliced;
        paper.pixelsPerUnitMultiplier = 2.4f; // kucuk parsomen: kenar sanati da kuculur
        TempoCanvasFactory.Place(paper.rectTransform, 580f, 24f, 500f, 232f);
        TextMeshProUGUI advice = KosuKit.Text(paper.transform, "", 52f, 40f, 340f, 150f, 19f, TempoUITheme.Hex(0x2B1A12), TextAlignmentOptions.MidlineLeft);
        advice.enableAutoSizing = true;
        advice.fontSizeMax = 19f;
        advice.fontSizeMin = 14f;
        KosuKit.Pic(paper.transform, UIScreenArt.Get("p35_quill"), 392f, 108f, 104f, 112f);
        var glows = new List<Image>();
        for (int i = 0; i < doc.mistakes.Count; i++)
        {
            RunReportMistake m = doc.mistakes[i];
            int index = i;
            RectTransform row = TempoCanvasFactory.Rect("Hata_" + m.kind, box);
            TempoCanvasFactory.Place(row, 32f, 64f + i * 39f, 528f, 36f);
            Image glow = TempoCanvasFactory.Image(row, "Secim", UIGradients.Horizontal, TempoUITheme.WithAlpha(TempoUITheme.VioletSoft, 0.25f));
            TempoCanvasFactory.Stretch(glow.rectTransform);
            glows.Add(glow);
            KosuKit.Pic(row, KosuKit.Art(YankiArtRules.Mistake(m.kind)), 6f, 3f, 30f, 30f);
            Small(row, RunReportBuilder.LabelFor(m.kind), "", 46f, 5f, 296f, Color.white);
            Image track = TempoCanvasFactory.Image(row, "Siklik", null, new Color(1f, 1f, 1f, 0.1f));
            TempoCanvasFactory.Place(track.rectTransform, 342f, 16f, 96f, 5f);
            Image fill = TempoCanvasFactory.Image(track.transform, "Fill", null, TempoUITheme.Crimson);
            TempoCanvasFactory.Stretch(fill.rectTransform);
            fill.rectTransform.anchorMax = new Vector2(YankiArtRules.MistakeBar(m.count, doc.mistakes[0].count), 1f);
            KosuKit.Text(row, m.count + " kez", 440f, 5f, 80f, 26f, 18f, TempoUITheme.Crimson, TextAlignmentOptions.MidlineRight);
            HitArea(row, () => Pick(index));
        }
        void Pick(int i)
        {
            for (int g = 0; g < glows.Count; g++) glows[g].enabled = g == i;
            advice.text = RunReportBuilder.AdviceFor(doc.mistakes[i].kind);
        }
        Pick(0);
    }
}
