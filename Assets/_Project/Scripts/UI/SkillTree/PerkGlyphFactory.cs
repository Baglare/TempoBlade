using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Skill tree gorselleri icin tek uretici (F5c). El cizimi illustrasyon yok: her perk'in isareti kimlikten kararli bir rune
/// (PerkGlyphSeed) + agac motifi olarak dokuya cizilir. Gercek illustrasyon gelince Resources/UI/Perks/&lt;kimlik&gt; dokusu
/// (Texture2D olarak; PNG Multiple dilim tuzagi yuzunden Sprite degil) once denenir, yoksa prosedurel doku uretilir.
/// Cerceve sekli tur bilgisidir: Temel sade kare, Yan elmas, Buyuk altigen amblem, Ustalik centikli hareketli muhur.
/// Rozetler (alinmis, alinabilir, kilit...) de burada cizilir; boylece font atlasina yeni karakter eklenmez.
/// Tum dokular onbellekte tutulur, ayni kimlik ikinci kez cizilmez.
/// </summary>
public static class PerkGlyphFactory
{
    public enum Badge { Check, Plus, Coin, Ring, Lock, Stamp, Slash, Star, Pin }

    private const int RuneSize = 64;
    private const int EmblemSize = 128;
    private const int FrameSize = 64;
    private const int BadgeSize = 32;

    private static readonly Dictionary<string, Texture2D> runes = new Dictionary<string, Texture2D>();
    private static readonly Dictionary<string, Texture2D> emblems = new Dictionary<string, Texture2D>();
    private static readonly Dictionary<int, Sprite> frames = new Dictionary<int, Sprite>();
    private static readonly Dictionary<int, Sprite> sealRings = new Dictionary<int, Sprite>();
    private static readonly Dictionary<int, Sprite> badges = new Dictionary<int, Sprite>();
    private static Sprite disc, ring;

    // ───────────────────────── renkler ─────────────────────────

    public static readonly Color DashColor = TempoUITheme.Hex(0x22D3EE);
    public static readonly Color ParryColor = TempoUITheme.Hex(0xF2B544);
    public static readonly Color CadenceColor = TempoUITheme.Hex(0x8B5CF6);
    public static readonly Color OverdriveColor = TempoUITheme.Hex(0xEF4444);
    public static readonly Color HumanColor = TempoUITheme.Hex(0xE8E2D0);
    public static readonly Color HumanSilver = TempoUITheme.Hex(0xC9CED6);
    public static readonly Color DemonColor = TempoUITheme.Hex(0xDC2646);
    public static readonly Color Obsidian = TempoUITheme.Hex(0x120A0E);

    /// <summary>Agacin ana rengi (belge 6 ornek paleti).</summary>
    public static Color TreeColor(string tree)
    {
        switch (tree)
        {
            case SkillTreeIds.Dash: return DashColor;
            case SkillTreeIds.Parry: return ParryColor;
            case SkillTreeIds.Cadence: return CadenceColor;
            case SkillTreeIds.Overdrive: return OverdriveColor;
            case SkillTreeIds.Human: return HumanColor;
            case SkillTreeIds.Demon: return DemonColor;
            default: return TempoUITheme.TextDim;
        }
    }

    /// <summary>Muhur parcasinin dolgu rengi.</summary>
    public static Color SealFill(string tree)
    {
        if (tree == SkillTreeIds.Human) return TempoUITheme.Hex(0x1D1C19);
        if (tree == SkillTreeIds.Demon) return Obsidian;
        return Color.Lerp(TempoUITheme.Hex(0x121212), TreeColor(tree), 0.07f);
    }

    /// <summary>Catlak kenari rengi (Insan gumus dikis, Iblis kizil sizinti).</summary>
    public static Color SealEdge(string tree)
    {
        if (tree == SkillTreeIds.Human) return HumanSilver;
        return TreeColor(tree);
    }

    // ───────────────────────── perk isareti ─────────────────────────

    /// <summary>Perk'in isaret dokusu (beyaz + alfa; rengini cagiran verir). Resources/UI/Perks/&lt;kimlik&gt; varsa o kullanilir.</summary>
    public static Texture2D Rune(string perkId)
    {
        if (string.IsNullOrEmpty(perkId)) return null;
        Texture2D t;
        if (runes.TryGetValue(perkId, out t) && t != null) return t;

        t = Resources.Load<Texture2D>("UI/Perks/" + perkId);
        if (t == null) t = BuildRune(perkId);
        runes[perkId] = t;
        return t;
    }

