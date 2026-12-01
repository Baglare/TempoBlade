using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tempo'yu goruntuye cevirir: _AstralTempo ve olay darbelerini yazar (V2_SOZLESMESI.md bolum 5). Yalniz OKUR;
/// TempoManager'a hicbir sey yazmaz, mekanik kapilari degistirmez.
///
/// T0-T3: TempoManager.CurrentTier (yumusak gecis). T4 "Sessiz Tutulma": TempoManager.EffectiveTierIndex == 4 iken
/// (Taskin perk katmani yazar). T4'un KALAN SURE ORANI TempoManager.Overflow01'dir: T4'e yalniz sayac doluyken girilir,
/// surerken depolama kapalidir ve sayac kapasite/sure hizinda bosalir (FourthThreshold.BurnPerSecond).
/// SetTaskinVisual yalniz onizleme ve render testi icindir.
/// </summary>
[DefaultExecutionOrder(-200)]
[DisallowMultipleComponent]
public class AstralTempoDriver : MonoBehaviour
{
    [Header("Gecis")]
    [Tooltip("Kademe degerinin yumusama hizi (1/sn).")]
    public float tierBlend = 3.2f;
    [Tooltip("Tutulmanin gelis ve gidis suresi (sn).")]
    public float eclipseIn = 0.55f;
    public float eclipseOut = 0.9f;

    [Header("Enerji rengi (dogrusal HDR degil, sRGB)")]
    public Color calm = new Color(0.40f, 0.33f, 0.62f);
    public Color awake = new Color(0.545f, 0.361f, 0.965f);
    public Color cracked = new Color(0.62f, 0.38f, 1f);
    [Tooltip("T3: beyaza yaklasan mor.")]
    public Color broken = new Color(0.82f, 0.70f, 1f);
    public Color cyan = new Color(0.133f, 0.827f, 0.933f);
    [Tooltip("Kademe basina enerji siddeti (T0-T3).")]
    public Vector4 energyByTier = new Vector4(0.15f, 0.8f, 1.15f, 1.6f);

    [Header("Kahraman")]
    [Tooltip("Kahramanin anahtar isigi, arka kenari ve zemin havuzu (0 kapali). T4'te siluet icin soner.")]
    [Range(0f, 2f)] public float heroLight = 1f;

    [Header("Tempo Kanallari")]
    [Tooltip("Isigin T1, T2 ve T3'te ulastigi mesafe (0 kristal, 1 en uzak kanal). VfxSetup yerlesimden yazar.")]
    public Vector3 channelReach = new Vector3(0.16f, 0.55f, 1.03f);
    [Range(0f, 1.5f)] public float channelStrength = 0.85f;
    [Tooltip("Disa akis ve geri cekilme hizi (mesafe/sn).")]
    public float channelRise = 0.75f;
    public float channelFall = 1.9f;

    [Header("Kademe dalgasi")]
    public float waveSpeed = 22f;
    public float waveRange = 26f;

    private static readonly int TempoId = Shader.PropertyToID("_AstralTempo");
    private static readonly int StateId = Shader.PropertyToID("_AstralState");
    private static readonly int WaveId = Shader.PropertyToID("_AstralWave");
    private static readonly int WaveColorId = Shader.PropertyToID("_AstralWaveColor");
    private static readonly int ChannelId = Shader.PropertyToID("_AstralChannel");
    private static readonly int HeroId = Shader.PropertyToID("_AstralHero");
    private static readonly int EnergyAId = Shader.PropertyToID("_AstralEnergyA");
    private static readonly int EnergyBId = Shader.PropertyToID("_AstralEnergyB");

    public static AstralTempoDriver Instance { get; private set; }

    private float tier;
    private float pulse;
    private float eclipse;
    private float remaining = 1f;
    private float crack;
    private float clock;
    private float waveRadius;
    private float waveStrength;
    private Vector3 waveCenter;
    private Color waveColor = Color.white;

    private bool previewTaskin;
    private float previewRemaining = 1f;
    private int previewTier = -1;

    private Transform hero;
    private readonly List<Renderer> heroRenderers = new List<Renderer>(32);
    private bool heroMarked;
    private readonly List<Renderer> keyRenderers = new List<Renderer>(32);
    private float nextKeyScan;
    private float channelFront;
    private float channelMove;
    /// <summary>Kanal isiginin ulastigi mesafe (test icin).</summary>
    public float ChannelFront => channelFront;
    private bool written;
    /// <summary>Yumusatilmis kademe (0-3).</summary>
    public float SmoothTier => tier;
    /// <summary>T4 tutulma siddeti (0-1).</summary>
    public float Eclipse => eclipse;
    /// <summary>T4'un kalan sure orani (1 yeni basladi, 0 bitti).</summary>
    public float EclipseRemaining => remaining;

