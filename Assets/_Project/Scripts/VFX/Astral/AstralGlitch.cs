using UnityEngine;

/// <summary>Glitch olcegi (Art Bible 10). Micro: silah ve hedef; Medium: ekranin ~%15'i; Large: tam kare.</summary>
public enum AstralGlitchScale
{
    None = 0,
    Micro = 1,
    Medium = 2,
    Large = 3
}

/// <summary>
/// Olay temelli ekran glitch'inin durumu. Kendiliginden asla calismaz: yalniz Trigger ile baslar, kare sayisi kadar
/// surer ve biter. AstralScreenFeature yalniz Strength > 0 iken gecis ekler, bosta maliyeti yoktur.
/// Ayar: TempoSettings.NeonEffects siddeti carpar, 0 iken hic glitch yoktur. T4'te glitch bastirilir (Sessiz Tutulma).
/// </summary>
public static class AstralGlitch
{
    private const float Frame = 1f / 60f;

    /// <summary>Bir glitch tetiklemesinin kaydi (olcum ve test).</summary>
    public struct Entry
    {
        public AstralGlitchScale scale;
        public string source;
        public float time;       // oyun saati (sn)
        public int startFrame;
        public int frames;       // fiilen cizildigi kare sayisi
        public float strength;
    }

    private const int HistorySize = 64;
    private static readonly Entry[] history = new Entry[HistorySize];
    private static int historyCount;
    private static readonly float[] lastByScale = { -99f, -99f, -99f, -99f };
    private static int startFrame;
    private static int lastDrawnFrame = -1;

    /// <summary>Toplam tetikleme ve araliga takilip atlanan istek sayisi.</summary>
    public static int Triggered { get; private set; }
    public static int Suppressed { get; private set; }
    /// <summary>Glitch'in fiilen cizildigi toplam kare.</summary>
    public static int DrawnFrames { get; private set; }

    public static int HistoryCount => Mathf.Min(historyCount, HistorySize);
    /// <summary>0 = en yeni kayit.</summary>
    public static Entry History(int back) => history[(historyCount - 1 - back + HistorySize * 4) % HistorySize];

    /// <summary>Ayni boyun iki tetiklemesi arasindaki en kisa sure (sn). Kalabalikta ust uste binip surekli gorunmesin.</summary>
    public static float MinInterval(AstralGlitchScale s) => s switch
    {
        AstralGlitchScale.Micro => 0.30f,
        AstralGlitchScale.Medium => 0.90f,
        AstralGlitchScale.Large => 2.50f,
        _ => 0f
    };

    private static AstralGlitchScale scale;
    private static Vector3 worldCenter;
    private static float startTime = -10f;
    private static float duration;
    private static float peak;
    private static float invertUntil = -10f;

    /// <summary>Yalniz olcum: acikken glitch gecisi cizilmez.</summary>
    public static bool Muted;

    /// <summary>Yalniz olcum: 0 ve ustu ise NeonEffects yerine kullanilir (kullanicinin kayitli ayarina yazilmaz). -1 kapali.</summary>
    public static float NeonOverride = -1f;
    private static float clock;
    private static bool manualClock;

    /// <summary>Onizleme icin glitch'in (ve tutulmanin) cizilecegi ek kamera. Oyunda null: yalniz IsoStage kamerasi.</summary>
    public static Camera PreviewCamera;

    /// <summary>T4 tutulma siddeti (0-1) ve kahramanin dunya konumu; AstralTempoDriver yazar.</summary>
    public static float Eclipse;
    public static Vector3 EclipseCenter;

    public static AstralGlitchScale Scale => scale;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset()
    {
        scale = AstralGlitchScale.None;
        startTime = invertUntil = -10f;
        peak = 0f;
        Eclipse = 0f;
        PreviewCamera = null;
        manualClock = false;
        historyCount = Triggered = Suppressed = DrawnFrames = 0;
        lastDrawnFrame = -1;
        for (int i = 0; i < lastByScale.Length; i++) lastByScale[i] = -99f;
    }

    private static float Now => manualClock ? clock : Time.unscaledTime;

