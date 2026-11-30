using System;
using System.Collections.Generic;

// F6 "Guard" grubu (Dash, Parry, Insan agaclari) saf kurallari. Unity'ye bagli degildir; OverhaulHarness gercek
// kaynagi derleyip dener. Davranis siniflari (GuardPerks*.cs) bu kurallari cagirir; sayilar PerkRegistry.Guard.cs'tedir.

/// <summary>Aciklik kaynagi (D14-D18; Duellocu tarzi perk'ler de ayni defteri kullanabilir).</summary>
public enum OpeningSource
{
    None = 0,
    /// <summary>Dash ile dusmanin onunden arkasina gecis (D14).</summary>
    RearPass = 1,
    /// <summary>Parry / kazanilan carpisma acikligi (OpeningTracker).</summary>
    ParryOrClash = 2,
    /// <summary>Gard kirma.</summary>
    GuardBreak = 3,
}

/// <summary>
/// Dusman basina konumsal aciklik defteri: aciklik "duration" sn surer, tek isabetle tuketilir; ayni dusmanda yeni
/// aciklik ancak "perEnemyCooldown" sn sonra acilir (ayni dusmani surekli acik tutma yok).
/// </summary>
public sealed class OpeningBook
{
    public float duration = 2.5f;
    public float perEnemyCooldown = 4f;

    private struct Entry { public float until; public OpeningSource source; }
    private readonly Dictionary<int, Entry> open = new Dictionary<int, Entry>();
    private readonly Dictionary<int, float> nextAllowed = new Dictionary<int, float>();

    public bool TryOpen(int enemyId, OpeningSource source, float now, float extraSeconds = 0f)
    {
        if (enemyId == 0) return false;
        float t;
        if (nextAllowed.TryGetValue(enemyId, out t) && now < t) return false;
        if (open.Count > 64) open.Clear();
        if (nextAllowed.Count > 128) nextAllowed.Clear();
        open[enemyId] = new Entry { until = now + Math.Max(0.1f, duration + Math.Max(0f, extraSeconds)), source = source };
        nextAllowed[enemyId] = now + perEnemyCooldown;
        return true;
    }

    public bool IsOpen(int enemyId, float now)
    {
        Entry e;
        return enemyId != 0 && open.TryGetValue(enemyId, out e) && now <= e.until;
    }

    public float Remaining(int enemyId, float now)
    {
        Entry e;
        if (enemyId == 0 || !open.TryGetValue(enemyId, out e)) return 0f;
        return Math.Max(0f, e.until - now);
    }

    /// <summary>Acik aciklik varsa tuketir (bir kez). Suresi dolmussa silinir ve false.</summary>
    public bool TryConsume(int enemyId, float now, out OpeningSource source)
    {
        source = OpeningSource.None;
        Entry e;
        if (enemyId == 0 || !open.TryGetValue(enemyId, out e)) return false;
        open.Remove(enemyId);
        if (now > e.until) return false;
        source = e.source;
        return true;
    }

    public int OpenCount(float now)
    {
        int n = 0;
        foreach (var kv in open) if (now <= kv.Value.until) n++;
        return n;
    }

    public void Reset()
    {
        open.Clear();
        nextAllowed.Clear();
    }
}

/// <summary>Dusmanin bakis yonune gore on / arka (ic carpim esikleri; yatay bakista da calisir).</summary>
public static class OpeningGeometry
{
    public const float FrontDot = 0.2f;
    public const float RearDot = -0.2f;

    public static float Dot(float fx, float fy, float tx, float ty)
    {
        float fl = (float)Math.Sqrt(fx * fx + fy * fy);
        float tl = (float)Math.Sqrt(tx * tx + ty * ty);
        if (fl < 1e-4f || tl < 1e-4f) return 0f;
        return (fx * tx + fy * ty) / (fl * tl);
    }

