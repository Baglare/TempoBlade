using System;
using System.Collections.Generic;

/// <summary>Bir Clash sonucunun momentum defterine yazilisi (ClashMomentumLedger.RecordClash).</summary>
public struct ClashMomentumStep
{
    /// <summary>Carpismadan onceki momentum (sonucun etkilerini olcekleyen deger; oyuncu lehine pozitif).</summary>
    public float before;
    public float after;
    /// <summary>Kartopu freni uygulanmis gercek degisim.</summary>
    public float delta;
    /// <summary>
    /// Ayni rakiple oyuncunun gercekten yaptigi ardisik saldirilarla kurulan kaybedilmemis Clash sayisi (1 = ilk). Yenilgi 0.
    /// </summary>
    public int chain;
}

/// <summary>
/// V3 P5 rakibe ozgu Clash momentumu (tasarim 4.3; plan karari 2). Saf C#: UnityEngine yok, zaman disaridan verilir.
///  - Rakip basina tek isaretli sayi m (-cap..+cap, oyuncu lehine pozitif); bir rakibe karsi kazanilan baska rakibe tasinmaz.
///  - Ezici zafer +2, zafer +1, dengeli zayif tarafa 0.25, yenilgi -1, ezici yenilgi -2.
///  - Kartopu freni: lehine momentumu olan tarafin AYNI yondeki sonraki kazanci (|m|/cap) oraninda kuculur.
///  - decayDelay sn temassizliktan sonra sifira dogru decayPerSecond ile soner (Dash ile gercek ayrilma mucadeleyi sondurur).
///  - Oyuncunun o rakibe basarili Parry'si rakip lehine (negatif) momentumu parryReduce kadar sifira ceker.
///  - Rakip olunce (Forget) ve karsilasma sifirlaninca (Reset) temizlenir.
/// Zincir: ayni rakiple, oyuncunun YENI bir saldirisiyla (farkli kok) chainWindowSeconds icinde gelen kaybedilmemis Clash
/// zinciri surdurur; QTE ya da otomatik sekans yok (tasarim 4.3).
/// </summary>
public sealed class ClashMomentumLedger
{
    private struct Entry
    {
        public float value;
        public float lastContact;
        public float lastEval;
        public int chain;
        public long lastRoot;
        public float lastClashAt;
    }

    private readonly ClashMomentumRules rules;
    private readonly Dictionary<int, Entry> entries = new Dictionary<int, Entry>();
    private const int MaxEntries = 96;

    public ClashMomentumLedger(ClashMomentumRules rules)
    {
        this.rules = rules ?? new ClashMomentumRules();
    }

    public ClashMomentumRules Rules { get { return rules; } }
    private float Cap { get { return Math.Max(0.01f, rules.cap); } }
    public int Count { get { return entries.Count; } }

    /// <summary>Bu rakibe karsi simdiki momentum (sonme uygulanmis). Kayit yoksa 0.</summary>
    public float Value(int enemyId, float now)
    {
        if (enemyId == 0 || !entries.TryGetValue(enemyId, out Entry e)) return 0f;
        Advance(ref e, now);
        entries[enemyId] = e;
        return e.value;
    }

    /// <summary>Kazanan tarafin momentum orani 0..1 (|m|/cap) bu carpismada; isaret kazanana gore.</summary>
    public float Advantage01(float m) { return Math.Min(1f, Math.Abs(m) / Cap); }

    /// <summary>
    /// Sonuc etkisi carpani (denge hasari, geri savurma, sarsilma/ceza suresi): lehine momentumu olan taraf icin
    /// 1 + effectPerPoint * |m|, digerine 1. favourPlayer: etkiyi oyuncu mu uyguluyor (kazanan oyuncu) yoksa rakip mi.
    /// </summary>
    public float EffectScale(float m, bool favourPlayer)
    {
        float lead = favourPlayer ? m : -m;
        if (lead <= 0f) return 1f;
        return 1f + Math.Max(0f, rules.effectPerPoint) * Math.Min(lead, Cap);
    }

