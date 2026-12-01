using UnityEngine;

/// <summary>
/// T3'e yukselisin ekran gecisi: kahramandan disa yayilan ince, parcali kirilma dalgasi ve cok kisa kontrast sikismasi.
/// Sikisma yalniz karartir (carpan en cok 1), bu yuzden siyahlari griye yukseltemez. Olceksiz saatle calisir, oynanisa ve
/// zamana dokunmaz. AstralScreenFeature gecisi yalniz Active iken ekler.
/// </summary>
public static class AstralBreakWave
{
    public const float Duration = 0.32f;
    public const float SqueezeSeconds = 0.12f;

    private static float startTime = -10f;
    private static Vector3 worldCenter;
    private static float amount;
    private static float squeeze;

    /// <summary>Yalniz olcum: acikken gecis cizilmez (dalga yine de ilerler).</summary>
    public static bool Muted;

    /// <summary>Yalniz olcum: 0 ve ustu ise dalga bu yasta (sn) cizilir; -1 gercek saat.</summary>
    public static float PreviewAge = -1f;

    public static int Triggered { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        startTime = -10f;
        amount = squeeze = 0f;
        Triggered = 0;
        Muted = false;
        PreviewAge = -1f;
    }

    private static float Age => PreviewAge >= 0f ? PreviewAge : Time.unscaledTime - startTime;

    public static bool Active => !Muted && amount > 0.001f && Age >= 0f && Age < Duration && AstralGlitch.Eclipse < 0.5f;

    public static void Trigger(Vector3 center)
    {
        if (!AstralSlice.Active || AstralGlitch.Eclipse > 0.5f) return;
        worldCenter = center;
        startTime = Time.unscaledTime;
        amount = Mathf.Clamp01(TempoSettings.NeonEffects);
        squeeze = Mathf.Clamp01(GameFeel.FlashMultiplier) * amount;
        Triggered++;
    }

    /// <summary>center: xy ekran konumu (uv), z tohum. wave: x yaricap (ekran yuksekligi), y guc, z sikisma.</summary>
    internal static void Evaluate(Camera cam, out Vector4 center, out Vector4 wave)
    {
        float t = Mathf.Clamp01(Age / Duration);
        Vector3 vp = cam.WorldToViewportPoint(worldCenter);
        float radius = Mathf.Lerp(0.03f, 1.25f, 1f - (1f - t) * (1f - t));
        float power = amount * (1f - t) * Mathf.SmoothStep(0f, 1f, t * 8f + 0.35f);
        float k = Mathf.Clamp01(1f - Age / SqueezeSeconds);
        center = new Vector4(vp.x, vp.y, Triggered % 31, 0f);
        wave = new Vector4(radius, power, squeeze * k * k, 0f);
    }
}