    public static bool IsFront(float fx, float fy, float tx, float ty) { return Dot(fx, fy, tx, ty) > FrontDot; }
    public static bool IsRear(float fx, float fy, float tx, float ty) { return Dot(fx, fy, tx, ty) < RearDot; }
}

/// <summary>
/// Tek Dash boyunca onden arkaya gecis takibi (D14/D17). Dash basinda oyuncu dusmanin ONUNDEYSE (o anki bakisa gore)
/// aday olur; Dash suresince oyuncu ayni bakisa gore ARKAYA gecer ve "range" icindeyse bir kez acilir. Dash basina en cok
/// maxTargets dusman.
/// </summary>
public sealed class RearPassTracker
{
    public float startRange = 6f;
    public float range = 3.5f;

    private struct Candidate { public float fx, fy; }
    private readonly Dictionary<int, Candidate> candidates = new Dictionary<int, Candidate>();
    private readonly HashSet<int> done = new HashSet<int>();
    private int maxTargets = 1;
    private int opened;
    private bool active;

    public bool Active { get { return active; } }
    public int Opened { get { return opened; } }

    public void Begin(int maxTargetsThisDash)
    {
        candidates.Clear();
        done.Clear();
        opened = 0;
        maxTargets = Math.Max(1, maxTargetsThisDash);
        active = true;
    }

    /// <summary>Dash basinda: dusmanin bakisi (fx,fy) ve dusmandan oyuncuya yon (tx,ty), uzaklik.</summary>
    public void AddCandidate(int enemyId, float fx, float fy, float tx, float ty, float distance)
    {
        if (!active || enemyId == 0 || distance > startRange) return;
        if (!OpeningGeometry.IsFront(fx, fy, tx, ty)) return;
        candidates[enemyId] = new Candidate { fx = fx, fy = fy };
    }

    public bool IsCandidate(int enemyId) { return candidates.ContainsKey(enemyId); }

    /// <summary>Dash suresince: aday arkaya gectiyse (ve sinir dolmadiysa) bir kez true.</summary>
    public bool Observe(int enemyId, float tx, float ty, float distance)
    {
        if (!active || opened >= maxTargets || done.Contains(enemyId)) return false;
        Candidate c;
        if (!candidates.TryGetValue(enemyId, out c)) return false;
        if (distance > range || !OpeningGeometry.IsRear(c.fx, c.fy, tx, ty)) return false;
        done.Add(enemyId);
        opened++;
        return true;
    }

    public void End()
    {
        active = false;
        candidates.Clear();
        done.Clear();
    }
}

/// <summary>
/// D18 Olum Koreografisi: farkli dusmanlardaki aciklik kullanimlari sinirli bir "ucretsiz Dash" zinciri kurar. Ayni dusman
/// bir zincirde iki kez hak vermez. Tekli boss: ayni bossta FARKLI gercek aciklik turleri (arka gecis, gard kirma, Parry
/// acikligi) sayilir; boss icin ayrica pencere basina sert tavan. Zincir dolunca ya da kopunca kilit.
/// </summary>
public sealed class OpeningChain
{
    public int maxPerChain = 3;
    public float window = 1.8f;
    public float bossWindow = 4f;
    public float lockout = 8f;
    public int bossMaxPerWindow = 2;
    public float bossGrantWindow = 12f;

    private readonly HashSet<long> used = new HashSet<long>();
    private readonly List<float> bossGrants = new List<float>();
    private int count;
    private float lastAt = float.NegativeInfinity;
    private float lastWindow;
    private float lockedUntil = float.NegativeInfinity;
    private bool active;

    public int Count { get { return active ? count : 0; } }
    public bool Locked(float now) { return now < lockedUntil; }

    public static long KeyOf(int enemyId, OpeningSource source, bool boss)
    {
        return boss ? ((long)enemyId << 4) | (long)(int)source : (long)enemyId << 4;
    }

    private void Close(float lockFrom)
    {
        if (active) lockedUntil = lockFrom + lockout;
        active = false;
        count = 0;
        used.Clear();
    }

