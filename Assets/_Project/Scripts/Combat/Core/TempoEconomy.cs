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
    /// <summary>Bu odulde kullanilan ardisik basamak (0 = ilk).</summary>
    public int step;
}

public struct ProgressGrant
{
    /// <summary>Yenilenen savunma butcesi.</summary>
    public float refilled;
    /// <summary>Tahsil edilip Tempo'ya donen alacak.</summary>
    public float alacakPaid;
}

/// <summary>
/// Savunma Butcesi + Alacak + Karsilik Gucu (belge 8.2, 8.4). Tempo degerini TempoManager tutar; bu sinif yalniz
/// "ne kadar verilecegini" hesaplar. Saf C#.
///
/// Butce karsilasma (oda) genelidir: dusman degistirerek atlanmaz. Savunma odulleri ardisik basamakla azalir ve
/// butceyle sinirlidir. Butce yalniz GERCEK ilerlemeyle yenilenir (hasar, gard/denge kirma, yansiyan mermi, oldurme).
/// Savunma olgusu ilerleme sayilmaz: dongu kurulamaz.
///
/// Alacak (asistan onerisi): butce yuzunden verilemeyen savunma Tempo'sunun bir kismi tavanli bir alacaga yazilir;
/// ilerleme butceyi yenilerken alacak dolu Tempo'ya doner. alacakEnabled kapaliyken belgedeki duz kural calisir.
/// </summary>
public sealed class DefenseBudget
{
    private readonly TempoEconomyRules rules;
    private float remaining;
    private int step;
    private float refillSinceStepBack;
    private float alacak;
    private readonly Dictionary<int, int> breaksByEnemy = new Dictionary<int, int>();

    public DefenseBudget(TempoEconomyRules rules)
    {
        this.rules = rules ?? new TempoEconomyRules();
        ResetEncounter();
    }

    public float Remaining { get { return remaining; } }
    public float Max { get { return rules.defenseBudget; } }
    public float Alacak { get { return alacak; } }
    public int Step { get { return step; } }

    public void ResetEncounter()
    {
        remaining = rules.defenseBudget;
        step = 0;
        refillSinceStepBack = 0f;
        alacak = 0f;
        breaksByEnemy.Clear();
        if (refillByRoot != null) refillByRoot.Clear();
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
    /// Savunmadan gelen HER Tempo kazanci buradan gecer (perk ve jeton bonuslari dahil: baseGain'e eklenip verilir).
    /// </summary>
    public DefenseGrant GrantDefense(float baseGain)
    {
        DefenseGrant g = new DefenseGrant { step = step };
        if (baseGain <= 0f) return g;

        float[] f = rules.defenseStepFactors;
        float factor = (f == null || f.Length == 0) ? 1f : f[Math.Min(step, f.Length - 1)];
        float wanted = baseGain * factor;
        float given = Math.Min(wanted, remaining);
        if (given < 0f) given = 0f;
        remaining -= given;
        g.tempo = given;
        step++;

        if (rules.alacakEnabled)
        {
            float missed = baseGain - given;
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

    /// <summary>Gercek ilerleme: butceyi yeniler, ardisik basamagi geri alir, alacagi tahsil eder.</summary>
    public ProgressGrant NotifyProgress(float progressValue)
    {
        ProgressGrant g = new ProgressGrant();
        if (progressValue <= 0f) return g;

        float refill = Math.Min(progressValue * rules.refillPerProgress, rules.maxRefillPerEvent);
        float room = rules.defenseBudget - remaining;
        float applied = Math.Min(refill, room);
        if (applied > 0f) remaining += applied;
        g.refilled = applied;

        // Basamak, butce dolu olsa bile ilerlemeyle geri gelir (saldirgan oyuncu savunma odulunu taze bulur).
        refillSinceStepBack += refill;
        while (step > 0 && rules.refillPerStepBack > 0f && refillSinceStepBack >= rules.refillPerStepBack)
        {
            refillSinceStepBack -= rules.refillPerStepBack;
            step--;
        }
        if (step == 0) refillSinceStepBack = 0f;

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

    /// <summary>Gercek, basarili bir savunma. Donen deger eklenen carpan payidir.</summary>
    public float AddDefense(CombatFactKind kind, float now, float extraMultiplier = 1f)
    {
        float gain = GainOf(kind) * extraMultiplier;
        if (gain <= 0f) return 0f;

        Tick(now);
        CombatFactKind fam = Family(kind);
        if (fam == lastKind) repeat++; else { lastKind = fam; repeat = 0; }
        gain *= (float)Math.Pow(rules.counterRepeatFalloff, repeat);

        float before = bonus;
        bonus = Math.Min(Cap, bonus + gain);
        lastGainTime = now;
        lastDecayTime = now;
        return bonus - before;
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
        lastGainTime = now;
        lastDecayTime = now;
        return added;
    }

    /// <summary>Saldiri girisimi: birikimin tamami tuketilir (iska da tuketir). Donen deger saldirinin carpanidir.</summary>
    public float Consume()
    {
        float m = 1f + bonus;
        bonus = 0f;
        lastKind = CombatFactKind.None;
        repeat = 0;
        return m;
    }

    public void OnDamageTaken(bool heavy)
    {
        bonus = Math.Max(0f, bonus - (heavy ? rules.counterLossOnHeavyHit : rules.counterLossOnLightHit));
    }

    /// <summary>Kullanilmadan beklerse azalir.</summary>
    public void Tick(float now)
    {
        if (bonus <= 0f) { lastDecayTime = now; return; }
        float decayFrom = Math.Max(lastDecayTime, lastGainTime + rules.counterDecayDelay);
        if (now > decayFrom)
        {
            bonus = Math.Max(0f, bonus - (now - decayFrom) * rules.counterDecayPerSecond);
            lastDecayTime = now;
        }
    }

    public void Reset()
    {
        bonus = 0f;
        lastKind = CombatFactKind.None;
        repeat = 0;
        lastGainTime = float.NegativeInfinity;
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
