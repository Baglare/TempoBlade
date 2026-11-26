using UnityEngine;

/// <summary>
/// Kilicla parry: parry basladiginda kilic, parry yonunde kisa bir koruma yayi cizer (BladeSweep).
/// Yay dusmanin silah hitbox'ina (AttackHitbox) ya da savrulan dusman bicagina (BladeSweep) degerse
/// ParrySystem.TryBlockMelee, mermiye (IDeflectable)
/// degerse ParrySystem.TryDeflect + Deflect cagrilir. Yon, perfect pencere, sayac ve tempo kurallari
/// tamamen ParrySystem'de kalir; bu bilesen yalnizca temasin NEREDE ve NE ZAMAN oldugunu belirler.
/// Mevcut temas yollari (AttackHitbox.OnTriggerEnter2D, ParrySystem mermi taramasi) degismeden calismaya devam eder.
/// </summary>
[RequireComponent(typeof(ParrySystem))]
[DisallowMultipleComponent]
public class ParryBladeGuard : MonoBehaviour
{
    [Tooltip("Koruma yayinin acisi (derece).")]
    public float guardArc = 120f;
    [Tooltip("Bicagin oyuncuya en yakin noktasi.")]
    public float innerRadius = 0.2f;
    [Tooltip("Bicagin ucu (koruma menzili).")]
    public float outerRadius = 1.4f;
    [Tooltip("Koruma savurusunun suresi (sn); tempo hiziyla kisalir.")]
    public float guardDuration = 0.18f;
    [Tooltip("Taranacak layer'lar (dusman silahlari ve mermiler).")]
    public LayerMask layers = ~0;

    private ParrySystem parry;
    private ParryPerkController perks;
    private BladeSweep sweep;

    private void Awake()
    {
        parry = GetComponent<ParrySystem>();
        perks = GetComponent<ParryPerkController>();

        var child = new GameObject("ParryBladeGuardSweep");
        child.transform.SetParent(transform, false);
        sweep = child.AddComponent<BladeSweep>();
        sweep.layers = layers;
        sweep.bladeRadius = 0.15f;
        sweep.hitTriggers = true;
        sweep.trailInnerColor = new Color(1f, 1f, 1f, 0.35f);
        sweep.trailOuterColor = new Color(0.13f, 0.83f, 0.93f, 0.95f);
        sweep.trailTime = 0.3f;
        sweep.owner = gameObject;
        sweep.bladeContactHandler = HandleBladeContact;
    }

    /// <summary>
    /// Koruma bicagi bir dusman bicagina (BladeSweep) degdi: AttackHitbox yoluyla ayni karar
    /// (ParrySystem.TryBlockMelee, saldirgan konumu ve nesnesiyle); bloklanirsa dusman savurusu kesilir.
    /// </summary>
    private void HandleBladeContact(BladeSweep other, Vector2 point)
    {
        if (parry == null || !parry.IsParryActive) return;

        if (other.unparryable) return; // agir saldiri: parry'lenemez (kac ya da carpis)
        GameObject attacker = other.Owner;
        if (attacker == null || attacker.GetComponent<EnemyBase>() == null) return;

        if (parry.TryBlockMelee(attacker.transform.position, attacker))
            other.End();
    }

    private void OnEnable()
    {
        if (parry != null) parry.OnParryStarted += HandleParryStarted;
    }

    private void OnDisable()
    {
        if (parry != null) parry.OnParryStarted -= HandleParryStarted;
        if (sweep != null) sweep.End();
    }

    private void HandleParryStarted(Vector2 direction)
    {
        float speed = TempoManager.Instance != null ? Mathf.Max(0.01f, TempoManager.Instance.GetSpeedMultiplier()) : 1f;
        sweep.BeginArc(direction, innerRadius, outerRadius, guardArc, guardDuration / speed, false, HandleGuardHit, null);
    }

    private void HandleGuardHit(Collider2D col, Vector2 point)
    {
        if (parry == null || !parry.IsParryActive) return;

        var hitbox = col.GetComponent<AttackHitbox>() ?? col.GetComponentInParent<AttackHitbox>();
        if (hitbox != null)
        {
            Vector2 attackerPos = hitbox.owner != null ? (Vector2)hitbox.owner.transform.position : (Vector2)hitbox.transform.position;
            if (parry.TryBlockMelee(attackerPos, hitbox.gameObject))
                col.enabled = false; // AttackHitbox'in kendi parry yolu ile ayni davranis
            return;
        }

        if (!col.TryGetComponent<IDeflectable>(out var projectile)) return;
        if (projectile.ObjectOwner == gameObject || projectile.IsDeflected || !projectile.CanBeDeflected) return;
        if (!parry.TryDeflect(col.transform.position, col.gameObject)) return;

        DeflectContext context = perks != null ? perks.BuildDeflectContext() : DeflectContext.Default(gameObject);
        Vector2 normal = point - (Vector2)transform.position;
        if (normal.sqrMagnitude > 0.0001f)
        {
            context.useSurfaceNormal = true;
            context.deflectSurfaceNormal = normal.normalized;
        }
        projectile.Deflect(context);
    }
}
