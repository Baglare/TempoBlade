using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Tek tooltip servisi (UI-01 §3.5). Ayni anda tek tooltip (TooltipGate), 300 ms gecikme, fare ve klavye odagi ayni yoldan,
/// tooltip icinde yeni tooltip acilmaz. Savasta yalniz duraklatma ya da panel acikken.
/// Terim baglantilari: TMP metnindeki &lt;link="term:..."&gt; (TermLinkRules) — sozluk TempoPedia Mekanikler kategorisi.
/// </summary>
public sealed class TooltipService : MonoBehaviour
{
    public struct Content
    {
        public string title;
        public string body;
        public string footer;
        public bool locked;
    }

    private static TooltipService instance;
    private readonly TooltipGate gate = new TooltipGate();
    private Func<string, Content?> resolver;
    private string pendingId;
    private Content pendingContent;
    private RectTransform anchorTarget;

    private Canvas canvas;
    private RectTransform panel;
    private TempoFrame frame;
    private TextMeshProUGUI title, body, footer;

    /// <summary>Savas sahnesi mi (Gameplay ve duraklatma kapali): tooltip acilmaz.</summary>
    public static Func<bool> InCombat = () => false;

    /// <summary>Terim cozucu; varsayilan TempoPedia katalogu, kesif durumu bilinmiyorsa kilitli kabul edilmez (galeri).</summary>
    public static Func<string, PediaPage> TermLookup = TempoPediaCatalog.Get;
    public static Func<PediaPage, bool> TermOpen = p => true;

    public static TooltipService Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("TooltipService");
                if (Application.isPlaying) DontDestroyOnLoad(go);
                instance = go.AddComponent<TooltipService>();
                instance.Build(null);
            }
            return instance;
        }
    }

    /// <summary>Galeri/yakalama: belirli kameraya bagli tuvalle kurar.</summary>
    public static TooltipService CreateFor(Camera cam)
    {
        if (instance != null) Destroy(instance.gameObject);
        var go = new GameObject("TooltipService");
        instance = go.AddComponent<TooltipService>();
        instance.Build(cam);
        return instance;
    }

    private void Build(Camera cam)
    {
        canvas = TempoCanvasFactory.Create("TooltipCanvas", UILayers.Tooltip, transform, cam);
        canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled = false;
        frame = TempoFrame.Create(canvas.transform, "Tooltip", FrameStyle.Compact, FrameTone.Default, true);
        panel = (RectTransform)frame.transform;
        panel.pivot = new Vector2(0f, 1f);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(360f, 120f);
        title = TempoCanvasFactory.Text(panel, "", TempoUITheme.FontRole.Title, UITokens.TypeHelper + 2f, TempoUITheme.GoldBright, TextAlignmentOptions.TopLeft, "Title");
        TempoCanvasFactory.Place(title.rectTransform, 18f, 14f, 324f, 28f);
        body = TempoCanvasFactory.Text(panel, "", TempoUITheme.FontRole.Text, UITokens.TypeFootnote + 1f, TempoUITheme.Text, TextAlignmentOptions.TopLeft, "Body");
        body.textWrappingMode = TextWrappingModes.Normal;
        TempoCanvasFactory.Place(body.rectTransform, 18f, 46f, 324f, 60f);
        footer = TempoCanvasFactory.Text(panel, "", TempoUITheme.FontRole.Text, UITokens.TypeFootnote - 2f, TempoUITheme.TextDim, TextAlignmentOptions.BottomLeft, "Footer");
        TempoCanvasFactory.Place(footer.rectTransform, 18f, 92f, 324f, 22f);
        panel.gameObject.SetActive(false);
    }

    /// <summary>Hedefe girildi (isaretci ya da klavye odagi).</summary>
    public void Enter(string id, Content content, RectTransform target)
    {
        pinned = false;
        pendingId = id;
        pendingContent = content;
        anchorTarget = target;
        gate.Enter(id, UITween.Now, false);
    }

    public void Exit(string id)
    {
        gate.Exit(id);
        if (gate.Shown == null) panel.gameObject.SetActive(false);
    }

    /// <summary>Galeri ve yakalama: gecikmesiz gosterir.</summary>
    public void ShowNow(Content content, Vector2 canvasPos)
    {
        pinned = true;
        Fill(content);
        panel.anchoredPosition = canvasPos;
        panel.gameObject.SetActive(true);
    }

    private void Fill(Content c)
    {
        title.text = TurkishCase.Upper(c.title ?? string.Empty);
        title.color = c.locked ? TempoUITheme.TextDim : TempoUITheme.GoldBright;
        body.text = c.body ?? string.Empty;
        footer.text = c.footer ?? string.Empty;
        // UI-03: alt bilgi satiri govdeden ayri nefes alir (ust bosluk 12 px, alt pay 16 px).
        bool hasFooter = !string.IsNullOrEmpty(c.footer);
        float bodyH = Mathf.Max(24f, body.GetPreferredValues(body.text, 324f, 0f).y);
        float h = 60f + bodyH + (hasFooter ? 12f + 22f + 16f : 8f);
        panel.sizeDelta = new Vector2(360f, h);
        TempoCanvasFactory.Place(footer.rectTransform, 18f, h - 38f, 324f, 22f);
    }

    private void Update()
    {
        bool paused = GamePause.IsPaused || EscapeRouter.HasOpenPanel;
        string shown = gate.Step(UITween.Now, InCombat(), paused);
        if (shown == null) { if (panel.gameObject.activeSelf && !pinned) panel.gameObject.SetActive(false); return; }
        if (shown == pendingId && !panel.gameObject.activeSelf && anchorTarget != null)
        {
            Fill(pendingContent);
            panel.gameObject.SetActive(true);
            PlaceNear(anchorTarget);
        }
    }

    private bool pinned;

    private void PlaceNear(RectTransform target)
    {
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(target.GetComponentInParent<Canvas>()?.worldCamera, corners[2]);
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)canvas.transform, screen, cam, out Vector2 local);
        var root = (RectTransform)canvas.transform;
        Vector2 half = root.rect.size * 0.5f;
        local.x = Mathf.Min(local.x + 12f, half.x - panel.sizeDelta.x - 12f);
        local.y = Mathf.Max(local.y, -half.y + panel.sizeDelta.y + 12f);
        panel.anchoredPosition = local;
    }

    /// <summary>Terim icerigi (kilitli terim spoiler vermez).</summary>
    public static Content? Term(string pageId)
    {
        if (!TermLinkRules.Resolve(pageId, TermLookup, TermOpen, out TermInfo info)) return null;
        return new Content
        {
            title = info.title, body = info.summary, locked = info.locked,
            footer = info.locked ? string.Empty : "Ebe'nin Defteri — TempoPedia"
        };
    }
}

