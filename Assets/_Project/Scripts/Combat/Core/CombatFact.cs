using System;
using System.Collections.Generic;

/// <summary>Dovuste cozulmus, odullendirilebilir ya da cezalandirilabilir tek bir olgu.</summary>
public enum CombatFactKind
{
    None = 0,

    // Saldiri
    AttackStarted = 10,
    AttackWhiffed = 11,
    HitLanded = 12,
    AccentLanded = 13,
    GuardBroken = 14,
    BalanceBroken = 15,
    Kill = 16,
    Execution = 17,
    ProjectileReflectHit = 18,
    OpeningUsed = 19,
    /// <summary>Kacinilan saldirinin sahibine kisa pencerede gercek isabet (tehdit basina bir; isabet kokunde).</summary>
    DodgeCounterHit = 20,
    /// <summary>Kanli Kabul ile karsilanan saldirinin sahibine kisa pencerede gercek isabet (tehdit basina bir).</summary>
    BloodCounterHit = 21,

    // Savunma (her tehdit en cok bir tanesini uretir)
    Parry = 30,
    PerfectParry = 31,
    Dodge = 32,
    LastMomentDodge = 33,
    ClashWon = 34,
    ClashOverwhelm = 35,
    ClashEven = 36,
    BloodAccept = 37,

    // Hata (negatif XP ve rapor)
    ParryFailed = 50,
    DodgeFailed = 51,
    ClashLost = 52,
    BloodAcceptFailed = 53,
    DamageTaken = 54,
    HeavyDamageTaken = 55,
    PatternBroken = 56,
    /// <summary>Iblis sonsuz zinciri gercek bir dusman darbesiyle koptu (iska ile kopma ComboDropped, notr).</summary>
    ChainLost = 57,
    /// <summary>Insan: ritim vurusu icin erken basilan ("ERKEN") saldiri gercek bir dusmana indi.</summary>
    RhythmMissed = 58,
    /// <summary>Dash bittikten kisa sure icinde tuzak/zemin tehlikesi hasari (Dash basina bir).</summary>
    TrapCaught = 59,

    // Akis
    PatternCompleted = 70,
    HardPatternCompleted = 71,
    PulseOverlap = 72,
    PulseFullTurn = 73,
    HeartTriggered = 74,
    TierUp = 75,
    TierDown = 76,
    TierCrash = 77,
    PeakHeld = 78,
    RhythmHit = 79,
    Riposte = 80,
    ChainSustained = 81,
    ShadowLungeHit = 82,
    VariedActionChain = 83,
    /// <summary>
    /// Kacinilan tehdit alan (Area) agirlikliydi: Dodge/LastMomentDodge ile ayni kokte ek nitelik. Savunma bandinda DEGIL
    /// (ikinci savunma odulu, Tempo ya da kalp adimi uretmesin); XP defteri ayni kok ve agacta en yuksek odulu verir.
    /// </summary>
    AreaDodge = 84,
    /// <summary>Kombo art arda iskayla dagildi (notr: XP ve ceza yok; C05 Toparlanma kirilma olarak okur).</summary>
    ComboDropped = 85,
}

/// <summary>Olgunun bagli oldugu dusmanin sinifi; XP carpani ve efekt siddeti buradan gelir (belge 4.2).</summary>
public enum ThreatQuality
{
    None = 0,
    Normal = 1,
    Strong = 2,
    Elite = 3,
    MiniBoss = 4,
    Boss = 5,
}

public struct CombatFact
{
    public CombatFactKind kind;
    /// <summary>Bu olgunun ait oldugu kok olay (oyuncunun bir girdisi ya da bir dusman saldirisi).</summary>
    public long rootId;
    /// <summary>0 = birincil. Bir perk, jeton ya da efektin urettigi olgular 1 ve uzeri (ikincil).</summary>
    public int depth;
    /// <summary>Savunma olgularinda cozulmus tehdidin kimligi; yoksa 0.</summary>
    public int threatId;
    /// <summary>Ilgili dusmanin oturum ici kimligi; yoksa 0.</summary>
    public int enemyId;
    public ThreatQuality quality;
    /// <summary>Olguya ozgu buyukluk: hasar, emilen hasar, ilerleme degeri vb.</summary>
    public float magnitude;
    public float time;
    /// <summary>Unity tarafindaki nesne (EnemyBase vb.); saf siniflar okumaz.</summary>
    public object subject;
    /// <summary>
    /// Olgu bir savunma sonucunun urunu (Riposte ya da savunma Dash'inin kirdigi gard/denge): basari sayilir, XP uretir,
    /// ama Savunma Butcesini yenileyen ilerleme DEGILDIR (savunma -> kirilma -> yenileme -> savunma dongusu kurulmaz).
    /// </summary>
    public bool defenseOutcome;

    public bool IsPrimary { get { return depth == 0; } }

