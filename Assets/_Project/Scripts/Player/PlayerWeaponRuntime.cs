using UnityEngine;

public sealed class PlayerWeaponRuntime
{
    private readonly PlayerCombat owner;

    public PlayerWeaponRuntime(PlayerCombat owner)
    {
        this.owner = owner;
    }

    public int CurrentWeaponLevel
    {
        get
        {
            if (SaveManager.Instance == null || owner.currentWeapon == null)
                return 0;

            return SaveManager.Instance.data.GetWeaponLevel(WeaponKeyResolver.KeyOf(owner.currentWeapon));
        }
    }

    /// <summary>Eski uzmanlasma secimi; yalniz kayitta legacyOathId doluysa gecerli (seviyeye bagli degil).</summary>
    public string CurrentSpecializationId
    {
        get
        {
            if (SaveManager.Instance == null || owner.currentWeapon == null)
                return string.Empty;

            string weaponKey = WeaponKeyResolver.KeyOf(owner.currentWeapon);
            if (string.IsNullOrWhiteSpace(WeaponProgressionService.GetLegacyOathId(weaponKey)))
                return string.Empty;

            return SaveManager.Instance.data.GetWeaponSpecializationChoice(weaponKey);
        }
    }

    /// <summary>Donanimdaki silahin nadirligi (kayit yoksa seviyeden turetilir).</summary>
    public WeaponRarity CurrentWeaponRarity
    {
        get
        {
            return owner.currentWeapon == null
                ? WeaponRarity.Normal
                : WeaponProgressionService.GetWeaponRarity(owner.currentWeapon);
        }
    }

    /// <summary>Donanimdaki silahin secili yemin kimligi (Efsanevi'de secilir); yoksa bos.</summary>
    public string CurrentOathId
    {
        get
        {
            return owner.currentWeapon == null
                ? string.Empty
                : WeaponProgressionService.GetActiveOathId(owner.currentWeapon);
        }
    }

    public WeaponResolvedStats GetResolvedStats()
    {
        return WeaponUpgradeResolver.Resolve(owner.currentWeapon, CurrentWeaponLevel, CurrentSpecializationId);
    }

    public FinisherSO GetActiveFinisher()
    {
        return WeaponUpgradeResolver.ResolveFinisher(owner.currentWeapon, CurrentSpecializationId);
    }

    public WeaponSpecializationChoiceData GetSelectedSpecialization()
    {
        return WeaponUpgradeResolver.GetSelectedSpecialization(owner.currentWeapon, CurrentSpecializationId);
    }

    public void LoadEquippedWeapon()
    {
        if (SaveManager.Instance == null || owner.weaponDatabase == null)
            return;

        // K22: kayitta kimlik (eski kayitta ic ad; ikisi de cozulur).
        string savedKey = SaveManager.Instance.data.equippedWeaponName;
        if (string.IsNullOrEmpty(savedKey))
            return;

        WeaponSO found = owner.weaponDatabase.GetWeaponByKey(savedKey);
        if (found != null)
            EquipWeapon(found);
    }

    public void EquipWeapon(WeaponSO weapon)
    {
        if (weapon == null)
            return;

        owner.currentWeapon = weapon;

        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.data.equippedWeaponName = WeaponKeyResolver.KeyOf(weapon);
            SaveManager.Instance.Save();
        }

        owner.ResetComboState();
    }
}
