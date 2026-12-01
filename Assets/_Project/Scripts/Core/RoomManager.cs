using UnityEngine;
using System.Collections.Generic;
using System.Collections;

public class RoomManager : MonoBehaviour
{
    public static RoomManager Instance { get; private set; }

    [Header("Config")]
    public RoomSO currentRoomData;
    
    // Eski Inspector verileri silindi (spawnPoints, portalSpawnPoints)
    // Artik Layout uzerinden okuyacagiz
    private RoomLayout currentRoomLayout;

    /// <summary>
    /// Odayi baska bir prefabla kurabilen baglanti (editorde AstralRoom). Bos ya da null donerse oda verisindeki prefab
    /// kurulur. Oda verisi, dalgalar ve oda akisi degismez.
    /// </summary>
    public static System.Func<RoomSO, GameObject> RoomBuilder;

    [Header("Rewards Setup")]
    [Tooltip("Kapılara rastgele dağıtılacak tüm olası ödül SO'ları (Inspector'dan sürükle)")]
    public RewardDefinitionSO[] possibleRewards;
    [Header("Elite Spawn Debug")]
    public EliteSpawnDebugOverrides eliteSpawnDebugOverrides = new EliteSpawnDebugOverrides();
    [Header("MiniBoss Debug")]
    public bool forceMiniBossEncounterForDebug;
    public MiniBossEncounterSO forcedMiniBossEncounter;
    public bool logMiniBossEvents = true;

    [Header("State")]
    public bool isRoomActive = false;
    // Dalga dusmanlari sirayla (spawnDelay) dogarken true: o sirada sahadaki herkes olse bile dalga bitmis sayilmaz.
    private bool isSpawningWave;
    public int currentWaveIndex = 0;
    // F3 yogunluk katmani: calisan dalgalar (asset indeksleri). currentWaveIndex bu listenin icindeki siradir.
    private EncounterDensityLayer.RoomPlan densityPlan;
    private int WaveCount => densityPlan != null && densityPlan.waves.Count > 0 ? densityPlan.waves.Count : (currentRoomData != null && currentRoomData.waves != null ? currentRoomData.waves.Count : 0);
    private int WaveAt(int planIndex) => densityPlan != null && planIndex >= 0 && planIndex < densityPlan.waves.Count ? densityPlan.waves[planIndex] : planIndex;
    public List<GameObject> activeEnemies = new List<GameObject>();
    public EliteSpawnWaveMetrics LastEliteSpawnMetrics { get; private set; } = new EliteSpawnWaveMetrics();

    private readonly EliteSpawnHistoryState eliteSpawnHistory = new EliteSpawnHistoryState();
    private MiniBossRoomController miniBossRoomController;

    // V3 P8: oda geometrisinin sinir kutusu (sabit carpisma kutularinin birlesimi; boss cagirma yeri oda icinde mi).
    private RoomLayout boundsLayout;
    private Bounds roomBounds;
    private bool roomBoundsKnown;

