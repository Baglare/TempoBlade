using System;
using System.Collections.Generic;

// UI-04 ekranlarinin saf kurallari (UnityEngine yok; Tools/UIHarness ile denenir). Yeni oyun kurali getirmez: yalniz
// var olan verinin nasil gosterilecegini ve sucsuz tiklamanin kalici kaynak harcamamasini belirler.

/// <summary>TempoPedia arama ve "Okunmamis" suzgeci. Yasanmamis sayfa aramayla ele gecmez (spoiler korumasi).</summary>
public static class PediaListRules
{
    public static string Fold(string s) => TurkishCase.Lower(s ?? string.Empty).Trim();

    /// <summary>
    /// Sayfa listede gorunur mu. Sorgu ve suzgec yokken herkes (yasanmamis sayfa yalniz iz olarak). Sorgu ya da suzgec
    /// varken yalniz acik sayfalar; metin aramasi da yalniz YAZILMIS satirlara bakar.
    /// </summary>
    public static bool Listed(PediaPage page, string query, bool onlyUnread, TempoPediaSaveState s, PediaTuning t)
    {
        if (page == null) return false;
        string q = Fold(query);
        if (q.Length == 0 && !onlyUnread) return true;
        if (!PediaRules.PageOpen(page, s)) return false;
        if (onlyUnread && PediaRules.Unread(page, s, t) <= 0) return false;
        if (q.Length == 0) return true;
        if (Fold(page.title).Contains(q) || Fold(page.subtitle).Contains(q)) return true;
        foreach (PediaLine l in page.lines)
            if (PediaRules.LineOpen(page, l, s, t) && Fold(l.text).Contains(q)) return true;
        return false;
    }

    /// <summary>Sayfanin murekkep gorselleri (sozlesme bindings.PediaPage). Silahta bos: Silah Kimligi cizelgesi kullanilir.</summary>
    public static string[] Art(PediaPage page)
    {
        if (page == null) return Array.Empty<string>();
        if (page.id.StartsWith("dusman.Enemy_", StringComparison.Ordinal))
            return new[] { "p35_enemy_" + page.id.Substring("dusman.Enemy_".Length).ToLowerInvariant() };
        switch (page.id)
        {
            case "dusman.muhurlu": return new[] { "p35_muhurlu" };
            case "dunya.ebe": return new[] { "p35_ebe" };
            case "dunya.saniye": return new[] { "p35_saniye" };
            case "dunya.yildiz": return new[] { "p35_yildiz" };
            case "dunya.dogus": return new[] { "p35_yildiz", "ui_p3_heart_karma_large" };
            case "muhur.0": return new[] { "p33_saat" };
            case "muhur.1": return new[] { "p33_ors" };
            case "muhur.2": return new[] { "p33_koro" };
            case "muhur.3": return new[] { "p33_kuyu" };
            case "muhur.genel": return new[] { "p33_saat", "p33_ors", "p33_koro", "p33_kuyu" };
            case "mekanik.tempo": return new[] { "tempo_a_frame" };
            case "mekanik.onsezi": return new[] { "p36_lens" };
            case "mekanik.parry": return new[] { "p7_action_savusturma" };
            case "mekanik.kusursuz": return new[] { "p7_action_savusturma", "ui_p1_star_gold" };
            case "mekanik.saptirma": return new[] { "p7_action_savusturma", "p7_action_vurus" };
            case "mekanik.dash": return new[] { "p7_action_atilma" };
            case "mekanik.carpisma": return new[] { "p7_action_carpisma" };
            case "mekanik.gard": return new[] { "p12_seal_parry" };
            case "mekanik.kizil": return new[] { "ui_p1_diamond_crimson" };
            case "mekanik.formlar": return new[] { "ui_p3_heart_human_large", "ui_p3_heart_demon_large" };
            default: return Array.Empty<string>();
        }
    }
}

/// <summary>Nabiz Odasi: taslak ile kayitli halka ayri; plak harcamasi iki asamali; yuva yerleri.</summary>
public static class NabizDraftRules
{
    public static bool Same(IReadOnlyList<PulseTokenId> a, IReadOnlyList<PulseTokenId> b)
    {
        if (a == null || b == null) return a == b;
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
        return true;
    }