    /// <summary>Aciklik kullanildi: ucretsiz Dash hakki verilirse true.</summary>
    public bool TryGrant(int enemyId, OpeningSource source, bool boss, float now)
    {
        if (enemyId == 0) return false;
        if (active && now - lastAt > lastWindow) Close(lastAt + lastWindow);
        if (now < lockedUntil) return false;

        long key = KeyOf(enemyId, source, boss);
        if (used.Contains(key)) return false;
        if (boss)
        {
            for (int i = bossGrants.Count - 1; i >= 0; i--)
                if (now - bossGrants[i] > bossGrantWindow) bossGrants.RemoveAt(i);
            if (bossGrants.Count >= bossMaxPerWindow) return false;
            bossGrants.Add(now);
        }

        used.Add(key);
        count++;
        active = true;
        lastAt = now;
        lastWindow = boss ? bossWindow : window;
        if (count >= maxPerChain) Close(now);
        return true;
    }

    public void Reset()
    {
        used.Clear();
        bossGrants.Clear();
        count = 0;
        active = false;
        lastAt = float.NegativeInfinity;
        lockedUntil = float.NegativeInfinity;
    }
}

/// <summary>Son N anahtari hatirlar: "farkli dusman / farkli saldiri" denetimi (P25).</summary>
public sealed class DistinctRecent
{
    public int memory = 2;
    private readonly List<long> keys = new List<long>();

    public bool IsEmpty { get { return keys.Count == 0; } }
    public bool Contains(long key) { return keys.Contains(key); }

    /// <summary>Hafiza bos degilse ve anahtar son N icinde yoksa true ("farkli"). Sonra anahtari hafizaya yazar.</summary>
    public bool PushIsDistinct(long key)
    {
        bool distinct = keys.Count > 0 && !keys.Contains(key);
        keys.Remove(key);
        keys.Add(key);
        while (keys.Count > Math.Max(1, memory)) keys.RemoveAt(0);
        return distinct;
    }

    public void Reset() { keys.Clear(); }

    /// <summary>Boss icin saldiri adi da anahtara girer (ayni bossun farkli anlamli saldirilari).</summary>
    public static long KeyFor(int enemyId, string attackKey, bool boss)
    {
        if (!boss || string.IsNullOrEmpty(attackKey)) return enemyId;
        unchecked
        {
            int h = 17;
            for (int i = 0; i < attackKey.Length; i++) h = h * 31 + attackKey[i];
            return ((long)enemyId << 32) ^ (uint)h;
        }
    }
}

/// <summary>
/// Celik enerjisi (P22-P26). Carpisma sonucu banda ve dusman saldirisinin carpisma gucune gore dolar; farkli dusman
/// (ya da bossun farkli saldirisi) ek enerji verir (P25). Halka (P23) ve direnc (P24) harcar; tam doluyken bir sonraki
/// gercek ustun carpisma sok dalgasini bosaltir (P26). Bir sure carpisma olmazsa yavasca azalir.
/// </summary>
public sealed class SteelEnergy
{
    public const float Capacity = 100f;
    public float lostGain = 5f;
    public float evenGain = 15f;
    public float wonGain = 25f;
    public float overwhelmGain = 35f;
    public float minPower = 1f;
    public float maxPower = 1.6f;
    public float distinctBonus = 12f;
    public float decayDelay = 6f;
    public float decayPerSecond = 5f;
    public float ringCost = 20f;
    public float ringMinEnergy = 40f;
    public float ringCooldown = 3f;
    public float resistCost = 30f;
    public float resistCooldown = 3.5f;
    public float waveLockout = 8f;

    public readonly BudgetPool Pool = new BudgetPool(Capacity);
    public readonly DistinctRecent Recent = new DistinctRecent { memory = 2 };
    private float lastGainAt = float.NegativeInfinity;
    private float ringReadyAt = float.NegativeInfinity;
    private float resistReadyAt = float.NegativeInfinity;
    private float waveReadyAt = float.NegativeInfinity;

