using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Defterin gorsel dili (kullanici secene kadar uc aday; tasarim: Docs/design/tempopedia.md).</summary>
public enum PediaStyle
{
    /// <summary>Nabiz: kilitli satir duz bir kalp cizgisi, her sayac adimi bir vurus. Sayfa basinda sayfanin kendi nabzi.</summary>
    Nabiz = 0,
    /// <summary>Kirik: kilitli satir sayfadaki kapali bir catlak; yasadikca acilir.</summary>
    Kirik = 1,
    /// <summary>Murekkep: kilitli satir bos murekkep noktalari; her adim bir nokta.</summary>
    Murekkep = 2,
}

/// <summary>
/// Ebe'nin Defteri (TempoPedia) penceresi. Calisma aninda kurulur; Hub'daki kursuden (HubInteractable.OpenTempoPedia) acilir,
/// ayni tus ya da Esc kapatir. Oyunu ModalUIManager ile durdurur (Hub'da da: tiklarken kilic savrulmasin).
/// Uc sutun: bolumler, sayfalar, sayfa. Yazilmamis satirlar iz olarak gorunur (PediaStyle); olum ipuclari yazilana kadar gorunmez.
/// Yeni kural yok: defter yalniz olani anlatir. "Dene" dugmesi pencereyi kapatip TempoPediaTrials'i baslatir.
/// </summary>
public class TempoPediaPanel : MonoBehaviour
{
    public const string ModalId = "tempopedia";

    private static TempoPediaPanel instance;

    /// <summary>Gorsel dil. Kullanici secimi gelene kadar Nabiz.</summary>
    public static PediaStyle Style { get; private set; } = PediaStyle.Nabiz;
    /// <summary>Hub disinda acilabilir mi (kullanici karari bekleniyor: varsayilan yalniz Hub).</summary>
    public static bool AllowOutsideHub;

    public static bool IsOpen => instance != null && instance.open;
    public static PediaCategory CurrentCategory => instance != null ? instance.category : PediaCategory.Dusmanlar;
    public static string CurrentPageId => instance != null && instance.page != null ? instance.page.id : null;
    public static GameObject Root => instance != null ? instance.root : null;
    /// <summary>Son cizimde sayfada gorunen yazili satir, iz ve dugme sayilari (test okur).</summary>
    public static int ShownLines => instance != null ? instance.shownLines : 0;
    public static int ShownTraces => instance != null ? instance.shownTraces : 0;
    public static string TrialButtonLabel => instance != null ? instance.trialLabel : null;

    private static readonly string[] CategoryNames = { "Düşmanlar", "Boss'lar", "Silahlar", "Mühürdarlar", "Mekanikler", "Dünya" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("TempoPediaPanel");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<TempoPediaPanel>();
    }

    // ---------------------------------------------------------------- dis yuz

    public static void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    /// <summary>Defteri acar; pageId verilirse o sayfada. Acilamiyorsa false (ana menu, baska pencere, Hub disi).</summary>
    public static bool Open(string pageId = null)
    {
        if (instance == null) Bootstrap();
        return instance.TryOpen(pageId);
    }

    public static void Close()
    {
        if (instance != null) instance.DoClose();
    }

    public static void SetStyle(PediaStyle s)
    {
        if (Style == s) return;
        Style = s;
        if (instance != null) instance.Rebuild();
    }

    public static void ShowCategory(PediaCategory c)
    {
        if (instance != null && instance.open) instance.SelectCategory(c, null);
    }

    public static void ShowPage(string pageId)
    {
        if (instance == null || !instance.open) return;
        PediaPage p = instance.Find(pageId);
        if (p != null) instance.SelectCategory(p.category, p);
    }

    // ---------------------------------------------------------------- durum

