using UnityEngine;

[DisallowMultipleComponent]
public class CombatFeedbackDirector : MonoBehaviour
{
    [Header("Popup Anchors")]
    [SerializeField] private float playerPopupHeight = 2.3f; // 3D kahramanin basinin ustu (altinda kalinca okunmuyordu)
    [SerializeField] private float counterPopupHeight = 2.5f;
    [SerializeField] private float enemyPopupHeight = 1.4f;

    [Header("Dedupe")]
    [SerializeField] private float perfectSuppressWindow = 0.08f;
    [SerializeField] private float normalPopupCooldown = 0.08f;
    [SerializeField] private float failPopupCooldown = 0.16f;
    [SerializeField] private float counterPopupCooldown = 0.08f;

    [Header("Combat Feel V1")]
    [SerializeField] private bool enableSlashVfx = true;
    [SerializeField] private bool enableImpactVfx = true;
    [SerializeField] private bool debugCombatFeelLog;

    [Header("Slash / Impact Hooks")]
    [SerializeField] private GameObject slashVfxPrefab;
    [SerializeField] private GameObject impactVfxPrefab;
    [SerializeField] private float slashLifetime = 0.16f;
    [SerializeField] private float impactLifetime = 0.18f;
    [SerializeField] private string vfxSortingLayer = WorldSortingLayers.CharacterVFX;
    [SerializeField] private int slashSortingOrder = 30;
    [SerializeField] private int impactSortingOrder = 35;


    [Header("Vurus Tepkisi")]
    [Tooltip("Modelin git-gel tepkisinin baslangic hizi (birim/sn).")]
    [SerializeField] private float lightRecoilImpulse = 5.5f;
    [SerializeField] private float heavyRecoilImpulse = 9.5f;
    [Tooltip("Agir vurusta dusmanin gercekten itildigi mesafe (oyun birimi). 0 = kapali.")]
    [SerializeField] private float heavyKnockbackDistance = 0.38f;
    [Tooltip("Hafif vurusta gercek itme (oyun birimi). 0 = yalniz model sallanir.")]
    [SerializeField] private float lightKnockbackDistance = 0f;


    private PlayerCombat playerCombat;
    private ParrySystem parrySystem;
    private ParrySignature signature;
    private float lastPerfectParryPopupTime = -999f;
    private float lastParryPopupTime = -999f;
    private float lastDeflectPopupTime = -999f;
    private float lastFailPopupTime = -999f;
    private float lastCounterPopupTime = -999f;

    public static CombatFeedbackDirector EnsureFor(GameObject player)
    {
        if (player == null)
            return null;

        CombatFeedbackDirector director = player.GetComponent<CombatFeedbackDirector>();
        if (director == null)
            director = player.AddComponent<CombatFeedbackDirector>();

        // Parry kimligi yazidan sese ve sekle gecti: bicak boyunca kirik cizgi ve odaklanmis Parry ipucu.
        ParrySignature.EnsureFor(player);
        ParryFocusCue.EnsureFor(player);

        return director;
    }

    private void Awake()
    {
        playerCombat = GetComponent<PlayerCombat>();
        parrySystem = GetComponent<ParrySystem>();
    }

    private void OnEnable()
    {
        Subscribe();
    }

    private void Start()
    {
        Subscribe();
    }

    private void OnDisable()
    {
        if (parrySystem != null)
        {
            parrySystem.OnParryResolved -= HandleParryResolved;
            parrySystem.OnParryFail -= HandleParryFail;
        }

        if (playerCombat != null)
        {
            playerCombat.OnCounterFeedback -= HandleCounterFeedback;
            playerCombat.OnAttackStarted -= HandleAttackStarted;
            playerCombat.OnAttackHit -= HandleAttackHit;
            playerCombat.OnAttackEnded -= HandleAttackEnded;
        }
    }

    private void Subscribe()
    {
        if (parrySystem != null)
        {
            parrySystem.OnParryResolved -= HandleParryResolved;
            parrySystem.OnParryResolved += HandleParryResolved;
            parrySystem.OnParryFail -= HandleParryFail;
            parrySystem.OnParryFail += HandleParryFail;
        }

        if (playerCombat != null)
        {
            playerCombat.OnCounterFeedback -= HandleCounterFeedback;
            playerCombat.OnCounterFeedback += HandleCounterFeedback;
            playerCombat.OnAttackStarted -= HandleAttackStarted;
            playerCombat.OnAttackStarted += HandleAttackStarted;
            playerCombat.OnAttackHit -= HandleAttackHit;
            playerCombat.OnAttackHit += HandleAttackHit;
            playerCombat.OnAttackEnded -= HandleAttackEnded;
            playerCombat.OnAttackEnded += HandleAttackEnded;
        }
    }

