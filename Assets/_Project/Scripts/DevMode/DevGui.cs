#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Developer Mode IMGUI yardimcilari. UI-06: ortak tema, test oturumu ve salt okunur denetimler.
/// Degisiklik yapan her kontrol Mut* yardimcilariyla cizilir: salt okunur oturumda devre disi gorunur ve nedenini soyler
/// (gostermelik dugme yok: basildiginda gercekten calisir ya da neden calismadigini yazar).
/// </summary>
public static class DevGui
{
    public static GUIStyle Small, Body, Header, Section, Mono, Warn, Ok, Bad, Box, Button, Toggle, Field, Nav, Brand, LogText, Current;
#if UNITY_EDITOR
    // Kabul surucusu gercek yerlesimi okur. Tiklama daima fare aygitindan gelir.
    public static System.Action<string, Vector2> ObserveControl;
    public static void Observe(string label)
    {
        if (DevPointerTrace.Active && Event.current.type == EventType.Repaint && targets.Count > 0)
            DevPointerTrace.Bounds(label, ordinal - 1, targets[targets.Count - 1].rect);
        if (ObserveControl == null || Event.current.type != EventType.Repaint) return;
        // Test hedefini tıklama tablosundan bağımsız, ölçek uygulanmamış yerleşimden oku.
        Matrix4x4 matrix = GUI.matrix;
        Vector2 center;
        try
        {
            GUI.matrix = Matrix4x4.identity;
            center = GUIUtility.GUIToScreenPoint(GUILayoutUtility.GetLastRect().center);
        }
        finally { GUI.matrix = matrix; }
        ObserveControl(label, matrix.MultiplyPoint3x4(center));
    }
#endif
    // Editörde fiziksel fare aynı tıklamayı hem IMGUI hem Input System'e gönderebilir.
    // Sanal fare yalnız Input System üzerinden gelir. Düğmeleri bir kez etkinleştir.
    // Repaint gercek olculeri verir. Eylem sonraki Layout'ta calisir, boylece
    // sekme veya sahne degisimi cizilmekte olan yerlesimi bozmaz.
    private struct Target
    {
        public Rect rect;
        public string label;
    }

    private static readonly List<Target> targets = new List<Target>();
    private static int ordinal, held = -1, released = -1;
    private static Mouse owner;
    private static string heldLabel, releasedLabel;
    internal static bool PointerCaptured => owner != null;

    internal static void ResetPointer()
    {
        owner = null;
        held = released = -1;
        targets.Clear();
    }

    /// <summary>Build denetimi: son çizimde görünen düğmenin ekran dikdörtgeni (sol üst köken). Tıklamayı fare yapar.</summary>
    internal static bool TryFind(string label, out Rect rect)
    {
        rect = default;
        foreach (Target t in targets)
            if (t.label == label && t.rect.width > 4f && t.rect.height > 4f) { rect = t.rect; return true; }
        return false;
    }

    private static int Hit(Vector2 point)
    {
        for (int i = targets.Count - 1; i >= 0; i--)
            if (targets[i].rect.Contains(point)) return i;
        return -1;
    }

