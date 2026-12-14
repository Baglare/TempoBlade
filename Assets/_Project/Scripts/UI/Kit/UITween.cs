using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kucuk, paket disi UI tween'i (UI-01 §3.4). Varsayilan olarak olcekten bagimsiz zaman (duraklatmada calisir).
/// Her tween bir sahibe (Object) ve kanala baglidir; ayni sahip+kanalda yeni tween eskisini gecersiz kilar (TweenGeneration):
/// eski tween'in onComplete'i calismaz. Sahip yok olursa ya da <see cref="CancelAll"/> cagrilirsa hepsi sessizce duser.
/// Ayrica her kare global _TempoUITime shader degerini yazar (TempoUI/Frame animasyonlari bunu okur).
/// </summary>
[DefaultExecutionOrder(-8000)]
public sealed class UITween : MonoBehaviour
{
    public enum Ease { Linear, OutCubic, InOutCubic, OutBack }

    private sealed class Tween
    {
        public UnityEngine.Object owner;
        public string channel;
        public int token;
        public TweenGeneration generation;
        public float start, duration, from, to;
        public Ease ease;
        public bool unscaled;
        public Action<float> setter;
        public Action onComplete;
        public bool done;
    }

    private static UITween driver;
    private static readonly List<Tween> tweens = new List<Tween>();
    private static readonly Dictionary<(UnityEngine.Object, string), TweenGeneration> generations = new Dictionary<(UnityEngine.Object, string), TweenGeneration>();
    private static readonly int TimeId = Shader.PropertyToID("_TempoUITime");

    /// <summary>Yakalama icin zamani sabitler (NaN = gercek zaman).</summary>
    public static float FrozenTime = float.NaN;

    public static float Now => float.IsNaN(FrozenTime) ? Time.unscaledTime : FrozenTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        tweens.Clear();
        generations.Clear();
        driver = null;
        FrozenTime = float.NaN;
    }

    private static void EnsureDriver()
    {
        if (driver != null || !Application.isPlaying) return;
        var go = new GameObject("UITween");
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        driver = go.AddComponent<UITween>();
    }

    /// <summary>Kanal tutamagi: doner deger iptal icin kullanilabilir.</summary>
    public readonly struct Handle
    {
        public readonly UnityEngine.Object owner;
        public readonly string channel;
        public readonly int token;
        public Handle(UnityEngine.Object owner, string channel, int token) { this.owner = owner; this.channel = channel; this.token = token; }
        public bool IsValid => owner != null && token != 0;
    }

    /// <summary>
    /// <paramref name="from"/>'dan <paramref name="to"/>'ya sayi tween'i. Ayni sahip+kanaldaki onceki tween gecersiz olur.
    /// Sure 0 ise setter ve onComplete hemen calisir. Oyun disinda (editor yakalamasi) hemen son degere gider.
    /// </summary>
    public static Handle To(UnityEngine.Object owner, string channel, float from, float to, float duration, Action<float> setter,
        Ease ease = Ease.OutCubic, Action onComplete = null, bool unscaled = true)
    {
        if (owner == null || setter == null) return default;
        TweenGeneration gen = Generation(owner, channel);
        int token = gen.Begin();
        // Azaltilmis hareket: UI gecisleri anliktir (son deger + tek callback); gosterilen bilgi ayni kalir.
        if (duration <= 0f || !Application.isPlaying || UIFractureDirector.ReducedMotion)
        {
            setter(to);
            onComplete?.Invoke();
            return new Handle(owner, channel, token);
        }

        EnsureDriver();
        tweens.Add(new Tween
        {
            owner = owner, channel = channel, token = token, generation = gen, start = unscaled ? Now : Time.time,
            duration = duration, from = from, to = to, ease = ease, unscaled = unscaled, setter = setter, onComplete = onComplete
        });
        setter(from);
        return new Handle(owner, channel, token);
    }

    /// <summary>Sahip+kanalin bekleyen tween'ini iptal eder (onComplete calismaz).</summary>
    public static void Cancel(UnityEngine.Object owner, string channel)
    {
        if (owner == null) return;
        if (generations.TryGetValue((owner, channel ?? string.Empty), out var gen)) gen.Invalidate();
    }

    /// <summary>Sahibin butun tween'lerini iptal eder (panel kapanisi).</summary>
    public static void CancelAll(UnityEngine.Object owner)
    {
        if (owner == null) return;
        foreach (var kv in generations)
            if (kv.Key.Item1 == owner) kv.Value.Invalidate();
    }

    public static bool IsRunning(Handle h)
    {
        if (!h.IsValid) return false;
        return generations.TryGetValue((h.owner, h.channel ?? string.Empty), out var gen) && gen.IsCurrent(h.token)
            && tweens.Exists(t => t.owner == h.owner && t.channel == h.channel && t.token == h.token && !t.done);
    }

    private static TweenGeneration Generation(UnityEngine.Object owner, string channel)
    {
        var key = (owner, channel ?? string.Empty);
        if (!generations.TryGetValue(key, out var gen)) generations[key] = gen = new TweenGeneration();
        return gen;
    }

    public static float Evaluate(Ease ease, float t)
    {
        t = Mathf.Clamp01(t);
        switch (ease)
        {
            case Ease.OutCubic: { float u = 1f - t; return 1f - u * u * u; }
            case Ease.InOutCubic: return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
            case Ease.OutBack: { const float c1 = 1.70158f, c3 = c1 + 1f; float u = t - 1f; return 1f + c3 * u * u * u + c1 * u * u; }
            default: return t;
        }
    }

    private void Update()
    {
        Shader.SetGlobalFloat(TimeId, Now);
        for (int i = 0; i < tweens.Count; i++)
        {
            Tween tw = tweens[i];
            if (tw.done) continue;
            if (tw.owner == null || !tw.generation.IsCurrent(tw.token)) { tw.done = true; continue; }
            float now = tw.unscaled ? Now : Time.time;
            float k = Mathf.Clamp01((now - tw.start) / tw.duration);
            try
            {
                tw.setter(Mathf.LerpUnclamped(tw.from, tw.to, Evaluate(tw.ease, k)));
                if (k >= 1f)
                {
                    tw.done = true;
                    // Tek callback: calismadan once jeton hala gecerli mi (setter icinde yeni tween acilmis olabilir).
                    if (tw.generation.IsCurrent(tw.token)) tw.onComplete?.Invoke();
                }
            }
            catch (Exception e)
            {
                tw.done = true;
                Debug.LogException(e);
            }
        }
        tweens.RemoveAll(t => t.done);

        // Yok olan sahiplerin nesil kayitlari (seyrek temizlik).
        if (Time.frameCount % 300 == 0 && generations.Count > 0)
        {
            deadKeys.Clear();
            foreach (var kv in generations) if (kv.Key.Item1 == null) deadKeys.Add(kv.Key);
            foreach (var k in deadKeys) generations.Remove(k);
        }
    }

    private static readonly List<(UnityEngine.Object, string)> deadKeys = new List<(UnityEngine.Object, string)>();

    /// <summary>Oyun disinda (editor yakalamasi) shader zamanini elle yazar.</summary>
    public static void PushShaderTime(float t) => Shader.SetGlobalFloat(TimeId, t);
}