    // Parry ailesi yazilari CombatCallout'tan gecer (ogrenince susar). Kimligin kendisi ParrySignature'da (ses + sekil).
    private void HandleParryResolved(ParryEventData data)
    {
        Vector3 popupPosition = transform.position + Vector3.up * playerPopupHeight;
        float now = Time.unscaledTime;

        if (data.isRanged)
        {
            if (now - lastDeflectPopupTime < normalPopupCooldown)
                return;
            lastDeflectPopupTime = now;
            CombatCallout.Show(CalloutCatalog.Deflect, popupPosition);
            return;
        }

        if (data.isPerfect)
        {
            if (now - lastPerfectParryPopupTime < normalPopupCooldown)
                return;
            lastPerfectParryPopupTime = now;
            // Tam yazi asamasinda KUSURSUZ havada degil, bicagin uzerinde kirik cizgiyle birlikte cikar (kullanici karari
            // 2026-12-04, riskli fikir 2). Bicak yoksa ya da isaret asamasindaysa olagan duyuru.
            if (signature == null) signature = GetComponent<ParrySignature>();
            if (CombatCallout.StageOf(CalloutCatalog.PerfectParry) == CalloutStage.Full && signature != null
                && signature.Engrave(CalloutCatalog.Get(CalloutCatalog.PerfectParry).text))
                CombatCallout.Record(CalloutCatalog.PerfectParry);
            else
                CombatCallout.Show(CalloutCatalog.PerfectParry, popupPosition);
            return;
        }

        if (now - lastPerfectParryPopupTime < perfectSuppressWindow || now - lastParryPopupTime < normalPopupCooldown)
            return;
        lastParryPopupTime = now;
        CombatCallout.Show(CalloutCatalog.Parry, popupPosition);
    }

    private void HandleParryFail()
    {
        if (Time.unscaledTime - lastFailPopupTime < failPopupCooldown)
            return;
        lastFailPopupTime = Time.unscaledTime;
        CombatCallout.Show(CalloutCatalog.ParryWhiff, transform.position + Vector3.up * playerPopupHeight);
    }

    private void HandleCounterFeedback(CounterFeedbackData data)
    {
        if (Time.unscaledTime - lastCounterPopupTime < counterPopupCooldown)
            return;
        lastCounterPopupTime = Time.unscaledTime;

        bool parry = data.source == CounterFeedbackSource.Parry;
        string id = parry ? CalloutCatalog.CounterParry : CalloutCatalog.CounterDash;
        string text = CalloutCatalog.Get(id).text + " x" + data.multiplier.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        CombatCallout.Show(id, data.worldPosition + Vector3.up * counterPopupHeight, text);
    }

    private void HandleAttackStarted(PlayerAttackFeedbackData data)
    {
        if (!enableSlashVfx)
            return;

        Vector2 direction = data.direction.sqrMagnitude > 0.001f ? data.direction.normalized : Vector2.right;
        Vector3 origin = data.attackPoint != null ? data.attackPoint.position : data.origin;
        Vector3 position = origin + (Vector3)(direction * Mathf.Max(0.15f, data.range * 0.25f));
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        if (slashVfxPrefab != null)
        {
            GameObject instance = Instantiate(slashVfxPrefab, position, Quaternion.Euler(0f, 0f, angle));
            ApplySorting(instance, slashSortingOrder);
            Destroy(instance, Mathf.Max(0.02f, slashLifetime));
        }
        else
        {
            SpawnPlaceholderSlash(data.origin, direction, Mathf.Max(0.5f, data.range * 0.55f), data.arcAngle);
        }

        if (debugCombatFeelLog)
            Debug.Log($"[CombatFeel] AttackStarted dir={direction} duration={data.duration:F2}");
    }

    private void HandleAttackHit(PlayerAttackHitFeedbackData data)
    {
        if (enableImpactVfx)
            SpawnImpact(data);

        if (data.enemy != null && data.healthDamage > 0f)
        {
            Vector2 hitDirection = data.direction.sqrMagnitude > 0.001f ? data.direction.normalized : Vector2.right;
            HitSpray.EmitOnEnemy(data.enemy, hitDirection, data.isHeavyHit, data.killed);
            if (!data.killed)
            {
                HitRecoil.Kick(data.enemy.gameObject, hitDirection, data.isHeavyHit ? heavyRecoilImpulse : lightRecoilImpulse);
                float push = data.isHeavyHit ? heavyKnockbackDistance : lightKnockbackDistance;
                if (push > 0f)
                    EnemyKnockback.Push(data.enemy, hitDirection, push);
            }
        }

        // Duraklama, yavas cekim, sarsinti, tepme ve zoom ImpactDirector'dadir (olgulardan ve OnAttackHit'ten kendisi dinler).

        if (debugCombatFeelLog)
            Debug.Log($"[CombatFeel] Hit class={data.targetClass} damage={data.healthDamage:F1} heavy={data.isHeavyHit}");
    }

