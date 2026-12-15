using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Atolye pencerelerinin (Dukkan terazisi, Demirci kirik hatti, Istatistik beden haritasi) ortak cizim ve kutu yardimcilari.
/// Sahne cizimleri boyutsuz bir dugume gore, y asagi dogru birimle yerlesir (AtelierStage.Origin). Yan sutun kutulari
/// dikey yerlesim gruplariyla kurulur. Renkler TempoUITheme'den; altin ve celik buraya ozgudur.
/// </summary>
public static class AtelierKit
{
    public static readonly Color Ink = TempoUITheme.Hex(0x0A0A0D);
    public static readonly Color Panel = TempoUITheme.Hex(0x121117);
    public static readonly Color Raised = TempoUITheme.Hex(0x1A1822);
    public static readonly Color Edge = TempoUITheme.Hex(0x2A2733);
    public static readonly Color Fore = TempoUITheme.Hex(0xECEBF2);
    public static readonly Color Dim = TempoUITheme.Hex(0xA3A0B0);
    public static readonly Color Violet = TempoUITheme.Violet;
    public static readonly Color VioletSoft = TempoUITheme.VioletSoft;
    public static readonly Color Cyan = TempoUITheme.Cyan;
    public static readonly Color Crimson = TempoUITheme.Crimson;
    public static readonly Color Gold = TempoUITheme.Hex(0xE8B64C);
    public static readonly Color GoldDark = TempoUITheme.Hex(0x8A6A24);
    public static readonly Color Good = TempoUITheme.Hex(0x4ADE80);
    public static readonly Color Steel = TempoUITheme.Hex(0xB9B6C6);
    public static readonly Color Shadow = TempoUITheme.Hex(0x2B2735);
    public static readonly Color Figure = TempoUITheme.Hex(0x2A2638);

    public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

    // ---------------------------------------------------------------- yordamsal sekiller

    private static Sprite circle, ring, coin;

    /// <summary>Kenari yumusak dolu daire (64 px).</summary>
    public static Sprite Circle => circle != null ? circle : (circle = MakeDisc(64, 0f));

    /// <summary>Halka (64 px, kalinlik yaricapin ~%22'si); Filled/Radial360 ile ilerleme cizer.</summary>
    public static Sprite Ring => ring != null ? ring : (ring = MakeDisc(64, 0.78f));

    /// <summary>
    /// UI-03C altin simgesi (96 px, yordamsal): koyu altin kenar, parlak yuz, ic halka ve ust-sol isik. Fontlarda altin
    /// gliphi yok ("◆" Cinzel/Liberation'da kare cikiyordu); kese ve bedel satirlari bu gorseli kullanir. Nihai P23
    /// para gorseli gelince yalniz bu ozellik degisir.
    /// </summary>
    public static Sprite Coin => coin != null ? coin : (coin = MakeCoin(96));

