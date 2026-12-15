using System;
using System.Collections.Generic;

/// <summary>
/// Muhurdeki ad plakalarinin yeri (saf C#; birim muhur pikseli, R = SealLayout.ReferenceRadiusPx). Perk kimligine ozel kural yoktur.
/// Olcut yalniz cakisma degil, aidiyettir: plaka kendi dugumune bitisik, baska dugumlere uzak durur; Temel adlari cekirdegin
/// ustune degil disari acilir. Kopmus parcalar kaydigi icin her aday birlikte gorulebilen butun pozlarda (dal secili / kopuk) denenir.
/// Adaylar: dugumun cevresindeki yonler + dort kenar boyunca kaydirilmis bitisik konumlar.
/// </summary>
public static class SealLabelLayout
{
    private const float R = SealLayout.ReferenceRadiusPx;
    /// <summary>Bu bedelin ustu: iki ad biner ya da ad baska dugume daha yakindir.</summary>
    private const float HardCost = 300f;

    public struct Box
    {
        public float x, y, hw, hh;
        public Box(float x, float y, float hw, float hh) { this.x = x; this.y = y; this.hw = hw; this.hh = hh; }
        public float Overlap(Box o)
        {
            float w = Math.Min(x + hw, o.x + o.hw) - Math.Max(x - hw, o.x - o.hw), h = Math.Min(y + hh, o.y + o.hh) - Math.Max(y - hh, o.y - o.hh);
            return w > 0f && h > 0f ? w * h : 0f;
        }
        /// <summary>Noktanin kutuya uzakligi.</summary>
        public float Gap(float px, float py)
        {
            float dx = Math.Max(0f, Math.Abs(px - x) - hw), dy = Math.Max(0f, Math.Abs(py - y) - hh);
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }
    }

    /// <summary>Bir plaka: boyut (girdi) ve dugum merkezine gore konum (cikti).</summary>
    public struct Plate { public float w, h, dx, dy; }

    public static void Solve(IList<SealNodePlacement> nodes, Plate[] plates)
    {
        var order = new List<int>();
        for (int i = 0; i < nodes.Count; i++) order.Add(i);
        order.Sort((a, b) => { int c = Rank(nodes[a].kind).CompareTo(Rank(nodes[b].kind)); return c != 0 ? c : a.CompareTo(b); });
        // Sikisan ad (sert bedel) one alinip bastan denenir: once yerini o secer, komsulari ona gore acilir. En iyi deneme kalir.
        float bestTotal = float.MaxValue;
        Plate[] best = null;
        for (int round = 0; round < 8; round++)
        {
            for (int sweep = 0; sweep < 3; sweep++)
                for (int i = 0; i < order.Count; i++)
                    Choose(nodes, plates, order[i], order, sweep == 0 ? i : order.Count);
            float total = 0f, worst = 0f;
            int stuck = -1;
            for (int i = 0; i < order.Count; i++)
            {
                int n = order[i];
                float c = Cost(nodes, plates, n, plates[n].dx, plates[n].dy, order, order.Count, float.MaxValue);
                total += c;
                if (c >= HardCost && c > worst && i > 0) { worst = c; stuck = i; }
            }
            if (total < bestTotal) { bestTotal = total; best = (Plate[])plates.Clone(); }
            if (stuck < 0) break;
            int moved = order[stuck];
            order.RemoveAt(stuck);
            order.Insert(0, moved);
        }
        Array.Copy(best, plates, plates.Length);
    }

    private static void Choose(IList<SealNodePlacement> nodes, Plate[] plates, int n, List<int> order, int placedCount)
    {
        float best = float.MaxValue, bx = 0f, by = 0f;
        foreach (float[] c in Candidates(nodes[n].size * R * 0.5f, plates[n].w * 0.5f, plates[n].h * 0.5f))
        {
            if (c[2] >= best) continue;
            float cost = c[2] + Cost(nodes, plates, n, c[0], c[1], order, placedCount, best - c[2]);
            if (cost < best) { best = cost; bx = c[0]; by = c[1]; }
        }
        plates[n].dx = bx; plates[n].dy = by;
    }

