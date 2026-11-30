using System;
using System.Collections.Generic;

/// <summary>Tempo'nun dogal dususunu belirleyen savas durumu (belge 8.3).</summary>
public enum CombatActivity
{
    /// <summary>Yakin zamanda basarili, anlamli eylem: Tempo korunur.</summary>
    ActiveSuccess = 0,
    /// <summary>Gercek bir tehdit hazirlaniyor, oyuncu okuyor: yavas dusus.</summary>
    ReadingThreat = 1,
    /// <summary>Dogal toparlanma ya da gecerli Es: neredeyse durur.</summary>
    RecoveryOrRest = 2,
    /// <summary>Etkisiz bekleme.</summary>
    Passive = 3,
    /// <summary>Tehdit yokken ya da tehditten uzaklasarak kacis.</summary>
    Fleeing = 4,
}

public struct DefenseGrant
{
    /// <summary>Hemen verilecek Tempo.</summary>
    public float tempo;
    /// <summary>Butce yuzunden verilemeyip alacaga yazilan miktar.</summary>
    public float toAlacak;
    /// <summary>Bu odulde kullanilan tekrar basamagi (0 = ilk; V3 rakip/hamle/aile anahtari basina).</summary>
    public int step;
    /// <summary>V3 katman 2 tekrar carpani (1 / 0.6 / 0.3 / 0.1).</summary>
    public float repeatFactor;
    /// <summary>V3 katman 1: bu tehdit zaten odul aldi (odul 0, alacak yok).</summary>
    public bool duplicate;
}

public struct ProgressGrant
{
    /// <summary>Yenilenen savunma butcesi.</summary>
    public float refilled;
    /// <summary>Tahsil edilip Tempo'ya donen alacak.</summary>
    public float alacakPaid;
}

/// <summary>
/// V3 P9 uc katmanli Savunma Butcesi + Alacak (tasarim 8.1; plan bolum 3). Tempo degerini TempoManager tutar; bu sinif
/// yalniz "ne kadar verilecegini" hesaplar. Saf C#.
///
/// Katman 1 (tehdit kimligi): bir tehdit en cok bir savunma odulu alir (ust akista ThreatLedger zaten tek sonuc verir;
/// burada ayrica kayit tutulur). Katman 2 (rakip ve tekrar): ayni rakibin ayni hamlesine ayni savunma ailesiyle (Parry /
/// kacinma / Clash / Kanli Kabul) verilen ardisik oduller 1 / 0.6 / 0.3 / 0.1 carpanla azalir; anahtar 4 sn kullanilmazsa
/// bir basamak geri gelir. Farkli rakipler, farkli hamleler ve farkli savunma turleri taze carpanla odullenir. Katman 3
/// (karsilasma havuzu): 30 + canli dusman basina 4, boss varsa +30; yalniz GERCEK ilerlemeyle yenilenir (hasar, kirma,
/// yansiyan mermi, oldurme). Savunmanin kendi gard baskisindan dogan kirilma azaltilmis ve rakip basi sinirli ilerlemedir
/// (PressureBreakProgress). Savunma olgusu ilerleme sayilmaz: dongu kurulamaz.
///
/// Alacak (asistan onerisi): HAVUZ yuzunden verilemeyen savunma Tempo'sunun bir kismi tavanli bir alacaga yazilir; ilerleme
/// havuzu yenilerken alacak Tempo'ya doner (olay basina yenileme kadar: kucuk isabet butun rezervi bosaltmaz). Tekrar
/// carpaninin kestigi kisim alacaga YAZILMAZ (ayni hamleyi farm'lamak alacak biriktirmez). alacakEnabled kapatilabilir.
/// </summary>
public sealed class DefenseBudget
{
    private struct RepeatKey : IEquatable<RepeatKey>
    {
        public int enemyId;
        public int family;
        public string attackKey;

        public bool Equals(RepeatKey o) { return enemyId == o.enemyId && family == o.family && string.Equals(attackKey, o.attackKey); }
        public override bool Equals(object obj) { return obj is RepeatKey && Equals((RepeatKey)obj); }
        public override int GetHashCode()
        {
            unchecked { return (enemyId * 397) ^ (family * 31) ^ (attackKey != null ? attackKey.GetHashCode() : 0); }
        }
    }

    private struct RepeatState
    {
        public int step;
        public float lastTime;
    }

