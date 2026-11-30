using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 3D dusman modelinin Animator'unu oynanis olaylarindan surer (HeroAnimatorDriver'in dusman karsiligi).
/// Kahramanin Hero.controller'i ile calisir (Humanoid, Sword And Shield klipleri). Dusmanin tipine gore
/// CombatAnimationLibrarySO'dan set secilir; saldirinin hareket sekline/kimligine uyan klip varsa
/// CombatAnimationPlayer ile Controller'in ustunde oynar, yoksa Controller'daki genel saldiri durumu:
/// - Speed: dusmanin 2D konum degisiminden (yumusatilmis). Referans dusuk tutulur: yavas ilerleyen dusmanlar
///   (kalkanli Warden) de yuruyor gorunsun, "kayma" olmasin.
/// - Attack: EnemyBase.OnAttackTelegraphed; klip hizi darbe ani uyari bitisine denk gelecek sekilde ayarlanir.
///   Uyarisi olmayan saldirilar (atis, buyu, kiymik firlatma) EmitCombatAction'dan normal hizda saldiri oynatir.
/// - Dash: atilma (Dodge) animasyonu + camgobegi hiz izi; Dasher/Assassin ne yaptigi okunur olsun.
/// - Hit: hasar/sendeleme. Dead: Die().
/// - Carpisma: ClashChoreography'nin sectigi tepki (klip ya da prosedurel poz); kahramanla ayni sonucu alir.
/// - Gorunurluk (Assassin): yari gorunmezken model yari saydam, titreyen bir golge silueti olur; gozler parlak kalir.
/// Oynanisa dokunmaz; yalnizca gorunum.
/// </summary>
[DisallowMultipleComponent]
public class EnemyAnimatorDriver : MonoBehaviour
{
    public Animator animator;
    public EnemyBase enemy;
    public CombatAnimationPlayer clipPlayer;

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
    [Tooltip("V3 P6: gorunurluk esige yaklastikca golgenin ulastigi opaklik (kismi gorunurluk, hazirlik silueti).")]
    public float partialShadeAlpha = 0.55f;
    private float shadeStrength;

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
    private int clashFrame = -1;
    private bool subscribed;

