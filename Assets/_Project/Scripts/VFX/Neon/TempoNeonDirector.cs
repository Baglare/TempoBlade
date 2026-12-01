using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Neon Tempo ortak durumu: yogunluk, patlama (burst), glitch ve kademe renkleri.
/// Shader'lar global degiskenleri okur (_TempoNeonParams, _TempoNeonColor, _TempoNeonColor2, _TempoNeonTime);
/// diger C# katmanlari (karakter kabuklari, isiklar) bu sinif uzerinden okur. Tasarim: Docs/design/neon-tempo.md
/// </summary>
public static class TempoNeon
{
    internal static float intensity;
    internal static int tier;
    internal static float burst;
    internal static float glitch;
    internal static UnityEngine.Color color = new UnityEngine.Color(0.35f, 0.33f, 0.42f, 1f);
    internal static UnityEngine.Color color2 = new UnityEngine.Color(0.3f, 0.3f, 0.3f, 1f);

    private static readonly System.Collections.Generic.Dictionary<string, Shader> shaders = new System.Collections.Generic.Dictionary<string, Shader>();

    public static float Intensity => intensity;
    public static int Tier => tier;
    public static float Burst => burst;
    public static float Glitch => glitch;
    public static Color Color => color;
    public static Color Color2 => color2;
    public static float SettingMultiplier => TempoSettings.NeonEffects;

    /// <summary>Tier degisince (eskiTier, yeniTier).</summary>
    public static event Action<int, int> OnTierShift;

    /// <summary>Patlamaya ekler (0..1'e kirpilir) ve kisa bir glitch tetikler. Oyuncu ayar carpani uygulanir.</summary>
    public static void Kick(float amount)
    {
        float mul = SettingMultiplier;
        if (mul <= 0.001f || amount <= 0f) return;
        burst = Mathf.Clamp01(burst + amount * mul);
        TempoNeonDirector.NotifyKick(amount);
    }

    /// <summary>Resources/Shaders altindan shader yukler (onbellekli); bulunamazsa null.</summary>
    public static Shader LoadShader(string fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return null;
        if (shaders.TryGetValue(fileName, out Shader s) && s != null) return s;
        s = Resources.Load<Shader>("Shaders/" + fileName);
        if (s != null) shaders[fileName] = s;
        return s;
    }

    internal static void RaiseTierShift(int oldTier, int newTier)
    {
        OnTierShift?.Invoke(oldTier, newTier);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        intensity = 0f; tier = 0; burst = 0f; glitch = 0f;
        color = new UnityEngine.Color(0.35f, 0.33f, 0.42f, 1f);
        color2 = new UnityEngine.Color(0.3f, 0.3f, 0.3f, 1f);
        shaders.Clear();
        OnTierShift = null;
    }
}

/// <summary>
/// Her kare tempodan neon yogunlugunu hesaplar, global shader degiskenlerini yazar, ekran katmanini
/// ve (yalniz oynanista) post-processing Volume'unu surer. Kendiliginden olusur, DontDestroyOnLoad.
/// Yalniz gorsel: oynanisi degistirmez.
/// </summary>
public class TempoNeonDirector : MonoBehaviour
{
    public static TempoNeonDirector Instance { get; private set; }

    private static readonly int ParamsId = Shader.PropertyToID("_TempoNeonParams");
    private static readonly int ColorId = Shader.PropertyToID("_TempoNeonColor");
    private static readonly int Color2Id = Shader.PropertyToID("_TempoNeonColor2");
    private static readonly int TimeId = Shader.PropertyToID("_TempoNeonTime");

    private static readonly UnityEngine.Color[] Primary =
    {
        new UnityEngine.Color(0.35f, 0.33f, 0.42f, 1f),
        new UnityEngine.Color32(0x22, 0xD3, 0xEE, 0xFF),
        new UnityEngine.Color32(0x8B, 0x5C, 0xF6, 0xFF),
        new UnityEngine.Color32(0xEF, 0x44, 0x44, 0xFF),
    };
    private static readonly UnityEngine.Color[] Secondary =
    {
        new UnityEngine.Color(0.3f, 0.3f, 0.3f, 1f),
        new UnityEngine.Color32(0x8B, 0x5C, 0xF6, 0xFF),
        new UnityEngine.Color32(0x22, 0xD3, 0xEE, 0xFF),
        new UnityEngine.Color32(0x8B, 0x5C, 0xF6, 0xFF),
    };

