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
    private static readonly Vector2 Hand = new Vector2(342f, 196f);
    private const float BladeAngle = -0.5f; // radyan; yukari saga

    private bool isOpen;
    private bool layoutBuilt;
    private bool openedAsModal;
    private bool isHub;
    private Canvas cachedCanvas;
    private WeaponSO ghost;
    private readonly HashSet<string> glow = new HashSet<string>();
    private Coroutine glowRoutine;

    private RectTransform drawing, rackBox, invBox;
    private TextMeshProUGUI diffText, equipText;
    private Button equipButton;

    // UI-03 Envanter: uc sekme (Silahlar / Heybe / Istatistikler). Istatistikler eski beden haritasi yerine tablo.
    private enum InvTab { Silahlar, Heybe, Istatistikler }
    private InvTab tab = InvTab.Silahlar;
    private TempoWidgets.Tabs tabs;
    private int tableRow;
    private string bagQuery = string.Empty;
    private InventoryListRules.Sort bagSort = InventoryListRules.Sort.Category;
    private string bagPick;
    private TMP_InputField bagSearch;
    private TextMeshProUGUI bagSortText;
    private RectTransform bagTools;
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

    // ═══════════ cizim ═══════════

    public void Refresh()
    {
        if (!layoutBuilt) return;
        AtelierKit.Clear(drawing);
        pinValues.Clear();
        tableRow = 0;
        PlayerCombat combat = FindAnyObjectByType<PlayerCombat>();
        bool weapons = tab == InvTab.Silahlar, bag = tab == InvTab.Heybe, table = tab == InvTab.Istatistikler;
        rackBox.gameObject.SetActive(weapons);
        identityBox.gameObject.SetActive(weapons || table);
        invBox.gameObject.SetActive(bag);
        bagTools.gameObject.SetActive(bag);
        if (combat == null)
            AtelierKit.Label(drawing, 320f, 200f, "Oyuncu bulunamadı.", 15f, AtelierKit.Dim);
        else if (table)
            DrawTable(combat);
        else if (weapons)
        {
            // Canli onizleme: elindeki kilic ve raftan secilen adayin hayaleti ayni ele takilir.
            DrawFigure();
            DrawStats(combat);
        }
        if (bag) DrawBagDetail();
        RebuildRack(combat);
        RefreshIdentity(combat);
        RebuildInventory();
    }

    /// <summary>
    /// Elindeki silah camgobegi dolgu; raftan secilen hayalet ustunde mor kesik kenar (kilictaki kesik cizgiyle ayni dil).
    /// Hayalet varken cumle ve catlak onundur: oyuncunun tarttigi silah odur.
    /// </summary>
    private void RefreshIdentity(PlayerCombat combat)
    {
        WeaponSO held = combat != null ? combat.currentWeapon : null;
        if (held == null)
        {
            identityBox.Hide();
            return;
        }
        identityBox.ShowCompare(held, "elindeki: " + held.DisplayName, AtelierKit.Cyan,
            ghost, ghost != null ? ghost.DisplayName : null, AtelierKit.VioletSoft, true, describeOther: true);
    }

    private void DrawFigure()
    {
        Color f = AtelierKit.Figure;
        AtelierKit.Ellipse(drawing, 250f, 80f, 30f, 30f, f, "Head");
        AtelierKit.Rect(drawing, 212f, 114f, 76f, 128f, f, "Torso");
        AtelierKit.Line(drawing, 280f, 128f, Hand.x, Hand.y, 16f, f, "SwordArm");
        AtelierKit.Line(drawing, 220f, 128f, 182f, 206f, 14f, f, "Arm");
        AtelierKit.Line(drawing, 232f, 240f, 214f, 388f, 18f, f, "Leg");
        AtelierKit.Line(drawing, 268f, 240f, 286f, 388f, 18f, f, "Leg");
    }

    private void DrawStats(PlayerCombat combat)
    {
        WeaponSO weapon = combat.currentWeapon;
        int level = combat.CurrentWeaponLevel;
        float damage = combat.GetEffectiveDamage(), rate = combat.GetEffectiveAttackRate(), range = combat.GetEffectiveRange();
        int ghostLevel = ghost != null && SaveManager.Instance != null ? SaveManager.Instance.data.GetWeaponLevel(WeaponKeyResolver.KeyOf(ghost)) : 0;

        // Olcek: rafin en uzun silahi da sahneye sigsin (en cok 150 birim / menzil birimi).
        float longest = range;
        foreach (WeaponSO w in RackWeapons()) longest = Mathf.Max(longest, w.GetUpgradedRange(SaveManager.Instance != null ? SaveManager.Instance.data.GetWeaponLevel(WeaponKeyResolver.KeyOf(w)) : 0));
        float scale = Mathf.Min(150f, 215f / Mathf.Max(0.1f, longest));

        float len = range * scale;
        BladeLength = len;
        Vector2 dir = new Vector2(Mathf.Cos(BladeAngle), Mathf.Sin(BladeAngle));
        Vector2 tip = Hand + dir * len;

        // Savurus yayi: centik sayisi saniyedeki vurusun iki kati (yarim saniyede vurus).
        float arc = len + 18f;
        Color dimLine = TempoUITheme.Hex(0x3A3646);
        const float a0 = -1.25f, a1 = 0.35f;
        for (int i = 0; i < 16; i++)
        {
            float u = Mathf.Lerp(a0, a1, i / 16f), v = Mathf.Lerp(a0, a1, (i + 1) / 16f);
            AtelierKit.Line(drawing, Hand.x + Mathf.Cos(u) * arc, Hand.y + Mathf.Sin(u) * arc, Hand.x + Mathf.Cos(v) * arc, Hand.y + Mathf.Sin(v) * arc, 2f, dimLine, "Arc");
        }
        int ticks = Mathf.Clamp(Mathf.RoundToInt(2f / Mathf.Max(0.05f, rate)), 1, 10);
        SwingTicks = ticks;
        for (int i = 0; i <= ticks; i++)
        {
            float a = Mathf.Lerp(a0, a1, (float)i / ticks);
            AtelierKit.Line(drawing, Hand.x + Mathf.Cos(a) * (arc - 6f), Hand.y + Mathf.Sin(a) * (arc - 6f),
                Hand.x + Mathf.Cos(a) * (arc + 6f), Hand.y + Mathf.Sin(a) * (arc + 6f), 2f, AtelierKit.Cyan, "Tick");
        }

        // Kilic (elinde) ve hayalet (rafta secilen)
        AtelierKit.Line(drawing, Hand.x, Hand.y, tip.x, tip.y, 6f, AtelierKit.Steel, "Blade");
        if (ghost != null)
        {
            float gl = ghost.GetUpgradedRange(ghostLevel) * scale;
            Vector2 gt = Hand + dir * gl;
            AtelierKit.Dashed(drawing, Hand.x, Hand.y, gt.x, gt.y, 3f, AtelierKit.VioletSoft);
        }

        // Tempo kalbi
        TempoManager tm = TempoManager.Instance;
        float tempo01 = tm != null ? tm.tempo / Mathf.Max(1f, tm.maxTempo) : 0f;
        AtelierKit.RingShape(drawing, 262f, 172f, 17f, TempoUITheme.Hex(0x2F2A3D));
        AtelierKit.RingShape(drawing, 262f, 172f, 17f, AtelierKit.VioletSoft, tempo01);

        int gold = ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold);
        int runGold = RunResourceBankService.GetAmount(ProgressionResourceType.Gold);

        Pin("hp", 250f, 150f, 110f, 140f, "Can", combat.currentHealth.ToString("F0") + " / " + combat.maxHealth.ToString("F0"), AtelierKit.Crimson, null);
        Pin("tempo", 262f, 172f, 110f, 205f, "Tempo", tm != null ? tm.tempo.ToString("F0") + " / " + tm.maxTempo.ToString("F0") : "—", AtelierKit.VioletSoft, null);
        Pin("gold", 250f, 240f, 110f, 272f, "Altın", gold.ToString(), AtelierKit.Gold,
            runGold > 0 ? Extra("bu koşuda +" + runGold, AtelierKit.Dim) : null);
        Pin("mult", 300f, 160f, 430f, 340f, "Hasar çarpanı", "×" + combat.damageMultiplier.ToString("F2"), AtelierKit.Cyan, null);

        string weaponName = weapon != null ? weapon.GetDisplayName(level) : "silah yok";
        float baseDmg = weapon != null ? weapon.GetUpgradedDamage(level) : 0f;
        float baseRange = weapon != null ? weapon.GetUpgradedRange(level) : 0f;
        float baseRate = weapon != null ? weapon.GetUpgradedAttackRate(level) : 0f;
        Pin("dmg", tip.x, tip.y, 470f, 40f, "Hasar · " + weaponName, damage.ToString("F0"), TempoUITheme.Hex(0xC9C6D4),
            ghost != null ? Diff(baseDmg, ghost.GetUpgradedDamage(ghostLevel), true, "F0", " silah hasarı") : null);
        Vector2 midBlade = Hand + dir * (len * 0.5f);
        Pin("range", midBlade.x, midBlade.y, 500f, 150f, "Menzil (kılıç boyu)", range.ToString("F2"), TempoUITheme.Hex(0xC9C6D4),
            ghost != null ? Diff(baseRange, ghost.GetUpgradedRange(ghostLevel), true, "F2", string.Empty) : null);
        Vector2 arcEnd = Hand + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * arc;
        Pin("rate", arcEnd.x, arcEnd.y, 500f, 250f, "Saldırı aralığı", rate.ToString("F2") + " sn", AtelierKit.Cyan,
            ghost != null ? Diff(baseRate, ghost.GetUpgradedAttackRate(ghostLevel), false, "F2", " sn") : null);
    }

    private static KeyValuePair<string, Color>? Extra(string text, Color color) => new KeyValuePair<string, Color>(text, color);

    /// <summary>Fark: up true ise artis iyidir (hasar, menzil); false ise azalis iyidir (saldiri araligi).</summary>
    private static KeyValuePair<string, Color>? Diff(float a, float b, bool up, string format, string unit)
    {
        float d = b - a;
        if (Mathf.Abs(d) < 0.0005f) return new KeyValuePair<string, Color>("aynı", AtelierKit.Dim);
        bool better = up ? d > 0f : d < 0f;
        return new KeyValuePair<string, Color>((d > 0f ? "+" : "") + d.ToString(format) + unit, better ? AtelierKit.Good : AtelierKit.Crimson);
    }

    private void Pin(string key, float x, float y, float lx, float ly, string label, string value, Color color, KeyValuePair<string, Color>? extra)
    {
        if (tab == InvTab.Istatistikler) { TableRow(key, label, value, color, extra); return; }
        if (tab == InvTab.Silahlar && key != "dmg" && key != "range" && key != "rate") return; // Silahlar: yalniz silah sayilari
        AtelierKit.Ellipse(drawing, x, y, 4f, 4f, color, "PinDot");
        AtelierKit.Line(drawing, x, y, lx, ly, 1f, new Color(color.r, color.g, color.b, 0.55f), "PinLine");
        int align = lx < x ? 1 : -1;
        float tx = lx + (align > 0 ? -6f : 6f);
        AtelierKit.Label(drawing, tx, ly - 9f, label, 12f, AtelierKit.Dim, align, false, TempoUITheme.FontRole.Body, 240f);
        TextMeshProUGUI v = AtelierKit.Label(drawing, tx, ly + 9f, value, 18f, glow.Contains(key) ? AtelierKit.Cyan : AtelierKit.Fore, align, true, TempoUITheme.FontRole.Body, 240f);
        pinValues[key] = v;
        if (extra.HasValue)
            AtelierKit.Label(drawing, tx, ly + 27f, extra.Value.Key, 13f, extra.Value.Value, align, false, TempoUITheme.FontRole.Body, 240f);
    }

    // ═══════════ UI-03 tablo ve heybe ═══════════

    /// <summary>Istatistikler: gercek degerler iki sutunlu tabloda (etiket · deger · fark/ek), sonra savas kimligi ve ilerleme.</summary>
    private void DrawTable(PlayerCombat combat)
    {
        TableHeader("SAVAŞ DEĞERLERİ");
        DrawStats(combat); // Pin'ler tablo kipinde satir yazar
        TableHeader("SAVAŞ KİMLİĞİ");
        TempoBladeForm form = HeroFormState.Current;
        TableRow("form", "Form", form == TempoBladeForm.Human ? "İnsan" : form == TempoBladeForm.Demon ? "İblis" : "Karma", AtelierKit.Fore, null);
        WeaponSO w = combat.currentWeapon;
        if (w != null)
        {
            TableRow("weapon", "Silah", w.GetDisplayName(combat.CurrentWeaponLevel), AtelierKit.Fore, null);
            string oath = WeaponProgressionService.GetActiveOathId(w);
            OathOption o = string.IsNullOrEmpty(oath) ? null : WeaponProgressionService.GetOathOptions(w).Find(x => x != null && x.id == oath);
            TableRow("oath", "Yemin", o != null ? o.displayName : "seçilmedi", o != null ? AtelierKit.Gold : AtelierKit.Dim, null);
        }
        var kit = combat.GetComponent<WeaponKitController>();
        if (kit != null && kit.AbilityUnlocked) TableRow("ability", "Silah yeteneği", kit.AbilityName, AtelierKit.VioletSoft, null);
        var tracker = combat.GetComponent<ComboPatternTracker>();
        if (tracker != null) TableRow("olcu", "Açık Ölçü kalıbı", tracker.ActivePatterns.Count.ToString(), AtelierKit.Cyan, null);
        SkillTreeManager m = SkillTreeManager.Instance;
        if (m != null)
        {
            TableHeader("MÜHÜRLER");
            foreach (string tree in SkillTreeIds.BaseTrees)
                TableRow("tree_" + tree, SkillTreeIds.TreeDisplayName(tree), "Seviye " + m.Rules.GetLevel(m.State, tree) + " / 25", AtelierKit.Fore, null);
        }
    }

    private void TableHeader(string title)
    {
        float y = 14f + tableRow * 30f + (tableRow > 0 ? 8f : 0f);
        AtelierKit.Label(drawing, 24f, y, title, 13f, TempoUITheme.Gold, -1, true, TempoUITheme.FontRole.Title, 400f);
        AtelierKit.Line(drawing, 24f, y + 14f, 616f, y + 14f, 1f, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.35f), "Rule");
        tableRow++;
    }

    private void TableRow(string key, string label, string value, Color color, KeyValuePair<string, Color>? extra)
    {
        float y = 14f + tableRow * 30f;
        if (tableRow % 2 == 0) AtelierKit.Rect(drawing, 16f, y - 12f, 608f, 28f, TempoUITheme.WithAlpha(TempoUITheme.ObsidianHigh, 0.6f), "Stripe");
        AtelierKit.Label(drawing, 24f, y, label, 15f, AtelierKit.Dim, -1, false, TempoUITheme.FontRole.Body, 300f);
        TextMeshProUGUI v = AtelierKit.Label(drawing, 420f, y, value, 16f, glow.Contains(key) ? AtelierKit.Cyan : color == AtelierKit.Fore ? AtelierKit.Fore : color, 1, true, TempoUITheme.FontRole.Body, 280f);
        pinValues[key] = v;
        if (extra.HasValue) AtelierKit.Label(drawing, 432f, y, extra.Value.Key, 13f, extra.Value.Value, -1, false, TempoUITheme.FontRole.Body, 190f);
        tableRow++;
    }

    private List<InventoryListRules.Entry> BagEntries()
    {
        var all = new List<InventoryListRules.Entry>();
        foreach (KeyValuePair<string, int> e in AtelierKit.InventoryCounts())
        {
            ItemInfo info = ItemDatabaseSO.GetInfo(e.Key);
            all.Add(new InventoryListRules.Entry { id = e.Key, name = info.displayName, count = e.Value, rarity = (int)info.rarity, category = (int)info.category });
        }
        return InventoryListRules.Apply(all, bagQuery, bagSort);
    }

    private static string CategoryText(ItemCategory c)
    {
        switch (c)
        {
            case ItemCategory.TurMalzemesi: return "Tür malzemesi · demirci";
            case ItemCategory.OzelMalzeme: return "Özel malzeme · demirci";
            case ItemCategory.Benzersiz: return "Benzersiz";
            case ItemCategory.Plak: return "Plak · Nabız Odası";
            case ItemCategory.Tuketilebilir: return "Tüketilebilir";
            case ItemCategory.Gorev: return "Görev eşyası";
            default: return "Genel malzeme · demirci ve tüccar";
        }
    }

    /// <summary>Heybe ayrinti paneli (sahne alani): buyuk ikon, ad, kategori ve kullanim, nadirlik, adet, aciklama.</summary>
    private void DrawBagDetail()
    {
        List<InventoryListRules.Entry> list = BagEntries();
        if (bagPick == null || !list.Exists(x => x.id == bagPick)) bagPick = list.Count > 0 ? list[0].id : null;
        AtelierKit.Label(drawing, 24f, 18f, "HEYBE · sınırsız kapasite · " + list.Count + " çeşit", 13f, TempoUITheme.Gold, -1, true, TempoUITheme.FontRole.Title, 600f);
        if (bagPick == null) { AtelierKit.Label(drawing, 24f, 60f, string.IsNullOrEmpty(bagQuery) ? "Heybe boş." : "Aramayla eşleşen eşya yok.", 16f, AtelierKit.Dim); return; }
        ItemInfo info = ItemDatabaseSO.GetInfo(bagPick);
        Color rc = AtelierKit.ItemColor(info.rarity);
        Sprite icon = UIIconCatalog.Item(ItemDatabaseSO.Find(bagPick));
        if (icon != null)
        {
            Image img = AtelierKit.Rect(drawing, 24f, 50f, 160f, 160f, Color.white, "Icon");
            img.sprite = icon; img.preserveAspect = true;
        }
        else
        {
            AtelierKit.Rect(drawing, 24f, 50f, 160f, 160f, TempoUITheme.WithAlpha(TempoUITheme.ObsidianHigh, 0.9f), "IconSlot");
            AtelierKit.Label(drawing, 104f, 130f, TempoWidgets.Initials(info.displayName), 52f, rc, 0, true, TempoUITheme.FontRole.Title, 160f);
        }
        int count = 0;
        foreach (var e in list) if (e.id == bagPick) count = e.count;
        AtelierKit.Label(drawing, 206f, 62f, info.displayName, 26f, rc, -1, true, TempoUITheme.FontRole.Title, 420f);
        AtelierKit.Label(drawing, 206f, 100f, CategoryText(info.category), 15f, AtelierKit.Dim, -1, false, TempoUITheme.FontRole.Body, 420f);
        AtelierKit.Label(drawing, 206f, 128f, info.rarity + "  ·  ×" + count, 16f, AtelierKit.Fore, -1, true, TempoUITheme.FontRole.Body, 420f);
        if (info.sellable && info.sellPrice > 0)
            AtelierKit.Label(drawing, 206f, 156f, "Tüccar " + info.sellPrice + " altın verir", 14f, AtelierKit.Gold, -1, false, TempoUITheme.FontRole.Body, 420f);
        AtelierKit.Label(drawing, 24f, 240f, string.IsNullOrEmpty(info.description) ? "Açıklama yok." : info.description, 15f, AtelierKit.Fore, -1, false, TempoUITheme.FontRole.Body, 592f);
    }

    private void SetTab(int i)
    {
        tab = (InvTab)i;
        Refresh();
    }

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
        rackBox.gameObject.SetActive(isHub);
        if (!isHub) return;
        equipButton.transform.SetParent(transform, false);
        diffText.transform.SetParent(transform, false);
        AtelierKit.Clear(rackBox);
        AtelierKit.Text(rackBox, "SİLAH RAFI", 13f, AtelierKit.Dim, true).characterSpacing = 8f;
        foreach (WeaponSO w in RackWeapons())
        {
            bool inHand = combat != null && combat.currentWeapon != null && combat.currentWeapon.weaponName == w.weaponName;
            int lvl = SaveManager.Instance.data.GetWeaponLevel(WeaponKeyResolver.KeyOf(w));
            WeaponSO cached = w;
            AtelierKit.Chip(rackBox, w.GetDisplayName(lvl), inHand ? "elinde" : WeaponRarityRules.GetDisplayName(WeaponProgressionService.GetWeaponRarity(w)),
                AtelierKit.WeaponColor(WeaponProgressionService.GetWeaponRarity(w)), w == ghost, !inHand, () => ShowGhost(cached));
        }
        diffText.transform.SetParent(rackBox, false);
        equipButton.transform.SetParent(rackBox, false);
        diffText.text = ghost != null ? "Farklar kılıcın yanında yazıyor; mor kesik çizgi yeni silahın boyu." : string.Empty;
        equipButton.interactable = ghost != null;
        equipText.text = ghost != null ? ghost.DisplayName + " kuşan" : "Raftan bir silaha dokun";
    }

    private void RebuildInventory()
    {
        AtelierKit.Clear(invBox);
        AtelierKit.Text(invBox, "HEYBE", 13f, AtelierKit.Dim, true).characterSpacing = 8f;
        List<KeyValuePair<string, int>> items = AtelierKit.InventoryCounts();
        if (items.Count == 0)
        {
            AtelierKit.Text(invBox, "Boş", 14f, AtelierKit.Dim);
            return;
        }
        // UI-03 Heybe: ikonlu satirlar, arama/siralama; secilen satirin ayrintisi sahne alaninda.
        foreach (InventoryListRules.Entry e in BagEntries())
        {
            ItemInfo info = ItemDatabaseSO.GetInfo(e.id);
            string id = e.id;
            AtelierKit.Chip(invBox, info.displayName + "  ×" + e.count, CategoryText(info.category), AtelierKit.ItemColor(info.rarity), id == bagPick, true,
                () => { bagPick = id; Refresh(); }, UIIconCatalog.Item(ItemDatabaseSO.Find(id)), TempoWidgets.Initials(info.displayName));
        }
    }

    // ═══════════ kurulum ═══════════

    private void EnsureRuntimeLayout()
    {
        if (layoutBuilt || statsPanel == null) return;
        if (cachedCanvas == null) cachedCanvas = GetComponentInParent<Canvas>();
        ModalUIRuntimeUtility.Stretch(statsPanel.GetComponent<RectTransform>());

        AtelierStage stage = AtelierKit.BuildShell(statsPanel.transform, cachedCanvas, "Envanter", ClosePanel, StageSize, out RectTransform aside, out RectTransform overlay);
        Transform shell = overlay.Find("AtelierShell");
        tabs = TempoWidgets.TabGroup(shell != null ? shell : overlay, new[] { "Silahlar", "Heybe", "İstatistikler" }, 220f, 46f, 12f);
        var tabRow = (RectTransform)(shell != null ? shell : overlay).Find("Tabs");
        tabRow.anchorMin = tabRow.anchorMax = new Vector2(0.5f, 1f);
        tabRow.pivot = new Vector2(0.5f, 1f);
        tabRow.anchoredPosition = new Vector2(0f, -28f);
        tabs.OnChanged += SetTab;
        tabs.Select((int)tab);
        drawing = AtelierKit.Node(stage.Origin, "Drawing", 0f, 0f);
        rackBox = AtelierKit.Box(aside, null, out _);
        diffText = AtelierKit.Text(rackBox, string.Empty, 14f, AtelierKit.Dim);
        equipButton = AtelierKit.Act(rackBox, "Raftan bir silaha dokun", EquipGhost, out equipText);
        identityBox = WeaponIdentityBox.Create(aside);
        bagTools = AtelierKit.Box(aside, "Heybe", out _);
        bagSearch = TempoWidgets.SearchField(bagTools, "Eşya ara…", q => { bagQuery = q; Refresh(); });
        AtelierKit.Act(bagTools, "Sırala: " + InventoryListRules.SortLabel(bagSort), () =>
        {
            bagSort = InventoryListRules.Next(bagSort);
            bagSortText.text = "Sırala: " + InventoryListRules.SortLabel(bagSort);
            Refresh();
        }, out bagSortText);
        invBox = AtelierKit.Box(aside, null, out _);

        ModalUIRuntimeUtility.HideSceneLeftovers(overlay);
        // Gizlenen sahne kalintilari arasina dusmesinler diye ikisi kutuya geri takilir (RebuildRack her seferinde dizer).
        diffText.gameObject.SetActive(true);
        equipButton.gameObject.SetActive(true);
        layoutBuilt = true;
    }
}
