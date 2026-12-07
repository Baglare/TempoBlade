using System.Collections.Generic;

/// <summary>Su anki run envanterinin Turkce ozeti (sonraki bir arayuz icin).</summary>
public static class RunLootSummary
{
    /// <summary>"Gölge Lifi ×2" bicimli satirlar; nadir olan once, sonra ada gore. Run envanteri yoksa/bossa bos liste.</summary>
    public static List<string> GetLines()
    {
        return GetLines(InventoryService.Run);
    }

    /// <summary>Verilen envanterin (ornegin run sonu goruntusu) ayni bicimli satirlari.</summary>
    public static List<string> GetLines(InventoryState run)
    {
        List<string> lines = new List<string>();
        if (run == null || run.entries == null) return lines;

        List<KeyValuePair<ItemInfo, int>> items = new List<KeyValuePair<ItemInfo, int>>();
        for (int i = 0; i < run.entries.Count; i++)
        {
            InventoryEntry e = run.entries[i];
            if (e == null || e.count <= 0 || string.IsNullOrEmpty(e.itemId)) continue;
            items.Add(new KeyValuePair<ItemInfo, int>(ItemDatabaseSO.GetInfo(e.itemId), e.count));
        }

        items.Sort((a, b) =>
        {
            int r = ((int)b.Key.rarity).CompareTo((int)a.Key.rarity);
            return r != 0 ? r : string.CompareOrdinal(a.Key.displayName, b.Key.displayName);
        });

        for (int i = 0; i < items.Count; i++)
            lines.Add(items[i].Key.displayName + " ×" + items[i].Value);
        return lines;
    }
}
