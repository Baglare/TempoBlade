using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Bir tuvalin (Canvas) altindaki mevcut arayuzu TempoBlade temasina cevirir.
/// - Dugmeler: TempoButtonFX (koyu kutu, mor cerceve tepkisi), yazilari Chakra Petch.
/// - Paneller (sprite'siz ya da varsayilan UI sprite'li buyuk Image'lar): koyu panel + mor cerceve.
/// - Metinler: Inter; buyuk punto basliklar Chakra Petch.
/// Sonradan acilan panelleri yakalamak icin aralikla yeniden tarar; islenmis nesnelere bir daha dokunmaz.
/// Ozel cizimi olan paneller (SkillTreePanelUI kendini temalar) ve TempoThemeIgnore altindakiler atlanir.
///
/// MainMenu kipinde ayrica stil panosu ana menu duzeni kurulur: hareketli arka plan, sol sutunda glitch baslik,
/// alt baslik ve dugme listesi; Ayarlar dugmesi temali Ayarlar panelini acar.
///
/// Duzen kurulumu tekrarlanabilirdir (her nesne adiyla bulunur, yoksa olusturulur). Bu sayede duzen editorde
/// sahneye islenebilir (BakeInEditor: TempoBlade/Temizlik menusu) ve Scene gorunumu oyundaki guncel menuyu gosterir;
/// calisma aninda ayni kurulum islenmis sahnenin ustunde yeniden calisir, yalnizca calisma anina ozgu parcalari
/// (font/sprite uretimi, dinleyiciler, glitch, hareketli arka plan) tamamlar.
/// </summary>
[DisallowMultipleComponent]
public class TempoMenuStyler : MonoBehaviour
{
    public enum Mode { Generic, MainMenu }

    public Mode mode = Mode.Generic;
    [Tooltip("Bu puntodan buyuk metinler baslik sayilir.")]
    public float headingFontSize = 34f;
    [Tooltip("Yeni acilan panelleri yakalamak icin tarama araligi (sn).")]
    public float rescanInterval = 0.5f;
    [Tooltip("Generic kipte tuvalin en arkasina hareketli arka plan ekle (tam ekran menu sahneleri icin).")]
    public bool addBackdrop = false;

    private readonly HashSet<int> processed = new HashSet<int>();
    private float nextScan;
    private bool editorBake;

    /// <summary>
    /// Editor: guncel duzeni sahneye isler (eski tam ekran arka plan ve fazla basliklar silinir).
    /// Sahneyi kaydetmek cagirana aittir.
    /// </summary>
    public void BakeInEditor()
    {
        editorBake = true;
        try
        {
            processed.Clear();
            if (mode == Mode.MainMenu) BuildMainMenu();
            Scan();
        }
        finally { editorBake = false; }
    }

    /// <summary>
    /// Editor: calisma aninda uretilen font ve sprite'lari (sahneye kaydedilemezler) acik sahnedeki islenmis
    /// duzene yeniden uygular; Scene gorunumu oyundaki gibi gorunur. Sahneyi kirli isaretlemez.
    /// </summary>
    public void RefreshEditorPreview()
    {
        processed.Clear();
        foreach (var fx in GetComponentsInChildren<TempoButtonFX>(true))
            fx.Rebuild();
        Scan();
    }

    private void Start()
    {
        if (mode == Mode.MainMenu) BuildMainMenu();
        else if (addBackdrop) TempoMenuBackdrop.Create((RectTransform)transform);
        Scan();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + rescanInterval;
        Scan();
    }

    // ------------------------------------------------------------ genel tarama

    private void Scan()
    {
        foreach (var button in GetComponentsInChildren<Button>(true))
        {
            if (!MarkNew(button) || Skip(button.transform)) continue;
            if (button.GetComponent<TempoButtonFX>() != null) continue;
            string label = button.GetComponentInChildren<TMP_Text>(true)?.text?.Trim() ?? "";
            bool isClose = label == "X" || label == "x" || button.name.ToLowerInvariant().Contains("close");
            TempoButtonFX.Apply(button, isClose ? TempoButtonFX.Variant.Danger : TempoButtonFX.Variant.Solid);
        }

        foreach (var image in GetComponentsInChildren<Image>(true))
        {
            if (!MarkNew(image) || Skip(image.transform)) continue;
            if (IsPanel(image)) StylePanel(image);
        }

        foreach (var text in GetComponentsInChildren<TMP_Text>(true))
        {
            if (!MarkNew(text) || Skip(text.transform)) continue;
            if (text.GetComponentInParent<Button>(true) != null) continue; // TempoButtonFX yazisini kendi ayarlar
            if (text.GetComponent<TempoGlitchTitle>() != null) continue;
            bool heading = text.fontSize >= headingFontSize;
            var role = heading ? TempoUITheme.FontRole.Heading : TempoUITheme.FontRole.Body;
            Color keep = text.color;
            TempoUITheme.StyleText(text, role, heading ? TempoUITheme.TextBright : PreferThemeColor(keep));
        }
    }

