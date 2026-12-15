using UnityEngine;

/// <summary>
/// UI-03E: P28 atmosferinin cok yavas katman hareketi. Sis yatayda birkac birim suzulur ve hafifce solar, orta plan daha az
/// oynar; uzak plan sabittir. Kendi alt tuvalinde durur: ekranin geri kalan grafigi her kare yeniden kurulmaz.
/// Azaltilmis hareket acikken katmanlar yerinde kalir.
/// </summary>
[DisallowMultipleComponent]
public class UIAtmosphereDrift : MonoBehaviour
{
    private RectTransform mid, mist;
    private CanvasRenderer mistRenderer;

    /// <summary>Kabul: sisin anlik yatay kaymasi.</summary>
    public float MistOffset => mist != null ? mist.anchoredPosition.x : 0f;

    public void Bind(RectTransform midLayer, RectTransform mistLayer)
    {
        mid = midLayer;
        mist = mistLayer;
        mistRenderer = mist.GetComponent<CanvasRenderer>();
        gameObject.AddComponent<Canvas>();
    }

    private void Update()
    {
        if (mist == null) return;
        bool still = UIFractureDirector.ReducedMotion;
        float t = Time.unscaledTime;
        mist.anchoredPosition = still ? Vector2.zero : new Vector2(Mathf.Sin(t * 0.11f) * 26f, Mathf.Sin(t * 0.07f) * 5f);
        mid.anchoredPosition = still ? Vector2.zero : new Vector2(Mathf.Sin(t * 0.11f + 0.6f) * 5f, 0f);
        mistRenderer.SetAlpha(still ? 1f : 0.88f + 0.12f * Mathf.Sin(t * 0.23f));
    }
}
