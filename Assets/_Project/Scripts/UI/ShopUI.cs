using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Hub dukkan arayuzu. Gun tabanli stok (temel/gunluk/ozel), esya satisi ve silah satisi yapar.
/// Altin karsiligi kalici stat satisi kaldirildi; eski stat kartlari/dugmeleri gizlenir.
/// Responsive modal shell runtime'da kurulur.
/// </summary>
public class ShopUI : MonoBehaviour
{
    [Header("Config")]
    [Tooltip("Yukseltme maliyetlerini ve artis miktarlarini tanimlayan SO asset")]
    public UpgradeConfigSO upgradeConfig;

    [Header("Gold Display")]
    public TextMeshProUGUI goldText;

    [Header("Upgrade Buttons")]
    public Button upgradeHealthButton;
    public Button upgradeDamageButton;
    public Button upgradeTempoButton;

    [Header("Upgrade Info Texts")]
    public TextMeshProUGUI healthInfoText;
    public TextMeshProUGUI damageInfoText;
    public TextMeshProUGUI tempoInfoText;

    [Header("Weapon Shop - Liste (Sol)")]
    public WeaponSO[] weaponsForSale;
    public Transform weaponListParent;
    public GameObject weaponButtonPrefab;

    [Header("Weapon Shop - Detay (Sag)")]
    public GameObject weaponDetailPanel;
    public TextMeshProUGUI weaponDetailName;
    public TextMeshProUGUI weaponDetailStats;
    public TextMeshProUGUI weaponDetailPrice;
    public Button weaponBuyButton;
    public TextMeshProUGUI weaponBuyButtonText;

    private const string ModalId = "shop";

    private WeaponSO selectedWeapon;
    private Canvas cachedCanvas;
    private bool layoutBuilt;
    private bool isOpen;

    public bool IsOpen => isOpen;

    private void Awake()
    {
        cachedCanvas = GetComponent<Canvas>();
        if (cachedCanvas == null)
            cachedCanvas = GetComponentInParent<Canvas>();
    }

    private void OnEnable()
    {
        EnsureRuntimeLayout();
        RefreshUI();
    }

    private void OnDisable()
    {
        isOpen = false;
    }

    private void Update()
    {
        if (!isOpen)
            return;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            CloseShop();
    }

    public void OpenPanel()
    {
        EnsureRuntimeLayout();

        if (!ModalUIManager.Instance.TryOpenModal(ModalId, gameObject))
            return;

        SetPlayerMovement(false);
        gameObject.SetActive(true);
        isOpen = true;
        HubInteractable.HideAllPrompts();
        RefreshUI();
    }

    public void RefreshUI()
    {
        if (SaveManager.Instance == null)
        {
            Debug.LogWarning("[ShopUI] SaveManager bulunamadi!");
            return;
        }

        SaveData data = SaveManager.Instance.data;

        if (goldText != null)
            goldText.text = "Altın: " + data.totalGold;

        RefreshStock(data);
        RefreshWeaponList();
        RefreshCrackedMirror();

        if (selectedWeapon != null)
            ShowWeaponDetail(selectedWeapon);
        else if (weaponDetailPanel != null)
            weaponDetailPanel.SetActive(false);
    }

    // Altin karsiligi kalici stat satisi kaldirildi (save gocu altini iade etti, seviyeleri sifirladi).
    // Asagidaki uc metot Hub.unity'deki kalici dinleyicilerde (m_MethodName) adlandirildigi icin bos olarak kalir.
    public void UpgradeHealth() { }

    public void UpgradeDamage() { }

    public void UpgradeTempo() { }

