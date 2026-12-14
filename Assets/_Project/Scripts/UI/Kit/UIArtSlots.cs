using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Astra varlik yuvalari (Docs/design/ui-asset-sozlesmesi.md). Onaylanmis parca Resources/UI/Kit/&lt;yuva&gt;.png olarak
/// gelince otomatik kullanilir; yoksa belirgin GECICI yer tutucu cizilir (<see cref="IsPlaceholder"/>). Yer tutucular
/// nihai gorsel degildir; galeri bunlari "Geçici" etiketiyle gosterir.
/// PNG'ler Texture2D olarak yuklenir ve Sprite.Create ile tek parca sprite yapilir (projedeki otomatik Multiple dilimleme
/// tuzagi; CLAUDE.md). 9-slice sinirlari sozlesmedeki tablodan gelir.
/// </summary>
public static class UIArtSlots
{
    public const string Folder = "UI/Kit/";

    // P1 sus kiti
    public const string CornerViolet = "ui_p1_corner_violet";
    public const string CornerSilver = "ui_p1_corner_silver";
    public const string CornerGold = "ui_p1_corner_gold";
    public const string CornerCrimson = "ui_p1_corner_crimson";
    public const string CrestViolet = "ui_p1_crest_violet";
    public const string CrestGold = "ui_p1_crest_gold";
    public const string CrestCrimson = "ui_p1_crest_crimson";
    public const string DiamondGold = "ui_p1_diamond_gold";
    public const string DiamondViolet = "ui_p1_diamond_violet";
    public const string DiamondCrimson = "ui_p1_diamond_crimson";
    public const string StarGold = "ui_p1_star_gold";
    public const string CrystalViolet = "ui_p1_crystal_violet";
    public const string DividerGold = "ui_p1_divider_gold";

    /// <summary>22 px kompakt kose (Astra onerisi; sade, okunur). 34 px standart kose degismez.</summary>
    public static string CornerCompact(string corner) => corner + "_compact";

    /// <summary>Boss bari susu: BossHealthBar'in 840x120 kutusunun 2x surumu (altin uclar dahil).</summary>
    public const string BossOrnament = "boss_ornament";

    // P2 dokular (gri ton, dosenebilir)
    public const string TexObsidian = "ui_p2_obsidian";
    public const string TexMetal = "ui_p2_metal";
    public const string TexStone = "ui_p2_stone";
    public const string TexParchment = "ui_p2_parchment";
    public const string TexFractureMask = "ui_p2_fracture_mask";

    // P3 kalp ailesi
    public static string HeartHud(HeartVariant v) => "ui_p3_heart_" + FormKey(v) + "_hud";
    public static string HeartLarge(HeartVariant v) => "ui_p3_heart_" + FormKey(v) + "_large";
    public const string HeartSealedOverlay = "ui_p3_heart_sealed_overlay";
    public const string HeartSleepOverlay = "ui_p3_heart_sleep_overlay";

    // P4 Can bari
    public static string BarSocket(HeartVariant v) => "ui_p4_bar_socket_" + FormKey(v);
    public static string BarBody(HeartVariant v) => "ui_p4_bar_body_" + FormKey(v);
    public static string BarCap(HeartVariant v) => "ui_p4_bar_cap_" + FormKey(v);
    public const string BarFillVeins = "ui_p4_bar_fill_veins";

    public static string FormKey(HeartVariant v) => v == HeartVariant.HumanBlack ? "human" : v == HeartVariant.DemonCrimson ? "demon" : "karma";

    /// <summary>Sozlesmedeki 9-slice sinirlari (kaynak pikseli: sol, alt, sag, ust). Listede olmayan parca dilimlenmez.</summary>
    private static readonly Dictionary<string, Vector4> borders = new Dictionary<string, Vector4>
    {
        { "ui_p4_bar_body_karma", new Vector4(48, 0, 48, 0) },
        { "ui_p4_bar_body_human", new Vector4(48, 0, 48, 0) },
        { "ui_p4_bar_body_demon", new Vector4(48, 0, 48, 0) },
        { DividerGold, new Vector4(96, 0, 96, 0) },
    };

    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    private static readonly HashSet<string> placeholders = new HashSet<string>();
    private static Sprite healthFill;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { cache.Clear(); placeholders.Clear(); healthFill = null; }