    private readonly TempoEconomyRules rules;
    private float remaining;
    private float max;
    private int lastStep;
    private float alacak;
    private int liveEnemies;
    private bool bossPresent;
    private readonly Dictionary<int, int> breaksByEnemy = new Dictionary<int, int>();
    private readonly Dictionary<int, int> pressureByEnemy = new Dictionary<int, int>();
    private readonly Dictionary<RepeatKey, RepeatState> repeats = new Dictionary<RepeatKey, RepeatState>();
    private readonly HashSet<int> rewardedThreats = new HashSet<int>();
    private readonly Queue<int> rewardedOrder = new Queue<int>();

    public DefenseBudget(TempoEconomyRules rules)
    {
        this.rules = rules ?? new TempoEconomyRules();
        ResetEncounter();
    }

    public float Remaining { get { return remaining; } }
    /// <summary>Karsilasma havuzunun su anki buyuklugu (30 + 4 x canli dusman, boss +30).</summary>
    public float Max { get { return max; } }
    public float Alacak { get { return alacak; } }
    /// <summary>Son odulun tekrar basamagi (0 = ilk).</summary>
    public int Step { get { return lastStep; } }
    public int LiveEnemies { get { return liveEnemies; } }
    public bool BossPresent { get { return bossPresent; } }

    public void ResetEncounter()
    {
        liveEnemies = 0;
        bossPresent = false;
        max = PoolSize(rules, 0, false);
        remaining = max;
        lastStep = 0;
        alacak = 0f;
        breaksByEnemy.Clear();
        pressureByEnemy.Clear();
        repeats.Clear();
        rewardedThreats.Clear();
        rewardedOrder.Clear();
        if (refillByRoot != null) refillByRoot.Clear();
    }

    /// <summary>Karsilasma havuzunun buyuklugu (katman 3).</summary>
    public static float PoolSize(TempoEconomyRules r, int liveEnemies, bool boss)
    {
        r = r ?? new TempoEconomyRules();
        return Math.Max(0f, r.defensePoolBaseV3) + Math.Max(0, liveEnemies) * Math.Max(0f, r.defensePoolPerEnemyV3)
            + (boss ? Math.Max(0f, r.defensePoolBossV3) : 0f);
    }

    /// <summary>
    /// Karsilasmanin dusman sayisi degisti (TempoManager yoklar): havuz buyurse fark hemen kullanilabilir olur (yeni dalga
    /// yeni tehdit getirir), kuculurse kalan tavana kisilir. Alacak ve tekrar hafizasi degismez.
    /// </summary>
    public void SetEncounter(int live, bool boss)
    {
        liveEnemies = Math.Max(0, live);
        bossPresent = boss;
        float next = PoolSize(rules, liveEnemies, boss);
        if (next > max) remaining += next - max;
        max = next;
        if (remaining > max) remaining = max;
    }

    /// <summary>Savunma ailesi (katman 2 anahtari): Parry, kacinma, Clash, Kanli Kabul; diger turler 0.</summary>
    public static int FamilyOf(CombatFactKind kind)
    {
        switch (kind)
        {
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry: return 1;
            case CombatFactKind.Dodge:
            case CombatFactKind.LastMomentDodge: return 2;
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm:
            case CombatFactKind.ClashEven: return 3;
            case CombatFactKind.BloodAccept: return 4;
            default: return 0;
        }
    }

    private float FactorAt(int step)
    {
        float[] f = rules.defenseRepeatFactorsV3;
        if (f == null || f.Length == 0) return 1f;
        float v = f[Math.Min(Math.Max(0, step), f.Length - 1)];
        return v < 0f ? 0f : v;
    }

    private int DecayedStep(RepeatState s, float now)
    {
        float back = rules.defenseRepeatStepBackSecondsV3;
        if (back <= 0f || now <= s.lastTime) return s.step;
        int steps = (int)Math.Floor((now - s.lastTime) / back);
        return Math.Max(0, s.step - steps);
    }

    /// <summary>Bu anahtarin simdiki tekrar carpani (durum degismez; arayuz ve test).</summary>
    public float PeekRepeatFactor(int enemyId, string attackKey, CombatFactKind kind, float now)
    {
        RepeatKey k = new RepeatKey { enemyId = enemyId, family = FamilyOf(kind), attackKey = attackKey ?? string.Empty };
        RepeatState s;
        return repeats.TryGetValue(k, out s) ? FactorAt(DecayedStep(s, now)) : FactorAt(0);
    }

