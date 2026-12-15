using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI-04 ekranlarinin (NEFES AL, Kalip Defteri, TempoPedia, Savasin Yankilari, Nabiz Odasi) ortak iskeleti: her en-boy
/// oraninda sigan 1920x1080 sahne, baslik, obsidyen plaka, elmas sirasi ve kaydirma alani. Cerceve, yazi ve renkler
/// UI-03 kitinden gelir (TempoFrame, TempoCanvasFactory, AtelierKit); burada yeni stil yoktur. Olculer sol ust kokenli.
/// </summary>
public static class KosuKit
{
    public static readonly Color Soft = TempoUITheme.Hex(0xB9B4C8);

    /// <summary>Ortada duran, kucuk tuvalde kuculen sabit 1920x1080 sahne.</summary>
    public static RectTransform Stage(Transform parent, string name = "Stage")
    {
        RectTransform rt = TempoCanvasFactory.Rect(name, parent);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(UITokens.RefWidth, UITokens.RefHeight);
        rt.gameObject.AddComponent<KosuStage>().Fit();
        return rt;
    }

    /// <summary>Ekranin opak zemini: uzak plan, sis ve karartma (UIScreenArt.Backdrop); tiklamayi tutar.</summary>
    public static Image Ground(Transform parent, string backdrop, Color mist)
    {
        Image bg = TempoCanvasFactory.Image(parent, "Ground", null, TempoUITheme.Hex(0x07060A));
        bg.raycastTarget = true;
        TempoCanvasFactory.Stretch(bg.rectTransform);
        if (backdrop != null) UIScreenArt.Backdrop(bg.transform, backdrop, mist);
        return bg;
    }

    /// <summary>Ortali baslik: seyrek altin ust yazi, buyuk Cinzel ad, iki yaninda yildizli altin ayirici.</summary>
    public static void Header(RectTransform stage, string eyebrow, string title, float y = 34f)
    {
        TextMeshProUGUI e = Title(stage, eyebrow, 0f, y, 1920f, 21f, TempoUITheme.Gold, TextAlignmentOptions.Center);
        e.characterSpacing = 22f;
        TextMeshProUGUI t = Name(stage, title, 460f, y + 34f, 1000f, 56f, TempoUITheme.Ivory, TextAlignmentOptions.Center);
        t.characterSpacing = 3f;
        // Kapali kokte TMP olcumu eksik doner (NEFES AL): harf sayisi alt sinirdir.
        float half = Mathf.Min(480f, Mathf.Max(t.GetPreferredValues(title).x, title.Length * 33f) * 0.5f) + 60f;
        Rule(stage, 960f - half - 380f, y + 68f, 380f);
        Rule(stage, 960f + half, y + 68f, 380f);
    }

    public static Image Rule(Transform parent, float x, float y, float w, float h = 18f)
    {
        Image d = TempoCanvasFactory.Image(parent, "Rule", UIArtSlots.Get(UIArtSlots.DividerGold), new Color(1f, 1f, 1f, 0.85f));
        d.type = Image.Type.Sliced;
        TempoCanvasFactory.Place(d.rectTransform, x, y, w, h);
        return d;
    }

    /// <summary>Obsidyen plaka; border verilirse kenar ve isik o renge doner (Muhurdar, secim).</summary>
    public static RectTransform Plate(Transform parent, string name, float x, float y, float w, float h, Color? border = null)
    {
        TempoFrame f = TempoFrame.Create(parent, name, FrameStyle.Plate, FrameTone.Default, true);
        var rt = (RectTransform)f.transform;
        TempoCanvasFactory.Place(rt, x, y, w, h);
        if (border.HasValue) Tint(f, border.Value);
        return rt;
    }

    public static void Tint(TempoFrame f, Color c, float glow = 0.35f) =>
        f.SetStateLayers(0f, 0f, 0f, 0f, c, TempoUITheme.WithAlpha(c, glow));

    public static TextMeshProUGUI Title(Transform parent, string text, float x, float y, float w, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Left)
    {
        TextMeshProUGUI t = TempoCanvasFactory.Text(parent, text, TempoUITheme.FontRole.Title, size, color, align, "Title");
        t.richText = true;
        TempoCanvasFactory.Place(t.rectTransform, x, y, w, size * 1.4f);
        return t;
    }

