using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>Skill tree calisma ayarlari (ilk oneriler; belge 13: respec bedeli acik).</summary>
[Serializable]
public class SkillTreeRuntimeRules
{
    /// <summary>Hub respec bedeli: iade edilen puan basina altin.</summary>
    public int respecGoldPerPoint = 50;
}

/// <summary>
/// Yeni skill tree'nin (belge 2, 4) calisma yoneticisi. Sahne/prefab kurulumu gerekmez: ilk sahne yuklenince kendiliginden
/// kurulur ve sahneler arasi yasar (DontDestroyOnLoad). Sorumluluklar:
///  - SaveData.skillTrees durumunu SaveManager uzerinden okur/yazar (durum her zaman SaveManager.data'dan taze okunur),
///  - SkillTreeRules'i sarar; duzenleme (Unlock/Respec/uzmanlasma) yalniz Hub sahnesinde,
///  - aktif formu (HeroFormState) SkillFormKind'a cevirir, aktif perk listesini PerkHooks'a verir,
///  - SkillXpLedger'i olgu yoluna baglar (Tempo kademesi + aktif form); XP canli olarak kayit durumuna yazilir (olumle
///    kaybolmaz), diske oda/run gecisinde ve duzenlemede yazilir,
///  - Hub'a donuste kazanilan seviyeler icin bekleyen bildirim yazar (HubNoticeUI gosterir).
/// Kalici (kayit) ve run durumu ayridir: run istatistigi yalniz defterde (bellekte) tutulur.
/// </summary>
[DefaultExecutionOrder(-30)]
public class SkillTreeManager : MonoBehaviour
{
    public static SkillTreeManager Instance { get; private set; }

    public SkillTreeRuntimeRules runtimeRules = new SkillTreeRuntimeRules();

    /// <summary>Skill tree durumu degisti (perk, uzmanlasma, seviye/puan, form).</summary>
    public event Action OnChanged;
    /// <summary>(agac, uygulanan isaretli XP).</summary>
    public event Action<string, int> OnXpGained;
    /// <summary>(agac, yeni seviye).</summary>
    public event Action<string, int> OnLevelUp;
    /// <summary>
    /// Panel acma istegi (duzenlenebilir mi). Arayuz fazi buna abone olur. Abone yokken hicbir sey olmaz (Tab zararsiz).
    /// </summary>
    public static event Action<bool> OnPanelRequested;

    /// <summary>Arayuz paneli acik mi (arayuz fazi yazar; duraklatma bekcileri okur).</summary>
    public static bool PanelOpen { get; private set; }

    // Davranisi olmayan perk (PerkRegistry'de kaydi yok) "bu dalgada etkin degil": satin alma kurali da reddeder.
    private readonly SkillTreeRules rules = new SkillTreeRules { behaviourCheck = PerkRegistry.Has };
    private SkillTreeSaveState sessionState;
    private SkillXpLedger ledger;
    private SkillTreeSaveState ledgerState;
    private readonly SkillFactProducers producers = new SkillFactProducers();
    private bool dirty;
    private bool runActive;
    private int lastRoomsCleared;
    private string lastSceneName = string.Empty;
    private readonly Dictionary<string, int> runLevelUps = new Dictionary<string, int>();
    private TempoBladeForm lastForm = TempoBladeForm.None;
    // Aktif perk listesinin hesaplandigi kayit nesnesi: ayni formla baska kayit yuklenince de yenilenir.
    private SkillTreeSaveState lastPerkState;

    /// <summary>Son biten run'in raporu (Hub'a donuste kaydedilir); yoksa null.</summary>
    public SkillRunReport LastRunReport { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        OnPanelRequested = null;
        PanelOpen = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap() { EnsureInstance(); }

    public static SkillTreeManager EnsureInstance()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("SkillTreeManager");
        DontDestroyOnLoad(go);
        return go.AddComponent<SkillTreeManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        if (transform.parent != null) transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        HeroFormState.OnFormChanged += HandleFormChanged;
        CombatCore.AddFactListener(HandleFact);
        producers.Enable();
        lastSceneName = SceneManager.GetActiveScene().name;
        if (IsGameplayScene(lastSceneName)) BeginRun();
        RefreshActivePerks();
    }

