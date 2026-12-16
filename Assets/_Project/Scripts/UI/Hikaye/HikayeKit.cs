using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// UI-05 hikaye ekranlarinin ortak kati: ekrani kaplayan 1920x1080 sanat karesi, ayna ve maske, dort kose suslu obsidyen
/// plaka, yildizli baslik, altyazi ve iki asamali karar dugmeleri. Olculer Entegrasyon.json'daki gibi sol ust kokenlidir.
/// Renk, yazi ve cerceve UI-03 kitinden gelir. Sanat UIScreenArt'tan okunur; kapanan ekran Release ile bellegini birakir.
/// </summary>
public static class HikayeKit
{
    public const string ShaderName = "TempoBlade/UI/Hikaye";

    public static readonly Color Insan = TempoUITheme.Hex(0xA9CDEB);
    public static readonly Color Iblis = TempoUITheme.Hex(0xF08A94);
    public static readonly Color Romantik = TempoUITheme.Hex(0xD5A1FC);
    public static readonly Color Gumus = TempoUITheme.Hex(0xB9D3E6);
    public static readonly Color Altin = TempoUITheme.Hex(0xE5B968);
    private static readonly Color Night = TempoUITheme.Hex(0x060409);

    public static Color FormRengi(TempoBladeForm f) => f == TempoBladeForm.Human ? Insan : f == TempoBladeForm.Demon ? Iblis : TempoUITheme.VioletSoft;

    // ---------------------------------------------------------------- sahne

    /// <summary>Sanat karesi: 1920x1080 orani korunur, her en-boyda ekrani kaplar. top: genis oranda tasan pay alttan kirpilir (yuz basligin altinda kalir).</summary>
    public static RectTransform Cover(Transform parent, string name = "Art", bool top = false)
    {
        RectTransform rt = TempoCanvasFactory.Rect(name, parent);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(UITokens.RefWidth, UITokens.RefHeight);
        HikayeCover cover = rt.gameObject.AddComponent<HikayeCover>();
        cover.top = top;
        cover.Refit();
        return rt;
    }

    /// <summary>Siyah opak zemin; tiklamayi tutar.</summary>
    public static RectTransform Ground(Transform parent, string name)
    {
        Image bg = TempoCanvasFactory.Image(parent, name, null, Night);
        bg.raycastTarget = true;
        return TempoCanvasFactory.Stretch(bg.rectTransform);
    }

    /// <summary>Katman. flip: goruntu kendi karesinde yatay cevrilir.</summary>
    public static Image Art(Transform parent, string key, float x, float y, float w, float h, Color? color = null, bool flip = false)
    {
        Image img = TempoCanvasFactory.Image(parent, key, KosuKit.Art(key), color ?? Color.white);
        img.enabled = img.sprite != null;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(x + w * 0.5f, -(y + h * 0.5f));
        rt.sizeDelta = new Vector2(w, h);
        if (flip) rt.localScale = new Vector3(-1f, 1f, 1f);
        return img;
    }

    public static Image Full(Transform parent, string key, Color? color = null, bool flip = false) =>
        Art(parent, key, 0f, 0f, UITokens.RefWidth, UITokens.RefHeight, color, flip);

