using System;
using System.Collections.Generic;

/// <summary>Bir perk dugumunun muhur uzerindeki yeri. Birimler muhur yaricapi (R = 1) cinsindendir; merkez (0,0), y yukari.</summary>
public struct SealNodePlacement
{
    public string perkId;
    public PerkKind kind;
    /// <summary>Uzmanlasma sektoru 0-2; Temel perk'te -1 (cekirdek halkasi).</summary>
    public int sector;
    public float x, y;
    /// <summary>Dugumun capi (R biriminde).</summary>
    public float size;
    /// <summary>Damarin geldigi dugum; null ise damar (rootX, rootY) noktasindan baslar.</summary>
    public string parentId;
    public float rootX, rootY;
    /// <summary>Damarin cekirdekten bu dugume kadar toplam uzunlugu (nabiz dalgasinin fazi icin).</summary>
    public float veinDistance;
}

/// <summary>Kopmus parcanin (secilmemis sektorun) konumu: disa itilme ve kucuk donme.</summary>
public struct SealFragmentPose
{
    public float dx, dy, rotationDeg;
}

/// <summary>
/// "Kirik Muhur" yerlesimi (saf C#, Unity bagimsiz; harness'te denetlenir). Her agac 29 dugum:
///  - cekirdek (R 0.17): amblem, seviye, XP halkasi,
///  - ic halka (R 0.27): 5 Temel, ust noktadan baslayarak 72 derece arayla,
///  - dis muhur uc sektore bolunur (merkez acilari 90, -30, 210; her biri 115 derece, aralarda 5 derecelik catlak):
///    4 Buyuk tek damar boyunca disa tirmanir (R 0.50 / 0.61 / 0.72 / 0.83, +9/-9 derece zikzak),
///    Ustalik kenarda (R 1.0, sektor ortasi), 3 Yan elmasi catlak kenarlarina yakin (+38, -44, +48 derece).
/// Secilmemis sektor kopmus parca olarak disa (0.06 R) itilir ve birkac derece doner.
/// </summary>
public static class SealLayout
{
    /// <summary>1920x1080 referansinda muhur yaricapi (px).</summary>
    public const float ReferenceRadiusPx = 400f;

    public const float CoreRadius = 0.17f;
    public const float TemelRadius = 0.27f;
    public const float InnerBandInner = 0.345f;
    public const float InnerBandOuter = 0.375f;
    public const float SectorInner = 0.40f;
    public const float SectorOuter = 0.93f;
    public const float SectorHalfSpan = 57.5f;
    public const float FragmentPush = 0.06f;

    // Dugum caplari (px / ReferenceRadiusPx)
    public const float SizeTemel = 52f / ReferenceRadiusPx;
    public const float SizeYan = 46f / ReferenceRadiusPx;
    public const float SizeBuyuk = 70f / ReferenceRadiusPx;
    public const float SizeUstalik = 92f / ReferenceRadiusPx;

    private static readonly float[] BuyukRadius = { 0.50f, 0.61f, 0.72f, 0.83f };
    private static readonly float[] BuyukOffset = { 9f, -9f, 9f, -9f };
    private const float UstalikRadius = 1.0f;
    private static readonly float[] YanRadius = { 0.56f, 0.70f, 0.84f };
    private static readonly float[] YanOffset = { 38f, -44f, 48f };
    private static readonly float[] FragmentRotation = { 4f, -3.5f, 5f };

    /// <summary>Sektorun merkez acisi (derece, +x'ten saat yonunun tersine).</summary>
    public static float SectorCenterDeg(int sector) { return 90f - 120f * sector; }

    public static float TemelAngleDeg(int order) { return 90f + 72f * order; }

    public static float SizeOf(PerkKind kind)
    {
        switch (kind)
        {
            case PerkKind.Temel: return SizeTemel;
            case PerkKind.Yan: return SizeYan;
            case PerkKind.Buyuk: return SizeBuyuk;
            default: return SizeUstalik;
        }
    }

    /// <summary>Muhrun en dis siniri (kopmus parca ve Ustalik dahil), sigdirma icin.</summary>
    public static float Extent { get { return UstalikRadius + SizeUstalik * 0.5f + FragmentPush + 0.02f; } }

    public static void Polar(float r, float deg, out float x, out float y)
    {
        double a = deg * Math.PI / 180.0;
        x = (float)(r * Math.Cos(a));
        y = (float)(r * Math.Sin(a));
    }

    /// <summary>Kopmus parcanin pozu; aktif sektorde sifir poz.</summary>
    public static SealFragmentPose FragmentPose(int sector, bool broken)
    {
        SealFragmentPose p = new SealFragmentPose();
        if (!broken || sector < 0 || sector > 2) return p;
        Polar(FragmentPush, SectorCenterDeg(sector), out p.dx, out p.dy);
        p.rotationDeg = FragmentRotation[sector];
        return p;
    }

    /// <summary>Sektor-yerel noktaya parca pozunu uygular (merkez etrafinda donme + itilme).</summary>
    public static void ApplyPose(SealFragmentPose pose, float x, float y, out float ox, out float oy)
    {
        double a = pose.rotationDeg * Math.PI / 180.0;
        double c = Math.Cos(a), s = Math.Sin(a);
        ox = (float)(x * c - y * s) + pose.dx;
        oy = (float)(x * s + y * c) + pose.dy;
    }

