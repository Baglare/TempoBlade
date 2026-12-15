
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI-02B · P19 forma bagli premium Tempo HUD (Astra: Karma A Restorasyon, Insan B Astral Ihtisam, Iblis C Yasayan Kilic).
/// <see cref="ITempoMeterLayer"/> olarak TempoBladeMeterUI'nin 680x220 tasarim alanina baglanir ve yalniz
/// <see cref="TempoMeterState"/> okur: dolum koordinatlari (212,86 · 410x42), mavi enerji, kademe taslari, savunma
/// centikleri, alacak ve taskin mekanigi aynen kalir; esikler TempoManager'dan gelir.
/// Katman gorunurlugu <see cref="TempoMeterV2Rules.Shows"/> tablosundan; her parca alfasini hedefe sabit hizla tasir, bu
/// yuzden form ve kademe gecisleri ust uste binmez, sonen parca kapanir (SetActive false). Kanatlar madalyon merkezinden
/// acilir (Insan T3 gumus kanat pilotu). T4 Sessiz Tutulma: madalyon kararir, kirik altin hale doner, rakam geri cekilir.
/// Eski 17 sprite silinmez; sayac LegacyLayersVisible=false ile yalniz gizlenir (geri donus: HudCoreInstaller).
/// </summary>
public sealed class TempoMeterV2Layer : ITempoMeterLayer
{
    public const string Folder = "UI/TempoMeterV2/";
    private const float FadeSeconds = 0.22f;

    /// <summary>Kaynak tuvalinde (1360x440) saydam olmayan kutu: sol, ust, sag, alt bos kenar (Entegrasyon.json padding_ltrb).</summary>
    private static readonly Dictionary<string, int[]> Crops = new Dictionary<string, int[]>
    {
        { "tempo_a_crest", new[] { 164, 12, 1093, 296 } }, { "tempo_a_frame", new[] { 177, 13, 42, 9 } },
        { "tempo_a_inlay", new[] { 432, 154, 114, 142 } }, { "tempo_a_wing", new[] { 23, 140, 1159, 146 } },
        { "tempo_b_crest", new[] { 202, 51, 1080, 318 } }, { "tempo_b_frame", new[] { 0, 0, 0, 0 } },
        { "tempo_b_wing", new[] { 35, 10, 1158, 105 } }, { "tempo_base", new[] { 186, 102, 71, 109 } },
        { "tempo_c_crest", new[] { 109, 11, 945, 283 } }, { "tempo_c_frame", new[] { 177, 24, 36, 13 } },
        { "tempo_c_inlay", new[] { 432, 154, 114, 78 } }, { "tempo_c_wing", new[] { 10, 128, 1170, 119 } },
        { "tempo_corona_mask", new[] { 175, 91, 934, 98 } }, { "tempo_eclipse_mask", new[] { 158, 75, 914, 82 } },
        { "tempo_energy", new[] { 424, 172, 116, 184 } }, { "tempo_veins", new[] { 424, 172, 116, 184 } },
        { "tempo_light_mask", new[] { 677, 238, 631, 146 } }, { "tempo_notch", new[] { 424, 140, 876, 290 } }, { "tempo_notch_p19", new[] { 424, 140, 876, 290 } },
        { "tempo_overflow_frame", new[] { 1207, 178, 14, 190 } }, { "tempo_overflow_mask", new[] { 1212, 184, 19, 196 } },
        { "tempo_point", new[] { 682, 240, 637, 148 } }, { "tempo_stump", new[] { 205, 78, 1104, 297 } },
    };

    private static readonly Color Cyan = TempoUITheme.Hex(0x22D3EE);
    private static readonly Color PaleCyan = TempoUITheme.Hex(0xBFF6FF);
    private static readonly Color EclipseGold = TempoUITheme.Hex(0xE9B95A);
    private static readonly Color Hot = new Color(1f, 0.55f, 0.25f);

    private sealed class Part
    {
        public Graphic g;
        public TempoV2Part kind;
        public char direction; // 0 = ortak
        public float alpha;
        public bool wing;
    }

    // UI-03B: P19 metal centik (Astra, CleanAssets v02) eskiyle ayni tuval ve kirpmada. UI-03C kararı: varsayilan yeni
    // metal centik; eski dosya (tempo_notch) geri donus icin yerinde durur, Developer Mode > UI Kabul'de calisma aninda
    // eskiye alinabilir. Kayda yazilmaz.
    public const string NotchOriginal = "tempo_notch", NotchP19 = "tempo_notch_p19";
    private static string notchFile = NotchP19;
    private static event System.Action NotchVariantChanged;
    public static bool P19Notch => notchFile == NotchP19;

