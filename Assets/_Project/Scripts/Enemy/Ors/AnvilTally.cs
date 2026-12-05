using System;
using System.Collections.Generic;

/// <summary>
/// Ors Parcasi (mini boss, Docs/design/yazi-masasi-2.md 3.1; kullanici onayli 2026-12-05): kendisine inen ardisik
/// isabetleri sayar ve AYNI SAYIDA cekic darbesini oyuncunun vurdugu RITIMLE geri verir. Saf C# (harness):
///  - Sayac en cok 6. Kombo bitince ya da idleClose (1 sn) vurus gelmezse kapanir; kapanan sayac bir darbe plani olur.
///  - Darbe araliklari isabet araliklarindan: i. darbenin hazirligi = (i. isabet - onceki isabet) - onceki darbenin kuyrugu
///    (etkin + toparlanma). Adil uyari alt siniri (CombatRules.FairWindup; disaridan verilir) hic asilmaz: oyuncu
///    sinirdan hizli vurduysa ritim sinira yavaslar.
///  - Agir isabet agir darbe doner: yavas (heavyMinWindup) ve daha cok hasar, ama Parry'lenebilir.
///  - Faz 2: plana +1 darbe (en cok 7), hep sonda ve kizil (Parry'lenemez, kacilir).
///  - Butun Parry'lenebilir darbeler Kusursuz Parry'lenir ve kizil darbe oyuncuya inmezse Ors sendeler; bir sonraki
///    kombonun ilk iki isabeti sayilmaz (IgnoreNext).
///  - Yoldas (3C, veri hazir): her isabet kaynagini tasir; geri verilen darbenin hedefi SON vuranin kaynagidir.
/// Plan kapanirken siradaki isabetler yeni sayaca yazilir; yeni sayac yalniz bekleyen plan bitince kapanabilir.
/// </summary>
public sealed class AnvilTally
{
    public struct Hit
    {
        public float time;
        public bool heavy;
        /// <summary>Vuranin varlik kimligi (oyuncu, yoldas). Geri verilen zincirin hedefi son isabetin kaynagi.</summary>
        public int source;
    }

    public struct Blow
    {
        /// <summary>Hazirlik (uyari) suresi, adil tabanin ustunde.</summary>
        public float windup;
        /// <summary>Agir isabetin karsiligi: yavas, daha cok hasar, Parry'lenebilir.</summary>
        public bool heavy;
        /// <summary>Faz 2 fazlaligi: kizil, Parry'lenemez.</summary>
        public bool crimson;
        public float damageMultiplier;
        /// <summary>Bu darbenin kaydedilen isabetle arasindaki sure (ritim; ilk darbede 0).</summary>
        public float recordedGap;
    }

    [Serializable]
    public sealed class Timing
    {
        public float idleClose = 1f;
        /// <summary>Ilk darbenin hazirligi (isabet araligi yok): hafif / agir.</summary>
        public float firstLight = 0.55f, firstHeavy = 0.9f;
        /// <summary>Agir darbenin hazirlik tabani (oyuncunun yavas, agir tek vurusu yavas doner).</summary>
        public float heavyMinWindup = 0.75f;
        /// <summary>Kizil fazlaligin hazirligi (kacmaya yetecek kadar okunur).</summary>
        public float crimsonWindup = 0.6f;
        /// <summary>Bir zincir adiminin etkin + toparlanma suresi (EnemyMoveLibrary anvil adimlari ile ayni).</summary>
        public float stepTail = 0.24f;
        public float maxWindup = 1.2f;
        public float lightDamage = 1f, heavyDamage = 1.5f, crimsonDamage = 1.3f;
        /// <summary>Sendelemeden sonra sayilmayan isabet sayisi.</summary>
        public int ignoreAfterStagger = 2;
    }

    public const int MaxCount = 6;
    public const int MaxCountPhase2 = 7;

    private readonly List<Hit> hits = new List<Hit>(MaxCount + 2);
    private readonly List<Blow> plan = new List<Blow>(MaxCountPhase2);
    private readonly Timing timing;
    private float lastHitAt = float.NegativeInfinity;
    private int ignoreNext;

    public AnvilTally(Timing timing = null)
    {
        this.timing = timing ?? new Timing();
    }

    public Timing Rules => timing;
    /// <summary>Su an biriken (henuz kapanmamis) isabet sayisi.</summary>
    public int Count => hits.Count;
    public IReadOnlyList<Hit> Hits => hits;
    /// <summary>Kapanmis, geri verilmeyi bekleyen ya da surmekte olan darbe plani.</summary>
    public IReadOnlyList<Blow> Plan => plan;
    public bool HasPlan => plan.Count > 0;
    /// <summary>Planin hedefi: son isabetin kaynagi (kapanista sabitlenir).</summary>
    public int PlanTarget { get; private set; }
    public int IgnoreRemaining => ignoreNext;
    /// <summary>Toplam sayilmayan isabet (sendeleme sonrasi ve sinir ustu; olcum).</summary>
    public int Uncounted { get; private set; }
    public int LastSource => hits.Count > 0 ? hits[hits.Count - 1].source : 0;

