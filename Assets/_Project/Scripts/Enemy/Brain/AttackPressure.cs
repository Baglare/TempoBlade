using System;

// Combat V3 P4 — dusman aktif savunmasinin saf kurallari (tasarim 3.3, 3.4, 4.1, 4.2, 6.1; plan karari 1 "Ritim okuma").
// UnityEngine'siz: EnemyBrain, EnemyDefenseController ve PlayerCombat bunlari cagirir; konsol denemesi ayni kodu derler.
// Ilke: savunma zar degildir ve oyuncunun girdisini, tamponunu ya da gizli beklemesini OKUMAZ. Her dusman yalniz kendisine
// yonelen, on yayindan gelen, taahhut edilmis (gorunur) oyuncu saldirilarini gozler.
// V3 P10 (kullanici duzeltmesi 2026-11-30; plan P10 karari 1'in yerine gecer): Saldiri Baskisi IKI bagimsiz kanaldir.
//  - YUK (0..1) "ne kadar dovuluyorum": her gozlenen saldiri arttirir, ritimden/hamleden/yonden bagimsiz; bekleme, bu dusmanin
//    savunmasi, kirilma/sendeleme ve oyuncunun bu dusmana basarili savunmasi dusurur. Duzensiz spam savunmayi kapatamaz.
//  - OKUMA (0..1) "ne yapacagini biliyorum": eski ritim okumasi aynen; savunmanin OLUP OLMAYACAGINI degil KALITESINI belirler
//    (Perfect Parry yalniz okumayla). Baski = max(okuma, yuk).

/// <summary>Dusmanin oyuncu saldirisina verdigi aktif savunma (arketip verisi secer).</summary>
public enum EnemyDefenseKind
{
    None = 0,
    /// <summary>Gard sayaci emer; oyuncu geri teper (AttackBlocked, punishEnemyBlock).</summary>
    Block = 1,
    /// <summary>Hasar yok; oyuncuya Parry cezasi (AttackParriedByEnemy, punishEnemyParry).</summary>
    Parry = 2,
    /// <summary>Agir aciklik (AttackPerfectParriedByEnemy, punishEnemyPerfectParry).</summary>
    PerfectParry = 3,
    /// <summary>Gorunur yan siyrilma hamlesi (saldiri hattindan cikar; zar ile hasar yok sayma yok).</summary>
    Slip = 4,
    /// <summary>Darbeyi zirhla alip karsi vurus hamlesi.</summary>
    ArmoredCounter = 5,
}

/// <summary>Okumayi sifirlayan ritim bozumu (oyuncunun gozlenebilir davranisi).</summary>
public enum RhythmBreak
{
    None = 0,
    /// <summary>Saldirilar arasi bekleme (breakGapSeconds).</summary>
    Wait = 1,
    /// <summary>Kurulmus ritimden belirgin sapan aralik.</summary>
    TempoChange = 2,
    /// <summary>Agir darbe.</summary>
    Heavy = 3,
    /// <summary>Olcu vurgusu.</summary>
    Accent = 4,
    /// <summary>Dash+saldiri (hucum adimi).</summary>
    DashAttack = 5,
    /// <summary>Kurulmus yonden farkli gelis.</summary>
    DirectionChange = 6,
    /// <summary>Kurulmus hamle kalibini bozan hamle.</summary>
    PatternBroken = 7,
    /// <summary>Araya savunma (Parry, Dash, Clash, Gard...).</summary>
    PlayerDefended = 8,
    /// <summary>Dusman savundu: okuma kismen sifirlandi.</summary>
    EnemyDefended = 9,
}

/// <summary>Oyuncunun bu dusmana yonelen, taahhut edilmis bir saldirisi (gozlenebilir veri).</summary>
public struct PlayerAttackSample
{
    /// <summary>Saldirinin koku (ayni saldirinin ikinci gozlemi yok sayilir).</summary>
    public long rootId;
    /// <summary>Taahhut ani (sn).</summary>
    public float time;
    /// <summary>Hareket sekli anahtari (ayni sekil = ayni hamle).</summary>
    public int moveKey;
    /// <summary>Gelis yonu: dusmandan oyuncuya aci (derece).</summary>
    public float dirDeg;
    public bool heavy;
    public bool accent;
    public bool dashAttack;
    /// <summary>
    /// V3 P10 inceleme: dusman su an savunamiyor (kirik, sendelemede, kendi hamlesinde/toparlanmasinda, boss senaryolu
    /// arasinda). Boyle bir acikliga gelen saldiri YUK ve nefes sayacina yazmaz (acikligi cezalandirmak yuku geri
    /// doldurmaz); okuma kanali gozlemeye devam eder.
    /// </summary>
    public bool enemyOpen;
}

/// <summary>
/// Saldiri Baskisi (plan P10: iki kanal). OKUMA (Readability, eski plan karari 1): bir dusmanin oyuncuya dair okunabilirlik
/// degeri (0..1): aralik duzenliligi (metronom ya da tekrarlanan kombo periyodu), ayni hamle sekli kalibi, ayni yonden gelis
/// ve isabet serisi. Kurulmus bir ritmi bozan saldiri (bekleme, tempo degisimi, agir darbe, Vurgu, hucum adimi, yon degisimi,
/// kalibi bozan hamle) ya da araya giren savunma okumayi sifirlar; dusman savununca okuma kismen sifirlanir.
/// YUK (Load): her gozlenen saldiri arttirir (hafif/normal, agir/Vurgu, Dash+saldiri); hicbir ritim bozumu yuku sifirlamaz.
/// Yeni hamle ya da yeni aci artisi kucultur (asla sifirlamaz); dusmanin acikligina gelen saldiri yazmaz (enemyOpen).
/// Son saldiridan loadDecayDelay sn sonra soner; dusman savununca loadDefendedDrop duser; kirilma/sendeleme sifirlar; oyuncu
/// bu dusmanin saldirisini basariyla savununca yariya iner. Baski = max(okuma, yuk). Gorunur bar degildir.
/// </summary>
public sealed class AttackPressure
{
    public const int Capacity = 8;
    private const int MaxPeriod = 3;

    private readonly PlayerAttackSample[] buf = new PlayerAttackSample[Capacity];
    private int count;
    private int hitStreak;
    private long lastRoot;
    private bool lastRootHit;

