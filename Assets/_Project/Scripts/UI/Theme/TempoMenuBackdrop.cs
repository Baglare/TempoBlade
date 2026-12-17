using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ana menunun arka plani (UI-05 R17, P40): forma gore katedral levhasi ve Edge figuru, P28 sisi, P25 kalintisi, kristal
/// kenarlar. Form kayittan yalniz okunur (SavePeek). Figurun sac uclari ve kumasi kendi maskesiyle kimildar, arkasinda kendi
/// alfasindan dusuk opaklikta bir zaman yankisi durur. Azaltilmis harekette hepsi sabittir.
/// </summary>
[DisallowMultipleComponent]
public class TempoMenuBackdrop : MonoBehaviour
{
    private RectTransform art, mist, echo;
    private Vector2 mistHome, echoHome;

    /// <summary>Gosterilen tema (kabul okur).</summary>
    public TempoBladeForm Shown { get; private set; }

    public static TempoMenuBackdrop Create(RectTransform parent)
    {
        var existing = parent.GetComponentInChildren<TempoMenuBackdrop>(true);
        if (existing != null) return existing;
        RectTransform rt = TempoCanvasFactory.Rect("TempoMenuBackdrop", parent);
        rt.SetAsFirstSibling();
        rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        return rt.gameObject.AddComponent<TempoMenuBackdrop>();
    }

    public static string Key(TempoBladeForm f) => f == TempoBladeForm.Human ? "human" : f == TempoBladeForm.Demon ? "demon" : "karma";

    private void Start()
    {
        TempoCanvasFactory.Stretch((RectTransform)transform);
        HeroFormState.OnFormChanged += HandleForm;
        Show(SavePeek.Form());
    }

    private void OnDestroy()
    {
        HeroFormState.OnFormChanged -= HandleForm;
        UIScreenArt.Release("p40_");
    }

    private void HandleForm(TempoBladeForm from, TempoBladeForm to) => Show(to);

    public void Show(TempoBladeForm form)
    {
        if (art != null) { art.gameObject.SetActive(false); Destroy(art.gameObject); }
        Shown = form;
        string key = Key(form);
        Color tone = HikayeKit.FormRengi(form);
        art = HikayeKit.Cover(transform, "Art", true); // 21:9: fazlalik alttan kirpilir, Edge'in basi kadrajda kalir
        HikayeKit.Full(art, "p40_cathedral_" + key);
        mist = HikayeKit.Art(art, "p28_tree_mist", 125f, 578f, 1532f, 450f, TempoUITheme.WithAlpha(Color.Lerp(Color.white, tone, 0.45f), 0.35f)).rectTransform;
        HikayeKit.Art(art, "p25_ruin", -114f, 878f, 846f, 235f);
        Rect r = form == TempoBladeForm.Human ? new Rect(1164f, -36f, 756f, 1134f)
            : form == TempoBladeForm.Demon ? new Rect(1206f, 32f, 714f, 1071f) : new Rect(1132f, -71f, 788f, 1182f);
        echo = HikayeKit.Art(art, "p40_edge_" + key, r.x - 30f, r.y, r.width, r.height, TempoUITheme.WithAlpha(tone, 0.15f)).rectTransform;
        Image edge = HikayeKit.Art(art, "p40_edge_" + key, r.x, r.y, r.width, r.height);
        HikayeKit.Mask(edge, "p40_wind_" + key, 0.0032f);
        HikayeKit.Full(art, "p40_prism", new Color(1f, 1f, 1f, 0.78f));
        mistHome = mist.anchoredPosition;
        echoHome = echo.anchoredPosition;
        var group = art.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
    }

    private void Update()
    {
        if (mist == null || UIFractureDirector.ReducedMotion) return;
        float t = Time.unscaledTime;
        mist.anchoredPosition = mistHome + new Vector2(Mathf.Sin(t * 0.11f) * 26f, Mathf.Sin(t * 0.07f) * 5f);
        echo.anchoredPosition = echoHome + new Vector2(-10f * Mathf.Sin(t * 0.31f), 0f);
    }
}
