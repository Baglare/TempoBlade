using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Hasar yukunun sahibi (K34): sahiplik tek yerden okunur; ganimet (LootBehaviourTracker) ve dolayli oldurme odulu
/// (IndirectKillCredit) ayni cevabi kullanir. Kural saf siniftadir (KillCreditRules.OwnerOf); burasi yalniz Unity
/// nesnesinden "kaynak oyuncu mu / yoldas mi" bilgisini cikarir.
/// </summary>
public static class KillOwnership
{
    public static DamageOwner OwnerOf(EnemyDamagePayload payload)
    {
        bool playerSource = false;
        switch (payload.damageSource)
        {
            case EnemyDamageSource.PlayerAttack:
            case EnemyDamageSource.PlayerFinisher:
            case EnemyDamageSource.ParryCounter:
            case EnemyDamageSource.DashAttack:
            case EnemyDamageSource.ProjectileDeflect:
                playerSource = true;
                break;
        }
        bool fromPlayer = false, fromCompanion = false;
        GameObject src = payload.instigator;
        if (payload.owner == DamageOwner.None && !playerSource && src != null)
        {
            fromPlayer = src.GetComponentInParent<PlayerCombat>() != null;
            if (!fromPlayer) fromCompanion = src.GetComponentInParent<CompanionAgent>() != null;
        }
        return KillCreditRules.OwnerOf(payload.owner, playerSource, fromPlayer, fromCompanion);
    }
}

/// <summary>
/// Dolayli oldurme odulu (kaynak kod incelemesi K08.2 C ve K34 A; kullanici karari 2026-12-09). Oyuncuya yazilan ama
/// oyuncunun kendi Kill olgusu olmayan olum (armagan, Onsezi, Nabiz, kit ve perk ikincil hasari; oyuncunun tetikledigi
/// arena nesnesi; cagrilmis yoldas; Kill olgusu olmayan birincil yol: yansitilan mermi, form darbesi, ana darbenin
/// armagan buyutmesi) CombatFactKind.IndirectKill olgusunu uretir. O olgu yalniz mevcut oldurme odullerini
/// verir (TempoManager: Savunma Butcesi ilerlemesi; SkillXpLedger: oldurme XP'si, ayni tutar ve ayni kademe sarti;
/// M/K S08/S09: O04 oldurme Tempo'su, olgunun killCredit alanindan KillCreditRules.GrantsKillTempo ile); Kill olgusunu
/// dinleyen perk ve armagan tetikleri onu GORMEZ.
///
/// Tekillik: olum aninda karar verilmez. Oyuncunun birincil darbesinin dinleyicisinde ikincil hasar oldurduyse o
/// dusmanin Kill olgusu ayni cagri yigininda gelir; o zaman olum dogrudandir ve dolayli odul iptal olur. Kalanlar kare
/// sonunda (LateUpdate) birer kez yayimlanir (IndirectKillLedger). Kok: olumu doguran olgunun koku (olgu islenirken
/// geldiyse; XP defteri ayni kokte ayni agaca en yuksek odulu bir kez verir, yani tek oyuncu eyleminin zinciri oldurme
/// XP'sini katlamaz); yoksa ayni kaynagin o karedeki ortak koku (KillCreditRules.FrameEventKey).
///
/// Sira: kare sonu yayimi diger LateUpdate'lerden sonra calisir (yurutme sirasi). Son dusmanda koşu bitisi ve ilk kayit
/// olum cagrisinin icinde olur; odul ondan SONRA gelir (silahin kendi Kill olgusu da oyle), XP run sonu ekraninin
/// kaydiyla diske girer. Olumden sonra, kare sonu gelmeden sahne degisirse bekleyen odul dusurulur (dusmanlar yok oldu).
/// </summary>
[DefaultExecutionOrder(10000)]
public sealed class IndirectKillCredit : MonoBehaviour
{
    private static IndirectKillCredit runner;
    private static readonly IndirectKillLedger ledger = new IndirectKillLedger();
    private static readonly List<PendingIndirectKill> scratch = new List<PendingIndirectKill>();
    private static PlayerCombat player;
    private static readonly Dictionary<long, long> frameRoots = new Dictionary<long, long>();
    private static int frameRootFrame = -1;
    private static bool subscribed;
    private static int carryWaitFrames;