    // V3 P10 yuk kanali: deger loadAt aninda gercekledi; sonme lastLoadAttack + loadDecayDelay'den baslar (tembel hesap).
    private float load;
    private float loadAt = float.NegativeInfinity;
    private float lastLoadAttack = float.NegativeInfinity;
    // Son dusman savunmasindan (ya da kirilmadan) bu yana yuke yazan saldiri sayisi (nefes kurali).
    private int sinceDefended = NeverDefended;
    private const int NeverDefended = 1 << 20;
    // V3 P10 inceleme (#4): yuke yazan son saldirilarin hamle sekilleri ve son gelis yonu (yenilik indirimi). Okuma
    // tamponundan bagimsizdir: ritim bozumu bunu sifirlamaz (yalniz Reset).
    private const int LoadMemoryCapacity = 4;
    private readonly int[] loadKeys = new int[LoadMemoryCapacity];
    private int loadKeyCount;
    private int loadKeyHead;
    private float lastLoadDir;

    public EnemyDefenseRules Rules;
    public RhythmBreak LastBreak { get; private set; }
    public int Count { get { return count; } }
    public int HitStreak { get { return hitStreak; } }
    /// <summary>Son gozlenen saldirinin zamani (yoksa negatif sonsuz).</summary>
    public float LastTime { get { return count > 0 ? buf[count - 1].time : float.NegativeInfinity; } }
    /// <summary>Yuke yazan son saldirinin zamani (okuma tamponu sifirlansa da kalir; yoksa negatif sonsuz).</summary>
    public float LastLoadTime { get { return lastLoadAttack; } }
    /// <summary>
    /// V3 P10 nefes: son gozlenen saldiri, bu dusmanin bir savunmasindan sonraki ILK saldiri mi. Durus yolu bunu kendiliginden
    /// saglar (savunma durusu kapatir, yeniden gosteren saldiri karsilanmaz); tepkisel savunma (siyrilma, zirhli karsilik) bu
    /// saldiriya baslamaz: savunduktan sonra oyuncuya en az bir vurusluk nefes kalir. V3 P10 inceleme: kirilma/sendeleme
    /// (ClearLoad) de nefes sayacini baslatir; aciklik icindeki saldirilar sayilmaz (enemyOpen).
    /// </summary>
    public bool FirstAttackAfterDefense { get { return sinceDefended == 1; } }

    public AttackPressure(EnemyDefenseRules rules = null) { Rules = rules ?? new EnemyDefenseRules(); }

    /// <summary>
    /// Yeni gozlem. Once yuk artar (ritimden bagimsiz). Kurulmus ritmi bozuyorsa okuma sifirlanir (bozum turu doner), sonra
    /// gozlem yeni dizinin basi olur. Ayni kokun ikinci gozlemi yok sayilir (ne yuk ne okuma).
    /// </summary>
    public RhythmBreak Observe(PlayerAttackSample s)
    {
        if (s.rootId != 0 && s.rootId == lastRoot) return RhythmBreak.None;
        if (lastRoot != 0 && !lastRootHit) hitStreak = 0; // onceki saldiri bu dusmana inmedi: seri koptu
        lastRoot = s.rootId;
        lastRootHit = false;
        if (!s.enemyOpen)
        {
            AddLoad(s);
            if (sinceDefended < NeverDefended) sinceDefended++;
        }

        RhythmBreak br = RhythmBreak.None;
        if (count > 0)
        {
            float gap = s.time - buf[count - 1].time;
            if (gap > Rules.breakGapSeconds) br = RhythmBreak.Wait;
            else if (s.heavy) br = RhythmBreak.Heavy;
            else if (s.accent) br = RhythmBreak.Accent;
            else if (s.dashAttack) br = RhythmBreak.DashAttack;
            else if (BreaksDirection(s.dirDeg)) br = RhythmBreak.DirectionChange;
            else if (BreaksTempo(gap)) br = RhythmBreak.TempoChange;
            else if (BreaksPattern(s.moveKey)) br = RhythmBreak.PatternBroken;
        }

        switch (br)
        {
            case RhythmBreak.TempoChange:
            case RhythmBreak.PatternBroken:
                KeepLast(1); // zaman capasi kalir, yeni aralik yeni ritmin ilki
                hitStreak = 0;
                break;
            case RhythmBreak.None:
                break;
            default:
                count = 0;
                hitStreak = 0;
                break;
        }
        if (br != RhythmBreak.None) LastBreak = br;
        Add(s);
        return br;
    }

    /// <summary>Gozlenen saldiri bu dusmana gercekten indi (isabet serisi).</summary>
    public void NoteHit(long rootId)
    {
        if (rootId == 0 || rootId != lastRoot || lastRootHit) return;
        lastRootHit = true;
        hitStreak++;
    }

    /// <summary>
    /// Oyuncu araya savunma koydu (Parry, Dash, Clash, Gard, Kanli Kabul): okuma sifirlanir. Yuk degismez (oteki
    /// dusmanlarin dovulmesi bitmedi); bu dusmanin saldirisini basariyla savunduysa NotePlayerDefense(now, true).
    /// </summary>
    public void NotePlayerDefense()
    {
        count = 0;
        hitStreak = 0;
        LastBreak = RhythmBreak.PlayerDefended;
    }

    /// <summary>
    /// V3 P10: okuma sifirlanir; relieveLoad (oyuncu BU dusmanin saldirisini basariyla savundu) ise yuk loadPlayerDefenseKeep
    /// carpaniyla kalir (yariya iner).
    /// </summary>
    public void NotePlayerDefense(float now, bool relieveLoad)
    {
        NotePlayerDefense();
        if (!relieveLoad) return;
        Materialize(now);
        load = Clamp01(load * Clamp01(Rules.loadPlayerDefenseKeep));
    }

    /// <summary>Dusman savundu: okuma kismen sifirlanir (son keepAfterDefense gozlem kalir); yuk loadDefendedDrop duser.</summary>
    public void NoteDefended()
    {
        NoteDefended(float.IsNegativeInfinity(lastLoadAttack) ? 0f : Math.Max(lastLoadAttack, loadAt));
    }

    /// <summary>Dusman savundu (an bilgisiyle): okuma kismen sifirlanir, yuk loadDefendedDrop duser (nefes payi).</summary>
    public void NoteDefended(float now)
    {
        KeepLast(Math.Max(0, Rules.keepAfterDefense));
        hitStreak = 0;
        LastBreak = RhythmBreak.EnemyDefended;
        sinceDefended = 0;
        Materialize(now);
        load = Clamp01(load - Math.Max(0f, Rules.loadDefendedDrop));
    }