    private void RefreshWeaponList()
    {
        if (weaponListParent == null || weaponButtonPrefab == null || weaponsForSale == null)
            return;

        foreach (Transform child in weaponListParent)
            Destroy(child.gameObject);

        foreach (WeaponSO weapon in weaponsForSale)
        {
            if (weapon == null)
                continue;

            GameObject btnObj = Instantiate(weaponButtonPrefab, weaponListParent);
            Button btn = btnObj.GetComponent<Button>();
            TextMeshProUGUI btnText = btnObj.GetComponentInChildren<TextMeshProUGUI>();

            if (btnText != null)
            {
                btnText.text = weapon.weaponName;
                ModalUIRuntimeUtility.NormalizeText(btnText, false);
                btnText.color = new Color(0.95f, 0.97f, 1f, 1f);
                btnText.fontSize = 18f;
            }

            if (btn != null)
            {
                ModalUIRuntimeUtility.NormalizeButton(btn, 50f);
                Image image = btn.GetComponent<Image>();
                if (image != null)
                    image.color = new Color(0.16f, 0.20f, 0.28f, 0.98f);

                WeaponSO cachedWeapon = weapon;
                btn.onClick.AddListener(() => ShowWeaponDetail(cachedWeapon));
            }
        }
    }

    private void ShowWeaponDetail(WeaponSO weapon)
    {
        if (weapon == null)
            return;

        selectedWeapon = weapon;

        if (weaponDetailPanel != null)
            weaponDetailPanel.SetActive(true);

        bool isUnlocked = SaveManager.Instance != null && SaveManager.Instance.IsWeaponUnlocked(weapon.weaponName);

        if (weaponDetailName != null)
            weaponDetailName.text = isUnlocked ? weapon.weaponName + " (ACILDI)" : weapon.weaponName;

        if (weaponDetailStats != null)
        {
            weaponDetailStats.text =
                "Hasar: " + weapon.damage +
                "\nSaldiri Hizi: " + weapon.attackRate.ToString("F2") +
                "\nMenzil: " + weapon.range.ToString("F1") +
                "\nOffset: " + weapon.attackOffset.ToString("F1");
        }

        if (weaponDetailPrice != null)
            weaponDetailPrice.text = isUnlocked ? "0g" : weapon.price + "g";

        if (weaponBuyButton != null)
        {
            weaponBuyButton.onClick.RemoveAllListeners();

            if (isUnlocked)
            {
                if (weaponBuyButtonText != null)
                    weaponBuyButtonText.text = "Mevcut";

                weaponBuyButton.interactable = false;
            }
            else
            {
                if (weaponBuyButtonText != null)
                    weaponBuyButtonText.text = "Satin Al";

                weaponBuyButton.interactable = true;

                string wpnName = weapon.weaponName;
                int wpnPrice = weapon.price;
                weaponBuyButton.onClick.AddListener(() => BuyWeapon(wpnName, wpnPrice));
            }
        }
    }

    private void BuyWeapon(string weaponName, int price)
    {
        if (SaveManager.Instance == null)
            return;

        if (SaveManager.Instance.SpendGold(price))
        {
            SaveManager.Instance.UnlockWeapon(weaponName);
            RefreshUI();
        }
    }

    public void CloseShop()
    {
        isOpen = false;
        ModalUIManager.Instance.CloseModal(ModalId);
        SetPlayerMovement(true);
        gameObject.SetActive(false);
        HubInteractable.ShowAllPrompts();
    }

