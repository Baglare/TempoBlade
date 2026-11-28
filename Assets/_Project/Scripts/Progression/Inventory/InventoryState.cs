using System;
using System.Collections.Generic;

/// <summary>Envanter satiri: esya kimligi + adet.</summary>
[Serializable]
public class InventoryEntry
{
    public string itemId;
    public int count;
}

/// <summary>
/// Esya envanteri (saf C#). Hem kalici kayitta (SaveData.inventory) hem run icinde (RunManager.runInventory) kullanilir.
/// Bos/null kimlikler yok sayilir, sifir ya da negatif adet asla saklanmaz.
/// </summary>
[Serializable]
public class InventoryState
{
    public List<InventoryEntry> entries = new List<InventoryEntry>();

    public int GetCount(string id)
    {
        if (string.IsNullOrEmpty(id) || entries == null) return 0;
        for (int i = 0; i < entries.Count; i++)
        {
            InventoryEntry e = entries[i];
            if (e != null && e.itemId == id)
                return e.count > 0 ? e.count : 0;
        }
        return 0;
    }

    public bool Has(string id, int n = 1)
    {
        if (n <= 0) return true;
        return GetCount(id) >= n;
    }

    public void Add(string id, int n)
    {
        if (string.IsNullOrEmpty(id) || n <= 0) return;
        EnsureEntries();
        for (int i = 0; i < entries.Count; i++)
        {
            InventoryEntry e = entries[i];
            if (e != null && e.itemId == id)
            {
                long sum = (long)Math.Max(0, e.count) + n;
                e.count = sum > int.MaxValue ? int.MaxValue : (int)sum;
                return;
            }
        }
        entries.Add(new InventoryEntry { itemId = id, count = n });
    }

    public bool TryRemove(string id, int n)
    {
        if (string.IsNullOrEmpty(id)) return false;
        if (n <= 0) return true;
        EnsureEntries();
        for (int i = 0; i < entries.Count; i++)
        {
            InventoryEntry e = entries[i];
            if (e == null || e.itemId != id) continue;
            if (e.count < n) return false;
            e.count -= n;
            if (e.count <= 0)
                entries.RemoveAt(i);
            return true;
        }
        return false;
    }

    /// <summary>Digerinin butun satirlarini bu envantere ekler (digeri degismez).</summary>
    public void MergeFrom(InventoryState other)
    {
        if (other == null || other.entries == null || ReferenceEquals(other, this)) return;
        for (int i = 0; i < other.entries.Count; i++)
        {
            InventoryEntry e = other.entries[i];
            if (e != null)
                Add(e.itemId, e.count);
        }
    }

    public void Clear()
    {
        EnsureEntries();
        entries.Clear();
    }

    /// <summary>Envanter bos mu (adetli satir yok).</summary>
    public bool IsEmpty
    {
        get
        {
            if (entries == null) return true;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && entries[i].count > 0 && !string.IsNullOrEmpty(entries[i].itemId))
                    return false;
            }
            return true;
        }
    }

    /// <summary>Kayit sonrasi guvenlik: null liste, null/bos kimlik ve sifir adetli satirlari temizler.</summary>
    public void Sanitize()
    {
        EnsureEntries();
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            InventoryEntry e = entries[i];
            if (e == null || string.IsNullOrEmpty(e.itemId) || e.count <= 0)
                entries.RemoveAt(i);
        }
    }

    private void EnsureEntries()
    {
        if (entries == null)
            entries = new List<InventoryEntry>();
    }
}
