using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Perk kaynak seridi: PerkHooks.ResourceMeters'ta kayitli her kaynagi (Celik enerjisi, Irade, Akis, Hazne, Kan Muhru, Kizil Ahit)
/// kucuk bir yuvada cizer: ad, doluluk cubugu, tus ipucu ([R]/[F]) ve renkten bagimsiz durum (tam = cerceve + "HAZIR" etiketi + nabiz,
/// etkin = "AKTIF" etiketi). TempoBladeMeterUI tarafindan sayacin altina, ayni tuvalin cocugu olarak kurulur.
/// Yerlesim sabittir: 2 sutun x 3 satir = 6 yuva (en cok 6 kaynak olabilir); bir kaynak gelip gidince digerleri kaymaz,
/// yuva solarak acilir/kapanir. Olcekten bagimsiz zamanla animasyonlanir; degisen metin disinda kare basina ayirma yok.
/// </summary>
public class PerkResourceStrip : MonoBehaviour
{
    private const int Columns = 2, Rows = 3, SlotCount = Columns * Rows;
    private const float SlotW = 202f, SlotH = 24f, Gap = 4f;
    private const float FadeSpeed = 5f;

    private sealed class Slot
    {
        public RectTransform root;
        public CanvasGroup group;
        public Image bg, fill, frame;
        public TextMeshProUGUI label, key, tag;
        public PerkResourceMeter meter;      // null: bosaliyor (solarak kapanir)
        public Color color = Color.white;
        public float shownFill;
        public string shownName, shownKey, shownTag;
        public int shownKeyCode = -1;
        public float alpha;
    }

    private readonly Slot[] slots = new Slot[SlotCount];
    private static readonly Color Panel = new Color(0.04f, 0.04f, 0.04f, 0.78f);

