using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Savas Okuyucu: oyuncunun savas bicimini analiz eder (Docs/design/savas-okuyucu.md).
/// - Eylem kaydi: vurus, parry, dash, carpisma, Kanli Kabul, infaz; her biri o anin baglamiyla.
/// - Tehdit-tepki cozumleyici: her dusman uyarisi bir "soru"dur; oyuncunun ilk cevabi, tepki suresi ve
///   darbe anina gore zamanlamasi olculur. Dusman koduna dokunmaz: EnemyAttackTelegraph her karede izlenir.
/// - Ornekleme (0.25 sn): mesafe, donme yonu, hareket, T3 payi.
/// - Iki profil: run ici (hizli ogrenir, run basinda sifirlanir) ve kalici (kayitta, yavas ogrenir). Ayna boss ikisini karistirir.
/// Kendiliginden olusur (RuntimeInitializeOnLoad), DontDestroyOnLoad. Oynanisi degistirmez; yalniz okur.
/// </summary>
public class PlayerStyleAnalyzer : MonoBehaviour
{
    public const float RunAlpha = 0.12f;
    public const float PersistentAlpha = 0.03f;
    private const float SampleInterval = 0.25f;
    private const float ThreatRelevanceRadius = 6f;
    private const float PunishWindow = 0.9f;
    private const float ComboGap = 0.9f;

    public static PlayerStyleAnalyzer Instance { get; private set; }

    /// <summary>Gercek bir tehdit Dash ile ve hasar almadan cevaplandi (tehdit cozumlenince yayinlanir; Nabiz Insan Kalbi dinler).</summary>
    public static event System.Action OnThreatDodged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticEvents() => OnThreatDodged = null;

    public PlayerStyleProfile RunProfile { get; private set; } = new PlayerStyleProfile();
    public PlayerStyleProfile PersistentProfile { get; private set; } = new PlayerStyleProfile();

    /// <summary>Son olaylar (izleme penceresi icin).</summary>
    public readonly LinkedList<string> RecentLog = new LinkedList<string>();
    /// <summary>Bu run'in en guclu vurus zincirleri (deneysel Yanki kombosu).</summary>
    public readonly List<RecordedCombo> BestCombos = new List<RecordedCombo>();

    private class Threat
    {
        public EnemyBase enemy;
        public float start, hit;
        public bool heavy;
        public Vector2 fromEnemy; // tehditten oyuncuya yon
        public bool responded;
        public bool damaged;
        public ThreatResponse response = ThreatResponse.None;
    }

    private readonly List<Threat> openThreats = new List<Threat>();
    private readonly Dictionary<EnemyBase, bool> wasWarning = new Dictionary<EnemyBase, bool>();
    private readonly Dictionary<EnemyBase, EnemyAttackTelegraph> telegraphCache = new Dictionary<EnemyBase, EnemyAttackTelegraph>();

