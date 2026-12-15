using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Demirci: kirik hat (yol haritasi asama 4, kullanici secimi 2026-12-02). Silah ikiye ayrilmis durur; parcalar arasindaki
/// bosluk tutmama ihtimalidir (yuzdesi altinda yazar). Her Tavlama Tasi boslugu daraltir; parcalar degince basari kesindir.
/// "Dov" cekici indirir: tutarsa iki parca kaynar, tutmazsa ne gittigi kirigin altinda yazar. Iki hat: Seviye (nadirlik
/// tavanina kadar) ve Uyandirma (nadirlik yukseltir; kirik daha derin, altin rengi). Efsanevi ve ustunde yemin secilir; secili
/// yemin kilicin yuzune kazinir. Kurallar WeaponProgressionService'tedir.
/// </summary>
public class BlacksmithUI : MonoBehaviour
{
    [Header("Silahlar")]
    public WeaponDatabase weaponDatabase;

    private const string ModalId = "blacksmith";
    private static readonly Vector2 StageSize = new Vector2(640f, 250f); // UI-03B: kirik hat sahnenin alt bandinda; ust bant 3B silah
    private const float StageLift = 110f;
    // UI-03C-R: P22 sahnesi varken 2B kirik kilic cizilmez (3B silah ayni isi gorur); yalniz olcu ve olasilik bandi kalir.
    private static readonly Vector2 GaugeStageSize = new Vector2(640f, 122f);
    private const float GaugeLift = 212f;
    private const float BladeY = 170f, Mid = 360f, MaxGap = 150f;

    private WeaponSO selectedWeapon;
    private Canvas cachedCanvas;
    private bool layoutBuilt;
    private bool isOpen;
    private bool striking;

    // Secili silah icin taahhut edilen tavlama tasi; silah degisince ya da islemden sonra sifirlanir.
    private int committedStones;
    private string committedStonesWeapon = string.Empty;
    private string resultMessage = string.Empty;

    private RectTransform origin, drawing, leftPart, rightPart;
    private RectTransform listBox, costBox, oathBox;
    private WeaponIdentityBox identityBox;
    private TextMeshProUGUI messageText, strikeText, stoneValue;
    private AtelierBalance balance;
    private Button strikeButton, stoneMinus, stonePlus;
    private GameObject stoneRow;
    // UI-03B (konsept 07/08/09): sekmeler Dov / Uyandir / Yemin; liste | 3B silah + kirik hat | ayrinti.
    private AtelierShell shell;
    private TempoWidgets.Tabs tabs;
    private int smithTab; // 0 Dov, 1 Uyandir, 2 Yemin
    private bool tabByHand;
    private UIModelPreview weaponPreview;
    private AtelierForge forge; // UI-03C P22 (sanat yoksa null)
    private RectTransform headBox, actBox;
    private TextMeshProUGUI detailTitle, detailSub, detailStats, chanceText, tabNote;
    public int SmithTab => smithTab;

    /// <summary>Sekmeyi elle secer (kabul ortami ve testler ayni yolu kullanir).</summary>
    public void SelectTab(int tab)
    {
        smithTab = Mathf.Clamp(tab, 0, 2);
        tabByHand = true;
        if (tabs != null && tabs.Index != smithTab) tabs.Select(smithTab);
        RefreshAll();
    }

    public bool IsOpen => isOpen;
    public WeaponSO SelectedWeapon => selectedWeapon;
    /// <summary>Silah Kimligi kutusu (simdiki seviye ve dovulurse varilacak seviye).</summary>
    public WeaponIdentityBox IdentityBox => identityBox;
    public int CommittedStones => committedStones;
    public string ResultMessage => resultMessage;
    /// <summary>Cizilen kirik genisligi (birim; 0 = parcalar degiyor).</summary>
    public float GapWidth { get; private set; }
    /// <summary>UI-03C-R kabul: P22 sahnesi (sanat yoksa null).</summary>
    public AtelierForge Forge => forge;

    private void Awake()
    {
        cachedCanvas = GetComponent<Canvas>();
        if (cachedCanvas == null) cachedCanvas = GetComponentInParent<Canvas>();
    }

    private void OnEnable()
    {
        EnsureRuntimeLayout();
        RefreshAll();
    }

    // Sahne degisirse ya da nesne baska yoldan kapanirsa da kilit ve Esc kaydi kalmaz.
    private void OnDisable()
    {
        isOpen = false;
        striking = false;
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
        EscapeRouter.Push(this, CloseBlacksmith);
        HubInteractable.HideAllPrompts();
        resultMessage = string.Empty;
        tabByHand = false;
        if (selectedWeapon == null || !IsOwned(selectedWeapon)) selectedWeapon = FirstOwned();
        RefreshAll();
    }

    public void CloseBlacksmith()
    {
        gameObject.SetActive(false); // OnDisable kilidi ve Esc kaydini birakir
        AtelierKit.SetPlayerMovement(true);
        HubInteractable.ShowAllPrompts();
    }

    private List<WeaponSO> OwnedWeapons()
    {
        List<WeaponSO> list = new List<WeaponSO>();
        if (weaponDatabase == null || SaveManager.Instance == null) return list;
        foreach (WeaponSO w in weaponDatabase.weapons)
            if (w != null && SaveManager.Instance.IsWeaponUnlocked(w)) list.Add(w);
        return list;
    }

