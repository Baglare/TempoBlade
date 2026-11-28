using UnityEngine;

/// <summary>
/// Vurulan modelin git-gel tepkisi: model vurus yonunde savrulur ve yay gibi yerine doner.
/// Yalniz goruntudur (Iso3DVisual.extraOffset); oynanis konumu, carpisma ve yapay zeka etkilenmez.
/// Vurus duraklamasinda (zaman olcegi dusukken) bekler, duraklama bitince firlar: darbe "tutunup birakir".
/// Bilesen ilk vurusta Iso3DVisual'in oldugu nesneye eklenir.
/// </summary>
[DisallowMultipleComponent]
public class HitRecoil : MonoBehaviour
{
    [Tooltip("Yay sertligi: buyudukce daha hizli doner.")]
    public float stiffness = 260f;
    [Tooltip("Sonum: buyudukce daha az sallanir.")]
    public float damping = 17f;
    [Tooltip("En buyuk savrulma (oyun birimi).")]
    public float maxOffset = 0.45f;

    private Iso3DVisual visual;
    private Vector2 offset;
    private Vector2 velocity;
    private bool active;

    /// <summary>Hedefin modelini vurus yonunde iter. impulse: baslangic hizi (birim/sn); 5 hafif, 9 agir.</summary>
    public static void Kick(GameObject target, Vector2 direction, float impulse)
    {
        if (target == null || impulse <= 0f || direction.sqrMagnitude < 0.0001f) return;
        var visual = target.GetComponentInChildren<Iso3DVisual>();
        if (visual == null) return;
        var recoil = visual.GetComponent<HitRecoil>();
        if (recoil == null)
        {
            recoil = visual.gameObject.AddComponent<HitRecoil>();
            recoil.visual = visual;
        }

        recoil.velocity += direction.normalized * impulse;
        recoil.active = true;
    }

    private void Awake()
    {
        if (visual == null) visual = GetComponent<Iso3DVisual>();
    }

    private void Update()
    {
        if (!active || visual == null) return;

        // Sabit kucuk adimlarla coz: dusuk kare hizinda yay patlamasin.
        float remaining = Mathf.Min(Time.deltaTime, 0.05f);
        while (remaining > 0f)
        {
            float dt = Mathf.Min(remaining, 0.008f);
            remaining -= dt;
            Vector2 acceleration = -stiffness * offset - damping * velocity;
            velocity += acceleration * dt;
            offset += velocity * dt;
        }

        if (offset.sqrMagnitude > maxOffset * maxOffset)
            offset = offset.normalized * maxOffset;

        if (offset.sqrMagnitude < 0.000004f && velocity.sqrMagnitude < 0.0004f)
        {
            offset = Vector2.zero;
            velocity = Vector2.zero;
            active = false;
        }

        visual.extraOffset = offset;
    }

    private void OnDisable()
    {
        if (visual != null) visual.extraOffset = Vector2.zero;
        offset = Vector2.zero;
        velocity = Vector2.zero;
        active = false;
    }
}
