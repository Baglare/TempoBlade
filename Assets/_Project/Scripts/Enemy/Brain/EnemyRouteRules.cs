using System;

/// <summary>
/// M/K dusman yolu (2026-12-14, M03 / K13): saf yol kurallari. Fizik sorgusu cagirani verir (Func); burada yalniz karar.
///  - GoalProgressWatch: hedefe ilerleme bekcisi. Eski "kare basina 0,02 birimden az kipirdadi" olcusu govde salinirken
///    (engel/yarik kenarinda saga sola) hic tetiklenmiyordu; bekci hareketi degil HEDEFE yaklasmayi olcer.
///  - DetourRules: sabit engel (ornek: Saray avlusunun donmus cesmesi) dusman ile hedef arasina girince halka uzerinde
///    gorunur bir ara nokta secer (yerel yan kaydirma genis disbukey engelin onunde durup kaliyordu).
///  - CircleSpotRules: cember icinde kalmak zorunda olan dusman (Sovalye) icin kosulu saglayan en yakin nokta.
/// </summary>
public sealed class GoalProgressWatch
{
    /// <summary>Bu kadar sn icinde hedefe en az MinProgress yaklasilmazsa takili sayilir.</summary>
    public float Window = 0.8f;
    /// <summary>Gerekli ilerleme (birim).</summary>
    public float MinProgress = 0.3f;
    /// <summary>Hedef bu kadar kayarsa (yeni hedef) bekci sifirlanir.</summary>
    public float GoalTolerance = 0.3f;

    private bool armed;
    private float goalX, goalY, best, since;

    public void Reset() { armed = false; }

    /// <summary>
    /// Her kare (ya da ornek) cagrilir: hedef, hedefe uzaklik ve zaman. Takili ise true doner ve kendini sifirlar
    /// (cagiran yeni hedef secer).
    /// </summary>
    public bool Tick(float gx, float gy, float distance, float now)
    {
        if (!armed || Math.Abs(gx - goalX) > GoalTolerance || Math.Abs(gy - goalY) > GoalTolerance)
        {
            armed = true; goalX = gx; goalY = gy; best = distance; since = now;
            return false;
        }
        if (distance <= best - MinProgress)
        {
            best = distance; since = now;
            return false;
        }
        if (now - since < Window) return false;
        armed = false;
        return true;
    }
}

public static class DetourRules
{
    /// <summary>Ara noktanin hedefe acik gorusu yoksa eklenen ceza (birim): once hedefi goren nokta secilir.</summary>
    public const float BlindPenalty = 6f;

    /// <summary>
    /// (px,py)'den (gx,gy)'ye dogru yol kapaliyken ara nokta: halkalarda (radii) esit aralikli acilardan, durulabilir
    /// (standable) ve oradan yolu acik (clear(px,py,wx,wy)) noktalar arasinda toplam yol (r + hedefe uzaklik) en kisa olan;
    /// hedefi gormeyen noktaya BlindPenalty eklenir. Bulunmazsa false.
    /// </summary>
    public static bool Choose(float px, float py, float gx, float gy, float[] radii, int angles,
        Func<float, float, bool> standable, Func<float, float, float, float, bool> clear, out float wx, out float wy)
    {
        wx = px; wy = py;
        if (radii == null || angles <= 0 || standable == null || clear == null) return false;
        float bestScore = float.MaxValue;
        bool found = false;
        for (int r = 0; r < radii.Length; r++)
        {
            float rad = radii[r];
            if (rad <= 0f) continue;
            for (int k = 0; k < angles; k++)
            {
                double a = k * Math.PI * 2.0 / angles;
                float cx = px + (float)Math.Cos(a) * rad, cy = py + (float)Math.Sin(a) * rad;
                // Ucuz denetim once: yol sorgulari (fizik) yalniz daha iyi olabilecek adayda.
                float score = rad + Dist(cx, cy, gx, gy);
                if (score >= bestScore || !standable(cx, cy) || !clear(px, py, cx, cy)) continue;
                if (!clear(cx, cy, gx, gy)) score += BlindPenalty;
                if (score >= bestScore) continue;
                bestScore = score; wx = cx; wy = cy; found = true;
            }
        }
        return found;
    }

    public static float Dist(float ax, float ay, float bx, float by)
    {
        float dx = bx - ax, dy = by - ay;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }
}

public static class CircleSpotRules
{
    /// <summary>
    /// Merkez (cx,cy), en buyuk yaricap keep olan diskin icinde good(x,y) saglayan nokta: halkalar (keep x 1, 0.75, 0.5,
    /// 0.25 ve merkez) x angles aci. preferCenter: merkeze en yakin; degilse (fx,fy)'ye en yakin. Bulunmazsa false.
    /// </summary>
    public static bool Nearest(float cx, float cy, float keep, float fx, float fy, bool preferCenter, int angles,
        Func<float, float, bool> good, out float x, out float y)
    {
        x = fx; y = fy;
        if (good == null || keep <= 0f || angles <= 0) return false;
        float bestScore = float.MaxValue;
        bool found = false;
        float[] scales = { 1f, 0.75f, 0.5f, 0.25f, 0f };
        for (int s = 0; s < scales.Length; s++)
        {
            float rad = keep * scales[s];
            int n = rad <= 0f ? 1 : angles;
            for (int k = 0; k < n; k++)
            {
                double a = k * Math.PI * 2.0 / angles;
                float px = cx + (float)Math.Cos(a) * rad, py = cy + (float)Math.Sin(a) * rad;
                if (!good(px, py)) continue;
                float score = preferCenter ? rad : DetourRules.Dist(px, py, fx, fy);
                if (score >= bestScore) continue;
                bestScore = score; x = px; y = py; found = true;
            }
        }
        return found;
    }
}

/// <summary>
/// S33: sicrayip ezmenin gercek inis mesafesi. Sicrama engeli asmaz; govdenin o hareket kuraliyla duracagi noktaya kadar
/// kisalir ve uyari (yer isareti + tehdit dairesi) bu noktaya konur: gosterilen alan = gercek inis/darbe alani.
/// openAt(s): yol boyunca s uzakliktaki nokta acik mi. look: hareketin ileri yoklamasi (atilma engelin bu kadar onunde durur).
/// </summary>
public static class LeapReachRules
{
    public static float Reach(float length, float look, float step, Func<float, bool> openAt)
    {
        if (length <= 0f) return 0f;
        if (openAt == null) return length;
        step = Math.Max(0.02f, step);
        look = Math.Max(0f, look);
        for (float s = Math.Max(step, look); ; s += step)
        {
            if (s > length + look) s = length + look;
            if (!openAt(s)) return Math.Max(0f, Math.Min(length, s - look - step));
            if (s >= length + look) return length;
        }
    }
}
