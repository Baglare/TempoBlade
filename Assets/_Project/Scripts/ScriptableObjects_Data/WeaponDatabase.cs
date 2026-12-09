using UnityEngine;

/// <summary>
/// Oyundaki tum silahlarin merkezi veritabani.
/// Tek bir SO asset olusturup tum silahlari buraya eklersin.
/// StatsPanel, BlacksmithUI, ShopUI, PlayerCombat gibi scriptler
/// bu asset'i referans alarak tek kaynaktan silah listesine erisir.
///
/// Kullanim:
/// 1. Project panelinde sag tikla > Create > TempoBlade > Weapon Database
/// 2. Tum WeaponSO'lari "weapons" dizisine surekle
/// 3. Bu asset'i ihtiyac duyan scriptlere surekle (tek bir kez)
/// </summary>
[CreateAssetMenu(fileName = "WeaponDatabase", menuName = "TempoBlade/Weapon Database")]
public class WeaponDatabase : ScriptableObject
{
    [Tooltip("Oyundaki tum silahlar (baslangic silahi dahil)")]
    public WeaponSO[] weapons;

    /// <summary>
    /// Silah adina gore WeaponSO bulur; ad eslesmezse kayit anahtari (kimlik ya da eski ad, K22) olarak dener. Yoksa null.
    /// </summary>
    public WeaponSO GetWeaponByName(string weaponName)
    {
        if (weapons == null) return null;
        foreach (var wpn in weapons)
        {
            if (wpn != null && wpn.weaponName == weaponName)
                return wpn;
        }
        return GetWeaponByKey(weaponName);
    }

    /// <summary>K22: kayit anahtarina (weaponId; eski kayitta ic ad ya da tarihi ad) gore WeaponSO. Yoksa null.</summary>
    public WeaponSO GetWeaponByKey(string key)
    {
        if (weapons == null || string.IsNullOrEmpty(key)) return null;
        // Once kaydet, sonra coz: OnEnable'dan sonra eklenen (tabloda olmayan) silah ilk soruda da bulunur.
        foreach (var wpn in weapons)
            if (wpn != null) WeaponKeyResolver.KeyOf(wpn);
        string id = WeaponKeyResolver.Resolve(key);
        foreach (var wpn in weapons)
        {
            if (wpn != null && WeaponKeyResolver.KeyOf(wpn) == id)
                return wpn;
        }
        return null;
    }

    private void OnEnable()
    {
        // Tabloda olmayan (yeni) silahlar da ic adla sorulunca kimligine cozulsun (WeaponKeyResolver.Register).
        if (weapons == null) return;
        foreach (var wpn in weapons)
            if (wpn != null) WeaponKeyResolver.KeyOf(wpn);
    }
}
