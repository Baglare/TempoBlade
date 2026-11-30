using UnityEngine;

/// <summary>
/// Asset Studio silah prefab'inin kok bileseni (WPN_&lt;id&gt;_&lt;rol&gt;). Kok Grip noktasindadir: +z bicak yonu, +x keskin kenar.
/// Koprü (AssetStudioBridge) alanlari doldurur. Bicak noktalari yalniz gorunum/izleme icindir; hasar yetkisi
/// PlayerCombat prosedurel yayindadir (sozlesme bolum 0.2).
///
/// TempoBlade/AstralWeapon parametreleri (_Fracture, _GlitchAmount) MaterialPropertyBlock ile yazilir: malzeme
/// varliklari degismez, ayni malzemeyi paylasan baska silah etkilenmez. Diger sistemlerin (TempoEmissionDriver,
/// ModelHitFlash) blok degerleri korunur (once okunur, sonra yazilir).
/// </summary>
[DisallowMultipleComponent]
public class WeaponVisual : MonoBehaviour
{
    public string weaponId;
    [Tooltip("main (sag el) ya da off (sol el).")]
    public string role = "main";
    public Transform bladeBase;
    public Transform bladeTip;
    [Tooltip("Iki elli tutusta sol elin noktasi (yoksa bos).")]
    public Transform gripOff;
    public Renderer[] renderers;

    private static readonly int FractureId = Shader.PropertyToID("_Fracture");
    private static readonly int GlitchId = Shader.PropertyToID("_GlitchAmount");

    private static MaterialPropertyBlock block;
    private float appliedFracture = -1f;
    private float appliedGlitch = -1f;

    public float Fracture => Mathf.Max(0f, appliedFracture);
    public float Glitch => Mathf.Max(0f, appliedGlitch);

    /// <summary>Kabugun ayrilma miktari (0-1).</summary>
    public void SetFracture(float value) => SetParams(value, appliedGlitch < 0f ? 0f : appliedGlitch);

    /// <summary>Glitch (0-1); yalniz olay aninda sifirdan buyuk tutulmali.</summary>
    public void SetGlitch(float value) => SetParams(appliedFracture < 0f ? 0f : appliedFracture, value);

    public void SetParams(float fracture, float glitch)
    {
        fracture = Mathf.Clamp01(fracture);
        glitch = Mathf.Clamp01(glitch);
        if (Mathf.Abs(fracture - appliedFracture) < 0.0005f && Mathf.Abs(glitch - appliedGlitch) < 0.0005f) return;
        appliedFracture = fracture;
        appliedGlitch = glitch;
        if (renderers == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetFloat(FractureId, fracture);
            block.SetFloat(GlitchId, glitch);
            r.SetPropertyBlock(block);
        }
    }

    /// <summary>Alanlar bossa cocuklardan doldurur (elle kurulan prefab icin; koprü zaten doldurur).</summary>
    public void AutoFill()
    {
        if (bladeBase == null) bladeBase = FindChild("BladeBase");
        if (bladeTip == null) bladeTip = FindChild("BladeTip");
        if (gripOff == null) gripOff = FindChild("GripOff");
        if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<Renderer>(true);
    }

    private Transform FindChild(string childName)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.name == childName) return t;
        return null;
    }

    private void Awake()
    {
        AutoFill();
    }
}