    /// <summary>Gercek illustrasyon var mi (o zaman renklendirilmeden gosterilir).</summary>
    public static bool HasIllustration(string perkId)
    {
        Texture2D t = Rune(perkId);
        return t != null && !t.name.StartsWith("PerkRune_", StringComparison.Ordinal);
    }

    private static Texture2D BuildRune(string perkId)
    {
        PerkDef d = PerkCatalog.Get(perkId);
        string tree = d != null ? d.tree : string.Empty;
        PerkKind kind = d != null ? d.kind : PerkKind.Temel;
        List<PerkRuneStroke> strokes = PerkGlyphSeed.Strokes(perkId);
        float width = kind == PerkKind.Temel ? 0.085f : kind == PerkKind.Yan ? 0.075f : kind == PerkKind.Buyuk ? 0.095f : 0.105f;

        var px = new Color32[RuneSize * RuneSize];
        for (int y = 0; y < RuneSize; y++)
        for (int x = 0; x < RuneSize; x++)
        {
            float u = (x + 0.5f) / RuneSize * 2f - 1f;
            float v = (y + 0.5f) / RuneSize * 2f - 1f;
            float motif = Coverage(MotifDistance(tree, u * 1.15f, v * 1.15f) - 0.035f, RuneSize);
            float rune = 0f;
            for (int i = 0; i < strokes.Count; i++)
            {
                PerkRuneStroke s = strokes[i];
                float d0 = SegDist(u, v, L(s.ax), L(s.ay), L(s.bx), L(s.by));
                rune = Mathf.Max(rune, Coverage(d0 - width * 0.5f, RuneSize));
            }
            // uclarda kucuk noktalar: rune'u okunur kilar
            for (int i = 0; i < strokes.Count; i++)
            {
                float dd = Mathf.Sqrt(Sq(u - L(strokes[i].ax)) + Sq(v - L(strokes[i].ay)));
                rune = Mathf.Max(rune, Coverage(dd - width * 0.8f, RuneSize));
            }
            float a = Mathf.Max(rune, motif * 0.26f);
            px[y * RuneSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
        }
        return MakeTexture("PerkRune_" + perkId, RuneSize, px);
    }

    private static float L(int lattice) { return -0.62f + lattice * 0.31f; }

    // ───────────────────────── agac amblemi ─────────────────────────

    /// <summary>Agacin cekirdek amblemi (motif, beyaz + alfa).</summary>
    public static Texture2D Emblem(string tree)
    {
        string key = tree ?? string.Empty;
        Texture2D t;
        if (emblems.TryGetValue(key, out t) && t != null) return t;
        var px = new Color32[EmblemSize * EmblemSize];
        for (int y = 0; y < EmblemSize; y++)
        for (int x = 0; x < EmblemSize; x++)
        {
            float u = (x + 0.5f) / EmblemSize * 2f - 1f;
            float v = (y + 0.5f) / EmblemSize * 2f - 1f;
            float a = Coverage(MotifDistance(tree, u, v) - 0.045f, EmblemSize);
            px[y * EmblemSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
        }
        t = MakeTexture("TreeEmblem_" + key, EmblemSize, px);
        emblems[key] = t;
        return t;
    }

    /// <summary>Agac motifinin (birim karede, -1..1) en yakin cizgiye uzakligi.</summary>
    private static float MotifDistance(string tree, float u, float v)
    {
        switch (tree)
        {
            case SkillTreeIds.Dash: // iki ok basi: hiz ve yon
                return Mathf.Min(
                    Mathf.Min(SegDist(u, v, -0.55f, 0.5f, -0.05f, 0f), SegDist(u, v, -0.05f, 0f, -0.55f, -0.5f)),
                    Mathf.Min(SegDist(u, v, 0.0f, 0.5f, 0.5f, 0f), SegDist(u, v, 0.5f, 0f, 0.0f, -0.5f)));
            case SkillTreeIds.Parry: // capraz iki bicak + kabza
            {
                float a = Mathf.Min(SegDist(u, v, -0.6f, -0.6f, 0.6f, 0.6f), SegDist(u, v, 0.6f, -0.6f, -0.6f, 0.6f));
                float g = Mathf.Min(SegDist(u, v, -0.62f, -0.32f, -0.32f, -0.62f), SegDist(u, v, 0.62f, -0.32f, 0.32f, -0.62f));
                return Mathf.Min(a, g);
            }
            case SkillTreeIds.Cadence: // uc ses dalgasi yayi + nota noktasi
            {
                float r = Mathf.Sqrt(Sq(u + 0.45f) + Sq(v));
                float ang = Mathf.Atan2(v, u + 0.45f) * Mathf.Rad2Deg;
                float arcs = 9f;
                if (Mathf.Abs(ang) < 55f)
                    arcs = Mathf.Min(Mathf.Abs(r - 0.45f), Mathf.Min(Mathf.Abs(r - 0.75f), Mathf.Abs(r - 1.05f)));
                return Mathf.Min(arcs, Mathf.Max(0f, r - 0.12f));
            }
            case SkillTreeIds.Overdrive: // yukselen uc alev dili
                return Mathf.Min(
                    Mathf.Min(SegDist(u, v, -0.6f, -0.55f, -0.3f, 0.2f), SegDist(u, v, -0.3f, 0.2f, 0f, -0.55f)),
                    Mathf.Min(Mathf.Min(SegDist(u, v, -0.25f, -0.55f, 0.1f, 0.65f), SegDist(u, v, 0.1f, 0.65f, 0.4f, -0.55f)),
                              Mathf.Min(SegDist(u, v, 0.3f, -0.55f, 0.6f, 0.05f), SegDist(u, v, 0.6f, 0.05f, 0.75f, -0.55f))));
            case SkillTreeIds.Human: // kirik boynuz hilali + onarim dikisleri
            {
                float r = Mathf.Sqrt(Sq(u) + Sq(v + 0.1f));
                float ang = Mathf.Atan2(v + 0.1f, u) * Mathf.Rad2Deg;
                float horn = ang > -10f && ang < 190f ? Mathf.Abs(r - 0.58f) : 9f;
                float s1 = SegDist(u, v, -0.12f, 0.36f, -0.12f, 0.62f);
                float s2 = SegDist(u, v, 0.12f, 0.36f, 0.12f, 0.62f);
                float bar = SegDist(u, v, -0.4f, -0.45f, 0.4f, -0.45f);
                return Mathf.Min(Mathf.Min(horn, bar), Mathf.Min(s1, s2));
            }
            case SkillTreeIds.Demon: // catlak halka + iki dis
            {
                float r = Mathf.Sqrt(Sq(u) + Sq(v));
                float ang = Mathf.Atan2(v, u) * Mathf.Rad2Deg;
                float ringD = (ang > 75f && ang < 105f) ? 9f : Mathf.Abs(r - 0.62f);
                float crack = Mathf.Min(SegDist(u, v, 0f, 0.62f, -0.12f, 0.25f), SegDist(u, v, -0.12f, 0.25f, 0.08f, 0f));
                float fang = Mathf.Min(Mathf.Min(SegDist(u, v, -0.35f, -0.1f, -0.22f, -0.42f), SegDist(u, v, -0.22f, -0.42f, -0.1f, -0.1f)),
                                       Mathf.Min(SegDist(u, v, 0.1f, -0.1f, 0.22f, -0.42f), SegDist(u, v, 0.22f, -0.42f, 0.35f, -0.1f)));
                return Mathf.Min(Mathf.Min(ringD, crack), fang);
            }
            default:
                return Mathf.Abs(Mathf.Sqrt(u * u + v * v) - 0.5f);
        }
    }

    // ───────────────────────── cerceveler ─────────────────────────

    /// <summary>Turun cerceve sprite'i. filled true ise dolu zemin, false ise 3 px kenar.</summary>
    public static Sprite Frame(PerkKind kind, bool filled)
    {
        int key = (int)kind * 2 + (filled ? 1 : 0);
        Sprite s;
        if (frames.TryGetValue(key, out s) && s != null) return s;
        var px = new Color32[FrameSize * FrameSize];
        float edge = 3.2f / FrameSize * 2f;
        for (int y = 0; y < FrameSize; y++)
        for (int x = 0; x < FrameSize; x++)
        {
            float u = (x + 0.5f) / FrameSize * 2f - 1f;
            float v = (y + 0.5f) / FrameSize * 2f - 1f;
            float d = ShapeDistance(kind, u, v);
            float a = filled ? Coverage(d, FrameSize) : Coverage(Mathf.Abs(d + edge * 0.5f) - edge * 0.5f, FrameSize);
            px[y * FrameSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
        }
        s = MakeSprite("PerkFrame_" + kind + (filled ? "_Fill" : "_Edge"), FrameSize, px);
        frames[key] = s;
        return s;
    }

    private static float ShapeDistance(PerkKind kind, float u, float v)
    {
        switch (kind)
        {
            case PerkKind.Temel: // koseleri kirpilmis sade kare
            {
                float b = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) - 0.86f;
                float c = (Mathf.Abs(u) + Mathf.Abs(v)) / 1.4142f - 1.05f;
                return Mathf.Max(b, c);
            }
            case PerkKind.Yan: // elmas
                return (Mathf.Abs(u) + Mathf.Abs(v)) / 1.4142f - 0.66f;
            case PerkKind.Buyuk: // altigen amblem
            {
                float ax = Mathf.Abs(u), ay = Mathf.Abs(v);
                return Mathf.Max(ax * 0.866f + ay * 0.5f, ay) - 0.84f;
            }
            default: // daire muhur
                return Mathf.Sqrt(u * u + v * v) - 0.9f;
        }
    }

    /// <summary>Ustalik muhrunun centikli dis halkasi (centik sayisi perk'e ozgu, 5-11).</summary>
    public static Sprite SealRing(int notches)
    {
        notches = Mathf.Clamp(notches, 3, 24);
        Sprite s;
        if (sealRings.TryGetValue(notches, out s) && s != null) return s;
        const int size = 96;
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (x + 0.5f) / size * 2f - 1f;
            float v = (y + 0.5f) / size * 2f - 1f;
            float r = Mathf.Sqrt(u * u + v * v);
            float ang = Mathf.Atan2(v, u);
            float ringA = Coverage(Mathf.Abs(r - 0.9f) - 0.03f, size);
            float t = Mathf.Repeat(ang / (Mathf.PI * 2f) * notches, 1f);
            float tooth = (t < 0.28f) ? Coverage(Mathf.Abs(r - 0.82f) - 0.07f, size) : 0f;
            float inner = Coverage(Mathf.Abs(r - 0.7f) - 0.012f, size) * 0.6f;
            float a = Mathf.Max(ringA, Mathf.Max(tooth, inner));
            px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
        }
        s = MakeSprite("PerkSealRing_" + notches, size, px);
        sealRings[notches] = s;
        return s;
    }

    // ───────────────────────── rozetler ─────────────────────────

    public static Sprite BadgeSprite(Badge b)
    {
        int key = (int)b;
        Sprite s;
        if (badges.TryGetValue(key, out s) && s != null) return s;
        var px = new Color32[BadgeSize * BadgeSize];
        for (int y = 0; y < BadgeSize; y++)
        for (int x = 0; x < BadgeSize; x++)
        {
            float u = (x + 0.5f) / BadgeSize * 2f - 1f;
            float v = (y + 0.5f) / BadgeSize * 2f - 1f;
            float a = Coverage(BadgeDistance(b, u, v), BadgeSize);
            px[y * BadgeSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
        }
        s = MakeSprite("PerkBadge_" + b, BadgeSize, px);
        badges[key] = s;
        return s;
    }

    private static float BadgeDistance(Badge b, float u, float v)
    {
        const float w = 0.13f;
        float r = Mathf.Sqrt(u * u + v * v);
        switch (b)
        {
            case Badge.Check:
                return Mathf.Min(SegDist(u, v, -0.55f, 0.02f, -0.15f, -0.4f), SegDist(u, v, -0.15f, -0.4f, 0.6f, 0.45f)) - w;
            case Badge.Plus:
                return Mathf.Min(SegDist(u, v, -0.55f, 0f, 0.55f, 0f), SegDist(u, v, 0f, -0.55f, 0f, 0.55f)) - w;
            case Badge.Coin:
                return Mathf.Min(Mathf.Abs(r - 0.52f) - w * 0.8f, r - 0.16f);
            case Badge.Ring: // on kosul: iki halkali zincir
            {
                float a = Mathf.Abs(Mathf.Sqrt(Sq(u + 0.25f) + v * v) - 0.33f) - w * 0.7f;
                float c = Mathf.Abs(Mathf.Sqrt(Sq(u - 0.25f) + v * v) - 0.33f) - w * 0.7f;
                return Mathf.Min(a, c);
            }
            case Badge.Lock:
            {
                float body = Mathf.Max(Mathf.Abs(u) - 0.5f, Mathf.Abs(v + 0.25f) - 0.38f);
                float sh = (v > -0.1f) ? Mathf.Abs(Mathf.Sqrt(u * u + Sq(v - 0.15f)) - 0.3f) - w * 0.75f : 9f;
                return Mathf.Min(body, sh);
            }
            case Badge.Stamp:
                return Mathf.Min(Mathf.Abs(r - 0.7f) - w * 0.7f,
                    Mathf.Min(SegDist(u, v, -0.4f, -0.4f, 0.4f, 0.4f), SegDist(u, v, 0.4f, -0.4f, -0.4f, 0.4f)) - w * 0.7f);
            case Badge.Slash:
                return Mathf.Min(SegDist(u, v, -0.6f, -0.6f, 0.6f, 0.6f), SegDist(u, v, 0.6f, -0.6f, -0.6f, 0.6f)) - w;
            case Badge.Star:
            {
                float ang = Mathf.Atan2(v, u) + Mathf.PI * 0.5f;
                float k = Mathf.Repeat(ang / (Mathf.PI * 2f) * 5f, 1f);
                float lim = Mathf.Lerp(0.38f, 0.85f, 1f - Mathf.Abs(k - 0.5f) * 2f); // k = 0.5 sivri uc
                return r - lim;
            }
            default: // Pin: plan isareti (bayrak)
                return Mathf.Min(SegDist(u, v, -0.4f, -0.7f, -0.4f, 0.7f) - w * 0.8f,
                    Mathf.Max(Mathf.Max(-(u + 0.4f), u - 0.5f), Mathf.Abs(v - 0.35f) - 0.32f));
        }
    }

    // ───────────────────────── temel sekiller ─────────────────────────

    /// <summary>Dolu daire (cekirdek, madalyon).</summary>
    public static Sprite Disc
    {
        get
        {
            if (disc != null) return disc;
            const int size = 128;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                float a = Coverage(Mathf.Sqrt(u * u + v * v) - 0.98f, size);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            disc = MakeSprite("SealDisc", size, px);
            return disc;
        }
    }

    /// <summary>Ince halka (Image.Type.Filled + Radial360 ile XP gostergesi).</summary>
    public static Sprite RingSprite
    {
        get
        {
            if (ring != null) return ring;
            const int size = 256;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                float a = Coverage(Mathf.Abs(Mathf.Sqrt(u * u + v * v) - 0.93f) - 0.045f, size);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            ring = MakeSprite("SealRing", size, px);
            return ring;
        }
    }

    // ───────────────────────── yardimcilar ─────────────────────────

    private static float Sq(float a) { return a * a; }

    /// <summary>Isaretli uzakliktan (birim kare -1..1) yumusak kenarli kaplama.</summary>
    private static float Coverage(float signedDistance, int size)
    {
        float px = signedDistance * size * 0.5f;
        return Mathf.Clamp01(0.5f - px);
    }

    private static float SegDist(float px, float py, float ax, float ay, float bx, float by)
    {
        float dx = bx - ax, dy = by - ay;
        float len = dx * dx + dy * dy;
        float t = len > 1e-6f ? Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / len) : 0f;
        float cx = ax + dx * t - px, cy = ay + dy * t - py;
        return Mathf.Sqrt(cx * cx + cy * cy);
    }

    private static Texture2D MakeTexture(string name, int size, Color32[] px)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
            hideFlags = HideFlags.DontSave
        };
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return tex;
    }

    private static Sprite MakeSprite(string name, int size, Color32[] px)
    {
        Texture2D tex = MakeTexture(name, size, px);
        Sprite s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        s.name = name;
        s.hideFlags = HideFlags.DontSave;
        return s;
    }
}
