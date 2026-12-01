using UnityEngine;

/// <summary>
/// Tempo kademesine gore 3D modelin parlayan kisimlarini (boynuz, gozler, kilic, palto kenari) renklendirir.
/// Malzeme varliklarini degistirmez; MaterialPropertyBlock kullanir. Renkler stil panosu ile ayni:
/// T0 sonuk, T1 cyan, T2 mor, T3 kizil.
///
/// "materialNamePrefixes" bos ise listedeki renderer'in tamami boyanir (tek malzemeli gozler vb.).
/// Dolu ise yalnizca adi bu oneklerden biriyle baslayan malzeme yuvalari boyanir; ayni mesh'teki
/// deri, pirinc, celik gibi parlamayan yuvalara dokunulmaz.
/// </summary>
public class TempoEmissionDriver : MonoBehaviour
{
    public Renderer[] emissiveRenderers;

    [Tooltip("Dolu ise yalnizca adi bu oneklerle baslayan malzeme yuvalari boyanir.")]
    public string[] materialNamePrefixes;

    [Tooltip("Parlamayla birlikte taban rengini de boya (kapaliyken yalnizca emisyon degisir).")]
    public bool tintBaseColor = true;

    [ColorUsage(false, true)] public Color tier0 = new Color(0.12f, 0.12f, 0.12f);
    [ColorUsage(false, true)] public Color tier1 = new Color(0.13f, 0.83f, 0.93f) * 2f;
    [ColorUsage(false, true)] public Color tier2 = new Color(0.55f, 0.36f, 0.96f) * 3f;
    [ColorUsage(false, true)] public Color tier3 = new Color(0.94f, 0.27f, 0.27f) * 4f;
    [Tooltip("T4 (Taskin ustaligi, T3 ustunde gecici durum): akkor; nabiz gibi atar.")]
    [ColorUsage(false, true)] public Color tier4 = new Color(1f, 0.55f, 0.35f) * 6f;

    [Tooltip("Gecis suresi (saniye)")]
    public float blendTime = 0.25f;

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private MaterialPropertyBlock block;
    private Color current;
    private Color target;
    private bool[][] slotMask; // renderer basina: hangi malzeme yuvasi boyanacak (null = tum renderer)

    private void Start()
    {
        block = new MaterialPropertyBlock();
        BuildSlotMask();
        if (TempoManager.Instance != null)
        {
            TempoManager.Instance.OnTierChanged += OnTier;
            target = current = ColorFor(TempoManager.Instance.CurrentTier);
        }
        else
        {
            target = current = tier0;
        }

        Apply(current);
    }

    private void OnDestroy()
    {
        if (TempoManager.Instance != null)
            TempoManager.Instance.OnTierChanged -= OnTier;
    }

    private void BuildSlotMask()
    {
        slotMask = null;
        if (emissiveRenderers == null || materialNamePrefixes == null || materialNamePrefixes.Length == 0) return;

        slotMask = new bool[emissiveRenderers.Length][];
        for (int i = 0; i < emissiveRenderers.Length; i++)
        {
            var r = emissiveRenderers[i];
            if (r == null) continue;
            var mats = r.sharedMaterials;
            var mask = new bool[mats.Length];
            for (int m = 0; m < mats.Length; m++)
            {
                if (mats[m] == null) continue;
                foreach (var prefix in materialNamePrefixes)
                {
                    if (!string.IsNullOrEmpty(prefix) && mats[m].name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                    {
                        mask[m] = true;
                        break;
                    }
                }
            }
            slotMask[i] = mask;
        }
    }

    private void OnTier(TempoManager.TempoTier t) => target = ColorFor(t);

    private Color ColorFor(TempoManager.TempoTier t) => t switch
    {
        TempoManager.TempoTier.T1 => tier1,
        TempoManager.TempoTier.T2 => tier2,
        TempoManager.TempoTier.T3 => tier3,
        _ => tier0
    };

    private void Update()
    {
        // T4: kademe olayi degismez (T3 kalir); etkin kademe 4 iken hedef renk akkor ve atan bir nabiz.
        TempoManager tm = TempoManager.Instance;
        if (AstralSlice.Active)
        {
            // Dilim paleti: T3 kizili yok, T4'te nabiz yok. Alanlar degismez.
            target = AstralLegacyLook.Emission(tm != null ? Mathf.Clamp((int)tm.CurrentTier, 0, 3) : 0);
        }
        else if (tm != null && tm.EffectiveTierIndex >= 4)
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 9f);
            target = tier4 * pulse;
        }
        else if (tm != null)
        {
            target = ColorFor(tm.CurrentTier);
        }
        if (current == target) return;
        float k = blendTime <= 0f ? 1f : Time.unscaledDeltaTime / blendTime;
        current = Color.Lerp(current, target, Mathf.Clamp01(k * 4f));
        if (((Vector4)(current - target)).sqrMagnitude < 0.0001f) current = target;
        Apply(current);
    }

    /// <summary>
    /// Calisma aninda takilan ek renderer'lar (Asset Studio silahi, HeroWeaponSocket). Yalniz _EmissionColor yazilir
    /// (taban rengi boyanmaz; AstralWeapon emisyonu kendi maskesiyle karistirir). null ya da bos = ek yok.
    /// </summary>
    public void SetExtraRenderers(Renderer[] renderers)
    {
        extraRenderers = renderers;
        if (block == null) block = new MaterialPropertyBlock();
        ApplyExtras(current);
    }

    private Renderer[] extraRenderers;

    private void ApplyExtras(Color c)
    {
        if (extraRenderers == null) return;
        for (int i = 0; i < extraRenderers.Length; i++)
        {
            var r = extraRenderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor(EmissionId, c);
            r.SetPropertyBlock(block);
        }
    }

    private void Apply(Color c)
    {
        ApplyExtras(c);
        if (emissiveRenderers == null) return;
        Color baseColor = new Color(Mathf.Min(1f, c.r), Mathf.Min(1f, c.g), Mathf.Min(1f, c.b), 1f);
        for (int i = 0; i < emissiveRenderers.Length; i++)
        {
            var r = emissiveRenderers[i];
            if (r == null) continue;

            bool[] mask = slotMask != null && i < slotMask.Length ? slotMask[i] : null;
            if (mask == null)
            {
                r.GetPropertyBlock(block);
                block.SetColor(EmissionId, c);
                if (tintBaseColor) block.SetColor(BaseColorId, baseColor);
                r.SetPropertyBlock(block);
                continue;
            }

            for (int m = 0; m < mask.Length; m++)
            {
                if (!mask[m]) continue;
                r.GetPropertyBlock(block, m);
                block.SetColor(EmissionId, c);
                if (tintBaseColor) block.SetColor(BaseColorId, baseColor);
                r.SetPropertyBlock(block, m);
            }
        }
    }
}
