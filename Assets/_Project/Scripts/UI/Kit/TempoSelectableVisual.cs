using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Buton turleri (3.7-02): Birincil (altin), Ikincil (celik), Kritik (kizil), Ikonlu (mor), Menu (elmas imlecli).</summary>
public enum ButtonKind { Primary, Secondary, Critical, Icon, Menu }

/// <summary>Etkilesim durumlari (3.7-02): yedisi gorsel olarak ayri okunur.</summary>
public enum InteractionState { Normal, Hover, Focus, Selected, Pressed, Disabled, Locked }

/// <summary>
/// Tek durum makinesi (UI-01 §3.3; TempoButtonFX ve ButtonJuice'in kit karsiligi). Unity Selectable gecislerini kullanmaz
/// (transition None); durumu TempoFrame shader katmanlarina ve susler/metne yazar. Odak (altin cizgi) ve hover (mor isik)
/// gorsel olarak ayridir; kilitli durum metin + kilit simgesi tasir, yalniz renge dayanmaz.
/// Eski TempoButtonFX/ButtonJuice, bagli ekranlar UI-03..05'te bu bilesene gecince kaldirilir (karsiligi hazir olmadan degil).
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class TempoSelectableVisual : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
    ISelectHandler, IDeselectHandler
{
    private ButtonKind kind;
    private TempoFrame frame;
    private TextMeshProUGUI label;
    private Image lockIcon, leftDiamond, rightDiamond, menuCursor;
    private Selectable selectable;

    private bool hovered, focused, pressed, selected, locked;
    private InteractionState? forced;
    private InteractionState shown = (InteractionState)(-1);
    private float hover01, focus01;

    public InteractionState State => forced ?? Compute();
    public ButtonKind Kind => kind;
    public TextMeshProUGUI Label => label;
    public TempoFrame Frame => frame;

    /// <summary>Kalici secim (sekme/secenek: "Secili").</summary>
    public bool Selected { get => selected; set { selected = value; Refresh(); } }

    /// <summary>Kilitli: kosul saglanmadi. Tiklanamaz, kilit simgesi gorunur.</summary>
    public bool Locked
    {
        get => locked;
        set
        {
            locked = value;
            if (selectable != null) selectable.interactable = !value && selectable.interactable;
            Refresh();
        }
    }

    /// <summary>Galeri: durumu sabitler (null = gercek etkilesim).</summary>
    public void Force(InteractionState? state) { forced = state; Refresh(true); }

    /// <summary>Kilit simgesinin yeri (varsayilan sol kenar). Ikonlu kartlar simgeyi ikonun kosesine alir; ikonla cakismaz.</summary>
    public void SetLockGlyph(Vector2 anchor, Vector2 pos, float size)
    {
        if (lockIcon == null) return;
        TempoCanvasFactory.Anchor(lockIcon.rectTransform, anchor, pos, new Vector2(size, size));
        lockIcon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        lockIcon.transform.SetAsLastSibling();
    }

    public void Init(ButtonKind k, TempoFrame f, TextMeshProUGUI l, Selectable s)
    {
        kind = k;
        frame = f;
        label = l;
        selectable = s;
        if (selectable != null) selectable.transition = Selectable.Transition.None;

        lockIcon = Glyph("Lock", UIGlyphs.Kind.Lock, new Vector2(0f, 0.5f), new Vector2(18f, 0f), 18f);
        leftDiamond = Glyph("SelL", UIGlyphs.Kind.Diamond, new Vector2(0f, 0.5f), new Vector2(14f, 0f), 10f);
        rightDiamond = Glyph("SelR", UIGlyphs.Kind.Diamond, new Vector2(1f, 0.5f), new Vector2(-14f, 0f), 10f);
        if (kind == ButtonKind.Menu)
            menuCursor = Glyph("MenuCursor", UIGlyphs.Kind.Diamond, new Vector2(0f, 0.5f), new Vector2(-16f, 0f), 12f);
        Refresh(true);
    }

    private Image Glyph(string name, UIGlyphs.Kind g, Vector2 anchor, Vector2 pos, float size)
    {
        var img = TempoCanvasFactory.Image(transform, name, UIGlyphs.Get(g), TempoUITheme.Gold);
        TempoCanvasFactory.Anchor(img.rectTransform, anchor, pos, new Vector2(size, size));
        img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        img.enabled = false;
        return img;
    }

    private InteractionState Compute()
    {
        if (locked) return InteractionState.Locked;
        if (selectable != null && !selectable.IsInteractable()) return InteractionState.Disabled;
        if (pressed) return InteractionState.Pressed;
        if (focused) return InteractionState.Focus;
        if (hovered) return InteractionState.Hover;
        if (selected) return InteractionState.Selected;
        return InteractionState.Normal;
    }

    private void OnEnable() => Refresh(true);

    /// <summary>interactable koddan degisince olay gelmez: devre disi birincil dugme altin kalip acik gibi gorunuyordu.</summary>
    private void LateUpdate()
    {
        if (frame != null && State != shown) Refresh();
    }

    private void OnDisable()
    {
        hovered = pressed = false;
        UITween.CancelAll(this);
    }

    public void OnPointerEnter(PointerEventData e) { hovered = true; Refresh(); }
    public void OnPointerExit(PointerEventData e) { hovered = false; pressed = false; Refresh(); }
    public void OnPointerDown(PointerEventData e) { pressed = true; Refresh(); }
    public void OnPointerUp(PointerEventData e) { pressed = false; Refresh(); }
    public void OnSelect(BaseEventData e) { focused = e is not PointerEventData; Refresh(); }
    public void OnDeselect(BaseEventData e) { focused = false; Refresh(); }

    private void Refresh(bool instant = false)
    {
        if (frame == null) return;
        InteractionState s = State;
        if (s == shown && !instant) return;
        shown = s;

        float targetHover = s == InteractionState.Hover || s == InteractionState.Pressed ? 1f : 0f;
        float targetFocus = s == InteractionState.Focus ? 1f : 0f;
        if (instant || !Application.isPlaying)
        {
            hover01 = targetHover; focus01 = targetFocus;
            ApplyVisual(s);
        }
        else
        {
            float h0 = hover01, f0 = focus01;
            UITween.To(this, "state", 0f, 1f, UITokens.DurHover, k =>
            {
                hover01 = Mathf.Lerp(h0, targetHover, k);
                focus01 = Mathf.Lerp(f0, targetFocus, k);
                ApplyVisual(s);
            });
        }
    }

    private Color KindBorder()
    {
        switch (kind)
        {
            case ButtonKind.Primary: return TempoUITheme.Gold;
            case ButtonKind.Critical: return TempoUITheme.Crimson;
            case ButtonKind.Icon: return TempoUITheme.Violet;
            default: return TempoUITheme.Steel;
        }
    }

    /// <summary>
    /// UI-03C-R2 durum dili: Birincil dovulmus altin levha (koyu yazi), Ikincil obsidyen plaka, secili sekme altin camli koyu
    /// bronz. Her durum dolguyla da ayrilir; yalniz kenar rengi degismez.
    /// </summary>
    private void ApplyVisual(InteractionState s)
    {
        bool primary = kind == ButtonKind.Primary;
        Color border = primary ? TempoUITheme.GoldBright : KindBorder();
        Color glow = TempoUITheme.WithAlpha(border, 0.45f);
        Color fillTop = primary ? TempoUITheme.Hex(0xE3BC68) : kind == ButtonKind.Critical ? TempoUITheme.Hex(0x3C141A) : TempoUITheme.Hex(0x262031);
        Color fillBottom = primary ? TempoUITheme.Hex(0xAE8236) : kind == ButtonKind.Critical ? TempoUITheme.Hex(0x16080B) : TempoUITheme.Hex(0x100D16);
        float desat = 0f, pulse = 0f;
        Color onGold = TempoUITheme.Hex(0x0A0602);
        Color text = primary ? onGold : TempoUITheme.Ivory;
        if (kind == ButtonKind.Secondary) border = Color.Lerp(TempoUITheme.Steel, TempoUITheme.Hex(0x8F7140), 0.55f);

        switch (s)
        {
            case InteractionState.Hover:
                if (primary)
                {
                    fillTop = TempoUITheme.Hex(0xF6DC97); fillBottom = TempoUITheme.Hex(0xC89A48);
                    border = TempoUITheme.Hex(0xFFE9A8);
                    glow = TempoUITheme.WithAlpha(TempoUITheme.GoldBright, 0.6f);
                }
                else
                {
                    border = kind == ButtonKind.Critical ? Color.Lerp(border, TempoUITheme.Ivory, 0.25f) : TempoUITheme.Gold;
                    fillTop = Color.Lerp(fillTop, TempoUITheme.VioletSoft, 0.20f);
                    fillBottom = Color.Lerp(fillBottom, TempoUITheme.Violet, 0.12f);
                    glow = TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.38f);
                }
                break;
            case InteractionState.Focus:
                border = TempoUITheme.GoldBright;
                glow = TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.85f);
                pulse = 0.5f;
                break;
            case InteractionState.Selected:
                border = TempoUITheme.GoldBright;
                glow = TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.55f);
                fillTop = TempoUITheme.Hex(0x57411B); fillBottom = TempoUITheme.Hex(0x1C140A);
                text = TempoUITheme.GoldBright;
                break;
            case InteractionState.Pressed:
                if (primary) { fillTop = TempoUITheme.Hex(0x8C6728); fillBottom = TempoUITheme.Hex(0xB48A3E); }
                else
                {
                    border = Color.Lerp(TempoUITheme.Steel, TempoUITheme.VioletSoft, 0.6f);
                    glow = TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.42f);
                    fillTop = TempoUITheme.Hex(0x120E1A); fillBottom = TempoUITheme.Hex(0x2A2140);
                }
                break;
            case InteractionState.Disabled:
                border = TempoUITheme.SteelDark;
                glow = Color.clear;
                desat = 1f;
                fillTop = TempoUITheme.Hex(0x24222A); fillBottom = TempoUITheme.Hex(0x15141A);
                text = TempoUITheme.Hex(0x8B8796);
                break;
            case InteractionState.Locked:
                border = TempoUITheme.SteelDark;
                glow = Color.clear;
                desat = 0.7f;
                fillTop = TempoUITheme.Hex(0x1D1B23); fillBottom = TempoUITheme.Hex(0x121117);
                text = TempoUITheme.TextDim;
                break;
        }
        fillTop.a = fillBottom.a = 0.97f;

        frame.SetStateLayers(hover01, focus01, pulse, desat, border, glow, fillTop, fillBottom);
        if (label != null)
        {
            label.color = text;
            // Ince Cinzel koyu yazi altin ustunde erir (dogrusal renk uzayi): altin dolguda kalin yazilir.
            if (primary) label.fontStyle = FontStyles.Bold;
        }
        if (lockIcon != null) { lockIcon.enabled = s == InteractionState.Locked; lockIcon.color = TempoUITheme.TextDim; }
        bool sel = s == InteractionState.Selected;
        if (leftDiamond != null) leftDiamond.enabled = sel;
        if (rightDiamond != null) rightDiamond.enabled = sel;
        if (menuCursor != null)
        {
            menuCursor.enabled = s == InteractionState.Hover || s == InteractionState.Focus || sel;
            menuCursor.color = s == InteractionState.Focus ? TempoUITheme.GoldBright : TempoUITheme.VioletSoft;
        }

        // Basili: hafif cokme (yalniz gorunus; tiklama alanini degistirmez)
        transform.localScale = s == InteractionState.Pressed ? new Vector3(0.97f, 0.97f, 1f) : Vector3.one;
    }
}
