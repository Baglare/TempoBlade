using System;

/// <summary>
/// Butun dukkan fiyatlari buradan gecer (saf C#). Tuccar iliskisi ileride carpani degistirir; simdilik 1.
/// </summary>
public static class ShopPricing
{
    public static float BuyMultiplier { get; set; } = 1f;
    public static float SellMultiplier { get; set; } = 1f;

    public static int GetBuyPrice(int basePrice)
    {
        if (basePrice <= 0) return 0;
        return Math.Max(1, (int)Math.Round(basePrice * (double)BuyMultiplier));
    }

    public static int GetSellPrice(int basePrice)
    {
        if (basePrice <= 0) return 0;
        return Math.Max(1, (int)Math.Round(basePrice * (double)SellMultiplier));
    }
}