    /// <summary>Isabet: sayildiysa true. Sendeleme sonrasi ilk isabetler ve 6'dan sonrasi sayilmaz (zaman yine yenilenir).</summary>
    public bool Note(float now, bool heavy, int source)
    {
        lastHitAt = now;
        if (ignoreNext > 0)
        {
            ignoreNext--;
            Uncounted++;
            return false;
        }
        if (hits.Count >= MaxCount)
        {
            Uncounted++;
            return false;
        }
        hits.Add(new Hit { time = now, heavy = heavy, source = source });
        return true;
    }

    /// <summary>Sayac kapanmali mi: isabet var, bekleyen plan yok ve son vurustan beri idleClose gecti.</summary>
    public bool ShouldClose(float now)
    {
        return hits.Count > 0 && plan.Count == 0 && now - lastHitAt >= timing.idleClose - 1e-5f;
    }

    /// <summary>Kombo bitti (oyuncunun kombo sayaci sifirlandi): bekleyen plan yoksa sayac hemen kapanir.</summary>
    public bool ComboEnded(float now, bool phase2, float minWindup, float minHeavyWindup)
    {
        if (hits.Count == 0 || plan.Count > 0) return false;
        Close(phase2, minWindup, minHeavyWindup);
        return true;
    }

    /// <summary>
    /// Sayaci kapatir ve darbe planini kurar (isabetler temizlenir). minWindup / minHeavyWindup: adil uyari tabani
    /// (CombatRules.Asset). Donus: plan darbe sayisi.
    /// </summary>
    public int Close(bool phase2, float minWindup, float minHeavyWindup)
    {
        plan.Clear();
        if (hits.Count == 0) return 0;
        PlanTarget = hits[hits.Count - 1].source;
        BuildPlan(hits, phase2, timing, minWindup, minHeavyWindup, plan);
        hits.Clear();
        return plan.Count;
    }

    /// <summary>Plan oynandi ya da kesildi: siradaki sayac artik kapanabilir.</summary>
    public void ClearPlan()
    {
        plan.Clear();
        PlanTarget = 0;
    }

    /// <summary>Sendeleme: bir sonraki kombonun ilk iki isabeti sayilmaz.</summary>
    public void Stagger()
    {
        ignoreNext = Math.Max(ignoreNext, timing.ignoreAfterStagger);
    }

    /// <summary>Kosu/oda temizligi (faz gecisinde biriken sayac korunur; yalniz olumde ya da test icin).</summary>
    public void Reset()
    {
        hits.Clear();
        plan.Clear();
        ignoreNext = 0;
        Uncounted = 0;
        PlanTarget = 0;
        lastHitAt = float.NegativeInfinity;
    }

    /// <summary>Saf plan kurucu (harness): isabetlerden darbe listesi.</summary>
    public static void BuildPlan(IList<Hit> recorded, bool phase2, Timing t, float minWindup, float minHeavyWindup, List<Blow> into)
    {
        into.Clear();
        int n = Math.Min(recorded.Count, MaxCount);
        for (int i = 0; i < n; i++)
        {
            Hit h = recorded[i];
            float gap = i == 0 ? 0f : Math.Max(0f, h.time - recorded[i - 1].time);
            float w;
            if (i == 0) w = h.heavy ? t.firstHeavy : t.firstLight;
            else w = gap - t.stepTail;
            if (h.heavy) w = Math.Max(w, t.heavyMinWindup);
            w = Math.Min(Math.Max(w, h.heavy ? Math.Max(minWindup, minHeavyWindup) : minWindup), Math.Max(t.maxWindup, t.heavyMinWindup));
            into.Add(new Blow
            {
                windup = w, heavy = h.heavy, crimson = false, recordedGap = gap,
                damageMultiplier = h.heavy ? t.heavyDamage : t.lightDamage
            });
        }
        if (phase2 && n > 0 && into.Count < MaxCountPhase2)
        {
            into.Add(new Blow
            {
                windup = Math.Max(t.crimsonWindup, minHeavyWindup), heavy = false, crimson = true, recordedGap = 0f,
                damageMultiplier = t.crimsonDamage
            });
        }
    }

    /// <summary>
    /// Zincir sonucu: butun Parry'lenebilir darbeler Kusursuz Parry'lendiyse ve kizil darbe oyuncuya inmediyse sendeler.
    /// Hic Parry'lenebilir darbe yoksa sendelemez.
    /// </summary>
    public static bool StaggersAfter(int parryableBlows, int perfectParries, bool crimsonLanded)
    {
        return parryableBlows > 0 && perfectParries >= parryableBlows && !crimsonLanded;
    }

    /// <summary>
    /// Kalp atisi deseni (okunurluk): biriken isabetlerin araliklari, kalbin donguyle caldigi ritim. Bos sayacta bos.
    /// Ilk atis 0'da; sonraki atislar isabet araliklarinda (en az minBeatGap, gorulebilsin diye).
    /// </summary>
    public static void BeatPattern(IReadOnlyList<Hit> recorded, float minBeatGap, List<float> into)
    {
        into.Clear();
        float t = 0f;
        for (int i = 0; i < recorded.Count && i < MaxCount; i++)
        {
            if (i > 0) t += Math.Max(minBeatGap, recorded[i].time - recorded[i - 1].time);
            into.Add(t);
        }
    }
}
