/// <summary>Bir kalibin tamamlanan vurusa kattigi "vurgu" (accent).</summary>
[System.Serializable]
public class ComboAccent
{
    public float damageMultiplier = 1.5f;
    public float stabilityMultiplier = 1f;
    public float rangeBonus = 0f;
    public AttackMotion motion = AttackMotion.Auto;
    public bool breaksGuard = false;
    public float tempoGain = 0f;
}

/// <summary>Kalip: 2-4 notalik dizi; son nota her zaman Vurus.</summary>
[System.Serializable]
public class ComboPattern
{
    public string id;
    public string displayName;
    public ComboNote[] notes;
    public int requiredWeaponLevel;
    /// <summary>Kalibin acilmasi icin silahin en az bu nadirlikte olmasi gerekir (varsayilan Normal = sinir yok).</summary>
    public WeaponRarity requiredRarity = WeaponRarity.Normal;
    public ComboAccent accent = new ComboAccent();
}