    /// <summary>{dx, dy, tercih bedeli}: alt ve yan konumlar dogal okunur; capraz, kaydirilmis, uzak ve ust yalniz gerekince.</summary>
    private static IEnumerable<float[]> Candidates(float node, float hw, float hh)
    {
        for (int far = 0; far < 2; far++)
        {
            float pref = far * 60f;
            for (int k = 0; k < 24; k++)
            {
                double a = k * 15.0 * Math.PI / 180.0 - Math.PI * 0.5;
                float ux = (float)Math.Cos(a), uy = (float)Math.Sin(a);
                float half = node + (uy > 0.5f ? 17f : 5f) + far * 12f; // ustte yeni-erisim elmasina pay
                float reach = Math.Min(Math.Abs(ux) > 0.01f ? (half + hw) / Math.Abs(ux) : 1e6f, Math.Abs(uy) > 0.01f ? (half + hh) / Math.Abs(uy) : 1e6f);
                yield return new[] { ux * reach, uy * reach, pref + (uy > 0.5f ? 40f : 0f) + Math.Min(Math.Abs(ux), Math.Abs(uy)) * 24f };
            }
            for (int t = -4; t <= 4; t++)
            {
                if (t == 0) continue;
                float s = t / 4f, slide = pref + Math.Abs(s) * 24f;
                yield return new[] { s * hw, -(node + 5f + far * 12f + hh), slide };
                yield return new[] { s * hw, node + 17f + far * 12f + hh, slide + 40f };
                yield return new[] { node + 5f + far * 12f + hw, s * node, slide };
                yield return new[] { -(node + 5f + far * 12f + hw), s * node, slide };
            }
        }
    }

    private static float Cost(IList<SealNodePlacement> nodes, Plate[] plates, int n, float dx, float dy, List<int> order, int placedCount, float limit)
    {
        SealNodePlacement p = nodes[n];
        float cost = 0f;
        if (p.sector < 0)
        {
            float l = (float)Math.Sqrt((dx * dx + dy * dy) * (p.x * p.x + p.y * p.y));
            cost += (1f - (dx * p.x + dy * p.y) / Math.Max(1e-4f, l)) * 70f; // Temel: disari
        }
        for (int pose = 0; pose < 2; pose++)
        {
            bool broken = pose == 1;
            if (broken && p.sector < 0) continue;
            Box r = PlateBox(p, dx, dy, plates[n], broken);
            float ox, oy;
            At(p, 0f, 0f, broken, out ox, out oy);
            float own = r.Gap(ox, oy) - p.size * R * 0.5f;
            float core = SealLayout.CoreRadius * R + 12f;
            cost += r.Overlap(new Box(0f, 0f, core, core)) * 4f;
            for (int s = 0; s < 3; s++) cost += r.Overlap(SpecBoxes[broken ? s + 3 : s]) * 3f;
            for (int other = 0; other < 2; other++)
            {
                if (cost >= limit) return cost; // eldeki en iyiyi gecemez
                bool otherBroken = other == 1;
                for (int j = 0; j < placedCount; j++)
                {
                    int o = order[j];
                    if (o == n || !Together(p.sector, broken, nodes[o].sector, otherBroken)) continue;
                    Box b = PlateBox(nodes[o], plates[o].dx, plates[o].dy, plates[o], otherBroken);
                    b.hw += 4f; b.hh += 4f;
                    float lap = r.Overlap(b);
                    if (lap > 0f) cost += HardCost + lap * 4f;
                }
                for (int j = 0; j < nodes.Count; j++)
                {
                    if (cost >= limit) return cost;
                    if (!Together(p.sector, broken, nodes[j].sector, otherBroken)) continue;
                    float h = nodes[j].size * R * 0.5f, cx, cy;
                    At(nodes[j], 0f, 0f, otherBroken, out cx, out cy);
                    float far = h * 1.2f + 24f + own; // bundan uzaktaki dugum bedel dogurmaz
                    if (Math.Abs(cx - r.x) > r.hw + far || Math.Abs(cy - r.y) > r.hh + far) continue;
                    float badge = Math.Max(9f, h * 0.36f); // durum rozeti dugumun sag altina tasar
                    cost += r.Overlap(new Box(cx + h * 0.8f, cy - h * 0.8f, badge, badge)) * 4f;
                    if (j == n) continue;
                    cost += r.Overlap(new Box(cx, cy + 5f, h + 3f, h + 9f)) * 5f;
                    float near = r.Gap(cx, cy) - h; // baska dugume yapisan ad onun sanilir
                    if (near < 16f) cost += (16f - near) * 5f;
                    if (near < own + 4f) cost += 900f + (own + 4f - near) * 20f; // kendi dugumu her zaman en yakini olmali
                }
            }
        }
        return cost;
    }

    /// <summary>Iki parcanin pozu ayni anda gorulebilir mi: en fazla bir dal secilidir (yerinde); cekirdek hic kopmaz.</summary>
    private static bool Together(int a, bool aBroken, int b, bool bBroken)
    {
        if (a < 0 && aBroken || b < 0 && bBroken) return false;
        if (a < 0 || b < 0) return true;
        return a == b ? aBroken == bBroken : aBroken || bBroken;
    }