    /// <summary>
    /// Can dolgusu: P4 gri damar dokusu (1024x32) Astra'nin ton haritasiyla kizila eslenir (HealthFillRamp). Doku
    /// okunamazsa ya da yoksa gri dokuya kizil carpan, o da yoksa yer tutucu. Sonuc bir kez uretilir.
    /// </summary>
    public static Sprite HealthFill(out bool tintedByRamp)
    {
        tintedByRamp = false;
        if (healthFill != null) { tintedByRamp = healthFill.name.EndsWith("(ramp)"); return healthFill; }
        var src = Resources.Load<Texture2D>(Folder + BarFillVeins);
        if (src != null && src.isReadable)
        {
            Color32[] px = src.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                HealthFillRamp.Evaluate(px[i].r, out float r, out float g, out float b);
                px[i] = new Color32((byte)(r * 255f + 0.5f), (byte)(g * 255f + 0.5f), (byte)(b * 255f + 0.5f), 255);
            }
            var tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false)
            { name = BarFillVeins + " (ramp)", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            healthFill = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            healthFill.name = BarFillVeins + " (ramp)";
            healthFill.hideFlags = HideFlags.DontSave;
            tintedByRamp = true;
            return healthFill;
        }
        healthFill = Get(BarFillVeins);
        return healthFill;
    }

    /// <summary>Yuva onaylanmis Astra varligi yerine yer tutucuyla mi cizildi.</summary>
    public static bool IsPlaceholder(string slot)
    {
        if (slot.StartsWith("ui_p2_")) Texture(slot); else Get(slot);
        return placeholders.Contains(slot);
    }

    public static Sprite Get(string slot)
    {
        if (string.IsNullOrEmpty(slot)) return null;
        if (cache.TryGetValue(slot, out var s) && s != null) return s;

        var tex = Resources.Load<Texture2D>(Folder + slot);
        if (tex != null)
        {
            borders.TryGetValue(slot, out Vector4 border);
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            s.name = slot;
            placeholders.Remove(slot);
        }
        else
        {
            s = UIPlaceholderArt.For(slot);
            if (s != null) placeholders.Add(slot);
        }
        cache[slot] = s;
        return s;
    }

    /// <summary>Doku yuvasi (P2). Yoksa prosedurel gri gren (yer tutucu).</summary>
    public static Texture2D Texture(string slot)
    {
        var tex = Resources.Load<Texture2D>(Folder + slot);
        if (tex != null) { placeholders.Remove(slot); return tex; }
        placeholders.Add(slot);
        return UIPlaceholderArt.Grain;
    }
}

/// <summary>
/// Belirgin gecici varliklar: duz geometri, kalin kontur, nihai sus/doku gibi gorunmeye calismaz. Hepsi kodla uretilir,
/// diske yazilmaz (HideFlags.DontSave).
/// </summary>
public static class UIPlaceholderArt
{
    private static Texture2D grain;

    public static Texture2D Grain => grain != null ? grain : (grain = BuildGrain());

    public static Sprite For(string slot)
    {
        if (slot.StartsWith("ui_p1_corner")) return Corner(ToneOf(slot));
        if (slot.StartsWith("ui_p1_crest")) return Diamond(ToneOf(slot), 0.42f, true);
        if (slot.StartsWith("ui_p1_diamond")) return Diamond(ToneOf(slot), 0.5f, false);
        if (slot == UIArtSlots.StarGold) return Star(TempoUITheme.GoldBright);
        if (slot == UIArtSlots.CrystalViolet) return Diamond(TempoUITheme.Violet, 0.28f, false);
        if (slot == UIArtSlots.DividerGold) return Divider(TempoUITheme.Gold);
        if (slot.StartsWith("ui_p3_heart_") && slot.EndsWith("_hud")) return Heart(VariantOf(slot), 256);
        if (slot.StartsWith("ui_p3_heart_") && slot.EndsWith("_large")) return Heart(VariantOf(slot), 512);
        if (slot == UIArtSlots.BarFillVeins) return Veins();
        return null;
    }