    /// <summary>Acik tum Tempo sayaclarinda centik gorselini degistirir (Developer Mode / kabul galerisi).</summary>
    public static void SetP19Notch(bool on)
    {
        string next = on ? NotchP19 : NotchOriginal;
        if (next == notchFile) return;
        notchFile = next;
        NotchVariantChanged?.Invoke();
    }

    private void ApplyNotchVariant()
    {
        if (notches.Length == 0 || notches[0] == null) { NotchVariantChanged -= ApplyNotchVariant; return; } // sayac yok edildi
        var tex = Texture(notchFile);
        if (tex == null) return;
        int[] c = Crops[notchFile];
        var s = Sprite.Create(tex, new Rect(c[0], c[3], tex.width - c[0] - c[2], tex.height - c[1] - c[3]), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        s.hideFlags = HideFlags.DontSave;
        foreach (Image n in notches) if (n != null) n.sprite = s;
    }

    private readonly List<Part> parts = new List<Part>();
    private readonly Image[] points = new Image[3];
    private readonly Image[] lights = new Image[3];
    private readonly Image[] upperLights = new Image[3];
    private readonly Image[] notches = new Image[TempoMeterV2Rules.NotchCount];
    private RectTransform root, fillMask, overflowClip, eclipseRt;
    private Image fill, energyA, energyB, veins, corona, eclipse, eclipseDark, overflowMask, overflowFrame;
    private PiecewiseImage humanFrame;
    private TextMeshProUGUI digit;
    private Part coronaPart, overflowPart, eclipsePart;
    private float lastTime = -1f, formFlashAt = -99f, lastT1 = -1f, lastT2, lastT3;
    private int lastForm = -1, lastTier = -1, popTier = -1;
    private float popAt = -99f;

    public int Order => -100;

    /// <summary>P19 varliklari projede mi (yoksa sayac eski gorunumde kalir).</summary>
    public static bool AssetsAvailable => Resources.Load<Texture2D>(Folder + "tempo_base") != null;

    /// <summary>Sayaca yeni gorunumu takar ve eski sanat katmanlarini gizler (silmez). Varlik yoksa null; sayac eski kalir.</summary>
    public static TempoMeterV2Layer Install(TempoBladeMeterUI meter)
    {
        if (meter == null || !AssetsAvailable) return null;
        var layer = new TempoMeterV2Layer();
        meter.RegisterLayer(layer);
        meter.LegacyLayersVisible = false;
        return layer;
    }

    /// <summary>Eski gorunume doner: katman sokulur, 17 sprite yeniden gorunur.</summary>
    public static void Uninstall(TempoBladeMeterUI meter, TempoMeterV2Layer layer)
    {
        if (meter == null || layer == null) return;
        meter.UnregisterLayer(layer);
        meter.LegacyLayersVisible = true;
    }

    public void Attach(RectTransform content)
    {
        if (root != null) return;
        root = TempoCanvasFactory.Rect("Ext:TempoV2", content);
        root.SetAsFirstSibling();
        TempoCanvasFactory.Place(root, 0f, 0f, TempoMeterV2Rules.DesignW, TempoMeterV2Rules.DesignH);
        Build();
    }

    public void Detach()
    {
        if (root != null)
        {
            if (Application.isPlaying) Object.Destroy(root.gameObject); else Object.DestroyImmediate(root.gameObject);
        }
        root = null;
        parts.Clear();
    }

    // ---------------------------------------------------------------- kurulum

    private void Build()
    {
        Add(Layer("tempo_base", root), TempoV2Part.Base);

        fillMask = TempoCanvasFactory.Rect("FillMask", root);
        TempoCanvasFactory.Place(fillMask, TempoMeterV2Rules.ChannelX, TempoMeterV2Rules.ChannelY, 0f, TempoMeterV2Rules.ChannelH);
        fillMask.gameObject.AddComponent<RectMask2D>();
        fill = TempoCanvasFactory.Image(fillMask, "Fill", WholeSprite("tempo_fill_blue"), Color.white);
        TempoCanvasFactory.Place(fill.rectTransform, 0f, 0f, TempoMeterV2Rules.ChannelW, TempoMeterV2Rules.ChannelH);
        energyA = ChannelLayer("tempo_energy", "EnergyA");
        energyB = ChannelLayer("tempo_energy", "EnergyB");
        veins = ChannelLayer("tempo_veins", "Veins");

        eclipseDark = TempoCanvasFactory.Image(root, "EclipseDark", UIGlyphs.Get(UIGlyphs.Kind.Disc), new Color(0.02f, 0.02f, 0.04f, 0f));
        TempoCanvasFactory.Place(eclipseDark.rectTransform, TempoMeterV2Rules.MedalX - 56f, TempoMeterV2Rules.MedalY - 56f, 112f, 112f);
        corona = Layer("tempo_corona_mask", root);
        coronaPart = Add(corona, TempoV2Part.Corona);
        eclipse = Layer("tempo_eclipse_mask", root);
        eclipseRt = eclipse.rectTransform;
        PivotAtMedal(eclipseRt);
        eclipsePart = Add(eclipse, TempoV2Part.Eclipse);

        foreach (char d in new[] { 'a', 'b', 'c' }) Add(Layer("tempo_" + d + "_wing", root), TempoV2Part.Wing, d).wing = true;
        foreach (char d in new[] { 'a', 'b', 'c' }) Add(Layer("tempo_" + d + "_crest", root), TempoV2Part.Crest, d);
        Add(Layer("tempo_stump", root), TempoV2Part.Stump, 'b');
        Add(Layer("tempo_a_frame", root), TempoV2Part.Frame, 'a');
        humanFrame = PiecewiseImage.Create(root, "tempo_b_frame", Texture("tempo_b_frame"));
        Add(humanFrame, TempoV2Part.Frame, 'b');
        Add(Layer("tempo_c_frame", root), TempoV2Part.Frame, 'c');
        Add(Layer("tempo_a_inlay", root), TempoV2Part.Inlay, 'a');
        Add(Layer("tempo_c_inlay", root), TempoV2Part.Inlay, 'c');

        var pointRoot = TempoCanvasFactory.Rect("Points", root);
        TempoCanvasFactory.Stretch(pointRoot);
        var pointGroup = pointRoot.gameObject.AddComponent<CanvasGroup>();
        pointGroup.blocksRaycasts = false;
        for (int i = 0; i < 3; i++) points[i] = Template("tempo_point", pointRoot, "Point" + i);
        pointCanvas = pointGroup;
        for (int i = 0; i < 3; i++) lights[i] = Template("tempo_light_mask", root, "Light" + i);
        for (int i = 0; i < 3; i++) upperLights[i] = Template("tempo_light_mask", root, "LightUpper" + i);
        for (int i = 0; i < notches.Length; i++)
        {
            notches[i] = Template(notchFile, root, "Notch" + i);
            Move(notches[i], TempoMeterV2Rules.NotchXAt(i) - TempoMeterV2Rules.NotchX, 0f);
        }
        NotchVariantChanged += ApplyNotchVariant;

        overflowClip = TempoCanvasFactory.Rect("OverflowClip", root);
        TempoCanvasFactory.Place(overflowClip, TempoMeterV2Rules.OverflowInnerX, TempoMeterV2Rules.OverflowInnerY - 2f, 0f, TempoMeterV2Rules.OverflowInnerH + 4f);
        overflowClip.gameObject.AddComponent<RectMask2D>();
        overflowMask = Layer("tempo_overflow_mask", overflowClip);
        Move(overflowMask, TempoMeterV2Rules.OverflowLayerDx - TempoMeterV2Rules.OverflowInnerX, -(TempoMeterV2Rules.OverflowInnerY - 2f));
        overflowFrame = Layer("tempo_overflow_frame", root);
        Move(overflowFrame, TempoMeterV2Rules.OverflowLayerDx, 0f);
        overflowPart = new Part { kind = TempoV2Part.OverflowFrame };

        var digitBox = TempoCanvasFactory.Rect("Digit", root);
        TempoCanvasFactory.Place(digitBox, TempoMeterV2Rules.MedalX - 62f, TempoMeterV2Rules.MedalY - 62f, 124f, 124f);
        digit = TempoCanvasFactory.Text(digitBox, "0", TempoUITheme.FontRole.Title, 74f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "DigitText");
        TempoCanvasFactory.Stretch(digit.rectTransform);
        digit.characterSpacing = 0f;
        digit.textWrappingMode = TextWrappingModes.NoWrap;
        digit.raycastTarget = false;
    }

    private CanvasGroup pointCanvas;

    private Part Add(Graphic g, TempoV2Part kind, char direction = '\0')
    {
        var p = new Part { g = g, kind = kind, direction = direction, alpha = 0f };
        if (g != null) SetAlpha(g, 0f);
        parts.Add(p);
        return p;
    }

    private static Texture2D Texture(string file) => Resources.Load<Texture2D>(Folder + file);

    private static Sprite WholeSprite(string file)
    {
        var tex = Texture(file);
        if (tex == null) return null;
        var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        s.hideFlags = HideFlags.DontSave;
        return s;
    }

    /// <summary>Tam tuval katmanini saydam olmayan kutusuna kirpip tasarim konumuna yerlestirir (asiri cizimi azaltir).</summary>
    private static Image Layer(string file, Transform parent)
    {
        var tex = Texture(file);
        int[] c = Crops.TryGetValue(file, out var v) ? v : new[] { 0, 0, 0, 0 };
        Sprite s = null;
        float x = 0f, y = 0f, w = TempoMeterV2Rules.DesignW, h = TempoMeterV2Rules.DesignH;
        if (tex != null)
        {
            if (tex.width != 1360 || tex.height != 440) c = new[] { 0, 0, 0, 0 }; // beklenmeyen boyut: kirpma yok
            int sw = tex.width - c[0] - c[2], sh = tex.height - c[1] - c[3];
            s = Sprite.Create(tex, new Rect(c[0], c[3], sw, sh), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.DontSave;
            x = c[0] / TempoMeterV2Rules.SourceScale; y = c[1] / TempoMeterV2Rules.SourceScale;
            w = sw / TempoMeterV2Rules.SourceScale; h = sh / TempoMeterV2Rules.SourceScale;
        }
        var img = TempoCanvasFactory.Image(parent, file, s, Color.white);
        img.raycastTarget = false;
        TempoCanvasFactory.Place(img.rectTransform, x, y, w, h);
        if (s == null) img.enabled = false;
        return img;
    }

    private Image ChannelLayer(string file, string name)
    {
        var img = Layer(file, fillMask);
        img.name = name;
        TempoCanvasFactory.Place(img.rectTransform, 0f, 0f, TempoMeterV2Rules.ChannelW, TempoMeterV2Rules.ChannelH);
        return img;
    }

    /// <summary>Kademe tasi, tas isigi ve centik sablonu: kopyalari Move ile yerine kayar.</summary>
    private static Image Template(string file, Transform parent, string name)
    {
        var img = Layer(file, parent);
        img.name = name;
        return img;
    }

    private static void Move(Graphic g, float dx, float dy)
    {
        var rt = g.rectTransform;
        rt.anchoredPosition += new Vector2(dx, -dy);
    }

    private static void PivotAtMedal(RectTransform rt)
    {
        Vector2 pos = rt.anchoredPosition, size = rt.sizeDelta;
        float x = pos.x, y = -pos.y;
        rt.pivot = new Vector2((TempoMeterV2Rules.MedalX - x) / size.x, 1f - (TempoMeterV2Rules.MedalY - y) / size.y);
        rt.anchoredPosition = new Vector2(TempoMeterV2Rules.MedalX, -TempoMeterV2Rules.MedalY);
    }

    private static void SetAlpha(Graphic g, float a)
    {
        Color c = g.color;
        c.a = a;
        g.color = c;
    }

    // ---------------------------------------------------------------- kare

    public void Tick(in TempoMeterState s)
    {
        if (root == null) return;
        float now = s.unscaledTime;
        float dt = lastTime < 0f ? 0f : Mathf.Clamp(now - lastTime, 0f, 0.1f);
        lastTime = now;
        bool reduced = UIFractureDirector.ReducedMotion;
        bool instant = s.instant || lastForm < 0;
        int form = (int)s.form;
        int t = TempoMeterV2Rules.ClampTier(s.effectiveTier);
        char dir = TempoMeterV2Rules.Direction(form);
        if (lastForm >= 0 && form != lastForm) formFlashAt = now;
        if (lastTier >= 0 && s.tier > lastTier) { popTier = s.tier; popAt = now; }
        lastForm = form;
        lastTier = s.tier;

        // Parca gorunurlugu (form ailesi + kademe tablosu)
        foreach (Part p in parts)
        {
            bool visible = (p.direction == '\0' || p.direction == dir) && TempoMeterV2Rules.Shows(form, t, p.kind);
            p.alpha = TempoMeterV2Rules.StepAlpha(p.alpha, visible, dt, reduced ? 0f : FadeSeconds, instant || reduced);
            if (p.g == null) continue;
            bool on = p.alpha > 0.001f;
            if (p.g.gameObject.activeSelf != on) p.g.gameObject.SetActive(on);
            if (!on) continue;
            if (p.wing)
            {
                PivotOnce(p.g.rectTransform);
                float k = TempoMeterV2Rules.WingUnfold(p.alpha);
                p.g.rectTransform.localScale = new Vector3(k, k, 1f);
            }
            if (p.kind != TempoV2Part.Corona && p.kind != TempoV2Part.Eclipse) SetAlpha(p.g, p.alpha);
        }

        // Dolum (sabit UV, gorunen genislik 410 × shown01), mavi enerji ve damar
        fillMask.sizeDelta = new Vector2(TempoMeterV2Rules.ChannelW * Mathf.Clamp01(s.shown01), TempoMeterV2Rules.ChannelH);
        float b = TempoMeterV2Rules.FillBrightness(t);
        fill.color = new Color(b, b, b, 1f);
        float scroll = reduced ? 0f : Mathf.Repeat(now * 46f, TempoMeterV2Rules.ChannelW);
        energyA.rectTransform.anchoredPosition = new Vector2(-scroll, 0f);
        energyB.rectTransform.anchoredPosition = new Vector2(TempoMeterV2Rules.ChannelW - scroll, 0f);
        float ea = t == 4 ? 0.16f : 0.14f + 0.1f * t;
        energyA.color = energyB.color = new Color(Cyan.r, Cyan.g, Cyan.b, ea);
        float flicker = reduced ? 1f : 0.86f + 0.14f * Mathf.Sin(now * 9f);
        veins.color = new Color(PaleCyan.r, PaleCyan.g, PaleCyan.b, TempoMeterV2Rules.VeinAlpha(t) * flicker);

        // Arka isik (corona): kademe ile guclenir, T3 nabiz, form degisiminde kisa patlama
        Color formColor = form == 1 ? TempoUITheme.Ivory : form == 2 ? TempoUITheme.BloodBright : TempoUITheme.Violet;
        float flash = Mathf.Clamp01(1f - (now - formFlashAt) / 0.5f);
        float pulse = t == 3 && !reduced ? 0.8f + 0.2f * Mathf.Sin(now * 6f) : 1f;
        float ca = (0.22f + 0.16f * Mathf.Min(t, 3)) * pulse + 0.5f * flash;
        corona.color = new Color(formColor.r, formColor.g, formColor.b, Mathf.Clamp01(ca) * coronaPart.alpha);

        // Sessiz Tutulma: madalyon kararir, kirik altin hale yavasca doner
        eclipse.color = new Color(EclipseGold.r, EclipseGold.g, EclipseGold.b, eclipsePart.alpha);
        eclipseDark.color = new Color(0.02f, 0.02f, 0.04f, 0.62f * eclipsePart.alpha);
        if (eclipsePart.alpha > 0f) eclipseRt.localEulerAngles = new Vector3(0f, 0f, reduced ? 0f : -now * 8f);

        // Kademe taslari (A/C) ve tas isiklari: gercek esiklerde
        UpdateThresholds(s);
        bool showPoints = dir != 'b';
        pointCanvas.alpha = showPoints ? 1f : 0f;
        Color lightColor = t == 4 ? EclipseGold : TempoUITheme.Hex(0x7FF3FF);
        for (int i = 0; i < 3; i++)
        {
            bool lit = TempoMeterV2Rules.StoneLit(i, s.tier);
            points[i].color = lit ? Color.white : new Color(0.5f, 0.5f, 0.56f, 1f);
            float pop = popTier == i + 1 ? Mathf.Clamp01(1f - (now - popAt) / 0.45f) : 0f;
            float la = lit ? 0.9f + 0.1f * (reduced ? 0f : Mathf.Sin(now * 3f + i)) : 0f;
            lights[i].color = new Color(lightColor.r, lightColor.g, lightColor.b, Mathf.Clamp01(la + pop));
            float ls = 1f + 0.6f * pop;
            lights[i].rectTransform.localScale = new Vector3(ls, ls, 1f);
            upperLights[i].gameObject.SetActive(dir == 'b' && lit);
            upperLights[i].color = lights[i].color;
        }

        // Savunma centikleri (budget01, mevcut kural HudMath.NotchLevel)
        Color litNotch = s.budget01 <= 0.25f ? TempoUITheme.Crimson : Color.white;
        Color dim = new Color(0.35f, 0.35f, 0.38f, 0.55f);
        for (int i = 0; i < notches.Length; i++)
            notches[i].color = Color.Lerp(dim, litNotch, HudMath.NotchLevel(i, notches.Length, s.budget01));

        // Taskin ucu: ayri katman; genislik 64 × overflow01, ana kanal uzamaz. T4 nabiz.
        bool showOverflow = TempoMeterV2Rules.ShowOverflow(s.overflow01, t);
        overflowPart.alpha = TempoMeterV2Rules.StepAlpha(overflowPart.alpha, showOverflow, dt, FadeSeconds, instant || reduced);
        bool ovOn = overflowPart.alpha > 0.001f;
        if (overflowClip.gameObject.activeSelf != ovOn) overflowClip.gameObject.SetActive(ovOn);
        if (overflowFrame.gameObject.activeSelf != ovOn) overflowFrame.gameObject.SetActive(ovOn);
        if (ovOn)
        {
            overflowClip.sizeDelta = new Vector2(TempoMeterV2Rules.OverflowInnerW * Mathf.Clamp01(s.overflow01), overflowClip.sizeDelta.y);
            float op = t == 4 && !reduced ? 0.72f + 0.28f * Mathf.Sin(now * 10f) : 1f;
            overflowMask.color = new Color(Hot.r, Hot.g, Hot.b, 0.92f * op * overflowPart.alpha);
            overflowFrame.color = new Color(1f, 1f, 1f, overflowPart.alpha * (t == 4 ? op : 0.8f));
        }

        // Madalyon rakami: kademe (T4'te 3); tutulmada geri cekilir
        int d = TempoMeterV2Rules.Digit(s.tier);
        string txt = d.ToString();
        if (digit.text != txt) digit.text = txt;
        digit.color = t == 4 ? TempoUITheme.WithAlpha(EclipseGold, 0.82f) : s.tier == 0 ? TempoUITheme.Hex(0x8A8A8A) : TempoUITheme.Ivory;
        float ds = t == 4 ? 0.88f : 1f;
        digit.rectTransform.localScale = new Vector3(ds, ds, 1f);
    }

    private readonly HashSet<RectTransform> pivoted = new HashSet<RectTransform>();

    private void PivotOnce(RectTransform rt)
    {
        if (pivoted.Add(rt)) PivotAtMedal(rt);
    }

    private void UpdateThresholds(in TempoMeterState s)
    {
        float t1 = s.tier1At > 0f ? s.tier1At : 0.4f, t2 = s.tier2At > 0f ? s.tier2At : 0.7f, t3 = s.tier3At > 0f ? s.tier3At : 0.9f;
        if (Mathf.Approximately(t1, lastT1) && Mathf.Approximately(t2, lastT2) && Mathf.Approximately(t3, lastT3)) return;
        lastT1 = t1; lastT2 = t2; lastT3 = t3;
        float[] at = { t1, t2, t3 };
        float baseX = TempoMeterV2Rules.TemplateCenterX;
        for (int i = 0; i < 3; i++)
        {
            float dx = TempoMeterV2Rules.StoneX(at[i]) - baseX;
            Reset(points[i], "tempo_point", dx, 0f);
            Reset(lights[i], "tempo_light_mask", dx, 0f);
            Reset(upperLights[i], "tempo_light_mask", dx, TempoMeterV2Rules.HumanUpperStoneDy);
        }
        float[] src = TempoMeterV2Rules.HumanFrameAnchors(t1, t2, t3, out float[] dst);
        humanFrame.SetAnchors(src, dst);
    }

    /// <summary>Sablon kopyasini kendi kirpilmis konumuna dondurup dx/dy kadar kaydirir (yukari = pozitif dy).</summary>
    private static void Reset(Image img, string file, float dx, float upDy)
    {
        int[] c = Crops[file];
        var rt = img.rectTransform;
        rt.anchoredPosition = new Vector2(c[0] / TempoMeterV2Rules.SourceScale + dx, -(c[1] / TempoMeterV2Rules.SourceScale - upDy));
    }
}