    public static PerkResourceStrip Create(RectTransform meterRoot, Vector2 offset)
    {
        var go = new GameObject("PerkResourceStrip", typeof(RectTransform));
        go.layer = meterRoot.gameObject.layer;
        go.AddComponent<TempoThemeIgnore>();
        var rt = (RectTransform)go.transform;
        rt.SetParent(meterRoot, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = offset;
        rt.sizeDelta = new Vector2(Columns * SlotW + (Columns - 1) * Gap, Rows * SlotH + (Rows - 1) * Gap);
        var strip = go.AddComponent<PerkResourceStrip>();
        strip.Build(rt);
        return strip;
    }

    private void Build(RectTransform root)
    {
        for (int i = 0; i < SlotCount; i++)
        {
            int col = i % Columns, row = i / Columns;
            var s = new Slot();
            s.root = NewRect("Slot" + i, root);
            s.root.anchorMin = s.root.anchorMax = new Vector2(0f, 1f);
            s.root.pivot = new Vector2(0f, 1f);
            s.root.anchoredPosition = new Vector2(col * (SlotW + Gap), -row * (SlotH + Gap));
            s.root.sizeDelta = new Vector2(SlotW, SlotH);
            s.group = s.root.gameObject.AddComponent<CanvasGroup>();
            s.group.alpha = 0f;
            s.group.blocksRaycasts = false;
            s.group.interactable = false;

            s.bg = Box("Bg", s.root, TempoUITheme.RoundedBox, Panel);
            // Doluluk: alt kenarda 4 birimlik cubuk; genislik anchorMax.x ile olceklenir (sprite gerekmez).
            var fillRt = NewRect("Fill", s.root);
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(0f, 0f);
            fillRt.pivot = new Vector2(0f, 0f);
            fillRt.anchoredPosition = new Vector2(3f, 2f);
            fillRt.sizeDelta = new Vector2(0f, 4f);
            s.fill = fillRt.gameObject.AddComponent<Image>();
            s.fill.raycastTarget = false;

            s.frame = Box("Ready", s.root, TempoUITheme.RoundedFrame, Color.white);
            s.frame.type = Image.Type.Sliced;
            s.frame.enabled = false;

            s.label = Text("Label", s.root, TextAlignmentOptions.MidlineLeft, 11f, new Vector2(8f, 5f), new Vector2(-84f, 0f), false);
            s.key = Text("Key", s.root, TextAlignmentOptions.MidlineRight, 11f, Vector2.zero, Vector2.zero, true);
            s.tag = Text("Tag", s.root, TextAlignmentOptions.MidlineRight, 10f, Vector2.zero, Vector2.zero, true);
            // Anahtar ve etiket sag tarafta yan yana: etiket en sagda, tus onun solunda.
            SetRight(s.tag.rectTransform, 6f, 46f);
            SetRight(s.key.rectTransform, 54f, 28f);
            slots[i] = s;
        }
    }

    private static void SetRight(RectTransform rt, float rightInset, float width)
    {
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.offsetMin = new Vector2(-(rightInset + width), 5f);
        rt.offsetMax = new Vector2(-rightInset, 0f);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;
        var list = PerkHooks.ResourceMeters;

        // Kayitli kaynaklari yuvalara bagla (sabit yuva: kaynak kalkana kadar ayni yerde kalir).
        for (int m = 0; m < list.Count; m++)
        {
            PerkResourceMeter meter = list[m];
            if (meter == null || FindSlot(meter) != null) continue;
            Slot free = FreeSlot();
            if (free == null) break; // 6'dan fazlasi gelirse tasanlar cizilmez
            free.meter = meter;
            free.shownFill = Mathf.Clamp01(meter.fill01);
            free.shownName = null; free.shownKey = null; free.shownTag = null; free.shownKeyCode = -1;
        }

        for (int i = 0; i < SlotCount; i++)
        {
            Slot s = slots[i];
            if (s.meter != null && !list.Contains(s.meter)) s.meter = null; // kayitten dustu: solarak kapan

            float targetAlpha = s.meter != null ? 1f : 0f;
            s.alpha = Mathf.MoveTowards(s.alpha, targetAlpha, FadeSpeed * dt);
            if (!Mathf.Approximately(s.group.alpha, s.alpha)) s.group.alpha = s.alpha;
            if (s.meter == null)
            {
                if (s.alpha <= 0f && s.root.gameObject.activeSelf) s.root.gameObject.SetActive(false);
                continue;
            }
            if (!s.root.gameObject.activeSelf) s.root.gameObject.SetActive(true);
            Refresh(s, now, dt);
        }
    }

    private Slot FindSlot(PerkResourceMeter m)
    {
        for (int i = 0; i < SlotCount; i++) if (slots[i].meter == m) return slots[i];
        return null;
    }

    private Slot FreeSlot()
    {
        // once tamamen bos (gorunmez) yuva; yoksa solmakta olan
        for (int i = 0; i < SlotCount; i++) if (slots[i].meter == null && slots[i].alpha <= 0f) return slots[i];
        for (int i = 0; i < SlotCount; i++) if (slots[i].meter == null) return slots[i];
        return null;
    }

    private void Refresh(Slot s, float now, float dt)
    {
        PerkResourceMeter m = s.meter;
        float target = Mathf.Clamp01(m.fill01);
        s.shownFill = Mathf.MoveTowards(s.shownFill, target, Mathf.Max(0.05f, Mathf.Abs(target - s.shownFill)) * 8f * dt);

        // Kizil Ahit'te doluluk kalan sure: tam dolu "hazir" degil "aktif" demektir.
        bool timer = m.perkId == "I10";
        bool ready = !timer && target >= 0.999f;
        bool active = !ready && m.highlighted;
        string tagText = ready ? "HAZIR" : (active ? "AKTİF" : string.Empty);

        if (s.shownName != m.name)
        {
            s.shownName = m.name;
            s.label.text = m.name;
        }
        if (s.shownTag != tagText)
        {
            s.shownTag = tagText;
            s.tag.text = tagText;
        }

        TempoKeybinds.ExtraKey? keyFor = KeyFor(m.perkId);
        int code = -1;
        if (keyFor.HasValue) code = (int)TempoKeybinds.GetExtra(keyFor.Value);
        if (code != s.shownKeyCode)
        {
            s.shownKeyCode = code;
            s.key.text = keyFor.HasValue ? "[" + TempoKeybinds.KeyName(TempoKeybinds.GetExtra(keyFor.Value)) + "]" : string.Empty;
        }

        Color c = m.color;
        float pulse = 0.5f + 0.5f * Mathf.Sin(now * 7f);
        s.fill.color = ready ? Color.Lerp(c, Color.white, 0.3f * pulse) : c;
        var fr = (RectTransform)s.fill.transform;
        float w = (SlotW - 6f) * s.shownFill;
        if (!Mathf.Approximately(fr.sizeDelta.x, w)) fr.sizeDelta = new Vector2(w, 4f);

        // Hazir: cerceve (renk disi isaret) + nabiz; aktif: yumusak cerceve; digerleri cercevesiz.
        bool framed = ready || active;
        if (s.frame.enabled != framed) s.frame.enabled = framed;
        if (framed)
            s.frame.color = new Color(c.r, c.g, c.b, ready ? 0.65f + 0.35f * pulse : 0.45f);

        Color text = ready ? Color.white : TempoUITheme.TextMuted;
        s.label.color = text;
        s.tag.color = ready ? c : TempoUITheme.TextDim;
        s.key.color = TempoUITheme.TextDim;
    }

    /// <summary>Kaynagi tetikleyen yetenek tusu (yoksa null). Yalniz sahip olunan yetenegin tusu gosterilir.</summary>
    private static TempoKeybinds.ExtraKey? KeyFor(string perkId)
    {
        switch (perkId)
        {
            case "O14": // Hazne
                return PerkHooks.IsActive("O16") || PerkHooks.IsActive("O18") ? TempoKeybinds.ExtraKey.PerkTempo : (TempoKeybinds.ExtraKey?)null;
            case "I06": // Kan Muhru
                return TempoKeybinds.ExtraKey.PerkForm;
            default:
                return null;
        }
    }

    // ---------------------------------------------------------------- kurulum yardimcilari

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static Image Box(string name, RectTransform parent, Sprite sprite, Color color)
    {
        var rt = NewRect(name, parent);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = rt.gameObject.AddComponent<Image>();
        img.raycastTarget = false;
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.color = color;
        return img;
    }

    private static TextMeshProUGUI Text(string name, RectTransform parent, TextAlignmentOptions align, float size,
        Vector2 offsetMin, Vector2 offsetMax, bool noWrap)
    {
        var rt = NewRect(name, parent);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        TempoUITheme.StyleText(t, TempoUITheme.FontRole.Body, TempoUITheme.TextMuted);
        t.alignment = align;
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.enableAutoSizing = !noWrap;
        if (!noWrap) { t.fontSizeMin = 8f; t.fontSizeMax = size; }
        return t;
    }
}