    private void EnsureRuntimeLayout()
    {
        if (layoutBuilt)
            return;

        if (cachedCanvas == null)
            cachedCanvas = GetComponent<Canvas>();
        if (cachedCanvas == null)
            cachedCanvas = GetComponentInParent<Canvas>();

        ModalUIRuntimeUtility.EnsureFullscreenCanvas(cachedCanvas);
        ModalUIRuntimeUtility.Stretch(GetComponent<RectTransform>());

        RectTransform overlay = ModalUIRuntimeUtility.CreateOrGetOverlayRoot(transform, "ModalOverlay");
        RectTransform shell = ModalUIRuntimeUtility.CreateCard(
            overlay,
            "ShopShell",
            new Color(0.08f, 0.10f, 0.14f, 0.98f),
            new Vector2(0.03f, 0.04f),
            new Vector2(0.97f, 0.96f),
            Vector2.zero,
            Vector2.zero);

        RectTransform header = new GameObject("Header", typeof(RectTransform)).GetComponent<RectTransform>();
        header.SetParent(shell, false);
        header.anchorMin = new Vector2(0.03f, 0.90f);
        header.anchorMax = new Vector2(0.97f, 0.97f);
        header.offsetMin = Vector2.zero;
        header.offsetMax = Vector2.zero;

        ModalUIRuntimeUtility.CreateTitle(header, "DUKKAN");
        ModalUIRuntimeUtility.CreateCloseButton(header, CloseShop);

        RectTransform body = new GameObject("Body", typeof(RectTransform), typeof(ResponsiveSplitLayout)).GetComponent<RectTransform>();
        body.SetParent(shell, false);
        body.anchorMin = new Vector2(0.03f, 0.05f);
        body.anchorMax = new Vector2(0.97f, 0.87f);
        body.offsetMin = Vector2.zero;
        body.offsetMax = Vector2.zero;

        ResponsiveSplitLayout split = body.GetComponent<ResponsiveSplitLayout>();
        split.keepFirstSectionWiderOnDesktop = true;
        split.firstSectionFlexibleWidth = 1f;
        split.secondSectionFlexibleWidth = 1.15f;

        RectTransform left = ModalUIRuntimeUtility.CreateSection(body, "UpgradeSection", ModalUIRuntimeUtility.SectionColor);
        RectTransform right = ModalUIRuntimeUtility.CreateSection(body, "WeaponSection", ModalUIRuntimeUtility.SectionAltColor);

        HideLegacyStatCards();

        CreateSectionLabel(left, "Tüccar");
        ModalUIRuntimeUtility.NormalizeText(goldText, false, 28f);
        ModalUIRuntimeUtility.Wrap(goldText.rectTransform, left, "GoldRow", 32f);

        BuildStockSection(left);
        BuildCrackedMirrorCard(left);

        CreateSectionLabel(right, "Silah Tezgahi");
        RectTransform listContent = weaponListParent as RectTransform;
        if (listContent != null)
            ModalUIRuntimeUtility.CreateScrollableList(right, "WeaponListViewport", listContent);

        if (weaponDetailPanel != null)
        {
            LayoutElement detailLayout = weaponDetailPanel.GetComponent<LayoutElement>();
            if (detailLayout == null)
                detailLayout = weaponDetailPanel.AddComponent<LayoutElement>();

            detailLayout.flexibleHeight = 1f;
            detailLayout.minHeight = 220f;
            weaponDetailPanel.transform.SetParent(right, false);
            RectTransform detailRect = weaponDetailPanel.GetComponent<RectTransform>();
            ModalUIRuntimeUtility.StretchHorizontally(detailRect);
        }

        ModalUIRuntimeUtility.NormalizeText(weaponDetailName, false, 30f);
        ModalUIRuntimeUtility.NormalizeText(weaponDetailStats, true, 110f);
        ModalUIRuntimeUtility.NormalizeText(weaponDetailPrice, false, 24f);
        ModalUIRuntimeUtility.NormalizeText(weaponBuyButtonText, false);
        ModalUIRuntimeUtility.NormalizeButton(weaponBuyButton, 50f);

        layoutBuilt = true;
    }

    // ═══════════ Gun tabanli stok (temel / gunluk / ozel) ve esya satisi ═══════════

    private RectTransform stockContent;
    private TextMeshProUGUI dayText;
    private TextMeshProUGUI noRestockText;
    private TextMeshProUGUI statusText;
    private Button tabBuyButton;
    private Button tabSellButton;
    private bool showSell;
    private string lastMessage = string.Empty;

    private static readonly Color RowColor = new Color(1f, 1f, 1f, 0.05f);
    private static readonly Color GoldColor = new Color(1f, 0.84f, 0f, 1f);
    private static readonly Color BadColor = new Color(1f, 0.4f, 0.4f, 1f);

    /// <summary>Eski stat kartlarini (can/hasar/tempo) gizler: nesneler silinmez, pasif bir tutucuya tasinir.</summary>
    private void HideLegacyStatCards()
    {
        GameObject holder = new GameObject("LegacyStatCards", typeof(RectTransform));
        holder.transform.SetParent(transform, false);

        MoveToHolder(healthInfoText != null ? healthInfoText.gameObject : null, holder.transform);
        MoveToHolder(damageInfoText != null ? damageInfoText.gameObject : null, holder.transform);
        MoveToHolder(tempoInfoText != null ? tempoInfoText.gameObject : null, holder.transform);
        MoveToHolder(upgradeHealthButton != null ? upgradeHealthButton.gameObject : null, holder.transform);
        MoveToHolder(upgradeDamageButton != null ? upgradeDamageButton.gameObject : null, holder.transform);
        MoveToHolder(upgradeTempoButton != null ? upgradeTempoButton.gameObject : null, holder.transform);

        holder.SetActive(false);
    }

