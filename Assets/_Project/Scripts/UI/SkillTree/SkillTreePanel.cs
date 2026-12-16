using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Yeni skill tree arayuzu (F5c): "Kirik Muhur + Yasayan Damarlar". Calisma aninda kurulur (prefab/sahne yok), sahneler arasi yasar.
/// SkillTreeManager.OnPanelRequested'e abone olur (Tab, Hub'daki Muhur Sunagi). Her yerde inceleme, yalniz Hub'da duzenleme:
/// Hub disinda salt okunur acilir ve bunu acikca yazar. Acikken ModalUIManager ile oyunu durdurur, oyuncu hareketini keser;
/// kapanista (LateUpdate'te) geri verir. SkillTreeManager.SetPanelOpen yazar.
/// Ekranlar: alti muhur madalyonlu secici, tek agacin tam ekran muhru (yakinlastirma/kaydirma, arama, filtre, on kosul yolu,
/// bilgi karti, plan kipi, favoriler), dal karsilastirma ve iki adimli respec onizlemesi.
/// Plan, favoriler ve "goruldu" kumeleri izleyiciye ozel kolayliklardir: PlayerPrefs'te tutulur, kayda (save.json) girmez.
/// </summary>
public class SkillTreePanel : MonoBehaviour
{
    private const string ModalId = "skill_tree_seal";
    private const string PrefPlan = "TempoBlade.SkillPlan.";
    private const string PrefSeen = "TempoBlade.SkillSeen.";
    private const string PrefFav = "TempoBlade.SkillFavs";
    private const float MinZoom = 0.35f, MaxZoom = 2.6f;

    private static SkillTreePanel instance;
    private static int closedFrame = -1;

    /// <summary>Panel bu karede kapandi mi.</summary>
    public static bool ClosedThisFrame { get { return closedFrame == Time.frameCount; } }
    public static bool IsOpenNow { get { return instance != null && instance.isOpen; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { instance = null; closedFrame = -1; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("SkillTreePanel");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SkillTreePanel>();
    }

    private enum Page { Selector, Seal }

    // ---- durum
    private bool isOpen, editable, modalHeld, releasePending, dirty;
    private int openedFrame = -1;
    private Page page = Page.Selector;
    private int treeIndex;
    private int selectorFocus;
    private bool planMode, compareOpen;
    private int respecStep; // 0 kapali, 1 onizleme, 2 son onay
    // S10: ayni pencere plan toplu onayinda da kullanilir (planConfirm). Parmak izi pencere acilirken alinir.
    private bool planConfirm;
    private string planFingerprint;
    private readonly SkillPlanDraft draft = new SkillPlanDraft();
    private int compareA, compareB = 1;
    private float zoom = 1f;
    private Vector2 pan;
    private int pendingFit;
    private Vector2 fitted; // UI-07: pencere boyutu degisince muhur yeniden sigdirilir
    private string status = string.Empty;
    private float statusUntil;
    private SkillTreeManager subscribed;
    private readonly SealContext ctx = new SealContext();
    // Cift tiklama (K24 / M22): karar saf yardimcida, satin alma bugunku Buy yolunda.
    private readonly PerkDoubleClick doubleClick = new PerkDoubleClick();
    private readonly Dictionary<string, HashSet<string>> plans = new Dictionary<string, HashSet<string>>();
    private readonly Dictionary<string, HashSet<string>> seen = new Dictionary<string, HashSet<string>>();
    private readonly HashSet<string> favourites = new HashSet<string>();
    private readonly SealView[] views = new SealView[6];

    // ---- arayuz
    private Canvas canvas;
    private GameObject root, selectorPage, sealPage, compareOverlay, dialog, messageOverlay;
    private TMP_Text synergyList;
    private TMP_Text eyebrow, title, modeLine, messageText;
    private RectTransform viewport, content;
    private SealViewportInput viewportInput;
    private TMP_InputField search;
    private readonly List<Chip> stateChips = new List<Chip>();
    private readonly List<Chip> kindChips = new List<Chip>();
    private Chip planChip;
    private TMP_Text planText, statusText, hintText;
    // kart
    private Image cardGlyphBg, cardGlyphEdge;
    private RawImage cardGlyph;
    private TMP_Text cardTitle, cardSub, cardBody;
    // UI-03C-R2 kart: madalyon, durum/maliyet seridi ve dalin gercek perk dizisi (on izleme yer tutucusunun yerine).
    private Image cardRim, cardBandRim;
    private Image cardArt, cardAura, cardRule;
    private RectTransform cardMedal;
    private RawImage cardEmblem;
    private TMP_Text cardState, cardCost, cardChainCaption;
    private RectTransform cardBand, cardChain;
    private readonly List<ChainLink> chainLinks = new List<ChainLink>(5);
    private Button buyButton, specButton, planButton, favButton;
    // secici
    private readonly Medallion[] medallions = new Medallion[6];
    // karsilastirma
    private RectTransform compareCols;
    private TMP_Text compareTitle;
    private readonly List<Chip> compareChipsA = new List<Chip>(), compareChipsB = new List<Chip>();
    // respec
    private TMP_Text dialogTitle, dialogBody;
    private Button dialogConfirm;

    private RectTransform sealsBack, treeBack;

    private sealed class Chip
    {
        public Button button;
        public Image bg, rim;
        public TMP_Text label;
        public void Set(bool on, Color accent)
        {
            bg.color = on ? Color.Lerp(TempoUITheme.Hex(0x1C140A), accent, 0.30f) : TempoUITheme.WithAlpha(TempoUITheme.Hex(0x0C0A11), 0.92f);
            rim.color = on ? Color.Lerp(accent, Color.white, 0.25f) : TempoUITheme.WithAlpha(TempoUITheme.Hex(0x8F7140), 0.42f);
            label.color = on ? TempoUITheme.GoldBright : TempoUITheme.Hex(0xC9C3D6);
        }
    }

    private sealed class ChainLink
    {
        public RectTransform rect;
        public Image stone, ring, line;
        public RawImage rune;
        public string perkId;
    }

    private sealed class Medallion
    {
        public RectTransform rect;
        public Image frame;
        public RectTransform[] arcs = new RectTransform[3];
        public SealArcGraphic[] arcGraphics = new SealArcGraphic[3];
        public TMP_Text level, name, line1, line2, line3, newTag, specLabel;
        public Image tagPill;
        public RectTransform mini;
        // UI-03C P20: fiziksel tas muhur (yoksa null; prosedurel parcalar kalir)
        public Image stone, vein, wake, lockIcon;
    }

    private string TreeId { get { return SkillTreeIds.AllTrees[Mathf.Clamp(treeIndex, 0, 5)]; } }
    private SealView View { get { return views[treeIndex]; } }

    // ================================================================ yasam dongusu
    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        try { Build(); }
        catch (Exception e) { Debug.LogException(e); }
        if (root != null) root.SetActive(false);
        LoadFavourites();
        SceneManager.activeSceneChanged += HandleSceneChanged;
    }

    private void OnEnable() { SkillTreeManager.OnPanelRequested += HandleRequest; }

    private void OnDisable()
    {
        SkillTreeManager.OnPanelRequested -= HandleRequest;
        Unsubscribe();
    }

    private void OnDestroy()
    {
        SceneManager.activeSceneChanged -= HandleSceneChanged;
        if (isOpen) Close();
        ReleaseModal();
        if (instance == this) instance = null;
    }

    private void HandleSceneChanged(Scene from, Scene to) { if (isOpen) Close(); }

    private static bool IsMainMenu() { return SceneManager.GetActiveScene().name == "MainMenu"; }
    private static bool InHub() { return SkillTreeManager.IsHubScene(SceneManager.GetActiveScene().name); }

    private void HandleRequest(bool wantEditable)
    {
        if (isOpen || ClosedThisFrame || releasePending) return;
        Open(wantEditable);
    }

    // Infaz gibi senaryolu oyuncu dizisi surerken gelen acma istegi ertelenir: dizi bitince (kisa sure icinde) acilir.
    private const float DeferredOpenSeconds = 2f;
    private float deferredOpenUntil = float.NegativeInfinity;
    private bool deferredEditable;
    // Panelin KENDI hareket kilidi: yalniz acilista hareket serbestse panel kilitler ve kapanista yalniz onu birakir.
    private bool movementLockedByPanel;

    /// <summary>
    /// Senaryolu oyuncu dizisi (infaz: olceksiz zamanla hareket/darbe; olum dizisi) suruyor mu? Suruyorsa panel acilmaz;
    /// modal zamani dondursa da dizi panel arkasinda ilerlerdi (inceleme 3, madde 6). Genel canMove kilidi burada
    /// sorulmaz (eskimis bir kilit paneli kalici kapatmasin); panel yalniz kendi kilidini birakir.
    /// </summary>
    private static bool PlayerSequenceRunning()
    {
        PlayerCombat pcCombat = FindAnyObjectByType<PlayerCombat>();
        return pcCombat != null && (pcCombat.IsFinisherExecuting || pcCombat.IsDead);
    }

    /// <summary>Paneli acar. Duzenleme yalniz Hub'da ve istek duzenlenebilirse.</summary>
    public static void OpenPanel(bool wantEditable)
    {
        if (instance == null) Bootstrap();
        if (instance != null && !instance.isOpen) instance.Open(wantEditable);
    }

    /// <summary>Acik paneldeki muhur sayfasini (Perk Agaci) acar; 0-5 AllTrees sirasi (kabul ortami).</summary>
    public static void ShowSeal(int index)
    {
        if (instance != null && instance.isOpen) instance.OpenSeal(Mathf.Clamp(index, 0, 5));
    }

    private void Open(bool wantEditable)
    {
        if (root == null || IsMainMenu()) return;
        if (GamePause.IsPaused) return;
        bool hub = InHub();
        if (!hub && Time.timeScale == 0f) return; // baska bir sey oyunu durdurmus (hitstop/duraklatma)
        if (PlayerSequenceRunning())
        {
            deferredOpenUntil = Time.unscaledTime + DeferredOpenSeconds;
            deferredEditable = wantEditable;
            return;
        }
        deferredOpenUntil = float.NegativeInfinity;
        if (!ModalUIManager.Instance.TryOpenModal(ModalId, root)) return;
        modalHeld = true;
        releasePending = false;
        movementLockedByPanel = SetPlayerMovement(false);
        EnsureEventSystem();
        HubInteractable.HideAllPrompts();

        SkillTreeManager m = SkillTreeManager.Instance;
        editable = wantEditable && hub && m != null && m.CanEdit;
        isOpen = true;
        EscapeRouter.Push(this, HandleEscape);
        openedFrame = Time.frameCount;
        SkillTreeManager.SetPanelOpen(true);
        root.SetActive(true);
        compareOpen = false;
        respecStep = 0;
        planMode = false;
        ctx.selectedId = null;
        ctx.hoverId = null;
        doubleClick.Reset();
        // Ilk acilista aktif formun agacina, sonra son bakilan agaca odaklan.
        page = Page.Selector;
        selectorFocus = treeIndex;
        Subscribe();
        dirty = true;
        SafeRefresh();
    }

    private void Close()
    {
        if (!isOpen) return;
        MarkSeen(TreeId);
        isOpen = false;
        EscapeRouter.Pop(this);
        closedFrame = Time.frameCount;
        if (search != null) search.DeactivateInputField();
        if (root != null) root.SetActive(false);
        releasePending = true;
        HubInteractable.ShowAllPrompts();
    }

    // Kapatan tus (Tab, E) ayni karede baska bir istegi de tetiklemesin: modal ve PanelOpen tum Update'lerden sonra birakilir.
    private void LateUpdate()
    {
        if (releasePending) ReleaseModal();
        else if (!isOpen && deferredOpenUntil > float.NegativeInfinity)
        {
            if (Time.unscaledTime > deferredOpenUntil) deferredOpenUntil = float.NegativeInfinity;
            else if (!PlayerSequenceRunning() && !ClosedThisFrame) Open(deferredEditable);
        }
    }

    private void ReleaseModal()
    {
        releasePending = false;
        SkillTreeManager.SetPanelOpen(false);
        if (!modalHeld) return;
        modalHeld = false;
        if (ModalUIManager.CurrentModalId == ModalId) ModalUIManager.Instance.CloseModal(ModalId);
        // Yalniz panelin kendi kilidi birakilir: infaz/olum gibi baska bir kilit kosulsuz kaldirilmaz.
        if (movementLockedByPanel) SetPlayerMovement(true);
        movementLockedByPanel = false;
    }

    /// <summary>Hareketi kilitler/birakir. Kilitlerken: hareket serbestse kilitleyip true dondurur (kilit panelin).</summary>
    private static bool SetPlayerMovement(bool enabled)
    {
        PlayerController pc = FindAnyObjectByType<PlayerController>();
        if (pc == null) return false;
        bool tookLock = !enabled && pc.canMove;
        if (enabled || tookLock) pc.canMove = enabled;
        Rigidbody2D rb = pc.GetComponent<Rigidbody2D>();
        if (rb != null && !enabled) rb.linearVelocity = Vector2.zero;
        return tookLock;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
    }

    private void Subscribe()
    {
        SkillTreeManager m = SkillTreeManager.Instance;
        if (m == subscribed) return;
        Unsubscribe();
        subscribed = m;
        if (m != null) m.OnChanged += HandleChanged;
    }

    private void Unsubscribe()
    {
        if (subscribed != null) subscribed.OnChanged -= HandleChanged;
        subscribed = null;
    }

    private void HandleChanged() { dirty = true; }

    // ================================================================ kare
    private void Update()
    {
        if (!isOpen) return;
        if (IsMainMenu()) { Close(); return; }
        Subscribe();

        float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;
        HandleKeys(dt);
        if (!isOpen) return;

        if (dirty) SafeRefresh();
        if (pendingFit == 0 && page == Page.Seal && viewport != null && (viewport.rect.size - fitted).sqrMagnitude > 4f) pendingFit = 2;
        if (pendingFit > 0 && --pendingFit == 0) FitToScreen();

        if (page == Page.Seal && View != null && !compareOpen)
        {
            try { View.Tick(t, dt); }
            catch (Exception e) { Debug.LogException(e); ShowMessage("Mühür çizilirken bir sorun oluştu. Paneli kapatıp yeniden aç."); }
        }

        if (statusUntil > 0f && t > statusUntil) { statusUntil = 0f; status = string.Empty; if (statusText != null) statusText.text = string.Empty; }
    }

    // Esc once acik olan ara katmani kapatir (arama, sifirlama penceresi, karsilastirma), sonra paneli.
    private void HandleEscape()
    {
        if (search != null && search.isFocused)
        {
            search.DeactivateInputField();
            EventSystem.current?.SetSelectedGameObject(null);
        }
        else if (respecStep > 0) CloseDialog();
        else if (compareOpen) SetCompare(false);
        else Close();
    }

    private void HandleKeys(float dt)
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        bool typing = search != null && search.isFocused;

        if (typing)
        {
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) search.DeactivateInputField();
            return;
        }
        if (kb.tabKey.wasPressedThisFrame && Time.frameCount != openedFrame) { Close(); return; }

