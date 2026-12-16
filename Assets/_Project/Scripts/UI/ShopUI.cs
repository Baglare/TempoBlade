using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hub dukkani: terazi (yol haritasi asama 4, kullanici secimi 2026-12-02). Al/Sat sekmesi yoktur.
/// Tezgahtan secilen mal sag kefeye gelir, kesedeki altin sol kefeye akar; heybeden secilen esya sol kefeye konur,
/// tuccar sag kefeye altin koyar. Terazi denkse islem yapilir; denk degilse eksik altin egimde ve sayida gorunur.
/// Stok ve satis kurallari ShopDayService'tedir (gun tabanli temel/gunluk/ozel stok ve silah rafi). Catlak Ayna burada.
/// </summary>
public class ShopUI : MonoBehaviour
{
    private const string ModalId = "shop";
    private static readonly Vector2 StageSize = new Vector2(640f, 380f);
    private const float LeftPanX = 150f, RightPanX = 490f, PivotX = 320f, PivotY = 66f;
    // UI-03C P23: Astra terazisi 960×808 yerel tuvalde; kol erisimi 283 px = bizim 170 birim → olcek 0,6.
    private const float ArtScale = 170f / 283f;
    private static bool ScaleArt => UIScreenArt.Has("p23_post") && UIScreenArt.Has("p23_pan");
    private GameObject shelf, plinth;
    private AtelierMerchant merchant;

    private Canvas cachedCanvas;
    private bool layoutBuilt;
    private bool isOpen;

    // Secim: tezgahtan alim (yuva) ya da heybeden satis (esya). Ikisi birden olmaz.
    private string pickSlot;
    private string pickItem;
    private int quantity = 1;
    private string lastMessage = string.Empty;
    private float tilt, tiltTarget;

    // Sahne
    private RectTransform origin, beam, leftPan, rightPan, leftLoad, rightLoad, marks;
    private Image needle;

    // Yan sutun
    private RectTransform stockBox, bagBox;
    // UI-03B: konsept 05/06 hiyerarsisi. Sahne: vitrin (malzeme ikonu ya da 3B silah) + kantar; liste: sekmeli tezgah; sag: ayrinti.
    private AtelierShell shell;
    private TempoWidgets.Tabs tabs;
    private int shopTab; // 0 Malzemeler, 1 Silahlar, 2 Sat
    private UIModelPreview weaponPreview;
    private RectTransform mirrorBox; // UI-03C-R: Silah sekmesinde gizli (kimlik kutusu tasmasin)
    private Image showIcon;
    private TextMeshProUGUI showName, showSub, detailTitle, detailSub;
    private WeaponIdentityBox identityBox;
    private TextMeshProUGUI messageText, quantityText, dealText;
    private AtelierBalance balance;
    private GameObject quantityRow;
    private Button quantityMinus, quantityPlus, dealButton;

    // Catlak Ayna
    private TextMeshProUGUI mirrorInfoText, mirrorButtonText;
    private Button mirrorButton;
    private bool mirrorConfirmPending;
    private string mirrorLastMessage = string.Empty;

    public bool IsOpen => isOpen;
    /// <summary>Son islemin Turkce sonucu (test ve ekran icin).</summary>
    public string LastMessage => lastMessage;
    /// <summary>Terazinin hedef egimi (derece; 0 = denk, artisi sag kefe asagi).</summary>
    public float TiltTarget => tiltTarget;
    public Button DealButton => dealButton;
    /// <summary>Silah Kimligi kutusu (secilen silah teklifi ve elindeki silah).</summary>
    public WeaponIdentityBox IdentityBox => identityBox;

    private void Awake()
    {
        cachedCanvas = GetComponent<Canvas>();
        if (cachedCanvas == null) cachedCanvas = GetComponentInParent<Canvas>();
    }

    private void OnEnable()
    {
        EnsureRuntimeLayout();
        RefreshUI();
    }

    // Sahne degisirse ya da nesne baska yoldan kapanirsa da kilit ve Esc kaydi kalmaz.
    private void OnDisable()
    {
        isOpen = false;
        EscapeRouter.Pop(this);
        ModalUIManager.Release(ModalId);
    }

    public void OpenPanel()
    {
        EnsureRuntimeLayout();
        if (!ModalUIManager.Instance.TryOpenModal(ModalId, gameObject))
            return;

        AtelierKit.SetPlayerMovement(false);
        gameObject.SetActive(true);
        isOpen = true;
        EscapeRouter.Push(this, CloseShop);
        HubInteractable.HideAllPrompts();
        ClearPick();
        lastMessage = string.Empty;
        RefreshUI();
    }

    public void CloseShop()
    {
        gameObject.SetActive(false); // OnDisable kilidi ve Esc kaydini birakir
        AtelierKit.SetPlayerMovement(true);
        HubInteractable.ShowAllPrompts();
    }

    // ═══════════ secim (test ve dugmeler ayni yolu kullanir) ═══════════

