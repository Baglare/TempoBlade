using System;
using System.Collections.Generic;

// F6 "Edge" ikinci dalga: Overdrive agacinin Taskin (O06-O10) ve Tahakkum (O22-O26) uzmanlasmalari saf kurallari.
// Unity tarafi: Perks/EdgePerks.Overflow.cs ve Perks/EdgePerks.Dominion.cs.

// ═══════════════════════════════ Taskin ═══════════════════════════════

/// <summary>
/// O06 Kirilan Sinir: taskin enerjisi (Hazne rezervi DEGIL; ayri sayac). Kurallar:
///  - Store: yalniz mesru fazla Tempo (birincil kazancin tavani asan kismi; ikincil kapsam cagiran tarafta elenir),
///    kazanc basina tavan, kapasite.
///  - Tick: son kazanctan "decayDelay" sonra yavas sizar; Tempo T3'un altindaysa hizli sizar (anlik silinmez).
///  - T4 surerken sizma yok (T4 kendi hizinda yakar).
/// </summary>
public sealed class OverflowMeter
{
    public float capacity = 50f;
    public float perGainCap = 12f;
    public float decayDelay = 2.5f;
    public float decayPerSecond = 5f;
    public float belowPeakDecayPerSecond = 20f;

    public float Value { get; private set; }
    private float lastGainAt = float.NegativeInfinity;

    public float Fill01 { get { return capacity > 0f ? Math.Min(1f, Value / capacity) : 0f; } }
    public bool IsFull { get { return capacity > 0f && Value >= capacity - 0.001f; } }

    public float Store(float overflow, float now)
    {
        if (overflow <= 0f || capacity <= 0f) return 0f;
        float add = Math.Min(Math.Min(overflow, perGainCap), capacity - Value);
        if (add <= 0f) return 0f;
        Value += add;
        lastGainAt = now;
        return add;
    }

    public void Tick(float dt, float now, bool atPeak, bool burning)
    {
        if (Value <= 0f || dt <= 0f || burning) return;
        float rate = !atPeak ? belowPeakDecayPerSecond : (now - lastGainAt >= decayDelay ? decayPerSecond : 0f);
        Value = Math.Max(0f, Value - rate * dt);
    }

    public float Drain(float amount)
    {
        float d = Math.Max(0f, Math.Min(amount, Value));
        Value -= d;
        return d;
    }

    public void Clear() { Value = 0f; lastGainAt = float.NegativeInfinity; }
}

/// <summary>
/// O07 Asiri Isinma ve O08 Catlayan Beden egrileri: taskin miktarina gore guc, kirilganlik, iyilesme ve denge carpanlari.
/// </summary>
public static class OverflowCurve
{
    public const float PowerPer10 = 0.06f, PowerMax = 0.3f;
    public const float FragilityPer10 = 0.07f, FragilityMax = 0.35f;
    public const float CrackAt = 25f, DeepCrackAt = 45f;
    public const float CrackHeal = 0.5f, CrackBalance = 1.35f, DeepCrackBalance = 1.5f;

    /// <summary>O07: dogrudan hasar carpani (en az 10 taskinda etkin).</summary>
    public static float PowerMult(float overflow) { return overflow < 10f ? 1f : 1f + Math.Min(PowerMax, PowerPer10 * overflow / 10f); }

    /// <summary>O07: alinan can hasari carpani (guc ile birlikte gelir).</summary>
    public static float FragilityMult(float overflow) { return overflow < 10f ? 1f : 1f + Math.Min(FragilityMax, FragilityPer10 * overflow / 10f); }

    /// <summary>O08: alinan iyilesme/yenilenme carpani.</summary>
    public static float HealMult(float overflow) { return overflow >= CrackAt ? CrackHeal : 1f; }

    /// <summary>O08: dogrudan isabetin denge hasari carpani.</summary>
    public static float BalanceMult(float overflow) { return overflow >= DeepCrackAt ? DeepCrackBalance : (overflow >= CrackAt ? CrackBalance : 1f); }
}

/// <summary>O09 Kontrollu Tahliye: en az "minOverflow" taskinla elle bosaltma; bekleme. Bosaltilan miktar doner.</summary>
public sealed class OverflowVent
{
    public float minOverflow = 15f;
    public float cooldown = 6f;
    private float readyAt = float.NegativeInfinity;

    public bool CanVent(float overflow, float now) { return overflow >= minOverflow && now >= readyAt; }

    public float TryVent(OverflowMeter meter, float now)
    {
        if (meter == null || !CanVent(meter.Value, now)) return 0f;
        readyAt = now + cooldown;
        return meter.Drain(meter.Value);
    }

    public void Reset() { readyAt = float.NegativeInfinity; }
}