    /// <summary>
    /// V3 P10: gard ya da denge kirildi, dusman sendeledi: yuk 0'a iner (aciklik gercektir). Okuma kanali degismez.
    /// V3 P10 inceleme (#1): kirilma nefes sayacini da baslatir: acikliktan sonraki ilk saldiriya tepkisel hamle baslamaz.
    /// </summary>
    public void ClearLoad()
    {
        load = 0f;
        sinceDefended = 0;
    }

    /// <summary>Karsilasma sifirlamasi, olum: okuma ve yuk sifirlanir.</summary>
    public void Reset()
    {
        count = 0;
        hitStreak = 0;
        lastRoot = 0;
        lastRootHit = false;
        LastBreak = RhythmBreak.None;
        load = 0f;
        loadAt = float.NegativeInfinity;
        lastLoadAttack = float.NegativeInfinity;
        sinceDefended = NeverDefended;
        loadKeyCount = 0;
        loadKeyHead = 0;
        lastLoadDir = 0f;
    }

    /// <summary>
    /// V3 P10 YUK (0..1): bu dusmana yonelen taahhut edilmis saldirilardan; son saldiridan loadDecayDelay sn sonra saniyede
    /// loadDecayPerSecond soner. Ritim (zamanlama) kullanilmaz; yeni hamle ve yeni aci yalniz artisi kucultur (LoadGain).
    /// </summary>
    public float Load(float now)
    {
        if (load <= 0f) return 0f;
        float from = Math.Max(loadAt, lastLoadAttack + Math.Max(0f, Rules.loadDecayDelay));
        float dt = now - from;
        if (dt <= 0f) return load;
        return Clamp01(load - Math.Max(0f, Rules.loadDecayPerSecond) * dt);
    }

    /// <summary>Baski = max(okuma, yuk): blok, siyrilma, zirhli karsilik, pasif gard ve AI puani bunu kullanir.</summary>
    public float Pressure(float now)
    {
        return Math.Max(Readability(now), Load(now));
    }

    /// <summary>Saldiri turune gore yuk artisi (agir/Vurgu, Dash+saldiri, hafif/normal: en buyugu).</summary>
    public static float LoadGain(EnemyDefenseRules r, bool heavy, bool accent, bool dashAttack)
    {
        EnemyDefenseRules x = r ?? new EnemyDefenseRules();
        float g = Math.Max(0f, x.loadPerAttack);
        if (heavy || accent) g = Math.Max(g, x.loadPerHeavy);
        if (dashAttack) g = Math.Max(g, x.loadPerDashAttack);
        return g;
    }

    /// <summary>
    /// V3 P10 inceleme (#4, tasarim 3.3 "farkli hamleler, aci ... ile baskiyi yonetir"): yenilik indirimli yuk artisi.
    /// Hamle sekli yuke yazan son loadNoveltyMemory saldirida yoksa (yeni hamle) loadNovelMoveScale, gelis yonu yuke yazan
    /// onceki saldiridan loadNovelAngleDegrees'ten fazla saptiysa (yeni aci) loadNovelAngleScale carpilir. Zamanlama
    /// (ritim) yuku HIC azaltmaz; indirimin tabani (iki carpan) sifirdan buyuk oldukca araliksiz spam her esige ulasir.
    /// </summary>
    public static float LoadGain(EnemyDefenseRules r, PlayerAttackSample s, bool novelMove, bool novelAngle)
    {
        EnemyDefenseRules x = r ?? new EnemyDefenseRules();
        float g = LoadGain(x, s.heavy, s.accent, s.dashAttack);
        if (novelMove) g *= Clamp01(x.loadNovelMoveScale);
        if (novelAngle) g *= Clamp01(x.loadNovelAngleScale);
        return g;
    }

    /// <summary>Hamle sekli yuke yazan son loadNoveltyMemory saldirida yok mu (ilk saldiri yeni sayilmaz).</summary>
    public bool IsNovelMove(int moveKey)
    {
        if (loadKeyCount == 0) return false;
        int n = Math.Min(loadKeyCount, Math.Max(1, Math.Min(LoadMemoryCapacity, Rules.loadNoveltyMemory)));
        for (int i = 0; i < n; i++)
        {
            int idx = (loadKeyHead - 1 - i + LoadMemoryCapacity * 2) % LoadMemoryCapacity;
            if (loadKeys[idx] == moveKey) return false;
        }
        return true;
    }

    /// <summary>Gelis yonu yuke yazan onceki saldiridan belirgin farkli mi (ilk saldiri yeni sayilmaz).</summary>
    public bool IsNovelAngle(float dirDeg)
    {
        if (loadKeyCount == 0) return false;
        return Math.Abs(DeltaDeg(dirDeg, lastLoadDir)) > Math.Max(0f, Rules.loadNovelAngleDegrees);
    }

    private void AddLoad(PlayerAttackSample s)
    {
        Materialize(s.time);
        load = Clamp01(load + LoadGain(Rules, s, IsNovelMove(s.moveKey), IsNovelAngle(s.dirDeg)));
        if (s.time > lastLoadAttack || float.IsNegativeInfinity(lastLoadAttack)) lastLoadAttack = s.time;
        loadAt = Math.Max(loadAt, s.time);
        loadKeys[loadKeyHead] = s.moveKey;
        loadKeyHead = (loadKeyHead + 1) % LoadMemoryCapacity;
        if (loadKeyCount < LoadMemoryCapacity) loadKeyCount++;
        lastLoadDir = s.dirDeg;
    }

    private void Materialize(float now)
    {
        load = Load(now);
        if (now > loadAt || float.IsNegativeInfinity(loadAt)) loadAt = now;
    }

    /// <summary>Okunabilirlik (0..1). Son saldiridan bu yana breakGapSeconds gectiyse 0 (bekleme ritmi bozar).</summary>
    public float Readability(float now)
    {
        if (count == 0 || now - buf[count - 1].time > Rules.breakGapSeconds) return 0f;
        float wr = Math.Max(0f, Rules.weightRegularity), wm = Math.Max(0f, Rules.weightRepetition);
        float wd = Math.Max(0f, Rules.weightDirection), wh = Math.Max(0f, Rules.weightHits);
        float sum = wr + wm + wd + wh;
        if (sum <= 0f) return 0f;
        int p;
        float raw = (wr * Regularity(out p) + wm * Repetition(out p) + wd * DirectionScore() + wh * HitScore()) / sum;
        return Clamp01(raw * Confidence());
    }

    /// <summary>Gozlem sayisina bagli guven: 2 ve alti 0, fullConfidenceSamples'ta 1.</summary>
    public float Confidence()
    {
        int full = Math.Max(3, Rules.fullConfidenceSamples);
        return Clamp01((count - 2f) / (full - 2f));
    }