    /// <summary>Yalniz onizleme ve render testi: T4 gorselini elle acar. Oyunda TempoManager'in durumu okunur.</summary>
    public void SetTaskinVisual(bool on) => previewTaskin = on;

    /// <summary>Onizlemede kalan sure orani (oyunda TempoManager.Overflow01 kullanilir).</summary>
    public void SetTaskinPreviewRemaining(float remaining01) => previewRemaining = Mathf.Clamp01(remaining01);

    /// <summary>Onizlemede kademeyi sabitler (0-3); -1 geri birakir.</summary>
    public void SetPreviewTier(int value) => previewTier = Mathf.Clamp(value, -1, 3);

    private void OnEnable() => Instance = this;

    private void OnDisable()
    {
        MarkHero(false);
        ClearKey();
        ClearGlobals();
        if (Instance == this) Instance = null;
    }

    private void LateUpdate()
    {
        if (!AstralSlice.Active)
        {
            if (written)
            {
                MarkHero(false);
                ClearKey();
                ClearGlobals();
            }
            return;
        }
        Tick(Time.unscaledDeltaTime);
    }

    /// <summary>Bir adim ilerletir ve globalleri yazar. Edit Mode onizlemesi elle cagirir.</summary>
    public void Tick(float dt)
    {
        clock += dt;
        TempoManager tm = TempoManager.Instance;
        int wanted = previewTier >= 0 ? previewTier : tm != null ? Mathf.Clamp((int)tm.CurrentTier, 0, 3) : 0;
        bool t4 = previewTaskin || (tm != null && tm.EffectiveTierIndex >= 4);
        if (previewTaskin) wanted = 3;

        tier = Mathf.Lerp(tier, wanted, 1f - Mathf.Exp(-tierBlend * dt));
        if (Mathf.Abs(tier - wanted) < 0.002f) tier = wanted;
        eclipse = Mathf.MoveTowards(eclipse, t4 ? 1f : 0f, dt / Mathf.Max(0.01f, t4 ? eclipseIn : eclipseOut));
        if (t4) remaining = previewTaskin ? previewRemaining : Mathf.Clamp01(tm.Overflow01);
        // Catlaklar T2 sonunda kiyida belirir, T3'te merkeze yurur; inerken daha yavas kapanir.
        float crackWanted = Mathf.Clamp01((tier - 1.75f) / 1.25f) * 0.85f;
        crack = Mathf.MoveTowards(crack, crackWanted, dt * (crackWanted > crack ? 1.4f : 0.6f));
        pulse = Mathf.MoveTowards(pulse, 0f, dt / 0.45f);
        // Kanal kademe tam sayisini izler; yukseliste disa akar, dususte kisa surede geri cekilir. T4'te shader soner.
        float reach = wanted <= 0 ? 0f : wanted == 1 ? channelReach.x : wanted == 2 ? channelReach.y : channelReach.z;
        float before = channelFront;
        channelFront = Mathf.MoveTowards(channelFront, reach, dt * (reach > channelFront ? channelRise : channelFall));
        float moving = Mathf.Abs(channelFront - before) > 1e-5f ? Mathf.Sign(channelFront - before) : 0f;
        channelMove = Mathf.MoveTowards(channelMove, moving, dt * 5f);

        if (waveStrength > 0f)
        {
            waveRadius += waveSpeed * dt;
            if (waveRadius >= waveRange) waveStrength = 0f;
        }

        Write();
        MarkHero(eclipse > 0.002f);
        ScanKey();
        AstralGlitch.Eclipse = eclipse;
        AstralGlitch.EclipseCenter = hero != null ? hero.position + UpAxis : Vector3.zero;
    }

    private static Vector3 UpAxis => Iso3DSettings.Tilt * Vector3.up;