/// <summary>
/// O10 Dorduncu Esik (T4): TempoManager'in 40/70/90 tablosunda yeni bir esik DEGIL; T3 ustunde gecici bir durum.
/// Giris: tam taskin + T3 + kilit bitmis (elle). Taskini "duration" icinde yakar; taskin biterse, sure dolarsa ya da
/// T3 kaybedilirse biter. Gercek bir isabet (hata) T4'u hemen bitirir ve Tempo'yu "tempoAfterMistake"e indirir.
/// Bittikten sonra "lockout" kadar yeniden girilmez. Saldiri hizi sinirli: hazirlik carpani en dusuk WindupMult (alt sinir
/// ActionSpec/PerkStatTable'da ayrica), toparlanma RecoveryMult (minRecovery01 korunur).
/// </summary>
public sealed class FourthThreshold
{
    public float duration = 7f;
    public float lockout = 25f;
    public float tempoAfterMistake = 55f;

    public const float DamageMult = 1.3f;
    public const float BalanceMult = 1.4f;
    public const float IncomingMult = 1.25f;
    public const float RecoveryMult = 0.8f;
    public const float WindupMult = 0.92f;
    public const float MoveMult = 1.08f;

    public bool Active { get; private set; }
    public bool EndedByMistake { get; private set; }
    private float until;
    private float lockedUntil = float.NegativeInfinity;

    public float LockedUntil { get { return lockedUntil; } }
    public bool Locked(float now) { return now < lockedUntil; }

    public bool CanEnter(bool overflowFull, bool atPeak, float now) { return !Active && overflowFull && atPeak && now >= lockedUntil; }

    public bool TryEnter(bool overflowFull, bool atPeak, float now)
    {
        if (!CanEnter(overflowFull, atPeak, now)) return false;
        Active = true;
        EndedByMistake = false;
        until = now + duration;
        return true;
    }

    /// <summary>Saniyede yakilacak taskin (kapasite / sure).</summary>
    public float BurnPerSecond(float capacity) { return duration > 0f ? capacity / duration : capacity; }

    /// <summary>Sure/taskin/kademe kontrolu. Bittiyse true (yeni bitti).</summary>
    public bool Tick(float now, float overflowLeft, bool atPeak)
    {
        if (!Active) return false;
        if (now >= until || overflowLeft <= 0.001f || !atPeak) { End(now, false); return true; }
        return false;
    }

    /// <summary>Gercek isabet: T4 suruyorsa biter (hata). Donus true ise Tempo cezasi uygulanmali.</summary>
    public bool OnRealHit(float now)
    {
        if (!Active) return false;
        End(now, true);
        return true;
    }

    /// <summary>Hata cezasi sonrasi Tempo (dusurur, hic yukseltmez).</summary>
    public float TempoAfterMistake(float tempo) { return Math.Min(tempo, tempoAfterMistake); }

    public void End(float now, bool mistake)
    {
        if (!Active) return;
        Active = false;
        EndedByMistake = mistake;
        lockedUntil = now + lockout;
    }

    public void Reset() { Active = false; EndedByMistake = false; lockedUntil = float.NegativeInfinity; }
}

// ═══════════════════════════════ Tahakkum ═══════════════════════════════

/// <summary>O22-O26 baski alani sayilari (kademe -> yaricap, yenilenme carpanlari).</summary>
public static class PressureRules
{
    public const float RadiusT1 = 3.5f, RadiusT2 = 5f, RadiusT3 = 6.5f, RadiusSovereign = 8f;
    public const float BalanceRegenT1 = 0.6f, BalanceRegenT2 = 0.45f, BalanceRegenT3 = 0.3f;
    public const float GuardRegenSovereign = 0.4f, GuardRegenSovereignElite = 0.7f, GuardRegenSovereignBoss = 0.8f;
    public const float HesitateT2 = 0.55f, HesitateT3 = 0.8f;

    /// <summary>O22: kademe 0'da alan yok. O26 suruyorsa genis yaricap.</summary>
    public static float Radius(int tier, bool sovereign)
    {
        if (tier <= 0) return 0f;
        if (sovereign && tier >= 3) return RadiusSovereign;
        return tier == 1 ? RadiusT1 : (tier == 2 ? RadiusT2 : RadiusT3);
    }

    /// <summary>O23: alandaki dusmanin denge yenilenme carpani. Boss/mini boss etkinin yarisi; elit 3/4.</summary>
    public static float BalanceRegen(int tier, bool elite, bool boss)
    {
        if (tier <= 0) return 1f;
        float m = tier == 1 ? BalanceRegenT1 : (tier == 2 ? BalanceRegenT2 : BalanceRegenT3);
        float strength = boss ? 0.5f : (elite ? 0.75f : 1f);
        return 1f - (1f - m) * strength;
    }