    private static Color ToneOf(string slot0)
    {
        string slot = slot0.Replace("_compact", "");
        if (slot.EndsWith("gold")) return TempoUITheme.Gold;
        if (slot.EndsWith("silver")) return TempoUITheme.Steel;
        if (slot.EndsWith("crimson")) return TempoUITheme.Crimson;
        return TempoUITheme.Violet;
    }

    private static HeartVariant VariantOf(string slot) =>
        slot.Contains("_human_") ? HeartVariant.HumanBlack : slot.Contains("_demon_") ? HeartVariant.DemonCrimson : HeartVariant.KarmaDual;

    private static Texture2D NewTex(int w, int h, string name)
    {
        return new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = "Placeholder " + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
        };
    }

    private static Sprite Finish(Texture2D tex, Color32[] px, Vector4 border = default)
    {
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        s.name = tex.name;
        s.hideFlags = HideFlags.DontSave;
        return s;
    }

    private static Color32 Px(Color c, float a) => new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), (byte)(Mathf.Clamp01(a) * 255));

    /// <summary>Kose: kalin L + diken; sol ust kose icin cizilir, digerleri kodla aynalanir.</summary>
    private static Sprite Corner(Color c)
    {
        const int n = 64;
        var tex = NewTex(n, n, "corner");
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float fx = x + 0.5f, fy = n - y - 0.5f; // sol ust orijin
            float arm = Mathf.Min(Mathf.Abs(fy - 6f), Mathf.Abs(fx - 6f));
            bool onArm = (fy < 10f && fx < 52f) || (fx < 10f && fy < 52f);
            float spike = Mathf.Abs(fx - fy) < 2.2f && fx < 26f ? 1f : 0f;
            float a = onArm ? Mathf.Clamp01(2.6f - arm) : 0f;
            a = Mathf.Max(a, spike);
            px[y * n + x] = Px(c, a);
        }
        return Finish(tex, px);
    }

    /// <summary>Elmas (dolu ya da kanatli tepe).</summary>
    private static Sprite Diamond(Color c, float size01, bool winged)
    {
        const int w = 128, h = 64;
        int tw = winged ? w : h;
        var tex = NewTex(tw, h, "diamond");
        var px = new Color32[tw * h];
        float cx = tw * 0.5f, cy = h * 0.5f, r = h * size01;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < tw; x++)
        {
            float dx = Mathf.Abs(x + 0.5f - cx), dy = Mathf.Abs(y + 0.5f - cy);
            float d = (dx + dy) - r;
            float a = Mathf.Clamp01(0.5f - d);
            float rim = Mathf.Clamp01(1.5f - Mathf.Abs(d + 3f));
            float col = a * 0.55f + rim;
            if (winged)
            {
                float wing = Mathf.Clamp01(1.2f - dy) * Mathf.Clamp01((cx - 4f - dx) / cx) * (dx > r ? 1f : 0f);
                col = Mathf.Max(col, wing);
            }
            px[y * tw + x] = Px(c, Mathf.Clamp01(col));
        }
        return Finish(tex, px);
    }

    private static Sprite Star(Color c)
    {
        const int n = 96;
        var tex = NewTex(n, n, "star");
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = Mathf.Abs(x + 0.5f - n * 0.5f), dy = Mathf.Abs(y + 0.5f - n * 0.5f);
            float s = Mathf.Pow(dx / 46f, 0.5f) + Mathf.Pow(dy / 46f, 0.5f);
            px[y * n + x] = Px(c, Mathf.Clamp01((1f - s) * 6f));
        }
        return Finish(tex, px);
    }

    private static Sprite Divider(Color c)
    {
        const int w = 256, h = 16;
        var tex = NewTex(w, h, "divider");
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float dy = Mathf.Abs(y + 0.5f - h * 0.5f);
            float line = Mathf.Clamp01(1.2f - dy);
            float dx = Mathf.Abs(x + 0.5f - w * 0.5f);
            float dia = Mathf.Clamp01(0.5f - (dx + dy - 6f));
            px[y * w + x] = Px(c, Mathf.Max(line * 0.8f, dia));
        }
        return Finish(tex, px, new Vector4(96, 0, 96, 0));
    }

    /// <summary>
    /// Kalp yer tutucusu: duz kalp silueti. Karma: sol yari siyah, sag yari kizil (cift kalp motifi), Insan: siyah gumus
    /// konturlu, Iblis: kizil. Anatomik ressamca kalp Astra P3'ten gelir.
    /// </summary>
    public static Sprite Heart(HeartVariant v, int n)
    {
        var tex = NewTex(n, n, "heart_" + v);
        var px = new Color32[n * n];
        Color black = TempoUITheme.Hex(0x1A1719), blood = TempoUITheme.Blood, rimHuman = TempoUITheme.Steel, rimDemon = TempoUITheme.BloodBright;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            // Klasik kalp egrisi: (x^2 + y^2 - 1)^3 - x^2 y^3 <= 0
            float u = ((x + 0.5f) / n - 0.5f) * 2.6f;
            float w = ((y + 0.5f) / n - 0.45f) * 2.6f;
            float f = Mathf.Pow(u * u + w * w - 1f, 3f) - u * u * w * w * w;
            float inside = Mathf.Clamp01(-f * 18f);
            float rim = Mathf.Clamp01(1f - Mathf.Abs(f) * 30f);
            Color body;
            if (v == HeartVariant.KarmaDual) body = u < 0f ? black : blood;
            else body = v == HeartVariant.HumanBlack ? black : blood;
            Color rimC = v == HeartVariant.HumanBlack ? rimHuman : v == HeartVariant.DemonCrimson ? rimDemon : (u < 0f ? rimHuman : rimDemon);
            // Karma ayrim cizgisi
            float seam = v == HeartVariant.KarmaDual ? Mathf.Clamp01(1f - Mathf.Abs(u) * n * 0.25f) * inside : 0f;
            Color col = Color.Lerp(body, rimC, Mathf.Max(rim, seam));
            px[y * n + x] = Px(col, Mathf.Max(inside, rim));
        }
        return Finish(tex, px);
    }

    /// <summary>Can bari dolgusu: kizil govde + koyu damar cizgileri (yatay dosenir).</summary>
    private static Sprite Veins()
    {
        const int w = 256, h = 32;
        var tex = NewTex(w, h, "veins");
        tex.wrapMode = TextureWrapMode.Repeat;
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float v = Mathf.Sin(x * 0.09f + Mathf.Sin(y * 0.4f) * 2f) * Mathf.Sin(x * 0.031f + y * 0.2f);
            float vein = Mathf.Clamp01(1f - Mathf.Abs(v) * 6f);
            float shade = 0.75f + 0.25f * (1f - Mathf.Abs(y - h * 0.5f) / (h * 0.5f));
            Color c = Color.Lerp(TempoUITheme.Blood * shade, TempoUITheme.BloodBright, vein * 0.6f);
            px[y * w + x] = Px(c, 1f);
        }
        return Finish(tex, px);
    }

    private static Texture2D BuildGrain()
    {
        const int n = 128;
        var tex = NewTex(n, n, "grain");
        tex.wrapMode = TextureWrapMode.Repeat;
        var px = new Color32[n * n];
        var rng = new System.Random(7);
        for (int i = 0; i < px.Length; i++)
        {
            byte g = (byte)(118 + rng.Next(20));
            px[i] = new Color32(g, g, g, 255);
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }
}