    private void HandleAttackEnded(PlayerAttackFeedbackData data)
    {
        if (debugCombatFeelLog)
            Debug.Log("[CombatFeel] AttackEnded");
    }

    private void SpawnImpact(PlayerAttackHitFeedbackData data)
    {
        Vector2 direction = data.direction.sqrMagnitude > 0.001f ? data.direction.normalized : Vector2.right;
        Vector3 position = data.hitPoint;
        if (position == Vector3.zero && data.enemy != null)
            position = data.enemy.transform.position - (Vector3)(direction * 0.2f);

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        if (impactVfxPrefab != null)
        {
            GameObject instance = Instantiate(impactVfxPrefab, position, Quaternion.Euler(0f, 0f, angle));
            ApplySorting(instance, impactSortingOrder);
            Destroy(instance, Mathf.Max(0.02f, impactLifetime));
            return;
        }

        SpawnPlaceholderImpact(position, direction);
    }

    private void SpawnPlaceholderSlash(Vector3 origin, Vector2 direction, float radius, float arcAngle)
    {
        GameObject go = new GameObject("CombatFeel_SlashPlaceholder");
        LineRenderer line = go.AddComponent<LineRenderer>();
        ConfigureLine(line, slashSortingOrder, 0.11f);

        Vector2 normalizedDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.right;
        Vector2 tangent = new Vector2(-normalizedDirection.y, normalizedDirection.x);
        Vector3 center = origin + (Vector3)(normalizedDirection * Mathf.Max(0.25f, radius * 0.55f));
        float halfLength = Mathf.Max(0.22f, radius * 0.35f);
        float forwardSkew = Mathf.Max(0.04f, radius * 0.08f);

        line.positionCount = 2;
        line.SetPosition(0, center - (Vector3)(tangent * halfLength) - (Vector3)(normalizedDirection * forwardSkew));
        line.SetPosition(1, center + (Vector3)(tangent * halfLength) + (Vector3)(normalizedDirection * forwardSkew));

        CombatFeelTransientVfx fade = go.AddComponent<CombatFeelTransientVfx>();
        fade.Initialize(line, new Color(1f, 0.72f, 0.22f, 0.85f), slashLifetime);
    }

    private void SpawnPlaceholderImpact(Vector3 position, Vector2 direction)
    {
        GameObject go = new GameObject("CombatFeel_ImpactPlaceholder");
        LineRenderer line = go.AddComponent<LineRenderer>();
        ConfigureLine(line, impactSortingOrder, 0.055f);

        Vector2 normalizedDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.right;
        Vector2 tangent = new Vector2(-normalizedDirection.y, normalizedDirection.x);
        Vector3 center = position - (Vector3)(normalizedDirection * 0.04f);
        float mainLength = 0.34f;
        float sideLength = 0.2f;

        line.positionCount = 6;
        line.SetPosition(0, center);
        line.SetPosition(1, center + (Vector3)(normalizedDirection * mainLength));
        line.SetPosition(2, center);
        line.SetPosition(3, center + (Vector3)((normalizedDirection * 0.62f + tangent * 0.38f).normalized * sideLength));
        line.SetPosition(4, center);
        line.SetPosition(5, center + (Vector3)((normalizedDirection * 0.62f - tangent * 0.38f).normalized * sideLength));

        CombatFeelTransientVfx fade = go.AddComponent<CombatFeelTransientVfx>();
        fade.Initialize(line, new Color(1f, 0.72f, 0.18f, 0.9f), impactLifetime);
    }

    private void ConfigureLine(LineRenderer line, int sortingOrder, float width)
    {
        line.useWorldSpace = true;
        line.startWidth = width;
        line.endWidth = width;
        line.material = new Material(Shader.Find("Sprites/Default"));
        line.sortingLayerName = WorldSortingUtility.ResolveLayerName(vfxSortingLayer);
        line.sortingOrder = sortingOrder;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
    }

    private void ApplySorting(GameObject instance, int sortingOrder)
    {
        if (instance == null)
            return;

        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
            WorldSortingUtility.ApplySorting(renderers[i], vfxSortingLayer, sortingOrder);
    }
}
