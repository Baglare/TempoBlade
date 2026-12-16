using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Ebe'nin Defteri (TempoPedia) penceresi. Calisma aninda kurulur; Hub'daki kursuden (HubInteractable.OpenTempoPedia) acilir,
/// ayni tus ya da Esc kapatir. Oyunu ModalUIManager ile durdurur (Hub'da da: tiklarken kilic savrulmasin).
/// Uc sutun: bolumler, sayfalar, sayfa. Yazilmamis satirlar murekkep noktasi izi olarak gorunur (kullanici karari 2026-12-04); olum ipuclari yazilana kadar gorunmez.
/// Yeni kural yok: defter yalniz olani anlatir. "Dene" dugmesi pencereyi kapatip TempoPediaTrials'i baslatir.
/// </summary>
public class TempoPediaPanel : MonoBehaviour
{
    public const string ModalId = "tempopedia";

    private static TempoPediaPanel instance;


    public static bool IsOpen => instance != null && instance.open;
    public static PediaCategory CurrentCategory => instance != null ? instance.category : PediaCategory.Dusmanlar;
    public static string CurrentPageId => instance != null && instance.page != null ? instance.page.id : null;
    public static GameObject Root => instance != null ? instance.root : null;
    /// <summary>Son cizimde sayfada gorunen yazili satir, iz ve dugme sayilari (test okur).</summary>
    public static int ShownLines => instance != null ? instance.shownLines : 0;
    public static int ShownTraces => instance != null ? instance.shownTraces : 0;
    public static string TrialButtonLabel => instance != null ? instance.trialLabel : null;
    /// <summary>Son cizimde sayfanin donan saniye durum satiri (K60: karsilasildi / gosterildi / ogrenildi); yoksa null.</summary>
    public static string MomentStatus => instance != null ? instance.momentStatus : null;

    /// <summary>Kabul denetimi: arama ve suzgec (ekrandaki alanla ayni yol). Dondurur: listede kalan satir sayisi.</summary>
    public static int Filter(string text, bool unreadOnly)
    {
        if (instance == null || !instance.open) return 0;
        instance.searchField.SetTextWithoutNotify(text ?? string.Empty);
        instance.query = text ?? string.Empty;
        instance.onlyUnread = unreadOnly;
        instance.DrawList();
        return instance.listedRows;
    }

    private int listedRows;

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
    private RectTransform stage, catColumn, listContent, pageContent;
    private ScrollRect listScroll, pageScroll;
    private TMP_InputField searchField;
    private TempoSelectableVisual unreadToggle;
    private string query = string.Empty;
    private bool onlyUnread;
    private bool open;
    private bool dirtyRead;
    private PediaCategory category = PediaCategory.Dusmanlar;
    private PediaPage page;
    private int shownLines, shownTraces;
    private string trialLabel;
    private string momentStatus;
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
        if (!TempoPediaBook.InHub) return false; // yalniz Hub (kullanici karari 2026-12-04)
        if (root == null) Build();
        if (ModalUIManager.Instance == null || !ModalUIManager.Instance.TryOpenModal(ModalId, root)) return false;
        open = true;
        query = string.Empty;
        onlyUnread = false;
        searchField.SetTextWithoutNotify(string.Empty);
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
                openFlag = PediaRules.WeaponFlag(WeaponKeyResolver.KeyOf(w)), // K22: bayrak kayittaki sahiplik anahtariyla (kimlik)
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

    // ---------------------------------------------------------------- murekkep

    private static readonly Color Ink = TempoUITheme.Hex(0x2B1A12), Soft = TempoUITheme.Hex(0x4E3626), Faded = TempoUITheme.Hex(0x6E5440),
        VioletInk = TempoUITheme.Hex(0x4A2380), Margin = TempoUITheme.Hex(0x7A2232);

    // ---------------------------------------------------------------- kurulum

