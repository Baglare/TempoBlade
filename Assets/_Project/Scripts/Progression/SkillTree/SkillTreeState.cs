using System;
using System.Collections.Generic;

/// <summary>Bir agacin perk defteri: acilmis perk'ler ve aktif uzmanlasma. Harcanan/kalan puan burada TUTULMAZ (perk'lerden turetilir).</summary>
[Serializable]
public class SkillPerkBook
{
    public string treeId = "";
    public List<string> unlockedPerkIds = new List<string>();
    /// <summary>Aktif uzmanlasma kimligi; secilmediyse bos metin.</summary>
    public string activeSpecId = "";

    public bool Has(string perkId) { return unlockedPerkIds != null && unlockedPerkIds.Contains(perkId); }
}

/// <summary>Dort temel agactan biri: kendi XP ve seviyesi vardir.</summary>
[Serializable]
public class SkillTreeEntry : SkillPerkBook
{
    public int xp;
    public int level;
}

/// <summary>Form agaci (human / demon): yalniz perk defteri; XP ve seviye ortak havuzdadir.</summary>
[Serializable]
public class SkillFormEntry : SkillPerkBook
{
}

/// <summary>Iki form agacinin ortak XP/seviye havuzu (belge 2).</summary>
[Serializable]
public class SkillFormPool
{
    public int xp;
    public int level;
}

/// <summary>
/// Skill tree kayit durumu (SaveData.skillTrees). JsonUtility uyumlu: ortak alanlar, List, sozluk yok.
/// Dort temel agac ayri XP/seviye tasir; human ve demon agaclari tek formPool'u paylasir.
/// </summary>
[Serializable]
public class SkillTreeSaveState
{
    public int version = 1;
    public List<SkillTreeEntry> trees = new List<SkillTreeEntry>();
    public SkillFormPool formPool = new SkillFormPool();
    public SkillFormEntry human = new SkillFormEntry();
    public SkillFormEntry demon = new SkillFormEntry();

    /// <summary>Eksik/null parcalari tamamlar; var olan veriyi bozmaz. Yeni kayitta bos ama gecerli durum olusturur.</summary>
    public void Ensure()
    {
        if (trees == null) trees = new List<SkillTreeEntry>();
        if (formPool == null) formPool = new SkillFormPool();
        if (human == null) human = new SkillFormEntry();
        if (demon == null) demon = new SkillFormEntry();

        // Bozuk/yinelenen girisleri ayikla: her temel agac icin tam bir giris, sabit sirada
        List<SkillTreeEntry> clean = new List<SkillTreeEntry>();
        for (int i = 0; i < SkillTreeIds.BaseTrees.Length; i++)
        {
            string id = SkillTreeIds.BaseTrees[i];
            SkillTreeEntry found = null;
            for (int j = 0; j < trees.Count; j++)
                if (trees[j] != null && trees[j].treeId == id) { found = trees[j]; break; }
            if (found == null) { found = new SkillTreeEntry(); found.treeId = id; }
            clean.Add(found);
        }
        trees = clean;

        for (int i = 0; i < trees.Count; i++)
        {
            SanitizeBook(trees[i], trees[i].treeId);
            Reconcile(ref trees[i].xp, ref trees[i].level);
        }
        SanitizeBook(human, SkillTreeIds.Human);
        SanitizeBook(demon, SkillTreeIds.Demon);
        Reconcile(ref formPool.xp, ref formPool.level);

        ValidatePerks();
    }

    /// <summary>
    /// Son Ensure'un dusurdugu perk'ler ("agac:perk:neden"); kayda yazilmaz. Gecerli durumda bos kalir, Ensure tekrar
    /// cagrilsa da yeni bir sey dusmez: gunluge yalniz bozuk bir yukleme bir kez yazilir (SaveManager okur).
    /// </summary>
    [NonSerialized] public List<string> lastDropped = new List<string>();

    /// <summary>
    /// Yukleme dogrulamasi (Unlock'un uretemeyecegi durumlar): bilinmeyen kimlik, yinelenen kimlik, baska agacin perk'i,
    /// aktif olmayan uzmanlasmanin Buyuk/Ustalik perk'i, on kosulu eksik perk ve puan toplamini asan perk'ler dusurulur.
    /// Asim en pahali, esitlikte en son eklenen perk'ten baslayarak giderilir; her dusurmeden sonra on kosullar yeniden
    /// denetlenir. Kural kaynagi SkillTreeRules ile aynidir (MinTemelForBuyuk, BuyukPerSpec, Cost). Deterministiktir.
    /// </summary>
    private void ValidatePerks()
    {
        if (lastDropped == null) lastDropped = new List<string>();
        lastDropped.Clear();

        for (int i = 0; i < trees.Count; i++) CleanBook(trees[i]);
        CleanBook(human);
        CleanBook(demon);

        // Puan toplami: temel agac kendi seviyesiyle, iki form agaci ortak havuzla sinirli.
        for (int i = 0; i < trees.Count; i++)
            EnforcePoints(new SkillPerkBook[] { trees[i] }, trees[i].level);
        EnforcePoints(new SkillPerkBook[] { human, demon }, formPool.level);
    }

