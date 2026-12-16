using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI-07: 16:9 disindaki oranlar icin kucuk yerlesim yardimcilari. Hepsi 16:9'da etkisizdir (onayli yerlesim aynen kalir) ve
/// yalniz ebeveynin boyutu degisince calisir.
/// </summary>
public static class OranUyumu
{
    /// <summary>Grup ebeveynin genisligine sigmazsa orantili kuculur (buyumez).</summary>
    public static RectTransform WidthFit(Transform parent, string name, float width)
    {
        RectTransform rt = TempoCanvasFactory.Rect(name, parent);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(width, 0f);
        rt.gameObject.AddComponent<OranGenislik>().width = width;
        return rt;
    }

    /// <summary>Alani ust kenarindan kisaltir: ebeveyn uzadikca ust ve alt capali parcalar birbirinden kopmasin.</summary>
    public static void HeightCap(RectTransform rt, float height)
    {
        rt.gameObject.AddComponent<OranYukseklik>().height = height;
    }

    /// <summary>Bolum bosluklu (letterbox) oranda sahnedeki grubu ekranin ust kenarina tasir.</summary>
    public static RectTransform TopGroup(Transform stage, string name)
    {
        RectTransform rt = TempoCanvasFactory.Rect(name, stage);
        TempoCanvasFactory.Place(rt, 0f, 0f, UITokens.RefWidth, UITokens.RefHeight);
        rt.gameObject.AddComponent<OranUst>().Fit();
        return rt;
    }
}

[DisallowMultipleComponent]
public sealed class OranGenislik : MonoBehaviour
{
    public float width;

    private void LateUpdate()
    {
        float w = ((RectTransform)transform.parent).rect.width;
        if (w < 1f) return;
        float s = Mathf.Min(1f, w / width);
        if (!Mathf.Approximately(transform.localScale.x, s)) transform.localScale = new Vector3(s, s, 1f);
    }
}

/// <summary>Ust kenardan asagi dizilen icerik plakaya sigmazsa (21:9) sol ust kosesinden orantili kuculur.</summary>
[DisallowMultipleComponent]
public sealed class OranBoy : MonoBehaviour
{
    public float need, padding;

    private void LateUpdate()
    {
        float h = ((RectTransform)transform.parent).rect.height - padding;
        if (h < 1f || need < 1f) return;
        float s = Mathf.Min(1f, h / need);
        if (!Mathf.Approximately(transform.localScale.x, s)) transform.localScale = new Vector3(s, s, 1f);
    }
}

[DisallowMultipleComponent]
public sealed class OranYukseklik : MonoBehaviour
{
    public float height;

    private void LateUpdate()
    {
        var rt = (RectTransform)transform;
        float full = ((RectTransform)rt.parent).rect.height * (rt.anchorMax.y - rt.anchorMin.y);
        float top = -Mathf.Max(0f, full - height);
        if (!Mathf.Approximately(rt.offsetMax.y, top)) rt.offsetMax = new Vector2(rt.offsetMax.x, top);
    }
}

[DisallowMultipleComponent]
public sealed class OranUst : MonoBehaviour
{
    private Vector2 home;
    private bool ready;

    public void Fit()
    {
        var rt = (RectTransform)transform;
        if (!ready) { home = rt.anchoredPosition; ready = true; }
        if (!(rt.parent is RectTransform stage) || !(stage.parent is RectTransform screen)) return;
        float scale = Mathf.Max(0.01f, stage.localScale.y), gap = Mathf.Max(0f, (screen.rect.height - UITokens.RefHeight * scale) * 0.5f);
        rt.anchoredPosition = home + new Vector2(0f, gap / scale);
    }

    private void LateUpdate() => Fit();
}

/// <summary>Kaydirma sutunu tasinca verilen ogeyi alt sinirina kadar kisaltir: sutunun sonundaki eylem ekranda kalir.</summary>
[DisallowMultipleComponent]
public sealed class OranSutun : MonoBehaviour
{
    private LayoutElement flex;
    private float full, min;

    public static void Create(RectTransform content, LayoutElement flex, float min)
    {
        var c = content.gameObject.AddComponent<OranSutun>();
        c.flex = flex; c.full = flex.preferredHeight; c.min = min;
    }

    private void LateUpdate()
    {
        var content = (RectTransform)transform;
        if (flex == null || !flex.isActiveAndEnabled || !(content.parent is RectTransform view) || view.rect.height < 1f) return;
        float rest = LayoutUtility.GetPreferredHeight(content) - flex.preferredHeight;
        float want = Mathf.Clamp(Mathf.Floor(view.rect.height - rest), min, full);
        if (Mathf.Abs(flex.preferredHeight - want) > 0.5f) flex.minHeight = flex.preferredHeight = want;
    }
}
