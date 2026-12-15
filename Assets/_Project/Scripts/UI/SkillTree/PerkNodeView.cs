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
    // UI-03C P21: Astra dugum sanati (yoksa null; prosedurel cerceve kalir)
    private Image ownedOv, plannedOv, selectedOv, lockOv;
    private bool art;
    private RawImage rune;
    private TMP_Text label;
    private Image labelPlate;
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
        // UI-03C P21: notr tas dugum + renklenen durum katmanlari (160 px tuval = dugum boyu; node 180, selected 192).
        art = UIScreenArt.Has("p21_node");
        if (art)
        {
            bg = Layer("Bg", UIScreenArt.Get("p21_node"), sizePx * 180f / 160f, true); // isaretci hedefi
            ownedOv = Layer("Owned", UIScreenArt.Get("p21_owned"), sizePx, false);
            edge = Layer("Edge", UIScreenArt.Get("p21_available"), sizePx, false);
            plannedOv = Layer("Planned", UIScreenArt.Get("p21_planned"), sizePx, false);
        }
        else
        {
            bg = Layer("Bg", PerkGlyphFactory.Frame(def.kind, true), sizePx, true); // isaretci hedefi
            edge = Layer("Edge", PerkGlyphFactory.Frame(def.kind, false), sizePx, false);
        }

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
        if (art)
        {
            // UI-03C-R2: kilit, perk simgesinin yerini almaz (butun kilitli dugumler ayni gorunuyordu); rozet yerinde durur.
            lockOv = Layer("Lock", UIScreenArt.Get("p21_locked"), sizePx * 0.46f, false);
            lockOv.rectTransform.anchoredPosition = new Vector2(sizePx * 0.40f, -sizePx * 0.38f);
            selectedOv = Layer("Selected", UIScreenArt.Get("p21_selected"), sizePx * 192f / 160f, false);
            lockOv.enabled = selectedOv.enabled = false;
        }

        float b = Mathf.Max(18f, sizePx * 0.34f);
        badge = Layer("Badge", null, b, false);
        badge.rectTransform.anchoredPosition = new Vector2(sizePx * 0.38f, -sizePx * 0.38f);
        Sprite favArt = art ? UIScreenArt.Get("p21_favorite") : null;
        fav = Layer("Fav", favArt != null ? favArt : PerkGlyphFactory.BadgeSprite(PerkGlyphFactory.Badge.Star), favArt != null ? sizePx * 72f / 160f : b * 0.9f, false);
        // P21: favori sag ustte bagimsiz yildiz (renkli sanat; prosedurelde sari)
        fav.rectTransform.anchoredPosition = favArt != null ? new Vector2(sizePx * 0.42f, sizePx * 0.42f) : new Vector2(-sizePx * 0.4f, sizePx * 0.38f);
        fav.color = favArt != null ? Color.white : TempoUITheme.Hex(0xFACC15);
        plan = Layer("Plan", PerkGlyphFactory.BadgeSprite(PerkGlyphFactory.Badge.Pin), b * 0.9f, false);
        plan.rectTransform.anchoredPosition = favArt != null ? new Vector2(-sizePx * 0.4f, sizePx * 0.38f) : new Vector2(sizePx * 0.4f, sizePx * 0.38f);
        plan.color = TempoUITheme.Cyan;

        // UI-03C-R: "YENI" hap etiketi her alinabilir dugumde kalabalik yapiyordu; yerine dugumun tepesinde kucuk altin
        // elmas (ayni durum: alinabilir ve henuz gorulmemis). Aciklamasi sol panelin isaretlerinde.
        var newGo = new GameObject("New", typeof(RectTransform));
        var nrt = (RectTransform)newGo.transform;
        nrt.SetParent(transform, false);
        nrt.sizeDelta = new Vector2(11f, 11f);
        nrt.anchoredPosition = new Vector2(0f, sizePx * 0.5f + 7f);
        nrt.localEulerAngles = new Vector3(0f, 0f, 45f);
        var newBg = newGo.AddComponent<Image>();
        newBg.color = TempoUITheme.Hex(0xFACC15);
        newBg.raycastTarget = false;
        newTagRoot = newGo;

        group = gameObject.AddComponent<CanvasGroup>();

        // UI-03C-R2: ad, koyu tas plakada durur; yeri SealView'in cakisma cozucusunden gelir (PlaceLabel).
        labelPlate = Layer("LabelPlate", TempoUITheme.RoundedBox, 10f, false);
        labelPlate.type = Image.Type.Sliced; labelPlate.preserveAspect = false; labelPlate.pixelsPerUnitMultiplier = 1.6f;
        bool large = def.kind == PerkKind.Ustalik || def.kind == PerkKind.Buyuk;
        label = MakeText(transform, def.kind == PerkKind.Ustalik ? 20f : large ? 17f : 15f, TempoUITheme.FontRole.Body, TempoUITheme.Ivory);
        label.text = def.name;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.lineSpacing = -14f;
        float wrap = def.kind == PerkKind.Ustalik ? 170f : large ? 132f : 112f;
        Vector2 oneLine = label.GetPreferredValues(def.name, 2000f, 100f);
        Vector2 want = oneLine.x <= wrap ? oneLine : label.GetPreferredValues(def.name, wrap, 200f);
        label.rectTransform.sizeDelta = new Vector2(Mathf.Min(wrap, want.x) + 4f, want.y);
        LabelSize = label.rectTransform.sizeDelta + new Vector2(12f, 5f);
        labelPlate.rectTransform.sizeDelta = LabelSize;
        PlaceLabel(new Vector2(0f, -(sizePx + LabelSize.y) * 0.5f - 4f));
    }

    /// <summary>Ad plakasinin boyutu (muhur px).</summary>
    public Vector2 LabelSize { get; private set; }

    public Vector2 LabelOffset { get; private set; }

    /// <summary>Kabul: adin cizim sirasi plakasindan okunur.</summary>
    public Image LabelPlate => labelPlate;

    /// <summary>Ad plakasini dugum merkezine gore yerlestirir.</summary>
    public void PlaceLabel(Vector2 offset)
    {
        LabelOffset = offset;
        label.rectTransform.anchoredPosition = offset;
        labelPlate.rectTransform.anchoredPosition = offset;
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
        if (art) ApplyArt(state, tree, planned);
        if (sealRing != null) sealRing.color = TempoUITheme.WithAlpha(edge.color, owned ? 1f : 0.7f * edge.color.a + 0.1f);
        fav.enabled = favourite;
        plan.enabled = planned;
        newTagRoot.SetActive(isNew && purchasable && !readOnly);
        label.color = owned ? TempoUITheme.GoldBright : purchasable ? TempoUITheme.Ivory : TempoUITheme.Hex(0xBDB6CC);
        labelPlate.color = owned ? TempoUITheme.Hex(0x2A1F0C) : TempoUITheme.Hex(0x08060C);
        ApplyAlpha();
    }

    /// <summary>
    /// P21 sanat katmanlari: tas zemin durumla aydinlanir/kararir, alinmis ic isik ve erisim konturu agac renginde,
    /// plan kesik cizgisi camgobegi; kilitte ic simge kilide doner. Rozet sekli (Apply) erisilebilirlik icin kalir.
    /// </summary>
    private void ApplyArt(SealNodeState state, Color tree, bool planned)
    {
        bool lockedish = state == SealNodeState.LockedBranch || state == SealNodeState.MissingPrerequisite;
        bg.color = owned || purchasable ? Color.white
            : state == SealNodeState.NotEnoughPoints ? new Color(0.86f, 0.85f, 0.90f, 1f)
            : new Color(0.82f, 0.80f, 0.88f, 1f);
        ownedOv.color = TempoUITheme.WithAlpha(tree, owned ? 0.9f : 0f);
        edge.color = owned ? TempoUITheme.WithAlpha(tree, 0.8f)
            : purchasable ? tree
            : state == SealNodeState.NotEnoughPoints ? TempoUITheme.WithAlpha(tree, 0.35f)
            : new Color(0f, 0f, 0f, 0f);
        plannedOv.color = TempoUITheme.WithAlpha(TempoUITheme.Cyan, planned ? 0.95f : 0f);
        lockOv.enabled = state == SealNodeState.LockedBranch;
        badge.enabled = !lockOv.enabled;
        if (lockedish) rune.color = PerkGlyphFactory.HasIllustration(PerkId) ? new Color(0.62f, 0.60f, 0.70f, 1f) : TempoUITheme.WithAlpha(TempoUITheme.Ivory, 0.78f); // renkli P27 ikonu kilitliyken alinabilir sanilmasin
    }

    /// <summary>Secim pusulasi (P21 selected); prosedurel modda hale yeterlidir.</summary>
    public void SetSelected(bool on)
    {
        if (selectedOv != null) selectedOv.enabled = on;
    }

    /// <summary>Arama/filtre soluklastirmasi (1 = tam).</summary>
    /// <summary>Suzgec soldurmasi (1 tam, ~0,18 eslesmeyen).</summary>
    public float Dim => dim;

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
        Color p = labelPlate.color; p.a = 0.86f * labelAlpha; labelPlate.color = p;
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
