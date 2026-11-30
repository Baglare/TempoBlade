using UnityEngine;

/// <summary>
/// Kilicla parry: parry basladiginda kilic, parry yonunde kisa bir koruma yayi cizer (BladeSweep).
/// Yay savrulan dusman bicagina (BladeSweep) degerse ParrySystem.TryBlockMelee, mermiye (IDeflectable)
/// degerse ParrySystem.TryDeflect + Deflect cagrilir. Yon, perfect pencere, sayac ve tempo kurallari
/// tamamen ParrySystem'de kalir; bu bilesen yalnizca temasin NEREDE ve NE ZAMAN oldugunu belirler.
/// Mevcut temas yolu (ParrySystem mermi taramasi) degismeden calismaya devam eder.
/// </summary>
[RequireComponent(typeof(ParrySystem))]
[DisallowMultipleComponent]
public class ParryBladeGuard : MonoBehaviour
{
    [Tooltip("ESKI: V3'te cizilen yay gercek sektordur (ParrySystem.CurrentHalfAngle x 2); bu alan okunmaz.")]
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
    private BladeSweep sweep;

    private void Awake()
    {
        parry = GetComponent<ParrySystem>();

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
    /// Koruma bicagi bir dusman bicagina (BladeSweep) degdi: karar ParrySystem.TryBlockMelee ile TEMAS NOKTASINDAN verilir
    /// (V3 tasarim 3.2: saldirganin merkezi degil, bicagin geldigi yon); bloklanirsa dusman savurusu kesilir.
    /// </summary>
    private void HandleBladeContact(BladeSweep other, Vector2 point)
    {
        if (parry == null || !parry.IsParryActive) return;

        if (other.unparryable) return; // agir saldiri: parry'lenemez (kac ya da carpis)
        GameObject attacker = other.Owner;
        if (attacker == null || attacker.GetComponent<EnemyBase>() == null) return;

        // Savurusun tasidigi tehdit kimligi: ayni saldiri govde temasinda tekrar odullendirilmez.
        Vector2 approach = point - (Vector2)transform.position;
        if (parry.TryBlockMelee(point, approach, attacker, other.threatId))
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
        // V3 P9: Parry penceresi Tempo hiziyla daralmaz; koruma supurmesi de daralmaz.
        const float speed = 1f;
        // V3: cizilen ve taranan yay gercek savunma sektorudur (eskiden 120 derece cizilip 28 derece karar veriliyordu).
        float arc = parry != null ? parry.CurrentHalfAngle * 2f : guardArc;
        sweep.BeginArc(direction, innerRadius, outerRadius, arc, guardDuration / speed, false, HandleGuardHit, null);
    }

    private void HandleGuardHit(Collider2D col, Vector2 point)
    {
        if (parry == null || !parry.IsParryActive) return;

        if (!col.TryGetComponent<IDeflectable>(out var projectile)) return;
        if (projectile.ObjectOwner == gameObject || projectile.IsDeflected || !projectile.CanBeDeflected) return;
        if (!parry.TryDeflect(col.transform.position, col.gameObject)) return;

        DeflectContext context = parry != null ? parry.BuildDeflectContext() : DeflectContext.Default(gameObject);
        Vector2 normal = point - (Vector2)transform.position;
        if (normal.sqrMagnitude > 0.0001f)
        {
            context.useSurfaceNormal = true;
            context.deflectSurfaceNormal = normal.normalized;
        }
        projectile.Deflect(context);
    }
}