    private void Build()
    {
        Canvas canvas = TempoCanvasFactory.Create("TempoPediaCanvas", UILayers.Codex, transform);
        root = canvas.gameObject;
        KosuKit.Ground(root.transform, "tree", TempoUITheme.WithAlpha(TempoUITheme.Hex(0x7A4AC8), 0.5f));
        stage = KosuKit.Stage(root.transform);
        KosuKit.Header(stage, "Ebe'nin Defteri", "TempoPedia");

        RectTransform cats = KosuKit.Plate(stage, "Bolumler", 88f, 200f, 366f, 752f);
        catColumn = TempoCanvasFactory.Rect("Liste", cats);
        TempoCanvasFactory.Place(catColumn, 24f, 34f, 318f, 690f);

        RectTransform list = KosuKit.Plate(stage, "Sayfalar", 468f, 200f, 394f, 752f);
        searchField = TempoWidgets.SearchField(list, "Ara…", v => { query = v; DrawList(); }, 346f);
        TempoCanvasFactory.Place((RectTransform)searchField.transform, 24f, 30f, 346f, 44f);
        unreadToggle = KosuKit.Act(list, "Okunmamış", ButtonKind.Secondary, 24f, 84f, 346f, 40f, () =>
        {
            onlyUnread = !onlyUnread;
            DrawList();
        }, 17f).GetComponent<TempoSelectableVisual>();
        listContent = KosuKit.Scroll(list, "Liste", 24f, 138f, 346f, 588f, 8f, out listScroll);

        // Parsomen: 9 dilimli P35 sayfasi; metin koyu murekkep, kaydirma sayfanin icinde kalir.
        Image page = TempoCanvasFactory.Image(stage, "Parsomen", UIScreenArt.Get("p35_page"), Color.white);
        page.type = Image.Type.Sliced;
        page.raycastTarget = true;
        TempoCanvasFactory.Place(page.rectTransform, 900f, 164f, 860f, 826f);
        pageContent = KosuKit.Scroll(page.transform, "Sayfa", 92f, 54f, 660f, 700f, 12f, out pageScroll);
        pageContent.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 12, 24, 48); // ilk ve son satir solma payinin disinda
        pageScroll.viewport.GetComponent<RectMask2D>().softness = new Vector2Int(0, 24); // satir ortadan kesilmez, murekkep gibi solar
        BuildPageBar(page.transform);
        KosuKit.Pic(stage, UIScreenArt.Get("p35_quill"), 1686f, 764f, 180f, 220f).gameObject.name = "Quill";

