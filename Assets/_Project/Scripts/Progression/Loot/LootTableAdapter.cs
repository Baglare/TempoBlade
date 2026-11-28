using System.Collections.Generic;

/// <summary>LootTableSO ile saf LootRollTable arasinda ince donusturucu (iki yon; ikincisi editor pisirme araclari icin).</summary>
public static class LootTableAdapter
{
    public static LootRollTable FromSO(LootTableSO so)
    {
        if (so == null) return null;
        LootRollTable t = new LootRollTable
        {
            dropChance = so.dropChance,
            rolls = so.rolls,
            maxBiasMultiplier = so.maxBiasMultiplier
        };

        if (so.entries != null)
        {
            for (int i = 0; i < so.entries.Count; i++)
            {
                LootEntry e = so.entries[i];
                if (e == null) continue;
                LootRollEntry r = new LootRollEntry(e.itemId, e.weight, e.minCount, e.maxCount);
                if (e.biases != null)
                {
                    for (int b = 0; b < e.biases.Count; b++)
                    {
                        LootBias lb = e.biases[b];
                        if (lb != null)
                            r.biases.Add(new LootRollBias { key = lb.key, weaponType = lb.weaponType, multiplier = lb.multiplier });
                    }
                }
                t.entries.Add(r);
            }
        }

        if (so.guaranteed != null)
        {
            for (int i = 0; i < so.guaranteed.Count; i++)
            {
                GuaranteedDrop g = so.guaranteed[i];
                if (g != null)
                    t.guaranteed.Add(new LootRollGuaranteed { itemId = g.itemId, count = g.count, onlyIfNotOwned = g.onlyIfNotOwned });
            }
        }
        return t;
    }

    /// <summary>Saf tabloyu bir LootTableSO'ya yazar (mevcut icerigin yerine). Asset'i kaydetmek cagiranin isidir.</summary>
    public static void ApplyTo(LootRollTable table, LootTableSO so)
    {
        if (table == null || so == null) return;
        so.dropChance = table.dropChance;
        so.rolls = table.rolls;
        so.maxBiasMultiplier = table.maxBiasMultiplier;
        so.entries = new List<LootEntry>();
        for (int i = 0; i < table.entries.Count; i++)
        {
            LootRollEntry r = table.entries[i];
            LootEntry e = new LootEntry { itemId = r.itemId, weight = r.weight, minCount = r.minCount, maxCount = r.maxCount, biases = new List<LootBias>() };
            for (int b = 0; b < r.biases.Count; b++)
                e.biases.Add(new LootBias { key = r.biases[b].key, weaponType = r.biases[b].weaponType, multiplier = r.biases[b].multiplier });
            so.entries.Add(e);
        }
        so.guaranteed = new List<GuaranteedDrop>();
        for (int i = 0; i < table.guaranteed.Count; i++)
        {
            LootRollGuaranteed g = table.guaranteed[i];
            so.guaranteed.Add(new GuaranteedDrop { itemId = g.itemId, count = g.count, onlyIfNotOwned = g.onlyIfNotOwned });
        }
    }
}
