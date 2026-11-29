using System;
using System.Collections.Generic;

/// <summary>Tek bir perk'in sabit tanimi (belge 3 + 11).</summary>
public sealed class PerkDef
{
    public string id;
    public string tree;
    public PerkKind kind;
    /// <summary>Uzmanlasma kimligi; Temel perk'te null.</summary>
    public string spec;
    /// <summary>Kendi grubu (agac + tur + uzmanlasma) icindeki sira, 0'dan. Buyuk zinciri bu siradadir.</summary>
    public int order;
    public string name;
    /// <summary>Belge 3 "Etki" metni; bolum 11'de revizyonu varsa ikinci cumle olarak eklidir.</summary>
    public string description;
    /// <summary>Bolum 11 revizyon cumlesi (yoksa bos). Arayuz isterse ayri gosterebilir.</summary>
    public string revision;
    /// <summary>Oynanista gercekten calisan perk mi. Degilse satin alinamaz.</summary>
    public bool implemented;
}

/// <summary>
/// 174 perk'in statik tablosu. Veri PerkCatalogData.cs icindedir (belgeden uretilmistir); burada dizinleme ve sorgu var.
/// Kimlik duzeni her agacta aynidir: 01-05 Temel; 06-09 Buyuk, 10 Ustalik, 11-13 Yan (ilk uzmanlasma);
/// 14-17, 18, 19-21 (ikinci); 22-25, 26, 27-29 (ucuncu).
/// </summary>
public static partial class PerkCatalog
{
    public const int PerksPerTree = 29;

    /// <summary>Buyuk + Ustalik perk'leri oynanista hazir olan uzmanlasmalar (Temel ve Yan perk'ler her zaman hazir kabul edilir).</summary>
    private static readonly string[] ImplementedSpecs =
    {
        SkillTreeIds.DashAkinci, SkillTreeIds.ParryCelik, SkillTreeIds.CadenceVirtuoz,
        SkillTreeIds.OverdriveHazne, SkillTreeIds.HumanAzim, SkillTreeIds.DemonKanAyini,
        // Dalga 2 Guard: Hayalet, Yarik, Duellocu, Ayna, Muhafiz, Arindirici.
        SkillTreeIds.DashHayalet, SkillTreeIds.DashYarik, SkillTreeIds.ParryDuellocu,
        SkillTreeIds.ParryAyna, SkillTreeIds.HumanMuhafiz, SkillTreeIds.HumanArindirici,
        // Dalga 2 Edge: Bestekar, Rezonans, Taskin, Tahakkum, Yutucu, Baskalasim.
        SkillTreeIds.CadenceBestekar, SkillTreeIds.CadenceRezonans, SkillTreeIds.OverdriveTaskin,
        SkillTreeIds.OverdriveTahakkum, SkillTreeIds.DemonYutucu, SkillTreeIds.DemonBaskalasim,
    };

    private static readonly List<PerkDef> all = new List<PerkDef>();
    private static readonly Dictionary<string, PerkDef> byId = new Dictionary<string, PerkDef>();
    private static readonly Dictionary<string, List<PerkDef>> byTree = new Dictionary<string, List<PerkDef>>();
    private static readonly Dictionary<string, List<PerkDef>> bySpec = new Dictionary<string, List<PerkDef>>();

    static PerkCatalog()
    {
        for (int t = 0; t < RawData.Length; t++)
        {
            string tree = SkillTreeIds.AllTrees[t];
            string[] specs = SkillTreeIds.SpecsOf(tree);
            byTree[tree] = new List<PerkDef>();
            for (int s = 0; s < specs.Length; s++) bySpec[specs[s]] = new List<PerkDef>();

            string[] rows = RawData[t];
            int temelCount = 0;
            for (int n = 1; n <= rows.Length; n++)
            {
                string[] f = rows[n - 1].Split('|');
                PerkDef p = new PerkDef();
                p.id = f[0];
                p.tree = tree;
                p.name = f[1];
                p.revision = f.Length > 3 ? f[3] : "";
                p.description = string.IsNullOrEmpty(p.revision) ? f[2] : f[2] + " " + p.revision;

                if (n <= 5)
                {
                    p.kind = PerkKind.Temel;
                    p.spec = null;
                    p.order = temelCount++;
                    p.implemented = true;
                }
                else
                {
                    int block = (n - 6) / 8;          // 0,1,2 = uzmanlasma
                    int within = (n - 6) % 8;         // 0-3 Buyuk, 4 Ustalik, 5-7 Yan
                    p.spec = specs[block];
                    if (within < 4) { p.kind = PerkKind.Buyuk; p.order = within; }
                    else if (within == 4) { p.kind = PerkKind.Ustalik; p.order = 0; }
                    else { p.kind = PerkKind.Yan; p.order = within - 5; }
                    p.implemented = p.kind == PerkKind.Yan || Array.IndexOf(ImplementedSpecs, p.spec) >= 0;
                }

                all.Add(p);
                byId[p.id] = p;
                byTree[tree].Add(p);
                if (p.spec != null) bySpec[p.spec].Add(p);
            }
        }
    }

    public static IList<PerkDef> All { get { return all; } }

    public static int Count { get { return all.Count; } }

    public static PerkDef Get(string perkId)
    {
        PerkDef p;
        return perkId != null && byId.TryGetValue(perkId, out p) ? p : null;
    }

    public static bool Exists(string perkId) { return Get(perkId) != null; }

    /// <summary>Agacin 29 perk'i (katalog sirasi). Gecersiz agacta bos liste.</summary>
    public static IList<PerkDef> ForTree(string treeId)
    {
        List<PerkDef> l;
        return treeId != null && byTree.TryGetValue(treeId, out l) ? l : new List<PerkDef>();
    }

    /// <summary>Uzmanlasmanin 8 perk'i: 4 Buyuk, 1 Ustalik, 3 Yan (katalog sirasi).</summary>
    public static IList<PerkDef> ForSpec(string specId)
    {
        List<PerkDef> l;
        return specId != null && bySpec.TryGetValue(specId, out l) ? l : new List<PerkDef>();
    }

    /// <summary>Agac + tur (+ uzmanlasma) filtresi; sira katalog sirasidir. spec null ise tur-tum uzmanlasmalar (Temel icin null kullan).</summary>
    public static List<PerkDef> Select(string treeId, PerkKind kind, string specId = null)
    {
        List<PerkDef> res = new List<PerkDef>();
        IList<PerkDef> src = ForTree(treeId);
        for (int i = 0; i < src.Count; i++)
        {
            PerkDef p = src[i];
            if (p.kind != kind) continue;
            if (specId != null && p.spec != specId) continue;
            res.Add(p);
        }
        return res;
    }

    public static int CountImplemented()
    {
        int n = 0;
        for (int i = 0; i < all.Count; i++) if (all[i].implemented) n++;
        return n;
    }
}