        KosuKit.KeyHint(stage, "Esc", "Kapat", 88f, 1006f);
        scrollHint = TempoCanvasFactory.Rect("KaydirIpucu", stage);
        TempoCanvasFactory.Place(scrollHint, 0f, 0f, 1920f, 1080f);
        KosuKit.KeyHint(scrollHint, "PgDn", "Sayfayı kaydır", 1000f, 1006f);
        root.SetActive(false);
    }

    private RectTransform scrollHint;

    /// <summary>Parsomenin sag kenarinda ince murekkep cubugu: yalniz sayfa sigmadiginda gorunur, suruklenebilir.</summary>
    private void BuildPageBar(Transform paper)
    {
        Image hit = TempoCanvasFactory.Image(paper, "Cubuk", TempoCanvasFactory.WhiteSprite, new Color(0f, 0f, 0f, 0.004f));
        hit.raycastTarget = true;
        TempoCanvasFactory.Place(hit.rectTransform, 758f, 84f, 16f, 496f); // altinda hokka durur
        Image line = TempoCanvasFactory.Image(hit.transform, "Cizgi", TempoCanvasFactory.WhiteSprite, TempoUITheme.WithAlpha(Ink, 0.3f));
        TempoCanvasFactory.Place(line.rectTransform, 7f, 0f, 2f, 496f);
        RectTransform area = TempoCanvasFactory.Stretch(TempoCanvasFactory.Rect("Alan", hit.transform));
        Image handle = TempoCanvasFactory.Image(area, "Tutamak", TempoUITheme.RoundedBox, VioletInk);
        handle.type = Image.Type.Sliced;
        handle.raycastTarget = true;
        TempoCanvasFactory.Stretch(handle.rectTransform);
        handle.rectTransform.offsetMin = new Vector2(5f, 0f);
        handle.rectTransform.offsetMax = new Vector2(-5f, 0f);
        Scrollbar bar = hit.gameObject.AddComponent<Scrollbar>();
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.handleRect = handle.rectTransform;
        bar.targetGraphic = handle;
        Navigation nav = bar.navigation;
        nav.mode = Navigation.Mode.None;
        bar.navigation = nav;
        pageScroll.verticalScrollbar = bar;
        pageScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }

    /// <summary>Sayfa goruntu alanina sigmiyor mu.</summary>
    private bool PageOverflows => pageContent != null && pageContent.rect.height > pageScroll.viewport.rect.height + 1f;

    private void Update()
    {
        if (!open) return;
        bool more = PageOverflows;
        if (scrollHint.gameObject.activeSelf != more) scrollHint.gameObject.SetActive(more);
        Keyboard kb = Keyboard.current;
        if (!more || kb == null || searchField.isFocused) return;
        float view = pageScroll.viewport.rect.height, step = 0f;
        if (kb.pageDownKey.wasPressedThisFrame) step = view * 0.8f;
        else if (kb.pageUpKey.wasPressedThisFrame) step = -view * 0.8f;
        else if (kb.endKey.wasPressedThisFrame) step = pageContent.rect.height;
        else if (kb.homeKey.wasPressedThisFrame) step = -pageContent.rect.height;
        if (step == 0f) return;
        pageScroll.StopMovement();
        pageScroll.verticalNormalizedPosition = Mathf.Clamp01(pageScroll.verticalNormalizedPosition - step / (pageContent.rect.height - view));
    }

    /// <summary>Kabul denetimi: acik sayfanin kaydirma alani.</summary>
    public static ScrollRect PageScroll => instance != null ? instance.pageScroll : null;

    // ---------------------------------------------------------------- bolum sutunu

    /// <summary>Bolum isareti: o bolumde acilmis ilk sayfanin gorseli. Hicbiri yasanmadiysa kilit (siluet de ipucu vermesin).</summary>
    private Sprite CategoryIcon(List<PediaPage> list)
    {
        foreach (PediaPage p in list)
        {
            if (!PediaRules.PageOpen(p, S)) continue;
            if (p.weaponKey != null)
            {
                WeaponSO w = WeaponOf(p);
                if (w != null) return WeaponIconArt.Of(w);
                continue;
            }
            string[] art = PediaListRules.Art(p);
            if (art.Length > 0 && !art[0].StartsWith("tempo_", System.StringComparison.Ordinal)) return KosuKit.Art(art[0]);
        }
        return UIScreenArt.Get("p21_locked");
    }

    private void DrawCategories()
    {
        KosuKit.Clear(catColumn);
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
            RectTransform row = TempoCanvasFactory.Rect("Bolum_" + c, catColumn);
            TempoCanvasFactory.Place(row, 0f, i * 114f, 318f, 98f);
            KosuKit.RowButton(row, on, TempoUITheme.VioletSoft, () => SelectCategory(c, null));
            KosuKit.Pic(row, CategoryIcon(list), 14f, 13f, 72f, 72f);
            KosuKit.Name(row, CategoryNames[i], 102f, 18f, 168f, 25f, on ? TempoUITheme.Ivory : KosuKit.Soft);
            KosuKit.Text(row, opened + " / " + list.Count, 102f, 56f, 168f, 24f, 17f, TempoUITheme.TextDim);
            if (unread > 0) Unread(row, unread, 274f, 98f);
        }
    }

    private static void Unread(RectTransform row, int n, float x, float h)
    {
        Image dot = KosuKit.Pic(row, UIGlyphs.Get(UIGlyphs.Kind.Disc), x, h * 0.5f - 14f, 28f, 28f, TempoUITheme.Gold);
        dot.gameObject.name = "Yeni";
        TextMeshProUGUI t = KosuKit.Text(dot.transform, n.ToString(), 0f, 0f, 28f, 28f, 15f, TempoUITheme.Black, TextAlignmentOptions.Center);
        t.fontStyle = FontStyles.Bold;
    }

    // ---------------------------------------------------------------- sayfa listesi

    private void DrawList()
    {
        KosuKit.Clear(listContent);
        unreadToggle.Selected = onlyUnread;
        listedRows = 0;
        foreach (PediaPage p in PagesIn(category))
        {
            // Acik sayfa okununca suzgecten dusmesin: secili sayfa listede kalir.
            bool current = page == p && PediaRules.PageOpen(p, S) && PediaListRules.Listed(p, query, false, S, T);
            if (!current && !PediaListRules.Listed(p, query, onlyUnread, S, T)) continue;
            listedRows++;
            RectTransform row;
            if (!PediaRules.PageOpen(p, S))
            {
                // Yasanmamis sayfa: adi ve gorseli yok, yalniz izi.
                row = KosuKit.Row(listContent, "Kapali", 52f);
                Trace(row, 18f, 15f, 170f, 22f, 0f, 6, TempoUITheme.VioletSoft, TempoUITheme.WithAlpha(TempoUITheme.Ivory, 0.16f));
                KosuKit.Text(row, "yaşanmadı", 206f, 13f, 120f, 26f, 16f, TempoUITheme.TextDim, TextAlignmentOptions.MidlineRight);
                continue;
            }
            bool on = page == p;
            int unread = PediaRules.Unread(p, S, T);
            row = KosuKit.Row(listContent, "Sayfa_" + p.id, 62f);
            KosuKit.RowButton(row, on, TempoUITheme.VioletSoft, () =>
            {
                page = p;
                Redraw();
                pageScroll.verticalNormalizedPosition = 1f;
            });
            KosuKit.Name(row, p.title, 20f, 14f, unread > 0 ? 270f : 306f, 24f, on ? TempoUITheme.Ivory : KosuKit.Soft);
            if (unread > 0) Unread(row, unread, 300f, 62f);
        }
        if (listedRows == 0)
            KosuKit.Text(KosuKit.Row(listContent, "Bos", 90f), onlyUnread ? "Okunmamış yazı yok." : "Açılmış sayfalarda eşleşme yok.", 12f, 16f, 320f, 60f, 18f, TempoUITheme.TextDim, TextAlignmentOptions.Top);
    }

    // ---------------------------------------------------------------- sayfa

    private void DrawPage()
    {
        KosuKit.Clear(pageContent);
        shownLines = shownTraces = 0;
        trialLabel = null;
        momentStatus = null;
        if (page == null || !PediaRules.PageOpen(page, S))
        {
            Para("Bu bölümde henüz yaşanmış bir şey yok. Ebe yalnız gördüğünü yazar.", 21f, Faded, FontStyles.Italic);
            return;
        }

        TextMeshProUGUI title = Para(page.title, 46f, Ink, FontStyles.Normal);
        title.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title);
        if (!string.IsNullOrEmpty(page.subtitle)) Para(page.subtitle, 21f, Soft, FontStyles.Italic);
        DrawArt();

        // Sayfanin kendi izi: yazili satirlar / gorunen butun satirlar.
        int visible = 0, written = 0;
        for (int i = 0; i < page.lines.Count; i++)
        {
            PediaLine l = page.lines[i];
            bool w = PediaRules.LineOpen(page, l, S, T);
            if (w) written++;
            if (w || PediaRules.LineVisibleLocked(l, T)) visible++;
        }
        RectTransform head = KosuKit.Row(pageContent, "Iz", 34f);
        KosuKit.Hair(head, 0f, 2f, 640f, 0.8f, Soft);
        Trace(head, 0f, 11f, 380f, 20f, visible > 0 ? written / (float)visible : 1f, Mathf.Clamp(visible, 1, TempoPediaTrace.MaxSteps), VioletInk, TempoUITheme.WithAlpha(Ink, 0.28f));
        KosuKit.Text(head, StatLine(page), 380f, 9f, 260f, 24f, 16f, Faded, TextAlignmentOptions.TopRight);

        for (int i = 0; i < page.lines.Count; i++)
        {
            PediaLine l = page.lines[i];
            string lineId = PediaRules.LineId(page, i);
            if (PediaRules.LineOpen(page, l, S, T))
            {
                bool fresh = !S.IsRead(lineId);
                DrawLine(l, fresh);
                if (fresh && S.MarkRead(lineId)) dirtyRead = true;
                shownLines++;
            }
            else if (PediaRules.LineVisibleLocked(l, T))
            {
                DrawLocked(page, l);
                shownTraces++;
            }
        }

        if (page.keeper >= 0) DrawBoons(page.keeper);
        if (page.category == PediaCategory.Silahlar) DrawWeapon(page);
        DrawMomentStatus(page);
        if (!string.IsNullOrEmpty(page.trialId)) DrawTrial(page);
    }

    private WeaponSO WeaponOf(PediaPage p)
    {
        WeaponDatabase db = TempoPediaBook.Asset != null ? TempoPediaBook.Asset.weaponDatabase : null;
        return db != null && !string.IsNullOrEmpty(p.weaponKey) ? db.GetWeaponByName(p.weaponKey) : null;
    }

    /// <summary>Sayfanin gorseli: murekkep cizim ya da oyunun kendi isareti (beyaz eylem glifleri murekkebe doner).</summary>
    private void DrawArt()
    {
        var art = new List<(Sprite sprite, Color tint)>();
        WeaponSO w = WeaponOf(page);
        if (w != null) art.Add((WeaponIconArt.Of(w), Color.white));
        foreach (string key in PediaListRules.Art(page))
            art.Add((KosuKit.Art(key), key.StartsWith("p7_") ? Ink : Color.white));
        art.RemoveAll(a => a.sprite == null);
        if (art.Count == 0) return;
        bool big = art.Count == 1 && page.id != "mekanik.tempo" && !page.id.StartsWith("mekanik.");
        float h = big ? 300f : 170f, each = art.Count == 1 ? 640f : Mathf.Min(220f, 640f / art.Count), x = (640f - each * art.Count) * 0.5f;
        RectTransform row = KosuKit.Row(pageContent, "Gorsel", h);
        if (page.id == "mekanik.tempo")
        {
            // Tempo kilici uc katmandir: HUD'daki gercek parcalar, ayni yerlesim.
            float s = h / 440f, x0 = (640f - 1360f * s) * 0.5f;
            KosuKit.Pic(row, KosuKit.Art("tempo_base"), x0, 0f, 1360f * s, h);
            KosuKit.Pic(row, KosuKit.Art("tempo_fill_blue"), x0 + TempoMeterV2Rules.ChannelX * s, TempoMeterV2Rules.ChannelY * s, TempoMeterV2Rules.ChannelW * s, TempoMeterV2Rules.ChannelH * s);
            KosuKit.Pic(row, art[0].sprite, x0, 0f, 1360f * s, h);
            return;
        }
        for (int i = 0; i < art.Count; i++) KosuKit.Pic(row, art[i].sprite, x + i * each + 6f, 0f, each - 12f, h, art[i].tint);
    }

    /// <summary>
    /// K60: sayfanin donan saniye ani icin uc ayri bilgi (karsilasildi / gosterildi / ogrenildi). Not yazilana, an
    /// gosterilene ya da tehdit ogrenilene kadar gorunmez (ani bekleten bir hedef olmasin). Ogrenilmemis tehdidin yardimi
    /// ayni sayfadadir: Ebe'nin notu ve altindaki "Dene".
    /// </summary>
    private void DrawMomentStatus(PediaPage p)
    {
        DonanSaniyeAn an = DonanSaniyeRules.ForPage(p.id);
        if (an == null || !DonanSaniyeRules.StatusVisible(an, S)) return;
        momentStatus = DonanSaniyeRules.StatusLine(an, S);
        Para(momentStatus, 16f, Faded, FontStyles.Italic);
    }

    private string StatLine(PediaPage p)
    {
        if (string.IsNullOrEmpty(p.enemyKey)) return string.Empty;
        int kills = S.Count(PediaRules.KillKey(p.enemyKey));
        int deaths = S.Count(PediaRules.DeathKey(p.enemyKey));
        return "yenildi " + kills + (deaths > 0 ? "  ·  seni yendi " + deaths : string.Empty);
    }

    private void DrawLine(PediaLine l, bool fresh)
    {
        RectTransform box = TempoCanvasFactory.Rect("Satir", pageContent);
        var h = box.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 12f;
        h.childControlWidth = h.childControlHeight = h.childForceExpandHeight = true;
        h.childForceExpandWidth = false;
        h.padding = new RectOffset(0, 0, 4, 4);
        if (l.voice == PediaVoice.Kenar)
        {
            // Kenar notu: Ebe'nin sesi; solda kirmizi murekkep cizgi.
            var le = TempoCanvasFactory.Image(box, "Kenar", null, TempoUITheme.WithAlpha(Margin, 0.85f)).gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = 3f;
        }
        TextMeshProUGUI t = TempoCanvasFactory.Text(box, l.text, TempoUITheme.FontRole.Text, 20f,
            l.voice == PediaVoice.Kayit ? Ink : l.voice == PediaVoice.Kenar ? Margin : VioletInk, TextAlignmentOptions.TopLeft, "Metin");
        t.textWrappingMode = TextWrappingModes.Normal;
        t.fontStyle = l.voice == PediaVoice.Hikaye ? FontStyles.Italic : FontStyles.Normal;
        var tle = t.gameObject.AddComponent<LayoutElement>();
        tle.preferredWidth = 1f; // genisligi satir verir; metin kirilir
        tle.flexibleWidth = 1f;
        if (!fresh) return;
        TextMeshProUGUI tag = TempoCanvasFactory.Text(box, "YENİ", TempoUITheme.FontRole.Text, 15f, VioletInk, TextAlignmentOptions.TopRight, "Yeni");
        tag.fontStyle = FontStyles.Bold;
        var tagLe = tag.gameObject.AddComponent<LayoutElement>();
        tagLe.preferredWidth = tagLe.minWidth = 50f;
    }

    private void DrawLocked(PediaPage p, PediaLine l)
    {
        PediaRules.Requirement(p, l, T, out string counter, out int need);
        int have = counter != null ? Mathf.Min(S.Count(counter), need) : 0;
        RectTransform row = KosuKit.Row(pageContent, "Yazilmadi", 32f);
        Trace(row, 4f, 5f, 360f, 22f, PediaRules.Progress(p, l, S, T), Mathf.Clamp(need, 1, TempoPediaTrace.MaxSteps), VioletInk, TempoUITheme.WithAlpha(Ink, 0.28f));
        KosuKit.Text(row, CounterName(p, counter) + "  " + have + " / " + need, 380f, 3f, 260f, 26f, 17f, Faded, TextAlignmentOptions.TopRight);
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

    private void DrawBoons(int keeper)
    {
        int known = 0, total = 0;
        foreach (BoonDef b in SealBoonCatalog.All)
        {
            if (b == null || ((int)b.keeper != keeper && (int)b.partner != keeper)) continue;
            total++;
            if (!S.HasFlag(PediaRules.BoonFlag(b.id.ToString()))) continue;
            known++;
            RectTransform row = KosuKit.Row(pageContent, "Armagan_" + b.id, 92f);
            KosuKit.Pic(row, KosuKit.BoonArt(b.id), 0f, 4f, 84f, 84f);
            string twin = b.IsTwin ? "  <size=70%>ikiz: " + SealBoonCatalog.KeeperNames[(int)((int)b.keeper == keeper ? b.partner : b.keeper)] + "</size>" : string.Empty;
            KosuKit.Name(row, b.name + twin, 100f, 2f, 540f, 23f, Ink);
            TextMeshProUGUI core = KosuKit.Text(row, b.core, 100f, 34f, 540f, 56f, 18f, Soft);
            core.enableAutoSizing = true;
            core.fontSizeMax = 18f;
            core.fontSizeMin = 14f;
            shownLines++;
        }
        Para("Tanınan armağan " + known + " / " + total + ". Ebe yalnız elinde tuttuğunu yazar.", 17f, Faded, FontStyles.Italic);
    }

    private void DrawWeapon(PediaPage p)
    {
        if (p.id == TempoPediaCatalog.WeaponIdentityPage) return;
        WeaponSO w = WeaponOf(p);
        if (w == null) return;
        WeaponIdentityBox box = WeaponIdentityBox.Create(pageContent); // cizelge kendi koyu plakasinda durur
        box.ShowCompare(w, w.DisplayName, TempoUITheme.Ivory, null, null, Color.clear, false);
    }

    private void DrawTrial(PediaPage p)
    {
        PediaTrial t = TempoPediaCatalog.Trial(p.trialId);
        if (t == null) return;
        bool done = S.TrialDone(t.id), avail = PediaRules.TrialAvailable(t, S);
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

        RectTransform box = KosuKit.Row(pageContent, "Dene", 148f);
        KosuKit.Hair(box, 0f, 4f, 640f, 0.8f, Soft);
        TextMeshProUGUI h = KosuKit.Title(box, "Dene · " + t.track, 0f, 16f, 400f, 17f, VioletInk);
        h.characterSpacing = 5f;
        KosuKit.Text(box, t.title + ": " + t.goal, 0f, 46f, 400f, 56f, 20f, Ink);
        // Alistirma XP/ganimet vermez ama tamamlanisi kayda yazilir (TempoPediaTrials.Complete -> MarkTrialDone).
        KosuKit.Text(box, done ? "Tamamlandı. Yankı yine çağrılabilir." : "Yankı hasar vermez. XP ve ganimet yok.", 0f, 106f, 400f, 36f, 16f, Faded);
        Button b = KosuKit.Act(box, label, ButtonKind.Primary, 416f, 46f, 224f, 60f, () => StartTrial(t), 21f);
        b.gameObject.name = "DeneDugmesi";
        b.interactable = canRun;
    }

    /// <summary>Pencereyi kapatir ve alistirmayi baslatir (test de cagirir).</summary>
    public static bool StartTrial(PediaTrial t)
    {
        Close();
        return TempoPediaTrials.Begin(t);
    }

    // ---------------------------------------------------------------- yardimcilar

    private TextMeshProUGUI Para(string text, float size, Color color, FontStyles style)
    {
        TextMeshProUGUI t = TempoCanvasFactory.Text(pageContent, text, TempoUITheme.FontRole.Text, size, color, TextAlignmentOptions.TopLeft, "Metin");
        t.richText = true;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.fontStyle = style;
        return t;
    }

    private static void Trace(RectTransform parent, float x, float y, float w, float h, float progress, int steps, Color full, Color dim)
    {
        var go = new GameObject("Iz", typeof(RectTransform), typeof(CanvasRenderer), typeof(TempoPediaTrace));
        go.transform.SetParent(parent, false);
        var tr = go.GetComponent<TempoPediaTrace>();
        tr.raycastTarget = false;
        TempoCanvasFactory.Place(tr.rectTransform, x, y, w, h);
        tr.Set(progress, steps, full, dim);
    }
}
