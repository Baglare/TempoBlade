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

    /// <summary>
    /// Run'in ulastigi oda (SaveData.bestRoomReached icin, 1 tabanli). Olumde icinde olunan oda sayilir (temizlenen + 1);
    /// tamamlanan run'da son oda zaten temizlenenlere dahildir, bir sonraki oda yoktur.
    /// </summary>
    public static int RoomReached(int roomsCleared, bool completed)
    {
        if (roomsCleared < 0)
            roomsCleared = 0;
        return completed ? roomsCleared : roomsCleared + 1;
    }

    /// <summary>
    /// Run sonu raporunun ganimet goruntusu: run envanteri kalici envantere tasinip bosalmadan HEMEN once cagrilir ve
    /// tasinacak esyalari goruntuye ekler. Bitisten sonra gec dusen esya ikinci cagriyla ustune eklenir; run envanteri
    /// her tasimada bosaldigi icin ayni esya iki kez sayilmaz. Run envanteri degismez.
    /// </summary>
    public static void CaptureRunLoot(InventoryState snapshot, InventoryState run)
    {
        if (snapshot == null || run == null || run.IsEmpty)
            return;
        snapshot.MergeFrom(run);
    }
}