    public float BaseGain(CombatFactKind kind)
    {
        switch (kind)
        {
            case CombatFactKind.Parry: return rules.gainParry;
            case CombatFactKind.PerfectParry: return rules.gainPerfectParry;
            case CombatFactKind.Dodge: return rules.gainDodge;
            case CombatFactKind.LastMomentDodge: return rules.gainLastMomentDodge;
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm: return rules.gainClash;
            case CombatFactKind.ClashEven: return rules.gainClash * 0.5f;
            case CombatFactKind.BloodAccept: return rules.gainBloodAccept;
            default: return 0f;
        }
    }

    /// <summary>
    /// Olgunun taban savunma Tempo'su (abone: TempoManager). Kanli Kabul V3'te duz degil, donusen hasardan gelir
    /// (BloodAcceptGain: normal engellenenin %60'i, Perfect %100'u; olgunun buyuklugu). Digerleri BaseGain(kind).
    /// </summary>
    public float BaseGain(CombatFact fact)
    {
        if (fact.kind == CombatFactKind.BloodAccept) return BloodAcceptGain(rules, fact.magnitude);
        return BaseGain(fact.kind);
    }

    /// <summary>Kanli Kabul'un donusen hasarindan Tempo (tavanli; 0 donusum = 0).</summary>
    public static float BloodAcceptGain(TempoEconomyRules r, float converted)
    {
        float g = Math.Max(0f, converted) * Math.Max(0f, r.bloodAcceptTempoPerConvertedV3);
        return Math.Min(g, Math.Max(0f, r.bloodAcceptTempoCapV3));
    }

    /// <summary>
    /// V3 savunma olgusunun Tempo'su (abone: TempoManager): uc katman. baseGain perk ve jeton bonuslarini icerir (ayni cagri:
    /// bonus ayri odul basamagi acmaz). attackKey: tehdidin hamle adi (ThreatInfo.attackKey; bilinmiyorsa null).
    /// </summary>
    public DefenseGrant GrantDefense(CombatFact fact, float baseGain, string attackKey)
    {
        DefenseGrant g = new DefenseGrant { repeatFactor = 1f };
        if (baseGain <= 0f) return g;

        // Katman 1: tehdit kimligi tek odul.
        if (fact.threatId != 0)
        {
            if (rewardedThreats.Contains(fact.threatId)) { g.duplicate = true; g.repeatFactor = 0f; return g; }
            rewardedThreats.Add(fact.threatId);
            rewardedOrder.Enqueue(fact.threatId);
            while (rewardedOrder.Count > 512) rewardedThreats.Remove(rewardedOrder.Dequeue());
        }

        // Katman 2: (rakip, hamle, savunma ailesi) tekrar carpani; 4 sn'de bir basamak geri.
        RepeatKey k = new RepeatKey { enemyId = fact.enemyId, family = FamilyOf(fact.kind), attackKey = attackKey ?? string.Empty };
        RepeatState s;
        int step = repeats.TryGetValue(k, out s) ? DecayedStep(s, fact.time) : 0;
        if (repeats.Count > 512) repeats.Clear();
        repeats[k] = new RepeatState { step = step + 1, lastTime = fact.time };
        lastStep = step;
        g.step = step;
        g.repeatFactor = FactorAt(step);

        // Katman 3: karsilasma havuzu (kesilen kismin alacaga yazilan payi yalniz havuz eksigidir).
        return Spend(baseGain * g.repeatFactor, g);
    }

    /// <summary>
    /// Kimligi ve tehdidi olmayan eski savunma Tempo'su (perk denetcisi, I21): yalniz katman 3 (havuz + alacak). Tekrar
    /// carpani anahtarsiz olcemez; cagiran kendi siniri (oda basina sayac) ile gelir.
    /// </summary>
    public DefenseGrant GrantDefense(float baseGain)
    {
        DefenseGrant g = new DefenseGrant { repeatFactor = 1f };
        if (baseGain <= 0f) return g;
        return Spend(baseGain, g);
    }

    private DefenseGrant Spend(float wanted, DefenseGrant g)
    {
        if (wanted <= 0f) return g;
        float given = Math.Min(wanted, remaining);
        if (given < 0f) given = 0f;
        remaining -= given;
        g.tempo = given;

        if (rules.alacakEnabled)
        {
            float missed = wanted - given;
            if (missed > 0f)
            {
                float add = Math.Min(missed * rules.alacakRate, rules.alacakCap - alacak);
                if (add > 0f) { alacak += add; g.toAlacak = add; }
            }
        }
        return g;
    }

    /// <summary>Hasarin ilerleme degeri: dusmanin azami canina oranla.</summary>
    public static float DamageProgress(float damage, float enemyMaxHealth)
    {
        if (damage <= 0f || enemyMaxHealth <= 0f) return 0f;
        float p = damage / enemyMaxHealth;
        return p > 1f ? 1f : p;
    }