    /// <summary>
    /// Verilen pozda birbirine binen adlar, baska dugumun ustune binen adlar ve kendi dugumunden cok baska dugume yakin
    /// duran adlar (bos = temiz).
    /// </summary>
    public static string Conflicts(IList<SealNodePlacement> nodes, Plate[] plates, Func<int, bool> broken, Func<string, string> name)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < nodes.Count; i++)
        {
            SealNodePlacement p = nodes[i];
            Box r = PlateBox(p, plates[i].dx, plates[i].dy, plates[i], broken(p.sector));
            float ox, oy;
            At(p, 0f, 0f, broken(p.sector), out ox, out oy);
            float own = r.Gap(ox, oy) - p.size * R * 0.5f;
            for (int j = 0; j < nodes.Count; j++)
            {
                if (j == i) continue;
                SealNodePlacement q = nodes[j];
                if (j > i && r.Overlap(PlateBox(q, plates[j].dx, plates[j].dy, plates[j], broken(q.sector))) > 6f)
                    sb.Append(name(p.perkId)).Append(" × ").Append(name(q.perkId)).Append("; ");
                float cx, cy;
                At(q, 0f, 0f, broken(q.sector), out cx, out cy);
                float gap = r.Gap(cx, cy) - q.size * R * 0.5f;
                if (gap < -2f) sb.Append(name(p.perkId)).Append(" > ").Append(q.perkId).Append(" dugumu; ");
                else if (gap < own - 1f) sb.Append(name(p.perkId)).Append(" ~ ").Append(q.perkId).Append(" daha yakin; ");
            }
        }
        return sb.ToString();
    }

    /// <summary>Plakanin, verilen sektorun tas parcasi (kalinligi dahil) uzerine dusen orani, 0..1.</summary>
    public static float StoneCover(SealNodePlacement node, Plate plate, bool nodeBroken, int stone, bool stoneBroken)
    {
        Box r = PlateBox(node, plate.dx, plate.dy, plate, nodeBroken);
        SealFragmentPose pose = SealLayout.FragmentPose(stone, stoneBroken);
        double a = -pose.rotationDeg * Math.PI / 180.0, c = Math.Cos(a), s = Math.Sin(a);
        int hit = 0, all = 0;
        for (int iy = 0; iy < 5; iy++)
            for (int ix = 0; ix < 17; ix++)
            {
                all++;
                for (int d = 0; d < 2; d++) // ust yuz ve asagi inen yan yuz
                {
                    double x = (r.x + r.hw * (ix / 8.0 - 1.0)) / R - pose.dx, y = (r.y + r.hh * (iy / 2.0 - 1.0) + d * 15.0) / R - pose.dy;
                    double lx = x * c - y * s, ly = x * s + y * c, rad = Math.Sqrt(lx * lx + ly * ly);
                    double ang = Math.Abs(Math.IEEERemainder(Math.Atan2(ly, lx) * 180.0 / Math.PI - SealLayout.SectorCenterDeg(stone), 360.0));
                    if (rad > SealLayout.SectorInner && rad < SealLayout.SectorOuter && ang < SealLayout.SectorHalfSpan) { hit++; break; }
                }
            }
        return hit / (float)all;
    }

    private static Box PlateBox(SealNodePlacement p, float dx, float dy, Plate plate, bool broken)
    {
        float x, y;
        At(p, dx, dy, broken, out x, out y);
        return new Box(x, y, plate.w * 0.5f, plate.h * 0.5f);
    }

    /// <summary>Dal basligi ve amblemi.</summary>
    private static readonly Box[] SpecBoxes = { SpecBox(0, false), SpecBox(1, false), SpecBox(2, false), SpecBox(0, true), SpecBox(1, true), SpecBox(2, true) };

    private static Box SpecBox(int s, bool broken)
    {
        float lx, ly, x, y;
        SealLayout.Polar(1.17f, SealLayout.SectorCenterDeg(s) + 33f, out lx, out ly);
        SealLayout.ApplyPose(SealLayout.FragmentPose(s, broken), lx, ly + 36f / R, out x, out y);
        return new Box(x * R, y * R, 104f, 72f);
    }

    /// <summary>Kopuk pozun {cos, sin, itilme x, itilme y} tablosu: arama ayni donusu on binlerce kez kullanir.</summary>
    private static readonly float[][] BrokenPose = { PoseOf(0), PoseOf(1), PoseOf(2) };

    private static float[] PoseOf(int sector)
    {
        SealFragmentPose f = SealLayout.FragmentPose(sector, true);
        double a = f.rotationDeg * Math.PI / 180.0;
        return new[] { (float)Math.Cos(a), (float)Math.Sin(a), f.dx * R, f.dy * R };
    }

    private static void At(SealNodePlacement p, float dx, float dy, bool broken, out float x, out float y)
    {
        float lx = p.x * R + dx, ly = p.y * R + dy;
        if (!broken || p.sector < 0) { x = lx; y = ly; return; }
        float[] m = BrokenPose[p.sector];
        x = lx * m[0] - ly * m[1] + m[2];
        y = lx * m[1] + ly * m[0] + m[3];
    }

    private static int Rank(PerkKind k) { return k == PerkKind.Ustalik ? 0 : k == PerkKind.Buyuk ? 1 : k == PerkKind.Temel ? 2 : 3; }
}