    /// <summary>Tezgahtan bir yuvayi sag kefeye koyar ("b0", "d1", "s0", "w:Dikilitas").</summary>
    public void PickOffer(string slotId)
    {
        ShopOffer o = ShopDayService.GetOffers().Find(x => x.slotId == slotId);
        if (o != null && tabs != null) { shopTab = o.kind == ShopOfferKind.Weapon ? 1 : 0; tabs.Select(shopTab); }
        pickSlot = slotId;
        pickItem = null;
        quantity = 1;
        lastMessage = string.Empty;
        RefreshUI();
    }

    /// <summary>Heybeden bir esyayi sol kefeye koyar.</summary>
    public void PickSellable(string itemId)
    {
        if (tabs != null) { shopTab = 2; tabs.Select(2); }
        pickItem = itemId;
        pickSlot = null;
        quantity = 1;
        lastMessage = string.Empty;
        RefreshUI();
    }

    public void ChangeQuantity(int delta)
    {
        quantity = Mathf.Clamp(quantity + delta, 1, MaxQuantity());
        RefreshUI();
    }

    private void ClearPick()
    {
        pickSlot = null;
        pickItem = null;
        quantity = 1;
    }

    private ShopOffer PickedOffer()
    {
        if (string.IsNullOrEmpty(pickSlot)) return null;
        return ShopDayService.GetOffers().Find(o => o.slotId == pickSlot);
    }

    private SellableEntry PickedSellable()
    {
        if (string.IsNullOrEmpty(pickItem)) return null;
        return ShopDayService.GetSellableItems().Find(e => e.info.itemId == pickItem);
    }

    private int MaxQuantity()
    {
        ShopOffer o = PickedOffer();
        if (o != null) return o.kind == ShopOfferKind.Weapon ? 1 : (o.Unlimited ? 99 : Mathf.Max(1, o.remainingQuantity));
        SellableEntry s = PickedSellable();
        return s != null ? Mathf.Max(1, s.count) : 1;
    }

    private static int Gold => SaveManager.Instance != null ? SaveManager.Instance.data.totalGold : 0;

    /// <summary>Terazideki islemi yapar: alimda adet kadar TryBuy, satista TrySell.</summary>
    public void Deal()
    {
        ShopOffer offer = PickedOffer();
        SellableEntry sell = PickedSellable();
        if (offer != null)
        {
            string name = OfferName(offer);
            int bought = 0;
            string message = string.Empty;
            for (int i = 0; i < quantity; i++)
            {
                if (!ShopDayService.TryBuy(offer.slotId, out message)) break;
                bought++;
            }
            // UI-03: sonuc yalniz gercek islemden; basari altin, red kizil.
            lastMessage = bought > 0
                ? "<color=" + AtelierKit.Hex(AtelierKit.Good) + ">✓ " + name + (bought > 1 ? " ×" + bought : string.Empty)
                  + (offer.kind == ShopOfferKind.Weapon ? " silah rafına asıldı." : " heybene girdi.") + "</color>  Kesende " + AtelierKit.Amount(Gold) + " altın."
                : "<color=" + AtelierKit.Hex(AtelierKit.Crimson) + ">" + message + "</color>";
            TempoFrame dealFrame = bought > 0 && dealButton != null ? dealButton.GetComponent<TempoFrame>() : null;
            if (dealFrame != null) UIFractureDirector.Play(dealFrame, FractureLevel.Interaction);
            if (bought > 0) ClearPick();
        }
        else if (sell != null)
        {
            bool ok = ShopDayService.TrySell(sell.info.itemId, quantity, out string message);
            lastMessage = "<color=" + AtelierKit.Hex(ok ? AtelierKit.Good : AtelierKit.Crimson) + ">" + message + "</color>";
            if (ok) ClearPick();
        }
        RefreshUI();
    }

    private static string OfferName(ShopOffer o)
    {
        if (o.kind == ShopOfferKind.Weapon)
        {
            WeaponSO w = ShopDayService.FindWeapon(o.weaponName);
            return w != null ? w.DisplayName : o.weaponName;
        }
        return ItemDatabaseSO.GetInfo(o.itemId).displayName;
    }

    /// <summary>UI-03 P5/P6: ItemSO.icon / p5 kimlik dosyasi / WeaponSO ikonu; yoksa null (satir bas harf yer tutucusu cizer).</summary>
    private static Sprite OfferIcon(ShopOffer o)
    {
        if (o.kind == ShopOfferKind.Weapon) { WeaponSO w = ShopDayService.FindWeapon(o.weaponName); return UIModelPreview.WeaponThumbnail(w); } // P26 ikonu; yoksa 3B yedek
        return UIIconCatalog.Item(ItemDatabaseSO.Find(o.itemId));
    }

    private static Color OfferColor(ShopOffer o) =>
        o.kind == ShopOfferKind.Weapon ? AtelierKit.VioletSoft : AtelierKit.ItemColor(ItemDatabaseSO.GetInfo(o.itemId).rarity);

    // ═══════════ yenileme ═══════════

