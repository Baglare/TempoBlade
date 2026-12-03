using System.Collections.Generic;
using UnityEngine;
using System.Collections;

public class Projectile : MonoBehaviour, IDeflectable, IThreatCarrier
{
    /// <summary>Dusman mermisinin tehdit kimligi (ucmaya baslarken verilir; oyuncu mermisinde 0).</summary>
    public int ThreatId => threatId;
    private int threatId;
    // Yansima: olgu koku, bolunme parcasi mi, kac hedefe isabet etti (ilki birincil, gerisi ikincil).
    private long reflectRoot;
    private bool reflectFragment;
    private int reflectHits;

    /// <summary>Dusmanin attigi mermi icin tehdit acar (bir kez). Sahibi oyuncuysa ya da saptirilmissa acilmaz.</summary>
    private void EnsureThreat()
    {
        if (threatId != 0 || hasBeenDeflected) return;
        GameObject source = sourceOwner != null ? sourceOwner : owner;
        if (source != null && source.GetComponentInParent<PlayerCombat>() != null) return;
        threatId = ThreatBridge.IssueProjectile(gameObject, source, ThreatBridge.EstimateEta(transform.position, speed));
    }

    private void OnDestroy()
    {
        Active.Remove(this);
        if (threatId != 0) CombatCore.Threats.Expire(threatId, CombatCore.Now);
    }

    /// <summary>Sahnedeki mermiler (Muhurdar armaganlari: kivilcim, sarsinti, kutle, cekim).</summary>
    public static readonly System.Collections.Generic.List<Projectile> Active = new System.Collections.Generic.List<Projectile>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetActive() => Active.Clear();

    /// <summary>Dusman mermisi mi (oyuncunun ya da yansitilmis degil).</summary>
    public bool IsHostile => !closed && !hasBeenDeflected && (owner == null || owner.GetComponentInParent<PlayerCombat>() == null);

    /// <summary>Yonu degistirir, hizi korur (Muhurdar cekimi/kutle).</summary>
    public void Bend(Vector2 direction)
    {
        if (closed || direction.sqrMagnitude < 0.0001f) return;
        ApplyVelocity(direction.normalized * speed);
    }

    /// <summary>Mermiyi temassiz kapatir (Kivilcim).</summary>
    public void Fizzle() => DestroyProjectile();

    public float speed = 10f;
    public float damage = 10f;
    public float lifeTime = 5f;
    public float maxTravelDistance = 18f;

    [HideInInspector] public GameObject owner;
    private GameObject sourceOwner;

    public GameObject ObjectOwner => owner;
    public GameObject SourceOwner => sourceOwner;

    private Rigidbody2D rb;
    private Collider2D projectileCollider;
    private SpriteRenderer spriteRenderer;
    private ProjectileBurstOnImpact burstOnImpact;
    private bool hasBeenDeflected;
    private float remainingLife;
    private float traveledDistance;
    private int remainingPierceCount;
    private float suppressDuration;
    private int splitCount;
    private float splitDamageMultiplier = 0.5f;
    private float splitAngleSpread = 20f;
    private float splitSpeedMultiplier = 1f;
    private bool hasSpawnedSplits;
    private readonly HashSet<int> hitTargets = new HashSet<int>();
    private Vector2 lastTrackedPosition;
    private ProjectileVisual3D visual3D;

    public bool IsDeflected => hasBeenDeflected;
    public bool CanBeDeflected
    {
        get
        {
            if (burstOnImpact == null)
                burstOnImpact = GetComponent<ProjectileBurstOnImpact>();
            return burstOnImpact == null || burstOnImpact.CanBeDeflected;
        }
    }
    public Vector2 CurrentVelocity => rb != null ? rb.linearVelocity : Vector2.zero;

    private void Awake()
    {
        Active.Add(this);
        rb = GetComponent<Rigidbody2D>();
        projectileCollider = GetComponent<Collider2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
        if (spriteRenderer != null)
            WorldSortingUtility.ApplySorting(spriteRenderer, WorldSortingLayers.Projectiles, spriteRenderer.sortingOrder);
        burstOnImpact = GetComponent<ProjectileBurstOnImpact>();
        remainingLife = lifeTime;
        lastTrackedPosition = transform.position;

        // 2.5D: sprite yerine prosedurel 3D gorsel (yalniz gorunum)
        visual3D = GetComponent<ProjectileVisual3D>();
        if (visual3D == null)
            visual3D = gameObject.AddComponent<ProjectileVisual3D>();
    }