    private bool IsOwned(WeaponSO w) => OwnedWeapons().Contains(w);
    private WeaponSO FirstOwned() { List<WeaponSO> l = OwnedWeapons(); return l.Count > 0 ? l[0] : null; }

    // ═══════════ eylemler (test ve dugmeler ayni yolu kullanir) ═══════════

    public void SelectWeapon(WeaponSO weapon)
    {
        if (striking || weapon == null) return;
        selectedWeapon = weapon;
        resultMessage = string.Empty;
        if (smithTab != 2) tabByHand = false; // Dov/Uyandir sekmesi silahin gercek sonraki adimina gore acilir
        RefreshAll();
    }

    public void ChangeStones(int delta)
    {
        if (striking || selectedWeapon == null) return;
        committedStones = Mathf.Max(0, committedStones + delta);
        resultMessage = string.Empty;
        RefreshAll();
    }

    /// <summary>Cekici indirir: sonuc servis tarafinda bir kez belirlenir, sonra cizim onu oynatir.</summary>
    public void Strike()
    {
        if (striking || selectedWeapon == null || SaveManager.Instance == null) return;
        WeaponUpgradeAttempt attempt = WeaponProgressionService.BuildAttempt(selectedWeapon, committedStones);
        if (attempt.action == WeaponNextAction.Maxed || !attempt.CanAttempt) return;

        float gap = GapWidth;
        WeaponUpgradeResult result = attempt.action == WeaponNextAction.Awaken
            ? WeaponProgressionService.TryAwaken(selectedWeapon, committedStones)
            : WeaponProgressionService.TryUpgrade(selectedWeapon, committedStones);
        if (result.executed) committedStones = 0;
        resultMessage = "<color=" + AtelierKit.Hex(result.succeeded ? AtelierKit.Good : AtelierKit.Crimson) + ">"
            + (result.succeeded ? "Kaynadı. " : "Tutmadı. ") + result.message + "</color>";
        if (!result.executed || !isActiveAndEnabled) { RefreshAll(); return; }
        // UI-03: gercek sonuca bagli ayri geri bildirim: basari altin kirilma isigi, basarisizlik kizil catlak.
        TempoFrame strikeFrame = strikeButton != null ? strikeButton.GetComponent<TempoFrame>() : null;
        if (strikeFrame != null)
            UIFractureDirector.Play(strikeFrame, result.succeeded ? FractureLevel.Event : FractureLevel.Interaction,
                result.succeeded ? FractureFamily.Resonance : FractureFamily.CrystalShatter);
        if (forge != null) forge.Strike(result.succeeded, attempt.action == WeaponNextAction.Awaken);
        StartCoroutine(StrikeRoutine(gap, result.succeeded));
    }

    private IEnumerator StrikeRoutine(float gap, bool ok)
    {
        striking = true;
        strikeButton.interactable = false;
        yield return Slide(0f, gap / 2f, 0.22f);                 // cekic: parcalar birbirine
        if (!ok) yield return Slide(gap / 2f, -32f, 0.2f, 4f);   // tutmadi: geri seker
        float until = Time.unscaledTime + (ok ? 0.25f : 0.45f);
        while (Time.unscaledTime < until) yield return null;
        striking = false;
        RefreshAll();
    }

    private IEnumerator Slide(float from, float to, float seconds, float tiltDeg = 0f)
    {
        float t0 = Time.unscaledTime;
        while (true)
        {
            float k = Mathf.Clamp01((Time.unscaledTime - t0) / seconds);
            float e = 1f - (1f - k) * (1f - k);
            float x = Mathf.Lerp(from, to, e);
            leftPart.anchoredPosition = new Vector2(x, 0f);
            rightPart.anchoredPosition = new Vector2(-x, 0f);
            leftPart.localEulerAngles = new Vector3(0f, 0f, tiltDeg * e);
            rightPart.localEulerAngles = new Vector3(0f, 0f, -tiltDeg * e);
            if (k >= 1f) yield break;
            yield return null;
        }
    }

    public void SelectOath(string oathId)
    {
        if (striking || selectedWeapon == null) return;
        bool ok = WeaponProgressionService.TrySelectOath(selectedWeapon, oathId, out string message);
        resultMessage = "<color=" + AtelierKit.Hex(ok ? AtelierKit.Good : AtelierKit.Crimson) + ">" + message + "</color>";
        RefreshAll();
        // UI-03C-R2: yemin de sahnede yankilanir (onceden yalniz gorunmeyen bir metin degisiyordu).
        if (forge != null && smithTab == 2) forge.Swear(ok, oathId);
    }

    // ═══════════ yenileme ═══════════

