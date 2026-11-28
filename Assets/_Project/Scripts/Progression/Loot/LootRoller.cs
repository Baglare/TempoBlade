using System;
using System.Collections.Generic;

// SAF C# (UnityEngine yok): ganimet secim mantigi. Konsol testinde calismasi icin yalniz iki sayim tipine bagli:
// LootBiasKey (LootTableSO.cs) ve WeaponType (WeaponCombatDefinitions.cs). Rastgelelik disaridan verilir.

/// <summary>Bir girdiye bagli yanlilik: baglam gecerliyse agirlik bu kadar carpilir.</summary>
public sealed class LootRollBias
{
    public LootBiasKey key;
    /// <summary>key = WeaponType ise hangi silah turu.</summary>
    public WeaponType weaponType;
    public float multiplier = 1f;
}

public sealed class LootRollEntry
{
    public string itemId;
    public float weight = 1f;
    public int minCount = 1;
    public int maxCount = 1;
    public List<LootRollBias> biases = new List<LootRollBias>();

    public LootRollEntry() { }

    public LootRollEntry(string itemId, float weight, int minCount = 1, int maxCount = 1)
    {
        this.itemId = itemId;
        this.weight = weight;
        this.minCount = minCount;
        this.maxCount = maxCount;
    }

    /// <summary>Akici ekleme: baglam anahtari yanlilik.</summary>
    public LootRollEntry Bias(LootBiasKey key, float multiplier)
    {
        biases.Add(new LootRollBias { key = key, multiplier = multiplier });
        return this;
    }

    /// <summary>Akici ekleme: silah turu yanliligi.</summary>
    public LootRollEntry BiasWeapon(WeaponType type, float multiplier)
    {
        biases.Add(new LootRollBias { key = LootBiasKey.WeaponType, weaponType = type, multiplier = multiplier });
        return this;
    }
}

public sealed class LootRollGuaranteed
{
    public string itemId;
    public int count = 1;
    public bool onlyIfNotOwned = true;
}

/// <summary>Ganimet tablosunun saf verisi. TOPLAM dusme sansi (dropChance) sabittir; yanliliklar yalniz HANGISININ dustugunu degistirir.</summary>
public sealed class LootRollTable
{
    /// <summary>Tur basina dusme olasiligi.</summary>
    public float dropChance = 1f;
    public int rolls = 1;
    public float maxBiasMultiplier = 4f;
    public List<LootRollEntry> entries = new List<LootRollEntry>();
    public List<LootRollGuaranteed> guaranteed = new List<LootRollGuaranteed>();
}

/// <summary>Oldurme anindaki baglam: hangi yanlilik anahtarlari acik ve oyuncunun silah turu.</summary>
public struct LootRollContext
{
    public WeaponType weaponType;
    public bool dashHit;
    public bool parried;
    public bool clashed;
    public bool accentHit;
    public bool highTempo;
    public bool finisher;

    public bool IsActive(LootBiasKey key, WeaponType biasWeapon)
    {
        switch (key)
        {
            case LootBiasKey.WeaponType: return weaponType == biasWeapon && weaponType != WeaponType.Unknown;
            case LootBiasKey.DashHit: return dashHit;
            case LootBiasKey.Parried: return parried;
            case LootBiasKey.Clashed: return clashed;
            case LootBiasKey.AccentHit: return accentHit;
            case LootBiasKey.HighTempo: return highTempo;
            case LootBiasKey.Finisher: return finisher;
            default: return false;
        }
    }
}

/// <summary>Dusen bir esya. hasBias = girdinin agirligini yukselten bir yanlilik vardi; biasKey/biasWeaponType/biasMultiplier en gucluleri.</summary>
public struct LootDrop
{
    public string itemId;
    public int count;
    public bool guaranteed;
    public bool hasBias;
    public LootBiasKey biasKey;
    public WeaponType biasWeaponType;
    /// <summary>En guclu tek yanlilik carpani (maxBiasMultiplier ile kirpilmis).</summary>
    public float biasMultiplier;
    /// <summary>Girdinin toplam (kirpilmis) agirlik carpani.</summary>
    public float totalMultiplier;
}

public static class LootRoller
{
    private const float Epsilon = 0.0001f;

    /// <summary>Tabloyu verilen baglamla yuvarlar. rng [0,1) double dondurur; isOwned benzersiz esya sahipligi icin (null = hicbiri sahip degil).</summary>
    public static List<LootDrop> Roll(LootRollTable table, LootRollContext ctx, Func<double> rng, Func<string, bool> isOwned = null)
    {
        List<LootDrop> result = new List<LootDrop>();
        if (table == null || rng == null)
            return result;

        if (table.guaranteed != null)
        {
            for (int i = 0; i < table.guaranteed.Count; i++)
            {
                LootRollGuaranteed g = table.guaranteed[i];
                if (g == null || string.IsNullOrEmpty(g.itemId) || g.count <= 0) continue;
                if (g.onlyIfNotOwned && isOwned != null && isOwned(g.itemId)) continue;
                Merge(result, new LootDrop { itemId = g.itemId, count = g.count, guaranteed = true, biasMultiplier = 1f, totalMultiplier = 1f });
            }
        }

        if (table.entries == null || table.entries.Count == 0)
            return result;

        float chance = Clamp01(table.dropChance);
        int rolls = Math.Max(1, table.rolls);
        for (int r = 0; r < rolls; r++)
        {
            if (rng() >= chance)
                continue;

            int index = PickIndex(table, ctx, rng(), out float[] unused);
            if (index < 0) continue;

            LootRollEntry entry = table.entries[index];
            GetEffectiveWeight(table, entry, ctx, out LootRollBias strongest, out float total);

            int min = Math.Max(1, entry.minCount);
            int max = Math.Max(min, entry.maxCount);
            int count = min + (int)Math.Floor(rng() * (max - min + 1));
            if (count > max) count = max;

            LootDrop drop = new LootDrop { itemId = entry.itemId, count = count, biasMultiplier = 1f, totalMultiplier = total };
            if (strongest != null && total > 1f + Epsilon)
            {
                drop.hasBias = true;
                drop.biasKey = strongest.key;
                drop.biasWeaponType = strongest.weaponType;
                drop.biasMultiplier = Math.Min(strongest.multiplier, MaxMultiplier(table));
            }
            Merge(result, drop);
        }
        return result;
    }

