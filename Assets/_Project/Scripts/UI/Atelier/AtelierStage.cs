using UnityEngine;

/// <summary>
/// Atolye pencerelerinin cizim sahnesi: sabit boyutlu (ornegin 640x380 birim) bir alan, ebeveyninin icine en-boy oranini
/// koruyarak sigdirilir. Cizimler bu birimlerle yerlestirilir (AtelierKit, y asagi dogru).
/// </summary>
[DisallowMultipleComponent]
public class AtelierStage : MonoBehaviour
{
    public Vector2 size = new Vector2(640f, 380f);

    private RectTransform rect;
    private RectTransform parentRect;
    private Vector2 lastParent = new Vector2(-1f, -1f);

    /// <summary>Cizimlerin koku: sahnenin sol ust kosesinde, boyutsuz.</summary>
    public RectTransform Origin { get; private set; }

    public static AtelierStage Create(RectTransform parent, string name, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        AtelierStage stage = go.AddComponent<AtelierStage>();
        stage.size = size;
        stage.rect = go.GetComponent<RectTransform>();
        stage.rect.anchorMin = stage.rect.anchorMax = new Vector2(0.5f, 0.5f);
        stage.rect.pivot = new Vector2(0.5f, 0.5f);
        stage.rect.sizeDelta = size;

        GameObject origin = new GameObject("Origin", typeof(RectTransform));
        origin.transform.SetParent(go.transform, false);
        stage.Origin = origin.GetComponent<RectTransform>();
        stage.Origin.anchorMin = stage.Origin.anchorMax = new Vector2(0f, 1f);
        stage.Origin.pivot = new Vector2(0f, 1f);
        stage.Origin.sizeDelta = Vector2.zero;
        stage.Origin.anchoredPosition = Vector2.zero;
        stage.Fit();
        return stage;
    }

    private void OnEnable() => Fit();
    private void LateUpdate() => Fit();

    private void Fit()
    {
        if (rect == null) rect = GetComponent<RectTransform>();
        if (parentRect == null) parentRect = rect.parent as RectTransform;
        if (parentRect == null) return;
        Vector2 p = parentRect.rect.size;
        if (p == lastParent) return;
        lastParent = p;
        float s = Mathf.Min(p.x / Mathf.Max(1f, size.x), p.y / Mathf.Max(1f, size.y));
        rect.localScale = Vector3.one * Mathf.Max(0.01f, s);
    }
}
