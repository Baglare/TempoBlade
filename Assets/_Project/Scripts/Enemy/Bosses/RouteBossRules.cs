using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Kralin Komutani'nin emirleri (yazi-masasi-2.md 4.2).</summary>
public enum CommanderOrder
{
    Surround = 0,      // "Kusat!": askerler oyuncunun cevresinde uc noktaya
    Cut = 1,           // "Kes!": askerler oyuncunun gittigi yolun onune
    Back = 2,          // "Geri!": askerler Komutan'in onunde kalkan duvari
    TakeCompanion = 3, // "Yanindakini al!": askerler once yoldasa (yoldas yoksa verilmez)
}

/// <summary>
/// Hat 3F: Kralin Komutani'nin saf kurallari. Komutan dovusmez, komuta eder: emir uyarisi (kendi ayaginin dibine bayrak
/// vurusu) biterse askerler emir noktalarina (Hat 3D Rally) yonelir; uyari sirasinda Parry'lenir ya da gardi kirilirsa emir
/// iptal olur, askerler 1,5 sn sasirir. Faz 2 (%50) kisa: askerler muhafiz olur, Komutan yakin dovuse iner (yari hizli,
/// disiplinli; can hasari 1,5 kat: faz kisa kalir).
/// </summary>
public static class CommanderOrders
{
    public const float ConfusedSeconds = 1.5f;
    /// <summary>Emir uyarisinin suresi (bayrak kalkar, emir sozu): Parry'ye yetisilebilir.</summary>
    public const float OrderWindup = 1.1f;
    /// <summary>Emirler arasi bekleme (bir emir bitince).</summary>
    public const float OrderEvery = 4.2f;
    /// <summary>Emrin gecerli suresi (Rally noktasinin omru).</summary>
    public const float OrderLasts = 3.6f;
    /// <summary>Kusat: uc nokta, oyuncudan bu uzaklikta.</summary>
    public const float SurroundRadius = 2.4f;
    /// <summary>Kes: oyuncunun yolunun bu kadar onu.</summary>
    public const float CutAhead = 3.2f;
    /// <summary>Geri: Komutan'in onunde bu uzaklikta.</summary>
    public const float BackFront = 1.8f;
    /// <summary>Oyuncu bu kadar yakinsa Komutan kendi savunma kombosunu yapar.</summary>
    public const float DefendWithin = 2.6f;
    /// <summary>Oyuncu bu kadar yakinsa askerleri geri cagirir (Geri!).</summary>
    public const float BackWhenWithin = 5.5f;
    /// <summary>Faz 2'de can hasari carpani (faz kisa).</summary>
    public const float Phase2DamageScale = 1.5f;
    /// <summary>Faz 2 hazirlik carpani ("yari hizli").</summary>
    public const float Phase2WindupScale = 1.6f;

    public static string Word(CommanderOrder o)
    {
        switch (o)
        {
            case CommanderOrder.Surround: return "Kuşat!";
            case CommanderOrder.Cut: return "Kes!";
            case CommanderOrder.Back: return "Geri!";
            default: return "Yanındakini al!";
        }
    }

    /// <summary>
    /// Duruma gore emir: oyuncu Komutan'a yakinsa Geri (kalkan); oyuncu hareket ediyorsa Kes; yoksa Kusat. Yoldas varsa her
    /// ucuncu emir Yanindakini al. Ayni emir art arda iki kez verilmez (Geri haric: tehdit surdukce kalkan kalir).
    /// </summary>
    public static CommanderOrder Choose(float playerToCommander, float playerSpeed, CommanderOrder? last, int issued, bool hasCompanion)
    {
        if (hasCompanion && issued % 3 == 2) return CommanderOrder.TakeCompanion;
        if (playerToCommander < BackWhenWithin) return CommanderOrder.Back;
        CommanderOrder pick = playerSpeed > 1.5f ? CommanderOrder.Cut : CommanderOrder.Surround;
        if (last.HasValue && last.Value == pick) pick = pick == CommanderOrder.Cut ? CommanderOrder.Surround : CommanderOrder.Cut;
        return pick;
    }