    private void Drop(SkillPerkBook b, int index, string reason)
    {
        lastDropped.Add(b.treeId + ":" + b.unlockedPerkIds[index] + ":" + reason);
        b.unlockedPerkIds.RemoveAt(index);
    }

    private void CleanBook(SkillPerkBook b)
    {
        List<string> ids = b.unlockedPerkIds;
        HashSet<string> seen = new HashSet<string>();
        for (int i = 0; i < ids.Count; i++)
        {
            string id = ids[i];
            PerkDef d = PerkCatalog.Get(id);
            string reason = d == null ? "bilinmiyor" : (d.tree != b.treeId ? "yanlis-agac" : (!seen.Add(id) ? "yinelenen" : null));
            if (reason != null) { Drop(b, i, reason); i--; }
        }

        // Uzmanlasma: gecersizse temizlenir; bossa ilk uzmanlasma-kilitli perk'in uzmanlasmasi aktif sayilir (Unlock boyle yazar).
        if (!string.IsNullOrEmpty(b.activeSpecId) && SkillTreeIds.TreeOfSpec(b.activeSpecId) != b.treeId)
            b.activeSpecId = "";
        if (string.IsNullOrEmpty(b.activeSpecId))
            for (int i = 0; i < ids.Count; i++)
            {
                PerkDef d = PerkCatalog.Get(ids[i]);
                if (IsSpecGated(d) && SkillTreeIds.TreeOfSpec(d.spec) == b.treeId) { b.activeSpecId = d.spec; break; }
            }
        for (int i = 0; i < ids.Count; i++)
        {
            PerkDef d = PerkCatalog.Get(ids[i]);
            if (IsSpecGated(d) && d.spec != b.activeSpecId) { Drop(b, i, "uzmanlasma-disi"); i--; }
        }

        DropMissingPrerequisites(b);
    }

    private static bool IsSpecGated(PerkDef d) { return d != null && (d.kind == PerkKind.Buyuk || d.kind == PerkKind.Ustalik); }

    /// <summary>On kosulu eksik perk'leri sabit noktaya kadar dusurur (bir dusurme baskasini acikta birakabilir).</summary>
    private void DropMissingPrerequisites(SkillPerkBook b)
    {
        List<string> ids = b.unlockedPerkIds;
        bool changed = true;
        while (changed)
        {
            changed = false;
            int temel = 0;
            for (int i = 0; i < ids.Count; i++)
            {
                PerkDef d = PerkCatalog.Get(ids[i]);
                if (d != null && d.kind == PerkKind.Temel) temel++;
            }
            for (int i = 0; i < ids.Count; i++)
            {
                PerkDef d = PerkCatalog.Get(ids[i]);
                if (d == null) continue;
                bool ok = true;
                if (d.kind == PerkKind.Buyuk)
                {
                    ok = temel >= SkillTreeRules.MinTemelForBuyuk;
                    if (ok && d.order > 0)
                    {
                        IList<PerkDef> chain = PerkCatalog.Select(d.tree, PerkKind.Buyuk, d.spec);
                        ok = d.order - 1 < chain.Count && ids.Contains(chain[d.order - 1].id);
                    }
                }
                else if (d.kind == PerkKind.Ustalik)
                {
                    int buyuk = 0;
                    for (int j = 0; j < ids.Count; j++)
                    {
                        PerkDef o = PerkCatalog.Get(ids[j]);
                        if (o != null && o.kind == PerkKind.Buyuk && o.spec == d.spec) buyuk++;
                    }
                    ok = buyuk >= SkillTreeRules.BuyukPerSpec;
                }
                if (!ok) { Drop(b, i, "on-kosul"); changed = true; break; }
            }
        }
    }

    /// <summary>Harcanan puan seviyeyi asiyorsa en pahali (esitlikte en son) perk dusurulur; ardindan on kosullar.</summary>
    private void EnforcePoints(SkillPerkBook[] books, int points)
    {
        int guard = 0;
        while (guard++ < 256)
        {
            int spent = 0;
            for (int k = 0; k < books.Length; k++)
                for (int i = 0; i < books[k].unlockedPerkIds.Count; i++)
                {
                    PerkDef d = PerkCatalog.Get(books[k].unlockedPerkIds[i]);
                    if (d != null) spent += SkillTreeRules.Cost(d.kind);
                }
            if (spent <= points) return;

            int bestBook = -1, bestIndex = -1, bestCost = -1;
            for (int k = 0; k < books.Length; k++)
                for (int i = 0; i < books[k].unlockedPerkIds.Count; i++)
                {
                    PerkDef d = PerkCatalog.Get(books[k].unlockedPerkIds[i]);
                    int c = d != null ? SkillTreeRules.Cost(d.kind) : 0;
                    if (c >= bestCost) { bestCost = c; bestBook = k; bestIndex = i; } // >=: esitlikte sonraki kazanir
                }
            if (bestBook < 0) return;
            Drop(books[bestBook], bestIndex, "puan-asimi");
            DropMissingPrerequisites(books[bestBook]);
        }
    }

