using System;

// Combat V3 P4 — dusman aktif savunmasinin saf kurallari (tasarim 3.3, 3.4, 4.1, 4.2, 6.1; plan karari 1 "Ritim okuma").
// UnityEngine'siz: EnemyBrain, EnemyDefenseController ve PlayerCombat bunlari cagirir; konsol denemesi ayni kodu derler.
// Ilke: savunma zar degildir ve oyuncunun girdisini, tamponunu ya da gizli beklemesini OKUMAZ. Her dusman yalniz kendisine
// yonelen, taahhut edilmis (gorunur) oyuncu saldirilarini gozler; tekduze tempo okunur, ritmi bozan oyuncu okunmaz.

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
}

/// <summary>
/// Saldiri Baskisi / ritim okuma (plan karari 1). Bir dusmanin oyuncuya dair okunabilirlik degeri (0..1): aralik
/// duzenliligi (metronom ya da tekrarlanan kombo periyodu), ayni hamle sekli kalibi, ayni yonden gelis ve isabet serisi.
/// Kurulmus bir ritmi bozan saldiri (bekleme, tempo degisimi, agir darbe, Vurgu, hucum adimi, yon degisimi, kalibi bozan
/// hamle) ya da araya giren savunma okumayi sifirlar; dusman savununca okuma kismen sifirlanir. Gorunur bar degildir.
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

    public EnemyDefenseRules Rules;
    public RhythmBreak LastBreak { get; private set; }
    public int Count { get { return count; } }
    public int HitStreak { get { return hitStreak; } }
    /// <summary>Son gozlenen saldirinin zamani (yoksa negatif sonsuz).</summary>
    public float LastTime { get { return count > 0 ? buf[count - 1].time : float.NegativeInfinity; } }

    public AttackPressure(EnemyDefenseRules rules = null) { Rules = rules ?? new EnemyDefenseRules(); }

    /// <summary>
    /// Yeni gozlem. Kurulmus ritmi bozuyorsa once okuma sifirlanir (bozum turu doner), sonra gozlem yeni dizinin
    /// basi olur. Ayni kokun ikinci gozlemi yok sayilir.
    /// </summary>
    public RhythmBreak Observe(PlayerAttackSample s)
    {
        if (s.rootId != 0 && s.rootId == lastRoot) return RhythmBreak.None;
        if (lastRoot != 0 && !lastRootHit) hitStreak = 0; // onceki saldiri bu dusmana inmedi: seri koptu
        lastRoot = s.rootId;
        lastRootHit = false;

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

    /// <summary>Oyuncu araya savunma koydu (Parry, Dash, Clash, Gard, Kanli Kabul): okuma sifirlanir.</summary>
    public void NotePlayerDefense()
    {
        count = 0;
        hitStreak = 0;
        LastBreak = RhythmBreak.PlayerDefended;
    }

    /// <summary>Dusman savundu: okuma kismen sifirlanir (son keepAfterDefense gozlem kalir).</summary>
    public void NoteDefended()
    {
        KeepLast(Math.Max(0, Rules.keepAfterDefense));
        hitStreak = 0;
        LastBreak = RhythmBreak.EnemyDefended;
    }

    public void Reset()
    {
        count = 0;
        hitStreak = 0;
        lastRoot = 0;
        lastRootHit = false;
        LastBreak = RhythmBreak.None;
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
            case EnemyDefenseKind.Parry: return p.parryThreshold <= 1f;
            case EnemyDefenseKind.PerfectParry: return p.parryThreshold <= 1f && p.perfectThreshold <= 1f;
            case EnemyDefenseKind.Slip: return p.slipThreshold <= 1f;
            case EnemyDefenseKind.ArmoredCounter: return p.armoredThreshold <= 1f;
            default: return false;
        }
    }
}

/// <summary>Okunabilirlikten savunma secimi (zar yok; ayni girdi ayni karar).</summary>
public static class EnemyDefenseChoice
{
    /// <summary>
    /// Bu okunabilirlikte en guclu yasal savunma. canAct false (dusman kendi saldirisinda, sendelemede) ise hic.
    /// Blok gard ister, Parry kirik olmayan gard (gard kirilmasi aktif savunmayi acar) ister.
    /// </summary>
    public static EnemyDefenseKind Choose(EnemyDefenseProfile p, float readability, bool canAct, bool canBlock, bool canParry,
        bool canReact)
    {
        if (!canAct) return EnemyDefenseKind.None;
        float r = readability;
        float perfect = Math.Max(p.perfectThreshold, p.parryThreshold);
        if (canParry && EnemyDefenseProfiles.Allows(p, EnemyDefenseKind.PerfectParry) && r >= perfect) return EnemyDefenseKind.PerfectParry;
        if (canParry && EnemyDefenseProfiles.Allows(p, EnemyDefenseKind.Parry) && r >= p.parryThreshold) return EnemyDefenseKind.Parry;
        if (canBlock && EnemyDefenseProfiles.Allows(p, EnemyDefenseKind.Block) && r >= p.blockThreshold) return EnemyDefenseKind.Block;
        if (canReact && EnemyDefenseProfiles.Allows(p, EnemyDefenseKind.Slip) && r >= p.slipThreshold) return EnemyDefenseKind.Slip;
        if (canReact && EnemyDefenseProfiles.Allows(p, EnemyDefenseKind.ArmoredCounter) && r >= p.armoredThreshold) return EnemyDefenseKind.ArmoredCounter;
        return EnemyDefenseKind.None;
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

    /// <summary>Pasif gard kalkik mi (fiziksel kalkan: esik 0 ve alti her zaman; 1 ustu hic).</summary>
    public static bool GuardUp(EnemyDefenseProfile p, float readability)
    {
        if (p.guardUpThreshold <= 0f) return true;
        if (p.guardUpThreshold > 1f) return false;
        return readability >= p.guardUpThreshold;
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