    internal static void Pointer(Mouse mouse, Vector2 point, bool down)
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
#if UNITY_EDITOR
        if (DevPointerTrace.Active) DevPointerTrace.Action(mouse, down, point, Hit(point), held, owner);
#endif
        if (down)
        {
            if (owner != null) return;
            held = Hit(point);
            owner = held < 0 ? null : mouse;
            heldLabel = held < 0 ? null : targets[held].label;
        }
        else if (owner == mouse)
        {
            if (held >= 0 && Hit(point) == held && heldLabel == targets[held].label)
            {
                released = held;
                releasedLabel = heldLabel;
            }
#if UNITY_EDITOR
            if (DevPointerTrace.Active) DevPointerTrace.Write($"Bırakma eşleşmesi={released == held} sırada={released}");
#endif
            owner = null;
            held = -1;
        }
#endif
    }

    private static float panelScale;
    internal static void BeginControls(float scale)
    {
        panelScale = scale;
        ordinal = 0;
        if (Event.current.type == EventType.Repaint) targets.Clear();
    }

    internal static void EndControls()
    {
        if (Event.current.type == EventType.Layout) released = -1;
    }

    private static Rect screenClip;

    private static Rect ScreenRect(Rect r)
    {
        // GUIToScreenPoint yerel noktayı ölçekliyor, BeginArea ve kaydırma
        // ofsetini ise ölçeklemeden ekliyor. Önce ikisini panel uzayında birleştir.
        Vector2 origin = GUIUtility.GUIToScreenPoint(Vector2.zero);
        return new Rect((origin + r.position) * panelScale, r.size * panelScale);
    }

    private static bool Activated(string label)
    {
        int index = ordinal++;
        if (Event.current.type == EventType.Repaint)
        {
            Rect rect = ScreenRect(GUILayoutUtility.GetLastRect());
            rect = Rect.MinMaxRect(Mathf.Max(rect.xMin, screenClip.xMin), Mathf.Max(rect.yMin, screenClip.yMin),
                Mathf.Min(rect.xMax, screenClip.xMax), Mathf.Min(rect.yMax, screenClip.yMax));
            targets.Add(new Target { rect = GUI.enabled ? rect : default, label = label });
        }
#if UNITY_EDITOR
        if (DevPointerTrace.Active && Event.current.type == EventType.Layout && index == released)
            DevPointerTrace.Write($"Layout #{index} etkin={GUI.enabled} etiket eşleşmesi={label == releasedLabel}");
#endif
        return GUI.enabled && Event.current.type == EventType.Layout && index == released && label == releasedLabel;
    }

    // Kaydirilan alt listelerde gorunmeyen satirlar komsu dugmeleri yakalamamali.
    private static int listStart;
    public static Vector2 BeginList(Vector2 position, GUILayoutOption height)
    {
        listStart = targets.Count;
        return GUILayout.BeginScrollView(position, height);
    }

    public static void EndList()
    {
        GUILayout.EndScrollView();
        if (Event.current.type != EventType.Repaint) return;
        Rect bounds = ScreenRect(GUILayoutUtility.GetLastRect());
        for (int i = listStart; i < targets.Count; i++)
        {
            Target item = targets[i];
            Rect r = item.rect;
            item.rect = Rect.MinMaxRect(Mathf.Max(r.xMin, bounds.xMin), Mathf.Max(r.yMin, bounds.yMin),
                Mathf.Min(r.xMax, bounds.xMax), Mathf.Min(r.yMax, bounds.yMax));
            targets[i] = item;
        }
    }

    public static bool Push(string label, GUIStyle style, params GUILayoutOption[] options) =>
        Push(new GUIContent(label), style, options);

    private static bool Push(GUIContent content, GUIStyle style, params GUILayoutOption[] options)
    {
        bool routed = RoutedClick();
        bool native = GUILayout.Button(content, style, options);
        return Activated(content.text) || (native && !routed);
    }

    public static bool Switch(bool value, string label, GUIStyle style, params GUILayoutOption[] options)
    {
        bool routed = RoutedClick();
        bool native = GUILayout.Toggle(value, label, style, options);
        return Activated(label) ? !value : routed ? value : native;
    }

    private static bool RoutedClick()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        Event ev = Event.current;
        return ev.button == 0 && (ev.rawType == EventType.MouseDown || ev.rawType == EventType.MouseUp);
#else
        return false;