    public void RefreshUI()
    {
        if (!layoutBuilt || SaveManager.Instance == null)
            return;

        int gold = Gold;
        ShopOffer offer = PickedOffer();
        SellableEntry sell = PickedSellable();
        if (offer == null) pickSlot = null;
        if (sell == null) pickItem = null;
        quantity = Mathf.Clamp(quantity, 1, MaxQuantity());

        RebuildStock(gold);
        RebuildBag();
        stockBox.gameObject.SetActive(shopTab != 2);
        if (mirrorBox != null) mirrorBox.gameObject.SetActive(shopTab != 1);
        bagBox.gameObject.SetActive(shopTab == 2);
        shell.Gold.text = AtelierKit.Purse(gold);
        RefreshShowcase(offer, sell);

        // Terazi durumu
        int cost = 0, shortBy = 0, gain = 0;
        string label = "Bir şey seç";
        bool can = false;
        string info = string.Empty;
        if (offer != null)
        {
            cost = offer.unitPrice * quantity;
            shortBy = Mathf.Max(0, cost - gold);
            if (offer.SoldOut)
            {
                label = offer.kind == ShopOfferKind.Weapon ? "Sende var" : "Tükendi";
                info = "<color=" + AtelierKit.Hex(AtelierKit.Dim) + ">Bu mal bugün kalmadı.</color>";
            }
            else if (shortBy > 0)
            {
                label = AtelierKit.Amount(shortBy) + " altın eksik";
                info = "<color=" + AtelierKit.Hex(AtelierKit.Crimson) + ">Terazi denk gelmiyor: bedel " + AtelierKit.Amount(cost) + ", kesende " + AtelierKit.Amount(gold) + ".</color>";
            }
            else
            {
                label = "Satın al  ·  " + AtelierKit.Amount(cost);
                can = true;
                info = "<color=" + AtelierKit.Hex(AtelierKit.Dim) + ">Terazi denk: " + AtelierKit.Amount(cost) + " altın karşılığı " + OfferName(offer) + ".</color>";
            }
        }
        else if (sell != null)
        {
            gain = sell.unitPrice * quantity;
            label = "Sat  ·  +" + AtelierKit.Amount(gain);
            can = true;
            info = "<color=" + AtelierKit.Hex(AtelierKit.Dim) + ">Tüccar " + AtelierKit.Amount(gain) + " altın koydu; terazi denk.</color>";
        }

        messageText.text = string.IsNullOrEmpty(lastMessage) ? info : lastMessage;
        // UI-03C: islemden sonra kalacak bakiye ayri ve buyuk; dusuk butcede eksi (kizil), secim yokken yalniz kese.
        balance.Set(gold, offer != null && !offer.SoldOut ? gold - cost : sell != null ? gold + gain : gold,
            offer != null && !offer.SoldOut ? "Alımdan sonra" : sell != null ? "Satıştan sonra" : "Bir mal seç");
        dealText.text = label;
        dealButton.interactable = can;
        int max = MaxQuantity();
        quantityRow.SetActive((offer != null || sell != null) && max > 1 && !(offer != null && offer.SoldOut));
        quantityText.text = quantity + " / " + max;
        quantityMinus.interactable = quantity > 1;
        quantityPlus.interactable = quantity < max;

        // UI-03C P23: sanat ±8° icin dogrulandi; prosedurel terazi 14°'ye kadar egilir.
        tiltTarget = offer != null && shortBy > 0 && !offer.SoldOut ? Mathf.Min(ScaleArt ? 8f : 14f, 4f + 10f * shortBy / Mathf.Max(1f, cost)) : 0f;
        DrawLoads(offer, sell, gold, cost, shortBy, gain);
        RefreshIdentity(offer);
        RefreshCrackedMirror();
    }

    /// <summary>
    /// Silah teklifi secilince malin kimligi (mor dolgu) ve elindeki silah (camgobegi kenar) ust uste; secim yokken yalniz elindeki.
    /// Kutu hep acik kalir: secimle acilip kapansa tiklanan stok listesi kayardi.
    /// </summary>
    private void RefreshIdentity(ShopOffer offer)
    {
        PlayerCombat combat = FindAnyObjectByType<PlayerCombat>();
        WeaponSO held = combat != null ? combat.currentWeapon : null;
        WeaponSO weapon = offer != null && offer.kind == ShopOfferKind.Weapon ? ShopDayService.FindWeapon(offer.weaponName) : null;
        // UI-03B: secili ve kusanilmis ayri adla; malzeme sekmesinde kutu gizli. UI-03C: secim altin, kusanilmis camgobegi (konsept).
        if (shopTab != 1) { identityBox.Hide(); return; }
        if (weapon != null)
            identityBox.ShowCompare(weapon, "seçili: " + weapon.DisplayName, AtelierKit.Gold,
                held, held != null ? "kuşanılmış: " + held.DisplayName : null, AtelierKit.Cyan, false);
        else if (held != null)
            identityBox.ShowCompare(held, "kuşanılmış: " + held.DisplayName, AtelierKit.Cyan, null, null, default, false);
        else
            identityBox.Hide();
    }