    /// <summary>
    /// Aralik duzenliligi: periyot 1..3 icin araliklarin p geri ile farki (ortalamaya oranla). En az iki aralik ister;
    /// tek karsilastirma yarim agirlik. Yavas tempo puani %40'a kadar azaltir.
    /// </summary>
    public float Regularity(out int period)
    {
        period = 1;
        int k = count - 1;
        if (k < 2) return 0f;
        float mean = 0f;
        for (int i = 0; i < k; i++) mean += Interval(i);
        mean /= k;
        if (mean <= 1e-4f) return 0f;
        float tol = Math.Max(0.01f, Rules.regularityTolerance);
        float best = 0f;
        for (int p = 1; p <= MaxPeriod; p++)
        {
            int comps = k - p;
            if (comps < 1) continue;
            float dev = 0f;
            for (int i = p; i < k; i++) dev += Math.Abs(Interval(i) - Interval(i - p));
            dev /= comps * mean;
            float s = Clamp01(1f - dev / tol) * Math.Min(1f, comps / 2f);
            if (s > best + 1e-5f) { best = s; period = p; }
        }
        float span = Math.Max(0.01f, Rules.breakGapSeconds - Rules.fastIntervalSeconds);
        float pace = Clamp01((Rules.breakGapSeconds - mean) / span);
        return best * (0.6f + 0.4f * pace);
    }

    /// <summary>Hamle sekli kalibi: periyot 1..3 icin p geri ile ayni sekil orani (tek karsilastirma yarim agirlik).</summary>
    public float Repetition(out int period)
    {
        period = 1;
        float best = 0f;
        for (int p = 1; p <= MaxPeriod; p++)
        {
            int comps = count - p;
            if (comps < 1) continue;
            int match = 0;
            for (int i = p; i < count; i++) if (buf[i].moveKey == buf[i - p].moveKey) match++;
            float s = (float)match / comps * Math.Min(1f, comps / 2f);
            if (s > best + 1e-5f) { best = s; period = p; }
        }
        return best;
    }

    /// <summary>Ayni yonden gelis: yon vektorlerinin bileske uzunlugu (0.6 alti 0, 1 tam).</summary>
    public float DirectionScore()
    {
        if (count < 2) return 0f;
        float r = Resultant(out float meanDeg);
        return Clamp01((r - 0.6f) / 0.4f);
    }

    public float HitScore()
    {
        return Clamp01((float)hitStreak / Math.Max(1, Rules.hitStreakFull));
    }

    private float Interval(int i) { return buf[i + 1].time - buf[i].time; }

    private bool BreaksTempo(float gap)
    {
        int k = count - 1;
        if (k < 1) return false;
        int p;
        float reg = Regularity(out p);
        if (reg < Rules.establishedScore || k - p < 0) return false;
        float mean = 0f;
        for (int i = 0; i < k; i++) mean += Interval(i);
        mean /= k;
        float expected = Interval(k - p);
        return mean > 1e-4f && Math.Abs(gap - expected) / mean > Rules.tempoBreakRatio;
    }

    private bool BreaksPattern(int key)
    {
        int p;
        float rep = Repetition(out p);
        if (rep < Rules.establishedScore || count - p < 0) return false;
        return buf[count - p].moveKey != key;
    }

    private bool BreaksDirection(float dirDeg)
    {
        if (count < 2) return false;
        float r = Resultant(out float meanDeg);
        if (r < Rules.directionEstablishedR) return false;
        return Math.Abs(DeltaDeg(dirDeg, meanDeg)) > Rules.directionBreakDegrees;
    }

    private float Resultant(out float meanDeg)
    {
        double x = 0, y = 0;
        for (int i = 0; i < count; i++)
        {
            double a = buf[i].dirDeg * Math.PI / 180.0;
            x += Math.Cos(a);
            y += Math.Sin(a);
        }
        meanDeg = (float)(Math.Atan2(y, x) * 180.0 / Math.PI);
        return count > 0 ? (float)(Math.Sqrt(x * x + y * y) / count) : 0f;
    }

    private void KeepLast(int n)
    {
        if (n >= count) return;
        if (n <= 0) { count = 0; return; }
        Array.Copy(buf, count - n, buf, 0, n);
        count = n;
    }

    private void Add(PlayerAttackSample s)
    {
        if (count == Capacity) { Array.Copy(buf, 1, buf, 0, Capacity - 1); count--; }
        buf[count++] = s;
    }

    public static float DeltaDeg(float a, float b)
    {
        float d = (a - b) % 360f;
        if (d > 180f) d -= 360f;
        if (d < -180f) d += 360f;
        return d;
    }

    private static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
}

/// <summary>Oyuncu savunmasinin hangi dusmanlarin ritim okumasini sifirladigi.</summary>
public enum PlayerDefenseReach
{
    None = 0,
    /// <summary>Yalniz tehdidin sahibi (karsilanan saldirinin dusmani).</summary>
    Owner = 1,
    /// <summary>Butun dusmanlar.</summary>
    All = 2,
}

/// <summary>
/// Plan karari 1 "araya savunma okumayi sifirlar": basarili savunma (Parry, Perfect, Dash, Clash, Kanli Kabul) oyuncunun
/// ritmini butun dusmanlar icin bozar. Gard (Guarded) dusuk odullu guvenliktir (tasarim 5): yalniz gardlanan saldirinin
/// sahibinin okumasi sifirlanir; bir zayif darbeyi gardlamak oteki okuyuculari (Duelist) kor etmez (inceleme P7-9 #6).
/// Oteki dusmanlar gard tutulurken gecen sureyi kendi bekleme kuraliyla zaten gorur (RhythmBreak.Wait).
/// </summary>
public static class PlayerDefenseReading
{
    public static PlayerDefenseReach Reach(CombatFactKind kind, bool primary)
    {
        if (!primary) return PlayerDefenseReach.None;
        if (kind == CombatFactKind.Guarded) return PlayerDefenseReach.Owner;
        return CombatFact.IsDefenseSuccess(kind) ? PlayerDefenseReach.All : PlayerDefenseReach.None;
    }

    /// <summary>
    /// V3 P10: oyuncunun BU dusmanin (olgunun sahibi) saldirisini basariyla savunmasi o dusmanin yukunu yariya indirir
    /// (Parry, Perfect, Dash, Clash, Kanli Kabul). Gard dusuk odullu guvenliktir: yuku dusurmez (gard farmi yok; asistan
    /// varsayimi). Oteki dusmanlarin yuku degismez.
    /// </summary>
    public static bool RelievesOwnerLoad(CombatFactKind kind, bool primary)
    {
        return primary && CombatFact.IsDefenseSuccess(kind);
    }
}

