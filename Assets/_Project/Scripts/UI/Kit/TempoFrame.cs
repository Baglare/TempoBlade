using UnityEngine;
using UnityEngine.UI;

/// <summary>Panel aileleri (3.7-01): Ana, Alt, Anlati, Kompakt, Basari, Kritik; ayrica buton ve bar govdeleri.</summary>
/// <remarks>Plate (UI-03C-R2): yan panellerin obsidyen plakasi; bronz kenar, ince altin ic hat, sahneyi hafifce gecirir.</remarks>
public enum FrameStyle { Main, Sub, Narrative, Compact, Success, Critical, Button, Bar, Plate }

/// <summary>Form tonu: Karma mor, Insan fildisi-camgobegi, Iblis kizil (sus rengi ve damar).</summary>
public enum FrameTone { Default, Karma, Human, Demon }

/// <summary>
/// Hibrit cerceve (UI-K13): iskeleti TempoBlade/UI/Frame shader'i cizer (kenar, ic hat, isima, damar, kirilma), ressamca
/// susler (P1 kose/tepe/elmas) ve doku (P2) Astra yuvalarindan iliştirilir. Shader bulunamazsa ya da
/// <see cref="UseNineSliceFallback"/> aciksa 9-slice yedegi (TempoUITheme.RoundedFrame) kullanilir: shader yaklasimi
/// steril kalirsa tek anahtarla donulur.
/// Malzeme ornek basinadir (pilot; UI-03'te paylasilan malzeme + vertex kanali ile batching iyilestirmesi). Boyut degisince
/// _RectSize kendiliginden guncellenir.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class TempoFrame : MonoBehaviour
{
    public const string ShaderName = "TempoBlade/UI/Frame";

    /// <summary>Galeri ve kabul karsilastirmasi icin: true iken butun yeni cerceveler 9-slice yedegini kullanir.</summary>
    public static bool UseNineSliceFallback;

    [SerializeField] private FrameStyle style = FrameStyle.Main;
    [SerializeField] private FrameTone tone = FrameTone.Default;
    [SerializeField] private bool ornaments = true;
    [Range(0f, 1f)] [SerializeField] private float fracture;

    private const float GlowPad = 18f;

    private Image graphic;
    private Material material;
    private RectTransform rt;
    private Image cornerTL, cornerTR, cornerBL, cornerBR, crest, footer;
    private Vector2 lastSize;
    private bool nineSlice;

    // Durum katmanlari (TempoSelectableVisual yazar)
    private float hover, focus, pulse, desaturate, displacement, chroma;
    private Color? borderOverride, glowOverride, fillTopOverride, fillBottomOverride;

    public FrameStyle Style => style;
    public float Fracture => fracture;
    public bool IsNineSlice => nineSlice;
    public Image Graphic => graphic;

    public static TempoFrame Create(Transform parent, string name, FrameStyle style, FrameTone tone = FrameTone.Default, bool ornaments = true)
    {
        var r = TempoCanvasFactory.Rect(name, parent);
        var f = r.gameObject.AddComponent<TempoFrame>();
        f.style = style;
        f.tone = tone;
        f.ornaments = ornaments;
        f.Build();
        if (!live.Contains(f)) live.Add(f); // oyun disinda (yakalama) OnEnable calismaz; RefreshAll yine olcer
        return f;
    }

    private static readonly System.Collections.Generic.List<TempoFrame> live = new System.Collections.Generic.List<TempoFrame>();

    /// <summary>Oyun disi yakalama: yerlesim kesinlestikten sonra butun cerceveleri yeniden olcer.</summary>
    public static void RefreshAll()
    {
        live.RemoveAll(f => f == null);
        foreach (var f in live) f.Apply();
    }

    public void Refresh() => Apply();

    private void OnEnable()
    {
        if (!live.Contains(this)) live.Add(this);
        if (graphic != null) Apply();
    }

    private void OnDisable() => live.Remove(this);

    private void OnDestroy()
    {
        if (material != null)
        {
            if (Application.isPlaying) Destroy(material); else DestroyImmediate(material);
        }
    }

    private void Build()
    {
        rt = (RectTransform)transform;
        var g = TempoCanvasFactory.Rect("FrameGraphic", rt);
        g.SetAsFirstSibling();
        TempoCanvasFactory.Stretch(g, -GlowPad);
        graphic = g.gameObject.AddComponent<Image>();
        graphic.raycastTarget = false;

        Shader sh = UseNineSliceFallback ? null : Shader.Find(ShaderName);
        nineSlice = sh == null;
        if (!nineSlice)
        {
            material = new Material(sh) { name = "TempoFrame (" + style + ")", hideFlags = HideFlags.DontSave };
            graphic.material = material;
        }
        else
        {
            TempoCanvasFactory.Stretch(g, 0f);
            graphic.sprite = TempoUITheme.RoundedFrame;
            graphic.type = Image.Type.Sliced;
            var bg = TempoCanvasFactory.Image(rt, "NineSliceFill", TempoUITheme.RoundedBox, TempoUITheme.Obsidian);
            bg.type = Image.Type.Sliced;
            TempoCanvasFactory.Stretch(bg.rectTransform, 1f);
            bg.transform.SetAsFirstSibling();
        }

        if (ornaments) BuildOrnaments();
        Apply();
    }

    private void BuildOrnaments()
    {
        string corner = CornerSlot();
        if (corner != null && style != FrameStyle.Button && style != FrameStyle.Bar)
        {
            float s = style == FrameStyle.Compact || style == FrameStyle.Plate ? 22f : 34f; // 22 px'de Astra'nin sade kompakt kosesi (CornerSlot)
            // Sus sol ust kose icin cizilir; digerleri X/Y aynalanir. Pivot merkezde: aynalama susu yerinde cevirir
            // (kose pivotunda negatif olcek susu cercevenin disina tasiyordu). Dis kenar koseden 6 px tasar.
            float c = s * 0.5f - 6f;
            cornerTL = Ornament("CornerTL", corner, new Vector2(0, 1), new Vector2(c, -c), s, Vector3.one, true);
            cornerTR = Ornament("CornerTR", corner, new Vector2(1, 1), new Vector2(-c, -c), s, new Vector3(-1, 1, 1), true);
            cornerBL = Ornament("CornerBL", corner, new Vector2(0, 0), new Vector2(c, c), s, new Vector3(1, -1, 1), true);
            cornerBR = Ornament("CornerBR", corner, new Vector2(1, 0), new Vector2(-c, c), s, new Vector3(-1, -1, 1), true);
        }
        string crestSlot = CrestSlot();
        if (crestSlot != null)
        {
            crest = Ornament("Crest", crestSlot, new Vector2(0.5f, 1), new Vector2(0, 10), 0f, Vector3.one);
            crest.rectTransform.sizeDelta = style == FrameStyle.Main || style == FrameStyle.Critical ? new Vector2(76, 38) : new Vector2(44, 22);
            footer = Ornament("Footer", style == FrameStyle.Narrative || style == FrameStyle.Success ? UIArtSlots.StarGold : DiamondSlot(),
                new Vector2(0.5f, 0), new Vector2(0, -10), 0f, Vector3.one);
            footer.rectTransform.sizeDelta = new Vector2(22, 22);
        }
    }

    private Image Ornament(string name, string slot, Vector2 anchor, Vector2 offset, float size, Vector3 scale, bool centerPivot = false)
    {
        var img = TempoCanvasFactory.Image(rt, name, UIArtSlots.Get(slot), Color.white);
        var r = img.rectTransform;
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = centerPivot ? new Vector2(0.5f, 0.5f) : new Vector2(anchor.x, anchor.y);
        r.anchoredPosition = offset;
        if (size > 0f) r.sizeDelta = new Vector2(size, size);
        r.localScale = scale;
        img.preserveAspect = true;
        return img;
    }

    private string CornerSlot()
    {
        switch (style)
        {
            case FrameStyle.Main: return ToneCorner(UIArtSlots.CornerViolet);
            case FrameStyle.Sub: return UIArtSlots.CornerSilver;
            case FrameStyle.Narrative:
            case FrameStyle.Success: return UIArtSlots.CornerGold;
            case FrameStyle.Compact:
            case FrameStyle.Plate: return UIArtSlots.CornerCompact(CompactCornerBase());
            case FrameStyle.Critical: return UIArtSlots.CornerCrimson;
            default: return null;
        }
    }

    /// <summary>Kompakt kose rengi forma gore: varsayilan altin, Karma mor, Insan gumus, Iblis kizil.</summary>
    private string CompactCornerBase() =>
        tone == FrameTone.Karma ? UIArtSlots.CornerViolet : tone == FrameTone.Human ? UIArtSlots.CornerSilver
        : tone == FrameTone.Demon ? UIArtSlots.CornerCrimson : UIArtSlots.CornerGold;

    private string ToneCorner(string fallback) =>
        tone == FrameTone.Demon ? UIArtSlots.CornerCrimson : tone == FrameTone.Human ? UIArtSlots.CornerSilver : fallback;

    private string CrestSlot()
    {
        switch (style)
        {
            case FrameStyle.Main: return tone == FrameTone.Demon ? UIArtSlots.CrestCrimson : UIArtSlots.CrestViolet;
            case FrameStyle.Narrative:
            case FrameStyle.Success: return UIArtSlots.CrestGold;
            case FrameStyle.Critical: return UIArtSlots.CrestCrimson;
            default: return null;
        }
    }

    private string DiamondSlot() => style == FrameStyle.Critical ? UIArtSlots.DiamondCrimson : UIArtSlots.DiamondViolet;

    // ---------------------------------------------------------------- stil

    private struct Palette
    {
        public Color fillTop, fillBottom, border, inner, glow, vein, crack;
        public float glowAmount, cut, borderPx, insetPx, innerPx, veinAmount, fillVein;
    }

    private Palette Resolve()
    {
        Color violet = TempoUITheme.Violet, gold = TempoUITheme.Gold, steel = TempoUITheme.Steel, crimson = TempoUITheme.Crimson;
        Color toneColor = tone == FrameTone.Human ? TempoUITheme.Cyan : tone == FrameTone.Demon ? crimson : violet;
        var p = new Palette
        {
            fillTop = TempoUITheme.WithAlpha(TempoUITheme.ObsidianHigh, 0.96f),
            fillBottom = TempoUITheme.WithAlpha(TempoUITheme.Obsidian, 0.97f),
            border = steel, inner = TempoUITheme.WithAlpha(steel, 0.3f), glow = TempoUITheme.WithAlpha(violet, 0.5f),
            vein = toneColor, crack = TempoUITheme.VioletSoft,
            glowAmount = 0.12f, cut = 14f, borderPx = 2f, insetPx = 6f, innerPx = 1f, veinAmount = 0f, fillVein = 0f
        };
        switch (style)
        {
            case FrameStyle.Main:
                p.border = Color.Lerp(steel, toneColor, 0.35f); p.glow = TempoUITheme.WithAlpha(toneColor, 0.6f); p.glowAmount = 0.22f; // UI-03: metal/obsidyen isimadan baskin
                p.veinAmount = 0.35f; p.fillVein = 0f; p.cut = 18f; p.borderPx = 3f; break; // ic Voronoi iplikleri kaldirildi: icerik sakin
            case FrameStyle.Sub:
                p.glowAmount = 0.04f; p.cut = 10f; p.borderPx = 3f; break;
            case FrameStyle.Narrative:
                p.border = gold; p.inner = TempoUITheme.WithAlpha(gold, 0.35f); p.glow = TempoUITheme.WithAlpha(gold, 0.45f);
                p.fillTop = TempoUITheme.WithAlpha(TempoUITheme.Hex(0x15110C), 0.95f); p.fillBottom = TempoUITheme.WithAlpha(TempoUITheme.Hex(0x0B0907), 0.96f);
                p.glowAmount = 0.2f; p.cut = 22f; p.vein = gold; p.borderPx = 3f; break;
            case FrameStyle.Compact:
                p.border = Color.Lerp(violet, steel, 0.4f); p.inner = TempoUITheme.WithAlpha(gold, 0.25f); p.cut = 10f; p.insetPx = 4f; p.glowAmount = 0.1f; break;
            case FrameStyle.Success:
                p.border = TempoUITheme.GoldBright; p.inner = TempoUITheme.WithAlpha(gold, 0.45f); p.glow = TempoUITheme.WithAlpha(gold, 0.75f);
                p.glowAmount = 0.9f; p.veinAmount = 0.5f; p.vein = TempoUITheme.GoldBright; p.cut = 16f; p.borderPx = 3f; break;
            case FrameStyle.Critical:
                p.border = crimson; p.inner = TempoUITheme.WithAlpha(crimson, 0.3f); p.glow = TempoUITheme.WithAlpha(crimson, 0.6f);
                p.fillTop = TempoUITheme.WithAlpha(TempoUITheme.Hex(0x170A0C), 0.96f); p.glowAmount = 0.7f; p.cut = 16f; p.vein = crimson; p.borderPx = 3f; break;
            case FrameStyle.Button:
                p.cut = 12f; p.insetPx = 4f; p.glowAmount = 0.08f; p.innerPx = 1f; break;
            case FrameStyle.Plate:
                // Bronz kenar + altin ic hat; dolgu mor-siyah cam: uzak plan sezilir, metin kontrasti korunur.
                p.border = TempoUITheme.Hex(0x8F7140); p.inner = TempoUITheme.WithAlpha(gold, 0.20f);
                p.fillTop = TempoUITheme.WithAlpha(TempoUITheme.Hex(0x1B1626), 0.90f); p.fillBottom = TempoUITheme.WithAlpha(TempoUITheme.Hex(0x0A080E), 0.94f);
                p.glow = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.8f); p.glowAmount = 0.5f; p.cut = 12f; p.borderPx = 2f; p.insetPx = 6f; break;
            case FrameStyle.Bar:
                p.cut = 6f; p.insetPx = 3f; p.innerPx = 0f; p.glowAmount = 0.1f; break;
        }
        return p;
    }

    // ---------------------------------------------------------------- dis arayuz

    public void SetStyle(FrameStyle s, FrameTone t)
    {
        style = s;
        tone = t;
        Apply();
    }

    /// <summary>Astral kirilma (0..1). Uygulanan deger UIFractureDirector tarafindan yogunluk tavanindan gecirilir.</summary>
    public void SetFracture(float amount01, float displacement01 = -1f, float chroma01 = -1f)
    {
        fracture = Mathf.Clamp01(amount01);
        displacement = displacement01 >= 0f ? displacement01 : fracture * 0.6f;
        chroma = chroma01 >= 0f ? chroma01 : Mathf.Max(0f, fracture - 0.5f) * 2f;
        Apply();
    }

    /// <summary>Durum katmanlari (TempoSelectableVisual): hover isigi, odak cizgisi, nabiz, desaturasyon, renk gecersizleme.</summary>
    public void SetStateLayers(float hover01, float focus01, float pulse01, float desaturate01, Color? border = null, Color? glow = null, Color? fillTop = null, Color? fillBottom = null)
    {
        hover = hover01; focus = focus01; pulse = pulse01; desaturate = desaturate01;
        borderOverride = border; glowOverride = glow; fillTopOverride = fillTop; fillBottomOverride = fillBottom;
        Apply();
    }

    private void LateUpdate()
    {
        if (rt == null) return;
        if (rt.rect.size != lastSize) Apply();
    }

    private void Apply()
    {
        if (graphic == null) return;
        rt = (RectTransform)transform;
        lastSize = rt.rect.size;
        Palette p = Resolve();
        Color border = borderOverride ?? p.border;
        Color glow = glowOverride ?? p.glow;

        if (nineSlice)
        {
            graphic.color = Color.Lerp(border, TempoUITheme.Disabled, desaturate * 0.6f);
            return;
        }

        Write(material, p, border, glow);
        // UI-03C-R2: Mask altinda (kaydirilabilir sutunlar) uGUI malzemenin stencil kopyasini cizer ve asil malzemeye sonradan
        // yazilan degerler o kopyaya gecmez: hover, basili ve devre disi durumlari ile gercek boyut orada hic gorunmuyordu.
        Material shown = graphic.materialForRendering;
        if (shown != null && shown != material && shown.shader == material.shader) Write(shown, p, border, glow);

        float ornamentAlpha = 1f - desaturate * 0.6f;
        foreach (var o in new[] { cornerTL, cornerTR, cornerBL, cornerBR, crest, footer })
            if (o != null) o.color = new Color(1f, 1f, 1f, ornamentAlpha);
    }

    private void Write(Material material, in Palette p, Color border, Color glow)
    {
        Vector2 size = lastSize + new Vector2(GlowPad * 2f, GlowPad * 2f);
        material.SetVector("_RectSize", new Vector4(size.x, size.y, GlowPad, 0));
        float cut = Mathf.Min(p.cut, Mathf.Min(lastSize.x, lastSize.y) * 0.45f);
        material.SetVector("_Shape", new Vector4(cut, p.borderPx, p.insetPx, p.innerPx));
        material.SetColor("_FillTop", fillTopOverride ?? p.fillTop);
        material.SetColor("_FillBottom", fillBottomOverride ?? p.fillBottom);
        material.SetColor("_BorderColor", border);
        material.SetColor("_InnerColor", p.inner);
        material.SetColor("_GlowColor", glow);
        material.SetVector("_Glow", new Vector4(p.glowAmount, pulse, hover, focus));
        material.SetColor("_VeinColor", p.vein);
        material.SetVector("_Vein", new Vector4(p.veinAmount + hover * 0.6f, 0.18f, 0.16f, p.fillVein));
        material.SetVector("_Fracture", new Vector4(fracture, displacement, chroma, (GetHashCode() & 255) * 0.37f));
        material.SetColor("_CrackColor", p.crack);
        material.SetTexture("_DetailTex", UIArtSlots.Texture(style == FrameStyle.Narrative ? UIArtSlots.TexParchment : UIArtSlots.TexObsidian));
        material.SetVector("_Detail", new Vector4(0.85f, 320f, 0.05f, desaturate));
        // Malzeme: kenarda P2 metal + egik isik; catlaklar P2 kirilma maskesinden (yoksa Voronoi yedegi)
        material.SetTexture("_MetalTex", UIArtSlots.Texture(UIArtSlots.TexMetal));
        material.SetVector("_Metal", new Vector4(UIArtSlots.IsPlaceholder(UIArtSlots.TexMetal) ? 0.2f : 1f, 140f, 0.75f, 0f));
        Texture2D crackTex = UIArtSlots.Texture(UIArtSlots.TexFractureMask);
        bool crackReal = !UIArtSlots.IsPlaceholder(UIArtSlots.TexFractureMask);
        material.SetTexture("_CrackTex", crackTex);
        material.SetVector("_Crack", new Vector4(crackReal ? 1f : 0f, 420f, 0f, 0f));
    }
}
