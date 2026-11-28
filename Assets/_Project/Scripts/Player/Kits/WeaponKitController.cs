using UnityEngine;

/// <summary>
/// Silah kiti denetleyicisi (oyuncuda tek). Su an bos kabuk: davranis kit paketinde (WeaponKitSO verisi + nadirlik katmanlari)
/// doldurulur. PlayerCombat.Start bunu yaratir.
/// </summary>
public class WeaponKitController : MonoBehaviour
{
    public static WeaponKitController EnsureFor(GameObject player)
    {
        if (player == null) return null;
        var controller = player.GetComponent<WeaponKitController>();
        if (controller == null) controller = player.AddComponent<WeaponKitController>();
        return controller;
    }
}