    public void RefreshAll()
    {
        if (!layoutBuilt || SaveManager.Instance == null || striking) return;
        RebuildList();

        AtelierKit.Clear(drawing);
        AtelierKit.Clear(leftPart);
        AtelierKit.Clear(rightPart);
        leftPart.anchoredPosition = rightPart.anchoredPosition = Vector2.zero;
        leftPart.localEulerAngles = rightPart.localEulerAngles = Vector3.zero;
        stoneRow.transform.SetParent(transform, false); // bedel kutusu temizlenirken adimlayici silinmesin
        AtelierKit.Clear(costBox);
        AtelierKit.Clear(oathBox);

        if (selectedWeapon == null)
        {
            AtelierKit.Label(drawing, 320f, 170f, "Kuşanabileceğin bir silah yok.", 18f, AtelierKit.Dim);
            stoneRow.SetActive(false);
            oathBox.gameObject.SetActive(false);
            costBox.gameObject.SetActive(false);
            identityBox.Hide();
            weaponPreview.gameObject.SetActive(false);
            detailTitle.text = "Silah yok";
            detailSub.text = detailStats.text = chanceText.text = tabNote.text = string.Empty;
            strikeText.text = "Döv";
            strikeButton.interactable = false;
            balance.gameObject.SetActive(false);
            messageText.text = resultMessage;
            return;
        }

        WeaponSO weapon = selectedWeapon;
        if (committedStonesWeapon != weapon.weaponName) { committedStones = 0; committedStonesWeapon = weapon.weaponName; }
        WeaponUpgradeAttempt attempt = WeaponProgressionService.BuildAttempt(weapon, committedStones);
        if (attempt.stonesCommitted > attempt.stonesOwned)
            attempt = WeaponProgressionService.BuildAttempt(weapon, attempt.stonesOwned);
        committedStones = attempt.stonesCommitted;

        string weaponKey = WeaponKeyResolver.KeyOf(weapon); // K22
        int level = SaveManager.Instance.data.GetWeaponLevel(weaponKey);
        WeaponRarity rarity = WeaponProgressionService.GetWeaponRarity(weaponKey);
        string spec = SaveManager.Instance.data.GetWeaponSpecializationChoice(weaponKey);
        WeaponResolvedStats current = WeaponUpgradeResolver.Resolve(weapon, level, spec);
        bool maxed = attempt.action == WeaponNextAction.Maxed;
        bool awaken = attempt.action == WeaponNextAction.Awaken;

        if (!tabByHand) smithTab = awaken ? 1 : 0;
        if (tabs != null && tabs.Index != smithTab) tabs.Select(smithTab);
        bool oathTab = smithTab == 2;
        // UI-03C: hedef (+1 / nadirlik), sonraki degerler ve olasilik yalniz islemin kendi sekmesinde; Yemin sekmesi ve yanlis
        // sekme yalniz silahin bugununu gosterir (Dov olasiligi, kirik olcusu ve buyume cokgeni orada ilgisiz bilgidir).
        bool actionTab = (smithTab == 0 && !awaken) || (smithTab == 1 && awaken);
        bool actionShown = actionTab && !maxed;
        bool actionHere = actionShown;

        int purse = ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold);
        shell.Gold.text = AtelierKit.Purse(purse);
        weaponPreview.gameObject.SetActive(true);
        if (forge != null)
        {
            var oathIds = new List<string>();
            foreach (OathOption o in WeaponProgressionService.GetOathOptions(weapon))
                if (o != null && !string.IsNullOrWhiteSpace(o.id)) oathIds.Add(o.id);
            forge.SetTab(smithTab, oathIds, WeaponProgressionService.GetActiveOathId(weapon));
        }
        // Uc sekme uc ayri toren isigi: Dov kor, Uyandir soguk safak, Yemin mor.
        if (shell.Wash != null) shell.Wash.color = TempoUITheme.WithAlpha(TempoUITheme.Hex(smithTab == 0 ? 0xC2561A : smithTab == 1 ? 0x1C7FA6 : 0x6D3FD0), 0.30f);
        weaponPreview.SetRim(AtelierKit.WeaponColor(rarity));
        weaponPreview.Show(UIPreviewSources.Weapon(weapon));
        detailTitle.text = weapon.DisplayName + " +" + level + (!actionShown ? string.Empty : awaken ? "  → " + WeaponRarityRules.GetDisplayName(attempt.targetRarity) : "  → +" + attempt.targetLevel);
        detailSub.text = "<color=" + AtelierKit.Hex(AtelierKit.WeaponColor(rarity)) + ">◆ " + WeaponRarityRules.GetDisplayName(rarity) + "</color>"
            + "   ·   Seviye sınırı +" + attempt.levelCap;
        detailStats.text = actionShown ? NextLine(weapon, attempt, spec, current, false, awaken) : NextLine(weapon, attempt, spec, current, true, false);
        chanceText.text = maxed || oathTab ? string.Empty
            : "Temel %" + Mathf.RoundToInt(attempt.baseChance * 100f) + "  ·  Tavlama taşı +%" + attempt.stonesCommitted * WeaponUpgradeRules.StoneBonusPercent
              + (attempt.stonesNeeded > attempt.stonesCommitted ? "  ·  <color=" + AtelierKit.Hex(AtelierKit.Dim) + ">kesinlik için " + attempt.stonesNeeded + " taş</color>" : string.Empty);
        tabNote.text = maxed ? "Silah en yüksek gelişimde."
            : smithTab == 0 && awaken ? "Seviye sınırında: bu silah artık dövülmez, uyandırılır. <b>Uyandır</b> sekmesine geç."
            : smithTab == 1 && !awaken ? "Uyandırma yalnız seviye sınırında (+" + attempt.levelCap + ") açılır. Önce dövmeye devam et."
            : string.Empty;
        tabNote.gameObject.SetActive(tabNote.text.Length > 0 && !oathTab);
        actBox.gameObject.SetActive(!oathTab);
        strikeButton.gameObject.SetActive(actionHere);
        chanceText.gameObject.SetActive(actionHere);

