using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Muhur uzerindeki tek perk dugumu. Katmanlar: hale (yol/arama/secim), zemin (tur sekli), kenar, isaret (rune / illustrasyon),
/// Ustalik icin donen centikli muhur halkasi, durum rozeti, favori ve plan rozetleri, "YENI" etiketi ve ad yazisi.
/// Durum her zaman renk + rozet sekli + (kartta) metin ile gosterilir. Isaretci olaylarini sahibine iletir; surukleme ve
/// tekerlek olaylari ust nesneye (muhur gorunumu) kabarir.
/// </summary>
public class PerkNodeView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public string PerkId { get; private set; }
    public PerkDef Def { get; private set; }
    public RectTransform Rect { get; private set; }

    public Action<PerkNodeView> Hovered;
    public Action<PerkNodeView> Unhovered;
    public Action<PerkNodeView, PointerEventData.InputButton> Clicked;

    private Image halo, bg, edge, badge, fav, plan, sealRing;
    private RawImage rune;
    private TMP_Text label, newTag;
    private GameObject newTagRoot;
    private CanvasGroup group;
    private float size;
    private bool purchasable, owned;
    private float ringSpeed;
    private float labelAlpha = 1f;
    private float dim = 1f;

    public static PerkNodeView Create(Transform parent, PerkDef def, float sizePx, Color treeColor)
    {
        var go = new GameObject("Perk_" + def.id, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(sizePx, sizePx);
        var v = go.AddComponent<PerkNodeView>();
        v.Build(def, sizePx, treeColor);
        return v;
    }

    private void Build(PerkDef def, float sizePx, Color treeColor)
    {
        Def = def;
        PerkId = def.id;
        Rect = (RectTransform)transform;
        size = sizePx;

        halo = Layer("Halo", TempoUITheme.SoftGlow, sizePx * 2.1f, false);
        halo.color = new Color(1f, 1f, 1f, 0f);
        bg = Layer("Bg", PerkGlyphFactory.Frame(def.kind, true), sizePx, true); // isaretci hedefi
        edge = Layer("Edge", PerkGlyphFactory.Frame(def.kind, false), sizePx, false);

        if (def.kind == PerkKind.Ustalik)
        {
            sealRing = Layer("SealRing", PerkGlyphFactory.SealRing(PerkGlyphSeed.Notches(def.id)), sizePx * 1.3f, false);
            ringSpeed = 10f + PerkGlyphSeed.Hash(def.id) % 14u;
            if ((PerkGlyphSeed.Hash(def.id) & 1u) == 1u) ringSpeed = -ringSpeed;
        }

        var runeGo = new GameObject("Rune", typeof(RectTransform));
        var rrt = (RectTransform)runeGo.transform;
        rrt.SetParent(transform, false);
        float inner = def.kind == PerkKind.Yan ? 0.6f : def.kind == PerkKind.Temel ? 0.68f : 0.66f;
        rrt.sizeDelta = new Vector2(sizePx * inner, sizePx * inner);
        rune = runeGo.AddComponent<RawImage>();
        rune.texture = PerkGlyphFactory.Rune(def.id);
        rune.raycastTarget = false;

        float b = Mathf.Max(18f, sizePx * 0.34f);
        badge = Layer("Badge", null, b, false);
        badge.rectTransform.anchoredPosition = new Vector2(sizePx * 0.38f, -sizePx * 0.38f);
        fav = Layer("Fav", PerkGlyphFactory.BadgeSprite(PerkGlyphFactory.Badge.Star), b * 0.9f, false);
        fav.rectTransform.anchoredPosition = new Vector2(-sizePx * 0.4f, sizePx * 0.38f);
        fav.color = TempoUITheme.Hex(0xFACC15);
        plan = Layer("Plan", PerkGlyphFactory.BadgeSprite(PerkGlyphFactory.Badge.Pin), b * 0.9f, false);
        plan.rectTransform.anchoredPosition = new Vector2(sizePx * 0.4f, sizePx * 0.38f);
        plan.color = TempoUITheme.Cyan;

        // "YENI" etiketi: sari zemin, ustunde koyu yazi (yazi zeminin cocugu, boylece ustte cizilir)
        var newGo = new GameObject("New", typeof(RectTransform));
        var nrt = (RectTransform)newGo.transform;
        nrt.SetParent(transform, false);
        nrt.sizeDelta = new Vector2(46f, 18f);
        nrt.anchoredPosition = new Vector2(0f, sizePx * 0.5f + 10f);
        var newBg = newGo.AddComponent<Image>();
        newBg.sprite = TempoUITheme.RoundedBox; newBg.type = Image.Type.Sliced;
        newBg.color = TempoUITheme.Hex(0xFACC15);
        newBg.raycastTarget = false;
        newTag = MakeText(nrt, 12f, TempoUITheme.FontRole.Heading, TempoUITheme.Black);
        newTag.text = "YENİ";
        newTag.alignment = TextAlignmentOptions.Center;
        newTag.rectTransform.anchorMin = Vector2.zero; newTag.rectTransform.anchorMax = Vector2.one;
        newTag.rectTransform.offsetMin = Vector2.zero; newTag.rectTransform.offsetMax = Vector2.zero;
        newTagRoot = newGo;

        group = gameObject.AddComponent<CanvasGroup>();

        label = MakeText(transform, def.kind == PerkKind.Ustalik ? 17f : 15f, TempoUITheme.FontRole.Body, TempoUITheme.TextMuted);
        label.text = def.name;
        label.alignment = TextAlignmentOptions.Top;
        label.textWrappingMode = TextWrappingModes.Normal;
        var lrt = label.rectTransform;
        lrt.sizeDelta = new Vector2(Mathf.Max(120f, sizePx * 1.9f), 40f);
        lrt.anchoredPosition = new Vector2(0f, -sizePx * 0.5f - (def.kind == PerkKind.Ustalik ? 34f : 22f));
        label.outlineWidth = 0.2f;
        label.outlineColor = new Color32(0, 0, 0, 220);
    }

    private Image Layer(string name, Sprite sprite, float px, bool raycast)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(transform, false);
        rt.sizeDelta = new Vector2(px, px);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = raycast;
        img.preserveAspect = true;
        return img;
    }

    private static TMP_Text MakeText(Transform parent, float sizePt, TempoUITheme.FontRole role, Color c)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        TempoUITheme.StyleText(t, role, c);
        t.fontSize = sizePt;
        t.raycastTarget = false;
        t.richText = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    /// <summary>Gorunur durumu uygular. Renk tek isaret degildir: rozet sekli her durumda farklidir.</summary>
    public void Apply(SealNodeState state, Color tree, bool isNew, bool favourite, bool planned, bool readOnly)
    {
        owned = state == SealNodeState.Owned;
        purchasable = state == SealNodeState.Purchasable;
        bool illus = PerkGlyphFactory.HasIllustration(PerkId);
        Color darkBg = TempoUITheme.Hex(0x0E0E10);
        Color badgeColor;
        PerkGlyphFactory.Badge kind;
        switch (state)
        {
            case SealNodeState.Owned:
                bg.color = Color.Lerp(darkBg, tree, 0.42f);
                edge.color = tree;
                rune.color = illus ? Color.white : TempoUITheme.TextBright;
                kind = PerkGlyphFactory.Badge.Check; badgeColor = tree;
                break;
            case SealNodeState.Purchasable:
                bg.color = Color.Lerp(darkBg, tree, 0.12f);
                edge.color = tree;
                rune.color = illus ? Color.white : TempoUITheme.WithAlpha(tree, 0.95f);
                kind = PerkGlyphFactory.Badge.Plus; badgeColor = tree;
                break;
            case SealNodeState.NotEnoughPoints:
                bg.color = darkBg;
                edge.color = TempoUITheme.WithAlpha(tree, 0.5f);
                rune.color = TempoUITheme.WithAlpha(illus ? Color.white : tree, 0.6f);
                kind = PerkGlyphFactory.Badge.Coin; badgeColor = TempoUITheme.TextDim;
                break;
            case SealNodeState.MissingPrerequisite:
                bg.color = darkBg;
                edge.color = TempoUITheme.WithAlpha(TempoUITheme.TextDim, 0.55f);
                rune.color = TempoUITheme.WithAlpha(TempoUITheme.TextMuted, 0.45f);
                kind = PerkGlyphFactory.Badge.Ring; badgeColor = TempoUITheme.TextDim;
                break;
            case SealNodeState.LockedBranch:
                bg.color = TempoUITheme.Hex(0x09090A);
                edge.color = TempoUITheme.WithAlpha(TempoUITheme.Locked, 0.9f);
                rune.color = TempoUITheme.WithAlpha(TempoUITheme.TextDim, 0.25f);
                kind = PerkGlyphFactory.Badge.Lock; badgeColor = TempoUITheme.TextDim;
                break;
            case SealNodeState.InactiveForm:
                bg.color = TempoUITheme.Hex(0x09090A);
                edge.color = TempoUITheme.WithAlpha(tree, 0.3f);
                rune.color = TempoUITheme.WithAlpha(tree, 0.3f);
                kind = PerkGlyphFactory.Badge.Stamp; badgeColor = TempoUITheme.WithAlpha(tree, 0.8f);
                break;
            default: // NotLive
                bg.color = TempoUITheme.Hex(0x0B0B0C);
                edge.color = TempoUITheme.WithAlpha(TempoUITheme.Locked, 0.75f);
                rune.color = TempoUITheme.WithAlpha(TempoUITheme.TextDim, 0.3f);
                kind = PerkGlyphFactory.Badge.Slash; badgeColor = TempoUITheme.WithAlpha(TempoUITheme.Crimson, 0.75f);
                break;
        }
        badge.sprite = PerkGlyphFactory.BadgeSprite(kind);
        badge.color = badgeColor;
        if (sealRing != null) sealRing.color = TempoUITheme.WithAlpha(edge.color, owned ? 1f : 0.7f * edge.color.a + 0.1f);
        fav.enabled = favourite;
        plan.enabled = planned;
        newTagRoot.SetActive(isNew && purchasable && !readOnly);
        label.color = owned ? TempoUITheme.TextBright : purchasable ? TempoUITheme.Text : TempoUITheme.TextDim;
    }

    /// <summary>Arama/filtre soluklastirmasi (1 = tam).</summary>
    public void SetDim(float alpha)
    {
        dim = alpha;
        ApplyAlpha();
    }

    /// <summary>Ad yazisinin gorunurlugu (yakinlastirmaya gore).</summary>
    public void SetLabelAlpha(float a)
    {
        labelAlpha = a;
        ApplyAlpha();
    }

    private void ApplyAlpha()
    {
        if (group != null) group.alpha = dim;
        label.alpha = labelAlpha;
    }

    /// <summary>Hale: 0 yok, renk + guc. Secim, yol ve arama isabeti burada birlesir.</summary>
    public void SetHalo(Color c, float strength)
    {
        halo.color = TempoUITheme.WithAlpha(c, Mathf.Clamp01(strength));
    }

    /// <summary>Kare animasyonu (olceksiz zaman): alinabilir kenar nabzi, Ustalik muhrunun donusu. Bellek ayirmaz.</summary>
    public void Tick(float t, float dt)
    {
        if (purchasable)
        {
            Color c = edge.color;
            c.a = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(t * 4.2f));
            edge.color = c;
        }
        if (sealRing != null)
        {
            float speed = owned ? ringSpeed * 2.2f : ringSpeed;
            sealRing.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * speed);
            float s = owned ? 1f + 0.04f * Mathf.Sin(t * 3f) : 1f;
            sealRing.rectTransform.localScale = new Vector3(s, s, 1f);
        }
    }

    public void OnPointerEnter(PointerEventData e) { if (Hovered != null) Hovered(this); }
    public void OnPointerExit(PointerEventData e) { if (Unhovered != null) Unhovered(this); }
    public void OnPointerClick(PointerEventData e) { if (Clicked != null) Clicked(this, e.button); }
}