    /// <summary>Ayni dusmanda tekrarlanan gard/denge kirmanin azalan ilerleme degeri.</summary>
    public float BreakProgress(int enemyId, bool guard)
    {
        int n;
        breaksByEnemy.TryGetValue(enemyId, out n);
        breaksByEnemy[enemyId] = n + 1;
        float baseValue = guard ? rules.progressGuardBreak : rules.progressBalanceBreak;
        return baseValue / (1f + n * rules.repeatBreakFalloff);
    }

    /// <summary>
    /// V3: oyuncunun Parry gard baskisinin kirdigi gard/denge (savunmanin kendi ikincil sonucu, tasarim 8.1): normal
    /// kirilmanin pressureBreakProgressMultV3 orani, ayni rakipte tekrar azalarak ve rakip basina en cok
    /// pressureBreakMaxPerEnemyV3 kez. Sinir dolunca 0 (Parry -> kirilma -> yenileme -> Parry dongusu kurulmaz).
    /// </summary>
    public float PressureBreakProgress(int enemyId, bool guard)
    {
        int n;
        pressureByEnemy.TryGetValue(enemyId, out n);
        if (n >= Math.Max(0, rules.pressureBreakMaxPerEnemyV3)) return 0f;
        pressureByEnemy[enemyId] = n + 1;
        float baseValue = guard ? rules.progressGuardBreak : rules.progressBalanceBreak;
        return Math.Max(0f, rules.pressureBreakProgressMultV3) * baseValue / (1f + n * rules.repeatBreakFalloff);
    }

    public float KillProgress { get { return rules.progressKill; } }

    // Kok basina yenileme toplami (yansiyan mermi: delip gecme ve bolunme parcalari ayni koku paylasir).
    private readonly Dictionary<long, float> refillByRoot = new Dictionary<long, float>();

    /// <summary>
    /// Kok basina sinirli ilerleme: ayni kokten gelen butun olaylarin yenilemesi toplamda maxRefillPerEvent'i asamaz
    /// (bir yansima, delip gectigi her hedefte ya da her parcasinda ayri bir "olay" sayilmaz). rootId 0 ise sinirsiz yol.
    /// </summary>
    public ProgressGrant NotifyProgress(float progressValue, long rootId)
    {
        if (rootId == 0 || progressValue <= 0f) return NotifyProgress(progressValue);
        float used;
        refillByRoot.TryGetValue(rootId, out used);
        float room = rules.maxRefillPerEvent - used;
        if (room <= 0f || rules.refillPerProgress <= 0f) return new ProgressGrant();
        float wanted = Math.Min(progressValue * rules.refillPerProgress, room);
        if (refillByRoot.Count > 512) refillByRoot.Clear();
        refillByRoot[rootId] = used + wanted;
        return NotifyProgress(wanted / rules.refillPerProgress);
    }

    /// <summary>
    /// Gercek ilerleme: havuzu yeniler ve alacagi tahsil eder (olay basina en cok yenileme kadar). V3'te tekrar basamagi
    /// zamanla geri gelir (katman 2); ilerleme basamak geri almaz.
    /// </summary>
    public ProgressGrant NotifyProgress(float progressValue)
    {
        ProgressGrant g = new ProgressGrant();
        if (progressValue <= 0f) return g;

        float refill = Math.Min(progressValue * rules.refillPerProgress, rules.maxRefillPerEvent);
        float room = max - remaining;
        float applied = Math.Min(refill, room);
        if (applied > 0f) remaining += applied;
        g.refilled = applied;

        if (rules.alacakEnabled && alacak > 0f)
        {
            float pay = Math.Min(alacak, refill * rules.alacakPayoutPerRefill);
            alacak -= pay;
            g.alacakPaid = pay;
        }
        return g;
    }
}

/// <summary>
/// Karsilik Gucu (belge 8.4): basarili savunmalarla biriken, bir sonraki saldiri GIRISIMINDE tamami tuketilen carpan.
/// Tempo'dan bagimsizdir. Ayni savunma turunun tekrari azalan getiri verir. Carpisma sirasi: saldiri baslarken Consume
/// edilir ve o saldirinin carpani olur; ayni carpismadan kazanilan guc bir SONRAKI saldiriya kalir (kendini besleme yok).
/// </summary>
public sealed class CounterPower
{
    // V3 P5 kaynak bilesimi (tasarim 8.4): tek havuz; her kazanc kendi ailesinin payina yazilir, kayip/sonme paylari orantili
    // eritir. Pay yalniz harcanan bonusun niteligini belirler (CounterComposition), toplam ve tavan degismez.
    public const int ShareParry = 0, ShareClash = 1, ShareDash = 2, ShareBlood = 3, ShareGeneral = 4;
    private readonly float[] shares = new float[5];
    private readonly Dictionary<int, int> enemyGains = new Dictionary<int, int>();
    // V3 P5 Dash payini ureten rakipler (Dash'le kacinilan saldirinin sahibi): aciklik yalniz onlara karsi (rakip basina model).
    private readonly HashSet<int> dashEnemies = new HashSet<int>();

