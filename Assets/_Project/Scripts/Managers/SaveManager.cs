using UnityEngine;
using System;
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

    /// <summary>Bu nesne sabit deneme profiliyle mi acildi (SaveSandbox).</summary>
    public bool IsSandboxed { get; private set; }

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

        // Yalitim bu nesneye islenir: bellekteki veri deneme profiliyse bu nesne hicbir zaman diske yazmaz.
        IsSandboxed = SaveSandbox.Active;

        // Klasor yoksa olustur
        if (!IsSandboxed && !Directory.Exists(SaveDirectory))
        {
            Directory.CreateDirectory(SaveDirectory);
        }

        Load(); // Oyun acildiginda mevcut kaydi oku
    }

    // ===================== SAVE =====================
    public void Save()
    {
        TrySave();
    }

    /// <summary>Kaydi diske yazar; donus yazmanin basarisi (engelli ya da hatali yazma false).</summary>
    public bool TrySave()
    {
        EnsureDataIntegrity(false);
        if (IsSandboxed || SaveSandbox.Active) return true; // yalitim: degisiklik yalniz bellekte kalir
        if (writesBlocked)
        {
            // Okunamayan ve kenara alinamayan (ornegin baska bir surecin kilitledigi) kaydin ustune yazilmaz.
            if (File.Exists(SaveFilePath))
            {
                Debug.LogWarning("[SaveManager] Mevcut kayit korunuyor; bu oturumda diske yazilmiyor.");
                return false;
            }
            writesBlocked = false;
        }
        string json = JsonUtility.ToJson(data, true); // prettyPrint = true
        try
        {
            // Once gecici dosyaya yazilir, sonra yerine gecirilir: yarim kalan yazma eski kaydi bozmaz.
            SaveFileIO.WriteAtomic(SaveFilePath, json);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("[SaveManager] Kayit yazilamadi: " + e.Message);
            return false;
        }
    }

    // Okunamayan/yedeklenemeyen bir kaydin ustune yazmayi engeller (Load ayarlar).
    private bool writesBlocked;

    // ===================== LOAD =====================
    public void Load()
    {
        if (IsSandboxed || SaveSandbox.Active)
        {
            LoadSandboxProfile();
            return;
        }

        SaveData loaded = null;
        string path = SaveFilePath;
        writesBlocked = false;
        SaveFileIO.RecoverInterruptedWrite(path);

        if (File.Exists(path))
        {
            bool parsed = false;
            string parseError = string.Empty;
            if (SaveFileIO.TryRead(path, out string json))
            {
                try
                {
                    loaded = JsonUtility.FromJson<SaveData>(json);
                    parsed = loaded != null;
                }
                catch (Exception e)
                {
                    loaded = null;
                    parseError = e.Message;
                }
            }
            else
            {
                parseError = "dosya okunamadi";
            }

            if (!parsed)
            {
                // Bozuk kayit sessizce ezilmez: yanina tasinir, oyun yeni kayitla acilir.
                string moved = SaveFileIO.Quarantine(path);
                Debug.LogWarning("[SaveManager] Kayit dosyasi okunamadi (" + parseError + "). " +
                                 (moved != null ? "Bozuk dosya sunun yanina tasindi: " + moved : "Bozuk dosya tasinamadi.") +
                                 " Yeni kayitla devam ediliyor.");
                loaded = null;
                if (moved == null && File.Exists(path))
                    writesBlocked = true; // dosya yerinde duruyor: bu oturumda ustune yazma
            }
        }

        bool needsMigration = false;
        int oldVersion = 0;
        if (loaded == null)
        {
            data = CreateNewSaveData(); // Ilk kez oynaniyor (ya da kayit bozuktu), temiz veri
        }
        else
        {
            data = loaded;
            needsMigration = SaveMigrations.NeedsMigration(data);
            oldVersion = data.saveVersion;
        }

        // Surum gecisi bir sey yazmadan once asil dosya yedeklenir (varsa mevcut yedek ezilmez).
        if (needsMigration)
        {
            string backupPath = Path.Combine(SaveDirectory, "save.v" + oldVersion + ".bak.json");
            SaveFileIO.Backup(path, backupPath);
            if (!File.Exists(backupPath))
            {
                // Yedek alinamadiysa surum gecisi diske yazilmaz; oyun bellekteki tasinmis veriyle surer.
                Debug.LogError("[SaveManager] Surum gecisi oncesi yedek alinamadi; kayit bu oturumda diske yazilmayacak.");
                writesBlocked = true;
            }
        }

        EnsureDataIntegrity(true);

        if (needsMigration)
        {
            List<string> notices = SaveMigrations.Apply(data);
            if (notices.Count > 0)
                data.pendingNotices.AddRange(notices);
            Debug.Log("[SaveManager] Kayit v" + oldVersion + " -> v" + SaveMigrations.CurrentVersion + " tasindi.");
            Save();
        }

        HeroFormState.SyncFromSave();
    }

    /// <summary>Yalitim: diske dokunmadan sabit deneme profili (sabit tohum, form secilmemis).</summary>
    private void LoadSandboxProfile()
    {
        IsSandboxed = true;
        SaveData trial = new SaveData { saveSeed = SaveSandbox.TrialSeed };
        SaveMigrations.InitializeNewSave(trial);
        data = trial;
        EnsureDataIntegrity(false);
        HeroFormState.SyncFromSave();
    }

    // ===================== DELETE =====================
    public void DeleteSave()
    {
        if (IsSandboxed || SaveSandbox.Active)
        {
            LoadSandboxProfile();
            return;
        }
        if (File.Exists(SaveFilePath))
        {
            File.Delete(SaveFilePath);
        }
        data = CreateNewSaveData();
        EnsureDataIntegrity(false);
        HeroFormState.SyncFromSave();
    }

    /// <summary>Yepyeni kayit: guncel surum, tohum, baslangic tokenlari.</summary>
    private static SaveData CreateNewSaveData()
    {
        SaveData fresh = new SaveData();
        SaveMigrations.InitializeNewSave(fresh);
        return fresh;
    }

    // ===================== HELPERS =====================
    public void AddGold(int amount)
    {
        ProgressionResourceWalletService.AddPersistentResource(ProgressionResourceType.Gold, amount);
    }

    public bool SpendGold(int amount)
    {
        return SpendGold(amount, true);
    }

    /// <summary>Gercek cuzdandan harcar; saveImmediately false ise cagiran tek kayit isleminde yazar.</summary>
    public bool SpendGold(int amount, bool saveImmediately)
    {
        bool spent = ProgressionResourceWalletService.SpendPersistentResource(ProgressionResourceType.Gold, amount, saveImmediately);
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
    // Kayit surumu. Bilerek baslangic degeri YOK: JsonUtility eksik anahtarda alan baslangic degerini korur,
    // eski dosyalar 0 okunmali (SaveMigrations.CurrentVersion'a kadar tasinir).
    public int saveVersion;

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

    // ── Omurga dalgasi (surum 1) ──
    public int saveSeed;                       // kayit basina sabit tohum (0 = henuz uretilmedi)
    public int dayIndex;                       // tamamlanan (terk edilmeyen) run sayisina bagli gun sayaci
    public int shopStockDay;                   // dukkan stokunun son yenilendigi gun
    public List<string> shopPurchasedSlots = new List<string>(); // bu stokta satin alinan yuvalar
    public InventoryState inventory = new InventoryState();
    public PulseRingState humanRing = new PulseRingState();
    public int humanHeartEvents;
    public bool humanHeartAwakened;
    public List<string> pendingNotices = new List<string>();   // oyuncuya gosterilecek bekleyen bildirimler

    // ── Skill tree v2 (surum 2): 4 temel agac + ortak form havuzu. Eski treeProgressions/unlockedSkillNodeIds yalniz geri donus icin tutulur. ──
    public SkillTreeSaveState skillTrees = new SkillTreeSaveState();

    // ── Bestekar (C07 Cift Yorum, C10 Buyuk Beste): Hub'da Kalip Defteri'nden secilir. Eski kayitta yoksa bos blok. ──
    public ComposerSaveState composer = new ComposerSaveState();

    // ── Gizli Sinerjiler (belge 5.1): ilk tetiklenmede kesfedilir, Hub Arsivi / Muhur Sunagi listesi okur. Eski kayitta bos. ──
    public HiddenSynergySaveState synergies = new HiddenSynergySaveState();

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

        if (shopPurchasedSlots == null)
            shopPurchasedSlots = new List<string>();

        if (inventory == null)
            inventory = new InventoryState();
        inventory.Sanitize();

        if (humanRing == null)
            humanRing = new PulseRingState();
        if (humanRing.steps == null)
            humanRing.steps = new List<string>();
        if (humanRing.unlockedTokens == null)
            humanRing.unlockedTokens = new List<string>();

        if (pendingNotices == null)
            pendingNotices = new List<string>();

        if (skillTrees == null)
            skillTrees = new SkillTreeSaveState();
        skillTrees.Ensure();
        // Gecersiz perk kitabi (bilinmeyen/yanlis agac/uzmanlasma disi/on kosulsuz/puan asimi) dusuruldu: bir kez gunluge.
        // Ensure tekrar cagrilsa da temizlenmis durumda yeni bir sey dusmez.
        if (skillTrees.lastDropped != null && skillTrees.lastDropped.Count > 0)
            Debug.LogWarning("[SaveData] Skill tree kaydindan gecersiz perk'ler dusuruldu: " + string.Join(", ", skillTrees.lastDropped));

        if (composer == null)
            composer = new ComposerSaveState();
        composer.Ensure();

        if (synergies == null)
            synergies = new HiddenSynergySaveState();
        synergies.Ensure();

        persistentResourceWallet.EnsureEntryExists(ProgressionResourceType.Gold);
        persistentResourceWallet.EnsureEntryExists(ProgressionResourceType.WeaponMaterial);
        persistentResourceWallet.EnsureEntryExists(ProgressionResourceType.SuccessBooster);
        persistentResourceWallet.EnsureEntryExists(ProgressionResourceType.CoreMaterial);
        persistentResourceWallet.EnsureEntryExists(ProgressionResourceType.SpecialTrophy);
    }
}