/// <summary>Arketip -> savunma profili (CombatCoreRules.enemy verisi).</summary>
public static class EnemyDefenseProfiles
{
    public static EnemyDefenseProfile For(EnemyDefenseRules r, EnemyArchetype a, bool elite)
    {
        EnemyDefenseRules x = r ?? new EnemyDefenseRules();
        switch (a)
        {
            case EnemyArchetype.Melee: return elite ? x.meleeElite : x.melee;
            case EnemyArchetype.Duelist: return elite ? x.duelistElite : x.duelist;
            case EnemyArchetype.Warden: return elite ? x.wardenElite : x.warden;
            case EnemyArchetype.Assassin: return elite ? x.assassinElite : x.assassin;
            case EnemyArchetype.Berserker: return elite ? x.berserkerElite : x.berserker;
            default: return x.fallback;
        }
    }

    /// <summary>Profil hangi savunmalari tasiyor (esik 1 ve alti).</summary>
    public static bool Allows(EnemyDefenseProfile p, EnemyDefenseKind k)
    {
        switch (k)
        {
            case EnemyDefenseKind.Block: return p.blockThreshold <= 1f;
            case EnemyDefenseKind.Parry: return p.parryThreshold <= 1f || p.HasLoadParry;
            case EnemyDefenseKind.PerfectParry: return p.parryThreshold <= 1f && p.perfectThreshold <= 1f;
            case EnemyDefenseKind.Slip: return p.slipThreshold <= 1f;
            case EnemyDefenseKind.ArmoredCounter: return p.armoredThreshold <= 1f;
            default: return false;
        }
    }
}

/// <summary>Okuma ve yukten savunma secimi (zar yok; ayni girdi ayni karar).</summary>
public static class EnemyDefenseChoice
{
    /// <summary>
    /// Yalniz okumayla secim (eski P4 imzasi; yuk 0). Oyun kodu iki kanalli asiriyuklemeyi kullanir.
    /// </summary>
    public static EnemyDefenseKind Choose(EnemyDefenseProfile p, float readability, bool canAct, bool canBlock, bool canParry,
        bool canReact)
    {
        return Choose(p, readability, 0f, canAct, canBlock, canParry, canReact);
    }

    /// <summary>
    /// V3 P10 iki kanalli secim: baski = max(okuma, yuk). Perfect Parry yalniz okumayla (okuma &gt;= perfectThreshold):
    /// tahmin edilemeyen oyuncu en agir cezayi yemez. Parry okuma &gt;= parryThreshold YA DA yuk &gt;= parryLoadThreshold.
    /// Blok, siyrilma ve zirhli karsilik baski &gt;= esik. canAct false (dusman kendi saldirisinda, sendelemede) ise hic.
    /// Blok gard ister, Parry kirik olmayan gard (gard kirilmasi aktif savunmayi acar) ister.
    /// </summary>
    public static EnemyDefenseKind Choose(EnemyDefenseProfile p, float read, float load, bool canAct, bool canBlock, bool canParry,
        bool canReact)
    {
        if (!canAct) return EnemyDefenseKind.None;
        float pressure = Math.Max(read, load);
        float perfect = Math.Max(p.perfectThreshold, p.parryThreshold);
        if (canParry && EnemyDefenseProfiles.Allows(p, EnemyDefenseKind.PerfectParry) && read >= perfect) return EnemyDefenseKind.PerfectParry;
        if (canParry && ParryOpens(p, read, load)) return EnemyDefenseKind.Parry;
        if (canBlock && EnemyDefenseProfiles.Allows(p, EnemyDefenseKind.Block) && pressure >= p.blockThreshold) return EnemyDefenseKind.Block;
        if (canReact && EnemyDefenseProfiles.Allows(p, EnemyDefenseKind.Slip) && pressure >= p.slipThreshold) return EnemyDefenseKind.Slip;
        if (canReact && EnemyDefenseProfiles.Allows(p, EnemyDefenseKind.ArmoredCounter) && pressure >= p.armoredThreshold) return EnemyDefenseKind.ArmoredCounter;
        return EnemyDefenseKind.None;
    }

    /// <summary>Parry acik mi: okuma parryThreshold'u ya da yuk parryLoadThreshold'u gecti (profil izin veriyorsa).</summary>
    public static bool ParryOpens(EnemyDefenseProfile p, float read, float load)
    {
        if (p.parryThreshold <= 1f && read >= p.parryThreshold) return true;
        return p.HasLoadParry && load >= p.parryLoadThreshold;
    }

    /// <summary>Hazir savunmanin gucu (blok &lt; Parry &lt; Perfect Parry); hazir savunma olmayan tur 0.</summary>
    public static int Strength(EnemyDefenseKind k)
    {
        switch (k)
        {
            case EnemyDefenseKind.Block: return 1;
            case EnemyDefenseKind.Parry: return 2;
            case EnemyDefenseKind.PerfectParry: return 3;
            default: return 0;
        }
    }

    /// <summary>
    /// Plan karari 1 "savunma gorunur durusla onceden belli olur": vurus anindaki secim GOSTERILEN durustan guclu olamaz.
    /// Okuma durus suresinde yukseldiyse (Parry gosterildi, okuma Perfect'e cikti) savunma gosterilen tura iner; daha zayif
    /// secim oldugu gibi kalir. Hazir savunma olmayan turler (siyrilma, zirhli karsilik) dokunulmaz.
    /// </summary>
    public static EnemyDefenseKind CapToShown(EnemyDefenseKind choice, EnemyDefenseKind shown)
    {
        int c = Strength(choice);
        if (c == 0 || c <= Strength(shown)) return choice;
        return Strength(shown) > 0 ? shown : EnemyDefenseKind.None;
    }

    /// <summary>
    /// Vurus aninda gecerli gosterilmis durus: guclenen durus yeniden gosterildiyse ancak tepki payindan (minReaction) sonra
    /// gecerli olur; o zamana dek onceki gosterilen tur sinirdir.
    /// </summary>
    public static EnemyDefenseKind EffectiveShown(EnemyDefenseKind shown, float shownAt, EnemyDefenseKind priorShown, float now,
        float minReactionSeconds)
    {
        return now - shownAt + 1e-4f >= Math.Max(0f, minReactionSeconds) ? shown : priorShown;
    }

