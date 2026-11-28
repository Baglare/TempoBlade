/// <summary>
/// Yetim Celik "Akort" aritmetigi (saf C#, UnityEngine yok): oyuncunun isabet eden son iki saldirisi arasindaki
/// aralik referanstir; sonraki isabet ayni aralikta (tolerans icinde) gelirse "akortlu" sayilir ve zincir uzar.
/// Zaman her cagrida disaridan verilir (saniye).
/// </summary>
public sealed class RhythmTracker
{
    public const float NoTime = -1000f;

    /// <summary>Olculen aralik bu araliga sikistirilir.</summary>
    public float MinInterval = 0.25f;
    public float MaxInterval = 1.6f;

    private float lastLandTime = NoTime;
    private float referenceInterval;
    private float forcedUntil = NoTime;
    private int chain;

    public struct LandResult
    {
        /// <summary>Bu isabet akortlu mu.</summary>
        public bool inTune;
        /// <summary>Akort "Soz Kesmem" ile zorlandi.</summary>
        public bool forced;
        /// <summary>Isabetten sonraki zincir.</summary>
        public int chain;
        /// <summary>Isabetten onceki zincir sifirlandi (akortsuz isabet).</summary>
        public bool chainBroken;
        /// <summary>Olculen (sikistirilmis) aralik; ilk isabette 0.</summary>
        public float interval;
    }

    public int Chain => chain;
    public bool HasReference => referenceInterval > 0f;
    public float ReferenceInterval => referenceInterval;
    public float LastLandTime => lastLandTime;

    /// <summary>Verilen aralik referansin +-tolerans (oran) icinde mi.</summary>
    public static bool IsInTune(float interval, float reference, float tolerance)
    {
        if (reference <= 0f) return false;
        float diff = interval - reference;
        if (diff < 0f) diff = -diff;
        return diff <= tolerance * reference;
    }

    /// <summary>Saldirinin ILK isabeti (saldiri basina bir kez). Zinciri gunceller, referansi yeni aralik yapar.</summary>
    public LandResult RegisterLanded(float now, float tolerance)
    {
        bool forced = now <= forcedUntil;
        if (forced) forcedUntil = NoTime;

        var result = new LandResult { forced = forced };
        bool hadChain = chain > 0;

        if (lastLandTime <= NoTime + 1f)
        {
            // Ilk isabet: referans yok, yalniz zaman damgasi kurulur.
            lastLandTime = now;
            result.inTune = forced;
        }
        else
        {
            float raw = now - lastLandTime;
            lastLandTime = now;
            float interval = raw < MinInterval ? MinInterval : (raw > MaxInterval ? MaxInterval : raw);
            // Cok uzun bekleyis (azami aralik + tolerans) akort tutmaz: sikistirilmis degerin eski referansa denk gelmesi yaniltici olurdu.
            bool lapse = raw > MaxInterval * (1f + tolerance);
            bool tuned = forced || (!lapse && HasReference && IsInTune(interval, referenceInterval, tolerance));
            referenceInterval = interval;
            result.inTune = tuned;
            result.interval = interval;
        }

        chain = result.inTune ? chain + 1 : 0;
        result.chain = chain;
        result.chainBroken = !result.inTune && hadChain;
        return result;
    }

    /// <summary>Bos savurus: zincir sifirlanir (referans korunur). Zincir kirildiysa true.</summary>
    public bool RegisterMiss()
    {
        bool had = chain > 0;
        chain = 0;
        return had;
    }

    /// <summary>Son isabetten beri akort tutamayacak kadar sure gectiyse zinciri sifirlar; degistiyse true.</summary>
    public bool Expire(float now, float tolerance)
    {
        if (chain <= 0) return false;
        if (now <= forcedUntil) return false;
        if (now - lastLandTime <= MaxInterval * (1f + tolerance)) return false;
        chain = 0;
        return true;
    }

    /// <summary>Sonraki isabet window saniye icinde gelirse otomatik akortlu sayilir.</summary>
    public void ForceNextInTune(float now, float window)
    {
        forcedUntil = now + window;
    }

    public void Reset()
    {
        lastLandTime = NoTime;
        referenceInterval = 0f;
        forcedUntil = NoTime;
        chain = 0;
    }
}
