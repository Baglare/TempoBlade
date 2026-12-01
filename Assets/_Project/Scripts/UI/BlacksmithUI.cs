using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Demirci paneli. Responsive modal shell runtime'da kurulur. Iki hat: Seviye (nadirlik tavanina kadar) ve Uyandirma (nadirlik yukseltir).
/// Basari sansi tavlama tasiyla %100'e cikarilabilir; Efsanevi ve ustunde yemin secilir/degistirilir.
/// </summary>
public class BlacksmithUI : MonoBehaviour
{
    [Header("Silah Listesi (Sol Panel)")]
    public WeaponDatabase weaponDatabase;
    public Transform weaponListParent;
    public GameObject weaponButtonPrefab;

    [Header("Yukseltme Detay (Sag Panel)")]
    public TextMeshProUGUI weaponNameText;
    public TextMeshProUGUI currentStatsText;
    public TextMeshProUGUI nextStatsText;
    public TextMeshProUGUI costText;
    public TextMeshProUGUI successRateText;
    public TextMeshProUGUI resultText;
    public Button upgradeButton;
    public TextMeshProUGUI upgradeButtonText;

    [Header("Gold Display")]
    public TextMeshProUGUI goldText;

    private const string ModalId = "blacksmith";
    private const string MissingColor = "#EF4444";
    private const string GoodColor = "#4ADE80";

    private WeaponSO selectedWeapon;
    private Canvas cachedCanvas;
    private bool layoutBuilt;
    private bool isOpen;

    // Secili silah icin taahhut edilen tavlama tasi; silah degisince ya da islemden sonra sifirlanir.
    private int committedStones;
    private string committedStonesWeapon = string.Empty;

    private TextMeshProUGUI rarityText;
    private GameObject stoneRow;
    private TextMeshProUGUI stoneLabel;
    private Button stoneMinusButton;
    private Button stonePlusButton;

    private GameObject oathSection;
    private TextMeshProUGUI legacyInfoText;
    private TextMeshProUGUI oathStatusText;
    private RectTransform oathButtonsRow;
    private readonly List<Button> oathButtons = new List<Button>();
    private readonly List<TextMeshProUGUI> oathButtonLabels = new List<TextMeshProUGUI>();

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
        RefreshAll();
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

