/// <summary>Bir run'in bitis bilgisi (EconomyManager.OnRunEnded ile yayinlanir).</summary>
public struct RunEndInfo
{
    /// <summary>Bitis aninda tamamlanmis oda sayisi.</summary>
    public int roomsCleared;
    /// <summary>Son oda temizlendi (run basariyla bitti).</summary>
    public bool completed;
    /// <summary>Oyuncu run'i yarida birakti (ana menuye dondu).</summary>
    public bool abandoned;
}

/// <summary>Run bitisinin kayit uzerindeki etkisi (saf C#).</summary>
public static class RunEndRules
{
    /// <summary>
    /// Terk edilmeyen run gunu bir ilerletir; en az bir oda temizlendiyse dukkan stoku yenilenir
    /// (shopStockDay = yeni gun, satin alinan yuvalar sifirlanir).
    /// </summary>
    public static void Apply(SaveData d, RunEndInfo info)
    {
        if (d == null || info.abandoned)
            return;

        d.dayIndex++;
        if (info.roomsCleared >= 1)
        {
            d.shopStockDay = d.dayIndex;
            if (d.shopPurchasedSlots == null)
                d.shopPurchasedSlots = new System.Collections.Generic.List<string>();
            d.shopPurchasedSlots.Clear();
        }
    }
}
