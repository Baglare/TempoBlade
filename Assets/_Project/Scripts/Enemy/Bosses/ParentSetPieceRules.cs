using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Dogum odasinin bes capasi (yazi-masasi-2.md 4.4): Silahtar'in tuttugu kapi, pencere, besik, yatak, Ebe'nin donmus elleri.</summary>
public enum HeroineAnchor { Door = 0, Window = 1, Cradle = 2, Bed = 3, MidwifeHands = 4 }

/// <summary>
/// Dokuz Ay'in bir ayi (formu). Veri olarak tutulur (HeroineFormChainSO; 3C, Kilic Ustasi Ayaz bu tabloyu okur).
/// move: boss hamle kimligi (EnemyMoveLibrary.BossKey: dash, leap, shadow_dash, chain, delayed, ground_slam).
/// strikes: ayni formda art arda darbe (8. ay dort atlayis); strikeGap: darbeler arasi (sn).
/// echoAnchor / echoDelay: yanki (7. ay): ilk darbeden echoDelay sn sonra ikinci capadan ayni vurus.
/// </summary>
[Serializable]
public class HeroineForm
{
    public int month = 1;
    public string move = "dash";
    public HeroineAnchor anchor = HeroineAnchor.Bed;
    public int strikes = 1;
    public float strikeGap = 0.45f;
    public bool hasEcho;
    public HeroineAnchor echoAnchor = HeroineAnchor.Window;
    public float echoDelay = 0.3f;
    [TextArea(1, 3)] public string line = "";
}

/// <summary>
/// Heroine faz 3 "Dokuz Ay" (kullanici onayli 2026-12-05): sekiz form saldiri, dokuzuncu ay aciklik (Pencere). Saf.
/// Form basarisi: oyuncu vurulmadan biterse ay ilerler; vurulursa ay tekrarlanir (cumle daha kirik). Formlar arasi bekleme
/// 1,4 sn'den 0,6 sn'ye iner.
/// </summary>
public static class HeroineFormChain
{
    public const int Months = 9, AttackForms = 8;
    public const float FirstInterval = 1.4f, LastInterval = 0.6f;
    public const string WindowLine = "Dokuzuncu ay geldin. Ve ben seni bir kez bile...";
    public const string WindowLineGiven = "...bir kez bile tutamadım. Al. Artık senin.";
    public const string WindowLineCut = "Dokuzuncu ay geldin. Ve ben seni bir k—";
    public const HeroineAnchor WindowAnchor = HeroineAnchor.Cradle;

    /// <summary>Ay (1..8) oncesi bekleme: dogrusal 1,4 -> 0,6.</summary>
    public static float IntervalFor(int month)
    {
        int m = Math.Max(1, Math.Min(AttackForms, month));
        return FirstInterval + (LastInterval - FirstInterval) * (m - 1) / (AttackForms - 1);
    }

    public static List<HeroineForm> Default() => new List<HeroineForm>
    {
        new HeroineForm { month = 1, move = "dash", anchor = HeroineAnchor.Bed,
            line = "İlk ay seni bilmiyordum. Yalnız yoruluyordum." },
        new HeroineForm { month = 2, move = "leap", anchor = HeroineAnchor.Window,
            line = "İkinci ay sabahları kılıcımı tutamadım." },
        new HeroineForm { month = 3, move = "shadow_dash", anchor = HeroineAnchor.Door,
            line = "Üçüncü ay kimseye söylemedim. Ona bile." },
        new HeroineForm { month = 4, move = "chain", anchor = HeroineAnchor.Cradle,
            line = "Dördüncü ay kıpırdadın. Savaş masasında güldüm." },
        new HeroineForm { month = 5, move = "delayed", anchor = HeroineAnchor.MidwifeHands,
            line = "Beşinci ay sana ad aradım... hepsi silah adıydı." },
        new HeroineForm { month = 6, move = "ground_slam", anchor = HeroineAnchor.Bed,
            line = "Altıncı ay zırhım kapanmadı. Ben de çıkardım." },
        new HeroineForm { month = 7, move = "dash", anchor = HeroineAnchor.Door, hasEcho = true, echoAnchor = HeroineAnchor.Window, echoDelay = 0.3f,
            line = "Yedinci ay öğrendim: ikisi de seni istiyordu." },
        new HeroineForm { month = 8, move = "leap", anchor = HeroineAnchor.Window, strikes = 4, strikeGap = 0.45f,
            line = "Sekizinci ay... kaçacak yer aradım. Senin için. Senin için!" },
    };

