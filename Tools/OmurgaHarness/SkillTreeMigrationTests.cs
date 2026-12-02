using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

// Skill tree kayit yapisi kontrolleri. SaveData Unity'ye bagli oldugu icin Omurga harness'inde calisir.
public static partial class Program
{
    private static string SkillSnapshot(SaveData d)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("v=").Append(d.saveVersion);
        foreach (SkillTreeEntry e in d.skillTrees.trees)
            sb.Append(";").Append(e.treeId).Append('=').Append(e.xp).Append('/').Append(e.level).Append('/').Append(string.Join(",", e.unlockedPerkIds)).Append('/').Append(e.activeSpecId);
        sb.Append(";pool=").Append(d.skillTrees.formPool.xp).Append('/').Append(d.skillTrees.formPool.level);
        sb.Append(";h=").Append(string.Join(",", d.skillTrees.human.unlockedPerkIds)).Append(";d=").Append(string.Join(",", d.skillTrees.demon.unlockedPerkIds));
        sb.Append(";notices=").Append(d.pendingNotices.Count);
        return sb.ToString();
    }

    // JsonUtility bu harness'te calistirilamaz (yerel cagri); onun yerine serilestirme sekli denetlenir:
    // yalniz ortak alanlar, [Serializable] siniflar, List<T>, sozluk/dizi-dizisi yok.
    private static bool JsonShapeOk(Type t, HashSet<Type> seen, StringBuilder why)
    {
        if (t == typeof(int) || t == typeof(string) || t == typeof(float) || t == typeof(bool)) return true;
        if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>)) return JsonShapeOk(t.GetGenericArguments()[0], seen, why);
        if (!t.IsClass) { why.Append(t.Name).Append(" desteklenmez; "); return false; }
        if (!seen.Add(t)) return true;
        if (t.GetCustomAttribute<SerializableAttribute>() == null) { why.Append(t.Name).Append(" [Serializable] degil; "); return false; }
        bool ok = true;
        foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (!f.IsPublic) { why.Append(t.Name).Append('.').Append(f.Name).Append(" ortak degil; "); ok = false; continue; }
            if (typeof(IDictionary).IsAssignableFrom(f.FieldType)) { why.Append(t.Name).Append('.').Append(f.Name).Append(" sozluk; "); ok = false; continue; }
            ok &= JsonShapeOk(f.FieldType, seen, why);
        }
        return ok;
    }

    private static void SkillTreeMigration()
    {
        // ── yeni kayit ──
        SaveData fresh = new SaveData();
        SaveMigrations.InitializeNewSave(fresh);
        Check("yeni kayit v2 ve bos skillTrees", fresh.saveVersion == SaveMigrations.CurrentVersion && fresh.skillTrees != null && fresh.skillTrees.trees.Count == 4
            && fresh.skillTrees.BaseEntry(SkillTreeIds.Parry).level == 0 && fresh.skillTrees.formPool.level == 0);
        Eq("yeni kayit: CurrentVersion", SaveMigrations.CurrentVersion, fresh.saveVersion);

        // ── EnsureProgressionState null skillTrees'i kurar ──
        SaveData broken = new SaveData();
        broken.skillTrees = null;
        broken.EnsureProgressionState();
        Check("EnsureProgressionState skillTrees olusturur", broken.skillTrees != null && broken.skillTrees.trees.Count == 4);
        broken.skillTrees.trees.Clear(); broken.skillTrees.human = null;
        broken.EnsureProgressionState();
        Check("eksik agac girisleri ve form defteri tamamlanir", broken.skillTrees.trees.Count == 4 && broken.skillTrees.human != null && broken.skillTrees.human.treeId == SkillTreeIds.Human);

        // ── kayit sekli ve kopya ──
        StringBuilder why = new StringBuilder();
        Check("SkillTreeSaveState JsonUtility ile uyumlu sekil", JsonShapeOk(typeof(SkillTreeSaveState), new HashSet<Type>(), why), why.ToString());
        SaveData cp = new SaveData();
        SaveMigrations.InitializeNewSave(cp);
        SkillTreeRules rules = new SkillTreeRules();
        rules.AddXp(cp.skillTrees, SkillTreeIds.Dash, SkillXpCurve.XpForLevel(5));
        rules.Unlock(cp.skillTrees, "D01", SkillFormKind.None, true);
        rules.AddXp(cp.skillTrees, SkillTreeIds.Human, 300);
        SkillTreeSaveState clone = cp.skillTrees.Clone();
        SaveData holder = new SaveData(); holder.skillTrees = clone; holder.saveVersion = cp.saveVersion;
        Eq("Clone ayni icerik", SkillSnapshot(cp), SkillSnapshot(holder));
        clone.trees[0].unlockedPerkIds.Add("D02");
        Check("Clone bagimsiz", !cp.skillTrees.trees[0].unlockedPerkIds.Contains("D02"));
    }
}