    /// <summary>Emrin noktalari (oyun duzlemi), arena icine kirpilmis. Kusat uc, digerleri bir nokta.</summary>
    public static List<Vector2> Points(CommanderOrder o, Vector2 player, Vector2 playerVelocity, Vector2 commander, Vector2 companion, Rect bounds, float margin = 1.0f)
    {
        var list = new List<Vector2>();
        switch (o)
        {
            case CommanderOrder.Surround:
            {
                // Uc nokta: biri Komutan'in tersinde (kacis yolunu tutar), ikisi 120 derece yanlarda.
                Vector2 away = player - commander;
                float a0 = away.sqrMagnitude > 0.0001f ? Mathf.Atan2(away.y, away.x) : 0f;
                for (int i = 0; i < 3; i++)
                {
                    float a = a0 + i * Mathf.PI * 2f / 3f;
                    list.Add(player + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * SurroundRadius);
                }
                break;
            }
            case CommanderOrder.Cut:
            {
                Vector2 dir = playerVelocity.sqrMagnitude > 0.04f ? playerVelocity.normalized
                    : (player - commander).sqrMagnitude > 0.0001f ? (player - commander).normalized : Vector2.right;
                list.Add(player + dir * CutAhead);
                break;
            }
            case CommanderOrder.Back:
            {
                Vector2 toPlayer = player - commander;
                Vector2 dir = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : Vector2.down;
                list.Add(commander + dir * BackFront);
                break;
            }
            default:
                list.Add(companion);
                break;
        }
        for (int i = 0; i < list.Count; i++) list[i] = ClampInto(list[i], bounds, margin);
        return list;
    }

    public static Vector2 ClampInto(Vector2 p, Rect b, float margin)
    {
        if (b.width <= margin * 2f || b.height <= margin * 2f) return p;
        return new Vector2(Mathf.Clamp(p.x, b.xMin + margin, b.xMax - margin), Mathf.Clamp(p.y, b.yMin + margin, b.yMax - margin));
    }

    /// <summary>Komutan'in durdugu arka nokta: oyuncunun baslangicindan en uzak kenarin yakini.</summary>
    public static Vector2 RearPoint(Rect bounds, Vector2 playerStart, float inset = 2.2f)
    {
        Vector2 c = bounds.center;
        Vector2 d = c - playerStart;
        if (d.sqrMagnitude < 0.0001f) d = Vector2.up;
        // Uzun eksen boyunca, oyuncunun tersine.
        if (Mathf.Abs(d.x) * bounds.height >= Mathf.Abs(d.y) * bounds.width)
            return new Vector2(d.x > 0f ? bounds.xMax - inset : bounds.xMin + inset, c.y);
        return new Vector2(c.x, d.y > 0f ? bounds.yMax - inset : bounds.yMin + inset);
    }
}

/// <summary>
/// Hat 3F: Heroine'in Sovalyesi (yazi-masasi-2.md 4.3). Sovalye cemberin (kapinin izi) icinde durur ve asla disina cikmaz.
/// Oyuncu disaridaysa mesafeli (kalkan firlatma, yer dalgasi, mermi yelpazesi); icerideyse hizli ve olumcul (kisa zincir,
/// kombo, gard). Faz 2 (%50) cember daralir; gardi kirilinca cemberden bir adim disari tokezler: tek acik an.
/// </summary>
public static class KnightCircleRules
{
    public const float Radius1 = 3.6f;
    public const float Radius2 = 2.4f;
    public const float ShrinkSeconds = 1.0f;
    /// <summary>Sovalyenin govdesi cember kenarina bu kadar yaklasabilir (govde disari tasmaz).</summary>
    public const float BodyMargin = 0.45f;
    /// <summary>Tokezleme: cember kenarindan bu kadar disari.</summary>
    public const float StumbleOut = 1.2f;
    public const float StumbleSeconds = 0.25f;
    /// <summary>Tokezledikten sonra disarida kaldigi (acik) sure.</summary>
    public const float OpenSeconds = 1.8f;

