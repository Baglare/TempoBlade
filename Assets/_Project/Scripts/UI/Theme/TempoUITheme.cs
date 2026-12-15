using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// TempoBlade arayuz temasi: stil panosundaki (Claude Design tuvali) palet ve fontlar.
/// Dark fantasy x cyber-glitch: siyah/koyu gri zemin, mor ve cyan demonik enerji, kizil yalniz tehlike.
/// Fontlar Resources/Fonts altindaki TTF'lerden calisma aninda dinamik TMP font varligina cevrilir
/// (Chakra Petch: baslik/buton, Inter: metin). Font bulunamazsa TMP varsayilan fontu kullanilir.
/// </summary>
public static class TempoUITheme
{
    // ---------------------------------------------------------------- palet
    public static readonly Color Black = Hex(0x0A0A0A);
    public static readonly Color Graphite = Hex(0x292929);
    public static readonly Color Violet = Hex(0x8B5CF6);
    public static readonly Color VioletSoft = Hex(0xA78BFA);
    public static readonly Color Cyan = Hex(0x22D3EE);
    public static readonly Color Crimson = Hex(0xEF4444);

    public static readonly Color Panel = Hex(0x0F0F0F);
    public static readonly Color PanelRaised = Hex(0x121212);
    public static readonly Color PanelHigh = Hex(0x161616);
    public static readonly Color Line = Hex(0x232323);
    public static readonly Color Locked = Hex(0x3A3A3A);

    public static readonly Color TextBright = Hex(0xF5F5F5);
    public static readonly Color Text = Hex(0xE5E5E5);
    public static readonly Color TextMuted = Hex(0xC4C4C4);
    public static readonly Color TextDim = Hex(0xA3A3A3);

    // ---------------------------------------------------------------- semantik renkler (UI-02, UI-01 §3.1)
    // Art Bible tabani (#0A0A0A #292929 #8B5CF6 #22D3EE #EF4444) korunur; altin, fildisi ve celik eklenir.
    // Yeni kod renk literali yazmaz; bu adlari kullanir.
    public static readonly Color Gold = Hex(0xC9A24A);          // odak, odul, birincil eylem
    public static readonly Color GoldBright = Hex(0xF0CF7A);
    public static readonly Color Ivory = Hex(0xEDE6D6);         // Insan, anlati metni
    public static readonly Color Steel = Hex(0x8C8794);         // ikincil kenar
    public static readonly Color SteelDark = Hex(0x4A4652);
    public static readonly Color Obsidian = Hex(0x0D0B11);      // panel govdesi (mor-siyah)
    public static readonly Color ObsidianHigh = Hex(0x17131E);
    public static readonly Color Blood = Hex(0x9E1B24);         // kalp, Can bari govdesi
    public static readonly Color BloodBright = Hex(0xE23A3A);
    public static readonly Color Warning = Hex(0xE8A93A);
    public static readonly Color Disabled = Hex(0x55525B);

    public static Color Info => Cyan;
    public static Color Focus => Gold;
    public static Color Danger => Crimson;
    public static Color Astral => Violet;
    public static Color Success => Gold;
    public static Color Human => Ivory;
    public static Color Demon => Crimson;

    /// <summary>Form enerji rengi (0 Karma, 1 Insan, 2 Iblis).</summary>
    public static Color FormEnergy(int formIndex) => formIndex == 1 ? Cyan : formIndex == 2 ? Crimson : Violet;

    public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