    public float BandGain(ClashBand band)
    {
        switch (band)
        {
            case ClashBand.Overwhelm: return overwhelmGain;
            case ClashBand.Won: return wonGain;
            case ClashBand.Even: return evenGain;
            default: return lostGain;
        }
    }

    /// <summary>Dusman saldirisinin carpisma gucunun etkisi (1 = normal vurus; agir/boss daha cok, tavanli).</summary>
    public float PowerScale(float clashPower)
    {
        if (clashPower <= 0f) return minPower;
        return clashPower < minPower ? minPower : (clashPower > maxPower ? maxPower : clashPower);
    }

    /// <summary>Carpisma enerjisi: eklenen miktar. distinctEnabled: P25 acik. Kayip carpisma farkli-dusman eki vermez.</summary>
    public float OnClash(ClashBand band, float clashPower, long distinctKey, bool distinctEnabled, float now)
    {
        float gain = BandGain(band) * PowerScale(clashPower);
        bool distinct = band >= ClashBand.Even && Recent.PushIsDistinct(distinctKey);
        if (distinct && distinctEnabled) gain += distinctBonus;
        lastGainAt = now;
        return Pool.Add(gain);
    }

    public void Tick(float now, float dt)
    {
        if (dt <= 0f || Pool.Value <= 0f) return;
        if (now - lastGainAt < decayDelay) return;
        Pool.Take(decayPerSecond * dt);
    }

    /// <summary>P23: halka icin harcama (enerji en az ringMinEnergy, bekleme dolmus). Harcandiysa true.</summary>
    public bool TrySpendRing(float now)
    {
        if (now < ringReadyAt || Pool.Value < ringMinEnergy) return false;
        if (!Pool.TrySpend(ringCost)) return false;
        ringReadyAt = now + ringCooldown;
        return true;
    }

    /// <summary>P24: sendelemeyi onlemek icin harcama.</summary>
    public bool TrySpendResist(float now)
    {
        if (now < resistReadyAt) return false;
        if (!Pool.TrySpend(resistCost)) return false;
        resistReadyAt = now + resistCooldown;
        return true;
    }

    public bool WaveReady(float now) { return Pool.IsFull && now >= waveReadyAt; }

    /// <summary>P26: tam enerjiyi bosaltir (yalniz Kazanma/Ezici bandinda). Bosaltildiysa true.</summary>
    public bool TryDischargeWave(ClashBand band, float now)
    {
        if (band != ClashBand.Won && band != ClashBand.Overwhelm) return false;
        if (!WaveReady(now)) return false;
        Pool.Clear();
        waveReadyAt = now + waveLockout;
        return true;
    }

    /// <summary>P26 sok dalgasinin denge orani (azami dengenin orani): taban + saldiri gucu payi, tavanli.</summary>
    public static float WaveBalanceFraction(float clashPower, float baseFraction, float perPower, float cap)
    {
        float f = baseFraction + perPower * Math.Max(0f, clashPower);
        return f > cap ? cap : f;
    }

    public void Reset()
    {
        Pool.Clear();
        Recent.Reset();
        lastGainAt = float.NegativeInfinity;
        ringReadyAt = float.NegativeInfinity;
        resistReadyAt = float.NegativeInfinity;
        waveReadyAt = float.NegativeInfinity;
    }
}