    private PlayerCombat combat;
    private PlayerController controller;
    private ParrySystem parry;
    private float lastHealth = -1f;
    private float nextSample;
    private Vector2 lastRelativeToNearest;
    private bool hasLastRelative;
    private float lastActionTime = -99f;
    private float lastAttackTime = -99f;
    private int currentChain;
    private float punishUntil = -1f;
    private bool finisherWasActive;
    private RecordedCombo recording;
    private float recordingStart;
    private EnemyBase recordingTarget;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("PlayerStyleAnalyzer");
        DontDestroyOnLoad(go);
        go.AddComponent<PlayerStyleAnalyzer>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        LoadPersistent();
        SceneManager.sceneLoaded += HandleSceneLoaded;
        SceneManager.sceneUnloaded += HandleSceneUnloaded;
        BladeClash.OnClash += HandleClash;
        HeroFormController.OnFormAction += HandleFormAction;
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneUnloaded -= HandleSceneUnloaded;
        BladeClash.OnClash -= HandleClash;
        HeroFormController.OnFormAction -= HandleFormAction;
        Unbind();
        StorePersistent(true);
        Instance = null;
    }

    private void OnApplicationQuit() => StorePersistent(true);

    // ═══════════ Kayit ═══════════

    private void LoadPersistent()
    {
        var data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        if (data != null && data.playerStyle != null)
            PersistentProfile = data.playerStyle;
        PersistentProfile.EnsureValid();
    }

    private void StorePersistent(bool writeDisk)
    {
        var save = SaveManager.Instance;
        if (save == null || save.data == null) return;
        AdoptReplacedSaveData();
        save.data.playerStyle = PersistentProfile;
        if (writeDisk) save.Save();
    }

    /// <summary>
    /// Kayit verisi yenilendiyse (SaveManager.Load / DeleteSave yeni SaveData olusturur) kalici profili oradan al;
    /// eski profili silinmis kaydin ustune yazma.
    /// </summary>
    private void AdoptReplacedSaveData()
    {
        var data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        if (data == null || data.playerStyle == null || ReferenceEquals(data.playerStyle, PersistentProfile))
            return;
        PersistentProfile = data.playerStyle;
        PersistentProfile.EnsureValid();
    }

    /// <summary>Kalici profili sifirlar (izleme penceresi).</summary>
    public void ResetPersistent()
    {
        PersistentProfile = new PlayerStyleProfile();
        // Kayittaki referans da yeni profile esitlenir (inceleme K21): yoksa StorePersistent icindeki AdoptReplacedSaveData,
        // kayitta duran eski profili "yenilenmis kayit" sanip geri alir ve sifirlama hic gerceklesmez. Load/DeleteSave
        // korumasi (kayit nesnesi degisince profili oradan alma) oldugu gibi kalir.
        var save = SaveManager.Instance;
        if (save != null && save.data != null)
            save.data.playerStyle = PersistentProfile;
        StorePersistent(true);
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Kayit sahneden once yuklenmemis olabilir: ilk olusumdan sonra kayit geldiyse al.
        if (PersistentProfile.threatsSeen <= 0f && PersistentProfile.actions.samples <= 0f)
            LoadPersistent();

        // Yeni run: run profili sifirlanir.
        RunManager run = RunManager.Instance;
        if (run != null && run.roomsCleared == 0 && run.isNewRun)
        {
            RunProfile = new PlayerStyleProfile();
            BestCombos.Clear();
        }

        openThreats.Clear();
        wasWarning.Clear();
        telegraphCache.Clear();
        Unbind();
    }

    private void HandleSceneUnloaded(Scene scene) => StorePersistent(true);

    // ═══════════ Oyuncuya baglanma ═══════════

    private void TryBind()
    {
        if (combat != null) return;
        combat = FindAnyObjectByType<PlayerCombat>();
        if (combat == null) return;

        controller = combat.GetComponent<PlayerController>();
        parry = combat.GetComponent<ParrySystem>();
        combat.OnAttackStarted += HandleAttackStarted;
        combat.OnAttackHit += HandleAttackHit;
        combat.OnHealthChanged += HandleHealthChanged;
        if (controller != null) controller.OnDodgeStarted += HandleDodge;
        if (parry != null)
        {
            parry.OnParryStarted += HandleParryStarted;
            parry.OnParryResolved += HandleParryResolved;
        }
        lastHealth = combat.CurrentHealth;
    }

    private void Unbind()
    {
        if (combat != null)
        {
            combat.OnAttackStarted -= HandleAttackStarted;
            combat.OnAttackHit -= HandleAttackHit;
            combat.OnHealthChanged -= HandleHealthChanged;
        }
        if (controller != null) controller.OnDodgeStarted -= HandleDodge;
        if (parry != null)
        {
            parry.OnParryStarted -= HandleParryStarted;
            parry.OnParryResolved -= HandleParryResolved;
        }
        combat = null;
        controller = null;
        parry = null;
        hasLastRelative = false;
    }

    // ═══════════ Ana dongu ═══════════

    private void Update()
    {
        AdoptReplacedSaveData();
        TryBind();
        if (combat == null || !combat.IsAlive)
            return;

        TrackThreats();
        ResolveThreats();

        if (punishUntil > 0f && Time.time > punishUntil)
        {
            AddStat(p => p.punishRate.Add(0f, A(p)));
            punishUntil = -1f;
        }

        if (currentChain > 0 && Time.time - lastAttackTime > ComboGap)
            EndChain();

        if (combat.IsFinisherActive && !finisherWasActive)
            RecordAction(StyleAction.Finisher, "İnfaz");
        finisherWasActive = combat.IsFinisherActive;

        if (Time.time - lastActionTime > 1.2f && lastActionTime > 0f)
        {
            ObserveSequence(StyleAction.Idle);
            lastActionTime = Time.time; // her 1.2 sn bosluk bir "bekleme" sayilir
        }

        if (Time.time >= nextSample)
        {
            nextSample = Time.time + SampleInterval;
            Sample();
        }
    }

    private void TrackThreats()
    {
        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        if (enemies == null) return;
        Vector2 playerPos = combat.transform.position;

        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyBase enemy = enemies[i];
            if (enemy == null || enemy.IsDying) continue;

            if (!telegraphCache.TryGetValue(enemy, out EnemyAttackTelegraph telegraph))
            {
                telegraph = enemy.GetComponent<EnemyAttackTelegraph>();
                telegraphCache[enemy] = telegraph;
            }
            if (telegraph == null) continue;

            bool warning = telegraph.IsWarning;
            wasWarning.TryGetValue(enemy, out bool was);
            wasWarning[enemy] = warning;
            if (!warning || was) continue;

            Vector2 fromEnemy = playerPos - (Vector2)enemy.transform.position;
            if (fromEnemy.sqrMagnitude > ThreatRelevanceRadius * ThreatRelevanceRadius) continue;

            openThreats.Add(new Threat
            {
                enemy = enemy,
                start = Time.time,
                hit = Time.time + telegraph.TimeUntilHit,
                heavy = telegraph.IsHeavy,
                fromEnemy = fromEnemy.sqrMagnitude > 0.0001f ? fromEnemy.normalized : Vector2.right
            });
        }
    }

    private void ResolveThreats()
    {
        for (int i = openThreats.Count - 1; i >= 0; i--)
        {
            Threat t = openThreats[i];
            if (Time.time < t.hit + 0.3f) continue;

            ThreatResponse result = t.responded ? t.response : (t.damaged ? ThreatResponse.Hit : ThreatResponse.None);
            AddStat(p =>
            {
                p.threatResponses.Add((int)result, A(p));
                if (t.heavy) p.heavyThreatResponses.Add((int)result, A(p));
                p.hitRate.Add(t.damaged ? 1f : 0f, A(p));
                p.threatsSeen += 1f;
            });
            Log($"Tehdit{(t.heavy ? " (ağır)" : "")} → {result}{(t.damaged ? " · hasar" : "")}");
            if (result == ThreatResponse.Dash && !t.damaged)
                OnThreatDodged?.Invoke();
            openThreats.RemoveAt(i);
        }
    }

    /// <summary>Acik tehditlere oyuncunun cevabini yazar (ilk cevap sayilir).</summary>
    private void RespondToThreats(ThreatResponse response, Vector2 dashDirection = default)
    {
        float now = Time.time;
        foreach (Threat t in openThreats)
        {
            if (now > t.hit + 0.15f) continue;

            // Parry sonucu sonradan gelir: Parry cevabi mukemmel/blok ile yukseltilebilir.
            if (t.responded)
            {
                if (t.response == ThreatResponse.Parry && (response == ThreatResponse.PerfectParry || response == ThreatResponse.Blocked))
                    t.response = response;
                continue;
            }

            t.responded = true;
            t.response = response;
            float latency = now - t.start;
            float timing = now - t.hit;
            AddStat(p => p.reactionLatency.Add(latency, A(p)));
            if (response == ThreatResponse.Parry)
                AddStat(p => p.parryTiming.Add(timing, A(p)));
            if (response == ThreatResponse.Dash)
            {
                AddStat(p => p.dashTiming.Add(timing, A(p)));
                if (dashDirection.sqrMagnitude > 0.0001f)
                {
                    DodgeDirection dir = ClassifyDodge(dashDirection.normalized, t.fromEnemy);
                    AddStat(p => p.dodgeDirections.Add((int)dir, A(p)));
                }
            }
        }
    }

    private static DodgeDirection ClassifyDodge(Vector2 dash, Vector2 awayFromEnemy)
    {
        float along = Vector2.Dot(dash, awayFromEnemy);
        if (along > 0.5f) return DodgeDirection.Away;
        if (along < -0.5f) return DodgeDirection.Toward;
        float cross = awayFromEnemy.x * dash.y - awayFromEnemy.y * dash.x;
        return cross > 0f ? DodgeDirection.Left : DodgeDirection.Right;
    }

    private void Sample()
    {
        EnemyBase nearest = FindNearestEnemy(out float dist);
        if (nearest == null || dist > 12f)
        {
            hasLastRelative = false;
            return;
        }

        Vector2 rel = (Vector2)combat.transform.position - (Vector2)nearest.transform.position;
        bool isMoving = controller != null && controller.HasMoveInput;
        float orbitSign = 0f;
        if (hasLastRelative && isMoving)
        {
            float cross = lastRelativeToNearest.x * rel.y - lastRelativeToNearest.y * rel.x;
            orbitSign = Mathf.Clamp(cross * 4f, -1f, 1f);
        }
        lastRelativeToNearest = rel;
        hasLastRelative = true;

        bool t3 = TempoManager.Instance != null && TempoManager.Instance.CurrentTier == TempoManager.TempoTier.T3;
        AddStat(p =>
        {
            p.distance.Add(PlayerStyleProfile.DistanceBin(dist), A(p));
            if (orbitSign != 0f) p.orbit.Add(orbitSign, A(p));
            p.moving.Add(isMoving ? 1f : 0f, A(p));
            p.timeInT3.Add(t3 ? 1f : 0f, A(p));
        });
    }

    private EnemyBase FindNearestEnemy(out float distance)
    {
        distance = float.MaxValue;
        EnemyBase best = null;
        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        if (enemies == null || combat == null) return null;
        Vector2 p = combat.transform.position;
        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyBase e = enemies[i];
            if (e == null || e.IsDying) continue;
            float d = Vector2.Distance(p, e.transform.position);
            if (d < distance) { distance = d; best = e; }
        }
        return best;
    }

    // ═══════════ Olaylar ═══════════

    private void HandleAttackStarted(PlayerAttackFeedbackData data)
    {
        float now = Time.time;
        if (now - lastAttackTime < 2f)
            AddStat(p => p.attackInterval.Add(now - lastAttackTime, A(p)));

        if (punishUntil > 0f)
        {
            AddStat(p => p.punishRate.Add(1f, A(p)));
            punishUntil = -1f;
        }

        if (now - lastAttackTime > ComboGap) BeginChain();
        currentChain++;
        RecordComboStep(StyleAction.Attack, data.direction);
        lastAttackTime = now;

        RespondToThreats(ThreatResponse.Attack);
        RecordAction(StyleAction.Attack, null);
    }

    private void HandleAttackHit(PlayerAttackHitFeedbackData data)
    {
        if (recording != null && data.healthDamage > 0f)
            recording.totalDamage += data.healthDamage;
        if (recordingTarget == null) recordingTarget = data.enemy;
    }

    private void HandleHealthChanged(float current, float max)
    {
        if (lastHealth >= 0f && current < lastHealth - 0.01f)
        {
            float now = Time.time;
            foreach (Threat t in openThreats)
                if (now >= t.hit - 0.15f && now <= t.hit + 0.3f)
                    t.damaged = true;
        }
        lastHealth = current;
    }

    private void HandleDodge(Vector2 direction)
    {
        RespondToThreats(ThreatResponse.Dash, direction);
        bool low = combat != null && combat.MaxHealth > 0f && combat.CurrentHealth / combat.MaxHealth < 0.3f;
        if (low) AddStat(p => p.lowHealthDash.Add(1f, A(p)));
        RecordComboStep(StyleAction.Dash, direction);
        RecordAction(StyleAction.Dash, null);
    }

    private void HandleParryStarted(Vector2 direction)
    {
        RespondToThreats(ThreatResponse.Parry);
        RecordAction(StyleAction.Parry, null);
    }

    private void HandleParryResolved(ParryEventData data)
    {
        if (data.isRanged) return;
        RespondToThreats(data.isPerfect ? ThreatResponse.PerfectParry : ThreatResponse.Blocked);
        OpenPunishWindow();
        Log(data.isPerfect ? "Mükemmel parry" : "Parry blok");
    }

    private void HandleClash(GameObject player, EnemyBase enemy, Vector2 point)
    {
        RespondToThreats(ThreatResponse.Clash);
        OpenPunishWindow();
        RecordAction(StyleAction.Clash, "Çarpışma");
    }

    private void HandleFormAction(HeroFormAction action)
    {
        switch (action)
        {
            case HeroFormAction.BloodAcceptStarted:
                RespondToThreats(ThreatResponse.BloodAccept);
                RecordAction(StyleAction.BloodAccept, "Kanlı Kabul");
                break;
            case HeroFormAction.BloodAbsorbed:
            case HeroFormAction.Riposte:
            case HeroFormAction.NearMiss:
                OpenPunishWindow();
                Log(action.ToString());
                break;
        }
    }

    private void OpenPunishWindow() => punishUntil = Time.time + PunishWindow;

    private void RecordAction(StyleAction action, string log)
    {
        AddStat(p => p.actions.Add((int)action, A(p)));
        ObserveSequence(action);
        lastActionTime = Time.time;
        if (!string.IsNullOrEmpty(log)) Log(log);
    }

    private void ObserveSequence(StyleAction action)
    {
        RunProfile.sequence.Observe(action, 0.08f);
        PersistentProfile.sequence.Observe(action, 0.02f);
    }

    // ═══════════ Yanki kombosu (deneysel) ═══════════

    private void BeginChain()
    {
        currentChain = 0;
        recordingSteps.Clear();
        recording = new RecordedCombo();
        recordingStart = Time.time;
        recordingTarget = null;
    }

    private readonly List<RecordedCombo.Step> recordingSteps = new List<RecordedCombo.Step>();

    private void RecordComboStep(StyleAction action, Vector2 worldDirection)
    {
        if (recording == null) return;
        Vector2 local = worldDirection;
        if (recordingTarget != null && combat != null)
        {
            Vector2 toTarget = ((Vector2)recordingTarget.transform.position - (Vector2)combat.transform.position).normalized;
            Vector2 side = new Vector2(-toTarget.y, toTarget.x);
            local = new Vector2(Vector2.Dot(worldDirection, toTarget), Vector2.Dot(worldDirection, side));
        }
        recordingSteps.Add(new RecordedCombo.Step { time = Time.time - recordingStart, action = action, localDirection = local });
    }

    private void EndChain()
    {
        if (currentChain > 0)
            AddStat(p => p.comboLength.Add(currentChain, A(p)));

        if (recording != null && recordingSteps.Count >= 3 && recording.totalDamage > 0f)
        {
            recording.steps = recordingSteps.ToArray();
            recording.duration = Time.time - recordingStart;
            BestCombos.Add(recording);
            BestCombos.Sort((a, b) => b.totalDamage.CompareTo(a.totalDamage));
            if (BestCombos.Count > 5) BestCombos.RemoveAt(BestCombos.Count - 1);
        }
        recordingSteps.Clear();
        recording = null;
        currentChain = 0;
    }

    // ═══════════ Yardimcilar ═══════════

    private float A(PlayerStyleProfile p) => p == RunProfile ? RunAlpha : PersistentAlpha;

    private void AddStat(System.Action<PlayerStyleProfile> apply)
    {
        apply(RunProfile);
        apply(PersistentProfile);
    }

    private void Log(string line)
    {
        RecentLog.AddFirst($"{Time.time:0.0}  {line}");
        while (RecentLog.Count > 30) RecentLog.RemoveLast();
    }

    /// <summary>Ayna boss ve oyun geneli icin karistirilmis rapor (run + kalici).</summary>
    public PlayerStyleReport BuildReport() => PlayerStyleReport.Build(RunProfile, PersistentProfile, BestCombos);
}
