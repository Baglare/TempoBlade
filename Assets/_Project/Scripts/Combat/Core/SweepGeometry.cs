/// <summary>
/// Kilic savurusunun bir karede taradigi dortgen ile bir dogru parcasinin (tuzak bagi) kesisimi (saf C#).
/// Dortgen: onceki karenin bicagi (a0-b0) ve bu karenin bicagi (a1-b1).
/// </summary>
public static class SweepGeometry
{
    public static bool SweptBladeCrossesSegment(float a0x, float a0y, float b0x, float b0y, float a1x, float a1y, float b1x, float b1y,
        float px, float py, float qx, float qy)
    {
        if (Crosses(a0x, a0y, b0x, b0y, px, py, qx, qy) || Crosses(a1x, a1y, b1x, b1y, px, py, qx, qy)
            || Crosses(a0x, a0y, a1x, a1y, px, py, qx, qy) || Crosses(b0x, b0y, b1x, b1y, px, py, qx, qy))
            return true;
        // Parca tamamen dortgenin icinde (kisa bag, genis savurus).
        return InsideQuad(px, py, a0x, a0y, b0x, b0y, b1x, b1y, a1x, a1y);
    }

    public static bool Crosses(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy)
    {
        float d1 = Cross(cx, cy, dx, dy, ax, ay), d2 = Cross(cx, cy, dx, dy, bx, by);
        float d3 = Cross(ax, ay, bx, by, cx, cy), d4 = Cross(ax, ay, bx, by, dx, dy);
        return ((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) && ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f));
    }

    private static float Cross(float ox, float oy, float ex, float ey, float px, float py)
    {
        return (ex - ox) * (py - oy) - (ey - oy) * (px - ox);
    }

    private static bool InsideQuad(float px, float py, float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy)
    {
        float s1 = Cross(ax, ay, bx, by, px, py), s2 = Cross(bx, by, cx, cy, px, py);
        float s3 = Cross(cx, cy, dx, dy, px, py), s4 = Cross(dx, dy, ax, ay, px, py);
        bool neg = s1 < 0f || s2 < 0f || s3 < 0f || s4 < 0f, pos = s1 > 0f || s2 > 0f || s3 > 0f || s4 > 0f;
        return !(neg && pos);
    }
}
