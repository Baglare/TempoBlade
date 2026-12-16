using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Istatistik: beden haritasi (yol haritasi asama 4, kullanici secimi 2026-12-02). Sayilar kahramanin uzerine iğnelenir:
/// can gogste, Tempo kalbin ustunde, altin belde; menzil kilicin boyu, saldiri araligi savurus yayindaki centiklerdir.
/// Hub'da silah rafi vardir: rafta bir silaha dokununca hayaleti elde belirir ve farklar yazar; kusaninca degisen deger parlar.
/// Hub ve oyun icinde acilir (oyunda modal, raf yok).
/// </summary>
public class StatsPanel : MonoBehaviour
{
    [Header("Panel")]
    public GameObject statsPanel;

    [Header("Silah rafi (yalniz Hub)")]
    public WeaponDatabase weaponDatabase;

    private const string ModalId = "stats";
    private static readonly Vector2 StageSize = new Vector2(640f, 420f);

    private bool isOpen;
    private bool layoutBuilt;
    private bool openedAsModal;
    private bool isHub;
    private Canvas cachedCanvas;
    private WeaponSO ghost;
    private readonly HashSet<string> glow = new HashSet<string>();
    private Coroutine glowRoutine;

    private RectTransform rackBox, gridBox, statsBox, equipBox, detailBox, sealsBox, kimlikBox, filterList, heroScene, filterScene;
    private TextMeshProUGUI diffText, equipText, heroForm, heroWeapon, heroStatus, ghostTitle, ghostSub;
    private RectTransform equipCta;
    private Button equipButton;
    private AtelierShell shell;
    private UIModelPreview heroPreview;
    private Image formRing, heroBeam; // UI-03C P24
    private const float PlatformW = 660f, PlatformY = 92f; // UI-03C-R: sahne sutunu genisledi, kaide de buyur

    // UI-03B Envanter (konsept 10/11/12): Silahlar [Edge | raf | karsilastirma], Heybe [suzgec | izgara | ayrinti],
    // Istatistikler [Edge | tablo | muhurler + kimlik].
    private enum InvTab { Silahlar, Heybe, Istatistikler }
    private InvTab tab = InvTab.Silahlar;
    private TempoWidgets.Tabs tabs;
    private string bagQuery = string.Empty;
    private InventoryListRules.Sort bagSort = InventoryListRules.Sort.Category;
    private int bagCategory = -1;
    private string bagPick;
    private TMP_InputField bagSearch;
    private TextMeshProUGUI bagSortText;
    private WeaponIdentityBox identityBox;
    private readonly Dictionary<string, TextMeshProUGUI> pinValues = new Dictionary<string, TextMeshProUGUI>();

    public bool IsOpen => isOpen;
    public WeaponSO Ghost => ghost;
    /// <summary>Silah Kimligi kutusu (elindeki silah ve raftan secilen hayalet).</summary>
    public WeaponIdentityBox IdentityBox => identityBox;
    /// <summary>Cizilen kilic boyu (birim) ve centik sayisi: test icin.</summary>
    public float BladeLength { get; private set; }
    public int SwingTicks { get; private set; }

    private void Awake()
    {
        cachedCanvas = GetComponent<Canvas>();
        if (cachedCanvas == null) cachedCanvas = GetComponentInParent<Canvas>();
    }

    private void Start()
    {
        EnsureRuntimeLayout();
        if (statsPanel != null) statsPanel.SetActive(false);
    }

    private void Update()
    {
        if (Keyboard.current == null) return;
        if (TempoKeybinds.WasPressed(TempoKeybinds.ExtraKey.Stats))
        {
            if (isOpen) ClosePanel();
            else OpenPanel();
        }
    }

    private void OpenPanel()
    {
        if (statsPanel == null || GamePause.IsPaused) return;
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.GameOver) return;

        EnsureRuntimeLayout();
        isHub = IsInHub();
        openedAsModal = !isHub;
        if (openedAsModal)
        {
            if (!ModalUIManager.Instance.TryOpenModal(ModalId, statsPanel))
                return;
            AtelierKit.SetPlayerMovement(false);
        }

