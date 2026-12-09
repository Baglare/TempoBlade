using System;

/// <summary>Hukmu tasiyan saldirinin savurusu bitince ne oldu.</summary>
public enum DikilitasVerdictSwing
{
    /// <summary>Bu saldiri hukmu tasimiyordu.</summary>
    None,
    /// <summary>Hukum gercek isabetle harcandi.</summary>
    Consumed,
    /// <summary>Hukumlu saldiri iskaladi: hukum yandi (agir taahhudun bedeli).</summary>
    Lost,
    /// <summary>Iskaladi ama Boyun Egmez hukmu bir kez kurtardi; sonraki saldiri tasir.</summary>
    Spared,
}

/// <summary>
/// Dikilitas "Hukum" durumu (saf, Unity'siz). Kazanilan Clash hukmu kurar; o anda suren saldiridan SONRA baslayan ilk
/// saldiri hukmu tasir (Clash'in kendi savurusu tasimaz). Tasiyan saldiri isabet ederse hukum harcanir, iskalarsa yanar.
/// Yeni hukum eskisinin yerine gecer (birikmez: sonsuz zincir yok). Pencere dolunca baglanmamis hukum duser.
/// </summary>
public sealed class DikilitasVerdict
{
    public bool Armed { get; private set; }
    /// <summary>Hukmu tasiyan saldirinin kimligi; yoksa -1.</summary>
    public int BoundAttackId { get; private set; } = -1;
    public bool Bound => BoundAttackId >= 0;
    /// <summary>Hukmun gucu (1 = kazanilan Clash; ezici zafer daha yuksek, Ferman daha dusuk).</summary>
    public float Power { get; private set; }
    /// <summary>Bu saldiri kimliginden SONRAKI saldiri tasir.</summary>
    public int ArmedAfterAttack { get; private set; } = -1;
    public float ExpireAt { get; private set; }
    /// <summary>Bu hukum Boyun Egmez ile bir kez kurtarildi mi.</summary>
    public bool Spared { get; private set; }

    /// <summary>Hukmun bir saldiriya baglandigi an.</summary>
    public float BoundAt { get; private set; }

    public void Arm(int lastStartedAttackId, float power, float now, float window)
    {
        Armed = true;
        BoundAttackId = -1;
        ArmedAfterAttack = lastStartedAttackId;
        Power = Math.Max(0f, power);
        ExpireAt = now + Math.Max(0f, window);
        Spared = false;
    }

    /// <summary>
    /// Yeni hukum teklifi. Bir saldiri hukmu tasirken (bagli) teklif reddedilir: ayni saldirinin isabet olgulari
    /// (Ferman'in kalip olgusu gibi) kendi tasidigi hukmu silmesin. Daha guclu bekleyen hukmun yerine zayifi gecmez.
    /// </summary>
    public bool Offer(int lastStartedAttackId, float power, float now, float window)
    {
        if (power <= 0f) return false;
        if (Armed && !Bound && now > ExpireAt) Clear(); // suresi dolmus hukum, yeni gecerli hukmu engellemez
        if (Armed && (Bound || Power > power)) return false;
        Arm(lastStartedAttackId, power, now, window);
        return true;
    }

    /// <summary>Yeni saldiri basladi. Hukmu tasiyacaksa true.</summary>
    public bool OnAttackStarted(int attackId, float now)
    {
        if (!Armed || Bound) return false;
        if (now > ExpireAt) { Clear(); return false; }
        if (attackId <= ArmedAfterAttack) return false;
        BoundAttackId = attackId;
        BoundAt = now;
        return true;
    }

    public bool AppliesTo(int attackId) => Armed && Bound && attackId == BoundAttackId;

    /// <summary>Savurus bitti. canSpare: Boyun Egmez acik (iska bir kez affedilir; pencere yenilenir).</summary>
    public DikilitasVerdictSwing OnSwingFinished(int attackId, bool anyHit, bool canSpare, float now, float window)
    {
        if (!AppliesTo(attackId)) return DikilitasVerdictSwing.None;
        if (anyHit) { Clear(); return DikilitasVerdictSwing.Consumed; }
        if (canSpare && !Spared)
        {
            Spared = true;
            BoundAttackId = -1;
            ArmedAfterAttack = attackId;
            ExpireAt = now + Math.Max(0f, window);
            return DikilitasVerdictSwing.Spared;
        }
        Clear();
        return DikilitasVerdictSwing.Lost;
    }

    /// <summary>Hukum aktif yetenege harcandi (bagli ya da bekleyen).</summary>
    public float Take()
    {
        float p = Armed ? Power : 0f;
        Clear();
        return p;
    }

    /// <summary>
    /// Baglanmamis hukmun penceresi doldu mu; bagli hukmun savurus sonu hic gelmediyse (iptal) boundMax sn sonra duser.
    /// Dustuyse true.
    /// </summary>
    public bool Expire(float now, float boundMax)
    {
        if (!Armed) return false;
        if (Bound ? now - BoundAt <= boundMax : now <= ExpireAt) return false;
        Clear();
        return true;
    }

    public void Clear()
    {
        Armed = false;
        BoundAttackId = -1;
        ArmedAfterAttack = -1;
        Power = 0f;
        ExpireAt = 0f;
        BoundAt = 0f;
        Spared = false;
    }
}

/// <summary>
/// Boyun Egmez icin Clash zinciri (saf). Her kazanilan Clash bir onceki galibiyetten en cok "window" sn sonra gelirse
/// zinciri buyutur; kaybedilen Clash, hasar alma ya da pencere asimi zinciri sifirlar.
/// </summary>
public sealed class DikilitasClashChain
{
    public int Count { get; private set; }
    public float LastWin { get; private set; } = float.NegativeInfinity;

    public int RegisterWin(float now, float window)
    {
        Count = Count > 0 && now - LastWin <= window ? Count + 1 : 1;
        LastWin = now;
        return Count;
    }

    public bool Break()
    {
        bool had = Count > 0;
        Count = 0;
        return had;
    }

    public bool Expire(float now, float window)
    {
        if (Count <= 0 || now - LastWin <= window) return false;
        Count = 0;
        return true;
    }
}

/// <summary>Dikilitas sayisal kurallari (saf).</summary>
public static class DikilitasRules
{
    /// <summary>Hukumlu isabetin ek (ikincil) hasari.</summary>
    public static float VerdictBonus(float baseHit, float ratio, float power, float extraMult)
    {
        return Math.Max(0f, baseHit) * Math.Max(0f, ratio) * Math.Max(0f, power) * Math.Max(0f, extraMult);
    }

    /// <summary>Boyun Egmez acik mi: Mitik katman ve zincir esikte.</summary>
    public static bool MythicOn(bool mythicLayer, int chain, int threshold)
    {
        return mythicLayer && chain >= Math.Max(1, threshold);
    }
}
