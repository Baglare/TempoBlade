using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SO'su olmayan ikon aileleri icin tek yukleyici (UI-01 §3.7). Kimlik UIIconIds'ten gelir; dosya varsa
/// Resources/UI/Icons/&lt;kimlik&gt;.png (Texture2D + Sprite.Create: otomatik dilimleme tuzagi), yoksa null doner ve
/// cagiran gorunur yer tutucu cizer (prosedurel glif ya da bas harf). Bos Image ya da sahte ikon kullanilmaz.
/// </summary>
public static class UIIconCatalog
{
    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => cache.Clear();

    /// <summary>Astra dosyasi yuklu mu (yoksa yer tutucu).</summary>
    public static bool Has(string id) => Get(id) != null;

    public static Sprite Get(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (cache.TryGetValue(id, out var s)) return s;
        var tex = Resources.Load<Texture2D>(UIIconIds.Folder + id);
        s = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f) : null;
        if (s != null) s.name = id;
        cache[id] = s;
        return s;
    }

    /// <summary>Dosya ya da prosedurel glif (P7 savas eylemleri icin kalici yer tutucu).</summary>
    public static Sprite GetOr(string id, UIGlyphs.Kind fallback) => Get(id) ?? UIGlyphs.Get(fallback);

    public static UIGlyphs.Kind ActionGlyph(ComboNote note)
    {
        switch (note)
        {
            case ComboNote.Vurus: return UIGlyphs.Kind.Strike;
            case ComboNote.Atilma: return UIGlyphs.Kind.Dash;
            case ComboNote.Savusturma: return UIGlyphs.Kind.Parry;
            case ComboNote.Carpisma: return UIGlyphs.Kind.Clash;
            default: return UIGlyphs.Kind.Rest;
        }
    }

    public static Sprite Action(ComboNote note) => GetOr(UIIconIds.Action(note), ActionGlyph(note));

    /// <summary>P5: ItemSO.icon, yoksa kimlik dosyasi, yoksa null (cagiran bas harf yer tutucusu cizer).</summary>
    public static Sprite Item(ItemSO item) => item == null ? null : item.icon != null ? item.icon : Get(UIIconIds.Item(item.itemId));
}