        DrawForge(weapon, attempt, rarity, level, current, spec, maxed, awaken, actionHere);

        // Bedel ve tas (yalniz islemin sekmesinde)
        costBox.gameObject.SetActive(actionHere);
        if (actionHere)
        {
            AtelierKit.Heading(costBox, "Bedel");
            CostLine("Altın", attempt.totalCost.gold, purse, null, AtelierKit.Coin);
            foreach (ItemCostLine line in attempt.totalCost.items)
                CostLine(ItemDatabaseSO.GetInfo(line.itemId).displayName, line.count, InventoryService.GetCount(line.itemId), line.itemId);
            if (awaken)
                AtelierKit.IconPair(costBox, UIIconCatalog.Item(ItemDatabaseSO.Find(ItemIds.OrsParcasi)), TempoWidgets.Initials(ItemDatabaseSO.GetInfo(ItemIds.OrsParcasi).displayName), ItemDatabaseSO.GetInfo(ItemIds.OrsParcasi).displayName,
                    attempt.hasAnvilKey ? "var (harcanmaz)" : "<color=" + AtelierKit.Hex(AtelierKit.Crimson) + ">yok</color>", out _);
        }
        int maxStones = Mathf.Min(attempt.stonesNeeded, attempt.stonesOwned);
        stoneRow.SetActive(actionHere && attempt.stonesNeeded > 0);
        stoneRow.transform.SetParent(costBox, false);
        stoneValue.text = attempt.stonesCommitted + " / " + attempt.stonesOwned;
        balance.gameObject.SetActive(actionHere && attempt.totalCost.gold > 0);
        balance.Set(purse, purse - attempt.totalCost.gold, "Dövümden sonra");
        stoneMinus.interactable = attempt.stonesCommitted > 0;
        stonePlus.interactable = attempt.stonesCommitted < maxStones;

        if (oathTab) RebuildOath(weapon, current); else oathBox.gameObject.SetActive(false);
        // Uyandirma seviyeyi degil nadirligi degistirir; yalniz seviye dovusu cokgeni buyutur.
        identityBox.ShowGrowth(weapon, level, actionHere && !awaken ? attempt.targetLevel : level, spec);

