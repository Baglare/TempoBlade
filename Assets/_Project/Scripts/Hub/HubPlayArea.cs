using UnityEngine;

/// <summary>
/// Hub'in yurunebilir alani (dunya koordinatlari). HubRuntimeWallBuilder gorunmez duvarlari ve
/// Iso3DArena zemini buna gore kurar. Eskiden bu alan hub yapilarinin 2D sprite sinirlarindan
/// turetiliyordu; yapilar 3D modele gecince sprite'lar kaldirildi ve alan acik veri oldu.
/// Scene gorunumunde secilince cerceve olarak cizilir.
/// </summary>
[DisallowMultipleComponent]
public class HubPlayArea : MonoBehaviour
{
    [Tooltip("Alanin merkezi (dunya).")]
    public Vector2 center;
    [Tooltip("Alanin boyutu (dunya birimi). Duvarlar bunun disina, kenar payi kadar uzaga kurulur.")]
    public Vector2 size = new Vector2(16f, 10f);

    public Bounds Bounds => new Bounds(center, new Vector3(size.x, size.y, 0f));

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.13f, 0.83f, 0.93f, 0.6f);
        Gizmos.DrawWireCube(center, new Vector3(size.x, size.y, 0f));
    }
}