    /// <summary>Plak: ilk istek yalniz onay sorar, ayni jetona ikinci (onay) istegi harcar. Baska jeton onayi devralmaz.</summary>
    public static bool PlakConfirmed(PulseTokenId? asked, PulseTokenId confirm) => asked.HasValue && asked.Value == confirm;

    /// <summary>Yuvanin halka merkezine gore yeri (y yukari); ilk yuva tepede, saat yonunde.</summary>
    public static void SlotAt(int index, int count, float radius, out float x, out float y)
    {
        double a = Math.PI * 2.0 * index / Math.Max(1, count);
        x = (float)(Math.Sin(a) * radius);
        y = (float)(Math.Cos(a) * radius);
    }

    /// <summary>Sozlesme: yuva yaricapi halka genisliginin Insan'da %36'si, Iblis'te %38'i.</summary>
    public static float SlotRadius(PulseHeart heart, float ringWidth) => ringWidth * (heart == PulseHeart.Human ? 0.36f : 0.38f);
}

/// <summary>Kapi kemerinin akisi: dort Muhurdar dort ayri desenle okunur, renk tek basina anlam tasimaz.</summary>
public static class SealFlowRules
{
    /// <param name="keeper">0 Saat, 1 Ors, 2 Koro, 3 Kuyu; -1 notr (T0 ve muhur olmayan kapi: kimlik sizdirmaz).</param>
    /// <param name="u">-1..1 yatay</param><param name="v">0..1 alttan uste</param>
    public static float Sample(int keeper, float u, float v, float t)
    {
        float y = (v - 0.45f) * 1.7f, r = (float)Math.Sqrt(u * u + y * y), a = (float)Math.Atan2(y, u);
        float k;
        switch (keeper)
        {
            case 0: // kesik saat donusu: saniye saniye atlar
                float turn = (float)(Math.Floor(t * 2f) / 2f) * 0.5236f;
                k = Pulse((float)Math.Cos((a + turn) * 12f), 0.55f) * Band(r, 0.66f, 0.2f) + 0.5f * Pulse((float)Math.Cos((a + turn * 0.5f) * 2f), 0.96f) * (r < 0.62f ? 1f : 0f);
                break;
            case 1: // yukari kor
                float col = Hash((int)Math.Floor((u + 1f) * 9f));
                float climb = v * (3f + col * 2f) - t * (0.8f + col * 0.9f) + col * 7f;
                k = Pulse((float)Math.Cos(climb * 6.2832f), 0.35f) * (1f - v) + 0.5f * Math.Max(0f, 0.45f - v);
                break;
            case 2: // araliklı halka dalgasi
                float wave = r * 3.2f - t * 0.9f;
                k = Pulse((float)Math.Cos(wave * 6.2832f), 0.45f) * (0.45f + 0.55f * (float)Math.Max(0.0, Math.Sin(t * 1.7f - r * 2f)));
                break;
            case 3: // ice cekilen sarmal
                k = Pulse((float)Math.Cos(a * 3f + (float)Math.Log(r + 0.08f) * 5f + t * 1.8f), 0.15f) * Math.Min(1f, r * 2.2f);
                break;
            default: // notr: yavas, desensiz nefes
                k = 0.35f + 0.1f * (float)Math.Sin(t * 1.1f + v * 2f);
                break;
        }
        float edge = Math.Min(1f, Math.Max(0f, (1.12f - r) * 2.4f));
        return Math.Max(0f, Math.Min(1f, k * edge));
    }

    private static float Pulse(float c, float from) => Math.Max(0f, Math.Min(1f, (c - from) / (1f - from)));
    private static float Band(float r, float mid, float half) => Math.Max(0f, 1f - Math.Abs(r - mid) / half);
    private static float Hash(int n) { double x = Math.Sin(n * 12.9898) * 43758.5453; return (float)(x - Math.Floor(x)); }
}

/// <summary>Savasin Yankilari: rapor verisinin gorseli (sozlesme bindings.RunOutcome, ArchetypeName ve CombatFactKind).</summary>
public static class YankiArtRules
{
    public static string Hero(bool victory, string formTreeId)
    {
        return "p38_" + (victory ? "victory_" : "death_") + (formTreeId == "human" || formTreeId == "demon" ? formTreeId : "karma");
    }

    public static string Style(string key) { return string.IsNullOrEmpty(key) ? null : "p37_" + key; }