    private bool MarkNew(Component c) => processed.Add(c.GetInstanceIDSafe());

    private bool Skip(Transform t)
    {
        if (t.GetComponentInParent<TempoThemeIgnore>(true) != null) return true;
        if (t.GetComponentInParent<SkillTreePanelUI>(true) != null) return true;
        if (t.GetComponentInParent<TempoSettingsPanel>(true) != null) return true;
        if (t.GetComponentInParent<TempoMenuBackdrop>(true) != null) return true;
        if (t.GetComponentInParent<TempoBladeMeterUI>(true) != null) return true;
        return false;
    }

    private static bool IsPanel(Image image)
    {
        if (image.GetComponent<Button>() != null || image.GetComponentInParent<Selectable>(true) != null) return false;
        if (image.GetComponent<Mask>() != null || image.GetComponent<RectMask2D>() != null) return false;
        if (image.GetComponentInParent<Scrollbar>(true) != null) return false;
        if (image.GetComponent<TempoButtonFX>() != null) return false;
        // Ikonlar ve ozel cizimler kendi sprite'ini tasir; yalniz duz/varsayilan kutular panel sayilir.
        var sprite = image.sprite;
        bool plain = sprite == null || sprite.name == "UISprite" || sprite.name == "Background" || sprite.name == "InputFieldBackground";
        if (!plain) return false;
        var size = image.rectTransform.rect.size;
        return size.x >= 160f && size.y >= 100f;
    }