    private void Update()
    {
        if (!isOpen || beam == null) return;
        tilt = Mathf.Lerp(tilt, tiltTarget, 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime));
        beam.localEulerAngles = new Vector3(0f, 0f, -tilt);              // sag kefe asagi = saat yonu
        leftPan.localEulerAngles = rightPan.localEulerAngles = new Vector3(0f, 0f, tilt); // kefeler dik asili kalir
        needle.color = Mathf.Abs(tiltTarget) > 0.01f ? AtelierKit.Crimson : AtelierKit.Good;
    }

    private void RebuildStock(int gold)
    {
        AtelierKit.Clear(stockBox);
        AtelierKit.Heading(stockBox, (shopTab == 1 ? "Silah Rafı" : "Tezgâh") + "  <size=72%><color=" + AtelierKit.Hex(AtelierKit.Dim) + ">Gün " + ShopDayService.CurrentDayNumber + "</color></size>", 23f);
        if (!ShopDayService.MerchantRestocked)
            AtelierKit.Text(stockBox, "Tüccar yeni mal getirmedi.", 14f, AtelierKit.Crimson);

        List<ShopOffer> offers = ShopDayService.GetOffers();
        if (shopTab == 1)
        {
            AddLayer(offers, ShopLayer.Weapon, null, gold);
            return;
        }
        AddLayer(offers, ShopLayer.Base, "Her gün", gold);
        AddLayer(offers, ShopLayer.Daily, "Bugün", gold);
        AddLayer(offers, ShopLayer.Special, "Özel", gold);
    }

    private void AddLayer(List<ShopOffer> offers, ShopLayer layer, string title, int gold)
    {
        bool any = false;
        foreach (ShopOffer o in offers)
        {
            if (o.layer != layer) continue;
            if (!any && title != null) AtelierKit.Text(stockBox, title, 16f, TempoUITheme.Gold);
            any = true;
            string qty = o.kind == ShopOfferKind.Weapon
                ? (o.SoldOut ? "sende var" : "silah")
                : o.Unlimited ? "sınırsız" : o.SoldOut ? "tükendi" : o.remainingQuantity + " adet";
            string price = o.SoldOut ? string.Empty : "<color=" + AtelierKit.Hex(gold >= o.unitPrice ? AtelierKit.Gold : AtelierKit.Crimson) + ">" + o.unitPrice + " altın</color> · ";
            string slot = o.slotId;
            Button chip = AtelierKit.Chip(stockBox, OfferName(o), price + qty, OfferColor(o), slot == pickSlot, !o.SoldOut, () => PickOffer(slot),
                OfferIcon(o), TempoWidgets.Initials(OfferName(o)));
            if (o.kind == ShopOfferKind.Weapon)
            {
                WeaponSO w = ShopDayService.FindWeapon(o.weaponName);
                if (w != null && w == EquippedWeapon()) AtelierKit.Badge(chip, "Kuşanılmış", AtelierKit.Cyan);
                else if (slot == pickSlot) AtelierKit.Badge(chip, "Seçili", AtelierKit.Gold);
                else if (o.SoldOut) AtelierKit.Badge(chip, "Sende", AtelierKit.Dim);
            }
            else if (slot == pickSlot) AtelierKit.Badge(chip, "Seçili", AtelierKit.Gold);
        }
        if (!any && layer == ShopLayer.Special)
        {
            AtelierKit.Text(stockBox, title, 15f, TempoUITheme.Gold);
            AtelierKit.Text(stockBox, "Bugün özel bir mal yok.", 14f, AtelierKit.Dim);
        }
    }

    private static WeaponSO EquippedWeapon()
    {
        PlayerCombat combat = FindAnyObjectByType<PlayerCombat>();
        return combat != null ? combat.currentWeapon : null;
    }

    /// <summary>Vitrin: secilen malin buyuk ikonu ya da 3B silahi; ayrinti basligi ayni secimden.</summary>
    private void RefreshShowcase(ShopOffer offer, SellableEntry sell)
    {
        WeaponSO weapon = offer != null && offer.kind == ShopOfferKind.Weapon ? ShopDayService.FindWeapon(offer.weaponName) : null;
        bool weaponTab = shopTab == 1;
        WeaponSO shown = weapon != null ? weapon : weaponTab ? EquippedWeapon() : null;
        weaponPreview.gameObject.SetActive(shown != null);
        weaponPreview.SetRim(weapon != null ? TempoUITheme.GoldBright : TempoUITheme.Cyan); // secili aday altin, kusanilmis camgobegi
        if (shown != null) weaponPreview.Show(UIPreviewSources.Weapon(shown));

        string title, sub;
        Sprite icon = null;
        if (offer != null)
        {
            title = OfferName(offer);
            if (offer.kind == ShopOfferKind.Weapon)
                sub = weapon != null ? WeaponRarityRules.GetDisplayName(WeaponProgressionService.GetWeaponRarity(weapon)) + " · seçili aday" : "Silah";
            else
            {
                ItemInfo info = ItemDatabaseSO.GetInfo(offer.itemId);
                sub = info.rarity + " · " + (offer.Unlimited ? "sınırsız stok" : offer.remainingQuantity + " kaldı");
                icon = OfferIcon(offer);
            }
        }
        else if (sell != null)
        {
            title = sell.info.displayName;
            sub = "Heybende ×" + sell.count;
            icon = UIIconCatalog.Item(ItemDatabaseSO.Find(sell.info.itemId));
        }
        else
        {
            title = weaponTab ? (shown != null ? shown.DisplayName : "Silah rafı") : shopTab == 2 ? "Heybeden sat" : "Tezgâh";
            sub = weaponTab ? (shown != null ? "kuşanılmış · rafta bir silaha dokun" : "rafta bir silaha dokun") : "listeden bir mal seç";
        }
        showIcon.gameObject.SetActive(icon != null && shown == null);
        if (shelf != null) shelf.SetActive(icon != null && shown == null);
        bool counter = shelf != null && shelf.activeSelf;
        if (plinth != null) plinth.SetActive(!counter);
        if (merchant != null) merchant.SetCounter(counter);
        if (icon != null) showIcon.sprite = icon;
        showName.text = title;
        showSub.text = sub;
        detailTitle.text = title;
        detailSub.text = sub;
        if (!string.IsNullOrEmpty(weaponPreview.Status) && shown != null) showSub.text = sub + "\n<size=80%>" + weaponPreview.Status + "</size>";
    }

    private void RebuildBag()
    {
        AtelierKit.Clear(bagBox);
        AtelierKit.Heading(bagBox, "Heyben", 23f);
        List<SellableEntry> items = ShopDayService.GetSellableItems();
        if (items.Count == 0)
        {
            AtelierKit.Text(bagBox, "Satılacak eşyan yok.", 14f, AtelierKit.Dim);
            return;
        }
        foreach (SellableEntry e in items)
        {
            string id = e.info.itemId;
            AtelierKit.Chip(bagBox, e.info.displayName + "  ×" + e.count, "tüccar " + e.unitPrice + " altın verir",
                AtelierKit.ItemColor(e.info.rarity), id == pickItem, true, () => PickSellable(id),
                UIIconCatalog.Item(ItemDatabaseSO.Find(id)), TempoWidgets.Initials(e.info.displayName));
        }
    }

    // ═══════════ terazi cizimi ═══════════

    private void DrawLoads(ShopOffer offer, SellableEntry sell, int gold, int cost, int shortBy, int gain)
    {
        AtelierKit.Clear(leftLoad);
        AtelierKit.Clear(rightLoad);
        AtelierKit.Clear(marks);
        if (offer != null)
        {
            int paid = Mathf.Min(cost, gold);
            if (paid > 0 && !offer.SoldOut) Coins(leftLoad, paid);
            Goods(rightLoad, OfferName(offer) + (quantity > 1 ? " ×" + quantity : string.Empty), OfferColor(offer), OfferIcon(offer), offer.kind == ShopOfferKind.Weapon);
            if (shortBy > 0 && !offer.SoldOut)
                AtelierKit.Label(marks, RightPanX, 312f, "−" + shortBy, 17f, AtelierKit.Crimson, 0, true);
        }
        else if (sell != null)
        {
            Goods(leftLoad, sell.info.displayName + (quantity > 1 ? " ×" + quantity : string.Empty), AtelierKit.ItemColor(sell.info.rarity), UIIconCatalog.Item(ItemDatabaseSO.Find(sell.info.itemId)), false);
            Coins(rightLoad, gain);
        }
        else
        {
            AtelierKit.Label(marks, PivotX, 330f, "Tezgâhtan ya da heybenden bir şey seç", 15f, AtelierKit.Dim);
        }
    }

    /// <summary>Kefedeki altin yiginlari; kefe dugumune gore (0,0) asili nokta, tas 144 birim asagida.</summary>
    private static void Coins(RectTransform pan, int amount)
    {
        Sprite pile = UIScreenArt.Get("p23_gold");
        if (pile != null)
        {
            // P23 altin sunumu: miktar arttikca yigin buyur (gercek fiyat/kazanc).
            float w = Mathf.Lerp(70f, 120f, Mathf.Clamp01(amount / 600f));
            Image g = UIScreenArt.LayerByWidth(pan, "p23_gold", w, Color.white, "GoldPile");
            g.rectTransform.anchoredPosition = new Vector2(0f, -128f);
            AtelierKit.Label(pan, 0f, 92f, AtelierKit.Amount(amount) + " altın", 18f, AtelierKit.Gold, 0, true);
            return;
        }
        int stacks = Mathf.Clamp(Mathf.CeilToInt(amount / 120f), 1, 5);
        int per = Mathf.Clamp(Mathf.CeilToInt(amount / 40f / stacks), 1, 9);
        for (int s = 0; s < stacks; s++)
            for (int i = 0; i < per; i++)
            {
                float cx = -40f + s * 20f, cy = 140f - i * 5f;
                AtelierKit.Ellipse(pan, cx, cy, 12f, 5f, AtelierKit.GoldDark, "CoinEdge");
                AtelierKit.Ellipse(pan, cx, cy - 0.8f, 11f, 4f, AtelierKit.Gold, "Coin");
            }
        AtelierKit.Label(pan, 0f, 92f, amount + " altın", 18f, AtelierKit.Gold, 0, true);
    }

    /// <summary>Kefedeki mal: gercek esya ikonu ya da silahin kalici ikonu (P26).</summary>
    private static void Goods(RectTransform pan, string name, Color color, Sprite icon, bool weapon)
    {
        if (icon != null)
        {
            float size = weapon ? 128f : 88f;
            Image img = TempoCanvasFactory.Image(pan, "Goods", icon, Color.white);
            img.preserveAspect = true; img.raycastTarget = false;
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.rectTransform.anchoredPosition = new Vector2(0f, weapon ? -104f : -108f);
            if (weapon && WeaponIconArt.Glow(img, color) == null) UIAura.Behind(img, color); // hale yalniz 3B yedek resimde
        }
        else AtelierKit.Diamond(pan, 0f, 126f, 26f, color, "Goods");
        AtelierKit.Label(pan, 0f, weapon ? 30f : 48f, name, 17f, AtelierKit.Fore, 0, true, TempoUITheme.FontRole.Body, 300f);
    }

    // ═══════════ kurulum ═══════════

    private void EnsureRuntimeLayout()
    {
        if (layoutBuilt) return;
        if (cachedCanvas == null) cachedCanvas = GetComponentInParent<Canvas>();
        ModalUIRuntimeUtility.Stretch(GetComponent<RectTransform>());

        shell = AtelierKit.BuildShell(transform, cachedCanvas, "Dükkân", CloseShop, StageSize, AtelierColumns.SceneListDetail);
        RectTransform aside = shell.Aside, overlay = shell.Overlay;
        origin = shell.Stage.Origin;
        tabs = AtelierKit.Tabs(shell, new[] { "Malzemeler", "Silahlar", "Sat" });
        tabs.OnChanged += i => { if (i == shopTab) return; shopTab = i; ClearPick(); lastMessage = string.Empty; RefreshUI(); };

        // Sahne: ustte vitrin, altta kantar (konseptteki satici gorselinin yeri; terazi alisverisin dengesini gosterir).
        // UI-03C-R: vitrin ve kantar tek tezgah: vitrin kaidesi kantar direginin ustune biner (bantlar ust uste), ikisinin
        // arkasinda ortak altin isik havuzu, altinda ortak zemin golgesi. Tuccar (P30) vitrinin arkasinda durur.
        var pad = (RectTransform)shell.Scene.Find("StagePad");
        pad.anchorMax = new Vector2(1f, 0.48f);
        var vitrin = TempoCanvasFactory.Rect("Vitrin", shell.Scene);
        vitrin.anchorMin = new Vector2(0f, 0.41f); vitrin.anchorMax = Vector2.one;
        vitrin.offsetMin = Vector2.zero; vitrin.offsetMax = new Vector2(-10f, 0f);
        OranUyumu.HeightCap(vitrin, 556f); // UI-07: uzun oranda tuccar ve mal tezgahtan kopmaz
        AtelierKit.Atmosphere(shell, "shop");
        if (shell.Wash != null) shell.Wash.color = TempoUITheme.WithAlpha(TempoUITheme.Hex(0x8A5A1E), 0.30f);
        UIGradients.Layer(vitrin, "Beam", UIGradients.Beam, new Vector2(0.06f, 0.02f), new Vector2(0.94f, 1.02f), TempoUITheme.WithAlpha(TempoUITheme.Hex(0xE8B64C), 0.26f));
        var pool = TempoCanvasFactory.Image(shell.Scene, "LightPool", TempoUITheme.SoftGlow, TempoUITheme.WithAlpha(TempoUITheme.Hex(0xE8B64C), 0.16f));
        pool.raycastTarget = false;
        pool.rectTransform.anchorMin = new Vector2(-0.1f, 0.18f); pool.rectTransform.anchorMax = new Vector2(1.1f, 1.02f);
        pool.rectTransform.offsetMin = pool.rectTransform.offsetMax = Vector2.zero;
        pool.transform.SetSiblingIndex(0); // kantar ve vitrinin arkasi
        var floor = TempoCanvasFactory.Image(shell.Scene, "FloorShadow", AtelierKit.Circle, new Color(0f, 0f, 0f, 0.55f));
        floor.raycastTarget = false;
        floor.rectTransform.anchorMin = new Vector2(0.08f, 0.005f); floor.rectTransform.anchorMax = new Vector2(0.92f, 0.10f);
        floor.rectTransform.offsetMin = floor.rectTransform.offsetMax = Vector2.zero;
        floor.transform.SetSiblingIndex(1); // isigin ustu, kantarin arkasi
        // UI-03E P30: tuccar tezgahin arkasinda, sahnenin solunda; basi ad bandinin yaninda, kolu tezgahin ustunde. Mal ve adi
        // onun elinin uzandigi saga kayar: uc oge (tuccar, mal, kantar) tek alisveris sahnesi olur.
        merchant = AtelierMerchant.Create(vitrin, new Vector2(-246f, -2f), 276f);
        // UI-03C P23: vitrin kaidesi, raf ve tas mumluk (ayri parcalar; vitrin icerigi oyun katmaninda).
        shelf = UIScreenArt.LayerByWidth(vitrin, "p23_shelf", 560f, Color.white, "Shelf")?.gameObject;
        if (shelf != null)
        {
            // UI-03C-R2: malzeme tezgahta, silah ortulu kaidede; iki masa ust uste cizilmez (kalabalik ve odaksizdi).
            var sr = (RectTransform)shelf.transform;
            sr.anchorMin = sr.anchorMax = sr.pivot = new Vector2(0.5f, 0f);
            sr.anchoredPosition = new Vector2(0f, 14f);
        }
        if (merchant != null) merchant.RestArmOn(shelf != null ? (RectTransform)shelf.transform : null);
        Image plinthArt = UIScreenArt.LayerByWidth(vitrin, "p23_plinth", 470f, Color.white, "Plinth");
        if (plinthArt != null)
        {
            plinth = plinthArt.gameObject;
            var pr = plinthArt.rectTransform;
            pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0f);
            pr.pivot = new Vector2(0.5f, 0f);
            pr.anchoredPosition = new Vector2(0f, 10f);
        }
        Image candles = UIScreenArt.LayerByWidth(shell.Scene, "p23_candles", 150f, Color.white, "Candles");
        if (candles != null)
        {
            var cr = candles.rectTransform;
            cr.anchorMin = cr.anchorMax = cr.pivot = Vector2.zero;
            cr.anchoredPosition = new Vector2(6f, 6f);
        }
        weaponPreview = UIModelPreview.Create(vitrin, "WeaponPreview");
        // UI-03C-R2: silah dikey durunca kaide ile ad arasina sikisip igneye donuyordu. Sergide uzerinde egik yatar: ad bandinin
        // altinda kalir, boyu sahnenin genisligini kullanir. Salinim ve surukleme kendi ekseni cevresinde surer.
        var wr = (RectTransform)weaponPreview.transform;
        wr.anchorMin = wr.anchorMax = new Vector2(0.5f, 1f); wr.pivot = new Vector2(0.5f, 0.5f);
        wr.sizeDelta = new Vector2(250f, 620f);
        wr.anchoredPosition = new Vector2(0f, -206f);
        wr.localRotation = Quaternion.Euler(0f, 0f, -70f);
        weaponPreview.SetRim(TempoUITheme.Cyan);
        showIcon = TempoCanvasFactory.Image(vitrin, "ShowIcon", null, Color.white);
        showIcon.preserveAspect = true;
        TempoCanvasFactory.Anchor(showIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(merchant != null ? 160f : 0f, 66f), new Vector2(206f, 206f));
        float titleX = merchant != null ? 192f : 0f, titleW = merchant != null ? 356f : 720f;
        showName = TempoCanvasFactory.Text(vitrin, string.Empty, TempoUITheme.FontRole.Title, 42f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "ShowName");
        // UI-03C-R: ad ve alt satir vitrinin ustunde (kantar diregine binmez).
        TempoCanvasFactory.Anchor(showName.rectTransform, new Vector2(0.5f, 1f), new Vector2(titleX, -8f), new Vector2(titleW, 52f));
        showName.enableAutoSizing = true; showName.fontSizeMin = 22f; showName.fontSizeMax = 42f;
        showName.textWrappingMode = TextWrappingModes.NoWrap;
        showSub = TempoCanvasFactory.Text(vitrin, string.Empty, TempoUITheme.FontRole.Text, 19f, TempoUITheme.Hex(0xC9C3D6), TextAlignmentOptions.Top, "ShowSub");
        TempoCanvasFactory.Anchor(showSub.rectTransform, new Vector2(0.5f, 1f), new Vector2(titleX, -62f), new Vector2(titleW, 30f));

        bool art = ScaleArt;
        if (art)
        {
            // P23: sabit direk ve mil ayni eksende; iki kol kirisle doner, kefeler dunya acisinda dik kalir (Update).
            ArtPart(origin, "p23_post", new Vector2(PivotX, PivotY));
            beam = AtelierKit.Node(origin, "Beam", PivotX, PivotY);
            ArtPart(beam, "p23_arm_left", Vector2.zero);
            ArtPart(beam, "p23_arm_right", Vector2.zero);
            needle = AtelierKit.Rect(beam, -2f, -48f, 4f, 44f, AtelierKit.Good, "Needle");
            needle.enabled = false; // denge P23'te kollarin acisiyla okunur
        }
        else
        {
            // Direk, taban, mil
            AtelierKit.Rect(origin, 300f, 338f, 40f, 14f, AtelierKit.Shadow, "Base");
            AtelierKit.Rect(origin, PivotX - 4f, 70f, 8f, 270f, AtelierKit.Shadow, "Pillar");
            beam = AtelierKit.Node(origin, "Beam", PivotX, PivotY);
            AtelierKit.Rect(beam, -212f, -4f, 424f, 8f, TempoUITheme.Hex(0x3B3648), "Bar");
            needle = AtelierKit.Rect(beam, -2f, -48f, 4f, 44f, AtelierKit.Good, "Needle");
            AtelierKit.Ellipse(origin, PivotX, PivotY, 9f, 9f, AtelierKit.VioletSoft, "Pivot");
        }
        leftPan = Pan(beam, LeftPanX - PivotX, "Kesen", art);
        rightPan = Pan(beam, RightPanX - PivotX, "Tezgâh", art);
        leftLoad = AtelierKit.Node(leftPan, "Load", 0f, 0f);
        rightLoad = AtelierKit.Node(rightPan, "Load", 0f, 0f);
        if (art)
        {
            // Kol ucu kancasi (45,107)/(299,107): mil hizasindan 33 px asagi; icerik askidan 279 px asagi (bizde 140 birimde cizilir).
            leftPan.anchoredPosition += new Vector2(0f, -33f * ArtScale);
            rightPan.anchoredPosition += new Vector2(0f, -33f * ArtScale);
            leftLoad.anchoredPosition = rightLoad.anchoredPosition = new Vector2(0f, -(279f * ArtScale - 140f));
            ArtPart(origin, "p23_pivot", new Vector2(PivotX, PivotY)); // en ondeki mil basi
        }
        marks = AtelierKit.Node(origin, "Marks", 0f, 0f);

        // Yan sutun: islem kutusu en ustte (liste uzayinca dugme asagida kaybolmasin)
        RectTransform deal = AtelierKit.Box(aside, null, out _);
        detailTitle = AtelierKit.Text(deal, string.Empty, 32f, TempoUITheme.Ivory, false);
        detailTitle.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title);
        detailTitle.alignment = TextAlignmentOptions.Center;
        detailSub = AtelierKit.Text(deal, string.Empty, 16f, AtelierKit.Dim);
        detailSub.alignment = TextAlignmentOptions.Center;
        AtelierKit.Rule(deal);
        identityBox = WeaponIdentityBox.Create(aside);
        stockBox = AtelierKit.Box(shell.List, null, out _);
        bagBox = AtelierKit.Box(shell.List, null, out _);
        AtelierKit.Stepper(deal, "Adet", () => ChangeQuantity(-1), () => ChangeQuantity(1), out quantityText, out quantityMinus, out quantityPlus, out quantityRow);
        messageText = AtelierKit.Text(deal, string.Empty, 16f, AtelierKit.Fore);
        balance = AtelierBalance.Create(deal);
        dealButton = AtelierKit.Act(deal, "Bir şey seç", Deal, out dealText);

        RectTransform mirror = AtelierKit.Box(aside, "Çatlak Ayna", out _);
        mirrorBox = mirror;
        mirrorInfoText = AtelierKit.Text(mirror, string.Empty, 14f, AtelierKit.Fore);
        mirrorButton = AtelierKit.SecondaryAct(mirror, "Aynayı kır", OnCrackedMirrorClicked, out mirrorButtonText);

        ModalUIRuntimeUtility.HideSceneLeftovers(overlay);
        layoutBuilt = true;
    }

    /// <summary>Kefe: iki zincir, tas ve adi. Dugumun (0,0) noktasi kirisin ucu; kefe kirisle birlikte doner, Update dik tutar.</summary>
    /// <summary>P23 parcasi: kaynak pivotuyla (Entegrasyon.json) verilen stage noktasina, 0,6 olcekte.</summary>
    private static Image ArtPart(RectTransform parent, string key, Vector2 stagePos)
    {
        Sprite sp = UIScreenArt.Get(key);
        if (sp == null) return null;
        Image img = UIScreenArt.Layer(parent, key, sp.rect.size * ArtScale, Color.white);
        var rt = img.rectTransform;
        rt.pivot = key == "p23_post" ? new Vector2(0.5f, 0.8909f) : key == "p23_arm_left" ? new Vector2(0.9535f, 0.5f)
            : key == "p23_arm_right" ? new Vector2(0.0465f, 0.5f) : key == "p23_pan" ? new Vector2(0.4967f, 0.9444f)
            : key == "p23_pivot" ? new Vector2(76f / 152f, 1f - 88f / 176f) : new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(stagePos.x, -stagePos.y);
        return img;
    }

    private static RectTransform Pan(RectTransform beamNode, float x, string label, bool art)
    {
        RectTransform pan = AtelierKit.Node(beamNode, label + "Pan", x, 0f);
        if (art)
        {
            ArtPart(pan, "p23_pan", Vector2.zero);
            Image glint = UIScreenArt.LayerByWidth(pan, "p23_pan_glint", 256f * ArtScale, TempoUITheme.WithAlpha(TempoUITheme.GoldBright, 0.35f), "Glint");
            if (glint != null) glint.rectTransform.anchoredPosition = new Vector2(0f, -315f * ArtScale);
            return pan;
        }
        Color chain = TempoUITheme.Hex(0x4A4558);
        AtelierKit.Line(pan, 0f, 0f, -72f, 146f, 1.5f, chain, "Chain");
        AtelierKit.Line(pan, 0f, 0f, 72f, 146f, 1.5f, chain, "Chain");
        AtelierKit.Ellipse(pan, 0f, 150f, 88f, 12f, TempoUITheme.Hex(0x4A4558), "PanRim");
        AtelierKit.Ellipse(pan, 0f, 151f, 86f, 10f, TempoUITheme.Hex(0x24202F), "PanBowl");
        AtelierKit.Label(pan, 0f, 196f, label, 14f, AtelierKit.Dim);
        return pan;
    }

    // ═══════════ Catlak Ayna (form degisimi, Docs/design/form-sistemi.md) ═══════════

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
            : $"{formName} -> {targetName}. T3 düğümlerin iade edilir.  <color={(canSwap ? "#FFD700" : "#FF6666")}>[{cost} altın]</color>";
        if (!string.IsNullOrEmpty(mirrorLastMessage))
            text += $"\n<color=#C4C4C4>{mirrorLastMessage}</color>";
        mirrorInfoText.text = text;

        mirrorButton.interactable = canSwap;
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
}