    /// <summary>
    /// Pasif gard kalkik mi (fiziksel kalkan: esik 0 ve alti her zaman; 1 ustu hic). V3 P10: oyun kodu baskiyi
    /// (max(okuma, yuk)) verir: duzensiz spam da Duelist'in gardini kaldirir.
    /// </summary>
    public static bool GuardUp(EnemyDefenseProfile p, float pressure)
    {
        if (p.guardUpThreshold <= 0f) return true;
        if (p.guardUpThreshold > 1f) return false;
        return pressure >= p.guardUpThreshold;
    }

    /// <summary>
    /// V3 P10 inceleme (#7) iki kanalli pasif gard: okuma guardUpThreshold'u ya da yuk guardUpLoadThreshold'u (0 ve alti =
    /// guardUpThreshold) gecince. Yukun kendi esigi daha yuksektir: iki siradan vurus Duelist'i kapatmaz.
    /// </summary>
    public static bool GuardUp(EnemyDefenseProfile p, float read, float load)
    {
        if (p.guardUpThreshold <= 0f) return true;
        if (p.guardUpThreshold > 1f) return false;
        if (read >= p.guardUpThreshold) return true;
        float lt = p.guardUpLoadThreshold > 0f ? p.guardUpLoadThreshold : p.guardUpThreshold;
        return lt <= 1f && load >= lt;
    }

    /// <summary>Pasif gard baskiyla kalkan turden mi (fiziksel kalkan degil): kalkisi gorunur olmali (EnemyPassiveGuardTell).</summary>
    public static bool GuardNeedsTell(EnemyDefenseProfile p)
    {
        return p.guardUpThreshold > 0f && p.guardUpThreshold <= 1f;
    }

    /// <summary>
    /// Savunma ancak dusman serbest durumdayken (Gozlem/Konumlanma) ya da acikca isaretli gard hamlesindeyken (gard durusu
    /// ya da gardli hazirlik, taahhutten once). Saldiri sirasinda sebepsiz savunma yok (tasarim 3.3).
    /// </summary>
    public static bool CanAct(EnemyBrainState s, bool moveGuardsWindup, bool moveIsAttack, bool committed)
    {
        if (s == EnemyBrainState.Observe || s == EnemyBrainState.Position) return true;
        if (!moveGuardsWindup) return false;
        if (s == EnemyBrainState.Prepare) return !moveIsAttack || !committed;
        return s == EnemyBrainState.Commit && !moveIsAttack;
    }

    /// <summary>
    /// V3 P10: gozlenen saldiri baskiya (yuk ve okuma) yazar mi: oyuncu (origin) dusmanin (enemy) on yayinda mi. Yan/arka
    /// konumdan gelen saldiri hic yazmaz (arkadan vurmak hala cevaptir); cakisik konum on sayilir.
    /// </summary>
    public static bool ObservedFromFront(float forwardX, float forwardY, float enemyX, float enemyY, float originX, float originY,
        float arcHalfDegrees)
    {
        return FromFront(forwardX, forwardY, enemyX - originX, enemyY - originY, arcHalfDegrees);
    }

    /// <summary>Temas on yaydan mi (toDefenderFromAttacker: saldirgandan savunana yon; forward: savunanin bakisi).</summary>
    public static bool FromFront(float forwardX, float forwardY, float attackDirX, float attackDirY, float arcHalfDegrees)
    {
        // Saldirganin oldugu yon = -attackDir; on yay forward etrafinda.
        float ax = -attackDirX, ay = -attackDirY;
        float fl = (float)Math.Sqrt(forwardX * forwardX + forwardY * forwardY);
        float al = (float)Math.Sqrt(ax * ax + ay * ay);
        if (fl < 1e-4f || al < 1e-4f) return true;
        float dot = (forwardX * ax + forwardY * ay) / (fl * al);
        dot = dot < -1f ? -1f : (dot > 1f ? 1f : dot);
        return Math.Acos(dot) * 180.0 / Math.PI <= arcHalfDegrees;
    }
}

/// <summary>
/// Gorunur savunma durusu (EnemyBrain'in hazir durusu; saf, harness ayni kodu kosar). Kurallar: durusu ILK gosteren saldiri
/// karsilanmaz (savunma onceden belli olur); durus gorunurken gelen sonraki saldiri tepki payindan sonra karsilanir; vurustaki
/// secim gosterilen durustan guclu olamaz. V3 P10: ritim bozumu durusu ancak yeni secim savunma VERMIYORSA kapatir (yuk
/// suruyorsa durus ve onun koku korunur; duzensiz spam durusu her saldirida "taze" yapip savunmayi kapatamaz).
/// </summary>
public sealed class EnemyReadyStance
{
    public EnemyDefenseKind Kind { get; private set; }
    public float Since { get; private set; }
    public float Until { get; private set; } = -1f;
    /// <summary>Durusu ilk gosteren saldirinin koku (bu saldiri karsilanmaz).</summary>
    public long Root { get; private set; }
    public EnemyDefenseKind Shown { get; private set; }
    public float ShownAt { get; private set; } = float.NegativeInfinity;
    public EnemyDefenseKind PriorShown { get; private set; }

    public void Clear()
    {
        Kind = EnemyDefenseKind.None;
        Until = -1f;
        Root = 0;
        Shown = EnemyDefenseKind.None;
        PriorShown = EnemyDefenseKind.None;
        ShownAt = float.NegativeInfinity;
    }

    /// <summary>
    /// Gozlemden sonraki secim (k; siyrilma / zirhli karsilik burada degil). Donus: simdi gosterilecek durus (taze ya da
    /// guclenen secim), yoksa None. k None ise: ritim bozulduysa durus kapanir, yoksa suresi dolunca.
    /// </summary>
    public EnemyDefenseKind Observe(EnemyDefenseKind k, bool rhythmBroke, long root, float now, float holdSeconds)
    {
        if (EnemyDefenseChoice.Strength(k) == 0)
        {
            if (rhythmBroke) Clear();
            else if (now > Until) Kind = EnemyDefenseKind.None;
            return EnemyDefenseKind.None;
        }
        bool fresh = Kind == EnemyDefenseKind.None || now > Until;
        Kind = k;
        if (fresh) { Since = now; Root = root; }
        Until = now + Math.Max(0.05f, holdSeconds);
        if (fresh)
        {
            PriorShown = EnemyDefenseKind.None;
            Shown = k;
            ShownAt = now;
            return k;
        }
        if (EnemyDefenseChoice.Strength(k) > EnemyDefenseChoice.Strength(Shown))
        {
            PriorShown = Shown;
            Shown = k;
            ShownAt = now;
            return k;
        }
        return EnemyDefenseKind.None;
    }

