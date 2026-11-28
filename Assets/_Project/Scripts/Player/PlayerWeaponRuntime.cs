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

            return SaveManager.Instance.data.GetWeaponLevel(owner.currentWeapon.weaponName);
        }
    }

    /// <summary>Eski uzmanlasma secimi; yalniz kayitta legacyOathId doluysa gecerli (seviyeye bagli degil).</summary>
    public string CurrentSpecializationId
    {
        get
        {
            if (SaveManager.Instance == null || owner.currentWeapon == null)
                return string.Empty;

            string weaponName = owner.currentWeapon.weaponName;
            if (string.IsNullOrWhiteSpace(WeaponProgressionService.GetLegacyOathId(weaponName)))
                return string.Empty;

            return SaveManager.Instance.data.GetWeaponSpecializationChoice(weaponName);
        }
    }

    /// <summary>Donanimdaki silahin nadirligi (kayit yoksa seviyeden turetilir).</summary>
    public WeaponRarity CurrentWeaponRarity
    {
        get
        {
            return owner.currentWeapon == null
                ? WeaponRarity.Normal
                : WeaponProgressionService.GetWeaponRarity(owner.currentWeapon.weaponName);
        }
    }

    /// <summary>Donanimdaki silahin secili yemin kimligi (Efsanevi'de secilir); yoksa bos.</summary>
    public string CurrentOathId
    {
        get
        {
            return owner.currentWeapon == null
                ? string.Empty
                : WeaponProgressionService.GetOathId(owner.currentWeapon.weaponName);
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

        string savedName = SaveManager.Instance.data.equippedWeaponName;
        if (string.IsNullOrEmpty(savedName))
            return;

        WeaponSO found = owner.weaponDatabase.GetWeaponByName(savedName);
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
            SaveManager.Instance.data.equippedWeaponName = weapon.weaponName;
            SaveManager.Instance.Save();
        }

        owner.ResetComboState();
    }

    public string BuildDebugSummary(PlayerFinisherController finisherController)
    {
        WeaponResolvedStats stats = GetResolvedStats();
        FinisherSO finisher = GetActiveFinisher();
        string reason = string.Empty;
        bool finisherReady = finisherController != null && finisherController.IsFinisherAvailable(out reason);

        string debug = "\n\n<b>--- Weapon Debug ---</b>";
        debug += "\nType: " + stats.weaponTypeLabel;
        debug += "\nUpgrade: +" + CurrentWeaponLevel;
        debug += "\nStability: x" + stats.stabilityDamageMultiplier.ToString("F2");
        debug += "\nNadirlik: " + stats.milestoneLabel;
        debug += "\nYemin: " + (string.IsNullOrEmpty(CurrentOathId) ? "Yok" : CurrentOathId);
        debug += "\nSpecialization: " + (string.IsNullOrWhiteSpace(stats.specializationName) ? "Yok" : stats.specializationName);
        debug += "\nFinisher: " + (finisher != null ? finisher.displayName : "Eksik");
        debug += "\nFinisher Ready: " + (finisherReady ? "Evet" : "Hayir");

        if (!finisherReady && !string.IsNullOrWhiteSpace(reason))
            debug += "\nFinisher Block: " + reason;

        return debug;
    }
}