    private int telegraphFrame = -1;
    private int pendingActionFrame = -1;
    private EnemyCombatActionType pendingActionType;
    private int attackVariant;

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
        if (clipPlayer == null) clipPlayer = GetComponent<CombatAnimationPlayer>();
        if (clipPlayer == null) clipPlayer = gameObject.AddComponent<CombatAnimationPlayer>();
        if (clipPlayer.animator == null) clipPlayer.animator = animator;
    }

    private CombatAnimationSetSO CurrentSet()
    {
        var library = CombatAnimationLibrarySO.Instance;
        return library != null ? library.EnemySet(ClashChoreography.EnemyKey(enemy)) : null;
    }

    private void OnEnable()
    {
        if (enemy == null || subscribed) return;
        enemy.OnAttackTelegraphedDetailed += HandleAttack;
        enemy.OnDamageTaken += HandleDamage;
        enemy.OnStunned += HandleStun;
        enemy.OnVisualAlphaChanged += HandleVisualAlpha;
        enemy.OnDefensePose += HandleDefensePose;
        EnemyBase.OnEnemyCombatAction += HandleCombatAction;
        BladeClash.OnClashResolved += HandleClash;
        subscribed = true;
        lastPos = enemy.transform.position;
    }

    private void OnDisable()
    {
        if (enemy == null || !subscribed) return;
        enemy.OnAttackTelegraphedDetailed -= HandleAttack;
        enemy.OnDamageTaken -= HandleDamage;
        enemy.OnStunned -= HandleStun;
        enemy.OnVisualAlphaChanged -= HandleVisualAlpha;
        enemy.OnDefensePose -= HandleDefensePose;
        EnemyBase.OnEnemyCombatAction -= HandleCombatAction;
        BladeClash.OnClashResolved -= HandleClash;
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
            float baseA = Mathf.Lerp(shadeColor.a, Mathf.Max(shadeColor.a, partialShadeAlpha), shadeStrength);
            float a = Mathf.Min(1f, baseA * (Random.value < 0.08f ? 2.2f : 1f) * (0.8f + Mathf.PerlinNoise(Time.time * 6f, 0f) * 0.4f));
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
                PlayUntelegraphed(pendingActionType);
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
                pendingActionType = e.actionType;
                break;
        }
    }

    private void HandleAttack(EnemyAttackInfo info)
    {
        if (animator == null) return;
        telegraphFrame = Time.frameCount;
        float until = Mathf.Max(0.05f, info.secondsUntilHit);

        var set = CurrentSet();
        var entry = set != null ? set.FindAttack(info.motion, info.attackId, -1, attackVariant++) : null;
        if (entry != null)
        {
            // Darbe ani (klipte impactNormalized) uyari bitisine denk gelsin.
            float speed = Mathf.Clamp(entry.clip.length * entry.impactNormalized / until * Mathf.Max(0.1f, entry.speed), 0.35f, 4f);
            if (clipPlayer.Play(entry.clip, speed, 0.08f, 0.16f, 0.9f))
                return;
        }

        // Kutuphane/klip yok: Controller'daki genel saldiri durumu; hiz darbe ani uyari bitisine gelecek sekilde.
        float impactAtNormalSpeed = attackClipSeconds * attackImpactNormalized;
        PlayControllerAttack(impactAtNormalSpeed / until, info.motion);
    }

    /// <summary>Uyarisiz saldiri (atis/buyu): setteki Cast/Shot klibi, yoksa Controller saldirisi.</summary>
    private void PlayUntelegraphed(EnemyCombatActionType actionType)
    {
        AttackMotion motion = actionType == EnemyCombatActionType.Cast ? AttackMotion.Cast : AttackMotion.Shot;
        var set = CurrentSet();
        var entry = set != null ? set.FindAttack(motion, null, -1, attackVariant++) : null;
        if (entry != null && clipPlayer.Play(entry.clip, untelegraphedAttackSpeed * Mathf.Max(0.1f, entry.speed), 0.08f, 0.16f, 0.9f))
            return;
        PlayControllerAttack(untelegraphedAttackSpeed, AttackMotion.SlashRightToLeft);
    }

    /// <summary>Controller'daki Attack1-3: 0 sagdan sola, 1 soldan saga, 2 yukaridan.</summary>
    private void PlayControllerAttack(float speed, AttackMotion motion)
    {
        int index;
        switch (motion)
        {
            case AttackMotion.SlashLeftToRight:
            case AttackMotion.Rising:
            case AttackMotion.Spin:
            case AttackMotion.Bash:
                index = 1; break;
            case AttackMotion.Overhead:
            case AttackMotion.Slam:
                index = 2; break;
            default:
                index = 0; break;
        }
        animator.SetFloat(AttackSpeedId, Mathf.Clamp(speed, 0.5f, 3f));
        animator.SetInteger(AttackIndexId, index);
        animator.SetTrigger(AttackId);
    }

    /// <summary>
    /// V3 P4 aktif savunma pozlari (yeni klip yok; mevcut prosedurel tepki pozlari): okuma durusu kilitlenme yuklenmesi,
    /// blok geri sekme, Parry bicagi one surme, Parry'lenen dusmanin geri sekmesi ya da sarsilmasi, zirhli durus.
    /// </summary>
    private void HandleDefensePose(EnemyDefensePose pose, float intensity)
    {
        if (clipPlayer == null || enemy == null || enemy.IsDying) return;
        switch (pose)
        {
            case EnemyDefensePose.Ready: clipPlayer.PlayReaction(ClashReaction.Bind, 0.5f * intensity); break;
            case EnemyDefensePose.Blocked: clipPlayer.PlayReaction(ClashReaction.RecoilBack, 0.6f * intensity); break;
            case EnemyDefensePose.ParriedPlayer:
            case EnemyDefensePose.PerfectParriedPlayer:
                clipPlayer.StopClip();
                clipPlayer.PlayReaction(ClashReaction.FollowThrough, intensity);
                break;
            case EnemyDefensePose.ParryRecoil: clipPlayer.PlayReaction(ClashReaction.RecoilBack, intensity); break;
            case EnemyDefensePose.ParryStagger: clipPlayer.PlayReaction(ClashReaction.Stagger, intensity); break;
            case EnemyDefensePose.Armored: clipPlayer.PlayReaction(ClashReaction.Bind, 0.8f * intensity); break;
        }
    }

    private void HandleDamage(float amount)
    {
        if (animator == null || enemy.IsDying) return;
        animator.SetTrigger(HitId);
    }

    private void HandleStun(float duration)
    {
        if (animator == null || enemy.IsDying) return;
        // Carpisma tepkisi az once secildiyse onun ustune genel sarsilma oynatma.
        if (Time.frameCount == clashFrame) return;
        if (clipPlayer != null) clipPlayer.StopClip();
        animator.SetTrigger(HitId);
    }

    private void HandleClash(GameObject player, EnemyBase target, Vector2 point, ClashBand band)
    {
        if (animator == null || target != enemy) return;
        // Iki tarafin hareketine ve V3 P5 sonuc bandina gore secilen tepki (kahramanla ayni sonuc).
        clashFrame = Time.frameCount;
        ClashOutcome outcome = ClashChoreography.Resolve(player, enemy, band);
        // Rakip carpismayi kazandi (yenilgi/ezici yenilgi): saldirisi surer, yalniz kisa one yuklenme.
        if (outcome.enemyReaction == ClashReaction.FollowThrough && outcome.enemyClip == null)
        {
            if (clipPlayer != null) clipPlayer.PlayReaction(ClashReaction.FollowThrough, outcome.intensity);
            return;
        }
        animator.ResetTrigger(AttackId);

        var set = CurrentSet();
        AnimationClip clip = outcome.enemyClip;
        float clipSpeed = 1f, procedural = 1f;
        if (clip == null && set != null)
        {
            var entry = set.FindReaction(outcome.enemyReaction);
            if (entry != null) { clip = entry.clip; clipSpeed = Mathf.Max(0.1f, entry.speed); procedural = entry.proceduralBlend; }
        }
        else if (clip != null) procedural = 0.35f;

        if (clip != null) clipPlayer.Play(clip, clipSpeed, 0.04f, 0.18f, 0.85f);
        else
        {
            clipPlayer.StopClip();
            animator.ResetTrigger(HitId);
            animator.SetTrigger(HitId);
        }
        if (procedural > 0f)
            clipPlayer.PlayReaction(outcome.enemyReaction, outcome.intensity * procedural);
    }

    // ------------------------------------------------------------ golge (yari gorunmez)

    private void HandleVisualAlpha(float alpha)
    {
        bool wantShade = alpha < hideBelowAlpha;
        // V3 P6: golgenin opakligi alfayla artar (Assassin kismi gorunurluk / siluet gercekten gorunur; 0 neredeyse gorunmez).
        shadeStrength = hideBelowAlpha > 0f ? Mathf.Clamp01(alpha / hideBelowAlpha) : 0f;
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
