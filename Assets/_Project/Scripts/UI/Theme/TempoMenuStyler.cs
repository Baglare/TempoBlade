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
/// TempoThemeIgnore altindakiler (kendi cizimi olan paneller) atlanir.
///
/// MainMenu kipinde ayrica UI-05 ana menu duzeni kurulur: forma gore P40 arka plani (TempoMenuBackdrop), logo ve solda
/// secim listesi (TempoMenuList); Ayarlar dugmesi temali Ayarlar panelini acar.
///
/// Duzen kurulumu tekrarlanabilirdir (her nesne adiyla bulunur, yoksa olusturulur). Bu sayede duzen editorde
/// sahneye islenebilir (BakeInEditor: TempoBlade/Temizlik menusu) ve Scene gorunumu oyundaki guncel menuyu gosterir;
/// calisma aninda ayni kurulum islenmis sahnenin ustunde yeniden calisir, yalnizca calisma anina ozgu parcalari
/// (sanat, font/sprite uretimi, dinleyiciler) tamamlar.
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
        if (t.GetComponentInParent<TempoSettingsPanel>(true) != null) return true;
        if (t.GetComponentInParent<TempoMenuBackdrop>(true) != null) return true;
        Transform column = mode == Mode.MainMenu ? transform.Find(ColumnName) : null;
        if (column != null && t.IsChildOf(column)) return true; // ana menu listesi kendi stilini tasir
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
        { "StartGame", (0, "Oyuna Başla") },
        { "ToggleHowToPlay", (1, "Nasıl Oynanır") },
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

        // 1920x1080 sahne: logo ve sol liste (Entegrasyon.json, R17). Her en-boyda sigar.
        var column = GetOrCreateRect(ColumnName, canvasRect);
        column.anchorMin = column.anchorMax = column.pivot = new Vector2(0.5f, 0.5f);
        column.anchoredPosition = Vector2.zero;
        column.sizeDelta = new Vector2(UITokens.RefWidth, UITokens.RefHeight);
        (column.GetComponent<KosuStage>() ?? column.gameObject.AddComponent<KosuStage>()).Fit();
        processed.Add(column.GetInstanceIDSafe());

        var nav = GetOrCreateRect("TempoNav", column);
        TempoCanvasFactory.Place(nav, 137f, NavTop, 440f, RowHeight * MenuActions.Count);
        var layout = nav.GetComponent<VerticalLayoutGroup>() ?? nav.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 0f;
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
            button.transition = Selectable.Transition.None;
            var le = button.GetComponent<LayoutElement>() ?? button.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = RowHeight;
            var hit = button.GetComponent<Image>();
            if (hit != null) { hit.sprite = null; hit.color = Color.clear; hit.raycastTarget = true; }
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                TempoUITheme.StyleText(label, TempoUITheme.FontRole.Title, TempoUITheme.Ivory);
                label.fontStyle = FontStyles.Normal;
                label.characterSpacing = 0f;
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.enableAutoSizing = false;
                label.fontSize = 40f;
                label.raycastTarget = false;
                TempoCanvasFactory.Stretch(label.rectTransform);
                label.rectTransform.offsetMin = new Vector2(47f, 0f);
            }
            processed.Add(button.GetInstanceIDSafe());
        }

        if (Application.isPlaying) DressMainMenu(column, entries.ConvertAll(e => e.button));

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

    /// <summary>Sanat ve secim gostergesi: gorseller Resources'tan gelir, sahneye kaydedilemez; yalniz oyunda kurulur.</summary>
    private static void DressMainMenu(RectTransform column, List<Button> buttons)
    {
        TempoBladeForm form = SavePeek.Form();
        Color energy = form == TempoBladeForm.Human ? TempoUITheme.Hex(0x89DAFF) : form == TempoBladeForm.Demon ? TempoUITheme.Hex(0xFF364A) : TempoUITheme.Hex(0xC977FF);
        HikayeKit.Art(column, "p40_tempoblade", 48f, 86f, 722f, 241f);
        HikayeKit.Art(column, "p40_energy", 48f, 86f, 722f, 241f, TempoUITheme.WithAlpha(energy, 0.85f));

        Image rail = TempoCanvasFactory.Image(column, "Rail", TempoCanvasFactory.WhiteSprite, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.55f));
        TempoCanvasFactory.Place(rail.rectTransform, 136f, NavTop + 12f, 1.5f, RowHeight * buttons.Count - 24f);
        RectTransform line = TempoCanvasFactory.Rect("Underline", column);
        UIGradients.Layer(line, "Fade", UIGradients.Horizontal, Vector2.zero, Vector2.one, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.9f));
        Image star = KosuKit.Pic(column, UIArtSlots.Get(UIArtSlots.StarGold), 104f, 413f, 66f, 66f);
        column.gameObject.AddComponent<TempoMenuList>().Bind(buttons, star.rectTransform, line);

        // Ilk satir secili baslar (klavye ve oyun kolu).
        if (buttons.Count > 0 && UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(buttons[0].gameObject);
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
    private const string ColumnName = "TempoMainColumn";
    /// <summary>Liste ustu ve satir yuksekligi (1920x1080 sahne; TempoMenuList ayni olcuyu okur).</summary>
    public const float NavTop = 402f, RowHeight = 88.7f;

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
