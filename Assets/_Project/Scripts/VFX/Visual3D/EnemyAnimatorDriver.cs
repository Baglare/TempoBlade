using UnityEngine;

/// <summary>
/// 3D dusman modelinin Animator'unu oynanis olaylarindan surer (HeroAnimatorDriver'in dusman karsiligi).
/// Kahramanin Hero.controller'i ile calisir (Humanoid, Sword And Shield klipleri):
/// - Speed: dusmanin 2D konum degisiminden (dusmanlar Rigidbody hizi yerine transform ile yuruyor).
/// - Attack: EnemyBase.OnAttackTelegraphed; klip hizi, darbe ani uyari bitisine (vurus anina) denk gelecek sekilde ayarlanir.
/// - Hit: hasar alinca; sersemleyince de (parry tepkisi).
/// - Dead: Die() calisinca.
/// Oynanisa dokunmaz; yalnizca gorunum.
/// </summary>
[DisallowMultipleComponent]
public class EnemyAnimatorDriver : MonoBehaviour
{
    public Animator animator;
    public EnemyBase enemy;

    [Tooltip("Bu hizda (birim/sn) kosu animasyonu tam oynar.")]
    public float runSpeedReference = 3.5f;
    [Tooltip("Saldiri klibinin normal hizdaki suresi (sn).")]
    public float attackClipSeconds = 0.9f;
    [Tooltip("Saldiri klibinde darbenin geldigi an (0-1).")]
    [Range(0.1f, 0.9f)] public float attackImpactNormalized = 0.45f;

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int AttackId = Animator.StringToHash("Attack");
    private static readonly int AttackIndexId = Animator.StringToHash("AttackIndex");
    private static readonly int AttackSpeedId = Animator.StringToHash("AttackSpeed");
    private static readonly int HitId = Animator.StringToHash("Hit");
    private static readonly int DeadId = Animator.StringToHash("Dead");

    private Vector3 lastPos;
    private int attackIndex;
    private bool subscribed;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (enemy == null) enemy = GetComponentInParent<EnemyBase>();
    }

    private void OnEnable()
    {
        if (enemy == null || subscribed) return;
        enemy.OnAttackTelegraphed += HandleAttack;
        enemy.OnDamageTaken += HandleDamage;
        enemy.OnStunned += HandleStun;
        BladeClash.OnClash += HandleClash;
        subscribed = true;
        lastPos = enemy.transform.position;
    }

    private void OnDisable()
    {
        if (enemy == null || !subscribed) return;
        enemy.OnAttackTelegraphed -= HandleAttack;
        enemy.OnDamageTaken -= HandleDamage;
        enemy.OnStunned -= HandleStun;
        BladeClash.OnClash -= HandleClash;
        subscribed = false;
    }

    private void Update()
    {
        if (animator == null || enemy == null) return;

        Vector3 p = enemy.transform.position;
        float speed = Time.deltaTime > 0f ? ((Vector2)(p - lastPos)).magnitude / Time.deltaTime : 0f;
        lastPos = p;
        animator.SetFloat(SpeedId, Mathf.Clamp01(speed / Mathf.Max(0.01f, runSpeedReference)), 0.1f, Time.deltaTime);
        animator.SetBool(DeadId, enemy.IsDying);
    }

    private void HandleAttack(float secondsUntilHit)
    {
        if (animator == null) return;
        // Darbe anina (klipte attackImpactNormalized) uyari bitisinde varmak icin hiz.
        float impactAtNormalSpeed = attackClipSeconds * attackImpactNormalized;
        float speed = impactAtNormalSpeed / Mathf.Max(0.05f, secondsUntilHit);
        animator.SetFloat(AttackSpeedId, Mathf.Clamp(speed, 0.5f, 3f));
        attackIndex = attackIndex % 3 + 1;
        animator.SetInteger(AttackIndexId, attackIndex);
        animator.SetTrigger(AttackId);
    }

    private void HandleDamage(float amount)
    {
        if (animator == null || enemy.IsDying) return;
        animator.SetTrigger(HitId);
    }

    private void HandleClash(GameObject player, EnemyBase target, Vector2 point)
    {
        if (animator == null || target != enemy) return;
        // Saldiri yarida kesildi: saldiri tetigini birak, sarsilma oyna (Hit tetigi stun'dan da gelir; bir kez yeter).
        animator.ResetTrigger(AttackId);
    }

    private void HandleStun(float duration)
    {
        if (animator == null || enemy.IsDying) return;
        animator.SetTrigger(HitId);
    }
}