    /// <summary>
    /// Katmana maske baglar. wind: yerel dalga (UV); clip: maskenin disini siler; invert: maskenin tersi;
    /// tint: maske alaninda renk carpimi; maskRect: gorsel UV'sinden maske UV'sine (kayma, olcek).
    /// </summary>
    public static Material Mask(Image img, string maskKey, float wind = 0f, bool clip = false, bool invert = false, Color? tint = null, Vector4? maskRect = null)
    {
        Sprite mask = UIScreenArt.Get(maskKey);
        Shader sh = Shader.Find(ShaderName);
        if (mask == null || sh == null)
        {
            if (clip) img.enabled = false; // kirpilamayan katman tam gorunmesin
            return null;
        }
        var m = new Material(sh) { name = maskKey, hideFlags = HideFlags.DontSave };
        m.SetTexture("_MaskTex", mask.texture);
        m.SetVector("_MaskRect", maskRect ?? new Vector4(0f, 0f, 1f, 1f));
        m.SetFloat("_Wind", UIFractureDirector.ReducedMotion ? 0f : wind);
        m.SetFloat("_Clip", clip ? 1f : 0f);
        m.SetFloat("_Invert", invert ? 1f : 0f);
        m.SetColor("_MaskTint", tint ?? new Color(1f, 1f, 1f, 0f));
        img.material = m;
        img.gameObject.AddComponent<HikayeMaterial>().owned = m;
        return m;
    }

    /// <summary>Sahne ortasindaki Edge levhasi: ruzgar maskesi ve kesik sag kenarin yumusatilmasi.</summary>
    public static void EdgeWind(Image img, bool demon, float wind)
    {
        Material m = Mask(img, demon ? "p40_wind_demon" : "p40_wind_human", wind);
        if (m != null) m.SetFloat("_SideFade", 0.16f);
    }

    /// <summary>Ust ve alt yazi alanini karartan gecisler.</summary>
    public static void Shade(Transform parent, float top = 0.62f, float bottom = 0.72f)
    {
        UIGradients.Layer(parent, "ShadeTop", UIGradients.Vertical, new Vector2(0f, 0.80f), Vector2.one, TempoUITheme.WithAlpha(Night, top), true);
        UIGradients.Layer(parent, "ShadeBottom", UIGradients.Vertical, Vector2.zero, new Vector2(1f, 0.34f), TempoUITheme.WithAlpha(Night, bottom));
    }

    // ---------------------------------------------------------------- plaka, baslik, yazi