    public static Color Hex(int rgb, float alpha = 1f) =>
        new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);

    // ---------------------------------------------------------------- fontlar
    /// <summary>
    /// Display/Heading/Body eski roller (Chakra Petch + Inter; 74 dosya kullanir, degismez). UI-K03 yeni kit rolleri:
    /// Title = Cinzel serif baslik (G01 karari, 2026-12-14), Text = Inter govde. Cinzel statik TMP varligi
    /// Resources/Fonts/SDF/Cinzel SDF (TempoBlade/UI/Cinzel Statik TMP Uret); yoksa dinamik atlas.
    /// </summary>
    public enum FontRole { Display, Heading, Body, Title, Text }

    public const string TitleFontName = "Cinzel";

    private static readonly Dictionary<FontRole, TMP_FontAsset> fonts = new Dictionary<FontRole, TMP_FontAsset>();
    private static readonly Dictionary<string, TMP_FontAsset> byFile = new Dictionary<string, TMP_FontAsset>();

    public static string FontFile(FontRole role) => role switch
    {
        FontRole.Display => "ChakraPetch-Bold",
        FontRole.Heading => "ChakraPetch-Medium",
        FontRole.Title => TitleFontName,
        _ => "Inter"
    };


    /// <summary>Rolun font varligi; ilk istekte olusturulur. Bulunamazsa null (cagiran mevcut fontu korur).</summary>
    public static TMP_FontAsset GetFont(FontRole role)
    {
        if (fonts.TryGetValue(role, out var cached) && cached != null) return cached;
        var asset = GetFontByFile(FontFile(role));
        fonts[role] = asset;
        return asset;
    }

    /// <summary>
    /// Resources/Fonts altindaki dosyanin font varligi. Once editorde uretilmis statik SDF varligi (Fonts/SDF/&lt;ad&gt; SDF)
    /// aranir; yoksa TTF'den dinamik atlas kurulur ve Turkce glif seti hemen yazilir (ilk "İ/ş/ğ" kullaniminda takilma yok).
    /// </summary>
    public static TMP_FontAsset GetFontByFile(string file)
    {
        if (string.IsNullOrEmpty(file)) return null;
        if (byFile.TryGetValue(file, out var cached) && cached != null)
        {
            if (file == TitleFontName) AddGlyphFallback(cached); // Play'ler arasi (alan yeniden yuklenmeden) yedek geri donmus olabilir
            return cached;
        }

        TMP_FontAsset asset = Resources.Load<TMP_FontAsset>("Fonts/SDF/" + file + " SDF");
        if (asset == null)
        {
            Font font = Resources.Load<Font>("Fonts/" + file);
            if (font != null)
            {
                asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
                if (asset != null)
                {
                    asset.name = $"Tempo {file} (runtime)";
                    asset.TryAddCharacters(TurkishCase.GlyphSet);
                }
            }
            else
            {
                Debug.LogWarning($"TempoUITheme: 'Fonts/{file}' fontu Resources'ta bulunamadi; varsayilan font kullaniliyor.");
            }
        }

        // Fontta olmayan bir karakter cikarsa TMP'nin varsayilan fontuna dus.
        if (asset != null && TMP_Settings.defaultFontAsset != null && asset != TMP_Settings.defaultFontAsset &&
            (asset.fallbackFontAssetTable == null || asset.fallbackFontAssetTable.Count == 0))
            asset.fallbackFontAssetTable = new List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };

        byFile[file] = asset;
        if (file == TitleFontName) AddGlyphFallback(asset);
        return asset;
    }

    /// <summary>
    /// UI-03C TMP glif onarimi: statik Cinzel atlasi yalniz harf/rakam tasir; Liberation da "◆ ✓ ▶ ◀" gibi isaretleri tasimaz
    /// ve bunlar Cinzel basliklarinda kare cikiyordu. Cinzel'in yedek zincirinin basina dinamik Inter atlasi eklenir
    /// (Inter bu isaretlerin hepsini tasir). Statik varlik diskte degismez: liste calisma aninda genisletilir ve
    /// cikista (editorde Play sonu) eski haline doner; boylece varlik dosyasina gecici bir baglanti yazilmaz.
    /// </summary>
    private static void AddGlyphFallback(TMP_FontAsset title)
    {
        if (title == null) return;
        TMP_FontAsset inter = GetFontByFile(FontFile(FontRole.Text));
        if (inter == null || inter == title) return;
        var table = title.fallbackFontAssetTable ?? new List<TMP_FontAsset>();
        if (table.Contains(inter)) return;
        table.RemoveAll(f => f == null); // onceki Play'den kalan yok edilmis dinamik atlas
        var original = new List<TMP_FontAsset>(table);
        var widened = new List<TMP_FontAsset>(table.Count + 1) { inter };
        widened.AddRange(table);
        title.fallbackFontAssetTable = widened;
        Application.quitting += () => { if (title != null) title.fallbackFontAssetTable = original; };
    }

    /// <summary>Metne rolunun fontunu, rengini ve aralik ayarlarini uygular.</summary>
    public static void StyleText(TMP_Text text, FontRole role, Color? color = null)
    {
        if (text == null) return;
        var font = GetFont(role);
        if (font != null) text.font = font;

        switch (role)
        {
            case FontRole.Display:
                text.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
                text.characterSpacing = 6f;
                break;
            case FontRole.Heading:
                text.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
                text.characterSpacing = 3f;
                break;
            case FontRole.Title:
                // Buyuk harf TMP'nin UpperCase stiliyle degil TurkishCase.Upper ile yazilir (i → İ); stil yalniz aralik.
                text.fontStyle = FontStyles.Normal;
                text.characterSpacing = 4f;
                break;
            default:
                text.fontStyle &= ~FontStyles.UpperCase;
                text.characterSpacing = 0f;
                break;
        }

        text.color = color ?? (role == FontRole.Body || role == FontRole.Text ? Text : TextBright);
    }

    // ---------------------------------------------------------------- dokular

    private static Sprite roundedSprite;
    private static Sprite roundedFrameSprite;
    private static Sprite softGlowSprite;

    /// <summary>Kose yaricapli dolu kutu (9-slice).</summary>
    public static Sprite RoundedBox => roundedSprite != null ? roundedSprite : (roundedSprite = BuildRounded(false));

    /// <summary>Kose yaricapli 2 px cerceve (9-slice).</summary>
    public static Sprite RoundedFrame => roundedFrameSprite != null ? roundedFrameSprite : (roundedFrameSprite = BuildRounded(true));

    /// <summary>Merkezden kenara sonen yumusak isik (parlama/hale icin).</summary>
    public static Sprite SoftGlow => softGlowSprite != null ? softGlowSprite : (softGlowSprite = BuildGlow());

    private static Sprite BuildRounded(bool frameOnly)
    {
        const int size = 32;
        const float radius = 8f;
        const float border = 2f;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = frameOnly ? "TempoRoundedFrame" : "TempoRoundedBox",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };

        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = RoundedDistance(x + 0.5f, y + 0.5f, size, radius); // < 0 iceride
            float outer = Mathf.Clamp01(0.5f - d);
            float a = outer;
            if (frameOnly)
            {
                float inner = Mathf.Clamp01(0.5f - (d + border));
                a = Mathf.Clamp01(outer - inner);
            }
            px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
        }

        tex.SetPixels32(px);
        tex.Apply(false, true);
        float b = radius + 1f;
        var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        sprite.name = tex.name;
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }

    private static float RoundedDistance(float x, float y, int size, float r)
    {
        float hx = size * 0.5f, hy = size * 0.5f;
        float qx = Mathf.Abs(x - hx) - (hx - r);
        float qy = Mathf.Abs(y - hy) - (hy - r);
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    private static Sprite BuildGlow()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "TempoSoftGlow",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + 0.5f) / size * 2f - 1f;
            float dy = (y + 0.5f) / size * 2f - 1f;
            float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
            a = a * a;
            px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        sprite.name = tex.name;
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }
}
