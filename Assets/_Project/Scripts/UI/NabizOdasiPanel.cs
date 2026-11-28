using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Nabiz Odasi: iki kalbin halkalarini duzenleme paneli (yalniz Hub'da, HubInteractable.OpenPulseRoom acar).
/// Calisma aninda kurulur. Sekmeler: Iblis Kalbi / Insan Kalbi. Uyumamis Insan Kalbi ilerlemeyi ("n / 10"),
/// muhurlu kalp nedenini salt okunur gosterir. Aktif kalpte: halka uzunlugu, yuva basina jeton secimi (acik tokenlar,
/// ayni jeton halkada en cok bir kez; Es tekrar edebilir), jeton aciklamalari ve plak ile jeton acma.
/// Kaydet kayda yazar ve tek Save yapar; Vazgec / Esc degisiklikleri atar. Plak harcamasi geri alinamaz: hemen kaydedilir.
/// </summary>
public class NabizOdasiPanel : MonoBehaviour
{
    private const string ModalId = "nabiz_odasi";

    private static NabizOdasiPanel instance;
    private static int closedFrame = -1;

    /// <summary>Panel bu karede kapandi mi (Esc'nin duraklatmayi da tetiklemesini onlemek icin).</summary>
    public static bool ClosedThisFrame => closedFrame == Time.frameCount;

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
    private readonly int[] selectedSlot = new int[2];
    private PulseTokenId infoToken = PulseTokenId.Es;
    private string message = string.Empty;

    // ---- arayuz
    private GameObject root;
    private RectTransform body;
    private TMP_Text infoTitle;
    private TMP_Text infoMeta;
    private TMP_Text infoDesc;
    private TMP_Text infoConflict;

    /// <summary>Halka uzunlugu ust siniri. Kapasite anahtarlari sonraki dalgada gelir; simdilik sabit.</summary>
    private int SlotCap(PulseHeart heart) => Mathf.Min(PulseRing.MaxSteps, PulseRingRules.MaxUnlockedSlots(heart));

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        Build();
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
        if (PauseManager.Instance != null && PauseManager.Instance.IsMenuOpen) return;
        if (ModalUIManager.HasOpenModal) return;
        if (!ModalUIManager.Instance.TryOpenModal(ModalId, root)) return;

        SetPlayerMovement(false);
        EnsureEventSystem();

        PulseRingRules.EnsureHumanStarters(SaveManager.Instance.data); // bellekte; Kaydet / plak kullanimiyla diske yazilir
        work[(int)PulseHeart.Demon] = PulseRingRules.LoadSteps(PulseHeart.Demon);
        work[(int)PulseHeart.Human] = PulseRingRules.LoadSteps(PulseHeart.Human);
        selectedSlot[0] = selectedSlot[1] = 0;
        message = string.Empty;
        tab = PulseHeart.Demon;
        infoToken = work[0].Count > 0 ? work[0][0] : PulseTokenId.Es;

        isOpen = true;
        root.SetActive(true);
        Refresh();
    }

    private void Close()
    {
        if (!isOpen) return;
        closedFrame = Time.frameCount;
        isOpen = false;
        if (root != null) root.SetActive(false);
        if (ModalUIManager.CurrentModalId == ModalId)
            ModalUIManager.Instance.CloseModal(ModalId);
        SetPlayerMovement(true);
        HubInteractable.ShowAllPrompts();
    }

    private void Update()
    {
        if (!isOpen) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            Close();
    }

    private static void SetPlayerMovement(bool enabled)
    {
        PlayerController pc = FindAnyObjectByType<PlayerController>();
        if (pc == null) return;
        pc.canMove = enabled;
        Rigidbody2D rb = pc.GetComponent<Rigidbody2D>();
        if (rb != null && !enabled) rb.linearVelocity = Vector2.zero;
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
        if (data != null)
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
        message = string.Empty;
        IReadOnlyList<PulseTokenId> list = work[(int)tab];
        int sel = Mathf.Clamp(selectedSlot[(int)tab], 0, Mathf.Max(0, list.Count - 1));
        infoToken = list.Count > 0 ? list[sel] : PulseTokenId.Es;
        Refresh();
    }

    private void ChangeLength(int delta)
    {
        List<PulseTokenId> list = work[(int)tab];
        int target = Mathf.Clamp(list.Count + delta, PulseRing.MinSteps, Mathf.Max(list.Count, SlotCap(tab)));
        while (list.Count < target) list.Add(PulseTokenId.Es);
        while (list.Count > target) list.RemoveAt(list.Count - 1);
        selectedSlot[(int)tab] = Mathf.Clamp(selectedSlot[(int)tab], 0, list.Count - 1);
        message = string.Empty;
        Refresh();
    }

    private void SelectSlot(int slot)
    {
        selectedSlot[(int)tab] = slot;
        infoToken = work[(int)tab][slot];
        message = string.Empty;
        Refresh();
    }

    private void PickToken(PulseTokenId token)
    {
        List<PulseTokenId> list = work[(int)tab];
        int sel = Mathf.Clamp(selectedSlot[(int)tab], 0, list.Count - 1);
        list[sel] = token;
        infoToken = token;
        message = string.Empty;
        Refresh();
    }

    private void UsePlak(PulseTokenId token)
    {
        if (PulseRingRules.TryUnlockWithPlak(token))
            message = PulseTokens.DisplayName(token) + " açıldı.";
        else
            message = "Plak kullanılamadı.";
        Refresh();
    }

    // ================================================================ icerik
    private void Refresh()
    {
        if (body == null) return;
        for (int i = body.childCount - 1; i >= 0; i--)
            Destroy(body.GetChild(i).gameObject);
        infoTitle = infoMeta = infoDesc = infoConflict = null;

        BuildTabs();

        PulseHeartStatus status = PulseRingRules.GetStatus(tab);
        bool editable = status == PulseHeartStatus.Active;
        BuildStatus(status);

        if (status != PulseHeartStatus.Dormant)
        {
            BuildRing(editable);
            if (editable) BuildPicker();
            BuildInfo();
            if (editable) BuildPlak();
        }
        RefreshInfo();
    }

    private void BuildTabs()
    {
        BuildTab(PulseHeart.Demon, "İblis Kalbi", 40f);
        BuildTab(PulseHeart.Human, "İnsan Kalbi", 340f);

        if (!string.IsNullOrEmpty(message))
        {
            TMP_Text m = NewText(body, 20f, TempoUITheme.FontRole.Body, TempoUITheme.Cyan);
            m.alignment = TextAlignmentOptions.MidlineRight;
            m.text = message;
            Place(m.rectTransform, 700f, -132f, 760f, 40f);
        }
    }

    private void BuildTab(PulseHeart heart, string label, float x)
    {
        PulseHeartStatus st = PulseRingRules.GetStatus(heart);
        string suffix = st == PulseHeartStatus.Dormant ? "  (uykuda)" : st == PulseHeartStatus.Sealed ? "  (mühürlü)" : string.Empty;
        Button b = MakeButton(body, label + suffix, heart == tab ? TempoButtonFX.Variant.Accent : TempoButtonFX.Variant.Solid,
            () => SetTab(heart), 280f, 52f);
        Place((RectTransform)b.transform, x, -126f, 280f, 52f);
    }

    private void BuildStatus(PulseHeartStatus status)
    {
        string text;
        Color color;
        if (status == PulseHeartStatus.Dormant)
        {
            int n = Mathf.Min(PulseRingRules.HumanHeartProgress(), PulseRingRules.HumanAwakenThreshold);
            text = "İnsan Kalbi henüz uyanmadı. Savunma başarıları: " + n + " / " + PulseRingRules.HumanAwakenThreshold +
                   "\nParry, kılıç çarpışması, gerçek tehlikeden dash ve Kanlı Kabul sayılır.";
            color = TempoUITheme.TextMuted;

            // ilerleme cubugu
            RectTransform bar = NewRect("ProgressBar", body);
            Place(bar, 40f, -262f, 600f, 14f);
            var barBg = bar.gameObject.AddComponent<Image>();
            barBg.color = TempoUITheme.PanelHigh;
            barBg.raycastTarget = false;
            RectTransform fill = NewRect("Fill", bar);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(Mathf.Clamp01(n / (float)PulseRingRules.HumanAwakenThreshold), 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            var fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.color = TempoUITheme.Cyan;
            fillImg.raycastTarget = false;
        }
        else if (status == PulseHeartStatus.Sealed)
        {
            text = PulseRingRules.SealReason(tab);
            color = TempoUITheme.Crimson;
        }
        else if (tab == PulseHeart.Demon)
        {
            text = "İblis Kalbi: isabet eden her saldırı halkayı bir adım ilerletir. Bir Vurgu saldırısı denk gelirse Çakışma olur.";
            color = TempoUITheme.TextMuted;
        }
        else
        {
            text = "İnsan Kalbi: başarılı parry, kılıç çarpışması, gerçek tehlikeden dash ve Kanlı Kabul halkayı ilerletir. " +
                   "Adımdan sonra 1 sn içinde başlayan Vurgu saldırısı etkiyi Çakışma sürümüne yükseltir.";
            color = TempoUITheme.TextMuted;
        }

        TMP_Text t = NewText(body, 19f, TempoUITheme.FontRole.Body, color);
        t.textWrappingMode = TextWrappingModes.Normal;
        t.text = text;
        Place(t.rectTransform, 40f, -190f, 1420f, 64f);
    }

    private void BuildRing(bool editable)
    {
        List<PulseTokenId> list = work[(int)tab];
        int sel = Mathf.Clamp(selectedSlot[(int)tab], 0, Mathf.Max(0, list.Count - 1));

        TMP_Text head = NewText(body, 17f, TempoUITheme.FontRole.Heading, TempoUITheme.Cyan);
        head.text = "HALKA  ·  " + list.Count + " YUVA";
        head.characterSpacing = 5f;
        Place(head.rectTransform, 40f, -276f, 260f, 24f);

        if (editable)
        {
            int cap = Mathf.Max(list.Count, SlotCap(tab));
            Button minus = MakeButton(body, "–", TempoButtonFX.Variant.Solid, () => ChangeLength(-1), 44f, 32f);
            minus.interactable = list.Count > PulseRing.MinSteps;
            Place((RectTransform)minus.transform, 310f, -270f, 44f, 32f);
            Button plus = MakeButton(body, "+", TempoButtonFX.Variant.Solid, () => ChangeLength(1), 44f, 32f);
            plus.interactable = list.Count < SlotCap(tab) && list.Count < cap + 1;
            Place((RectTransform)plus.transform, 360f, -270f, 44f, 32f);
        }

        for (int i = 0; i < list.Count; i++)
        {
            PulseTokenId token = list[i];
            int slot = i;
            bool selected = editable && i == sel;
            Button b = MakeButton(body, (i + 1) + ".  " + PulseTokens.DisplayName(token),
                selected ? TempoButtonFX.Variant.Accent : TempoButtonFX.Variant.Solid,
                () => SelectSlot(slot), 400f, 46f, 60f);
            b.interactable = editable;
            Place((RectTransform)b.transform, 40f, -312f - i * 52f, 400f, 46f);
            AddGlyph((RectTransform)b.transform, token);
            AddHover(b.gameObject, token);
        }
    }

    private void BuildPicker()
    {
        List<PulseTokenId> list = work[(int)tab];
        int sel = Mathf.Clamp(selectedSlot[(int)tab], 0, list.Count - 1);

        TMP_Text head = NewText(body, 17f, TempoUITheme.FontRole.Heading, TempoUITheme.Cyan);
        head.text = "JETON  ·  YUVA " + (sel + 1);
        head.characterSpacing = 5f;
        Place(head.rectTransform, 480f, -276f, 400f, 24f);

        List<PulseTokenId> options = new List<PulseTokenId> { PulseTokenId.Es };
        options.AddRange(PulseRingRules.UnlockedTokens(tab));

        for (int i = 0; i < options.Count; i++)
        {
            PulseTokenId token = options[i];
            bool usedElsewhere = false;
            if (token != PulseTokenId.Es)
                for (int s = 0; s < list.Count; s++)
                    if (s != sel && list[s] == token) { usedElsewhere = true; break; }

            bool current = list[sel] == token;
            string label = PulseTokens.DisplayName(token) + (usedElsewhere ? "  (halkada)" : string.Empty);
            Button b = MakeButton(body, label, current ? TempoButtonFX.Variant.Accent : TempoButtonFX.Variant.Solid,
                () => PickToken(token), 400f, 40f, 60f);
            b.interactable = !usedElsewhere;
            Place((RectTransform)b.transform, 480f, -312f - i * 44f, 400f, 40f);
            AddGlyph((RectTransform)b.transform, token);
            AddHover(b.gameObject, token);
        }
    }

    private void BuildInfo()
    {
        RectTransform box = NewRect("InfoBox", body);
        Place(box, 930f, -276f, 530f, 262f);
        var img = box.gameObject.AddComponent<Image>();
        img.sprite = TempoUITheme.RoundedBox;
        img.type = Image.Type.Sliced;
        img.color = TempoUITheme.PanelHigh;
        img.raycastTarget = false;

        infoTitle = NewText(box, 28f, TempoUITheme.FontRole.Heading, TempoUITheme.TextBright);
        Place(infoTitle.rectTransform, 20f, -14f, 490f, 38f);

        infoMeta = NewText(box, 16f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
        Place(infoMeta.rectTransform, 20f, -54f, 490f, 24f);

        infoDesc = NewText(box, 19f, TempoUITheme.FontRole.Body, TempoUITheme.Text);
        infoDesc.textWrappingMode = TextWrappingModes.Normal;
        Place(infoDesc.rectTransform, 20f, -84f, 490f, 78f);

        infoConflict = NewText(box, 19f, TempoUITheme.FontRole.Body, TempoUITheme.Violet);
        infoConflict.textWrappingMode = TextWrappingModes.Normal;
        Place(infoConflict.rectTransform, 20f, -166f, 490f, 78f);
    }

    private void RefreshInfo()
    {
        if (infoTitle == null) return;
        PulseTokenId token = infoToken;
        if (token == PulseTokenId.Es)
        {
            infoTitle.text = "Es";
            infoTitle.color = TempoUITheme.TextMuted;
            infoMeta.text = string.Empty;
            infoDesc.text = PulseTokens.Description(token);
            infoConflict.text = string.Empty;
            return;
        }

        PulseTokenDefinition d = PulseTokenLibrarySO.Get(token);
        infoTitle.text = d.displayName;
        infoTitle.color = d.color;
        string rest = d.restSteps > 0 ? "ateşledikten sonra " + d.restSteps + " tur dinlenir" : "dinlenme yok";
        infoMeta.text = RarityName(d.rarity) + "  ·  " + HeartName(d.heart) + "  ·  " + rest;
        infoDesc.text = d.description;
        infoConflict.text = d.conflictDescription;
    }

    private void BuildPlak()
    {
        TMP_Text head = NewText(body, 17f, TempoUITheme.FontRole.Heading, TempoUITheme.Cyan);
        head.text = "PLAK KULLAN";
        head.characterSpacing = 5f;
        Place(head.rectTransform, 930f, -552f, 400f, 24f);

        int shown = 0;
        for (int i = 0; i < PulseTokens.All.Length; i++)
        {
            PulseTokenId token = PulseTokens.All[i];
            if (token == PulseTokenId.Es) continue;
            if (!PulseRingRules.HasPlak(token) || PulseRingRules.IsFullyUnlocked(token)) continue;

            PulseTokenId captured = token;
            int count = InventoryService.GetCount(ItemIds.PlakFor(token.ToString()));
            Button b = MakeButton(body, PulseTokens.DisplayName(token) + " Plağı" + (count > 1 ? " ×" + count : string.Empty),
                TempoButtonFX.Variant.Solid, () => UsePlak(captured), 255f, 38f, 52f);
            Place((RectTransform)b.transform, 930f + (shown % 2) * 275f, -586f - (shown / 2) * 42f, 255f, 38f);
            AddGlyph((RectTransform)b.transform, token);
            AddHover(b.gameObject, token);
            shown++;
        }

        if (shown == 0)
        {
            TMP_Text none = NewText(body, 18f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
            none.text = "Kullanılabilir plak yok.";
            Place(none.rectTransform, 930f, -590f, 500f, 28f);
        }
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

    private static string HeartName(PulseHeartAffinity a)
    {
        switch (a)
        {
            case PulseHeartAffinity.Human: return "İnsan Kalbi";
            case PulseHeartAffinity.Both: return "Ortak";
            default: return "İblis Kalbi";
        }
    }

    // ================================================================ kurulum
    private void Build()
    {
        var canvasGo = new GameObject("Canvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 195;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        root = new GameObject("Root", typeof(RectTransform));
        root.transform.SetParent(canvasGo.transform, false);
        Stretch((RectTransform)root.transform);
        root.AddComponent<Image>().color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.78f);

        RectTransform card = NewRect("Card", root.transform);
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.pivot = new Vector2(0.5f, 0.5f);
        card.sizeDelta = new Vector2(1500f, 900f);
        var cardImg = card.gameObject.AddComponent<Image>();
        cardImg.sprite = TempoUITheme.RoundedBox;
        cardImg.type = Image.Type.Sliced;
        cardImg.color = TempoUITheme.WithAlpha(TempoUITheme.Panel, 0.97f);

        var stripe = NewRect("Stripe", card);
        stripe.anchorMin = new Vector2(0f, 0f);
        stripe.anchorMax = new Vector2(0f, 1f);
        stripe.pivot = new Vector2(0f, 0.5f);
        stripe.sizeDelta = new Vector2(5f, 0f);
        var stripeImg = stripe.gameObject.AddComponent<Image>();
        stripeImg.color = TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.85f);
        stripeImg.raycastTarget = false;

        TMP_Text eyebrow = NewText(card, 16f, TempoUITheme.FontRole.Heading, TempoUITheme.Cyan);
        eyebrow.text = "HUB";
        eyebrow.characterSpacing = 8f;
        Place(eyebrow.rectTransform, 40f, -22f, 600f, 22f);

        TMP_Text title = NewText(card, 46f, TempoUITheme.FontRole.Display, TempoUITheme.TextBright);
        title.text = "Nabız Odası";
        Place(title.rectTransform, 40f, -46f, 1100f, 58f);

        var rule = NewRect("Rule", card);
        rule.anchorMin = new Vector2(0f, 1f);
        rule.anchorMax = new Vector2(1f, 1f);
        rule.pivot = new Vector2(0.5f, 1f);
        rule.offsetMin = new Vector2(40f, -116f);
        rule.offsetMax = new Vector2(-40f, -113f);
        var ruleImg = rule.gameObject.AddComponent<Image>();
        ruleImg.color = TempoUITheme.Violet;
        ruleImg.raycastTarget = false;

        body = NewRect("Body", card);
        Stretch(body);

        // alt cubuk (yeniden kurulmaz)
        Button save = MakeButton(card, "Kaydet", TempoButtonFX.Variant.Accent, Save, 220f, 54f);
        PlaceBottomLeft((RectTransform)save.transform, 40f, 22f, 220f, 54f);
        Button cancel = MakeButton(card, "Vazgeç", TempoButtonFX.Variant.Solid, Close, 220f, 54f);
        PlaceBottomLeft((RectTransform)cancel.transform, 280f, 22f, 220f, 54f);

        TMP_Text hint = NewText(card, 17f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
        hint.alignment = TextAlignmentOptions.MidlineRight;
        hint.text = "Kapat: Esc  ·  Değişiklikler Kaydet ile geçerli olur";
        RectTransform hr = hint.rectTransform;
        hr.anchorMin = hr.anchorMax = new Vector2(1f, 0f);
        hr.pivot = new Vector2(1f, 0f);
        hr.sizeDelta = new Vector2(700f, 30f);
        hr.anchoredPosition = new Vector2(-40f, 34f);
    }

    /// <summary>Butonun soluna jeton rozeti (renkli kisaltma) ekler; TempoButtonFX yazisini etkilemez.</summary>
    private static void AddGlyph(RectTransform button, PulseTokenId token)
    {
        TMP_Text g = NewText(button, 18f, TempoUITheme.FontRole.Heading, PulseTokens.GetColor(token));
        g.text = PulseTokens.Glyph(token);
        g.alignment = TextAlignmentOptions.Center;
        g.characterSpacing = 0f;
        RectTransform r = g.rectTransform;
        r.anchorMin = new Vector2(0f, 0f);
        r.anchorMax = new Vector2(0f, 1f);
        r.pivot = new Vector2(0f, 0.5f);
        r.sizeDelta = new Vector2(44f, 0f);
        r.anchoredPosition = new Vector2(8f, 0f);
    }

    private void AddHover(GameObject go, PulseTokenId token)
    {
        var trigger = go.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        entry.callback.AddListener(_ =>
        {
            infoToken = token;
            RefreshInfo();
        });
        trigger.triggers.Add(entry);
    }

    private static Button MakeButton(Transform parent, string label, TempoButtonFX.Variant variant, Action onClick,
        float width, float height, float labelInset = 16f)
    {
        RectTransform rect = NewRect(label + "Button", parent);
        rect.sizeDelta = new Vector2(width, height);
        rect.gameObject.AddComponent<Image>();
        var button = rect.gameObject.AddComponent<Button>();
        TMP_Text text = NewText(rect, 20f, TempoUITheme.FontRole.Heading, TempoUITheme.TextBright);
        text.text = label;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.characterSpacing = 2f;
        RectTransform tr = text.rectTransform;
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(labelInset, 0f);
        tr.offsetMax = new Vector2(-8f, 0f);
        button.onClick.AddListener(() => onClick());
        TempoButtonFX.Apply(button, variant);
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
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    /// <summary>Ust-sol kosegene gore yerlestirir (y negatif asagi).</summary>
    private static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private static void PlaceBottomLeft(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0f, 0f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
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
