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
    private TextMeshProUGUI diffText, equipText, heroForm, heroWeapon, heroStatus;
    private Button equipButton;
    private AtelierShell shell;
    private UIModelPreview heroPreview;
    private Image formRing; // UI-03C P24
    private const float PlatformW = 500f, PlatformY = 96f;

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
        heroScene.gameObject.SetActive(!bag);
        filterScene.gameObject.SetActive(bag);
        rackBox.gameObject.SetActive(weapons);
        equipBox.gameObject.SetActive(weapons);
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
            AtelierKit.Text(statsBox, "KARAKTER İSTATİSTİKLERİ", 13f, TempoUITheme.Gold, true).characterSpacing = 6f;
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
        shell.Scene.anchorMin = new Vector2(0.020f, shell.Scene.anchorMin.y);
        shell.Scene.anchorMax = new Vector2(bag ? 0.205f : 0.360f, shell.Scene.anchorMax.y);
        list.anchorMin = new Vector2(bag ? 0.220f : 0.375f, list.anchorMin.y);
        list.anchorMax = new Vector2(0.660f, list.anchorMax.y);
    }

    /// <summary>Sol sahne: canli Edge (form + kusanilan ya da aday silah). Aday yalniz onizlemede takilir.</summary>
    private void RefreshHero(PlayerCombat combat)
    {
        WeaponSO held = combat != null ? combat.currentWeapon : null;
        WeaponSO shown = tab == InvTab.Silahlar && ghost != null ? ghost : held;
        TempoBladeForm form = HeroFormState.Current;
        Color formColor = form == TempoBladeForm.Human ? TempoUITheme.GoldBright : form == TempoBladeForm.Demon ? TempoUITheme.Crimson : TempoUITheme.VioletSoft;
        heroPreview.SetRim(formColor);
        if (formRing != null) formRing.color = TempoUITheme.WithAlpha(formColor, 0.8f);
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
            AtelierKit.Text(statsBox, "HASAR DÖKÜMÜ", 13f, TempoUITheme.Gold, true).characterSpacing = 6f;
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

    /// <summary>Alti Muhur ozeti: P12 simgesi, seviye ve harcanabilir puan (gercek SkillTreeManager durumu).</summary>
    private void RebuildSeals()
    {
        AtelierKit.Clear(sealsBox);
        AtelierKit.Text(sealsBox, "ALTI MÜHÜR", 13f, TempoUITheme.Gold, true).characterSpacing = 6f;
        SkillTreeManager m = SkillTreeManager.Instance;
        if (m == null) { AtelierKit.Text(sealsBox, "Mühür kaydı yok.", 14f, AtelierKit.Dim); return; }
        foreach (string tree in SkillTreeIds.AllTrees)
        {
            int lvl = m.Rules.GetLevel(m.State, tree);
            int pts = m.Rules.AvailablePoints(m.State, tree);
            AtelierKit.IconPair(sealsBox, UIIconCatalog.Get(UIIconIds.Seal(tree)), TempoWidgets.Initials(SkillTreeIds.TreeDisplayName(tree)),
                SkillTreeIds.TreeDisplayName(tree) + (pts > 0 ? "  <color=" + AtelierKit.Hex(AtelierKit.Gold) + ">◆ " + pts + "</color>" : string.Empty),
                "Sv. " + lvl + " / 25", out TextMeshProUGUI lvlText);
            // UI-03C P24: P12 amblemi nitelik madalyonunun (stat_rim) acik merkezinde; seviye Cinzel ile one cikar.
            lvlText.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title);
            lvlText.fontSize = 17f;
            lvlText.color = lvl > 0 ? TempoUITheme.Ivory : AtelierKit.Dim;
            Medallion((RectTransform)lvlText.transform.parent);
        }
    }

    /// <summary>Satirin ikon hucresini P24 madalyonuyla buyutur (dosya yoksa dokunmaz).</summary>
    private static void Medallion(RectTransform row)
    {
        if (row == null || row.childCount == 0 || !UIScreenArt.Has("p24_stat_rim")) return;
        var cell = (RectTransform)row.GetChild(0);
        var le = cell.GetComponent<LayoutElement>();
        if (le == null) return;
        le.minWidth = le.preferredWidth = le.minHeight = 46f;
        row.GetComponent<LayoutElement>().minHeight = 50f;
        Image rim = UIScreenArt.Layer(cell, "p24_stat_rim", Vector2.one * 50f, Color.white, "Rim");
        rim.transform.SetAsFirstSibling();
        Transform icon = cell.Find("Icon");
        if (icon != null) ((RectTransform)icon).sizeDelta = Vector2.one * 32f;
    }

    private void RebuildKimlik(PlayerCombat combat)
    {
        AtelierKit.Text(kimlikBox, "SAVAŞ KİMLİĞİ", 13f, TempoUITheme.Gold, true).characterSpacing = 6f;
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
        List<InventoryListRules.Entry> list = BagEntries();
        if (bagPick == null || !list.Exists(x => x.id == bagPick)) bagPick = list.Count > 0 ? list[0].id : null;
        // UI-03C: genisleyen orta sutunda sutun sayisi genislikten gelir (Flexible); yukseklik izgaranin kendi tercihidir.
        const float CellH = 150f, Gap = 10f;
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
        bg.color = sel ? Color.Lerp(TempoUITheme.ObsidianHigh, TempoUITheme.Gold, 0.12f) : TempoUITheme.WithAlpha(TempoUITheme.ObsidianHigh, 0.92f);
        var edge = TempoCanvasFactory.Image(go.transform, "Edge", TempoUITheme.RoundedFrame, sel ? TempoUITheme.GoldBright : TempoUITheme.WithAlpha(rc, 0.45f));
        edge.type = Image.Type.Sliced; edge.raycastTarget = false;
        TempoCanvasFactory.Stretch(edge.rectTransform);
        Sprite icon = UIIconCatalog.Item(ItemDatabaseSO.Find(e.id));
        var rt = (RectTransform)go.transform;
        // UI-03C P24: P5 ikonu heybe yuzeyinde (nadirliksiz deri); nadirlik kenar rengiyle oyun katmaninda kalir.
        Image satchel = UIScreenArt.Layer(rt, "p24_satchel", Vector2.one * 96f, Color.white, "Satchel");
        if (satchel != null)
        {
            satchel.rectTransform.anchorMin = satchel.rectTransform.anchorMax = satchel.rectTransform.pivot = new Vector2(0.5f, 1f);
            satchel.rectTransform.anchoredPosition = new Vector2(0f, 0f);
        }
        if (icon != null)
        {
            var img = TempoCanvasFactory.Image(rt, "Icon", icon, Color.white);
            img.preserveAspect = true; img.raycastTarget = false;
            TempoCanvasFactory.Anchor(img.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(74f, 74f));
        }
        else
        {
            RectTransform ph = TempoWidgets.IconPlaceholder(rt, TempoWidgets.Initials(info.displayName), Vector2.zero, 70f);
            ph.anchorMin = ph.anchorMax = ph.pivot = new Vector2(0.5f, 1f);
            ph.anchoredPosition = new Vector2(0f, -12f);
        }
        var name = TempoCanvasFactory.Text(rt, info.displayName, TempoUITheme.FontRole.Text, 14f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "Name");
        TempoCanvasFactory.Anchor(name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(CellWidth - 12f, 34f));
        name.textWrappingMode = TextWrappingModes.Normal;
        var count = TempoCanvasFactory.Text(rt, "×" + e.count, TempoUITheme.FontRole.Title, 18f, AtelierKit.Gold, TextAlignmentOptions.Center, "Count");
        TempoCanvasFactory.Anchor(count.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(CellWidth - 12f, 24f));
        string id = e.id;
        var b = go.GetComponent<Button>();
        b.targetGraphic = bg;
        b.onClick.AddListener(() => { bagPick = id; Refresh(); });
    }

    private const float CellWidth = 132f;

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
        holder.GetComponent<LayoutElement>().minHeight = 180f;
        Sprite icon = UIIconCatalog.Item(ItemDatabaseSO.Find(bagPick));
        // UI-03C P24: secili esya kaidede (display) durur.
        Image display = UIScreenArt.LayerByWidth(holder, "p24_display", 150f, Color.white, "Display");
        if (display != null) display.rectTransform.anchoredPosition = new Vector2(0f, -8f);
        if (icon != null)
        {
            var img = TempoCanvasFactory.Image(holder, "Icon", icon, Color.white);
            img.preserveAspect = true;
            TempoCanvasFactory.Anchor(img.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170f, 170f));
        }
        else
        {
            RectTransform ph = TempoWidgets.IconPlaceholder(holder, TempoWidgets.Initials(info.displayName), Vector2.zero, 150f);
            ph.anchorMin = ph.anchorMax = ph.pivot = new Vector2(0.5f, 0.5f);
            ph.anchoredPosition = Vector2.zero;
        }
        var title = AtelierKit.Text(detailBox, info.displayName, 26f, rc, true);
        title.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title);
        AtelierKit.Text(detailBox, "◆ " + CategoryName(info.category) + "   ·   " + info.rarity, 14f, AtelierKit.Dim);
        AtelierKit.Pair(detailBox, "Adet", "×" + count, out _, out _);
        if (info.sellable && info.sellPrice > 0) AtelierKit.Pair(detailBox, "Tüccar verir", info.sellPrice + " altın", out _, out _);
        AtelierKit.Text(detailBox, string.IsNullOrEmpty(info.description) ? "Açıklama yok." : info.description, 15f, AtelierKit.Fore);
        AtelierKit.Text(detailBox, CategoryUse(info.category), 14f, AtelierKit.Dim);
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
        AtelierKit.Text(rackBox, "SAHİP OLDUĞUN SİLAHLAR", 13f, TempoUITheme.Gold, true).characterSpacing = 6f;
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
                w == ghost, isHub && !inHand, () => ShowGhost(cached), w.icon, TempoWidgets.Initials(w.DisplayName));
            if (inHand) AtelierKit.Badge(chip, "Kuşanılmış", AtelierKit.Cyan);
            else if (w == ghost) AtelierKit.Badge(chip, "Aday", AtelierKit.Gold);
        }
        diffText.text = ghost != null ? "Aday yalnız önizlemede elde: kuşanmadan hiçbir şey değişmez." : "Listeden bir silaha dokun: Edge onu elinde gösterir.";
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
        heroScene.offsetMin = new Vector2(16f, 16f); heroScene.offsetMax = new Vector2(-16f, -16f);
        AtelierKit.Atmosphere(shell, "inventory");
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
        hp.offsetMin = new Vector2(0f, footY); hp.offsetMax = new Vector2(0f, -56f);
        if (platform != null) heroPreview.FeetToBottom = true;
        Image valueBar = UIScreenArt.LayerByWidth(heroScene, "p24_value", 380f, Color.white, "ValueBar");
        if (valueBar != null)
        {
            valueBar.rectTransform.anchorMin = valueBar.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            valueBar.rectTransform.anchoredPosition = new Vector2(0f, 60f);
        }
        var name = TempoCanvasFactory.Text(heroScene, "EDGE", TempoUITheme.FontRole.Title, 30f, TempoUITheme.Ivory, TextAlignmentOptions.TopLeft, "HeroName");
        TempoCanvasFactory.Anchor(name.rectTransform, new Vector2(0f, 1f), new Vector2(8f, -4f), new Vector2(300f, 40f));
        name.rectTransform.pivot = new Vector2(0f, 1f); name.rectTransform.anchoredPosition = new Vector2(8f, -4f);
        heroForm = TempoCanvasFactory.Text(heroScene, string.Empty, TempoUITheme.FontRole.Text, 16f, AtelierKit.Dim, TextAlignmentOptions.TopLeft, "HeroForm");
        TempoCanvasFactory.Anchor(heroForm.rectTransform, new Vector2(0f, 1f), new Vector2(8f, -44f), new Vector2(300f, 24f));
        heroForm.rectTransform.pivot = new Vector2(0f, 1f); heroForm.rectTransform.anchoredPosition = new Vector2(8f, -44f);
        heroWeapon = TempoCanvasFactory.Text(heroScene, string.Empty, TempoUITheme.FontRole.Text, 16f, TempoUITheme.Ivory, TextAlignmentOptions.Bottom, "HeroWeapon");
        TempoCanvasFactory.Anchor(heroWeapon.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, valueBar != null ? 24f : 30f), new Vector2(560f, 26f));
        var hint = TempoCanvasFactory.Text(heroScene, "sürükle · döndür", TempoUITheme.FontRole.Text, 13f, AtelierKit.Dim, TextAlignmentOptions.Bottom, "Hint");
        TempoCanvasFactory.Anchor(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(300f, 20f));
        heroStatus = TempoCanvasFactory.Text(heroScene, string.Empty, TempoUITheme.FontRole.Text, 13f, AtelierKit.Dim, TextAlignmentOptions.Center, "Status");
        TempoCanvasFactory.Anchor(heroStatus.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 60f));

        // Sol sahne B: heybe suzgeci (kese, arama, siralama, kategoriler)
        filterScene = TempoCanvasFactory.Rect("FilterScene", shell.Scene);
        TempoCanvasFactory.Stretch(filterScene);
        filterScene.offsetMin = new Vector2(18f, 18f); filterScene.offsetMax = new Vector2(-18f, -18f);
        var v = filterScene.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 8f; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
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
        fv.spacing = 4f; fv.childControlWidth = fv.childControlHeight = true; fv.childForceExpandWidth = true; fv.childForceExpandHeight = false;

        // Orta: raf / izgara / tablo
        rackBox = AtelierKit.Box(shell.List, null, out _);
        gridBox = AtelierKit.Box(shell.List, "HEYBE", out _);
        statsBox = AtelierKit.Box(shell.List, null, out _);

        // Sag: karsilastirma + kusan / esya ayrintisi / muhurler + kimlik
        equipBox = AtelierKit.Box(shell.Aside, null, out _);
        diffText = AtelierKit.Text(equipBox, string.Empty, 14f, AtelierKit.Dim);
        equipButton = AtelierKit.Act(equipBox, "Aday seç", EquipGhost, out equipText);
        identityBox = WeaponIdentityBox.Create(shell.Aside);
        detailBox = AtelierKit.Box(shell.Aside, null, out _);
        sealsBox = AtelierKit.Box(shell.Aside, null, out _);
        kimlikBox = AtelierKit.Box(shell.Aside, null, out _);

        ModalUIRuntimeUtility.HideSceneLeftovers(shell.Overlay);
        layoutBuilt = true;
    }
}
