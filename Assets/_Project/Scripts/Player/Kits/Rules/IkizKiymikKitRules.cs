using System;

/// <summary>
/// Ikiz Kiymik kitinin saf kurallari (K20; Unity'siz, harness dener).
///
/// Kiymik Payi: gercek bir tehditten basarili Dash (Dodge / LastMomentDodge olgusu) bir pencere ve bir "ikiz" hakki acar.
/// Pencerede yakin mesafedeki ilk gercek isabet hakki tuketir ve ikizlenir. Hak yalniz gercek kacinmadan dogar: bos Dash,
/// iska ya da kitin kendi ikincil hasari hak uretmez.
///
/// Kesintisiz Kiymik (Aclik): art arda kurulan kacinma-isabet ciftleri (aralarinda en cok mythicGap sn) sayilir; esige
/// ulasinca her gercek kacinma iki hak verir. Hasar almak, isabetsiz kalan bir Dash (penceresi bos kapanan ya da yenisiyle
/// ezilen) ya da uzun ara diziyi sifirlar. Cift sayaci esikte durur (sonsuz buyume yok); hak sayisi en cok mythicCharges.
/// </summary>
public sealed class IkizKiymikKitRules
{
    public float window = 1.2f;
    public float nearRange = 2.2f;
    public float mythicGap = 3f;
    public int mythicPairs = 2;
    public int mythicCharges = 2;
    /// <summary>Mitik katman acik mi (kapaliyken dizi sayilir ama guc acilmaz).</summary>
    public bool mythicLayer;

    public int Charges { get; private set; }
    public float WindowUntil { get; private set; } = float.NegativeInfinity;
    /// <summary>Acik hak son an kacinmasindan (LastMomentDodge) mi geldi.</summary>
    public bool LastMoment { get; private set; }
    public int Pairs { get; private set; }
    public float LastPairTime { get; private set; } = float.NegativeInfinity;
    private bool consumedSinceDodge;
    private float rangeMult = 1f;

    public bool MythicActive => mythicLayer && Pairs >= Math.Max(1, mythicPairs);
    public bool HasCharge(float now) => Charges > 0 && now <= WindowUntil;
    public float EffectiveRange => nearRange * rangeMult;

    /// <summary>Gercek tehditten basarili kacinma. windowMult / rangeMult: Yemin carpanlari (1 = yok).</summary>
    public void OnRealDodge(float now, bool lastMoment, float windowMult = 1f, float rangeMultiplier = 1f)
    {
        // Onceki Dash'in hakki hic kullanilmadan yeni Dash: kacinma-isabet dizisi kopar.
        if (Charges > 0 && !consumedSinceDodge) Pairs = 0;
        Charges = MythicActive ? Math.Max(1, mythicCharges) : 1;
        WindowUntil = now + window * Math.Max(0f, windowMult);
        rangeMult = Math.Max(0f, rangeMultiplier);
        LastMoment = lastMoment;
        consumedSinceDodge = false;
    }

    /// <summary>Gercek isabet: hak, pencere ve yakinlik tutarsa hakki tuketir ve true doner.</summary>
    public bool TryTwin(float now, float distance)
    {
        if (!HasCharge(now) || distance > EffectiveRange) return false;
        Charges--;
        if (!consumedSinceDodge)
        {
            consumedSinceDodge = true;
            if (now - LastPairTime > mythicGap) Pairs = 0;
            Pairs = Math.Min(Pairs + 1, Math.Max(1, mythicPairs));
            LastPairTime = now;
        }
        return true;
    }

    /// <summary>Zaman ilerletir; durum degistiyse true.</summary>
    public bool Tick(float now)
    {
        bool changed = false;
        if (Charges > 0 && now > WindowUntil)
        {
            if (!consumedSinceDodge) Pairs = 0; // isabetsiz kalan Dash diziyi koparir
            Charges = 0;
            changed = true;
        }
        if (Pairs > 0 && now - LastPairTime > mythicGap)
        {
            Pairs = 0;
            changed = true;
        }
        return changed;
    }

    /// <summary>Oyuncu hasar aldi: dizi kopar (acik hak durur).</summary>
    public void OnDamageTaken() { Pairs = 0; }

    public void Reset()
    {
        Charges = 0;
        WindowUntil = float.NegativeInfinity;
        LastMoment = false;
        Pairs = 0;
        LastPairTime = float.NegativeInfinity;
        consumedSinceDodge = false;
        rangeMult = 1f;
    }

    /// <summary>Ikizlenen isabetin ek hasar payi (vurus hasarinin orani).</summary>
    public static float TwinShare(float baseShare, bool lastMoment, float lastMomentMult, bool accentBonusOn, float accentBonus)
    {
        float s = baseShare * (lastMoment ? Math.Max(1f, lastMomentMult) : 1f);
        if (accentBonusOn) s += Math.Max(0f, accentBonus);
        return Math.Max(0f, s);
    }
}