    /// <summary>Bu olgu Savunma Butcesini ilerleme olarak yenileyebilir mi (isabet, kirilma, oldurme; savunma urunu degil).</summary>
    public static bool CountsAsBudgetProgress(CombatFact f)
    {
        if (!f.IsPrimary || f.defenseOutcome) return false;
        switch (f.kind)
        {
            case CombatFactKind.HitLanded:
            case CombatFactKind.ShadowLungeHit:
            case CombatFactKind.GuardBroken:
            case CombatFactKind.BalanceBroken:
            case CombatFactKind.Kill:
            case CombatFactKind.ProjectileReflectHit:
                return true;
            default:
                return false;
        }
    }

    public static bool IsDefenseSuccess(CombatFactKind k) { return (int)k >= 30 && (int)k < 50; }
    public static bool IsMistake(CombatFactKind k) { return (int)k >= 50 && (int)k < 70; }
}

/// <summary>
/// Olgu yolu ve dongu bekcisi (belge 12.1 "Proc Controller").
/// Kurallar:
///  1) Her kok olay bir kimlik alir (NewRoot). Bir olgunun tetikledigi ikincil etki, olgusunu Child ile uretir: derinlik artar.
///  2) Birincil oduller (Tempo, XP, Nabiz adimi, Olcu notasi, Karsilik Gucu) yalniz derinligi 0 olan olgulardan dogar;
///     aboneler fact.IsPrimary'ye bakar. Boylece ikincil hasar kendi basina yeni odul zinciri kuramaz.
///  3) MaxDepth'i asan olgu yayimlanmaz.
///  4) TryConsume: ayni kokten ayni etiketle en cok N kez tetikleme (ornegin "bir saldiri basina bir kalp adimi").
/// </summary>
public sealed class CombatFactBus
{
    public const int MaxDepth = 3;

    public event Action<CombatFact> OnFact;

    private long nextRoot = 1;
    private readonly Dictionary<long, Dictionary<string, int>> consumed = new Dictionary<long, Dictionary<string, int>>();
    private readonly Queue<long> rootOrder = new Queue<long>();
    private const int RootMemory = 256;

    private int publishing;
    private readonly Queue<CombatFact> deferred = new Queue<CombatFact>();

    public int PublishedCount { get; private set; }
    public int DroppedCount { get; private set; }

    public long NewRoot()
    {
        long id = nextRoot++;
        rootOrder.Enqueue(id);
        while (rootOrder.Count > RootMemory) consumed.Remove(rootOrder.Dequeue());
        return id;
    }

    public CombatFact Primary(CombatFactKind kind, long rootId, float time)
    {
        return new CombatFact { kind = kind, rootId = rootId, depth = 0, time = time };
    }

    /// <summary>parent olgusunun tetikledigi ikincil olgu.</summary>
    public static CombatFact Child(CombatFact parent, CombatFactKind kind)
    {
        CombatFact f = parent;
        f.kind = kind;
        f.depth = parent.depth + 1;
        f.magnitude = 0f;
        return f;
    }

    /// <summary>
    /// Olguyu abonelere iletir. Bir abone yayim sirasinda yeni olgu yayimlarsa sirayla (derinlik onceligi degil,
    /// gelis sirasi) islenir: ic ice cagri yigini olusmaz, cozum sirasi deterministiktir.
    /// </summary>
    public void Publish(CombatFact fact)
    {
        if (fact.kind == CombatFactKind.None) return;
        if (fact.depth > MaxDepth) { DroppedCount++; return; }
        if (publishing > 0) { deferred.Enqueue(fact); return; }

        publishing++;
        try
        {
            Dispatch(fact);
            int guard = 0;
            while (deferred.Count > 0 && guard++ < 512) Dispatch(deferred.Dequeue());
            if (deferred.Count > 0) { DroppedCount += deferred.Count; deferred.Clear(); }
        }
        finally { publishing--; }
    }

    private void Dispatch(CombatFact fact)
    {
        PublishedCount++;
        Action<CombatFact> h = OnFact;
        if (h != null) h(fact);
    }

    /// <summary>Bu kok icin "tag" etiketi en cok "max" kez tuketilebilir. Tuketildiyse true.</summary>
    public bool TryConsume(long rootId, string tag, int max = 1)
    {
        if (rootId == 0 || string.IsNullOrEmpty(tag)) return true;
        Dictionary<string, int> tags;
        if (!consumed.TryGetValue(rootId, out tags))
        {
            tags = new Dictionary<string, int>();
            consumed[rootId] = tags;
        }
        int n;
        tags.TryGetValue(tag, out n);
        if (n >= max) return false;
        tags[tag] = n + 1;
        return true;
    }

    public void Reset()
    {
        consumed.Clear();
        rootOrder.Clear();
        deferred.Clear();
    }
}
