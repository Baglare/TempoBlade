using System.Collections.Generic;
using UnityEngine;

public class RunManager : MonoBehaviour
{
    public static RunManager Instance { get; private set; }

    private readonly HashSet<string> clearedMiniBossEncounterIdsThisRun = new HashSet<string>();

    [Header("Run State")]
    public int roomsCleared = 0;

    [Tooltip("The reward the player chose from the previous room. Will be granted when this room is cleared.")]
    public RewardDefinitionSO pendingReward;

    [Tooltip("Context metadata for the pending reward. Used by the new reward skeleton while legacy rewards stay intact.")]
    public RunRewardContext pendingRewardContext = new RunRewardContext();

    [Tooltip("Oyuncunun son gectigi kapinin yonu (RewardDoor.DoorDirection int). -1 = ilk oda/belirtilmemis")]
    [HideInInspector] public int lastDoorDirection = -1;

    [Header("Room Progression")]
    [Tooltip("Odalar bu listedeki siraya gore oynanir. Son oda temizlendiginde oyun biter.")]
    public System.Collections.Generic.List<RoomSO> roomSequence;

    // ── Rota bolumu (run'a ozgu; RouteFlow doldurur, ResetRunData temizler) ──
    private readonly List<RoomSO> routeExtension = new List<RoomSO>();
    [HideInInspector] public bool routeStarted;
    [HideInInspector] public RouteSecondChoice routeSecondChoice = RouteSecondChoice.None;

    /// <summary>Ortak bolum (roomSequence) + bu run'da eklenen rota odalari.</summary>
    public int TotalRoomCount => (roomSequence != null ? roomSequence.Count : 0) + routeExtension.Count;

    public void AppendRouteRoom(RoomSO room)
    {
        if (room != null)
            routeExtension.Add(room);
    }

    private RoomSO GetRoomAt(int index)
    {
        int baseCount = roomSequence != null ? roomSequence.Count : 0;
        if (index < baseCount)
            return roomSequence[index];
        index -= baseCount;
        return index < routeExtension.Count ? routeExtension[index] : null;
    }

    public RoomSO GetNextRoom()
    {
        if (roomsCleared < TotalRoomCount)
            return RouteFlow.ResolveRoom(GetRoomAt(roomsCleared));
        return null;
    }