        strikeText.text = maxed ? "Tam gelişim" : awaken
            ? "Uyandır · " + WeaponRarityRules.GetDisplayName(attempt.targetRarity)
            : "Döv · +" + attempt.targetLevel;
        strikeButton.interactable = !maxed && attempt.CanAttempt;
        string block = !maxed && !string.IsNullOrEmpty(attempt.blockedReason) ? attempt.blockedReason
            : !maxed && !attempt.canAfford ? "Yeterli malzeme veya altın yok." : string.Empty;
        messageText.text = !string.IsNullOrEmpty(resultMessage) ? resultMessage
            : block.Length > 0 ? "<color=" + AtelierKit.Hex(AtelierKit.Crimson) + ">" + block + "</color>" : string.Empty;
    }

    private void CostLine(string label, int needed, int owned, string itemId = null, Sprite icon = null)
    {
        if (needed <= 0) return;
        string value = (owned >= needed ? needed.ToString() : "<color=" + AtelierKit.Hex(AtelierKit.Crimson) + ">" + needed + "</color>")
            + " <color=" + AtelierKit.Hex(AtelierKit.Dim) + ">/ " + owned + "</color>";
        if (icon != null) { AtelierKit.IconPair(costBox, icon, null, label, value, out _); return; }
        if (itemId == null) { AtelierKit.Pair(costBox, label, value, out _, out _); return; }
        AtelierKit.IconPair(costBox, UIIconCatalog.Item(ItemDatabaseSO.Find(itemId)), TempoWidgets.Initials(label), label, value, out _);
    }

    private void RebuildList()
    {
        AtelierKit.Clear(listBox);
        AtelierKit.Heading(listBox, "Silahların");
        new GameObject("BadgeRoom", typeof(RectTransform), typeof(LayoutElement)).transform.SetParent(listBox, false); // ilk satirin rozeti baslik cizgisine binmesin
        listBox.GetChild(listBox.childCount - 1).GetComponent<LayoutElement>().preferredHeight = 6f;
        List<WeaponSO> owned = OwnedWeapons();
        PlayerCombat combat = FindAnyObjectByType<PlayerCombat>();
        WeaponSO held = combat != null ? combat.currentWeapon : null;
        if (owned.Count == 0) AtelierKit.Text(listBox, "Henüz silahın yok.", 14f, AtelierKit.Dim);
        foreach (WeaponSO w in owned)
        {
            int lvl = SaveManager.Instance.data.GetWeaponLevel(WeaponKeyResolver.KeyOf(w));
            WeaponRarity r = WeaponProgressionService.GetWeaponRarity(w);
            int cap = WeaponProgressionService.GetWeaponLevelCap(w);
            WeaponSO cached = w;
            // Gercek silah ikonu (P26; yoksa 3B yedek, o da yoksa bas harf) ve "+seviye" basligi.
            Button chip = AtelierKit.Chip(listBox, w.DisplayName + "  +" + lvl,
                "<color=" + AtelierKit.Hex(AtelierKit.WeaponColor(r)) + ">◆ " + WeaponRarityRules.GetDisplayName(r) + "</color>  ·  sınır +" + cap + (lvl >= cap ? " · tavanda" : string.Empty),
                AtelierKit.WeaponColor(r), w == selectedWeapon, true, () => SelectWeapon(cached), UIModelPreview.WeaponThumbnail(w), TempoWidgets.Initials(w.DisplayName));
            // UI-03C: kalici durum (kusanilmis) camgobegi rozet, gecici secim altin kenar.
            if (held != null && held.weaponName == w.weaponName) AtelierKit.Badge(chip, "Kuşanılmış", AtelierKit.Cyan);
            if (owned.Count > 4)
            {
                // Besinci silahta kimlik kutusu ekranin altinda kesiliyordu: satirlar sikilasir (daha fazlasi sutunda kayar).
                chip.GetComponent<LayoutElement>().minHeight = 64f;
                chip.transform.Find("IconCell").localScale = Vector3.one * 0.8f;
            }
        }
    }

    private void RebuildOath(WeaponSO weapon, WeaponResolvedStats current)
    {
        bool available = WeaponProgressionService.IsOathSelectionAvailable(weapon);
        bool legacy = !string.IsNullOrWhiteSpace(current.specializationName);
        // UI-03: kilitli yeminler de gorunur (Efsanevi altinda secilemez), boylece oyuncu ne icin uyandirdigini bilir.
        bool locked = !available && weapon != null && WeaponProgressionService.GetOathOptions(weapon).Exists(x => x != null && !string.IsNullOrWhiteSpace(x.id));
        oathBox.gameObject.SetActive(available || legacy || locked);
        if (!available && !legacy && !locked) return;
        AtelierKit.Heading(oathBox, "Yemin");
        AtelierKit.Text(oathBox, "Kılıcın yüzüne kazınır.", 15f, AtelierKit.Dim);
        if (!string.IsNullOrEmpty(resultMessage)) AtelierKit.Text(oathBox, resultMessage, 16f, AtelierKit.Fore); // islem kutusu bu sekmede gizli
        if (legacy) AtelierKit.Text(oathBox, "Eski uzmanlaşma (korunuyor): " + current.specializationName, 14f, AtelierKit.Dim);
        if (!available)
        {
            if (!locked) return;
            AtelierKit.Text(oathBox, "Kilitli · yemin Efsanevi nadirlikte açılır (Uyandır).", 14f, AtelierKit.Dim);
            foreach (OathOption o in WeaponProgressionService.GetOathOptions(weapon))
            {
                if (o == null || string.IsNullOrWhiteSpace(o.id)) continue;
                Button lockedChip = AtelierKit.Chip(oathBox, string.IsNullOrWhiteSpace(o.displayName) ? o.id : o.displayName,
                    o.description, AtelierKit.Dim, false, false, () => { }, UIIconCatalog.Get(UIIconIds.Oath(o.id)), TempoWidgets.Initials(o.displayName ?? o.id));
                AtelierKit.WrapSub(lockedChip);
                AtelierKit.Badge(lockedChip, "Kilitli", AtelierKit.Dim);
            }
            return;
        }
        string currentOath = WeaponProgressionService.GetActiveOathId(weapon);
        if (WeaponProgressionService.HasRetiredOath(weapon))
            AtelierKit.Text(oathBox, "Bu silahın kiti yenilendi: eski yeminin kayıtta duruyor ama artık geçerli değil. Yenisini seç.", 14f, AtelierKit.Dim);
        AtelierKit.Text(oathBox, string.IsNullOrEmpty(currentOath) ? "Bir yemin seç (ilk seçim ücretsiz)."
            : "Değiştirme bedeli: " + WeaponUpgradeRules.OathChangeGold + " altın", 14f, AtelierKit.Fore);
        foreach (OathOption o in WeaponProgressionService.GetOathOptions(weapon))
        {
            if (o == null || string.IsNullOrWhiteSpace(o.id)) continue;
            string id = o.id;
            bool sel = id == currentOath;
            // UI-03C: kazinmis (etkin) yemin kalici durumdur: camgobegi rozet; adaylar secilebilir satir.
            Button oathChip = AtelierKit.Chip(oathBox, string.IsNullOrWhiteSpace(o.displayName) ? o.id : o.displayName,
                o.description, sel ? AtelierKit.Cyan : AtelierKit.VioletSoft, sel, true, () => { if (id != WeaponProgressionService.GetActiveOathId(selectedWeapon)) SelectOath(id); },
                UIIconCatalog.Get(UIIconIds.Oath(id)), TempoWidgets.Initials(o.displayName ?? id));
            AtelierKit.WrapSub(oathChip);
            AtelierKit.Badge(oathChip, sel ? "Etkin" : "Aday", sel ? AtelierKit.Cyan : AtelierKit.Dim);
        }
    }

    // ═══════════ kirik hat cizimi ═══════════

    private void DrawForge(WeaponSO weapon, WeaponUpgradeAttempt attempt, WeaponRarity rarity, int level,
        WeaponResolvedStats current, string spec, bool maxed, bool awaken, bool showOdds)
    {
        float chance = maxed ? 1f : Mathf.Clamp01(attempt.successRate);
        float gap = maxed ? 0f : (1f - chance) * MaxGap;
        GapWidth = gap;
        // UI-03C: olasilik ve kirik yalniz islemin sekmesinde; diger sekmede silah butun durur (Yemin yuzune kazinir).
        if (!showOdds && !maxed) gap = 0f;
        float leftX = Mid - gap / 2f, rightX = Mid + gap / 2f;
        Color crack = awaken ? AtelierKit.Gold : AtelierKit.VioletSoft;
        float cy = BladeY;

        // UI-03B: ad, nadirlik ve sonraki degerler ayrinti paneline tasindi (konsept 07); sahnede yalniz kirik hat ve olasilik.

        bool art = forge != null;
        // UI-03C-R: 3B silah sahnede; 2B kilic ve catlak isigi yalniz sanat yokken cizilir.
        if (!art)
        {

            // Sol parca: sap, siper, govde, kesik ucu
            AtelierKit.Rect(leftPart, 70f, cy - 7f, 70f, 14f, TempoUITheme.Hex(0x5B4A3A), "Grip");
            AtelierKit.Rect(leftPart, 136f, cy - 26f, 10f, 52f, TempoUITheme.Hex(0x8A7F9A), "Guard");
            AtelierKit.Rect(leftPart, 146f, cy - 13f, leftX - 150f, 26f, AtelierKit.Steel, "Blade");
            AtelierKit.Diamond(leftPart, leftX - 6f, cy - 3f, 12f, AtelierKit.Steel, "Shard");
            AtelierKit.Rect(leftPart, 160f, cy - 1f, Mathf.Max(0f, leftX - 176f), 2f, TempoUITheme.Hex(0x8F8BA0), "Fuller");
            // Sag parca: govde ve uc
            AtelierKit.Rect(rightPart, rightX + 4f, cy - 13f, 585f - rightX - 4f, 26f, AtelierKit.Steel, "Blade");
            AtelierKit.Diamond(rightPart, rightX + 6f, cy + 4f, 12f, AtelierKit.Steel, "Shard");
            AtelierKit.Diamond(rightPart, 585f, cy, 18.4f, AtelierKit.Steel, "Tip");
            AtelierKit.Rect(rightPart, rightX + 16f, cy - 1f, Mathf.Max(0f, 575f - rightX - 16f), 2f, TempoUITheme.Hex(0x8F8BA0), "Fuller");
            string oathId = WeaponProgressionService.GetActiveOathId(weapon);
            if (!string.IsNullOrEmpty(oathId))
            {
                OathOption o = WeaponProgressionService.GetOathOptions(weapon).Find(x => x != null && x.id == oathId);
                string name = o != null && !string.IsNullOrWhiteSpace(o.displayName) ? o.displayName : oathId;
                TextMeshProUGUI engraving = AtelierKit.Label(rightPart, 470f, cy, name.ToUpperInvariant(), 11f, TempoUITheme.Hex(0x6E5A20), 0, true);
                engraving.characterSpacing = 18f;
            }

            if (gap > 1f)
            {
                AtelierKit.Rect(drawing, leftX, cy - 40f, gap, 80f, new Color(crack.r, crack.g, crack.b, 0.08f), "CrackGlow");
                for (int i = 0; i < attempt.stonesCommitted; i++)
                    AtelierKit.Rect(drawing, leftX + 6f + i * 14f, cy - 8f, 10f, 16f, new Color(AtelierKit.Cyan.r, AtelierKit.Cyan.g, AtelierKit.Cyan.b, 0.85f), "Stone");
            }
            else
            {
                AtelierKit.Rect(drawing, Mid - 1.5f, cy - 18f, 3f, 36f, maxed ? AtelierKit.Good : crack, "Seam");
            }
        }

        if (!showOdds && !maxed)
        {
            AtelierKit.Label(drawing, Mid, cy + 80f, smithTab == 2 ? "Yemin kılıcın yüzüne kazınır" : "Bu sekmede işlem yok", 19f, TempoUITheme.Hex(0xC9C3D6), 0, true);
            return;
        }

        if (maxed)
        {
            AtelierKit.Label(drawing, Mid, cy + 80f, "Tam gelişim", 22f, AtelierKit.Good, 0, true);
            AtelierKit.Label(drawing, Mid, cy + 104f, "Silah en yüksek gelişimde.", 14f, AtelierKit.Dim);
            return;
        }

        // UI-03E: olasilik tek yerde ve okunur (sahne altinda, kendi koyu zemininde); islem kutusu yalniz nasil olustugunu yazar.
        Image plate = AtelierKit.Rect(drawing, Mid - 250f, cy + 40f, 500f, 130f, TempoUITheme.WithAlpha(TempoUITheme.Hex(0x060409), 0.92f), "GaugePlate");
        plate.sprite = TempoUITheme.SoftGlow;
        if (!art)
        {
            AtelierKit.Rect(drawing, Mid - 75f, cy + 52f, 150f, 1f, TempoUITheme.Hex(0x3A3646), "Gauge");
            AtelierKit.Rect(drawing, leftX - 1f, cy + 46f, 2f, 12f, crack, "GaugeL");
            AtelierKit.Rect(drawing, rightX - 1f, cy + 46f, 2f, 12f, crack, "GaugeR");
        }
        bool sure = chance >= 1f;
        AtelierKit.Label(drawing, Mid, cy + 90f, "%" + Mathf.RoundToInt(chance * 100f) + (sure ? " <size=50%>kesin başarı</size>" : " <size=50%>başarı</size>"),
            44f, sure ? AtelierKit.Good : TempoUITheme.GoldBright, 0, true);
        AtelierKit.Label(drawing, Mid, cy + 128f, sure ? "Parçalar birbirine değiyor." : "Tutmazsa: " + FailureText(attempt), 17f,
            sure ? TempoUITheme.Hex(0xC9C3D6) : Color.Lerp(AtelierKit.Crimson, Color.white, 0.30f), 0, false, TempoUITheme.FontRole.Body, 560f);
    }

    private static string NextLine(WeaponSO weapon, WeaponUpgradeAttempt attempt, string spec, WeaponResolvedStats current, bool maxed, bool awaken)
    {
        string dim = AtelierKit.Hex(AtelierKit.Dim), fore = AtelierKit.Hex(AtelierKit.Fore), good = AtelierKit.Hex(AtelierKit.Good);
        if (maxed)
            return "Hasar <color=" + fore + ">" + current.damage.ToString("F1") + "</color>  ·  Aralık <color=" + fore + ">" + current.attackRate.ToString("F2")
                + " sn</color>  ·  Menzil <color=" + fore + ">" + current.range.ToString("F1") + "</color>";
        if (awaken)
            return "Uyanınca: <color=" + AtelierKit.Hex(AtelierKit.Gold) + ">" + WeaponRarityRules.GetDisplayName(attempt.targetRarity) + "</color> · seviye tavanı +"
                + WeaponRarityRules.GetLevelCap(attempt.targetRarity) + " · " + LayerInfo(weapon, attempt.targetRarity);
        WeaponResolvedStats next = WeaponUpgradeResolver.Resolve(weapon, attempt.targetLevel, spec);
        // UI-03C-R: konsept 07 tablosu (ozellik · mevcut · sonraki); tek satira sikisip tasmaz.
        string Row(string label, string a, string b) => label + "<pos=46%><color=" + fore + ">" + a + "</color><pos=66%><color=" + dim + ">→</color><pos=76%><color=" + good + "><b>" + b + "</b></color>";
        return "<size=85%><color=" + dim + ">Özellik<pos=46%>Mevcut<pos=76%>Sonraki</color></size>\n"
            + Row("Hasar", current.damage.ToString("F1"), next.damage.ToString("F1")) + "\n"
            + Row("Saldırı aralığı", current.attackRate.ToString("F2") + " sn", next.attackRate.ToString("F2") + " sn") + "\n"
            + Row("Menzil", current.range.ToString("F1"), next.range.ToString("F1"));
    }

    private static string FailureText(WeaponUpgradeAttempt attempt)
    {
        switch (attempt.failure)
        {
            case WeaponFailureConsequence.MaterialsAndLevel:
                return attempt.currentLevel - 1 < WeaponRarityRules.GetLevelFloor(attempt.rarity)
                    ? "malzemeler gider, seviye nadirlik tabanında korunur."
                    : "malzemeler ve bir seviye gider.";
            case WeaponFailureConsequence.MaterialsKeepRarity:
                return "malzemeler gider, nadirlik düşmez.";
            default:
                return "yalnız malzemeler gider.";
        }
    }

    private static string LayerInfo(WeaponSO weapon, WeaponRarity rarity)
    {
        // K20: katman adi silahin kendi kitinden (kalici kimlik -> kit); yanlis baglanmis kit verisi kullanilmaz.
        KitLayerText text = WeaponKitDefaults.GetLayerText(weapon, rarity);
        string name = rarity == WeaponRarity.Efsanevi ? text.abilityName : (rarity == WeaponRarity.Normal ? string.Empty : text.title);
        if (!string.IsNullOrWhiteSpace(name)) return name + " açılır";
        return rarity == WeaponRarity.Efsanevi ? "yemin seçimi açılır" : WeaponRarityRules.GetLayerName(rarity) + " katmanı açılır";
    }

    // ═══════════ kurulum ═══════════

    private void EnsureRuntimeLayout()
    {
        if (layoutBuilt) return;
        if (cachedCanvas == null) cachedCanvas = GetComponentInParent<Canvas>();
        ModalUIRuntimeUtility.Stretch(GetComponent<RectTransform>());

        bool forgeArt = AtelierForge.Available;
        shell = AtelierKit.BuildShell(transform, cachedCanvas, "Dövümhane", CloseBlacksmith, forgeArt ? GaugeStageSize : StageSize, AtelierColumns.ListSceneDetail);
        RectTransform aside = shell.Aside, overlay = shell.Overlay;
        origin = shell.Stage.Origin;
        origin.anchoredPosition = new Vector2(0f, forgeArt ? GaugeLift : StageLift);
        tabs = AtelierKit.Tabs(shell, new[] { "Döv", "Uyandır", "Yemin" });
        tabs.OnChanged += i => { if (i != smithTab || !tabByHand) SelectTab(i); };
        // UI-03C-R: P22 sahnesi sutunun ~%84'unu kaplar (onceki %64); altta yalniz olasilik bandi.
        float split = forgeArt ? 0.150f : 0.36f;
        var pad = (RectTransform)shell.Scene.Find("StagePad");
        pad.anchorMax = new Vector2(1f, split);
        pad.offsetMin = new Vector2(16f, 8f);
        var showcase = TempoCanvasFactory.Rect("Showcase", shell.Scene);
        showcase.anchorMin = new Vector2(0f, split); showcase.anchorMax = Vector2.one;
        showcase.offsetMin = Vector2.zero; showcase.offsetMax = new Vector2(0f, 6f);
        AtelierKit.Atmosphere(shell, "forge");
        // UI-03C P22: astral tas halka + sekmeye ozel ors/sunak; 3B silah halkanin ortasinda. Sanat yoksa eski parlayan halka.
        forge = AtelierForge.Create(showcase);
        if (forge != null)
        {
            weaponPreview = UIModelPreview.Create(forge.Center, "WeaponPreview");
        }
        else
        {
            var plinth = TempoCanvasFactory.Image(showcase, "Plinth", AtelierKit.Ring, TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.55f));
            TempoCanvasFactory.Anchor(plinth.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(360f, 64f));
            weaponPreview = UIModelPreview.Create(showcase, "WeaponPreview");
        }
        TempoCanvasFactory.Stretch((RectTransform)weaponPreview.transform);
        TempoCanvasFactory.Text(showcase, "sürükle · döndür", TempoUITheme.FontRole.Text, 13f, AtelierKit.Dim, TextAlignmentOptions.BottomRight, "Hint")
            .rectTransform.anchorMin = new Vector2(1f, 0f);
        leftPart = AtelierKit.Node(origin, "LeftPart", 0f, 0f);
        rightPart = AtelierKit.Node(origin, "RightPart", 0f, 0f);
        drawing = AtelierKit.Node(origin, "Drawing", 0f, 0f);
        pad.SetAsLastSibling(); // olasilik yazilari sahnenin (zemin golgesi ve kaide) ustunde: altinda kalinca soluk gorunuyordu
        origin.SetAsLastSibling();
        if (forgeArt) drawing.anchoredPosition = new Vector2(320f - Mid, 0f); // olcu bandi sahne ortasinda

        listBox = AtelierKit.Box(shell.List, null, out _);
        headBox = AtelierKit.Box(aside, null, out _);
        detailTitle = AtelierKit.Text(headBox, string.Empty, 32f, TempoUITheme.Ivory, false);
        detailTitle.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title);
        detailTitle.alignment = TextAlignmentOptions.Center;
        detailSub = AtelierKit.Text(headBox, string.Empty, 16f, AtelierKit.Dim);
        detailSub.alignment = TextAlignmentOptions.Center;
        AtelierKit.Rule(headBox);
        detailStats = AtelierKit.Text(headBox, string.Empty, 17f, AtelierKit.Dim);
        detailStats.lineSpacing = 10f;
        tabNote = AtelierKit.Text(headBox, string.Empty, 15f, AtelierKit.Gold);
        costBox = AtelierKit.Box(aside, null, out _);
        AtelierKit.Stepper(costBox, ItemDatabaseSO.GetInfo(ItemIds.TavlamaTasi).displayName + " (+%" + WeaponUpgradeRules.StoneBonusPercent + ")",
            () => ChangeStones(-1), () => ChangeStones(1), out stoneValue, out stoneMinus, out stonePlus, out stoneRow);
        stoneRow.transform.SetParent(transform, false); // her yenilemede bedel kutusunun sonuna takilir
        AtelierKit.PrependIcon((RectTransform)stoneRow.transform, UIIconCatalog.Item(ItemDatabaseSO.Find(ItemIds.TavlamaTasi)),
            TempoWidgets.Initials(ItemDatabaseSO.GetInfo(ItemIds.TavlamaTasi).displayName), 30f);
        oathBox = AtelierKit.Box(aside, null, out _);
        RectTransform act = AtelierKit.Box(aside, null, out _);
        actBox = act;
        chanceText = AtelierKit.Text(act, string.Empty, 17f, AtelierKit.Fore);
        balance = AtelierBalance.Create(act);
        messageText = AtelierKit.Text(act, string.Empty, 16f, AtelierKit.Fore);
        strikeButton = AtelierKit.Act(act, "Döv", Strike, out strikeText);
        // UI-03C-R: Silah Kimligi liste sutununun altinda (bos kalan alan); ayrinti paneli islem odakli kalir, tasmaz.
        identityBox = WeaponIdentityBox.Create(shell.List, -1, 256f); // dar sutun: kutu ekrana sigar

        ModalUIRuntimeUtility.HideSceneLeftovers(overlay);
        layoutBuilt = true;
    }
}
