using UnityEngine;

/// <summary>
/// Dilimde eski gorunum bilesenlerinin kullandigi palet (Art Bible 2.1 ve 3.2; degerler render-vfx onerisi). Yalniz okunur:
/// HeroPresence, TempoEmissionDriver ve WeaponArcVisual, AstralSlice.Active iken kendi alanlari yerine bunlari kullanir.
/// Bilesen alanlarina yazilmadigi icin kapi kapaninca geri alinacak bir sey kalmaz. Parlak kizil yalniz tehdittir.
/// </summary>
public static class AstralLegacyLook
{
    private static readonly Color Violet = new Color(0.545f, 0.361f, 0.965f);
    private static readonly Color VioletBright = new Color(0.620f, 0.380f, 1f);
    private static readonly Color VioletPale = new Color(0.800f, 0.678f, 1f);

    /// <summary>T4 (Taskin ya da F10 onizlemesi): tek parlak sey hale olmali.</summary>
    public static bool Eclipsed =>
        AstralSlice.Active && AstralTempoDriver.Instance != null && AstralTempoDriver.Instance.Eclipse > 0.5f;

    /// <summary>TempoEmissionDriver hedef rengi. T4'te sonuk ve nabizsiz.</summary>
    public static Color Emission(int tier)
    {
        if (Eclipsed) return new Color(0.03f, 0.027f, 0.02f);
        switch (tier)
        {
            case 1: return Violet * 1.4f;
            case 2: return VioletBright * 2.4f;
            case 3: return VioletPale * 3.2f;
            default: return new Color(0.10f, 0.09f, 0.14f);
        }
    }

    /// <summary>HeroPresence zemin halkasi. T4'te halka HeroPresence'ta kapatilir.</summary>
    public static Color Presence(int tier, Color tier0)
    {
        switch (tier)
        {
            case 1: return Violet;
            case 2: return VioletBright;
            case 3: return VioletPale;
            default: return tier0;
        }
    }

    // Saldiri yayi: ince ve yari saydam. Aci ve erisim degismez (mekanik yetkili). Perfect parry rengi degismez.
    public static readonly Color ArcAttack = new Color(0.62f, 0.50f, 0.96f);
    public static readonly Color ArcParry = new Color(0.133f, 0.827f, 0.933f);
    public const float ArcAlpha = 0.38f;
    public const float ArcWidth = 0.035f;
}