    // Ham (oyuncu ayar carpani uygulanmamis) degerler
    private float rawIntensity;
    private float glitchValue;
    private float spikeUntil;
    private float spikeAmp;
    private int lastTier;
    private bool tierInit;
    private UnityEngine.Color curPrimary = Primary[0];
    private UnityEngine.Color curSecondary = Secondary[0];

    private PlayerCombat combat;
    private float lastHealth = -1f;
    private float nextBindTry;
    private float pendingKickGlitch;

    // Ekran katmani
    private Canvas screenCanvas;
    private Image screenImage;
    private Material screenMaterial;
    private float nextShaderTry;

    // Post-processing
    private GameObject volumeGo;
    private Volume volume;
    private VolumeProfile profile;
    private Bloom bloom;
    private ChromaticAberration chroma;
    private Vignette vignette;
    private ColorAdjustments colorAdj;
    private LensDistortion lens;
    private FilmGrain grain;
    private Camera ppCamera;
    private bool ppOriginal;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("TempoNeonDirector");
        DontDestroyOnLoad(go);
        go.AddComponent<TempoNeonDirector>();
    }

    internal static void NotifyKick(float amount)
    {
        if (Instance != null) Instance.pendingKickGlitch = Mathf.Max(Instance.pendingKickGlitch, Mathf.Clamp01(amount));
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        BuildScreen();
        BuildVolume();
    }

    private void OnDisable()
    {
        if (Instance != this) return;
        ResetOutputs();
        RestoreCamera();
        if (volumeGo != null) volumeGo.SetActive(false);
        if (screenImage != null) screenImage.enabled = false;
        Unbind();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        ResetOutputs();
        RestoreCamera();
        Unbind();
        if (screenMaterial != null) Destroy(screenMaterial);
        if (profile != null) Destroy(profile);
        Instance = null;
    }

    private static void ResetOutputs()
    {
        TempoNeon.intensity = 0f;
        TempoNeon.burst = 0f;
        TempoNeon.glitch = 0f;
        TempoNeon.tier = 0;
        Shader.SetGlobalVector(ParamsId, Vector4.zero);
        Shader.SetGlobalColor(ColorId, UnityEngine.Color.black);
        Shader.SetGlobalColor(Color2Id, UnityEngine.Color.black);
    }

    // ═══════════ Guncelleme ═══════════

    private bool sliceSuspended;

    /// <summary>
    /// Astral dilimi: neon katmani, rastgele glitch ve kamera post yazimi kapali (yerine Astral katmani calisir).
    /// Kapi kapaninca Update kaldigi yerden surer.
    /// </summary>
    private bool SuspendForSlice()
    {
        if (!AstralSlice.Active)
        {
            sliceSuspended = false;
            return false;
        }
        if (!sliceSuspended)
        {
            sliceSuspended = true;
            rawIntensity = 0f;
            pendingKickGlitch = 0f;
            RestoreCamera();
            if (volumeGo != null) volumeGo.SetActive(false);
            if (screenImage != null) screenImage.enabled = false;
        }
        ResetOutputs(); // olaylar (Kick) deger yazmis olabilir
        return true;
    }

    private void Update()
    {
        if (SuspendForSlice()) return;
        float dt = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;

        TryBind(now);

        TempoManager tm = TempoManager.Instance;
        bool inGame = tm != null;

        int tierNow = inGame ? Mathf.Clamp((int)tm.CurrentTier, 0, 3) : 0;
        float target = inGame ? TargetIntensity(tm) : 0f;
        float rate = target > rawIntensity ? 6f : 2.5f;
        rawIntensity = Mathf.MoveTowards(rawIntensity, target, rate * dt);

        // Kademe degisimi
        if (!tierInit)
        {
            lastTier = tierNow;
            tierInit = true;
        }
        else if (tierNow != lastTier)
        {
            int old = lastTier;
            lastTier = tierNow;
            if (inGame)
                TempoNeon.Kick(tierNow > old ? 0.3f + 0.15f * tierNow : 0.1f);
            TempoNeon.RaiseTierShift(old, tierNow);
        }

        // Burst: dogrusal sonum ~0.5 sn
        float b = Mathf.Max(0f, TempoNeon.burst - dt / 0.5f);
        TempoNeon.burst = b;

        UpdateGlitch(now, dt);

        // Renkler
        float cb = 1f - Mathf.Exp(-8f * dt);
        curPrimary = UnityEngine.Color.Lerp(curPrimary, Primary[tierNow], cb);
        curSecondary = UnityEngine.Color.Lerp(curSecondary, Secondary[tierNow], cb);

        float mul = TempoNeon.SettingMultiplier;
        float I = Mathf.Clamp01(rawIntensity * mul);
        float G = Mathf.Clamp01(glitchValue * mul);
        float B = Mathf.Clamp01(b);

        TempoNeon.intensity = I;
        TempoNeon.tier = tierNow;
        TempoNeon.glitch = G;
        TempoNeon.color = curPrimary;
        TempoNeon.color2 = curSecondary;

        Shader.SetGlobalVector(ParamsId, new Vector4(I, tierNow, B, G));
        Shader.SetGlobalColor(ColorId, curPrimary);
        Shader.SetGlobalColor(Color2Id, curSecondary);
        Shader.SetGlobalFloat(TimeId, now);

        UpdateScreen(I, B, G, now);
        UpdatePost(inGame, I, B, G);
    }

    private static float TargetIntensity(TempoManager tm)
    {
        float t = tm.tempo;
        float t1 = tm.tier1Start, t2 = tm.tier2Start, t3 = tm.tier3Start;
        float mx = Mathf.Max(tm.maxTempo, t3 + 0.01f);
        if (t <= 0f) return 0f;
        // Kullanici geri bildirimi (2026-11-27): efektler erken tempoda bile goz yoruyordu. T0 bos,
        // T1 cok hafif, asil yukselis T3 icinde; tavan 1 degil 0.85.
        if (t < t1) return 0f;
        if (t < t2) return Mathf.Lerp(0f, 0.12f, (t - t1) / Mathf.Max(0.01f, t2 - t1));
        if (t < t3) return Mathf.Lerp(0.12f, 0.38f, (t - t2) / Mathf.Max(0.01f, t3 - t2));
        return Mathf.Lerp(0.38f, 0.85f, Mathf.Clamp01((t - t3) / (mx - t3)));
    }

    private void UpdateGlitch(float now, float dt)
    {
        float I = rawIntensity;

        if (pendingKickGlitch > 0f)
        {
            StartSpike(now, Mathf.Lerp(0.25f, 0.6f, pendingKickGlitch) * Mathf.Clamp01(rawIntensity * 3f));
            pendingKickGlitch = 0f;
        }

        if (I >= 0.3f && now >= spikeUntil)
        {
            float mean = I < 0.5f
                ? Mathf.Lerp(12f, 5f, Mathf.InverseLerp(0.3f, 0.5f, I))
                : Mathf.Lerp(5f, 1.6f, Mathf.InverseLerp(0.5f, 1f, I));
            if (UnityEngine.Random.value < dt / mean)
                StartSpike(now, Mathf.Lerp(0.25f, 0.8f, UnityEngine.Random.value) * Mathf.Lerp(0.4f, 1f, I));
        }

        if (now < spikeUntil)
            glitchValue = Mathf.Max(glitchValue, spikeAmp);
        else
            glitchValue = Mathf.MoveTowards(glitchValue, 0f, 8f * dt);
    }

    private void StartSpike(float now, float amp)
    {
        spikeUntil = now + UnityEngine.Random.Range(0.06f, 0.22f);
        spikeAmp = Mathf.Clamp01(amp);
    }

    // ═══════════ Olay baglari ═══════════

    private void TryBind(float now)
    {
        if (combat != null || now < nextBindTry) return;
        nextBindTry = now + 0.5f;
        combat = FindAnyObjectByType<PlayerCombat>();
        if (combat == null) return;
        lastHealth = combat.CurrentHealth;
        combat.OnHealthChanged += HandleHealthChanged;
    }

    private void Unbind()
    {
        if (combat != null) combat.OnHealthChanged -= HandleHealthChanged;
        combat = null;
        lastHealth = -1f;
    }

    private void HandleHealthChanged(float current, float max)
    {
        float prev = lastHealth;
        lastHealth = current;
        if (prev >= 0f && current < prev - 0.01f && max > 0f && TempoManager.Instance != null)
        {
            float frac = Mathf.Clamp01((prev - current) / max);
            StartSpike(Time.unscaledTime, Mathf.Lerp(0.2f, 0.6f, Mathf.InverseLerp(0.05f, 0.3f, frac)) * Mathf.Clamp01(0.3f + rawIntensity * 2f));
        }
    }

    // ═══════════ Ekran katmani ═══════════

    private void BuildScreen()
    {
        var canvasGo = new GameObject("TempoNeonScreenCanvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        screenCanvas = canvasGo.AddComponent<Canvas>();
        screenCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        screenCanvas.sortingOrder = -50; // 3B karakter katmaninin (-100) ustu, HUD'un alti

        var go = new GameObject("NeonScreen", typeof(RectTransform));
        go.transform.SetParent(canvasGo.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        screenImage = go.AddComponent<Image>();
        screenImage.raycastTarget = false;
        screenImage.color = UnityEngine.Color.white;
        screenImage.enabled = false;
    }

    private void UpdateScreen(float I, float B, float G, float now)
    {
        if (screenImage == null) return;

        if (screenMaterial == null && now >= nextShaderTry)
        {
            nextShaderTry = now + 1f;
            Shader sh = TempoNeon.LoadShader("TempoNeonScreen");
            if (sh != null)
            {
                screenMaterial = new Material(sh) { hideFlags = HideFlags.DontSave };
                screenImage.material = screenMaterial;
            }
        }

        bool active = screenMaterial != null && (I > 0.005f || B > 0.005f || G > 0.005f);
        if (screenImage.enabled != active) screenImage.enabled = active;
    }

    // ═══════════ Post-processing ═══════════

    private void BuildVolume()
    {
        volumeGo = new GameObject("TempoNeonVolume");
        volumeGo.transform.SetParent(transform, false);
        volume = volumeGo.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 50f;
        volume.weight = 1f;

        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.hideFlags = HideFlags.DontSave;
        bloom = profile.Add<Bloom>(true);
        chroma = profile.Add<ChromaticAberration>(true);
        vignette = profile.Add<Vignette>(true);
        colorAdj = profile.Add<ColorAdjustments>(true);
        lens = profile.Add<LensDistortion>(true);
        grain = profile.Add<FilmGrain>(true);
        volume.sharedProfile = profile;
        volumeGo.SetActive(false);
    }

    private void UpdatePost(bool inGame, float I, float B, float G)
    {
        if (volumeGo == null) return;
        if (volumeGo.activeSelf != inGame) volumeGo.SetActive(inGame);

        if (!inGame)
        {
            RestoreCamera();
            return;
        }

        EnsureCamera();

        UnityEngine.Color tier = curPrimary;
        bloom.threshold.Override(Mathf.Lerp(1.0f, 0.75f, I));
        bloom.intensity.Override(Mathf.Lerp(0f, 1.5f, I) + B * 0.6f);
        bloom.scatter.Override(Mathf.Lerp(0.55f, 0.8f, I));
        bloom.tint.Override(UnityEngine.Color.Lerp(UnityEngine.Color.white, tier, 0.5f * I));

        chroma.intensity.Override(Mathf.Clamp01(0.45f * I * I + 0.3f * G + 0.2f * B));

        vignette.color.Override(UnityEngine.Color.Lerp(UnityEngine.Color.black, tier * 0.25f, I));
        vignette.intensity.Override(Mathf.Lerp(0f, 0.3f, I));
        vignette.smoothness.Override(0.4f);

        colorAdj.contrast.Override(Mathf.Lerp(0f, 10f, I));
        colorAdj.saturation.Override(Mathf.Lerp(0f, 14f, I));
        colorAdj.postExposure.Override(B * 0.1f);

        // Kucuk tutuldu: bu bukulme yalniz ana kamerada; 3B karakter katmani bukulmez, buyuk deger kayma gosterir.
        lens.intensity.Override(-(0.04f * B) - 0.02f * G * I);

        grain.intensity.Override(Mathf.Lerp(0f, 0.1f, I));
    }

    private void EnsureCamera()
    {
        // Derinlik kamerasi aciksa ekrana o cizer; post-islem ona uygulanir.
        Camera cam = IsoStage.ActiveCamera != null ? IsoStage.ActiveCamera : Camera.main;
        if (cam == ppCamera)
        {
            if (ppCamera != null) SetPost(ppCamera, true);
            return;
        }
        RestoreCamera();
        if (cam == null || cam.GetComponent<Iso3DCamera>() != null) return;
        var data = cam.GetUniversalAdditionalCameraData();
        if (data == null) return;
        ppCamera = cam;
        ppOriginal = data.renderPostProcessing;
        data.renderPostProcessing = true;
    }

    private static void SetPost(Camera cam, bool on)
    {
        var data = cam.GetUniversalAdditionalCameraData();
        if (data != null && data.renderPostProcessing != on) data.renderPostProcessing = on;
    }

    private void RestoreCamera()
    {
        if (ppCamera != null)
        {
            var data = ppCamera.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = ppOriginal;
        }
        ppCamera = null;
    }
}