    private readonly TempoEconomyRules rules;
    private float bonus;                 // 0 .. cap-1
    private CombatFactKind lastKind;
    private int repeat;
    private float lastGainTime = float.NegativeInfinity;
    private float lastDecayTime;

    public CounterPower(TempoEconomyRules rules)
    {
        this.rules = rules ?? new TempoEconomyRules();
    }

    /// <summary>Su anki carpan (1.00 .. cap).</summary>
    public float Multiplier { get { return 1f + bonus; } }
    /// <summary>Perk'lerin acikca tanimladigi ust sinir istisnasi (varsayilan 0).</summary>
    public float CapBonus;

    private float Cap { get { return Math.Max(0f, rules.counterCap - 1f + CapBonus); } }

    public float GainOf(CombatFactKind kind)
    {
        switch (kind)
        {
            case CombatFactKind.Parry: return rules.counterParry;
            case CombatFactKind.PerfectParry: return rules.counterPerfectParry;
            case CombatFactKind.Dodge: return rules.counterDodge;
            case CombatFactKind.LastMomentDodge: return rules.counterLastMomentDodge;
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm: return rules.counterClash;
            case CombatFactKind.ClashEven: return rules.counterClash * 0.5f;
            case CombatFactKind.BloodAccept: return rules.counterBloodAccept;
            default: return 0f;
        }
    }

    private static CombatFactKind Family(CombatFactKind k)
    {
        if (k == CombatFactKind.PerfectParry) return CombatFactKind.Parry;
        if (k == CombatFactKind.LastMomentDodge) return CombatFactKind.Dodge;
        if (k == CombatFactKind.ClashOverwhelm || k == CombatFactKind.ClashEven) return CombatFactKind.ClashWon;
        return k;
    }

    /// <summary>
    /// Olgunun Karsilik Gucu kazanci: Kanli Kabul V3'te donusen hasardan (olgunun buyuklugu; tavanli), digerleri GainOf(kind).
    /// </summary>
    public float GainOf(CombatFact fact)
    {
        if (fact.kind != CombatFactKind.BloodAccept) return GainOf(fact.kind);
        float g = Math.Max(0f, fact.magnitude) * Math.Max(0f, rules.bloodAcceptCounterPerConvertedV3);
        return Math.Min(g, Math.Max(0f, rules.bloodAcceptCounterCapV3));
    }

    /// <summary>
    /// Olgudan basarili savunma (abone: PlayerCombat): kazanc GainOf(fact), aile tekrari ve V3 rakip basina tekrar azalmasi
    /// (olgunun enemyId'si; havuz tuketilene kadar ayni rakipten gelen her ek kazanc counterEnemyRepeatFalloffV3 ile bir kez
    /// daha carpilir; aile tekrariyla en guclusu gecerli), tavan ayni.
    /// </summary>
    public float AddDefense(CombatFact fact, float extraMultiplier = 1f)
    {
        return AddDefenseGain(fact.kind, GainOf(fact) * extraMultiplier, fact.time, fact.enemyId);
    }

    /// <summary>Gercek, basarili bir savunma. Donen deger eklenen carpan payidir.</summary>
    public float AddDefense(CombatFactKind kind, float now, float extraMultiplier = 1f)
    {
        return AddDefenseGain(kind, GainOf(kind) * extraMultiplier, now, 0);
    }

    /// <summary>Rakibi bilinen savunma (V3 rakip basina tekrar azalmasi).</summary>
    public float AddDefense(CombatFactKind kind, float now, int enemyId, float extraMultiplier = 1f)
    {
        return AddDefenseGain(kind, GainOf(kind) * extraMultiplier, now, enemyId);
    }

    /// <summary>Olgu turunun pay ailesi (Parry / Clash / Dash / Kanli Kabul).</summary>
    public static int ShareOf(CombatFactKind kind)
    {
        switch (kind)
        {
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry: return ShareParry;
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm:
            case CombatFactKind.ClashEven: return ShareClash;
            case CombatFactKind.Dodge:
            case CombatFactKind.LastMomentDodge: return ShareDash;
            case CombatFactKind.BloodAccept: return ShareBlood;
            default: return ShareGeneral;
        }
    }