/// <summary>
/// Irade (H22-H26): gercek agir/alan saldirisindan basarili kurtulma doldurur (ayni dusmanin ayni saldirisi kisa surede
/// tekrar sayilmaz; hasar almak hic doldurmaz). Agir sendelemeyi onlemek icin harcanir (H23). Dusuk canda basarili savunma
/// ve dogrudan isabet azalmayi durdurur, isabet az miktar ekler (H24). Tam doluyken gecici kararlilik hali (H26): sure,
/// sonra kilit; hal suresince kazanc yok.
/// </summary>
public sealed class WillPool
{
    public const float Capacity = 100f;
    public float heavyGain = 25f;
    public float repeatWindow = 3f;
    public float decayDelay = 5f;
    public float decayPerSecond = 4f;
    public float freezeSeconds = 4f;
    public float hitGain = 5f;
    public float hitInterval = 1.5f;
    public float resistCost = 35f;
    public float resistCooldown = 3f;
    public float resolveSeconds = 6f;
    public float resolveLockout = 14f;

    public readonly BudgetPool Pool = new BudgetPool(Capacity);
    private readonly Dictionary<long, float> lastByAttack = new Dictionary<long, float>();
    private float lastGainAt = float.NegativeInfinity;
    private float frozenUntil = float.NegativeInfinity;
    private float nextHitGainAt = float.NegativeInfinity;
    private float resistReadyAt = float.NegativeInfinity;
    private float resolveUntil = float.NegativeInfinity;
    private float resolveReadyAt = float.NegativeInfinity;

    public bool ResolveActive(float now) { return now < resolveUntil; }
    public float ResolveRemaining(float now) { return Math.Max(0f, resolveUntil - now); }

    /// <summary>Gercek agir saldiridan basarili kurtulma: eklenen miktar. attackKey: dusman + saldiri adi.</summary>
    public float OnHeavyDefense(long attackKey, float now)
    {
        if (ResolveActive(now)) return 0f;
        float t;
        if (lastByAttack.TryGetValue(attackKey, out t) && now - t < repeatWindow) { lastByAttack[attackKey] = now; return 0f; }
        if (lastByAttack.Count > 64) lastByAttack.Clear();
        lastByAttack[attackKey] = now;
        lastGainAt = now;
        return Pool.Add(heavyGain);
    }

    /// <summary>H24: dusuk canda dogrudan isabet. Aralikli kucuk kazanc + azalmayi dondurur.</summary>
    public float OnLowHealthHit(float now)
    {
        Freeze(now);
        if (ResolveActive(now) || now < nextHitGainAt) return 0f;
        nextHitGainAt = now + hitInterval;
        return Pool.Add(hitGain);
    }

    /// <summary>H24: azalmayi freezeSeconds dondurur.</summary>
    public void Freeze(float now) { frozenUntil = Math.Max(frozenUntil, now + freezeSeconds); }

    public void Tick(float now, float dt)
    {
        if (dt <= 0f || Pool.Value <= 0f) return;
        if (now < frozenUntil || now - lastGainAt < decayDelay) return;
        Pool.Take(decayPerSecond * dt);
    }

    /// <summary>H23: agir sendelemeyi onlemek icin harcama.</summary>
    public bool TrySpendResist(float now)
    {
        if (now < resistReadyAt) return false;
        if (!Pool.TrySpend(resistCost)) return false;
        resistReadyAt = now + resistCooldown;
        return true;
    }

    /// <summary>H26: tam Irade'de kararlilik hali baslar (Irade tamamen harcanir). Basladiysa true.</summary>
    public bool TryStartResolve(float now)
    {
        if (!Pool.IsFull || ResolveActive(now) || now < resolveReadyAt) return false;
        Pool.Clear();
        resolveUntil = now + resolveSeconds;
        resolveReadyAt = resolveUntil + resolveLockout;
        return true;
    }

    public void Reset()
    {
        Pool.Clear();
        lastByAttack.Clear();
        lastGainAt = float.NegativeInfinity;
        frozenUntil = float.NegativeInfinity;
        nextHitGainAt = float.NegativeInfinity;
        resistReadyAt = float.NegativeInfinity;
        resolveUntil = float.NegativeInfinity;
        resolveReadyAt = float.NegativeInfinity;
    }
}