    private void MoveToHolder(GameObject target, Transform holder)
    {
        if (target == null)
            return;

        // Panelin kendisi ya da atasi ise tasima: yalniz kapat.
        if (transform.IsChildOf(target.transform))
        {
            target.SetActive(false);
            return;
        }

        target.transform.SetParent(holder, false);
        target.SetActive(false);
    }

    private void BuildStockSection(RectTransform left)
    {
        dayText = CreateText(left, "DayText", string.Empty, 24f, GoldColor, TextAlignmentOptions.MidlineLeft, false, 30f);
        noRestockText = CreateText(left, "NoRestockText", "Tüccar yeni mal getirmedi.", 17f, BadColor, TextAlignmentOptions.MidlineLeft, true, 24f);

        RectTransform tabs = ModalUIRuntimeUtility.CreateRow(left, "StockTabs", 46f);
        tabBuyButton = CreateButton(tabs, "TabBuy", "Satın Al", 0f, () => SetTab(false));
        tabSellButton = CreateButton(tabs, "TabSell", "Sat", 0f, () => SetTab(true));

        statusText = CreateText(left, "StockStatusText", string.Empty, 16f, ModalUIRuntimeUtility.BodyTextColor, TextAlignmentOptions.MidlineLeft, true, 22f);

        GameObject contentGo = new GameObject("StockContent", typeof(RectTransform));
        stockContent = contentGo.GetComponent<RectTransform>();
        ModalUIRuntimeUtility.CreateScrollableList(left, "StockViewport", stockContent);
    }

    private void SetTab(bool sell)
    {
        showSell = sell;
        lastMessage = string.Empty;
        RefreshUI();
    }

    private IEnumerable<WeaponSO> KnownWeapons()
    {
        return weaponsForSale != null ? weaponsForSale : new WeaponSO[0];
    }

    private WeaponSO FindWeapon(string weaponName)
    {
        if (weaponsForSale == null)
            return null;
        for (int i = 0; i < weaponsForSale.Length; i++)
        {
            if (weaponsForSale[i] != null && weaponsForSale[i].weaponName == weaponName)
                return weaponsForSale[i];
        }
        return null;
    }

    private void RefreshStock(SaveData data)
    {
        if (stockContent == null)
            return;

        if (dayText != null)
            dayText.text = "Gün " + ShopDayService.CurrentDayNumber;
        if (noRestockText != null)
            noRestockText.gameObject.SetActive(!ShopDayService.MerchantRestocked);
        if (statusText != null)
        {
            statusText.text = lastMessage;
            statusText.gameObject.SetActive(!string.IsNullOrEmpty(lastMessage));
        }

        if (tabBuyButton != null) tabBuyButton.interactable = showSell;
        if (tabSellButton != null) tabSellButton.interactable = !showSell;

        for (int i = stockContent.childCount - 1; i >= 0; i--)
        {
            GameObject child = stockContent.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }

        if (showSell)
            BuildSellRows();
        else
            BuildBuyRows(data);
    }

    private void BuildBuyRows(SaveData data)
    {
        List<ShopOffer> offers = ShopDayService.GetOffers(KnownWeapons());

        AddLayerRows(offers, ShopLayer.Base, "Temel Stok", data.totalGold);
        AddLayerRows(offers, ShopLayer.Daily, "Günlük Stok", data.totalGold);
        AddLayerRows(offers, ShopLayer.Special, "Özel Stok", data.totalGold);
    }

