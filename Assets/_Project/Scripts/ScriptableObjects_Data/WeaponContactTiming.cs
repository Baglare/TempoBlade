using System;

/// <summary>
/// Oyuncu saldirisinin zaman bagintilari (saf, Unity'siz; OverhaulHarness dener). PlayerCombat bu sinifi kullanir.
///
/// K49 (mekanik temas - gorsel darbe): eskiden bildirilen darbe ani "hazirlik + savurusun yarisi" idi. Prosedurel yay
/// savurusu (BladeSweep) hedefin govdesine, yayin ortasina gelmeden degdigi icin gercek ilk temas daha erkendi: dar yayli
/// silahlarda (Mizrak 35, cift bicak 70 derece) ve atilma vurusunda temas savurusun ilk karesindeydi (olcum: +0,065..0,070 sn
/// gorsel gec). Artik bildirilen an, hedefin nisan cizgisinde durdugu varsayilarak ilk temasin beklenen anidir:
/// hazirlik + savurus x ContactFraction(yay). Mekanik saat degismez; yalniz animasyonun hizalandigi an duzelir.
///
/// K20/M18 (kombo penceresi): pencere darbeyle acilir. Agir silahlarda (Buyuk Kilic, Savas Cekici) sonraki saldirinin yasal
/// ani pencereden SONRA geliyordu (Dikilitas 1,020 sn > 0,954; Coken Yildiz / Babanin Boynuzu 1,580 > 0,954): kombo hic
/// ilerlemiyordu. Pencere en az "sonraki saldiri yasal olana kadar + tolerans" kadar acik kalir.
/// </summary>
public static class WeaponContactTiming
{
    /// <summary>Nisan cizgisindeki hedefin (govde + bicak yaricapi) bicaga gorunen yari acisi (derece). Olcumden: 30.</summary>
    public const float NominalTargetHalfAngle = 30f;

    /// <summary>
    /// Savurusun hangi oraninda ilk temasin beklendigi (0 = savurus basi, 0,5 = eski "yarisi"). Atilma vurusu hedefin
    /// icine kosar: savurus basinda temas eder.
    /// </summary>
    public static float ContactFraction(float arcDegrees, bool dashStrike, float targetHalfAngle = NominalTargetHalfAngle)
    {
        if (dashStrike) return 0f;
        float arc = Math.Max(1f, arcDegrees);
        float f = (arc * 0.5f - Math.Max(0f, targetHalfAngle)) / arc;
        return f < 0f ? 0f : (f > 0.5f ? 0.5f : f);
    }

    /// <summary>Basistan beklenen ilk temasa kadar sure (sn): hazirlik + savurus x ContactFraction.</summary>
    public static float ExpectedContact(float windupSeconds, float sweepSeconds, float arcDegrees, bool dashStrike)
    {
        return Math.Max(0f, windupSeconds) + Math.Max(0.02f, sweepSeconds) * ContactFraction(arcDegrees, dashStrike);
    }

    /// <summary>
    /// Kombo penceresi (sn): adimin kendi penceresi, ama sonraki saldiri yasal olmadan kapanamaz; yasal andan sonra en az
    /// grace kadar acik kalir. untilLegal: pencerenin acildigi andan sonraki saldirinin yasal anina kadar sure.
    /// </summary>
    public static float ComboWindow(float stepWindowSeconds, float untilLegalSeconds, float graceSeconds)
    {
        float own = Math.Max(0f, stepWindowSeconds);
        float need = Math.Max(0f, untilLegalSeconds) + Math.Max(0f, graceSeconds);
        return own > need ? own : need;
    }
}
