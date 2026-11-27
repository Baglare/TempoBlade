using UnityEngine;
using System.Collections;

/// <summary>
/// Player objesine eklenir. Tempo kademesi degisince kisa bir olcek vurgusu (scale punch) yapar ve
/// kademe gorsel ayarlarini (TempoTierVisualSO) dusman efektlerine (TempoEnemyEffect) kaynak olarak tasir.
/// Renk ve parlamalar 3D modelde TempoEmissionDriver / TempoNeon tarafindan yapilir.
/// </summary>
public class TempoVisualSkin : MonoBehaviour
{
    [Header("Config")]
    [Tooltip("TempoTierVisualSO asset'ini sürükle")]
    public TempoTierVisualSO visualConfig;

    [Header("Geçiş Ayarları")]
    [Tooltip("Tier değişiminde scale punch büyüklüğü (0 = kapalı)")]
    public float scalePunchAmount = 0.15f;

    private Coroutine punchCoroutine;
    private Vector3 baseScale;
    private bool baseScaleInitialized;

    private void Start()
    {
        baseScale = transform.localScale;
        baseScaleInitialized = true;

        if (TempoManager.Instance != null)
            TempoManager.Instance.OnTierChanged += OnTierChanged;
    }

    private void OnDestroy()
    {
        if (TempoManager.Instance != null)
            TempoManager.Instance.OnTierChanged -= OnTierChanged;
    }

    private void OnTierChanged(TempoManager.TempoTier newTier)
    {
        if (scalePunchAmount <= 0f) return;
        if (punchCoroutine != null) StopCoroutine(punchCoroutine);
        transform.localScale = GetStableBaseScale();
        punchCoroutine = StartCoroutine(ScalePunch());
    }

    private IEnumerator ScalePunch()
    {
        Vector3 originalScale = GetStableBaseScale();
        Vector3 punchedScale = originalScale * (1f + scalePunchAmount);

        // Büyü (0.08s)
        float t = 0f;
        while (t < 0.08f)
        {
            t += Time.deltaTime;
            transform.localScale = Vector3.Lerp(originalScale, punchedScale, t / 0.08f);
            yield return null;
        }

        // Küçül (0.15s)
        t = 0f;
        while (t < 0.15f)
        {
            t += Time.deltaTime;
            transform.localScale = Vector3.Lerp(punchedScale, originalScale, t / 0.15f);
            yield return null;
        }
        transform.localScale = originalScale;
    }

    private Vector3 GetStableBaseScale()
    {
        if (!baseScaleInitialized)
        {
            baseScale = transform.localScale;
            baseScaleInitialized = true;
        }

        float currentSign = Mathf.Sign(transform.localScale.x);
        if (Mathf.Approximately(currentSign, 0f))
            currentSign = Mathf.Sign(baseScale.x == 0f ? 1f : baseScale.x);

        return new Vector3(Mathf.Abs(baseScale.x) * currentSign, baseScale.y, baseScale.z);
    }
}
