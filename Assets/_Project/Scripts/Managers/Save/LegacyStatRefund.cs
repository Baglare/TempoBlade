/// <summary>
/// Eski kalici stat yukseltmelerinin (can / hasar / tempo) altin iadesi (saf C#).
/// Seviye i'yi almanin maliyeti baseCost + perLevel * i oldugundan (UpgradeConfigSO.GetCost), L seviyenin toplami
/// L*baseCost + perLevel*L*(L-1)/2'dir.
/// </summary>
public static class LegacyStatRefund
{
    public static int Compute(int level, int baseCost, int perLevel, int maxLevel)
    {
        long l = level;
        if (maxLevel >= 0 && l > maxLevel) l = maxLevel;
        if (l <= 0 || baseCost < 0 || perLevel < 0) return 0;

        long total = l * baseCost + (long)perLevel * l * (l - 1) / 2;
        return total > int.MaxValue ? int.MaxValue : (int)total;
    }
}