    /// <summary>Onizlemede zamani elle surer (Edit Mode'da Time ilerlemez).</summary>
    public static void SetPreviewClock(float time)
    {
        manualClock = true;
        clock = time;
    }

    public static int DefaultFrames(AstralGlitchScale s) => s switch
    {
        AstralGlitchScale.Micro => 2,
        AstralGlitchScale.Medium => 3,
        AstralGlitchScale.Large => 4,
        _ => 0
    };

    /// <summary>Glitch baslatir. Suren daha buyuk bir glitch'i kucugu kesmez.</summary>
    public static void Trigger(AstralGlitchScale newScale, Vector3 center, float strength, bool invertOneFrame = false, string source = null)
    {
        float mul = manualClock ? 1f : NeonOverride >= 0f ? NeonOverride : TempoSettings.NeonEffects;
        if (newScale == AstralGlitchScale.None || strength <= 0f || mul <= 0.001f || Eclipse > 0.5f) return;
        if (Strength > 0.05f && newScale < scale) return;
        if (!manualClock && Now - lastByScale[(int)newScale] < MinInterval(newScale))
        {
            Suppressed++;
            return;
        }
        lastByScale[(int)newScale] = Now;
        scale = newScale;
        worldCenter = center;
        startTime = Now;
        startFrame = Time.frameCount;
        Triggered++;
        history[historyCount % HistorySize] = new Entry
        {
            scale = newScale, source = source, time = Time.time, startFrame = startFrame, strength = strength
        };
        historyCount++;
        duration = DefaultFrames(newScale) * Frame;
        peak = Mathf.Clamp01(strength * mul);
        invertUntil = invertOneFrame && (manualClock || GameFeel.FlashMultiplier > 0.5f) ? Now + Frame : -10f;
    }

    /// <summary>Su anki siddet (0 = kapali). Ilk yari tam, sonra hizla soner.</summary>
    public static float Strength
    {
        get
        {
            float t = Now - startTime;
            if (scale == AstralGlitchScale.None || t < 0f || t >= duration) return 0f;
            // Kare ust siniri: olceksiz saat kareden yavas akarsa (kayit, sabit kare hizi) glitch uzamaz.
            if (!manualClock && Time.frameCount - startFrame >= DefaultFrames(scale)) return 0f;
            float k = t / Mathf.Max(0.001f, duration);
            return peak * (k < 0.5f ? 1f : Mathf.Lerp(1f, 0.25f, (k - 0.5f) * 2f));
        }
    }

    internal static bool AppliesTo(Camera cam)
    {
        if (cam == null) return false;
        return cam == PreviewCamera || (AstralSlice.Active && cam == IsoStage.ActiveCamera);
    }

    internal static void Evaluate(Camera cam, out Vector4 center, out Vector4 parameters)
    {
        if (!manualClock && Time.frameCount != lastDrawnFrame && historyCount > 0)
        {
            lastDrawnFrame = Time.frameCount;
            DrawnFrames++;
            history[(historyCount - 1) % HistorySize].frames++;
        }
        Vector3 vp = cam.WorldToViewportPoint(worldCenter);
        float radius = scale switch
        {
            AstralGlitchScale.Micro => 0.055f,
            AstralGlitchScale.Medium => 0.135f,
            _ => 0.18f
        };
        float chroma = scale switch
        {
            AstralGlitchScale.Micro => 0.7f,
            AstralGlitchScale.Medium => 1.1f,
            _ => 1.5f
        };
        // Tohum 24 fps'te adimlanir: bozulma akmaz, kare atlar.
        float seed = Mathf.Floor(Now * 24f) % 97f;
        // Parlama payi oyunun ekran parlamasi carpanina (GameFeel.FlashMultiplier) uyar; siddetin kendisi NeonEffects ile olceklenir.
        center = new Vector4(vp.x, vp.y, radius, Mathf.Clamp01(GameFeel.FlashMultiplier));
        parameters = new Vector4(Strength, seed, chroma, Now < invertUntil ? 1f : 0f);
    }
}
