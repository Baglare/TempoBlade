using UnityEngine;
using System.IO;
using System.Collections.Generic;

/// <summary>
/// Kalici verileri (altin, acik silahlar, yukseltmeler) JSON olarak diske kaydeder ve okur.
/// DontDestroyOnLoad Singleton. Belgelerim/TempoBlade/save.json dosyasina yazar.
/// </summary>
public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    private const string FOLDER_NAME = "TempoBlade";
    private const string SAVE_FILE_NAME = "save.json";

    [Header("Current Save Data (Runtime)")]
    public SaveData data = new SaveData();

    // Kayit dosyasini "Belgelerim/TempoBlade/save.json" yapalim ki bulmasi kolay olsun
    private string SaveDirectory => Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments), FOLDER_NAME);
    private string SaveFilePath => Path.Combine(SaveDirectory, SAVE_FILE_NAME);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        // Klasor yoksa olustur
        if (!Directory.Exists(SaveDirectory))
        {
            Directory.CreateDirectory(SaveDirectory);
        }

        Load(); // Oyun acildiginda mevcut kaydi oku
    }

    // ===================== SAVE =====================
    public void Save()
    {
        EnsureDataIntegrity(false);
        string json = JsonUtility.ToJson(data, true); // prettyPrint = true
        File.WriteAllText(SaveFilePath, json);
    }

    // ===================== LOAD =====================
    public void Load()
    {
        if (File.Exists(SaveFilePath))
        {
            string json = File.ReadAllText(SaveFilePath);
            data = JsonUtility.FromJson<SaveData>(json);
        }
        else
        {
            data = new SaveData(); // Ilk kez oynaniyor, bos veri olustur
        }

        if (data == null)
            data = new SaveData();

        EnsureDataIntegrity(true);
        HeroFormState.SyncFromSave();
    }

    // ===================== DELETE =====================
    public void DeleteSave()
    {
        if (File.Exists(SaveFilePath))
        {
            File.Delete(SaveFilePath);
        }
        data = new SaveData();
        EnsureDataIntegrity(false);
        HeroFormState.SyncFromSave();
    }

    // ===================== HELPERS =====================
    public void AddGold(int amount)
    {
        ProgressionResourceWalletService.AddPersistentResource(ProgressionResourceType.Gold, amount);
    }

    public bool SpendGold(int amount)
    {
        bool spent = ProgressionResourceWalletService.SpendPersistentResource(ProgressionResourceType.Gold, amount);
        if (!spent)
            Debug.LogWarning("[SaveManager] Not enough gold! Have: " + data.totalGold + ", Need: " + amount);
        return spent;
    }

    public bool IsWeaponUnlocked(string weaponName)
    {
        return data.unlockedWeapons.Contains(weaponName);
    }

    public void UnlockWeapon(string weaponName)
    {
        if (!data.unlockedWeapons.Contains(weaponName))
        {
            data.unlockedWeapons.Add(weaponName);
            Save();
        }
    }

    public int GetResourceAmount(ProgressionResourceType resourceType)
    {
        EnsureDataIntegrity(false);
        return data.persistentResourceWallet.GetAmount(resourceType);
    }

    public bool SpendResources(IReadOnlyList<ProgressionResourceCost> costs)
    {
        return ProgressionResourceWalletService.SpendCosts(costs);
    }

    private void EnsureDataIntegrity(bool logFallbacks)
    {
        if (data == null)
            data = new SaveData();

        data.EnsureProgressionState();
        ProgressionResourceWalletService.SyncLegacyGoldState(data, logFallbacks);
        CoreProgressionService.SyncLegacyCoreState(data, logFallbacks);
        WeaponProgressionService.SyncLegacyWeaponState(data, logFallbacks);
        PactContractService.SyncState(data);

        // Eski kayitlarda alan yok; bos veya bilinmeyen deger "None" (secim yapilmamis) sayilir.
        data.heroForm = HeroFormState.Parse(data.heroForm).ToString();
        if (data.playerStyle == null)
            data.playerStyle = new PlayerStyleProfile();
        data.playerStyle.EnsureValid();
    }
}

/// <summary>
/// Silah yukseltme verisi (silah adi + seviye).
/// </summary>
[System.Serializable]
public class WeaponUpgradeEntry
{
    public string weaponName;
    public int upgradeLevel; // 0 = +0, 1 = +1, ..., 10 = +10
}

[System.Serializable]
public class WeaponSpecializationEntry
{
    public string weaponName;
    public string specializationChoiceId;
}

/// <summary>
/// Diske kaydedilecek tum kalici veri yapisi.
/// </summary>
[System.Serializable]

public class SaveData
{
    public int totalGold = 0;
    public int totalRunsPlayed = 0;
    public int bestRoomReached = 0;

    // Kalici yukseltme seviyeleri
    public int bonusMaxHealth = 0;
    public int bonusDamageMultiplier = 0;
    public int bonusTempoGain = 0;

    // Acilmis silahlar
    public List<string> unlockedWeapons = new List<string> { "Starting Weapon" };

    // Kusanilan silah
    public string equippedWeaponName = "Starting Weapon";

    // Silah yukseltme seviyeleri (her silah icin ayri)
    public List<WeaponUpgradeEntry> weaponUpgrades = new List<WeaponUpgradeEntry>();
    public List<WeaponSpecializationEntry> weaponSpecializations = new List<WeaponSpecializationEntry>();