    private static void SanitizeBook(SkillPerkBook b, string treeId)
    {
        b.treeId = treeId;
        if (b.unlockedPerkIds == null) b.unlockedPerkIds = new List<string>();
        if (b.activeSpecId == null) b.activeSpecId = "";
    }

    /// <summary>
    /// Kayitli XP ile seviyeyi egriyle uzlastirir (egri degisti ya da kayit elle bozuldu). AddXp'nin uretebildigi tek durum
    /// seviye == LevelForXp(xp)'dir. Kazanim geri alinmaz: XP daha yuksek seviyeyi gosteriyorsa seviye, seviye daha
    /// yuksekse XP (o seviyenin tabanina) yukseltilir. XP azami esigi asamaz.
    /// </summary>
    private static void Reconcile(ref int xp, ref int level)
    {
        xp = Clamp(xp, 0, SkillXpCurve.MaxXp);
        level = Math.Max(Clamp(level, 0, SkillXpCurve.MaxLevel), SkillXpCurve.LevelForXp(xp));
        xp = Math.Max(xp, SkillXpCurve.XpForLevel(level));
    }

    private static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }

    /// <summary>Agacin perk defteri; gecersiz agac icin null. Once Ensure cagrilmis olmali.</summary>
    public SkillPerkBook Book(string treeId)
    {
        if (treeId == SkillTreeIds.Human) return human;
        if (treeId == SkillTreeIds.Demon) return demon;
        for (int i = 0; i < trees.Count; i++)
            if (trees[i] != null && trees[i].treeId == treeId) return trees[i];
        return null;
    }

    /// <summary>Temel agacin girisi; form agaci veya gecersiz kimlik icin null.</summary>
    public SkillTreeEntry BaseEntry(string treeId)
    {
        return Book(treeId) as SkillTreeEntry;
    }

    /// <summary>Derin kopya (planlama ve test icin).</summary>
    public SkillTreeSaveState Clone()
    {
        SkillTreeSaveState c = new SkillTreeSaveState();
        c.version = version;
        c.trees = new List<SkillTreeEntry>();
        if (trees != null)
            for (int i = 0; i < trees.Count; i++)
            {
                SkillTreeEntry e = trees[i];
                if (e == null) continue;
                SkillTreeEntry n = new SkillTreeEntry { xp = e.xp, level = e.level };
                CopyBook(e, n);
                c.trees.Add(n);
            }
        c.formPool = formPool == null ? new SkillFormPool() : new SkillFormPool { xp = formPool.xp, level = formPool.level };
        c.human = new SkillFormEntry(); if (human != null) CopyBook(human, c.human);
        c.demon = new SkillFormEntry(); if (demon != null) CopyBook(demon, c.demon);
        return c;
    }

    /// <summary>Durumu baska bir durumun derin kopyasiyla degistirir (S10 toplu satin almanin geri alma yolu).</summary>
    public void RestoreFrom(SkillTreeSaveState o)
    {
        SkillTreeSaveState c = o.Clone();
        version = c.version;
        trees = c.trees;
        formPool = c.formPool;
        human = c.human;
        demon = c.demon;
    }

    /// <summary>
    /// Plan parmak izi (S10): seviye, XP disi puan durumu ve alinmis perk'ler. Onay penceresi acilinca alinir; onayda
    /// farkliysa plan "degisti" sayilir ve hicbir sey harcanmaz.
    /// </summary>
    public string Fingerprint()
    {
        var sb = new System.Text.StringBuilder(256);
        if (trees != null)
            foreach (SkillTreeEntry e in trees)
            {
                if (e == null) continue;
                sb.Append(e.treeId).Append(':').Append(e.level).Append(':').Append(e.activeSpecId).Append('[');
                AppendIds(sb, e.unlockedPerkIds);
                sb.Append(']');
            }
        sb.Append("|f").Append(formPool != null ? formPool.level : 0);
        sb.Append("|h["); if (human != null) AppendIds(sb, human.unlockedPerkIds); sb.Append(']');
        sb.Append("|d["); if (demon != null) AppendIds(sb, demon.unlockedPerkIds); sb.Append(']');
        return sb.ToString();
    }

    private static void AppendIds(System.Text.StringBuilder sb, List<string> ids)
    {
        if (ids == null) return;
        var sorted = new List<string>(ids);
        sorted.Sort(System.StringComparer.Ordinal);
        sb.Append(string.Join(",", sorted));
    }

    private static void CopyBook(SkillPerkBook from, SkillPerkBook to)
    {
        to.treeId = from.treeId;
        to.activeSpecId = from.activeSpecId;
        to.unlockedPerkIds = from.unlockedPerkIds == null ? new List<string>() : new List<string>(from.unlockedPerkIds);
    }
}