    /// <summary>Agacin 29 dugumunun yerlesimi (katalog sirasi). Gecersiz agacta bos liste.</summary>
    public static List<SealNodePlacement> Build(string treeId)
    {
        List<SealNodePlacement> res = new List<SealNodePlacement>();
        IList<PerkDef> perks = PerkCatalog.ForTree(treeId);
        string[] chain = new string[4];
        for (int i = 0; i < perks.Count; i++)
        {
            PerkDef p = perks[i];
            SealNodePlacement n = new SealNodePlacement();
            n.perkId = p.id;
            n.kind = p.kind;
            n.size = SizeOf(p.kind);
            n.sector = p.spec == null ? -1 : SkillTreeIds.SpecIndex(p.spec);
            float center = n.sector >= 0 ? SectorCenterDeg(n.sector) : 0f;
            switch (p.kind)
            {
                case PerkKind.Temel:
                {
                    float a = TemelAngleDeg(p.order);
                    Polar(TemelRadius, a, out n.x, out n.y);
                    Polar(CoreRadius, a, out n.rootX, out n.rootY);
                    n.veinDistance = TemelRadius;
                    break;
                }
                case PerkKind.Buyuk:
                {
                    int k = Clamp(p.order, 0, 3);
                    Polar(BuyukRadius[k], center + BuyukOffset[k], out n.x, out n.y);
                    if (k == 0)
                    {
                        Polar(SectorInner, center, out n.rootX, out n.rootY);
                        n.veinDistance = SectorInner + Dist(n.x, n.y, n.rootX, n.rootY);
                    }
                    break;
                }
                case PerkKind.Ustalik:
                    Polar(UstalikRadius, center, out n.x, out n.y);
                    break;
                default:
                {
                    int k = Clamp(p.order, 0, 2);
                    float a = center + YanOffset[k];
                    Polar(YanRadius[k], a, out n.x, out n.y);
                    Polar(SectorInner, a, out n.rootX, out n.rootY);
                    n.veinDistance = YanRadius[k];
                    break;
                }
            }
            res.Add(n);
        }

        // Buyuk zinciri ve Ustalik: damar bir onceki halkadan gelir (katalog sirasina gore).
        for (int s = 0; s < 3; s++)
        {
            int prev = -1;
            for (int k = 0; k < 4; k++)
            {
                int idx = FindIndex(res, perks, PerkKind.Buyuk, s, k);
                if (idx < 0) continue;
                SealNodePlacement n = res[idx];
                if (prev >= 0)
                {
                    n.parentId = res[prev].perkId;
                    n.veinDistance = res[prev].veinDistance + Dist(n.x, n.y, res[prev].x, res[prev].y);
                }
                res[idx] = n;
                prev = idx;
            }
            int u = FindIndex(res, perks, PerkKind.Ustalik, s, 0);
            if (u >= 0 && prev >= 0)
            {
                SealNodePlacement n = res[u];
                n.parentId = res[prev].perkId;
                n.veinDistance = res[prev].veinDistance + Dist(n.x, n.y, res[prev].x, res[prev].y);
                res[u] = n;
            }
        }
        return res;
    }

    /// <summary>
    /// On kosul yolu (aydinlatma icin): Buyuk k -> tum Temel + ayni zincirde onceki Buyuk'ler; Ustalik -> zincirin 4 Buyuk'u (+ Temel).
    /// Temel ve Yan perk'lerin on kosulu yoktur.
    /// </summary>
    public static List<string> PrerequisitePath(string perkId)
    {
        List<string> res = new List<string>();
        PerkDef d = PerkCatalog.Get(perkId);
        if (d == null || d.kind == PerkKind.Temel || d.kind == PerkKind.Yan) return res;
        List<PerkDef> temel = PerkCatalog.Select(d.tree, PerkKind.Temel);
        for (int i = 0; i < temel.Count; i++) res.Add(temel[i].id);
        List<PerkDef> chain = PerkCatalog.Select(d.tree, PerkKind.Buyuk, d.spec);
        int upto = d.kind == PerkKind.Ustalik ? chain.Count : d.order;
        for (int i = 0; i < upto && i < chain.Count; i++) res.Add(chain[i].id);
        return res;
    }

    /// <summary>Seviye asamasi (belge 6): 0 = 0-5 karanlik, 1 = 6-12 damarlar canlanir, 2 = 13-19 enerji belirgin, 3 = 20-24 ustaliga yaklasma, 4 = 25 tamamlanmis.</summary>
    public static int Stage(int level)
    {
        if (level >= 25) return 4;
        if (level >= 20) return 3;
        if (level >= 13) return 2;
        if (level >= 6) return 1;
        return 0;
    }

    private static int FindIndex(List<SealNodePlacement> res, IList<PerkDef> perks, PerkKind kind, int sector, int order)
    {
        for (int i = 0; i < res.Count; i++)
            if (perks[i].kind == kind && res[i].sector == sector && perks[i].order == order) return i;
        return -1;
    }

    private static float Dist(float ax, float ay, float bx, float by)
    {
        float dx = ax - bx, dy = ay - by;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }

    private static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
}