    /// <summary>Test ve olcum: bu oturumda yayimlanan dolayli oldurme olgusu sayisi.</summary>
    public static int Published { get; private set; }
    /// <summary>Test ve olcum: Kill olgusu geldigi icin iptal edilen dolayli odul sayisi.</summary>
    public static int CancelledByDirect { get; private set; }
    /// <summary>Test ve olcum: sahne degisimini asip yeni sahnede odenmek uzere tasinan kayit sayisi.</summary>
    public static int CarriedAcrossScene { get; private set; }
    /// <summary>Test ve olcum: son yayimlanan dolayli oldurmenin turu.</summary>
    public static KillCreditKind LastCredit { get; private set; }
    /// <summary>Test ve olcum: ture gore yayimlanan dolayli oldurme sayisi (indeks = (int)KillCreditKind).</summary>
    public static readonly int[] PublishedByCredit = new int[5];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Unsubscribe();
        ledger.Reset();
        scratch.Clear();
        runner = null;
        player = null;
        frameRootFrame = -1;
        frameRoots.Clear();
        Published = 0;
        CancelledByDirect = 0;
        CarriedAcrossScene = 0;
        carryWaitFrames = 0;
        LastCredit = KillCreditKind.None;
        System.Array.Clear(PublishedByCredit, 0, PublishedByCredit.Length);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        Unsubscribe();
        EnemyBase.OnAnyDamageResolved += HandleDamageResolved;
        CombatCore.AddFactListener(HandleFact);
        SceneManager.sceneLoaded += HandleSceneLoaded;
        subscribed = true;
        EnsureRunner();
    }

    private static void Unsubscribe()
    {
        EnemyBase.OnAnyDamageResolved -= HandleDamageResolved;
        CombatCore.RemoveFactListener(HandleFact);
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        subscribed = false;
    }

    private static void EnsureRunner()
    {
        if (runner != null || !Application.isPlaying) return;
        var go = new GameObject("IndirectKillCredit") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        runner = go.AddComponent<IndirectKillCredit>();
    }

    /// <summary>Yeni kosu / yeniden deneme (RunManager.ResetRunData): onceki kosunun bekleyen odulu yeni kosuya tasinmaz.</summary>
    public static void OnRunReset() { ledger.Reset(); carryWaitFrames = 0; }

    /// <summary>Olcum: son sahne yuklemesinde bekleyen kayit karari (test okur).</summary>
    public static string LastSceneDecision = "";

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;
        player = null;
        // Olumle ayni cagri icinde sahne degisirse kare sonu odemesi araya giremez. Kosu suruyorsa (ayni kosunun bir
        // sonraki Gameplay yuklemesi) bekleyen odul DUSMEZ: yeni sahnenin ilk kare sonunda bir kez odenir (defter her kaydi
        // bir kez bosaltir, cift odeme olmaz). Kosu bittiyse ya da yeni kosu basladiysa (menu, Hub, yeniden deneme) odul
        // verilmez ve hafiza silinir. Tasinan kayitlar yok olmus dusman nesnesini tasimaz.
        RunManager run = RunManager.Instance;
        bool sameRun = ledger.PendingCount > 0 && scene.name == "Gameplay" && run != null;
        LastSceneDecision = "bekleyen " + ledger.PendingCount + ", sahne " + scene.name + ", kosu " + (run != null) + ", yeniKosu " + (run != null && run.isNewRun);
        if (!sameRun) { ledger.Reset(); carryWaitFrames = 0; return; }
        scratch.Clear();
        ledger.Drain(scratch);
        ledger.Reset();
        for (int i = 0; i < scratch.Count; i++)
        {
            PendingIndirectKill k = scratch[i];
            k.subject = null;
            ledger.Note(k);
        }
        CarriedAcrossScene += scratch.Count;
        carryWaitFrames = 60;
        scratch.Clear();
    }

    private static bool PlayerAlive()
    {
        if (player == null) player = FindAnyObjectByType<PlayerCombat>();
        return player != null && !player.IsDead;
    }

    private static void HandleDamageResolved(EnemyBase enemy, EnemyDamageResult result)
    {
        if (!subscribed || enemy == null || !result.killed || result.ignored) return;
        KillCreditKind credit = KillCreditRules.CreditOf(KillOwnership.OwnerOf(result.payload), result.isSecondary);
        if (!KillCreditRules.PendsKillReward(credit, PlayerAlive())) return;
        ledger.Note(new PendingIndirectKill
        {
            enemyId = ThreatBridge.EntityId(enemy),
            quality = ThreatBridge.QualityOf(enemy),
            credit = credit,
            rootId = CombatCore.Facts != null ? CombatCore.Facts.DispatchRoot : 0,
            sourceId = ThreatBridge.EntityId(result.payload.instigator),
            magnitude = result.healthDamageDealt,
            subject = enemy
        });
        EnsureRunner();
    }

    private static void HandleFact(CombatFact f)
    {
        if (f.kind != CombatFactKind.Kill || !f.IsPrimary || f.enemyId == 0) return;
        int before = ledger.PendingCount;
        ledger.NoteDirectKill(f.enemyId);
        if (ledger.PendingCount < before) CancelledByDirect++;
    }

    private void LateUpdate() { Flush(); }

    /// <summary>Kare sonu: bekleyen dolayli olumleri birer kez yayimlar. Olu oyuncuya odul yazilmaz.</summary>
    internal static void Flush()
    {
        if (ledger.PendingCount == 0 || CombatCore.Facts == null) return;
        // Sahne degisimini asan kayit: yeni sahnenin oyuncusu dogana kadar (en cok carryWaitFrames kare) beklenir.
        if (carryWaitFrames > 0)
        {
            carryWaitFrames--;
            if (player == null) player = FindAnyObjectByType<PlayerCombat>();
            if (player == null && carryWaitFrames > 0) return;
            carryWaitFrames = 0;
        }
        scratch.Clear();
        ledger.Drain(scratch);
        bool alive = PlayerAlive();
        for (int i = 0; i < scratch.Count && alive; i++)
        {
            PendingIndirectKill k = scratch[i];
            long root = k.rootId != 0 ? k.rootId : FrameRoot(k.sourceId, k.credit);
            LastCredit = k.credit;
            Published++;
            PublishedByCredit[(int)k.credit]++;
            CombatFact f = CombatCore.Facts.Primary(CombatFactKind.IndirectKill, root, CombatCore.Now);
            f.magnitude = k.magnitude;
            f.enemyId = k.enemyId;
            f.quality = k.quality;
            f.subject = k.subject;
            f.killCredit = k.credit; // oldurme Tempo'su ve olcum sahibi buradan okur (S08/S09)
            CombatCore.Facts.Publish(f);
        }
        scratch.Clear();
    }

    /// <summary>Ayni karede ayni kaynagin kendi koku olmayan olumlerinin ortak koku (tek alan etkisi = tek olay).</summary>
    private static long FrameRoot(int sourceId, KillCreditKind credit)
    {
        if (frameRootFrame != Time.frameCount)
        {
            frameRootFrame = Time.frameCount;
            frameRoots.Clear();
        }
        long key = KillCreditRules.FrameEventKey(sourceId, credit);
        if (!frameRoots.TryGetValue(key, out long root))
        {
            root = CombatCore.Facts.NewRoot();
            frameRoots[key] = root;
        }
        return root;
    }
}
