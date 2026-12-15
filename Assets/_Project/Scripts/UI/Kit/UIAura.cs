using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI-03C-R2 siluet isigi: 3B onizlemenin ya da silah kucuk resminin arkasina ayni dokudan uretilen yumusak hale ve ince kenar
/// koyar (TempoBlade/UI/Aura). Ince silah modelleri koyu zeminde kaybolmasin; model ve sanat degismez. Shader yoksa hicbir sey cizmez.
/// </summary>
public static class UIAura
{
    public const string ShaderName = "TempoBlade/UI/Aura";
    private static Material stage, thumb;

    /// <summary>Buyuk onizleme: genis hale, ince kenar.</summary>
    public static Material Stage => stage != null ? stage : (stage = Make("UIAura_Stage", new Vector4(0.055f, 0.0030f, 2.6f, 0.75f)));

    /// <summary>Liste ikonu: dar hale, belirgin kenar (64 px'te okunur).</summary>
    public static Material Thumb => thumb != null ? thumb : (thumb = Make("UIAura_Thumb", new Vector4(0.085f, 0.014f, 1.9f, 0.85f)));

    private static Material Make(string name, Vector4 aura)
    {
        Shader sh = Shader.Find(ShaderName);
        if (sh == null) return null;
        var m = new Material(sh) { name = name, hideFlags = HideFlags.DontSave };
        m.SetVector("_Aura", aura);
        return m;
    }

    /// <summary>Ikonun hemen arkasina ayni sprite'tan hale; ikon dikdortgenini kopyalar.</summary>
    public static void Behind(Image icon, Color color)
    {
        if (icon == null || icon.sprite == null || Thumb == null) return;
        Image a = TempoCanvasFactory.Image(icon.transform.parent, "Aura", icon.sprite, color);
        a.material = Thumb;
        a.preserveAspect = icon.preserveAspect;
        Match(a.rectTransform, icon.rectTransform);
        a.transform.SetSiblingIndex(icon.transform.GetSiblingIndex());
    }

    public static void Match(RectTransform to, RectTransform from)
    {
        to.anchorMin = from.anchorMin; to.anchorMax = from.anchorMax; to.pivot = from.pivot;
        to.anchoredPosition = from.anchoredPosition; to.sizeDelta = from.sizeDelta;
        to.localScale = from.localScale;
        to.localRotation = from.localRotation;
    }
}
