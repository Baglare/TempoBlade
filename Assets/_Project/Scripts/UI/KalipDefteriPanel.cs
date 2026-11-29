using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Kalip Defteri: kusanili silahin Olcu kaliplarini (nota dizisi, etki ozeti, kilit durumu) listeler.
/// Calisma aninda kurulur; TempoKeybinds.ExtraKey.PatternBook ile acilir/kapanir, Esc kapatir. Ana menude gizli.
/// Hub'da oyunu durdurmaz; oyun sahnesinde StatsPanel gibi ModalUIManager uzerinden oyunu duraklatir.
/// </summary>
public class KalipDefteriPanel : MonoBehaviour
{
    private const string ModalId = "kalip_defteri";
    private const float PollSeconds = 0.5f;

    private static KalipDefteriPanel instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("KalipDefteriPanel");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<KalipDefteriPanel>();
    }

    private GameObject root;
    private RectTransform content;
    private ScrollRect scroll;
    private TMP_Text weaponText;
    private TMP_Text layerText;
    private TMP_Text hintText;

    private bool isOpen;
    private bool openedAsModal;
    private bool modalClosePending;
    private float nextPoll;
    private string shownSignature = string.Empty;

    public bool IsOpen => isOpen;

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
        ReleaseModal();
        if (instance == this) instance = null;
    }

    private void HandleSceneChanged(Scene from, Scene to)
    {
        if (isOpen) Close();
    }

    private static bool IsMainMenu() => SceneManager.GetActiveScene().name == "MainMenu";

    private static bool IsInHub()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        return sceneName.Contains("Hub") || sceneName.Contains("hub");
    }

    // ================================================================ girdi / yasam dongusu
    private void Update()
    {
        if (IsMainMenu())
        {
            if (isOpen) Close();
            return;
        }
        if (Keyboard.current == null) return;

        if (isOpen && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }

        if (TempoKeybinds.WasPressed(TempoKeybinds.ExtraKey.PatternBook))
        {
            if (isOpen) Close();
            else TryOpen();
        }

        if (isOpen && Time.unscaledTime >= nextPoll)
        {
            nextPoll = Time.unscaledTime + PollSeconds;
            string signature = BuildSignature();
            if (signature != shownSignature) Refresh();
        }
    }

    // Modal kapanisi Esc ile ayni karede PauseManager'in duraklatma menusunu acmasin diye tum Update'lerden sonra yapilir.
    private void LateUpdate()
    {
        if (modalClosePending) ReleaseModal();
    }

    private void TryOpen()
    {
        if (isOpen) return;
        bool hub = IsInHub();
        if (PauseManager.Instance != null && PauseManager.Instance.IsMenuOpen) return;
        if (!hub)
        {
            if (ModalUIManager.HasOpenModal) return;
            if (Time.timeScale == 0f) return;
            if (!ModalUIManager.Instance.TryOpenModal(ModalId, root)) return;
            openedAsModal = true;
            SetPlayerMovement(false);
        }

        modalClosePending = false;
        isOpen = true;
        root.SetActive(true);
        UpdateHint();
        Refresh();
    }

    private void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        if (root != null) root.SetActive(false);
        if (openedAsModal) modalClosePending = true;
    }

    private void ReleaseModal()
    {
        modalClosePending = false;
        if (!openedAsModal) return;
        openedAsModal = false;
        if (ModalUIManager.CurrentModalId == ModalId)
            ModalUIManager.Instance.CloseModal(ModalId);
        SetPlayerMovement(true);
    }

    private static void SetPlayerMovement(bool enabled)
    {
        PlayerController pc = FindAnyObjectByType<PlayerController>();
        if (pc == null) return;
        pc.canMove = enabled;
        Rigidbody2D rb = pc.GetComponent<Rigidbody2D>();
        if (rb != null && !enabled) rb.linearVelocity = Vector2.zero;
    }

    // ================================================================ icerik
    private string BuildSignature()
    {
        PlayerCombat combat = FindAnyObjectByType<PlayerCombat>();
        if (combat == null) return "none";
        WeaponSO weapon = combat.currentWeapon;
        return (weapon != null ? weapon.GetEntityId().ToString() : "-") + "|" + (int)combat.CurrentWeaponRarity + "|" +
               combat.CurrentWeaponLevel + "|" + OlcuDefaults.UnlockAllForPrototype + "|" +
               PerkHooks.IsActive("C07") + PerkHooks.IsActive("C10");
    }

    // ================================================================ Bestekar (C07 Cift Yorum, C10 Buyuk Beste)
    // Secimler yalniz Hub'da degistirilir ve kayda yazilir (SaveData.composer); oyun sahnesinde salt okunur gosterilir.
    private static ComposerSaveState ComposerSave =>
        SaveManager.Instance != null && SaveManager.Instance.data != null ? SaveManager.Instance.data.composer : null;

    private static bool ComposerAlternatesOn => PerkHooks.IsActive("C07");
    private static bool ComposerSuiteOn => PerkHooks.IsActive("C10");

    private void CycleAlternate(ComboPattern pattern, List<ComboNote[]> options)
    {
        ComposerSaveState s = ComposerSave;
        if (s == null || pattern == null || options == null || options.Count == 0 || !IsInHub()) return;
        string current = s.GetAlternate(pattern.id);
        int index = -1;
        for (int i = 0; i < options.Count; i++)
            if (ComposerRules.Encode(options[i]) == current) index = i;
        int next = index + 1; // -1 (asil) -> 0 -> 1 -> ... -> asil
        s.SetAlternate(pattern.id, next < options.Count ? ComposerRules.Encode(options[next]) : null);
        SaveManager.Instance.Save();
        Refresh();
    }

    private void ToggleSuite(ComboPattern pattern, string weaponKey)
    {
        ComposerSaveState s = ComposerSave;
        if (s == null || pattern == null || !IsInHub()) return;
        List<string> suite = s.GetSuite(weaponKey);
        if (suite.Contains(pattern.id)) suite.Remove(pattern.id);
        else if (suite.Count < 3) suite.Add(pattern.id);
        else return;
        s.SetSuite(weaponKey, suite);
        SaveManager.Instance.Save();
        Refresh();
    }

    private void AddComposerHeader(string weaponKey, IReadOnlyList<ComboPattern> all)
    {
        ComposerSaveState s = ComposerSave;
        List<string> suite = s != null ? s.GetSuite(weaponKey) : new List<string>();
        var names = new List<string>();
        for (int i = 0; i < suite.Count; i++)
        {
            string n = suite[i];
            for (int k = 0; all != null && k < all.Count; k++)
                if (all[k] != null && all[k].id == suite[i] && !string.IsNullOrEmpty(all[k].displayName)) n = all[k].displayName;
            names.Add((i + 1) + ". " + n);
        }
        string line = suite.Count == 0
            ? "Büyük Beste: henüz sıra yok. Üç kalıbı sırayla seç; sırayla gerçek hedefe inen üçüncü Vurgu güçlenir."
            : "Büyük Beste: " + string.Join("  →  ", names) + (suite.Count < 3 ? "   (" + (3 - suite.Count) + " kalıp daha)" : "");
        if (!IsInHub()) line += "   · Sıra yalnız Hub'da değişir.";
        AddNote(line);
    }

    private static Button AddButton(Transform parent, string label, float x, float y, float w, float h, UnityEngine.Events.UnityAction onClick)
    {
        RectTransform rt = NewRect("Button", parent);
        Place(rt, x, y, w, h);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = TempoUITheme.RoundedBox;
        img.type = Image.Type.Sliced;
        img.color = TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.35f);
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        if (onClick != null) b.onClick.AddListener(onClick);
        TMP_Text t = NewText(rt, 17f, TempoUITheme.FontRole.Heading, TempoUITheme.TextBright);
        t.richText = true;
        t.alignment = TextAlignmentOptions.Center;
        t.text = label;
        Stretch(t.rectTransform);
        return b;
    }

    private static string GlyphsOf(ComboNote[] notes)
    {
        if (notes == null) return string.Empty;
        var parts = new string[notes.Length];
        for (int i = 0; i < notes.Length; i++) parts[i] = OlcuDefaults.NoteGlyph(notes[i]);
        return string.Join(" ", parts);
    }

    /// <summary>Acik kalip satirina Bestekar denetimleri (Hub'da dugme, baska yerde bilgi).</summary>
    private void AddComposerControls(RectTransform row, ComboPattern pattern, IReadOnlyList<ComboPattern> all, string weaponKey)
    {
        bool hub = IsInHub();
        ComposerSaveState s = ComposerSave;
        float y = -92f;
        if (ComposerAlternatesOn)
        {
            List<ComboNote[]> options = ComposerRules.GenerateAlternates(pattern.notes, EdgeComposerPerk.NotesOf(all));
            ComboNote[] chosen = EdgeComposerPerk.StoredAlternate(pattern, all);
            string label = options.Count == 0 ? "Çift Yorum: geçerli alternatif yok"
                : "Çift Yorum: " + (chosen != null ? GlyphsOf(chosen) : "yalnız asıl dizi");
            if (hub && options.Count > 0)
                AddButton(row, label + "  ▸", 22f, y, 440f, 30f, () => CycleAlternate(pattern, options));
            else
            {
                TMP_Text t = NewText(row, 17f, TempoUITheme.FontRole.Body, TempoUITheme.TextMuted);
                t.text = label;
                Place(t.rectTransform, 22f, y - 4f, 440f, 26f);
            }
        }
        if (ComposerSuiteOn)
        {
            List<string> suite = s != null ? s.GetSuite(weaponKey) : new List<string>();
            int at = suite.IndexOf(pattern.id);
            string label = at >= 0 ? "Bestede " + (at + 1) + ". (çıkar)" : (suite.Count < 3 ? "Besteye ekle" : "Beste dolu");
            if (hub)
                AddButton(row, label, 490f, y, 260f, 30f, () => ToggleSuite(pattern, weaponKey));
            else if (at >= 0)
            {
                TMP_Text t = NewText(row, 17f, TempoUITheme.FontRole.Body, TempoUITheme.TextMuted);
                t.text = "Bestede " + (at + 1) + ".";
                Place(t.rectTransform, 490f, y - 4f, 260f, 26f);
            }
        }
    }

    private void Refresh()
    {
        shownSignature = BuildSignature();
        for (int i = content.childCount - 1; i >= 0; i--)
            Destroy(content.GetChild(i).gameObject);

        PlayerCombat combat = FindAnyObjectByType<PlayerCombat>();
        ComboPatternTracker tracker = combat != null ? ComboPatternTracker.EnsureFor(combat.gameObject) : null;
        if (combat == null || tracker == null || combat.currentWeapon == null)
        {
            weaponText.text = "Silah yok";
            layerText.text = string.Empty;
            AddNote("Kuşanılmış bir silah bulunamadı.");
            return;
        }

        WeaponRarity rarity = combat.CurrentWeaponRarity;
        weaponText.text = combat.currentWeapon.DisplayName;
        layerText.text = WeaponRarityRules.GetDisplayName(rarity) + "  ·  " + WeaponRarityRules.GetLayerName(rarity) + " katmanı";

        IReadOnlyList<ComboPattern> all = tracker.GetAllPatterns();
        var open = new List<ComboPattern>();
        var locked = new List<ComboPattern>();
        for (int i = 0; i < all.Count; i++)
        {
            ComboPattern p = all[i];
            if (p == null || p.notes == null || p.notes.Length == 0) continue;
            if (tracker.IsPatternUnlocked(p)) open.Add(p); else locked.Add(p);
        }

        if (open.Count + locked.Count == 0)
        {
            AddNote("Bu silahın kalıbı yok.");
            return;
        }
        string weaponKey = EdgeComposerPerk.WeaponKey(combat.currentWeapon);
        if (ComposerSuiteOn) AddComposerHeader(weaponKey, all);
        for (int i = 0; i < open.Count; i++)
        {
            RectTransform row = AddRow(open[i], true, rarity);
            if (ComposerAlternatesOn || ComposerSuiteOn)
            {
                row.GetComponent<LayoutElement>().preferredHeight = 132f;
                row.GetComponent<LayoutElement>().minHeight = 132f;
                AddComposerControls(row, open[i], all, weaponKey);
            }
        }
        for (int i = 0; i < locked.Count; i++) AddRow(locked[i], false, rarity);

        if (scroll != null) scroll.verticalNormalizedPosition = 1f;
    }

    private void AddNote(string text)
    {
        RectTransform rt = NewRect("Note", content);
        rt.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;
        TMP_Text t = NewText(rt, 22f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
        t.text = text;
        Stretch(t.rectTransform);
    }

    private RectTransform AddRow(ComboPattern pattern, bool unlocked, WeaponRarity current)
    {
        RectTransform row = NewRect("Row_" + pattern.id, content);
        var le = row.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 96f;
        le.minHeight = 96f;
        var bg = row.gameObject.AddComponent<Image>();
        bg.sprite = TempoUITheme.RoundedBox;
        bg.type = Image.Type.Sliced;
        bg.color = unlocked ? TempoUITheme.PanelHigh : TempoUITheme.WithAlpha(TempoUITheme.PanelRaised, 0.7f);
        bg.raycastTarget = false;

        float dim = unlocked ? 1f : 0.45f;

        TMP_Text name = NewText(row, 24f, TempoUITheme.FontRole.Heading, TempoUITheme.WithAlpha(TempoUITheme.TextBright, dim));
        name.text = string.IsNullOrEmpty(pattern.displayName) ? pattern.id : pattern.displayName;
        Place(name.rectTransform, 22f, -10f, 440f, 32f);

        TMP_Text glyphs = NewText(row, 34f, TempoUITheme.FontRole.Heading, TempoUITheme.TextBright);
        glyphs.richText = true;
        glyphs.characterSpacing = 6f;
        glyphs.text = BuildGlyphs(pattern, dim);
        Place(glyphs.rectTransform, 22f, -44f, 440f, 44f);

        TMP_Text desc = NewText(row, 20f, TempoUITheme.FontRole.Body, TempoUITheme.WithAlpha(TempoUITheme.TextMuted, dim));
        desc.textWrappingMode = TextWrappingModes.Normal;
        desc.text = OlcuDefaults.DescribeAccent(pattern.accent);
        Place(desc.rectTransform, 490f, -14f, 560f, 48f);

        if (!unlocked)
        {
            TMP_Text lockText = NewText(row, 18f, TempoUITheme.FontRole.Heading, TempoUITheme.WithAlpha(TempoUITheme.Crimson, 0.95f));
            lockText.text = BuildLockText(pattern, current);
            Place(lockText.rectTransform, 490f, -62f, 560f, 26f);
        }
        return row;
    }

    private static string BuildLockText(ComboPattern pattern, WeaponRarity current)
    {
        string text = string.Empty;
        if (current < pattern.requiredRarity)
            text = "Kilit: " + WeaponRarityRules.GetDisplayName(pattern.requiredRarity);
        if (pattern.requiredWeaponLevel > 0)
            text += (text.Length > 0 ? "  ·  " : "Kilit: ") + "Sv. " + pattern.requiredWeaponLevel;
        return text.Length > 0 ? text : "Kilit";
    }

    private static string BuildGlyphs(ComboPattern pattern, float alpha)
    {
        var sb = new System.Text.StringBuilder(64);
        for (int i = 0; i < pattern.notes.Length; i++)
        {
            if (i > 0) sb.Append(' ');
            Color c = TempoUITheme.WithAlpha(NoteColor(pattern.notes[i]), alpha);
            sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGBA(c)).Append('>')
              .Append(OlcuDefaults.NoteGlyph(pattern.notes[i])).Append("</color>");
        }
        return sb.ToString();
    }

    private static Color NoteColor(ComboNote note)
    {
        switch (note)
        {
            case ComboNote.Vurus: return TempoUITheme.TextBright;
            case ComboNote.Atilma: return TempoUITheme.Cyan;
            case ComboNote.Savusturma: return TempoUITheme.VioletSoft;
            case ComboNote.Carpisma: return TempoUITheme.Violet;
            default: return TempoUITheme.TextDim;
        }
    }

    // ================================================================ kurulum
    private void Build()
    {
        var canvasGo = new GameObject("Canvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 190;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        root = new GameObject("Root", typeof(RectTransform));
        root.transform.SetParent(canvasGo.transform, false);
        Stretch((RectTransform)root.transform);
        root.AddComponent<Image>().color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.7f);

        RectTransform card = NewRect("Card", root.transform);
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.pivot = new Vector2(0.5f, 0.5f);
        card.sizeDelta = new Vector2(1180f, 800f);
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
        eyebrow.text = "KALIP DEFTERİ";
        eyebrow.characterSpacing = 8f;
        Place(eyebrow.rectTransform, 40f, -26f, 600f, 22f);

        weaponText = NewText(card, 46f, TempoUITheme.FontRole.Display, TempoUITheme.TextBright);
        Place(weaponText.rectTransform, 40f, -52f, 1100f, 58f);

        layerText = NewText(card, 20f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
        Place(layerText.rectTransform, 40f, -112f, 1100f, 28f);

        var rule = NewRect("Rule", card);
        rule.anchorMin = new Vector2(0f, 1f);
        rule.anchorMax = new Vector2(1f, 1f);
        rule.pivot = new Vector2(0.5f, 1f);
        rule.offsetMin = new Vector2(40f, -148f);
        rule.offsetMax = new Vector2(-40f, -145f);
        var ruleImg = rule.gameObject.AddComponent<Image>();
        ruleImg.color = TempoUITheme.Violet;
        ruleImg.raycastTarget = false;

        // Kaydirilabilir liste
        RectTransform viewport = NewRect("Viewport", card);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(40f, 60f);
        viewport.offsetMax = new Vector2(-40f, -164f);
        var vpImg = viewport.gameObject.AddComponent<Image>();
        vpImg.color = new Color(0f, 0f, 0f, 0f);
        viewport.gameObject.AddComponent<RectMask2D>();

        content = NewRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 10f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll = card.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        hintText = NewText(card, 17f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
        hintText.alignment = TextAlignmentOptions.MidlineLeft;
        hintText.richText = true;
        hintText.text = "V vuruş  ·  A atılma  ·  S savuşturma  ·  Ç çarpışma  ·  – es (kısa bekleyiş)        " +
                        "Kapat: <b>Esc</b> / <b>" + "K" + "</b>";
        RectTransform hr = hintText.rectTransform;
        hr.anchorMin = new Vector2(0f, 0f);
        hr.anchorMax = new Vector2(1f, 0f);
        hr.pivot = new Vector2(0f, 0f);
        hr.offsetMin = new Vector2(40f, 16f);
        hr.offsetMax = new Vector2(-40f, 46f);
    }

    private void OnEnable()
    {
        UpdateHint();
    }

    private void UpdateHint()
    {
        if (hintText == null) return;
        string key = TempoKeybinds.KeyName(TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.PatternBook));
        hintText.text = "V vuruş  ·  A atılma  ·  S savuşturma  ·  Ç çarpışma  ·  – es (kısa bekleyiş)        " +
                        "Kapat: <b>Esc</b> / <b>" + key + "</b>";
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
