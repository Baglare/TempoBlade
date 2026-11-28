// Savas HUD'unun saf (Unity'siz) matematigi: Alacak bosluk parcasi, savunma butcesi centikleri, tus basma/basili tutma ayirici.
// Unity bagimliligi yoktur; Tools/OverhaulHarness bunu dogrudan derler.

public enum HudPress { None, Tap, Hold }

public static class HudMath
{
    /// <summary>
    /// Alacak bosluk parcasinin olcegin 0..1 uzerindeki uzunlugu. Dolu kisimdan (shown01) baslar, olcek sonunu asmaz.
    /// alacak ve maxTempo ayni birimdedir (0-100 olcegi).
    /// </summary>
    public static float AlacakSpan01(float alacak, float maxTempo, float shown01)
    {
        if (alacak <= 0f || maxTempo <= 0f) return 0f;
        float s = shown01 < 0f ? 0f : (shown01 > 1f ? 1f : shown01);
        float span = alacak / maxTempo;
        float room = 1f - s;
        if (span > room) span = room;
        return span < 0f ? 0f : span;
    }

    /// <summary>Butce centigi i (0..count-1) icin doluluk 0..1: butce 1 iken hepsi dolu, 0 iken hepsi bos.</summary>
    public static float NotchLevel(int index, int count, float budget01)
    {
        if (count <= 0) return 0f;
        float b = budget01 < 0f ? 0f : (budget01 > 1f ? 1f : budget01);
        float v = b * count - index;
        return v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}

/// <summary>
/// Tek tusta dokunus / basili tutma ayirici. Dokunus birakilinca verilir; esige ulasilirsa Hold verilir (birakmayi beklemez)
/// ve ayni basista Tap ASLA verilmez. Tus yalniz kare bayraklariyla beslenir (test edilebilir).
/// </summary>
public sealed class TapHoldTracker
{
    private bool active;
    private bool fired;
    private float start;

    public bool Active { get { return active; } }

    public void Reset() { active = false; fired = false; }

    public HudPress Step(bool pressedThisFrame, bool isDown, bool releasedThisFrame, float now, float holdSeconds)
    {
        if (pressedThisFrame) { active = true; fired = false; start = now; }
        if (!active) return HudPress.None;

        bool up = releasedThisFrame || !isDown;
        if (!fired)
        {
            if (now - start >= holdSeconds)
            {
                fired = true;
                if (up) active = false;
                return HudPress.Hold;
            }
            if (up) { active = false; return HudPress.Tap; }
            return HudPress.None;
        }
        if (up) active = false;
        return HudPress.None;
    }
}