    private float AddDefenseGain(CombatFactKind kind, float gain, float now, int enemyId)
    {
        if (gain <= 0f) return 0f;

        Tick(now);
        CombatFactKind fam = Family(kind);
        if (fam == lastKind) repeat++; else { lastKind = fam; repeat = 0; }
        float factor = (float)Math.Pow(rules.counterRepeatFalloff, repeat);
        if (enemyId != 0)
        {
            enemyGains.TryGetValue(enemyId, out int n);
            float enemyFactor = (float)Math.Pow(Math.Max(0f, Math.Min(1f, rules.counterEnemyRepeatFalloffV3)), n);
            if (enemyFactor < factor) factor = enemyFactor;
            enemyGains[enemyId] = n + 1;
        }
        gain *= factor;

        float before = bonus;
        bonus = Math.Min(Cap, bonus + gain);
        float added = bonus - before;
        if (added > 0f)
        {
            int share = ShareOf(kind);
            shares[share] += added;
            if (share == ShareDash && enemyId != 0) dashEnemies.Add(enemyId);
        }
        lastGainTime = now;
        lastDecayTime = now;
        return added;
    }

    /// <summary>Su anki bilesimin paylari (0..1; toplam 1, havuz bossa hepsi 0). Arayuz ve test icin.</summary>
    public float ShareFraction(int share)
    {
        float sum = 0f;
        for (int i = 0; i < shares.Length; i++) sum += shares[i];
        if (sum <= 1e-6f || share < 0 || share >= shares.Length) return 0f;
        return shares[share] / sum;
    }

    // Havuz kayba ya da sonmeye ugradi: paylar ayni oranda erir (bilesim korunur).
    private void ScaleShares(float before)
    {
        if (before <= 1e-6f || bonus <= 1e-6f) { Array.Clear(shares, 0, shares.Length); dashEnemies.Clear(); return; }
        float k = bonus / before;
        for (int i = 0; i < shares.Length; i++) shares[i] *= k;
    }

    /// <summary>
    /// Eski cagiranlar (PlayerCombat.GrantExternalCounterBonus) icin: toplamaz, en buyugunu alir ve tavana takilir.
    /// Boylece ayni olayin tekrari birikimi buyutemez; tekrar azalmasi ve aile takibi degismez.
    /// </summary>
    public float AddExternal(float amount, float now)
    {
        if (amount <= 0f) return 0f;
        Tick(now);
        float target = Math.Min(Cap, amount);
        if (target <= bonus) return 0f;
        float added = target - bonus;
        bonus = target;
        shares[ShareGeneral] += added; // kaynagi bilinmeyen eski yol: niteliksiz (genel) pay
        lastGainTime = now;
        lastDecayTime = now;
        return added;
    }

    /// <summary>Saldiri girisimi: birikimin tamami tuketilir (iska da tuketir). Donen deger saldirinin carpanidir.</summary>
    public float Consume()
    {
        return ConsumeSpend().multiplier;
    }

    /// <summary>
    /// V3 P5: Consume ile ayni tuketim, harcanan havuzun kaynak bilesimiyle (CounterComposition okur). Rakip basina tekrar
    /// hafizasi da burada temizlenir (yeni havuz).
    /// </summary>
    public CounterSpend ConsumeSpend()
    {
        CounterSpend s = new CounterSpend { multiplier = 1f + bonus };
        float sum = 0f;
        for (int i = 0; i < shares.Length; i++) sum += shares[i];
        if (bonus > 1e-6f && sum > 1e-6f)
        {
            s.parry01 = shares[ShareParry] / sum;
            s.clash01 = shares[ShareClash] / sum;
            s.dash01 = shares[ShareDash] / sum;
            s.blood01 = shares[ShareBlood] / sum;
            s.general01 = shares[ShareGeneral] / sum;
        }
        if (dashEnemies.Count > 0 && s.dash01 > 0f)
        {
            s.dashEnemyIds = new int[dashEnemies.Count];
            dashEnemies.CopyTo(s.dashEnemyIds);
        }
        bonus = 0f;
        dashEnemies.Clear();
        Array.Clear(shares, 0, shares.Length);
        enemyGains.Clear();
        lastKind = CombatFactKind.None;
        repeat = 0;
        return s;
    }