    private void Update()
    {
        if (closed)
            return;
        remainingLife -= Time.deltaTime;
        Vector2 currentPosition = transform.position;
        traveledDistance += Vector2.Distance(lastTrackedPosition, currentPosition);
        // Kirik Suret (D09): savunulmamis mermi suretin konumundan gercekten gectiyse surete nisanli saldiri temas eder
        // (duvara carpan mermi oraya hic varmaz).
        if (!hasBeenDeflected)
        {
            EnemyBase srcEnemy = SourceEnemy();
            if (srcEnemy != null) PerkHooks.EnemyProjectileMoved(srcEnemy, lastTrackedPosition, currentPosition);
        }
        lastTrackedPosition = currentPosition;

        bool exceededLifetime = remainingLife <= 0f;
        bool exceededDistance = maxTravelDistance > 0f && traveledDistance >= maxTravelDistance;
        if (exceededLifetime || exceededDistance)
        {
            TryHandleBurstImpact(null);
            DestroyProjectile();
            return;
        }

        if (timedSlowUntil > 0f && Time.time >= timedSlowUntil)
        {
            timedSlowUntil = 0f;
            if (rb != null && timedSlowScale > 0.01f && !hasBeenDeflected)
                rb.linearVelocity /= timedSlowScale;
            timedSlowScale = 1f;
        }
    }

    // Merminin sahibi dusman (yol bildirimi icin; sahip degisince yeniden cozulur).
    private GameObject cachedSourceObject;
    private EnemyBase cachedSourceEnemy;

    private EnemyBase SourceEnemy()
    {
        GameObject src = sourceOwner != null ? sourceOwner : owner;
        if (src != cachedSourceObject)
        {
            cachedSourceObject = src;
            cachedSourceEnemy = src != null ? src.GetComponentInParent<EnemyBase>() : null;
        }
        return cachedSourceEnemy;
    }

    private float timedSlowUntil;
    private float timedSlowScale = 1f;

    /// <summary>
    /// Ucan dusman mermisini kisa sure yavaslatir (perk ikincil etkisi). Ust uste binmez; yansitilmis mermide calismaz.
    /// Tehdidin darbe ani yavaslama kadar ileri alinir: yavaslayan mermi zamani dolmus sayilip zararsizlasmaz.
    /// </summary>
    public bool TryApplyTimedSlow(float scale, float seconds)
    {
        if (hasBeenDeflected || seconds <= 0f || timedSlowUntil > 0f || rb == null) return false;
        timedSlowScale = Mathf.Clamp(scale, 0.3f, 1f);
        timedSlowUntil = Time.time + Mathf.Min(seconds, 3f);
        rb.linearVelocity *= timedSlowScale;
        ThreatRecord r = threatId != 0 ? CombatCore.Threats.Get(threatId) : null;
        if (r != null && r.IsOpen)
            CombatCore.Threats.SetHitTime(threatId, r.hitAt + (timedSlowUntil - Time.time) * (1f - timedSlowScale));
        return true;
    }

    public void Launch(Vector2 direction)
    {
        if (sourceOwner == null)
            sourceOwner = owner;

        ApplyVelocity(direction.normalized * speed);
        ResetTravelTracking();
        AudioManager.Play(AudioEventId.ProjectileLaunch, gameObject);
        EnsureThreat();
        OnseziSystem.OnShotLaunched(this); // Onsezi: onceden saptirilan atis namludan cikarken geri doner
    }

    public void Deflect(DeflectContext context)
    {
        if (closed || hasBeenDeflected || !CanBeDeflected)
            return;

        hasBeenDeflected = true;
        sourceOwner = owner != null ? owner : sourceOwner;
        owner = context.newOwner;
        // Yansimanin koku: savunulan tehdidin koku (kayit sonradan silinse de mermi tasir).
        if (reflectRoot == 0) reflectRoot = ThreatBridge.RootOf(threatId);

        remainingPierceCount = Mathf.Max(0, context.pierceCount);
        suppressDuration = Mathf.Max(0f, context.suppressDuration);
        splitCount = Mathf.Max(0, context.splitCount);
        splitDamageMultiplier = Mathf.Max(0f, context.splitDamageMultiplier);
        splitAngleSpread = Mathf.Max(0f, context.splitAngleSpread);
        splitSpeedMultiplier = Mathf.Max(0.05f, context.splitSpeedMultiplier);

        damage *= Mathf.Max(0f, context.damageMultiplier);

        // Perk kancasi: yansitilan mermi saklanabilir (yakalanan mermi yok edilir; hasar ve yansima koku davranisa gecer).
        if (PerkHooks.TryCaptureDeflectedProjectile(gameObject, damage, reflectRoot, sourceOwner))
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            DestroyProjectile();
            return;
        }