    // Yeni progression state bloklari
    public PersistentResourceWalletState persistentResourceWallet = new PersistentResourceWalletState();
    public CoreProgressionState coreProgressionState = new CoreProgressionState();
    public WeaponProgressionState weaponProgressionState = new WeaponProgressionState();
    public PactContractState pactContractState = new PactContractState();

    // ── Eksen Bazlı Progression (Skill Tree) State ──
    public List<string> unlockedSkillNodeIds = new List<string>();
    public List<FormAffinityEntry> formAffinities = new List<FormAffinityEntry>();
    public List<AxisCommitmentEntry> axisCommitments = new List<AxisCommitmentEntry>();
    public List<TreeProgressionEntry> treeProgressions = new List<TreeProgressionEntry>();

    // ── Kahraman formu (Docs/design/form-sistemi.md) ──
    // Kayit basina bir kez secilir: "None" (secilmedi), "Human", "Demon". Metin olarak tutulur ki enum sirasi degisse de kayit bozulmasin.
    public string heroForm = "None";

    // ── Savas Okuyucu kalici profili (Docs/design/savas-okuyucu.md). Eski kayitta yoksa bos profil. ──
    public PlayerStyleProfile playerStyle = new PlayerStyleProfile();

    // ── Nabiz halkasi (prototip). Eski kayitta yoksa bos blok: bos steps = varsayilan halka, bos unlockedTokens = tum tokenlar acik. ──
    public PulseRingState pulseRing = new PulseRingState();

    /// <summary>
    /// Belirtilen silahın yükseltme seviyesini döndürür (0-9).
    /// </summary>
    public int GetWeaponLevel(string weaponName)
    {
        foreach (var entry in weaponUpgrades)
        {
            if (entry.weaponName == weaponName)
                return entry.upgradeLevel;
        }
        return 0;
    }

    /// <summary>
    /// Belirtilen silahın yükseltme seviyesini ayarlar.
    /// </summary>
    public void SetWeaponLevel(string weaponName, int level)
    {
        foreach (var entry in weaponUpgrades)
        {
            if (entry.weaponName == weaponName)
            {
                entry.upgradeLevel = level;
                return;
            }
        }
        // Yeni entry olustur
        weaponUpgrades.Add(new WeaponUpgradeEntry { weaponName = weaponName, upgradeLevel = level });
    }

    public string GetWeaponSpecializationChoice(string weaponName)
    {
        foreach (var entry in weaponSpecializations)
        {
            if (entry.weaponName == weaponName)
                return entry.specializationChoiceId;
        }

        return string.Empty;
    }

    public void SetWeaponSpecializationChoice(string weaponName, string specializationChoiceId)
    {
        foreach (var entry in weaponSpecializations)
        {
            if (entry.weaponName == weaponName)
            {
                entry.specializationChoiceId = specializationChoiceId;
                return;
            }
        }

        weaponSpecializations.Add(new WeaponSpecializationEntry
        {
            weaponName = weaponName,
            specializationChoiceId = specializationChoiceId
        });
    }

    public void EnsureProgressionState()
    {
        if (unlockedWeapons == null)
            unlockedWeapons = new List<string> { "Starting Weapon" };

        if (weaponUpgrades == null)
            weaponUpgrades = new List<WeaponUpgradeEntry>();

        if (weaponSpecializations == null)
            weaponSpecializations = new List<WeaponSpecializationEntry>();

        if (unlockedSkillNodeIds == null)
            unlockedSkillNodeIds = new List<string>();

        if (formAffinities == null)
            formAffinities = new List<FormAffinityEntry>();

        if (axisCommitments == null)
            axisCommitments = new List<AxisCommitmentEntry>();

        if (treeProgressions == null)
            treeProgressions = new List<TreeProgressionEntry>();

        if (persistentResourceWallet == null)
            persistentResourceWallet = new PersistentResourceWalletState();

        if (coreProgressionState == null)
            coreProgressionState = new CoreProgressionState();

        if (weaponProgressionState == null)
            weaponProgressionState = new WeaponProgressionState();

        if (pactContractState == null)
            pactContractState = new PactContractState();

        if (pulseRing == null)
            pulseRing = new PulseRingState();
        if (pulseRing.steps == null)
            pulseRing.steps = new List<string>();
        if (pulseRing.unlockedTokens == null)
            pulseRing.unlockedTokens = new List<string>();

        persistentResourceWallet.EnsureEntryExists(ProgressionResourceType.Gold);
        persistentResourceWallet.EnsureEntryExists(ProgressionResourceType.WeaponMaterial);
        persistentResourceWallet.EnsureEntryExists(ProgressionResourceType.SuccessBooster);
        persistentResourceWallet.EnsureEntryExists(ProgressionResourceType.CoreMaterial);
        persistentResourceWallet.EnsureEntryExists(ProgressionResourceType.SpecialTrophy);
    }
}

/// <summary>
/// Nabiz halkasi kaydi. Tokenlar enum sirasi degisse de bozulmasin diye metin (PulseTokenId adi) olarak tutulur.
/// </summary>
[System.Serializable]
public class PulseRingState
{
    public List<string> steps = new List<string>();
    public List<string> unlockedTokens = new List<string>();
}

// ── Skill Tree Save Yapıları ──

[System.Serializable]
public class FormAffinityEntry
{
    public string formId;
    public int affinity;
}

[System.Serializable]
public class AxisCommitmentEntry
{
    public string axisId;
    public bool isCommitted;
    public string commitmentNodeId = "";
    public string chosenRoute = "";
    public int highestUnlockedTier;
}
