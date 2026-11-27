using UnityEngine;

/// <summary>
/// Bir saldirinin "sekli": bicagin (ya da govdenin) saldiranin kendi bakisina gore izledigi yol.
/// Oynanis kurallarini degistirmez; yalnizca hangi animasyonun oynayacagini ve iki saldiri
/// carpistiginda (BladeClash) taraflarin nasil tepki verecegini secmek icin kullanilir.
/// Yonler SALDIRANIN kendi sagi/solu ile tanimlidir.
/// </summary>
public enum AttackMotion
{
    /// <summary>Belirtilmedi: saldiran taraf sirayla sag-sol savurur (agir saldiri ise yukaridan).</summary>
    Auto = 0,
    /// <summary>Sagdan sola yatay/capraz savurus (sag elli duz vurus).</summary>
    SlashRightToLeft = 1,
    /// <summary>Soldan saga yatay/capraz savurus (ters el).</summary>
    SlashLeftToRight = 2,
    /// <summary>Yukaridan asagi inen vurus.</summary>
    Overhead = 3,
    /// <summary>Asagidan yukari cikan vurus.</summary>
    Rising = 4,
    /// <summary>Ileri saplama.</summary>
    Thrust = 5,
    /// <summary>Kendi etrafinda donerek savurma.</summary>
    Spin = 6,
    /// <summary>Yere/hedefe agir ezme (gurz, yer vurusu, siçrayip ezme).</summary>
    Slam = 7,
    /// <summary>Kalkan/govde darbesi.</summary>
    Bash = 8,
    /// <summary>Kosarak/atilarak govdeyle vurma.</summary>
    Lunge = 9,
    /// <summary>Buyu.</summary>
    Cast = 10,
    /// <summary>Atis (arbalet, kiymik).</summary>
    Shot = 11
}

public static class AttackMotionUtility
{
    public static bool IsHorizontal(AttackMotion m) =>
        m == AttackMotion.SlashRightToLeft || m == AttackMotion.SlashLeftToRight;

    /// <summary>Bicakla yapilan (carpisabilen) bir hareket mi.</summary>
    public static bool IsBladed(AttackMotion m) =>
        m != AttackMotion.Cast && m != AttackMotion.Shot && m != AttackMotion.Auto;

    /// <summary>
    /// Proseduel yay (BladeSweep.BeginArc) icin donus yonu. Yukaridan bakildiginda saldiranin sagindan
    /// soluna giden savurus saat yonunun tersidir. Yatay olmayan hareketlerde <paramref name="fallback"/> doner.
    /// </summary>
    public static bool ClockwiseFor(AttackMotion m, bool fallback)
    {
        if (m == AttackMotion.SlashLeftToRight) return true;
        if (m == AttackMotion.SlashRightToLeft) return false;
        return fallback;
    }

    /// <summary>Auto hareketi somut bir harekete cevirir: agir ise yukaridan, degilse sirayla sag-sol.</summary>
    public static AttackMotion Resolve(AttackMotion requested, bool heavy, ref bool alternate)
    {
        if (requested != AttackMotion.Auto) return requested;
        if (heavy) return AttackMotion.Overhead;
        alternate = !alternate;
        return alternate ? AttackMotion.SlashRightToLeft : AttackMotion.SlashLeftToRight;
    }

    /// <summary>
    /// Saldiranin kendi yan ekseninde bicagin gittigi yon: +1 saga, -1 sola, 0 yanal degil.
    /// </summary>
    public static int LateralSign(AttackMotion m)
    {
        if (m == AttackMotion.SlashLeftToRight) return 1;
        if (m == AttackMotion.SlashRightToLeft) return -1;
        return 0;
    }
}

/// <summary>Dusman saldiri uyarisinin ayrintisi (EnemyBase.OnAttackTelegraphedDetailed).</summary>
public struct EnemyAttackInfo
{
    public EnemyBase source;
    public float secondsUntilHit;
    public Vector2 aim;
    public float reach;
    public float arcDegrees;
    public bool heavy;
    /// <summary>Somut hareket (Auto cozulmus halde gelir).</summary>
    public AttackMotion motion;
    /// <summary>Saldirinin kisa kimligi ("cleave", "rend3", "leap"...). Bos olabilir.</summary>
    public string attackId;
}
