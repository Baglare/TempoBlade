using System;
using System.Collections.Generic;
using System.Text;

/// <summary>Rune cizgisi: 5x5 kafes noktalari arasinda bir parca (0-4).</summary>
public struct PerkRuneStroke
{
    public int ax, ay, bx, by;
}

/// <summary>
/// Perk kimliginden kararli rune deseni (saf C#). Ayni kimlik her zaman ayni deseni verir; boylece her perk'in kendi isareti olur.
/// FNV-1a ozeti -> xorshift32 -> 5x5 kafeste birbirine bagli 3-5 cizgilik yuruyus (+ form agaclarinda simetri).
/// Insan runeleri yatay aynalanir (duzenli onarim), Iblis runeleri aynalanmaz ama bir ek kirik cizgi alir.
/// </summary>
public static class PerkGlyphSeed
{
    public const int Lattice = 5;

    public static uint Hash(string s)
    {
        uint h = 2166136261u;
        if (s == null) return h;
        for (int i = 0; i < s.Length; i++)
        {
            h ^= s[i];
            h *= 16777619u;
        }
        return h == 0 ? 1u : h;
    }

    private static uint Next(ref uint x)
    {
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        return x;
    }

    /// <summary>Perk'in rune cizgileri (kafes koordinatlari, y yukari).</summary>
    public static List<PerkRuneStroke> Strokes(string perkId)
    {
        PerkDef d = PerkCatalog.Get(perkId);
        bool mirror = d != null && d.tree == SkillTreeIds.Human;
        bool shard = d != null && d.tree == SkillTreeIds.Demon;

        uint rng = Hash(perkId) ^ 0x9E3779B9u;
        for (int i = 0; i < 3; i++) Next(ref rng);

        List<PerkRuneStroke> res = new List<PerkRuneStroke>();
        int count = 3 + (int)(Next(ref rng) % 3u);
        int cx = 1 + (int)(Next(ref rng) % 3u);
        int cy = 1 + (int)(Next(ref rng) % 3u);
        int guard = 0;
        while (res.Count < count && guard++ < 64)
        {
            if (res.Count > 0 && Next(ref rng) % 5u == 0)
            {
                cx = (int)(Next(ref rng) % Lattice);
                cy = (int)(Next(ref rng) % Lattice);
            }
            int dx = (int)(Next(ref rng) % 5u) - 2;
            int dy = (int)(Next(ref rng) % 5u) - 2;
            if (dx == 0 && dy == 0) continue;
            int nx = cx + dx, ny = cy + dy;
            if (nx < 0 || ny < 0 || nx >= Lattice || ny >= Lattice) continue;
            PerkRuneStroke s = new PerkRuneStroke { ax = cx, ay = cy, bx = nx, by = ny };
            if (Contains(res, s)) continue;
            res.Add(s);
            cx = nx; cy = ny;
        }

        if (mirror)
        {
            int n = res.Count;
            for (int i = 0; i < n; i++)
            {
                PerkRuneStroke m = new PerkRuneStroke { ax = Lattice - 1 - res[i].ax, ay = res[i].ay, bx = Lattice - 1 - res[i].bx, by = res[i].by };
                if (!Contains(res, m)) res.Add(m);
            }
        }
        else if (shard)
        {
            // Iblis: kenardan ice kirik bir cizgi (catlak)
            int side = (int)(Next(ref rng) % 4u);
            int t = (int)(Next(ref rng) % Lattice);
            PerkRuneStroke c;
            switch (side)
            {
                case 0: c = new PerkRuneStroke { ax = t, ay = 0, bx = 2, by = 2 }; break;
                case 1: c = new PerkRuneStroke { ax = 4, ay = t, bx = 2, by = 2 }; break;
                case 2: c = new PerkRuneStroke { ax = t, ay = 4, bx = 2, by = 2 }; break;
                default: c = new PerkRuneStroke { ax = 0, ay = t, bx = 2, by = 2 }; break;
            }
            if (!(c.ax == c.bx && c.ay == c.by) && !Contains(res, c)) res.Add(c);
        }
        return res;
    }

    /// <summary>Ustalik muhrunun dis halkasindaki centik sayisi (5-11), kimlikten kararli.</summary>
    public static int Notches(string perkId) { return 5 + (int)(Hash(perkId) % 7u); }

    /// <summary>Desenin metin imzasi (yon bagimsiz, sirali); farklilik denetimi icin.</summary>
    public static string Signature(string perkId)
    {
        List<PerkRuneStroke> s = Strokes(perkId);
        List<string> parts = new List<string>();
        for (int i = 0; i < s.Count; i++)
        {
            int a = s[i].ay * Lattice + s[i].ax, b = s[i].by * Lattice + s[i].bx;
            parts.Add(a < b ? a + "-" + b : b + "-" + a);
        }
        parts.Sort(string.CompareOrdinal);
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < parts.Count; i++) { if (i > 0) sb.Append(','); sb.Append(parts[i]); }
        return sb.ToString();
    }

    private static bool Contains(List<PerkRuneStroke> list, PerkRuneStroke s)
    {
        for (int i = 0; i < list.Count; i++)
        {
            PerkRuneStroke o = list[i];
            if ((o.ax == s.ax && o.ay == s.ay && o.bx == s.bx && o.by == s.by) ||
                (o.ax == s.bx && o.ay == s.by && o.bx == s.ax && o.by == s.ay)) return true;
        }
        return false;
    }
}