#endif
    }

    private static bool built;
    private static Texture2D bg, bgDark, accent;

    public static readonly Color Violet = TempoUITheme.VioletSoft;
    public static readonly Color Cyan = TempoUITheme.Cyan;
    public static readonly Color Red = TempoUITheme.Crimson;
    public static readonly Color Dim = TempoUITheme.TextMuted;

    // Bir piksellik kenar, genisleyen govde. Paylasilan GUI.skin degismez.
    private static Texture2D Tile(Color fill, Color edge)
    {
        var t = new Texture2D(3, 3) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
        t.SetPixels(new[] { edge, edge, edge, edge, fill, edge, edge, edge, edge });
        t.Apply();
        return t;
    }

    public static void Panel(Rect r)
    {
        screenClip = ScreenRect(r);
        GUI.DrawTexture(r, bgDark);
        GUI.DrawTexture(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), bg);
        GUI.DrawTexture(new Rect(r.x, r.y, Mathf.Min(64, r.width), 2), accent);
    }

    public static void Ensure()
    {
        if (built && bg != null) return;
        built = true;
        Color night = TempoUITheme.Obsidian;
        night.a = 0.96f;
        bg = Tile(night, night);
        bgDark = Tile(TempoUITheme.SteelDark, TempoUITheme.SteelDark);
        accent = Tile(Violet, Violet);
        Body = new GUIStyle(GUI.skin.label) { fontSize = (int)UITokens.TypeFootnote, wordWrap = true, richText = true };
        Body.normal.textColor = TempoUITheme.Ivory;
        Small = new GUIStyle(Body) { fontSize = 14 };
        Small.normal.textColor = Dim;
        Header = new GUIStyle(Body) { fontSize = (int)UITokens.TypeHelper, fontStyle = FontStyle.Bold };
        Header.normal.textColor = TempoUITheme.Ivory;
        Brand = new GUIStyle(Header);
        Brand.normal.textColor = TempoUITheme.GoldBright;
        Section = new GUIStyle(Body) { fontStyle = FontStyle.Bold };
        Section.normal.textColor = TempoUITheme.GoldBright;
        Mono = new GUIStyle(Small) { font = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New" }, 14), wordWrap = false, richText = false };
        LogText = new GUIStyle(Mono) { wordWrap = true };
        Mono.normal.textColor = Cyan;
        Warn = new GUIStyle(Body); Warn.normal.textColor = TempoUITheme.Warning;
        Ok = new GUIStyle(Body); Ok.normal.textColor = new Color(0.45f, 0.9f, 0.55f);
        Bad = new GUIStyle(Body); Bad.normal.textColor = Red;
        var border = new RectOffset(1, 1, 1, 1);
        Box = new GUIStyle { padding = new RectOffset(10, 10, 8, 8), margin = new RectOffset(2, 2, 6, 6), border = border };
        Box.normal.background = Tile(TempoUITheme.ObsidianHigh, TempoUITheme.SteelDark);
        Button = new GUIStyle(Box) { alignment = TextAnchor.MiddleCenter, fontSize = 14, wordWrap = true,
            padding = new RectOffset(4, 4, 5, 5), margin = new RectOffset(2, 2, 3, 3), stretchWidth = true };
        Button.normal.textColor = TempoUITheme.Text;
        Button.hover.background = Tile(TempoUITheme.Graphite, TempoUITheme.Gold);
        Button.hover.textColor = TempoUITheme.GoldBright;
        Button.onNormal.background = Tile(Color.Lerp(TempoUITheme.Obsidian, TempoUITheme.Violet, 0.45f), Violet);
        Button.onNormal.textColor = TempoUITheme.TextBright;
        Button.active = Button.onHover = Button.onActive = Button.onNormal;
        Current = new GUIStyle(Button) { normal = Button.onNormal };
        Nav = new GUIStyle(Button) { alignment = TextAnchor.MiddleLeft, fontSize = 16, padding = new RectOffset(14, 4, 4, 4) };
        Toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 14, wordWrap = true };
        Toggle.normal.textColor = Body.normal.textColor;
        Toggle.onNormal.textColor = Cyan;
        Field = new GUIStyle(GUI.skin.textField) { fontSize = 14, padding = new RectOffset(6, 6, 4, 4) };
    }

    public static Texture2D Background => bg;
    public static Texture2D BackgroundDark => bgDark;
    public static Texture2D Accent => accent;

    public static string F(float v, string fmt = "0.###") => float.IsNaN(v) || float.IsInfinity(v) ? "Ölçülemedi" : v.ToString(fmt, CultureInfo.InvariantCulture);

    public static void Title(string t) => GUILayout.Label(t, Header);
    public static void Sec(string t) { GUILayout.Space(UITokens.Space2); GUILayout.Label(t, Section); }
    public static void Text(string t) => GUILayout.Label(t, Body);
    public static void Note(string t) => GUILayout.Label(t, Small);

    /// <summary>"Ad: deger" satiri.</summary>
    public static void Row(string label, string value)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, Small, GUILayout.Width(190));
        GUILayout.Label(value ?? "—", Body);
        GUILayout.EndHorizontal();
    }

    /// <summary>Degisiklik yapmayan dugme (inceleme, secim, gezinme).</summary>
    public static bool Btn(string label, float width = 0f) =>
        width > 0f ? DevGui.Push(label, Button, GUILayout.Width(width)) : DevGui.Push(label, Button);

    private static string lastRefusal;
    private static float lastRefusalAt;

    /// <summary>Son reddedilen islemin nedeni (panelin altinda gosterilir).</summary>
    public static string LastRefusal => Time.realtimeSinceStartup - lastRefusalAt < 6f ? lastRefusal : null;

    public static void Refuse(string reason)
    {
        if (string.IsNullOrEmpty(reason)) return;
        lastRefusal = reason;
        lastRefusalAt = Time.realtimeSinceStartup;
    }

    /// <summary>Degisiklik yapan dugme: salt okunurda devre disi; basilirsa true (cagiran islemi yapar).</summary>
    public static bool MutBtn(string label, float width = 0f, bool current = false)
    {
        bool can = DevSession.Mutable(out string why);
        bool old = GUI.enabled;
        GUI.enabled = old && can;
        GUIStyle style = current ? Current : Button;
        bool pressed = width > 0f ? DevGui.Push(new GUIContent(label, can ? "" : why), style, GUILayout.Width(width))
                                  : DevGui.Push(new GUIContent(label, can ? "" : why), style);
        GUI.enabled = old;
        return pressed && can;
    }

    /// <summary>Bir islemin sonucunu bildirir: basarisizsa nedeni panelde gosterir.</summary>
    public static void Result(bool ok, string reason)
    {
        if (!ok) Refuse(reason);
    }

    /// <summary>Kaydirici + sayi kutusu (degisiklik yapan). Donus: yeni deger.</summary>
    public static float MutSlider(string label, float value, float min, float max, float labelWidth = 170f)
    {
        bool can = DevSession.Mutable(out _);
        bool old = GUI.enabled;
        GUI.enabled = old && can;
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, Small, GUILayout.Width(labelWidth));
        float v = GUILayout.HorizontalSlider(value, min, max, GUILayout.MinWidth(120));
        string s = GUILayout.TextField(v.ToString("0.###", CultureInfo.InvariantCulture), Field, GUILayout.Width(70));
        if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)) v = parsed;
        GUILayout.EndHorizontal();
        GUI.enabled = old;
        return can ? v : value;
    }

    public static bool MutToggle(bool value, string label)
    {
        bool can = DevSession.Mutable(out _);
        bool old = GUI.enabled;
        GUI.enabled = old && can;
        bool v = DevGui.Switch(value, label, Toggle);
        GUI.enabled = old;
        return can ? v : value;
    }

    /// <summary>Degisiklik yapmayan secenek (gorunum, filtre).</summary>
    public static bool Check(bool value, string label) => DevGui.Switch(value, label, Toggle);

    /// <summary>Yatay sekme seridi.</summary>
    public static int Tabs(int selected, params string[] names)
    {
        GUILayout.BeginHorizontal();
        for (int i = 0; i < names.Length; i++)
        {
            if (i > 0 && i % 4 == 0) { GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); }
            bool on = DevGui.Switch(i == selected, names[i], Button);
#if UNITY_EDITOR
            Observe(names[i]);
#endif
            if (on && i != selected) selected = i;
        }
        GUILayout.EndHorizontal();
        return selected;
    }

    /// <summary>Filtreli secim listesi (katalog): dondurdugu indeks secilen ogedir, yoksa -1.</summary>
    public static int Picker<T>(IList<T> items, Func<T, string> name, ref string filter, ref Vector2 scroll, int selected, float height = 180f)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label("Ara:", Small, GUILayout.Width(34));
        filter = GUILayout.TextField(filter ?? "", Field);
        GUILayout.EndHorizontal();
        scroll = BeginList(scroll, GUILayout.Height(height));
        for (int i = 0; i < items.Count; i++)
        {
            string n = name(items[i]) ?? "?";
            if (!string.IsNullOrEmpty(filter) && n.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
            bool on = DevGui.Switch(i == selected, n, Button);
            if (on && i != selected) selected = i;
        }
        EndList();
        return selected;
    }

    public static void BeginBox() => GUILayout.BeginVertical(Box);
    public static void EndBox() => GUILayout.EndVertical();
}

/// <summary>Panel kategorisi. Sabit dokuz kategori (UI sartnamesi 3.8) DevModeRoot'ta sirayla kurulur.</summary>
public abstract class DevCategory
{
    public abstract string Title { get; }
    /// <summary>Kategori secili ve panel acikken her karede (Update).</summary>
    public virtual void Tick() { }
    /// <summary>Panel kapali olsa da her karede (olcum/izleme gereken kategoriler).</summary>
    public virtual void AlwaysTick() { }
    /// <summary>Ana alan cizimi (IMGUI, GUILayout).</summary>
    public abstract void Draw();
    /// <summary>Oyun alani ustune cizim (OnGUI Repaint, GUI olceklemesinden once). Panel kapaliyken de cagrilir.</summary>
    public virtual void DrawWorld() { }
    /// <summary>Test oturumu kapanirken/donus oncesi: gecici durumlari geri al.</summary>
    public virtual void OnSessionEnd() { }
}
#endif
