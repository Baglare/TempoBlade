using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ortak kit bilesenlerinin fabrikasi (UI-01 §3.3–3.6): buton, sekme grubu, kart, rozet, ilerleme aileleri, bildirim.
/// Hepsi TempoFrame + TempoSelectableVisual uzerine kurulur; renkler TempoUITheme token'larindan gelir.
/// </summary>
public static class TempoWidgets
{
    // ---------------------------------------------------------------- buton

    public static Button Button(Transform parent, string text, ButtonKind kind, Action onClick = null, float width = 260f, float height = 52f)
    {
        FrameTone tone = FrameTone.Default;
        var frame = TempoFrame.Create(parent, "Button " + text, FrameStyle.Button, tone, false);
        var rt = (RectTransform)frame.transform;
        rt.sizeDelta = new Vector2(width, height);

        var hit = rt.gameObject.AddComponent<Image>();
        hit.color = Color.clear; // tiklama alani (gorunmez)
        var button = rt.gameObject.AddComponent<Button>();
        if (onClick != null) button.onClick.AddListener(() => onClick());

        var label = TempoCanvasFactory.Text(rt, text, TempoUITheme.FontRole.Text, UITokens.TypeBody, TempoUITheme.Ivory);
        TempoCanvasFactory.Stretch(label.rectTransform, 6f);
        label.fontStyle = FontStyles.Normal;
        if (kind == ButtonKind.Menu) label.fontSize = UITokens.TypeBody + 2f;

        var visual = rt.gameObject.AddComponent<TempoSelectableVisual>();
        visual.Init(kind, frame, label, button);
        return button;
    }

    // ---------------------------------------------------------------- sekme grubu

    /// <summary>Sekme grubu: tek secili; secim degisince <paramref name="onChanged"/> bir kez (ayni sekme yeniden: yok).</summary>
    public sealed class Tabs
    {
        public readonly List<TempoSelectableVisual> items = new List<TempoSelectableVisual>();
        public int Index { get; private set; } = -1;
        public event Action<int> OnChanged;

        public void Select(int i)
        {
            if (i == Index || i < 0 || i >= items.Count) return;
            Index = i;
            for (int k = 0; k < items.Count; k++) items[k].Selected = k == i;
            OnChanged?.Invoke(i);
        }
    }

    public static Tabs TabGroup(Transform parent, string[] labels, float width = 180f, float height = 46f, float gap = 8f)
    {
        var tabs = new Tabs();
        var row = TempoCanvasFactory.Rect("Tabs", parent);
        row.sizeDelta = new Vector2(labels.Length * (width + gap) - gap, height);
        for (int i = 0; i < labels.Length; i++)
        {
            int idx = i;
            Button b = Button(row, labels[i], ButtonKind.Secondary, () => tabs.Select(idx), width, height);
            TempoCanvasFactory.Place((RectTransform)b.transform, i * (width + gap), 0f, width, height);
            tabs.items.Add(b.GetComponent<TempoSelectableVisual>());
        }
        tabs.Select(0);
        return tabs;
    }

    // ---------------------------------------------------------------- kart ve rozet

    public enum Badge { None, Active, Candidate, Locked, Sealed, Equipped, New }

    public static string BadgeText(Badge b)
    {
        switch (b)
        {
            case Badge.Active: return "Etkin";
            case Badge.Candidate: return "Aday";
            case Badge.Locked: return "Kilitli";
            case Badge.Sealed: return "Mühürlü";
            case Badge.Equipped: return "Kuşanılan";
            case Badge.New: return "Yeni";
            default: return string.Empty;
        }
    }

    public static Color BadgeColor(Badge b)
    {
        switch (b)
        {
            case Badge.Active: return TempoUITheme.Gold;
            case Badge.Candidate: return TempoUITheme.VioletSoft;
            case Badge.Equipped: return TempoUITheme.Cyan;
            case Badge.Sealed: return TempoUITheme.Crimson;
            case Badge.New: return TempoUITheme.GoldBright;
            default: return TempoUITheme.TextDim;
        }
    }

