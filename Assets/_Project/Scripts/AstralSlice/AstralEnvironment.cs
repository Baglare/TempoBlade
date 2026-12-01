using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Layout'tan uretilen cevrenin calisma ani: koku oyun egimine oturtur ve kademe tepkilerini surer. Yalniz gorunumdur;
/// carpisma SliceRoom prefab'indadir. Kakma ve catlak isimasi malzemenin _TierEmission alanindadir (shader surer),
/// burada yalniz hareket vardir (kristal nefesi de
/// shader'dadir). Uretici: Editor/AssetStudio/AstralEnvBridge.
/// </summary>
[DisallowMultipleComponent]
public class AstralEnvironment : MonoBehaviour
{
    /// <summary>
    /// Zemin, kakma ve catlak aglari y = 0'in en cok 2,2 cm ustune cikar; 2D uyari katmani (IsoStage) tam y = 0'dadir
    /// ve derinlik testlidir. Kok bu kadar indirilir ki dusman uyarilari hicbir yerde kakmanin altinda kalmasin.
    /// </summary>
    public const float GroundDrop = 0.025f;

    [Serializable]
    public class Mover
    {
        public Transform target;
        [Header("Kademe 2: yerinden oynama")]
        public Vector3 shiftOffset;
        public Vector3 shiftEuler;
        public float shiftFade;
        [Header("Kademe 3: yukselme")]
        public float riseHeight;
        public Vector3 riseEuler;
        public float riseFade;
        [Header("Surekli")]
        public float bobHeight;
        public float bobPeriod;
        public float bobPhase;
        public Vector3 spinAxis;
        public float spinSpeed;
        public Vector4 spinTierScale = Vector4.one;

        [NonSerialized] public Vector3 restPosition;
        [NonSerialized] public Quaternion restRotation;
        [NonSerialized] public float shift, rise, spin;
    }

    public List<Mover> movers = new List<Mover>();
    public int shiftTier = 2;
    public int riseTier = 3;

    [Tooltip("Arena merkezinden kenara uzaklik (m); sis ve catlak yayilimi bunu olcer.")]
    public float halfExtent = 16f;

    [Header("Atmosfer (layout yetkili)")]
    public bool hasAtmosphere;
    public AstralAtmosphere atmosphere;
    [Tooltip("Ay: golgeli ana isik.")]
    public Light moon;

    private Light previousSun;
    private Light characterLight;
    private bool characterLightWasOn;

    /// <summary>Cevrenin oyun egimindeki durusu. Uretici (AstralSliceBuilder) ve Awake ayni degeri yazar.</summary>
    public static void ApplyPose(Transform root) =>
        root.SetPositionAndRotation(Iso3DSettings.Tilt * (Vector3.down * GroundDrop), Iso3DSettings.Tilt);

    private void Awake()
    {
        ApplyPose(transform); // sahneye yazilan durusla ayni deger; editorde prefab dogrudan acilirsa da dogru olur
        for (int i = 0; i < movers.Count; i++)
        {
            Mover m = movers[i];
            if (m.target == null) continue;
            m.restPosition = m.target.localPosition;
            m.restRotation = m.target.localRotation;
        }
    }

    private void OnEnable()
    {
        if (hasAtmosphere) AstralRenderScope.SetAtmosphere(atmosphere);
        previousSun = RenderSettings.sun;
        if (moon != null) RenderSettings.sun = moon;
    }

    private void OnDisable()
    {
        AstralRenderScope.SetAtmosphere(null);
        if (RenderSettings.sun == moon) RenderSettings.sun = previousSun;
        if (characterLight != null) characterLight.enabled = characterLightWasOn;
        characterLight = null;
    }

    // Forward+'ta Light.cullingMask garanti degildir: golgesiz Iso3DLight zemine de duser ve ana isik secilip ay
    // golgesini yok edebilir. Isik calisma aninda da kurulabildigi icin bulunana kadar aranir.
    private void HideCharacterLight()
    {
        if (characterLight != null) return;
        GameObject go = GameObject.Find("Iso3DLight");
        if (go == null) go = GameObject.Find("Iso3DLight (runtime)");
        characterLight = go != null ? go.GetComponent<Light>() : null;
        if (characterLight == null) return;
        characterLightWasOn = characterLight.enabled;
        characterLight.enabled = false;
    }

    private void Update()
    {
        HideCharacterLight();
        // Kapsam arenayi 16 m varsayar; gercek deger her etkinlesmede yeniden yazilir (kapsam acilirken ustune yazabilir).
        if (AstralRenderScope.Current != null && AstralRenderScope.Current.Applied)
            AstralRenderScope.SetArena(Vector3.zero, halfExtent);

        AstralTempoDriver driver = AstralTempoDriver.Instance;
        float tier = driver != null ? driver.SmoothTier : 0f;
        float dt = Time.deltaTime;
        float time = Time.time;

        for (int i = 0; i < movers.Count; i++)
        {
            Mover m = movers[i];
            if (m.target == null) continue;
            m.shift = Step(m.shift, tier, shiftTier, m.shiftFade, dt);
            m.rise = Step(m.rise, tier, riseTier, m.riseFade, dt);
            m.spin = Mathf.Repeat(m.spin + m.spinSpeed * TierScale(m.spinTierScale, tier) * dt, 360f);

            float shift = Smooth(m.shift), rise = Smooth(m.rise);
            float bob = m.bobHeight > 0f && m.bobPeriod > 0f
                ? Mathf.Sin((time / m.bobPeriod + m.bobPhase) * Mathf.PI * 2f) * m.bobHeight : 0f;
            m.target.localPosition = m.restPosition + m.shiftOffset * shift + Vector3.up * (m.riseHeight * rise + bob);
            Quaternion turn = Quaternion.Euler(m.shiftEuler * shift + m.riseEuler * rise);
            if (m.spinSpeed != 0f) turn *= Quaternion.AngleAxis(m.spin, m.spinAxis);
            m.target.localRotation = m.restRotation * turn;
        }

    }

    private static float Step(float value, float tier, int threshold, float fade, float dt) =>
        Mathf.MoveTowards(value, tier >= threshold - 0.5f ? 1f : 0f, dt / Mathf.Max(0.05f, fade));

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    private static float TierScale(Vector4 scale, float tier)
    {
        int low = Mathf.Clamp((int)tier, 0, 3);
        return Mathf.Lerp(scale[low], scale[Mathf.Min(3, low + 1)], tier - low);
    }
}