    /// <summary>System.Random ile yuvarlar.</summary>
    public static List<LootDrop> Roll(LootRollTable table, LootRollContext ctx, Random random, Func<string, bool> isOwned = null)
    {
        Random rnd = random ?? new Random();
        return Roll(table, ctx, () => rnd.NextDouble(), isOwned);
    }

    /// <summary>
    /// Kosullu dagilim: baglam yanliliklari uygulandiktan sonra her girdinin "bir dusus olduysa BU dustu" olasiligi (toplam 1; hic agirlik yoksa hepsi 0).
    /// Tabloda olmayan esya hicbir yanlilikla eklenemez: dizi yalniz tablo girdilerini kapsar.
    /// </summary>
    public static float[] GetConditionalDistribution(LootRollTable table, LootRollContext ctx)
    {
        int n = table != null && table.entries != null ? table.entries.Count : 0;
        float[] weights = new float[n];
        float sum = 0f;
        for (int i = 0; i < n; i++)
        {
            LootRollEntry e = table.entries[i];
            float w = e == null ? 0f : GetEffectiveWeight(table, e, ctx, out _, out _);
            weights[i] = w;
            sum += w;
        }
        if (sum <= 0f)
            return weights;
        for (int i = 0; i < n; i++)
            weights[i] /= sum;
        return weights;
    }

    /// <summary>Bir turda belirli bir esyanin dusme olasiligi = dropChance x kosullu dagilim.</summary>
    public static float GetItemChancePerRoll(LootRollTable table, LootRollContext ctx, string itemId)
    {
        if (table == null || table.entries == null) return 0f;
        float[] dist = GetConditionalDistribution(table, ctx);
        float p = 0f;
        for (int i = 0; i < dist.Length; i++)
        {
            LootRollEntry e = table.entries[i];
            if (e != null && e.itemId == itemId) p += dist[i];
        }
        return Clamp01(table.dropChance) * p;
    }

    /// <summary>Girdinin etkin agirligi = weight x (eslesen yanlilik carpimi), carpim [1/max, max] araligina kirpilir.</summary>
    public static float GetEffectiveWeight(LootRollTable table, LootRollEntry entry, LootRollContext ctx,
        out LootRollBias strongest, out float totalMultiplier)
    {
        strongest = null;
        totalMultiplier = 1f;
        if (entry == null || entry.weight <= 0f || string.IsNullOrEmpty(entry.itemId))
            return 0f;

        float product = 1f;
        if (entry.biases != null)
        {
            for (int i = 0; i < entry.biases.Count; i++)
            {
                LootRollBias b = entry.biases[i];
                if (b == null || b.multiplier <= 0f) continue;
                if (!ctx.IsActive(b.key, b.weaponType)) continue;
                product *= b.multiplier;
                if (b.multiplier > 1f && (strongest == null || b.multiplier > strongest.multiplier))
                    strongest = b;
            }
        }

        float max = MaxMultiplier(table);
        if (product > max) product = max;
        else if (product < 1f / max) product = 1f / max;
        totalMultiplier = product;
        return entry.weight * product;
    }

    private static int PickIndex(LootRollTable table, LootRollContext ctx, double u, out float[] weights)
    {
        int n = table.entries.Count;
        weights = new float[n];
        double sum = 0.0;
        for (int i = 0; i < n; i++)
        {
            LootRollEntry e = table.entries[i];
            float w = e == null ? 0f : GetEffectiveWeight(table, e, ctx, out _, out _);
            weights[i] = w;
            sum += w;
        }
        if (sum <= 0.0)
            return -1;

        double target = u * sum;
        double acc = 0.0;
        int last = -1;
        for (int i = 0; i < n; i++)
        {
            if (weights[i] <= 0f) continue;
            acc += weights[i];
            last = i;
            if (target < acc)
                return i;
        }
        return last; // kayan nokta payi
    }

    private static float MaxMultiplier(LootRollTable table)
    {
        return table != null && table.maxBiasMultiplier > 1f ? table.maxBiasMultiplier : 1f;
    }

    private static float Clamp01(float v)
    {
        return v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    private static void Merge(List<LootDrop> list, LootDrop drop)
    {
        for (int i = 0; i < list.Count; i++)
        {
            LootDrop existing = list[i];
            if (existing.itemId != drop.itemId) continue;
            existing.count += drop.count;
            existing.guaranteed |= drop.guaranteed;
            if (drop.hasBias && (!existing.hasBias || drop.biasMultiplier > existing.biasMultiplier))
            {
                existing.hasBias = true;
                existing.biasKey = drop.biasKey;
                existing.biasWeaponType = drop.biasWeaponType;
                existing.biasMultiplier = drop.biasMultiplier;
                existing.totalMultiplier = drop.totalMultiplier;
            }
            list[i] = existing;
            return;
        }
        list.Add(drop);
    }
}
