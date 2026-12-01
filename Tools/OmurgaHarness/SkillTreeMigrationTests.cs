using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

// Kayit surum 2 (skill tree yeniden kurulumu) kontrolleri. SaveData Unity'ye bagli oldugu icin Omurga harness'inde calisir.
public static partial class Program
{
    private static SaveData V1Save()
    {
        SaveData d = new SaveData();
        SaveMigrations.Apply(d);              // bos kayit -> v2
        d.saveVersion = 1;                    // v1 kaydi gibi davran
        d.skillTrees = new SkillTreeSaveState();
        d.treeProgressions.Add(new TreeProgressionEntry { axisId = "axis_dash", xp = 2650, rank = 11, spentPerkPoints = 7, chosenTier2Route = "route_a" });
        d.treeProgressions.Add(new TreeProgressionEntry { axisId = "axis_parry", xp = 700, rank = 5, spentPerkPoints = 2, chosenTier2Route = "" });
        d.treeProgressions.Add(new TreeProgressionEntry { axisId = "axis_overdrive", xp = 120, rank = 0 });   // rank yazilmamis: XP'den 1
        d.treeProgressions.Add(new TreeProgressionEntry { axisId = "axis_cadence", xp = 0, rank = 0 });
        d.unlockedSkillNodeIds.Add("node_a"); d.unlockedSkillNodeIds.Add("node_b");
        d.axisCommitments.Add(new AxisCommitmentEntry { axisId = "axis_dash", isCommitted = true, commitmentNodeId = "n" });
        d.formAffinities.Add(new FormAffinityEntry { formId = "Human", affinity = 4 });
        d.pendingNotices.Clear();
        return d;
    }

    private static string SkillSnapshot(SaveData d)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("v=").Append(d.saveVersion);
        foreach (SkillTreeEntry e in d.skillTrees.trees)
            sb.Append(";").Append(e.treeId).Append('=').Append(e.xp).Append('/').Append(e.level).Append('/').Append(string.Join(",", e.unlockedPerkIds)).Append('/').Append(e.activeSpecId);
        sb.Append(";pool=").Append(d.skillTrees.formPool.xp).Append('/').Append(d.skillTrees.formPool.level);
        sb.Append(";h=").Append(string.Join(",", d.skillTrees.human.unlockedPerkIds)).Append(";d=").Append(string.Join(",", d.skillTrees.demon.unlockedPerkIds));
        sb.Append(";nodes=").Append(d.unlockedSkillNodeIds.Count).Append(";ac=").Append(d.axisCommitments.Count).Append(";fa=").Append(d.formAffinities.Count);
        foreach (TreeProgressionEntry t in d.treeProgressions) sb.Append(";tp:").Append(t.axisId).Append(',').Append(t.xp).Append(',').Append(t.rank).Append(',').Append(t.spentPerkPoints).Append(',').Append(t.chosenTier2Route);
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
        // ── seviye eslemesi ──
        Eq("rank 0 -> seviye 0", 0, SaveMigrations.OldRankToLevel(0));
        Eq("rank 5 -> seviye 11", 11, SaveMigrations.OldRankToLevel(5));
        Eq("rank 11 -> seviye 25", 25, SaveMigrations.OldRankToLevel(11));
        Eq("rank 1 -> seviye 2", 2, SaveMigrations.OldRankToLevel(1));
        Eq("rank 99 kisitlanir (25)", 25, SaveMigrations.OldRankToLevel(99));
        Eq("negatif rank 0", 0, SaveMigrations.OldRankToLevel(-3));

