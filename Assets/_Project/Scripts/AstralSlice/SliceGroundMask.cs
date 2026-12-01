using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Dilimde yurunebilir alanin disina, zeminin hemen ustune yalniz DERINLIK yazan bir serit serer. Zemin efektleri (2D
/// uyari katmani, dusman yaylari, AstralFX halkalari) korkulugun otesinde, ucurumun ustunde devam etmez. Renk yazmaz;
/// opak nesneler ve sis ondan once cizildigi icin etkilenmez. Oynanisa dokunmaz.
/// Bilinen sinir: seritten asagida kalan saydam parcaciklar da (serit genisligi kadar) gizlenir.
/// </summary>
[DisallowMultipleComponent]
public class SliceGroundMask : MonoBehaviour
{
    public Shader shader;
    [Tooltip("Disbukey sinir (x, z metre), saat yonunun tersine.")]
    public Vector2[] outline;

    private const float Gap = 0.35f;   // yurunebilir alandan bu kadar sonra baslar
    private const float Width = 6f;
    private const float Height = 0.06f;

    private GameObject body;
    private Mesh mesh;
    private Material material;

    private void OnEnable()
    {
        if (shader == null || !shader.isSupported || outline == null || outline.Length < 3) return;
        int n = outline.Length;
        Vector2[] near = Offset(Gap), far = Offset(Gap + Width);
        var vertices = new Vector3[n * 2];
        var triangles = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            vertices[i * 2] = Iso3DSettings.Tilt * new Vector3(near[i].x, Height, near[i].y);
            vertices[i * 2 + 1] = Iso3DSettings.Tilt * new Vector3(far[i].x, Height, far[i].y);
            int a = i * 2, b = (i + 1) % n * 2, t = i * 6;
            triangles[t] = a; triangles[t + 1] = a + 1; triangles[t + 2] = b + 1;
            triangles[t + 3] = a; triangles[t + 4] = b + 1; triangles[t + 5] = b;
        }
        mesh = new Mesh { name = "SliceGroundMask", hideFlags = HideFlags.DontSave, vertices = vertices, triangles = triangles };
        mesh.RecalculateBounds();
        material = new Material(shader) { name = "SliceGroundMask (runtime)", hideFlags = HideFlags.DontSave };
        body = new GameObject("SliceGroundMask") { hideFlags = HideFlags.DontSave, layer = Mathf.Max(0, Iso3DLayer.Index) };
        body.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = body.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // Her kenar disari kaydirilir, komsu kenarlarin kesisimi alinir (capraz koselerde genislik korunur).
    private Vector2[] Offset(float distance)
    {
        int n = outline.Length;
        var result = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 p = outline[i];
            Vector2 a = (p - outline[(i + n - 1) % n]).normalized, b = (outline[(i + 1) % n] - p).normalized;
            Vector2 na = new Vector2(a.y, -a.x), nb = new Vector2(b.y, -b.x); // saat yonunun tersinde dis normal
            result[i] = p + (na + nb) * (distance / Mathf.Max(0.2f, 1f + Vector2.Dot(na, nb)));
        }
        return result;
    }

    private void OnDisable()
    {
        if (body != null) Destroy(body);
        if (mesh != null) Destroy(mesh);
        if (material != null) Destroy(material);
    }
}
