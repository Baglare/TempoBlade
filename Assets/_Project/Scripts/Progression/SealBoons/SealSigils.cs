using UnityEngine;

/// <summary>
/// Kapi isaretleri kodla cizilir (yeni varlik yok): Muhurdar'larin sekilleri renkten bagimsiz okunur (kum saati, ors,
/// uc halka, ic ice daire); genel muhur (T0), derinlestirme ve On-Tempo.
/// </summary>
public static class SealSigils
{
    private const int Size = 64;
    private static readonly Sprite[] keepers = new Sprite[4];
    private static Sprite seal, deepen, preTempo;

    public static Sprite Keeper(Sealkeeper k)
    {
        int i = (int)k;
        if (keepers[i] != null) return keepers[i];
        var c = new Canvas64();
        switch (k)
        {
            case Sealkeeper.Saat:
                c.Line(16, 8, 48, 8, 3); c.Line(16, 56, 48, 56, 3);
                c.Line(18, 8, 46, 56, 3); c.Line(46, 8, 18, 56, 3);
                c.Line(38, 20, 30, 32, 2); // catlak
                break;
            case Sealkeeper.Ors:
                c.Fill(10, 36, 54, 46); c.Fill(22, 20, 42, 36); c.Fill(16, 46, 48, 54);
                c.Line(6, 40, 12, 40, 3);
                break;
            case Sealkeeper.Koro:
                c.Ring(32, 32, 8, 2.5f); c.Ring(32, 32, 16, 2.5f); c.Ring(32, 32, 24, 2.5f);
                break;
            case Sealkeeper.Kuyu:
                c.Ring(32, 32, 26, 3); c.Ring(32, 32, 16, 3); c.Disc(32, 32, 6);
                break;
        }
        return keepers[i] = c.ToSprite("Isaret_" + k);
    }

    public static Sprite Seal()
    {
        if (seal != null) return seal;
        var c = new Canvas64();
        c.Ring(32, 32, 24, 4); c.Line(26, 10, 34, 30, 2.5f); c.Line(34, 30, 28, 44, 2.5f); c.Line(28, 44, 36, 56, 2.5f);
        return seal = c.ToSprite("Isaret_Muhur");
    }

    public static Sprite Deepen()
    {
        if (deepen != null) return deepen;
        var c = new Canvas64();
        c.Line(14, 20, 32, 38, 4); c.Line(32, 38, 50, 20, 4); c.Line(14, 34, 32, 52, 4); c.Line(32, 52, 50, 34, 4);
        return deepen = c.ToSprite("Isaret_Derinlestirme");
    }

    public static Sprite PreTempo()
    {
        if (preTempo != null) return preTempo;
        var c = new Canvas64();
        c.Line(12, 14, 30, 32, 4); c.Line(30, 32, 12, 50, 4); c.Line(32, 14, 50, 32, 4); c.Line(50, 32, 32, 50, 4);
        return preTempo = c.ToSprite("Isaret_OnTempo");
    }

    /// <summary>Basit beyaz sekil tuvali (renk SpriteRenderer.color'dan gelir).</summary>
    private sealed class Canvas64
    {
        private readonly float[] a = new float[Size * Size];

        private void Put(int x, int y, float v)
        {
            if (x < 0 || y < 0 || x >= Size || y >= Size) return;
            int i = (Size - 1 - y) * Size + x;
            if (v > a[i]) a[i] = v;
        }

        public void Line(float x0, float y0, float x1, float y1, float w)
        {
            Vector2 A = new Vector2(x0, y0), B = new Vector2(x1, y1);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - A, B - A) / Mathf.Max(0.0001f, (B - A).sqrMagnitude));
                    float d = Vector2.Distance(p, A + (B - A) * t);
                    Put(x, y, Mathf.Clamp01(w * 0.5f + 0.5f - d));
                }
        }

        public void Ring(float cx, float cy, float r, float w)
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float d = Mathf.Abs(Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy)) - r);
                    Put(x, y, Mathf.Clamp01(w * 0.5f + 0.5f - d));
                }
        }

        public void Disc(float cx, float cy, float r)
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    Put(x, y, Mathf.Clamp01(r + 0.5f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy))));
        }

        public void Fill(int x0, int y0, int x1, int y1)
        {
            for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) Put(x, y, 1f);
        }

        public Sprite ToSprite(string name)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[Size * Size];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(1f, 1f, 1f, a[i]);
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
        }
    }
}
