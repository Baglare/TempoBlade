using UnityEngine;

/// <summary>
/// Agir vurusta dusmanin gercek (oynanis) itilmesi: kisa surede birkac on santim geri kayar, duvarda durur.
/// Hafif vuruslarda kullanilmaz; onlarda yalniz model sallanir (HitRecoil). Boss ve mini boss itilmez.
/// Bilesen ilk itmede dusmana eklenir; olmus dusmanda calismaz.
/// </summary>
[DisallowMultipleComponent]
public class EnemyKnockback : MonoBehaviour
{
    private const float Skin = 0.05f;
    private static readonly RaycastHit2D[] castBuffer = new RaycastHit2D[8];

    private EnemyBase enemy;
    private Rigidbody2D body;
    private Vector2 direction;
    private float remainingDistance;
    private float speed;

    public static void Push(EnemyBase target, Vector2 pushDirection, float distance, float seconds = 0.09f)
    {
        if (target == null || target.IsDying || distance <= 0.01f || pushDirection.sqrMagnitude < 0.0001f) return;
        EnemyCombatClass combatClass = target.CombatClass;
        if (combatClass == EnemyCombatClass.Boss || combatClass == EnemyCombatClass.MiniBoss) return;

        var knockback = target.GetComponent<EnemyKnockback>();
        if (knockback == null)
        {
            knockback = target.gameObject.AddComponent<EnemyKnockback>();
            knockback.enemy = target;
            knockback.body = target.GetComponent<Rigidbody2D>();
        }

        knockback.direction = pushDirection.normalized;
        knockback.remainingDistance = Mathf.Max(knockback.remainingDistance, distance);
        knockback.speed = distance / Mathf.Max(0.02f, seconds);
    }

    private void FixedUpdate()
    {
        if (remainingDistance <= 0f) return;
        if (enemy == null || enemy.IsDying)
        {
            remainingDistance = 0f;
            return;
        }

        float step = Mathf.Min(remainingDistance, speed * Time.fixedDeltaTime);
        if (body != null)
        {
            // Duvar ve engel: govdeyi ileri dogru yoklayip izin verilen kadar ilerle.
            var filter = new ContactFilter2D { useTriggers = false };
            int hits = body.Cast(direction, filter, castBuffer, step + Skin);
            for (int i = 0; i < hits; i++)
            {
                Collider2D other = castBuffer[i].collider;
                if (other == null || other.GetComponentInParent<EnemyBase>() != null) continue; // dusmanlar birbirini durdurmaz
                if (other.CompareTag("Player")) continue;
                step = Mathf.Min(step, Mathf.Max(0f, castBuffer[i].distance - Skin));
            }
        }

        if (step > 0.0001f)
            transform.position += (Vector3)(direction * step);

        remainingDistance -= Mathf.Max(step, speed * Time.fixedDeltaTime * 0.5f);
    }
}