    public static string Mistake(CombatFactKind k)
    {
        switch (k)
        {
            case CombatFactKind.ParryFailed:
            case CombatFactKind.ParryWhiffed:
            case CombatFactKind.ParryWrongDirection:
            case CombatFactKind.AttackParriedByEnemy:
            case CombatFactKind.AttackPerfectParriedByEnemy:
            case CombatFactKind.PlayerGuardBroken: return "p7_action_savusturma";
            case CombatFactKind.DodgeFailed:
            case CombatFactKind.TrapCaught: return "p7_action_atilma";
            case CombatFactKind.ClashLost:
            case CombatFactKind.ClashCrushed: return "p7_action_carpisma";
            case CombatFactKind.ChainLost: return "p7_action_vurus";
            case CombatFactKind.PatternBroken:
            case CombatFactKind.RhythmMissed: return "p7_action_vurgu";
            case CombatFactKind.BloodAcceptFailed: return "p12_seal_demon";
            case CombatFactKind.TierDown:
            case CombatFactKind.TierCrash: return "p12_seal_overdrive";
            default: return "ui_p1_diamond_crimson";
        }
    }

    /// <summary>Hata cubugu en sik hataya gore uzar; basarisizlik yuzdesi degildir.</summary>
    public static float MistakeBar(int count, int most)
    {
        return most <= 0 ? 0f : System.Math.Max(0f, System.Math.Min(1f, count / (float)most));
    }
}

/// <summary>
/// Kapi kemerinin GORSEL yonu (sahne duzlemi; kamera +z'ye bakar). Kapinin kendisi, tetigi ve giris noktasi degismez.
/// Kameradan 45 dereceden fazla sapan (yan duvar) kemer 45 dereceye doner: capraz duvardakilerle ayni okunur. Arka ve capraz
/// duvarlara dokunmaz. Donen kemerin yakin kenari duvara gomulmesin diye gorsel biraz iceri alinir.
/// </summary>
public static class SealFacingRules
{
    public const float MaxAngle = 45f;
    private const float HalfWidth = 2.07f;   // P33 kemerinin gorunen yari genisligi (metre)
    private const float WallClearance = 0.8f; // kemer ile duvar arasindaki mevcut bosluk

    public static bool Turn(float inX, float inZ, out float outX, out float outZ, out float shift)
    {
        outX = inX; outZ = inZ; shift = 0f;
        double angle = Math.Atan2(inX, -inZ) * 180.0 / Math.PI; // 0: kameraya doner (arka duvar), +-90: yan duvar
        double over = Math.Abs(angle) - MaxAngle;
        if (over <= 0.5) return false;
        double to = Math.Sign(angle) * MaxAngle * Math.PI / 180.0;
        outX = (float)Math.Sin(to);
        outZ = (float)-Math.Cos(to);
        shift = (float)Math.Max(0.0, HalfWidth * Math.Sin(Math.Min(90.0, over) * Math.PI / 180.0) - WallClearance);
        return true;
    }
}

/// <summary>Ekran dikdortgeni (tuval birimi, sol alt koken).</summary>
public struct UiBox
{
    public float x, y, w, h;
    public UiBox(float x, float y, float w, float h) { this.x = x; this.y = y; this.w = w; this.h = h; }
    public float Right => x + w;
    public float Top => y + h;
    public bool Empty => w <= 0f || h <= 0f;

    public float Overlap(UiBox o)
    {
        if (Empty || o.Empty) return 0f;
        float a = Math.Min(Right, o.Right) - Math.Max(x, o.x), b = Math.Min(Top, o.Top) - Math.Max(y, o.y);
        return a > 0f && b > 0f ? a * b : 0f;
    }

    public static UiBox Union(UiBox a, UiBox b)
    {
        if (a.Empty) return b;
        if (b.Empty) return a;
        float x = Math.Min(a.x, b.x), y = Math.Min(a.y, b.y);
        return new UiBox(x, y, Math.Max(a.Right, b.Right) - x, Math.Max(a.Top, b.Top) - y);
    }
}

/// <summary>
/// Yakin kapi kartinin yeri: kemerin ya da oyuncunun yaninda on alti aday; kemeri, oyuncuyu, HUD'u ve diger kartlari en az
/// orten kazanir. Su anki aday yalniz belirgin bicimde daha iyisi varsa birakilir (kart iki yan arasinda titremez).
/// </summary>
public static class DoorCardRules
{
    private const float Gap = 22f, Margin = 24f, Keep = 0.12f;

