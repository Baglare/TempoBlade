using System.Collections.Generic;

/// <summary>
/// Envanter → Heybe listesi (UI-03, saf C#): arama (Turkce buyuk/kucuk harf duyarsiz, ad icinde) ve siralama.
/// Kapasite sinirsizdir; liste yalniz gercek sayimlardan (InventoryService) kurulur.
/// </summary>
public static class InventoryListRules
{
    public enum Sort { Category, Name, Count, Rarity }

    public struct Entry
    {
        public string id;
        public string name;
        public int count;
        public int rarity;
        public int category;
    }

    public static string SortLabel(Sort s) =>
        s == Sort.Name ? "Ad" : s == Sort.Count ? "Adet" : s == Sort.Rarity ? "Nadirlik" : "Kategori";

    public static Sort Next(Sort s) => (Sort)(((int)s + 1) % 4);

    public static List<Entry> Apply(IEnumerable<Entry> all, string query, Sort sort) => Apply(all, query, sort, -1);

    /// <summary>category &lt; 0: hepsi; aksi halde yalniz o kategori (ItemCategory).</summary>
    public static List<Entry> Apply(IEnumerable<Entry> all, string query, Sort sort, int category)
    {
        string q = Fold(query);
        var list = new List<Entry>();
        foreach (Entry e in all)
            if (e.count > 0 && (category < 0 || e.category == category) && (q.Length == 0 || Fold(e.name).Contains(q))) list.Add(e);
        list.Sort((a, b) =>
        {
            int c;
            switch (sort)
            {
                case Sort.Name: c = 0; break;
                case Sort.Count: c = b.count.CompareTo(a.count); break;
                case Sort.Rarity: c = b.rarity.CompareTo(a.rarity); break;
                default: c = a.category.CompareTo(b.category); break;
            }
            return c != 0 ? c : string.CompareOrdinal(Fold(a.name), Fold(b.name));
        });
        return list;
    }

    /// <summary>Turkce harfleri katlar: I/ı/İ/i ayni, ş→s, ğ→g, ü→u, ö→o, ç→c; bosluk kirpilir.</summary>
    public static string Fold(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (char ch in s.Trim())
        {
            switch (ch)
            {
                case 'I': case 'ı': case 'İ': case 'i': sb.Append('i'); break;
                case 'Ş': case 'ş': sb.Append('s'); break;
                case 'Ğ': case 'ğ': sb.Append('g'); break;
                case 'Ü': case 'ü': sb.Append('u'); break;
                case 'Ö': case 'ö': sb.Append('o'); break;
                case 'Ç': case 'ç': sb.Append('c'); break;
                default: sb.Append(char.ToLowerInvariant(ch)); break;
            }
        }
        return sb.ToString();
    }
}
