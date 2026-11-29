using System;
using System.Collections.Generic;

public enum ClashBand
{
    /// <summary>Oran esigin altinda: oyuncu sendeleyebilir ve hasar alabilir.</summary>
    Lost = 0,
    /// <summary>Iki tarafin saldirisi kesilir.</summary>
    Even = 1,
    Won = 2,
    Overwhelm = 3,
}

/// <summary>
/// Carpisma gucu (belge 7.5): iki gecerli saldirinin zamanlama ve guc karsilasmasi. Sadece ham hasar degildir;
/// hafif silah iyi zamanlamayla agir saldiriya karsi koyabilir, agir silahin fiziksel ustunlugu korunur.
/// </summary>
public static class ClashMath
{
    /// <summary>
    /// weaponWeight: silah agirligi (hancer ~0.8, kilic 1, buyuk kilic ~1.35). timing01: 0 = en kotu gecerli an, 1 = kusursuz.
    /// extraMultiplier: Karsilik Gucu ve perk carpanlari.
    /// </summary>
    public static float PlayerPower(ClashRules rules, float weaponWeight, bool heavyAttack, bool lightAttack,
        int tempoTier, bool accent, float timing01, float extraMultiplier)
    {
        float p = Math.Max(0.1f, weaponWeight);
        if (heavyAttack) p *= rules.heavyAttackPower;
        else if (lightAttack) p *= rules.lightAttackPower;
        float[] t = rules.tempoTierPower;
        if (t != null && t.Length > 0) p *= t[Math.Max(0, Math.Min(tempoTier, t.Length - 1))];
        if (accent) p *= rules.accentPower;
        float q = timing01 < 0f ? 0f : (timing01 > 1f ? 1f : timing01);
        p *= 1f - rules.timingSwing + 2f * rules.timingSwing * q;
        return p * Math.Max(0f, extraMultiplier);
    }

    /// <summary>
    /// Zamanlama kalitesi: dusman darbesinin inis anina (hitAt) uzaklik. 0 sn = 1 (kusursuz), gecerli pencerenin
    /// kenari ve otesi = 0.
    /// </summary>
    public static float Timing01(float secondsFromHit, float validWindow)
    {
        if (validWindow <= 0f) return 1f;
        float d = Math.Abs(secondsFromHit) / validWindow;
        return d >= 1f ? 0f : 1f - d;
    }

    /// <summary>Dusman saldirisinin carpisma gucu: hafif 1, agir 1.5; boss bunun 1.4 kati.</summary>
    public static float EnemyPower(bool heavy, bool boss)
    {
        float p = heavy ? 1.5f : 1f;
        return boss ? p * 1.4f : p;
    }

    public static ClashBand Resolve(ClashRules rules, float playerPower, float enemyPower)
    {
        float ratio = enemyPower <= 0f ? float.MaxValue : playerPower / enemyPower;
        if (ratio >= rules.overwhelmAt) return ClashBand.Overwhelm;
        if (ratio > rules.winAbove) return ClashBand.Won;
        if (ratio >= rules.evenFrom) return ClashBand.Even;
        return ClashBand.Lost;
    }

    public static CombatFactKind FactOf(ClashBand band)
    {
        switch (band)
        {
            case ClashBand.Overwhelm: return CombatFactKind.ClashOverwhelm;
            case ClashBand.Won: return CombatFactKind.ClashWon;
            case ClashBand.Even: return CombatFactKind.ClashEven;
            default: return CombatFactKind.ClashLost;
        }
    }
}

public enum ImpactClass
{
    None = 0,
    Light = 1,
    Normal = 2,
    Heavy = 3,
    Special = 4,
    Execution = 5,
}

public struct ImpactInput
{
    /// <summary>Silah agirligi (hancer ~0.8 ... cekic ~1.5).</summary>
    public float weaponWeight;
    public bool heavyAttack;
    public bool accent;
    public bool signature;
    public float counterMultiplier;   // 1 .. 1.5
    public int tempoTier;
    public bool guardBreak;
    public bool balanceBreak;
    public ClashBand clash;
    public bool isClash;
    public bool perfectParry;
    /// <summary>Siradan basarili Parry (ya da Kanli Kabul): Mukemmel'den hafif tepki.</summary>
    public bool parry;
    public bool kill;
    public bool execution;
    /// <summary>Iska: hicbir isabet efekti verilmez.</summary>
    public bool whiff;
}

