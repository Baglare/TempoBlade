using UnityEngine;

/// <summary>
/// Kahramanin 3D Animator'unu 2D oynanis durumlarindan surer (oynanis kodu animasyona bagli degil).
/// Parametreler (HeroAnimatorSetup menusu ayni adlarla kurar):
///   float Speed, int AttackIndex, float AttackSpeed, trigger Attack/Parry/Dodge/Hit/IdleVariant, int IdleVariantIndex, bool Dead.
/// </summary>
public class HeroAnimatorDriver : MonoBehaviour
{
    public Animator animator;
    public PlayerController controller;
    public PlayerCombat combat;
    public ParrySystem parry;
    public Rigidbody2D body;

    [Tooltip("Bu hizda (oyun birimi/sn) kosu animasyonu tam oynar.")]
    public float runSpeedReference = 6f;
    [Tooltip("Saldiri klibinin varsayilan suresi (sn); oyundaki saldiri suresine gore hizlandirilir.")]
    public float attackClipSeconds = 0.9f;
    [Tooltip("Bekleme varyasyonu araligi (sn).")]
    public Vector2 idleVariantInterval = new Vector2(6f, 11f);

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int AttackId = Animator.StringToHash("Attack");
    private static readonly int AttackIndexId = Animator.StringToHash("AttackIndex");
    private static readonly int AttackSpeedId = Animator.StringToHash("AttackSpeed");
    private static readonly int ParryId = Animator.StringToHash("Parry");
    private static readonly int DodgeId = Animator.StringToHash("Dodge");
    private static readonly int HitId = Animator.StringToHash("Hit");
    private static readonly int DeadId = Animator.StringToHash("Dead");
    private static readonly int IdleVariantId = Animator.StringToHash("IdleVariant");
    private static readonly int IdleVariantIndexId = Animator.StringToHash("IdleVariantIndex");

    private int comboStep;
    private int attackCount;
    private float lastHealth = -1f;
    private float nextIdleVariant;

    private void Awake()
    {
        Transform root = transform.root;
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (controller == null) controller = root.GetComponentInChildren<PlayerController>(true);
        if (combat == null) combat = root.GetComponentInChildren<PlayerCombat>(true);
        if (parry == null) parry = root.GetComponentInChildren<ParrySystem>(true);
        if (body == null) body = root.GetComponentInChildren<Rigidbody2D>(true);
        ScheduleIdleVariant();
    }

    private void OnEnable()
    {
        if (combat != null)
        {
            combat.OnAttackStarted += HandleAttack;
            combat.OnComboChanged += HandleCombo;
            combat.OnHealthChanged += HandleHealth;
        }
        if (parry != null) parry.OnParryStarted += HandleParry;
        if (controller != null) controller.OnDodgeStarted += HandleDodge;
        BladeClash.OnClash += HandleClash;
    }

    private void OnDisable()
    {
        if (combat != null)
        {
            combat.OnAttackStarted -= HandleAttack;
            combat.OnComboChanged -= HandleCombo;
            combat.OnHealthChanged -= HandleHealth;
        }
        if (parry != null) parry.OnParryStarted -= HandleParry;
        if (controller != null) controller.OnDodgeStarted -= HandleDodge;
        BladeClash.OnClash -= HandleClash;
    }

    /// <summary>Kilic carpismasi: saldiri yarida kesilir, kahraman bloklama (parry) pozuyla geri seker.</summary>
    private void HandleClash(GameObject player, EnemyBase enemy, Vector2 point)
    {
        if (animator == null || player == null || combat == null || player != combat.gameObject) return;
        animator.ResetTrigger(AttackId);
        animator.SetTrigger(ParryId);
    }

    private void Update()
    {
        if (animator == null) return;

        float speed = body != null ? body.linearVelocity.magnitude : 0f;
        animator.SetFloat(SpeedId, Mathf.Clamp01(speed / Mathf.Max(0.01f, runSpeedReference)), 0.08f, Time.deltaTime);
        animator.SetBool(DeadId, combat != null && combat.IsDead);

        if (speed < 0.05f && Time.time >= nextIdleVariant)
        {
            animator.SetInteger(IdleVariantIndexId, Random.Range(0, 2));
            animator.SetTrigger(IdleVariantId);
            ScheduleIdleVariant();
        }
        else if (speed >= 0.05f)
        {
            ScheduleIdleVariant();
        }
    }

    private void ScheduleIdleVariant()
    {
        nextIdleVariant = Time.time + Random.Range(idleVariantInterval.x, idleVariantInterval.y);
    }

    private void HandleCombo(int current, int total)
    {
        comboStep = Mathf.Max(0, current - 1);
    }

    private void HandleAttack(PlayerAttackFeedbackData data)
    {
        if (animator == null) return;
        int index = comboStep > 0 ? comboStep % 3 : attackCount % 2; // kombo yoksa 1 ve 2 sirayla
        attackCount++;
        float wanted = Mathf.Max(0.12f, data.duration);
        animator.SetFloat(AttackSpeedId, Mathf.Clamp(attackClipSeconds / wanted, 0.75f, 4f));
        animator.SetInteger(AttackIndexId, index);
        animator.SetTrigger(AttackId);
        ScheduleIdleVariant();
    }

    private void HandleParry(Vector2 direction)
    {
        if (animator != null) animator.SetTrigger(ParryId);
    }

    private void HandleDodge(Vector2 direction)
    {
        if (animator != null) animator.SetTrigger(DodgeId);
    }

    private void HandleHealth(float current, float max)
    {
        if (animator != null && lastHealth >= 0f && current < lastHealth && current > 0f)
            animator.SetTrigger(HitId);
        lastHealth = current;
    }
}
