using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// UI'da Astral Kirilma, Displacement, Yanki ve Rezonans efektlerini YALNIZ bu sinif baslatir (UI-01 §3.4; savastaki
/// ImpactDirector "darbe hissi tek kapidan" ilkesinin UI karsiligi). Istek seviyeyle gelir; "Astral Efekt Yogunlugu"
/// ayari (TempoSettings.NeonEffects anahtari korunur, UI-K10), savas tavani (en fazla II) ve azaltilmis hareket uygulanir,
/// ayni anda calisan efekt sayisi sinirlanir (FractureBudget). Egri: Baslangic → Gelisme → Zirve → Sonum.
/// Yasak: metin, yuz, HUD telegrafi ustune bozulma. Cerceve shader'i kirilmayi yalniz kenar bandinda cizer.
/// </summary>
public sealed class UIFractureDirector : MonoBehaviour
{
    private sealed class Running
    {
        public TempoFrame frame;
        public FractureLevel level;
        public FractureFamily family;
        public float start, duration, strength;
        public bool animates;
    }

    private static UIFractureDirector instance;
    private readonly FractureBudget budget = new FractureBudget();
    private readonly List<Running> running = new List<Running>();

    private static bool? reducedOverride;

    /// <summary>
    /// Azaltilmis hareket: oyuncu ayari (TempoSettings.ReducedMotion, Ayarlar → Oynanis). Galeri ve yakalama yalniz kendi
    /// oturumu icin gecersiz kilar (kayda yazmaz).
    /// </summary>
    public static bool ReducedMotion
    {
        get => reducedOverride ?? TempoSettings.ReducedMotion;
        set => reducedOverride = value;
    }

    /// <summary>Galeri: ayar yerine sabit yogunluk (NaN = TempoSettings.NeonEffects).</summary>
    public static float SettingOverride = float.NaN;

    public static System.Func<bool> InCombat = () => false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { instance = null; reducedOverride = null; SettingOverride = float.NaN; }

    private static UIFractureDirector Instance
    {
        get
        {
            if (instance == null && Application.isPlaying)
            {
                var go = new GameObject("UIFractureDirector");
                DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideInHierarchy;
                instance = go.AddComponent<UIFractureDirector>();
            }
            return instance;
        }
    }

    public static float Setting01 => float.IsNaN(SettingOverride) ? TempoSettings.NeonEffects : SettingOverride;

    /// <summary>
    /// Cerceveye kirilma ister. Butce doluysa (ortam haric) istek reddedilir ve false doner. Oyun disinda (yakalama)
    /// zirve degeri dogrudan yazilir.
    /// </summary>
    public static bool Play(TempoFrame frame, FractureLevel level, FractureFamily family = FractureFamily.AstralCrack, float seconds = -1f)
    {
        if (frame == null) return false;
        float strength = FractureBudget.Strength(level, Setting01, InCombat(), ReducedMotion);
        bool animates = FractureBudget.Animates(Setting01, ReducedMotion);
        if (!Application.isPlaying || !animates)
        {
            Apply(frame, family, strength);
            return true;
        }
        UIFractureDirector d = Instance;
        if (!d.budget.TryAcquire(level)) return false;
        d.running.RemoveAll(r => { if (r.frame == frame) { d.budget.Release(r.level); return true; } return false; });
        d.running.Add(new Running
        {
            frame = frame, level = level, family = family, start = UITween.Now, strength = strength, animates = true,
            duration = seconds > 0f ? seconds : level == FractureLevel.Cinematic ? 1.6f : level == FractureLevel.Event ? UITokens.DurPhase * 1.4f : UITokens.DurAction
        });
        return true;
    }

    /// <summary>Kalici ortam seviyesi (I): menuler icin hafif, hareketsiz kirilma izi. Butceye girmez.</summary>
    public static void SetAmbient(TempoFrame frame, FractureLevel level)
    {
        if (frame == null) return;
        Apply(frame, FractureFamily.AstralCrack, FractureBudget.Strength(level, Setting01, InCombat(), ReducedMotion));
    }

    private static void Apply(TempoFrame frame, FractureFamily family, float v)
    {
        switch (family)
        {
            case FractureFamily.Displacement: frame.SetFracture(v * 0.8f, v, v); break;
            case FractureFamily.CrystalShatter: frame.SetFracture(v, v * 0.6f, v * 0.4f); break;
            case FractureFamily.EnergyFlow: frame.SetStateLayers(v, 0f, v, 0f); break;
            default: frame.SetFracture(v, v * 0.3f, 0f); break;
        }
    }

    private void Update()
    {
        float now = UITween.Now;
        for (int i = running.Count - 1; i >= 0; i--)
        {
            Running r = running[i];
            if (r.frame == null) { budget.Release(r.level); running.RemoveAt(i); continue; }
            float env = FractureBudget.Envelope((now - r.start) / r.duration, out FracturePhase phase);
            Apply(r.frame, r.family, r.strength * env);
            if (phase == FracturePhase.Done)
            {
                Apply(r.frame, r.family, 0f);
                budget.Release(r.level);
                running.RemoveAt(i);
            }
        }
    }
}