public struct ImpactPlan
{
    public ImpactClass cls;
    public float intensity;       // 0..1
    public float hitstopSeconds;
    public bool slowMotion;
    public float shake01;
    public float zoom01;
}

/// <summary>Darbe siddeti hesabi (belge 9.1). Saf: zaman olcegini degistirmez, yalniz plan cikarir.</summary>
public static class ImpactMath
{
    public static float Intensity(ImpactInput i)
    {
        if (i.whiff) return 0f;
        float v = 0.12f + 0.24f * Clamp01((i.weaponWeight - 0.7f) / 0.8f);
        if (i.heavyAttack) v += 0.18f;
        if (i.accent) v += 0.2f;
        if (i.signature) v += 0.3f;
        v += 0.4f * Clamp01(i.counterMultiplier - 1f);
        v += 0.04f * Math.Max(0, Math.Min(i.tempoTier, 4));
        if (i.guardBreak) v += 0.22f;
        if (i.balanceBreak) v += 0.15f;
        if (i.perfectParry) v += 0.3f;
        else if (i.parry) v += 0.28f;
        if (i.isClash)
        {
            if (i.clash == ClashBand.Overwhelm) v += 0.45f;
            else if (i.clash == ClashBand.Won) v += 0.3f;
            else v += 0.18f;
        }
        if (i.kill) v += 0.1f;
        return Clamp01(v);
    }

    public static ImpactPlan Plan(ImpactRules rules, ImpactInput i)
    {
        ImpactPlan p = new ImpactPlan();
        if (i.whiff) return p;
        p.intensity = Intensity(i);

        if (i.execution) p.cls = ImpactClass.Execution;
        else if (p.intensity >= rules.specialFrom) p.cls = ImpactClass.Special;
        else if (p.intensity >= rules.heavyFrom) p.cls = ImpactClass.Heavy;
        else if (p.intensity >= rules.normalFrom) p.cls = ImpactClass.Normal;
        else p.cls = ImpactClass.Light;

        float lo, hi, from, to;
        switch (p.cls)
        {
            case ImpactClass.Execution: lo = rules.executionMinMs; hi = rules.executionMaxMs; from = 0f; to = 1f; break;
            case ImpactClass.Special: lo = rules.specialMinMs; hi = rules.specialMaxMs; from = rules.specialFrom; to = 1f; break;
            case ImpactClass.Heavy: lo = rules.heavyMinMs; hi = rules.heavyMaxMs; from = rules.heavyFrom; to = rules.specialFrom; break;
            case ImpactClass.Normal: lo = rules.normalMinMs; hi = rules.normalMaxMs; from = rules.normalFrom; to = rules.heavyFrom; break;
            default: lo = rules.lightMinMs; hi = rules.lightMaxMs; from = 0f; to = rules.normalFrom; break;
        }
        float k = to > from ? Clamp01((p.intensity - from) / (to - from)) : 1f;
        p.hitstopSeconds = (lo + (hi - lo) * k) / 1000f;
        p.slowMotion = p.cls >= ImpactClass.Special;
        p.shake01 = p.cls == ImpactClass.Light ? 0f : p.intensity;
        p.zoom01 = p.cls >= ImpactClass.Heavy ? p.intensity : 0f;
        return p;
    }

    private static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
}

/// <summary>
/// Efekt tekrar siniri (belge 9.4): yavaslatmalar ust uste carpilmaz, cok isabetli saldiri sinirsiz duraklatma uretmez.
/// Zaman GERCEK zamandir (unscaled).
/// </summary>
public sealed class ImpactLimiter
{
    private readonly ImpactRules rules;
    private float lastSlowMotion = float.NegativeInfinity;
    private long lastRoot;
    private int hitstopsThisRoot;

    public ImpactLimiter(ImpactRules rules) { this.rules = rules ?? new ImpactRules(); }