        if (respecStep > 0)
        {
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) DialogConfirm();
            return;
        }

        int digit = DigitPressed(kb);
        if (page == Page.Selector)
        {
            if (digit >= 0) { OpenSeal(digit); return; }
            if (kb.rightArrowKey.wasPressedThisFrame) MoveSelector(1);
            if (kb.leftArrowKey.wasPressedThisFrame) MoveSelector(-1);
            if (kb.downArrowKey.wasPressedThisFrame) MoveSelector(3);
            if (kb.upArrowKey.wasPressedThisFrame) MoveSelector(-3);
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) OpenSeal(selectorFocus);
            return;
        }

        // muhur sayfasi
        if (digit >= 0) { OpenSeal(digit); return; }
        if (kb.pageDownKey.wasPressedThisFrame) { OpenSeal((treeIndex + 1) % 6); return; }
        if (kb.pageUpKey.wasPressedThisFrame) { OpenSeal((treeIndex + 5) % 6); return; }
        if (kb.backspaceKey.wasPressedThisFrame) { ShowSelector(); return; }
        if (kb.cKey.wasPressedThisFrame) { SetCompare(!compareOpen); return; }
        if (compareOpen) return;

        if (kb.fKey.wasPressedThisFrame) FitToScreen();
        if (kb.pKey.wasPressedThisFrame) TogglePlanMode();
        if (kb.zKey.wasPressedThisFrame) UndoPlan();
        if (kb.oKey.wasPressedThisFrame && planMode) OpenPlanConfirm();
        if (kb.rKey.wasPressedThisFrame) OpenRespec();
        if (kb.sKey.wasPressedThisFrame && search != null) { search.Select(); search.ActivateInputField(); }
        if (kb.yKey.wasPressedThisFrame && ctx.selectedId != null) ToggleFavourite(ctx.selectedId);
        if (kb.spaceKey.wasPressedThisFrame && ctx.selectedId != null) TogglePlan(ctx.selectedId);
        if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && ctx.selectedId != null) Buy(ctx.selectedId);

        bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
        Vector2 dir = Vector2.zero;
        if (shift)
        {
            if (kb.leftArrowKey.isPressed) dir.x += 1f;
            if (kb.rightArrowKey.isPressed) dir.x -= 1f;
            if (kb.upArrowKey.isPressed) dir.y -= 1f;
            if (kb.downArrowKey.isPressed) dir.y += 1f;
            if (dir != Vector2.zero) SetPan(pan + dir * 900f * dt);
        }
        else
        {
            if (kb.leftArrowKey.wasPressedThisFrame) NavigateNode(Vector2.left);
            if (kb.rightArrowKey.wasPressedThisFrame) NavigateNode(Vector2.right);
            if (kb.upArrowKey.wasPressedThisFrame) NavigateNode(Vector2.up);
            if (kb.downArrowKey.wasPressedThisFrame) NavigateNode(Vector2.down);
        }
        float zin = (kb.equalsKey.isPressed || kb.numpadPlusKey.isPressed) ? 1f : 0f;
        float zout = (kb.minusKey.isPressed || kb.numpadMinusKey.isPressed) ? 1f : 0f;
        if (zin + zout > 0f) SetZoom(zoom * Mathf.Exp((zin - zout) * 1.6f * dt), Vector2.zero, false);
    }

    private static int DigitPressed(Keyboard kb)
    {
        if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) return 0;
        if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) return 1;
        if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) return 2;
        if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) return 3;
        if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) return 4;
        if (kb.digit6Key.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame) return 5;
        return -1;
    }

    // ================================================================ yenileme
    private void SafeRefresh()
    {
        dirty = false;
        try { RefreshAll(); }
        catch (Exception e)
        {
            Debug.LogException(e);
            ShowMessage("Yetenek mühürleri şu an gösterilemiyor: veri okunamadı. Ayrıntı konsolda.");
        }
    }

    private bool BuildContext()
    {
        SkillTreeManager m = SkillTreeManager.Instance;
        if (m == null || m.State == null) return false;
        ctx.rules = m.Rules;
        ctx.state = m.State;
        ctx.state.Ensure();
        ctx.form = m.ActiveForm;
        ctx.editable = editable;
        ctx.favourites.Clear();
        foreach (string f in favourites) ctx.favourites.Add(f);
        ctx.plan = PlanOf(TreeId);
        ctx.seen = SeenOf(TreeId);
        return true;
    }

    private void RefreshAll()
    {
        if (PerkCatalog.Count == 0 || !BuildContext())
        {
            ShowMessage("Yetenek ağacı verisi bulunamadı (SkillTreeManager ya da kayıt hazır değil). Hub'a dönüp yeniden dene.");
            return;
        }
        if (messageOverlay != null) messageOverlay.SetActive(false);
        UpdateHeader();
        selectorPage.SetActive(page == Page.Selector);
        sealPage.SetActive(page == Page.Seal);
        if (sealsBack != null) sealsBack.gameObject.SetActive(page == Page.Selector);
        if (treeBack != null) treeBack.gameObject.SetActive(page != Page.Selector);
        if (page == Page.Selector) { RefreshSelector(); return; }

        EnsureView(treeIndex);
        for (int i = 0; i < views.Length; i++)
            if (views[i] != null) views[i].Root.gameObject.SetActive(i == treeIndex);
        View.Refresh(ctx);
        View.SetZoom(zoom, ctx);
        RefreshLeft();
        RefreshCard();
        RefreshPlanBar();
        if (compareOpen) RebuildCompare();
        if (respecStep > 0) RefreshDialog();
    }

    /// <summary>Yalniz odak (uzerine gelme/secim) degisince: durumlari yeniden hesaplar, kart ve hale guncellenir.</summary>
    private void RefreshFocus()
    {
        if (page != Page.Seal || View == null || !BuildContext()) return;
        View.Refresh(ctx);
        RefreshCard();
    }

    private void EnsureView(int index)
    {
        if (views[index] != null) return;
        views[index] = new SealView(SkillTreeIds.AllTrees[index], content);
        for (int i = 0; i < views[index].Nodes.Count; i++)
        {
            PerkNodeView n = views[index].Nodes[i];
            n.Hovered = OnNodeHover;
            n.Unhovered = OnNodeExit;
            n.Clicked = OnNodeClick;
        }
    }

    private void UpdateHeader()
    {
        if (page == Page.Selector)
        {
            eyebrow.text = "YETENEK MÜHÜRLERİ";
            title.text = "ALTI MÜHÜR";
        }
        else
        {
            eyebrow.text = "YETENEK MÜHRÜ  ·  " + (treeIndex + 1) + " / 6";
            title.text = SkillTreeUiText.TrUpper(SkillTreeIds.TreeDisplayName(TreeId));
            title.color = PerkGlyphFactory.TreeColor(TreeId);
        }
        if (page == Page.Selector) title.color = TempoUITheme.TextBright;
        modeLine.text = editable
            ? "<color=#22D3EE>DÜZENLEME AÇIK</color>  ·  Mühür Sunağı"
            : "<color=#EF4444>YALNIZ İNCELEME</color>  ·  Perk alma, dal seçme ve sıfırlama yalnız Hub'da yapılır.";
    }

    // ================================================================ secici
    private void RefreshSelector()
    {
        for (int i = 0; i < 6; i++)
        {
            string tree = SkillTreeIds.AllTrees[i];
            Medallion md = medallions[i];
            SkillPerkBook book = ctx.state.Book(tree);
            string spec = book != null ? book.activeSpecId : string.Empty;
            int level = ctx.rules.GetLevel(ctx.state, tree);
            int points = ctx.rules.AvailablePoints(ctx.state, tree);
            string hex = "#" + ColorUtility.ToHtmlStringRGB(PerkGlyphFactory.TreeColor(tree));
            md.level.text = level.ToString();
            md.line1.text = "Seviye <color=#F5F5F5>" + level + "</color> / 25";
            md.line2.text = "<color=" + hex + ">◆</color> " + (points > 0 ? "<color=" + hex + ">" + points + " Beceri Puanı</color>" : "0 Beceri Puanı");
            bool locked = false;
            if (SkillTreeIds.IsFormTree(tree))
            {
                SkillFormKind f = SkillTreeIds.FormOfTree(tree);
                locked = ctx.form != f;
                md.specLabel.text = locked ? (ctx.form == SkillFormKind.None ? "Henüz form seçilmedi" : "Aktif form " + (ctx.form == SkillFormKind.Human ? "İnsan" : "İblis")) : "Aktif form · puanlar ortak";
            }
            else md.specLabel.text = "Uzmanlaşma";
            md.line3.text = locked ? string.Empty
                : string.IsNullOrEmpty(spec) ? "<color=#8A8A93>seçilmedi · " + StageWord(SealLayout.Stage(level)) + "</color>"
                : SkillTreeIds.SpecDisplayName(spec) + (HiddenSynergyCatalog.SpecInDiscovered(spec, HiddenSynergyRuntime.IsDiscovered) ? "  <color=#C4B5FD><size=80%>· sinerji</size></color>" : string.Empty);
            bool fresh = editable && CountNew(tree) > 0;
            md.tagPill.gameObject.SetActive(locked || fresh);
            md.newTag.text = locked ? "KİLİTLİ" : "◆  YENİ ERİŞİM";
            md.newTag.color = locked ? TempoUITheme.TextDim : TempoUITheme.Hex(0xFACC15);
            md.tagPill.color = locked ? TempoUITheme.WithAlpha(TempoUITheme.TextDim, 0.5f) : TempoUITheme.WithAlpha(TempoUITheme.Hex(0xFACC15), 0.7f);

            string[] specs = SkillTreeIds.SpecsOf(tree);
            for (int s = 0; s < 3 && md.arcs[s] != null; s++)
            {
                bool chosen = spec == specs[s];
                SealFragmentPose p = SealLayout.FragmentPose(s, !chosen);
                md.arcs[s].anchoredPosition = new Vector2(p.dx, p.dy) * MiniR * 1.6f;
                md.arcs[s].localRotation = Quaternion.Euler(0f, 0f, p.rotationDeg * 1.5f);
                md.arcGraphics[s].color = chosen ? Color.white : new Color(1f, 1f, 1f, string.IsNullOrEmpty(spec) ? 0.85f : 0.45f);
            }
            bool focus = i == selectorFocus;
            // Odak: konseptteki altin kenar; kilitli muhur soluk kalir.
            md.frame.color = focus ? TempoUITheme.GoldBright : Color.clear;
            md.level.color = locked ? TempoUITheme.TextDim : TempoUITheme.TextBright;
            if (md.stone != null)
            {
                Color tc = PerkGlyphFactory.TreeColor(tree);
                // Damar: kilitli soluk, pasif 0.27, harcanabilir puan ya da yeni erisim varken guclu; odakta dis kenar.
                md.vein.color = TempoUITheme.WithAlpha(tc, locked ? 0.08f : (points > 0 || fresh) ? 0.75f : 0.27f);
                md.stone.color = locked ? new Color(0.55f, 0.55f, 0.6f, 1f) : Color.white;
                if (md.wake != null) md.wake.color = TempoUITheme.WithAlpha(tc, focus && !locked ? 0.7f : 0f);
                if (md.lockIcon != null) md.lockIcon.enabled = locked;
            }
        }
        RefreshSynergyList();
    }

    /// <summary>
    /// Kesfedilen sinerjiler: kesfedilen ad, dal cifti ve aciklama; iki dali da secili ama kesfedilmemis "???" ve dal adlari;
    /// digerleri gizli. Hic satir yoksa liste gorunmez.
    /// </summary>
    private void RefreshSynergyList()
    {
        if (synergyList == null) return;
        StringBuilder sb = new StringBuilder();
        IReadOnlyList<HiddenSynergyDef> all = HiddenSynergyCatalog.All;
        int found = 0, shown = 0;
        for (int i = 0; i < all.Count; i++)
        {
            HiddenSynergyDef d = all[i];
            bool disc = HiddenSynergyRuntime.IsDiscovered(d.id);
            if (disc) found++;
            SynergyVisibility v = HiddenSynergyCatalog.Visibility(d, disc, OwnsSpec(d.specA), OwnsSpec(d.specB));
            if (v == SynergyVisibility.Hidden) continue;
            string pair = SkillTreeIds.SpecDisplayName(d.specA) + " + " + SkillTreeIds.SpecDisplayName(d.specB);
            if (v == SynergyVisibility.Discovered)
                sb.Append("<color=#C4B5FD><b>").Append(d.name).Append("</b></color>  <color=#8A8A93>").Append(pair).Append("</color>  ").Append(d.description).Append('\n');
            else
                sb.Append("<color=#8A8A93><b>???</b>  ").Append(pair).Append("  ·  bu iki dal birlikte bir şey saklıyor</color>\n");
            shown++;
        }
        if (shown == 0) { synergyList.gameObject.SetActive(false); return; }
        synergyList.gameObject.SetActive(true);
        synergyList.text = "<color=#F5F5F5><b>KEŞFEDİLEN SİNERJİLER</b></color>  <color=#8A8A93>" + found + " / " + all.Count + "</color>\n" + sb.ToString().TrimEnd('\n');
    }

    private bool OwnsSpec(string specId)
    {
        string tree = SkillTreeIds.TreeOfSpec(specId);
        SkillPerkBook b = tree != null ? ctx.state.Book(tree) : null;
        return b != null && b.activeSpecId == specId;
    }

    private static string StageWord(int st)
    {
        switch (st)
        {
            case 0: return "karanlık";
            case 1: return "damarlar canlanıyor";
            case 2: return "enerji belirgin";
            case 3: return "ustalığa yaklaşıyor";
            default: return "tamamlanmış mühür";
        }
    }

    private int CountNew(string tree)
    {
        HashSet<string> s = SeenOf(tree);
        int n = 0;
        IList<PerkDef> perks = PerkCatalog.ForTree(tree);
        for (int i = 0; i < perks.Count; i++)
            if (!s.Contains(perks[i].id) && SkillTreeUiText.Resolve(ctx.rules, ctx.state, perks[i], ctx.form) == SealNodeState.Purchasable) n++;
        return n;
    }

    private void MoveSelector(int delta)
    {
        selectorFocus = Mathf.Clamp(selectorFocus + delta, 0, 5);
        RefreshSelector();
    }

    private void ShowSelector()
    {
        MarkSeen(TreeId);
        page = Page.Selector;
        selectorFocus = treeIndex;
        compareOpen = false;
        if (compareOverlay != null) compareOverlay.SetActive(false);
        SafeRefresh();
    }

    private void OpenSeal(int index)
    {
        if (index < 0 || index > 5) return;
        if (page == Page.Seal) MarkSeen(TreeId);
        treeIndex = index;
        page = Page.Seal;
        ctx.selectedId = null;
        ctx.hoverId = null;
        doubleClick.Reset();
        compareA = 0; compareB = 1;
        pendingFit = 2;
        SafeRefresh();
        FitToScreen();
    }

    // ================================================================ dugum olaylari
    private void OnNodeHover(PerkNodeView n)
    {
        ctx.hoverId = n.PerkId;
        RefreshFocus();
    }

    private void OnNodeExit(PerkNodeView n)
    {
        if (ctx.hoverId == n.PerkId) ctx.hoverId = null;
        RefreshFocus();
    }

    /// <summary>
    /// Sol tik secer (plan kipinde plana ekler/cikarir), sag tik favori. Ayni dugume ust uste iki sol tik (K24 / M22) Enter
    /// ve "Satin al" dugmesiyle AYNI yoldan gecer (Buy): ayri kural, onay penceresi ya da satin alma yolu yoktur. Plan kipinde
    /// cift tiklama satin almaz (o kipte puan harcanmaz); sag tik ve surukleme bekleyen ilk tiki unutturur.
    /// </summary>
    private void OnNodeClick(PerkNodeView n, PointerEventData.InputButton button)
    {
        if (viewportInput != null && viewportInput.IsDragging) { doubleClick.Reset(); return; }
        if (button != PointerEventData.InputButton.Left)
        {
            doubleClick.Reset();
            if (button == PointerEventData.InputButton.Right) ToggleFavourite(n.PerkId);
            return;
        }
        ctx.selectedId = n.PerkId;
        if (planMode)
        {
            doubleClick.Reset();
            TogglePlan(n.PerkId);
            return;
        }
        RefreshFocus();
        if (doubleClick.Register(n.PerkId, Time.unscaledTime)) Buy(n.PerkId);
    }

    private void NavigateNode(Vector2 dir)
    {
        SealView v = View;
        if (v == null) return;
        Vector2 from = ctx.selectedId != null ? v.NodePosition(ctx.selectedId) : Vector2.zero;
        string best = null;
        float bestScore = float.MaxValue;
        for (int i = 0; i < v.Nodes.Count; i++)
        {
            string id = v.Nodes[i].PerkId;
            if (id == ctx.selectedId) continue;
            Vector2 d = v.NodePosition(id) - from;
            float len = d.magnitude;
            if (len < 1f) continue;
            float cos = Vector2.Dot(d / len, dir);
            if (cos < 0.35f) continue;
            float score = len * (1f + 2.2f * (1f - cos));
            if (score < bestScore) { bestScore = score; best = id; }
        }
        if (best == null) return;
        ctx.selectedId = best;
        ctx.hoverId = null;
        RefreshFocus();
        // secilen dugum gorunum disindaysa kaydir
        Vector2 p = v.NodePosition(best) * zoom + pan;
        Rect r = viewport.rect;
        float mx = r.width * 0.5f - 80f, my = r.height * 0.5f - 80f;
        Vector2 inside = new Vector2(Mathf.Clamp(p.x, -mx, mx), Mathf.Clamp(p.y, -my, my));
        if (inside != p) SetPan(pan + (inside - p));
    }

    // ================================================================ eylemler
    private void Buy(string id)
    {
        SkillTreeManager m = SkillTreeManager.Instance;
        PerkDef d = PerkCatalog.Get(id);
        if (m == null || d == null) return;
        if (!editable) { SetStatus("Düzenleme yalnız Hub'da, Mühür Sunağı'nda yapılır."); return; }
        UnlockReason r = m.Unlock(id);
        if (r == UnlockReason.Ok)
        {
            SetStatus("Alındı: " + d.name);
            HashSet<string> p = PlanOf(d.tree);
            if (p.Remove(id)) SavePlan(d.tree);
        }
        else SetStatus(d.name + ": " + SkillTreeUiText.ReasonText(r));
        dirty = true;
    }

    private void ChooseSpec(string spec)
    {
        SkillTreeManager m = SkillTreeManager.Instance;
        if (m == null) return;
        if (!editable) { SetStatus("Dal seçimi yalnız Hub'da yapılır."); return; }
        SkillPerkBook book = ctx.state.Book(TreeId);
        string target = book != null && book.activeSpecId == spec ? string.Empty : spec;
        if (m.SetActiveSpec(TreeId, target))
            SetStatus(string.IsNullOrEmpty(target) ? "Dal seçimi kaldırıldı; parçalar yeniden koptu." : SkillTreeIds.SpecDisplayName(target) + " dalı mühre oturdu.");
        else
            SetStatus("Dal değiştirilemez: bu dalda Büyük/Ustalık perk'i alınmış ya da ağaç aktif formun ağacı değil. Önce sıfırla.");
        dirty = true;
    }

    private void TogglePlan(string id)
    {
        PerkDef d = PerkCatalog.Get(id);
        if (d == null) return;
        HashSet<string> p = PlanOf(d.tree);
        if (!p.Contains(id) && ctx.state != null && ctx.state.Book(d.tree) != null && ctx.state.Book(d.tree).Has(id))
        { SetStatus(d.name + " zaten alınmış; plana eklenmedi."); return; }
        draft.Record(d.tree, p);
        if (!p.Remove(id)) p.Add(id);
        SavePlan(d.tree);
        dirty = true;
    }

    private void ToggleFavourite(string id)
    {
        if (!favourites.Remove(id)) favourites.Add(id);
        TbPrefs.SetString(PrefFav, SkillTreeUiText.EncodeIds(favourites));
        TbPrefs.Save();
        dirty = true;
    }

    // ================================================================ kabul sondasi (UI-03C-R)
    /// <summary>Acik panel (kabul senaryosu icin).</summary>
    public static SkillTreePanel Current => instance != null && instance.isOpen ? instance : null;
    public float ProbeZoom => zoom;
    public Vector2 ProbePan => pan;
    public string ProbeSelected => ctx.selectedId;
    public bool ProbePlanMode => planMode;
    public bool ProbeIsFavourite(string id) => favourites.Contains(id);
    public bool ProbeIsPlanned(string id) => ctx.plan.Contains(id) || PlanOf(TreeId).Contains(id);
    public SealNodeState ProbeState(string id) => View != null ? View.StateOf(id) : SealNodeState.InactiveForm;
    /// <summary>Suzgec acikken soluk (eslesmeyen) dugum sayisi.</summary>
    public int ProbeDimmedCount() { SafeRefresh(); int n = 0; if (View != null) foreach (var v in View.Nodes) if (v.Dim < 0.5f) n++; return n; }
    /// <summary>Verilen durumdaki ilk dugum (yoksa null).</summary>
    public string ProbeFirst(SealNodeState st) { if (View != null) foreach (var v in View.Nodes) if (View.StateOf(v.PerkId) == st) return v.PerkId; return null; }
    public void ProbeScroll(float sign) => OnViewportScroll(RectTransformUtility.WorldToScreenPoint(null, viewport.position), sign);
    public void ProbeDrag(Vector2 screenDelta) => OnViewportDrag(screenDelta);
    public void ProbeFilter(int stateIndex) { ctx.stateFilter = (SealStateFilter)stateIndex; dirty = true; }
    public void ProbeTogglePlanMode() => TogglePlanMode();
    /// <summary>Dugume gercek tik yolu (sol: sec/plan/cift tik satin al, sag: favori).</summary>
    public void ProbeClick(string id, PointerEventData.InputButton button)
    {
        if (View == null) return;
        foreach (var v in View.Nodes) if (v.PerkId == id) { OnNodeClick(v, button); return; }
    }
    /// <summary>Yerlesik muhrun ad cakismalari (bos = temiz).</summary>
    public string ProbeLabelsCovered() => View != null ? View.LabelsCovered() : "gorunum yok";
    public string ProbeCoverControl(string perkId) => View != null ? View.LabelsCoveredControl(perkId) : string.Empty;
    public string ProbeLabelConflicts() => View != null ? View.LabelConflicts() : "gorunum yok";
    public void ProbeCompare(bool on) => SetCompare(on);
    public void ProbeFocus(string id) { ctx.selectedId = id; ctx.hoverId = null; RefreshFocus(); }

    private void TogglePlanMode()
    {
        planMode = !planMode;
        SetStatus(planMode ? "Plan kipi: perk'lere tıklayarak plana ekle/çıkar. Puan harcanmaz." : "Plan kipi kapandı.");
        dirty = true;
    }

    /// <summary>S10: plan taslaginda son degisikligi geri alir [Z]. Puan ve kayit etkilenmez.</summary>
    private void UndoPlan()
    {
        if (!draft.TryUndo(out string tree, out string[] before)) { SetStatus("Geri alınacak plan değişikliği yok."); return; }
        HashSet<string> p = PlanOf(tree);
        p.Clear();
        foreach (string id in before) p.Add(id);
        SavePlan(tree);
        SetStatus("Plan değişikliği geri alındı (" + SkillTreeIds.TreeDisplayName(tree) + ").");
        dirty = true;
    }

    /// <summary>S10: planin toplu onay penceresi. Normal tekli alim ve K24 cift tik aynen surer.</summary>
    private void OpenPlanConfirm()
    {
        SkillTreeManager m = SkillTreeManager.Instance;
        if (m == null || PlanOf(TreeId).Count == 0) { SetStatus("Onaylanacak plan yok."); return; }
        planConfirm = true;
        planFingerprint = m.PlanFingerprint();
        respecStep = 1;
        dialog.SetActive(true);
        RefreshDialog();
    }

    private void RefreshPlanDialog()
    {
        SkillTreeManager m = SkillTreeManager.Instance;
        var ids = new List<string>(PlanOf(TreeId));
        PlanResult r = m.Simulate(ids, false);
        dialogTitle.text = "PLANI ONAYLA  ·  " + SkillTreeUiText.TrUpper(SkillTreeIds.TreeDisplayName(TreeId));
        var sb = new StringBuilder(512);
        string block = null;
        if (!editable) block = "Perk'ler yalnız Hub'da, Mühür Sunağı'nda alınır.";
        else if (!r.ok) block = r.pointsLeft < 0 ? (-r.pointsLeft) + " puan eksik; plan şimdi alınamaz." : "Plandaki bazı perk'lerin ön koşulu ya da dal/form kuralı sağlanmıyor.";
        sb.Append("Alınacak sıra (ön koşullar gözetildi):\n");
        foreach (string id in r.order)
        {
            PerkDef d = PerkCatalog.Get(id);
            if (d == null) continue;
            sb.Append("  ").Append(d.name).Append("  <color=#A3A3A3>(").Append(SkillTreeIds.KindDisplayName(d.kind)).Append(", ")
              .Append(SkillTreeRules.Cost(d.kind)).Append(" puan)</color>\n");
        }
        foreach (PlanIssue b in r.blocked)
        {
            PerkDef d = PerkCatalog.Get(b.perkId);
            sb.Append("  <color=#EF4444>").Append(d != null ? d.name : b.perkId).Append(" · ").Append(SkillTreeUiText.ReasonText(b.reason)).Append("</color>\n");
        }
        sb.Append("\nToplam bedel: <b>").Append(r.totalCost).Append(" puan</b>  ·  boşta: ").Append(r.pointsBefore)
          .Append("  ·  onaydan sonra: <b>").Append(r.pointsLeft).Append("</b>");
        sb.Append("\nHepsi birlikte alınır ya da hiçbiri: kısmi alım olmaz. Onaya kadar puan harcanmaz.");
        if (block != null) sb.Append("\n\n<color=#EF4444>").Append(block).Append("</color>");
        dialogBody.text = sb.ToString();
        dialogConfirm.gameObject.SetActive(block == null);
        SetLabel(dialogConfirm, "Planı onayla · " + r.order.Count + " perk  [Enter]");
    }

    private void ConfirmPlanBatch()
    {
        SkillTreeManager m = SkillTreeManager.Instance;
        if (m == null) { CloseDialog(); return; }
        string tree = TreeId;
        var ids = new List<string>(PlanOf(tree));
        SkillTreeRules.BatchOutcome o = m.UnlockBatch(ids, planFingerprint, out List<string> bought, out PlanResult _);
        CloseDialog();
        switch (o)
        {
            case SkillTreeRules.BatchOutcome.Ok:
            {
                HashSet<string> p = PlanOf(tree);
                draft.Record(tree, p);
                foreach (string id in bought) p.Remove(id);
                SavePlan(tree);
                SetStatus(bought.Count + " perk alındı. Plan uygulandı.");
                break;
            }
            case SkillTreeRules.BatchOutcome.Changed:
                SetStatus("Durum onay sırasında değişti; hiçbir puan harcanmadı. Planı yeniden onayla.");
                break;
            case SkillTreeRules.BatchOutcome.NotEditable:
                SetStatus("Perk'ler yalnız Hub'da alınır; hiçbir puan harcanmadı.");
                break;
            case SkillTreeRules.BatchOutcome.Empty:
                SetStatus("Planda alınacak perk kalmadı.");
                break;
            default:
                SetStatus("Plan artık geçerli değil; hiçbir puan harcanmadı.");
                break;
        }
        dirty = true;
    }

    private void ClearPlan()
    {
        HashSet<string> p = PlanOf(TreeId);
        if (p.Count > 0) draft.Record(TreeId, p);
        p.Clear();
        SavePlan(TreeId);
        SetStatus("Plan temizlendi.");
        dirty = true;
    }

    private void SetStatus(string s)
    {
        status = s;
        statusUntil = Time.unscaledTime + 5f;
        if (statusText != null) statusText.text = s;
    }

    private void ShowMessage(string s)
    {
        if (messageOverlay == null) return;
        messageText.text = s;
        messageOverlay.SetActive(true);
    }

    // ================================================================ yakinlastirma / kaydirma
    private void SetZoom(float z, Vector2 aroundLocal, bool aroundPoint)
    {
        z = Mathf.Clamp(z, MinZoom, MaxZoom);
        if (aroundPoint) pan = aroundLocal - (aroundLocal - pan) * (z / zoom);
        else pan *= z / zoom;
        zoom = z;
        content.localScale = new Vector3(zoom, zoom, 1f);
        SetPan(pan);
        if (View != null) View.SetZoom(zoom, ctx);
    }

    private void SetPan(Vector2 p)
    {
        float lim = SealLayout.Extent * SealView.R * zoom;
        pan = new Vector2(Mathf.Clamp(p.x, -lim, lim), Mathf.Clamp(p.y, -lim, lim));
        content.anchoredPosition = pan;
    }

    private void FitToScreen()
    {
        if (viewport == null) return;
        Rect r = viewport.rect;
        if (r.width < 10f || r.height < 10f) { pendingFit = 2; return; }
        fitted = r.size;
        float box = SealLayout.Extent * SealView.R * 2f + 72f; // alttaki evre yazisi (merkez -20, yari boy 11) icin yer
        // UI-03C-R2: muhur ekran yuksekligini kullanir. UI-07: yandaki dugum adlari dar oranda kesilmesin diye genislikte pay var.
        float z = Mathf.Min(r.width / (box + 130f), r.height / box);
        zoom = Mathf.Clamp(z, MinZoom, MaxZoom);
        pan = Vector2.zero;
        content.localScale = new Vector3(zoom, zoom, 1f);
        content.anchoredPosition = pan;
        if (View != null) View.SetZoom(zoom, ctx);
    }

    private void OnViewportDrag(Vector2 screenDelta)
    {
        doubleClick.Reset(); // surukleme iki tikin arasina girdiyse cift tik sayilmaz
        float s = canvas != null ? canvas.scaleFactor : 1f;
        SetPan(pan + screenDelta / Mathf.Max(0.01f, s));
    }

    private void OnViewportScroll(Vector2 screenPos, float sign)
    {
        doubleClick.Reset();
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, screenPos, null, out local)) local = Vector2.zero;
        local -= viewport.rect.center;
        SetZoom(zoom * (sign > 0f ? 1.12f : 1f / 1.12f), local, true);
    }

    // ================================================================ kart
    private void RefreshCard()
    {
        string id = ctx.FocusId;
        PerkDef d = PerkCatalog.Get(id);
        bool has = d != null && d.tree == TreeId;
        cardGlyph.gameObject.SetActive(has);
        cardGlyphBg.gameObject.SetActive(has);
        cardGlyphEdge.gameObject.SetActive(has);
        Color tree = PerkGlyphFactory.TreeColor(TreeId);
        cardEmblem.gameObject.SetActive(!has);
        cardBand.gameObject.SetActive(has);
        if (cardRim != null) cardRim.color = Color.Lerp(Color.white, tree, 0.25f);
        RefreshChain(has ? d : null, tree);
        LayoutHead(has ? d.spec : null);
        if (!has)
        {
            cardEmblem.texture = PerkGlyphFactory.Emblem(TreeId);
            cardEmblem.color = tree;
            cardTitle.text = SkillTreeIds.TreeDisplayName(TreeId) + " Mührü";
            cardSub.text = "Bir perk'in üzerine gel ya da tıkla.";
            cardBody.text = Overview();
            buyButton.gameObject.SetActive(false);
            specButton.gameObject.SetActive(false);
            planButton.gameObject.SetActive(false);
            favButton.gameObject.SetActive(false);
            LayoutCard(false);
            return;
        }

        SealNodeState st = View.StateOf(d.id);
        cardGlyphBg.sprite = PerkGlyphFactory.Frame(d.kind, true);
        cardGlyphEdge.sprite = PerkGlyphFactory.Frame(d.kind, false);
        cardGlyphBg.color = Color.Lerp(TempoUITheme.Hex(0x0E0E10), tree, st == SealNodeState.Owned ? 0.42f : 0.12f);
        cardGlyphEdge.color = tree;
        cardGlyph.texture = PerkGlyphFactory.Rune(d.id);
        cardGlyph.color = PerkGlyphFactory.HasIllustration(d.id) ? Color.white : TempoUITheme.TextBright;

        cardTitle.text = d.name;
        string kind = SkillTreeIds.KindDisplayName(d.kind);
        cardSub.text = SkillTreeIds.TreeDisplayName(d.tree) + "  ·  " + kind + (d.spec != null ? "  ·  " + SkillTreeIds.SpecDisplayName(d.spec) + " dalı" : "  ·  çekirdek");

        Color stateColor = StateColor(st, tree);
        cardState.text = SkillTreeUiText.StateLabel(st);
        cardState.color = Color.Lerp(stateColor, Color.white, 0.25f);
        cardBandRim.color = TempoUITheme.WithAlpha(stateColor, 0.75f);
        cardCost.text = "<color=#E8B64C>◆ <b>" + SkillTreeRules.Cost(d.kind) + "</b></color>  Beceri Puanı";
        const string Section = "<color=#E8B64C><size=108%>";
        StringBuilder sb = new StringBuilder(512);
        sb.Append("<color=#F1F0F5>").Append(d.description).Append("</color>\n");
        if (ctx.plan.Contains(d.id) || favourites.Contains(d.id))
            sb.Append(ctx.plan.Contains(d.id) ? "<color=#22D3EE>planda</color>   " : string.Empty).Append(favourites.Contains(d.id) ? "<color=#FACC15>★ favori</color>" : string.Empty).Append('\n');
        string why = StateExplanation(d, st);
        if (why.Length > 0) sb.Append("<size=88%><color=#B9B2C9>").Append(why).Append("</color></size>\n");

        if (d.kind == PerkKind.Buyuk || d.kind == PerkKind.Ustalik)
        {
            sb.Append(Section).Append("Ön koşullar</size></color>\n");
            AppendPrereqs(sb, d);
        }

        string trig = SkillTreeUiText.TriggerLine(d.id);
        sb.Append(Section).Append("Tetikleme</size></color>\n").Append(trig.Length > 0 ? trig : "Henüz tanımlı değil.").Append('\n');
        sb.Append("<size=88%><color=#B9B2C9>Uyumlu: ").Append(Systems(d.tree)).Append("</color></size>");
        if (d.kind == PerkKind.Yan) sb.Append("\n<size=88%><color=#B9B2C9>Yan perk: dal seçimine bakmadan alınabilir.</color></size>");
        cardBody.text = sb.ToString();

        bool canBuy = editable && st == SealNodeState.Purchasable;
        buyButton.gameObject.SetActive(canBuy);
        SetLabel(buyButton, "Perki Aç  ·  " + SkillTreeRules.Cost(d.kind) + " Puan");

        bool specApplicable = d.spec != null && editable && st != SealNodeState.InactiveForm;
        specButton.gameObject.SetActive(specApplicable);
        if (specApplicable)
        {
            SkillPerkBook book = ctx.state.Book(TreeId);
            bool chosen = book != null && book.activeSpecId == d.spec;
            SetLabel(specButton, chosen ? "Dal seçimini kaldır" : "Bu dalı seç: " + SkillTreeIds.SpecDisplayName(d.spec));
        }
        planButton.gameObject.SetActive(st != SealNodeState.Owned);
        SetLabel(planButton, ctx.plan.Contains(d.id) ? "Plandan çıkar  [Boşluk]" : "Plana ekle  [Boşluk]");
        favButton.gameObject.SetActive(true);
        SetLabel(favButton, favourites.Contains(d.id) ? "Favoriden çıkar  [Y]" : "Favori  [Y]");
        LayoutCard(true);
    }

    private string Overview()
    {
        SkillPerkBook book = ctx.state.Book(TreeId);
        int level = ctx.rules.GetLevel(ctx.state, TreeId);
        StringBuilder sb = new StringBuilder(256);
        sb.Append("<color=#B9B2C9>Seviye</color><pos=52%><b>").Append(level).Append("</b> / 25\n");
        sb.Append("<color=#B9B2C9>Boşta</color><pos=52%><color=#E8B64C>◆ <b>").Append(ctx.rules.AvailablePoints(ctx.state, TreeId)).Append("</b></color> Beceri Puanı\n");
        sb.Append("<color=#B9B2C9>Harcanan</color><pos=52%>").Append(ctx.rules.SpentPoints(ctx.state, TreeId)).Append('\n');
        string spec = book != null ? book.activeSpecId : string.Empty;
        sb.Append("<color=#B9B2C9>Seçili dal</color><pos=52%>").Append(string.IsNullOrEmpty(spec) ? "yok" : "<b>" + SkillTreeIds.SpecDisplayName(spec) + "</b>").Append("\n\n");
        sb.Append("<color=#E8B64C><size=108%>Mühür nasıl okunur</size></color>\n");
        sb.Append("Merkezde 5 Temel perk durur. Dış mühür üç dala bölünür; her dalda 4 Büyük perk ve kenarda 1 Ustalık mührü vardır.\n");
        sb.Append("Büyük ve Ustalık yalnız seçili dalda alınır. Yan perk'ler her dalda açıktır.");
        if (SkillTreeIds.IsFormTree(TreeId)) sb.Append("\nİnsan ve İblis ağaçları form seviyesini ve puanını paylaşır; yalnız aktif formun ağacı düzenlenir.");
        return sb.ToString();
    }

    private string StateExplanation(PerkDef d, SealNodeState st)
    {
        switch (st)
        {
            case SealNodeState.Owned: return SkillTreeIds.IsFormTree(d.tree) && SkillTreeIds.FormOfTree(d.tree) != ctx.form ? "Alınmış ama pasif: bu form şu an etkin değil." : "Oynanışta etkin.";
            case SealNodeState.Purchasable: return editable ? "Hemen alınabilir." : "Hub'da alınabilir (burada yalnız inceleme).";
            case SealNodeState.NotEnoughPoints: return "Yeterli puan yok; ağaç seviyesi arttıkça puan gelir.";
            case SealNodeState.MissingPrerequisite: return "Önce ön koşulları tamamla.";
            case SealNodeState.LockedBranch: return "Başka bir dal seçili; bu dalın Büyük ve Ustalık perk'leri kilitli.";
            case SealNodeState.InactiveForm: return "Bu ağaç aktif formun ağacı değil. Hikâye ilerledikçe ve Çatlak Ayna ile form değişir.";
            default: return "Bu perk'in davranışı bu dalgada oyuna bağlanmadı; satın alınamaz.";
        }
    }

    private void AppendPrereqs(StringBuilder sb, PerkDef d)
    {
        SkillPerkBook book = ctx.state.Book(d.tree);
        if (d.kind == PerkKind.Temel || d.kind == PerkKind.Yan) return;
        if (d.kind == PerkKind.Buyuk)
        {
            int temel = 0;
            foreach (PerkDef p in PerkCatalog.Select(d.tree, PerkKind.Temel)) if (book.Has(p.id)) temel++;
            Req(sb, temel >= SkillTreeRules.MinTemelForBuyuk, "En az " + SkillTreeRules.MinTemelForBuyuk + " Temel perk (" + temel + " / 5)");
            if (d.order > 0)
            {
                PerkDef prev = PerkCatalog.Select(d.tree, PerkKind.Buyuk, d.spec)[d.order - 1];
                Req(sb, book.Has(prev.id), prev.name + " (zincirde önceki Büyük)");
            }
        }
        else
        {
            foreach (PerkDef p in PerkCatalog.Select(d.tree, PerkKind.Buyuk, d.spec)) Req(sb, book.Has(p.id), p.name);
        }
        bool branchOk = string.IsNullOrEmpty(book.activeSpecId) || book.activeSpecId == d.spec;
        Req(sb, branchOk, "Dal: " + SkillTreeIds.SpecDisplayName(d.spec) + (string.IsNullOrEmpty(book.activeSpecId) ? " (ilk Büyük alımında seçilir)" : string.Empty));
    }

    private static void Req(StringBuilder sb, bool met, string text)
    {
        sb.Append(met ? "<color=#22D3EE>✓</color>  " : "<color=#F08A8A>◇</color>  ").Append(text).Append('\n');
    }

    private static string Systems(string tree)
    {
        switch (tree)
        {
            case SkillTreeIds.Dash: return "Dash, kaçınma, konumsal açıklık, Tempo";
            case SkillTreeIds.Parry: return "Parry, Clash, denge/gard, mermi saptırma";
            case SkillTreeIds.Cadence: return "Ölçü kalıpları, Nabız, Tempo kaybı";
            case SkillTreeIds.Overdrive: return "Tempo kademeleri, risk ve güç";
            case SkillTreeIds.Human: return "İnsan formu, İnsan Kalbi, iyileşme";
            default: return "İblis formu, İblis Kalbi, kan kabulü, can çalma";
        }
    }

    private static Color StateColor(SealNodeState st, Color tree)
    {
        switch (st)
        {
            case SealNodeState.Owned: return tree;
            case SealNodeState.Purchasable: return TempoUITheme.Cyan;
            case SealNodeState.NotLive: return TempoUITheme.Crimson;
            default: return TempoUITheme.TextMuted;
        }
    }

    private static string Hex(Color c) { return ColorUtility.ToHtmlStringRGB(c); }

    private static void SetLabel(Button b, string text)
    {
        TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
        if (t != null) t.text = KeyCap(text);
    }

    /// <summary>"Ad  [F]" etiketindeki kisayolu kucuk yazar (koseli ayrac gorunmez).</summary>
    private static string KeyCap(string text)
    {
        int i = text.IndexOf("  [", StringComparison.Ordinal);
        if (i < 0 || !text.EndsWith("]", StringComparison.Ordinal)) return text;
        return text.Substring(0, i) + "  <size=78%><color=#C9A24A>" + text.Substring(i + 3, text.Length - i - 4) + "</color></size>";
    }

    // ================================================================ sol panel ve plan cubugu
    private void RefreshLeft()
    {
        Color tree = PerkGlyphFactory.TreeColor(TreeId);
        for (int i = 0; i < stateChips.Count; i++) stateChips[i].Set((int)ctx.stateFilter == i, TempoUITheme.Gold);
        for (int i = 0; i < kindChips.Count; i++) kindChips[i].Set(ctx.kinds[i], TempoUITheme.Gold);
        planChip.Set(planMode, TempoUITheme.Cyan);
    }

    private void RefreshPlanBar()
    {
        HashSet<string> p = ctx.plan;
        SkillTreeManager m = SkillTreeManager.Instance;
        if (p.Count == 0 || m == null)
        {
            planText.text = (planMode ? "<color=#22D3EE>PLAN KİPİ AÇIK</color>  ·  " : string.Empty) +
                            "Plan boş. P ile plan kipini aç ve perk'lere tıklayarak işaretle; puan harcanmaz.";
            return;
        }
        List<string> ids = new List<string>(p);
        PlanResult now = m.Simulate(ids, false);
        PlanResult max = m.Simulate(ids, true);
        StringBuilder sb = new StringBuilder(256);
        if (planMode) sb.Append("<color=#22D3EE>PLAN KİPİ AÇIK</color>  ·  ");
        sb.Append("Plan: <b>").Append(p.Count).Append("</b> perk, toplam <b>").Append(now.totalCost).Append("</b> puan  ·  boşta ").Append(now.pointsBefore).Append("  ·  ");
        if (now.ok) sb.Append("<color=#22D3EE>şimdi sığar</color>");
        else if (now.pointsLeft < 0) sb.Append("<color=#EF4444>").Append(-now.pointsLeft).Append(" puan eksik</color>");
        else sb.Append("<color=#EF4444>şimdi alınamaz</color>");
        sb.Append("  ·  25. seviyede: ").Append(max.ok ? "<color=#22D3EE>uygun</color>" : "<color=#EF4444>uygun değil</color>");
        int notLive = 0, other = 0;
        for (int i = 0; i < max.blocked.Count; i++) { if (max.blocked[i].reason == UnlockReason.NotImplemented) notLive++; else other++; }
        if (notLive > 0) sb.Append(" (").Append(notLive).Append(" perk bu dalgada etkin değil)");
        if (other > 0) sb.Append(" (").Append(other).Append(" perk dal/form kuralına takılıyor)");
        planText.text = sb.ToString();
    }

    // ================================================================ karsilastirma
    private void SetCompare(bool on)
    {
        compareOpen = on;
        compareOverlay.SetActive(on);
        if (on)
        {
            SkillPerkBook book = ctx.state != null ? ctx.state.Book(TreeId) : null;
            int active = book != null ? SkillTreeIds.SpecIndex(book.activeSpecId) : -1;
            if (active >= 0) { compareA = active; compareB = (active + 1) % 3; }
            RebuildCompare();
        }
    }

    private void RebuildCompare()
    {
        if (!BuildContext()) return;
        compareTitle.text = "DAL KARŞILAŞTIRMA  ·  " + SkillTreeUiText.TrUpper(SkillTreeIds.TreeDisplayName(TreeId));
        Color tree = PerkGlyphFactory.TreeColor(TreeId);
        string[] specs = SkillTreeIds.SpecsOf(TreeId);
        for (int i = 0; i < 3; i++)
        {
            compareChipsA[i].Set(i == compareA, tree);
            compareChipsB[i].Set(i == compareB, tree);
            compareChipsA[i].label.text = SkillTreeIds.SpecDisplayName(specs[i]);
            compareChipsB[i].label.text = SkillTreeIds.SpecDisplayName(specs[i]);
        }
        for (int i = compareCols.childCount - 1; i >= 0; i--) Destroy(compareCols.GetChild(i).gameObject);
        BuildCompareColumn(specs[compareA], -1f);
        BuildCompareColumn(specs[compareB], 1f);
    }

    private void BuildCompareColumn(string spec, float side)
    {
        const float colW = 700f;
        RectTransform col = NewRect("Col_" + spec, compareCols);
        col.anchorMin = col.anchorMax = new Vector2(0.5f, 1f);
        col.pivot = new Vector2(0.5f, 1f);
        col.sizeDelta = new Vector2(colW, 700f);
        col.anchoredPosition = new Vector2(side * (colW * 0.5f + 20f), 0f);
        Color tree = PerkGlyphFactory.TreeColor(TreeId);
        SkillPerkBook book = ctx.state.Book(TreeId);
        bool chosen = book != null && book.activeSpecId == spec;

        // UI-03E: dal secim alani: sagda dalin sanati, solunda adi ve Ustaligin vaadi.
        IList<PerkDef> mastery = PerkCatalog.Select(TreeId, PerkKind.Ustalik, spec);
        const float bannerH = 116f, artW = bannerH * SpecializationArt.Aspect;
        Image art = SpecializationArt.Create(col, "SpecArt");
        Place(art.rectTransform, colW - artW, 4f, artW, bannerH);
        SpecializationArt.Show(art, spec);
        TMP_Text head = NewText(col, 28f, TempoUITheme.FontRole.Display, tree);
        head.text = SkillTreeUiText.TrUpper(SkillTreeIds.SpecDisplayName(spec)) + (chosen ? "  · SEÇİLİ" : string.Empty);
        Place(head.rectTransform, 0f, -4f, colW - artW - 8f, 36f);
        if (mastery.Count > 0)
        {
            TMP_Text promise = NewText(col, 16f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
            promise.richText = true;
            promise.textWrappingMode = TextWrappingModes.Normal;
            promise.overflowMode = TextOverflowModes.Ellipsis;
            promise.text = "<color=#E8B64C>" + mastery[0].name + "</color>\n" + mastery[0].description;
            Place(promise.rectTransform, 0f, -42f, colW - artW - 8f, 70f);
        }

        IList<PerkDef> perks = PerkCatalog.ForSpec(spec);
        // sira: 4 Buyuk, Ustalik, 3 Yan (katalog sirasi zaten boyle)
        int total = 0, owned = 0, live = 0;
        float y = -bannerH;
        for (int i = 0; i < perks.Count; i++)
        {
            PerkDef d = perks[i];
            SealNodeState st = SkillTreeUiText.Resolve(ctx.rules, ctx.state, d, ctx.form);
            int cost = SkillTreeRules.Cost(d.kind);
            total += cost;
            if (st == SealNodeState.Owned) owned++;
            if (ctx.rules.IsLive(d)) live++;

            RectTransform row = NewRect("Row_" + d.id, col);
            Place(row, 0f, y, colW, 68f);
            var bg = row.gameObject.AddComponent<Image>();
            bg.sprite = TempoUITheme.RoundedBox; bg.type = Image.Type.Sliced;
            bg.color = TempoUITheme.WithAlpha(TempoUITheme.PanelHigh, 0.95f);
            bg.raycastTarget = false;

            var frameImg = NewRect("Frame", row).gameObject.AddComponent<Image>();
            frameImg.sprite = PerkGlyphFactory.Frame(d.kind, false);
            frameImg.color = tree;
            frameImg.raycastTarget = false;
            Place(frameImg.rectTransform, 10f, -6f, 56f, 56f);
            var rune = NewRect("Rune", row).gameObject.AddComponent<RawImage>();
            rune.texture = PerkGlyphFactory.Rune(d.id);
            rune.color = PerkGlyphFactory.HasIllustration(d.id) ? Color.white : TempoUITheme.WithAlpha(tree, 0.95f);
            rune.raycastTarget = false;
            Place(rune.rectTransform, 20f, -16f, 36f, 36f);

            TMP_Text name = NewText(row, 19f, TempoUITheme.FontRole.Body, TempoUITheme.TextBright);
            name.richText = true;
            name.text = "<b>" + d.name + "</b>  <color=#A3A3A3>" + SkillTreeIds.KindDisplayName(d.kind) + " · " + cost + " puan · " + SkillTreeUiText.StateLabel(st) + "</color>";
            Place(name.rectTransform, 78f, -5f, colW - 90f, 26f);
            TMP_Text desc = NewText(row, 15f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
            desc.textWrappingMode = TextWrappingModes.Normal;
            desc.overflowMode = TextOverflowModes.Ellipsis;
            desc.text = d.description;
            Place(desc.rectTransform, 78f, -30f, colW - 90f, 37f);
            y -= 72f;
        }
        TMP_Text foot = NewText(col, 17f, TempoUITheme.FontRole.Body, TempoUITheme.TextMuted);
        foot.richText = true;
        foot.text = "Dal toplamı: <b>" + total + "</b> puan  ·  alınmış " + owned + " / " + perks.Count + "  ·  bu dalgada etkin " + live + " / " + perks.Count;
        foot.textWrappingMode = TextWrappingModes.NoWrap;
        foot.overflowMode = TextOverflowModes.Ellipsis; // sutun disina tasip yandaki toplama binmesin
        Place(foot.rectTransform, 0f, y - 4f, colW, 26f);
    }

    // ================================================================ respec
    private void OpenRespec()
    {
        planConfirm = false;
        respecStep = 1;
        dialog.SetActive(true);
        RefreshDialog();
    }

    private void CloseDialog()
    {
        respecStep = 0;
        planConfirm = false;
        dialog.SetActive(false);
    }

    private void RefreshDialog()
    {
        SkillTreeManager m = SkillTreeManager.Instance;
        if (m == null || !BuildContext()) { CloseDialog(); return; }
        if (planConfirm) { RefreshPlanDialog(); return; }
        SkillPerkBook book = ctx.state.Book(TreeId);
        int spent = ctx.rules.SpentPoints(ctx.state, TreeId);
        int cost = m.RespecCost(TreeId);
        int gold = SaveManager.Instance != null && SaveManager.Instance.data != null ? SaveManager.Instance.data.totalGold : 0;
        bool formOk = !SkillTreeIds.IsFormTree(TreeId) || SkillTreeIds.FormOfTree(TreeId) == ctx.form;

        dialogTitle.text = "AĞACI SIFIRLA  ·  " + SkillTreeUiText.TrUpper(SkillTreeIds.TreeDisplayName(TreeId));
        StringBuilder sb = new StringBuilder(512);
        string block = null;
        if (!editable) block = "Sıfırlama yalnız Hub'da, Mühür Sunağı'nda yapılır.";
        else if (!formOk) block = "Bu ağaç aktif formun ağacı değil; sıfırlanamaz.";
        else if (spent <= 0) block = "Bu ağaçta iade edilecek puan yok.";
        else if (gold < cost) block = "Yetersiz altın: " + cost + " gerekli, elinde " + gold + ".";

        sb.Append("İade edilecek perk'ler:\n");
        int listed = 0;
        if (book != null)
            for (int i = 0; i < book.unlockedPerkIds.Count; i++)
            {
                PerkDef d = PerkCatalog.Get(book.unlockedPerkIds[i]);
                if (d == null || d.tree != TreeId) continue;
                sb.Append("  ").Append(d.name).Append("  <color=#A3A3A3>(").Append(SkillTreeIds.KindDisplayName(d.kind)).Append(", ")
                  .Append(SkillTreeRules.Cost(d.kind)).Append(" puan)</color>\n");
                listed++;
            }
        if (listed == 0) sb.Append("  <color=#A3A3A3>yok</color>\n");
        sb.Append("\nGeri dönen puan: <b>").Append(spent).Append("</b>");
        if (book != null && !string.IsNullOrEmpty(book.activeSpecId))
            sb.Append("\nUzmanlaşma temizlenir: <b>").Append(SkillTreeIds.SpecDisplayName(book.activeSpecId)).Append("</b> (parça yeniden kopar)");
        sb.Append("\nBedel: <b>").Append(cost).Append(" altın</b>  ·  elindeki altın: ").Append(gold);
        sb.Append("\nSeviye ve XP korunur.");
        if (block != null) sb.Append("\n\n<color=#EF4444>").Append(block).Append("</color>");
        else if (respecStep == 2) sb.Append("\n\n<color=#EF4444><b>Son onay:</b> bu işlem geri alınamaz; ").Append(cost).Append(" altın harcanacak.</color>");
        dialogBody.text = sb.ToString();
        dialogConfirm.gameObject.SetActive(block == null);
        SetLabel(dialogConfirm, respecStep == 2 ? "Evet, sıfırla  [Enter]" : "Devam  [Enter]");
    }

    private void DialogConfirm()
    {
        if (!dialogConfirm.gameObject.activeSelf) return;
        if (planConfirm) { ConfirmPlanBatch(); return; }
        if (respecStep == 1) { respecStep = 2; RefreshDialog(); return; }
        SkillTreeManager m = SkillTreeManager.Instance;
        if (m == null) { CloseDialog(); return; }
        string reason;
        int refunded = m.Respec(TreeId, out reason);
        CloseDialog();
        SetStatus(refunded >= 0 ? "Ağaç sıfırlandı: " + refunded + " puan geri döndü." : "Sıfırlanamadı: " + reason);
        dirty = true;
    }

    // ================================================================ kalici kolayliklar (PlayerPrefs)
    private HashSet<string> PlanOf(string tree)
    {
        HashSet<string> s;
        if (plans.TryGetValue(tree, out s)) return s;
        s = new HashSet<string>(SkillTreeUiText.DecodeIds(TbPrefs.GetString(PrefPlan + tree, string.Empty)));
        plans[tree] = s;
        return s;
    }

    private void SavePlan(string tree)
    {
        TbPrefs.SetString(PrefPlan + tree, SkillTreeUiText.EncodeIds(PlanOf(tree)));
        TbPrefs.Save();
    }

    private HashSet<string> SeenOf(string tree)
    {
        HashSet<string> s;
        if (seen.TryGetValue(tree, out s)) return s;
        s = new HashSet<string>(SkillTreeUiText.DecodeIds(TbPrefs.GetString(PrefSeen + tree, string.Empty)));
        seen[tree] = s;
        return s;
    }

    /// <summary>Su an alinabilir perk'ler "goruldu" sayilir; sonraki acilista yalniz yeni erisilenler YENI rozeti alir.</summary>
    private void MarkSeen(string tree)
    {
        if (!editable || ctx.rules == null || ctx.state == null) return;
        HashSet<string> s = SeenOf(tree);
        int before = s.Count;
        IList<PerkDef> perks = PerkCatalog.ForTree(tree);
        for (int i = 0; i < perks.Count; i++)
            if (SkillTreeUiText.Resolve(ctx.rules, ctx.state, perks[i], ctx.form) == SealNodeState.Purchasable) s.Add(perks[i].id);
        if (s.Count == before) return;
        TbPrefs.SetString(PrefSeen + tree, SkillTreeUiText.EncodeIds(s));
        TbPrefs.Save();
    }

    private void LoadFavourites()
    {
        favourites.Clear();
        foreach (string id in SkillTreeUiText.DecodeIds(TbPrefs.GetString(PrefFav, string.Empty))) favourites.Add(id);
    }

    // ================================================================ kurulum
    private const float MiniR = 70f;

    private void Build()
    {
        var canvasGo = new GameObject("Canvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        canvasGo.AddComponent<TempoThemeIgnore>();
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 196;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        root = new GameObject("Root", typeof(RectTransform));
        root.transform.SetParent(canvasGo.transform, false);
        Stretch((RectTransform)root.transform);
        var rootImg = root.AddComponent<Image>();
        rootImg.color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.96f);
        // UI-03C P25: muhur ve agac atmosferi (uzak plan + sis + kenar dekoru); sayfaya gore biri gorunur.
        treeBack = UIScreenArt.Backdrop(root.transform, "tree", TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.35f));
        sealsBack = UIScreenArt.Backdrop(root.transform, "seals", TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.35f));

        BuildHeader();
        BuildSelector();
        BuildSealPage();
        BuildCompare();
        BuildDialog();
        BuildMessage();
    }

    private void BuildHeader()
    {
        RectTransform rt = (RectTransform)root.transform;
        eyebrow = NewText(rt, 16f, TempoUITheme.FontRole.Heading, TempoUITheme.Gold); // UI-03C-R: neon camgobegi yerine altin
        eyebrow.characterSpacing = 8f;
        PlaceTop(eyebrow.rectTransform, 40f, -22f, 900f, 22f);
        title = NewText(rt, 46f, TempoUITheme.FontRole.Title, TempoUITheme.Ivory); // UI-03C-R: Cinzel baslik dili
        PlaceTop(title.rectTransform, 40f, -44f, 900f, 54f);

        modeLine = NewText(rt, 18f, TempoUITheme.FontRole.Body, TempoUITheme.TextMuted);
        modeLine.richText = true;
        modeLine.alignment = TextAlignmentOptions.TopRight;
        var mr = modeLine.rectTransform;
        mr.anchorMin = mr.anchorMax = new Vector2(1f, 1f);
        mr.pivot = new Vector2(1f, 1f);
        mr.sizeDelta = new Vector2(1000f, 26f);
        mr.anchoredPosition = new Vector2(-212f, -34f);

        Button close = MakeButton(rt, "Kapat  [Esc]", TempoButtonFX.Variant.Danger, Close, 164f, 48f);
        var cr = (RectTransform)close.transform;
        cr.anchorMin = cr.anchorMax = new Vector2(1f, 1f);
        cr.pivot = new Vector2(1f, 1f);
        cr.anchoredPosition = new Vector2(-28f, -22f);

        RectTransform dr = AtelierKit.Divider(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), 20f, 0.85f).rectTransform;
        dr.pivot = new Vector2(0f, 0.5f);
        dr.sizeDelta = new Vector2(560f, 20f);
        dr.anchoredPosition = new Vector2(36f, -106f);
    }

    private RectTransform PageRect(string name)
    {
        RectTransform rt = NewRect(name, root.transform);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(0f, 0f); rt.offsetMax = new Vector2(0f, -108f);
        return rt;
    }

    private void BuildSelector()
    {
        RectTransform page = PageRect("Selector");
        selectorPage = page.gameObject;
        RectTransform cards = OranUyumu.WidthFit(page, "Cards", 1866f); // UI-07: 16:10 ve 5:4'te kenar kartlari kesilmez
        for (int i = 0; i < 6; i++)
        {
            int captured = i;
            string tree = SkillTreeIds.AllTrees[i];
            Color c = PerkGlyphFactory.TreeColor(tree);
            Medallion md = new Medallion();
            RectTransform card = NewRect("Medallion_" + tree, cards);
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            // UI-03C-R: kartlar ve muhurler buyudu, grup yukari kaydi (ustteki bos sarmasik bandi daraldi).
            card.sizeDelta = new Vector2(590f, 326f);
            card.anchoredPosition = new Vector2(((i % 3) - 1) * 614f, i < 3 ? 196f : -152f);
            // UI-03: kirik tas kart; metal/obsidyen kit cercevesi (P1 susleri), odakta agac rengi kenar.
            var bg = card.gameObject.AddComponent<Image>();
            bg.color = Color.clear;
            var stone = TempoFrame.Create(card, "Stone", FrameStyle.Sub, tree == SkillTreeIds.Human ? FrameTone.Human : tree == SkillTreeIds.Demon ? FrameTone.Demon : FrameTone.Default, true);
            TempoCanvasFactory.Stretch((RectTransform)stone.transform);
            var btn = card.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => OpenSeal(captured));
            var hover = card.gameObject.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entry.callback.AddListener(_ => { selectorFocus = captured; if (ctx.state != null) RefreshSelector(); });
            hover.triggers.Add(entry);
            md.rect = card;
            var frame = NewRect("Frame", card).gameObject.AddComponent<Image>();
            Stretch(frame.rectTransform);
            frame.sprite = TempoUITheme.RoundedFrame; frame.type = Image.Type.Sliced;
            frame.raycastTarget = false;
            md.frame = frame;

            // kucuk kirik muhur
            RectTransform mini = NewRect("MiniSeal", card);
            mini.anchorMin = mini.anchorMax = new Vector2(0f, 0.5f);
            // UI-03B (konsept 01): muhur kartin sol yarisini doldurur; numara merkezde, P12 simgesi ust parcada.
            mini.anchoredPosition = new Vector2(156f, -6f);
            mini.localScale = Vector3.one * 1.44f;
            md.mini = mini;
            // UI-03C P20: Astra'nin tas muhru varsa prosedurel parcalarin yerine o. Sanat kutusu 448 px; P12 (224,100) 155 px,
            // seviye merkezde. Damar maskesi agac rengiyle boyanir (pasif 0.27), etkinlik dis kenari odakta acilir.
            bool sealArt = UIScreenArt.Has("p20_" + tree + "_stone");
            float k = SealArtPx / 448f;
            if (sealArt)
            {
                mini.anchoredPosition = new Vector2(150f, 0f);
                mini.localScale = Vector3.one;
                md.wake = UIScreenArt.Layer(mini, "p20_wake", Vector2.one * SealArtPx, TempoUITheme.WithAlpha(c, 0f), "Wake");
                md.stone = UIScreenArt.Layer(mini, "p20_" + tree + "_stone", Vector2.one * SealArtPx, Color.white, "Stone");
                md.vein = UIScreenArt.Layer(mini, "p20_" + tree + "_vein", Vector2.one * SealArtPx, TempoUITheme.WithAlpha(c, 0.27f), "Vein");
            }
            var halo = NewRect("Halo", mini).gameObject.AddComponent<Image>();
            halo.sprite = TempoUITheme.SoftGlow; halo.color = TempoUITheme.WithAlpha(c, 0.18f); halo.raycastTarget = false;
            halo.rectTransform.sizeDelta = new Vector2(MiniR * 3.4f, MiniR * 3.4f);
            if (sealArt) halo.color = TempoUITheme.WithAlpha(c, 0.10f);
            for (int s = 0; s < 3 && !sealArt; s++)
            {
                RectTransform a = NewRect("Arc" + s, mini);
                var g = a.gameObject.AddComponent<SealArcGraphic>();
                float cd = SealLayout.SectorCenterDeg(s);
                g.Configure(MiniR * 0.62f, MiniR * 1.25f, cd - SealLayout.SectorHalfSpan, cd + SealLayout.SectorHalfSpan, i * 10 + s + 3, 3f);
                g.fillColor = Color.Lerp(PerkGlyphFactory.SealFill(tree), c, 0.12f);
                g.edgeColor = TempoUITheme.WithAlpha(PerkGlyphFactory.SealEdge(tree), 0.8f);
                g.rimColor = TempoUITheme.WithAlpha(c, 0.5f);
                g.edgeWidth = 1.5f; g.rimWidth = 1.5f;
                if (tree == SkillTreeIds.Human) { g.stitchColor = TempoUITheme.WithAlpha(PerkGlyphFactory.HumanColor, 0.8f); g.stitchLen = 6f; }
                if (tree == SkillTreeIds.Demon) g.SetLeak(TempoUITheme.WithAlpha(PerkGlyphFactory.DemonColor, 0.4f), 5f);
                md.arcs[s] = a;
                md.arcGraphics[s] = g;
            }
            var disc = NewRect("Core", mini).gameObject.AddComponent<Image>();
            disc.enabled = !sealArt;
            disc.sprite = PerkGlyphFactory.Disc; disc.raycastTarget = false;
            disc.color = Color.Lerp(TempoUITheme.Hex(0x0B0B0D), c, 0.14f);
            disc.rectTransform.sizeDelta = new Vector2(MiniR * 1.05f, MiniR * 1.05f);
            var em = NewRect("Emblem", mini).gameObject.AddComponent<RawImage>();
            // P12 Muhur simgesi (UIIconIds.Seal) gelince o; yoksa prosedurel amblem.
            Sprite p12 = UIIconCatalog.Get(UIIconIds.Seal(tree));
            em.texture = p12 != null ? p12.texture : PerkGlyphFactory.Emblem(tree);
            em.color = p12 != null ? Color.white : TempoUITheme.WithAlpha(c, 0.35f); em.raycastTarget = false;
            em.rectTransform.sizeDelta = new Vector2(MiniR * 0.62f, MiniR * 0.62f);
            em.rectTransform.anchoredPosition = new Vector2(0f, MiniR * 0.94f);
            if (sealArt)
            {
                em.rectTransform.sizeDelta = Vector2.one * 155f * k;
                em.rectTransform.anchoredPosition = new Vector2(0f, (224f - 100f) * k);
            }
            md.level = NewText(mini, sealArt ? 46f : 34f, TempoUITheme.FontRole.Display, TempoUITheme.TextBright);
            md.level.alignment = TextAlignmentOptions.Center;
            md.level.rectTransform.anchorMin = md.level.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            md.level.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            md.level.rectTransform.sizeDelta = new Vector2(100f, 56f);
            md.level.outlineWidth = 0.18f; md.level.outlineColor = new Color32(0, 0, 0, 200);
            if (sealArt)
            {
                md.lockIcon = UIScreenArt.Layer(mini, "p21_locked", Vector2.one * 64f, Color.white, "Lock");
                if (md.lockIcon != null) { md.lockIcon.rectTransform.anchoredPosition = new Vector2(0f, -(300f - 224f) * k); md.lockIcon.enabled = false; }
            }

            // Sag yari: ad / ayirici / seviye + puan / ayirici / uzmanlasma etiketi + deger / rozet (konsept 01 hiyerarsisi).
            md.name = NewText(card, 34f, TempoUITheme.FontRole.Title, TempoUITheme.TextBright); // UI-03C-R: Cinzel
            md.name.text = SkillTreeUiText.TrUpper(SkillTreeIds.TreeDisplayName(tree));
            Place(md.name.rectTransform, 318f, -30f, 250f, 44f);
            Divider(card, 300f, -78f, c);
            // Numara kutusu sol ustte (klavye kisayolu).
            var keyBox = NewRect("Key", card).gameObject.AddComponent<Image>();
            keyBox.sprite = TempoUITheme.RoundedFrame; keyBox.type = Image.Type.Sliced;
            keyBox.color = TempoUITheme.WithAlpha(TempoUITheme.TextDim, 0.8f); keyBox.raycastTarget = false;
            Place(keyBox.rectTransform, 14f, -14f, 30f, 30f);
            TMP_Text key = NewText(keyBox.rectTransform, 16f, TempoUITheme.FontRole.Heading, TempoUITheme.TextBright);
            key.text = (i + 1).ToString();
            key.alignment = TextAlignmentOptions.Center;
            Stretch(key.rectTransform);
            md.line1 = NewText(card, 19f, TempoUITheme.FontRole.Body, TempoUITheme.TextMuted);
            md.line1.richText = true;
            Place(md.line1.rectTransform, 318f, -88f, 250f, 28f);
            md.line2 = NewText(card, 19f, TempoUITheme.FontRole.Body, TempoUITheme.TextMuted);
            md.line2.richText = true;
            Place(md.line2.rectTransform, 318f, -120f, 250f, 28f);
            Divider(card, 300f, -156f, c);
            md.specLabel = NewText(card, 14f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
            md.specLabel.text = "Uzmanlaşma";
            Place(md.specLabel.rectTransform, 318f, -166f, 250f, 20f);
            md.line3 = NewText(card, 19f, TempoUITheme.FontRole.Body, TempoUITheme.TextBright);
            md.line3.richText = true;
            md.line3.textWrappingMode = TextWrappingModes.Normal;
            Place(md.line3.rectTransform, 318f, -188f, 250f, 46f);
            md.tagPill = NewRect("TagPill", card).gameObject.AddComponent<Image>();
            md.tagPill.sprite = TempoUITheme.RoundedFrame; md.tagPill.type = Image.Type.Sliced; md.tagPill.raycastTarget = false;
            Place(md.tagPill.rectTransform, 318f, -244f, 200f, 34f);
            md.newTag = NewText(md.tagPill.rectTransform, 16f, TempoUITheme.FontRole.Heading, TempoUITheme.Hex(0xFACC15));
            md.newTag.alignment = TextAlignmentOptions.Center;
            Stretch(md.newTag.rectTransform);
            medallions[i] = md;
        }

        // Kesfedilen gizli sinerjiler (belge 5.1 / 6): madalyonlarin altinda kisa liste.
        synergyList = NewText(page, 14f, TempoUITheme.FontRole.Body, TempoUITheme.TextMuted);
        synergyList.richText = true;
        synergyList.alignment = TextAlignmentOptions.TopLeft;
        synergyList.textWrappingMode = TextWrappingModes.NoWrap;
        synergyList.overflowMode = TextOverflowModes.Ellipsis;
        var sl = synergyList.rectTransform;
        sl.anchorMin = new Vector2(0f, 0f); sl.anchorMax = new Vector2(1f, 0f);
        sl.pivot = new Vector2(0.5f, 0f);
        sl.offsetMin = new Vector2(80f, 52f); sl.offsetMax = new Vector2(-80f, 150f);

        // Alt serit: tus kapaklari (konsept 01 altbilgisi). Metin tek TMP; kapaklar <mark> ile.
        TMP_Text hint = NewText(page, 17f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
        hint.richText = true;
        hint.alignment = TextAlignmentOptions.Center;
        var keys = new StringBuilder("<color=#C9A227>Ağaç seçimi</color>   ");
        for (int k = 0; k < 6; k++)
            keys.Append(Cap((k + 1).ToString())).Append(' ').Append(SkillTreeIds.TreeDisplayName(SkillTreeIds.AllTrees[k])).Append("   ");
        keys.Append("   │   ").Append(Cap("Enter")).Append(" Ağaç aç   ").Append(Cap("Esc / Tab")).Append(" Geri");
        hint.text = keys.ToString();
        var hr = hint.rectTransform;
        hr.anchorMin = new Vector2(0f, 0f); hr.anchorMax = new Vector2(1f, 0f);
        hr.pivot = new Vector2(0.5f, 0f);
        hr.offsetMin = new Vector2(40f, 24f); hr.offsetMax = new Vector2(-40f, 50f);
    }

    /// <summary>UI-03C P20 tas muhur sanat kutusunun karttaki boyu (px).</summary>
    private const float SealArtPx = 300f;

    private static string Cap(string key) => "<mark=#FFFFFF1A padding=\"6,6,2,2\"><color=#F5F5F5>" + key + "</color></mark>";

    /// <summary>Kartin sag yarisindaki ince ayirici (agac renginde, saydam).</summary>
    private static void Divider(RectTransform card, float x, float y, Color c)
    {
        var d = NewRect("Divider", card).gameObject.AddComponent<Image>();
        d.color = TempoUITheme.WithAlpha(c, 0.35f);
        d.raycastTarget = false;
        Place(d.rectTransform, x, y, 240f, 1f);
    }

    private void BuildSealPage()
    {
        RectTransform page = PageRect("Seal");
        sealPage = page.gameObject;

        // gorunum alani
        viewport = NewRect("Viewport", page);
        viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
        // UI-03C-R: muhur ekranin baskin unsuru; sol panel ve kart daraldi, alt seritler tek satira indi.
        // UI-03C-R2: gorunum alani baslik bandinin altina da uzanir (ortasi bos): muhur belirgin buyudu.
        viewport.offsetMin = new Vector2(LeftW + 24f, 62f); viewport.offsetMax = new Vector2(-(CardW + 30f), 62f);
        var vimg = viewport.gameObject.AddComponent<Image>();
        vimg.color = new Color(0f, 0f, 0f, 0.001f);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewportInput = viewport.gameObject.AddComponent<SealViewportInput>();
        viewportInput.Dragged = OnViewportDrag;
        viewportInput.Scrolled = OnViewportScroll;
        viewportInput.BackgroundClicked = () => { ctx.selectedId = null; doubleClick.Reset(); RefreshFocus(); };
        content = NewRect("Content", viewport);
        content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f);
        content.pivot = new Vector2(0.5f, 0.5f);
        content.sizeDelta = Vector2.zero;

        BuildLeft(page);
        BuildCard(page);

        planText = NewText(page, 16f, TempoUITheme.FontRole.Body, TempoUITheme.Text);
        planText.richText = true;
        planText.alignment = TextAlignmentOptions.Center;
        BottomLine(planText.rectTransform, LeftW + 24f, -(CardW + 30f), 34f, 26f);
        statusText = NewText(page, 17f, TempoUITheme.FontRole.Body, TempoUITheme.Hex(0xFACC15));
        statusText.alignment = TextAlignmentOptions.Center;
        BottomLine(statusText.rectTransform, LeftW + 12f, -(CardW + 30f), 62f, 24f);
        // Konsept alt seridi: yalniz ana kisayollar, tek satir (tam liste sol panelin isaretlerinde ve klavyede ayni).
        hintText = NewText(page, 15f, TempoUITheme.FontRole.Body, TempoUITheme.Hex(0xA49EB4));
        hintText.richText = true;
        hintText.alignment = TextAlignmentOptions.Center;
        hintText.text = "<b>Sürükle</b> kaydır  ·  <b>Tekerlek</b> yakınlaştır  ·  <b>Tık</b> seç  ·  <b>Çift tık / Enter</b> satın al  ·  <b>Sağ tık / Y</b> favori  ·  " +
                        "<b>Boşluk</b> plana ekle  ·  <b>P</b> plan kipi  ·  <b>F</b> sığdır  ·  <b>C</b> karşılaştır  ·  <b>S</b> ara  ·  <b>R</b> sıfırla  ·  <b>1-6</b> ağaç  ·  <b>Esc</b> kapat";
        BottomLine(hintText.rectTransform, 24f, -24f, 8f, 22f);
    }

    // UI-03C-R yerlesim: sol panel ve ayrinti karti genislikleri (1920 referans).
    private const float LeftW = 304f, CardW = 440f, LeftInner = 256f, HalfW = 124f, ColGap = 8f, RowH = 42f;

    private void BuildLeft(RectTransform page)
    {
        // UI-03C-R: cerceveli, kompakt panel (konsept 02 sol plakasi): iki sutunlu suzgec, eylem ve isaret izgarasi.
        RectTransform plate = NewRect("LeftPlate", page);
        plate.anchorMin = new Vector2(0f, 0f); plate.anchorMax = new Vector2(0f, 1f);
        plate.pivot = new Vector2(0f, 1f);
        plate.offsetMin = new Vector2(24f, 44f);
        plate.offsetMax = new Vector2(24f + LeftW, -22f);
        Plate(plate);

        RectTransform left = NewRect("Left", plate);
        left.anchorMin = Vector2.zero; left.anchorMax = Vector2.one;
        left.pivot = new Vector2(0f, 1f);
        left.offsetMin = new Vector2(24f, 16f); left.offsetMax = new Vector2(-24f, -22f);

        float y = 0f;
        Caption(left, "Ara  [S]", ref y);
        search = MakeSearch(left, y);
        y -= 52f;

        Caption(left, "Durum", ref y);
        string[] stateNames = { "Tümü", "Alınmış", "Alınabilir", "Kilitli", "Etkin değil", "Planlı", "Favori" };
        for (int i = 0; i < stateNames.Length; i++)
        {
            int captured = i;
            Chip c = MakeChip(left, stateNames[i], (i % 2) * (HalfW + ColGap), y - (i / 2) * 37f, HalfW, () => { ctx.stateFilter = (SealStateFilter)captured; dirty = true; });
            stateChips.Add(c);
        }
        y -= 4 * 37f + 10f;

        Caption(left, "Tür", ref y);
        string[] kindNames = { "Temel", "Yan", "Büyük", "Ustalık" };
        for (int i = 0; i < kindNames.Length; i++)
        {
            int captured = i;
            Chip c = MakeChip(left, kindNames[i], (i % 2) * (HalfW + ColGap), y - (i / 2) * 37f, HalfW, () => { ctx.kinds[captured] = !ctx.kinds[captured]; dirty = true; });
            kindChips.Add(c);
        }
        y -= 2 * 37f + 10f;

        Caption(left, "Eylemler", ref y);
        GridButton(left, "Sığdır  [F]", FitToScreen, 0, y);
        GridButton(left, "Karşılaştır  [C]", () => SetCompare(!compareOpen), 1, y);
        y -= RowH;
        planChip = MakeChip(left, "Plan kipi  [P]", 0f, y, HalfW, TogglePlanMode);
        GridButton(left, "Onayla  [O]", OpenPlanConfirm, 1, y);
        y -= RowH;
        GridButton(left, "Geri al  [Z]", UndoPlan, 0, y);
        GridButton(left, "Planı temizle", ClearPlan, 1, y);
        y -= RowH;
        GridButton(left, "Sıfırla  [R]", OpenRespec, 0, y);
        GridButton(left, "Mühürler", ShowSelector, 1, y);
        y -= RowH + 8f;

        Caption(left, "İşaretler", ref y);
        float ly = y;
        Legend(left, PerkGlyphFactory.Badge.Check, "Alınmış", 0, ref ly);
        Legend(left, PerkGlyphFactory.Badge.Plus, "Alınabilir", 1, ref ly);
        Legend(left, PerkGlyphFactory.Badge.Coin, "Puan yetersiz", 0, ref ly);
        Legend(left, PerkGlyphFactory.Badge.Ring, "Ön koşul eksik", 1, ref ly);
        Legend(left, PerkGlyphFactory.Badge.Lock, "Kilitli dal", 0, ref ly);
        Legend(left, PerkGlyphFactory.Badge.Stamp, "Diğer form", 1, ref ly);
        Legend(left, PerkGlyphFactory.Badge.Slash, "Etkin değil", 0, ref ly);
        Legend(left, PerkGlyphFactory.Badge.Star, "Favori", 1, ref ly);
        Legend(left, PerkGlyphFactory.Badge.Pin, "Planda", 0, ref ly);
        NewMarkLegend(left, 1, ref ly);
        OranBoy fit = left.gameObject.AddComponent<OranBoy>();
        fit.need = -ly; fit.padding = 38f;
    }

    /// <summary>UI-03C-R2: diger ekranlarla ayni obsidyen plaka (bronz kenar, altin ic hat, kose susleri).</summary>
    private static void Plate(RectTransform rt)
    {
        var hit = rt.gameObject.AddComponent<Image>();
        hit.color = Color.clear; // plakanin ustundeki tekerlek/tik muhre gecmez
        AtelierKit.Plate(rt);
    }

    private void GridButton(RectTransform parent, string label, Action onClick, int col, float y)
    {
        Button b = MakeButton(parent, label, TempoButtonFX.Variant.Solid, onClick, HalfW, 36f);
        Place((RectTransform)b.transform, col * (HalfW + ColGap), y, HalfW, 36f);
        TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
        if (t != null) { t.enableAutoSizing = true; t.fontSizeMin = 12f; t.fontSizeMax = 15f; }
    }

    /// <summary>YENI isaretinin aciklamasi: dugumlerdeki altin elmas (etiket yerine).</summary>
    private void NewMarkLegend(RectTransform parent, int col, ref float y)
    {
        float x = col * (HalfW + ColGap);
        var img = NewRect("LegendNew", parent).gameObject.AddComponent<Image>();
        img.color = TempoUITheme.Hex(0xFACC15);
        img.raycastTarget = false;
        Place(img.rectTransform, x + 6f, y - 5f, 9f, 9f);
        img.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
        TMP_Text t = NewText(parent, 14.5f, TempoUITheme.FontRole.Body, TempoUITheme.Hex(0xB9B2C9));
        t.text = "Yeni erişim";
        Place(t.rectTransform, x + 24f, y, HalfW - 24f, 20f);
        if (col == 1) y -= 24f;
    }

    private void Caption(RectTransform parent, string text, ref float y)
    {
        // UI-03C-R: Cinzel bolum basligi (gelistirici etiketi yerine)
        TMP_Text t = NewText(parent, 18f, TempoUITheme.FontRole.Title, TempoUITheme.Gold);
        t.text = KeyCap(text);
        t.richText = true;
        t.characterSpacing = 2f;
        Place(t.rectTransform, 0f, y, LeftInner, 24f);
        UIGradients.Layer(t.transform, "Hair", UIGradients.Horizontal, Vector2.zero, new Vector2(1f, 0f), TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.45f))
            .rectTransform.sizeDelta = new Vector2(0f, 1.5f);
        y -= 32f;
    }

    private void Legend(RectTransform parent, PerkGlyphFactory.Badge badge, string text, int col, ref float y)
    {
        float x = col * (HalfW + ColGap);
        var img = NewRect("Legend", parent).gameObject.AddComponent<Image>();
        img.sprite = PerkGlyphFactory.BadgeSprite(badge);
        img.color = badge == PerkGlyphFactory.Badge.Slash ? TempoUITheme.WithAlpha(TempoUITheme.Crimson, 0.8f)
            : badge == PerkGlyphFactory.Badge.Star ? TempoUITheme.Hex(0xFACC15)
            : badge == PerkGlyphFactory.Badge.Pin ? TempoUITheme.Cyan : TempoUITheme.TextMuted;
        img.raycastTarget = false;
        Place(img.rectTransform, x + 1f, y - 1f, 18f, 18f);
        TMP_Text t = NewText(parent, 14.5f, TempoUITheme.FontRole.Body, TempoUITheme.Hex(0xB9B2C9));
        t.text = text;
        Place(t.rectTransform, x + 24f, y, HalfW - 24f, 20f);
        if (col == 1) y -= 24f;
    }

    private Chip MakeChip(RectTransform parent, string label, float x, float y, float w, Action onClick)
    {
        RectTransform rt = NewRect("Chip_" + label, parent);
        Place(rt, x, y, w, 32f);
        var bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = TempoUITheme.RoundedBox; bg.type = Image.Type.Sliced;
        var rim = NewRect("Rim", rt).gameObject.AddComponent<Image>();
        rim.sprite = TempoUITheme.RoundedFrame; rim.type = Image.Type.Sliced; rim.raycastTarget = false;
        Stretch(rim.rectTransform);
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = rim; // kenar, uzerine gelince parlar
        ColorBlock cb = b.colors;
        cb.normalColor = cb.selectedColor = new Color(0.80f, 0.80f, 0.80f);
        cb.highlightedColor = Color.white; cb.pressedColor = new Color(0.6f, 0.6f, 0.6f); cb.colorMultiplier = 1.25f;
        b.colors = cb;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(() => onClick());
        TMP_Text t = NewText(rt, 15f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
        t.richText = true;
        t.text = KeyCap(label);
        t.alignment = TextAlignmentOptions.Center;
        t.enableAutoSizing = true; t.fontSizeMin = 12f; t.fontSizeMax = 15f;
        Stretch(t.rectTransform);
        Chip c = new Chip { button = b, bg = bg, rim = rim, label = t };
        c.Set(false, TempoUITheme.Violet);
        return c;
    }

    private TMP_InputField MakeSearch(RectTransform parent, float y)
    {
        RectTransform rt = NewRect("Search", parent);
        Place(rt, 0f, y, LeftInner, 40f);
        var bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = TempoUITheme.RoundedBox; bg.type = Image.Type.Sliced;
        bg.color = TempoUITheme.Hex(0x08070B);
        var rim = NewRect("Rim", rt).gameObject.AddComponent<Image>();
        rim.sprite = TempoUITheme.RoundedFrame; rim.type = Image.Type.Sliced; rim.raycastTarget = false;
        rim.color = TempoUITheme.WithAlpha(TempoUITheme.Hex(0x8F7140), 0.7f);
        Stretch(rim.rectTransform);
        RectTransform area = NewRect("TextArea", rt);
        Stretch(area);
        area.offsetMin = new Vector2(12f, 4f); area.offsetMax = new Vector2(-12f, -4f);
        area.gameObject.AddComponent<RectMask2D>();
        TMP_Text ph = NewText(area, 18f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
        ph.text = "isim, etki, dal...";
        ph.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(ph.rectTransform);
        TMP_Text tx = NewText(area, 18f, TempoUITheme.FontRole.Body, TempoUITheme.TextBright);
        tx.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(tx.rectTransform);
        var field = rt.gameObject.AddComponent<TMP_InputField>();
        field.textViewport = area;
        field.textComponent = tx;
        field.placeholder = ph;
        TMP_FontAsset font = TempoUITheme.GetFont(TempoUITheme.FontRole.Body);
        if (font != null) field.fontAsset = font;
        field.pointSize = 18f;
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.caretColor = TempoUITheme.Cyan;
        field.selectionColor = TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.45f);
        field.characterLimit = 40;
        field.onValueChanged.AddListener(v => { ctx.query = SkillTreeUiText.Fold(v != null ? v.Trim() : string.Empty); dirty = true; });
        return field;
    }

    private void BuildCard(RectTransform page)
    {
        RectTransform card = NewRect("Card", page);
        card.anchorMin = new Vector2(1f, 0f); card.anchorMax = new Vector2(1f, 1f);
        card.pivot = new Vector2(1f, 1f);
        card.offsetMin = new Vector2(-(CardW + 24f), 44f); card.offsetMax = new Vector2(-24f, -6f);
        Plate(card);
        const float w = CardW;

        // UI-03C-R2: ortali madalyon > Cinzel ad > dal > altin ayirici > durum ve maliyet seridi > metin > dal dizisi > eylem.
        const float cx = w * 0.5f;
        Image aura = NewRect("MedalGlow", card).gameObject.AddComponent<Image>();
        aura.sprite = TempoUITheme.SoftGlow; aura.raycastTarget = false;
        aura.color = TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.30f);
        Place(aura.rectTransform, cx - 120f, 0f, 240f, 200f);
        cardAura = aura;
        // UI-03E P29: secili dal perk'inin sanati kartin basinda; madalyon bandin alt kenarina oturur (LayoutHead).
        cardArt = SpecializationArt.Create(card, "SpecArt");
        Place(cardArt.rectTransform, 12f, -12f, w - 24f, (w - 24f) / SpecializationArt.Aspect);
        cardMedal = NewRect("Medal", card);
        cardMedal.anchorMin = cardMedal.anchorMax = new Vector2(0f, 1f);
        cardMedal.pivot = new Vector2(0.5f, 0.5f);
        cardMedal.sizeDelta = Vector2.one * 128f;
        cardRim = UIScreenArt.Layer(cardMedal, "p24_stat_rim", Vector2.one * 128f, Color.white, "MedalRim");
        cardEmblem = NewRect("TreeEmblem", cardMedal).gameObject.AddComponent<RawImage>();
        cardEmblem.raycastTarget = false;
        Centered(cardEmblem.rectTransform, 78f);
        cardGlyphBg = NewRect("GlyphBg", cardMedal).gameObject.AddComponent<Image>();
        cardGlyphBg.raycastTarget = false;
        Centered(cardGlyphBg.rectTransform, 94f);
        cardGlyphEdge = NewRect("GlyphEdge", cardMedal).gameObject.AddComponent<Image>();
        cardGlyphEdge.raycastTarget = false;
        Centered(cardGlyphEdge.rectTransform, 94f);
        cardGlyph = NewRect("Glyph", cardMedal).gameObject.AddComponent<RawImage>();
        cardGlyph.raycastTarget = false;
        Centered(cardGlyph.rectTransform, 66f);

        cardTitle = NewText(card, 32f, TempoUITheme.FontRole.Title, TempoUITheme.Ivory);
        cardTitle.enableAutoSizing = true; cardTitle.fontSizeMin = 20f; cardTitle.fontSizeMax = 32f;
        cardTitle.alignment = TextAlignmentOptions.Center;
        Place(cardTitle.rectTransform, 24f, -148f, w - 48f, 42f);
        cardSub = NewText(card, 17f, TempoUITheme.FontRole.Body, TempoUITheme.VioletSoft);
        cardSub.enableAutoSizing = true; cardSub.fontSizeMin = 13f; cardSub.fontSizeMax = 17f;
        cardSub.alignment = TextAlignmentOptions.Center;
        Place(cardSub.rectTransform, 24f, -190f, w - 48f, 24f);
        Image divider = cardRule = NewRect("TitleRule", card).gameObject.AddComponent<Image>();
        divider.sprite = UIArtSlots.Get(UIArtSlots.DividerGold); divider.type = Image.Type.Sliced; divider.raycastTarget = false;
        Place(divider.rectTransform, 30f, -216f, w - 60f, 18f);
        LayoutHead(null);

        cardBand = NewRect("StateBand", card);
        Place(cardBand, 26f, -242f, w - 52f, 42f);
        var bandBg = cardBand.gameObject.AddComponent<Image>();
        bandBg.sprite = TempoUITheme.RoundedBox; bandBg.type = Image.Type.Sliced; bandBg.raycastTarget = false;
        bandBg.color = TempoUITheme.Hex(0x08070B);
        cardBandRim = NewRect("Rim", cardBand).gameObject.AddComponent<Image>();
        cardBandRim.sprite = TempoUITheme.RoundedFrame; cardBandRim.type = Image.Type.Sliced; cardBandRim.raycastTarget = false;
        Stretch(cardBandRim.rectTransform);
        cardState = NewText(cardBand, 18f, TempoUITheme.FontRole.Title, TempoUITheme.Ivory);
        cardState.alignment = TextAlignmentOptions.MidlineLeft;
        cardState.enableAutoSizing = true; cardState.fontSizeMin = 12f; cardState.fontSizeMax = 18f;
        Place(cardState.rectTransform, 16f, 0f, w - 52f - 190f, 42f);
        cardCost = NewText(cardBand, 18f, TempoUITheme.FontRole.Body, TempoUITheme.Ivory);
        cardCost.richText = true;
        cardCost.alignment = TextAlignmentOptions.MidlineRight;
        Place(cardCost.rectTransform, w - 52f - 176f, 0f, 160f, 42f);

        cardBody = NewText(card, 19f, TempoUITheme.FontRole.Body, TempoUITheme.Ivory);
        cardBody.richText = true;
        cardBody.textWrappingMode = TextWrappingModes.Normal;
        cardBody.enableAutoSizing = true;
        cardBody.fontSizeMin = 14f;
        cardBody.fontSizeMax = 23f;
        cardBody.lineSpacing = 8f;
        cardBody.paragraphSpacing = 12f;
        cardBody.overflowMode = TextOverflowModes.Ellipsis;
        var br = cardBody.rectTransform;
        br.anchorMin = new Vector2(0f, 0f); br.anchorMax = new Vector2(1f, 1f);
        br.pivot = new Vector2(0.5f, 1f);

        // Dalin gercek perk dizisi: Buyuk/Ustalik zinciri, Temel halkasi ya da Yan uclusu. Tiklaninca o perk secilir.
        cardChain = NewRect("Chain", card);
        cardChain.anchorMin = new Vector2(0f, 0f); cardChain.anchorMax = new Vector2(1f, 0f);
        cardChain.pivot = new Vector2(0.5f, 0f);
        cardChain.sizeDelta = new Vector2(-52f, ChainH);
        cardChainCaption = NewText(cardChain, 16f, TempoUITheme.FontRole.Title, TempoUITheme.Gold);
        cardChainCaption.alignment = TextAlignmentOptions.Center;
        Place(cardChainCaption.rectTransform, 0f, 0f, w - 52f, 24f);
        for (int i = 0; i < 5; i++) chainLinks.Add(BuildLink(i));

        const float inner = w - 52f;
        buyButton = MakeButton(card, "Satın al", TempoButtonFX.Variant.Accent, () => { if (ctx.FocusId != null) Buy(ctx.FocusId); }, inner, BuyH);
        TMP_Text buyLabel = buyButton.GetComponentInChildren<TMP_Text>(true);
        buyLabel.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title); buyLabel.fontSizeMax = 25f;
        specButton = MakeButton(card, "Bu dalı seç", TempoButtonFX.Variant.Solid, () =>
        {
            PerkDef d = PerkCatalog.Get(ctx.FocusId);
            if (d != null && d.spec != null) ChooseSpec(d.spec);
        }, inner, 42f);
        planButton = MakeButton(card, "Plana ekle", TempoButtonFX.Variant.Solid, () => { if (ctx.FocusId != null) TogglePlan(ctx.FocusId); }, (inner - 10f) * 0.5f, 42f);
        favButton = MakeButton(card, "Favori", TempoButtonFX.Variant.Solid, () => { if (ctx.FocusId != null) ToggleFavourite(ctx.FocusId); }, (inner - 10f) * 0.5f, 42f);
    }

    /// <summary>
    /// Kart basi: dal perk'inde illustrasyon + kucuk madalyon, yoksa ortada buyuk madalyon. Ikisinde de durum seridi ve
    /// aciklama ayni yukseklikten baslar; sanat metnin yerinden almaz (ayirici cizgi sanatla birlikte kalkar).
    /// </summary>
    private void LayoutHead(string specId)
    {
        const float w = CardW;
        bool on = SpecializationArt.Show(cardArt, specId);
        cardAura.enabled = cardRule.enabled = !on;
        cardMedal.anchoredPosition = new Vector2(w * 0.5f, on ? -150f : -80f);
        cardMedal.localScale = Vector3.one * (on ? 0.70f : 1f);
        Place(cardTitle.rectTransform, 24f, on ? -192f : -148f, w - 48f, on ? 34f : 42f);
        cardTitle.fontSizeMax = on ? 28f : 32f;
        Place(cardSub.rectTransform, 24f, on ? -220f : -190f, w - 48f, on ? 20f : 24f);
        cardSub.fontSizeMax = on ? 15f : 17f;
    }

    /// <summary>Kabul: karttaki uzmanlasma sanatinin kimligi (gorunmuyorsa null) ve aciklama alaninin yuksekligi.</summary>
    public string ProbeCardArt => cardArt != null && cardArt.enabled && cardArt.sprite != null ? cardArt.sprite.name.Substring(4) : null;
    public float ProbeCardBodyHeight => cardBody != null ? cardBody.rectTransform.rect.height : 0f;
    public int ProbeCompareArtCount()
    {
        int n = 0;
        foreach (Image i in compareCols.GetComponentsInChildren<Image>(false)) if (i.name == "SpecArt" && i.enabled) n++;
        return n;
    }

    private static void Centered(RectTransform rt, float px)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = Vector2.one * px;
        rt.anchoredPosition = Vector2.zero;
    }

    private const float ChainH = 104f, BuyH = 62f;

    private ChainLink BuildLink(int i)
    {
        var link = new ChainLink();
        link.rect = NewRect("Link" + i, cardChain);
        link.rect.anchorMin = link.rect.anchorMax = new Vector2(0.5f, 0f);
        link.rect.pivot = new Vector2(0.5f, 0.5f);
        link.rect.sizeDelta = new Vector2(62f, 62f);
        link.line = NewRect("Line", link.rect).gameObject.AddComponent<Image>();
        link.line.raycastTarget = false;
        var lr = link.line.rectTransform;
        lr.anchorMin = lr.anchorMax = new Vector2(0f, 0.5f); lr.pivot = new Vector2(1f, 0.5f);
        lr.sizeDelta = new Vector2(18f, 3f); lr.anchoredPosition = new Vector2(2f, 0f);
        link.stone = NewRect("Stone", link.rect).gameObject.AddComponent<Image>();
        Sprite node = UIScreenArt.Get("p21_node");
        link.stone.sprite = node != null ? node : PerkGlyphFactory.Frame(PerkKind.Buyuk, true);
        Stretch(link.stone.rectTransform);
        link.rune = NewRect("Rune", link.rect).gameObject.AddComponent<RawImage>();
        link.rune.raycastTarget = false;
        Stretch(link.rune.rectTransform);
        link.rune.rectTransform.offsetMin = new Vector2(14f, 14f); link.rune.rectTransform.offsetMax = new Vector2(-14f, -14f);
        link.ring = NewRect("Ring", link.rect).gameObject.AddComponent<Image>();
        Sprite sel = UIScreenArt.Get("p21_selected");
        link.ring.sprite = sel != null ? sel : PerkGlyphFactory.RingSprite;
        link.ring.raycastTarget = false;
        Stretch(link.ring.rectTransform);
        link.ring.rectTransform.offsetMin = new Vector2(-5f, -5f); link.ring.rectTransform.offsetMax = new Vector2(5f, 5f);
        var b = link.rect.gameObject.AddComponent<Button>();
        b.targetGraphic = link.stone;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(() =>
        {
            if (link.perkId == null) return;
            ctx.selectedId = link.perkId;
            ctx.hoverId = null;
            RefreshFocus();
        });
        return link;
    }

    /// <summary>Kartin alt yigini: gorunen dugmeler alttan yukari dizilir; kalan yukseklik metnindir (bos bant kalmaz).</summary>
    private void LayoutCard(bool hasBand)
    {
        const float inner = CardW - 52f, half = (inner - 10f) * 0.5f;
        float y = 22f;
        bool plan = planButton.gameObject.activeSelf, fav = favButton.gameObject.activeSelf;
        if (plan) BottomPlace((RectTransform)planButton.transform, 26f, y, half, 42f);
        if (fav) BottomPlace((RectTransform)favButton.transform, plan ? 36f + half : 26f, y, plan ? half : inner, 42f);
        if (plan || fav) y += 50f;
        if (specButton.gameObject.activeSelf) { BottomPlace((RectTransform)specButton.transform, 26f, y, inner, 42f); y += 50f; }
        if (buyButton.gameObject.activeSelf) { BottomPlace((RectTransform)buyButton.transform, 26f, y, inner, BuyH); y += BuyH + 10f; }
        cardChain.anchoredPosition = new Vector2(0f, y + 2f);
        y += ChainH + 12f;
        cardBody.rectTransform.offsetMin = new Vector2(28f, y);
        cardBody.rectTransform.offsetMax = new Vector2(-28f, hasBand ? -298f : -246f);
    }

    private void RefreshChain(PerkDef d, Color tree)
    {
        var list = new List<PerkDef>(d == null || d.kind == PerkKind.Temel ? PerkCatalog.Select(TreeId, PerkKind.Temel)
            : PerkCatalog.Select(TreeId, d.kind == PerkKind.Yan ? PerkKind.Yan : PerkKind.Buyuk, d.spec));
        bool chain = d != null && (d.kind == PerkKind.Buyuk || d.kind == PerkKind.Ustalik);
        if (chain) list.AddRange(PerkCatalog.Select(TreeId, PerkKind.Ustalik, d.spec));
        cardChainCaption.text = chain ? SkillTreeIds.SpecDisplayName(d.spec) + " yolu"
            : d != null && d.kind == PerkKind.Yan ? SkillTreeIds.SpecDisplayName(d.spec) + " · yan perk'ler" : "Temel halkası";
        const float step = 76f;
        for (int i = 0; i < chainLinks.Count; i++)
        {
            ChainLink k = chainLinks[i];
            bool on = i < list.Count;
            k.rect.gameObject.SetActive(on);
            k.perkId = on ? list[i].id : null;
            if (!on) continue;
            SealNodeState st = View.StateOf(k.perkId);
            bool own = st == SealNodeState.Owned, can = st == SealNodeState.Purchasable;
            k.rect.anchoredPosition = new Vector2((i - (list.Count - 1) * 0.5f) * step, 36f);
            k.stone.color = own ? Color.Lerp(Color.white, tree, 0.45f) : can ? Color.white : new Color(0.62f, 0.60f, 0.68f, 1f);
            k.rune.texture = PerkGlyphFactory.Rune(k.perkId);
            k.rune.color = own || can ? (PerkGlyphFactory.HasIllustration(k.perkId) ? Color.white : TempoUITheme.TextBright) : new Color(0.62f, 0.60f, 0.70f, 1f);
            k.ring.enabled = d != null && k.perkId == d.id;
            k.line.enabled = chain && i > 0;
            k.line.color = own ? tree : TempoUITheme.WithAlpha(TempoUITheme.Hex(0x8A8199), 0.8f);
        }
    }

    private void BuildCompare()
    {
        RectTransform o = NewRect("Compare", sealPage.transform);
        Stretch(o);
        o.offsetMin = new Vector2(30f, 104f); o.offsetMax = new Vector2(-30f, -4f);
        var bg = o.gameObject.AddComponent<Image>();
        bg.sprite = TempoUITheme.RoundedBox; bg.type = Image.Type.Sliced;
        bg.color = TempoUITheme.WithAlpha(TempoUITheme.Panel, 0.99f);
        compareOverlay = o.gameObject;

        compareTitle = NewText(o, 26f, TempoUITheme.FontRole.Display, TempoUITheme.TextBright);
        PlaceTop(compareTitle.rectTransform, 30f, -18f, 1100f, 34f);
        Button close = MakeButton(o, "Kapat  [C / Esc]", TempoButtonFX.Variant.Solid, () => SetCompare(false), 200f, 40f);
        var cr = (RectTransform)close.transform;
        cr.anchorMin = cr.anchorMax = new Vector2(1f, 1f); cr.pivot = new Vector2(1f, 1f);
        cr.anchoredPosition = new Vector2(-20f, -14f);

        for (int side = 0; side < 2; side++)
        {
            List<Chip> list = side == 0 ? compareChipsA : compareChipsB;
            for (int i = 0; i < 3; i++)
            {
                int captured = i, capturedSide = side;
                Chip c = MakeChip(o, "Dal " + (i + 1), 0f, 0f, 140f, () =>
                {
                    if (capturedSide == 0) compareA = captured; else compareB = captured;
                    RebuildCompare();
                });
                var rt = (RectTransform)c.button.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2((side == 0 ? -360f : 360f) + (i - 1) * 150f, -62f);
                list.Add(c);
            }
        }

        compareCols = NewRect("Columns", o);
        compareCols.anchorMin = compareCols.anchorMax = new Vector2(0.5f, 1f);
        compareCols.pivot = new Vector2(0.5f, 1f);
        compareCols.anchoredPosition = new Vector2(0f, -108f);
        compareOverlay.SetActive(false);
    }

    private void BuildDialog()
    {
        RectTransform o = NewRect("RespecDialog", root.transform);
        Stretch(o);
        var dim = o.gameObject.AddComponent<Image>();
        dim.color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.75f);
        RectTransform card = NewRect("Card", o);
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.pivot = new Vector2(0.5f, 0.5f);
        card.sizeDelta = new Vector2(780f, 600f);
        var bg = card.gameObject.AddComponent<Image>();
        bg.sprite = TempoUITheme.RoundedBox; bg.type = Image.Type.Sliced;
        bg.color = TempoUITheme.WithAlpha(TempoUITheme.Panel, 1f);
        var fr = NewRect("Frame", card).gameObject.AddComponent<Image>();
        Stretch(fr.rectTransform);
        fr.sprite = TempoUITheme.RoundedFrame; fr.type = Image.Type.Sliced;
        fr.color = TempoUITheme.WithAlpha(TempoUITheme.Crimson, 0.7f);
        fr.raycastTarget = false;

        dialogTitle = NewText(card, 26f, TempoUITheme.FontRole.Display, TempoUITheme.Crimson);
        Place(dialogTitle.rectTransform, 30f, -24f, 720f, 34f);
        dialogBody = NewText(card, 18f, TempoUITheme.FontRole.Body, TempoUITheme.Text);
        dialogBody.richText = true;
        dialogBody.textWrappingMode = TextWrappingModes.Normal;
        dialogBody.enableAutoSizing = true;
        dialogBody.fontSizeMin = 13f; dialogBody.fontSizeMax = 18f;
        Place(dialogBody.rectTransform, 30f, -72f, 720f, 430f);
        dialogConfirm = MakeButton(card, "Devam", TempoButtonFX.Variant.Danger, DialogConfirm, 300f, 46f);
        BottomPlace((RectTransform)dialogConfirm.transform, 30f, 26f, 300f, 46f);
        Button cancel = MakeButton(card, "Vazgeç  [Esc]", TempoButtonFX.Variant.Solid, CloseDialog, 220f, 46f);
        BottomPlace((RectTransform)cancel.transform, 530f, 26f, 220f, 46f);
        dialog = o.gameObject;
        dialog.SetActive(false);
    }

    private void BuildMessage()
    {
        RectTransform o = NewRect("Message", root.transform);
        Stretch(o);
        var dim = o.gameObject.AddComponent<Image>();
        dim.color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.85f);
        messageText = NewText(o, 24f, TempoUITheme.FontRole.Body, TempoUITheme.TextBright);
        messageText.alignment = TextAlignmentOptions.Center;
        messageText.textWrappingMode = TextWrappingModes.Normal;
        var mr = messageText.rectTransform;
        mr.anchorMin = mr.anchorMax = new Vector2(0.5f, 0.5f);
        mr.sizeDelta = new Vector2(1100f, 200f);
        Button close = MakeButton(o, "Kapat  [Esc]", TempoButtonFX.Variant.Solid, Close, 220f, 46f);
        var cr = (RectTransform)close.transform;
        cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0.5f);
        cr.pivot = new Vector2(0.5f, 0.5f);
        cr.anchoredPosition = new Vector2(0f, -150f);
        messageOverlay = o.gameObject;
        messageOverlay.SetActive(false);
    }

    // ================================================================ arayuz yardimcilari
    private static Button MakeButton(Transform parent, string label, TempoButtonFX.Variant variant, Action onClick, float width, float height)
    {
        ButtonKind kind = variant == TempoButtonFX.Variant.Accent ? ButtonKind.Primary : variant == TempoButtonFX.Variant.Danger ? ButtonKind.Critical : ButtonKind.Secondary;
        Button button = TempoWidgets.Button(parent, KeyCap(label), kind, onClick, width, height);
        button.gameObject.name = label + "Button";
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        text.richText = true;
        text.enableAutoSizing = true; text.fontSizeMin = 12f; text.fontSizeMax = 17f;
        return button;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    /// <summary>Ebeveynin sol-ust kosesine gore yerlestirir (y negatif asagi).</summary>
    private static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private static void PlaceTop(RectTransform rt, float x, float y, float w, float h) { Place(rt, x, y, w, h); }

    /// <summary>Ebeveynin sol-alt kosesine gore yerlestirir (y yukari).</summary>
    private static void BottomPlace(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0f, 0f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    /// <summary>Alt kenara yatay gerilmis satir (sol pay, sag pay negatif).</summary>
    private static void BottomLine(RectTransform rt, float left, float right, float bottom, float height)
    {
        rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(right, bottom + height);
    }

    private static TMP_Text NewText(Transform parent, float size, TempoUITheme.FontRole role, Color color)
    {
        RectTransform rt = NewRect("Text", parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        TempoUITheme.StyleText(t, role, color);
        t.fontSize = size;
        t.raycastTarget = false;
        t.richText = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.alignment = TextAlignmentOptions.TopLeft;
        return t;
    }
}