    private void OnDisable()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        HeroFormState.OnFormChanged -= HandleFormChanged;
        CombatCore.RemoveFactListener(HandleFact);
        producers.Disable();
        SaveIfDirty();
    }

    private void OnApplicationQuit() { SaveIfDirty(); }
    private void OnApplicationPause(bool paused) { if (paused) SaveIfDirty(); }

    private void Update()
    {
        float now = CombatCore.Now;
        PerkHooks.Tick(now, Time.deltaTime);
        if (!IsHubScene(lastSceneName)) producers.Tick(now);

        // Kayit disaridan degistiyse (yukleme, silme) form ve perk'ler yeniden hesaplanir. Ayni formla baska kayit
        // yuklenince form degismez: kayit nesnesinin kimligi de izlenir (eski kaydin perk'leri calismaya devam etmesin).
        if (HeroFormState.Current != lastForm || !ReferenceEquals(State, lastPerkState))
        {
            bool stateChanged = !ReferenceEquals(State, lastPerkState);
            RefreshActivePerks();
            if (stateChanged) OnChanged?.Invoke(); // defter bir sonraki olguda yeni kayda baglanir (Ledger)
        }

        // Eski panelin tusu: arayuz fazi gelene kadar yalniz istek olayi (abone yoksa etkisiz).
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame && !ModalUIManager.HasOpenModal
            && !GameplayInputBlock.Blocked)
            RequestOpenPanel(CanEdit);
    }

    // ───────────────────────── durum ─────────────────────────

    /// <summary>Gecerli kayit durumu: SaveManager varsa onun verisi, yoksa oturum ici durum.</summary>
    public SkillTreeSaveState State
    {
        get
        {
            SaveManager sm = SaveManager.Instance;
            if (sm != null && sm.data != null)
            {
                if (sm.data.skillTrees == null) sm.data.skillTrees = new SkillTreeSaveState();
                return sm.data.skillTrees;
            }
            if (sessionState == null) { sessionState = new SkillTreeSaveState(); sessionState.Ensure(); }
            return sessionState;
        }
    }

    public SkillTreeRules Rules { get { return rules; } }

    /// <summary>Duzenleme yalniz Hub'da (belge 2: her yerde inceleme, yalniz Hub'da duzenleme).</summary>
    public bool CanEdit { get { return IsHubScene(SceneManager.GetActiveScene().name); } }

    public SkillFormKind ActiveForm { get { return ToSkillForm(HeroFormState.Current); } }

    public static SkillFormKind ToSkillForm(TempoBladeForm f)
    {
        switch (f)
        {
            case TempoBladeForm.Human: return SkillFormKind.Human;
            case TempoBladeForm.Demon: return SkillFormKind.Demon;
            default: return SkillFormKind.None;
        }
    }

    public int GetLevel(string treeId) { return rules.GetLevel(State, treeId); }
    public int GetXp(string treeId) { return rules.GetXp(State, treeId); }
    public int GetAvailablePoints(string treeId) { return rules.AvailablePoints(State, treeId); }
    public int GetSpentPoints(string treeId) { return rules.SpentPoints(State, treeId); }
    public int GetTotalPoints(string treeId) { return rules.TotalPoints(State, treeId); }

    /// <summary>Kazanilmis perk acik mi (pasif formun perk'i de "acik" sayilir; aktif mi icin IsPerkActive).</summary>
    public bool Has(string perkId)
    {
        PerkDef d = PerkCatalog.Get(perkId);
        if (d == null) return false;
        SkillPerkBook b = State.Book(d.tree);
        return b != null && b.Has(perkId);
    }

    /// <summary>Su an oynanista calisan perk'ler (implemented, kayitli, aktif formun agaci).</summary>
    public IReadOnlyList<string> ActivePerkIds { get { return PerkHooks.ActivePerkIds; } }

    public bool IsPerkActive(string perkId) { return PerkHooks.IsActive(perkId); }

    /// <summary>Perk bu dalgada oynanista calisiyor mu (katalog bayragi + PerkRegistry kaydi). Degilse satin alinamaz.</summary>
    public bool IsPerkLive(string perkId) { return rules.IsLive(PerkCatalog.Get(perkId)); }

    // ───────────────────────── duzenleme ─────────────────────────

    public UnlockReason CanUnlock(string perkId) { return rules.CanUnlock(State, perkId, ActiveForm, CanEdit); }

    public UnlockReason Unlock(string perkId)
    {
        UnlockReason r = rules.Unlock(State, perkId, ActiveForm, CanEdit);
        if (r == UnlockReason.Ok) CommitEdit();
        return r;
    }

    public bool SetActiveSpec(string treeId, string specId)
    {
        SkillPerkBook b = State.Book(treeId);
        string before = b != null ? b.activeSpecId : null;
        bool ok = rules.SetActiveSpec(State, treeId, specId, ActiveForm, CanEdit);
        if (ok && b != null && b.activeSpecId != before) CommitEdit();
        return ok;
    }

    /// <summary>S10: plan parmak izi (onay penceresi acilirken alinir).</summary>
    public string PlanFingerprint() => State.Fingerprint();

    /// <summary>S10 toplu onay: hepsi ya da hicbiri; tek kayit yazimi. Normal tekli alim (Unlock) aynen surer.</summary>
    public SkillTreeRules.BatchOutcome UnlockBatch(IList<string> perkIds, string expectedFingerprint, out List<string> bought, out PlanResult plan)
    {
        SkillTreeRules.BatchOutcome r = rules.UnlockBatch(State, perkIds, ActiveForm, CanEdit, expectedFingerprint, out bought, out plan);
        if (r == SkillTreeRules.BatchOutcome.Ok) CommitEdit();
        return r;
    }

    public PlanResult Simulate(IList<string> perkIds, bool atMaxLevel)
    {
        return rules.Simulate(State, perkIds, ActiveForm, atMaxLevel);
    }

    /// <summary>Respec bedeli (altin) = iade edilecek puan x runtimeRules.respecGoldPerPoint.</summary>
    public int RespecCost(string treeId)
    {
        return PerkMath.RespecCost(rules.SpentPoints(State, treeId), runtimeRules.respecGoldPerPoint);
    }

    /// <summary>Hub'da ucretli respec. Donus: iade edilen puan; olmadiysa -1 ve neden.</summary>
    public int Respec(string treeId, out string reason)
    {
        reason = string.Empty;
        if (!CanEdit) { reason = "Ağaçlar yalnız Hub'da düzenlenebilir."; return -1; }
        int points = rules.SpentPoints(State, treeId);
        if (points <= 0) { reason = "Bu ağaçta iade edilecek puan yok."; return -1; }
        int cost = PerkMath.RespecCost(points, runtimeRules.respecGoldPerPoint);
        SaveManager sm = SaveManager.Instance;
        if (cost > 0)
        {
            if (sm == null || sm.data == null) { reason = "Kayıt bulunamadı."; return -1; }
            // Gercek cuzdan bakiyesi (totalGold aynasi degil): ayna ile cuzdan ayrissa da ucretsiz iade olmaz.
            if (!ProgressionResourceWalletService.HasPersistentAmount(ProgressionResourceType.Gold, cost))
            { reason = $"Yetersiz altın ({cost} gerekli)."; return -1; }
            // Once harcama: perk iadesi yalniz basarili harcamadan sonra (yazma sonda tek kayit).
            if (!sm.SpendGold(cost, false)) { reason = $"Yetersiz altın ({cost} gerekli)."; return -1; }
        }
        int refunded = rules.Respec(State, treeId, ActiveForm, true);
        if (refunded < 0)
        {
            // Iade olmadi: harcanan altin geri verilir (kayit yazilmadan).
            if (cost > 0) ProgressionResourceWalletService.AddPersistentResource(ProgressionResourceType.Gold, cost, false);
            reason = "Bu ağaç şu an sıfırlanamaz.";
            return -1;
        }
        CommitEdit();
        return refunded;
    }

    /// <summary>
    /// Catlak Ayna (HeroFormSwap): eski formun agacindaki perk'ler silinir, form puanlari iade olur, ortak seviye korunur.
    /// Form degistirme esyasinin kendisi mesru bir duzenlemedir; sahneden bagimsiz uygulanir.
    /// </summary>
    public int ReleaseFormPerks(TempoBladeForm oldForm)
    {
        return ReleaseFormPerks(oldForm, true);
    }

    /// <summary>
    /// save false: perk iadesi yalniz bellekte uygulanir ve kirli isaretlenir; cagiran (HeroFormSwap) altin, iade ve form
    /// degisimini tek kayit isleminde yazar.
    /// </summary>
    public int ReleaseFormPerks(TempoBladeForm oldForm, bool save)
    {
        int released = rules.ReleaseFormPerks(State, ToSkillForm(oldForm), true);
        if (released < 0) return released;
        if (save) CommitEdit();
        else dirty = true;
        return released;
    }

    /// <summary>Arayuz icin tek giris noktasi: panel acma istegi olayini yayinlar.</summary>
    public static void RequestOpenPanel(bool editable)
    {
        if (SaveSandbox.Active) return; // panel plan/gorulen/favori bilgisini PlayerPrefs'e yazar
        OnPanelRequested?.Invoke(editable);
    }

    /// <summary>Arayuz fazi paneli acip kapatinca yazar (PauseManager okur).</summary>
    public static void SetPanelOpen(bool open) { PanelOpen = open; }

    private void CommitEdit()
    {
        dirty = true;
        SaveIfDirty();
        RefreshActivePerks();
        OnChanged?.Invoke();
    }

    /// <summary>Kirli durumu yazar. dirty yalniz basarili yazmadan sonra temizlenir (gecici hata sonraki geciste yeniden dener).</summary>
    public bool SaveIfDirty()
    {
        if (!dirty) return true;
        SaveManager sm = SaveManager.Instance;
        if (sm == null) return false;
        if (!sm.TrySave()) return false;
        dirty = false;
        return true;
    }

    /// <summary>Kalici durum degisti (gizli sinerji kesfi vb.): sonraki oda gecisinde ya da cikista yazilir.</summary>
    public void MarkDirty() { dirty = true; }

    /// <summary>Tek kayit islemi tamamlandi (cagiran yazdi): yazma basariliysa kirli bayrak temizlenir.</summary>
    public void NotifySavedExternally(bool success)
    {
        if (success) dirty = false;
        else dirty = true;
    }

    // ───────────────────────── aktif perk'ler ─────────────────────────

    private void HandleFormChanged(TempoBladeForm previous, TempoBladeForm current)
    {
        RefreshActivePerks();
        OnChanged?.Invoke();
    }

    public void RefreshActivePerks()
    {
        lastForm = HeroFormState.Current;
        bool stateChanged = lastPerkState != null && !ReferenceEquals(State, lastPerkState);
        lastPerkState = State;
        SkillFormKind form = ToSkillForm(lastForm);
        List<string> unlocked = rules.ActivePerks(State, form);
        PerkHooks.SetActivePerks(PerkRegistry.FilterActivatable(unlocked, form), stateChanged);
    }

    // ───────────────────────── XP ─────────────────────────

    private SkillXpLedger Ledger
    {
        get
        {
            SkillTreeSaveState s = State;
            if (ledger == null || !ReferenceEquals(ledgerState, s))
            {
                // Kayit yeniden yuklendi: defter yeni duruma baglanir (run istatistigi yeniden baslar).
                if (ledger != null) ledger.OnXp -= HandleXp;
                ledgerState = s;
                ledger = new SkillXpLedger(s, rules);
                ledger.OnXp += HandleXp;
                // V3 P7 yogunluk odulu: kucultulen dalganin dusmani olumde oda payini tasir.
                ledger.KillXpScale = f => f.subject is EnemyBase e ? e.DensityRewardScale : 1f;
                // V3 P9 (rakip, hamle) XP tekrar anahtari: hamle adi tehdit defterinden.
                ledger.AttackKeyOf = f =>
                {
                    ThreatRecord r = f.threatId != 0 ? CombatCore.Threats.Get(f.threatId) : null;
                    return r != null ? r.info.attackKey : null;
                };
            }
            return ledger;
        }
    }

    private void HandleFact(CombatFact fact)
    {
        // Hub'daki egitim/kukla dovusu kalici XP vermez (belge 4.1).
        if (IsHubScene(lastSceneName)) return;
        int tier = TempoManager.Instance != null ? (int)TempoManager.Instance.CurrentTier : 0;
        Ledger.Handle(fact, ActiveForm, tier);
    }

    private void HandleXp(SkillXpEvent e)
    {
        if (e.applied != 0)
        {
            dirty = true;
            OnXpGained?.Invoke(e.treeId, e.applied);
        }
        if (e.leveledUp)
        {
            int level = rules.GetLevel(State, e.treeId);
            // Ortak form havuzu: iki form agaci ayni seviyeyi paylasir; bildirim bir kez.
            string key = SkillTreeIds.IsFormTree(e.treeId) ? SkillTreeIds.Human : e.treeId;
            runLevelUps[key] = level;
            OnLevelUp?.Invoke(e.treeId, level);
            OnChanged?.Invoke();
        }
    }

    /// <summary>Su anki run'in raporu (her cagrida yeni nesne).</summary>
    public SkillRunReport BuildRunReport() { return Ledger.BuildReport(); }

    // ───────────────────────── sahne / run ─────────────────────────

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        string name = scene.name;

        if (IsHubScene(name) && runActive) EndRun();
        if (IsGameplayScene(name))
        {
            RunManager rm = RunManager.Instance;
            int cleared = rm != null ? rm.roomsCleared : 0;
            bool restarted = rm != null && cleared < lastRoomsCleared;
            if (!runActive || restarted) BeginRun();
            lastRoomsCleared = cleared;
        }

        Ledger.ResetEncounter();
        producers.ResetEncounter();
        PerkHooks.RoomStarted();
        lastSceneName = name;
        // Oda gecisi: kazanilan XP diske yazilir (her olguda degil).
        SaveIfDirty();
        RefreshActivePerks();
    }

    private void BeginRun()
    {
        runActive = true;
        lastRoomsCleared = 0;
        runLevelUps.Clear();
        Ledger.ResetRun();
    }

    private void EndRun()
    {
        runActive = false;
        LastRunReport = Ledger.BuildReport();
        WriteLevelNotices();
        dirty = true;
    }

    /// <summary>Run'da kazanilan seviyeler icin Hub bildirimi (HubNoticeUI bekleyen bildirimleri gosterir).</summary>
    private void WriteLevelNotices()
    {
        SaveManager sm = SaveManager.Instance;
        if (runLevelUps.Count == 0 || sm == null || sm.data == null) { runLevelUps.Clear(); return; }
        if (sm.data.pendingNotices == null) sm.data.pendingNotices = new List<string>();
        foreach (var kv in runLevelUps)
        {
            string name = SkillTreeIds.IsFormTree(kv.Key) ? "Form" : SkillTreeIds.TreeDisplayName(kv.Key);
            int points = rules.AvailablePoints(State, kv.Key);
            sm.data.pendingNotices.Add($"{name} ağacı {kv.Value}. seviyeye ulaştı. Harcanabilir puan: {points}.");
        }
        runLevelUps.Clear();
    }

    public static bool IsHubScene(string sceneName)
    {
        return !string.IsNullOrEmpty(sceneName) && sceneName.IndexOf("hub", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static bool IsGameplayScene(string sceneName)
    {
        return !string.IsNullOrEmpty(sceneName) && sceneName.IndexOf("gameplay", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