        statsPanel.SetActive(true);
        isOpen = true;
        EscapeRouter.Push(this, ClosePanel);
        ghost = null;
        glow.Clear();
        Refresh();
    }

    public void ClosePanel()
    {
        if (statsPanel == null) return;
        statsPanel.SetActive(false);
        ReleaseLocks();
        AtelierKit.SetPlayerMovement(true);
    }

    private void OnDisable() => ReleaseLocks();

    private void ReleaseLocks()
    {
        isOpen = false;
        EscapeRouter.Pop(this);
        if (openedAsModal)
            ModalUIManager.Release(ModalId);
        openedAsModal = false;
    }

    private static bool IsInHub()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        return sceneName.Contains("Hub") || sceneName.Contains("hub");
    }

    // ═══════════ raf (test ve dugmeler ayni yolu kullanir) ═══════════

    /// <summary>Raftaki silahin hayaletini ele koyar; ayni silah ikinci kez secilirse kaldirir.</summary>
    public void ShowGhost(WeaponSO weapon)
    {
        ghost = ghost == weapon ? null : weapon;
        glow.Clear();
        Refresh();
    }

    /// <summary>Hayaleti kusanir; degisen degerler bir sure parlar.</summary>
    public void EquipGhost()
    {
        PlayerCombat combat = FindAnyObjectByType<PlayerCombat>();
        if (combat == null || ghost == null) return;
        int lvlA = combat.CurrentWeaponLevel;
        WeaponSO before = combat.currentWeapon;
        float dA = before != null ? before.GetUpgradedDamage(lvlA) : 0f, rA = before != null ? before.GetUpgradedRange(lvlA) : 0f, aA = before != null ? before.GetUpgradedAttackRate(lvlA) : 0f;
        int lvlB = SaveManager.Instance != null ? SaveManager.Instance.data.GetWeaponLevel(WeaponKeyResolver.KeyOf(ghost)) : 0;
        glow.Clear();
        if (!Mathf.Approximately(dA, ghost.GetUpgradedDamage(lvlB))) glow.Add("dmg");
        if (!Mathf.Approximately(rA, ghost.GetUpgradedRange(lvlB))) glow.Add("range");
        if (!Mathf.Approximately(aA, ghost.GetUpgradedAttackRate(lvlB))) glow.Add("rate");
        combat.EquipWeapon(ghost);
        ghost = null;
        Refresh();
        if (glowRoutine != null) StopCoroutine(glowRoutine);
        if (isActiveAndEnabled) glowRoutine = StartCoroutine(Glow());
    }

    private IEnumerator Glow()
    {
        float t0 = Time.unscaledTime;
        while (Time.unscaledTime - t0 < 1.4f)
        {
            float k = (Time.unscaledTime - t0) / 1.4f;
            Color c = Color.Lerp(AtelierKit.Cyan, AtelierKit.Fore, k * k);
            foreach (string key in glow)
                if (pinValues.TryGetValue(key, out TextMeshProUGUI t) && t != null) t.color = c;
            yield return null;
        }
        glow.Clear();
        glowRoutine = null;
    }

    // ═══════════ yenileme (UI-03B: konsept 10/11/12) ═══════════

    public void Refresh()
    {
        if (!layoutBuilt) return;
        pinValues.Clear();
        PlayerCombat combat = FindAnyObjectByType<PlayerCombat>();
        bool weapons = tab == InvTab.Silahlar, bag = tab == InvTab.Heybe, table = tab == InvTab.Istatistikler;

        shell.Gold.text = AtelierKit.Purse(ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold));
        ApplyColumns(bag);
        if (bag && shell.Wash != null) shell.Wash.color = TempoUITheme.WithAlpha(TempoUITheme.Hex(0x6B4A1C), 0.22f);
        heroScene.gameObject.SetActive(!bag);
        filterScene.gameObject.SetActive(bag);
        rackBox.gameObject.SetActive(weapons);
        equipBox.gameObject.SetActive(weapons);
        equipCta.gameObject.SetActive(weapons);
        identityBox.gameObject.SetActive(weapons);
        gridBox.gameObject.SetActive(bag);
        detailBox.gameObject.SetActive(bag);
        statsBox.gameObject.SetActive(table);
        sealsBox.gameObject.SetActive(table);
        kimlikBox.gameObject.SetActive(table);

        if (!bag) RefreshHero(combat);
        if (weapons) { RebuildRack(combat); RefreshIdentity(combat); }
        if (bag) { RebuildFilters(); RebuildInventory(); RebuildBagDetail(); }
        if (table)
        {
            AtelierKit.Clear(statsBox);
            AtelierKit.Clear(kimlikBox);
            Heading(statsBox, "Karakter İstatistikleri");
            if (combat == null) AtelierKit.Text(statsBox, "Oyuncu bulunamadı.", 15f, AtelierKit.Dim);
            else DrawStats(combat);
            RebuildSeals();
            RebuildKimlik(combat);
        }
        else if (combat != null) MeasureBlade(combat);
    }

    /// <summary>
    /// UI-03C: Heybe'de suzgec sutunu daralir, ikon izgarasi genisler (konsept 11); diger sekmeler kabugun varsayilan
    /// sahne | liste | ayrinti oranlarina doner (Edge onizlemesi genis kalir).
    /// </summary>
    private void ApplyColumns(bool bag)
    {
        RectTransform list = shell.Shell != null ? (RectTransform)shell.Shell.Find("List") : null;
        if (list == null) return;
        shell.Scene.anchorMin = new Vector2(AtelierKit.MarginX, shell.Scene.anchorMin.y);
        shell.Scene.anchorMax = new Vector2(bag ? 0.212f : 0.400f, shell.Scene.anchorMax.y);
        list.anchorMin = new Vector2(bag ? 0.212f : 0.400f, list.anchorMin.y);
        list.anchorMax = new Vector2(0.680f, list.anchorMax.y);
    }

    /// <summary>Sol sahne: canli Edge (form + kusanilan ya da aday silah). Aday yalniz onizlemede takilir.</summary>
    private void RefreshHero(PlayerCombat combat)
    {
        WeaponSO held = combat != null ? combat.currentWeapon : null;
        WeaponSO shown = tab == InvTab.Silahlar && ghost != null ? ghost : held;
        TempoBladeForm form = HeroFormState.Current;
        Color formColor = form == TempoBladeForm.Human ? TempoUITheme.GoldBright : form == TempoBladeForm.Demon ? TempoUITheme.Crimson : TempoUITheme.VioletSoft;
        // UI-03E: form rengi siluette yalniz sezilir (mor isik Edge'i yikiyordu); asil isaret kaide halkasi ve isik huzmesi.
        heroPreview.SetRim(Color.Lerp(formColor, TempoUITheme.Hex(0xC9C3D6), 0.45f), 0.34f);
        if (formRing != null) formRing.color = TempoUITheme.WithAlpha(formColor, 0.9f);
        if (heroBeam != null) heroBeam.color = TempoUITheme.WithAlpha(formColor, 0.30f);
        if (shell.Wash != null) shell.Wash.color = TempoUITheme.WithAlpha(Color.Lerp(formColor, TempoUITheme.Hex(0x3A2A80), 0.5f), 0.26f);
        heroPreview.Show(UIPreviewSources.Hero(shown));
        heroForm.text = "Form: " + (form == TempoBladeForm.Human ? "İnsan" : form == TempoBladeForm.Demon ? "İblis" : "Karma");
        heroWeapon.text = ghost != null && tab == InvTab.Silahlar
            ? "<color=" + AtelierKit.Hex(AtelierKit.Gold) + ">Aday: " + ghost.DisplayName + "</color>  ·  kuşanılmadı"
            : "Kuşanılmış: " + (held != null ? held.GetDisplayName(combat.CurrentWeaponLevel) : "—");
        heroStatus.text = heroPreview.Status;
    }

    /// <summary>Aday (secim: altin) ve kusanilmis (camgobegi) ayni radar ve sayi tablosunda (UI-03C konsept renkleri).</summary>
    private void RefreshIdentity(PlayerCombat combat)
    {
        WeaponSO held = combat != null ? combat.currentWeapon : null;
        if (held == null)
        {
            identityBox.Hide();
            return;
        }
        identityBox.ShowCompare(held, "kuşanılmış: " + held.DisplayName, AtelierKit.Cyan,
            ghost, ghost != null ? "aday: " + ghost.DisplayName : null, AtelierKit.Gold, true, describeOther: true);
    }

    /// <summary>Kilic boyu ve savurus centigi (eski beden haritasinin olcusu; test icin korunur).</summary>
    private void MeasureBlade(PlayerCombat combat)
    {
        float range = combat.GetEffectiveRange(), rate = combat.GetEffectiveAttackRate();
        float longest = range;
        foreach (WeaponSO w in RackWeapons()) longest = Mathf.Max(longest, w.GetUpgradedRange(SaveManager.Instance != null ? SaveManager.Instance.data.GetWeaponLevel(WeaponKeyResolver.KeyOf(w)) : 0));
        float scale = Mathf.Min(150f, 215f / Mathf.Max(0.1f, longest));
        BladeLength = range * scale;
        SwingTicks = Mathf.Clamp(Mathf.RoundToInt(2f / Mathf.Max(0.05f, rate)), 1, 10);
    }

    private void DrawStats(PlayerCombat combat)
    {
        MeasureBlade(combat);
        WeaponSO weapon = combat.currentWeapon;
        int level = combat.CurrentWeaponLevel;
        float damage = combat.GetEffectiveDamage(), rate = combat.GetEffectiveAttackRate(), range = combat.GetEffectiveRange();
        TempoManager tm = TempoManager.Instance;
        int gold = ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold);
        int runGold = RunResourceBankService.GetAmount(ProgressionResourceType.Gold);

        Pin("hp", "Can", combat.currentHealth.ToString("F0") + " / " + combat.maxHealth.ToString("F0"), AtelierKit.Crimson, null);
        Pin("tempo", "Tempo", tm != null ? tm.tempo.ToString("F0") + " / " + tm.maxTempo.ToString("F0") : "—", AtelierKit.VioletSoft, null);
        Pin("dmg", "Hasar", damage.ToString("F0"), AtelierKit.Fore, null);
        Pin("range", "Menzil", range.ToString("F2"), AtelierKit.Fore, null);
        Pin("rate", "Saldırı aralığı", rate.ToString("F2") + " sn", AtelierKit.Cyan, null);
        Pin("mult", "Hasar çarpanı", "×" + combat.damageMultiplier.ToString("F2"), AtelierKit.Cyan, null);
        Pin("gold", "Altın", gold.ToString(), AtelierKit.Gold, runGold > 0 ? Extra("bu koşuda +" + runGold, AtelierKit.Dim) : null);

        // Hasar dokumu: silahin seviyeli taban degeri ve geri kalani (perk, form, tempo carpanlari).
        if (weapon != null)
        {
            float baseDmg = weapon.GetUpgradedDamage(level);
            Heading(statsBox, "Hasar Dökümü", 19f);
            Pin("dmgBase", "Silah (" + weapon.GetDisplayName(level) + ")", baseDmg.ToString("F0"), AtelierKit.Fore, null);
            Pin("dmgRest", "Perk, form ve tempo", (damage - baseDmg >= 0f ? "+" : "") + (damage - baseDmg).ToString("F0"), AtelierKit.Dim, null);
        }
    }

    private static KeyValuePair<string, Color>? Extra(string text, Color color) => new KeyValuePair<string, Color>(text, color);

    /// <summary>Tablo satiri (etiket · deger · ek); deger metni parlama icin anahtarla tutulur.</summary>
    private void Pin(string key, string label, string value, Color color, KeyValuePair<string, Color>? extra)
    {
        string v = value + (extra.HasValue ? "  <size=80%><color=" + AtelierKit.Hex(extra.Value.Value) + ">" + extra.Value.Key + "</color></size>" : string.Empty);
        AtelierKit.Pair(statsBox, label, v, out TextMeshProUGUI l, out TextMeshProUGUI r);
        l.color = AtelierKit.Dim;
        r.color = glow.Contains(key) ? AtelierKit.Cyan : color;
        pinValues[key] = r;
    }

    /// <summary>
    /// Alti Muhur gelisimi (UI-03C-R, konsept 12): 2×3 kart. Her kartta P24 madalyonu icinde P12 amblemi, Cinzel ad, seviye,
    /// seviye cubugu ve harcanabilir puan ya da uzmanlasma; aktif olmayan form muhuru kilitli. Veri gercek SkillTreeManager.
    /// </summary>
    private void RebuildSeals()
    {
        AtelierKit.Clear(sealsBox);
        SkillTreeManager m = SkillTreeManager.Instance;
        // UI-03C-R2: agac puanlari ortak havuz degildir; toplam gostermek yanilticiydi. Puan yalniz kendi muhurunun kartinda.
        Heading(sealsBox, "Altı Mühür");
        if (m == null) { AtelierKit.Text(sealsBox, "Mühür kaydı yok.", 14f, AtelierKit.Dim); return; }

        // Uc satir × iki kart; kart genisligi sutundan gelir (yerlesim gruplari), icerik kartin kenarlarina yaslanir.
        string[] trees = SkillTreeIds.AllTrees;
        for (int r = 0; r < trees.Length; r += 2)
        {
            RectTransform row = ModalUIRuntimeUtility.CreateRow(sealsBox, "SealRow", SealCardH);
            var h = row.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 12f; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = true;
            for (int c = r; c < Mathf.Min(r + 2, trees.Length); c++) SealCard(row, m, trees[c]);
        }
    }

    private const float SealCardH = 134f;

    private static void SealCard(RectTransform row, SkillTreeManager m, string tree)
    {
        int lvl = m.Rules.GetLevel(m.State, tree);
        int pts = m.Rules.AvailablePoints(m.State, tree);
        bool locked = SkillTreeIds.IsFormTree(tree) && m.ActiveForm != SkillTreeIds.FormOfTree(tree);
        SkillPerkBook book = m.State.Book(tree);
        string spec = book != null ? book.activeSpecId : string.Empty;
        Color tc = PerkGlyphFactory.TreeColor(tree);

        var card = new GameObject("Seal_" + tree, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement)).GetComponent<RectTransform>();
        card.SetParent(row, false);
        var cle = card.GetComponent<LayoutElement>();
        cle.flexibleWidth = 1f; cle.minHeight = cle.preferredHeight = SealCardH;
        var bg = card.GetComponent<Image>();
        bg.sprite = TempoUITheme.RoundedBox; bg.type = Image.Type.Sliced; bg.raycastTarget = false;
        bg.color = TempoUITheme.WithAlpha(Color.Lerp(TempoUITheme.Obsidian, tc, locked ? 0.02f : 0.07f), 0.94f);
        var edge = TempoCanvasFactory.Image(card, "Edge", TempoUITheme.RoundedFrame,
            pts > 0 && !locked ? TempoUITheme.WithAlpha(TempoUITheme.GoldBright, 0.85f) : TempoUITheme.WithAlpha(locked ? TempoUITheme.TextDim : tc, 0.28f));
        edge.type = Image.Type.Sliced; edge.raycastTarget = false;
        TempoCanvasFactory.Stretch(edge.rectTransform);

        // Madalyon: P24 nitelik halkasi + P12 amblemi (yoksa bas harf)
        const float med = 66f;
        var cell = TempoCanvasFactory.Rect("Medal", card);
        cell.anchorMin = cell.anchorMax = new Vector2(0f, 0.5f); cell.pivot = new Vector2(0f, 0.5f);
        cell.sizeDelta = Vector2.one * med; cell.anchoredPosition = new Vector2(9f, 0f);
        if (UIScreenArt.Has("p24_stat_rim")) UIScreenArt.Layer(cell, "p24_stat_rim", Vector2.one * med, locked ? new Color(0.6f, 0.6f, 0.65f, 1f) : Color.white, "Rim");
        Sprite icon = UIIconCatalog.Get(UIIconIds.Seal(tree));
        if (icon != null)
        {
            var img = TempoCanvasFactory.Image(cell, "Icon", icon, locked ? new Color(0.55f, 0.55f, 0.6f, 0.8f) : Color.white);
            img.preserveAspect = true; img.raycastTarget = false;
            TempoCanvasFactory.Anchor(img.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * (med * 0.62f));
        }

        float x = 9f + med + 11f;
        TextMeshProUGUI name = Line(card, SkillTreeIds.TreeDisplayName(tree), x, 13f, 21f, locked ? AtelierKit.Dim : TempoUITheme.Ivory, TempoUITheme.FontRole.Title);
        name.textWrappingMode = TextWrappingModes.NoWrap;
        name.enableAutoSizing = true; name.fontSizeMin = 14f; name.fontSizeMax = 21f; // OVERDRIVE dar kartta da tam okunur
        Line(card, "Seviye " + lvl + " / 25", x, 43f, 15f, TempoUITheme.Hex(0xC9C3D6), TempoUITheme.FontRole.Body);
        if (pts > 0 && !locked)
        {
            Line(card, "◆ " + pts + " puan", x, 79f, 15f, AtelierKit.Gold, TempoUITheme.FontRole.Body);
        }
        // Seviye cubugu
        var track = TempoCanvasFactory.Image(card, "Track", null, TempoUITheme.WithAlpha(TempoUITheme.Black, 0.55f));
        track.raycastTarget = false;
        var tr = track.rectTransform;
        tr.anchorMin = new Vector2(0f, 1f); tr.anchorMax = new Vector2(1f, 1f); tr.pivot = new Vector2(0f, 1f);
        tr.offsetMin = new Vector2(x, -75f); tr.offsetMax = new Vector2(-14f, -70f);
        var fill = TempoCanvasFactory.Image(track.transform, "Fill", null, locked ? TempoUITheme.TextDim : tc);
        fill.raycastTarget = false;
        var fr = fill.rectTransform;
        fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(Mathf.Clamp01(lvl / 25f), 1f);
        fr.offsetMin = fr.offsetMax = Vector2.zero;
        string foot = locked ? "Form kilitli"
            : string.IsNullOrEmpty(spec) ? "Uzmanlaşma yok"
            : "<color=" + AtelierKit.Hex(TempoUITheme.Ivory) + ">" + SkillTreeIds.SpecDisplayName(spec) + "</color>";
        Line(card, foot, x, pts > 0 && !locked ? 102f : 82f, 14f, AtelierKit.Dim, TempoUITheme.FontRole.Body);
    }

    private static TextMeshProUGUI Line(RectTransform card, string text, float x, float y, float size, Color color, TempoUITheme.FontRole role)
    {
        var t = TempoCanvasFactory.Text(card, text, role, size, color, TextAlignmentOptions.TopLeft, "Line");
        t.richText = true;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.enableAutoSizing = true; t.fontSizeMin = 11f; t.fontSizeMax = size; // UI-07: 5:4'te seviye ve uzmanlik tam okunur
        var r = t.rectTransform;
        r.anchorMin = new Vector2(0f, 1f); r.anchorMax = new Vector2(1f, 1f); r.pivot = new Vector2(0f, 1f);
        r.offsetMin = new Vector2(x, -y - size * 1.4f); r.offsetMax = new Vector2(-14f, -y);
        return t;
    }

    private void RebuildKimlik(PlayerCombat combat)
    {
        Heading(kimlikBox, "Savaş Kimliği");
        TempoBladeForm form = HeroFormState.Current;
        AtelierKit.Pair(kimlikBox, "Mevcut form", form == TempoBladeForm.Human ? "İnsan" : form == TempoBladeForm.Demon ? "İblis" : "Karma", out _, out _);
        WeaponSO w = combat != null ? combat.currentWeapon : null;
        if (w != null)
        {
            AtelierKit.Pair(kimlikBox, "Kuşanılan silah", w.GetDisplayName(combat.CurrentWeaponLevel), out _, out _);
            string oath = WeaponProgressionService.GetActiveOathId(w);
            OathOption o = string.IsNullOrEmpty(oath) ? null : WeaponProgressionService.GetOathOptions(w).Find(x => x != null && x.id == oath);
            AtelierKit.Pair(kimlikBox, "Silah yemini", o != null ? o.displayName : "Yok", out _, out _);
        }
        var kit = combat != null ? combat.GetComponent<WeaponKitController>() : null;
        if (kit != null && kit.AbilityUnlocked) AtelierKit.Pair(kimlikBox, "Silah yeteneği", kit.AbilityName, out _, out _);
        var tracker = combat != null ? combat.GetComponent<ComboPatternTracker>() : null;
        if (tracker != null) AtelierKit.Pair(kimlikBox, "Açık Ölçü kalıbı", tracker.ActivePatterns.Count.ToString(), out _, out _);
        // UI-03C-R (konsept 12): secilmis uzmanlasmalar gercek muhur kaydindan; secilmemisse "Yok".
        SkillTreeManager m = SkillTreeManager.Instance;
        if (m != null)
        {
            var specs = new List<string>();
            foreach (string tree in SkillTreeIds.AllTrees)
            {
                SkillPerkBook book = m.State.Book(tree);
                if (book != null && !string.IsNullOrEmpty(book.activeSpecId))
                    specs.Add(SkillTreeIds.TreeDisplayName(tree) + " — " + SkillTreeIds.SpecDisplayName(book.activeSpecId));
            }
            AtelierKit.Pair(kimlikBox, "Uzmanlaşmalar", specs.Count > 0 ? string.Join(", ", specs) : "Yok", out _, out _);
        }
    }

    /// <summary>UI-03C-R: kutu basligi konseptteki gibi Cinzel (kucuk aralikli altin etiket yerine).</summary>
    private static void Heading(RectTransform box, string text, float size = 22f)
    {
        AtelierKit.Heading(box, text, size);
    }

    // ═══════════ heybe ═══════════

    private List<InventoryListRules.Entry> BagEntries()
    {
        var all = new List<InventoryListRules.Entry>();
        foreach (KeyValuePair<string, int> e in AtelierKit.InventoryCounts())
        {
            ItemInfo info = ItemDatabaseSO.GetInfo(e.Key);
            all.Add(new InventoryListRules.Entry { id = e.Key, name = info.displayName, count = e.Value, rarity = (int)info.rarity, category = (int)info.category });
        }
        return InventoryListRules.Apply(all, bagQuery, bagSort, bagCategory);
    }

    private static string CategoryName(ItemCategory c)
    {
        switch (c)
        {
            case ItemCategory.TurMalzemesi: return "Tür malzemesi";
            case ItemCategory.OzelMalzeme: return "Özel malzeme";
            case ItemCategory.Benzersiz: return "Benzersiz";
            case ItemCategory.Plak: return "Plaklar";
            case ItemCategory.Tuketilebilir: return "Tüketilebilir";
            case ItemCategory.Gorev: return "Görev";
            default: return "Genel malzeme";
        }
    }

    private static string CategoryUse(ItemCategory c)
    {
        switch (c)
        {
            case ItemCategory.TurMalzemesi: case ItemCategory.OzelMalzeme: return "Demircide dövme ve uyandırmada kullanılır.";
            case ItemCategory.Plak: return "Nabız Odası'nda jeton açar.";
            case ItemCategory.Tuketilebilir: return "Koşuda tüketilir.";
            case ItemCategory.Gorev: return "Görev eşyası.";
            default: return "Demirci ve tüccarda kullanılır.";
        }
    }

    /// <summary>Sol sutun: kategori suzgeci (yalniz heybede bulunan kategoriler) ve sayac.</summary>
    private void RebuildFilters()
    {
        AtelierKit.Clear(filterList);
        // UI-03C: kompakt kategori satirlari (alani doldurmak icin uzamaz).
        static void Compact(Button b) { var le = b.GetComponent<LayoutElement>(); le.minHeight = le.preferredHeight = 40f; le.flexibleHeight = 0f; }
        var counts = new SortedDictionary<int, int>();
        int total = 0;
        foreach (KeyValuePair<string, int> e in AtelierKit.InventoryCounts())
        {
            if (e.Value <= 0) continue;
            int c = (int)ItemDatabaseSO.GetInfo(e.Key).category;
            counts[c] = (counts.TryGetValue(c, out int n) ? n : 0) + 1;
            total++;
        }
        if (bagCategory >= 0 && !counts.ContainsKey(bagCategory)) bagCategory = -1;
        // UI-03C: tek satirlik kompakt suzgec (ad · cesit sayisi); kapasite notu tek satir altta.
        string dim = AtelierKit.Hex(AtelierKit.Dim);
        Compact(AtelierKit.Chip(filterList, "Tümü  <color=" + dim + ">" + total + "</color>", null, AtelierKit.Gold, bagCategory < 0, true, () => { bagCategory = -1; Refresh(); }));
        foreach (var kv in counts)
        {
            int cat = kv.Key;
            Compact(AtelierKit.Chip(filterList, CategoryName((ItemCategory)cat) + "  <color=" + dim + ">" + kv.Value + "</color>", null, AtelierKit.VioletSoft, bagCategory == cat, true, () => { bagCategory = cat; Refresh(); }));
        }
        AtelierKit.Text(filterList, total + " çeşit · sınırsız kapasite", 13f, AtelierKit.Dim);
    }

    /// <summary>Orta sutun: ikon izgarasi (kart: ikon, ad, adet; secili altin kenar).</summary>
    private void RebuildInventory()
    {
        AtelierKit.Clear(gridBox);
        Heading(gridBox, "Eşyalar");
        List<InventoryListRules.Entry> list = BagEntries();
        if (bagPick == null || !list.Exists(x => x.id == bagPick)) bagPick = list.Count > 0 ? list[0].id : null;
        // UI-03C: genisleyen orta sutunda sutun sayisi genislikten gelir (Flexible); yukseklik izgaranin kendi tercihidir.
        const float CellH = 158f, Gap = 10f;
        var grid = new GameObject("Grid", typeof(RectTransform), typeof(GridLayoutGroup));
        grid.transform.SetParent(gridBox, false);
        var g = grid.GetComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(CellWidth, CellH);
        g.spacing = new Vector2(Gap, Gap);
        g.constraint = GridLayoutGroup.Constraint.Flexible;
        g.childAlignment = TextAnchor.UpperLeft;
        if (list.Count == 0)
        {
            AtelierKit.Text(gridBox, string.IsNullOrEmpty(bagQuery) ? "Heybe boş." : "Aramayla eşleşen eşya yok.", 16f, AtelierKit.Dim);
            return;
        }
        foreach (InventoryListRules.Entry e in list) BagCard(grid.transform, e);
    }

    private void BagCard(Transform parent, InventoryListRules.Entry e)
    {
        ItemInfo info = ItemDatabaseSO.GetInfo(e.id);
        Color rc = AtelierKit.ItemColor(info.rarity);
        bool sel = e.id == bagPick;
        var go = new GameObject("Card_" + e.id, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var bg = go.GetComponent<Image>();
        bg.sprite = TempoUITheme.RoundedBox; bg.type = Image.Type.Sliced;
        bg.color = TempoUITheme.Hex(0x0B0910);
        UIGradients.Layer(go.transform, "RarityLight", TempoUITheme.SoftGlow, new Vector2(-0.1f, 0.22f), new Vector2(1.1f, 1.1f), TempoUITheme.WithAlpha(rc, sel ? 0.55f : 0.30f));
        if (sel) UIGradients.Layer(go.transform, "SelectedLight", UIGradients.Vertical, Vector2.zero, new Vector2(1f, 0.75f), TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.55f));
        var edge = TempoCanvasFactory.Image(go.transform, "Edge", TempoUITheme.RoundedFrame, sel ? TempoUITheme.GoldBright : TempoUITheme.WithAlpha(rc, 0.45f));
        edge.type = Image.Type.Sliced; edge.raycastTarget = false;
        TempoCanvasFactory.Stretch(edge.rectTransform);
        if (sel)
        {
            var outer = TempoCanvasFactory.Image(go.transform, "SelectedRim", TempoUITheme.RoundedFrame, TempoUITheme.WithAlpha(TempoUITheme.GoldBright, 0.55f));
            outer.type = Image.Type.Sliced; outer.raycastTarget = false;
            TempoCanvasFactory.Stretch(outer.rectTransform, -4f);
            var gem = TempoCanvasFactory.Image(go.transform, "SelectedGem", UIArtSlots.Get(UIArtSlots.DiamondGold), Color.white);
            gem.preserveAspect = true; gem.raycastTarget = false;
            TempoCanvasFactory.Anchor(gem.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 12f), new Vector2(24f, 24f));
        }
        Sprite icon = UIIconCatalog.Item(ItemDatabaseSO.Find(e.id));
        var rt = (RectTransform)go.transform;
        // UI-03C P24: P5 ikonu heybe yuzeyinde (nadirliksiz deri); nadirlik kenar rengiyle oyun katmaninda kalir.
        Image satchel = UIScreenArt.Layer(rt, "p24_satchel", Vector2.one * 102f, Color.white, "Satchel");
        if (satchel != null)
        {
            satchel.rectTransform.anchorMin = satchel.rectTransform.anchorMax = satchel.rectTransform.pivot = new Vector2(0.5f, 1f);
            satchel.rectTransform.anchoredPosition = new Vector2(0f, 0f);
        }
        if (icon != null)
        {
            var img = TempoCanvasFactory.Image(rt, "Icon", icon, Color.white);
            img.preserveAspect = true; img.raycastTarget = false;
            TempoCanvasFactory.Anchor(img.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(80f, 80f));
        }
        else
        {
            RectTransform ph = TempoWidgets.IconPlaceholder(rt, TempoWidgets.Initials(info.displayName), Vector2.zero, 70f);
            ph.anchorMin = ph.anchorMax = ph.pivot = new Vector2(0.5f, 1f);
            ph.anchoredPosition = new Vector2(0f, -12f);
        }
        var name = TempoCanvasFactory.Text(rt, info.displayName, TempoUITheme.FontRole.Text, 15.5f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "Name");
        TempoCanvasFactory.Anchor(name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(CellWidth - 12f, 34f));
        name.textWrappingMode = TextWrappingModes.Normal;
        var count = TempoCanvasFactory.Text(rt, "×" + e.count, TempoUITheme.FontRole.Title, 20f, TempoUITheme.GoldBright, TextAlignmentOptions.Center, "Count");
        TempoCanvasFactory.Anchor(count.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(CellWidth - 12f, 24f));
        string id = e.id;
        var b = go.GetComponent<Button>();
        b.targetGraphic = bg;
        b.onClick.AddListener(() => { bagPick = id; Refresh(); });
    }

    private const float CellWidth = 156f;

    /// <summary>Sag sutun: secili esyanin ayrintisi.</summary>
    private void RebuildBagDetail()
    {
        AtelierKit.Clear(detailBox);
        if (bagPick == null) { AtelierKit.Text(detailBox, "Bir eşya seç.", 16f, AtelierKit.Dim); return; }
        ItemInfo info = ItemDatabaseSO.GetInfo(bagPick);
        int count = InventoryService.GetCount(bagPick);
        Color rc = AtelierKit.ItemColor(info.rarity);
        var holder = new GameObject("IconHolder", typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
        holder.SetParent(detailBox, false);
        holder.GetComponent<LayoutElement>().minHeight = 370f;
        UIGradients.Layer(holder, "RarityLight", TempoUITheme.SoftGlow, new Vector2(0.02f, -0.12f), new Vector2(0.98f, 1.12f), TempoUITheme.WithAlpha(rc, 0.42f));
        UIGradients.Layer(holder, "Beam", UIGradients.Beam, new Vector2(0.18f, 0f), new Vector2(0.82f, 1.05f), TempoUITheme.WithAlpha(Color.Lerp(rc, TempoUITheme.GoldBright, 0.5f), 0.34f));
        Sprite icon = UIIconCatalog.Item(ItemDatabaseSO.Find(bagPick));
        // UI-03C P24: secili esya kaidede (display) durur.
        Image display = UIScreenArt.LayerByWidth(holder, "p24_display", 230f, Color.white, "Display");
        if (display != null)
        {
            var dr = display.rectTransform;
            dr.anchorMin = dr.anchorMax = dr.pivot = new Vector2(0.5f, 0f);
            dr.anchoredPosition = Vector2.zero;
        }
        if (icon != null)
        {
            var img = TempoCanvasFactory.Image(holder, "Icon", icon, Color.white);
            img.preserveAspect = true;
            TempoCanvasFactory.Anchor(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 98f), new Vector2(164f, 164f));
        }
        else
        {
            RectTransform ph = TempoWidgets.IconPlaceholder(holder, TempoWidgets.Initials(info.displayName), Vector2.zero, 150f);
            ph.anchorMin = ph.anchorMax = ph.pivot = new Vector2(0.5f, 0.5f);
            ph.anchoredPosition = Vector2.zero;
        }
        var title = AtelierKit.Text(detailBox, info.displayName, 32f, Color.Lerp(rc, Color.white, 0.25f), false);
        title.alignment = TextAlignmentOptions.Center;
        title.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title);
        AtelierKit.Text(detailBox, "<color=" + AtelierKit.Hex(rc) + ">◆</color> " + CategoryName(info.category) + "   ·   " + info.rarity, 16f, AtelierKit.Dim).alignment = TextAlignmentOptions.Center;
        AtelierKit.Rule(detailBox);
        AtelierKit.Text(detailBox, string.IsNullOrEmpty(info.description) ? "Açıklama yok." : info.description, 17f, AtelierKit.Fore);
        AtelierKit.Pair(detailBox, "Adet", "×" + count, out _, out _);
        if (info.sellable && info.sellPrice > 0) AtelierKit.Pair(detailBox, "Tüccar verir", info.sellPrice + " altın", out _, out _);
        AtelierKit.Text(detailBox, CategoryUse(info.category), 15f, AtelierKit.Dim);
    }

    private void SetTab(int i)
    {
        tab = (InvTab)i;
        Refresh();
    }

    /// <summary>Sekmeyi secer (kabul ortami ve testler).</summary>
    public void SelectTab(int i)
    {
        if (tabs != null) tabs.Select(Mathf.Clamp(i, 0, 2));
        SetTab(Mathf.Clamp(i, 0, 2));
    }

    // ═══════════ silah rafi ═══════════

    private List<WeaponSO> RackWeapons()
    {
        List<WeaponSO> list = new List<WeaponSO>();
        if (!isHub || weaponDatabase == null || SaveManager.Instance == null) return list;
        foreach (WeaponSO w in weaponDatabase.weapons)
            if (w != null && SaveManager.Instance.IsWeaponUnlocked(w)) list.Add(w);
        return list;
    }

    private void RebuildRack(PlayerCombat combat)
    {
        AtelierKit.Clear(rackBox);
        Heading(rackBox, "Silah Rafı");
        if (!isHub)
            AtelierKit.Text(rackBox, "Silah rafı yalnız Hub'da açılır; koşuda kuşanılan silah değişmez.", 14f, AtelierKit.Dim);
        List<WeaponSO> rack = RackWeapons();
        WeaponSO held = combat != null ? combat.currentWeapon : null;
        if (rack.Count == 0 && held != null) rack.Add(held);
        foreach (WeaponSO w in rack)
        {
            bool inHand = held != null && held.weaponName == w.weaponName;
            int lvl = SaveManager.Instance != null ? SaveManager.Instance.data.GetWeaponLevel(WeaponKeyResolver.KeyOf(w)) : 0;
            WeaponRarity r = WeaponProgressionService.GetWeaponRarity(w);
            WeaponSO cached = w;
            Button chip = AtelierKit.Chip(rackBox, w.GetDisplayName(lvl), "◆ " + WeaponRarityRules.GetDisplayName(r), AtelierKit.WeaponColor(r),
                w == ghost, isHub && !inHand, () => ShowGhost(cached), UIModelPreview.WeaponThumbnail(w), TempoWidgets.Initials(w.DisplayName));
            AtelierKit.Enlarge(chip, 98f, 84f); // UI-03C-R: konsept 10 raf satirlari (buyuk ikon, liste sutunu dolar)
            if (inHand) AtelierKit.Badge(chip, "Kuşanılmış", AtelierKit.Cyan);
            else if (w == ghost) AtelierKit.Badge(chip, "Aday", AtelierKit.Gold);
        }
        diffText.text = ghost != null ? "Aday yalnız önizlemede elde: kuşanmadan hiçbir şey değişmez." : "Listeden bir silaha dokun: Edge onu elinde gösterir.";
        WeaponSO focus = ghost != null ? ghost : held;
        if (focus != null)
        {
            int fl = SaveManager.Instance != null ? SaveManager.Instance.data.GetWeaponLevel(WeaponKeyResolver.KeyOf(focus)) : 0;
            WeaponRarity fr = WeaponProgressionService.GetWeaponRarity(focus);
            ghostTitle.text = focus.GetDisplayName(fl);
            ghostSub.text = "<color=" + AtelierKit.Hex(AtelierKit.WeaponColor(fr)) + ">◆ " + WeaponRarityRules.GetDisplayName(fr) + "</color>   ·   "
                + (ghost != null ? "<color=" + AtelierKit.Hex(AtelierKit.Gold) + ">aday · kuşanılmadı</color>" : "<color=" + AtelierKit.Hex(AtelierKit.Cyan) + ">kuşanılmış</color>");
        }
        else { ghostTitle.text = "Silah yok"; ghostSub.text = string.Empty; }
        equipButton.interactable = ghost != null && isHub;
        equipText.text = ghost != null ? "Kuşan · " + ghost.DisplayName : "Aday seç";
    }

    // ═══════════ kurulum ═══════════

    private void EnsureRuntimeLayout()
    {
        if (layoutBuilt || statsPanel == null) return;
        if (cachedCanvas == null) cachedCanvas = GetComponentInParent<Canvas>();
        ModalUIRuntimeUtility.Stretch(statsPanel.GetComponent<RectTransform>());

        shell = AtelierKit.BuildShell(statsPanel.transform, cachedCanvas, "Envanter", ClosePanel, StageSize, AtelierColumns.SceneListDetail);
        tabs = AtelierKit.Tabs(shell, new[] { "Silahlar", "Heybe", "İstatistikler" });
        tabs.OnChanged += SetTab;
        tabs.Select((int)tab);
        shell.Scene.Find("StagePad").gameObject.SetActive(false); // eski cizim sahnesi: yerini canli Edge aldi

        // Sol sahne A: canli Edge
        heroScene = TempoCanvasFactory.Rect("HeroScene", shell.Scene);
        TempoCanvasFactory.Stretch(heroScene);
        heroScene.offsetMin = Vector2.zero; heroScene.offsetMax = new Vector2(-10f, 0f);
        AtelierKit.Atmosphere(shell, "inventory");
        heroBeam = UIGradients.Layer(heroScene, "Beam", UIGradients.Beam, new Vector2(0.02f, 0.06f), new Vector2(0.98f, 1.06f), Color.clear);
        // UI-03C P24: Edge kaidesi (960×276, gosterimde 562 px) ve forma gore boyanan ayak halkasi; ayak cizgisi kaidenin
        // ust duzleminde (sol ustten 0,25). Sanat yoksa eski parlayan halka.
        Image platform = UIScreenArt.LayerByWidth(heroScene, "p24_edge", PlatformW, Color.white, "Platform");
        float footY = 64f;
        if (platform != null)
        {
            var pr = platform.rectTransform;
            pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0f);
            pr.anchoredPosition = new Vector2(0f, PlatformY);
            float ph = PlatformW * 276f / 960f;
            formRing = UIScreenArt.LayerByWidth(heroScene, "p24_form_ring", PlatformW * 768f / 960f, TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.8f), "FormRing");
            formRing.rectTransform.anchorMin = formRing.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            formRing.rectTransform.anchoredPosition = new Vector2(0f, PlatformY + ph * 36f / 161.6f);
            footY = PlatformY + ph * 0.25f - 6f;
        }
        else
        {
            var plinth = TempoCanvasFactory.Image(heroScene, "Plinth", AtelierKit.Ring, TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.5f));
            TempoCanvasFactory.Anchor(plinth.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 74f), new Vector2(300f, 56f));
        }
        heroPreview = UIModelPreview.Create(heroScene, "HeroPreview");
        var hp = (RectTransform)heroPreview.transform;
        TempoCanvasFactory.Stretch(hp);
        hp.offsetMin = new Vector2(0f, footY); hp.offsetMax = Vector2.zero; // UI-03C-R: Edge daha uzun kadraj
        if (platform != null) heroPreview.FeetToBottom = true;
        Image valueBar = UIScreenArt.LayerByWidth(heroScene, "p24_value", 380f, Color.white, "ValueBar");
        if (valueBar != null)
        {
            valueBar.rectTransform.anchorMin = valueBar.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            valueBar.rectTransform.anchoredPosition = new Vector2(0f, 60f);
        }
        var name = TempoCanvasFactory.Text(heroScene, "Edge", TempoUITheme.FontRole.Title, 46f, TempoUITheme.Ivory, TextAlignmentOptions.TopLeft, "HeroName");
        TempoCanvasFactory.Anchor(name.rectTransform, new Vector2(0f, 1f), new Vector2(8f, -4f), new Vector2(300f, 54f));
        name.rectTransform.pivot = new Vector2(0f, 1f); name.rectTransform.anchoredPosition = new Vector2(8f, -4f);
        heroForm = TempoCanvasFactory.Text(heroScene, string.Empty, TempoUITheme.FontRole.Text, 18f, TempoUITheme.Hex(0xC9C3D6), TextAlignmentOptions.TopLeft, "HeroForm");
        TempoCanvasFactory.Anchor(heroForm.rectTransform, new Vector2(0f, 1f), new Vector2(8f, -44f), new Vector2(300f, 24f));
        heroForm.rectTransform.pivot = new Vector2(0f, 1f); heroForm.rectTransform.anchoredPosition = new Vector2(10f, -60f);
        heroWeapon = TempoCanvasFactory.Text(heroScene, string.Empty, TempoUITheme.FontRole.Text, 18f, TempoUITheme.Ivory, TextAlignmentOptions.Bottom, "HeroWeapon");
        TempoCanvasFactory.Anchor(heroWeapon.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, valueBar != null ? 24f : 30f), new Vector2(560f, 26f));
        var hint = TempoCanvasFactory.Text(heroScene, "sürükle · döndür", TempoUITheme.FontRole.Text, 13f, AtelierKit.Dim, TextAlignmentOptions.Bottom, "Hint");
        TempoCanvasFactory.Anchor(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(300f, 20f));
        heroStatus = TempoCanvasFactory.Text(heroScene, string.Empty, TempoUITheme.FontRole.Text, 13f, AtelierKit.Dim, TextAlignmentOptions.Center, "Status");
        TempoCanvasFactory.Anchor(heroStatus.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 60f));

        // Sol sahne B: heybe suzgeci (kese, arama, siralama, kategoriler)
        filterScene = TempoCanvasFactory.Rect("FilterScene", shell.Scene);
        filterScene.anchorMin = new Vector2(0f, 1f); filterScene.anchorMax = Vector2.one; filterScene.pivot = new Vector2(0.5f, 1f);
        filterScene.offsetMin = new Vector2(0f, 0f); filterScene.offsetMax = new Vector2(-8f, -10f);
        AtelierKit.Plate(filterScene);
        var v = filterScene.gameObject.AddComponent<VerticalLayoutGroup>();
        filterScene.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        v.padding = new RectOffset(22, 22, 24, 24);
        v.spacing = 10f; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        bagSearch = TempoWidgets.SearchField(filterScene, "Eşya ara…", q => { bagQuery = q; Refresh(); });
        AtelierKit.SecondaryAct(filterScene, "Sırala: " + InventoryListRules.SortLabel(bagSort), () =>
        {
            bagSort = InventoryListRules.Next(bagSort);
            bagSortText.text = "Sırala: " + InventoryListRules.SortLabel(bagSort);
            Refresh();
        }, out bagSortText);
        filterList = new GameObject("Filters", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement)).GetComponent<RectTransform>();
        filterList.SetParent(filterScene, false);
        var fv = filterList.GetComponent<VerticalLayoutGroup>();
        fv.spacing = 6f; fv.childControlWidth = fv.childControlHeight = true; fv.childForceExpandWidth = true; fv.childForceExpandHeight = false;

        // Orta: raf / izgara / tablo
        rackBox = AtelierKit.Box(shell.List, null, out _);
        gridBox = AtelierKit.Box(shell.List, null, out _);
        statsBox = AtelierKit.Box(shell.List, null, out _);

        // Sag: karsilastirma + kusan / esya ayrintisi / muhurler + kimlik
        // UI-03C-R (konsept 10): ayrinti basligi (silah adi, nadirlik) > kimlik/karsilastirma > altta Kusan eylemi.
        equipBox = AtelierKit.Box(shell.Aside, null, out _);
        ghostTitle = AtelierKit.Text(equipBox, string.Empty, 32f, TempoUITheme.Ivory, false, false);
        ghostTitle.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title);
        ghostTitle.alignment = TextAlignmentOptions.Center;
        ghostSub = AtelierKit.Text(equipBox, string.Empty, 16f, AtelierKit.Dim);
        ghostSub.alignment = TextAlignmentOptions.Center;
        identityBox = WeaponIdentityBox.Create(shell.Aside);
        equipCta = AtelierKit.Box(shell.Aside, null, out _);
        OranSutun.Create(shell.Aside, identityBox.Chart.GetComponent<LayoutElement>(), 216f); // UI-07: 21:9'da Kusan ekranda kalir
        diffText = AtelierKit.Text(equipCta, string.Empty, 14f, AtelierKit.Dim);
        equipButton = AtelierKit.Act(equipCta, "Aday seç", EquipGhost, out equipText);
        detailBox = AtelierKit.Box(shell.Aside, null, out _);
        sealsBox = AtelierKit.Box(shell.Aside, null, out _);
        kimlikBox = AtelierKit.Box(shell.Aside, null, out _);

        ModalUIRuntimeUtility.HideSceneLeftovers(shell.Overlay);
        layoutBuilt = true;
    }
}
