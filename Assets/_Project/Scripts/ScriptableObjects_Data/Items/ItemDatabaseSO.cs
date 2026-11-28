using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Esya veritabani. Resources/"ItemDatabase" altindan yuklenir ve onbellege alinir; asset hic olmayabilir:
/// o durumda (ya da asset bir esyayi icermiyorsa) ItemCatalogDefaults kod varsayilanlari kullanilir.
/// </summary>
[CreateAssetMenu(fileName = "ItemDatabase", menuName = "TempoBlade/Item Database")]
public class ItemDatabaseSO : ScriptableObject
{
    public const string ResourcePath = "ItemDatabase";

    public List<ItemSO> items = new List<ItemSO>();

    private static ItemDatabaseSO cached;
    private static bool loadAttempted;
    private static Dictionary<string, ItemSO> lookup;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cached = null;
        loadAttempted = false;
        lookup = null;
    }

    /// <summary>Yuklenmis veritabani asseti; yoksa null.</summary>
    public static ItemDatabaseSO Instance
    {
        get
        {
            if (!loadAttempted || (cached == null && !Application.isPlaying))
            {
                cached = Resources.Load<ItemDatabaseSO>(ResourcePath);
                loadAttempted = true;
                lookup = null;
            }
            return cached;
        }
    }

    /// <summary>Asset icindeki esya (yoksa null). Kod varsayilanlari icin GetInfo kullan.</summary>
    public static ItemSO Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        ItemDatabaseSO db = Instance;
        if (db == null || db.items == null) return null;

        if (lookup == null)
        {
            lookup = new Dictionary<string, ItemSO>();
            for (int i = 0; i < db.items.Count; i++)
            {
                ItemSO so = db.items[i];
                if (so != null && !string.IsNullOrEmpty(so.itemId))
                    lookup[so.itemId] = so;
            }
        }

        lookup.TryGetValue(id, out ItemSO found);
        return found;
    }

    /// <summary>Esya verisi: once asset, sonra kod varsayilani, o da yoksa kimligi ad olarak kullanan genel bir kayit. Hic null donmez.</summary>
    public static ItemInfo GetInfo(string id)
    {
        ItemSO so = Find(id);
        if (so != null)
            return FromSO(so);

        if (ItemCatalogDefaults.TryGet(id, out ItemInfo info))
            return info;

        return new ItemInfo
        {
            itemId = id ?? string.Empty,
            displayName = string.IsNullOrEmpty(id) ? "?" : id,
            description = string.Empty,
            category = ItemCategory.GenelMalzeme,
            rarity = ItemRarity.Normal,
            isUnique = false,
            sellable = false,
            buyPrice = 0,
            sellPrice = 0,
            relatedWeaponType = WeaponType.Unknown,
            unlocksTokenId = string.Empty
        };
    }

    /// <summary>Bilinen butun esyalar: kod varsayilanlari, asset'te ayni kimlikli olanlar asset verisiyle degistirilmis; asset'e ozel esyalar sonda.</summary>
    public static IEnumerable<ItemInfo> AllKnown()
    {
        HashSet<string> seen = new HashSet<string>();
        IReadOnlyList<ItemInfo> defaults = ItemCatalogDefaults.All;
        for (int i = 0; i < defaults.Count; i++)
        {
            seen.Add(defaults[i].itemId);
            yield return GetInfo(defaults[i].itemId);
        }

        ItemDatabaseSO db = Instance;
        if (db == null || db.items == null) yield break;
        for (int i = 0; i < db.items.Count; i++)
        {
            ItemSO so = db.items[i];
            if (so == null || string.IsNullOrEmpty(so.itemId) || !seen.Add(so.itemId)) continue;
            yield return FromSO(so);
        }
    }

    private static ItemInfo FromSO(ItemSO so)
    {
        return new ItemInfo
        {
            itemId = so.itemId,
            displayName = string.IsNullOrEmpty(so.displayName) ? so.itemId : so.displayName,
            description = so.description,
            category = so.category,
            rarity = so.rarity,
            isUnique = so.isUnique,
            sellable = so.sellable,
            buyPrice = so.buyPrice,
            sellPrice = so.sellPrice,
            relatedWeaponType = so.relatedWeaponType,
            unlocksTokenId = so.unlocksTokenId ?? string.Empty
        };
    }
}