        SetPlayerMovement(false);
        gameObject.SetActive(true);
        isOpen = true;
        EscapeRouter.Push(this, CloseBlacksmith);
        HubInteractable.HideAllPrompts();
        RefreshAll();
    }

    public void RefreshAll()
    {
        RefreshGold();
        RefreshWeaponList();

        if (selectedWeapon != null)
            ShowUpgradeDetail(selectedWeapon);
        else
            ClearDetail();
    }

    private void RefreshGold()
    {
        if (goldText != null && SaveManager.Instance != null)
            goldText.text = "Altın: " + SaveManager.Instance.data.totalGold;
    }

    private void RefreshWeaponList()
    {
        if (weaponListParent == null || weaponButtonPrefab == null || weaponDatabase == null) return;
        if (SaveManager.Instance == null) return;

        foreach (Transform child in weaponListParent)
            Destroy(child.gameObject);

        foreach (WeaponSO weapon in weaponDatabase.weapons)
        {
            if (weapon == null) continue;
            if (!SaveManager.Instance.IsWeaponUnlocked(weapon.weaponName)) continue;

            int level = SaveManager.Instance.data.GetWeaponLevel(weapon.weaponName);
            WeaponRarity rarity = WeaponProgressionService.GetWeaponRarity(weapon.weaponName);

            GameObject btnObj = Instantiate(weaponButtonPrefab, weaponListParent);
            Button btn = btnObj.GetComponent<Button>();
            TextMeshProUGUI btnText = btnObj.GetComponentInChildren<TextMeshProUGUI>();

            if (btnText != null)
            {
                btnText.text = weapon.GetDisplayName(level) + "  <size=70%>" + WeaponRarityRules.GetDisplayName(rarity) + "</size>";
                ModalUIRuntimeUtility.NormalizeText(btnText, false);
                btnText.richText = true;
                btnText.color = new Color(0.95f, 0.97f, 1f, 1f);
                btnText.fontSize = 18f;
            }

            if (btn != null)
            {
                ModalUIRuntimeUtility.NormalizeButton(btn, 50f);
                Image image = btn.GetComponent<Image>();
                if (image != null)
                    image.color = new Color(0.22f, 0.17f, 0.13f, 0.98f);

                WeaponSO cachedWeapon = weapon;
                btn.onClick.AddListener(() => ShowUpgradeDetail(cachedWeapon));
            }
        }
    }

    private void ShowUpgradeDetail(WeaponSO weapon)
    {
        if (weapon == null || SaveManager.Instance == null) return;

        if (selectedWeapon != weapon || committedStonesWeapon != weapon.weaponName)
        {
            committedStones = 0;
            committedStonesWeapon = weapon.weaponName;
        }
        selectedWeapon = weapon;

        int level = SaveManager.Instance.data.GetWeaponLevel(weapon.weaponName);
        WeaponRarity rarity = WeaponProgressionService.GetWeaponRarity(weapon.weaponName);
        string specializationId = SaveManager.Instance.data.GetWeaponSpecializationChoice(weapon.weaponName);

        WeaponUpgradeAttempt attempt = WeaponProgressionService.BuildAttempt(weapon, committedStones);
        if (attempt.stonesCommitted > attempt.stonesOwned)
            attempt = WeaponProgressionService.BuildAttempt(weapon, attempt.stonesOwned);
        committedStones = attempt.stonesCommitted;

        WeaponResolvedStats currentStats = WeaponUpgradeResolver.Resolve(weapon, level, specializationId);

        if (weaponNameText != null)
            weaponNameText.text = weapon.GetDisplayName(level);

        if (rarityText != null)
        {
            rarityText.text = WeaponRarityRules.GetDisplayName(rarity) + " · Katman: " + WeaponRarityRules.GetLayerName(rarity) +
                              " · Seviye +" + level + " / +" + attempt.levelCap;
        }

        if (currentStatsText != null)
        {
            currentStatsText.text =
                "Hasar: " + currentStats.damage.ToString("F1") +
                "\nSaldırı Hızı: " + currentStats.attackRate.ToString("F2") +
                "\nMenzil: " + currentStats.range.ToString("F1");
        }

        if (nextStatsText != null)
            nextStatsText.text = BuildNextText(weapon, attempt, specializationId);

        if (costText != null)
            costText.text = attempt.action == WeaponNextAction.Maxed ? string.Empty : BuildCostText(attempt);

        if (successRateText != null)
            successRateText.text = attempt.action == WeaponNextAction.Maxed ? string.Empty : BuildSuccessText(attempt);

        if (resultText != null)
            resultText.text = string.Empty;

        RefreshStoneRow(attempt);

        if (upgradeButton != null)
        {
            upgradeButton.onClick.RemoveAllListeners();

            if (upgradeButtonText != null)
            {
                switch (attempt.action)
                {
                    case WeaponNextAction.LevelUp:
                        upgradeButtonText.text = "Seviye Yükselt (+" + attempt.targetLevel + ")";
                        break;
                    case WeaponNextAction.Awaken:
                        upgradeButtonText.text = "Uyandır (" + WeaponRarityRules.GetDisplayName(attempt.targetRarity) + ")";
                        break;
                    default:
                        upgradeButtonText.text = "Tam Gelişim";
                        break;
                }
            }

            upgradeButton.interactable = attempt.action != WeaponNextAction.Maxed && attempt.CanAttempt;
            if (attempt.action != WeaponNextAction.Maxed)
            {
                WeaponSO cachedWeapon = weapon;
                upgradeButton.onClick.AddListener(() => AttemptAction(cachedWeapon));
            }
        }

        RefreshOathSection(weapon, rarity, specializationId, currentStats);
    }

    private void AttemptAction(WeaponSO weapon)
    {
        if (weapon == null || SaveManager.Instance == null) return;

        WeaponUpgradeAttempt attempt = WeaponProgressionService.BuildAttempt(weapon, committedStones);
        WeaponUpgradeResult result = attempt.action == WeaponNextAction.Awaken
            ? WeaponProgressionService.TryAwaken(weapon, committedStones)
            : WeaponProgressionService.TryUpgrade(weapon, committedStones);

        if (result.executed)
            committedStones = 0;

        RefreshAll();

        if (resultText != null)
        {
            resultText.text = result.succeeded
                ? "<color=" + GoodColor + ">" + result.message + "</color>"
                : "<color=" + MissingColor + ">" + result.message + "</color>";
        }
    }

    // ===================== METIN KURUCULARI =====================

    private static string BuildNextText(WeaponSO weapon, WeaponUpgradeAttempt attempt, string specializationId)
    {
        switch (attempt.action)
        {
            case WeaponNextAction.LevelUp:
            {
                WeaponResolvedStats next = WeaponUpgradeResolver.Resolve(weapon, attempt.targetLevel, specializationId);
                return "+" + attempt.targetLevel + " Sonrası:" +
                       "\nHasar: " + next.damage.ToString("F1") +
                       "\nSaldırı Hızı: " + next.attackRate.ToString("F2") +
                       "\nMenzil: " + next.range.ToString("F1");
            }
            case WeaponNextAction.Awaken:
                return "Uyandırınca: " + WeaponRarityRules.GetDisplayName(attempt.targetRarity) +
                       " (" + WeaponRarityRules.GetLayerName(attempt.targetRarity) + ")" +
                       "\n" + BuildLayerInfo(weapon, attempt.targetRarity) +
                       "\nSeviye tavanı +" + WeaponRarityRules.GetLevelCap(attempt.targetRarity);
            default:
                return "Silah en yüksek gelişimde!";
        }
    }

    private static string BuildLayerInfo(WeaponSO weapon, WeaponRarity rarity)
    {
        WeaponKitSO kit = weapon != null ? weapon.kit : null;
        string name = string.Empty;
        string description = string.Empty;

        if (kit != null)
        {
            switch (rarity)
            {
                case WeaponRarity.Nadir: name = kit.akortName; description = kit.akortDescription; break;
                case WeaponRarity.Destansi: name = kit.sesName; description = kit.sesDescription; break;
                case WeaponRarity.Efsanevi: name = kit.abilityName; description = kit.abilityDescription; break;
                case WeaponRarity.Mitik: name = kit.mythicName; description = kit.mythicDescription; break;
            }
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return rarity == WeaponRarity.Efsanevi
                ? "Yemin seçimi açılır."
                : WeaponRarityRules.GetLayerName(rarity) + " katmanı açılır.";
        }

        return string.IsNullOrWhiteSpace(description) ? name : name + ": " + description;
    }

    private static string BuildCostText(WeaponUpgradeAttempt attempt)
    {
        if (attempt == null)
            return string.Empty;

        StringBuilder sb = new StringBuilder("Maliyet:");
        int ownedGold = ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold);
        AppendCostLine(sb, "Altın", attempt.totalCost.gold, ownedGold);

        for (int i = 0; i < attempt.totalCost.items.Count; i++)
        {
            ItemCostLine line = attempt.totalCost.items[i];
            AppendCostLine(sb, ItemDatabaseSO.GetInfo(line.itemId).displayName, line.count, InventoryService.GetCount(line.itemId));
        }

        if (attempt.action == WeaponNextAction.Awaken)
        {
            string keyName = ItemDatabaseSO.GetInfo(ItemIds.OrsParcasi).displayName;
            sb.Append("\n").Append(keyName).Append(": ").Append(attempt.hasAnvilKey
                ? "<color=" + GoodColor + ">var (harcanmaz)</color>"
                : "<color=" + MissingColor + ">yok</color>");
        }

        return sb.ToString();
    }

    private static void AppendCostLine(StringBuilder sb, string label, int needed, int owned)
    {
        if (needed <= 0)
            return;

        bool enough = owned >= needed;
        sb.Append("\n").Append(label).Append(": ");
        sb.Append(enough ? needed.ToString() : "<color=" + MissingColor + ">" + needed + "</color>");
        sb.Append(" <size=80%>(sende ").Append(owned).Append(")</size>");
    }

    private static string BuildSuccessText(WeaponUpgradeAttempt attempt)
    {
        if (attempt == null)
            return string.Empty;

        int basePercent = Mathf.RoundToInt(attempt.baseChance * 100f);
        int stonePercent = attempt.stonesCommitted * WeaponUpgradeRules.StoneBonusPercent;
        int totalPercent = Mathf.RoundToInt(attempt.successRate * 100f);

        StringBuilder sb = new StringBuilder();
        sb.Append("Başarı: Taban %").Append(basePercent)
          .Append(" + Taş %").Append(stonePercent)
          .Append(" = %").Append(totalPercent);

        sb.Append("\nBaşarısız olursa: ");
        switch (attempt.failure)
        {
            case WeaponFailureConsequence.MaterialsAndLevel:
                if (attempt.currentLevel - 1 < WeaponRarityRules.GetLevelFloor(attempt.rarity))
                    sb.Append("malzeme kaybı (seviye nadirlik tabanında korunur)");
                else
                    sb.Append("malzeme ve bir seviye kaybı");
                break;
            case WeaponFailureConsequence.MaterialsKeepRarity:
                sb.Append("malzeme kaybı, nadirlik düşmez");
                break;
            default:
                sb.Append("yalnız malzeme kaybı");
                break;
        }

        if (!string.IsNullOrEmpty(attempt.blockedReason))
            sb.Append("\n<color=" + MissingColor + ">").Append(attempt.blockedReason).Append("</color>");
        else if (!attempt.canAfford)
            sb.Append("\n<color=" + MissingColor + ">Yeterli malzeme veya altın yok</color>");

        return sb.ToString();
    }

    // ===================== TAS ADIMLAYICI =====================

    private void RefreshStoneRow(WeaponUpgradeAttempt attempt)
    {
        if (stoneRow == null)
            return;

        bool visible = attempt.action != WeaponNextAction.Maxed && attempt.stonesNeeded > 0;
        stoneRow.SetActive(visible);
        if (!visible)
            return;

        string stoneName = ItemDatabaseSO.GetInfo(ItemIds.TavlamaTasi).displayName;
        if (stoneLabel != null)
        {
            stoneLabel.text = stoneName + ": " + attempt.stonesCommitted + " / " + attempt.stonesNeeded +
                              " <size=80%>(sende " + attempt.stonesOwned + ", her biri +%" + WeaponUpgradeRules.StoneBonusPercent + ")</size>";
        }

        int maxStones = Mathf.Min(attempt.stonesNeeded, attempt.stonesOwned);
        if (stoneMinusButton != null)
            stoneMinusButton.interactable = attempt.stonesCommitted > 0;
        if (stonePlusButton != null)
            stonePlusButton.interactable = attempt.stonesCommitted < maxStones;
    }

    private void ChangeStones(int delta)
    {
        if (selectedWeapon == null)
            return;

        committedStones = Mathf.Max(0, committedStones + delta);
        ShowUpgradeDetail(selectedWeapon);
    }

    // ===================== YEMIN =====================

    private void RefreshOathSection(WeaponSO weapon, WeaponRarity rarity, string specializationId, WeaponResolvedStats currentStats)
    {
        if (oathSection == null)
            return;

        bool oathAvailable = WeaponProgressionService.IsOathSelectionAvailable(weapon);
        bool hasLegacy = !string.IsNullOrWhiteSpace(currentStats.specializationName);
        oathSection.SetActive(oathAvailable || hasLegacy);

        if (legacyInfoText != null)
        {
            legacyInfoText.gameObject.SetActive(hasLegacy);
            legacyInfoText.text = hasLegacy ? "Eski uzmanlaşma (korunuyor): " + currentStats.specializationName : string.Empty;
        }

        string currentOath = WeaponProgressionService.GetOathId(weapon.weaponName);
        List<OathOption> options = WeaponProgressionService.GetOathOptions(weapon);

        if (oathStatusText != null)
        {
            oathStatusText.gameObject.SetActive(oathAvailable);
            if (oathAvailable)
            {
                if (string.IsNullOrEmpty(currentOath))
                {
                    oathStatusText.text = "Bir Yemin seç (ilk seçim ücretsiz).";
                }
                else
                {
                    oathStatusText.text = "Seçili Yemin: " + GetOathName(options, currentOath) +
                                          "\nDeğiştirme bedeli: " + WeaponUpgradeRules.OathChangeGold + " altın";
                }
            }
        }

        int used = 0;
        if (oathAvailable)
        {
            for (int i = 0; i < options.Count; i++)
            {
                OathOption option = options[i];
                if (option == null || string.IsNullOrWhiteSpace(option.id))
                    continue;

                EnsureOathButton(used);
                Button button = oathButtons[used];
                TextMeshProUGUI label = oathButtonLabels[used];
                used++;

                bool selected = option.id == currentOath;
                string title = string.IsNullOrWhiteSpace(option.displayName) ? option.id : option.displayName;
                label.text = (selected ? "[Seçili] " : string.Empty) + title +
                             (string.IsNullOrWhiteSpace(option.description) ? string.Empty : "\n<size=70%>" + option.description + "</size>");

                button.gameObject.SetActive(true);
                button.interactable = !selected;
                button.onClick.RemoveAllListeners();
                string cachedId = option.id;
                WeaponSO cachedWeapon = weapon;
                button.onClick.AddListener(() => SelectOath(cachedWeapon, cachedId));
            }
        }

        for (int i = used; i < oathButtons.Count; i++)
            oathButtons[i].gameObject.SetActive(false);
    }

    private static string GetOathName(List<OathOption> options, string id)
    {
        for (int i = 0; i < options.Count; i++)
        {
            if (options[i] != null && options[i].id == id)
                return string.IsNullOrWhiteSpace(options[i].displayName) ? id : options[i].displayName;
        }
        return id;
    }

    private void EnsureOathButton(int index)
    {
        while (oathButtons.Count <= index)
        {
            Button button = CreateRuntimeButton(oathButtonsRow, "OathChoice" + oathButtons.Count, out TextMeshProUGUI label);
            oathButtons.Add(button);
            oathButtonLabels.Add(label);
        }
    }

    private void SelectOath(WeaponSO weapon, string oathId)
    {
        if (weapon == null)
            return;

        bool ok = WeaponProgressionService.TrySelectOath(weapon, oathId, out string message);
        RefreshAll();

        if (resultText != null)
            resultText.text = "<color=" + (ok ? GoodColor : MissingColor) + ">" + message + "</color>";
    }

    private void ClearDetail()
    {
        if (weaponNameText != null) weaponNameText.text = "Bir silah seçin";
        if (rarityText != null) rarityText.text = string.Empty;
        if (currentStatsText != null) currentStatsText.text = string.Empty;
        if (nextStatsText != null) nextStatsText.text = string.Empty;
        if (costText != null) costText.text = string.Empty;
        if (successRateText != null) successRateText.text = string.Empty;
        if (resultText != null) resultText.text = string.Empty;
        if (upgradeButton != null) upgradeButton.interactable = false;
        if (stoneRow != null) stoneRow.SetActive(false);
        if (oathSection != null) oathSection.SetActive(false);
    }

    public void CloseBlacksmith()
    {
        gameObject.SetActive(false); // OnDisable kilidi ve Esc kaydini birakir
        SetPlayerMovement(true);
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
            "BlacksmithShell",
            new Color(0.11f, 0.08f, 0.07f, 0.98f),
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

        ModalUIRuntimeUtility.CreateTitle(header, "DEMİRCİ");
        ModalUIRuntimeUtility.CreateCloseButton(header, CloseBlacksmith);

        RectTransform body = new GameObject("Body", typeof(RectTransform), typeof(ResponsiveSplitLayout)).GetComponent<RectTransform>();
        body.SetParent(shell, false);
        body.anchorMin = new Vector2(0.03f, 0.05f);
        body.anchorMax = new Vector2(0.97f, 0.87f);
        body.offsetMin = Vector2.zero;
        body.offsetMax = Vector2.zero;

        ResponsiveSplitLayout split = body.GetComponent<ResponsiveSplitLayout>();
        split.keepFirstSectionWiderOnDesktop = false;
        split.secondSectionFlexibleWidth = 1.2f;

        RectTransform left = ModalUIRuntimeUtility.CreateSection(body, "OwnedWeaponsSection", ModalUIRuntimeUtility.SectionColor);
        RectTransform right = ModalUIRuntimeUtility.CreateSection(body, "UpgradeSection", ModalUIRuntimeUtility.SectionAltColor);

        CreateSectionLabel(left, "Silahlar");
        ModalUIRuntimeUtility.NormalizeText(goldText, false, 28f);
        ModalUIRuntimeUtility.Wrap(goldText.rectTransform, left, "GoldRow", 32f);

        RectTransform listContent = weaponListParent as RectTransform;
        if (listContent != null)
            ModalUIRuntimeUtility.CreateScrollableList(left, "WeaponListViewport", listContent);

        CreateSectionLabel(right, "Silah Geliştirme");
        ModalUIRuntimeUtility.NormalizeText(weaponNameText, false, 34f);
        ModalUIRuntimeUtility.NormalizeText(currentStatsText, true, 84f);
        ModalUIRuntimeUtility.NormalizeText(nextStatsText, true, 84f);
        ModalUIRuntimeUtility.NormalizeText(costText, true, 110f);
        ModalUIRuntimeUtility.NormalizeText(successRateText, true, 110f);
        ModalUIRuntimeUtility.NormalizeText(resultText, true, 44f);
        ModalUIRuntimeUtility.NormalizeText(upgradeButtonText, false);
        ModalUIRuntimeUtility.NormalizeButton(upgradeButton, 52f);
        costText.richText = true;
        successRateText.richText = true;
        nextStatsText.richText = true;
        resultText.richText = true;

        ModalUIRuntimeUtility.Wrap(weaponNameText.rectTransform, right, "WeaponNameRow", 38f);
        rarityText = CreateRuntimeText(right, "RarityInfo", 20f, true);
        rarityText.color = new Color(0.78f, 0.70f, 0.95f, 1f);

        RectTransform statsRow = ModalUIRuntimeUtility.CreateRow(right, "StatsRow", 90f);
        ModalUIRuntimeUtility.Wrap(currentStatsText.rectTransform, statsRow, "CurrentStatsRow", 88f);
        ModalUIRuntimeUtility.Wrap(nextStatsText.rectTransform, statsRow, "NextStatsRow", 88f);

        RectTransform metaRow = ModalUIRuntimeUtility.CreateRow(right, "MetaRow", 120f);
        ModalUIRuntimeUtility.Wrap(costText.rectTransform, metaRow, "CostWrap", 118f);
        ModalUIRuntimeUtility.Wrap(successRateText.rectTransform, metaRow, "SuccessWrap", 118f);

        // Tavlama tasi adimlayicisi: [-]  Tavlama Tasi: n / gereken  [+]
        RectTransform stoneRect = ModalUIRuntimeUtility.CreateRow(right, "StoneRow", 48f);
        stoneRow = stoneRect.gameObject;
        stoneMinusButton = CreateRuntimeButton(stoneRect, "StoneMinus", out TextMeshProUGUI minusLabel);
        minusLabel.text = "-";
        MakeStepperButton(stoneMinusButton);
        stoneLabel = CreateRuntimeText(stoneRect, "StoneLabel", 20f, true);
        stoneLabel.alignment = TextAlignmentOptions.Center;
        stonePlusButton = CreateRuntimeButton(stoneRect, "StonePlus", out TextMeshProUGUI plusLabel);
        plusLabel.text = "+";
        MakeStepperButton(stonePlusButton);
        stoneMinusButton.onClick.AddListener(() => ChangeStones(-1));
        stonePlusButton.onClick.AddListener(() => ChangeStones(1));
        stoneRow.SetActive(false);

        // Yemin bolumu (Efsanevi ve ustu) + eski uzmanlasmanin salt okunur bilgisi.
        RectTransform oathRect = ModalUIRuntimeUtility.CreateSection(right, "OathSection", new Color(0.15f, 0.10f, 0.09f, 0.96f));
        oathSection = oathRect.gameObject;
        LayoutElement oathLayout = oathSection.GetComponent<LayoutElement>();
        if (oathLayout != null)
        {
            oathLayout.minHeight = 120f;
            oathLayout.flexibleHeight = 0f;
        }

        legacyInfoText = CreateRuntimeText(oathRect, "LegacyInfo", 18f, true);
        oathStatusText = CreateRuntimeText(oathRect, "OathStatus", 20f, true);
        oathButtonsRow = ModalUIRuntimeUtility.CreateRow(oathRect, "OathButtons", 64f);
        oathSection.SetActive(false);

        ModalUIRuntimeUtility.Wrap(resultText.rectTransform, right, "ResultRow", 48f);
        ModalUIRuntimeUtility.Wrap(upgradeButton.GetComponent<RectTransform>(), right, "UpgradeButtonRow", 52f);

        ModalUIRuntimeUtility.HideSceneLeftovers(overlay);
        layoutBuilt = true;
    }

    private static void MakeStepperButton(Button button)
    {
        LayoutElement layout = button.GetComponent<LayoutElement>();
        if (layout == null)
            return;

        layout.flexibleWidth = 0f;
        layout.minWidth = 64f;
        layout.preferredWidth = 64f;
        layout.minHeight = 44f;
    }

    private static TextMeshProUGUI CreateRuntimeText(RectTransform parent, string name, float fontSize, bool richText)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        ModalUIRuntimeUtility.StretchHorizontally(rect);

        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.richText = richText;
        text.color = new Color(0.92f, 0.93f, 0.98f, 1f);

        LayoutElement layout = go.GetComponent<LayoutElement>();
        layout.minHeight = fontSize + 10f;
        layout.flexibleWidth = 1f;
        return text;
    }

    private static Button CreateRuntimeButton(RectTransform parent, string name, out TextMeshProUGUI label)
    {
        GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);

        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.30f, 0.18f, 0.12f, 0.98f);

        LayoutElement layout = buttonObject.GetComponent<LayoutElement>();
        layout.minHeight = 64f;
        layout.flexibleWidth = 1f;

        GameObject textObject = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.SetParent(rect, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(10f, 6f);
        textRect.offsetMax = new Vector2(-10f, -6f);

        label = textObject.GetComponent<TextMeshProUGUI>();
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.fontSize = 17f;
        label.color = new Color(0.95f, 0.97f, 1f, 1f);
        label.richText = true;

        Button button = buttonObject.GetComponent<Button>();
        ModalUIRuntimeUtility.NormalizeButton(button, 64f);
        return button;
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