    public bool IsRunComplete()
    {
        return roomsCleared >= TotalRoomCount;
    }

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
        EditorTestFlow.Apply(this); // yalnizca Editor'de ve test akisi aciksa oda sirasini degistirir
    }

    [Header("Persistent Player Stats")]
    public bool isNewRun = true;
    public float savedMaxHealth = 100f;
    public float savedCurrentHealth = 100f;
    public float savedDamageMultiplier = 1.0f;
    public float savedTempo = 0f;
    private RunResourceBankState runResourceBank = new RunResourceBankState();

    // ── Run-yerel omurga durumu (kalici kayittan ayri; ResetRunData temizler, run sonunda EconomyManager.EndRun kalici envantere aktarir) ──
    [System.NonSerialized] public InventoryState runInventory = new InventoryState();
    [System.NonSerialized] public int runHumanHeartEvents;
    [System.NonSerialized] public bool runHumanHeartAwakened;
    /// <summary>
    /// Hazne (O14-O18) Tempo rezervi ve bekleme/kilit anlari (tek yer): odalar arasinda tasinir, run bitisinde
    /// (EconomyManager.EndRun) ve ResetRunData'da temizlenir; kalici kayda yazilmaz.
    /// </summary>
    [System.NonSerialized] public readonly HazneRunState runReserve = new HazneRunState();
    public float runTempoReserve { get { return runReserve.value; } }
    /// <summary>
    /// Edge ikinci dalga run durumu (Yutucu oz kesesi ve melez): odalar arasinda tasinir (tekli bossta onceki odanin ozu),
    /// run bitisinde (EconomyManager.EndRun) ve ResetRunData'da temizlenir; kalici kayda yazilmaz, sahne nesnesi tutmaz.
    /// </summary>
    [System.NonSerialized] public readonly EdgeRunState runEdge = new EdgeRunState();
    /// <summary>H10 Insanligin Son Kalesi run hakki harcandi mi (run-yerel; ResetRunData temizler, kalici kayda yazilmaz).</summary>
    [System.NonSerialized] public bool runLastBastionSpent;

    public RunModifierContext CurrentRunModifierContext { get; private set; } = PactContractService.BuildDefaultRunModifierContext();

    // Sahne arasinda oyunculari kaydetmek icin cagrilir
    public void SavePlayerState(PlayerCombat player, TempoManager tempoMgr)
    {
        if (player != null)
        {
            savedMaxHealth = player.maxHealth;
            savedCurrentHealth = player.currentHealth;
            savedDamageMultiplier = player.damageMultiplier;
        }

        if (tempoMgr != null)
            savedTempo = tempoMgr.tempo;

        // Save calisiyorsa, bu artik kesinlikle "Yeni Run" degildir.
        // Odadan odaya gecerken canin sifirlanmamasi icin bunu false yapiyoruz.
        isNewRun = false;
    }

    // Oyuncu olup oyunu bastan baslattiginda (Retry) verileri sifirlamak icin
    public void ResetRunData()
    {
        isNewRun = true;
        savedTempo = 0f;
        roomsCleared = 0;
        pendingReward = null;
        pendingRewardContext = new RunRewardContext();
        runResourceBank = new RunResourceBankState();
        runInventory = new InventoryState();
        runHumanHeartEvents = 0;
        runHumanHeartAwakened = false;
        runReserve.Clear();
        runEdge.Clear();
        runLastBastionSpent = false;
        if (EconomyManager.Instance != null)
            EconomyManager.Instance.ResetRunEndGuard(); // yeni run: bitis islemi yeniden yapilabilir
        CurrentRunModifierContext = PactContractService.BuildDefaultRunModifierContext();
        clearedMiniBossEncounterIdsThisRun.Clear();
        routeExtension.Clear();
        routeStarted = false;
        routeSecondChoice = RouteSecondChoice.None;
    }

    /// <summary>
    /// Mevcut odanin RoomSO verisini dondurur.
    /// </summary>
    public RoomSO GetCurrentRoomData()
    {
        if (RoomManager.Instance != null)
            return RoomManager.Instance.currentRoomData;
        return null;
    }

    // Yeni sahne yuklendiginde baslangic degerlerini set etmek icin cagrilir
    public void LoadPlayerState(PlayerCombat player, TempoManager tempoMgr)
    {
        UpgradeConfigSO upgradeConfig = player != null ? player.upgradeConfig : null;

        // Yeni run baslangicinda kalici meta bonuslar tek kaynak olan UpgradeConfigSO'dan okunur.
        if (isNewRun)
        {
            if (player != null)
            {
                if (SaveManager.Instance != null)
                {
                    SaveData saveData = SaveManager.Instance.data;
                    savedMaxHealth = upgradeConfig != null
                        ? upgradeConfig.GetMaxHealth(saveData.bonusMaxHealth)
                        : player.maxHealth;
                    savedDamageMultiplier = upgradeConfig != null
                        ? upgradeConfig.GetDamageMultiplier(saveData.bonusDamageMultiplier)
                        : player.damageMultiplier;
                }
                else
                {
                    savedMaxHealth = player.maxHealth;
                    savedDamageMultiplier = player.damageMultiplier;
                }

                savedCurrentHealth = savedMaxHealth;
            }

            if (tempoMgr != null)
            {
                savedTempo = 0f;

                if (SaveManager.Instance != null && upgradeConfig != null)
                {
                    SaveData saveData = SaveManager.Instance.data;
                    tempoMgr.tempoGainMultiplier = upgradeConfig.GetTempoGainMultiplier(saveData.bonusTempoGain);
                }
            }

            isNewRun = false;
        }

        if (player != null)
        {
            player.maxHealth = savedMaxHealth;
            player.currentHealth = savedCurrentHealth;
            player.damageMultiplier = savedDamageMultiplier;
            player.UpdateHealthUI();
        }

        if (tempoMgr != null)
        {
            tempoMgr.tempo = savedTempo;
            tempoMgr.InitializeLoadedState();
        }
    }

    // Oyuncu bir portaldan gectiginde cagrilir (RoomExitTrigger icinden)
    public void SetNextRewardContext(RewardDefinitionSO chosenReward, RunRewardContext rewardContext = null)
    {
        pendingReward = chosenReward;
        pendingRewardContext = rewardContext ?? RunRewardResolver.CreateContext(chosenReward, -1);
    }

    // Oda temizlendiginde cagrilir (RoomManager icinden)
    public void GrantPendingReward()
    {
        RewardDefinitionSO rewardToGrant = pendingReward;
        RunRewardContext rewardContext = pendingRewardContext ?? new RunRewardContext();
        AdvanceRoomProgress();

        if (rewardToGrant == null)
            return;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            var pCombat = player.GetComponent<PlayerCombat>();
            if (pCombat != null)
            {
                RunRewardApplier.ApplyReward(rewardToGrant, pCombat, rewardContext);
                pCombat.UpdateHealthUI();
            }
        }
    }

    public void AdvanceRoomProgress()
    {
        roomsCleared++;
        pendingReward = null;
        pendingRewardContext = new RunRewardContext();
    }

    public RunResourceBankState GetRunResourceBank()
    {
        if (runResourceBank == null)
            runResourceBank = new RunResourceBankState();

        return runResourceBank;
    }

    public void AddBankedResource(ProgressionResourceType resourceType, int amount)
    {
        if (amount <= 0)
            return;

        GetRunResourceBank().AddAmount(resourceType, amount);
    }

    public void SetRunModifierContext(RunModifierContext context)
    {
        CurrentRunModifierContext = context ?? PactContractService.BuildDefaultRunModifierContext();
    }

    public bool HasClearedMiniBossEncounterThisRun(string encounterId)
    {
        return !string.IsNullOrEmpty(encounterId) && clearedMiniBossEncounterIdsThisRun.Contains(encounterId);
    }

    public void MarkMiniBossEncounterClearedThisRun(string encounterId)
    {
        if (string.IsNullOrEmpty(encounterId))
            return;

        clearedMiniBossEncounterIdsThisRun.Add(encounterId);
    }
}