    /// <summary>Kart: ikon yuvasi, baslik, alt satir, sag deger, durum rozeti. Secili = altin + sol elmas; kusanilan = camgobegi.</summary>
    public static TempoSelectableVisual Card(Transform parent, string title, string subtitle, string value, Badge badge,
        string iconInitials = null, float width = 420f, float height = 84f)
    {
        var frame = TempoFrame.Create(parent, "Card " + title, FrameStyle.Button, FrameTone.Default, false);
        var rt = (RectTransform)frame.transform;
        rt.sizeDelta = new Vector2(width, height);
        var hit = rt.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        var button = rt.gameObject.AddComponent<Button>();

        IconPlaceholder(rt, iconInitials ?? Initials(title), new Vector2(14f, 0f), height - 24f);
        var t = TempoCanvasFactory.Text(rt, title, TempoUITheme.FontRole.Text, UITokens.TypeBody, TempoUITheme.Ivory, TextAlignmentOptions.Left, "Title");
        TempoCanvasFactory.Place(t.rectTransform, height, 12f, width - height - 120f, 30f);
        var s = TempoCanvasFactory.Text(rt, subtitle, TempoUITheme.FontRole.Text, UITokens.TypeHelper - 2f, TempoUITheme.TextDim, TextAlignmentOptions.Left, "Subtitle");
        TempoCanvasFactory.Place(s.rectTransform, height, 44f, width - height - 120f, 26f);
        if (!string.IsNullOrEmpty(value))
        {
            var v = TempoCanvasFactory.Text(rt, value, TempoUITheme.FontRole.Text, UITokens.TypeBody, TempoUITheme.GoldBright, TextAlignmentOptions.Right, "Value");
            TempoCanvasFactory.Place(v.rectTransform, width - 116f, 12f, 100f, 30f);
        }
        if (badge != Badge.None)
        {
            var bt = TempoCanvasFactory.Text(rt, TurkishCase.Upper(BadgeText(badge)), TempoUITheme.FontRole.Text, UITokens.TypeFootnote - 2f,
                BadgeColor(badge), TextAlignmentOptions.Right, "Badge");
            bt.characterSpacing = 3f;
            TempoCanvasFactory.Place(bt.rectTransform, width - 136f, 48f, 120f, 22f);
        }

        var visual = rt.gameObject.AddComponent<TempoSelectableVisual>();
        visual.Init(ButtonKind.Secondary, frame, t, button);
        // Kilit simgesi ikon yuvasinin sag alt kosesinde (ikonun ustune binmez).
        float icon = height - 24f;
        visual.SetLockGlyph(new Vector2(0f, 0.5f), new Vector2(14f + icon - 4f, -icon * 0.5f + 6f), 16f);
        if (badge == Badge.Locked) visual.Locked = true;
        if (badge == Badge.Equipped) frame.SetStateLayers(0, 0, 0, 0, TempoUITheme.Cyan, TempoUITheme.WithAlpha(TempoUITheme.Cyan, 0.5f));
        return visual;
    }

    /// <summary>Eksik ikon her zaman gorunur yer tutucudur (ad bas harfi + cerceve); bos Image ya da sahte ikon yok.</summary>
    /// <summary>
    /// Arama alani (UI-03): kit cercevesi, yer tutucu metin, her harfte onChanged. Duzen grubunda 44 birim yukseklik alir.
    /// </summary>
    public static TMPro.TMP_InputField SearchField(Transform parent, string placeholder, Action<string> onChanged, float width = 320f)
    {
        var frame = TempoFrame.Create(parent, "Search", FrameStyle.Compact, FrameTone.Default, false);
        var rt = (RectTransform)frame.transform;
        rt.sizeDelta = new Vector2(width, 44f);
        frame.gameObject.AddComponent<LayoutElement>().minHeight = 44f;
        var area = TempoCanvasFactory.Rect("TextArea", rt);
        TempoCanvasFactory.Stretch(area);
        area.offsetMin = new Vector2(14f, 6f);
        area.offsetMax = new Vector2(-14f, -6f);
        area.gameObject.AddComponent<RectMask2D>();
        var ph = TempoCanvasFactory.Text(area, placeholder, TempoUITheme.FontRole.Text, UITokens.TypeHelper, TempoUITheme.TextDim, TMPro.TextAlignmentOptions.MidlineLeft, "Placeholder");
        ph.fontStyle = TMPro.FontStyles.Italic;
        TempoCanvasFactory.Stretch(ph.rectTransform);
        var txt = TempoCanvasFactory.Text(area, "", TempoUITheme.FontRole.Text, UITokens.TypeHelper, TempoUITheme.Ivory, TMPro.TextAlignmentOptions.MidlineLeft, "Text");
        TempoCanvasFactory.Stretch(txt.rectTransform);
        var input = frame.gameObject.AddComponent<TMPro.TMP_InputField>();
        input.textViewport = area;
        input.textComponent = txt;
        input.placeholder = ph;
        input.targetGraphic = frame.Graphic;
        input.lineType = TMPro.TMP_InputField.LineType.SingleLine;
        if (onChanged != null) input.onValueChanged.AddListener(v => onChanged(v));
        return input;
    }

