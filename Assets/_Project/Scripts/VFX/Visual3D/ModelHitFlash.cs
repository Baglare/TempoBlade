using UnityEngine;

/// <summary>
/// 3D modelin vurus parlamasi: modelin butun renderer'larini cok kisa bir sure tek renge boyar, sonra eski haline dondurur.
/// Malzeme varliklarina dokunmaz (MaterialPropertyBlock). Eski 2D HitFlash'in yerini alir.
/// Kullanim: ModelHitFlash.Flash(dusmanVeyaOyuncuNesnesi). Bilesen ilk cagrida Iso3DVisual'in oldugu nesneye eklenir;
/// 3D modeli olmayan nesnede hicbir sey yapmaz.
/// </summary>
[DisallowMultipleComponent]
public class ModelHitFlash : MonoBehaviour
{
    public Color flashColor = Color.white;
    public float duration = 0.07f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    private Renderer[] renderers;
    private MaterialPropertyBlock[] saved;
    private MaterialPropertyBlock work;
    private float until;
    private bool flashing;

    /// <summary>Hedefin 3D modelini parlatir. Hedefte Iso3DVisual yoksa sessizce doner.</summary>
    public static void Flash(GameObject target, Color? color = null, float seconds = -1f)
    {
        if (target == null) return;
        var visual = target.GetComponentInChildren<Iso3DVisual>();
        if (visual == null) return;
        var flash = visual.GetComponent<ModelHitFlash>();
        if (flash == null) flash = visual.gameObject.AddComponent<ModelHitFlash>();
        flash.Play(color ?? flash.flashColor, seconds > 0f ? seconds : flash.duration);
    }

    public void Play(Color color, float seconds)
    {
        if (renderers == null)
        {
            var all = GetComponentsInChildren<Renderer>(true);
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var r in all)
                if (r is SkinnedMeshRenderer || r is MeshRenderer) list.Add(r);
            renderers = list.ToArray();
            saved = new MaterialPropertyBlock[renderers.Length];
            for (int i = 0; i < saved.Length; i++) saved[i] = new MaterialPropertyBlock();
            work = new MaterialPropertyBlock();
        }

        if (!flashing)
        {
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].GetPropertyBlock(saved[i]);
        }

        for (int i = 0; i < renderers.Length; i++)
        {
            var r = renderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(work);
            work.SetColor(BaseColorId, color);
            work.SetColor(EmissionId, color * 0.6f);
            r.SetPropertyBlock(work);
        }

        flashing = true;
        until = Time.unscaledTime + Mathf.Max(0.01f, seconds);
    }

    private void Update()
    {
        if (!flashing || Time.unscaledTime < until) return;
        Restore();
    }

    private void OnDisable()
    {
        if (flashing) Restore();
    }

    private void Restore()
    {
        flashing = false;
        if (renderers == null) return;
        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null) renderers[i].SetPropertyBlock(saved[i]);
    }
}
