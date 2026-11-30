using System;
using System.Collections.Generic;

/// <summary>
/// Butun bekleme sureleri tek yerde (belge 12.1 "Cooldown Manager").
/// Kurallar: indirim ve iade bir bekleme suresini baslangic suresinin minCooldown01 oraninin altina indiremez;
/// tek bir bekleme suresine en cok maxRefundsPerCooldown kez iade uygulanir. Boylece hicbir perk birlesimi
/// sinirsiz Dash / Parry uretemez. Zaman disaridan verilir (olcekli oyun zamani): yavas cekim bekleme kazandirmaz.
/// </summary>
public sealed class CooldownLedger
{
    private sealed class Entry
    {
        public float startedAt;
        public float duration;      // baslangictaki sure
        public float readyAt;
        public int refunds;
        /// <summary>V3 P9: ceza beklemesi (bosa / yanlis yon savunma): indirim ve iade islemez.</summary>
        public bool locked;
    }

    private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
    private readonly ActionRules rules;

    public CooldownLedger(ActionRules rules)
    {
        this.rules = rules ?? new ActionRules();
    }

    public static string KeyOf(ActionKind kind) { return kind.ToString(); }

    /// <summary>Beklemeyi baslatir (uzerine yazar). Sure 0 ya da negatifse bekleme temizlenir.</summary>
    public void Start(string key, float seconds, float now)
    {
        Start(key, seconds, now, true);
    }

    /// <summary>
    /// refundable false: V3 P9 ceza beklemesi (tasarim 4.1 bosa / yanlis yon savunmanin uzun beklemesi). Perk indirimi,
    /// iadesi ve Refresh bu beklemeyi kisaltamaz (basarisizlik basari olmaz; Ek A P03, D01).
    /// </summary>
    public void Start(string key, float seconds, float now, bool refundable)
    {
        if (seconds <= 0f) { entries.Remove(key); return; }
        Entry e;
        if (!entries.TryGetValue(key, out e)) { e = new Entry(); entries[key] = e; }
        e.startedAt = now;
        e.duration = seconds;
        e.readyAt = now + seconds;
        e.refunds = 0;
        e.locked = !refundable;
    }

    /// <summary>Bekleme iade alamayan ceza beklemesi mi (bekleme yoksa false).</summary>
    public bool IsPenalty(string key, float now)
    {
        Entry e;
        return entries.TryGetValue(key, out e) && e.locked && e.readyAt > now;
    }

    public float Remaining(string key, float now)
    {
        Entry e;
        if (!entries.TryGetValue(key, out e)) return 0f;
        float r = e.readyAt - now;
        return r > 0f ? r : 0f;
    }

    public bool IsReady(string key, float now) { return Remaining(key, now) <= 0f; }

    /// <summary>Kalan surenin baslangic suresine orani (0 = hazir, 1 = yeni basladi); arayuz icin.</summary>
    public float Remaining01(string key, float now)
    {
        Entry e;
        if (!entries.TryGetValue(key, out e) || e.duration <= 0f) return 0f;
        float r = (e.readyAt - now) / e.duration;
        return r < 0f ? 0f : (r > 1f ? 1f : r);
    }

    /// <summary>
    /// Beklemeyi kisaltir. Donen deger gercekten kisaltilan suredir (alt sinir ya da iade siniri yuzunden 0 olabilir).
    /// </summary>
    public float Reduce(string key, float seconds, float now)
    {
        Entry e;
        if (seconds <= 0f || !entries.TryGetValue(key, out e)) return 0f;
        if (e.readyAt <= now) return 0f;
        if (e.locked) return 0f;
        if (e.refunds >= rules.maxRefundsPerCooldown) return 0f;

        float earliest = e.startedAt + e.duration * rules.minCooldown01;
        if (earliest < now) earliest = now;
        float target = e.readyAt - seconds;
        if (target < earliest) target = earliest;
        float applied = e.readyAt - target;
        if (applied <= 0f) return 0f;
        e.readyAt = target;
        e.refunds++;
        return applied;
    }

    /// <summary>"Yenile" isteyen perk'ler icin: alt sinira kadar kisaltir (tam sifirlama yoktur).</summary>
    public float Refresh(string key, float now)
    {
        return Reduce(key, float.MaxValue / 4f, now);
    }

    /// <summary>Kalan surenin oraniyla kisaltma (ornegin "bekleme suresinin %30'unu geri ver").</summary>
    public float ReduceFraction(string key, float fractionOfDuration, float now)
    {
        Entry e;
        if (!entries.TryGetValue(key, out e)) return 0f;
        return Reduce(key, e.duration * Math.Max(0f, fractionOfDuration), now);
    }

    public void Clear() { entries.Clear(); }
}