    /// <summary>Plani sinirlara gore kirpar. rootId ayni saldirinin isabetlerini gruplar.</summary>
    public ImpactPlan Apply(ImpactPlan plan, long rootId, float realNow)
    {
        if (plan.cls == ImpactClass.None) return plan;

        if (rootId != lastRoot) { lastRoot = rootId; hitstopsThisRoot = 0; }
        if (plan.cls != ImpactClass.Execution && hitstopsThisRoot >= rules.maxHitstopsPerAttack) plan.hitstopSeconds = 0f;
        else if (plan.hitstopSeconds > 0f) hitstopsThisRoot++;

        if (plan.slowMotion)
        {
            if (plan.cls != ImpactClass.Execution && realNow - lastSlowMotion < rules.slowMotionMinInterval) plan.slowMotion = false;
            else lastSlowMotion = realNow;
        }

        if (plan.cls != ImpactClass.Execution)
        {
            float maxReal = rules.maxOrdinaryRealMs / 1000f;
            float slow = plan.slowMotion ? rules.slowMotionRealSeconds : 0f;
            if (plan.hitstopSeconds + slow > maxReal) plan.hitstopSeconds = Math.Max(0f, maxReal - slow);
        }
        return plan;
    }
}

/// <summary>Etki birlestirme yardimcilari (belge 12.1 "Effect Resolver"): tavanli ve azalan getirili birlesim.</summary>
public static class EffectMath
{
    /// <summary>Hasar azaltmalarinin ust siniri: hicbir birlesim olumsuzluk vermez.</summary>
    public const float MaxDamageReduction = 0.75f;

    /// <summary>Azaltmalar carpimsal birlesir (0.3 ve 0.3 -> 0.51), sonra tavana takilir.</summary>
    public static float CombineReductions(IList<float> reductions, float cap = MaxDamageReduction)
    {
        float keep = 1f;
        if (reductions != null)
            for (int i = 0; i < reductions.Count; i++)
            {
                float r = reductions[i];
                if (r <= 0f) continue;
                keep *= 1f - Math.Min(r, 1f);
            }
        float total = 1f - keep;
        return total > cap ? cap : total;
    }

    /// <summary>
    /// Oyuncuya gelen hasarin tek birlesimi (inceleme 4, madde 3). statMult: istatistik carpani (PerkStat.IncomingDamageMult;
    /// 1'in alti azaltma, ustu kirilganlik). reductions: davranis ve jeton azaltmalari. Azaltmalar CombineReductions ile
    /// carpimsal birlesir ve "cap"e takilir; kirilganlik (statMult > 1) tavanin disinda carpan olarak kalir.
    /// </summary>
    public static float ResolveIncoming(float raw, float statMult, IList<float> reductions, float cap = MaxDamageReduction)
    {
        if (raw <= 0f) return 0f;
        float fragility = statMult > 1f ? statMult : 1f;
        float keep = statMult < 1f ? Math.Max(0f, statMult) : 1f;
        if (reductions != null)
            for (int i = 0; i < reductions.Count; i++)
            {
                float r = reductions[i];
                if (r <= 0f) continue;
                keep *= 1f - Math.Min(r, 1f);
            }
        float total = 1f - keep;
        if (total > cap) total = cap;
        return Math.Max(0f, raw * fragility * (1f - total));
    }

    /// <summary>Yuzde bonuslari toplanir ve tavana takilir (ornegin can calma, hiz).</summary>
    public static float SumCapped(IList<float> bonuses, float cap)
    {
        float s = 0f;
        if (bonuses != null) for (int i = 0; i < bonuses.Count; i++) s += bonuses[i];
        return s > cap ? cap : s;
    }

    /// <summary>Kontrol etkisi (sersemletme, cekim) boss/agir hedefte denge baskisina cevrilir.</summary>
    public static float ControlToBalance(float controlSeconds, float balancePerSecond)
    {
        return Math.Max(0f, controlSeconds) * Math.Max(0f, balancePerSecond);
    }
}

/// <summary>Tavanli havuz: toplam iyilestirme butcesi, enerji, Irade, rezerv gibi "sinirli birikim" isteyen her sey.</summary>
public sealed class BudgetPool
{
    public float Capacity { get; private set; }
    public float Value { get; private set; }