    /// <summary>Bandin ham momentum kazanci (oyuncu lehine pozitif). ratio: dengeli bantta zayif tarafi secer.</summary>
    public float RawGain(ClashBand band, float ratio, float current)
    {
        switch (band)
        {
            case ClashBand.Overwhelm: return rules.crushingGain;
            case ClashBand.Won: return rules.winGain;
            case ClashBand.Lost: return -rules.winGain;
            case ClashBand.Crushed: return -rules.crushingGain;
            default:
                // Dengeli: o carpismada (momentum dahil) gucu dusuk kalan taraf kucuk avantaj alir; tam esitlikte sifira dogru.
                if (ratio < 1f - 1e-4f) return rules.evenGain;
                if (ratio > 1f + 1e-4f) return -rules.evenGain;
                if (current > 0f) return -Math.Min(rules.evenGain, current);
                if (current < 0f) return Math.Min(rules.evenGain, -current);
                return 0f;
        }
    }

    /// <summary>Kartopu freni: lehine momentumu olan tarafin ayni yondeki kazanci (|m|/cap) oraninda kuculur.</summary>
    public float Braked(float gain, float current)
    {
        if (gain == 0f || current == 0f || Math.Sign(gain) != Math.Sign(current)) return gain;
        float k = 1f - Math.Min(1f, Math.Abs(current) / Cap);
        return gain * k;
    }

    /// <summary>
    /// Clash sonucunu yazar (sonuc, carpismadan ONCEKI momentumla cozuldukten sonra). playerRoot: oyuncunun canli saldirisinin
    /// koku (zincir yalniz yeni saldiriyla ilerler; 0 = saldiri bilinmiyor, zincir ilerlemez).
    /// </summary>
    public ClashMomentumStep RecordClash(int enemyId, ClashBand band, float ratio, long playerRoot, float now)
    {
        ClashMomentumStep step = new ClashMomentumStep();
        if (enemyId == 0) return step;
        if (!entries.TryGetValue(enemyId, out Entry e))
        {
            if (entries.Count >= MaxEntries) entries.Clear(); // yok edilmis rakip kayitlari birikmesin
            e = new Entry { lastEval = now, lastContact = now, lastClashAt = float.NegativeInfinity };
        }
        Advance(ref e, now);
        step.before = e.value;

        float gain = Braked(RawGain(band, ratio, e.value), e.value);
        float cap = Cap;
        float v = e.value + gain;
        e.value = v < -cap ? -cap : (v > cap ? cap : v);
        step.after = e.value;
        step.delta = e.value - step.before;

        if (ClashMath.IsLoss(band))
        {
            e.chain = 0;
        }
        else
        {
            bool newAttack = playerRoot != 0 && playerRoot != e.lastRoot;
            bool inWindow = now - e.lastClashAt <= Math.Max(0f, rules.chainWindowSeconds);
            if (e.chain > 0 && inWindow) { if (newAttack) e.chain++; }
            else e.chain = 1;
            e.lastClashAt = now;
            if (playerRoot != 0) e.lastRoot = playerRoot;
        }
        step.chain = e.chain;
        e.lastContact = now;
        e.lastEval = now;
        entries[enemyId] = e;
        return step;
    }

    /// <summary>Oyuncunun o rakibe basarili Parry'si: rakip lehine momentum sifira dogru azalir (oyuncu lehine olan degismez).</summary>
    public void OnPlayerParry(int enemyId, float now)
    {
        if (enemyId == 0 || !entries.TryGetValue(enemyId, out Entry e)) return;
        Advance(ref e, now);
        if (e.value < 0f) e.value = Math.Min(0f, e.value + Math.Max(0f, rules.parryReduce));
        entries[enemyId] = e;
    }

    /// <summary>Olgu aboneligi (CombatCore): Parry / Perfect Parry momentumu azaltir, oldurme rakibin kaydini siler.</summary>
    public void OnFact(CombatFact f)
    {
        if (f.enemyId == 0) return;
        switch (f.kind)
        {
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry:
                if (f.IsPrimary) OnPlayerParry(f.enemyId, f.time);
                break;
            case CombatFactKind.Kill:
            case CombatFactKind.Execution:
                Forget(f.enemyId);
                break;
        }
    }

    /// <summary>Rakip oldu / yok oldu.</summary>
    public void Forget(int enemyId) { entries.Remove(enemyId); }

    /// <summary>Yeni karsilasma.</summary>
    public void Reset() { entries.Clear(); }

    private void Advance(ref Entry e, float now)
    {
        float from = Math.Max(e.lastEval, e.lastContact + Math.Max(0f, rules.decayDelay));
        if (now > from && e.value != 0f)
        {
            float drop = (now - from) * Math.Max(0f, rules.decayPerSecond);
            e.value = e.value > 0f ? Math.Max(0f, e.value - drop) : Math.Min(0f, e.value + drop);
        }
        if (now > e.lastEval) e.lastEval = now;
    }
}
