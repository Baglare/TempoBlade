using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 3D dusman modelinin Animator'unu oynanis olaylarindan surer (HeroAnimatorDriver'in dusman karsiligi).
/// Kahramanin Hero.controller'i ile calisir (Humanoid, Sword And Shield klipleri):
/// - Speed: dusmanin 2D konum degisiminden (yumusatilmis). Referans dusuk tutulur: yavas ilerleyen dusmanlar
///   (kalkanli Warden) de yuruyor gorunsun, "kayma" olmasin.
/// - Attack: EnemyBase.OnAttackTelegraphed; klip hizi darbe ani uyari bitisine denk gelecek sekilde ayarlanir.
///   Uyarisi olmayan saldirilar (atis, buyu, kiymik firlatma) EmitCombatAction'dan normal hizda saldiri oynatir.
/// - Dash: atilma (Dodge) animasyonu + camgobegi hiz izi; Dasher/Assassin ne yaptigi okunur olsun.
/// - Hit: hasar/sendeleme. Dead: Die().
/// - Gorunurluk (Assassin): yari gorunmezken model yari saydam, titreyen bir golge silueti olur; gozler parlak kalir.
/// Oynanisa dokunmaz; yalnizca gorunum.
/// </summary>
[DisallowMultipleComponent]
public class EnemyAnimatorDriver : MonoBehaviour
{
    public Animator animator;
    public EnemyBase enemy;

    [Tooltip("Bu hizda (birim/sn) kosu animasyonu tam oynar. Dusuk tutuldu: yavas yuruyen dusmanlar kaymasin.")]
    public float runSpeedReference = 1.6f;
    [Tooltip("Saldiri klibinin normal hizdaki suresi (sn).")]
    public float attackClipSeconds = 0.9f;
    [Tooltip("Saldiri klibinde darbenin geldigi an (0-1).")]
    [Range(0.1f, 0.9f)] public float attackImpactNormalized = 0.45f;
    [Tooltip("Uyarisiz saldirilarda (atis/buyu) saldiri klibinin hizi.")]
    public float untelegraphedAttackSpeed = 1.3f;

    [Header("Gorunurluk (yari gorunmez dusman)")]
    [Tooltip("Gorunurluk bunun altina dusunce model golge siluetine doner.")]
    public float hideBelowAlpha = 0.5f;
    public Color shadeColor = new Color(0.55f, 0.36f, 0.96f, 0.16f);

    [Header("Atilma izi")]
    public Color dashTrailColor = new Color(0.13f, 0.83f, 0.93f, 0.7f);
    public float dashTrailSeconds = 0.35f;

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int AttackId = Animator.StringToHash("Attack");
    private static readonly int AttackIndexId = Animator.StringToHash("AttackIndex");
    private static readonly int AttackSpeedId = Animator.StringToHash("AttackSpeed");
    private static readonly int HitId = Animator.StringToHash("Hit");
    private static readonly int DeadId = Animator.StringToHash("Dead");
    private static readonly int DodgeId = Animator.StringToHash("Dodge");

    private Vector3 lastPos;
    private float smoothedSpeed;
    private int attackIndex;
    private bool subscribed;

    private int telegraphFrame = -1;
    private int pendingActionFrame = -1;

    private Renderer[] modelRenderers;
    private readonly Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();
    private bool shaded;
    private Material shadeMaterial;

