using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Nabiz Odasi: iki kalbin halkalarini duzenleme paneli (yalniz Hub'da, HubInteractable.OpenPulseRoom acar).
/// UI-04 (R15): solda jeton listesi, ortada kaidede fiziksel kalp ve P39 halkasinin yuvalari, sagda secili jetonun etkisi.
/// Aktif kalpte yuva secilir, acik jetona tiklamak onu secili yuvaya koyar (ayni jeton halkada en cok bir kez; Es tekrar
/// edebilir). Muhurlu kalp dizilimini salt okunur, uykudaki Insan Kalbi yalniz gercek savunma ilerlemesini gosterir.
/// Kaydet yalniz degisiklik varken acilir ve tek Save yapar; Vazgec / Esc taslagi atar. Plak harcamasi geri alinamaz:
/// panel icinde ayrica onaylanir ve hemen kaydedilir (tek modal kilidi bu panelde oldugu icin TempoModal kullanilamaz).
/// </summary>
public class NabizOdasiPanel : MonoBehaviour
{
    private const string ModalId = "nabiz_odasi";
    private const float RingSize = 660f, CenterX = 960f, CenterY = 566f;

    private static NabizOdasiPanel instance;

    public static bool IsPanelOpen => instance != null && instance.isOpen;

    /// <summary>Paneli acar (yoksa kurar). Kilit kontrolu cagirana aittir (HubInteractable Seytan Boynuzu'nu sorar).</summary>
    public static void Open()
    {
        if (instance == null)
        {
            var go = new GameObject("NabizOdasiPanel");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<NabizOdasiPanel>();
        }
        instance.TryOpen();
    }

    // ---- durum
    private bool isOpen;
    private PulseHeart tab = PulseHeart.Demon;
    private readonly List<PulseTokenId>[] work = { new List<PulseTokenId>(), new List<PulseTokenId>() };
    private readonly List<PulseTokenId>[] saved = { new List<PulseTokenId>(), new List<PulseTokenId>() };
    private readonly int[] selectedSlot = new int[2];
    private PulseTokenId infoToken = PulseTokenId.Es;
    private PulseTokenId? askedPlak;
    private string message = string.Empty;

    // ---- arayuz
    private GameObject root;
    private RectTransform body;
    private RectTransform detail;

    /// <summary>Taslak kayittan farkli mi (Kaydet yalniz o zaman acilir).</summary>
    public bool Dirty => !NabizDraftRules.Same(work[0], saved[0]) || !NabizDraftRules.Same(work[1], saved[1]);
    public int DraftLength => work[(int)tab].Count;
    public bool PlakAsked => askedPlak.HasValue;

    /// <summary>Halka uzunlugu ust siniri. Kapasite anahtarlari sonraki dalgada gelir; simdilik sabit.</summary>
    private static int SlotCap(PulseHeart heart) => Mathf.Min(PulseRing.MaxSteps, PulseRingRules.MaxUnlockedSlots(heart));

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        Canvas canvas = TempoCanvasFactory.Create("Canvas", 195, transform);
        root = TempoCanvasFactory.Rect("Root", canvas.transform).gameObject;
        TempoCanvasFactory.Stretch((RectTransform)root.transform);
        KosuKit.Ground(root.transform, "seals", TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.45f));
        body = KosuKit.Stage(root.transform);
        root.SetActive(false);
        SceneManager.activeSceneChanged += HandleSceneChanged;
    }

    private void OnDestroy()
    {
        SceneManager.activeSceneChanged -= HandleSceneChanged;
        if (isOpen) Close();
        if (instance == this) instance = null;
    }

    private void HandleSceneChanged(Scene from, Scene to)
    {
        if (isOpen) Close();
    }

    // ================================================================ yasam dongusu
    private void TryOpen()
    {
        if (isOpen) return;
        if (SaveManager.Instance == null || SaveManager.Instance.data == null) return;
        if (GamePause.IsPaused) return;
        if (!ModalUIManager.Instance.TryOpenModal(ModalId, root)) return;

        AtelierKit.SetPlayerMovement(false);
        EnsureEventSystem();

        PulseRingRules.EnsureHumanStarters(SaveManager.Instance.data); // bellekte; Kaydet / plak kullanimiyla diske yazilir
        for (int h = 0; h < 2; h++)
        {
            work[h] = PulseRingRules.LoadSteps((PulseHeart)h);
            saved[h] = new List<PulseTokenId>(work[h]);
            selectedSlot[h] = 0;
        }
        message = string.Empty;
        askedPlak = null;
        tab = PulseHeart.Demon;
        infoToken = work[0].Count > 0 ? work[0][0] : PulseTokenId.Es;

        isOpen = true;
        EscapeRouter.Push(this, Close);
        root.SetActive(true);
        Refresh();
    }

    private void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        EscapeRouter.Pop(this);
        if (root != null) root.SetActive(false);
        ModalUIManager.Release(ModalId);
        AtelierKit.SetPlayerMovement(true);
        HubInteractable.ShowAllPrompts();
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
    }

    // ================================================================ eylemler
    private void Save()
    {
        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        if (data != null && Dirty)
        {
            for (int h = 0; h < 2; h++)
            {
                var heart = (PulseHeart)h;
                if (PulseRingRules.GetStatus(heart) != PulseHeartStatus.Active) continue;
                PulseRingRules.WriteSteps(heart, work[h]);
                PulseHeartCommit.GetMemory(heart).signature = null; // halka bastan baslar
            }
            SaveManager.Instance.Save();

            PulseRingController controller = FindAnyObjectByType<PulseRingController>();
            if (controller != null) controller.ReloadFromSave();
        }
        Close();
    }

    private void SetTab(PulseHeart heart)
    {
        if (tab == heart) return;
        tab = heart;
        IReadOnlyList<PulseTokenId> list = work[(int)tab];
        infoToken = list.Count > 0 ? list[Mathf.Clamp(selectedSlot[(int)tab], 0, list.Count - 1)] : PulseTokenId.Es;
        Changed();
    }

    private void ChangeLength(int delta)
    {
        List<PulseTokenId> list = work[(int)tab];
        int target = Mathf.Clamp(list.Count + delta, PulseRing.MinSteps, Mathf.Max(list.Count, SlotCap(tab)));
        while (list.Count < target) list.Add(PulseTokenId.Es);
        while (list.Count > target) list.RemoveAt(list.Count - 1);
        selectedSlot[(int)tab] = Mathf.Clamp(selectedSlot[(int)tab], 0, list.Count - 1);
        Changed();
    }

    private void SelectSlot(int slot)
    {
        selectedSlot[(int)tab] = slot;
        infoToken = work[(int)tab][slot];
        Changed();
    }

    /// <summary>Acik jeton secili yuvaya girer. Halkada duran jeton tasinmaz, yuvasi secilir; kilitli jeton yalniz gosterilir.</summary>
    private void PickToken(PulseTokenId token)
    {
        List<PulseTokenId> list = work[(int)tab];
        infoToken = token;
        if (PulseRingRules.IsUnlocked(tab, token))
        {
            int used = token == PulseTokenId.Es ? -1 : list.IndexOf(token);
            if (used >= 0) selectedSlot[(int)tab] = used;
            else list[Mathf.Clamp(selectedSlot[(int)tab], 0, list.Count - 1)] = token;
        }
        Changed();
    }

    /// <summary>Ilk istek onay sorar, ayni jetona ikinci istek plagi harcar.</summary>
    private void UsePlak(PulseTokenId token)
    {
        if (!NabizDraftRules.PlakConfirmed(askedPlak, token))
        {
            askedPlak = token;
            message = string.Empty;
            Refresh();
            return;
        }
        bool ok = PulseRingRules.TryUnlockWithPlak(token);
        Changed();
        message = ok ? PulseTokens.DisplayName(token) + " kalıcı olarak açıldı." : "Plak kullanılamadı.";
        Refresh();
    }

    private void Changed()
    {
        message = string.Empty;
        askedPlak = null;
        Refresh();
    }

    // ================================================================ icerik
    private static Color Accent(PulseHeart h) => h == PulseHeart.Human ? TempoUITheme.Hex(0x9CC9EE) : TempoUITheme.Crimson;

    private void Refresh()
    {
        KosuKit.Clear(body);
        detail = null;
        KosuKit.Header(body, "Hub", "Nabız Odası", 22f);
        BuildTab(PulseHeart.Demon, "İblis Kalbi", 664f);
        BuildTab(PulseHeart.Human, "İnsan Kalbi", 978f);

        PulseHeartStatus status = PulseRingRules.GetStatus(tab);
        bool editable = status == PulseHeartStatus.Active;

        Color glow = tab == PulseHeart.Human ? TempoUITheme.Hex(0x5B4BB0) : TempoUITheme.Hex(0xA01C3C);
        UIGradients.Layer(body, "HeartGlow", UIGradients.Radial, new Vector2(0.29f, 0.12f), new Vector2(0.71f, 0.82f), TempoUITheme.WithAlpha(glow, 0.5f));
        KosuKit.Pic(body, UIScreenArt.Get("p24_edge"), CenterX - 320f, 776f, 640f, 184f).gameObject.name = "Pedestal";
        if (status != PulseHeartStatus.Dormant)
            KosuKit.Pic(body, UIScreenArt.Get(tab == PulseHeart.Human ? "p39_ring_human" : "p39_ring_demon"),
                CenterX - RingSize * 0.5f, CenterY - RingSize * 0.5f, RingSize, RingSize).gameObject.name = "Ring";

        float s = status == PulseHeartStatus.Dormant ? 540f : 420f;
        float hy = status == PulseHeartStatus.Dormant ? CenterY - 24f : CenterY;
        HeartVariant v = tab == PulseHeart.Human ? HeartVariant.HumanBlack : HeartVariant.DemonCrimson;
        KosuKit.Pic(body, UIArtSlots.Get(UIArtSlots.HeartLarge(v)), CenterX - s * 0.5f, hy - s * 0.5f, s, s).gameObject.name = "Heart";

        if (status == PulseHeartStatus.Dormant)
        {
            KosuKit.Pic(body, UIArtSlots.Get(UIArtSlots.HeartSleepOverlay), CenterX - s * 0.5f, hy - s * 0.5f, s, s).gameObject.name = "Sleep";
            BuildDormant();
        }
        else
        {
            if (!editable) // zincir kalbin uzerinden gecer, yuvalarin altinda kalir
                KosuKit.Pic(body, UIArtSlots.Get(UIArtSlots.HeartSealedOverlay), CenterX - 270f, CenterY - 270f, 540f, 540f).gameObject.name = "Chains";
            BuildSlots(editable);
            if (editable) BuildEditor();
            else BuildSealed();
        }

        if (editable)
        {
            KosuKit.Act(body, "Kaydet", ButtonKind.Primary, 674f, 956f, 276f, 64f, Save).interactable = Dirty;
            KosuKit.Act(body, "Vazgeç", ButtonKind.Secondary, 970f, 956f, 276f, 64f, Close);
        }
        else
            KosuKit.Act(body, "Geri", ButtonKind.Secondary, 822f, 956f, 276f, 64f, Close);

        if (status != PulseHeartStatus.Sealed)
            KosuKit.Text(body, HelpText(tab), 160f, 1032f, 1600f, 30f, 18f, KosuKit.Soft, TextAlignmentOptions.Top);
    }

    private static string HelpText(PulseHeart heart) => heart == PulseHeart.Demon
        ? "İsabet eden her saldırı halkayı bir adım ilerletir. Adım bir Vurgu saldırısına denk gelirse Çakışma olur."
        : "Başarılı Parry, kazanılan çarpışma ve gerçek tehlikeden kaçınma halkayı ilerletir. Adımdan sonra 1 sn içinde başlayan Vurgu, Çakışma üretir.";

    private void BuildTab(PulseHeart heart, string label, float x)
    {
        Button b = KosuKit.Act(body, label, heart == tab ? ButtonKind.Primary : ButtonKind.Secondary, x, 146f, 276f, 60f, () => SetTab(heart), 23f);
        PulseHeartStatus st = PulseRingRules.GetStatus(heart);
        if (st == PulseHeartStatus.Sealed) KosuKit.Pic(b.transform, UIScreenArt.Get("p21_locked"), 232f, 15f, 30f, 30f);
    }

    private void BuildSlots(bool editable)
    {
        List<PulseTokenId> list = work[(int)tab];
        int sel = Mathf.Clamp(selectedSlot[(int)tab], 0, Mathf.Max(0, list.Count - 1));
        float r = NabizDraftRules.SlotRadius(tab, RingSize);
        for (int i = 0; i < list.Count; i++)
        {
            int slot = i;
            PulseTokenId token = list[i];
            NabizDraftRules.SlotAt(i, list.Count, r, out float dx, out float dy);
            bool on = editable && i == sel;
            if (on)
            {
                Image halo = TempoCanvasFactory.Image(body, "SlotGlow", UIGradients.Radial, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.85f));
                TempoCanvasFactory.Place(halo.rectTransform, CenterX + dx - 96f, CenterY - dy - 96f, 192f, 192f);
            }
            RectTransform socket = KosuKit.Socket(body, UIIconCatalog.Get(UIIconIds.Pulse(token)), CenterX + dx - 60f, CenterY - dy - 60f, 120f);
            socket.gameObject.name = "Slot" + (i + 1);
            TextMeshProUGUI no = KosuKit.Text(body, (i + 1).ToString(), CenterX + dx + 50f, CenterY - dy - 66f, 40f, 30f, 21f, on ? TempoUITheme.Gold : KosuKit.Soft, TextAlignmentOptions.TopLeft);
            no.gameObject.name = "SlotNo";
            if (!editable) continue;
            Image hit = socket.GetComponent<Image>();
            hit.raycastTarget = true;
            Button b = socket.gameObject.AddComponent<Button>();
            b.targetGraphic = hit;
            b.onClick.AddListener(() => SelectSlot(slot));
        }
    }

    private RectTransform TokenRow(Transform parent, PulseTokenId token, float y, float h)
    {
        RectTransform row = TempoCanvasFactory.Rect("Jeton_" + token, parent);
        TempoCanvasFactory.Place(row, 28f, y, 430f, h);
        bool open = PulseRingRules.IsUnlocked(tab, token);
        KosuKit.Pic(row, UIIconCatalog.Get(UIIconIds.Pulse(token)), 18f, 5f, h - 10f, h - 10f, open ? Color.white : new Color(0.62f, 0.6f, 0.68f, 0.75f));
        KosuKit.Name(row, PulseTokens.DisplayName(token), 104f, h * 0.5f - 17f, 260f, 24f, open ? TempoUITheme.Ivory : KosuKit.Soft);
        if (open) KosuKit.Pic(row, UIGlyphs.Get(UIGlyphs.Kind.Diamond), 390f, h * 0.5f - 9f, 18f, 18f, Accent(tab)).gameObject.name = "Open";
        else KosuKit.Pic(row, UIScreenArt.Get("p21_locked"), 384f, h * 0.5f - 16f, 32f, 32f).gameObject.name = "Locked";
        return row;
    }

    // ---------------------------------------------------------------- aktif kalp
    private void BuildEditor()
    {
        RectTransform left = KosuKit.Plate(body, "Jetonlar", 68f, 226f, 486f, 690f);
        KosuKit.Section(left, tab == PulseHeart.Human ? "İnsan Kalbi jetonları" : "İblis Kalbi jetonları", 0f, 32f, 486f, 20f);
        List<PulseTokenId> list = work[(int)tab];
        int sel = Mathf.Clamp(selectedSlot[(int)tab], 0, list.Count - 1);
        float y = 76f;
        foreach (PulseTokenId token in PulseTokens.All)
        {
            if (token != PulseTokenId.Es)
            {
                PulseTokenDefinition d = PulseTokenLibrarySO.Get(token);
                if (!(tab == PulseHeart.Human ? d.UsableByHuman : d.UsableByDemon)) continue;
            }
            PulseTokenId captured = token;
            RectTransform row = TokenRow(left, token, y, 66f);
            KosuKit.RowButton(row, token == infoToken, TempoUITheme.VioletSoft, () => PickToken(captured));
            foreach (string layer in new[] { "Hover", "Edge", "SelectedGlow" }) // zemin katmanlari ikon ve yazinin altinda
                if (row.Find(layer) is Transform t) t.SetAsFirstSibling();
            AddHover(row.gameObject, token);
            y += 70f;
        }

        KosuKit.Hair(left, 60f, 578f, 366f, 0.35f);
        KosuKit.Text(left, "Halka uzunluğu", 46f, 604f, 190f, 46f, 20f, KosuKit.Soft, TextAlignmentOptions.MidlineLeft);
        KosuKit.Act(left, "−", ButtonKind.Secondary, 250f, 602f, 56f, 48f, () => ChangeLength(-1)).interactable = list.Count > PulseRing.MinSteps;
        KosuKit.Name(left, list.Count.ToString(), 312f, 608f, 56f, 28f, TempoUITheme.Ivory, TextAlignmentOptions.Center);
        KosuKit.Act(left, "+", ButtonKind.Secondary, 374f, 602f, 56f, 48f, () => ChangeLength(1)).interactable = list.Count < SlotCap(tab);

        RectTransform right = KosuKit.Plate(body, "Detay", 1366f, 226f, 486f, 690f);
        detail = TempoCanvasFactory.Rect("Icerik", right);
        TempoCanvasFactory.Stretch(detail);
        RefreshDetail();
    }

    private void RefreshDetail()
    {
        if (detail == null) return;
        KosuKit.Clear(detail);
        PulseTokenId token = infoToken;
        Color accent = Accent(tab);
        bool rest = token == PulseTokenId.Es;
        KosuKit.Pic(detail, UIIconCatalog.Get(UIIconIds.Pulse(token)), 173f, 34f, 140f, 140f);
        KosuKit.Name(detail, PulseTokens.DisplayName(token), 30f, 182f, 426f, 40f, TempoUITheme.Ivory, TextAlignmentOptions.Center);
        PulseTokenDefinition d = rest ? null : PulseTokenLibrarySO.Get(token);
        if (!rest)
            KosuKit.Text(detail, RarityName(d.rarity) + "  ·  " + (d.restSteps > 0 ? "ateşledikten sonra " + d.restSteps + " tur dinlenir" : "dinlenme yok"),
                30f, 238f, 426f, 26f, 18f, KosuKit.Soft, TextAlignmentOptions.Top);
        KosuKit.Hair(detail, 50f, 276f, 386f, 0.5f);
        Heading("Normal etki", 292f, accent);
        Body(rest ? PulseTokens.Description(token) : d.description, 322f, KosuKit.Soft);
        if (!rest)
        {
            Heading("Çakışma", 412f, accent);
            bool conflict = PulseRingRules.CanConflict(tab);
            Body(conflict ? Bare(d.conflictDescription) : "İkincil kalp kendi Çakışmasını üretmez.", 442f, conflict ? KosuKit.Soft : TempoUITheme.TextDim);
        }

        if (!rest && !PulseRingRules.IsUnlocked(tab, token)) BuildPlak(token);
        else if (!string.IsNullOrEmpty(message))
            KosuKit.Text(detail, message, 40f, 600f, 406f, 52f, 19f, TempoUITheme.Gold, TextAlignmentOptions.Center);

        void Heading(string text, float y, Color c)
        {
            TextMeshProUGUI t = KosuKit.Section(detail, text, 0f, y, 486f, 18f);
            t.color = c;
        }
        void Body(string text, float y, Color c)
        {
            TextMeshProUGUI t = KosuKit.Text(detail, text, 42f, y, 402f, 84f, 20f, c, TextAlignmentOptions.Top);
            t.enableAutoSizing = true;
            t.fontSizeMax = 20f;
            t.fontSizeMin = 15f;
        }
    }

    private void BuildPlak(PulseTokenId token)
    {
        KosuKit.Hair(detail, 50f, 532f, 386f, 0.35f);
        string plak = PulseTokens.DisplayName(token) + " Plağı";
        int count = InventoryService.GetCount(ItemIds.PlakFor(token.ToString()));
        Sprite icon = UIIconCatalog.Get(UIIconIds.Item(ItemIds.PlakFor(token.ToString())));
        if (count <= 0)
        {
            KosuKit.Pic(detail, icon, 46f, 566f, 72f, 72f, new Color(0.7f, 0.7f, 0.75f, 0.7f));
            KosuKit.Text(detail, plak + " gerekir.\nEnvanterinde yok.", 132f, 566f, 310f, 72f, 19f, KosuKit.Soft, TextAlignmentOptions.MidlineLeft);
            return;
        }
        if (askedPlak == token)
        {
            KosuKit.Text(detail, "1 " + plak + " harcanır ve jeton kalıcı olarak açılır. Geri alınamaz.", 42f, 544f, 402f, 56f, 18f, TempoUITheme.Ivory, TextAlignmentOptions.Center);
            KosuKit.Act(detail, "Plağı Harca", ButtonKind.Primary, 42f, 606f, 206f, 54f, () => UsePlak(token), 20f);
            KosuKit.Act(detail, "Vazgeç", ButtonKind.Secondary, 258f, 606f, 186f, 54f, Changed, 20f);
            return;
        }
        KosuKit.Pic(detail, icon, 46f, 566f, 72f, 72f);
        KosuKit.Act(detail, plak + (count > 1 ? " ×" + count : string.Empty) + " Kullan", ButtonKind.Secondary, 132f, 572f, 312f, 58f, () => UsePlak(token), 19f);
    }

    // ---------------------------------------------------------------- muhurlu ve uykuda
    private void BuildSealed()
    {
        RectTransform left = KosuKit.Plate(body, "MuhurluHalka", 68f, 226f, 486f, 666f);
        KosuKit.Section(left, "Mühürlü halka", 0f, 36f, 486f, 20f);
        List<PulseTokenId> list = work[(int)tab];
        for (int i = 0; i < list.Count; i++) TokenRow(left, list[i], 86f + i * 74f, 66f);
        float y = 86f + list.Count * 74f + 20f;
        KosuKit.Hair(left, 50f, y, 386f, 0.5f);
        KosuKit.Text(left, "Mevcut dizilimin korunuyor.", 54f, y + 28f, 380f, 60f, 20f, KosuKit.Soft);

        string heart = tab == PulseHeart.Human ? "İnsan Kalbi" : "İblis Kalbi";
        RectTransform right = KosuKit.Plate(body, "Muhur", 1352f, 298f, 512f, 476f);
        KosuKit.Pic(right, UIScreenArt.Get("p21_locked"), 211f, 46f, 90f, 90f);
        KosuKit.Name(right, heart + " Mühürlü", 30f, 160f, 452f, 36f, TempoUITheme.Ivory, TextAlignmentOptions.Center);
        KosuKit.Text(right, HeroFormState.Current == TempoBladeForm.Demon ? "İblis formunu seçtin." : "İnsan formunu seçtin.",
            30f, 216f, 452f, 30f, 20f, KosuKit.Soft, TextAlignmentOptions.Top);
        KosuKit.Hair(right, 60f, 262f, 392f, 0.4f);
        KosuKit.Pic(right, UIIconCatalog.Get(UIIconIds.Item(ItemIds.EbeveynMuhru)), 62f, 296f, 104f, 104f);
        KosuKit.Text(right, "Ebeveynin Mührü", 186f, 312f, 290f, 32f, 22f, TempoUITheme.Ivory);
        KosuKit.Text(right, "Gerekli eşya", 186f, 348f, 290f, 30f, 18f, TempoUITheme.Gold);
    }

    private void BuildDormant()
    {
        int n = Mathf.Min(PulseRingRules.HumanHeartProgress(), PulseRingRules.HumanAwakenThreshold);
        RectTransform right = KosuKit.Plate(body, "Uyku", 1352f, 298f, 512f, 476f);
        KosuKit.Pic(right, UIIconCatalog.Get(UIIconIds.Seal(SkillTreeIds.Parry)), 204f, 40f, 104f, 104f);
        KosuKit.Name(right, "İnsan Kalbi Uykuda", 30f, 166f, 452f, 36f, TempoUITheme.Ivory, TextAlignmentOptions.Center);
        KosuKit.Section(right, "Savunma " + n + " / " + PulseRingRules.HumanAwakenThreshold, 0f, 254f, 512f, 24f);
        const float size = 22f, gap = 18f;
        float w = PulseRingRules.HumanAwakenThreshold * (size + gap) - gap;
        KosuKit.Diamonds(right, (512f - w) * 0.5f, 312f, PulseRingRules.HumanAwakenThreshold, n, size, gap, Accent(PulseHeart.Human));
        KosuKit.Text(right, "Savunma başarıların onu uyandırır.", 40f, 372f, 432f, 60f, 19f, KosuKit.Soft, TextAlignmentOptions.Top);
    }

    private static string RarityName(ItemRarity r)
    {
        switch (r)
        {
            case ItemRarity.Nadir: return "Nadir";
            case ItemRarity.Destansi: return "Destansı";
            case ItemRarity.Efsanevi: return "Efsanevi";
            case ItemRarity.Mitik: return "Mitik";
            default: return "Normal";
        }
    }

    /// <summary>Uzerine gelinen jetonun etkisi yerlestirmeden okunur; plak onayi beklerken detay degismez.</summary>
    private void AddHover(GameObject go, PulseTokenId token)
    {
        var trigger = go.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        entry.callback.AddListener(_ =>
        {
            if (askedPlak.HasValue || infoToken == token) return;
            infoToken = token;
            message = string.Empty;
            RefreshDetail();
        });
        trigger.triggers.Add(entry);
    }

    /// <summary>Bolum basligi zaten "Cakisma": veri metnindeki on ek ekranda tekrar etmez.</summary>
    private static string Bare(string text)
    {
        const string prefix = "Çakışma: ";
        if (string.IsNullOrEmpty(text) || !text.StartsWith(prefix, System.StringComparison.Ordinal) || text.Length == prefix.Length) return text;
        return char.ToUpper(text[prefix.Length], new System.Globalization.CultureInfo("tr-TR")) + text.Substring(prefix.Length + 1);
    }
}
