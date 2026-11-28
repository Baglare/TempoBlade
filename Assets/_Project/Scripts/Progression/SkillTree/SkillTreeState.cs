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
            trees[i].level = Clamp(trees[i].level, 0, SkillXpCurve.MaxLevel);
            if (trees[i].xp < 0) trees[i].xp = 0;
        }
        SanitizeBook(human, SkillTreeIds.Human);
        SanitizeBook(demon, SkillTreeIds.Demon);
        formPool.level = Clamp(formPool.level, 0, SkillXpCurve.MaxLevel);
        if (formPool.xp < 0) formPool.xp = 0;
    }

    private static void SanitizeBook(SkillPerkBook b, string treeId)
    {
        b.treeId = treeId;
        if (b.unlockedPerkIds == null) b.unlockedPerkIds = new List<string>();
        if (b.activeSpecId == null) b.activeSpecId = "";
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

    private static void CopyBook(SkillPerkBook from, SkillPerkBook to)
    {
        to.treeId = from.treeId;
        to.activeSpecId = from.activeSpecId;
        to.unlockedPerkIds = from.unlockedPerkIds == null ? new List<string>() : new List<string>(from.unlockedPerkIds);
    }
}