    private GameObject root;
    private RectTransform card, catColumn, listContent, pageContent;
    private ScrollRect listScroll, pageScroll;
    private TMP_Text headerNote;
    private bool open;
    private bool dirtyRead;
    private PediaCategory category = PediaCategory.Dusmanlar;
    private PediaPage page;
    private int shownLines, shownTraces;
    private string trialLabel;
    private List<PediaPage> weaponPages;
    private readonly List<PediaPage> scratchList = new List<PediaPage>();

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        SceneManager.activeSceneChanged += HandleScene;
        TempoPediaBook.Changed += HandleBookChanged;
    }

    private void OnDestroy()
    {
        SceneManager.activeSceneChanged -= HandleScene;
        TempoPediaBook.Changed -= HandleBookChanged;
        if (open) DoClose();
        if (instance == this) instance = null;
    }

    private void HandleScene(Scene from, Scene to)
    {
        if (open) DoClose();
    }

    private void HandleBookChanged()
    {
        if (open) Redraw();
    }

    private bool TryOpen(string pageId)
    {
        if (open)
        {
            if (pageId != null) ShowPage(pageId);
            return true;
        }
        string scene = SceneManager.GetActiveScene().name;
        if (scene == "MainMenu") return false;
        if (!TempoPediaBook.InHub && !AllowOutsideHub) return false;
        if (root == null) Build();
        if (ModalUIManager.Instance == null || !ModalUIManager.Instance.TryOpenModal(ModalId, root)) return false;
        open = true;
        root.SetActive(true);
        EscapeRouter.Push(this, DoClose);
        SyncWeaponFlags();
        PediaPage p = pageId != null ? Find(pageId) : null;
        if (p != null) category = p.category;
        SelectCategory(category, p ?? page);
        return true;
    }

    private void DoClose()
    {
        if (!open) return;
        open = false;
        if (root != null) root.SetActive(false);
        EscapeRouter.Pop(this);
        ModalUIManager.Release(ModalId);
        if (dirtyRead && SaveManager.Instance != null) SaveManager.Instance.Save();
        dirtyRead = false;
    }

    private void Rebuild()
    {
        bool wasOpen = open;
        string at = page != null ? page.id : null;
        if (wasOpen) DoClose();
        if (root != null) Destroy(root);
        root = null;
        if (wasOpen) TryOpen(at);
    }

    // ---------------------------------------------------------------- sayfa kaynaklari

    private static TempoPediaSaveState S => TempoPediaBook.State;
    private static PediaTuning T => TempoPediaBook.Tuning;

    /// <summary>Silah sayfalari silah listesinden calisma aninda kurulur (silah eklenince defter kendiliginden buyur).</summary>
    private List<PediaPage> WeaponPages()
    {
        if (weaponPages != null) return weaponPages;
        weaponPages = new List<PediaPage>();
        WeaponDatabase db = TempoPediaBook.Asset != null ? TempoPediaBook.Asset.weaponDatabase : null;
        if (db == null || db.weapons == null) return weaponPages;
        foreach (WeaponSO w in db.weapons)
        {
            if (w == null || string.IsNullOrEmpty(w.weaponName)) continue;
            var p = new PediaPage
            {
                id = "silah:" + w.weaponName,
                category = PediaCategory.Silahlar,
                title = w.DisplayName,
                subtitle = LootPopup.WeaponLabel(w.weaponType),
                openFlag = PediaRules.WeaponFlag(w.weaponName),
                weaponKey = w.weaponName,
            };
            if (!string.IsNullOrWhiteSpace(w.description))
                p.lines.Add(new PediaLine { gate = PediaGate.Open, voice = PediaVoice.Kayit, text = w.description.Trim() });
            p.lines.Add(new PediaLine
            {
                gate = PediaGate.Open, voice = PediaVoice.Kenar,
                text = "Çizelge bu silahın şimdiki hâlidir: Demirci'de dövdükçe büyür.",
            });
            weaponPages.Add(p);
        }
        return weaponPages;
    }

    /// <summary>Acik silahlar bayrak alir (oyun icinde acilan silah da defterde gorunur).</summary>
    private void SyncWeaponFlags()
    {
        SaveData d = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        if (d == null || d.unlockedWeapons == null) return;
        foreach (string w in d.unlockedWeapons)
            if (!string.IsNullOrEmpty(w)) S.SetFlag(PediaRules.WeaponFlag(w));
    }

    private List<PediaPage> PagesIn(PediaCategory c)
    {
        scratchList.Clear();
        foreach (PediaPage p in TempoPediaCatalog.Pages)
            if (p.category == c) scratchList.Add(p);
        if (c == PediaCategory.Silahlar) scratchList.AddRange(WeaponPages());
        return scratchList;
    }

    private PediaPage Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        PediaPage p = TempoPediaCatalog.Get(id);
        if (p != null) return p;
        foreach (PediaPage w in WeaponPages())
            if (w.id == id) return w;
        return null;
    }

    // ---------------------------------------------------------------- gezinme

    private void SelectCategory(PediaCategory c, PediaPage p)
    {
        category = c;
        List<PediaPage> list = PagesIn(c);
        if (p == null || p.category != c || !PediaRules.PageOpen(p, S))
        {
            p = null;
            // Okunmamis yazisi olan ilk sayfa, yoksa ilk acik sayfa.
            foreach (PediaPage q in list)
                if (PediaRules.PageOpen(q, S) && PediaRules.Unread(q, S, T) > 0) { p = q; break; }
            if (p == null)
                foreach (PediaPage q in list)
                    if (PediaRules.PageOpen(q, S)) { p = q; break; }
        }
        page = p;
        Redraw();
        if (listScroll != null) listScroll.verticalNormalizedPosition = 1f;
        if (pageScroll != null) pageScroll.verticalNormalizedPosition = 1f;
    }

    private void Redraw()
    {
        if (root == null) return;
        DrawPage(); // once sayfa: okunan satirlar isaretlenir, bolum ve liste rozetleri guncel cizilir
        DrawCategories();
        DrawList();
    }

    // ---------------------------------------------------------------- stil

    private struct Look
    {
        public Color card, accent, second, dimTrace, edge;
        public PediaTraceMode trace;
        public string motto;
    }

    private static Look CurrentLook()
    {
        switch (Style)
        {
            case PediaStyle.Kirik:
                return new Look
                {
                    card = TempoUITheme.Hex(0x070708), accent = TempoUITheme.Cyan, second = TempoUITheme.VioletSoft,
                    dimTrace = TempoUITheme.WithAlpha(TempoUITheme.Cyan, 0.14f), edge = TempoUITheme.WithAlpha(TempoUITheme.Cyan, 0.35f),
                    trace = PediaTraceMode.Crack, motto = "Sayfalar kapalı bir çatlak gibidir. Yaşadıkça açılır.",
                };
            case PediaStyle.Murekkep:
                return new Look
                {
                    card = TempoUITheme.Hex(0x15131A), accent = TempoUITheme.VioletSoft, second = TempoUITheme.Hex(0xE8DCC0),
                    dimTrace = TempoUITheme.WithAlpha(TempoUITheme.Hex(0xE8DCC0), 0.16f), edge = TempoUITheme.WithAlpha(TempoUITheme.Hex(0xE8DCC0), 0.25f),
                    trace = PediaTraceMode.Ink, motto = "Ebe her şeyi yazar. Mürekkep yavaş kurur.",
                };
            default:
                return new Look
                {
                    card = TempoUITheme.Hex(0x0C0B10), accent = TempoUITheme.Violet, second = TempoUITheme.Cyan,
                    dimTrace = TempoUITheme.WithAlpha(TempoUITheme.TextBright, 0.14f), edge = TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.45f),
                    trace = PediaTraceMode.Pulse, motto = "Her satır bir nabız. Yaşadıkça atar.",
                };
        }
    }

    // ---------------------------------------------------------------- kurulum

    private void Build()
    {
        Look look = CurrentLook();
        root = new GameObject("TempoPediaCanvas", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 195;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();

        RectTransform rootRt = (RectTransform)root.transform;
        Image dim = NewImage(rootRt, "Karartma", TempoUITheme.WithAlpha(TempoUITheme.Black, 0.86f));
        Stretch(dim.rectTransform);

        card = NewImage(rootRt, "Defter", look.card).rectTransform;
        card.GetComponent<Image>().sprite = TempoUITheme.RoundedBox;
        card.GetComponent<Image>().type = Image.Type.Sliced;
        Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1560f, 900f));
        Outline o = card.gameObject.AddComponent<Outline>();
        o.effectColor = look.edge;
        o.effectDistance = new Vector2(1f, -1f);

        // Baslik
        TMP_Text title = NewText(card, "EBE'NİN DEFTERİ", 34f, TempoUITheme.FontRole.Display, TempoUITheme.TextBright);
        title.characterSpacing = 10f;
        PlaceTL(title.rectTransform, new Vector2(44f, -30f), new Vector2(900f, 46f));
        headerNote = NewText(card, look.motto, 16f, TempoUITheme.FontRole.Body, look.accent);
        PlaceTL(headerNote.rectTransform, new Vector2(46f, -78f), new Vector2(900f, 24f));
        TMP_Text close = NewText(card, "Esc · kapat", 15f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
        close.alignment = TextAlignmentOptions.TopRight;
        RectTransform crt = close.rectTransform;
        crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1f, 1f);
        crt.anchoredPosition = new Vector2(-40f, -38f);
        crt.sizeDelta = new Vector2(300f, 24f);
        Image rule = NewImage(card, "Cizgi", TempoUITheme.WithAlpha(look.accent, 0.35f));
        PlaceTL(rule.rectTransform, new Vector2(44f, -114f), new Vector2(1472f, 1f));

        // Bolumler
        catColumn = new GameObject("Bolumler", typeof(RectTransform)).GetComponent<RectTransform>();
        catColumn.SetParent(card, false);
        PlaceTL(catColumn, new Vector2(36f, -136f), new Vector2(250f, 730f));
        var cv = catColumn.gameObject.AddComponent<VerticalLayoutGroup>();
        cv.spacing = 8f;
        cv.childControlWidth = cv.childControlHeight = true;
        cv.childForceExpandWidth = true;
        cv.childForceExpandHeight = false;

        // Sayfa listesi
        listScroll = NewScroll(card, "Sayfalar", new Vector2(306f, -136f), new Vector2(360f, 730f), out listContent, 6f);
        // Sayfa
        pageScroll = NewScroll(card, "Sayfa", new Vector2(690f, -136f), new Vector2(830f, 730f), out pageContent, 12f);
        pageContent.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(28, 28, 18, 28);
        Image pageBg = pageScroll.GetComponent<Image>();
        pageBg.color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.45f);

        root.SetActive(false);
    }

    // ---------------------------------------------------------------- bolum sutunu

    private void DrawCategories()
    {
        Look look = CurrentLook();
        Clear(catColumn);
        for (int i = 0; i < CategoryNames.Length; i++)
        {
            var c = (PediaCategory)i;
            List<PediaPage> list = PagesIn(c);
            int opened = 0, unread = 0;
            foreach (PediaPage p in list)
            {
                if (!PediaRules.PageOpen(p, S)) continue;
                opened++;
                unread += PediaRules.Unread(p, S, T);
            }
            bool on = c == category;
            Button b = NewButton(catColumn, "Bolum_" + c, 58f, on ? TempoUITheme.WithAlpha(look.accent, 0.22f) : TempoUITheme.WithAlpha(TempoUITheme.Graphite, 0.55f));
            RectTransform brt = (RectTransform)b.transform;
            TMP_Text name = NewText(brt, CategoryNames[i], 20f, TempoUITheme.FontRole.Heading, on ? TempoUITheme.TextBright : TempoUITheme.Text);
            PlaceTL(name.rectTransform, new Vector2(18f, -8f), new Vector2(170f, 26f));
            TMP_Text count = NewText(brt, opened + " / " + list.Count, 13f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
            PlaceTL(count.rectTransform, new Vector2(18f, -34f), new Vector2(170f, 18f));
            if (unread > 0) Badge(brt, unread, look.second);
            PediaCategory captured = c;
            b.onClick.AddListener(() => SelectCategory(captured, null));
        }
    }

    // ---------------------------------------------------------------- sayfa listesi

    private void DrawList()
    {
        Look look = CurrentLook();
        Clear(listContent);
        List<PediaPage> list = PagesIn(category);
        foreach (PediaPage p in list)
        {
            bool isOpen = PediaRules.PageOpen(p, S);
            bool on = page == p;
            if (!isOpen)
            {
                // Yasanmamis sayfa: adi yok, yalniz izi.
                Image locked = NewImage(listContent, "Kapali", TempoUITheme.WithAlpha(TempoUITheme.Graphite, 0.25f));
                locked.gameObject.AddComponent<LayoutElement>().preferredHeight = 54f;
                TempoPediaTrace tr = NewTrace((RectTransform)locked.transform, new Vector2(18f, -14f), new Vector2(200f, 24f));
                tr.Set(look.trace, 0f, 6, look.accent, look.dimTrace, p.id.GetHashCode());
                TMP_Text q = NewText((RectTransform)locked.transform, "yaşanmadı", 13f, TempoUITheme.FontRole.Body, TempoUITheme.Locked);
                PlaceTL(q.rectTransform, new Vector2(232f, -17f), new Vector2(110f, 20f));
                continue;
            }
            int unread = PediaRules.Unread(p, S, T);
            Button b = NewButton(listContent, "Sayfa_" + p.id, 64f, on ? TempoUITheme.WithAlpha(look.accent, 0.25f) : TempoUITheme.WithAlpha(TempoUITheme.Graphite, 0.45f));
            RectTransform brt = (RectTransform)b.transform;
            TMP_Text t = NewText(brt, p.title, 19f, TempoUITheme.FontRole.Heading, TempoUITheme.TextBright);
            PlaceTL(t.rectTransform, new Vector2(18f, -9f), new Vector2(280f, 26f));
            TMP_Text sub = NewText(brt, p.subtitle ?? string.Empty, 13f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
            PlaceTL(sub.rectTransform, new Vector2(18f, -36f), new Vector2(280f, 20f));
            if (unread > 0) Badge(brt, unread, look.second);
            PediaPage captured = p;
            b.onClick.AddListener(() => { page = captured; Redraw(); if (pageScroll != null) pageScroll.verticalNormalizedPosition = 1f; });
        }
    }

    // ---------------------------------------------------------------- sayfa

    private void DrawPage()
    {
        Look look = CurrentLook();
        Clear(pageContent);
        shownLines = shownTraces = 0;
        trialLabel = null;
        if (page == null || !PediaRules.PageOpen(page, S))
        {
            Para(pageContent, "Bu bölümde henüz yaşanmış bir şey yok. Ebe yalnız gördüğünü yazar.", 18f, TempoUITheme.TextDim, FontStyles.Italic);
            return;
        }

        TMP_Text cat = Para(pageContent, CategoryNames[(int)page.category].ToUpperInvariant(), 13f, look.accent, FontStyles.Normal);
        cat.characterSpacing = 8f;
        Para(pageContent, page.title, 38f, TempoUITheme.TextBright, FontStyles.Normal, TempoUITheme.FontRole.Display);
        if (!string.IsNullOrEmpty(page.subtitle)) Para(pageContent, page.subtitle, 17f, TempoUITheme.TextMuted, FontStyles.Italic);

        // Sayfanin kendi izi: yazili satirlar / gorunen butun satirlar.
        int visible = 0, written = 0;
        for (int i = 0; i < page.lines.Count; i++)
        {
            PediaLine l = page.lines[i];
            bool w = PediaRules.LineOpen(page, l, S, T);
            if (w) written++;
            if (w || PediaRules.LineVisibleLocked(l, T)) visible++;
        }
        RectTransform head = Row(pageContent, 30f);
        TempoPediaTrace pageTrace = NewTrace(head, new Vector2(0f, -4f), new Vector2(520f, 22f));
        pageTrace.Set(look.trace, visible > 0 ? written / (float)visible : 1f, Mathf.Clamp(visible, 1, TempoPediaTrace.MaxSteps), look.accent, look.dimTrace, page.id.GetHashCode() ^ 7);
        TMP_Text stat = NewText(head, StatLine(page), 14f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
        stat.alignment = TextAlignmentOptions.TopRight;
        PlaceTL(stat.rectTransform, new Vector2(530f, -6f), new Vector2(240f, 20f));

        for (int i = 0; i < page.lines.Count; i++)
        {
            PediaLine l = page.lines[i];
            string lineId = PediaRules.LineId(page, i);
            if (PediaRules.LineOpen(page, l, S, T))
            {
                bool fresh = !S.IsRead(lineId);
                DrawLine(l, fresh, look);
                if (fresh && S.MarkRead(lineId)) dirtyRead = true;
                shownLines++;
            }
            else if (PediaRules.LineVisibleLocked(l, T))
            {
                DrawLocked(page, l, look);
                shownTraces++;
            }
        }

        if (page.keeper >= 0) DrawBoons(page.keeper, look);
        if (page.category == PediaCategory.Silahlar) DrawWeapon(page, look);
        if (!string.IsNullOrEmpty(page.trialId)) DrawTrial(page, look);
    }

    private string StatLine(PediaPage p)
    {
        if (string.IsNullOrEmpty(p.enemyKey)) return string.Empty;
        int kills = S.Count(PediaRules.KillKey(p.enemyKey));
        int deaths = S.Count(PediaRules.DeathKey(p.enemyKey));
        return "yenildi " + kills + (deaths > 0 ? "  ·  seni yendi " + deaths : string.Empty);
    }

    private void DrawLine(PediaLine l, bool fresh, Look look)
    {
        RectTransform box = Block(pageContent, fresh ? TempoUITheme.WithAlpha(look.second, 0.08f) : new Color(0f, 0f, 0f, 0f));
        var h = box.GetComponent<HorizontalLayoutGroup>();
        if (l.voice == PediaVoice.Kenar)
        {
            // Kenar notu: Ebe'nin sesi; solda ince bir cizgi.
            Image bar = NewImage(box, "Kenar", TempoUITheme.WithAlpha(look.second, 0.9f));
            var le = bar.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 3f;
            le.minWidth = 3f;
            le.flexibleHeight = 1f;
        }
        TMP_Text t = NewText(box, l.text, l.voice == PediaVoice.Kayit ? 19f : 18f, TempoUITheme.FontRole.Body,
            l.voice == PediaVoice.Kayit ? TempoUITheme.Text : l.voice == PediaVoice.Kenar ? look.second : TempoUITheme.VioletSoft);
        t.textWrappingMode = TextWrappingModes.Normal;
        t.fontStyle = l.voice == PediaVoice.Hikaye ? FontStyles.Italic : FontStyles.Normal;
        var tle = t.gameObject.AddComponent<LayoutElement>();
        tle.preferredWidth = 1f; // genisligi blok verir; metin satir kirar
        tle.flexibleWidth = 1f;
        if (fresh)
        {
            TMP_Text tag = NewText(box, "YENİ", 11f, TempoUITheme.FontRole.Heading, look.second);
            tag.characterSpacing = 6f;
            var tagLe = tag.gameObject.AddComponent<LayoutElement>();
            tagLe.preferredWidth = 46f;
            tagLe.minWidth = 46f;
        }
        h.padding = new RectOffset(l.voice == PediaVoice.Kenar ? 4 : 10, 10, 8, 8);
    }

    private void DrawLocked(PediaPage p, PediaLine l, Look look)
    {
        PediaRules.Requirement(p, l, T, out string counter, out int need);
        int have = counter != null ? Mathf.Min(S.Count(counter), need) : 0;
        RectTransform row = Row(pageContent, 34f);
        TempoPediaTrace tr = NewTrace(row, new Vector2(10f, -6f), new Vector2(430f, 22f));
        tr.Set(look.trace, PediaRules.Progress(p, l, S, T), Mathf.Clamp(need, 1, TempoPediaTrace.MaxSteps), look.accent, look.dimTrace, (p.id + l.text).GetHashCode());
        TMP_Text label = NewText(row, CounterName(p, counter) + "  " + have + " / " + need, 14f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
        PlaceTL(label.rectTransform, new Vector2(456f, -8f), new Vector2(320f, 20f));
    }

    private static string CounterName(PediaPage p, string counter)
    {
        if (string.IsNullOrEmpty(counter)) return string.Empty;
        if (counter.StartsWith("kill:")) return "yenildi";
        switch (counter)
        {
            case PediaRules.KeyParry: return "Parry";
            case PediaRules.KeyPerfectParry: return "Kusursuz Parry";
            case PediaRules.KeyDeflect: return "Saptırma isabeti";
            case PediaRules.KeyDodge: return "Dash";
            case PediaRules.KeyLastMomentDodge: return "Son an kaçınma";
            case PediaRules.KeyClash: return "Çarpışma";
            case PediaRules.KeyBloodAccept: return "Kanlı Kabul";
            case PediaRules.KeyOnsezi: return "Önsezi";
            case PediaRules.KeyDoubleBreak: return "Çifte kırılma";
            case PediaRules.KeyTierT3: return "T3'e çıkış";
            case PediaRules.KeyRuns: return "Koşu";
            case PediaRules.KeyDeaths: return "Ölüm";
            default: return counter;
        }
    }

    private void DrawBoons(int keeper, Look look)
    {
        int known = 0, total = 0;
        foreach (BoonDef b in SealBoonCatalog.All)
        {
            if (b == null || ((int)b.keeper != keeper && (int)b.partner != keeper)) continue;
            total++;
            if (!S.HasFlag(PediaRules.BoonFlag(b.id.ToString()))) continue;
            known++;
            string twin = b.IsTwin ? "  <color=" + AtelierKit.Hex(TempoUITheme.TextDim) + ">(ikiz: "
                + SealBoonCatalog.KeeperNames[(int)((int)b.keeper == keeper ? b.partner : b.keeper)] + ")</color>" : string.Empty;
            Color kc = keeper < SealBoonCatalog.KeeperColors.Length ? SealBoonCatalog.KeeperColors[keeper] : look.accent;
            Para(pageContent, "<color=" + AtelierKit.Hex(kc) + ">" + b.name + "</color>" + twin + "\n" + b.core, 17f, TempoUITheme.Text, FontStyles.Normal);
            shownLines++;
        }
        Para(pageContent, "Tanınan armağan " + known + " / " + total + ". Ebe yalnız elinde tuttuğunu yazar.", 14f, TempoUITheme.TextDim, FontStyles.Italic);
    }

    private void DrawWeapon(PediaPage p, Look look)
    {
        if (p.id == TempoPediaCatalog.WeaponIdentityPage) return;
        WeaponDatabase db = TempoPediaBook.Asset != null ? TempoPediaBook.Asset.weaponDatabase : null;
        WeaponSO w = db != null ? db.GetWeaponByName(p.weaponKey) : null;
        if (w == null) return;
        WeaponIdentityBox box = WeaponIdentityBox.Create(pageContent);
        box.ShowCompare(w, w.DisplayName, look.second, null, null, Color.clear, false);
    }

    private void DrawTrial(PediaPage p, Look look)
    {
        PediaTrial t = TempoPediaCatalog.Trial(p.trialId);
        if (t == null) return;
        RectTransform box = Block(pageContent, TempoUITheme.WithAlpha(look.accent, 0.12f));
        box.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(18, 18, 14, 14);
        RectTransform textCol = new GameObject("Metin", typeof(RectTransform)).GetComponent<RectTransform>();
        textCol.SetParent(box, false);
        var v = textCol.gameObject.AddComponent<VerticalLayoutGroup>();
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandHeight = false;
        v.spacing = 4f;
        var colLe = textCol.gameObject.AddComponent<LayoutElement>();
        colLe.preferredWidth = 1f;
        colLe.flexibleWidth = 1f;
        TMP_Text h = NewText(textCol, "DENE · " + t.track.ToUpperInvariant(), 13f, TempoUITheme.FontRole.Heading, look.accent);
        h.characterSpacing = 6f;
        NewText(textCol, t.title + ": " + t.goal, 17f, TempoUITheme.FontRole.Body, TempoUITheme.TextBright).textWrappingMode = TextWrappingModes.Normal;

        bool done = S.TrialDone(t.id);
        bool avail = PediaRules.TrialAvailable(t, S);
        bool canRun = avail && TempoPediaBook.InHub && !TempoPediaTrials.Active;
        string label;
        if (!avail)
        {
            PediaTrial need = TempoPediaCatalog.Trial(t.requires);
            label = "Önce: " + (need != null ? need.title : t.requires);
        }
        else if (TempoPediaTrials.Active) label = "Alıştırma sürüyor";
        else if (!TempoPediaBook.InHub) label = "Yalnız donmuş anda";
        else label = done ? "Tekrar dene" : "Dene";
        trialLabel = label;
        NewText(textCol, done ? "Tamamlandı. Yankı yine çağrılabilir." : "Yankı hasar vermez; ödül ve kayıt yazmaz.", 13f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);

        Button b = NewButton(box, "DeneDugmesi", 52f, canRun ? look.accent : TempoUITheme.WithAlpha(TempoUITheme.Graphite, 0.8f));
        var ble = b.GetComponent<LayoutElement>();
        ble.preferredWidth = 220f;
        ble.minWidth = 220f;
        TMP_Text bt = NewText((RectTransform)b.transform, label, 18f, TempoUITheme.FontRole.Heading, canRun ? TempoUITheme.TextBright : TempoUITheme.TextDim);
        bt.alignment = TextAlignmentOptions.Center;
        Stretch(bt.rectTransform);
        b.interactable = canRun;
        b.onClick.AddListener(() => StartTrial(t));
    }

    /// <summary>Pencereyi kapatir ve alistirmayi baslatir (test de cagirir).</summary>
    public static bool StartTrial(PediaTrial t)
    {
        Close();
        return TempoPediaTrials.Begin(t);
    }

    // ---------------------------------------------------------------- UI yardimcilari

    private static void Clear(RectTransform rt)
    {
        if (rt == null) return;
        for (int i = rt.childCount - 1; i >= 0; i--)
        {
            GameObject c = rt.GetChild(i).gameObject;
            c.SetActive(false);
            Destroy(c);
        }
    }

    private static Image NewImage(RectTransform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text NewText(RectTransform parent, string text, float size, TempoUITheme.FontRole role, Color color)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        TempoUITheme.StyleText(t, role, color);
        t.text = text;
        t.fontSize = size;
        t.richText = true;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.alignment = TextAlignmentOptions.TopLeft;
        return t;
    }

    private static TMP_Text Para(RectTransform parent, string text, float size, Color color, FontStyles style, TempoUITheme.FontRole role = TempoUITheme.FontRole.Body)
    {
        TMP_Text t = NewText(parent, text, size, role, color);
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        t.fontStyle = style;
        return t;
    }

    private static Button NewButton(RectTransform parent, string name, float height, Color color)
    {
        Image img = NewImage(parent, name, color);
        img.sprite = TempoUITheme.RoundedBox;
        img.type = Image.Type.Sliced;
        img.raycastTarget = true;
        var le = img.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;
        Button b = img.gameObject.AddComponent<Button>();
        ColorBlock cb = b.colors;
        cb.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        cb.disabledColor = new Color(0.7f, 0.7f, 0.7f, 0.6f);
        b.colors = cb;
        b.targetGraphic = img;
        return b;
    }

    private static void Badge(RectTransform parent, int n, Color color)
    {
        Image dot = NewImage(parent, "Yeni", color);
        dot.sprite = TempoUITheme.RoundedBox;
        dot.type = Image.Type.Sliced;
        RectTransform rt = dot.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(-14f, 0f);
        rt.sizeDelta = new Vector2(34f, 22f);
        TMP_Text t = NewText(rt, n.ToString(), 13f, TempoUITheme.FontRole.Heading, TempoUITheme.Black);
        t.alignment = TextAlignmentOptions.Center;
        Stretch(t.rectTransform);
    }

    private static TempoPediaTrace NewTrace(RectTransform parent, Vector2 at, Vector2 size)
    {
        var go = new GameObject("Iz", typeof(RectTransform), typeof(CanvasRenderer), typeof(TempoPediaTrace));
        go.transform.SetParent(parent, false);
        var tr = go.GetComponent<TempoPediaTrace>();
        tr.raycastTarget = false;
        PlaceTL(tr.rectTransform, at, size);
        return tr;
    }

    /// <summary>Elle yerlesimli cocuklar icin sabit yukseklikte satir (dikey dizinin icinde).</summary>
    private static RectTransform Row(RectTransform parent, float height)
    {
        var rt = new GameObject("Satir", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;
        return rt;
    }

    /// <summary>Yatay dizili, yuksekligi icerige gore uzayan blok (yazili satir, Dene kutusu).</summary>
    private static RectTransform Block(RectTransform parent, Color bg)
    {
        Image img = NewImage(parent, "Blok", bg);
        img.sprite = TempoUITheme.RoundedBox;
        img.type = Image.Type.Sliced;
        var h = img.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 12f;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;
        h.childAlignment = TextAnchor.MiddleLeft;
        return img.rectTransform;
    }

    private static ScrollRect NewScroll(RectTransform parent, string name, Vector2 at, Vector2 size, out RectTransform content, float spacing)
    {
        Image bg = NewImage(parent, name, new Color(0f, 0f, 0f, 0f));
        bg.raycastTarget = true; // tekerlek kaydirmasi
        RectTransform rt = bg.rectTransform;
        PlaceTL(rt, at, size);
        rt.gameObject.AddComponent<RectMask2D>();
        content = new GameObject("Icerik", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(rt, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var fit = content.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sr = rt.gameObject.AddComponent<ScrollRect>();
        sr.content = content;
        sr.viewport = rt;
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 40f;
        return sr;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void PlaceTL(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }
}