    public static int Place(float w, float h, float fullW, float fullH, UiBox arch, UiBox player, IReadOnlyList<UiBox> avoid,
        IReadOnlyList<float> weight, int current, out float x, out float y)
    {
        UiBox both = UiBox.Union(arch, player);
        int best = -1;
        float bestCost = float.MaxValue, bx = Margin, by = Margin;
        for (int i = 0; i < 16; i++)
        {
            float cx, cy;
            switch (i / 4)
            {
                case 0: cx = both.Right + Gap; break;
                case 1: cx = both.x - Gap - w; break;
                case 2: cx = arch.Right + Gap; break;
                default: cx = arch.x - Gap - w; break;
            }
            switch (i % 4)
            {
                case 0: cy = arch.y + arch.h * 0.5f - h * 0.5f; break;
                case 1: cy = arch.Top - h; break;
                case 2: cy = arch.y; break;
                default: cy = arch.y - Gap - h; break;
            }
            cx = Clamp(cx, Margin, fullW - Margin - w);
            cy = Clamp(cy, Margin, fullH - Margin - h);
            var at = new UiBox(cx, cy, w, h);
            float area = Math.Max(1f, w * h);
            float cost = 8f * at.Overlap(player) / Math.Max(1f, Math.Min(area, player.w * player.h))
                         + 5f * at.Overlap(arch) / Math.Max(1f, Math.Min(area, arch.w * arch.h));
            for (int k = 0; k < avoid.Count; k++) cost += weight[k] * at.Overlap(avoid[k]) / area;
            float dx = cx + w * 0.5f - (arch.x + arch.w * 0.5f), dy = cy + h * 0.5f - (arch.y + arch.h * 0.5f);
            cost += 0.6f * (float)Math.Sqrt(dx * dx + dy * dy) / Math.Max(1f, fullW);
            if (i == current) cost -= Keep;
            if (cost >= bestCost) continue;
            bestCost = cost;
            best = i;
            bx = cx;
            by = cy;
        }
        x = bx;
        y = by;
        return best;
    }

    private static float Clamp(float v, float min, float max) => v < min || max < min ? min : v > max ? max : v;
}

/// <summary>
/// Uzak kapi yazisinin yeri (UI-07): kapinin ustundeki istenen yerden, HUD'a ve onceki yazilara degmeyen en yakin yere kayar.
/// Adaylar engellerin kenarlaridir. Onceki kayma hafifce kayirilir ki yazi kucuk kamera hareketinde yer degistirmesin.
/// Bos yer yoksa false doner: yazi cizilmez (kapiya yaklasinca tam kart yine gelir).
/// </summary>
public static class DoorLabelRules
{
    private const float Gap = 8f, Margin = 24f;

    public static bool Place(UiBox want, float fullW, float fullH, IReadOnlyList<UiBox> block, float lastDx, float lastDy, out float dx, out float dy)
    {
        dx = dy = 0f;
        float best = float.MaxValue;
        for (int i = -1; i < block.Count * 2; i++)
        {
            float x = want.x;
            if (i >= 0) { UiBox b = block[i / 2]; if (b.Empty) continue; x = i % 2 == 0 ? b.Right + Gap : b.x - Gap - want.w; }
            for (int j = -1; j < block.Count * 2; j++)
            {
                float y = want.y;
                if (j >= 0) { UiBox b = block[j / 2]; if (b.Empty) continue; y = j % 2 == 0 ? b.Top + Gap : b.y - Gap - want.h; }
                var at = new UiBox(x, y, want.w, want.h);
                bool moved = i >= 0 || j >= 0;
                if (moved && (x < Margin || y < Margin || at.Right > fullW - Margin || at.Top > fullH - Margin)) continue;
                bool free = true;
                for (int k = 0; free && k < block.Count; k++) free = at.Overlap(block[k]) <= 0f;
                if (!free) continue;
                float mx = x - want.x, my = y - want.y, lx = mx - lastDx, ly = my - lastDy;
                float cost = (float)(Math.Sqrt(mx * mx + my * my) + 0.35 * Math.Sqrt(lx * lx + ly * ly));
                if (cost >= best) continue;
                best = cost;
                dx = mx;
                dy = my;
            }
        }
        return best < float.MaxValue;
    }
}