    public static readonly string[] OutsideMoves = { "fan", "ground_slam", "fan#2" };
    public static readonly string[] InsideMoves = { "chain", "combo", "guard" };

    public static float RadiusAt(int phase, float sincePhase2)
    {
        if (phase < 1) return Radius1;
        float k = Mathf.Clamp01(sincePhase2 / ShrinkSeconds);
        return Mathf.Lerp(Radius1, Radius2, k * k * (3f - 2f * k));
    }

    public static bool Inside(Vector2 p, Vector2 center, float radius) => (p - center).sqrMagnitude <= radius * radius;

    /// <summary>
    /// S24: faz 2 cemberi ilk cemberin (kapinin izi) icinde kalarak daralir. shrinkDir sifirsa ayni merkezde; birim yonse
    /// cember ilk cembere ic teget kalacak sekilde o yone kayarak daralir (Sovalye ilk cemberin disina hicbir zaman cikmaz).
    /// </summary>
    public static Vector2 CenterAt(Vector2 origin, Vector2 shrinkDir, float radius)
    {
        return origin + shrinkDir * Mathf.Max(0f, Radius1 - radius);
    }

    /// <summary>
    /// S24: daralma yonu. Ayni merkezli son cemberden oyuncuya atis hatti varsa sifir (eski davranis). Yoksa oyuncu yonune en
    /// yakin adaydan baslayarak (0, +1, -1, +2 ... adim) son cemberinden hat veren ilk yon. Hicbiri vermezse sifir.
    /// finalHasLine: verilen son cember merkezinden oyuncuya atis noktasi var mi.
    /// </summary>
    public static Vector2 PickShrinkDir(Vector2 origin, Vector2 player, int angles, Func<Vector2, bool> finalHasLine)
    {
        if (finalHasLine == null || angles <= 0 || finalHasLine(origin)) return Vector2.zero;
        Vector2 to = player - origin;
        float baseAngle = to.sqrMagnitude > 0.0001f ? Mathf.Atan2(to.y, to.x) : -Mathf.PI * 0.5f;
        float offset = Radius1 - Radius2;
        for (int i = 0; i < angles; i++)
        {
            int k = (i + 1) / 2 * (i % 2 == 1 ? 1 : -1);
            float a = baseAngle + k * Mathf.PI * 2f / angles;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            if (finalHasLine(origin + dir * offset)) return dir;
        }
        return Vector2.zero;
    }

    /// <summary>Sovalyenin govdesi cemberin icinde kalir.</summary>
    public static Vector2 Keep(Vector2 p, Vector2 center, float radius)
    {
        float r = Mathf.Max(0.05f, radius - BodyMargin);
        Vector2 d = p - center;
        return d.sqrMagnitude <= r * r ? p : center + d.normalized * r;
    }

    /// <summary>Tokezleme noktasi: merkezden oyuncunun tersine degil, bulundugu yonde, kenardan bir adim disari.</summary>
    public static Vector2 StumblePoint(Vector2 knight, Vector2 center, float radius, Vector2 player)
    {
        Vector2 d = knight - center;
        if (d.sqrMagnitude < 0.01f) d = player - center;
        if (d.sqrMagnitude < 0.0001f) d = Vector2.down;
        return center + d.normalized * (radius + StumbleOut);
    }

    /// <summary>Oyuncu disarida: mesafeli; icerde: yakin. Sira dongusel (ayni hamle art arda gelmez).</summary>
    public static string Pick(bool playerInside, int counter)
    {
        string[] pool = playerInside ? InsideMoves : OutsideMoves;
        return pool[((counter % pool.Length) + pool.Length) % pool.Length];
    }
}