    private void AddLayerRows(List<ShopOffer> offers, ShopLayer layer, string title, int gold)
    {
        bool any = false;
        for (int i = 0; i < offers.Count; i++)
        {
            if (offers[i].layer != layer)
                continue;

            if (!any)
            {
                CreateText(stockContent, title.Replace(" ", string.Empty) + "Header", title, 19f, TempoUITheme.VioletSoft, TextAlignmentOptions.MidlineLeft, false, 28f);
                any = true;
            }
            AddOfferRow(offers[i], gold);
        }

        if (!any && layer == ShopLayer.Special)
            CreateText(stockContent, "NoSpecial", "Bugün özel bir mal yok.", 16f, TempoUITheme.TextDim, TextAlignmentOptions.MidlineLeft, false, 24f);
    }

    private void AddOfferRow(ShopOffer offer, int gold)
    {
        string name;
        Color nameColor;
        string detail;

        if (offer.kind == ShopOfferKind.Weapon)
        {
            WeaponSO weapon = FindWeapon(offer.weaponName);
            name = weapon != null ? weapon.DisplayName : offer.weaponName;
            nameColor = GoldColor;
            detail = "Silah";
        }
        else
        {
            ItemInfo info = ItemDatabaseSO.GetInfo(offer.itemId);
            name = info.displayName;
            nameColor = RarityColor(info.rarity);
            detail = string.Empty;
        }

        string qty = offer.Unlimited ? "Sınırsız" : (offer.SoldOut ? "Tükendi" : "Kalan: " + offer.remainingQuantity);
        detail = string.IsNullOrEmpty(detail) ? qty : detail + "  ·  " + qty;
        if (offer.isSpecial)
            detail = "<color=#FFD700>Özel</color>  ·  " + detail;

        bool owned = offer.kind == ShopOfferKind.Weapon && SaveManager.Instance != null && SaveManager.Instance.IsWeaponUnlocked(offer.weaponName);
        bool canBuy = !offer.SoldOut && !owned && gold >= offer.unitPrice;

        RectTransform row = CreateListRow("Offer_" + offer.slotId);
        CreateRowName(row, name, nameColor, detail);
        CreateRowPrice(row, offer.unitPrice + "g", gold >= offer.unitPrice ? GoldColor : BadColor);

        string slotId = offer.slotId;
        string label = owned ? "Mevcut" : (offer.SoldOut ? "Tükendi" : "Satın Al");
        Button buy = CreateButton(row, "BuyButton", label, 130f, () => OnBuyClicked(slotId));
        buy.interactable = canBuy;
    }

    private void OnBuyClicked(string slotId)
    {
        ShopDayService.TryBuy(slotId, KnownWeapons(), out string message);
        lastMessage = message;
        RefreshUI();
    }

    private void BuildSellRows()
    {
        List<SellableEntry> items = ShopDayService.GetSellableItems();
        if (items.Count == 0)
        {
            CreateText(stockContent, "NothingToSell", "Satılacak eşyan yok.", 17f, TempoUITheme.TextDim, TextAlignmentOptions.MidlineLeft, false, 28f);
            return;
        }

        for (int i = 0; i < items.Count; i++)
        {
            SellableEntry entry = items[i];
            string itemId = entry.info.itemId;
            int count = entry.count;

            RectTransform row = CreateListRow("Sell_" + itemId);
            CreateRowName(row, entry.info.displayName + "  ×" + count, RarityColor(entry.info.rarity), "Satış: " + entry.unitPrice + "g / adet");
            CreateRowPrice(row, "+" + entry.unitPrice + "g", GoldColor);

            CreateButton(row, "SellOne", "Sat", 80f, () => OnSellClicked(itemId, 1));
            if (count > 1)
                CreateButton(row, "SellAll", "Hepsi", 90f, () => OnSellClicked(itemId, count));
        }
    }

    private void OnSellClicked(string itemId, int count)
    {
        ShopDayService.TrySell(itemId, count, out string message);
        lastMessage = message;
        RefreshUI();
    }

    private static Color RarityColor(ItemRarity rarity)
    {
        switch (rarity)
        {
            case ItemRarity.Nadir: return TempoUITheme.Cyan;
            case ItemRarity.Destansi: return TempoUITheme.VioletSoft;
            case ItemRarity.Efsanevi: return new Color(1f, 0.84f, 0f, 1f);
            case ItemRarity.Mitik: return TempoUITheme.Crimson;
            default: return TempoUITheme.Text;
        }
    }

