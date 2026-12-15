using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI-03E P29: uzmanlasma illustrasyonlari (880x360). Anahtar SkillTreeIds uzmanlasma kimligidir. Sanat opak RGB'dir; kenar
/// gecisi ayri maskenin A kanalindan TempoBlade/UI/MaskedArt ile verilir, boylece plakanin ustunde dikdortgen kesik kalmaz.
/// </summary>
public static class SpecializationArt
{
    public const string ShaderName = "TempoBlade/UI/MaskedArt";
    public const float Aspect = 880f / 360f;

    public static bool Has(string specId) => !string.IsNullOrEmpty(specId) && UIScreenArt.Has("p29/" + specId) && UIScreenArt.Has("p29/" + specId + "_edge");

    /// <summary>Bos (gizli) bant; Show ile doldurulur.</summary>
    public static Image Create(Transform parent, string name)
    {
        Image img = TempoCanvasFactory.Image(parent, name, null, Color.white);
        img.raycastTarget = false;
        img.enabled = false;
        return img;
    }

    /// <summary>Uzmanlasmanin sanatini gosterir; kimlik yoksa ya da sanat eksikse bant gizlenir. Gosterildiyse true.</summary>
    public static bool Show(Image img, string specId, float alpha = 1f)
    {
        bool on = Has(specId);
        if (on && img.material.shader.name != ShaderName)
        {
            Shader sh = Shader.Find(ShaderName);
            if (sh == null) on = false;
            else img.material = new Material(sh) { name = "SpecArt", hideFlags = HideFlags.DontSave };
        }
        img.enabled = on;
        if (!on) return false;
        img.sprite = UIScreenArt.Get("p29/" + specId);
        img.material.SetTexture("_EdgeTex", UIScreenArt.Get("p29/" + specId + "_edge").texture);
        img.color = new Color(1f, 1f, 1f, alpha);
        return true;
    }
}
