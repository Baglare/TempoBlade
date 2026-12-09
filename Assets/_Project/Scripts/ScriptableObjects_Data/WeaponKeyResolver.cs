using System;
using System.Collections.Generic;

/// <summary>
/// K22: silah kayit anahtari cozumleyici (saf C#; UnityEngine yok). Kalici kayit silahi WeaponIds kimligiyle tutar
/// (SaveData v4). Eski kayitlar ve eski cagiranlar silahi WeaponSO.weaponName (ic ad) ya da tarihi bir adla anar; burada
/// tek yerden kimlige cevrilir.
///
/// Kurallar:
///  - Bilinen kimlik kendisine, bilinen eski ad/alias kimligine cozulur (sabit tablo; kanitli kaynaklar: silah assetlerindeki
///    weaponName degerleri ve SaveMigrations'daki tarihi gocler).
///  - Bilinmeyen anahtar OLDUGU GIBI doner (silinmez, uydurulmaz): ileride eklenecek ya da modlu silahlarin kaydi bozulmaz.
///  - Gorunen ad (WeaponSO.displayNameTr) hicbir zaman anahtar degildir: degismesi kaydi etkilemez.
///  - Calisma aninda WeaponSO'dan gelen (weaponName -> weaponId) ciftleri kaydedilir (KeyOf/Register); boylece tabloda
///    olmayan yeni bir silah da ic adla sorulunca kimligine cozulur. Sabit tablo calisma aninda ezilmez.
/// </summary>
public static class WeaponKeyResolver
{
    /// <summary>Kimlik -> bilinen eski kayit anahtarlari (tarih sirasiyla). Silah assetinin weaponName'i ilk sirada.</summary>
    private static readonly string[][] KnownAliases =
    {
        new[] { WeaponIds.YetimCelik, "Starting Weapon" },
        new[] { WeaponIds.Igne, "Combo Dagger" },
        new[] { WeaponIds.FayHatti, "Fay Hattı" },
        new[] { WeaponIds.KirikAkor, "Kırık Akor" },
        new[] { WeaponIds.IkizKiymik, "İkiz Kıymık" },
        // v2 -> v3: kaldirilan deneme silahi "Test Weapon" Dikilitas'a tasindi (SaveMigrations.RetiredGreatsword).
        new[] { WeaponIds.Dikilitas, "Dikilitaş", "Test Weapon" },
        new[] { WeaponIds.SonCinlama, "Son Çınlama" },
        new[] { WeaponIds.OndenGiden, "Önden Giden" },
        new[] { WeaponIds.KalanIplik, "Kalan İplik" },
        new[] { WeaponIds.CokenYildiz, "Çöken Yıldız" },
        new[] { WeaponIds.BirbiriniArayan, "Birbirini Arayan" },
        new[] { WeaponIds.DogumPencesi, "Doğum Pençesi" },
        new[] { WeaponIds.AnneninKiliciAlinan, "Annenin Kilici (Alinan)" },
        new[] { WeaponIds.AnneninKiliciVerilen, "Annenin Kilici (Verilen)" },
        new[] { WeaponIds.BabaninBoynuzuAlinan, "Babanin Boynuzu (Alinan)" },
        new[] { WeaponIds.BabaninBoynuzuVerilen, "Babanin Boynuzu (Verilen)" },
    };

    private static readonly Dictionary<string, string> Fixed = BuildFixed();
    private static readonly Dictionary<string, string> Registered = new Dictionary<string, string>(StringComparer.Ordinal);

    private static Dictionary<string, string> BuildFixed()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string[] row in KnownAliases)
            foreach (string key in row)
                map[key] = row[0];
        return map;
    }

    /// <summary>Sabit tablodaki kimlik mi (WeaponIds.All).</summary>
    public static bool IsKnownId(string key)
    {
        return !string.IsNullOrEmpty(key) && Fixed.TryGetValue(key, out string id) && id == key;
    }

    /// <summary>Anahtar bilinen bir silaha cozuluyor mu (kimlik, eski ad, alias ya da calisma aninda kaydedilen ad).</summary>
    public static bool TryResolve(string key, out string weaponId)
    {
        weaponId = null;
        if (string.IsNullOrEmpty(key)) return false;
        if (Fixed.TryGetValue(key, out weaponId)) return true;
        return Registered.TryGetValue(key, out weaponId);
    }

    /// <summary>Kayit anahtari: bilinen silahsa kimligi, bilinmeyense anahtarin kendisi; bos/null icin bos metin.</summary>
    public static string Resolve(string key)
    {
        if (string.IsNullOrEmpty(key)) return string.Empty;
        return TryResolve(key, out string id) ? id : key;
    }

    /// <summary>Iki anahtar ayni silahi mi gosteriyor (bos anahtar hicbir seyle eslesmez).</summary>
    public static bool SameWeapon(string a, string b)
    {
        string ra = Resolve(a);
        return ra.Length > 0 && string.Equals(ra, Resolve(b), StringComparison.Ordinal);
    }

    /// <summary>
    /// Silahin kayit anahtari: weaponId doluysa o (ve ic ad kimlige kaydedilir), yoksa ic adin cozumu.
    /// </summary>
    public static string KeyOf(string weaponId, string weaponName)
    {
        if (!string.IsNullOrEmpty(weaponId))
        {
            Register(weaponId, weaponName);
            return weaponId;
        }
        return Resolve(weaponName);
    }

    /// <summary>WeaponSO'nun kayit anahtari (null icin bos metin).</summary>
    public static string KeyOf(WeaponSO weapon)
    {
        return weapon == null ? string.Empty : KeyOf(weapon.weaponId, weapon.weaponName);
    }

    /// <summary>
    /// Calisma aninda (ic ad -> kimlik) eslemesi. Sabit tablodaki bir anahtar baska kimlige yeniden baglanamaz; bossa yok sayilir.
    /// Donus: esleme gecerli mi (zaten ayniysa da true).
    /// </summary>
    public static bool Register(string weaponId, string weaponName)
    {
        if (string.IsNullOrEmpty(weaponId)) return false;
        // Once butun ret kosullari, sonra yazma: reddedilen kayit tabloda iz birakmaz.
        if (Registered.TryGetValue(weaponId, out string idOwner) && idOwner != weaponId) return false; // kimlik, baska silahin adi olarak kayitli
        bool hasName = !string.IsNullOrEmpty(weaponName) && weaponName != weaponId;
        if (hasName && Fixed.TryGetValue(weaponName, out string fixedId)) return fixedId == weaponId;
        if (hasName && Registered.TryGetValue(weaponName, out string known) && known != weaponId) return false; // ilk kayit kazanir
        if (!Fixed.ContainsKey(weaponId)) Registered[weaponId] = weaponId;
        if (hasName) Registered[weaponName] = weaponId;
        return true;
    }

    /// <summary>Kimligin sabit tablodaki eski adlari (kimligin kendisi haric); bilinmeyen kimlik icin bos.</summary>
    public static List<string> AliasesOf(string weaponId)
    {
        var result = new List<string>();
        foreach (string[] row in KnownAliases)
        {
            if (row[0] != weaponId) continue;
            for (int i = 1; i < row.Length; i++) result.Add(row[i]);
        }
        return result;
    }
}