    public BudgetPool(float capacity, float start = 0f)
    {
        Capacity = Math.Max(0f, capacity);
        Value = Math.Max(0f, Math.Min(start, Capacity));
    }

    public bool IsFull { get { return Capacity > 0f && Value >= Capacity - 1e-5f; } }
    public float Fill01 { get { return Capacity <= 0f ? 0f : Value / Capacity; } }

    public void SetCapacity(float capacity)
    {
        Capacity = Math.Max(0f, capacity);
        if (Value > Capacity) Value = Capacity;
    }

    /// <summary>Ekler; donen deger gercekten eklenen miktardir.</summary>
    public float Add(float amount)
    {
        if (amount <= 0f) return 0f;
        float before = Value;
        Value = Math.Min(Capacity, Value + amount);
        return Value - before;
    }

    /// <summary>Harcar; donen deger gercekten harcanan miktardir.</summary>
    public float Take(float amount)
    {
        if (amount <= 0f) return 0f;
        float t = Math.Min(Value, amount);
        Value -= t;
        return t;
    }

    public bool TrySpend(float amount)
    {
        if (amount > Value + 1e-5f) return false;
        Value = Math.Max(0f, Value - amount);
        return true;
    }

    public void Clear() { Value = 0f; }
}

/// <summary>Zaman penceresinde tekrar siniri: "oda basina bir kez", "hedef basina bekleme", "N sn'de en cok K kez".</summary>
public sealed class RepeatLimiter
{
    private readonly Dictionary<long, float> lastTime = new Dictionary<long, float>();
    private readonly Dictionary<long, int> counts = new Dictionary<long, int>();

    /// <summary>key icin son tetiklemeden en az interval sn gectiyse true doner ve zamani yazar.</summary>
    public bool TryInterval(long key, float interval, float now)
    {
        float t;
        if (lastTime.TryGetValue(key, out t) && now - t < interval) return false;
        lastTime[key] = now;
        return true;
    }

    /// <summary>key icin toplam max tetikleme hakki (Reset'e kadar).</summary>
    public bool TryCount(long key, int max)
    {
        int n;
        counts.TryGetValue(key, out n);
        if (n >= max) return false;
        counts[key] = n + 1;
        return true;
    }

    public int CountOf(long key)
    {
        int n;
        counts.TryGetValue(key, out n);
        return n;
    }

    /// <summary>Oda/karsilasma degisiminde.</summary>
    public void Reset()
    {
        lastTime.Clear();
        counts.Clear();
    }
}

/// <summary>
/// Parry penceresinin blokla uzamasi (belge 7.7): TOPLAM acik kalma suresi tavanlidir (acilis + maxWindow). Uzatma
/// yalniz gercek bitis farki kadar zaman cizgisine yazilir; duzenli gelen bloklar tek pencereyi sonsuza dek acik tutamaz.
/// </summary>
public static class ParryWindowMath
{
    /// <summary>
    /// Bloktan sonra kalan pencere suresi. elapsed: acilistan beri gecen; remaining: kalan; baseWindow: acilistaki pencere;
    /// maxWindow: toplam tavan (baseWindow'dan kucukse baseWindow tavandir). Pencere hicbir zaman kisalmaz.
    /// </summary>
    public static float ExtendedRemaining(float elapsed, float remaining, float extension, float baseWindow, float maxWindow)
    {
        if (elapsed < 0f) elapsed = 0f;
        if (remaining < 0f) remaining = 0f;
        float cap = Math.Max(baseWindow, maxWindow);
        float end = elapsed + remaining;
        float newEnd = Math.Min(end + Math.Max(0f, extension), cap);
        if (newEnd <= end) return remaining;
        return Math.Max(remaining, newEnd - elapsed);
    }
}

/// <summary>Kademe degisiminin tek olgusu: bir dusus ya TierDown ya TierCrash'tir (ikisi birlikte yayimlanmaz).</summary>
public static class TierFacts
{
    /// <summary>Iki ya da daha fazla kademe birden dusus "cokus" (TierCrash); degisim yoksa None.</summary>
    public static CombatFactKind KindOf(int fromTier, int toTier)
    {
        int delta = toTier - fromTier;
        if (delta == 0) return CombatFactKind.None;
        if (delta > 0) return CombatFactKind.TierUp;
        return delta <= -2 ? CombatFactKind.TierCrash : CombatFactKind.TierDown;
    }

