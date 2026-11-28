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

        // Biri oyunu duraklattiysa (0) ya da biz yazdiktan sonra baska biri degistirdiyse ona saygi goster.
        if (Time.timeScale == 0f)
        {
            owning = false;
            return;
        }

        float target = 1f;
        foreach (Request r in requests)
            target = Mathf.Min(target, r.scale);

        if (requests.Count == 0)
        {
            // Yalniz kendi yazdigimiz yavaslatmayi geri al; baskasinin degerine dokunma.
            if (owning && Mathf.Approximately(Time.timeScale, lastWritten))
                Time.timeScale = 1f;
            owning = false;
            return;
        }

        if (!Mathf.Approximately(Time.timeScale, target))
            Time.timeScale = target;
        lastWritten = target;
        owning = true;
    }
}