    /// <summary>Ad: Cinzel ama buyuk harfe cevrilmez (armagan, kalip, jeton adlari).</summary>
    public static TextMeshProUGUI Name(Transform parent, string text, float x, float y, float w, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Left)
    {
        TextMeshProUGUI t = Text(parent, text, x, y, w, size * 1.4f, size, color, align);
        t.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title);
        t.gameObject.name = "Name";
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.enableAutoSizing = true;
        t.fontSizeMax = size;
        t.fontSizeMin = size * 0.62f;
        return t;
    }

    public static TextMeshProUGUI Text(Transform parent, string text, float x, float y, float w, float h, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
    {
        TextMeshProUGUI t = TempoCanvasFactory.Text(parent, text, TempoUITheme.FontRole.Text, size, color, align, "Text");
        t.richText = true;
        t.textWrappingMode = TextWrappingModes.Normal;
        TempoCanvasFactory.Place(t.rectTransform, x, y, w, h);
        return t;
    }

    /// <summary>Plaka ici bolum basligi: ortali, seyrek altin Cinzel.</summary>
    public static TextMeshProUGUI Section(Transform parent, string text, float x, float y, float w, float size = 22f)
    {
        TextMeshProUGUI t = Title(parent, text, x, y, w, size, TempoUITheme.Gold, TextAlignmentOptions.Center);
        t.characterSpacing = 7f;
        return t;
    }

    /// <summary>Iki ucta solan ince altin cizgi.</summary>
    public static RectTransform Hair(Transform parent, float x, float y, float w, float alpha = 0.45f, Color? color = null)
    {
        RectTransform rt = TempoCanvasFactory.Rect("Hair", parent);
        TempoCanvasFactory.Place(rt, x, y, w, 2f);
        Color c = TempoUITheme.WithAlpha(color ?? TempoUITheme.Gold, alpha);
        UIGradients.Layer(rt, "Right", UIGradients.Horizontal, new Vector2(0.5f, 0f), Vector2.one, c);
        UIGradients.Layer(rt, "Left", UIGradients.Horizontal, Vector2.zero, new Vector2(0.5f, 1f), c).rectTransform.localScale = new Vector3(-1f, 1f, 1f);
        return rt;
    }

    /// <summary>Yuvarlak P21 yuvasinda ikon (eylem dizisi, deneme adimi, nabiz yuvasi).</summary>
    public static RectTransform Socket(Transform parent, Sprite icon, float x, float y, float size, Color? tint = null, float fill = 0.56f)
    {
        Image ring = Pic(parent, UIScreenArt.Get("p21_node"), x, y, size, size);
        ring.gameObject.name = "Socket";
        float s = size * fill, o = (size - s) * 0.5f;
        Pic(ring.transform, icon, o, o, s, s, tint).gameObject.name = "Icon";
        return ring.rectTransform;
    }

    public static Image Pic(Transform parent, Sprite sprite, float x, float y, float w, float h, Color? color = null)
    {
        Image img = TempoCanvasFactory.Image(parent, "Pic", sprite, color ?? Color.white);
        img.preserveAspect = true;
        img.enabled = sprite != null;
        TempoCanvasFactory.Place(img.rectTransform, x, y, w, h);
        return img;
    }

    /// <summary>Ad ... deger satiri.</summary>
    public static TextMeshProUGUI Pair(Transform parent, string left, string right, float x, float y, float w, float size = 21f, Color? value = null)
    {
        Text(parent, left, x, y, w * 0.72f, size * 1.5f, size, Soft, TextAlignmentOptions.MidlineLeft).textWrappingMode = TextWrappingModes.NoWrap;
        TextMeshProUGUI v = Text(parent, right, x + w * 0.28f, y, w * 0.72f, size * 1.5f, size, value ?? TempoUITheme.Ivory, TextAlignmentOptions.MidlineRight);
        v.textWrappingMode = TextWrappingModes.NoWrap;
        return v;
    }

    /// <summary>Elmas sirasi: dolu altin, bos karanlik yuva (p21_node cercevesi).</summary>
    public static RectTransform Diamonds(Transform parent, float x, float y, int count, int filled, float size, float gap, Color? tint = null)
    {
        RectTransform row = TempoCanvasFactory.Rect("Diamonds", parent);
        TempoCanvasFactory.Place(row, x, y, count * (size + gap) - gap, size);
        // Muhurdar renginde sira kendi rengini dolgu olarak tasir; renksiz sira P1 altin elmasi kullanir.
        Sprite empty = UIGlyphs.Get(UIGlyphs.Kind.Diamond), full = tint.HasValue ? empty : UIArtSlots.Get(UIArtSlots.DiamondGold);
        for (int i = 0; i < count; i++)
        {
            bool on = i < filled;
            Image img = Pic(row, on ? full : empty, i * (size + gap), 0f, size, size, on ? tint ?? Color.white : tint ?? TempoUITheme.Hex(0x8F7140));
            img.gameObject.name = on ? "Full" : "Empty";
            if (!on) Pic(img.transform, empty, size * 0.13f, size * 0.13f, size * 0.74f, size * 0.74f, TempoUITheme.Hex(0x0D0B12));
        }
        return row;
    }

    /// <summary>Dikey kaydirma alani; icerik dikey dizilir. Kisa icerikte kendiliginden durur.</summary>
    public static RectTransform Scroll(Transform parent, string name, float x, float y, float w, float h, float spacing, out ScrollRect scroll)
    {
        Image view = TempoCanvasFactory.Image(parent, name, null, new Color(0f, 0f, 0f, 0.004f));
        view.raycastTarget = true; // tekerlek
        RectTransform rt = view.rectTransform;
        TempoCanvasFactory.Place(rt, x, y, w, h);
        rt.gameObject.AddComponent<RectMask2D>();
        RectTransform content = TempoCanvasFactory.Rect("Content", rt);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = content.sizeDelta = Vector2.zero;
        var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.childControlWidth = v.childControlHeight = v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll = rt.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = rt;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;
        return content;
    }

    /// <summary>Dikey dizide sabit yukseklikte, elle yerlesimli satir.</summary>
    public static RectTransform Row(RectTransform content, string name, float height)
    {
        RectTransform rt = TempoCanvasFactory.Rect(name, content);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = height;
        return rt;
    }

    /// <summary>Secilebilir satir zemini: koyu dolgu, secilide altin kenar ve soldan sonen isik; hover ayri katman.</summary>
    public static Button RowButton(RectTransform row, bool selected, Color accent, Action onClick)
    {
        Image bg = row.gameObject.AddComponent<Image>();
        bg.sprite = TempoUITheme.RoundedBox;
        bg.type = Image.Type.Sliced;
        bg.color = TempoUITheme.WithAlpha(TempoUITheme.Hex(0x08070B), 0.72f);
        if (selected) UIGradients.Layer(row, "SelectedGlow", UIGradients.Horizontal, Vector2.zero, Vector2.one, TempoUITheme.WithAlpha(accent, 0.22f));
        Image edge = UIGradients.Layer(row, "Edge", TempoUITheme.RoundedFrame, Vector2.zero, Vector2.one,
            selected ? Color.Lerp(accent, Color.white, 0.2f) : TempoUITheme.WithAlpha(TempoUITheme.Hex(0x8F7140), 0.34f));
        edge.type = Image.Type.Sliced;
        Image hover = UIGradients.Layer(row, "Hover", TempoUITheme.RoundedBox, Vector2.zero, Vector2.one, TempoUITheme.WithAlpha(TempoUITheme.VioletSoft, 0.20f));
        hover.type = Image.Type.Sliced;
        Button b = row.gameObject.AddComponent<Button>();
        b.targetGraphic = hover;
        ColorBlock cb = b.colors;
        cb.normalColor = cb.disabledColor = new Color(1f, 1f, 1f, 0f);
        cb.highlightedColor = cb.selectedColor = Color.white;
        cb.pressedColor = new Color(1f, 0.85f, 0.5f, 1f);
        cb.fadeDuration = 0.08f;
        b.colors = cb;
        hover.CrossFadeColor(cb.normalColor, 0f, true, true); // yeniden cizilen satir ilk karede parlamasin
        if (onClick != null) b.onClick.AddListener(() => onClick());
        return b;
    }

    public static Button Act(Transform parent, string label, ButtonKind kind, float x, float y, float w, float h, Action onClick, float size = 24f)
    {
        Button b = TempoWidgets.Button(parent, label, kind, onClick, w, h);
        TempoCanvasFactory.Place((RectTransform)b.transform, x, y, w, h);
        TextMeshProUGUI l = b.GetComponent<TempoSelectableVisual>().Label;
        l.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title);
        l.fontSize = size;
        return b;
    }

    /// <summary>Tus kapagi ve aciklamasi ("Esc · Geri"); genisligi dondurur.</summary>
    public static float KeyHint(Transform parent, string key, string label, float x, float y)
    {
        Image cap = TempoCanvasFactory.Image(parent, "KeyCap", TempoUITheme.RoundedFrame, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.8f));
        cap.type = Image.Type.Sliced;
        TextMeshProUGUI k = TempoCanvasFactory.Text(cap.transform, key, TempoUITheme.FontRole.Text, 17f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "Key");
        float w = Mathf.Max(44f, k.GetPreferredValues(key).x + 22f);
        TempoCanvasFactory.Place(cap.rectTransform, x, y, w, 30f);
        TempoCanvasFactory.Stretch(k.rectTransform);
        TextMeshProUGUI t = Text(parent, label, x + w + 10f, y, 420f, 30f, 18f, Soft, TextAlignmentOptions.MidlineLeft);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return w + 10f + t.GetPreferredValues(label).x;
    }

    /// <summary>Kimligi sanatina goturen tek kapi: P33–P39 ekran sanati, P1/P3 kit, P5/P7/P8/P12 ikon.</summary>
    public static Sprite Art(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (key.StartsWith("ui_", StringComparison.Ordinal)) return UIArtSlots.Get(key);
        if (key.StartsWith("tempo_", StringComparison.Ordinal)) return TempoArt(key);
        int family = key.Length > 2 && key[0] == 'p' && char.IsDigit(key[1]) && char.IsDigit(key[2]) ? (key[1] - '0') * 10 + key[2] - '0' : 0;
        return family >= 20 ? UIScreenArt.Get(key) : UIIconCatalog.Get(key);
    }

    private static readonly System.Collections.Generic.Dictionary<string, Sprite> tempo = new System.Collections.Generic.Dictionary<string, Sprite>();

    private static Sprite TempoArt(string key)
    {
        if (tempo.TryGetValue(key, out Sprite s) && s != null) return s;
        Texture2D tex = Resources.Load<Texture2D>("UI/TempoMeterV2/" + key);
        if (tex == null) return null;
        return tempo[key] = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    public static Sprite BoonArt(BoonId id) => UIScreenArt.Get("p34_" + id.ToString().ToLowerInvariant());

    private static readonly string[] Crests = { "p33_saat", "p33_ors", "p33_koro", "p33_kuyu" };
    public static Sprite Crest(int keeper) => keeper >= 0 && keeper < Crests.Length ? UIScreenArt.Get(Crests[keeper]) : null;

    public static void Clear(Transform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--)
        {
            GameObject c = t.GetChild(i).gameObject;
            c.SetActive(false);
            UnityEngine.Object.Destroy(c);
        }
    }
}

/// <summary>Sahneyi tuvale sigdirir: dar ekranda kuculur, genis ekranda 1'de kalir.</summary>
[DisallowMultipleComponent]
public sealed class KosuStage : MonoBehaviour
{
    private Vector2 last;

    public void Fit()
    {
        if (!(transform.parent is RectTransform p)) return;
        Vector2 s = p.rect.size;
        if (s.x < 1f || s.y < 1f || s == last) return;
        last = s;
        transform.localScale = Vector3.one * Mathf.Min(1f, Mathf.Min(s.x / UITokens.RefWidth, s.y / UITokens.RefHeight));
    }

    private void OnEnable() => Fit();
    private void LateUpdate() => Fit();
}