    private RectTransform CreateListRow(string name)
    {
        RectTransform row = ModalUIRuntimeUtility.CreateRow(stockContent, name, 60f);
        Image bg = row.gameObject.AddComponent<Image>();
        bg.color = RowColor;
        bg.raycastTarget = false;

        HorizontalLayoutGroup layout = row.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(12, 12, 6, 6);
        layout.childAlignment = TextAnchor.MiddleLeft;
        return row;
    }

    private static void CreateRowName(RectTransform row, string name, Color nameColor, string detail)
    {
        string hex = ColorUtility.ToHtmlStringRGB(nameColor);
        string text = "<b><color=#" + hex + ">" + name + "</color></b>";
        if (!string.IsNullOrEmpty(detail))
            text += "\n<size=80%><color=#A3A3A3>" + detail + "</color></size>";
        CreateText(row, "Name", text, 20f, ModalUIRuntimeUtility.BodyTextColor, TextAlignmentOptions.MidlineLeft, false, 0f);
    }

    private static void CreateRowPrice(RectTransform row, string price, Color color)
    {
        TextMeshProUGUI t = CreateText(row, "Price", price, 20f, color, TextAlignmentOptions.MidlineRight, false, 0f);
        LayoutElement le = t.GetComponent<LayoutElement>();
        le.flexibleWidth = 0f;
        le.preferredWidth = 90f;
        le.minWidth = 70f;
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, string text, float size, Color color,
        TextAlignmentOptions align, bool wrap, float minHeight)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
        t.richText = true;
        t.text = text;
        t.fontSize = size;
        ModalUIRuntimeUtility.NormalizeText(t, wrap, minHeight);
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        return t;
    }

    /// <summary>fixedWidth 0 ise esnek genislik (sekmeler), degilse sabit genislik.</summary>
    private static Button CreateButton(Transform parent, string name, string label, float fixedWidth, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = TempoUITheme.Violet;
        Button button = go.GetComponent<Button>();
        button.onClick.AddListener(onClick);

        GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        labelGo.transform.SetParent(go.transform, false);
        TextMeshProUGUI text = labelGo.GetComponent<TextMeshProUGUI>();
        text.text = label;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 18f;
        text.color = TempoUITheme.TextBright;
        text.raycastTarget = false;
        ModalUIRuntimeUtility.Stretch(text.rectTransform);

        ModalUIRuntimeUtility.NormalizeButton(button, 44f);
        if (fixedWidth > 0f)
        {
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.flexibleWidth = 0f;
            le.preferredWidth = fixedWidth;
            le.minWidth = fixedWidth;
        }
        return button;
    }

    // ═══════════ Catlak Ayna (form degisimi, Docs/design/form-sistemi.md) ═══════════

    private TextMeshProUGUI mirrorInfoText;
    private Button mirrorButton;
    private TextMeshProUGUI mirrorButtonText;
    private bool mirrorConfirmPending;
    private string mirrorLastMessage = string.Empty;

    private void BuildCrackedMirrorCard(RectTransform parent)
    {
        GameObject infoGo = new GameObject("CrackedMirrorInfoText", typeof(RectTransform));
        mirrorInfoText = infoGo.AddComponent<TextMeshProUGUI>();
        mirrorInfoText.richText = true;

        GameObject buttonGo = new GameObject("CrackedMirrorButton", typeof(RectTransform), typeof(Image));
        buttonGo.GetComponent<Image>().color = TempoUITheme.Violet;
        mirrorButton = buttonGo.AddComponent<Button>();
        mirrorButton.onClick.AddListener(OnCrackedMirrorClicked);

        GameObject labelGo = new GameObject("Label", typeof(RectTransform));
        labelGo.transform.SetParent(buttonGo.transform, false);
        mirrorButtonText = labelGo.AddComponent<TextMeshProUGUI>();
        mirrorButtonText.alignment = TextAlignmentOptions.Center;
        mirrorButtonText.fontSize = 20f;
        mirrorButtonText.color = TempoUITheme.TextBright;
        ModalUIRuntimeUtility.Stretch(labelGo.GetComponent<RectTransform>());

        BuildUpgradeCard(parent, "Catlak Ayna", mirrorInfoText, mirrorButton);
        RefreshCrackedMirror();
    }

    private void RefreshCrackedMirror()
    {
        if (mirrorInfoText == null || mirrorButton == null)
            return;

        TempoBladeForm form = HeroFormState.Current;
        int cost = HeroFormSwap.GoldCost;
        string formName = form == TempoBladeForm.Human ? "İnsan" : form == TempoBladeForm.Demon ? "İblis" : "Karma";
        string targetName = form == TempoBladeForm.Human ? "İblis" : "İnsan";
        bool canSwap = HeroFormSwap.CanSwap(out string reason);

        string text = $"<b>Formunu öbür tarafa çevirir.</b> Şu an: {formName}\n";
        text += form == TempoBladeForm.None
            ? "<color=#A3A3A3>Önce büyük şeytanı yenip bir form seç.</color>"
            : $"{formName} -> {targetName}. T3 düğümlerin iade edilir.  <color={(canSwap ? "#FFD700" : "#FF6666")}>[{cost}g]</color>";
        if (!string.IsNullOrEmpty(mirrorLastMessage))
            text += $"\n<color=#C4C4C4>{mirrorLastMessage}</color>";
        mirrorInfoText.text = text;

        mirrorButton.interactable = canSwap;
        if (mirrorButtonText != null)
            mirrorButtonText.text = mirrorConfirmPending ? "Emin misin? Tekrar tıkla" : "Aynayı kır";
        if (!canSwap)
            mirrorConfirmPending = false;
    }

    private void OnCrackedMirrorClicked()
    {
        if (!mirrorConfirmPending)
        {
            mirrorConfirmPending = true;
            mirrorLastMessage = string.Empty;
            RefreshCrackedMirror();
            return;
        }

        mirrorConfirmPending = false;
        if (HeroFormSwap.TrySwap(out string message))
        {
            mirrorLastMessage = string.IsNullOrEmpty(message) ? "Ayna kırıldı." : "Ayna kırıldı. " + message;
            RefreshUI();
        }
        else
        {
            mirrorLastMessage = message;
            RefreshCrackedMirror();
        }
    }

    private void BuildUpgradeCard(RectTransform parent, string title, TextMeshProUGUI infoText, Button button)
    {
        RectTransform card = ModalUIRuntimeUtility.CreateSection(parent, title.Replace(" ", string.Empty) + "Card", new Color(1f, 1f, 1f, 0.04f));
        LayoutElement cardLayout = card.GetComponent<LayoutElement>();
        cardLayout.minHeight = 128f;

        CreateSectionLabel(card, title, 19f);
        ModalUIRuntimeUtility.NormalizeText(infoText, true, 70f);
        ModalUIRuntimeUtility.Wrap(infoText.rectTransform, card, title.Replace(" ", string.Empty) + "Info", 76f);
        ModalUIRuntimeUtility.NormalizeButton(button, 50f);
        ModalUIRuntimeUtility.Wrap(button.GetComponent<RectTransform>(), card, title.Replace(" ", string.Empty) + "Button", 50f);
    }

    private static void CreateSectionLabel(RectTransform parent, string title, float fontSize = 22f)
    {
        GameObject go = new GameObject(title.Replace(" ", string.Empty) + "Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.text = title;
        text.fontSize = fontSize;
        text.fontStyle = FontStyles.Bold;
        text.color = ModalUIRuntimeUtility.HeaderTextColor;
        text.alignment = TextAlignmentOptions.MidlineLeft;

        LayoutElement layout = go.GetComponent<LayoutElement>();
        layout.minHeight = fontSize + 8f;
        layout.flexibleWidth = 1f;

        RectTransform rect = go.GetComponent<RectTransform>();
        ModalUIRuntimeUtility.StretchHorizontally(rect);
    }

    private static void SetPlayerMovement(bool enabled)
    {
        PlayerController pc = FindAnyObjectByType<PlayerController>();
        if (pc == null)
            return;

        pc.canMove = enabled;

        Rigidbody2D rb = pc.GetComponent<Rigidbody2D>();
        if (rb != null && !enabled)
            rb.linearVelocity = Vector2.zero;
    }
}