    public static RectTransform IconPlaceholder(Transform parent, string initials, Vector2 pos, float size)
    {
        var f = TempoFrame.Create(parent, "IconSlot", FrameStyle.Compact, FrameTone.Default, false);
        var rt = (RectTransform)f.transform;
        TempoCanvasFactory.Anchor(rt, new Vector2(0f, 0.5f), pos, new Vector2(size, size));
        rt.pivot = new Vector2(0f, 0.5f);
        var t = TempoCanvasFactory.Text(rt, initials, TempoUITheme.FontRole.Title, size * 0.38f, TempoUITheme.TextDim);
        TempoCanvasFactory.Stretch(t.rectTransform);
        return rt;
    }

    public static string Initials(string s)
    {
        if (string.IsNullOrEmpty(s)) return "?";
        string[] parts = s.Split(' ');
        string a = parts[0].Substring(0, 1);
        string b = parts.Length > 1 && parts[1].Length > 0 ? parts[1].Substring(0, 1) : string.Empty;
        return TurkishCase.Upper(a + b);
    }

    // ---------------------------------------------------------------- ilerleme aileleri

    /// <summary>Segmentli ilerleme (Tempo kilici bu ailenin disindadir; ozgun bilesendir).</summary>
    public static RectTransform ProgressSegments(Transform parent, int count, int filled, Color color, float width = 300f, float height = 12f)
    {
        var row = TempoCanvasFactory.Rect("ProgressSegments", parent);
        row.sizeDelta = new Vector2(width, height);
        float gap = 4f, w = (width - gap * (count - 1)) / count;
        for (int i = 0; i < count; i++)
        {
            var img = TempoCanvasFactory.Image(row, "Seg" + i, TempoUITheme.RoundedBox, i < filled ? color : TempoUITheme.WithAlpha(TempoUITheme.SteelDark, 0.6f));
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 2f;
            TempoCanvasFactory.Place(img.rectTransform, i * (w + gap), 0f, w, height);
        }
        return row;
    }

    public static RectTransform ProgressDiamonds(Transform parent, int count, int filled, Color color, float size = 18f)
    {
        var row = TempoCanvasFactory.Rect("ProgressDiamonds", parent);
        row.sizeDelta = new Vector2(count * (size + 8f), size);
        for (int i = 0; i < count; i++)
        {
            var img = TempoCanvasFactory.Image(row, "D" + i, UIGlyphs.Get(UIGlyphs.Kind.Diamond),
                i < filled ? color : TempoUITheme.WithAlpha(TempoUITheme.SteelDark, 0.8f));
            TempoCanvasFactory.Place(img.rectTransform, i * (size + 8f), 0f, size, size);
        }
        return row;
    }

    /// <summary>Halka (sure/bekleme): Image.Filled radial.</summary>
    public static Image ProgressRing(Transform parent, float fill01, Color color, float size = 56f)
    {
        var bg = TempoCanvasFactory.Image(parent, "RingBg", UIGlyphs.Get(UIGlyphs.Kind.Ring), TempoUITheme.WithAlpha(TempoUITheme.SteelDark, 0.7f));
        bg.rectTransform.sizeDelta = new Vector2(size, size);
        var fg = TempoCanvasFactory.Image(bg.rectTransform, "Ring", UIGlyphs.Get(UIGlyphs.Kind.Ring), color);
        TempoCanvasFactory.Stretch(fg.rectTransform);
        fg.type = Image.Type.Filled;
        fg.fillMethod = Image.FillMethod.Radial360;
        fg.fillOrigin = (int)Image.Origin360.Top;
        fg.fillClockwise = true;
        fg.fillAmount = Mathf.Clamp01(fill01);
        return bg;
    }