/// <summary>Bir UI ogesine tooltip baglar: isaretci ve klavye odagi ayni yoldan.</summary>
public sealed class TempoTooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    public TooltipService.Content content;
    private string Id => "trg:" + GetHashCode();

    public void OnPointerEnter(PointerEventData e) => TooltipService.Instance.Enter(Id, content, (RectTransform)transform);
    public void OnPointerExit(PointerEventData e) => TooltipService.Instance.Exit(Id);
    public void OnSelect(BaseEventData e) => TooltipService.Instance.Enter(Id, content, (RectTransform)transform);
    public void OnDeselect(BaseEventData e) => TooltipService.Instance.Exit(Id);
    private void OnDisable() { if (Application.isPlaying) TooltipService.Instance.Exit(Id); }
}

/// <summary>TMP metnindeki &lt;link="term:..."&gt; baglantilarini isaretciyle izler ve terim tooltip'i acar.</summary>
[RequireComponent(typeof(TMP_Text))]
public sealed class TempoTermLinks : MonoBehaviour
{
    private TMP_Text text;
    private string current;

    private void Awake() => text = GetComponent<TMP_Text>();

    private void Update()
    {
        if (Mouse.current == null) return;
        Canvas c = text.canvas;
        Camera cam = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
        int i = TMP_TextUtilities.FindIntersectingLink(text, Mouse.current.position.ReadValue(), cam);
        string id = i >= 0 ? text.textInfo.linkInfo[i].GetLinkID() : null;
        if (id == current) return;
        if (current != null) TooltipService.Instance.Exit(current);
        current = id;
        if (id != null && TermLinkRules.TryParse(id, out string page))
        {
            TooltipService.Content? content = TooltipService.Term(page);
            if (content.HasValue) TooltipService.Instance.Enter(id, content.Value, text.rectTransform);
        }
    }

    private void OnDisable()
    {
        if (current != null && Application.isPlaying) TooltipService.Instance.Exit(current);
        current = null;
    }

    /// <summary>Terim stili: token rengi + alt cizgi.</summary>
    public static string Styled(string pageId, string visible)
    {
        string hex = ColorUtility.ToHtmlStringRGB(TempoUITheme.GoldBright);
        return "<color=#" + hex + "><u>" + TermLinkRules.Link(pageId, visible) + "</u></color>";
    }
}