        Vector2 newDirection = ResolveDeflectDirection(context);
        float finalSpeed = speed * Mathf.Max(0.05f, context.speedMultiplier);
        speed = finalSpeed;
        ApplyVelocity(newDirection * finalSpeed);
        ResetTravelTracking();
        AudioManager.Play(AudioEventId.ProjectileDeflect, gameObject);

        remainingLife = Mathf.Max(remainingLife, lifeTime + 2f);
        hitTargets.Clear();

        if (spriteRenderer != null)
            spriteRenderer.color = Color.yellow;
        visual3D?.SetDeflected();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (closed)
            return;
        if (owner != null && other.gameObject == owner)
            return;

        if (IsSolidEnvironmentHit(other))
        {
            // Perk kancasi: yansitilmis mermi engele carpti (ikincil etki; birincil odul uretmez).
            if (hasBeenDeflected)
                PerkHooks.ReflectedProjectileBlocked(transform.position, reflectRoot);
            TryHandleBurstImpact(null);
            DestroyProjectile();
            return;
        }

        IDamageable damageable = other.GetComponent<IDamageable>();
        if (damageable == null)
            return;

        bool isHittingEnemy = other.CompareTag("Enemy");

        if (isHittingEnemy && !hasBeenDeflected)
            return;

        bool playerThreatHit = false;
        if (other.CompareTag("Player") && !hasBeenDeflected)
        {
            // Tek savunma sonucu: saptirma, kacinma ve hasar ayni tehdit kimligini cozer.
            EnsureThreat();
            ParrySystem parry = other.GetComponent<ParrySystem>();
            if (CanBeDeflected &&
                ParryIdentityUtility.AllowsParry(gameObject, ParryInteractionType.Projectile) &&
                parry != null &&
                parry.TryDeflect(transform.position, gameObject, threatId))
            {
                Deflect(BuildDeflectContext(other.gameObject, other.transform.position));
                return;
            }

            if (ThreatBridge.TryDodge(other.GetComponent<PlayerController>(), threatId, true, this))
            {
                DestroyProjectile();
                return;
            }
            // Perk kancasi: savunulmamis, sektirilebilir mermi sinirli bir kaynakla engellenebilir (odulsuz, olgusuz).
            if (CanBeDeflected && ParryIdentityUtility.AllowsParry(gameObject, ParryInteractionType.Projectile)
                && PerkHooks.TryInterceptProjectile(gameObject, threatId, damage))
            {
                DestroyProjectile();
                return;
            }
            playerThreatHit = true;
        }

        int targetId = other.GetEntityId().GetHashCode();
        if (!hitTargets.Add(targetId))
            return;

        if (burstOnImpact != null && !burstOnImpact.CanApplyDirectHitTo(other))
        {
            DestroyProjectile();
            return;
        }

        burstOnImpact?.RegisterDirectHit(other);
        EnemyBase enemyTarget = other.GetComponent<EnemyBase>();
        if (hasBeenDeflected && isHittingEnemy && enemyTarget != null)
        {
            float healthBefore = enemyTarget.CurrentHealth;
            EnemyDamageUtility.ApplyDamage(
                enemyTarget,
                damage,
                EnemyDamageSource.ProjectileDeflect,
                owner,
                CurrentVelocity.sqrMagnitude > 0.001f ? CurrentVelocity.normalized : Vector2.zero,
                0.8f,
                isParryCounter: true,
                isPerfectTiming: true);
            PublishReflectHit(enemyTarget, healthBefore);
        }
        else if (playerThreatHit)
        {
            EnemyBase sourceEnemy = sourceOwner != null ? sourceOwner.GetComponentInParent<EnemyBase>() : null;
            // V3: Gard / Kanli Kabul yonu merminin gercek yaklasmasindan (hizin tersi), atanin anlik konumundan degil.
            Vector2 approach = rb != null ? -rb.linearVelocity : Vector2.zero;
            if (!ThreatBridge.ApplyHit(other.gameObject, threatId, damage, sourceEnemy, approach, null, out _))
            {
                DestroyProjectile(); // tehdit zaten savunuldu: hasar yok
                return;
            }
        }
        else
        {
            damageable.TakeDamage(damage);
        }
        AudioManager.Play(AudioEventId.ProjectileHit, gameObject, other.transform.position);