/// <summary>
/// H21: ayni turden olumsuz etki kisa surede tekrarlanirsa sure kisalir (2. kez secondFactor, 3. ve sonrasi thirdFactor).
/// Tur basina ayri sayilir; pencere disindaki eski kayitlar dusurulur.
/// </summary>
public sealed class RepeatControlDampener
{
    public float window = 8f;
    public float secondFactor = 0.65f;
    public float thirdFactor = 0.5f;
    private readonly Dictionary<int, List<float>> times = new Dictionary<int, List<float>>();

    /// <summary>Bu uygulamayi kaydeder ve sure carpanini dondurur.</summary>
    public float Register(int kind, float now)
    {
        List<float> l;
        if (!times.TryGetValue(kind, out l)) { l = new List<float>(); times[kind] = l; }
        for (int i = l.Count - 1; i >= 0; i--) if (now - l[i] > window) l.RemoveAt(i);
        int prior = l.Count;
        l.Add(now);
        if (l.Count > 8) l.RemoveAt(0);
        return prior == 0 ? 1f : (prior == 1 ? secondFactor : thirdFactor);
    }

    public void Reset() { times.Clear(); }
}

/// <summary>H25: belirli bir kontrol turune gecici direnc (sure carpani). Tur basina bekleme.</summary>
public sealed class ControlResist
{
    public float duration = 5f;
    public float cooldown = 10f;
    public float factor = 0.5f;
    private readonly Dictionary<int, float> until = new Dictionary<int, float>();
    private readonly Dictionary<int, float> readyAt = new Dictionary<int, float>();

    public bool TryGrant(int kind, float now)
    {
        float r;
        if (readyAt.TryGetValue(kind, out r) && now < r) return false;
        until[kind] = now + duration;
        readyAt[kind] = now + cooldown;
        return true;
    }

    public bool Active(int kind, float now)
    {
        float u;
        return until.TryGetValue(kind, out u) && now < u;
    }

    public float Factor(int kind, float now) { return Active(kind, now) ? factor : 1f; }

    public void Reset() { until.Clear(); readyAt.Clear(); }
}

/// <summary>Oda basina perk iyilestirme butcesi (azami canin orani): P12, H13, H28 ortak kullanir; sinirsiz iyilesme yok.</summary>
public sealed class HealBudget
{
    public float capacity01 = 0.25f;
    private float used01;

    public float Remaining01 { get { return Math.Max(0f, capacity01 - used01); } }

    /// <summary>Istenen orani butceden verir; donen deger gercekten verilen orandir (0 olabilir).</summary>
    public float Grant(float request01)
    {
        if (request01 <= 0f) return 0f;
        float g = Math.Min(request01, Remaining01);
        used01 += g;
        return g;
    }

    public void Reset() { used01 = 0f; }
}

/// <summary>
/// Kurulup kisa pencerede bir kez tetiklenen, oda basina tek odul (D19 Acilis Hamlesi). Kurulum basarisiz olursa (iska)
/// hak kaybolmaz; basari odanin hakkini bitirir.
/// </summary>
public sealed class RoomOnceWindow
{
    public float window = 0.8f;
    private float armedUntil = float.NegativeInfinity;
    private bool spent;

    public bool Spent { get { return spent; } }

    public void Arm(float now) { if (!spent) armedUntil = now + window; }
    public bool Armed(float now) { return !spent && now <= armedUntil; }

    public bool TryFire(float now)
    {
        if (!Armed(now)) return false;
        spent = true;
        armedUntil = float.NegativeInfinity;
        return true;
    }

    public void Reset() { spent = false; armedUntil = float.NegativeInfinity; }
}

/// <summary>
/// P13 Sabirli Celik: belirli sure saldiri baslatmadan hazir beklemek sonraki Parry'nin toparlanmasini kisaltir. Kullanim
/// sonrasi bekleme; saldiri sayaci sifirlar. Birikim yok (tek sabit indirim).
/// </summary>
public sealed class PatienceGate
{
    public float idleSeconds = 1.5f;
    public float cooldown = 4f;
    private float lastAttack = float.NegativeInfinity;
    private float readyAt = float.NegativeInfinity;
    private bool seeded;