    private static void StylePanel(Image image)
    {
        float alpha = Mathf.Max(0.9f, image.color.a);
        image.sprite = TempoUITheme.RoundedBox;
        image.type = Image.Type.Sliced;
        image.color = TempoUITheme.WithAlpha(TempoUITheme.Panel, alpha);

        if (image.transform.Find("TempoPanelFrame") != null) return;
        var go = new GameObject("TempoPanelFrame", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(image.transform, false);
        go.transform.SetAsFirstSibling();
        go.AddComponent<LayoutElement>().ignoreLayout = true;
        var r = (RectTransform)go.transform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        var frame = go.GetComponent<Image>();
        frame.sprite = TempoUITheme.RoundedFrame;
        frame.type = Image.Type.Sliced;
        frame.color = TempoUITheme.Hex(0x3B2A66);
        frame.raycastTarget = false;
    }

    /// <summary>Anlam tasiyan renkleri (altin, kizil, yesil) koru; gri/beyaz tonlari tema metin rengine cek.</summary>
    private static Color PreferThemeColor(Color c)
    {
        Color.RGBToHSV(c, out _, out float s, out _);
        return s < 0.25f ? TempoUITheme.WithAlpha(TempoUITheme.Text, c.a) : c;
    }

    // ------------------------------------------------------------ ana menu duzeni

    private static readonly Dictionary<string, (int order, string label)> MenuActions = new Dictionary<string, (int, string)>
    {
        { "StartGame", (0, "Oyuna başla") },
        { "ToggleHowToPlay", (1, "Nasıl oynanır") },
        { "ToggleSettings", (2, "Ayarlar") },
        { "QuitGame", (3, "Çıkış") },
    };

    private void BuildMainMenu()
    {
        var canvasRect = (RectTransform)transform;
        TempoMenuBackdrop.Create(canvasRect);

        // Eski tam ekran arka plan gorseli: backdrop yerini alir (editor islemesinde silinir).
        var stale = new List<GameObject>();
        foreach (Transform child in transform)
        {
            if (child.GetComponent<TempoMenuBackdrop>() != null || child.name == BaseName) continue;
            var img = child.GetComponent<Image>();
            if (img != null && child.GetComponent<Button>() == null && child.childCount == 0 &&
                img.rectTransform.rect.width >= canvasRect.rect.width * 0.9f)
                stale.Add(child.gameObject);
        }
        foreach (var go in stale)
        {
            if (editorBake) DestroyImmediate(go);
            else go.SetActive(false);
        }

        // Duz koyu taban: hareketli arka plan calisma aninda kurulur; editorde menu bu tabanin ustunde gorunur.
        var baseRect = GetOrCreateRect(BaseName, canvasRect);
        baseRect.anchorMin = Vector2.zero;
        baseRect.anchorMax = Vector2.one;
        baseRect.offsetMin = baseRect.offsetMax = Vector2.zero;
        var baseImg = baseRect.GetComponent<Image>() ?? baseRect.gameObject.AddComponent<Image>();
        baseImg.color = TempoUITheme.Black;
        baseImg.raycastTarget = false;
        baseRect.SetAsFirstSibling();
        processed.Add(baseImg.GetInstanceIDSafe());

        // Sol sutun: baslik blogu + dugme listesi.
        var column = GetOrCreateRect("TempoMainColumn", canvasRect);
        column.anchorMin = column.anchorMax = new Vector2(0f, 0.5f);
        column.pivot = new Vector2(0f, 0.5f);
        column.anchoredPosition = new Vector2(120f, 30f);
        column.sizeDelta = new Vector2(700f, 640f);
        processed.Add(column.GetInstanceIDSafe());

        // Ust yazi: soldaki kisa cyan isaret + aralikli, okunur punto (stil panosu "YARI INSAN · YARI IBLIS").
        var tagMark = GetOrCreateRect("TempoTaglineMark", column);
        Place(tagMark, new Vector2(0f, 300f), new Vector2(28f, 3f));
        var tagMarkImg = tagMark.GetComponent<Image>() ?? tagMark.gameObject.AddComponent<Image>();
        tagMarkImg.color = TempoUITheme.Cyan;
        tagMarkImg.raycastTarget = false;
        var tagline = Text(column, "TempoTagline", "Yarı insan  ·  yarı iblis", 24f, TempoUITheme.FontRole.Heading, TempoUITheme.WithAlpha(TempoUITheme.VioletSoft, 0.9f));
        tagline.fontStyle = FontStyles.Normal;
        tagline.characterSpacing = 4f;
        Place(tagline.rectTransform, new Vector2(42f, 301f), new Vector2(700f, 34f));

        var title = FindTitle();
        if (title == null)
        {
            title = Text(column, "TempoTitle", "TEMPOBLADE", 120f, TempoUITheme.FontRole.Display, TempoUITheme.TextBright);
        }
        else
        {
            title.gameObject.SetActive(true);
            title.transform.SetParent(column, false);
            title.text = "TEMPOBLADE";
            title.fontSize = 120f;
            title.enableAutoSizing = false;
        }
        title.alignment = TextAlignmentOptions.Left;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        Place(title.rectTransform, new Vector2(0f, 205f), new Vector2(900f, 140f));
        processed.Add(title.GetInstanceIDSafe());
        HideOtherTitles(title);
        TempoGlitchTitle.Apply(title);

        var rule = GetOrCreateRect("TempoTitleRule", column);
        Place(rule, new Vector2(0f, 128f), new Vector2(440f, 4f));
        var ruleImg = rule.GetComponent<Image>() ?? rule.gameObject.AddComponent<Image>();
        ruleImg.color = TempoUITheme.Violet;
        ruleImg.raycastTarget = false;
        var glow = GetOrCreateRect("Glow", rule);
        glow.anchorMin = Vector2.zero;
        glow.anchorMax = Vector2.one;
        glow.offsetMin = new Vector2(-30f, -14f);
        glow.offsetMax = new Vector2(30f, 14f);
        var glowImg = glow.GetComponent<Image>() ?? glow.gameObject.AddComponent<Image>();
        glowImg.sprite = TempoUITheme.SoftGlow;
        glowImg.color = TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.35f);
        glowImg.raycastTarget = false;

        var nav = GetOrCreateRect("TempoNav", column);
        nav.anchorMin = nav.anchorMax = new Vector2(0f, 1f);
        nav.pivot = new Vector2(0f, 1f);
        nav.anchoredPosition = new Vector2(0f, -250f);
        nav.sizeDelta = new Vector2(400f, 300f);
        var layout = nav.GetComponent<VerticalLayoutGroup>() ?? nav.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 8f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var manager = FindAnyObjectByType<MainMenuManager>();
        var entries = new List<(int order, Button button)>();
        foreach (var button in GetComponentsInChildren<Button>(true))
        {
            string method = FirstPersistentMethod(button.onClick);
            if (method == null || !MenuActions.TryGetValue(method, out var info)) continue;
            if (button.GetComponentInParent<Button>(true) != button) continue;
            // Paneller icindeki dugmeleri (ornegin Nasil oynanir paneli) tasima; yalniz ana menu dugmeleri.
            if (InsidePanel(button.transform, manager)) continue;

            entries.Add((info.order, button));
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = info.label;

            if (method == "ToggleSettings")
            {
                // Ayarlar: temali paneli ac (sahnedeki eski ayar paneli yerine).
                for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                    button.onClick.SetPersistentListenerState(i, UnityEventCallState.Off);
                if (Application.isPlaying)
                {
                    var canvas = GetComponent<Canvas>();
                    button.onClick.AddListener(() => TempoSettingsPanel.Toggle(canvas));
                }
            }
        }

        entries.Sort((a, b) => a.order.CompareTo(b.order));
        foreach (var (_, button) in entries)
        {
            if (button.transform.parent != nav) button.transform.SetParent(nav, false);
            button.transform.SetAsLastSibling();
            button.transform.localScale = Vector3.one;
            var le = button.GetComponent<LayoutElement>() ?? button.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 56f;
            le.minHeight = 56f;
            TempoButtonFX.Apply(button, TempoButtonFX.Variant.Menu);
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.fontSize = 26f;
                label.enableAutoSizing = false;
                var lr = label.rectTransform;
                lr.anchorMin = Vector2.zero;
                lr.anchorMax = Vector2.one;
                lr.offsetMin = new Vector2(24f, 0f);
                lr.offsetMax = Vector2.zero;
            }
            processed.Add(button.GetInstanceIDSafe());
        }