/// <summary>
/// Kesfedilen gizli sinerjiler (SaveData.synergies; eklemeli alan, surum artmaz, eski kayitta bos). Bilinmeyen kimlik
/// silinmez (ileride eklenecek sinerjiler icin), bos ve tekrar eden satirlar temizlenir. Ensure idempotenttir.
/// </summary>
[System.Serializable]
public class HiddenSynergySaveState
{
    public List<string> discovered = new List<string>();

    public void Ensure()
    {
        if (discovered == null) discovered = new List<string>();
        var seen = new HashSet<string>();
        for (int i = 0; i < discovered.Count; i++)
        {
            string s = discovered[i];
            if (string.IsNullOrEmpty(s) || !seen.Add(s)) { discovered.RemoveAt(i); i--; }
        }
    }

    public bool IsDiscovered(string id)
    {
        return !string.IsNullOrEmpty(id) && discovered != null && discovered.Contains(id);
    }

    /// <summary>Ilk kesif: listeye yazar ve true dondurur; zaten kesfedildiyse ya da kimlik bossa false (degisiklik yok).</summary>
    public bool MarkDiscovered(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        if (discovered == null) discovered = new List<string>();
        if (discovered.Contains(id)) return false;
        discovered.Add(id);
        return true;
    }
}

/// <summary>
/// Bestekar uzmanlasmasinin Hub secimleri (eklemeli alan, surum artmaz; eski kayitta bos):
///  alternates: "kalipKimligi:notaDizisi" (C07; dizi ComposerRules.Encode). Gecersiz/eskimis secim okunurken yok sayilir.
///  suites: "silahTuru|kimlik1,kimlik2,kimlik3" (C10; silah turu basina bir beste).
/// </summary>
[System.Serializable]
public class ComposerSaveState
{
    public List<string> alternates = new List<string>();
    public List<string> suites = new List<string>();