    private static Sprite MakeCoin(int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "AtelierCoin", wrapMode = TextureWrapMode.Clamp };
        float r = size * 0.5f;
        Color rim = GoldDark, face = Gold, light = TempoUITheme.Hex(0xFFE3A0), groove = TempoUITheme.Hex(0xB8892E);
        Color32[] px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r, d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(r - d);
                Color c = d > r * 0.86f ? rim : face;
                if (d > r * 0.62f && d < r * 0.70f) c = groove;                       // ic halka
                float lit = Mathf.Clamp01((-dx + dy) / (r * 1.4f));                    // ust-sol isik
                if (d <= r * 0.86f) c = Color.Lerp(c, light, lit * 0.45f);
                c.a = a;
                px[y * size + x] = c;
            }
        t.SetPixels32(px);
        t.Apply(false, true);
        return Sprite.Create(t, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite MakeDisc(int size, float inner01)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "AtelierDisc", wrapMode = TextureWrapMode.Clamp };
        float r = size * 0.5f;
        Color32[] px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                float a = Mathf.Clamp01(r - d);                                  // dis kenar
                if (inner01 > 0f) a = Mathf.Min(a, Mathf.Clamp01(d - r * inner01)); // ic kenar
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        t.SetPixels32(px);
        t.Apply(false, true);
        return Sprite.Create(t, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    // ---------------------------------------------------------------- sahne dugumleri (y asagi)

    /// <summary>Boyutsuz dugum; cocuklari bu noktaya gore yerlesir. Donme/kaydirma icin.</summary>
    public static RectTransform Node(RectTransform parent, string name, float x, float y)
    {
        RectTransform rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = Vector2.zero;
        rt.anchoredPosition = new Vector2(x, -y);
        return rt;
    }

    private static Image Shape(RectTransform parent, string name, Sprite sprite, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        return img;
    }

    /// <summary>Sol ust kosesi (x, y) olan dikdortgen.</summary>
    public static Image Rect(RectTransform parent, float x, float y, float w, float h, Color color, string name = "Rect")
    {
        Image img = Shape(parent, name, null, color);
        img.rectTransform.pivot = new Vector2(0f, 1f);
        img.rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, w), Mathf.Max(0f, h));
        img.rectTransform.anchoredPosition = new Vector2(x, -y);
        return img;
    }

    /// <summary>Merkezi (cx, cy) olan elips (rx = ry ise daire).</summary>
    public static Image Ellipse(RectTransform parent, float cx, float cy, float rx, float ry, Color color, string name = "Ellipse")
    {
        Image img = Shape(parent, name, Circle, color);
        img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        img.rectTransform.sizeDelta = new Vector2(rx * 2f, ry * 2f);
        img.rectTransform.anchoredPosition = new Vector2(cx, -cy);
        return img;
    }

    /// <summary>Merkezi (cx, cy) olan, kenarlari kosegen duran kare (elmas): uc, kesik ve esya isareti.</summary>
    public static Image Diamond(RectTransform parent, float cx, float cy, float size, Color color, string name = "Diamond")
    {
        Image img = Shape(parent, name, null, color);
        img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        img.rectTransform.sizeDelta = new Vector2(size, size);
        img.rectTransform.anchoredPosition = new Vector2(cx, -cy);
        img.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
        return img;
    }

    /// <summary>(x1, y1)'den (x2, y2)'ye cizgi.</summary>
    public static Image Line(RectTransform parent, float x1, float y1, float x2, float y2, float width, Color color, string name = "Line")
    {
        Image img = Shape(parent, name, null, color);
        RectTransform rt = img.rectTransform;
        rt.pivot = new Vector2(0f, 0.5f);
        float dx = x2 - x1, dy = y2 - y1;
        rt.sizeDelta = new Vector2(Mathf.Sqrt(dx * dx + dy * dy), width);
        rt.anchoredPosition = new Vector2(x1, -y1);
        rt.localEulerAngles = new Vector3(0f, 0f, -Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
        return img;
    }

    /// <summary>Kesik cizgi (hayalet silah): parca ve bosluk uzunluklari birim cinsinden.</summary>
    public static void Dashed(RectTransform parent, float x1, float y1, float x2, float y2, float width, Color color, float dash = 7f, float gap = 5f)
    {
        float len = Mathf.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
        if (len <= 0.01f) return;
        float ux = (x2 - x1) / len, uy = (y2 - y1) / len;
        for (float t = 0f; t < len; t += dash + gap)
        {
            float e = Mathf.Min(len, t + dash);
            Line(parent, x1 + ux * t, y1 + uy * t, x1 + ux * e, y1 + uy * e, width, color, "Dash");
        }
    }

    /// <summary>Halka; fill 0..1 ilerleme (saat yonunde, tepeden).</summary>
    public static Image RingShape(RectTransform parent, float cx, float cy, float r, Color color, float fill = 1f)
    {
        Image img = Shape(parent, "Ring", Ring, color);
        img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        img.rectTransform.sizeDelta = new Vector2(r * 2f, r * 2f);
        img.rectTransform.anchoredPosition = new Vector2(cx, -cy);
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Radial360;
        img.fillOrigin = (int)Image.Origin360.Top;
        img.fillClockwise = true;
        img.fillAmount = Mathf.Clamp01(fill);
        return img;
    }

    /// <summary>
    /// Yazi; (x, y) satirin ortasi. align: -1 sola dayali (x sol kenar), 0 ortali, 1 saga dayali (x sag kenar).
    /// </summary>
    public static TextMeshProUGUI Label(RectTransform parent, float x, float y, string text, float size, Color color, int align = 0,
        bool bold = false, TempoUITheme.FontRole role = TempoUITheme.FontRole.Body, float width = 360f)
    {
        GameObject go = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
        TMP_FontAsset font = TempoUITheme.GetFont(role);
        if (font != null) t.font = font;
        t.richText = true;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        t.alignment = align < 0 ? TextAlignmentOptions.MidlineLeft : align > 0 ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.Midline;
        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(align < 0 ? 0f : align > 0 ? 1f : 0.5f, 0.5f);
        rt.sizeDelta = new Vector2(width, size * 1.6f);
        rt.anchoredPosition = new Vector2(x, -y);
        return t;
    }

    public static void Clear(Transform node)
    {
        for (int i = node.childCount - 1; i >= 0; i--)
        {
            GameObject c = node.GetChild(i).gameObject;
            c.SetActive(false);
            Object.Destroy(c);
        }
    }

    // ---------------------------------------------------------------- pencere iskeleti

    /// <summary>
    /// Tam ekran kabuk: baslik ve kapatma, solda cizim sahnesi (en-boy korunur), sagda kaydirilabilir kutu sutunu.
    /// Donen sahnenin Origin'ine cizilir; aside'a kutular eklenir.
    /// </summary>
    /// <summary>
    /// UI-03B atolye kabugu: Faz 1 konseptlerinin uc sutunlu hiyerarsisi. Baslik solda, sekme yuvasi (Tabs) ortada, kese sagda.
    /// SceneListDetail: sahne | liste | ayrinti (Dukkan, Envanter). ListSceneDetail: liste | sahne | ayrinti (Demirci).
    /// Sahne sutunu cizim sahnesini (AtelierStage) tasir; liste ve ayrinti sutunlari bagimsiz kayar.
    /// </summary>
    /// <summary>UI-03C P25: kabugun icine ekran atmosferi (uzak plan, sis, kenar dekoru); cerceve ustte kalir.</summary>
    public static void Atmosphere(AtelierShell shell, string screen)
    {
        RectTransform back = UIScreenArt.Backdrop(shell.Shell, screen, TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.3f));
        if (back == null) return;
        back.SetAsFirstSibling();
        Transform frame = shell.Shell.Find("Frame");
        if (frame != null) frame.SetSiblingIndex(1); // sutun kutulari (koyu panel) metin kontrastini korur
    }

    public static AtelierShell BuildShell(Transform host, Canvas canvas, string title, UnityAction onClose, Vector2 stageSize, AtelierColumns columns)
    {
        var shellOut = new AtelierShell();
        ModalUIRuntimeUtility.EnsureFullscreenCanvas(canvas);
        RectTransform overlay = ModalUIRuntimeUtility.CreateOrGetOverlayRoot(host, "ModalOverlay");
        shellOut.Overlay = overlay;
        // UI-03C-R: kabuk ekrani neredeyse tam kaplar (konseptlerde sahne kenardan kenara); ic kart hissi azalir.
        RectTransform shell = ModalUIRuntimeUtility.CreateCard(overlay, "AtelierShell", Panel,
            new Vector2(0.008f, 0.012f), new Vector2(0.992f, 0.988f), Vector2.zero, Vector2.zero);
        var shellImg = shell.GetComponent<Image>();
        shellImg.sprite = null;
        shellImg.color = TempoUITheme.WithAlpha(TempoUITheme.Obsidian, 0.98f);
        var shellFrame = TempoFrame.Create(shell, "Frame", FrameStyle.Main, FrameTone.Default, true);
        TempoCanvasFactory.Stretch((RectTransform)shellFrame.transform);
        shellFrame.transform.SetAsFirstSibling();
        shellOut.Shell = shell;

        RectTransform header = new GameObject("Header", typeof(RectTransform)).GetComponent<RectTransform>();
        header.SetParent(shell, false);
        header.anchorMin = new Vector2(0.018f, 0.905f);
        header.anchorMax = new Vector2(0.982f, 0.982f);
        header.offsetMin = header.offsetMax = Vector2.zero;
        shellOut.Header = header;
        TextMeshProUGUI titleText = ModalUIRuntimeUtility.CreateTitle(header, TurkishCase.Upper(title));
        titleText.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title);
        titleText.color = TempoUITheme.Ivory;
        titleText.characterSpacing = 4f;
        titleText.fontSize = Mathf.Max(titleText.fontSize, 38f);
        titleText.alignment = TextAlignmentOptions.MidlineLeft;
        shellOut.Title = titleText;
        ModalUIRuntimeUtility.CreateCloseButton(header, onClose);

        // Kese: konseptlerde sag ustte altin simgesi + bakiye; ekran Gold metnini yazar. UI-03C: simge metne yapisik
        // (yatay dizi saga yasli), "◆" glifi yerine gercek altin gorseli.
        RectTransform purse = new GameObject("Purse", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
        purse.SetParent(header, false);
        purse.anchorMin = purse.anchorMax = purse.pivot = new Vector2(1f, 0.5f);
        purse.anchoredPosition = new Vector2(-64f, 0f);
        purse.sizeDelta = new Vector2(0f, 40f);
        purse.GetComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        HorizontalLayoutGroup ph = purse.GetComponent<HorizontalLayoutGroup>();
        ph.spacing = 10f; ph.childAlignment = TextAnchor.MiddleRight;
        ph.childControlWidth = ph.childControlHeight = true;
        ph.childForceExpandWidth = ph.childForceExpandHeight = false;
        // UI-03C P23: Astra'nin altin yigini (216×140) kesede; yoksa prosedurel sikke.
        Sprite pile = UIScreenArt.Get("p23_gold");
        Image coinImg = TempoCanvasFactory.Image(purse, "Coin", pile != null ? pile : Coin, Color.white);
        coinImg.preserveAspect = true; coinImg.raycastTarget = false;
        LayoutElement ce = coinImg.gameObject.AddComponent<LayoutElement>();
        ce.minHeight = ce.preferredHeight = pile != null ? 36f : 30f;
        ce.minWidth = ce.preferredWidth = pile != null ? 56f : 30f;
        TextMeshProUGUI gold = TempoCanvasFactory.Text(purse, string.Empty, TempoUITheme.FontRole.Title, 26f, Gold, TextAlignmentOptions.MidlineRight, "PurseValue");
        gold.textWrappingMode = TextWrappingModes.NoWrap;
        shellOut.Gold = gold;

        // Sekme yuvasi: ortada; ekran TabGroup'u buraya takar.
        RectTransform tabSlot = new GameObject("TabSlot", typeof(RectTransform)).GetComponent<RectTransform>();
        tabSlot.SetParent(header, false);
        tabSlot.anchorMin = tabSlot.anchorMax = new Vector2(0.5f, 0.5f);
        tabSlot.sizeDelta = new Vector2(720f, 50f);
        shellOut.TabSlot = tabSlot;

        bool listFirst = columns == AtelierColumns.ListSceneDetail;
        // UI-03C-R: sahne sutunu baskin (Demirci %41, Dukkan/Envanter %37); liste ve ayrinti sutunlari esit nefes alir.
        Vector2 sceneX = listFirst ? new Vector2(0.238f, 0.652f) : new Vector2(0.016f, 0.386f);
        Vector2 listX = listFirst ? new Vector2(0.016f, 0.226f) : new Vector2(0.398f, 0.654f);
        Vector2 asideX = new Vector2(0.666f, 0.984f);

        RectTransform scene = new GameObject("Scene", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<RectTransform>();
        scene.SetParent(shell, false);
        scene.anchorMin = new Vector2(sceneX.x, 0.025f);
        scene.anchorMax = new Vector2(sceneX.y, 0.893f);
        scene.offsetMin = scene.offsetMax = Vector2.zero;
        Image sceneBg = scene.GetComponent<Image>();
        // UI-03C-R: sahne kutusu siyah levha degil; P25 atmosferi arkadan gorunur, cerceve yalniz sinir cizer.
        sceneBg.color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.16f);
        sceneBg.raycastTarget = false;
        var sceneFrame = TempoFrame.Create(scene, "Frame", FrameStyle.Sub, FrameTone.Default, false);
        TempoCanvasFactory.Stretch((RectTransform)sceneFrame.transform);
        shellOut.Scene = scene;

        RectTransform pad = new GameObject("StagePad", typeof(RectTransform)).GetComponent<RectTransform>();
        pad.SetParent(scene, false);
        pad.anchorMin = Vector2.zero;
        pad.anchorMax = Vector2.one;
        pad.offsetMin = new Vector2(16f, 16f);
        pad.offsetMax = new Vector2(-16f, -16f);
        shellOut.Stage = AtelierStage.Create(pad, "Stage", stageSize);

        shellOut.List = Column(shell, "List", listX);
        shellOut.Aside = Column(shell, "Aside", asideX);
        return shellOut;
    }

    private static RectTransform Column(RectTransform shell, string name, Vector2 x)
    {
        RectTransform side = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        side.SetParent(shell, false);
        side.anchorMin = new Vector2(x.x, 0.025f);
        side.anchorMax = new Vector2(x.y, 0.893f);
        side.offsetMin = side.offsetMax = Vector2.zero;
        RectTransform content = new GameObject(name + "Content", typeof(RectTransform)).GetComponent<RectTransform>();
        RectTransform viewport = ModalUIRuntimeUtility.CreateScrollableList(side, name + "Viewport", content);
        ModalUIRuntimeUtility.Stretch(viewport);
        viewport.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.02f); // tam saydam maske icerigi cizdirmez
        VerticalLayoutGroup v = content.GetComponent<VerticalLayoutGroup>();
        v.spacing = 14f;
        v.padding = new RectOffset(0, 6, 0, 8);
        return content;
    }

    /// <summary>Sekmeleri basligin ortasina takar.</summary>
    public static TempoWidgets.Tabs Tabs(AtelierShell shell, string[] labels, float width = 200f)
    {
        var tabs = TempoWidgets.TabGroup(shell.TabSlot, labels, width, 50f, 12f);
        foreach (var label in shell.TabSlot.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            // UI-03C-R: sekmeler Cinzel (konseptlerde sekme adi baslik dilinde).
            label.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title);
            label.fontSize = Mathf.Max(label.fontSize, 21f);
        }
        var row = (RectTransform)shell.TabSlot.Find("Tabs");
        if (row != null)
        {
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 0.5f);
            row.pivot = new Vector2(0.5f, 0.5f);
            row.anchoredPosition = Vector2.zero;
        }
        return tabs;
    }

    /// <summary>Kese metni: "12.480" (altin simgesi solunda ayri gorsel).</summary>
    public static string Purse(int gold) => Amount(gold);

    /// <summary>Turkce binlik ayiricili tutar: 12.480 (negatifte -1.240).</summary>
    public static string Amount(int gold) => gold.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));

    // ---------------------------------------------------------------- yan sutun kutulari

    /// <summary>Basligi kucuk, aralikli harflerle yazilan kutu; icerik dikey dizilir.</summary>
    public static RectTransform Box(RectTransform parent, string title, out TextMeshProUGUI titleText)
    {
        GameObject go = new GameObject("Box", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        // UI-03B: kisa kutularda metal alt cerceve kenarlari metnin ustune tasiyordu. Kutu artik ince bir levha
        // (obsidyen dolgu + soluk kenar); metal cerceve sutunlarda kalir, hiyerarsi oradan okunur.
        var plate = go.GetComponent<Image>();
        plate.sprite = TempoUITheme.RoundedBox; plate.type = Image.Type.Sliced;
        plate.color = TempoUITheme.WithAlpha(TempoUITheme.ObsidianHigh, 0.78f);
        plate.raycastTarget = false;
        var edge = TempoCanvasFactory.Image(go.transform, "Edge", TempoUITheme.RoundedFrame, TempoUITheme.WithAlpha(TempoUITheme.TextDim, 0.22f));
        edge.type = Image.Type.Sliced; edge.raycastTarget = false;
        TempoCanvasFactory.Stretch(edge.rectTransform);
        edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        VerticalLayoutGroup v = go.GetComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(22, 22, 16, 18);
        v.spacing = 8f;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        RectTransform rt = go.GetComponent<RectTransform>();
        titleText = title == null ? null : Text(rt, TurkishCase.Upper(title), 18f, TempoUITheme.Gold, false);
        if (titleText != null) { titleText.characterSpacing = 5f; titleText.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title); }
        return rt;
    }

    public static TextMeshProUGUI Text(RectTransform parent, string text, float size, Color color, bool bold = false, bool wrap = true)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
        TMP_FontAsset font = TempoUITheme.GetFont(TempoUITheme.FontRole.Body);
        if (font != null) t.font = font;
        t.richText = true;
        t.text = text;
        t.fontSize = Readable(size);
        t.color = color;
        t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        t.alignment = TextAlignmentOptions.TopLeft;
        go.GetComponent<LayoutElement>().minHeight = t.fontSize * 1.35f;
        return t;
    }

    /// <summary>
    /// UI-03C-R okunurluk tabani: 1920 referansinda 13–14 pt bilgi metni 1600 genislikte 11 px'e iniyordu. Kucuk etiketler
    /// 15 pt'nin altina dusmez, govde metni ~%12 buyur; buyuk basliklar oldugu gibi kalir.
    /// </summary>
    public static float Readable(float size) => size >= 22f ? size : Mathf.Max(15f, size * 1.12f);

    /// <summary>Iki ucu yasli satir (ad ... deger).</summary>
    public static void Pair(RectTransform parent, string left, string right, out TextMeshProUGUI leftText, out TextMeshProUGUI rightText)
    {
        RectTransform row = ModalUIRuntimeUtility.CreateRow(parent, "Pair", 30f);
        row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        leftText = Text(row, left, 16f, Fore, false, false);
        leftText.GetComponent<LayoutElement>().flexibleWidth = 1f;
        rightText = Text(row, right, 16f, Fore, true, false);
        rightText.alignment = TextAlignmentOptions.TopRight;
        rightText.GetComponent<LayoutElement>().flexibleWidth = 0f;
    }

    /// <summary>UI-03B: soluna P5 ikonu (yoksa bas harf) takilan Pair satiri (gereken malzemeler, tas).</summary>
    public static void IconPair(RectTransform parent, Sprite icon, string initials, string left, string right, out TextMeshProUGUI rightText)
    {
        Pair(parent, left, right, out TextMeshProUGUI l, out rightText);
        RectTransform row = (RectTransform)l.transform.parent;
        row.GetComponent<LayoutElement>().minHeight = 40f;
        PrependIcon(row, icon, initials, 36f);
    }

    /// <summary>Bir satirin basina ikon hucresi ekler (tas adimlayicisi gibi hazir satirlar icin).</summary>
    public static void PrependIcon(RectTransform row, Sprite icon, string initials, float size)
    {
        var cell = new GameObject("IconCell", typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
        cell.SetParent(row, false);
        cell.SetAsFirstSibling();
        var le = cell.GetComponent<LayoutElement>();
        le.minWidth = le.preferredWidth = size;
        le.minHeight = size;
        if (icon != null)
        {
            var img = TempoCanvasFactory.Image(cell, "Icon", icon, Color.white);
            img.preserveAspect = true;
            TempoCanvasFactory.Anchor(img.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
        }
        else
        {
            RectTransform ph = TempoWidgets.IconPlaceholder(cell, initials, Vector2.zero, size);
            ph.anchorMin = ph.anchorMax = ph.pivot = new Vector2(0.5f, 0.5f);
            ph.anchoredPosition = Vector2.zero;
        }
    }

    /// <summary>
    /// Secilebilir satir: solda nadirlik serit rengi, adi ve altinda soluk aciklama. Secili ise mor zemin.
    /// </summary>
    public static Button Chip(RectTransform parent, string title, string sub, Color accent, bool selected, bool enabled, UnityAction onClick)
        => Chip(parent, title, sub, accent, selected, enabled, onClick, null, null);

    /// <summary>
    /// Ikonlu satir (UI-03): ikon yoksa bas harf yer tutucusu (nadirlik renginde cerceve). Secili satir altin kenar alir.
    /// iconInitials null ise ikon sutunu hic acilmaz (eski cagrilar).
    /// </summary>
    public static Button Chip(RectTransform parent, string title, string sub, Color accent, bool selected, bool enabled, UnityAction onClick,
        Sprite icon, string iconInitials)
    {
        GameObject go = new GameObject("Chip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        Image bg = go.GetComponent<Image>();
        bg.color = selected ? Color.Lerp(TempoUITheme.ObsidianHigh, TempoUITheme.Gold, 0.10f) : TempoUITheme.WithAlpha(TempoUITheme.ObsidianHigh, 0.92f);
        if (selected)
        {
            var edge = new GameObject("Selected", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement)).GetComponent<Image>();
            edge.transform.SetParent(go.transform, false);
            edge.GetComponent<LayoutElement>().ignoreLayout = true;
            edge.sprite = TempoUITheme.RoundedFrame; edge.type = Image.Type.Sliced;
            edge.color = TempoUITheme.WithAlpha(TempoUITheme.GoldBright, 0.9f);
            edge.raycastTarget = false;
            TempoCanvasFactory.Stretch(edge.rectTransform);
        }
        HorizontalLayoutGroup h = go.GetComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(0, 10, 0, 0);
        h.spacing = 10f;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;
        go.GetComponent<LayoutElement>().minHeight = string.IsNullOrEmpty(sub) ? 44f : 60f;

        Image bar = new GameObject("Accent", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement)).GetComponent<Image>();
        bar.transform.SetParent(go.transform, false);
        bar.color = accent;
        bar.raycastTarget = false;
        LayoutElement barLe = bar.GetComponent<LayoutElement>();
        barLe.minWidth = barLe.preferredWidth = 4f;

        if (icon != null || iconInitials != null)
        {
            // UI-03C-R: konseptlerde liste satiri ikonu baskin (64 px); satir 78 px.
            go.GetComponent<LayoutElement>().minHeight = 78f;
            RectTransform cell = new GameObject("IconCell", typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
            cell.SetParent(go.transform, false);
            LayoutElement ce = cell.GetComponent<LayoutElement>();
            ce.minWidth = ce.preferredWidth = 70f;
            if (icon != null)
            {
                var img = TempoCanvasFactory.Image(cell, "Icon", icon, Color.white);
                img.preserveAspect = true;
                TempoCanvasFactory.Anchor(img.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
            }
            else
            {
                RectTransform ph = TempoWidgets.IconPlaceholder(cell, iconInitials, Vector2.zero, 56f);
                ph.anchorMin = ph.anchorMax = ph.pivot = new Vector2(0.5f, 0.5f);
                ph.anchoredPosition = Vector2.zero;
                var initials = ph.GetComponentInChildren<TextMeshProUGUI>();
                if (initials != null) initials.color = accent;
            }
        }

        RectTransform col = new GameObject("Col", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement)).GetComponent<RectTransform>();
        col.SetParent(go.transform, false);
        col.GetComponent<LayoutElement>().flexibleWidth = 1f;
        VerticalLayoutGroup v = col.GetComponent<VerticalLayoutGroup>();
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        v.childAlignment = TextAnchor.MiddleLeft;
        v.padding = new RectOffset(0, 0, 6, 6);
        TextMeshProUGUI head = Text(col, title, 19f, enabled ? Fore : Dim, false, false);
        head.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title); // UI-03C-R: esya/silah adi Cinzel
        if (!string.IsNullOrEmpty(sub)) Text(col, sub, 14f, Dim, false, false);

        Button b = go.GetComponent<Button>();
        b.targetGraphic = bg;
        b.interactable = enabled;
        ColorBlock cb = b.colors;
        cb.highlightedColor = new Color(1.25f, 1.25f, 1.3f, 1f);
        cb.disabledColor = new Color(1f, 1f, 1f, 0.45f);
        b.colors = cb;
        if (onClick != null) b.onClick.AddListener(onClick);
        return b;
    }

    /// <summary>
    /// UI-03B satir rozeti: sag kenarda kucuk hap ("KUŞANILMIŞ", "SEÇİLİ", "YENİ"). Satir duzenine katilmaz; secili kenar ve
    /// rozet ayri durumlardir: secim gecici aday, rozet kalici durumdur.
    /// </summary>
    public static void Badge(Button chip, string text, Color color)
    {
        if (chip == null || string.IsNullOrEmpty(text)) return;
        var pill = new GameObject("Badge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
        pill.transform.SetParent(chip.transform, false);
        pill.GetComponent<LayoutElement>().ignoreLayout = true;
        var img = pill.GetComponent<Image>();
        img.sprite = TempoUITheme.RoundedFrame; img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;
        var rt = (RectTransform)pill.transform;
        // UI-03C-R: rozet sag alt kosede; uzun Cinzel adinin ("Yetim Çelik +1") ustune binmez.
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-10f, 9f);
        var t = TempoCanvasFactory.Text(rt, TurkishCase.Upper(text), TempoUITheme.FontRole.Text, 12.5f, color, TextAlignmentOptions.Center, "Label");
        t.characterSpacing = 2f;
        TempoCanvasFactory.Stretch(t.rectTransform);
        rt.sizeDelta = new Vector2(Mathf.Max(72f, t.GetPreferredValues(TurkishCase.Upper(text)).x + 20f), 26f);
    }

    /// <summary>UI-03C-R: ikonlu satiri buyutur (satir yuksekligi ve ikon kenari); vitrin listeleri icin.</summary>
    public static void Enlarge(Button chip, float height, float icon)
    {
        if (chip == null) return;
        var le = chip.GetComponent<LayoutElement>();
        if (le != null) le.minHeight = le.preferredHeight = height;
        Transform cell = chip.transform.Find("IconCell");
        if (cell == null) return;
        var ce = cell.GetComponent<LayoutElement>();
        if (ce != null) ce.minWidth = ce.preferredWidth = icon + 6f;
        foreach (RectTransform c in cell) c.sizeDelta = new Vector2(icon, icon);
    }

    /// <summary>Kutunun ana eylem dugmesi.</summary>
    public static Button Act(RectTransform parent, string label, UnityAction onClick, out TextMeshProUGUI text)
    {
        // UI-03: kit birincil dugmesi (durumlar TempoSelectableVisual'dan; devre disi gercekten soluk).
        // UI-03C: baskin CTA: daha yuksek, Cinzel ve buyuk etiket; parlama eklenmez (normal durumda neon artmaz).
        Button b = TempoWidgets.Button(parent, label, ButtonKind.Primary, () => onClick?.Invoke(), 320f, ActHeight);
        b.gameObject.name = "Act";
        LayoutElement le = b.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = ActHeight;
        text = b.GetComponent<TempoSelectableVisual>().Label;
        text.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title);
        text.fontSize = 25f;
        text.characterSpacing = 2f;
        return b;
    }

    /// <summary>Ikincil dugme (siralama gibi yardimci eylemler): birincilden alcak ve sade; CTA ile yarismaz.</summary>
    public static Button SecondaryAct(RectTransform parent, string label, UnityAction onClick, out TextMeshProUGUI text)
    {
        Button b = TempoWidgets.Button(parent, label, ButtonKind.Secondary, () => onClick?.Invoke(), 320f, 40f);
        b.gameObject.name = "SecondaryAct";
        LayoutElement le = b.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 40f;
        text = b.GetComponent<TempoSelectableVisual>().Label;
        text.fontSize = 15f;
        return b;
    }

    public const float ActHeight = 70f;

    /// <summary>[-] deger [+] adimlayici; solunda ad.</summary>
    public static void Stepper(RectTransform parent, string label, UnityAction minus, UnityAction plus,
        out TextMeshProUGUI value, out Button minusButton, out Button plusButton, out GameObject row)
    {
        RectTransform r = ModalUIRuntimeUtility.CreateRow(parent, "Stepper", 40f);
        r.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        r.GetComponent<HorizontalLayoutGroup>().spacing = 8f;
        row = r.gameObject;
        TextMeshProUGUI l = Text(r, label, 16f, Fore, false, false);
        l.GetComponent<LayoutElement>().flexibleWidth = 1f;
        minusButton = Small(r, "−", minus);
        value = Text(r, "0", 16f, Fore, true, false);
        value.alignment = TextAlignmentOptions.Center;
        value.GetComponent<LayoutElement>().minWidth = 56f;
        plusButton = Small(r, "+", plus);
    }

    private static Button Small(RectTransform parent, string label, UnityAction onClick)
    {
        GameObject go = new GameObject("Step", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        Image bg = go.GetComponent<Image>();
        bg.color = Raised;
        LayoutElement le = go.GetComponent<LayoutElement>();
        le.minWidth = le.preferredWidth = 42f;
        le.minHeight = 36f;
        TextMeshProUGUI t = Text(go.GetComponent<RectTransform>(), label, 18f, Fore, true, false);
        t.alignment = TextAlignmentOptions.Center;
        ModalUIRuntimeUtility.Stretch(t.rectTransform);
        Object.Destroy(t.GetComponent<LayoutElement>());
        Button b = go.GetComponent<Button>();
        b.targetGraphic = bg;
        b.onClick.AddListener(onClick);
        return b;
    }

    public static Color ItemColor(ItemRarity rarity)
    {
        switch (rarity)
        {
            case ItemRarity.Nadir: return Cyan;
            case ItemRarity.Destansi: return VioletSoft;
            case ItemRarity.Efsanevi: return Gold;
            case ItemRarity.Mitik: return Crimson;
            default: return TempoUITheme.Hex(0xC9C6D4);
        }
    }

    public static Color WeaponColor(WeaponRarity rarity)
    {
        switch (rarity)
        {
            case WeaponRarity.Nadir: return Cyan;
            case WeaponRarity.Destansi: return VioletSoft;
            case WeaponRarity.Efsanevi: return Gold;
            case WeaponRarity.Mitik: return Crimson;
            default: return TempoUITheme.Hex(0xC9C6D4);
        }
    }

    /// <summary>Kalici ve kosu envanterinin birlesik sayimi (siralama ilk gorulus).</summary>
    public static List<KeyValuePair<string, int>> InventoryCounts()
    {
        Dictionary<string, int> counts = new Dictionary<string, int>();
        List<string> order = new List<string>();
        foreach (InventoryState inv in new[] { InventoryService.Persistent, InventoryService.Run })
        {
            if (inv == null || inv.entries == null) continue;
            foreach (InventoryEntry e in inv.entries)
            {
                if (e == null || e.count <= 0 || string.IsNullOrEmpty(e.itemId)) continue;
                if (!counts.ContainsKey(e.itemId)) { counts[e.itemId] = 0; order.Add(e.itemId); }
                counts[e.itemId] += e.count;
            }
        }
        List<KeyValuePair<string, int>> list = new List<KeyValuePair<string, int>>();
        foreach (string id in order) list.Add(new KeyValuePair<string, int>(id, counts[id]));
        return list;
    }

    public static void SetPlayerMovement(bool enabled)
    {
        PlayerController pc = Object.FindAnyObjectByType<PlayerController>();
        if (pc == null) return;
        pc.canMove = enabled;
        Rigidbody2D rb = pc.GetComponent<Rigidbody2D>();
        if (rb != null && !enabled) rb.linearVelocity = Vector2.zero;
    }
}

public enum AtelierColumns { SceneListDetail, ListSceneDetail }

/// <summary>Atolye kabugunun parcalari (UI-03B uc sutun).</summary>
public sealed class AtelierShell
{
    public AtelierStage Stage;
    public RectTransform Overlay, Shell, Header, TabSlot, Scene, List, Aside;
    public TextMeshProUGUI Title, Gold;
}
