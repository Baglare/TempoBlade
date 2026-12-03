using UnityEngine;

/// <summary>
/// Yuruyusu ve Dash'i durduran ama mermiyi ve nisan cizgisini durdurmayan sabit engel (zemindeki yarik gibi bir bosluk).
/// Projectile ve BossProjectile bu carpistiriciyi engel saymaz; EnemyLineOfSightUtility.HasLineOfSight (mermi nisani)
/// icinden bakar. Yakin dovus gorusu (HasSolidLineOfSight), yuruyus yoklamasi ve konum temizligi icin engel olarak kalir.
/// </summary>
[DisallowMultipleComponent]
public class ProjectilePassThrough : MonoBehaviour
{
    public static bool Lets(Collider2D col) => col != null && col.GetComponent<ProjectilePassThrough>() != null;
}
