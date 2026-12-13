using System.Collections.Generic;
using UnityEngine;

public class RunManager : MonoBehaviour
{
    public static RunManager Instance { get; private set; }


    [Header("Run State")]
    public int roomsCleared = 0;

    [Tooltip("The reward the player chose from the previous room. Will be granted when this room is cleared.")]
    public RewardDefinitionSO pendingReward;

    [Tooltip("Context metadata for the pending reward. Used by the new reward skeleton while legacy rewards stay intact.")]
    public RunRewardContext pendingRewardContext = new RunRewardContext();

    [Tooltip("Oyuncunun son gectigi kapinin yonu (RewardDoor.DoorDirection int). -1 = ilk oda/belirtilmemis")]
    [HideInInspector] public int lastDoorDirection = -1;

    [Header("Room Progression")]
    [Tooltip("Odalar bu listedeki siraya gore oynanir. Ana kosuda ortak bolum RouteChapterSO.commonRooms'tan gelir " +
             "(RouteFlow.ApplyCommonSection); sahnedeki liste yalniz rota verisi yoksa kullanilir.")]
    public System.Collections.Generic.List<RoomSO> roomSequence;

    // ── Rota bolumu (run'a ozgu; RouteFlow doldurur, ResetRunData temizler) ──
    private readonly List<RoomSO> routeExtension = new List<RoomSO>();
    [HideInInspector] public bool routeStarted;
    [HideInInspector] public RouteSecondChoice routeSecondChoice = RouteSecondChoice.None;
    /// <summary>Hat 3F: ebeveyn Pencere sonuclari ve faz 2 saklanma sayisi (run'a ozgu).</summary>
    [HideInInspector] public ParentRunRecord parentRecord = new ParentRunRecord();

    /// <summary>Ortak bolum (roomSequence) + bu run'da eklenen rota odalari.</summary>
    public int TotalRoomCount => (roomSequence != null ? roomSequence.Count : 0) + routeExtension.Count;

    public void AppendRouteRoom(RoomSO room)
    {
        if (room != null)
            routeExtension.Add(room);
    }

    /// <summary>Plandaki oda (ortak bolum + rota uzantisi); yoksa null. internal: Developer Mode plani salt okur.</summary>
    internal RoomSO GetRoomAt(int index)
    {
        int baseCount = roomSequence != null ? roomSequence.Count : 0;
        if (index < baseCount)
            return roomSequence[index];
        index -= baseCount;
        return index < routeExtension.Count ? routeExtension[index] : null;
    }

    // ── K35: run'a ozgu oda yerine gecme (Elyra'nin mahallesi). Yalniz ayni siradaki odanin yerine oynar; toplam oda sayisi
    // ve diger odalar degismez. ElyraMahalle gorev kapisi secilince yazar, ResetRunData temizler; kalici kayda yazilmaz.
    private int detourIndex = -1;
    private RoomSO detourRoom;
    public int DetourIndex => detourIndex;
    public RoomSO DetourRoom => detourRoom;

    public void SetDetour(int index, RoomSO room)
    {
        if (room == null || index < roomsCleared || index >= TotalRoomCount) return;
        detourIndex = index;
        detourRoom = room;
    }

    public RoomSO GetNextRoom()
    {
        if (detourRoom != null && roomsCleared == detourIndex && roomsCleared < TotalRoomCount)
            return detourRoom;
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
        RouteFlow.ApplyCommonSection(this); // ortak bolum veriden (Docs/design/kosu-yapisi.md)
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

    // ── Karsilasma tohumu (K25; run'a ozgu, kalici kayda yazilmaz) ──
    private int encounterSeed;
    private bool encounterSeedReady;

    /// <summary>
    /// Test / tekrar uretim: doluysa butun kosular bu karsilasma tohumuyla kosar (EncounterSeed bunu dondurur); null = her
    /// kosu kendi tohumunu uretir. Kalici degildir; Play oturumu basinda temizlenir.
    /// </summary>
    public static int? EncounterSeedPin;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEncounterSeedPin() { EncounterSeedPin = null; RunRng.ReplaySeed = null; }

    /// <summary>
    /// Bu kosunun karsilasma tohumu: oda yogunluk planinin (nadir kalabalik, duello, duellocu secimi) zarlarini besler
    /// (EncounterDensityLayer.BuildRoomPlan). Kosunun ilk odasinda uretilir, kosu boyunca sabittir, ResetRunData ile
    /// dusurulur (sonraki kosu yenisini uretir). Ayni tohum + ayni oda + ayni sira ayni plani verir; oda sirasi, boss ve
    /// rota tohumdan etkilenmez. Uretilen deger loga yazilir; ayni kosuyu yeniden kurmak icin EncounterSeedPin'e verilir.
    /// Otomasyon (batchmode Play denemeleri) ve kayit yalitimi (SaveSandbox: dilim, derleme yoklamasi) sabit tohumla
    /// (EncounterDensity.FixedRunSeed) kosar: oralarda oda kurulumu kosudan kosuya degismez. UnityEngine.Random kullanilmaz.
    /// </summary>
    public int EncounterSeed
    {
        get
        {
            if (EncounterSeedPin.HasValue)
                return EncounterSeedPin.Value;
            if (!encounterSeedReady)
            {
                bool automation = Application.isBatchMode || (SaveSandbox.Active && !SaveSandbox.DevSession); // Developer Mode oturumu normal zar kullanir (S17: RNG denetimi ayrica)
                encounterSeed = EncounterDensity.NewRunSeed(automation, SaveMigrations.CreateRandomSeed());
                encounterSeedReady = true;
                Debug.Log("[RunManager] Karsilasma tohumu: " + encounterSeed + (automation ? " (sabit: otomasyon / yalitim)" : ""));
            }
            return encounterSeed;
        }
    }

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
        SealBoonRun.ResetRun(); // Muhurdar armaganlari yalniz kosu ici
        IndirectKillCredit.OnRunReset(); // onceki kosunun bekleyen dolayli oldurme odulu yeni kosuya tasinmaz
        LootBehaviourTracker.OnRunReset(); // K23: yeniden oynatma tohumu varsa ganimet akisi ondan
        PulseHeartCommit.ClearMemory(); // Nabiz halka hafizasi (konum, yon) kosuya aittir: yeni kosu ileri yonde bastan baslar (K18)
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
        encounterSeedReady = false; // yeni kosu kendi karsilasma tohumunu ilk odasinda uretir (K25)
        if (EconomyManager.Instance != null)
            EconomyManager.Instance.ResetRunEndGuard(); // yeni run: bitis islemi yeniden yapilabilir
        CurrentRunModifierContext = PactContractService.BuildDefaultRunModifierContext();
        routeExtension.Clear();
        detourIndex = -1; // K35: gorev odasi secimi kosuya aittir
        detourRoom = null;
        routeStarted = false;
        routeSecondChoice = RouteSecondChoice.None;
        parentRecord.Clear();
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
        // Yeni run: oyuncunun prefab degerleriyle baslar (kalici stat yukseltmesi yoktur).
        if (isNewRun)
        {
            if (player != null)
            {
                savedMaxHealth = player.maxHealth;
                savedDamageMultiplier = player.damageMultiplier;
                savedCurrentHealth = savedMaxHealth;
            }

            if (tempoMgr != null)
                savedTempo = 0f;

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
}