    private TrailRenderer dashTrail;
    private float dashTrailUntil;
    private static Material trailMaterial;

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
        enemy.OnVisualAlphaChanged += HandleVisualAlpha;
        EnemyBase.OnEnemyCombatAction += HandleCombatAction;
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
        enemy.OnVisualAlphaChanged -= HandleVisualAlpha;
        EnemyBase.OnEnemyCombatAction -= HandleCombatAction;
        BladeClash.OnClash -= HandleClash;
        subscribed = false;
    }

    private void Update()
    {
        if (animator == null || enemy == null) return;

        // Fizik adimlari kare kare esit dagilmadigi icin anlik hiz zipliyor; yumusat.
        Vector3 p = enemy.transform.position;
        float raw = Time.deltaTime > 0f ? ((Vector2)(p - lastPos)).magnitude / Time.deltaTime : 0f;
        lastPos = p;
        smoothedSpeed = Mathf.Lerp(smoothedSpeed, raw, 1f - Mathf.Exp(-12f * Time.deltaTime));
        animator.SetFloat(SpeedId, Mathf.Clamp01(smoothedSpeed / Mathf.Max(0.01f, runSpeedReference)), 0.08f, Time.deltaTime);
        animator.SetBool(DeadId, enemy.IsDying);

        if (shaded && shadeMaterial != null)
        {
            // Golge titremesi (glitch): saydamlik ara ara sicrar.
            float a = shadeColor.a * (Random.value < 0.08f ? 2.2f : 1f) * (0.8f + Mathf.PerlinNoise(Time.time * 6f, 0f) * 0.4f);
            shadeMaterial.SetColor("_BaseColor", new Color(shadeColor.r, shadeColor.g, shadeColor.b, a));
        }

        if (dashTrail != null && dashTrail.emitting && Time.time > dashTrailUntil)
            dashTrail.emitting = false;
    }

    private void LateUpdate()
    {
        // Uyarisiz saldiri: ayni karede OnAttackTelegraphed gelmediyse normal hizda saldiri klibi.
        if (pendingActionFrame >= 0 && Time.frameCount > pendingActionFrame)
        {
            if (telegraphFrame != pendingActionFrame && animator != null && !enemy.IsDying)
                PlayAttack(untelegraphedAttackSpeed);
            pendingActionFrame = -1;
        }
    }

    private void HandleCombatAction(EnemyCombatActionEvent e)
    {
        if (e.source != enemy || animator == null || enemy.IsDying) return;
        switch (e.actionType)
        {
            case EnemyCombatActionType.Dash:
                animator.SetTrigger(DodgeId);
                StartDashTrail();
                break;
            case EnemyCombatActionType.Attack:
            case EnemyCombatActionType.Cast:
            case EnemyCombatActionType.Skill:
                pendingActionFrame = Time.frameCount;
                break;
        }
    }

    private void HandleAttack(float secondsUntilHit)
    {
        if (animator == null) return;
        telegraphFrame = Time.frameCount;
        // Darbe anina (klipte attackImpactNormalized) uyari bitisinde varmak icin hiz.
        float impactAtNormalSpeed = attackClipSeconds * attackImpactNormalized;
        PlayAttack(impactAtNormalSpeed / Mathf.Max(0.05f, secondsUntilHit));
    }

    private void PlayAttack(float speed)
    {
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

    private void HandleStun(float duration)
    {
        if (animator == null || enemy.IsDying) return;
        animator.SetTrigger(HitId);
    }

    private void HandleClash(GameObject player, EnemyBase target, Vector2 point)
    {
        if (animator == null || target != enemy) return;
        // Saldiri yarida kesildi: saldiri tetigini birak (sarsilma Hit tetigi stun'dan gelir).
        animator.ResetTrigger(AttackId);
    }

    // ------------------------------------------------------------ golge (yari gorunmez)

    private void HandleVisualAlpha(float alpha)
    {
        bool wantShade = alpha < hideBelowAlpha;
        if (wantShade == shaded) return;
        shaded = wantShade;

        if (modelRenderers == null)
            modelRenderers = GetComponentsInChildren<Renderer>(true);

        if (shaded && shadeMaterial == null)
            shadeMaterial = CreateTransparent("Universal Render Pipeline/Unlit", shadeColor, "EnemyShade");

        foreach (var r in modelRenderers)
        {
            if (r == null || r is TrailRenderer) continue;
            if (shaded)
            {
                if (!originalMaterials.ContainsKey(r)) originalMaterials[r] = r.sharedMaterials;
                var src = originalMaterials[r];
                var mats = new Material[src.Length];
                for (int i = 0; i < src.Length; i++)
                    mats[i] = src[i] != null && src[i].IsKeywordEnabled("_EMISSION") ? src[i] : shadeMaterial; // gozler parlak kalir
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            else if (originalMaterials.TryGetValue(r, out var orig))
            {
                r.sharedMaterials = orig;
                r.shadowCastingMode = ShadowCastingMode.On;
            }
        }
    }

    // ------------------------------------------------------------ atilma izi

    private void StartDashTrail()
    {
        if (dashTrail == null)
        {
            var go = new GameObject("DashTrail");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 1f, 0f);
            go.layer = gameObject.layer;
            dashTrail = go.AddComponent<TrailRenderer>();
            dashTrail.time = 0.25f;
            dashTrail.minVertexDistance = 0.05f;
            dashTrail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.9f), new Keyframe(1f, 0f));
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(dashTrailColor, 0f), new GradientColorKey(new Color(0.55f, 0.36f, 0.96f), 1f) },
                new[] { new GradientAlphaKey(dashTrailColor.a, 0f), new GradientAlphaKey(0f, 1f) });
            dashTrail.colorGradient = grad;
            if (trailMaterial == null)
                trailMaterial = CreateTransparent("Universal Render Pipeline/Particles/Unlit", Color.white, "EnemyDashTrail");
            dashTrail.sharedMaterial = trailMaterial;
            dashTrail.shadowCastingMode = ShadowCastingMode.Off;
            dashTrail.receiveShadows = false;
        }
        dashTrail.Clear();
        dashTrail.emitting = true;
        dashTrailUntil = Time.time + dashTrailSeconds;
    }

    private static Material CreateTransparent(string shaderName, Color color, string name)
    {
        var shader = Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
        var m = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetColor("_BaseColor", color);
        return m;
    }

    private void OnDestroy()
    {
        if (shadeMaterial != null) Destroy(shadeMaterial);
    }
}
