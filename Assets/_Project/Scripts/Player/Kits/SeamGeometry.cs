/// <summary>Saf 2B nokta (UnityEngine yok); konsol testlerinde kullanilabilir.</summary>
public struct Vec2f
{
    public float x;
    public float y;

    public Vec2f(float x, float y)
    {
        this.x = x;
        this.y = y;
    }
}

/// <summary>
/// Dikis (Igne) ve kit alan hesaplari icin saf geometri (UnityEngine yok): parca kesisimi, agirlik merkezi, yonler arasi aci, koni testi.
/// </summary>
public static class SeamGeometry
{
    private const float Eps = 1e-6f;

    private static float Cross(float ax, float ay, float bx, float by) => ax * by - ay * bx;

    private static int Orient(Vec2f a, Vec2f b, Vec2f c)
    {
        float v = Cross(b.x - a.x, b.y - a.y, c.x - a.x, c.y - a.y);
        if (v > Eps) return 1;
        if (v < -Eps) return -1;
        return 0;
    }

    private static bool OnSegment(Vec2f a, Vec2f b, Vec2f p)
    {
        return p.x >= (a.x < b.x ? a.x : b.x) - Eps && p.x <= (a.x > b.x ? a.x : b.x) + Eps
            && p.y >= (a.y < b.y ? a.y : b.y) - Eps && p.y <= (a.y > b.y ? a.y : b.y) + Eps;
    }

    /// <summary>[a,b] ile [c,d] parcalari kesisiyor (uca degme ve ust uste binme dahil) mi.</summary>
    public static bool SegmentsIntersect(Vec2f a, Vec2f b, Vec2f c, Vec2f d)
    {
        int o1 = Orient(a, b, c);
        int o2 = Orient(a, b, d);
        int o3 = Orient(c, d, a);
        int o4 = Orient(c, d, b);

        if (o1 != o2 && o3 != o4) return true;
        if (o1 == 0 && OnSegment(a, b, c)) return true;
        if (o2 == 0 && OnSegment(a, b, d)) return true;
        if (o3 == 0 && OnSegment(c, d, a)) return true;
        if (o4 == 0 && OnSegment(c, d, b)) return true;
        return false;
    }

    /// <summary>Ilk count noktanin agirlik merkezi; count 0 ise (0,0).</summary>
    public static Vec2f Centroid(Vec2f[] points, int count)
    {
        if (points == null || count <= 0) return new Vec2f(0f, 0f);
        if (count > points.Length) count = points.Length;
        float sx = 0f, sy = 0f;
        for (int i = 0; i < count; i++)
        {
            sx += points[i].x;
            sy += points[i].y;
        }
        return new Vec2f(sx / count, sy / count);
    }

    /// <summary>Iki yon vektoru arasindaki aci (derece, 0..180). Sifir vektorde 0.</summary>
    public static float AngleBetweenDeg(Vec2f a, Vec2f b)
    {
        float la = (float)System.Math.Sqrt(a.x * a.x + a.y * a.y);
        float lb = (float)System.Math.Sqrt(b.x * b.x + b.y * b.y);
        if (la < Eps || lb < Eps) return 0f;
        float cos = (a.x * b.x + a.y * b.y) / (la * lb);
        if (cos > 1f) cos = 1f;
        if (cos < -1f) cos = -1f;
        return (float)(System.Math.Acos(cos) * 180.0 / System.Math.PI);
    }

    /// <summary>point, origin'den dir yonune bakan, range yaricapli ve arcDeg derece acili konide mi.</summary>
    public static bool InCone(Vec2f origin, Vec2f dir, Vec2f point, float range, float arcDeg)
    {
        float dx = point.x - origin.x;
        float dy = point.y - origin.y;
        float sq = dx * dx + dy * dy;
        if (sq > range * range) return false;
        if (sq < Eps) return true; // tam uzerinde
        return AngleBetweenDeg(dir, new Vec2f(dx, dy)) <= arcDeg * 0.5f;
    }

    /// <summary>from noktasindan target'a dogru en fazla maxDist ilerlenmis nokta.</summary>
    public static Vec2f MoveToward(Vec2f from, Vec2f target, float maxDist)
    {
        float dx = target.x - from.x;
        float dy = target.y - from.y;
        float len = (float)System.Math.Sqrt(dx * dx + dy * dy);
        if (len <= maxDist || len < Eps) return target;
        float k = maxDist / len;
        return new Vec2f(from.x + dx * k, from.y + dy * k);
    }
}