        if (other.CompareTag("Player") && !hasBeenDeflected)
        {
            ProjectilePlayerMovementLockEffect movementLockEffect = GetComponent<ProjectilePlayerMovementLockEffect>();
            if (movementLockEffect != null)
                movementLockEffect.Apply(other.gameObject);
        }

        if (hasBeenDeflected && isHittingEnemy)
        {
            EnemyBase enemy = enemyTarget != null ? enemyTarget : other.GetComponent<EnemyBase>();
            owner?.GetComponent<CombatTelemetryHub>()?.RecordDeflectHit(enemy, damage);

            if (DamagePopupManager.Instance != null)
                DamagePopupManager.Instance.CreateText(transform.position + Vector3.up, "SAPTIRMA İSABETİ!", Color.magenta, 8f);
        }

        if (TryHandleBurstImpact(other))
        {
            DestroyProjectile();
            return;
        }

        if (hasBeenDeflected && isHittingEnemy)
        {
            TrySpawnSplitProjectiles();

            if (remainingPierceCount > 0)
            {
                remainingPierceCount--;
                return;
            }
        }

        DestroyProjectile();
    }

    /// <summary>
    /// Yansiyan mermi isabeti olgusu: buyukluk yalniz GERCEKTEN dusen can (hedef hasari yok saydiysa olgu yok). Ilk isabet
    /// birincil (yansimanin kokunde); delip gecen sonraki isabetler ve bolunme parcalari ayni kokun ikincil olgusudur.
    /// Butce yenilemesi kok basina sinirlidir (TempoManager).
    /// </summary>
    private void PublishReflectHit(EnemyBase enemy, float healthBefore)
    {
        ThreatBridge.PublishReflectHit(ref reflectRoot, reflectFragment, ref reflectHits, threatId, enemy, healthBefore);
    }

    private DeflectContext BuildDeflectContext(GameObject newOwner, Vector3 deflectOrigin)
    {
        var parry = newOwner != null ? newOwner.GetComponent<ParrySystem>() : null;
        DeflectContext context = parry != null ? parry.BuildDeflectContext() : DeflectContext.Default(newOwner);
        Vector2 normal = ((Vector2)transform.position - (Vector2)deflectOrigin).normalized;
        if (normal.sqrMagnitude > 0.001f)
        {
            context.useSurfaceNormal = true;
            context.deflectSurfaceNormal = normal;
        }

        return context;
    }

    private Vector2 ResolveDeflectDirection(DeflectContext context)
    {
        if (context.useSurfaceNormal)
        {
            Vector2 incoming = rb != null && rb.linearVelocity.sqrMagnitude > 0.001f
                ? rb.linearVelocity.normalized
                : Vector2.zero;
            Vector2 surfaceNormal = context.deflectSurfaceNormal.normalized;
            if (incoming.sqrMagnitude > 0.001f && surfaceNormal.sqrMagnitude > 0.001f)
            {
                Vector2 reflected = Vector2.Reflect(incoming, surfaceNormal).normalized;
                if (reflected.sqrMagnitude > 0.001f)
                    return reflected;
            }
        }

        // V3 (tasarim 3.2): yon gercek yaklasmadan (hizin tersi) gelir; saldiranin ANLIK konumuna nisan alan eski yedek
        // yol kaldirildi.
        if (rb != null && rb.linearVelocity.sqrMagnitude > 0.001f)
            return -rb.linearVelocity.normalized;

        return Vector2.right;
    }

    private void ApplyVelocity(Vector2 velocity)
    {
        if (rb != null)
            rb.linearVelocity = velocity;

        if (velocity.sqrMagnitude > 0.001f)
        {
            float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    private void TrySpawnSplitProjectiles()
    {
        if (!hasBeenDeflected || hasSpawnedSplits || splitCount <= 0)
            return;

        hasSpawnedSplits = true;

        Vector2 baseVelocity = rb != null && rb.linearVelocity.sqrMagnitude > 0.001f
            ? rb.linearVelocity
            : Vector2.right * speed;

        for (int i = 0; i < splitCount; i++)
        {
            float t = splitCount == 1 ? 0.5f : i / (float)(splitCount - 1);
            float angleOffset = Mathf.Lerp(-splitAngleSpread * 0.5f, splitAngleSpread * 0.5f, t);
            Vector2 splitVelocity = Quaternion.Euler(0f, 0f, angleOffset) * baseVelocity.normalized * (speed * splitSpeedMultiplier);

            GameObject cloneObj = Instantiate(gameObject, transform.position, Quaternion.identity);
            Projectile clone = cloneObj.GetComponent<Projectile>();
            if (clone == null)
                continue;

            if (reflectRoot == 0) reflectRoot = ThreatBridge.RootOf(threatId);
            clone.ConfigureSplitClone(owner, sourceOwner, damage * splitDamageMultiplier, splitVelocity, suppressDuration, reflectRoot);
        }
    }

    private void ConfigureSplitClone(GameObject currentOwner, GameObject originalSourceOwner, float newDamage, Vector2 velocity, float splitSuppressDuration,
        long parentRoot)
    {
        ConfigureSpawnedProjectile(currentOwner, originalSourceOwner, newDamage, velocity, Mathf.Max(1f, lifeTime * 0.5f), true);
        // Parca ana yansimanin kokunu paylasir ve ikincildir: kendi birincil kokunu/odulunu acmaz.
        threatId = 0;
        reflectRoot = parentRoot;
        reflectFragment = true;
        suppressDuration = splitSuppressDuration;
        splitCount = 0;
        hasSpawnedSplits = true;
        if (spriteRenderer != null)
            spriteRenderer.color = Color.yellow;
    }

    public void ConfigureSpawnedProjectile(GameObject currentOwner, GameObject originalSourceOwner, float newDamage, Vector2 velocity, float newRemainingLife, bool deflected)
    {
        owner = currentOwner;
        sourceOwner = originalSourceOwner;
        damage = newDamage;
        speed = velocity.magnitude;
        remainingLife = newRemainingLife;
        hasBeenDeflected = deflected;
        remainingPierceCount = 0;
        suppressDuration = 0f;
        splitCount = 0;
        hasSpawnedSplits = false;
        hitTargets.Clear();
        if (deflected)
            visual3D?.SetDeflected();
        ApplyVelocity(velocity);
        ResetTravelTracking();
    }

    private bool TryHandleBurstImpact(Collider2D other)
    {
        if (burstOnImpact == null)
            burstOnImpact = GetComponent<ProjectileBurstOnImpact>();

        if (burstOnImpact == null)
            return false;

        return burstOnImpact.HandleImpact(other);
    }

    private void ResetTravelTracking()
    {
        traveledDistance = 0f;
        lastTrackedPosition = transform.position;
    }

    private IEnumerator RestoreIgnoredCollision(Collider2D other, float duration)
    {
        yield return new WaitForSeconds(duration);

        if (projectileCollider == null || other == null)
            yield break;

        Physics2D.IgnoreCollision(projectileCollider, other, false);
    }

    private bool IsSolidEnvironmentHit(Collider2D other)
    {
        if (other == null)
            return false;

        // Zemindeki bosluk (yarik) yuruyusu keser, mermiyi kesmez.
        if (ProjectilePassThrough.Lets(other))
            return false;

        if (other.GetComponent<WardenLivingWallSegment>() != null)
            return hasBeenDeflected;

        if (other.gameObject.layer == LayerMask.NameToLayer("Environment"))
            return true;

        if (other.isTrigger)
            return false;

        if (other.CompareTag("Player") || other.CompareTag("Enemy"))
            return false;

        if (other.GetComponent<IDamageable>() != null)
            return false;

        if (other.GetComponent<Projectile>() != null || other.GetComponent<BossProjectile>() != null)
            return false;

        return true;
    }

    // Mermi kapandi (yakalandi, engellendi, carpti): ayni karedeki diger temaslar islenmez; kapanis tek kez (inceleme 4, madde 12).
    private bool closed;

    private void DestroyProjectile()
    {
        if (closed) return;
        closed = true;
        Destroy(gameObject);
    }
}