    public void Ensure()
    {
        if (alternates == null) alternates = new List<string>();
        if (suites == null) suites = new List<string>();
        // Bozuk satirlari ve tekrarlari temizle (idempotent).
        Dedupe(alternates, ':');
        Dedupe(suites, '|');
    }

    private static void Dedupe(List<string> lines, char sep)
    {
        var seen = new HashSet<string>();
        for (int i = lines.Count - 1; i >= 0; i--)
        {
            string l = lines[i];
            int k = string.IsNullOrEmpty(l) ? -1 : l.LastIndexOf(sep);
            if (k <= 0 || k >= l.Length - 1) { lines.RemoveAt(i); continue; }
            if (!seen.Add(l.Substring(0, k))) lines.RemoveAt(i); // son yazilan kazanir (sondan gidiyoruz)
        }
    }

    /// <summary>Kalip icin kayitli alternatif dizi metni (yoksa null).</summary>
    public string GetAlternate(string patternId)
    {
        if (string.IsNullOrEmpty(patternId) || alternates == null) return null;
        string prefix = patternId + ":";
        for (int i = alternates.Count - 1; i >= 0; i--)
            if (alternates[i] != null && alternates[i].StartsWith(prefix, System.StringComparison.Ordinal)) return alternates[i].Substring(prefix.Length);
        return null;
    }

    /// <summary>Alternatifi yazar; notes bos/null ise secimi kaldirir (asil diziye doner).</summary>
    public void SetAlternate(string patternId, string notes)
    {
        if (string.IsNullOrEmpty(patternId)) return;
        Ensure();
        string prefix = patternId + ":";
        alternates.RemoveAll(l => l != null && l.StartsWith(prefix, System.StringComparison.Ordinal));
        if (!string.IsNullOrEmpty(notes)) alternates.Add(prefix + notes);
    }

    /// <summary>Silah turunun bestesi (yoksa bos liste).</summary>
    public List<string> GetSuite(string weaponKey)
    {
        var res = new List<string>();
        if (string.IsNullOrEmpty(weaponKey) || suites == null) return res;
        string prefix = weaponKey + "|";
        for (int i = suites.Count - 1; i >= 0; i--)
        {
            string l = suites[i];
            if (l == null || !l.StartsWith(prefix, System.StringComparison.Ordinal)) continue;
            foreach (string id in l.Substring(prefix.Length).Split(','))
                if (!string.IsNullOrEmpty(id)) res.Add(id);
            break;
        }
        return res;
    }

    public void SetSuite(string weaponKey, IList<string> ids)
    {
        if (string.IsNullOrEmpty(weaponKey)) return;
        Ensure();
        string prefix = weaponKey + "|";
        suites.RemoveAll(l => l != null && l.StartsWith(prefix, System.StringComparison.Ordinal));
        if (ids != null && ids.Count > 0) suites.Add(prefix + string.Join(",", ids));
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
