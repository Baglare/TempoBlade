// Unity/oyun tiplerinin en kucuk vekilleri. Degerler gercek tanimlardan okunarak ayni birakildi.
using UnityEngine;

// ScriptableObjects_Data/WeaponCombatDefinitions.cs
public enum WeaponType { Unknown, Sword, DualBlades, Greatsword, Spear, Katana, Scythe, DemonHand, WarHammer, DualSwords }

// Yalniz derleme icin bos vekiller (bu tipleri kullanan kod yollari calistirilmaz).
public class WeaponSO : ScriptableObject { public string weaponName; public string weaponId; public WeaponKitSO kit; public int GetUpgradeCost(int l) { return 0; } public float GetSuccessRate(int l) { return 1f; } }
public class EnemyBase : MonoBehaviour { }
public class RunManager : MonoBehaviour
{
    public static RunManager Instance;
    public InventoryState runInventory = new InventoryState();
    public RunResourceBankState GetRunResourceBank() { return null; }
    public void AddBankedResource(ProgressionResourceType t, int a) { }
}
public class EconomyManager : MonoBehaviour { public static EconomyManager Instance; public int runGold; }
public static class WeaponArchetypeDefaults { public static WeaponType ResolveWeaponType(WeaponSO w) { return WeaponType.Unknown; } }
// PulseTokenLibrarySO.Get Resources.Load (yerel cagri) kullanir; asset yokken kod varsayilanlari gecerlidir.
// restSteps degerleri gercek BuildDefault'tan: yalniz Aclik ve Sogukkanlilik = 1, digerleri 0.
public class PulseTokenLibrarySO
{
    public class Def { public string displayName = ""; public string description = ""; public string conflictDescription = ""; public string glyph = ""; public Color color = Color.white; public int restSteps; }
    public static Def Get(PulseTokenId id)
    {
        return new Def { restSteps = (id == PulseTokenId.Aclik || id == PulseTokenId.Sogukkanlilik) ? 1 : 0 };
    }
}
// Core/HeroForm.cs vekili (gercek dosya TempoManager/AxisProgressionManager'a kadar uzanir). Parse gercekle ayni mantik.
public enum TempoBladeForm { None, Human, Demon }
public static class HeroFormState
{
    public static void SyncFromSave() { }
    public static TempoBladeForm Parse(string value)
    {
        if (!string.IsNullOrEmpty(value) && System.Enum.TryParse(value, true, out TempoBladeForm p) && System.Enum.IsDefined(typeof(TempoBladeForm), p)) return p;
        return TempoBladeForm.None;
    }
}
