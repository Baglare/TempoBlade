using System;

/// <summary>Perk turu. Puan maliyeti SkillTreeRules.Cost ile verilir (Temel 1, Yan 1, Buyuk 2, Ustalik 3).</summary>
public enum PerkKind { Temel, Yan, Buyuk, Ustalik }

/// <summary>
/// Skill tree icin yerel form enum'u (Unity bagimsiz). Oyundaki TempoBladeForm ile birebir:
/// cagiran taraf TempoBladeForm.Human/Demon/None degerini bunun karsiligina cevirir.
/// </summary>
public enum SkillFormKind { None, Human, Demon }

/// <summary>
/// Skill tree kimlikleri (belge 2). Hepsi kararli ASCII kimliktir, kayitta bu metinler tutulur; oyuncuya gorunen adlar
/// ayri tablolardan gelir (DisplayName). Saf C#: Unity bagimliligi yok.
/// </summary>
public static class SkillTreeIds
{
    // Agaclar
    public const string Dash = "dash";
    public const string Parry = "parry";
    public const string Cadence = "cadence";
    public const string Overdrive = "overdrive";
    public const string Human = "human";
    public const string Demon = "demon";

    public static readonly string[] BaseTrees = { Dash, Parry, Cadence, Overdrive };
    public static readonly string[] FormTrees = { Human, Demon };
    public static readonly string[] AllTrees = { Dash, Parry, Cadence, Overdrive, Human, Demon };

    // Uzmanlasmalar (agac basina 3, katalog sirasiyla)
    public const string DashHayalet = "dash_hayalet";
    public const string DashAkinci = "dash_akinci";
    public const string DashYarik = "dash_yarik";
    public const string ParryDuellocu = "parry_duellocu";
    public const string ParryAyna = "parry_ayna";
    public const string ParryCelik = "parry_celik";
    public const string CadenceBestekar = "cadence_bestekar";
    public const string CadenceRezonans = "cadence_rezonans";
    public const string CadenceVirtuoz = "cadence_virtuoz";
    public const string OverdriveTaskin = "overdrive_taskin";
    public const string OverdriveHazne = "overdrive_hazne";
    public const string OverdriveTahakkum = "overdrive_tahakkum";
    public const string HumanMuhafiz = "human_muhafiz";
    public const string HumanArindirici = "human_arindirici";
    public const string HumanAzim = "human_azim";
    public const string DemonKanAyini = "demon_kanayini";
    public const string DemonYutucu = "demon_yutucu";
    public const string DemonBaskalasim = "demon_baskalasim";

    private static readonly string[][] SpecsByTree =
    {
        new[] { DashHayalet, DashAkinci, DashYarik },
        new[] { ParryDuellocu, ParryAyna, ParryCelik },
        new[] { CadenceBestekar, CadenceRezonans, CadenceVirtuoz },
        new[] { OverdriveTaskin, OverdriveHazne, OverdriveTahakkum },
        new[] { HumanMuhafiz, HumanArindirici, HumanAzim },
        new[] { DemonKanAyini, DemonYutucu, DemonBaskalasim },
    };

    private static readonly string[] SpecNames =
    {
        "Hayalet", "Akıncı", "Yarık",
        "Düellocu", "Ayna", "Çelik",
        "Bestekâr", "Rezonans", "Virtüöz",
        "Taşkın", "Hazne", "Tahakküm",
        "Muhafız", "Arındırıcı", "Azim",
        "Kan Ayini", "Yutucu", "Başkalaşım",
    };

    private static readonly string[] TreeNames = { "Dash", "Parry", "Cadence", "Overdrive", "İnsan", "İblis" };

    public static int TreeIndex(string treeId)
    {
        if (treeId == null) return -1;
        for (int i = 0; i < AllTrees.Length; i++)
            if (AllTrees[i] == treeId) return i;
        return -1;
    }

    public static bool IsValidTree(string treeId) { return TreeIndex(treeId) >= 0; }

    public static bool IsFormTree(string treeId) { return treeId == Human || treeId == Demon; }

    public static bool IsBaseTree(string treeId) { return treeId == Dash || treeId == Parry || treeId == Cadence || treeId == Overdrive; }

    /// <summary>Agacin uc uzmanlasmasi (katalog sirasi). Gecersiz agac icin bos dizi.</summary>
    public static string[] SpecsOf(string treeId)
    {
        int i = TreeIndex(treeId);
        return i < 0 ? new string[0] : (string[])SpecsByTree[i].Clone();
    }

    /// <summary>Uzmanlasmanin agaci; bilinmiyorsa null.</summary>
    public static string TreeOfSpec(string specId)
    {
        if (specId == null) return null;
        for (int t = 0; t < SpecsByTree.Length; t++)
            for (int s = 0; s < 3; s++)
                if (SpecsByTree[t][s] == specId) return AllTrees[t];
        return null;
    }

    /// <summary>Uzmanlasmanin agac icindeki sirasi (0-2); bilinmiyorsa -1.</summary>
    public static int SpecIndex(string specId)
    {
        if (specId == null) return -1;
        for (int t = 0; t < SpecsByTree.Length; t++)
            for (int s = 0; s < 3; s++)
                if (SpecsByTree[t][s] == specId) return s;
        return -1;
    }

    public static bool IsValidSpec(string specId) { return SpecIndex(specId) >= 0; }

    /// <summary>Ag-ac kimligi -> form. Form agaci degilse None.</summary>
    public static SkillFormKind FormOfTree(string treeId)
    {
        if (treeId == Human) return SkillFormKind.Human;
        if (treeId == Demon) return SkillFormKind.Demon;
        return SkillFormKind.None;
    }

    /// <summary>Form -> agac kimligi; None icin null.</summary>
    public static string TreeOfForm(SkillFormKind form)
    {
        if (form == SkillFormKind.Human) return Human;
        if (form == SkillFormKind.Demon) return Demon;
        return null;
    }

    public static string TreeDisplayName(string treeId)
    {
        int i = TreeIndex(treeId);
        return i < 0 ? "" : TreeNames[i];
    }

    public static string SpecDisplayName(string specId)
    {
        string tree = TreeOfSpec(specId);
        if (tree == null) return "";
        return SpecNames[TreeIndex(tree) * 3 + SpecIndex(specId)];
    }

    public static string KindDisplayName(PerkKind kind)
    {
        switch (kind)
        {
            case PerkKind.Temel: return "Temel";
            case PerkKind.Yan: return "Yan";
            case PerkKind.Buyuk: return "Büyük";
            default: return "Ustalık";
        }
    }
}