    /// <summary>
    /// Nedenine gore kademe olgusu (belge 4.3 "Hasarla Tempo kademesi kaybi"): dusus olgusu (TierDown/TierCrash, XP
    /// cezasi) YALNIZ hasar kaynakli dususte yayimlanir; dogal dusus, bilincli harcama, dusman etkisi, iska cezasi ve
    /// geri verme dusus olgusu uretmez. Yukselis olgusu (TierUp) yalniz gercek kazancla (Gain) yayimlanir; geri verme
    /// (takas iadesi) ve gelistirici ayari yukselis odulu uretmez. Olgu yoksa None.
    /// </summary>
    public static CombatFactKind KindFor(int fromTier, int toTier, TempoChangeCause cause)
    {
        CombatFactKind kind = KindOf(fromTier, toTier);
        if (kind == CombatFactKind.TierUp) return cause == TempoChangeCause.Gain ? kind : CombatFactKind.None;
        if (kind == CombatFactKind.TierDown || kind == CombatFactKind.TierCrash)
            return cause == TempoChangeCause.Damage ? kind : CombatFactKind.None;
        return CombatFactKind.None;
    }
}

/// <summary>Parry tepkisinin saf kurallari.</summary>
public static class ParryReactionRules
{
    /// <summary>Gard kirma yalniz kusursuz Parry'de ve gardi olan hedefte.</summary>
    public static bool BreaksGuard(bool isPerfect, bool targetHasGuard) { return isPerfect && targetHasGuard; }

    /// <summary>Tepki tehdit basina bir kez: yalniz ilk savunma cozumu ve yakin dovus (mermi saptirma degil).</summary>
    public static bool ShouldDispatch(bool firstResolution, bool isRanged, bool hasEnemy) { return firstResolution && !isRanged && hasEnemy; }
}

/// <summary>Merkezi tehdit siniflandirmasinin saf kurali (ThreatBridge.QualityOf okur).</summary>
public static class ThreatClassification
{
    /// <summary>
    /// Egitim kuklasi: verisi hasar vermeyen (damage 0) siradan dusman ya da adi "dummy" iceren veri (Enemy_Dummy:
    /// can 1000, hasar 0). Tehdit kalitesi None olur: Hub disinda da XP ve tehdit kosullu perk tetigi uretmez.
    /// Boss/mini boss hicbir zaman kukla sayilmaz.
    /// </summary>
    public static bool IsTrainingDummy(bool hasData, float dataDamage, string displayName, string assetName, bool isBossClass)
    {
        if (!hasData || isBossClass) return false;
        if (dataDamage <= 0f) return true;
        return HasDummyName(displayName) || HasDummyName(assetName);
    }

    private static bool HasDummyName(string s)
    {
        return !string.IsNullOrEmpty(s) && s.IndexOf("dummy", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}

/// <summary>Tempo degisiminin nedeni (kademe olgusu ve XP bunu okur).</summary>
public enum TempoChangeCause
{
    /// <summary>Nedeni belirtilmemis eski cagiran (dusus cezasiz, yukselis odulsuz).</summary>
    Other = 0,
    /// <summary>Savas kazanci (isabet, savunma, kit, perk).</summary>
    Gain = 1,
    /// <summary>Hasar almak (dogrulanabilir savas hatasi).</summary>
    Damage = 2,
    /// <summary>Dogal zamanla dusus.</summary>
    Decay = 3,
    /// <summary>Bilincli harcama (bitirici, yetenek).</summary>
    Spend = 4,
    /// <summary>Dusman etkisi (ritim soku, kalkan Tempo calmasi) ve iska/parry kacirma cezasi.</summary>
    Penalty = 5,
    /// <summary>Takas iadesi: islenmis kaybi geri verme.</summary>
    Restore = 6,
    /// <summary>Gelistirici ayari.</summary>
    Debug = 7,
}