        // ── v1 -> v2 ──
        SaveData d = V1Save();
        Check("v1 kaydi gecis ister", SaveMigrations.NeedsMigration(d));
        List<string> notices = SaveMigrations.Apply(d);
        Eq("guncel surum", SaveMigrations.CurrentVersion, d.saveVersion);
        Eq("dash seviyesi 25", 25, d.skillTrees.BaseEntry(SkillTreeIds.Dash).level);
        Eq("dash XP = seviye 25 esigi", SkillXpCurve.XpForLevel(25), d.skillTrees.BaseEntry(SkillTreeIds.Dash).xp);
        Eq("parry seviyesi 11 (rank 5)", 11, d.skillTrees.BaseEntry(SkillTreeIds.Parry).level);
        Eq("parry XP = seviye 11 esigi", SkillXpCurve.XpForLevel(11), d.skillTrees.BaseEntry(SkillTreeIds.Parry).xp);
        Eq("overdrive: rank 0 ama XP 120 -> rank 1 -> seviye 2", 2, d.skillTrees.BaseEntry(SkillTreeIds.Overdrive).level);
        Eq("cadence seviye 0", 0, d.skillTrees.BaseEntry(SkillTreeIds.Cadence).level);
        bool noPerks = true;
        foreach (SkillTreeEntry e in d.skillTrees.trees) noPerks &= e.unlockedPerkIds.Count == 0 && e.activeSpecId == "";
        Check("hicbir perk acik degil, uzmanlasma yok", noPerks);
        SkillTreeRules rules = new SkillTreeRules();
        Eq("dash: tum 25 puan iade", 25, rules.AvailablePoints(d.skillTrees, SkillTreeIds.Dash));
        Eq("form havuzu seviye 0", 0, d.skillTrees.formPool.level);
        Eq("form havuzu XP 0", 0, d.skillTrees.formPool.xp);
        Check("form agaclari bos", d.skillTrees.human.unlockedPerkIds.Count == 0 && d.skillTrees.demon.unlockedPerkIds.Count == 0);
        Check("eski listeler temizlendi", d.unlockedSkillNodeIds.Count == 0 && d.axisCommitments.Count == 0 && d.formAffinities.Count == 0);
        bool oldZero = d.treeProgressions.Count == 4;
        foreach (TreeProgressionEntry t in d.treeProgressions) oldZero &= t.spentPerkPoints == 0 && string.IsNullOrEmpty(t.chosenTier2Route);
        Check("eski girislerde harcanan puan ve rota sifir (giris sayisi korunur)", oldZero);
        Eq("tek bildirim", 1, notices.Count);
        Check("bildirim Turkce ve beklenen icerik", notices.Count == 1 && notices[0].Contains("Yetenek ağacı") && notices[0].Contains("geri verildi"), notices.Count > 0 ? notices[0] : "yok");

        // ── idempotent ──
        string before = SkillSnapshot(d);
        List<string> again = SaveMigrations.Apply(d);
        Eq("ikinci Apply bos liste", 0, again.Count);
        Eq("ikinci Apply hicbir sey degistirmez", before, SkillSnapshot(d));
        Check("ikinci gecis gerekmez", !SaveMigrations.NeedsMigration(d));

        // ── ilerleme olmayan v1: bildirim yok, sifir seviye ──
        SaveData empty = new SaveData(); empty.saveVersion = 1;
        List<string> en = SaveMigrations.Apply(empty);
        Check("ilerlemesiz v1: bildirim yok, v2, seviyeler 0", en.Count == 0 && empty.saveVersion == SaveMigrations.CurrentVersion && empty.skillTrees.BaseEntry(SkillTreeIds.Dash).level == 0);

        // ── v0 -> v2 tek Apply ──
        SaveData v0 = OldSave();
        v0.treeProgressions.Add(new TreeProgressionEntry { axisId = "axis_cadence", xp = 360, rank = 3 });
        SaveMigrations.Apply(v0);
        Check("v0 -> v2 tek cagrida", v0.saveVersion == SaveMigrations.CurrentVersion && v0.skillTrees.BaseEntry(SkillTreeIds.Cadence).level == SaveMigrations.OldRankToLevel(3));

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
        SaveData cp = V1Save();
        SaveMigrations.Apply(cp);
        rules.Unlock(cp.skillTrees, "D01", SkillFormKind.None, true);
        rules.AddXp(cp.skillTrees, SkillTreeIds.Human, 300);
        SkillTreeSaveState clone = cp.skillTrees.Clone();
        SaveData holder = new SaveData(); holder.skillTrees = clone; holder.saveVersion = cp.saveVersion; holder.treeProgressions = cp.treeProgressions;
        Eq("Clone ayni icerik", SkillSnapshot(cp), SkillSnapshot(holder));
        clone.trees[0].unlockedPerkIds.Add("D02");
        Check("Clone bagimsiz", !cp.skillTrees.trees[0].unlockedPerkIds.Contains("D02"));
    }
}