        // Ilk dugme secili baslasin (klavye/gamepad ile gezinme).
        if (Application.isPlaying && entries.Count > 0 && UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(entries[0].button.gameObject);

        var version = Text(canvasRect, "TempoVersion", $"v{Application.version}", 14f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
        var vr = version.rectTransform;
        vr.anchorMin = vr.anchorMax = vr.pivot = Vector2.zero;
        vr.anchoredPosition = new Vector2(120f, 36f);
        vr.sizeDelta = new Vector2(300f, 24f);
    }

    private static bool InsidePanel(Transform t, MainMenuManager manager)
    {
        if (manager == null) return false;
        if (manager.howToPlayPanel != null && t.IsChildOf(manager.howToPlayPanel.transform)) return true;
        return false;
    }

    private static bool IsTitleText(TMP_Text text)
    {
        string n = text.name.ToLowerInvariant();
        string s = (text.text ?? "").Replace(" ", "").ToUpperInvariant();
        return n.Contains("tempoblade") || n.Contains("title") || s.Contains("TEMPOBLADE");
    }

    /// <summary>
    /// Sahnede baska bir "TEMPO BLADE" basligi kalirsa (ornegin baska bir tuvalde) yeni baslikla ust uste biner
    /// ve harfler kaymis gorunur; secilen baslik disindakileri gizle.
    /// </summary>
    private void HideOtherTitles(TMP_Text keep)
    {
        var mm = FindAnyObjectByType<MainMenuManager>();
        foreach (var text in FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (text == keep || text.GetComponentInParent<Button>(true) != null || InsidePanel(text.transform, mm)) continue;
            if (text.GetComponent<TempoGlitchTitle>() != null) continue;
            if (!IsTitleText(text)) continue;
            if (editorBake) DestroyImmediate(text.gameObject);
            else text.gameObject.SetActive(false);
        }
    }

    private TMP_Text FindTitle()
    {
        TMP_Text best = null;
        // Baslik ayni tuvalde olmayabilir: tum sahnede ara.
        foreach (var text in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (text.GetComponentInParent<Button>(true) != null) continue;
            var mm = FindAnyObjectByType<MainMenuManager>();
            if (InsidePanel(text.transform, mm)) continue;
            if (IsTitleText(text) && (best == null || text.fontSize > best.fontSize)) best = text;
        }
        return best;
    }

    private static string FirstPersistentMethod(UnityEvent evt)
    {
        for (int i = 0; i < evt.GetPersistentEventCount(); i++)
        {
            string m = evt.GetPersistentMethodName(i);
            if (!string.IsNullOrEmpty(m)) return m;
        }
        return null;
    }

    private static void Place(RectTransform r, Vector2 topLeftFromColumnCenterLeft, Vector2 size)
    {
        r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
        r.pivot = new Vector2(0f, 0.5f);
        r.anchoredPosition = topLeftFromColumnCenterLeft;
        r.sizeDelta = size;
    }

    private static TMP_Text Text(Transform parent, string name, string content, float size, TempoUITheme.FontRole role, Color color)
    {
        var rect = GetOrCreateRect(name, parent);
        var tmp = rect.GetComponent<TextMeshProUGUI>() ?? rect.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = content;
        tmp.fontSize = size;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        TempoUITheme.StyleText(tmp, role, color);
        return tmp;
    }

    private const string BaseName = "TempoMenuBase";

    /// <summary>Adiyla bulur, yoksa olusturur (kurulum tekrar calisinca ikinci kopya uretmez).</summary>
    private static RectTransform GetOrCreateRect(string name, Transform parent)
    {
        var existing = parent.Find(name) as RectTransform;
        if (existing != null) return existing;
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }
}

internal static class TempoThemeIdExtensions
{
    /// <summary>Oturum ici kimlik (Unity 6.6'da GetInstanceID derleme hatasi).</summary>
    public static int GetInstanceIDSafe(this Object o) => o.GetEntityId().GetHashCode();
}
