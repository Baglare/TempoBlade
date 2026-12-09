using System;
using System.Collections.Generic;

/// <summary>
/// Son Cinlama kitinin saf kurallari (K20; Unity'siz, harness dener).
///
/// Kusursuz An: Perfect Parry ya da kazanilan Clash o dusmani "cinlatir" (dusman basina bir isaret, sureli). Isaretin
/// kokunden FARKLI bir saldiri kokuyle o dusmana inen ilk gercek isabet karsilik isabetidir ve isareti tuketir. Baska
/// dusmana isabet isareti tuketmez (katana tek hedefe hassastir). Isaret sayisi sinirli (en eski duser).
///
/// Zamanin Disinda (Aclik): art arda karsilik isabetleri (aralari en cok mythicGap sn) zinciri buyutur; esikte guc acilir.
/// Hasar almak ya da bir savunma hatasi zinciri sifirlar. Zincir chainCap'te durur (sonsuz buyume yok).
/// </summary>
public sealed class SonCinlamaKitRules
{
    public struct Mark
    {
        public float until;
        public long root;
        public int hitsLeft;
    }

    public int markCap = 8;
    public float mythicGap = 4f;
    public int mythicChain = 3;
    public int chainCap = 9;
    public bool mythicLayer;

    private readonly Dictionary<int, Mark> marks = new Dictionary<int, Mark>();
    private readonly List<int> scratch = new List<int>();

    public int Chain { get; private set; }
    public float LastCounterTime { get; private set; } = float.NegativeInfinity;
    public int MarkCount => marks.Count;
    public bool MythicActive => mythicLayer && Chain >= Math.Max(1, mythicChain);

    public bool IsMarked(int enemyId, float now)
    {
        Mark m;
        return enemyId != 0 && marks.TryGetValue(enemyId, out m) && now <= m.until && m.hitsLeft > 0;
    }

    /// <summary>Dusmani cinlatir (var olan isareti yeniler). hits: isaretin yettigi karsilik isabeti (en az 1).</summary>
    public void MarkEnemy(int enemyId, long root, float now, float duration, int hits)
    {
        if (enemyId == 0 || duration <= 0f) return;
        if (!marks.ContainsKey(enemyId) && marks.Count >= Math.Max(1, markCap)) DropOldest();
        marks[enemyId] = new Mark { until = now + duration, root = root, hitsLeft = Math.Max(1, hits) };
    }

    private void DropOldest()
    {
        int oldest = 0;
        float best = float.PositiveInfinity;
        foreach (KeyValuePair<int, Mark> p in marks)
            if (p.Value.until < best) { best = p.Value.until; oldest = p.Key; }
        if (oldest != 0) marks.Remove(oldest);
    }

    /// <summary>
    /// Gercek isabet: dusman cinliyor ve isabet isaretin kokunden degilse karsilik isabetidir; isaret bir hak harcar,
    /// zincir ilerler, true doner.
    /// </summary>
    /// <summary>Bu isabet karsilik sayilir mi (durum degistirmez): isaret gecerli ve isareti acan kokten degil.</summary>
    public bool CanCounter(int enemyId, long hitRoot, float now)
    {
        Mark m;
        return IsMarked(enemyId, now) && marks.TryGetValue(enemyId, out m) && !(hitRoot != 0 && hitRoot == m.root);
    }

    /// <summary>Aclik su an gecerli mi (zincir suresi dolduysa Tick beklenmeden hayir).</summary>
    public bool MythicActiveAt(float now) { return MythicActive && now - LastCounterTime <= mythicGap; }

    public bool TryCounter(int enemyId, long hitRoot, float now)
    {
        Mark m;
        if (enemyId == 0 || !marks.TryGetValue(enemyId, out m)) return false;
        if (now > m.until) { marks.Remove(enemyId); return false; }
        if (m.hitsLeft <= 0) { marks.Remove(enemyId); return false; }
        if (hitRoot != 0 && hitRoot == m.root) return false;
        m.hitsLeft--;
        if (m.hitsLeft <= 0) marks.Remove(enemyId);
        else marks[enemyId] = m;

        if (now - LastCounterTime > mythicGap) Chain = 0;
        Chain = Math.Min(Chain + 1, Math.Max(mythicChain, chainCap));
        LastCounterTime = now;
        return true;
    }

    /// <summary>Hasar ya da savunma hatasi: zincir kopar (isaretler durur).</summary>
    public void BreakChain() { Chain = 0; }

    /// <summary>Zaman ilerletir; durum degistiyse true.</summary>
    public bool Tick(float now)
    {
        bool changed = false;
        if (marks.Count > 0)
        {
            scratch.Clear();
            foreach (KeyValuePair<int, Mark> p in marks)
                if (now > p.Value.until || p.Value.hitsLeft <= 0) scratch.Add(p.Key);
            for (int i = 0; i < scratch.Count; i++) marks.Remove(scratch[i]);
            changed = scratch.Count > 0;
        }
        if (Chain > 0 && now - LastCounterTime > mythicGap)
        {
            Chain = 0;
            changed = true;
        }
        return changed;
    }

    public void Reset()
    {
        marks.Clear();
        Chain = 0;
        LastCounterTime = float.NegativeInfinity;
    }
}