    public void OnDamageTaken(bool heavy)
    {
        float before = bonus;
        bonus = Math.Max(0f, bonus - (heavy ? rules.counterLossOnHeavyHit : rules.counterLossOnLightHit));
        ScaleShares(before);
    }

    /// <summary>Kullanilmadan beklerse azalir.</summary>
    public void Tick(float now)
    {
        if (bonus <= 0f) { lastDecayTime = now; return; }
        float decayFrom = Math.Max(lastDecayTime, lastGainTime + rules.counterDecayDelay);
        if (now > decayFrom)
        {
            float before = bonus;
            bonus = Math.Max(0f, bonus - (now - decayFrom) * rules.counterDecayPerSecond);
            lastDecayTime = now;
            ScaleShares(before);
            if (bonus <= 0f) { enemyGains.Clear(); dashEnemies.Clear(); }
        }
    }

    public void Reset()
    {
        bonus = 0f;
        Array.Clear(shares, 0, shares.Length);
        enemyGains.Clear();
        dashEnemies.Clear();
        lastKind = CombatFactKind.None;
        repeat = 0;
        lastGainTime = float.NegativeInfinity;
    }
}

/// <summary>V3 P5: tuketilen Karsilik Gucu ve kaynak bilesimi (paylar 0..1, toplam 1; havuz bossa hepsi 0).</summary>
public struct CounterSpend
{
    public float multiplier;
    public float parry01;
    public float clash01;
    public float dash01;
    public float blood01;
    /// <summary>Kaynagi bilinmeyen (eski dis bonus) pay: niteliksiz, tam can hasari.</summary>
    public float general01;
    /// <summary>
    /// Dash payini ureten rakiplerin kimlikleri (Dash'le kacinilan saldirinin sahibi; yoksa null). Dash payinin acikligi
    /// yalniz bu rakiplere karsi gecerlidir (CounterComposition.OpeningAgainst).
    /// </summary>
    public int[] dashEnemyIds;

    /// <summary>Bu rakip Dash payini uretti mi (Dash'le kacinilan saldirinin sahibi)?</summary>
    public bool DashFrom(int enemyId)
    {
        if (enemyId == 0 || dashEnemyIds == null) return false;
        for (int i = 0; i < dashEnemyIds.Length; i++) if (dashEnemyIds[i] == enemyId) return true;
        return false;
    }

    public float Bonus { get { return multiplier > 1f ? multiplier - 1f : 0f; } }

    public static CounterSpend None { get { return new CounterSpend { multiplier = 1f }; } }
}

/// <summary>Harcanan Karsilik Gucu'nun isabete etkisi (CounterComposition.Of).</summary>
public struct CounterEffect
{
    /// <summary>Can hasari bonusu (carpan - 1; silahin counterBonusMultiplier'i ayrica).</summary>
    public float healthBonus;
    /// <summary>Denge hasari carpani (Clash payi).</summary>
    public float stabilityMult;
    /// <summary>Gard baskisi carpani (Parry payi).</summary>
    public float guardPressureMult;
    /// <summary>Dash payi aciklik buldu: rakibin aktif savunmasi bu vurusu karsilayamaz.</summary>
    public bool opening;
    /// <summary>Parry payi baskin: vurus Parry karsiligi sayilir (isParryCounter).</summary>
    public bool parryCounter;
}

/// <summary>
/// V3 P5 Karsilik Gucu kaynak bilesimi (tasarim 8.4): tek havuz, dort ayri bar degil; harcanan bonus B paylara gore sinirli
/// nitelik kazanir. Parry -> gard baskisi, Clash -> denge (fiziksel), Dash -> aciklik, Kanli Kabul -> fiziksel hasar/baski.
/// Can hasari: Parry/Clash/Dash payi B x counterHealthBaseV3, Kanli Kabul payi B x (base + counterBloodHealthV3), genel pay B.
/// </summary>
public static class CounterComposition
{
    public static CounterEffect Of(TempoEconomyRules rules, CounterSpend s)
    {
        rules = rules ?? new TempoEconomyRules();
        CounterEffect e = new CounterEffect { stabilityMult = 1f, guardPressureMult = 1f };
        float b = s.Bonus;
        if (b <= 0f) return e;
        float baseW = Math.Max(0f, rules.counterHealthBaseV3);
        float healthWeight = baseW * (s.parry01 + s.clash01 + s.dash01)
            + (baseW + Math.Max(0f, rules.counterBloodHealthV3)) * s.blood01 + s.general01;
        e.healthBonus = b * healthWeight;
        e.stabilityMult = 1f + b * Math.Max(0f, rules.counterClashStabilityV3) * s.clash01;
        e.guardPressureMult = 1f + b * Math.Max(0f, rules.counterParryGuardV3) * s.parry01;
        e.opening = s.dash01 >= rules.counterDashOpeningShareV3 && b >= rules.counterOpeningMinBonusV3;
        e.parryCounter = s.parry01 > rules.counterParryCounterShareV3 - 1e-4f;
        return e;
    }