    /// <summary>Obsidyen plaka ve dort P1 kosesi. corner: UIArtSlots.Corner*; edge: kenar rengi.</summary>
    public static RectTransform Panel(Transform parent, string name, float x, float y, float w, float h, string corner, Color edge, float cornerSize = 66f)
    {
        TempoFrame f = TempoFrame.Create(parent, name, FrameStyle.Plate, FrameTone.Default, false);
        var rt = (RectTransform)f.transform;
        TempoCanvasFactory.Place(rt, x, y, w, h);
        KosuKit.Tint(f, TempoUITheme.WithAlpha(edge, 0.95f), 0.16f);
        Sprite s = UIArtSlots.Get(corner);
        for (int i = 0; i < 4; i++)
        {
            bool right = (i & 1) == 1, low = (i & 2) == 2;
            Image c = TempoCanvasFactory.Image(rt, "Corner" + i, s, Color.white);
            c.preserveAspect = true;
            RectTransform r = c.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(right ? 1f : 0f, low ? 0f : 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(cornerSize, cornerSize);
            float o = cornerSize * 0.5f - 4f;
            r.anchoredPosition = new Vector2(right ? -o : o, low ? o : -o);
            r.localScale = new Vector3(right ? -1f : 1f, low ? -1f : 1f, 1f);
        }
        return rt;
    }

    /// <summary>Buyuk baslik, altinda ortasi yildizli ince cizgi.</summary>
    public static TextMeshProUGUI Baslik(Transform stage, string text, float cx = 960f, float half = 400f)
    {
        // Turkce buyuk harf Ingilizce adlari bozmasin ("KİNG").
        text = (text ?? "").Replace("Demon King", "DEMON KING").Replace("Heroine", "HEROINE");
        stage = OranUyumu.TopGroup(stage, "BaslikGrubu"); // UI-07: dar oranda baslik yuze degil ekranin ust kenarina oturur
        TextMeshProUGUI t = KosuKit.Title(stage, text, cx - 620f, 22f, 1240f, 60f, TempoUITheme.Ivory, TextAlignmentOptions.Center);
        t.gameObject.name = "Baslik";
        t.characterSpacing = 2f;
        t.enableAutoSizing = true;
        t.fontSizeMax = 60f;
        t.fontSizeMin = 38f;
        KosuKit.Hair(stage, cx - half, 116f, half * 2f, 0.75f);
        KosuKit.Pic(stage, UIArtSlots.Get(UIArtSlots.StarGold), cx - 21f, 96f, 42f, 42f);
        return t;
    }

    /// <summary>Ortali, egik anlati metni; kutuya sigmazsa kuculur, kirpilmaz.</summary>
    public static TextMeshProUGUI Anlati(Transform parent, string text, float x, float y, float w, float h, float size = 29f)
    {
        TextMeshProUGUI t = KosuKit.Text(parent, text, x, y, w, h, size, TempoUITheme.Ivory, TextAlignmentOptions.Center);
        t.gameObject.name = "Anlati";
        t.richText = false;
        t.fontStyle = FontStyles.Italic;
        t.lineSpacing = 8f;
        t.enableAutoSizing = true;
        t.fontSizeMax = size;
        t.fontSizeMin = 18f;
        return t;
    }

    /// <summary>Sinematik altyazi: altin ad, ince cizgi, egik replik.</summary>
    public static HikayeAltyazi Altyazi(Transform stage, float y, float lineSize = 38f)
    {
        RectTransform rt = TempoCanvasFactory.Rect("Altyazi", stage);
        TempoCanvasFactory.Place(rt, 260f, y, 1400f, 170f);
        var group = rt.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        UIGradients.Layer(rt, "Golge", UIGradients.Radial, new Vector2(-0.06f, -0.35f), new Vector2(1.06f, 1.25f), TempoUITheme.WithAlpha(Night, 0.78f));
        TextMeshProUGUI name = KosuKit.Name(rt, string.Empty, 200f, 0f, 1000f, 30f, Altin, TextAlignmentOptions.Center);
        KosuKit.Hair(rt, 480f, 48f, 440f, 0.7f);
        TextMeshProUGUI line = Anlati(rt, string.Empty, 0f, 60f, 1400f, 100f, lineSize);
        return new HikayeAltyazi { root = rt, group = group, name = name, line = line };
    }

    // ---------------------------------------------------------------- dugme

    public static HikayeButon Buton(Transform parent, string label, Color accent, bool primary, float x, float y, float w, float h, Action onClick, float size = 27f)
    {
        TempoFrame f = TempoFrame.Create(parent, "Buton " + label, FrameStyle.Button, FrameTone.Default, false);
        var rt = (RectTransform)f.transform;
        TempoCanvasFactory.Place(rt, x, y, w, h);
        Image hit = rt.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        Button b = rt.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => onClick());
        TextMeshProUGUI l = KosuKit.Name(rt, label, 18f, 0f, w - 36f, size, TempoUITheme.Ivory, TextAlignmentOptions.Center);
        TempoCanvasFactory.Stretch(l.rectTransform, 14f);
        l.alignment = TextAlignmentOptions.Center;
        var v = rt.gameObject.AddComponent<HikayeButon>();
        v.Bind(b, f, l, accent, primary);
        return v;
    }
}

public sealed class HikayeAltyazi
{
    public RectTransform root;
    public CanvasGroup group;
    public TextMeshProUGUI name, line;

    public void Yaz(string who, string text)
    {
        name.text = who ?? string.Empty;
        line.text = text ?? string.Empty;
    }
}