    public void Seed(float now) { if (!seeded) { lastAttack = now; seeded = true; } }
    public void OnAttack(float now) { lastAttack = now; seeded = true; }
    public bool Ready(float now) { return seeded && now - lastAttack >= idleSeconds && now >= readyAt; }
    public void OnUsed(float now) { readyAt = now + cooldown; lastAttack = now; }
    public void Reset() { lastAttack = float.NegativeInfinity; readyAt = float.NegativeInfinity; seeded = false; }
}

/// <summary>Guard grubunun kucuk saf kurallari.</summary>
public static class GuardMath
{
    /// <summary>Boss sinifi (boss + mini boss): cekilmez, kilitlenmez, sersemletilmez; yerine sinirli denge baskisi.</summary>
    public static bool IsBossClass(ThreatQuality q) { return q == ThreatQuality.Boss || q == ThreatQuality.MiniBoss; }

    /// <summary>Agir hedef (elit ve uzeri): kisa tereddut/sersemleme yerine denge baskisi alir.</summary>
    public static bool IsHeavyTarget(ThreatQuality q) { return (int)q >= (int)ThreatQuality.Elite; }

    /// <summary>Gercek agir tehdit (agir ya da alan saldirisi, gercek dusman).</summary>
    public static bool IsHeavyThreat(ThreatWeight w, ThreatQuality q) { return q != ThreatQuality.None && w != ThreatWeight.Light; }

    /// <summary>Basarili savunma sonucu (kacinma, Parry, carpisma ustunlugu/dengesi, Kanli Kabul).</summary>
    public static bool IsDefenseAnswer(CombatFactKind k)
    {
        switch (k)
        {
            case CombatFactKind.Dodge:
            case CombatFactKind.LastMomentDodge:
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry:
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm:
            case CombatFactKind.ClashEven:
            case CombatFactKind.BloodAccept:
                return true;
            default:
                return false;
        }
    }

    public static bool IsClashKind(CombatFactKind k)
    {
        return k == CombatFactKind.ClashWon || k == CombatFactKind.ClashOverwhelm || k == CombatFactKind.ClashEven
            || k == CombatFactKind.ClashLost || k == CombatFactKind.ClashCrushed;
    }

    public static ClashBand BandOf(CombatFactKind k)
    {
        switch (k)
        {
            case CombatFactKind.ClashOverwhelm: return ClashBand.Overwhelm;
            case CombatFactKind.ClashWon: return ClashBand.Won;
            case CombatFactKind.ClashEven: return ClashBand.Even;
            // V3 P5 ezici yenilgi: yenilgi ailesi (enerji kazanci lostGain, farkli-dusman eki ve halka yok).
            case CombatFactKind.ClashCrushed: return ClashBand.Crushed;
            default: return ClashBand.Lost;
        }
    }

    /// <summary>D21: saldiri yonu Dash yonunun tersine mi (aci esigi derece).</summary>
    public static bool IsReversal(float dashX, float dashY, float aimX, float aimY, float minDegrees)
    {
        float d = OpeningGeometry.Dot(dashX, dashY, aimX, aimY);
        double cos = Math.Cos(minDegrees * Math.PI / 180.0);
        return d <= cos;
    }

    /// <summary>D27: Dash duvarla erken mi kesildi.</summary>
    public static bool IsEarlyCut(float progress01, float maxProgress01) { return progress01 >= 0f && progress01 <= maxProgress01; }

    /// <summary>Ayni dusmanin ayni saldirisi icin anahtar (H22 tekrar siniri).</summary>
    public static long AttackKey(int enemyId, string attackKey)
    {
        return DistinctRecent.KeyFor(enemyId, string.IsNullOrEmpty(attackKey) ? "attack" : attackKey, true);
    }
}
