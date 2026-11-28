using System;

/// <summary>
/// 25 seviyelik XP egrisi (belge 4.1: ilk seviyeler hizli, ileri seviyeler zor). Veri bir dizidedir; SetLevelCosts ile degistirilebilir.
/// Varsayilan: n. seviyeye gecis maliyeti = 60 + 30*n + 5*n^2  (n = 1..25).
///   Tek seviye maliyeti: seviye 1 = 95, 5 = 335, 10 = 860, 15 = 1635, 20 = 2660, 25 = 3935.
///   Kumulatif esikler: seviye 5 = 1.075, 10 = 4.175, 15 = 10.150, 20 = 20.275, 25 = 38.875 XP.
/// Bu degerler dengeye aciktir (belge 4.2: ornek taban XP'ler).
/// </summary>
public static class SkillXpCurve
{
    public const int MaxLevel = 25;

    private static int[] cumulative; // [level] = o seviyeye ulasmak icin gereken toplam XP; [0] = 0

    static SkillXpCurve()
    {
        SetLevelCosts(DefaultLevelCosts());
    }

    /// <summary>Varsayilan seviye basina maliyet dizisi (uzunluk 25, indeks 0 = seviye 1).</summary>
    public static int[] DefaultLevelCosts()
    {
        int[] c = new int[MaxLevel];
        for (int i = 0; i < MaxLevel; i++)
        {
            int n = i + 1;
            c[i] = 60 + 30 * n + 5 * n * n;
        }
        return c;
    }

    /// <summary>Egriyi degistirir. costs en az MaxLevel eleman icermeli ve hepsi pozitif olmali; gecersizse ArgumentException.</summary>
    public static void SetLevelCosts(int[] costs)
    {
        if (costs == null || costs.Length < MaxLevel) throw new ArgumentException("25 seviye maliyeti gerekli");
        int[] cum = new int[MaxLevel + 1];
        for (int i = 0; i < MaxLevel; i++)
        {
            if (costs[i] <= 0) throw new ArgumentException("maliyet pozitif olmali");
            cum[i + 1] = cum[i] + costs[i];
        }
        cumulative = cum;
    }

    /// <summary>Seviyeye ulasmak icin gereken toplam XP (0..25 disina tasanlar kisitlanir).</summary>
    public static int XpForLevel(int level)
    {
        if (level < 0) level = 0;
        if (level > MaxLevel) level = MaxLevel;
        return cumulative[level];
    }

    /// <summary>Bir sonraki seviyenin esigi; azami seviyede kendi esigi.</summary>
    public static int NextLevelXp(int level)
    {
        return XpForLevel(level + 1);
    }

    public static int MaxXp { get { return cumulative[MaxLevel]; } }

    /// <summary>Toplam XP'ye karsilik gelen seviye (0..25).</summary>
    public static int LevelForXp(int xp)
    {
        int level = 0;
        while (level < MaxLevel && xp >= cumulative[level + 1]) level++;
        return level;
    }
}
