using System;
using System.Collections.Generic;

/// <summary>
/// Kirik Akor kitinin saf durum makinesi (K20; Unity'siz, harness'te sinanir): "beste" = son basarili Olcu kaliplarinin
/// TEKRARSIZ dizisi. Kurallar:
///  - Yeni bir kalip besteye eklenir. Besteda zaten olan bir kalip tekrar gelirse beste o kalibin onceki yerinden
///    "kirilir": onceki ve oncesindeki kaliplar duser, tekrar eden kalip sona eklenir (A B C A -> B C A; A A -> A).
///  - Beste uzunlugu ust sinirla tutulur (sinir asilinca en eski kalip duser); zaman penceresi gecerse beste kapanir.
///  - Kalip DEGISIMI = bir onceki kaliptan farkli kalip (ilk kalip degisim degildir).
///  - Dash Yemini: gercek bir kacinma bir sonraki tekrari kirmadan gecirir (bir kacinma = bir af).
/// </summary>
public sealed class KirikAkorBeste
{
    public struct Step
    {
        /// <summary>Kalip bir onceki kaliptan farkli (ilk kalip degil).</summary>
        public bool changed;
        /// <summary>Kalip bestede zaten vardi (beste kirildi ya da af kullanildi).</summary>
        public bool repeated;
        /// <summary>Tekrar, Dash Yemininin affiyla besteyi kirmadi.</summary>
        public bool forgiven;
        /// <summary>Adimdan sonra bestedeki farkli kalip sayisi.</summary>
        public int distinct;
    }

    private readonly List<string> played = new List<string>(8);

    public int Distinct => played.Count;
    public string LastPattern => played.Count > 0 ? played[played.Count - 1] : null;
    public float LastTime { get; private set; }
    /// <summary>Dash Yemininin bekleyen affi.</summary>
    public bool ForgivePending { get; private set; }

    public void Reset()
    {
        played.Clear();
        LastTime = 0f;
        ForgivePending = false;
    }

    public bool Expire(float now, float window)
    {
        if (played.Count == 0 || now - LastTime <= window) return false;
        Reset();
        return true;
    }

    public Step Register(string patternId, float now, float window, int cap)
    {
        var s = new Step();
        if (string.IsNullOrEmpty(patternId)) { s.distinct = played.Count; return s; }
        Expire(now, window);
        string last = LastPattern;
        s.changed = last != null && last != patternId;
        int at = played.IndexOf(patternId);
        if (at >= 0)
        {
            s.repeated = true;
            if (ForgivePending)
            {
                // Af: beste kirilmaz; tekrar eden kalip yalniz sona alinir (uzunluk ayni kalir).
                ForgivePending = false;
                s.forgiven = true;
                played.RemoveAt(at);
                played.Add(patternId);
            }
            else
            {
                played.RemoveRange(0, at + 1);
                played.Add(patternId);
            }
        }
        else
        {
            played.Add(patternId);
            int max = Math.Max(1, cap);
            while (played.Count > max) played.RemoveAt(0);
        }
        LastTime = now;
        s.distinct = played.Count;
        return s;
    }

    /// <summary>Dash Yemini: canli beste varken gercek kacinma penceresi uzatir ve bir af birakir. Degisiklik olduysa true.</summary>
    public bool DodgeGrace(float now, float window, float extend)
    {
        if (played.Count == 0 || now - LastTime > window) return false;
        // Pencere uzatmasi: son kalip zamani ileri alinir ama gelecege tasinmaz (sonsuz uzatma yok: en cok now).
        LastTime = Math.Min(now, LastTime + Math.Max(0f, extend));
        ForgivePending = true;
        return true;
    }

    public bool Contains(string patternId) { return played.Contains(patternId); }

    /// <summary>Saf hesap: vurgu isabetine eklenen ikincil hasar orani.</summary>
    public static float BonusShare(int distinct, float perDistinct)
    {
        return Math.Max(0, distinct) * Math.Max(0f, perDistinct);
    }

    /// <summary>Saf hesap: Kirik Beste kesik sayisi (taban + farkli kalip basina bir, ust sinirli).</summary>
    public static int AbilityCuts(int distinct, int baseCuts, int maxCuts)
    {
        int b = Math.Max(1, baseCuts);
        return Math.Max(b, Math.Min(Math.Max(b, maxCuts), b + Math.Max(0, distinct - 1)));
    }
}