    /// <summary>Bu saldiri (kok) durusla karsilanabilir mi: durusu gosteren saldiri degil, sure icinde, tepki payindan sonra.</summary>
    public bool CanMeet(long root, float now, float minReactionSeconds)
    {
        if (root != 0 && root == Root) return false;
        if (EnemyDefenseChoice.Strength(Kind) == 0) return false;
        return now <= Until && now - Since >= minReactionSeconds;
    }

    /// <summary>Vurustaki secim gosterilen (tepki payindan sonra gecerli) durustan guclu olamaz.</summary>
    public EnemyDefenseKind Cap(EnemyDefenseKind choice, float now, float minReactionSeconds)
    {
        return EnemyDefenseChoice.CapToShown(choice, EnemyDefenseChoice.EffectiveShown(Shown, ShownAt, PriorShown, now, minReactionSeconds));
    }
}

/// <summary>
/// V3 P10 inceleme (#2/#7): baskiyla kalkan pasif gard (Duelist) da "gosterilmeden kullanilmaz" kuralina uyar. Gard ancak bir
/// gozlemde (dusman serbestken) gorunur bicimde kalkar; kaldiran saldiri gardla karsilanmaz, sonraki saldiri tepki payindan
/// sonra karsilanir. Dusman savununca, kirilinca ya da kendi saldirisina gecince gard iner (Clear): savunmadan sonraki ilk
/// saldiri gardi yeniden kaldirir ama kendisi gardlanmaz (nefes). Fiziksel kalkan (esik 0) bu kurala girmez.
/// </summary>
public sealed class EnemyPassiveGuardTell
{
    public bool Raised { get; private set; }
    public float RaisedAt { get; private set; } = float.NegativeInfinity;
    /// <summary>Gardi kaldiran saldirinin koku (bu saldiri gardlanmaz).</summary>
    public long Root { get; private set; }

    public void Clear()
    {
        Raised = false;
        RaisedAt = float.NegativeInfinity;
        Root = 0;
    }

    /// <summary>
    /// Gozlem: upBefore gozlemden onceki, upAfter sonraki gard kosulu. Donus true: gard simdi kalkti (gorunur uyari ver).
    /// </summary>
    public bool Observe(bool upBefore, bool upAfter, long root, float now)
    {
        if (!upAfter) { Clear(); return false; }
        if (Raised && upBefore) return false;
        Raised = true;
        RaisedAt = now;
        Root = root;
        return true;
    }

    /// <summary>Bu vurus (kok) gardla karsilanir mi: kosul suruyor, gard gorunur kalkmis, kaldiran saldiri degil, tepki payi gecti.</summary>
    public bool Active(bool upNow, long strikeRoot, float now, float minReactionSeconds)
    {
        if (!upNow || !Raised) return false;
        if (strikeRoot != 0 && strikeRoot == Root) return false;
        return now - RaisedAt + 1e-4f >= Math.Max(0f, minReactionSeconds);
    }
}

/// <summary>Oyuncu saldirisi bu dusmana mi yonelik (gozlem konisi): erisim + pay icinde ve nisan yayinin yarisi + pay acisinda.</summary>
public static class StrikeObservation
{
    public static bool Aimed(float px, float py, float aimX, float aimY, float reach, float arcDegrees,
        float ex, float ey, float slackDegrees, float slackReach)
    {
        float dx = ex - px, dy = ey - py;
        float d = (float)Math.Sqrt(dx * dx + dy * dy);
        if (d > Math.Max(0f, reach) + Math.Max(0f, slackReach)) return false;
        if (d < 1e-3f) return true;
        float al = (float)Math.Sqrt(aimX * aimX + aimY * aimY);
        if (al < 1e-4f) return true;
        float dot = (aimX * dx + aimY * dy) / (al * d);
        dot = dot < -1f ? -1f : (dot > 1f ? 1f : dot);
        float angle = (float)(Math.Acos(dot) * 180.0 / Math.PI);
        return angle <= Math.Max(0f, arcDegrees) * 0.5f + Math.Max(0f, slackDegrees);
    }
}

/// <summary>Dusmana Parry tepkisinin hamleye ozgu plani (tasarim 4.1).</summary>
public struct EnemyParryReactionPlan
{
    public ParryReactionClass reaction;
    /// <summary>Hamle ve zincir kesilir (sersemleme stunSeconds); false: yalniz bu darbe engellendi, zincir surer.</summary>
    public bool interrupt;
    public float stunSeconds;
    /// <summary>Gardina uygulanacak baski (gardsizda dengeye doner).</summary>
    public float guardDamage;
    /// <summary>Tepkiden sonra karar gecikmesi (sn; anlik yeniden saldiri yok).</summary>
    public float decisionDelay;
    /// <summary>Zincir surdu ama gucu azaldi (sonraki adimlar zayif).</summary>
    public bool weakenChain;
}

public static class EnemyParryReactionRules
{
    /// <summary>
    /// Hamleye ozgu tepki. move null ise kural varsayilani. baseStun: CombatRules.ParriedStun (normal Parry tabani).
    /// Kurallar: Perfect hicbir zaman normalden zayif degildir (sure, gard hasari, karar gecikmesi ve kesme); Perfect'e
    /// dayanan zincir normal Parry'ye de dayanir. Bosa/yanlis yon tepki uretmez.
    /// </summary>
    public static EnemyParryReactionPlan Plan(AttackDefinition move, DefenseOutcomeClass outcome, ActionRules rules, float baseStun,
        EnemyDefenseProfile profile)
    {
        ActionRules r = rules ?? new ActionRules();
        EnemyParryReactionPlan plan = new EnemyParryReactionPlan();
        if (outcome != DefenseOutcomeClass.Normal && outcome != DefenseOutcomeClass.Perfect) return plan;
        bool perfect = outcome == DefenseOutcomeClass.Perfect;

        float gdN = move != null && move.parryGuardDamage > 0f ? move.parryGuardDamage : ParryReactionMath.GuardDamage(r, DefenseOutcomeClass.Normal);
        float gdP = move != null && move.perfectParryGuardDamage > 0f ? move.perfectParryGuardDamage : ParryReactionMath.GuardDamage(r, DefenseOutcomeClass.Perfect);
        gdP = Math.Max(gdP, gdN);

        float stunN = move != null && move.parriedRecovery > 0f ? move.parriedRecovery : Math.Max(0f, baseStun);
        float stunP = move != null && move.perfectParriedRecovery > 0f
            ? move.perfectParriedRecovery
            : ParryReactionMath.StunSeconds(r, Math.Max(0f, baseStun), DefenseOutcomeClass.Perfect);
        stunP = Math.Max(stunP, stunN);

        float delayN = Math.Max(0f, profile.parryDecisionDelay);
        float delayP = Math.Max(delayN, profile.perfectParryDecisionDelay);

        bool survivesPerfect = move != null && move.chainSurvivesPerfect;
        bool survivesNormal = move != null && (move.chainSurvivesParry || move.chainSurvivesPerfect);
        bool survives = perfect ? survivesPerfect : survivesNormal;

        plan.guardDamage = perfect ? gdP : gdN;
        if (survives)
        {
            plan.reaction = ParryReactionClass.ContinueWithGuardDamage;
            plan.interrupt = false;
            plan.stunSeconds = 0f;
            plan.decisionDelay = 0f;
            plan.weakenChain = true;
            return plan;
        }
        plan.reaction = perfect ? ParryReactionClass.Interrupt : ParryReactionClass.Recoil;
        plan.interrupt = true;
        plan.stunSeconds = perfect ? stunP : stunN;
        plan.decisionDelay = perfect ? delayP : delayN;
        return plan;
    }

