using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Zaman olcegi yoneticisi (vurus duraklamasi ve yavas cekim). Docs/design/hissiyat.md
/// - Istekler ust uste binebilir: aktif isteklerin en yavasi uygulanir; biri bitince digerleri surer
///   (eskiden tek sayac vardi ve her duraklama hizi zorla 1'e donduruyordu; yavas cekimler birbirini kesiyordu).
/// - Duraklatmaya saygi: oyun hizi 0 ise (duraklatma, modal pencere) dokunmaz; sureler gercek zamanla isler.
/// - Kendiliginden olusur (eskiden hicbir sahnede yoktu, butun cagrilar bosa gidiyordu).
/// Oynanis kodu bunu DOGRUDAN cagirmaz: karar ImpactDirector'indadir, burasi yalniz yurutucudur (en yavas kazanir).
/// Ayni API korunur: PlayHitStop(), PlayHitStop(sure, olcek), PlayHeavyHitStop(). Yeni: RequestSlowMotion.
/// </summary>
public class HitStopManager : MonoBehaviour
{
    public static HitStopManager Instance { get; private set; }

    [Tooltip("Hit-stop sirasinda oyun hizi. 0.05 - 0.2 arasi iyi.")]
    [Range(0.01f, 1f)]
    public float hitStopScale = 0.12f;

    [Tooltip("Hit-stop suresi (saniye). 0.04 - 0.09 arasi iyi.")]
    public float hitStopDuration = 0.06f;

    private struct Request
    {
        public float scale;
        public float endRealtime;
        public int tag;
    }

    private readonly List<Request> requests = new List<Request>();
    private float lastWritten = 1f;
    private bool owning;

    /// <summary>
    /// Developer Mode zaman tabani (yavaslatma/hizlandirma). Normal oyunda hep 1'dir; yalniz Developer Mode test oturumu
    /// degistirir. Duraklama istekleri bunun ustune carpilir (TimeScaleRules.Decide).
    /// </summary>
    public static float DevBaseScale = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDevBase() { DevBaseScale = 1f; }

    /// <summary>Aktif bir duraklama/yavas cekim var mi?</summary>
    public bool IsActive => requests.Count > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap() => EnsureInstance();

    public static HitStopManager EnsureInstance()
    {
        if (Instance != null) return Instance;
        var existing = FindAnyObjectByType<HitStopManager>();
        if (existing != null) return existing;
        var go = new GameObject("HitStopManager");
        DontDestroyOnLoad(go);
        return go.AddComponent<HitStopManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        if (transform.parent == null)
            DontDestroyOnLoad(gameObject);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    // Sahne yuklenince eski odanin duraklama/yavas cekim istekleri birakilir; kendi yavaslatmasi 1'e doner.
    private void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (mode == UnityEngine.SceneManagement.LoadSceneMode.Single) ClearAll();
    }

    // Bekleyen istekle yok olursa (oyundan cikis, yeniden kurulum) yazdigi yavaslatma takili kalmasin.
    private void OnDestroy()
    {
        if (Instance != this) return;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
        requests.Clear();
        float restored = TimeScaleRules.OnShutdown(Time.timeScale, owning, lastWritten);
        if (restored != Time.timeScale) Time.timeScale = restored;
        owning = false;
        Instance = null;
    }

    public void PlayHitStop() => PlayHitStop(hitStopDuration, hitStopScale);

    public void PlayHitStop(float duration, float scale)
    {
        RequestSlowMotion(scale, duration * GameFeel.HitStopMultiplier);
    }

    public void PlayHeavyHitStop()
    {
        // 0.12s donma + %0.05 hiz (Daha uzun ve derin)
        PlayHitStop(0.12f, 0.05f);
    }

    /// <summary>Gercek zamanli sure boyunca oyun hizini en fazla <paramref name="scale"/> yapar. Ust uste binebilir.</summary>
    public void RequestSlowMotion(float scale, float realtimeDuration, int tag = 0)
    {
        if (realtimeDuration <= 0f) return;
        requests.Add(new Request
        {
            scale = Mathf.Clamp(scale, 0.01f, 1f),
            endRealtime = Time.unscaledTime + realtimeDuration,
            tag = tag
        });
        Apply();
    }

    /// <summary>Verilen etiketli istekleri iptal eder (ImpactDirector: bosa giden vurgu temiz biter).</summary>
    public void CancelTag(int tag)
    {
        if (tag == 0) return;
        requests.RemoveAll(r => r.tag == tag);
        Apply();
    }

    /// <summary>Tum istekleri iptal eder (sahne gecisi, olum).</summary>
    public void ClearAll()
    {
        requests.Clear();
        Apply();
    }

    private void Update() => Apply();

    private void Apply()
    {
        float now = Time.unscaledTime;
        requests.RemoveAll(r => now >= r.endRealtime);

        float target = 1f;
        foreach (Request r in requests)
            target = Mathf.Min(target, r.scale);

        // Karar saf kuralda (TimeScaleRules): duraklatmaya saygi, sahiplik duraklatma boyunca korunur (modal eski
        // yavaslatmayi geri yuklerse istek kalmadiysa 1'e doner), yalniz kendi yazdigi deger geri alinir.
        TimeScaleRules.Decision d = TimeScaleRules.Decide(Time.timeScale, owning, lastWritten, requests.Count > 0, target, DevBaseScale);
        if (d.write) Time.timeScale = d.scale;
        owning = d.owning;
        lastWritten = d.lastWritten;
    }
}