    /// <summary>
    /// Dash payinin acikligi bu rakibe karsi mi: bilesim aciklik buldu VE rakip Dash payini ureten (Dash'le kacinilan)
    /// rakiplerden biri. Baska rakibin konumu kaybolmadi; onun savunmasi (durus dahil) normal isler.
    /// </summary>
    public static bool OpeningAgainst(CounterEffect e, CounterSpend s, int enemyId)
    {
        return e.opening && s.DashFrom(enemyId);
    }
}

/// <summary>Tempo'nun baglamsal dususu icin durum siniflandirmasi (belge 8.3). Saf, durumsuz.</summary>
public static class TempoActivity
{
    public static CombatActivity Classify(TempoEconomyRules rules, float secondsSinceSuccess, bool realThreatOpen,
        bool inRecoveryOrRest, bool inCombat, bool movingAwayFromEnemies, float secondsSinceAggression)
    {
        if (secondsSinceSuccess <= rules.activeSuccessHold) return CombatActivity.ActiveSuccess;
        if (inRecoveryOrRest) return CombatActivity.RecoveryOrRest;
        if (realThreatOpen) return CombatActivity.ReadingThreat;
        // Savas disinda (oda temiz) Tempo normal hizla duser; kacis cezasi yalniz savasta.
        if (inCombat && movingAwayFromEnemies && secondsSinceAggression > rules.passiveAfterSeconds) return CombatActivity.Fleeing;
        if (secondsSinceAggression <= rules.passiveAfterSeconds) return CombatActivity.ReadingThreat;
        return CombatActivity.Passive;
    }

    public static float DecayMultiplier(TempoEconomyRules rules, CombatActivity activity)
    {
        switch (activity)
        {
            case CombatActivity.ActiveSuccess: return rules.decayActiveSuccess;
            case CombatActivity.ReadingThreat: return rules.decayReadingThreat;
            case CombatActivity.RecoveryOrRest: return rules.decayRecoveryOrRest;
            case CombatActivity.Fleeing: return rules.decayFleeing;
            default: return rules.decayPassive;
        }
    }
}

/// <summary>
/// V3 P9: rakibin oyuncunun saldirisini karsilamasinin (blok / Parry / Perfect Parry), ezici Clash yenilgisinin ve kirilan
/// gardin Tempo kaybi (abone: TempoManager). Kademe bunu silmez; odul uretmez. Saf.
/// </summary>
public static class PunishTempo
{
    public static float LossOf(TempoEconomyRules r, CombatFactKind kind)
    {
        r = r ?? new TempoEconomyRules();
        switch (kind)
        {
            case CombatFactKind.AttackBlocked: return Math.Max(0f, r.tempoLossEnemyBlockV3);
            case CombatFactKind.AttackParriedByEnemy: return Math.Max(0f, r.tempoLossEnemyParryV3);
            case CombatFactKind.AttackPerfectParriedByEnemy: return Math.Max(0f, r.tempoLossEnemyPerfectParryV3);
            case CombatFactKind.ClashCrushed: return Math.Max(0f, r.tempoLossClashCrushedV3);
            case CombatFactKind.PlayerGuardBroken: return Math.Max(0f, r.tempoLossPlayerGuardBrokenV3);
            default: return 0f;
        }
    }
}

/// <summary>
/// Isabet Tempo'sunun birincil/ikincil ayrimi (inceleme 3, madde 7). Taban kazanc (carpanin 1'e kadar olan kismi dahil;
/// eksi yondeki perk bedeli tabani dusurur) birincildir; perk payi (carpanin 1 ustu + Hararet gibi eklemeler) ikincil
/// kapsamda verilir: kademe atlatsa da TierUp XP'si uretmez, tavani assa da Hazne'ye yazilmaz.
/// </summary>
public static class HitTempoSplit
{
    public static void Split(float baseGain, float perkMult, float perkBonus, out float primary, out float secondary)
    {
        float b = Math.Max(0f, baseGain);
        float m = Math.Max(0f, perkMult);
        primary = b * Math.Min(1f, m);
        secondary = b * Math.Max(0f, m - 1f) + Math.Max(0f, perkBonus);
    }
}
