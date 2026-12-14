using System;

// M/K dusman yolu (2026-12-14, M03 / K13): saf yol kurallari (EnemyRouteRules.cs).
public static partial class Program
{
    static void MKDusmanGroups()
    {
        Group("MK-Dusman M03 ilerleme bekcisi: salinim takili sayilir, ilerleme sayilmaz", MKDusmanProgressWatch);
        Group("MK-Dusman K13 dolasma: disbukey engelin yanindan hedefi goren nokta", MKDusmanDetour);
        Group("MK-Dusman K13 cember icinde atis noktasi", MKDusmanCircleSpot);
    }

    private static void MKDusmanProgressWatch()
    {
        var w = new GoalProgressWatch { Window = 1f, MinProgress = 0.3f };
        // Hedefin onunde saga sola salinim: hiz var ama uzaklik ~5 civarinda kalir.
        bool stuck = false; float t = 0f;
        for (int i = 0; i < 90 && !stuck; i++, t += 1f / 60f)
            stuck = w.Tick(10f, 0f, 5f + 0.15f * (float)Math.Sin(i * 0.7f), t);
        Check("salinim 1,5 sn icinde takili", stuck);
        // Duzgun ilerleme: hic takili sayilmaz.
        w.Reset(); stuck = false; t = 0f;
        for (int i = 0; i < 300 && !stuck; i++, t += 1f / 60f)
            stuck = w.Tick(10f, 0f, 10f - i * 0.03f, t);
        Check("ilerleyen takili degil", !stuck);
        // Hedef degisirse pencere yeniden baslar.
        w.Reset();
        w.Tick(10f, 0f, 5f, 0f);
        Check("yeni hedef sifirlar", !w.Tick(-10f, 0f, 5f, 2f) && !w.Tick(-10f, 0f, 5f, 2.5f));
    }

    // Saray avlusu ozeti: (0,-0.57) merkezli ~2,1 x 1,2 engel; dairesel yaklasimla 1,6 yaricap.
    private static bool Blocked(float x, float y, float r) => DetourRules.Dist(x, y, 0f, -0.57f) <= 1.6f + r;

    private static bool SegClear(float ax, float ay, float bx, float by, float r)
    {
        int n = Math.Max(2, (int)(DetourRules.Dist(ax, ay, bx, by) / 0.1f));
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            if (Blocked(ax + (bx - ax) * t, ay + (by - ay) * t, r)) return false;
        }
        return true;
    }

    private static void MKDusmanDetour()
    {
        // Boss dogusu (0.5, 2) -> giris (0, -6.7): dogrudan yol engelde.
        Check("dogrudan yol kapali", !SegClear(0.5f, 2f, 0f, -6.7f, 0.5f));
        bool ok = DetourRules.Choose(0.5f, 2f, 0f, -6.7f, new[] { 2f, 3.5f, 5f }, 16,
            (x, y) => !Blocked(x, y, 1f), (ax, ay, bx, by) => SegClear(ax, ay, bx, by, 0.5f), out float wx, out float wy);
        Check("ara nokta bulundu", ok);
        Check("ara noktaya yol acik", SegClear(0.5f, 2f, wx, wy, 0.5f), wx + "," + wy);
        Check("ara noktadan hedef gorunur", SegClear(wx, wy, 0f, -6.7f, 0.5f), wx + "," + wy);
        // Hicbir yer durulamazsa false.
        Check("aday yoksa false", !DetourRules.Choose(0f, 0f, 5f, 0f, new[] { 2f }, 8, (x, y) => false, (a, b, c, d) => true, out _, out _));
    }

    private static void MKDusmanCircleSpot()
    {
        // Cember merkezi (0.5, 2), tutma yaricapi 3,15; hedef giris (0, -6.7).
        bool ok = CircleSpotRules.Nearest(0.5f, 2f, 3.15f, 0.5f, 2f, false, 24,
            (x, y) => !Blocked(x, y, 0.5f) && SegClear(x, y, 0f, -6.7f, 0.5f), out float sx, out float sy);
        Check("faz 1: hatli nokta var", ok);
        Check("nokta cemberin icinde", DetourRules.Dist(sx, sy, 0.5f, 2f) <= 3.15f + 1e-3f, sx + "," + sy);
        // Faz 2'de cember 1,95: giristeki oyuncuya hat yok (tasarim notu; Sovalye yelpazeyi atlar).
        Check("faz 2: hat yok", !CircleSpotRules.Nearest(0.5f, 2f, 1.95f, 0.5f, 2f, true, 24,
            (x, y) => !Blocked(x, y, 0.5f) && SegClear(x, y, 0f, -6.7f, 0.5f), out _, out _));
        // preferCenter: merkezin kendisi uygunsa merkez.
        CircleSpotRules.Nearest(0f, 0f, 2f, 1.5f, 0f, true, 8, (x, y) => true, out float cx, out float cy);
        Check("merkez tercih", Math.Abs(cx) < 1e-4f && Math.Abs(cy) < 1e-4f);
    }
}
