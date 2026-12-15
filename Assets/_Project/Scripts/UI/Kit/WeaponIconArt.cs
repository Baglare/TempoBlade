using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI-03E P26: kalici silah ikonlari ve emisyon maskeleri. Ikon WeaponSO.icon alanindan gelir (weaponId ile bire bir; Alinan ve
/// Verilen ayri varlik, ayri ikon). Nadirlik rengi ikona islenmez: maske calisma aninda o renkle, olculu alfayla ustune biner.
/// Ikonu olmayan silah icin UIModelPreview 3B modelden yedek kucuk resim uretir.
/// </summary>
public static class WeaponIconArt
{
    /// <summary>Liste ve kefede maske gucu: rengi okutur, ikonu yikamaz.</summary>
    public const float GlowAlpha = 0.42f;
    private static readonly Dictionary<Sprite, Sprite> glow = new Dictionary<Sprite, Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache() => glow.Clear();

    /// <summary>Silahin kalici ikonu (yoksa null) ve maskesinin kaydi.</summary>
    public static Sprite Of(WeaponSO weapon)
    {
        if (weapon == null || weapon.icon == null) return null;
        Texture2D e = weapon.iconEmission;
        if (e != null && (!glow.TryGetValue(weapon.icon, out Sprite s) || s == null))
        {
            s = Sprite.Create(e, new Rect(0f, 0f, e.width, e.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            s.name = e.name;
            glow[weapon.icon] = s;
        }
        return weapon.icon;
    }

    /// <summary>Ikon kalici silah sanatiysa maskesini verilen renkle ustune koyar; degilse hicbir sey yapmaz.</summary>
    public static Image Glow(Image icon, Color color)
    {
        if (icon == null || icon.sprite == null || !glow.TryGetValue(icon.sprite, out Sprite s) || s == null) return null;
        Image g = TempoCanvasFactory.Image(icon.transform, "Emission", s, TempoUITheme.WithAlpha(Color.Lerp(color, Color.white, 0.25f), GlowAlpha));
        g.preserveAspect = icon.preserveAspect;
        g.raycastTarget = false;
        TempoCanvasFactory.Stretch(g.rectTransform);
        return g;
    }
}