/// <summary>Hikaye dugmesi: kendi renginde kenar; uzerinde ve odakta aydinlanir, aday secilince altin dolar.</summary>
[DisallowMultipleComponent]
public sealed class HikayeButon : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    private TempoFrame frame;
    private Color accent;
    private bool primary, hover, focus, selected;

    public Button Button { get; private set; }
    public TextMeshProUGUI Label { get; private set; }
    public bool Selected { get => selected; set { selected = value; Apply(); } }

    public void Bind(Button b, TempoFrame f, TextMeshProUGUI l, Color a, bool isPrimary)
    {
        Button = b; frame = f; Label = l; accent = a; primary = isPrimary;
        Apply();
    }

    public void OnPointerEnter(PointerEventData e) { hover = true; Apply(); }
    public void OnPointerExit(PointerEventData e) { hover = false; Apply(); }
    public void OnSelect(BaseEventData e) { focus = !(e is PointerEventData); Apply(); }
    public void OnDeselect(BaseEventData e) { focus = false; Apply(); }
    private void OnDisable() { hover = focus = false; }

    private void Apply()
    {
        if (frame == null) return;
        bool lit = hover || focus, gold = primary || selected;
        Color edge = gold ? TempoUITheme.GoldBright : accent;
        if (lit) edge = Color.Lerp(edge, Color.white, 0.35f);
        Color top = gold ? TempoUITheme.Hex(selected ? 0x6A4A22 : 0x4A3420) : TempoUITheme.Hex(0x120E18);
        Color low = gold ? TempoUITheme.Hex(0x1C1410) : TempoUITheme.Hex(0x0B0910);
        if (lit) { top = Color.Lerp(top, edge, 0.18f); low = Color.Lerp(low, edge, 0.10f); }
        frame.SetStateLayers(0f, 0f, 0f, 0f, edge, TempoUITheme.WithAlpha(edge, lit || selected ? 0.42f : 0.10f), top, low);
        Label.color = gold ? TempoUITheme.Ivory : Color.Lerp(accent, Color.white, lit ? 0.45f : 0.12f);
    }
}

/// <summary>Sanat karesini tuvali kaplayacak kadar buyutur (oran korunur).</summary>
[DisallowMultipleComponent]
public sealed class HikayeCover : MonoBehaviour
{
    public bool top;
    private Vector2 last;

    public void Fit()
    {
        if (!(transform.parent is RectTransform p)) return;
        Vector2 s = p.rect.size;
        if (s.x < 1f || s.y < 1f || s == last) return;
        last = s;
        float k = Mathf.Max(s.x / UITokens.RefWidth, s.y / UITokens.RefHeight);
        transform.localScale = Vector3.one * k;
        if (top) ((RectTransform)transform).anchoredPosition = new Vector2(0f, -Mathf.Max(0f, UITokens.RefHeight * k - s.y) * 0.5f);
    }

    public void Refit() { last = Vector2.zero; Fit(); }

    private void OnEnable() => Fit();
    private void LateUpdate() => Fit();
}

/// <summary>Calisma aninda kurulan maske malzemesini nesnesiyle birlikte siler.</summary>
[DisallowMultipleComponent]
public sealed class HikayeMaterial : MonoBehaviour
{
    public Material owned;
    private void OnDestroy() { if (owned != null) Destroy(owned); }
}

/// <summary>
/// Klavye ve oyun kolu icin ilk odak. Gecikmeli verilir: savastan cikan panelde basili tus karari ya da metni gecemez.
/// Oyuncu o ana kadar baska bir dugmeye gectiyse dokunmaz.
/// </summary>
[DisallowMultipleComponent]
public sealed class HikayeOdak : MonoBehaviour
{
    private GameObject first;
    private float at;

    public static void Ver(Transform root, GameObject target)
    {
        var f = root.gameObject.AddComponent<HikayeOdak>();
        f.first = target;
        f.at = Time.unscaledTime + 0.6f;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    private void Update()
    {
        if (Time.unscaledTime < at) return;
        enabled = false;
        EventSystem es = EventSystem.current;
        if (es == null || first == null || !first.activeInHierarchy) return;
        if (es.currentSelectedGameObject == null || !es.currentSelectedGameObject.activeInHierarchy) es.SetSelectedGameObject(first);
    }
}