    public static Image ProgressLine(Transform parent, float fill01, Color color, float width = 300f, float height = 6f)
    {
        var bg = TempoCanvasFactory.Image(parent, "LineBg", TempoUITheme.RoundedBox, TempoUITheme.WithAlpha(TempoUITheme.SteelDark, 0.6f));
        bg.type = Image.Type.Sliced;
        bg.pixelsPerUnitMultiplier = 4f;
        bg.rectTransform.sizeDelta = new Vector2(width, height);
        var fg = TempoCanvasFactory.Image(bg.rectTransform, "Line", TempoUITheme.RoundedBox, color);
        fg.type = Image.Type.Sliced;
        fg.pixelsPerUnitMultiplier = 4f;
        fg.rectTransform.anchorMin = Vector2.zero;
        fg.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fill01), 1f);
        fg.rectTransform.offsetMin = fg.rectTransform.offsetMax = Vector2.zero;
        return bg;
    }

    // ---------------------------------------------------------------- bildirim (toast)

    public enum ToastKind { Success, Resource, Failure, Codex, Warning, NewTrial }

    public static TempoFrame Toast(Transform parent, ToastKind kind, string title, string body, float width = 380f)
    {
        FrameStyle style = kind == ToastKind.Failure ? FrameStyle.Critical : kind == ToastKind.Success ? FrameStyle.Success
            : kind == ToastKind.Codex ? FrameStyle.Narrative : FrameStyle.Compact;
        var f = TempoFrame.Create(parent, "Toast " + kind, style, FrameTone.Default, false);
        var rt = (RectTransform)f.transform;
        rt.sizeDelta = new Vector2(width, 72f);
        UIGlyphs.Kind g = kind == ToastKind.Failure ? UIGlyphs.Kind.Cross : kind == ToastKind.Warning ? UIGlyphs.Kind.Warning
            : kind == ToastKind.Success ? UIGlyphs.Kind.Check : kind == ToastKind.Codex ? UIGlyphs.Kind.Info : UIGlyphs.Kind.Diamond;
        Color c = kind == ToastKind.Failure ? TempoUITheme.Crimson : kind == ToastKind.Warning ? TempoUITheme.Warning
            : kind == ToastKind.Resource ? TempoUITheme.Cyan : kind == ToastKind.NewTrial ? TempoUITheme.VioletSoft : TempoUITheme.GoldBright;
        var icon = TempoCanvasFactory.Image(rt, "Icon", UIGlyphs.Get(g), c);
        TempoCanvasFactory.Anchor(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(30f, 30f));
        icon.rectTransform.pivot = new Vector2(0f, 0.5f);
        var t = TempoCanvasFactory.Text(rt, title, TempoUITheme.FontRole.Text, UITokens.TypeHelper, c, TextAlignmentOptions.Left, "Title");
        TempoCanvasFactory.Place(t.rectTransform, 62f, 10f, width - 76f, 26f);
        var b = TempoCanvasFactory.Text(rt, body, TempoUITheme.FontRole.Text, UITokens.TypeFootnote, TempoUITheme.TextMuted, TextAlignmentOptions.Left, "Body");
        TempoCanvasFactory.Place(b.rectTransform, 62f, 38f, width - 76f, 24f);
        return f;
    }

    // ---------------------------------------------------------------- baslik

    /// <summary>Bolum basligi: serif + iki yanda ince altin ayirici.</summary>
    public static RectTransform SectionTitle(Transform parent, string text, float width, float size = UITokens.TypeSection - 6f)
    {
        var rt = TempoCanvasFactory.Rect("Section " + text, parent);
        rt.sizeDelta = new Vector2(width, size + 10f);
        var t = TempoCanvasFactory.Text(rt, text, TempoUITheme.FontRole.Title, size, TempoUITheme.Ivory);
        TempoCanvasFactory.Stretch(t.rectTransform);
        float lineW = Mathf.Max(0f, (width - t.preferredWidth) * 0.5f - 24f);
        if (lineW > 8f)
        {
            var l = TempoCanvasFactory.Image(rt, "LineL", null, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.55f));
            TempoCanvasFactory.Anchor(l.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(lineW, 1f));
            l.rectTransform.pivot = new Vector2(0f, 0.5f);
            var r = TempoCanvasFactory.Image(rt, "LineR", null, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.55f));
            TempoCanvasFactory.Anchor(r.rectTransform, new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(lineW, 1f));
            r.rectTransform.pivot = new Vector2(1f, 0.5f);
        }
        return rt;
    }
}