    /// <summary>
    /// V3 P10 inceleme (#5): Parry tepkisi yuku sifirlar mi. Yalniz gercek sendeleme: gard ya da denge kirildi, ya da Perfect
    /// zinciri kesti. Normal Parry geri tepmesi oyuncunun bu dusmana basarili savunmasidir: yuk olgu yoluyla yariya iner
    /// (PlayerDefenseReading.RelievesOwnerLoad), sifirlanmaz.
    /// </summary>
    public static bool ClearsLoad(EnemyParryReactionPlan plan, bool perfect, bool broke)
    {
        return broke || (perfect && plan.interrupt);
    }

    /// <summary>Gard ya da denge kirildi: zincir her zaman kesilir (kirilma anlamli sonuc verir).</summary>
    public static EnemyParryReactionPlan OnBreak(EnemyParryReactionPlan plan, float minStun, float decisionDelay)
    {
        if (plan.interrupt) return plan;
        plan.interrupt = true;
        plan.weakenChain = false;
        plan.reaction = ParryReactionClass.Interrupt;
        plan.stunSeconds = Math.Max(plan.stunSeconds, Math.Max(0f, minStun));
        plan.decisionDelay = Math.Max(plan.decisionDelay, Math.Max(0f, decisionDelay));
        return plan;
    }
}

/// <summary>
/// Vurusla kesilme (tasarim 1.2 "sol tik spami", plan P4): hamle ve evreye bagli. Taahhutten sonra hafif vurus irkiltmez;
/// hafif irkilmeden sonra kisa bagisiklik (surekli sersemletme yok); zirhli hazirlik kisa sendelemeye dayanir. Bagisiklik
/// sendelemede de gecerlidir: suren sendelemeyi hafif vurus yalniz bagisiklik dolunca uzatir (hizli hafif seri dusmani
/// sonsuza dek sersem tutamaz); agir vurus her zaman, ayni isabetin ikinci sersemletmesi (varsayilan sersemleme + silahin
/// isabet sendelemesi, ayni an) de gecer. Kirilma (Broken) kendi suresindedir; kisa sendeleme onu uzatmaz (durum makinesi).
/// </summary>
public static class EnemyFlinchRules
{
    public static bool Allows(EnemyBrainState state, bool committed, bool superArmor, bool armoredWindup, bool heavyHit,
        float now, float lastFlinchAt, float immunitySeconds)
    {
        switch (state)
        {
            case EnemyBrainState.Dead: return false;
            case EnemyBrainState.Broken: return true;
            case EnemyBrainState.Staggered:
                if (heavyHit || now <= lastFlinchAt) return true; // agir vurus ya da ayni isabetin ikinci sersemletmesi
                return now - lastFlinchAt >= Math.Max(0f, immunitySeconds);
        }
        bool acting = state == EnemyBrainState.Prepare || state == EnemyBrainState.Commit || state == EnemyBrainState.Recover;
        if (acting && armoredWindup && state != EnemyBrainState.Recover) return false;
        bool committedNow = state == EnemyBrainState.Commit || (state == EnemyBrainState.Prepare && committed);
        if (committedNow) return heavyHit && !superArmor;
        if (heavyHit) return true;
        return now - lastFlinchAt >= Math.Max(0f, immunitySeconds);
    }
}

/// <summary>Arkaya donme gecikmesi (Warden kalkani 180 derece aninda donmez).</summary>
public static class EnemyTurnRules
{
    /// <summary>
    /// Hedef backAngle'dan daha arkadaysa delay sn sonra donmeye izin verir. behindSince disaridan tutulur (negatif = yok).
    /// </summary>
    public static bool CanTurn(float angleToTarget, float backAngle, float delay, float now, ref float behindSince)
    {
        if (delay <= 0f || Math.Abs(angleToTarget) < backAngle) { behindSince = -1f; return true; }
        if (behindSince < 0f) behindSince = now;
        return now - behindSince >= delay;
    }
}

/// <summary>Yaklasma ile darbe ayri (tasarim 5): yakin dovus hamlesi gercek erisiminde baslar, uzun erisim yalniz atilmada.</summary>
public static class EnemyReachRules
{
    /// <summary>Hamlenin baslayabilecegi en uzak mesafe: erisim x strikeRangeOfReach + atilma mesafesi.</summary>
    public static float StrikeRange(AttackDefinition m, EnemyDefenseRules r)
    {
        EnemyDefenseRules x = r ?? new EnemyDefenseRules();
        return Math.Max(0f, m.reach) * Math.Max(0.1f, x.strikeRangeOfReach) + Math.Max(0f, m.lungeDistance);
    }

    /// <summary>
    /// Yakin dovus saldirisinin maxRange'ini gercek erisime ceker (kopya hamle uzerinde). Mermi, alan, zincir devami
    /// (zincir adimi onceki hamlenin yerinden devam eder) ve saldiri olmayan hamleler degismez. Degistiyse true.
    /// </summary>
    public static bool ClampToReach(AttackDefinition m, EnemyDefenseRules r)
    {
        if (m == null || !m.IsAttack || m.Has(AttackTag.FollowUp) || m.weight == ThreatWeight.Area) return false;
        if (EnemyMoveLibrary.IsRangedMotion(m.motionIndex) || m.reach <= 0f) return false;
        float strike = StrikeRange(m, r);
        if (m.maxRange <= strike) return false;
        m.maxRange = Math.Max(m.minRange, strike);
        return true;
    }
}