    /// <summary>
    /// V3 P8 (tasarim 6.2 "boss cagirma konumlari oda icinde gecerli"): nokta oda geometrisinin (tetik olmayan carpisma
    /// kutularinin birlesimi) icinde mi. Oda ya da geometri bilinmiyorsa true (gorus/engel kontrolu yine gecerli).
    /// </summary>
    public bool ContainsGameplayPoint(Vector2 p, float margin)
    {
        if (currentRoomLayout == null) return true;
        if (boundsLayout != currentRoomLayout)
        {
            boundsLayout = currentRoomLayout;
            roomBoundsKnown = false;
            foreach (Collider2D c in currentRoomLayout.GetComponentsInChildren<Collider2D>())
            {
                if (c == null || c.isTrigger) continue;
                if (!roomBoundsKnown) { roomBounds = c.bounds; roomBoundsKnown = true; }
                else roomBounds.Encapsulate(c.bounds);
            }
        }
        if (!roomBoundsKnown) return true;
        float m = Mathf.Max(0f, margin);
        return p.x > roomBounds.min.x + m && p.x < roomBounds.max.x - m && p.y > roomBounds.min.y + m && p.y < roomBounds.max.y - m;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("Found duplicate RoomManager! Destroying this one.");
            Destroy(gameObject);
            return;
        }
        Instance = this;
        miniBossRoomController = GetComponent<MiniBossRoomController>();
        if (miniBossRoomController == null)
            miniBossRoomController = gameObject.AddComponent<MiniBossRoomController>();
    }

    private void Start()
    {
        // Bolum baslangicinda zamani rutine bindir
        if (GameManager.Instance != null)
            GameManager.Instance.SetState(GameManager.GameState.Gameplay);

        // RunManager'dan siradaki odayi cek (Yoksa Inspector'daki kalir)
        if (RunManager.Instance != null)
        {
            RoomSO nextRoom = RunManager.Instance.GetNextRoom();
            if (nextRoom != null)
            {
                currentRoomData = nextRoom;
            }
        }

        if (currentRoomData != null)
        {
            StartRoom();
        }
    }

    public void StartRoom()
    {
        StopAllCoroutines();
        isSpawningWave = false;
        StartCoroutine(StartRoomRoutine());
    }

    private IEnumerator StartRoomRoutine()
    {
        if (currentRoomData == null)
        {
            Debug.LogError("RoomManager: Current Room Data is MISSING!");
            yield break;
        }

        // --- RESET STATE FOR NEW ROOM ---
        activeEnemies.Clear();
        if (RunManager.Instance != null && RunManager.Instance.roomsCleared <= 0)
            eliteSpawnHistory.Clear();

        // Sahnede önceden yerleştirilmiş düşmanları temizle
        EnemyBase[] existingEnemies = FindObjectsByType<EnemyBase>(FindObjectsSortMode.None);
        foreach (var enemy in existingEnemies) Destroy(enemy.gameObject);
        
        // Eski Oda Geometrisini Sil
        if (currentRoomLayout != null)
        {
            Destroy(currentRoomLayout.gameObject);
            currentRoomLayout = null;
        }
        
        // Yeni Odayi Olustur
        if (currentRoomData.roomPrefab != null)
        {
            GameObject roomObj = RoomBuilder != null ? RoomBuilder(currentRoomData) : null;
            if (roomObj == null) roomObj = Instantiate(currentRoomData.roomPrefab, Vector3.zero, Quaternion.identity);
            currentRoomLayout = roomObj.GetComponent<RoomLayout>();
            
            if (currentRoomLayout == null)
            {
                Debug.LogError($"RoomManager: Odanin ({currentRoomData.roomName}) prefabinda RoomLayout Bileseni YOK!");
            }
            else
            {
                // Oyuncuyu yeni odada doğru pozisyona taşı
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null)
                {
                    Vector3 spawnPos = GetDirectionalSpawnPosition(currentRoomLayout);
                    
                    Rigidbody2D pRb = player.GetComponent<Rigidbody2D>();
                    if (pRb != null) pRb.position = spawnPos;
                    player.transform.position = spawnPos;
                }
            }
        }
        else
        {
            Debug.LogWarning($"RoomManager: Odanin ({currentRoomData.roomName}) prefab'i bos. Eski veya bos oda kullaniliyor.");
        }

        isRoomActive = true;
        currentWaveIndex = 0;
        // F3: dalga plani (yogunluk katmani dalga sayisini sinirlayabilir) ve karsilasma direktoru sifirlanir.
        densityPlan = EncounterDensityLayer.BuildRoomPlan(currentRoomData);
        CombatDirector roomDirector = CombatDirector.EnsureInstance();
        if (roomDirector != null) roomDirector.ResetEncounter();

        EncounterAffinityManager affinityManager = EncounterAffinityManager.EnsureInstance();
        EncounterBreakdownUI breakdownUi = EncounterBreakdownUI.EnsureInstance();
        if (affinityManager.HasPendingBreakdown())
        {
            bool waitingForBreakdown = true;
            breakdownUi.Show(affinityManager.ConsumePendingBreakdown(), () => waitingForBreakdown = false);
            while (waitingForBreakdown)
                yield return null;
        }

        GameObject telemetryPlayer = GameObject.FindGameObjectWithTag("Player");
        affinityManager.StartEncounter(currentRoomData, telemetryPlayer);

        MiniBossEncounterSO miniBossEncounter = ResolveMiniBossEncounter();
        if (miniBossEncounter != null)
        {
            miniBossRoomController.BeginEncounter(this, currentRoomData, currentRoomLayout, miniBossEncounter, logMiniBossEvents);
            yield break;
        }
        
        // Eğer odanın wave tanımı yoksa direkt odayı tamamla (Örn: Boş Boss odası test için)
        if (currentRoomData.waves == null || currentRoomData.waves.Count == 0 || currentRoomLayout == null)
        {
            RoomCleared();
        }
        else
        {
            StartCoroutine(SpawnWaveRoutine());
        }
    }

    private IEnumerator SpawnWaveRoutine()
    {
        if (currentRoomData == null || currentWaveIndex >= WaveCount)
        {
            RoomCleared();
            yield break;
        }

        var currentWave = currentRoomData.waves[WaveAt(currentWaveIndex)];
        
        // Eger wave bos ise veya grup yoksa direkt es gec, odayi temizle veya siradakine gec
        if (currentWave == null || currentWave.enemyGroups == null || currentWave.enemyGroups.Count == 0)
        {
            // Yogunluk katmani: bos dalganin altin payi kaybolmaz, sonraki doguran dalgaya devreder.
            EncounterDensityLayer.NoteWaveSkipped(densityPlan, WaveAt(currentWaveIndex));
            OnEnemyDied(null); // Dummy call to advance
            yield break;
        }

        isSpawningWave = true;

        // Wave ana bekleme suresi (Gruplar basilmadan once)
        yield return new WaitForSeconds(currentWave.waveDelay);

        // Müsait (atanmış) spawn noktalarını bul
        System.Collections.Generic.List<Transform> validSpawnPoints = new System.Collections.Generic.List<Transform>();
        if (currentRoomLayout != null && currentRoomLayout.enemySpawnPoints != null)
        {
            foreach (var point in currentRoomLayout.enemySpawnPoints)
            {
                if (point != null) validSpawnPoints.Add(point);
            }
        }

        if (validSpawnPoints.Count == 0)
        {
            Debug.LogError("RoomManager: Oda RoomLayout icinde hicbir gecerli SpawnPoint atanmamis!");
            isSpawningWave = false;
            yield break;
        }

        List<EliteSpawnPlanEntry> spawnPlan = BuildWaveSpawnPlan(currentWave);
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        PlayerCombat playerCombat = player != null ? player.GetComponent<PlayerCombat>() : null;
        LastEliteSpawnMetrics = EliteSpawnLayer.ApplyConversion(
            currentRoomData,
            currentWave,
            WaveAt(currentWaveIndex),
            spawnPlan,
            playerCombat,
            eliteSpawnHistory,
            eliteSpawnDebugOverrides,
            LastEliteSpawnMetrics);

        // Form rotasi: kahramanin kendi tarafindaki dusmanlar agirlikla karsi taraftaki karsiligina doner.
        RouteEnemySubstitution.Apply(spawnPlan, currentRoomData);

        // F3: hedef yogunluk (asset degismez). Elit/boss kalir, cesitlilik korunur; nadir kalabalik dalga direktore bildirilir.
        int[] densityGold = EncounterDensityLayer.ApplyToWave(spawnPlan, currentRoomData, densityPlan, currentWaveIndex, WaveAt(currentWaveIndex), out bool crowdWave);
        CombatDirector director = CombatDirector.EnsureInstance();
        // V3 P7: dalganin yogunluk turu (Duello / Teknik / Karma / Kalabalik) direktor butcesini secer.
        if (director != null)
        {
            DensityKind kind = densityPlan != null && densityPlan.enabled ? densityPlan.waveKind
                : (crowdWave ? DensityKind.Crowd : DensityKind.Mixed);
            director.SetDensity(crowdWave ? DensityKind.Crowd : kind);
        }

        for (int i = 0; i < spawnPlan.Count; i++)
        {
            EliteSpawnPlanEntry planEntry = spawnPlan[i];
            if (planEntry == null || planEntry.enemyType == null || planEntry.enemyType.prefab == null)
                continue;

            Transform sp = validSpawnPoints[Random.Range(0, validSpawnPoints.Count)];
            if (planEntry.enemyType.prefab != null)
            {
                GameObject enemy = Instantiate(planEntry.enemyType.prefab, sp.position, Quaternion.identity);
                EnemyBase eb = enemy.GetComponent<EnemyBase>();
                if (eb != null)
                {
                    eb.enemyData = planEntry.enemyType;
                    ApplySpawnPlanElite(eb, planEntry);
                    // F3 yogunluk katmani: sinif carpanlari ve oda altinini koruyan altin.
                    if (densityGold != null && i < densityGold.Length)
                        EncounterDensityLayer.ApplyTuning(eb, planEntry, densityGold[i], densityPlan);
                    // Duello: tek guclu rakip dogdugunu belli eder.
                    if (EncounterDensityLayer.IsDuelEntry(densityPlan, planEntry) && DamagePopupManager.Instance != null)
                        DamagePopupManager.Instance.CreateText(sp.position + Vector3.up * 1.8f, "DÜELLO", new Color(0.95f, 0.8f, 0.35f), 7f);
                }
                activeEnemies.Add(enemy);
            }

            yield return new WaitForSeconds(planEntry.spawnDelay);
        }

        isSpawningWave = false;

        // Dogum surerken herkes oldurulduyse dalga ancak simdi bitmis sayilir.
        TryAdvanceWave();
    }

    public void OnEnemyDied(GameObject enemy)
    {
         // Listede olmayan bir dusmanin (cagrilmis yardimci, ikinci olum bildirimi) olumu dalgayi ilerletmez.
         // null yalnizca bos dalgayi gecmek icin kullanilan ic cagridir.
         if (enemy != null && !activeEnemies.Remove(enemy))
             return;

         if (miniBossRoomController != null && miniBossRoomController.IsEncounterActive)
             return;

         TryAdvanceWave(enemy == null);
    }

    private void TryAdvanceWave(bool force = false)
    {
         if (!isRoomActive || currentRoomData == null || currentRoomData.waves == null)
             return;

         if (!force)
         {
             if (isSpawningWave)
                 return;

             // Bildirim gondermeden yok edilen dusmanlar listede kalip odayi kilitlemesin.
             activeEnemies.RemoveAll(e => e == null);
             if (activeEnemies.Count > 0)
                 return;
         }

         // Wave bitti
         currentWaveIndex++;
         if (currentWaveIndex < WaveCount)
         {
             StartCoroutine(SpawnWaveRoutine());
         }
         else
         {
             RoomCleared();
         }
    }


    /// <summary>
    /// Oyuncunun önceki odadaki kapı yönüne göre yeni odada nerede doğacağını belirler.
    /// Sol kapıdan çıktıysa → sağ kapının entryPoint'i, üst → alt, vs.
    /// </summary>
    private Vector3 GetDirectionalSpawnPosition(RoomLayout layout)
    {
        // Fallback: playerStartPoint veya sıfır
        Vector3 fallback = (layout.playerStartPoint != null) ? layout.playerStartPoint.position : Vector3.zero;

        if (RunManager.Instance == null || RunManager.Instance.lastDoorDirection < 0)
            return fallback;

        if (layout.rewardDoors == null || layout.rewardDoors.Length == 0)
            return fallback;

        // Karşı yönü bul: Left↔Right, Top↔Bottom
        RewardDoor.DoorDirection exitDir = (RewardDoor.DoorDirection)RunManager.Instance.lastDoorDirection;
        RewardDoor.DoorDirection targetDir;

        switch (exitDir)
        {
            case RewardDoor.DoorDirection.Left:   targetDir = RewardDoor.DoorDirection.Right;  break;
            case RewardDoor.DoorDirection.Right:  targetDir = RewardDoor.DoorDirection.Left;   break;
            case RewardDoor.DoorDirection.Top:    targetDir = RewardDoor.DoorDirection.Bottom; break;
            case RewardDoor.DoorDirection.Bottom: targetDir = RewardDoor.DoorDirection.Top;    break;
            default: return fallback;
        }

        // Karşı yöndeki kapıyı bul
        foreach (var door in layout.rewardDoors)
        {
            if (door != null && door.direction == targetDir)
            {
                // entryPoint atanmışsa onu kullan, yoksa kapının pozisyonunu
                return (door.entryPoint != null) ? door.entryPoint.position : door.transform.position;
            }
        }

        // Karşı yönde kapı yoksa fallback
        return fallback;
    }

    private void RoomCleared()
    {
        isRoomActive = false;

        // Form secimi, rota bolumu, ikinci secim ve son (Docs/design/form-sistemi.md). Akisi devralirsa sonra FinishRoomCleared'i cagirir.
        if (RouteFlow.HandleRoomCleared(currentRoomData, FinishRoomCleared))
            return;

        FinishRoomCleared();
    }

    private void FinishRoomCleared()
    {
        EncounterAffinityManager.EnsureInstance().EndEncounter(currentRoomData);

        // Oda temizlendiğinde haritadaki tüm tuzakları yok et
        TrapArea[] remainingTraps = FindObjectsByType<TrapArea>(FindObjectsSortMode.None);
        foreach (var trap in remainingTraps)
        {
            if (trap != null) Destroy(trap.gameObject);
        }
        
        // 1. Bekleyen odulu ver (Varsa)
        if (RunManager.Instance != null)
        {
            RunManager.Instance.GrantPendingReward();
        }

        // Listedeki son oda temizlendiyse run'i bitir
        if (RunManager.Instance != null && RunManager.Instance.IsRunComplete())
        {
            if (EconomyManager.Instance != null)
                EconomyManager.Instance.EndRun(true, false);

            if (GameManager.Instance != null)
                GameManager.Instance.SetState(GameManager.GameState.GameOver);

            return;
        }

        // --- ÖDÜL HAVUZU ---
        if (possibleRewards == null || possibleRewards.Length == 0)
        {
            Debug.LogError("RoomManager: possibleRewards dizisi boş! Lütfen Inspector'dan ödül SO'larını ekleyin.");
            return;
        }

        // Listeye kopyala ve karıştır (Shuffle)
        List<RewardDefinitionSO> availableRewards = new List<RewardDefinitionSO>(possibleRewards);
        for (int i = 0; i < availableRewards.Count; i++)
        {
            RewardDefinitionSO temp = availableRewards[i];
            int randomIndex = Random.Range(i, availableRewards.Count);
            availableRewards[i] = availableRewards[randomIndex];
            availableRewards[randomIndex] = temp;
        }

        // --- Fiziksel Kapılar (RewardDoor) ---
        RewardDoor[] doors = (currentRoomLayout != null) ? currentRoomLayout.rewardDoors : null;
        if (doors != null && doors.Length > 0)
        {
            for (int i = 0; i < doors.Length; i++)
            {
                if (doors[i] == null) continue;
                // Kapı sayısına göre dağıt (Eğer kapı sayısı ödül çeşidinden fazlaysa mod alıp başa döner)
                RewardDefinitionSO reward = availableRewards[i % availableRewards.Count];
                doors[i].Initialize(reward, i);
                doors[i].Unlock();
            }
        }
        else
        {
            Debug.LogWarning("RoomManager: RoomLayout'ta RewardDoor atanmamış! Kapı açılamıyor.");
        }
    }

    public void HandleMiniBossEncounterCompleted(MiniBossEncounterSO encounter, MiniBossRewardResolution rewardResolution)
    {
        isRoomActive = false;
        EncounterAffinityManager.EnsureInstance().EndEncounter(currentRoomData);

        TrapArea[] remainingTraps = FindObjectsByType<TrapArea>(FindObjectsSortMode.None);
        foreach (var trap in remainingTraps)
        {
            if (trap != null) Destroy(trap.gameObject);
        }

        if (RunManager.Instance != null)
            RunManager.Instance.GrantPendingReward();

        if (RunManager.Instance != null && RunManager.Instance.IsRunComplete())
        {
            if (EconomyManager.Instance != null)
                EconomyManager.Instance.EndRun(true, false);

            if (GameManager.Instance != null)
                GameManager.Instance.SetState(GameManager.GameState.GameOver);

            return;
        }

        UnlockExitDoorsWithoutRewards();

        if (logMiniBossEvents)
        {
            string rewardName = rewardResolution != null && rewardResolution.reward != null
                ? rewardResolution.reward.rewardName
                : "None";
            Debug.Log($"[MiniBoss] Room clear complete -> {encounter?.displayName ?? currentRoomData?.roomName} | DirectReward: {rewardName}");
        }
    }

    public void HandleMiniBossEncounterSetupFailed()
    {
        isRoomActive = false;
        EncounterAffinityManager.EnsureInstance().EndEncounter(currentRoomData);

        if (RunManager.Instance != null)
            RunManager.Instance.GrantPendingReward();

        if (RunManager.Instance != null && RunManager.Instance.IsRunComplete())
        {
            if (EconomyManager.Instance != null)
                EconomyManager.Instance.EndRun(true, false);

            if (GameManager.Instance != null)
                GameManager.Instance.SetState(GameManager.GameState.GameOver);

            return;
        }

        UnlockExitDoorsWithoutRewards();
    }

    private void UnlockExitDoorsWithoutRewards()
    {
        RewardDoor[] doors = currentRoomLayout != null ? currentRoomLayout.rewardDoors : null;
        if (doors == null || doors.Length == 0)
        {
            Debug.LogWarning("RoomManager: Mini-boss room icin cikis kapisi bulunamadi.");
            return;
        }

        for (int i = 0; i < doors.Length; i++)
        {
            if (doors[i] == null)
                continue;

            doors[i].Initialize(null, -1);
            doors[i].Unlock();
        }
    }

    private MiniBossEncounterSO ResolveMiniBossEncounter()
    {
        bool roomWantsMiniBoss = currentRoomData != null && currentRoomData.encounterType == EncounterType.MiniBoss;
        if (!roomWantsMiniBoss)
            return null;

        if (forceMiniBossEncounterForDebug && forcedMiniBossEncounter != null)
            return forcedMiniBossEncounter;

        if (currentRoomData != null && currentRoomData.miniBossEncounter != null)
            return currentRoomData.miniBossEncounter;

        Debug.LogWarning($"[MiniBoss] {currentRoomData.roomName} MiniBoss encounter olarak isaretli ama miniBossEncounter referansi bos.");
        return null;
    }

    private List<EliteSpawnPlanEntry> BuildWaveSpawnPlan(RoomWave wave)
    {
        List<EliteSpawnPlanEntry> plan = new List<EliteSpawnPlanEntry>();
        if (wave == null || wave.enemyGroups == null)
            return plan;

        for (int groupIndex = 0; groupIndex < wave.enemyGroups.Count; groupIndex++)
        {
            EnemySpawn enemyGroup = wave.enemyGroups[groupIndex];
            if (enemyGroup == null || enemyGroup.enemyType == null || enemyGroup.count <= 0)
                continue;

            for (int instanceIndex = 0; instanceIndex < enemyGroup.count; instanceIndex++)
                plan.Add(new EliteSpawnPlanEntry(enemyGroup, groupIndex, instanceIndex));
        }

        return plan;
    }

    private void ApplySpawnPlanElite(EnemyBase enemyBase, EliteSpawnPlanEntry planEntry)
    {
        if (enemyBase == null)
            return;

        enemyBase.ClearEliteProfile();
        if (planEntry != null && planEntry.isElite && planEntry.eliteProfile != null)
            enemyBase.ApplyEliteProfile(planEntry.eliteProfile);
    }
}
