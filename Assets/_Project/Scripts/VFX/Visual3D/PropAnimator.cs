using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 2.5D yapi canlandirmasi (portal, kapi, demirci, dukkan). Docs/design/varliklar-2-5d.md
/// - "Swirl" / "SwirlCore" adli parcalar kendi ekseni etrafinda doner (portal enerjisi).
/// - Isik yayan malzemeler (adi "Glow" iceren) yavasca nabiz atar (MaterialPropertyBlock; paylasilan malzemeyi degistirmez).
/// - Varsa cocuk Light'in siddeti nabizla birlikte oynar.
/// Yalnizca gorseldir; oynanisa etkisi yoktur.
/// </summary>
public class PropAnimator : MonoBehaviour
{
    public float swirlDegreesPerSecond = 40f;
    public float pulseSpeed = 1.6f;
    [Range(0f, 1f)] public float pulseAmount = 0.35f;

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    private readonly List<Transform> swirls = new List<Transform>();
    private readonly List<(Renderer r, int index, Color baseEmission)> glows = new List<(Renderer, int, Color)>();
    private Light[] lights;
    private float[] lightBase;
    private MaterialPropertyBlock block;
    private float phase;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        phase = Random.value * 10f;
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("Swirl")) swirls.Add(t);

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && mats[i].name.Contains("Glow") && mats[i].HasProperty(EmissionId))
                    glows.Add((r, i, mats[i].GetColor(EmissionId)));
        }

        lights = GetComponentsInChildren<Light>(true);
        lightBase = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++) lightBase[i] = lights[i].intensity;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        for (int i = 0; i < swirls.Count; i++)
        {
            float dir = i % 2 == 0 ? 1f : -1.6f; // cekirdek ters yonde, daha hizli
            swirls[i].Rotate(0f, swirlDegreesPerSecond * dir * dt, 0f, Space.Self);
        }

        float k = 1f + pulseAmount * Mathf.Sin((Time.time + phase) * pulseSpeed * Mathf.PI * 2f * 0.5f);
        foreach (var (r, index, baseEmission) in glows)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block, index);
            block.SetColor(EmissionId, baseEmission * k);
            r.SetPropertyBlock(block, index);
        }
        for (int i = 0; i < lights.Length; i++)
            if (lights[i] != null) lights[i].intensity = lightBase[i] * k;
    }
}
