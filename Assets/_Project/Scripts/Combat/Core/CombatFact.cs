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
    /// <summary>
    /// V3: saldiri Hazirlik alt evresinde Dash/Parry ile iptal edildi (tasarim 5). Notr: odul, Es ya da hata degil; ayni
    /// kokteki AttackStarted'in gecici etkilerini (Olcu V, Karsilik Gucu tuketimi) geri almak icin.
    /// </summary>
    AttackCancelled = 22,
    /// <summary>
    /// Dolayli oldurme (K08.2 C, K34 A; 2026-12-09): oyuncuya yazilan ama oyuncunun kendi oldurucu darbesi olmayan olum
    /// (armagan, Onsezi, Nabiz, kit ve perk ikincil hasari; oyuncunun tetikledigi cevre tehlikesi; cagrilmis yoldas).
    /// YALNIZ mevcut oldurme odullerini tasir (Savunma Butcesi ilerlemesi, oldurme XP'si, O04 oldurme Tempo'su; Kill ile
    /// ayni tutar; sahibi killCredit alanindadir). Yeni
    /// saldiri, isabet, kombo, savunma basarisi ya da kirilma DEGILDIR; Kill dinleyen perk ve armagan tetikleri bunu
    /// gormez (KillCreditRules). Dusman basina en cok bir kez, kare sonunda yayimlanir (IndirectKillCredit).
    /// </summary>
    IndirectKill = 23,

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

    // V3 hata/ceza olgulari (hata bandinda: odul yok; ceza kilidi ActionResolver.ApplyPunish ile ayrica)
    /// <summary>Parry penceresi hicbir tehdit karsilamadan kapandi (tasarim 4.1 "bosa").</summary>
    ParryWhiffed = 60,
    /// <summary>Pencere acikken tehdit sektor disindan geldi: yanlis yon korumaz.</summary>
    ParryWrongDirection = 61,
    /// <summary>Oyuncunun saldirisi dusman tarafindan bloklandi (geri tepme).</summary>
    AttackBlocked = 62,
    /// <summary>Oyuncunun saldirisi dusman tarafindan Parry'lendi.</summary>
    AttackParriedByEnemy = 63,
    /// <summary>Oyuncunun saldirisi dusman tarafindan Perfect Parry'lendi (agir aciklik).</summary>
    AttackPerfectParriedByEnemy = 64,
    /// <summary>Clash ezici yenilgi (V3 bes bant; ClashLost'un agir hali).</summary>
    ClashCrushed = 65,
    /// <summary>Oyuncunun gardi kirildi (dusmanin gardi kirilmasi GuardBroken'dir).</summary>
    PlayerGuardBroken = 66,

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
    /// <summary>
    /// V3 P8 cifte kirilma (tasarim 3.4, 6.4): dusmanin gardi ve dengesi birlikte kirildi, buyuk aciklik basladi
    /// (magnitude = aciklik suresi). Kirilma olgularinin ikincil olgusu olarak yayimlanir (derinlik 1): birincil odul
    /// uretmez (odul kirilma olgularinda zaten var); darbe hissi ve rapor bunu okur.
    /// </summary>
    DoubleBreak = 86,

    // Notr savunma (90-99): tehdit savunuldu ama ODUL BANDI DISINDA (IsDefenseSuccess false)
    /// <summary>
    /// V3 yonlu Gard / Kanli Durus isabeti karsiladi (ThreatOutcome.Guarded). Tempo, Karsilik Gucu, Olcu notasi, XP,
    /// Savunma Butcesi ve kalp adimi URETMEZ (tasarim 3.4: dusuk odullu guvenlik, gard farmi yok).
    /// </summary>
    Guarded = 90,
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
    /// <summary>
    /// V3 P9: kirilma oyuncunun Parry gard baskisinin urunu (defenseOutcome ile birlikte). Normal ilerleme degildir; Savunma
    /// Butcesi bunu azaltilmis ve rakip basi sinirli ilerleme olarak sayar (DefenseBudget.PressureBreakProgress).
    /// </summary>
    public bool pressureBreak;
    /// <summary>
    /// IndirectKill olgusunda olumun kime yazildigi (KillCreditKind; IndirectKillCredit doldurur). Oldurme Tempo'su
    /// (KillCreditRules.GrantsKillTempo) ve olcum bunu okur; diger olgularda None.
    /// </summary>
    public KillCreditKind killCredit;
    /// <summary>
    /// S27: Dodge olgusu kitin gercek yer degistirmesindeki dokunulmazliktan (Ikiz Gecis) geldi. Dash ile ayni olgu turu ve
    /// ayni Savunma Butcesi; yalniz telemetri ve savas analizi ayri sayar. Son an kacinmasi sayilmaz (ThreatBridge.TryDodge).
    /// </summary>
    public bool relocationDodge;

    public bool IsPrimary { get { return depth == 0; } }

    /// <summary>V3 P9: Parry baskisinin kirdigi gard/denge: kontrollu (azaltilmis, rakip basi sinirli) butce ilerlemesi.</summary>
    public static bool CountsAsPressureProgress(CombatFact f)
    {
        return f.IsPrimary && f.pressureBreak
            && (f.kind == CombatFactKind.GuardBroken || f.kind == CombatFactKind.BalanceBroken);
    }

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
    /// <summary>Savunuldu ama odulsuz (Gard): hicbir odul abonesi bunu basari saymaz.</summary>
    public static bool IsNeutralDefense(CombatFactKind k) { return (int)k >= 90 && (int)k < 100; }

    /// <summary>Oyuncunun kendi savunma hatasi (zincirleri bozar; odul yok).</summary>
    public static bool IsDefenseFailure(CombatFactKind k)
    {
        switch (k)
        {
            case CombatFactKind.ParryFailed:
            case CombatFactKind.DodgeFailed:
            case CombatFactKind.ClashLost:
            case CombatFactKind.BloodAcceptFailed:
            case CombatFactKind.ParryWhiffed:
            case CombatFactKind.ParryWrongDirection:
            case CombatFactKind.ClashCrushed:
            case CombatFactKind.PlayerGuardBroken:
                return true;
            default:
                return false;
        }
    }

    /// <summary>Rakip oyuncunun saldirisini karsiladi (blok, Parry, Perfect Parry): oyuncuya ceza kilidi, odul yok.</summary>
    public static bool IsAttackPunished(CombatFactKind k)
    {
        return k == CombatFactKind.AttackBlocked || k == CombatFactKind.AttackParriedByEnemy
            || k == CombatFactKind.AttackPerfectParriedByEnemy;
    }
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
    /// <summary>
    /// Su an abonelere iletilen olgunun koku; iletim disinda 0. Bir olgunun isleyicisinde dogan yan etki (ikincil hasarla
    /// olum) hangi oyuncu eyleminden geldigini buradan okur (IndirectKillCredit).
    /// </summary>
    public long DispatchRoot { get; private set; }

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
        if (h == null) return;
        long outer = DispatchRoot;
        DispatchRoot = fact.rootId;
        try { h(fact); }
        finally { DispatchRoot = outer; }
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