    /// <summary>
    /// Tekrarlanan ayin kirik cumlesi: ilk iki kelime tekrarlanir, cumlenin yalniz ilk cumlesi kalir
    /// ("Dorduncu ay... dorduncu ay kipirdadin."). Her tekrarda bas bir kez daha yinelenir.
    /// </summary>
    public static string Broken(string line, int repeat)
    {
        if (string.IsNullOrEmpty(line) || repeat <= 0) return line ?? "";
        string[] w = line.Split(' ');
        if (w.Length < 3) return line;
        string head = (w[0] + " " + w[1]).TrimEnd('.', ',', '!', '?');
        string rest = string.Join(" ", w, 2, w.Length - 2);
        int dot = rest.IndexOfAny(new[] { '.', '!', ':' });
        if (dot >= 0) rest = rest.Substring(0, dot + 1);
        if (!rest.EndsWith(".") && !rest.EndsWith("!")) rest += ".";
        string lowHead = head.Length > 0 ? char.ToLowerInvariant(head[0]) + head.Substring(1) : head;
        if (head.Length > 0 && head[0] == 'İ') lowHead = "i" + head.Substring(1); // Turkce buyuk I noktali
        string s = head + "...";
        for (int i = 1; i < repeat; i++) s += " " + lowHead + "...";
        return s + " " + lowHead + " " + rest;
    }

    /// <summary>Form zinciri gecerli mi (sekiz ay, aylar 1..8 sirali, hamle bos degil).</summary>
    public static List<string> Validate(IList<HeroineForm> forms)
    {
        var issues = new List<string>();
        if (forms == null || forms.Count != AttackForms) { issues.Add("sekiz form gerekir"); return issues; }
        for (int i = 0; i < forms.Count; i++)
        {
            HeroineForm f = forms[i];
            if (f == null) { issues.Add("bos form " + i); continue; }
            if (f.month != i + 1) issues.Add("ay sirasi " + i);
            if (string.IsNullOrEmpty(f.move)) issues.Add("hamle yok " + i);
            if (f.strikes < 1) issues.Add("darbe sayisi " + i);
            if (string.IsNullOrEmpty(f.line)) issues.Add("cumle yok " + i);
        }
        return issues;
    }
}

/// <summary>Dokuz Ay ilerleyisi (saf): ay basari/tekrar sayaci.</summary>
public sealed class NineMonthsState
{
    public int Month { get; private set; } = 1;       // 1..8 form, 9 aciklik
    public int Repeats { get; private set; }          // bu ayin tekrar sayisi
    public int TotalRepeats { get; private set; }
    public bool AtWindow => Month > HeroineFormChain.AttackForms;

    /// <summary>Form bitti: vuruldu mu. Vurulduysa ay tekrarlanir; degilse ilerler.</summary>
    public void Finish(bool playerWasHit)
    {
        if (AtWindow) return;
        if (playerWasHit) { Repeats++; TotalRepeats++; return; }
        Month++;
        Repeats = 0;
    }
}

/// <summary>
/// Demon King faz 3 "Bes Yuk" (kullanici onayli 2026-12-05): her yuk tek devasa vurus; vurdugu serit yariga acilir, oda kuculur.
/// Seritler kenarlardan iceri (sol, sag, arka, on) gelir; besinci ortayi boler ve oyuncunun olmadigi yarida kalir. En kucuk zemin
/// oyuncunun rahat kacacagi kadar kalir (MinFloorWidth x MinFloorHeight). Saf.
/// </summary>
public static class BurdenRules
{
    public const int Burdens = 5;
    public const float EdgeFraction = 0.2f;
    public const float MinFloorWidth = 5f, MinFloorHeight = 3.2f;
    public const float CenterBand = 1.6f;

    public static readonly string[] Lines =
    {
        "Taht. Senden önce oturduğum.",
        "Halk. Bana emanet edilen.",
        "Emir. O gece verdiğim.",
        "Boynuz. Kendi kırdığım.",
        "Sen. Taşıyamadığım tek şey.",
    };
    /// <summary>Yuklerin hamlesi: 1 kizil yer vurusu, 2 agir baski (carpisma), 3 yarim oda yayi, 4 iki elle carpisma, 5 merkeze inis.</summary>
    public static readonly string[] Moves = { "ground_slam", "combo", "ground_slam", "chain", "leap" };
    public const string WindowLine = "Yükü bırakmayı...";
    public const string WindowLineGiven = "Yükü bırakmayı bilmiyordum. Sen bil.";
    public const string WindowLineCut = "Yükü bırak—";

    /// <summary>k. yukun (0..4) yariga acilan seridi. playerX: besinci serit icin oyuncunun yari secimi.</summary>
    public static Rect Band(Rect arena, int k, float playerX)
    {
        float w = arena.width * EdgeFraction, h = arena.height * EdgeFraction;
        Rect floor = FloorAfter(arena, Math.Min(k, 4), playerX);
        switch (k)
        {
            case 0: return new Rect(arena.xMin, arena.yMin, w, arena.height);
            case 1: return new Rect(arena.xMax - w, arena.yMin, w, arena.height);
            case 2: return new Rect(floor.xMin, arena.yMax - h, floor.width, h);
            case 3: return new Rect(floor.xMin, arena.yMin, floor.width, h);
            default:
            {
                // Ortadan bol: oyuncunun olmadigi yari yariga gider; serit yarinin tamami, oyuncu yarisi en az MinFloor kalir.
                float mid = floor.center.x;
                bool playerLeft = playerX < mid;
                float half = Math.Max(0f, floor.width * 0.5f - CenterBand * 0.5f);
                return playerLeft
                    ? new Rect(mid - CenterBand * 0.5f, floor.yMin, half + CenterBand, floor.height)
                    : new Rect(floor.xMin, floor.yMin, half + CenterBand, floor.height);
            }
        }
    }

