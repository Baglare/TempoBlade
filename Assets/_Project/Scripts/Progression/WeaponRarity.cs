/// <summary>
/// Silah nadirligi. Kayitta ADIYLA saklanir (WeaponProgressionEntry.rarity); sayisal degerler sahne/asset icin sabittir,
/// yeni degerler yalniz sona eklenir.
/// </summary>
public enum WeaponRarity
{
    Normal = 0,
    Nadir = 1,
    Destansi = 2,
    Efsanevi = 3,
    Mitik = 4
}

/// <summary>Nadirlik kurallari (saf C#, UnityEngine yok).</summary>
public static class WeaponRarityRules
{
    /// <summary>Silahin ulasabilecegi en yuksek yukseltme seviyesi (WeaponSO.MaxUpgradeLevel ile ayni).</summary>
    public const int MaxLevel = 15;

    /// <summary>Bu nadirlikte yukseltilebilecek en yuksek seviye: 2 / 5 / 8 / 11 / 15.</summary>
    public static int GetLevelCap(WeaponRarity rarity)
    {
        switch (rarity)
        {
            case WeaponRarity.Nadir: return 5;
            case WeaponRarity.Destansi: return 8;
            case WeaponRarity.Efsanevi: return 11;
            case WeaponRarity.Mitik: return 15;
            default: return 2;
        }
    }

    /// <summary>Bu nadirlige yeni gecmis bir silahin seviyesinin altina inemeyecegi taban: 0 / 2 / 5 / 8 / 11.</summary>
    public static int GetLevelFloor(WeaponRarity rarity)
    {
        switch (rarity)
        {
            case WeaponRarity.Nadir: return 2;
            case WeaponRarity.Destansi: return 5;
            case WeaponRarity.Efsanevi: return 8;
            case WeaponRarity.Mitik: return 11;
            default: return 0;
        }
    }

    /// <summary>Eski (nadirliksiz) kayitlarda seviyeden nadirlik: 0-2 Normal, 3-5 Nadir, 6-8 Destansi, 9-11 Efsanevi, 12+ Mitik.</summary>
    public static WeaponRarity FromLegacyLevel(int level)
    {
        if (level >= 12) return WeaponRarity.Mitik;
        if (level >= 9) return WeaponRarity.Efsanevi;
        if (level >= 6) return WeaponRarity.Destansi;
        if (level >= 3) return WeaponRarity.Nadir;
        return WeaponRarity.Normal;
    }

    /// <summary>Kayit anahtarindan nadirlik. Bos ya da bilinmeyen deger Normal sayilir.</summary>
    public static WeaponRarity Parse(string key)
    {
        if (string.IsNullOrEmpty(key)) return WeaponRarity.Normal;
        switch (key.Trim())
        {
            case "Nadir": return WeaponRarity.Nadir;
            case "Destansi": return WeaponRarity.Destansi;
            case "Efsanevi": return WeaponRarity.Efsanevi;
            case "Mitik": return WeaponRarity.Mitik;
            default: return WeaponRarity.Normal;
        }
    }

    /// <summary>Kayit anahtari (enum adi).</summary>
    public static string ToKey(WeaponRarity rarity)
    {
        switch (rarity)
        {
            case WeaponRarity.Nadir: return "Nadir";
            case WeaponRarity.Destansi: return "Destansi";
            case WeaponRarity.Efsanevi: return "Efsanevi";
            case WeaponRarity.Mitik: return "Mitik";
            default: return "Normal";
        }
    }

    public static string GetDisplayName(WeaponRarity rarity)
    {
        switch (rarity)
        {
            case WeaponRarity.Nadir: return "Nadir";
            case WeaponRarity.Destansi: return "Destansı";
            case WeaponRarity.Efsanevi: return "Efsanevi";
            case WeaponRarity.Mitik: return "Mitik";
            default: return "Normal";
        }
    }

    /// <summary>Nadirligin silaha kattigi katman: Celik, Akort, Ses, Yemin, Aclik.</summary>
    public static string GetLayerName(WeaponRarity rarity)
    {
        switch (rarity)
        {
            case WeaponRarity.Nadir: return "Akort";
            case WeaponRarity.Destansi: return "Ses";
            case WeaponRarity.Efsanevi: return "Yemin";
            case WeaponRarity.Mitik: return "Açlık";
            default: return "Çelik";
        }
    }

    /// <summary>Bir sonraki nadirlik; Mitik'te yine Mitik.</summary>
    public static WeaponRarity Next(WeaponRarity rarity)
    {
        switch (rarity)
        {
            case WeaponRarity.Normal: return WeaponRarity.Nadir;
            case WeaponRarity.Nadir: return WeaponRarity.Destansi;
            case WeaponRarity.Destansi: return WeaponRarity.Efsanevi;
            default: return WeaponRarity.Mitik;
        }
    }
}