    /// <summary>O26: gard yenilenme carpani (yalniz Hukumranlik suruyorken).</summary>
    public static float GuardRegen(bool sovereign, bool elite, bool boss)
    {
        if (!sovereign) return 1f;
        return boss ? GuardRegenSovereignBoss : (elite ? GuardRegenSovereignElite : GuardRegenSovereign);
    }

    /// <summary>O24: tereddut suresi (yalniz T2+).</summary>
    public static float Hesitation(int tier) { return tier >= 3 ? HesitateT3 : (tier == 2 ? HesitateT2 : 0f); }

    public static bool Inside(float dx, float dy, float radius) { return radius > 0f && dx * dx + dy * dy <= radius * radius; }
}

/// <summary>O24 hedef basina tereddut bekleme suresi (ayni dusman surekli bekletilmez).</summary>
public sealed class HesitationGate
{
    public float cooldown = 7f;
    private readonly Dictionary<int, float> readyAt = new Dictionary<int, float>();

    public bool Ready(int enemyId, float now)
    {
        float t;
        return enemyId != 0 && (!readyAt.TryGetValue(enemyId, out t) || now >= t);
    }

    /// <summary>Tereddut uygulandi: bekleme baslar.</summary>
    public void Used(int enemyId, float now)
    {
        if (enemyId == 0) return;
        if (readyAt.Count > 64) readyAt.Clear();
        readyAt[enemyId] = now + cooldown;
    }

    public void Reset() { readyAt.Clear(); }
}

/// <summary>
/// O25 Yayilan Otorite: BIRINCIL gard kirma yakindakilere baski yayar. Zincir yok: yayilim kaynagi (kirilan kok) basina
/// bir kez; yayilimin kendisi (ikincil) asla yeni yayilim acmaz; yayilimlar arasi "cooldown".
/// </summary>
public sealed class SpreadGate
{
    public float cooldown = 3.5f;
    private readonly HashSet<long> roots = new HashSet<long>();
    private readonly Queue<long> order = new Queue<long>();
    private float readyAt = float.NegativeInfinity;

    public bool TrySpread(long breakRoot, bool primaryBreak, float now)
    {
        if (!primaryBreak || breakRoot == 0 || now < readyAt || roots.Contains(breakRoot)) return false;
        roots.Add(breakRoot);
        order.Enqueue(breakRoot);
        while (order.Count > 64) roots.Remove(order.Dequeue());
        readyAt = now + cooldown;
        return true;
    }

    public void Reset() { roots.Clear(); order.Clear(); readyAt = float.NegativeInfinity; }
}

/// <summary>Bir dusmana yayilan sureli baski izi (O25): yenilenme yavaslar; izin kendisi yayilmaz.</summary>
public sealed class PressureMarks
{
    public float seconds = 4f;
    public float regenMult = 0.5f;
    private readonly Dictionary<int, float> until = new Dictionary<int, float>();

    public void Mark(int enemyId, float now)
    {
        if (enemyId == 0) return;
        if (until.Count > 64) until.Clear();
        until[enemyId] = now + seconds;
    }

    public bool Marked(int enemyId, float now)
    {
        float t;
        return until.TryGetValue(enemyId, out t) && now < t;
    }

    public float RegenMult(int enemyId, float now) { return Marked(enemyId, now) ? regenMult : 1f; }

    public void Reset() { until.Clear(); }
}

/// <summary>
/// O26 Hukumranlik: T3 kesintisiz "ramp" sn surdurulunce etkin; T3 kaybedilince hemen biter ve rampa yeniden baslar.
/// Direktorun ayni anda saldiran sayisini bir azaltir (direktor en az 1'de tutar; boss muaf).
/// </summary>
public sealed class SovereignRamp
{
    public float ramp = 3f;
    public int attackerReduction = 1;
    private float peakSince = float.NegativeInfinity;
    private bool atPeak;

    public bool Active { get; private set; }

    public void Tick(bool peak, float now)
    {
        if (!peak) { atPeak = false; Active = false; return; }
        if (!atPeak) { atPeak = true; peakSince = now; }
        Active = now - peakSince >= ramp;
    }

    /// <summary>Direktore istenen azaltma; en az 1 saldirgan direktor tarafinda korunur.</summary>
    public int AttackerReduction { get { return Active ? attackerReduction : 0; } }

    public static int ApplyReduction(int maxAttackers, int reduction) { return Math.Max(1, maxAttackers - Math.Max(0, reduction)); }

    public void Reset() { atPeak = false; Active = false; peakSince = float.NegativeInfinity; }
}