    /// <summary>k yuk dustukten sonra kalan zemin (k = 0..5).</summary>
    public static Rect FloorAfter(Rect arena, int k, float playerX)
    {
        float w = arena.width * EdgeFraction, h = arena.height * EdgeFraction;
        float x0 = arena.xMin + (k >= 1 ? w : 0f), x1 = arena.xMax - (k >= 2 ? w : 0f);
        float y1 = arena.yMax - (k >= 3 ? h : 0f), y0 = arena.yMin + (k >= 4 ? h : 0f);
        var r = Rect.MinMaxRect(x0, y0, x1, y1);
        if (k < 5) return r;
        float mid = r.center.x;
        return playerX < mid ? Rect.MinMaxRect(r.xMin, r.yMin, mid - CenterBand * 0.5f, r.yMax)
                             : Rect.MinMaxRect(mid + CenterBand * 0.5f, r.yMin, r.xMax, r.yMax);
    }

    /// <summary>Serit acilirken uzerindeki oyuncu en yakin zemin kenarina itilir (vurusun hasari ayridir).</summary>
    public static Vector2 PushOut(Vector2 p, Rect band, Rect floor, float margin = 0.6f)
    {
        if (!band.Contains(p)) return p;
        var c = new Vector2(Mathf.Clamp(p.x, floor.xMin + margin, floor.xMax - margin), Mathf.Clamp(p.y, floor.yMin + margin, floor.yMax - margin));
        return c;
    }

    /// <summary>Zeminin disi bosluktur: oyuncu (itme, geri tepme, oda zemininin disinda baslama) zeminin disinda kalamaz.</summary>
    public static Vector2 KeepOn(Vector2 p, Rect floor, float margin = 0.4f)
    {
        if (floor.Contains(p)) return p;
        return new Vector2(Mathf.Clamp(p.x, floor.xMin + margin, floor.xMax - margin), Mathf.Clamp(p.y, floor.yMin + margin, floor.yMax - margin));
    }
}

/// <summary>
/// Demon King faz 2 "Saniyede donmus halk" (kullanici onayli 2026-12-05): DK halkina asla vurmaz. Oyuncu donmus birinin
/// arkasindaysa (DK ile oyuncu arasindaki dogru bir heykelin govdesinden geciyorsa) DK oraya vuramaz; her saklanis sayilir. Saf.
/// </summary>
public static class FrozenPeopleRules
{
    public const float BodyRadius = 0.55f;
    /// <summary>Yeni bir saklanis sayilmadan once oyuncunun acikta kalmasi gereken sure (titresim sayilmaz).</summary>
    public const float RehideSeconds = 0.6f;
    public const string LineUntouched = "Onlara dokunmadın.";
    public const string LineShielded = "Onları kalkan yaptın.";

    public static bool Hidden(Vector2 king, Vector2 player, IList<Vector2> people, float radius = BodyRadius)
    {
        if (people == null) return false;
        Vector2 d = player - king;
        float len2 = d.sqrMagnitude;
        if (len2 < 0.0001f) return false;
        foreach (Vector2 p in people)
        {
            float t = Vector2.Dot(p - king, d) / len2;
            if (t <= 0.05f || t >= 0.98f) continue; // heykel arada olmali
            Vector2 closest = king + d * t;
            if ((p - closest).sqrMagnitude <= radius * radius) return true;
        }
        return false;
    }

    /// <summary>Saniye anindaki cumle: hic saklanmadiysa "dokunmadin", saklandiysa "kalkan yaptin".</summary>
    public static string MomentLine(int hides) => hides <= 0 ? LineUntouched : LineShielded;
}

/// <summary>Saklanis sayaci (saf): acikta RehideSeconds kalmadan yeni saklanis sayilmaz.</summary>
public sealed class HideCounter
{
    public int Count { get; private set; }
    public bool Hidden { get; private set; }
    private float exposedSince = float.NegativeInfinity;

    public void Tick(bool hiddenNow, float now)
    {
        if (hiddenNow && !Hidden)
        {
            if (now - exposedSince >= FrozenPeopleRules.RehideSeconds || Count == 0) Count++;
            Hidden = true;
        }
        else if (!hiddenNow && Hidden)
        {
            Hidden = false;
            exposedSince = now;
        }
    }
}
