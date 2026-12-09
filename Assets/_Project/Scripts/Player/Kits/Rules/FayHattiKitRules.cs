using System;

/// <summary>
/// Fay Hatti kitinin saf durum makinesi (K20; Unity'siz, harness'te sinanir). Tek bir "fay" tutulur: oyuncunun ardisik
/// gercek isabetlerle baski biriktirdigi TEK rakip. Kurallar:
///  - Baski saldiri basina en cok bir kez artar (ayni saldirinin sonraki vuruslari ve MultiHit tikleri sayilmaz).
///  - Uzun ara (pencere) baskiyi siler; iska ve fay hedefini vurmayan saldiri faya son verir (cagiran karar verir).
///  - Baski ust siniri vardir; Ses'in "agir vurus hazirligi" yalniz kurulan saldiridan SONRAKI bir saldiriyla harcanir.
/// </summary>
public sealed class FayHattiFault
{
    public struct HitResult
    {
        /// <summary>Bu vurus baskiyi artirdi (fay hedefi, saldirinin ilk sayilan vurusu).</summary>
        public bool counted;
        /// <summary>Fay bu vurusla yeni hedefte kuruldu.</summary>
        public bool newTarget;
        public int pressureBefore;
        public int pressureAfter;
    }

    private int lastAttackId = int.MinValue;
    private int armAttackId = int.MinValue;

    /// <summary>Fay hedefinin kimligi (0 = fay yok).</summary>
    public int TargetId { get; private set; }
    public int Pressure { get; private set; }
    /// <summary>Baskinin son arttigi an.</summary>
    public float LastTime { get; private set; }
    /// <summary>Ses: bir sonraki agir isabet icin hazirlik.</summary>
    public bool HeavyArmed { get; private set; }
    /// <summary>Fay hedefini bu saldiri vurdu mu (saldiri kimligi bazinda).</summary>
    public bool HitThisAttack(int attackId) { return TargetId != 0 && lastAttackId == attackId; }

    public void Reset()
    {
        TargetId = 0;
        Pressure = 0;
        LastTime = 0f;
        HeavyArmed = false;
        lastAttackId = int.MinValue;
        armAttackId = int.MinValue;
    }

    /// <summary>Uzun ara: son artistan bu yana pencere gectiyse fay kapanir. Degisiklik olduysa true.</summary>
    public bool Expire(float now, float window)
    {
        if (TargetId == 0 || now - LastTime <= window) return false;
        Reset();
        return true;
    }

    /// <summary>
    /// Gercek isabet. Fay yoksa bu hedefte kurulur (baski = gain). Fay baska hedefteyse bu vurus baski vermez (ayni
    /// saldiri fay hedefini de vurduysa zincir surer; vurmadiysa cagiran saldiri sonunda Retarget eder).
    /// </summary>
    public HitResult RegisterHit(int targetId, int attackId, float now, float window, int maxPressure, int gain)
    {
        var r = new HitResult();
        if (targetId == 0) return r;
        Expire(now, window);
        r.pressureBefore = Pressure;
        r.pressureAfter = Pressure;
        if (TargetId == 0)
        {
            TargetId = targetId;
            Pressure = 0;
            r.newTarget = true;
        }
        if (targetId != TargetId || attackId == lastAttackId) return r;

        lastAttackId = attackId;
        Pressure = Math.Min(Math.Max(1, maxPressure), Pressure + Math.Max(1, gain));
        LastTime = now;
        r.counted = true;
        r.pressureAfter = Pressure;
        return r;
    }

    /// <summary>Saldiri fay hedefini vurmadan baska rakibi vurdu: fay o rakibe gecer, baski yeniden baslar.</summary>
    public void Retarget(int targetId, int attackId, float now)
    {
        Reset();
        if (targetId == 0) return;
        TargetId = targetId;
        Pressure = 1;
        LastTime = now;
        lastAttackId = attackId;
    }

    /// <summary>Parry Yemini: fay hedefinin saldirisini karsilamak baskiyi korur ve artirir (pencere icinde).</summary>
    public bool AddDefensePressure(int enemyId, float now, float window, int maxPressure, int gain)
    {
        if (TargetId == 0 || now - LastTime > window) return false;
        if (enemyId != 0 && enemyId != TargetId) return false;
        Pressure = Math.Min(Math.Max(1, maxPressure), Pressure + Math.Max(1, gain));
        LastTime = now;
        return true;
    }

    /// <summary>Ses: hazirligi kurar (bu saldiri harcayamaz).</summary>
    public void ArmHeavy(int attackId)
    {
        if (HeavyArmed) return;
        HeavyArmed = true;
        armAttackId = attackId;
    }

    public void DisarmHeavy()
    {
        HeavyArmed = false;
        armAttackId = int.MinValue;
    }

    /// <summary>Ses: hazirlik kuran saldiridan sonraki bir agir isabet hazirligi harcar.</summary>
    public bool TryConsumeHeavy(int attackId)
    {
        if (!HeavyArmed || attackId == armAttackId) return false;
        DisarmHeavy();
        return true;
    }

    /// <summary>Fay Kirilmasi: biriken baskiyi bosaltir (fay kapanir), bosaltilan baskiyi dondurur.</summary>
    public int Release()
    {
        int p = Pressure;
        Reset();
        return p;
    }

    /// <summary>Saf hesap: baskiya gore ek ikincil hasar orani (baski oncesi degerle; ilk vurus bonus almaz).</summary>
    public static float BonusShare(int pressureBefore, float perPressure)
    {
        return Math.Max(0, pressureBefore) * Math.Max(0f, perPressure);
    }
}
