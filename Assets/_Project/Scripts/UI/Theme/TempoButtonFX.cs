using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Temaya uygun buton gorunumu ve tepkisi (stil panosu "tb-menu").
/// Bekleme: seffaf (Menu) ya da koyu kutu (Solid) zemin, soluk cerceve.
/// Uzerine gelme / klavye secimi: mor cerceve + mor zemin tonu + parlak yazi + soldaki mor isaret cizgisi, yazi hafif kayar.
/// Basma: kisa cyan parlama. Zaman olcegi 0 iken (duraklatma) de calisir.
/// Butonun kendi renk gecisi kapatilir; tiklama davranisina dokunulmaz.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public class TempoButtonFX : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    public enum Variant { Menu, Solid, Accent, Danger }

    public Variant variant = Variant.Solid;
    [Tooltip("Uzerine gelince yazinin saga kayma miktari (px).")]
    public float hoverShift = 8f;
    public float animSpeed = 14f;

    private Button button;
    private Image background;
    private Image frame;
    private Image marker;
    private TMP_Text label;
    private Vector2 labelBasePos;
    private bool hovered;
    private bool selected;
    private float press;   // 1 -> 0 basma parlamasi
    private float hover;   // 0..1 yumusatilmis
    private bool built;

    public static TempoButtonFX Apply(Button button, Variant variant)
    {
        if (button == null) return null;
        var fx = button.GetComponent<TempoButtonFX>();
        if (fx == null) fx = button.gameObject.AddComponent<TempoButtonFX>();
        fx.variant = variant;
        fx.Build();
        return fx;
    }

    private void Awake() => Build();

    /// <summary>Gorunumu bastan kurar (editor onizlemesi: calisma aninda uretilen sprite/font yeniden atanir).</summary>
    public void Rebuild()
    {
        built = false;
        Build();
    }

    private void Build()
    {
        if (built) return;
        built = true;

        button = GetComponent<Button>();
        button.transition = Selectable.Transition.None;

        background = button.targetGraphic as Image ?? GetComponent<Image>();
        if (background == null) background = gameObject.AddComponent<Image>();
        background.sprite = TempoUITheme.RoundedBox;
        background.type = Image.Type.Sliced;
        background.pixelsPerUnitMultiplier = 1f;
        button.targetGraphic = background;

        frame = CreateChildImage("TempoFrame", TempoUITheme.RoundedFrame, true);
        marker = CreateChildImage("TempoMarker", null, false);
        var mr = marker.rectTransform;
        mr.anchorMin = new Vector2(0f, 0.2f);
        mr.anchorMax = new Vector2(0f, 0.8f);
        mr.pivot = new Vector2(0f, 0.5f);
        mr.sizeDelta = new Vector2(3f, 0f);
        mr.anchoredPosition = new Vector2(6f, 0f);

        label = GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            TempoUITheme.StyleText(label, TempoUITheme.FontRole.Heading);
            // Stil panosunda menu dugmeleri cumle duzeninde ("Oyuna başla"); Turkce I/İ donusumu da bozulmasin.
            label.fontStyle &= ~FontStyles.UpperCase;
            label.characterSpacing = 2f;
            labelBasePos = label.rectTransform.anchoredPosition;
        }

        Refresh(true);
    }

    private Image CreateChildImage(string name, Sprite sprite, bool stretch)
    {
        var existing = transform.Find(name);
        Image img = existing != null ? existing.GetComponent<Image>() : null;
        if (img == null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            go.transform.SetSiblingIndex(0);
            img = go.GetComponent<Image>();
        }

        img.raycastTarget = false;
        img.sprite = sprite;
        if (sprite != null) img.type = Image.Type.Sliced;
        if (stretch)
        {
            var r = img.rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }
        // Cerceve ve isaret arka planin ustunde, yazinin altinda kalsin.
        img.transform.SetSiblingIndex(0);
        return img;
    }

    private void OnDisable()
    {
        hovered = selected = false;
        press = 0f;
        hover = 0f;
        if (built) Refresh(true);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float target = (hovered || selected) && button.interactable ? 1f : 0f;
        hover = Mathf.MoveTowards(hover, target, dt * animSpeed * 0.5f);
        press = Mathf.MoveTowards(press, 0f, dt * 4f);
        Refresh(false);
    }

    private void Refresh(bool instant)
    {
        if (background == null) return;
        float h = instant ? ((hovered || selected) ? 1f : 0f) : Mathf.SmoothStep(0f, 1f, hover);
        bool interactable = button == null || button.interactable;

        Color accent = variant == Variant.Danger ? TempoUITheme.Crimson : TempoUITheme.Violet;
        Color idleBg, idleFrame;
        switch (variant)
        {
            case Variant.Menu:
                idleBg = TempoUITheme.WithAlpha(accent, 0f);
                idleFrame = TempoUITheme.WithAlpha(accent, 0f);
                break;
            case Variant.Accent:
                idleBg = TempoUITheme.WithAlpha(accent, 0.18f);
                idleFrame = TempoUITheme.WithAlpha(accent, 0.8f);
                break;
            default:
                idleBg = TempoUITheme.PanelRaised;
                idleFrame = TempoUITheme.Graphite;
                break;
        }

        Color hoverBg = variant == Variant.Solid || variant == Variant.Danger
            ? Color.Lerp(TempoUITheme.PanelRaised, accent, 0.16f)
            : TempoUITheme.WithAlpha(accent, 0.16f);

        Color bg = Color.Lerp(idleBg, hoverBg, h);
        Color fr = Color.Lerp(idleFrame, accent, h);
        if (press > 0f)
        {
            bg = Color.Lerp(bg, TempoUITheme.WithAlpha(TempoUITheme.Cyan, 0.35f), press);
            fr = Color.Lerp(fr, TempoUITheme.Cyan, press);
        }

        if (!interactable)
        {
            bg = TempoUITheme.WithAlpha(TempoUITheme.PanelRaised, bg.a);
            fr = TempoUITheme.Line;
        }

        background.color = bg;
        frame.color = fr;
        marker.color = TempoUITheme.WithAlpha(press > 0f ? TempoUITheme.Cyan : accent, h);

        if (label != null)
        {
            Color idleText = variant == Variant.Accent ? TempoUITheme.TextBright : TempoUITheme.TextMuted;
            label.color = interactable ? Color.Lerp(idleText, TempoUITheme.TextBright, h) : TempoUITheme.TextDim;
            label.rectTransform.anchoredPosition = labelBasePos + new Vector2(hoverShift * h, 0f);
        }
    }

    public void OnPointerEnter(PointerEventData eventData) => hovered = true;
    public void OnPointerExit(PointerEventData eventData) => hovered = false;
    public void OnPointerDown(PointerEventData eventData) { if (button.interactable) press = 1f; }
    public void OnPointerUp(PointerEventData eventData) { }
    public void OnSelect(BaseEventData eventData) => selected = true;
    public void OnDeselect(BaseEventData eventData) => selected = false;
}