    private void Write()
    {
        written = true;
        float intensity = Mathf.Clamp01(tier / 3f);
        Shader.SetGlobalVector(TempoId, new Vector4(tier, intensity, pulse, clock));
        Shader.SetGlobalVector(StateId, new Vector4(eclipse, remaining, crack, 0f));

        Color a = tier < 1f ? Color.Lerp(calm, awake, tier)
            : tier < 2f ? Color.Lerp(awake, cracked, tier - 1f)
            : Color.Lerp(cracked, broken, tier - 2f);
        float e = tier < 1f ? Mathf.Lerp(energyByTier.x, energyByTier.y, tier)
            : tier < 2f ? Mathf.Lerp(energyByTier.y, energyByTier.z, tier - 1f)
            : Mathf.Lerp(energyByTier.z, energyByTier.w, tier - 2f);
        Shader.SetGlobalVector(EnergyAId, a.linear * (e * (1f + 0.6f * pulse)));
        Shader.SetGlobalVector(EnergyBId, cyan.linear * (0.4f + 1.4f * Mathf.Clamp01(tier - 1.5f)));

        Shader.SetGlobalVector(ChannelId, new Vector4(channelFront, AstralFeatures.Channels ? channelStrength : 0f, channelMove, 0f));
        Vector3 foot = hero != null ? hero.position : Vector3.zero;
        Shader.SetGlobalVector(HeroId, new Vector4(foot.x, foot.y, foot.z, hero != null ? heroLight * (1f - eclipse) : 0f));

        float fade = waveStrength > 0f ? waveStrength * Mathf.Clamp01(1.25f - waveRadius / waveRange) : 0f;
        Shader.SetGlobalVector(WaveId, new Vector4(waveCenter.x, waveCenter.y, waveCenter.z, fade > 0f ? Mathf.Max(0.01f, waveRadius) : 0f));
        Color w = waveColor.linear;
        Shader.SetGlobalVector(WaveColorId, new Vector4(w.r, w.g, w.b, fade));
    }

    /// <summary>Olay darbesi: enerji rengini kisa sure guclendirir (en buyugu kalir).</summary>
    public void Pulse(float amount) => pulse = Mathf.Max(pulse, Mathf.Clamp01(amount));

    /// <summary>Yerden yayilan dalga. T4'te calismaz (Sessiz Tutulma).</summary>
    public void Wave(Vector3 worldCenter, Color color, float strength)
    {
        if (eclipse > 0.5f) return;
        waveCenter = worldCenter;
        waveColor = color;
        waveStrength = Mathf.Max(0f, strength);
        waveRadius = 0.2f;
    }

    // ------------------------------------------------------------------ kahraman

    /// <summary>T4 silueti ve halesi icin kahramanin gorsel koku (AstralVfxDirector baglar).</summary>
    public void SetHero(Transform visualRoot)
    {
        if (hero == visualRoot) return;
        MarkHero(false);
        ClearKey();
        nextKeyScan = 0f;
        hero = visualRoot;
    }

    public Transform Hero => hero;

    // Model ya da kostum sonradan degisebilir: yarim saniyede bir yeniden taranir (liste yeniden kullanilir).
    private void ScanKey()
    {
        if (hero == null || clock < nextKeyScan) return;
        nextKeyScan = clock + 0.5f;
        ClearKey();
        hero.GetComponentsInChildren(false, keyRenderers);
        for (int i = 0; i < keyRenderers.Count; i++)
            if (keyRenderers[i] is SkinnedMeshRenderer || keyRenderers[i] is MeshRenderer)
                keyRenderers[i].renderingLayerMask |= AstralScreenFeature.HeroKeyLayer;
    }

    private void ClearKey()
    {
        for (int i = 0; i < keyRenderers.Count; i++)
            if (keyRenderers[i] != null) keyRenderers[i].renderingLayerMask &= ~AstralScreenFeature.HeroKeyLayer;
        keyRenderers.Clear();
    }

    private void MarkHero(bool on)
    {
        if (on == heroMarked) return;
        if (on)
        {
            if (hero == null) return;
            heroRenderers.Clear();
            hero.GetComponentsInChildren(false, heroRenderers);
            for (int i = heroRenderers.Count - 1; i >= 0; i--)
            {
                Renderer r = heroRenderers[i];
                // Silah kendi kirilma otelemesini kullanir; siluet yalniz beden aglarina cizilir.
                bool body = r is SkinnedMeshRenderer || r is MeshRenderer;
                if (!body || r.GetComponentInParent<WeaponVisual>() != null || !r.enabled) heroRenderers.RemoveAt(i);
                else r.renderingLayerMask |= AstralScreenFeature.HeroRenderingLayer;
            }
            heroMarked = true;
        }
        else
        {
            for (int i = 0; i < heroRenderers.Count; i++)
                if (heroRenderers[i] != null) heroRenderers[i].renderingLayerMask &= ~AstralScreenFeature.HeroRenderingLayer;
            heroRenderers.Clear();
            heroMarked = false;
        }
    }

    public void ClearGlobals()
    {
        written = false;
        Shader.SetGlobalVector(TempoId, Vector4.zero);
        Shader.SetGlobalVector(StateId, Vector4.zero);
        Shader.SetGlobalVector(WaveId, Vector4.zero);
        Shader.SetGlobalVector(WaveColorId, Vector4.zero);
        Shader.SetGlobalVector(EnergyAId, Vector4.zero);
        Shader.SetGlobalVector(EnergyBId, Vector4.zero);
        Shader.SetGlobalVector(HeroId, Vector4.zero);
        Shader.SetGlobalVector(ChannelId, Vector4.zero);
        AstralGlitch.Eclipse = 0f;
    }
}
